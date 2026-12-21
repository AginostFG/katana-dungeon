import math
import os
import sys
import bpy
from mathutils import Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

import katana_anim_rig as rig

# ==============================================================================
# KatanaDungeon - Lavado de Cara Kinestesico: BLOQUE 1 (Combate Core Jugador)
# Crea 8 animaciones organicas a medida en Blender (30 FPS, IK pies + brazos + mirada):
#   1. Katana_Idle          (72 f, loop) : Chudan-no-kamae vivo con respiracion y micro-peso
#   2. Katana_Parry_Raise   (24 f)       : Barrido diagonal explosivo (no espada quieta!)
#   3. Katana_Parry_Deflect (18 f)       : Choque/empuje seco al acertar Parry -> enlace Riposte
#   4. Katana_Slash_1       (30 f)       : Kesagiri diagonal descendente -> termina bajo-izq
#   5. Katana_Slash_2       (32 f)       : Gyaku-kesa ascendente desde bajo-izq -> termina alto-der
#   6. Katana_Slash_3       (38 f)       : Yoko-giri remate horizontal amplio con giro de cadera
#   7. Katana_Riposte       (30 f)       : Estocada rapida + corte de salida post-Parry
#   8. Katana_HitReact      (16 f)       : Sacudida defensiva breve sin congelar piernas
# ==============================================================================

BLEND_OUT = os.path.join(rig.PROJECT_ROOT, "BlenderSource", "Player_Block1_Combat.blend")
PREVIEW_DIR = os.path.join(
    r"C:\Users\Santiago Pestana\.gemini\antigravity\brain\b67b0166-daa3-4f06-b541-68797d40bd10",
    "previews",
    "block1_anims",
)
os.makedirs(PREVIEW_DIR, exist_ok=True)
os.makedirs(rig.CUSTOM_ANIM_DIR, exist_ok=True)


# ------------------------------------------------------------------------------
# BIBLIOTECA DE POSES CLAVE (COMPARTIDAS ENTRE CLIPS PARA ENLACE DE COMBO 100% FLUIDO!)
# Convencion mundo Blender para Player_Hero_Rigged:
#   -Y = adelante (hacia el enemigo)
#   -X = derecha del heroe (donde va la camara al hombro)
#   +X = izquierda del heroe
#   +Z = arriba (pies planos en ankle Z = 0.102)
# ------------------------------------------------------------------------------

POSE_CHUDAN = {
    "hip_pos": (0.01, 0.01, 0.815),
    "hip_rot": (7.0, -14.0, 0.0),
    "spine_rot": (14.0, 12.0, 2.0),
    "left_foot": (0.17, -0.18, 0.102, 10.0),
    "right_foot": (-0.20, 0.19, 0.102, -30.0),
    "rh_pos": (-0.11, -0.37, 1.03),
    "rh_pole": (-0.46, -0.02, 0.88),
    "blade_dir": (-0.24, -0.84, 0.49),
    "blade_edge": (-0.12, -0.98, 0.15),
    "lh_pole": (0.38, -0.08, 0.88),
    "left_grip_offset": -0.095,
    "head_pitch": -5.0,
    "head_roll": 1.0,
}

# --- ENLACE 1 -> 2 (Fin bajo-izquierda de Slash 1 == Inicio exacto de Slash 2!) ---
POSE_LINK_A1_TO_A2 = {
    "hip_pos": (0.03, -0.08, 0.765),
    "hip_rot": (11.0, 28.0, -3.0),
    "spine_rot": (18.0, 18.0, -4.0),
    "left_foot": (0.19, 0.10, 0.102, 22.0),
    "right_foot": (-0.19, -0.22, 0.102, -12.0),
    "rh_pos": (0.28, -0.34, 0.89),
    "rh_pole": (-0.28, -0.26, 0.84),
    "blade_dir": (0.64, -0.62, -0.45),
    "blade_edge": (0.35, -0.75, -0.55),
    "lh_pole": (0.50, -0.02, 0.86),
    "left_grip_offset": -0.092,
    "head_pitch": -4.0,
    "head_roll": -4.0,
}

# --- ENLACE 2 -> 3 (Fin alto-derecha de Slash 2 == Inicio exacto de Slash 3!) ---
POSE_LINK_A2_TO_A3 = {
    "hip_pos": (-0.04, -0.06, 0.785),
    "hip_rot": (9.0, -28.0, 3.0),
    "spine_rot": (13.0, -18.0, 5.0),
    "left_foot": (0.20, -0.26, 0.102, 12.0),
    "right_foot": (-0.22, 0.14, 0.102, -34.0),
    "rh_pos": (-0.33, -0.32, 1.46),
    "rh_pole": (-0.56, -0.08, 1.12),
    "blade_dir": (-0.62, -0.28, 0.73),
    "blade_edge": (-0.30, -0.80, 0.50),
    "lh_pole": (0.34, -0.34, 1.12),
    "left_grip_offset": -0.092,
    "head_pitch": -4.0,
    "head_roll": 4.0,
}

