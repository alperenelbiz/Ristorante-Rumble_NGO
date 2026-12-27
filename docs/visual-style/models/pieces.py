"""Every restaurant piece. Origin on the floor in the middle of its footprint, front towards -z.

Heights the animations depend on: counters, stations and tables 0.87, seat 0.53.
"""
import math

from mathutils import Vector

from kit import TAU, Piece
from kit import turn as matrix

COUNTER = 0.87
SEAT = 0.53


def circle(r, n, wave=None, squash=(1, 1)):
    return [(math.cos(TAU * k / n) * r * (wave(TAU * k / n) if wave else 1) * squash[0],
             math.sin(TAU * k / n) * r * (wave(TAU * k / n) if wave else 1) * squash[1]) for k in range(n)]


# --- small things several pieces share

def star_leaf(p, pos, r, rot=(0, 0, 0), part='Leaf'):
    outline = [(math.cos(TAU * k / 10) * r * (1 if k % 2 == 0 else .38), math.sin(TAU * k / 10) * r * (1 if k % 2 == 0 else .38))
               for k in range(10)]
    p.slab(part, outline, r * .16, r * .05, pos, rot)


def tomato(p, pos, r, turn=0, n=12, rows=6):
    p.ball('Tomato', pos, (r, r * .84, r), n, rows)
    x, y, z = pos
    star_leaf(p, (x, y + r * .76, z), r * .62, (0, turn, 0))
    if r > .11:
        p.tube('Leaf', [(x, y + r * .8, z), (x + r * .06, y + r * 1.08, z)], r * .09, 5)


def leaf(p, pos, size, rot=(0, 0, 0), part='Leaf'):
    outline = [(0, 1), (.42, .45), (.5, -.1), (.3, -.65), (0, -.9), (-.3, -.65), (-.5, -.1), (-.42, .45)]
    p.slab(part, [(x * size, z * size) for x, z in outline], size * .16, size * .05, pos, rot, dome=size * .06)


def bush(p, pos, r, height, blobs=7, n=12, rows=8):
    x, y, z = pos
    for i in range(blobs):
        a, out = i * 2.4, r * (.62 if i else 0)
        high = y + height * (.35 + .5 * ((i * 3) % blobs) / blobs) if i else y + height * .72
        p.ball(('Leaf', 'LeafLight', 'Leaf')[i % 3], (x + math.cos(a) * out, high, z + math.sin(a) * out),
               (r * .6, height * .36, r * .6), n, rows, (0, i * 40, 0))


def bottle(p, pos, part, scale=1):
    x, y, z = pos
    profile = [(0, 0), (.055, 0), (.065, .015), (.065, .17), (.05, .215), (.024, .26), (.024, .33), (0, .33)]
    p.lathe(part, pos, [(r * scale, h * scale) for r, h in profile], 10)
    p.lathe('Linen', (x, y + .06 * scale, z), [(0, 0), (.068 * scale, 0), (.068 * scale, .08 * scale), (0, .08 * scale)], 10)
    p.lathe('WoodLight', (x, y + .325 * scale, z), [(0, 0), (.026 * scale, 0), (.026 * scale, .04 * scale), (0, .04 * scale)], 8)


def coins(p, pos, r, count, n=12):
    thick = r * .24
    profile = [(0, 0)]
    for i in range(count):
        profile += [(r * .92, i * thick), (r, (i + .5) * thick)]
    profile += [(r * .92, count * thick), (r * .72, count * thick), (r * .68, count * thick - r * .05), (0, count * thick - r * .05)]
    p.lathe('Gold', pos, profile, n)


def note_bundle(p, pos, turn, size=(.3, .075, .15)):
    p.box('Notes', pos, size, .012, (0, turn, 0))
    p.box('Linen', pos, (size[0] * .24, size[1] * 1.08, size[2] * 1.04), .008, (0, turn, 0))


def dollar(p, part, pos, h, rot=(0, 0, 0), thick=.13):
    """A round $ in the x y plane, facing -z."""
    curve = [(.27, .24), (.14, .36), (-.08, .37), (-.25, .27), (-.24, .11), (-.05, .02), (.14, -.05), (.27, -.17), (.2, -.32),
             (0, -.38), (-.17, -.35), (-.28, -.22)]
    m = matrix(rot)
    p.tube(part, [m @ Vector((x * h, y * h, 0)) for x, y in curve], h * thick * .5, 6, pos)
    p.tube(part, [m @ Vector((0, -.5 * h, 0)), m @ Vector((0, .5 * h, 0))], h * thick * .42, 6, pos)


