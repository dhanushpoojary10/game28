"""
Synthesizes the Game 28 sound effects as 44.1 kHz mono 16-bit WAV files.

    python Docs/audio/make_sfx.py            # writes into Assets/_Game28/Audio/
    python Docs/audio/make_sfx.py --list     # prints the file list only

Every sound is built from noise bursts, filtered noise sweeps, damped sine partials and a small room reverb. Seeds are fixed, so a
re-run produces identical files. Tweak the numbers in a function and re-run to change a sound.
"""
import os
import sys
import wave

import numpy as np
from scipy import signal

SR = 44100
OUT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "_Game28", "Resources", "Audio")


# ----------------------------------------------------------------------------------------------------------------- helpers
def t_axis(seconds):
    return np.arange(int(seconds * SR)) / SR


def silence(seconds):
    return np.zeros(int(seconds * SR))


def noise(n, rng):
    return rng.standard_normal(n)


def filt(x, kind, freq, order=2):
    nyq = SR / 2
    if kind == "bp":
        lo, hi = freq
        sos = signal.butter(order, [max(lo, 20) / nyq, min(hi, nyq * 0.98) / nyq], btype="band", output="sos")
    else:
        sos = signal.butter(order, min(freq, nyq * 0.98) / nyq, btype=kind, output="sos")
    return signal.sosfilt(sos, x)


def decay(n, tau):
    return np.exp(-np.arange(n) / SR / tau)


def attack_decay(n, attack, tau):
    t = np.arange(n) / SR
    a = np.clip(t / max(attack, 1e-4), 0, 1)
    return a * np.exp(-t / tau)


def place(buf, clip, at):
    """Mixes clip into buf starting at 'at' seconds (growing the buffer when needed)."""
    i = int(at * SR)
    if i + len(clip) > len(buf):
        buf = np.concatenate([buf, np.zeros(i + len(clip) - len(buf))])
    buf[i:i + len(clip)] += clip
    return buf


def tone(freq, seconds, partials, tau, attack=0.002, detune=0.0):
    """Sum of damped sine partials: partials = [(ratio, amp, tau_scale), ...]."""
    n = int(seconds * SR)
    t = np.arange(n) / SR
    out = np.zeros(n)
    for ratio, amp, ts in partials:
        f = freq * ratio * (1 + detune)
        out += amp * np.sin(2 * np.pi * f * t) * np.exp(-t / (tau * ts))
    a = np.clip(t / attack, 0, 1)
    return out * a


BELL = [(1, 1.0, 1.0), (2.0, 0.45, 0.7), (3.0, 0.22, 0.5), (4.2, 0.18, 0.35), (5.4, 0.1, 0.25)]
GLASS = [(1, 1.0, 1.0), (2.76, 0.35, 0.5), (5.4, 0.15, 0.3)]
CELESTA = [(1, 1.0, 1.0), (4.0, 0.35, 0.25), (6.0, 0.12, 0.15)]
MARIMBA = [(1, 1.0, 1.0), (3.9, 0.35, 0.15), (9.2, 0.08, 0.06)]
PIANO = [(1, 1.0, 1.0), (2, 0.5, 0.8), (3, 0.3, 0.6), (4, 0.14, 0.45), (5, 0.07, 0.3)]


def reverb(x, rng, seconds=0.45, wet=0.2, damp=3500):
    n = int(seconds * SR)
    ir = rng.standard_normal(n) * decay(n, seconds / 4.5)
    ir = filt(ir, "lp", damp)
    ir[0] = 0
    ir /= np.sqrt(np.sum(ir ** 2)) + 1e-9
    wetsig = signal.fftconvolve(x, ir)
    wetsig = np.concatenate([wetsig, np.zeros(max(0, len(x) + n - len(wetsig)))])[: len(x) + n]
    out = np.concatenate([x, np.zeros(n)]) * (1 - wet * 0.5) + wetsig * wet * 1.6
    return out


def midi(m):
    return 440.0 * 2 ** ((m - 69) / 12)


