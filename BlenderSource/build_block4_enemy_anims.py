import math
import os
import sys
import bpy
from mathutils import Euler, Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

import katana_anim_rig as rig

# ==============================================================================
# KatanaDungeon - Lavado de Cara Kinestesico: BLOQUE 4 (Enemigos con Identidad)
# Crea 8 animaciones exclusivas para Enemy_Skeleton_Rigged.fbx (30 FPS, IK completo):
#   1. Skeleton_Idle             (60 f, loop) : Guardia pesada no-muerta (espada + escudo)
#   2. Skeleton_Run              (20 f, loop) : Marcha/carga amenazante cohesiva (espada + escudo)
#   3. Skeleton_Telegraph_Normal (22 f)       : Carga lateral derecha muy clara -> PARRY!
#   4. Skeleton_Attack_Slash     (28 f)       : Tajo ancho diagonal desde la carga lateral
#   5. Skeleton_Telegraph_Heavy  (26 f)       : Espada alzada arriba sobre el craneo -> DASH!
#   6. Skeleton_Attack_Heavy     (32 f)       : Golpe aplastante vertical (imparable rojo)
#   7. Skeleton_Parry_Stagger    (30 f, loop) : Postura rota tambaleante (abierto a Riposte!)
#   8. Archer_Idle               (60 f, loop) : Guardia agil de arquero con arco vertical listo
#   9. Archer_Run                (18 f, loop) : Carrera agil de arquero llevando el arco en mano izq.
#  10. Archer_Aim_Draw           (24 f)       : Postura lateral de arquero tensando el arco
#  11. Archer_Shoot_Release      (18 f)       : Suelta de cuerda con retroceso realista
# ==============================================================================

ENEMY_RIGGED_FBX = os.path.join(rig.PROJECT_ROOT, "Assets", "_Project", "Models", "Player", "Enemy_Skeleton_Rigged.fbx")
SWORD_FBX = os.path.join(rig.PROJECT_ROOT, "Assets", "_Project", "Models", "Enemy_Sword_Worn.fbx")
SHIELD_FBX = os.path.join(rig.PROJECT_ROOT, "Assets", "_Project", "Models", "Enemy_Shield_Worn.fbx")
BOW_FBX = os.path.join(rig.PROJECT_ROOT, "Assets", "_Project", "Models", "Enemy_Bow_Worn.fbx")

ENEMY_CUSTOM_ANIM_DIR = os.path.join(rig.PROJECT_ROOT, "Assets", "_Project", "Animations", "Enemy", "Custom")
BLEND_OUT = os.path.join(rig.PROJECT_ROOT, "BlenderSource", "Enemy_Block4_Combat.blend")
PREVIEW_DIR = os.path.join(
    r"C:\Users\Santiago Pestana\.gemini\antigravity\brain\b67b0166-daa3-4f06-b541-68797d40bd10",
    "previews",
    "block4_anims",
)
os.makedirs(ENEMY_CUSTOM_ANIM_DIR, exist_ok=True)
os.makedirs(PREVIEW_DIR, exist_ok=True)


def recolor_skeleton_and_gear():
    palette = {
        "Mat_Bone": ("#DDD6C5", 0.86, 0.0),
        "Mat_BoneDark": ("#ABA392", 0.88, 0.0),
        "Mat_Leather": ("#5B3B24", 0.86, 0.0),
        "Mat_LeatherDark": ("#3D2617", 0.88, 0.0),
        "Mat_Iron": ("#4A515C", 0.50, 0.68),
        "Mat_IronDark": ("#2C313A", 0.55, 0.72),
        "Mat_Rust": ("#6E3E26", 0.82, 0.25),
        "Mat_EyeSocket": ("#15171C", 0.90, 0.0),
        "Mat_Arc_Wood": ("#5D3B22", 0.86, 0.0),
        "Mat_Arc_Leather": ("#3A2315", 0.88, 0.0),
        "Mat_Arc_String": ("#CFC6B4", 0.82, 0.0),
        "Mat_Env_Bronze": ("#9E7838", 0.38, 0.65),
    }
    for mat in bpy.data.materials:
        base_name = mat.name.split(".")[0]
        for key, (hex_c, rough, metal) in palette.items():
            if base_name == key or key.lower() in base_name.lower():
                bsdf = mat.node_tree.nodes.get("Principled BSDF") if mat.node_tree else None
                if bsdf:
                    bsdf.inputs["Base Color"].default_value = rig.hex_rgba(hex_c)
                    bsdf.inputs["Roughness"].default_value = rough
                    bsdf.inputs["Metallic"].default_value = metal
                break


# ------------------------------------------------------------------------------
# POSES CLAVE DEL ESQUELETO GUERRERO (Espada en RightHand, Escudo en LeftForeArm)
# Hips reposo = 0.944, Ankle reposo = 0.106, alcance brazo = 0.528m
# ------------------------------------------------------------------------------

POSE_SKEL_IDLE = {
    "hip_pos": (0.00, 0.01, 0.865),
    "hip_rot": (9.0, 12.0, 0.0),
    "spine_rot": (16.0, -8.0, 0.0),  # Ligeramente encorvado y amenazante (identidad no-muerta!)
    "left_foot": (0.19, -0.17, 0.106, 12.0),
    "right_foot": (-0.20, 0.19, 0.106, -24.0),
    # Mano derecha: espada pesada en guardia baja-derecha lista para cargar
    "rh_pos": (-0.34, -0.18, 0.92),
    "rh_pole": (-0.42, 0.18, 1.00),
    "blade_dir": (-0.24, -0.82, -0.52),
    "blade_edge": (0.0, -0.95, 0.30),
    # Mano izquierda: escudo levantado protegiendo el torso izquierdo-frontal
    "lh_pole": (0.44, 0.06, 0.96),
    "left_hand_free_pos": (0.20, -0.34, 1.12),
    "left_hand_free_dir": (-0.65, -0.68, 0.34),
    "head_pitch": -8.0,
    "head_roll": -2.0,
    "head_weight": 0.88,
}

