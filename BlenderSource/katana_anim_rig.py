import math
import os
import bpy
from mathutils import Euler, Matrix, Quaternion, Vector

# ==============================================================================
# KatanaDungeon - Motor Reutilizable de Animacion Organica Full-Body IK (Blender)
# Caracteristicas diseñadas para eliminar el aspecto robotico:
#   1. 2-Bone Leg IK + Foot Plant real: pies anclados al suelo Z=0 sin deslizamiento.
#   2. 2-Bone Arm IK + Agarre real a 2 manos sobre la tsuka de la katana.
#   3. Claviculas (Shoulders) dinamicas que acompañan la altura/alcance del brazo.
#   4. Head Look-At en espacio mundo: mirada clavada en el enemigo incluso al girar 45°.
#   5. Cadena Cinetica escalonada (hips -> spine -> arms -> blade) y arcos reales 3D.
#   6. Exportacion FBX Unity Humanoid (Pose T pura en Frame 0 + NLA desde Frame 1).
# ==============================================================================

PROJECT_ROOT = r"C:\ProyectosUnity\KatanaDungeon"
PLAYER_RIGGED_FBX = os.path.join(PROJECT_ROOT, "Assets", "_Project", "Models", "Player", "Player_Hero_Rigged.fbx")
KATANA_FBX = os.path.join(PROJECT_ROOT, "Assets", "_Project", "Models", "Katana_Hero.fbx")
CUSTOM_ANIM_DIR = os.path.join(PROJECT_ROOT, "Assets", "_Project", "Animations", "Player", "Custom")


def srgb_to_linear(c):
    def ch(v):
        return v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4
    return (ch(c[0]), ch(c[1]), ch(c[2]), 1.0)


def hex_rgba(hex_str):
    hex_str = hex_str.lstrip("#")
    r = int(hex_str[0:2], 16) / 255.0
    g = int(hex_str[2:4], 16) / 255.0
    b = int(hex_str[4:6], 16) / 255.0
    return srgb_to_linear((r, g, b))


def recolor_hero_and_katana():
    palette = {
        "Mat_Skin": ("#E4AF86", 0.76, 0.0),
        "Mat_Crimson": ("#981E24", 0.80, 0.0),
        "Mat_CrimsonDark": ("#681318", 0.82, 0.0),
        "Mat_NavyDark": ("#28354A", 0.82, 0.0),
        "Mat_Charcoal": ("#1F2127", 0.80, 0.0),
        "Mat_MetalLight": ("#9AA3AE", 0.38, 0.55),
        "Mat_Bandage": ("#DFD7C8", 0.85, 0.0),
        "Mat_Gold": ("#CFA042", 0.35, 0.65),
        "Mat_Hair": ("#362218", 0.82, 0.0),
        "Mat_EyeWhite": ("#F7F7F4", 0.25, 0.0),
        "Mat_EyePupil": ("#14151A", 0.20, 0.0),
        "Mat_Katana_Charcoal": ("#1F2127", 0.78, 0.10),
        "Mat_Katana_Crimson": ("#981E24", 0.72, 0.05),
        "Mat_Katana_CrimsonDark": ("#681318", 0.75, 0.05),
        "Mat_Katana_Gold": ("#CFA042", 0.32, 0.72),
        "Mat_Katana_BladeSteel": ("#76818F", 0.34, 0.80),
        "Mat_Katana_BladeEdge": ("#DCE3EC", 0.20, 0.88),
    }
    for mat in bpy.data.materials:
        base_name = mat.name.split(".")[0]
        if base_name in palette:
            hex_c, rough, metal = palette[base_name]
            bsdf = mat.node_tree.nodes.get("Principled BSDF") if mat.node_tree else None
            if bsdf:
                bsdf.inputs["Base Color"].default_value = hex_rgba(hex_c)
                bsdf.inputs["Roughness"].default_value = rough
                bsdf.inputs["Metallic"].default_value = metal


def deg_q(rx, ry, rz, order="XYZ"):
    return Euler((math.radians(rx), math.radians(ry), math.radians(rz)), order).to_quaternion()


def set_pose_bone_rot(arm, bone_name, rx, ry, rz):
    pb = arm.pose.bones.get(bone_name)
    if pb is None:
        return
    pb.rotation_mode = "QUATERNION"
    pb.rotation_quaternion = deg_q(rx, ry, rz)


