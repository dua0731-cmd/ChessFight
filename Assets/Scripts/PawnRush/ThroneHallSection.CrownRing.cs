using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.PawnRush
{
    // R1236 (the 12-29 test film: the crown platform before the throne broken into black and white shards): in TH_Stair.fbx the
    // platform's gold ring (SM_StairGold, inner 2.0 m, outer 2.3 m, 3 cm high) is inside out. Its top faces down, so it is not
    // drawn, and the disc under it faces up at exactly the height of the marble: the two fight for every pixel. The bake took it
    // for a lid as well: the disc is black, and so are the corners of the marble slabs under it. Put right here on copies of the two
    // meshes (the file must be readable): the ring's triangles left out, the slabs' corners given the light of the marble round
    // them, and a ring of our own in the hall's gold. A file exported anew with a good ring is left as it is.
    public partial class ThroneHallSection
    {
        const float RingInner = 2f, RingOuter = 2.3f, RingTop = Top + .032f, RingFoot = Top - .01f;
        static Mesh goldMended, marbleMended, ringMesh;

        static void CrownRing(Transform root, Transform art)
        {
            MeshFilter gold = null, marble = null;
            foreach (var f in art.GetComponentsInChildren<MeshFilter>(true))
                if (f.name == "SM_StairGold") gold = f;
                else if (f.name == "SM_Stair") marble = f;
            if (gold == null || marble == null || gold.sharedMesh == null || marble.sharedMesh == null) return;
            if (goldMended == null || marbleMended == null || ringMesh == null)
            {
                if (!gold.sharedMesh.isReadable || !marble.sharedMesh.isReadable)
                    Debug.LogWarning("[왕좌 계단 홀] TH_Stair.fbx의 메시를 읽을 수 없어 왕관 발판의 금 고리를 고치지 못했습니다 (Read/Write 켜기)");
                else if (WithoutRing(root, gold, out goldMended)) marbleMended = Relit(root, marble, out ringMesh);
            }
            if (goldMended == null || marbleMended == null || ringMesh == null) return;
            gold.sharedMesh = goldMended;
            marble.sharedMesh = marbleMended;
            var r = Piece(root, "Crown platform ring", ringMesh, BakedMaterial("MAT_Gold"), ShadowCastingMode.Off);
            r.receiveShadows = true;
            r.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
        }

        // How far from the platform's middle, on the level.
        static float FromMiddle(Vector3 p) => new Vector2(p.x, p.z - ArtZ - CircleZ).magnitude;

        static Vector3[] InRoot(Transform root, MeshFilter f)
        {
            var at = f.sharedMesh.vertices;
            var to = root.worldToLocalMatrix * f.transform.localToWorldMatrix;
            for (int i = 0; i < at.Length; i++) at[i] = to.MultiplyPoint3x4(at[i]);
            return at;
        }

        // The gold without the platform's ring. False when there is none, or its top faces up as it should.
        static bool WithoutRing(Transform root, MeshFilter gold, out Mesh mended)
        {
            mended = null;
            var at = InRoot(root, gold);
            var ring = new bool[at.Length];
            for (int i = 0; i < at.Length; i++) ring[i] = FromMiddle(at[i]) < RingOuter + .03f && Mathf.Abs(at[i].y - Top - .017f) < .025f;
            var copy = Object.Instantiate(gold.sharedMesh);
            copy.name = gold.sharedMesh.name + " (no platform ring)";
            bool any = false;
            for (int s = 0; s < copy.subMeshCount; s++)
            {
                var triangles = copy.GetTriangles(s);
                var kept = new List<int>(triangles.Length);
                for (int i = 0; i + 2 < triangles.Length; i += 3)
                {
                    int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                    if (!ring[a] || !ring[b] || !ring[c]) { kept.Add(a); kept.Add(b); kept.Add(c); continue; }
                    any = true;
                    if (at[a].y > Top + .02f && at[b].y > Top + .02f && at[c].y > Top + .02f && Vector3.Cross(at[b] - at[a], at[c] - at[a]).y > 0f)
                    {
                        Object.DestroyImmediate(copy);
                        return false;
                    }
                }
                copy.SetTriangles(kept, s);
            }
            if (!any)
            {
                Object.DestroyImmediate(copy);
                return false;
            }
            mended = copy;
            return true;
        }

        // The marble with the platform's black corners lit as the slabs round them, and the new ring in the same light.
        static Mesh Relit(Transform root, MeshFilter marble, out Mesh ring)
        {
            var at = InRoot(root, marble);
            var copy = Object.Instantiate(marble.sharedMesh);
            copy.name = marble.sharedMesh.name + " (platform relit)";
            var normals = copy.normals;
            var toRoot = root.worldToLocalMatrix * marble.transform.localToWorldMatrix;
            var colours = new List<Color>();
            copy.GetColors(colours);
            var light = new List<Vector2>[4];
            for (int k = 0; k < 4; k++) copy.GetUVs(k + 1, light[k] = new List<Vector2>());
            // the light the marble has round there, and which corners have none
            var black = new List<int>();
            var mean = new Vector2[4];
            var tone = Color.clear;
            int lit = 0;
            for (int i = 0; i < at.Length; i++)
            {
                if (at[i].y < Top - .05f || at[i].y > Top + .05f || FromMiddle(at[i]) > 3f || toRoot.MultiplyVector(normals[i]).normalized.y < .5f) continue;
                if (light[2][i].x < .1f) { black.Add(i); continue; }
                lit++;
                tone += colours[i];
                for (int k = 0; k < 4; k++) mean[k] += light[k][i];
            }
            if (lit > 0)
            {
                tone /= lit;
                for (int k = 0; k < 4; k++) mean[k] /= lit;
                foreach (int i in black)
                {
                    colours[i] = tone;
                    for (int k = 0; k < 4; k++) light[k][i] = mean[k];
                }
                copy.SetColors(colours);
                for (int k = 0; k < 4; k++) copy.SetUVs(k + 1, light[k]);
            }
            ring = Ring(new Color(.79f, .67f, .46f, lit > 0 ? tone.a : .8f), mean);
            return copy;
        }

        static Mesh Ring(Color gold, Vector2[] light)
        {
            const int Sides = 64;
            var corners = new List<Vector3>();
            Vector3 On(int i, float radius, float y)
            {
                float a = i * Mathf.PI * 2f / Sides;
                return new Vector3(Mathf.Cos(a) * radius, y, ArtZ + CircleZ + Mathf.Sin(a) * radius);
            }
            for (int i = 0; i < Sides; i++)
            {
                corners.AddRange(new[] { On(i, RingInner, RingTop), On(i + 1, RingInner, RingTop), On(i + 1, RingOuter, RingTop), On(i, RingOuter, RingTop) });
                corners.AddRange(new[] { On(i, RingOuter, RingFoot), On(i, RingOuter, RingTop), On(i + 1, RingOuter, RingTop), On(i + 1, RingOuter, RingFoot) });
                corners.AddRange(new[] { On(i + 1, RingInner, RingFoot), On(i + 1, RingInner, RingTop), On(i, RingInner, RingTop), On(i, RingInner, RingFoot) });
            }
            var mesh = Quads("Crown platform ring", false, corners.ToArray());
            var colours = new Color[mesh.vertexCount];
            for (int i = 0; i < colours.Length; i++) colours[i] = gold;
            mesh.colors = colours;
            for (int k = 0; k < 4; k++)
            {
                var same = new List<Vector2>(colours.Length);
                for (int i = 0; i < colours.Length; i++) same.Add(light[k]);
                mesh.SetUVs(k + 1, same);
            }
            return mesh;
        }
    }
}
