"""Draws placeholder crest sprites until the real Drifter Crest art is made.

Writes Assets/crest_line.png, crest_fill.png, crest_glow.png and thunderstore/icon.png, in the
same sizes and style as the Forgemaster Crest's: white line art, a smaller white silhouette and a
blurred glow. Run from anywhere: python tools/generate_placeholder_art.py
"""

import math
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parent.parent
SS = 4  # supersampling

# The design in a 600 x 700 box, the size of crest_line.png.
W, H = 600, 700
CX = W / 2


def kite():
    """The crest's body: a tall diamond, pointed at both ends."""
    return [(CX, 60), (CX + 150, 330), (CX, 640), (CX - 150, 330)]


def wing(side):
    """A crescent sweeping outwards and up, like something carried by the wind."""
    # Outer edge from low on the side up to a point, then the inner edge back down; the two
    # meet at the tip, so it tapers like a crescent.
    def edge(r0, r1, t):
        a = math.radians(-35 + 105 * t)
        r = r0 + (r1 - r0) * t
        return (CX + side * r * math.cos(a), 380 - r * math.sin(a) * 1.1)

    outer = [edge(250, 200, i / 40) for i in range(41)]
    inner = [edge(175, 200, i / 40) for i in range(40, -1, -1)]
    return outer + inner


RING = (CX, 340, 85)  # centre x, centre y, radius


def scaled(points, s):
    return [(x * s, y * s) for x, y in points]


def draw_design(draw, s, outline_width=None):
    """Draws filled shapes, or outlines when outline_width is given."""
    shapes = [kite(), wing(1), wing(-1)]
    cx, cy, r = RING
    for shape in shapes:
        if outline_width:
            draw.line(scaled(shape + shape[:1], s), fill=255, width=outline_width, joint="curve")
        else:
            draw.polygon(scaled(shape, s), fill=255)
    box = [(cx - r) * s, (cy - r) * s, (cx + r) * s, (cy + r) * s]
    if outline_width:
        draw.ellipse(box, outline=255, width=outline_width)
    else:
        # The ring is a hole in the silhouette, with a thin rim left in it.
        draw.ellipse(box, fill=0)
        inner = 0.82
        draw.ellipse([(cx - r * inner) * s, (cy - r * inner) * s, (cx + r * inner) * s, (cy + r * inner) * s], fill=255)


def white(alpha):
    img = Image.new("RGBA", alpha.size, (255, 255, 255, 0))
    img.putalpha(alpha)
    return img


def render(size, outline_width=None):
    """The design at size (w, h), drawn supersampled and scaled down."""
    mask = Image.new("L", (W * SS, H * SS), 0)
    draw_design(ImageDraw.Draw(mask), SS, outline_width * SS if outline_width else None)
    return mask.resize(size, Image.LANCZOS)


def main():
    assets = ROOT / "Assets"
    assets.mkdir(exist_ok=True)

    white(render((600, 700), outline_width=4)).save(assets / "crest_line.png")
    white(render((252, 294))).save(assets / "crest_fill.png")

    # The glow is the silhouette blurred, with the silhouette itself on top.
    sil = render((243, 275))
    glow = sil.filter(ImageFilter.GaussianBlur(8)).point(lambda v: min(255, v * 2))
    white(Image.composite(sil, glow, sil)).save(assets / "crest_glow.png")

    # Thunderstore wants a 256 x 256 icon.
    icon = Image.new("RGBA", (256, 256), (28, 30, 42, 255))
    art = white(render((210, 245)))
    icon.alpha_composite(art, ((256 - 210) // 2, (256 - 245) // 2))
    (ROOT / "thunderstore").mkdir(exist_ok=True)
    icon.save(ROOT / "thunderstore" / "icon.png")


if __name__ == "__main__":
    main()
