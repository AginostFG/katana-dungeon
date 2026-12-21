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
# KatanaDungeon - Lavado de Cara Kinestesico: BLOQUE 2 (Locomocion y Movilidad)
# Crea 5 animaciones organicas en Blender (30 FPS, IK pies + brazos + mirada):
#   1. Katana_Run_Fwd     (18 f, loop) : Sprint atletico estilo Sekiro (katana baja a 1 mano)
#   2. Katana_Strafe_Left (20 f, loop) : Desplazamiento lateral izq. en guardia Chudan (Lock-On)
#   3. Katana_Strafe_Right(20 f, loop) : Desplazamiento lateral der. en guardia Chudan (Lock-On)
#   4. Katana_Run_Back    (20 f, loop) : Retroceso tactico manteniendo guardia al frente (Lock-On)
#   5. Katana_Dash        (14 f)       : Paso rasante explosivo / Quickstep estilo Sekiro
# ==============================================================================

BLEND_OUT = os.path.join(rig.PROJECT_ROOT, "BlenderSource", "Player_Block2_Locomotion.blend")
PREVIEW_DIR = os.path.join(
    r"C:\Users\Santiago Pestana\.gemini\antigravity\brain\b67b0166-daa3-4f06-b541-68797d40bd10",
    "previews",
    "block2_anims",
)
os.makedirs(PREVIEW_DIR, exist_ok=True)
os.makedirs(rig.CUSTOM_ANIM_DIR, exist_ok=True)

# Pose Chudan-no-kamae (identica a Bloque 1 para transiciones 100% fluidas)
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


def foot_stride_forward(phase, x_base, stride_half=0.33, lift_height=0.22, foot_yaw=0.0):
    """
    Trayectoria biomecanica real de carrera hacia adelante (-Y):
      - phase [0.00..0.44]: apoyo firme en suelo Z=0.102 barriendo de frente (-Y) hacia atras (+Y)
      - phase [0.44..1.00]: vuelo de recuperacion elevando rodilla y talon hacia adelante!
    Devuelve (x, y, z, yaw_deg, pitch_deg).
    """
    p = phase % 1.0
    stance_end = 0.44
    if p <= stance_end:
        u = p / stance_end  # 0 (contacto frontal) -> 1 (empuje trasero)
        y = -stride_half + (2.0 * stride_half) * u
        z = 0.102
        # Talon aterriza leve (-12°), apoya plano (0°), despega en punta (+26°)
        if u < 0.25:
            pitch = -12.0 * (1.0 - u / 0.25)
        elif u > 0.68:
            pitch = 26.0 * ((u - 0.68) / 0.32)
        else:
            pitch = 0.0
    else:
        u = (p - stance_end) / (1.0 - stance_end)  # 0 (despegue atras) -> 1 (aterrizaje frente)
        s = rig.ease_value(u, "smooth")
        y = stride_half - (2.0 * stride_half) * s
        # Curva asimetrica de elevacion: sube rapido atras y desciende firme adelante
        z = 0.102 + lift_height * math.sin(math.pi * u) * (0.85 + 0.30 * math.sin(math.pi * (1.0 - u)))
        pitch = 24.0 * (1.0 - u) - 12.0 * u
    return (x_base, y, z, foot_yaw, pitch)


def foot_stride_backward(phase, x_base, stride_half=0.26, lift_height=0.14, foot_yaw=0.0):
    """Retroceso tactico hacia +Y manteniendo cuerpo y mirada hacia el enemigo (-Y)."""
    p = phase % 1.0
    stance_end = 0.48
    if p <= stance_end:
        u = p / stance_end
        # En retroceso, el pie aterriza atras (+Y) y empuja hacia adelante (-Y)
        y = stride_half - (2.0 * stride_half) * u
        z = 0.102
        pitch = 10.0 * (1.0 - u) - 10.0 * u
    else:
        u = (p - stance_end) / (1.0 - stance_end)
        s = rig.ease_value(u, "smooth")
        y = -stride_half + (2.0 * stride_half) * s
        z = 0.102 + lift_height * math.sin(math.pi * u)
        pitch = -8.0 * (1.0 - u) + 10.0 * u
    return (x_base, y, z, foot_yaw, pitch)


