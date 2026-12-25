"""A1 • Blender 5.2. Generate the blank D8 and a separate local-space numeral bank.

Run in background with factory settings. See ArtSource/Art117/Dice/README.md.
"""
import argparse
from itertools import product
import json
import math
from pathlib import Path
import sys

import bpy
from mathutils import Matrix, Vector
from mathutils.geometry import delaunay_2d_cdt, interpolate_bezier

ROOT = Path(__file__).resolve().parents[2]
SRC = ROOT / "ArtSource/Art117/Dice"
REF = ROOT / "ArtSource/Art114/Dice"
CACHE = ROOT / "artifacts/cache/v117/d8"
FONT = ROOT / "DicePrototype/Assets/Game/Fonts/NotoSansSC-Bold.otf"
PAPER, RED, BLUE = "F4E8CB", "D84D48", "1686B0"  # Art114 master
RADIUS, STEPS = .09, 10
CORE = (.5 - RADIUS) * math.sqrt(3)
HEIGHT, LIP, SLOPE = .410, .008, .009
FLOOR_Z, LIP_Z = .0013, .0028
# Offsets from the center of the ink bounding box, +X right, +Y up.
OPTICAL = [(-.006, .003), (.002, .003), (-.007, .001), (-.008, .002),
           (0, .001), (.003, .005), (.002, -.010), (0, .002)]
SIGNS = [(1, 1, 1), (1, -1, 1), (-1, 1, 1), (-1, -1, 1),
         (1, 1, -1), (1, -1, -1), (-1, 1, -1), (-1, -1, -1)]
Z = Vector((0, 0, 1))


def obj(name, data=None, parent=None, collection=None):
    o = bpy.data.objects.new(name, data)
    (collection or bpy.context.scene.collection).objects.link(o)
    o.parent = parent
    if data is None:
        o.empty_display_size = .065
    return o


def linear_rgb(rgb):
    def channel(i):
        c = int(rgb[i:i+2], 16) / 255
        return c / 12.92 if c <= .04045 else ((c + .055) / 1.055) ** 2.4
    return (*map(channel, (0, 2, 4)), 1.0)


def material(name, rgb, roughness=.32):
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = linear_rgb(rgb)
    node = mat.node_tree.nodes["Principled BSDF"]
    node.inputs["Base Color"].default_value = mat.diffuse_color
    node.inputs["Roughness"].default_value = roughness
    return mat


def mesh(name, coords, triangles, normals, colors=None, corners=None):
    data = bpy.data.meshes.new(name)
    data.from_pydata(coords, [], triangles, shade_flat=False)
    if data.validate(verbose=True):
        raise ValueError(f"Invalid input mesh: {name}")
    data.update()
    if corners:
        # Don't interpolate a highlight around a sharp end of a stroke.
        split = [normals[loop.vertex_index] for loop in data.loops]
        for poly in data.polygons:
            for index in poly.loop_indices:
                if data.loops[index].vertex_index in corners:
                    v = poly.normal.xy.normalized()
                    split[index] = (.573576*v.x, .573576*v.y, .819152)
        data.normals_split_custom_set(split)
    else:
        data.normals_split_custom_set_from_vertices(normals)
    if colors:
        layer = data.color_attributes.new(name="Color", type="FLOAT_COLOR", domain="POINT")
        for entry, c in zip(layer.data, colors, strict=True):
            entry.color = (c, c, c, 1)
    return data


