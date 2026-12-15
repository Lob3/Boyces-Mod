"""Bake both user-supplied Greninja GLBs for Boyce's Mod.

Run with Python, NumPy and Pillow: python Art/greninja.py <GLB folder> Models
Use --portraits for game portraits (requires the C++ compiler used by render.py).
"""
import argparse
import struct
from pathlib import Path
import numpy as np
from bake import Model, relative_pose, sample, write_meshes, write_name

# Both uploads use the same units, T-pose, +Y up and +Z forward. The animation
# export adds a uniform transform at scene level. Only its joints 0-72 deform
# the body. Keep its inverse bind matrices for exact skinning on both meshes.
N = 73
MIRROR = np.array([-1.,1.,1.])
SIZE = 1.30


class NinjaModel(Model):
    def __init__(self,path,ash):
        self.edits = {}
        super().__init__(path)
        if not ash:
            # Two eye overlays have zero alpha in the source and would otherwise
            # cover the irises when imported into the game's opaque material.
            self.faces = [p for p in self.faces if p["material"] not in (6,7)]
            for p in self.faces:
                color = self.d["materials"][p["material"]]["pbrMetallicRoughness"]["baseColorTexture"]
                transform = color.get("extensions",{}).get("KHR_texture_transform")
                if not transform:
                    continue
                angle = transform.get("rotation",0)
                c,s = np.cos(angle),np.sin(angle)
                ix = p["attributes"]["TEXCOORD_0"]
                uv = self.read(ix) * transform.get("scale",[1,1])
                self.edits[ix] = uv @ np.array([[c,s],[-s,c]]) + transform.get("offset",[0,0])
        else:
            # Surface 2 has one back star and four detached alternate props.
            # Remove the props and remap the surviving triangle and vertex IDs.
            p = self.faces[2]
            ids = p["attributes"]
            keep = self.read(ids["JOINTS_0"])[:,0] < 81
            tri = self.read(p["indices"]).reshape(-1,3)
            assert np.all(keep[tri].all(1) == keep[tri].any(1))
            self.edits[p["indices"]] = (keep.cumsum()-1)[tri[keep[tri].all(1)]].reshape(-1,1)
            for ix in ids.values():
                self.edits[ix] = self.read(ix)[keep]

    def read(self,index):
        if index in self.edits:
            return self.edits[index]
        return super().read(index)


def weights_for(m,ash):
    w = m.attr("WEIGHTS_0").astype(float)
    j = m.attr("JOINTS_0").astype(int)
    assert w.min() >= 0 and w.sum(1).min() > 0
    j[w == 0] = 0
    if ash:
        # Head fins follow the skull and the star follows the upper spine.
        # Each of Ash's fingers has one extra bend. Merge the proximal pair.
        arm = [30,31,32,33,34,35,36,36,37,38,38,39,40,40,41,35]
        remap = np.array([*range(8),12,13,7,7,7,7,16,19,17,*range(21,30),18,20,
                          *arm,*(k+12 for k in arm),5,5,*range(54,73)])
        j = remap[j]
        for i in range(1,4):
            for k in range(i):
                same = j[:,i] == j[:,k]
                w[same,k] += w[same,i]
                w[same,i] = 0
    assert j.max() < N
    order = np.argsort(-w,axis=1)
    return np.take_along_axis(j,order,1),np.take_along_axis(w / w.sum(1,keepdims=True),order,1)


def norm(v):
    return v/max(np.linalg.norm(v),1e-8)


def smooth(x):
    u = np.clip(x,0,1)
    return u*u*(3-2*u)


def swing(a,b,t):
    a,b = norm(a),norm(b)
    x,y,z = norm(np.cross(a,b))
    k = np.array([[0,-z,y],[z,0,-x],[-y,x,0]])
    angle = t*np.arccos(np.clip(a@b,-1,1))
    return np.eye(3)+np.sin(angle)*k+(1-np.cos(angle))*(k@k)


def rotate_chain(chain,rotation,pivot=None):
    if pivot is None:
        pivot = chain[0,:3,3].copy()
    chain[:,:3,3] = (chain[:,:3,3]-pivot)@rotation.T+pivot
    chain[:,:3,:3] = rotation@chain[:,:3,:3]


def point(frame,a,b,direction,weight=1):
    chain = frame[a:b]
    rotate_chain(chain,swing(chain[1,:3,3]-chain[0,:3,3],direction,weight))


