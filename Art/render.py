"""Render the four Boyce's Mod game meshes and generate the mod portraits and cover.

    python Art/render.py path/to/baked_models path/to/BoycesMod.png

Requires Python 3.10+, Pillow, NumPy and a C++17 compiler. No renderer library
or network access required. The same bind positions and PNGs feed the game.
"""
import argparse, io, math, os, struct, shutil, subprocess, tempfile
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = Path(__file__).resolve().parent
NAMES = ['Dragonite','Rayquaza','Mega','Arceus']


def pose(values,parents):
    m=np.zeros((len(values),4,4))
    for i,(tx,ty,tz,x,y,z,w) in enumerate(values):
        m[i]=[[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+w*y),tx],
              [2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-w*x),ty],
              [2*(x*z-w*y),2*(y*z+w*x),1-2*(x*x+y*y),tz],
              [0,0,0,1]]
        if parents[i]>=0:m[i]=m[parents[i]]@m[i]
    return m


def load(path,clip=None,frame=0):
    parts,keys,parents,rest=[],[],[],[]
    with path.open('rb') as f:
        assert f.read(4)==b'SKY1'
        def I():
            return struct.unpack('<i',f.read(4))[0]
        for _ in range(I()):
            keys.append(f.read(struct.unpack('<H',f.read(2))[0]).decode('utf8'))
            parents.append(I())
            rest.append(struct.unpack('<7f',f.read(28)))
        transforms=pose(rest,parents)
        for _ in range(I()):
            png=f.read(I())
            img=Image.open(io.BytesIO(png)).convert('RGBA')
            n=I()
            v=np.frombuffer(f.read(64*n),'<f4').reshape(n,16)
            idx=np.frombuffer(f.read(I()*4),'<i4')
            assert idx.max()<n and np.isfinite(v).all()
            parts.append((img,v,idx))
        if clip is not None:
            for _ in range(I()):
                key=f.read(struct.unpack('<H',f.read(2))[0]).decode('utf8')
                duration,count=struct.unpack('<fi',f.read(8))
                raw=f.read(count*len(keys)*28)
                if clip=='?':
                    print(key,round(duration,2),count)
                if key==clip:
                    local=np.frombuffer(raw,'<f4').reshape(count,len(keys),7)[frame].astype(float)
                    bone=pose(local,parents)
                    matrices=bone @ np.linalg.inv(transforms)
                    transforms=bone
                    for j,(img,v,idx) in enumerate(parts):
                        skin=(matrices[v[:,8:12].view('<i4')] * v[:,12:,None,None]).sum(axis=1)
                        points=v.copy()
                        points[:,:3]=(skin[:,:3,:3] @ v[:,:3,None])[...,0] + skin[:,:3,3]
                        points[:,3:6]=(skin[:,:3,:3] @ v[:,3:6,None])[...,0]
                        parts[j]=(img,points,idx)
                    break
            else:
                if clip!='?':raise ValueError(f'Unknown clip {clip}')
    parts=[(img,v[:,:8],idx) for img,v,idx in parts]
    bones=dict(zip(keys,transforms[:,:3,3]))
    return parts,bones


def compiler(work):
    src=HERE/'render.cpp'
    work=Path(work).resolve()
    dst=work/('render.exe' if os.name=='nt' else 'render')
    if dst.exists() and dst.stat().st_mtime>=src.stat().st_mtime:return dst
    if os.name=='nt':
        cmd=f'cl.exe /nologo /EHsc /O2 /fp:fast /std:c++17 "{src}" /Fe:render.exe'
        if not shutil.which('cl.exe'):
            roots=[Path(os.environ[k])/'Microsoft Visual Studio' for k in ('ProgramFiles(x86)','ProgramFiles') if k in os.environ]
            vc=[f for r in roots for f in r.glob('*/*/VC/Auxiliary/Build/vcvars64.bat')]
            if not vc:raise RuntimeError('Build with Visual Studio C++ Build Tools or use a Developer terminal.')
            cmd=f'call "{sorted(vc)[-1]}" >nul && '+cmd
        subprocess.run(cmd,shell=True,cwd=work,check=True)
    else:
        subprocess.run([os.getenv('CXX','c++'),'-O3','-std=c++17','-pthread',src,'-o',dst],cwd=work,check=True)
    return dst