# --- ENLACE TELEGRAFIADO NORMAL -> ATAQUE NORMAL (Espada abierta muy atras-derecha -> PARRY!) ---
POSE_SKEL_TELEGRAPH_NORMAL = {
    "hip_pos": (-0.05, 0.05, 0.835),
    "hip_rot": (12.0, -36.0, 4.0),
    "spine_rot": (16.0, -24.0, 6.0),
    "left_foot": (0.20, -0.22, 0.106, 14.0),
    "right_foot": (-0.24, 0.24, 0.106, -38.0),
    # Brazo derecho echado MUY ATRAS-DERECHA a altura de hombro -> lectura 100% inconfundible!
    "rh_pos": (-0.42, 0.08, 1.24),
    "rh_pole": (-0.54, 0.34, 1.10),
    "blade_dir": (-0.62, 0.68, 0.39),
    "blade_edge": (-0.2, -0.9, 0.35),
    # Escudo cruzado al frente protegiendo durante la carga
    "lh_pole": (0.44, -0.10, 0.98),
    "left_hand_free_pos": (0.10, -0.38, 1.14),
    "left_hand_free_dir": (-0.75, -0.60, 0.28),
    "head_pitch": -6.0,
    "head_roll": 4.0,
    "head_weight": 0.92,
}

# --- ENLACE TELEGRAFIADO PESADO (ROJO) -> GOLPE APLASTANTE OVERHEAD (Espada ALTA sobre la cabeza -> DASH!) ---
POSE_SKEL_TELEGRAPH_HEAVY = {
    "hip_pos": (-0.01, 0.07, 0.875),
    "hip_rot": (-6.0, -14.0, 2.0),
    "spine_rot": (-14.0, -10.0, 3.0),   # Pecho echado atras cargando guillotina!
    "left_foot": (0.20, -0.24, 0.106, 10.0),
    "right_foot": (-0.22, 0.24, 0.106, -28.0),
    # Espada ALZADA MUY ALTA POR ENCIMA DEL CRANEO -> silueta brutal totalmente distinta al normal!
    "rh_pos": (-0.22, -0.02, 1.66),
    "rh_pole": (-0.48, -0.18, 1.38),
    "blade_dir": (-0.10, 0.42, 0.90),
    "blade_edge": (0.0, -0.92, 0.38),
    # Escudo bajo y apartado a la izquierda exponiendo el pecho mientras carga el mazazo
    "lh_pole": (0.50, 0.18, 0.98),
    "left_hand_free_pos": (0.36, -0.18, 0.96),
    "left_hand_free_dir": (0.20, -0.85, -0.48),
    "head_pitch": 6.0,
    "head_roll": 0.0,
    "head_weight": 0.90,
}


# ------------------------------------------------------------------------------
# 1. SKELETON IDLE (60 frames loop, respiracion lenta amenazante)
# ------------------------------------------------------------------------------
def build_skeleton_idle(arm):
    total_frames = 60
    scene = bpy.context.scene
    scene.render.fps = 30
    scene.frame_start = 1
    scene.frame_end = total_frames

    if arm.animation_data is None:
        arm.animation_data_create()
    action = bpy.data.actions.new(name="Skeleton_Idle")
    arm.animation_data.action = action

    for f in range(1, total_frames + 1):
        ang = 2.0 * math.pi * (f - 1) / float(total_frames)
        breath = math.sin(ang)
        lag = math.sin(ang - 0.7)
        sway = math.sin(ang + 0.3)

        pose = dict(POSE_SKEL_IDLE)
        pose["hip_pos"] = (
            0.012 * sway,
            0.01,
            POSE_SKEL_IDLE["hip_pos"][2] + 0.011 * breath,
        )
        pose["spine_rot"] = (
            POSE_SKEL_IDLE["spine_rot"][0] - 2.6 * breath,
            POSE_SKEL_IDLE["spine_rot"][1] - 1.5 * sway,
            1.2 * sway,
        )
        pose["rh_pos"] = (
            POSE_SKEL_IDLE["rh_pos"][0] - 0.010 * sway,
            POSE_SKEL_IDLE["rh_pos"][1] - 0.010 * lag,
            POSE_SKEL_IDLE["rh_pos"][2] + 0.018 * lag,
        )
        pose["blade_dir"] = (
            POSE_SKEL_IDLE["blade_dir"][0],
            POSE_SKEL_IDLE["blade_dir"][1],
            POSE_SKEL_IDLE["blade_dir"][2] + 0.04 * lag,
        )
        pose["left_hand_free_pos"] = (
            POSE_SKEL_IDLE["left_hand_free_pos"][0] + 0.010 * sway,
            POSE_SKEL_IDLE["left_hand_free_pos"][1],
            POSE_SKEL_IDLE["left_hand_free_pos"][2] + 0.015 * breath,
        )
        pose["head_roll"] = -2.0 + 2.5 * math.sin(2.0 * ang)

        scene.frame_set(f)
        rig.apply_fullbody_pose(arm, pose)
        rig.keyframe_all_bones(arm, f)

    return action, total_frames


