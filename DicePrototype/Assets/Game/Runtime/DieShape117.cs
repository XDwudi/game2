using System;
using DiceCraft.Core;
using UnityEngine;

namespace DiceCraft
{
    /// <summary>
    /// V1.1.7 (A2): how one kind of die stands in space: where its faces are, which way the top of each face points, and how
    /// high its centre lies over the table. Which kind a die is comes from the rules (<see cref="GameConfig.KindOf"/>);
    /// a shape only answers for the kind it is asked for.
    /// </summary>
    public sealed class DieShape117
    {
        /// <summary>Distance of a face marker from the centre of a die of size 1 (0.002 above the face).</summary>
        public const float FaceDistance = .502f;
        // The rounded octahedron of ArtSource/Art117/Dice: flat faces 0.5 from the centre, edges rounded with radius 0.09. It is
        // an octahedron whose corners lie 0.710141 out on the axes, grown by that radius.
        public const float OctahedronBevel = .09f, OctahedronCore = .7101408f;
        private const float S = .57735027f, A = .40824829f, B = .81649658f;
        /// <summary>How a face of the octahedron is turned to the viewer. Its faces are 70.5 degrees apart, not 90, so at the
        /// angles of a cube (-27, 33) a neighbour, its numeral lying on its side, would look at the viewer more directly than the
        /// chosen face. Tilted back to the light instead, as a die lies on the table: chosen face .89, the next one .60.</summary>
        public const float ViewerPitch = 20f, ViewerYaw = 18f;

        public readonly string KindId;
        /// <summary>Outward normals of the faces in face id order.</summary>
        public readonly Vector3[] Normals;
        /// <summary>The direction from the bottom to the top of what is printed on each face; null for a die whose faces have
        /// no top (pips read the same from every side).</summary>
        public readonly Vector3[] Ups;
        public int FaceCount => Normals.Length;
        /// <summary>The highest number that can be drawn on a face of this kind (six pips, the numerals 1 to 8).</summary>
        public int HighestPrint => Octahedral ? 8 : 6;
        /// <summary>The most faces a die of any kind has.</summary>
        public const int MostFaces = 8;
        /// <summary>The name of the scene object that carries a face: Face_ and the face id.</summary>
        public string FaceObjectName(int face) => (Octahedral ? "Face_E" : "Face_F") + (face + 1).ToString("00");
        public bool Octahedral => Ups != null;

        private DieShape117(string kindId, Vector3[] normals, Vector3[] ups) { KindId = kindId; Normals = normals; Ups = ups; }

        public static readonly DieShape117 Six = new DieShape117(GameConfig.SixSidedKindId, DiceTable.Normals, null);
        /// <summary>Faces E01-E08 as face_map_d8.json records them (unityNormal, unityUp); V117D8GeometryTests compares the two.</summary>
        public static readonly DieShape117 Eight = new DieShape117(GameConfig.EightSidedKindId,
            new[]
            {
                new Vector3(S, S, S), new Vector3(S, -S, S), new Vector3(-S, S, S), new Vector3(-S, -S, S),
                new Vector3(S, S, -S), new Vector3(S, -S, -S), new Vector3(-S, S, -S), new Vector3(-S, -S, -S)
            },
            new[]
            {
                new Vector3(-A, B, -A), new Vector3(-A, -B, -A), new Vector3(A, B, -A), new Vector3(A, -B, -A),
                new Vector3(-A, B, A), new Vector3(-A, -B, A), new Vector3(A, B, A), new Vector3(A, -B, A)
            });

        public static DieShape117 Of(DieKindDefinition kind)
        {
            if (kind == null) throw new ArgumentNullException(nameof(kind));
            if (kind.id == Six.KindId) return Six;
            if (kind.id == Eight.KindId) return Eight;
            throw new NotSupportedException("No model for die kind " + kind.id);
        }

        /// <summary>The frame of a face: +Z out of the die, +Y to the top of what is printed on it.</summary>
        public Quaternion FaceFrame(int face) => Ups == null
            ? Quaternion.FromToRotation(Vector3.forward, Normals[face])
            : Quaternion.LookRotation(Normals[face], Ups[face]);

        /// <summary>The pose that turns a face to <paramref name="direction"/>. A printed numeral stands upright along
        /// <paramref name="up"/>; pips take the shortest turn, as they always did.</summary>
        public Quaternion Facing(int face, Vector3 direction, Vector3 up) => Ups == null
            ? Quaternion.FromToRotation(Normals[face], direction)
            : Quaternion.LookRotation(direction, up) * Quaternion.Inverse(FaceFrame(face));

        /// <summary>The face that points most directly along <paramref name="direction"/> in this pose.</summary>
        public int FacingFace(Quaternion pose, Vector3 direction)
        {
            int best = 0; float bestDot = float.NegativeInfinity;
            for (int f = 0; f < Normals.Length; f++)
            {
                float dot = Vector3.Dot(pose * Normals[f], direction);
                if (dot > bestDot) { bestDot = dot; best = f; }
            }
            return best;
        }

        /// <summary>How far the rounded octahedron of size 1 reaches from its centre along a unit direction of its own space.</summary>
        public static float OctahedronReach(Vector3 local) =>
            OctahedronCore * Mathf.Max(Mathf.Abs(local.x), Mathf.Max(Mathf.Abs(local.y), Mathf.Abs(local.z))) + OctahedronBevel;
    }
}
