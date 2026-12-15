"""Render just the six Greninja HUD icons with Pillow at 4x supersampling."""
import math
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter

OUT = Path(__file__).parent / "Icons"
S = 4
N = 128 * S
INK = "#030e2c"
ICE = "#f6ffff"
AQUA = "#32efff"
BLUE = "#098af6"
DARK = "#1543ab"
GOLD = "#ffb529"
CREAM = "#fffab8"
PINK = "#ff2953"


def ellipse(x, y, a, b):
    return [(x+a*math.sin(i*math.tau/64), y-b*math.cos(i*math.tau/64)) for i in range(64)]


def curve(commands):
    """A pair starts a line, six coordinates describe a cubic Bezier."""
    points = []
    for cmd in commands:
        if len(cmd) == 2:
            points.append(cmd)
            continue
        x, y = points[-1]
        ax, ay, bx, by, cx, cy = cmd
        for i in range(1, 33):
            t = i / 32
            u = 1 - t
            points.append((u**3*x + 3*t*u*u*ax + 3*t*t*u*bx + t**3*cx,
                           u**3*y + 3*t*u*u*ay + 3*t*t*u*by + t**3*cy))
    return points


class Icon:
    def __init__(self, glow, dark=INK):
        mask = Image.radial_gradient("L").resize((N, N))
        self.im = Image.composite(Image.new("RGB", (N, N), dark),
                                  Image.new("RGB", (N, N), glow), mask)

    def shape(self, color, commands, edge=0, glow=None, angle=0):
        c, s = math.cos(angle), math.sin(angle)
        points = [(round((64+c*(x-64)-s*(y-64))*S), round((64+s*(x-64)+c*(y-64))*S))
                  for x, y in curve(commands)]
        if glow:
            halo = Image.new("L", (N, N))
            ImageDraw.Draw(halo).polygon(points, 255)
            self.im.paste(glow, (0, 0, N, N), halo.filter(ImageFilter.GaussianBlur(S*4)))
        pen = ImageDraw.Draw(self.im)
        if edge:
            pen.line(points+[points[0]], INK, round(edge*S*2), joint="curve")
        pen.polygon(points, color)

    def glints(self, *lights):
        for x, y, r in lights:
            self.shape(ICE, [(x, y-r), (x+.16*r, y-.15*r), (x+.75*r, y),
                             (x+.16*r, y+.14*r), (x, y+r), (x-.16*r, y+.14*r),
                             (x-.75*r, y), (x-.16*r, y-.15*r)])

    def save(self, name):
        OUT.mkdir(exist_ok=True)
        self.im.resize((128, 128), Image.Resampling.LANCZOS).save(OUT / (name+".png"))


