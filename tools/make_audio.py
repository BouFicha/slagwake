"""Synthesize the game's sounds into Assets/_Slagwake/Audio (WAV, 44.1 kHz mono).

    python tools/make_audio.py

Our own sounds, made from noise and oscillators: no third-party audio, nothing to credit. Seeded, so the
output is the same on every machine. Only the .meta files are committed (like ThirdParty).
"""
import os

import numpy as np
from scipy import signal
from scipy.io import wavfile

SR = 44100
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "_Slagwake", "Audio")
rng = np.random.default_rng(1951)


# ---------------------------------------------------------------- building blocks

def t(sec):
    return np.arange(int(sec * SR)) / SR


def noise(sec):
    return rng.standard_normal(int(sec * SR))


def brown(sec):
    x = np.cumsum(noise(sec))
    x = signal.lfilter([1, -1], [1, -0.995], x)  # keep it centered
    return x / (np.max(np.abs(x)) + 1e-9)


def bp(x, lo, hi, order=2):
    return signal.sosfilt(signal.butter(order, [lo, hi], "bandpass", fs=SR, output="sos"), x)


def lp(x, hz, order=2):
    return signal.sosfilt(signal.butter(order, hz, "lowpass", fs=SR, output="sos"), x)


def hp(x, hz, order=2):
    return signal.sosfilt(signal.butter(order, hz, "highpass", fs=SR, output="sos"), x)


def env(n, attack, decay):
    """Attack then exponential decay (seconds), n samples."""
    tt = np.arange(n) / SR
    a = np.clip(tt / max(attack, 1e-5), 0, 1)
    return a * np.exp(-np.maximum(tt - attack, 0) / decay)


def place(buf, x, at):
    i = int(at * SR)
    end = min(len(buf), i + len(x))
    buf[i:end] += x[: end - i]
    return buf


def reverb(x, seconds, decay, tone=3000, mix=0.35, predelay=0.012):
    """Convolve with an exponentially decaying, darkening noise tail."""
    n = int(seconds * SR)
    tt = np.arange(n) / SR
    ir = rng.standard_normal(n) * np.exp(-tt / decay)
    ir = lp(ir, tone) * 0.5 + lp(ir, tone * 0.25) * 0.5
    ir = np.concatenate([np.zeros(int(predelay * SR)), ir])
    wet = signal.fftconvolve(x, ir)[: len(x) + len(ir)]
    wet /= np.max(np.abs(wet)) + 1e-9
    dry = np.concatenate([x, np.zeros(len(wet) - len(x))])
    return dry * (1 - mix) + wet * mix * np.max(np.abs(x))


def click(freqs, decay=0.012, length=0.06, gain=1.0):
    """A small metal part: a noise tick exciting a few damped modes."""
    tt = t(length)
    x = noise(length) * env(len(tt), 0.0002, 0.0015) * 0.6
    for f in freqs:
        x += np.sin(2 * np.pi * f * tt + rng.uniform(0, 6)) * np.exp(-tt / (decay * rng.uniform(0.7, 1.3))) * rng.uniform(0.3, 0.7)
    return hp(x, 600) * gain


def slide(length, lo=1500, hi=6000, gain=0.25):
    """Metal sliding on metal: band noise with a rough grain."""
    x = bp(noise(length), lo, hi)
    grain = np.abs(lp(noise(length), 60)) * 3
    shape = np.sin(np.pi * np.linspace(0, 1, len(x))) ** 0.7
    return x * grain * shape * gain


def soft_clip(x, drive=2.0):
    return np.tanh(x * drive) / np.tanh(drive)


def norm(x, peak=0.9):
    return x / (np.max(np.abs(x)) + 1e-9) * peak


def fade(x, inn=0.002, out=0.02):
    a, b = int(inn * SR), int(out * SR)
    x = x.copy()
    if a:
        x[:a] *= np.linspace(0, 1, a)
    if b:
        x[-b:] *= np.linspace(1, 0, b)
    return x


def save(name, x, peak=0.9):
    os.makedirs(OUT, exist_ok=True)
    x = fade(norm(x, peak))
    wavfile.write(os.path.join(OUT, name + ".wav"), SR, (x * 32767).astype(np.int16))
    return name