def stripes_awning(p, length, count, depth, drop, y, z, thick=.035, plain=False):
    """Striped cloth along x that falls from z to z - depth, with round flaps on its low edge. plain has no rounded edges."""
    width, tilt = length / count, math.degrees(math.atan2(drop, depth))
    slope = math.hypot(depth, drop)
    for i in range(count):
        part = 'Team' if i % 2 == 0 else 'Linen'
        x = -length / 2 + width * (i + .5)
        if plain:
            p.rings([[(sx * width / 2, sy * thick / 2, end * slope / 2) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))] for end in (-1, 1)],
                    part, (x, y - drop / 2, z - depth / 2), (-tilt, 0, 0), 'z')
            edge = [(math.cos(a) * width * .5, -math.sin(a) * width * .42 + (0 if 0 < a < 3 else .05)) for a in (0, .5, 1.05, 1.57, 2.09, 2.64, math.pi)]
            p.rings([[(fx, fy, side * thick / 2) for fx, fy in edge] for side in (-1, 1)], part, (x, y - drop - .03, z - depth - .01))
            continue
        p.box(part, (x, y - drop / 2, z - depth / 2), (width, thick, slope), .012, (-tilt, 0, 0), grain='z')
        flap = [(math.cos(a) * width * .5, -math.sin(a) * width * .42) for a in (0, .5, 1.05, 1.57, 2.09, 2.64, math.pi)]
        p.slab(part, [(fx, fz - .001) for fx, fz in flap] + [(-width * .5, .05), (width * .5, .05)], thick, .008,
               (x, y - drop - .03, z - depth - .01), (-90, 0, 0))


# --- stations

def oven():
    p = Piece('Oven')
    p.box('PaleClay', (0, .40, .02), (.94, .80, .92), .05, seg=2)
    for y, w in ((.09, .30), (.27, .22), (.45, .30), (.63, .22)):   # brick corners
        for x in (-1, 1):
            p.box('Brick', (x * (.5 - w / 2), y, -.43), (w, .165, .12), .025)
            p.box('Brick', (x * .455, y, .485 - (.52 - w) / 2), (.1, .165, .52 - w), .025)
    # wood store
    p.box('Soot', (0, .33, -.435), (.40, .44, .03), .012)
    for x, y in ((-.115, .19), (.0, .19), (.115, .19), (-.058, .29), (.058, .29), (0, .39)):
        p.tube(('WoodLight', 'Wood')[int(y * 100) % 2], [(x, y, -.52), (x, y, -.40)], .056, 8)
    p.box('Stone', (0, .825, -.03), (1.06, .09, 1.12), .035, seg=2)
    # dome
    p.lathe('Terracotta', (0, COUNTER - .02, .10), [(0, 0), (.47, 0), (.475, .06), (.455, .19), (.40, .32), (.31, .42), (.19, .49), (0, .52)], 20,
            squash=(1, .92))
    p.box('Soot', (0, COUNTER + .13, -.25), (.46, .28, .20), .08, seg=2)
    for i in range(9):
        a = math.pi * i / 8
        p.box('PaleClay' if i % 2 else 'Stone', (math.cos(a) * .275, COUNTER + .07 + math.sin(a) * .275, -.26), (.105, .135, .30), .022,
              (0, 0, math.degrees(a)), grain='z')
    # fire at the mouth
    for i, (x, z, h) in enumerate(((-.13, -.37, .13), (-.05, -.385, .20), (.04, -.375, .17), (.12, -.37, .11))):
        p.lathe('Flame' if i % 2 else 'Fire', (x, COUNTER, z), [(0, 0), (.045, .02), (.05, .05), (.03, h * .65), (0, h)], 7)
    for i, x in enumerate((-.17, -.085, .0, .085, .17)):
        p.ball(('Ember', 'Fire', 'Ember')[i % 3], (x, COUNTER + .012, -.405 - .02 * (i % 2)), (.05, .03, .04), 6, 4, lumps=.15)
    # chimney
    p.lathe('Brick', (0, 1.27, .20), [(0, 0), (.13, 0), (.125, .36), (.17, .38), (.175, .46), (.11, .47), (.10, .40)], 14)
    p.lathe('Soot', (0, 1.66, .20), [(0, 0), (.108, 0), (.108, .035), (0, .035)], 12)
    return p


