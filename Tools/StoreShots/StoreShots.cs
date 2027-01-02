// Pictures of a finished build for the Steam store page: bots play real matches in it, the moment is held for the length of one
// frame, and the game's own camera is tried at a few hundred places round the pieces that are in the middle of something. What
// shows the most of them, best composed, is drawn large. Nothing appears on the screen of the PC it runs on.
//
// Not part of the game. store-shots.ps1 compiles it against a COPY of a build, puts the DLL into that copy (another product
// name, so its settings and logs are its own; no Steam library, so nobody is shown as playing) and starts it with -batchmode.
//
//   ChessFight.exe -batchmode -store <folder> -storeMode rush  + the bots' own switches (-botMatch pawnrush -botHostBench 60 ...)
//   ChessFight.exe -batchmode -store <folder> -storeMode sword   the Sword Fight scene, four bots a side, five kinds of piece
//        -storeFrom 1 -storeTo 45 -storeEvery 1.5   game seconds after the go; besides, whenever somebody is sent flying or a
//                                                   skill lands (not closer together than -storeGap .45)
//        -storeSize 3840x2160                       the large pictures; -storePer 5 of them a moment at the most
//        -storeKeep 60                              what stays at the end: the best of each kind, spread over the run
//        -storePieces mix|pawn                      mix: promoted pieces among the pawns, as a match has them from course 2 on
//        -storeSee "12 3 40;-5 8 61"                 places of the world worth having in the picture (from an earlier run's pictures.csv)
//        -storeTries 20                             cameras drawn small and judged by their picture, a moment
//        -storeUlt 0                                Sword Fight: every so many seconds the next piece in line finds its gauge full, so that
//                                                   its bot uses its ultimate (a match gives each piece one or two); 0: as the match does
//        -storeSets cf.s2.preset=4,...              only writes settings into the copy's own key, for the next start
//
// A picture's file: 0012_group.jpg (hero: near and low, two or three pieces fill it; group; wide and vista: the course with the pieces
// in it, from near and from far; chase: behind somebody on the run, as a player sees it), small_0012_group.jpg (for a contact sheet), pictures.csv (when, what was going on, from where), notes.txt ("done" last).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using ChessFight.BotPlay;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using ChessFight.RagdollLab;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using PawnState = ChessFight.RagdollLab.PawnState;

public static class CfStoreShots
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    public static void Boot()
    {
        string folder = Arg("-store");
        if (folder == null) return;
        AudioListener.volume = 0f;
        Directory.CreateDirectory(folder);
        Application.runInBackground = true;
        var go = new GameObject("Store shots");
        UnityEngine.Object.DontDestroyOnLoad(go);
        go.AddComponent<CfStoreShotsRunner>().Folder = folder;
    }

    public static string Arg(string name)
    {
        var args = Environment.GetCommandLineArgs();
        int at = Array.IndexOf(args, name);
        return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
    }

    public static float Number(string name, float fallback) =>
        float.TryParse(Arg(name) ?? "", NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : fallback;
}

[DefaultExecutionOrder(32000)]
public sealed class CfStoreShotsRunner : MonoBehaviour
{
    public string Folder;
    readonly StringBuilder notes = new StringBuilder();
    readonly RaycastHit[] hits = new RaycastHit[32];
    readonly List<RagdollPawn> pawns = new List<RagdollPawn>();
    readonly System.Random dice = new System.Random((int)CfStoreShots.Number("-storeDice", 7f));
    bool sword, going, over;
    float goAt, from, to, every, gap, nextStill, nextLook, lastMoment = -99f;
    int pictures, moments, per, keep, tries;
    Camera cam;
    UniversalAdditionalCameraData lens;
    RenderTexture big, small, probe, flat;
    Texture2D bigPicture, smallPicture, probePicture, flatPicture;

    void Note(string line)
    {
        notes.AppendLine(line);
        File.WriteAllText(Path.Combine(Folder, "notes.txt"), notes.ToString());
        Debug.Log("[StoreShots] " + line);
    }

    void Update() { if (AudioListener.volume != 0f) AudioListener.volume = 0f; }

    IEnumerator Start()
    {
        string sets = CfStoreShots.Arg("-storeSets");
        if (sets != null)
        {
            foreach (var pair in sets.Split(','))
            {
                int eq = pair.IndexOf('=');
                if (eq > 0) PlayerPrefs.SetFloat(pair.Substring(0, eq).Trim(), float.Parse(pair.Substring(eq + 1), CultureInfo.InvariantCulture));
            }
            PlayerPrefs.Save();
            Note("settings written for the next start: " + sets);
            Note("done");
            Application.Quit(0);
            yield break;
        }
        sword = CfStoreShots.Arg("-storeMode") == "sword";
        from = CfStoreShots.Number("-storeFrom", 1f);
        to = CfStoreShots.Number("-storeTo", 45f);
        every = CfStoreShots.Number("-storeEvery", 1.5f);
        gap = CfStoreShots.Number("-storeGap", .45f);
        per = (int)CfStoreShots.Number("-storePer", 5f);
        keep = (int)CfStoreShots.Number("-storeKeep", 60f);
        tries = (int)CfStoreShots.Number("-storeTries", 20f);
        Note($"{Application.companyName} / {Application.productName} {Application.version}, Unity {Application.unityVersion}, {SystemInfo.graphicsDeviceName}, {SystemInfo.graphicsDeviceVersion}");
        yield return null;
        yield return null;
        if (sword) yield return Sword();
        float limit = Time.realtimeSinceStartup + 300f;
        while (!Going() && Time.realtimeSinceStartup < limit) yield return null;
        if (!Going()) { Note("FAIL nobody ever moved"); Application.Quit(1); yield break; }
        goAt = Time.time;
        nextStill = from;
        if (!sword && CfStoreShots.Arg("-storePieces") == "mix") Dress();
        Quality();
        Listen();
        going = true;
        Note($"go at {goAt:0.0} s with {pawns.Count} pieces: " + string.Join(" ", pawns.Select(p => (p.Team == 0 ? "w" : "b") + p.Piece)));
        if (!sword) Places();
    }

    // The course they are on, and its checkpoints: what -botPilotFrom can ask for.
    void Places()
    {
        var round = ChessFight.PawnRush.PawnRushRound.Current;
        var here = round != null && pawns.Count > 0 ? round.SectionAt(pawns[0].Hips.position, out _) : null;
        if (here == null) return;
        var stops = here.GetComponentsInChildren<ChessFight.PawnRush.CourseCheckpoint>(true).Select(c => c.Number).Distinct().OrderBy(n => n);
        Note($"course {here.Id} ({here.DisplayName}), checkpoints {string.Join(" ", stops)}; round {round.Seed}: " + string.Join(", ", round.Sections.Where(x => x != null).Select(x => x.Id)));
    }