def project(parts,az,el):
    a,b=np.deg2rad((az,el))
    eye=np.array((np.sin(a)*np.cos(b),np.sin(b),np.cos(a)*np.cos(b)))
    right=np.array((np.cos(a),0,-np.sin(a)))
    up=np.cross(eye,right)
    axes=np.stack((right,up,eye))
    loc=np.vstack([v[:,:3] for img,v,idx in parts]) @ axes.T
    return axes,loc


def render(exe,parts,az,el,width,height,spp,center=None,span=None):
    pieces=[struct.pack('<i',len(parts))]
    for img,v,idx in parts:
        pieces.extend((struct.pack('<ii',*img.size),img.tobytes(),struct.pack('<i',len(v)),
                       np.asarray(v,dtype='<f4').tobytes(),struct.pack('<i',len(idx)),np.asarray(idx,dtype='<i4').tobytes()))
    if center is None:
        axes,loc=project(parts,az,el)
        center=(loc.min(0)+loc.max(0))*.5@axes
        dx,dy,dz=np.ptp(loc,axis=0)
        span=max(dx*height/width,dy)*1.055
    out=subprocess.run([exe,*map(str,(width,height,spp,az,el,span,*center))],input=b''.join(pieces),check=True,capture_output=True).stdout
    return Image.frombytes('RGBA',(width,height),out)


def preview(exe,models,work,spp=3):
    listing=[]
    for name in NAMES:
        if name not in models:continue
        parts,bones=models[name]
        p=np.vstack([v[:,:3] for img,v,idx in parts])
        print(name,np.round(p.min(0),3),np.round(p.max(0),3),len(parts),'parts,',len(bones),'bones')
        print({k:np.round(x,3).tolist() for k,x in bones.items() if any(q in k.lower() for q in ['head','jaw','nose','eye_','face'])})
        imgs=[render(exe,parts,az,8,360,350,spp) for az in (0,45,91,170)]
        sheet=Image.new('RGB',(4*360,350),'#1c3642')
        for j,img in enumerate(imgs):sheet.paste(img,(j*360,0),img)
        sheet.save(work/(name+'-test.png'))
        listing.append(sheet)
    if listing:
        contact=Image.new('RGB',(1440,350*len(listing)))
        for i,img in enumerate(listing):contact.paste(img,(0,i*350))
        contact.save(work/'contact.png')


def by_model(folder,portrait=False):
    models={n:load(folder/(n+'.bin')) for n in NAMES}
    models['Dragonite']=load(folder/'Dragonite.bin','Beam',30 if portrait else 19)
    return models


def rgb(data):
    return Image.fromarray(np.uint8(np.clip(data,0,255)))


def coords(w,h):
    x=np.linspace(0,1,w,dtype=np.float32)[None,:]
    y=np.linspace(0,1,h,dtype=np.float32)[:,None]
    return x,y


def tone(a,col):
    return a[...,None]*np.asarray(col,np.float32)


def halo(x,y,u,v,dx,dy):
    return np.exp(-((x-u)/dx)**2-((y-v)/dy)**2)


def diamond(d,x,y,w,h,fill):
    d.polygon([(x,y-h),(x+w*.21,y-h*.20),(x+w,y),(x+w*.21,y+h*.20),(x,y+h),
               (x-w*.21,y+h*.20),(x-w,y),(x-w*.21,y-h*.20)],fill)


def icon_back(size,base,light):
    x,y=coords(size,size)
    rng=np.random.default_rng(441)
    diffuse=halo(x,y,.35,.54,.65,.5)*.68 + halo(x,y,.05,.08,.65,.24)*.2
    beam=(y+x*.74)%1
    lines=.045*(beam<.15)+.2*(beam<.008)+.07*((beam>.18)&(beam<.20))
    colors=tone(diffuse+lines,base) + tone(halo(x,y,.59,.50,.34,.35),light)*.75
    colors+=[5,15,23]
    colors+=rng.normal(0,2,colors.shape[:2])[...,None]
    back=rgb(colors)
    d=ImageDraw.Draw(back,'RGBA')
    r=size*.43
    for rad,weight,a in [(r,2,95),(r+8,1,85)]:
        d.ellipse((size*.5-rad,size*.51-rad,size*.5+rad,size*.51+rad),outline=(*light,a),width=weight)
    for i in range(90):
        px,py=rng.uniform(0,size,2)
        t=(.7+rng.random()**4*1.8)*size/256
        diamond(d,px,py,t,t*1.52,(*light,int(rng.uniform(70,222))))
    return back