def foot_stride_lateral(phase, x_center, y_base, dir_x, stride_half=0.20, lift_height=0.14, foot_yaw=0.0):
    """
    Paso lateral agil para Lock-On strafe:
      dir_x = +1.0 (strafe izquierda del heroe, +X en Blender)
      dir_x = -1.0 (strafe derecha del heroe, -X en Blender)
    """
    p = phase % 1.0
    stance_end = 0.50
    if p <= stance_end:
        u = p / stance_end
        # Aterriza en direccion de avance (+dir_x) y empuja hacia lado opuesto (-dir_x)
        x = x_center + dir_x * (stride_half - 2.0 * stride_half * u)
        z = 0.102
        pitch = 4.0 * math.sin(math.pi * u)
    else:
        u = (p - stance_end) / (1.0 - stance_end)
        s = rig.ease_value(u, "smooth")
        x = x_center + dir_x * (-stride_half + 2.0 * stride_half * s)
        z = 0.102 + lift_height * math.sin(math.pi * u)
        pitch = 6.0 * math.sin(math.pi * u)
    return (x, y_base, z, foot_yaw, pitch)


# ------------------------------------------------------------------------------
# 1. KATANA RUN FORWARD (18 frames @ 30 FPS = 0.60s loop, sprint estilo Sekiro!)
# ------------------------------------------------------------------------------
def build_katana_run_fwd(arm):
    total_frames = 18
    scene = bpy.context.scene
    scene.render.fps = 30
    scene.frame_start = 1
    scene.frame_end = total_frames

    if arm.animation_data is None:
        arm.animation_data_create()
    action = bpy.data.actions.new(name="Katana_Run_Fwd")
    arm.animation_data.action = action

    for f in range(1, total_frames + 1):
        p = (f - 1) / float(total_frames)  # 0 .. 17/18 (loop perfecto)
        ang = 2.0 * math.pi * p

        # Rebote vertical de doble frecuencia (2 pasos por ciclo: bajo en apoyo, alto en empuje!)
        bounce = math.sin(2.0 * ang - 1.15)
        stride_sin = math.sin(ang)       # +1 cuando pierna derecha va al frente
        stride_cos = math.cos(ang)
        arm_lag = math.sin(ang - 0.35)   # Pequeño desfase organico en brazos

        # Pies alternos en contrafase exacta (0.5)
        rf = foot_stride_forward(p,         x_base=-0.145, stride_half=0.34, lift_height=0.22, foot_yaw=-4.0)
        lf = foot_stride_forward(p + 0.50,  x_base= 0.145, stride_half=0.34, lift_height=0.22, foot_yaw= 4.0)

        # Cadera baja atletica con balanceo lateral y contrarrotacion opuesta al pecho
        hip_z = 0.785 + 0.036 * bounce
        hip_x = 0.022 * stride_cos
        hip_y = -0.035 + 0.014 * bounce

        hip_rot = (10.0 + 2.0 * bounce, -10.0 * stride_cos, 4.5 * stride_cos)
        # Torso inclinado hacia adelante (~22°) + contrarrotacion natural + leve apertura derecha para la katana
        spine_rot = (20.0 + 2.5 * bounce, -8.0 + 13.0 * stride_cos, -3.5 * stride_cos)

        # Mano derecha lleva la KATANA baja y pegada al costado derecho (brazo natural hacia abajo-atras, cero "codo salido"!)
        rh_pos = (
            -0.25 - 0.018 * arm_lag,
             0.05 - 0.060 * arm_lag,
             0.79 + 0.032 * bounce,
        )
        rh_pole = (-0.30, 0.36, 0.86)
        blade_dir = (
            -0.28 - 0.04 * arm_lag,
             0.90,
             0.32 + 0.06 * bounce,
        )

        # Mano izquierda libre balanceandose atleticamente en contrafase a la pierna izquierda!
        # Cuando pierna derecha esta delante (p~0, stride_cos=+1), brazo izquierdo va ADELANTE (-Y)!
        lh_swing = math.cos(ang - 0.25)
        lh_pos = (
            0.24 - 0.03 * lh_swing,
            -0.14 - 0.24 * lh_swing,
            0.94 + 0.07 * max(0.0, lh_swing) + 0.025 * bounce,
        )
        lh_pole = (0.34, 0.28 - 0.10 * lh_swing, 0.86)
        lh_dir = (-0.12, -0.88 - 0.10 * lh_swing, 0.35 * lh_swing - 0.15)

        pose = {
            "hip_pos": (hip_x, hip_y, hip_z),
            "hip_rot": hip_rot,
            "spine_rot": spine_rot,
            "left_foot": lf,
            "right_foot": rf,
            "rh_pos": rh_pos,
            "rh_pole": rh_pole,
            "blade_dir": blade_dir,
            "blade_edge": (-0.2, 0.2, 0.95),
            "lh_pole": lh_pole,
            "left_hand_free_pos": lh_pos,
            "left_hand_free_dir": lh_dir,
            "head_pitch": -4.0 - 1.5 * bounce,
            "head_roll": -1.5 * stride_cos,
            "head_weight": 0.92,
        }

        scene.frame_set(f)
        rig.apply_fullbody_pose(arm, pose)
        rig.keyframe_all_bones(arm, f)

    return action, total_frames


