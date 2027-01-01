// 2026-12-29: 개편판 (SwordVariant.Trio, Core/SwordVariants.cs) - the user's skill rework
// (Docs/GameModes/SwordFight/SKILL_REWORK_PLAN_v0.1.md), since 2027-01-01 the only Sword Fight there is (the user: "응 확정판은 지우고
// 개편판으로 전체 세팅 해줘"). Its own program beside NetworkCoreTests (Tools/Test-NetworkCore.ps1 runs both).
// Core only: nothing here has been seen in Unity.
using System;
using ChessFight.Network;

public static class SwordTrioTests
{
    static int passed;
    static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    static void Test(string name, Action test) { test(); passed++; Console.WriteLine("PASS " + name); }
    static bool Near(float a, float b) { return Math.Abs(a - b) < 1e-4f; }
    static bool About(float a, float b) { return Math.Abs(a - b) < 0.02f; }

    static byte[] Bytes(SwordWirePacket p)
    {
        var ms = new System.IO.MemoryStream();
        var w = new System.IO.BinaryWriter(ms);
        SwordWire.Write(w, p);
        w.Flush();
        return ms.ToArray();
    }

    static bool Read(byte[] b, SwordWirePacket q) { return Read(b, b.Length, q); }
    static bool Read(byte[] b, int length, SwordWirePacket q)
    {
        return SwordWire.Read(new System.IO.BinaryReader(new System.IO.MemoryStream(b, 0, length)), length, q);
    }

    // Two pieces (the second in the middle of its F skill) and a fallen strip of the floor: no third skill yet.
    static SwordWirePacket Packet()
    {
        var p = new SwordWirePacket { HostTimeMs = 4321, White = 2, Black = 5, Remaining = 123.4f };
        p.Fighters.Add(new SwordWireFighter { Ref = SkillWire.Ref(0, 0), Team = 1, Alive = true, Drawn = true, Wx = 0.2f, Wy = 0.1f, Wz = 0.9f, WRot = 0x12345678u,
            EdgeTarget = SkillWire.None });
        p.Fighters.Add(new SwordWireFighter { Ref = SkillWire.Ref(1, 2), Team = 0, Alive = true, Skill = true, Stage = 2, Detail = 1, StageTime = 0.2f, Cooldown = 1.5f,
            CooldownTotal = 7f, Dx = 1f, Px = 2f, Pz = -3f, PinCandidate = SkillWire.None, EdgeTarget = SkillWire.None });
        p.Collapses.Add(new SwordWireCollapse { Id = 3, By = SkillWire.Ref(1, 2), X0 = 5, Z0 = -1.5f, X1 = 7, Z1 = 1.5f, Ox = 1, Az = 1, Lx = 7, Age = 0.5f, Crack = 0.8f, Open = 5f });
        return p;
    }

    static void Third(SwordWirePacket p, int at, byte stage, float cooldown)
    {
        var f = p.Fighters[at];
        f.Third = true;
        f.ThirdStage = stage;
        f.ThirdCooldown = cooldown;
        f.ThirdCooldownTotal = 14f;
        f.ThirdDetail = 3;
        f.ThirdTarget = SkillWire.Ref(1, 0);
        f.ThirdTime = 0.37f;
        f.TDx = 0.6f; f.TDz = 0.8f;
        f.Tx = 4.5f; f.Ty = 0.01f; f.Tz = -6.25f;
        p.Fighters[at] = f;
    }

    static SwordMatchSettings Settings(SwordVariant v)
    {
        var s = new SwordMatchSettings();
        SwordRework.Apply(s, v);
        return s;
    }

