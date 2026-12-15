import math
import os
import random
import struct
import wave

# ==============================================================================
# KatanaDungeon v0.2 - Generador de Musica Oscura de Mazmorra y Ambiente de Fuego
# Genera loops perfectamente empalmados (crossfade circular) en Assets/_Project/Audio/:
#   1. bgm_dungeon_combat.wav (16.0 s) - Escala japonesa Hirajoshi en Re menor + taiko
#   2. amb_brazier_fire.wav   (8.0 s)  - Crepitar organico de braseros y fuego bajo
# ==============================================================================

OUT_DIR = r"C:\ProyectosUnity\KatanaDungeon\Assets\_Project\Audio"
SAMPLE_RATE = 44100
os.makedirs(OUT_DIR, exist_ok=True)


def write_wav(filename, samples, peak_target=0.80):
    path = os.path.join(OUT_DIR, filename)
    peak = max((abs(s) for s in samples), default=1.0)
    scale = peak_target / peak if peak > 1e-6 else 1.0
    with wave.open(path, "wb") as wf:
        wf.setnchannels(1)
        wf.setsampwidth(2)
        wf.setframerate(SAMPLE_RATE)
        frames = bytearray()
        for s in samples:
            v = max(-1.0, min(1.0, s * scale))
            frames.extend(struct.pack("<h", int(v * 32767.0)))
        wf.writeframes(bytes(frames))
    print(f"Generated Audio: {path} ({len(samples)/SAMPLE_RATE:.2f}s)")


def make_seamless_loop(raw, loop_samples, xfade_samples):
    """Empalma el final extra sobre el principio para un loop 100% sin clics."""
    out = raw[:loop_samples]
    for i in range(xfade_samples):
        u = i / xfade_samples
        # Equal-power crossfade
        w_start = math.sin(u * math.pi * 0.5)
        w_tail = math.cos(u * math.pi * 0.5)
        tail_idx = loop_samples + i
        if tail_idx < len(raw):
            out[i] = out[i] * w_start + raw[tail_idx] * w_tail
    return out


def gen_dungeon_bgm():
    # 16 segundos exactos a 90 BPM = 24 tiempos (6 compases de 4/4) -> ciclo perfecto!
    loop_sec = 16.0
    xfade_sec = 1.5
    total_sec = loop_sec + xfade_sec
    n = int(SAMPLE_RATE * total_sec)

    # Frecuencias escala Hirajoshi en Re (D2, A2, D3, Eb3, G3, A3, Bb3, D4)
    D2 = 73.42
    A2 = 110.00
    D3 = 146.83
    Eb3 = 155.56
    G3 = 196.00
    A3 = 220.00
    Bb3 = 233.08
    D4 = 293.66

    # Melodia atmosferica tipo koto/campana oscura (tiempo_inicio, freq, amp, decay)
    melody = [
        (0.00,  D4,  0.22, 1.3),
        (1.33,  Bb3, 0.18, 1.4),
        (2.67,  A3,  0.20, 1.2),
        (4.00,  G3,  0.19, 1.5),
        (5.33,  Eb3, 0.21, 1.3),
        (6.67,  D3,  0.24, 1.1),
        (8.00,  A3,  0.22, 1.2),
        (9.33,  Bb3, 0.20, 1.3),
        (10.67, D4,  0.24, 1.2),
        (12.00, A3,  0.19, 1.4),
        (13.33, G3,  0.20, 1.3),
        (14.67, Eb3, 0.21, 1.4),
    ]

    # Pulso taiko grave cada 2 tiempos (1.3333 s) + contratiempo tenso
    beat = 16.0 / 24.0  # 0.66667 s
    taiko_hits = []
    for bar in range(6):
        b0 = bar * 4 * beat
        taiko_hits.append((b0 + 0.0 * beat, 1.00, 62.0))
        taiko_hits.append((b0 + 1.5 * beat, 0.55, 76.0))
        taiko_hits.append((b0 + 2.0 * beat, 0.78, 66.0))
        if bar % 2 == 1:
            taiko_hits.append((b0 + 3.5 * beat, 0.62, 82.0))

    two_pi = 2.0 * math.pi
    raw = [0.0] * n
    rng = random.Random(2026)

    # Pre-evaluar ruido suave para aliento de viento/flauta oscura
    lp_wind = 0.0
    for i in range(n):
        t = i / SAMPLE_RATE
        # 1. Drone grave cinematografico en D2 + A2 con modulacion lenta periodica en 16s
        lfo = 0.5 + 0.5 * math.sin(two_pi * t / 8.0)
        lfo2 = 0.5 + 0.5 * math.cos(two_pi * t / 16.0)
        drone = (
            0.34 * math.sin(two_pi * D2 * t)
            + 0.18 * math.sin(two_pi * D2 * 2.0 * t + 0.3 * math.sin(two_pi * 0.25 * t))
            + 0.16 * math.sin(two_pi * A2 * t) * (0.65 + 0.35 * lfo)
            + 0.08 * math.sin(two_pi * D3 * t) * (0.4 + 0.6 * lfo2)
        )

        # 2. Brisa de cripta muy sutil
        wn = rng.uniform(-1.0, 1.0)
        lp_wind = lp_wind * 0.985 + wn * 0.015
        wind = lp_wind * (0.14 + 0.08 * lfo)

        # 3. Notas oscuras tipo koto/campana japonesa (incluye wrap para la cola)
        mel = 0.0
        for t0, f, amp, dec in melody:
            for shift in (0.0, loop_sec):
                dt = t - (t0 + shift)
                if 0.0 <= dt < 3.0:
                    atk = min(1.0, dt / 0.012)
                    env = atk * math.exp(-dt * dec)
                    tone = (
                        math.sin(two_pi * f * dt)
                        + 0.35 * math.sin(two_pi * f * 2.0 * dt) * math.exp(-dt * 2.5)
                        + 0.14 * math.sin(two_pi * f * 3.01 * dt) * math.exp(-dt * 4.0)
                    )
                    mel += tone * env * amp

        # 4. Percusion Taiko profunda
        drum = 0.0
        for t0, amp, f_base in taiko_hits:
            for shift in (0.0, loop_sec):
                dt = t - (t0 + shift)
                if 0.0 <= dt < 0.55:
                    f_inst = f_base + 55.0 * math.exp(-dt * 26.0)
                    env = math.exp(-dt * 7.8) * min(1.0, dt / 0.005)
                    skin = math.sin(two_pi * f_inst * dt) * env * 0.42 * amp
                    thump = rng.uniform(-1.0, 1.0) * math.exp(-dt * 65.0) * 0.08 * amp
                    drum += skin + thump

        raw[i] = math.tanh((drone + wind + mel + drum) * 0.85)

    looped = make_seamless_loop(raw, int(SAMPLE_RATE * loop_sec), int(SAMPLE_RATE * xfade_sec))
    write_wav("bgm_dungeon_combat.wav", looped, peak_target=0.72)


