// JY's look (2026-12-27): the grand stair hall's materials, from the approved picture's numbers. Makes what is missing and leaves
// what is there alone, so a colour changed by hand in the inspector stays (Remake makes them all anew).
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ChessFight.PawnRush.Editor
{
    public static class HallPictureMaterials
    {
        public const string Folder = "Assets/Resources/PawnRushGrandStairHall/Look3/";
        const string Surface = "ChessFight/Look3 Surface", Glass = "ChessFight/Look3 Glass", Glow = "ChessFight/Look3 Glow";
        enum Kind { Stone, Floor, Metal, Wood, Cloth }

        [MenuItem("ChessFight/Look3/Hall materials: make the missing ones")]
        public static void Make() => Run(false);
        [MenuItem("ChessFight/Look3/Hall materials: make all anew")]
        public static void Remake() => Run(true);

        static void Run(bool anew)
        {
            Textures();
            var white = new Color(.90f, .885f, .86f);
            var cool = new Color(.60f, .595f, .625f);
            var vein = new Color(.36f, .34f, .38f);
            var dirt = new Color(.42f, .345f, .27f);
            var paintDirt = new Color(.45f, .37f, .29f);
            // stone: colour, clouds, veins, pattern size, marbling, roughness, its drift, head-on reflection, dirt, wear
            Stone(anew, "Wall", new Color(.66f, .585f, .475f), cool, vein, .30f, .45f, .55f, .40f, .04f, dirt, .5f, white, .22f, 1f);
            Stone(anew, "Stone", new Color(.70f, .648f, .560f), cool, vein, .42f, .55f, .52f, .40f, .04f, dirt, .5f, white, .22f, 1f);
            Stone(anew, "Under", new Color(.42f, .40f, .40f), cool, vein, .42f, .55f, .52f, .40f, .04f, dirt, .5f, white, .22f, 1f);
            Stone(anew, "Statue", new Color(.775f, .755f, .73f), new Color(.62f, .61f, .635f), new Color(.44f, .425f, .46f), .46f, .72f, .30f, .30f, .04f, new Color(.47f, .385f, .30f), .45f, new Color(.92f, .905f, .88f), .25f, 0f);
            Stone(anew, "Rib", new Color(.80f, .755f, .675f), cool, vein, .42f, 0f, .42f, .24f, .04f, paintDirt, .35f, white, 0f, .35f);
            Stone(anew, "Tracery", new Color(.72f, .70f, .68f), cool, vein, .42f, 0f, .42f, .24f, .04f, paintDirt, .35f, white, 0f, .35f);
            Stone(anew, "Mullion", new Color(.74f, .73f, .72f), cool, vein, .42f, 0f, .42f, .24f, .04f, paintDirt, .35f, white, 0f, .35f);
            Stone(anew, "Polished", new Color(.74f, .72f, .70f), new Color(.52f, .50f, .55f), new Color(.62f, .52f, .40f), 2.2f, .8f, .23f, .14f, .04f, dirt, .25f, white, 0f, 0f);
            Stone(anew, "Ebony", new Color(.030f, .027f, .029f), new Color(.045f, .040f, .043f), new Color(.05f, .045f, .045f), 2f, .5f, .30f, .20f, .05f, new Color(.01f, .01f, .01f), .4f, new Color(.15f, .128f, .12f), .40f, 0f);
            Floor(anew, "Floor", new Color(.31f, .293f, .278f), new Color(.60f, .595f, .63f), new Color(.27f, .255f, .30f), 1f, 1f, .035f, .12f, .0465f, false);
            Floor(anew, "StepMarble", new Color(.54f, .512f, .475f), new Color(.60f, .595f, .63f), new Color(.27f, .255f, .30f), 1f, 1f, .24f, .16f, .155f, false, 0f);
            { var steps = AssetDatabase.LoadAssetAtPath<Material>(Folder + "Hall3_StepMarble.mat"); steps.SetVector("_Line", new Vector4(.085f, .110f, 7.92f, 7.9f)); steps.SetVector("_LineNot", new Vector4(29.5f, 36f, 0f, 0f)); Done(steps); }
            Floor(anew, "InlayNavy", new Color(.035f, .053f, .120f), new Color(.056f, .079f, .170f), new Color(.09f, .12f, .21f), 2.2f, .8f, .12f, .14f, .095f, false);
            Floor(anew, "InlayViolet", new Color(.24f, .25f, .36f), new Color(.18f, .185f, .28f), new Color(.42f, .42f, .52f), 2.2f, .8f, .12f, .14f, .055f, false);
            Floor(anew, "Way", new Color(.60f, .575f, .54f), new Color(.60f, .595f, .63f), new Color(.27f, .255f, .30f), 1f, .8f, .06f, .12f, .0465f, true);
            var second = new Color(.90f, .60f, .245f);
            Metal(anew, "Gold", new Color(.95f, .665f, .285f, 1f), second, .22f, .42f, new Color(.17f, .080f, .028f), .12f, new Color(1f, .80f, .47f), .45f);
            Metal(anew, "GoldThin", new Color(.95f, .665f, .285f, 1f), second, .22f, .42f, new Color(.17f, .080f, .028f), .12f, new Color(1f, .80f, .47f), .45f);
            Metal(anew, "GoldThinFar", new Color(.95f, .665f, .285f, 1f), second, .22f, .42f, new Color(.17f, .080f, .028f), .12f, new Color(1f, .80f, .47f), .45f);
            Metal(anew, "Bronze", new Color(.42f, .24f, .11f, 1f), second, .36f, .42f, new Color(.17f, .080f, .028f), .40f, new Color(1f, .80f, .47f), .45f);
            Metal(anew, "BronzeThin", new Color(.42f, .24f, .11f, 1f), second, .36f, .42f, new Color(.17f, .080f, .028f), .40f, new Color(1f, .80f, .47f), .45f);
            Metal(anew, "BronzeThinFar", new Color(.42f, .24f, .11f, 1f), second, .36f, .42f, new Color(.17f, .080f, .028f), .40f, new Color(1f, .80f, .47f), .45f);
            Metal(anew, "InlayBrass", new Color(.80f, .55f, .223f, 1f), second, .20f, .13f, new Color(.17f, .080f, .028f), 0f, new Color(1f, .80f, .47f), 0f, .30f);
            Metal(anew, "Iron", new Color(.10f, .10f, .115f, .95f), new Color(.12f, .12f, .135f), .42f, .36f, new Color(.03f, .03f, .035f), .3f, new Color(.42f, .41f, .41f), .8f, 0f);
            Metal(anew, "IronThin", new Color(.10f, .10f, .115f, .95f), new Color(.12f, .12f, .135f), .42f, .36f, new Color(.03f, .03f, .035f), .3f, new Color(.42f, .41f, .41f), .2f, 0f);
            Metal(anew, "IronThinFar", new Color(.10f, .10f, .115f, .95f), new Color(.12f, .12f, .135f), .42f, .36f, new Color(.03f, .03f, .035f), .3f, new Color(.42f, .41f, .41f), .2f, 0f);
            foreach (string iron in new[] { "Iron", "IronThin", "IronThinFar" }) { var m = AssetDatabase.LoadAssetAtPath<Material>(Folder + "Hall3_" + iron + ".mat"); m.SetFloat("_Mirrored", .8f); Done(m); }
            // gold beside the red carpet would mirror it whole and look like enamel: a tenth of the mirrored colour goes
            foreach (string gold in new[] { "Gold", "GoldThin", "GoldThinFar", "Bronze", "BronzeThin", "BronzeThinFar" }) { var m = AssetDatabase.LoadAssetAtPath<Material>(Folder + "Hall3_" + gold + ".mat"); m.SetFloat("_Calm", .1f); Done(m); }
            var wood = Of(anew, "Walnut", Surface, Kind.Wood);
            if (wood != null) { Set(wood, "_Pattern", "Hall3_Walnut.png"); wood.SetColor("_Base", Lin(new Color(.78f, .70f, .60f))); wood.SetColor("_Dirt", Lin(new Color(.022f, .010f, .006f))); wood.SetFloat("_DirtAmount", .55f); wood.SetColor("_Worn", Lin(new Color(.46f, .235f, .105f))); wood.SetFloat("_WornAmount", .30f); wood.SetFloat("_Coat", 1f); Done(wood); }
            Cloth(anew, "Carpet", "Hall3_Carpet.png", new Color(1.10f, .60f, .75f), new Color(.06f, .002f, .004f), .6f, .92f, .16f, new Color(1f, .22f, .24f));
            Cloth(anew, "Velvet", null, new Color(.35f, .013f, .028f), new Color(.06f, .002f, .004f), .15f, .85f, .22f, new Color(1f, .5f, .46f));
            Cloth(anew, "Banner", "Hall3_Banner.png", Color.white, new Color(.06f, .002f, .004f), .4f, .85f, .22f, new Color(1f, .46f, .42f));
            // the reception's (R1203): the hall's stone and panels of red porphyry, polished, both lit by the reception's own two pictures
            // (ArtSource/PawnRush/GrandStairHall/regalia/bake.py), and the queen's flowers - soft as cloth, leaves a little shinier
            Stone(anew, "RegaliaStone", new Color(.70f, .648f, .560f), cool, vein, .42f, .55f, .52f, .40f, .04f, dirt, .5f, white, .22f, 1f);
            Stone(anew, "Porphyry", new Color(.24f, .022f, .035f), new Color(.33f, .055f, .07f), new Color(.42f, .17f, .15f), 1.6f, .6f, .26f, .24f, .045f, new Color(.07f, .01f, .013f), .4f, new Color(.50f, .21f, .19f), .18f, .6f);
            foreach (string own in new[] { "RegaliaStone", "Porphyry" }) { var m = AssetDatabase.LoadAssetAtPath<Material>(Folder + "Hall3_" + own + ".mat"); Set(m, "_LightPicture", "Hall3_RegaliaLight.exr"); Set(m, "_SunPicture", "Hall3_RegaliaSun.png"); Done(m); }
            Cloth(anew, "Rose", null, new Color(.46f, .010f, .022f), new Color(.15f, .002f, .006f), .55f, .60f, .18f, new Color(1f, .42f, .42f), .03f);
            Cloth(anew, "Blush", null, new Color(.80f, .56f, .50f), new Color(.52f, .27f, .23f), .55f, .60f, .16f, new Color(1f, .86f, .80f), .03f);
            Cloth(anew, "Leaf", null, new Color(.055f, .13f, .028f), new Color(.014f, .036f, .008f), .6f, .48f, .10f, new Color(.62f, .90f, .42f), .04f);
            Cloth(anew, "Hedge", null, new Color(.018f, .045f, .012f), new Color(.005f, .013f, .004f), .6f, .75f, .06f, new Color(.45f, .80f, .32f), .03f);
            var sky = Resources.Load<Material>("Gfx/GfxSky").GetTexture("_Panorama");
            foreach (var pane in new[] { "Pane", "PaneDome", "GlassStone", "Outside" })
            {
                var m = Of(anew, pane, Glass, Kind.Stone);
                if (m == null) continue;
                m.SetTexture("_Panorama", sky); m.SetFloat("_Bright", 3.2f);
                m.SetFloat("_Solid", 0f);   // a pane is thin glass; 1 = the mock-up's dome, a lump of glass seen from inside: panes cut like teeth when walked past
                if (pane == "Outside") { m.SetFloat("_Mirrors", 0f); m.SetColor("_Tint", Color.white); }
                Rooms(m); Done(m);
            }
            var bars = AssetDatabase.LoadAssetAtPath<Material>(Folder + "Hall3_Mullion.mat");
            bars.SetFloat("_Thin", 1f); bars.EnableKeyword("_THIN"); bars.SetTexture("_Panorama", sky); Done(bars);
            var way = AssetDatabase.LoadAssetAtPath<Material>(Folder + "Hall3_Way.mat");
            var foot = GrandStairHallBuilder.HallPolar(GrandStairHallBuilder.SpiralThreshold, GrandStairHallBuilder.SpiralRadius(GrandStairHallBuilder.SpiralThreshold), 8f);
            var heading = GrandStairHallBuilder.SpiralHeading(GrandStairHallBuilder.SpiralThreshold).normalized;
            way.SetVector("_Foot", new Vector4(foot.x, foot.z, heading.x, heading.z)); Done(way);
            var mirror = Of(anew, "Mirror", "ChessFight/Look3 Mirror", Kind.Floor);
            if (mirror != null) { Set(mirror, "_Pattern", "Hall3_Marble.png"); Set(mirror, "_Waves", "Hall3_Waves.png"); Set(mirror, "_Field", "Hall3_Field.cffield"); var place = HallFieldImporter.Place(Folder + "Hall3_Field.cffield"); mirror.SetVector("_FieldLow", place.low); mirror.SetVector("_FieldSize", place.size); Rooms(mirror); Done(mirror); }
            var brass = AssetDatabase.LoadAssetAtPath<Material>(Folder + "Hall3_InlayBrass.mat"); brass.SetFloat("_Mirrored", 1f); Done(brass);
            var lamp = Of(anew, "Lamp", Glow, Kind.Stone); if (lamp != null) { lamp.SetColor("_Glow", new Color(3.2f, 2.56f, 1.76f)); Done(lamp); }
            var flame = Of(anew, "Flame", Glow, Kind.Stone); if (flame != null) { flame.SetColor("_Glow", new Color(22f, 13.6f, 6.2f)); flame.SetFloat("_Rim", 0f); Done(flame); }
            { var m = Of(anew, "Neighbour", "ChessFight/Look3 Neighbour", Kind.Stone); if (m != null) Done(m); }
            foreach (string shade in new[] { "Shade", "ShadeRoof" })
            {
                var m = Of(anew, shade, "ChessFight/Look3 Shade", Kind.Stone);
                if (m == null) continue;
                if (shade == "ShadeRoof") { Set(m, "_Mask", "Hall3_RoofMask.png"); m.SetFloat("_UseMask", 1f); m.EnableKeyword("_MASK"); }
                Done(m);
            }
            AssetDatabase.SaveAssets();
        }

        static Color Lin(Color c) => new Color(Mathf.LinearToGammaSpace(c.r), Mathf.LinearToGammaSpace(c.g), Mathf.LinearToGammaSpace(c.b), c.a);   // the recipes are linear, a material's colours are not

        static Material Of(bool anew, string name, string shader, Kind kind)
        {
            string at = Folder + "Hall3_" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(at);
            if (m != null && !anew) return null;
            if (m == null) { m = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(m, at); }
            else if (m.shader.name != shader) m.shader = Shader.Find(shader);
            if (shader != Surface) return m;
            m.SetFloat("_Kind", (float)kind);
            foreach (Kind k in System.Enum.GetValues(typeof(Kind))) { string word = "_KIND_" + k.ToString().ToUpperInvariant(); if (k == kind) m.EnableKeyword(word); else m.DisableKeyword(word); }
            Set(m, "_Pattern", "Hall3_Marble.png"); Set(m, "_Waves", "Hall3_Waves.png"); Set(m, "_Noise", "Hall3_Noise.cfnoise"); Set(m, "_LightPicture", "Hall3_Light.exr"); Set(m, "_SunPicture", "Hall3_SunMask.png");
            m.SetColor("_Warm", Lin(new Color(.62f, .50f, .36f)));
            Rooms(m);
            return m;
        }

        static void Rooms(Material m) { for (int k = 0; k < 8; k++) if (File.Exists(Folder + "Hall3_Room" + k + ".exr")) Set(m, "_Room" + k, "Hall3_Room" + k + ".exr"); }
        static void Set(Material m, string property, string file)
        {
            string at = Path.GetFullPath(Folder + file).Replace('\\', '/').Substring(Path.GetFullPath(".").Length + 1);
            var t = AssetDatabase.LoadAssetAtPath<Texture>(at);
            if (t == null) { AssetDatabase.ImportAsset(at, ImportAssetOptions.ForceSynchronousImport); t = AssetDatabase.LoadAssetAtPath<Texture>(at); }
            if (t == null) Debug.LogError("[Look3] missing picture: " + at);
            m.SetTexture(property, t);
        }
        static void Done(Material m) => EditorUtility.SetDirty(m);

        static void Stone(bool anew, string name, Color c, Color cool, Color vein, float size, float marbling, float rough, float drift, float f0, Color dirt, float dirtAmount, Color worn, float wornAmount, float slow)
        {
            var m = Of(anew, name, Surface, Kind.Stone); if (m == null) return;
            m.SetColor("_Base", Lin(c)); m.SetColor("_Cool", Lin(cool)); m.SetColor("_Vein", Lin(vein)); m.SetColor("_Dirt", Lin(dirt)); m.SetColor("_Worn", Lin(worn));
            m.SetFloat("_Scale", size); m.SetFloat("_Marbling", marbling); m.SetFloat("_Rough", rough); m.SetFloat("_RoughDrift", drift); m.SetFloat("_F0", f0); m.SetFloat("_DirtAmount", dirtAmount); m.SetFloat("_WornAmount", wornAmount); m.SetFloat("_Drift", slow); Done(m);
        }

        static void Floor(bool anew, string name, Color c, Color cool, Color vein, float size, float marbling, float polish, float drift, float f0, bool checker, float mirror = 1f)
        {
            var m = Of(anew, name, Surface, Kind.Floor); if (m == null) return;
            m.SetColor("_Base", Lin(c)); m.SetColor("_Cool", Lin(cool)); m.SetColor("_Vein", Lin(vein)); m.SetFloat("_Scale", size); m.SetFloat("_Marbling", marbling); m.SetFloat("_Rough", polish); m.SetFloat("_RoughDrift", drift); m.SetFloat("_F0", f0); m.SetFloat("_Checker", checker ? 1 : 0); m.SetFloat("_Mirror", mirror); if (mirror < 1f) { m.SetFloat("_Tread", .95f); m.SetFloat("_Calm", .5f); } Done(m);
        }

        static void Metal(bool anew, string name, Color c, Color second, float rough, float drift, Color dirt, float dirtAmount, Color worn, float wornAmount, float tone = 1f)
        {
            var m = Of(anew, name, Surface, Kind.Metal); if (m == null) return;
            m.SetFloat("_Marbling", tone);
            m.SetColor("_Base", Lin(c)); m.SetColor("_Cool", Lin(second)); m.SetColor("_Dirt", Lin(dirt)); m.SetColor("_Worn", Lin(worn)); m.SetFloat("_Scale", 1f); m.SetFloat("_Rough", rough); m.SetFloat("_RoughDrift", drift); m.SetFloat("_DirtAmount", dirtAmount); m.SetFloat("_WornAmount", wornAmount);
            if (!name.Contains("Thin")) { Done(m); return; }
            // strips a few centimetres thick: drawn as they are near by, and far off laid over the finished still things, never thinner than a pixel
            bool far = name.EndsWith("Far");
            m.SetFloat("_Over", 1f); m.EnableKeyword("_OVER"); m.SetFloat("_Far", far ? 1f : 0f);
            m.SetFloat("_Src", (float)(far ? UnityEngine.Rendering.BlendMode.SrcAlpha : UnityEngine.Rendering.BlendMode.One)); m.SetFloat("_Dst", (float)(far ? UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha : UnityEngine.Rendering.BlendMode.Zero));
            m.SetOverrideTag("RenderType", far ? "Transparent" : "Opaque"); m.renderQueue = far ? (int)UnityEngine.Rendering.RenderQueue.Transparent - 445 : -1;
            Done(m);
        }

        static void Cloth(bool anew, string name, string pattern, Color c, Color dirt, float dirtAmount, float rough, float sheen, Color sheenColour, float f0 = .006f)
        {
            var m = Of(anew, name, Surface, Kind.Cloth); if (m == null) return;
            if (pattern != null) Set(m, "_Pattern", pattern); else m.SetTexture("_Pattern", Texture2D.whiteTexture);
            m.SetColor("_Base", Lin(c)); m.SetColor("_Dirt", Lin(dirt)); m.SetFloat("_DirtAmount", dirtAmount); m.SetFloat("_Rough", rough); m.SetFloat("_F0", f0); m.SetFloat("_Sheen", sheen); m.SetColor("_SheenColor", Lin(sheenColour)); Done(m);
        }

        // ---- how the pictures come into Unity
        static void Textures()
        {
            Tex("Hall3_Light.exr", 4096, false, TextureImporterFormat.BC6H, TextureWrapMode.Clamp, 1);
            Tex("Hall3_SunMask.png", 4096, false, TextureImporterFormat.BC5, TextureWrapMode.Clamp, 1);
            Tex("Hall3_RegaliaLight.exr", 4096, false, TextureImporterFormat.BC6H, TextureWrapMode.Clamp, 1);
            Tex("Hall3_RegaliaSun.png", 4096, false, TextureImporterFormat.BC5, TextureWrapMode.Clamp, 1);
            Tex("Hall3_RoofMask.png", 2048, false, TextureImporterFormat.BC4, TextureWrapMode.Clamp, 1);
            Tex("Hall3_Marble.png", 2048, false, TextureImporterFormat.BC7, TextureWrapMode.Repeat, 8);
            Tex("Hall3_Waves.png", 512, false, TextureImporterFormat.BC5, TextureWrapMode.Repeat, 4);
            Tex("Hall3_Walnut.png", 2048, true, TextureImporterFormat.BC7, TextureWrapMode.Repeat, 8);
            Tex("Hall3_Carpet.png", 1024, true, TextureImporterFormat.BC7, TextureWrapMode.Repeat, 8);
            Tex("Hall3_Banner.png", 1024, true, TextureImporterFormat.BC7, TextureWrapMode.Clamp, 8);
            for (int k = 0; k < 8; k++) Room("Hall3_Room" + k + ".exr");
        }

        static void Tex(string file, int size, bool srgb, TextureImporterFormat format, TextureWrapMode wrap, int aniso)
        {
            if (!(AssetImporter.GetAtPath(Folder + file) is TextureImporter i)) return;
            var p = i.GetPlatformTextureSettings("Standalone");
            if (i.sRGBTexture == srgb && i.wrapMode == wrap && i.anisoLevel == aniso && p.overridden && p.format == format && p.maxTextureSize == size) return;
            i.textureType = TextureImporterType.Default; i.textureShape = TextureImporterShape.Texture2D; i.sRGBTexture = srgb; i.mipmapEnabled = true; i.wrapMode = wrap; i.filterMode = FilterMode.Trilinear; i.anisoLevel = aniso; i.alphaIsTransparency = false; i.isReadable = false; i.maxTextureSize = size;
            p.overridden = true; p.format = format; p.maxTextureSize = size; p.compressionQuality = 100;
            i.SetPlatformTextureSettings(p); i.SaveAndReimport();
        }

        static void Room(string file)
        {
            if (!(AssetImporter.GetAtPath(Folder + file) is TextureImporter i) || i.textureShape == TextureImporterShape.TextureCube) return;
            var s = new TextureImporterSettings(); i.ReadTextureSettings(s);
            s.textureShape = TextureImporterShape.TextureCube; s.cubemapConvolution = TextureImporterCubemapConvolution.Specular; s.generateCubemap = TextureImporterGenerateCubemap.Cylindrical; s.seamlessCubemap = true; s.sRGBTexture = false; s.mipmapEnabled = true; s.filterMode = FilterMode.Trilinear;
            i.SetTextureSettings(s);
            var p = i.GetPlatformTextureSettings("Standalone"); p.overridden = true; p.format = TextureImporterFormat.BC6H; p.maxTextureSize = 512; i.maxTextureSize = 512; i.SetPlatformTextureSettings(p); i.SaveAndReimport();
        }
    }
}