# --- ENLACE DEFLECT -> RIPOSTE (Fin de Parry Deflect == Arranque letal de Riposte!) ---
POSE_DEFLECT_RIPOSTE_READY = {
    "hip_pos": (-0.03, -0.04, 0.770),
    "hip_rot": (12.0, -22.0, 2.0),
    "spine_rot": (18.0, -12.0, 3.0),
    "left_foot": (0.19, -0.24, 0.102, 8.0),
    "right_foot": (-0.22, 0.18, 0.102, -32.0),
    "rh_pos": (-0.23, -0.24, 0.96),
    "rh_pole": (-0.50, 0.12, 0.92),
    "blade_dir": (-0.26, -0.94, 0.22),
    "blade_edge": (-0.2, -0.95, 0.2),
    "lh_pole": (0.34, -0.18, 0.88),
    "left_grip_offset": -0.095,
    "head_pitch": -6.0,
    "head_roll": 2.0,
}


# ------------------------------------------------------------------------------
# 1. KATANA IDLE (Chudan-no-kamae organico con respiracion y micro-peso, 72f loop)
# ------------------------------------------------------------------------------
def build_katana_idle(arm):
    total_frames = 72
    scene = bpy.context.scene
    scene.render.fps = 30
    scene.frame_start = 1
    scene.frame_end = total_frames

    if arm.animation_data is None:
        arm.animation_data_create()
    action = bpy.data.actions.new(name="Katana_Idle")
    arm.animation_data.action = action

    for f in range(1, total_frames + 1):
        # Ciclo perfecto: f=1 y f=72 son continuos (angulo 0..2pi)
        ang = 2.0 * math.pi * (f - 1) / float(total_frames)
        breath = math.sin(ang)                   # Respiracion principal (2.4 s)
        breath_lag = math.sin(ang - 0.65)        # Desfase organico en brazos y codos (+37°)
        weight_sway = math.sin(ang + 0.40)       # Micro-transferencia de peso entre pies
        tip_drift = math.sin(2.0 * ang - 0.35)   # Micro-equilibrio vivo en la punta de la hoja

        pose = dict(POSE_CHUDAN)
        pose["hip_pos"] = (
            POSE_CHUDAN["hip_pos"][0] + 0.012 * weight_sway,
            POSE_CHUDAN["hip_pos"][1] - 0.006 * breath,
            POSE_CHUDAN["hip_pos"][2] + 0.009 * breath,
        )
        pose["hip_rot"] = (
            POSE_CHUDAN["hip_rot"][0] - 0.8 * breath,
            POSE_CHUDAN["hip_rot"][1] + 1.4 * weight_sway,
            0.7 * weight_sway,
        )
        pose["spine_rot"] = (
            POSE_CHUDAN["spine_rot"][0] - 2.4 * breath,
            POSE_CHUDAN["spine_rot"][1] - 1.2 * weight_sway,
            POSE_CHUDAN["spine_rot"][2] - 0.8 * weight_sway,
        )
        pose["rh_pos"] = (
            POSE_CHUDAN["rh_pos"][0] + 0.010 * weight_sway,
            POSE_CHUDAN["rh_pos"][1] - 0.008 * breath_lag,
            POSE_CHUDAN["rh_pos"][2] + 0.014 * breath_lag,
        )
        pose["rh_pole"] = (
            POSE_CHUDAN["rh_pole"][0] - 0.014 * breath_lag,
            POSE_CHUDAN["rh_pole"][1],
            POSE_CHUDAN["rh_pole"][2] + 0.018 * breath_lag,
        )
        pose["lh_pole"] = (
            POSE_CHUDAN["lh_pole"][0] + 0.014 * breath_lag,
            POSE_CHUDAN["lh_pole"][1],
            POSE_CHUDAN["lh_pole"][2] + 0.018 * breath_lag,
        )
        pose["blade_dir"] = (
            POSE_CHUDAN["blade_dir"][0] + 0.025 * tip_drift,
            POSE_CHUDAN["blade_dir"][1],
            POSE_CHUDAN["blade_dir"][2] + 0.032 * breath_lag,
        )
        pose["head_pitch"] = POSE_CHUDAN["head_pitch"] + 1.2 * breath

        scene.frame_set(f)
        rig.apply_fullbody_pose(arm, pose)
        rig.keyframe_all_bones(arm, f)

    return action, total_frames