# ------------------------------------------------------------------------------
# 1B. SKELETON RUN (20 frames loop: carga pesada cohesiva con escudo al frente y espada baja!)
# ------------------------------------------------------------------------------
def skel_foot_stride(phase, x_base, stride_half=0.31, lift_height=0.19, foot_yaw=0.0):
    p = phase % 1.0
    stance_end = 0.46
    if p <= stance_end:
        u = p / stance_end
        y = -stride_half + (2.0 * stride_half) * u
        z = 0.106
        pitch = -10.0 * (1.0 - u / 0.25) if u < 0.25 else (22.0 * ((u - 0.68) / 0.32) if u > 0.68 else 0.0)
    else:
        u = (p - stance_end) / (1.0 - stance_end)
        s = rig.ease_value(u, "smooth")
        y = stride_half - (2.0 * stride_half) * s
        z = 0.106 + lift_height * math.sin(math.pi * u)
        pitch = 20.0 * (1.0 - u) - 10.0 * u
    return (x_base, y, z, foot_yaw, pitch)


def build_skeleton_run(arm):
    total_frames = 20
    scene = bpy.context.scene
    scene.render.fps = 30
    scene.frame_start = 1
    scene.frame_end = total_frames

    if arm.animation_data is None:
        arm.animation_data_create()
    action = bpy.data.actions.new(name="Skeleton_Run")
    arm.animation_data.action = action

    for f in range(1, total_frames + 1):
        p = (f - 1) / float(total_frames)
        ang = 2.0 * math.pi * p
        bounce = math.sin(2.0 * ang - 1.1)
        stride_cos = math.cos(ang)
        arm_lag = math.sin(ang - 0.35)

        rf = skel_foot_stride(p,        x_base=-0.155, stride_half=0.31, lift_height=0.19, foot_yaw=-6.0)
        lf = skel_foot_stride(p + 0.50, x_base= 0.155, stride_half=0.31, lift_height=0.19, foot_yaw= 6.0)

        pose = {
            "hip_pos": (0.022 * stride_cos, -0.02 + 0.014 * bounce, 0.825 + 0.034 * bounce),
            "hip_rot": (12.0 + 2.0 * bounce, -9.0 * stride_cos, 4.0 * stride_cos),
            "spine_rot": (22.0 + 2.5 * bounce, -6.0 + 11.0 * stride_cos, -3.5 * stride_cos),
            "left_foot": lf,
            "right_foot": rf,
            # Espada pesada llevada lista abajo-derecha
            "rh_pos": (-0.34 - 0.015 * arm_lag, -0.08 - 0.07 * arm_lag, 0.90 + 0.028 * bounce),
            "rh_pole": (-0.42, 0.24, 0.98),
            "blade_dir": (-0.28, -0.78, -0.56),
            "blade_edge": (0.0, -0.95, 0.30),
            # Escudo levantado al frente protegiendo la embestida
            "lh_pole": (0.44, 0.04, 0.96),
            "left_hand_free_pos": (0.18 + 0.02 * stride_cos, -0.35 - 0.03 * bounce, 1.10 + 0.024 * bounce),
            "left_hand_free_dir": (-0.65, -0.68, 0.34),
            "head_pitch": -10.0 - 1.5 * bounce,
            "head_roll": -2.0 * stride_cos,
            "head_weight": 0.90,
        }

        scene.frame_set(f)
        rig.apply_fullbody_pose(arm, pose)
        rig.keyframe_all_bones(arm, f)

    return action, total_frames


# ------------------------------------------------------------------------------
# 2. SKELETON TELEGRAPH NORMAL (22 frames: arma abierta derecha + tension contenida!)
# ------------------------------------------------------------------------------
def build_skeleton_telegraph_normal(arm):
    pose_tense = dict(POSE_SKEL_TELEGRAPH_NORMAL)
    pose_tense["hip_pos"] = (-0.06, 0.06, 0.820)
    pose_tense["rh_pos"] = (-0.43, 0.10, 1.26)
    pose_tense["blade_dir"] = (-0.64, 0.70, 0.32)

    segments = [
        (1,  12, POSE_SKEL_IDLE,             POSE_SKEL_TELEGRAPH_NORMAL, "ease_out", (-0.06, 0.06, 0.06), 0.0, 0.0, 0.03),
        (12, 18, POSE_SKEL_TELEGRAPH_NORMAL, pose_tense,                 "smooth",   (0.0, 0.0, 0.01),    0.0, 0.0, 0.0),
        (18, 22, pose_tense,                 POSE_SKEL_TELEGRAPH_NORMAL, "smooth",   (0.0, 0.0, 0.0),     0.0, 0.0, 0.0),
    ]
    return rig.bake_segment_sequence(arm, "Skeleton_Telegraph_Normal", segments, 22), 22


