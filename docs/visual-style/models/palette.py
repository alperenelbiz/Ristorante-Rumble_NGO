"""The looks of all pieces: one column of the palette texture per part.

name: colour, roughness, light that comes through, rim light, glow, plaster, wood grain, weave, flags
Flag T: takes the team colour. Flag N: glows at night only.
"""

WIDTH = 64

PARTS = {
    'Team':       ('F03E3E', .85, .35, .7, 0, 0, 0, .12, 'T'),
    'Checked':    ('F03E3E', .85, .35, .7, 0, 0, 0, .7, 'T'),
    'White':      ('FFF8EC', .15, .15, .6, 0, 0, 0, 0, ''),
    'Linen':      ('FFF1DC', .85, .35, .7, 0, 0, 0, .12, ''),
    'TeamPaint':  ('F03E3E', .45, .05, .6, 0, 0, .8, 0, 'T'),
    'Terracotta': ('E5673A', .8, .05, .5, 0, .7, 0, 0, ''),
    'Brick':      ('C9502E', .85, .05, .5, 0, .8, 0, 0, ''),
    'TileLight':  ('AC8058', .8, .05, .2, 0, .25, 0, 0, ''),
    'TileCream':  ('A3774F', .8, .05, .2, 0, .25, 0, 0, ''),
    'TileOrange': ('93583A', .8, .05, .2, 0, .3, 0, 0, ''),
    'TileRust':   ('8B5135', .8, .05, .2, 0, .3, 0, 0, ''),
    'Grout':      ('5F4232', .9, 0, 0, 0, .5, 0, 0, ''),
    'Plaster':    ('FFC98A', .85, .1, .4, 0, .4, 0, 0, ''),
    'PaleClay':   ('FFE0B8', .8, .1, .5, 0, .9, 0, 0, ''),
    'Stone':      ('DCC6A4', .7, .05, .4, 0, 1, 0, 0, ''),
    'Wood':       ('B5652F', .5, .05, .5, 0, 0, 1, 0, ''),
    'WoodLight':  ('D9954F', .55, .05, .5, 0, 0, 1, 0, ''),
    'WoodDark':   ('6B3420', .5, .05, .6, 0, 0, 1, 0, ''),
    'Teal':       ('1FA6A0', .5, .05, .6, 0, 0, .8, 0, ''),
    'Iron':       ('3A3546', .4, 0, .8, 0, .3, 0, 0, ''),
    'Steel':      ('98A4B8', .25, 0, .7, 0, .15, 0, 0, ''),
    'Gold':       ('FFB92E', .15, .25, .8, 0, 0, 0, 0, ''),
    'Safe':       ('3F6C7A', .35, 0, .9, 0, .2, 0, 0, ''),
    'SafeDoor':   ('5B93A0', .3, 0, .8, 0, .2, 0, 0, ''),
    'Notes':      ('43A84F', .8, .2, .6, 0, 0, 0, .2, ''),
    'Sack':       ('E3BC7C', .9, .3, .7, 0, 0, 0, .25, ''),
    'Rope':       ('8A5A2E', .8, .1, .5, 0, 0, 0, .3, ''),
    'Tomato':     ('F0301C', .1, .8, .7, 0, 0, 0, 0, ''),
    'Leaf':       ('3BA24B', .55, .8, .6, 0, .3, 0, 0, ''),
    'LeafLight':  ('8ED24A', .55, .9, .6, 0, .3, 0, 0, ''),
    'Lettuce':    ('7CCB3C', .5, .9, .6, 0, .3, 0, 0, ''),
    'Cheese':     ('FFC92E', .3, .7, .6, 0, .25, 0, 0, ''),
    'CheeseHole': ('E8930F', .5, .5, 0, 0, 0, 0, 0, ''),
    'Rind':       ('F08A24', .4, .4, .7, 0, .2, 0, 0, ''),
    'Dough':      ('F8E3BC', .7, .6, .5, 0, .35, 0, 0, ''),
    'Crust':      ('DB8A3A', .6, .3, .5, 0, .7, 0, 0, ''),
    'Bun':        ('E89A44', .3, .4, .6, 0, .25, 0, 0, ''),
    'Meat':       ('D2323C', .25, .7, .6, 0, .3, 0, 0, ''),
    'Fat':        ('FFE2CE', .3, .7, .6, 0, .15, 0, 0, ''),
    'Patty':      ('6E3820', .5, .15, .5, 0, 1, 0, 0, ''),
    'Fire':       ('FF7A1E', .9, 0, 0, 2.6, 0, 0, 0, ''),
    'Flame':      ('FFC24A', .9, 0, 0, 3.2, 0, 0, 0, ''),
    'Ember':      ('E03A14', .9, 0, 0, 1.4, .8, 0, 0, ''),
    'Soot':       ('2A1614', .95, 0, .2, 0, .6, 0, 0, ''),
    'Lamp':       ('FFB860', .6, .8, .6, 1.9, 0, 0, 0, 'N'),
    'Blossom':    ('FF4F7A', .6, .8, .6, 0, 0, 0, 0, ''),
    'BlossomTwo': ('FFD23F', .6, .8, .6, 0, 0, 0, 0, ''),
    'Glass':      ('2E9A4A', .08, .8, .8, 0, 0, 0, 0, ''),
    'GlassRed':   ('D3263E', .08, .9, .8, 0, 0, 0, 0, ''),
    'Shoe':       ('2F9BE8', .4, .1, .7, 0, 0, 0, .1, ''),
    'Paving':     ('A8949A', .8, 0, .1, 0, .6, 0, 0, ''),
    'PavingDark': ('97848F', .8, 0, .1, 0, .6, 0, 0, ''),
    'PavingWarm': ('C9A88E', .8, 0, .1, 0, .6, 0, 0, ''),
    'Joint':      ('75666F', .9, 0, 0, 0, .4, 0, 0, ''),
    'Rose':       ('F2A48C', .85, .1, .3, 0, .4, 0, 0, ''),
    'Butter':     ('FFDF9E', .85, .1, .3, 0, .4, 0, 0, ''),
    'Window':     ('FFB04E', .3, .4, .3, .8, 0, 0, 0, 'N'),
    'Water':      ('3FC3DC', .05, .5, .8, 0, 0, 0, 0, ''),
    'Burst':      ('FF6A00', .9, 0, 0, .8, 0, 0, 0, ''),
    'BurstCore':  ('FFE680', .9, 0, 0, 1.6, 0, 0, 0, ''),
    'Beacon':     ('FFC21E', .4, .3, .6, 1.5, 0, 0, 0, ''),
}


def linear(hex_colour):
    values = [int(hex_colour[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return [v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4 for v in values]


def pixels():
    """Four rows of WIDTH pixels, from the bottom: colour, surface, detail, flags. Glow is stored as glow / 4."""
    blank = [0.5, 0.5, 0.5, 1.0]
    rows = [[blank] * WIDTH for _ in range(4)]
    for i, (hex_colour, rough, through, rim, glow, plaster, wood, weave, flags) in enumerate(PARTS.values()):
        rows[0][i] = [int(hex_colour[k:k + 2], 16) / 255 for k in (0, 2, 4)] + [1]
        rows[1][i] = [rough, through, rim, 1]
        rows[2][i] = [plaster, wood, weave, 1]
        rows[3][i] = [glow / 4, float('T' in flags), float('N' in flags), 1]
    return [value for row in rows for pixel in row for value in pixel]
