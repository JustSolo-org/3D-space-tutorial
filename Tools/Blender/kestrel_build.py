"""Kestrel Fighter - procedurally authored light interceptor for the 3D space shooter.

Run inside Blender (5.x) with:  exec(open(r"<path>/kestrel_build.py").read())

Conventions
-----------
Blender space: X = right, Y = aft (nose points to -Y), Z = up.
FBX export uses -Z forward / Y up, which lands the nose on Unity's +Z.
All dimensions are metres, so the ship imports 1:1 into Unity.
"""

import bpy
import bmesh
import math
import os
from mathutils import Vector, Matrix

PROJ = r"C:\Users\KRRISH\Documents\3d space shooter\3D space tutorial"
OUT_DIR = os.path.join(PROJ, "Assets", "_project", "Models", "Kestrel")
BLEND_PATH = os.path.join(PROJ, "Tools", "Blender", "Kestrel.blend")
FBX_PATH = os.path.join(OUT_DIR, "Kestrel.fbx")
PREVIEW_DIR = os.path.join(PROJ, "Tools", "Blender", "preview")

os.makedirs(OUT_DIR, exist_ok=True)
os.makedirs(PREVIEW_DIR, exist_ok=True)

TAU = math.pi * 2.0
SEG = 16
ANGLES = [TAU * i / SEG for i in range(SEG)]


# --------------------------------------------------------------------------
# scene helpers
# --------------------------------------------------------------------------
def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scn = bpy.context.scene
    scn.unit_settings.system = 'METRIC'
    scn.unit_settings.scale_length = 1.0


def make_material(name, color, metallic=0.0, rough=0.5, emission=None,
                  emission_strength=1.0, alpha=1.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (color[0], color[1], color[2], 1.0)
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = rough
    if "Alpha" in bsdf.inputs:
        bsdf.inputs["Alpha"].default_value = alpha
    if emission is not None:
        if "Emission Color" in bsdf.inputs:
            bsdf.inputs["Emission Color"].default_value = (emission[0], emission[1], emission[2], 1.0)
            bsdf.inputs["Emission Strength"].default_value = emission_strength
    if alpha < 1.0:
        try:
            m.surface_render_method = 'BLENDED'
        except Exception:
            pass
        try:
            m.blend_method = 'BLEND'
        except Exception:
            pass
    return m


# --------------------------------------------------------------------------
# mesh helpers
# --------------------------------------------------------------------------
def obj_from(name, verts, faces, material):
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(v) for v in verts], [], faces)
    me.validate(verbose=False)
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    me.materials.append(material)
    return ob


def loft(name, rings, material, cap=True, smooth=False):
    n = len(rings[0])
    verts = []
    for r in rings:
        verts.extend(r)
    faces = []
    for i in range(len(rings) - 1):
        a = i * n
        b = (i + 1) * n
        for j in range(n):
            k = (j + 1) % n
            faces.append((a + j, a + k, b + k, b + j))
    if cap:
        faces.append(tuple(range(n - 1, -1, -1)))
        o = (len(rings) - 1) * n
        faces.append(tuple(o + j for j in range(n)))
    ob = obj_from(name, verts, faces, material)
    if smooth:
        for p in ob.data.polygons:
            p.use_smooth = True
    return ob


def prism(name, pts, thickness, material, axis=(0.0, 0.0, 1.0)):
    ax = Vector(axis).normalized() * thickness
    n = len(pts)
    verts = [tuple(Vector(p)) for p in pts]
    verts += [tuple(Vector(p) + ax) for p in pts]
    faces = [tuple(range(n - 1, -1, -1)), tuple(n + i for i in range(n))]
    for i in range(n):
        j = (i + 1) % n
        faces.append((i, j, n + j, n + i))
    return obj_from(name, verts, faces, material)


def box(name, center, size, material):
    cx, cy, cz = center
    sx, sy, sz = (s * 0.5 for s in size)
    verts = [
        (cx - sx, cy - sy, cz - sz), (cx + sx, cy - sy, cz - sz),
        (cx + sx, cy + sy, cz - sz), (cx - sx, cy + sy, cz - sz),
        (cx - sx, cy - sy, cz + sz), (cx + sx, cy - sy, cz + sz),
        (cx + sx, cy + sy, cz + sz), (cx - sx, cy + sy, cz + sz),
    ]
    faces = [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4),
             (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]
    return obj_from(name, verts, faces, material)


