import math
import os
import bpy
import bmesh
from mathutils import Euler, Matrix, Vector

# ==============================================================================
# KatanaDungeon - Props Modulares Low Poly de Mazmorra (Paso 10)
# Estilo low-poly plano coherente con Player_Hero y Enemy_SkeletonWarrior:
#   1. Env_DungeonPillar.fbx      - Pilar de piedra biselado con basa y capitel
#   2. Env_DungeonBrazier.fbx     - Brasero octogonal de hierro con brasas
#   3. Env_DungeonArchGate.fbx    - Portal monumental de mazmorra con reja y estandartes
#   4. Env_DungeonWallSegment.fbx - Tramo de muralla con contrafuertes y almenas
# Escala real (1u = 1m), origen en base (Z=0), transformaciones aplicadas.
# ==============================================================================

PROJECT_ROOT = r"C:\ProyectosUnity\KatanaDungeon"
BLEND_OUT = os.path.join(PROJECT_ROOT, "BlenderSource", "Dungeon_Props_Pack.blend")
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


def make_mat(name, hex_color, roughness=0.86, metallic=0.0, emission_hex=None, emission_strength=0.0):
    mat = bpy.data.materials.new(name=name)
    bsdf = mat.node_tree.nodes.get("Principled BSDF") if mat.node_tree else None
    if bsdf:
        bsdf.inputs["Base Color"].default_value = hex_rgba(hex_color)
        bsdf.inputs["Roughness"].default_value = roughness
        bsdf.inputs["Metallic"].default_value = metallic
        if emission_hex and "Emission Color" in bsdf.inputs:
            bsdf.inputs["Emission Color"].default_value = hex_rgba(emission_hex)
            bsdf.inputs["Emission Strength"].default_value = emission_strength
    return mat