# ------------------------------------------------------------------------------
# 2. PARRY ACTIVO: BARRIDO DIAGONAL EXPLOSIVO (24 frames)
# ------------------------------------------------------------------------------
def build_parry_raise(arm):
    pose_coil = {
        "hip_pos": (-0.02, 0.01, 0.785),
        "hip_rot": (10.0, -20.0, 2.0),
        "spine_rot": (16.0, -4.0, 2.0),
        "left_foot": (0.17, -0.18, 0.102, 10.0),
        "right_foot": (-0.21, 0.20, 0.102, -32.0),
        "rh_pos": (-0.18, -0.31, 0.94),
        "rh_pole": (-0.48, 0.05, 0.86),
        "blade_dir": (-0.42, -0.82, 0.38),
        "blade_edge": (-0.2, -0.95, 0.2),
        "lh_pole": (0.36, -0.10, 0.84),
        "left_grip_offset": -0.095,
        "head_pitch": -7.0,
        "head_roll": 2.0,
    }

    # SNAP DE BARRIDO DIAGONAL ACTIVO: sube y cruza la katana frente al pecho con giro seco de cadera!
    pose_snap = {
        "hip_pos": (0.02, -0.06, 0.775),
        "hip_rot": (10.0, 18.0, -2.0),
        "spine_rot": (16.0, 8.0, -3.0),
        "left_foot": (0.19, -0.27, 0.102, 6.0),
        "right_foot": (-0.22, 0.19, 0.102, -34.0),
        "rh_pos": (0.14, -0.47, 1.27),
        "rh_pole": (-0.34, -0.24, 0.94),
        "blade_dir": (-0.80, -0.22, 0.56),
        "blade_edge": (0.0, -0.98, 0.22),
        "lh_pole": (0.48, -0.16, 1.00),
        "left_grip_offset": -0.090,
        "head_pitch": -8.0,
        "head_roll": -3.0,
    }

    # Pequeño rebote tenso (overshoot settle) que mantiene viva la guardia durante la ventana de 0.28s
    pose_settle = {
        "hip_pos": (0.01, -0.04, 0.788),
        "hip_rot": (9.0, 13.0, -1.0),
        "spine_rot": (15.0, 5.0, -2.0),
        "left_foot": (0.19, -0.26, 0.102, 7.0),
        "right_foot": (-0.22, 0.19, 0.102, -33.0),
        "rh_pos": (0.10, -0.44, 1.22),
        "rh_pole": (-0.36, -0.20, 0.92),
        "blade_dir": (-0.75, -0.24, 0.62),
        "blade_edge": (0.0, -0.98, 0.24),
        "lh_pole": (0.46, -0.14, 0.96),
        "left_grip_offset": -0.090,
        "head_pitch": -7.0,
        "head_roll": -2.0,
    }

    segments = [
        (1,  2,  POSE_CHUDAN, pose_coil,   "ease_out", (0.0, 0.0, -0.02),  0.0,  0.0,  0.0),
        (2,  5,  pose_coil,   pose_snap,   "snap",     (0.0, -0.11, 0.06), 0.14, 0.05, 0.0),
        (5,  9,  pose_snap,   pose_settle, "ease_out", (0.0, 0.0, 0.0),    0.0,  0.0,  0.0),
        (9,  14, pose_settle, pose_settle, "smooth",   (0.0, -0.01, 0.01), 0.0,  0.0,  0.0),
        (14, 24, pose_settle, POSE_CHUDAN, "smoother", (0.0, 0.0, 0.0),    0.0,  0.03, 0.0),
    ]
    return rig.bake_segment_sequence(arm, "Katana_Parry_Raise", segments, 24), 24


# ------------------------------------------------------------------------------
# 3. PARRY DEFLECT: REACCION DE CHOQUE Y DESVIO SECO AL ACERTAR (18 frames)
# ------------------------------------------------------------------------------
def build_parry_deflect(arm):
    # F1: Absorcion seca del impacto de acero (rodillas bajan 5cm, manos ceden hacia el pecho)
    pose_brace = {
        "hip_pos": (0.03, 0.02, 0.755),
        "hip_rot": (12.0, 16.0, -4.0),
        "spine_rot": (12.0, 10.0, -5.0),
        "left_foot": (0.20, -0.25, 0.102, 6.0),
        "right_foot": (-0.23, 0.21, 0.102, -35.0),
        "rh_pos": (0.14, -0.35, 1.18),
        "rh_pole": (-0.34, -0.10, 0.90),
        "blade_dir": (-0.70, -0.12, 0.70),
        "blade_edge": (0.0, -0.96, 0.28),
        "lh_pole": (0.48, -0.04, 0.96),
        "left_grip_offset": -0.090,
        "head_pitch": -4.0,
        "head_roll": -6.0,
    }

    # F5: EMPUJE/DESVIO VIOLENTO HACIA AFUERA-DERECHA (arroja el arma enemiga abriendo su pecho!)
    pose_shove = {
        "hip_pos": (-0.04, -0.07, 0.775),
        "hip_rot": (11.0, -24.0, 3.0),
        "spine_rot": (19.0, -16.0, 4.0),
        "left_foot": (0.19, -0.26, 0.102, 8.0),
        "right_foot": (-0.22, 0.18, 0.102, -32.0),
        "rh_pos": (-0.28, -0.45, 1.18),
        "rh_pole": (-0.54, -0.08, 0.94),
        "blade_dir": (-0.74, -0.58, 0.34),
        "blade_edge": (-0.4, -0.9, 0.15),
        "lh_pole": (0.26, -0.26, 0.94),
        "left_grip_offset": -0.092,
        "head_pitch": -7.0,
        "head_roll": 3.0,
    }

    segments = [
        (1,  5,  pose_brace,                 pose_shove,                 "snap",     (0.02, -0.13, 0.07), 0.15, 0.0, 0.0),
        (5,  9,  pose_shove,                 POSE_DEFLECT_RIPOSTE_READY, "ease_out", (0.0, 0.0, -0.02),   0.0,  0.0, 0.0),
        (9,  12, POSE_DEFLECT_RIPOSTE_READY, POSE_DEFLECT_RIPOSTE_READY, "smooth",   (0.0, 0.0, 0.008),   0.0,  0.0, 0.0),
        (12, 18, POSE_DEFLECT_RIPOSTE_READY, POSE_CHUDAN,                "smoother", (0.0, 0.0, 0.0),     0.0,  0.03, 0.0),
    ]
    return rig.bake_segment_sequence(arm, "Katana_Parry_Deflect", segments, 18), 18