def tube_y(name, x, z, y0, y1, r0, r1, material, seg=SEG, cap=True, smooth=True, scale_z=1.0):
    angles = [TAU * i / seg for i in range(seg)]
    rings = []
    for (y, r) in ((y0, r0), (y1, r1)):
        rings.append([(x + math.cos(a) * r, y, z + math.sin(a) * r * scale_z) for a in angles])
    return loft(name, rings, material, cap=cap, smooth=smooth)


def ring_band(name, x, z, y0, y1, r, t, material, seg=SEG):
    """Closed rectangular-section ring (a glowing collar) around a nacelle."""
    angles = [TAU * i / seg for i in range(seg)]
    rings = []
    for (y, rr) in ((y0, r), (y0, r + t), (y1, r + t), (y1, r)):
        rings.append([(x + math.cos(a) * rr, y, z + math.sin(a) * rr) for a in angles])
    return loft(name, rings, material, cap=False, smooth=True)


def join(objs, name):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active
    ob.name = name
    ob.data.name = name
    return ob


def set_origin(ob, p):
    p = Vector(p)
    for v in ob.data.vertices:
        v.co -= p
    ob.location = p


def cant(ob, pivot, deg):
    pivot = Vector(pivot)
    rot = Matrix.Rotation(math.radians(deg), 3, 'Y')
    for v in ob.data.vertices:
        v.co = pivot + rot @ (v.co - pivot)


def add_empty(name, loc):
    e = bpy.data.objects.new(name, None)
    e.empty_display_type = 'PLAIN_AXES'
    e.empty_display_size = 0.25
    e.location = loc
    bpy.context.scene.collection.objects.link(e)
    return e


# --------------------------------------------------------------------------
# build
# --------------------------------------------------------------------------
reset_scene()

M_HULL = make_material("M_Kestrel_Hull", (0.74, 0.76, 0.80), metallic=0.55, rough=0.40)
M_TRIM = make_material("M_Kestrel_Trim", (0.13, 0.14, 0.16), metallic=0.70, rough=0.32)
M_ACCENT = make_material("M_Kestrel_Accent", (0.04, 0.40, 1.00), metallic=0.15, rough=0.25,
                         emission=(0.04, 0.42, 1.0), emission_strength=3.0)
M_GLASS = make_material("M_Kestrel_Glass", (0.09, 0.15, 0.22), metallic=0.25, rough=0.05,
                        alpha=0.55)
M_GLOW = make_material("M_Kestrel_Glow", (1.0, 0.55, 0.18), metallic=0.0, rough=0.30,
                       emission=(1.0, 0.52, 0.16), emission_strength=9.0)

parts = []

# ---- fuselage -------------------------------------------------------------
HULL_PROFILE = [
    (0.00, 1.00), (0.55, 0.88), (0.95, 0.38), (1.00, -0.30), (0.62, -0.86),
    (0.00, -1.00), (-0.62, -0.86), (-1.00, -0.30), (-0.95, 0.38), (-0.55, 0.88),
]
HULL_STATIONS = [
    (4.90, 0.40, 0.32, 0.02),
    (4.20, 0.60, 0.44, 0.03),
    (2.80, 0.78, 0.54, 0.05),
    (1.40, 0.86, 0.60, 0.06),
    (0.00, 0.88, 0.62, 0.06),
    (-1.40, 0.82, 0.58, 0.05),
    (-2.40, 0.62, 0.48, 0.01),
    (-3.30, 0.38, 0.34, -0.05),
    (-4.30, 0.09, 0.10, -0.12),
]
rings = []
for (y, w, h, cz) in HULL_STATIONS:
    rings.append([(px * w, y, cz + pz * h) for (px, pz) in HULL_PROFILE])
hull = loft("hull", rings, M_HULL)
parts.append(hull)

