import math
import os
import bpy
import bmesh
from mathutils import Euler, Matrix, Vector

# ==============================================================================
# KatanaDungeon v0.2 Bloque 4 - Arco, Flecha y Portal con Reja Movil (Low Poly)
#   1. Enemy_Bow_Worn.fbx        : Arco recurvo desgastado (~160 tris)
#   2. Enemy_Arrow.fbx           : Flecha con punta de hierro y plumas carmesi (~90 tris)
#   3. Env_DungeonArchOpen.fbx   : Arco monumental de piedra (paso libre para reja movil)
#   4. Env_DungeonPortcullis.fbx : Reja de hierro independiente que sube y baja!
# ==============================================================================

PROJECT_ROOT = r"C:\ProyectosUnity\KatanaDungeon"
BLEND_OUT = os.path.join(PROJECT_ROOT, "BlenderSource", "Archer_And_Gate_Pack.blend")
MODELS_DIR = os.path.join(PROJECT_ROOT, "Assets", "_Project", "Models")
ENV_MODEL_DIR = os.path.join(MODELS_DIR, "Environment")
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


def make_mat(name, hex_color, roughness=0.84, metallic=0.0):
    mat = bpy.data.materials.new(name=name)
    bsdf = mat.node_tree.nodes.get("Principled BSDF") if mat.node_tree else None
    if bsdf:
        bsdf.inputs["Base Color"].default_value = hex_rgba(hex_color)
        bsdf.inputs["Roughness"].default_value = roughness
        bsdf.inputs["Metallic"].default_value = metallic
    return mat


def create_materials():
    return {
        "BowWood": make_mat("Mat_Arc_Wood", "#5D3B22", roughness=0.86),
        "BowLeather": make_mat("Mat_Arc_Leather", "#3A2315", roughness=0.88),
        "BowString": make_mat("Mat_Arc_String", "#CFC6B4", roughness=0.82),
        "Iron": make_mat("Mat_Arc_Iron", "#6A727D", roughness=0.44, metallic=0.72),
        "Fletching": make_mat("Mat_Arc_Fletching", "#B8222B", roughness=0.78),
        "Bronze": make_mat("Mat_Env_Bronze", "#9E7838", roughness=0.38, metallic=0.65),
        "StoneDark": make_mat("Mat_Env_StoneDark", "#363C46", roughness=0.90),
        "StoneMid": make_mat("Mat_Env_StoneMid", "#4D5563", roughness=0.88),
        "StoneLight": make_mat("Mat_Env_StoneLight", "#677080", roughness=0.84),
        "IronDark": make_mat("Mat_Env_IronDark", "#2A2E35", roughness=0.52, metallic=0.68),
        "BannerCrimson": make_mat("Mat_Env_BannerCrimson", "#7E1B22", roughness=0.86),
    }


def add_box(bm, center, size_xyz, mat_idx, rot_euler=(0.0, 0.0, 0.0)):
    rot = Euler(rot_euler, "XYZ").to_matrix().to_4x4()
    scl = Matrix.Diagonal((size_xyz[0], size_xyz[1], size_xyz[2], 1.0))
    trn = Matrix.Translation(center)
    ret = bmesh.ops.create_cube(bm, size=1.0, matrix=trn @ rot @ scl)
    verts = set(ret["verts"])
    for f in bm.faces:
        if all(v in verts for v in f.verts):
            f.material_index = mat_idx
            f.smooth = False


def add_tube_along_points(bm, points_with_radii, n_seg, mat_idx):
    """points_with_radii: list of (Vector, rx, ry, mat_idx)"""
    v_rings = []
    for idx, (pt, rx, ry, _) in enumerate(points_with_radii):
        if idx == 0:
            tangent = (points_with_radii[1][0] - pt).normalized()
        elif idx == len(points_with_radii) - 1:
            tangent = (pt - points_with_radii[-2][0]).normalized()
        else:
            tangent = (points_with_radii[idx + 1][0] - points_with_radii[idx - 1][0]).normalized()

        side = Vector((1.0, 0.0, 0.0))
        if abs(tangent.dot(side)) > 0.9:
            side = Vector((0.0, 1.0, 0.0))
        binorm = tangent.cross(side).normalized()
        normal = binorm.cross(tangent).normalized()

        ring = []
        for s in range(n_seg):
            a = 2.0 * math.pi * s / n_seg
            p = pt + normal * (rx * math.cos(a)) + binorm * (ry * math.sin(a))
            ring.append(bm.verts.new(p))
        v_rings.append(ring)

    for r_i in range(len(v_rings) - 1):
        r0, r1 = v_rings[r_i], v_rings[r_i + 1]
        if r_i == len(v_rings) - 2:
            m_i = points_with_radii[-1][3]
        else:
            m_i = points_with_radii[r_i][3]
        for s in range(n_seg):
            sn = (s + 1) % n_seg
            f = bm.faces.new((r0[s], r0[sn], r1[sn], r1[s]))
            f.material_index = m_i
            f.smooth = False

    f0 = bm.faces.new(list(reversed(v_rings[0])))
    f0.material_index = points_with_radii[0][3]
    f0.smooth = False
    f1 = bm.faces.new(v_rings[-1])
    f1.material_index = points_with_radii[-1][3]
    f1.smooth = False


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


