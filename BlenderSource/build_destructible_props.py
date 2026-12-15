import math
import os
import bpy
import bmesh
from mathutils import Euler, Matrix, Vector

# ==============================================================================
# KatanaDungeon v0.2 Bloque 3 - Props Destructibles y Recarga de Frasco
#   1. Prop_WoodenBarrel.fbx : Barril de madera con aros de hierro (~180 tris)
#   2. Prop_ClayUrn.fbx      : Vasija/Anfora de barro con banda carmesi (~180 tris)
#   3. Prop_HealPickup.fbx   : Frasco curativo esmeralda flotante (~120 tris)
# Escala real (1u = 1m), origen en la base (Z=0), low-poly plano coherente.
# ==============================================================================

PROJECT_ROOT = r"C:\ProyectosUnity\KatanaDungeon"
BLEND_OUT = os.path.join(PROJECT_ROOT, "BlenderSource", "Destructible_Props_Pack.blend")
ENV_MODEL_DIR = os.path.join(PROJECT_ROOT, "Assets", "_Project", "Models", "Environment")
PREVIEW_DIR = os.path.join(
    r"C:\Users\Santiago Pestana\.gemini\antigravity\brain\b67b0166-daa3-4f06-b541-68797d40bd10",
    "previews",
)

os.makedirs(os.path.dirname(BLEND_OUT), exist_ok=True)
os.makedirs(ENV_MODEL_DIR, exist_ok=True)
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


def make_mat(name, hex_color, roughness=0.84, metallic=0.0, emission_hex=None, em_strength=0.0):
    mat = bpy.data.materials.new(name=name)
    bsdf = mat.node_tree.nodes.get("Principled BSDF") if mat.node_tree else None
    if bsdf:
        bsdf.inputs["Base Color"].default_value = hex_rgba(hex_color)
        bsdf.inputs["Roughness"].default_value = roughness
        bsdf.inputs["Metallic"].default_value = metallic
        if emission_hex and "Emission Color" in bsdf.inputs:
            bsdf.inputs["Emission Color"].default_value = hex_rgba(emission_hex)
            bsdf.inputs["Emission Strength"].default_value = em_strength
    return mat


def create_materials():
    return {
        "WoodLight": make_mat("Mat_Prop_WoodLight", "#7C5232", roughness=0.86),
        "WoodDark": make_mat("Mat_Prop_WoodDark", "#54341E", roughness=0.88),
        "IronBand": make_mat("Mat_Prop_IronBand", "#333842", roughness=0.50, metallic=0.68),
        "ClayBase": make_mat("Mat_Prop_ClayBase", "#9C5A3C", roughness=0.82),
        "ClayDark": make_mat("Mat_Prop_ClayDark", "#6E3B26", roughness=0.86),
        "TrimCrimson": make_mat("Mat_Prop_TrimCrimson", "#8E1D24", roughness=0.78),
        "TrimGold": make_mat("Mat_Prop_TrimGold", "#C99A3B", roughness=0.38, metallic=0.65),
        "EmeraldGlow": make_mat("Mat_Prop_EmeraldGlow", "#2EE88A", roughness=0.22, metallic=0.05, emission_hex="#24E07C", em_strength=2.8),
        "Cork": make_mat("Mat_Prop_Cork", "#9A6B40", roughness=0.90),
    }