def basis(direction,normal):
    z = norm(direction)
    x = norm(np.cross(normal,z))
    return np.stack([x,np.cross(z,x),z],axis=1)


def turn(x=0,y=0,z=0):
    """World yaw, local pitch, then roll, in degrees."""
    x,y,z = np.radians([x,y,z])
    cx,cy,cz = np.cos([x,y,z])
    sx,sy,sz = np.sin([x,y,z])
    return np.array([[cy*cz+sy*sx*sz,sy*sx*cz-cy*sz,sy*cx],
                     [cx*sz,cx*cz,-sx],
                     [cy*sx*sz-sy*cz,cy*sx*cz+sy*sz,cy*cx]])


def aim_chain(f,first,end,rotation):
    rotate_chain(f[first:end],rotation@f[first,:3,:3].T)


def ankle_path(cycle):
    # One planted section with constant backward speed relative to the motor,
    # a heel lift behind the hip, a bent recovery, and a shallow touchdown.
    stance = .28
    if cycle<stance:
        return .5-cycle/stance,0,0
    u = (cycle-stance)/(1-stance)
    # Hermite curves. Each tangent is with respect to swing phase.
    arc = [(0,[-.50,0,0],[-2.57,0,0]),
           (.15,[-.67,.18,45],[0,1.75,310]),
           (.33,[-.46,.39,77],[1.90,0,0]),
           (.61,[.19,.26,22],[2.65,-.88,-180]),
           (.86,[.65,.06,-4],[0,-.74,0]),
           (1,[.50,0,0],[-2.57,0,0])]
    for (a,p,m),(b,q,n) in zip(arc,arc[1:]):
        if u <= b:
            t = (u-a)/(b-a)
            return ((1-t)**2*((1+2*t)*np.array(p)+t*(b-a)*np.array(m))
                    + t*t*((3-2*t)*np.array(q)+(t-1)*(b-a)*np.array(n)))


def stride_leg(f,bind,foot,side,cycle,travel,hip_yaw,drive):
    leg = 55 if side==-1 else 64
    root = f[leg,:3,3]
    axis = turn(y=hip_yaw)
    distance,height,heel = ankle_path(cycle)
    width = .175+.112*abs(travel[0])+.045*(1-drive)
    reach = .93+.12*drive
    heading = axis@np.array([side*width,0,-.085*drive])
    # Preserve the provided spread toes and ankle roll at ground contact.
    # Side steps use a shallower arc than a forward run.
    target = heading+travel*reach*distance
    pitch = heel*(.24+.76*drive)
    radius = np.deg2rad(max(pitch,0))
    toe_clearance = .14*np.cos(radius)+.42*np.sin(radius)
    target[1] = max(.14+height*(.64+.36*drive),toe_clearance)
    first,second = np.diff(bind[leg:leg+3],axis=0)
    a,b = np.linalg.norm(first),np.linalg.norm(second)
    direction = norm(target-root)
    d = np.clip(np.linalg.norm(target-root),abs(a-b)+.002,a+b-.002)
    along = (d*d+a*a-b*b)/(2*d)
    pole = axis@np.array([side*(.48+.35*abs(travel[0])),.24,1.])
    knee = root+along*direction+np.sqrt(max(0,a*a-along*along))*norm(pole-direction*(pole@direction))
    target = root+direction*d
    for j,delta,src in [(leg,knee-root,first),(leg+1,target-knee,second)]:
        desired = swing(axis@src,delta,1)@axis
        aim_chain(f,j,leg+9 if j==leg else leg+8,desired)
    f[leg+2:leg+8] = foot.copy()
    rot = turn(x=pitch,y=hip_yaw+side*6)
    f[leg+2:leg+8,:3,3] = (foot[:,:3,3]-foot[0,:3,3])@rot.T+target
    f[leg+2:leg+8,:3,:3] = rot@foot[:,:3,:3]