def build_worn_bow(mats):
    M = {k: i for i, k in enumerate(mats.keys())}
    bm = bmesh.new()

    # Arco recurvo en el plano YZ (empuñadura en 0,0,0; frente del arco hacia -Y en Blender = +Z en Unity)
    bow_pts = [
        (Vector((0.0, 0.20, -0.58)), 0.011, 0.013, M["Bronze"]),
        (Vector((0.0, 0.14, -0.46)), 0.014, 0.019, M["BowWood"]),
        (Vector((0.0, 0.04, -0.28)), 0.018, 0.024, M["BowWood"]),
        (Vector((0.0, 0.00, -0.10)), 0.020, 0.026, M["BowLeather"]),
        (Vector((0.0, 0.00,  0.00)), 0.021, 0.027, M["BowLeather"]),
        (Vector((0.0, 0.00,  0.10)), 0.020, 0.026, M["BowLeather"]),
        (Vector((0.0, 0.04,  0.28)), 0.018, 0.024, M["BowWood"]),
        (Vector((0.0, 0.14,  0.46)), 0.014, 0.019, M["BowWood"]),
        (Vector((0.0, 0.20,  0.58)), 0.011, 0.013, M["Bronze"]),
    ]
    add_tube_along_points(bm, bow_pts, n_seg=6, mat_idx=M["BowWood"])

    # Cuerda tensa entre ambos extremos
    add_box(bm, Vector((0.0, 0.205, 0.0)), (0.009, 0.009, 1.14), M["BowString"])

    return finalize_mesh("Enemy_Bow_Worn", bm, mats)


def build_arrow(mats):
    M = {k: i for i, k in enumerate(mats.keys())}
    bm = bmesh.new()

    # Flecha apuntando hacia -Y en Blender (= +Z forward en Unity!), longitud 0.80 m, origen en centro
    shaft_pts = [
        (Vector((0.0,  0.38, 0.0)), 0.011, 0.011, M["BowWood"]),
        (Vector((0.0, -0.26, 0.0)), 0.011, 0.011, M["BowWood"]),
        (Vector((0.0, -0.28, 0.0)), 0.026, 0.014, M["Iron"]),   # base punta ancha
        (Vector((0.0, -0.44, 0.0)), 0.002, 0.002, M["Iron"]),   # punta afilada
    ]
    add_tube_along_points(bm, shaft_pts, n_seg=4, mat_idx=M["BowWood"])

    # 3 plumas carmesi muy visibles en vuelo
    for i in range(3):
        ang = i * (2.0 * math.pi / 3.0)
        cx = 0.026 * math.cos(ang)
        cz = 0.026 * math.sin(ang)
        add_box(bm, Vector((cx, 0.30, cz)), (0.006, 0.15, 0.044), M["Fletching"], rot_euler=(0.0, ang, 0.0))

    return finalize_mesh("Enemy_Arrow", bm, mats)


def build_arch_open(mats):
    M = {k: i for i, k in enumerate(mats.keys())}
    bm = bmesh.new()

    # Identico al portal monumental del Paso 10 pero SIN reja fija, para alojar la reja movil!
    for sx in (-2.6, 2.6):
        add_box(bm, Vector((sx, 0, 0.25)), (1.55, 1.55, 0.50), M["StoneDark"])
        add_box(bm, Vector((sx, 0, 2.55)), (1.28, 1.28, 4.10), M["StoneMid"])
        add_box(bm, Vector((sx, 0, 4.82)), (1.50, 1.50, 0.46), M["StoneLight"])
        add_box(bm, Vector((sx, 0, 5.25)), (1.22, 1.22, 0.42), M["StoneDark"])
        add_box(bm, Vector((sx, -0.72, 3.95)), (0.86, 0.08, 0.08), M["Bronze"])
        add_box(bm, Vector((sx, -0.72, 2.95)), (0.74, 0.05, 1.92), M["BannerCrimson"])
        add_box(bm, Vector((sx, -0.73, 2.02)), (0.46, 0.06, 0.26), M["Bronze"])

    add_box(bm, Vector((0, 0, 4.65)), (4.40, 1.18, 0.72), M["StoneDark"])
    add_box(bm, Vector((0, 0, 5.18)), (5.80, 1.38, 0.38), M["StoneLight"])
    add_box(bm, Vector((0, -0.06, 4.72)), (0.76, 1.34, 0.96), M["StoneLight"])
    for bx in (-2.4, -1.2, 0.0, 1.2, 2.4):
        add_box(bm, Vector((bx, 0, 5.62)), (0.68, 0.96, 0.52), M["StoneMid"])

    return finalize_mesh("Env_DungeonArchOpen", bm, mats)