# ------------------------------------------------------------------------------
# 2 & 3. LOCK-ON STRAFE LEFT / RIGHT (20 frames loop, guardia Chudan firme!)
# ------------------------------------------------------------------------------
def build_katana_strafe(arm, action_name, dir_x):
    total_frames = 20
    scene = bpy.context.scene
    scene.render.fps = 30
    scene.frame_start = 1
    scene.frame_end = total_frames

    if arm.animation_data is None:
        arm.animation_data_create()
    action = bpy.data.actions.new(name=action_name)
    arm.animation_data.action = action

    for f in range(1, total_frames + 1):
        p = (f - 1) / float(total_frames)
        ang = 2.0 * math.pi * p
        bounce = math.sin(2.0 * ang - 1.0)
        sway = math.sin(ang)

        lf = foot_stride_lateral(p,        x_center= 0.19, y_base=-0.16, dir_x=dir_x, stride_half=0.18, lift_height=0.14, foot_yaw= 10.0)
        rf = foot_stride_lateral(p + 0.50, x_center=-0.20, y_base= 0.17, dir_x=dir_x, stride_half=0.18, lift_height=0.14, foot_yaw=-26.0)

        pose = dict(POSE_CHUDAN)
        pose["hip_pos"] = (
            0.01 + dir_x * 0.03 + 0.018 * sway,
            0.01,
            0.785 + 0.022 * bounce,
        )
        # Inclinacion lateral agil hacia la direccion del desplazamiento (dir_x=+1 izq -> roll negativo!)
        pose["hip_rot"] = (8.0 + 1.5 * bounce, -14.0 + 4.0 * sway, -dir_x * 5.0)
        pose["spine_rot"] = (16.0 + 1.5 * bounce, 12.0 - 4.0 * sway, -dir_x * 6.0)
        pose["left_foot"] = lf
        pose["right_foot"] = rf
        pose["rh_pos"] = (
            POSE_CHUDAN["rh_pos"][0] + dir_x * 0.025 + 0.012 * sway,
            POSE_CHUDAN["rh_pos"][1] - 0.015,
            POSE_CHUDAN["rh_pos"][2] - 0.02 + 0.018 * bounce,
        )
        pose["blade_dir"] = (
            POSE_CHUDAN["blade_dir"][0] - dir_x * 0.05,
            POSE_CHUDAN["blade_dir"][1],
            POSE_CHUDAN["blade_dir"][2] + 0.03 * bounce,
        )
        pose["head_roll"] = dir_x * 3.0

        scene.frame_set(f)
        rig.apply_fullbody_pose(arm, pose)
        rig.keyframe_all_bones(arm, f)

    return action, total_frames


