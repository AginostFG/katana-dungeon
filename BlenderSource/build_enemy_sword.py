import math
import os
import bpy
import bmesh
from mathutils import Matrix, Vector, Euler

# ==============================================================================
# KatanaDungeon - Arma Enemigo 1: Espada Desgastada (Enemy_Sword_Worn)
# - Estilo low-poly plano coherente con Enemy_SkeletonWarrior
# - Estetica desgastada: hoja mellada (2 muescas visibles), manchas de oxido,
#   guarda ligeramente torcida/golpeada y cuero envejecido
# - Presupuesto: <= 500 triangulos (y <= 500 poligonos)
# - Origen (0,0,0) en el centro de la empuñadura, eje largo en +Z (Blender) = +Y (Unity)
# ==============================================================================

PROJECT_ROOT = r"C:\ProyectosUnity\KatanaDungeon"
BLEND_OUT = os.path.join(PROJECT_ROOT, "BlenderSource", "Enemy_Sword_Worn.blend")
FBX_OUT = os.path.join(PROJECT_ROOT, "Assets", "_Project", "Models", "Enemy_Sword_Worn.fbx")
PREVIEW_DIR = os.path.join(
    r"C:\Users\Santiago Pestana\.gemini\antigravity\brain\b67b0166-daa3-4f06-b541-68797d40bd10",
    "previews",
)

os.makedirs(os.path.dirname(BLEND_OUT), exist_ok=True)
os.makedirs(os.path.dirname(FBX_OUT), exist_ok=True)
os.makedirs(PREVIEW_DIR, exist_ok=True)


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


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


def make_flat_material(name, hex_color, roughness=0.75, metallic=0.0):
    mat = bpy.data.materials.new(name=name)
    bsdf = mat.node_tree.nodes.get("Principled BSDF") if mat.node_tree else None
    if bsdf is not None:
        bsdf.inputs["Base Color"].default_value = hex_rgba(hex_color)
        bsdf.inputs["Roughness"].default_value = roughness
        bsdf.inputs["Metallic"].default_value = metallic
        if "Specular IOR Level" in bsdf.inputs:
            bsdf.inputs["Specular IOR Level"].default_value = 0.25 if metallic == 0.0 else 0.55
    return mat


def create_materials():
    return {
        "LeatherDark": make_flat_material("Mat_Sw_LeatherDark", "#462C1C", roughness=0.86, metallic=0.0),
        "LeatherMid": make_flat_material("Mat_Sw_LeatherMid", "#6B4429", roughness=0.84, metallic=0.0),
        "IronDark": make_flat_material("Mat_Sw_IronDark", "#434850", roughness=0.58, metallic=0.58),
        "IronMid": make_flat_material("Mat_Sw_IronMid", "#7A828C", roughness=0.48, metallic=0.66),
        "BladeEdge": make_flat_material("Mat_Sw_BladeEdge", "#B5BDC6", roughness=0.36, metallic=0.75),
        "Rust": make_flat_material("Mat_Sw_Rust", "#6E3E26", roughness=0.82, metallic=0.25),
    }


def add_loft(bm, rings, mat_idx, smooth=False, cap_start=True, cap_end=True, ring_mats=None, face_mat_fn=None):
    n_seg = len(rings[0])
    v_rings = [[bm.verts.new(p) for p in ring] for ring in rings]

    for r_i in range(len(v_rings) - 1):
        r0 = v_rings[r_i]
        r1 = v_rings[r_i + 1]
        default_m = ring_mats[r_i] if ring_mats is not None else mat_idx
        for s in range(n_seg):
            s_next = (s + 1) % n_seg
            m_i = face_mat_fn(r_i, s, n_seg) if face_mat_fn is not None else default_m
            f = bm.faces.new((r0[s], r0[s_next], r1[s_next], r1[s]))
            f.material_index = m_i
            f.smooth = smooth

    if cap_start:
        f = bm.faces.new(list(reversed(v_rings[0])))
        f.material_index = ring_mats[0] if ring_mats is not None else mat_idx
        f.smooth = smooth

    if cap_end:
        f = bm.faces.new(v_rings[-1])
        f.material_index = ring_mats[-1] if ring_mats is not None else mat_idx
        f.smooth = smooth