def gen_brazier_ambience():
    loop_sec = 8.0
    xfade_sec = 0.8
    total_sec = loop_sec + xfade_sec
    n = int(SAMPLE_RATE * total_sec)
    rng = random.Random(777)

    # Generar momentos organicos de chasquido de brasas
    crackles = []
    t_cur = 0.08
    while t_cur < total_sec - 0.1:
        crackles.append((t_cur, rng.uniform(0.25, 0.85), rng.uniform(1400.0, 4200.0)))
        t_cur += rng.uniform(0.06, 0.32)

    raw = [0.0] * n
    lp1 = 0.0
    lp2 = 0.0
    two_pi = 2.0 * math.pi

    # Indice para avanzar eficiente por los chasquidos
    c_idx = 0
    for i in range(n):
        t = i / SAMPLE_RATE
        wn = rng.uniform(-1.0, 1.0)
        # Rugido calido grave de llama
        lp1 = lp1 * 0.978 + wn * 0.022
        lp2 = lp2 * 0.920 + wn * 0.080
        flicker = 0.72 + 0.28 * math.sin(two_pi * 0.875 * t) * math.cos(two_pi * 1.625 * t)
        rumble = (lp1 * 2.4 + lp2 * 0.45) * flicker

        # Chasquidos secos de madera/brasa
        while c_idx < len(crackles) and crackles[c_idx][0] + 0.025 < t:
            c_idx += 1
        pop = 0.0
        for j in range(c_idx, min(c_idx + 4, len(crackles))):
            t0, amp, freq = crackles[j]
            dt = t - t0
            if 0.0 <= dt < 0.022:
                pop += (math.sin(two_pi * freq * dt) + 0.6 * rng.uniform(-1.0, 1.0)) * math.exp(-dt * 260.0) * amp * 0.35

        raw[i] = math.tanh((rumble + pop) * 0.9)

    looped = make_seamless_loop(raw, int(SAMPLE_RATE * loop_sec), int(SAMPLE_RATE * xfade_sec))
    write_wav("amb_brazier_fire.wav", looped, peak_target=0.65)


def main():
    gen_dungeon_bgm()
    gen_brazier_ambience()
    print("Dungeon BGM and Brazier Ambience generated cleanly!")


if __name__ == "__main__":
    main()
