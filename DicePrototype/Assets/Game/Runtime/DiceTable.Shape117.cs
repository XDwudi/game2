using System;
using System.Collections.Generic;
using DiceCraft.Core;
using UnityEngine;

namespace DiceCraft
{
    // V1.1.7 (A2): dice of more than one kind on one table. A die drawn here has one shape for as long as it is drawn; a die
    // whose kind changes (a copy of a die of the other kind) is given a new model in the same Display call.
    public sealed partial class DiceTable
    {
        /// <summary>The rules that say which kind a die is. A table without them (built alone in a test) draws six-sided dice.</summary>
        public GameConfig Rules117 { get; set; }

        private const int HighestNumeral117 = 8;
        private readonly Mesh[] numeralMeshes117 = new Mesh[HighestNumeral117 * 2 * 3 * 5];
        private readonly Stack<Visual> spareOctahedra117 = new Stack<Visual>(33);
        private static readonly int Octahedron117 = Shader.PropertyToID("_Octahedron117");
        private static readonly int Finishes117 = Shader.PropertyToID("_FaceFlags117");

        public DieShape117 ShapeOf117(DieInstance die) =>
            Rules117 == null || die?.faces == null || die.faces.Length == 0 ? DieShape117.Six : DieShape117.Of(Rules117.KindOfFace(die.faces[0].faceId));
        /// <summary>The shape of a die as it is drawn now, or null when it is not on this table.</summary>
        public DieShape117 DrawnShape117(string id) => id != null && visuals.TryGetValue(id, out Visual v) ? v.shape : null;

        private Stack<Visual> SparesOf117(DieShape117 shape) => shape.Octahedral ? spareOctahedra117 : spareVisuals;
        private void Retire117(string id, Visual v)
        {
            visuals.Remove(id);
            v.root.SetActive(false);
            v.hasDisplayed = false; v.rolling = false; v.layoutMoving = false; v.root.name = "PooledDie";
            var spares = SparesOf117(v.shape);
            if (spares.Count < 33) spares.Push(v); else Destroy(v.root);
        }

        /// <summary>The way on the table that leads to the top of the screen.</summary>
        private Vector3 TableAway117
        {
            get
            {
                Vector3 away = Vector3.ProjectOnPlane(viewCamera.transform.up, Vector3.up);
                return away.sqrMagnitude > .0001f ? away.normalized : Vector3.forward;
            }
        }
        /// <summary>The pose of a die lying on the table with this face up, turned by a small angle.</summary>
        public Quaternion RestingPose117(DieInstance die, int face, float yawDegrees) => RestingPose117(ShapeOf117(die), face, yawDegrees);
        private Quaternion RestingPose117(DieShape117 shape, int face, float yawDegrees) =>
            Quaternion.AngleAxis(yawDegrees, Vector3.up) * shape.Facing(face, Vector3.up, TableAway117);
        /// <summary>The pose that shows a face straight to the viewer, a printed numeral upright on the screen.</summary>
        public Quaternion FaceStraightToCamera117(DieInstance die, int face) =>
            ShapeOf117(die).Facing(face, -viewCamera.transform.forward, viewCamera.transform.up);
        /// <summary>The face a die in this pose turns to the viewer.</summary>
        public int FacingFace117(DieInstance die, Quaternion pose) => ShapeOf117(die).FacingFace(pose, -viewCamera.transform.forward);

        private static float SupportHeight117(DieShape117 shape, Quaternion rotation, float size, float bevel) => shape.Octahedral
            ? size * DieShape117.OctahedronReach(Quaternion.Inverse(rotation) * Vector3.up)
            : SupportHeight114(rotation, size, bevel);

        /// <summary>The roll clips lift a die as far as the corners of a cube need. The corners of an octahedron reach a little
        /// further out: when one swings under the die, it rolls over that corner instead of through the felt.</summary>
        private void KeepAboveFelt117(Visual v)
        {
            float reach = v.pivot.lossyScale.x * DieShape117.OctahedronReach(Quaternion.Inverse(v.pivot.rotation) * Vector3.up);
            float sunk = FeltHeight114 + reach - v.pivot.position.y;
            if (sunk > 0) v.rollPivot.position += Vector3.up * sunk;
        }

