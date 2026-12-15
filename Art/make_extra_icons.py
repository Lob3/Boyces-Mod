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


MINT, JADE, GREEN, EMERALD, PINE = 'b4ffdd','38f798','14ba76','007957','053433'
LILAC, PURPLE, BROWN = 'f6b9ff','9344f9','a04621'

def ring(x,y,rx,ry,w,color,glow=None):
    p=ellipse(x,y,rx,ry)+ellipse(x,y,rx-w,ry-w)[::-1]
    draw(color,p,glow=glow)

# Judgement. Three sun lances and a burning horizon.
base(64,64,'a2493e','120e29')
for x in [0,10,27,48,95,112,126]:
    z=(x-64)*.75+64
    draw('663144',[(x-6,-3),(x+6,-3),(z,88)])
for x,y,r in [(32,63,8),(96,66,8),(50,86,4),(87,96,4)]:
    draw(ORANGE,[(x-r*.85,-4),(x+r*.85,-4),(x+r,y-18),(x,y),(x-r,y-18)],glow=('f24e11',5))
    draw(VANILLA,[(x-r*.32,-4),(x+r*.32,-4),(x+r*.44,y-19),(x,y-4),(x-r*.44,y-19)])
    star(x,y-21,r*1.35,ICE)
draw(ORANGE,[(64,103),(0,84),(25,84),(12,63),(46,83),(36,55),(63,86),(95,56),(84,84),(119,68),(105,86),(127,84)],glow=('ea5721',5))
draw(GOLD,[(62,102),(15,89),(37,90),(22,74),(50,89),(44,67),(61,87),(88,69),(77,87),(109,77),(91,92),(109,90)])
draw('372038',ellipse(64,104,66,10),INK,2)
ring(64,105,62,10,3,ORANGE)
draw('ffc531',ellipse(64,100,44,6),glow=('ff5921',3))
draw(VANILLA,ellipse(64,99,32,5))
draw(ORANGE,[(49,-3),(79,-3),(80,54),(64,98),(48,54)],INK,3,('f96413',8))
draw(GOLD,[(53,-3),(75,-3),(77,56),(64,96),(51,56)])
draw(VANILLA,[(55,-3),(73,-3),(75,56),(64,95),(53,56)])
draw(ICE,[(60,-3),(68,-3),(71,57),(64,94),(57,57)])
draw('ff8532',[(46,18),(56,35),(59,58),(48,47),(54,64),(37,41),(47,42)],INK,1.9)
draw('ff8532',[(82,18),(72,35),(69,58),(80,47),(74,64),(91,41),(81,42)],INK,1.9)
draw(VANILLA,[(46,18),(58,43),(57,51),(42,44),(50,53),(37,41),(49,42)])
draw(VANILLA,[(82,18),(70,43),(71,51),(86,44),(78,53),(91,41),(79,42)])
for y,x in [(22,18),(66,113),(77,17),(45,107),(33,119),(48,8),(31,59)]:
    star(x,y,5,ICE)
draw(ICE,[(8,98),(47,93),(27,81),(57,90),(64,58),(71,90),(101,81),(81,93),(120,98),(71,101),(65,126),(58,101)])
star(64,45,17,ICE)
save("Judgement")

# Multitype. Orbit of bevelled elemental tablets around a gilded star.
base(65,64,'5345be','0a0c28')
ring(64,64,51,51,2,AQUA,(PURPLE,5))
ring(64,64,35,35,1.5,VANILLA)
for i,c in enumerate(['ffd336','ff7c27','ff364c','fd4bc3','9c5dfd','665cff','318ff9','1ad9ff','3dfabb','30e96d','aad72d','ffe693']):
    angle=i*math.tau/12
    if i%3: star(75,30,3,AQUA)
    draw(linear('fff4d6','b58d5d',64,4,64,27),[(57,6),(72,6),(74,8),(72,26),(56,26),(54,8)],INK,2.4,(c,2))
    draw(c,[(58,8),(71,8),(72,10),(70,24),(58,24),(56,10)])
    draw(''.join('%02x'%int(channel*.57) for channel in rgb(c)),[(58,24),(69,20),(71,8),(72,10),(70,24)])
    draw(ICE,[(56,9),(64,8),(59,11),(58,17)])
    draw(VANILLA,[(56,7),(72,7),(64,8)])