def oval_ring_z(z, rx, ry, n_seg=6, angle_offset=0.0):
    pts = []
    for i in range(n_seg):
        a = angle_offset + 2.0 * math.pi * i / n_seg
        pts.append(Vector((rx * math.cos(a), ry * math.sin(a), z)))
    return pts


def build_worn_sword_mesh(mats):
    mat_names = list(mats.keys())
    M = {name: idx for idx, name in enumerate(mat_names)}

    bm = bmesh.new()

    # ==========================================================================
    # 1. POMO Y EMPUÑADURA DE CUERO DESGASTADO (Z = -0.150 .. +0.105)
    #    Origen (0,0,0) exactamente en el centro de agarre
    # ==========================================================================
    hilt_spec = [
        (-0.152, 0.018, 0.020, M["IronDark"]),     # punta pomo
        (-0.132, 0.032, 0.034, M["IronDark"]),     # pomo hexagonal pesado
        (-0.106, 0.028, 0.030, M["Rust"]),         # collar oxidado
        (-0.095, 0.016, 0.021, M["LeatherDark"]),  # cuero base
        (-0.055, 0.018, 0.023, M["LeatherMid"]),   # tira desgastada
        (-0.015, 0.016, 0.021, M["LeatherDark"]),
        (0.025,  0.018, 0.023, M["LeatherMid"]),
        (0.065,  0.016, 0.021, M["LeatherDark"]),
        (0.102,  0.018, 0.024, M["IronDark"]),     # union con guarda
    ]
    h_rings = [oval_ring_z(z, rx, ry, n_seg=6, angle_offset=math.pi / 6.0) for z, rx, ry, _ in hilt_spec]
    h_mats = [hilt_spec[i][3] for i in range(len(hilt_spec) - 1)]
    add_loft(bm, h_rings, M["LeatherDark"], smooth=False, cap_start=True, cap_end=True, ring_mats=h_mats)

    # ==========================================================================
    # 2. GUARDA CRUZADA DE HIERRO VIEJO (Z = +0.100 .. +0.132, a lo largo de Y)
    #    Ligeramente asimetrica y con punta golpeada/oxidada
    # ==========================================================================
    guard_stations = [
        # (y, half_x, z_bot, z_top, mat_next)
        (-0.128, 0.011, 0.096, 0.124, M["Rust"]),      # extremo delantero ligeramente doblado y oxidado
        (-0.090, 0.015, 0.102, 0.130, M["IronDark"]),
        (-0.032, 0.020, 0.100, 0.135, M["IronDark"]),  # centro mas grueso
        (0.032,  0.020, 0.100, 0.135, M["IronDark"]),
        (0.088,  0.015, 0.103, 0.131, M["IronMid"]),
        (0.118,  0.010, 0.106, 0.126, M["IronDark"]),  # extremo trasero mas corto (desgastado/roto)
    ]
    g_rings = []
    for y, hx, zb, zt, _ in guard_stations:
        g_rings.append([
            Vector((-hx, y, zb)),
            Vector((hx, y, zb)),
            Vector((hx, y, zt)),
            Vector((-hx, y, zt)),
        ])
    g_mats = [guard_stations[i][4] for i in range(len(guard_stations) - 1)]
    add_loft(bm, g_rings, M["IronDark"], smooth=False, cap_start=True, cap_end=True, ring_mats=g_mats)

    # ==========================================================================
    # 3. HOJA ANCHA DESGASTADA Y MELLADA (Z = +0.132 .. +0.890)
    #    Perfil romboidal de 4 vertices (doble filo en -Y y +Y, nervio central en +-X)
    #    Con 2 muescas/mellas geometricas reales y parches de oxido
    # ==========================================================================
    # (z, y_front_edge, y_back_edge, half_thickness_x)
    blade_profile = [
        (0.132, -0.044,  0.044, 0.0115),  # 0: base junto a la guarda (zona oxidada)
        (0.220, -0.042,  0.042, 0.0110),  # 1
        (0.355, -0.040,  0.040, 0.0100),  # 2: antes de muesca 1
        (0.390, -0.022,  0.039, 0.0095),  # 3: MELLA 1 profunda en el filo delantero (-Y)!
        (0.425, -0.039,  0.039, 0.0092),  # 4: salida de muesca 1
        (0.555, -0.036,  0.036, 0.0085),  # 5: antes de muesca 2
        (0.590, -0.035,  0.020, 0.0082),  # 6: MELLA 2 profunda en el filo trasero (+Y)!
        (0.625, -0.034,  0.034, 0.0078),  # 7: salida de muesca 2
        (0.755, -0.028,  0.029, 0.0065),  # 8: estrechamiento hacia punta
        (0.815, -0.021,  0.022, 0.0052),  # 9: inicio bisel de punta
    ]

    b_rings = []
    for z, yf, yb, hx in blade_profile:
        b_rings.append([
            Vector((0.0, yf, z)),   # 0: filo delantero (-Y)
            Vector((hx, 0.0, z)),   # 1: nervio derecho (+X)
            Vector((0.0, yb, z)),   # 2: filo trasero (+Y)
            Vector((-hx, 0.0, z)),  # 3: nervio izquierdo (-X)
        ])

    v_br = [[bm.verts.new(p) for p in r] for r in b_rings]

    for r_i in range(len(v_br) - 1):
        r0 = v_br[r_i]
        r1 = v_br[r_i + 1]
        for s in range(4):
            s_next = (s + 1) % 4
            # Asignacion de materiales para simular acero viejo, filo claro y manchas de oxido
            if r_i == 0:
                m_i = M["Rust"] if s in (0, 2) else M["IronDark"]
            elif r_i in (2, 3) and s in (0, 3):
                m_i = M["Rust"]          # oxido alrededor de la mella 1
            elif r_i in (5, 6) and s in (1, 2):
                m_i = M["IronDark"]      # zona oscurecida en la mella 2
            elif s in (0, 3):
                m_i = M["BladeEdge"]     # bisel del filo delantero algo mas brillante
            else:
                m_i = M["IronMid"]       # cuerpo de hierro gris desgastado

            f = bm.faces.new((r0[s], r0[s_next], r1[s_next], r1[s]))
            f.material_index = m_i
            f.smooth = False

    # Punta ligeramente descentrada/desgastada
    tip_v = bm.verts.new(Vector((0.0, 0.003, 0.895)))
    last_r = v_br[-1]
    for s in range(4):
        s_next = (s + 1) % 4
        f = bm.faces.new((last_r[s], last_r[s_next], tip_v))
        f.material_index = M["BladeEdge"] if s in (0, 3) else M["IronMid"]
        f.smooth = False

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)

    mesh = bpy.data.meshes.new("Enemy_Sword_Worn_Mesh")
    bm.to_mesh(mesh)
    bm.free()

    obj = bpy.data.objects.new("Enemy_Sword_Worn", mesh)
    bpy.context.collection.objects.link(obj)
    for mat in mats.values():
        obj.data.materials.append(mat)

    mesh.calc_loop_triangles()
    tri_count = len(mesh.loop_triangles)
    xs = [v.co.x for v in mesh.vertices]
    ys = [v.co.y for v in mesh.vertices]
    zs = [v.co.z for v in mesh.vertices]
    print("=== ENEMY_SWORD_WORN STATS ===")
    print(f"Vertices: {len(mesh.vertices)} | Polygons: {len(mesh.polygons)} | Triangles: {tri_count}")
    print(f"Bounds X: [{min(xs):.3f}, {max(xs):.3f}] (W={max(xs)-min(xs):.3f}m)")
    print(f"Bounds Y: [{min(ys):.3f}, {max(ys):.3f}] (D={max(ys)-min(ys):.3f}m)")
    print(f"Bounds Z: [{min(zs):.3f}, {max(zs):.3f}] (L={max(zs)-min(zs):.3f}m)")
    return obj, tri_count


