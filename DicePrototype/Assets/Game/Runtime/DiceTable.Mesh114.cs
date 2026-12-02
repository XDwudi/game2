using System.Collections.Generic;
using UnityEngine;

namespace DiceCraft
{
    public sealed partial class DiceTable
    {
        private static Mesh MakeFace114(int pip, bool gold, int weightMarks)
        {
            var vertices = new List<Vector3>();
            var colors = new List<Color>();
            var normals = new List<Vector3>();
            var indices = new List<int>();
            const int sides = 24;
            // A vertex colour is a linear shader input. Decode the authored sRGB ink on plated
            // theme faces; the default keeps the colour response signed at CP1.
            Color lipInk = UiKit.Ink;
            if (gold && ThemeRegistry.Current != null && !ThemeRegistry.Current.IsDefault
                && QualitySettings.activeColorSpace == ColorSpace.Linear) lipInk = lipInk.linear;
            int Vertex(float x, float y, float z, Color color, Vector3 normal)
            {
                int i = vertices.Count;
                vertices.Add(new Vector3(x, y, z)); colors.Add(color); normals.Add(normal);
                return i;
            }
            void Triangle(int a, int b, int c)
            {
                indices.Add(a); indices.Add(b); indices.Add(c);
            }
            int Ring(Vector2 center, Vector2 radius, float z, Color color, bool sloping)
            {
                int first = vertices.Count;
                for (int i = 0; i < sides; i++)
                {
                    float angle = i * (2f * Mathf.PI / sides);
                    var radial = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    var n = sloping ? new Vector3(-.573576f * radial.x, -.573576f * radial.y, .819152f) : Vector3.forward;
                    var pos = center + radial * radius;
                    Vertex(pos.x, pos.y, z, color, n);
                }
                return first;
            }
            void Annulus(int outer, int inner)
            {
                for (int i = 0; i < sides; i++)
                {
                    int j = (i + 1) % sides;
                    Triangle(outer+i, outer+j, inner+i);
                    Triangle(outer+j, inner+j, inner+i);
                }
            }
            void Disk(Vector2 pos, Vector2 radius, float z, Color color)
            {
                int center = Vertex(pos.x, pos.y, z, color, Vector3.forward);
                int ring = Ring(pos, radius, z, color, false);
                for (int i = 0; i < sides; i++) Triangle(center, ring+i, ring+(i+1)%sides);
            }
            void Pip(float x, float y)
            {
                var pos = new Vector2(x, y);
                var lip = gold ? lipInk : UiKit.Paper;
                int outer = Ring(pos, Vector2.one*.083f, .0028f, lip, false);
                int inner = Ring(pos, Vector2.one*.075f, .0028f, lip, false);
                Annulus(outer, inner);
                var tint = new Color(.68f,.68f,.68f);
                // Bottom fan and inward-facing 35 degree normals form a shallow enamel well.
                int upper = Ring(pos, Vector2.one*.075f, .003f, tint, true);
                int lower = Ring(pos, Vector2.one*.056f, .0013f, tint, true);
                Annulus(upper, lower);
                Disk(pos, Vector2.one*.056f, .0013f, tint);
                Disk(pos+new Vector2(.017f,-.018f), new Vector2(.011f,.007f), .0018f, new Color(.96f,.985f,1f));
            }
            if (pip % 2 == 1) Pip(0,0);
            if (pip >= 2) { Pip(-.22f,.22f); Pip(.22f,-.22f); }
            if (pip >= 4) { Pip(.22f,.22f); Pip(-.22f,-.22f); }
            if (pip == 6) { Pip(-.22f,0); Pip(.22f,0); }
            for (int i=0;i<weightMarks;i++)
            {
                // FaceToCamera073 turns the outward +Z normal toward the viewer. In that pose
                // face-local -X projects right; keep the strip below the lowest pip rim.
                float x=-.335f+i*.045f;
                int a=Vertex(x-.019f,-.346f,.002f,UiKit.Ink,Vector3.forward);
                int b=Vertex(x+.019f,-.346f,.002f,UiKit.Ink,Vector3.forward);
                int c=Vertex(x,-.311f,.002f,UiKit.Ink,Vector3.forward);
                Triangle(a,b,c);
            }
            var mesh = new Mesh();
            mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetColors(colors);
            mesh.SetTriangles(indices,0); mesh.RecalculateBounds();
            return mesh;
        }
    }
}