# ------------------------------------------------------------------------------
# 4. COMBO GOLPE 1: KESAGIRI DIAGONAL DESCENDENTE (30 frames, impacto @ 0.17s!)
# ------------------------------------------------------------------------------
def build_slash_1(arm):
    # F5: Anticipacion breve y tensa arriba-derecha (rostro 100% libre y silueta clara desde OTS!)
    pose_windup = {
        "hip_pos": (-0.03, 0.03, 0.800),
        "hip_rot": (6.0, -26.0, 3.0),
        "spine_rot": (8.0, -18.0, 5.0),
        "left_foot": (0.17, -0.18, 0.102, 12.0),
        "right_foot": (-0.21, 0.22, 0.102, -34.0),
        "rh_pos": (-0.31, -0.30, 1.50),
        "rh_pole": (-0.56, -0.06, 1.16),
        "blade_dir": (-0.34, 0.34, 0.88),
        "blade_edge": (-0.2, -0.9, 0.4),
        "lh_pole": (0.34, -0.34, 1.16),
        "left_grip_offset": -0.092,
        "head_pitch": -3.0,
        "head_roll": 4.0,
    }

    # F7: APICE DEL CORTE (extension frontal-diagonal amplia -> hoja visible desde atras y gran estela!)
    pose_mid_arc = {
        "hip_pos": (0.00, -0.05, 0.775),
        "hip_rot": (12.0, 8.0, 0.0),
        "spine_rot": (18.0, 6.0, -1.0),
        "left_foot": (0.18, -0.04, 0.102, 16.0),
        "right_foot": (-0.20, -0.08, 0.155, -20.0),  # Pie derecho dando paso firme hacia adelante!
        "rh_pos": (-0.06, -0.54, 1.13),
        "rh_pole": (-0.44, -0.22, 0.94),
        "blade_dir": (-0.42, -0.90, 0.14),
        "blade_edge": (0.45, -0.70, -0.55),
        "lh_pole": (0.40, -0.24, 0.96),
        "left_grip_offset": -0.092,
        "head_pitch": -6.0,
        "head_roll": -1.0,
    }

    # F9: Follow-through maximo bajo-izquierda (con overshoot antes de asentarse en LINK_A1_TO_A2)
    pose_follow_over = {
        "hip_pos": (0.04, -0.10, 0.750),
        "hip_rot": (13.0, 35.0, -4.0),
        "spine_rot": (20.0, 22.0, -5.0),
        "left_foot": (0.19, 0.10, 0.102, 22.0),
        "right_foot": (-0.19, -0.24, 0.102, -12.0),
        "rh_pos": (0.31, -0.32, 0.85),
        "rh_pole": (-0.24, -0.26, 0.82),
        "blade_dir": (0.70, -0.54, -0.47),
        "blade_edge": (0.35, -0.75, -0.55),
        "lh_pole": (0.52, 0.02, 0.84),
        "left_grip_offset": -0.092,
        "head_pitch": -5.0,
        "head_roll": -5.0,
    }

    segments = [
        (1,  5,  POSE_CHUDAN,        pose_windup,        "ease_out", (-0.05, 0.0, 0.05),   0.0,  0.0,  0.0),
        (5,  7,  pose_windup,        pose_mid_arc,       "whip",     (-0.08, -0.10, 0.02), 0.20, 0.0,  0.04),
        (7,  9,  pose_mid_arc,       pose_follow_over,   "snap",     (0.06, -0.08, -0.04), 0.15, 0.0,  0.0),
        (9,  12, pose_follow_over,   POSE_LINK_A1_TO_A2, "ease_out", (0.0, 0.0, 0.0),      0.0,  0.0,  0.0),
        (12, 16, POSE_LINK_A1_TO_A2, POSE_LINK_A1_TO_A2, "smooth",   (0.0, 0.0, 0.008),    0.0,  0.0,  0.0),
        (16, 30, POSE_LINK_A1_TO_A2, POSE_CHUDAN,        "smoother", (0.0, -0.04, 0.04),   0.0,  0.04, 0.05),
    ]
    return rig.bake_segment_sequence(arm, "Katana_Slash_1", segments, 30), 30


