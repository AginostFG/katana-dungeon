import math
import os
import bpy
import bmesh
from mathutils import Matrix, Vector, Euler

# ==============================================================================
# KatanaDungeon - Arma Enemigo 2: Escudo Desgastado (Enemy_Shield_Worn)
# - Estilo low-poly plano coherente con Enemy_SkeletonWarrior
# - Estetica desgastada: tablones de madera vieja, aro metalico golpeado con
#   una muesca/hachazo visible en el borde, oxido, umbo central y correas atras
# - Presupuesto: <= 500 triangulos (y <= 500 poligonos)
# - Origen (0,0,0) en el agarre trasero; cara frontal mira a -Y (Blender) = +Z (Unity)
# ==============================================================================

PROJECT_ROOT = r"C:\ProyectosUnity\KatanaDungeon"
BLEND_OUT = os.path.join(PROJECT_ROOT, "BlenderSource", "Enemy_Shield_Worn.blend")
FBX_OUT = os.path.join(PROJECT_ROOT, "Assets", "_Project", "Models", "Enemy_Shield_Worn.fbx")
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


def make_flat_material(name, hex_color, roughness=0.78, metallic=0.0):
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
        "WoodMid": make_flat_material("Mat_Sh_WoodMid", "#664226", roughness=0.86, metallic=0.0),
        "WoodDark": make_flat_material("Mat_Sh_WoodDark", "#472C19", roughness=0.88, metallic=0.0),
        "WoodWorn": make_flat_material("Mat_Sh_WoodWorn", "#7E5637", roughness=0.85, metallic=0.0),
        "IronMid": make_flat_material("Mat_Sh_IronMid", "#7A828C", roughness=0.46, metallic=0.66),
        "IronDark": make_flat_material("Mat_Sh_IronDark", "#444A53", roughness=0.55, metallic=0.58),
        "Rust": make_flat_material("Mat_Sh_Rust", "#6E3E26", roughness=0.82, metallic=0.25),
        "LeatherDark": make_flat_material("Mat_Sh_LeatherDark", "#3E2617", roughness=0.86, metallic=0.0),
    }


def add_box(bm, center, size_xyz, mat_idx, rot_euler=(0, 0, 0)):
    rot = Euler(rot_euler, 'XYZ').to_matrix().to_4x4()
    scl = Matrix.Diagonal((size_xyz[0], size_xyz[1], size_xyz[2], 1.0))
    trn = Matrix.Translation(center)
    xf = trn @ rot @ scl
    ret = bmesh.ops.create_cube(bm, size=1.0, matrix=xf)
    verts = set(ret["verts"])
    for f in bm.faces:
        if all(v in verts for v in f.verts):
            f.material_index = mat_idx
            f.smooth = False