    // The race is on (or the board's countdown over): three pieces and more run.
    bool Going()
    {
        Look();
        if (sword) return game != null && game.Match != null && game.Match.Phase == SwordPhase.Playing;
        int fast = 0;
        foreach (var p in pawns) if (Flat(p.Hips.linearVelocity).magnitude > 1.5f) fast++;
        return fast >= 3;
    }

    void Look()
    {
        if (Time.realtimeSinceStartup < nextLook && pawns.Count > 0 && pawns.TrueForAll(p => p != null && p.Hips != null)) return;
        nextLook = Time.realtimeSinceStartup + .25f;
        pawns.Clear();
        foreach (var p in FindObjectsByType<RagdollPawn>(FindObjectsSortMode.None))
            if (p != null && p.isActiveAndEnabled && p.Hips != null && Alive(p)) pawns.Add(p);
        pawns.Sort((a, b) => a.GetInstanceID().CompareTo(b.GetInstanceID()));
    }

    static bool Alive(RagdollPawn p)
    {
        var f = p.GetComponent<SwordFightPawn>();
        return f == null || f.Alive;
    }

    static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    float Between(float a, float b) => a + (float)dice.NextDouble() * (b - a);

    // Two or three of six wear a promoted piece, each side others: what a match has after its first mini-games (the pads' own door).
    void Dress()
    {
        var kinds = new[] { new[] { PieceKind.Rook, PieceKind.Queen, PieceKind.Knight, PieceKind.Bishop }, new[] { PieceKind.Knight, PieceKind.Bishop, PieceKind.Queen, PieceKind.Rook } };
        var given = new int[2];
        int most = (int)CfStoreShots.Number("-storePromoted", 3f);
        foreach (var p in pawns)
        {
            int team = p.Team == 0 ? 0 : 1;
            if (given[team] >= most) continue;
            var driver = p.GetComponent<RagdollDriver>();
            if (driver != null) driver.Promote(kinds[team][given[team]++ % 4]);
        }
    }

    // ---------------------------------------------------------------- what is worth a picture

    struct Moment { public float At; public Vector3 Where; public string What; public float Worth; }
    readonly List<Moment> ahead = new List<Moment>();

    void Listen()
    {
        RagdollPawn.KnockedDown += Down;
        RagdollPawn.SkillHitTaken += Struck;
        RagdollPawn.SkillFx += Skill;
        if (sword) SwordFightSkills.Fx += Blade;
    }

    void OnDestroy()
    {
        RagdollPawn.KnockedDown -= Down;
        RagdollPawn.SkillHitTaken -= Struck;
        RagdollPawn.SkillFx -= Skill;
        SwordFightSkills.Fx -= Blade;
    }

    void Soon(float after, Vector3 where, string what, float worth)
    {
        if (!going || over || ahead.Count > 40) return;
        ahead.Add(new Moment { At = Time.time + after, Where = where, What = what, Worth = worth });
    }

    void Down(RagdollPawn who, string cause, RagdollPawn by, string what, bool diving)
    {
        if (who == null || who.Hips == null) return;
        float push = who.Hips.linearVelocity.magnitude;
        if (diving && by == null && push < 6f) return;   // (its own dive, nothing hit)
        Soon(.10f, who.Hips.position, "down:" + (what ?? cause ?? "-"), by != null ? .8f : 1f);
        if (push > 5f || by != null) Soon(.26f, who.Hips.position, "down2:" + (what ?? cause ?? "-"), by != null ? .7f : .95f);
    }

    void Struck(RagdollPawn by, RagdollPawn on, string skill, string how)
    {
        var at = on != null && on.Hips != null ? on : by;
        if (at == null || at.Hips == null) return;
        Soon(.07f, at.Hips.position, "skill:" + skill, 1.2f);
        Soon(.22f, at.Hips.position, "skill2:" + skill, 1.1f);
    }

    void Skill(SkillFxEvent e)
    {
        switch (e.kind)
        {
            case SkillFxKind.CourseDive: case SkillFxKind.CourseGrab: case SkillFxKind.CourseJump: case SkillFxKind.CourseLand: case SkillFxKind.SkillFail: case SkillFxKind.SkillFeel: case SkillFxKind.KitPop: return;
            case SkillFxKind.CourseHit:
                if (e.by != null && e.by.Hips != null) Soon(.14f, e.by.Hips.position, "hit:" + e.count, .9f);
                return;
        }
        var at = e.by != null && e.by.Hips != null ? e.by.Hips.position : e.at;
        var fighter = sword && e.by != null ? e.by.GetComponent<SwordFightPawn>() : null;
        bool great = fighter != null && fighter.Skills != null && fighter.Skills.UltActive;   // (Pawn Rush's ultimates, as Sword Fight plays them)
        Soon(.12f, at, (great ? "ult:" : "fx:") + e.kind, great ? 1.5f : .9f);
        if (great) Soon(.4f, at, "ult2:" + e.kind, 1.4f);
    }

    float lastBlade = -9f;

    void Blade(SfFxEvent e)
    {
        bool great = e.kind.ToString().StartsWith("Ult", StringComparison.Ordinal);
        if (Time.time - lastBlade < (great ? .25f : .6f)) return;
        lastBlade = Time.time;
        Soon(.08f, e.at, "fx:" + e.kind, great ? 1.5f : 1f);
        Soon(.24f, e.at, "fx2:" + e.kind, great ? 1.4f : .9f);
    }

    // How much there is to see in a piece just now: in the air, thrown, holding somebody, climbing, in a skill.
    float Drama(RagdollPawn p)
    {
        float v = p.Hips.linearVelocity.magnitude, d = 0f;
        if (p.State == PawnState.Ragdoll) d = p.Diving ? .9f : v > 3f ? 1.3f : .35f;
        else if (!p.Grounded) d = .55f;
        if (p.Launched) d = Mathf.Max(d, 1.3f);
        if (p.Grabbing || p.BeingHeld) d = Mathf.Max(d, 1f);
        if (p.Climbing || p.OnRope) d = Mathf.Max(d, .8f);
        if (p.SkillStage == SkillStage.Active || p.SkillStage == SkillStage.Windup) d = Mathf.Max(d, 1.1f);
        var f = sword ? p.GetComponent<SwordFightPawn>() : null;
        if (f != null)
        {
            if (f.Attacking) d = Mathf.Max(d, 1f);
            if (f.Skills != null && f.Skills.UltActive) d = Mathf.Max(d, 1.7f);
            else if (f.Skills != null && f.Skills.Stage != SfStage.None) d = Mathf.Max(d, 1.2f);
        }
        if (d <= 0f) d = v > 3f ? .25f : v < .5f ? -.15f : .05f;
        return d;
    }

    // ---------------------------------------------------------------- Sword Fight: the real scene, bots on every seat

    SwordFightGame game;
    readonly List<SwordBrain> brains = new List<SwordBrain>();
    bool picked;

