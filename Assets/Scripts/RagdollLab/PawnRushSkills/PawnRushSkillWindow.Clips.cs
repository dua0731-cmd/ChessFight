using System.Collections.Generic;
using System.Globalization;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The pictures the developers' skill tree (PawnRushSkillWindow) loads as it needs them (2026-11-27):
    ///   - each final candidate's clip, a GIF-like frame sheet (the user: "gif로 재생할꺼라 너무 무거우면 안돼"):
    ///     Resources/PawnRushSkillClips/&lt;skill&gt;.bytes is one JPEG of cells laid across, and clips.txt says the cell
    ///     size and the columns ("# width height columns") and each skill's frames and frames a second
    ///     (Tools/Make-SkillGifSheets.ps1, from the frames Tools/Film-SkillFx.ps1 -Shots final -Clean filmed). Played from
    ///     the moment the mouse came onto the skill, looping. They are bytes, not textures, so a build carries what they
    ///     weigh on disk (about 100 KB a skill); decoded when first shown, the last few kept;
    ///   - the pieces' pictures: Resources/PawnRushPiecePortraits/&lt;piece&gt;.bytes, PNGs with a clear ground
    ///     (Tools/Film-SkillFx.ps1 -Shots portraits);
    ///   - the pieces' chess icons for the strip at the left (Resources/Loading/ChessIcons, the loading screen's).
    /// </summary>
    public partial class PawnRushSkillWindow
    {
        sealed class ClipSheet
        {
            public Texture2D tex;
            public int frames;
            public float fps;
        }

        const string ClipFolder = "PawnRushSkillClips/", PortraitFolder = "PawnRushPiecePortraits/", ChessIconFolder = "Loading/ChessIcons/";
        const int KeptClips = 6;

        static Dictionary<string, (int frames, float fps)> clipIndex;
        static int cellW = 224, cellH = 126, cellCols = 8;
        static readonly Dictionary<int, ClipSheet> clips = new Dictionary<int, ClipSheet>();
        static readonly List<int> clipOrder = new List<int>();
        static readonly Dictionary<PieceKind, Texture2D> portraits = new Dictionary<PieceKind, Texture2D>();
        static readonly Dictionary<PieceKind, Texture2D> chessIcons = new Dictionary<PieceKind, Texture2D>();

        static void LoadClipIndex()
        {
            if (clipIndex != null) return;
            clipIndex = new Dictionary<string, (int, float)>();
            var index = Resources.Load<TextAsset>(ClipFolder + "clips");
            if (index == null) return;
            foreach (string raw in index.text.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0) continue;
                var parts = line.Split(' ');
                if (line[0] == '#')
                {
                    if (parts.Length >= 4 && int.TryParse(parts[1], out int w) && int.TryParse(parts[2], out int h) && int.TryParse(parts[3], out int c)
                        && w > 0 && h > 0 && c > 0)
                    {
                        cellW = w;
                        cellH = h;
                        cellCols = c;
                    }
                    continue;
                }
                if (parts.Length >= 3 && int.TryParse(parts[1], out int n)
                    && float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float fps))
                    clipIndex[parts[0]] = (n, fps);
            }
            Resources.UnloadAsset(index);
        }

        /// <summary>Has <paramref name="id"/> a clip (without loading it)?</summary>
        static bool HasClip(int id)
        {
            LoadClipIndex();
            string name = PawnRushSkillFacts.IdName(id);
            return name != null && clipIndex.ContainsKey(name);
        }

        static ClipSheet Clip(int id)
        {
            if (clips.TryGetValue(id, out var sheet) && sheet.tex != null)
            {
                clipOrder.Remove(id);
                clipOrder.Add(id);
                return sheet;
            }
            clips.Remove(id);
            clipOrder.Remove(id);
            LoadClipIndex();
            string name = PawnRushSkillFacts.IdName(id);
            if (name == null || !clipIndex.TryGetValue(name, out var info)) return null;
            var bytes = Resources.Load<TextAsset>(ClipFolder + name);
            if (bytes == null) return null;
            var tex = new Texture2D(2, 2, TextureFormat.RGB24, false) { name = "Skill clip " + name, wrapMode = TextureWrapMode.Clamp };
            bool ok = tex.LoadImage(bytes.bytes, true);
            Resources.UnloadAsset(bytes);
            if (!ok)
            {
                Destroy(tex);
                return null;
            }
            sheet = new ClipSheet { tex = tex, frames = Mathf.Max(1, info.frames), fps = Mathf.Max(1f, info.fps) };
            clips[id] = sheet;
            clipOrder.Add(id);
            while (clipOrder.Count > KeptClips)
            {
                int old = clipOrder[0];
                clipOrder.RemoveAt(0);
                if (clips.TryGetValue(old, out var gone))
                {
                    if (gone.tex != null) Destroy(gone.tex);
                    clips.Remove(old);
                }
            }
            return sheet;
        }

        /// <summary>Draws <paramref name="id"/>'s clip in <paramref name="r"/>, <paramref name="seconds"/> into it
        /// (looping); false when it has none.</summary>
        static bool DrawClip(Rect r, int id, float seconds)
        {
            var sheet = Clip(id);
            if (sheet == null) return false;
            int frame = Mathf.Max(0, (int)(seconds * sheet.fps)) % sheet.frames;
            int col = frame % cellCols, row = frame / cellCols;
            float tw = sheet.tex.width, th = sheet.tex.height;
            var uv = new Rect(col * cellW / tw, 1f - (row + 1) * cellH / th, cellW / tw, cellH / th);
            GUI.DrawTextureWithTexCoords(r, sheet.tex, uv, false);
            return true;
        }

        /// <summary>The piece's picture (a clear ground), or null when there is none.</summary>
        static Texture2D Portrait(PieceKind kind)
        {
            if (portraits.TryGetValue(kind, out var tex) && (ReferenceEquals(tex, null) || tex != null)) return tex;
            tex = null;
            var bytes = Resources.Load<TextAsset>(PortraitFolder + kind);
            if (bytes != null)
            {
                tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = "Piece picture " + kind, wrapMode = TextureWrapMode.Clamp };
                if (!tex.LoadImage(bytes.bytes, true))
                {
                    Destroy(tex);
                    tex = null;
                }
                Resources.UnloadAsset(bytes);
            }
            portraits[kind] = tex;
            return tex;
        }

        /// <summary>The piece's chess icon (the loading screen's), or null.</summary>
        static Texture2D ChessIcon(PieceKind kind)
        {
            if (chessIcons.TryGetValue(kind, out var tex) && (ReferenceEquals(tex, null) || tex != null)) return tex;
            tex = Resources.Load<Texture2D>(ChessIconFolder + kind + "_White");
            chessIcons[kind] = tex;
            return tex;
        }
    }
}
