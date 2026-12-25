"""Synthesises every sound and both music tracks from scratch.
Run: uv run --with numpy Tools/make_audio.py [effects] [places] [title] [battle]   (all of them without a name)"""
import pathlib, sys, wave
from concurrent.futures import ProcessPoolExecutor
import numpy as np

SR = 44100
OUT = pathlib.Path(__file__).resolve().parent.parent / "Assets/_Game/Resources/Audio"
rng = np.random.default_rng(5)

# ---- Building blocks ---------------------------------------------------------------

def t(d): return np.arange(int(SR * d)) / SR
def env(d, attack=0.004, decay=6.0): x = t(d); return np.minimum(1, x / attack) * np.exp(-decay * x) * np.minimum(1, (d - x) / 0.01)
def sweep(f0, f1, d, curve=1.0):
    x = np.linspace(0, 1, int(SR * d)) ** curve
    return np.sin(2 * np.pi * np.cumsum(f0 * (f1 / f0) ** x) / SR)
def noise(d): return rng.uniform(-1, 1, int(SR * d))
def band(x, lo, hi):
    f = np.fft.rfftfreq(len(x), 1 / SR)
    shape = 1 / (1 + (lo / np.maximum(f, 1)) ** 4) / (1 + (f / hi) ** 4)
    return np.fft.irfft(np.fft.rfft(x) * shape, len(x))
def bell(f, d, decay=3.0, bright=1.0):
    x = t(d); parts = [(0.5, .5, .6), (1, 1, 1), (1.19, .5, 1.3), (1.56, .35, 1.6), (2.0, .5, 1.8), (2.74, .3 * bright, 2.6), (3.76, .2 * bright, 3.5), (5.4, .12 * bright, 5)]
    return sum(a * np.sin(2 * np.pi * f * r * x) * np.exp(-decay * k * x) for r, a, k in parts) * np.minimum(1, x / 0.002) / 2.4
def pluck(f, d, tone=0.5):
    n = int(SR / f); line = band(rng.uniform(-1, 1, max(n, 8) * 4), 40, 1500 + 9000 * tone)[:n]
    out = np.zeros(int(SR * d)); keep = 0.996 - 0.004 * (f / 880)
    blocks = len(out) // n + 1
    for i in range(blocks):
        s = out[i * n:(i + 1) * n]; s[:] = line[:len(s)]
        line = keep * (0.5 * line + 0.5 * np.roll(line, 1))
    return out * np.minimum(1, t(d) / 0.002) * np.minimum(1, (d - t(d)) / 0.05)
def thump(f=70, d=0.35, snap=0.4): return sweep(f * 2.6, f, d, 0.35) * env(d, .002, 9) + snap * band(noise(d), 200, 2500) * env(d, .001, 40)
def whoosh(d, lo, hi, peak=0.35):
    x = np.linspace(0, 1, int(SR * d)); a = np.where(x < peak, x / peak, (1 - x) / (1 - peak)) ** 1.6
    low, high = band(noise(d), lo, lo * 2.5), band(noise(d), hi * .5, hi)
    return (low * (1 - x) + high * x) * a * 1.6
def metal(d, f=1900, decay=14): x = t(d); return sum(np.sin(2 * np.pi * f * r * x + i) for i, r in enumerate((1, 1.47, 2.09, 2.56, 3.2))) / 5 * env(d, .001, decay)
def mix(*layers):
    n = max(int(at * SR) + len(s) for at, s, _ in layers); out = np.zeros(n)
    for at, s, g in layers: i = int(at * SR); out[i:i + len(s)] += s * g
    return out
def room(x, d=0.8, wet=0.25, tail=None):
    ir = band(rng.normal(0, 1, int(SR * d)), 200, 5500) * np.exp(-6.5 / d * t(d)); ir /= np.sqrt((ir ** 2).sum())
    n = len(x) + (len(ir) if tail is None else tail); size = 1 << (n - 1).bit_length()
    y = np.fft.irfft(np.fft.rfft(x, size) * np.fft.rfft(ir, size), size)[:n]
    y[:len(x)] = y[:len(x)] * wet + x; y[len(x):] *= wet
    return y