def loopable(x, cross=1.5):
    """Crossfade the tail into the head so the clip loops without a seam."""
    c = int(cross * SR)
    head, body, tail = x[:c], x[c:-c] if c else x, x[-c:]
    ramp = np.linspace(0, 1, c)
    return np.concatenate([tail * (1 - ramp) + head * ramp, body])


# ---------------------------------------------------------------- weapons

def gunshot(length, crack_hz, body_hz, body_decay, boom_decay, tail, tail_decay, echoes, drive=2.5):
    tt = t(length)
    n = len(tt)
    crack = hp(noise(length), crack_hz) * env(n, 0.0001, 0.0035) * 1.2
    sweep = body_hz * (1 + 1.8 * np.exp(-tt / 0.012))
    body = np.sin(2 * np.pi * np.cumsum(sweep) / SR) * env(n, 0.0005, body_decay)
    boom = lp(noise(length), 1800) * env(n, 0.001, boom_decay) * 0.9
    mech = click([2400, 3900, 5200], decay=0.01, length=0.05, gain=0.15)
    x = crack + body * 1.1 + boom
    x[: len(mech)] += mech
    x = soft_clip(norm(x), drive)
    for delay, gain in echoes:  # buildings and hills answering
        place(x, lp(x[: int(0.25 * SR)], 1200) * gain, delay)
    return reverb(x, tail, tail_decay, tone=2500, mix=0.4)


def weapons():
    out = [
        save("rifle_shot", gunshot(2.6, 2500, 55, 0.09, 0.16, 2.2, 0.55, [(0.31, 0.22), (0.74, 0.12)])),
        save("carbine_shot", gunshot(2.0, 2800, 70, 0.07, 0.12, 1.8, 0.45, [(0.27, 0.18), (0.66, 0.1)])),
        save("pistol_shot", gunshot(1.2, 3200, 95, 0.05, 0.07, 1.0, 0.25, [(0.22, 0.12)], drive=2.0)),
    ]
    # the bolt and the loads, each cut to its moment on the gun's timeline (Runtime/Weapons/WeaponMoves.cs)
    opn = np.zeros(int(0.55 * SR))  # handle up, bolt drawn back to the stop
    place(opn, click([1800, 3100, 4600], 0.02, 0.08, 1.0), 0.01)
    place(opn, slide(0.18, 1200, 5000, 0.4), 0.15)
    place(opn, click([5200, 7100], 0.04, 0.1, 0.25), 0.3)  # the extractor flicks the case
    place(opn, click([1300, 2700, 3900, 6100], 0.03, 0.1, 1.3), 0.33)
    out.append(save("bolt_open", reverb(opn, 0.4, 0.06, 5000, 0.15), 0.7))
    cls = np.zeros(int(0.5 * SR))  # bolt run home, handle turned down
    place(cls, slide(0.15, 1500, 6000, 0.35), 0.0)
    place(cls, click([1500, 2900, 4100], 0.025, 0.09, 1.2), 0.165)
    place(cls, click([2100, 3400], 0.015, 0.06, 0.8), 0.3)
    out.append(save("bolt_close", reverb(cls, 0.4, 0.06, 5000, 0.15), 0.7))
    clip = np.zeros(int(0.6 * SR))  # clip into the guide, five rounds thumbed down
    place(clip, click([1700, 2900], 0.02, 0.08, 1.0), 0.005)
    place(clip, slide(0.27, 900, 4000, 0.5), 0.08)
    for i in range(5):
        place(clip, click([2600 + 150 * i, 4300], 0.012, 0.05, 0.5), 0.1 + i * 0.055)
    out.append(save("clip_load", reverb(clip, 0.4, 0.06, 5000, 0.15), 0.7))
    mag_out = np.zeros(int(0.4 * SR))  # catch pressed, magazine slides out
    place(mag_out, click([2400, 3800], 0.012, 0.05, 0.8), 0.0)
    place(mag_out, slide(0.12, 900, 3500, 0.5), 0.02)
    out.append(save("mag_out", reverb(mag_out, 0.3, 0.05, 5000, 0.12), 0.6))
    mag_in = np.zeros(int(0.35 * SR))  # magazine shoved home
    place(mag_in, slide(0.05, 900, 3500, 0.4), 0.0)
    place(mag_in, click([900, 1700, 2600, 3900], 0.02, 0.1, 1.4), 0.03)
    out.append(save("mag_in", reverb(mag_in, 0.3, 0.05, 5000, 0.12), 0.75))
    rel = np.zeros(int(0.35 * SR))  # slide let go: it slams forward
    place(rel, slide(0.03, 1500, 6000, 0.4), 0.0)
    place(rel, click([1300, 2400, 3700, 5200], 0.025, 0.12, 1.5), 0.025)
    out.append(save("slide_release", reverb(rel, 0.3, 0.05, 5000, 0.12), 0.8))
    for i, modes in enumerate(([3900, 6100, 8800], [4400, 6900, 9300], [3500, 5600, 8100], [4800, 7300, 9900])):
        out.append(save(f"shell_{i + 1}", click(modes, 0.06 + 0.02 * i, 0.3, 1.0), 0.5))  # brass on stone
    out.append(save("dry_fire", click([2200, 3600, 5100], 0.015, 0.12, 1.0), 0.5))
    out.append(save("use_click", click([900, 1900, 3100], 0.03, 0.15, 1.0), 0.5))
    return out


