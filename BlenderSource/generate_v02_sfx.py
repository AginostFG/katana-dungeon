import math
import os
import random
import struct
import wave

# ==============================================================================
# KatanaDungeon v0.2 Bloque 2 - 3 Nuevos SFX de Combate Avanzado
#   1. sfx_unparryable_warn.wav : Alerta dramatica estilo Sekiro (ataque rojo)
#   2. sfx_posture_break.wav    : Ruptura de postura metalica + boom grave
#   3. sfx_heal_flask.wav       : Curacion con frasco (chime cristalino + alivio)
# ==============================================================================

OUT_DIR = r"C:\ProyectosUnity\KatanaDungeon\Assets\_Project\Audio"
SAMPLE_RATE = 44100
os.makedirs(OUT_DIR, exist_ok=True)


def write_wav(filename, samples):
    path = os.path.join(OUT_DIR, filename)
    peak = max((abs(s) for s in samples), default=1.0)
    scale = 0.86 / peak if peak > 1e-6 else 1.0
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


def gen_unparryable_warn():
    # Alerta tensa estilo Sekiro Perilous: rasgueo disonante agudo + pulso grave de peligro
    dur = 0.56
    n = int(SAMPLE_RATE * dur)
    rng = random.Random(301)
    out = []
    two_pi = 2.0 * math.pi
    for i in range(n):
        t = i / SAMPLE_RATE
        atk = min(1.0, t / 0.015)
        env = atk * math.exp(-t * 5.2)
        # Intervalo disonante (tritono + segunda menor) con vibrato tenso
        vib = 1.0 + 0.018 * math.sin(two_pi * 22.0 * t)
        siren = (
            0.48 * math.sin(two_pi * 620.0 * vib * t)
            + 0.42 * math.sin(two_pi * 658.0 * vib * t)
            + 0.34 * math.sin(two_pi * 880.0 * t)
            + 0.25 * math.sin(two_pi * 1790.0 * t) * math.exp(-t * 8.0)
        ) * env
        # Golpe seco de advertencia
        sub = 0.50 * math.sin(two_pi * (95.0 + 90.0 * math.exp(-t * 25.0)) * t) * math.exp(-t * 10.0)
        hiss = rng.uniform(-1.0, 1.0) * math.exp(-t * 28.0) * 0.25
        out.append(math.tanh((siren + sub + hiss) * 1.15))
    return out


def gen_posture_break():
    # Estallido profundo de ruptura de guardia: sub-drop + crujido de hierro + timbre dorado
    dur = 0.68
    n = int(SAMPLE_RATE * dur)
    rng = random.Random(302)
    out = []
    two_pi = 2.0 * math.pi
    phase = 0.0
    for i in range(n):
        t = i / SAMPLE_RATE
        f_sub = 36.0 + 160.0 * math.exp(-t * 14.0)
        phase += two_pi * f_sub / SAMPLE_RATE
        boom = math.tanh(math.sin(phase) * 2.0) * math.exp(-t * 6.5) * 1.05
        crack = rng.uniform(-1.0, 1.0) * math.exp(-t * 48.0) * 0.85
        # Acorde metalico brillante de apertura de contraataque
        chime = (
            0.38 * math.sin(two_pi * 587.33 * t)
            + 0.30 * math.sin(two_pi * 880.00 * t)
            + 0.24 * math.sin(two_pi * 1174.66 * t)
            + 0.18 * math.sin(two_pi * 2349.32 * t) * math.exp(-t * 7.0)
        ) * math.exp(-t * 4.8) * min(1.0, t / 0.006)
        out.append(math.tanh((boom + crack + chime) * 1.05))
    return out


def gen_heal_flask():
    # Sonido calido y cristalino de curacion (arpegio ascendente suave + brillo de elixir)
    dur = 0.64
    n = int(SAMPLE_RATE * dur)
    rng = random.Random(303)
    notes = [
        (0.00, 523.25, 0.32),  # C5
        (0.07, 659.25, 0.36),  # E5
        (0.14, 783.99, 0.40),  # G5
        (0.22, 1046.5, 0.44),  # C6
    ]
    out = []
    two_pi = 2.0 * math.pi
    lp = 0.0
    for i in range(n):
        t = i / SAMPLE_RATE
        wn = rng.uniform(-1.0, 1.0)
        lp = lp * 0.90 + wn * 0.10
        swirl = lp * math.sin(math.pi * min(1.0, t / 0.35)) * 0.35
        chimes = 0.0
        for t0, f, amp in notes:
            dt = t - t0
            if dt >= 0.0:
                atk = min(1.0, dt / 0.015)
                env = atk * math.exp(-dt * 6.5)
                chimes += (math.sin(two_pi * f * dt) + 0.3 * math.sin(two_pi * f * 2.0 * dt)) * env * amp
        out.append(math.tanh((swirl + chimes) * 1.1))
    return out


def main():
    write_wav("sfx_unparryable_warn.wav", gen_unparryable_warn())
    write_wav("sfx_posture_break.wav", gen_posture_break())
    write_wav("sfx_heal_flask.wav", gen_heal_flask())
    print("All v0.2 Block 2 SFX generated cleanly!")


if __name__ == "__main__":
    main()