def make_basis_from_y_and_z_hint(y_dir, z_hint):
    """Matriz 3x3 ortonormal derecha: col0 = X, col1 = Y (= y_dir), col2 = Z (alineado a z_hint)."""
    y = y_dir.normalized()
    z = z_hint - y * z_hint.dot(y)
    if z.length < 1e-5:
        fallback = Vector((0.0, 0.0, 1.0)) if abs(y.z) < 0.9 else Vector((1.0, 0.0, 0.0))
        z = fallback - y * fallback.dot(y)
    z.normalize()
    x = y.cross(z).normalized()
    z = x.cross(y).normalized()
    return Matrix((
        (x.x, y.x, z.x),
        (x.y, y.y, z.y),
        (x.z, y.z, z.z),
    ))


def set_bone_world_orientation(arm, pb, y_dir_world, z_hint_world):
    """Orienta un PoseBone en espacio mundo preservando su longitud y posicion local."""
    bpy.context.view_layer.update()
    r_world = make_basis_from_y_and_z_hint(y_dir_world, z_hint_world)
    r_arm = arm.matrix_world.to_3x3().inverted() @ r_world
    m_arm = Matrix.Translation(pb.head) @ r_arm.to_4x4()
    pb.rotation_mode = "QUATERNION"
    pb.matrix = m_arm
    pb.location = Vector((0.0, 0.0, 0.0))
    pb.scale = Vector((1.0, 1.0, 1.0))
    bpy.context.view_layer.update()


def solve_two_bone_ik(arm, upper_name, lower_name, end_name, target_world, pole_world, end_y_world=None, end_z_hint=None, z_sign=1.0):
    """Solver analitico 2-bone IK generico (sirve tanto para brazos como para piernas!)."""
    upper = arm.pose.bones.get(upper_name)
    lower = arm.pose.bones.get(lower_name)
    end_b = arm.pose.bones.get(end_name)
    if not upper or not lower or not end_b:
        return

    bpy.context.view_layer.update()
    s_pos = arm.matrix_world @ upper.head
    l1 = (arm.matrix_world @ upper.tail - s_pos).length
    l2 = (arm.matrix_world @ lower.tail - arm.matrix_world @ lower.head).length

    to_target = target_world - s_pos
    dist = to_target.length
    max_reach = (l1 + l2) * 0.993
    min_reach = abs(l1 - l2) + 0.03
    dist = max(min_reach, min(max_reach, dist))

    u = to_target.normalized() if to_target.length > 1e-5 else Vector((0.0, 0.0, -1.0))
    to_pole = pole_world - s_pos
    p_perp = to_pole - u * to_pole.dot(u)
    if p_perp.length < 1e-5:
        p_perp = Vector((0.0, -1.0, 0.0))
    p_perp.normalize()

    cos_a = max(-1.0, min(1.0, (l1 * l1 + dist * dist - l2 * l2) / (2.0 * l1 * dist)))
    sin_a = math.sqrt(max(0.0, 1.0 - cos_a * cos_a))

    mid_pos = s_pos + u * (l1 * cos_a) + p_perp * (l1 * sin_a)

    upper_dir = (mid_pos - s_pos).normalized()
    lower_dir = (target_world - mid_pos).normalized()

    z_ref = p_perp * z_sign
    set_bone_world_orientation(arm, upper, upper_dir, z_ref)
    set_bone_world_orientation(arm, lower, lower_dir, z_ref)

    if end_y_world is not None:
        z_hint = end_z_hint if end_z_hint is not None else Vector((0.0, -1.0, 0.0))
        set_bone_world_orientation(arm, end_b, end_y_world, z_hint)
    else:
        set_bone_world_orientation(arm, end_b, lower_dir, z_ref)