# ------------------------------------------------------------------------------
# 5. COMBO GOLPE 2: GYAKU-KESA ASCENDENTE INVERSO (32 frames, enlaza exacto desde Slash 1!)
# ------------------------------------------------------------------------------
def build_slash_2(arm):
    # F4: Breve resorte cargando desde la pose baja-izq de Slash 1 (SIN volver a Idle!)
    pose_coil = {
        "hip_pos": (0.04, -0.06, 0.740),
        "hip_rot": (14.0, 36.0, -4.0),
        "spine_rot": (20.0, 22.0, -5.0),
        "left_foot": (0.19, 0.10, 0.102, 22.0),
        "right_foot": (-0.19, -0.22, 0.102, -12.0),
        "rh_pos": (0.31, -0.28, 0.83),
        "rh_pole": (-0.24, -0.22, 0.80),
        "blade_dir": (0.72, -0.44, -0.53),
        "blade_edge": (-0.35, -0.75, 0.55),
        "lh_pole": (0.52, 0.04, 0.82),
        "left_grip_offset": -0.092,
        "head_pitch": -5.0,
        "head_roll": -5.0,
    }

    # F7: APICE ASCENDENTE (la katana sube cruzando el centro hacia arriba-derecha!)
    pose_mid_arc = {
        "hip_pos": (-0.01, -0.06, 0.785),
        "hip_rot": (10.0, -6.0, 1.0),
        "spine_rot": (14.0, -6.0, 2.0),
        "left_foot": (0.20, -0.14, 0.155, 14.0),  # Paso izquierdo al frente cargando el corte ascendente!
        "right_foot": (-0.21, -0.02, 0.102, -24.0),
        "rh_pos": (0.00, -0.55, 1.13),
        "rh_pole": (-0.42, -0.20, 0.90),
        "blade_dir": (0.10, -0.96, 0.24),
        "blade_edge": (-0.45, -0.70, 0.55),
        "lh_pole": (0.40, -0.22, 0.90),
        "left_grip_offset": -0.092,
        "head_pitch": -4.0,
        "head_roll": 2.0,
    }

    # F9: Follow-through maximo alto-derecha (rostro despejado, overshoot antes de LINK_A2_TO_A3)
    pose_follow_over = {
        "hip_pos": (-0.05, -0.08, 0.795),
        "hip_rot": (8.0, -34.0, 4.0),
        "spine_rot": (11.0, -22.0, 6.0),
        "left_foot": (0.20, -0.28, 0.102, 12.0),
        "right_foot": (-0.22, 0.14, 0.102, -34.0),
        "rh_pos": (-0.35, -0.31, 1.50),
        "rh_pole": (-0.58, -0.06, 1.16),
        "blade_dir": (-0.65, -0.20, 0.73),
        "blade_edge": (-0.30, -0.80, 0.50),
        "lh_pole": (0.34, -0.36, 1.14),
        "left_grip_offset": -0.092,
        "head_pitch": -3.0,
        "head_roll": 5.0,
    }

    segments = [
        (1,  4,  POSE_LINK_A1_TO_A2, pose_coil,          "ease_out", (0.03, 0.02, -0.03),  0.0,  0.0,  0.0),
        (4,  7,  pose_coil,          pose_mid_arc,       "whip",     (0.06, -0.12, -0.02), 0.20, 0.05, 0.0),
        (7,  9,  pose_mid_arc,       pose_follow_over,   "snap",     (-0.08, -0.08, 0.05), 0.15, 0.0,  0.0),
        (9,  12, pose_follow_over,   POSE_LINK_A2_TO_A3, "ease_out", (0.0, 0.0, 0.0),      0.0,  0.0,  0.0),
        (12, 17, POSE_LINK_A2_TO_A3, POSE_LINK_A2_TO_A3, "smooth",   (0.0, 0.0, 0.008),    0.0,  0.0,  0.0),
        (17, 32, POSE_LINK_A2_TO_A3, POSE_CHUDAN,        "smoother", (0.0, -0.04, 0.0),    0.0,  0.04, 0.04),
    ]
    return rig.bake_segment_sequence(arm, "Katana_Slash_2", segments, 32), 32