def portraits(exe,models,spp):
    config={
        'Dragonite': (31,6,'head_17',(0,.080,.135),1.06,(38,138,172),(247,198,121)),
        'Rayquaza':  (39,11,'Head_037',(0,.025,.245),1.01,(0,135,135),(150,255,212)),
        'Mega':      (38,9,'Head_053',(0,.012,.26),1.06,(11,127,104),(255,208,104)),
        'Arceus':    (59,1,'Head_044',(0,.055,-.012),1.012,(102,83,161),(255,218,145)),
          'Haxorus':   (44,5,'Head',(0,.065,.105),.87,(104,26,46),(255,178,81)),
    }
    squares={}
    for name,(az,el,bone,offset,span,base,light) in config.items():
        if name not in models:continue
        parts,bones=models[name]
        center=bones[bone]+offset
        size=512
        back=icon_back(size,base,light)
        img=render(exe,parts,az,el,size,size,spp,center,span)
        shadow=img.getchannel('A').filter(ImageFilter.GaussianBlur(10))
        back.paste((0,17,24),(3,9,size+3,size+9),shadow)
        back.paste(img,mask=img)
        squares[name]=back.resize((256,256),Image.Resampling.LANCZOS)
    return squares


def package_icon(portrait):
    img=portrait.resize((512,512),Image.Resampling.LANCZOS)
    d=ImageDraw.Draw(img,'RGBA')
    for inset,weight,color in [(0,14,'#061923'),(9,5,'#ffdc83'),(20,1,'#efa947')]:
        d.rectangle((inset,inset,511-inset,511-inset),outline=color,width=weight)
    for px in [14,498]:
        for py in [14,498]:
            diamond(d,px,py,26,31,'#fff7cf')
    return img.resize((256,256),Image.Resampling.LANCZOS)



def formation(exe,models,w,h,spp):
    slots=[
        ('Rayquaza',-37,12,(.358,.373),.664),
        ('Mega',39,10,(.69,.37),.667),
        ('Dragonite',-31,4,(.171,.68),.563),
        ('Arceus',39,-1,(.834,.679),.575),
    ]
    for name,az,el,(u,t),height in slots:
        parts=models[name][0]
        axes,loc=project(parts,az,el)
        if name in ('Rayquaza','Mega'):
            angle=math.radians(2 if name=='Rayquaza' else 9)
            c,s=math.cos(angle),math.sin(angle)
            m=axes.T @ np.array([[c,-s,0],[s,c,0],[0,0,1]]) @ axes
            parts=[(i,v.copy(),idx) for i,v,idx in parts]
            for im,v,idx in parts:
                v[:,:3]=(v[:,:3]-[0,1.4,0])@m.T+[0,1.4,0]
                v[:,3:6]=v[:,3:6]@m.T
            axes,loc=project(parts,az,el)
        dx,dy,dz=np.ptp(loc,axis=0)
        sz=(round(h*height*dx/dy),round(h*height))
        im=render(exe,parts,az,el,*sz,spp)
        x0,y0=round(w*u-sz[0]*.5),round(h*t-sz[1]*.5)
        yield name,im,x0,y0