def stride_arm(f,bind,side,beat,sideways,back,heading):
    j = 31 if side==-1 else 43
    # Bent elbows and a soft wrist. The leading arm comes out to balance a
    # lateral step. Both elbows swing into a shorter guard on a retreat.
    balance = max(0,side*sideways)
    pulse = -side*np.sin(beat+.28)
    guard = max(balance,back)
    recoil = .5-.1*side+.39*pulse
    upper_angle = side*(150-61*guard+8*pulse+back*(59*recoil-18))
    lower_angle = side*(167-133*guard+6*pulse+back*(63*recoil-15))
    trailing = max(0,-side*sideways)
    upper = turn(24+15*guard+8*trailing-11*pulse+back*(7+14*recoil),upper_angle)[:,2]
    lower = turn(-10-10*guard-8*pulse-back*(24-17*recoil),lower_angle)[:,2]
    for k,end,direction,twist in [(j,j+11,upper,.57),(j+1,j+11,lower,.73)]:
        src = bind[k+1]-bind[k]
        rot = heading@basis(direction,[side*twist,1,0])@basis(src,[0,1,0]).T
        aim_chain(f,k,end,rot)
    # Roll joint and palm are parallel branches on the source skeleton.
    # Apply a small delayed curl to the webbed digits, keeping their spread.
    wrist = turn(x=-9+6*pulse,y=side*5,z=side*4)
    for k in (j+2,j+4):
        rot = f[k,:3,:3]@wrist
        aim_chain(f,k,k+1 if k==j+2 else j+11,rot)
    for k in (j+6,j+8,j+10):
        aim_chain(f,k,k+1,f[k,:3,:3]@turn(x=16+4*pulse))


def stride_clips(base,source,scale):
    # Construct in game coordinates so measured contacts track the horizontal
    # motor velocity. Convert back to glTF space for the shared SKY1 exporter.
    bind = base.bind[:N,:3,3]*MIRROR*scale
    inv = np.linalg.inv(base.bind[:N,:3,:3])
    mirror = np.outer(MIRROR,MIRROR)
    def game_pose(frame):
        out = frame.copy()
        out[:,:3,3] *= MIRROR*scale
        out[:,:3,:3] = (out[:,:3,:3]@inv)*mirror
        return out
    # Mirror the planted sole so the right and left toe pads land at the
    # same height, even though source contacts fall between different frames.
    left = game_pose(source[7])[57:63]
    right = left.copy()
    right[:,:3,3] *= MIRROR
    right[:,:3,:3] *= mirror
    feet = (left,right)
    keys = ['Run','RunFFR','RunFR','RunFRR','StrafeR','RunBRR','RunBR','RunBBR',
            'Back','RunBBL','RunBL','RunBLL','StrafeL','RunFLL','RunFL','RunFFL']
    for index,key in enumerate(keys):
        direction = turn(y=index*22.5)[:,2]
        side,_,forward = direction
        drive,back = max(0,forward),max(0,-forward)
        steps = []
        for i in range(32):
            t = i/32
            beat = t*np.pi*2
            f = np.repeat(np.eye(4)[None],N,axis=0)
            f[:,:3,3] = bind
            waist = np.array([-.044*np.cos(beat-.8),.85+.075*drive+.028*back
                              -.052*np.cos(2*beat-1.6),-.03+.015*np.sin(2*beat)])
            f[3:,:3,3] += waist-bind[3]
            pelvis = side*(51+12*drive)
            shoulder = side*29+6*np.sin(beat)
            lean = 25+33*drive-18*back
            aim_chain(f,54,73,turn(y=pelvis-6*np.sin(beat)))
            aim_chain(f,4,54,turn(lean+2*np.cos(2*beat),shoulder,-9*side+2*np.cos(beat)))
            aim_chain(f,7,16,turn(11+8*drive+2*np.cos(2*beat),6*side,-3*side))
            for hand in [-1,1]:
                stride_leg(f,bind,feet[int(hand>0)],hand,(t+(0 if hand<0 else .5))%1,
                           direction,pelvis,drive)
                stride_arm(f,bind,hand,beat,side,back,turn(y=shoulder))
            for j in range(21,29):
                n = j-21
                point(f,j,30,[-.22-.81*side+.085*np.cos(beat-.48*n),
                              .26+.28*np.sin(beat-.63*n)-.046*n,-1+.64*back])
            f[:,:3,3] *= MIRROR/scale
            f[:,:3,:3] = (f[:,:3,:3]*mirror)@base.bind[:N,:3,:3]
            steps.append(f)
        yield key,(.52,np.stack(steps+[steps[0]]))


def tuck(frames,scale):
    for f in frames:
        f[3:,:3,3] += np.array([0,1.14,0])/scale-f[3,:3,3]
        point(f,4,54,[0,.53,.85],.78)
        for side,a,leg in [(1,31,55),(-1,43,64)]:
            point(f,leg,leg+9,[.40*side,.22,.96])
            point(f,leg+1,leg+8,[.09*side,-.67,-.94])
            point(f,a,a+11,[.58*side,-.9,.45])
            point(f,a+1,a+11,[-.49*side,.07,.90])