# ------------------------------------------------------------------------------
# 3. SKELETON ATTACK SLASH (28 frames: tajo diagonal ancho desde Telegraph Normal!)
# ------------------------------------------------------------------------------
def build_skeleton_attack_slash(arm):
    # F4: APICE FRONTAL DEL TAJO (brazo extendido adelante-centro barriendo con peso!)
    pose_mid_slash = {
        "hip_pos": (0.00, -0.10, 0.810),
        "hip_rot": (16.0, 8.0, 0.0),
        "spine_rot": (22.0, 8.0, -2.0),
        "left_foot": (0.20, -0.02, 0.106, 18.0),
        "right_foot": (-0.20, -0.22, 0.145, -16.0),  # Paso firme hacia el jugador!
        "rh_pos": (-0.06, -0.49, 1.12),
        "rh_pole": (-0.44, -0.18, 0.96),
        "blade_dir": (-0.15, -0.98, 0.12),
        "blade_edge": (0.4, -0.75, -0.5),
        "lh_pole": (0.50, 0.16, 0.96),
        "left_hand_free_pos": (0.36, -0.22, 1.04),   # Escudo se abre atras-izq para equilibrar el tajo
        "left_hand_free_dir": (0.10, -0.88, -0.45),
        "head_pitch": -8.0,
        "head_roll": -2.0,
        "head_weight": 0.92,
    }

    # F8: FOLLOW-THROUGH PESADO BAJO-IZQUIERDA (deja un claro momento de peso/recuperacion!)
    pose_follow = {
        "hip_pos": (0.05, -0.13, 0.790),
        "hip_rot": (17.0, 38.0, -4.0),
        "spine_rot": (24.0, 22.0, -5.0),
        "left_foot": (0.21, 0.10, 0.106, 24.0),
        "right_foot": (-0.21, -0.28, 0.106, -12.0),
        "rh_pos": (0.28, -0.34, 0.88),
        "rh_pole": (-0.18, -0.36, 0.88),
        "blade_dir": (0.74, -0.48, -0.47),
        "blade_edge": (0.35, -0.75, -0.55),
        "lh_pole": (0.52, 0.24, 0.96),
        "left_hand_free_pos": (0.38, -0.06, 0.96),
        "left_hand_free_dir": (0.30, -0.75, -0.58),
        "head_pitch": -7.0,
        "head_roll": -5.0,
        "head_weight": 0.90,
    }

    pose_rebound = dict(pose_follow)
    pose_rebound["hip_rot"] = (15.0, 32.0, -3.0)
    pose_rebound["rh_pos"] = (0.24, -0.34, 0.91)
    pose_rebound["blade_dir"] = (0.68, -0.54, -0.49)

    segments = [
        (1,  4,  POSE_SKEL_TELEGRAPH_NORMAL, pose_mid_slash, "whip",     (-0.14, -0.12, 0.02), 0.20, 0.0,  0.05),
        (4,  8,  pose_mid_slash,             pose_follow,    "snap",     (0.08, -0.08, -0.04), 0.15, 0.0,  0.0),
        (8,  14, pose_follow,                pose_rebound,   "ease_out", (0.0, 0.0, 0.0),      0.0,  0.0,  0.0),
        (14, 28, pose_rebound,               POSE_SKEL_IDLE, "smoother", (0.0, -0.05, 0.04),   0.0,  0.04, 0.05),
    ]
    return rig.bake_segment_sequence(arm, "Skeleton_Attack_Slash", segments, 28), 28


# ------------------------------------------------------------------------------
# 4. SKELETON TELEGRAPH HEAVY (26 frames: guillotina alta sobre el craneo -> IMPARABLE ROJO!)
# ------------------------------------------------------------------------------
def build_skeleton_telegraph_heavy(arm):
    pose_peak_charge = dict(POSE_SKEL_TELEGRAPH_HEAVY)
    pose_peak_charge["hip_pos"] = (-0.01, 0.09, 0.855)
    pose_peak_charge["spine_rot"] = (-18.0, -12.0, 3.0)
    pose_peak_charge["rh_pos"] = (-0.21, 0.02, 1.70)
    pose_peak_charge["blade_dir"] = (-0.08, 0.56, 0.82)

    segments = [
        (1,  14, POSE_SKEL_IDLE,            POSE_SKEL_TELEGRAPH_HEAVY, "ease_out", (-0.06, -0.06, 0.08), 0.0, 0.03, 0.0),
        (14, 21, POSE_SKEL_TELEGRAPH_HEAVY, pose_peak_charge,          "smooth",   (0.0, 0.0, 0.02),     0.0, 0.0,  0.0),
        (21, 26, pose_peak_charge,          POSE_SKEL_TELEGRAPH_HEAVY, "smooth",   (0.0, 0.0, 0.0),      0.0, 0.0,  0.0),
    ]
    return rig.bake_segment_sequence(arm, "Skeleton_Telegraph_Heavy", segments, 26), 26


# ------------------------------------------------------------------------------
# 5. SKELETON ATTACK HEAVY (32 frames: mazazo vertical aplastante contra el suelo!)
# ------------------------------------------------------------------------------
def build_skeleton_attack_heavy(arm):
    # F4: BAJADA EXPLOSIVA A MITAD DEL ARCO VERTICAL
    pose_chop_mid = {
        "hip_pos": (0.00, -0.10, 0.800),
        "hip_rot": (18.0, 4.0, 0.0),
        "spine_rot": (24.0, 4.0, 0.0),
        "left_foot": (0.20, -0.14, 0.106, 12.0),
        "right_foot": (-0.20, -0.22, 0.155, -14.0),
        "rh_pos": (-0.14, -0.48, 1.18),
        "rh_pole": (-0.42, -0.22, 1.06),
        "blade_dir": (-0.06, -0.96, 0.26),
        "blade_edge": (0.0, -0.26, -0.96),
        "lh_pole": (0.48, 0.18, 0.96),
        "left_hand_free_pos": (0.34, -0.14, 0.96),
        "left_hand_free_dir": (0.20, -0.82, -0.52),
        "head_pitch": -12.0,
        "head_roll": 0.0,
        "head_weight": 0.90,
    }

    # F7: IMPACTO CONTRA EL SUELO (rodillas profundas, espada clavada abajo al frente!)
    pose_slam_ground = {
        "hip_pos": (0.00, -0.16, 0.720),
        "hip_rot": (28.0, 14.0, -2.0),
        "spine_rot": (34.0, 10.0, -2.0),
        "left_foot": (0.21, 0.08, 0.106, 16.0),
        "right_foot": (-0.21, -0.34, 0.106, -12.0),
        "rh_pos": (-0.08, -0.48, 0.56),
        "rh_pole": (-0.36, -0.28, 0.84),
        "blade_dir": (-0.02, -0.78, -0.62),
        "blade_edge": (0.0, -0.62, 0.78),
        "lh_pole": (0.48, 0.22, 0.88),
        "left_hand_free_pos": (0.36, 0.02, 0.88),
        "left_hand_free_dir": (0.30, -0.60, -0.74),
        "head_pitch": -20.0,
        "head_roll": 0.0,
        "head_weight": 0.85,
    }

    pose_stuck_hold = dict(pose_slam_ground)
    pose_stuck_hold["hip_pos"] = (0.00, -0.15, 0.740)
    pose_stuck_hold["rh_pos"] = (-0.08, -0.47, 0.60)

    segments = [
        (1,  4,  POSE_SKEL_TELEGRAPH_HEAVY, pose_chop_mid,    "whip",     (0.0, -0.10, 0.08),  0.18, 0.0,  0.06),
        (4,  7,  pose_chop_mid,             pose_slam_ground, "snap",     (0.0, -0.06, -0.04), 0.14, 0.0,  0.0),
        (7,  15, pose_slam_ground,          pose_stuck_hold,  "ease_out", (0.0, 0.0, 0.0),     0.0,  0.0,  0.0),
        (15, 32, pose_stuck_hold,           POSE_SKEL_IDLE,   "smoother", (-0.08, -0.04, 0.06),0.0,  0.04, 0.06),
    ]
    return rig.bake_segment_sequence(arm, "Skeleton_Attack_Heavy", segments, 32), 32


