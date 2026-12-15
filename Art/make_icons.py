"""Rebuild the skill HUD sprites at 4x supersampling with Python 3, Pillow and NumPy."""
from pathlib import Path
import math
import numpy as np
from PIL import Image, ImageDraw, ImageColor, ImageFilter, ImageChops

OUT = Path(__file__).parent / "Icons"
OUT.mkdir(exist_ok=True)
S = 4
SIZE = (128*S,)*2
Y, X = np.mgrid[:SIZE[1], :SIZE[0]]/S
INK, DARK, BLUE, AQUA, LT, ICE = '051021','0a2d4a','0665a2','00ceed','68fbff','f6ffff'
DEEP, ORANGE, GOLD, VANILLA = '8e3820', 'fb8132', 'ffd459', 'fff7c3'

def rgb(c):
    return ImageColor.getrgb('#'+c)
def grad(a, b, t):
    c0,c1 = (np.array(rgb(c),dtype=float) for c in (a,b))
    return Image.fromarray((c0+(c1-c0)*np.clip(t,0,1)[...,None]).astype('uint8'))
def linear(a, b, x0=63, y0=10, x1=63, y1=120):
    u,v=x1-x0,y1-y0
    return grad(a,b,((X-x0)*u+(Y-y0)*v)/(u*u+v*v))
def radial(a, b, x, y, r):
    return grad(a,b, np.sqrt((X-x)**2+(Y-y)**2)/r)
def base(x, y, glow='095779', dark=INK):
    global im,angle
    angle=0
    im=radial(glow,dark,x,y,86)
def mapxy(x,y):
    c,s=math.cos(angle),math.sin(angle)
    return round(S*((x-64)*c-(y-64)*s+64)),round(S*((x-64)*s+(y-64)*c+64))
def path(cmd):
    # Compact notation. A tuple of six numbers defines a cubic Bezier.
    pts=[]
    for p in cmd:
        if len(p)==2: pts.append(p)
        else:
            x0,y0=pts[-1]
            x1,y1,x2,y2,x3,y3=p
            for t in np.linspace(0,1,36)[1:]:
                u=1-t
                pts.append((x0*u**3+3*x1*t*u*u+3*x2*t*t*u+x3*t**3,
                            y0*u**3+3*y1*t*u*u+3*y2*t*t*u+y3*t**3))
    return [mapxy(*p) for p in pts]
def draw(fill,pts,outline=None,width=0,glow=None):
    p=path(pts)
    m=Image.new("L",SIZE)
    ImageDraw.Draw(m).polygon(p,fill=255)
    if glow:
        c,r=glow
        mg=m.filter(ImageFilter.GaussianBlur(S*r))
        im.paste(rgb(c), mask=mg.point(lambda b: min(255, b*2)))
    if outline:
        ImageDraw.Draw(im).line(p+[p[0]],fill=rgb(outline),width=round(width*S*2),joint='curve')
    im.paste(fill if isinstance(fill,Image.Image) else rgb(fill),mask=m)
def star(x,y,r,c=VANILLA):
    draw(c,[(x,y-r),(x+r*.16,y-r*.13),(x+.72*r,y),(x+r*.14,y+r*.12),
        (x,y+r),(x-r*.13,y+r*.15),(x-.72*r,y),(x-r*.13,y-r*.12)])
def ellipse(x,y,rx,ry,n=72):
    return [(x+rx*math.cos(t),y+ry*math.sin(t)) for t in np.linspace(0,math.tau,n)]
def save(name):
    im.resize((128,128),Image.Resampling.LANCZOS).save(OUT/(name+'.png'))

# Three cuts opening along separate arcs
base(60,69,'0d5074')
for x,y in [(85,6),(118,55),(59,4),(99,80),(46,20)]:
    draw('136982',[(x,y),(x-60,y+90),(x-37,y+43)])