def add_lathe(bm, profile, n_seg, angle_offset=0.0, cap_bottom=True, cap_top=True, face_mat_fn=None):
    """profile: list of (z, radius, mat_idx)"""
    v_rings = []
    for z, rad, _ in profile:
        ring = []
        for i in range(n_seg):
            a = angle_offset + 2.0 * math.pi * i / n_seg
            ring.append(bm.verts.new(Vector((rad * math.cos(a), rad * math.sin(a), z))))
        v_rings.append(ring)

    for r_i in range(len(v_rings) - 1):
        r0, r1 = v_rings[r_i], v_rings[r_i + 1]
        default_m = profile[r_i][2]
        for s in range(n_seg):
            sn = (s + 1) % n_seg
            f = bm.faces.new((r0[s], r0[sn], r1[sn], r1[s]))
            f.material_index = face_mat_fn(r_i, s, default_m) if face_mat_fn else default_m
            f.smooth = False

    if cap_bottom:
        f = bm.faces.new(list(reversed(v_rings[0])))
        f.material_index = profile[0][2]
        f.smooth = False
    if cap_top:
        f = bm.faces.new(v_rings[-1])
        f.material_index = profile[-1][2]
        f.smooth = False


def finalize_mesh(name, bm, mats):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name + "_Mesh")
    bm.to_mesh(mesh)
    bm.free()

    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    for m in mats.values():
        obj.data.materials.append(m)

    mesh.calc_loop_triangles()
    print(f"[{name}] Verts={len(mesh.vertices)} | Polys={len(mesh.polygons)} | Tris={len(mesh.loop_triangles)}")
    return obj


def build_wooden_barrel(mats):
    M = {k: i for i, k in enumerate(mats.keys())}
    bm = bmesh.new()

    # Barril abombado octogonal (10 lados) con duelas alternas + 2 aros de hierro en relieve
    profile = [
        (0.00, 0.30, M["WoodDark"]),
        (0.14, 0.34, M["IronBand"]),   # aro inferior
        (0.22, 0.355, M["IronBand"]),
        (0.24, 0.35, M["WoodLight"]),  # cuerpo central abombado
        (0.47, 0.38, M["WoodLight"]),
        (0.70, 0.35, M["IronBand"]),   # aro superior
        (0.78, 0.355, M["IronBand"]),
        (0.80, 0.33, M["WoodDark"]),
        (0.94, 0.30, M["WoodDark"]),   # borde superior
        (0.88, 0.26, M["WoodDark"]),   # tapa hundida
    ]

    def stave_mat(r_i, s, default_m):
        if default_m == M["WoodLight"]:
            return M["WoodLight"] if (s % 2 == 0) else M["WoodDark"]
        return default_m

    add_lathe(bm, profile, n_seg=10, cap_bottom=True, cap_top=True, face_mat_fn=stave_mat)
    return finalize_mesh("Prop_WoodenBarrel", bm, mats)


def build_clay_urn(mats):
    M = {k: i for i, k in enumerate(mats.keys())}
    bm = bmesh.new()

    # Anfora/vasija de barro de mazmorra con cuello estrecho y banda ornamental carmesi y oro
    profile = [
        (0.00, 0.19, M["ClayDark"]),
        (0.12, 0.25, M["ClayBase"]),
        (0.32, 0.31, M["ClayBase"]),
        (0.46, 0.32, M["TrimCrimson"]),  # banda decorativa carmesi
        (0.56, 0.29, M["TrimGold"]),     # filete dorado
        (0.60, 0.27, M["ClayBase"]),
        (0.70, 0.16, M["ClayDark"]),     # cuello estrecho
        (0.80, 0.17, M["ClayBase"]),
        (0.86, 0.22, M["TrimCrimson"]),  # labio superior acampanado
        (0.84, 0.15, M["ClayDark"]),     # interior oscuro
    ]
    add_lathe(bm, profile, n_seg=10, cap_bottom=True, cap_top=True)
    return finalize_mesh("Prop_ClayUrn", bm, mats)