# ------------------------------------------------------------------------------
# 6. SKELETON PARRY STAGGER (30 frames loop: postura rota, pecho abierto a Riposte!)
# ------------------------------------------------------------------------------
def build_skeleton_parry_stagger(arm):
    total_frames = 30
    scene = bpy.context.scene
    scene.render.fps = 30
    scene.frame_start = 1
    scene.frame_end = total_frames

    if arm.animation_data is None:
        arm.animation_data_create()
    action = bpy.data.actions.new(name="Skeleton_Parry_Stagger")
    arm.animation_data.action = action

    for f in range(1, total_frames + 1):
        ang = 2.0 * math.pi * (f - 1) / float(total_frames)
        wobble = math.sin(ang)
        wobble2 = math.sin(2.0 * ang + 0.5)

        pose = {
            "hip_pos": (0.025 * wobble, 0.06 + 0.015 * wobble2, 0.805 + 0.014 * wobble2),
            "hip_rot": (-6.0 + 3.0 * wobble2, -16.0 + 6.0 * wobble, 4.0 * wobble),
            "spine_rot": (-12.0 + 4.0 * wobble2, -14.0 + 5.0 * wobble, 6.0 * wobble),
            "left_foot": (0.24, -0.14, 0.106, 20.0),
            "right_foot": (-0.25, 0.22, 0.106, -34.0),
            # Brazo de espada echado abierto hacia afuera-derecha (guardia 100% rota!)
            "rh_pos": (-0.44 + 0.02 * wobble, 0.04, 1.04 + 0.03 * wobble2),
            "rh_pole": (-0.54, 0.28, 0.96),
            "blade_dir": (-0.72, 0.34, -0.60),
            "blade_edge": (0.0, -0.95, 0.30),
            # Brazo de escudo abierto hacia afuera-izquierda exponiendo el pecho!
            "lh_pole": (0.56, 0.22, 1.00),
            "left_hand_free_pos": (0.44 + 0.02 * wobble, -0.06, 1.08 - 0.02 * wobble2),
            "left_hand_free_dir": (0.58, -0.68, -0.45),
            "head_pitch": 18.0 + 4.0 * wobble2,
            "head_roll": 14.0 * wobble,
            "head_weight": 0.35,
        }

        scene.frame_set(f)
        rig.apply_fullbody_pose(arm, pose)
        rig.keyframe_all_bones(arm, f)

    return action, total_frames


# ------------------------------------------------------------------------------
# 1B. SKELETON RUN (20 frames loop: carga pesada cohesiva con escudo al frente y espada baja!)
# ------------------------------------------------------------------------------
def skel_foot_stride(phase, x_base, stride_half=0.31, lift_height=0.19, foot_yaw=0.0):
    p = phase % 1.0
    stance_end = 0.46
    if p <= stance_end:
        u = p / stance_end
        y = -stride_half + (2.0 * stride_half) * u
        z = 0.106
        pitch = -10.0 * (1.0 - u / 0.25) if u < 0.25 else (22.0 * ((u - 0.68) / 0.32) if u > 0.68 else 0.0)
    else:
        u = (p - stance_end) / (1.0 - stance_end)
        s = rig.ease_value(u, "smooth")
        y = stride_half - (2.0 * stride_half) * s
        z = 0.106 + lift_height * math.sin(math.pi * u)
        pitch = 20.0 * (1.0 - u) - 10.0 * u
    return (x_base, y, z, foot_yaw, pitch)


def build_skeleton_run(arm):
    total_frames = 20
    scene = bpy.context.scene
    scene.render.fps = 30
    scene.frame_start = 1
    scene.frame_end = total_frames

    if arm.animation_data is None:
        arm.animation_data_create()
    action = bpy.data.actions.new(name="Skeleton_Run")
    arm.animation_data.action = action

    for f in range(1, total_frames + 1):
        p = (f - 1) / float(total_frames)
        ang = 2.0 * math.pi * p
        bounce = math.sin(2.0 * ang - 1.1)
        stride_cos = math.cos(ang)
        arm_lag = math.sin(ang - 0.35)

        rf = skel_foot_stride(p,        x_base=-0.155, stride_half=0.31, lift_height=0.19, foot_yaw=-6.0)
        lf = skel_foot_stride(p + 0.50, x_base= 0.155, stride_half=0.31, lift_height=0.19, foot_yaw= 6.0)

        pose = {
            "hip_pos": (0.022 * stride_cos, -0.02 + 0.014 * bounce, 0.825 + 0.034 * bounce),
            "hip_rot": (12.0 + 2.0 * bounce, -9.0 * stride_cos, 4.0 * stride_cos),
            "spine_rot": (22.0 + 2.5 * bounce, -6.0 + 11.0 * stride_cos, -3.5 * stride_cos),
            "left_foot": lf,
            "right_foot": rf,
            # Espada pesada llevada lista abajo-derecha
            "rh_pos": (-0.34 - 0.015 * arm_lag, -0.08 - 0.07 * arm_lag, 0.90 + 0.028 * bounce),
            "rh_pole": (-0.42, 0.24, 0.98),
            "blade_dir": (-0.28, -0.78, -0.56),
            "blade_edge": (0.0, -0.95, 0.30),
            # Escudo levantado al frente protegiendo la embestida
            "lh_pole": (0.44, 0.04, 0.96),
            "left_hand_free_pos": (0.18 + 0.02 * stride_cos, -0.35 - 0.03 * bounce, 1.10 + 0.024 * bounce),
            "left_hand_free_dir": (-0.65, -0.68, 0.34),
            "head_pitch": -10.0 - 1.5 * bounce,
            "head_roll": -2.0 * stride_cos,
            "head_weight": 0.90,
        }

        scene.frame_set(f)
        rig.apply_fullbody_pose(arm, pose)
        rig.keyframe_all_bones(arm, f)

    return action, total_frames


