"""Rig the supplied unskinned Haxorus GLB and export its game mesh and portrait."""
from pathlib import Path
import struct
import sys
import tempfile
import numpy as np
from bake import Model, write_name, write_meshes
from PIL import Image

class ShinyHaxorus(Model):
    def picture(self,index):
        # Bake the material variant into the runtime mesh. Preserve the iris,
        # surface highlights, dark seams, UV layout and alpha of the source.
        pixels=np.array(super().picture(index))
        r,g,b=pixels[:,:,:3].astype(float).transpose(2,0,1)
        red=np.clip((r-g-24)/40,0,1)*np.clip((b-g+5)/12,0,1)
        plate=np.clip((g-b-18)/30,0,1)
        value=.26*r+.64*g+.10*b
        graphite=(value[...,None]*[.78,.84,.95])
        armor=np.maximum(0,(value[...,None]-80)*[.69,.76,.85]+[11,13,18])
        base=graphite+(armor-graphite)*plate[...,None]
        crimson=np.stack([1.38*r+12,g*.52,b*.84],axis=2)
        pixels[:,:,:3]=np.clip(base+(crimson-base)*red[...,None],0,255)
        return Image.fromarray(pixels)

def components(m, points):
    # Weld UV seams for classification only. The original vertices and UVs go
    # into the game unchanged, with identical weights either side of each seam.
    _,index=np.unique(points.round(4),axis=0,return_inverse=True)
    index=index.ravel()
    parent=np.arange(len(index))
    def root(i):
        while i!=parent[i]:
            parent[i]=parent[parent[i]]
            i=parent[i]
        return i
    offset=0
    for face in m.faces:
        for a,b,c in index[m.read(face['indices']).astype(int).reshape(-1,3)+offset]:
            parent[root(a)]=root(b)
            parent[root(c)]=root(b)
        offset+=len(m.read(face['attributes']['POSITION']))
    ids=np.array([root(i) for i in index])
    return sorted([np.flatnonzero(ids==v) for v in set(ids)],key=len,reverse=True)

def rig(src,out):
    m=ShinyHaxorus(src,static=True)
    transforms=m.globals(m.local)
    frame=transforms[2]
    assert len(m.faces)==2 and np.allclose(frame,transforms[3])
    pos=m.attr('POSITION') @ frame[:3,:3].T + frame[:3,3]
    pos=(pos-[0,pos[:,1].min(),0])*[-1,1,1]*2.4/np.ptp(pos[:,1])
    norm=m.attr('NORMAL') @ frame[:3,:3].T * [-1,1,1]
    norm/=np.linalg.norm(norm,axis=1)[:,None]
    groups=components(m,pos)
    if list(map(len,groups))!=[3156,2148,528,528,498,496,156,84]:
        raise ValueError("Unexpected topology for the supplied Haxorus model")
    names=[]; anchors=[]; parents=[]
    def bone(name,parent,x,y,z):
        parents.append(names.index(parent) if parent else -1)
        names.append(name); anchors.append(np.array([x,y,z]))
    bone('Hip',None,0,.84,-.10)
    bone('Chest','Hip',0,1.09,-.05)
    bone('Neck','Chest',0,1.57,-.04)
    bone('Head','Neck',0,2.01,.117)
    for side,s in [('L',-1),('R',1)]:
        bone(side+'Arm','Chest',.248*s,1.494,-.06)
        bone(side+'Elbow',side+'Arm',.579*s,1.478,-.06)
        bone(side+'Hand',side+'Elbow',.864*s,1.48,-.06)
        bone(side+'Thigh','Hip',.36*s,.84,-.10)
        bone(side+'Knee',side+'Thigh',.36*s,.41,.145)
        bone(side+'Foot',side+'Knee',.36*s,.11,-.09)
    for i,z in enumerate([-.34,-.7,-1.05,-1.39,-1.73]):
        bone('Tail'+str(i),'Tail'+str(i-1) if i else 'Hip',0,.7,z)
    weights=np.zeros((len(pos),len(names)))
    def smooth(x,a,b):
        t=np.clip((x-a)/(b-a),0,1)
        return t*t*(3-2*t)
    for group,ids in enumerate(groups):
        for v in ids:
            x,y,z=pos[v]
            s='L' if x<0 else 'R'
            x=abs(x)
            def put(name,w):
                weights[v,names.index(name)]+=w
            if group in (2,3,4,5):
                wrist=smooth(x,.826,.888)
                elbow=smooth(x,.53,.625)
                put(s+'Hand',wrist)
                put(s+'Elbow',elbow-wrist)
                put(s+'Arm',1-elbow)
            elif group in (1,7):
                head=max(smooth(y,1.88,2.02),smooth(z,.21,.33)*smooth(y,1.81,1.92))
                put('Head',head)
                put('Neck',(1-head)*smooth(y,1.47,1.68))
                put('Chest',(1-head)*(1-smooth(y,1.47,1.68)))
            elif group==6:
                put('Chest',1)
            else:
                # Blend the thick thigh into the pelvis, keeping the belly and
                # the middle of the tail rigid when a foot swings behind it.
                leg=smooth(x,.183,.346)*(1-smooth(y,.79,1.07))*smooth(z,-.49,-.28)
                if y<.4: leg=1
                foot=1-smooth(y,.108,.216)
                calf=1-smooth(y,.34,.53)
                put(s+'Foot',leg*foot)
                put(s+'Knee',leg*(calf-foot))
                put(s+'Thigh',leg*(1-calf))
                tail=smooth(-z,.28,.65)*(1-smooth(y,.98,1.18))*(1-leg)
                segment=np.interp(-z,[.5,.86,1.2,1.55,1.89],range(5))
                i=min(int(segment),3)
                put('Tail'+str(i),tail*(1-segment+i))
                put('Tail'+str(i+1),tail*(segment-i))
                chest=smooth(y,.89,1.28)
                put('Chest',(1-leg-tail)*chest)
                put('Hip',(1-leg-tail)*(1-chest))
    indices=np.argsort(-weights,axis=1)[:,:4]
    w=np.take_along_axis(weights,indices,axis=1)
    assert np.min(w)>=0 and np.min(w.sum(axis=1))>.999
    w/=w.sum(axis=1,keepdims=True)
    with out.open('wb') as f:
        f.write(struct.pack('<4si',b'SKY1',len(names)))
        for name,p,b in zip(names,parents,anchors):
            write_name(f,name)
            f.write(struct.pack('<i7f',p,*(b-anchors[p] if p>=0 else b),0,0,0,1))
        write_meshes(f,m,pos,norm,indices,w)
        f.write(struct.pack('<i',0))
    print(len(names),'joints,',len(pos),'vertices')

if __name__=='__main__':
    from render import compiler,load,portraits
    here=Path(__file__).resolve().parent
    out=here.parent/'Models'/'Haxorus.bin'
    rig(Path(sys.argv[1]),out)
    with tempfile.TemporaryDirectory() as temp:
        portraits(compiler(temp),{'Haxorus':load(out)},36)['Haxorus'].save(here/'Haxorus.png')