# dorsal spine plate
parts.append(box("spine", (0.0, 2.35, 0.58), (0.30, 2.10, 0.10), M_TRIM))

# ---- canopy ---------------------------------------------------------------
CANOPY_PROFILE = [
    (-1.00, 0.00), (-0.72, 0.62), (0.00, 1.00), (0.72, 0.62),
    (1.00, 0.00), (0.60, -0.35), (0.00, -0.50), (-0.60, -0.35),
]
CANOPY_STATIONS = [
    (1.50, 0.28, 0.10, 0.62),
    (0.85, 0.50, 0.28, 0.63),
    (0.15, 0.54, 0.32, 0.63),
    (-0.60, 0.46, 0.25, 0.61),
    (-1.35, 0.26, 0.09, 0.58),
]
rings = []
for (y, w, h, base) in CANOPY_STATIONS:
    rings.append([(px * w, y, base + pz * h) for (px, pz) in CANOPY_PROFILE])
canopy = loft("canopy", rings, M_GLASS)
for p in canopy.data.polygons:
    p.use_smooth = True
parts.append(canopy)

# ---- cockpit interior -----------------------------------------------------
cockpit_parts = []
cockpit_parts.append(box("cockpit_floor", (0.0, 0.15, 0.05), (0.92, 1.60, 0.06), M_TRIM))
cockpit_parts.append(box("cockpit_seat", (0.0, 0.52, 0.22), (0.46, 0.48, 0.12), M_TRIM))
seat_back = box("cockpit_seatback", (0.0, 0.76, 0.44), (0.46, 0.10, 0.40), M_TRIM)
cockpit_parts.append(seat_back)
cockpit_parts.append(box("cockpit_console", (0.0, -0.42, 0.31), (0.70, 0.30, 0.16), M_TRIM))
cockpit_parts.append(box("cockpit_screen", (0.0, -0.55, 0.42), (0.52, 0.05, 0.15), M_ACCENT))
cockpit_parts.append(tube_y("cockpit_stick", 0.20, 0.40, -0.22, 0.02, 0.030, 0.045, M_TRIM, seg=8))
cockpit_parts.append(tube_y("cockpit_throttle", -0.28, 0.40, -0.10, 0.10, 0.028, 0.050, M_TRIM, seg=8))
cockpit = join(cockpit_parts, "cockpit")
parts.append(cockpit)

# ---- wings + tip fins -----------------------------------------------------
for s in (1, -1):
    side = "R" if s > 0 else "L"
    # low-mounted swept wing with a real chord and a bit of dihedral
    wing_pts = [
        (s * 0.60, 1.55, -0.44),
        (s * 0.60, -1.70, -0.48),
        (s * 3.58, -2.48, -0.36),
        (s * 3.58, -1.52, -0.34),
    ]
    wing = prism("wing", wing_pts, 0.26, M_HULL)
    # dihedral: lift the outer panel
    for v in wing.data.vertices:
        t = max(0.0, (abs(v.co.x) - 1.10) / 2.48)
        v.co.z += 0.16 * t
    # dark leading-edge strip sitting on the upper surface
    lead_pts = [
        (s * 0.60, 1.55, -0.17),
        (s * 0.60, 1.15, -0.17),
        (s * 3.58, -1.92, 0.09),
        (s * 3.58, -1.52, 0.09),
    ]
    lead = prism("wing_lead", lead_pts, 0.05, M_TRIM)
    fin_pts = [
        (s * 3.54, -2.44, -0.34),
        (s * 3.54, -1.54, -0.32),
        (s * 3.54, -1.68, 0.14),
        (s * 3.54, -2.36, 0.06),
    ]
    fin = prism("tipfin", fin_pts, 0.08, M_TRIM, axis=(1.0, 0.0, 0.0))
    if s < 0:
        for v in fin.data.vertices:
            v.co.x -= 0.08
        for v in lead.data.vertices:
            v.co.x -= 0.06
    wing = join([wing, lead, fin], "wing_%s" % side)
    set_origin(wing, (s * 0.72, 0.10, -0.45))
    parts.append(wing)