# ------------------------------------------------------------------------------
# 4. LOCK-ON BACKPEDAL (20 frames loop, retroceso tactico en guardia Chudan!)
# ------------------------------------------------------------------------------
def build_katana_run_back(arm):
    total_frames = 20
    scene = bpy.context.scene
    scene.render.fps = 30
    scene.frame_start = 1
    scene.frame_end = total_frames

    if arm.animation_data is None:
        arm.animation_data_create()
    action = bpy.data.actions.new(name="Katana_Run_Back")
    arm.animation_data.action = action

    for f in range(1, total_frames + 1):
        p = (f - 1) / float(total_frames)
        ang = 2.0 * math.pi * p
        bounce = math.sin(2.0 * ang - 1.0)
        stride_cos = math.cos(ang)

        rf = foot_stride_backward(p,        x_base=-0.165, stride_half=0.25, lift_height=0.14, foot_yaw=-14.0)
        lf = foot_stride_backward(p + 0.50, x_base= 0.165, stride_half=0.25, lift_height=0.14, foot_yaw= 10.0)

        pose = dict(POSE_CHUDAN)
        pose["hip_pos"] = (0.015 * stride_cos, 0.03, 0.785 + 0.024 * bounce)
        pose["hip_rot"] = (9.0 + 1.5 * bounce, -12.0 + 6.0 * stride_cos, 2.5 * stride_cos)
        pose["spine_rot"] = (17.0 + 2.0 * bounce, 10.0 - 5.0 * stride_cos, -2.0 * stride_cos)
        pose["left_foot"] = lf
        pose["right_foot"] = rf
        pose["rh_pos"] = (
            POSE_CHUDAN["rh_pos"][0] + 0.012 * stride_cos,
            POSE_CHUDAN["rh_pos"][1] - 0.02,
            POSE_CHUDAN["rh_pos"][2] - 0.015 + 0.020 * bounce,
        )
        pose["blade_dir"] = (
            POSE_CHUDAN["blade_dir"][0] - 0.04,
            POSE_CHUDAN["blade_dir"][1],
            POSE_CHUDAN["blade_dir"][2] + 0.04 * bounce,
        )

        scene.frame_set(f)
        rig.apply_fullbody_pose(arm, pose)
        rig.keyframe_all_bones(arm, f)

    return action, total_frames


