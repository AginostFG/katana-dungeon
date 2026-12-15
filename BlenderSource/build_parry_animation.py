import math
import os
import bpy
from mathutils import Euler, Matrix, Quaternion, Vector

# ==============================================================================
# KatanaDungeon - Animacion de Parry con Katana (Player_Hero@Great Sword Blocking)
# - Usa exactamente el esqueleto Mixamo de Player_Hero_Rigged.fbx (0 complementos)
# - Usa solver analitico IK de 2 huesos en Python para colocar con precision exacta:
#     * Guardia samurai diagonal a DOS MANOS (empuñadura centro-izquierda, hoja
#       cortando en diagonal 42° hacia ARRIBA-DERECHA -> 100% legible tanto de
#       frente como desde la camara sobre el hombro derecho estilo RE Requiem!)
#     * Mano izquierda fijada directamente sobre el mango inferior (tsuka)
#     * Pies firmemente apoyados en Z = 0 en postura atletica abierta
# - 24 frames @ 30 FPS (0.80 s) -> exporta FBX solo con Armature (Without Skin)
# ==============================================================================

PROJECT_ROOT = r"C:\ProyectosUnity\KatanaDungeon"
PLAYER_RIGGED_FBX = os.path.join(PROJECT_ROOT, "Assets", "_Project", "Models", "Player", "Player_Hero_Rigged.fbx")
KATANA_FBX = os.path.join(PROJECT_ROOT, "Assets", "_Project", "Models", "Katana_Hero.fbx")
BLEND_OUT = os.path.join(PROJECT_ROOT, "BlenderSource", "Player_Parry_Anim.blend")
FBX_OUT = os.path.join(PROJECT_ROOT, "Assets", "_Project", "Animations", "Player", "Player_Hero@Great Sword Blocking.fbx")
PREVIEW_DIR = os.path.join(
    r"C:\Users\Santiago Pestana\.gemini\antigravity\brain\b67b0166-daa3-4f06-b541-68797d40bd10",
    "previews",
)

os.makedirs(os.path.dirname(BLEND_OUT), exist_ok=True)
os.makedirs(os.path.dirname(FBX_OUT), exist_ok=True)
os.makedirs(PREVIEW_DIR, exist_ok=True)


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


def recolor_materials():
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
    """Construye una matriz 3x3 ortonormal derecha con columna Y = y_dir y Z alineada con z_hint."""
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
    """Orienta un PoseBone en espacio mundo dejando su longitud/posicion local intactas."""
    bpy.context.view_layer.update()
    r_world = make_basis_from_y_and_z_hint(y_dir_world, z_hint_world)
    r_arm = arm.matrix_world.to_3x3().inverted() @ r_world
    m_arm = Matrix.Translation(pb.head) @ r_arm.to_4x4()
    pb.rotation_mode = "QUATERNION"
    pb.matrix = m_arm
    pb.location = Vector((0.0, 0.0, 0.0))
    pb.scale = Vector((1.0, 1.0, 1.0))
    bpy.context.view_layer.update()