def grab_star(base,frames,scale):
    # Sweep the scarf clear of the drawing hand, then let it trail freely.
    for i,f in enumerate(frames[:35]):
        weight = smooth(i/8)*smooth((34-i)/12)
        for j in range(22,29):
            point(f,j,30,[.82,.22*np.cos(.35*i-.67*j),-.72],weight*.79)
    # Keep contact with the moving back star while lifting from a crouch.
    # Solve shoulder -> elbow -> wrist using the original two bone lengths.
    lengths = np.linalg.norm(np.diff(base.bind[43:46,:3,3],axis=0),axis=1)
    for i in range(1,20):
        f = frames[i]
        back = f[5,:3,:3]@np.linalg.inv(base.bind[5,:3,:3])
        center = f[5,:3,3]+back@np.array([0,.036,-.235])/scale
        reach = smooth(i/9)
        lift = smooth((i-11)/9)
        grip = center+back@np.array([-.13,.055,-.04])/scale
        target = grip+(np.array([-.36,.72,-.15])*lift+np.array([-.22,0,-.20])*np.sin(lift*np.pi))/scale
        wrist = f[45,:3,3].copy()
        target = wrist+(target-wrist)*(reach*(1-lift**3))
        origin = f[43,:3,3].copy()
        unit = norm(target-origin)
        distance = np.clip(np.linalg.norm(target-origin),abs(lengths[0]-lengths[1])+.003,sum(lengths)-.003)
        along = (distance**2+lengths[0]**2-lengths[1]**2)/(2*distance)
        pole = np.array([-1,.2,-.35])
        lateral = norm(pole-(pole@unit)*unit)
        elbow = origin+unit*along+lateral*np.sqrt(max(0,lengths[0]**2-along**2))
        strength = smooth(i/6)*smooth((20-i)/4)
        point(f,43,54,elbow-origin,strength)
        point(f,44,54,target-f[44,:3,3],strength)
        if 6<=i<=15:
            fingers = f[48,:3,3]-f[47,:3,3]
            rotate_chain(f[47:54],swing(fingers,center-f[47,:3,3],smooth((i-6)/3)*smooth((15-i)/4)))


def counterbalance(frames):
    """Open the free arm on the overhead throw, preserving the skin's bone roll."""
    # The source pose tucks the wrist to the chest. Swing the whole upper arm
    # first, then extend the elbow and its roll joint around the new pivot.
    for i in range(20,69):
        t = min((i-20)/27,(69-i)/8,1)
        t = t*t*(3-2*t)
        for joint,direction in [(31,[1,-.10,.1]),(32,[1,-.31,.47])]:
            point(frames[i],joint,42,direction,t)


def motions(base):
    # Alias only during sample()'s root-motion removal for walk and run.
    name = base.names[2]
    base.names[2] = 'origin_67'
    clips = {}
    try:
        for key,code in [('Idle','00001'),('Run','00100'),('Rise','00151'),('Fall','00153'),
                         ('AerialAce','00410'),('Cut','00450'),('WaterShuriken','00400'),('SuperWaterShuriken','00300'),
                         ('Seal','00460'),('Hold','00461'),('Release','00462')]:
            seconds,frames = sample(base,code)
            frames = frames[:,:N].copy()
            frames[:,2:,:3,3] -= frames[:,2:3,:3,3].copy()
            clips[key] = seconds,frames
    finally:
        base.names[2] = name
    scale = SIZE/np.linalg.norm((base.bind[7]@base.inverse[7])[:3,0])
    clips.update(dict(stride_clips(base,clips['Run'][1],scale)))
    rise = clips['Rise'][1]
    clips['Tuck'] = .46,rise.copy()
    tuck(clips['Tuck'][1],scale)
    # The original jump includes an extra vertical root displacement.
    for key in ('Rise','Fall'):
        clips[key][1][:,3:,1,3] -= .35/scale
    seal,hold,release = [clips.pop(k)[1] for k in ('Seal','Hold','Release')]
    clips['DoubleTeam'] = .34,np.concatenate([seal,release[1:21]])
    # Three breathing cycles in the seal, a wide two-arm reveal and a drop
    # into the three-point stance. The active skin swaps at frame 79.
    bond = np.concatenate([seal[:-1],hold[:-1],hold[:-1],hold[:-1],release])
    for i in range(67,94):
        f = bond[i]
        open_arms = smooth((i-67)/12)*smooth((94-i)/10)
        for side,a in [(1,31),(-1,43)]:
            elevation = .75-.10*(i-79)
            point(f,a,a+11,[side,elevation,-.3],open_arms)
            point(f,a+1,a+11,[side,elevation+.27,.11],open_arms)
        f[3:,1,3] += open_arms*.27/scale
    clips['Bond'] = 3.6,bond
    grab_star(base,clips['SuperWaterShuriken'][1],scale)
    counterbalance(clips['SuperWaterShuriken'][1])
    return clips


