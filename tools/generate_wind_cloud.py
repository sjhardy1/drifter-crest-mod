"""Draws Assets/wind_cloud.png, the mod's stand-in for the game's own updraft texture.

The mod paints its gusts, updrafts and tornadoes with the game's "updraft_tiled" texture, the
one the Far Fields updrafts scroll through. This is only used if that can't be found: soft
clouds of air stretched along y, inside a column down the middle of x that fades out towards
its sides, over a faint haze. It tiles along y, so that it can scroll forever.
Run from anywhere: python tools/generate_wind_cloud.py
"""

from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
SIZE = 256


def periodic_noise(rng, cells_x, cells_y):
    """Smooth value noise that wraps round in both directions."""
    grid = rng.random((cells_y, cells_x))
    ys = np.linspace(0, cells_y, SIZE, endpoint=False)
    xs = np.linspace(0, cells_x, SIZE, endpoint=False)
    y0 = np.floor(ys).astype(int)
    x0 = np.floor(xs).astype(int)
    fy = ys - y0
    fx = xs - x0
    fy = fy * fy * (3 - 2 * fy)
    fx = fx * fx * (3 - 2 * fx)
    y1 = (y0 + 1) % cells_y
    x1 = (x0 + 1) % cells_x
    a = grid[y0][:, x0]
    b = grid[y0][:, x1]
    c = grid[y1][:, x0]
    d = grid[y1][:, x1]
    top = a + (b - a) * fx[None, :]
    bottom = c + (d - c) * fx[None, :]
    return top + (bottom - top) * fy[:, None]


def main():
    rng = np.random.default_rng(11)
    noise = np.zeros((SIZE, SIZE))
    weight = 0.0
    # Cells are taller than they are wide, so the clouds are drawn out along the wind.
    for octave, (cx, cy, w) in enumerate([(5, 3, 1.0), (10, 5, 0.5), (20, 9, 0.25), (40, 18, 0.12)]):
        noise += periodic_noise(rng, cx, cy) * w
        weight += w
    noise /= weight

    clouds = np.clip((noise - 0.3) / 0.38, 0, 1) ** 1.2
    x = np.linspace(0, 1, SIZE)
    column = np.clip(np.minimum((x - 0.16) / 0.14, (0.84 - x) / 0.14), 0, 1)
    column = column * column * (3 - 2 * column)
    alpha = np.clip(0.12 + 0.8 * clouds, 0, 0.93) * column[None, :]

    rgba = np.zeros((SIZE, SIZE, 4), dtype=np.uint8)
    rgba[..., :3] = 255
    rgba[..., 3] = (alpha * 255).astype(np.uint8)
    out = ROOT / "Assets" / "wind_cloud.png"
    Image.fromarray(rgba, "RGBA").save(out)
    print("wrote", out, "mean alpha", round(float(alpha.mean()) * 255, 1))


if __name__ == "__main__":
    main()