def ceramic_body():
    """Minkowski sum of an inner regular octahedron and a sphere.

    Six spherical caps share their boundary samples with twelve cylindrical
    strips. The eight intervening planar triangles need no subdivision.
    """
    coords, normals, triangles, lookup = [], [], [], {}

    def vertex(axis, signs):
        key = (axis, *signs)
        if key not in lookup:
            n = Vector(signs).normalized()
            v = RADIUS * n
            v[axis] += math.copysign(CORE, n[axis])
            lookup[key] = len(coords)
            coords.append(v)
            normals.append(n)
        return lookup[key]

    def triangle(a, b, c):
        cross = (coords[b] - coords[a]).cross(coords[c] - coords[a])
        triangles.append((a, b, c) if cross.dot(normals[a]) > 0 else (a, c, b))

    def quad(a, b, c, d):
        # A uniform diagonal avoids alternating normal fans at strip/cap seams.
        triangle(a, b, c)
        triangle(c, d, a)

    side = (-STEPS, STEPS)
    for signs in product(side, repeat=3):
        triangle(*(vertex(i, signs) for i in range(3)))
    samples = list(range(-STEPS, STEPS + 1, 2))
    for i in range(3):
        j = (i + 1) % 3

        def axes(x, y, z):
            return (x, y, z)[-i:] + (x, y, z)[:-i]

        for s, t in product(side, repeat=2):
            for u, v in zip(samples, samples[1:]):
                a, b = axes(s, t, u), axes(s, t, v)
                quad(vertex(i, a), vertex(i, b), vertex(j, b), vertex(j, a))
        for s in side:
            for u, v in zip(samples, samples[1:]):
                for w, x in zip(samples, samples[1:]):
                    quad(*(vertex(i, axes(s, a, b)) for a, b in ((u, w), (v, w), (v, x), (u, x))))
    return mesh("DiceBodyD8", coords, triangles, normals)


def blender(v):
    return Vector((v.x, -v.z, v.y))


def make_body():
    root = obj("DiceRoot")
    pivot = obj("RollPivot", parent=root)
    orient = obj("FaceOrientation", parent=pivot)
    body = obj("DiceBodyD8", ceramic_body(), orient)
    body.data.materials.append(material("Art114_Ceramic", PAPER))
    body["bevel_radius"] = RADIUS
    faces, markers = [], []
    for i, (x, y, z) in enumerate(SIGNS, 1):
        fid = f"E{i:02}"
        n = Vector((x, y, z)).normalized()
        up = Vector((-x, 2*y, -z)).normalized()
        marker = obj("Face_" + fid, parent=orient)
        marker["faceId"] = fid
        marker.location = .502 * blender(n)
        marker.empty_display_type = "ARROWS"
        marker.rotation_mode = "QUATERNION"
        marker.rotation_quaternion = Matrix((blender(up.cross(n)), blender(up), blender(n))).transposed().to_quaternion()
        markers.append(marker)
        faces.append(dict(faceId=fid, unityNormal=list(n), unityCenter=list(.502*n),
                          unityUp=list(up), blenderNormal=list(blender(n)), blenderUp=list(blender(up)),
                          oppositeFaceId=f"E{9-i:02}", markerObject=marker.name))
    return [body, root, pivot, orient, *markers], markers, faces


def flatten(points, tolerance):
    """Simplify a densely sampled cubic, retaining its exact endpoints."""
    a, b = points[0], points[-1]
    if len(points) > 2:
        chord = (b - a).normalized()
        error, j = max((abs(chord.cross(p - a)), j) for j, p in enumerate(points[1:-1], 1))
        if error > tolerance:
            return flatten(points[:j+1], tolerance) + flatten(points[j:], tolerance)
    return [a]


def outline(font, digit):
    # Blender's own FreeType loader preserves the CFF Beziers and counter winding.
    bpy.ops.object.text_add()
    text = bpy.context.object
    text.data.font = font
    text.data.body = str(digit)
    bpy.ops.object.convert(target="CURVE")
    outline_obj = bpy.context.object
    curves = []
    for spline in outline_obj.data.splines:
        ps = list(spline.bezier_points)
        curves.append([[p.xy for p in interpolate_bezier(a.co, a.handle_right, b.handle_left, b.co, 49)]
                       for a, b in zip(ps, ps[1:] + ps[:1])])
    bpy.data.objects.remove(outline_obj, do_unlink=True)
    cloud = [p for loop in curves for segment in loop for p in segment]
    lo, hi = [Vector([fn(p[i] for p in cloud) for i in (0, 1)]) for fn in (min, max)]
    scale = HEIGHT / (hi.y - lo.y)
    center = (lo + hi) / 2
    offset = Vector(OPTICAL[digit-1])

    def place(p):
        v = (p - center) * scale
        if digit == 1:
            v.x *= 1.07
        return v + offset

    return [[place(p) for segment in loop for p in flatten(segment, .00078 / scale)] for loop in curves]