def smooth_pose(key,pose):
    # Low-pass the fastest changes in the source while retaining the original
    # tempo and contact frames. Looping clips duplicate the first frame at end.
    width = {'SuperWaterShuriken':.16,'Bond':.20,'WaterShuriken':.15,
             'AerialAce':.14,'Cut':.16,'DoubleTeam':.19}.get(key,0)
    if not width:
        return
    q = pose[:-1,:,3:] if key=='Run' else pose[:,:,3:]
    def adjacent(t):
        a = np.roll(q,t,axis=0)
        if key!='Run':
            a[0 if t>0 else -1] = q[0 if t>0 else -1]
        return np.where((a*q).sum(axis=2,keepdims=True)<0,-a,a)
    mixed = q*(1-2*width) + width*(adjacent(1)+adjacent(-1))
    q[:] = mixed/np.linalg.norm(mixed,axis=2,keepdims=True)
    if key=='Run':
        pose[-1] = pose[0]


def bake(path,base,m,clips,ash):
    parents = np.array([base.joints.index(base.parent[j]) if i else -1 for i,j in enumerate(base.joints[:N])])
    assert np.all(parents < np.arange(N))
    joints,w = weights_for(m,ash)
    rest = base.bind[:N]
    unit = np.linalg.norm((rest[7] @ base.inverse[7])[:3,0])
    scale = SIZE / unit
    pivot = np.zeros(3)
    vert = m.attr('POSITION')*MIRROR*SIZE
    normals = m.attr('NORMAL')*MIRROR
    assert np.isfinite(vert).all() and np.isfinite(normals).all()
    local = (rest[:,:3,3] - pivot)*MIRROR*scale
    local[1:] -= local[parents[1:]]
    with path.open('wb') as f:
        f.write(struct.pack('<4si',b'SKY1',N))
        for i,name in enumerate(base.names[:N]):
            write_name(f,name)
            f.write(struct.pack('<i7f',parents[i],*local[i],0,0,0,1))
        write_meshes(f,m,vert,normals,joints,w)
        f.write(struct.pack('<i',len(clips)))
        for key,(seconds,frames) in clips.items():
            pose = relative_pose(frames,rest,parents,MIRROR,pivot,scale)
            smooth_pose(key,pose)
            assert np.isfinite(pose).all()
            write_name(f,key)
            f.write(struct.pack('<fi',seconds,len(pose)))
            f.write(pose.tobytes())
    print(path,len(vert),'vertices',len(clips),'clips')


def main(source,dest):
    dest.mkdir(parents=True,exist_ok=True)
    base = NinjaModel(source/'greninja_official.glb',False)
    ash = NinjaModel(source/'ash_greninja_-_pokemon.glb',True)
    clips = motions(base)
    bake(dest/'Greninja.bin',base,base,clips,False)
    bake(dest/'Ash.bin',base,ash,clips,True)


def portraits(dest,work):
    import render
    from PIL import Image,ImageFilter
    exe = render.compiler(work)
    for name,aze,base,light in [('Greninja',46,(4,109,188),(121,245,255)),
                               ('Ash',44,(20,119,209),(255,141,94))]:
        parts,bones = render.load(dest/(name+'.bin'),'Idle',8)
        back = render.icon_back(512,base,light)
        center = bones['head_8'] + [.025,.105,.09]
        top = render.render(exe,parts,aze,11,512,512,5,center,.92)
        shadow = top.getchannel('A').filter(ImageFilter.GaussianBlur(10))
        back.paste((0,17,24),(3,9,515,521),shadow)
        back.paste(top,mask=top)
        back.resize((256,256),Image.Resampling.LANCZOS).save(render.HERE/(name+'.png'))


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('source',type=Path)
    parser.add_argument('dest',type=Path)
    parser.add_argument('--portraits',action='store_true')
    args = parser.parse_args()
    main(args.source,args.dest)
    if args.portraits:
        from tempfile import TemporaryDirectory
        with TemporaryDirectory() as work:
            portraits(args.dest,work)