def export_fbx_unity(obj, fbx_path):
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    bpy.ops.export_scene.fbx(
        filepath=fbx_path,
        use_selection=True,
        object_types={'MESH'},
        use_mesh_modifiers=True,
        mesh_smooth_type='FACE',
        use_tspace=False,
        bake_anim=False,
        apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_ALL',
        use_space_transform=True,
        axis_forward='-Z',
        axis_up='Y',
    )
    print(f"Exported FBX: {fbx_path}")


def setup_render_studio():
    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_EEVEE'
    scene.render.resolution_x = 768
    scene.render.resolution_y = 768
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = 'PNG'

    world = bpy.data.worlds.new("StudioWorld")
    scene.world = world
    bg = world.node_tree.nodes.get("Background") if world.node_tree else None
    if bg:
        bg.inputs["Color"].default_value = srgb_to_linear((0.36, 0.41, 0.48))
        bg.inputs["Strength"].default_value = 0.85

    def add_light(name, ltype, loc, rot_deg, energy, color=(1, 1, 1), size=2.0):
        ldata = bpy.data.lights.new(name=name, type=ltype)
        ldata.energy = energy
        ldata.color = color
        if ltype == 'AREA':
            ldata.size = size
        lobj = bpy.data.objects.new(name=name, object_data=ldata)
        bpy.context.collection.objects.link(lobj)
        lobj.location = loc
        lobj.rotation_euler = Euler(tuple(math.radians(a) for a in rot_deg), 'XYZ')
        return lobj

    add_light("_KeyLight", 'AREA', (-1.8, -1.8, 2.0), (55, 0, -45), 160.0, (1.0, 0.97, 0.92), 2.0)
    add_light("_FillLight", 'AREA', (1.8, -1.2, 1.3), (65, 0, 52), 85.0, (0.85, 0.92, 1.0), 2.2)
    add_light("_RimLight", 'AREA', (0.4, 2.0, 1.6), (60, 0, 170), 120.0, (1.0, 0.96, 0.90), 2.0)

    cam_data = bpy.data.cameras.new("_PreviewCam")
    cam_data.lens = 55.0
    cam_obj = bpy.data.objects.new("_PreviewCam", cam_data)
    bpy.context.collection.objects.link(cam_obj)
    scene.camera = cam_obj
    return cam_obj