def solve_leg_planted(arm, side, ankle_world, foot_yaw_deg, knee_out_bias=0.06, foot_pitch_deg=0.0):
    """
    Resuelve pierna completa (UpLeg -> Leg -> Foot -> ToeBase) manteniendo el pie plantado
    en 'ankle_world' (Z=0.102 es plano en el suelo) mirando hacia 'foot_yaw_deg' (0° = -Y frente).
    """
    up_name = f"mixamorig:{side}UpLeg"
    lo_name = f"mixamorig:{side}Leg"
    ft_name = f"mixamorig:{side}Foot"
    toe_name = f"mixamorig:{side}ToeBase"

    yaw = math.radians(foot_yaw_deg)
    # 0° apunta a -Y; +yaw gira hacia la izquierda (+X); -yaw gira hacia la derecha (-X)
    fwd = Vector((math.sin(yaw), -math.cos(yaw), 0.0)).normalized()
    side_sign = 1.0 if side == "Left" else -1.0
    lat = Vector((math.cos(yaw), math.sin(yaw), 0.0)) * side_sign

    # Polo de la rodilla: adelante siguiendo la direccion del pie + leve apertura natural
    up_pb = arm.pose.bones.get(up_name)
    bpy.context.view_layer.update()
    hip_pos = arm.matrix_world @ up_pb.head
    mid_z = 0.5 * (hip_pos.z + ankle_world.z)
    knee_pole = Vector((0.5 * (hip_pos.x + ankle_world.x), 0.5 * (hip_pos.y + ankle_world.y), mid_z)) + fwd * 0.65 + lat * knee_out_bias

    # Ejes exactos de LeftFoot/RightFoot verificados en Player_Hero_Rigged.fbx:
    # rest Y = 0.68 * fwd - 0.74 * up, rest Z = 0.74 * fwd + 0.68 * up
    pitch = math.radians(foot_pitch_deg)
    c_p, s_p = math.cos(pitch), math.sin(pitch)
    fwd_p = (fwd * c_p + Vector((0.0, 0.0, s_p))).normalized()
    up_p = (-fwd * s_p + Vector((0.0, 0.0, c_p))).normalized()

    foot_y = (fwd_p * 0.68 - up_p * 0.74).normalized()
    foot_z = (fwd_p * 0.74 + up_p * 0.68).normalized()

    solve_two_bone_ik(
        arm, up_name, lo_name, ft_name,
        target_world=Vector(ankle_world),
        pole_world=knee_pole,
        end_y_world=foot_y,
        end_z_hint=foot_z,
        z_sign=1.0,  # En Mixamo Legs, Z local apunta hacia adelante (+polo de rodilla)
    )

    toe_pb = arm.pose.bones.get(toe_name)
    if toe_pb is not None:
        set_bone_world_orientation(arm, toe_pb, fwd, Vector((0.0, 0.0, 1.0)))


def solve_head_look_at(arm, look_target_world, head_roll_deg=0.0, head_pitch_bias_deg=0.0, weight=0.88):
    """Mantiene la mirada del samurai clavada en el oponente aun cuando el torso gira 45°."""
    neck = arm.pose.bones.get("mixamorig:Neck")
    head = arm.pose.bones.get("mixamorig:Head")
    if not neck or not head:
        return

    bpy.context.view_layer.update()
    head_pos = arm.matrix_world @ head.head
    to_tgt = Vector(look_target_world) - head_pos
    if to_tgt.length < 0.05:
        return
    to_tgt.normalize()

    # Aplicar inclinacion vertical sutil (ej. barbilla ligeramente baja en guardia feroz)
    pitch = math.radians(head_pitch_bias_deg)
    desired_fwd = Vector((to_tgt.x, to_tgt.y, to_tgt.z + math.sin(pitch))).normalized()
    roll = math.radians(head_roll_deg)
    desired_up = Vector((math.sin(roll), 0.0, math.cos(roll))).normalized()

    # En Mixamo Head/Neck: Y_bone = +Z (arriba), Z_bone = -Y (frente donde miran los ojos!)
    # Interpolar parcialmente en Neck (35%) y luego completar en Head (65%)
    for pb, frac in ((neck, 0.35 * weight), (head, 0.75 * weight)):
        bpy.context.view_layer.update()
        cur_m = (arm.matrix_world @ pb.matrix).to_3x3().normalized()
        cur_q = cur_m.to_quaternion()
        tgt_m = make_basis_from_y_and_z_hint(desired_up, desired_fwd)
        tgt_q = tgt_m.to_quaternion()
        blended_m = cur_q.slerp(tgt_q, frac).to_matrix()
        r_arm = arm.matrix_world.to_3x3().inverted() @ blended_m
        pb.rotation_mode = "QUATERNION"
        pb.matrix = Matrix.Translation(pb.head) @ r_arm.to_4x4()
        pb.location = Vector((0.0, 0.0, 0.0))
        pb.scale = Vector((1.0, 1.0, 1.0))
    bpy.context.view_layer.update()


