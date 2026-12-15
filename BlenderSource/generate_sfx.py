import math
import os
import random
import struct
import wave

# ==============================================================================
# KatanaDungeon - Generador Procedural de SFX de Combate (Paso 8: Game Feel)
# Genera 9 archivos .wav (44.1 kHz, 16-bit mono) directo en Assets/_Project/Audio/
# Sin dependencias externas: usa solo math, random, struct y wave de Python.
# ==============================================================================

OUT_DIR = r"C:\ProyectosUnity\KatanaDungeon\Assets\_Project\Audio"
SAMPLE_RATE = 44100
os.makedirs(OUT_DIR, exist_ok=True)


def write_wav(filename, samples):
    path = os.path.join(OUT_DIR, filename)
    # Normalizar con headroom limpio (-1.5 dB ~ 0.85) para evitar clipping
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


def biquad_bandpass_sweep(noise, freq_fn, q=2.2):
    """Filtro paso-banda variante en el tiempo para whooshes organicos y limpios."""
    out = [0.0] * len(noise)
    x1 = x2 = y1 = y2 = 0.0
    two_pi = 2.0 * math.pi
    for i, x0 in enumerate(noise):
        t = i / SAMPLE_RATE
        f0 = max(60.0, min(SAMPLE_RATE * 0.45, freq_fn(t)))
        w0 = two_pi * f0 / SAMPLE_RATE
        cos_w = math.cos(w0)
        sin_w = math.sin(w0)
        alpha = sin_w / (2.0 * q)
        b0 = alpha
        b1 = 0.0
        b2 = -alpha
        a0 = 1.0 + alpha
        a1 = -2.0 * cos_w
        a2 = 1.0 - alpha
        y0 = (b0 * x0 + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2) / a0
        x2, x1 = x1, x0
        y2, y1 = y1, y0
        out[i] = y0
    return out


def gen_katana_whoosh(duration=0.22, f_start=380.0, f_peak=2100.0, f_end=460.0, seed=11):
    rng = random.Random(seed)
    n = int(SAMPLE_RATE * duration)
    noise = [rng.uniform(-1.0, 1.0) for _ in range(n)]

    def freq(t):
        u = t / duration
        if u < 0.35:
            return f_start + (f_peak - f_start) * (u / 0.35)
        return f_peak + (f_end - f_peak) * ((u - 0.35) / 0.65)

    filtered = biquad_bandpass_sweep(noise, freq, q=1.8)
    samples = []
    for i, s in enumerate(filtered):
        u = i / n
        env = math.sin(math.pi * (u ** 0.72)) ** 1.4
        # Sutil silbido de filo metalico
        whistle = 0.08 * math.sin(2.0 * math.pi * (950.0 + 700.0 * math.sin(math.pi * u)) * (i / SAMPLE_RATE)) * env
        samples.append(s * env + whistle)
    return samples


def gen_riposte_whoosh():
    # Corte de contraataque mas dramatico, veloz y con brillo de acero
    base = gen_katana_whoosh(duration=0.28, f_start=260.0, f_peak=2900.0, f_end=520.0, seed=22)
    n = len(base)
    out = []
    for i, s in enumerate(base):
        t = i / SAMPLE_RATE
        u = i / n
        env = math.exp(-t * 10.0) * min(1.0, t / 0.012)
        steel = (
            0.22 * math.sin(2.0 * math.pi * 1680.0 * t)
            + 0.14 * math.sin(2.0 * math.pi * 3190.0 * t)
        ) * env
        sub = 0.25 * math.sin(2.0 * math.pi * (140.0 - 65.0 * u) * t) * math.sin(math.pi * u)
        out.append(s + steel + sub)
    return out