# ---- engines --------------------------------------------------------------
for s in (1, -1):
    side = "R" if s > 0 else "L"
    ex = s * 1.95
    ez = 0.22
    eng_parts = []
    nacelle_stations = [
        (4.25, 0.235), (3.75, 0.300), (2.30, 0.375), (0.60, 0.400),
        (-0.85, 0.355), (-1.65, 0.255),
    ]
    rings = []
    for (y, r) in nacelle_stations:
        rings.append([(ex + math.cos(a) * r, y, ez + math.sin(a) * r) for a in ANGLES])
    nacelle = loft("nacelle", rings, M_HULL, cap=True, smooth=True)
    eng_parts.append(nacelle)

    # intake lip (open frustum) + recessed dark mouth
    eng_parts.append(tube_y("intake", ex, ez, -1.62, -1.95, 0.262, 0.190, M_HULL, cap=False))
    eng_parts.append(tube_y("intake_mouth", ex, ez, -1.90, -1.86, 0.186, 0.186, M_TRIM, cap=True))

    # nozzle collar
    eng_parts.append(tube_y("nozzle", ex, ez, 4.15, 4.55, 0.300, 0.330, M_TRIM, cap=True))

    # glowing accent collar
    eng_parts.append(ring_band("engine_band", ex, ez, 0.92, 1.08, 0.404, 0.030, M_ACCENT))

    # pylons to the hull
    for yc in (1.55, -0.55):
        pylon_pts = [
            (s * 0.62, yc - 0.38, ez - 0.02),
            (s * 1.78, yc - 0.26, ez + 0.02),
            (s * 1.78, yc + 0.26, ez + 0.02),
            (s * 0.62, yc + 0.38, ez - 0.02),
        ]
        eng_parts.append(prism("pylon", pylon_pts, 0.11, M_TRIM))

    engine = join(eng_parts, "engine_%s" % side)
    set_origin(engine, (ex, 1.20, ez))
    parts.append(engine)

    # nozzle glow disc (static)
    glow_disc = tube_y("nozzle_glow_%s" % side, ex, ez, 4.56, 4.60, 0.255, 0.255, M_GLOW, cap=True)
    glow_disc.name = "nozzle_glow_%s" % side
    set_origin(glow_disc, (ex, 4.57, ez))
    parts.append(glow_disc)

    # thruster flame (toggled by ShipEngine)
    flame = loft("flame", [
        [(ex + math.cos(a) * 0.220, 4.60, ez + math.sin(a) * 0.220) for a in ANGLES],
        [(ex + math.cos(a) * 0.150, 5.05, ez + math.sin(a) * 0.150) for a in ANGLES],
        [(ex + math.cos(a) * 0.030, 5.35, ez + math.sin(a) * 0.030) for a in ANGLES],
    ], M_GLOW, cap=True, smooth=True)
    flame.name = "thruster_%s" % side
    set_origin(flame, (ex, 4.60, ez))
    parts.append(flame)

# ---- blasters -------------------------------------------------------------
for s in (1, -1):
    side = "R" if s > 0 else "L"
    bx = s * 1.02
    bz = -0.26
    blaster_parts = []
    rings = []
    for (y, r) in ((-2.30, 0.130), (-2.70, 0.170), (-3.45, 0.160), (-3.80, 0.125)):
        rings.append([(bx + math.cos(a) * r, y, bz + math.sin(a) * r * 0.85) for a in ANGLES])
    blaster_parts.append(loft("gun_body", rings, M_TRIM, cap=True, smooth=True))
    blaster_parts.append(tube_y("gun_barrel", bx, bz - 0.03, -3.78, -4.45, 0.055, 0.045, M_HULL, seg=10))
    blaster_parts.append(tube_y("gun_tip", bx, bz - 0.03, -4.44, -4.50, 0.052, 0.070, M_TRIM, seg=10))
    # strut to hull
    blaster_parts.append(prism("gun_strut", [
        (s * 0.55, -2.15, bz + 0.02),
        (s * 0.98, -2.35, bz + 0.05),
        (s * 0.98, -2.85, bz + 0.05),
        (s * 0.55, -2.75, bz + 0.02),
    ], 0.09, M_TRIM))
    blaster = join(blaster_parts, "blaster_%s" % side)
    set_origin(blaster, (bx, -3.00, bz))
    parts.append(blaster)

