using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // R1056: one leaf of the royal water garden's lotus stepping path (GardenRelief, beat 3 of the easy way). A big lotus
    // leaf on its stalk rises out of the pond between two of the beat's floors (a landing or a floating drum) and opens
    // half way between their heights; from then on it is a floor, walked on (a flat round collider, Radius).
    //   where it meets the higher floor   it is cut round it: its rim stops against the drum's side or the landing's face
    //                                     (the collider runs on under that floor's top, where nobody can be)
    //   where it lies over the lower one  its rim rests on it (the rim's underside Thick under the leaf's top, the
    //                                     leaf's top 0.125 m over the lower floor)
    // A pink lotus flowers in the water beside it. Timed from the moment the easy way opened, on the obstacle clock, so
    // every PC raises it alike: under the water until RiseFrom, up to its height over RiseSeconds (a bud on a growing
    // stalk), open over OpenSeconds, walked on from OpenAt. Drawn in the garden's own materials (the lotus leaves and
    // flowers of PlatformsSample_v3's old shortcut, platforms_sample_v3.py).
    public sealed class GardenLotusLeaf : MonoBehaviour
    {
        public const float Radius = 1.6f;                     // m: 3.2 m across, the way 2.4 m wide or more over each gap
        public const float Thick = .105f;                     // m from the leaf's top to its rim's underside
        const float Cup = .025f, BossY = -.36f, StalkRadius = .17f;
        const float RiseFrom = .3f, RiseSeconds = 2.4f, OpenSeconds = .8f;
        public const float OpenAt = RiseFrom + RiseSeconds + OpenSeconds;   // s after the way opened: walked on from here

        double from;
        Vector2 at, bloomAt;
        float top, water, bloomUp;
        Transform leaf, stalk, bloom, bloomStalk;
        Collider pad;

        // A leaf of the path, under `parent` (the section's frame): its middle at `at` (x, z), its top at `top`, the
        // pond's surface at `water`; `clear` moves a point (x, z) out of the higher floor it meets. Its flower stands at
        // `bloomAt`, `bloomUp` over the leaf. `seed` varies its rim.
        public static GardenLotusLeaf Make(Transform parent, string name, Vector2 at, float top, float water,
            Func<Vector2, Vector2> clear, Vector2 bloomAt, float bloomUp, double from, int seed)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var self = go.AddComponent<GardenLotusLeaf>();
            self.from = from;
            self.at = at;
            self.top = top;
            self.water = water;
            self.bloomAt = bloomAt;
            self.bloomUp = bloomUp;

            self.leaf = Drawn(go.transform, "Leaf", LeafMesh(p => clear(p + at) - at, seed),
                GardenRelief.Mat("GC_lily_pad", new Color(.3f, .62f, .22f)), GardenRelief.Mat("GC_leaf_dark", new Color(.18f, .46f, .12f)),
                GardenRelief.Mat("GC_leaf_light", new Color(.45f, .74f, .22f)));
            var stalkMaterial = GardenRelief.Mat("GC_lotus_stalk", new Color(.26f, .52f, .2f));
            self.stalk = Drawn(go.transform, "Stalk", StalkMesh(), stalkMaterial);
            self.bloomStalk = Drawn(go.transform, "Flower stalk", StalkMesh(), stalkMaterial);
            self.bloom = Drawn(go.transform, "Flower", BloomMesh(),
                GardenRelief.Mat("GC_lotus_pink", new Color(1f, .62f, .78f)), GardenRelief.Mat("GC_lotus_white", new Color(1f, .93f, .95f)),
                GardenRelief.Mat("GC_flower_heart", new Color(1f, .74f, .12f)));
            self.bloom.localRotation = Quaternion.Euler(0f, seed * 37f, 0f);

            // What is walked on: the whole round leaf, its top the leaf's, its underside the rim's.
            var padObject = new GameObject("Leaf floor");
            padObject.transform.SetParent(go.transform, false);
            padObject.transform.localPosition = new Vector3(at.x, top, at.y);
            var collider = padObject.AddComponent<MeshCollider>();
            collider.sharedMesh = PadMesh();
            collider.convex = true;
            collider.enabled = false;
            padObject.AddComponent<CourseFloor>();
            padObject.AddComponent<Gameplay.NoClimbSurface>();
            self.pad = collider;
            self.Pose(0f);
            return self;
        }

        void Update()
        {
            float t = (float)(ObstacleClock.Now - from);
            Pose(t);
            if (t < OpenAt) return;
            pad.enabled = true;
            enabled = false;
        }

        // Where everything is `t` seconds after the way opened.
        void Pose(float t)
        {
            float rise = Smooth((t - RiseFrom) / RiseSeconds), open = Smooth((t - RiseFrom - RiseSeconds) / OpenSeconds);
            float y = Mathf.Lerp(water - .6f, top, rise);
            float wide = Mathf.Lerp(.12f, 1f, open), deep = Mathf.Lerp(.55f, 1f, open);
            leaf.localPosition = new Vector3(at.x, y, at.y);
            leaf.localScale = new Vector3(wide, deep, wide);
            // the stalk from under the water to the leaf's boss
            float foot = water - 1.2f, head = y + BossY * deep;
            stalk.localPosition = new Vector3(at.x, foot, at.y);
            stalk.localScale = new Vector3(1f, Mathf.Max(.05f, head - foot), 1f);
            float bloomY = Mathf.Lerp(water - .6f, top + bloomUp, rise);
            bloom.localPosition = new Vector3(bloomAt.x, bloomY, bloomAt.y);
            bloom.localScale = Vector3.one * Mathf.Lerp(.35f, 1f, open);
            bloomStalk.localPosition = new Vector3(bloomAt.x, foot, bloomAt.y);
            bloomStalk.localScale = new Vector3(.27f, Mathf.Max(.05f, bloomY - foot), .27f);
        }

        static float Smooth(float u)
        {
            u = Mathf.Clamp01(u);
            return u * u * (3f - 2f * u);
        }

        static Transform Drawn(Transform parent, string name, Mesh mesh, params Material[] materials)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = materials;
            return go.transform;
        }

        // ------------------------------------------------------------------ the meshes (y up, the leaf's top at 0)
        // Front faces wind clockwise seen from outside (Unity), so a face seen from above runs against the angle.

        const int Rings = 6, Segs = 48, Ribs = 12, RibSteps = 8;

        // The leaf: a shallow cup with a wavy rim (submesh 0, lily pad), the rim's edge and the umbrella of its underside
        // down to the boss its stalk holds (1, dark leaf), twelve ribs over the top (2, light leaf). Every point is moved
        // out of the higher floor by `clear` (the leaf's own frame).
        static Mesh LeafMesh(Func<Vector2, Vector2> clear, int seed)
        {
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var faces = new[] { new List<int>(), new List<int>(), new List<int>() };
            float wob = seed * 1.7f;
            int Add(float x, float y, float z)
            {
                var p = clear(new Vector2(x, z));
                v.Add(new Vector3(p.x, y, p.y));
                uv.Add(new Vector2(p.x, p.y) * .5f);
                return v.Count - 1;
            }
            float Reach(float phi, float f) => Radius * f * (1f + .03f * Mathf.Sin(9f * phi + wob) * f);
            float Lift(float f) => Cup * Mathf.Pow(f, 2.2f);
            void Tri(int sub, int a, int b, int c) { faces[sub].Add(a); faces[sub].Add(b); faces[sub].Add(c); }

            int centre = Add(0f, 0f, 0f);
            var ring = new int[Rings + 1, Segs];
            for (int i = 1; i <= Rings; i++)
            {
                float f = (float)i / Rings;
                for (int j = 0; j < Segs; j++)
                {
                    float phi = 2f * Mathf.PI * j / Segs;
                    float r = Reach(phi, f);
                    ring[i, j] = Add(r * Mathf.Cos(phi), Lift(f), r * Mathf.Sin(phi));
                }
            }
            for (int j = 0; j < Segs; j++)
            {
                int jj = (j + 1) % Segs;
                Tri(0, centre, ring[1, jj], ring[1, j]);
                for (int i = 1; i < Rings; i++)
                {
                    Tri(0, ring[i, j], ring[i, jj], ring[i + 1, jj]);
                    Tri(0, ring[i, j], ring[i + 1, jj], ring[i + 1, j]);
                }
            }
            // The rim's edge, down to its underside, then the underside in to the boss and the boss's foot.
            var under = new int[Segs];
            var boss = new int[Segs];
            for (int j = 0; j < Segs; j++)
            {
                float phi = 2f * Mathf.PI * j / Segs;
                float r = Reach(phi, 1f);
                under[j] = Add(r * Mathf.Cos(phi), -Thick, r * Mathf.Sin(phi));
                boss[j] = Add(.18f * Mathf.Cos(phi), BossY, .18f * Mathf.Sin(phi));
            }
            int foot = Add(0f, BossY - .02f, 0f);
            for (int j = 0; j < Segs; j++)
            {
                int jj = (j + 1) % Segs;
                Tri(1, ring[Rings, j], ring[Rings, jj], under[jj]);
                Tri(1, ring[Rings, j], under[jj], under[j]);
                Tri(1, boss[j], under[jj], boss[jj]);
                Tri(1, boss[j], under[j], under[jj]);
                Tri(1, foot, boss[j], boss[jj]);
            }
            // Ribs: thin strips just over the top from the middle to near the rim.
            for (int k = 0; k < Ribs; k++)
            {
                float phi = 2f * Mathf.PI * (k + .5f) / Ribs;
                var along = new Vector2(Mathf.Cos(phi), Mathf.Sin(phi));
                var side = new Vector2(-along.y, along.x) * .018f;
                int lastL = -1, lastR = -1;
                for (int s = 0; s <= RibSteps; s++)
                {
                    float f = (float)s / RibSteps * .94f;
                    var mid = along * Reach(phi, f);
                    float y = Lift(f) + .006f;
                    float w = s == 0 ? .3f : 1f;
                    int l = Add(mid.x + side.x * w, y, mid.y + side.y * w), r = Add(mid.x - side.x * w, y, mid.y - side.y * w);
                    if (s > 0)
                    {
                        Tri(2, lastL, l, r);
                        Tri(2, lastL, r, lastR);
                    }
                    lastL = l;
                    lastR = r;
                }
            }
            var mesh = new Mesh { name = "Relief lotus leaf " + seed };
            mesh.SetVertices(v);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = 3;
            for (int s = 0; s < 3; s++) mesh.SetTriangles(faces[s], s);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        static Mesh stalkMesh, padMesh, bloomMesh;

        // A stalk 1 m tall (scaled to its length), a little thicker at its foot.
        static Mesh StalkMesh()
        {
            if (stalkMesh != null) return stalkMesh;
            const int n = 12;
            var v = new List<Vector3>();
            var t = new List<int>();
            for (int j = 0; j < n; j++)
            {
                float phi = 2f * Mathf.PI * j / n;
                v.Add(new Vector3(Mathf.Cos(phi) * StalkRadius * 1.2f, 0f, Mathf.Sin(phi) * StalkRadius * 1.2f));
                v.Add(new Vector3(Mathf.Cos(phi) * StalkRadius, 1f, Mathf.Sin(phi) * StalkRadius));
            }
            for (int j = 0; j < n; j++)
            {
                int jj = (j + 1) % n;
                int b0 = 2 * j, t0 = 2 * j + 1, b1 = 2 * jj, t1 = 2 * jj + 1;
                t.Add(t0); t.Add(t1); t.Add(b1);
                t.Add(t0); t.Add(b1); t.Add(b0);
            }
            stalkMesh = new Mesh { name = "Relief lotus stalk" };
            stalkMesh.SetVertices(v);
            stalkMesh.SetTriangles(t, 0);
            stalkMesh.RecalculateNormals();
            stalkMesh.RecalculateBounds();
            return stalkMesh;
        }

        // The floor's collider: a 20-sided disc, its top at 0, its underside the rim's.
        static Mesh PadMesh()
        {
            if (padMesh != null) return padMesh;
            const int n = 20;
            var v = new List<Vector3>();
            var t = new List<int>();
            for (int j = 0; j < n; j++)
            {
                float phi = 2f * Mathf.PI * j / n;
                v.Add(new Vector3(Mathf.Cos(phi) * Radius, 0f, Mathf.Sin(phi) * Radius));
                v.Add(new Vector3(Mathf.Cos(phi) * Radius, -Thick, Mathf.Sin(phi) * Radius));
            }
            for (int j = 1; j + 1 < n; j++)
            {
                t.Add(0); t.Add(2 * (j + 1)); t.Add(2 * j);
                t.Add(1); t.Add(2 * j + 1); t.Add(2 * (j + 1) + 1);
            }
            for (int j = 0; j < n; j++)
            {
                int jj = (j + 1) % n;
                t.Add(2 * j); t.Add(2 * jj); t.Add(2 * jj + 1);
                t.Add(2 * j); t.Add(2 * jj + 1); t.Add(2 * j + 1);
            }
            padMesh = new Mesh { name = "Relief lotus leaf floor" };
            padMesh.SetVertices(v);
            padMesh.SetTriangles(t, 0);
            padMesh.RecalculateNormals();
            padMesh.RecalculateBounds();
            return padMesh;
        }

        // A lotus in flower: an outer ring of eight pink petals (submesh 0), an inner ring of eight white ones (1), each
        // seen from both sides, and a yellow seed head (2). About its foot, 0.38 m petals.
        static Mesh BloomMesh()
        {
            if (bloomMesh != null) return bloomMesh;
            const float Size = .38f;
            var v = new List<Vector3>();
            var faces = new[] { new List<int>(), new List<int>(), new List<int>() };
            var shape = new[] { new Vector2(0f, 0f), new Vector2(.35f, .2f), new Vector2(.8f, .16f), new Vector2(1f, 0f), new Vector2(.8f, -.16f), new Vector2(.35f, -.2f) };
            for (int ring = 0; ring < 2; ring++)
            {
                float lean = (ring == 0 ? 55f : 25f) * Mathf.Deg2Rad, length = ring == 0 ? Size : Size * .8f;
                for (int p = 0; p < 8; p++)
                {
                    float phi = 2f * Mathf.PI * (p + .5f * ring) / 8f;
                    var along = new Vector3(Mathf.Cos(phi) * Mathf.Sin(lean), Mathf.Cos(lean), Mathf.Sin(phi) * Mathf.Sin(lean));
                    var across = new Vector3(-Mathf.Sin(phi), 0f, Mathf.Cos(phi));
                    // two copies of the petal, one for each side, so each keeps its own normal
                    for (int side = 0; side < 2; side++)
                    {
                        int first = v.Count;
                        foreach (var q in shape) v.Add(along * (q.x * length) + across * (q.y * length) + Vector3.up * .02f);
                        for (int i = 1; i + 1 < shape.Length; i++)
                        {
                            if (side == 0) { faces[ring].Add(first); faces[ring].Add(first + i); faces[ring].Add(first + i + 1); }
                            else { faces[ring].Add(first); faces[ring].Add(first + i + 1); faces[ring].Add(first + i); }
                        }
                    }
                }
            }
            // The seed head: a short drum with a rounded top.
            const int n = 12;
            int baseAt = v.Count;
            for (int j = 0; j < n; j++)
            {
                float phi = 2f * Mathf.PI * j / n;
                v.Add(new Vector3(Mathf.Cos(phi) * Size * .22f, 0f, Mathf.Sin(phi) * Size * .22f));
                v.Add(new Vector3(Mathf.Cos(phi) * Size * .2f, Size * .16f, Mathf.Sin(phi) * Size * .2f));
            }
            int apex = v.Count;
            v.Add(new Vector3(0f, Size * .18f, 0f));
            for (int j = 0; j < n; j++)
            {
                int jj = (j + 1) % n;
                int b0 = baseAt + 2 * j, t0 = b0 + 1, b1 = baseAt + 2 * jj, t1 = b1 + 1;
                faces[2].Add(t0); faces[2].Add(t1); faces[2].Add(b1);
                faces[2].Add(t0); faces[2].Add(b1); faces[2].Add(b0);
                faces[2].Add(apex); faces[2].Add(t1); faces[2].Add(t0);
            }
            bloomMesh = new Mesh { name = "Relief lotus flower" };
            bloomMesh.SetVertices(v);
            bloomMesh.subMeshCount = 3;
            for (int s = 0; s < 3; s++) bloomMesh.SetTriangles(faces[s], s);
            bloomMesh.RecalculateNormals();
            bloomMesh.RecalculateBounds();
            return bloomMesh;
        }
    }
}
