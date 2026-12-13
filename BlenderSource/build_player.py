import math
import os
import bpy
import bmesh
from mathutils import Matrix, Vector, Euler

# ==============================================================================
# KatanaDungeon - Modelo 1 (Version HD ~4500 tris para comparacion)
# Mismas correcciones visuales que Player_Hero, con mayor densidad de segmentos
# ==============================================================================

PROJECT_ROOT = r"C:\ProyectosUnity\KatanaDungeon"
BLEND_OUT = os.path.join(PROJECT_ROOT, "BlenderSource", "Player_Hero.blend")
FBX_OUT = os.path.join(PROJECT_ROOT, "Assets", "_Project", "Models", "Player_Hero.fbx")
PREVIEW_DIR = os.path.join(
    r"C:\Users\Santiago Pestana\.gemini\antigravity\brain\b67b0166-daa3-4f06-b541-68797d40bd10",
    "previews",
)

os.makedirs(os.path.dirname(BLEND_OUT), exist_ok=True)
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
        "Skin": make_flat_material("Mat_Skin", "#E4AF86", roughness=0.76),
        "Crimson": make_flat_material("Mat_Crimson", "#981E24", roughness=0.80),
        "CrimsonDark": make_flat_material("Mat_CrimsonDark", "#681318", roughness=0.82),
        "NavyDark": make_flat_material("Mat_NavyDark", "#28354A", roughness=0.82),
        "Charcoal": make_flat_material("Mat_Charcoal", "#1F2127", roughness=0.80),
        "MetalLight": make_flat_material("Mat_MetalLight", "#9AA3AE", roughness=0.38, metallic=0.55),
        "Bandage": make_flat_material("Mat_Bandage", "#DFD7C8", roughness=0.85),
        "Gold": make_flat_material("Mat_Gold", "#CFA042", roughness=0.35, metallic=0.65),
        "Hair": make_flat_material("Mat_Hair", "#362218", roughness=0.82),
        "EyeWhite": make_flat_material("Mat_EyeWhite", "#F7F7F4", roughness=0.25),
        "EyePupil": make_flat_material("Mat_EyePupil", "#14151A", roughness=0.20),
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


