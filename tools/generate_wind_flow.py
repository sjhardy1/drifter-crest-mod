"""Draws Assets/wind_flow.png, the texture that the mod's shapes of moving air are painted with.

Streaks of air running along x, over a faint haze, tiling seamlessly in both directions so it
can scroll forever. Each streak has a bright head on the right that fades into a long tail.
The tornado wraps it around its funnel; gusts and updrafts turn it to run along their length.
Run from anywhere: python tools/generate_wind_flow.py
"""

import math
import random
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
W, H = 256, 128
STREAKS = 70
HAZE = 0.10


def main():
    random.seed(7)
    alpha = [[HAZE] * W for _ in range(H)]
    for _ in range(STREAKS):
        cy = random.uniform(0, H)
        head = random.uniform(0, W)
        length = random.uniform(50, 190)
        half = random.uniform(1.2, 3.6)
        bright = random.uniform(0.35, 1.0)
        for i in range(int(length)):
            t = i / length  # 0 at the head, 1 at the end of the tail
            along = (1 - t) ** 1.6 * min(1.0, i / 10) ** 0.7
            thick = half * (1 - 0.6 * t)
            x = int(head - i) % W
            for dy in range(-int(thick) - 2, int(thick) + 3):
                y = int(cy + dy) % H
                d = abs((cy + dy) - cy) / max(thick, 0.5)
                a = max(0.0, 1 - d * d) * along * bright
                alpha[y][x] = min(1.0, alpha[y][x] + a * (1 - alpha[y][x]))
    img = Image.new("RGBA", (W, H))
    px = img.load()
    for y in range(H):
        for x in range(W):
            px[x, y] = (255, 255, 255, int(255 * alpha[y][x]))
    out = ROOT / "Assets" / "wind_flow.png"
    img.save(out)
    print("wrote", out)


if __name__ == "__main__":
    main()