def finish(x, peak=0.89, fade_in=0.0007, fade_out=0.012, trim_tail=True):
    x = x - np.mean(x)
    if trim_tail:
        env = np.abs(x)
        idx = np.where(env > env.max() * 0.002)[0]
        if len(idx):
            x = x[: min(len(x), idx[-1] + int(0.02 * SR))]
    x = x / (np.max(np.abs(x)) + 1e-9) * peak
    n_in, n_out = int(fade_in * SR), int(fade_out * SR)
    x[:n_in] *= np.linspace(0, 1, n_in)
    x[-n_out:] *= np.linspace(1, 0, n_out)
    return x


# --------------------------------------------------------------------------------------------------------------- the sounds
def card_play(seed):
    rng = np.random.default_rng(100 + seed)
    n = int(0.28 * SR)
    # crisp slap on felt: band-limited noise burst, a short low thud, and a quiet cloth settle
    slap = filt(noise(n, rng), "bp", (900 + seed * 250, 4200 + seed * 400)) * decay(n, 0.014 + 0.003 * seed)
    f0 = 118 - seed * 9
    t = t_axis(0.28)
    thud = np.sin(2 * np.pi * (f0 * 0.6 + f0 * 0.4 * np.exp(-t / 0.02)) * t) * decay(n, 0.04) * 0.12
    cloth = filt(noise(n, rng), "lp", 1100) * attack_decay(n, 0.004, 0.05) * 0.12
    return finish(slap * 1.0 + thud + cloth)


def card_deal(seed):
    rng = np.random.default_rng(200 + seed)
    dur = 0.18
    n = int(dur * SR)
    t = np.arange(n) / SR
    sw = noise(n, rng)
    # a flick: the noise band slides upward while the card leaves the hand, then a tiny tap where it lands
    out = np.zeros(n)
    chunks = 6
    for i in range(chunks):
        a, b = i * n // chunks, (i + 1) * n // chunks
        centre = 1400 + i * (500 + 120 * seed)
        out[a:b] = filt(sw, "bp", (centre * 0.6, centre * 1.5))[a:b]
    env = np.sin(np.pi * np.clip(t / 0.11, 0, 1)) ** 1.5 * (t < 0.11)
    out = out * env * 0.6
    tap = filt(noise(n, rng), "bp", (1200, 3600)) * decay(n, 0.008)
    out = place(out, tap[: int(0.05 * SR)] * 0.9, 0.115 + 0.006 * seed)
    return finish(out)


def card_pickup():
    rng = np.random.default_rng(300)
    n = int(0.15 * SR)
    x = filt(noise(n, rng), "bp", (1400, 5200)) * attack_decay(n, 0.012, 0.035)
    x += filt(noise(n, rng), "bp", (300, 900)) * attack_decay(n, 0.01, 0.03) * 0.2
    return finish(x)


def card_shuffle():
    rng = np.random.default_rng(400)
    out = silence(1.25)
    # riffle: two stacks of cards zip together, clicks come faster then spread out
    times = []
    t = 0.0
    for i in range(56):
        times.append(t)
        k = i / 55.0
        t += 0.018 * (1.25 - 0.9 * np.sin(np.pi * k)) + rng.uniform(0, 0.004)
    for tm in times:
        n = int(0.012 * SR)
        click = filt(noise(n, rng), "bp", (1800, 6500)) * decay(n, 0.0035) * rng.uniform(0.45, 1.0)
        out = place(out, click, tm)
    body = filt(noise(len(out), rng), "bp", (500, 2500)) * 0.04
    body *= np.concatenate([np.sin(np.pi * np.clip(t_axis(1.25) / (times[-1] + 0.05), 0, 1))])
    out = out + body[: len(out)]
    # bridge: the two halves are squared up with two taps
    for tm, amp in ((times[-1] + 0.12, 0.9), (times[-1] + 0.2, 0.55)):
        n = int(0.1 * SR)
        thud = np.sin(2 * np.pi * 150 * t_axis(0.1)) * decay(n, 0.03)
        tap = filt(noise(n, rng), "bp", (800, 3500)) * decay(n, 0.012)
        out = place(out, (thud * 0.6 + tap) * amp * 0.7, tm)
    return finish(out)