def apply_clavicle_drive(arm, side, hand_target_world):
    """Eleva/proyecta suavemente la clavicula (Shoulder) segun la posicion de la mano."""
    sh_name = f"mixamorig:{side}Shoulder"
    sh = arm.pose.bones.get(sh_name)
    if sh is None:
        return

    # Altura relativa respecto a hombro en reposo (~1.26m) y alcance frontal (-Y)
    dz = max(-0.22, min(0.42, hand_target_world.z - 1.24))
    dy = max(-0.30, min(0.40, -hand_target_world.y - 0.18))

    # Verificado con bases mundo de Player_Hero_Rigged:
    # rx negativo eleva ambos hombros (+Z); rz +/- proyecta hacia adelante (-Y)
    side_sign = 1.0 if side == "Left" else -1.0
    elev_deg = dz * 24.0
    protract_deg = dy * 16.0
    set_pose_bone_rot(arm, sh_name, -elev_deg, 0.0, side_sign * protract_deg)


def reset_pose(arm):
    for pb in arm.pose.bones:
        pb.rotation_mode = "QUATERNION"
        pb.rotation_quaternion = Quaternion((1.0, 0.0, 0.0, 0.0))
        pb.location = Vector((0.0, 0.0, 0.0))
        pb.scale = Vector((1.0, 1.0, 1.0))


def apply_fullbody_pose(arm, pose):
    """
    Aplica una pose organica completa con:
      - Hips (posicion mundo XY/Z + rotacion pitch/yaw/roll)
      - Columna distribuida en 3 vertebras (Spine, Spine1, Spine2) con curvatura natural
      - Piernas IK con pies plantados al suelo sin deslizamiento
      - Claviculas automaticas + Brazo Derecho IK + orientacion exacta de la Katana
      - Mano Izquierda fija sobre el mango inferior (tsuka) O libre (para 1 mano / hit react)
      - Mirada fija en el enemigo (Head Look-At)
    """
    reset_pose(arm)

    # 1. Cadera (Hips): posicion y orientacion raiz
    hips = arm.pose.bones.get("mixamorig:Hips")
    hip_pos = Vector(pose["hip_pos"])  # Ej. (0.0, 0.0, 0.84) donde 0.90 es reposo erguido
    hip_rot = pose["hip_rot"]          # (pitch_fwd, yaw_left, roll)
    set_pose_bone_rot(arm, "mixamorig:Hips", hip_rot[0], hip_rot[1], hip_rot[2])
    bpy.context.view_layer.update()

    if hips is not None:
        rest_head_w = arm.matrix_world @ hips.bone.head_local
        delta_w = hip_pos - rest_head_w
        rest_m3 = (arm.matrix_world @ hips.bone.matrix_local).to_3x3()
        hips.location = rest_m3.inverted() @ delta_w

    # 2. Columna organica (distribuida 28% / 36% / 36% en Spine -> Spine1 -> Spine2)
    sp = pose["spine_rot"]  # (pitch_fwd, yaw_left, roll)
    set_pose_bone_rot(arm, "mixamorig:Spine",  sp[0] * 0.28, sp[1] * 0.28, sp[2] * 0.28)
    set_pose_bone_rot(arm, "mixamorig:Spine1", sp[0] * 0.36, sp[1] * 0.36, sp[2] * 0.36)
    set_pose_bone_rot(arm, "mixamorig:Spine2", sp[0] * 0.36, sp[1] * 0.36, sp[2] * 0.36)
    bpy.context.view_layer.update()

    # 3. Piernas con IK real y pies plantados
    lf = pose["left_foot"]   # (x, y, z, yaw_deg) o (x, y, z, yaw_deg, pitch_deg)
    rf = pose["right_foot"]
    solve_leg_planted(arm, "Left",  Vector(lf[:3]), lf[3], knee_out_bias=0.07, foot_pitch_deg=lf[4] if len(lf) > 4 else 0.0)
    solve_leg_planted(arm, "Right", Vector(rf[:3]), rf[3], knee_out_bias=0.07, foot_pitch_deg=rf[4] if len(rf) > 4 else 0.0)

    # 4. Clavicula + Brazo Derecho + Katana
    rh_target = Vector(pose["rh_pos"])
    rh_pole = Vector(pose["rh_pole"])
    blade_dir = Vector(pose["blade_dir"]).normalized()
    blade_edge = Vector(pose.get("blade_edge", (0.0, -1.0, 0.0))).normalized()

    apply_clavicle_drive(arm, "Right", rh_target)
    solve_two_bone_ik(
        arm,
        "mixamorig:RightArm",
        "mixamorig:RightForeArm",
        "mixamorig:RightHand",
        target_world=rh_target,
        pole_world=rh_pole,
        end_y_world=blade_dir,
        end_z_hint=blade_edge,
        z_sign=1.0,
    )

    # 5. Clavicula + Brazo Izquierdo (2 manos en la tsuka o posicion independiente)
    bpy.context.view_layer.update()
    lh_pole = Vector(pose["lh_pole"])
    if pose.get("left_hand_free_pos") is not None:
        lh_target = Vector(pose["left_hand_free_pos"])
        lh_y = Vector(pose.get("left_hand_free_dir", (0.2, -0.8, -0.5))).normalized()
    else:
        rh_pb = arm.pose.bones.get("mixamorig:RightHand")
        actual_rh_head = arm.matrix_world @ rh_pb.head
        grip_offset = pose.get("left_grip_offset", -0.095)
        lh_target = actual_rh_head + blade_dir * grip_offset
        lh_y = blade_dir

    apply_clavicle_drive(arm, "Left", lh_target)
    solve_two_bone_ik(
        arm,
        "mixamorig:LeftArm",
        "mixamorig:LeftForeArm",
        "mixamorig:LeftHand",
        target_world=lh_target,
        pole_world=lh_pole,
        end_y_world=lh_y,
        end_z_hint=blade_edge,
        z_sign=1.0,
    )

    # 6. Mirada samurai enfocada hacia el enemigo (Neck + Head)
    look_tgt = pose.get("look_target", (0.0, -4.2, 1.42))
    head_roll = pose.get("head_roll", 0.0)
    head_pitch = pose.get("head_pitch", -4.0)
    head_weight = pose.get("head_weight", 0.90)
    solve_head_look_at(arm, look_tgt, head_roll_deg=head_roll, head_pitch_bias_deg=head_pitch, weight=head_weight)