def solve_two_bone_arm_ik(arm, upper_name, lower_name, hand_name, target_world, pole_world, hand_y_world=None, hand_z_hint=None):
    """Solver analitico 2-bone IK en espacio mundo (convierte resultado en keyframes FK limpios)."""
    upper = arm.pose.bones.get(upper_name)
    lower = arm.pose.bones.get(lower_name)
    hand = arm.pose.bones.get(hand_name)
    if not upper or not lower or not hand:
        return

    bpy.context.view_layer.update()
    s_pos = arm.matrix_world @ upper.head
    l1 = (arm.matrix_world @ upper.tail - s_pos).length
    l2 = (arm.matrix_world @ lower.tail - arm.matrix_world @ lower.head).length

    to_target = target_world - s_pos
    dist = to_target.length
    max_reach = (l1 + l2) * 0.990
    min_reach = abs(l1 - l2) + 0.03
    dist = max(min_reach, min(max_reach, dist))

    u = to_target.normalized()
    to_pole = pole_world - s_pos
    p_perp = to_pole - u * to_pole.dot(u)
    if p_perp.length < 1e-5:
        p_perp = Vector((0.0, 0.0, -1.0))
    p_perp.normalize()

    cos_a = max(-1.0, min(1.0, (l1 * l1 + dist * dist - l2 * l2) / (2.0 * l1 * dist)))
    sin_a = math.sqrt(max(0.0, 1.0 - cos_a * cos_a))

    elbow_pos = s_pos + u * (l1 * cos_a) + p_perp * (l1 * sin_a)

    upper_dir = (elbow_pos - s_pos).normalized()
    lower_dir = (target_world - elbow_pos).normalized()

    # Eje Z natural del brazo apunta suavemente hacia el plano del polo/abajo para evitar torsiones
    set_bone_world_orientation(arm, upper, upper_dir, p_perp)
    set_bone_world_orientation(arm, lower, lower_dir, p_perp)

    if hand_y_world is not None:
        z_hint = hand_z_hint if hand_z_hint is not None else Vector((0.0, -1.0, 0.0))
        set_bone_world_orientation(arm, hand, hand_y_world, z_hint)
    else:
        set_bone_world_orientation(arm, hand, lower_dir, p_perp)


def ground_hips_to_floor(arm, target_toe_z=0.004):
    """Ajusta Hips.location para que los pies apoyen firmes en el suelo (Z ~ 0)."""
    hips = arm.pose.bones.get("mixamorig:Hips")
    if hips is None:
        return
    hips.location = Vector((0.0, 0.0, 0.0))
    bpy.context.view_layer.update()

    foot_bones = [
        "mixamorig:LeftToeBase",
        "mixamorig:LeftToe_End",
        "mixamorig:RightToeBase",
        "mixamorig:RightToe_End",
        "mixamorig:LeftFoot",
        "mixamorig:RightFoot",
    ]
    min_z = 999.0
    for name in foot_bones:
        pb = arm.pose.bones.get(name)
        if pb is not None:
            head_w = arm.matrix_world @ pb.head
            tail_w = arm.matrix_world @ pb.tail
            min_z = min(min_z, head_w.z, tail_w.z)

    if min_z < 900.0:
        dz_world = target_toe_z - min_z
        rest_mat_3x3 = (arm.matrix_world @ hips.bone.matrix_local).to_3x3()
        hips.location = rest_mat_3x3.inverted() @ Vector((0.0, 0.0, dz_world))
        bpy.context.view_layer.update()


def apply_keyframe_pose(arm, body_rotations, right_hand_target, right_elbow_pole, blade_dir, blade_edge_hint, left_grip_offset, left_elbow_pole, hip_offset_xy=(0.0, 0.0)):
    # 1. Reset limpio de toda la Armature
    for pb in arm.pose.bones:
        pb.rotation_mode = "QUATERNION"
        pb.rotation_quaternion = Quaternion((1.0, 0.0, 0.0, 0.0))
        pb.location = Vector((0.0, 0.0, 0.0))
        pb.scale = Vector((1.0, 1.0, 1.0))

    # 2. Aplicar piernas, cadera, columna, hombros y cabeza
    for bone_name, angles in body_rotations.items():
        set_pose_bone_rot(arm, bone_name, angles[0], angles[1], angles[2])

    # 3. Plantar pies exactos en Z = 0 y aplicar pequeño desplazamiento horizontal del torso
    ground_hips_to_floor(arm, target_toe_z=0.004)
    hips = arm.pose.bones.get("mixamorig:Hips")
    if hips is not None and (abs(hip_offset_xy[0]) > 1e-5 or abs(hip_offset_xy[1]) > 1e-5):
        rest_mat_3x3 = (arm.matrix_world @ hips.bone.matrix_local).to_3x3()
        hips.location += rest_mat_3x3.inverted() @ Vector((hip_offset_xy[0], hip_offset_xy[1], 0.0))
        bpy.context.view_layer.update()

    # 4. Resolver brazo derecho + orientacion exacta de la hoja de la katana
    b_dir = Vector(blade_dir).normalized()
    rh_pos = Vector(right_hand_target)
    solve_two_bone_arm_ik(
        arm,
        "mixamorig:RightArm",
        "mixamorig:RightForeArm",
        "mixamorig:RightHand",
        rh_pos,
        Vector(right_elbow_pole),
        hand_y_world=b_dir,
        hand_z_hint=Vector(blade_edge_hint),
    )

    # 5. Calcular la posicion REAL alcanzada por RightHand y fijar LeftHand sobre el mango inferior (tsuka)
    bpy.context.view_layer.update()
    rh_pb = arm.pose.bones.get("mixamorig:RightHand")
    actual_rh_head = arm.matrix_world @ rh_pb.head
    # El origen del agarre de la katana esta a +0.08m de RightHand.head; la mano izquierda agarra justo debajo
    left_target = actual_rh_head + b_dir * left_grip_offset

    solve_two_bone_arm_ik(
        arm,
        "mixamorig:LeftArm",
        "mixamorig:LeftForeArm",
        "mixamorig:LeftHand",
        left_target,
        Vector(left_elbow_pole),
        hand_y_world=b_dir,
        hand_z_hint=Vector(blade_edge_hint),
    )
    bpy.context.view_layer.update()