def gen_hit_slash(duration=0.24, seed=33):
    rng = random.Random(seed)
    n = int(SAMPLE_RATE * duration)
    out = []
    lp = 0.0
    for i in range(n):
        t = i / SAMPLE_RATE
        # 1. Transitorio de corte seco (primeros 18 ms)
        crisp = rng.uniform(-1.0, 1.0) * math.exp(-t * 95.0) * 0.85
        # 2. Golpe de cuerpo (pitch drop rapido 180 -> 52 Hz)
        freq = 52.0 + 130.0 * math.exp(-t * 36.0)
        body = math.sin(2.0 * math.pi * freq * t) * math.exp(-t * 24.0) * 0.95
        # 3. Mordida metalica breve
        bite = (
            0.28 * math.sin(2.0 * math.pi * 1320.0 * t)
            + 0.18 * math.sin(2.0 * math.pi * 2410.0 * t)
        ) * math.exp(-t * 42.0)
        # 4. Textura de impacto filtrada
        wn = rng.uniform(-1.0, 1.0)
        lp = lp * 0.72 + wn * 0.28
        thwack = lp * math.exp(-t * 28.0) * 0.45
        out.append(crisp + body + bite + thwack)
    return out


def gen_hit_heavy(duration=0.38, seed=44):
    # Impacto pesado para patada final del combo y Contraataque Critico
    rng = random.Random(seed)
    n = int(SAMPLE_RATE * duration)
    out = []
    lp = 0.0
    phase = 0.0
    for i in range(n):
        t = i / SAMPLE_RATE
        freq = 38.0 + 145.0 * math.exp(-t * 22.0)
        phase += 2.0 * math.pi * freq / SAMPLE_RATE
        sub = math.tanh(math.sin(phase) * 1.8) * math.exp(-t * 11.5) * 1.15
        snap = rng.uniform(-1.0, 1.0) * math.exp(-t * 85.0) * 0.95
        ring = (
            0.32 * math.sin(2.0 * math.pi * 980.0 * t)
            + 0.22 * math.sin(2.0 * math.pi * 2040.0 * t)
            + 0.14 * math.sin(2.0 * math.pi * 3610.0 * t)
        ) * math.exp(-t * 14.0)
        wn = rng.uniform(-1.0, 1.0)
        lp = lp * 0.80 + wn * 0.20
        crunch = lp * math.exp(-t * 18.0) * 0.50
        out.append(sub + snap + ring + crunch)
    return out


def gen_parry_clang(duration=0.72, seed=55):
    # ICONICO CLANG METALICO DE PARRY (estilo Sekiro): choque agudo + modos inharmonicos de katana + brillo largo
    rng = random.Random(seed)
    n = int(SAMPLE_RATE * duration)
    # Modos inharmonicos de acero templado (frecuencia Hz, amplitud, tasa de decaimiento)
    modes = [
        (890.0,  0.34, 9.5),
        (1465.0, 0.58, 6.2),
        (2310.0, 0.52, 5.4),
        (3185.0, 0.42, 6.8),
        (4420.0, 0.30, 8.5),
        (5890.0, 0.20, 11.5),
        (7620.0, 0.12, 16.0),
    ]
    out = []
    phase_sub = 0.0
    for i in range(n):
        t = i / SAMPLE_RATE
        # Ataque instantaneo de metal contra metal (primeros 8 ms)
        strike = rng.uniform(-1.0, 1.0) * math.exp(-t * 190.0) * 1.10
        # Resonancia metalica con ligero batido (shimmer)
        metallic = 0.0
        for freq, amp, decay in modes:
            shimmer = 1.0 + 0.04 * math.sin(2.0 * math.pi * 24.0 * t)
            metallic += amp * math.sin(2.0 * math.pi * freq * t) * math.exp(-t * decay) * shimmer
        # Golpe seco grave de transmision al brazo
        f_sub = 75.0 + 180.0 * math.exp(-t * 48.0)
        phase_sub += 2.0 * math.pi * f_sub / SAMPLE_RATE
        punch = math.sin(phase_sub) * math.exp(-t * 32.0) * 0.55
        # Saturacion suave en el impacto inicial para dar presencia
        sample = math.tanh((strike + metallic + punch) * 1.15)
        out.append(sample)
    return out