# ==============================================================================
# INTERPOLACION ORGANICA CON CADENA CINETICA Y ARCOS 3D
# ==============================================================================

def ease_value(t, mode="smooth"):
    t = max(0.0, min(1.0, t))
    if mode == "linear":
        return t
    if mode == "smooth":
        return t * t * (3.0 - 2.0 * t)
    if mode == "smoother":
        return t * t * t * (t * (t * 6.0 - 15.0) + 10.0)
    if mode == "ease_in":
        return t * t * t
    if mode == "ease_out":
        u = 1.0 - t
        return 1.0 - u * u * u
    if mode == "snap":
        # Arranque explosivo estilo Sekiro con desaceleracion seca al final del tajo!
        u = 1.0 - t
        return 1.0 - u * u * u * u
    if mode == "whip":
        # Anticipacion breve contenida seguida de aceleracion brutal en el centro
        if t < 0.35:
            u = t / 0.35
            return 0.12 * (u * u)
        u = (t - 0.35) / 0.65
        return 0.12 + 0.88 * (1.0 - (1.0 - u) ** 3)
    return t * t * (3.0 - 2.0 * t)


def lerp_tuple(a, b, t):
    return tuple(a[i] + (b[i] - a[i]) * t for i in range(min(len(a), len(b))))


def slerp_dir(dir_a, dir_b, t):
    va = Vector(dir_a).normalized()
    vb = Vector(dir_b).normalized()
    dot = max(-1.0, min(1.0, va.dot(vb)))
    if dot > 0.9995:
        return va.lerp(vb, t).normalized()
    if dot < -0.9995:
        # Evitar ambiguedad a 180° pasando por delante (-Y)
        mid = Vector((0.0, -1.0, 0.25)).normalized()
        return slerp_dir(va, mid, t * 2.0) if t < 0.5 else slerp_dir(mid, vb, (t - 0.5) * 2.0)
    theta = math.acos(dot)
    sin_t = math.sin(theta)
    w1 = math.sin((1.0 - t) * theta) / sin_t
    w2 = math.sin(t * theta) / sin_t
    return (va * w1 + vb * w2).normalized()