def build_portcullis(mats):
    M = {k: i for i, k in enumerate(mats.keys())}
    bm = bmesh.new()

    # Reja de hierro independiente (se eleva verticalmente dentro del portal al entrar cada oleada!)
    for rx in (-1.65, -1.10, -0.55, 0.0, 0.55, 1.10, 1.65):
        add_box(bm, Vector((rx, 0.0, 2.15)), (0.10, 0.10, 4.25), M["IronDark"])
        # Pua inferior de hierro
        add_box(bm, Vector((rx, 0.0, 0.06)), (0.14, 0.14, 0.12), M["Bronze"])
    for rz in (0.75, 1.85, 2.95, 3.95):
        add_box(bm, Vector((0, 0.0, rz)), (3.95, 0.12, 0.11), M["IronDark"])

    return finalize_mesh("Env_DungeonPortcullis", bm, mats)


def export_fbx(obj, out_path):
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


def render_preview(bow, arrow, arch, gate):
    arch.hide_render = True
    gate.hide_render = True

    bow.location = Vector((-0.38, 0.0, 0.65))
    bow.rotation_euler = Euler((0.0, 0.0, math.radians(-28.0)), "XYZ")
    arrow.location = Vector((0.35, 0.0, 0.65))
    arrow.rotation_euler = Euler((math.radians(32.0), 0.0, math.radians(-62.0)), "XYZ")

    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x = 960
    scene.render.resolution_y = 640
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"

    world = bpy.data.worlds.new("ArcherWorld")
    scene.world = world
    bg = world.node_tree.nodes.get("Background") if world.node_tree else None
    if bg:
        bg.inputs["Color"].default_value = srgb_to_linear((0.20, 0.24, 0.30))
        bg.inputs["Strength"].default_value = 0.85

    def add_light(name, loc, rot_deg, energy, color, size=2.0):
        ld = bpy.data.lights.new(name=name, type="AREA")
        ld.energy = energy
        ld.color = color
        ld.size = size
        lo = bpy.data.objects.new(name=name, object_data=ld)
        bpy.context.collection.objects.link(lo)
        lo.location = loc
        lo.rotation_euler = Euler(tuple(math.radians(a) for a in rot_deg), "XYZ")

    add_light("_Key", (-1.8, -2.5, 2.2), (55, 0, -35), 220.0, (1.0, 0.96, 0.90), 2.0)
    add_light("_Fill", (2.0, -1.8, 1.5), (65, 0, 48), 110.0, (0.82, 0.92, 1.0), 2.2)

    cd = bpy.data.cameras.new("_Cam")
    cd.lens = 50.0
    co = bpy.data.objects.new("_Cam", cd)
    bpy.context.collection.objects.link(co)
    scene.camera = co

    co.location = Vector((0.0, -2.75, 0.72))
    co.rotation_euler = (Vector((0.0, 0.0, 0.65)) - co.location).to_track_quat("-Z", "Y").to_euler()
    scene.render.filepath = os.path.join(PREVIEW_DIR, "archer_weapons_preview.png")
    bpy.ops.render.render(write_still=True)

    # Segunda vista previa: Portal abierto + Reja levadiza a medio abrir
    bow.hide_render = True
    arrow.hide_render = True
    arch.hide_render = False
    gate.hide_render = False
    arch.location = Vector((0.0, 0.0, 0.0))
    gate.location = Vector((0.0, 0.0, 1.55))  # Mostrada a medio subir!

    add_light("_GateKey", (-4.5, -7.5, 6.0), (58, 0, -28), 2600.0, (1.0, 0.90, 0.78), 4.0)
    add_light("_GateFill", (5.0, -6.0, 4.5), (65, 0, 38), 1100.0, (0.72, 0.85, 1.0), 4.5)
    co.location = Vector((2.6, -9.8, 3.3))
    co.rotation_euler = (Vector((0.0, 0.0, 2.7)) - co.location).to_track_quat("-Z", "Y").to_euler()
    scene.render.filepath = os.path.join(PREVIEW_DIR, "dungeon_gate_preview.png")
    bpy.ops.render.render(write_still=True)

    gate.location = Vector((0.0, 0.0, 0.0))


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    mats = create_materials()

    bow = build_worn_bow(mats)
    arrow = build_arrow(mats)
    arch = build_arch_open(mats)
    gate = build_portcullis(mats)

    export_fbx(bow, os.path.join(MODELS_DIR, "Enemy_Bow_Worn.fbx"))
    export_fbx(arrow, os.path.join(MODELS_DIR, "Enemy_Arrow.fbx"))
    export_fbx(arch, os.path.join(ENV_MODEL_DIR, "Env_DungeonArchOpen.fbx"))
    export_fbx(gate, os.path.join(ENV_MODEL_DIR, "Env_DungeonPortcullis.fbx"))

    render_preview(bow, arrow, arch, gate)
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)
    print(f"Saved Blend: {BLEND_OUT}")


if __name__ == "__main__":
    main()