def shuriken(super_move):
    icon = Icon("#207ce9" if super_move else "#00769b")
    paint = icon.shape
    spin = math.pi/4 if super_move else .34
    # Foam behind the spinning blades.
    for k in range(4):
        a = k*math.pi/2
        if super_move:
            paint(BLUE, [(24, 65), (15, 44), (14, 26, 33, 11, 46, 7), (39, 25),
                         (51, 12), (46, 30), (66, 2), (67, 25), (87, 14),
                         (80, 35), (108, 17), (99, 54), (65, 75)], glow=AQUA, angle=a)
            paint(AQUA, [(22, 39), (24, 24, 31, 21, 36, 16), (28, 40), (48, 29),
                         (45, 44), (65, 6), (61, 31), (76, 24), (60, 53)], angle=a)
            paint(ICE, [(35, 36), (40, 19, 60, 20, 54, 8), (66, 16, 43, 24, 35, 36)], angle=a)
            paint(ICE, ellipse(79, 11, 2.4, 3.5), angle=a)
            paint(AQUA, ellipse(90, 8, 1.6, 1.6), angle=a)
        else:
            paint(BLUE, [(11, 73), (6, 35, 27, 10, 60, 12), (27, 17, 24, 37, 28, 52),
                         (21, 46), (18, 61)], glow="#007dbd", angle=a)
            paint(AQUA, [(12, 55), (17, 20, 40, 13, 55, 13), (38, 17, 23, 24, 12, 55)], angle=a)
            paint(AQUA, ellipse(19, 25, 2.5, 3.5), angle=a)
    # Four swept facets and a hub. Work in local blade space, then rotate.
    light, bright, shade, shadow = ((GOLD, CREAM, "#fb6819", "#b73024") if super_move else
                                     (AQUA, "#baffff", BLUE, DARK))
    y = -5 if super_move else 3
    w = 21 if super_move else 16
    blade = [(64, y), (64+w, 42), (64+w+1, 58), (64, 75), (43, 58), (64-w, 50)]
    for i in range(4):
        paint(shadow, blade, 2.6, GOLD if super_move else AQUA, spin+i*math.pi/2)
    for i in range(4):
        a = spin+i*math.pi/2
        paint(light, [(64, y), (64+w, 42), (64, 63), (64-w, 50)], angle=a)
        paint(shade, [(64, y), (64+w, 42), (64, 64), (71, 42)], angle=a)
        paint(bright, [(64, y), (64, 43), (64-w, 50)], angle=a)
        paint(ICE, [(64, y), (57, 39), (64-w, 50)], angle=a)
        paint(ICE, [(64, y), (64+w, 42), (77, 30)], angle=a)
        paint(shadow, [(64+w, 42), (64, 64), (80, 58)], angle=a)
    paint(light, ellipse(64, 64, 17, 17), 2.2)
    paint(shadow, ellipse(64, 64, 14, 14))
    paint(INK, ellipse(64, 64, 11, 11))
    if super_move:
        paint(CREAM, ellipse(64, 64, 10, 10), glow="#f9900f")
        icon.glints((64, 64, 31), (97, 21, 10), (30, 105, 9))
    else:
        paint(BLUE, ellipse(64, 64, 7, 7))
        paint(AQUA, [(58, 63), (62, 54, 71, 60, 70, 64), (67, 63, 62, 62, 58, 67)])
        icon.glints((61, 60, 6), (82, 31, 11), (26, 82, 7), (103, 104, 6))
    icon.save("SuperWaterShuriken" if super_move else "WaterShuriken")


def cut():
    icon = Icon("#91135f", "#160b2b")
    p = icon.shape
    # A single crescent with a hot cut line across the impact point.
    p(PINK, [(8, 8), (65, 51), (89, 63), (82, 67), (123, 110), (64, 74),
             (41, 66), (46, 61)], glow=PINK)
    p("#ffb492", [(8, 8), (78, 59), (65, 60), (123, 110), (55, 66)])
    p(DARK, [(6, 120), (54, 93, 93, 53, 109, 7), (110, 68, 88, 107, 6, 120)], 3, AQUA)
    p(AQUA, [(6, 120), (54, 93, 93, 53, 109, 7), (105, 61, 82, 99, 6, 120)])
    p(ICE, [(6, 120), (54, 93, 93, 53, 109, 7), (92, 71, 56, 104, 6, 120)])
    p(AQUA, [(53, 114), (97, 101, 113, 72, 119, 51), (114, 84, 91, 106, 53, 114)])
    p("#ffc479", [(22, 72), (60, 61), (67, 30), (74, 61), (114, 51), (76, 69), (70, 95), (63, 69)])
    icon.glints((69, 65, 30), (92, 37, 6), (43, 98, 7))
    icon.save("Cut")


def aerial_ace():
    icon = Icon("#5c5de4")
    p = icon.shape
    for x, y, span in [(3, 61, 35), (0, 99, 77), (9, 125, 97), (49, 128, 56), (90, 120, 27)]:
        p(BLUE, [(x, y), (x+span, y-span), (x+8, y+3)], glow="#4530c2")
    # A swept white wing with a golden leading edge and three long feathers.
    p(GOLD, [(12, 116), (69, 46), (18, 39), (118, 9), (101, 89),
             (89, 63)], 3, GOLD)
    p(CREAM, [(18, 39), (118, 9), (77, 44), (12, 116), (69, 46)])
    p("#f37524", [(118, 9), (101, 89), (90, 58), (56, 83)])
    p(AQUA, [(113, 17), (89, 70), (78, 96), (74, 81), (43, 110), (55, 86),
             (9, 112), (51, 63), (30, 64), (77, 33)], 2.5)
    p(ICE, [(113, 17), (64, 48), (30, 64), (77, 33)])
    p(ICE, [(113, 17), (64, 66), (9, 112), (52, 60)])
    p(ICE, [(113, 17), (71, 76), (43, 110), (60, 77)])
    p(ICE, [(113, 17), (78, 96), (75, 78)])
    p(DARK, [(103, 29), (65, 69), (17, 108), (53, 88)])
    p(DARK, [(94, 47), (62, 95), (46, 108)])
    icon.glints((100, 26, 14), (21, 41, 8), (90, 93, 6))
    icon.save("AerialAce")


