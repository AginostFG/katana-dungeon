import math
import os
import random
import struct
import wave

# ==============================================================================
# KatanaDungeon v0.2 Bloque 3 - SFX de Destructibles y Recarga de Frasco
#   1. sfx_wood_break.wav    : Barril de madera rompiendose en astillas
#   2. sfx_ceramic_break.wav : Vasija de barro rompiendose en pedazos
#   3. sfx_flask_pickup.wav  : Recoger recarga de Frasco Curativo (+1)
# ==============================================================================

OUT_DIR = r"C:\ProyectosUnity\KatanaDungeon\Assets\_Project\Audio"
SAMPLE_RATE = 44100
os.makedirs(OUT_DIR, exist_ok=True)


def write_wav(filename, samples):
    path = os.path.join(OUT_DIR, filename)
    peak = max((abs(s) for s in samples), default=1.0)
    scale = 0.84 / peak if peak > 1e-6 else 1.0
    with wave.open(path, "wb") as wf:
        wf.setnchannels(1)
        wf.setsampwidth(2)
        wf.setframerate(SAMPLE_RATE)
        frames = bytearray()
        for s in samples:
            v = max(-1.0, min(1.0, s * scale))
            frames.extend(struct.pack("<h", int(v * 32767.0)))
        wf.writeframes(bytes(frames))
    print(f"Generated SFX: {path} ({len(samples)/SAMPLE_RATE:.2f}s)")


def gen_wood_break():
    dur = 0.42
    n = int(SAMPLE_RATE * dur)
    rng = random.Random(401)
    # Varios crujidos secos de astillas + golpe hueco de barril
    cracks = [
        (0.00, 195.0, 0.95, 22.0),
        (0.03, 340.0, 0.72, 34.0),
        (0.07, 260.0, 0.58, 30.0),
        (0.13, 410.0, 0.44, 38.0),
        (0.19, 310.0, 0.30, 40.0),
    ]
    out = []
    two_pi = 2.0 * math.pi
    lp = 0.0
    for i in range(n):
        t = i / SAMPLE_RATE
        wn = rng.uniform(-1.0, 1.0)
        lp = lp * 0.70 + wn * 0.30
        thud = math.sin(two_pi * (75.0 + 95.0 * math.exp(-t * 28.0)) * t) * math.exp(-t * 16.0) * 0.85
        splinter = lp * math.exp(-t * 22.0) * 0.65
        val = thud + splinter
        for t0, f, amp, dec in cracks:
            dt = t - t0
            if dt >= 0.0:
                val += (math.sin(two_pi * f * dt) + 0.5 * rng.uniform(-1.0, 1.0) * math.exp(-dt * 120.0)) * math.exp(-dt * dec) * amp * 0.45
        out.append(math.tanh(val))
    return out


def gen_ceramic_break():
    dur = 0.48
    n = int(SAMPLE_RATE * dur)
    rng = random.Random(402)
    # Cascada de fragmentos ceramicos agudos + impacto inicial
    shards = [
        (0.00, 920.0,  0.90, 26.0),
        (0.02, 1680.0, 0.75, 32.0),
        (0.05, 2420.0, 0.68, 35.0),
        (0.09, 1340.0, 0.55, 34.0),
        (0.14, 2890.0, 0.48, 38.0),
        (0.20, 1980.0, 0.35, 40.0),
        (0.27, 3250.0, 0.25, 44.0),
    ]
    out = []
    two_pi = 2.0 * math.pi
    for i in range(n):
        t = i / SAMPLE_RATE
        snap = rng.uniform(-1.0, 1.0) * math.exp(-t * 95.0) * 0.80
        val = snap
        for t0, f, amp, dec in shards:
            dt = t - t0
            if dt >= 0.0:
                ring = (
                    math.sin(two_pi * f * dt)
                    + 0.45 * math.sin(two_pi * f * 1.47 * dt)
                    + 0.25 * math.sin(two_pi * f * 2.13 * dt)
                ) * math.exp(-dt * dec) * amp * 0.42
                val += ring
        out.append(math.tanh(val * 1.1))
    return out


def gen_flask_pickup():
    dur = 0.48
    n = int(SAMPLE_RATE * dur)
    two_pi = 2.0 * math.pi
    notes = [(0.00, 659.25, 0.45), (0.08, 987.77, 0.50), (0.16, 1318.51, 0.55)]
    out = []
    for i in range(n):
        t = i / SAMPLE_RATE
        val = 0.0
        for t0, f, amp in notes:
            dt = t - t0
            if dt >= 0.0:
                env = min(1.0, dt / 0.01) * math.exp(-dt * 9.5)
                val += (math.sin(two_pi * f * dt) + 0.35 * math.sin(two_pi * f * 2.0 * dt)) * env * amp
        out.append(math.tanh(val))
    return out


def main():
    write_wav("sfx_wood_break.wav", gen_wood_break())
    write_wav("sfx_ceramic_break.wav", gen_ceramic_break())
    write_wav("sfx_flask_pickup.wav", gen_flask_pickup())
    print("All v0.2 Block 3 SFX generated cleanly!")


if __name__ == "__main__":
    main()
