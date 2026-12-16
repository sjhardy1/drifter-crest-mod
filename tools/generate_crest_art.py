"""Draws the Drifter Crest's art into Assets/ and thunderstore/ (needs Pillow).

- crest_line.png, crest_fill.png, crest_glow.png: the crest in the inventory, in the style of
  the vanilla crests: white outlines, grey inner lines, a ring for the middle slot. Swept wings
  either side of the ring, crescents of wind above it and two trailing wisps crossing below it.
- hud_frame.png: the silver round the silk orb, wind curling round the disc and streaming off to
  the right. Six frames below each other, the appear animation ending in the idle frame.
- hud_profile.png: the same, small, for the corner of save files.
- thunderstore/icon.png.

Run from anywhere: python tools/generate_crest_art.py
"""

import math
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parent.parent

SS = 4


def lerp(a, b, t):
    return a + (b - a) * t


def quad(p0, p1, p2, t):
    u = 1 - t
    return (u * u * p0[0] + 2 * u * t * p1[0] + t * t * p2[0], u * u * p0[1] + 2 * u * t * p1[1] + t * t * p2[1])


def cubic(p0, p1, p2, p3, t):
    u = 1 - t
    return tuple(u ** 3 * a + 3 * u * u * t * b + 3 * u * t * t * c + t ** 3 * d for a, b, c, d in zip(p0, p1, p2, p3))


def curve(f, n=80):
    return [f(i / n) for i in range(n + 1)]


def ribbon(line, width, start=0.0, end=0.0, power=0.8):
    """A shape along a centre line, `width` wide in the middle, tapering to points at both ends.
    start/end: how blunt each end is (0 = sharp point, 1 = full width)."""
    n = len(line) - 1
    left, right = [], []
    for i, (x, y) in enumerate(line):
        t = i / n
        a, b = line[max(i - 1, 0)], line[min(i + 1, n)]
        dx, dy = b[0] - a[0], b[1] - a[1]
        d = math.hypot(dx, dy) or 1
        nx, ny = -dy / d, dx / d
        s = math.sin(math.pi * t) ** power
        if t < 0.5:
            s = max(s, start)
        else:
            s = max(s, end)
        w = width(t) if callable(width) else width * s
        left.append((x + nx * w / 2, y + ny * w / 2))
        right.append((x - nx * w / 2, y - ny * w / 2))
    return left + right[::-1]


def blade(line, width, belly=0.35):
    """Pointed at the end, rounded at the start, widest at `belly` along."""
    def w(t):
        if t < belly:
            return width * (0.55 + 0.45 * math.sin(math.pi / 2 * t / belly))
        return width * math.cos(math.pi / 2 * (t - belly) / (1 - belly)) ** 0.9
    return ribbon(line, w)


def spiral(cx, cy, r0, r1, a0, a1, n=120, squash=1.0):
    """Points along a spiral around (cx, cy), from angle a0 to a1 (degrees), radius r0 to r1."""
    pts = []
    for i in range(n + 1):
        t = i / n
        a = math.radians(lerp(a0, a1, t))
        r = lerp(r0, r1, t)
        pts.append((cx + r * math.cos(a), cy + r * math.sin(a) * squash))
    return pts


def mirror_x(pts):
    return [(-x, y) for x, y in pts]


