using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.PawnRush
{
    public static partial class MiniGamePalaceArt
    {
        // R1217: what closes the joints between a corridor and the mini-game at its end. The corridor's walls stop short of a
        // mini-game's frames (SectionCorridor.FromMiniGame, IntoMiniGame), and those frames are pictures with no back: beside
        // and over the opening one looked past them into the sky or through the room's own walls. Pictures only, behind the
        // corridor's first piers; nothing reaches into the walked width.
        public static void CorridorSeams(Transform root, PawnRushSection before, PawnRushSection after, int style, float length, float from, float to, CorridorKit kit)
        {
            if (kit != null ? kit.Data.open_sky : style == 0) return;       // no roof to look out from under
            if (before != null && before.GetComponent<SectionCourtDock>() != null) CourtGateBack(Group(root, "Seam (court gate)"), kit);
            else if (from > 0f && OwnHall(before)) Collar(Group(root, "Seam (entry)"), from, 1f);
            if (to < length && OwnHall(after)) Collar(Group(root, "Seam (exit)"), to, -1f);
        }

        // A mini-game's own room with a roof on it: the early ones' stand in the open.
        static bool OwnHall(PawnRushSection section)
        {
            var game = section != null ? section.GetComponent<MiniGameSection>() : null;
            return game != null && !Early(game.GameIndex);
        }

        // Every court ends in the same gate (PF_Gatehouse, UG_Royal): jambs at |x| 6 to 4.7 m, a flat arch on them 2.2 m
        // high, its stone up to 0.48 m past the exit. Its back: a wall with the same opening just before the corridor's
        // walls, a band of stone round the arch and the opening's inside from the gate's stone to the wall.
        const float GateJamb = 6.02f, GateSpring = 4.7f, GateRise = 2.22f;
        const float GateStone = .44f, GateWall = .62f, GateBand = .34f;
        static readonly Dictionary<float, Mesh> gateBacks = new Dictionary<float, Mesh>();

        static void CourtGateBack(Transform seam, CorridorKit kit)
        {
            // The corridor's own stone or wood, at the scale its models have it.
            var (file, scale) = kit == null ? (null, 1f)
                : kit.Id == "CR03_HallPorch" ? ("PR_PalaceStone", 1f)
                : kit.Id == "CR06_WarRoom" ? ("PR_Cor_SandStone", .414f)
                : kit.Id == "CR07_Library" ? ("PR_Cor_Walnut", .62f)
                : kit.Id == "CR08_Observatory" ? ("PR_Cor_ObsMarble", .497f) : (null, 1f);
            var skin = file != null ? KitMaterialFile(file) : null;
            var back = new GameObject("Seam gate back", typeof(MeshFilter), typeof(MeshRenderer));
            back.transform.SetParent(seam, false);
            back.GetComponent<MeshFilter>().sharedMesh = GateBack(skin != null ? scale : 1f);
            var picture = back.GetComponent<MeshRenderer>();
            picture.sharedMaterial = skin != null ? skin : Cream;
            picture.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.TwoSided;
        }

        static Mesh GateBack(float scale)
        {
            if (gateBacks.TryGetValue(scale, out var mesh) && mesh != null) return mesh;
            const int Steps = 24;
            const float Side = 6.62f, Foot = -.3f, Head = 8f, Proud = .03f;
            var points = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var corners = new List<int>();
            // Four corners, clockwise as seen from the side it shows; `na` the normal of the first two, `nb` of the others.
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 na, Vector3 nb, System.Func<Vector3, Vector2> uv)
            {
                int k = points.Count;
                points.AddRange(new[] { a, b, c, d });
                normals.AddRange(new[] { na, na, nb, nb });
                foreach (var p in new[] { a, b, c, d }) uvs.Add(uv(p) * scale);
                corners.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
            }
            // The arch from its middle down to its springing on +x, `outside` metres out from the opening.
            Vector3 Arch(int i, float outside, float z)
            {
                float a = Mathf.PI * .5f * (1f - i / (float)Steps);
                return new Vector3((GateJamb + outside) * Mathf.Cos(a), GateSpring + (GateRise + outside) * Mathf.Sin(a), z);
            }
            Vector3 Inward(int i)
            {
                float a = Mathf.PI * .5f * (1f - i / (float)Steps);
                return -new Vector3(Mathf.Cos(a) / GateJamb, Mathf.Sin(a) / GateRise, 0f).normalized;
            }
            Vector3 room = Vector3.forward;                 // it shows to the corridor (+z), whose left hand is +x
            Vector2 Wall(Vector3 p) => new Vector2(-p.x, p.y);
            const float Front = GateWall + Proud;
            for (int side = 1; side >= -1; side -= 2)
            {
                Vector3 At(Vector3 p) => new Vector3(side * p.x, p.y, p.z);
                void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 na, Vector3 nb, System.Func<Vector3, Vector2> uv)
                {
                    if (side > 0) Quad(a, b, c, d, na, nb, uv);
                    else Quad(At(b), At(a), At(d), At(c), At(na), At(nb), uv);
                }
                // The wall beside the opening and over it.
                Face(new Vector3(Side, Foot, GateWall), new Vector3(Side, Head, GateWall), new Vector3(GateJamb, Head, GateWall), new Vector3(GateJamb, Foot, GateWall), room, room, Wall);
                for (int i = 0; i < Steps; i++)
                {
                    Vector3 p = Arch(i, 0f, GateWall), q = Arch(i + 1, 0f, GateWall);
                    Face(q, new Vector3(q.x, Head, GateWall), new Vector3(p.x, Head, GateWall), p, room, room, Wall);
                }
                // The band round the arch, and its outer edge.
                for (int i = 0; i < Steps; i++)
                {
                    Vector3 p = Arch(i, 0f, Front), q = Arch(i + 1, 0f, Front), pp = Arch(i, GateBand, Front), qq = Arch(i + 1, GateBand, Front);
                    Face(q, qq, pp, p, room, room, Wall);
                    Vector3 pb = Arch(i, GateBand, GateWall), qb = Arch(i + 1, GateBand, GateWall);
                    Face(qq, qb, pb, pp, -Inward(i + 1), -Inward(i), v => new Vector2(-v.x, v.y + v.z));
                }
                // The opening's inside, from the gate's stone to the band.
                Vector2 Inside(Vector3 v) => new Vector2(v.z, v.y);
                Vector3 left = Vector3.left;
                Face(new Vector3(GateJamb, Foot, Front), new Vector3(GateJamb, GateSpring, Front), new Vector3(GateJamb, GateSpring, GateStone), new Vector3(GateJamb, Foot, GateStone), left, left, Inside);
                for (int i = 0; i < Steps; i++)
                {
                    Vector3 p = Arch(i, 0f, GateStone), q = Arch(i + 1, 0f, GateStone), pp = Arch(i, 0f, Front), qq = Arch(i + 1, 0f, Front);
                    Face(q, qq, pp, p, Inward(i + 1), Inward(i), v => new Vector2(-v.x, v.z));
                }
            }
            mesh = new Mesh { name = "PR_MG_CourtGateBack" };
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(corners, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            gateBacks[scale] = mesh;
            return mesh;
        }

        // A mini-game's own hall opens up to 7 m to either side and 10.9 m high at its ends, the corridor's end wall 6.6 and
        // 10.5: stone round it. `inward` +1 at the corridor's entry, -1 at its exit.
        static void Collar(Transform seam, float end, float inward)
        {
            float z = end + inward * .14f;                  // 2 cm before the end wall's face, clear of the cornice's
            foreach (float side in new[] { -1f, 1f })
                Box(seam, "Seam wing", new Vector3(side * 7.25f, 5.8f, z), new Vector3(1.3f, 12.4f, .32f), Marble);
            Box(seam, "Seam head", new Vector3(0f, 11.25f, z), new Vector3(13.2f, 1.5f, .32f), Marble);
        }
    }
}
