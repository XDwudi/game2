"""A1 source & FBX audit, Blender 5.2 --background. Emits A1_JSON on stdout."""
import argparse
from collections import Counter
import hashlib
import json
import math
from pathlib import Path
import sys

import bmesh
import bpy
from io_scene_fbx import parse_fbx
from mathutils import Matrix, Vector
import numpy as np

ROOT = Path(__file__).resolve().parents[2]
SRC = ROOT / "ArtSource/Art117/Dice"
CACHE = ROOT / "artifacts/cache/v117/d8"
FONT = ROOT / "DicePrototype/Assets/Game/Fonts/NotoSansSC-Bold.otf"
# Independent reference: the upper ring as specified, then its antipodes.
UPPER = {1: (1, 1, 1), 5: (1, 1, -1), 7: (-1, 1, -1), 3: (-1, 1, 1)}
NORMAL = {n: Vector(v).normalized() for n, v in UPPER.items()}
NORMAL.update({9-n: -v for n, v in list(NORMAL.items())})
BANK = [f"Numeral_{i}" for i in range(1, 9)]
PARENTS = {"DiceRoot": None, "RollPivot": "DiceRoot", "FaceOrientation": "RollPivot",
           "DiceBodyD8": "FaceOrientation", **{f"Face_E{i:02}": "FaceOrientation" for i in NORMAL}}
# Independently measured on the specified OTF, upright in the ink box (origin
# bottom left). Each test point is filled and its horizontal reflection is clear.
PROBES = [(.196, .862), (.785, .658), (.839, .347), (.711, .167),
          (.849, .391), (.165, .675), (.633, .644), (.597, .427)]
EPS = 1e-5
checks = {}
measurements = {}


def check(key, ok, observed=None):
    if key in checks:
        raise ValueError("Duplicate check " + key)
    checks[key] = bool(ok)
    if not ok:
        print("FAIL", key, observed)


def near(a, b, eps=EPS):
    return np.allclose(a, b, atol=eps, rtol=0)


def unity(v):
    return Vector((v.x, v.z, -v.y))