angle=.18
ring(64,64,23,23,5,GOLD,(ORANGE,3))
draw(linear(VANILLA,ORANGE,64,29,63,87),[(64,23),(71,49),(79,54),(103,64),(79,72),(71,79),(64,104),(56,79),(49,72),(25,64),(49,55),(56,49)],INK,2.2,('ffa643',3))
draw(GOLD,[(64,23),(65,52),(72,58),(103,64),(71,69),(64,104),(60,70),(25,64),(57,60)])
draw(ICE,[(64,23),(61,56),(57,61),(26,64),(53,55),(57,49)])
draw('903718',[(64,104),(66,70),(103,64),(78,73),(71,79)])
draw(INK,[(64,43),(78,64),(64,85),(50,64)])
draw(linear(ICE,JADE,62,51,64,76),[(64,49),(74,64),(64,79),(54,64)])
draw('10bcba',[(64,49),(74,64),(64,79),(66,65)])
star(61,60,9,ICE)
angle=0
for x,y,r in [(108,99,8),(21,23,7),(24,104,5),(97,26,4)]:
    star(x,y,r)
save("Multitype")

# Dash. An illuminated arrow rushes through a gold wake.
base(79,67,'98492e','100d23')
angle=-.32
for x,y,w,c in [(-6,20,44,BROWN),(18,27,29,GOLD),(-10,35,77,ORANGE),(-5,45,55,ICE),(-13,51,86,GOLD),(-3,60,32,VANILLA),(-11,71,54,GOLD),(-2,80,69,ORANGE),(-9,90,61,GOLD),(12,96,78,BROWN),(23,105,33,ORANGE)]:
    draw(c,[(x,y),(x+w-8,y-2),(x+w,y+2)])
draw(GOLD,ellipse(78,64,24,51),glow=('d85216',4))
draw('321629',ellipse(80,64,21,48))
draw(ORANGE,ellipse(82,64,20,42))
draw('4c212a',ellipse(85,64,18,39))
draw(linear(GOLD,ORANGE,68,37,70,89),[(-15,65),(37,55),(19,47),(73,50),(58,25),(89,39),(131,64),(64,103),(77,77),(19,82),(36,74)],INK,3,('ff8022',5))
draw(VANILLA,[(58,25),(91,41),(130,64),(77,50)])
draw(ICE,[(-15,65),(62,57),(43,52),(83,55),(75,42),(126,64),(75,86),(84,72),(40,74),(57,69)])
draw(GOLD,[(60,65),(105,60),(118,64),(105,68)])
draw(BROWN,[(64,103),(92,80),(131,64),(94,87)])
draw(ORANGE,[(117,64),(67,64),(99,66)])
draw(VANILLA,[(63,15),(42,31,46,98,67,109),(49,84,51,40,63,15)],glow=(ORANGE,2))
star(107,64,15,ICE)
star(46,86,8)
star(52,37,5)
save("Dash")
# Dragon Ascent. A jade drake carving a rising spiral.
base(76,60,'036a5b','031321')
for x,y,l,c in [(24,13,37,EMERALD),(16,47,61,JADE),(64,1,57,GREEN),(77,6,89,JADE),(102,54,41,GREEN),(121,52,56,JADE),(119,91,58,EMERALD),(47,88,40,GREEN)]:
    draw(c,[(x,y),(x-l,y+l*1.2),(x-l*.5,y+l*.72)])