def blend_poses_organic(pose_a, pose_b, t_raw, ease_mode="smooth", arc_bulge=(0.0, 0.0, 0.0), hip_lead=0.0, foot_lift_l=0.0, foot_lift_r=0.0):
    """
    Mezcla dos poses aplicando:
      - Curva de velocidad no lineal (snap / whip / ease_out / smooth)
      - Adelanto de cadera/columna (Successive Breaking of Joints: cadera -> torso -> brazos!)
      - Arco circular 3D (arc_bulge) para que la katana barra en media luna y nunca en linea recta
      - Elevacion natural de pie (foot_lift) si un pie da un paso entre pose_a y pose_b
    """
    t_arm = ease_value(t_raw, ease_mode)
    t_hip = ease_value(min(1.0, t_raw + hip_lead), ease_mode) if hip_lead != 0.0 else t_arm
    t_sp = ease_value(min(1.0, t_raw + hip_lead * 0.55), ease_mode) if hip_lead != 0.0 else t_arm

    arc_w = math.sin(math.pi * t_arm)  # 0 en extremos, 1 en el apice del tajo

    # Pies con arco de paso vertical si se mueven
    lf_a = pose_a["left_foot"]
    lf_b = pose_b["left_foot"]
    lf_len = min(len(lf_a), len(lf_b))
    lf = list(lerp_tuple(lf_a[:lf_len], lf_b[:lf_len], t_hip))
    if foot_lift_l > 0.001:
        lf[2] += foot_lift_l * math.sin(math.pi * t_hip)

    rf_a = pose_a["right_foot"]
    rf_b = pose_b["right_foot"]
    rf_len = min(len(rf_a), len(rf_b))
    rf = list(lerp_tuple(rf_a[:rf_len], rf_b[:rf_len], t_hip))
    if foot_lift_r > 0.001:
        rf[2] += foot_lift_r * math.sin(math.pi * t_hip)

    rh_base = Vector(lerp_tuple(pose_a["rh_pos"], pose_b["rh_pos"], t_arm))
    rh_pos = rh_base + Vector(arc_bulge) * arc_w

    blade_dir = slerp_dir(pose_a["blade_dir"], pose_b["blade_dir"], t_arm)
    blade_edge = slerp_dir(pose_a.get("blade_edge", (0.0, -1.0, 0.0)), pose_b.get("blade_edge", (0.0, -1.0, 0.0)), t_arm)

    res = {
        "hip_pos": lerp_tuple(pose_a["hip_pos"], pose_b["hip_pos"], t_hip),
        "hip_rot": lerp_tuple(pose_a["hip_rot"], pose_b["hip_rot"], t_hip),
        "spine_rot": lerp_tuple(pose_a["spine_rot"], pose_b["spine_rot"], t_sp),
        "left_foot": tuple(lf),
        "right_foot": tuple(rf),
        "rh_pos": (rh_pos.x, rh_pos.y, rh_pos.z),
        "rh_pole": lerp_tuple(pose_a["rh_pole"], pose_b["rh_pole"], t_arm),
        "blade_dir": (blade_dir.x, blade_dir.y, blade_dir.z),
        "blade_edge": (blade_edge.x, blade_edge.y, blade_edge.z),
        "lh_pole": lerp_tuple(pose_a["lh_pole"], pose_b["lh_pole"], t_arm),
        "left_grip_offset": pose_a.get("left_grip_offset", -0.095) + (pose_b.get("left_grip_offset", -0.095) - pose_a.get("left_grip_offset", -0.095)) * t_arm,
        "look_target": lerp_tuple(pose_a.get("look_target", (0.0, -4.2, 1.42)), pose_b.get("look_target", (0.0, -4.2, 1.42)), t_sp),
        "head_roll": pose_a.get("head_roll", 0.0) + (pose_b.get("head_roll", 0.0) - pose_a.get("head_roll", 0.0)) * t_sp,
        "head_pitch": pose_a.get("head_pitch", -4.0) + (pose_b.get("head_pitch", -4.0) - pose_a.get("head_pitch", -4.0)) * t_sp,
        "head_weight": pose_a.get("head_weight", 0.90) + (pose_b.get("head_weight", 0.90) - pose_a.get("head_weight", 0.90)) * t_sp,
    }

    if pose_a.get("left_hand_free_pos") is not None and pose_b.get("left_hand_free_pos") is not None:
        res["left_hand_free_pos"] = lerp_tuple(pose_a["left_hand_free_pos"], pose_b["left_hand_free_pos"], t_arm)
        res["left_hand_free_dir"] = tuple(slerp_dir(pose_a.get("left_hand_free_dir", (0.2, -0.8, -0.5)), pose_b.get("left_hand_free_dir", (0.2, -0.8, -0.5)), t_arm))

    return res


