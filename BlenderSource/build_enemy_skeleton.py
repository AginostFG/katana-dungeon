import math
import os
import bpy
import bmesh
from mathutils import Matrix, Vector, Euler

# ==============================================================================
# KatanaDungeon - Modelo 3: Enemigo Esqueleto Guerrero de Mazmorra
# - Estilo capsula low-poly inspirado en TABS, coherente con Player_Hero
# - Paleta de alto contraste: blanco hueso + cuero cafe clasico + hierro gris
# - Misma altura (~1.80 m) y pose T limpia (origen 0,0,0 entre pies, sin arma)
# - ~4500 triangulos para igualar la suavidad de Player_Hero
# ==============================================================================

PROJECT_ROOT = r"C:\ProyectosUnity\KatanaDungeon"
BLEND_OUT = os.path.join(PROJECT_ROOT, "BlenderSource", "Enemy_SkeletonWarrior.blend")
FBX_OUT = os.path.join(PROJECT_ROOT, "Assets", "_Project", "Models", "Enemy_SkeletonWarrior.fbx")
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
            bsdf.inputs["Specular IOR Level"].default_value = 0.25 if metallic == 0.0 else 0.58
    return mat


def create_materials():
    return {
        "Bone": make_flat_material("Mat_Skel_Bone", "#E6DEC8", roughness=0.80),
        "BoneShade": make_flat_material("Mat_Skel_BoneShade", "#BEB49A", roughness=0.84),
        "SocketDark": make_flat_material("Mat_Skel_Socket", "#16171C", roughness=0.38),
        "EyeWhite": make_flat_material("Mat_Skel_EyeWhite", "#F4F6F8", roughness=0.22),
        "EyePupil": make_flat_material("Mat_Skel_EyePupil", "#14151A", roughness=0.20),
        "LeatherDark": make_flat_material("Mat_Skel_LeatherDark", "#492F1E", roughness=0.84),
        "LeatherMid": make_flat_material("Mat_Skel_LeatherMid", "#734B2D", roughness=0.82),
        "IronMid": make_flat_material("Mat_Skel_IronMid", "#7D8590", roughness=0.40, metallic=0.68),
        "IronDark": make_flat_material("Mat_Skel_IronDark", "#464C55", roughness=0.46, metallic=0.62),
        "Bronze": make_flat_material("Mat_Skel_Bronze", "#B08A45", roughness=0.36, metallic=0.66),
    }


def add_loft(bm, rings, mat_idx, smooth=True, cap_start=True, cap_end=True, ring_mats=None):
    n_seg = len(rings[0])
    v_rings = [[bm.verts.new(p) for p in ring] for ring in rings]

    for r_i in range(len(v_rings) - 1):
        r0 = v_rings[r_i]
        r1 = v_rings[r_i + 1]
        m_i = ring_mats[r_i] if ring_mats is not None else mat_idx
        for s in range(n_seg):
            s_next = (s + 1) % n_seg
            try:
                f = bm.faces.new((r0[s], r0[s_next], r1[s_next], r1[s]))
                f.material_index = m_i
                f.smooth = smooth
            except ValueError:
                pass

    if cap_start:
        try:
            center_pt = sum(rings[0], Vector()) / n_seg
            c_v = bm.verts.new(center_pt)
            m0 = ring_mats[0] if ring_mats is not None else mat_idx
            for s in range(n_seg):
                s_next = (s + 1) % n_seg
                f = bm.faces.new((v_rings[0][s_next], v_rings[0][s], c_v))
                f.material_index = m0
                f.smooth = smooth
        except ValueError:
            pass

    if cap_end:
        try:
            center_pt = sum(rings[-1], Vector()) / n_seg
            c_v = bm.verts.new(center_pt)
            m_last = ring_mats[-1] if ring_mats is not None else mat_idx
            for s in range(n_seg):
                s_next = (s + 1) % n_seg
                f = bm.faces.new((v_rings[-1][s], v_rings[-1][s_next], c_v))
                f.material_index = m_last
                f.smooth = smooth
        except ValueError:
            pass


