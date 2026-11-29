"""Build the lil guy's five-part low-poly body, export it to Unity, verify and preview.

Run headless:
  blender --background --python unity/NewArtSource/build_body.py

Blender world space, Z up, character faces -Y. Parts overlay the flat body
`Cube.002` in unity/Assets/new_content/lilguy.fbx; each origin sits on its hinge.
"""
import math
import os
import tempfile

import bmesh
import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
REFERENCE = os.path.join(HERE, "..", "Assets", "new_content", "lilguy.fbx")
OUT = os.path.join(HERE, "..", "Assets", "Placeholders", "Models", "newart_body.fbx")
PREVIEW_DIR = os.path.join(tempfile.gettempdir(), "newart-body")

SHOULDER = (2.258, 0.0, -0.327)
HIP = (1.150, 0.0, -5.269)
ARM_Z = -0.33


def rect(u0, u1, v0, v1, chamfer=0.0):
    """Corners of a rectangle in (u, v), optionally with cut corners (8 points)."""
    if not chamfer:
        return [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]
    c = chamfer
    return [(u0 + c, v0), (u1 - c, v0), (u1, v0 + c), (u1, v1 - c),
            (u1 - c, v1), (u0 + c, v1), (u0, v1 - c), (u0, v0 + c)]


def loft(rings, to_xyz):
    """Closed prism through rings [(t, [(u, v), ...]), ...]; to_xyz(t, u, v) -> world point."""
    bm = bmesh.new()
    loops = [[bm.verts.new(to_xyz(t, u, v)) for u, v in pts] for t, pts in rings]
    for a, b in zip(loops, loops[1:]):
        n = len(a)
        for i in range(n):
            bm.faces.new((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]))
    bm.faces.new(loops[0])
    bm.faces.new(loops[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    assert all(e.is_manifold for e in bm.edges), "loft is not closed"
    return bm


def make_object(name, bm, hinge):
    """Mesh object with its origin on the hinge, flat shaded, front-projected UVs."""
    uv = bm.loops.layers.uv.new("UVMap")
    for f in bm.faces:
        f.smooth = False
        for loop in f.loops:
            p = loop.vert.co
            loop[uv].uv = ((p.x + 6.5) / 13.0, (p.z + 10.0) / 22.0)
    bmesh.ops.translate(bm, verts=bm.verts, vec=-Vector(hinge))
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    obj.location = hinge
    bpy.context.scene.collection.objects.link(obj)
    return obj


def torso():
    # Octagon rings = rectangle with one-segment bevel on the vertical edges.
    rings = [(0.05, rect(-2.26, 2.26, -1.35, 1.35, 0.3)),
             (-1.2, rect(-2.26, 2.26, -1.35, 1.35, 0.3)),
             (-5.6, rect(-2.0, 2.0, -1.35, 1.35, 0.3))]
    return loft(rings, lambda t, u, v: (u, v, t))


def arm(side):
    """side = -1 left (negative X), +1 right. Upper arm, cuff step, mitten hand."""
    sq = lambda h: rect(-h, h, ARM_Z - h, ARM_Z + h)  # (u=Y, v=Z) square
    rings = [(2.0, sq(0.65)), (5.15, sq(0.65)), (5.15, sq(0.74)),
             (5.5, sq(0.74)), (5.5, sq(0.8)), (6.43, sq(0.8))]
    return loft(rings, lambda t, u, v: (side * t, u, v))


def leg(side):
    """side = -1 left, +1 right. Leg drifts outwards, boot with a forward toe."""
    cx = lambda z: 1.15 + 0.30 * (-5.0 - z) / 5.0
    leg_r = lambda z: rect(cx(z) - 0.85, cx(z) + 0.85, -0.9, 0.9)
    boot = lambda z, toe: rect(cx(z) - 0.95, cx(z) + 0.95, toe, 0.95)
    rings = [(-5.0, leg_r(-5.0)), (-9.15, leg_r(-9.15)),
             (-9.15, boot(-9.15, -1.3)), (-9.6, boot(-9.6, -1.6)), (-10.0, boot(-10.0, -1.6))]
    return loft(rings, lambda t, u, v: (side * u, v, t))


def build():
    shoulder_l = (-SHOULDER[0], SHOULDER[1], SHOULDER[2])
    hip_l = (-HIP[0], HIP[1], HIP[2])
    objs = [make_object("Torso", torso(), (0.0, 0.0, 0.0)),
            make_object("ArmLeft", arm(-1), shoulder_l),
            make_object("ArmRight", arm(1), SHOULDER),
            make_object("LegLeft", leg(-1), hip_l),
            make_object("LegRight", leg(1), HIP)]
    bpy.context.view_layer.update()  # refresh matrix_world before measuring
    return objs


def describe(objs, label):
    print(f"--- {label}")
    for o in sorted(objs, key=lambda o: o.name):
        pts = [o.matrix_world @ Vector(c) for c in o.bound_box]
        lo = [round(min(p[i] for p in pts), 3) for i in range(3)]
        hi = [round(max(p[i] for p in pts), 3) for i in range(3)]
        tris = sum(len(p.vertices) - 2 for p in o.data.polygons) if o.type == "MESH" else 0
        org = [round(v, 3) for v in o.matrix_world.translation]
        rot = [round(math.degrees(v), 2) for v in o.matrix_world.to_euler()]
        scl = [round(v, 3) for v in o.matrix_world.to_scale()]
        print(f"{o.name:9s} min {lo} max {hi} origin {org} rot {rot} scale {scl} tris {tris}")


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def import_fbx(path, bake=False):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path, bake_space_transform=bake)
    return [o for o in bpy.data.objects if o not in before]


def export(objs):
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.ops.export_scene.fbx(
        filepath=OUT, use_selection=True, object_types={"MESH"},
        apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
        axis_forward="-Z", axis_up="Y", bake_space_transform=True,
        mesh_smooth_type="FACE", use_mesh_modifiers=True,
        add_leaf_bones=False, bake_anim=False)


def check_roundtrip(built):
    want = {o.name: (o.matrix_world.translation.copy(),
                     [o.matrix_world @ Vector(c) for c in o.bound_box]) for o in built}
    reset()
    got = import_fbx(OUT)
    describe(got, "round trip (re-imported export)")
    assert sorted(o.name for o in got) == sorted(want), [o.name for o in got]
    for o in got:
        org, box = want[o.name]
        assert (o.matrix_world.translation - org).length < 0.01, o.name
        pts = [o.matrix_world @ Vector(c) for c in o.bound_box]
        for i in range(3):
            assert abs(min(p[i] for p in pts) - min(p[i] for p in box)) < 0.01, o.name
            assert abs(max(p[i] for p in pts) - max(p[i] for p in box)) < 0.01, o.name
    print("ROUND TRIP OK")
    # Default import adds a +90 X axis-correction rotation; with Apply Transform the
    # file's own transforms show (identity rotation is what Unity should receive).
    reset()
    baked = import_fbx(OUT, bake=True)
    describe(baked, "round trip with Apply Transform")
    assert all(o.matrix_world.to_euler().to_quaternion().angle < 1e-4 for o in baked)
    return baked


def render_previews(parts):
    for o in import_fbx(REFERENCE):
        if o.name.startswith("Cube.002"):
            bpy.data.objects.remove(o)  # the flat body being replaced
        else:
            o.color = (0.95, 0.55, 0.15, 1) if o.name.startswith("Circle") else (0.85, 0.75, 0.6, 1)
    for o in parts:
        o.color = (0.55, 0.55, 0.58, 1)
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.light = "STUDIO"
    scene.display.shading.color_type = "OBJECT"
    scene.display.shading.show_cavity = True
    scene.render.resolution_x = scene.render.resolution_y = 800
    sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", "SUN"))
    scene.collection.objects.link(sun)
    target = bpy.data.objects.new("Target", None)
    target.location = (0, 0, 0.9)
    scene.collection.objects.link(target)
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam"))
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = 24
    cam.constraints.new("TRACK_TO").target = target
    scene.collection.objects.link(cam)
    scene.camera = cam
    os.makedirs(PREVIEW_DIR, exist_ok=True)
    views = {"body-front": (0, -40, 0.9), "body-three-quarter": (-25, -30, 12),
             "body-side": (40, 0, 0.9)}
    for name, loc in views.items():
        cam.location = loc
        scene.render.filepath = os.path.join(PREVIEW_DIR, name + ".png")
        bpy.ops.render.render(write_still=True)
        print("PREVIEW", scene.render.filepath)


def main():
    reset()
    ref = import_fbx(REFERENCE)
    describe(ref, "reference lilguy.fbx")
    parts = build()
    describe(parts, "built")
    for o in ref:
        bpy.data.objects.remove(o)
    export(parts)
    render_previews(check_roundtrip(parts))


main()
