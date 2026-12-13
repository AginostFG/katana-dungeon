import math
import os
import bpy
import bmesh
from mathutils import Matrix, Vector, Euler

# ==============================================================================
# KatanaDungeon - Modelo 2: Katana del Protagonista (Katana_Hero)
# - Combina con Player_Hero: empuñadura negro/rojo, tsuba octogonal roja y negra,
#   habaki dorado-bronce, hoja curva con lomo gris acero y filo claro brillante
# - Presupuesto: <= 500 triangulos
# - Escala real (~1.37 m total), origen (0,0,0) en el centro de la empuñadura
# - Eje largo en +Z (Blender) = +Y (Unity), filo hacia -Y (Blender) = +Z (Unity)
# ==============================================================================

PROJECT_ROOT = r"C:\ProyectosUnity\KatanaDungeon"
BLEND_OUT = os.path.join(PROJECT_ROOT, "BlenderSource", "Katana_Hero.blend")
FBX_OUT = os.path.join(PROJECT_ROOT, "Assets", "_Project", "Models", "Katana_Hero.fbx")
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
            bsdf.inputs["Specular IOR Level"].default_value = 0.25 if metallic == 0.0 else 0.65
    return mat


def create_materials():
    return {
        "Charcoal": make_flat_material("Mat_Katana_Charcoal", "#1F2127", roughness=0.78, metallic=0.10),
        "Crimson": make_flat_material("Mat_Katana_Crimson", "#981E24", roughness=0.72, metallic=0.05),
        "CrimsonDark": make_flat_material("Mat_Katana_CrimsonDark", "#681318", roughness=0.75, metallic=0.05),
        "Gold": make_flat_material("Mat_Katana_Gold", "#CFA042", roughness=0.32, metallic=0.72),
        "BladeSteel": make_flat_material("Mat_Katana_BladeSteel", "#76818F", roughness=0.34, metallic=0.80),
        "BladeEdge": make_flat_material("Mat_Katana_BladeEdge", "#DCE3EC", roughness=0.20, metallic=0.88),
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
            try:
                f = bm.faces.new((r0[s], r0[s_next], r1[s_next], r1[s]))
                f.material_index = m_i
                f.smooth = smooth
            except ValueError:
                pass

    if cap_start:
        try:
            f = bm.faces.new(list(reversed(v_rings[0])))
            f.material_index = ring_mats[0] if ring_mats is not None else mat_idx
            f.smooth = smooth
        except ValueError:
            pass

    if cap_end:
        try:
            f = bm.faces.new(v_rings[-1])
            f.material_index = ring_mats[-1] if ring_mats is not None else mat_idx
            f.smooth = smooth
        except ValueError:
            pass


def oval_ring_z(z, y_off, rx, ry, n_seg=8, angle_offset=0.0):
    pts = []
    for i in range(n_seg):
        a = angle_offset + 2.0 * math.pi * i / n_seg
        pts.append(Vector((rx * math.cos(a), y_off + ry * math.sin(a), z)))
    return pts


def octagon_prism(bm, z0, z1, rx, ry, mat_side, mat_cap, y_off=0.0):
    ang_off = math.pi / 8.0  # caras planas alineadas con X e Y
    r0 = oval_ring_z(z0, y_off, rx, ry, n_seg=8, angle_offset=ang_off)
    r1 = oval_ring_z(z1, y_off, rx, ry, n_seg=8, angle_offset=ang_off)
    v0 = [bm.verts.new(p) for p in r0]
    v1 = [bm.verts.new(p) for p in r1]

    for i in range(8):
        i_next = (i + 1) % 8
        f = bm.faces.new((v0[i], v0[i_next], v1[i_next], v1[i]))
        f.material_index = mat_side
        f.smooth = False

    f_bot = bm.faces.new(list(reversed(v0)))
    f_bot.material_index = mat_cap
    f_bot.smooth = False

    f_top = bm.faces.new(v1)
    f_top.material_index = mat_cap
    f_top.smooth = False


def build_katana_mesh(mats):
    mat_names = list(mats.keys())
    M = {name: idx for idx, name in enumerate(mat_names)}

    bm = bmesh.new()

    # ==========================================================================
    # 1. EMPUÑADURA (TSUKA): Z = -0.152 .. +0.142 (origen 0,0,0 en el agarre)
    #    Encordado negro carbon con paneles laterales carmesi (estilo samegawa)
    # ==========================================================================
    # Usamos angle_offset = pi/8 para que las caras planas s=0 (+X) y s=4 (-X) miren a los costados
    handle_spec = [
        (-0.152, 0.008, 0.018, 0.025),  # 0: Kashira (pomo)
        (-0.132, 0.006, 0.020, 0.027),  # 1: Borde pomo
        (-0.122, 0.005, 0.017, 0.024),  # 2: inicio trenzado
        (-0.095, 0.004, 0.019, 0.026),  # 3: ventana roja 1
        (-0.068, 0.002, 0.017, 0.024),  # 4: nudo negro
        (-0.038, 0.001, 0.019, 0.026),  # 5: ventana roja 2
        (-0.008, 0.000, 0.017, 0.024),  # 6: nudo negro
        (0.022,  0.000, 0.019, 0.026),  # 7: ventana roja 3
        (0.052,  0.000, 0.017, 0.024),  # 8: nudo negro
        (0.082,  0.000, 0.019, 0.026),  # 9: ventana roja 4
        (0.112,  0.000, 0.017, 0.024),  # 10: inicio fuchi
        (0.134,  0.000, 0.020, 0.027),  # 11: Fuchi (collar)
        (0.142,  0.000, 0.022, 0.030),  # 12: Seppa dorada
    ]
    h_rings = [oval_ring_z(z, y_off, rx, ry, n_seg=8, angle_offset=math.pi / 8.0) for z, y_off, rx, ry in handle_spec]

    def handle_mat(r_i, s, n_seg):
        # Tira 0 = pomo negro, tira 1 = anillo rojo oscuro bajo pomo
        if r_i == 0:
            return M["Charcoal"]
        if r_i == 1:
            return M["CrimsonDark"]
        # Tira 11 = arandela seppa dorada
        if r_i == 11:
            return M["Gold"]
        # Tira 10 = fuchi negro
        if r_i == 10:
            return M["Charcoal"]
        # En las tiras impares del cuerpo (3, 5, 7, 9), las caras laterales (+X y -X -> s=7 y s=3 con offset pi/8)
        # muestran el rojo carmesi del samegawa entre el encordado negro!
        if r_i in (2, 4, 6, 8) and s in (3, 7):
            return M["Crimson"]
        return M["Charcoal"]

    add_loft(bm, h_rings, M["Charcoal"], smooth=False, cap_start=True, cap_end=True, face_mat_fn=handle_mat)

    # ==========================================================================
    # 2. TSUBA OCTOGONAL EN ROJO Y NEGRO (Z = +0.142 .. +0.160)
    #    Marco octogonal negro carbon + cuerpo central octogonal rojo carmesi
    #    + seppa dorada arriba
    # ==========================================================================
    # Marco octogonal exterior negro
    octagon_prism(bm, 0.143, 0.159, rx=0.066, ry=0.072, mat_side=M["Charcoal"], mat_cap=M["Charcoal"])
    # Placa octogonal interior roja ligeramente en relieve en ambas caras
    octagon_prism(bm, 0.141, 0.161, rx=0.051, ry=0.056, mat_side=M["CrimsonDark"], mat_cap=M["Crimson"])
    # Aro central octogonal negro rodeando el habaki para doble contraste rojo/negro
    octagon_prism(bm, 0.1395, 0.1625, rx=0.030, ry=0.035, mat_side=M["Charcoal"], mat_cap=M["Charcoal"])

    # ==========================================================================
    # 3. HABAKI (cuello metalico dorado-bronce en la base de la hoja: Z = 0.162..0.205)
    # ==========================================================================
    habaki_rings = [
        [
            Vector((0.0, -0.031, 0.162)),
            Vector((0.013, -0.005, 0.162)),
            Vector((0.011,  0.027, 0.162)),
            Vector((-0.011, 0.027, 0.162)),
            Vector((-0.013, -0.005, 0.162)),
        ],
        [
            Vector((0.0, -0.028, 0.205)),
            Vector((0.011, -0.004, 0.205)),
            Vector((0.009,  0.024, 0.205)),
            Vector((-0.009, 0.024, 0.205)),
            Vector((-0.011, -0.004, 0.205)),
        ],
    ]
    add_loft(bm, habaki_rings, M["Gold"], smooth=False, cap_start=True, cap_end=False)

    # ==========================================================================
    # 4. HOJA CURVA (NAGASA): Z = +0.205 .. +1.220
    #    Perfil autentico de 5 vertices (shinogi-zukuri) ligeramente estilizado
    #    para maxima legibilidad en tercera persona
    # ==========================================================================
    z_start = 0.205
    z_yokote = 1.130  # inicio del bisel de la punta (kissaki)
    z_tip = 1.220

    def blade_curve_y(t):
        return 0.056 * (t ** 2)

    blade_stations = [0.0, 0.16, 0.34, 0.54, 0.74, 0.90, 1.0]
    b_rings = []
    for t in blade_stations:
        z = z_start + (z_yokote - z_start) * t
        yc = blade_curve_y(t)
        # Hoja ligeramente mas ancha (+20%) para lectura nitida en combate hack & slash
        edge_y = yc - (0.027 - 0.0065 * t)
        ridge_y = yc + (0.003 - 0.0010 * t)
        spine_y = yc + (0.022 - 0.0055 * t)
        half_w = 0.0100 - 0.0030 * t
        spine_w = 0.0070 - 0.0022 * t
        b_rings.append([
            Vector((0.0, edge_y, z)),          # 0: filo (-Y)
            Vector((half_w, ridge_y, z)),      # 1: shinogi derecho
            Vector((spine_w, spine_y, z)),     # 2: lomo derecho
            Vector((-spine_w, spine_y, z)),    # 3: lomo izquierdo
            Vector((-half_w, ridge_y, z)),     # 4: shinogi izquierdo
        ])

    v_br = [[bm.verts.new(p) for p in r] for r in b_rings]
    # Caras: s=0 (0->1 filo der), s=1 (1->2 lado der), s=2 (2->3 lomo), s=3 (3->4 lado izq), s=4 (4->0 filo izq)
    face_mats = [M["BladeEdge"], M["BladeSteel"], M["BladeSteel"], M["BladeSteel"], M["BladeEdge"]]

    for r_i in range(len(v_br) - 1):
        r0 = v_br[r_i]
        r1 = v_br[r_i + 1]
        for s in range(5):
            s_next = (s + 1) % 5
            f = bm.faces.new((r0[s], r0[s_next], r1[s_next], r1[s]))
            f.material_index = face_mats[s]
            f.smooth = False

    # Punta biselada (Kissaki) convergiendo al vertice superior sobre la linea del lomo
    t_tip = 1.09
    tip_v = bm.verts.new(Vector((0.0, blade_curve_y(t_tip) + 0.011, z_tip)))
    last_r = v_br[-1]
    for s in range(5):
        s_next = (s + 1) % 5
        f = bm.faces.new((last_r[s], last_r[s_next], tip_v))
        f.material_index = face_mats[s]
        f.smooth = False

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)

    mesh = bpy.data.meshes.new("Katana_Hero_Mesh")
    bm.to_mesh(mesh)
    bm.free()

    obj = bpy.data.objects.new("Katana_Hero", mesh)
    bpy.context.collection.objects.link(obj)
    for mat in mats.values():
        obj.data.materials.append(mat)

    mesh.calc_loop_triangles()
    tri_count = len(mesh.loop_triangles)
    xs = [v.co.x for v in mesh.vertices]
    ys = [v.co.y for v in mesh.vertices]
    zs = [v.co.z for v in mesh.vertices]
    print("=== KATANA_HERO STATS ===")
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

    add_light("_KeyLight", 'AREA', (-1.8, -2.0, 2.2), (55, 0, -40), 160.0, (1.0, 0.97, 0.93), 2.0)
    add_light("_FillLight", 'AREA', (2.0, -1.2, 1.4), (65, 0, 52), 85.0, (0.85, 0.92, 1.0), 2.5)
    add_light("_RimLight", 'AREA', (0.3, 2.0, 1.8), (60, 0, 170), 130.0, (1.0, 0.96, 0.92), 2.0)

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
    center = (0.0, 0.02, 0.53)
    views = [
        # Frente (viendo el filo -Y)
        ("katana_front.png", (0.0, -2.25, 0.53), center),
        # Perfil lateral (muestra claramente la curvatura y el largo)
        ("katana_side.png", (-2.25, 0.02, 0.53), center),
        # 3/4 cuerpo completo
        ("katana_34.png", (-1.55, -1.65, 0.72), center),
        # Primer plano de la empuñadura y la tsuba octogonal roja/negra
        ("katana_closeup.png", (-0.32, -0.34, 0.34), (0.0, 0.0, 0.08)),
    ]
    for filename, pos, tgt in views:
        aim_camera(cam_obj, pos, tgt)
        scene.render.filepath = os.path.join(PREVIEW_DIR, filename)
        bpy.ops.render.render(write_still=True)


def main():
    clear_scene()
    mats = create_materials()
    katana_obj, tri_count = build_katana_mesh(mats)

    if tri_count > 500:
        print(f"WARNING: Triangle count ({tri_count}) exceeds 500 budget!")

    bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)
    print(f"Saved blend: {BLEND_OUT}")

    export_fbx_unity(katana_obj, FBX_OUT)

    cam_obj = setup_render_studio()
    render_previews(cam_obj)


if __name__ == "__main__":
    main()