    public static int Main()
    {
        try
        {
            Test("개편판: its switches, and the retired version's number is nobody's", () => {
                var trio = SwordRework.Preset(SwordVariant.Trio);
                Check(trio == (SwordFeature.TimeMatch | SwordFeature.DownDelay | SwordFeature.Ultimate | SwordFeature.UltGauge | SwordFeature.RushUlt | SwordFeature.Combo | SwordFeature.Third), "the switches: " + trio);
                Check((byte)SwordVariant.Classic == 0 && (byte)SwordVariant.Retouch == 1 && (byte)SwordVariant.Expansion == 2 && (byte)SwordVariant.Trio == 4, "the numbers on the wire");
                // 3 was the version of 2026-12-08 to 2027-01-01 (SwordVariant.Final): no match is set to it.
                Check(SwordRework.Preset((SwordVariant)3) == SwordFeature.None, "3 has no switches");
                var odd = Settings((SwordVariant)3);
                Check(odd.Variant == SwordVariant.Classic && !odd.Rework, "and a match is never set to it"); });

            Test("개편판's match: four minutes, more falls wins, no double points, F and E from the start, the Pawn Rush ultimate on the user's gauge (R1027)", () => {
                var s = Settings(SwordVariant.Trio);
                Check(s.Variant == SwordVariant.Trio && s.Rework && s.Duration == 240 && s.Target == 0 && s.DoubleSeconds == 0, "4:00, more falls wins");
                Check(SwordRework.Points(s, SwordPhase.Playing, 230) == 1 && !s.Has(SwordFeature.BoardMoves), "one point a fall, the board as it is");
                Check(((uint)s.Features & (1u << 9)) == 0 && !s.Has(SwordFeature.Hurt) && !s.Has(SwordFeature.SlowRise) && !s.Has(SwordFeature.Sway), "none of the three, no sway");
                Check(SwordRework.EdgeOpen(s, 0) && SwordRework.UltOpen(s, 0) && SwordRework.CooldownRate(s, 230) == 1f, "F, E and the gauge from the start");
                Check(s.Has(SwordFeature.Ultimate) && s.Has(SwordFeature.UltGauge) && s.Has(SwordFeature.RushUlt) && !s.Has(SwordFeature.UltBox) && !s.Has(SwordFeature.DeepUlt), "the ultimate");
                var t = s.Tune;
                Check(t.UltPerSecond == 0.1875f && t.UltPerHit == 1.5f && t.UltPerHurt == 1.125f && t.UltPerOut == 4.5f && t.UltPerFall == 3f, "the gauge");
                Check(SwordRework.Name(SwordVariant.Trio) == "개편판", "its name"); });

            Test("개편판: a knockdown lasts what the blow says, whatever the piece took before", () => {
                var s = Settings(SwordVariant.Trio);
                foreach (float hurt in new[] { 0f, 40f, 100f })
                {
                    Check(SwordRework.Down(s, hurt, 0.65f) == 0.65f, "0.65 s at " + hurt + ": " + SwordRework.Down(s, hurt, 0.65f));
                    Check(SwordRework.Down(s, hurt, 1.1f) == 1.1f, "a longer blow keeps its own seconds at " + hurt);
                    Check(SwordRework.Fly(s, hurt) == 1f, "and flies as far at " + hurt);
                }
                Check(SwordRework.Down(s, 100f, 0f) == 0f, "a blow that floors nobody still floors nobody"); });

            Test("개편판: a hit on a downed piece neither starts its count again nor adds to it", () => {
                var s = Settings(SwordVariant.Trio);
                Check(s.Tune.DownAdd == 0f && s.Tune.DownCap == 0f, "nothing to add");
                float granted = 0f, left = 0.6f;
                for (int i = 0; i < 12; i++)
                {
                    float count = SwordRework.DownAgain(s, left, 0.65f, ref granted);
                    Check(Near(count, Math.Max(0.05f, left)) && granted == 0f, "hit " + i + ": " + left + " s left stays " + count);
                    left = count - 0.05f;   // 0.05 s later the next hit
                }
                Check(Near(SwordRework.DownAgain(s, 0.2f, 1.1f, ref granted), 0.2f), "a longer blow does not lengthen it either");
                Check(Near(SwordRework.DownAgain(s, 0f, 0.65f, ref granted), 0.05f), "never a knockdown of no seconds");
                // Without the switch the count would start again every hit (Classic's way): why 개편판 keeps DownDelay on.
                var off = Settings(SwordVariant.Trio);
                SwordRework.Apply(off, SwordVariant.Trio, SwordRework.Preset(SwordVariant.Trio) & ~SwordFeature.DownDelay);
                Check(SwordRework.DownAgain(off, 0.2f, 0.65f, ref granted) == 0.65f, "with DownDelay off the count starts again"); });

            Test("개편판, 연계 베기: the cut within 1.5 s of a skill's hit throws 1.35 times as far; no other version has it", () => {
                var s = Settings(SwordVariant.Trio);
                Check(s.Has(SwordFeature.Combo) && s.Tune.ComboWindow == 1.5f && s.Tune.ComboPush == 1.35f, "the switch and its first numbers");
                Check(SwordRework.Combo(s, 0f) == 1.35f && SwordRework.Combo(s, 0.8f) == 1.35f && SwordRework.Combo(s, 1.5f) == 1.35f, "inside the window");
                Check(SwordRework.Combo(s, 1.51f) == 1f && SwordRework.Combo(s, 30f) == 1f, "too late: a cut as it is");
                Check(SwordRework.Combo(s, -1f) == 1f, "no skill before the cut: a cut as it is");
                Check(SwordRework.Combo(null, 0.2f) == 1f, "no settings: a cut as it is");
                foreach (var v in new[] { SwordVariant.Classic, SwordVariant.Retouch, SwordVariant.Expansion })
                {
                    var o = Settings(v);
                    Check(!o.Has(SwordFeature.Combo) && !o.Has(SwordFeature.Third) && SwordRework.Combo(o, 0.2f) == 1f, v + " cuts as it did");
                }
                var off = Settings(SwordVariant.Trio);
                SwordRework.Apply(off, SwordVariant.Trio, SwordRework.Preset(SwordVariant.Trio) & ~SwordFeature.Combo);
                Check(SwordRework.Combo(off, 0.2f) == 1f, "the switch off");
                s.Tune.ComboPush = 0.5f;
                Check(SwordRework.Combo(s, 0.2f) == 1f, "never a weaker cut"); });

            Test("개편판 on the wire: a client plays its host's version; the retired version and one nobody knows are refused", () => {
                var s = Settings(SwordVariant.Trio);
                var r = new SwordMatchRules(9, s); r.Add(1, 0); r.Add(2, 1);
                r.Advance(15.1); r.Advance(3.1); r.Advance(30);
                string text = SwordMatchWire.Encode(r.State(), id => (byte)id);
                SwordMatchState back = null;
                Check(text.Split('|').Length == 4 && SwordMatchWire.Decode(text, b => (ulong)b, out back) && back.Variant == SwordVariant.Trio, "the fourth part says it: " + text);
                var client = Settings(SwordVariant.Expansion);
                SwordRework.Adopt(client, back);
                Check(client.Variant == SwordVariant.Trio && client.Features == SwordRework.Preset(SwordVariant.Trio) && client.Duration == 240 && client.Target == 0, "a client that began with another version plays it");
                Check(client.Tune.DownAdd == 0f && client.Tune.DownCap == 0f, "with its numbers");
                string[] parts = text.Split('|');
                Check(parts[3].StartsWith("4,"), "the version's number: " + parts[3]);
                SwordMatchState none;
                string rest = parts[3].Substring(1);
                foreach (string number in new[] { "3", "5" })
                {
                    parts[3] = number + rest;
                    Check(!SwordMatchWire.Decode(string.Join("|", parts), b => (ulong)b, out none), "version " + number + " is refused");
                }
                var odd = new SwordMatchSettings();
                SwordRework.Apply(odd, (SwordVariant)5);
                Check(odd.Variant == SwordVariant.Classic && !odd.Rework, "and a match is never set to it"); });

            Test("the lobby's 소드 파이트 plays it, and no other key plays any of them", () => {
                Check(GameModes.SwordVariantOf("swordfight") == SwordVariant.Trio, "the lobby's key");
                Check(GameModes.SwordVariantOf(null) == SwordVariant.Classic && GameModes.SwordVariantOf(GameModes.KingRush.Key) == SwordVariant.Classic, "the others"); });

            Test("the third skill on the wire: after the collapses, each with its roster place - and a packet without one is byte for byte what it was", () => {
                var p = Packet();
                byte[] plain = Bytes(p);
                int whole = SwordWire.HeaderBytes + SwordWire.BaseBytes * 2 + SwordWire.SkillBytes + SwordWire.CollapseBytes;
                Check(plain.Length == whole && SwordWire.Size(p) == whole, "no third skill: the old length, " + plain.Length);
                Check(plain[10] == 0, "the header's sixth byte says nothing follows: " + plain[10]);
                var back = new SwordWirePacket();
                Check(Read(plain, back) && !back.Fighters[0].Third && !back.Fighters[1].Third && back.Fighters[1].ThirdTarget == SkillWire.None, "read, nobody with one");

                // Only cooling down: four bytes, and a count before them.
                Third(p, 1, 0, 7.3f);
                byte[] idle = Bytes(p);
                Check(idle.Length == whole + 1 + SwordWire.ThirdIdleBytes && SwordWire.Size(p) == idle.Length, "cooling down: +1 +4, " + idle.Length);
                for (int i = 0; i < whole; i++) Check(idle[i] == plain[i] || i == 10, "the old part is the old part, byte " + i);
                Check(idle[10] == 2, "the header says third skills follow: " + idle[10]);
                Check(idle[whole] == 1 && idle[whole + 1] == SkillWire.Ref(1, 2) && idle[whole + 2] == 0 && idle[whole + 3] == 73 && idle[whole + 4] == 140, "one: its place, stage 0, 7.3 s of 14 s");
                Check(Read(idle, back) && !back.Fighters[0].Third && back.Fighters[1].Third && back.Fighters[1].ThirdStage == 0, "read: the second piece's");
                Check(Near(back.Fighters[1].ThirdCooldown, 7.3f) && Near(back.Fighters[1].ThirdCooldownTotal, 14f), "its cooldown");
                Check(back.Fighters[1].Skill && back.Fighters[1].Stage == 2 && back.Collapses.Count == 1 && back.Collapses[0].Id == 3, "and everything before it as it was");

                // Running: its detail, target, time, way and point too. Both pieces.
                Third(p, 1, 2, 0f);
                Third(p, 0, 1, 0f);
                p.Finished = true;
                byte[] run = Bytes(p);
                Check(run.Length == whole + 1 + SwordWire.ThirdBytes * 2 && SwordWire.Size(p) == run.Length && SwordWire.ThirdBytes == 17, "two running: +1 +17 +17, " + run.Length);
                Check(run[10] == 3 && run[whole] == 2, "over, and two follow");
                Check(Read(run, back) && back.Finished && back.Fighters.Count == 2, "read");
                var a = back.Fighters[0]; var b = back.Fighters[1];
                Check(a.Third && a.ThirdStage == 1 && b.Third && b.ThirdStage == 2, "the stages");
                Check(b.ThirdDetail == 3 && b.ThirdTarget == SkillWire.Ref(1, 0) && Near(b.ThirdTime, 0.37f), "detail, target, time");
                Check(About(b.TDx, 0.6f) && About(b.TDy, 0f) && About(b.TDz, 0.8f), "its way: " + b.TDx + " " + b.TDy + " " + b.TDz);
                Check(About(b.Tx, 4.5f) && About(b.Ty, 0.01f) && About(b.Tz, -6.25f), "its point: " + b.Tx + " " + b.Ty + " " + b.Tz); });

            Test("the third skill on the wire: a packet that does not add up is refused", () => {
                var p = Packet();
                Third(p, 1, 2, 0f);
                byte[] good = Bytes(p);
                int whole = good.Length - 1 - SwordWire.ThirdBytes;
                var q = new SwordWirePacket();
                Check(Read(good, q), "the good one");
                for (int cut = 1; cut <= SwordWire.ThirdBytes + 1; cut++) Check(!Read(good, good.Length - cut, q), "cut short by " + cut);
                byte[] more = new byte[good.Length + 1];
                Array.Copy(good, more, good.Length);
                Check(!Read(more, q), "a byte too many");
                Func<int, byte, byte[]> with = (at, value) => { var c = (byte[])good.Clone(); c[at] = value; return c; };
                Check(!Read(with(10, 4), q) && !Read(with(10, 255), q), "a header flag nobody knows");
                Check(!Read(with(10, 0), q), "the flag off, and bytes after the collapses");
                Check(!Read(with(whole, 0), q), "the flag on and none follows");
                Check(!Read(with(whole, 3), q), "more third skills than pieces");
                Check(!Read(with(whole + 1, SkillWire.Ref(0, 5)), q), "a piece that is not in the packet");
                Check(!Read(with(whole + 2, 4), q), "a stage out of range");
                Check(Read(with(whole + 2, 3), q) && q.Fighters[1].ThirdStage == SwordWire.ThirdStages, "the last stage is read");
                // The same piece twice.
                Third(p, 0, 0, 3f);
                byte[] two = Bytes(p);
                int first = two.Length - SwordWire.ThirdBytes - SwordWire.ThirdIdleBytes;
                Check(two[first] == SkillWire.Ref(0, 0) && Read(two, q), "two pieces, read");
                two[first] = SkillWire.Ref(1, 2);
                Check(!Read(two, q), "the same piece twice"); });

            Test("the third skill on the wire: a crowded packet drops a piece's glow, then its third skill, then E, then F - the last pieces first", () => {
                var big = new SwordWirePacket();
                for (int i = 0; i < 12; i++)
                {
                    big.Fighters.Add(new SwordWireFighter { Ref = SkillWire.Ref(i % 2, i / 2), Alive = true, Skill = true, Edge = true, Glow = true, PinCandidate = SkillWire.None,
                        Carried = SkillWire.None, EdgeTarget = SkillWire.None });
                    Third(big, i, 2, 0f);
                }
                for (int i = 0; i < 6; i++) big.Collapses.Add(new SwordWireCollapse { Id = (byte)(i + 1), By = SkillWire.Ref(0, 0), X1 = 1, Z1 = 1 });
                int each = SwordWire.BaseBytes + SwordWire.SkillBytes + SwordWire.EdgeBytes + SwordWire.GlowBytes;
                Check(SwordWire.Size(big) == SwordWire.HeaderBytes + 12 * each + 6 * SwordWire.CollapseBytes + 1 + 12 * SwordWire.ThirdBytes, "everything: " + SwordWire.Size(big));
                Check(SwordWire.Size(big) > 1011, "over the budget before fitting");
                SwordWire.Fit(big, 1011);
                Check(SwordWire.Size(big) <= 1011 && big.Fighters.Count == 12, "fitted: " + SwordWire.Size(big));
                Check(big.Fighters[0].Skill && big.Fighters[0].Edge && big.Fighters[0].Glow && big.Fighters[0].Third, "the first piece whole");
                int before = 4, dropped = 0;
                for (int i = 0; i < 12; i++)
                {
                    var f = big.Fighters[i];
                    // A part goes only after the ones before it in the order: glow, third, E, F.
                    Check((!f.Glow || f.Third) && (!f.Third || f.Edge) && (!f.Edge || f.Skill), "glow, third, E, F: piece " + i);
                    int parts = (f.Glow ? 1 : 0) + (f.Third ? 1 : 0) + (f.Edge ? 1 : 0) + (f.Skill ? 1 : 0);
                    Check(parts <= before, "the last pieces first: piece " + i);
                    before = parts;
                    dropped += 4 - parts;
                }
                Check(dropped > 0, "something had to go");
                byte[] b = Bytes(big);
                var q = new SwordWirePacket();
                Check(b.Length == SwordWire.Size(big) && Read(b, q) && q.Fighters.Count == 12, "what is left reads back");
                // One third skill too many: the last piece's goes, its F skill and the first piece's third skill stay.
                var two = Packet();
                Third(two, 0, 2, 0f);
                Third(two, 1, 2, 0f);
                int without = SwordWire.Size(two) - 1 - 2 * SwordWire.ThirdBytes;
                SwordWire.Fit(two, without + 1 + SwordWire.ThirdBytes);
                Check(!two.Fighters[1].Third && two.Fighters[0].Third && SwordWire.Size(two) == without + 1 + SwordWire.ThirdBytes, "one left: " + SwordWire.Size(two));
                Check(two.Fighters[1].Skill && Bytes(two)[10] == 2, "the F skill stayed, and the header still says one follows");
                // The only one going takes the section's count byte with it: the old packet.
                var one = Packet();
                Third(one, 1, 0, 5f);
                SwordWire.Fit(one, without + 2);
                Check(!one.Fighters[1].Third && one.Fighters[1].Skill && SwordWire.Size(one) == without, "none left: the old packet, " + SwordWire.Size(one));
                Check(Bytes(one)[10] == 0 && Bytes(one).Length == without, "the header says so"); });

            Test("the third skill's key: a right click calls an aim off first, is the ultimate's while one runs, and waits 0.3 s after an aim call-off", () => {
                Check(SwordThird.Click(true, true, false, 99f) == SwordRightClick.CancelAim, "aiming: the click calls it off");
                Check(SwordThird.Click(true, true, true, 99f) == SwordRightClick.CancelAim, "aiming comes first");
                Check(SwordThird.Click(true, false, true, 99f) == SwordRightClick.Ultimate, "the ultimate keeps its click");
                Check(SwordThird.Click(true, false, false, 99f) == SwordRightClick.Third, "else it is the third skill");
                Check(SwordThird.Click(true, false, false, 0f) == SwordRightClick.Nothing && SwordThird.Click(true, false, false, 0.29f) == SwordRightClick.Nothing, "not within 0.3 s of an aim call-off");
                Check(SwordThird.Click(true, false, false, 0.3f) == SwordRightClick.Third, "0.3 s on, it goes");
                Check(SwordThird.Click(false, false, false, 99f) == SwordRightClick.Nothing, "the fixed version: a right click outside an aim does nothing");
                Check(SwordThird.Click(false, true, false, 99f) == SwordRightClick.CancelAim && SwordThird.Click(false, false, true, 99f) == SwordRightClick.Ultimate, "and its aim and ultimate as they were");
                Check(SwordThird.AimGuard == 0.3f, "the guard"); });

            Test("the third skill's numbers: each piece's cooldown, 100 / 70 / 50% on several, never further than 3.72 m, a name for each piece", () => {
                // (2027-01-01, the skills' balance measured in bot matches: the bishop's was 14 s too, the queen's 12)
                Check(SwordThird.Cooldown(PieceKind.King) == 14f && SwordThird.Cooldown(PieceKind.Rook) == 14f && SwordThird.Cooldown(PieceKind.Bishop) == 18f, "the king and the rook 14 s, the bishop 18 s");
                Check(SwordThird.Cooldown(PieceKind.Knight) == 12f && SwordThird.Cooldown(PieceKind.Queen) == 10f, "the knight 12 s, the queen 10 s");
                Check(SwordThird.Cooldown(PieceKind.Pawn) == 0f, "the pawn has none");
                Check(SwordThird.Share(0) == 1f && SwordThird.Share(1) == 0.7f && SwordThird.Share(2) == 0.5f && SwordThird.Share(7) == 0.5f && SwordThird.Share(-1) == 1f, "100 / 70 / 50%");
                Check(Near(SwordThird.Push(2.8f, 0), 2.8f) && Near(SwordThird.Push(2.8f, 1), 1.96f) && Near(SwordThird.Push(2.8f, 2), 1.4f), "the king's 2.8 m");
                Check(Near(SwordThird.Push(9f, 0), 3.72f) && Near(SwordThird.Push(9f, 1), 2.604f) && SwordThird.Push(-1f, 0) == 0f, "capped at 3.72 m");
                Check(SwordThird.MaxPush == 3.72f && SwordThird.Knockdown == 0.65f, "the shared numbers");
                foreach (var kind in new[] { PieceKind.King, PieceKind.Queen, PieceKind.Rook, PieceKind.Bishop, PieceKind.Knight })
                    Check(SwordSkillNames.Third(kind).Length > 1 && !SwordSkillNames.Third(kind).Contains("폰") && SwordSkillNames.ThirdLine(kind).Length > 10, kind + " has a name and a line");
                Check(SwordSkillNames.Third(PieceKind.King) == "왕명" && SwordSkillNames.Third(PieceKind.Bishop) == "그림자 비숍", "the king's and the bishop's");
                foreach (var kind in new[] { PieceKind.King, PieceKind.Queen, PieceKind.Rook, PieceKind.Bishop, PieceKind.Knight })
                    Check(!SwordSkillNames.ThirdLine(kind).Contains("·") && !SwordSkillNames.ThirdLine(kind).Contains("—"), kind + ": no middle dot or dash in its third skill's line");
                // 2026-12-31 (the user's words): from anywhere on the board, and steered under it - no longer from the edge at a foe he picked.
                Check(!SwordSkillNames.ThirdLine(PieceKind.Bishop).Contains("가장자리") && SwordSkillNames.ThirdLine(PieceKind.Bishop).Contains("움직이"), "the bishop's line says how he goes now"); });

            Test("왕관 검진: the swords go slowly round and come to rest on the rays she began with", () => {
                Check(SwordThird.CrownTurn(0f, 90f) == 0f && Near(SwordThird.CrownTurn(1f, 90f), 90f) && Near(SwordThird.CrownTurn(7f, 90f), 90f) && SwordThird.CrownTurn(-1f, 90f) == 0f, "from none to the whole turn, and stays");
                float last = 0f, most = 0f;
                for (int i = 1; i <= 250; i++)
                {
                    float at = SwordThird.CrownTurn(i / 250f, 90f);
                    Check(at >= last - 1e-4f, "never back");
                    most = Math.Max(most, at - last);
                    last = at;
                }
                Check(most < 0.46f, "slow: under 46 degrees a second of a 2.5 s hold");
                Check(SwordThird.CrownTurn(1f, 90f) % 45f < 1e-3f, "a whole number of eighths"); });

            Test("왕관 검진: the sword nearest an enemy, of those left, wherever they have turned to", () => {
                Check(SwordThird.CrownNearest(255, 0f, 0f) == 0 && SwordThird.CrownNearest(255, 0f, 50f) == 1 && SwordThird.CrownNearest(255, 0f, -50f) == 7 && SwordThird.CrownNearest(255, 0f, 179f) == 4, "all eight");
                Check(SwordThird.CrownNearest(255, 90f, 90f) == 0 && SwordThird.CrownNearest(255, 90f, 0f) == 6 && SwordThird.CrownNearest(255, 30f, 0f) == 7, "turned");
                Check(SwordThird.CrownNearest(255 & ~1, 0f, 5f) == 1 && SwordThird.CrownNearest(255 & ~1, 0f, -5f) == 7, "the next one once it is spent");
                Check(SwordThird.CrownNearest(1 << 4, 0f, 10f) == 4 && SwordThird.CrownNearest(0, 0f, 10f) == -1, "the last one; none"); });

            Test("암전: the dark takes who is within its edge and keeps it a little past it; its wall lets nobody walk out", () => {
                Check(SwordThird.DarkTakes(4f, 4f, false) && !SwordThird.DarkTakes(4.1f, 4f, false) && SwordThird.DarkTakes(4.1f, 4f, true) && !SwordThird.DarkTakes(4.4f, 4f, true), "in at its edge, out a little past it");
                Check(SwordThird.DarkWall(1f) >= 9f && Near(SwordThird.DarkWall(0f), 0f) && SwordThird.DarkWall(-0.05f) < 0f && Near(SwordThird.DarkWall(-5f), -1.5f), "free away from the wall, stopped at it, gently back in past it");
                for (float v = 1f; v <= 12f; v += 1f)
                {
                    float room = 2f;   // walked at the wall as fast as that, a physics step at a time
                    for (int i = 0; i < 400; i++) room -= Math.Min(v, SwordThird.DarkWall(room)) * 0.02f;
                    Check(room > -0.12f && room < 0.05f, "at " + v + " m/s it comes to rest at the wall: " + room);
                } });

            Test("암전: the dark standing goes over the wire in the edge block as it is (no new format)", () => {
                var p = Packet();
                var f = p.Fighters[0];
                f.Edge = true; f.EdgeStage = 0; f.EdgeFlags = 1; f.EdgeTime = 2.87f; f.EdgeCooldown = 15f; f.EdgeCooldownTotal = 15f; f.EdgeTarget = SkillWire.Ref(1, 2);
                p.Fighters[0] = f;
                var q = new SwordWirePacket();
                Check(Read(Bytes(p), q), "read");
                var g = q.Fighters[0];
                Check(g.Edge && g.EdgeStage == 0 && g.EdgeFlags == 1 && About(g.EdgeTime, 2.87f) && About(g.EdgeCooldown, 15f) && g.EdgeTarget == SkillWire.Ref(1, 2), "standing, its clock, whom"); });

            Test("개편판's keys: the king's edge skill is the right click and his third E, nobody else's; the queen's and the bishop's E go from anywhere", () => {
                foreach (var kind in new[] { PieceKind.Pawn, PieceKind.King, PieceKind.Queen, PieceKind.Rook, PieceKind.Bishop, PieceKind.Knight })
                {
                    Check(SwordThird.EdgeOnClick(kind) == (kind == PieceKind.King), kind + ": which key its edge skill is on");
                    Check(SwordThird.EdgeAnywhere(kind) == (kind == PieceKind.Queen || kind == PieceKind.Bishop), kind + ": where its edge skill goes");
                } });

            Test("개편판: only the king and the bishop have a skill that goes though they have just been hit", () => {
                foreach (var kind in new[] { PieceKind.Pawn, PieceKind.King, PieceKind.Queen, PieceKind.Rook, PieceKind.Bishop, PieceKind.Knight })
                    Check(SwordThird.GoesStruck(kind) == (kind == PieceKind.King || kind == PieceKind.Bishop), kind + ": hit, does it still have one");
            });

            Test("개편판: the king's guard stops every skill on his shield but the bishop's from under the floor, and no ultimate", () => {
                foreach (var kind in new[] { PieceKind.King, PieceKind.Queen, PieceKind.Rook, PieceKind.Bishop, PieceKind.Knight })
                {
                    Check(SwordThird.GuardShields(kind, false, false), kind + ": its F and its E stop on the shield");
                    Check(SwordThird.GuardShields(kind, true, false) == (kind != PieceKind.Bishop), kind + ": its third skill");
                    Check(!SwordThird.GuardShields(kind, false, true) && !SwordThird.GuardShields(kind, true, true), kind + ": its ultimate goes through");
                }
            });

            Test("the names and lines the screens show: the queen's two, the king's guard, the bishop's slide; each piece's three under F, E and the right click", () => {
                Check(SwordSkillNames.Skill(PieceKind.Queen) == "왕관 검진" && SwordSkillNames.Edge(PieceKind.Queen) == "암전", "the queen's two");
                // 2026-12-31: his guard stops skills on his shield, and his slide goes from anywhere on the board.
                Check(SwordSkillNames.SkillLine(PieceKind.King).Contains("방패로 막기만"), "the king's guard");
                Check(SwordSkillNames.EdgeLine(PieceKind.Bishop).Contains("판 어디서나") && !SwordSkillNames.EdgeLine(PieceKind.Bishop).Contains("가장자리"), "the bishop's slide");
                Check(SwordSkillNames.Keys.Length == 3 && SwordSkillNames.Keys[0] == "F" && SwordSkillNames.Keys[1] == "E" && SwordSkillNames.Keys[2] == SwordSkillNames.RightClick, "the keys");
                foreach (var kind in new[] { PieceKind.King, PieceKind.Queen, PieceKind.Rook, PieceKind.Bishop, PieceKind.Knight })
                {
                    bool swapped = kind == PieceKind.King;
                    Check(SwordSkillNames.Slot(kind, 0) == SwordSlot.Skill && SwordSkillNames.Slot(kind, 1) == (swapped ? SwordSlot.Third : SwordSlot.Edge)
                          && SwordSkillNames.Slot(kind, 2) == (swapped ? SwordSlot.Edge : SwordSlot.Third), kind + ": which skill is on which key");
                    Check(SwordSkillNames.Name(kind, SwordSlot.Skill) == SwordSkillNames.Skill(kind) && SwordSkillNames.Name(kind, SwordSlot.Edge) == SwordSkillNames.Edge(kind)
                          && SwordSkillNames.Name(kind, SwordSlot.Third) == SwordSkillNames.Third(kind) && SwordSkillNames.Line(kind, SwordSlot.Third) == SwordSkillNames.ThirdLine(kind), kind + ": its names by slot");
                }
                Check(SwordSkillNames.Name(PieceKind.King, SwordSkillNames.Slot(PieceKind.King, 1)) == "왕명" && SwordSkillNames.Name(PieceKind.King, SwordSkillNames.Slot(PieceKind.King, 2)) == "왕의 귀환", "the king's E and right click");
                foreach (var kind in new[] { PieceKind.King, PieceKind.Queen, PieceKind.Rook, PieceKind.Bishop, PieceKind.Knight })
                    foreach (var text in new[] { SwordSkillNames.Skill(kind), SwordSkillNames.Edge(kind), SwordSkillNames.SkillLine(kind), SwordSkillNames.EdgeLine(kind) })
                        Check(text.Length > 1 && !text.Contains("·") && !text.Contains("—"), kind + ": no middle dot or dash in a text players read"); });

            // 2027-01-01 (the user: "틀린 것 다 고쳐줘"): a fall by a piece's third skill is told as that skill, on every PC.
            Test("What made a fall: a third skill rides in the match text as its own cause, and tells apart from the F; an unknown cause is refused", () => {
                var st = new SwordMatchSettings(); SwordRework.Apply(st, SwordVariant.Trio);
                var r = new SwordMatchRules(9, st); r.Add(1, 0); r.Add(2, 1); r.Add(3, 1);
                r.Advance(15.1); r.Advance(3.1); r.Advance(30);
                r.Hit(1, 2, SwordCause.Sword, (byte)PieceKind.Rook); r.Hit(1, 2, SwordCause.Third, (byte)PieceKind.Rook);
                var o = r.RingOut(2);
                Check(o.Credit == 1 && o.Feed.Cause == SwordCause.Third && o.Feed.CausePiece == (byte)PieceKind.Rook, "the last blow is the third skill's");
                r.Hit(1, 3, SwordCause.Skill, (byte)PieceKind.Rook); r.RingOut(3);
                SwordMatchState back;
                string text = SwordMatchWire.Encode(r.State(), id => (byte)id);
                Check(SwordMatchWire.Decode(text, b => (ulong)b, out back) && back.Feed.Count == 2 && back.Feed[0].Cause == SwordCause.Third && back.Feed[0].Credit == 1
                    && back.Feed[1].Cause == SwordCause.Skill, "both lines back: " + text);
                Check(text.Contains(":1:1:10:") && !SwordMatchWire.Decode(text.Replace(":1:1:10:", ":1:1:11:"), b => (ulong)b, out back), "11 is no cause: " + text);
                var lines = new System.Collections.Generic.List<SwordResultLine> {
                    new SwordResultLine { Victim = 2, Credit = 1, VictimTeam = 1, Cause = SwordCause.Third, CausePiece = PieceKind.Rook },
                    new SwordResultLine { Victim = 3, Credit = 1, VictimTeam = 1, Cause = SwordCause.Third, CausePiece = PieceKind.Rook },
                    new SwordResultLine { Victim = 2, Credit = 1, VictimTeam = 1, Cause = SwordCause.Skill, CausePiece = PieceKind.Rook } };
                var players = new System.Collections.Generic.List<SwordResultPlayer> { new SwordResultPlayer { Id = 1, Team = 0 }, new SwordResultPlayer { Id = 2, Team = 1 }, new SwordResultPlayer { Id = 3, Team = 1 } };
                var own = SwordResult.Build(players, lines, 3, 0, 0);
                Check(own.Find(1).MainCause == SwordCause.Third && own.Find(1).Knockouts == 3, "the result counts it apart from the F"); });

            Console.WriteLine(passed + " sword trio tests passed");
            return 0;
        }
        catch (Exception e)
        {
            Console.WriteLine("FAIL " + e.Message);
            return 1;
        }
    }
}
