"""Bundle the exact in-game meshes and textures into a standalone cinematic concept viewer.
Usage: python Art/showcase.py <directory of .bin files> <output.html>
"""
import base64, io, json, struct, sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
source, dest = map(Path, sys.argv[1:3])
names = ['Dragonite','Rayquaza','Mega','Arceus']

def enc(raw):
    return base64.b64encode(raw).decode('ascii')

def model(name):
    # Preserve the geometry, rest skeleton, textures and Dragonite's idle motion.
    # Exclude unused combat clips from the standalone viewer.
    f=io.BytesIO((source/(name+'.bin')).read_bytes())
    def number(): return struct.unpack('<i',f.read(4))[0]
    def label(): return f.read(struct.unpack('<H',f.read(2))[0]).decode()
    assert f.read(4)==b'SKY1'
    bones=number()
    for _ in range(bones):
        label(); f.seek(32,1)
    parts=number()
    for _ in range(parts):
        f.seek(number(),1);f.seek(number()*64,1);f.seek(number()*4,1)
    data=f.getvalue()[:f.tell()]
    count=number()
    keep=[]
    for _ in range(count):
        start=f.tell()
        title=label()
        duration,frames=struct.unpack('<fi',f.read(8))
        f.seek(28*bones*frames,1)
        if title.lower()=='idle': keep.append(f.getvalue()[start:f.tell()])
    assert len(f.getvalue())==f.tell()
    print(name,bones,parts,len(data))
    return enc(data+struct.pack('<i',len(keep))+b''.join(keep))

def face(name):
    f=HERE/(name+'.png')
    if not f.is_file():return ''
    return 'data:image/png;base64,'+enc(f.read_bytes())

html=(HERE/'showcase.html').read_text(encoding='utf-8-sig')
html=html.replace('/*DATA*/[]',json.dumps([model(name) for name in names]))
html=html.replace('/*FACES*/[]',json.dumps([face(name) for name in names]))
dest.parent.mkdir(parents=True,exist_ok=True)
dest.write_text(html,encoding='utf8')
print('Saved',dest,dest.stat().st_size)

