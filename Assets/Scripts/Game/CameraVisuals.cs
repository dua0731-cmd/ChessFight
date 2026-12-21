using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.Game
{
    // R1127 ⑤ (12-21): the drawn models of a map that carry no collider of their own, for the follow camera's round window
    // (CameraCutaway). On a dressed map the game's colliders are the grey boxes, which stop drawing, and what the player
    // sees is a model laid over them; when a sight line from the camera meets a grey box, the window asks here which drawn
    // models stand at that point - those it can take out of its picture. CameraShells (PawnRush) adds a section's models once
    // its dressing has settled and takes them away with the section. Lookups by a 4 m grid; models over 24 m and models that
    // move (rigged people, devices) are looked at one by one, the moving ones' boxes read again once a frame.
    public static class CameraVisuals
    {
        const float Cell = 4f, Big = 24f, Pad = .1f;

        struct Entry
        {
            public Renderer renderer;
            public Bounds box;
            public Object owner;
        }

        static readonly List<Entry> still = new List<Entry>(), moving = new List<Entry>();
        static readonly List<int> big = new List<int>();
        static readonly Dictionary<long, List<int>> grid = new Dictionary<long, List<int>>();
        static int refreshed = -1;

        public static int Count => still.Count + moving.Count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            still.Clear();
            moving.Clear();
            big.Clear();
            grid.Clear();
            refreshed = -1;
        }

        // A drawn model (`moves`: its box is read again every frame), kept until Remove(owner).
        public static void Add(Renderer renderer, bool moves, Object owner)
        {
            if (renderer == null) return;
            var e = new Entry { renderer = renderer, box = renderer.bounds, owner = owner };
            if (moves) { moving.Add(e); return; }
            still.Add(e);
            Insert(still.Count - 1);
        }

        // Everything `owner` added (and any model destroyed since).
        public static void Remove(Object owner)
        {
            moving.RemoveAll(e => e.owner == owner || e.renderer == null);
            int before = still.Count;
            still.RemoveAll(e => e.owner == owner || e.renderer == null);
            if (still.Count == before) return;
            grid.Clear();
            big.Clear();
            for (int i = 0; i < still.Count; i++) Insert(i);
        }

        // The drawn models whose box (0.1 m wider) holds `p`, into `into` (cleared first).
        public static void At(Vector3 p, List<Renderer> into)
        {
            into.Clear();
            if (Count == 0) return;
            if (refreshed != Time.frameCount)
            {
                refreshed = Time.frameCount;
                for (int i = 0; i < moving.Count; i++)
                {
                    var e = moving[i];
                    if (e.renderer == null) continue;
                    e.box = e.renderer.bounds;
                    moving[i] = e;
                }
            }
            var c = CellOf(p);
            if (grid.TryGetValue(Key(c.x, c.y, c.z), out var list))
                foreach (int i in list) Test(still[i], p, into);
            foreach (int i in big) Test(still[i], p, into);
            foreach (var e in moving) Test(e, p, into);
        }

        static void Test(in Entry e, Vector3 p, List<Renderer> into)
        {
            var box = e.box;
            box.Expand(2f * Pad);
            if (!box.Contains(p) || e.renderer == null || !e.renderer.enabled || !e.renderer.gameObject.activeInHierarchy) return;
            into.Add(e.renderer);
        }

        static void Insert(int i)
        {
            var box = still[i].box;
            var size = box.size;
            if (size.x > Big || size.y > Big || size.z > Big) { big.Add(i); return; }
            box.Expand(2f * Pad);
            Vector3Int lo = CellOf(box.min), hi = CellOf(box.max);
            for (int x = lo.x; x <= hi.x; x++)
                for (int y = lo.y; y <= hi.y; y++)
                    for (int z = lo.z; z <= hi.z; z++)
                    {
                        long key = Key(x, y, z);
                        if (!grid.TryGetValue(key, out var list)) grid[key] = list = new List<int>();
                        list.Add(i);
                    }
        }

        static Vector3Int CellOf(Vector3 p) =>
            new Vector3Int(Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.y / Cell), Mathf.FloorToInt(p.z / Cell));

        static long Key(int x, int y, int z) => ((long)(x & 0x1FFFFF) << 42) | ((long)(y & 0x1FFFFF) << 21) | (long)(z & 0x1FFFFF);
    }
}
