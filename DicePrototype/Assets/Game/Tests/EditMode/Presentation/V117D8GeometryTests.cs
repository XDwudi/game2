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
