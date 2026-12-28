using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.PawnRush
{
    public static partial class Course01v4Builder
    {
        // R1177 (the user, 12-24: "그리고 천장이 없어. 대계단은 실내 공간인데 하늘이 뻥 뚫려있어. 모델링 된 것과 주변 환경들에
        // 맞춰서 천장도 지어줘."): the hall's ceiling from StairHallVault's numbers, in the walls' own limestone and gold:
        // barrels over the porch, the foyer and the nave, a skin behind the dome's lattice, vaults over the balcony and the
        // gallery out to the exit arch. Put on when the hall wakes (a prefab cannot hold the meshes), over whatever the
        // prefab was baked with, so the prefab needs no new bake.
        //  - It casts no shadow: the sun, the lattice's pattern on the landing and every light sized for the open hall stay
        //    as they were (GfxMapPlans), and the skylights and windows say where that light comes from.
        //  - The solid parts have mesh colliders that face into the hall (the eagles plan their way under them).
        const string CeilingName = "Hall ceiling (R1177)";
        static Material ceilingWeb, ceilingGlass, wreckCrystal;

        public static void GrandStairHallCeiling(GrandStairHall hall)
        {
            var content = hall != null ? hall.transform.Find(GrandStairHall.ContentName) : null;
            if (content == null || content.Find(CeilingName) != null) return;
            var root = new GameObject(CeilingName).transform;
            root.SetParent(content, false);
            int triangles = 0;
            foreach (var part in StairHallVault.Ceiling()) triangles += Lay(root, part, true, false).triangles.Length / 3;
            // The gallery's sides: one broad block each, from the rails out (the windows are pictures).
            for (int side = -1; side <= 1; side += 2)
            {
                var block = new GameObject("Hall gallery side " + (side < 0 ? "W" : "E")).AddComponent<BoxCollider>();
                block.transform.SetParent(root, false);
                block.center = new Vector3(side * 6.9f, 16f, ((float)StairHallVault.GateNorth + (float)StairHallVault.RunNorth) * .5f);
                block.size = new Vector3(1.2f, 17f, (float)(StairHallVault.RunNorth - StairHallVault.GateNorth));
                block.gameObject.AddComponent<NoClimbSurface>();
            }
            Debug.Log("[대계단 홀] 천장: 조각 " + root.childCount + "개, 삼각형 " + triangles + "개");
        }

        // One part as an object: its mesh, its material, a collider for a solid one.
        static Mesh Lay(Transform parent, StairHallVault.Part part, bool collide, bool shadow)
        {
            var points = new Vector3[part.Points.Count];
            var normals = new Vector3[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                var p = part.Points[i];
                var n = part.Normals[i];
                points[i] = new Vector3((float)p.X, (float)p.Y, (float)p.Z);
                normals[i] = new Vector3((float)n.X, (float)n.Y, (float)n.Z);
            }
            var mesh = new Mesh { name = part.Name };
            if (points.Length > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = points;
            mesh.normals = normals;
            mesh.triangles = part.Triangles.ToArray();
            mesh.RecalculateBounds();
            var go = new GameObject(part.Name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = CeilingMaterial(part.Kind);
            r.shadowCastingMode = shadow ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            if (collide && part.Solid)
            {
                go.AddComponent<MeshCollider>().sharedMesh = mesh;
                go.AddComponent<NoClimbSurface>();
            }
            return mesh;
        }

        static Material CeilingMaterial(StairHallVault.Kind kind)
        {
            var stone = PalaceMaterial("Palace_Stone");
            switch (kind)
            {
                case StairHallVault.Kind.Gold: return PalaceMaterial("Palace_Gold");
                case StairHallVault.Kind.Silver: return MatteSilver();
                case StairHallVault.Kind.Glass:
                    if (ceilingGlass == null)
                    {
                        // Milky panes, lit by the day outside; under the bloom's threshold, so they do not flare.
                        ceilingGlass = LitMaterials.NewLit(new Color(.86f, .93f, 1f), .35f);
                        ceilingGlass.name = "Hall ceiling pane";
                        LitMaterials.SetEmission(ceilingGlass, new Color(.74f, .84f, .96f) * .85f);
                    }
                    return ceilingGlass;
                case StairHallVault.Kind.Crystal:
                    if (wreckCrystal == null)
                    {
                        // Broken crystal in the podium's shade: unlit from within (the ceiling's panes glow, and as shards
                        // they read as scraps of white paper).
                        wreckCrystal = LitMaterials.NewLit(new Color(.50f, .57f, .64f), .8f);
                        wreckCrystal.name = "Fallen chandelier crystal";
                    }
                    return wreckCrystal;
                case StairHallVault.Kind.Web:
                    if (ceilingWeb == null)
                    {
                        // The skin between the ribs: the same limestone, only its patches a shade deeper (a darker
                        // one read as brown in the hall's own light: nothing under the ceiling is lit by the sun).
                        ceilingWeb = new Material(stone) { name = "Hall ceiling web (limestone, deeper)" };
                        if (ceilingWeb.HasProperty("_BaseColor")) ceilingWeb.SetColor("_BaseColor", new Color(.97f, .91f, .80f));
                        if (ceilingWeb.HasProperty("_ShadeColor")) ceilingWeb.SetColor("_ShadeColor", new Color(.88f, .79f, .66f));
                    }
                    return ceilingWeb;
                case StairHallVault.Kind.Stone: return stone;
                default: return RegaliaMaterial(kind);
            }
        }

        // R1177 (the user, 12-24: "대계단의 샹들리에 떨어지는 구간의 왼쪽 공간이 의미가 없어 ... 길도 없는 곳이라 사실상 버려지는
        // 공간이야"): the look of the landing's podium and wall (GrandStairHallBuilder.LandingDetour holds the blocks), a
        // great chandelier that came down on the podium long ago, and the way round on the floor. R1191: the wall is the
        // flower-decked balustrade before the queen's statue (StairHallRegalia.Landing).
        const string WreckModel = "PawnRushGrandStairHall/FallingChandelier";

        public static void GrandStairHallLanding(GrandStairHall hall)
        {
            var content = hall != null ? hall.transform.Find(GrandStairHall.ContentName) : null;
            var blocks = content != null ? content.Find(GrandStairHallBuilder.DetourName) : null;
            if (blocks == null || blocks.Find("Landing parapet") != null) return;
            foreach (var r in blocks.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            TwoLevels(blocks, "Landing parapet", StairHallRegalia.Landing, 22f);
            foreach (var part in StairHallRegalia.Inlay()) Lay(blocks, part, false, false);
            foreach (var part in StairHallVault.Rubble()) Lay(blocks, part, false, true);
            Wreck(blocks);
            // The grand stair's lantern on the podium's corner stood an arm's length over the flowers and burnt them white:
            // its light comes from higher up there, and dimmer.
            double[] p = StairHallVault.Podium;
            foreach (var light in hall.GetComponentsInChildren<Light>(true))
            {
                var at = content.InverseTransformPoint(light.transform.position);
                if (light.name != "Lantern light" || at.y < StairHallVault.LandingFloor || at.x < p[0] - .7 || at.x > p[1] + .7 || at.z < p[2] - .7 || at.z > p[3] + .7) continue;
                light.transform.position += content.up;
                light.intensity *= .4f;
            }
        }

        static void Wreck(Transform parent)
        {
            var model = Resources.Load<GameObject>(WreckModel);
            if (model == null) return;
            double[] p = StairHallVault.Podium;
            var pivot = new GameObject("Fallen chandelier (podium)").transform;
            pivot.SetParent(parent, false);
            var view = Object.Instantiate(model, pivot, false);
            var drawn = new List<Renderer>();
            foreach (var r in view.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name == "Chain") { r.gameObject.SetActive(false); continue; }
                var slots = r.sharedMaterials;
                for (int i = 0; i < slots.Length; i++) slots[i] = ChandelierRain.FallingMaterial(slots[i] != null ? slots[i].name : "") ?? HallClay;
                r.sharedMaterials = slots;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;   // without it the wreck seemed to float
                drawn.Add(r);
            }
            foreach (var c in view.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            if (drawn.Count == 0) return;
            // Lying on its side: its rim and its crown both down (of all tilts the one that touches over the widest ground),
            // the lowest arms a hand deep in the podium's top, its middle over the podium's.
            pivot.localScale = Vector3.one * 1.15f;
            pivot.localRotation = Quaternion.Euler(0f, 40f, 0f) * Quaternion.Euler(112f, 0f, 0f);
            var box = drawn[0].bounds;
            foreach (var r in drawn) box.Encapsulate(r.bounds);
            var rest = parent.InverseTransformPoint(new Vector3(box.center.x, box.min.y, box.center.z));
            pivot.localPosition += new Vector3((float)(p[0] + p[1]) * .5f, (float)(StairHallVault.LandingFloor + StairHallVault.ParapetHeight) - .3f, (float)(p[2] + p[3]) * .5f) - rest;
            // Its 129 parts are drawn only from the stair's upper half and nearer.
            var lod = pivot.gameObject.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(.08f, drawn.ToArray()) });
            lod.RecalculateBounds();
        }
    }
}
