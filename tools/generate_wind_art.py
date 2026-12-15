"""Draws Assets/wind_streak.png, the particle that every gust of wind in the mod is made of.

A soft white streak, long along x: a bright head on the right that thins into a long tail on
the left, so it reads as air rushing to the right. WindFx rotates each particle to face the way
it moves. Run from anywhere: python tools/generate_wind_art.py
"""

import math
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
W, H = 128, 24


def main():
    img = Image.new("RGBA", (W, H), (255, 255, 255, 0))
    px = img.load()
    for x in range(W):
        t = x / (W - 1)  # 0 at the tail, 1 at the head
        # Thickness and brightness grow towards the head, then round off at its very end.
        along = math.sin(min(t / 0.85, 1.0) * math.pi / 2) ** 1.5
        if t > 0.85:
            along *= max(0.0, math.cos((t - 0.85) / 0.15 * math.pi / 2)) ** 0.6
        half = 1.5 + 6.5 * along
        for y in range(H):
            d = abs(y - (H - 1) / 2) / half
            a = max(0.0, 1.0 - d * d) * along
            px[x, y] = (255, 255, 255, int(255 * a))
    out = ROOT / "Assets" / "wind_streak.png"
    img.save(out)
    print("wrote", out)


if __name__ == "__main__":
    main()
