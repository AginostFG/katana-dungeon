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
# KatanaDungeon - Lavado de Cara Kinestesico: BLOQUE 3 (Curacion con Identidad)
# Animacion: Katana_Heal_Smash (24 frames @ 30 FPS = 0.80s)
#   - F1      : Chudan-no-kamae (entrada limpia desde combate)
#   - F2..F7  : Suelta mano izq., baja katana en guardia lateral derecha, ALZA el frasco
#               esmeralda alto-izquierda (silueta clarisima desde camara al hombro!)
#   - F8..F11 : ESTAMPIDO EXPLOSIVO CONTRA EL SUELO frente a los pies! (AE_HealImpact @ F11)
#   - F12..F15: Absorbe la onda curativa ascendente incorporando el pecho (AE_HealEnd @ F16)
#   - F16..F24: Regreso agil a guardia Chudan-no-kamae a 2 manos
# ==============================================================================

BLEND_OUT = os.path.join(rig.PROJECT_ROOT, "BlenderSource", "Player_Block3_Heal.blend")
FLASK_FBX = os.path.join(rig.PROJECT_ROOT, "Assets", "_Project", "Models", "Environment", "Prop_HealPickup.fbx")
PREVIEW_DIR = os.path.join(
    r"C:\Users\Santiago Pestana\.gemini\antigravity\brain\b67b0166-daa3-4f06-b541-68797d40bd10",
    "previews",
    "block3_anims",
)
os.makedirs(PREVIEW_DIR, exist_ok=True)
os.makedirs(rig.CUSTOM_ANIM_DIR, exist_ok=True)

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


def build_katana_heal_smash(arm):
    # Puente inicial con mano izquierda libre en la tsuka para interpolacion fluida sin saltos
    pose_start = dict(POSE_CHUDAN)
    pose_start["left_hand_free_pos"] = (0.06, -0.30, 0.99)
    pose_start["left_hand_free_dir"] = (-0.24, -0.84, 0.49)

    # F7: ALZAR EL FRASCO ALTO-IZQUIERDA (pecho abierto, katana recogida baja a la derecha!)
    pose_raise_flask = {
        "hip_pos": (-0.02, 0.03, 0.840),
        "hip_rot": (-2.0, -18.0, 4.0),
        "spine_rot": (-6.0, -14.0, 6.0),
        "left_foot": (0.19, -0.14, 0.102, 14.0),
        "right_foot": (-0.21, 0.20, 0.102, -32.0),
        "rh_pos": (-0.29, 0.02, 0.88),
        "rh_pole": (-0.34, 0.34, 0.94),
        "blade_dir": (-0.42, 0.84, 0.34),         # Katana segura hacia atras-derecha (nunca toca suelo)
        "blade_edge": (-0.2, 0.2, 0.96),
        "lh_pole": (0.54, -0.06, 1.18),
        "left_hand_free_pos": (0.34, -0.26, 1.54), # Mano izquierda ALTA sosteniendo el frasco esmeralda!
        "left_hand_free_dir": (0.18, -0.35, 0.92),
        "head_pitch": 4.0,
        "head_roll": -4.0,
        "head_weight": 0.85,
    }

    # F11: IMPACTO SECO CONTRA EL SUELO (rodillas bajas, brazo izq. en latigo hacia abajo frente a los pies!)
    pose_smash_impact = {
        "hip_pos": (0.02, -0.09, 0.655),
        "hip_rot": (24.0, 20.0, -4.0),
        "spine_rot": (34.0, 14.0, -6.0),
        "left_foot": (0.22, -0.28, 0.102, 12.0),
        "right_foot": (-0.22, 0.22, 0.102, -34.0, 14.0),
        "rh_pos": (-0.30, 0.12, 0.80),
        "rh_pole": (-0.34, 0.42, 0.92),
        "blade_dir": (-0.36, 0.90, 0.24),
        "blade_edge": (-0.2, 0.2, 0.96),
        "lh_pole": (0.38, -0.24, 0.78),
        "left_hand_free_pos": (0.12, -0.48, 0.42), # Estampido bajo hacia el suelo frente al heroe!
        "left_hand_free_dir": (-0.12, -0.58, -0.80),
        "head_pitch": -18.0,
        "head_roll": 3.0,
        "head_weight": 0.82,
    }

    # F15: REBOTE Y ABSORCION DE LA RAFAGA ESMERALDA (se incorpora con energia, mano izq. vuelve hacia katana)
    pose_absorb = {
        "hip_pos": (0.01, -0.04, 0.770),
        "hip_rot": (10.0, 4.0, -1.0),
        "spine_rot": (12.0, 8.0, 0.0),
        "left_foot": (0.19, -0.22, 0.102, 10.0),
        "right_foot": (-0.21, 0.20, 0.102, -30.0),
        "rh_pos": (-0.19, -0.26, 0.96),
        "rh_pole": (-0.42, 0.14, 0.88),
        "blade_dir": (-0.38, -0.64, 0.66),
        "blade_edge": (-0.15, -0.95, 0.25),
        "lh_pole": (0.44, -0.14, 0.86),
        "left_hand_free_pos": (0.18, -0.36, 0.86),
        "left_hand_free_dir": (-0.15, -0.82, 0.55),
        "head_pitch": -4.0,
        "head_roll": 0.0,
        "head_weight": 0.90,
    }

    segments = [
        (1,  7,  pose_start,        pose_raise_flask,  "ease_out", (-0.04, 0.04, 0.0),   0.0,  0.0,  0.0),
        (7,  11, pose_raise_flask,  pose_smash_impact, "whip",     (0.0, -0.05, 0.03),   0.18, 0.05, 0.0),
        (11, 15, pose_smash_impact, pose_absorb,       "ease_out", (0.0, -0.04, 0.03),   0.0,  0.03, 0.0),
        (15, 24, pose_absorb,       pose_start,        "smoother", (0.0, 0.0, 0.0),      0.0,  0.03, 0.0),
    ]
    return rig.bake_segment_sequence(arm, "Katana_Heal_Smash", segments, 24), 24