draw(GREEN,[(-9,120),(41,100,93,91,89,44),(106,86,65,118,-9,120)],glow=(EMERALD,5))
draw(ICE,[(33,116),(63,109,83,99,90,82),(84,107,47,116,33,116)])
draw(JADE,[(5,127),(24,86,37,74,50,53),(13,68),(42,44),(30,45),(74,29),(101,18),(84,84),(80,70),(45,98),(57,75)],INK,3,('0de495',6))
draw(linear('077e66','00212b',50,39,55,95),[(6,125),(44,73),(32,80),(61,46),(19,65),(72,32),(94,35),(79,63),(60,79),(69,64)])
draw(GOLD,[(45,73),(51,59,62,55,73,64),(68,53),(54,47,47,57,45,73)])
draw(GOLD,[(25,100),(31,87,40,81,49,83),(41,78),(35,78,28,84,25,100)])
draw(ICE,[(13,68),(42,44),(30,45),(78,28),(50,47),(53,40)])
draw(linear(MINT,GREEN,88,13,83,62),[(48,8),(80,23),(105,16),(120,9),(116,29),(103,38),(106,44),(117,31),(114,44),(106,54),(98,54),(91,72),(88,57),(65,73),(69,51),(47,48),(55,42),(24,34),(68,30)],INK,3.2,('0fd991',3))
draw(JADE,[(48,8),(80,23),(100,17),(83,34),(69,33)])
draw(ICE,[(48,8),(80,23),(103,17),(81,27)])
draw(GOLD,[(25,34),(68,30),(74,37),(54,40)])
draw(EMERALD,[(70,51),(86,43),(91,48),(100,46),(92,60),(90,51),(65,73)])
draw(INK,[(57,41),(79,35),(96,28),(88,42),(74,43)])
draw(VANILLA,[(67,40),(92,32),(84,39),(77,41)])
draw(ORANGE,[(82,35),(87,34),(83,40)])
draw(ICE,[(100,23),(120,9),(114,29),(113,20)])
draw(INK,[(112,20),(109,28),(105,29)])
draw(INK,[(91,46),(116,29),(116,37),(106,48),(98,48)])
draw('f94650',[(95,46),(114,33),(105,45)])
draw(ICE,[(99,41),(104,37),(102,44)])
draw(ICE,[(117,34),(117,28),(114,32)])
draw(GOLD,[(92,70),(87,51),(93,53)])
draw(MINT,[(9,119),(4,91,56,112,108,77),(85,104,8,94,9,119)])
star(95,26,8,ICE)
star(25,79,8,GOLD)
star(78,89,5,GOLD)
star(54,111,6,VANILLA)
save("Ascent")

# Mega transformation. Two opposing helixes break through a shell of light.
base(65,60,'197057','06142a')
angle=.30
for i in range(24):
    angle+=math.tau/24
    draw('0c8265' if i%2 else '16715c',[(60+i%8,0),(68,10),(61,51)])
angle=-.19
ring(64,64,46,45,2,JADE,('05d275',3))
ring(64,64,41,41,1,VANILLA)
for i in range(2):
    angle=-.19+math.pi*i
    draw(GOLD if i==0 else JADE,[(5,61),(11,31),(25,18),(11,26),(21,7),(23,16),(46,9),(23,28),(18,50),(16,40)],INK,2)
    draw(ICE,[(6,56),(11,31),(25,18),(15,35)])
    draw(ICE,[(34,7),(48,16),(42,6)])
angle=-.19
for i,y in enumerate([31,44,56,71,83,95]):
    start=40+6*math.cos(y*.1);end=128-start
    draw(VANILLA if i%2 else MINT,[(start,y-3),(end,y-1),(end,y+3),(start,y+2)],INK,1.7)
draw(linear(VANILLA,ORANGE),[(87,6),(94,35,73,59,56,71),(34,87,40,106,59,124),(24,110,11,83,39,58),(68,38,78,38,87,6)],INK,3,(GOLD,4))
draw('a94b23',[(71,40),(55,61),(40,76),(23,92,47,119,59,124),(30,95,50,77,65,63),(76,50),(71,40)])
draw(ICE,[(87,6),(70,51,29,45,27,81),(40,53,89,51,87,6)])
draw(linear(JADE,'058054'),[(65,3),(38,34,74,47,88,59),(119,84,89,119,39,124),(88,100,68,83,45,64),(21,45,26,17,65,3)],INK,3.5,('04ac59',6))
draw(MINT,[(65,3),(26,22,38,49,64,64),(79,74,89,93,69,114),(110,91,83,62,65,51),(44,35,42,18,65,3)])
draw(ICE,[(65,3),(49,16,35,28,70,52),(96,69,93,86,91,90),(109,59,36,39,65,3)])
draw(EMERALD,[(38,52),(54,68,90,87,39,124),(91,102,71,78,38,52)])
draw('027154',[(64,45),(78,63),(64,82),(50,63)],INK,1.7)
draw(GOLD,[(64,46),(76,63),(64,80),(52,63)],glow=(ORANGE,3))
star(64,63,25,ICE)
star(91,98,11)
star(37,27,7)
star(9,69,6)
star(113,28,7)
save("Mega")

