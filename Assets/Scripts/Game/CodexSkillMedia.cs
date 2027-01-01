using System.Collections.Generic;
using System.Globalization;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.Game
{
    // R1110 (team 12-16, 박승규 list item 4: "기물도감 최신화 (스킬 로고 교체, 스킬 영상 인게임 적용)"): the pictures the lobby's
    // 기물 도감 shows for a skill - its logo, and its clip where one is baked.
    //  - Pawn Rush's logos are Resources/PawnRushSkillIcons/<PawnRushSkillIds name>.png (the black team's in Black/; R1158:
    //    the codex's cards take the same drawings without their frame, Art/<White|Black>/) and its clips the skill tree's
    //    GIF-like sheets, Resources/PawnRushSkillClips/<name>.bytes with clips.txt ("# width height columns", then
    //    "<name> <frames> <fps>"; Tools/Film-SkillFx.ps1 → Tools/Make-SkillGifSheets.ps1).
    //  - Sword Fight's logos (R1163: drawn by Tools/SkillIcons/sword-icons.html) are Resources/SwordFightSkillIcons/<White|Black>/SF_<piece>_<F|E|T|Q>_<name>.png
    //    (as SwordFightMatch.Glass.SkillIcon). Its clips are read from Resources/SwordFightSkillClips the same way once
    //    they are baked; until then the codex shows the logo only.
    public static class CodexSkillMedia
    {
        public sealed class Clip
        {
            public Texture2D Sheet;
            public int Frames, Columns, CellW, CellH;
            public float Fps;

            // The frame showing `seconds` after the clip began, as texture coordinates of the sheet.
            public Rect Frame(float seconds)
            {
                int i = Frames <= 1 ? 0 : Mathf.FloorToInt(Mathf.Repeat(seconds * Fps, Frames));
                int col = i % Columns, row = i / Columns;
                float w = (float)CellW / Sheet.width, h = (float)CellH / Sheet.height;
                return new Rect(col * w, 1f - (row + 1) * h, w, h);
            }
        }

        const string PawnRushIcons = "PawnRushSkillIcons/", PawnRushClips = "PawnRushSkillClips/", SwordClips = "SwordFightSkillClips/";
        const int KeptClips = 4;

        static readonly Dictionary<string, Texture2D> icons = new Dictionary<string, Texture2D>();
        static readonly Dictionary<string, (int w, int h, int cols, Dictionary<string, (int frames, float fps)> clips)> indexes =
            new Dictionary<string, (int, int, int, Dictionary<string, (int, float)>)>();
        static readonly Dictionary<string, Clip> clips = new Dictionary<string, Clip>();
        static readonly List<string> clipOrder = new List<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            icons.Clear();
            indexes.Clear();
            clips.Clear();
            clipOrder.Clear();
        }

        // The first of `names` ("Name|BaseName") that has a Pawn Rush picture, in the team's colours; null when none. R1158: the
        // drawing without its rounded frame; `framed` when only the one with the frame is there.
        public static Texture2D PawnRushArt(string names, int team, out bool framed)
        {
            var art = FirstIcon(PawnRushIcons + (team == 1 ? "Art/Black/" : "Art/White/"), names);
            framed = art == null;
            if (art == null && team == 1) art = FirstIcon(PawnRushIcons + "Black/", names);
            return art != null ? art : FirstIcon(PawnRushIcons, names);
        }

        public static Clip PawnRushClip(string names)
        {
            if (string.IsNullOrEmpty(names)) return null;
            foreach (var name in names.Split('|'))
            {
                var clip = Load(PawnRushClips, name);
                if (clip != null) return clip;
            }
            return null;
        }

        // Sword Fight's file name for one of a piece's three skills; null for the pawn. The letter is the skill's (F, the edge skill E,
        // the third T), not always its key: the king's edge skill is on the right click and his third on E.
        public static string SwordFile(PieceKind kind, SwordSlot slot) => kind switch
        {
            PieceKind.King => slot == SwordSlot.Third ? "SF_King_T_Decree" : slot == SwordSlot.Edge ? "SF_King_E_Return" : "SF_King_F_Counter",
            PieceKind.Queen => slot == SwordSlot.Third ? "SF_Queen_T_RoseChain" : slot == SwordSlot.Edge ? "SF_Queen_E_Blackout" : "SF_Queen_F_SwordCrown",
            PieceKind.Rook => slot == SwordSlot.Third ? "SF_Rook_T_KeepSword" : slot == SwordSlot.Edge ? "SF_Rook_E_WallCollapse" : "SF_Rook_F_FileBarrage",
            PieceKind.Bishop => slot == SwordSlot.Third ? "SF_Bishop_T_Shade" : slot == SwordSlot.Edge ? "SF_Bishop_E_DiagonalSlide" : "SF_Bishop_F_TwinBladeX",
            PieceKind.Knight => slot == SwordSlot.Third ? "SF_Knight_T_MoonMoves" : slot == SwordSlot.Edge ? "SF_Knight_E_CliffReversal" : "SF_Knight_F_ForkDive",
            _ => null,
        };

        public static Texture2D SwordIcon(PieceKind kind, SwordSlot slot, int team)
        {
            string file = SwordFile(kind, slot);
            return file == null ? null : FirstIcon("SwordFightSkillIcons/" + (team == 1 ? "Black/" : "White/"), file);
        }

        // R1163: Sword Fight's own picture of the piece's ultimate (Q, SwordFightSkills.RushUltOf); null for the pawn.
        public static string SwordUltFile(PieceKind kind) => kind switch
        {
            PieceKind.King => "SF_King_Q_KingWalk",
            PieceKind.Queen => "SF_Queen_E_CheckmateFlash",   // (체크메이트 일섬, R1030: drawn for her former edge skill of the same name)
            PieceKind.Rook => "SF_Rook_Q_RookRoll",
            PieceKind.Bishop => "SF_Bishop_Q_HolySword",
            PieceKind.Knight => "SF_Knight_Q_Nightmare",
            _ => null,
        };

        public static Texture2D SwordUltIcon(PieceKind kind, int team)
        {
            string file = SwordUltFile(kind);
            return file == null ? null : FirstIcon("SwordFightSkillIcons/" + (team == 1 ? "Black/" : "White/"), file);
        }

        public static Clip SwordClip(PieceKind kind, SwordSlot slot)
        {
            string file = SwordFile(kind, slot);
            return file == null ? null : Load(SwordClips, file);
        }

        static Texture2D FirstIcon(string folder, string names)
        {
            if (string.IsNullOrEmpty(names)) return null;
            foreach (var name in names.Split('|'))
            {
                if (string.IsNullOrEmpty(name)) continue;
                string key = folder + name;
                if (!icons.TryGetValue(key, out var tex))
                    icons[key] = tex = Resources.Load<Texture2D>(key);
                if (tex != null) return tex;
            }
            return null;
        }

        static (int w, int h, int cols, Dictionary<string, (int frames, float fps)> clips) Index(string folder)
        {
            if (indexes.TryGetValue(folder, out var index)) return index;
            index = (224, 126, 8, new Dictionary<string, (int, float)>());
            var text = Resources.Load<TextAsset>(folder + "clips");
            if (text != null)
            {
                foreach (string raw in text.text.Split('\n'))
                {
                    string line = raw.Trim();
                    if (line.Length == 0) continue;
                    var parts = line.Split(' ');
                    if (line[0] == '#')
                    {
                        if (parts.Length >= 4 && int.TryParse(parts[1], out int w) && int.TryParse(parts[2], out int h) && int.TryParse(parts[3], out int c) && w > 0 && h > 0 && c > 0)
                            index = (w, h, c, index.clips);
                        continue;
                    }
                    if (parts.Length >= 3 && int.TryParse(parts[1], out int n)
                        && float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float fps))
                        index.clips[parts[0]] = (n, fps);
                }
                Resources.UnloadAsset(text);
            }
            indexes[folder] = index;
            return index;
        }

        static Clip Load(string folder, string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            string key = folder + name;
            if (clips.TryGetValue(key, out var clip) && clip != null && clip.Sheet != null)
            {
                clipOrder.Remove(key);
                clipOrder.Add(key);
                return clip;
            }
            var index = Index(folder);
            if (!index.clips.TryGetValue(name, out var info)) return null;
            var bytes = Resources.Load<TextAsset>(key);
            if (bytes == null) return null;
            var tex = new Texture2D(2, 2, TextureFormat.RGB24, false) { name = "Codex clip " + name, wrapMode = TextureWrapMode.Clamp };
            bool ok = tex.LoadImage(bytes.bytes, true);
            Resources.UnloadAsset(bytes);
            if (!ok) { Object.Destroy(tex); return null; }
            clip = new Clip { Sheet = tex, Frames = Mathf.Max(1, info.frames), Fps = Mathf.Max(1f, info.fps), Columns = index.cols, CellW = index.w, CellH = index.h };
            clips[key] = clip;
            clipOrder.Add(key);
            while (clipOrder.Count > KeptClips)
            {
                string old = clipOrder[0];
                clipOrder.RemoveAt(0);
                if (clips.TryGetValue(old, out var gone) && gone?.Sheet != null) Object.Destroy(gone.Sheet);
                clips.Remove(old);
            }
            return clip;
        }
    }
}