def nebula(w,h):
    rng=np.random.default_rng(30981)
    x,y=coords(w,h)
    cloud=np.zeros((h,w),np.float32)
    streak=cloud.copy()
    for j in range(9):
        n=7*2**j
        values=rng.normal(size=(n,n*2)).astype(np.float32)
        cloud+=np.asarray(Image.fromarray(values).resize((w,h),Image.Resampling.BICUBIC))*(.66**j)
        if j<6:
            stripes=Image.fromarray(rng.normal(size=(n,1)).astype(np.float32)).resize((h+w,1),Image.Resampling.BICUBIC)
            streak+=np.asarray(stripes)[0,((y*h+x*w*.55)).astype(int)]*(.76**j)
    fog=np.clip((cloud+.34*streak)*.335+.75,.02,2)
    r=np.hypot((x-.5)*w/h,y-.391)
    base=tone(np.ones_like(r),(4,12,25))
    base+=tone(.12+fog*.45,(5,22,32))
    base+=tone(halo(x,y,.6,.31,.39,.36)*(.70+.26*streak+.23*cloud),(1,71,55))
    base+=tone(halo(x,y,.172,.48,.26,.29)*(.23+.46*fog),(154,85,29))
    base+=tone(halo(x,y,.836,.57,.23,.26)*(.3+.63*fog),(51,68,103))
    base+=tone(np.exp(-((r-.29)/.118)**2)*(.12+.5*fog),(13,61,50))
    base+=tone(np.exp(-((r-.292)/.012)**2),(14,26,16))
    base+=tone(halo(x,y,.507,.363,.125,.20),(8,43,37))
    base+=tone(halo(x,y,.475,.701,.65,.088)*(.4+fog*.65),(55,91,95))
    base*=np.clip(((.94-y)*6+.1),.26,1)[...,None]
    # Four ridgelines divided by layers of low cloud.
    for i,(alt,col) in enumerate([(.701,(24,49,70)),(.764,(16,34,53)),(.84,(10,23,40)),(.924,(4,12,25))]):
        z=np.zeros(w,np.float32)
        for j in range(7):
            n=25*2**j
            z+=np.interp(x[0],np.linspace(0,1,n),rng.normal(size=n))*.04*.56**j
        edge=alt+z-.115*abs(x-.5)-.06*np.cos(x*6.28)
        mask=y>edge
        layer=tone(np.maximum(0,.6+fog*.45+(edge-y)*3.),col)
        base[mask]=layer[mask]
    base+=tone(halo(x,y,.148,.856,.164,.08)*fog,(67,44,17))
    base+=tone(halo(x,y,.849,.885,.207,.101)*fog,(23,55,79))
    base+=tone(rng.normal(size=(h,w)).astype(np.float32),(1.3,1.3,1.3))
    im=rgb(base)
    d=ImageDraw.Draw(im,'RGBA')
    # Long slivers of light and dust in front of the distant nebula.
    for i in range(25):
        x0,y0=rng.uniform([0,.02],[1,.56])*[w,h]
        s=float(rng.uniform(.02,.25))*h
        width=rng.uniform(.0005,.0023)*h
        color=(255,219,153) if i%2 else (140,251,253)
        d.polygon([(x0,y0),(x0+width,y0+width),(x0+s,y0-s*.55)],(*color,int(rng.uniform(27,138))))
    dust(d,w,h,rng,1200)
    # Concentric orbital marks, with a small navigation star at the centre.
    cx,cy=w*.5,h*.391
    for val,thick,a in [(.259,.001,60),(.282,.0014,104),(.292,.0025,174),(.305,.0009,58),(.395,.0009,49)]:
        rr=h*val
        d.ellipse((cx-rr,cy-rr,cx+rr,cy+rr),outline=(255,221,146,a),width=max(1,round(thick*h)))
    for i,t in enumerate(np.arange(0,360,4)):
        a=math.radians(t)
        dx,dy=math.cos(a)*h,math.sin(a)*h
        x0,y0=cx+.292*dx,cy+.292*dy
        rr=.009 if i%3 else .018
        d.line((x0,y0,x0+rr*dx,y0+rr*dy),fill=(255,230,170,144),width=max(1,round(h*.0013)))
        if i%15==0:diamond(d,x0,y0,h*.007,h*.014,'#ffedbb')
    for ww,hh,alpha in [(.129,.001,95),(.048,.074,78),(.03,.053,130),(.013,.03,239)]:
        diamond(d,cx,cy,ww*h,hh*h,(255,225,155,alpha))
    for rad in [.047,.053,.134]:
        rr=h*rad
        d.ellipse((cx-rr,cy-rr,cx+rr,cy+rr),outline=(255,221,146,117 if rad<.06 else 44))
    return im