def build_worn_shield_mesh(mats):
    mat_names = list(mats.keys())
    M = {name: idx for idx, name in enumerate(mat_names)}

    bm = bmesh.new()

    # ==========================================================================
    # 1. CUERPO REDONDO DE MADERA DESGASTADA + ARO DE HIERRO GOLPEADO
    #    Radio ~0.31 m (diametro ~0.62 m), ligeramente convexo hacia -Y (frente)
    #    Con 1 muesca/hachazo marcado en el borde superior-derecho y tablones alternos
    # ==========================================================================
    n_seg = 12
    # Radios ligeramente irregulares + muesca profunda en i=2 (hachazo visible en silueta!)
    outer_r = []
    inner_r = []
    for i in range(n_seg):
        r = 0.315
        if i == 2:
            r = 0.258  # hachazo / mordida de batalla en borde superior-derecho!
        elif i == 7:
            r = 0.298  # abolladura sutil en borde inferior-izquierdo
        elif i in (1, 3):
            r = 0.310
        outer_r.append(r)
        inner_r.append(r - 0.044)

    # Anillos en el plano XZ (el escudo mira hacia -Y, espalda hacia +Y donde esta el agarre en 0,0,0)
    # El centro del escudo en Y queda ligeramente delante del agarre (y_back = -0.040, y_front = -0.072)
    y_back_outer = -0.036
    y_back_inner = -0.044
    y_front_outer = -0.066
    y_front_inner = -0.076
    y_front_center = -0.092
    y_back_center = -0.052

    # Creamos vertices del aro exterior (frente y atras) y aro interior (borde madera/hierro)
    v_f_out = []
    v_b_out = []
    v_f_in = []
    v_b_in = []

    for i in range(n_seg):
        ang = 2.0 * math.pi * i / n_seg
        cx = math.cos(ang)
        cz = math.sin(ang)
        ro = outer_r[i]
        ri = inner_r[i]
        v_f_out.append(bm.verts.new(Vector((ro * cx, y_front_outer, ro * cz))))
        v_b_out.append(bm.verts.new(Vector((ro * cx, y_back_outer, ro * cz))))
        v_f_in.append(bm.verts.new(Vector((ri * cx, y_front_inner, ri * cz))))
        v_b_in.append(bm.verts.new(Vector((ri * cx, y_back_inner, ri * cz))))

    v_f_ctr = bm.verts.new(Vector((0.0, y_front_center, 0.0)))
    v_b_ctr = bm.verts.new(Vector((0.0, y_back_center, 0.0)))

    # Caras del aro metalico (borde + cara frontal del aro + cara trasera del aro)
    wood_cycle = [M["WoodMid"], M["WoodDark"], M["WoodWorn"], M["WoodMid"]]

    for i in range(n_seg):
        i_next = (i + 1) % n_seg

        # Material del aro metalico: hierro oscuro/gris con segmentos oxidados en el hachazo y abolladura
        if i in (1, 2, 7):
            rim_mat = M["Rust"]
        elif i in (0, 4, 8, 10):
            rim_mat = M["IronMid"]
        else:
            rim_mat = M["IronDark"]

        # Borde perimetral del escudo
        f_edge = bm.faces.new((v_b_out[i], v_b_out[i_next], v_f_out[i_next], v_f_out[i]))
        f_edge.material_index = rim_mat
        f_edge.smooth = False

        # Aro metalico frontal (un poco en relieve respecto a la madera)
        f_rim_f = bm.faces.new((v_f_out[i], v_f_out[i_next], v_f_in[i_next], v_f_in[i]))
        f_rim_f.material_index = rim_mat
        f_rim_f.smooth = False

        # Aro metalico trasero
        f_rim_b = bm.faces.new((v_b_in[i], v_b_in[i_next], v_b_out[i_next], v_b_out[i]))
        f_rim_b.material_index = M["IronDark"]
        f_rim_b.smooth = False

        # Sectores de madera desgastada (alternando tonos para simular tablones)
        w_mat = wood_cycle[i % len(wood_cycle)]
        if i == 2:
            w_mat = M["WoodWorn"]  # madera astillada mas clara junto al hachazo!

        f_wf = bm.faces.new((v_f_in[i], v_f_in[i_next], v_f_ctr))
        f_wf.material_index = w_mat
        f_wf.smooth = False

        f_wb = bm.faces.new((v_b_in[i_next], v_b_in[i], v_b_ctr))
        f_wb.material_index = M["WoodDark"]
        f_wb.smooth = False

    # ==========================================================================
    # 2. REFUERZO METALICO DIAGONAL + UMBO (COPA CENTRAL DE HIERRO) EN EL FRENTE
    # ==========================================================================
    # Dos tiras metalicas remachadas cruzando el frente de madera (ligeramente desgastadas)
    add_box(bm, Vector((0.0, -0.082, 0.0)), (0.50, 0.016, 0.048), M["IronDark"], rot_euler=(0.0, 0.14, 0.0))
    add_box(bm, Vector((0.0, -0.080, 0.0)), (0.048, 0.014, 0.48), M["IronDark"], rot_euler=(0.0, 0.14, 0.0))

    # Umbo central (cupula octogonal metalica sobresaliendo hacia -Y)
    u_seg = 8
    umbo_rings = [
        (0.098, -0.086, M["IronDark"]),  # brida exterior
        (0.072, -0.098, M["IronMid"]),   # base cupula
        (0.048, -0.122, M["IronMid"]),   # medio cupula
        (0.018, -0.136, M["IronMid"]),   # punta cupula
    ]
    uv_rings = []
    for rad, y_pos, _ in umbo_rings:
        ring = []
        for i in range(u_seg):
            ang = math.pi / 8.0 + 2.0 * math.pi * i / u_seg
            ring.append(bm.verts.new(Vector((rad * math.cos(ang), y_pos, rad * math.sin(ang)))))
        uv_rings.append(ring)

    for r_i in range(len(uv_rings) - 1):
        m_i = umbo_rings[r_i][2]
        for s in range(u_seg):
            s_next = (s + 1) % u_seg
            f = bm.faces.new((uv_rings[r_i][s], uv_rings[r_i][s_next], uv_rings[r_i + 1][s_next], uv_rings[r_i + 1][s]))
            f.material_index = m_i
            f.smooth = False

    f_umbo_cap = bm.faces.new(uv_rings[-1])
    f_umbo_cap.material_index = M["IronMid"]
    f_umbo_cap.smooth = False

    # ==========================================================================
    # 3. AGARRE Y CORREA DE CUERO TRASEROS CENTRADOS EN EL ORIGEN (0, 0, 0)
    # ==========================================================================
    # Barra de agarre vertical/horizontal en (0, 0, 0) + 2 soportes hacia la madera
    add_box(bm, Vector((0.0, 0.0, 0.0)), (0.032, 0.026, 0.165), M["LeatherDark"])
    add_box(bm, Vector((0.0, -0.022, 0.075)), (0.034, 0.046, 0.028), M["IronDark"])
    add_box(bm, Vector((0.0, -0.022, -0.075)), (0.034, 0.046, 0.028), M["IronDark"])
    # Segunda correa para antebrazo desplazada en X
    add_box(bm, Vector((0.125, -0.016, 0.0)), (0.028, 0.038, 0.145), M["LeatherDark"])

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)

    mesh = bpy.data.meshes.new("Enemy_Shield_Worn_Mesh")
    bm.to_mesh(mesh)
    bm.free()

    obj = bpy.data.objects.new("Enemy_Shield_Worn", mesh)
    bpy.context.collection.objects.link(obj)
    for mat in mats.values():
        obj.data.materials.append(mat)

    mesh.calc_loop_triangles()
    tri_count = len(mesh.loop_triangles)
    xs = [v.co.x for v in mesh.vertices]
    ys = [v.co.y for v in mesh.vertices]
    zs = [v.co.z for v in mesh.vertices]
    print("=== ENEMY_SHIELD_WORN STATS ===")
    print(f"Vertices: {len(mesh.vertices)} | Polygons: {len(mesh.polygons)} | Triangles: {tri_count}")
    print(f"Bounds X: [{min(xs):.3f}, {max(xs):.3f}] (W={max(xs)-min(xs):.3f}m)")
    print(f"Bounds Y: [{min(ys):.3f}, {max(ys):.3f}] (D={max(ys)-min(ys):.3f}m)")
    print(f"Bounds Z: [{min(zs):.3f}, {max(zs):.3f}] (H={max(zs)-min(zs):.3f}m)")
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

    add_light("_KeyLight", 'AREA', (-1.5, -1.8, 1.8), (55, 0, -40), 150.0, (1.0, 0.97, 0.92), 2.0)
    add_light("_FillLight", 'AREA', (1.6, -1.2, 1.2), (65, 0, 52), 80.0, (0.85, 0.92, 1.0), 2.2)
    add_light("_RimLight", 'AREA', (0.3, 1.8, 1.4), (60, 0, 170), 120.0, (1.0, 0.96, 0.90), 2.0)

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
    center = (0.0, -0.06, 0.0)
    views = [
        ("shield_front.png", (0.0, -1.35, 0.02), center),
        ("shield_side.png", (-1.35, -0.06, 0.02), center),
        ("shield_34.png", (-0.95, -1.05, 0.25), center),
        ("shield_back.png", (0.75, 1.15, 0.20), center),
    ]
    for filename, pos, tgt in views:
        aim_camera(cam_obj, pos, tgt)
        scene.render.filepath = os.path.join(PREVIEW_DIR, filename)
        bpy.ops.render.render(write_still=True)


def main():
    clear_scene()
    mats = create_materials()
    shield_obj, tri_count = build_worn_shield_mesh(mats)

    if tri_count > 500:
        print(f"WARNING: Triangle count ({tri_count}) exceeds 500 budget!")

    bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)
    export_fbx_unity(shield_obj, FBX_OUT)

    cam_obj = setup_render_studio()
    render_previews(cam_obj)


if __name__ == "__main__":
    main()