# ------------------------------------------------------------------------------
# 6. COMBO GOLPE 3: YOKO-GIRI REMATE HORIZONTAL AMPLIO (38 frames, enlaza desde Slash 2!)
# ------------------------------------------------------------------------------
def build_slash_3(arm):
    # F7: Gran carga de remate (cadera baja, torso muy enroscado a la derecha, brazos despejados del pecho!)
    pose_heavy_coil = {
        "hip_pos": (-0.06, 0.04, 0.740),
        "hip_rot": (12.0, -40.0, 4.0),
        "spine_rot": (15.0, -24.0, 6.0),
        "left_foot": (0.20, -0.22, 0.102, 16.0),
        "right_foot": (-0.25, 0.22, 0.102, -40.0),
        "rh_pos": (-0.37, -0.22, 1.16),
        "rh_pole": (-0.60, 0.08, 0.96),
        "blade_dir": (-0.68, 0.64, 0.35),
        "blade_edge": (0.0, -1.0, 0.0),
        "lh_pole": (0.30, -0.36, 0.98),
        "left_grip_offset": -0.092,
        "head_pitch": -4.0,
        "head_roll": 6.0,
    }

    # F10: APICE DEL REMATE HORIZONTAL (arco enorme a la altura del pecho, legible desde OTS!)
    pose_mid_cleave = {
        "hip_pos": (0.00, -0.10, 0.745),
        "hip_rot": (14.0, 6.0, 0.0),
        "spine_rot": (20.0, 8.0, -1.0),
        "left_foot": (0.22, 0.06, 0.102, 24.0),
        "right_foot": (-0.24, -0.28, 0.145, -18.0),  # Gran paso de empuje adelante!
        "rh_pos": (-0.08, -0.56, 1.06),
        "rh_pole": (-0.48, -0.20, 0.92),
        "blade_dir": (-0.42, -0.90, 0.06),
        "blade_edge": (0.85, -0.52, 0.0),
        "lh_pole": (0.40, -0.24, 0.92),
        "left_grip_offset": -0.092,
        "head_pitch": -6.0,
        "head_roll": -1.0,
    }

    # F13: Follow-through dramatico profundo hacia izquierda-frente (brazos 100% libres del torso!)
    pose_follow_deep = {
        "hip_pos": (0.05, -0.14, 0.725),
        "hip_rot": (15.0, 42.0, -5.0),
        "spine_rot": (20.0, 22.0, -6.0),
        "left_foot": (0.22, 0.14, 0.102, 28.0),
        "right_foot": (-0.23, -0.34, 0.102, -14.0),
        "rh_pos": (0.34, -0.38, 0.96),
        "rh_pole": (-0.18, -0.44, 0.90),
        "blade_dir": (0.88, -0.24, -0.40),
        "blade_edge": (0.50, -0.82, -0.25),
        "lh_pole": (0.56, -0.08, 0.88),
        "left_grip_offset": -0.092,
        "head_pitch": -5.0,
        "head_roll": -6.0,
    }

    # F18: Rebote controlado con estilo samurai antes de volver a guardia
    pose_hold = {
        "hip_pos": (0.04, -0.12, 0.745),
        "hip_rot": (13.0, 36.0, -4.0),
        "spine_rot": (18.0, 18.0, -4.0),
        "left_foot": (0.22, 0.14, 0.102, 26.0),
        "right_foot": (-0.23, -0.34, 0.102, -14.0),
        "rh_pos": (0.30, -0.38, 0.97),
        "rh_pole": (-0.22, -0.42, 0.90),
        "blade_dir": (0.82, -0.34, -0.44),
        "blade_edge": (0.50, -0.82, -0.25),
        "lh_pole": (0.54, -0.10, 0.88),
        "left_grip_offset": -0.092,
        "head_pitch": -5.0,
        "head_roll": -4.0,
    }

    segments = [
        (1,  7,  POSE_LINK_A2_TO_A3, pose_heavy_coil,  "ease_out", (-0.08, 0.04, -0.06), 0.0,  0.0,  0.0),
        (7,  10, pose_heavy_coil,    pose_mid_cleave,  "whip",     (-0.14, -0.14, 0.0),  0.22, 0.0,  0.06),
        (10, 13, pose_mid_cleave,    pose_follow_deep, "snap",     (0.10, -0.12, -0.02), 0.15, 0.0,  0.0),
        (13, 18, pose_follow_deep,   pose_hold,        "ease_out", (0.0, 0.0, 0.0),      0.0,  0.0,  0.0),
        (18, 22, pose_hold,          pose_hold,        "smooth",   (0.0, 0.0, 0.008),    0.0,  0.0,  0.0),
        (22, 38, pose_hold,          POSE_CHUDAN,      "smoother", (0.0, -0.05, 0.05),   0.0,  0.05, 0.06),
    ]
    return rig.bake_segment_sequence(arm, "Katana_Slash_3", segments, 38), 38