def attach_flask_preview(arm):
    """Adjunta Prop_HealPickup a mixamorig:LeftHand para visualizar el frasco en el render."""
    if not os.path.exists(FLASK_FBX):
        return None

    existing = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=FLASK_FBX)
    imported = [o for o in bpy.data.objects if o not in existing]
    flask = next((o for o in imported if o.type == "MESH"), None)
    if flask is None:
        return None

    flask.name = "Preview_HealFlask"
    flask.parent = arm
    flask.parent_type = "BONE"
    flask.parent_bone = "mixamorig:LeftHand"

    lh_bone = arm.data.bones.get("mixamorig:LeftHand")
    bone_len = lh_bone.length if lh_bone else 0.10
    flask.location = Vector((0.0, -bone_len + 0.08, 0.0))
    flask.rotation_euler = Euler((0.0, 0.0, 0.0), "XYZ")
    flask.scale = Vector((0.58, 0.58, 0.58))

    # Colorear el frasco en el preview (vidrio esmeralda brillante + corcho)
    for mat in flask.data.materials:
        if mat and mat.node_tree:
            bsdf = mat.node_tree.nodes.get("Principled BSDF")
            if bsdf:
                if "Emerald" in mat.name:
                    bsdf.inputs["Base Color"].default_value = rig.hex_rgba("#2EE88A")
                    if "Emission Color" in bsdf.inputs:
                        bsdf.inputs["Emission Color"].default_value = rig.hex_rgba("#24E07C")
                        bsdf.inputs["Emission Strength"].default_value = 2.0
                elif "Gold" in mat.name:
                    bsdf.inputs["Base Color"].default_value = rig.hex_rgba("#CFA042")
                elif "Cork" in mat.name:
                    bsdf.inputs["Base Color"].default_value = rig.hex_rgba("#9A6B40")
    bpy.context.view_layer.update()
    return flask


def render_contact_frames(arm, cam_obj, action, flask_obj):
    scene = bpy.context.scene
    target_mid = (0.0, -0.05, 0.90)
    cam_34 = (-1.95, -2.35, 1.38)
    cam_side = (2.85, -0.15, 1.15)  # Lado izquierdo del heroe para ver perfecto el brazo del frasco!
    cam_ots = (-0.58, 1.85, 1.58)
    tgt_ots = (-0.42, -1.50, 1.24)

    arm.animation_data.action = action
    if hasattr(arm.animation_data, "action_slot") and hasattr(action, "slots") and len(action.slots) > 0:
        arm.animation_data.action_slot = action.slots[0]

    def shoot(frame, out_name, view="34", show_flask=True):
        if flask_obj is not None:
            flask_obj.hide_render = not show_flask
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

    shoot(7,  "01_heal_f07_raise_34.png",  "34",   show_flask=True)
    shoot(7,  "02_heal_f07_raise_ots.png", "ots",  show_flask=True)
    shoot(9,  "03_heal_f09_swing_34.png",  "34",   show_flask=True)
    shoot(11, "04_heal_f11_smash_34.png",  "34",   show_flask=True)
    shoot(11, "05_heal_f11_smash_side.png","side", show_flask=True)
    shoot(11, "06_heal_f11_smash_ots.png", "ots",  show_flask=True)
    shoot(15, "07_heal_f15_absorb_34.png", "34",   show_flask=False)
    shoot(24, "08_heal_f24_ready_34.png",  "34",   show_flask=False)


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=rig.PLAYER_RIGGED_FBX)

    arm = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
    if arm is None:
        raise RuntimeError("No se encontro Armature en Player_Hero_Rigged.fbx")

    act, n_frames = build_katana_heal_smash(arm)
    act.use_fake_user = True

    out_path = os.path.join(rig.CUSTOM_ANIM_DIR, "Player_Hero@Katana_Heal_Smash.fbx")
    rig.export_action_fbx_clean(arm, act, out_path, n_frames)

    rig.attach_katana_to_rig(arm)
    flask_obj = attach_flask_preview(arm)
    rig.recolor_hero_and_katana()
    cam_obj = rig.setup_preview_studio(res_x=448, res_y=448)

    arm.animation_data.action = act
    if hasattr(arm.animation_data, "action_slot") and hasattr(act, "slots") and len(act.slots) > 0:
        arm.animation_data.action_slot = act.slots[0]
    bpy.context.scene.frame_set(7)
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)
    print(f"Saved editable Block 3 .blend: {BLEND_OUT}")

    render_contact_frames(arm, cam_obj, act, flask_obj)
    print("Done generating and rendering Block 3 Heal Smash animation!")


if __name__ == "__main__":
    main()