def body(group, objects, meta):
    params = meta["params"]
    radius = params["bevelRadius"]
    core = math.sqrt(3) * (.5 - radius)
    steps = params["bevelSegments"]
    check(group + ".hierarchy", set(objects) == set(PARENTS) and all(
        (o.parent.name if o.parent else None) == PARENTS[name] and
        o.type == ("MESH" if name == "DiceBodyD8" else "EMPTY") and
        (name.startswith("Face_") or near(o.matrix_world, Matrix.Identity(4)))
        for name, o in objects.items()), list(objects))
    die = objects["DiceBodyD8"]
    m = die.data
    check(group + ".material", [a.name for a in m.materials] == ["Art114_Ceramic"]
          and not m.color_attributes and not die.modifiers)
    check(group + ".triangles", 0 < len(m.polygons) <= 1600 and
          all(len(p.vertices) == 3 and p.area > 1e-9 and p.normal.dot(p.center) > 0 for p in m.polygons))
    bm = bmesh.new()
    bm.from_mesh(m)
    volume = bm.calc_volume(signed=True)
    check(group + ".closed", volume > 0 and len(bm.verts) - len(bm.edges) + len(bm.faces) == 2
          and all(e.is_manifold and e.is_contiguous for e in bm.edges)
          and all(v.is_manifold for v in bm.verts))
    bm.free()
    coords = [v.co.copy() for v in m.vertices]
    expected = []
    for p in coords:
        axis = max(range(3), key=lambda i: abs(p[i]))
        delta = p.copy()
        delta[axis] -= math.copysign(core, p[axis])
        expected.append(delta)
    # Each of the 12 cylindrical strips spans two signed axes. Count the
    # actual longitudinal edges across each strip, including tangent lines.
    strips = Counter()

    def pole_key(index):
        p = coords[index]
        axis = max(range(3), key=lambda i: abs(p[i]))
        return axis, p[axis] > 0

    for e in m.edges:
        a, b = e.vertices
        # Diagonal edges also span poles but change radial direction.
        if pole_key(a) != pole_key(b) and (expected[a]-expected[b]).length < EPS:
            strips[tuple(sorted((pole_key(a), pole_key(b))))] += 1
    check(group + ".roundover", .07 <= radius <= .11 and steps >= 6 and len(strips) == 12
          and set(strips.values()) == {steps + 1} and near(die.dimensions, [2*(core+radius)]*3)
          and all(abs(v.length-radius) < EPS for v in expected)
          and near([params["coreAxis"], params["flatInradius"], params["inradius"]],
                   [core, core/math.sqrt(6), .5]), strips)
    normal_error = max((m.corner_normals[l.index].vector - expected[l.vertex_index].normalized()).length
                       for l in m.loops)
    check(group + ".smooth", all(p.use_smooth for p in m.polygons) and normal_error < .0002, normal_error)
    faces = meta["faces"]
    check(group + ".map", [f["faceId"] for f in faces] == [f"E{i:02}" for i in range(1, 9)]
          and near([params["faceOffset"], meta["surfaceOffset"]], [.502, .002]))
    flats = [p for p in m.polygons if p.area > .1]
    check(group + ".eight_flats", len(flats) == 8)
    for i in range(1, 9):
        n = NORMAL[i]
        apex = Vector((0, math.copysign(1, n.y), 0))
        up = (apex - apex.dot(n)*n).normalized()
        f = faces[i-1]
        label = f"Face_E{i:02}"
        mx = objects[label].matrix_world
        frame = mx.to_3x3()
        check(group + "." + label, all((
            f["markerObject"] == label, f["oppositeFaceId"] == f"E{9-i:02}",
            near(f["unityNormal"], n), near(f["unityUp"], up), near(f["unityCenter"], .502*n),
            near(unity(Vector(f["blenderNormal"])), n), near(unity(Vector(f["blenderUp"])), up),
            near(unity(mx.translation), .502*n), near(unity(frame.col[2]), n),
            near(unity(frame.col[1]), up), near(unity(frame.col[0]), up.cross(n)),
            near(objects[f"Face_E{9-i:02}"].matrix_world.translation, -mx.translation),
        )), mx)
        plane = [p for p in flats if near(unity(p.normal), n)]
        support = [unity(p).dot(n) for p in coords]
        check(group + f".plane_{i}", len(plane) == 1 and near([min(support), max(support)], [-.5, .5])
              and near(unity(plane[0].center), .5*n)
              and all(abs(support[j] - .5) < EPS for j in plane[0].vertices)
              and all(near(unity(m.corner_normals[j].vector), n, .0002) for j in plane[0].loop_indices))
    measurements[group] = dict(triangles=len(m.polygons), vertices=len(coords), volume=volume,
                               normalError=normal_error, dimensions=list(die.dimensions))


def color_data(m):
    if not m.color_attributes:
        return []
    attr = m.color_attributes[0]
    return [tuple(attr.data[l.index if attr.domain == "CORNER" else l.vertex_index].color)
            for l in m.loops]


def snapshot(objects):
    data = {}
    for name, o in objects.items():
        if o.type != "MESH":
            continue
        m = o.data
        data[name] = dict(coords=[tuple(v.co) for v in m.vertices],
                          faces=[tuple(p.vertices) for p in m.polygons],
                          normals=[tuple(n.vector) for n in m.corner_normals],
                          colors=color_data(m), materials=[s.name for s in m.materials])
    return data


def compare(source, imported):
    for name, ref in source.items():
        actual = imported[name]
        check("roundtrip." + name, all(actual[k] == ref[k] for k in ("coords", "faces", "colors", "materials"))
              and near(actual["normals"], ref["normals"], .0001))


def font_reference():
    # Use high-resolution native font tessellation, independent of the build
    # script's cubic sampling, triangulation, offsets and bevel geometry.
    font = bpy.data.fonts.load(str(FONT))
    references = {}
    for i in range(1, 9):
        bpy.ops.object.text_add()
        text = bpy.context.object
        text.data.font = font
        text.data.body = str(i)
        text.data.resolution_u = 64
        bpy.ops.object.convert(target="MESH")
        o = bpy.context.object
        points = np.asarray([tuple(v.co.xy) for v in o.data.vertices])
        scale = .410 / np.ptp(points[:, 1])
        points = (points - (points.min(0)+points.max(0))/2) * scale
        if i == 1:
            points[:, 0] *= 1.07
        references[i] = (points, sum(p.area for p in o.data.polygons) * scale**2 * (1.07 if i == 1 else 1))
        bpy.data.objects.remove(o, do_unlink=True)
    return references