def keyframe_all_bones(arm, frame):
    for pb in arm.pose.bones:
        pb.keyframe_insert(data_path="rotation_quaternion", frame=frame)
        if pb.name == "mixamorig:Hips":
            pb.keyframe_insert(data_path="location", frame=frame)


def bake_segment_sequence(arm, action_name, segments, total_frames):
    """
    Hornea frame a frame (30 FPS) una lista de segmentos:
      segments = [ (f_start, f_end, pose_a, pose_b, ease_mode, arc_bulge, hip_lead, lift_l, lift_r), ... ]
    """
    scene = bpy.context.scene
    scene.render.fps = 30
    scene.frame_start = 1
    scene.frame_end = total_frames

    if arm.animation_data is None:
        arm.animation_data_create()
    action = bpy.data.actions.new(name=action_name)
    arm.animation_data.action = action

    # Mapear cada frame exactamente al segmento correspondiente
    for f in range(1, total_frames + 1):
        pose = None
        for seg in segments:
            f0, f1, pa, pb, mode, bulge, hlead, ll, lr = seg
            if f0 <= f <= f1:
                t = 0.0 if f1 == f0 else (f - f0) / float(f1 - f0)
                pose = blend_poses_organic(pa, pb, t, ease_mode=mode, arc_bulge=bulge, hip_lead=hlead, foot_lift_l=ll, foot_lift_r=lr)
                break
        if pose is None:
            pose = segments[-1][3]

        scene.frame_set(f)
        apply_fullbody_pose(arm, pose)
        keyframe_all_bones(arm, f)

    return action


def export_action_fbx_clean(arm, action, out_fbx_path, frame_end):
    """
    Exporta SOLO la Armature animada (Without Skin) con Pose T pura en Frame 0 + NLA desde Frame 1.
    Garantiza retargeting 1:1 en Unity Humanoid (CopyFromOther).
    """
    os.makedirs(os.path.dirname(out_fbx_path), exist_ok=True)
    scene = bpy.context.scene
    scene.render.fps = 30
    scene.frame_start = 1
    scene.frame_end = frame_end

    if arm.animation_data is None:
        arm.animation_data_create()

    saved_action = arm.animation_data.action
    saved_slot = getattr(arm.animation_data, "action_slot", None)

    trk = arm.animation_data.nla_tracks.new()
    trk.name = f"Export_{action.name}"
    strip = trk.strips.new(action.name, 1, action)
    if hasattr(strip, "action_slot") and hasattr(action, "slots") and len(action.slots) > 0:
        strip.action_slot = action.slots[0]
    strip.extrapolation = "NOTHING"

    arm.animation_data.action = None
    arm.animation_data.use_nla = True
    scene.frame_set(0)
    reset_pose(arm)
    bpy.context.view_layer.update()

    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm

    bpy.ops.export_scene.fbx(
        filepath=out_fbx_path,
        use_selection=True,
        object_types={"ARMATURE"},
        use_space_transform=True,
        axis_forward="-Z",
        axis_up="Y",
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        primary_bone_axis="Y",
        secondary_bone_axis="X",
        armature_nodetype="NULL",
        add_leaf_bones=False,
        bake_anim=True,
        bake_anim_use_all_bones=True,
        bake_anim_use_nla_strips=True,
        bake_anim_use_all_actions=False,
        bake_anim_force_startend_keying=True,
        bake_anim_step=1.0,
        bake_anim_simplify_factor=0.0,
    )
    print(f"Exported Clean Humanoid FBX: {out_fbx_path} ({frame_end} frames)")

    arm.animation_data.nla_tracks.remove(trk)
    arm.animation_data.action = saved_action
    if saved_slot is not None and hasattr(arm.animation_data, "action_slot"):
        arm.animation_data.action_slot = saved_slot