def trick_sweep():
    rng = np.random.default_rng(500)
    dur = 0.5
    n = int(dur * SR)
    t = np.arange(n) / SR
    x = np.zeros(n)
    # a hand scooping four cards: noise swell sliding down in pitch, bumps as the cards bunch up, a soft stack at the end
    seg = 10
    base = noise(n, rng)
    for i in range(seg):
        a, b = i * n // seg, (i + 1) * n // seg
        centre = 2800 - i * 190
        x[a:b] = filt(base, "bp", (centre * 0.5, centre * 1.4))[a:b]
    x *= np.sin(np.pi * np.clip(t / 0.4, 0, 1)) ** 1.2 * (t < 0.4)
    for tm in (0.03, 0.06, 0.09, 0.12):
        m = int(0.03 * SR)
        x = place(x, filt(noise(m, rng), "bp", (1200, 4200)) * decay(m, 0.007) * 0.5, tm)
    stack = filt(noise(int(0.12 * SR), rng), "lp", 900) * decay(int(0.12 * SR), 0.03)
    stack += np.sin(2 * np.pi * 130 * t_axis(0.12)) * decay(int(0.12 * SR), 0.035) * 0.6
    x = place(x, stack * 0.8, 0.38)
    return finish(x)


def ui_tap():
    rng = np.random.default_rng(600)
    n = int(0.09 * SR)
    t = np.arange(n) / SR
    body = np.sin(2 * np.pi * 420 * t) * decay(n, 0.018)
    tick = np.sin(2 * np.pi * 2100 * t) * decay(n, 0.006) * 0.6
    click = filt(noise(n, rng), "bp", (2500, 7000)) * decay(n, 0.002) * 0.5
    return finish(body * 0.8 + tick + click)


def ui_toggle():
    rng = np.random.default_rng(610)
    n = int(0.11 * SR)
    t = np.arange(n) / SR
    x = filt(noise(n, rng), "bp", (1500, 5000)) * decay(n, 0.004)
    x += np.sin(2 * np.pi * 1600 * t) * decay(n, 0.014) * 0.45
    x += np.sin(2 * np.pi * 300 * t) * decay(n, 0.02) * 0.4
    return finish(x)


def _sweep(seconds, f_start, f_end, rng):
    n = int(seconds * SR)
    t = np.arange(n) / SR
    base = noise(n, rng)
    out = np.zeros(n)
    seg = 14
    for i in range(seg):
        a, b = i * n // seg, (i + 1) * n // seg
        k = i / (seg - 1)
        c = f_start * (f_end / f_start) ** k
        out[a:b] = filt(base, "bp", (c * 0.6, c * 1.6), order=2)[a:b]
    return out, t


def ui_sheet_open():
    rng = np.random.default_rng(700)
    x, t = _sweep(0.3, 350, 2600, rng)
    x *= np.sin(np.pi * np.clip(t / 0.3, 0, 1)) ** 0.9 * 0.7
    chime = tone(1760, 0.3, GLASS, 0.1, attack=0.004) * 0.18
    x = place(x, chime, 0.14)
    return finish(reverb(x, rng, 0.25, 0.12))


def ui_sheet_close():
    rng = np.random.default_rng(710)
    x, t = _sweep(0.22, 2200, 350, rng)
    x *= np.sin(np.pi * np.clip(t / 0.22, 0, 1)) ** 0.9 * 0.6
    return finish(x)


def ui_turn():
    rng = np.random.default_rng(720)
    out = silence(0.7)
    out = place(out, tone(midi(76), 0.5, GLASS, 0.16, attack=0.003) * 0.7, 0.0)  # E5
    out = place(out, tone(midi(83), 0.6, GLASS, 0.2, attack=0.003), 0.11)        # B5, a rising fifth
    return finish(reverb(out, rng, 0.35, 0.15))