def build_hero_mesh(mats):
    mat_names = list(mats.keys())
    M = {name: idx for idx, name in enumerate(mat_names)}

    bm = bmesh.new()

    # 1. TORSO CAPSULA + CUELLO (16 segmentos)
    torso_profile = [
        (0.80, 0.072, 0.056, 0.000, M["Charcoal"]),
        (0.85, 0.138, 0.098, 0.000, M["Charcoal"]),
        (0.92, 0.144, 0.104, 0.000, M["NavyDark"]),
        (1.05, 0.158, 0.114, -0.004, M["NavyDark"]),
        (1.19, 0.174, 0.122, -0.006, M["NavyDark"]),
        (1.27, 0.172, 0.118, -0.004, M["Skin"]),
        (1.36, 0.136, 0.096, 0.000, M["Skin"]),
        (1.40, 0.064, 0.064, 0.002, M["Skin"]),
        (1.47, 0.054, 0.054, 0.004, M["Skin"]),
    ]
    n_torso = 16
    torso_rings = [ellipse_ring_z(Vector((0.0, y_off, z)), rx, ry, n_torso) for z, rx, ry, y_off, _ in torso_profile]
    torso_mats = [torso_profile[i][4] for i in range(len(torso_profile) - 1)]
    add_loft(bm, torso_rings, M["Skin"], smooth=True, cap_start=True, cap_end=False, ring_mats=torso_mats)

    # 2. TUNICA ASIMETRICA CARMESI (11 columnas)
    tunic_z_spec = [
        (0.92, 0.160, 0.120, 0.000, -2.55, 2.75),
        (1.05, 0.175, 0.130, -0.004, -2.18, 2.55),
        (1.19, 0.191, 0.140, -0.006, -1.75, 2.28),
        (1.29, 0.188, 0.134, -0.004, -1.30, 1.95),
        (1.37, 0.153, 0.113, 0.000, -0.95, 1.65),
    ]
    tunic_cols = 11
    tunic_rings = []
    for z, rx, ry, y_off, a_s, a_e in tunic_z_spec:
        ring = []
        for c in range(tunic_cols):
            t = c / (tunic_cols - 1)
            ang = a_s + (a_e - a_s) * t
            ring.append(Vector((rx * math.cos(ang), y_off + ry * math.sin(ang), z)))
        tunic_rings.append(ring)

    v_tr = [[bm.verts.new(p) for p in r] for r in tunic_rings]
    for r_i in range(len(v_tr) - 1):
        for c in range(tunic_cols - 1):
            mat_i = M["Charcoal"] if (c == 0 or c == tunic_cols - 2) else M["Crimson"]
            try:
                f = bm.faces.new((v_tr[r_i][c], v_tr[r_i][c + 1], v_tr[r_i + 1][c + 1], v_tr[r_i + 1][c]))
                f.material_index = mat_i
                f.smooth = True
            except ValueError:
                pass

    # 3. FALDON ASIMETRICO (16 segmentos)
    n_skirt = 16
    skirt_profile_t = [
        (0.00, 0.172, 0.128),
        (0.32, 0.218, 0.158),
        (0.78, 0.236, 0.176),
        (1.00, 0.244, 0.184),
    ]
    skirt_rings = []
    for t, rx, ry in skirt_profile_t:
        ring = []
        for i in range(n_skirt):
            ang = 2.0 * math.pi * i / n_skirt
            cos_a = math.cos(ang)
            sin_a = math.sin(ang)
            slit_factor = max(0.0, (-cos_a * 0.72 - sin_a * 0.69))
            slit_lift = 0.14 * (slit_factor ** 1.5)
            z_bottom = 0.56 + slit_lift
            z = 0.91 * (1.0 - t) + z_bottom * t
            ring.append(Vector((rx * cos_a, ry * sin_a, z)))
        skirt_rings.append(ring)

    skirt_mats = [M["Crimson"], M["Crimson"], M["Charcoal"]]
    add_loft(bm, skirt_rings, M["Crimson"], smooth=True, cap_start=False, cap_end=False, ring_mats=skirt_mats)

    # 4. OBI + MONEDAS + LAZO TRASERO Y CINTAS (16 segmentos)
    obi_rings = [
        ellipse_ring_z(Vector((0.0, 0.0, 0.872)), 0.176, 0.130, 16),
        ellipse_ring_z(Vector((0.0, 0.0, 0.922)), 0.178, 0.132, 16),
        ellipse_ring_z(Vector((0.0, 0.0, 0.972)), 0.164, 0.122, 16),
    ]
    add_loft(bm, obi_rings, M["CrimsonDark"], smooth=True, cap_start=True, cap_end=True)

    add_uv_sphere(bm, Vector((0.095, -0.118, 0.925)), (0.020, 0.011, 0.020), 10, 6, M["Gold"], smooth=True)
    add_uv_sphere(bm, Vector((0.126, -0.104, 0.914)), (0.016, 0.009, 0.016), 10, 6, M["Gold"], smooth=True)

    add_box(bm, Vector((0.0, 0.152, 0.922)), (0.064, 0.048, 0.064), M["CrimsonDark"], smooth=False)
    add_box(bm, Vector((-0.070, 0.162, 0.932)), (0.092, 0.032, 0.068), M["CrimsonDark"], smooth=False, rot_euler=(0.08, 0.16, -0.22))
    add_box(bm, Vector((0.070, 0.162, 0.932)), (0.092, 0.032, 0.068), M["CrimsonDark"], smooth=False, rot_euler=(0.08, -0.16, 0.22))

    for side in (-1.0, 1.0):
        rib_spec = [
            (Vector((side * 0.026, 0.168, 0.900)), 0.026, 0.007),
            (Vector((side * 0.056, 0.202, 0.740)), 0.036, 0.007),
            (Vector((side * 0.086, 0.228, 0.540)), 0.038, 0.006),
        ]
        rib_rings = []
        for pt, w, th in rib_spec:
            rib_rings.append([
                Vector((pt.x - w, pt.y - th, pt.z)),
                Vector((pt.x + w, pt.y - th, pt.z)),
                Vector((pt.x + w, pt.y + th, pt.z)),
                Vector((pt.x - w, pt.y + th, pt.z)),
            ])
        add_loft(bm, rib_rings, M["Crimson"], smooth=False, cap_start=True, cap_end=True)

    # 5. BUFANDA (16 x 8)
    add_torus(
        bm,
        center=Vector((0.0, 0.002, 1.385)),
        major_r=0.104,
        minor_rx=0.044,
        minor_rz=0.046,
        major_seg=16,
        minor_seg=8,
        mat_idx=M["NavyDark"],
        smooth=True,
        oval_y_scale=0.95,
    )
    st_spec = [
        (Vector((0.052, 0.112, 1.368)), 0.034, 0.009),
        (Vector((0.072, 0.146, 1.245)), 0.040, 0.009),
        (Vector((0.084, 0.154, 1.135)), 0.033, 0.007),
    ]
    st_rings = []
    for pt, w, th in st_spec:
        st_rings.append([
            Vector((pt.x - w, pt.y - th, pt.z)),
            Vector((pt.x + w, pt.y - th, pt.z)),
            Vector((pt.x + w, pt.y + th, pt.z)),
            Vector((pt.x - w, pt.y + th, pt.z)),
        ])
    add_loft(bm, st_rings, M["NavyDark"], smooth=False, cap_start=True, cap_end=True)

    # 6. PIERNAS + BOTAS + ESPINILLERAS (12 segmentos)
    n_leg = 12
    for side in (-1.0, 1.0):
        lx = side * 0.116
        is_right = (side < 0.0)

        if is_right:
            leg_spec = [
                (0.08, 0.050, 0.052, M["Charcoal"]),
                (0.13, 0.048, 0.050, M["NavyDark"]),
                (0.28, 0.054, 0.056, M["NavyDark"]),
                (0.45, 0.054, 0.056, M["NavyDark"]),
                (0.51, 0.056, 0.058, M["NavyDark"]),
                (0.67, 0.060, 0.062, M["Gold"]),
                (0.70, 0.061, 0.063, M["Skin"]),
                (0.79, 0.063, 0.065, M["Charcoal"]),
                (0.85, 0.060, 0.062, M["Charcoal"]),
            ]
        else:
            leg_spec = [
                (0.08, 0.050, 0.052, M["Charcoal"]),
                (0.13, 0.048, 0.050, M["NavyDark"]),
                (0.28, 0.054, 0.056, M["NavyDark"]),
                (0.44, 0.054, 0.056, M["Skin"]),
                (0.50, 0.056, 0.058, M["Skin"]),
                (0.64, 0.060, 0.062, M["Skin"]),
                (0.78, 0.063, 0.065, M["Charcoal"]),
                (0.85, 0.060, 0.062, M["Charcoal"]),
            ]

        leg_rings = [ellipse_ring_z(Vector((lx, 0.0, z)), rx, ry, n_leg) for z, rx, ry, _ in leg_spec]
        leg_mats = [leg_spec[i][3] for i in range(len(leg_spec) - 1)]
        add_loft(bm, leg_rings, M["Skin"], smooth=True, cap_start=False, cap_end=True, ring_mats=leg_mats)

        boot_rings = [
            ellipse_ring_z(Vector((lx, -0.038, 0.000)), 0.058, 0.106, 12),
            ellipse_ring_z(Vector((lx, -0.038, 0.028)), 0.062, 0.110, 12),
            ellipse_ring_z(Vector((lx, -0.028, 0.068)), 0.056, 0.094, 12),
            ellipse_ring_z(Vector((lx, -0.008, 0.095)), 0.052, 0.066, 12),
        ]
        add_loft(bm, boot_rings, M["Charcoal"], smooth=True, cap_start=True, cap_end=True)

        add_box(bm, Vector((lx, -0.054, 0.285)), (0.066, 0.020, 0.245), M["MetalLight"], smooth=False, rot_euler=(0.015, 0.0, 0.0))
        add_torus(bm, Vector((lx, 0.0, 0.20)), 0.054, 0.008, 0.008, 12, 6, M["Charcoal"], smooth=False)
        add_torus(bm, Vector((lx, 0.0, 0.36)), 0.057, 0.008, 0.008, 12, 6, M["Charcoal"], smooth=False)

    # 7. BRAZOS EN POSE T + MANOS REDONDEADAS (12 segmentos)
    arm_z = 1.295
    n_arm = 12

    left_arm_spec = [
        (0.155, 0.058, 0.060, M["Crimson"]),
        (0.220, 0.056, 0.058, M["Crimson"]),
        (0.340, 0.054, 0.056, M["Crimson"]),
        (0.450, 0.055, 0.057, M["Crimson"]),
        (0.545, 0.062, 0.064, M["Charcoal"]),
        (0.562, 0.060, 0.062, M["Bandage"]),
        (0.566, 0.041, 0.042, M["Bandage"]),
        (0.640, 0.039, 0.040, M["Bandage"]),
        (0.688, 0.038, 0.039, M["Bandage"]),
    ]
    la_rings = [ellipse_ring_x(Vector((x, 0.0, arm_z)), ry, rz, n_arm) for x, ry, rz, _ in left_arm_spec]
    la_mats = [left_arm_spec[i][3] for i in range(len(left_arm_spec) - 1)]
    add_loft(bm, la_rings, M["Crimson"], smooth=True, cap_start=True, cap_end=False, ring_mats=la_mats)

    add_uv_sphere(bm, Vector((0.732, 0.0, arm_z)), (0.056, 0.044, 0.034), 12, 7, M["Skin"], smooth=True)
    add_uv_sphere(bm, Vector((0.712, -0.034, arm_z - 0.005)), (0.024, 0.020, 0.016), 8, 5, M["Skin"], smooth=True)

    right_arm_spec = [
        (-0.155, 0.052, 0.054, M["Skin"]),
        (-0.220, 0.048, 0.050, M["Skin"]),
        (-0.340, 0.045, 0.047, M["Skin"]),
        (-0.450, 0.044, 0.046, M["Skin"]),
        (-0.475, 0.046, 0.048, M["Charcoal"]),
        (-0.495, 0.051, 0.053, M["MetalLight"]),
        (-0.585, 0.049, 0.051, M["MetalLight"]),
        (-0.655, 0.045, 0.047, M["Charcoal"]),
        (-0.688, 0.039, 0.040, M["Charcoal"]),
    ]
    ra_rings = [ellipse_ring_x(Vector((x, 0.0, arm_z)), ry, rz, n_arm) for x, ry, rz, _ in right_arm_spec]
    ra_rings.reverse()
    ra_mats = [right_arm_spec[i][3] for i in range(len(right_arm_spec) - 1)]
    ra_mats.reverse()
    add_loft(bm, ra_rings, M["Skin"], smooth=True, cap_start=False, cap_end=True, ring_mats=ra_mats)

    add_torus(bm, Vector((-0.530, 0.0, arm_z)), 0.051, 0.006, 0.006, 12, 6, M["Charcoal"], smooth=False, rot_euler=(0.0, math.pi / 2.0, 0.0))
    add_torus(bm, Vector((-0.618, 0.0, arm_z)), 0.048, 0.006, 0.006, 12, 6, M["Charcoal"], smooth=False, rot_euler=(0.0, math.pi / 2.0, 0.0))

    rhand_spec = [
        (-0.685, 0.040, 0.032, M["Charcoal"]),
        (-0.718, 0.045, 0.035, M["Charcoal"]),
        (-0.748, 0.042, 0.033, M["Skin"]),
        (-0.775, 0.032, 0.025, M["Skin"]),
        (-0.788, 0.016, 0.014, M["Skin"]),
    ]
    rh_rings = [ellipse_ring_x(Vector((x, 0.0, arm_z)), ry, rz, 12) for x, ry, rz, _ in rhand_spec]
    rh_rings.reverse()
    rh_mats = [rhand_spec[i][3] for i in range(len(rhand_spec) - 1)]
    rh_mats.reverse()
    add_loft(bm, rh_rings, M["Charcoal"], smooth=True, cap_start=True, cap_end=False, ring_mats=rh_mats)
    add_uv_sphere(bm, Vector((-0.714, -0.034, arm_z - 0.005)), (0.024, 0.020, 0.016), 8, 5, M["Charcoal"], smooth=True)

    # 8. CABEZA CAPSULA + OJOS GRANDES (16 segmentos)
    head_profile = [
        (1.440, 0.068, 0.072, 0.000),
        (1.480, 0.108, 0.112, -0.002),
        (1.535, 0.123, 0.127, -0.003),
        (1.595, 0.124, 0.128, -0.002),
        (1.652, 0.114, 0.118, 0.002),
        (1.692, 0.080, 0.084, 0.004),
        (1.706, 0.034, 0.036, 0.004),
    ]
    head_rings = [ellipse_ring_z(Vector((0.0, y_off, z)), rx, ry, 16) for z, rx, ry, y_off in head_profile]
    add_loft(bm, head_rings, M["Skin"], smooth=True, cap_start=True, cap_end=True)

    for side in (-1.0, 1.0):
        ex = side * 0.048
        ez = 1.575
        add_uv_sphere(bm, Vector((ex, -0.116, ez)), (0.031, 0.022, 0.033), 12, 8, M["EyeWhite"], smooth=True)
        add_uv_sphere(bm, Vector((ex * 0.96, -0.135, ez)), (0.014, 0.010, 0.015), 10, 6, M["EyePupil"], smooth=True)

    # 9. CABELLO CEÑIDO + MONO ALTO (16 segmentos)
    def sample_head_profile(z_val):
        if z_val <= head_profile[0][0]:
            return head_profile[0][1], head_profile[0][2], head_profile[0][3]
        for k in range(len(head_profile) - 1):
            z0, rx0, ry0, y0 = head_profile[k]
            z1, rx1, ry1, y1 = head_profile[k + 1]
            if z_val <= z1:
                u = (z_val - z0) / max(1e-6, z1 - z0)
                return rx0 + (rx1 - rx0) * u, ry0 + (ry1 - ry0) * u, y0 + (y1 - y0) * u
        return head_profile[-1][1], head_profile[-1][2], head_profile[-1][3]

    n_hair = 16
    hair_rings = []
    hair_levels = [
        (0.00, 0.014, 1.482, 1.628),
        (0.28, 0.016, 1.548, 1.648),
        (0.56, 0.017, 1.620, 1.672),
        (0.82, 0.018, 1.676, 1.696),
        (1.00, 0.016, 1.716, 1.716),
    ]

    for t_lv, r_ext, z_b, z_f in hair_levels:
        ring = []
        for i in range(n_hair):
            ang = 2.0 * math.pi * i / n_hair
            cos_a = math.cos(ang)
            sin_a = math.sin(ang)
            front_w = max(0.0, -sin_a)
            bang_dip = 0.016 * (1.0 - t_lv) * front_w * (0.35 + 0.65 * abs(cos_a))
            z = z_b * (1.0 - front_w) + (z_f - bang_dip) * front_w
            hrx, hry, hy = sample_head_profile(min(z, 1.704))
            if t_lv >= 0.99:
                rx, ry = 0.052, 0.054
            else:
                rx = hrx + r_ext
                ry = hry + r_ext
            ring.append(Vector((rx * cos_a, hy + ry * sin_a, z)))
        hair_rings.append(ring)

    add_loft(bm, hair_rings, M["Hair"], smooth=True, cap_start=False, cap_end=True)

    for side in (-1.0, 1.0):
        lock_rings = [
            ellipse_ring_z(Vector((side * 0.120, -0.022, 1.622)), 0.022, 0.026, 8),
            ellipse_ring_z(Vector((side * 0.122, -0.026, 1.555)), 0.020, 0.024, 8),
            ellipse_ring_z(Vector((side * 0.114, -0.022, 1.490)), 0.011, 0.014, 8),
        ]
        add_loft(bm, lock_rings, M["Hair"], smooth=True, cap_start=True, cap_end=True)

    add_uv_sphere(bm, Vector((0.0, 0.032, 1.752)), (0.054, 0.054, 0.050), 12, 8, M["Hair"], smooth=True)
    add_torus(
        bm,
        center=Vector((0.0, 0.030, 1.724)),
        major_r=0.048,
        minor_rx=0.015,
        minor_rz=0.014,
        major_seg=12,
        minor_seg=6,
        mat_idx=M["Crimson"],
        smooth=True,
        rot_euler=(0.20, 0.0, 0.0),
    )
    add_box(bm, Vector((-0.024, 0.086, 1.700)), (0.020, 0.008, 0.056), M["Crimson"], smooth=False, rot_euler=(0.42, 0.0, -0.25))
    add_box(bm, Vector((0.024, 0.086, 1.700)), (0.020, 0.008, 0.056), M["Crimson"], smooth=False, rot_euler=(0.42, 0.0, 0.25))

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    min_z = min(v.co.z for v in bm.verts)
    if abs(min_z) > 1e-6:
        bmesh.ops.translate(bm, verts=bm.verts, vec=Vector((0.0, 0.0, -min_z)))

    mesh = bpy.data.meshes.new("Player_Hero_Mesh")
    bm.to_mesh(mesh)
    bm.free()

    obj = bpy.data.objects.new("Player_Hero", mesh)
    bpy.context.collection.objects.link(obj)
    for mat in mats.values():
        obj.data.materials.append(mat)

    mesh.calc_loop_triangles()
    tri_count = len(mesh.loop_triangles)
    xs = [v.co.x for v in mesh.vertices]
    ys = [v.co.y for v in mesh.vertices]
    zs = [v.co.z for v in mesh.vertices]
    print("=== PLAYER_HERO HD STATS ===")
    print(f"Vertices: {len(mesh.vertices)} | Polygons: {len(mesh.polygons)} | Triangles: {tri_count}")
    print(f"Bounds X: [{min(xs):.3f}, {max(xs):.3f}] (W={max(xs)-min(xs):.3f}m)")
    print(f"Bounds Y: [{min(ys):.3f}, {max(ys):.3f}] (D={max(ys)-min(ys):.3f}m)")
    print(f"Bounds Z: [{min(zs):.3f}, {max(zs):.3f}] (H={max(zs)-min(zs):.3f}m)")
    return obj, tri_count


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
        bg.inputs["Color"].default_value = srgb_to_linear((0.76, 0.80, 0.86))
        bg.inputs["Strength"].default_value = 0.85

    bpy.ops.mesh.primitive_cylinder_add(vertices=32, radius=1.2, depth=0.02, location=(0.0, 0.0, -0.01))
    floor = bpy.context.active_object
    floor.name = "_PreviewFloor"
    floor.data.materials.append(make_flat_material("_PreviewFloorMat", "#B8C0CC", roughness=0.9))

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
        ("player_hd_front.png", (0.0, -3.55, 0.95)),
        ("player_hd_side.png", (-3.55, 0.0, 0.95)),
        ("player_hd_34.png", (-2.45, -2.65, 1.15)),
        ("player_hd_back.png", (2.10, 2.85, 1.15)),
    ]
    for filename, pos in views:
        aim_camera(cam_obj, pos, target)
        scene.render.filepath = os.path.join(PREVIEW_DIR, filename)
        bpy.ops.render.render(write_still=True)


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


def main():
    clear_scene()
    mats = create_materials()
    hero_obj, tri_count = build_hero_mesh(mats)
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)
    print(f"Saved blend: {BLEND_OUT}")
    export_fbx_unity(hero_obj, FBX_OUT)
    cam_obj = setup_render_studio()
    render_previews(cam_obj)


if __name__ == "__main__":
    main()