# ---------------------------------------------------------------- body and world

def footstep(heavy=1.0):
    length = 0.32
    n = int(length * SR)
    x = np.zeros(n)
    tt = t(length)
    x += lp(noise(length), 180) * env(n, 0.004, 0.03) * 1.5 * heavy  # heel
    grains = int(rng.integers(30, 55))
    for _ in range(grains):  # gravel and frozen crust
        at = abs(rng.normal(0.025, 0.035))
        g = bp(noise(0.012), rng.uniform(1500, 3500), 7500) * env(int(0.012 * SR), 0.0003, 0.002)
        place(x, g * rng.uniform(0.1, 0.5), min(at, length - 0.02))
    x += bp(noise(length), 300, 2000) * env(n, 0.003, 0.05) * 0.4
    return reverb(x, 0.3, 0.05, 4000, 0.12)


def body_and_world():
    out = [save(f"step_{i + 1}", footstep(), 0.8) for i in range(6)]
    land = footstep(2.5)
    land[: int(0.2 * SR)] += lp(noise(0.2), 120) * env(int(0.2 * SR), 0.003, 0.06) * 2
    out.append(save("land", land, 0.9))
    hurt = lp(noise(0.5), 300) * env(int(0.5 * SR), 0.002, 0.07) * 2 + hp(noise(0.5), 3000) * env(int(0.5 * SR), 0.0005, 0.01)
    out.append(save("hurt", reverb(hurt, 0.3, 0.06, 2000, 0.2), 0.8))
    # radio squelch: click, band noise, click
    sq = bp(noise(0.16), 400, 3200) * 0.35
    sq[:200] += click([1200], 0.003, 0.005, 2)[:200]
    out.append(save("radio_click", sq, 0.5))
    # explosion: sub thump, crack, long rumble with debris
    length = 5.5
    n = int(length * SR)
    tt = t(length)
    boom = np.sin(2 * np.pi * np.cumsum(38 * (1 + 2 * np.exp(-tt / 0.05))) / SR) * env(n, 0.002, 0.35)
    x = boom * 1.4 + lp(noise(length), 900) * env(n, 0.002, 0.6) + hp(noise(length), 2000) * env(n, 0.0002, 0.01) * 0.8
    x += lp(brown(length), 120) * env(n, 0.05, 1.6) * 0.8
    for _ in range(25):
        place(x, click([rng.uniform(1500, 4000)], 0.01, 0.04, rng.uniform(0.05, 0.2)), rng.uniform(0.4, 2.5))
    out.append(save("explosion", reverb(soft_clip(norm(x), 2.2), 2.5, 0.8, 1500, 0.45), 0.95))
    return out


# ---------------------------------------------------------------- loops and music