        /// <summary>The screen rectangle of an eight-sided body in this pose, exact (the outline of the rounded solid, not of a
        /// box around it).</summary>
        public static void OctahedronScreenBounds117(Camera camera, Vector3 centre, Quaternion rotation, float size, out Vector2 low, out Vector2 high)
        {
            var eye = camera.transform; Quaternion inverse = Quaternion.Inverse(rotation);
            Vector3 middle = camera.WorldToScreenPoint(centre);
            Vector3 right = camera.WorldToScreenPoint(centre + eye.right * (size * DieShape117.OctahedronReach(inverse * eye.right)));
            Vector3 top = camera.WorldToScreenPoint(centre + eye.up * (size * DieShape117.OctahedronReach(inverse * eye.up)));
            var half = new Vector2(Mathf.Abs(right.x - middle.x), Mathf.Abs(top.y - middle.y));
            low = (Vector2)middle - half; high = (Vector2)middle + half;
        }
        /// <summary>The screen rectangle of an eight-sided die as it stands now; false for any other die (its box is the body).</summary>
        public bool TryOctahedronScreenBounds117(string id, out Vector2 low, out Vector2 high)
        {
            low = high = Vector2.zero;
            if (id == null || viewCamera == null || !visuals.TryGetValue(id, out Visual v) || !v.shape.Octahedral || v.pivot == null) return false;
            OctahedronScreenBounds117(viewCamera, v.pivot.position, v.pivot.rotation, v.pivot.lossyScale.x, out low, out high);
            return true;
        }

        /// <summary>The face of a solid bounded by its faces' planes (0.5 from the centre) that a local ray enters.</summary>
        private static bool PickFace117(DieShape117 shape, Vector3 origin, Vector3 direction, out int face)
        {
            face = -1; float enter = float.NegativeInfinity, exit = float.PositiveInfinity;
            for (int f = 0; f < shape.FaceCount; f++)
            {
                float along = Vector3.Dot(shape.Normals[f], direction), gap = .5f - Vector3.Dot(shape.Normals[f], origin);
                if (Mathf.Abs(along) < 1e-7f) { if (gap < 0) return false; continue; }
                float t = gap / along;
                if (along < 0) { if (t > enter) { enter = t; face = f; } }
                else exit = Mathf.Min(exit, t);
            }
            return face >= 0 && enter <= exit;
        }

        /// <summary>
        /// One face of an eight-sided die: the modelled numeral in the enamel of the pips (the well takes the face's red or
        /// blue; the lip is paper, or ink on a gold face), and the small triangles of a weighted face in the lower right corner.
        /// </summary>
        private static Mesh MakeNumeral117(int number, bool gold, int weightMarks)
        {
            var source = DieModel117.Eight.numerals[number - 1];
            var vertices = new List<Vector3>(); source.GetVertices(vertices);
            var normals = new List<Vector3>(); source.GetNormals(normals);
            var colors = new List<Color>(); source.GetColors(colors);
            var indices = new List<int>(source.GetTriangles(0));
            Color lip = gold ? LipInk117() : UiKit.Paper, well = new Color(.68f, .68f, .68f);
            for (int i = 0; i < vertices.Count; i++)
            {
                vertices[i] = DieModel117.NumeralTurn * vertices[i];
                normals[i] = DieModel117.NumeralTurn * normals[i];
                colors[i] = colors[i].r > .84f ? lip : well;
            }
            for (int i = 0; i < weightMarks; i++)
            {
                // In the face's own frame -X is the right of the numeral (see DiceTable.Mesh114).
                float x = -.36f + i * .045f; int at = vertices.Count;
                vertices.Add(new Vector3(x - .019f, -.262f, .002f)); vertices.Add(new Vector3(x + .019f, -.262f, .002f)); vertices.Add(new Vector3(x, -.227f, .002f));
                for (int k = 0; k < 3; k++) { normals.Add(Vector3.forward); colors.Add(UiKit.Ink); indices.Add(at + k); }
            }
            var mesh = new Mesh();
            mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetColors(colors);
            mesh.SetTriangles(indices, 0); mesh.RecalculateBounds();
            return mesh;
        }
        // The lip on gold: the same ink, read the same way, as around the pips of a gold face (MakeFace114).
        private static Color LipInk117() => ThemeRegistry.Current != null && !ThemeRegistry.Current.IsDefault
            && QualitySettings.activeColorSpace == ColorSpace.Linear ? UiKit.Ink.linear : UiKit.Ink;
    }
}
