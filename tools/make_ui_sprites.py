# /// script
# requires-python = ">=3.11"
# dependencies = ["pillow"]
# ///
"""Draws every interface sprite into Assets/Art/UI.

Run from the repo root:  uv run tools/make_ui_sprites.py
Shapes that get their colour in Unity are white. The import settings are in the .meta files.
"""

from __future__ import annotations

import math
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw, ImageFilter

OUT = Path(__file__).resolve().parent.parent / "Assets/Art/UI"
SS = 4  # drawn this much larger, then scaled down for smooth edges

WOOD = "#4A2418"
CREAM = "#FFF3DC"
TEAL = "#1FA6A0"
TEAL_DARK = "#157A76"
BRASS = "#F7A23A"
BRASS_LIGHT = "#FFD27A"
RED = "#F03E3E"

Point = tuple[float, float]


def canvas(width: int, height: int) -> Image.Image:
    return Image.new("RGBA", (width * SS, height * SS), (255, 255, 255, 0))


def scaled(*values: float) -> list[float]:
    return [v * SS for v in values]


def save(image: Image.Image, name: str) -> None:
    OUT.mkdir(parents=True, exist_ok=True)
    image.resize((image.width // SS, image.height // SS), Image.LANCZOS).save(OUT / f"{name}.png")


def tinted(alpha: Image.Image) -> Image.Image:
    """White everywhere, so no dark fringe shows at the edges when Unity tints it."""
    image = Image.new("RGBA", alpha.size, (255, 255, 255, 0))
    image.putalpha(alpha)
    return image


def rounded(size: int, inset: float, radius: float) -> Image.Image:
    mask = Image.new("L", (size * SS, size * SS), 0)
    box = scaled(inset, inset, size - inset, size - inset)
    ImageDraw.Draw(mask).rounded_rectangle([box[0], box[1], box[2] - 1, box[3] - 1], radius * SS, fill=255)
    return mask


def panel_and_frame() -> None:
    outer = rounded(96, 0, 28)
    save(tinted(outer), "Panel")
    save(tinted(ImageChops.subtract(outer, rounded(96, 6, 22))), "Frame")


def block() -> None:
    """Plain white, for bars that Unity cuts off with fillAmount: that needs a sprite."""
    save(tinted(Image.new("L", (8 * SS, 8 * SS), 255)), "Block")


def awning() -> None:
    """One dark and one light stripe with a round end; tiles sideways."""
    image = canvas(128, 112)
    draw = ImageDraw.Draw(image)
    for x, light, dark in ((0, TEAL, TEAL_DARK), (64, CREAM, "#E9CFA4")):
        draw.rectangle(scaled(x, 0, x + 64, 80), fill=light)
        draw.rounded_rectangle(scaled(x, 40, x + 64, 112), 32 * SS, fill=dark)
        draw.rectangle(scaled(x, 40, x + 64, 72), fill=light)
    save(image, "Awning")


def tiles() -> None:
    """Two by two floor tiles in the colours of the style guide."""
    image = Image.new("RGBA", (256 * SS, 256 * SS), "#E08F52")
    draw = ImageDraw.Draw(image)
    for x in range(2):
        for y in range(2):
            colour, edge = (("#FFE9C2", "#FFF5E0"), ("#F3A468", "#F8B985"))[(x + y) % 2]
            left, top = x * 128 + 3, y * 128 + 3
            draw.rounded_rectangle(scaled(left, top, left + 122, top + 122), 14 * SS, fill=edge)
            draw.rounded_rectangle(scaled(left, top + 5, left + 122, top + 122), 14 * SS, fill=colour)
    save(image, "Tiles")


def edge_glow() -> None:
    """Clear in the middle, full at the border of the screen."""
    size = 256
    image = Image.new("L", (size, size))
    for y in range(size):
        for x in range(size):
            u, v = abs(x / (size - 1) * 2 - 1), abs(y / (size - 1) * 2 - 1)
            distance = (u**4 + v**4) ** 0.25
            image.putpixel((x, y), round(255 * min(1.0, max(0.0, (distance - 0.76) / 0.42)) ** 1.6))
    OUT.mkdir(parents=True, exist_ok=True)
    tinted(image).save(OUT / "EdgeGlow.png")


def icon(name: str, shapes: list[tuple[str, Image.Image]]) -> None:
    """Coloured shapes on top of each other with one thick wooden outline around all of them."""
    whole = Image.new("L", (96 * SS, 96 * SS), 0)
    for _, mask in shapes:
        whole = ImageChops.lighter(whole, mask)
    outline = whole
    for _ in range(4):
        outline = outline.filter(ImageFilter.MaxFilter(2 * SS + 1))
    image = Image.new("RGBA", whole.size, WOOD)
    image.putalpha(outline.filter(ImageFilter.GaussianBlur(SS)).point(lambda a: min(255, max(0, (a - 96) * 4))))
    for colour, mask in shapes:
        layer = Image.new("RGBA", whole.size, colour)
        layer.putalpha(mask)
        image.alpha_composite(layer)
    save(image, name)


def blob(draw_shape) -> Image.Image:
    mask = Image.new("L", (96 * SS, 96 * SS), 0)
    draw_shape(ImageDraw.Draw(mask))
    return mask


def polygon(points: list[Point]) -> Image.Image:
    return blob(lambda d: d.polygon([(x * SS, y * SS) for x, y in points], fill=255))


def ellipse(*box: float) -> Image.Image:
    return blob(lambda d: d.ellipse(scaled(*box), fill=255))


def box(radius: float, *corners: float) -> Image.Image:
    return blob(lambda d: d.rounded_rectangle(scaled(*corners), radius * SS, fill=255))


def heart_points(scale: float, cx: float, cy: float) -> list[Point]:
    points = []
    for i in range(200):
        t = i / 200 * math.tau
        x = 16 * math.sin(t) ** 3
        y = 13 * math.cos(t) - 5 * math.cos(2 * t) - 2 * math.cos(3 * t) - math.cos(4 * t)
        points.append((cx + x * scale, cy - y * scale))
    return points


def star_points(cx: float, cy: float, outer: float, inner: float) -> list[Point]:
    return [
        (cx + math.sin(i * math.pi / 5) * (inner if i % 2 else outer),
         cy - math.cos(i * math.pi / 5) * (inner if i % 2 else outer))
        for i in range(10)
    ]


def icons() -> None:
    icon("Heart", [(RED, polygon(heart_points(2.3, 48, 46))), ("#FF8A7A", ellipse(24, 24, 38, 36))])
    icon("Coin", [(BRASS, ellipse(12, 12, 84, 84)), (BRASS_LIGHT, ellipse(22, 22, 74, 74)),
                  (BRASS, box(4, 43, 32, 53, 64))])
    icon("Star", [(BRASS, polygon(star_points(48, 50, 40, 19)))])
    icon("MoneyBag", [("#C98A4B", ellipse(14, 32, 82, 88)), ("#C98A4B", box(6, 32, 10, 64, 30)),
                      (WOOD, box(3, 30, 28, 66, 36)), (BRASS_LIGHT, ellipse(34, 46, 62, 74))])
    icon("ChefHat", [(CREAM, ellipse(12, 18, 50, 56)), (CREAM, ellipse(46, 18, 84, 56)),
                     (CREAM, ellipse(28, 8, 68, 50)), (CREAM, box(4, 26, 40, 70, 84)),
                     ("#E9CFA4", box(3, 26, 70, 70, 84))])


if __name__ == "__main__":
    panel_and_frame()
    block()
    awning()
    tiles()
    edge_glow()
    icons()
    print(f"sprites written to {OUT}")