class Canvas:
    def __init__(self, w, h, ppu, origin=None):
        self.ppu = ppu * SS
        self.size = (round(w * ppu) * SS, round(h * ppu) * SS)
        # Origin in pixels (supersampled), default the middle.
        self.origin = (origin[0] * SS, origin[1] * SS) if origin else (self.size[0] / 2, self.size[1] / 2)

    def px(self, pts):
        ox, oy = self.origin
        return [(ox + x * self.ppu, oy - y * self.ppu) for x, y in pts]

    def blank(self):
        return Image.new("L", self.size, 0)

    def fill(self, pts, into=None, value=255):
        m = into if into is not None else self.blank()
        ImageDraw.Draw(m).polygon(self.px(pts), fill=value)
        return m

    def ellipse(self, cx, cy, rx, ry=None, into=None, value=255):
        ry = ry or rx
        m = into if into is not None else self.blank()
        (x, y), = self.px([(cx, cy)])
        ImageDraw.Draw(m).ellipse((x - rx * self.ppu, y - ry * self.ppu, x + rx * self.ppu, y + ry * self.ppu), fill=value)
        return m

    def stroke(self, pts, width, into=None, value=255):
        m = into if into is not None else self.blank()
        p = self.px(pts)
        r = width * self.ppu / 2
        d = ImageDraw.Draw(m)
        d.line(p, fill=value, width=max(1, round(r * 2)), joint="curve")
        for x, y in (p[0], p[-1]):
            d.ellipse((x - r, y - r, x + r, y + r), fill=value)
        return m

    def down(self, im, size=None):
        return im.resize(size or (self.size[0] // SS, self.size[1] // SS), Image.LANCZOS)


def union(*masks):
    out = masks[0]
    for m in masks[1:]:
        out = ImageChops.lighter(out, m)
    return out


def minus(a, b):
    return ImageChops.subtract(a, b)


def times(a, b):
    return ImageChops.multiply(a, b)


def grow(mask, px):
    """Dilates by about px pixels (odd filter sizes, repeated to stay fast)."""
    out = mask
    while px > 0:
        k = min(px, 6)
        out = out.filter(ImageFilter.MaxFilter(2 * k + 1))
        px -= k
    return out


def shrink(mask, px):
    out = mask
    while px > 0:
        k = min(px, 6)
        out = out.filter(ImageFilter.MinFilter(2 * k + 1))
        px -= k
    return out


def edge(mask, px):
    """A line px*2 wide along the mask's outline."""
    return minus(grow(mask, px), shrink(mask, px))


def scale(mask, k):
    return mask.point(lambda v: min(255, round(v * k)))


def coloured(mask, rgb):
    im = Image.new("RGBA", mask.size, rgb + (0,))
    im.putalpha(mask)
    return im


def on_bg(im, bg=(30, 32, 40)):
    out = Image.new("RGBA", im.size, bg + (255,))
    out.alpha_composite(im)
    return out


# ================================================================ the crest

CREST_W, CREST_H = 6, 7  # units, at 100 px per unit
RING = (0.0, 0.2, 0.78)  # the middle slot's ring: x, y, radius


def wings(simple=False):
    """The crest's shapes and the grey lines down their middles. The simple one, before it's
    evolved, has fewer feathers and no crescents."""
    shapes, veins = [], []
    for side in (1, -1):
        def mirrored(line):
            return line if side > 0 else mirror_x(line)

        # Feathers swept back and curving up at the tips, like a wing raised to glide, from the
        # top one down: base, control point, tip, width.
        feathers = [
            ((0.50, 0.70), (2.3, 0.9), (2.55, 3.05), 0.60),
            ((0.70, 0.30), (2.6, 0.2), (2.95, 2.0), 0.56),
            ((0.75, -0.15), (2.6, -0.55), (2.95, 0.85), 0.52),
            ((0.65, -0.55), (2.3, -1.15), (2.6, -0.25), 0.46),
            ((0.45, -0.85), (1.6, -1.75), (1.95, -1.05), 0.40),
        ]
        if simple:
            feathers = feathers[::2]
        for base, ctrl, tip, w in feathers:
            line = mirrored(curve(lambda t: quad(base, ctrl, tip, t)))
            shapes.append(blade(line, w, belly=0.3))
            veins.append(line[8:-14])
        # Crescents of wind rising above the ring, with room for a slot between them.
        if not simple:
            wisp = mirrored(curve(lambda t: cubic((0.3, 1.0), (1.05, 1.6), (1.05, 2.5), (0.5, 3.05), t)))
            shapes.append(ribbon(wisp, 0.24))
        # Trailing wisps that cross just below the ring and spread wide, with room for a slot
        # between them below the crossing.
        tail = mirrored(curve(lambda t: cubic((0.55, -0.6), (0.25, -1.0), (-0.7, -1.7), (-1.0, -3.15), t)))
        shapes.append(ribbon(tail, 0.32, power=0.7))
        veins.append(tail[12:-16])
    return shapes, veins


def crest(simple=False):
    shapes, veins = wings(simple)
    suffix = "_simple" if simple else ""
    c = Canvas(CREST_W, CREST_H, 100)
    k = c.ppu / 100  # supersampled pixels per pixel
    cx, cy, r = RING
    masks = [c.fill(s) for s in shapes]
    body = minus(union(*masks, c.ellipse(cx, cy, r + 0.09)), c.ellipse(cx, cy, r))

    # White round the outside, grey where the shapes overlap and down their middles.
    outline = edge(body, round(1.6 * k))
    grey = c.blank()
    for m in masks:
        grey = union(grey, edge(m, round(0.9 * k)))
    grey = times(grey, shrink(body, round(2 * k)))
    vein = c.blank()
    for v in veins:
        c.stroke(v, 0.022, into=vein)
    grey = union(grey, times(vein, shrink(body, round(3 * k))))

    line = coloured(scale(c.down(grey), 0.55), (255, 255, 255))
    line.alpha_composite(coloured(c.down(outline), (255, 255, 255)))
    assets = ROOT / "Assets"
    line.save(assets / f"crest_line{suffix}.png")

    # The silhouette, for crests not yet found, and the glow, the silhouette blurred with the
    # silhouette itself on top. Both the same size as the Forgemaster Crest's.
    coloured(c.down(body, (252, 294)), (255, 255, 255)).save(assets / f"crest_fill{suffix}.png")
    sil = c.down(body, (243, 275))
    glow = sil.filter(ImageFilter.GaussianBlur(8)).point(lambda v: min(255, v * 2))
    coloured(Image.composite(sil, glow, sil), (255, 255, 255)).save(assets / f"crest_glow{suffix}.png")
    if simple:
        return

    # Thunderstore wants a 256 x 256 icon.
    icon = Image.new("RGBA", (256, 256), (28, 30, 42, 255))
    icon.alpha_composite(coloured(c.down(body, (210, 245)), (255, 255, 255)), (23, 6))
    (ROOT / "thunderstore").mkdir(exist_ok=True)
    icon.save(ROOT / "thunderstore" / "icon.png")


# ================================================================ the HUD frame

FRAME_W, FRAME_H, HUD_PPU = 624, 269, 96
DISC = (192, 134.5)  # the middle of the disc in each frame, in pixels from its top left
R = 0.74  # the disc's radius

INK = (14, 10, 14)
SILVER_LIGHT = (236, 232, 238)
SILVER_MID = (184, 178, 190)
SILVER_DARK = (112, 104, 120)


def shift(mask, dx, dy):
    return ImageChops.offset(mask, dx, dy)


def silver(mask, outline):
    """A silver part: black outline, light along the top and dark along the bottom."""
    out = Image.new("RGBA", mask.size, (0, 0, 0, 0))
    out.alpha_composite(coloured(grow(mask, max(1, round(outline * SS))), INK))
    out.alpha_composite(coloured(mask, SILVER_MID))
    d = max(1, round(outline * 1.1 * SS))
    dark = minus(mask, shift(mask, 0, d)).filter(ImageFilter.GaussianBlur(outline * 0.5 * SS))
    out.alpha_composite(coloured(times(dark, mask), SILVER_DARK))
    light = minus(mask, shift(mask, 0, -d)).filter(ImageFilter.GaussianBlur(outline * 0.4 * SS))
    out.alpha_composite(coloured(times(light, mask), SILVER_LIGHT))
    return out


def disc(c):
    """The vanilla disc: maroon, lighter at the top, with a screw in the middle."""
    blur = c.ppu / 96
    out = Image.new("RGBA", c.size, (0, 0, 0, 0))
    out.alpha_composite(coloured(c.ellipse(0, 0, R + 0.045), INK))
    out.alpha_composite(coloured(c.ellipse(0, 0, R), (58, 30, 40)))
    top = c.ellipse(-0.06, 0.1, R * 0.92).filter(ImageFilter.GaussianBlur(8 * blur))
    out.alpha_composite(coloured(scale(top, 0.45), (92, 50, 64)))
    ring = minus(c.ellipse(0, 0, R * 0.78), c.ellipse(0, 0, R * 0.74))
    out.alpha_composite(coloured(scale(ring, 0.35), (120, 70, 86)))
    hole = c.ellipse(0, 0, R * 0.36).filter(ImageFilter.GaussianBlur(4 * blur))
    out.alpha_composite(coloured(scale(hole, 0.6), (20, 8, 12)))
    out.alpha_composite(coloured(c.ellipse(0, 0, 0.27), INK))
    out.alpha_composite(coloured(c.ellipse(0, 0, 0.235), SILVER_MID))
    shine = c.ellipse(-0.03, 0.04, 0.19).filter(ImageFilter.GaussianBlur(2 * blur))
    out.alpha_composite(coloured(scale(shine, 0.8), SILVER_LIGHT))
    a = math.radians(35)
    slot = [(-0.2 * math.cos(a), -0.2 * math.sin(a)), (0.2 * math.cos(a), 0.2 * math.sin(a))]
    out.alpha_composite(coloured(c.stroke(slot, 0.07), INK))
    return out


def gust(c, simple=False, reach=1.0):
    """Silver wind curling round the disc and streaming off to the right: the top stream ends in
    a curl, the middle one in a long point and the bottom one in a hook. The simple one, before
    the crest is evolved, has only the middle stream and the top one, without its curl. With a
    reach below 1, the streams end sooner past the disc; the curls keep their shape."""
    outline = 3.2 * c.ppu / SS / 96
    out = Image.new("RGBA", c.size, (0, 0, 0, 0))

    def X(x):
        return x if x <= 1 else 1 + (x - 1) * reach

    def P(x, y):
        return (X(x), y)

    def taper(width, grow_to, fall):
        return lambda t: width * math.sin(math.pi * min(t * grow_to, 0.5)) ** 0.8 * (1 - fall * t)

    # Little wisps on the left, at the back.
    for y0, a in ([] if simple else [(0.35, 1), (-0.25, -1)]):
        w = curve(lambda t: cubic((-0.7, y0), (-1.1, y0 + 0.25 * a), (-1.3, y0 - 0.1 * a), (-1.55, y0 + 0.15 * a), t))
        out.alpha_composite(silver(c.fill(ribbon(w, 0.15)), outline))

    # The bottom stream: under the disc, then out to the right into a hook.
    lower = spiral(-0.05, -0.05, 0.95, 0.95, 140, 285, 40)
    a = math.radians(285)
    p0 = lower[-1]
    lower += curve(lambda t: cubic(p0, (p0[0] - math.sin(a) * 0.7 * reach, p0[1] + math.cos(a) * 0.7),
                                   P(2.0, -0.45), P(2.7, -0.75), t), 40)[1:]
    lower += spiral(X(2.72), -1.05, 0.3, 0.08, 90, -200, 40)[1:]
    if not simple:
        out.alpha_composite(silver(c.fill(ribbon(lower, taper(0.22, 3, 0.55))), outline))

    # The middle stream, ending in a long point, with a shine along it.
    mid = curve(lambda t: cubic((0.3, 0.1), P(1.6, 0.45), P(2.8, -0.25), P(4.25, 0.05), t))
    width = lambda t: 0.30 * math.sin(math.pi * min(t * 4, 0.5)) ** 0.6 * (1 - t) ** 0.7
    out.alpha_composite(silver(c.fill(ribbon(mid, width)), outline))
    if not simple:
        out.alpha_composite(coloured(scale(c.stroke(mid[8:-20], 0.025), 0.75), SILVER_LIGHT))

    # The top stream: over the disc from its left side, then out to the right into a curl.
    upper = spiral(-0.1, 0.05, 0.95, 0.95, 205, 75, 40)
    a = math.radians(75)
    p0 = upper[-1]
    upper += curve(lambda t: cubic(p0, P(p0[0] + math.sin(a) * 0.8, p0[1] - math.cos(a) * 0.8),
                                   P(2.6, 0.3), P(3.5, 0.62), t), 40)[1:]
    if not simple:
        upper += spiral(X(3.55), 0.99, 0.37, 0.1, -95, 200, 40)[1:]
    out.alpha_composite(silver(c.fill(ribbon(upper, taper(0.26, 3, 0.6))), outline))
    return out


def hud_frame(disc_size, wind_size, simple=False):
    """One frame: the disc and the wind round it, each scaled (0 for none)."""
    def canvas(size):
        # The same pixels, with bigger or smaller units.
        ppu = HUD_PPU * size
        return Canvas(FRAME_W / ppu, FRAME_H / ppu, ppu, origin=DISC)

    frame = Image.new("RGBA", (FRAME_W * SS, FRAME_H * SS), (0, 0, 0, 0))
    if wind_size:
        frame.alpha_composite(gust(canvas(wind_size), simple))
    frame.alpha_composite(disc(canvas(disc_size)))
    return frame.resize((FRAME_W, FRAME_H), Image.LANCZOS)


# The save files' icon: pixels per unit, where the disc's middle is, and how far the streams reach.
PROFILE_PPU, PROFILE_DISC, PROFILE_REACH = 46, (92, 86.5), 0.33


def hud(simple=False):
    # The disc appears, then the wind grows out of it, a little too far, and settles.
    steps = [(0.12, 0), (0.5, 0), (1, 0.55), (1, 0.8), (1, 1.03), (1, 1)]
    strip = Image.new("RGBA", (FRAME_W, FRAME_H * len(steps)), (0, 0, 0, 0))
    for i, (d, w) in enumerate(steps):
        strip.alpha_composite(hud_frame(d, w, simple), (0, i * FRAME_H))
    suffix = "_simple" if simple else ""
    strip.save(ROOT / "Assets" / f"hud_frame{suffix}.png")

    # The save files' icon: the whole frame, small, with the streams cut short to fit in about
    # the same space as the game's own icons.
    ppu, size, origin = PROFILE_PPU, (226, 173), PROFILE_DISC
    c = Canvas(size[0] / ppu, size[1] / ppu, ppu, origin=origin)
    icon = gust(c, simple, reach=PROFILE_REACH)
    icon.alpha_composite(disc(c))
    c.down(icon).save(ROOT / "Assets" / f"hud_profile{suffix}.png")


if __name__ == "__main__":
    for simple in (False, True):
        crest(simple)
        hud(simple)