def edges(seq):
    return zip(seq, seq[1:] + seq[:1])


def offset_loop(loop, distance):
    """Intersect parallel edge lines. Discard edges consumed by adjacent miters."""
    lines = []
    for a, b in edges(loop):
        d = (b - a).normalized()
        lines.append((a + Vector((d.y, -d.x)) * distance, d))

    def join(i):
        a, u = lines[i-1]
        b, v = lines[i]
        if abs(u.cross(v)) < 1e-5:
            return b
        return a + u * ((b - a).cross(v) / u.cross(v))

    while len(lines) > 2:
        ring = [join(i) for i in range(len(lines))]
        for i, (p, q) in enumerate(edges(ring)):
            if (q-p).dot(lines[i][1]) <= 1e-5:
                lines.pop(i)
                break
        else:
            return ring
    raise ValueError("Offset closed a counter")


def triangulate(loops):
    """Constrain all rings; odd/even fill leaves the holes of 4/6/8 empty."""
    points, segments = [], []
    for loop in loops:
        ids = list(range(len(points), len(points) + len(loop)))
        points.extend(loop)
        segments.extend(edges(ids))
    verts, _, faces, origins, _, _ = delaunay_2d_cdt(points, segments, [], 1, 1e-7)
    if len(verts) != len(points) or not all(len(ids) == 1 for ids in origins):
        raise ValueError("Crossing contours")

    # CDT mode 1 removes the exterior but keeps *all* bounded cells.
    def filled(face):
        x, y = sum((verts[i] for i in face), Vector((0, 0))) / 3
        return sum((a.y > y) != (b.y > y) and x < a.x + (y-a.y)*(b.x-a.x)/(b.y-a.y)
                   for ring in loops for a, b in edges(ring)) % 2

    return [tuple(origins[i][0] for i in face) for face in faces if filled(face)]


def enamel(name, paths, slope=SLOPE):
    coords, triangles, normals, values = [], [], [], []
    corners = set()
    lip = [offset_loop(loop, LIP) for loop in paths]
    bottom = [offset_loop(loop, -slope) for loop in paths]

    def band(top, base, color, sloping=False):
        first = len(coords)
        for loops, z in ((top, LIP_Z), (base, FLOOR_Z if color < 1 else LIP_Z)):
            for loop in loops:
                for i, p in enumerate(loop):
                    n = Z
                    if sloping:
                        # The same inward 35 degree split normals as DiceTable.Mesh114.
                        a = (p-loop[i-1]).normalized()
                        b = (loop[(i+1) % len(loop)]-p).normalized()
                        if a.dot(b) < .85:
                            corners.add(len(coords))
                        t = (a + b).normalized()
                        n = Vector((-.573576*t.y, .573576*t.x, .819152))
                    coords.append((p.x, p.y, z))
                    normals.append(n)
                    values.append(color)
        triangles.extend(tuple(first + i for i in face) for face in triangulate(top + base))

    band(lip, paths, 1.)
    band(paths, bottom, .68, True)
    band([], bottom, .68)
    return mesh(name, coords, triangles, normals, values, corners)