    IEnumerator Sword()
    {
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = -1;
        Time.captureDeltaTime = 1f / 60f;
        SceneManager.LoadScene("SwordFight");
        float limit = Time.realtimeSinceStartup + 120f;
        while ((game = FindFirstObjectByType<SwordFightGame>()) == null && Time.realtimeSinceStartup < limit) yield return null;
        if (game == null) { Note("FAIL no Sword Fight scene"); yield break; }
        game.LocalId = 999999;   // nobody here plays
        for (int i = 0; i < 3; i++) yield return null;
        game.ClearFighters();
        int seed = (int)CfStoreShots.Number("-storeSeed", 11f), side = (int)CfStoreShots.Number("-storeSide", 4f);
        var random = new System.Random(seed);
        for (int team = 0; team < 2; team++)
            for (int slot = 0; slot < side; slot++)
            {
                ulong id = (ulong)(10 + team * 6 + slot);
                var fighter = game.Add(id, team, slot, true, (team == 0 ? "White " : "Black ") + (slot + 1));
                brains.Add(new SwordBrain(fighter, SwordPersona.Of(slot % 2 == 0 ? "good" : "average", slot % 2 == 0 ? "rusher" : "showoff", random), seed * 31 + (int)id));
            }
        gameObject.AddComponent<CfStoreSwordHands>().Step = Hands;
        if (game.Match != null && game.Match.Phase == SwordPhase.Pick && game.PieceRequest != null) Pick();   // (before the match deals its own)
        limit = Time.realtimeSinceStartup + 240f;
        while (game.Match != null && game.Match.Phase != SwordPhase.Playing && Time.realtimeSinceStartup < limit)
        {
            if (!picked && game.Match.Phase == SwordPhase.Pick && game.PieceRequest != null) Pick();
            yield return null;
        }
        Note($"sword fight: phase {(game.Match != null ? game.Match.Phase.ToString() : "none")}, pieces " + string.Join(" ", game.Fighters.Values.Select(f => f.Pawn.Team + ":" + f.Pawn.Piece)));
    }

    // Each side four different pieces, the one it leaves out not the same; which, by the seed.
    void Pick()
    {
        picked = true;
        var kinds = new[] { new[] { PieceKind.King, PieceKind.Knight, PieceKind.Rook, PieceKind.Queen, PieceKind.Bishop }, new[] { PieceKind.Queen, PieceKind.Bishop, PieceKind.Knight, PieceKind.King, PieceKind.Rook } };
        int side = brains.Count / 2, first = (int)CfStoreShots.Number("-storeSeed", 11f) % 5;
        for (int team = 0; team < 2; team++)
            for (int slot = 0; slot < side; slot++)
                if (!game.PieceRequest((ulong)(10 + team * 6 + slot), kinds[team][(slot + first) % 5])) Note($"{team}/{slot} did not get {kinds[team][(slot + first) % 5]}");
    }

    float ultAt;
    int ultTurn;

    void Hands()
    {
        if (game == null) return;
        float line = CfStoreShots.Number("-storeUlt", 0f);
        if (line > 0f && going && brains.Count > 0 && Time.time - goAt >= ultAt)
        {
            ultAt = Time.time - goAt + line;
            for (int i = 0; i < brains.Count; i++)
            {
                var me = brains[(ultTurn * 5 + i) % brains.Count].Me;   // (one of each side in turn)
                if (me == null || !me.Alive || me.Skills == null || !me.Skills.HasUlt || me.Skills.UltActive || me.Skills.UltGauge >= SwordFightSkills.UltFull) continue;
                me.Skills.AddUlt(100f);
                break;
            }
            ultTurn++;
        }
        foreach (var b in brains)
        {
            if (b.Me == null || b.Failed) continue;
            try { b.Step(game, Time.fixedDeltaTime); }
            catch (Exception ex) { b.Failed = true; Note("a brain stopped: " + ex.Message); }
        }
    }

    // ---------------------------------------------------------------- the pieces of this moment

    sealed class Body { public RagdollPawn Pawn; public Vector3 At, Head, Face; public float Tall, Worth; public int Team; }
    readonly List<Body> bodies = new List<Body>();

    void Bodies()
    {
        bodies.Clear();
        foreach (var p in pawns)
        {
            if (p == null || p.Hips == null) continue;
            var skin = p.skin;
            var b = new Body { Pawn = p, At = p.Hips.position, Team = p.Team, Face = Flat(p.Facing).normalized, Worth = Drama(p), Tall = 1.5f };
            b.Head = b.At + p.Hips.transform.up * .5f;
            if (skin != null && skin.enabled)
            {
                var box = skin.bounds;
                if (box.size.y > .3f && box.size.y < 5f) { b.At = box.center; b.Tall = Mathf.Max(box.size.y, .9f); b.Head = box.center + p.Hips.transform.up * b.Tall * .3f; }
            }
            bodies.Add(b);
        }
    }

    // ---------------------------------------------------------------- where the camera stands

    sealed class View
    {
        public string Kind, What; public float Extra; public Vector3 Eye, Focus; public Quaternion Turn; public float Fov, Away, Score, Light, Colour, Detail; public int Seen; public bool Both; public float Biggest;
    }

    // (a distance is meant for a lens of 46 degrees; a narrower one stands as much further off)
    static float Further(float fov) => Mathf.Max(1f, .4245f / Mathf.Tan(fov * .5f * Mathf.Deg2Rad));

    struct Kind { public string Name; public float[] Away, Pitch, Fov; public float Reach, Tall, TallLow, TallHigh; public bool Behind; }

    static readonly Kind[] Kinds =
    {
        new Kind { Name = "hero", Away = new[] { 2.3f, 3f, 3.9f }, Pitch = new[] { -7f, 0f, 7f, 15f }, Fov = new[] { 30f, 44f, 58f }, Reach = 2.4f, Tall = .54f, TallLow = .36f, TallHigh = .76f },
        new Kind { Name = "group", Away = new[] { 4.2f, 5.4f, 7f }, Pitch = new[] { -1f, 6f, 14f, 24f }, Fov = new[] { 32f, 46f, 58f }, Reach = 4.6f, Tall = .35f, TallLow = .22f, TallHigh = .52f },
        new Kind { Name = "wide", Away = new[] { 7.5f, 10f, 13.5f }, Pitch = new[] { 2f, 8f, 16f, 27f }, Fov = new[] { 40f, 54f, 66f }, Reach = 9f, Tall = .18f, TallLow = .10f, TallHigh = .30f },
        new Kind { Name = "vista", Away = new[] { 14f, 19f, 26f }, Pitch = new[] { 7f, 15f, 25f }, Fov = new[] { 44f, 60f }, Reach = 14f, Tall = .10f, TallLow = .055f, TallHigh = .17f },
        // (what a player sees: behind somebody on the run, the way ahead before them)
        new Kind { Name = "chase", Away = new[] { 3.8f, 4.8f, 6f }, Pitch = new[] { 5f, 11f, 18f }, Fov = new[] { 40f, 60f }, Reach = 2f, Tall = .34f, TallLow = .22f, TallHigh = .5f, Behind = true },
    };

