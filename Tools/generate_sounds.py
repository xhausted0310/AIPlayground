"""
Synthesises the sandbox sound effects (crossbow shots and footsteps) into Assets/Audio.

The sounds are generated, not recorded, so they carry no third-party licence.
Deterministic: the same seed always produces the same files.

    python Tools/generate_sounds.py
"""
import wave
from pathlib import Path

import numpy as np

RATE = 44100
OUT = Path(__file__).resolve().parent.parent / "Assets" / "Audio"


def t_axis(seconds):
    return np.arange(int(RATE * seconds)) / RATE


def one_pole_lowpass(signal, cutoff):
    """Simple RC low-pass; cutoff may be a scalar or a per-sample array (for sweeps)."""
    cutoff = np.broadcast_to(np.asarray(cutoff, dtype=float), signal.shape)
    alpha = 1.0 - np.exp(-2.0 * np.pi * cutoff / RATE)
    out = np.empty_like(signal)
    acc = 0.0
    for i, (x, a) in enumerate(zip(signal, alpha)):
        acc += a * (x - acc)
        out[i] = acc
    return out


def highpass(signal, cutoff):
    return signal - one_pole_lowpass(signal, cutoff)


def bandpass(signal, low, high):
    return one_pole_lowpass(highpass(signal, low), high)


def envelope(t, attack, decay):
    env = np.exp(-np.maximum(t - attack, 0.0) / decay)
    if attack > 0:
        env *= np.clip(t / attack, 0.0, 1.0)
    return env


def karplus_strong(rng, frequency, seconds, damping):
    """Plucked string: a noise burst circulating in a delay line with a low-pass in the loop."""
    n = int(RATE * seconds)
    period = int(RATE / frequency)
    line = rng.uniform(-1, 1, period)
    out = np.empty(n)
    for i in range(n):
        j = i % period
        out[i] = line[j]
        line[j] = damping * 0.5 * (line[j] + line[(j + 1) % period])
    return out


def crossbow_shot(rng, pitch):
    seconds = 0.7
    t = t_axis(seconds)

    # Trigger release: a short bright click.
    click = highpass(rng.uniform(-1, 1, t.size), 2500) * envelope(t, 0.0005, 0.006)

    # Bow string twang with a little pitch drop as the limbs settle.
    string = karplus_strong(rng, 118 * pitch, seconds, 0.996)
    string = one_pole_lowpass(string, 2200) * envelope(t, 0.001, 0.16)
    string += 0.5 * np.sin(2 * np.pi * 59 * pitch * t) * envelope(t, 0.002, 0.07)

    # Bolt leaving: band-limited noise swept downwards.
    sweep = np.linspace(4500, 900, t.size)
    whoosh = one_pole_lowpass(highpass(rng.uniform(-1, 1, t.size), 400), sweep) * envelope(t, 0.01, 0.09)

    # Body thump of the stock against the shoulder.
    thump = np.sin(2 * np.pi * 75 * t) * envelope(t, 0.001, 0.03)

    return 0.55 * click + 0.9 * string + 0.6 * whoosh + 0.5 * thump


def footstep(rng, variation):
    seconds = 0.22
    t = t_axis(seconds)

    # Heel impact: a damped low sine with a slight downward bend.
    freq = (85 + 15 * variation) * (1 - 0.3 * t / seconds)
    heel = np.sin(2 * np.pi * np.cumsum(freq) / RATE) * envelope(t, 0.001, 0.025)

    # Sole scuff on stone: filtered noise, slightly delayed toe contact.
    noise = rng.uniform(-1, 1, t.size)
    scuff = bandpass(noise, 300, 2200 + 600 * variation) * envelope(t, 0.002, 0.03)
    toe_t = np.maximum(t - 0.035 - 0.01 * variation, 0)
    toe = bandpass(rng.uniform(-1, 1, t.size), 600, 3500) * envelope(toe_t, 0.001, 0.02) * (t > 0.035)

    # Grit: sparse crackles.
    grit = (rng.random(t.size) > 0.997) * rng.uniform(-1, 1, t.size)
    grit = highpass(grit, 3000) * envelope(t, 0.0, 0.06)

    return 0.9 * heel + 0.8 * scuff + 0.45 * toe + 0.6 * grit


def normalise(signal, peak):
    signal = signal - np.mean(signal)
    fade = min(len(signal), int(RATE * 0.01))
    signal[-fade:] *= np.linspace(1, 0, fade)
    return signal / np.max(np.abs(signal)) * peak


def write_wav(path, signal):
    data = (np.clip(signal, -1, 1) * 32767).astype("<i2")
    with wave.open(str(path), "wb") as wav:
        wav.setnchannels(1)
        wav.setsampwidth(2)
        wav.setframerate(RATE)
        wav.writeframes(data.tobytes())


def main():
    rng = np.random.default_rng(310)
    OUT.mkdir(parents=True, exist_ok=True)

    for i, pitch in enumerate([1.0, 0.94, 1.07]):
        write_wav(OUT / f"Crossbow_Shot_{i + 1}.wav", normalise(crossbow_shot(rng, pitch), 0.9))

    for i, variation in enumerate(np.linspace(0, 1, 5)):
        write_wav(OUT / f"Footstep_{i + 1}.wav", normalise(footstep(rng, variation), 0.8))

    print(f"Sounds written to {OUT}")


if __name__ == "__main__":
    main()
