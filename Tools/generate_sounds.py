"""
Synthesises the sandbox sound effects (crossbow shots, footsteps, hits, reloads, hurt and death) into Assets/Audio.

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


def click(rng, t, at, brightness, decay=0.004):
    """A short mechanical click starting at time `at`."""
    local = np.maximum(t - at, 0.0)
    burst = highpass(rng.uniform(-1, 1, t.size), brightness) * envelope(local, 0.0003, decay) * (t >= at)
    ring = np.sin(2 * np.pi * brightness * 0.9 * local) * envelope(local, 0.0, decay * 1.5) * (t >= at)
    return burst + 0.4 * ring


def body_hit(rng, variation):
    """Bolt hitting a character: a dull thud with a bony crack (the enemies are skeletons)."""
    seconds = 0.35
    t = t_axis(seconds)
    freq = (120 - 25 * variation) * (1 - 0.4 * t / seconds)
    thud = np.sin(2 * np.pi * np.cumsum(freq) / RATE) * envelope(t, 0.001, 0.05)
    crack = bandpass(rng.uniform(-1, 1, t.size), 1200 + 800 * variation, 5000) * envelope(t, 0.0005, 0.012)
    rattle_t = np.maximum(t - 0.02, 0)
    rattle = bandpass(rng.uniform(-1, 1, t.size), 900, 3000) * envelope(rattle_t, 0.002, 0.04) * (t > 0.02)
    rattle *= 0.5 + 0.5 * np.sign(np.sin(2 * np.pi * (38 + 10 * variation) * t))
    return 1.0 * thud + 0.8 * crack + 0.35 * rattle


def surface_hit(rng, variation):
    """Bolt sticking into a wooden/stone block: sharp tick, resonant knock and a quivering shaft."""
    seconds = 0.45
    t = t_axis(seconds)
    tick = highpass(rng.uniform(-1, 1, t.size), 3000) * envelope(t, 0.0002, 0.003)
    body_freq = 420 + 160 * variation
    knock = bandpass(rng.uniform(-1, 1, t.size), body_freq * 0.7, body_freq * 1.6) * envelope(t, 0.0005, 0.03)
    knock += 0.6 * np.sin(2 * np.pi * body_freq * t) * envelope(t, 0.0005, 0.04)
    quiver = np.sin(2 * np.pi * (190 + 40 * variation) * t) * (0.5 + 0.5 * np.sin(2 * np.pi * 26 * t))
    quiver *= envelope(t, 0.01, 0.12)
    return 0.6 * tick + 1.0 * knock + 0.3 * quiver


def reload_start(rng):
    """Cranking the crossbow: a ratchet of clicks rising in pitch over a creaking string."""
    seconds = 0.9
    t = t_axis(seconds)
    out = np.zeros(t.size)
    for k, at in enumerate(np.linspace(0.05, 0.75, 7)):
        out += click(rng, t, at + rng.uniform(-0.01, 0.01), 1800 + 220 * k, decay=0.006) * (0.6 + 0.05 * k)
    creak_freq = np.linspace(140, 210, t.size)
    creak = np.sign(np.sin(2 * np.pi * np.cumsum(creak_freq) / RATE)) * rng.uniform(0.6, 1.0, t.size)
    creak = bandpass(creak, 300, 1500) * envelope(t, 0.15, 0.6) * 0.25
    return out + creak


def reload_end(rng):
    """Bolt dropping in and the latch locking: two clicks and a short string thrum."""
    seconds = 0.4
    t = t_axis(seconds)
    out = 0.6 * click(rng, t, 0.0, 1400, decay=0.01)
    out += 1.0 * click(rng, t, 0.09, 2600, decay=0.008)
    thrum = karplus_strong(rng, 140, seconds, 0.993)
    thrum = one_pole_lowpass(thrum, 1800) * envelope(np.maximum(t - 0.09, 0), 0.001, 0.08) * (t > 0.09)
    return out + 0.5 * thrum


def resonator(signal, frequency, bandwidth):
    """Two-pole resonant band-pass (a formant). frequency may be a per-sample array."""
    frequency = np.broadcast_to(np.asarray(frequency, dtype=float), signal.shape)
    r = np.exp(-np.pi * bandwidth / RATE)
    out = np.empty_like(signal)
    y1 = y2 = 0.0
    for i, (x, f) in enumerate(zip(signal, frequency)):
        c = 2 * r * np.cos(2 * np.pi * f / RATE)
        y = (1 - r) * x + c * y1 - r * r * y2
        out[i] = y
        y2, y1 = y1, y
    return out


def voice(rng, seconds, pitch, formants, breath=0.15):
    """
    Crude vocal sound: a glottal pulse train (pitch contour in Hz per sample) with a little
    jitter, shaped by formant resonators. formants: list of (frequency or contour, bandwidth, gain).
    """
    t = t_axis(seconds)
    pitch = np.broadcast_to(np.asarray(pitch, dtype=float), t.shape) * (1 + 0.02 * rng.standard_normal(t.size).cumsum() / 300)
    phase = np.cumsum(pitch) / RATE
    glottal = (phase % 1.0) ** 3 - 0.25          # sharp-edged pulse, rich in harmonics
    source = glottal + breath * rng.uniform(-1, 1, t.size)
    out = np.zeros(t.size)
    for frequency, bandwidth, gain in formants:
        out += gain * resonator(source, frequency, bandwidth)
    return out


def player_hurt(rng, variation):
    """Short pained grunt ("uh!")."""
    seconds = 0.28
    t = t_axis(seconds)
    f0 = (150 + 25 * variation) * (1 - 0.3 * t / seconds)
    sound = voice(rng, seconds, f0, [(640 + 80 * variation, 90, 1.0), (1190, 120, 0.6), (2390, 180, 0.25)])
    return sound * envelope(t, 0.012, 0.08)


def player_death(rng):
    """Falling groan ("aaagh") followed by the body hitting the ground."""
    seconds = 1.3
    t = t_axis(seconds)
    f0 = 165 * np.exp(-0.9 * t) + 15 * np.sin(2 * np.pi * 5 * t) * np.exp(-2 * t)
    f1 = np.linspace(760, 560, t.size)
    f2 = np.linspace(1150, 950, t.size)
    groan = voice(rng, seconds, f0, [(f1, 100, 1.0), (f2, 130, 0.55), (2450, 200, 0.2)], breath=0.3)
    groan *= envelope(t, 0.03, 0.35) * (t < 0.95)
    fall_t = np.maximum(t - 0.85, 0)
    fall = np.sin(2 * np.pi * 62 * fall_t) * envelope(fall_t, 0.002, 0.08) * (t > 0.85)
    fall += 0.5 * bandpass(rng.uniform(-1, 1, t.size), 200, 1500) * envelope(fall_t, 0.002, 0.05) * (t > 0.85)
    return groan + 0.9 * fall


def bone_clicks(rng, t, start, end, count, brightness=(1500, 4500)):
    """Dry bone-on-bone clicks scattered between start and end."""
    out = np.zeros(t.size)
    for at in np.sort(rng.uniform(start, end, count)):
        out += click(rng, t, at, rng.uniform(*brightness), decay=rng.uniform(0.003, 0.008)) * rng.uniform(0.4, 1.0)
    return out


def skeleton_hurt(rng, variation):
    """Bones rattling from the impact, with a hollow knock of the ribcage."""
    seconds = 0.4
    t = t_axis(seconds)
    rattle = bone_clicks(rng, t, 0.0, 0.18 + 0.05 * variation, 9 + int(4 * variation))
    knock = resonator(rng.uniform(-1, 1, t.size) * envelope(t, 0.0005, 0.01), 280 + 60 * variation, 40) * 6
    hiss = bandpass(rng.uniform(-1, 1, t.size), 1500, 6000) * envelope(t, 0.02, 0.08) * 0.15
    return rattle + knock + hiss


def skeleton_death(rng):
    """Collapse: a burst of rattling, bones clattering to the floor, the skull rolling to a stop."""
    seconds = 1.6
    t = t_axis(seconds)
    burst = bone_clicks(rng, t, 0.0, 0.25, 16)
    clatter = bone_clicks(rng, t, 0.35, 0.9, 24, brightness=(900, 3500))
    for at in (0.38, 0.55, 0.62):
        local = np.maximum(t - at, 0)
        clatter += np.sin(2 * np.pi * rng.uniform(70, 110) * local) * envelope(local, 0.002, 0.05) * (t > at) * 0.8
    roll_t = np.maximum(t - 0.9, 0)
    roll_rate = 14 * np.exp(-2.5 * roll_t)
    ticks = np.sin(2 * np.pi * np.cumsum(roll_rate) / RATE) > 0.97
    roll = bandpass(ticks * rng.uniform(-1, 1, t.size), 800, 3000) * (t > 0.9) * envelope(roll_t, 0.0, 0.4) * 3
    sigh = bandpass(rng.uniform(-1, 1, t.size), 300, 1200) * envelope(t, 0.05, 0.25) * 0.25
    return 0.9 * burst + clatter + roll + sigh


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

    for i, variation in enumerate(np.linspace(0, 1, 3)):
        write_wav(OUT / f"Hit_Body_{i + 1}.wav", normalise(body_hit(rng, variation), 0.9))
        write_wav(OUT / f"Hit_Surface_{i + 1}.wav", normalise(surface_hit(rng, variation), 0.75))

    write_wav(OUT / "Reload_Start.wav", normalise(reload_start(rng), 0.7))
    write_wav(OUT / "Reload_End.wav", normalise(reload_end(rng), 0.75))

    for i, variation in enumerate(np.linspace(0, 1, 3)):
        write_wav(OUT / f"Player_Hurt_{i + 1}.wav", normalise(player_hurt(rng, variation), 0.85))
        write_wav(OUT / f"Skeleton_Hurt_{i + 1}.wav", normalise(skeleton_hurt(rng, variation), 0.8))

    write_wav(OUT / "Player_Death.wav", normalise(player_death(rng), 0.9))
    write_wav(OUT / "Skeleton_Death.wav", normalise(skeleton_death(rng), 0.85))

    print(f"Sounds written to {OUT}")


if __name__ == "__main__":
    main()