# ------------------------------------------------------------------------------
# 7. RIPOSTE DEDICADO POST-PARRY: ESTOCADA + CORTE DE SALIDA (30 frames)
# ------------------------------------------------------------------------------
def build_riposte(arm):
    pose_coil = {
        "hip_pos": (-0.04, 0.03, 0.745),
        "hip_rot": (14.0, -28.0, 3.0),
        "spine_rot": (20.0, -16.0, 3.0),
        "left_foot": (0.19, -0.20, 0.102, 10.0),
        "right_foot": (-0.23, 0.24, 0.102, -36.0),
        "rh_pos": (-0.26, -0.12, 0.93),
        "rh_pole": (-0.52, 0.22, 0.90),
        "blade_dir": (-0.12, -0.98, 0.16),
        "blade_edge": (0.0, -1.0, 0.1),
        "lh_pole": (0.30, -0.12, 0.86),
        "left_grip_offset": -0.095,
        "head_pitch": -7.0,
        "head_roll": 3.0,
    }

    # F6: ESTOCADA PERFORANTE A MAXIMO ALCANCE!
    pose_thrust = {
        "hip_pos": (0.00, -0.14, 0.740),
        "hip_rot": (16.0, 10.0, 0.0),
        "spine_rot": (22.0, 8.0, 0.0),
        "left_foot": (0.20, 0.12, 0.102, 18.0),
        "right_foot": (-0.19, -0.34, 0.102, -8.0),
        "rh_pos": (-0.03, -0.58, 1.10),
        "rh_pole": (-0.42, -0.22, 0.94),
        "blade_dir": (-0.03, -0.99, 0.11),
        "blade_edge": (0.0, -1.0, 0.05),
        "lh_pole": (0.40, -0.22, 0.94),
        "left_grip_offset": -0.092,
        "head_pitch": -6.0,
        "head_roll": 0.0,
    }

    # F9: CORTE DE SALIDA DIAGONAL ARRIBA-IZQUIERDA (rostro despejado, remate limpio estilo Sekiro!)
    pose_ripout = {
        "hip_pos": (0.04, -0.10, 0.785),
        "hip_rot": (10.0, 32.0, -4.0),
        "spine_rot": (12.0, 18.0, -5.0),
        "left_foot": (0.20, 0.12, 0.102, 22.0),
        "right_foot": (-0.19, -0.32, 0.102, -10.0),
        "rh_pos": (0.28, -0.47, 1.38),
        "rh_pole": (-0.18, -0.42, 1.06),
        "blade_dir": (0.62, -0.42, 0.66),
        "blade_edge": (0.35, -0.70, 0.62),
        "lh_pole": (0.54, -0.16, 1.08),
        "left_grip_offset": -0.092,
        "head_pitch": -4.0,
        "head_roll": -5.0,
    }

    segments = [
        (1,  4,  POSE_DEFLECT_RIPOSTE_READY, pose_coil,    "ease_out", (0.0, 0.0, -0.02),  0.0,  0.0,  0.0),
        (4,  6,  pose_coil,                  pose_thrust,  "snap",     (0.0, -0.06, 0.0),  0.18, 0.0,  0.05),
        (6,  9,  pose_thrust,                pose_ripout,  "snap",     (0.08, -0.06, 0.06),0.12, 0.0,  0.0),
        (9,  14, pose_ripout,                pose_ripout,  "smooth",   (0.0, 0.0, 0.01),   0.0,  0.0,  0.0),
        (14, 30, pose_ripout,                POSE_CHUDAN,  "smoother", (0.0, -0.04, 0.0),  0.0,  0.04, 0.05),
    ]
    return rig.bake_segment_sequence(arm, "Katana_Riposte", segments, 30), 30


# ------------------------------------------------------------------------------
# 8. HIT REACT DEL JUGADOR (Sacudida breve y legible, 16 frames = 0.53s)
# ------------------------------------------------------------------------------
def build_hit_react(arm):
    pose_flinch = {
        "hip_pos": (0.03, 0.07, 0.785),
        "hip_rot": (-6.0, 14.0, -6.0),
        "spine_rot": (-14.0, 18.0, -10.0),
        "left_foot": (0.18, -0.17, 0.102, 12.0),
        "right_foot": (-0.21, 0.21, 0.102, -32.0),
        "rh_pos": (0.06, -0.26, 1.09),
        "rh_pole": (-0.36, 0.06, 0.90),
        "blade_dir": (-0.48, -0.46, 0.74),
        "blade_edge": (0.0, -0.95, 0.30),
        "lh_pole": (0.44, 0.04, 0.90),
        "left_grip_offset": -0.095,
        "head_pitch": 15.0,
        "head_roll": 12.0,
        "head_weight": 0.45,
    }

    pose_recover_mid = {
        "hip_pos": (0.02, 0.03, 0.798),
        "hip_rot": (3.0, 2.0, -2.0),
        "spine_rot": (6.0, 12.0, -3.0),
        "left_foot": (0.17, -0.18, 0.102, 10.0),
        "right_foot": (-0.20, 0.19, 0.102, -30.0),
        "rh_pos": (0.00, -0.33, 1.05),
        "rh_pole": (-0.40, 0.02, 0.88),
        "blade_dir": (-0.18, -0.78, 0.60),
        "blade_edge": (0.0, -0.98, 0.20),
        "lh_pole": (0.42, 0.0, 0.88),
        "left_grip_offset": -0.095,
        "head_pitch": 2.0,
        "head_roll": 4.0,
        "head_weight": 0.75,
    }

    segments = [
        (1,  4,  POSE_CHUDAN,      pose_flinch,      "snap",     (0.0, 0.04, 0.03), 0.12, 0.0, 0.0),
        (4,  8,  pose_flinch,      pose_recover_mid, "ease_out", (0.0, 0.0, 0.0),   0.0,  0.0, 0.0),
        (8,  16, pose_recover_mid, POSE_CHUDAN,      "smoother", (0.0, 0.0, 0.0),   0.0,  0.0, 0.0),
    ]
    return rig.bake_segment_sequence(arm, "Katana_HitReact", segments, 16), 16