def keyframe_all_bones(arm, frame):
    for pb in arm.pose.bones:
        pb.keyframe_insert(data_path="rotation_quaternion", frame=frame)
        if pb.name == "mixamorig:Hips":
            pb.keyframe_insert(data_path="location", frame=frame)


def build_parry_keyframes(arm):
    # Postura base de piernas/torso (frame 1 & 24: postura de combate lista)
    body_ready = {
        "mixamorig:Hips": (5.0, -10.0, 0.0),
        "mixamorig:Spine": (8.0, 5.0, 0.0),
        "mixamorig:Spine1": (5.0, 4.0, 0.0),
        "mixamorig:Spine2": (4.0, 3.0, 0.0),
        "mixamorig:Neck": (-5.0, -1.0, 0.0),
        "mixamorig:Head": (-7.0, -1.0, 0.0),
        "mixamorig:LeftUpLeg": (24.0, -8.0, 11.0),
        "mixamorig:LeftLeg": (-30.0, 0.0, 0.0),
        "mixamorig:LeftFoot": (10.0, 0.0, -9.0),
        "mixamorig:RightUpLeg": (2.0, 12.0, -12.0),
        "mixamorig:RightLeg": (-22.0, 0.0, 0.0),
        "mixamorig:RightFoot": (20.0, 0.0, 10.0),
        "mixamorig:RightShoulder": (0.0, 0.0, -6.0),
        "mixamorig:LeftShoulder": (0.0, 0.0, 6.0),
    }

    # Postura firme de Parry (frame 4 & 14): rodillas mas flexionadas, pecho ligeramente girado y centrado
    body_guard = {
        "mixamorig:Hips": (7.0, 10.0, 0.0),
        "mixamorig:Spine": (10.0, -4.0, 0.0),
        "mixamorig:Spine1": (7.0, -4.0, 0.0),
        "mixamorig:Spine2": (5.0, -3.0, 0.0),
        "mixamorig:Neck": (-7.0, 1.0, 0.0),
        "mixamorig:Head": (-9.0, 1.0, 0.0),
        "mixamorig:LeftUpLeg": (34.0, -10.0, 14.0),
        "mixamorig:LeftLeg": (-44.0, 0.0, 0.0),
        "mixamorig:LeftFoot": (14.0, 0.0, -12.0),
        "mixamorig:RightUpLeg": (-5.0, 14.0, -15.0),
        "mixamorig:RightLeg": (-32.0, 0.0, 0.0),
        "mixamorig:RightFoot": (33.0, 0.0, 12.0),
        "mixamorig:RightShoulder": (-5.0, 0.0, -10.0),
        "mixamorig:LeftShoulder": (-4.0, 0.0, 10.0),
    }

    # Postura de empuje/desvio activo (frame 7): carga firme hacia adelante al repeler el choque
    body_deflect = {
        "mixamorig:Hips": (9.0, 14.0, 0.0),
        "mixamorig:Spine": (12.0, -6.0, 0.0),
        "mixamorig:Spine1": (8.0, -5.0, 0.0),
        "mixamorig:Spine2": (6.0, -4.0, 0.0),
        "mixamorig:Neck": (-8.0, 2.0, 0.0),
        "mixamorig:Head": (-10.0, 2.0, 0.0),
        "mixamorig:LeftUpLeg": (37.0, -10.0, 15.0),
        "mixamorig:LeftLeg": (-48.0, 0.0, 0.0),
        "mixamorig:LeftFoot": (15.0, 0.0, -13.0),
        "mixamorig:RightUpLeg": (-7.0, 14.0, -16.0),
        "mixamorig:RightLeg": (-35.0, 0.0, 0.0),
        "mixamorig:RightFoot": (37.0, 0.0, 13.0),
        "mixamorig:RightShoulder": (-7.0, 0.0, -14.0),
        "mixamorig:LeftShoulder": (-6.0, 0.0, 14.0),
    }

    scene = bpy.context.scene
    scene.render.fps = 30
    scene.frame_start = 1
    scene.frame_end = 24

    if arm.animation_data is None:
        arm.animation_data_create()
    action = bpy.data.actions.new(name="Great Sword Blocking")
    arm.animation_data.action = action

    # Nota de coordenadas mundo en Blender para Player_Hero_Rigged:
    #   -Y = adelante (frente al enemigo)
    #   -X = derecha del personaje (donde se abre la camara sobre el hombro derecho!)
    #   +X = izquierda del personaje
    #   +Z = arriba

    # F1: Postura lista baja -> empuñadura frente a la cadera, hoja baja-adelante
    scene.frame_set(1)
    apply_keyframe_pose(
        arm,
        body_ready,
        right_hand_target=(-0.10, -0.36, 1.02),
        right_elbow_pole=(-0.45, -0.05, 0.96),
        blade_dir=(-0.45, -0.82, 0.34),
        blade_edge_hint=(0.0, -1.0, 0.0),
        left_grip_offset=-0.10,
        left_elbow_pole=(0.45, -0.05, 0.98),
        hip_offset_xy=(0.0, 0.0),
    )
    keyframe_all_bones(arm, 1)

    # F4 (0.10s): GUARDIA DE PARRY DIAGONAL ALTA A DOS MANOS
    # Mano derecha frente al pecho centro-izquierdo; mano izquierda justo debajo en el mango;
    # hoja cruzando en diagonal 42° hacia ARRIBA-DERECHA (-X, +Z), perpendicular al frente!
    scene.frame_set(4)
    apply_keyframe_pose(
        arm,
        body_guard,
        right_hand_target=(0.06, -0.44, 1.24),
        right_elbow_pole=(-0.38, -0.18, 0.92),
        blade_dir=(-0.74, -0.18, 0.65),
        blade_edge_hint=(0.0, -1.0, 0.25),
        left_grip_offset=-0.09,
        left_elbow_pole=(0.44, -0.15, 0.96),
        hip_offset_xy=(0.0, -0.03),
    )
    keyframe_all_bones(arm, 4)

    # F7 (0.20s): DESVIO ACTIVO (empuja la katana 10cm adelante-derecha para repeler el golpe!)
    scene.frame_set(7)
    apply_keyframe_pose(
        arm,
        body_deflect,
        right_hand_target=(0.00, -0.52, 1.28),
        right_elbow_pole=(-0.42, -0.22, 0.96),
        blade_dir=(-0.82, -0.24, 0.52),
        blade_edge_hint=(0.0, -1.0, 0.20),
        left_grip_offset=-0.09,
        left_elbow_pole=(0.46, -0.20, 1.00),
        hip_offset_xy=(0.0, -0.06),
    )
    keyframe_all_bones(arm, 7)

    # F14 (0.43s): GUARDIA FIRME CONTENIDA (asentamiento tenso y limpio)
    scene.frame_set(14)
    apply_keyframe_pose(
        arm,
        body_guard,
        right_hand_target=(0.05, -0.45, 1.23),
        right_elbow_pole=(-0.38, -0.18, 0.92),
        blade_dir=(-0.75, -0.18, 0.64),
        blade_edge_hint=(0.0, -1.0, 0.25),
        left_grip_offset=-0.09,
        left_elbow_pole=(0.44, -0.15, 0.96),
        hip_offset_xy=(0.0, -0.04),
    )
    keyframe_all_bones(arm, 14)

    # F24 (0.77s): REGRESO SUAVE A POSTURA LISTA
    scene.frame_set(24)
    apply_keyframe_pose(
        arm,
        body_ready,
        right_hand_target=(-0.10, -0.36, 1.02),
        right_elbow_pole=(-0.45, -0.05, 0.96),
        blade_dir=(-0.45, -0.82, 0.34),
        blade_edge_hint=(0.0, -1.0, 0.0),
        left_grip_offset=-0.10,
        left_elbow_pole=(0.45, -0.05, 0.98),
        hip_offset_xy=(0.0, 0.0),
    )
    keyframe_all_bones(arm, 24)

    # Interpolacion Bezier suave en todas las curvas
    fcurves = []
    if hasattr(action, "fcurves"):
        fcurves = action.fcurves
    elif hasattr(action, "layers"):
        for layer in action.layers:
            for strip in layer.strips:
                for bag in strip.channelbags:
                    fcurves.extend(bag.fcurves)

    for fc in fcurves:
        for kp in fc.keyframe_points:
            kp.interpolation = "BEZIER"
            kp.handle_left_type = "AUTO_CLAMPED"
            kp.handle_right_type = "AUTO_CLAMPED"

    return action