def dust(d,w,h,rng,count,front=False):
    for i in range(count):
        px,py=rng.uniform([0,.33 if front else 0],[1,1])*[w,h]
        if .3*w<px<.7*w and py>.74*h:continue
        temp=float(rng.random())
        tint=(255,211,123) if px<w*.48 or temp<.4 else (161,255,244)
        radius=h*(.00045+.00135*temp**4)
        if front:radius*=1.61
        if i%34==0:
            diamond(d,px,py,radius*3.6,radius*7,(*tint,192))
        elif front:
            d.polygon([(px-radius,py+radius),(px+radius,py),(px+radius*4,py-radius*4)],
                      (*tint,int(rng.uniform(48,197))))
        else:
            d.ellipse((px-radius,py-radius,px+radius,py+radius),(*tint,int(rng.uniform(41,187))))


def signature(im):
    # Hand-lettered bevelled wordmark based on a 10-unit cap height.
    letters={
        'B':(8,[(0,0),(6.6,0),(8,1.4),(8,4.1),(7,5),(8,6),(8,8.6),(6.6,10),(0,10)],
             [(2.3,2),(5.6,2),(5.6,4),(2.3,4)],[(2.3,6),(5.6,6),(5.6,8),(2.3,8)]),
        'C':(8,[(1.6,0),(8,0),(8,2.15),(2.4,2.15),(2.4,7.85),(8,7.85),(8,10),(1.6,10),(0,8.4),(0,1.6)]),
        'E':(8,[(0,0),(8,0),(8,2.15),(2.4,2.15),(2.4,4),(6.8,4),(6.8,6),(2.4,6),(2.4,7.85),(8,7.85),(8,10),(0,10)]),
        "'":(2.3,[(0,0),(2.3,0),(2.3,1.9),(.9,3.45),(0,3.45),(.55,1.9),(0,1.9)]),
        'M':(10,[(0,0),(2.4,0),(5,4.2),(7.6,0),(10,0),(10,10),(7.6,10),(7.6,4.3),(5,8.2),(2.4,4.3),(2.4,10),(0,10)]),
        'D':(8,[(0,0),(6,0),(8,2),(8,8),(6,10),(0,10)],[(2.4,2.2),(5.6,2.2),(5.6,7.8),(2.4,7.8)]),
        'S':(8,[(8,0),(1.7,0),(0,1.6),(0,4.6),(1.3,5.9),(5.7,5.9),(5.7,7.8),(0,7.8),
                 (-.75,10),(6.6,10),(8,8.5),(8,5.4),(6.6,3.9),(2.3,3.9),(2.3,2.15),(7.3,2.15)]),
        'K':(8,[(0,0),(2.4,0),(2.4,4.2),(5.8,0),(8.65,0),(4.8,4.8),(8.5,10),(5.5,10),
                  (2.4,5.6),(2.4,10),(0,10)]),
        'Y':(9,[(0,0),(2.7,0),(4.5,3.75),(6.45,0),(9.1,0),(5.65,6.04),(5.65,10),(3.25,10),(3.25,6.1)]),
        'T':(8,[(0,0),(8,0),(8,2.15),(5.15,2.15),(5.15,10),(2.7,10),(2.7,2.15),(-.65,2.15)]),
        'R':(8,[(0,0),(6.5,0),(8,1.46),(8,5.13),(6.25,6.6),(8.3,10),(5.6,10),(3.64,6.76),
                 (2.36,6.76),(2.36,10),(0,10)],[(2.36,2.15),(5.66,2.15),(5.66,4.65),(2.36,4.65)]),
        'I':(2.35,[(0,0),(2.35,0),(2.35,10),(0,10)]),
        'O':(8.3,[(1.6,0),(6.75,0),(8.3,1.5),(8.3,8.5),(6.75,10),(1.6,10),(0,8.5),(0,1.5)],
             [(2.36,2.15),(5.94,2.15),(5.94,7.85),(2.36,7.85)]),
    }
    w,h=im.size
    # Supersample the mark to keep the bevel and decorative rules sharp.
    mask=Image.new('L',(2250,320))
    d=ImageDraw.Draw(mask)
    left=142
    for char in "BOYCE'S MOD":
        if char==' ':
            left+=51
            continue
        size,*contours=letters[char]
        for i,points in enumerate(contours):
            d.polygon([(left+(x-.19*y+1)*20,45+y*20) for x,y in points],fill=255 if i==0 else 0)
        left+=20*(size+.95)
    ini,top,end,bottom=mask.getbbox()
    mask=mask.crop((ini-3,top-3,end+3,bottom+3))
    width=round(w*.49)
    height=round(width*mask.height/mask.width)
    mask=mask.resize((width,height),Image.Resampling.LANCZOS)
    u,v=coords(width,height)
    grad=tone(np.ones_like(v+u),(255,250,210))
    grad-=tone(np.clip(v+.13*u,0,1)**2,(6,53,103))
    grad+=tone(halo(u,v,.16,.32,.31,.43),(0,11,53))
    grad-=tone(((v+u*.11)>.635).astype(float),(7,17,16))
    left=(w-width)//2
    y=round(.846*h-height*.5)
    for pos,col in [(h*.009,(0,9,15)),(.005*h,(134,85,35)),(.003*h,(202,139,62))]:
        im.paste(col,(left,y+int(pos),left+width,y+height+int(pos)),mask)
    im.paste(rgb(grad),(left,y),mask)
    d=ImageDraw.Draw(im,'RGBA')
    for sign in [-1,1]:
        for t in [.06,.092]:
            x=w*.5
            y=h*.938
            d.line((x+sign*.013*w,y,x+sign*t*w,y),fill=(255,217,146,167),width=max(1,h//610))
    for dist in [-1,0,1]:
        diamond(d,w*(.5+.011*dist),.938*h,.0045*h,.008*h,(255,227,175,250))


def cover(exe,models,w,h,spp):
    scene=lunar(nebula(w,h))
    for name,im,x,y in formation(exe,models,w,h,spp):
        shadow=im.getchannel('A').filter(ImageFilter.GaussianBlur(h*.011)).point(lambda a:a*.84)
        scene.paste((0,12,18),(x,y+round(.013*h),x+im.width,y+im.height+round(.013*h)),shadow)
        scene.paste(im,(x,y),im)
    dust(ImageDraw.Draw(scene,'RGBA'),w,h,np.random.default_rng(229),125,True)
    signature(scene)
    return scene



def lunar(im):
    # A partial eclipse above the left-hand peaks, with a fine atmospheric rim.
    w,h=im.size
    x,y=coords(w,h)
    dx,dy=(x-.145)*w/h,y-.208
    r=np.hypot(dx,dy)
    size=.087
    hoop=np.exp(-abs(r-size)*135)
    ring=np.exp(-abs(r-size)*600)
    rim=np.clip((np.hypot(dx+.016,dy+.009)-size)*380,0,1)
    color=np.asarray(im).astype(np.float32)
    color+=tone(np.exp(-(r**2)*55),(46,27,8))
    color+=tone(hoop,(72,52,21))
    color+=tone(ring,(123,111,71))
    color+=tone(np.clip(1-(np.maximum(.0,r-size)*390),0,1)*rim,(129,85,45))
    dark=1-(np.clip((size-r)*210,0,1)*(1-rim))
    color=color*(.04+.96*dark[...,None])+tone(1-dark,(9,22,30))
    color+=tone(halo(x,y,.181,.265,.017,.026),(83,45,14))
    return rgb(color)


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('models',type=Path,help='Directory of SKY1 binaries')
    parser.add_argument('output',type=Path,help='Output cover PNG')
    parser.add_argument('--portraits',type=Path,default=HERE,help='Directory for game portrait icons')
    parser.add_argument('--preview',action='store_true',help='Render four orthographic views of each character')
    parser.add_argument('--cover-only',action='store_true',help='Leave the portrait files unchanged')
    parser.add_argument('--quick',action='store_true',help='Use fewer samples and a smaller resolution')
    opt=parser.parse_args()
    opt.output.parent.mkdir(parents=True,exist_ok=True)
    with tempfile.TemporaryDirectory() as work:
        exe=compiler(work)
        if opt.preview:
            preview(exe,by_model(opt.models),opt.output.parent,5)
            return
        if not opt.cover_only:
            opt.portraits.mkdir(parents=True,exist_ok=True)
            faces=portraits(exe,by_model(opt.models,True),6 if opt.quick else 56)
            faces['icon']=package_icon(faces['Rayquaza'])
            for name,img in faces.items():img.save(opt.portraits/(name+'.png'))
        dims=(1200,680,6) if opt.quick else (2160,1224,56)
        cover(exe,by_model(opt.models),*dims).save(opt.output)


if __name__=='__main__':
    main()