    static float Hat(float v, float low, float best, float high)
    {
        if (v <= low * .6f || v >= high * 1.35f) return 0f;
        if (v < low) return .5f * (v - low * .6f) / (low * .4f);
        if (v > high) return .5f * (1f - (v - high) / (high * .35f));
        return v < best ? .5f + .5f * (v - low) / Mathf.Max(1e-3f, best - low) : .5f + .5f * (high - v) / Mathf.Max(1e-3f, high - best);
    }

    // What a camera there would have in its picture, by the places of the pieces alone.
    void Judge(View v, in Kind kind)
    {
        float tan = Mathf.Tan(v.Fov * .5f * Mathf.Deg2Rad), wide = tan * 16f / 9f, score = 0f, biggest = 0f, left = 0f, right = 0f, looks = .5f;
        var back = Quaternion.Inverse(v.Turn);
        bool white = false, black = false;
        int seen = 0;
        foreach (var b in bodies)
        {
            var local = back * (b.At - v.Eye);
            if (local.z < .35f) { if (local.magnitude < 1.3f) score -= 1.5f; continue; }
            float x = local.x / (local.z * wide), y = local.y / (local.z * tan), tall = b.Tall / (2f * local.z * tan), half = tall * .32f;
            bool inside = Mathf.Abs(x) < .93f && y < .92f && y > -.9f;
            if (!inside)
            {
                if (tall > .2f && Mathf.Abs(x) < 1.25f && Mathf.Abs(y) < 1.4f) score -= 1.2f * Mathf.Clamp01(tall / .5f);   // half a body at the edge
                continue;
            }
            if (Mathf.Abs(x) + half > 1f || Mathf.Abs(y) + tall > 1.02f) score -= .8f * Mathf.Clamp01(tall / .3f);
            float w = Mathf.Clamp01(tall / (kind.Tall * .75f));
            if (tall < .035f) continue;
            seen++;
            if (b.Team == 0) white = true; else black = true;
            float face = .5f - .5f * Vector3.Dot(b.Face, v.Turn * Vector3.forward);   // 1: looks into the lens
            if (tall > biggest) { biggest = tall; looks = face; }
            score += w * (.55f + .55f * (kind.Behind ? .5f : face) + .9f * b.Worth) * (1.1f - .4f * Mathf.Abs(x));
            if (x < 0f) left += w; else right += w;
        }
        score += 2.2f * Hat(biggest, kind.TallLow, kind.Tall, kind.TallHigh);
        if (!kind.Behind) score += 1.6f * (looks - .5f);
        if (white && black) score += 1.1f;
        if (left + right > 0f) score += .8f * (1f - Mathf.Abs(left - right) / (left + right));
        if (seen < 2) score -= 3f;
        v.Seen = seen;
        v.Both = white && black;
        v.Biggest = biggest;
        v.Score = score;
    }

    // And by what stands in the way: walls before the lens, pieces behind something, the sky over it all.
    void Check(View v)
    {
        if (Physics.CheckSphere(v.Eye, .3f, ~0, QueryTriggerInteraction.Ignore) || CameraSolids.Touches(v.Eye, .3f)) { v.Score = -99f; return; }
        var back = Quaternion.Inverse(v.Turn);
        foreach (var b in bodies)
        {
            var local = back * (b.Head - v.Eye);
            if (local.z < .35f || local.z > 40f) continue;
            if (Hidden(v.Eye, b.Head) && Hidden(v.Eye, b.At)) v.Score -= .9f;
        }
        float tan = Mathf.Tan(v.Fov * .5f * Mathf.Deg2Rad), wide = tan * 16f / 9f;
        int near = 0, open = 0, far = 0, all = 0;
        for (int i = -4; i <= 4; i++)
            for (int j = -2; j <= 2; j++)
            {
                var dir = v.Turn * new Vector3(i * .235f * wide, j * .44f * tan, 1f).normalized;
                all++;
                float met = First(v.Eye, dir, 400f);
                if (met >= 400f) open++;
                else if (met < Mathf.Min(1.5f, v.Away * .35f)) near++;
                else if (met > v.Away * 2.2f) far++;
            }
        float n = near / (float)all, o = open / (float)all, f = far / (float)all;
        v.Extra = Worth(v, true);
        v.Score += v.Extra;
        v.Score -= 5f * n;
        v.Score += 1.3f * Mathf.Clamp01((f + o) / .45f);                            // the place behind them has depth
        v.Score += .9f * Mathf.Clamp01(o / .14f) - 2.2f * Mathf.Max(0f, o - .5f);   // some sky, not only sky
    }

    // The course's own machines and animals, and the places asked for with -storeSee: how well a camera there has them in its picture.
    float Worth(View v, bool clear = false)
    {
        float tan = Mathf.Tan(v.Fov * .5f * Mathf.Deg2Rad), wide = tan * 16f / 9f, sum = 0f, asked = 0f;
        var back = Quaternion.Inverse(v.Turn);
        foreach (var place in Sights)
        {
            var local = back * (place - v.Eye);
            if (local.z < 3f || Mathf.Abs(local.x) > .85f * local.z * wide || Mathf.Abs(local.y) > .8f * local.z * tan) continue;
            float length = local.magnitude;
            asked += !clear || First(v.Eye, (place - v.Eye) / length, length) > length - 4f ? 2.4f : .5f;
        }
        foreach (var t in things)
        {
            var local = back * (t.At - v.Eye);
            if (local.z < 1.2f) continue;
            float x = Mathf.Abs(local.x) / (local.z * wide), y = Mathf.Abs(local.y) / (local.z * tan), tall = t.Size / (2f * local.z * tan);
            if (x > .9f || y > .9f || tall < .05f || tall > 1.5f) continue;
            if (clear)
            {
                float length = local.magnitude;
                if (First(v.Eye, (t.At - v.Eye) / length, length) < length - t.Size * .8f - .4f) continue;
            }
            sum += t.Weight * Mathf.Clamp01(tall / .24f) * (1.15f - .5f * Mathf.Max(x, y));
        }
        return Mathf.Min(sum, 2.4f) + Mathf.Min(asked, 4.8f);
    }

    struct Thing { public Vector3 At; public float Size, Weight; public string Name; }
    readonly List<Thing> things = new List<Thing>();
    readonly Dictionary<Renderer, (Vector3 at, Quaternion turn, float when)> stood = new Dictionary<Renderer, (Vector3, Quaternion, float)>();
    float nextStir;