for x,y,w,h in [(3,8,69,90),(15,7,85,111),(39,25,83,99)]:
    def q(*coords):
        return tuple(a*w+x if i%2==0 else a*h+y for i,a in enumerate(coords))
    draw(INK,[q(-.08,1.02),q(.26,.63,.38,.07,1.06,-.02),q(.96,.16),q(.89,.22),q(.92,.23),
              q(.58,.42,.4,.88,-.08,1.02)])
    draw(linear(ICE,AQUA,x+w,y,x,y+h),[q(0,1),q(.33,.66,.37,.15,1,0),q(.84,.16),q(.86,.17),
              q(.74,.23),q(.8,.22),q(.48,.53,.35,.86,0,1)],glow=('009cd9',3))
    draw(ICE,[q(.12,.92),q(.47,.56,.49,.23,1,0),q(.6,.29,.45,.7,.12,.92)])
    draw(AQUA,[q(.35,.86),q(.65,.54),q(.75,.33)])
    draw(LT,[q(.15,.71),q(.2,.65),q(.3,.4)])
for x,y,r in [(14,50,6),(28,27,9),(85,14,5),(97,88,9),(76,103,5),(40,66,4)]:
    star(x,y,r,GOLD)
for x,y in [(90,103),(113,73),(22,35),(58,99),(47,26)]:
    draw(ORANGE,[(x,y),(x+9,y-14),(x+5,y-4)])
save("Claw")

# Lightning punch. The palm faces down, thumb tucked around the clenched fist.
base(80,62,'80431d','0c1329')
angle=-.58
for x,y,l in [(2,30,52),(-16,85,100),(-24,51,78),(33,17,55),(0,99,78),(75,107,28)]:
    draw('885028',[(x,y),(x+l,y-4),(x+l*.78,y+3)])
draw(LT,[(-18,46),(32,37),(19,30),(65,29),(48,16),(101,26),(61,24),(79,35),(37,35),(47,42)],glow=(BLUE,3))
draw(AQUA,[(13,98),(82,88),(71,100),(111,87),(91,103),(50,110),(58,101)],glow=(BLUE,3))
draw(linear('0c3754','051628'),[(-25,45),(45,46),(71,34),(96,87),(41,86),(-25,94)],INK,3)
draw('10779b',[(-20,45),(48,46),(60,51),(4,59),(17,54),(-16,54)])
draw(AQUA,[(-18,81),(41,72),(14,79),(25,79),(-8,85)])
draw(GOLD,[(-20,46),(47,41),(44,46)])
draw(linear(GOLD,ORANGE),[(42,47),(73,31),(100,32),(109,40),(112,79),(101,94),(61,92),(41,83),(35,64)],INK,3)
draw(DEEP,[(38,60),(78,57),(100,81),(97,91),(57,90),(42,82)])
draw(GOLD,[(39,48),(67,37),(87,40),(78,63),(64,69),(46,66)])
draw(VANILLA,[(42,45),(72,31),(85,33),(58,46),(47,57)])
for i,(x,y,w,h) in enumerate([(79,80,23,13),(82,64,27,15),(80,47,30,16),(75,30,31,17)]):
    def k(*p):
        return [(x+a*w,y+b*h) for a,b in p]
    draw(linear(VANILLA,ORANGE,76,25,91,99),k((0,.25),(.32,0),(.8,0),(1,.36),(.97,.83),(.71,1.07),(.12,1),(-.04,.72)),INK,1.6)
    draw(ICE if i==3 else VANILLA,k((.03,.26),(.36,0),(.82,0),(1,.36),(.67,.25),(.46,.58),(.27,.33)))
    draw(ORANGE if i==3 else DEEP,k((.62,1),(.94,.46),(.97,.83),(.71,1.07),(.12,1),(-.04,.72)))