def build_heal_pickup(mats):
    M = {k: i for i, k in enumerate(mats.keys())}
    bm = bmesh.new()

    # Frasco curativo esmeralda brillante (octogonal tipo gema/elixir, origen en centro de masa Z~0)
    profile = [
        (-0.18, 0.08, M["IronBand"]),
        (-0.12, 0.15, M["EmeraldGlow"]),
        (0.02,  0.16, M["EmeraldGlow"]),
        (0.11,  0.09, M["TrimGold"]),    # cuello dorado
        (0.16,  0.06, M["TrimGold"]),
        (0.21,  0.075, M["TrimGold"]),   # borde
        (0.26,  0.055, M["Cork"]),       # tapon de corcho
    ]
    add_lathe(bm, profile, n_seg=8, angle_offset=math.pi / 8.0, cap_bottom=True, cap_top=True)
    return finalize_mesh("Prop_HealPickup", bm, mats)


def export_fbx(obj, filename):
    out_path = os.path.join(ENV_MODEL_DIR, filename)
    saved_loc = obj.location.copy()
    obj.location = Vector((0.0, 0.0, 0.0))

    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    bpy.ops.export_scene.fbx(
        filepath=out_path,
        use_selection=True,
        object_types={"MESH"},
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        use_tspace=False,
        bake_anim=False,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        use_space_transform=True,
        axis_forward="-Z",
        axis_up="Y",
    )
    obj.location = saved_loc
    print(f"Exported: {out_path}")


def render_lineup(barrel, urn, flask):
    barrel.location = Vector((-1.15, 0.0, 0.0))
    urn.location = Vector((0.0, 0.0, 0.0))
    flask.location = Vector((0.95, 0.0, 0.45))

    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x = 1024
    scene.render.resolution_y = 640
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"

    world = bpy.data.worlds.new("PropsWorld")
    scene.world = world
    bg = world.node_tree.nodes.get("Background") if world.node_tree else None
    if bg:
        bg.inputs["Color"].default_value = srgb_to_linear((0.18, 0.21, 0.27))
        bg.inputs["Strength"].default_value = 0.85

    bpy.ops.mesh.primitive_plane_add(size=12.0, location=(0.0, 0.0, 0.0))
    floor = bpy.context.active_object
    floor.data.materials.append(make_mat("Mat_Floor", "#282D37", roughness=0.92))

    def add_light(name, loc, rot_deg, energy, color, size=2.5):
        ld = bpy.data.lights.new(name=name, type="AREA")
        ld.energy = energy
        ld.color = color
        ld.size = size
        lo = bpy.data.objects.new(name=name, object_data=ld)
        bpy.context.collection.objects.link(lo)
        lo.location = loc
        lo.rotation_euler = Euler(tuple(math.radians(a) for a in rot_deg), "XYZ")

    add_light("_Key", (-2.2, -3.2, 2.8), (55, 0, -32), 260.0, (1.0, 0.96, 0.90), 2.5)
    add_light("_Fill", (2.6, -2.4, 1.8), (65, 0, 48), 110.0, (0.78, 0.92, 1.0), 2.5)
    add_light("_Rim", (0.2, 2.8, 2.2), (60, 0, 175), 160.0, (1.0, 0.95, 0.88), 2.5)

    cd = bpy.data.cameras.new("_Cam")
    cd.lens = 45.0
    co = bpy.data.objects.new("_Cam", cd)
    bpy.context.collection.objects.link(co)
    scene.camera = co

    co.location = Vector((-0.25, -3.35, 1.15))
    co.rotation_euler = (Vector((-0.05, 0.0, 0.45)) - co.location).to_track_quat("-Z", "Y").to_euler()
    scene.render.filepath = os.path.join(PREVIEW_DIR, "destructible_props_lineup.png")
    bpy.ops.render.render(write_still=True)


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    mats = create_materials()

    barrel = build_wooden_barrel(mats)
    urn = build_clay_urn(mats)
    flask = build_heal_pickup(mats)

    export_fbx(barrel, "Prop_WoodenBarrel.fbx")
    export_fbx(urn, "Prop_ClayUrn.fbx")
    export_fbx(flask, "Prop_HealPickup.fbx")

    render_lineup(barrel, urn, flask)
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)
    print(f"Saved Blend: {BLEND_OUT}")


if __name__ == "__main__":
    main()