def ellipse_ring_z(center, rx, ry, n_seg, angle_offset=0.0):
    pts = []
    for i in range(n_seg):
        a = angle_offset + 2.0 * math.pi * i / n_seg
        pts.append(Vector((center.x + rx * math.cos(a), center.y + ry * math.sin(a), center.z)))
    return pts


def ellipse_ring_x(center, ry, rz, n_seg, angle_offset=0.0):
    pts = []
    for i in range(n_seg):
        a = angle_offset + 2.0 * math.pi * i / n_seg
        pts.append(Vector((center.x, center.y + ry * math.cos(a), center.z + rz * math.sin(a))))
    return pts


def add_uv_sphere(bm, center, scale_xyz, u_seg, v_seg, mat_idx, smooth=True, rot_euler=(0, 0, 0)):
    rot = Euler(rot_euler, 'XYZ').to_matrix().to_4x4()
    scl = Matrix.Diagonal((scale_xyz[0], scale_xyz[1], scale_xyz[2], 1.0))
    trn = Matrix.Translation(center)
    xf = trn @ rot @ scl
    ret = bmesh.ops.create_uvsphere(bm, u_segments=u_seg, v_segments=v_seg, radius=1.0, matrix=xf)
    verts = set(ret["verts"])
    for f in bm.faces:
        if all(v in verts for v in f.verts):
            f.material_index = mat_idx
            f.smooth = smooth


def add_box(bm, center, size_xyz, mat_idx, smooth=False, rot_euler=(0, 0, 0)):
    rot = Euler(rot_euler, 'XYZ').to_matrix().to_4x4()
    scl = Matrix.Diagonal((size_xyz[0], size_xyz[1], size_xyz[2], 1.0))
    trn = Matrix.Translation(center)
    xf = trn @ rot @ scl
    ret = bmesh.ops.create_cube(bm, size=1.0, matrix=xf)
    verts = set(ret["verts"])
    for f in bm.faces:
        if all(v in verts for v in f.verts):
            f.material_index = mat_idx
            f.smooth = smooth


def add_torus(bm, center, major_r, minor_rx, minor_rz, major_seg, minor_seg, mat_idx,
              smooth=True, rot_euler=(0, 0, 0), oval_y_scale=1.0):
    rot = Euler(rot_euler, 'XYZ').to_matrix()
    rings = []
    for i in range(major_seg):
        theta = 2.0 * math.pi * i / major_seg
        cx = major_r * math.cos(theta)
        cy = major_r * math.sin(theta) * oval_y_scale
        rad = Vector((math.cos(theta), math.sin(theta), 0.0)).normalized()
        ring = []
        for j in range(minor_seg):
            phi = 2.0 * math.pi * j / minor_seg
            local_p = Vector((cx, cy, 0.0)) + rad * (minor_rx * math.cos(phi)) + Vector((0.0, 0.0, minor_rz * math.sin(phi)))
            ring.append(center + (rot @ local_p))
        rings.append(ring)

    v_rings = [[bm.verts.new(p) for p in r] for r in rings]
    for i in range(major_seg):
        i_next = (i + 1) % major_seg
        for j in range(minor_seg):
            j_next = (j + 1) % minor_seg
            try:
                f = bm.faces.new((v_rings[i][j], v_rings[i_next][j], v_rings[i_next][j_next], v_rings[i][j_next]))
                f.material_index = mat_idx
                f.smooth = smooth
            except ValueError:
                pass