def gen_parry_stance(duration=0.16, seed=66):
    # Destello metalico sutil y rapido al levantar la katana con Clic Derecho
    rng = random.Random(seed)
    n = int(SAMPLE_RATE * duration)
    noise = [rng.uniform(-1.0, 1.0) for _ in range(n)]
    filtered = biquad_bandpass_sweep(noise, lambda t: 1600.0 + 2200.0 * (t / duration), q=3.5)
    out = []
    for i, s in enumerate(filtered):
        t = i / SAMPLE_RATE
        u = i / n
        env = math.sin(math.pi * u) ** 1.1 * math.exp(-t * 10.0)
        shing = (
            0.22 * math.sin(2.0 * math.pi * 2650.0 * t)
            + 0.14 * math.sin(2.0 * math.pi * 4180.0 * t)
        ) * math.exp(-t * 22.0)
        out.append(s * env * 0.8 + shing)
    return out


def gen_dash_whoosh(duration=0.20, seed=77):
    rng = random.Random(seed)
    n = int(SAMPLE_RATE * duration)
    noise = [rng.uniform(-1.0, 1.0) for _ in range(n)]
    filtered = biquad_bandpass_sweep(noise, lambda t: 920.0 - 520.0 * (t / duration), q=1.2)
    out = []
    for i, s in enumerate(filtered):
        u = i / n
        env = math.sin(math.pi * (u ** 0.6)) ** 1.3
        out.append(s * env)
    return out


def gen_player_hurt(duration=0.28, seed=88):
    rng = random.Random(seed)
    n = int(SAMPLE_RATE * duration)
    out = []
    phase = 0.0
    lp = 0.0
    for i in range(n):
        t = i / SAMPLE_RATE
        freq = 48.0 + 110.0 * math.exp(-t * 25.0)
        phase += 2.0 * math.pi * freq / SAMPLE_RATE
        thud = math.tanh(math.sin(phase) * 2.1) * math.exp(-t * 14.0) * 1.0
        wn = rng.uniform(-1.0, 1.0)
        lp = lp * 0.78 + wn * 0.22
        grit = lp * math.exp(-t * 26.0) * 0.55
        out.append(thud + grit)
    return out


def gen_enemy_death(duration=0.62, seed=99):
    # Caida de esqueleto: golpe grave de armadura + 4 chasquidos secos de huesos en cascada
    rng = random.Random(seed)
    n = int(SAMPLE_RATE * duration)
    out = [0.0] * n
    clacks = [
        (0.00, 420.0, 0.85, 22.0),
        (0.08, 690.0, 0.65, 28.0),
        (0.17, 540.0, 0.55, 26.0),
        (0.28, 780.0, 0.42, 32.0),
        (0.39, 490.0, 0.30, 30.0),
    ]
    for i in range(n):
        t = i / SAMPLE_RATE
        # Golpe inicial de armadura / colapso
        body = math.sin(2.0 * math.pi * (85.0 * math.exp(-t * 8.0) + 40.0) * t) * math.exp(-t * 9.0) * 0.65
        val = body
        for t0, f, amp, dec in clacks:
            if t >= t0:
                dt = t - t0
                click = (
                    math.sin(2.0 * math.pi * f * dt)
                    + 0.45 * math.sin(2.0 * math.pi * f * 1.73 * dt)
                    + 0.35 * rng.uniform(-1.0, 1.0) * math.exp(-dt * 95.0)
                ) * math.exp(-dt * dec) * amp
                val += click
        out[i] = math.tanh(val)
    return out


def main():
    write_wav("sfx_katana_whoosh.wav", gen_katana_whoosh())
    write_wav("sfx_riposte_whoosh.wav", gen_riposte_whoosh())
    write_wav("sfx_hit_slash.wav", gen_hit_slash())
    write_wav("sfx_hit_heavy.wav", gen_hit_heavy())
    write_wav("sfx_parry_clang.wav", gen_parry_clang())
    write_wav("sfx_parry_stance.wav", gen_parry_stance())
    write_wav("sfx_dash_whoosh.wav", gen_dash_whoosh())
    write_wav("sfx_player_hurt.wav", gen_player_hurt())
    write_wav("sfx_enemy_death.wav", gen_enemy_death())
    print("All 9 combat SFX generated cleanly!")


if __name__ == "__main__":
    main()