def export(path, selected, preset):
    bpy.ops.object.select_all(action="DESELECT")
    for o in selected:
        o.select_set(True)
    bpy.context.view_layer.objects.active = selected[0]
    bpy.context.view_layer.update()
    if 'FINISHED' not in bpy.ops.export_scene.fbx(filepath=str(path), **preset):
        raise RuntimeError(f"Could not export {path}")


def preview_ink(name, rgb):
    """Use vertex values as a two-color mask; the FBX carries no gameplay ink."""
    mat = material(name, rgb, .24)
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    attr = nodes.new("ShaderNodeVertexColor")
    attr.layer_name = "Color"
    attr.location = (-690, 180)
    ramp = nodes.new("ShaderNodeValToRGB")
    ramp.location = (-480, 180)
    ramp.color_ramp.interpolation = "CONSTANT"
    ramp.color_ramp.elements[0].color = linear_rgb(rgb)
    ramp.color_ramp.elements[1].position = .9
    ramp.color_ramp.elements[1].color = linear_rgb("F7EED9")
    links.new(attr.outputs["Color"], ramp.inputs["Fac"])
    links.new(ramp.outputs["Color"], nodes["Principled BSDF"].inputs["Base Color"])
    return mat


def d8_proof(collection, body, markers, digits, inks, top, yaw, x=0, y=0):
    rig = obj("Review_D8", parent=None, collection=collection)
    rig.location = (x, y, 0)
    rig.rotation_mode = "QUATERNION"
    rot = Matrix.Rotation(math.radians(yaw), 3, "Z").to_quaternion()
    rig.rotation_quaternion = rot @ markers[top-1].rotation_quaternion.inverted()
    obj("Review_Ceramic", body.data, rig, collection)
    for i, (marker, digit) in enumerate(zip(markers, digits), 1):
        proof = obj(f"Review_E{i:02}", digit.data, rig, collection)
        proof.matrix_basis = marker.matrix_basis
        proof.visible_shadow = False  # dynamic face layer, no raised decal shadow
        proof.material_slots[0].link = "OBJECT"
        proof.material_slots[0].material = inks[i in (1, 4, 7)]
    return rig


def d6_proof(collection, ceramic, inks):
    """Append the real 1.1.4 ceramic. Build its runtime-style pips for this proof only."""
    ref = json.loads((REF / "face_map.json").read_text(encoding="utf-8"))
    with bpy.data.libraries.load(str(REF / "dice_master.blend"), link=False) as (_, data):
        data.objects = ["DiceBody"]
    rig = obj("Review_D6", data.objects[0].data, collection=collection)
    rig.data.materials[0] = ceramic
    rig.location.x = -.815
    rig.rotation_euler.z = math.radians(-31)
    p = ref["params"]
    circle = [Vector((math.cos(t), math.sin(t))) * p["pip_radius"]
              for t in (math.tau*i/p["pip_segments"] for i in range(p["pip_segments"]))]
    pip = enamel("Review_Pip", [circle], slope=.019)
    pip.materials.append(inks[0])
    for i, face in enumerate(ref["faces"], 1):
        n = Vector(face["blenderNormal"])
        rotation = Z.rotation_difference(n)
        for u, v in ref["pipPositions"][str(i)]:
            mark = obj("Review_Pip", pip, rig, collection)
            mark.rotation_mode = "QUATERNION"
            mark.visible_shadow = False
            mark.rotation_quaternion = rotation
            mark.location = p["face_offset"]*n + p["pip_spacing"]*(rotation @ Vector((u, v, 0)))
            mark.material_slots[0].link = "OBJECT"
            mark.material_slots[0].material = inks[i in (1, 4)]
    return rig