def attach_katana_preview(arm):
    """Adjunta Katana_Hero a mixamorig:RightHand exactamente igual que en Unity para verificar la guardia."""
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
        katana.rotation_euler = Euler((math.radians(-90.0), 0.0, 0.0), "XYZ")
    else:
        katana.rotation_euler = Euler((0.0, 0.0, 0.0), "XYZ")
    katana.scale = Vector((1.0, 1.0, 1.0))
    bpy.context.view_layer.update()
    return katana


def setup_render_studio():
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x = 768
    scene.render.resolution_y = 768
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"

    world = bpy.data.worlds.new("StudioWorld")
    scene.world = world
    bg = world.node_tree.nodes.get("Background") if world.node_tree else None
    if bg:
        bg.inputs["Color"].default_value = srgb_to_linear((0.32, 0.36, 0.43))
        bg.inputs["Strength"].default_value = 0.85

    bpy.ops.mesh.primitive_plane_add(size=6.0, location=(0.0, 0.0, 0.0))
    floor = bpy.context.active_object
    floor.name = "_PreviewFloor"
    fmat = bpy.data.materials.new("Mat_PreviewFloor")
    fbsdf = fmat.node_tree.nodes.get("Principled BSDF") if fmat.node_tree else None
    if fbsdf:
        fbsdf.inputs["Base Color"].default_value = srgb_to_linear((0.24, 0.27, 0.32))
        fbsdf.inputs["Roughness"].default_value = 0.92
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

    add_light("_KeyLight", (-2.2, -2.8, 2.8), (55, 0, -35), 260.0, (1.0, 0.97, 0.92), 2.5)
    add_light("_FillLight", (2.4, -2.0, 2.0), (65, 0, 50), 120.0, (0.85, 0.92, 1.0), 3.0)
    add_light("_RimLight", (0.4, 2.6, 2.4), (58, 0, 175), 180.0, (1.0, 0.96, 0.90), 2.5)

    cam_data = bpy.data.cameras.new("_PreviewCam")
    cam_data.lens = 45.0
    cam_obj = bpy.data.objects.new("_PreviewCam", cam_data)
    bpy.context.collection.objects.link(cam_obj)
    scene.camera = cam_obj
    return cam_obj