def boundary(triangles):
    counts = Counter()
    for tri in triangles:
        for a, b in zip(tri, tri[1:]+tri[:1]):
            counts[tuple(sorted((a, b)))] += 1
    if max(counts.values()) > 2:
        raise ValueError("Non-manifold digit stroke")
    return {edge for edge, n in counts.items() if n == 1}


def distances(points, segments):
    start = segments[:, 0]
    ab = segments[:, 1] - start
    ap = points[:, None, :] - start
    t = np.clip((ap*ab).sum(2)/(ab*ab).sum(1), 0, 1)
    return np.linalg.norm(ap - t[:, :, None]*ab, axis=2).min(1)


def digits(group, objects, params, refs):
    check(group + ".bank", sorted(objects) == BANK and all(
        o.type == "MESH" and not o.parent and near(o.matrix_world, Matrix.Identity(4))
        and not o.modifiers for o in objects.values()))
    for i, name in enumerate(BANK, 1):
        key = group + "." + name
        m = objects[name].data
        check(key + ".triangles", 0 < len(m.polygons) <= 600
              and all(len(p.vertices) == 3 and p.normal.z > .9 and p.area > 1e-10 for p in m.polygons)
              and all(n.vector.z > .81 for n in m.corner_normals))
        colors = color_data(m)
        types = set(tuple(round(c, 5) for c in rgba) for rgba in colors)
        check(key + ".mask", len(m.color_attributes) == 1 and types == {(.68, .68, .68, 1), (1, 1, 1, 1)}
              and all(len({colors[j] for j in p.loop_indices}) == 1 for p in m.polygons))
        ink, lip = [], []
        for p in m.polygons:
            tri = [tuple(m.vertices[j].co) for j in p.vertices]
            (ink if colors[p.loop_start][0] < .9 else lip).append(tri)
        ink_edges, rim_edges = boundary(ink), boundary(lip)
        outer = rim_edges - ink_edges
        edge_xy = np.asarray(sorted(ink_edges))[:, :, :2]
        lip_xy = np.asarray(sorted(outer))[:, :, :2]
        widths = distances(lip_xy.mean(1), edge_xy)
        ink_points = np.asarray(ink)
        lo, hi = ink_points.min((0, 1)), ink_points.max((0, 1))
        check(key + ".rim", ink_edges < rim_edges and near(widths, .008, .0001)
              and near(np.asarray(lip)[:, :, 2], .0028) and near([lo[2], hi[2]], [.0013, .0028])
              and all(min(a[2], b[2]) > .00279 for a, b in ink_edges), (widths.min(), widths.max()))
        clearance = (.5-params["bevelRadius"])/math.sqrt(2) - max(v.co.xy.length for v in m.vertices)
        offset = params["opticalOffsets"][str(i)]
        check(key + ".fit", clearance >= .02 and near(hi[1]-lo[1], .410)
              and near((lo[:2]+hi[:2])/2, offset, .0001), (lo, hi, clearance))
        x, y = PROBES[i-1]

        def filled(u):
            q = Vector((lo[0]+(hi[0]-lo[0])*u, lo[1]+(hi[1]-lo[1])*y))
            return any(all((Vector(b[:2])-Vector(a[:2])).cross(q-Vector(a[:2])) >= -1e-9
                           for a, b in zip(t, t[1:]+t[:1])) for t in ink)

        check(key + ".upright", filled(x) and not filled(1-x))
        curve, area = refs[i]
        error = distances(curve + offset, edge_xy).max()
        a, b, c = ink_points[:, 0], ink_points[:, 1], ink_points[:, 2]
        area_error = abs(np.cross(b-a, c-a)[:, 2].sum()*.5 / area - 1)
        check(key + ".font", error < .0009 and area_error < .01, (error, area_error))
        measurements[key] = dict(triangles=len(m.polygons), clearance=round(clearance, 7),
                                 curveError=round(float(error), 7), areaError=round(float(area_error), 7))


def digest(data):
    return hashlib.sha256(json.dumps(data, sort_keys=True, allow_nan=False,
                                    separators=(",", ":")).encode()).hexdigest()


def geometry_hashes(paths):
    """Compare FBX array payloads at their original precision, before import."""
    def content(e):
        # Ignore only the generated Geometry object ID. Keep layer names, types,
        # mapping, normal and color indices, topology and all numeric data.
        props = e.props[1:] if e.id == b"Geometry" else e.props
        return [e.id.decode(), [hashlib.sha256(p.tobytes()).hexdigest()
                                if hasattr(p, "tobytes") else repr(p) for p in props],
                [content(child) for child in e.elems]]

    meshes = {}
    for path in paths:
        root, _ = parse_fbx.parse(str(path))
        objects = next(node for node in root.elems if node.id == b"Objects")
        for node in objects.elems:
            if node.id == b"Geometry":
                name = node.props[1].split(b"\0")[0].decode()
                meshes[name] = digest(content(node))
    check("fbx.geometries", set(meshes) == {"DiceBodyD8", *BANK})
    return meshes