# ---- missile launchers ----------------------------------------------------
for s in (1, -1):
    side = "R" if s > 0 else "L"
    lx = s * 1.42
    lz = -0.18
    rings = []
    for (y, r) in ((2.80, 0.11), (2.55, 0.165), (1.72, 0.165), (1.44, 0.125)):
        rings.append([(lx + math.cos(a) * r, y, lz + math.sin(a) * r * 1.15) for a in ANGLES])
    launcher_parts = [loft("launcher_body", rings, M_HULL, cap=True, smooth=True)]
    launcher_parts.append(box("launcher_rail", (lx, 2.15, lz + 0.15), (0.18, 1.05, 0.04), M_TRIM))
    for dz in (0.070, -0.070):
        launcher_parts.append(tube_y("launcher_tube", lx, lz + dz, 1.58, 1.36, 0.072, 0.072,
                                     M_TRIM, seg=10, cap=True))
    launcher_parts.append(box("launcher_shoe", (lx, 2.15, lz - 0.16), (0.24, 1.0, 0.05), M_TRIM))
    launcher = join(launcher_parts, "launcher_%s" % side)
    set_origin(launcher, (lx, 1.36, lz))
    parts.append(launcher)

# ---- tail fins ------------------------------------------------------------
for s in (1, -1):
    side = "R" if s > 0 else "L"
    fx = s * 1.95
    fin_pts = [
        (fx, 2.55, 0.56),
        (fx, 4.30, 0.60),
        (fx, 4.58, 1.12),
        (fx, 3.90, 1.20),
    ]
    fin = prism("tailfin_%s" % side, fin_pts, 0.10, M_HULL, axis=(1.0, 0.0, 0.0))
    fin.name = "tailfin_%s" % side
    cant(fin, (fx, 3.6, 0.3), 8.0 * s)
    set_origin(fin, (fx, 3.60, 0.60))
    parts.append(fin)

# ---- nose accent stripes --------------------------------------------------
for s in (1, -1):
    stripe_pts = [
        (s * 0.10, 0.35, 0.665),
        (s * 0.30, 0.35, 0.630),
        (s * 0.13, -2.55, 0.330),
        (s * 0.02, -2.55, 0.340),
    ]
    stripe = prism("nose_stripe_%s" % ("R" if s > 0 else "L"), stripe_pts, 0.012, M_ACCENT)
    parts.append(stripe)

# ---- mount points ---------------------------------------------------------
add_empty("Muzzle_R", (1.02, -4.50, -0.26))
add_empty("Muzzle_L", (-1.02, -4.50, -0.26))
add_empty("ThrusterSocket_R", (1.95, 4.58, 0.22))
add_empty("ThrusterSocket_L", (-1.95, 4.58, 0.22))
add_empty("SeatCam", (0.0, 0.92, 0.88))

# --------------------------------------------------------------------------
# shading: smooth surfaces, keep hard creases
# --------------------------------------------------------------------------
bpy.ops.object.select_all(action='DESELECT')
for ob in bpy.data.objects:
    if ob.type != 'MESH':
        continue
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    try:
        bpy.ops.object.shade_smooth_by_angle(angle=math.radians(32.0))
    except Exception:
        for p in ob.data.polygons:
            p.use_smooth = True
    ob.select_set(False)
bpy.context.view_layer.objects.active = None

# --------------------------------------------------------------------------
# tidy + report
# --------------------------------------------------------------------------
bpy.ops.object.select_all(action='DESELECT')

total_v = 0
total_f = 0
for ob in bpy.data.objects:
    if ob.type == 'MESH':
        total_v += len(ob.data.vertices)
        total_f += len(ob.data.polygons)

report = {
    "objects": [o.name for o in bpy.data.objects],
    "verts": total_v,
    "faces": total_f,
}

# bounds in blender space
xs, ys, zs = [], [], []
for ob in bpy.data.objects:
    if ob.type == 'MESH':
        for v in ob.data.vertices:
            w = ob.location + v.co
            xs.append(w.x); ys.append(w.y); zs.append(w.z)
