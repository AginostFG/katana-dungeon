import math
import os
import random
import struct
import wave

# ==============================================================================
# KatanaDungeon v0.2 Bloque 4 - 4 Nuevos SFX (Arquero, Desvio de Flecha, Reja y Oleada)
#   1. sfx_bow_shoot.wav     : Disparo seco de cuerda + silbido de flecha
#   2. sfx_arrow_deflect.wav : TING-ZIP metalico agudo al devolver una flecha con Parry
#   3. sfx_gate_chains.wav   : Cadenas y rastrillo de hierro subiendo en la mazmorra
#   4. sfx_wave_horn.wav     : Cuerno / gong grave anunciando nueva oleada
# ==============================================================================

OUT_DIR = r"C:\ProyectosUnity\KatanaDungeon\Assets\_Project\Audio"
SAMPLE_RATE = 44100
os.makedirs(OUT_DIR, exist_ok=True)


def write_wav(filename, samples):
    path = os.path.join(OUT_DIR, filename)
    peak = max((abs(s) for s in samples), default=1.0)
    scale = 0.85 / peak if peak > 1e-6 else 1.0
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


def gen_bow_shoot():
    dur = 0.30
    n = int(SAMPLE_RATE * dur)
    rng = random.Random(501)
    out = []
    two_pi = 2.0 * math.pi
    lp = 0.0
    for i in range(n):
        t = i / SAMPLE_RATE
        # Vibracion elastica de la cuerda (twang)
        f_str = 145.0 + 95.0 * math.exp(-t * 32.0)
        twang = (math.sin(two_pi * f_str * t) + 0.45 * math.sin(two_pi * f_str * 2.02 * t)) * math.exp(-t * 22.0) * 0.72
        # Silbido veloz de flecha cortando el aire
        wn = rng.uniform(-1.0, 1.0)
        lp = lp * 0.55 + wn * 0.45
        zip_air = lp * math.sin(math.pi * min(1.0, t / 0.16)) * math.exp(-t * 11.0) * 0.65
        out.append(math.tanh(twang + zip_air))
    return out


def gen_arrow_deflect():
    # Choque agudo de acero cortando/devolviendo la flecha + silbido de regreso
    dur = 0.52
    n = int(SAMPLE_RATE * dur)
    rng = random.Random(502)
    out = []
    two_pi = 2.0 * math.pi
    for i in range(n):
        t = i / SAMPLE_RATE
        strike = rng.uniform(-1.0, 1.0) * math.exp(-t * 210.0) * 0.95
        ting = (
            0.55 * math.sin(two_pi * 2180.0 * t) * math.exp(-t * 7.0)
            + 0.48 * math.sin(two_pi * 3490.0 * t) * math.exp(-t * 6.2)
            + 0.32 * math.sin(two_pi * 5120.0 * t) * math.exp(-t * 9.5)
        )
        # Silbido ascendente de flecha devuelta a alta velocidad
        zip_back = 0.25 * math.sin(two_pi * (1200.0 + 1800.0 * min(1.0, t / 0.18)) * t) * math.exp(-t * 14.0)
        out.append(math.tanh((strike + ting + zip_back) * 1.1))
    return out


def gen_gate_chains():
    # Reja de hierro pesada subiendo con eslabones de cadena metalica (1.5 s)
    dur = 1.50
    n = int(SAMPLE_RATE * dur)
    rng = random.Random(503)
    links = [(k * 0.085 + rng.uniform(-0.015, 0.015), rng.uniform(700.0, 2200.0), rng.uniform(0.35, 0.75))
             for k in range(16)]
    out = []
    two_pi = 2.0 * math.pi
    lp = 0.0
    for i in range(n):
        t = i / SAMPLE_RATE
        env_master = math.sin(math.pi * min(1.0, t / dur)) ** 0.55
        wn = rng.uniform(-1.0, 1.0)
        lp = lp * 0.88 + wn * 0.12
        grind = (lp * 0.85 + 0.30 * math.sin(two_pi * (58.0 + 12.0 * math.sin(two_pi * 3.5 * t)) * t)) * env_master
        clinks = 0.0
        for t0, f, amp in links:
            dt = t - t0
            if 0.0 <= dt < 0.14:
                clinks += (
                    math.sin(two_pi * f * dt)
                    + 0.55 * math.sin(two_pi * f * 1.63 * dt)
                ) * math.exp(-dt * 34.0) * amp * 0.42
        out.append(math.tanh((grind + clinks) * 0.95))
    return out


def gen_wave_horn():
    # Gong / cuerno samurai grave anunciando una nueva oleada (1.4 s)
    dur = 1.40
    n = int(SAMPLE_RATE * dur)
    out = []
    two_pi = 2.0 * math.pi
    modes = [
        (110.0, 0.65, 2.2),
        (164.8, 0.42, 2.6),
        (220.0, 0.36, 2.8),
        (311.1, 0.25, 3.4),
        (466.2, 0.18, 4.2),
    ]
    for i in range(n):
        t = i / SAMPLE_RATE
        atk = min(1.0, t / 0.08)
        val = 0.0
        for f, amp, dec in modes:
            shimmer = 1.0 + 0.05 * math.sin(two_pi * 6.5 * t)
            val += amp * math.sin(two_pi * f * t) * math.exp(-t * dec) * shimmer
        out.append(math.tanh(val * atk * 1.1))
    return out


def main():
    write_wav("sfx_bow_shoot.wav", gen_bow_shoot())
    write_wav("sfx_arrow_deflect.wav", gen_arrow_deflect())
    write_wav("sfx_gate_chains.wav", gen_gate_chains())
    write_wav("sfx_wave_horn.wav", gen_wave_horn())
    print("All v0.2 Block 4 SFX generated cleanly!")


if __name__ == "__main__":
    main()