def aim_camera(cam_obj, cam_pos, target):
    cam_obj.location = Vector(cam_pos)
    direction = Vector(target) - cam_obj.location
    cam_obj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()


def render_previews(cam_obj):
    scene = bpy.context.scene
    target_mid = (0.0, -0.05, 0.95)

    shots = [
        ("parry_f01_34.png", 1, (-1.65, -2.45, 1.45), target_mid),
        ("parry_f04_front.png", 4, (-0.15, -2.85, 1.32), target_mid),
        ("parry_f04_34.png", 4, (-1.75, -2.35, 1.42), target_mid),
        ("parry_f04_side.png", 4, (-2.85, -0.10, 1.25), target_mid),
        # Camara estilo Resident Evil Requiem: detras del hombro derecho (~1.85 m), heroe en tercio izquierdo
        ("parry_f04_ots.png", 4, (-0.58, 1.85, 1.58), (-0.42, -1.50, 1.35)),
        ("parry_f07_ots.png", 7, (-0.58, 1.85, 1.58), (-0.42, -1.50, 1.35)),
        ("parry_f07_front.png", 7, (-0.15, -2.85, 1.32), target_mid),
    ]

    for filename, frame, pos, tgt in shots:
        scene.frame_set(frame)
        bpy.context.view_layer.update()
        aim_camera(cam_obj, pos, tgt)
        scene.render.filepath = os.path.join(PREVIEW_DIR, filename)
        bpy.ops.render.render(write_still=True)