report["bounds_blender"] = {
    "x": [round(min(xs), 3), round(max(xs), 3)],
    "y": [round(min(ys), 3), round(max(ys), 3)],
    "z": [round(min(zs), 3), round(max(zs), 3)],
}

bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH)
bpy.ops.export_scene.fbx(
    filepath=FBX_PATH,
    use_selection=False,
    object_types={'MESH', 'EMPTY'},
    apply_scale_options='FBX_SCALE_ALL',
    apply_unit_scale=True,
    global_scale=1.0,
    bake_space_transform=False,
    axis_forward='-Z',
    axis_up='Y',
    use_mesh_modifiers=True,
    mesh_smooth_type='OFF',
    add_leaf_bones=False,
    bake_anim=False,
    path_mode='AUTO',
    embed_textures=False,
    use_custom_props=False,
)

report["blend"] = BLEND_PATH
report["fbx"] = FBX_PATH
report["fbx_size"] = os.path.getsize(FBX_PATH)

# --------------------------------------------------------------------------
# preview render (not saved into the blend / fbx)
# --------------------------------------------------------------------------
cam_data = bpy.data.cameras.new("PreviewCam")
cam = bpy.data.objects.new("PreviewCam", cam_data)
bpy.context.scene.collection.objects.link(cam)
cam_data.lens = 55.0
target = bpy.data.objects.new("PreviewTarget", None)
target.location = (0.0, 0.2, 0.0)
bpy.context.scene.collection.objects.link(target)
tc = cam.constraints.new('TRACK_TO')
tc.target = target
tc.track_axis = 'TRACK_NEGATIVE_Z'
tc.up_axis = 'UP_Y'
bpy.context.scene.camera = cam

key = bpy.data.lights.new("Key", 'AREA')
key.energy = 2400.0
key.size = 9.0
key_ob = bpy.data.objects.new("Key", key)
key_ob.location = (7.0, -8.0, 9.0)
bpy.context.scene.collection.objects.link(key_ob)
kt = key_ob.constraints.new('TRACK_TO')
kt.target = target
kt.track_axis = 'TRACK_NEGATIVE_Z'
kt.up_axis = 'UP_Y'

rim = bpy.data.lights.new("Rim", 'AREA')
rim.energy = 1800.0
rim.size = 7.0
rim.color = (0.55, 0.72, 1.0)
rim_ob = bpy.data.objects.new("Rim", rim)
rim_ob.location = (-8.0, 6.0, 3.0)
bpy.context.scene.collection.objects.link(rim_ob)
rt = rim_ob.constraints.new('TRACK_TO')
rt.target = target
rt.track_axis = 'TRACK_NEGATIVE_Z'
rt.up_axis = 'UP_Y'

world = bpy.data.worlds.new("PreviewWorld")
world.use_nodes = True
world.node_tree.nodes["Background"].inputs[0].default_value = (0.015, 0.02, 0.035, 1.0)
world.node_tree.nodes["Background"].inputs[1].default_value = 1.0
bpy.context.scene.world = world

scn = bpy.context.scene
scn.render.resolution_x = 1280
scn.render.resolution_y = 800
scn.render.film_transparent = False
engine_ids = [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties['engine'].enum_items]
for cand in ('BLENDER_EEVEE_NEXT', 'BLENDER_EEVEE', 'BLENDER_WORKBENCH'):
    if cand in engine_ids:
        scn.render.engine = cand
        break

preview_path = os.path.join(PREVIEW_DIR, "kestrel_preview.png")
views = [
    ("three_quarter", (12.5, -15.0, 6.5)),
    ("side", (-16.5, -1.0, 2.5)),
    ("top", (0.0, -1.0, 15.0)),
]
rendered = []
for name, loc in views:
    cam.location = loc
    scn.render.filepath = os.path.join(PREVIEW_DIR, "kestrel_%s.png" % name)
    bpy.ops.render.render(write_still=True)
    rendered.append(scn.render.filepath)

report["previews"] = rendered
report["engine"] = scn.render.engine

print("KESTREL_REPORT " + repr(report))
