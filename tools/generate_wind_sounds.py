"""Synthesises the mod's own wind sounds into Assets/*.wav, for where none of the game's fit.

- wind_whistle: air rushing past with a soft, low whistle that rises and falls, for the pogo
  updraft and the free silk skill.
- wind_gust: a heavy, low blast of air that opens up and dies away, for the down attack. Mostly
  rumble, with only a little hiss on top, so that it isn't shrill.
- wind_boom: a deep thump with a short crack on top and a rush of air dying away after it, for
  the impact of the charged down attack.

Both are noise through filters that sweep over time, so every run gives the same result.
Run from anywhere: python tools/generate_wind_sounds.py
"""

import math
import wave
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parent.parent
RATE = 44100


def bandpass(signal, centre, q):
    """A resonant band-pass filter whose centre frequency can change every sample."""
    out = np.zeros_like(signal)
    x1 = x2 = y1 = y2 = 0.0
    for i, x in enumerate(signal):
        w = 2 * math.pi * centre[i] / RATE
        alpha = math.sin(w) / (2 * q)
        cos = math.cos(w)
        a0 = 1 + alpha
        y = (alpha * x - alpha * x2 + 2 * cos * y1 - (1 - alpha) * y2) / a0
        x2, x1, y2, y1 = x1, x, y1, y
        out[i] = y
    return out


def lowpass(signal, cutoff):
    """A one-pole low-pass filter whose cutoff can change every sample."""
    out = np.zeros_like(signal)
    y = 0.0
    for i, x in enumerate(signal):
        k = 1 - math.exp(-2 * math.pi * cutoff[i] / RATE)
        y += k * (x - y)
        out[i] = y
    return out


def envelope(n, attack, release_power):
    t = np.linspace(0, 1, n)
    rise = np.clip(t / attack, 0, 1)
    return rise * (1 - t) ** release_power


def curve(n, points):
    """Values over the sound's length, through (time 0..1, value) points."""
    t = np.linspace(0, 1, n)
    xs, ys = zip(*points)
    return np.interp(t, xs, ys)


def whistle():
    n = int(RATE * 0.9)
    rng = np.random.default_rng(3)
    noise = rng.standard_normal(n)
    body = bandpass(noise, curve(n, [(0, 300), (0.3, 520), (1, 360)]), 0.7)
    # A soft whistle, sweeping up then settling, with a slow wobble, and a fainter one a fifth
    # above it. Kept low, so that it isn't shrill.
    wobble = 1 + 0.03 * np.sin(np.linspace(0, 2 * math.pi * 5, n))
    sweep = curve(n, [(0, 560), (0.25, 860), (0.6, 740), (1, 600)]) * wobble
    tone = bandpass(noise, sweep, 18) + 0.2 * bandpass(noise, sweep * 1.5, 22)
    mix = 0.8 * body / np.abs(body).max() + 0.35 * tone / np.abs(tone).max()
    # Takes the edge off whatever is left up high.
    mix = lowpass(lowpass(mix, np.full(n, 1800.0)), np.full(n, 2400.0))
    return mix * envelope(n, 0.12, 1.4)


def gust():
    n = int(RATE * 0.75)
    rng = np.random.default_rng(11)
    noise = rng.standard_normal(n)
    # Opens up fast, then closes as it dies away.
    roar = lowpass(lowpass(noise, curve(n, [(0, 300), (0.08, 1700), (0.4, 800), (1, 200)])),
                   curve(n, [(0, 2000), (1, 1000)]))
    rumble = lowpass(lowpass(noise, curve(n, [(0, 110), (0.1, 220), (1, 80)])), np.full(n, 260))
    sub = lowpass(lowpass(noise, np.full(n, 70)), np.full(n, 90))
    hiss = bandpass(noise, curve(n, [(0, 1200), (0.1, 1600), (1, 1000)]), 2.0)
    mix = (0.8 * roar / np.abs(roar).max() + 1.0 * rumble / np.abs(rumble).max()
           + 0.7 * sub / np.abs(sub).max() + 0.1 * hiss / np.abs(hiss).max())
    return mix * envelope(n, 0.04, 2.0)


def boom():
    n = int(RATE * 1.2)
    t = np.arange(n) / RATE
    rng = np.random.default_rng(23)
    noise = rng.standard_normal(n)
    # The thump: a low tone dropping in pitch, with its octave so small speakers still give it
    # weight, pushed into soft clipping for punch.
    pitch = 42 + 58 * np.exp(-t / 0.07)
    phase = 2 * math.pi * np.cumsum(pitch) / RATE
    thump = (np.sin(phase) + 0.35 * np.sin(2 * phase)) * np.exp(-t / 0.28) * np.clip(t / 0.004, 0, 1)
    thump = np.tanh(2.2 * thump)
    # The crack as it hits: a short burst of muffled noise.
    crack = lowpass(lowpass(noise, np.full(n, 2600.0)), np.full(n, 3200.0)) * np.exp(-t / 0.025)
    # The rush of air after it, closing as it dies away.
    rush = lowpass(lowpass(noise, curve(n, [(0, 1600), (0.15, 900), (1, 150)])), np.full(n, 1800.0))
    rush *= np.clip(t / 0.03, 0, 1) * np.exp(-t / 0.35)
    mix = (1.0 * thump / np.abs(thump).max() + 0.4 * crack / np.abs(crack).max()
           + 0.55 * rush / np.abs(rush).max())
    return np.tanh(1.4 * mix)


def save(name, samples):
    samples = samples / np.abs(samples).max() * 0.95
    data = (samples * 32767).astype("<i2").tobytes()
    path = ROOT / "Assets" / f"{name}.wav"
    with wave.open(str(path), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes(data)
    print("wrote", path)


def main():
    save("wind_whistle", whistle())
    save("wind_gust", gust())
    save("wind_boom", boom())


if __name__ == "__main__":
    main()