def grill():
    p = Piece('Grill')
    p.box('Iron', (0, .40, .02), (.94, .64, .84), .06, seg=2)
    for x in (-.38, .38):
        for z in (-.32, .36):
            p.box('Iron', (x, .05, z), (.12, .12, .12), .02)
    p.box('Steel', (0, .42, -.415), (.74, .36, .05), .03, seg=2)
    p.tube('Gold', [(-.27, .50, -.47), (-.25, .50, -.50), (.25, .50, -.50), (.27, .50, -.47)], .022, 8)
    for x in (-.30, -.10, .10, .30):
        p.lathe('Gold', (x, .70, -.42), [(0, 0), (.05, 0), (.042, .05), (0, .05)], 10, (-90, 0, 0))
    # fire box: rim, coals, bars
    p.box('Iron', (0, .79, -.44), (1.02, .13, .10), .03, seg=2)
    p.box('Iron', (0, .79, .46), (1.02, .13, .10), .03, seg=2)
    for x in (-.465, .465):
        p.box('Iron', (x, .79, .01), (.10, .13, .92), .03, seg=2)
    p.box('Soot', (0, .73, .01), (.86, .04, .84), .01)
    for i in range(20):
        x, z = -.33 + (i % 5) * .165, -.28 + (i // 5) * .195
        p.ball(('Fire', 'Ember', 'Fire', 'Fire', 'Ember', 'Soot', 'Ember')[(i * 3) % 7], (x + .03 * math.sin(i * 5), .775, z + .03 * math.cos(i * 7)),
               (.095, .045, .095), 6, 4, (0, i * 50, 0), .18)
    for i in range(7):
        p.box('Soot', (-.345 + i * .115, COUNTER - .02, .01), (.030, .034, .84), .012)
    for z in (-.2, .22):
        p.box('Soot', (0, COUNTER - .035, z), (.86, .03, .034), .01)
    # splash back with tools
    p.box('Steel', (0, .98, .47), (.98, .30, .05), .025, seg=2)
    p.tube('Wood', [(-.28, .92, .425), (-.28, 1.12, .425)], .022, 6)
    p.box('Steel', (-.28, .86, .42), (.11, .12, .018), .008)
    p.tube('Wood', [(.28, .92, .425), (.28, 1.12, .425)], .022, 6)
    p.box('Steel', (.25, .86, .42), (.02, .12, .018), .006)
    p.box('Steel', (.31, .86, .42), (.02, .12, .018), .006)
    return p


def crate(name, fill):
    p = Piece(name)
    for i in range(3):
        y = .12 + i * .20
        for s in (-1, 1):
            p.box('WoodLight', (0, y, s * .425), (.90, .165, .05), .018)
            p.box('WoodLight', (s * .445, y, 0), (.05, .165, .86), .018)
    for x in (-1, 1):
        for z in (-1, 1):
            p.box('WoodDark', (x * .43, .325, z * .41), (.10, .65, .10), .02)
    p.box('Wood', (0, .43, 0), (.86, .05, .82), .01)
    fill(p)
    return p


def fill_tomato(p):
    for i, (x, z) in enumerate(((-.205, -.195), (.205, -.20), (-.20, .205), (.21, .20))):
        tomato(p, (x, .615, z), .205, i * 50)
    tomato(p, (.0, .80, .0), .205, 20)


def cheese_wheel(p, pos, r, h, gone=1, rot=(0, 0, 0), n=16, holes=True):
    """Wheel with a missing slice: `gone` sixteenths times two, opening at the front."""
    start = -TAU / 4 + TAU * gone / n
    points = [(0, 0)] + [(math.cos(start + (TAU - 2 * TAU * gone / n) * k / (n - 2 * gone)) * r,
                          math.sin(start + (TAU - 2 * TAU * gone / n) * k / (n - 2 * gone)) * r) for k in range(n - 2 * gone + 1)]
    count = len(points)
    verts = [(x, y, z) for y in (0, h * .12, h * .88, h) for x, z in
             [(x * (1 if 0 < y < h else .95), z * (1 if 0 < y < h else .95)) for x, z in points]]
    faces, parts = [], []
    for level in range(3):
        for k in range(count):
            j = (k + 1) % count
            faces.append([level * count + k, level * count + j, (level + 1) * count + j, (level + 1) * count + k])
            parts.append('Cheese' if k == 0 or j == 0 else 'Rind')
    for level in (0, 3):
        for k in range(1, count - 1):
            faces.append([level * count, level * count + k, level * count + k + 1])
            parts.append('Cheese')
    p.add(verts, faces, parts, pos, rot)
    if holes:
        spots = ((.45, 80, .13), (.62, 150, .10), (.68, 20, .11), (.35, 200, .09), (.72, 105, .08), (.66, 215, .12))
        for d, a, s in spots:
            a = math.radians(a)
            p.lathe('CheeseHole', (pos[0] + math.cos(a) * d * r, pos[1] + h - .008, pos[2] + math.sin(a) * d * r),
                    [(0, 0), (s * r, 0), (s * r * .85, .014), (0, .014)], 8)


def wedge(p, pos, size, h, rot=(0, 0, 0)):
    """Slice of cheese, pointing to -z, with holes."""
    half = math.radians(24)
    outline = [(0, -.62 * size)] + [(math.sin(a) * size, math.cos(a) * size - .62 * size) for a in
                                    (half, half * .5, 0, -half * .5, -half)]
    rings = []
    for k, y in ((.94, 0), (1, h * .1), (1, h * .9), (.94, h)):
        rings.append([(x * k, y, z * k) for x, z in outline])
    count = len(outline)
    verts = [v for ring in rings for v in ring]
    faces, parts = [], []
    for level in range(3):
        for k in range(count):
            j = (k + 1) % count
            faces.append([level * count + k, level * count + j, (level + 1) * count + j, (level + 1) * count + k])
            parts.append('Cheese' if 0 in (k, j) else 'Rind')
    faces += [list(range(count)), list(range(3 * count, 4 * count))]
    parts += ['Cheese', 'Cheese']
    p.add(verts, faces, parts, pos, rot)
    m = matrix(rot)
    for x, z, s in ((.0, .22, .085), (-.12, .05, .06), (.10, .02, .065), (.0, -.20, .05), (.17, .24, .05)):
        spot = m @ Vector((x * size, h - .006, z * size))
        p.lathe('CheeseHole', (pos[0] + spot.x, pos[1] + spot.y, pos[2] + spot.z), [(0, 0), (s * size, 0), (s * size * .8, .012), (0, .012)], 8, rot)
    for side in (-1, 1):   # holes in the cut faces
        for d, y, s in ((.45, .55, .07), (.75, .4, .055)):
            q = m @ Vector((side * math.sin(half) * d * size, y * h, math.cos(half) * d * size - .62 * size))
            p.ball('CheeseHole', (pos[0] + q.x, pos[1] + q.y, pos[2] + q.z), (s * size, s * size, .012), 8, 4,
                   (rot[0], rot[1] + side * (90 - 24 + 180), rot[2]))


def fill_cheese(p):
    cheese_wheel(p, (0, .50, .03), .39, .25, 2, (0, 0, 0))
    wedge(p, (.03, .755, .02), .40, .17, (0, 200, 0))


def fill_dough(p):
    p.box('Linen', (0, .47, 0), (.80, .06, .76), .02)
    for i, (x, z) in enumerate(((-.20, -.20), (.20, -.20), (-.20, .19), (.20, .19))):
        p.ball('Dough', (x, .60, z), (.205, .15, .20), 12, 6, (0, i * 30, 0), .02)
    p.ball('Dough', (0, .74, 0), (.21, .15, .21), 12, 6, lumps=.02)
    q = [(-.46, .86, -.30), (-.31, .865, -.255), (-.30, .865, -.25), (.24, .865, -.09), (.25, .865, -.087), (.40, .87, -.04)]
    p.tube('Wood', q, [.026, .03, .062, .062, .03, .026], 10)


STEAK = [(.02, -.52), (.30, -.46), (.46, -.22), (.44, .06), (.30, .30), (.10, .50), (-.16, .54), (-.38, .38), (-.46, .10), (-.40, -.20), (-.22, -.44)]


def steak(p, pos, size, rot=(0, 0, 0)):
    m = matrix(rot)
    h = size * .20
    p.slab('Fat', [(x * size, z * size) for x, z in STEAK], h, h * .35, pos, rot)
    up = m @ Vector((0, h * .22, 0))
    p.slab('Meat', [(x * size * .86, z * size * .86) for x, z in STEAK], h * .92, h * .28, (pos[0] + up.x, pos[1] + up.y, pos[2] + up.z), rot)
    top = h * 1.13
    bone = [(.0, .40), (.0, .1), (.02, -.02), (-.2, -.10)], [(.02, -.02), (.2, -.12)]
    for line in bone:
        points = [m @ Vector((x * size, top, z * size)) for x, z in line]
        p.tube('Fat', points, size * .058, 6, pos)
    q = m @ Vector((0, top, .42 * size))
    p.ball('Fat', (pos[0] + q.x, pos[1] + q.y, pos[2] + q.z), (size * .10, size * .07, size * .09), 8, 5, rot)


def fill_meat(p):
    p.box('Linen', (0, .47, 0), (.80, .06, .76), .02)
    steak(p, (-.14, .53, .10), .58, (-10, 25, 4))
    steak(p, (.15, .60, .06), .58, (-12, -28, -5))
    steak(p, (.0, .705, -.06), .62, (-14, 8, 0))


def counter():
    p = Piece('Counter')
    p.box('Wood', (0, .42, 0), (.92, .72, .84), .03)
    p.box('WoodDark', (0, .04, 0), (.86, .08, .78), .02)
    for s in (-1, 1):
        for i in range(4):
            p.box('TeamPaint', (0, .16 + i * .165, s * .425), (.80, .15, .04), .018)
            p.box('TeamPaint', (s * .465, .16 + i * .165, 0), (.04, .15, .72), .018)
        for x in (-.44, .44):
            p.box('WoodLight', (x, .42, s * .425), (.09, .74, .08), .02)
    p.box('White', (0, .825, 0), (1.10, .09, 1.06), .035, seg=2)
    p.box('Gold', (0, .772, 0), (1.0, .03, .95), .01)
    # bell
    p.lathe('Gold', (.44, COUNTER, -.41), [(0, 0), (.075, 0), (.075, .018), (.065, .025), (.055, .06), (.03, .082), (.012, .086), (.014, .105), (0, .11)], 12)
    return p


def table():
    p = Piece('Table')
    p.lathe('Gold', (0, 0, 0), [(0, 0), (.30, 0), (.31, .03), (.26, .06), (.09, .11), (.055, .16), (.055, .78), (.2, .80), (0, .80)], 14)
    # cloth: hangs in folds, white hem
    fold = lambda a, y: 1 + max(0, COUNTER - .05 - y) * .32 * math.cos(a * 9)
    p.lathe(['Checked', 'Checked', 'Checked', 'Checked', 'Checked', 'Linen', 'Linen', 'Linen', 'Linen'], (0, 0, 0),
            [(0, COUNTER), (.40, COUNTER), (.555, COUNTER - .003), (.585, COUNTER - .022), (.597, COUNTER - .07), (.615, COUNTER - .19),
             (.622, COUNTER - .235), (.60, COUNTER - .235), (.565, COUNTER - .06), (0, COUNTER - .05)], 36, wave=fold, grain='x')
    # centre line across the chairs stays free for two plates
    bottle(p, (.03, COUNTER, .37), 'Glass', .85)
    p.lathe('Gold', (0, COUNTER, -.38), [(0, 0), (.055, 0), (.06, .012), (.03, .022), (0, .022)], 10)
    p.lathe('Linen', (0, COUNTER + .02, -.38), [(0, 0), (.028, 0), (.026, .11), (0, .105)], 8)
    p.lathe('Flame', (0, COUNTER + .13, -.38), [(0, 0), (.015, .02), (.012, .04), (0, .075)], 6)
    return p


def chair():
    p = Piece('Chair')
    for x in (-.19, .19):
        p.tube('Wood', [(x, .02, .18), (x * .98, .46, .17)], [.03, .036], 7)
        p.tube('Wood', [(x, .02, -.21), (x, .46, -.19), (x * 1.02, .80, -.235), (x * 1.02, 1.06, -.28)], [.03, .036, .035, .032], 7)
        p.ball('Wood', (x * 1.02, 1.10, -.287), (.045, .045, .045), 8, 5)
        p.tube('Wood', [(x, .20, .17), (x, .20, -.19)], .02, 6)
    p.box('Wood', (0, .465, -.01), (.49, .07, .47), .03, seg=2)
    p.box('Team', (0, SEAT - .03, 0), (.42, .06, .40), .028, seg=2)
    for y, z, h in ((.74, -.235, .10), (.95, -.268, .15)):
        p.box('WoodLight', (0, y, z), (.36, h, .045), .02, (-9, 0, 0), seg=2)
    return p


# --- money

def vault():
    p = Piece('Vault')
    p.box('Safe', (0, .44, .02), (.94, .74, .86), .06, seg=2)
    for x in (-.36, .36):
        for z in (-.30, .34):
            p.box('Iron', (x, .05, z), (.14, .10, .14), .02)
    p.box('TeamPaint', (0, .72, .02), (.955, .07, .875), .03)
    p.box('Iron', (0, .40, -.405), (.74, .56, .05), .03, seg=2)
    p.box('SafeDoor', (0, .40, -.43), (.68, .50, .06), .035, seg=2)
    for y in (.24, .56):
        p.tube('Gold', [(-.36, y - .05, -.445), (-.36, y + .05, -.445)], .03, 8)
    # wheel
    p.lathe('Gold', (.10, .40, -.455), [(0, 0), (.14, 0), (.14, .02), (0, .02)], 16, (-90, 0, 0))
    p.lathe('Iron', (.10, .40, -.47), [(0, 0), (.105, 0), (.10, .02), (0, .02)], 14, (-90, 0, 0))
    for i in range(3):
        a = math.pi * i / 3 + .3
        p.tube('Gold', [(.10 - math.cos(a) * .15, .40 - math.sin(a) * .15, -.52), (.10 + math.cos(a) * .15, .40 + math.sin(a) * .15, -.52)], .017, 6)
    p.ball('Gold', (.10, .40, -.52), (.045, .045, .035), 8, 5)
    dollar(p, 'Gold', (-.19, .40, -.463), .24)
    # what is in it, for the camera above
    top = .81
    note_bundle(p, (-.22, top + .037, -.18), 8, (.40, .085, .21))
    note_bundle(p, (-.20, top + .12, -.165), -7, (.40, .085, .21))
    note_bundle(p, (-.20, top + .037, .10), 3, (.40, .085, .21))
    for x, z, n in ((.17, -.24, 5), (.34, -.12, 3), (.15, -.03, 7), (.33, .10, 5), (.16, .20, 3)):
        coins(p, (x, top, z), .095, n, 11)
    for i, (x, y, z) in enumerate(((-.27, 0, .32), (-.08, 0, .32), (-.175, .075, .32))):
        p.box('Gold', (x, top + y + .037, z), (.17, .075, .13), .012, taper=.78)
    return p


def money_bag():
    """Origin at the bottom, so that it also stands on the ground."""
    p = Piece('MoneyBag', ground=False)
    p.lathe('Sack', (0, 0, 0), [(0, 0), (.13, .0), (.20, .05), (.225, .14), (.205, .24), (.13, .33), (.075, .37), (.065, .40), (.085, .44), (.125, .49),
                                (.10, .485), (.05, .43), (0, .42)], 16,
            wave=lambda a, y: 1 + (.07 * math.cos(a * 8) if y > .30 else .02 * math.cos(a * 4)), squash=(1, .82), grain='x')
    p.lathe('Rope', (0, .375, 0), [(.05, 0), (.082, .0), (.092, .018), (.082, .036), (.05, .036)], 12, squash=(1, .85))
    p.tube('Rope', [(.05, .39, -.055), (.09, .34, -.12), (.07, .27, -.17)], .014, 5)
    p.tube('Rope', [(.05, .39, -.055), (.03, .33, -.13), (.0, .29, -.172)], .014, 5)
    p.lathe('Linen', (0, .155, -.165), [(0, 0), (.12, 0), (.115, .018), (0, .02)], 16, (-90, 0, 0))
    dollar(p, 'Leaf', (0, .155, -.19), .17, thick=.16)
    note_bundle(p, (-.035, .49, .01), 90, (.10, .045, .16))
    p.box('Notes', (.045, .50, -.01), (.03, .15, .10), .008, (0, 20, -14))
    p.box('Notes', (-.02, .51, .02), (.03, .17, .10), .008, (0, -25, 10))
    return p


def loot_marker():
    """Shows from afar where a bag of money lies: a glowing ring around it and an arrow above it."""
    p = Piece('LootMarker', ground=False)
    n = 28
    ring = [(x, y, z) for r, y in ((.56, .01), (.70, .01), (.70, .04), (.56, .04)) for x, z in circle(r, n)]
    p.add(ring, [[a * n + k, a * n + (k + 1) % n, (a + 1) % 4 * n + (k + 1) % n, (a + 1) % 4 * n + k] for a in range(4) for k in range(n)], 'Beacon')
    p.lathe('Beacon', (0, 1.25, 0), [(0, 0), (.05, .02), (.27, .30), (.25, .36), (.12, .36), (.12, .62), (.09, .65), (0, .65)], 14)
    return p


def shot_burst():
    """Muzzle flash. The barrel points along x and ends at the origin."""
    p = Piece('ShotBurst', ground=False)
    middle = (.08, 0, 0)
    p.ball('BurstCore', middle, (.115, .115, .115), 12, 8)
    for i in range(9):
        a = TAU * i / 9
        long = .23 if i % 2 else .18
        spike(p, 'Burst', middle, (.35 + .25 * (i % 2), math.cos(a), math.sin(a)), long, .075)
    for i in range(5):
        a = TAU * (i + .5) / 5
        spike(p, 'Burst', middle, (1, math.cos(a) * .55, math.sin(a) * .55), .21, .055)
    return p


def spike(p, part, start, direction, long, r):
    """Tongue of fire: round where it starts, blunt at the tip."""
    start, direction = Vector(start), Vector(direction).normalized()
    p.tube(part, [(start + direction * long * k)[:] for k in (.2, .55, .85, 1)], [r, r * .95, r * .5, r * .2], 7)


# --- food. Origin at the bottom of the plate; the hands grip a plate of this size

PLATE = .27


def plate(p):
    p.lathe('White', (0, 0, 0), [(0, 0), (.15, 0), (.165, .012), (PLATE - .012, .038), (PLATE, .046), (PLATE - .008, .054), (.175, .032), (.16, .024), (0, .024)], 22)


def board(p):
    """Raw ingredients lie on wood, finished dishes on china."""
    p.lathe(['Wood', 'Wood', 'Wood', 'Wood', 'WoodLight'], (0, 0, 0),
            [(0, 0), (PLATE - .02, 0), (PLATE, .012), (PLATE, .034), (PLATE - .014, .045), (0, .045)], 20, grain='x')


def pizza():
    p = Piece('Pizza', ground=False)
    plate(p)
    lumpy = lambda a, y: 1 + .018 * math.sin(a * 5) + .012 * math.sin(a * 9 + 1)
    p.lathe(['Crust', 'Crust', 'Crust', 'Crust', 'Crust', 'Cheese', 'Cheese'], (0, .026, 0),
            [(0, 0), (.20, 0), (.236, .016), (.24, .036), (.222, .054), (.198, .044), (.15, .046), (0, .048)], 24, wave=lumpy, grain='x')
    for i in range(7):
        a, d = i * TAU / 6, (.0 if i == 6 else .125)
        p.lathe('Tomato', (math.cos(a) * d, .068, math.sin(a) * d), [(0, 0), (.046, 0), (.047, .010), (.040, .016), (0, .014)], 11)
    for i, a in enumerate((.52, 1.57, 2.62, 3.66, 4.71, 5.76)):
        if i % 2 == 0:
            leaf(p, (math.cos(a) * .10, .076, math.sin(a) * .10), .042, (0, i * 70, 0), 'Leaf')
        else:
            p.ball('White', (math.cos(a) * .14, .074, math.sin(a) * .14), (.026, .010, .022), 7, 4, lumps=.1)
    return p


def burger():
    p = Piece('Burger', ground=False)
    plate(p)
    p.lathe('Bun', (0, .026, 0), [(0, 0), (.13, 0), (.155, .02), (.155, .045), (.145, .055), (0, .055)], 18)
    p.lathe('Patty', (0, .078, 0), [(0, 0), (.155, 0), (.172, .016), (.168, .04), (.15, .05), (0, .05)], 16, wave=lambda a, y: 1 + .02 * math.sin(a * 7))
    outline = [(-.155, -.155), (0, -.168), (.155, -.155), (.168, 0), (.155, .155), (0, .168), (-.155, .155), (-.168, 0)]
    p.slab('Cheese', outline, .018, .006, (0, .126, 0), (0, 22, 0))
    p.lathe('Tomato', (0, .142, 0), [(0, 0), (.15, 0), (.156, .010), (.15, .022), (0, .022)], 16)
    p.lathe('Lettuce', (0, .160, 0), [(0, 0), (.13, 0), (.18, .004), (.185, .014), (.13, .020), (0, .02)], 24, wave=lambda a, y: 1 + (.06 * math.sin(a * 8) if y > 0 else 0))
    p.lathe('Bun', (0, .176, 0), [(0, 0), (.15, 0), (.163, .018), (.158, .05), (.13, .088), (.08, .113), (0, .122)], 18)
    for i in range(11):
        a, d = i * 2.4, .03 + .0095 * i
        y = .176 + .122 - (d / .163) ** 2.4 * .062
        p.ball('Linen', (math.cos(a) * d, y, math.sin(a) * d), (.009, .006, .014), 5, 3, (0, i * 77, 0))
    return p


def tomatoes():
    p = Piece('Tomatoes', ground=False)
    board(p)
    for i in range(3):
        a = i * TAU / 3 + .5
        tomato(p, (math.cos(a) * .125, .145, math.sin(a) * .125), .118, i * 40)
    return p


def cheese_block():
    p = Piece('CheeseBlock', ground=False)
    board(p)
    wedge(p, (0, .043, 0), .37, .17, (0, 25, 0))
    return p


def dough_ball():
    p = Piece('DoughBall', ground=False)
    board(p)
    p.ball('White', (0, .045, 0), (.22, .006, .21), 12, 4, lumps=.1)
    p.ball('Dough', (0, .125, 0), (.185, .115, .18), 16, 8, lumps=.012)
    return p


def raw_steak():
    p = Piece('Steak', ground=False)
    board(p)
    steak(p, (0, .043, 0), .42, (0, 20, 0))
    return p


# --- the place itself

# Tiles of 1 x 1 m whose middles are on whole metres: x -4 to 5, z -3 to 8
FLOOR_X = range(-6, 6)   # the red restaurant; the blue one is its mirror image
FLOOR_Z = range(-4, 10)


def floor():
    p = Piece('Floor', ground=False, underside=False)
    x0, x1, z0, z1 = FLOOR_X[0] - .5, FLOOR_X[-1] + .5, FLOOR_Z[0] - .5, FLOOR_Z[-1] + .5
    cx, cz, w, d = (x0 + x1) / 2, (z0 + z1) / 2, x1 - x0, z1 - z0
    p.add([(x0, .004, z0), (x1, .004, z0), (x1, .004, z1), (x0, .004, z1), (cx, -.1, cz)],
          [[0, 1, 2, 3], [0, 1, 4], [1, 2, 4], [2, 3, 4], [3, 0, 4]], 'Grout')
    for x in FLOOR_X:
        for z in FLOOR_Z:
            light = (x + z) % 2 == 0
            shade = ('TileLight', 'TileCream') if light else ('TileOrange', 'TileRust')
            part = shade[1 if p.random.random() < .35 else 0]
            half, top = .488, .47
            verts = [(sx * half, .003, sz * half) for sx, sz in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
            verts += [(sx * top, .014, sz * top) for sx, sz in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
            p.add(verts, [[0, 1, 5, 4], [1, 2, 6, 5], [2, 3, 7, 6], [3, 0, 4, 7], [4, 5, 6, 7], [3, 2, 1, 0]], part, (x, 0, z))
    for part, inside, wide, high in (('TeamPaint', 0, .16, .016), ('Stone', .16, .24, .03)):
        middle = inside + wide / 2
        length_x, length_z = w + 2 * (inside + wide), d + 2 * inside
        for s in (-1, 1):
            p.box(part, (cx, high / 2 - .02, cz + s * (d / 2 + middle)), (length_x, high + .04, wide), .01, grain='x')
            p.box(part, (cx + s * (w / 2 + middle), high / 2 - .02, cz), (wide, high + .04, length_z), .01, grain='z')
    return p


def planter():
    p = Piece('Planter')
    p.lathe(['Terracotta'] * 6 + ['Soot'], (0, 0, 0), [(0, 0), (.17, 0), (.19, .02), (.25, .34), (.29, .35), (.29, .44), (.24, .44), (0, .40)], 16)
    p.lathe('Team', (0, .17, 0), [(0, 0), (.222, 0), (.235, .07), (0, .07)], 16)
    bush(p, (0, .38, 0), .33, .52, 8)
    for i in range(9):
        a, d = i * 2.4 + .7, .10 + .034 * i
        p.ball(('Blossom', 'BlossomTwo', 'White')[i % 3], (math.cos(a) * d, .97 - d * d * 1.9, math.sin(a) * d), (.07, .06, .07), 8, 6)
    return p


def lantern():
    """Lamp post. The light hangs over the side that looks at +x."""
    p = Piece('Lantern')
    p.lathe('Stone', (0, 0, 0), [(0, 0), (.16, 0), (.17, .04), (.12, .14), (.08, .16), (0, .16)], 12)
    p.tube('WoodDark', [(0, .1, 0), (0, 1.2, 0), (0, 2.42, 0)], [.06, .052, .05], 12)
    p.box('TeamPaint', (0, 1.55, 0), (.13, .16, .13), .03)
    p.ball('Gold', (0, 2.49, 0), (.075, .075, .075), 12, 8)
    p.tube('Iron', [(0, 2.12, 0), (.05, 2.22, 0), (.12, 2.30, 0), (.20, 2.345, 0), (.28, 2.35, 0), (.35, 2.325, 0), (.39, 2.28, 0), (.40, 2.24, 0)], .022, 8)
    p.lathe('Iron', (.40, 2.18, 0), [(0, 0), (.13, 0), (.12, .025), (.04, .07), (0, .07)], 20)
    p.lathe('Lamp', (.40, 1.87, 0), [(0, 0), (.07, 0), (.11, .022), (.139, .06), (.154, .11), (.155, .16), (.145, .21), (.122, .26), (.09, .31), (0, .31)], 22)
    p.lathe('Iron', (.40, 1.84, 0), [(0, 0), (.06, 0), (.095, .035), (0, .035)], 20)
    return p


def shop_stand():
    """Market stall on 1 x 1 m, sold from the front (-z)."""
    p = Piece('ShopStand')
    p.box('Wood', (0, .42, .02), (.92, .78, .90), .03)
    for i in range(6):
        p.box('Teal' if i % 2 else 'Linen', (-.40 + i * .16, .42, -.44), (.145, .70, .04), .012, grain='y')
    p.box('WoodLight', (0, COUNTER - .04, 0), (1.0, .08, 1.0), .03, seg=2)
    for x in (-.44, .44):
        p.tube('WoodDark', [(x, .8, .44), (x, 1.86, .44)], .04, 7)
    # awning, cut back so the day camera sees the goods
    stripes_awning(p, 1.0, 5, .42, .18, 1.92, .48)
    p.box('Wood', (-.24, COUNTER + .05, -.20), (.42, .11, .40), .02)
    for i in range(4):
        tomato(p, (-.34 + .20 * (i % 2), COUNTER + .15, -.29 + .19 * (i // 2)), .10, i * 40, 8, 5)
    for x in (.14, .33):   # running shoes
        p.ball('Shoe', (x, COUNTER + .06, -.26), (.075, .055, .16), 8, 5)
        p.ball('Shoe', (x, COUNTER + .10, -.16), (.068, .10, .085), 8, 5)
        p.box('White', (x, COUNTER + .018, -.235), (.15, .036, .34), .017)
    for i, x in enumerate((-.30, -.12)):
        bottle(p, (x, COUNTER, .20), ('GlassRed', 'Glass')[i], 1.1)
    coins(p, (.24, COUNTER, .16), .09, 5, 10)
    # sign
    p.lathe('WoodDark', (0, 2.08, .42), [(0, 0), (.21, 0), (.21, .06), (0, .06)], 16, (-90, 0, 0))
    p.lathe('Gold', (0, 2.08, .375), [(0, 0), (.17, 0), (.16, .03), (0, .03)], 16, (-90, 0, 0))
    dollar(p, 'WoodDark', (0, 2.08, .335), .24, thick=.15)
    return p


ALL = {
    'Restaurant': [oven, grill, lambda: crate('TomatoCrate', fill_tomato), lambda: crate('CheeseCrate', fill_cheese),
                   lambda: crate('DoughCrate', fill_dough), lambda: crate('MeatCrate', fill_meat), counter, table, chair,
                   vault, money_bag, loot_marker, shot_burst, floor, planter, lantern, shop_stand],
    'Food': [pizza, burger, tomatoes, cheese_block, dough_ball, raw_steak],
}