def double_team():
    icon = Icon("#45299f", "#090e33")
    p = icon.shape
    for y in (28, 34, 49, 89, 98):
        p("#704acd", [(0, y), (52, y+4), (125, y), (72, y+7)])
    # Two echo masks behind a fully lit foreground mask.
    for x, y, scale in [(29, 49, .70), (99, 49, .70), (64, 75, 1)]:
        def mark(col, points, edge=0, glow=None):
            p(col, [(x+a*scale, y+b*scale) for a, b in points], edge, glow)

        echo = scale < 1
        lit, mid, shade = (("#b6b2ff", "#754bee", "#3a238e") if echo else (ICE, BLUE, DARK))
        mark(mid, [(-37, -32), (-11, -19), (0, -16), (11, -19), (37, -32),
                   (30, -3), (39, 8), (14, 22), (0, 24), (-14, 22), (-39, 8), (-30, -3)],
             2.4, mid)
        for s in [-1, 1]:
            def side(col, pts):
                mark(col, [(s*a, b) for a, b in pts])
            side(lit, [(37, -32), (30, -1), (23, -12), (8, -13)])
            side(shade, [(5, 3), (30, -2), (39, 8), (0, 24)])
            side(INK, [(0, -4), (35, -23), (27, 2), (0, 14)])
            side(lit, [(5, -1), (29, -12), (21, 1), (13, 3)])
            side("#7058cc" if echo else PINK, [(14, -5), (22, -9), (19, 2), (15, 2)])
        mark("#9587ff" if echo else AQUA, [(0, -16), (7, -4), (0, 9), (-7, -4)])
        mark(shade if echo else PINK, [(-32, 14), (2, 21), (37, 11), (22, 29), (-31, 33)],
             2.4, mid)
        mark(lit if echo else "#ff9fbe", [(-32, 14), (2, 21), (37, 11), (11, 25)])
    icon.glints((40, 61, 9), (112, 72, 8), (69, 24, 5))
    icon.save("DoubleTeam")


def bond():
    icon = Icon("#7743a4", "#150828")
    p = icon.shape
    # Two differently coloured wakes interlock around a single flare.
    for s, main, shade, shine in [(-1, AQUA, DARK, "#d1ffff"), (1, PINK, "#991b5e", "#ffbb85")]:
        def wake(color, points, edge=0, glow=None):
            p(color, [tuple(64+s*n if i%2 == 0 else n for i, n in enumerate(segment))
                      for segment in points], edge, glow)
        wake(shade, [(0, 118), (13, 86, 69, 71, 54, 11), (48, 27), (25, 8, 7, 25, 0, 43),
                     (-7, 54), (38, 24, 43, 58, -8, 88)], 2.7, main)
        wake(main, [(0, 118), (9, 91, 61, 70, 54, 11), (48, 37), (23, 2, 6, 32, 0, 43),
                    (15, 28, 39, 38, 32, 58), (32, 70, 7, 81, 0, 118)])
        wake(shine, [(0, 43), (21, 17, 39, 39, 39, 55), (44, 28, 19, 12, 0, 43)])
        wake(ICE, [(0, 118), (16, 82, 46, 79, 51, 43), (43, 74, 10, 78, 0, 118)])
        wake(main, [(49, 88), (36, 95), (56, 71)])
    p(GOLD, [(64, 7), (73, 44), (92, 58), (71, 69), (64, 97), (57, 69),
             (36, 58), (55, 44)], 2, GOLD)
    p(CREAM, [(64, 7), (64, 59), (36, 58), (55, 44)])
    icon.glints((64, 57, 27), (26, 37, 8), (102, 42, 10), (50, 111, 5))
    icon.save("Bond")


if __name__ == "__main__":
    shuriken(False)
    shuriken(True)
    cut()
    aerial_ace()
    double_team()
    bond()