def export_animation_fbx(arm, action):
    """
    Exporta SOLO la Armature animada (Without Skin) preservando la Pose T exacta como Bind/Rest Pose
    para que Unity Humanoid (CopyFromOther) retargetee 1:1 sin ninguna distorsion.
    """
    scene = bpy.context.scene
    saved_frame = scene.frame_current
    saved_slot = getattr(arm.animation_data, "action_slot", None)

    # Empujar la accion a una pista NLA desde Frame 1 con extrapolation='NOTHING' y evaluar en Frame 0 (Pose T pura!)
    trk = arm.animation_data.nla_tracks.new()
    trk.name = "ParryExportTrack"
    strip = trk.strips.new("Great Sword Blocking", 1, action)
    if saved_slot is not None and hasattr(strip, "action_slot"):
        strip.action_slot = saved_slot
    strip.extrapolation = "NOTHING"

    arm.animation_data.action = None
    arm.animation_data.use_nla = True
    scene.frame_set(0)
    for pb in arm.pose.bones:
        pb.rotation_quaternion = Quaternion((1.0, 0.0, 0.0, 0.0))
        pb.location = Vector((0.0, 0.0, 0.0))
        pb.scale = Vector((1.0, 1.0, 1.0))
    bpy.context.view_layer.update()

    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm

    bpy.ops.export_scene.fbx(
        filepath=FBX_OUT,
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
    print(f"Exported Animation FBX (Pure T-Pose Rest + NLA Clip): {FBX_OUT}")

    # Restaurar la accion activa en el timeline para que el .blend sea facil de editar
    arm.animation_data.nla_tracks.remove(trk)
    arm.animation_data.action = action
    if saved_slot is not None and hasattr(arm.animation_data, "action_slot"):
        arm.animation_data.action_slot = saved_slot
    scene.frame_set(saved_frame)
    bpy.context.view_layer.update()


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=PLAYER_RIGGED_FBX)

    arm = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
    if arm is None:
        raise RuntimeError("No Armature found in Player_Hero_Rigged.fbx")

    action = build_parry_keyframes(arm)

    # Exportar primero SOLO la Armature limpia (antes de crear objetos de estudio/preview)
    export_animation_fbx(arm, action)

    # Adjuntar katana y estudio para guardar el .blend interactivo y renderizar vistas previas
    attach_katana_preview(arm)
    recolor_materials()
    cam_obj = setup_render_studio()

    bpy.context.scene.frame_set(4)
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)
    print(f"Saved Blend: {BLEND_OUT}")

    render_previews(cam_obj)
    print("Done rendering parry animation previews!")


if __name__ == "__main__":
    main()