# ------------------------------------------------------------------------------
# 7, 8, 9 & 10. ARQUERO ESQUELETO: IDLE, RUN, AIM DRAW Y SHOOT RELEASE
# (Arco sujeto VERTICAL en mixamorig:LeftHand apuntando al frente -Y, cuerda tensada por RightHand!)
# Distancias de mano derecha calibradas > 0.24m del hombro derecho (-0.176, 0, 1.304) para codo natural!
# ------------------------------------------------------------------------------
POSE_ARCHER_READY = {
    "hip_pos": (0.00, 0.02, 0.875),
    "hip_rot": (6.0, -28.0, 0.0),     # Postura lateral agil de arquero (sin escudo invisible!)
    "spine_rot": (9.0, -18.0, 0.0),
    "left_foot": (0.20, -0.22, 0.106, 8.0),
    "right_foot": (-0.23, 0.20, 0.106, -42.0),
    # Mano izquierda sostiene el arco VERTICAL bajo-adelante listo para alzar
    "lh_pole": (0.36, 0.06, 0.98),
    "left_hand_free_pos": (0.20, -0.36, 1.06),
    "left_hand_free_dir": (-0.08, -0.98, 0.16),
    # Mano derecha relajada abajo-derecha cerca del carcaj/cintura (distancia ~0.34m del hombro -> super natural!)
    "rh_pos": (-0.28, -0.14, 0.98),
    "rh_pole": (-0.42, 0.22, 1.04),
    "blade_dir": (0.20, -0.94, -0.25),
    "blade_edge": (0.0, 0.0, -1.0),
    "head_pitch": -4.0,
    "head_roll": 0.0,
    "head_weight": 0.94,
}

POSE_ARCHER_FULL_DRAW = {
    "hip_pos": (0.00, 0.02, 0.860),
    "hip_rot": (6.0, -48.0, 0.0),     # Cadera y pecho bien de perfil al objetivo (-Y)
    "spine_rot": (7.0, -32.0, 2.0),
    "left_foot": (0.20, -0.26, 0.106, 6.0),
    "right_foot": (-0.25, 0.22, 0.106, -62.0),
    # Brazo izquierdo EXTENDIDO recto hacia adelante (-Y) apuntando el arco VERTICAL al jugador!
    "lh_pole": (0.28, -0.18, 1.16),
    "left_hand_free_pos": (0.04, -0.50, 1.33),
    "left_hand_free_dir": (0.0, -0.99, 0.10),
    # Mano derecha TENSANDO LA CUERDA junto a la mejilla (distancia ~0.27m del hombro -> codo natural alto atras!)
    "rh_pos": (-0.06, -0.22, 1.34),
    "rh_pole": (-0.46, 0.26, 1.38),
    "blade_dir": (0.14, -0.99, 0.04),
    "blade_edge": (0.0, 0.0, -1.0),
    "head_pitch": -3.0,
    "head_roll": 2.0,
    "head_weight": 0.98,
}


def build_archer_idle(arm):
    total_frames = 60
    scene = bpy.context.scene
    scene.render.fps = 30
    scene.frame_start = 1
    scene.frame_end = total_frames

    if arm.animation_data is None:
        arm.animation_data_create()
    action = bpy.data.actions.new(name="Archer_Idle")
    arm.animation_data.action = action

    for f in range(1, total_frames + 1):
        ang = 2.0 * math.pi * (f - 1) / float(total_frames)
        breath = math.sin(ang)
        lag = math.sin(ang - 0.6)
        sway = math.sin(ang + 0.35)

        pose = dict(POSE_ARCHER_READY)
        pose["hip_pos"] = (0.010 * sway, 0.02, POSE_ARCHER_READY["hip_pos"][2] + 0.010 * breath)
        pose["spine_rot"] = (
            POSE_ARCHER_READY["spine_rot"][0] - 2.2 * breath,
            POSE_ARCHER_READY["spine_rot"][1] - 1.5 * sway,
            0.8 * sway,
        )
        pose["left_hand_free_pos"] = (
            POSE_ARCHER_READY["left_hand_free_pos"][0] + 0.010 * sway,
            POSE_ARCHER_READY["left_hand_free_pos"][1],
            POSE_ARCHER_READY["left_hand_free_pos"][2] + 0.016 * lag,
        )
        pose["rh_pos"] = (
            POSE_ARCHER_READY["rh_pos"][0] - 0.010 * sway,
            POSE_ARCHER_READY["rh_pos"][1],
            POSE_ARCHER_READY["rh_pos"][2] + 0.014 * lag,
        )
        scene.frame_set(f)
        rig.apply_fullbody_pose(arm, pose)
        rig.keyframe_all_bones(arm, f)

    return action, total_frames