    // Everything of the course that moves, as it stands now: compared with half a second ago. Animals count even when they stand.
    void Stir()
    {
        if (Time.time < nextStir) return;
        nextStir = Time.time + .4f;
        things.Clear();
        var found = new List<Thing>();
        foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (!r.enabled || r.isPartOfStaticBatch || !(r is MeshRenderer || r is SkinnedMeshRenderer)) continue;
            var box = r.bounds;
            float size = Mathf.Max(box.size.x, Mathf.Max(box.size.y, box.size.z));
            if (size < .7f || size > 13f) continue;
            bool near = false;
            foreach (var p in pawns) if (p != null && p.Hips != null && (p.Hips.position - box.center).sqrMagnitude < 900f) { near = true; break; }
            if (!near) continue;
            var turn = r.transform.rotation;
            bool moves = false;
            if (stood.TryGetValue(r, out var was) && Time.time - was.when < 1.5f)
                moves = (box.center - was.at).magnitude > .35f * (Time.time - was.when) || Quaternion.Angle(turn, was.turn) > 9f * (Time.time - was.when);
            stood[r] = (box.center, turn, Time.time);
            bool alive = r is SkinnedMeshRenderer;
            if (!moves && !alive) continue;
            var called = r.name.ToLowerInvariant();
            if (Array.Exists(Idle, called.Contains)) continue;
            if (r.GetComponentInParent<RagdollPawn>() != null || r.GetComponentInParent<PawnRushSkillFx>() != null || r.GetComponentInParent<SwordFightSkillFx>() != null || r.transform.root == cam.transform.root) continue;
            found.Add(new Thing { Name = r.name, At = box.center, Size = size, Weight = (moves ? 1f : .55f) * Mathf.Clamp(size / 1.6f, .5f, 1.2f) });
        }
        foreach (var t in found.OrderByDescending(t => t.Weight * t.Size))
            if (things.Count < 40 && things.TrueForAll(o => Vector3.Distance(o.At, t.At) > Mathf.Max(1.2f, o.Size * .5f))) { things.Add(t); met[t.Name] = met.TryGetValue(t.Name, out int n) ? n + 1 : 1; }
    }

    readonly Dictionary<string, int> met = new Dictionary<string, int>();
    static readonly string[] Idle = { "halo", "glow", "shaft", "beam", "mark", "rope", "chain", "cloud", "dust", "smoke", "spark", "petal", "leaf", "mote", "water", "foam", "splash", "ripple", "wave", "steam", "shadow", "arrow", "flag", "banner", "ribbon", "curtain", "sky", "flame", "fire", "light", "fx", "trail", "cloth" };

    // Words and the flat parts of effects stand square to the game's camera: for a picture from elsewhere they are turned to that.
    readonly List<(Transform t, Quaternion own, bool aimed)> cards = new List<(Transform, Quaternion, bool)>();
    Quaternion faced;

    void Cards()
    {
        cards.Clear();
        faced = cam.transform.rotation;
        var ahead = faced * Vector3.forward;
        var from = cam.transform.position;
        const float same = .99998f;   // (a third of a degree)
        foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (!r.enabled || r.isPartOfStaticBatch || r is SkinnedMeshRenderer) continue;
            var t = r.transform;
            bool square = Mathf.Abs(Vector3.Dot(t.forward, ahead)) > same;
            bool aimed = !square && Vector3.Dot(t.forward, (t.position - from).normalized) > same && Mathf.Abs(Vector3.Dot(t.right, Vector3.up)) < .01f;
            if (!square && !aimed) continue;
            if (square) while (t.parent != null && Mathf.Abs(Vector3.Dot(t.parent.forward, ahead)) > same) t = t.parent;
            if (t.IsChildOf(cam.transform) || cam.transform.IsChildOf(t) || t.GetComponentInChildren<Rigidbody>() != null) continue;
            if (!cards.Exists(c => c.t == t)) cards.Add((t, t.rotation, aimed));
        }
    }

    void Face(View v)
    {
        var by = v.Turn * Quaternion.Inverse(faced);
        foreach (var (t, own, aimed) in cards)
            if (t != null) t.rotation = aimed ? Quaternion.LookRotation(t.position - v.Eye) : by * own;
    }

    void Unface() { foreach (var (t, own, _) in cards) if (t != null) t.rotation = own; }

    Vector3[] sights;
    Vector3[] Sights => sights ?? (sights = (CfStoreShots.Arg("-storeSee") ?? "").Split(';').Select(p => p.Trim().Split(' ')).Where(p => p.Length == 3)
        .Select(p => new Vector3(float.Parse(p[0], CultureInfo.InvariantCulture), float.Parse(p[1], CultureInfo.InvariantCulture), float.Parse(p[2], CultureInfo.InvariantCulture))).ToArray());

    bool Hidden(Vector3 eye, Vector3 at)
    {
        var d = at - eye;
        float length = d.magnitude;
        return length > .5f && First(eye, d / length, length - .45f) < length - .45f;
    }

    // The first thing on a line that is no piece.
    float First(Vector3 eye, Vector3 dir, float reach)
    {
        int n = Physics.RaycastNonAlloc(eye, dir, hits, reach, ~0, QueryTriggerInteraction.Ignore);
        float best = reach;
        for (int i = 0; i < n; i++)
        {
            if (hits[i].distance >= best || hits[i].collider == null) continue;
            if (hits[i].collider.GetComponentInParent<RagdollPawn>() != null) continue;
            best = hits[i].distance;
        }
        return best;
    }

    List<View> Places(Vector3? asked, string what)
    {
        // whom the picture is about: where it happened, the thickest knot of both sides, the piece in the best trouble
        var about = new List<Vector3>();
        if (asked.HasValue && bodies.Any(b => Vector3.Distance(b.At, asked.Value) < 6f)) about.Add(asked.Value);
        foreach (var b in bodies.OrderByDescending(b => bodies.Sum(o => Mathf.Max(0f, 1f - Vector3.Distance(o.At, b.At) / 7f) * (o.Team == b.Team ? 1f : 1.4f))).Take(6))
            if (about.Count < 2 && about.All(a => Vector3.Distance(a, b.At) > 4f)) about.Add(b.At);
        foreach (var b in bodies.OrderByDescending(b => b.Worth).Take(4))
            if (about.Count < 3 && about.All(a => Vector3.Distance(a, b.At) > 3f)) about.Add(b.At);
        var all = new List<View>();
        foreach (var b in bodies)
        {
            var run = Flat(b.Pawn.Hips.linearVelocity);
            if (run.magnitude < 2.2f) continue;
            var kind = Kinds.First(k => k.Behind);
            float heading = Mathf.Atan2(run.x, run.z) * Mathf.Rad2Deg;
            foreach (float fov in kind.Fov)
                foreach (float near in kind.Away)
                    foreach (float pitch in kind.Pitch)
                        for (int y = -2; y <= 2; y++)
                        {
                            float away = near * (fov < 50f ? 1.55f : 1f);
                            var turn = Quaternion.Euler(pitch + Between(-2f, 2f), heading + y * 9f + Between(-3f, 3f), 0f);
                            var focus = b.At + Vector3.up * (b.Tall * .45f) + turn * Vector3.right * Between(-.7f, .7f);
                            var v = new View { Kind = kind.Name, What = what, Focus = focus, Turn = turn, Fov = fov, Away = away, Eye = focus + turn * Vector3.back * away };
                            Judge(v, kind);
                            all.Add(v);
                        }
        }
        foreach (var centre in about)
            for (int k = 0; k < Kinds.Length; k++)
            {
                var kind = Kinds[k];
                if (kind.Behind) continue;
                Vector3 sum = Vector3.zero;
                float weight = 0f;
                foreach (var b in bodies)
                {
                    float d = Vector3.Distance(b.At, centre);
                    if (d > kind.Reach) continue;
                    float w = 1f + Mathf.Max(0f, b.Worth) - d / (kind.Reach * 1.5f);
                    sum += b.At * w;
                    weight += w;
                }
                var middle = weight > 0f ? sum / weight : centre;
                float start = Between(0f, 22.5f);
                foreach (float away in kind.Away)
                    foreach (float pitch in kind.Pitch)
                        foreach (float fov in kind.Fov)
                            for (int y = 0; y < 16; y++)
                            {
                                float yaw = start + y * 22.5f + Between(-7f, 7f), p = pitch + Between(-3f, 3f), a = away * Further(fov) * Between(.9f, 1.1f);
                                var turn = Quaternion.Euler(p, yaw, 0f);
                                float side = Between(-.16f, .16f), up = Between(-.02f, .2f), tan = Mathf.Tan(fov * .5f * Mathf.Deg2Rad);
                                var focus = middle + turn * Vector3.right * (side * a * tan * 1.78f) + Vector3.up * (up * a * tan);
                                var v = new View { Kind = kind.Name, What = what, Focus = focus, Turn = turn, Fov = fov, Away = a, Eye = focus + turn * Vector3.back * a };
                                Judge(v, kind);
                                all.Add(v);
                            }
            }
        // the walls, for the best of each kind only
        var clear = new List<View>();
        for (int k = 0; k < Kinds.Length; k++)
        {
            var kind = Kinds[k];
            foreach (var v in all.Where(v => v.Kind == kind.Name).OrderByDescending(v => v.Score + Worth(v)).Take(90))
            {
                float free = OrbitCamera.Free(v.Focus, v.Turn * Vector3.back, v.Away, .22f, null, hits);
                if (free < v.Away * .97f)
                {
                    if (free < v.Away * .62f) continue;
                    v.Away = free;
                    v.Eye = v.Focus + v.Turn * Vector3.back * free;
                    Judge(v, kind);
                }
                Check(v);
                if (v.Score > 0f) clear.Add(v);
            }
        }
        // the tries: a third of each kind, no two from nearly the same place
        var chosen = new List<View>();
        for (int k = 0; k < Kinds.Length; k++)
        {
            int n = 0;
            foreach (var v in clear.Where(v => v.Kind == Kinds[k].Name).OrderByDescending(v => v.Score))
            {
                if (chosen.Any(c => c.Kind == v.Kind && Vector3.Distance(c.Eye, v.Eye) < v.Away * .3f && Quaternion.Angle(c.Turn, v.Turn) < 16f)) continue;
                chosen.Add(v);
                if (++n >= Mathf.Max(1, tries / Kinds.Length)) break;
            }
        }
        return chosen;
    }

    // ---------------------------------------------------------------- what the small picture itself says

    static readonly Color32[] Paints =
    {
        new Color32(255, 0, 255, 255), new Color32(0, 255, 255, 255), new Color32(255, 255, 0, 255), new Color32(255, 0, 0, 255), new Color32(0, 255, 0, 255), new Color32(0, 0, 255, 255),
        new Color32(255, 0, 128, 255), new Color32(128, 0, 255, 255), new Color32(0, 128, 255, 255), new Color32(0, 255, 128, 255), new Color32(128, 255, 0, 255), new Color32(255, 128, 0, 255),
    };
    Material[] paints;

    // The pieces in plain colours, everything else as it is: which of them are really in the picture, how large, and cut by its edge or not.
    void Count(View v)
    {
        if (paints == null)
        {
            var shader = LitMaterials.Unlit;
            paints = shader == null ? new Material[0] : Paints.Select(c => new Material(shader) { color = c }).ToArray();
        }
        if (paints.Length == 0) return;
        var worn = new List<(SkinnedMeshRenderer skin, Material[] own)>();
        for (int i = 0; i < bodies.Count; i++)
        {
            var skin = bodies[i].Pawn.skin;
            if (skin == null) continue;
            var own = skin.sharedMaterials;
            worn.Add((skin, own));
            skin.sharedMaterials = Enumerable.Repeat(paints[i % paints.Length], Mathf.Max(1, own.Length)).ToArray();
        }
        bool post = lens.renderPostProcessing;
        var smooth = lens.antialiasing;
        lens.renderPostProcessing = false;
        lens.antialiasing = AntialiasingMode.None;
        Draw(flat);
        lens.renderPostProcessing = post;
        lens.antialiasing = smooth;
        foreach (var (skin, own) in worn) skin.sharedMaterials = own;
        Read(flat, flatPicture);
        if (CfStoreShots.Arg("-storeProof") != null && moments <= 2) File.WriteAllBytes(Path.Combine(Folder, $"proof_{moments}_{v.Kind}_{v.Score:0.0}.jpg"), flatPicture.EncodeToJPG(90));
        var px = flatPicture.GetPixels32();
        int w = flat.width, h = flat.height, n = bodies.Count;
        int[] area = new int[n], low = new int[n], high = new int[n], left = new int[n], right = new int[n];
        for (int i = 0; i < n; i++) { low[i] = h; left[i] = w; high[i] = -1; right[i] = -1; }
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var c = px[y * w + x];
                for (int i = 0; i < n && i < Paints.Length; i++)
                {
                    var q = Paints[i];
                    if (Mathf.Abs(c.r - q.r) > 26 || Mathf.Abs(c.g - q.g) > 26 || Mathf.Abs(c.b - q.b) > 26) continue;
                    area[i]++;
                    if (y < low[i]) low[i] = y;
                    if (y > high[i]) high[i] = y;
                    if (x < left[i]) left[i] = x;
                    if (x > right[i]) right[i] = x;
                    break;
                }
            }
        int seen = 0;
        bool white = false, black = false;
        float biggest = 0f, filled = 0f, cut = 0f, most = 0f, drama = 0f;
        for (int i = 0; i < n; i++)
        {
            float a = area[i] / (float)(w * h);
            if (a < (v.Kind == "vista" ? .0003f : .0009f)) continue;
            seen++;
            if (bodies[i].Team == 0) white = true; else black = true;
            biggest = Mathf.Max(biggest, (high[i] - low[i] + 1) / (float)h);
            filled += a;
            most = Mathf.Max(most, a);
            drama += Mathf.Max(0f, bodies[i].Worth) * Mathf.Clamp01(a / .012f);
            if (a > .004f && (low[i] <= 0 || left[i] <= 0 || right[i] >= w - 1 || high[i] >= h - 1)) cut += Mathf.Clamp01(a / .05f);
        }
        v.Seen = seen;
        v.Both = white && black;
        v.Biggest = biggest;
        var kind = Kinds.First(k => k.Name == v.Kind);
        v.Score = v.Score * .45f + 1.6f * Hat(biggest, kind.TallLow, kind.Tall, kind.TallHigh) + .42f * Mathf.Min(seen, 8) + (v.Both ? 1f : 0f) + .7f * Mathf.Min(drama, 3f) - 1.6f * cut
                  - 7f * Mathf.Max(0f, most - .24f) + 3f * Mathf.Min(filled, .2f);
        if (seen < 2) v.Score -= 4f;
        v.Score += .6f * v.Extra;
    }

    void Light(View v)
    {
        Read(probe, probePicture);
        var px = probePicture.GetPixels32();
        double sum = 0, square = 0, colour = 0;
        int dark = 0, blown = 0, n = 0;
        for (int i = 0; i < px.Length; i += 3)
        {
            var c = px[i];
            float l = (.2126f * c.r + .7152f * c.g + .0722f * c.b) / 255f, top = Mathf.Max(c.r, Mathf.Max(c.g, c.b)) / 255f, low = Mathf.Min(c.r, Mathf.Min(c.g, c.b)) / 255f;
            sum += l;
            square += l * l;
            colour += top - low;
            if (l < .05f) dark++;
            if (l > .97f) blown++;
            n++;
        }
        float mean = (float)(sum / n), spread = Mathf.Sqrt(Mathf.Max(0f, (float)(square / n) - mean * mean));
        v.Light = mean;
        v.Colour = (float)(colour / n);
        float night = v.What != null && v.What.StartsWith("ult", StringComparison.Ordinal) ? .55f : .2f;   // (an ultimate turns the board to night)
        v.Detail = probePicture.EncodeToJPG(75).Length / (float)px.Length;   // (what there is to look at, by how little it can be squeezed)
        v.Score += 3f * Mathf.Min(v.Colour, .35f) + 2f * Mathf.Min(spread, .25f) + 2.4f * Mathf.Clamp01((v.Detail - .10f) / .20f) - 3f * Mathf.Max(0f, dark / (float)n - night) - 3f * Mathf.Max(0f, blown / (float)n - .2f) - 4f * Mathf.Max(0f, .22f - mean);
    }

    // ---------------------------------------------------------------- the pictures

    bool Take()
    {
        var main = Camera.main;
        if (main == null) return false;
        if (main != cam)
        {
            cam = main;
            foreach (var script in cam.GetComponents<MonoBehaviour>())
                if (!(script is UniversalAdditionalCameraData)) script.enabled = false;
            lens = cam.GetUniversalAdditionalCameraData();
            lens.renderPostProcessing = true;
            lens.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            lens.antialiasingQuality = AntialiasingQuality.High;
            GameShafts.CaptureCamera = cam;   // the light shafts, drawn for the screen only otherwise
        }
        return true;
    }

    void Quality()
    {
        var pipe = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        int samples = pipe != null ? Mathf.Max(4, pipe.msaaSampleCount) : 4;
        // (the pipeline draws the scene itself in the format of the texture it is asked for: in 8 bits all light over 1 is cut off before the
        // tone mapping and the bloom see it, and white stone in the sun turns flat grey. So: drawn in half floats, then put into 8 bits.)
        RenderTexture Target(string size, int s) { var n = size.Split('x').Select(int.Parse).ToArray(); var t = new RenderTexture(n[0], n[1], 24, RenderTextureFormat.ARGBHalf) { antiAliasing = s }; t.Create(); return t; }
        big = Target(CfStoreShots.Arg("-storeSize") ?? "3840x2160", samples);
        small = Target("640x360", 1);
        probe = Target("384x216", 1);
        flat = Target("384x216", 1);
        bigPicture = new Texture2D(big.width, big.height, TextureFormat.RGB24, false);
        smallPicture = new Texture2D(small.width, small.height, TextureFormat.RGB24, false);
        probePicture = new Texture2D(probe.width, probe.height, TextureFormat.RGB24, false);
        flatPicture = new Texture2D(flat.width, flat.height, TextureFormat.RGB24, false);
        Note($"quality level {QualitySettings.GetQualityLevel()} of {string.Join("/", QualitySettings.names)}, LOD bias {QualitySettings.lodBias}"
             + (pipe != null ? $", MSAA {pipe.msaaSampleCount} (pictures {samples}), render scale {pipe.renderScale}, shadows {pipe.shadowDistance} m in {pipe.shadowCascadeCount} cascades, map {pipe.mainLightShadowmapResolution}" : "")
             + string.Concat(new[] { "preset", "shadow", "aa", "detail" }.Where(i => PlayerPrefs.HasKey("cf.s2." + i)).Select(i => $", {i} {PlayerPrefs.GetFloat("cf.s2." + i)}"))
             + $"; pictures {big.width}x{big.height}");
    }

    void Draw(RenderTexture target)
    {
        var request = new RenderPipeline.StandardRequest { destination = target };
        if (RenderPipeline.SupportsRenderRequest(cam, request)) RenderPipeline.SubmitRenderRequest(cam, request);
    }

    static void Read(RenderTexture target, Texture2D picture)
    {
        var active = RenderTexture.active;
        var plain = RenderTexture.GetTemporary(target.width, target.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(target, plain);
        RenderTexture.active = plain;
        picture.ReadPixels(new Rect(0f, 0f, target.width, target.height), 0, 0, false);
        RenderTexture.active = active;
        RenderTexture.ReleaseTemporary(plain);
    }

    void Stand(View v)
    {
        cam.transform.SetPositionAndRotation(v.Eye, v.Turn);
        cam.fieldOfView = v.Fov;
        cam.nearClipPlane = .1f;
        Face(v);
    }

    sealed class Shot { public string Name; public float At; public View View; public int Moment; }
    readonly List<Shot> shots = new List<Shot>();

    void Shoot(Vector3? asked, string what, float t)
    {
        lastMoment = Time.time;
        Bodies();
        if (bodies.Count < 2) return;
        moments++;
        Cards();
        var chosen = Places(asked, what);
        foreach (var v in chosen)
        {
            Stand(v);
            Draw(probe);   // (what a jump of the camera changes - levels of detail, culling - settles in this one)
            Light(v);
            Count(v);
        }
        var taken = new List<View>();
        var best = chosen.Where(v => v.Score >= 4f).OrderByDescending(v => v.Score).ToList();
        foreach (var v in Kinds.Select(k => best.FirstOrDefault(v => v.Kind == k.Name)).Where(v => v != null).Concat(best))   // one of each kind, then the best of the rest
        {
            if (taken.Count >= per) break;
            if (taken.Contains(v) || taken.Count(x => x.Kind == v.Kind) >= 2) continue;
            if (taken.Any(x => Vector3.Distance(x.Eye, v.Eye) < Mathf.Min(x.Away, v.Away) * .5f && Quaternion.Angle(x.Turn, v.Turn) < 30f)) continue;
            taken.Add(v);
        }
        foreach (var v in taken)
        {
            Stand(v);
            Draw(small);
            Draw(big);
            pictures++;
            string name = pictures.ToString("0000", CultureInfo.InvariantCulture) + "_" + v.Kind;
            Read(big, bigPicture);
            File.WriteAllBytes(Path.Combine(Folder, name + ".jpg"), bigPicture.EncodeToJPG(96));
            Graphics.Blit(big, small);
            Read(small, smallPicture);
            File.WriteAllBytes(Path.Combine(Folder, "small_" + name + ".jpg"), smallPicture.EncodeToJPG(84));
            shots.Add(new Shot { Name = name, At = t, View = v, Moment = moments });
        }
        Unface();
        Trim(keep * 2);
    }

    // The best stay, no more than two of one moment, and not everything from the same seconds.
    void Trim(int most)
    {
        if (shots.Count <= most) return;
        var left = new List<Shot>(shots);
        var stay = new List<Shot>();
        var usual = shots.GroupBy(x => x.View.Kind).ToDictionary(g => g.Key, g => g.Average(x => x.View.Score) - (g.Key == "hero" ? 1.2f : g.Key == "chase" ? 1f : g.Key == "group" ? .7f : 0f));
        while (stay.Count < most && left.Count > 0)
        {
            Shot best = null;
            float top = float.MinValue;
            foreach (var s in left)
            {
                float score = s.View.Score - usual[s.View.Kind];
                foreach (var o in stay)
                {
                    if (o.Moment == s.Moment) score -= o.View.Kind == s.View.Kind ? 2.5f : 1.1f;
                    else if (Mathf.Abs(o.At - s.At) < 1.2f) score -= o.View.Kind == s.View.Kind ? .8f : .35f;
                }
                if (score > top) { top = score; best = s; }
            }
            stay.Add(best);
            left.Remove(best);
        }
        foreach (var s in left)
        {
            File.Delete(Path.Combine(Folder, s.Name + ".jpg"));
            File.Delete(Path.Combine(Folder, "small_" + s.Name + ".jpg"));
            shots.Remove(s);
        }
    }

    // Between the pictures the camera keeps near the pieces: what follows it (a room's light, the places that are drawn) is then right.
    void Trail()
    {
        RagdollPawn lead = null;
        float most = float.MinValue;
        foreach (var p in pawns)
        {
            if (p == null || p.Hips == null) continue;
            float near = 0f;
            foreach (var q in pawns) if (q != null && q.Hips != null) near += Mathf.Max(0f, 1f - Vector3.Distance(p.Hips.position, q.Hips.position) / 8f);
            if (near > most) { most = near; lead = p; }
        }
        if (lead == null) return;
        Vector3 sum = Vector3.zero;
        int n = 0;
        foreach (var p in pawns)
            if (p != null && p.Hips != null && Vector3.Distance(p.Hips.position, lead.Hips.position) < 8f) { sum += p.Hips.position; n++; }
        var middle = sum / n + Vector3.up * .8f;
        var way = Flat(lead.Hips.linearVelocity).sqrMagnitude > 1f ? Flat(lead.Hips.linearVelocity).normalized : Flat(lead.Facing).normalized;
        if (way.sqrMagnitude < .1f) way = Vector3.forward;
        var turn = Quaternion.LookRotation((way + Vector3.down * .25f).normalized);
        float free = OrbitCamera.Free(middle, turn * Vector3.back, 5f, .25f, null, hits);
        cam.transform.SetPositionAndRotation(middle + turn * Vector3.back * Mathf.Max(.5f, free), turn);
    }

    void LateUpdate()
    {
        if (!going || over || !Take()) return;
        float t = Time.time - goAt;
        Look();
        if (t > to || (sword && game.Match.Phase == SwordPhase.Result)) { Finish(); return; }
        if (pawns.Count == 0) return;
        Stir();
        ahead.RemoveAll(m => Time.time - m.At > .12f);   // (missed: another picture was taken just then)
        if (t < from) { Trail(); return; }
        if (Time.time - lastMoment >= gap)
        {
            int best = -1;
            for (int i = 0; i < ahead.Count; i++)
                if (Time.time >= ahead[i].At && (best < 0 || ahead[i].Worth > ahead[best].Worth)) best = i;
            if (best >= 0)
            {
                var m = ahead[best];
                ahead.RemoveAt(best);
                Shoot(m.Where, m.What, t);
                nextStill = Mathf.Max(nextStill, t + every * .6f);
            }
            else if (t >= nextStill)
            {
                nextStill = t + every;
                Shoot(null, "-", t);
            }
        }
        Trail();
    }

    void Finish()
    {
        if (over) return;
        over = true;
        int made = pictures;
        Trim(keep);
        var list = new StringBuilder("picture,second,kind,score,pieces,both teams,biggest,light,colour,detail,what,eye,turn,fov\n");
        foreach (var s in shots.OrderBy(s => s.Name, StringComparer.Ordinal))
        {
            var e = s.View.Turn.eulerAngles;
            list.Append(FormattableString.Invariant($"{s.Name},{s.At:0.00},{s.View.Kind},{s.View.Score:0.0},{s.View.Seen},{(s.View.Both ? "yes" : "no")},{s.View.Biggest:0.00},{s.View.Light:0.00},{s.View.Colour:0.00},{s.View.Detail:0.00},{(s.View.What ?? "").Replace(',', ' ')},{s.View.Eye.x:0.0} {s.View.Eye.y:0.0} {s.View.Eye.z:0.0},{e.x:0} {e.y:0},{s.View.Fov:0}\n"));
        }
        File.WriteAllText(Path.Combine(Folder, "pictures.csv"), list.ToString());
        Note($"moments {moments}, pictures {made}, kept {shots.Count}; of the course, moving near them: " + (met.Count == 0 ? "nothing" : string.Join(", ", met.OrderByDescending(m => m.Value).Take(14).Select(m => m.Key + " " + m.Value))));
        Note("done");
        Application.Quit(pictures > 0 ? 0 : 1);
    }

    void OnApplicationQuit() { if (going) Finish(); }
}

// The bots' hands: after SwordFightGame (-90), before the skills (-75) and the swords (-60), as SwordBotRunner has it.
[DefaultExecutionOrder(-80)]
public sealed class CfStoreSwordHands : MonoBehaviour
{
    public Action Step;
    void FixedUpdate() => Step?.Invoke();
}