def bid_place():
    rng = np.random.default_rng(800)
    n = int(0.45 * SR)
    t = np.arange(n) / SR
    # a heavy brass token set down on wood: metallic partials with a quick wooden knock under them
    clink = np.zeros(n)
    for f, a, tau in ((2350, 1.0, 0.09), (3770, 0.7, 0.06), (5210, 0.5, 0.045), (6830, 0.3, 0.03)):
        clink += a * np.sin(2 * np.pi * f * t) * np.exp(-t / tau)
    knock = np.sin(2 * np.pi * (210 * np.exp(-t / 0.03) + 120) * t) * decay(n, 0.03) * 0.9
    snap = filt(noise(n, rng), "bp", (2500, 8000)) * decay(n, 0.004) * 0.6
    return finish(clink * 0.55 + knock + snap)


def trump_reveal():
    rng = np.random.default_rng(810)
    out = silence(1.4)
    n = int(0.2 * SR)
    flip = filt(noise(n, rng), "bp", (700, 3800)) * np.sin(np.pi * np.linspace(0, 1, n)) ** 1.4 * 0.55
    out = place(out, flip, 0.0)
    for i, m in enumerate((72, 76, 79)):  # C5 E5 G5
        out = place(out, tone(midi(m), 0.9, CELESTA, 0.3, attack=0.003) * 0.8, 0.2 + i * 0.1)
    out = place(out, tone(midi(84), 1.0, CELESTA, 0.4, attack=0.003) * 0.7, 0.5)  # C6
    for i in range(7):  # a few high sparkles
        f = midi(96 + int(rng.integers(0, 8)))
        out = place(out, tone(f, 0.25, GLASS, 0.07) * 0.1, 0.55 + i * 0.05 + rng.uniform(0, 0.02))
    return finish(reverb(out, rng, 0.7, 0.25))


def _brass(freq, seconds, rng, vib=0.0):
    n = int(seconds * SR)
    t = np.arange(n) / SR
    out = np.zeros(n)
    for d in (-0.004, 0.0, 0.004):  # slightly detuned saws read as a section, not a buzzer
        ph = 2 * np.pi * freq * (1 + d) * t + (vib * np.sin(2 * np.pi * 5.2 * t))
        out += signal.sawtooth(ph)
    cutoff = np.minimum(900 + 5500 * np.clip(t / 0.09, 0, 1), 4200)  # brass opens its tone over the first 90 ms
    outs = np.zeros(n)
    for lo, hi in ((0, 0.05), (0.05, 0.1), (0.1, 99)):
        a, b = int(lo * SR), min(n, int(hi * SR))
        if a >= n:
            break
        outs[a:b] = filt(out, "lp", float(cutoff[min(b, n) - 1]))[a:b]
    return outs


def pair_declared():
    rng = np.random.default_rng(820)
    out = silence(1.0)
    for tm, m, ln in ((0.0, 67, 0.2), (0.16, 72, 0.55)):  # G4 -> C5
        b = _brass(midi(m), ln, rng) * attack_decay(int(ln * SR), 0.015, ln * 0.7)
        out = place(out, b * 0.6, tm)
        out = place(out, tone(midi(m + 12), 0.5, BELL, 0.18, attack=0.003) * 0.25, tm)
    return finish(reverb(out, rng, 0.5, 0.2))


def trick_win():
    rng = np.random.default_rng(830)
    out = silence(0.8)
    out = place(out, tone(midi(84), 0.5, GLASS, 0.14, attack=0.002) * 0.75, 0.0)   # C6
    out = place(out, tone(midi(91), 0.6, GLASS, 0.18, attack=0.002), 0.09)        # G6
    for i in range(5):
        out = place(out, tone(midi(100 + i), 0.2, GLASS, 0.05) * 0.1, 0.12 + i * 0.04)
    return finish(reverb(out, rng, 0.35, 0.15))


def trick_lose():
    rng = np.random.default_rng(840)
    out = silence(0.7)
    out = place(out, tone(midi(64), 0.45, MARIMBA, 0.12, attack=0.002) * 0.9, 0.0)  # E4
    out = place(out, tone(midi(60), 0.5, MARIMBA, 0.15, attack=0.002), 0.13)          # C4
    out = filt(out, "lp", 2600)
    return finish(reverb(out, rng, 0.3, 0.1))