draw(linear(VANILLA,ORANGE,68,52,68,88),[(49,65),(64,51),(78,50),(89,59),(88,68),(81,73),(69,67),(63,82),(53,86),(41,80),(36,68)],INK,2.2)
draw(VANILLA,[(48,68),(64,51),(77,51),(85,57),(69,56)])
draw(DEEP,[(43,79),(60,77),(68,62),(80,70),(70,68),(62,83),(53,86)])
draw(ICE,[(5,86),(28,65),(16,63),(58,46),(37,59),(49,60)],glow=(AQUA,2))
draw(ICE,[(92,13),(124,41),(116,39),(125,87),(109,30),(115,33)],glow=(AQUA,3))
star(104,34,13,ICE)
star(117,75,8)
star(38,30,5)
save("Punch")

# Agility. Twin vanes split a wake of speed lines.
base(76,67,'096285')
angle=-.24
for x,y,w,c in [(11,23,47,BLUE),(-7,34,79,LT),(-4,40,61,AQUA),(4,47,40,BLUE),(-13,54,58,LT),(2,63,54,ICE),(-6,76,55,AQUA),(9,86,52,BLUE),(17,97,41,LT),(35,106,40,BLUE)]:
    draw(c,[(x,y),(x+w,y-3),(x+w+6,y+3)])
draw(linear(ICE,AQUA,40,35,40,100),[(18,30),(51,34),(85,64),(45,97),(8,101),(53,64),(40,52),(47,52)],INK,3,('006f96',4))
draw(BLUE,[(8,101),(60,68),(85,64),(45,97)])
draw(LT,[(22,97),(57,81),(38,95)])
draw(linear(VANILLA,GOLD,50,10,90,90),[(36,13),(73,21),(120,64),(68,109),(30,115),(84,64),(64,45),(75,47)],INK,4,('069abb',5))
draw(ORANGE,[(30,115),(93,68),(120,64),(68,109)])
draw(GOLD,[(48,109),(91,87),(67,105)])
draw(ICE,[(36,13),(73,21),(120,64),(70,28)])
draw('ea9b30',[(75,47),(92,55),(65,37)])
star(114,64,11,ICE)
star(83,16,5)
star(95,101,6)
save("Agility")

# Beam. A central white core and opposing elliptical shock fronts.
base(41,83,'028196','05122a')
angle=-.64
for y in [20,44,83,100]:
    draw(BLUE,[(17,y),(158,y-16 if y<55 else y+18),(89,y)])
for radius in (44,36):
    draw('0082be' if radius==44 else '082848',ellipse(35,64,radius*.55,radius))
draw(AQUA,ellipse(35,64,21,38),glow=(AQUA,5))
draw('093655',ellipse(32,64,19,35))
draw(AQUA,ellipse(65,64,16,50),glow=('006eae',4))
draw('072342',ellipse(68,64,15,47))
draw(GOLD,ellipse(87,64,10,37))
draw('10354d',ellipse(90,64,10,36))
draw(AQUA,[(17,63),(48,48),(159,28),(159,100),(46,78)],glow=('0085d9',7))
draw(LT,[(28,63),(159,38),(159,90)])
draw(ICE,[(30,63),(159,46),(159,82)],glow=(LT,3))
draw(ICE,ellipse(35,64,12,15),glow=(AQUA,6))
draw(ICE,[(8,64),(29,59),(20,43),(34,55),(37,17),(43,58),(84,64),(41,69),(37,111),(32,72),(15,89),(27,69)])
draw(ICE,[(61,15),(44,28,45,103,62,113),(50,96,52,33,61,15)])
for x,y,r in [(14,44,5),(29,27,6),(84,32,8),(96,101,5),(55,89,5)]:
    star(x,y,r)
draw(GOLD,[(58,40),(139,17),(113,18)])
draw(GOLD,[(58,87),(141,111),(133,99)])
save("Beam")