# ------------------------------------------------------------------------------
# 5. KATANA DASH / PASO RASANTE EXPLOSIVO (14 frames = 0.47s, burst @ F1-F7!)
# ------------------------------------------------------------------------------
def build_katana_dash(arm):
    # F3: IMPULSO RASANTE MAXIMO (agachado aerodinamico, brazo derecho extendido natural atras con katana!)
    pose_dash_burst = {
        "hip_pos": (-0.02, -0.08, 0.675),
        "hip_rot": (22.0, -16.0, 2.0),
        "spine_rot": (28.0, 12.0, 2.0),
        "left_foot": (0.16, -0.32, 0.105, 6.0, -8.0),      # Pierna delantera impulsando firme
        "right_foot": (-0.18, 0.36, 0.175, -12.0, 28.0),   # Pierna trasera extendida en vuelo!
        "rh_pos": (-0.27, 0.16, 0.72),
        "rh_pole": (-0.30, 0.42, 0.80),
        "blade_dir": (-0.24, 0.94, 0.22),                  # Katana horizontal hacia atras cortando el viento!
        "blade_edge": (-0.2, 0.2, 0.96),
        "lh_pole": (0.34, 0.06, 0.82),
        "left_hand_free_pos": (0.22, -0.44, 0.84),         # Mano izquierda extendida adelante para equilibrio!
        "left_hand_free_dir": (-0.18, -0.94, -0.26),
        "head_pitch": -14.0,
        "head_roll": 0.0,
        "head_weight": 0.92,
    }

    # F6: DESLIZAMIENTO AERODINAMICO (cambio sutil de zancada manteniendo silueta baja y feroz!)
    pose_dash_glide = {
        "hip_pos": (0.01, -0.10, 0.690),
        "hip_rot": (20.0, 12.0, -2.0),
        "spine_rot": (26.0, -8.0, -2.0),
        "left_foot": (0.16, 0.28, 0.165, 10.0, 24.0),
        "right_foot": (-0.17, -0.34, 0.105, -8.0, -8.0),
        "rh_pos": (-0.27, 0.14, 0.74),
        "rh_pole": (-0.30, 0.40, 0.82),
        "blade_dir": (-0.26, 0.93, 0.24),
        "blade_edge": (-0.2, 0.2, 0.96),
        "lh_pole": (0.36, 0.12, 0.82),
        "left_hand_free_pos": (0.24, -0.32, 0.83),
        "left_hand_free_dir": (-0.10, -0.92, -0.35),
        "head_pitch": -12.0,
        "head_roll": 0.0,
        "head_weight": 0.92,
    }

    # F9: FRENADO FIRME (planta pie delantero, recupera el mango con la mano izquierda!)
    pose_dash_brake = {
        "hip_pos": (0.01, -0.05, 0.745),
        "hip_rot": (12.0, -10.0, 0.0),
        "spine_rot": (20.0, 10.0, 1.0),
        "left_foot": (0.18, -0.24, 0.102, 8.0),
        "right_foot": (-0.21, 0.20, 0.102, -28.0),
        "rh_pos": (-0.18, -0.32, 0.95),
        "rh_pole": (-0.48, 0.04, 0.86),
        "blade_dir": (-0.36, -0.78, 0.50),
        "blade_edge": (-0.15, -0.96, 0.20),
        "lh_pole": (0.40, -0.08, 0.86),
        "left_grip_offset": -0.095,
        "head_pitch": -7.0,
        "head_roll": 1.0,
    }

    # Pose inicial puente con mano libre para interpolacion limpia hacia dash_burst
    pose_start_free = dict(POSE_CHUDAN)
    pose_start_free["left_hand_free_pos"] = (0.06, -0.31, 0.99)
    pose_start_free["left_hand_free_dir"] = (-0.24, -0.84, 0.49)

    pose_brake_free = dict(pose_dash_brake)
    pose_brake_free["left_hand_free_pos"] = (-0.08, -0.25, 0.90)
    pose_brake_free["left_hand_free_dir"] = (-0.36, -0.78, 0.50)

    segments = [
        (1,  3,  pose_start_free, pose_dash_burst, "snap",     (-0.04, 0.04, -0.04), 0.15, 0.0,  0.04),
        (3,  6,  pose_dash_burst, pose_dash_glide, "smooth",   (0.0, 0.0, 0.0),      0.0,  0.05, 0.05),
        (6,  9,  pose_dash_glide, pose_brake_free, "ease_out", (-0.05, -0.06, 0.02), 0.0,  0.04, 0.04),
        (9,  14, pose_dash_brake, POSE_CHUDAN,     "smoother", (0.0, 0.0, 0.0),      0.0,  0.0,  0.0),
    ]
    return rig.bake_segment_sequence(arm, "Katana_Dash", segments, 14), 14