def attach_katana_to_rig(arm):
    """Adjunta Katana_Hero a mixamorig:RightHand identico a Unity para previsualizacion exacta."""
    existing = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=KATANA_FBX)
    imported = [o for o in bpy.data.objects if o not in existing]
    katana = next((o for o in imported if o.type == "MESH"), None)
    if katana is None:
        return None

    katana.parent = arm
    katana.parent_type = "BONE"
    katana.parent_bone = "mixamorig:RightHand"

    rh_bone = arm.data.bones.get("mixamorig:RightHand")
    bone_len = rh_bone.length if rh_bone else 0.10

    xs = [v.co.x for v in katana.data.vertices]
    ys = [v.co.y for v in katana.data.vertices]
    zs = [v.co.z for v in katana.data.vertices]
    dx, dy, dz = max(xs) - min(xs), max(ys) - min(ys), max(zs) - min(zs)

    katana.location = Vector((0.0, -bone_len + 0.08, 0.0))
    if dz >= dy and dz >= dx:
        # (-90 X) alinea la hoja +Z -> +Y del hueso; (+180 Y local = +180 Z antes) orienta el filo (-Y) hacia +Z (AFUERA!)
        katana.rotation_euler = Euler((math.radians(-90.0), 0.0, math.radians(180.0)), "XYZ")
    else:
        katana.rotation_euler = Euler((0.0, math.radians(180.0), 0.0), "XYZ")
    katana.scale = Vector((1.0, 1.0, 1.0))
    bpy.context.view_layer.update()
    return katana


def setup_preview_studio(res_x=512, res_y=512):
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x = res_x
    scene.render.resolution_y = res_y
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"

    world = bpy.data.worlds.new("AnimStudioWorld")
    scene.world = world
    bg = world.node_tree.nodes.get("Background") if world.node_tree else None
    if bg:
        bg.inputs["Color"].default_value = srgb_to_linear((0.18, 0.21, 0.27))
        bg.inputs["Strength"].default_value = 0.85

    bpy.ops.mesh.primitive_plane_add(size=8.0, location=(0.0, 0.0, 0.0))
    floor = bpy.context.active_object
    floor.name = "_PreviewFloor"
    fmat = bpy.data.materials.new("Mat_AnimFloor")
    fbsdf = fmat.node_tree.nodes.get("Principled BSDF") if fmat.node_tree else None
    if fbsdf:
        fbsdf.inputs["Base Color"].default_value = srgb_to_linear((0.14, 0.16, 0.21))
        fbsdf.inputs["Roughness"].default_value = 0.90
    floor.data.materials.append(fmat)

    def add_light(name, loc, rot_deg, energy, color=(1, 1, 1), size=2.5):
        ldata = bpy.data.lights.new(name=name, type="AREA")
        ldata.energy = energy
        ldata.color = color
        ldata.size = size
        lobj = bpy.data.objects.new(name=name, object_data=ldata)
        bpy.context.collection.objects.link(lobj)
        lobj.location = loc
        lobj.rotation_euler = Euler(tuple(math.radians(a) for a in rot_deg), "XYZ")
        return lobj

    add_light("_KeyLight", (-2.2, -2.8, 2.8), (55, 0, -35), 280.0, (1.0, 0.96, 0.90), 2.5)
    add_light("_FillLight", (2.4, -2.0, 2.0), (65, 0, 50), 130.0, (0.80, 0.90, 1.0), 3.0)
    add_light("_RimLight", (0.4, 2.8, 2.5), (58, 0, 175), 210.0, (1.0, 0.88, 0.72), 2.5)

    cam_data = bpy.data.cameras.new("_PreviewCam")
    cam_data.lens = 42.0
    cam_obj = bpy.data.objects.new("_PreviewCam", cam_data)
    bpy.context.collection.objects.link(cam_obj)
    scene.camera = cam_obj
    return cam_obj


def aim_camera(cam_obj, cam_pos, target):
    cam_obj.location = Vector(cam_pos)
    direction = Vector(target) - cam_obj.location
    cam_obj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