def audit(args, report):
    dest = args.export_dir.resolve()
    source = SRC / "dice_d8.blend"
    paths = [dest / name for name in ("dice_body_d8_v117.fbx", "dice_numerals_v117.fbx")]
    mapping = SRC / "face_map_d8.json"
    preset = SRC / "export_preset.json"
    report["fileSha256"] = {f.name: hashlib.sha256(f.read_bytes()).hexdigest()
                            for f in [source, *paths, mapping, preset, FONT, Path(__file__),
                                      Path(__file__).with_name("build_d8.py")]}
    meta = json.loads(mapping.read_text(encoding="utf-8"))
    standard = json.loads((ROOT / "ArtSource/Art114/Dice/export_preset.json").read_text(encoding="utf-8"))
    check("preset", json.loads(preset.read_text(encoding="utf-8")) == dict(standard, colors_type="LINEAR"))
    bpy.ops.wm.open_mainfile(filepath=str(source), load_ui=False, use_scripts=False)
    groups = [bpy.data.collections[n] for n in ("Export_Body", "Export_Numerals")]
    for col in groups:
        col.hide_viewport = False  # evaluate matrix_world even for the hidden export banks
    bpy.context.view_layer.update()
    parts, glyphs = [{o.name: o for o in col.objects} for col in groups]
    body("source", parts, meta)
    refs = font_reference()
    digits("source", glyphs, meta["params"], refs)
    src = snapshot({**parts, **glyphs})
    exports = {}
    for path, is_body in zip(paths, (True, False)):
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.fbx(filepath=str(path), colors_type="LINEAR", use_custom_normals=True)
        bpy.context.view_layer.update()
        objects = {o.name: o for o in bpy.context.scene.objects}
        if is_body:
            body("fbx", objects, meta)
        else:
            digits("fbx", objects, meta["params"], refs)
        exports.update(snapshot(objects))
    compare(src, exports)
    report["geometrySha256"] = geometry_hashes(paths)
    report["meshSha256"] = digest(report["geometrySha256"])
    report["importedMeshSha256"] = digest(exports)
    if args.expect_mesh:
        check("A1-2", args.expect_mesh == report["meshSha256"], report["meshSha256"])
        report["previousMeshSha256"] = args.expect_mesh


def record(report):
    """Keep the machine-readable report inside the allowlisted handoff."""
    path = SRC / "README.md"
    text = path.read_text(encoding="utf-8")
    start, end = "<!-- A1-JSON -->", "<!-- /A1-JSON -->"
    if text.count(start) != 1 or text.count(end) != 1 or text.index(start) >= text.index(end):
        raise ValueError("Missing README report delimiters")
    data = json.dumps(report, indent=2, allow_nan=False)
    block = start + "\n```json\n" + data + "\n```\n" + end
    path.write_text(text.split(start)[0] + block + text.split(end)[1], encoding="utf-8")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--export-dir", type=Path, default=CACHE)
    parser.add_argument("--expect-mesh", help="meshSha256 from the preceding build")
    parser.add_argument("--record", action="store_true", help="update JSON block in the A1 README")
    args = parser.parse_args(sys.argv[sys.argv.index("--")+1:] if "--" in sys.argv else [])
    if not bpy.app.background:
        raise RuntimeError("Use --background with a disposable Blender session")
    report = dict(tool=bpy.app.version_string, build=bpy.app.build_hash.decode(),
                  checks=checks, measurements=measurements, unityValidated=False)
    try:
        audit(args, report)
    except Exception as error:
        report["error"] = repr(error)
        raise
    finally:
        report["passed"] = "error" not in report and bool(checks) and all(checks.values())
        report["count"] = len(checks)
        print("A1_JSON " + json.dumps(report, allow_nan=False), flush=True)
        if args.record:
            record(report)
    if not report["passed"]:
        raise RuntimeError("D8 verification failed: " + ", ".join(k for k, v in checks.items() if not v))


if __name__ == "__main__":
    main()