def build_archer_run(arm):
    total_frames = 18
    scene = bpy.context.scene
    scene.render.fps = 30
    scene.frame_start = 1
    scene.frame_end = total_frames

    if arm.animation_data is None:
        arm.animation_data_create()
    action = bpy.data.actions.new(name="Archer_Run")
    arm.animation_data.action = action

    for f in range(1, total_frames + 1):
        p = (f - 1) / float(total_frames)
        ang = 2.0 * math.pi * p
        bounce = math.sin(2.0 * ang - 1.1)
        stride_cos = math.cos(ang)
        rh_swing = -math.cos(ang - 0.25)

        rf = skel_foot_stride(p,        x_base=-0.145, stride_half=0.30, lift_height=0.20, foot_yaw=-4.0)
        lf = skel_foot_stride(p + 0.50, x_base= 0.145, stride_half=0.30, lift_height=0.20, foot_yaw= 4.0)

        pose = {
            "hip_pos": (0.018 * stride_cos, -0.02 + 0.012 * bounce, 0.835 + 0.032 * bounce),
            "hip_rot": (10.0 + 2.0 * bounce, -10.0 * stride_cos, 3.5 * stride_cos),
            "spine_rot": (18.0 + 2.0 * bounce, 10.0 * stride_cos, -3.0 * stride_cos),
            "left_foot": lf,
            "right_foot": rf,
            # Mano izquierda lleva el arco VERTICAL comodamente al costado izquierdo-frente!
            "lh_pole": (0.42, 0.14, 0.96),
            "left_hand_free_pos": (0.26, -0.26 - 0.05 * stride_cos, 1.02 + 0.025 * bounce),
            "left_hand_free_dir": (0.08, -0.98, 0.16),
            # Brazo derecho libre balanceandose naturalmente al correr!
            "rh_pos": (-0.28, -0.08 - 0.22 * rh_swing, 0.98 + 0.05 * max(0.0, rh_swing) + 0.022 * bounce),
            "rh_pole": (-0.40, 0.26 - 0.08 * rh_swing, 0.96),
            "blade_dir": (0.08, -0.94, 0.30 * rh_swing - 0.12),
            "blade_edge": (0.0, 0.0, -1.0),
            "head_pitch": -5.0 - 1.5 * bounce,
            "head_roll": -1.5 * stride_cos,
            "head_weight": 0.92,
        }

        scene.frame_set(f)
        rig.apply_fullbody_pose(arm, pose)
        rig.keyframe_all_bones(arm, f)

    return action, total_frames


def build_archer_aim_draw(arm):
    pose_tense_hold = dict(POSE_ARCHER_FULL_DRAW)
    pose_tense_hold["rh_pos"] = (-0.07, -0.19, 1.345)  # Tension extra de 3cm al apuntar

    segments = [
        (1,  14, POSE_ARCHER_READY,     POSE_ARCHER_FULL_DRAW, "ease_out", (0.0, 0.02, 0.04), 0.0, 0.03, 0.0),
        (14, 21, POSE_ARCHER_FULL_DRAW, pose_tense_hold,       "smooth",   (0.0, 0.0, 0.0),   0.0, 0.0,  0.0),
        (21, 24, pose_tense_hold,       POSE_ARCHER_FULL_DRAW, "smooth",   (0.0, 0.0, 0.0),   0.0, 0.0,  0.0),
    ]
    return rig.bake_segment_sequence(arm, "Archer_Aim_Draw", segments, 24), 24


def build_archer_shoot_release(arm):
    # F4: RETROCESO LIMPIO AL SOLTAR LA CUERDA (mano derecha salta atras, distancia ~0.27m del hombro!)
    pose_release_recoil = {
        "hip_pos": (0.00, 0.04, 0.870),
        "hip_rot": (4.0, -44.0, 1.0),
        "spine_rot": (4.0, -28.0, 2.0),
        "left_foot": (0.20, -0.26, 0.106, 6.0),
        "right_foot": (-0.25, 0.22, 0.106, -62.0),
        "lh_pole": (0.28, -0.18, 1.18),
        "left_hand_free_pos": (0.06, -0.49, 1.38),
        "left_hand_free_dir": (0.02, -0.96, 0.28),
        "rh_pos": (-0.26, 0.14, 1.36),              # Latigazo atras limpio de la mano derecha tras soltar!
        "rh_pole": (-0.48, 0.36, 1.34),
        "blade_dir": (-0.20, -0.95, 0.24),
        "blade_edge": (0.0, 0.0, -1.0),
        "head_pitch": -2.0,
        "head_roll": 2.0,
        "head_weight": 0.96,
    }

    segments = [
        (1,  4,  POSE_ARCHER_FULL_DRAW, pose_release_recoil, "snap",     (-0.04, 0.06, 0.02), 0.0, 0.0, 0.0),
        (4,  10, pose_release_recoil,   pose_release_recoil, "smooth",   (0.0, 0.0, 0.0),     0.0, 0.0, 0.0),
        (10, 18, pose_release_recoil,   POSE_ARCHER_READY,   "smoother", (0.0, 0.0, 0.0),     0.0, 0.0, 0.0),
    ]
    return rig.bake_segment_sequence(arm, "Archer_Shoot_Release", segments, 18), 18