def save(name, x, peak=0.85, stereo=False, loop=False):
    x = np.asarray(x); x = x / max(1e-9, np.abs(x).max()) * peak
    if not stereo and not loop: x[-min(400, len(x)):] *= np.linspace(1, 0, min(400, len(x)))
    with wave.open(str(OUT / f"{name}.wav"), "wb") as w:
        w.setnchannels(2 if stereo else 1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes((np.clip(x, -1, 1) * 32767).astype("<i2").tobytes())

N = {n: i for i, n in enumerate("C Db D Eb E F Gb G Ab A Bb B".split())}
def hz(note): return 440 * 2 ** ((N[note[:-1]] + 12 * (int(note[-1]) + 1) - 69) / 12)
def fire(d): return band(noise(d) * (0.6 + 0.4 * band(noise(d), 5, 40) * 6), 120, 2600)

def effects():
    save("click", mix((0, bell(1250, .09, 30, .3), .6), (0, thump(180, .05, .2), .4)), .5)
    save("deny", mix((0, sweep(240, 190, .11) * env(.11, .004, 14), 1), (.09, sweep(190, 150, .13) * env(.13, .004, 14), 1)), .5)
    save("tip", mix((0, bell(hz("E6"), .5, 7, .3), .7), (.09, bell(hz("A6"), .6, 7, .3), .7)), .5)
    save("coin", mix((0, bell(1970, .22, 15, .8), .7), (.05, bell(2640, .35, 12, .8), .8)), .55)
    save("buy", mix((0, bell(1480, .2, 16), .6), (.06, bell(1970, .25, 14), .6), (.12, bell(2640, .5, 9), .8), (0, metal(.2, 3100, 25), .3)), .6)
    save("hit_blade", mix((0, metal(.22, 1700, 22), .5), (0, band(noise(.14), 700, 5000) * env(.14, .001, 34), 1), (0, thump(110, .16, .2), .8)), .75)
    save("hit_arrow", mix((0, band(noise(.09), 900, 7000) * env(.09, .001, 50), .8), (0, thump(160, .12, .5), .9)), .65)
    save("hit_magic", room(mix((0, sweep(900, 240, .22) * env(.22, .002, 14), .7), (0, band(noise(.25), 400, 5000) * env(.25, .001, 18), .8), (0, thump(90, .25, .1), .8)), .4), .75)
    save("tower_hit", room(mix((0, thump(62, .4, .5), 1), (0, sweep(1500, 220, .3) * env(.3, .002, 11), .5), (0, fire(.4) * env(.4, .004, 9), .8)), .5), .85)
    save("minion_down", mix((0, band(noise(.2), 300, 2600) * env(.2, .002, 18), .7), (0, sweep(320, 90, .24) * env(.24, .003, 12), .7), (.05, metal(.12, 900, 30), .25)), .5)
    save("hero_down", room(mix((0, thump(48, .8, .5), 1.1), (0, sweep(420, 60, .9) * env(.9, .004, 4), .6), (0, bell(196, 1.3, 2.4), .5), (.02, whoosh(.7, 200, 1400, .1), .6)), 1.1, .4), .9)
    save("collapse", room(mix(*[(rng.uniform(0, .9), thump(rng.uniform(38, 80), .5, 1), rng.uniform(.4, 1)) for _ in range(16)], (0, band(noise(1.9), 60, 900) * env(1.9, .01, 2), 1.4), (0, bell(147, 1.8, 2), .4)), 1.2, .35), .95)
    save("bell_soft", room(bell(hz("G4"), 1.0, 4, .6), .7, .3), .6)
    save("frost", room(mix(*[(i * .028 + rng.uniform(0, .02), bell(rng.uniform(1700, 4200), .5, 9, 1), .35) for i in range(12)], (0, band(noise(.35), 2500, 9000) * env(.35, .002, 12), .7), (0, thump(120, .2, .2), .5)), .9, .4), .75)
    save("starfall", room(mix((0, sweep(1500, 130, .24, .7) * env(.24, .02, 3), .35), (.18, thump(55, .5, .7), 1.1), (.18, fire(.6) * env(.6, .003, 7), 1)), .6, .3), .85)
    # Hero abilities, each hero with its own material: bell, fire and axe, silk and shadow, ember, wind.
    save("orrin_1", room(mix((0, bell(hz("D4"), 1.2, 3.4), 1), (0, whoosh(.45, 200, 1800, .2), .6), (0, thump(75, .3, .3), .7)), .8, .3))
    save("orrin_2", room(mix((0, bell(hz("A4"), 1.1, 3.2, .4), .7), (.08, bell(hz("E5"), 1.1, 3.4, .4), .7), (.16, bell(hz("A5"), 1.2, 3.6, .4), .6)), 1, .4), .7)
    save("orrin_3", room(mix((0, whoosh(.45, 120, 900, .9), .7), (.45, bell(hz("D3"), 2.4, 1.3), 1.2), (.45, thump(42, .9, .8), 1.3), (.45, bell(hz("A3"), 2.0, 1.8), .5)), 1.6, .4), .95)
    save("brakka_1", room(mix((0, whoosh(.32, 200, 2200, .6), .9), (.3, thump(52, .5, .9), 1.2), (.3, fire(.6) * env(.6, .003, 6), 1)), .5, .2))
    save("brakka_2", mix(*[(i * .13, whoosh(.24, 350, 3000, .5), 1) for i in range(3)], (.1, fire(.6) * env(.6, .02, 5), .9), (.16, metal(.3, 1200, 14), .3)))
    save("brakka_3", room(mix((0, sweep(70, 150, .7, 2) * env(.8, .15, 1.5)[:int(SR * .7)], 1), (0, fire(1.1) * env(1.1, .08, 3), 1.4), (.1, sweep(105, 220, .6, 2) * env(.6, .1, 2), .5), (0, thump(48, .5, .4), .9)), .9, .3), .9)
    save("sable_1", mix((0, whoosh(.2, 900, 7000, .4), 1), (.12, metal(.18, 3200, 24), .5)), .7)
    save("sable_2", mix(*[(i * .028, whoosh(.13, 1500, 8000, .3), .8) for i in range(5)], *[(i * .028, metal(.1, 3800 + i * 260, 36), .25) for i in range(5)]), .7)
    save("sable_3", room(mix((0, whoosh(.3, 300, 1500, .9), .8), (.16, sweep(110, 55, .5) * env(.5, .004, 5), .9), (.17, metal(.4, 2600, 9), .7), (.17, band(noise(.2), 900, 7000) * env(.2, .001, 26), .9)), .9, .4), .9)
    save("ilyra_1", room(mix((0, whoosh(.4, 300, 2600, .15), .9), (0, fire(.5) * env(.5, .004, 7), 1), (0, bell(hz("B4"), .5, 7, .5), .35)), .5, .2), .8)
    save("ilyra_2", room(mix((0, whoosh(.65, 900, 6000, .85), .6), *[(i * .06, bell(hz(n), .6, 7, .8), .35) for i, n in enumerate(("E5", "G5", "B5", "E6", "G6"))]), .8, .4), .7)
    save("ilyra_3", room(mix((0, whoosh(.9, 100, 1600, .7), 1), *[(i * .09, bell(hz(n), 1.6, 2.6, .5), .45) for i, n in enumerate(("E4", "B4", "E5", "Ab5", "B5", "E6"))], (.1, fire(1.2) * env(1.2, .2, 3), .9)), 1.4, .4), .9)
    save("tamsin_1", mix((0, pluck(150, .3, .9), 1), (.02, whoosh(.35, 900, 6000, .15), 1), (0, bell(hz("D6"), .4, 9, .3), .25)), .8)
    save("tamsin_2", mix((0, whoosh(.38, 500, 4200, .4), 1), (.05, bell(hz("A5"), .4, 9, .3), .2)), .65)
    save("tamsin_3", room(mix((0, sweep(160, 520, .5, 1.4) * env(.5, .3, .1), .35), (.48, pluck(82, .7, 1), 1.4), (.48, thump(58, .5, .7), 1), (.49, whoosh(1.0, 400, 5000, .08), 1.1), (.48, bell(hz("D5"), 1.2, 3, .5), .5)), 1.2, .35), .95)
    # Player events and announcements.
    save("level_up", room(mix(*[(i * .07, bell(hz(n), .9, 4, .5), .7) for i, n in enumerate(("G4", "B4", "D5", "G5"))]), .9, .35), .7)
    save("respawn", room(mix((0, whoosh(.7, 300, 5000, .7), .6), *[(.3 + i * .08, bell(hz(n), 1.2, 3, .4), .6) for i, n in enumerate(("D5", "A5", "D6"))]), 1.2, .4), .7)
    save("recall", room(mix(*[(i * .45, bell(hz(n), 1.4, 2.2, .25), .5) for i, n in enumerate(("D4", "A4", "D5", "E5", "A5"))]), 1.4, .5), .5)
    horn = lambda f, d: sum(np.sin(2 * np.pi * f * k * t(d)) / k ** 1.3 for k in range(1, 9)) * np.minimum(1, t(d) / .06) * np.minimum(1, (d - t(d)) / .25) / 2
    save("announce", room(mix((0, thump(60, .5, .3), .9), (0, horn(hz("D4"), .6), .4), (0, bell(hz("D5"), .9, 4, .5), .4)), 1, .4), .6)
    save("takedown", room(mix((0, thump(50, .6, .7), 1.2), (0, horn(hz("D4"), .28), .5), (.16, horn(hz("A4"), .7), .6), (0, metal(.5, 1500, 8), .3)), 1.1, .4), .8)
    save("good_news", room(mix((0, horn(hz("G4"), .25), .5), (.16, horn(hz("B4"), .25), .5), (.32, horn(hz("D5"), .8), .6), (.32, thump(60, .5, .4), .8)), 1.1, .4), .7)
    save("bad_news", room(mix((0, horn(hz("F4"), .35), .5), (.26, horn(hz("Db4"), 1.0), .6), (.26, thump(44, .8, .4), 1)), 1.2, .4), .7)
    save("bridge_warning", room(mix(*[(i * .3, bell(hz(n), 1.1, 3, .7), .6) for i, n in enumerate(("E5", "B5", "E5", "B5"))]), 1.2, .45), .6)
    save("bridge_shift", room(mix((0, band(noise(1.6), 60, 600) * env(1.6, .3, 1.5), 1.2), *[(i * .11, thump(70 + 9 * i, .3, .6), .5) for i in range(10)], (.2, bell(hz("E4"), 1.8, 1.8, .7), .5)), 1.2, .4), .85)
    save("victory", room(mix(*[(a, horn(hz(n), d), g) for a, n, d, g in ((0, "D4", .3, .5), (.2, "Gb4", .3, .5), (.4, "A4", .3, .5), (.6, "D5", 1.9, .6), (.6, "Gb4", 1.9, .4), (.6, "A4", 1.9, .4))], (.6, thump(46, 1, .7), 1.2), *[(.65 + i * .09, bell(hz(n), 1.6, 2.5, .5), .35) for i, n in enumerate(("D5", "Gb5", "A5", "D6", "Gb6"))]), 1.8, .45), .9)
    save("defeat", room(mix(*[(a, horn(hz(n), d), g) for a, n, d, g in ((0, "A4", .6, .5), (.5, "F4", .6, .5), (1.0, "D4", 1.9, .6), (1.0, "A3", 1.9, .4))], (1.0, thump(40, 1.2, .4), 1.1), (1.0, bell(hz("D3"), 2.4, 1.4, .3), .5)), 1.8, .45), .85)
    # Places of the forest.
    save("stone", room(mix((0, thump(52, .6, .6), 1), (0, band(noise(.5), 80, 700) * env(.5, .02, 6), .8), (.08, bell(hz("A3"), 1.6, 2.2, .4), .7), (.2, bell(hz("E5"), 1.4, 2.6, .5), .5), (.3, bell(hz("A5"), 1.3, 3, .5), .35)), 1.2, .4), .75)
    save("spring", room(mix(*[(i * .055 + rng.uniform(0, .02), sweep(rng.uniform(500, 900), rng.uniform(1300, 2300), .11) * env(.11, .006, 16), .5) for i in range(9)], (0, band(noise(.7), 500, 3800) * env(.7, .05, 5), .5), (.12, bell(hz("D6"), .9, 4, .3), .4)), .9, .4), .65)
    save("rune_rise", room(mix((0, whoosh(.8, 200, 2600, .75), .7), *[(.25 + i * .09, bell(hz(n), 1.2, 3, .5), .4) for i, n in enumerate(("D5", "A5", "E6"))]), 1.2, .45), .6)
    save("rune", room(mix((0, whoosh(.3, 600, 6000, .3), .8), (0, thump(70, .3, .3), .6), *[(i * .05, bell(hz(n), 1.0, 3.5, .7), .5) for i, n in enumerate(("A4", "D5", "A5", "D6"))]), 1, .4), .75)
    save("blessing", room(mix((0, fire(1.1) * env(1.1, .04, 3), 1.2), (0, thump(50, .6, .6), 1), (.05, horn(hz("D3"), .8), .5), *[(.1 + i * .1, bell(hz(n), 1.4, 2.6, .4), .4) for i, n in enumerate(("D4", "A4", "D5"))]), 1.2, .4), .8)
    # The Maw: a rumble that swells before the boss climbs out, its landing, its roar and its blows.
    save("maw_rumble", room(mix((0, band(noise(3.2), 24, 130) * np.linspace(.1, 1, int(SR * 3.2)) ** 1.7, 2.2), *[(rng.uniform(.3, 2.9), thump(rng.uniform(34, 60), .5, .5), rng.uniform(.2, .7)) for _ in range(9)], (.6, whoosh(2.6, 60, 700, .92), .8)), 1.4, .35), .9)
    save("boss_land", room(mix((0, thump(34, 1.1, 1), 1.6), (.02, band(noise(1.5), 40, 700) * env(1.5, .004, 3), 1.6), *[(rng.uniform(.05, .8), thump(rng.uniform(60, 120), .25, 1), rng.uniform(.2, .5)) for _ in range(10)], (0, bell(98, 2.2, 1.6, .3), .5)), 1.6, .4), .98)
    growl = lambda d, f: np.tanh(3 * sweep(f, f * .62, d) * (.55 + .45 * np.sin(2 * np.pi * 23 * t(d) + 3 * np.sin(2 * np.pi * 4 * t(d))))) * np.minimum(1, t(d) / .12) * np.minimum(1, (d - t(d)) / .7)
    save("boss_roar", room(mix((0, band(growl(1.9, 92), 40, 900), 1), (0, band(growl(1.9, 139), 60, 1500), .6), (.03, band(noise(1.8), 200, 1900) * env(1.8, .15, 1.6), .7), (0, thump(44, .7, .5), .8)), 1.5, .45), .95)
    save("boss_blow", room(mix((0, thump(46, .55, 1), 1.3), (.01, band(noise(.6), 70, 1100) * env(.6, .003, 8), 1)), .7, .3), .85)

# ---- Places -------------------------------------------------------------------------
# Sounds of places are loops without a seam. Filtered noise comes from an inverse Fourier transform, which is a circle by
# nature; everything that swells does so in whole turns, and single sounds wrap around the end.

def places():
    global rng
    rng = np.random.default_rng(23)     # its own dice, so new places never change the other sounds
    def swell(d, turns, low, high, phase=0.0): return low + (high - low) * (.5 + .5 * np.sin(2 * np.pi * (turns * t(d) / d + phase)))
    def around(d, sounds):
        out = np.zeros(int(SR * d))
        for at, s, g in sounds: out[(int(at * SR) + np.arange(len(s))) % len(out)] += s * g
        return out
    def ring(x, d=1.6, wet=.5):         # an echo that wraps around as well
        ir = band(rng.normal(0, 1, int(SR * d)), 250, 4200) * np.exp(-5.5 / d * t(d)); ir /= np.sqrt((ir ** 2).sum())
        return x + wet * np.fft.irfft(np.fft.rfft(x) * np.fft.rfft(ir, len(x)), len(x))
    drop = lambda f, d=.09: sweep(f, f * 1.9, d, .6) * env(d, .002, 34)
    d = 12.0
    # North: gusts through leaves. High leaf noise follows each gust a little later than the low wind.
    save("amb_forest", band(noise(d), 90, 420) * swell(d, 2, .35, 1) * swell(d, 5, .6, 1, .3) + .55 * band(noise(d), 1800, 6500) * swell(d, 2, .10, 1, -.05) * swell(d, 7, .5, 1, .1), .5, loop=True)
    # South: a hollow air under stone, and drops that echo.
    drips = [(rng.uniform(0, d), drop(rng.uniform(620, 1500)), rng.uniform(.25, .9)) for _ in range(15)]
    save("amb_ruin", ring(.40 * band(noise(d), 70, 190) * swell(d, 1, .6, 1) + .8 * around(d, drips), 2.2, .8), .5, loop=True)
    # The river: a steady rush and hundreds of small bubbles.
    bubbles = [(rng.uniform(0, d), drop(rng.uniform(380, 1700), rng.uniform(.03, .08)), rng.uniform(.05, .4) ** 1.3) for _ in range(900)]
    save("amb_river", .5 * band(noise(d), 260, 1500) * swell(d, 3, .8, 1) + .16 * band(noise(d), 2400, 6000) * swell(d, 11, .6, 1) + .8 * around(d, bubbles), .5, loop=True)
    # A base: the crystal hums in fifths and slowly beats. Every tone fits a whole number of times into the loop.
    whole = lambda f: round(f * d) / d
    hum = sum(g * np.sin(2 * np.pi * whole(f) * t(d)) * swell(d, k, .55, 1, p) for f, g, k, p in ((73.4, 1, 1, 0), (110, .7, 2, .3), (146.8, .5, 3, .6), (220.4, .28, 5, .1), (293.9, .16, 4, .8), (440.3, .07, 7, .4)))
    save("amb_base", hum + .10 * band(noise(d), 500, 2200) * swell(d, 2, .3, 1), .45, loop=True)
    # The Maw: something breathes far below.
    breath = np.clip(np.sin(2 * np.pi * 3 * t(d) / d), 0, 1) ** 1.4 + .55 * np.clip(-np.sin(2 * np.pi * 3 * t(d) / d + .5), 0, 1) ** 2
    save("amb_maw", band(noise(d), 34, 130) * (.45 + breath) + .32 * band(noise(d), 180, 700) * breath + .25 * np.sin(2 * np.pi * whole(41.2) * t(d)) * swell(d, 3, .5, 1), .6, loop=True)
    # The rim of the map: thin high wind over the clouds.
    save("amb_rim", band(noise(d), 300, 900) * swell(d, 2, .25, 1) * swell(d, 3, .5, 1, .4) + .5 * band(noise(d), 900, 1500) * swell(d, 3, 0, 1, .2) * swell(d, 5, .3, 1), .45, loop=True)
    # Night in the grass: crickets that answer each other.
    calls = []
    for f, every, at in ((4150, .92, .1), (4620, 1.33, .5), (3820, 1.71, .9), (5050, 2.4, 1.4)):
        n = round(d / every)
        for i in range(n):
            x = t(.34); calls.append((at + i * d / n, np.sin(2 * np.pi * f * x) * (.5 - .5 * np.cos(2 * np.pi * x * 3 / .34 * 3)) * np.sin(np.pi * x / .34), .3 if f < 4500 else .18))
    save("amb_night", ring(around(d, calls), .7, .25) + .03 * band(noise(d), 200, 900), .30, loop=True)
    # Single sounds that places play now and then.
    def chirp(notes): return mix(*[(at, sweep(a, b, l, c) * np.sin(np.pi * np.linspace(0, 1, int(SR * l))) ** .7, g) for at, a, b, l, c, g in notes])
    save("bird_1", room(chirp([(0, 3100, 4200, .09, 1, .8), (.13, 4300, 3300, .11, 1, 1), (.27, 3100, 4200, .09, 1, .8), (.40, 4300, 3000, .16, 1, 1)]), .9, .3), .4)
    save("bird_2", room(chirp([(i * .085, 3700 - i * 90, 2900 - i * 60, .06, .6, .5 + .08 * i) for i in range(7)]), .9, .3), .4)
    save("bird_3", room(chirp([(0, 2300, 2650, .22, 1, 1), (.27, 2650, 2050, .34, 1, .9)]), 1.1, .35), .4)
    hoot = lambda f, l: (np.sin(2 * np.pi * f * t(l) * (1 + .01 * np.sin(np.pi * t(l) / l))) + .18 * np.sin(4 * np.pi * f * t(l))) * np.sin(np.pi * t(l) / l) ** .6
    save("owl", room(mix((0, hoot(392, .22), .7), (.34, hoot(392, .16), .6), (.56, hoot(370, .62), 1)), 1.6, .5), .45)
    save("drip", room(mix((0, drop(880), 1), (.16, drop(1320, .06), .25)), 1.8, .7), .4)
    # A flock takes off: many quick wing beats that fade as they leave.
    beats = [(at, whoosh(.07, 350, 2600, .3), g) for k in range(5) for i, at, g in [(i, k * .05 + i * rng.uniform(.047, .058), .9 * np.exp(-i * .13)) for i in range(20)]]
    save("birds", room(mix(*beats, (.05, chirp([(0, 3300, 4100, .07, 1, .3), (.16, 3900, 3000, .08, 1, .3)]), .5)), .6, .2), .6)
    # Stone of a building breaks open.
    save("crack", room(mix((0, band(noise(.5), 300, 5200) * env(.5, .001, 20), 1), (0, thump(58, .5, .9), 1.1), *[(rng.uniform(.05, .7), band(noise(.12), 500, 4200) * env(.12, .001, 45), rng.uniform(.3, .8)) for _ in range(14)], (.12, bell(hz("D5"), 1.2, 3, 1), .22)), .8, .3), .8)

# ---- Music -------------------------------------------------------------------------

def pad(notes, d):
    x = t(d); left = np.zeros(len(x)); right = np.zeros(len(x))
    shape = np.minimum(1, x / 1.2) * np.minimum(1, (d - x) / 1.2)
    for n in notes:
        for detune, pan in ((-.35, .25), (.0, .5), (.4, .75)):
            f = hz(n) + detune; s = sum(np.sin(2 * np.pi * f * k * x + k * pan * 5 + .4 * np.sin(2 * np.pi * .23 * x + pan * 6)) / k ** 2 for k in range(1, 6))
            left += s * (1 - pan); right += s * pan
    return np.stack([left, right], 1) * shape[:, None] / len(notes) / 2

def track(name, bpm, bars, chords, melody, arp, drums, wet):
    beat = 60 / bpm; bar = 4 * beat; total = int(SR * bar * bars); buffer = np.zeros((total + SR * 4, 2))
    def put(at, s, gain, pan=.5):
        i = int(at * SR); s = s if s.ndim == 2 else np.stack([s * (1 - pan), s * pan], 1) * 2
        buffer[i:i + len(s)] += s[:len(buffer) - i] * gain
    for b in range(bars):
        root, notes = chords[b % len(chords)]
        put(b * bar, pad(notes, bar + 1.2), .34)
        put(b * bar, pluck(hz(root), bar * .98, .1), .5)
        if drums:
            for s in (0, 1.5, 2, 3.5) if b % 2 == 0 else (0, 1, 2, 2.5, 3, 3.5): put(b * bar + s * beat, thump(56 if s in (0, 2) else 78, .42, .35), .52 if s in (0, 2) else .3, .45)
            for s in range(8): put(b * bar + (s * .5 + .25) * beat, band(noise(.05), 5000, 12000) * env(.05, .001, 70), .10 if s % 2 else .06, .62)
        elif b % 4 == 0: put(b * bar, bell(hz(notes[0]) , 3, 1.2, .2), .10)
        for s in range(8 if not drums else 16):
            step = (.5 if not drums else .25) * beat; n = arp[s % len(arp)]; note = notes[n % len(notes)]
            f = hz(note) * (2 if n >= len(notes) else 1) * (1 if drums else 2)
            put(b * bar + s * step, pluck(f, 1.1 if not drums else .5, .45 if not drums else .3), (.20 if not drums else .17) * (1 if s % 4 == 0 else .72), .3 + .4 * ((s * 3) % 8) / 8)
    for at, note, length in melody:
        x = t(length * beat + .3); vib = 1 + .004 * np.sin(2 * np.pi * 5 * x) * np.minimum(1, x / .5)
        phase = 2 * np.pi * np.cumsum(hz(note) * vib) / SR; d = x[-1]
        voice = (np.sin(phase) + .35 * np.sin(2 * phase) + .16 * np.sin(3 * phase)) * np.minimum(1, x / .05) * np.minimum(1, (d - x) / .28)
        put(at * beat, voice, .13 if not drums else .15, .55)
    size = 1 << (len(buffer) + SR * 2 - 1).bit_length(); out = np.zeros((size, 2))
    for c in range(2):
        ir = band(rng.normal(0, 1, SR * 2), 250, 4500) * np.exp(-3.2 * t(2)); ir /= np.sqrt((ir ** 2).sum())
        out[:, c] = np.fft.irfft(np.fft.rfft(buffer[:, c], size) * np.fft.rfft(ir, size), size) * wet; out[:len(buffer), c] += buffer[:, c]
    # Fold the ringing tail back onto the start, so the loop has no seam.
    loop = out[:total].copy(); tail = out[total:min(size, total * 2)]; loop[:len(tail)] += tail
    save(name, np.tanh(loop / np.abs(loop).max() * 1.5), .8, True)

def title():
    chords = [("D2", ["D4", "Gb4", "A4", "E4"]), ("B1", ["D4", "Gb4", "B3", "A4"]), ("G1", ["D4", "G4", "B3", "Gb4"]), ("A1", ["E4", "A4", "Db4", "B3"])]
    tune = [(0, "A4", 3), (3, "B4", 1), (4, "Gb4", 4), (8, "D5", 2), (10, "B4", 2), (12, "A4", 4), (16, "Gb5", 3), (19, "E5", 1), (20, "D5", 4), (24, "B4", 2), (26, "D5", 2), (28, "E5", 4)]
    track("music_title", 74, 16, chords, [(a + 32, n, l) for a, n, l in tune], [0, 1, 2, 3, 5, 3, 2, 1], False, .5)
def battle():
    chords = [("D2", ["D4", "F4", "A4"]), ("D2", ["D4", "F4", "A4"]), ("Bb1", ["D4", "F4", "Bb4"]), ("C2", ["E4", "G4", "C4"]), ("D2", ["D4", "F4", "A4"]), ("G1", ["D4", "G4", "Bb4"]), ("Bb1", ["D4", "F4", "Bb4"]), ("A1", ["E4", "A4", "Db4"])]
    tune = [(0, "D5", 3), (3, "E5", 1), (4, "F5", 2), (6, "E5", 1), (7, "D5", 1), (8, "Bb4", 3), (11, "D5", 1), (12, "C5", 4), (16, "A4", 2), (18, "D5", 2), (20, "G5", 3), (23, "F5", 1), (24, "F5", 2), (26, "D5", 2), (28, "E5", 4)]
    track("music_battle", 112, 24, chords, [(a + 32, n, l) for a, n, l in tune] + [(a + 64, n, l) for a, n, l in tune[:8]], [0, 2, 1, 2, 3, 2, 1, 2], True, .22)

if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    jobs = {f.__name__: f for f in (effects, places, title, battle)}
    with ProcessPoolExecutor(4) as pool:
        for job in [pool.submit(jobs[name]) for name in sys.argv[1:] or jobs]: job.result()
    print(len(list(OUT.glob("*.wav"))), "sounds")