# Swift. A spinning star with two smaller echoes and a curved wake.
base(73,49,'554397','0a1133')
draw(linear(GOLD,ORANGE),[(6,119),(43,94,48,47,87,40),(82,53),(52,53,56,111,6,119)],glow=('ec893c',4))
for x,y,r in [(29,56,14),(85,98,13),(79,48,39)]:
    def points(scale):
        return [(x+r*scale*(1 if i%2==0 else .47)*math.sin(i*math.pi/5+.17),
                 y-r*scale*(1 if i%2==0 else .47)*math.cos(i*math.pi/5+.17)) for i in range(10)]
    draw(linear(VANILLA,ORANGE,x,y-r,x,y+r),points(1),VANILLA,1.6,(GOLD,3))
    for i in range(0,10,2):
        draw(GOLD,[(x,y),points(1)[i],points(1)[i+1]])
    star(x,y,r*.56,ICE)
save('Swift')

# Shiny Haxorus. Keep each silhouette readable at small HUD sizes.
SCARLET,ROSE,RUBY='ff233e','ff806d','80072a'
base(84,73,'802239','120e1f')
draw(ROSE,[(6,100),(32,116,116,88,118,22),(123,76,79,121,6,100)],glow=(SCARLET,5))
draw(linear('e7fbff','536891'),[(4,76),(54,103,77,45,36,13),(79,21),(88,44),(97,35),(110,77,54,119,4,76)],INK,3)
draw('283553',[(5,76),(61,97,93,39,36,13),(82,25),(88,41),(64,110,14,85,5,76)])
draw(SCARLET,[(36,13),(77,14,103,13,117,2),(112,17,105,34,87,44),(81,24),(51,21)],glow=(RUBY,3))
draw(VANILLA,[(36,13),(83,13,102,11,117,2),(108,16),(82,20)])
star(95,51,17,ICE)
save('Tail')
base(31,89,'9323fe','111028')
angle=-.77
for x in [47,71,94]:
    ring(x,64,15,30,4,'ac83ff',('6819ed',6))
draw(linear('c671ff','5c33d1'),[(10,50),(118,58),(119,70),(10,78)],glow=('ad48ff',7))
draw('f3eaff',[(11,54),(119,62),(118,67),(11,74)])
for x in [47,71,94]:
    draw(AQUA,[(x-4,34),(x+22,39,x+21,89,x-4,94),(x+11,83,x+11,47,x-4,34)])
star(30,64,31,ICE)
save('Pulse')
base(61,67,'b32467','250d33')
for angle in [0,math.pi]:
    draw(linear(VANILLA,ORANGE),[(28,104),(0,71,15,23,66,18),(64,6),(99,25),(67,47),(68,33),(30,35,15,77,28,104)],INK,2,('ea5161',4))
    draw(ICE,[(21,56),(25,26,57,20,68,20),(65,9),(94,24),(64,25,39,23,21,56)])
angle=0
draw(ROSE,[(64,36),(81,63),(64,92),(47,63)],INK,2,('ff3a78',4))
star(64,64,24,ICE)
save('Dance')
base(70,65,'bb2632','130b1c')
for x,y in [(0,22),(16,0),(38,0)]:
    draw(linear(VANILLA,SCARLET),[(5+x,108+y),(11+x,68+y,37+x,26+y,85+x,7+y),(50+x,30+y,44+x,55+y,5+x,108+y)],INK,2.5,(SCARLET,4))
    draw(ICE,[(13+x,85+y),(29+x,42+y,53+x,22+y,85+x,7+y),(58+x,26+y,36+x,40+y,13+x,85+y)])
draw(GOLD,[(64,83),(112,54),(97,81),(85,88)],INK,3,(SCARLET,4))
draw(RUBY,[(87,71),(94,68),(87,84)])
star(100,62,10,ICE)
save('Outrage')