def build_skeleton_mesh(mats):
    mat_names = list(mats.keys())
    M = {name: idx for idx, name in enumerate(mat_names)}

    bm = bmesh.new()

    # ==========================================================================
    # 1. TORSO ESQUELETICO ESTILO CAPSULA TABS (Pelvis + Columna + Caja Toracica)
    #    Cintura mas delgada (hueso/columna) y caja toracica con costillas marcadas
    # ==========================================================================
    torso_profile = [
        # (z, rx, ry, y_off, mat_above)
        (0.80, 0.070, 0.055, 0.000, M["BoneShade"]),  # pelvis inferior
        (0.85, 0.132, 0.092, 0.000, M["Bone"]),       # pelvis
        (0.91, 0.125, 0.088, 0.002, M["BoneShade"]),  # columna lumbar estrecha
        (0.96, 0.072, 0.064, 0.006, M["Bone"]),       # vertebra 1
        (1.00, 0.082, 0.070, 0.004, M["BoneShade"]),  # vertebra 2
        (1.04, 0.132, 0.098, 0.000, M["Bone"]),       # base caja toracica
        (1.10, 0.160, 0.114, -0.003, M["Bone"]),      # pecho
        (1.22, 0.178, 0.124, -0.005, M["Bone"]),      # pecho superior
        (1.32, 0.172, 0.116, -0.002, M["Bone"]),      # hombros
        (1.38, 0.122, 0.088, 0.002, M["BoneShade"]),  # clavicula
        (1.41, 0.054, 0.054, 0.004, M["Bone"]),       # cuello oseo delgado
        (1.47, 0.046, 0.046, 0.004, M["Bone"]),
    ]
    n_torso = 14
    torso_rings = [ellipse_ring_z(Vector((0.0, y_off, z)), rx, ry, n_torso) for z, rx, ry, y_off, _ in torso_profile]
    torso_mats = [torso_profile[i][4] for i in range(len(torso_profile) - 1)]
    add_loft(bm, torso_rings, M["Bone"], smooth=True, cap_start=True, cap_end=False, ring_mats=torso_mats)

    # Dos arcos de costillas oscuras visibles en la parte baja de la caja toracica (Z=1.05..1.10)
    add_torus(bm, Vector((0.0, -0.002, 1.060)), 0.145, 0.010, 0.009, 14, 6, M["BoneShade"], smooth=True, oval_y_scale=0.72)

    # ==========================================================================
    # 2. CORAZA CLASICA DE CUERO CAFE + PLACA DE HIERRO GRIS (Z = 1.09 .. 1.35)
    #    Deja ver la cintura/costillas de hueso blanco debajo -> lectura instantanea
    # ==========================================================================
    # Chaleco / jubon de cuero cafe rodeando el torso superior
    jerkin_profile = [
        (1.09, 0.166, 0.120, -0.003, M["LeatherDark"]),  # borde inferior cuero oscuro
        (1.12, 0.174, 0.125, -0.004, M["LeatherMid"]),   # cuerpo cuero cafe clasico
        (1.23, 0.186, 0.132, -0.005, M["LeatherMid"]),
        (1.33, 0.178, 0.122, -0.002, M["LeatherDark"]),  # cuello del jubon
        (1.37, 0.136, 0.096, 0.002, M["LeatherDark"]),
    ]
    j_rings = [ellipse_ring_z(Vector((0.0, y_off, z)), rx, ry, 14) for z, rx, ry, y_off, _ in jerkin_profile]
    j_mats = [jerkin_profile[i][4] for i in range(len(jerkin_profile) - 1)]
    add_loft(bm, j_rings, M["LeatherMid"], smooth=True, cap_start=True, cap_end=True, ring_mats=j_mats)

    # Placa frontal y dorsal CURVAS en hierro gris ceñidas al chaleco (cero esquinas flotantes)
    def add_curved_plate(angle_center, half_span, z_rows, r_extra, mat_main, mat_border):
        cols = 5
        p_rings = []
        for z, rx, ry, y_off in z_rows:
            ring = []
            for c in range(cols):
                t = c / (cols - 1)
                ang = (angle_center - half_span) + (2.0 * half_span) * t
                ring.append(Vector(((rx + r_extra) * math.cos(ang), y_off + (ry + r_extra) * math.sin(ang), z)))
            p_rings.append(ring)
        v_pr = [[bm.verts.new(p) for p in r] for r in p_rings]
        for r_i in range(len(v_pr) - 1):
            for c in range(cols - 1):
                is_edge = (r_i == 0 or r_i == len(v_pr) - 2 or c == 0 or c == cols - 2)
                m_i = mat_border if is_edge else mat_main
                f = bm.faces.new((v_pr[r_i][c], v_pr[r_i][c + 1], v_pr[r_i + 1][c + 1], v_pr[r_i + 1][c]))
                f.material_index = m_i
                f.smooth = True

    plate_z_rows = [
        (1.13, 0.175, 0.126, -0.004),
        (1.16, 0.179, 0.128, -0.004),
        (1.23, 0.186, 0.132, -0.005),
        (1.29, 0.183, 0.128, -0.004),
        (1.32, 0.178, 0.123, -0.002),
    ]
    # Peto frontal (-pi/2 = -Y) y coraza dorsal (+pi/2 = +Y)
    add_curved_plate(-math.pi / 2.0, 0.72, plate_z_rows, 0.010, M["IronMid"], M["IronDark"])
    add_curved_plate(math.pi / 2.0, 0.68, plate_z_rows, 0.010, M["IronMid"], M["IronDark"])

    # Correa diagonal de cuero oscuro ajustada al pecho/espalda + hebilla de bronce
    for r_sign, a_c, y_dir in ((1.0, -math.pi / 2.0, -1.0), (-1.0, math.pi / 2.0, 1.0)):
        strap_rings = []
        for idx_s, (z, rx, ry, y_off) in enumerate(plate_z_rows):
            u = idx_s / (len(plate_z_rows) - 1)
            ang = a_c + r_sign * (-0.52 + 1.04 * u)
            da = 0.11
            r_x = rx + 0.016
            r_y = ry + 0.016
            strap_rings.append([
                Vector((r_x * math.cos(ang - da), y_off + r_y * math.sin(ang - da), z)),
                Vector((r_x * math.cos(ang + da), y_off + r_y * math.sin(ang + da), z)),
            ])
        v_sr = [[bm.verts.new(p) for p in r] for r in strap_rings]
        for r_i in range(len(v_sr) - 1):
            f = bm.faces.new((v_sr[r_i][0], v_sr[r_i][1], v_sr[r_i + 1][1], v_sr[r_i + 1][0]))
            f.material_index = M["LeatherDark"]
            f.smooth = True

    add_box(bm, Vector((-0.050, -0.145, 1.265)), (0.036, 0.016, 0.036), M["Bronze"], smooth=False)

    # ==========================================================================
    # 3. CINTURON DE CUERO + HEBILLA BRONCE + FALDONES DE PLACAS (TASSETS)
    #    Dejan ver los muslos de hueso blanco entre las placas
    # ==========================================================================
    belt_rings = [
        ellipse_ring_z(Vector((0.0, 0.0, 0.862)), 0.148, 0.106, 14),
        ellipse_ring_z(Vector((0.0, 0.0, 0.900)), 0.154, 0.112, 14),
        ellipse_ring_z(Vector((0.0, 0.0, 0.938)), 0.146, 0.104, 14),
    ]
    add_loft(bm, belt_rings, M["LeatherDark"], smooth=True, cap_start=True, cap_end=True)

    # Hebilla grande clasica de bronce al frente (-Y)
    add_box(bm, Vector((0.0, -0.114, 0.900)), (0.068, 0.022, 0.064), M["Bronze"], smooth=False)
    add_box(bm, Vector((0.0, -0.120, 0.900)), (0.036, 0.018, 0.034), M["LeatherDark"], smooth=False)

    # 4 placas / tassets de cuero y hierro naciendo directamente debajo del cinturon (sin huecos)
    tasset_configs = [
        (Vector((0.112, -0.092, 0.785)), (0.12, -0.12, 0.42), (0.122, 0.022, 0.215)),
        (Vector((-0.112, -0.092, 0.785)), (0.12, 0.12, -0.42), (0.122, 0.022, 0.215)),
        (Vector((0.110, 0.092, 0.785)), (-0.12, -0.12, -0.42), (0.122, 0.022, 0.215)),
        (Vector((-0.110, 0.092, 0.785)), (-0.12, 0.12, 0.42), (0.122, 0.022, 0.215)),
    ]
    for pos, rot, sz in tasset_configs:
        add_box(bm, pos, sz, M["LeatherMid"], smooth=False, rot_euler=rot)
        rot_m = Euler(rot, 'XYZ').to_matrix()
        plate_pos = pos + rot_m @ Vector((0.0, 0.0, -0.068))
        add_box(bm, plate_pos, (sz[0] * 0.94, sz[1] * 1.18, 0.072), M["IronDark"], smooth=False, rot_euler=rot)

    # Taparrabo central estrecho saliendo desde el cinturon adelante y atras en cuero oscuro
    add_box(bm, Vector((0.0, -0.106, 0.775)), (0.080, 0.018, 0.225), M["LeatherDark"], smooth=False, rot_euler=(0.06, 0.0, 0.0))
    add_box(bm, Vector((0.0, 0.106, 0.775)), (0.088, 0.018, 0.225), M["LeatherDark"], smooth=False, rot_euler=(-0.06, 0.0, 0.0))

    # ==========================================================================
    # 4. HOMBRERAS ASIMETRICAS DE GUERRERO (gran silueta diferenciadora!)
    #    +X (izquierda): gran hombrera redondeada de hierro gris con remaches
    #    -X (derecha): hombrera de cuero cafe en capas mas agil
    # ==========================================================================
    # Hombrera izquierda (+X) de hierro
    add_uv_sphere(bm, Vector((0.205, 0.0, 1.335)), (0.095, 0.105, 0.075), 12, 7, M["IronMid"], smooth=True, rot_euler=(0.0, 0.30, 0.0))
    add_torus(bm, Vector((0.215, 0.0, 1.300)), 0.090, 0.012, 0.014, 12, 6, M["IronDark"], smooth=False, rot_euler=(0.0, 0.30, 0.0))
    # Remache de bronce en el centro de la hombrera
    add_uv_sphere(bm, Vector((0.258, 0.0, 1.372)), (0.016, 0.016, 0.016), 8, 5, M["Bronze"], smooth=True)

    # Hombrera derecha (-X) de cuero cafe clasico
    add_uv_sphere(bm, Vector((-0.195, 0.0, 1.330)), (0.078, 0.090, 0.062), 12, 6, M["LeatherMid"], smooth=True, rot_euler=(0.0, -0.25, 0.0))
    add_torus(bm, Vector((-0.202, 0.0, 1.302)), 0.076, 0.011, 0.012, 12, 6, M["LeatherDark"], smooth=False, rot_euler=(0.0, -0.25, 0.0))

    # ==========================================================================
    # 5. PIERNAS OSEAS DELGADAS + RODILLERAS DE HIERRO + BOTAS DE CUERO (Z=0..0.85)
    # ==========================================================================
    n_leg = 10
    for side in (-1.0, 1.0):
        lx = side * 0.118

        # Pierna esqueletica tubular con ensanchamientos sutiles en tobillo y rodilla
        leg_spec = [
            (0.08, 0.044, 0.046, M["LeatherDark"]),  # tobillo dentro de bota
            (0.14, 0.042, 0.044, M["LeatherDark"]),  # caña de bota de cuero
            (0.24, 0.046, 0.048, M["LeatherMid"]),   # vuelta de cuero de la bota
            (0.29, 0.050, 0.052, M["Bone"]),         # tibia osea blanca visible!
            (0.37, 0.038, 0.040, M["Bone"]),
            (0.45, 0.048, 0.050, M["BoneShade"]),    # articulacion de rodilla
            (0.50, 0.048, 0.050, M["Bone"]),
            (0.62, 0.042, 0.044, M["Bone"]),         # femur oseo blanco visible!
            (0.75, 0.045, 0.047, M["Bone"]),
            (0.84, 0.052, 0.054, M["BoneShade"]),    # cadera
        ]
        leg_rings = [ellipse_ring_z(Vector((lx, 0.0, z)), rx, ry, n_leg) for z, rx, ry, _ in leg_spec]
        leg_mats = [leg_spec[i][3] for i in range(len(leg_spec) - 1)]
        add_loft(bm, leg_rings, M["Bone"], smooth=True, cap_start=False, cap_end=True, ring_mats=leg_mats)

        # Bota robusta de cuero cafe oscuro con puntera de hierro (apoyada EXACTAMENTE en Z = 0.000)
        boot_rings = [
            ellipse_ring_z(Vector((lx, -0.040, 0.000)), 0.060, 0.110, 10),
            ellipse_ring_z(Vector((lx, -0.040, 0.030)), 0.064, 0.114, 10),
            ellipse_ring_z(Vector((lx, -0.030, 0.072)), 0.058, 0.098, 10),
            ellipse_ring_z(Vector((lx, -0.008, 0.100)), 0.052, 0.066, 10),
        ]
        add_loft(bm, boot_rings, M["LeatherDark"], smooth=True, cap_start=True, cap_end=True)

        # Puntera metalica limpia y solida sobre la punta de la bota (cero clipping)
        add_uv_sphere(bm, Vector((lx, -0.112, 0.032)), (0.056, 0.048, 0.032), 8, 5, M["IronDark"], smooth=True)

        # Rodillera clasica de hierro gris + correa de cuero
        add_uv_sphere(bm, Vector((lx, -0.048, 0.475)), (0.044, 0.026, 0.052), 8, 5, M["IronMid"], smooth=True)
        add_torus(bm, Vector((lx, 0.0, 0.475)), 0.049, 0.007, 0.008, 8, 4, M["LeatherDark"], smooth=False)

    # ==========================================================================
    # 6. BRAZOS OSEOS EN POSE T (Z = 1.295) + BRAZALETES CUERO/HIERRO + MANOS HUESO
    # ==========================================================================
    arm_z = 1.295
    n_arm = 10

    for side in (-1.0, 1.0):
        # Construimos desde hombro (|x|=0.155) hasta muñeca (|x|=0.688)
        arm_spec = [
            (0.155, 0.044, 0.046, M["BoneShade"]),
            (0.220, 0.036, 0.038, M["Bone"]),         # humero oseo delgado
            (0.335, 0.034, 0.036, M["Bone"]),
            (0.445, 0.042, 0.044, M["BoneShade"]),    # codo oseo
            (0.480, 0.038, 0.040, M["LeatherDark"]),  # inicio brazalete de cuero/hierro
            (0.505, 0.046, 0.048, M["LeatherMid"]),
            (0.600, 0.044, 0.046, M["IronMid"]),      # guarda metalica del antebrazo
            (0.655, 0.042, 0.044, M["LeatherDark"]),
            (0.688, 0.036, 0.037, M["Bone"]),         # muñeca osea
        ]
        rings = [ellipse_ring_x(Vector((side * x, 0.0, arm_z)), ry, rz, n_arm) for x, ry, rz, _ in arm_spec]
        mats_strip = [arm_spec[i][3] for i in range(len(arm_spec) - 1)]
        if side < 0.0:
            rings.reverse()
            mats_strip.reverse()
            add_loft(bm, rings, M["Bone"], smooth=True, cap_start=False, cap_end=True, ring_mats=mats_strip)
        else:
            add_loft(bm, rings, M["Bone"], smooth=True, cap_start=True, cap_end=False, ring_mats=mats_strip)

        # Correas finas de cuero sobre el brazalete
        add_torus(bm, Vector((side * 0.555, 0.0, arm_z)), 0.046, 0.006, 0.006, 10, 5, M["LeatherDark"], smooth=False, rot_euler=(0.0, math.pi / 2.0, 0.0))

        # Mano redondeada osea estilo TABS con pulgar hacia -Y
        add_uv_sphere(bm, Vector((side * 0.734, 0.0, arm_z)), (0.055, 0.043, 0.033), 10, 6, M["Bone"], smooth=True)
        add_uv_sphere(bm, Vector((side * 0.714, -0.033, arm_z - 0.005)), (0.023, 0.019, 0.016), 8, 5, M["Bone"], smooth=True)

    # ==========================================================================
    # 7. CRANEO CAPSULA ESTILO TABS (HUESO BLANCO) + CUENCAS + OJOS + MANDIBULA
    #    Z = 1.44 .. 1.71
    # ==========================================================================
    skull_profile = [
        (1.442, 0.068, 0.072, -0.008, M["Bone"]),       # barbilla / mandibula
        (1.472, 0.088, 0.094, -0.010, M["BoneShade"]),  # linea de dientes sutil
        (1.486, 0.084, 0.090, -0.008, M["Bone"]),       # maxilar superior
        (1.525, 0.114, 0.120, -0.004, M["Bone"]),       # pomulos
        (1.585, 0.126, 0.130, -0.002, M["Bone"]),       # frente / craneo
        (1.648, 0.118, 0.122, 0.002, M["Bone"]),
        (1.692, 0.082, 0.086, 0.004, M["Bone"]),
        (1.708, 0.036, 0.038, 0.004, M["Bone"]),
    ]
    sk_rings = [ellipse_ring_z(Vector((0.0, y_off, z)), rx, ry, 16) for z, rx, ry, y_off, _ in skull_profile]
    sk_mats = [skull_profile[i][4] for i in range(len(skull_profile) - 1)]
    add_loft(bm, sk_rings, M["Bone"], smooth=True, cap_start=True, cap_end=True, ring_mats=sk_mats)

    # Ojos grandes estilo TABS en cuencas oscuras de esqueleto (expresivos e inconfundibles!)
    for side in (-1.0, 1.0):
        ex = side * 0.048
        ez = 1.582
        # Cuenca oscura grande y redonda
        add_uv_sphere(bm, Vector((ex, -0.115, ez)), (0.037, 0.018, 0.039), 12, 7, M["SocketDark"], smooth=True)
        # Ojo grande y sencillo estilo TABS asomando dentro de la cuenca
        add_uv_sphere(bm, Vector((ex, -0.128, ez)), (0.024, 0.014, 0.025), 10, 6, M["EyeWhite"], smooth=True)
        add_uv_sphere(bm, Vector((ex * 0.96, -0.140, ez)), (0.011, 0.008, 0.012), 8, 5, M["EyePupil"], smooth=True)

    # Pequeña cavidad nasal oscura triangular/vertical tipica de calavera
    add_box(bm, Vector((0.0, -0.124, 1.538)), (0.020, 0.016, 0.026), M["SocketDark"], smooth=False, rot_euler=(0.0, 0.0, math.pi / 4.0))

    # Pequeñas marcas verticales oscuras de dientes en la mandibula (4 barritas sutiles)
    for tx in (-0.036, -0.012, 0.012, 0.036):
        add_box(bm, Vector((tx, -0.098, 1.479)), (0.006, 0.012, 0.022), M["SocketDark"], smooth=False)

    # ==========================================================================
    # 8. CASCO CLASICO DE MAZMORRA EN HIERRO GRIS + BORDE OSCURO + CRESTA
    #    Altura total ~1.80 m (igual que Player_Hero para hitboxes consistentes)
    # ==========================================================================
    helm_rings = [
        ellipse_ring_z(Vector((0.0, 0.006, 1.622)), 0.140, 0.146, 16),  # borde inferior del casco
        ellipse_ring_z(Vector((0.0, 0.006, 1.652)), 0.136, 0.142, 16),
        ellipse_ring_z(Vector((0.0, 0.006, 1.695)), 0.114, 0.120, 16),
        ellipse_ring_z(Vector((0.0, 0.006, 1.728)), 0.072, 0.078, 16),
        ellipse_ring_z(Vector((0.0, 0.006, 1.744)), 0.028, 0.032, 16),
    ]
    helm_mats = [M["IronDark"], M["IronMid"], M["IronMid"], M["IronMid"]]
    add_loft(bm, helm_rings, M["IronMid"], smooth=True, cap_start=False, cap_end=True, ring_mats=helm_mats)

    # Borde reforzado inferior del casco (hierro oscuro)
    add_torus(bm, Vector((0.0, 0.006, 1.624)), 0.139, 0.012, 0.013, 16, 6, M["IronDark"], smooth=True, oval_y_scale=1.04)

    # Protector nasal metalico corto bajando entre los ojos (silueta medieval instantanea)
    add_box(bm, Vector((0.0, -0.142, 1.598)), (0.022, 0.014, 0.072), M["IronDark"], smooth=False, rot_euler=(0.06, 0.0, 0.0))

    # Cresta medieval biselada + pequeño remate metalico en la cumbre (altura total ~1.80 m)
    crest_rings = [
        ellipse_ring_z(Vector((0.0, 0.006, 1.738)), 0.034, 0.036, 8),
        ellipse_ring_z(Vector((0.0, 0.006, 1.758)), 0.022, 0.024, 8),
        ellipse_ring_z(Vector((0.0, 0.006, 1.798)), 0.004, 0.004, 8),
    ]
    add_loft(bm, crest_rings, M["IronDark"], smooth=False, cap_start=False, cap_end=True)
    add_torus(bm, Vector((0.0, 0.006, 1.744)), 0.028, 0.007, 0.007, 8, 4, M["Bronze"], smooth=True)

    # Recalcular normales hacia afuera y apoyar EXACTAMENTE en Z = 0.000
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    min_z = min(v.co.z for v in bm.verts)
    if abs(min_z) > 1e-6:
        bmesh.ops.translate(bm, verts=bm.verts, vec=Vector((0.0, 0.0, -min_z)))

    mesh = bpy.data.meshes.new("Enemy_SkeletonWarrior_Mesh")
    bm.to_mesh(mesh)
    bm.free()

    obj = bpy.data.objects.new("Enemy_SkeletonWarrior", mesh)
    bpy.context.collection.objects.link(obj)
    for mat in mats.values():
        obj.data.materials.append(mat)

    mesh.calc_loop_triangles()
    tri_count = len(mesh.loop_triangles)
    xs = [v.co.x for v in mesh.vertices]
    ys = [v.co.y for v in mesh.vertices]
    zs = [v.co.z for v in mesh.vertices]
    print("=== ENEMY_SKELETONWARRIOR STATS ===")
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
        bg.inputs["Color"].default_value = srgb_to_linear((0.68, 0.72, 0.78))
        bg.inputs["Strength"].default_value = 0.85

    bpy.ops.mesh.primitive_cylinder_add(vertices=32, radius=1.2, depth=0.02, location=(0.0, 0.0, -0.01))
    floor = bpy.context.active_object
    floor.name = "_PreviewFloor"
    floor.data.materials.append(make_flat_material("_PreviewFloorMat", "#A6B0BD", roughness=0.9))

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

    add_light("_KeyLight", 'AREA', (-2.4, -2.8, 3.0), (55, 0, -40), 180.0, (1.0, 0.97, 0.93), 2.5)
    add_light("_FillLight", 'AREA', (2.6, -1.8, 2.0), (65, 0, 52), 75.0, (0.85, 0.92, 1.0), 3.0)
    add_light("_RimLight", 'AREA', (0.5, 2.8, 2.6), (60, 0, 170), 120.0, (1.0, 0.96, 0.92), 2.2)

    cam_data = bpy.data.cameras.new("_PreviewCam")
    cam_data.lens = 50.0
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
    target = (0.0, 0.0, 0.90)
    views = [
        ("enemy_front.png", (0.0, -3.55, 0.95)),
        ("enemy_side.png", (-3.55, 0.0, 0.95)),
        ("enemy_34.png", (-2.45, -2.65, 1.15)),
        ("enemy_back.png", (2.10, 2.85, 1.15)),
    ]
    for filename, pos in views:
        aim_camera(cam_obj, pos, target)
        scene.render.filepath = os.path.join(PREVIEW_DIR, filename)
        bpy.ops.render.render(write_still=True)


def main():
    clear_scene()
    mats = create_materials()
    enemy_obj, tri_count = build_skeleton_mesh(mats)

    bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)
    print(f"Saved blend: {BLEND_OUT}")

    export_fbx_unity(enemy_obj, FBX_OUT)

    cam_obj = setup_render_studio()
    render_previews(cam_obj)


if __name__ == "__main__":
    main()