# ------------------------------------------------------------------------------
# ADJUNTAR ARMAS PARA VISUALIZACION EXACTA EN RENDERS
# ------------------------------------------------------------------------------
def import_gear_on_bone(arm, fbx_path, bone_name, obj_name, local_loc, local_rot_deg, scale=1.0):
    if not os.path.exists(fbx_path):
        return None
    existing = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=fbx_path)
    imported = [o for o in bpy.data.objects if o not in existing]
    mesh_obj = next((o for o in imported if o.type == "MESH"), None)
    if mesh_obj is None:
        return None
    mesh_obj.name = obj_name
    mesh_obj.parent = arm
    mesh_obj.parent_type = "BONE"
    mesh_obj.parent_bone = bone_name
    b = arm.data.bones.get(bone_name)
    blen = b.length if b else 0.10
    mesh_obj.location = Vector((local_loc[0], -blen + local_loc[1], local_loc[2]))
    mesh_obj.rotation_euler = Euler(tuple(math.radians(a) for a in local_rot_deg), "XYZ")
    mesh_obj.scale = Vector((scale, scale, scale))
    bpy.context.view_layer.update()
    return mesh_obj


def render_contact_frames(arm, cam_obj, actions_dict, sword_obj, shield_obj, bow_obj):
    scene = bpy.context.scene
    target_mid = (0.0, -0.05, 0.96)
    cam_front_34 = (-1.85, -2.55, 1.40)  # Vista desde el jugador mirando al enemigo!
    cam_archer = (-2.15, -2.15, 1.44)    # Vista 3/4 derecha del arquero: muestra arco vertical + mano tensando!

    def set_gear(is_archer):
        if sword_obj: sword_obj.hide_render = is_archer
        if shield_obj: shield_obj.hide_render = is_archer
        if bow_obj: bow_obj.hide_render = not is_archer

    def shoot(action_name, frame, out_name, is_archer=False):
        set_gear(is_archer)
        act, _ = actions_dict[action_name]
        arm.animation_data.action = act
        if hasattr(arm.animation_data, "action_slot") and hasattr(act, "slots") and len(act.slots) > 0:
            arm.animation_data.action_slot = act.slots[0]
        scene.frame_set(frame)
        bpy.context.view_layer.update()
        rig.aim_camera(cam_obj, cam_archer if is_archer else cam_front_34, target_mid)
        scene.render.filepath = os.path.join(PREVIEW_DIR, out_name)
        bpy.ops.render.render(write_still=True)

    shoot("Skeleton_Idle",             1,  "01_skel_idle.png", False)
    shoot("Skeleton_Run",              5,  "01b_skel_run.png", False)
    shoot("Skeleton_Telegraph_Normal", 14, "02_skel_tele_normal.png", False)
    shoot("Skeleton_Attack_Slash",     4,  "03_skel_slash_mid.png", False)
    shoot("Skeleton_Attack_Slash",     8,  "04_skel_slash_follow.png", False)

    shoot("Skeleton_Telegraph_Heavy",  16, "05_skel_tele_heavy.png", False)
    shoot("Skeleton_Attack_Heavy",     7,  "06_skel_heavy_slam.png", False)
    shoot("Skeleton_Parry_Stagger",    8,  "07_skel_parry_stagger.png", False)

    shoot("Archer_Idle",               1,  "07b_archer_idle.png", True)
    shoot("Archer_Run",                5,  "07c_archer_run.png", True)
    shoot("Archer_Aim_Draw",           16, "08_archer_draw.png", True)
    shoot("Archer_Shoot_Release",      4,  "09_archer_release.png", True)


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=ENEMY_RIGGED_FBX)

    arm = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
    if arm is None:
        raise RuntimeError("No se encontro Armature en Enemy_Skeleton_Rigged.fbx")

    builders = [
        build_skeleton_idle,
        build_skeleton_run,
        build_skeleton_telegraph_normal,
        build_skeleton_attack_slash,
        build_skeleton_telegraph_heavy,
        build_skeleton_attack_heavy,
        build_skeleton_parry_stagger,
        build_archer_idle,
        build_archer_run,
        build_archer_aim_draw,
        build_archer_shoot_release,
    ]

    actions_dict = {}
    for fn in builders:
        act, n_frames = fn(arm)
        act.use_fake_user = True
        actions_dict[act.name] = (act, n_frames)

    # Exportar los 8 FBX limpios (SOLO Armature, Pose T pura en Frame 0 + NLA!)
    for act_name, (act, n_frames) in actions_dict.items():
        out_path = os.path.join(ENEMY_CUSTOM_ANIM_DIR, f"Enemy_Skeleton@{act_name}.fbx")
        rig.export_action_fbx_clean(arm, act, out_path, n_frames)

    # Adjuntar espada, escudo y arco solo para preview y .blend editable
    sword_obj = import_gear_on_bone(arm, SWORD_FBX, "mixamorig:RightHand", "Preview_EnemySword", (0.0, 0.08, 0.0), (-90.0, 0.0, 0.0), 1.0)
    shield_obj = import_gear_on_bone(arm, SHIELD_FBX, "mixamorig:LeftForeArm", "Preview_EnemyShield", (0.0, 0.18, -0.06), (0.0, 90.0, 0.0), 1.0)
    bow_obj = import_gear_on_bone(arm, BOW_FBX, "mixamorig:LeftHand", "Preview_EnemyBow", (0.0, 0.06, 0.0), (180.0, 0.0, 0.0), 1.05)

    recolor_skeleton_and_gear()
    cam_obj = rig.setup_preview_studio(res_x=448, res_y=448)

    # Dejar Telegraph_Normal activo al abrir el .blend
    act0 = actions_dict["Skeleton_Telegraph_Normal"][0]
    arm.animation_data.action = act0
    if hasattr(arm.animation_data, "action_slot") and hasattr(act0, "slots") and len(act0.slots) > 0:
        arm.animation_data.action_slot = act0.slots[0]
    bpy.context.scene.frame_set(14)
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)
    print(f"Saved editable Block 4 .blend: {BLEND_OUT}")

    render_contact_frames(arm, cam_obj, actions_dict, sword_obj, shield_obj, bow_obj)
    print("Done generating and rendering all 8 Block 4 enemy animations!")


if __name__ == "__main__":
    main()
