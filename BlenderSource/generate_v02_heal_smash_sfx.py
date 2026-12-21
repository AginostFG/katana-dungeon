import math
import os
import random
import struct
import wave

# ==============================================================================
# KatanaDungeon - SFX de Curacion Bloque 3: Frasco estrellado contra piedra
# Combina:
#   1. Impacto seco contra losa + estallido de fragmentos de cristal (0.00 - 0.22s)
#   2. Rafaga ascendente esmeralda calida y cristalina (0.04 - 0.85s)
# ==============================================================================

OUT_PATH = r"C:\ProyectosUnity\KatanaDungeon\Assets\_Project\Audio\sfx_heal_smash.wav"
SR = 44100
DUR = 0.90
N = int(SR * DUR)

random.seed(42)
samples = [0.0] * N

# 1. Golpe seco contra piedra (sub-thump 140Hz -> 55Hz)
for i in range(int(SR * 0.14)):
    t = i / SR
    freq = 145.0 * math.exp(-t * 28.0) + 52.0
    env = math.exp(-t * 36.0)
    samples[i] += 0.45 * env * math.sin(2.0 * math.pi * freq * t)

# 2. Estallido de cristal rompiendose (transiente ruido agudo + 9 fragmentos tintineantes)
for i in range(int(SR * 0.10)):
    t = i / SR
    env = math.exp(-t * 55.0)
    samples[i] += 0.34 * env * (random.uniform(-1.0, 1.0))

shard_specs = [
    (0.000, 3150.0, 42.0, 0.16),
    (0.008, 4280.0, 48.0, 0.14),
    (0.015, 2680.0, 36.0, 0.15),
    (0.024, 5120.0, 55.0, 0.11),
    (0.036, 3740.0, 44.0, 0.10),
    (0.055, 4690.0, 52.0, 0.08),
    (0.080, 2940.0, 38.0, 0.07),
    (0.110, 5480.0, 58.0, 0.06),
    (0.145, 3890.0, 46.0, 0.05),
]
for delay, f0, decay, amp in shard_specs:
    start_i = int(delay * SR)
    for i in range(start_i, min(N, start_i + int(0.18 * SR))):
        t = (i - start_i) / SR
        env = math.exp(-t * decay)
        s = math.sin(2.0 * math.pi * f0 * t) + 0.45 * math.sin(2.0 * math.pi * (f0 * 1.47) * t)
        samples[i] += amp * env * s

# 3. Rafaga curativa esmeralda ascendente (acorde Mayor9 brillante + shimmer suave)
chord_notes = [
    (0.03, 523.25, 0.14),   # C5
    (0.06, 659.25, 0.13),   # E5
    (0.09, 783.99, 0.12),   # G5
    (0.13, 987.77, 0.10),   # B5
    (0.17, 1174.66, 0.09),  # D6
    (0.22, 1567.98, 0.07),  # G6
]
for delay, freq, amp in chord_notes:
    start_i = int(delay * SR)
    for i in range(start_i, N):
        t = (i - start_i) / SR
        attack = min(1.0, t / 0.045)
        decay = math.exp(-t * 3.6)
        shimmer = 1.0 + 0.12 * math.sin(2.0 * math.pi * 11.0 * t)
        tone = math.sin(2.0 * math.pi * freq * t) + 0.25 * math.sin(2.0 * math.pi * (freq * 2.0) * t)
        samples[i] += amp * attack * decay * shimmer * tone

# 4. Soplo suave de vapor/aura liberada al romperse el frasco
lp = 0.0
for i in range(int(0.02 * SR), int(0.55 * SR)):
    t = (i - int(0.02 * SR)) / SR
    noise = random.uniform(-1.0, 1.0)
    lp = lp * 0.86 + noise * 0.14
    env = min(1.0, t / 0.03) * math.exp(-t * 5.8)
    samples[i] += 0.22 * env * lp

# Normalizar suavemente a -1.2 dB
peak = max(abs(x) for x in samples) or 1.0
scale = 0.87 / peak

os.makedirs(os.path.dirname(OUT_PATH), exist_ok=True)
with wave.open(OUT_PATH, "wb") as wf:
    wf.setnchannels(1)
    wf.setsampwidth(2)
    wf.setframerate(SR)
    frames = bytearray()
    for x in samples:
        v = max(-1.0, min(1.0, x * scale))
        frames.extend(struct.pack("<h", int(v * 32767)))
    wf.writeframes(bytes(frames))

print(f"Generated {OUT_PATH} ({DUR:.2f}s)")