def aim_camera(cam_obj, cam_pos, target):
    cam_obj.location = Vector(cam_pos)
    direction = Vector(target) - cam_obj.location
    cam_obj.rotation_euler = direction.to_track_quat('-Z', 'Y').to_euler()


def render_previews(cam_obj):
    scene = bpy.context.scene
    center = (0.0, 0.0, 0.37)
    views = [
        ("sword_front.png", (-1.80, 0.0, 0.37), center),   # cara ancha (muestra las 2 mellas claramente!)
        ("sword_side.png", (0.0, -1.80, 0.37), center),    # perfil del filo y grosor
        ("sword_34.png", (-1.30, -1.25, 0.52), center),    # 3/4 completo
    ]
    for filename, pos, tgt in views:
        aim_camera(cam_obj, pos, tgt)
        scene.render.filepath = os.path.join(PREVIEW_DIR, filename)
        bpy.ops.render.render(write_still=True)


def main():
    clear_scene()
    mats = create_materials()
    sword_obj, tri_count = build_worn_sword_mesh(mats)

    if tri_count > 500:
        print(f"WARNING: Triangle count ({tri_count}) exceeds 500 budget!")

    bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)
    export_fbx_unity(sword_obj, FBX_OUT)

    cam_obj = setup_render_studio()
    render_previews(cam_obj)


if __name__ == "__main__":
    main()