def create_materials():
    return {
        "StoneDark": make_mat("Mat_Env_StoneDark", "#363C46", roughness=0.90, metallic=0.0),
        "StoneMid": make_mat("Mat_Env_StoneMid", "#4D5563", roughness=0.88, metallic=0.0),
        "StoneLight": make_mat("Mat_Env_StoneLight", "#677080", roughness=0.84, metallic=0.0),
        "Moss": make_mat("Mat_Env_Moss", "#3B4F3B", roughness=0.92, metallic=0.0),
        "IronDark": make_mat("Mat_Env_IronDark", "#2A2E35", roughness=0.52, metallic=0.68),
        "Bronze": make_mat("Mat_Env_Bronze", "#9E7838", roughness=0.38, metallic=0.65),
        "BannerCrimson": make_mat("Mat_Env_BannerCrimson", "#7E1B22", roughness=0.86, metallic=0.0),
        "Ember": make_mat("Mat_Env_Ember", "#FF6B1A", roughness=0.40, metallic=0.0, emission_hex="#FF5E14", emission_strength=3.5),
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


def add_prism(bm, z_specs, n_seg, angle_offset=0.0, cap_bottom=True, cap_top=True):
    """z_specs: list of (z, rx, ry, mat_idx)"""
    v_rings = []
    for z, rx, ry, _ in z_specs:
        ring = []
        for i in range(n_seg):
            a = angle_offset + 2.0 * math.pi * i / n_seg
            ring.append(bm.verts.new(Vector((rx * math.cos(a), ry * math.sin(a), z))))
        v_rings.append(ring)

    for r_i in range(len(v_rings) - 1):
        r0, r1 = v_rings[r_i], v_rings[r_i + 1]
        m_i = z_specs[r_i][3]
        for s in range(n_seg):
            sn = (s + 1) % n_seg
            f = bm.faces.new((r0[s], r0[sn], r1[sn], r1[s]))
            f.material_index = m_i
            f.smooth = False

    if cap_bottom:
        f = bm.faces.new(list(reversed(v_rings[0])))
        f.material_index = z_specs[0][3]
        f.smooth = False
    if cap_top:
        f = bm.faces.new(v_rings[-1])
        f.material_index = z_specs[-1][3]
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


def build_pillar(mats):
    M = {k: i for i, k in enumerate(mats.keys())}
    bm = bmesh.new()

    # Basa escalonada cuadrada + fuste octogonal biselado con anillos de hierro + capitel
    add_box(bm, Vector((0, 0, 0.18)), (1.50, 1.50, 0.36), M["StoneDark"])
    add_box(bm, Vector((0, 0, 0.46)), (1.28, 1.28, 0.22), M["StoneMid"])

    # Fuste octogonal de piedra con ligero adelgazamiento y acentos de piedra clara
    shaft = [
        (0.56, 0.56, 0.56, M["StoneMid"]),
        (1.60, 0.54, 0.54, M["StoneLight"]),
        (1.72, 0.58, 0.58, M["IronDark"]),
        (1.88, 0.58, 0.58, M["StoneMid"]),
        (1.94, 0.52, 0.52, M["StoneMid"]),
        (3.45, 0.50, 0.50, M["StoneLight"]),
        (3.55, 0.56, 0.56, M["IronDark"]),
        (3.70, 0.56, 0.56, M["StoneMid"]),
        (3.76, 0.50, 0.50, M["StoneMid"]),
        (4.55, 0.53, 0.53, M["StoneMid"]),
    ]
    add_prism(bm, shaft, n_seg=8, angle_offset=math.pi / 8.0)

    # Capitel robusto arriba
    add_box(bm, Vector((0, 0, 4.72)), (1.30, 1.30, 0.32), M["StoneLight"])
    add_box(bm, Vector((0, 0, 5.02)), (1.52, 1.52, 0.28), M["StoneDark"])
    # Toque sutil de musgo en la base
    add_box(bm, Vector((0.58, -0.58, 0.28)), (0.36, 0.36, 0.20), M["Moss"])

    return finalize_mesh("Env_DungeonPillar", bm, mats)


def build_brazier(mats):
    M = {k: i for i, k in enumerate(mats.keys())}
    bm = bmesh.new()

    # Pedestal octogonal de piedra + cuenco de hierro forjado + lecho brillante de brasas
    pedestal = [
        (0.00, 0.52, 0.52, M["StoneDark"]),
        (0.22, 0.48, 0.48, M["StoneMid"]),
        (0.32, 0.34, 0.34, M["StoneMid"]),
        (0.76, 0.30, 0.30, M["StoneLight"]),
        (0.86, 0.40, 0.40, M["IronDark"]),
        (0.96, 0.56, 0.56, M["IronDark"]),
        (1.18, 0.62, 0.62, M["IronDark"]),
        (1.24, 0.56, 0.56, M["Bronze"]),
        (1.14, 0.46, 0.46, M["IronDark"]),
    ]
    add_prism(bm, pedestal, n_seg=8, angle_offset=math.pi / 8.0)

    # 4 refuerzos diagonales de bronce alrededor del cuenco
    for i in range(4):
        ang = i * math.pi * 0.5 + math.pi * 0.25
        cx, cy = 0.48 * math.cos(ang), 0.48 * math.sin(ang)
        add_box(bm, Vector((cx, cy, 1.04)), (0.10, 0.14, 0.36), M["Bronze"], rot_euler=(0.0, 0.0, ang))

    # Monticulo brillante de brasas/carbones en el interior
    embers = [
        (1.10, 0.44, 0.44, M["Ember"]),
        (1.22, 0.34, 0.34, M["Ember"]),
        (1.29, 0.16, 0.16, M["Ember"]),
    ]
    add_prism(bm, embers, n_seg=6, cap_bottom=False, cap_top=True)

    return finalize_mesh("Env_DungeonBrazier", bm, mats)


def build_arch_gate(mats):
    M = {k: i for i, k in enumerate(mats.keys())}
    bm = bmesh.new()

    # Dos torres/pilastras laterales de 5.4 m de altura (paso libre interior de 4.2 m)
    for sx in (-2.6, 2.6):
        add_box(bm, Vector((sx, 0, 0.25)), (1.55, 1.55, 0.50), M["StoneDark"])
        add_box(bm, Vector((sx, 0, 2.55)), (1.28, 1.28, 4.10), M["StoneMid"])
        add_box(bm, Vector((sx, 0, 4.82)), (1.50, 1.50, 0.46), M["StoneLight"])
        add_box(bm, Vector((sx, 0, 5.25)), (1.22, 1.22, 0.42), M["StoneDark"])
        # Estandarte carmesi colgando hacia adelante (-Y en Blender = frente)
        add_box(bm, Vector((sx, -0.72, 3.95)), (0.86, 0.08, 0.08), M["Bronze"])
        add_box(bm, Vector((sx, -0.72, 2.95)), (0.74, 0.05, 1.92), M["BannerCrimson"])
        add_box(bm, Vector((sx, -0.73, 2.02)), (0.46, 0.06, 0.26), M["Bronze"])

    # Dintel superior con dovelas/clave central estilo mazmorra
    add_box(bm, Vector((0, 0, 4.65)), (4.40, 1.18, 0.72), M["StoneDark"])
    add_box(bm, Vector((0, 0, 5.18)), (5.80, 1.38, 0.38), M["StoneLight"])
    # Piedra clave prominente al centro
    add_box(bm, Vector((0, -0.06, 4.72)), (0.76, 1.34, 0.96), M["StoneLight"])
    # Almenas superiores
    for bx in (-2.4, -1.2, 0.0, 1.2, 2.4):
        add_box(bm, Vector((bx, 0, 5.62)), (0.68, 0.96, 0.52), M["StoneMid"])

    # Reja / Rastrillo de hierro (portcullis) cerrado detras del arco
    for rx in (-1.65, -1.10, -0.55, 0.0, 0.55, 1.10, 1.65):
        add_box(bm, Vector((rx, 0.12, 2.20)), (0.09, 0.09, 4.30), M["IronDark"])
    for rz in (0.75, 1.85, 2.95, 3.95):
        add_box(bm, Vector((0, 0.12, rz)), (3.95, 0.11, 0.10), M["IronDark"])

    return finalize_mesh("Env_DungeonArchGate", bm, mats)


def build_wall_segment(mats):
    M = {k: i for i, k in enumerate(mats.keys())}
    bm = bmesh.new()

    # Muralla solida de 6.0 m de ancho x 4.6 m de alto x 1.0 m de espesor con zocalo, contrafuertes y almenas
    add_box(bm, Vector((0, 0, 0.32)), (6.00, 1.26, 0.64), M["StoneDark"])
    add_box(bm, Vector((0, 0, 2.25)), (6.00, 0.96, 3.24), M["StoneMid"])
    add_box(bm, Vector((0, 0, 4.02)), (6.04, 1.18, 0.32), M["StoneLight"])

    # 2 contrafuertes verticales con moldura
    for cx in (-2.10, 2.10):
        add_box(bm, Vector((cx, -0.52, 1.95)), (0.66, 0.34, 3.85), M["StoneDark"])
        add_box(bm, Vector((cx, -0.56, 3.92)), (0.74, 0.42, 0.24), M["StoneLight"])

    # Almenas superiores
    for mx in (-2.25, -0.75, 0.75, 2.25):
        add_box(bm, Vector((mx, 0, 4.46)), (0.95, 0.96, 0.58), M["StoneMid"])

    # Losa decorativa central en relieve
    add_box(bm, Vector((0, -0.50, 2.15)), (2.40, 0.08, 1.45), M["StoneLight"])

    return finalize_mesh("Env_DungeonWallSegment", bm, mats)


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


def setup_studio_and_render(objs):
    # Distribuir los 4 props en linea para el render de catalogo
    objs[0].location = Vector((-6.2, 0.0, 0.0))   # Wall
    objs[1].location = Vector((-1.4, 0.2, 0.0))   # Pillar
    objs[2].location = Vector((0.8, -0.4, 0.0))   # Brazier
    objs[3].location = Vector((5.6, 0.0, 0.0))    # ArchGate

    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x = 1280
    scene.render.resolution_y = 720
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"

    world = bpy.data.worlds.new("DungeonStudioWorld")
    scene.world = world
    bg = world.node_tree.nodes.get("Background") if world.node_tree else None
    if bg:
        bg.inputs["Color"].default_value = srgb_to_linear((0.14, 0.17, 0.23))
        bg.inputs["Strength"].default_value = 0.85

    bpy.ops.mesh.primitive_plane_add(size=36.0, location=(0.0, 0.0, 0.0))
    floor = bpy.context.active_object
    fmat = make_mat("Mat_StudioFloor", "#262B34", roughness=0.92)
    floor.data.materials.append(fmat)

    def add_light(name, loc, rot_deg, energy, color, size=6.0):
        ldata = bpy.data.lights.new(name=name, type="AREA")
        ldata.energy = energy
        ldata.color = color
        ldata.size = size
        lobj = bpy.data.objects.new(name=name, object_data=ldata)
        bpy.context.collection.objects.link(lobj)
        lobj.location = loc
        lobj.rotation_euler = Euler(tuple(math.radians(a) for a in rot_deg), "XYZ")

    add_light("_Key", (-5.0, -12.0, 10.0), (52, 0, -22), 2400.0, (0.95, 0.94, 1.0), 8.0)
    add_light("_WarmBrazier", (0.8, -1.2, 2.2), (65, 0, 10), 220.0, (1.0, 0.56, 0.22), 1.4)
    add_light("_Rim", (6.0, 10.0, 8.0), (55, 0, 155), 1400.0, (0.75, 0.86, 1.0), 8.0)

    cam_data = bpy.data.cameras.new("_Cam")
    cam_data.lens = 38.0
    cam_obj = bpy.data.objects.new("_Cam", cam_data)
    bpy.context.collection.objects.link(cam_obj)
    scene.camera = cam_obj

    def shoot(fname, pos, tgt):
        cam_obj.location = Vector(pos)
        cam_obj.rotation_euler = (Vector(tgt) - cam_obj.location).to_track_quat("-Z", "Y").to_euler()
        scene.render.filepath = os.path.join(PREVIEW_DIR, fname)
        bpy.ops.render.render(write_still=True)

    shoot("dungeon_props_lineup.png", (-1.5, -16.5, 5.2), (0.0, 0.0, 2.3))
    shoot("dungeon_props_closeup.png", (3.2, -9.8, 3.0), (3.6, 0.0, 2.2))


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    mats = create_materials()

    wall = build_wall_segment(mats)
    pillar = build_pillar(mats)
    brazier = build_brazier(mats)
    arch = build_arch_gate(mats)

    export_fbx(wall, "Env_DungeonWallSegment.fbx")
    export_fbx(pillar, "Env_DungeonPillar.fbx")
    export_fbx(brazier, "Env_DungeonBrazier.fbx")
    export_fbx(arch, "Env_DungeonArchGate.fbx")

    setup_studio_and_render([wall, pillar, brazier, arch])
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)
    print(f"Saved Blend: {BLEND_OUT}")


if __name__ == "__main__":
    main()