def studio(scene, collection):
    ground = bpy.data.meshes.new("Review_Table")
    ground.from_pydata([(-40,-40,0), (40,-40,0), (40,40,0), (-40,40,0)], [], [(0,1,2,3)])
    felt = material("Review_Felt", "173E40", .90)
    felt.node_tree.nodes["Principled BSDF"].inputs["Specular IOR Level"].default_value = .12
    ground.materials.append(felt)
    obj("Review_Table", ground, collection=collection).location.z = -.501
    scene.camera = obj("Review_Camera", bpy.data.cameras.new("Orthographic"), collection=collection)
    scene.camera.data.type = "ORTHO"
    for name, loc, energy, size, color in (
            ("Key", (-4, -3.5, 6), 630, 3.5, (1, .92, .82)),
            ("Fill", (4, -1.5, 3), 95, 4.5, (.68, .87, 1)),
            ("Rim", (4, 4, 3.5), 145, 2., (.82, .96, 1))):
        lamp = obj("Review_" + name, bpy.data.lights.new(name, "AREA"), collection=collection)
        lamp.location = loc
        lamp.rotation_euler = (-lamp.location).to_track_quat("-Z", "Y").to_euler()
        lamp.data.energy, lamp.data.size, lamp.data.color = energy, size, color
    scene.world = bpy.data.worlds.new("Studio")
    scene.world.color = (.07, .10, .11)
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 32
    scene.cycles.max_bounces = 5
    scene.cycles.use_denoising = True
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGB"
    scene.view_settings.view_transform = "AgX"
    scene.view_settings.look = "AgX - Medium High Contrast"
    scene.view_settings.exposure = .20


def camera(scene, name, width, height, span, elevation):
    scene.render.resolution_x, scene.render.resolution_y = width, height
    scene.camera.data.ortho_scale = span
    angle = math.radians(90 - elevation)
    scene.camera.rotation_euler = (angle, 0, 0)
    scene.camera.location = (0, -8*math.sin(angle), 8*math.cos(angle))
    scene.render.filepath = str(SRC / "Review" / (name + ".png"))


def render():
    # Match DiceTable.UpdateFaceVisibility for the orthographic proofs.
    bpy.context.view_layer.update()
    scene = bpy.context.scene
    toward_camera = scene.camera.matrix_world.to_3x3().col[2]
    for o in scene.objects:
        if o.type == "MESH" and o.name.startswith(("Review_E", "Review_Pip")):
            o.hide_render = o.matrix_world.to_3x3().col[2].dot(toward_camera) <= .001
    if 'FINISHED' not in bpy.ops.render.render(write_still=True):
        raise RuntimeError("Review render failed")