def render_contact_frames(arm, cam_obj, actions_dict):
    scene = bpy.context.scene
    target_mid = (0.0, -0.02, 0.92)
    cam_34 = (-1.95, -2.35, 1.38)
    cam_side = (-2.95, 0.05, 1.15)
    cam_ots = (-0.58, 1.85, 1.58)
    tgt_ots = (-0.42, -1.50, 1.28)

    def shoot(action_name, frame, out_name, view="34"):
        act, _ = actions_dict[action_name]
        arm.animation_data.action = act
        if hasattr(arm.animation_data, "action_slot") and hasattr(act, "slots") and len(act.slots) > 0:
            arm.animation_data.action_slot = act.slots[0]
        scene.frame_set(frame)
        bpy.context.view_layer.update()
        if view == "ots":
            rig.aim_camera(cam_obj, cam_ots, tgt_ots)
        elif view == "side":
            rig.aim_camera(cam_obj, cam_side, target_mid)
        else:
            rig.aim_camera(cam_obj, cam_34, target_mid)
        scene.render.filepath = os.path.join(PREVIEW_DIR, out_name)
        bpy.ops.render.render(write_still=True)

    # Run Forward (3/4, Side, Mid-Stride, OTS)
    shoot("Katana_Run_Fwd", 1,  "01_run_f01_34.png", "34")
    shoot("Katana_Run_Fwd", 5,  "01_run_f05_side.png", "side")
    shoot("Katana_Run_Fwd", 10, "01_run_f10_34.png", "34")
    shoot("Katana_Run_Fwd", 1,  "01_run_f01_ots.png", "ots")

    # Dash (Launch F3 3/4, Side, Glide F6, OTS)
    shoot("Katana_Dash", 3, "02_dash_f03_34.png", "34")
    shoot("Katana_Dash", 3, "02_dash_f03_side.png", "side")
    shoot("Katana_Dash", 6, "02_dash_f06_34.png", "34")
    shoot("Katana_Dash", 3, "02_dash_f03_ots.png", "ots")

    # Strafes & Backpedal (Lock-On)
    shoot("Katana_Strafe_Left",  6, "03_strafe_l_34.png", "34")
    shoot("Katana_Strafe_Right", 6, "04_strafe_r_34.png", "34")
    shoot("Katana_Run_Back",     6, "05_run_back_34.png", "34")
    shoot("Katana_Strafe_Left",  6, "03_strafe_l_ots.png", "ots")


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=rig.PLAYER_RIGGED_FBX)

    arm = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
    if arm is None:
        raise RuntimeError("No se encontro Armature en Player_Hero_Rigged.fbx")

    actions_dict = {}
    for name, res in [
        ("Katana_Run_Fwd",      build_katana_run_fwd(arm)),
        ("Katana_Strafe_Left",  build_katana_strafe(arm, "Katana_Strafe_Left", +1.0)),
        ("Katana_Strafe_Right", build_katana_strafe(arm, "Katana_Strafe_Right", -1.0)),
        ("Katana_Run_Back",     build_katana_run_back(arm)),
        ("Katana_Dash",         build_katana_dash(arm)),
    ]:
        act, n_frames = res
        act.use_fake_user = True
        actions_dict[name] = (act, n_frames)

    # Exportar los 5 FBX limpios (SOLO Armature, Pose T en Frame 0 + NLA!)
    for act_name, (act, n_frames) in actions_dict.items():
        out_path = os.path.join(rig.CUSTOM_ANIM_DIR, f"Player_Hero@{act_name}.fbx")
        rig.export_action_fbx_clean(arm, act, out_path, n_frames)

    rig.attach_katana_to_rig(arm)
    rig.recolor_hero_and_katana()
    cam_obj = rig.setup_preview_studio(res_x=448, res_y=448)

    run_act = actions_dict["Katana_Run_Fwd"][0]
    arm.animation_data.action = run_act
    if hasattr(arm.animation_data, "action_slot") and hasattr(run_act, "slots") and len(run_act.slots) > 0:
        arm.animation_data.action_slot = run_act.slots[0]
    bpy.context.scene.frame_set(1)
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)
    print(f"Saved editable Block 2 .blend: {BLEND_OUT}")

    render_contact_frames(arm, cam_obj, actions_dict)
    print("Done generating and rendering all 5 Block 2 locomotion animations!")


if __name__ == "__main__":
    main()
