using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DiceCraft.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DiceCraft.Tests.EditMode.Presentation
{
    /// <summary>
    /// V1.1.7 A2 (docs/specs/v117/briefs/A2_D8_VIEW.md, 2 and 3): the eight-sided die in space. The face table in the code is
    /// the one of face_map_d8.json; the imported numerals read as numerals (measured on the meshes, 2 and 3 above all:
    /// not mirrored, not upside down); the die touches the table with a flat face or a rounded edge, whatever its pose.
    /// </summary>
    public sealed class V117D8GeometryTests
    {
        [Serializable] private sealed class FaceMap { public Entry[] faces; }
        [Serializable] private sealed class Entry { public string faceId; public float[] unityNormal, unityUp; }
        private static GameConfig Config()
        {
            string path = Path.Combine(Application.dataPath, "Game", "Data", "P0Config.json");
            var config = JsonUtility.FromJson<GameConfig>(GameConfig.PrepareJsonForUnity(File.ReadAllText(path))); config.Validate(); return config;
        }
        private static Vector3 V(float[] a) => new Vector3(a[0], a[1], a[2]);

        [Test] public void V117_A2_FaceTableIsTheModelsFaceMap()
        {
            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "ArtSource", "Art117", "Dice", "face_map_d8.json"));
            var map = JsonUtility.FromJson<FaceMap>(File.ReadAllText(path));
            var kind = Config().DieKind(GameConfig.EightSidedKindId); var shape = DieShape117.Of(kind);
            Assert.That(map.faces.Length, Is.EqualTo(8)); Assert.That(shape.FaceCount, Is.EqualTo(kind.faceCount));
            for (int k = 1; k <= 8; k++)
            {
                var entry = map.faces.Single(f => f.faceId == kind.FaceId(k)); int i = DiceTable.FaceIndex(entry.faceId);
                Assert.That(i, Is.EqualTo(k - 1)); Assert.That(shape.FaceObjectName(i), Is.EqualTo("Face_" + entry.faceId));
                Assert.That(Vector3.Distance(shape.Normals[i], V(entry.unityNormal)), Is.LessThan(1e-4f), entry.faceId + " normal");
                Assert.That(Vector3.Distance(shape.Ups[i], V(entry.unityUp)), Is.LessThan(1e-4f), entry.faceId + " up");
                Assert.That(Mathf.Abs(Vector3.Dot(shape.Normals[i], shape.Ups[i])), Is.LessThan(1e-5f), entry.faceId + " up lies in the face");
            }
        }

        [Test] public void V117_A2_OppositeFacesAreOppositeInSpace()
        {
            var config = Config();
            foreach (var kind in config.dieKinds)
            {
                var shape = DieShape117.Of(kind); Assert.That(shape.FaceCount, Is.EqualTo(kind.faceCount)); Assert.That(shape.HighestPrint, Is.EqualTo(kind.maxPip));
                for (int k = 1; k <= kind.faceCount; k++)
                    Assert.That(Vector3.Dot(shape.Normals[k - 1], shape.Normals[DiceTable.FaceIndex(config.Opposite(kind.FaceId(k)))]), Is.EqualTo(-1).Within(1e-4f), kind.FaceId(k));
            }
        }

        /// <summary>Lying on the table with any face up, the up face is level and the top of its numeral points away.</summary>
        [Test] public void V117_A2_AFaceTurnedUpIsLevelAndUpright()
        {
            var shape = DieShape117.Eight;
            for (int f = 0; f < 8; f++)
            {
                var pose = shape.Facing(f, Vector3.up, Vector3.forward);
                Assert.That(Vector3.Dot(pose * shape.Normals[f], Vector3.up), Is.GreaterThan(.99999f), "face " + (f + 1));
                Assert.That(Vector3.Dot(pose * shape.Ups[f], Vector3.forward), Is.GreaterThan(.99999f), "face " + (f + 1));
                Assert.That(shape.FacingFace(pose, Vector3.up), Is.EqualTo(f));
                Assert.That(DieShape117.OctahedronReach(Quaternion.Inverse(pose) * Vector3.up), Is.EqualTo(.5f).Within(1e-4f), "the centre lies half a die above the table");
            }
        }

        /// <summary>The height of the centre over the table is the reach of the real mesh, in resting and in tilted poses.</summary>
        [Test] public void V117_A2_SupportHeightIsTheReachOfTheBody()
        {
            var vertices = Vertices(DieModel117.Eight.body);
            Assert.That(vertices.Length, Is.GreaterThan(100));
            float worst = 0; var random = new System.Random(117);
            void Check(Vector3 direction, float tolerance, string what)
            {
                float reach = vertices.Max(v => Vector3.Dot(v, direction)), formula = DieShape117.OctahedronReach(direction);
                worst = Mathf.Max(worst, Mathf.Abs(reach - formula)); Assert.That(formula, Is.EqualTo(reach).Within(tolerance), what);
            }
            foreach (var n in DieShape117.Eight.Normals) Check(n, .0005f, "flat on " + n);
            foreach (var axis in new[] { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back }) Check(axis, .004f, "corner " + axis);
            for (int i = 0; i < 500; i++) Check(new Vector3((float)random.NextDouble() - .5f, (float)random.NextDouble() - .5f, (float)random.NextDouble() - .5f).normalized, .004f, "direction " + i);
            TestContext.WriteLine("largest difference between mesh and formula " + worst.ToString("F5"));
        }

        /// <summary>
        /// The numerals, seen from outside the die with the top of the face up (in a face's frame -X is the right of the
        /// screen): the 2 has its bow on the right above and its stroke on the left below, over a level foot; the 3 is open to
        /// the left. A mirrored or an upside-down numeral fails each of these.
        /// </summary>
        [Test] public void V117_A2_NumeralsReadTheRightWay()
        {
            Assert.That(DieModel117.Eight.numerals.Length, Is.EqualTo(8));
            for (int n = 1; n <= 8; n++)
            {
                var ink = new Numeral(n);
                Assert.That(ink.Height, Is.EqualTo(.426f).Within(.001f), n + " height with its lip");
                Assert.That(ink.Front, Is.GreaterThan(0).And.LessThan(.006f), n + " stands just out of the face");
                Assert.That(ink.Width, Is.LessThan(ink.Height), n + " is taller than wide");
                // Printed on the flat of the face, inside the gold border (which runs .262 from the middle).
                Assert.That(ink.Reach, Is.LessThan(.25f), n + " reach toward the edges");
            }
            var two = new Numeral(2); var three = new Numeral(3);
            Assert.That(two.Middle(.72f), Is.GreaterThan(.03f), "2: the bow is on the right above");
            Assert.That(two.Middle(.25f), Is.LessThan(-.01f), "2: the stroke is on the left below");
            Assert.That(two.Span(.06f), Is.GreaterThan(two.Width * .85f), "2: a level foot");
            Assert.That(two.Span(.94f), Is.LessThan(two.Width * .85f), "2: a round top");
            Assert.That(three.Middle(.72f), Is.GreaterThan(.03f), "3: open to the left above");
            Assert.That(three.Middle(.28f), Is.GreaterThan(.03f), "3: open to the left below");
            var four = new Numeral(4); var seven = new Numeral(7); var six = new Numeral(6);
            Assert.That(seven.Span(.95f), Is.GreaterThan(seven.Width * .85f), "7: a level top"); Assert.That(seven.Span(.1f), Is.LessThan(seven.Width * .6f), "7: one foot");
            Assert.That(four.Middle(.08f), Is.GreaterThan(.01f), "4: its foot is on the right");
            Assert.That(six.Middle(.70f), Is.LessThan(-.02f), "6: open to the right above");
        }

        /// <summary>
        /// V1.1.7 A2B: on glass the light edge around a numeral is twice as wide, measured on the meshes the table draws: the free
        /// rim moves by the width the edge had, the stroke stays, what is drawn is the old numeral and all within .008 of it, and
        /// the holes of the 4, the 6 and the 8 stay open. A gold face is the same on glass; a weighted face keeps its marks.
        /// </summary>
        [Test] public void V117_A2B_TheEdgeOnGlassIsTwiceAsWideAndTheHolesStayOpen()
        {
            var make = typeof(DiceTable).GetMethod("MakeNumeral117", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            Mesh Make(int n, bool gold, int marks, bool glass) => (Mesh)make.Invoke(null, new object[] { n, gold, marks, glass });
            var holes = new[] { 0, 0, 0, 1, 0, 1, 0, 2 }; var made = new List<Mesh>();
            try
            {
                for (int n = 1; n <= 8; n++)
                {
                    Mesh plain = Make(n, false, 2, false), glass = Make(n, false, 2, true), gold = Make(n, true, 0, false), goldOnGlass = Make(n, true, 0, true);
                    made.AddRange(new[] { plain, glass, gold, goldOnGlass });
                    CollectionAssert.AreEqual(gold.vertices, goldOnGlass.vertices, n + ": a gold face is the same on glass");
                    CollectionAssert.AreEqual(plain.triangles, glass.triangles); CollectionAssert.AreEqual(plain.colors, glass.colors);
                    Vector3[] from = plain.vertices, to = glass.vertices; var colors = plain.colors; var t = plain.triangles;
                    Color paper = UiKit.Paper; bool Lip(int i) => ((Vector4)(colors[i] - paper)).magnitude < .01f;
                    int moved = 0;
                    for (int i = 0; i < from.Length; i++)
                    {
                        float by = Vector3.Distance(from[i], to[i]);
                        if (!Lip(i)) { Assert.That(by, Is.EqualTo(0), n + ": the stroke and the weight marks stay"); continue; }
                        Assert.That(to[i].z, Is.EqualTo(from[i].z), n + ": the edge stays flat");
                        if (by > 0) { moved++; Assert.That(by, Is.InRange(.0079f, .0121f), n + ": how far the rim moves"); }
                    }
                    Assert.That(moved, Is.GreaterThan(10), n.ToString());
                    float Area(Vector3[] v, bool lip)
                    {
                        float sum = 0;
                        for (int i = 0; i < t.Length; i += 3) if (Lip(t[i]) == lip && Lip(t[i + 1]) == lip && Lip(t[i + 2]) == lip) sum += Mathf.Abs(Turn(v, i));
                        return sum;
                    }
                    float Turn(Vector3[] v, int i) => .5f * ((v[t[i + 1]].x - v[t[i]].x) * (v[t[i + 2]].y - v[t[i]].y) - (v[t[i + 1]].y - v[t[i]].y) * (v[t[i + 2]].x - v[t[i]].x));
                    // In a notch (3, 6 and 8) a sliver of the edge turns over and is not drawn; its neighbours cover its place. So the
                    // drawn triangles are compared with what they should cover: nowhere is the edge more than .002 short of .008 (in the
                    // sharp corner of the 4's hole its corner stops at 1.5 widths, as modelled), and where a sliver turned over there
                    // is no gap at all; nor does it go further than a corner may, 1.5 widths (and the diagonal of a cell of the grid).
                    int turned = Enumerable.Range(0, t.Length / 3).Count(k => Turn(from, 3 * k) * Turn(to, 3 * k) < 0);
                    Assert.That(turned, Is.LessThanOrEqualTo(2), n + ": triangles turned over");
                    bool[,] was = Ink(from, t, null), now = Ink(to, t, k => Turn(from, k) * Turn(to, k) >= 0), least = Grown(was, .0063f), full = Grown(was, .0081f), most = Grown(was, .0148f), close = Grown(now, .0021f);
                    int gaps = 0, beyond = 0;
                    for (int x = 0; x < Wide; x++) for (int y = 0; y < High; y++) { if (full[x, y] && !close[x, y] || turned > 0 && least[x, y] && !now[x, y]) gaps++; if (now[x, y] && !most[x, y]) beyond++; }
                    Assert.That(gaps, Is.EqualTo(0), n + ": gaps in the edge"); Assert.That(beyond, Is.EqualTo(0), n + ": the edge goes too far");
                    Assert.That(Area(to, true) / Area(from, true), Is.InRange(1.9f, 2.3f), n + ": the area of the edge");
                    Assert.That(Area(to, false), Is.EqualTo(Area(from, false)));
                    Assert.That(to.Where((_, i) => Lip(i)).Max(p => Mathf.Max(-p.y, .8660254f * Mathf.Abs(p.x) + .5f * p.y)), Is.LessThan(.262f), n + ": still inside the flat of the face");
                    var before = Holes(was); var after = Holes(now);
                    TestContext.WriteLine(n + ": edge area x" + (Area(to, true) / Area(from, true)).ToString("F2") + ", widest circle in a hole " + string.Join(" ", before.Select(h => (2 * h).ToString("F3"))) + " -> " + string.Join(" ", after.Select(h => (2 * h).ToString("F3"))));
                    Assert.That(before.Count, Is.EqualTo(holes[n - 1]), n + ": holes as modelled"); Assert.That(after.Count, Is.EqualTo(holes[n - 1]), n + ": holes with the wide edge");
                    foreach (float h in after) Assert.That(2 * h, Is.GreaterThan(.03f), n + ": a hole stays open");
                }
            }
            finally { foreach (var mesh in made) UnityEngine.Object.DestroyImmediate(mesh); }
        }

        private const float GridStep = .002f; private const int Wide = 210, High = 270;
        /// <summary>The points of a grid over the face that a mesh covers (triangles the filter turns down left out).</summary>
        private static bool[,] Ink(Vector3[] v, int[] t, Func<int, bool> drawn)
        {
            const float step = GridStep, left = -.21f, low = -.27f; const int w = Wide, h = High; var ink = new bool[w, h];
            for (int i = 0; i < t.Length; i += 3)
            {
                if (drawn != null && !drawn(i)) continue;
                Vector2 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]];
                int x0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.x, b.x, c.x) - left) / step)), x1 = Mathf.Min(w - 1, Mathf.CeilToInt((Mathf.Max(a.x, b.x, c.x) - left) / step));
                int y0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.y, b.y, c.y) - low) / step)), y1 = Mathf.Min(h - 1, Mathf.CeilToInt((Mathf.Max(a.y, b.y, c.y) - low) / step));
                for (int x = x0; x <= x1; x++) for (int y = y0; y <= y1; y++)
                {
                    var p = new Vector2(left + x * step, low + y * step); float Side(Vector2 q, Vector2 r) => (r.x - q.x) * (p.y - q.y) - (r.y - q.y) * (p.x - q.x);
                    float d = Side(a, b), e = Side(b, c), f = Side(c, a); if (d >= 0 && e >= 0 && f >= 0 || d <= 0 && e <= 0 && f <= 0) ink[x, y] = true;
                }
            }
            return ink;
        }
        /// <summary>All points within a distance of the ink.</summary>
        private static bool[,] Grown(bool[,] ink, float by)
        {
            var grown = new bool[Wide, High]; int r = Mathf.FloorToInt(by / GridStep);
            var near = new List<Vector2Int>(); for (int x = -r; x <= r; x++) for (int y = -r; y <= r; y++) if (new Vector2(x, y).magnitude * GridStep <= by) near.Add(new Vector2Int(x, y));
            for (int x = 0; x < Wide; x++) for (int y = 0; y < High; y++)
                if (ink[x, y]) foreach (var o in near) { int px = x + o.x, py = y + o.y; if (px >= 0 && py >= 0 && px < Wide && py < High) grown[px, py] = true; }
            return grown;
        }
        /// <summary>The radius of the widest circle in each opening a numeral closes in.</summary>
        private static List<float> Holes(bool[,] ink)
        {
            const int w = Wide, h = High;
            var seen = new bool[w, h]; var result = new List<float>(); var solid = new List<Vector2Int>();
            for (int x = 0; x < w; x++) for (int y = 0; y < h; y++) if (ink[x, y]) solid.Add(new Vector2Int(x, y));
            for (int x = 0; x < w; x++) for (int y = 0; y < h; y++)
            {
                if (ink[x, y] || seen[x, y]) continue;
                var part = new List<Vector2Int>(); var open = new Stack<Vector2Int>(); open.Push(new Vector2Int(x, y)); seen[x, y] = true; bool outside = false;
                while (open.Count > 0)
                {
                    var p = open.Pop(); part.Add(p);
                    foreach (var q in new[] { p + Vector2Int.up, p + Vector2Int.down, p + Vector2Int.left, p + Vector2Int.right })
                    {
                        if (q.x < 0 || q.y < 0 || q.x >= w || q.y >= h) { outside = true; continue; }
                        if (!ink[q.x, q.y] && !seen[q.x, q.y]) { seen[q.x, q.y] = true; open.Push(q); }
                    }
                }
                // Single cells between two triangles are the grid's, not the numeral's.
                if (!outside && part.Count > 20) result.Add(GridStep * part.Max(p => solid.Min(q => Vector2.Distance(p, q))));
            }
            return result;
        }

        private static Vector3[] Vertices(Mesh mesh)
        {
            // The body is not readable at run time; the Editor can still look.
            using (var data = MeshUtility.AcquireReadOnlyMeshData(mesh))
            using (var vertices = new Unity.Collections.NativeArray<Vector3>(data[0].vertexCount, Unity.Collections.Allocator.Temp))
            { data[0].GetVertices(vertices); return vertices.ToArray(); }
        }

        /// <summary>A numeral in screen terms: x to the right, y up, heights from 0 (foot) to 1 (top).</summary>
        private sealed class Numeral
        {
            private readonly List<Vector2[]> triangles = new List<Vector2[]>();
            private readonly float low, high, left, right;
            public readonly float Front, Reach;
            public float Height => high - low; public float Width => right - left;
            public Numeral(int n)
            {
                var mesh = DieModel117.Eight.numerals[n - 1];
                var v = mesh.vertices.Select(p => DieModel117.NumeralTurn * p).ToArray(); var t = mesh.triangles;
                for (int i = 0; i < t.Length; i += 3) triangles.Add(Enumerable.Range(0, 3).Select(k => new Vector2(-v[t[i + k]].x, v[t[i + k]].y)).ToArray());
                low = v.Min(p => p.y); high = v.Max(p => p.y); left = v.Min(p => -p.x); right = v.Max(p => -p.x); Front = v.Max(p => p.z); Reach = v.Max(p => Mathf.Max(-p.y, .8660254f * Mathf.Abs(p.x) + .5f * p.y));
            }
            private IEnumerable<Vector2> Cuts(float at)
            {
                float y = low + Height * at;
                foreach (var t in triangles)
                {
                    float a = float.PositiveInfinity, b = float.NegativeInfinity;
                    for (int i = 0; i < 3; i++)
                    {
                        var p = t[i]; var q = t[(i + 1) % 3]; if (p.y > y == q.y > y) continue;
                        float x = p.x + (q.x - p.x) * (y - p.y) / (q.y - p.y); a = Mathf.Min(a, x); b = Mathf.Max(b, x);
                    }
                    if (b > a) yield return new Vector2(a, b);
                }
            }
            /// <summary>The middle of the ink at a height, from the middle of the numeral.</summary>
            public float Middle(float at)
            {
                float sum = 0, weight = 0; foreach (var c in Cuts(at)) { sum += (c.x + c.y) * .5f * (c.y - c.x); weight += c.y - c.x; }
                Assert.That(weight, Is.GreaterThan(0)); return sum / weight - (left + right) * .5f;
            }
            public float Span(float at) { var c = Cuts(at).ToArray(); return c.Max(x => x.y) - c.Min(x => x.x); }
        }
    }
}
