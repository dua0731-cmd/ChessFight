using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.PawnRush
{
    // The Royal Chapel's materials (R1186 v4, 12-23, "맵의 전체적인 디자인도 예배당에 어울리도록 배경까지"; v8, 12-25: clear water): cream stone, white
    // marble, royal blue strewn with gold stars, walnut, purple velvet, tin and gold, glass that glows by itself - all of one
    // shader (Resources/RoyalChapel/RoyalChapel.shader) that reads no light, so no lamp, roof or shadow darkens any of it
    // ("맵이 조명의 영향을 받지 않고 모든 구간이 어둡지 않게"). Without the shader each falls back to a plain lit colour.
    public static class ChapelLook
    {
        public enum Kind { Plain, Ashlar, Marble, Checker, Wood, Metal, Velvet, Stars, Glass, Sky, Water, Wax, Mosaic, Coals, Votive, Flood }

        static readonly Dictionary<string, Material> made = new Dictionary<string, Material>();
        static Shader shader;

        public static Shader Shader => shader != null ? shader : shader = Resources.Load<Shader>("RoyalChapel/RoyalChapel");
        // Whether a material is one of these (the dresser's and the validator's question).
        public static bool Is(Material m) => m != null && made.TryGetValue(m.name, out var kept) && kept == m;

        static Material Make(string name, Kind kind, string a, string b = null, string c = null, float size = 1f, float size2 = 1f, float size3 = 0f,
                             bool local = false, float glow = 0f, float flow = 0f, bool bothSides = false, Vector3 center = default)
        {
            if (made.TryGetValue(name, out var m) && m != null) return m;
            var first = Arena.Hex(a);
            if (Shader == null) m = new Material(Arena.Lit(name, first, .35f, .9f)) { name = name };
            else
            {
                m = new Material(Shader) { name = name };
                m.SetColor("_BaseColor", first);
                m.SetColor("_ColorB", Arena.Hex(b ?? a));
                m.SetColor("_ColorC", Arena.Hex(c ?? b ?? a));
                m.SetFloat("_Kind", (int)kind);
                m.SetVector("_Size", new Vector4(size, size2, size3, 0f));
                m.SetVector("_Center", center);
                m.SetFloat("_Local", local ? 1f : 0f);
                m.SetFloat("_Glow", glow);
                m.SetFloat("_Flow", flow);
                m.SetFloat("_Cull", bothSides ? 0f : 2f);
            }
            m.enableInstancing = true;
            return made[name] = m;
        }

        // The same one sees through: drawn after everything solid, laid over it by how much of it there is; or (`depth`) not drawn at all but
        // told to the depth buffer just before, so that of a folded sheet of water only the nearest face shows.
        static Material SeenThrough(Material m, bool depth)
        {
            int queue = depth ? 2990 : 3000;
            if (m.renderQueue == queue) return m;
            m.SetFloat("_SrcBlend", depth ? 1f : 5f);        // One : SrcAlpha
            m.SetFloat("_DstBlend", depth ? 0f : 10f);       // Zero : OneMinusSrcAlpha
            m.SetFloat("_ZWrite", depth ? 1f : 0f);
            m.SetFloat("_ColorMask", depth ? 0f : 15f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = queue;
            return m;
        }

        // One of them by its name, for a layout kept in a file: the passage before the chapel ends in the chapel's own stones
        // (R1192, SectionCourtKit.Resource).
        public static Material Named(string name)
        {
            switch (name)
            {
                case "Wall": return Wall;
                case "Marble": return Marble;
                case "Blue": return Blue;
                case "Floor": return Floor;
                case "Vault": return Vault;
                case "Gold": return Gold;
                default: return null;
            }
        }

        // ------------------------------------------------------------------ stone

        public static Material Wall => Make("M_ChapelWall", Kind.Ashlar, "#F0E5CE", "#E4D4B6", "#C5B18E", 1.9f, .95f);
        public static Material Marble => Make("M_ChapelMarble", Kind.Marble, "#FAF5EA", "#F0E8D9", "#C9B695", .8f);
        public static Material Blue => Make("M_ChapelBlue", Kind.Marble, "#4C70B8", "#4264AA", "#7C9AD4", .6f);
        // What is walked on: a checker of cream and pale honey; its edges are marble.
        public static Material Floor => Make("M_ChapelFloor", Kind.Checker, "#FBF4E6", "#E6D0AA", "#C4AA80", .8f, 45f);
        // The nave's floor, far under the ways: cooler, so that what is over it stands out.
        public static Material NaveFloor => Make("M_ChapelNaveFloor", Kind.Checker, "#E7EAF1", "#C6D0E4", "#A9B4CC", 1.4f, 0f);
        public static Material Sun(Vector3 center, float radius) => Make("M_ChapelSunFloor", Kind.Mosaic, "#EDF0F6", "#F2C860", "#7F9BD4", radius, 1f, 0f, false, 0f, 0f, false, center);
        public static Material Vault => Make("M_ChapelVault", Kind.Stars, "#5C82CC", "#FFDC7E", "#7B9EDF", 1.25f, 1f, 0f, false, .35f, 0f, true);

        // ------------------------------------------------------------------ wood, cloth, metal

        public static Material Wood => Make("M_ChapelWood", Kind.Wood, "#B57C52", "#9A6640", "#7C4F31", .55f);
        public static Material WoodPale => Make("M_ChapelWoodPale", Kind.Wood, "#D9A877", "#C28F5E", "#9C6C44", .42f);
        public static Material WoodOwn => Make("M_ChapelWoodOwn", Kind.Wood, "#DDAE7E", "#C79465", "#A07048", .42f, 1f, 0f, true);
        // The cloth the hints are lettered on.
        public static Material Banner => Make("M_ChapelBanner", Kind.Velvet, "#3F5FA6", "#5E7FC6", null, 1f, 1f, 0f, false, .3f);
        public static Material Velvet => Make("M_ChapelVelvet", Kind.Velvet, "#8B5FB4", "#C39BE2", null, 1f, 1f, 0f, false, 0f, 0f, true);
        public static Material VelvetDeep => Make("M_ChapelVelvetDeep", Kind.Velvet, "#74499E", "#A97FCF");
        public static Material Gold => Make("M_ChapelGold", Kind.Metal, "#FFD267", "#DE9C36", "#FFF6D2");
        public static Material Tin => Make("M_ChapelTin", Kind.Metal, "#E9EFF6", "#AEBCD0", "#FFFFFF");
        public static Material Iron => Make("M_ChapelIron", Kind.Metal, "#8E93A8", "#6A6F86", "#D5DAEA");

        // The organ's keys.
        public static Material Ivory => Make("M_ChapelIvory", Kind.Plain, "#FFFBF0", null, null, 1f, 1f, 0f, false, .1f);
        public static Material Ebony => Make("M_ChapelEbony", Kind.Plain, "#3A3550", null, null, 1f, 1f, 0f, false, .1f);

        // ------------------------------------------------------------------ what glows by itself, what flows

        // Stained glass for a light `wide` across, `tall` high, a medallion every `pitch`.
        public static Material Glass(float wide, float tall, float pitch) =>
            Make("M_ChapelGlass " + wide.ToString("0.00") + "x" + tall.ToString("0.0") + "x" + pitch.ToString("0.0"), Kind.Glass, "#FFFFFF", null, null, wide, pitch, tall, false, 1f);
        public static Material Sky => Make("M_ChapelSky", Kind.Sky, "#6FB4F2", "#DCEBF8", "#FFFFFF", 1f, 1f, 0f, false, 1f);
        // The same from the fountain court: below it the palace's paved square, not its garden (proposal 3.16: no flowers, no grass there).
        public static Material SkyCourt => Make("M_ChapelSkyCourt", Kind.Sky, "#6FB4F2", "#DCEBF8", "#FFFFFF", 1f, 1f, 1f, false, 1f);
        public static Material Water(Vector3 center) => Make("M_ChapelFontWater", Kind.Water, "#4CC4D8", "#D8FAFB", "#38A9CC", 1f, 1f, 0f, false, .6f, 0f, false, center);
        public static Material Wax => Make("M_ChapelWax", Kind.Wax, "#FFDD93", "#F9C566", "#FFF6DA", 1f, 1f, 0f, true, .2f, (float)Network.RoyalChapelRules.WaxFlow);
        // Clear water on the move, what comes down the stairs in waves and from the font's two channels: aqua one sees through, white with foam where it breaks. On a
        // renderer both, the depth's first.
        public static Material Flood => SeenThrough(Make("M_ChapelFlood", Kind.Flood, "#A9EBF5", "#49BEE2", "#FFFFFF", 1f, 1f, 0f, false, .7f, .55f, true), false);
        public static Material FloodDepth => SeenThrough(Make("M_ChapelFloodDepth", Kind.Flood, "#A9EBF5", "#49BEE2", "#FFFFFF", 1f, 1f, 0f, false, .7f, .55f, true), true);
        // Water standing in a jar or a bowl.
        public static Material Pool => Make("M_ChapelPool", Kind.Plain, "#5CCBE6", null, null, 1f, 1f, 0f, false, .7f);
        public static Material Candle => Make("M_ChapelCandle", Kind.Plain, "#FFF6E2", null, null, 1f, 1f, 0f, false, .5f);
        public static Material Coals => Make("M_ChapelCoals", Kind.Coals, "#FFB24A", "#FF7A3C", null, 1f, 1f, 0f, false, 1f);
        public static Material Paper => Make("M_ChapelPaper", Kind.Plain, "#FFFBF0", null, null, 1f, 1f, 0f, false, .3f);
        // A candle's flame: pale, so that the strong gold stays the rose window's.
        public static Material Flame => Make("M_ChapelFlame", Kind.Plain, "#FFF0A8", null, null, 1f, 1f, 0f, false, 1f);
        // A votive candle's glass, `tall` high and lit from within: ruby, sapphire, amber, amethyst (no green: that is a cue).
        static readonly string[] VotiveNames = { "Ruby", "Sapphire", "Amber", "Amethyst" }, VotiveLight = { "#FF9AA6", "#93D2FF", "#FFD98A", "#D7B4FF" }, VotiveDeep = { "#D83A5C", "#3E74DE", "#E08A35", "#8447C9" };
        public static Material Votive(int k, float tall) =>
            Make("M_ChapelVotive" + VotiveNames[k & 3] + (tall == 1.25f ? "" : " " + tall.ToString("0.00")), Kind.Votive, VotiveLight[k & 3], VotiveDeep[k & 3], "#FFFDF2", 1f, 1f, tall, false, .9f);
        // The scallops on the stair: the ribs and what lies between them.
        public static Material Scallop => Make("M_ChapelScallop", Kind.Plain, "#FFF6EF", null, null, 1f, 1f, 0f, false, .25f);
        public static Material ScallopRose => Make("M_ChapelScallopRose", Kind.Plain, "#F6C3B4", null, null, 1f, 1f, 0f, false, .25f);
        // What is dark: down in an open socket, a wick.
        public static Material Pit => Make("M_ChapelPit", Kind.Plain, "#3B2A45", null, null, 1f, 1f, 0f, false, .4f);
        // The rose window's light in its glass and on the panes it holds: the one strong gold in the chapel.
        public static Material Sunlit => Make("M_ChapelSunlit", Kind.Plain, "#FFC93C", null, null, 1f, 1f, 0f, false, 1f);
        // The cues: they glow by themselves too, so that red is red and green green in any light.
        public static Material CueRed => Make("M_ChapelCueRed", Kind.Plain, "#FF4335", null, null, 1f, 1f, 0f, false, 1f);
        public static Material CueGreen => Make("M_ChapelCueGreen", Kind.Plain, "#46E46A", null, null, 1f, 1f, 0f, false, 1f);
        // The key that sounds next.
        public static Material CueAmber => Make("M_ChapelCueAmber", Kind.Plain, "#FF9A1F", null, null, 1f, 1f, 0f, false, 1f);
    }

    // One of the chapel's lamps (R1186 v4): off, green, red, or blinking red as a machine is about to move - the vault's vocabulary
    // (VaultCue), in colours that read no light. One that tells whose turn is next (`amber`; v8: the three doors') is a steady amber then,
    // as the organ's keys are.
    public sealed class ChapelCue : MonoBehaviour
    {
        System.Func<double, Network.RoyalChapelRules.Cue> state;
        Renderer look;
        bool amber;
        Network.RoyalChapelRules.Cue shown = (Network.RoyalChapelRules.Cue)(-1);

        public void Configure(System.Func<double, Network.RoyalChapelRules.Cue> cue, bool nextInTurn = false)
        {
            state = cue;
            amber = nextInTurn;
            look = GetComponent<Renderer>();
            shown = (Network.RoyalChapelRules.Cue)(-1);
        }

        void OnEnable() => Show();
        void Update() => Show();

        void Show()
        {
            if (state == null || look == null) return;
            double now = ObstacleClock.Now;
            var cue = state(now);
            if (cue != shown)
            {
                shown = cue;
                look.sharedMaterial = cue == Network.RoyalChapelRules.Cue.Go ? ChapelLook.CueGreen : amber && cue == Network.RoyalChapelRules.Cue.Warn ? ChapelLook.CueAmber : ChapelLook.CueRed;
            }
            bool drawn = cue == Network.RoyalChapelRules.Cue.Go || cue == Network.RoyalChapelRules.Cue.Stop || cue == Network.RoyalChapelRules.Cue.Warn && (amber || Network.RoyalVaultRules.Blink(now));
            if (look.enabled != drawn) look.enabled = drawn;
        }
    }

    // What the chapel's shader has to be told each frame (R1186 v4): the section's frame, in which its patterns lie, and where
    // the pawns are, for the round shadow it draws straight under each (it reads no light, so no pawn would throw one: with it
    // one sees where one comes down).
    [ExecuteAlways]
    public sealed class ChapelPawnShade : MonoBehaviour
    {
        const int Most = 24;
        const float Radius = .42f, LookEvery = .4f, Reach = 95f;   // from the chapel's middle to its farthest corner
        static readonly int Frame = UnityEngine.Shader.PropertyToID("_ChapelFrame"), Framed = UnityEngine.Shader.PropertyToID("_ChapelFramed"),
                            Pawns = UnityEngine.Shader.PropertyToID("_ChapelPawns"), Count = UnityEngine.Shader.PropertyToID("_ChapelPawnCount"),
                            Own = UnityEngine.Shader.PropertyToID("_ChapelOwn");
        readonly Vector4[] at = new Vector4[Most];
        readonly System.Collections.Generic.List<ICharacterDriver> pawns = new System.Collections.Generic.List<ICharacterDriver>();
        float next;

        void OnEnable() => Tell();
        void LateUpdate() => Tell();

        void Tell()
        {
            UnityEngine.Shader.SetGlobalMatrix(Frame, transform.worldToLocalMatrix);
            UnityEngine.Shader.SetGlobalFloat(Framed, 1f);
            // Who is in the chapel is looked up now and then, where each is every frame.
            float now = Time.realtimeSinceStartup;
            if (now >= next || now < next - 2f * LookEvery)
            {
                next = now + LookEvery;
                ChapelReach.Near(transform.TransformPoint(new Vector3(-4f, 0f, (float)Network.RoyalChapelRules.ExitZ * .5f)), Reach, pawns);
            }
            int n = 0;
            foreach (var pawn in pawns)
            {
                if (pawn is Object o && o == null || pawn.FollowTarget == null) continue;
                var p = ChapelReach.Hips(pawn);
                at[n++] = new Vector4(p.x, p.y, p.z, Radius);
                if (n == Most) break;
            }
            UnityEngine.Shader.SetGlobalVectorArray(Pawns, at);
            UnityEngine.Shader.SetGlobalFloat(Count, n);
            // The player's own pawn, which the waves must not hide from him.
            var me = MiniGameBase.LocalDriver;
            var own = Vector4.zero;
            if (me != null && !(me is Object m && m == null) && me.FollowTarget != null)
            {
                var p = ChapelReach.Hips(me);
                own = new Vector4(p.x, p.y + .2f, p.z, 1f);
            }
            UnityEngine.Shader.SetGlobalVector(Own, own);
        }

        void OnDisable()
        {
            UnityEngine.Shader.SetGlobalFloat(Count, 0f);
            UnityEngine.Shader.SetGlobalFloat(Framed, 0f);
            UnityEngine.Shader.SetGlobalVector(Own, Vector4.zero);
        }
    }
}