# Draco Meteor. The main falling mass is split by incandescent seams.
base(50,74,'9e3424','180f26')
angle=-.87
for x,y,r in [(76,27,8),(89,104,10),(29,106,5)]:
    draw('ff5827',[(x-3,y-r),(x+55,y-r),(x+23,y-1),(x+43,y),(x-3,y+r)],glow=('b73729',4))
    draw(GOLD,ellipse(x-3,y,r,r))
    draw(DEEP,[(x-r,y-r*.1),(x-1,y-r*.8),(x+5,y),(x+1,y+r*.65),(x-r,y+r*.3)])
    draw(VANILLA,[(x,y-r*.6),(x+26,y-r*.3),(x+5,y)])
draw('ec3c2b',[(13,54),(29,29),(72,36),(59,29),(151,39),(117,49),(162,50),(162,82),(101,86),(110,81),(44,99),(21,89),(9,72)],glow=('d0351c',5))
draw(ORANGE,[(13,55),(33,34),(81,42),(75,36),(151,49),(108,52),(147,55),(131,66),(153,68),(89,77),(100,79),(39,96),(14,86)])
draw(GOLD,[(8,65),(20,43),(49,38),(105,50),(78,50),(154,63),(85,68),(107,71),(47,91),(25,87),(15,82)],glow=('ff8420',4))
draw(VANILLA,[(18,47),(47,41),(94,54),(80,57),(119,61),(59,75),(66,77),(33,90),(19,85),(10,64)])
draw('ff6620',[(10,63),(22,45),(48,39),(69,54),(65,73),(47,89),(24,87),(13,78)])
draw('31152b',[(10,63),(23,46),(36,43),(45,54),(29,65),(31,77),(14,76)])
draw('853136',[(10,63),(23,46),(36,43),(32,54)])
draw('411222',[(40,42),(48,40),(67,54),(64,65),(54,66),(49,54)])
draw('843128',[(34,64),(47,56),(51,69),(63,69),(47,83),(36,78)])
draw('240e24',[(34,64),(45,63),(51,69),(63,69),(47,83),(36,78)])
draw('411228',[(16,79),(32,80),(47,88),(25,86)])
for x,y in [(45,25),(95,91),(16,37),(52,109),(7,90),(110,36),(23,94)]:
    draw(GOLD,[(x-4,y+2),(x+7,y-3),(x,y+3)])
star(58,46,10,ICE)
save("Meteor")

# Flight. Swept bat wing with a hooked carpal spur and scalloped membranes.
base(63,77,'0b5368')
for x,y in [(8,62),(23,90),(110,87),(78,104),(38,103),(6,91),(15,103)]:
    draw('0f7291',[(x,y+27),(x+8,y),(x+5,y+22)])
draw(linear(AQUA,BLUE),[(12,90),(35,38),(81,20),(119,12),(96,41,95,60,108,65),(84,62,74,74,82,86),(55,79,51,95,54,108),(35,93,24,102,22,117)],INK,4,('12a3bb',4))
draw(linear('6bffff','02829b'),[(15,87),(52,39),(112,19),(91,40,84,45,95,59),(67,51,67,70,70,80),(50,70,45,88,45,98),(34,88,22,89,22,109)])
draw(INK,[(14,89),(34,33),(72,19),(62,29),(122,8),(54,46),(108,65),(49,52),(82,86),(44,57),(54,108),(37,67),(22,117)])
draw(linear(ICE,AQUA),[(17,89),(37,36),(65,22),(56,34),(120,10),(50,43),(108,65),(44,50),(82,86),(39,55),(54,108),(35,65),(22,117)])
draw(linear(VANILLA,GOLD,58,25,60,76),[(7,92),(35,34),(75,17),(64,27),(123,7),(43,43),(21,90),(22,115)])
draw(ORANGE,[(7,92),(33,49),(20,86),(22,115)])
draw(ICE,[(7,92),(35,34),(75,17),(39,38)])
star(37,38,15,ICE)
star(88,95,8,GOLD)
star(65,108,4)
star(16,46,6)
save("Flight")
