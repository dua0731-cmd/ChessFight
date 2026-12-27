using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // What of the jewel workshop hangs where and covers what (R1123, 2026-12-22; the FBXs are jw_export.py's). The building
    // and everything that stands still is Static, in the builder's frame; a moving device's parts hang on its own grey
    // objects and so follow its clock. Three things the grey box does otherwise than by moving one object are posed here
    // from it (LateUpdate, after the movers'): the claws' chains (as long as the hub is deep: links from the hub up, those
    // past the trolley hidden), their jaws (they turn on their hinge at the hub's edge, by the grey jaw's angle), and the
    // catching frames, gold or dark as their grey bars are painted.
    //
    // Kept grey on purpose: the lights and their ends, the frames' tip lamps, the way's
    // arrows (the user's staging and light stages).
    public sealed partial class RoyalJewelWorkshopDressing
    {
        static readonly Hang[] Building =
        {
            new Hang
            {
                zone = "Static", model = "JW_Hall",
                covers = new[] { "JW entry arch", "JW exit arch" },
                off = new[] { "JW vat floor", "JW polishing liquid", "JW vat rim", "JW west wall", "JW east wall", "JW south wall*", "JW north wall*",
                              RoyalJewelWorkshopBuilder.RoofName },
            },
            new Hang { zone = "Static", model = "JW_Outside", casts = new[] { "" } },
            new Hang
            {
                zone = "Static", model = "JW_Yard", casts = new[] { "bins" },
                covers = new[] { "JW yard (*", "JW entry apron", "JW apron rail", "JW the yard's big grindstone", "JW yard parapet*" },
                off = new[] { "JW dust pit 1 (ground)", "JW dust pit 2 (ground)", "JW dust pit 1 stones (pictures)", "JW dust pit 2 stones (pictures)", "JW raw-stone heap*", "JW yard (pictures)" },
            },
            // what lies in the bins (jw_bins.py, 12-25): drifts of jewel dust, a few groups of stones, the dividers, the glass front
            new Hang { zone = "Static", model = "JW_Gems", casts = new[] { "gems small", "bin dividers" } },
            new Hang
            {
                zone = "Static", model = "JW_Lofts", casts = new[] { "lofts small", "stand tower" },
                covers = new[] { "JW cutting loft*", "JW grinding loft*", "JW polishing loft*", "JW north shelf", "JW crown stand", "JW crown stand (exit landing)",
                                 "JW crown's pedestal", "JW grinding trough*", "JW trough*" },
                off = new[] { "JW loft posts (pictures)", "JW shelf posts (pictures)", "JW crown stand's column", "JW crown cushion" },
            },
            new Hang
            {
                zone = "Static", model = "JW_Machines",
                covers = new[] { "JW sieve shafts (pictures)", "JW claw gantries (pictures)", "JW cart rail", "JW saw housing", "JW cart chain",
                                 "JW grindstone belts (pictures)", "JW grindstone step*" },
            },
            new Hang
            {
                zone = "Static", model = "JW_Lights",
                covers = new[] { "JW jewel", "JW jewel stand", "JW notched pedestal", "JW mirror counterweight", "JW mirror pulley", "JW polishing arm's rod",
                                 "JW polishing arm's axle", "JW light's end hoop", "JW chain-loop hoop", "JW prism stand", "JW prism" },
                off = new[] { "JW jewel plate", "JW light's ring*", "JW mirror rope", "JW mirror counterweight rope", "JW chain (*", "JW chain sprocket", "JW prism ring*",
                              "JW prism branch's channel", "JW catching frame wall",
                              // not `covers`: the map lights (GfxMapLights, ClearGlass) turn a glass piece's shadow off every frame,
                              // which draws a piece that was left to its shadow again - over the model's own mirror
                              "JW mirror glass" },
            },
            // the user's own crown (Tripo, made clean in jw_crown.py, 12-26)
            new Hang { zone = "Static", model = "JW_Crown", off = new[] { "JW the crown (picture)" }, casts = new[] { "crown", "JW_Crown" } },
            new Hang { zone = "Static", model = "JW_Dressing", off = new[] { RoyalJewelWorkshopBuilder.PropName + "*" } },
        };

        static Hang Mover(string model, string on, int index = -1, string under = null, params string[] covers) =>
            new Hang { zone = "Movers", model = model, on = on, index = index, under = under, covers = covers };

        static readonly Hang[] Movers =
        {
            Mover("JW_Sieve", "JW sieve 1-1"), Mover("JW_Sieve", "JW sieve 1-2"), Mover("JW_Sieve", "JW sieve 1-3"), Mover("JW_Sieve", "JW sieve 1-4"),
            Mover("JW_Sieve", "JW sieve 1-5", -1, null, "JW sieve bed", "JW sieve mesh", "JW sieve rope"),
            Mover("JW_SieveChains", "JW sieve 1-1"), Mover("JW_SieveChains", "JW sieve 1-2"), Mover("JW_SieveChains", "JW sieve 1-3"),
            Mover("JW_SieveChains", "JW sieve 1-4"), Mover("JW_SieveChains", "JW sieve 1-5"),
            Mover("JW_SieveStones1", "JW sieve 1-1"), Mover("JW_SieveStones2", "JW sieve 1-2"), Mover("JW_SieveStones3", "JW sieve 1-3"),
            Mover("JW_SieveStones4", "JW sieve 1-4"), Mover("JW_SieveStones5", "JW sieve 1-5"),
            Mover("JW_ClawTrolley", "JW claw trolley", -1, null, "JW claw trolley", "JW claw rope"),
            Mover("JW_ClawHub", "JW claw hub", -1, null, "JW claw hub (box)", "JW claw jaw (*"),
            Mover("JW_SawCart", "JW saw cart 1"), Mover("JW_SawCart", "JW saw cart 2"),
            Mover("JW_SawCart", "JW saw cart 3", -1, null, "JW cart post", "JW cart beam", "JW cart cross beam", "JW raw stone (slung)", "JW stone sling"),
            Mover("JW_SawBlade", "JW round saw 1"), Mover("JW_SawBlade", "JW round saw 2"),
            Mover("JW_SawBlade", "JW round saw 3", -1, null, "JW saw blade", "JW saw tooth"),
            // the row's first five stones lie across the way north, the others across the way west; 3 and 8 run with the pawn
            Mover("JW_Grindstone1", "JW grindstone wheel", 0), Mover("JW_Grindstone1", "JW grindstone wheel", 1), Mover("JW_Grindstone1With", "JW grindstone wheel", 2),
            Mover("JW_Grindstone1", "JW grindstone wheel", 3), Mover("JW_Grindstone1", "JW grindstone wheel", 4), Mover("JW_Grindstone2", "JW grindstone wheel", 5),
            Mover("JW_Grindstone2", "JW grindstone wheel", 6), Mover("JW_Grindstone2With", "JW grindstone wheel", 7), Mover("JW_Grindstone2", "JW grindstone wheel", 8),
            Mover("JW_Grindstone2", "JW grindstone wheel", 9, null, "JW grindstone (stone)", "JW spoke"),
            Mover("JW_Mirror", "JW swinging mirror", -1, null, "JW mirror glass"), Mover("JW_Mirror", "JW fixed mirror", -1, null, "JW mirror back"),
            Mover("JW_PolishArm", "JW polishing arm (swings)", -1, null, "JW polishing arm (swings)"),
            Mover("JW_CatchingFrame1", "JW catching frame 1-1"), Mover("JW_CatchingFrame1", "JW catching frame 1-2"), Mover("JW_CatchingFrame1", "JW catching frame 1-3"),
            Mover("JW_CatchingFrame2", "JW catching frame 2-1"), Mover("JW_CatchingFrame2", "JW catching frame 2-2"),
            Mover("JW_CatchingFrame2", "JW catching frame 2-3", -1, null, "JW catching frame floor", "JW frame post", "JW frame top", "JW frame sill"),
        };

        // ------------------------------------------------------------------ the claws

        const float ChainPiece = .6f, ChainFoot = .3f, ChainTop = RoyalJewelWorkshopTimes.ClawTrolleyY + .1f;
        const int ChainPieces = 11;
        static readonly Vector3 JawHinge = new Vector3(0f, -.18f, .45f);

        sealed class Claw
        {
            public Transform hub;
            public Transform[] chain, jaws, grey;
        }

        readonly List<Claw> claws = new List<Claw>();

        static readonly Action<RoyalJewelWorkshopDressing> ClawParts = d =>
        {
            var chain = Resources.Load<GameObject>(ModelFolder + "Movers/JW_ClawChain");
            var jaw = Resources.Load<GameObject>(ModelFolder + "Movers/JW_ClawJaw");
            if (chain == null || jaw == null) return;
            foreach (var hub in d.FindAll("JW claw hub"))
            {
                var claw = new Claw { hub = hub, chain = new Transform[ChainPieces] };
                for (int i = 0; i < ChainPieces; i++)
                {
                    claw.chain[i] = d.HangOn(hub, chain, Array.Empty<string>()).transform.parent;
                    claw.chain[i].localPosition = Vector3.up * (ChainFoot + ChainPiece * i);
                }
                var grey = new List<Transform>();
                foreach (Transform c in hub) if (c.name == "JW claw jaw") grey.Add(c);
                claw.grey = grey.ToArray();
                claw.jaws = new Transform[claw.grey.Length];
                for (int j = 0; j < claw.jaws.Length; j++) claw.jaws[j] = d.HangOn(hub, jaw, Array.Empty<string>()).transform.parent;
                d.claws.Add(claw);
            }
        };

        // 12-22: the claws run both ways now, so the crane has two runways and a bridge a claw. Their model is the standing
        // gantry's own beam (claw gantry 2 of JW_Machines), stretched to each: the same steel and brass. The piles the claws
        // used to pick from (JW_Machines' "machines small -2_*": nothing else is in those parts) are not drawn any more.
        static readonly Action<RoyalJewelWorkshopDressing> ClawCrane = d =>
        {
            Renderer beam = null;
            foreach (var model in d.FindAll("JW_Machines (model)"))
                foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.name == "claw gantry 2") beam = r;
                    else if (r.name.StartsWith("machines small -2_", StringComparison.Ordinal)) r.enabled = false;
                }
            if (beam == null) return;
            foreach (var runway in d.FindAll("JW claw runway")) d.BeamOver(beam, runway.GetComponent<Renderer>(), true);
            foreach (var bridge in d.FindAll("JW claw bridge (beam)")) d.BeamOver(beam, bridge.GetComponent<Renderer>(), false);
        };

        // 12-27: the crane hangs lower than its models were made (RoyalJewelWorkshopTimes.ClawRailY, ClawRailMade): the gantries and
        // their wall brackets down by that, the legs shorter on their feet. After the far halves are on (they hang under these parts).
        void LowerCrane()
        {
            const float down = RoyalJewelWorkshopTimes.ClawRailMade - RoyalJewelWorkshopTimes.ClawRailY;
            const float shorter = RoyalJewelWorkshopTimes.ClawRailY / RoyalJewelWorkshopTimes.ClawRailMade;
            var frame = Frame;
            foreach (var model in FindAll("JW_Machines (model)"))
                foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                {
                    var t = r.transform;
                    bool leg = r.name.StartsWith("claw gantry leg ", StringComparison.Ordinal);
                    if (!leg && !r.name.StartsWith("claw gantry ", StringComparison.Ordinal) && !r.name.StartsWith("claw wall bracket ", StringComparison.Ordinal)) continue;
                    // (a far half hangs under its part, which has the same name: it goes with it)
                    if (t.parent != null && t.parent.name == r.name) continue;
                    if (!leg) { t.position -= frame.up * down; continue; }
                    // its own axis that stands up, shortened; its foot stays (the part's origin may be anywhere)
                    Vector3 up = t.InverseTransformDirection(frame.up), scale = t.localScale;
                    int axis = Mathf.Abs(up.x) > .7f ? 0 : Mathf.Abs(up.y) > .7f ? 1 : 2;
                    float origin = frame.InverseTransformPoint(t.position).y;
                    scale[axis] *= shorter;
                    t.localScale = scale;
                    t.position -= frame.up * (origin * (1f - shorter));   // the floor (y 0) is the foot
                }
        }

        // The gantry's beam copied over a grey bar (it lies along the frame's x, or z if `along`), which stops drawing.
        void BeamOver(Renderer beam, Renderer bar, bool along)
        {
            if (bar == null) return;
            var frame = Frame;
            var mesh = beam.GetComponent<MeshFilter>().sharedMesh.bounds;
            // the beam's size and middle in the frame (its own turns are quarter ones)
            Vector3 min = Vector3.one * float.MaxValue, max = -min;
            for (int i = 0; i < 8; i++)
            {
                var corner = mesh.center + Vector3.Scale(mesh.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1));
                var p = frame.InverseTransformPoint(beam.transform.TransformPoint(corner));
                min = Vector3.Min(min, p);
                max = Vector3.Max(max, p);
            }
            var pivot = new GameObject("JW_ClawBeam (model)").transform;
            pivot.SetParent(frame, false);
            pivot.localPosition = (min + max) * .5f;
            var copy = Instantiate(beam.gameObject, beam.transform.position, beam.transform.rotation, pivot);
            copy.transform.localScale = beam.transform.lossyScale;
            foreach (var group in copy.GetComponentsInChildren<LODGroup>(true)) Destroy(group);
            var view = copy.GetComponent<Renderer>();
            view.enabled = true;
            view.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Vector3 size = max - min, to = bar.transform.localScale;
            if (along) to = new Vector3(to.z, to.y, to.x);
            pivot.localScale = new Vector3(to.x / size.x, to.y / size.y, to.z / size.z);
            pivot.SetParent(bar.transform.parent, false);
            pivot.localPosition = bar.transform.localPosition;
            pivot.localRotation = along ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity;
            Covered.Add(bar);
            bar.enabled = false;
        }

        void PoseClaws()
        {
            foreach (var claw in claws)
            {
                if (claw.hub == null) continue;
                float up = (ChainTop - claw.hub.localPosition.y) / Mathf.Max(.5f, claw.hub.localRotation.w * claw.hub.localRotation.w * 2f - 1f);
                for (int i = 0; i < claw.chain.Length; i++)
                {
                    bool on = ChainFoot + ChainPiece * i < up;
                    if (claw.chain[i].gameObject.activeSelf != on) claw.chain[i].gameObject.SetActive(on);
                }
                for (int j = 0; j < claw.jaws.Length; j++)
                {
                    claw.jaws[j].localRotation = claw.grey[j].localRotation * Quaternion.Euler(0f, 180f, 0f);   // HangOn's half turn
                    claw.jaws[j].localPosition = Quaternion.Euler(0f, j * 120f, 0f) * JawHinge;
                }
            }
        }

        // ------------------------------------------------------------------ the catching frames

        sealed class CatchFrame
        {
            public Renderer bar;
            public Material painted;
            public readonly List<Renderer> model = new List<Renderer>();
            public readonly List<Material[]> lit = new List<Material[]>(), dark = new List<Material[]>();
        }

        readonly List<CatchFrame> catchFrames = new List<CatchFrame>();
        int framesAfter = 3;   // once the far halves hang under them too

        void FindFrames()
        {
            var darkMetal = Resources.Load<Material>(MaterialFolder + "JW_Dark");
            var gold = Resources.Load<Material>(MaterialFolder + "JW_Gold");
            for (int p = 1; p <= 2; p++)
                for (int k = 1; k <= 3; k++)
                    foreach (var pivot in FindAll("JW catching frame " + p + "-" + k))
                    {
                        var post = pivot.Find("JW frame post");
                        var model = ModelOn(pivot, "JW_CatchingFrame" + p);
                        if (post == null || model == null) continue;
                        var f = new CatchFrame { bar = post.GetComponent<Renderer>() };
                        f.painted = f.bar.sharedMaterial;
                        foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                        {
                            var lit = r.sharedMaterials;
                            var dark = (Material[])lit.Clone();
                            for (int i = 0; i < dark.Length; i++) if (dark[i] == gold) dark[i] = darkMetal;
                            f.model.Add(r);
                            f.lit.Add(lit);
                            f.dark.Add(dark);
                        }
                        catchFrames.Add(f);
                        Paint(f);
                    }
        }

        static void Paint(CatchFrame f)
        {
            bool dark = f.painted != null && f.painted.name.StartsWith("M_JewelDarkFrame", StringComparison.Ordinal);
            for (int i = 0; i < f.model.Count; i++) f.model[i].sharedMaterials = dark ? f.dark[i] : f.lit[i];
        }

        void LateUpdate()
        {
            PoseClaws();
            if (framesAfter > 0 && --framesAfter == 0) FindFrames();
            foreach (var f in catchFrames)
                if (f.bar != null && f.bar.sharedMaterial != f.painted)
                {
                    f.painted = f.bar.sharedMaterial;
                    Paint(f);
                }
        }
    }
}