def ambience():
    out = []
    length = 24.0
    tt = t(length)
    gust = 0.55 + 0.45 * np.sin(2 * np.pi * tt / 8.0) * np.sin(2 * np.pi * tt / 3.1 + 1.3)
    wind = lp(brown(length), 700) * 0.7 + bp(noise(length), 300, 1400) * 0.05 * gust
    wind *= 0.5 + 0.5 * gust
    whistle = bp(noise(length), 900, 1100, 3) * np.clip(gust - 0.6, 0, 1) * 0.8
    out.append(save("wind_loop", loopable(wind + whistle), 0.6))
    # foundry: mains hum, rumble, distant hammering
    hum = sum(np.sin(2 * np.pi * f * tt) * a for f, a in [(50, 0.4), (100, 0.25), (150, 0.12), (250, 0.05)])
    rumble = lp(brown(length), 90)
    fx = hum * 0.25 + rumble * 0.9
    beat = 0.0
    while beat < length - 1:
        hit = click([rng.uniform(400, 900), rng.uniform(1300, 2200)], 0.08, 0.6, rng.uniform(0.2, 0.5))
        place(fx, lp(hit, 2500), beat)
        beat += rng.choice([0.9, 1.8, 2.7, 4.2])
    out.append(save("factory_loop", loopable(reverb(fx, 2.5, 0.8, 1200, 0.5)[: len(tt)]), 0.6))
    return out


def pad(freqs, length, attack=2.5, release=3.0):
    tt = t(length)
    x = np.zeros(len(tt))
    for f in freqs:
        for detune in (-0.12, 0.0, 0.11):
            ph = rng.uniform(0, 1)
            saw = 2 * ((tt * f * (1 + detune / 100 * 3) + ph) % 1) - 1
            x += saw
    x = lp(x, 900, 4)
    a = np.clip(tt / attack, 0, 1)
    r = np.clip((length - tt) / release, 0, 1)
    return x * a * r


def snare(gain=1.0, length=0.25):
    n = int(length * SR)
    tt = t(length)
    tone = np.sin(2 * np.pi * 190 * tt) * env(n, 0.001, 0.03)
    wires = bp(noise(length), 1500, 6000) * env(n, 0.001, 0.07)
    return lp(tone * 0.6 + wires, 4000) * gain


def menu_music():
    """A slow march in D minor under wind: strings-like pads and a distant muffled snare."""
    bar = 4 * 60 / 52  # 52 bpm, 4/4
    chords = [
        [73.42, 146.83, 174.61, 220.0],    # Dm
        [58.27, 116.54, 174.61, 233.08],   # Bb
        [87.31, 130.81, 174.61, 220.0],    # F
        [65.41, 130.81, 164.81, 196.0],    # C
        [73.42, 146.83, 174.61, 220.0],    # Dm
        [55.0, 110.0, 164.81, 220.0],      # A (minor-ish open fifth)
        [58.27, 116.54, 146.83, 174.61],   # Bb
        [55.0, 110.0, 138.59, 164.81],     # A
    ]
    length = bar * len(chords)
    x = np.zeros(int(length * SR) + SR * 4)
    for i, ch in enumerate(chords):
        place(x, pad(ch, bar + 3.0, 2.0, 3.0) * 0.12, i * bar)
    beat = bar / 4
    drums = np.zeros_like(x)
    for b in range(len(chords) * 4):
        at = b * beat
        if b % 4 == 0:
            place(drums, snare(0.9), at)
        if b % 4 == 2:
            for k in range(4):  # a short roll
                place(drums, snare(0.35 + 0.1 * k, 0.12), at + k * beat / 8)
    x += lp(drums, 1800) * 0.25
    x += lp(brown(len(x) / SR + 0.001), 400)[: len(x)] * 0.08
    x = reverb(x, 3.5, 1.2, 2000, 0.45)
    loop = loopable(x[: int((length + 2.0) * SR)], 2.0)
    return [save("menu_music", loop, 0.7)]


def main():
    names = weapons() + body_and_world() + ambience() + menu_music()
    print(f"ok: {len(names)} sounds in {os.path.relpath(OUT, ROOT)}")


if __name__ == "__main__":
    main()