# ------------------------------------------------------------------------------
# RENDER DE HOJAS DE CONTACTO (3/4 + CAMARA REAL AL HOMBRO ESTILO RE!)
# ------------------------------------------------------------------------------
def render_contact_frames(arm, cam_obj, actions_dict):
    scene = bpy.context.scene
    target_mid = (0.0, -0.05, 0.94)
    cam_34 = (-1.85, -2.35, 1.40)
    cam_ots = (-0.58, 1.85, 1.58)
    tgt_ots = (-0.42, -1.50, 1.30)

    def shoot(action_name, frame, out_name, use_ots=False):
        act, _ = actions_dict[action_name]
        arm.animation_data.action = act
        if hasattr(arm.animation_data, "action_slot") and hasattr(act, "slots") and len(act.slots) > 0:
            arm.animation_data.action_slot = act.slots[0]
        scene.frame_set(frame)
        bpy.context.view_layer.update()
        if use_ots:
            rig.aim_camera(cam_obj, cam_ots, tgt_ots)
        else:
            rig.aim_camera(cam_obj, cam_34, target_mid)
        scene.render.filepath = os.path.join(PREVIEW_DIR, out_name)
        bpy.ops.render.render(write_still=True)

    # Idle (3/4 y OTS)
    shoot("Katana_Idle", 1,  "01_idle_34.png", use_ots=False)
    shoot("Katana_Idle", 18, "01_idle_ots.png", use_ots=True)

    # Parry Raise + Deflect (3/4 y OTS)
    shoot("Katana_Parry_Raise",   5, "02_parry_snap_34.png", use_ots=False)
    shoot("Katana_Parry_Raise",   5, "02_parry_snap_ots.png", use_ots=True)
    shoot("Katana_Parry_Deflect", 1, "03_deflect_brace_34.png", use_ots=False)
    shoot("Katana_Parry_Deflect", 5, "03_deflect_shove_34.png", use_ots=False)
    shoot("Katana_Parry_Deflect", 5, "03_deflect_shove_ots.png", use_ots=True)

    # Combo Slash 1 (Windup -> Mid-Arc -> Low-Left Link)
    shoot("Katana_Slash_1", 5,  "04_s1_f05_windup.png", use_ots=False)
    shoot("Katana_Slash_1", 7,  "04_s1_f07_arc.png", use_ots=False)
    shoot("Katana_Slash_1", 9,  "04_s1_f09_follow.png", use_ots=False)
    shoot("Katana_Slash_1", 7,  "04_s1_f07_ots.png", use_ots=True)

    # Combo Slash 2 (Mid-Arc Ascendente -> High-Right Link)
    shoot("Katana_Slash_2", 7,  "05_s2_f07_arc.png", use_ots=False)
    shoot("Katana_Slash_2", 9,  "05_s2_f09_follow.png", use_ots=False)
    shoot("Katana_Slash_2", 9,  "05_s2_f09_ots.png", use_ots=True)

    # Combo Slash 3 (Heavy Coil -> Mid Cleave -> Deep Finish)
    shoot("Katana_Slash_3", 7,  "06_s3_f07_coil.png", use_ots=False)
    shoot("Katana_Slash_3", 10, "06_s3_f10_cleave.png", use_ots=False)
    shoot("Katana_Slash_3", 13, "06_s3_f13_finish.png", use_ots=False)
    shoot("Katana_Slash_3", 10, "06_s3_f10_ots.png", use_ots=True)

    # Riposte + HitReact
    shoot("Katana_Riposte",  6, "07_riposte_f06_thrust.png", use_ots=False)
    shoot("Katana_Riposte",  9, "07_riposte_f09_ripout.png", use_ots=False)
    shoot("Katana_HitReact", 4, "08_hitreact_f04_flinch.png", use_ots=False)


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=rig.PLAYER_RIGGED_FBX)

    arm = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
    if arm is None:
        raise RuntimeError("No se encontro Armature en Player_Hero_Rigged.fbx")

    builders = [
        build_katana_idle,
        build_parry_raise,
        build_parry_deflect,
        build_slash_1,
        build_slash_2,
        build_slash_3,
        build_riposte,
        build_hit_react,
    ]

    actions_dict = {}
    for fn in builders:
        act, n_frames = fn(arm)
        act.use_fake_user = True  # Preserva todas las acciones dentro del .blend editable!
        actions_dict[act.name] = (act, n_frames)

    # Exportar primero los 8 FBX limpios (SOLO Armature, Pose T pura en Frame 0 + NLA!)
    for act_name, (act, n_frames) in actions_dict.items():
        out_path = os.path.join(rig.CUSTOM_ANIM_DIR, f"Player_Hero@{act_name}.fbx")
        rig.export_action_fbx_clean(arm, act, out_path, n_frames)

    # Adjuntar Katana y estudio visual para guardar el .blend editable y renderizar previews
    rig.attach_katana_to_rig(arm)
    rig.recolor_hero_and_katana()
    cam_obj = rig.setup_preview_studio(res_x=448, res_y=448)

    # Dejar Katana_Idle activa al abrir el .blend
    idle_act = actions_dict["Katana_Idle"][0]
    arm.animation_data.action = idle_act
    if hasattr(arm.animation_data, "action_slot") and hasattr(idle_act, "slots") and len(idle_act.slots) > 0:
        arm.animation_data.action_slot = idle_act.slots[0]
    bpy.context.scene.frame_set(1)
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)
    print(f"Saved editable Block 1 .blend: {BLEND_OUT}")

    render_contact_frames(arm, cam_obj, actions_dict)
    print("Done generating and rendering all 8 Block 1 combat animations!")


if __name__ == "__main__":
    main()