def _pad(freq, seconds, rng, bright=1800):
    n = int(seconds * SR)
    out = np.zeros(n)
    t = np.arange(n) / SR
    for d in (-0.006, -0.002, 0.002, 0.006):
        out += signal.sawtooth(2 * np.pi * freq * (1 + d) * t + rng.uniform(0, 6.28))
    out = filt(out, "lp", bright)
    return out


def round_win():
    rng = np.random.default_rng(850)
    out = silence(3.0)
    # fanfare: C-E-G-C arpeggio, then a held C major chord with a string swell and bells on top
    for i, m in enumerate((60, 64, 67, 72)):
        ln = 0.35
        b = _brass(midi(m), ln, rng) * attack_decay(int(ln * SR), 0.012, 0.3)
        out = place(out, b * 0.5, i * 0.13)
        out = place(out, tone(midi(m + 12), 0.5, BELL, 0.2) * 0.18, i * 0.13)
    start = 0.62
    for m in (60, 64, 67, 72, 76):
        ln = 2.2
        n = int(ln * SR)
        env = np.clip(np.arange(n) / SR / 0.35, 0, 1) * decay(n, 1.1)
        out = place(out, _pad(midi(m), ln, rng, 2200) * env * 0.11, start)
        b = _brass(midi(m - 12 if m > 62 else m), 1.0, rng) * attack_decay(int(SR), 0.03, 0.55)
        out = place(out, b * 0.2, start)
    for i, m in enumerate((84, 88, 91, 96)):
        out = place(out, tone(midi(m), 1.2, GLASS, 0.5, attack=0.003) * 0.28, start + 0.1 + i * 0.12)
    return finish(reverb(out, rng, 1.1, 0.3))


def round_lose():
    rng = np.random.default_rng(860)
    out = silence(2.3)
    # dignified, not punishing: a falling A minor figure on piano with a low string pad
    for tm, m, ln in ((0.0, 69, 1.0), (0.38, 67, 1.0), (0.78, 64, 1.6)):  # A4 G4 E4
        out = place(out, tone(midi(m), ln, PIANO, 0.45, attack=0.004) * 0.7, tm)
    for tm, m in ((0.0, 45), (0.38, 43), (0.78, 40)):  # A2 G2 E2 underneath
        out = place(out, tone(midi(m), 1.6, PIANO, 0.7, attack=0.004) * 0.5, tm)
    for m in (45, 52, 57, 60):
        n = int(2.0 * SR)
        env = np.clip(np.arange(n) / SR / 0.5, 0, 1) * decay(n, 0.9)
        out = place(out, _pad(midi(m), 2.0, rng, 900) * env * 0.09, 0.0)
    return finish(reverb(out, rng, 1.0, 0.28))


SOUNDS = {}
for i in range(3):
    SOUNDS["card_play_%d" % (i + 1)] = (lambda s=i: card_play(s))
    SOUNDS["card_deal_%d" % (i + 1)] = (lambda s=i: card_deal(s))
SOUNDS.update({
    "card_pickup": card_pickup, "card_shuffle": card_shuffle, "trick_sweep": trick_sweep,
    "ui_tap": ui_tap, "ui_sheet_open": ui_sheet_open, "ui_sheet_close": ui_sheet_close, "ui_turn": ui_turn, "ui_toggle": ui_toggle,
    "bid_place": bid_place, "trump_reveal": trump_reveal, "pair_declared": pair_declared,
    "trick_win": trick_win, "trick_lose": trick_lose, "round_win": round_win, "round_lose": round_lose,
})


def write_wav(path, x):
    pcm = np.clip(x, -1, 1)
    pcm = (pcm * 32767).astype("<i2")
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(pcm.tobytes())


if __name__ == "__main__":
    if "--list" in sys.argv:
        print("\n".join(SOUNDS))
        sys.exit(0)
    os.makedirs(OUT, exist_ok=True)
    for name, fn in SOUNDS.items():
        x = fn()
        write_wav(os.path.join(OUT, name + ".wav"), x)
        print("%-18s %5.2fs  peak %.2f  rms %.3f" % (name, len(x) / SR, np.max(np.abs(x)), np.sqrt(np.mean(x ** 2))))
