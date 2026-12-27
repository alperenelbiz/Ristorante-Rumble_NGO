"""The palette of palette.py as pixels, and one tileable detail texture: plaster, wood grain and weave in r, g and b."""
import bpy
import numpy as np

import palette

SIZE = 256


def noise(rng, across, along, octaves=4):
    """Tileable value noise between 0 and 1, `across` by `along` cells at the first octave."""
    total, weight = np.zeros((SIZE, SIZE)), 1.0
    for _ in range(octaves):
        grid = rng.random((along, across))
        ys, xs = np.arange(SIZE) / SIZE * along, np.arange(SIZE) / SIZE * across
        y0, x0 = ys.astype(int), xs.astype(int)
        fy, fx = ys - y0, xs - x0
        fy, fx = (fy * fy * (3 - 2 * fy))[:, None], (fx * fx * (3 - 2 * fx))[None, :]
        y1, x1 = (y0 + 1) % along, (x0 + 1) % across
        total += weight * ((grid[y0][:, x0] * (1 - fx) + grid[y0][:, x1] * fx) * (1 - fy) +
                           (grid[y1][:, x0] * (1 - fx) + grid[y1][:, x1] * fx) * fy)
        weight, across, along = weight * .5, min(across * 2, SIZE), min(along * 2, SIZE)
    return (total - total.min()) / (total.max() - total.min())


def detail():
    rng = np.random.default_rng(7)
    plaster = noise(rng, 4, 4, 5)
    bend = noise(rng, 2, 3, 2)
    rows = (np.arange(SIZE)[:, None] / SIZE + bend * .10) * 9
    wood = .6 * np.abs((rows % 1) * 2 - 1) + .4 * noise(rng, 3, 48, 2)
    y, x = np.mgrid[0:SIZE, 0:SIZE] / SIZE * 2 * np.pi * 24
    weave = .5 + .25 * (np.sin(x) + np.sin(y))
    return np.stack([plaster, wood, weave, np.ones_like(wood)], axis=-1)


def write(path, pixels, width, height):
    image = bpy.data.images.new(path.stem, width, height, alpha=False)
    image.colorspace_settings.name = 'Non-Color'
    image.pixels.foreach_set(np.asarray(pixels, dtype=np.float32).ravel())
    image.filepath_raw, image.file_format = str(path), 'PNG'
    image.save()
    bpy.data.images.remove(image)


def save(folder):
    folder.mkdir(parents=True, exist_ok=True)
    write(folder / 'Palette.png', palette.pixels(), palette.WIDTH, 4)
    write(folder / 'Detail.png', detail(), SIZE, SIZE)
