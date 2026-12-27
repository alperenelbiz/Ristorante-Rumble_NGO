"""Models for the blocks of the night arena, cut to the sizes in NightArenaLayout.asset.

A block without a model stays a plain cube, so the layout can change first and get its looks later.
Run build.py again after a block changed its size. Models show the blue half, the red one is mirrored.
"""
import math
import re
from pathlib import Path

from kit import Piece
from pieces import stripes_awning, tomato, wedge

LAYOUT = Path(__file__).resolve().parents[3] / 'Assets/Data/Settings/NightArenaLayout.asset'
BLOCK = re.compile(r'  - name: (\S+)\n    min: \{(.*)\}\n    max: \{(.*)\}')
ROOM = (-5, 10)   # z of the restaurants, whose outer wall is the row of houses


def brick(p, part, pos, size):
    """Box without rounded edges, for the many small parts that are only seen from afar."""
    x, y, z = (s / 2 for s in size)
    verts = [(sx * x, sy * y, sz * z) for sy in (-1, 1) for sx, sz in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    p.add(verts, [[0, 1, 2, 3], [7, 6, 5, 4], [0, 4, 5, 1], [1, 5, 6, 2], [2, 6, 7, 3], [3, 7, 4, 0]], part, pos)


def spread(length, step):
    """Middles of equal parts of about this step."""
    n = max(1, round(length / step))
    return [-length / 2 + length / n * (i + .5) for i in range(n)], length / n


# Each maker gets the piece and the size of the block. The block stands on y = 0 around the origin.

def wall(p, w, h, d):
    long = max(w, d)
    if d > w:
        p.at(rot=(0, 90, 0))
    thick = min(w, d)
    p.box('Stone', (0, .13, 0), (long, .26, thick + .06), .03)
    p.box('Plaster', (0, h / 2, 0), (long, h - .1, thick - .04), .02)
    planks, width = spread(long, .55)
    for side in (-1, 1):
        for x in planks:
            brick(p, 'Teal', (x, .60, side * thick / 2), (width - .03, .70, .035))
        p.box('WoodDark', (0, .98, side * thick / 2), (long, .07, .06), .015)
        brick(p, 'TeamPaint', (0, 1.10, side * thick / 2), (long, .12, .02))
    tiles, width = spread(long, .42)
    for i, x in enumerate(tiles):
        half, lift = width * .54, .014 * (i % 2)
        ring = lambda at: [(at, h - .08 + lift + math.sin(a) * .13, math.cos(a) * (thick / 2 + .07))
                           for a in (0, .63, 1.26, 1.88, 2.51, math.pi)]
        p.rings([ring(x - half), ring(x + half)], 'Terracotta' if i % 3 else 'Brick', grain='x')


def lintel(yaw):
    """Beam over a door with a sign and an awning in the team's colour. yaw turns the awning to the street."""
    def make(p, w, h, d):
        p.at(rot=(0, yaw, 0))
        long = max(w, d)
        p.box('WoodDark', (0, h / 2, 0), (long, h, .30), .03)
        p.box('TeamPaint', (0, h / 2, .15), (long - .3, h - .16, .05), .02)
        stripes_awning(p, long, 7 if long > 2.5 else 5, .62, .28, h - .06, -.14)
    return make


def screen(p, w, h, d):
    for i, z in enumerate(spread(d, .52)[0]):
        p.box('Wood', (0, h / 2, z), (w * .6, h - .04, .50), .03, grain='y')
        p.box('TeamPaint', (0, h / 2, z), (w * .8, h - .5, .36), .03)
    for y in (.12, h - .1):
        p.box('WoodDark', (0, y, 0), (w, .16, d), .03)


def lamp(p, w, h, d):
    p.lathe('Iron', (0, h - .10, 0), [(0, 0), (.17, 0), (.15, .03), (.05, .09), (0, .09)], 18)
    p.lathe('Lamp', (0, .05, 0), [(0, 0), (.07, 0), (.11, .025), (.135, .065), (.141, .11), (.133, .16), (.11, .2), (0, .2)], 20)
    p.lathe('Iron', (0, 0, 0), [(0, 0), (.06, 0), (.10, .05), (0, .05)], 18)


def window(p, x, y, shutters):
    brick(p, 'White', (x, y, 0), (1.06, 1.26, .12))
    brick(p, 'Window', (x, y, -.02), (.88, 1.08, .12))
    brick(p, 'White', (x, y, -.04), (.06, 1.08, .12))
    brick(p, 'White', (x, y + .12, -.04), (.88, .06, .12))
    for s in (-1, 1):
        p.box(shutters, (x + s * .78, y, -.03), (.46, 1.24, .07), .02, grain='y')
    p.box('Wood', (x, y - .76, -.11), (1.06, .18, .22), .03)
    for i in range(4):
        p.ball(('Blossom', 'Leaf', 'BlossomTwo', 'LeafLight')[i], (x - .36 + i * .24, y - .62, -.12), (.15, .12, .12), 7, 4)


def door(p, x, part):
    brick(p, 'Stone', (x, 1.12, 0), (1.36, 2.24, .12))
    p.box(part, (x, 1.04, -.04), (1.08, 2.04, .10), .02, grain='y')
    brick(p, 'Window', (x, 1.66, -.06), (.62, .42, .10))
    p.ball('Gold', (x + .4, 1.02, -.11), (.05, .05, .05), 7, 4)


def house(plaster, shutters, *fronts):
    """fronts: which sides are seen, as (axis, sign)."""
    def make(p, w, h, d):
        brick(p, plaster, (0, h / 2, 0), (w, h, d))
        for axis, sign in fronts:
            long, deep = (d, w) if axis == 'x' else (w, d)
            place = (sign * deep / 2, 0, 0) if axis == 'x' else (0, 0, sign * deep / 2)
            # The front is made looking at -z
            p.at(place, (0, {('x', -1): 90, ('x', 1): -90, ('z', -1): 0, ('z', 1): 180}[axis, sign], 0))
            brick(p, 'Stone', (0, .2, 0), (long, .4, .10))
            brick(p, 'Stone', (0, h - .12, 0), (long, .24, .16))
            for i, x in enumerate(spread(long, 3.1)[0]):
                window(p, x, h - 1.25, shutters)
                z = p.middle[2] - x if axis == 'x' else None
                if i % 2 == 0 and not (axis == 'x' and ROOM[0] - 1 < z < ROOM[1] + 1):
                    door(p, x, shutters)
    return make


def roof(p, w, h, d):
    """Rows of round tiles that run over the short side."""
    if w > d:
        p.at(rot=(0, 90, 0))
        w, d = d, w
    brick(p, 'Brick', (0, h * .3, 0), (w, h * .6, d))
    rows, width = spread(d, .5)
    steps, length = spread(w, 1.6)
    for z in rows:
        for x in steps:
            r = width * .5
            ring = lambda at, lift: [(at, h * .5 + lift + math.sin(a) * h * .42, z + math.cos(a) * r) for a in (0, .8, 1.57, 2.34, math.pi)]
            p.rings([ring(x - length / 2, 0), ring(x + length / 2 + .03, .03)], 'Brick' if p.random.random() < .3 else 'Terracotta', grain='x')


def crates(p, w, h, d):
    (xs, cw), (zs, cd) = spread(w, 1.15), spread(d, 1.15)
    n = max(1, round(h / 1.15))
    ch = h / n
    for x in xs:
        for z in zs:
            for i in range(n):
                y = i * ch
                brick(p, 'WoodDark', (x, y + ch / 2, z), (cw - .10, ch - .04, cd - .10))
                for k in range(3):
                    p.box('WoodLight', (x, y + ch * (k + .5) / 3, z), (cw - .05, ch / 3 - .06, cd - .05), .015)
                for sx in (-1, 1):
                    for sz in (-1, 1):
                        p.box('Wood', (x + sx * (cw / 2 - .06), y + ch / 2, z + sz * (cd / 2 - .06)), (.12, ch - .01, .12), .02)


def barrels(p, w, h, d):
    for x in spread(w, d)[0]:
        r = min(d, w) / 2
        p.lathe(['WoodLight', 'Iron', 'WoodLight', 'WoodLight', 'Iron', 'WoodLight', 'Wood', 'Wood'], (x, 0, 0),
                [(r * .82, 0), (r * .91, .22), (r * .95, .34), (r, h / 2), (r * .95, h - .34), (r * .91, h - .22), (r * .82, h), (r * .74, h - .03), (0, h - .03)], 14)


def planter(p, w, h, d):
    box = h * .62
    p.box('Teal', (0, box / 2, 0), (w - .04, box, d - .04), .03)
    for y in (.06, box):
        p.box('WoodDark', (0, y, 0), (w, .11, d), .025)
    blooms = iter(range(99))
    (xs, cw), (zs, cd) = spread(w, .75), spread(d, .75)
    for x in xs:
        for z in zs:
            p.ball('LeafLight' if p.random.random() < .4 else 'Leaf', (x, box + .14, z), (cw * .60, h - box - .10, cd * .60), 14, 9)
            for _ in range(2):
                a = p.random.random() * 6.3
                p.ball(('Blossom', 'BlossomTwo', 'White')[next(blooms) % 3], (x + math.cos(a) * cw * .3, h - .03, z + math.sin(a) * cd * .3), (.09, .08, .09), 8, 6)


def hedge(p, w, h, d):
    p.box('Stone', (0, .16, 0), (w, .32, d), .04)
    p.box('Leaf', (0, h / 2 + .1, 0), (w - .24, h - .5, d - .24), .22, seg=3)
    (xs, cw), (ys, ch), (zs, cd) = spread(w, .72), spread(h - .3, .62), spread(d, .72)
    for x in xs:
        for y in ys:
            for z in zs:
                size = p.random.uniform(.90, 1.04)   # uneven, or it looks like stacked balls
                p.ball('LeafLight' if p.random.random() < .25 else 'Leaf',
                       (x + cw * p.random.uniform(-.07, .07), .3 + (h - .3) / 2 + y + ch * p.random.uniform(-.09, .05), z),
                       (cw * .74 * size, ch * .74 * size, cd * .66 * size), 14, 9, (0, p.random.random() * 40, 0))


def kiosk(p, w, h, d):
    p.box('Stone', (0, .10, 0), (w + .04, .20, d + .04), .03)
    brick(p, 'Wood', (0, h / 2, 0), (w - .06, h, d - .06))
    for long, deep, yaw in ((w, d, 0), (w, d, 180), (d, w, 90), (d, w, -90)):
        p.at(rot=(0, yaw, 0))
        xs, width = spread(long, .4)
        for i, x in enumerate(xs):
            brick(p, 'Teal' if i % 2 else 'Linen', (x, .62, -deep / 2), (width - .02, .84, .05))
        for x in (-long / 2 + .06, long / 2 - .06):
            p.box('WoodDark', (x, h / 2, -deep / 2 + .04), (.16, h, .16), .02)
        openings, width = spread(long - .3, 2.4)
        for x in openings:
            brick(p, 'Window', (x, 1.56, -deep / 2 + .02), (width - .3, .86, .06))
            for k in (-1, 0, 1):
                brick(p, 'WoodDark', (x + k * (width - .3) / 2, 1.56, -deep / 2), (.07, .92, .08))
            for k in (-1, 1):
                brick(p, 'WoodDark', (x + k * (width - .3) / 4, 1.56, -deep / 2), (.035, .90, .07))
            brick(p, 'WoodDark', (x, 1.70, -deep / 2), (width - .3, .035, .07))
        p.box('WoodLight', (0, 1.08, -deep / 2 - .04), (long, .08, .24), .025)
        stripes_awning(p, long - .1, round(long / .45) | 1, .42, .16, h - .16, -deep / 2, plain=True)


def fountain(p, w, h, d):
    fit = (w / 2, d / 2)
    p.lathe(['Stone'] * 7 + ['Water'], (0, 0, 0),
            [(.95, 0), (1, .08), (.94, .16), (.94, .66), (1, .72), (1, .82), (.84, .82), (.84, .70), (0, .70)], 20, squash=fit)
    p.lathe(['Stone', 'Stone', 'Stone', 'Stone', 'Stone', 'Water'], (0, .6, 0), [(.20, 0), (.14, .2), (.16, .5), (.52, .66), (.55, .74), (.46, .74), (0, .70)], 14)
    p.ball('Water', (0, 1.42, 0), (.13, .22, .13), 8, 6)


def statue(p, w, h, d):
    """A golden chef's hat on a stone block."""
    p.box('Stone', (0, .16, 0), (w, .32, d), .05)
    p.box('PaleClay', (0, .72, 0), (w - .3, .90, d - .3), .05)
    p.box('Stone', (0, 1.22, 0), (w - .12, .16, d - .12), .04)
    p.lathe('Gold', (0, 1.30, 0), [(0, 0), (.50, 0), (.53, .04), (.53, .20), (.49, .24), (.47, .72), (0, .72)], 18)
    for i in range(7):
        a = i * math.tau / 7
        p.ball('Gold', (math.cos(a) * .42, 1.30 + .84, math.sin(a) * .42), (.31, .29, .31), 9, 6)
    p.ball('Gold', (0, 1.30 + .98, 0), (.5, .32, .5), 12, 6)


def stall(p, w, h, d):
    """Market stall that is sold from both sides, closed in the middle."""
    p.box('Wood', (0, .42, 0), (w - .1, .84, d - .16), .03)
    p.box('WoodLight', (0, .87, 0), (w, .08, d), .025)
    p.box('WoodLight', (0, 1.5, 0), (w - .1, 1.3, .08), .02)
    for x in (-w / 2 + .06, w / 2 - .06):
        p.box('WoodDark', (x, h / 2 - .06, 0), (.12, h - .12, .14), .02)
    xs, width = spread(w - .1, .32)
    for yaw in (0, 180):
        p.at(rot=(0, yaw, 0))
        for i, x in enumerate(xs):
            brick(p, 'Teal' if i % 2 else 'Linen', (x, .44, -d / 2 + .07), (width - .02, .72, .04))
        stripes_awning(p, w + .1, 9, .56, .24, h, 0, plain=True)
        p.box('Wood', (-.72, .96, -.27), (.70, .12, .36), .02)
        for i in range(3):
            tomato(p, (-.94 + i * .22, 1.08, -.27), .11, i * 50, 8, 5)
        wedge(p, (.15, .92, -.10), .3, .18, (0, 160, 0))
        p.ball('Crust', (.80, 1.0, -.27), (.30, .11, .12), 9, 6)


def paving():
    """The ground of the streets and the plaza. Lies just above the plain ground of the scene."""
    p = Piece('Paving', ground=False, underside=False)
    p.middle = (0, 0, 0)
    houses = [((-12, -5), (12, 19)), ((-5, 10), (6, 19))]
    flat = lambda x0, x1, z0, z1, y, part: p.add([(x0, y, z0), (x1, y, z0), (x1, y, z1), (x0, y, z1), ((x0 + x1) / 2, y - .1, (z0 + z1) / 2)],
                                                 [[0, 1, 2, 3], [0, 1, 4], [1, 2, 4], [2, 3, 4], [3, 0, 4]], part)
    for x, z0, z1 in ((19, 10, 24.2), (6, -5, 10), (12, -12, -5)):
        flat(-x, x, z0, z1, .005, 'Joint')
    for row in range(-12, 24):
        x = -19 - (row % 2) * .5
        while x < 19:
            x0, x1 = max(x, -19) + .015, min(x + 1, 19) - .015
            cx, cz = (x0 + x1) / 2, row + .5
            x += 1
            if x1 - x0 < .1 or any(z0 < cz < z1 and a < abs(cx) < b for (z0, z1), (a, b) in houses):
                continue
            ring = math.hypot(cx, cz - 12.3)
            shade = 'PavingWarm' if ring < 3.4 or 4.6 < ring < 5.6 or (abs(cx) > 4.6 and cz < 10) else 'Paving'
            flat(x0, x1, row + .015, row + .985, .013, 'PavingDark' if p.random.random() < .22 else shade)
    return p


MAKERS = [
    (r'(Front|Side|Back)Wall_', wall, True), (r'FrontDoor_', lintel(180), False), (r'SideDoor_', lintel(90), False),
    (r'BackDoor_', lintel(0), False), (r'VaultScreen', screen, True), (r'\w+Lantern', lamp, False),
    (r'EdgeHouse_South', house('Rose', 'Teal', ('x', -1)), True), (r'EdgeHouse_Middle', house('Butter', 'Wood', ('x', -1)), True),
    (r'EdgeHouse_North', house('Plaster', 'Teal', ('x', -1)), True), (r'YardHouse', house('Butter', 'Teal', ('x', -1)), True),
    (r'SouthHouse', house('Rose', 'Wood', ('z', 1)), True), (r'NorthHouse', house('Rose', 'Teal', ('z', -1)), True),
    (r'\w+Roof', roof, False), (r'PlazaBench', barrels, True), (r'MarketStall', stall, True), (r'(Yard|Street|Plaza|North)(Stack|Crates|Corner)', crates, True),
    (r'\w*Planter', planter, True), (r'\w*Hedge|CornerTree', hedge, True), (r'YardShed$|Kiosk$', kiosk, True),
    (r'Fountain', fountain, True), (r'Statue', statue, True),
]


def pieces():
    def maker(name, low, high, make, ground):
        def build():
            p = Piece(name, ground)
            p.middle = [(a + b) / 2 for a, b in zip(low, high)]
            make(p, *(b - a for a, b in zip(low, high)))
            return p
        return build

    found = [paving]
    for name, low, high in BLOCK.findall(LAYOUT.read_text()):
        low, high = ([float(v.split(':')[1]) for v in point.split(',')] for point in (low, high))
        for pattern, make, ground in MAKERS:
            if re.match(pattern, name):
                found.append(maker(name, low, high, make, ground))
                break
    return found