def proofs(scene, body, markers, digits, do_render):
    def collection(name):
        c = bpy.data.collections.new("Review_ONLY_" + name)
        scene.collection.children.link(c)
        return c

    studio(scene, collection("Studio"))
    inks = (preview_ink("Review_Blue", BLUE), preview_ink("Review_Red", RED))
    duo = collection("Comparison")
    d6_proof(duo, body.data.materials[0], inks)
    d8_proof(duo, body, markers, digits, inks, 7, -13, .765)
    camera(scene, "pair", 1440, 840, 3.41, 52)
    bpy.context.view_layer.update()
    bpy.context.preferences.filepaths.save_version = 0
    bpy.context.preferences.filepaths.file_preview_type = "NONE"
    for area in bpy.context.screen.areas:
        if area.type == "VIEW_3D":
            space = area.spaces.active
            space.overlay.show_overlays = False
            space.shading.color_type = "MATERIAL"
            space.region_3d.view_perspective = "CAMERA"
    bpy.ops.wm.save_as_mainfile(filepath=str(SRC / "dice_d8.blend"))
    if not do_render:
        return
    render()
    duo.hide_render = True
    for i, (top, yaw, elevation) in enumerate(((3, -10, 58), (1, 168, 28),
                                               (6, -38, 43), (8, 18, 69)), 1):
        single = collection(f"View{i}")
        d8_proof(single, body, markers, digits, inks, top, yaw)
        camera(scene, f"angle_{i}", 768, 768, 1.86, elevation)
        render()
        single.hide_render = True
    plate = collection("Faces")
    # Larger light field for the eight-up contact sheet, same angular source size.
    for lamp in (o for o in scene.objects if o.type == "LIGHT"):
        lamp.location *= 4
        lamp.data.size *= 4
        lamp.data.energy *= 16
    pitch = 1.465
    for i in range(8):
        d8_proof(plate, body, markers, digits, inks, i+1, 0, (i % 4 - 1.5)*pitch, (.5 - i//4)*1.60)
    camera(scene, "faces", 2048, 1120, pitch*4, 90)
    render()

    # Resample the same image, without repainting, sharpening or changing the light.
    import OpenImageIO as oiio
    width = 2 * (CORE/math.sqrt(2) + RADIUS)
    w = 2 * round((pitch*4 / width) * 120 / 2)
    plate_image = oiio.ImageBuf(scene.render.filepath)
    small = oiio.ImageBufAlgo.resize(plate_image, roi=oiio.ROI(0, w, 0, round(w*1120/2048)))
    if not small.write(str(SRC / "Review/faces_120.png"), oiio.UINT8):
        raise RuntimeError(small.geterror())


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--export-dir", type=Path, default=CACHE)
    parser.add_argument("--no-render", action="store_true")
    args = parser.parse_args(sys.argv[sys.argv.index("--")+1:] if "--" in sys.argv else [])
    if not bpy.app.background or bpy.app.version[:2] != (5, 2):
        raise RuntimeError("Use Blender 5.2 --background")
    dest = args.export_dir.resolve()
    if dest.is_relative_to((ROOT / "DicePrototype/Assets").resolve()):
        raise ValueError("A1 exports stay outside Unity Assets")
    dest.mkdir(parents=True, exist_ok=True)
    (SRC / "Review").mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1
    preset = json.loads((REF / "export_preset.json").read_text(encoding="utf-8"))
    preset["colors_type"] = "LINEAR"  # preserve .68 in FBX instead of sRGB conversion
    (SRC / "export_preset.json").write_text(json.dumps(preset, indent=2) + "\n", encoding="utf-8")
    preset["object_types"] = set(preset["object_types"])
    objects, markers, faces = make_body()
    font = bpy.data.fonts.load(str(FONT))
    blank = material("Numeral_Mask", "FFFFFF")
    digits = []
    for i in range(1, 9):
        name = f"Numeral_{i}"
        data = enamel(name, outline(font, i))
        if len(data.polygons) > 600:
            raise ValueError(f"Over budget: {name}")
        data.materials.append(blank)
        digits.append(obj(name, data))
    bpy.data.fonts.remove(font)
    info = dict(artVersion="art1.1.7", units="metres", surfaceOffset=.002, faces=faces,
                params=dict(inradius=.5, bevelRadius=RADIUS, bevelSegments=STEPS, coreAxis=CORE,
                            flatInradius=CORE/math.sqrt(6), faceOffset=.502, numeralHeight=HEIGHT,
                            lipWidth=LIP, lipZ=LIP_Z, floorZ=FLOOR_Z, numeral1WidthScale=1.07,
                            opticalOffsets={str(i): v for i, v in enumerate(OPTICAL, 1)}))
    (SRC / "face_map_d8.json").write_text(json.dumps(info, indent=2) + "\n", encoding="utf-8")
    export(dest / "dice_body_d8_v117.fbx", objects, preset)
    export(dest / "dice_numerals_v117.fbx", digits, preset)
    bpy.ops.object.select_all(action="DESELECT")
    bpy.context.view_layer.objects.active = None
    for name, group in (("Export_Body", objects), ("Export_Numerals", digits)):
        bank = bpy.data.collections.new(name)
        scene.collection.children.link(bank)
        for o in group:
            scene.collection.objects.unlink(o)
            bank.objects.link(o)
        bank.hide_viewport = bank.hide_render = True
    proofs(scene, objects[0], markers, digits, not args.no_render)


if __name__ == "__main__":
    main()

