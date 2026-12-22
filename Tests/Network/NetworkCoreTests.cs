using System;
using System.Collections.Generic;
using System.Linq;
using ChessFight.Network;
using R = ChessFight.Network.RoyalVaultRules;
using W = ChessFight.Network.RoyalWardrobeRules;
using CY = ChessFight.Network.CarriageYardEasyRules;
using SH = ChessFight.Network.StairHallEasyRules;
using BE = ChessFight.Network.BanquetEasyRules;


public static class NetworkCoreTests
{
    static int passed;
    static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    static void Test(string name, Action test) { test(); passed++; Console.WriteLine("PASS " + name); }
    static ulong[] Ids(int start, int count) => Enumerable.Range(start, count).Select(x => (ulong)x).ToArray();
    // R745: a player a match started with (Starters), for the ranked-match rule.
    static Starters.Seat StartSeat(ulong id, int team, int slot) => new Starters.Seat { Id = id, Team = team, Slot = slot };
    // R745: a record book's text as an older build wrote it - its totals lines cut to `totals` fields, its records to `records`.
    static string CutColumns(string text, int totals, int records)
    {
        var lines = text.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            var f = lines[i].Split('|');
            if (f[0] == "M" && f.Length > totals) lines[i] = string.Join("|", f, 0, totals);
            else if (f[0] == "R" && f.Length > records) lines[i] = string.Join("|", f, 0, records);
        }
        return string.Join("\n", lines);
    }
    // Host election candidates. Class-level rather than local functions: mcs, which runs these
    // tests on Linux (Tools/run-tests-linux.sh), cannot parse local functions.
    static HostElection.Candidate C(ulong id, int fit, int ping = -1) => new HostElection.Candidate { Id = id, Fitness = fit, PingMs = ping };
    static HostElection.Candidate M(ulong id, int now, int machine) => new HostElection.Candidate { Id = id, Fitness = now, BaseFitness = machine, PingMs = -1 };
    // R624: one player's pick on the entrance screen.
    static SwordPickDraft.Entry Pick(ulong id, int team, PieceKind piece, double at, bool bot = false) =>
        new SwordPickDraft.Entry { Id = id, Team = team, Piece = piece, At = at, Bot = bot };
    static bool Reserve(TeamReservations r, int first, int count, double now = 0) => r.Reserve((ulong)first, (ulong)first + 100, "t" + first, Ids(first, count), now, out _);
    // An input packet as far as the skill key goes (no tuples: mcs runs these tests on Linux).
    struct PressPacket { public uint Seq; public byte Count; }
    // A snapshot pawn with every field set from its id, the hook's gauge and point too (R297). R541: the points far out on
    // both sides of the old +-320 m (580 m on, 400 m back, a hook up to 4 km off) and a height at its edge.
    static PoseWire WirePose(int id, byte hook)
    {
        var p = new PoseWire
        {
            Id = (ulong)id * 7919UL + 76561198000000000UL, HipsX = id * 101 - 400000, HipsY = (short)-id, HipsZ = 580000 + id * 7,
            Flags = (byte)((id % 3) | ((id * 37) & 0xFC)), Stamina = (byte)(id * 13), Escape = (byte)(id * 29), Hook = hook,
            HookCharge = (byte)(id * 3 + 1), HookX = id * -77, HookY = short.MaxValue, HookZ = id * 300000 - WirePoint.FlatSteps / 2,
            Piece = (byte)(id % ChessPieces.Count), Ack = (ushort)(id * 977),
        };
        for (int b = 0; b < RagdollWire.Bodies; b++) p.Rotations[b] = (uint)id * 2654435761u + (uint)b * 40503u;
        return p;
    }
    static bool SameFixed(PoseWire a, PoseWire b)
    {
        for (int i = 0; i < RagdollWire.Bodies; i++) if (a.Rotations[i] != b.Rotations[i]) return false;
        return a.Id == b.Id && a.HipsX == b.HipsX && a.HipsY == b.HipsY && a.HipsZ == b.HipsZ && a.Flags == b.Flags && a.Stamina == b.Stamina
               && a.Escape == b.Escape && a.Hook == b.Hook && a.Piece == b.Piece && a.Ack == b.Ack;
    }
    static byte[] Resized(byte[] bytes, int length)
    {
        var copy = new byte[length];
        Array.Copy(bytes, copy, Math.Min(length, bytes.Length));
        return copy;
    }
    // Every Core packet's bytes for a fixed input, pinned before R297 [3] reused their buffers (FNV-1a 64).
    static string Fnv(byte[] bytes)
    {
        ulong h = 14695981039346656037UL;
        foreach (byte b in bytes) { h ^= b; h *= 1099511628211UL; }
        return h.ToString("x16");
    }
    static byte[] Through(Action<System.IO.BinaryWriter> write)
    {
        var ms = new System.IO.MemoryStream();
        var w = new System.IO.BinaryWriter(ms);
        write(w);
        w.Flush();
        return ms.ToArray();
    }
    static SkillWirePacket GoldenSkills()
    {
        var p = new SkillWirePacket { HostTimeMs = 123456, FirstSeq = 65530 };
        p.States.Add(new SkillWireState { Pawn = SkillWire.Ref(1, 3), Stage = 2, Flags = 0xA5, Flags2 = 3, StageTime = 1.234f, Cooldown = 7.25f, CooldownTotal = 12f,
            Dx = 0.6f, Dy = 0.8f, Px = -12.345f, Py = 1.5f, Pz = 33.3f, Qx = 4, Qy = -0.5f, Qz = 79, Target = SkillWire.Ref(0, 5), Other = SkillWire.None,
            A = 2.5f, B = 25.5f, C = 200, D = 7, Cooldown4 = 4.5f, Flags3 = 2, Gauge = 0.5f });
        p.States.Add(new SkillWireState { Pawn = SkillWire.Ref(0, 0), Stage = 1, StageTime = 0.5f, Cooldown = 3f, CooldownTotal = 9f, Dx = -1f, Target = SkillWire.None,
            Other = SkillWire.None });
        p.Wires.Add(new SkillWireObject { Id = 9, Owner = SkillWire.Ref(0, 1), X = 3, Y = 0.02f, Z = -4, Yaw = 271, Age = 2.5f, Flags = 1, Trips = 1, Along0 = 0.33f,
            Along1 = 0.5f, Out0 = 0.62f, Out1 = -0.31f });
        p.Barricades.Add(new SkillWireBarricade { Index = 0, Standing = false, RegrowLeft = 3.4f });
        p.Barricades.Add(new SkillWireBarricade { Index = 2, Standing = true });
        p.Events.Add(new SkillWireEvent { Seq = 65531, TimeMs = 123000, Mode = SkillWire.ModeRetiredQueenHill, Kind = 9, By = SkillWire.Ref(1, 3), Target = SkillWire.None,
            X = 1, Y = 2, Z = 3, Dx = 0, Dy = 0, Dz = -1, Ux = -5, Uy = 0, Uz = 5, Count = 3, Size = 6.5f, Source = 9 });
        p.Events.Add(new SkillWireEvent { Seq = 65532, TimeMs = 123010, Mode = SkillWire.ModeSwordFight, Kind = 36, By = SkillWire.Ref(0, 2), Target = SkillWire.Ref(1, 0),
            X = 6.5f, Y = 0.4f, Z = -1, Dx = 1, Count = 1, Size = 3.5f });
        return p;
    }
    static SwordWirePacket GoldenSword()
    {
        var p = new SwordWirePacket { HostTimeMs = 987654, White = 3, Black = 12, Remaining = 3599.9f, Finished = false };
        p.Fighters.Add(new SwordWireFighter { Ref = SkillWire.Ref(0, 0), Team = 1, Alive = true, Drawn = true, Protection = 1.25f, Flash = 0.16f, Wx = 0.31f, Wy = -0.42f,
            Wz = 1.234f, WRot = 0xC0FFEE11u, EdgeCondition = true, Why = 6, EdgeTarget = SkillWire.Ref(1, 2) });
        p.Fighters.Add(new SwordWireFighter { Ref = SkillWire.Ref(1, 2), Team = 0, Alive = true,
            Skill = true, Stage = 3, Detail = 10, SkillFlags = 2, StageTime = 0.37f, Cooldown = 1.5f, CooldownTotal = 2f, Dx = 0.6f, Dz = 0.8f, Px = 4.5f, Py = 0.01f,
            Pz = -6.25f, Ox = -1, Oz = 2, Reach = 5.95f, Wave = 3.3f, Dash = 2.05f, PinCandidate = SkillWire.None, Slow = 1.5f, Pin = 0.8f,
            Edge = true, EdgeStage = 2, EdgeDetail = 12, EdgeFlags = 3, EdgeTime = 0.45f, EdgeCooldownTotal = 16f, Carried = SkillWire.Ref(0, 0), Ax = 7, Az = 1, Outx = 1,
            Lx = 5.6f, Lz = 1.2f, Sx = 6.9f, Sy = 0.6f, Sz = 0.4f,
            Glow = true, Gx = 7, Gz = -0.5f, GOx = 1, GAz = 1, GAt = 6.5f, GTo = 14f });
        p.Collapses.Add(new SwordWireCollapse { Id = 7, By = SkillWire.Ref(1, 2), X0 = 5, Z0 = -1.5f, X1 = 7, Z1 = 1.5f, Ox = 1, Az = 1, Lx = 7, Age = 1.23f, Crack = 0.8f,
            Open = 5f });
        return p;
    }
    static PawnRushNetState GoldenRush()
    {
        var s = new PawnRushNetState { Tick = 4242, HostTimeMs = 7654321, First = 2, Second = 0, PadFirst = 3, PadSecond = 1, PadsUsed = 2, Winner = 1, Clock = 87.25f,
                                       StationCount = 4 };
        s.PadChooser[1] = SkillWire.Ref(0, 3);
        s.PadChooser[2] = SkillWire.Ref(1, 1);
        for (int i = 0; i < 5; i++) { s.FinisherSeat[i] = SkillWire.Ref(i % 2, i); s.FinisherTime[i] = 60f + i * 1.7f; }
        s.FinisherCount = 5;
        for (int st = 0; st < s.StationCount; st++)
        {
            s.Game[st] = (sbyte)(st == 3 ? -1 : st);
            s.Progress[st] = st * 0.31f;   // (R1134: not 0.3 - 0.3 x 65535 is a half, which Mono and .NET round apart)
            s.Completed[st] = st == 1;
            s.BlockLength[st] = st * 9;
            for (int k = 0; k < s.BlockLength[st]; k++) s.Block[st][k] = (byte)(st * 50 + k * 7);
        }
        return s;
    }
    static string GoldenBytes()
    {
        var poses = new List<PoseWire>();
        for (int i = 0; i < 12; i++) poses.Add(WirePose(i + 1, (byte)(i % 6)));
        var motion = new List<PawnState>();
        for (int i = 0; i < 4; i++)
        {
            var m = PawnMotor.Spawn((ulong)(i + 11), i % 2, i);
            m.Ack = (uint)(i * 1000 + 7); m.X += i * 0.37f; m.Y = 1.5f + i; m.Vertical = -2.5f * i;
            motion.Add(m);
        }
        return string.Join(" ", new[]
        {
            Fnv(RagdollWire.Snapshot(77, 123456, 987654, 4321.25, poses, 12)),
            Fnv(RagdollWire.Snapshot(5, 1, 1, 0, poses, 3)),
            Fnv(MotionProtocol.Input(42, new MoveInput { Sequence = 10, X = 1, Z = -1, Jumps = 7 })),
            Fnv(MotionProtocol.Input(9, new MoveInput { Sequence = 4000000000u, X = -0.25f, Z = 0.75f, Jumps = 255 })),
            Fnv(MotionProtocol.Snapshot(42, 7, motion)),
            Fnv(GoldenRush().Write(42UL)),
            Fnv(new PawnRushNetState().Write(7UL)),
            Fnv(Through(w => SkillWire.Write(w, GoldenSkills()))),
            Fnv(Through(w => SkillWire.Write(w, new SkillWirePacket { HostTimeMs = 1, FirstSeq = 2 }))),
            Fnv(Through(w => SwordWire.Write(w, GoldenSword()))),
        });
    }
    // R538: the two course states (the sixth and the seventh) are CFP6's - a new magic and a seat count in the header.
    // R541: the two ragdoll snapshots (the first two) and the busy skills packet (the eighth) carry WirePoints - CFRE, x and
    // z in 24 bits; the empty skills packet and the sword state (the last two) have no such point and did not change.
    // The other five are the ones pinned at R297.
    // JY-skill-lab: the busy skills packet (the eighth) again - each state carries the skill under way and two more
    // slots' cooldowns (3d8feeaec99034d7 before).
    // R1131: the two course states (the sixth and the seventh) are CFP7's - a new magic and an eagle count in the header
    // (d8194986b34e5938 6aa7acd5e02fe864 before).
    // R1134: the sixth again - its progress no longer lies on a rounding half, which came out as 3b192f31aeaa8e6c with one
    // runtime and as ff0482567a48188d with another.
    const string Golden = "5692cf432cb34ea9 1bc69825b8c5743e a58dbecbc6b998b2 93eb863d4250712f 8286075e86dc6fe2 ae3f5c09b1460a97 cc6ec05c55530027 "
                          + "27e6017943dc857c 0a5aaf2e798a59b6 52d23acd7ef29404";
    // The Royal Carriage Yard's four roaming carriages as RoyalCarriageYard and CarriageFleet build them (R286, R287):
    // RoamingFleet.Yard, the yard the seeds are vetted on; the map checks its own fleet against it.
    static RoamingFleet YardFleet(double start, uint seed) => RoamingFleet.Yard(seed, start);
    // R725 and R927, the Royal Vault: every timing is sampled from clock 0 and from a Unix-scale clock.
    static readonly double[] VaultClocks = { 0.0, 1762000003.25 };
    // R928: the walkable tops the progress path and the checkpoints may stand on, each {x0, x1, z0, z1, top at z0, top at z1}
    // (the ramp the one slope), from the Rules' layout (spec v6); the round tops - the coin stacks, the bridge's coins and the
    // scales' pans - are VaultOnFloor's. The doorway by its flat sill.
    static double[][] VaultFloors()
    {
        return new[]
        {
            new[] { R.ForecourtX0, R.ForecourtX1, R.ForecourtZ0, R.ForecourtZ1, R.Ground, R.Ground },
            new[] { -R.EntryHalf, R.EntryHalf, 0, R.ForecourtZ0, R.Ground, R.Ground },
            new[] { R.J1X0, R.J1X1, R.J1Z0, R.J1Z1, R.Gallery, R.Gallery },
            new[] { R.LandingX0, R.LandingX1, R.LandingZ0, R.LandingZ1, R.Gallery, R.Gallery },
            new[] { R.ApronX0, R.ApronX1, R.ApronZ0, R.ApronZ1, R.Roof, R.Roof },
            new[] { R.RoofWalkX0, R.RoofWalkX1, R.ApronZ1, R.RoofZ1, R.Roof, R.Roof },
            new[] { R.TerraceX0, R.TerraceX1, R.TerraceZ0, R.TerraceZ1, R.Terrace, R.Terrace },
            new[] { R.MintLandingX0, R.MintLandingX1, R.MintLandingZ0, R.MintLandingZ1, R.Terrace, R.Terrace },
            new[] { R.RampX0, R.RampX1, R.RampZ0, R.RampZ1, R.Terrace, R.Finale },
            new[] { R.BalconyX0, R.BalconyX1, R.BalconyZ0, R.BalconyZ1, R.Finale, R.Finale },
            new[] { -R.DoorSillHalf, R.DoorSillHalf, R.DoorWallZ0, R.DoorWallZ1, R.Finale, R.Finale },
            new[] { R.BoardX0, R.BoardX1, R.BoardZ0, R.BoardZ1, R.Finale, R.Finale },
            new[] { -R.RunoutHalf, R.RunoutHalf, R.RunoutZ0, R.ExitZ, R.Finale, R.Finale },
        };
    }
    // A floor's top at z (its slope along z).
    static double VaultFloorTop(double[] f, double z) => f[3] > f[2] ? f[4] + (f[5] - f[4]) * (z - f[2]) / (f[3] - f[2]) : f[4];
    // The coin row whose round top holds (x, z) on either lane, 0 if none (the rest pair's two stacks are row TowerRest's).
    static int VaultOnCoin(double x, double z)
    {
        for (int k = 1; k <= R.TowerCount; k++)
        {
            double r = R.TowerDiameter(k) / 2, dz = z - R.TowerZ(k);
            foreach (double lane in new[] { -R.TowerLaneX, R.TowerLaneX })
                if ((x - lane) * (x - lane) + dz * dz <= r * r + 1e-9) return k;
        }
        return 0;
    }
    // Whether (x, z) lies over a floor - or a coin stack's top at rest, a bridge coin's or a level pan's (R928) - whose top is
    // within `near` of y.
    static bool VaultOnFloor(double x, double y, double z, double near)
    {
        foreach (var f in VaultFloors())
            if (x >= f[0] - 1e-9 && x <= f[1] + 1e-9 && z >= f[2] - 1e-9 && z <= f[3] + 1e-9 && Math.Abs(VaultFloorTop(f, z) - y) <= near) return true;
        int k = VaultOnCoin(x, z);
        if (k > 0 && Math.Abs(R.TowerTop(k) - y) <= near) return true;
        if (R.BridgeCoinAt(x, z) >= 0 && Math.Abs(R.Gallery - y) <= near) return true;
        foreach (int column in new[] { R.ScaleWest, R.ScaleEast })
            foreach (int row in new[] { R.ScaleSouth, R.ScaleNorth })
                if (R.ScaleOverPan(column, row, x, z) && Math.Abs(R.Terrace - y) <= near) return true;
        return false;
    }
    // Seconds within [t0, t0 + span) in which `holds` is true, sampled every dt at the steps' middles.
    static double VaultSeconds(Func<double, bool> holds, double t0, double span, double dt)
    {
        int steps = (int)Math.Round(span / dt), n = 0;
        for (int k = 0; k < steps; k++) if (holds(t0 + (k + .5) * dt)) n++;
        return n * dt;
    }
    // The lengths of the runs in which `holds` is true through one period from t0, sampled every dt at the steps' middles.
    // The scan starts at the first false sample, so no run is cut in two.
    static List<double> VaultRuns(Func<double, bool> holds, double t0, double period, double dt)
    {
        int steps = (int)Math.Round(period / dt), start = 0, run = 0;
        while (start < steps && holds(t0 + (start + .5) * dt)) start++;
        var runs = new List<double>();
        for (int k = start; k < start + steps; k++)
        {
            if (holds(t0 + (k + .5) * dt)) run++;
            else if (run > 0) { runs.Add(run * dt); run = 0; }
        }
        if (run > 0) runs.Add(run * dt);
        return runs;
    }
    // A dial hammer's head turned `degrees` from hanging down (Unity's turn about +x: a point y down, z along the way from
    // the axle goes to y cos - z sin, y sin + z cos): the height of its lowest corner over the bridge.
    static double VaultHammerLowest(double degrees)
    {
        double a = degrees * Math.PI / 180, low = double.MaxValue;
        foreach (double rho in new[] { RoyalVaultRules.HammerInner, RoyalVaultRules.HammerOuter })
            foreach (double tau in new[] { -RoyalVaultRules.HammerAlong / 2, RoyalVaultRules.HammerAlong / 2 })
                low = Math.Min(low, RoyalVaultRules.HammerAxleAbove - rho * Math.Cos(a) - tau * Math.Sin(a));
        return low;
    }
    // How far along the way from the axle any part of the head's outline (sampled every 1 % of each edge) below `below`
    // over the bridge reaches, turned `degrees`.
    static double VaultHammerReach(double degrees, double below)
    {
        double a = degrees * Math.PI / 180, r0 = RoyalVaultRules.HammerInner, r1 = RoyalVaultRules.HammerOuter, h = RoyalVaultRules.HammerAlong / 2, reach = 0;
        for (int k = 0; k < 400; k++)
        {
            int edge = k / 100;
            double f = (k % 100) / 100.0;
            double rho = edge == 0 ? r0 + (r1 - r0) * f : edge == 1 ? r1 : edge == 2 ? r1 - (r1 - r0) * f : r0;
            double tau = edge == 0 ? -h : edge == 1 ? -h + 2 * h * f : edge == 2 ? h : h - 2 * h * f;
            if (RoyalVaultRules.HammerAxleAbove - rho * Math.Cos(a) - tau * Math.Sin(a) < below) reach = Math.Max(reach, Math.Abs(-rho * Math.Sin(a) + tau * Math.Cos(a)));
        }
        return reach;
    }
    // R1057: whether a pawn that takes off at a run `from` metres before a ring of the wardrobe passes it without touching its
    // band: the ring stands `face` degrees over (0: its hole faces the way) at take-off and turns `rate` degrees a second; `dive`
    // seconds after take-off the pawn dives (never, when negative). The body is its sections' outlines, upright or, over the
    // first 0.18 s of the dive, turning flat.
    static bool RingPasses(double face, double rate, double from, double dive)
    {
        double top = W.JumpUp / W.RiseGravity, rise = W.JumpUp * W.JumpUp / 2 / W.RiseGravity;
        Func<double, double> feet = tm => tm < top ? W.JumpUp * tm - W.RiseGravity * tm * tm / 2 : Math.Max(0, rise - W.FallGravity * (tm - top) * (tm - top) / 2);
        double[][] upright = { new[] { .03, .16 }, new[] { .15, .25 }, new[] { .35, .25 }, new[] { .6, .2 }, new[] { .85, .19 }, new[] { W.PawnTall, .05 } };
        double[][] lying = { new[] { -.24, .12 }, new[] { -.1, .25 }, new[] { .1, .25 }, new[] { .35, .2 }, new[] { .6, .19 }, new[] { .76, .08 }, new[] { 1.0, .08 } };
        for (double tm = 0; tm < 1.2; tm += 0.02)
        {
            double a = (face + rate * tm) * Math.PI / 180, c = Math.Cos(a), s = Math.Sin(a), behind = double.MaxValue;
            bool diving = dive >= 0 && tm >= dive;
            double since = tm - dive, flat = diving ? Math.Min(1, since / 0.18) * Math.PI / 2 : 0, hips = 0, along;
            if (!diving) along = -from + W.RunSpeed * tm;
            else
            {
                double v = (dive < top ? W.JumpUp - W.RiseGravity * dive : -W.FallGravity * (dive - top)) + 0.55;
                hips = Math.Max(0.22, feet(dive) + W.PawnHips + (since < v / W.RiseGravity ? v * since - W.RiseGravity * since * since / 2 : v * v / 2 / W.RiseGravity - W.FallGravity * Math.Pow(since - v / W.RiseGravity, 2) / 2));
                along = -from + W.RunSpeed * dive + (W.RunSpeed + 3) * since;
            }
            foreach (var part in diving ? lying : upright)
                for (int k = 0; k < 8; k++)
                {
                    double ca = part[1] * Math.Cos(k * Math.PI / 4), sa = part[1] * Math.Sin(k * Math.PI / 4), x = ca, y, z;
                    if (!diving) { y = feet(tm) + part[0]; z = along + sa; }
                    else { y = hips + part[0] * Math.Cos(flat) + sa * Math.Sin(flat); z = along + part[0] * Math.Sin(flat) - sa * Math.Cos(flat); }
                    behind = Math.Min(behind, z);
                    // Into the ring's own frame: turned about x through its middle.
                    double dy = y - W.RingRise, ry = dy * c + z * s, rz = -dy * s + z * c, rho = Math.Sqrt(x * x + ry * ry);
                    if (Math.Abs(rz) < W.RingDeep / 2 && rho > W.RingInner && rho < W.RingOuter) return false;
                }
            if (behind > W.RingOuter + 0.1) return true;
        }
        return true;
    }
    // f gives the same at s and at s plus a whole number of `period`s near 1.76e9 s (a Unix-scale clock), for 97 s spread
    // through a period: within 1e-6, or 1e-4 deg for an angle (compared round the circle), or `tolerance` when given. `period`
    // is a whole number of f's own periods that a double holds exactly, so the offset is exact.
    static void VaultRepeats(string what, Func<double, double> f, double period, bool degrees, double tolerance = 0)
    {
        double offset = Math.Round(1.76e9 / period) * period, within = tolerance > 0 ? tolerance : degrees ? 1e-4 : 1e-6;
        for (int k = 0; k < 97; k++)
        {
            double s = period * (k + .318) / 97, a = f(s), b = f(s + offset);
            double off = degrees ? Math.Abs(RoyalVaultRules.Wrap(a - b + 180, 360) - 180) : Math.Abs(a - b);
            Check(off <= within, what + " the same " + offset + " s on: off by " + off + " at " + s);
        }
    }
    // R927: the samples of a walking line through `points` (x, y, z triples), every `step` metres along each leg.
    static List<double[]> VaultLine(double step, params double[][] points)
    {
        var line = new List<double[]>();
        for (int i = 1; i < points.Length; i++)
        {
            double[] a = points[i - 1], b = points[i];
            double len = Math.Sqrt((b[0] - a[0]) * (b[0] - a[0]) + (b[1] - a[1]) * (b[1] - a[1]) + (b[2] - a[2]) * (b[2] - a[2]));
            int n = Math.Max(1, (int)Math.Ceiling(len / step));
            for (int j = i == 1 ? 0 : 1; j <= n; j++)
            {
                double f = (double)j / n;
                line.Add(new[] { a[0] + (b[0] - a[0]) * f, a[1] + (b[1] - a[1]) * f, a[2] + (b[2] - a[2]) * f });
            }
        }
        return line;
    }
    // R927: a point of a walking line.
    static double[] VP(double x, double y, double z) => new[] { x, y, z };
    // R928: the stretches within one period from t0 in which `holds` is true, as text - each "[from, to) length", the times
    // counted from t0 and wrapped into the period - sampled every dt at the steps' middles from the first false sample on.
    static string VaultSpans(Func<double, bool> holds, double t0, double period, double dt)
    {
        int steps = (int)Math.Round(period / dt), start = 0, from = -1;
        while (start < steps && holds(t0 + (start + .5) * dt)) start++;
        string text = "";
        for (int k = start; k <= start + steps; k++)
        {
            bool h = k < start + steps && holds(t0 + (k + .5) * dt);
            if (h && from < 0) from = k;
            if (!h && from >= 0)
            {
                text += (text.Length > 0 ? ", " : "") + "[" + ((from * dt) % period).ToString("F2") + ", " + ((k * dt) % period).ToString("F2") + ") " + ((k - from) * dt).ToString("F2") + " s";
                from = -1;
            }
        }
        return text.Length > 0 ? text : "none";
    }
    // R928: the great scales' state {roll, its speed, pitch, its speed} stepped once, dt seconds to clock t, with `east`, `west`,
    // `north` and `south` riders on those sides' pans.
    static void VaultScaleTick(float[] state, int east, int west, int north, int south, double t, float dt)
    {
        R.ScaleStep(ref state[0], ref state[1], R.ScaleRollTarget(east, west, t), dt);
        R.ScaleStep(ref state[2], ref state[3], R.ScalePitchTarget(north, south, t), dt);
    }
    // R1057 (the carriage yard's easy way): a box's outline (p, q corners, in order).
    static double[][] YardBox(double p0, double p1, double q0, double q1) =>
        new[] { new[] { p0, q0 }, new[] { p1, q0 }, new[] { p1, q1 }, new[] { p0, q1 } };

    // A part of a wheel standing out from its axle at `degrees` from the top: `r0`..`r1` out, `t0`..`t1` the way it turns
    // (positive leading), its outline in (p, q) = (up, along the way the top moves).
    static double[][] YardArm(double degrees, double r0, double r1, double t0, double t1)
    {
        double a = degrees * Math.PI / 180.0, up = Math.Cos(a), uq = Math.Sin(a), tp = -uq, tq = up;
        return new[] {
            new[] { up * r0 + tp * t0, uq * r0 + tq * t0 }, new[] { up * r1 + tp * t0, uq * r1 + tq * t0 },
            new[] { up * r1 + tp * t1, uq * r1 + tq * t1 }, new[] { up * r0 + tp * t1, uq * r0 + tq * t1 } };
    }

    // The widest gap between two convex outlines along their sides' normals: never more than the distance between them,
    // negative when they overlap.
    static double YardGap(double[][] a, double[][] b)
    {
        double best = double.NegativeInfinity;
        for (int side = 0; side < 2; side++)
        {
            var poly = side == 0 ? a : b;
            for (int i = 0; i < poly.Length; i++)
            {
                double[] p = poly[i], q = poly[(i + 1) % poly.Length];
                double np = q[1] - p[1], nq = p[0] - q[0], len = Math.Sqrt(np * np + nq * nq);
                if (len < 1e-12) continue;
                np /= len; nq /= len;
                double aMin = double.PositiveInfinity, aMax = double.NegativeInfinity, bMin = double.PositiveInfinity, bMax = double.NegativeInfinity;
                foreach (var v in a) { double d = v[0] * np + v[1] * nq; aMin = Math.Min(aMin, d); aMax = Math.Max(aMax, d); }
                foreach (var v in b) { double d = v[0] * np + v[1] * nq; bMin = Math.Min(bMin, d); bMax = Math.Max(bMax, d); }
                best = Math.Max(best, Math.Max(bMin - aMax, aMin - bMax));
            }
        }
        return best;
    }

    // R1058 (the grand stair hall's easy way): GrandStairHallBuilder.Walkway's slabs - from phiA to phiB rising yA -> yB,
    // halfIn inside the way's middle line and halfOut outside it (out to the hall wall, r 31, when halfOut is NaN), chords
    // no more than 5 degrees long running 0.15 m past either end - each {middle x, z, level direction x, z, half its level
    // length, half its width, its top at its near end, at its far end}.
    static List<double[]> HallSlabs(double phiA, double phiB, double yA, double yB, double halfIn, double halfOut)
    {
        var slabs = new List<double[]>();
        int n = Math.Max(1, (int)Math.Ceiling((phiB - phiA) / 5.0 - 1e-9));
        for (int i = 0; i < n; i++)
        {
            double u0 = i / (double)n, u1 = (i + 1.0) / n;
            double p0 = phiA + (phiB - phiA) * u0, p1 = phiA + (phiB - phiA) * u1, pm = (p0 + p1) * .5;
            double inner = SH.SpiralRadius(pm) - halfIn, outer = double.IsNaN(halfOut) ? 31.0 : SH.SpiralRadius(pm) + halfOut;
            double mid = (inner + outer) * .5, y0 = yA + (yB - yA) * u0, y1 = yA + (yB - yA) * u1;
            double a0 = p0 * Math.PI / 180.0, a1 = p1 * Math.PI / 180.0;
            double ax = SH.HubX + mid * Math.Cos(a0), az = SH.HubZ + mid * Math.Sin(a0);
            double cx = SH.HubX + mid * Math.Cos(a1), cz = SH.HubZ + mid * Math.Sin(a1);
            double lx = cx - ax, lz = cz - az, ly = y1 - y0, l3 = Math.Sqrt(lx * lx + ly * ly + lz * lz), h = Math.Sqrt(lx * lx + lz * lz);
            slabs.Add(new[] { (ax + cx) * .5, (az + cz) * .5, lx / h, lz / h, h * .5 + .15 * h / l3, (outer - inner) * .5,
                              y0 - .15 * ly / l3, y1 + .15 * ly / l3 });
        }
        return slabs;
    }

    // On a slab, seen from above, `margin` inside its sides.
    static bool HallOnSlab(double[] slab, double x, double z, double margin)
    {
        double dx = x - slab[0], dz = z - slab[1];
        return Math.Abs(dx * slab[2] + dz * slab[3]) <= slab[4] - margin && Math.Abs(dx * slab[3] - dz * slab[2]) <= slab[5] - margin;
    }

    static bool HallOnSlabs(List<double[]> slabs, double x, double z, double margin)
    {
        foreach (var slab in slabs) if (HallOnSlab(slab, x, z, margin)) return true;
        return false;
    }

    // The top edge across a slab's far end or its near end (HallRelief.SlabEnd reads it off the slab's cube so).
    static SH.Edge HallSlabEdge(double[] slab, bool far)
    {
        double s = far ? 1.0 : -1.0, ex = slab[0] + slab[2] * slab[4] * s, ez = slab[1] + slab[3] * slab[4] * s;
        double rx = slab[3], rz = -slab[2], w = slab[5];
        return SH.Ordered(ex - rx * w, ez - rz * w, ex + rx * w, ez + rz * w, far ? slab[7] : slab[6]);
    }

    // On a floating stone's square at rest (as the art turns it).
    static bool HallOnSquare(SH.Square s, double x, double z)
    {
        double a = s.Yaw * Math.PI / 180.0, dx = x - s.X, dz = z - s.Z;
        return Math.Abs(dx * Math.Cos(a) - dz * Math.Sin(a)) <= s.Half && Math.Abs(dx * Math.Sin(a) + dz * Math.Cos(a)) <= s.Half;
    }

    // Where a spot is round the hub, in degrees, taken near `near` (the spiral goes round more than once).
    static double HallAngle(double x, double z, double near)
    {
        double phi = Math.Atan2(z - SH.HubZ, x - SH.HubX) * 180.0 / Math.PI;
        while (phi < near - 180.0) phi += 360.0;
        while (phi > near + 180.0) phi -= 360.0;
        return phi;
    }

    // The lifting wheel's paddles and gold handles as the model draws them (ArtSource sorting_machines_model.py lift_wheel,
    // over the code's colliders), in the site's frame with the wheel turned `angle`: three planks 4.15 .. 5.4 m out with
    // their battens behind, the handle's grips and brackets in front. Only those within 80 degrees of (y, z).
    static List<double[][]> NoriaPaddles(double angle, double y, double z)
    {
        var parts = new List<double[][]>();
        double at = Math.Atan2(z, y) * 180.0 / Math.PI;
        for (int i = 0; i < 8; i++)
        {
            double off = ((angle + i * 45.0 - at) % 360.0 + 540.0) % 360.0 - 180.0;
            if (Math.Abs(off) > 80.0) continue;
            parts.Add(YardArm(angle + i * 45.0, 4.15, 5.4, -.235, .2));
            parts.Add(YardArm(angle + i * 45.0, 4.55, 4.75, .18, .43));
        }
        return parts;
    }

    // Bucket `k` at `time` in the site's frame (y, z): its floor, its near gate, its sides (full height, then lower
    // round the pins), its front gate with the sides on it; with `rider`, the room over its floor a pawn stands in.
    static List<double[][]> NoriaBucketParts(CY.Noria n, int k, double time, bool rider)
    {
        CY.Pivot(n, k, time, out double py, out double pz);
        double floor = py - CY.Hang, bottom = floor - CY.Floor, near = pz - CY.Near, far = pz + CY.Far;
        double g = CY.NearGate(n, k, time) * CY.Wall, f = CY.FrontGate(n, k, time) * CY.Wall;
        var parts = new List<double[][]>();
        if (rider)
        {
            parts.Add(YardBox(floor, floor + 1.85, near + CY.Board, far - CY.Board));
            return parts;
        }
        parts.Add(YardBox(bottom, floor, near + CY.Board, far - CY.Board));
        parts.Add(YardBox(bottom - g, floor + CY.Wall - g, near, near + CY.Board));
        parts.Add(YardBox(bottom, floor + CY.Wall, near, pz + CY.NotchFrom));
        parts.Add(YardBox(bottom, floor + CY.NotchHigh, pz + CY.NotchFrom, pz + CY.SideTo));
        parts.Add(YardBox(bottom - f, floor + CY.Wall - f, pz + CY.SideTo, far));
        return parts;
    }

    // Whether bucket `k` carries riders at `time`: standing at the basin's edge, on its way up, at the landing.
    static bool NoriaRiding(CY.Noria n, int k, double time)
    {
        long s = CY.StopAt(n, time, out _, out double left);
        if (s < 0 || !CY.HungBy(n, k, CY.StopStart(n, s))) return false;
        int station = CY.Station(n, k, s);
        return left >= 0.0 ? station <= 2 : station <= 1;
    }
    public static int Main()
    {
        try
        {
            Test("R1109 Sword Fight on the result stage: the ribbon is the falls caused, most first, the best decides; a side's count is its score", () => {
                var r = new MatchResult { Sword = true, WinningTeam = 1 };
                r.Score[0] = 3; r.Score[1] = 11;
                r.Players.Add(new ResultPlayer { Name = "a", Team = 0, Knockouts = 2, Falls = 5 });
                r.Players.Add(new ResultPlayer { Name = "b", Team = 1, Knockouts = 5, Falls = 1 });
                r.Players.Add(new ResultPlayer { Name = "c", Team = 1, Knockouts = 5, Falls = 0 });
                r.Players.Add(new ResultPlayer { Name = "d", Team = 0, Knockouts = 0, Falls = 4 });
                var order = r.FinishOrder();
                Check(order.Count == 3, "three caused a fall");
                Check(order[0].Player.Name == "c" && order[0].Clinched && order[0].Place == 1, "the best: most falls caused, fewer taken");
                Check(order[1].Player.Name == "b" && !order[1].Clinched && order[2].Player.Name == "a", "then by falls caused");
                Check(order.All(o => !o.CountsToWin), "no goal in Sword Fight");
                Check(r.GoalCount(0) == 3 && r.GoalCount(1) == 11, "the score, not the finishers");
                Check(r.NotFinished(0).Count == 1 && r.NotFinished(0)[0].Name == "d" && r.NotFinished(1).Count == 0, "who caused none");
                var pawnRush = MatchResult.Example(0);
                Check(pawnRush.FinishOrder().Count(o => o.Clinched) == 1 && pawnRush.GoalCount(0) == 4, "Pawn Rush's as before");
            });
            Test("R1108 rank guard: a book grows over Steam's count only by the ranked matches this PC started (and 2 more); wins no faster than matches", () => {
                var steam = new ModeTotals { RankedGames = 30, RankedWins = 15 };
                Check(RankGuard.Growth(new ModeTotals { RankedGames = 30, RankedWins = 15 }, steam, 0, out _), "the same count goes up");
                Check(RankGuard.Growth(new ModeTotals { RankedGames = 33, RankedWins = 17 }, steam, 1, out _), "one played and two of slack");
                Check(!RankGuard.Growth(new ModeTotals { RankedGames = 34, RankedWins = 16 }, steam, 1, out string why) && why.Length > 0, "four more with one played");
                Check(RankGuard.Growth(new ModeTotals { RankedGames = 40, RankedWins = 20 }, steam, 10, out _), "ten played");
                Check(!RankGuard.Growth(new ModeTotals { RankedGames = 31, RankedWins = 18 }, steam, 1, out _), "three more wins from one more match");
                Check(!RankGuard.Growth(new ModeTotals { RankedGames = 5, RankedWins = 6 }, null, 5, out _), "more wins than matches");
                Check(RankGuard.Growth(new ModeTotals { RankedGames = 2, RankedWins = 1 }, null, 0, out _), "no Steam line, two of slack");
                Check(RankGuard.Growth(new ModeTotals(), null, 0, out _), "nothing at all");
            });
            Test("R1108 rank guard: the seal reads its own book, not an edited one, another owner's or other matches still to go", () => {
                string book = new RecordBook().Encode(), pending = RankGuard.PendingText(1, 2);
                string seal = RankGuard.Seal("76561190000000001", book, pending);
                Check(RankGuard.Sealed("76561190000000001", book, pending, seal), "its own book");
                Check(!RankGuard.Sealed("76561190000000001", book + "x", pending, seal), "an edited book");
                Check(!RankGuard.Sealed("76561190000000002", book, pending, seal), "another owner");
                Check(!RankGuard.Sealed("76561190000000001", book, RankGuard.PendingText(9, 2), seal), "more matches to go");
                Check(!RankGuard.Sealed("76561190000000001", book, pending, ""), "no seal");
                RankGuard.ReadPending(pending, out int rush, out int sword);
                Check(rush == 1 && sword == 2, "pending reads back");
                RankGuard.ReadPending("x,-3", out rush, out sword);
                Check(rush == 0 && sword == 0, "a broken pending reads as none");
            });
            Test("R1108 rank guard: a downloaded line is kept only when its numbers can be true by today", () => {
                int began = RankGuard.BoardsBegan, today = began + 25;
                Check(RankGuard.Plausible(RankBoard.SwordFight, 400, 220, today, today), "400 Sword Fight matches in 26 days");
                Check(!RankGuard.Plausible(RankBoard.SwordFight, 99999, 99999, today, today), "99,999 matches");
                Check(!RankGuard.Plausible(RankBoard.PawnRush, RankGuard.MostBy(RankBoard.PawnRush, today) + 1, 0, today, today), "one over the day cap");
                Check(RankGuard.Plausible(RankBoard.PawnRush, 50, 20, today + 1, today), "a clock a day ahead");
                Check(!RankGuard.Plausible(RankBoard.PawnRush, 50, 20, today + 30, today), "a last match a month ahead");
                Check(!RankGuard.Plausible(RankBoard.PawnRush, 20, 21, today, today), "more wins than matches");
            });
            Test("Pawn Rush draws two different mini-games and leaves out the previous round's", () => {
                var seen = new HashSet<int>();
                for (int seed = 0; seed < 400; seed++)
                {
                    var d = PawnRushMissions.Choose(seed);
                    Check(d.First != d.Second, "two different games");
                    Check(d.First >= 0 && d.First < PawnRushMissions.Count && d.Second >= 0 && d.Second < PawnRushMissions.Count, "in the pool");
                    var e = PawnRushMissions.Choose(seed + 1000, d.First, d.Second);
                    Check(e.First != d.First && e.First != d.Second && e.Second != d.First && e.Second != d.Second, "shuffle bag");
                    seen.Add(d.First); seen.Add(d.Second);
                }
                Check(seen.Count == PawnRushMissions.Count, "every game comes up");
                var a = PawnRushMissions.Choose(77, 1, 3); var b = PawnRushMissions.Choose(77, 1, 3);
                Check(a.First == b.First && a.Second == b.Second, "same seed, same draw"); });
            Test("Pawn Rush draw falls back to 'different games' when too few are enabled", () => {
                var on = new[] { true, false, true, false, false, false, false, false, false, false };
                for (int seed = 0; seed < 50; seed++)
                {
                    var d = PawnRushMissions.Choose(seed, 0, 2, on);
                    Check((d.First == 0 && d.Second == 2) || (d.First == 2 && d.Second == 0), "both enabled games, once each");
                }
                bool threw = false;
                try { PawnRushMissions.Choose(1, -1, -1, new[] { true, false, false, false, false }); } catch (ArgumentException) { threw = true; }
                Check(threw, "one game cannot fill two plazas"); });
            Test("Pawn Rush draw (v1.0 §2.5): never two games of the same group in a round, 1,000 seeds", () => {
                Check(PawnRushMissions.Group.Length == PawnRushMissions.Count && PawnRushMissions.Ids.Length == PawnRushMissions.Count
                      && PawnRushMissions.Names.Length == PawnRushMissions.Count && PawnRushMissions.Hints.Length == PawnRushMissions.Count, "tables");
                // R679: a section round's briefing line for every game, two clauses, and no count in it (R543 sizes the games)
                Check(PawnRushMissions.HowTo.Length == PawnRushMissions.Count, "a briefing line for every game");
                foreach (var how in PawnRushMissions.HowTo)
                    Check(how.Split(new[] { " · " }, StringSplitOptions.None).Length == 2 && !System.Text.RegularExpressions.Regex.IsMatch(how, "(?<!×)[0-9]+(칸|개|장|바퀴|번| m)"), "two clauses and no count (H's 3×3 is a shape): " + how);
                int last1 = -1, last2 = -1;
                for (int seed = 0; seed < 1000; seed++)
                {
                    var d = PawnRushMissions.Choose(seed, last1, last2);
                    Check(d.First != d.Second && PawnRushMissions.Group[d.First] != PawnRushMissions.Group[d.Second], "same group, seed " + seed);
                    Check(d.First != last1 && d.First != last2 && d.Second != last1 && d.Second != last2, "previous round, seed " + seed);
                    last1 = d.First; last2 = d.Second;
                }
                // Only pulling games on: the group rule gives way, two different games still.
                var pulls = new bool[PawnRushMissions.Count];
                pulls[PawnRushMissions.Drawbridge] = pulls[PawnRushMissions.Capstan] = true;
                var p = PawnRushMissions.Choose(5, PawnRushMissions.Drawbridge, PawnRushMissions.Capstan, pulls);
                Check(p.First != p.Second, "a short pool still gives two"); });
            Test("Pawn Rush mini-game progress keeps its quarter latches and caps workers at four", () => {
                Check(PawnRushMissions.Latched(.30, .20) == .25, "back to the latch only");
                Check(PawnRushMissions.Latched(.30, .27) == .27, "above the latch it goes back");
                Check(PawnRushMissions.Latched(.50, .10) == .50, "exactly on a latch stays");
                Check(PawnRushMissions.Latched(.10, .0) == .0 && PawnRushMissions.Latched(.9, 1.4) == 1.0, "clamped to 0..1");
                Check(PawnRushMissions.Latched(.4, double.NaN) == .4, "NaN ignored");
                Check(PawnRushMissions.Workers(6) == 4 && PawnRushMissions.Workers(3) == 3 && PawnRushMissions.Workers(-1) == 0, "four at most"); });
            Test("Section random is mulberry32: the blockout page's numbers, same seed same stream", () => {
                var r = new SeededRandom(1);
                Check(r.NextUInt() == 2693262067u && r.NextUInt() == 11749833u && r.NextUInt() == 2265367787u, "mulberry32(1)");
                var q = new SeededRandom(123456789);
                Check(q.NextUInt() == 1107202814u && q.NextUInt() == 4169434471u, "mulberry32(123456789)");
                var a = new SeededRandom(SeededSchedule.Hash(7, 2)); var b = new SeededRandom(SeededSchedule.Hash(7, 2));
                for (int i = 0; i < 50; i++) Check(a.Next(10) == b.Next(10), "same seed");
                Check(SeededSchedule.Hash(7, 2) != SeededSchedule.Hash(7, 3) && SeededSchedule.Hash(7, 2) != SeededSchedule.Hash(8, 2), "mixed");
                Check(PawnRushSections.SectionSeed(5, 2) != PawnRushSections.SectionSeed(5, 4), "slots differ"); });
            Test("Pawn Rush round: one prefab per section, shared games once a round, the previous pick left out", () => {
                Check(PawnRushSections.Kind.Length == PawnRushSections.SlotCount && PawnRushSections.SlotNames.Length == PawnRushSections.SlotCount, "tables");
                // R688: six sections - obstacle, mini-game, obstacle, mini-game, obstacle, the ending.
                Check(PawnRushSections.SlotCount == 6 && string.Join("", PawnRushSections.Kind) == "010102", "obstacle, game, obstacle, game, obstacle, ending");
                // Obstacle slots 1-x / 2-x / 3-x, the two mini-game slots share ten games, one ending.
                var games = new[] { 100, 101, 102, 103, 104, 105, 106, 107, 108, 109 };
                var options = new[] { new[] { 10, 11, 12 }, games, new[] { 20, 21 }, games, new[] { 30 }, new[] { 40 } };
                int[] last = null;
                var seenGames = new HashSet<int>();
                for (int seed = 0; seed < 500; seed++)
                {
                    var p = PawnRushSections.Choose(seed, options, last);
                    Check(p.Length == 6 && p[4] == 30 && p[5] == 40, "single options");
                    Check(p[1] != p[3], "two different games, seed " + seed);
                    for (int s = 0; s < 6; s++) Check(Array.IndexOf(options[s], p[s]) >= 0, "from its own list");
                    if (last != null) Check(p[0] != last[0] && p[2] != last[2] && p[1] != last[1], "previous round left out, seed " + seed);
                    seenGames.Add(p[1]); seenGames.Add(p[3]);
                    last = p;
                }
                Check(seenGames.Count == 10, "every game comes up");
                var x = PawnRushSections.Choose(9, options); var y = PawnRushSections.Choose(9, options);
                for (int s = 0; s < 6; s++) Check(x[s] == y[s], "same seed, same round");
                var holes = PawnRushSections.Choose(3, new[] { new int[0], null, new[] { 5 }, new[] { 5 } });
                Check(holes[0] == -1 && holes[1] == -1 && holes[2] == 5 && holes[3] == 5, "empty slots and a one-prefab list"); });
            Test("Pawn Rush course table (R548): read as written, the round's own draw by name", () => {
                var rows = new List<PawnRushCourseTable.Row>
                {
                    new PawnRushCourseTable.Row(0, "A1", "왕실 수로 정원"), new PawnRushCourseTable.Row(0, "A2", "왕실 마차뜰"),
                    new PawnRushCourseTable.Row(1, "G1", "해자 도개교"), new PawnRushCourseTable.Row(1, "G2", "정문 쇠살문 누각"),
                    new PawnRushCourseTable.Row(1, "G3", "정문 의장 광장"), new PawnRushCourseTable.Row(2, "B1", "대계단 현관홀"),
                    new PawnRushCourseTable.Row(3, "G2", "정문 쇠살문 누각"), new PawnRushCourseTable.Row(3, "G4", "왕궁 서고"),
                    new PawnRushCourseTable.Row(4, "C1", "국왕 작전실"), new PawnRushCourseTable.Row(5, "F", "국왕 알현실"),
                };
                // A byte order mark, Windows line ends, comments, a line that is not one, a slot out of range and a key
                // listed twice in its slot: none of them changes the table.
                string text = "﻿" + PawnRushCourseTable.Format(rows, "two lines\nof header").Replace("\n", "\r\n")
                            + "junk line\n9\tX\tout of range\n0\tA1\ttwice\n";
                var table = PawnRushCourseTable.Parse(text);
                Check(table.Count == rows.Count, "every row once: " + table.Count);
                Check(table.Names(0)[0] == "왕실 수로 정원" && table.Names(1).Count == 3 && table.Names(1)[1] == "정문 쇠살문 누각", "names in order");
                // PawnRushSectionSet.Options numbers the prefabs as they first appear, slot after slot: the same by hand.
                var options = new[] { new[] { 0, 1 }, new[] { 2, 3, 4 }, new[] { 5 }, new[] { 3, 6 }, new[] { 7 }, new[] { 8 } };
                for (int seed = -50; seed < 400; seed++)
                {
                    var ids = PawnRushSections.Choose(seed, options);
                    var picks = table.Picks(seed);
                    var shown = table.PickNames(seed);
                    for (int s = 0; s < PawnRushSections.SlotCount; s++)
                    {
                        int k = Array.IndexOf(options[s], ids[s]);
                        Check(picks[s] == k && shown[s] == table.Names(s)[k], "seed " + seed + " slot " + s);
                    }
                }
                var empty = PawnRushCourseTable.Parse("# nothing yet\n");
                Check(empty.Count == 0 && empty.PickNames(3).Length == PawnRushSections.SlotCount && empty.PickNames(3)[2] == "", "an empty table names nothing"); });
            // R1124 follow-up (the user 2026-12-20: "방 생성에서 방 설정 누르면 봇 성격 고르는 걸로 해서 만들어").
            Test("R1124 a room's bot picks: a type and a level a seat, every seat at once, nothing past the lists", () => {
                Check(BotSeatPicks.Seat(0, 0) == 0 && BotSeatPicks.Seat(1, 2) == 8 && BotSeatPicks.SeatName(8) == "B3" && BotSeatPicks.SeatName(5) == "W6", "seats: white 0..5, black 6..11");
                string picks = BotSeatPicks.With(BotSeatPicks.With("", 8, false, 2), 8, true, 1);
                Check(BotSeatPicks.Type(picks, 8) == 2 && BotSeatPicks.Level(picks, 8) == 1 && BotSeatPicks.Type(picks, 0) == 0 && picks.Length == BotSeatPicks.Seats, "a seat reads back: " + picks);
                Check(BotSeatPicks.TypeId(picks, 8, false) == "troll" && BotSeatPicks.TypeId(picks, 8, true) == "counter" && BotSeatPicks.LevelId(picks, 8) == "novice" && BotSeatPicks.TypeId(picks, 0, false) == null, "ids by mode");
                string all = BotSeatPicks.With(picks, BotSeatPicks.AllSeats, false, 7);
                Check(BotSeatPicks.Type(all, 0) == 7 && BotSeatPicks.Type(all, 11) == 7 && BotSeatPicks.Level(all, 8) == 1 && BotSeatPicks.Level(all, 0) == 0, "every seat's type, each seat's level kept: " + all);
                Check(BotSeatPicks.Type(BotSeatPicks.With(picks, 8, false, 8), 8) == 0 && BotSeatPicks.Level(BotSeatPicks.With(picks, 8, true, 4), 8) == 0 && BotSeatPicks.With(picks, 13, false, 1) == picks, "past the lists: drawn; no such seat: no change");
                Check(BotSeatPicks.With(BotSeatPicks.With(picks, 8, false, 0), 8, true, 0) == "" && !BotSeatPicks.Any("") && BotSeatPicks.Clean("zz!") == "" && BotSeatPicks.Type("2", 0) == 2, "every seat drawn is empty; junk reads drawn; a short one reads its seats");
                Check(BotSeatPicks.Describe(picks, false) == "B3 훼방꾼/초보" && BotSeatPicks.Describe("", true) == "모두 무작위", "the log line: " + BotSeatPicks.Describe(picks, false));
                Check(BotSeatPicks.RushTypes.Length == BotSeatPicks.TypeCount && BotSeatPicks.SwordTypes.Length == BotSeatPicks.TypeCount && BotSeatPicks.RushNames.Length == BotSeatPicks.TypeCount && BotSeatPicks.SwordNames.Length == BotSeatPicks.TypeCount, "seven of each"); });
            // R1117 (the user 2026-12-18: "방생성에서 현재 있는 모든 코스 맵이랑 미니게임을 선택 할 수 있게 해줘서 그게 실제로 나오게 해").
            Test("R1117 a room's course picks: packed slot by slot, drafts on the table's list, pinned alike by the round and the reveal", () => {
                int packed = PawnRushCoursePicks.With(PawnRushCoursePicks.With(0, 0, 3), 3, 15);
                Check(PawnRushCoursePicks.Get(packed, 0) == 3 && PawnRushCoursePicks.Get(packed, 3) == 15 && PawnRushCoursePicks.Get(packed, 1) == 0, "slots read back");
                Check(PawnRushCoursePicks.Get(PawnRushCoursePicks.With(packed, 0, 0), 0) == 0 && PawnRushCoursePicks.With(packed, 2, 16) == packed, "back to the draw; a pick out of range is the draw");
                Check(PawnRushCoursePicks.Clean(-7) == 0 && PawnRushCoursePicks.Get(-7, 0) == 0 && !PawnRushCoursePicks.Any(0) && PawnRushCoursePicks.Any(packed), "nothing below 0");
                Check(PawnRushCoursePicks.Describe(0) == "무작위" && PawnRushCoursePicks.Describe(packed) == "1 = 3 · 4 = 15", "the log line: " + PawnRushCoursePicks.Describe(packed));
                var rows = new List<PawnRushCourseTable.Row>
                {
                    new PawnRushCourseTable.Row(0, "A1", "왕실 수로 정원"), new PawnRushCourseTable.Row(0, "D1", "나이트 마구간", true),
                    new PawnRushCourseTable.Row(0, "A2", "왕실 마차뜰"), new PawnRushCourseTable.Row(0, "D2", "깃발 연무뜰", true),
                    new PawnRushCourseTable.Row(1, "G1", "해자 도개교"), new PawnRushCourseTable.Row(1, "G2", "정문 쇠살문 누각"),
                    new PawnRushCourseTable.Row(2, "B1", "대계단 현관홀"), new PawnRushCourseTable.Row(2, "D3", "왕실 시계탑", true),
                    new PawnRushCourseTable.Row(3, "G2", "정문 쇠살문 누각"), new PawnRushCourseTable.Row(3, "G4", "왕궁 서고"),
                    new PawnRushCourseTable.Row(4, "C1", "국왕 작전실"), new PawnRushCourseTable.Row(5, "F", "국왕 알현실"),
                };
                var table = PawnRushCourseTable.Parse(PawnRushCourseTable.Format(rows, "drafts"));
                Check(table.Count == rows.Count && table.Drawn(0) == 2 && table.Names(0).Count == 4, "drafts kept: " + table.Drawn(0) + " of " + table.Names(0).Count);
                Check(table.Names(0)[0] == "왕실 수로 정원" && table.Names(0)[1] == "왕실 마차뜰" && table.Names(0)[2] == "나이트 마구간" && table.Names(0)[3] == "깃발 연무뜰", "the slot's own first, then its drafts");
                // A table without drafts draws as before: the drafts never come up from a seed.
                var plain = PawnRushCourseTable.Parse(PawnRushCourseTable.Format(rows.FindAll(r => !r.Draft), ""));
                for (int seed = 0; seed < 300; seed++)
                {
                    var a = table.Picks(seed); var b = plain.Picks(seed);
                    for (int s = 0; s < PawnRushSections.SlotCount; s++) Check(a[s] == b[s] && a[s] < table.Drawn(s), "drafts change the draw, seed " + seed + " slot " + s);
                }
                // The room picks a draft, a section and a shared mini-game: every seed shows them, and the shared game is
                // not drawn into the other mini-game slot.
                int room = PawnRushCoursePicks.With(PawnRushCoursePicks.With(PawnRushCoursePicks.With(0, 0, 4), 2, 1), 3, 1);
                for (int seed = 0; seed < 300; seed++)
                {
                    var names = table.PickNames(seed, 0, room);
                    Check(names[0] == "깃발 연무뜰" && names[2] == "대계단 현관홀" && names[3] == "정문 쇠살문 누각" && names[1] == "해자 도개교", "pinned, seed " + seed + ": " + string.Join(", ", names));
                }
                // The round numbers the same way: the section set's options, then its lists through Choices.
                var distinct = new List<string>();
                var options = table.Options(distinct);
                var choices = table.Choices(distinct);
                Check(distinct.Count == 11 && choices[0].Length == 4 && choices[0][2] == distinct.IndexOf("D1") && distinct.IndexOf("D1") == 8, "drafts numbered after the drawn: " + string.Join(",", distinct));
                PawnRushCoursePicks.Pin(options, choices, room);
                Check(options[0].Length == 1 && distinct[options[0][0]] == "D2" && options[1].Length == 1 && distinct[options[1][0]] == "G1", "pinned options, and the shared game off the other slot");
                // A pick past its slot's list leaves the slot to the draw.
                var past = table.Picks(5, 0, PawnRushCoursePicks.With(0, 4, 9));
                Check(past[4] == table.Picks(5)[4], "a pick past the list"); });
            Test("Grand stair hall rolls: ten minutes keep the three rules, use all four lanes, about 40% statues", () => {
                for (int seed = 1; seed <= 30; seed++)
                {
                    var s = new RollingSchedule(SeededSchedule.Hash(seed, 1), 1000.0);
                    s.Advance(1600.0);
                    // R680: a roll every 1.2 to 2 s (was 1.6 to 2.6)
                    Check(s.Count > 300 && s.Count < 500, "about one every 1.6 s: " + s.Count);
                    var lanes = new int[4];
                    int statues = 0;
                    for (int i = 0; i < s.Count; i++)
                    {
                        var e = s[i];
                        lanes[e.Lane]++;
                        if (e.Statue) statues++;
                        Check(e.Serial == i, "serials in order");
                        if (i > 0) Check(e.Time - s[i - 1].Time >= 1.2 - 1e-9 && e.Time - s[i - 1].Time <= 2.0 + 1e-9, "gap 1.2 ~ 2 s");
                        int inWindow = e.Statue ? 1 : 0;
                        for (int j = i - 1; j >= 0 && e.Time - s[j].Time < 4.0; j--)
                        {
                            var o = s[j];
                            if (e.Time - o.Time < 3.0) Check(o.Lane != e.Lane, "rule 1, seed " + seed);
                            if (e.Statue && o.Statue && e.Time - o.Time < 1.5) Check(Math.Abs(o.Lane - e.Lane) != 1, "rule 2, seed " + seed);
                            if (e.Statue && o.Statue) inWindow++;
                        }
                        Check(inWindow <= 2, "rule 3, seed " + seed);
                    }
                    for (int l = 0; l < 4; l++) Check(lanes[l] > 30, "lane " + l + " used");
                    double share = statues / (double)s.Count;
                    Check(share > .3 && share <= .41, "statue share " + share);
                    // Same seed, same list (every PC); a later Advance does not change what was written.
                    var t = new RollingSchedule(SeededSchedule.Hash(seed, 1), 1000.0);
                    t.Advance(1300.0); t.Advance(1600.0);
                    Check(t.Count == s.Count, "same count");
                    for (int i = 0; i < s.Count; i++) Check(t[i].Time == s[i].Time && t[i].Lane == s[i].Lane && t[i].Statue == s[i].Statue, "same list");
                }
                var u = new RollingSchedule(SeededSchedule.Hash(1, 1), 0.0); var v = new RollingSchedule(SeededSchedule.Hash(2, 1), 0.0);
                u.Advance(60); v.Advance(60);
                bool differs = false;
                for (int i = 0; i < Math.Min(u.Count, v.Count); i++) differs |= u[i].Lane != v[i].Lane || u[i].Statue != v[i].Statue;
                Check(differs, "another seed, another order");
                u.Prune(30.0);
                Check(u.Count > 0 && u[0].Time >= 30.0, "pruned"); });
            Test("Grand stair hall chandeliers: ten minutes keep 6 m apart, inside the landing, off the king's base", () => {
                for (int seed = 1; seed <= 30; seed++)
                {
                    var c = new ChandelierSchedule(SeededSchedule.Hash(seed, 2), 50.0);
                    c.Advance(650.0);
                    // R680: a drop every 0.5 to 1 s (was 0.7 to 1.4), busy for 2 s (was 2.2)
                    Check(c.Count > 500 && c.Count < 1250, "about four in three seconds: " + c.Count);
                    for (int i = 0; i < c.Count; i++)
                    {
                        var d = c[i];
                        Check(d.X >= -13 && d.X <= 13 && d.Z >= 54 && d.Z <= 65, "in the area");
                        Check(!(d.X > -2 && d.X < 2 && d.Z > 61 && d.Z < 65), "not on the king's base");
                        if (i > 0) Check(d.Time - c[i - 1].Time >= .5 - 1e-9, "at least 0.5 s apart");
                        for (int j = i - 1; j >= 0 && d.Time - c[j].Time < 2.0; j--)
                        {
                            double dx = d.X - c[j].X, dz = d.Z - c[j].Z;
                            Check(dx * dx + dz * dz >= 36 - 1e-9, "6 m from a drop still warning or just fallen, seed " + seed);
                        }
                    }
                }
                var a = new ChandelierSchedule(9, 0); var b = new ChandelierSchedule(9, 0);
                a.Advance(30); b.Advance(10); b.Advance(30);
                Check(a.Count == b.Count, "same count");
                for (int i = 0; i < a.Count; i++) Check(a[i].X == b[i].X && a[i].Z == b[i].Z && a[i].Time == b[i].Time, "same drops"); });
            Test("Grand stair hall wings: one for 3 and 4 a side (either, by the seed), both from 5", () => {
                Check(!GrandStairHallRules.BothWings(3) && !GrandStairHallRules.BothWings(4), "one wing");
                Check(GrandStairHallRules.BothWings(5) && GrandStairHallRules.BothWings(6), "two wings");
                var seen = new HashSet<int>();
                for (int seed = 0; seed < 64; seed++)
                {
                    int open = GrandStairHallRules.OpenWing(seed);
                    seen.Add(open);
                    Check(GrandStairHallRules.WingOpen(open, 3, seed) && !GrandStairHallRules.WingOpen(1 - open, 3, seed), "the other is shut");
                    Check(GrandStairHallRules.WingOpen(0, 6, seed) && GrandStairHallRules.WingOpen(1, 6, seed), "six a side: both");
                }
                Check(seen.Count == 2, "west and east both come up"); });
            Test("Royal water garden boats: lanes from the seed, neighbours opposite ways (R1025), 24 m apart, sunk while they wrap, a wrap a cut (R531)", () => {
                var speeds = new HashSet<double>(RoyalWaterGardenRules.Speeds);
                var dirs = new int[2];
                for (int seed = 1; seed <= 500; seed++)
                {
                    var lanes = RoyalWaterGardenRules.RollBoatLanes(seed);
                    Check(lanes.Length == RoyalWaterGardenRules.Lanes, "four lanes");
                    bool east = false, west = false;
                    foreach (var l in lanes)
                    {
                        Check(l.Dir == 1 || l.Dir == -1, "a way");
                        Check(speeds.Contains(l.Speed), "a listed speed");
                        Check(l.Offset >= 0 && l.Offset < RoyalWaterGardenRules.Spacing, "offset inside one spacing");
                        east |= l.Dir > 0; west |= l.Dir < 0;
                        dirs[l.Dir > 0 ? 0 : 1]++;
                    }
                    Check(east && west, "both ways, seed " + seed);
                    // R1025: neighbouring lanes run opposite ways, so a boat of the next lane comes alongside within 6 s,
                    // wherever the boats were rolled (the 12-07 test: same way, same speed - they never met).
                    for (int i = 0; i + 1 < lanes.Length; i++)
                    {
                        Check(lanes[i].Dir == -lanes[i + 1].Dir, "neighbours opposite ways, seed " + seed);
                        Check(RoyalWaterGardenRules.NeighbourWait(lanes[i], lanes[i + 1]) <= 6.0 + 1e-9, "next boat level within 6 s");
                        if (seed > 40) continue;
                        // From any moment, boat 0 of this lane has a boat of the next lane 2 m or more alongside within 6 s.
                        for (double t0 = 0; t0 < 30; t0 += .37)
                        {
                            bool met = false;
                            for (double t = t0; t <= t0 + 6.0 && !met; t += .02)
                            {
                                double x = RoyalWaterGardenRules.BoatX(lanes[i], 0, t);
                                for (int k = 0; k < RoyalWaterGardenRules.BoatsPerLane; k++)
                                {
                                    double d = Math.Abs(RoyalWaterGardenRules.BoatX(lanes[i + 1], k, t) - x);
                                    d = Math.Min(d, RoyalWaterGardenRules.Loop - d);
                                    met |= d <= RoyalWaterGardenRules.BoatLength - 2.0;
                                }
                            }
                            Check(met, "alongside within 6 s, seed " + seed + " lanes " + i + "/" + (i + 1) + " from " + t0);
                        }
                    }
                    var again = RoyalWaterGardenRules.RollBoatLanes(seed);
                    for (int i = 0; i < lanes.Length; i++)
                        Check(again[i].Dir == lanes[i].Dir && again[i].Speed == lanes[i].Speed && again[i].Offset == lanes[i].Offset, "same seed, same lanes");
                }
                Check(dirs[0] > 600 && dirs[1] > 600, "east and west about as often: " + dirs[0] + " / " + dirs[1]);
                Check(RoyalWaterGardenRules.WaterBetween == 18.0, "18 m of water between the boats of a lane");
                // Along a lane: inside the loop, the two boats a spacing apart, moving at the lane's speed, and sunk
                // whenever one wraps from one end to the other. Scene time and Unix time alike.
                foreach (double start in new[] { 0.0, 1.7e9 })
                    for (int seed = 1; seed <= 20; seed++)
                        foreach (var l in RoyalWaterGardenRules.RollBoatLanes(seed))
                        {
                            double dt = .01, half = RoyalWaterGardenRules.Loop * .5;
                            double[] before = { RoyalWaterGardenRules.BoatX(l, 0, start), RoyalWaterGardenRules.BoatX(l, 1, start) };
                            for (double t = start + dt; t < start + 60; t += dt)
                                for (int k = 0; k < 2; k++)
                                {
                                    double x = RoyalWaterGardenRules.BoatX(l, k, t);
                                    Check(x >= -half - 1e-6 && x < half + 1e-6, "inside the loop");
                                    double step = x - before[k];
                                    if (Math.Abs(step) > 1)
                                        Check(RoyalWaterGardenRules.BoatDrop(x) == RoyalWaterGardenRules.DiveDepth
                                              && RoyalWaterGardenRules.BoatDrop(before[k]) == RoyalWaterGardenRules.DiveDepth, "wraps only when sunk");
                                    else Check(Math.Abs(step - l.Dir * l.Speed * dt) < 1e-3, "lane speed, way");
                                    // R531: the wrap is told as a cut (GardenBoat puts the body there), a step never is.
                                    Check(RoyalWaterGardenRules.BoatWraps(l, k, t - dt, t) == (Math.Abs(step) > 1), "a wrap and only a wrap is a cut");
                                    before[k] = x;
                                    if (k == 1)
                                    {
                                        double apart = Math.Abs(before[1] - before[0]);
                                        apart = Math.Min(apart, RoyalWaterGardenRules.Loop - apart);
                                        Check(Math.Abs(apart - RoyalWaterGardenRules.Spacing) < 1e-3, "a spacing apart");
                                    }
                                }
                        }
                Check(RoyalWaterGardenRules.BoatDrop(0) == 0 && RoyalWaterGardenRules.BoatDrop(-20.5) == 0, "afloat in sight");
                Check(RoyalWaterGardenRules.BoatDrop(21.7) > 0 && RoyalWaterGardenRules.BoatDrop(21.7) < RoyalWaterGardenRules.DiveDepth, "sinking under the tunnel");
                bool differs = false;
                var one = RoyalWaterGardenRules.RollBoatLanes(1); var two = RoyalWaterGardenRules.RollBoatLanes(2);
                for (int i = 0; i < one.Length; i++) differs |= one[i].Dir != two[i].Dir || one[i].Speed != two[i].Speed;
                Check(differs, "another seed, other lanes"); });
            Test("Royal water garden pontoon (R1056): each lane's boats row to the line and alongside it, never passing or touching, smoothly, within 10 s", () => {
                double longest = 0;
                int cases = 0, zeroToLine = 0;
                foreach (double start in new[] { 0.0, 1.7e9 })
                    for (int seed = 1; seed <= 60; seed++)
                        foreach (var l in RoyalWaterGardenRules.RollBoatLanes(seed))
                            for (double from = start; from < start + 30; from += .37)
                            {
                                var m = new[] { RoyalWaterGardenRules.MoorPath(l, 0, from), RoyalWaterGardenRules.MoorPath(l, 1, from) };
                                cases++;
                                // one boat of the lane to the line, the other alongside it along the lane's way
                                bool line0 = m[0].To == RoyalWaterGardenRules.PontoonX, line1 = m[1].To == RoyalWaterGardenRules.PontoonX;
                                Check(line0 != line1, "one boat to the line, seed " + seed);
                                Check((line0 ? m[1].To : m[0].To) == RoyalWaterGardenRules.PontoonX + l.Dir * RoyalWaterGardenRules.PontoonBeside, "the other alongside, the lane's way on");
                                if (line0) zeroToLine++;
                                for (int k = 0; k < 2; k++)
                                {
                                    Check(Math.Abs(m[k].X0 - RoyalWaterGardenRules.BoatX(l, k, from)) < 1e-9, "from where it was");
                                    Check(Math.Abs(RoyalWaterGardenRules.MoorSpeed(m[k], from + 1e-6) - l.Dir * l.Speed) < 1e-3, "as fast as it went");
                                    Check(m[k].Seconds <= RoyalWaterGardenRules.MoorLongest, "moored within 10 s: " + m[k].Seconds);
                                    Check(RoyalWaterGardenRules.MoorX(m[k], from + m[k].Seconds) == m[k].To && RoyalWaterGardenRules.MoorX(m[k], from + 99) == m[k].To, "then still at its place");
                                    longest = Math.Max(longest, m[k].Seconds);
                                }
                                double last0 = m[0].X0, last1 = m[1].X0;
                                for (double t = from; t <= from + Math.Max(m[0].Seconds, m[1].Seconds) + .02; t += .02)
                                {
                                    double x0 = RoyalWaterGardenRules.MoorX(m[0], t), x1 = RoyalWaterGardenRules.MoorX(m[1], t);
                                    Check(Math.Abs(x0 - x1) >= RoyalWaterGardenRules.BoatLength + .05, "a lane's boats never touch: " + x0 + " / " + x1);
                                    Check(Math.Abs(RoyalWaterGardenRules.MoorSpeed(m[0], t)) <= RoyalWaterGardenRules.MoorTopSpeed + 1e-6
                                          && Math.Abs(RoyalWaterGardenRules.MoorSpeed(m[1], t)) <= RoyalWaterGardenRules.MoorTopSpeed + 1e-6, "no faster than 4 m/s");
                                    Check(Math.Abs(x0 - last0) <= RoyalWaterGardenRules.MoorTopSpeed * .02 + 1e-6
                                          && Math.Abs(x1 - last1) <= RoyalWaterGardenRules.MoorTopSpeed * .02 + 1e-6, "no jump");
                                    last0 = x0; last1 = x1;
                                }
                            }
                Check(longest > 6 && longest <= RoyalWaterGardenRules.MoorLongest, "the longest row: " + longest);
                Check(zeroToLine > cases * .3 && zeroToLine < cases * .7, "boat 0 and boat 1 both come to the line: " + zeroToLine + " of " + cases); });
            Test("Royal water garden geysers: one after another, 0.6 s bubbling then 1 s jet every 4 s (R680)", () => {
                double into;
                for (int k = 0; k < RoyalWaterGardenRules.Geysers; k++)
                    foreach (double cycle in new[] { 0.0, 4.0, 1.7e9 })
                    {
                        double t0 = cycle + k * RoyalWaterGardenRules.GeyserStep;
                        Check(RoyalWaterGardenRules.GeyserState(k, t0 + .01, out into) == RoyalWaterGardenRules.Jet.Warn && Math.Abs(into - .01) < 1e-4, "bubbling first, geyser " + k);
                        Check(RoyalWaterGardenRules.GeyserState(k, t0 + .59, out into) == RoyalWaterGardenRules.Jet.Warn, "0.6 s of bubbling");
                        Check(RoyalWaterGardenRules.GeyserState(k, t0 + .61, out into) == RoyalWaterGardenRules.Jet.Jet, "then the jet");
                        Check(RoyalWaterGardenRules.GeyserState(k, t0 + 1.59, out into) == RoyalWaterGardenRules.Jet.Jet, "1 s of jet");
                        Check(RoyalWaterGardenRules.GeyserState(k, t0 + 1.61, out into) == RoyalWaterGardenRules.Jet.Rest, "then rest");
                        Check(RoyalWaterGardenRules.GeyserState(k, t0 - .01, out into) == RoyalWaterGardenRules.Jet.Rest, "rest before");
                        Check(RoyalWaterGardenRules.GeyserCycleIndex(k, t0 + 4.01) == RoyalWaterGardenRules.GeyserCycleIndex(k, t0 + .01) + 1, "next eruption");
                    }
                // At any moment at most two neighbours are up, so there is always room beside them. R680: with a 4 s
                // cycle the far end fires again while the near end's last two are up - three at most, never three in a row.
                for (double t = 0; t < 20; t += .01)
                {
                    int up = 0;
                    var jets = new bool[RoyalWaterGardenRules.Geysers];
                    for (int k = 0; k < RoyalWaterGardenRules.Geysers; k++)
                        if (jets[k] = RoyalWaterGardenRules.GeyserState(k, t, out into) == RoyalWaterGardenRules.Jet.Jet) up++;
                    Check(up <= 3, "at most three jets at once: " + up);
                    for (int k = 0; k + 2 < jets.Length; k++) Check(!(jets[k] && jets[k + 1] && jets[k + 2]), "never three neighbours at once, at " + t);
                } });
            Test("Royal water garden robots: rest, wind up, sweep, hold over the water, back; low only while crossing", () => {
                double into, last = RoyalWaterGardenRules.RobotAngle(0);
                for (double t = .001; t < 12; t += .001)
                {
                    double a = RoyalWaterGardenRules.RobotAngle(t);
                    Check(a >= RoyalWaterGardenRules.RobotDown - 1e-9 && a <= RoyalWaterGardenRules.RobotWind + 1e-9, "inside its swing");
                    Check(Math.Abs(a - last) < .5, "no jump at " + t);
                    var phase = RoyalWaterGardenRules.RobotPhase(t, out into);
                    if (Math.Abs(a) < 30) Check(phase == RoyalWaterGardenRules.Swing.Sweep || phase == RoyalWaterGardenRules.Swing.Back, "low only while crossing");
                    last = a;
                }
                Check(RoyalWaterGardenRules.RobotAngle(2.2) == RoyalWaterGardenRules.RobotDown, "holds over the water");
                // R680: a swing every 4.5 s (was 6): the wind-up and the sweep as long as before, the rest 0.65 s
                Check(RoyalWaterGardenRules.RobotCycle == 4.5 && RoyalWaterGardenRules.WindUntil == 1.0 && RoyalWaterGardenRules.SweepUntil == 1.85, "4.5 s, the same warning and sweep");
                Check(RoyalWaterGardenRules.RobotAngle(4.2) == RoyalWaterGardenRules.RobotRest, "rests raised");
                Check(RoyalWaterGardenRules.RobotPhase(4.5 * 377777777 + 1.5, out into) == RoyalWaterGardenRules.Swing.Sweep, "Unix time"); });
            Test("Royal Carriage Yard roaming fleet: horse-drawn carriages share the yard between the sheds, never meet, stay in it, never jump, roam all of it, one plan however it is advanced", () => {
                foreach (double origin in new[] { 3.0, 1762000003.25 })
                {
                    var fleet = YardFleet(origin, RoamingFleet.YardSeeds[0]);
                    var r = fleet.Settings;
                    const double dt = 1.0 / 60.0;
                    int n = fleet.Count;
                    // The user (R659): "'말+마차'를 말하는 거지 말이나 마차가 따로 떨어져서 돌아다니고 있는 장애물을 만들어 달라는
                    // 이야기가 아니었어" - every body a carriage with its pair of horses.
                    Check(n == RoamingFleet.YardTeams && RoamingFleet.YardHorses == 0 && n >= 5, "horse-drawn carriages only: " + n);
                    for (int i = 0; i < n; i++)
                        Check(fleet.Radius(i) > 3.6 && fleet.HalfTurn(i) == 3.4 && fleet.Pivot(i) == RoamingFleet.TeamPivot,
                              "body " + i + " is a team (6.95 m long, a half turn in 3.4 s about its rear axle)");
                    Check(r.Timed, "kept apart in time");
                    var before = new RoamingFleet.Pose[n];
                    for (int i = 0; i < n; i++) before[i] = fleet.At(i, origin - 1);
                    var reached = new bool[n, 4];   // within 3 m of the west, east, south, north edge of the body's own area
                    double last = origin;
                    for (double s = -1 + dt; s < 600; s += dt)
                    {
                        last = origin + s;
                        var now = new RoamingFleet.Pose[n];
                        for (int i = 0; i < n; i++)
                        {
                            var p = fleet.At(i, last);
                            now[i] = p;
                            fleet.Area(i, out double minX, out double maxX, out double minZ, out double maxZ);
                            Check(p.X >= minX - 1e-6 && p.X <= maxX + 1e-6 && p.Z >= minZ - 1e-6 && p.Z <= maxZ + 1e-6, "inside its area");
                            // Its whole reach stays 0.8 m inside the sheds' fronts and the parapet: nobody is pinned against them.
                            Check(Math.Abs(p.X) + fleet.Radius(i) <= RoamingFleet.YardShedFront - .8 + 1e-6 && p.Z + fleet.Radius(i) <= 50 - .8 + 1e-6,
                                  "0.8 m off the sheds and the parapet");
                            var b = before[i];
                            double moved = Math.Sqrt((p.X - b.X) * (p.X - b.X) + (p.Z - b.Z) * (p.Z - b.Z));
                            Check(moved <= fleet.TopSpeed(i) * dt * 1.02 + 1e-6, "no jump: " + moved.ToString("0.000") + " m at " + s.ToString("0.00"));
                            Check(p.Speed <= fleet.TopSpeed(i) + 1e-6, "never over its top speed");
                            double turned = Math.Abs(RoamingFleet.Delta(b.Yaw, p.Yaw));
                            if (p.Stage != RoamingFleet.Stage.Turning && b.Stage != RoamingFleet.Stage.Turning)
                                Check(turned < 1e-6, "turns only while turning");
                            // At the half turn's peak the step is exactly the bound: a hair of slack for Unix time's rounding.
                            else Check(turned <= 180.0 * 1.5 / fleet.HalfTurn(i) * dt * 1.0001 + 1e-6, "turns smoothly");
                            if (p.Stage != RoamingFleet.Stage.Charging && b.Stage != RoamingFleet.Stage.Charging)
                            {
                                // R686: turning round its turning point (on its rear axle's line, Side to its right), that point
                                // stays put while the middle swings round it (on the spot, the middle itself); off the charge
                                // and the turn it stands still.
                                if (p.Stage == RoamingFleet.Stage.Turning || b.Stage == RoamingFleet.Stage.Turning)
                                {
                                    var tp = p.Stage == RoamingFleet.Stage.Turning ? p : b;
                                    double pv = tp.Pivot, sd = tp.Side, ra = p.Yaw * Math.PI / 180, rb = b.Yaw * Math.PI / 180;
                                    double ax = p.X + sd * Math.Cos(ra) - pv * Math.Sin(ra), az = p.Z - sd * Math.Sin(ra) - pv * Math.Cos(ra);
                                    double bx = b.X + sd * Math.Cos(rb) - pv * Math.Sin(rb), bz = b.Z - sd * Math.Sin(rb) - pv * Math.Cos(rb);
                                    Check(Math.Sqrt((ax - bx) * (ax - bx) + (az - bz) * (az - bz)) < 1e-6, "turns round its turning point at " + s.ToString("0.00"));
                                }
                                else Check(moved < 1e-9, "stands still off the charge and the turn");
                            }
                            if (p.X < minX + 3) reached[i, 0] = true;
                            if (p.X > maxX - 3) reached[i, 1] = true;
                            if (p.Z < minZ + 3) reached[i, 2] = true;
                            if (p.Z > maxZ - 3) reached[i, 3] = true;
                        }
                        for (int i = 0; i < n; i++)
                            for (int j = i + 1; j < n; j++)
                            {
                                double d = Math.Sqrt((now[i].X - now[j].X) * (now[i].X - now[j].X) + (now[i].Z - now[j].Z) * (now[i].Z - now[j].Z));
                                Check(d >= fleet.SpacingOf(i, j) - 1e-6, "bodies " + i + " and " + j + " never meet: " + d.ToString("0.00") + " m at " + s.ToString("0.00"));
                            }
                        before = now;
                    }
                    for (int i = 0; i < n; i++)
                        for (int e = 0; e < 4; e++)
                            Check(reached[i, e], "body " + i + " comes within 3 m of side " + e + " of its area: it roams the whole yard");
                    // Every leg is a real charge - a short dart when no full charge is free - or now and then a short wait.
                    int charges = 0, darts = 0, waits = 0, aboutAxle = 0, round = 0;
                    for (int i = 0; i < n; i++)
                        for (int k = 0; k < fleet.LegCount(i); k++)
                        {
                            var l = fleet.LegAt(i, k);
                            double d = Math.Sqrt((l.ToX - l.FromX) * (l.ToX - l.FromX) + (l.ToZ - l.FromZ) * (l.ToZ - l.FromZ));
                            if (l.Charge > 0)
                            {
                                charges++;
                                if (d < r.MinCharge - 1e-6) darts++;
                                if (l.Pivot > 0) aboutAxle++;
                                if (l.Side != 0)
                                {
                                    round++;
                                    // On the inside of the turn, one of the circles.
                                    Check(Math.Sign(l.Side) == Math.Sign(RoamingFleet.Delta(l.HeadingFrom, l.Heading))
                                          && Array.IndexOf(RoamingFleet.Circles, Math.Abs(l.Side)) >= 0, "turns round a circle on its inside");
                                }
                                Check(d >= r.ShortCharge - 1e-6 && d <= r.MaxCharge + 1e-6, "charge length " + d.ToString("0.0"));
                                // R686: the charge runs straight the way the turn left it facing.
                                double way = Math.Atan2(l.ToX - l.FromX, l.ToZ - l.FromZ) * 180 / Math.PI;
                                Check(Math.Abs(RoamingFleet.Delta(way, l.Heading)) < 1e-4, "charges the way it faces");
                            }
                            else waits++;
                        }
                    Check(charges > 300 && waits * 25 < charges && darts * 5 < charges, "mostly full charges: " + charges + " charges (" + darts + " darts), " + waits + " waits");
                    // R686: a team drives its turn round a circle, or turns about its rear axle, unless its swing would leave
                    // the yard (then on the spot): two turns in three at least about the axle, half round a circle.
                    Check(aboutAxle * 3 >= charges * 2 && round * 2 >= charges, "turns like a coach: " + round + " round a circle, "
                          + aboutAxle + " about the axle, of " + charges);
                    // One plan however the clock moves on: in one jump instead of step by step.
                    var whole = YardFleet(origin, RoamingFleet.YardSeeds[0]);
                    whole.Advance(last);
                    for (int i = 0; i < n; i++)
                    {
                        Check(whole.LegCount(i) == fleet.LegCount(i), "same number of legs");
                        for (int k = 0; k < whole.LegCount(i); k++)
                        {
                            var a = whole.LegAt(i, k);
                            var b = fleet.LegAt(i, k);
                            Check(a.Start == b.Start && a.ToX == b.ToX && a.ToZ == b.ToZ && a.Aim == b.Aim && a.Rest == b.Rest, "same legs");
                        }
                    }
                    var other = YardFleet(origin, RoamingFleet.YardSeeds[1]);
                    other.Advance(origin + 30);
                    Check(other.LegAt(0, 0).ToX != fleet.LegAt(0, 0).ToX, "another seed, another plan");
                }
                // The segment distance the plan keeps bodies apart with.
                Check(Math.Abs(RoamingFleet.SegmentDistance(0, 0, 10, 0, 5, -3, 5, 3)) < 1e-9, "crossing segments touch");
                Check(Math.Abs(RoamingFleet.SegmentDistance(0, 0, 10, 0, 12, 0, 20, 0) - 2) < 1e-9, "end to end");
                Check(Math.Abs(RoamingFleet.SegmentDistance(0, 0, 10, 0, 4, 3, 4, 3) - 3) < 1e-9, "point over a segment"); });
            Test("Royal Carriage Yard roaming fleet: kept apart in time, two bodies may cross the same line one after the other, never at once (R659)", () => {
                // Two carriages facing each other across a narrow yard: over whole legs neither may ever cross the
                // other's line, in time they take turns. Both plans never bring the two within their spacing.
                foreach (bool timed in new[] { false, true })
                {
                    var rules = new RoamingFleet.Rules { MinX = -12, MaxX = 12, MinZ = 0, MaxZ = 30, BodyRadius = 2.4, Timed = timed, Tries = 64, MinCharge = 8, MaxCharge = 26 };
                    var fleet = new RoamingFleet(7, 3.0, new double[] { 9, 9.3 }, new double[] { -6, 6 }, new double[] { 15, 15 }, new double[] { 90, -90 }, rules);
                    int crossings = 0;
                    double closest = double.MaxValue;
                    for (double s = 0; s < 300; s += 1.0 / 30.0)
                    {
                        var a = fleet.At(0, 3.0 + s);
                        var b = fleet.At(1, 3.0 + s);
                        closest = Math.Min(closest, Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z)));
                    }
                    for (int k = 1; k < fleet.LegCount(0); k++)
                        for (int m = 1; m < fleet.LegCount(1); m++)
                        {
                            var p = fleet.LegAt(0, k);
                            var q = fleet.LegAt(1, m);
                            // Both charging at once along lines nearer than the spacing.
                            if (p.Charge > 0 && q.Charge > 0 && p.ChargeStart < q.ChargeEnd && q.ChargeStart < p.ChargeEnd
                                && RoamingFleet.SegmentDistance(p.FromX, p.FromZ, p.ToX, p.ToZ, q.FromX, q.FromZ, q.ToX, q.ToZ) < fleet.Spacing)
                                crossings++;
                        }
                    Check(closest >= fleet.Spacing - 1e-6, (timed ? "timed" : "whole legs") + ": never closer than the spacing, " + closest.ToString("0.00") + " m");
                    if (timed) Check(crossings >= 3, "in time, charges at once may share lines: " + crossings);
                    else Check(crossings == 0, "over whole legs, charges at once keep their lines apart: " + crossings);
                } });
            Test("Royal Carriage Yard roaming fleet: a clock leaping to the match clock or back starts the plan again there", () => {
                var fleet = YardFleet(3.0, 101);
                for (double t = 3.0; t < 63.0; t += .5) fleet.At(0, t);   // a minute on scene time
                foreach (double leap in new[] { 1762000100.0, 200.0 })   // to the match clock, then back
                {
                    var fresh = YardFleet(leap, 101);
                    for (double s = 0; s < 120; s += .25)
                        for (int i = 0; i < fleet.Count; i++)
                        {
                            var a = fleet.At(i, leap + s);
                            var b = fresh.At(i, leap + s);
                            Check(a.X == b.X && a.Z == b.Z && a.Yaw == b.Yaw && a.Stage == b.Stage, "as a fleet started at the leap");
                        }
                    Check(fleet.StartTime == leap, "starts again at the leap");
                }
                // Under an hour is no leap: planned through, the same plan.
                var gap = YardFleet(3.0, 101);
                gap.At(0, 10.0);
                var p = gap.At(2, 3000.0);
                var q = YardFleet(3.0, 101).At(2, 3000.0);
                Check(gap.StartTime == 3.0 && p.X == q.X && p.Z == q.Z && p.Yaw == q.Yaw, "a 50 minute gap is planned through"); });
            Test("Royal Carriage Yard roaming fleet: every vetted seed dances well, a match draws them all, a turn takes its share of a half turn", () => {
                // Each seed's first leg end per body, as vetted (R686, teams driving their turns round circles): a change to
                // the yard's numbers lands here first.
                var firstLegs = new Dictionary<uint, double[]>
                {
                    { 491, new[] { 0.463, 22.761, -12.404, 9.942, -11.869, 45.128, 11.539, 44.087, -4.231, 30.098 } },
                    { 328, new[] { 1.028, 21.461, -7.089, 11.288, -13.748, 44.760, -3.445, 31.102, 9.693, 12.281 } },
                    { 460, new[] { -1.715, 20.632, -10.571, 9.431, -12.452, 44.554, 12.809, 44.396, 4.910, 13.187 } },
                    { 239, new[] { 0.089, 23.000, -4.549, 13.468, -11.329, 45.080, 8.344, 44.220, 8.782, 15.111 } },
                    { 94, new[] { -0.661, 12.084, 0.856, 21.785, -10.366, 44.851, -5.769, 33.119, 9.581, 21.484 } },
                    { 455, new[] { 1.980, 9.024, -4.000, 19.162, -12.767, 44.343, -3.592, 30.490, 14.029, 43.143 } },
                    { 66, new[] { -1.370, 10.116, -1.255, 21.926, -12.452, 44.892, -9.114, 34.222, 14.240, 24.262 } },
                    { 23, new[] { -1.489, 9.427, -10.628, 19.844, -11.849, 45.327, -4.800, 25.663, 12.684, 25.191 } },
                };
                Check(firstLegs.Count == RoamingFleet.YardSeeds.Length, "every listed seed is pinned");
                foreach (uint seed in RoamingFleet.YardSeeds)
                {
                    const double start = 3.0, dt = 1.0 / 30.0, match = 1762000003.37;
                    var fleet = YardFleet(start, seed);
                    var late = YardFleet(match, seed);
                    var r = fleet.Settings;
                    int n = fleet.Count;
                    var reached = new bool[n, 4];
                    var charged = new bool[n];
                    var still = new double[n];
                    double charging = 0, middle = 0, total = 0, west = 0, east = 0, longest = 0, closest = double.MaxValue;
                    var p = new RoamingFleet.Pose[n];
                    for (double s = 0; s < 600; s += dt)
                    {
                        bool any = false, overMiddle = false;
                        for (int i = 0; i < n; i++)
                        {
                            p[i] = fleet.At(i, start + s);
                            fleet.Area(i, out double minX, out double maxX, out double minZ, out double maxZ);
                            if (p[i].Stage == RoamingFleet.Stage.Charging)
                            {
                                any = true;
                                charged[i] = true;
                                still[i] = 0;
                                // A body over the straight way up the middle, |x| <= 3.
                                if (Math.Abs(p[i].X) < 3 + fleet.Radius(i)) overMiddle = true;
                                // The first 20 s near the gate: which half of the yard the charges are in.
                                if (s < 20 && p[i].Z < r.MinZ + 20) { if (p[i].X < 0) west += dt; else east += dt; }
                            }
                            else if (charged[i]) longest = Math.Max(longest, still[i] += dt);
                            if (p[i].X < minX + 3) reached[i, 0] = true;
                            if (p[i].X > maxX - 3) reached[i, 1] = true;
                            if (p[i].Z < minZ + 3) reached[i, 2] = true;
                            if (p[i].Z > maxZ - 3) reached[i, 3] = true;
                        }
                        for (int i = 0; i < n; i++)
                            for (int j = i + 1; j < n; j++)
                                closest = Math.Min(closest, Math.Sqrt((p[i].X - p[j].X) * (p[i].X - p[j].X) + (p[i].Z - p[j].Z) * (p[i].Z - p[j].Z)) - fleet.SpacingOf(i, j));
                        total += dt;
                        if (any) charging += dt;
                        if (overMiddle) middle += dt;
                    }
                    int charges = 0, waits = 0;
                    for (int i = 0; i < n; i++)
                        for (int k = 0; k < fleet.LegCount(i); k++)
                            if (fleet.LegAt(i, k).Charge > 0) charges++; else waits++;
                    // The same legs, the same times after the start, on the match clock.
                    late.Advance(match + 600);
                    bool same = true;
                    for (int i = 0; i < n; i++)
                    {
                        if (late.LegCount(i) < fleet.LegCount(i) - 1) { same = false; continue; }
                        for (int k = 0; k < fleet.LegCount(i) - 1; k++)
                        {
                            var a = fleet.LegAt(i, k);
                            var b = late.LegAt(i, k);
                            if (a.ToX != b.ToX || a.ToZ != b.ToZ || Math.Abs((a.Start - start) - (b.Start - match)) > 1e-5) same = false;
                        }
                    }
                    string name = "seed " + seed + ": ";
                    Check(charging / total >= .85, name + "someone charging " + (charging / total).ToString("0.000") + " of the time");
                    Check(middle / total >= .5, name + "a charge over the middle way " + (middle / total).ToString("0.000") + " of the time");
                    Check(waits < .04 * (charges + waits), name + waits + " waits in " + (charges + waits) + " legs");
                    // A team's longest stand between charges is its rest, a half turn and its aim: 0.9 + 3.4 + 1.2 s.
                    Check(longest <= 6.0, name + "a body stood " + longest.ToString("0.0") + " s after its first charge");
                    Check(closest >= -1e-6, name + "two bodies came " + closest.ToString("0.000") + " m inside their spacing");
                    Check(same, name + "the same dance on the match clock");
                    for (int i = 0; i < n; i++)
                        for (int e = 0; e < 4; e++)
                            Check(reached[i, e], name + "body " + i + " reaches side " + e);
                    Check(west + east > 0 && Math.Min(west, east) >= .4 * (west + east), name + "the gate's halves get " + west.ToString("0.0") + " / " + east.ToString("0.0") + " s");
                    var pin = firstLegs[seed];
                    for (int i = 0; i < n; i++)
                    {
                        var l = fleet.LegAt(i, 0);
                        Check(Math.Abs(l.ToX - pin[2 * i]) < 2e-3 && Math.Abs(l.ToZ - pin[2 * i + 1]) < 2e-3,
                              name + "body " + i + "'s first leg ends at " + l.ToX.ToString("0.000") + ", " + l.ToZ.ToString("0.000") + " as vetted");
                    }
                }
                // The map's fleet as CarriageFleet.Plan builds it from the Inspector, in floats, matches the vetted yard;
                // another area does not.
                Func<float, RoamingFleet> mapFleet = margin =>
                {
                    float team = .5f * (float)Math.Sqrt(6.95f * 6.95f + 2.3f * 2.3f), keep = team + margin;
                    var rules = new RoamingFleet.Rules
                    {
                        MinX = -(19f - keep), MaxX = 19f - keep, MinZ = 2f + keep + 2.5f, MaxZ = 50f - keep, BodyRadius = team, Turn = 2.2f,
                        MinAim = .6f, MaxAim = 1.2f, MinRest = .3f, MaxRest = .9f, MinCharge = 10f, MaxCharge = 30f, Timed = true, Tries = 128, ShortCharge = 4f,
                    };
                    int n = RoamingFleet.YardTeams, rows = (n + 1) / 2;
                    var speeds = new double[n]; var hx = new double[n]; var hz = new double[n]; var yaw = new double[n]; var radii = new double[n]; var turns = new double[n];
                    var pivots = new double[n];
                    for (int i = 0; i < n; i++)
                    {
                        speeds[i] = 9.3f + .3f * i;
                        radii[i] = team;
                        turns[i] = 3.4f;
                        pivots[i] = 6.95f * .5f - 4.2f * .5f + 1.3f;   // RoamingCarriage.PivotOf(Team), in floats
                        double side = n % 2 == 1 && i == n - 1 ? 0 : i % 2 == 0 ? -1 : 1;
                        hx[i] = (rules.MinX + rules.MaxX) * .5 + side * (rules.MaxX - rules.MinX) * .25;
                        hz[i] = rules.MinZ + (i / 2 + .5) * (rules.MaxZ - rules.MinZ) / rows;
                        yaw[i] = side < 0 ? 90 : side > 0 ? -90 : 0;
                    }
                    return new RoamingFleet(38, 3, speeds, hx, hz, yaw, rules, radii, turns, pivots);
                };
                Check(mapFleet(.8f).Matches(RoamingFleet.Yard(38, 3)) && RoamingFleet.Yard(41, 9).Matches(RoamingFleet.Yard(38, 3)), "the map's yard is the vetted one");
                // R686: the same yard with its teams turning on the spot is another dance.
                var spot = RoamingFleet.Yard(38, 3);
                Check(spot.Pivot(0) == RoamingFleet.TeamPivot, "the vetted yard's teams turn about their rear axles");
                Check(!mapFleet(.5f).Matches(RoamingFleet.Yard(38, 3)), "another area is not");
                // Held (no start yet): every carriage at home, nothing planned, until a fleet with a start replaces it.
                var held = new RoamingFleet(12, double.NaN, new double[] { 9, 9.3 }, new double[] { -5, 5 }, new double[] { 20, 30 }, new double[] { 90, -90 },
                                            new RoamingFleet.Rules());
                var home = held.At(1, 1762000100.0);
                Check(held.Held && home.Stage == RoamingFleet.Stage.Waiting && home.X == 5 && home.Z == 30 && home.Yaw == -90
                      && double.IsNaN(home.LegStart) && held.LegCount(1) == 0, "held at home on any clock");
                // A match draws every listed seed for some round seed, and only listed ones.
                var drawn = new HashSet<uint>();
                for (int round = 0; round < 400; round++)
                {
                    uint s = RoamingFleet.YardSeed(round);
                    Check(Array.IndexOf(RoamingFleet.YardSeeds, s) >= 0, "a listed seed");
                    drawn.Add(s);
                }
                Check(drawn.Count == RoamingFleet.YardSeeds.Length, "every listed seed comes up");
                // A half turn takes Turn, a quarter its share, a nudge MinTurn; each body its own half turn; every leg turns so.
                var f = YardFleet(3.0, RoamingFleet.YardSeeds[0]);
                Check(Math.Abs(f.TurnSeconds(0, 180) - 2.2) < 1e-9 && Math.Abs(f.TurnSeconds(-45, 45) - 1.1) < 1e-9
                      && Math.Abs(f.TurnSeconds(150, -150) - 2.2 * 60 / 180) < 1e-9 && Math.Abs(f.TurnSeconds(170, -170) - .4) < 1e-9
                      && Math.Abs(f.TurnSeconds(0, 5) - .4) < 1e-9, "turn times: the short way round, never under MinTurn");
                Check(Math.Abs(f.TurnSeconds(0, 0, 180) - 3.4) < 1e-9 && Math.Abs(f.TurnSeconds(0, -45, 45) - 1.7) < 1e-9,
                      "a team's half turn 3.4 s, a quarter turn its share");
                f.Advance(120);
                int legAt = -1;
                for (int k = 0; k < f.LegCount(1); k++)
                {
                    var l = f.LegAt(1, k);
                    if (l.Charge <= 0) continue;
                    Check(Math.Abs(l.Turn - f.TurnSeconds(1, l.HeadingFrom, l.Heading)) < 1e-9, "each charge's turn is its share of the body's half turn");
                    Check(l.Turn + l.Aim >= f.Settings.MinLead - 1e-9 && l.Aim >= f.Settings.MinAim - 1e-9, "each charge shows its line MinLead ahead");
                    if (legAt < 0 && k > 0) legAt = k;
                }
                // A pose names its leg: what a hit counts by, where the charge line ends, and its stage's times.
                var leg = f.LegAt(1, legAt);
                var mid = f.At(1, leg.ChargeStart + leg.Charge * .5);
                Check(mid.Stage == RoamingFleet.Stage.Charging && mid.LegStart == leg.Start && mid.ToX == leg.ToX && mid.ToZ == leg.ToZ
                      && mid.StageStart == leg.ChargeStart && mid.StageEnd == leg.ChargeEnd, "a pose names its leg");
                var aim = f.At(1, leg.ChargeStart - 1e-3);
                Check(aim.LegStart == leg.Start && aim.X == leg.FromX && aim.Z == leg.FromZ && aim.Stage == RoamingFleet.Stage.Aiming
                      && aim.StageStart == leg.Start + leg.Turn && aim.StageEnd == leg.ChargeStart, "aiming, it is on the same leg, where it starts");
                Check(double.IsNaN(YardFleet(3.0, 12).At(3, 2.0).LegStart), "no leg before the start"); });
            Test("Royal Carriage Yard sorting yard cranes (R662): the slew eases in and out, the parallel beams never meet, keep off the stores, drums, hoist wells and row 1, and leave no never-swept way through", () => {
                var c = SortingYardRules.YardCrane();
                // The profile: 0 to 1, never back, no jump in position or speed.
                double last = 0.0, lastSpeed = 0.0;
                for (double t = 0.0; t <= c.Seconds + 1e-9; t += .001)
                {
                    double p = SortingYardRules.Profile(t, c.Seconds, c.Ramp);
                    Check(p >= last - 1e-12 && p >= 0.0 && p <= 1.0, "monotonic within 0..1 at " + t);
                    double speed = (p - last) / .001;
                    if (t > .002) Check(Math.Abs(speed - lastSpeed) < .01, "smooth speed at " + t);
                    last = p;
                    lastSpeed = speed;
                }
                Check(Math.Abs(SortingYardRules.Profile(c.Seconds, c.Seconds, c.Ramp) - 1.0) < 1e-12, "ends at 1");
                double cruise = 180.0 / (c.Seconds - c.Ramp);
                Check(Math.Abs(cruise - 36.0) < 1e-9, "36 deg/s cruise: " + cruise);
                // The two beams (parallel, masts +-CraneX), sampled over two cycles also at Unix-time clocks.
                double period = 2.0 * (c.Rest + c.Seconds), nearest = double.MaxValue;
                double store = double.MaxValue, drum = double.MaxValue, well = double.MaxValue, row1 = double.MaxValue, south = double.MaxValue;
                foreach (double origin in new[] { 0.0, 1762000003.25 })
                    for (double t = 0.0; t < 2.0 * period; t += .005)
                    {
                        double h = SortingYardRules.Heading(c, origin + t);
                        SortingYardRules.Along(h, out double dx, out double dz);
                        // Corners of each beam's footprint (+- half width across it).
                        double nx = -dz, nz = dx;
                        for (int side = -1; side <= 1; side += 2)
                        {
                            double mx = side * SortingYardRules.CraneX, mz = SortingYardRules.CraneZ;
                            for (double r = SortingYardRules.CraneInner; r <= SortingYardRules.CraneOuter + 1e-9; r += .25)
                                for (int w = -1; w <= 1; w += 2)
                                {
                                    double x = mx + dx * r + nx * w * SortingYardRules.CraneHalfWidth, z = mz + dz * r + nz * w * SortingYardRules.CraneHalfWidth;
                                    // the other crane's beam at the same instant (parallel): the same offsets from the other mast
                                    double ox = -mx + dx * r, oz = mz + dz * r;
                                    for (double r2 = SortingYardRules.CraneInner; r2 <= SortingYardRules.CraneOuter + 1e-9; r2 += .5)
                                    {
                                        double qx = -mx + dx * r2, qz = mz + dz * r2;
                                        nearest = Math.Min(nearest, Math.Sqrt((x - qx) * (x - qx) + (z - qz) * (z - qz)));
                                    }
                                    store = Math.Min(store, SortingYardRules.StoreFront - Math.Abs(x));
                                    drum = Math.Min(drum, Math.Sqrt(r * r) - SortingYardRules.CraneDrum);
                                    // the hoist wells: x .9 .. 6.13 either side, z from HoistZ0
                                    double wx = Math.Max(0.0, Math.Max(.9 - Math.Abs(x), Math.Abs(x) - 6.13)), wz = Math.Max(0.0, SortingYardRules.HoistZ0 - z);
                                    well = Math.Min(well, Math.Sqrt(wx * wx + wz * wz));
                                    row1 = Math.Min(row1, z - 118.4);
                                    south = Math.Min(south, z);
                                }
                        }
                    }
                Check(nearest >= 10.0, "the two beams stay 10 m apart: " + nearest);
                Check(store >= .6 - 1e-6, "0.6 m off the timber stores: " + store);
                Check(drum >= .8 - 1e-6, "a 0.8 m ring round each drum: " + drum);
                Check(well >= 2.0, "2 m off the hoist wells: " + well);
                Check(row1 >= 4.0, "4 m north of row 1: " + row1);
                Check(south >= SortingYardRules.CraneZ - SortingYardRules.CraneHalfWidth - 1e-6, "never south of the masts' line: " + south);
                // No never-swept way from row 1's side to the hoists across the field, between the stores' pinches (|x| <= 19):
                // a 0.1 m grid, a pawn 0.3 m round, flood filled through cells no beam ever comes within 0.3 m of.
                const double cell = .1, pawn = .3, x0 = -19.0, x1 = 19.0, z0 = 118.6, z1 = 134.9;
                int nxCells = (int)Math.Round((x1 - x0) / cell) + 1, nzCells = (int)Math.Round((z1 - z0) / cell) + 1;
                var swept = new bool[nxCells, nzCells];
                for (double h = -180.0; h <= 0.0 + 1e-9; h += .1)
                {
                    SortingYardRules.Along(h, out double dx, out double dz);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        double mx = side * SortingYardRules.CraneX, mz = SortingYardRules.CraneZ;
                        for (double r = SortingYardRules.CraneInner - pawn; r <= SortingYardRules.CraneOuter + pawn + 1e-9; r += cell * .5)
                        {
                            double cx = mx + dx * r, cz = mz + dz * r, reach = SortingYardRules.CraneHalfWidth + pawn;
                            int i0 = Math.Max(0, (int)Math.Floor((cx - reach - x0) / cell)), i1 = Math.Min(nxCells - 1, (int)Math.Ceiling((cx + reach - x0) / cell));
                            int j0 = Math.Max(0, (int)Math.Floor((cz - reach - z0) / cell)), j1 = Math.Min(nzCells - 1, (int)Math.Ceiling((cz + reach - z0) / cell));
                            for (int i = i0; i <= i1; i++)
                                for (int j = j0; j <= j1; j++)
                                {
                                    double px = x0 + i * cell, pz = z0 + j * cell;
                                    if ((px - cx) * (px - cx) + (pz - cz) * (pz - cz) <= reach * reach) swept[i, j] = true;
                                }
                        }
                    }
                }
                // The drums are solid: a pawn cannot stand in them either.
                for (int i = 0; i < nxCells; i++)
                    for (int j = 0; j < nzCells; j++)
                        foreach (double mx in new[] { -SortingYardRules.CraneX, SortingYardRules.CraneX })
                        {
                            double px = x0 + i * cell, pz = z0 + j * cell;
                            if ((px - mx) * (px - mx) + (pz - SortingYardRules.CraneZ) * (pz - SortingYardRules.CraneZ) <= (SortingYardRules.CraneDrum + pawn) * (SortingYardRules.CraneDrum + pawn))
                                swept[i, j] = true;
                        }
                var seen = new bool[nxCells, nzCells];
                var open = new System.Collections.Generic.Queue<(int, int)>();
                for (int i = 0; i < nxCells; i++)
                    if (!swept[i, 0]) { seen[i, 0] = true; open.Enqueue((i, 0)); }
                bool through = false;
                while (open.Count > 0 && !through)
                {
                    var (i, j) = open.Dequeue();
                    if (j == nzCells - 1) { through = true; break; }
                    foreach (var (di, dj) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    {
                        int a = i + di, b = j + dj;
                        if (a < 0 || b < 0 || a >= nxCells || b >= nzCells || seen[a, b] || swept[a, b]) continue;
                        seen[a, b] = true;
                        open.Enqueue((a, b));
                    }
                }
                Check(!through, "no never-swept way through the crane field"); });
            Test("Royal Carriage Yard sorting yard hoists (R662): counterweighted pairs - one of each pair always at an end and down when the other is up, eased under Pawn Rush gravity, long enough to board and to walk off", () => {
                var a = SortingYardRules.YardHoist(false);
                var b = SortingYardRules.YardHoist(true);
                double period = SortingYardRules.Period(a), lastTop = a.Low, lastSpeed = 0.0, peakSpeed = 0.0, peakAccel = 0.0;
                Check(Math.Abs(period - 7.4) < 1e-9, "7.4 s cycle: " + period);
                foreach (double origin in new[] { 0.0, 1762000003.25 })
                {
                    lastTop = SortingYardRules.Top(a, origin);
                    lastSpeed = 0.0;
                    for (double t = .001; t < 2.0 * period; t += .001)
                    {
                        double ta = SortingYardRules.Top(a, origin + t), tb = SortingYardRules.Top(b, origin + t);
                        double speed = (ta - lastTop) / .001;
                        // Speeds and accelerations from differences only near clock 0: at Unix time a double's step (2e-7 s)
                        // is noise in a second difference over 1 ms.
                        if (origin == 0.0 && t > .002) peakAccel = Math.Max(peakAccel, Math.Abs(speed - lastSpeed) / .001);
                        if (origin == 0.0) peakSpeed = Math.Max(peakSpeed, Math.Abs(speed));
                        lastTop = ta;
                        lastSpeed = speed;
                        Check(ta >= a.Low - 1e-9 && ta <= a.High + 1e-9, "between the floor and the deck");
                        bool aDown = SortingYardRules.IsDown(a, origin + t), bDown = SortingYardRules.IsDown(b, origin + t);
                        bool aUp = SortingYardRules.IsUp(a, origin + t), bUp = SortingYardRules.IsUp(b, origin + t);
                        // Away from the swaps (0.01 s round them), exactly one of the pair is down and the other up.
                        double u = (origin + t) - Math.Floor((origin + t) / period) * period;
                        bool nearSwap = Math.Abs(u % (a.Down + a.Move)) < .01 || Math.Abs(u % (a.Down + a.Move) - a.Down) < .01
                                        || Math.Abs(u % (a.Down + a.Move) - (a.Down + a.Move)) < .01;
                        if (!nearSwap && (aDown || bDown)) Check(aDown != bDown && (aDown ? bUp : aUp), "one down while the other is up at " + t);
                        if (!nearSwap && !aDown && !bDown) Check(!aUp && !bUp, "both moving together (the swap) at " + t);
                    }
                }
                Check(peakSpeed < 2.3, "peak speed " + peakSpeed);
                Check(peakAccel < 6.0, "peak acceleration under 6 m/s2 (Pawn Rush gravity 13.7): " + peakAccel);
                Check(a.Down >= 2.0, "2 s and more to board and to walk off");
                Check(Math.Abs(SortingYardRules.BoardingFor(a, 0.0) - a.Down) < 1e-9 && SortingYardRules.BoardingFor(a, a.Down + .1) == 0.0, "boarding time");
                Check(Math.Abs(SortingYardRules.NextBoarding(a, a.Down + .5) - (period - a.Down - .5)) < 1e-9, "next boarding");
                Check(Math.Abs(SortingYardRules.ComesDownIn(a, 0.0) - (2.0 * a.Down + a.Move)) < 1e-9 && SortingYardRules.ComesDownIn(a, 2.0 * a.Down + a.Move + .1) == 0.0, "comes down in");
                // The pairs' plates fit their wells beside the post, 0.03 m off it.
                Check(SortingYardRules.HoistInner[1] < 3.3 && SortingYardRules.HoistOuter[0] > 3.7 && SortingYardRules.HoistInner[0] >= .87, "plates beside the post"); });
            // R1057 (the user's pick of R1055, 12-12 "이대로 짓기"): the Royal Carriage Yard's easy way where its obstacle
            // stopping is not enough (CarriageYardEasyRules; Docs/PawnRush/PAWN_RUSH_RELIEF_WAYS.md).
            Test("Royal Carriage Yard easy way (R1057): the giant waterwheel runs down evenly to a stop 20 to 80 degrees on, its spokes 30 degrees either side of straight down and clear of the step boards, whichever way it turns", () => {
                double shortest = 1e9, longest = 0;
                foreach (double start in new[] { 0.0, 1.7e9 })
                    foreach (double speed in new[] { -15.0, 15.0, -28.0, 9.5 })
                        for (double from = start; from < start + 30; from += .37)
                        {
                            var b = CY.GiantBrake(from, speed);
                            double dir = Math.Sign(speed), travel = (b.Stop - b.Angle0) * dir, tol = start > 0 ? 2e-4 : 1e-9;
                            Check(travel >= CY.GiantLeast - 1e-6 && travel < CY.GiantLeast + CY.GiantStep + 1e-6, "20 to 80 degrees of slowing: " + travel);
                            double m = ((b.Stop - CY.GiantStopAt) % CY.GiantStep + CY.GiantStep) % CY.GiantStep;
                            Check(m < 1e-4 || m > CY.GiantStep - 1e-4, "it stops at 30 + k 60 degrees: " + b.Stop);
                            Check(Math.Abs(b.Seconds - 2.0 * travel / Math.Abs(speed)) < 1e-6, "slowing evenly");
                            Check(Math.Abs(CY.Angle(b, from) - speed * from) < tol && Math.Abs(CY.Angle(b, from - 3.0) - speed * (from - 3.0)) < tol, "as it turned till then");
                            Check(Math.Abs(CY.Rate(b, from) - speed) < 1e-9 && Math.Abs(CY.Rate(b, from + b.Seconds * .5) - speed * .5) < tol * 50, "from its speed, half of it half way");
                            double last = CY.Angle(b, from);
                            for (double u = .01; u <= b.Seconds + .5; u += .01)
                            {
                                double a = CY.Angle(b, from + u), step = (a - last) * dir;
                                Check(step >= -tol && step <= Math.Abs(speed) * .01 + tol, "slowing on, never back nor faster: " + step);
                                last = a;
                            }
                            Check(Math.Abs(CY.Angle(b, CY.Stopped(b)) - b.Stop) < tol && CY.Angle(b, CY.Stopped(b) + 99.0) == b.Stop
                                  && CY.Rate(b, CY.Stopped(b) + .01) == 0.0, "then still");
                            if (speed == -15.0) { shortest = Math.Min(shortest, b.Seconds); longest = Math.Max(longest, b.Seconds); }
                            // Stopped, the six spokes (1.0 .. 8.5 m out, 0.45 wide) clear of where the step boards swing down and lie
                            // (x 3.45 .. 6.2 either side, from the deck to 4.3 m over it). The wheel turns about +z and a spoke at
                            // `degrees` from the top points (-sin, cos) in (x, y): in YardArm's (p, q) that is (y, -x).
                            double deck = -CY.GiantDeckBelow;
                            for (int i = 0; i < 6; i++)
                            {
                                var spoke = YardArm(b.Stop + i * 60.0, CY.GiantSpokeFrom, CY.GiantSpokeTo, -CY.GiantSpokeHalf, CY.GiantSpokeHalf);
                                double east = YardGap(spoke, YardBox(deck, deck + 4.3, -CY.GiantWalkOuter, -CY.GiantBoardInner));
                                double west = YardGap(spoke, YardBox(deck, deck + 4.3, CY.GiantBoardInner, CY.GiantWalkOuter));
                                Check(east >= .1 && west >= .1, "a stopped spoke 0.1 m and more off the step boards: " + east + " / " + west);
                            }
                        }
                Check(shortest > 2.6 && longest < 10.7, "2.7 .. 10.7 s at the yard's 15 degrees a second: " + shortest + " .. " + longest);
                // The boards' outer corners inside the round frame (8.4 m), with room.
                Check(Math.Sqrt(CY.GiantWalkOuter * CY.GiantWalkOuter + CY.GiantDeckBelow * CY.GiantDeckBelow) < CY.GiantFrameInside - .2, "inside the frame");
                Check(CY.GiantBoardInner > CY.GiantWalkInner && CY.GiantBoardInner < CY.GiantWalkOuter - 2.5, "the boards on the walkways, 2.5 m and more wide"); });
            Test("Royal Carriage Yard easy way (R1057): the lifting waterwheel as a noria - it runs down to a stop and turns a quarter at a time; every stop brings a bucket to the basin's edge (its floor 3 cm over the quay, its near gate let down) and one to the landing (0.15 m under it, its front gate let down); the buckets come up out of the water and hang level clear of the paddles, the quay, the landing, the cliff and the bed, their riders clear of the paddles", () => {
                Check(CY.HalfWidth + .05 <= 1.22, "between the model's rims (their inside faces 1.22 m out)");
                Check(Math.Abs(CY.Exit - (CY.Boarding - 180.0)) < 1e-12 && CY.Boarding > 180.0 && CY.Boarding < 270.0, "boarding low on the near side, the exit high on the far side");
                Check(CY.Near > .3 && CY.Far > .3 && CY.Near + CY.Far - 2 * CY.Board > 1.2, "1.2 m and more of floor between the gates: " + (CY.Near + CY.Far - 2 * CY.Board));
                double worstPaddle = 9, worstRider = 9, worstSite = 9, fastest = 0;
                string wherePaddle = "", whereRider = "", whereSite = "";
                string[] siteNames = { "quay", "landing", "trim", "cliff", "bed" };
                var site = new List<double[][]> {
                    YardBox(CY.QuayY - 30, CY.QuayY, CY.QuayZ - 30, CY.QuayZ),
                    YardBox(CY.LandingBottom, CY.LandingTop, CY.LandingZ, CY.CliffZ),
                    YardBox(CY.TrimBottom, CY.TrimTop, CY.TrimZ, CY.TrimZ + .1),
                    YardBox(CY.BedY - 5, CY.LandingBottom, CY.CliffZ, CY.CliffZ + 30),
                    YardBox(CY.BedY - 30, CY.BedY, -30, 30) };
                foreach (double start in new[] { 0.0, 1.7e9 })
                    for (double from = start; from < start + 13; from += 2.3)
                    {
                        var n = CY.NoriaFrom(from, 28.0);
                        double travel = n.Brake.Stop - n.Brake.Angle0, first = CY.FirstStop(n), cycle = CY.Round(n), tol = start > 0 ? 2e-4 : 1e-9;
                        Check(travel >= CY.NoriaLeast - 1e-6 && travel < CY.NoriaLeast + CY.NoriaStep + 1e-6, "40 .. 130 degrees to the first stop: " + travel);
                        Check(first - from > 2.8 && first - from < 9.3, "2.9 .. 9.3 s to the first stop: " + (first - from));
                        double m = ((CY.BarLocalOf(0) + n.Brake.Stop - CY.Boarding) % 90.0 + 90.0) % 90.0;
                        Check(m < 1e-4 || m > 90.0 - 1e-4, "bucket 0's bar at a station: " + m);
                        Check(Math.Abs(n.Moves / cycle - Math.Round(n.Moves / cycle)) < 1e-9 && n.Moves - first >= n.Dwell - 1e-9 && n.Moves - first < n.Dwell + cycle,
                              "the first stop Dwell s and more, to a whole round of the clock: " + (n.Moves - first));
                        for (long s = 0; s < 12; s++)
                        {
                            var seen = new bool[4];
                            for (int k = 0; k < CY.Buckets; k++) seen[CY.Station(n, k, s)] = true;
                            Check(seen.All(x => x), "a bucket at every station");
                            double at = CY.StopStart(n, s) + 1.0;
                            Check(CY.StopAt(n, at, out double into, out double left) == s && Math.Abs(into - 1.0) < 1e-6 && Math.Abs(left - (CY.StopEnd(n, s) - at)) < 1e-6, "the stops in turn");
                            if (s > 0) Check(Math.Abs(CY.StopEnd(n, s) - CY.StopStart(n, s) - n.Dwell) < 1e-6 && Math.Abs(CY.StopStart(n, s) - CY.StopEnd(n, s - 1) - n.Move) < 1e-6, "Dwell s at each stop, Move s between");
                            for (int k = 0; k < CY.Buckets; k++)
                            {
                                CY.Pivot(n, k, at, out double py, out double pz);
                                int station = CY.Station(n, k, s);
                                bool hung = CY.HungBy(n, k, CY.StopStart(n, s));
                                if (station == 0)
                                {
                                    Check(hung, "a bucket to board at every stop, the first one too (from " + (from - start) + ", stop " + s + ")");
                                    Check(Math.Abs(py - CY.Hang - (CY.QuayY + CY.BoardRise)) < 1e-6 && Math.Abs(pz - CY.Near - (CY.QuayZ + CY.QuayGap)) < 1e-6, "its floor 3 cm over the quay, 0.12 m off it");
                                    Check(CY.NearGate(n, k, at) == 1.0 && CY.BoardingFor(n, k, at) > 2.0, "its near gate let down, 2.8 s to board");
                                }
                                else Check(CY.NearGate(n, k, at) == 0.0 && CY.BoardingFor(n, k, at) == 0.0, "the near gate shut away from the basin's edge");
                                if (station == 2 && hung)
                                {
                                    Check(Math.Abs(py - CY.Hang - (CY.LandingTop - CY.StepUp)) < 1e-6 && Math.Abs(pz + CY.Far - (CY.LandingZ - CY.LandingGap)) < 1e-6, "at the landing: a step up, a step across");
                                    double leave = CY.StopEnd(n, s);
                                    Check(CY.FrontGate(n, k, at) == 1.0 && !CY.PushOut(n, k, at) && CY.PushOut(n, k, leave - .1) && CY.PushOut(n, k, leave + 1.0)
                                          && !CY.PushOut(n, k, leave + 1.5), "its front gate let down, whoever stays put off at the end");
                                }
                                if (station <= 1) Check(CY.FrontGate(n, k, at) == 0.0, "the front gate shut on the way up");
                            }
                        }
                        for (int k = 0; k < CY.Buckets; k++) Check(CY.HungBy(n, k, n.Moves + 5 * cycle), "every bucket hung within a turn");
                        // Another PC that gave the easy way a snapshot later: once both move, the same sight - the wheel a whole
                        // number of quarter turns apart (eight paddles), its buckets where the other's are, their gates alike.
                        foreach (double late in new[] { .04, .13, .3, .9 })
                        {
                            var o = CY.NoriaFrom(from + late, 28.0);
                            for (double t = Math.Max(n.Moves, o.Moves) + 6 * cycle; t < Math.Max(n.Moves, o.Moves) + 9 * cycle; t += .05)
                            {
                                double apart = ((CY.Angle(n, t) - CY.Angle(o, t)) % 90.0 + 90.0) % 90.0;
                                Check(apart < tol || apart > 90.0 - tol, "a quarter turn apart or more: " + apart);
                                for (int k = 0; k < CY.Buckets; k++)
                                {
                                    CY.Pivot(n, k, t, out double ay, out double az);
                                    bool twin = false;
                                    for (int j = 0; j < CY.Buckets && !twin; j++)
                                    {
                                        CY.Pivot(o, j, t, out double by, out double bz);
                                        twin = Math.Abs(ay - by) < 1e-3 && Math.Abs(az - bz) < 1e-3 && Math.Abs(CY.NearGate(n, k, t) - CY.NearGate(o, j, t)) < 1e-6
                                               && Math.Abs(CY.FrontGate(n, k, t) - CY.FrontGate(o, j, t)) < 1e-6 && CY.PushOut(n, k, t) == CY.PushOut(o, j, t);
                                    }
                                    Check(twin, "the other PC's bucket where this one's is, " + late + " s later");
                                }
                            }
                        }
                        // Six stops after the first, every 0.01 s.
                        double end = n.Moves + 6 * cycle, lastAngle = CY.Angle(n, from - .5);
                        var lastY = new double[4]; var lastZ = new double[4]; var lastNear = new double[4]; var lastFront = new double[4];
                        for (int k = 0; k < CY.Buckets; k++)
                        {
                            CY.Pivot(n, k, from - .5, out lastY[k], out lastZ[k]);
                            lastNear[k] = CY.NearGate(n, k, from - .5); lastFront[k] = CY.FrontGate(n, k, from - .5);
                        }
                        for (double u = -.49; from + u < end; u += .01)
                        {
                            double t = from + u, angle = CY.Angle(n, t), turn = angle - lastAngle;
                            Check(turn >= -1e-4 && turn <= 38.6 * .01 + 2e-4, "on, never back, never past 38.6 degrees a second: " + turn);
                            fastest = Math.Max(fastest, turn / .01);
                            lastAngle = angle;
                            for (int k = 0; k < CY.Buckets; k++)
                            {
                                CY.Pivot(n, k, t, out double py, out double pz);
                                double moved = Math.Sqrt((py - lastY[k]) * (py - lastY[k]) + (pz - lastZ[k]) * (pz - lastZ[k]));
                                double ng = CY.NearGate(n, k, t), fg = CY.FrontGate(n, k, t);
                                Check(moved <= .08 && Math.Abs(ng - lastNear[k]) <= .03 && Math.Abs(fg - lastFront[k]) <= .03, "no jump: " + moved);
                                lastY[k] = py; lastZ[k] = pz; lastNear[k] = ng; lastFront[k] = fg;
                                if (CY.Picked(n, k, t) <= 0.0)
                                {
                                    // waiting on the bottom, out of sight under the water
                                    Check(py - CY.Hang + CY.Wall < CY.WaterY - .2 && py - CY.Hang - CY.Floor > CY.BedY, "waiting under the water, over the bed");
                                    continue;
                                }
                                var paddles = NoriaPaddles(angle, py, pz);
                                foreach (var part in NoriaBucketParts(n, k, t, false))
                                {
                                    foreach (var paddle in paddles)
                                    {
                                        double d = YardGap(part, paddle);
                                        if (d < worstPaddle) { worstPaddle = d; wherePaddle = "bucket " + k + " at " + (t - from).ToString("0.00") + " s, bar " + (CY.BarAngle(n, k, t) % 360).ToString("0.0"); }
                                    }
                                    for (int w = 0; w < site.Count; w++)
                                    {
                                        double d = YardGap(part, site[w]);
                                        if (d < worstSite) { worstSite = d; whereSite = siteNames[w] + ", bucket " + k + " bar " + (CY.BarAngle(n, k, t) % 360).ToString("0.0"); }
                                    }
                                }
                                if (NoriaRiding(n, k, t))
                                    foreach (var paddle in paddles)
                                    {
                                        double d = YardGap(NoriaBucketParts(n, k, t, true)[0], paddle);
                                        if (d < worstRider) { worstRider = d; whereRider = "bucket " + k + " bar " + (CY.BarAngle(n, k, t) % 360).ToString("0.0"); }
                                    }
                            }
                        }
                    }
                Console.WriteLine("  noria: paddles " + worstPaddle.ToString("0.000") + " m (" + wherePaddle + "), riders " + worstRider.ToString("0.000") + " m (" + whereRider
                                  + "), the site " + worstSite.ToString("0.000") + " m (" + whereSite + "), fastest " + fastest.ToString("0.0") + " deg/s");
                Check(worstPaddle >= .05, "the buckets 5 cm and more off the paddles: " + worstPaddle + " " + wherePaddle);
                Check(worstRider >= .05, "the riders 5 cm and more off the paddles: " + worstRider + " " + whereRider);
                Check(worstSite >= .02, "the buckets clear of the quay, the landing, its trim, the cliff and the bed: " + worstSite + " " + whereSite); });
            Test("Royal Carriage Yard easy way (R1057): the loft hoists sit 4 s at each end from the moment it opens, carrying on from where they were with no jump, the partners still half a period apart; the clack's moment as before", () => {
                var a = SortingYardRules.YardHoist(false);
                var b = SortingYardRules.YardHoist(true);
                double half0 = a.Down + a.Move;
                foreach (double start in new[] { 0.0, 1762000003.25 })
                {
                    for (double t = start; t < start + 20; t += .07)
                        Check(Math.Abs(SortingYardRules.SwapAt(a, t) - (Math.Floor(t / half0) * half0 + a.Down)) < 1e-9, "the clack as before with no phase");
                    double tol = start > 0 ? 2e-5 : 1e-9;   // a double's step at Unix time, times the plates' speed
                    for (double from = start; from < start + 8; from += .13)
                    {
                        var ea = SortingYardRules.Eased(a, from, 4.0);
                        var eb = SortingYardRules.Eased(b, from, 4.0);
                        double p = SortingYardRules.Period(ea);
                        Check(ea.Down == 4.0 && eb.Down == 4.0 && ea.Move == a.Move && Math.Abs(p - 11.0) < 1e-9, "4 s at each end, as quick between: an 11 s round");
                        Check(Math.Abs(SortingYardRules.Top(ea, from) - SortingYardRules.Top(a, from)) < tol && Math.Abs(SortingYardRules.Top(eb, from) - SortingYardRules.Top(b, from)) < tol, "where it was");
                        double lastA = SortingYardRules.Top(a, from - .002), lastB = SortingYardRules.Top(b, from - .002);
                        double downSince = double.NaN, upSince = double.NaN;
                        bool wasDown = SortingYardRules.IsDown(ea, from), wasUp = SortingYardRules.IsUp(ea, from);
                        int runs = 0;
                        for (int i = 0; i * .002 < 3 * p; i++)
                        {
                            double t = from + i * .002, ta = SortingYardRules.Top(ea, t), tb = SortingYardRules.Top(eb, t);
                            Check(Math.Abs(ta - lastA) <= 2.3 * .002 + tol && Math.Abs(tb - lastB) <= 2.3 * .002 + tol, "no jump, from before it too");
                            Check(Math.Abs(tb - SortingYardRules.Top(ea, t + p * .5)) < tol, "partners half a period apart");
                            lastA = ta; lastB = tb;
                            bool down = SortingYardRules.IsDown(ea, t), up = SortingYardRules.IsUp(ea, t);
                            if (down && !wasDown) downSince = t;
                            if (!down && wasDown && !double.IsNaN(downSince)) { Check(Math.Abs(t - downSince - 4.0) < .005, "4 s down: " + (t - downSince)); runs++; }
                            if (up && !wasUp) upSince = t;
                            if (!up && wasUp && !double.IsNaN(upSince)) { Check(Math.Abs(t - upSince - 4.0) < .005, "4 s up: " + (t - upSince)); runs++; }
                            wasDown = down; wasUp = up;
                            if (i % 250 == 0)
                            {
                                double swap = SortingYardRules.SwapAt(ea, t);
                                Check(swap > t - p * .5 - 1e-6 && swap <= t + p * .5 + 1e-6, "the swap of the half period it is in");
                                Check(!SortingYardRules.IsDown(ea, swap + .01) && !SortingYardRules.IsUp(ea, swap + .01)
                                      && (SortingYardRules.IsDown(ea, swap - .01) || SortingYardRules.IsUp(ea, swap - .01)), "the pair starts moving then");
                            }
                        }
                        Check(runs >= 4, "whole stays at both ends seen: " + runs);
                    }
                }
                Check(SortingYardRules.Top(a, 0.0) == a.Low, "the old schedule kept for the rest"); });
            // R1058 (the user's pick of R1055, 12-12 "이대로 짓기"): the Grand Stair Hall's easy way where its obstacle stopping is
            // not enough (StairHallEasyRules; Docs/PawnRush/PAWN_RUSH_RELIEF_WAYS.md) - on the hall as GrandStairHallBuilder lays it.
            Test("Grand Stair Hall easy way (R1058): a small stone comes up into each of the nine gaps from the curving stair's top over the eight floating stones (at rest, turned out from the hub as the art turns them) to the north landing - convex, each end on the facing edge a little past it, its top halfway, so no step is over 0.1 m; 2 m along the way's middle nothing is left open from the stair to the landing (the floating stones, turned out from the hub as the spiral narrows, hold 2.2 m of it themselves); the stones are up as the floating ones finish settling", () => {
                var squares = new SH.Square[8];
                for (int i = 0; i < 8; i++)
                {
                    double phi = 372.0 + (i + .5) * 68.0 / 8.0;
                    SH.OnSpiral(phi, 0.0, out double x, out double z);
                    squares[i] = new SH.Square { X = x, Z = z, Yaw = Math.Atan2(x - SH.HubX, z - SH.HubZ) * 180.0 / Math.PI, Half = 1.3, Top = 10.0 + 1.5 * (i + .5) / 8.0 };
                }
                var stair = HallSlabs(297.0, 372.0, 8.0, 10.0, 2.25, double.NaN);
                var landing = HallSlabs(440.0, 482.0, 11.5, 11.5, 2.5, 2.5);
                Check(stair.Count == 15 && landing.Count == 9, "the builder's slabs: " + stair.Count + ", " + landing.Count);
                var stairEnd = HallSlabEdge(stair[stair.Count - 1], true);
                var landingStart = HallSlabEdge(landing[0], false);
                var path = SH.StonePath(squares, stairEnd, landingStart, SH.StoneTuck);
                Check(path.Count == 9, "nine small stones: " + path.Count);
                var tops = new List<double> { stairEnd.Top };
                foreach (var s in squares) tops.Add(s.Top);
                tops.Add(landingStart.Top);
                string steps = "";
                for (int k = 0; k < path.Count; k++)
                {
                    var q = path[k];
                    Check(q.Convex, "stone " + (k + 1) + " convex");
                    double below = tops[k], above = tops[k + 1];
                    Check(q.Top > below && q.Top < above, "stone " + (k + 1) + " between its neighbours' heights");
                    Check(q.Top - below <= .1 && above - q.Top <= .1, "stone " + (k + 1) + ": steps of 0.1 m at most, " + (q.Top - below).ToString("F3") + " / " + (above - q.Top).ToString("F3"));
                    q.Corner(0, out double x0, out double z0); q.Corner(1, out double x1, out double z1);
                    q.Corner(2, out double x2, out double z2); q.Corner(3, out double x3, out double z3);
                    double inner = Math.Sqrt((x3 - x0) * (x3 - x0) + (z3 - z0) * (z3 - z0)), outer = Math.Sqrt((x2 - x1) * (x2 - x1) + (z2 - z1) * (z2 - z1));
                    double acrossA = Math.Sqrt((x1 - x0) * (x1 - x0) + (z1 - z0) * (z1 - z0)), acrossB = Math.Sqrt((x2 - x3) * (x2 - x3) + (z2 - z3) * (z2 - z3));
                    Check(inner > .1 && outer > .1 && inner < 1.5 && outer < 1.5, "stone " + (k + 1) + " spans a real gap: " + inner.ToString("F2") + " / " + outer.ToString("F2"));
                    Check(acrossA > 2.5 && acrossA < 2.7 && acrossB > 2.5 && acrossB < 2.7, "stone " + (k + 1) + " as wide as a floating stone: " + acrossA.ToString("F2") + " / " + acrossB.ToString("F2"));
                    steps += (k > 0 ? ", " : "") + q.Top.ToString("F2");
                }
                Console.WriteLine("  the small stones' tops: " + steps);
                // Every point within 1 m of the way's middle, from the stair's last slab to the landing's first, stands on something.
                int holes = 0, points = 0;
                string firstHole = "";
                for (double phi = 368.0; phi <= 443.0; phi += .05)
                    for (double off = -1.0; off <= 1.0001; off += .1)
                    {
                        SH.OnSpiral(phi, off, out double x, out double z);
                        points++;
                        bool on = HallOnSlabs(stair, x, z, 0.0) || HallOnSlabs(landing, x, z, 0.0);
                        if (!on) foreach (var s in squares) if (HallOnSquare(s, x, z)) { on = true; break; }
                        if (!on) foreach (var q in path) if (q.Holds(x, z)) { on = true; break; }
                        if (on) continue;
                        if (holes++ == 0) firstHole = phi.ToString("F2") + " deg, " + off.ToString("F1") + " m";
                    }
                Check(holes == 0, holes + " of " + points + " points open, the first at " + firstHole);
                Check(SH.StoneRiseAt + SH.StoneRiseSeconds <= SH.StoneRestSeconds + 1e-6 && SH.StoneRiseAt > 0f, "up as the floating stones finish settling");
            });
            Test("Grand Stair Hall easy way (R1058): the jump pad, sunk 3 cm proud of the north landing, throws onto a gold pad in the middle of dive landing 1, that one onto one in the middle of landing 2, that one into the middle of landing 3 at CP4 - from anywhere on a deck the throw comes down on the next one's middle in under 1.7 s, over the gaps never under 0.5 m above the landings and 1 m over the far edge; the 2.6 m gold pads lie on their landings' slabs, turned along the way; they are up before anyone the jump pad throws can land", () => {
                const double g = 9.81;
                var dive1 = HallSlabs(500.0, 522.0, 14.0, 14.0, 1.5, 1.5);
                var dive2 = HallSlabs(533.1, 548.0, 14.0, 14.0, 1.5, 1.5);
                var dive3 = HallSlabs(560.3, 575.0, 14.0, 14.0, 1.5, 1.5);
                var north = HallSlabs(440.0, 482.0, 11.5, 11.5, 2.5, 2.5);
                // The pads: where (phi), how high their deck, their side, their landing, how fast up they throw, where to.
                double[] phis = { SH.FirstPad, SH.PadA, SH.PadB };
                double[] decks = { SH.NorthLandingTop + SH.PadLift, SH.LandingTop + SH.PadLift, SH.LandingTop + SH.PadLift };
                double[] sides = { SH.PadSide, SH.GoldPadSide, SH.GoldPadSide };
                double[] ups = { SH.FirstUp, SH.PadUp, SH.PadUp };
                var floors = new[] { north, dive1, dive2 };
                double[] targetPhi = { SH.PadA, SH.PadB, SH.LastSpot }, targetY = { SH.LandingTop + SH.PadLift, SH.LandingTop + SH.PadLift, SH.LandingTop };
                // The gaps it flies over (phi from, to) and the floor it has to clear at their far edge.
                double[][] gaps = { new[] { 482.0, 500.0 }, new[] { 522.0, 533.1 }, new[] { 548.0, 560.3 } };
                double chain = 0.0;
                for (int p = 0; p < 3; p++)
                {
                    SH.OnSpiral(phis[p], 0.0, out double px, out double pz);
                    double yaw = SH.HeadingYaw(phis[p]) * Math.PI / 180.0, fx = Math.Sin(yaw), fz = Math.Cos(yaw), rx = Math.Cos(yaw), rz = -Math.Sin(yaw);
                    double half = sides[p] * .5;
                    // Its deck on its landing's slabs (the 02 pad as built, on the 5 m north landing; the gold ones 2 cm in at least).
                    for (double u = -half; u <= half + 1e-9; u += half / 10.0)
                        for (double v = -half; v <= half + 1e-9; v += half / 10.0)
                            Check(HallOnSlabs(floors[p], px + fx * u + rx * v, pz + fz * u + rz * v, p == 0 ? 0.0 : .02),
                                  "pad " + p + "'s deck on its landing at " + u.ToString("F2") + ", " + v.ToString("F2"));
                    SH.OnSpiral(targetPhi[p], 0.0, out double tx, out double tz);
                    double ty = targetY[p], longest = 0.0;
                    for (double u = -half; u <= half + 1e-9; u += half / 3.0)
                        for (double v = -half; v <= half + 1e-9; v += half / 3.0)
                        {
                            double sx = px + fx * u + rx * v, sz = pz + fz * u + rz * v, sy = decks[p];
                            double t = SH.Throw(sx, sy, sz, tx, ty, tz, ups[p], g, out double vx, out double vy, out double vz);
                            longest = Math.Max(longest, t);
                            Check(t > .5 && t < 1.7, "pad " + p + ": a flight of " + t.ToString("F2") + " s");
                            Check(Math.Abs(sx + vx * t - tx) < 1e-6 && Math.Abs(sz + vz * t - tz) < 1e-6 && Math.Abs(sy + vy * t - .5 * g * t * t - ty) < 1e-6,
                                  "pad " + p + ": comes down on the next one's middle");
                            for (int k = 1; k < 200; k++)
                            {
                                double tt = t * k / 200.0, x = sx + vx * tt, y = sy + vy * tt - .5 * g * tt * tt, z = sz + vz * tt;
                                double at = HallAngle(x, z, phis[p]);
                                var gap = gaps[p];
                                if (at <= gap[0] || at >= gap[1]) continue;
                                double floor = p == 0 ? SH.NorthLandingTop : SH.LandingTop;
                                Check(y >= floor + .5, "pad " + p + ": 0.5 m over the gap at " + at.ToString("F1") + " deg: " + (y - floor).ToString("F2"));
                                if (at >= gap[1] - 1.0)
                                    Check(y >= SH.LandingTop + 1.0, "pad " + p + ": 1 m over the far edge at " + at.ToString("F1") + " deg: " + (y - SH.LandingTop).ToString("F2"));
                            }
                        }
                    chain += longest;
                }
                // The middle of landing 3: CP4's floor, 2 m in from either end.
                SH.OnSpiral(SH.LastSpot, 0.0, out double lx, out double lz);
                Check(HallOnSlabs(dive3, lx, lz, .5) && SH.LastSpot - 560.3 > 6.0 && 575.0 - SH.LastSpot > 6.0, "the last throw comes down in the middle of landing 3, 2 m from either end");
                Check(chain < 5.0, "from the jump pad to landing 3 in " + chain.ToString("F2") + " s");
                // Anyone the jump pad throws as the way opens (its deck still 0.41 m proud) comes down on a gold pad that is up.
                SH.OnSpiral(SH.FirstPad, 0.0, out double ox, out double oz);
                SH.OnSpiral(SH.PadA, 0.0, out double ax2, out double az2);
                double soonest = SH.Throw(ox, SH.NorthLandingTop + SH.PadDeck, oz, ax2, SH.LandingTop + SH.PadLift, az2, SH.FirstUp, g, out _, out _, out _);
                Check(SH.PadRiseAt + SH.PadRiseSeconds < soonest, "the gold pads up in " + (SH.PadRiseAt + SH.PadRiseSeconds) + " s, the first landing at " + soonest.ToString("F2") + " s");
            });
            Test("Grand Stair Hall easy way (R1058): every glass square holds and spreads its gold over the gaps round it - to the middle, half way to the next row, back to the dais's edge and on to the balcony - so the fourteen and their 42 spreads are one floor 4.8 m wide from the dais to the balcony with no hole and nothing twice; each spread grows out of its square's edge and is whole in 1.3 s", () => {
                var west = new SH.Pane[7];
                var east = new SH.Pane[7];
                for (int i = 0; i < 7; i++)
                {
                    double z0 = 92.0 + 8.0 + 1.05 + i * (1.8 + 1.05);
                    west[i] = new SH.Pane { X0 = -2.4, X1 = -.6, Z0 = z0, Z1 = z0 + 1.8 };
                    east[i] = new SH.Pane { X0 = .6, X1 = 2.4, Z0 = z0, Z1 = z0 + 1.8 };
                }
                var strips = SH.Spread(west, east, SH.HubX, SH.HubZ, 8.0, 121.0);
                Check(strips.Count == 42, "three spreads a square: " + strips.Count);
                foreach (var strip in strips)
                {
                    strip.MinMax(out double x0, out double x1, out double z0, out double z1);
                    Check(x0 >= -2.4 - 1e-9 && x1 <= 2.4 + 1e-9 && z1 <= 121.0 + 1e-9 && z0 >= 99.5, "spread " + strip.Row + strip.Kind + " inside the glass's floor");
                    double dir = Math.Sqrt(strip.DirX * strip.DirX + strip.DirZ * strip.DirZ);
                    Check(Math.Abs(dir - 1.0) < 1e-9 && (strip.DirX == 0.0 || strip.DirZ == 0.0), "it grows along x or z");
                    var pane = strip.Side < 0 ? west[strip.Row] : east[strip.Row];
                    bool onEdge = strip.DirX != 0.0 ? Math.Abs(strip.AnchorX - (strip.Side < 0 ? pane.X1 : pane.X0)) < 1e-9
                                                    : Math.Abs(strip.AnchorZ - (strip.DirZ < 0 ? pane.Z0 : pane.Z1)) < 1e-9;
                    Check(onEdge, "spread " + strip.Row + strip.Kind + " grows out of its square's edge");
                    for (int c = 0; c < strip.Corners; c++)
                        Check((strip.Outline[2 * c] - strip.AnchorX) * strip.DirX + (strip.Outline[2 * c + 1] - strip.AnchorZ) * strip.DirZ >= -1e-9,
                              "spread " + strip.Row + strip.Kind + " lies the way it grows");
                }
                int holes = 0, twice = 0, points = 0;
                string firstHole = "", firstTwice = "";
                for (double x = -2.39 + .0013; x < 2.39; x += .05)
                {
                    double from = SH.DaisEdge(x, SH.HubX, SH.HubZ, 8.0) + .01;
                    for (double z = from + .0007; z < 120.99; z += .05)
                    {
                        int on = 0;
                        for (int i = 0; i < 7; i++)
                        {
                            if (x > west[i].X0 && x < west[i].X1 && z > west[i].Z0 && z < west[i].Z1) on++;
                            if (x > east[i].X0 && x < east[i].X1 && z > east[i].Z0 && z < east[i].Z1) on++;
                        }
                        foreach (var strip in strips) if (strip.Holds(x, z)) on++;
                        points++;
                        if (on == 0 && holes++ == 0) firstHole = x.ToString("F2") + ", " + z.ToString("F2");
                        if (on > 1 && twice++ == 0) firstTwice = x.ToString("F2") + ", " + z.ToString("F2");
                    }
                }
                Check(holes == 0, holes + " of " + points + " points open, the first at " + firstHole);
                Check(twice == 0, twice + " of " + points + " points under two pieces, the first at " + firstTwice);
                Check(SH.GlassSpreadAt + SH.GlassSpreadSeconds <= 1.3 + 1e-6, "whole in 1.3 s");
            });
            // R1059 (the user's pick of R1055, 12-12 "이대로 짓기"): the grand banquet hall's easy way where its obstacle stopping
            // is not enough (BanquetEasyRules; Docs/PawnRush/PAWN_RUSH_RELIEF_WAYS.md) - each carrier keeps going and carries gently,
            // switching on every PC at a seam of the shared clock.
            Test("Grand Banquet Hall easy way (R1059): the waiters walk a gap and stand - every PC switches at a seam where each is a gap short of a stand at the parade's pace (no jump, no jolt: 2.2 m/s on), then they stand 2.8 s of every 6.6 s at 0.25 / 7.5 (the counter) / 14.75 / 22 (the table) m along the lane, never over 3.1 m/s or 3 m/s2; at the counter a tray stands at least every 3.8 s; the one at the table lifts its tray 2 m to the table's height for the whole stand, gently, and has it down before the pantry's door; two PCs a seam apart see the same parade once the later one's first walk is done", () => {
                double gap = BE.WaiterGap, lane = BE.WaiterLane, cycle = BE.WaiterCycle;
                Check(Math.Abs(cycle - 2.0 * 7.25 / 2.2) < 1e-9 && BE.WaiterWalk < cycle - 2.5, "6.6 s, standing 2.8 s of it");
                var reliefs = new[] { 3.1, 47.77, 1800.004, 1.7e9 + 12.345, 1.7e9 + 401.9, 1765432109.876 };
                foreach (double relief in reliefs)
                {
                    double from = BE.WaiterFrom(relief);
                    Check(from >= relief && from - relief < cycle + 1e-6, "a seam within a cycle of the relief at " + relief + ": " + from);
                    for (int k = 0; k < 4; k++)
                    {
                        double offset = k * gap, lift;
                        // at the seam: a gap short of a stand, going 2.2 m/s on either side
                        double at = BE.WaiterWalked(from, from, offset, out lift);
                        Check(Math.Abs(BE.WaiterWalked(from - 1e-3, from, offset, out lift) - (at - 2.2e-3)) < 1e-5 &&
                              Math.Abs(BE.WaiterWalked(from + 1e-3, from, offset, out lift) - (at + 2.2e-3)) < 1e-5, "waiter " + k + " goes on at 2.2 m/s at the seam");
                        double along = at % lane;
                        Check(Math.Abs((along - BE.WaiterStand) % gap) < 1e-4 || Math.Abs((along - BE.WaiterStand) % gap - gap) < 1e-4, "waiter " + k + " a gap short of a stand: " + along);
                        // sample three cycles: speeds, accelerations, stands, the tray
                        double dt = .005, last = at, lastV = 2.2, fastest = 0.0, hardest = 0.0, liftLast = 0.0, liftV = 0.0, liftHardest = 0.0;
                        int stands = 0;
                        for (double t = from + dt; t < from + 3.0 * cycle; t += dt)
                        {
                            double w = BE.WaiterWalked(t, from, offset, out lift), v = (w - last) / dt, a = (v - lastV) / dt;
                            fastest = Math.Max(fastest, v);
                            if (t > from + 2.0 * dt) hardest = Math.Max(hardest, Math.Abs(a));
                            double lv = (lift - liftLast) / dt;
                            if (t > from + 2.0 * dt) liftHardest = Math.Max(liftHardest, Math.Abs((lv - liftV) / dt));
                            Check(v >= -1e-6, "never walks back");
                            double u = (t - from) % cycle;
                            if (u > BE.WaiterWalk + .01 && u < cycle - .01)
                            {
                                Check(Math.Abs(v) < 1e-6, "stands still out the cycle");
                                double place = w % lane;
                                bool known = false;
                                foreach (double s in new[] { .25, 7.5, 14.75, 22.0 }) known |= Math.Abs(place - s) < 1e-4;
                                Check(known, "stands at a stand: " + place);
                                if (Math.Abs(place - BE.TableStand) < 1e-4) Check(Math.Abs(lift - BE.TrayLift) < 1e-9, "the tray up at the table for the whole stand");
                                else Check(lift == 0.0, "the tray down elsewhere");
                                if (u < BE.WaiterWalk + .02) stands++;
                            }
                            // up only beside the table, down before the pantry's door (its rim 1.5 m on from the tray's middle, z 0.5 + along)
                            double p = w % lane;
                            if (lift > 1e-6) Check(.5 + p + 1.5 < 26.0 && .5 + p > 18.0, "a lifted tray only beside the table and clear of the pantry's door: along " + p);
                            last = w; lastV = v; liftLast = lift; liftV = lv;
                        }
                        Check(fastest < 3.1 && hardest < 3.0, "gentle: " + fastest + " m/s, " + hardest + " m/s2");
                        Check(liftHardest < 6.5, "the tray lifts well under gravity: " + liftHardest + " m/s2");
                        Check(stands >= 2, "stood each cycle");
                    }
                    // at the counter (7.5) some tray stands at least every 3.8 s (the walk)
                    double gapAt = 0.0, longest = 0.0;
                    for (double t = from + cycle; t < from + 4.0 * cycle; t += .01)
                    {
                        bool there = false;
                        for (int k = 0; k < 4; k++)
                        {
                            double w = BE.WaiterWalked(t, from, k * gap, out _);
                            double w2 = BE.WaiterWalked(t + .001, from, k * gap, out _);
                            there |= Math.Abs(w % lane - BE.CounterStand) < 1e-4 && Math.Abs(w2 - w) < 1e-9;
                        }
                        gapAt = there ? 0.0 : gapAt + .01;
                        longest = Math.Max(longest, gapAt);
                    }
                    Check(longest <= BE.WaiterWalk + .05, "the counter waits at most " + longest + " s");
                }
                // Two PCs either side of a seam: after both have switched, the same four places.
                double seam = BE.WaiterFrom(1.7e9 + 50.0), r1 = seam - .1, r2 = seam + .1;
                double f1 = BE.WaiterFrom(r1), f2 = BE.WaiterFrom(r2);
                Check(f2 - f1 > cycle - 1e-6, "they switch a seam apart");
                // (till the later one's first walk ends its waiters ease in from the parade's pace while the other's walk from a stand)
                for (double t = f2 + BE.WaiterWalk + .01; t < f2 + 3.0 * cycle; t += .37)
                {
                    var a = new List<double>();
                    var b = new List<double>();
                    for (int k = 0; k < 4; k++)
                    {
                        a.Add(BE.WaiterWalked(t, f1, k * gap, out _) % lane);
                        b.Add(BE.WaiterWalked(t, f2, k * gap, out _) % lane);
                    }
                    a.Sort();
                    b.Sort();
                    for (int k = 0; k < 4; k++) Check(Math.Abs(a[k] - b[k]) < 1e-4 || Math.Abs(Math.Abs(a[k] - b[k]) - lane) < 1e-4, "the same parade at " + t);
                }
            });
            Test("Grand Banquet Hall easy way (R1059): the cloche lifts stand open 6 s at the table and 6 s at the dais (18.8 s a cycle, the two half a cycle apart); each switches where both cycles stand open at the same level - never mid-ride, within 40 s of the relief, on the shared clock too; the plain cycle is ClocheLift's as before", () => {
                const double rise = 10.4 - 4.52, open = 2.0;
                Check(Math.Abs(BE.LiftPeriod(BE.LiftBoard, BE.LiftTop) - 12.4) < 1e-9 && Math.Abs(BE.LiftPeriod(BE.EasyLiftBoard, BE.EasyLiftTop) - 18.8) < 1e-9, "12.4 s, 18.8 s");
                double p, c;
                BE.LiftHeights(1.0, 3.0, 2.6, rise, open, out p, out c);
                Check(p == 0.0 && c == open, "boarding: down and open");
                BE.LiftHeights(3.6 + 1.1, 3.0, 2.6, rise, open, out p, out c);
                Check(Math.Abs(p - rise * .5) < 1e-9 && c == 0.0, "halfway up, shut");
                BE.LiftHeights(7.0, 3.0, 2.6, rise, open, out p, out c);
                Check(p == rise && c == open, "at the dais, open");
                BE.LiftHeights(12.4 - .3, 3.0, 2.6, rise, open, out p, out c);
                Check(p == 0.0 && Math.Abs(c - open * .5) < 1e-9, "lifting off at the table");
                double worst = 0.0;
                foreach (double basis in new[] { 0.0, 1.7e9 + .123 })
                    for (int side = 0; side < 2; side++)
                    {
                        double delay = side * 6.2, easyDelay = side * 9.4;
                        for (double relief = basis + 3.0; relief < basis + 3.0 + 12.4 * 18.8 / 2.0; relief += .37)
                        {
                            double from = BE.LiftFrom(relief, delay, easyDelay);
                            worst = Math.Max(worst, from - relief);
                            Check(from >= relief - 1e-9 && from - relief < 40.0, "a seam within 40 s of " + relief + ": " + (from - relief));
                            double p1, c1, p2, c2, p3, c3, p4, c4;
                            BE.LiftHeights(from - delay, 3.0, 2.6, rise, open, out p1, out c1);
                            BE.LiftHeights(from - easyDelay, 6.0, 6.0, rise, open, out p2, out c2);
                            BE.LiftHeights(from - delay - .01, 3.0, 2.6, rise, open, out p3, out c3);
                            BE.LiftHeights(from - easyDelay + .01, 6.0, 6.0, rise, open, out p4, out c4);
                            Check(Math.Abs(p1 - p2) < 1e-6 && Math.Abs(c1 - open) < 1e-6 && Math.Abs(c2 - open) < 1e-6 && (Math.Abs(p1) < 1e-6 || Math.Abs(p1 - rise) < 1e-6), "both stand open at one level at the seam");
                            // (a window may begin at the seam: the cloche coming to rest there, at no speed)
                            Check((relief > from - .01 || (Math.Abs(p3 - p1) < 5e-3 && Math.Abs(c3 - c1) < 5e-3)) && Math.Abs(p4 - p2) < 5e-3 && Math.Abs(c4 - c2) < 5e-3, "standing either side of it");
                        }
                    }
                Console.WriteLine("      the longest wait for a lift's seam " + worst.ToString("0.0") + " s");
            });
            Test("Grand Banquet Hall easy way (R1059): the waltz stands at its stops - on the shared clock (1.7e9 s) as at 0, every PC switches where the dance is at full pace 0.4 s of dance before a queen reaches the boarding place; then a dance period takes two of the clock: the floor eases 0.8 s to a stand, stands 2.6 s at the boarding stop and again at the rostrum's (Lap-true: the couples' own stops), eases away; the couple that boards is the one that alights; the gates are down the whole stand and up away from the stops; two PCs a seam apart see the same floor", () => {
                float pair = 1.9f * (10.4f / 7.4f), stop = 2f * (float)Math.PI * pair, lapF = 7 * stop / 2.5f;
                double lap = lapF, P = lap / 7.0, A = (float)(.75f * stop / 2.5f), E = BE.WaltzEase, H = BE.WaltzHold(P);
                Check(Math.Abs(P - 6.711) < .01 && H > 2.5 && H < 2.6, "a stop every 6.7 s; it stands " + H + " s");
                foreach (double relief in new[] { 2.0, 333.3, 1.7e9 + 7.7, 1765432109.876, 1799999999.5 })
                {
                    double from = BE.WaltzFrom(relief, P);
                    Check(from >= relief && from - relief < 2.0 * P + 1e-6, "a seam within two periods");
                    Check(Math.Abs(BE.WaltzDance(from, from, P, A) - from) < 1e-6, "the clock's own dance at the seam");
                    double r0 = (BE.WaltzDance(from + .02, from, P, A) - BE.WaltzDance(from + .01, from, P, A)) / .01;
                    Check(Math.Abs(r0 - 1.0) < 3e-3, "at full pace there: " + r0);
                    // a queen reaches the boarding place WaltzEase / 2 of dance on: the lap's own stop
                    double reach = (from + .5 * E) % lap;
                    double nearStop = Math.Abs(reach / P - Math.Round(reach / P)) * P;
                    Check(nearStop < 1e-4, "the seam is Lap-true: " + nearStop);
                    for (int n = 0; n < 9; n++)
                    {
                        double c0 = from + n * 2.0 * P;
                        Check(Math.Abs(BE.WaltzDance(c0 + 2.0 * P, from, P, A) - BE.WaltzDance(c0, from, P, A) - P) < 1e-6, "a period of dance every two of the clock");
                        double dais = BE.WaltzDance(c0 + E + .5 * H, from, P, A), rostrum = BE.WaltzDance(c0 + E + H + E + (A - E) + E + .5 * H, from, P, A);
                        double d1 = dais % lap, d2 = (rostrum - A) % lap;
                        Check(Math.Abs(d1 / P - Math.Round(d1 / P)) * P < 1e-4 && Math.Abs(d2 / P - Math.Round(d2 / P)) * P < 1e-4, "it stands on the couples' stops (" + d1 + ", " + d2 + ")");
                        Check(Math.Abs(BE.WaltzDance(c0 + E + .01, from, P, A) - BE.WaltzDance(c0 + E + H - .01, from, P, A)) < 1e-9, "standing the whole hold");
                        Check(BE.WaltzCoupleAt(dais, P, 0.0, 7) == BE.WaltzCoupleAt(rostrum, P, A, 7), "the couple that boards alights");
                        int s;
                        Check(BE.WaltzGate(c0 + E + .01, from, P, A, out s) == 1.0 && s == 0 && BE.WaltzGate(c0 + E + H - .01, from, P, A, out s) == 1.0, "the gate down at the boarding stop");
                        Check(BE.WaltzGate(c0 + E + H + E + (A - E) + E + 1.0, from, P, A, out s) == 1.0 && s == 1, "and at the rostrum");
                        Check(BE.WaltzGate(c0 + E + H + E, from, P, A, out s) == 0.0 && BE.WaltzGate(c0 + .1, from, P, A, out s) == 0.0, "up while it dances");
                        Check(BE.WaltzWait(c0 + E + 1.0, from, P, A, 0) == 0.0 && Math.Abs(BE.WaltzWait(c0 + .1, from, P, A, 0) - (E - .1)) < 1e-6, "the boarding wait");
                    }
                    // never faster than the dance, never back
                    double last = BE.WaltzDance(from, from, P, A), most = 0.0;
                    for (double t = from + .002; t < from + 4.0 * P; t += .002)
                    {
                        double d = BE.WaltzDance(t, from, P, A), rate = (d - last) / .002;
                        Check(rate > -1e-6 && rate < 1.0 + 1e-3, "a rate of " + rate);
                        most = Math.Max(most, rate);
                        last = d;
                    }
                }
                // two PCs a seam apart: the same floor (each couple's dance a whole number of stops off the other's)
                double seam = BE.WaltzFrom(1.7e9 + 100.0, P), f1 = BE.WaltzFrom(seam - .05, P), f2 = BE.WaltzFrom(seam + .05, P);
                Check(f2 - f1 > 2.0 * P - 1e-6, "a seam apart");
                for (double t = f2 + .1; t < f2 + 4.0 * P; t += .29)
                {
                    double d = BE.WaltzDance(t, f1, P, A) - BE.WaltzDance(t, f2, P, A);
                    Check(Math.Abs(d / P - Math.Round(d / P)) * P < 1e-5, "the same floor at " + t);
                }
            });
            Test("Grand Banquet Hall easy way (R1059): every chandelier stops 2.5 s at each end of its swing (a 10 s cycle, swinging as before between) - each switches at an end of its plain swing inside the held swing's like stop, no jolt, within 10 s, every rope at the same moment; a rope and the next rank's (or the other line's) stand at their facing ends over the candle beam at the same time", () => {
                const double period = 5.0;
                foreach (double relief in new[] { 1.0, 17.3, 1.7e9 + 3.21, 1765432109.876 })
                {
                    double first = double.NaN;
                    foreach (double phase in new[] { 0.0, 2.5 })
                    {
                        double held = BE.HeldPhase(phase, period), from = BE.HoldFrom(relief, period, phase, held), rate;
                        Check(Math.Abs(held - phase * 2.0) < 1e-9, "half a held cycle apart");
                        Check(from >= relief - 1e-9 && from - relief <= 10.0, "within 10 s");
                        double plain = Math.Sin(2.0 * Math.PI * (from + phase) / period);
                        double h = BE.HeldSwing(from, period, held, out rate);
                        Check(Math.Abs(Math.Abs(plain) - 1.0) < 1e-6 && Math.Abs(h - plain) < 1e-6 && Math.Abs(rate) < 1e-3, "at an end in both");
                        double h2 = BE.HeldSwing(from + .05, period, held, out rate);
                        Check(h2 == h && rate == 0.0, "and held there on");
                        if (double.IsNaN(first)) first = from; else Check(Math.Abs(from - first) < 1e-6, "every rope at the same moment");
                    }
                }
                double most = 0.0;
                for (double t = 0.0; t < 20.0; t += .01)
                {
                    double ra, rb, a = BE.HeldSwing(t, period, 0.0, out ra), b = BE.HeldSwing(t, period, 5.0, out rb);
                    most = Math.Max(most, Math.Abs(ra));
                    if (a == 1.0) Check(b == -1.0, "the next rope at its near end while this one is at its far end (" + t + ")");
                    if (a == -1.0) Check(b == 1.0, "and the other way");
                }
                Check(Math.Abs(most - 2.0 * Math.PI / period) < 1e-3, "swinging as fast as before");
            });
            Test("Grand Banquet Hall easy way (R1059): the fountain's wafer way - a ramp up the bowl's north side, three wafer spirals round the tiers (each on the top of the one under it, 4 cm off its wall) and a sugar spiral to the loft's height, a level landing onto the loft: never steeper than 13 degrees, no step over 6 cm a quarter metre, every point of the walk on a piece, 2.2 m over every piece's top, clear of the loft's face and the ladder till it lands, about 63 m", () => {
                var way = BE.FountainWay();
                double total = 0.0;
                foreach (var p in way)
                {
                    Check(p.Slope <= 13.0 + 1e-6, "piece " + p.Index + " (leg " + p.Leg + ") " + p.Slope.ToString("0.0") + " degrees");
                    total += p.Run;
                    if (p.Leg >= 0 && p.Leg < 4 && p.Inner > 0.0)
                    {
                        // its inner edge, the chord's nearest to the axis
                        double mx = .5 * (p.X0 + p.X1) - BE.FountainX, mz = .5 * (p.Z0 + p.Z1) - BE.FountainZ, r = Math.Sqrt(mx * mx + mz * mz);
                        Check(r - .5 * p.Wide >= p.Inner + .02, "piece " + p.Index + " clear of its tier: " + (r - .5 * p.Wide - p.Inner));
                    }
                }
                Check(way[0].Y0 == BE.BuffetY && way[way.Count - 1].Y1 == BE.LoftY && way[way.Count - 1].Z1 <= BE.LoftFaceZ0, "from the buffet's floor to the loft's");
                // top of the pieces at (x, z): the highest under y + 0.3 and the lowest over it
                bool OnPiece(BE.Piece p, double x, double z, out double top)
                {
                    double ax = p.X1 - p.X0, az = p.Z1 - p.Z0, run2 = ax * ax + az * az;
                    double t = ((x - p.X0) * ax + (z - p.Z0) * az) / run2;
                    double across = Math.Abs((x - p.X0) * az - (z - p.Z0) * ax) / Math.Sqrt(run2);
                    top = p.Y0 + (p.Y1 - p.Y0) * Math.Max(0.0, Math.Min(1.0, t));
                    return t >= -1e-6 && t <= 1.0 + 1e-6 && across <= .5 * p.Wide + 1e-6;
                }
                // the tiers' tops and the bowl's (stood on where the walk steps across)
                double Ground(double x, double z, double y)
                {
                    double best = double.NaN, r = Math.Sqrt((x - BE.FountainX) * (x - BE.FountainX) + (z - BE.FountainZ) * (z - BE.FountainZ));
                    if (r <= BE.BowlR && Math.Abs(BE.BowlTop - y) < .3) best = BE.BowlTop;
                    // (the 4 cm between a wafer and the tier it runs round is stepped over)
                    for (int k = 0; k < 3; k++) if (r <= BE.TierR[k] + .05 && Math.Abs(BE.TierTop[k] - y) < .3) best = BE.TierTop[k];
                    if (z <= BE.LoftFaceZ1 && Math.Abs(BE.LoftY - y) < .3) best = BE.LoftY;
                    if (Math.Abs(BE.BuffetY - y) < .3) best = double.IsNaN(best) ? BE.BuffetY : best;
                    foreach (var p in way)
                        if (OnPiece(p, x, z, out double top) && Math.Abs(top - y) < .3 && (double.IsNaN(best) || Math.Abs(top - y) < Math.Abs(best - y))) best = top;
                    return best;
                }
                var walk = BE.FountainWalk();
                double walked = 0.0;
                for (int i = 1; i < walk.Count; i++)
                    walked += Math.Sqrt(Math.Pow(walk[i][0] - walk[i - 1][0], 2) + Math.Pow(walk[i][1] - walk[i - 1][1], 2) + Math.Pow(walk[i][2] - walk[i - 1][2], 2));
                Check(walked > 58.0 && walked < 70.0, "about 63 m: " + walked);
                Console.WriteLine("      the wafer way walked " + walked.ToString("0.0") + " m, " + way.Count + " pieces");
                double lastY = double.NaN, highest = 0.0;
                int off = 0;
                string firstOff = "";
                foreach (var w in walk)
                {
                    double g = Ground(w[0], w[2], w[1]);
                    if (double.IsNaN(g) || Math.Abs(g - w[1]) > .05)
                    {
                        if (off++ == 0) firstOff = ", the first (" + w[0].ToString("0.00") + ", " + w[1].ToString("0.00") + ", " + w[2].ToString("0.00") + ") over " + g.ToString("0.00");
                        continue;
                    }
                    if (!double.IsNaN(lastY)) highest = Math.Max(highest, g - lastY);
                    lastY = g;
                }
                Check(off == 0, off + " of " + walk.Count + " walked points over nothing" + firstOff);
                Check(highest <= .06, "the highest step " + highest);
                // headroom: over each piece's top, nothing of another piece lower than 2.2 m (but the pieces beside it on its leg)
                int tight = 0;
                string first = "";
                foreach (var p in way)
                    for (int i = 0; i <= 4; i++)
                        for (int j = -1; j <= 1; j++)
                        {
                            double t = i / 4.0, ax = p.X1 - p.X0, az = p.Z1 - p.Z0, run = Math.Sqrt(ax * ax + az * az);
                            double x = p.X0 + ax * t + j * .45 * p.Wide * az / run, z = p.Z0 + az * t - j * .45 * p.Wide * ax / run, y = p.Y0 + (p.Y1 - p.Y0) * t;
                            foreach (var q in way)
                            {
                                if (q.Index == p.Index || !OnPiece(q, x, z, out double top)) continue;
                                double under = top - BE.PieceThick - y;
                                if (under > .3 && under < 2.2) { tight++; if (first == "") first = p.Index + " under " + q.Index + ": " + under.ToString("0.00"); }
                            }
                        }
                Check(tight == 0, tight + " points with less than 2.2 m over them, the first " + first);
                // the loft's face and its ladder: nothing of the way in them below the loft's floor (the landing lies on the face)
                foreach (var p in way)
                    for (int i = 0; i <= 8; i++)
                        for (int j = -1; j <= 1; j++)
                        {
                            double t = i / 8.0, ax = p.X1 - p.X0, az = p.Z1 - p.Z0, run = Math.Sqrt(ax * ax + az * az);
                            double x = p.X0 + ax * t + j * .5 * p.Wide * az / run, z = p.Z0 + az * t - j * .5 * p.Wide * ax / run, y = p.Y0 + (p.Y1 - p.Y0) * t;
                            Check(!(z < BE.LoftFaceZ1 && y > BE.LoftFaceY0 - .05 && y < BE.LoftY - .02), "piece " + p.Index + " into the loft's face at " + x.ToString("0.00") + ", " + z.ToString("0.00") + " (" + y.ToString("0.00") + ")");
                            Check(!(x > BE.LadderX0 && x < BE.LadderX1 && z > BE.LoftFaceZ1 && z < BE.LadderZ1 && y > BE.LadderY0 - 2.2 && y < BE.LoftY + .02), "piece " + p.Index + " at the ladder");
                        }
            });
            Test("Royal vault layout (R929): one way, no forks - P0..P26 from the entry up the vault's middle to the exit (0, 9.6, 207.4), about 217 m and never back along z, every leg named by its own beat and the beats in order; the flat legs never more than 1.5 m off a floor but the scales' spine; the climb and the drop the only steep legs and purely vertical; tiers 0 / 4 / 9.6 / 7.6 / 9.6 (R929: the roof the climb face's top) in a hall x -13..13 and the ramp a walking slope; the thirteen beats A..M with spec v6's keys and labels tile the way in order; CP0..CP7 on their floors and in their beats, their numbers rising along the way, CP1's box inside the rest pair; every route point, floor and the whole climb face inside a beat; the floors end to end from the forecourt to the exit and the kill volumes under them", () => {
                double[] x = R.RouteX, y = R.RouteY, z = R.RouteZ;
                int n = z.Length;
                Check(n == 27 && x.Length == n && y.Length == n && R.RouteLeg.Length == n - 1, "P0..P26 and a beat for each of the 26 legs");
                // Spec v6 1, point by point: the forecourt, the east coin lane on the rows' tops (P3..P9), J1, the bridge's coins through
                // their centres (P12..P14), the landing, the climb (P16-P17), the walk and 0.6 m past its edge, the drop (P18-P19), the
                // terrace, the scales' spine (P20-P21), the mint landing, the ramp, the doorway at x 0, the board on file e's middle (x
                // 0.75, off the tiles' seam at x 0), the exit.
                double[] sx = { 0, 0, 3.2, 3.2, 3.2, 3.2, 3.2, 3.2, 3.2, 3.2, 3.2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, .75, 0 };
                double[] sy = { 0, 0, 0, .5, 1, 1.5, 2, 2.5, 3, 3.5, 4, 4, 4, 4, 4, 4, 4, 9.6, 9.6, 7.6, 7.6, 7.6, 7.6, 9.6, 9.6, 9.6, 9.6 };
                double[] sz = { 0, 9, 17.6, 21.55, 27.65, 33.45, 40.45, 47.3, 52.575, 57.7, 61.25, 66.65, 71.45, 80.75, 90.05, 94.85, 100.45, 100.45, 124.6, 124.6,
                                132, 154.9, 160.9, 169.9, 178.9, 191.4, 207.4 };
                for (int i = 0; i < n; i++)
                    Check(Math.Abs(x[i] - sx[i]) < 1e-9 && Math.Abs(y[i] - sy[i]) < 1e-9 && Math.Abs(z[i] - sz[i]) < 1e-9, "P" + i + " as the spec's: " + x[i] + ", " + y[i] + ", " + z[i]);
                for (int k = 1; k <= R.TowerCount; k++)
                    Check(x[2 + k] == R.TowerLaneX && Math.Abs(y[2 + k] - R.TowerTop(k)) < 1e-9 && Math.Abs(z[2 + k] - R.TowerZ(k)) < 1e-9, "P" + (2 + k) + " on row " + k + "'s top");
                for (int i = 0; i < R.BridgeCoinCount; i++)
                    Check(x[12 + i] == R.BridgeCoinX && y[12 + i] == R.Gallery && Math.Abs(z[12 + i] - R.BridgeCoinZ(i)) < 1e-9, "P" + (12 + i) + " on bridge coin " + (i + 1) + "'s centre");
                Check(x[0] == 0 && y[0] == 0 && z[0] == 0 && x[n - 1] == R.ExitX && y[n - 1] == R.ExitY && z[n - 1] == R.ExitZ && x[n - 2] == R.BoardSquareX(5) && z[16] == R.ClimbStandZ && z[24] == R.DoorZ,
                      "P0 at the entry, P26 at the exit; the climb's leg at the face's foot, the doorway's point in the wall's middle, the board's on file e");
                Check(R.ExitX == 0 && R.ExitY == R.Finale && R.ExitY == 9.6 && Math.Abs(R.ExitZ - 207.4) < 1e-9 && Math.Abs(R.ExitZ - R.ArchZ1 - 4) < 1e-9 && Math.Abs(R.ArchZ0 - 202.8) < 1e-9 && Math.Abs(R.ArchZ1 - 203.4) < 1e-9 && R.ArchZ0 > R.RunoutZ0 && R.ArchLintelY0 - R.Finale == 6
                      && R.RunoutHalf == R.EntryHalf && R.ArchPierX1 > R.RunoutHalf && R.RunoutWallTop == R.Finale + 7.5 && R.ArchLintelY1 == R.RunoutWallTop,
                      "the exit (0, 9.6, 207.4): R690's level runout, the arch's 12 x 6 m opening at z 202.8..203.4, then 4 m of level floor as wide as the entry under the Late corridor's lid");
                Check(R.Ground == 0 && R.Gallery == 4 && R.Roof == 9.6 && R.Roof == R.FaceTop && R.Terrace == 7.6 && R.Roof - R.Terrace == 2 && R.Finale == 9.6 && R.Finale - R.Terrace == 2,
                      "tiers 0 / 4 / 9.6 / 7.6 / 9.6 (R929: the roof the climb face's top, the walk's drop and the ramp's rise 2 m each)");
                Check(R.HallX0 == -13 && R.HallX1 == 13 && R.SouthWallZ1 == .6 && Math.Abs(R.NorthWallZ0 - 160.9) < 1e-9 && R.MintHallHalf == 8 && R.CorridorHalf == 6 && R.EntryHalf == 6 && R.MintHallHalf < R.HallX1
                      && R.MintHallTop == R.Finale + 8 && R.MintHallTop > R.Finale + R.DoorCentreAbove + R.DoorOpeningRadius && R.StartX == 0 && R.StartZ > R.ForecourtZ0 && R.StartZ < R.CheckpointZ[0],
                      "the hall x -13..13 to its north wall at z 160.9, the mint hall's mouth |x| <= 8 and the corridor's half 6 beyond; the start inside the entry");
                Check(R.RampDegrees < 19.5 && Math.Abs(R.RampDegrees - 12.53) < .01 && Math.Abs(R.RampWalk - 9.220) < .002 && R.RampX0 >= -R.MintHallHalf && R.RampX1 <= R.MintHallHalf,
                      "the coin chute ramp: a 12.53 deg walking slope from the terrace's tier to the finale's, 9.22 m along it (R1003: 9 m, the balcony 3 m deeper)");
                // The legs: direction, beats (each leg named by its own beat, the beats never going back), the two steep ones (the
                // ramp's 9.5 deg is a walking slope).
                int[] legs = { 0, 0, 1, 1, 1, 1, 1, 1, 1, 1, 2, 3, 3, 3, 3, 4, 4, 5, 6, 6, 7, 8, 9, 10, 11, 12 };
                double length = 0;
                int steep = 0;
                for (int i = 1; i < n; i++)
                {
                    double dx = x[i] - x[i - 1], dy = y[i] - y[i - 1], dz = z[i] - z[i - 1], flat = Math.Sqrt(dx * dx + dz * dz);
                    int leg = R.RouteLeg[i - 1];
                    length += Math.Sqrt(dx * dx + dy * dy + dz * dz);
                    Check(dz >= 0, "never back along z at P" + i);
                    Check(leg == legs[i - 1] && (i == 1 || leg >= R.RouteLeg[i - 2]), "leg P" + (i - 1) + "-P" + i + " as the spec labels it, the beats in order: " + R.BeatName[leg]);
                    Check(leg == R.BeatAt(x[i - 1], y[i - 1], z[i - 1]) || leg == R.BeatAt(x[i], y[i], z[i])
                          || leg == R.BeatAt((x[i - 1] + x[i]) / 2, (y[i - 1] + y[i]) / 2, (z[i - 1] + z[i]) / 2), "leg P" + (i - 1) + "-P" + i + " in its beat " + R.BeatName[leg]);
                    if (Math.Abs(dy) > R.TowerStep + 1e-9 && Math.Atan2(Math.Abs(dy), flat) * 180 / Math.PI > 19.5)
                    {
                        steep++;
                        Check(dx == 0 && dz == 0, "a steep leg is purely vertical: P" + (i - 1) + "-P" + i);
                        Check(i == 17 ? leg == R.BeatClimb && dy == R.FaceTop - R.FaceFoot && z[i] == R.ClimbStandZ : i == 19 && leg == R.BeatTerrace && dy == R.Terrace - R.Roof && z[i] > R.RoofZ1,
                              "the steep legs: the climb up the face (P16-P17) and the drop onto the terrace past the walk's edge (P18-P19): P" + (i - 1) + "-P" + i);
                    }
                }
                Check(steep == 2 && Math.Abs(length - 216.9) <= .5 && Math.Abs(length - R.RouteLength) < 1e-9, "two steep legs, about 217 m (R929: the climb 1.6 m longer): " + length);
                for (int b = 0; b < R.BeatName.Length; b++) Check(Array.IndexOf(R.RouteLeg, b) >= 0, "a leg in every beat: " + R.BeatName[b]);
                // Every flat leg sampled every 1 cm: off a floor (no top within 0.55 m of the route's height) for at most 1.5 m at a time
                // but the scales' spine (RouteChasmLeg, P20-P21, between the pans' columns, over nothing from the terrace's edge to the
                // mint landing's); the widest such stretch elsewhere is the coins' 0.85 m.
                double widest = 0, spine = 0;
                for (int i = 1; i < n; i++)
                {
                    double dx = x[i] - x[i - 1], dy = y[i] - y[i - 1], dz = z[i] - z[i - 1], flat = Math.Sqrt(dx * dx + dz * dz), off = 0;
                    if (flat < 1e-9) continue;
                    for (int k = 0; k <= (int)Math.Ceiling(flat / .01); k++)
                    {
                        double f = Math.Min(1, k * .01 / flat);
                        if (VaultOnFloor(x[i - 1] + dx * f, y[i - 1] + dy * f, z[i - 1] + dz * f, .55)) off = 0;
                        else if (k > 0)
                        {
                            off += .01;
                            if (i - 1 == R.RouteChasmLeg) spine = Math.Max(spine, off);
                            else widest = Math.Max(widest, off);
                        }
                    }
                }
                Check(widest <= 1.5 && Math.Abs(widest - .85) <= .02, "no flat leg but the spine more than 1.5 m off a floor; the widest gap " + widest + " m");
                Check(Math.Abs(spine - (R.ChasmZ1 - R.ChasmZ0)) <= .02 && R.RouteChasmLeg == 20 && R.RouteZ[R.RouteChasmLeg] == R.ChasmZ0 && R.RouteZ[R.RouteChasmLeg + 1] == R.ChasmZ1 && R.RouteLeg[R.RouteChasmLeg] == R.BeatScales
                      && Math.Abs(R.RouteX[R.RouteChasmLeg]) < R.ScalePanX - R.ScalePanRadius,
                      "the spine over the chasm between the pans' columns, " + spine + " m from the terrace's edge to the mint landing's");
                // Checkpoints: on their floors at their tiers and in their beats, their numbers rising along the one way; a box of 0
                // covers the floor the checkpoint stands on (CheckpointFloor*), CP1's box (v5 B-G2) lies inside the rest pair's tops, in
                // their 3.91 m neck.
                int[] beatOf = { R.BeatForecourt, R.BeatCoins, R.BeatJ1, R.BeatClimb, R.BeatRoof, R.BeatTerrace, R.BeatMintLanding, R.BeatBalcony };
                double[] cpy = { 0, 2, 4, 4, 9.6, 7.6, 7.6, 9.6 }, cpz = { 9, 40.45, 63.65, 97.5, 102, 128, 157.9, 174.15 };
                int cps = R.CheckpointX.Length;
                Check(cps == 8 && R.CheckpointY.Length == cps && R.CheckpointZ.Length == cps && R.CheckpointBoxX.Length == cps && R.CheckpointBoxZ.Length == cps && R.CheckpointFloorX0.Length == cps
                      && R.CheckpointFloorX1.Length == cps && R.CheckpointFloorZ0.Length == cps && R.CheckpointFloorZ1.Length == cps && R.CheckpointBoxTall == 3, "CP0..CP7");
                double lastAlong = -1;
                for (int c = 0; c < cps; c++)
                {
                    double cx = R.CheckpointX[c], cy = R.CheckpointY[c], cz = R.CheckpointZ[c], hx = R.CheckpointBoxX[c] / 2, hz = R.CheckpointBoxZ[c] / 2, along = R.RouteAlong(cx, cy, cz);
                    Check(cx == 0 && cy == cpy[c] && Math.Abs(cz - cpz[c]) < 1e-9, "CP" + c + " where spec v6 1 puts it: (" + cx + ", " + cy + ", " + cz + ")");
                    Check(R.BeatAt(cx, cy, cz) == beatOf[c] && R.BeatAt(cx, cy + 1, cz) == beatOf[c], "CP" + c + " in its beat " + R.BeatName[beatOf[c]]);
                    Check(VaultOnFloor(cx, cy, cz, 1e-9), "CP" + c + " stands on its floor at y " + cy);
                    Check(along > lastAlong + 5 && (c == 0 || cz > R.CheckpointZ[c - 1] && beatOf[c] > beatOf[c - 1]), "CP" + c + " comes after the one before along the way: " + along + " m");
                    lastAlong = along;
                    if (c == 1)
                    {
                        double rest = R.TowerDiameter(R.TowerRest) / 2;
                        Check(Math.Abs(cz - R.TowerZ(R.TowerRest)) < 1e-9 && cy == R.TowerTop(R.TowerRest) && hx == 2 * R.TowerLaneX && R.CheckpointBoxZ[1] == 3.9
                              && R.CheckpointBoxZ[1] < 2 * Math.Sqrt(rest * rest - R.TowerLaneX * R.TowerLaneX), "CP1's box centred on the rest pair, 3.9 m deep, inside the neck");
                        for (int q = 0; q < 9; q++)
                        {
                            double qx = cx + hx * (q % 3 - 1), qz = cz + hz * (q / 3 - 1);
                            Check(VaultOnCoin(qx, qz) == R.TowerRest, "CP1's box inside the rest pair's tops at (" + qx + ", " + qz + ")");
                        }
                        continue;
                    }
                    double fx0 = R.CheckpointFloorX0[c], fx1 = R.CheckpointFloorX1[c], fz0 = R.CheckpointFloorZ0[c], fz1 = R.CheckpointFloorZ1[c];
                    Check(hx == 0 && hz == 0 && cx > fx0 + .9 && cx < fx1 - .9 && cz > fz0 + .9 && cz < fz1 - .9, "CP" + c + "'s trigger covers its floor, the point well inside it");
                    for (int corner = 0; corner < 4; corner++)
                        Check(VaultOnFloor(corner % 2 == 0 ? fx0 : fx1, cy, corner < 2 ? fz0 : fz1, 1e-9), "CP" + c + "'s floor is floor at its tier to its corners");
                }
                Check(R.CheckpointFloorX0[0] == R.ForecourtX0 && R.CheckpointFloorZ1[0] == R.ForecourtZ1 && R.CheckpointFloorX0[2] == R.J1X0 && R.CheckpointFloorZ1[2] == R.J1Z1 && R.CheckpointFloorX1[3] == R.LandingX1
                      && R.CheckpointFloorZ0[3] == R.LandingZ0 && R.CheckpointFloorX0[4] == R.ApronX0 && R.CheckpointFloorZ1[4] == R.ApronZ1 && R.CheckpointFloorX1[5] == R.TerraceX1 && R.CheckpointFloorZ1[5] == R.TerraceZ1
                      && R.CheckpointFloorX0[6] == R.MintLandingX0 && R.CheckpointFloorZ0[6] == R.MintLandingZ0 && R.CheckpointFloorX1[7] == R.BalconyX1 && R.CheckpointFloorZ1[7] == R.BalconyZ1,
                      "the floors: the forecourt, J1, the climb landing, the roof's apron, the terrace, the mint landing, the balcony");
                // The beats A..M: spec v6 1's keys and HUD labels, boxes across the hall (the mint hall, the corridor) that tile the way.
                string[] names = { "forecourt", "coins", "j1", "bridge", "climb", "roof", "terrace", "scales", "mintlanding", "ramp", "balcony", "board", "runout" };
                string[] labels = { "0 앞뜰", "1 금화 더미와 보석", "쉼터", "2 금화 다리와 망치", "3 서랍장 벽", "3 서랍과 바람", "저울 앞", "4 거대한 저울", "조폐소 마루", "5 금화 비탈길", "5 원형 금고문",
                                    "5 체스 함정판", "6 7랭크 아치" };
                double[] starts = { .6, 18, 60.65, 66.65, 94.85, 100.85, 124, 132, 154.9, 160.9, 169.9, 179.4, 191.4 }, floorY = { 0, 0, 4, 4, 4, 9.6, 7.6, 7.6, 7.6, 7.6, 9.6, 9.6, 9.6 };
                int beats = names.Length;
                Check(beats == 13 && R.BeatName.Length == beats && R.BeatLabel.Length == beats && R.BeatX0.Length == beats && R.BeatY0.Length == beats && R.BeatZ0.Length == beats
                      && R.BeatX1.Length == beats && R.BeatY1.Length == beats && R.BeatZ1.Length == beats && R.BeatForecourt == 0 && R.BeatRunout == beats - 1, "thirteen beats");
                for (int i = 0; i < beats; i++)
                {
                    double half = i <= R.BeatMintLanding ? R.HallX1 : i <= R.BeatBalcony ? R.MintHallHalf : R.CorridorHalf;
                    Check(R.BeatName[i] == names[i] && R.BeatLabel[i] == labels[i] && Array.IndexOf(R.BeatLabel, R.BeatLabel[i]) == i && R.BeatX0[i] < R.BeatX1[i]
                          && R.BeatY0[i] < R.BeatY1[i] && R.BeatZ0[i] < R.BeatZ1[i], "beat " + i + " " + R.BeatName[i] + ": " + R.BeatLabel[i]);
                    Check(Math.Abs(R.BeatZ0[i] - (i == 0 ? 0 : starts[i])) < 1e-9 && R.BeatX0[i] == -half && R.BeatX1[i] == half && R.BeatY0[i] <= floorY[i] - 1 && R.BeatY0[i] >= floorY[i] - 2 && R.BeatY1[i] >= floorY[i] + 4,
                          "beat " + R.BeatName[i] + " from z " + R.BeatZ0[i] + " (the forecourt's with the sill under the entry) across its hall's width, from just under its floor up");
                    if (i + 1 < beats)
                        Check(i == R.BeatClimb ? Math.Abs(R.BeatZ1[i] - R.BeatZ0[i + 1] - .6) < 1e-9 && R.BeatY1[i] == R.FaceTop + .6 : R.BeatZ1[i] == R.BeatZ0[i + 1],
                              "beat " + R.BeatName[i] + " ends where " + R.BeatName[i + 1] + " starts (the climb's takes in the face and 0.6 m past it, up to 0.6 m over its top)");
                }
                Check(R.BeatZ0[0] == 0 && R.BeatZ1[beats - 1] == R.ExitZ, "the beats from the entry to the exit");
                Check(R.BeatAt(0, 30, 0) == -1 && R.BeatAt(R.HallX1 + .01, 0, 30) == -1 && R.BeatAt(0, R.KillY1, 80) == -1 && R.BeatAt(0, R.Terrace, (R.ChasmZ0 + R.ChasmZ1) / 2) == R.BeatScales
                      && R.BeatAt(0, R.Roof + 1, R.FaceZ + .3) == R.BeatRoof && R.BeatAt(0, R.Roof + .3, R.FaceZ + .3) == R.BeatClimb,
                      "outside every beat: -1; the chasm's spine is the scales'; over the face's top a body is the climb's until it stands on the roof");
                for (int i = 0; i < n; i++) Check(R.BeatAt(x[i], y[i], z[i]) >= 0, "P" + i + " in a beat");
                foreach (var f in VaultFloors())
                    for (int corner = 0; corner < 5; corner++)
                    {
                        double fx = corner == 4 ? (f[0] + f[1]) / 2 : corner % 2 == 0 ? f[0] : f[1], fz = corner == 4 ? (f[2] + f[3]) / 2 : corner < 2 ? f[2] : f[3];
                        Check(R.BeatAt(fx, VaultFloorTop(f, fz) + .5, fz) >= 0, "the floor at (" + fx + ", " + VaultFloorTop(f, fz) + ", " + fz + ") inside a beat");
                    }
                foreach (double fx in new[] { R.FaceX0, R.FaceX1 })
                    foreach (double fy in new[] { R.FaceFoot, R.FaceTop })
                        foreach (double fz in new[] { R.ClimbFaceFrontZ - R.ClimbDrawerTravel, R.FaceZ })
                            Check(R.BeatAt(fx, fy, fz) == R.BeatClimb, "the climb face's corner (" + fx + ", " + fy + ", " + fz + ") in the climb beat");
                // Every jump on the way, on its middle line, is within the slowest piece's hop: the coins' eight (0.85 m onto +0.5 m) and
                // the bridge's four seams (0.3 m, level). R928: the scales' three are 3.3 m dive gaps (the user's "점프+슬라이딩"): a
                // jump alone never makes them, a jump and a dive at the king's sprint does even onto the worst step.
                double kingUp = R.KingReach, kingLevel = R.KingLevelReach, kingSprint = R.KingRunSpeed / R.RunSpeed * R.SprintSpeed;
                for (int k = 1; k <= R.TowerCount; k++)
                    Check(R.EdgeGapOffLine(k, 0) <= kingUp && (k == R.TowerCount || R.TowerGapOffLine(k, 0) <= kingUp), "the hops by row " + k + " within the king's " + kingUp + " m onto a step");
                Check(R.BridgeEdgeGap(0) <= kingLevel && R.BridgeSeamGap(0) <= kingLevel && !R.ScaleHopOk(-R.ScaleRiseMax, R.ScaleLedgeGap(0), R.SprintSpeed)
                      && !R.ScaleHopOk(-R.ScaleRiseMax, R.ScaleRowGap(0), R.SprintSpeed) && R.ScaleDiveOk(R.ScaleRiseMax, R.ScaleLedgeGap(0), kingSprint) && R.ScaleDiveOk(R.ScaleRiseMax, R.ScaleRowGap(0), kingSprint),
                      "the bridge's seams within the king's level " + kingLevel + " m; the scales' gaps past a sprint jump alone, within the king's sprint, jump and dive " + R.ScaleDiveReach(R.ScaleRiseMax, kingSprint) + " m onto the worst step");
                // The floors end to end.
                Check(R.ForecourtX0 == R.HallX0 && R.ForecourtX1 == R.HallX1 && R.ForecourtZ0 == R.SouthWallZ1 && R.ForecourtZ1 == 18 && R.TowerFieldZ0 == R.ForecourtZ1 && R.TowerFieldZ1 == R.J1Z0
                      && -R.TowerLaneX - R.TowerTakeoffHalf > R.ForecourtX0 && R.TowerLaneX + R.TowerTakeoffHalf < R.ForecourtX1 && R.EntryReachHalf <= R.HallX1 && R.EntryReachZ1 < R.ForecourtZ1 && R.CarpetHalf < R.EntryHalf
                      && R.CarpetZ1 < R.ForecourtZ1, "the forecourt across the hall's width from the south wall to z 18, the coin take-offs on its north edge");
                Check(R.J1X0 == -8 && R.J1X1 == 8 && R.J1Z0 == 60.65 && R.J1Z1 == 66.65 && -R.TowerLaneX - R.J1LandingHalf >= R.J1X0 && R.TowerLaneX + R.J1LandingHalf <= R.J1X1 && R.BridgeCrossHalf < R.J1X1
                      && R.BridgeZ0 == R.J1Z1 && R.BridgeZ1 == R.LandingZ0 && Math.Abs(R.J1CircleZ - (R.J1Z0 + R.J1Z1) / 2) < 1e-9 && R.J1CircleX == 0 && R.J1CircleDiameter < R.J1Z1 - R.J1Z0,
                      "J1: a slab x -8..8, z 60.65..66.65, the coin landings on its south edge and the bridge's crossing on its north edge");
                Check(R.LandingX0 == -6 && R.LandingX1 == 6 && R.LandingZ0 == 94.85 && R.LandingZ1 == 100.85 && R.BridgeCrossHalf < R.LandingX1 && R.FaceZ == R.LandingZ1 && R.ApronZ0 == R.LandingZ1,
                      "the climb landing x -6..6, z 94.85..100.85, under the climb face");
                Check(R.ApronX0 == -5 && R.ApronX1 == 5 && R.ApronZ1 == 103 && R.RoofWalkX0 == -3 && R.RoofWalkX1 == 3 && R.RoofWalkX == 0 && R.RoofWalkHalf == 3 && R.RoofZ1 == 124 && R.VaultBlockBottom < R.Gallery
                      && R.RoofWalkX0 >= R.ApronX0 && R.RoofWalkX1 <= R.ApronX1, "the roof: the apron x -5..5 to z 103, then the walk x -3..3 to its open north edge at z 124, on the vault block (solid from under the landing's tier)");
                Check(R.TerraceX0 == -9 && R.TerraceX1 == 9 && R.TerraceZ0 == R.RoofZ1 && R.TerraceZ1 == 132 && R.Roof - R.Terrace == 2 && R.LandingImpact(R.Roof - R.Terrace) < R.LandingKnockdown
                      && R.RoofZ1 + R.SprintSpeed * R.FallSeconds(R.Roof - R.Terrace) + 2 < R.TerraceZ1 && R.RoofWalkX0 > R.TerraceX0 && R.RoofWalkX1 < R.TerraceX1,
                      "the terrace x -9..9, z 124..132: the walk's 2 m drop onto it lands on the feet (" + R.LandingImpact(R.Roof - R.Terrace) + " of 9), a sprinter " + R.SprintSpeed * R.FallSeconds(R.Roof - R.Terrace) + " m past the edge");
                Check(R.ChasmZ0 == R.TerraceZ1 && Math.Abs(R.ChasmZ1 - 154.9) < 1e-9 && R.MintLandingZ0 == R.ChasmZ1 && R.MintLandingX0 == -9 && R.MintLandingX1 == 9 && R.MintLandingZ1 == R.NorthWallZ0
                      && R.ScalePanX + R.ScaleLipHalf < R.TerraceX1 && R.ScalePanX + R.ScaleLipHalf < R.MintLandingX1 && R.MintLandingX1 > R.MintHallHalf,
                      "the chasm z 132..154.9 (R928: the 3.3 m dive gaps) between the terrace and the mint landing (x -9..9 to the hall's north wall), the launch lips on both edges");
                Check(R.RampX0 == -4 && R.RampX1 == 4 && R.RampZ0 == R.MintLandingZ1 && Math.Abs(R.RampZ1 - 169.9) < 1e-9 && R.BalconyZ0 == R.RampZ1 && R.BalconyX0 == -R.MintHallHalf && R.BalconyX1 == R.MintHallHalf
                      && R.BalconyZ1 == R.DoorWallZ0 && Math.Abs(R.DoorWallZ0 - 178.4) < 1e-9 && Math.Abs(R.DoorWallZ1 - 179.4) < 1e-9 && R.DoorWallZ1 == R.BoardZ0 && Math.Abs(R.BoardZ1 - 191.4) < 1e-9 && R.BoardZ1 == R.RunoutZ0 && R.BoardX1 == R.CorridorHalf
                      && R.RunoutHalf == R.CorridorHalf, "the mint end to end: the ramp x -4..4 from the north wall's mouth up to the balcony (x -8..8, z 169.9..178.4, R1003), the door wall to 179.4, the board to 191.4, the runout");
                Check(R.KillZ0 == R.SouthWallZ1 && R.KillZ1 == R.BoardZ0 && R.KillY0 == -10 && R.KillY1 == -4 && R.KillY1 < R.Ground && R.BoardKillY0 == R.KillY0 && R.BoardKillY1 == R.Finale - 4 && Math.Abs(R.BoardKillY1 - 5.6) < 1e-12
                      && R.FallFloorY > R.KillY0 && R.FallFloorY < R.DressingTop
                      && R.BoardKillY1 < R.Finale - R.BoardTile && R.CatchY0 < R.PitBottom && R.PitBottom < R.KillY0 && R.TowerBottom == R.KillY1 && R.KillRespawnSeconds == 1.5,
                      "the kill volumes: the pit's (y -10..-4) under the hall and on under the mint hall to the board; the board's own (y -10..5.6) under its tiles, below a tile hanging open; the fall floor inside them; the catch far below"); });
            Test("Royal vault route (R928): RouteAlong is ProgressPath.Along in double; the walking lines of the one way - both coin lanes, the bridge either side of its middle line, every file of the climb face, both edges of the roof's walk, the terrace and the scales by either column of pans, the ramp's lanes, the doorway's sides and the board's outer files - project onto the progress path in z order", () => {
                double walked = 0;
                for (int i = 0; i < R.RouteX.Length; i++)
                {
                    if (i > 0) walked += Math.Sqrt(Math.Pow(R.RouteX[i] - R.RouteX[i - 1], 2) + Math.Pow(R.RouteY[i] - R.RouteY[i - 1], 2) + Math.Pow(R.RouteZ[i] - R.RouteZ[i - 1], 2));
                    Check(Math.Abs(R.RouteAlong(R.RouteX[i], R.RouteY[i], R.RouteZ[i]) - walked) < 1e-6, "P" + i + " lies " + walked + " m along the route");
                }
                Check(Math.Abs(walked - R.RouteLength) < 1e-9 && Math.Abs(R.RouteAlong(4, R.Gallery, 80) - R.RouteAlong(R.BridgeCoinX, R.Gallery, 80)) < 1e-9
                      && R.RouteAlong(R.BridgeCoinX, R.Gallery, 80, out int bridgeLeg) > 0 && bridgeLeg == 12 && R.RouteLeg[bridgeLeg] == R.BeatBridge, "a point beside the bridge's middle line projects onto its foot on the bridge's leg");
                double lane = R.TowerLaneX, g = R.Gallery, roof = R.Roof, ter = R.Terrace, fin = R.Finale, stand = R.ClimbStandZ, pan = R.ScalePanX;
                var lines = new Dictionary<string, List<double[]>>();
                foreach (double side in new[] { -1.0, 1.0 })
                {
                    string name = side < 0 ? " west" : " east";
                    lines.Add("the coins' lane" + name, VaultLine(.25, VP(0, 0, 9), VP(side * lane, 0, 17.6), VP(side * lane, .5, R.TowerZ(1)), VP(side * lane, 1, R.TowerZ(2)), VP(side * lane, 1.5, R.TowerZ(3)),
                                                                  VP(side * lane, 2, R.TowerZ(4)), VP(side * lane, 2.5, R.TowerZ(5)), VP(side * lane, 3, R.TowerZ(6)), VP(side * lane, 3.5, R.TowerZ(7)),
                                                                  VP(side * lane, 4, R.J1Z0 + .6), VP(side * 2, 4, R.J1Z1)));
                    lines.Add("the bridge" + name, VaultLine(.25, VP(side * 2, g, R.BridgeZ0), VP(side * 4, g, R.BridgeCoinZ(0)), VP(side * 2, g, R.BridgeSeamZ(0)), VP(side * 4, g, R.BridgeCoinZ(1)),
                                                             VP(side * 2, g, R.BridgeSeamZ(1)), VP(side * 4, g, R.BridgeCoinZ(2)), VP(side * 2, g, R.BridgeZ1), VP(side * 5.5, g, R.LandingZ0 + 1)));
                    lines.Add("the roof's edge" + name, VaultLine(.25, VP(side * 4.5, roof, R.FaceZ + .3), VP(side * 4.5, roof, R.ApronZ1 - .3), VP(side * 2.7, roof, R.GauntletZ0), VP(side * 2.7, roof, R.RoofZ1),
                                                                  VP(side * 2.7, ter, R.RoofZ1 + 1.2), VP(side * pan, ter, R.ChasmZ0)));
                    lines.Add("the scales' column" + name, VaultLine(.25, VP(side * 8, ter, R.TerraceZ0 + 1), VP(side * (pan + 1.5), ter, R.ChasmZ0), VP(side * (pan + 3), ter, R.ScaleSouthZ), VP(side * (pan - 3), ter, R.ScalePostZ),
                                                                     VP(side * (pan + 3), ter, R.ScaleNorthZ), VP(side * (pan - 1.5), ter, R.ChasmZ1), VP(side * 8, ter, R.MintLandingZ1 - 1), VP(side * 3.5, ter, R.RampZ0)));
                    lines.Add("the finale" + name, VaultLine(.25, VP(side * 7, fin, R.BalconyZ0 + .5), VP(side * 1.8, fin, R.DoorWallZ0), VP(side * 1.8, fin, R.DoorWallZ1), VP(side * 5.25, fin, R.BoardZ0 + 1),
                                                             VP(side * 5.25, fin, R.BoardZ1), VP(side * 5.5, fin, R.ArchZ0), VP(0, fin, R.ExitZ)));
                }
                for (int k = 0; k < R.ClimbFiles; k++)
                    lines.Add("the climb's file " + k, VaultLine(.25, VP(0, g, R.LandingZ0), VP(R.ClimbFileX(k), g, stand), VP(R.ClimbFileX(k), roof, stand), VP(R.ClimbFileX(k), roof, R.FaceZ + .5), VP(0, roof, R.GauntletZ0)));
                for (int l = 0; l < R.RampRollLaneX.Length; l++)
                    lines.Add("the ramp's lane " + l, VaultLine(.25, VP(R.RampRollLaneX[l], ter, R.RampZ0 - 1), VP(R.RampRollLaneX[l], ter, R.RampZ0), VP(R.RampRollLaneX[l], fin, R.RampZ1),
                                                                VP(R.RampRollLaneX[l], fin, R.BalconyZ1 - .5)));
                // Sorted by z, no point lies behind (by more than 1 um) one nearer the entry; points at one z (a climber on the face,
                // the drop) are not ordered among themselves.
                foreach (var line in lines)
                {
                    var points = line.Value.OrderBy(p => p[2]).ToList();
                    double before = double.MinValue, group = double.MinValue, groupZ = double.NaN;
                    foreach (var p in points)
                    {
                        double at = R.RouteAlong(p[0], p[1], p[2]);
                        if (double.IsNaN(groupZ) || p[2] > groupZ + 1e-9)
                        {
                            before = Math.Max(before, group);
                            group = at;
                            groupZ = p[2];
                        }
                        else group = Math.Max(group, at);
                        Check(at >= before - 1e-6, line.Key + ": (" + p[0] + ", " + p[1] + ", " + p[2] + ") projects " + at + " m along the route, behind " + before + " m of a point nearer the entry");
                    }
                } });
            Test("Royal vault coins (R928): two lanes at x -+3.2 of seven rows 0.85 m apart edge to edge on the lane line, half a metre up a row to J1 (the piston rows at their middle), spec v6's diameters - v5's x 1.5 - shrinking either side of the 7.5 m rest pair, the rows' centres where the spec lists them; the king's 1.15 m reach onto +0.5 m covers the forecourt's take-off openings (1.2 m either side of a lane's line) and J1's landing openings (1.05 m) to their ends (0.05 m more would not); within 0.75 m of the lane line every hop is in the king's reach; no row can be skipped, even at a sprint", () => {
                double gap = R.TowerGap, edge = R.TowerFieldZ0;
                double[] spec = { 5.4, 5.1, 4.8, 7.5, 4.5, 4.35, 4.2 }, v5 = { 3.6, 3.4, 3.2, 5.0, 3.0, 2.9, 2.8 }, centre = { 21.55, 27.65, 33.45, 40.45, 47.3, 52.575, 57.7 };
                Check(R.TowerCount == 7 && R.TowerRest == 4 && gap == .85 && R.TowerStep == .5 && R.TowerLaneX == 3.2 && R.TowerFieldZ0 == R.ForecourtZ1 && R.TowerFieldZ1 == R.J1Z0
                      && R.TowerDiameters.Length == R.TowerCount && R.TowerBottom == R.KillY1, "seven rows (the rest the fourth) from the forecourt's edge to J1's, standing up from the kill volume's top");
                for (int k = 1; k <= R.TowerCount; k++)
                {
                    double d = R.TowerDiameter(k), zc = R.TowerZ(k);
                    Check(d == spec[k - 1] && Math.Abs(d - 1.5 * v5[k - 1]) < 1e-9 && Math.Abs(zc - centre[k - 1]) < 1e-9 && Math.Abs(R.TowerFarZ(k) - zc - d / 2) < 1e-12,
                          "row " + k + ": Ø" + d + " (v5's x 1.5), z " + (zc - d / 2) + ".." + (zc + d / 2));
                    Check(Math.Abs(zc - d / 2 - edge - gap) < 1e-9 && Math.Abs(R.TowerTop(k) - .5 * k) < 1e-12 && R.TowerLaneX + d / 2 < R.HallX1 - 1, "row " + k + ": 0.85 m past the last edge, 0.5 m up, inside the hall");
                    if (k < R.TowerCount) Check(Math.Abs(R.TowerGapOffLine(k, 0) - gap) < 1e-9, "row " + k + " to the next on the lane line: the gap");
                    edge = zc + d / 2;
                }
                Check(Math.Abs(R.TowerFieldZ1 - edge - gap) < 1e-9 && Math.Abs(R.TowerTop(R.TowerCount + 1) - R.Gallery) < 1e-12 && R.TowerFarZ(0) == R.TowerFieldZ0,
                      "row 7 to J1: 0.85 m, and J1 the eighth step at 4 m");
                Check(Math.Abs(R.EdgeGapOffLine(1, 0) - gap) < 1e-12 && Math.Abs(R.EdgeGapOffLine(R.TowerCount, 0) - gap) < 1e-12 && Math.Abs(R.EdgeGapOffLine(1, .7) - (gap + R.TowerDiameter(1) / 2 - Math.Sqrt(R.TowerDiameter(1) * R.TowerDiameter(1) / 4 - .49))) < 1e-12,
                      "an edge to its stack on the lane line: the gap; off it, the round top's edge falls back");
                Check(spec[0] > spec[1] && spec[1] > spec[2] && spec[4] > spec[5] && spec[5] > spec[6] && R.TowerDiameter(R.TowerRest) == 7.5, "the stacks shrink towards the rest and towards J1");
                double rest = R.TowerDiameter(R.TowerRest) / 2;
                Check(Math.Abs(2 * rest - 2 * R.TowerLaneX - 1.1) < 1e-9 && Math.Abs(2 * Math.Sqrt(rest * rest - R.TowerLaneX * R.TowerLaneX) - 3.910) < .005, "the rest pair (two Ø7.5 stacks 6.4 m apart) overlaps 1.1 m, a 3.91 m neck at x 0");
                // The hop stepped through (4.9 m/s up, gravity x1.4 rising, x1.61 falling) until the feet are down on +0.5 m.
                double air = R.JumpAirSeconds(R.TowerStep), hy = 0, vy = 4.9, s = 0, highest = 0;
                while (vy > 0 || hy > R.TowerStep) { vy -= 9.81 * 1.4 * (vy < 0 ? 1.15 : 1.0) * 1e-5; hy += vy * 1e-5; s += 1e-5; highest = Math.Max(highest, hy); }
                Check(Math.Abs(air - .574) <= .002 && Math.Abs(s - air) < 1e-3 && Math.Abs(highest - R.JumpApex) < 1e-3, "0.574 s in the air onto +0.5 m, the feet up to " + highest + " m");
                for (int j = 0; j <= 60; j++) Check(Math.Abs(R.JumpFeet(j * .01, 4.9) - (j * .01 < 4.9 / (9.81 * 1.4) ? 4.9 * j * .01 - 9.81 * 1.4 * j * j * 1e-4 / 2
                                                                                        : R.JumpApex - 9.81 * 1.61 * Math.Pow(j * .01 - 4.9 / (9.81 * 1.4), 2) / 2)) < 1e-9, "JumpFeet: the feet's flight");
                // The king (ChessPieces: Move 0.8) at a run.
                double king = R.KingReach;
                Check(Math.Abs(R.KingRunSpeed - 2.0) < 1e-6 && Math.Abs(king - 1.149) <= .001 && Math.Abs(R.KingLevelReach - 1.379) <= .001 && Math.Abs(R.KingLevelReach - R.KingRunSpeed * R.JumpAirSeconds(0)) < 1e-12,
                      "the king's run carries 1.15 m onto +0.5 m and 1.38 m onto a level top: " + king + ", " + R.KingLevelReach);
                for (int j = 1; j <= 20; j++)
                    Check(R.EdgeGapOffLine(1, j * .05) > R.EdgeGapOffLine(1, (j - 1) * .05) && R.EdgeGapOffLine(R.TowerCount, j * .05) > R.EdgeGapOffLine(R.TowerCount, (j - 1) * .05)
                          && R.TowerGapOffLine(3, j * .05) > R.TowerGapOffLine(3, (j - 1) * .05), "round tops: the gaps widen off the line");
                for (int j = 0; j <= 100; j++)
                    Check(R.EdgeGapOffLine(1, R.TowerTakeoffHalf * j / 100) <= king && R.EdgeGapOffLine(R.TowerCount, R.J1LandingHalf * j / 100) <= king,
                          "the king takes off onto row 1 anywhere in the forecourt's opening and lands on J1 anywhere in its own: " + j + " %");
                Check(R.TowerTakeoffHalf == 1.2 && R.J1LandingHalf == 1.05 && R.EdgeGapOffLine(1, R.TowerTakeoffHalf + .05) > king && R.EdgeGapOffLine(R.TowerCount, R.J1LandingHalf + .05) > king,
                      "the openings as wide as the king allows in 0.05 m steps: 1.2 m (1.25 would ask " + R.EdgeGapOffLine(1, 1.25) + " m) and 1.05 m (1.1 would ask " + R.EdgeGapOffLine(R.TowerCount, 1.1) + " m)");
                for (int k = 1; k < R.TowerCount; k++) Check(R.TowerGapOffLine(k, .75) <= king, "row " + k + " to row " + (k + 1) + " within the king's reach 0.75 m off the line: " + R.TowerGapOffLine(k, .75));
                // No skipping: the feet never rise two steps, and even a flat jump at a sprint falls far short of the row after next.
                double sprint = R.SprintSpeed * R.JumpAirSeconds(0);
                Check(R.JumpApex < 2 * R.TowerStep - .1, "a jump lifts the feet " + R.JumpApex + " m, short of the 1 m of two steps");
                for (int k = 1; k <= R.TowerCount; k++)
                    Check(2 * gap + R.TowerDiameter(k) > sprint + 1, "skipping row " + k + " is " + (2 * gap + R.TowerDiameter(k)) + " m, a sprint's jump " + sprint + " m"); });
            Test("Royal vault pistons (R927): rows 5..7 of both lanes ride pistons 0.35 m either way on a 4 s cycle, a row 1 s ahead of the one before and the east lane 2 s ahead of the west, climbing at most 0.55 m/s; rows 1..3, the rest pair and J1 stay put; a hop between fixed tops always works, one off or onto a piston row while its rise at the landing, net of the take-off stack's climb, is 0.45 m or less - true to a 0.1 ms flight - in one window a cycle, 44 to 56 % of the time at a run and a sprint; the rings and J1's edge lamps true to the hop at a run, warned in its window's last 0.5 s", () => {
                Check(R.TowerPistonFirst == 5 && R.TowerPistonAmp == .35 && R.TowerPistonPeriod == 4 && R.TowerPistonRowStep == 1 && R.TowerPistonEastShift == 2 && R.TowerHopRise == .45
                      && R.TowerHopWarnSeconds == .5 && R.SideWest == -1 && R.SideEast == 1 && R.TowerPistonCapTall == 1 && R.TowerPistonCapTall > 2 * R.TowerPistonAmp, "spec v5 3.1's numbers; a top part taller than the stroke");
                for (int k = 0; k <= R.TowerCount + 1; k++) Check(R.TowerMoves(k) == (k >= 5 && k <= 7), "row " + k + (R.TowerMoves(k) ? " rides a piston" : " stays put"));
                for (int k = 5; k <= 7; k++)
                    for (int side = -1; side <= 1; side += 2) Check(Math.Abs(R.TowerPistonPhase(k, side) - ((k - 5) + (side > 0 ? 2 : 0))) < 1e-12, "row " + k + " lane " + side + "'s phase");
                string shares = "";
                foreach (double origin in VaultClocks)
                {
                    double peak = 0;
                    for (int j = 1; j <= 8000; j++)
                    {
                        double t = origin + j * .001;
                        for (int k = 0; k <= R.TowerCount + 1; k++)
                            for (int side = -1; side <= 1; side += 2)
                            {
                                double top = R.TowerTop(k, side, t);
                                if (!R.TowerMoves(k))
                                {
                                    Check(top == R.TowerTop(k) && R.TowerClimb(k, side, t) == 0, "a fixed top stays put");
                                    continue;
                                }
                                Check(Math.Abs(top - R.TowerTop(k)) <= R.TowerPistonAmp + 1e-12
                                      && Math.Abs(top - R.TowerTop(k) - (R.TowerTop(5, -1, t + R.TowerPistonPhase(k, side)) - R.TowerTop(5))) < 1e-6, "row " + k + " on lane " + side + " is row 5's west stack its phase sooner");
                                if (origin == 0)
                                {
                                    double rate = (top - R.TowerTop(k, side, t - .001)) / .001;
                                    Check(Math.Abs(rate - R.TowerClimb(k, side, t - .0005)) < 1e-4, "TowerClimb is the top's speed at " + t);
                                    peak = Math.Max(peak, Math.Abs(rate));
                                }
                            }
                    }
                    if (origin == 0) Check(peak <= .55 && peak > .54, "a top climbs at most 0.55 m/s: " + peak);
                    for (int k = 0; k <= R.TowerCount; k++)
                        for (int side = -1; side <= 1; side += 2)
                            foreach (double v in new[] { R.RunSpeed, R.SprintSpeed })
                            {
                                int kk = k, sd = side;
                                double vv = v;
                                if (!R.TowerMoves(k) && !R.TowerMoves(k + 1))
                                {
                                    for (int j = 0; j < 100; j++) Check(R.TowerHopOk(k, side, origin + j * .0437, v), "a hop between fixed tops always works");
                                    continue;
                                }
                                var runs = VaultRuns(t => R.TowerHopOk(kk, sd, t, vv), origin, R.TowerPistonPeriod, .005);
                                double share = runs.Sum() / R.TowerPistonPeriod;
                                Check(runs.Count == 1 && share >= .44 && share <= .56 && runs[0] > 2 * R.TowerHopWarnSeconds,
                                      "the hop " + k + "->" + (k + 1) + " on lane " + side + " at " + v + " m/s: one window a cycle, " + share + " of the time");
                                if (origin == 0 && side == R.SideEast) shares += " " + k + "->" + (k + 1) + " at " + v + ": " + (100 * share).ToString("F0") + " %;";
                            }
                    // TowerHopNeed against a 0.1 ms flight: the hips on from the take-off edge at a run, the feet from the take-off top
                    // with the stack's climb added (when it rises), down onto the next top as it then stands from when the hips are
                    // over it; the rise there net of the climb's extra apex.
                    for (int j = 0; j < 300; j++)
                    {
                        double t = origin + j * .0131;
                        int side = j % 2 == 0 ? R.SideEast : R.SideWest;
                        for (int k = R.TowerRest; k <= R.TowerCount; k++)
                        {
                            double h0 = R.TowerTop(k, side, t), up = 4.9 + Math.Max(0, R.TowerClimb(k, side, t)), boost = up * up / (2 * 9.81 * 1.4) - R.JumpApex;
                            double over = (R.TowerGap + R.BodyHalf) / R.RunSpeed, need = R.TowerHopNeed(k, side, t, R.RunSpeed), fy = 0, fv = up, s = 0, rise = double.NaN;
                            bool sideHit = false;
                            while (s < 2)
                            {
                                fv -= 9.81 * 1.4 * (fv < 0 ? 1.15 : 1) * 1e-4;
                                fy += fv * 1e-4;
                                s += 1e-4;
                                if (s < over) continue;
                                double next = R.TowerTop(k + 1, side, t + s) - h0;
                                if (fy <= next)
                                {
                                    sideHit = s < over + 2e-4;
                                    rise = next - boost;
                                    break;
                                }
                            }
                            Check(sideHit ? need > R.TowerHopRise : Math.Abs(need - rise) < .005, "the hop " + k + "->" + (k + 1) + " at " + t + ": TowerHopNeed " + need + ", the flight " + rise);
                            Check(boost >= 0 && boost <= .21 && (R.TowerClimb(k, side, t) > 0 || boost == 0), "the climb's extra apex: " + boost);
                        }
                    }
                    // The lamps of the hops onto rows 5..7 (the rings riding them) and onto J1 (its edge lamps), judged at a run.
                    for (int k = R.TowerPistonFirst; k <= R.TowerCount + 1; k++)
                        for (int side = -1; side <= 1; side += 2)
                            for (int j = 0; j < 400; j++)
                            {
                                double t = origin + (j + .5) * .01, left = R.TowerHopOkFor(k - 1, side, t, R.RunSpeed);
                                var cue = R.TowerCue(k, side, t);
                                bool ok = R.TowerHopOk(k - 1, side, t, R.RunSpeed);
                                Check((cue == R.Cue.Stop) == !ok && (ok == left > 0) && (cue != R.Cue.Go || left > R.TowerHopWarnSeconds - .021) && (cue != R.Cue.Warn || left <= R.TowerHopWarnSeconds + .021),
                                      "the lamp onto row " + k + " lane " + side + ": red while the hop would fail, green with more than 0.5 s of its window left, warning in its last 0.5 s, at " + t);
                            }
                }
                // Blind: a runner hopping each edge as it gets there, with no wait (the east lane), and the careful model.
                int steady = 0, starts = 400;
                for (int j = 0; j < starts; j++)
                {
                    double t = (j + .5) * .01;
                    bool fine = true;
                    for (int k = R.TowerRest; k <= R.TowerCount && fine; k++) fine = R.TowerHopOk(k, R.SideEast, t + (R.TowerFarZ(k) - R.TowerFieldZ0) / R.RunSpeed, R.RunSpeed);
                    if (fine) steady++;
                }
                double careful = 0, careful3 = 0;
                for (int j = 0; j < 200; j++)
                {
                    careful += R.CoinsCarefulSeconds(.37 * j, R.RunSpeed) / 200;
                    careful3 += R.CoinsCarefulSeconds(.37 * j, R.SprintSpeed) / 200;
                }
                Console.WriteLine("NOTE Royal vault pistons: the hop windows (east lane)" + shares + " a blind runner hopping as it comes meets a hop off or onto rows 5..7 that fails (by the 0.45 m rule) in "
                                  + (100.0 - 100.0 * steady / starts).ToString("F0") + " % of the crossings (spec v5 3.1 expects about 78 % falling); the careful model (R928: the pistons and the three gems) "
                                  + careful.ToString("F2") + " s at a run (" + (careful - (R.TowerFieldZ1 - R.TowerFieldZ0) / R.RunSpeed).ToString("F2") + " s of waits), " + careful3.ToString("F2") + " s at a sprint"); });
            Test("Royal vault gems (R928): three gem pendulums (v5's gold key, three times) on 8 m shafts swinging 40 deg either way about the middles of the gaps after rows 2, 4 and 6 - the ruby on 3.4 s, the emerald and the diamond on the pistons' 4 s - each pivot so high that the gem's centre crosses a lane's line 0.75 m over the higher row's top, its shell clear of both stacks' edges; at each lane's line a gem passes twice a period; GemClearFor, the lane lamps and GemHopClear true to the gem's reach, a hop's body stepped through every 1 ms; spec v6 2's timing: every 4 s each lane has a window of 0.8 s and more (1.27 s at a run) in which the piston hop off rows 4 and 6 both lands and clears its gem, and the ruby leaves each lane clear for a hop 1.0 s and more every period", () => {
                Check(R.GemCount == 3 && R.GemRow.Length == 3 && R.GemRow[0] == 2 && R.GemRow[1] == 4 && R.GemRow[2] == 6 && R.GemName.Length == 3 && R.GemName[0] == "ruby" && R.GemName[1] == "emerald" && R.GemName[2] == "diamond"
                      && R.GemPivotX == 0 && R.GemShaft == 8 && R.GemAmplitude == 40 && R.GemOverTop == .75 && R.GemDeep == .6 && R.GemWide.Length == 3 && R.GemTall.Length == 3 && R.GemPeriod.Length == 3 && R.GemPhase.Length == 3,
                      "spec v6 2's gems: on the middle line over the gaps after rows 2, 4 and 6, an 8 m shaft, 40 deg, 0.75 m over the higher top, at most 0.6 m deep");
                Check(R.GemPush == 6 && R.GemLift == 1.5 && R.GemKnockdown == 1 && R.GemGoSeconds == .9 && R.GemShellBeyond > 0, "the hit and the lamp, as v5's gold key had them (spec v5 3.2)");
                double[] wide = { 1.5, 1.8, 1.5 }, tall = { 1.6, 1.3, 1.5 }, period = { 3.4, 4, 4 }, pivotZ = { 30.625, 44.625, 55.175 };
                double laneAngle = R.GemLaneAngle * Math.PI / 180;
                Check(Math.Abs(R.GemShaft * Math.Sin(laneAngle) - R.TowerLaneX) < 1e-12 && R.GemLaneAngle < R.GemAmplitude && Math.Abs(R.GemLaneAngle - 23.58) < .01
                      && R.GemShaft * Math.Sin(R.GemAmplitude * Math.PI / 180) > R.TowerLaneX + 1.5, "a gem's centre is over a lane's line 23.58 deg from hanging down and swings 1.9 m on past it");
                for (int k = 0; k <= R.TowerCount; k++) Check(R.GemAfterRow(k) == (k == 2 ? 0 : k == 4 ? 1 : k == 6 ? 2 : -1), "the gem after row " + k + ": " + R.GemAfterRow(k));
                for (int i = 0; i < R.GemCount; i++)
                {
                    int row = R.GemRow[i];
                    Check(R.GemWide[i] == wide[i] && R.GemTall[i] == tall[i] && R.GemPeriod[i] == period[i] && Math.Abs(R.GemPivotZ(i) - pivotZ[i]) < 1e-9,
                          "the " + R.GemName[i] + ": " + wide[i] + " x " + tall[i] + " m on " + period[i] + " s over z " + R.GemPivotZ(i));
                    Check(Math.Abs(R.GemPivotZ(i) - (R.TowerFarZ(row) + R.TowerZ(row + 1) - R.TowerDiameter(row + 1) / 2) / 2) < 1e-9 && R.GemBandZ0(i) > R.TowerFarZ(row)
                          && R.GemBandZ1(i) < R.TowerZ(row + 1) - R.TowerDiameter(row + 1) / 2 && Math.Abs(R.GemBandZ1(i) - R.GemBandZ0(i) - R.GemDeep - 2 * R.GemShellBeyond) < 1e-9,
                          "the " + R.GemName[i] + "'s shell swings in the middle of the gap after row " + row + ", clear of both stacks' edges: z " + R.GemBandZ0(i) + ".." + R.GemBandZ1(i));
                    Check(Math.Abs(R.GemPivotY(i) - R.GemShaft * Math.Cos(laneAngle) - R.TowerTop(row + 1) - R.GemOverTop) < 1e-9 && Math.Abs(R.GemPivotY(i) - (9.582 + i)) < .001,
                          "the " + R.GemName[i] + "'s pivot " + R.GemPivotY(i) + " m up: its centre 0.75 m over row " + (row + 1) + "'s top at a lane's line");
                }
                Check(R.GemPhase[0] == 0 && R.GemPeriod[1] == R.TowerPistonPeriod && R.GemPeriod[2] == R.TowerPistonPeriod && R.TowerMoves(R.GemRow[1] + 1) && R.TowerMoves(R.GemRow[2]) && !R.TowerMoves(R.GemRow[0] + 1),
                      "the ruby over fixed rows on its own period; the emerald and the diamond over piston rows, on the pistons' period");
                string note = "";
                foreach (double origin in VaultClocks)
                    for (int i = 0; i < R.GemCount; i++)
                    {
                        int ii = i, row = R.GemRow[i];
                        double T = R.GemPeriod[i], peak = 0, lastX = R.GemX(i, origin), bottom = R.GemShaft * R.GemAmplitude * Math.PI / 180 * 2 * Math.PI / T, start = R.Wrap(origin + R.GemPhase[i], T);
                        for (int j = 1; j <= 8000; j++)
                        {
                            double t = origin + j * .001, a = R.GemAngle(i, t) * Math.PI / 180, gx = R.GemX(i, t);
                            Check(Math.Abs(R.GemAngle(i, t)) <= R.GemAmplitude + 1e-9 && Math.Abs(gx - R.GemShaft * Math.Sin(a)) < 1e-12 && Math.Abs(R.GemY(i, t) - R.GemPivotY(i) + R.GemShaft * Math.Cos(a)) < 1e-12
                                  && Math.Abs(R.GemHalfX(i, t) - (R.GemWide[i] / 2 * Math.Abs(Math.Cos(a)) + R.GemTall[i] / 2 * Math.Abs(Math.Sin(a)))) < 1e-12, "the gem hangs the shaft under the pivot, turned with it");
                            Check(Math.Abs(R.GemAngle(i, t) - R.GemAmplitude * Math.Sin(2 * Math.PI * (start + j * .001) / T)) < 1e-4, "the " + R.GemName[i] + " swings 40 deg sin 2 pi (t + its phase) / its period");
                            if (origin == 0) peak = Math.Max(peak, Math.Abs(gx - lastX) / .001);
                            lastX = gx;
                        }
                        if (origin == 0) Check(peak <= bottom + 1e-6 && peak > bottom - .05 && bottom < 10.4, "the " + R.GemName[i] + " at most " + bottom + " m/s across, at the bottom of its swing: " + peak);
                        foreach (int side in new[] { R.SideWest, R.SideEast })
                        {
                            int sd = side;
                            double laneX = side * R.TowerLaneX, edge = R.TowerFarZ(row), from = (R.GemBandZ0(i) - R.BodyHalf - edge) / R.RunSpeed, until = (R.GemBandZ1(i) + R.BodyHalf - edge) / R.RunSpeed;
                            var runs = VaultRuns(t => R.GemAtLane(ii, laneX, t), origin, T, .001);
                            Check(runs.Count == 2 && Math.Abs(runs[0] - runs[1]) < .005 && runs[0] > .35 && runs[0] < .55, "two passes a period over lane " + side + ": " + string.Join(", ", runs));
                            double go = 0, warn = 0, hops = 0;
                            int samples = (int)Math.Round(T / .001), steps = (int)Math.Ceiling((until - from) / .001);
                            for (int j = 0; j < samples; j++)
                            {
                                double t = origin + (j + .5) * .001, clear = R.GemClearFor(i, laneX, t);
                                var cue = R.GemCue(i, side, t);
                                Check(R.GemAtLane(i, laneX, t) == (clear == 0) && (clear == 0 || clear == T || R.GemAtLane(i, laneX, t + clear) && !R.GemAtLane(i, laneX, t + clear - .01)),
                                      "GemClearFor ends as the gem comes back to the lane");
                                Check(cue == (clear == 0 ? R.Cue.Stop : clear >= R.GemGoSeconds ? R.Cue.Go : R.Cue.Warn), "the lane lamp: red while the gem is there, green 0.9 s and more before it comes");
                                if (cue == R.Cue.Go) go += .001;
                                if (cue == R.Cue.Warn) warn += .001;
                                if (j % 5 != 0) continue;
                                // The hop's body against the gem, every 1 ms and at both ends: the hips from the take-off edge at a run,
                                // the body BodyHalf either way of them inside the shell's band.
                                int met = 0;
                                for (int q = 0; q <= steps; q++) if (R.GemAtLane(i, laneX, t + from + (until - from) * q / steps)) met++;
                                bool clearHop = R.GemHopClear(i, side, t, R.RunSpeed);
                                Check(clearHop == (met == 0), "GemHopClear true to the hop's body against the gem (" + met + " ms of it) at " + t);
                                Check(R.CoinHopGoes(row, side, t, R.RunSpeed) == (clearHop && R.TowerHopOk(row, side, t, R.RunSpeed)), "CoinHopGoes: the hop lands and clears the gem");
                                if (clearHop) hops += .005;
                            }
                            // Spec v6 2's timing: the stretches in which a hop off the gem's row lands (the pistons) and clears the gem.
                            double least = double.MaxValue;
                            foreach (double v in new[] { R.KingRunSpeed, R.RunSpeed, R.SprintSpeed })
                            {
                                double vv = v;
                                var both = VaultRuns(t => R.CoinHopGoes(row, sd, t, vv), origin, T, .005);
                                Check(both.Count > 0 && both.Max() >= (i == 0 ? 1.0 : .8),
                                      "the " + R.GemName[i] + ", lane " + side + " at " + v + " m/s: a window of " + (i == 0 ? "1.0" : "0.8") + " s and more a period: " + string.Join(", ", both));
                                least = Math.Min(least, both.Max());
                                if (i > 0 && v == R.RunSpeed) Check(Math.Abs(both.Max() - 1.27) <= .02, "the " + R.GemName[i] + " leaves lane " + side + " 1.27 s of the pistons' window for a run hop: " + both.Max());
                            }
                            if (origin == 0)
                                note += "\nNOTE   " + R.GemName[i] + (side < 0 ? " west" : " east") + ": at the lane " + VaultSpans(t => R.GemAtLane(ii, laneX, t), 0, T, .005) + "; lamp green " + go.ToString("F2") + " s, warning "
                                        + warn.ToString("F2") + " s; a run hop clear of it " + VaultSpans(t => R.GemHopClear(ii, sd, t, R.RunSpeed), 0, T, .005) + " (" + (100 * hops / T).ToString("F0") + " % of the moments)"
                                        + (i == 0 ? "" : "; the pistons' hop " + VaultSpans(t => R.TowerHopOk(row, sd, t, R.RunSpeed), 0, T, .005) + "; both " + VaultSpans(t => R.CoinHopGoes(row, sd, t, R.RunSpeed), 0, T, .005))
                                        + "; the least over the king's pace, a run and a sprint " + least.ToString("F2") + " s";
                        }
                    }
                Console.WriteLine("NOTE Royal vault gems (times from clock 0 into each gem's period; GemPhase " + string.Join(", ", R.GemPhase) + "; a gem's bottom speed " + (R.GemShaft * R.GemAmplitude * Math.PI / 180 * 2 * Math.PI / R.GemPeriod[0]).ToString("F1")
                                  + " and " + (R.GemShaft * R.GemAmplitude * Math.PI / 180 * 2 * Math.PI / R.GemPeriod[1]).ToString("F1") + " m/s):" + note); });
            Test("Royal vault bridge (R929): three coins Ø9 and 1 m thick on the middle line at z 71.45, 80.75 and 90.05, their rims 0.3 m from J1's edge, from each other and from the landing; sharing fixed 7 s slots (R929b), every slot one spin and one stop from a fixed hash - the spin's length (3 or 3.75 s between its ramps) and order shared so all three stop together, each coin's way its own - over 10 000 slots either way and either order at even odds and both spins drawn, the spin whole eighth turns near 36, 48 and 60 deg/s (v6's x 2.3 to 3; always three speeds) with 0.3 s ramps, the stop 2.95..3.7 s, the same statistics near 1.76e9 s; stepped every 1 ms, the angle runs on smoothly inside a slot from 0, its rate the angle's derivative, every slot ends at rest on a multiple of 45 deg where the cut is, the carry never jumps; Still, the lamps, TurnsIn, StillFor, CalmFor and SeamCalmFor true to the schedule; a seam is 0.3 m on the middle line and at most 1.3 m within 2 m of it (1.24 m), J1's and the landing's crossings 2.5 m either side at most 1.06 m - all within the king's level jump", () => {
                double r = R.BridgeCoinDiameter / 2;
                Check(R.BridgeCoinCount == 3 && R.BridgeCoinDiameter == 9 && R.BridgeCoinThick == 1 && R.BridgeSeam == .3 && R.BridgeCoinX == 0 && R.BridgeCrossHalf == 2.5 && R.BridgeHopHalf == 2 && R.BridgeHopMax == 1.3
                      && R.BridgeCoinSpeed.Length == 3 && R.BridgeCoinSpeed[0] == 36 && R.BridgeCoinSpeed[1] == 48 && R.BridgeCoinSpeed[2] == 60 && R.BridgeSlot.Length == 3 && R.BridgeSlot[0] == 7 && R.BridgeSlot[1] == 7
                      && R.BridgeSlot[2] == 7 && R.BridgeSlotPhase.Length == 3 && R.BridgeMoves.Length == 2 && R.BridgeMoves[0] == 3 && R.BridgeMoves[1] == 3.75 && R.BridgeStep == 45 && R.BridgeRamp == .3
                      && R.BridgeStopMin == 2.95 && R.BridgeStopMax == 3.7 && R.BridgeWarnSeconds == .6 && Math.Abs(R.BridgeHopLong - .9) < 1e-12
                      && R.BridgeCalmRim == 1, "R929b's coins: about 36, 48 and 60 deg/s on shared 7 s slots, spins of 3 or 3.75 s with 0.3 s ramps, stops 2.95..3.7 s");
                double[] centre = { 71.45, 80.75, 90.05 }, rim = { 2.83, 3.77, 4.71 }, v6 = { 12, 18, 26 };
                double edge = R.BridgeZ0;
                for (int i = 0; i < R.BridgeCoinCount; i++)
                {
                    double zc = R.BridgeCoinZ(i), x = R.BridgeCoinSpeed[i] / v6[i];
                    Check(Math.Abs(zc - centre[i]) < 1e-9 && Math.Abs(zc - r - edge - R.BridgeSeam) < 1e-9 && Math.Abs(R.BridgeCoinRimSpeed(i) - rim[i]) < .005,
                          "coin " + (i + 1) + " at z " + zc + ", 0.3 m past the last edge, its rim at " + R.BridgeCoinRimSpeed(i) + " m/s at its cruise");
                    Check(x >= 2.3 && x <= 3 && (i == 0 || R.BridgeCoinSpeed[i] != R.BridgeCoinSpeed[i - 1] && R.BridgeSlot[i] == R.BridgeSlot[i - 1] && R.BridgeSlotPhase[i] == R.BridgeSlotPhase[i - 1])
                          && R.BridgeSlot[i] >= 5 && R.BridgeSlot[i] <= 7, "coin " + (i + 1) + " " + x + " times v6's speed, its own speed, the slots shared");
                    if (i + 1 < R.BridgeCoinCount) Check(Math.Abs(R.BridgeSeamZ(i) - (zc + r + R.BridgeSeam / 2)) < 1e-9, "the seam after coin " + (i + 1) + " at z " + R.BridgeSeamZ(i));
                    Check(R.BridgeCoinAt(0, zc) == i && R.BridgeCoinAt(r - .01, zc) == i && R.BridgeCoinAt(0, zc - r + .01) == i && R.BridgeCoinAt(r + .01, zc) == -1 && R.BridgeCoinAt(0, zc + r + .01) == -1
                          && R.BridgeCoinAt(r * .8, zc + r * .8) == -1, "BridgeCoinAt: coin " + (i + 1) + "'s round top");
                    // The spins a slot may take (R929b): on each of BridgeMoves the whole eighth turns nearest the cruise speed, more
                    // than the slower coin's - 2 / 3 / 4 on a 3 s move, 3 / 4 / 5 on a 3.75 s one - at 80..100 % of the cruise, and each
                    // move leaves a stop of 2.95..3.7 s.
                    int lo = R.BridgeEighthsMin(i), hi = R.BridgeEighthsMax(i);
                    Check(lo == 2 + i && hi == 3 + i, "coin " + (i + 1) + " turns " + lo + " or " + hi + " eighths a slot");
                    foreach (double move in R.BridgeMoves)
                    {
                        int k = R.BridgeEighths(i, move);
                        double speed = k * R.BridgeStep / move, stop = R.BridgeSlot[i] - move - R.BridgeRamp;
                        Check(speed <= R.BridgeCoinSpeed[i] + 1e-9 && speed >= .8 * R.BridgeCoinSpeed[i] && (i == 0 || k > R.BridgeEighths(i - 1, move)) && stop >= R.BridgeStopMin - 1e-9 && stop <= R.BridgeStopMax + 1e-9,
                              "coin " + (i + 1) + ": " + k + " eighths in " + move + " s, " + speed + " deg/s, leaving a stop of " + stop + " s");
                    }
                    edge = zc + r;
                }
                Check(Math.Abs(R.BridgeZ1 - edge - R.BridgeSeam) < 1e-9 && R.BridgeZ0 == R.J1Z1 && R.BridgeZ1 == R.LandingZ0 && r + 1 < R.HallX1 && R.Gallery - R.BridgeCoinThick > R.KillY1,
                      "coin 3's rim 0.3 m from the landing; the coins inside the hall, over the pit");
                // The schedule over 10 000 slots from either clock: the way and the order at even odds, both spins drawn, every stop
                // in 1.0..2.5 s and the slot's pieces adding up - and near 1.76e9 s the same statistics within 3 %.
                string stats = "";
                for (int i = 0; i < R.BridgeCoinCount; i++)
                {
                    double[][] share = new double[2][];
                    for (int c = 0; c < 2; c++)
                    {
                        long n0 = R.BridgeSlotIndex(i, VaultClocks[c]);
                        int ways = 0, firsts = 0, low = 0, slots = 10000;
                        double still = 0, shortest = double.MaxValue, longest = 0;
                        for (long n = n0; n < n0 + slots; n++)
                        {
                            var turn = R.BridgeSlotTurn(i, n);
                            var again = R.BridgeSlotTurn(i, n);
                            Check(turn.Direction == again.Direction && turn.SpinFirst == again.SpinFirst && turn.Eighths == again.Eighths && turn.Spin == again.Spin && turn.Start == again.Start, "slot " + n + " the same every call");
                            var lead = R.BridgeSlotTurn(0, n);
                            Check((turn.Direction == 1 || turn.Direction == -1) && turn.Eighths >= R.BridgeEighthsMin(i) && turn.Eighths <= R.BridgeEighthsMax(i)
                                  && Math.Abs(turn.Spin - (turn.Eighths * R.BridgeStep / turn.Speed + R.BridgeRamp)) < 1e-12 && Math.Abs(turn.Spin + turn.Stop - R.BridgeSlot[i]) < 1e-12
                                  && turn.Start == (turn.SpinFirst ? 0 : turn.Stop) && turn.Stop >= R.BridgeStopMin - 1e-9 && turn.Stop <= R.BridgeStopMax + 1e-9
                                  && turn.Spin == lead.Spin && turn.Start == lead.Start && turn.SpinFirst == lead.SpinFirst, "coin " + (i + 1) + "'s slot " + n + ": one spin and one stop of 2.95..3.7 s, both the same as coin 1's");
                            if (turn.Direction > 0) ways++;
                            if (turn.SpinFirst) firsts++;
                            if (turn.Eighths == R.BridgeEighthsMin(i)) low++;
                            still += turn.Stop / (slots * R.BridgeSlot[i]);
                            shortest = Math.Min(shortest, turn.Stop);
                            longest = Math.Max(longest, turn.Stop);
                        }
                        share[c] = new[] { (double)ways / slots, (double)firsts / slots, (double)low / slots, still };
                        Check(Math.Abs(share[c][0] - .5) < .02 && Math.Abs(share[c][1] - .5) < .02 && Math.Abs(share[c][2] - .5) < .02,
                              "coin " + (i + 1) + " from clock " + VaultClocks[c] + ": either way " + share[c][0] + ", the spin first " + share[c][1] + ", the shorter spin " + share[c][2] + " - even odds");
                        if (c == 0) stats += " coin " + (i + 1) + " still " + (100 * still).ToString("F0") + " % (stops " + shortest.ToString("F2") + ".." + longest.ToString("F2") + " s);";
                    }
                    for (int q = 0; q < 4; q++) Check(Math.Abs(share[0][q] - share[1][q]) < .03, "coin " + (i + 1) + ": the same statistics near 0 and near 1.76e9 s (" + q + ": " + share[0][q] + ", " + share[1][q] + ")");
                }
                // Stepped every 1 ms through twelve slots of each coin from either clock.
                double dt = .001;
                foreach (double origin in VaultClocks)
                    for (int i = 0; i < R.BridgeCoinCount; i++)
                    {
                        double w = R.BridgeCoinSpeed[i], accel = w / R.BridgeRamp, zc = R.BridgeCoinZ(i);
                        int steps = (int)Math.Round(12 * R.BridgeSlot[i] / dt), cuts = 0;
                        long firstSlot = R.BridgeSlotIndex(i, origin);
                        bool[] still = new bool[steps], calm = new bool[steps], start = new bool[steps];
                        double[] turnsIn = new double[steps], calmFor = new double[steps];
                        double prevA = 0, prevW = 0, prevCarry = 0, stillTime = 0, peak = 0;
                        long prevN = 0;
                        for (int k = 0; k < steps; k++)
                        {
                            double t = origin + k * dt, a = R.BridgeCoinAngle(i, t), om = R.BridgeCoinOmega(i, t), carry = R.BridgeCoinCarryX(i, 0, zc + 3, t);
                            long n = R.BridgeSlotIndex(i, t);
                            still[k] = R.BridgeCoinStill(i, t);
                            calm[k] = R.BridgeCoinRimSpeed(i, t) <= R.BridgeCalmRim;
                            turnsIn[k] = R.BridgeCoinTurnsIn(i, t);
                            calmFor[k] = R.BridgeCoinCalmFor(i, t, R.BridgeCalmRim);
                            Check(a >= 0 && a < 360 && a == R.BridgeCoinAngle(i, t) && Math.Abs(om) <= w + 1e-9 && (!still[k] || om == 0) && R.BridgeCoinRimSpeed(i, t) == Math.Abs(om) * Math.PI / 180 * r,
                                  "coin " + (i + 1) + " at " + t + ": " + a + " deg, " + om + " deg/s, at rest when still");
                            var cue = R.BridgeCoinCue(i, t);
                            Check(cue == (!still[k] ? R.Cue.Stop : turnsIn[k] <= R.BridgeWarnSeconds ? R.Cue.Warn : R.Cue.Go) && R.BridgeCoinStillFor(i, t) == (still[k] ? turnsIn[k] : 0) && turnsIn[k] > 0,
                                  "the lamp green while still, warning 0.6 s before it turns, red while it turns");
                            if (i + 1 < R.BridgeCoinCount)
                                Check(R.BridgeSeamCalmFor(i, t, R.BridgeCalmRim) == Math.Min(calmFor[k], R.BridgeCoinCalmFor(i + 1, t, R.BridgeCalmRim)), "SeamCalmFor: both coins at seam " + i);
                            Check(R.BridgeCoinCarryZ(i, R.BridgeCoinX + 2, zc, t) == -om * Math.PI / 180 * 2 && carry == om * Math.PI / 180 * 3, "the carry is the turn's rate times the arm");
                            if (k > 0)
                            {
                                bool cut = n != prevN;
                                Check(R.BridgeCoinCut(i, t - dt, t) == cut && (cut ? n == prevN + 1 : true), "BridgeCoinCut exactly where the slot changes");
                                double step = R.Wrap(a - prevA + 180, 360) - 180;
                                if (cut)
                                {
                                    // The slot ends at rest on a multiple of 45 deg and the next starts from 0: the cut jumps by whole eighths.
                                    cuts++;
                                    double endOff = Math.Abs(R.Wrap(prevA + 22.5, 45) - 22.5), startOff = Math.Abs(R.Wrap(a + 22.5, 45) - 22.5);
                                    Check(endOff < 1e-3 && startOff < 1e-3 && Math.Abs(prevW) <= accel * dt * 1.01 && Math.Abs(om) <= accel * dt * 1.01, "coin " + (i + 1) + "'s slot " + prevN + " ends at rest on a multiple of 45 deg: off by " + endOff + ", " + prevW + " deg/s");
                                }
                                else
                                {
                                    // The clock's own steps (at 1.76e9 s a double holds the time to 2.4e-7 s, and the slot's offset rounds once more).
                                    double tick = t - (origin + (k - 1) * dt);
                                    Check(Math.Abs(step - (prevW + om) / 2 * tick) < 2e-4 && Math.Abs(step) <= w * tick + 2e-5, "coin " + (i + 1) + ": the angle runs on by its rate inside a slot, at " + t + ": " + step + " deg in 1 ms at " + om + " deg/s");
                                }
                                Check(Math.Abs(carry - prevCarry) <= accel * Math.PI / 180 * 3 * dt * 1.001, "the carry never jumps: " + (carry - prevCarry));
                                start[k] = !still[k] && (still[k - 1] || cut);
                            }
                            if (still[k]) stillTime += dt;
                            peak = Math.Max(peak, Math.Abs(om));
                            prevA = a;
                            prevW = om;
                            prevCarry = carry;
                            prevN = n;
                        }
                        Check(cuts == (int)(prevN - firstSlot) && cuts >= 11, "a cut at every slot's edge: " + cuts);
                        Check(Math.Abs(peak - w) < 1e-9, "coin " + (i + 1) + " cruises at " + peak + " deg/s");
                        // TurnsIn, StillFor and CalmFor against the stepped schedule: the next start of a spin, the next instant the rim
                        // is faster than BridgeCalmRim (1 ms and a little either way).
                        double nextStart = double.NaN, nextFast = double.NaN;
                        for (int k = steps - 1; k >= 0; k--)
                        {
                            double t = k * dt;
                            if (!double.IsNaN(nextStart)) Check(Math.Abs(turnsIn[k] - (nextStart - t)) <= dt + 1e-6, "TurnsIn at step " + k + ": " + turnsIn[k] + " against " + (nextStart - t));
                            if (!double.IsNaN(nextFast)) Check(calm[k] ? Math.Abs(calmFor[k] - (nextFast - t)) <= dt + 1e-6 : calmFor[k] == 0, "CalmFor at step " + k + ": " + calmFor[k] + " against " + (nextFast - t));
                            if (start[k]) nextStart = t;
                            if (!calm[k]) nextFast = t;
                        }
                        Check(Math.Abs(stillTime / (steps * dt) - (R.BridgeSlot[i] - (R.BridgeMoves[0] + R.BridgeMoves[1]) / 2 - R.BridgeRamp) / R.BridgeSlot[i]) < .12, "coin " + (i + 1) + " still about its share: " + stillTime / (steps * dt));
                    }
                // The seams: BridgeSeamGap is the two round rims' distance along z, x off the middle line; BridgeEdgeGap a rim's from a
                // straight edge (J1's, the landing's).
                double king = R.KingLevelReach;
                Check(R.BridgeHopMax < king && R.BridgeSeamGap(0) == R.BridgeSeam && R.BridgeEdgeGap(0) == R.BridgeSeam, "0.3 m on the middle line; the king's level jump carries " + king + " m");
                for (int j = 0; j <= 250; j++)
                {
                    double off = j * .01, chord = Math.Sqrt(r * r - off * off);
                    double seam = R.BridgeCoinZ(1) - chord - (R.BridgeCoinZ(0) + chord), first = R.BridgeCoinZ(0) - chord - R.BridgeZ0, last = R.BridgeZ1 - (R.BridgeCoinZ(2) + chord);
                    Check(Math.Abs(R.BridgeSeamGap(off) - seam) < 1e-9 && Math.Abs(R.BridgeSeamGap(-off) - seam) < 1e-9 && Math.Abs(R.BridgeEdgeGap(off) - first) < 1e-9 && Math.Abs(R.BridgeEdgeGap(-off) - last) < 1e-9,
                          "the seams' gaps " + off + " m off the middle line");
                    Check(j == 0 || R.BridgeSeamGap(off) > R.BridgeSeamGap(off - .01) && R.BridgeEdgeGap(off) > R.BridgeEdgeGap(off - .01), "round rims: the gaps widen off the line");
                    if (off <= R.BridgeHopHalf + 1e-9) Check(R.BridgeSeamGap(off) <= R.BridgeHopMax, "a seam within 2 m of the line at most 1.3 m: " + R.BridgeSeamGap(off));
                    Check(R.BridgeEdgeGap(off) <= king - .3, "J1's and the landing's crossings (2.5 m either side) well within the king's level jump: " + R.BridgeEdgeGap(off));
                }
                Check(Math.Abs(R.BridgeSeamGap(R.BridgeHopHalf) - 1.238) < .001 && Math.Abs(R.BridgeEdgeGap(R.BridgeCrossHalf) - 1.058) < .001 && R.BridgeSeamGap(R.BridgeCrossHalf) > king && R.BridgeSeamGap(2.13) <= king
                      && R.BridgeSeamGap(2.14) > king, "a seam 1.24 m wide 2 m off the line (the king's 1.38 m takes it out to 2.13 m), an edge's crossing 1.06 m at its ends");
                Console.WriteLine("NOTE Royal vault bridge: rims at " + R.BridgeCoinRimSpeed(0).ToString("F2") + ", " + R.BridgeCoinRimSpeed(1).ToString("F2") + " and " + R.BridgeCoinRimSpeed(2).ToString("F2")
                                  + " m/s at the cruise (the king runs " + R.KingRunSpeed.ToString("F1") + " m/s, a sprint " + R.SprintSpeed.ToString("F1") + ");" + stats + " a seam " + R.BridgeSeamGap(R.BridgeHopHalf).ToString("F2")
                                  + " m at 2 m off the line, the edges' crossings " + R.BridgeEdgeGap(R.BridgeCrossHalf).ToString("F2") + " m at their ends"); });
            Test("Royal vault hammers (R929): two dial hammers over the coin bridge's two seams in the same phase, turning 76 deg/s (R928's 60, the user's faster) - each head at body height 1.53 s of a 4.74 s turn and clear 3.20 s, the fastest whole degree a second in which a walker at a run passes the head's reach and its own body (6.75 m) inside one clear window with 0.25 s to spare at each end - sweeping -z at the bottom, hanging down across the seam's crossing and wider than it; zone 1 from 5.97 m past J1, a 2.35 m rest cell round coin 2's centre, zone 2 ending 5.97 m before the landing; at a steady 2.5 to 3.6 m/s no start crosses zone 1, the cell and zone 2 inside one clear window (it takes 5.1 m/s); the lamps red exactly at body height; the hit (v5 3.4) throws a pawn sideways off the rail-less bridge, a knockdown pushed 5.5 m/s mostly away from the head's middle line", () => {
                Check(R.HammerSidePush == 5.5 && R.HammerAlongShare == .25 && R.HammerLift == 1 && R.HammerKnockdown == 1,
                      "spec v5 3.4's knock-off: 5.5 m/s at the most, a quarter along the sweep, 1 m/s up, always a knockdown");
                double b = R.HammerBodyHalfAngle, dps = R.HammerDegreesPerSecond, turn = 360 / dps, zone = R.HammerZoneHalf, clearWindow = R.HammerClearWindow, pass = R.HammerPassLong;
                double[] axle = R.HammerAxleZ;
                Check(Math.Abs(b - 58.22) <= .05, "58.22 deg either side of hanging down: " + b);
                Check(Math.Abs(VaultHammerLowest(0) - .1) < 1e-9 && Math.Abs(VaultHammerLowest(b) - R.HammerBodyTop) < 1e-9 && Math.Abs(VaultHammerLowest(-b) - R.HammerBodyTop) < 1e-9,
                      "hanging down the head passes 0.1 m over the bridge; at +-b its lowest corner is at body height");
                double far = 0;
                for (int k = 0; k <= 2000; k++) far = Math.Max(far, VaultHammerReach(-b + b * k / 1000.0, R.HammerBodyTop));
                Check(far <= zone - R.HammerBodyMargin + 1e-9 && far >= zone - R.HammerBodyMargin - .03, "a zone is the head's reach under body height and the margin: " + far);
                // R929: the speed. 76 deg/s: the clear window a turn, (360 - 2 b) / 76 = 3.20 s, passes a body walking the head's reach
                // either side and its own length (6.75 m) at a run with 0.25 s to spare at each end; 77 would not; the lead's range 75..90.
                double spare = (clearWindow - pass / R.RunSpeed) / 2, spare77 = ((360 - 2 * b) / (dps + 1) - pass / R.RunSpeed) / 2, zoneSpare = (clearWindow - 2 * zone / R.RunSpeed) / 2;
                Check(dps == 76 && dps >= 75 && dps <= 90 && Math.Abs(clearWindow - (turn - 2 * b / dps)) < 1e-12 && Math.Abs(clearWindow - 3.205) < .002 && Math.Abs(pass - 6.75) < .005 && pass == 2 * (zone - R.HammerBodyMargin) + 2 * R.BodyHalf
                      && spare >= .25 && spare77 < .25, "76 deg/s: a " + clearWindow + " s window passes a body walking " + pass + " m at a run with " + spare + " s to spare at each end (77 deg/s: " + spare77 + ")");
                Check(2 * zone / R.KingRunSpeed > clearWindow && pass / (R.KingRunSpeed * R.SprintSpeed / R.RunSpeed) < clearWindow - .5 && 2 * zone / R.RunSpeed < clearWindow,
                      "the king at its run cannot pass a zone inside one window; at its sprint it can; a pawn at a run passes the whole zone, margin and all, with " + zoneSpare + " s to spare at each end");
                Check(R.HammerPairSeconds == 0 && R.HammerPhase(1) == R.HammerPhase(0) && R.HammerAxleZ.Length == 2 && axle[0] == 76.1 && axle[1] == 85.4 && Math.Abs(axle[0] - R.BridgeSeamZ(0)) < 1e-9
                      && Math.Abs(axle[1] - R.BridgeSeamZ(1)) < 1e-9, "the pair in the same phase, axles over the bridge's two seams at z 76.1 and 85.4");
                Check(R.HammerAxleX == R.BridgeCoinX && R.HammerAcross / 2 >= R.BridgeCrossHalf + R.BodyHalf && R.HammerAlong / 2 > R.BridgeSeam / 2 + R.BodyHalf && Math.Abs(R.Gallery + R.HammerAxleAbove - 8.4) < 1e-12
                      && R.DialX + R.DialThick / 2 < R.BridgeCoinX - R.BridgeCoinDiameter / 2 - .5 && R.DialX == -5.5,
                      "over the bridge's middle line, the head wider than the seam's crossing and a body's half each side and longer than the seam, the axles at y 8.4, the dials west of the bridge, their faces half a metre and more outside the coins' rims");
                double cell = (axle[1] - zone) - (axle[0] + zone), first = axle[0] - zone - R.BridgeZ0, end = R.BridgeZ1 - (axle[1] + zone);
                Check(Math.Abs(cell - 2.35) < .005 && cell > 2 * R.BodyHalf + 1 && Math.Abs(first - end) < 1e-9 && Math.Abs(first - 5.97) < .005 && Math.Abs((axle[0] + axle[1]) / 2 - R.BridgeCoinZ(1)) < 1e-9
                      && R.BridgeCoinAt(R.BridgeCoinX, axle[0] - zone) == 0 && R.BridgeCoinAt(R.BridgeCoinX, axle[1] + zone) == 2,
                      "zone 1 from " + first + " m past J1 (on coin 1), a " + cell + " m cell round coin 2's centre, zone 2 ending " + end + " m before the landing (on coin 3)");
                foreach (double origin in VaultClocks)
                    for (int i = 0; i < 2; i++)
                    {
                        int ii = i;
                        double window = VaultSeconds(t => R.HammerAtBody(ii, t), origin, turn, .001), stop = 0, warn = 0, go = 0, off = 0;
                        var clear = VaultRuns(t => !R.HammerAtBody(ii, t), origin, turn, .001);
                        Check(Math.Abs(window - 2 * b / dps) <= .002 && Math.Abs(window - 1.53) <= .005 && clear.Count == 1 && Math.Abs(clear[0] - clearWindow) <= .002,
                              "at body height " + window + " s a turn, clear " + (clear.Count > 0 ? clear[0] : 0) + " s in one stretch");
                        for (int k = 0; k < (int)Math.Round(turn / .001); k++)
                        {
                            double t = origin + (k + .5) * .001, clearFor = R.HammerClearFor(i, t), since = R.HammerSinceClear(i, t);
                            bool at = R.HammerAtBody(i, t);
                            var cue = R.HammerCue(i, t);
                            Check(cue == (at ? R.Cue.Stop : clearFor < 1 ? R.Cue.Warn : since < 1 ? R.Cue.Go : R.Cue.Off)
                                  && (at ? clearFor == 0 && since == 0 : clearFor > 0 && Math.Abs(clearFor + since - clearWindow) < .01), "the lamp: red exactly at body height, warning the second before, green the second after");
                            if (cue == R.Cue.Stop) stop += .001;
                            else if (cue == R.Cue.Warn) warn += .001;
                            else if (cue == R.Cue.Go) go += .001;
                            else off += .001;
                            if (i == 1) Check(R.HammerAngle(1, t) == R.HammerAngle(0, t), "hammer 2 in hammer 1's phase");
                        }
                        Check(Math.Abs(stop - window) < .002 && Math.Abs(warn - 1) < .002 && Math.Abs(go - 1) < .002 && Math.Abs(off - (clearWindow - 2)) < .002, "red 1.53, warning 1, green 1, dark 1.20 s: " + off);
                        foreach (double target in new[] { 1.0, 359.0 })
                        {
                            double t = origin + R.Wrap((target - R.HammerAngle(i, origin)) / dps, turn);
                            double vz = (R.HammerHeadZ(i, t + 1e-3) - R.HammerHeadZ(i, t - 1e-3)) / 2e-3;
                            Check(Math.Abs(R.Wrap(R.HammerAngle(i, t) - target + 180, 360) - 180) < 1e-3 && vz < 0, "at " + target + " deg the head sweeps -z: " + vz);
                        }
                    }
                // No chaining: the hips from zone 1's start to zone 2's end at a steady speed, sampled every 10 ms; neither head at
                // body height all the way means one clear window held both crossings.
                double through = (axle[1] + zone) - (axle[0] - zone);
                foreach (double origin in VaultClocks)
                    for (int j = 0; j <= 11; j++)
                    {
                        double v = 2.5 + .1 * j;
                        int chains = 0;
                        for (int k = 0; k < (int)Math.Round(turn / .01); k++)
                        {
                            double t0 = origin + (k + .5) * .01;
                            bool clearAll = true;
                            for (double s = 0; s <= through / v + 1e-9 && clearAll; s += .01) clearAll = !R.HammerAtBody(0, t0 + s) && !R.HammerAtBody(1, t0 + s);
                            if (clearAll) chains++;
                        }
                        Check(chains == 0, "at " + v + " m/s nobody crosses both zones and the cell inside one clear window: " + chains + " starts did");
                    }
                Check(through / clearWindow > R.SprintSpeed + 1 && Math.Abs(through / clearWindow - 5.07) < .01, "chaining both takes " + through / clearWindow + " m/s");
                Console.WriteLine("NOTE Royal vault hammers: " + dps + " deg/s, a turn " + turn.ToString("F2") + " s, at body height " + (2 * b / dps).ToString("F2") + " s and clear " + clearWindow.ToString("F2") + " s; a body walking "
                                  + pass.ToString("F2") + " m at a run spares " + spare.ToString("F2") + " s at each end (77 deg/s: " + spare77.ToString("F2") + "), a whole zone " + zoneSpare.ToString("F2") + " s; chaining both takes "
                                  + (through / clearWindow).ToString("F2") + " m/s"); });
            Test("Royal vault climb (R929): the face x -5..5 over the landing a chest of 7 rows x 5 files of drawers, the rows 0.8 m from the foot at 4 to the top at 9.6 (the roof), every cell a drawer punching out 0.35 m once in each 20 s slot of its own at a hashed time inside it, warned 1 s before and out, holding and back in within 1.5 s; all 35 cells punch, once a slot, their times spread through the slot and their slots offset, the same statistics near 1.76e9 s; the rims and the file lamps true to the punches; ClimbPathClear exact against the climb stepped every 1 ms, ClimbClearIn its first clear start and ClimbClearFor its clear run; the rook climbs the 5.6 m on 83 % of its stamina (0.8 m the largest round cell leaving it 15 %); a pawn latching blind on the middle file is punched in 25 to 50 % of its climbs and a careful one finds a clear start on one of the five files within 4 s on average; a climber punched off the top two rows may land in a knockdown", () => {
                double h = R.FaceTop - R.FaceFoot, slot = R.ClimbCellSlot, rook = ChessPieces.Stats(PieceKind.Rook).Climb, pawnV = R.ClimbUpSpeed, rookV = R.ClimbUpSpeed * rook;
                Check(R.ClimbFiles == 5 && R.ClimbRows == 7 && R.ClimbCellTallCm == 80 && R.ClimbCellTall == .8 && R.FaceTop == 9.6 && Math.Abs(h - 5.6) < 1e-12 && slot == 20 && R.ClimbWarnSeconds == 1 && R.ClimbAway == 1.5
                      && R.ClimbOut == .3 && R.ClimbHold == .6 && R.ClimbIn == .6 && R.ClimbSafeMargin == .25 && R.ClimbFileWarnSeconds == .5 && R.ClimbDrawerTravel == .35,
                      "7 rows of 0.8 m by 5 files; a 20 s slot, warned 1 s, out 0.3, hold 0.6, in 0.6");
                Check(R.FaceZ == R.LandingZ1 && R.FaceZ == R.ApronZ0 && R.FaceX0 == R.ApronX0 && R.FaceX1 == R.ApronX1 && R.FaceX0 == -5 && R.FaceX1 == 5 && R.FaceX0 >= R.LandingX0 && R.FaceX1 <= R.LandingX1
                      && R.FaceFoot == R.Gallery && R.FaceTop == R.Roof && Math.Abs(R.ClimbFiles * R.ClimbFileWide - (R.FaceX1 - R.FaceX0)) < 1e-12 && Math.Abs(R.ClimbFaceFrontZ - 100.65) < 1e-9
                      && Math.Abs(R.ClimbStandZ - 100.45) < 1e-9 && R.ClimbProbeY == 4.4 && R.ClimbProbeY == (R.ClimbCellY0(0) + R.ClimbCellY1(0)) / 2 && R.ClimbLampY == R.FaceTop + .1,
                      "the face over the landing (x -5..5, under the apron), from the landing's tier to the roof; the span probed at the bottom row's middle, the file lamps over the top");
                for (int k = 0; k < R.ClimbFiles; k++)
                    Check(Math.Abs(R.ClimbFileX(k) - (-4 + 2 * k)) < 1e-12 && R.ClimbFileAt(R.ClimbFileX(k)) == k, "file " + k + " at x " + R.ClimbFileX(k));
                Check(R.ClimbFileAt(R.FaceX0 - .01) == -1 && R.ClimbFileAt(R.FaceX1 + .01) == -1 && R.ClimbFileAt(R.FaceX1) == R.ClimbFiles - 1 && R.ClimbFileAt(R.FaceX0) == 0, "the files cover the face");
                double[] rowY = { 4, 4.8, 5.6, 6.4, 7.2, 8, 8.8, 9.6 };
                for (int r = 0; r < R.ClimbRows; r++)
                    Check(R.ClimbCellY0(r) == rowY[r] && R.ClimbCellY1(r) == rowY[r + 1] && R.ClimbRowAt(rowY[r]) == r && R.ClimbRowAt(rowY[r] + .4) == r && R.ClimbRowAt(rowY[r + 1] - 1e-9) == r,
                          "row " + r + " " + R.ClimbCellY0(r) + ".." + R.ClimbCellY1(r) + ", the decimals exactly");
                Check(R.ClimbCellY0(0) == R.FaceFoot && R.ClimbCellY0(R.ClimbRows) == R.FaceTop && R.ClimbRowAt(R.FaceFoot - .01) == -1 && R.ClimbRowAt(R.FaceTop + .01) == -1 && R.ClimbRowAt(R.FaceTop) == R.ClimbRows - 1,
                      "the rows cover the face from its foot to its top");
                // The cell's height: the largest round one (0.05 m steps) with which the rook - the slowest climber - climbs the whole face
                // and tops out with 15 % of a full stamina bar left.
                double rookShare = R.ClimbStaminaShare(h, rook), bigger = R.ClimbStaminaShare(R.ClimbRows * (R.ClimbCellTall + .05), rook);
                Check(rookShare <= .85 && bigger > .85 && Math.Abs(rookShare - .8333) < .001 && Math.Abs(R.ClimbSeconds(h, rook) - 7.117) < .002 && Math.Abs(R.ClimbSeconds(h, 1) - 5.117) < .002
                      && Math.Abs(R.ClimbStaminaShare(h, 1) - .5833) < .001, "the rook 5.6 m in " + R.ClimbSeconds(h, rook) + " s on " + rookShare + " of its stamina (0.85 m cells: " + bigger + "), a pawn " + R.ClimbSeconds(h, 1) + " s on " + R.ClimbStaminaShare(h, 1));
                // A punched climber drops onto the landing from where its body's bottom is: over the top two rows perhaps more than the
                // 4.13 m a pawn lands on its feet from.
                for (int r = 0; r < R.ClimbRows; r++)
                    Check(R.LandingImpact(R.ClimbCellY1(r) - R.FaceFoot) < R.LandingKnockdown == r < 5, "a climber punched off row " + r + " drops at most " + (R.ClimbCellY1(r) - R.FaceFoot) + " m");
                // Every cell: its slots' offset, one punch a slot at a hashed time inside it (its warning and stroke too), spread
                // through the slot; over 2 000 slots from either clock the same spread within 2 %.
                var phases = new List<double>();
                for (int f = 0; f < R.ClimbFiles; f++)
                    for (int r = 0; r < R.ClimbRows; r++)
                    {
                        double phase = R.ClimbCellPhase(f, r);
                        Check(phase >= 0 && phase < slot && phases.All(p => Math.Abs(p - phase) > 1e-6), "cell " + f + "/" + r + "'s slots offset " + phase + " s, its own");
                        phases.Add(phase);
                        double[][] spread = new double[2][];
                        for (int c = 0; c < 2; c++)
                        {
                            long n0 = R.ClimbCellSlotIndex(f, r, VaultClocks[c]);
                            spread[c] = new double[5];
                            for (long n = n0; n < n0 + 2000; n++)
                            {
                                double p = R.ClimbCellPunchAt(f, r, n), share = (p - R.ClimbWarnSeconds) / (slot - R.ClimbWarnSeconds - R.ClimbAway);
                                Check(p == R.ClimbCellPunchAt(f, r, n) && p >= R.ClimbWarnSeconds && p <= slot - R.ClimbAway, "cell " + f + "/" + r + "'s punch " + p + " s into slot " + n + ", warning and stroke inside it");
                                spread[c][Math.Min(4, (int)(share * 5))] += 1 / 2000.0;
                            }
                            for (int q = 0; q < 5; q++) Check(Math.Abs(spread[c][q] - .2) < .04, "cell " + f + "/" + r + "'s punches spread through the slot: a fifth of it " + spread[c][q]);
                        }
                        for (int q = 0; q < 5; q++) Check(Math.Abs(spread[0][q] - spread[1][q]) < .05, "cell " + f + "/" + r + ": the same spread near 0 and near 1.76e9 s");
                    }
                // Stepped every 10 ms through three slots of every cell from either clock: the strokes, the warning, the rim and
                // PunchIn true to one punch a slot; the fronts at most 1.75 m/s.
                double peak = 0;
                foreach (double origin in VaultClocks)
                    for (int f = 0; f < R.ClimbFiles; f++)
                        for (int r = 0; r < R.ClimbRows; r++)
                        {
                            int steps = (int)Math.Round(3 * slot / .01), punches = 0;
                            double lastFront = R.ClimbCellFrontZ(f, r, origin), nextPunch = double.NaN;
                            bool lastPunching = R.ClimbCellPunching(f, r, origin);
                            double[] punchIn = new double[steps];
                            bool[] starts = new bool[steps];
                            long first = R.ClimbCellSlotIndex(f, r, origin), last = first;
                            for (int k = 0; k < steps; k++)
                            {
                                double t = origin + k * .01, o = R.ClimbCellOut(f, r, t), front = R.ClimbCellFrontZ(f, r, t);
                                bool punching = R.ClimbCellPunching(f, r, t), warn = R.ClimbCellWarn(f, r, t), away = R.ClimbCellAway(f, r, t);
                                punchIn[k] = R.ClimbCellPunchIn(f, r, t);
                                last = R.ClimbCellSlotIndex(f, r, t);
                                Check(o >= 0 && o <= 1 && Math.Abs(front - (R.ClimbFaceFrontZ - R.ClimbDrawerTravel * o)) < 1e-12 && (away || o == 0) && (!punching || away) && !(warn && away)
                                      && R.ClimbCellCue(f, r, t) == (warn ? R.Cue.Warn : away ? R.Cue.Stop : R.Cue.Off) && (punching == (punchIn[k] == 0)) && (warn == (punchIn[k] > 0 && punchIn[k] <= R.ClimbWarnSeconds)),
                                      "cell " + f + "/" + r + " at " + t + ": in at rest, the rim warning the second before its punch and red while out or moving");
                                if (punching && !lastPunching) { punches++; starts[k] = true; }
                                if (k > 0) peak = Math.Max(peak, Math.Abs(front - lastFront) / .01);
                                lastFront = front;
                                lastPunching = punching;
                            }
                            // Once in each whole slot; the first and the last, cut by the window, may hold theirs or not.
                            Check(punches >= last - first - 1 && punches <= last - first + 1, "cell " + f + "/" + r + " punches once a slot: " + punches + " in " + (last - first + 1) + " slots");
                            for (int k = steps - 1; k >= 0; k--)
                            {
                                if (!double.IsNaN(nextPunch) && punchIn[k] > 0) Check(Math.Abs(punchIn[k] - (nextPunch - k * .01)) <= .01 + 1e-6, "PunchIn at " + k * .01 + ": " + punchIn[k] + " against " + (nextPunch - k * .01));
                                if (starts[k]) nextPunch = k * .01;
                            }
                        }
                Check(peak <= 1.76 && peak > 1.6, "a drawer front at most 1.75 m/s: " + peak);
                // ClimbPathClear against the climb stepped every 1 ms: the body (1 m tall, its bottom from the foot up to the top at the
                // climb's speed) meets a drawer of a row it overlaps whose out stroke, the margin wider either side, holds that moment.
                // Up the middle file at a pawn's and a rook's pace, with and without the careful margin, from either clock; a start
                // within 2 ms of a change of the answer may go either way.
                int file = R.ClimbFiles / 2, odd = 0, checks = 0;
                foreach (double origin in VaultClocks)
                    foreach (double v in new[] { pawnV, rookV })
                        foreach (double m in new[] { 0, R.ClimbSafeMargin })
                            for (int j = 0; j < 120; j++)
                            {
                                double t = origin + 3.7 + j * .4137;
                                bool stepped = true;
                                for (double s = 0; s <= h / v + 1e-9 && stepped; s += .001)
                                {
                                    double y = R.FaceFoot + v * s;
                                    for (int r = 0; r < R.ClimbRows && stepped; r++)
                                        if (y < R.ClimbCellY1(r) && y + R.ClimbBodyTall > R.ClimbCellY0(r))
                                            stepped = !(R.ClimbCellPunching(file, r, t + s - m) || R.ClimbCellPunchIn(file, r, t + s - m) <= 2 * m);
                                }
                                bool clear = R.ClimbPathClear(file, t, v, m);
                                checks++;
                                if (clear != stepped)
                                {
                                    odd++;
                                    Check(R.ClimbPathClear(file, t - .002, v, m) != clear || R.ClimbPathClear(file, t + .002, v, m) != clear, "ClimbPathClear as the climb stepped through, at " + t + " (" + v + " m/s, margin " + m + "): " + clear + " against " + stepped);
                                }
                                // ClimbClearIn: the first clear start; ClimbClearFor: how long a clear start stays so.
                                double wait = R.ClimbClearIn(file, t, v, m), nudge = origin == 0 ? 1e-9 : 1e-5;
                                Check(wait >= 0 && (wait == 0) == clear && R.ClimbPathClear(file, t + wait + nudge, v, m), "ClimbClearIn " + wait + " s at " + t);
                                for (double s = .005; s < wait - nudge; s += .005) Check(!R.ClimbPathClear(file, t + s, v, m), "no clear start before ClimbClearIn: " + s + " of " + wait);
                                if (clear)
                                {
                                    double run = R.ClimbClearFor(file, t, v, m);
                                    Check(run > 0 && run <= slot, "ClimbClearFor " + run + " s at " + t);
                                    for (double s = 0; s < run - nudge; s += .005) Check(R.ClimbPathClear(file, t + s, v, m), "clear through ClimbClearFor: " + s + " of " + run);
                                    if (run < slot) Check(!R.ClimbPathClear(file, t + run + .002, v, m), "blocked just after ClimbClearFor");
                                    var cue = R.ClimbFileCue(file, t);
                                    if (v == pawnV && m == R.ClimbSafeMargin) Check(cue == (run >= R.ClimbFileWarnSeconds ? R.Cue.Go : R.Cue.Warn), "the file lamp green while a pawn's climb stays clear 0.5 s, warning in its last 0.5 s");
                                }
                                else if (v == pawnV && m == R.ClimbSafeMargin) Check(R.ClimbFileCue(file, t) == R.Cue.Stop && R.ClimbClearFor(file, t, v, m) == 0, "the file lamp red while a pawn latching now would be punched");
                            }
                Check(odd <= checks / 50, "ClimbPathClear true to the stepped climb but within 2 ms of a change: " + odd + " of " + checks);
                // The blind and the careful (the model, every 0.0731 s through 2 000 s from either clock): a pawn latching at a random
                // time on the middle file is punched in 25..50 % of its climbs; a careful one, latching on whichever of the five files
                // first gives a climb clear of every punch 0.25 s either side, waits under 4 s on average.
                string note = "";
                double[] blindShare = new double[2], carefulMean = new double[2];
                for (int c = 0; c < 2; c++)
                {
                    int starts = 27360, blind = 0, rookBlind = 0, none = 0;
                    double careful = 0, longest = 0;
                    for (int j = 0; j < starts; j++)
                    {
                        double t = VaultClocks[c] + j * .0731, best = double.MaxValue;
                        if (!R.ClimbPathClear(file, t, pawnV, 0)) blind++;
                        if (!R.ClimbPathClear(file, t, rookV, 0)) rookBlind++;
                        for (int f = 0; f < R.ClimbFiles; f++) best = Math.Min(best, R.ClimbClearIn(f, t, pawnV, R.ClimbSafeMargin));
                        if (best > 0) none++;
                        careful += best / starts;
                        longest = Math.Max(longest, best);
                    }
                    blindShare[c] = (double)blind / starts;
                    carefulMean[c] = careful;
                    Check(blindShare[c] >= .25 && blindShare[c] <= .5 && careful <= 4, "from clock " + VaultClocks[c] + ": a blind pawn punched in " + blindShare[c] + " of its climbs, a careful one waiting " + careful + " s on average");
                    if (c == 0)
                        note = "a pawn latching blind on the middle file punched in " + (100.0 * blind / starts).ToString("F1") + " % of its climbs, a rook in " + (100.0 * rookBlind / starts).ToString("F1") + " %; a careful pawn (0.25 s margins) finds a clear start on one of the five files in "
                               + careful.ToString("F2") + " s on average (" + longest.ToString("F2") + " s at the most; none clear at once " + (100.0 * none / starts).ToString("F1") + " % of the time)";
                }
                Check(Math.Abs(blindShare[0] - blindShare[1]) < .03 && Math.Abs(carefulMean[0] - carefulMean[1]) < .15, "the same shares near 0 and near 1.76e9 s: " + blindShare[0] + ", " + blindShare[1] + "; " + carefulMean[0] + ", " + carefulMean[1]);
                Console.WriteLine("NOTE Royal vault climb: 7 x 0.8 m = 5.6 m, the rook on " + (100 * rookShare).ToString("F1") + " % of its stamina (" + (100 - 100 * rookShare).ToString("F1") + " % left), a pawn on "
                                  + (100 * R.ClimbStaminaShare(h, 1)).ToString("F1") + " %; " + note); });
            Test("Royal vault roof gauntlet (R928): past the apron the walk x -3..3 is five 3 m cells with 1 m joints from z 104 to its open north edge at z 124 - D1 a cabinet west, W1 a jet east, D2 a cabinet east, W2 a jet west, D3 a cabinet west - each with an open edge opposite its device, which throws that way, and rails along the joints; RoofCellAt and RoofEdgeAt true to the table; at 2.0 to 3.6 m/s a steady walker on the middle line passes all five without stopping from at most 5 % of the start times", () => {
                Check(R.RoofCellCount == 5 && R.GauntletZ0 == 104 && R.RoofCellLong == 3 && R.RoofJoint == 1 && R.RoofCellSide.Length == 5 && R.RoofCellWind.Length == 5 && R.GauntletZ0 - R.ApronZ1 == R.RoofJoint
                      && R.SideWest == -1 && R.SideEast == 1, "spec v6 4's cells: 3 m long with 1 m joints from z 104, the first joint from the apron");
                double[] z0 = { 104, 108, 112, 116, 120 };
                int[] side = { -1, 1, 1, -1, -1 };
                bool[] wind = { false, true, false, true, false };
                int drawers = 0, jets = 0, cells = R.RoofCellCount;
                double cell = R.RoofCellLong;
                for (int c = 0; c < cells; c++)
                {
                    Check(R.RoofCellZ0(c) == z0[c] && R.RoofCellZ1(c) == z0[c] + cell && R.RoofCellSide[c] == side[c] && R.RoofCellWind[c] == wind[c],
                          "cell " + c + ": z " + R.RoofCellZ0(c) + ".." + R.RoofCellZ1(c) + ", a " + (wind[c] ? "jet" : "cabinet") + " on side " + R.RoofCellSide[c]);
                    Check(R.RoofCellAt(z0[c]) == c && R.RoofCellAt(z0[c] + cell / 2) == c && R.RoofCellAt(z0[c] + cell) == c && R.RoofCellAt(z0[c] - .01) == -1 && R.RoofCellAt(z0[c] + cell + .01) == -1, "RoofCellAt: cell " + c + " and the joints beside it");
                    foreach (int s in new[] { R.SideWest, R.SideEast })
                    {
                        var want = s != side[c] ? R.RoofEdge.Open : wind[c] ? R.RoofEdge.Jet : R.RoofEdge.Cabinet;
                        Check(R.RoofEdgeAt(z0[c] + .01, s) == want && R.RoofEdgeAt(z0[c] + cell - .01, s) == want && R.RoofEdgeAt(z0[c] - R.RoofJoint / 2, s) == R.RoofEdge.Rail
                              && R.RoofEdgeAt(z0[c] + cell + R.RoofJoint / 2, s) == R.RoofEdge.Rail,
                              "cell " + c + "'s edge on side " + s + ": " + want + ", rails along the joints before and after");
                    }
                    if (wind[c])
                    {
                        Check(R.WindCell[jets] == c && R.WindSide[jets] == side[c] && R.WindDirection(jets) == -side[c] && R.WindZ0(jets) == z0[c] && R.WindZ1(jets) == z0[c] + cell, "jet " + (jets + 1) + " on cell " + c + ", blowing toward its open edge");
                        jets++;
                    }
                    else
                    {
                        Check(R.DrawerCell[drawers] == c && R.DrawerSide[drawers] == side[c] && R.DrawerZ[drawers] == z0[c] + cell / 2, "drawer " + (drawers + 1) + " in cell " + c + "'s middle, out of the cabinet on its side");
                        drawers++;
                    }
                }
                Check(drawers == 3 && jets == 2 && R.DrawerZ.Length == 3 && R.DrawerCell.Length == 3 && R.DrawerSide.Length == 3 && R.WindPhase.Length == 2 && R.WindCell.Length == 2 && R.WindSide.Length == 2
                      && R.RoofCellZ1(cells - 1) + R.RoofJoint == R.RoofZ1 && R.RoofCellAt(R.ApronZ1 - 1) == -1 && R.RoofEdgeAt(R.ApronZ1 + .5, R.SideWest) == R.RoofEdge.Rail && R.RoofEdgeAt(R.RoofZ1 - .5, R.SideEast) == R.RoofEdge.Rail,
                      "three drawers and two jets by turns; the last joint ends at the walk's open north edge");
                // Steady walkers on the walk's middle line from the first cell's line to the last one's end, started every 50 ms through
                // the drawers' and the jets' common 61.6 s: swept wherever a drawer's reach is at the body while the hips are within its
                // stretch, blown wherever a jet blows while they are within its box.
                double common = 11 * R.DrawerCycle, from = R.RoofCellZ0(0) - R.BodyHalf, to = R.RoofCellZ1(cells - 1) + R.BodyHalf;
                Check(Math.Abs(common - 14 * R.WindCycle) < 1e-9 && Math.Abs(common - 61.6) < 1e-9, "eleven drawer cycles are fourteen wind cycles: 61.6 s");
                string note = "";
                foreach (double origin in VaultClocks)
                    foreach (double v in new[] { R.KingRunSpeed, R.RunSpeed, 3.1, R.SprintSpeed })
                    {
                        int clean = 0, noSweep = 0, noBlow = 0, starts = (int)Math.Round(common / .05);
                        for (int k = 0; k < starts; k++)
                        {
                            double t0 = origin + (k + .5) * .05;
                            bool swept = false, blown = false;
                            for (double s = 0; from + v * s <= to; s += .01)
                            {
                                double zz = from + v * s;
                                for (int i = 0; i < R.DrawerZ.Length && !swept; i++) swept = Math.Abs(zz - R.DrawerZ[i]) < R.DrawerPassLong / 2 && R.DrawerBlocked(i, R.RoofWalkX, t0 + s);
                                for (int i = 0; i < R.WindPhase.Length && !blown; i++) blown = zz > R.WindZ0(i) - R.BodyHalf && zz < R.WindZ1(i) + R.BodyHalf && R.WindBlowing(i, t0 + s);
                            }
                            if (!swept) noSweep++;
                            if (!blown) noBlow++;
                            if (!swept && !blown) clean++;
                        }
                        Check(clean <= .05 * starts, "at " + v + " m/s " + 100.0 * clean / starts + " % of the start times pass all five cells without stopping");
                        if (origin == 0) note += " at " + v.ToString("F1") + " m/s " + (100.0 * clean / starts).ToString("F1") + " % (the drawers alone " + (100.0 * noSweep / starts).ToString("F0") + " %, the jets alone " + (100.0 * noBlow / starts).ToString("F0") + " %);";
                    }
                Console.WriteLine("NOTE Royal vault roof gauntlet: steady walkers on the middle line pass all five cells without stopping" + note); });
            Test("Royal vault roof drawers (R928): three drawers 2.6 m long sweeping the walk's full 6 m out of cabinets on the west, the east and the west to the cell's open edge, never past it, on a 5.6 s cycle (rest 2.4, out 1.4, hold 0.4, back 1.4), their events 0, 1.9 and 3.7 s early; the faces at most 5.3 m/s; the warning in the rest's last second; a body on the walk's middle line blocked 2.03 s and clear at most 3.58 s a cycle; DrawerBlocked, DrawerClearFor and DrawerSafeToCross true to the reach, a pass stepped through every 1 ms", () => {
                double cycle = R.DrawerCycle, half = R.DrawerLong / 2;
                double[] dz = R.DrawerZ;
                Check(cycle == 5.6 && Math.Abs(R.DrawerRest + R.DrawerOutSeconds + R.DrawerHold + R.DrawerInSeconds - cycle) < 1e-12 && R.DrawerRest == 2.4 && R.DrawerOutSeconds == 1.4 && R.DrawerHold == .4 && R.DrawerInSeconds == 1.4
                      && R.DrawerPhase.Length == 3 && R.DrawerPhase[0] == 0 && R.DrawerPhase[1] == 1.9 && R.DrawerPhase[2] == 3.7 && R.DrawerLong == 2.6 && R.DrawerRamp == .25,
                      "rest 2.4, out 1.4, hold 0.4, back 1.4: 5.6 s a cycle; the drawers' events 0, 1.9 and 3.7 s early");
                Check(R.DrawerTravel == R.RoofWalkX1 - R.RoofWalkX0 && R.DrawerTravel == 6 && R.DrawerSide[0] == R.SideWest && R.DrawerSide[1] == R.SideEast && R.DrawerSide[2] == R.SideWest && R.CabinetDeep == 6.5 && R.CabinetTall == 3.5
                      && R.RoofWalkHalf + R.CabinetDeep < R.HallX1 && R.CabinetDeep >= R.DrawerTravel && R.DrawerKnockdown == 1.8 && R.DrawerShellBeyond == .3 && R.DrawerWarnSeconds == 1
                      && Math.Abs(R.DrawerPassLong - (R.DrawerLong + 2 * R.BodyHalf)) < 1e-12,
                      "a drawer sweeps the walk's full width out of a cabinet 6.5 m deep beside it (x 3..9.5 or -9.5..-3, inside the hall); west, east, west");
                int count = dz.Length;
                for (int i = 0; i < count; i++)
                {
                    int c = R.DrawerCell[i];
                    Check(Math.Abs(dz[i] - (R.RoofCellZ0(c) + R.RoofCellZ1(c)) / 2) < 1e-12 && dz[i] - half > R.RoofCellZ0(c) && dz[i] + half < R.RoofCellZ1(c) && !R.RoofCellWind[c] && R.RoofCellSide[c] == R.DrawerSide[i]
                          && R.RoofEdgeAt(dz[i], R.DrawerSide[i]) == R.RoofEdge.Cabinet && R.RoofEdgeAt(dz[i], -R.DrawerSide[i]) == R.RoofEdge.Open,
                          "drawer " + (i + 1) + " in the middle of cell " + c + " and inside it, its cabinet on side " + R.DrawerSide[i] + " and the open edge opposite");
                }
                foreach (double origin in VaultClocks)
                {
                    double peak = 0;
                    double[] lastFace = new double[count];
                    for (int i = 0; i < count; i++) lastFace[i] = R.DrawerFaceX(i, origin - .0005);
                    for (int k = 0; k < (int)Math.Round(2 * cycle / .001); k++)
                    {
                        double t = origin + (k + .5) * .001;
                        for (int i = 0; i < count; i++)
                        {
                            double face = R.DrawerFaceX(i, t), o = R.DrawerOut(i, t), reach = R.DrawerReachX(i, t);
                            int s = R.DrawerSide[i];
                            bool warn = R.DrawerWarn(i, t);
                            Check(Math.Abs(o - R.DrawerOut(0, t + R.DrawerPhase[i])) < 1e-6, "drawer " + (i + 1) + " is drawer 1 its phase sooner");
                            Check(face >= R.RoofWalkX0 - 1e-9 && face <= R.RoofWalkX1 + 1e-9 && Math.Abs(face - (s < 0 ? R.RoofWalkX0 + R.DrawerTravel * o : R.RoofWalkX1 - R.DrawerTravel * o)) < 1e-12
                                  && Math.Abs(reach - (face - s * R.DrawerShellBeyond)) < 1e-12, "the face within the walk, from its cabinet's edge toward the open one and never past it, the shell 0.3 m ahead: " + face);
                            peak = Math.Max(peak, Math.Abs(face - lastFace[i]) / .001);
                            lastFace[i] = face;
                            Check(!warn || (o == 0 && R.DrawerOut(i, t + R.DrawerWarnSeconds + .002) > 0), "warned, it comes out within the second");
                            Check(warn || o > 0 || R.DrawerOut(i, t + R.DrawerWarnSeconds - .002) == 0, "unwarned at rest, it stays in for the next second");
                            Check(R.DrawerCue(i, t) == (warn ? R.Cue.Warn : o > 0 ? R.Cue.Stop : R.Cue.Off), "the face cue: warning, red while out, dark in");
                            if (k % 10 == 0)
                                foreach (double bx in new[] { -2.0, 0, 2.0 })
                                    Check(R.DrawerBlocked(i, bx, t) == (s < 0 ? reach > bx - R.BodyHalf : reach < bx + R.BodyHalf), "DrawerBlocked: the reach at a body's near side at x " + bx);
                        }
                    }
                    Check(peak <= 5.3 && peak > 5.1, "the face at most 5.3 m/s: " + peak);
                    for (int i = 0; i < count; i++)
                    {
                        int ii = i;
                        double warned = VaultSeconds(t => R.DrawerWarn(ii, t), origin, cycle, .001);
                        double blocked = VaultSeconds(t => R.DrawerBlocked(ii, R.RoofWalkX, t), origin, cycle, .001), most = 0;
                        // Sampled off the 5 ms grid: the reach comes to the middle line exactly 0.585 s into the out stroke.
                        for (int k = 0; k < (int)Math.Round(cycle / .01); k++)
                        {
                            double t = origin + (k + .37) * .01, clear = R.DrawerClearFor(i, R.RoofWalkX, t);
                            most = Math.Max(most, clear);
                            Check(R.DrawerBlocked(i, R.RoofWalkX, t) == (clear == 0) && (clear == 0 || R.DrawerBlocked(i, R.RoofWalkX, t + clear) && !R.DrawerBlocked(i, R.RoofWalkX, t + clear - .02)),
                                  "DrawerClearFor ends as the reach comes to the body");
                            // A pass along the middle line from the stretch's south end, every 1 ms and at its end.
                            foreach (double v in new[] { R.KingRunSpeed, R.RunSpeed, R.SprintSpeed })
                            {
                                double cross = R.DrawerPassLong / v;
                                int met = 0, steps = (int)Math.Ceiling(cross / .001);
                                for (int q = 0; q <= steps; q++) if (R.DrawerBlocked(i, R.RoofWalkX, t + cross * q / steps)) met++;
                                Check(R.DrawerSafeToCross(i, R.RoofWalkX, t, v) == (met == 0), "DrawerSafeToCross true to the pass (" + met + " ms swept) at " + t + ", " + v + " m/s");
                            }
                        }
                        Check(Math.Abs(warned - 1.0) <= .002 && Math.Abs(blocked - 2.03) <= .02 && Math.Abs(most - 3.58) <= .05,
                              "warned 1 s; a body on the walk's middle line blocked 2.03 s and clear at most 3.58 s a cycle: " + warned + ", " + blocked + ", " + most);
                    }
                } });
            Test("Royal vault wind jets (R928): two jets on a 4.4 s cycle - idle 2.1, warning 0.7, blowing 1.6 - half a cycle apart, never both at once; the east jet over cell W1 blows west and the west jet over W2 blows east, each toward its cell's open edge at 3.5 m/s (R990, was 3.2) (x 1.2 in the air) in a box 2.5 m tall; the nozzle's lamp green while idle, warning 0.7 s, red while it blows; WindCalmFor, WindBlowsFor and WindSafeToCross true to the cycle; a body standing in a blowing cell is carried 5.6 m - off the open edge from all but the 0.4 m by the jet - and a runner leaning into it still gives 1.6 m", () => {
                double cycle = R.WindCycle;
                Check(cycle == 4.4 && R.WindIdleSeconds == 2.1 && R.WindWarnSeconds == .7 && R.WindBlowSeconds == 1.6 && Math.Abs(R.WindIdleSeconds + R.WindWarnSeconds + R.WindBlowSeconds - cycle) < 1e-12
                      && R.WindPhase.Length == 2 && R.WindPhase[0] == 0 && R.WindPhase[1] == 2.2 && R.WindDrift == 3.5 && R.WindAirScale == 1.2 && R.WindBoxTall == 2.5 && R.WindWallThick == .6 && R.WindWallTall == 3
                      && Math.Abs(R.WindPassLong - (R.RoofCellLong + 2 * R.BodyHalf)) < 1e-12, "spec v6 4's jets: idle 2.1, warning 0.7, blowing 1.6: 4.4 s; phases 0 and 2.2");
                Check(R.WindSide[0] == R.SideEast && R.WindDirection(0) == -1 && R.WindSide[1] == R.SideWest && R.WindDirection(1) == 1, "W1's jet stands east and blows toward -x, W2's west and blows toward +x");
                int jets = R.WindPhase.Length;
                for (int i = 0; i < jets; i++)
                {
                    int c = R.WindCell[i];
                    double mid = (R.WindZ0(i) + R.WindZ1(i)) / 2;
                    Check(R.RoofCellWind[c] && R.WindSide[i] == R.RoofCellSide[c] && R.WindZ0(i) == R.RoofCellZ0(c) && R.WindZ1(i) == R.RoofCellZ1(c) && R.RoofEdgeAt(mid, R.WindSide[i]) == R.RoofEdge.Jet
                          && R.RoofEdgeAt(mid, R.WindDirection(i)) == R.RoofEdge.Open, "jet " + (i + 1) + " on cell " + c + ": its wall on side " + R.WindSide[i] + ", the open edge where it blows");
                }
                string note = "";
                foreach (double origin in VaultClocks)
                    for (int i = 0; i < jets; i++)
                    {
                        double idle = 0, warn = 0, blow = 0;
                        for (int k = 0; k < (int)Math.Round(cycle / .001); k++)
                        {
                            double t = origin + (k + .5) * .001, calm = R.WindCalmFor(i, t), left = R.WindBlowsFor(i, t);
                            bool blowing = R.WindBlowing(i, t), warning = R.WindWarning(i, t);
                            Check(R.WindCue(i, t) == (blowing ? R.Cue.Stop : warning ? R.Cue.Warn : R.Cue.Go) && !(blowing && warning), "the nozzle's lamp: green while idle, warning, red while it blows");
                            Check(blowing == (calm == 0) && blowing == (left > 0) && warning == (calm > 0 && calm <= R.WindWarnSeconds)
                                  && (blowing ? R.WindBlowing(i, t + left - 1e-4) && !R.WindBlowing(i, t + left + 1e-4) : !R.WindBlowing(i, t + calm - 1e-4) && R.WindBlowing(i, t + calm + 1e-4)),
                                  "WindCalmFor ends as the jet starts to blow, WindBlowsFor as it stops; the warning is the calm's last 0.7 s, at " + t);
                            if (blowing) blow += .001;
                            else if (warning) warn += .001;
                            else idle += .001;
                            if (i == 1) Check(!(blowing && R.WindBlowing(0, t)) && blowing == R.WindBlowing(0, t + R.WindPhase[1]), "jet 2 is jet 1 half a cycle sooner; never both at once");
                        }
                        Check(Math.Abs(idle - 2.1) < .002 && Math.Abs(warn - .7) < .002 && Math.Abs(blow - 1.6) < .002, "idle 2.1, warning 0.7, blowing 1.6 s a cycle: " + idle + ", " + warn + ", " + blow);
                        foreach (double v in new[] { R.KingRunSpeed, R.RunSpeed, R.SprintSpeed })
                        {
                            double cross = R.WindPassLong / v, safeFor = 0;
                            for (int k = 0; k < (int)Math.Round(cycle / .01); k++)
                            {
                                double t0 = origin + (k + .5) * .01;
                                int met = 0, steps = (int)Math.Ceiling(cross / .001);
                                for (int q = 0; q < steps; q++) if (R.WindBlowing(i, t0 + cross * q / steps)) met++;
                                bool safe = R.WindSafeToCross(i, t0, v);
                                Check(safe ? met == 0 : met > 0 || R.WindCalmFor(i, t0) > cross - .002, "WindSafeToCross true to the pass (" + met + " ms blown) at " + t0 + ", " + v + " m/s");
                                if (safe) safeFor += .01;
                            }
                            Check(Math.Abs(safeFor - (R.WindIdleSeconds + R.WindWarnSeconds - cross)) <= .02, "at " + v + " m/s a body may step into the jet's cell for " + safeFor + " s a cycle");
                            if (origin == 0 && i == 0) note += " at " + v.ToString("F1") + " m/s " + safeFor.ToString("F2") + " s;";
                        }
                    }
                // Carried: standing still a body drifts WindDrift x WindBlowSeconds in one blow; leaning into it at a run it still gives
                // (WindDrift - RunSpeed) x WindBlowSeconds; in the air even a sprinter is carried.
                double carried = R.WindDrift * R.WindBlowSeconds, width = R.RoofWalkX1 - R.RoofWalkX0;
                Check(Math.Abs(carried - 5.6) < 1e-9 && carried < width && carried > width / 2 + R.BodyHalf && R.WindDrift > R.RunSpeed && R.WindDrift < R.SprintSpeed
                      && Math.Abs((R.WindDrift - R.RunSpeed) * R.WindBlowSeconds - 1.6) < 1e-9 && R.WindDrift * R.WindAirScale > R.SprintSpeed && R.WindBoxTall > R.HammerBodyTop + R.JumpApex,
                      "a standing body is carried 5.6 m of the walk's 6 (off the open edge from the middle line and from all but the 0.4 m by the jet; R990 3.2 -> 3.5 m/s); a runner leaning in gives 1.6 m, a sprinter holds on the floor but not in the air; the box over a jumper's head");
                Console.WriteLine("NOTE Royal vault wind jets: a body may step into a jet's cell and be out before it blows" + note + " standing still it is carried " + carried.ToString("F2") + " m in a blow, off the open edge within "
                                  + (width / 2 / R.WindDrift).ToString("F2") + " s from the middle line"); });
            Test("Royal vault scales (R928): four pans Ø6.5 in a 2 x 2 over the chasm at x -+4.9, z 138.55 and 148.35 - 3.3 m from the terrace, between the rows, between the columns and to the mint landing (the user's jump-and-dive gaps) - with launch lips 1.6 m either side of a column's line and a post in the middle; a pan's top is the terrace's level less 0.25 (column x roll + row x pitch): a pan sinks when its side is the heavier, pans of a row or a column move against each other, the diagonal one the most; the targets pull 0.5 a rider and sway 0.35 on 7 s and 5.5 s; ScaleStep at 0.02 s is a'' = 9 (a* - a) - 2.7 a', settles within 2 % in under 3 s and never leaves -1..1; neighbours and ledges never more than 0.5 m apart in height; every gap a dive's (R928): past a sprint jump alone, within a jump and a dive - a lone rider's next top always within a run's jump and dive on the middle line and a sprint's from off it", () => {
                Check(R.ScalePanDiameter == 6.5f && R.ScalePanThick == .4f && R.ScalePanX == 4.9f && R.ScaleArm == .25f && R.ScaleGain == .5f && R.ScaleSway == .35f && R.ScaleRollSwayPeriod == 7f
                      && R.ScalePitchSwayPeriod == 5.5f && R.ScaleOmega == 3f && R.ScaleDamping == .45f && R.ScaleWest == -1 && R.ScaleEast == 1 && R.ScaleSouth == -1 && R.ScaleNorth == 1, "spec v6 5's numbers");
                double r = R.ScalePanRadius;
                Check(r == 3.25 && Math.Abs(R.ScaleSouthZ - 138.55) < 1e-9 && Math.Abs(R.ScaleNorthZ - 148.35) < 1e-9 && R.ScalePanCentreX(R.ScaleWest) == -4.9f && R.ScalePanCentreX(R.ScaleEast) == 4.9f && R.ScalePanCentreZ(R.ScaleSouth) == (float)R.ScaleSouthZ
                      && R.ScalePanCentreZ(R.ScaleNorth) == (float)R.ScaleNorthZ, "pans Ø6.5 at x -+4.9, z 138.55 (south) and 148.35 (north)");
                Check(Math.Abs(R.ScaleSouthZ - r - R.ChasmZ0 - R.ScaleGap) < 1e-9 && Math.Abs(R.ScaleNorthZ - R.ScaleSouthZ - 2 * r - R.ScaleGap) < 1e-9 && Math.Abs(2 * R.ScalePanX - 2 * r - R.ScaleGap) < 1e-6 && Math.Abs(R.ChasmZ1 - R.ScaleNorthZ - r - R.ScaleGap) < 1e-9
                      && Math.Abs(R.ScaleLedgeGap(0) - 3.3) < 1e-9 && Math.Abs(R.ScaleRowGap(0) - 3.3) < 1e-9 && Math.Abs(R.ScaleColumnGap(0) - 3.3) < 1e-6,
                      "3.3 m from the terrace, between the rows, between the columns and to the mint landing");
                Check(R.ScaleLipHalf == 1.6 && R.ScaleLipHalf < r && R.ScalePanX - R.ScaleLipHalf > 0 && R.ScalePostDiameter == 1 && R.ScalePostX == 0 && Math.Abs(R.ScalePostZ - 143.45) < 1e-9
                      && Math.Sqrt(R.ScalePanX * R.ScalePanX + Math.Pow(R.ScalePostZ - R.ScaleSouthZ, 2)) - r > R.ScalePostDiameter / 2 + 1 && R.ScalePanX + r < R.HallX1 && R.Terrace - R.ScaleRiseMax - R.ScalePanThick > R.KillY1,
                      "launch lips 1.6 m either side of a column's line; the post Ø1.0 at (0, 143.45), clear of the four rims; the pans inside the hall, over the pit");
                // A pan's top: the terrace's level less ScaleArm (column x roll + row x pitch).
                for (int a = -4; a <= 4; a++)
                    for (int b = -4; b <= 4; b++)
                    {
                        float roll = a / 4f, pitch = b / 4f;
                        foreach (int column in new[] { R.ScaleWest, R.ScaleEast })
                            foreach (int row in new[] { R.ScaleSouth, R.ScaleNorth })
                            {
                                double top = R.ScalePanTop(column, row, roll, pitch);
                                Check(Math.Abs(top - (R.Terrace - R.ScaleArm * (column * roll + row * pitch))) < 1e-6 && Math.Abs(top - R.Terrace) <= R.ScaleRiseMax + 1e-6,
                                      "pan (" + column + ", " + row + ") at roll " + roll + ", pitch " + pitch + ": " + top + ", a ledge and a pan never more than 0.5 m apart in height");
                                Check(Math.Abs(top - R.ScalePanTop(-column, row, roll, pitch)) <= R.ScaleRiseMax + 1e-6 && Math.Abs(top - R.ScalePanTop(column, -row, roll, pitch)) <= R.ScaleRiseMax + 1e-6
                                      && Math.Abs(top - R.ScalePanTop(-column, -row, roll, pitch)) <= 2 * R.ScaleRiseMax + 1e-6 && Math.Abs(top + R.ScalePanTop(-column, -row, roll, pitch) - 2 * R.Terrace) < 1e-6,
                                      "two pans next to each other never more than 0.5 m apart in height; the diagonal one mirrors it about the terrace's level, 1.0 m at the most");
                            }
                        Check((R.ScalePanTop(R.ScaleEast, R.ScaleSouth, roll, pitch) < R.ScalePanTop(R.ScaleWest, R.ScaleSouth, roll, pitch)) == (roll > 0)
                              && (R.ScalePanTop(R.ScaleEast, R.ScaleNorth, roll, pitch) < R.ScalePanTop(R.ScaleEast, R.ScaleSouth, roll, pitch)) == (pitch > 0), "a positive roll sinks the east pans, a positive pitch the north ones");
                    }
                // R929: within a float's step at 8 (the terrace at 7.6 m: 7.6f + 0.5 is no float, and Mono may hand back its sum unrounded).
                Check(R.ScalePanTop(1, 1, 0, 0) == (float)R.Terrace && R.ScaleRiseMax == .5 && Math.Abs(R.ScalePanTop(1, 1, 1, 1) - (R.Terrace - .5)) < 1e-6 && Math.Abs(R.ScalePanTop(-1, -1, 1, 1) - (R.Terrace + .5)) < 1e-6,
                      "level at the terrace's height; 0.5 m under or over it at the most");
                // The targets: 0.5 a rider on the heavier side and a sway of 0.35 on the clock (the roll on 7 s, the pitch on 5.5 s and a
                // quarter turn on), within -1..1.
                foreach (double origin in VaultClocks)
                    for (int j = 0; j < 770; j++)
                    {
                        double t = origin + j * .1, sr = R.ScaleSway * Math.Sin(2 * Math.PI * R.Wrap(t, R.ScaleRollSwayPeriod) / R.ScaleRollSwayPeriod);
                        double sp = R.ScaleSway * Math.Cos(2 * Math.PI * R.Wrap(t, R.ScalePitchSwayPeriod) / R.ScalePitchSwayPeriod);
                        for (int more = 0; more <= 3; more++)
                            for (int less = 0; less <= 3; less++)
                            {
                                double wr = Math.Max(-1, Math.Min(1, R.ScaleGain * (more - less) + sr)), wp = Math.Max(-1, Math.Min(1, R.ScaleGain * (more - less) + sp));
                                Check(Math.Abs(R.ScaleRollTarget(more, less, t) - wr) < 2e-6 && Math.Abs(R.ScalePitchTarget(more, less, t) - wp) < 2e-6, "the targets with " + more + " riders on the one side and " + less + " on the other at " + t);
                            }
                        Check(Math.Abs(R.ScaleRollTarget(0, 0, t)) <= R.ScaleSway && Math.Abs(R.ScalePitchTarget(0, 0, t)) <= R.ScaleSway
                              && Math.Abs(R.ScaleRollTarget(0, 0, t + R.ScaleRollSwayPeriod) - R.ScaleRollTarget(0, 0, t)) < 1e-5 && Math.Abs(R.ScalePitchTarget(0, 0, t + R.ScalePitchSwayPeriod) - R.ScalePitchTarget(0, 0, t)) < 1e-5, "empty, the scales rock 0.35 either way, the roll every 7 s and the pitch every 5.5 s");
                    }
                Check(R.ScaleRollTarget(0, 0, 0) == 0f && Math.Abs(R.ScalePitchTarget(0, 0, 0) - .35f) < 1e-7 && Math.Abs(R.ScaleRollTarget(0, 0, 1.75) - .35f) < 1e-7 && R.ScaleRollTarget(1, 0, 0) == .5f && R.ScaleRollTarget(0, 1, 0) == -.5f
                      && R.ScalePitchTarget(1, 0, 1.375) > .49f && R.ScalePitchTarget(0, 1, 1.375) < -.49f && R.ScaleRollTarget(3, 0, 5.25) == 1f && R.ScaleRollTarget(0, 3, 1.75) == -1f,
                      "the roll's sway starts level, the pitch's at its top; a rider pulls its side down by half; three riders pin the state at a stop");
                // ScaleStep: one step is a'' = w^2 (a* - a) - 2 z w a' by semi-implicit Euler.
                float one = .2f, oneSpeed = -.4f;
                R.ScaleStep(ref one, ref oneSpeed, .7f, .02f);
                double wantSpeed = -.4 + (R.ScaleOmega * R.ScaleOmega * (.7 - .2) - 2 * R.ScaleDamping * R.ScaleOmega * -.4) * .02, wantState = .2 + wantSpeed * .02;
                Check(Math.Abs(oneSpeed - wantSpeed) < 1e-6 && Math.Abs(one - wantState) < 1e-6, "one step of 0.02 s: the speed first, then the state with the new speed: " + one + ", " + oneSpeed);
                string settle = "";
                foreach (float from in new[] { -1f, -.3f, 0f, .6f, 1f })
                    foreach (float target in new[] { -1f, -.5f, 0f, .35f, .5f, 1f })
                    {
                        float a = from, s = 0;
                        double settled = 0, over = 0, step = Math.Abs(target - from);
                        for (int k = 1; k <= 500; k++)
                        {
                            R.ScaleStep(ref a, ref s, target, .02f);
                            Check(a >= -1f && a <= 1f && !(a == 1f && s > 0) && !(a == -1f && s < 0), "the state stays within -1..1 and never pushes into a stop: " + a + ", " + s);
                            if (Math.Abs(a - target) > .02 * step) settled = k * .02;
                            over = Math.Max(over, (a - target) * Math.Sign(target - from));
                        }
                        Check(settled < 3.0 && Math.Abs(a - target) < 1e-4 && Math.Abs(s) < 1e-3 && over <= .21 * step + 1e-6, "from " + from + " to " + target + ": within 2 % of the step from " + settled + " s on, " + over + " over");
                        if (from == 0f && target == .5f) settle = "a step settles within 2 % in " + settled.ToString("F2") + " s, overshooting " + (100 * over / step).ToString("F0") + " %";
                    }
                // R928 (the user's "점프+슬라이딩을 통해서만"): every gap is ScaleGap on its middle line (the gap functions against the
                // round rims' geometry), past a sprint jump alone whatever the riders weigh and inside a jump and a dive.
                double king = R.KingRunSpeed, run = R.RunSpeed, sprint = R.SprintSpeed, kingSprint = R.KingRunSpeed / R.RunSpeed * R.SprintSpeed;
                Check(R.ScaleGap == 3.3 && Math.Abs(R.ScaleLedgeGap(0) - R.ScaleGap) < 1e-9 && Math.Abs(R.ScaleRowGap(0) - R.ScaleGap) < 1e-9 && Math.Abs(R.ScaleColumnGap(0) - R.ScaleGap) < 1e-6,
                      "3.3 m on every middle line: the terrace to a south pan, a column's two pans, a row's two pans, a north pan to the mint landing");
                for (int j = 0; j <= 160; j++)
                {
                    double d = j * .01, chord = Math.Sqrt(r * r - d * d);
                    double ledge = R.ScaleSouthZ - chord - R.ChasmZ0, far = R.ChasmZ1 - (R.ScaleNorthZ + chord), rows = R.ScaleNorthZ - R.ScaleSouthZ - 2 * chord, columns = 2 * R.ScalePanX - 2 * chord;
                    Check(Math.Abs(R.ScaleLedgeGap(d) - ledge) < 1e-9 && Math.Abs(R.ScaleLedgeGap(-d) - far) < 1e-9 && Math.Abs(R.ScaleRowGap(d) - rows) < 1e-9 && Math.Abs(R.ScaleColumnGap(d) - columns) < 1e-6,
                          "the gaps " + d + " m off the middle lines: the terrace's and the mint landing's, the rows', the columns'");
                }
                Check(Math.Abs(R.JumpReach(0, run) - run * R.JumpAirSeconds(0)) < 1e-12 && R.JumpReach(R.JumpApex, run) == 0 && Math.Abs(R.ScaleHopReach(R.TowerStep, king) - R.KingReach) < 1e-12
                      && Math.Abs(R.ScaleHopReach(0, king) - R.KingLevelReach) < 1e-12 && R.ScaleHopOk(0, 1.3, king) && !R.ScaleHopOk(0, 1.4, king),
                      "JumpReach (ScaleHopReach): the pace times the jump's air time onto that rise - the king's 1.15 m onto +0.5 m, 1.38 m level, nothing over the apex");
                Check(R.DiveBoost == 3 && R.DiveLift == 2.2 && R.DiveMaxSpeed == 8 && R.DiveAfter == .2 && R.DiveChest == .4
                      && Math.Abs(R.JumpDiveReach(0, run, 5) - R.JumpReach(0, run)) < .01 && R.JumpDiveReach(0, run, .2) > R.JumpDiveReach(0, run, .3) && R.JumpDiveReach(0, run, .3) > R.JumpReach(0, run) + 1
                      && R.JumpDiveReach(.5, run) < R.JumpDiveReach(0, run) && R.JumpDiveReach(-.5, run) > R.JumpDiveReach(0, run) && R.JumpDiveReach(5, run) == 0
                      && Math.Abs(R.ScaleDiveReach(0, run) - R.JumpDiveReach(0, run) - R.DiveChest) < 1e-12,
                      "JumpDiveReach: a dive after landing changes nothing, a sooner one goes further; it carries less onto a higher top; the chest lands 0.4 m ahead of the hips");
                double jumpBest = R.JumpReach(-R.ScaleRiseMax, sprint);
                Check(jumpBest < R.ScaleGap - .4 && !R.ScaleHopOk(-R.ScaleRiseMax, R.ScaleGap - .4, sprint),
                      "a sprint jump alone, even onto a pan 0.5 m lower, carries " + jumpBest + " m: short of the 3.3 m gap by more than 0.4 m (only a dive crosses)");
                Check(R.ScaleDiveOk(0, R.ScaleGap, run) && R.ScaleDiveOk(R.ScaleRiseMax, R.ScaleGap, run) && R.ScaleDiveOk(R.ScaleRiseMax, R.ScaleGap, sprint) && R.ScaleDiveOk(0, R.ScaleGap, king)
                      && R.ScaleDiveOk(R.ScaleRiseMax, R.ScaleGap, kingSprint) && R.ScaleDiveOk(R.ScaleRiseMax, R.ScaleLedgeGap(R.ScaleLipHalf), sprint) && R.ScaleDiveOk(R.ScaleRiseMax, R.ScaleRowGap(1), sprint),
                      "a jump and a dive crosses 3.3 m at a run onto a level pan or one 0.5 m higher, the king at its run onto a level one and at its sprint onto +0.5; a sprint's onto +0.5 from a lip's end or 1 m off a column's line");
                string reach = "";
                foreach (double rise in new[] { -R.ScaleRiseMax, 0, R.ScaleRiseMax })
                    reach += "; onto " + rise.ToString("+0.0;-0.0;0") + " m: a jump alone " + R.JumpReach(rise, sprint).ToString("F2") + " (sprint), a jump and a dive " + R.ScaleDiveReach(rise, king).ToString("F2") + " / "
                             + R.ScaleDiveReach(rise, run).ToString("F2") + " / " + R.ScaleDiveReach(rise, kingSprint).ToString("F2") + " / " + R.ScaleDiveReach(rise, sprint).ToString("F2") + " (king run / run / king sprint / sprint)";
                // A lone rider standing on a pan, the scales stepped at 0.02 s (20 s to settle, then the sways' common 77 s twice): the
                // rise to the next top - the north pan of its column, or the mint landing - against a jump and a dive (R928): at a run
                // on the middle line always, at a sprint from 1 m off it (a lip's end at the mint landing) always, the king's run on the
                // middle line some of the time; a sprint jump alone never.
                string riders = "";
                double common = 11 * R.ScaleRollSwayPeriod;
                Check(common == 14 * R.ScalePitchSwayPeriod && common == 77, "eleven of the roll's sways are fourteen of the pitch's: 77 s");
                foreach (double origin in VaultClocks)
                    foreach (int column in new[] { R.ScaleWest, R.ScaleEast })
                        foreach (int row in new[] { R.ScaleSouth, R.ScaleNorth })
                        {
                            var state = new float[4];
                            int east = column > 0 ? 1 : 0, north = row > 0 ? 1 : 0, n = (int)Math.Round(2 * common / .02);
                            double lo = double.MaxValue, hi = double.MinValue, wait = 0, longest = 0, share = 0;
                            double line = row < 0 ? R.ScaleRowGap(0) : R.ScaleLedgeGap(0), wide = row < 0 ? R.ScaleRowGap(1) : R.ScaleLedgeGap(R.ScaleLipHalf);
                            for (int k = -1000; k < n; k++)
                            {
                                VaultScaleTick(state, east, 1 - east, north, 1 - north, origin + k * .02, .02f);
                                Check(Math.Abs(state[0]) <= 1 && Math.Abs(state[2]) <= 1, "the state within -1..1");
                                if (k < 0) continue;
                                double own = R.ScalePanTop(column, row, state[0], state[2]), rise = (row < 0 ? R.ScalePanTop(column, R.ScaleNorth, state[0], state[2]) : R.Terrace) - own;
                                lo = Math.Min(lo, rise);
                                hi = Math.Max(hi, rise);
                                Check(R.ScaleDiveOk(rise, line, run) && R.ScaleDiveOk(rise, wide, sprint) && !R.ScaleHopOk(rise, line, sprint),
                                      "a lone rider on pan (" + column + ", " + row + ") always has the next top within a jump and a dive at a run on the middle line and at a sprint from off it, never a sprint jump alone: a rise of " + rise);
                                if (R.ScaleDiveOk(rise, line, king))
                                {
                                    share += 1.0 / n;
                                    wait = 0;
                                }
                                else
                                {
                                    wait += .02;
                                    longest = Math.Max(longest, wait);
                                }
                            }
                            double sway = row < 0 ? R.ScalePitchSwayPeriod : Math.Max(R.ScaleRollSwayPeriod, R.ScalePitchSwayPeriod);
                            Check(lo > 0 && hi < R.TowerHopRise && Math.Abs(hi - .44) < .01 && Math.Abs(lo - .06) < .01 && longest < sway,
                                  "a lone rider on pan (" + column + ", " + row + "): its own pan sinks, the next top " + lo + ".." + hi + " m higher; the king's run and dive on the middle line waits " + longest + " s at the most, within a sway");
                            if (origin == 0 && column == R.ScaleEast)
                                riders += "; on a " + (row < 0 ? "south pan the north one" : "north pan the mint landing") + " is " + lo.ToString("F2") + ".." + hi.ToString("F2") + " m higher (a run's jump and dive at the worst carries "
                                          + R.ScaleDiveReach(hi, run).ToString("F2") + " m of the line's " + line.ToString("F1") + ", a sprint's " + R.ScaleDiveReach(hi, sprint).ToString("F2") + " of " + wide.ToString("F2")
                                          + " m off it; the king's run and dive makes the line " + (100 * share).ToString("F0") + " % of the time, a wait of " + longest.ToString("F2") + " s at the most)";
                        }
                // Empty, the scales only rock: a south pan is never more than 0.19 m off the terrace, so a sprint's jump and dive takes
                // it from anywhere in a launch lip and a run's on the lip's middle at any time, and a sprint jump alone never.
                var empty = new float[4];
                double most = 0;
                for (int k = -1000; k < (int)Math.Round(common / .02); k++)
                {
                    VaultScaleTick(empty, 0, 0, 0, 0, k * .02, .02f);
                    if (k < 0) continue;
                    foreach (int column in new[] { R.ScaleWest, R.ScaleEast })
                    {
                        double rise = R.ScalePanTop(column, R.ScaleSouth, empty[0], empty[2]) - R.Terrace;
                        most = Math.Max(most, Math.Abs(rise));
                        Check(R.ScaleDiveOk(rise, R.ScaleLedgeGap(R.ScaleLipHalf), sprint) && R.ScaleDiveOk(rise, R.ScaleLedgeGap(0), run) && !R.ScaleHopOk(rise, R.ScaleLedgeGap(0), sprint),
                              "empty, a south pan is within a sprint's jump and dive from anywhere in its launch lip, a run's from its middle, never a sprint jump alone: a rise of " + rise);
                    }
                }
                Check(Math.Abs(most - .19) < .01, "empty, a south pan rocks at most 0.19 m off the terrace's level: " + most);
                foreach (int column in new[] { R.ScaleWest, R.ScaleEast })
                    foreach (int row in new[] { R.ScaleSouth, R.ScaleNorth })
                    {
                        double cx = R.ScalePanCentreX(column), cz = row < 0 ? R.ScaleSouthZ : R.ScaleNorthZ;
                        Check(R.ScaleOverPan(column, row, cx, cz) && R.ScaleOverPan(column, row, cx + r - .01, cz) && !R.ScaleOverPan(column, row, cx + r + .01, cz) && R.ScaleOverPan(column, row, cx, cz - r + .01)
                              && !R.ScaleOverPan(column, row, cx + r * .8, cz + r * .8) && !R.ScaleOverPan(-column, row, cx, cz) && !R.ScaleOverPan(column, -row, cx, cz) && !R.ScaleOverPan(column, row, R.ScalePostX, cz),
                              "ScaleOverPan: pan (" + column + ", " + row + ")'s round deck, not its neighbours' nor the spine");
                    }
                Console.WriteLine("NOTE Royal vault scales: " + settle + "; empty, a south pan rocks " + most.ToString("F2") + " m either way of the terrace; a lone rider" + riders.Substring(1) + "; reach" + reach); });
            Test("Royal vault rolls (R928): the ramp's three 2.6 m lanes inside its floor and apart; holes by its top, a grate by its foot (a roll gone on the mint landing), along the ramp's own slope; gold coins Ø1.6 whose hit reaches a body anywhere in their lane (step aside), gold bars Ø0.5 leaving no room beside them; ten minutes of the spawner's schedule, 30 seeds, keep RollingSchedule's three rules with its own gaps, never short of a lane, using every lane, about 40 % coins; the hits as spec v5 4.5", () => {
                double half = R.RollLaneWide / 2;
                double[] lanes = R.RampRollLaneX;
                Check(R.RollLaneWide == 2.6 && lanes.Length == 3 && Math.Abs(lanes[0] + 8.0 / 3) < 1e-9 && lanes[1] == 0 && Math.Abs(lanes[2] - 8.0 / 3) < 1e-9, "spec v5's lanes: x -2.667, 0, 2.667");
                for (int l = 0; l < lanes.Length; l++)
                    Check(lanes[l] - half >= R.RampX0 - 1e-9 && lanes[l] + half <= R.RampX1 + 1e-9 && (l == 0 || lanes[l] - lanes[l - 1] >= R.RollLaneWide - 1e-9), "the ramp's lane " + l + " on its floor, apart from the one before");
                Check(R.RampRollHoleZ < R.RampZ1 && Math.Abs(R.RampZ1 - R.RampRollHoleZ - .4) < 1e-9 && R.RampRollHoleZ > R.RampRollDrainZ && R.RampRollDrainZ > R.RampZ0 && Math.Abs(R.RampRollDrainZ - R.RampZ0 - .4) < 1e-9
                      && R.RampRollDrainZ - 1 >= R.MintLandingZ0, "out of holes 0.4 m under the ramp's top into a grate 0.4 m over its foot; RollingSpawner sinks a roll through the grate's last metre and lets it go there, on the mint landing");
                Check(R.RampRollProfileZ.Length == 2 && R.RampRollProfileZ[0] == R.RampZ1 && R.RampRollProfileZ[1] == R.RampZ0 && R.RampRollProfileY[0] == R.Finale && R.RampRollProfileY[1] == R.Terrace, "the profile's corners are the ramp's own ends (R927)");
                for (double zz = R.RampZ0 - 2; zz <= R.RampZ1 + 2; zz += .25)
                {
                    double ramp = zz <= R.RampZ0 ? R.Terrace : zz >= R.RampZ1 ? R.Finale : R.Terrace + (R.Finale - R.Terrace) * (zz - R.RampZ0) / (R.RampZ1 - R.RampZ0);
                    Check(Math.Abs(R.RollProfile(R.RampRollProfileZ, R.RampRollProfileY, zz) - ramp) < 1e-9, "the ramp's rolls ride its slope at z " + zz);
                }
                Check(R.RollSpeed == 4.5 && R.RollWarning == .8 && R.RollBigDiameter == 1.6 && R.RollSmallDiameter == .5 && R.RollBigKnockdown > 0 && R.RampRollBigPush == 4 && R.RampRollBigLift == 1 && R.RollSmallPush == 3
                      && R.RollSmallLift == 1 && R.RampRollSalt == 2, "spec v5 4.5's rolls and hits (the ramp's coins 4 and 1, not 6 and 2: a pawn slid down the slope); the spawner's own stream");
                // RollingSpawner strikes a coin (a disc: thinner across than it is round) RollStrikeReach past its rim and faces, and a
                // bar (a log) with a capsule RollStrikeReach round it: a pawn whose middle is CoinDodge off a coin's line is passed
                // inside the coin's own lane, a bar leaves no room for a body beside it.
                Check(R.RollStrikeReach == .12 && R.RollBigThick < R.RollBigDiameter && Math.Abs(R.CoinDodge - (R.RollBigThick / 2 + R.RollStrikeReach + R.BodyHalf)) < 1e-12
                      && R.CoinDodge + R.BodyHalf < half && R.RollSmallLength <= R.RollLaneWide && (R.RollLaneWide - R.RollSmallLength) / 2 < 2 * R.BodyHalf,
                      "a coin to step aside from inside its lane (" + R.CoinDodge.ToString("F2") + " m off its line), a bar to change lanes for");
                var rules = R.RampRollRules();
                double min = R.RampRollMinGap, max = R.RampRollMaxGap;
                Check(rules.Lanes == lanes.Length && rules.MinGap == min && rules.MaxGap == max && min == 1.4 && max == 2.2 && rules.Lanes * rules.MinGap >= rules.SameLane,
                      "the spawner's rules: its lanes and gaps, enough lanes that rule 1 never runs short (" + rules.Lanes + " x " + rules.MinGap + " s >= " + rules.SameLane + " s)");
                for (int seed = 1; seed <= 30; seed++)
                {
                    var s = new RollingSchedule(SeededSchedule.Hash(seed, R.RampRollSalt), 1000.0, rules);
                    s.Advance(1600.0);
                    Check(s.Count > 600 / max - 2 && s.Count < 600 / min + 2, "a roll every " + min + " to " + max + " s: " + s.Count);
                    var used = new int[lanes.Length];
                    int big = 0;
                    for (int i = 0; i < s.Count; i++)
                    {
                        var e = s[i];
                        Check(e.Serial == i && e.Lane >= 0 && e.Lane < lanes.Length, "serials in order, lanes in range");
                        used[e.Lane]++;
                        if (e.Statue) big++;
                        if (i > 0) Check(e.Time - s[i - 1].Time >= min - 1e-9 && e.Time - s[i - 1].Time <= max + 1e-9, "the gap within " + min + " ~ " + max + " s");
                        int inWindow = e.Statue ? 1 : 0;
                        for (int j = i - 1; j >= 0 && e.Time - s[j].Time < rules.StatueWindow; j--)
                        {
                            var o = s[j];
                            if (e.Time - o.Time < rules.SameLane) Check(o.Lane != e.Lane, "rule 1, seed " + seed);
                            if (e.Statue && o.Statue && e.Time - o.Time < rules.NeighbourStatue) Check(Math.Abs(o.Lane - e.Lane) != 1, "rule 2 (a lane to step aside into stays free), seed " + seed);
                            if (e.Statue && o.Statue) inWindow++;
                        }
                        Check(inWindow <= rules.StatuesPerWindow, "rule 3, seed " + seed);
                    }
                    for (int l = 0; l < lanes.Length; l++) Check(used[l] > 50, "lane " + l + " used: " + used[l]);
                    double share = (double)big / s.Count;
                    Check(share > .3 && share <= .41, "the coins' share " + share);
                }
                Console.WriteLine("NOTE Royal vault rolls: down the ramp " + ((R.RampRollHoleZ - R.RampRollDrainZ) / R.RollSpeed).ToString("F2") + " s; a coin's hit reaches " + (R.RollBigThick / 2 + R.RollStrikeReach).ToString("F2")
                                  + " m either side of its mid-plane, so a pawn steps " + R.CoinDodge.ToString("F2") + " m aside inside its 2.6 m lane"); });
            Test("Royal vault door (R1003): a bank vault's round door on a hinge - the leaf Ø7 (a 0.65 m plate, a 0.5 m plug behind it tapering 3.12 -> 2.95) over the round opening Ø6.4 whose centre stands 1.6 m over the floor (a sill flat 2.77 m either side), hung on a post 3.75 m east of the middle and 0.95 m out from the wall's face, swings 90 deg out over the 8.5 m balcony, its free edge 7.30 m from the post; a 10 s cycle (swing 2.2, open 2.8, swing 2.2, shut 2.8, the wheel and the bolts inside the shut time); passable 4.18 s of 10 - from 71 deg, while the leaf and its plug are a body's half past the middle line at every body height - with a 1.7 s mean and a 5.8 s longest wait; its free edge at most 8.2 m/s; the plug swings clear of the bore and the leaf of the post; the countdown 3 2 1 ending as it opens, the closing warning its last second, the three lamps and the signs in order", () => {
                double period = R.DoorPeriod, start = R.DoorPassableStart, end = R.DoorPassableEnd, pass = R.DoorPassWidth;
                Check(R.DoorRadius == 3.5 && R.DoorOpeningRadius == 3.2 && R.DoorCentreAbove == 1.6 && R.DoorRadius - R.DoorOpeningRadius >= .25 && R.DoorPlugRadius < R.DoorOpeningRadius
                      && R.DoorPlugBackRadius < R.DoorPlugRadius && R.DoorZ == (R.DoorWallZ0 + R.DoorWallZ1) / 2 && Math.Abs(R.DoorHingeZ - (R.DoorWallZ0 - R.DoorHingeAhead)) < 1e-12
                      && R.DoorLeafZ0 > 0 && Math.Abs(R.DoorLeafZ1 - R.DoorLeafZ0 - R.DoorThick) < 1e-12 && Math.Abs(R.DoorHingeAhead - R.DoorLeafZ1 - R.DoorGap) < 1e-12
                      && R.DoorPlugZ1 - R.DoorHingeAhead < R.DoorWallZ1 - R.DoorWallZ0 && R.DoorHingeX > R.DoorRadius && R.DoorHingeX + R.DoorHingeRadius < R.BalconyX1
                      && Math.Sqrt(Math.Pow(R.DoorHingeX - R.DoorRadius, 2) + R.DoorLeafZ0 * R.DoorLeafZ0) > R.DoorHingeRadius && R.DoorHingeTall > R.DoorCentreAbove,
                      "the leaf covers the opening by 0.3 m, the plug inside the bore and the wall, the hinge's post east of the leaf, never touched by it");
                Check(Math.Abs(R.DoorSweep - 7.2997) < .001 && R.DoorSweep < R.BalconyZ1 - R.BalconyZ0 - R.DoorHingeAhead && Math.Abs(R.BalconyZ1 - R.BalconyZ0 - 8.5) < 1e-9
                      && Math.Abs(R.DoorLeafWest(1) - (R.DoorHingeX - R.DoorPlugZ1)) < 1e-9 && R.DoorHingeX - R.DoorLeafZ0 + 1e-9 < R.BalconyX1 && Math.Abs(R.DoorLeafWest(0) + Math.Sqrt(R.DoorRadius * R.DoorRadius - .16)) < 1e-9,
                      "swung open the leaf lies along the balcony's east side (x 2.4..3.55), its free edge 7.30 m from the post: inside the 8.5 m balcony with 0.25 m to its south edge");
                Check(Math.Abs(R.DoorSillHalf - 2.7713) < .001 && Math.Abs(R.DoorSillHalf - Math.Sqrt(R.DoorOpeningRadius * R.DoorOpeningRadius - R.DoorCentreAbove * R.DoorCentreAbove)) < 1e-12
                      && R.DoorCentreAbove - R.DoorRadius < 0 && R.DoorCentreAbove + R.DoorOpeningRadius > R.HammerBodyTop + 2 && R.DoorPassHeight == Math.Min(R.DoorCentreAbove, R.HammerBodyTop)
                      && Math.Abs(R.DoorPassWidth - (Math.Sqrt(R.DoorOpeningRadius * R.DoorOpeningRadius - Math.Pow(R.DoorPassHeight - R.DoorCentreAbove, 2)) + R.BodyHalf)) < 1e-12 && Math.Abs(R.DoorPassWidth - 3.4749) < .001,
                      "the floor cuts the opening: a flat sill 2.77 m either side of the middle, the leaf cut at the floor, the opening's top 4.8 m up; judged 1.2 m up (a standing piece's top), where 3.47 m must be clear");
                Check(Math.Abs(R.DoorShutHold - 2.8) < 1e-12 && R.DoorPeriod == 10 && R.DoorSwing == 2.2 && R.DoorOpenHold == 2.8 && R.DoorSwingDegrees == 90 && R.DoorClosingWarnSeconds == 1
                      && R.DoorShovePush > 0 && R.DoorShoveLift >= 0 && R.DoorUnlock + R.DoorLock <= R.DoorShutHold,
                      "swing 2.2, open 2.8, swing 2.2, shut 2.8: 10 s; unlocking and locking inside the shut time");
                Check(Math.Abs(end - start - 4.176) <= .01 && R.DoorClearWidth(start) >= pass && R.DoorClearWidth(start - 1e-6) < pass && R.DoorClearWidth(end - 1e-6) >= pass && R.DoorClearWidth(end + 1e-6) < pass
                      && Math.Abs(R.DoorSwingDegrees * R.DoorOpen(start) - 71.0) < .1,
                      "passable 4.18 s a period, from 71 deg, just while 3.47 m are clear 1.2 m up: " + (end - start));
                double full = Math.Sqrt(R.DoorOpeningRadius * R.DoorOpeningRadius - Math.Pow(R.DoorPassHeight - R.DoorCentreAbove, 2)) + R.DoorLeafWest(1);
                Check(R.DoorClearWidth(0) == 0 && Math.Abs(R.DoorClearWidth(R.DoorSwing + 1) - full) < 1e-9 && Math.Abs(full - 5.575) < .001, "shut nothing is clear, open 5.57 m (the plug of the open leaf 0.78 m into the opening's east side)");
                // The leaf at a turn of `a` deg, seen from above h m over the floor: its plate's and plug's corners (x, z) turned about
                // the hinge (z towards the wall from the hinge's axis), as RoyalVaultBuilder hangs it.
                IEnumerable<(double x, double z)> Leaf(double a, double h)
                {
                    double y = h - R.DoorCentreAbove, c = Math.Cos(a * Math.PI / 180), s = Math.Sin(a * Math.PI / 180);
                    foreach (var (r, z) in new[] { (R.DoorRadius, R.DoorLeafZ0), (R.DoorRadius, R.DoorLeafZ1), (R.DoorPlugRadius, R.DoorLeafZ1), (R.DoorPlugBackRadius, R.DoorPlugZ1) })
                    {
                        if (r * r <= y * y) continue;
                        foreach (double side in new[] { -1.0, 1.0 })
                        {
                            double x = side * Math.Sqrt(r * r - y * y) - R.DoorHingeX;
                            yield return (R.DoorHingeX + x * c - z * s, x * s + z * c);
                        }
                    }
                }
                // A standing piece walking the middle line from the moment the door turns passable: no part of its outline (BodyHalf
                // either side, HammerBodyTop tall) inside the leaf or outside the opening.
                double turned = R.DoorSwingDegrees * R.DoorOpen(start);
                for (double h = .02; h <= R.HammerBodyTop + 1e-9; h += .02)
                {
                    double dy = R.DoorCentreAbove - h;
                    Check(Leaf(turned, h).All(p => p.x >= R.BodyHalf - 1e-9) && Math.Sqrt(R.DoorOpeningRadius * R.DoorOpeningRadius - dy * dy) >= R.BodyHalf,
                          "a standing piece walking the middle line clears the leaf and the opening " + h + " m up as the door turns passable");
                }
                // The plug never reaches the bore's round as it swings out (its west back corner comes nearest, 0.10 m), and the
                // plate's corners keep their distance from the post.
                double nearest = 9;
                for (double a = 0; a <= R.DoorSwingDegrees + 1e-9; a += .5)
                    for (double h = R.DoorFloorGap; h <= R.DoorCentreAbove + R.DoorRadius; h += .05)
                        foreach (var p in Leaf(a, h))
                            if (p.z > R.DoorHingeAhead + 1e-9) nearest = Math.Min(nearest, R.DoorOpeningRadius - Math.Sqrt(p.x * p.x + Math.Pow(h - R.DoorCentreAbove, 2)));
                Check(nearest > .05, "the plug swings clear of the bore's round: " + nearest + " m at the nearest");
                string[] order = { "3", "2", "1", "열림", "닫힘", "" };
                double careful = 0;
                foreach (double origin in VaultClocks)
                {
                    double passable = 0, waits = 0, longest = 0, peak = 0, warned = 0, last = R.DoorOpen(origin - .0005), lastBolts = R.DoorBoltsIn(origin - .0005), lastWheel = R.DoorWheelTurn(origin - .0005);
                    int samples = (int)Math.Round(2 * period / .001);
                    var signs = new List<string>();
                    for (int k = 0; k < samples; k++)
                    {
                        double t = origin + (k + .5) * .001, wait = R.DoorOpensIn(t), open = R.DoorPassableFor(t), o = R.DoorOpen(t), bolts = R.DoorBoltsIn(t), wheel = R.DoorWheelTurn(t);
                        int count = R.DoorCountdown(t);
                        bool closing = R.DoorClosingWarn(t);
                        string sign = R.DoorSign(t, out R.Cue look);
                        Check((open > 0) == (wait == 0) && (open > 0) == (R.DoorClearWidth(t) >= pass), "passable just while 3.47 m are clear, waiting otherwise");
                        Check(count == (wait > 0 && wait <= 3 ? (int)Math.Ceiling(wait) : 0) && closing == (open > 0 && open <= R.DoorClosingWarnSeconds), "the countdown and the closing warning");
                        Check(sign == (count > 0 ? count.ToString() : closing ? "닫힘" : open > 0 ? "열림" : "")
                              && look == (count > 0 ? R.Cue.Off : closing ? R.Cue.Warn : open > 0 ? R.Cue.Go : R.Cue.Off), "the sign: digits in ink, 열림 green, 닫힘 warning, else empty");
                        for (int lamp = 1; lamp <= 3; lamp++)
                            Check(R.DoorLampCue(lamp, t) == (open > 0 ? (closing ? R.Cue.Warn : R.Cue.Go) : count >= lamp ? R.Cue.Stop : R.Cue.Off),
                                  "lamp " + lamp + ": red from the countdown's " + lamp + ", green while passable, warning while closing, dark otherwise");
                        Check(bolts >= 0 && bolts <= 1 && wheel >= 0 && wheel <= R.DoorWheelTurns && (o <= 0 || (bolts == 1 && wheel == R.DoorWheelTurns))
                              && Math.Abs(bolts - lastBolts) < .005 && Math.Abs(wheel - lastWheel) < .005,
                              "the bolts drawn in and the wheel turned whenever the leaf is off the wall; both move smoothly, only while it is shut");
                        if (signs.Count == 0 || signs[signs.Count - 1] != sign) signs.Add(sign);
                        if (open > 0) passable += .001;
                        if (closing) warned += .001;
                        waits += wait / samples;
                        longest = Math.Max(longest, wait);
                        peak = Math.Max(peak, Math.Abs(o - last) * R.DoorSwingDegrees * Math.PI / 180 * R.DoorSweep / .001);
                        last = o;
                        lastBolts = bolts;
                        lastWheel = wheel;
                        if (origin == 0 && k % 10 == 0)
                        {
                            double c = 0;
                            while ((R.DoorPassableFor(t + c) <= 0 || R.DoorClosingWarn(t + c)) && c < period) c += .01;
                            careful += c / (samples / 10);
                        }
                    }
                    Check(Math.Abs(passable / 2 - 4.176) <= .01 && Math.Abs(warned / 2 - 1.0) <= .005, "passable 4.18 s and warning 1.0 s a period: " + passable / 2 + ", " + warned / 2);
                    Check(Math.Abs(waits - 1.7) <= .1 && Math.Abs(longest - (period - (end - start))) <= .01, "a 1.7 s mean wait, 5.8 s at the longest: " + waits + ", " + longest);
                    Check(peak <= 8.25 && peak > 8.1, "the free edge at most 8.2 m/s: " + peak);
                    int at = Array.IndexOf(order, signs[0]);
                    Check(signs.Count >= 12 && at >= 0, "the signs come round twice: " + string.Join(" ", signs));
                    for (int i = 0; i < signs.Count; i++) Check(signs[i] == order[(at + i) % order.Length], "the signs in order: " + string.Join(" / ", signs));
                    double t1 = origin;
                    while (R.DoorOpensIn(t1) == 0) t1 += .01;
                    double opens = t1 + R.DoorOpensIn(t1), closes = opens + (end - start);
                    Check(R.DoorCountdown(opens - 3 - 1e-4) == 0 && R.DoorCountdown(opens - 3 + 1e-4) == 3 && R.DoorCountdown(opens - 1e-4) == 1
                          && R.DoorPassableFor(opens - 1e-4) == 0 && R.DoorCountdown(opens + 1e-4) == 0 && R.DoorPassableFor(opens + 1e-4) > 0,
                          "3, 2, 1 through the last three seconds, ending just as it opens");
                    Check(!R.DoorClosingWarn(closes - R.DoorClosingWarnSeconds - 1e-4) && R.DoorClosingWarn(closes - R.DoorClosingWarnSeconds + 1e-4)
                          && R.DoorClosingWarn(closes - 1e-4) && !R.DoorClosingWarn(closes + 1e-4) && R.DoorPassableFor(closes + 1e-4) == 0,
                          "the closing warning through the last second");
                }
                Console.WriteLine("NOTE Royal vault door: passable " + (end - start).ToString("F2") + " s of 10, a 1.7 s mean wait, " + careful.ToString("F2")
                                  + " s for a pawn that will not step in under the closing warning (spec v5 4.8 expects about 2.5 s; acceptance 1.5-4 s); the leaf's free edge at 8.2 m/s at the most (R928's disc rolled at 6.9)"); });
            Test("Royal vault board (R928): an 8 x 8 board of 1.5 m squares (x -6..6, z 179.4..191.4 at y 9.6), ranks 1 and 8 fixed, the 48 tiles of ranks 2..7 turning down 90 deg about their west edges; every 3.2 s one pattern: warned 0.9 s, opening 0.25, open 1.15, closing 0.25, resting 0.65; over 200 000 patterns rooks' ranks 20 %, rooks' files 25 %, bishops 30 %, knights 25 % (each within 1 %), never two rooks' ranks in a row, the same pattern for the same n every call; none of the 110 patterns opens ranks 1 or 8 or more than 27 tiles (11 at the most), and every point of the board lies within 2 m of a shut square through every pattern (1.5 m at the most, by a wall), so a warned pawn steps off in the warning even at a run; BoardTileOpen, the warning, ShutFor and the rims true to the pattern", () => {
                Check(R.BoardFiles == 8 && R.BoardRanks == 8 && R.BoardSquare == 1.5 && R.BoardX1 - R.BoardX0 == R.BoardFiles * R.BoardSquare && R.BoardZ1 - R.BoardZ0 == R.BoardRanks * R.BoardSquare
                      && Math.Abs(R.BoardZ0 - 179.4) < 1e-9 && Math.Abs(R.BoardZ1 - 191.4) < 1e-9 && R.BoardX0 == -6 && R.BoardTile < R.BoardSquare && R.BoardTileThick == .3 && R.BoardTileDegrees == 90 && R.BoardWallTop == R.Finale + 6 && R.BoardPhase == 0,
                      "spec v5 4.9's board, moved to z 179.4..191.4 at the finale's 8 m (v6 6; R928 the wider scales)");
                for (int f = 1; f <= 8; f++) Check(R.BoardFileAt(R.BoardSquareX(f)) == f && R.BoardFileAt(R.BoardSquareX(f) - .74) == f && R.BoardFileAt(R.BoardSquareX(f) + .74) == f, "file " + f);
                for (int rk = 1; rk <= 8; rk++) Check(R.BoardRankAt(R.BoardSquareZ(rk)) == rk && R.BoardTileRank(rk) == (rk >= 2 && rk <= 7), "rank " + rk);
                Check(R.BoardFileAt(R.BoardX0 - .01) == 0 && R.BoardRankAt(R.BoardZ1 + .01) == 0 && R.BoardFileAt(R.BoardX1) == 8 && R.BoardRankAt(R.BoardZ0) == 1, "off the board: 0");
                Check(Math.Abs(R.BoardWarn + R.BoardOpenStroke + R.BoardOpenHold + R.BoardCloseStroke + R.BoardRest - R.BoardPeriod) < 1e-12 && R.BoardPeriod == 3.2 && R.BoardWarn == .9,
                      "warned 0.9, opening 0.25, open 1.15, closing 0.25, rest 0.65: 3.2 s");
                // Every distinct pattern: 6 rooks' ranks, 8 rooks' files, 48 bishops and 48 knights.
                var all = new List<R.BoardMove>();
                for (int rk = 2; rk <= 7; rk++) all.Add(new R.BoardMove { Kind = R.BoardKind.RookRank, File = 1, Rank = rk });
                for (int f = 1; f <= 8; f++) all.Add(new R.BoardMove { Kind = R.BoardKind.RookFile, File = f, Rank = 2 });
                foreach (var kind in new[] { R.BoardKind.Bishop, R.BoardKind.Knight })
                    for (int f = 1; f <= 8; f++)
                        for (int rk = 2; rk <= 7; rk++) all.Add(new R.BoardMove { Kind = kind, File = f, Rank = rk });
                int most = 0;
                double far = 0;
                foreach (var m in all)
                {
                    int open = R.BoardOpenCount(m);
                    most = Math.Max(most, open);
                    Check(open > 0 && open <= 27, m.Kind + " at " + m.File + ", " + m.Rank + " opens " + open + " tiles");
                    for (int f = 1; f <= 8; f++) Check(!R.BoardOpens(m, f, 1) && !R.BoardOpens(m, f, 8), "ranks 1 and 8 never open");
                    // Every open square's points (a 7 x 7 grid over it): the nearest shut square within 2 m.
                    for (int f = 1; f <= 8; f++)
                        for (int rk = 2; rk <= 7; rk++)
                        {
                            if (!R.BoardOpens(m, f, rk)) continue;
                            for (int q = 0; q < 49; q++)
                            {
                                double px = R.BoardSquareX(f) + R.BoardSquare * (q % 7 / 6.0 - .5), pz = R.BoardSquareZ(rk) + R.BoardSquare * (q / 7 / 6.0 - .5), best = double.MaxValue;
                                for (int f2 = 1; f2 <= 8; f2++)
                                    for (int r2 = 1; r2 <= 8; r2++)
                                    {
                                        if (R.BoardOpens(m, f2, r2)) continue;
                                        double dx = Math.Max(0, Math.Abs(px - R.BoardSquareX(f2)) - R.BoardSquare / 2), dz = Math.Max(0, Math.Abs(pz - R.BoardSquareZ(r2)) - R.BoardSquare / 2);
                                        best = Math.Min(best, Math.Sqrt(dx * dx + dz * dz));
                                    }
                                far = Math.Max(far, best);
                            }
                        }
                }
                Check(all.Count == 110 && most == 11 && far <= 2 && Math.Abs(far - 1.5) < 1e-9 && far / R.RunSpeed <= R.BoardWarn && 2 / R.RunSpeed <= R.BoardWarn,
                      "at most " + most + " tiles open, every point of the board within " + far + " m of a shut square; a runner covers 2 m in the warning");
                // 200 000 patterns from the hash.
                var counts = new int[4];
                var lastKind = R.BoardPattern(-100001).Kind;
                for (long nn = -100000; nn < 100000; nn++)
                {
                    var m = R.BoardPattern(nn);
                    counts[(int)m.Kind]++;
                    Check(m.File >= 1 && m.File <= 8 && m.Rank >= 2 && m.Rank <= 7 && !(m.Kind == R.BoardKind.RookRank && lastKind == R.BoardKind.RookRank),
                          "pattern " + nn + ": a centre on the tiles, never two rooks' ranks in a row");
                    var again = R.BoardPattern(nn);
                    Check(again.Kind == m.Kind && again.File == m.File && again.Rank == m.Rank, "the same pattern for the same n");
                    lastKind = m.Kind;
                }
                double[] want = { R.BoardShareRookRank, R.BoardShareRookFile, R.BoardShareBishop, R.BoardShareKnight };
                for (int i = 0; i < 4; i++) Check(Math.Abs(counts[i] / 200000.0 - want[i]) < .01, (R.BoardKind)i + " " + counts[i] / 2000.0 + " % of the patterns, the spec's " + 100 * want[i] + " %");
                // The tiles through time.
                foreach (double origin in VaultClocks)
                    for (int j = 0; j < 4000; j++)
                    {
                        double t = origin + (j + .5) * .004, u = R.BoardPatternTime(t);
                        long nn = R.BoardPatternAt(t);
                        var m = R.BoardPattern(nn);
                        Check(Math.Abs(nn * R.BoardPeriod + u - t) < 1e-6 && u >= 0 && u < R.BoardPeriod, "the pattern at t and how far into it");
                        int f = 1 + j % 8, rk = 1 + (j / 8) % 8;
                        bool opens = R.BoardOpens(m, f, rk);
                        double open = R.BoardTileOpen(f, rk, t), shut = R.BoardShutFor(f, rk, t);
                        Check(open == (opens ? R.BoardStroke(u) : 0) && R.BoardTileWarn(f, rk, t) == (opens && u < R.BoardWarn)
                              && R.BoardTileAway(f, rk, t) == (opens && u >= R.BoardWarn && u < R.BoardPeriod - R.BoardRest), "the tile at file " + f + ", rank " + rk + " as its pattern says");
                        Check(R.BoardCue(f, rk, t) == (R.BoardTileWarn(f, rk, t) ? R.Cue.Warn : R.BoardTileAway(f, rk, t) ? R.Cue.Stop : R.Cue.Off), "the rim: warning, red while away, dark");
                        Check(R.BoardTileAway(f, rk, t) ? shut == 0
                              : shut > 0 && (shut == R.BoardLookPatterns * R.BoardPeriod || R.BoardTileOpen(f, rk, t + shut - 1e-4) == 0 && R.BoardTileAway(f, rk, t + shut + 1e-4)),
                              "ShutFor ends as the tile starts to open, at " + t);
                    }
                // Blind walkers straight up a file at a steady speed: down a tile more than a third open under them.
                string note = "";
                foreach (double v in new[] { R.RunSpeed, R.SprintSpeed })
                {
                    int falls = 0, trials = 3000;
                    for (int j = 0; j < trials; j++)
                    {
                        double t0 = VaultClocks[1] + j * .371, x0 = R.BoardX0 + .3 + 11.4 * ((j * .618034) % 1);
                        int f = R.BoardFileAt(x0);
                        bool fell = false;
                        for (double s = 0; R.BoardZ0 + v * s <= R.BoardZ1 && !fell; s += .02)
                        {
                            int rk = R.BoardRankAt(R.BoardZ0 + v * s);
                            if (rk > 0 && R.BoardTileOpen(f, rk, t0 + s) > 1.0 / 3) fell = true;
                        }
                        if (fell) falls++;
                    }
                    note += " at " + v + " m/s " + (100.0 * falls / trials).ToString("F0") + " %;";
                }
                double edgeSpeed = R.BoardTileDegrees * 1.5 / R.BoardCloseStroke * Math.PI / 180 * R.BoardTile;
                Console.WriteLine("NOTE Royal vault board: blind walkers up a file fall" + note + " spec v5 4.9 expects 40-55 %; a tile's free edge swings at " + edgeSpeed.ToString("F1")
                                  + " m/s in its strokes, so a pawn stepping into a hole in the hold's last 0.75 s is still in it as it closes"); });
            Test("Royal vault careful run (model, R929): one careful clean run alone at a run - the walk at 2.5 m/s, a pawn's climb, the drop's fall and the waits at the pistons and gems, the coins' calm with the hammers, a clear file of the climb's drawers, the roof's drawers and jets, the door and the board - takes 105 to 135 s on average over the start times (R929: spread over 97 s, the coins' slots being no period); the beats add up to it and none is under four fifths of its part of the progress path at that pace; at the king's pace and at a sprint it stays finite; the seconds a beat printed", () => {
                int beats = R.BeatName.Length, starts = 100;
                // Each beat's part of the progress path at v: its flat legs' metres over v, the climb's leg a pawn's climb, the drop's a fall.
                double[] metres = new double[beats];
                for (int i = 1; i < R.RouteX.Length; i++)
                    metres[R.RouteLeg[i - 1]] += Math.Sqrt(Math.Pow(R.RouteX[i] - R.RouteX[i - 1], 2) + Math.Pow(R.RouteY[i] - R.RouteY[i - 1], 2) + Math.Pow(R.RouteZ[i] - R.RouteZ[i - 1], 2));
                foreach (double origin in VaultClocks)
                    foreach (double v in new[] { R.KingRunSpeed, R.RunSpeed, R.SprintSpeed })
                    {
                        double[] beat = new double[beats], mean = new double[beats], least = new double[beats];
                        double total = 0, lo = double.MaxValue, hi = 0;
                        for (int b = 0; b < beats; b++) least[b] = double.MaxValue;
                        for (int k = 0; k < starts; k++)
                        {
                            double t0 = origin + .977 * k, s = R.CarefulRunSeconds(t0, v, beat), sum = 0;
                            for (int b = 0; b < beats; b++)
                            {
                                Check(beat[b] > 0 && beat[b] < (b == R.BeatBridge ? 120 : 60), "beat " + R.BeatName[b] + " takes a finite time (R929: the bridge, its coins on hashed slots, under 2 min): " + beat[b]);
                                sum += beat[b];
                                mean[b] += beat[b] / starts;
                                least[b] = Math.Min(least[b], beat[b]);
                            }
                            Check(Math.Abs(sum - s) < 1e-6 && (k % 25 != 0 || Math.Abs(R.CarefulRunSeconds(t0, v) - s) < 1e-9) && s > R.RouteLength / v * .8 && s < 240, "the beats add up to the run: " + s);
                            total += s / starts;
                            lo = Math.Min(lo, s);
                            hi = Math.Max(hi, s);
                        }
                        for (int b = 0; b < beats; b++)
                        {
                            double path = b == R.BeatClimb ? (metres[b] - (R.FaceTop - R.FaceFoot)) / v + R.ClimbSeconds(R.FaceTop - R.FaceFoot, 1) : b == R.BeatTerrace ? (metres[b] - (R.Roof - R.Terrace)) / v + R.FallSeconds(R.Roof - R.Terrace) : metres[b] / v;
                            Check(least[b] >= .8 * path, "beat " + R.BeatName[b] + " at " + v + " m/s: " + least[b] + " s at the least, its part of the progress path " + path + " s");
                        }
                        if (v == R.RunSpeed) Check(total >= 105 && total <= 135, "a careful clean run at a run takes 105 to 135 s on average: " + total);
                        string line = "";
                        for (int b = 0; b < beats; b++) line += (b > 0 ? ", " : "") + R.BeatName[b] + " " + mean[b].ToString("F1");
                        if (origin == 0 || v == R.RunSpeed)
                            Console.WriteLine("NOTE Royal vault careful run at " + v.ToString("F1") + " m/s (clock " + origin + "): " + total.ToString("F1") + " s on average (" + lo.ToString("F1") + ".." + hi.ToString("F1") + "), the walk alone "
                                              + (R.RouteLength / v).ToString("F1") + " s: " + line);
                    } });
            Test("Royal vault guards (R958): six guards on ledges up the side walls, three a side a quarter of rows 2, 4 and 6's diameter past their middles, each watching its own lane's half of rows 1-2, 3-4 or 5-6 (the user's drawing: from about straight across to about 50 deg back) and nobody row 7, J1, the forecourt or the far half; a still pawn is seen at once, locked GuardSpotSeconds + GuardAimSeconds later and shot GuardLockSeconds after that, again after GuardReloadSeconds; one stepping aside at a run - or the king's - once the laser locks is missed; a guard keeps its pawn until it leaves its band; four bytes a guard carry its state to the other PCs", () => {
                Check(R.GuardCount == 6 && R.GuardsPerWall == 3 && R.GuardNetBytes == 4 && R.GuardLedgeY == 5 && R.GuardLedgeDeep == 1.4 && R.GuardInset == .7
                      && R.GuardSpotSeconds == .35 && R.GuardAimSeconds == .85 && R.GuardLockSeconds == .45 && R.GuardReloadSeconds == 1.6
                      && R.GuardShotSpeed == 32 && R.GuardShotRadius == .45 && R.GuardPush == 4 && R.GuardLift == 1 && R.GuardKnockdown == 1.2
                      && R.GuardGraceSeconds == 2 && Math.Abs(R.GuardWarning - 1.65) < 1e-12 && Math.Abs(R.GuardHitReach - (R.GuardShotRadius + R.BodyHalf)) < 1e-12,
                      "the guards' numbers: warned 1.65 s before a shot, reloading 1.6 s");
                string note = "";
                for (int g = 0; g < R.GuardCount; g++)
                {
                    int s = R.GuardSide(g), near = R.GuardNearRow(g), far = R.GuardFarRow(g);
                    Check(s == (g < 3 ? R.SideWest : R.SideEast) && near == 2 * (g % 3) + 1 && far == near + 1 && far <= R.TowerCount - 1,
                          "guard " + g + ": its wall and its pair of rows");
                    Check(Math.Abs(R.GuardX(g)) < R.HallX1 && Math.Abs(R.GuardX(g)) > R.HallX1 - R.GuardLedgeDeep && Math.Abs(R.GuardPivotX(g)) < Math.Abs(R.GuardX(g))
                          && Math.Abs(R.GuardZ(g) - (R.TowerZ(far) + R.TowerDiameter(far) / 4)) < 1e-12 && R.GuardPivotY == R.GuardLedgeY + R.GuardShoulderY,
                          "guard " + g + " on its ledge by the wall, a quarter of row " + far + "'s diameter past its middle");
                    double highest = Math.Max(R.TowerTop(near), R.TowerTop(far)) + (R.TowerMoves(far) ? R.TowerPistonAmp : 0);
                    Check(R.GuardLedgeY - highest >= 1.5, "guard " + g + "'s ledge 1.5 m or more over the tops it watches");
                    for (int k = near; k <= far; k++)
                        Check(R.GuardBandZ0(g) < R.TowerZ(k) - R.TowerDiameter(k) / 2 && R.TowerFarZ(k) < R.GuardBandZ1(g), "row " + k + " inside guard " + g + "'s band");
                    double a0 = R.GuardBearing(g, s * R.TowerLaneX, R.GuardBandZ1(g)), a1 = R.GuardBearing(g, s * R.TowerLaneX, R.GuardBandZ0(g));
                    Check(a0 > -15 && a0 < 5 && a1 > 40 && a1 < 60, "guard " + g + "'s wedge along its lane " + a0 + " .. " + a1 + " deg (the drawing: about 0 .. 50)");
                    double gx, gy, gz;
                    foreach (double t in new[] { 0.0, 1.1, 2.2, 3.3 })
                    {
                        R.GuardGaze(g, t, out gx, out gy, out gz);
                        Check(gx == s * R.TowerLaneX && gz >= R.GuardBandZ0(g) - 1e-9 && gz <= R.GuardBandZ1(g) + 1e-9 && gy > 0 && gy < R.GuardLedgeY, "a watching guard's gun sweeps its band");
                    }
                    if (g < 3) note += (g > 0 ? "; " : "") + "rows " + near + "-" + far + " z " + R.GuardBandZ0(g).ToString("0.##") + ".." + R.GuardBandZ1(g).ToString("0.##")
                                       + " from z " + R.GuardZ(g).ToString("0.###") + ", " + a0.ToString("0") + ".." + a1.ToString("0") + " deg";
                }
                // Over the whole coin field: one guard at most sees a point, on its own side; nobody over the forecourt, row 7, J1
                // or a pawn under the stacks' level (fallen) or over the ledges.
                for (double z = R.ForecourtZ0; z <= R.J1Z1; z += .05)
                    for (double x = -R.HallX1; x <= R.HallX1 + 1e-9; x += .1)
                    {
                        int watchers = 0, who = -1;
                        for (int g = 0; g < R.GuardCount; g++)
                            if (R.GuardSees(g, x, 1, z)) { watchers++; who = g; }
                        Check(watchers <= 1 && R.GuardWatching(x, 1, z) == who, "one guard at most sees " + x + ", " + z);
                        if (watchers == 1) Check(R.GuardSide(who) * x > 0, "a guard sees only its own half");
                        if (z < R.TowerFieldZ0 || z > R.TowerZ(R.TowerCount) - R.TowerDiameter(R.TowerCount) / 2 - .3)
                            Check(watchers == 0, "nobody watches the forecourt, row 7 or J1: " + x + ", " + z);
                        Check(R.GuardWatching(x, R.GuardSeeY0 - .01, z) < 0 && R.GuardWatching(x, R.GuardLedgeY + .01, z) < 0, "nobody sees a fallen pawn or one over the ledges");
                    }
                // Every point of rows 1..6's tops is watched, by its own side's guard of its pair.
                for (int k = 1; k <= 6; k++)
                    for (int s = -1; s <= 1; s += 2)
                    {
                        double r = R.TowerDiameter(k) / 2, top = R.TowerTop(k) + .5;
                        for (double u = -r + .01; u < r; u += .1)
                            for (double v = -r + .01; v < r; v += .1)
                            {
                                if (u * u + v * v > r * r || s * (s * R.TowerLaneX + u) <= 0) continue;
                                int want = (s < 0 ? 0 : 3) + (k - 1) / 2;
                                Check(R.GuardWatching(s * R.TowerLaneX + u, top, R.TowerZ(k) + v) == want, "row " + k + " side " + s + " watched by guard " + want);
                            }
                    }
                // The round, for a still pawn on each row a guard watches, its middle and two edges, on either clock.
                const double dt = .02;
                var one = new R.GuardPawn[1];
                double flightMax = 0, dodgeMin = double.MaxValue;
                foreach (double origin in VaultClocks)
                    for (int g = 0; g < R.GuardCount; g++)
                        for (int k = R.GuardNearRow(g); k <= R.GuardFarRow(g); k++)
                            foreach (double off in new[] { -.8, 0, .8 })
                            {
                                int s = R.GuardSide(g);
                                double px = s * (R.TowerLaneX + off), py = R.TowerTop(k) + .5, pz = R.TowerZ(k) + off;
                                one[0] = new R.GuardPawn(7, px, py, pz);
                                var st = R.GuardState.Idle(origin);
                                double seenAt = double.NaN, lockAt = double.NaN, firedAt = double.NaN, hitAt = double.NaN, againAt = double.NaN;
                                for (int i = 0; i < 400 && double.IsNaN(againAt); i++)
                                {
                                    double t = origin + i * dt;
                                    var before = st.Phase;
                                    R.GuardStep(g, ref st, t, one, 1);
                                    if (st.Phase == R.GuardPhase.Track && before == R.GuardPhase.Watch) { if (double.IsNaN(seenAt)) seenAt = t; else if (!double.IsNaN(firedAt)) againAt = t; }
                                    if (before == R.GuardPhase.Reload && st.Phase == R.GuardPhase.Track) againAt = t;
                                    if (st.Phase == R.GuardPhase.Lock && before == R.GuardPhase.Track) lockAt = t;
                                    if (st.Phase == R.GuardPhase.Reload && before == R.GuardPhase.Lock) firedAt = st.Since;
                                    if (st.Phase == R.GuardPhase.Track) Check(st.Target == 7 && st.AimX == px && st.AimZ == pz && Math.Abs(st.AimY - (py + R.GuardAimLift)) < 1e-12, "the laser follows the pawn's chest");
                                    if (st.Phase == R.GuardPhase.Reload && double.IsNaN(hitAt) && R.GuardShotPasses(g, st, t - dt, t, px, py + R.GuardAimLift, pz)) hitAt = t;
                                    Check(R.GuardCue(st) == (st.Phase == R.GuardPhase.Track ? R.Cue.Warn : st.Phase == R.GuardPhase.Lock ? R.Cue.Stop : R.Cue.Off)
                                          && R.GuardLaser(st, t) == (st.Phase == R.GuardPhase.Lock || st.Phase == R.GuardPhase.Track && t - st.Since >= R.GuardSpotSeconds)
                                          && R.GuardSpotting(st, t) == (st.Phase == R.GuardPhase.Track && !R.GuardLaser(st, t)), "lamp, '!' and laser by the phase");
                                }
                                Check(seenAt == origin && Math.Abs(lockAt - (seenAt + R.GuardSpotSeconds + R.GuardAimSeconds)) < dt + 1e-6
                                      && Math.Abs(firedAt - (lockAt + R.GuardLockSeconds)) < 1e-6 && firedAt - seenAt <= R.GuardWarning + dt + 1e-6 && firedAt - seenAt >= R.GuardWarning - 1e-6,
                                      "guard " + g + ", row " + k + ": seen at once, locked " + (lockAt - seenAt) + " s on, shot " + (firedAt - lockAt) + " s after");
                                Check(!double.IsNaN(hitAt) && hitAt - firedAt < .6, "the shot reaches the still pawn " + (hitAt - firedAt) + " s after it is fired");
                                Check(againAt - firedAt >= R.GuardReloadSeconds - 1e-6 && againAt - firedAt < R.GuardReloadSeconds + dt + 1e-6, "seen again once it has reloaded: " + (againAt - firedAt));
                                flightMax = Math.Max(flightMax, hitAt - firedAt);
                                // The same pawn stepping aside (across the shot's line, on the floor) once the laser locks, at a
                                // run and at the king's run: missed.
                                foreach (double speed in new[] { R.RunSpeed, R.KingRunSpeed })
                                {
                                    var dodge = R.GuardState.Idle(origin);
                                    one[0] = new R.GuardPawn(7, px, py, pz);
                                    double lockedAt = double.NaN, wx = 0, wz = 0, closest = double.MaxValue;
                                    bool hit = false;
                                    for (int i = 0; i < 200; i++)
                                    {
                                        double t = origin + i * dt;
                                        double qx = px, qz = pz;
                                        if (!double.IsNaN(lockedAt)) { qx += wx * speed * (t - lockedAt); qz += wz * speed * (t - lockedAt); }
                                        one[0] = new R.GuardPawn(7, qx, py, qz);
                                        var before = dodge.Phase;
                                        R.GuardStep(g, ref dodge, t, one, 1);
                                        if (dodge.Phase == R.GuardPhase.Lock && before == R.GuardPhase.Track)
                                        {
                                            lockedAt = t;
                                            double fx, fy, fz, dx, dy, dz;
                                            R.GuardShotLine(g, dodge, out fx, out fy, out fz, out dx, out dy, out dz);
                                            double l = Math.Sqrt(dx * dx + dz * dz);
                                            wx = -dz / l;
                                            wz = dx / l;
                                            if (wz < 0) { wx = -wx; wz = -wz; }
                                        }
                                        if (dodge.Phase == R.GuardPhase.Reload)
                                        {
                                            if (R.GuardShotPasses(g, dodge, t - dt, t, qx, py + R.GuardAimLift, qz)) hit = true;
                                            double sx, sy, sz;
                                            if (R.GuardShotAt(g, dodge, t, out sx, out sy, out sz)) closest = Math.Min(closest, Math.Sqrt((sx - qx) * (sx - qx) + (sy - py - R.GuardAimLift) * (sy - py - R.GuardAimLift) + (sz - qz) * (sz - qz)));
                                        }
                                        if (dodge.Phase == R.GuardPhase.Reload && t - dodge.Since > 1) break;
                                    }
                                    Check(!double.IsNaN(lockedAt) && !hit, "guard " + g + ", row " + k + ": a pawn stepping aside at " + speed + " m/s once the laser locks is missed");
                                    dodgeMin = Math.Min(dodgeMin, closest);
                                }
                            }
                // Following one pawn: the nearest when it looks, kept while it stays in the band even if another comes nearer, let
                // go the moment it leaves - and the other is seen at once.
                var two = new R.GuardPawn[2];
                {
                    int g = 1, s = R.GuardSide(g);
                    double lane = s * R.TowerLaneX, z3 = R.TowerZ(3), z4 = R.TowerZ(4), y3 = R.TowerTop(3) + .5, y4 = R.TowerTop(4) + .5;
                    two[0] = new R.GuardPawn(3, lane, y3, z3);
                    two[1] = new R.GuardPawn(9, lane, y4, z4);
                    var st = R.GuardState.Idle(0);
                    R.GuardStep(g, ref st, 0, two, 2);
                    Check(st.Phase == R.GuardPhase.Track && st.Target == 9, "the nearer of two pawns first (row 4's, by the guard)");
                    two[0] = new R.GuardPawn(3, lane, y4, z4 + .5);
                    two[1] = new R.GuardPawn(9, lane, y3, z3 - 1);
                    R.GuardStep(g, ref st, .1, two, 2);
                    Check(st.Phase == R.GuardPhase.Track && st.Target == 9 && st.Since == 0, "kept while it stays in the band, though the other is nearer now");
                    two[1] = new R.GuardPawn(9, lane, y3, R.GuardBandZ0(g) - .2);
                    R.GuardStep(g, ref st, .2, two, 2);
                    Check(st.Phase == R.GuardPhase.Track && st.Target == 3 && st.Since == .2, "let go when it leaves the band, and the other seen at once");
                    two[0] = new R.GuardPawn(3, -lane, y4, z4);
                    R.GuardStep(g, ref st, .3, two, 1);
                    Check(st.Phase == R.GuardPhase.Watch && st.Target == -1, "let go when it crosses to the far half");
                    two[0] = new R.GuardPawn(3, lane, R.GuardSeeY0 - .5, z4);
                    R.GuardStep(g, ref st, .4, two, 1);
                    Check(st.Phase == R.GuardPhase.Watch, "a pawn fallen into the pit is no one's");
                }
                // The course state: four bytes a guard; every point a guard may aim at fits, and comes back within half a step.
                var buffer = new byte[R.GuardNetBytes * R.GuardCount];
                double worst = 0, worstTime = 0;
                foreach (double origin in VaultClocks)
                    for (int g = 0; g < R.GuardCount; g++)
                    {
                        int s = R.GuardSide(g);
                        foreach (double z in new[] { R.GuardBandZ0(g), R.GuardBandZ1(g), (R.GuardBandZ0(g) + R.GuardBandZ1(g)) / 2 })
                            foreach (double x in new[] { s * .01, s * R.TowerLaneX, s * (R.HallX1 - R.GuardLedgeDeep) })
                                foreach (double y in new[] { R.GuardSeeY0, R.GuardLedgeY })
                                    foreach (var phase in new[] { R.GuardPhase.Watch, R.GuardPhase.Track, R.GuardPhase.Lock, R.GuardPhase.Reload })
                                        foreach (double into in new[] { 0, .3, 1.2, 1.59 })
                                        {
                                            var st = new R.GuardState { Phase = phase, Since = origin - into, Target = 4, AimX = x, AimY = y + R.GuardAimLift, AimZ = z };
                                            var write = new NetBlock(buffer, g * R.GuardNetBytes, R.GuardNetBytes);
                                            R.GuardWrite(ref write, g, st, origin);
                                            Check(write.Written == R.GuardNetBytes, "four bytes a guard");
                                            var read = new NetBlock(buffer, g * R.GuardNetBytes, R.GuardNetBytes);
                                            var back = R.GuardRead(ref read, g, origin);
                                            double e = Math.Max(Math.Abs(back.AimX - st.AimX), Math.Max(Math.Abs(back.AimY - st.AimY), Math.Abs(back.AimZ - st.AimZ)));
                                            Check(back.Phase == phase && back.Target == -1 && e <= R.GuardNetStep / 2 + 1e-6 && Math.Abs(back.Since - st.Since) <= R.GuardNetTick / 2 + 1e-6,
                                                  "guard " + g + "'s state comes back: " + phase + ", " + (back.Since - st.Since) + " s, " + e + " m");
                                            worst = Math.Max(worst, e);
                                            worstTime = Math.Max(worstTime, Math.Abs(back.Since - st.Since));
                                        }
                    }
                Console.WriteLine("NOTE Royal vault guards: " + note + " (the west guards; the east mirror them); warned " + R.GuardWarning.ToString("0.00") + " s before a shot, reloading "
                                  + R.GuardReloadSeconds + " s, a still pawn hit " + flightMax.ToString("0.00") + " s after the shot at most; stepping aside once the laser locks the shot passes "
                                  + dodgeMin.ToString("0.00") + " m from the body's middle at the nearest (a hit within " + R.GuardHitReach.ToString("0.00") + "); the course state 24 bytes, back within "
                                  + worst.ToString("0.000") + " m and " + worstTime.ToString("0.000") + " s");
            });
            Test("Royal vault clock (R929): every machine and cue gives the same at s and at s plus a whole number of its periods near 1.76e9 s, within 1e-6 (angles 1e-4 deg; the fastest parts' metres 1e-5: the Unix-scale clock's own rounding, twice with a phase, times their speed); the bridge's coins and the climb's drawers, on hashed slots, by the time into their slots and the slots' numbers; the scales' sways too, their state being no function of the clock", () => {
                VaultRepeats("Blink", t => R.Blink(t) ? 1 : 0, .25, false);
                double drawers = 5 * R.DrawerCycle, wind = 5 * R.WindCycle, turn = 90, pistons = R.TowerPistonPeriod, ruby = 5 * R.GemPeriod[0];
                double door = R.DoorPeriod, board = 5 * R.BoardPeriod;
                Check(drawers == 28 && wind == 22 && Math.Abs(turn * R.HammerDegreesPerSecond / 360 - 19) < 1e-12 && pistons == 4 && ruby == 17 && R.GemPeriod[1] == 4 && R.GemPeriod[2] == 4 && door == 10 && board == 16
                      && R.ScaleRollSwayPeriod == 7 && R.ScalePitchSwayPeriod == 5.5, "whole periods: five drawer cycles 28 s, five wind cycles 22 s, nineteen hammer turns 90 s, five of the ruby's swings 17 s, five board patterns 16 s exactly");
                // R929: the bridge's coins and the climb's drawers run hashed slots - a later slot is another slot, so their poses do not
                // repeat (their own tests compare the statistics near 0 and near 1.76e9 s instead); the time into a slot does, and the
                // slot's number moves on by exactly the slots between.
                for (int i = 0; i < R.BridgeCoinCount; i++)
                {
                    int ii = i;
                    double length = R.BridgeSlot[i], offset = Math.Round(1.76e9 / length) * length;
                    VaultRepeats("BridgeSlotTime " + i, t => R.BridgeSlotTime(ii, t), length, false);
                    for (int k = 0; k < 97; k++)
                    {
                        double s = length * (k + .318) / 97;
                        Check(R.BridgeSlotIndex(i, s + offset) - R.BridgeSlotIndex(i, s) == (long)Math.Round(offset / length), "bridge coin " + (i + 1) + "'s slot number " + offset / length + " on");
                    }
                }
                for (int f = 0; f < R.ClimbFiles; f++)
                    for (int r = 0; r < R.ClimbRows; r++)
                    {
                        int ff = f, rr = r;
                        double length = R.ClimbCellSlot, offset = Math.Round(1.76e9 / length) * length;
                        VaultRepeats("ClimbCellSlotTime " + f + " " + r, t => R.ClimbCellSlotTime(ff, rr, t), length, false);
                        for (int k = 0; k < 97; k++)
                        {
                            double s = length * (k + .318) / 97;
                            Check(R.ClimbCellSlotIndex(f, r, s + offset) - R.ClimbCellSlotIndex(f, r, s) == (long)Math.Round(offset / length), "climb cell " + f + "/" + r + "'s slot number " + offset / length + " on");
                        }
                    }
                for (int i = 0; i < R.DrawerZ.Length; i++)
                {
                    int ii = i;
                    VaultRepeats("DrawerOut " + i, t => R.DrawerOut(ii, t), drawers, false);
                    // The faces run at up to 5.2 m/s.
                    VaultRepeats("DrawerFaceX " + i, t => R.DrawerFaceX(ii, t), drawers, false, 1e-5);
                    VaultRepeats("DrawerWarn " + i, t => R.DrawerWarn(ii, t) ? 1 : 0, drawers, false);
                    VaultRepeats("DrawerBlocked " + i, t => R.DrawerBlocked(ii, R.RoofWalkX, t) ? 1 : 0, drawers, false);
                    VaultRepeats("DrawerClearFor " + i, t => R.DrawerClearFor(ii, R.RoofWalkX, t), drawers, false);
                    VaultRepeats("DrawerSafeToCross " + i, t => R.DrawerSafeToCross(ii, R.RoofWalkX, t, R.RunSpeed) ? 1 : 0, drawers, false);
                    VaultRepeats("DrawerCue " + i, t => (int)R.DrawerCue(ii, t), drawers, false);
                }
                for (int i = 0; i < R.WindPhase.Length; i++)
                {
                    int ii = i;
                    VaultRepeats("WindBlowing " + i, t => R.WindBlowing(ii, t) ? 1 : 0, wind, false);
                    VaultRepeats("WindWarning " + i, t => R.WindWarning(ii, t) ? 1 : 0, wind, false);
                    VaultRepeats("WindCalmFor " + i, t => R.WindCalmFor(ii, t), wind, false);
                    VaultRepeats("WindBlowsFor " + i, t => R.WindBlowsFor(ii, t), wind, false);
                    VaultRepeats("WindCue " + i, t => (int)R.WindCue(ii, t), wind, false);
                    VaultRepeats("WindSafeToCross " + i, t => R.WindSafeToCross(ii, t, R.RunSpeed) ? 1 : 0, wind, false);
                }
                for (int k = R.TowerRest; k <= R.TowerCount + 1; k++)
                    for (int side = -1; side <= 1; side += 2)
                    {
                        int kk = k, sd = side;
                        VaultRepeats("TowerTop " + k + " " + side, t => R.TowerTop(kk, sd, t), pistons, false);
                        VaultRepeats("TowerClimb " + k + " " + side, t => R.TowerClimb(kk, sd, t), pistons, false);
                        if (k <= R.TowerCount) VaultRepeats("TowerHopOk " + k + " " + side, t => R.TowerHopOk(kk, sd, t, R.RunSpeed) ? 1 : 0, pistons, false);
                        if (k > R.TowerRest) VaultRepeats("TowerCue " + k + " " + side, t => (int)R.TowerCue(kk, sd, t), pistons, false);
                    }
                for (int i = 0; i < R.GemCount; i++)
                {
                    int ii = i;
                    double swing = i == 0 ? ruby : R.GemPeriod[i];
                    VaultRepeats("GemAngle " + i, t => R.GemAngle(ii, t), swing, true);
                    // The gems cross at up to 10.3 m/s.
                    VaultRepeats("GemX " + i, t => R.GemX(ii, t), swing, false, 1e-5);
                    VaultRepeats("GemY " + i, t => R.GemY(ii, t), swing, false, 1e-5);
                    VaultRepeats("GemHalfX " + i, t => R.GemHalfX(ii, t), swing, false);
                    foreach (int side in new[] { R.SideWest, R.SideEast })
                    {
                        int sd = side;
                        double laneX = side * R.TowerLaneX;
                        VaultRepeats("GemAtLane " + i + " " + side, t => R.GemAtLane(ii, laneX, t) ? 1 : 0, swing, false);
                        VaultRepeats("GemClearFor " + i + " " + side, t => R.GemClearFor(ii, laneX, t), swing, false);
                        VaultRepeats("GemCue " + i + " " + side, t => (int)R.GemCue(ii, sd, t), swing, false);
                        VaultRepeats("GemHopClear " + i + " " + side, t => R.GemHopClear(ii, sd, t, R.RunSpeed) ? 1 : 0, swing, false);
                        VaultRepeats("CoinHopGoes " + i + " " + side, t => R.CoinHopGoes(R.GemRow[ii], sd, t, R.RunSpeed) ? 1 : 0, swing, false);
                    }
                }
                for (int i = 0; i < R.HammerAxleZ.Length; i++)
                {
                    int ii = i;
                    VaultRepeats("HammerAngle", t => R.HammerAngle(ii, t), turn, true);
                    VaultRepeats("HammerAtBody", t => R.HammerAtBody(ii, t) ? 1 : 0, turn, false);
                    VaultRepeats("HammerClearFor", t => R.HammerClearFor(ii, t), turn, false);
                    VaultRepeats("HammerSinceClear", t => R.HammerSinceClear(ii, t), turn, false);
                    // The heads cross at up to 4.8 m/s.
                    VaultRepeats("HammerHeadZ", t => R.HammerHeadZ(ii, t), turn, false, 1e-5);
                    VaultRepeats("HammerCue", t => (int)R.HammerCue(ii, t), turn, false);
                }
                // The scales' state is stepped from its riders' weight, not read off the clock; the sways in its targets are.
                VaultRepeats("ScaleRollTarget", t => R.ScaleRollTarget(0, 0, t), R.ScaleRollSwayPeriod, false);
                VaultRepeats("ScaleRollTarget with a rider", t => R.ScaleRollTarget(1, 0, t), R.ScaleRollSwayPeriod, false);
                VaultRepeats("ScalePitchTarget", t => R.ScalePitchTarget(0, 0, t), R.ScalePitchSwayPeriod, false);
                VaultRepeats("ScalePitchTarget with riders", t => R.ScalePitchTarget(0, 2, t), R.ScalePitchSwayPeriod, false);
                VaultRepeats("DoorOpen", t => R.DoorOpen(t), door, false);
                VaultRepeats("DoorClearWidth", t => R.DoorClearWidth(t), door, false, 1e-5);
                VaultRepeats("DoorPassableFor", t => R.DoorPassableFor(t), door, false);
                VaultRepeats("DoorOpensIn", t => R.DoorOpensIn(t), door, false);
                VaultRepeats("DoorCountdown", t => R.DoorCountdown(t), door, false);
                VaultRepeats("DoorBoltsIn", t => R.DoorBoltsIn(t), door, false);
                VaultRepeats("DoorWheelTurn", t => R.DoorWheelTurn(t), door, false);
                VaultRepeats("DoorClosingWarn", t => R.DoorClosingWarn(t) ? 1 : 0, door, false);
                VaultRepeats("DoorSign", t => { string text = R.DoorSign(t, out R.Cue look); return Array.IndexOf(new[] { "", "1", "2", "3", "열림", "닫힘" }, text) * 4 + (int)look; }, door, false);
                for (int lamp = 1; lamp <= 3; lamp++)
                {
                    int ll = lamp;
                    VaultRepeats("DoorLampCue " + lamp, t => (int)R.DoorLampCue(ll, t), door, false);
                }
                // The board's patterns change by the hash of their number, not by a period; within one, its time and stroke repeat.
                VaultRepeats("BoardPatternTime", t => R.BoardPatternTime(t), board, false);
                VaultRepeats("BoardStroke", t => R.BoardStroke(R.BoardPatternTime(t)), board, false); });
            Test("Royal wardrobe layout (R1057, the user's plan of 12-11): one straight hall - the doorway, the wardrobes, the fork, two lanes of three jewelry chests, the landing, the shears and the cutting table, two robe rails with the ironing board between them (R1062), the last platform and the gate; the lanes are a drop wider than any leap apart, and nothing that was taken out is left", () => {
                Check(W.DoorwayZ1 == W.TerraceZ0 && W.GalleryZ1(W.Storeys - 1) == W.TopZ0 && W.TopZ1 == W.TopZ0 + W.TerraceDeep && W.ForkZ1 > W.TopZ1, "the doorway, the terraces and the fork follow one another");
                Check(W.TopY == W.GalleryY(W.Storeys) && W.ChestY == W.TopY && W.RestY(0) == W.ChestY && W.ShearY == W.ChestY, "the fork, the chests, the landing, the shears and the cutting table are level");
                for (int lane = 0; lane < W.Lanes; lane++)
                {
                    Check(W.ChestZ0[lane].Length == W.ChestsPerLane && W.ChestZ1[lane].Length == W.ChestsPerLane && W.ChestZ0[lane][0] == W.ForkZ1 && W.ChestZ1[lane][2] == W.LandZ0, "lane " + lane + " runs from the fork to the landing");
                    for (int c = 0; c < W.ChestsPerLane; c++)
                    {
                        Check(W.ChestZ1[lane][c] - W.ChestZ0[lane][c] >= 5, "chest " + c + " of lane " + lane + " is " + (W.ChestZ1[lane][c] - W.ChestZ0[lane][c]) + " m long");
                        if (c > 0) Check(W.ChestZ0[lane][c] - W.ChestZ1[lane][c - 1] >= 1.5, "a drop between chests " + (c - 1) + " and " + c + " of lane " + lane);
                    }
                    Check(Math.Abs(W.LaneMid(lane)) + W.ChestHalf < W.HallHalf - 0.5, "lane " + lane + " lies inside the hall");
                }
                // No way across between the lanes (the user, 12-11): the drop is wider than the longest leap.
                Check(W.LaneGap > W.LongestLeap + 1, "the drop between the lanes is " + W.LaneGap + " m, the longest leap " + W.LongestLeap);
                // A fall from any floor ends in the volume under it before it is as long as the fall that sends a pawn back anyway.
                Check(W.ChestY + W.PawnHips - W.CatchY1 < W.FallRespawn && W.CatchY0 < W.Ground && W.CatchY1 > W.Ground + W.PawnTall, "whoever falls off a chest is caught " + (W.ChestY - W.CatchY1) + " m down");
                Check(W.CatchY1 < W.ChestFoot - 1, "the volume over the hall's floor stays under the chests");
                // The rails: each over the last, the last platform reaching the north wall.
                for (int rail = 0; rail < W.RailCount; rail++)
                {
                    Check(Math.Abs(W.RailZ(rail) - W.RestZ1(rail) - W.RailReach) < 1e-9 && Math.Abs(W.RestZ0(rail + 1) - W.RailZ(rail) - W.RailReach) < 1e-9, "rail " + rail + " stands between floors " + rail + " and " + (rail + 1));
                    Check(Math.Abs(W.RestY(rail + 1) - W.RestY(rail) - W.RailClimb) < 1e-9 && W.RailClimb > W.PawnTall + W.JumpRise + 0.3, "floor " + (rail + 1) + " lies a storey over floor " + rail);
                }
                Check(W.RailCount == 2 && Math.Abs(W.RestZ1(W.RailCount) - W.HallZ1) < 1e-9 && W.RestZ1(W.RailCount) - W.RestZ0(W.RailCount) >= 6, "two rails; the last platform reaches the gate");
                Check(Math.Abs(W.RestZ0(1) - W.BoardZ0) < 1e-9 && Math.Abs(W.RestZ1(1) - W.BoardZ1) < 1e-9 && W.RestWide(1) == W.BoardHalf && Math.Abs(W.RestY(1) - W.BoardY) < 1e-9, "the floor between the rails is the ironing board");
                // A pawn hanging on a robe's outer face clears the floor's edge; the lower tongue ends under the robes' inner
                // faces (a robe is boarded from in front) and the upper one reaches in under whoever rode behind a robe.
                Check(W.RailReach > W.RailRadius + W.RobeThick / 2 + 0.23 + 2 * W.BodyHalf, "a pawn on a robe's outer face (0.23 m off it) passes a floor's edge");
                Check(W.TongueLow < W.RailRadius - W.RobeThick / 2 && W.TongueLow > W.RailRadius - W.RobeThick / 2 - W.BodyHalf && W.TongueHigh < W.RailRadius - W.RobeThick / 2 - 0.23 - 2 * W.BodyHalf,
                      "the lower tongue ends under the robes' inner faces, the upper one a pawn's width inside whoever hangs there");
                Check(W.HallHalf > W.RailRadius + W.RobeWide / 2 + 1 && W.RestHalf < W.HallHalf && W.BoardHalf < W.HallHalf && W.LandHalf >= W.LaneX + W.ChestHalf && W.LandHalf < W.HallHalf, "the rails and the platforms lie inside the hall, the landing spans both lanes");
                Check(W.ExitX == W.GateX && Math.Abs(W.ExitY - W.RestY(W.RailCount)) < 1e-9 && W.ExitZ == W.HallZ1 && W.EntryX == 0 && W.StartX == W.EntryX && W.GateWide / 2 < W.RestHalf && W.ExitY + W.GateTall < W.ShellTop,
                      "the exit in the gate on the last platform, the entry on the middle line");
                Check(W.RestY(W.RailCount) + W.HemOver + W.RobeTall + W.RailRise < W.ShellTop - 1, "the highest rail hangs under the roof");
                Check(W.BeatLabel.Length == 17 && new[] { W.BeatX0.Length, W.BeatX1.Length, W.BeatY0.Length, W.BeatY1.Length, W.BeatZ0.Length, W.BeatZ1.Length }.All(l => l == 17), "seventeen beats");
                // (R1060: the shears are back - two pairs between the landing and the cutting table. R1062: so is the ironing,
                // as the board between the two rails.)
                foreach (string gone in new[] { "진주", "미끄럼", "합류", "걸쇠", "서쪽", "비단", "방석", "오르골", "거울", "왕의 문", "우물", "발판" })
                    Check(!W.BeatLabel.Any(l => l.Contains(gone)), "no beat is called '" + gone + "' any more");
            });
            Test("Royal wardrobe wardrobes (R1055): four, three and two a storey across the terraces, two, one and one of them true - the round's seed chooses which, for the whole round; whoever is wholly up a ladder is judged; a true roof door swings open and shut again, a false wardrobe's hat boxes come down and go back, so every wardrobe is as it was afterwards; a wardrobe's state is one byte", () => {
                Check(W.Storeys == 3 && W.WardrobeCount.SequenceEqual(new[] { 4, 3, 2 }) && W.TrueCount.SequenceEqual(new[] { 2, 1, 1 }) && W.WardrobeTotal == 9, "4, 3 and 2 wardrobes, 2, 1 and 1 of them true");
                for (int index = 0; index < W.WardrobeTotal; index++)
                    Check(W.WardrobeIndex(W.WardrobeStorey(index), W.WardrobeSlot(index)) == index && W.WardrobeSlot(index) < W.WardrobeCount[W.WardrobeStorey(index)], "wardrobe " + index + " counts back");
                for (int k = 0; k < W.Storeys; k++)
                {
                    int count = W.WardrobeCount[k];
                    Check(W.WardrobeX[k].Length == count && W.TrueCount[k] < count, "storey " + k + " has " + count + " wardrobes and some of them false");
                    // Inside the terraces, a pier at least two metres wide between each two, and the storey a mirror.
                    Check(W.WardrobeX0(k, 0) > -W.TerraceHalf + 0.5 && W.WardrobeX1(k, count - 1) < W.TerraceHalf - 0.5, "storey " + k + "'s wardrobes stand inside the terraces");
                    for (int s = 0; s < count; s++)
                    {
                        if (s > 0) Check(W.WardrobeX0(k, s) - W.WardrobeX1(k, s - 1) >= 2, "a pier at least 2 m wide between storey " + k + "'s wardrobes " + (s - 1) + " and " + s);
                        Check(Math.Abs(W.WardrobeX[k][s] + W.WardrobeX[k][count - 1 - s]) < 1e-9, "storey " + k + " is a mirror");
                    }
                }
                Check(W.LadderWide < W.WardrobeWide - 1 && W.LadderWide > 2 * W.BodyHalf + 1, "a ladder is wider than a pawn and narrower than its wardrobe");
                // A storey: its gallery in front, the wardrobes behind it, their roof the next gallery with a roof door over each
                // ladder, behind the strip the next gallery's rack runs; the last storey's roof is the top gallery.
                Check(W.StoreyFrontZ(0) == W.GalleryZ1(0) && W.StoreyFrontZ(W.Storeys - 1) + W.TerraceDeep == W.TopZ1 && W.WardrobeIn < W.TerraceDeep && W.HatchDeep > W.LadderThick
                      && W.WardrobeIn - W.HatchDeep >= W.RackStrip, "the storeys stand behind their galleries, the last under the top gallery; the roof doors lie behind the racks' strips");
                Check(W.TerraceRise - W.RoofThick > W.PawnTall + 0.3, "a pawn stands up in a wardrobe");
                Check(W.TerraceRise > W.PawnTall + W.JumpRise + 0.3, "nobody jumps or reaches up from one gallery onto the next: only a ladder goes up");
                // Judged only when wholly up the ladder: over a jump from the wardrobe's floor, under its roof.
                Check(W.JudgeAt > W.PawnTall + W.JumpRise && W.JudgeAt < W.TerraceRise - W.RoofThick - 0.1, "a pawn is judged " + W.JudgeAt + " m up a ladder: over a jump, under the roof");
                // The seed chooses: the count right for every seed, and each wardrobe true about as often as its storey's others.
                const int seeds = 400;
                var trueFor = new int[W.WardrobeTotal];
                for (int seed = 1; seed <= seeds; seed++)
                    for (int k = 0; k < W.Storeys; k++)
                    {
                        int n = 0;
                        for (int s = 0; s < W.WardrobeCount[k]; s++)
                            if (W.TrueWardrobe(k, s, seed))
                            {
                                n++;
                                trueFor[W.WardrobeIndex(k, s)]++;
                            }
                        Check(n == W.TrueCount[k], "seed " + seed + " makes " + n + " of storey " + k + "'s wardrobes true");
                    }
                for (int index = 0; index < W.WardrobeTotal; index++)
                {
                    int k = W.WardrobeStorey(index);
                    double share = trueFor[index] / (double)seeds, want = W.TrueCount[k] / (double)W.WardrobeCount[k];
                    Check(Math.Abs(share - want) < 0.1, "wardrobe " + index + " is true for " + share + " of the seeds, about " + want + " wanted");
                }
                // A true one: its roof door swings open in LidSeconds and shut as fast; opened again while it swings shut, it goes
                // on from where it is.
                Check(W.LidShare(W.DoorRest, 1) == 0 && W.LidShare(W.DoorOpen, 0) == 0 && W.LidShare(W.DoorOpen, W.LidSeconds) == 1 && W.LidShare(W.DoorOpen, 60) == 1
                      && W.LidShare(W.DoorClosing, 0) == 1 && W.LidShare(W.DoorClosing, W.LidSeconds) == 0, "a roof door swings open in LidSeconds and shut as fast");
                for (double share = 0; share <= 1; share += 0.05)
                    Check(Math.Abs(W.LidShare(W.DoorOpen, W.LidReopenSince(share)) - share) < 1e-9, "a roof door opened again goes on from " + share);
                // A false one: the pile comes forward at the thrown pawns' own speed, fills the wardrobe, stays, and goes back.
                Check(Math.Abs(W.PileSeconds * W.SpillPush - W.WardrobeIn) < 1e-9, "the pile comes forward at " + W.SpillPush + " m/s");
                Check(W.PileShare(0) == 0 && W.PileShare(W.PileDelay) == 0 && Math.Abs(W.PileShare(W.PileDelay + W.PileSeconds) - 1) < 1e-9 && W.PileShare(W.PileDelay + W.PileSeconds + W.PileHold - 1e-6) == 1
                      && W.PileShare(W.SpillCycle) < 1e-9 && W.PileShare(60) == 0 && Math.Abs(W.SpillCycle - 3.85) < 1e-9, "the pile waits, fills the wardrobe, stays " + W.PileHold + " s and is back " + W.SpillCycle + " s after the spill");
                double before = 0;
                bool going = false;
                for (double s = 0; s <= W.SpillCycle + 0.5; s += 0.01)
                {
                    double p = W.PileShare(s);
                    Check(p >= 0 && p <= 1 && (!going || p <= before + 1e-12), "the pile comes and goes once (" + s + ")");
                    if (p < before - 1e-12) going = true;
                    before = p;
                }
                // The byte: the phase in the two high bits, the tenths since it began in the six low ones; at rest 0.
                foreach (int phase in new[] { W.DoorOpen, W.DoorClosing })
                    for (double s = 0; s < 8; s += 0.037)
                    {
                        int code = W.DoorCode(phase, s);
                        Check(code > 0 && code < 256 && W.DoorPhase(code) == phase, "a wardrobe's phase " + phase + " comes back from its byte");
                        if (s < W.DoorTenthsCap / 10.0) Check(W.DoorSince(code) <= s + 1e-9 && W.DoorSince(code) > s - 0.1 - 1e-9, "the byte keeps the time since within a tenth (" + s + ")");
                        else Check(W.DoorSince(code) == W.DoorTenthsCap / 10.0, "a long time since is the cap");
                    }
                Check(W.DoorCode(W.DoorRest, 3) == 0 && W.DoorPhase(0) == W.DoorRest, "a wardrobe at rest is 0");
                Check(W.DoorTenthsCap / 10.0 > W.SpillCycle && W.DoorTenthsCap / 10.0 > 2 * W.LidSeconds + W.HoldOpen, "the byte's time reaches past every wardrobe's whole run");
                // The racks: each runs the front strip of a gallery under a storey, leaving a pocket at one end.
                double reach = W.TerraceHalf - W.RackPocket;
                foreach (double clock in VaultClocks)
                    for (int g = 0; g < W.Storeys; g++)
                    {
                        double low = double.MaxValue, high = double.MinValue;
                        for (double t = clock; t < clock + 2 * W.RackCycle; t += 0.05)
                        {
                            double x = W.RackX(g, t);
                            low = Math.Min(low, x);
                            high = Math.Max(high, x);
                        }
                        if (g % 2 == 0) Check(Math.Abs(low + reach) < 1e-6 && Math.Abs(high - (W.TerraceHalf - 1)) < 1e-6, "gallery " + g + "'s rack runs " + low + ".." + high + ": a pocket at the west end");
                        else Check(Math.Abs(high - reach) < 1e-6 && Math.Abs(low + (W.TerraceHalf - 1)) < 1e-6, "gallery " + g + "'s rack runs " + low + ".." + high + ": a pocket at the east end");
                    }
                Check(-W.TerraceHalf + W.BodyHalf < -reach - W.RackLong / 2 - W.BodyHalf, "a pawn fits in the pocket beside the parked rack");
            });
            Test("Royal wardrobe ring chest (R1057; the user, 12-11: rings the way zigzags past, turning slowly, evenly or fast at random, and no way round them): each wall's one opening is filled by its ring, by turns on either side; every ring has each speed once a cycle in an order of its own; it never jumps; a jump or a dive gets through its hole at some moments and not at others; under it there is no floor to walk", () => {
                Check(W.RingZ.Length == W.RingCount && W.RingCount == 4, "four rings");
                for (int i = 0; i < W.RingCount; i++)
                {
                    Check(W.RingZ[i] - W.RingSlot > W.ChestZ0[0][0] + 1.5 && W.RingZ[i] + W.RingSlot < W.ChestZ1[0][0] - 1.5, "ring " + i + " stands in the ring chest");
                    double off = Math.Abs(W.RingX(i) - W.LaneMid(W.LaneWest));
                    Check(Math.Abs(off + W.RingDoor - W.ChestIn) < 1e-9, "opening " + i + " reaches the chest's side: the wall needs close the rest only");
                    Check(off - W.RingDoor > 0.3, "opening " + i + " lies all on one side of the lane's middle");
                    if (i > 0)
                    {
                        Check(W.RingSide(i) == -W.RingSide(i - 1), "the openings change sides");
                        Check(W.RingZ[i] - W.RingZ[i - 1] - 2 * W.RingOuter > 2 * W.BodyHalf + 0.5 && W.RingZ[i] - W.RingZ[i - 1] - 2 * W.RingSlot >= 2, "a floor to cross to the other side between rings " + (i - 1) + " and " + i);
                    }
                }
                // No way past a ring but its hole: its band fills the opening, the walls beside it nobody gets over, and no pawn fits beside it.
                Check(W.RingOuter <= W.RingDoor && W.RingDoor - W.RingOuter < W.BodyHalf / 2 && W.RingWallTall > W.PawnTall + W.JumpRise + 0.4, "a ring fills its opening");
                Check(W.RingRise + W.RingOuter > W.PawnTall + W.JumpRise && W.RingRise - W.RingOuter > -0.2 && W.RingInner < W.RingOuter, "a ring stands from the floor to over a jumping pawn's head");
                // Under it no floor: a jump's width, wider than a step.
                Check(2 * W.RingSlot > 2 * W.BodyHalf + 0.4 && 2 * W.RingSlot < R.JumpReach(0, W.RunSpeed) - 0.4, "the slot under a ring is " + 2 * W.RingSlot + " m: a jump, not a step");
                Check(W.RingRate[W.RingSlow] < W.RingRate[W.RingNormal] && W.RingRate[W.RingNormal] < W.RingRate[W.RingFast] && W.RingRate.Length == W.RingRates && W.RingPush.Length == W.RingRates && W.RingDown.Length == W.RingRates, "three speeds");
                Check(Math.Abs(W.RingPerCycle - 1100) < 1e-9, "a ring turns the same over whatever order its speeds come in: " + W.RingPerCycle);
                // R1057 tuning (bots, 12-13): a touch costs - the faster the ring, the harder it drives off and the longer it lays down.
                Check(W.RingPush[0] >= 2 && W.RingPush[0] < W.RingPush[1] && W.RingPush[1] < W.RingPush[2] && W.RingPush[2] < 6, "a faster ring drives off harder");
                Check(W.RingDown[0] >= 0.3 && W.RingDown[0] < W.RingDown[1] && W.RingDown[1] < W.RingDown[2] && W.RingDown[2] <= 1.6, "every ring lays down whoever it touches, a faster one longer");
                var orders = new HashSet<int>();
                for (int seed = 1; seed <= 12; seed++)
                    foreach (double clock in VaultClocks)
                        for (int i = 0; i < W.RingCount; i++)
                        {
                            double start = Math.Floor((clock + W.RingLag * i) / W.RingCycle) * W.RingCycle - W.RingLag * i;
                            for (int cycle = 0; cycle < 4; cycle++)
                            {
                                int order = 0, seen = 0;
                                for (int k = 0; k < W.RingRates; k++)
                                {
                                    int pace = W.RingPace(i, start + cycle * W.RingCycle + (k + 0.5) * W.RingStretch, seed);
                                    order = order * 3 + pace;
                                    seen |= 1 << pace;
                                }
                                Check(seen == 7, "ring " + i + " turns at each of its speeds once a cycle (seed " + seed + ")");
                                orders.Add(order);
                            }
                            // It turns at its speed, never jumps, and eases between two.
                            double before = W.RingFace(i, start, seed);
                            for (double t = start + 0.02; t < start + 2 * W.RingCycle; t += 0.02)
                            {
                                double now = W.RingFace(i, t, seed), step = Math.Abs(W.Wrap(now - before + 180, 360) - 180) / 0.02;
                                Check(step > W.RingRate[0] * 0.9 && step < W.RingRate[2] * 1.1, "ring " + i + " turns at " + step + " degrees a second at " + t + " (seed " + seed + ")");
                                before = now;
                            }
                            Check(Math.Abs(W.RingLean(i, clock, seed) - Math.Abs(W.Wrap(W.RingFace(i, clock, seed) + 90, 180) - 90)) < 1e-9 && W.RingLean(i, clock, seed) <= 90, "a ring's lean");
                        }
                Check(orders.Count == 6, "every order of the three speeds comes up");
                // R1057 tuning (the bots' ring probes, 12-13): every ring turns over the same way, its top away from whoever comes.
                for (int seed = 1; seed <= 12; seed++)
                    for (int i = 0; i < W.RingCount; i++)
                    {
                        Check(W.RingWay(i, seed) == 1, "ring " + i + " turns over the one way (seed " + seed + ")");
                        double step = W.Wrap(W.RingFace(i, 100.31, seed) - W.RingFace(i, 100.3, seed) + 180, 360) - 180;
                        Check(step > 0, "ring " + i + "'s face goes on: its top turns towards the way on (seed " + seed + ")");
                    }
                // Through it: at every speed there are moments a running jump passes, and a jump with a dive, and moments it does not.
                for (int pace = 0; pace < W.RingRates; pace++)
                {
                    int jumps = 0, dives = 0, tries = 0;
                    for (int deg = 0; deg < 180; deg += 2)
                        foreach (int way in new[] { 1, -1 })
                        {
                            tries++;
                            bool jump = false, dive = false;
                            foreach (double from in new[] { 0.75, 0.95 })
                            {
                                jump |= RingPasses(deg, way * W.RingRate[pace], from, -1);
                                dive |= RingPasses(deg, way * W.RingRate[pace], from, 0.15);
                            }
                            if (jump) jumps++;
                            if (dive) dives++;
                        }
                    Check(jumps > tries * 0.08 && jumps < tries * 0.75, "at speed " + pace + " a jump passes at " + jumps + " of " + tries + " moments: possible, and not always");
                    Check(dives > tries * 0.05 && dives < tries * 0.75, "at speed " + pace + " a jump-dive passes at " + dives + " of " + tries + " moments");
                }
            });
            Test("Royal wardrobe scepters and crown (R1057, both lanes' since R1101): each scepter spans the drop between its lane's second and third chests a step over their floors, rolls back and forth slower than a run and blinks before it turns back; the crown is as wide as its chest, hangs up long enough to run under, over a jumping pawn's head, and down it keeps whoever is inside", () => {
                for (int lane = 0; lane < W.Lanes; lane++)
                {
                    double drop = W.ChestZ0[lane][2] - W.ChestZ1[lane][1];
                    Check(drop > W.LongestLeap + 1 && W.ScepterZ0(lane) < W.ChestZ1[lane][1] - 0.5 && W.ScepterZ1(lane) > W.ChestZ0[lane][2] + 0.5, "lane " + lane + "'s scepter lies over a drop of " + drop + " m that nobody leaps, from chest to chest");
                    Check(W.ScepterFloorZ1(lane) <= W.ScepterZ0(lane) && W.ScepterZ0(lane) - W.ScepterFloorZ1(lane) < 0.3 && W.OrbFloorZ0(lane) >= W.OrbZ(lane) + W.OrbRadius - 1e-9 && W.OrbZ(lane) - W.OrbRadius < W.ScepterZ1(lane) &&
                          W.OrbFloorZ0(lane) < (lane == W.LaneWest ? W.CrownZ - W.CrownOuter - 0.3 : W.TrunkZ0 - 1), "the floors meet lane " + lane + "'s scepter's two ends, room after its orb");
                }
                Check(Math.Abs(W.ScepterY + W.ScepterRadius - W.ChestY - W.ScepterLip) < 1e-9 && W.ScepterLip <= W.StepLip, "their tops are a step over the chests' floors");
                Check(W.ScepterFastest > 1.0 && W.ScepterFastest < W.RunSpeed - 0.7, "a scepter's top goes sideways at up to " + W.ScepterFastest + " m/s");
                foreach (double clock in VaultClocks)
                    for (int lane = 0; lane < W.Lanes; lane++)
                    {
                        int turns = 0, apart = 0, steps = 0;
                        for (double t = clock; t < clock + 60; t += 0.02)
                        {
                            steps++;
                            double rate = (W.ScepterRoll(lane, t + 1e-3) - W.ScepterRoll(lane, t - 1e-3)) / 2e-3;
                            Check(Math.Abs(rate - W.ScepterRate(lane, t)) < 0.5, "lane " + lane + "'s scepter's speed is its roll's (" + t + ")");
                            if (W.ScepterRate(lane, t) >= 0 != W.ScepterRate(lane, t + 0.02) >= 0)
                            {
                                turns++;
                                Check(W.ScepterCueAt(lane, t - 0.3) == W.Cue.Warn && W.ScepterCueAt(lane, t) == W.Cue.Warn, "its gems blink before it turns back (" + t + ")");
                            }
                            if (W.ScepterRate(W.LaneWest, t) >= 0 != W.ScepterRate(W.LaneEast, t) >= 0) apart++;
                        }
                        Check(turns >= 10 && turns <= 30, "lane " + lane + "'s turns back " + turns + " times a minute");
                        if (lane == W.LaneEast) Check(apart > steps / 5, "the two scepters roll the same way most of the time: apart " + apart + " of " + steps);
                    }
                Check(W.CrownOuter < W.ChestIn && W.ChestIn - W.CrownOuter < W.BodyHalf && W.CrownZ - W.CrownOuter > W.ChestZ0[0][2] + 2 && W.CrownZ + W.CrownOuter < W.ChestZ1[0][2] - 0.5, "the crown fills its chest from side to side");
                Check(W.CrownLift > W.PawnTall + W.JumpRise && W.CrownTall > W.JumpRise + 0.4, "up, a pawn jumps under it; down, nobody gets over it");
                Check(2 * W.CrownOuter / W.RunSpeed < W.CrownUp, "it hangs up long enough to run under: " + 2 * W.CrownOuter / W.RunSpeed + " s of " + W.CrownUp);
                foreach (double clock in VaultClocks)
                {
                    double up = 0, down = 0, before = W.CrownHeight(clock);
                    for (double t = clock; t < clock + W.CrownCycle; t += 0.01)
                    {
                        double h = W.CrownHeight(t);
                        Check(h >= 0 && h <= W.CrownLift + 1e-9 && Math.Abs(h - before) < 0.1, "the crown never jumps (" + t + ")");
                        if (h > W.CrownLift - 1e-6) up += 0.01;
                        if (h < 1e-6) down += 0.01;
                        if (W.CrownCueAt(t) == W.Cue.Go) Check(h > W.PawnTall && W.CrownHeight(t + W.CrownCue * 0.9) > W.CrownLift - 0.01, "green means a second or more to go under (" + t + ")");
                        if (W.CrownCueAt(t) == W.Cue.Warn) Check(W.CrownHeight(t + W.CrownCue + W.CrownDrop) < 1e-6, "blinking means it drops within a second (" + t + ")");
                        before = h;
                    }
                    Check(Math.Abs(up - W.CrownUp) < 0.05 && Math.Abs(down - W.CrownDown) < 0.05, "up " + up + " s, down " + down + " s");
                }
                VaultRepeats("CrownHeight", W.CrownHeight, W.CrownCycle, false, 1e-5);
            });
            Test("Royal wardrobe hat boxes and staff chest (R1101, the user's plan of 12-15): four hat boxes fill the drop before each lane's second chest, each a run's jump from the last; the west's second chest has no floor between its tray and its ledge, no leap gets across, its walls are climbed past the queen's staff within a climber's breath, and along either wall there is a moment to go that no head crosses - and one to wait for", () => {
                for (int lane = 0; lane < W.Lanes; lane++)
                {
                    double first = W.PadZ(lane, 0) - W.PadRadius - W.ChestZ1[lane][0], last = W.ChestZ0[lane][1] - W.PadZ(lane, W.PadCount - 1) - W.PadRadius;
                    Check(Math.Abs(first - W.PadGap) < 1e-9 && Math.Abs(last - W.PadGap) < 1e-9, "lane " + lane + "'s hat boxes fill its drop: " + first + " m before the first, " + last + " after the last");
                    for (int k = 1; k < W.PadCount; k++)
                        Check(Math.Abs(W.PadZ(lane, k) - W.PadZ(lane, k - 1) - 2 * W.PadRadius - W.PadGap) < 1e-9, "hat box " + k + " is PadGap past the last");
                }
                Check(W.PadCount >= 3 && W.PadCount <= 4 && 2 * W.PadRadius >= 1.4 && W.PadRadius < W.ChestIn, "three or four hat boxes, wide enough to land on");
                double run = RoyalVaultRules.JumpReach(0, W.RunSpeed);
                Check(W.PadGap < run - 0.15 && W.PadGap > 1.2, "a run's jump (" + run + " m) gets over the " + W.PadGap + " m between them, a step does not");
                Check(W.PitLong > W.TrayLeap + 0.5 && W.TrayDeep >= 1.5, "the pit (" + W.PitLong + " m) is longer than the longest leap up onto the ledge (" + W.TrayLeap + " m)");
                Check(W.PitCatch > W.TraySink + 1 && W.ChestZ1[W.LaneWest][1] - W.PitZ1 >= 1, "whoever falls into the pit is caught under the tray; the ledge is a floor");
                Check(W.StaffReach < W.ChestIn - 0.1 && W.StaffReach > W.ChestIn - W.ClimbHug - W.BodyHalf + 0.2 && W.StaffY + W.StaffHigh <= W.ChestY + W.ChestRim &&
                      W.ChestY - W.StaffLow < W.ChestY - W.TraySink + W.PawnHips, "the staff's heads reach a climber on either wall, inside the chest, from over the rim's middle to under the tray");
                Check(Math.Abs(W.StaffZ - (W.TrayZ1 + W.PitZ1) / 2) < 1e-9 && W.StaffReach < W.PitLong / 2 + W.TrayDeep - 0.4, "the staff turns over the pit's middle and never over the tray's far end");
                // The climb, from over the tray to over the ledge: up TraySink and a little, along the pit and a stride either side.
                double along = W.PitLong + 1.0, up = W.TraySink + 0.25, spend = along / W.ClimbSide + up / W.ClimbSpeed;
                Check(spend < W.ClimbStamina - 1, "the climb takes " + spend + " s of a climber's " + W.ClimbStamina);
                // Where the bots wait (StaffZ - 1.75) and the wall's two ends are out of the heads' reach the whole turn.
                foreach (int side in new[] { W.SideWest, W.SideEast })
                    for (double t = 0; t < W.StaffPeriod; t += 0.02)
                        Check(!W.StaffSweeps(side, W.StaffZ - 1.75, t) && !W.StaffSweeps(side, W.TrayZ1 - 0.3, t) && !W.StaffSweeps(side, W.PitZ1 + 0.3, t), "the wall's ends are out of reach (" + side + ", " + t + ")");
                // Climbers set off at every moment along either wall at ClimbSide from StaffZ - 1.9 to StaffZ + 1.9.
                foreach (int side in new[] { W.SideWest, W.SideEast })
                {
                    int clear = 0, tries = 0, hitMiddle = 0;
                    for (double t0 = 0; t0 < W.StaffPeriod; t0 += 0.05)
                    {
                        tries++;
                        bool hit = false;
                        for (double z = W.StaffZ - 1.9, t = t0; z < W.StaffZ + 1.9 && !hit; z += W.ClimbSide * 0.02, t += 0.02) hit = W.StaffSweeps(side, z, t);
                        if (!hit) clear++;
                        if (W.StaffSweeps(side, W.StaffZ, t0)) hitMiddle++;
                    }
                    Check(clear > tries / 8 && clear < tries * 9 / 10, "along the " + (side < 0 ? "west" : "east") + " wall " + clear + " of " + tries + " moments to go meet no head: a moment to wait for");
                    Check(hitMiddle > 0, "a head sweeps the " + (side < 0 ? "west" : "east") + " wall's middle");
                    Console.WriteLine("    staff: along the " + (side < 0 ? "west" : "east") + " wall " + clear + " of " + tries + " moments to go are clear");
                }
            });
            Test("Royal wardrobe tiara and earring chests (R1057): a tiara is low enough to jump at its ends and too high in the middle, never leaves the chest and always leaves an open side; the earrings creep round close in, leaving a lane either side, then swing out to the low rim and nothing but the pole's foot is safe", () => {
                Check(W.TiaraZ.Length == W.TiaraCount && W.TiaraPeriod.Length == W.TiaraCount && W.TiaraPhase.Length == W.TiaraCount, "four tiaras");
                Check(W.TiaraLow < W.JumpRise - 0.25 && W.TiaraLow > W.StepLip && W.TiaraMid > W.JumpRise + 0.2 && W.TiaraHigh > W.PawnTall + W.JumpRise, "a tiara's ends are a jump, its shoulders and middle too high");
                Check(W.TiaraEnd > 2 * W.BodyHalf + 0.2 && W.TiaraWide / 2 > W.TiaraEnd + W.TiaraShoulder + 0.3, "an end is wide enough to jump over");
                Check(W.TiaraWide / 2 + W.TiaraSlide <= W.ChestIn, "a tiara never slides into the chest's side");
                for (int i = 0; i < W.TiaraCount; i++)
                {
                    Check(W.TiaraZ[i] > W.ChestZ0[1][0] + 1.5 && W.TiaraZ[i] < W.ChestZ1[1][0] - 1 && (i == 0 || W.TiaraZ[i] - W.TiaraZ[i - 1] >= 3), "tiara " + i + " stands in the chest, room between it and the next");
                    Check(W.TiaraFastest(i) > 1 && W.TiaraFastest(i) < W.RunSpeed, "tiara " + i + " slides at up to " + W.TiaraFastest(i) + " m/s");
                    for (int j = 0; j < i; j++) Check(Math.Abs(W.TiaraPeriod[i] - W.TiaraPeriod[j]) > 0.1, "tiaras " + i + " and " + j + " slide in their own time");
                    foreach (double clock in VaultClocks)
                        for (double t = clock; t < clock + W.TiaraPeriod[i]; t += 0.02)
                        {
                            double west = W.TiaraGap(i, W.SideWest, t), east = W.TiaraGap(i, W.SideEast, t);
                            Check(west > 0 && east > 0 && Math.Max(west, east) > 2 * W.BodyHalf + 0.3, "tiara " + i + " leaves one side open (" + west + ", " + east + ")");
                        }
                }
                Check(W.ChestZ0[1][1] + 1 < W.EarringZ - W.EarringFar - W.EarringBall && W.EarringZ + W.EarringFar + W.EarringBall < W.ScepterFloorZ1(W.LaneEast) - 0.5, "the earring tree stands in its chest, room before it and before the notch of the scepter");
                Check(W.ChestIn - W.EarringNear - W.EarringBall > 2 * W.BodyHalf + 0.3, "creeping, the drops leave a lane of " + (W.ChestIn - W.EarringNear - W.EarringBall) + " m either side");
                Check(W.EarringFar + W.EarringBall > W.ChestIn && W.EarringFar + W.EarringBall < W.ChestHalf, "rushing, they reach over the low rim's inner edge and no farther");
                Check(W.EarringFar - W.EarringBall - W.PoleRadius > 2 * W.BodyHalf + 0.5 && W.RimLow < W.JumpRise && W.RimLow > 0.2, "by the pole nothing reaches while they rush; the rim is low");
                Check(W.EarringRise - W.EarringBall < W.PawnHips && W.EarringRise + W.EarringBall > W.PawnTall, "a drop covers a pawn from its feet to over its head");
                // R1057 tuning (bots, 12-13): thrown mostly out from the pole and high enough to go over the low rim.
                Check(W.EarringOut >= 0.6 && W.EarringOut <= 1 && W.PawnHips + W.EarringLift * W.EarringLift / 2 / W.RiseGravity > W.RimLow + 0.25, "a drop throws out from the pole, over the low rim");
                foreach (double clock in VaultClocks)
                {
                    double start = Math.Floor(clock / W.EarringCycle) * W.EarringCycle, before = W.EarringTurn(start);
                    for (double t = start + 0.01; t < start + 2 * W.EarringCycle; t += 0.01)
                    {
                        double now = W.EarringTurn(t), rate = W.Wrap(now - before, 360) / 0.01;
                        Check(rate > W.EarringCreep * 0.95 && rate < W.EarringRush * 1.05, "the tree turns at " + rate + " degrees a second (" + t + ")");
                        double reach = W.EarringReach(t);
                        Check(reach >= W.EarringNear - 1e-9 && reach <= W.EarringFar + 1e-9, "the drops swing between near and far");
                        if (W.EarringCueAt(t) == W.Cue.Go) Check(reach == W.EarringNear && W.EarringReach(t + 0.9) == W.EarringNear, "green means a second or more before they swing out");
                        before = now;
                    }
                }
            });
            Test("Royal wardrobe big trunk (R1057; the user, 12-11: it slams, shakes some seconds, and when it opens whoever was inside is somewhere else in it): alone at a sprint one just makes it through one opening, at a run one does not; a gap lets two pawns squeeze; every slam draws a place of its own for each of twelve people, every place as likely", () => {
                Check(W.TrunkRooms == 4 && W.TrunkSpots == 16 && W.TrunkSpots >= 12, "sixteen places for twelve people");
                Check(W.TrunkWay / W.SprintSpeed < W.TrunkOpen - 0.7 && W.TrunkWay / W.RunSpeed > W.TrunkOpen - 0.2, "its way of " + W.TrunkWay + " m takes " + W.TrunkWay / W.SprintSpeed + " s at a sprint, " + W.TrunkWay / W.RunSpeed + " s at a run; it is open " + W.TrunkOpen + " s");
                Check(W.DividerGap >= 4 * W.BodyHalf && W.DividerGap < 6 * W.BodyHalf, "two pawns squeeze through a gap, three do not");
                Check(W.TrunkTall > W.JumpRise + 0.5 && W.TrunkDoor < W.ChestIn, "nobody gets over a divider");
                for (int d = 0; d < W.DividerZ.Length; d++) Check(d == 0 || W.DividerSide(d) == -W.DividerSide(d - 1), "the gaps change sides");
                for (int s = 0; s < W.TrunkSpots; s++)
                {
                    int room = W.TrunkSpotRoom(s);
                    Check(W.TrunkSpotZ(s) - W.BodyHalf > W.TrunkRoomZ0(room) && W.TrunkSpotZ(s) + W.BodyHalf < W.TrunkRoomZ1(room) && Math.Abs(W.TrunkSpotX(s) - W.LaneMid(W.LaneEast)) + W.BodyHalf < W.ChestIn, "place " + s + " lies in room " + room);
                    for (int o = 0; o < s; o++) Check(Math.Sqrt(Math.Pow(W.TrunkSpotX(s) - W.TrunkSpotX(o), 2) + Math.Pow(W.TrunkSpotZ(s) - W.TrunkSpotZ(o), 2)) > 4 * W.BodyHalf, "places " + o + " and " + s + " are two bodies apart");
                }
                var rooms = new int[W.TrunkRooms];
                int drawn = 0;
                foreach (double clock in VaultClocks)
                    for (int seed = 1; seed <= 10; seed++)
                        for (int n = 0; n < 40; n++)
                        {
                            long turn = W.TrunkTurn(clock) + n;
                            var taken = new HashSet<int>();
                            for (int k = 0; k < 12; k++)
                            {
                                int spot = W.TrunkSpotOf(turn, k, seed);
                                Check(spot >= 0 && spot < W.TrunkSpots && taken.Add(spot), "each of twelve people has a place of their own");
                                rooms[W.TrunkSpotRoom(spot)]++;
                                drawn++;
                            }
                        }
                for (int r = 0; r < rooms.Length; r++) Check(Math.Abs(rooms[r] / (double)drawn - 0.25) < 0.03, "room " + r + " is drawn as often as the others: " + rooms[r] + " of " + drawn);
                foreach (double clock in VaultClocks)
                {
                    double start = Math.Floor(clock / W.TrunkCycle) * W.TrunkCycle, shut = 0;
                    for (double t = start; t < start + W.TrunkCycle; t += 0.01)
                    {
                        if (W.TrunkShutAt(t))
                        {
                            shut += 0.01;
                            Check(W.TrunkLid(t) == 1 && W.TrunkCueAt(t) == W.Cue.Stop, "shut, its lid is down (" + t + ")");
                            Check(Math.Abs(W.TrunkShakeX(t, 3)) <= W.TrunkShake + 1e-9 && Math.Abs(W.TrunkShakeZ(t, 3)) <= W.TrunkShake + 1e-9, "it shakes a little");
                        }
                        else Check(W.TrunkShakeX(t, 3) == 0 && W.TrunkShakeZ(t, 3) == 0, "open, it stands still");
                        if (W.TrunkCueAt(t) == W.Cue.Go) Check(W.TrunkLid(t) == 0 && W.TrunkLid(t + W.TrunkCue * 0.95) == 0, "green means open for a while (" + t + ")");
                    }
                    Check(Math.Abs(shut - W.TrunkShut) < 0.05, "shut " + shut + " s a cycle");
                }
                Check(W.TrunkShut > 2 && W.TrunkShut < 5 && W.TrunkShoveEvery * 2 < W.TrunkShut, "it shakes some seconds and shoves more than once");
            });
            Test("Royal wardrobe shears (R1060; the user, 12-13: two pairs end to end, the first with its handles at the landing, the second the other way about, off the beat - the second begins to open before the first has quite shut; half shut a loop is still a jump from its floor, wide open it is not): the pairs lie from the landing to the cutting table, their points meet; a time to go from blade to blade comes once a cycle; nobody boards or leaves a pair that stands wide open; R1102 (the user, 12-15): a blade never comes near the other arm's handle, and no leap goes from a floor to a boss or back", () => {
                Check(W.ShearCount == 2 && W.ShearZ.Length == 2 && W.ShearFace.Length == 2 && W.ShearLead.Length == 2 && W.ShearFace[0] == 1 && W.ShearFace[1] == -1, "two pairs, the second the other way about");
                Check(Math.Abs(W.HandleReach - W.LoopAlong - W.LoopHalfLong) < 1e-9 && Math.Abs(W.LoopAside - W.LoopHalfWide - W.HandleSlit / 2) < 1e-9, "the loops end HandleReach from the screw and lie a slit apart");
                Check(W.BossRadius > W.ArmFrom && W.BossRadius < W.ArmFrom + 1 && W.BladeRoot > W.BladeTip && W.BladeTip >= 2 * W.BodyHalf + 0.3 && W.LoopHalfWide - W.EyeHalfWide >= 2 * W.BodyHalf && W.LoopHalfLong - W.EyeHalfLong >= 2 * W.BodyHalf, "a pawn has room on a blade's point and on a loop's rim");
                Check(W.HandleReach + W.BladeLength >= 12 && W.HandleReach + W.BladeLength <= 16.5, "a pair is " + (W.HandleReach + W.BladeLength) + " m long (the user: smaller than the 23 m pair of R1027; R1102 longer handles)");
                // From floor to floor.
                Check(Math.Abs(W.ArmZ(0, -W.LoopAside, -W.HandleReach, 0) - W.LandZ1 - W.ShearGap) < 1e-9, "the first pair's loops lie a gap from the landing");
                Check(Math.Abs(W.ArmZ(1, -W.LoopAside, -W.HandleReach, 0) - W.TableZ0 + W.ShearGap) < 1e-9, "the second pair's loops lie a gap from the cutting table");
                Check(Math.Abs(W.ArmZ(1, 0, W.BladeLength, 0) - W.ArmZ(0, 0, W.BladeLength, 0) - W.TipGap) < 1e-9 && Math.Abs(W.TipDistance(0, 0) - W.TipGap) < 1e-9, "the points meet");
                Check(W.ArmX(0, W.ArmOn(0, 1), W.BladeTip, W.BladeLength, 30) > 3 && W.ArmX(1, W.ArmOn(1, 1), W.BladeTip, W.BladeLength, 30) > 3 && W.ArmX(0, W.ArmOn(0, -1), W.BladeTip, W.BladeLength, 30) < -3, "an east blade opens east on either pair");
                Check(W.ShearGap < 0.3 && W.TipGap < 0.5 && Math.Abs(W.HandleGap(0) - W.ShearGap) < 1e-9, "shut, a step");
                // R1102: both floors open ShearMouth either side - the shut loops with room to spare - and railed beyond.
                Check(W.LandMouth == W.ShearMouth && W.TableMouth == W.ShearMouth && W.ShearMouth > W.LoopAside + W.LoopHalfWide + 0.5 && W.ShearMouth < W.LandHalf - 2 &&
                      W.TableHalf > W.ShearMouth + 2 && W.TableHalf < W.HallHalf - 2 && W.TableDeep >= 4, "the floors' mouths take the shut loops and are railed beyond");
                // Half shut a loop is still a jump from its floor; wide open nobody reaches it (the user, 12-13).
                Check(W.HandleGap(20) < R.JumpReach(0, W.RunSpeed) - 0.5 && W.HandleGap(30) < W.SprintLeap - 0.3, "half shut: " + W.HandleGap(20) + " m at 20 degrees, " + W.HandleGap(30) + " at 30");
                Check(W.HandleGap(W.ShearOpen) > W.LongestLeap + 0.5, "wide open the handles are " + W.HandleGap(W.ShearOpen) + " m from their floor's mouth, the longest leap " + W.LongestLeap);
                // R1102 (the user, 12-15: "점프 슬라이딩 해서도 한 번에 못 넘어가고 무조건 가위의 날과 손잡이 부분을 거쳐서"): no leap from
                // the landing onto the first boss, nor from the second boss onto the table.
                Check(W.BossGap > W.LongestLeap + 0.5, "a boss is " + W.BossGap + " m from its floor, the longest leap " + W.LongestLeap);
                // R1102 ("플레이어 눈으로 보기에 손잡이랑 가위 날 부분이 겹쳐지면 안 돼"): beyond the boss a blade and the other arm's
                // handle stay apart however far the pair opens.
                double clearest = double.MaxValue;
                for (double a = 0; a <= W.ShearOpen + 1e-9; a += 5) clearest = Math.Min(clearest, W.BladeToHandle(a));
                Check(clearest >= W.BladeHandleClear && W.BladeToHandle(W.ShearOpen) >= W.BladeHandleClear, "a blade comes within " + clearest + " m of the other arm's handle (wide open " + W.BladeToHandle(W.ShearOpen) + ")");
                Console.WriteLine("    shears: wide open the handles " + W.HandleGap(W.ShearOpen).ToString("0.00") + " m from the mouth, a boss " + W.BossGap.ToString("0.00") + " m from its floor, a blade " +
                                  W.BladeToHandle(W.ShearOpen).ToString("0.00") + " m from the other handle; the longest leap " + W.LongestLeap.ToString("0.00"));
                Check(W.TipDistance(W.ShearOpen, W.ShearOpen) > W.LongestLeap + 1 && W.TipDistance(0, W.ShearOpen) > W.LongestLeap && W.TipDistance(W.ShearOpen, 0) > W.LongestLeap, "nor the other pair's points, either wide open");
                for (double a = 0; a <= W.ShearOpen; a += 1) Check(W.HandleGap(a + 1) > W.HandleGap(a), "the farther open, the farther the loops (" + a + ")");
                // The time: the same cycle, the second ahead by more than the shut time and less than a second more.
                Check(Math.Abs(W.ShearCycle - W.ShearShut - W.ShearOpening - W.ShearHeld - W.ShearClosing) < 1e-9 && W.ShearLead[0] == 0 && W.ShearLead[1] > W.ShearShut && W.ShearLead[1] < W.ShearShut + 1, "the second pair begins to open " + (W.ShearLead[1] - W.ShearShut) + " s before the first is shut");
                Check(W.ShearTipFastest < 4.5, "a blade's point goes at up to " + W.ShearTipFastest + " m/s");
                foreach (double clock in VaultClocks)
                {
                    double start = Math.Floor(clock / W.ShearCycle) * W.ShearCycle, hop = 0, both = 0, board = 0, leave = 0, wide = 0;
                    int times = 0;
                    bool was = false;
                    for (double t = start; t < start + W.ShearCycle; t += 0.01)
                    {
                        for (int i = 0; i < W.ShearCount; i++)
                        {
                            double a = W.ShearAngle(i, t);
                            Check(a >= 0 && a <= W.ShearOpen + 1e-9 && Math.Abs(W.ShearAngle(i, t + 0.01) - a) < 0.5, "pair " + i + " never jumps (" + t + ")");
                        }
                        bool near = W.TipDistanceAt(t) <= W.HopGap;
                        if (near) hop += 0.01;
                        if (near && !was) times++;
                        was = near;
                        if (W.ShearAngle(0, t) == 0 && W.ShearAngle(1, t) == 0) both += 0.01;
                        if (W.HandleGap(W.ShearAngle(0, t)) <= W.HopGap) board += 0.01;
                        if (W.HandleGap(W.ShearAngle(1, t)) <= W.HopGap) leave += 0.01;
                        if (W.ShearAngle(1, t) >= W.ShearOpen - 0.5) wide += 0.01;
                        // The lamps tell the truth.
                        if (W.ShearTipCue(t) == W.Cue.Go) Check(near, "green on the bosses means the points are a hop apart (" + t + ")");
                        if (W.ShearTipCue(t) == W.Cue.Stop) Check(!near && W.TipDistanceAt(t + W.TipCueAhead * 0.5) > W.HopGap, "red means not now and not in a second (" + t + ")");
                        if (W.ShearHandleCue(0, t) == W.Cue.Stop) Check(W.HandleGap(W.ShearAngle(0, t)) > W.ReachGap, "red by the landing means too far (" + t + ")");
                    }
                    Check(hop > 1.2 && hop < 2.6 && times <= 2, "the points are a hop apart " + hop + " s of a cycle of " + W.ShearCycle);
                    Check(both == 0, "the two pairs are never shut at once (" + both + " s)");
                    Check(board > 3 && leave > 3 && wide >= W.ShearHeld - 0.05, "a pair is a hop from its floor " + board + " s of a cycle, and stands wide open " + wide + " s");
                }
                // From the first boss to the first pair's points and over: the blinking lamp gives the time to get there.
                Check((W.BladeLength - W.BossRadius) / W.SprintSpeed < W.TipCueAhead + 0.5, "from the boss to the points at a sprint: " + (W.BladeLength - W.BossRadius) / W.SprintSpeed + " s");
                Check(W.ShearY + W.PawnHips - W.CatchY1 < W.FallRespawn, "whoever falls off the shears is caught over the hall's floor");
                VaultRepeats("ShearAngle", t => W.ShearAngle(1, t), W.ShearCycle, false, 1e-5);
            });
            Test("Royal wardrobe robe rails (R1057; two of them from R1062): two rails of the one turning robe, each a storey up - the second turns the other way and goes quicker with hangers empty; a robe passes the lower tongue within a jump and the upper one over it; no hem sweeps a floor; a robe is thick enough to climb on every face and to stand on", () => {
                Check(W.RailTurn.Length == W.RailCount && W.RailSense.Length == W.RailCount && W.RailEmpties.Length == W.RailCount, "two rails");
                for (int rail = 1; rail < W.RailCount; rail++) Check(W.RailTurn[rail] < W.RailTurn[rail - 1] && W.RailSense[rail] == -W.RailSense[rail - 1] && W.RailEmpties[rail] > W.RailEmpties[rail - 1], "rail " + rail + " is quicker, the other way about and emptier");
                Check(W.HemOver < W.PawnChest - 0.15 && W.RobeTall > W.PawnTall * 2, "a robe's hem passes a floor under a standing pawn's chest: it takes hold without a jump");
                // R1062: nothing of a pawn gets in under a hem (its hips stand 0.256 m up: under 0.25 m its legs did, and the
                // robe pushing its hips flung it), but the robe clears the floor.
                Check(W.HemOver > 0.01 && W.HemOver < 0.06, "a robe's hem all but sweeps the floors (" + W.HemOver + " m): no pawn's legs get in under it");
                for (int rail = 0; rail < W.RailCount; rail++)
                {
                    double low = W.RestY(rail) + W.HemOver, high = W.RestY(rail + 1) + W.HemOver;
                    Check(W.Hem(rail, 0) == low && W.Hem(rail, 180) == high, "rail " + rail + " runs from the lower floor to the upper one");
                    for (double a = 0; a < 360; a += 0.5)
                    {
                        double h = W.Hem(rail, a), x = W.RailPointX(rail, a), z = W.RailPointZ(rail, a);
                        Check(Math.Abs(W.Hem(rail, a + 0.5) - h) < 0.03 && h >= low - 1e-9 && h <= high + 1e-9, "rail " + rail + "'s hem has no step at " + a);
                        // Over either tongue (a robe's half width more) the hem clears it.
                        if (Math.Abs(x) < W.TongueHalf + W.RobeWide / 2)
                        {
                            // R1062: and passes it level - a hem coming down onto a tongue would close on whoever lies there.
                            if (z > W.RailZ(rail)) Check(Math.Abs(h - high) < 1e-9, "rail " + rail + "'s hem passes the upper tongue level at " + a);
                            else Check(Math.Abs(h - low) < 1e-9, "rail " + rail + "'s hem passes the lower tongue level at " + a);
                        }
                    }
                    Check(Math.Abs(W.RailPointX(rail, 0)) < 1e-9 && W.RailPointZ(rail, 0) < W.RailZ(rail) - 5.9 && W.RailPointZ(rail, 180) > W.RailZ(rail) + 5.9 && W.RailPointX(rail, 90) * W.RailSense[rail] > 5.9, "rail " + rail + " turns from the south point about to the north");
                    Check(Math.Abs(W.RailYaw(rail, 0) - 180) < 1e-9 && Math.Abs(W.Wrap(W.RailYaw(rail, 180), 360)) < 1e-9, "a robe faces out: south over the lower tongue, north over the upper one");
                    for (double a = 0; a < 360; a += 15)
                    {
                        double yaw = W.RailYaw(rail, a) * Math.PI / 180, ox = W.RailPointX(rail, a) / W.RailRadius, oz = (W.RailPointZ(rail, a) - W.RailZ(rail)) / W.RailRadius;
                        Check(Math.Abs(Math.Sin(yaw) - ox) < 1e-9 && Math.Abs(Math.Cos(yaw) - oz) < 1e-9, "rail " + rail + "'s robe at " + a + " faces out from the middle");
                    }
                    foreach (double clock in VaultClocks)
                    {
                        double before = W.RobeAngle(rail, 3, clock);
                        double step = W.Wrap(W.RobeAngle(rail, 3, clock + 0.01) - before, 360);
                        Check(step > 0 && step < 1 && Math.Abs(step / 0.01 - 360 / W.RailTurn[rail]) < 0.2, "rail " + rail + " turns once in " + W.RailTurn[rail] + " s");
                    }
                    for (int seed = 1; seed <= 20; seed++)
                    {
                        int empty = 0;
                        for (int k = 0; k < W.RobeCount; k++)
                            if (W.RobeEmpty(rail, k, seed))
                            {
                                empty++;
                                Check(!W.RobeEmpty(rail, (k + 1) % W.RobeCount, seed), "no two empty hangers side by side on rail " + rail);
                            }
                        Check(empty == W.RailEmpties[rail], empty + " empty hangers on rail " + rail + " (seed " + seed + ")");
                    }
                    Check(W.RobeSpeed(rail) < W.SprintSpeed, "rail " + rail + "'s robes go by at " + W.RobeSpeed(rail) + " m/s");
                }
                // Climbing over a robe's top a pawn comes down 0.63 m in from the face it climbed (RagdollPawn.TryStartTopOut): on the top.
                Check(W.RailRise > W.PawnTall + 0.4 && W.RobeThick > 0.63 + 0.3 && W.CapThick > 0 && W.CapThick < 0.2, "a pawn stands on a robe's top under the rail's bar");
                Check(W.RobeThick >= 2 * 0.42 && W.RobeThick < W.RobeWide, "a robe's edge is a face wide enough to go round (the corner probe reaches 0.42 m)");
                Check(2 * Math.PI * W.RailRadius / W.RobeCount > W.RobeWide + 2, "a gap between two robes");
            });
            Test("Royal wardrobe hall (R1061; the user, 12-13: the hall's walls, ceiling and floor dressed as a royal dressing room - pictures only, the course as it was): the walls' bays run from just clear of the top gallery to the north corner; beside the terraces and beside the chests' lids the dressing keeps back; the balcony is level with the gate and out of every leap's reach; the chandeliers hang over the last rail's hub", () => {
                Check(W.BayCount == 18 && Math.Abs(W.BayZ(0) - W.BayZ0) < 1e-9 && Math.Abs(W.BayZ(W.BayCount) - (W.HallZ1 - W.WallThick - W.PierHalf)) < 1e-9, "the bays run from the first pier to the north corner's");
                Check(W.BayDeep > 8 && W.BayDeep < 10, "a bay is " + W.BayDeep + " m");
                Check(W.BayZ0 - W.PierHalf - 0.15 > W.TopZ1 && W.BayZ0 < W.ForkZ1, "the first pier stands clear of the top gallery, before the first chests");
                Check(Math.Abs(W.BayZ(-2) - W.WallThick - W.PierHalf) < 1e-9 && W.BayZ(-1) > W.BayZ(-2) + 6 && Math.Abs(W.BayZ(-1) - W.BayZ0 + W.BayDeep) < 1e-9, "two more bays beside the terraces");
                // Beside the terraces: flat (the racks run to within a hand of the walls), up to over the head of a pawn that jumps on the top gallery.
                Check(W.DressFlat < W.HallHalf - (W.TerraceHalf - 1 + W.RackLong / 2) && W.DressUnderBalcony(-2) == W.DressFlat && W.DressUnderBalcony(-1) == W.DressFlat, "beside the terraces the dressing is flat: " + W.DressFlat + " m");
                Check(W.DressFlatTop > W.TopY + W.PawnTall + W.JumpRise && W.DressFlatTop < 14, "flat up to " + W.DressFlatTop + " m");
                // Beside the chests: every pier and bay whose line lies before the landing; the next pier stands past the lids.
                int beside = 0;
                for (int bay = 0; bay <= W.BayCount; bay++)
                {
                    if (W.BesideLids(bay))
                    {
                        beside++;
                        Check(W.DressUnderBalcony(bay) == W.DressBesideLids, "bay " + bay + " is beside the chests");
                    }
                    else Check(W.BayZ(bay) - W.PierHalf - 0.15 >= W.LandZ0 && W.DressUnderBalcony(bay) == W.DressOut, "pier " + bay + " stands past the chests");
                }
                // Seven since R1102 (the shears' handles longer, the bays a little deeper: the eighth's pier is 1.4 m past the crown
                // chest's end), eight in R1101 (its pier 0.2 m past it), five before.
                Check(beside == 7 && W.DressBesideLids <= 0.4 && W.DressBesideLids < W.DressOut && W.DressOut < W.BalconyDeep, beside + " bays beside the chests, " + W.DressBesideLids + " m out; elsewhere " + W.DressOut);
                // The balcony: level with the gate, and nothing a pawn stands on is within a leap of it.
                Check(W.BalconyY == W.ExitY && W.BalconyDeep >= 1 && W.BalconyDeep <= 1.5 && Math.Abs(W.BalconyEdge - W.HallHalf + W.BalconyDeep) < 1e-9, "the balcony is level with the gate, " + W.BalconyDeep + " m out");
                Check(W.BalconyReach(W.RestHalf, W.ExitY) < W.BalconyEdge - 0.5, "from the last platform's edge (were it not railed) a leap gets to " + W.BalconyReach(W.RestHalf, W.ExitY) + " m, the balcony begins at " + W.BalconyEdge);
                Check(W.BalconyReach(W.TopRobeX, W.TopRobeY) < W.ChamberBalconyEdge - 5, "from the top of a robe of the last rail a leap gets to " + W.BalconyReach(W.TopRobeX, W.TopRobeY) + " m, the robe chamber's balcony begins at " + W.ChamberBalconyEdge);
                Check(W.Hem(0, 90) + W.RobeTall + W.JumpRise < W.BalconyY - 1, "nor from a robe of the first rail on the half of its turn that passes the nave's end: its top is " + (W.Hem(0, 90) + W.RobeTall) + " m up there at the most");
                Check(W.BalconyReach(W.LandHalf, W.ChestY) == W.LandHalf && W.BalconyReach(W.BoardHalf, W.RestY(W.RailCount - 1)) == W.BoardHalf, "from the floors below nobody gets up to it");
                // The robe chamber (R1062): wider from a bay's line past the cutting table's south edge, round both rails.
                Check(W.WideHalf > W.HallHalf + 6 && Math.Abs(W.WideZ0 - W.BayZ(W.WideBay)) < 1e-9 && W.WideZ0 > W.TableZ0 && W.WideZ0 < W.RailZ(0) - W.RailRadius - 1 && W.HalfAt(W.WideZ0 - 0.1) == W.HallHalf && W.HalfAt(W.WideZ0) == W.WideHalf,
                      "the hall is " + W.WideHalf + " m either side from z " + W.WideZ0);
                Check(W.LoopOut(W.ShearOpen) + W.LoopHalfLong < W.HallHalf - 2, "the shears' loops, wide open, stay clear of the nave's walls");
                // The chandeliers.
                Check(W.ChandelierFoot > W.RailHubTop + 1 && W.ChandelierFoot > W.ExitY + W.GateTall - 0.5 && W.ChandelierDrop >= 4, "the chandeliers end at " + W.ChandelierFoot + " m, the last rail's hub at " + W.RailHubTop);
            });

            Test("Royal wardrobe route, checkpoints and beats (R1057): from the entry over the terraces and the fork, down the middle between the two lanes - a player's place along it is right whichever they chose -, over the landing and the shears, over the first rail, down the ironing board, over the second rail and into the gate, through the beats in order; the seven checkpoints stand on their own floors, and a fall from a chest goes back to the fork", () => {
                int last = W.RouteX.Length - 1;
                Check(W.RouteX[0] == W.EntryX && W.RouteY[0] == W.Ground && W.RouteZ[0] == 0 && W.RouteX[last] == W.ExitX && Math.Abs(W.RouteY[last] - W.ExitY) < 1e-9 && W.RouteZ[last] == W.ExitZ, "the route runs from the entry to the exit");
                Check(W.RouteLeg.Length == last, "one beat a leg");
                // About 188 m since R1101 (the lanes 20.5 m longer, as the user asked on 12-15), 167 before.
                Check(W.RouteLength > 180 && W.RouteLength < 200, "the route is " + W.RouteLength + " m long");
                // Whoever is anywhere in a lane is nearest the point of the route level with them.
                for (int lane = 0; lane < W.Lanes; lane++)
                    for (double x = -W.ChestHalf; x <= W.ChestHalf; x += 0.5)
                        for (double z = W.TopZ1; z <= W.LandZ0; z += 0.5)
                        {
                            double best = double.MaxValue, at = 0;
                            for (int i = 1; i <= last; i++)
                                for (int k = 0; k <= 100; k++)
                                {
                                    double u = k / 100.0, rx = W.RouteX[i - 1] + (W.RouteX[i] - W.RouteX[i - 1]) * u, ry = W.RouteY[i - 1] + (W.RouteY[i] - W.RouteY[i - 1]) * u, rz = W.RouteZ[i - 1] + (W.RouteZ[i] - W.RouteZ[i - 1]) * u;
                                    double d = Math.Pow(rx - W.LaneMid(lane) - x, 2) + Math.Pow(ry - W.ChestY - 0.256, 2) + Math.Pow(rz - z, 2);
                                    if (d < best) { best = d; at = rz; }
                                }
                            Check(Math.Abs(at - z) < 0.5, "a player at z " + z + " in lane " + lane + " is measured at z " + at);
                        }
                var left = new HashSet<int>();
                for (int i = 1; i < W.RouteLeg.Length; i++)
                {
                    if (W.RouteLeg[i] == W.RouteLeg[i - 1]) continue;
                    left.Add(W.RouteLeg[i - 1]);
                    Check(!left.Contains(W.RouteLeg[i]), "the route does not come back to " + W.BeatLabel[W.RouteLeg[i]]);
                }
                foreach (int b in new[] { W.BeatDoorway, W.BeatTerraces, W.BeatFork, W.BeatLane, W.BeatLanding, W.BeatShears, W.BeatTable, W.BeatRail0, W.BeatBoard, W.BeatRail0 + 2, W.BeatGate })
                    Check(W.RouteLeg.Contains(b), "the route passes " + W.BeatLabel[b]);
                // The beats' boxes: each chest's middle is its own beat, the rails' middles theirs, and every place along the way has one.
                for (int lane = 0; lane < W.Lanes; lane++)
                    for (int c = 0; c < W.ChestsPerLane; c++)
                        Check(W.BeatAt(W.LaneMid(lane), W.ChestY + 0.5, (W.ChestZ0[lane][c] + W.ChestZ1[lane][c]) / 2) == W.BeatChest0 + lane * W.ChestsPerLane + c, "chest " + c + " of lane " + lane + " is its own beat");
                for (int rail = 0; rail < W.RailCount; rail++) Check(W.BeatAt(0, W.RestY(rail) + 2, W.RailZ(rail)) == W.BeatRail0 + 2 * rail, "rail " + rail + " is its own beat");
                for (int lane = 0; lane < W.Lanes; lane++)
                    for (double z = 0; z <= W.HallZ1; z += 0.25) Check(W.BeatAt(W.LaneMid(lane), z < W.TerraceZ0 ? 0.5 : z < W.TopZ0 ? 5 : W.TopY + 0.5 + Math.Max(0, z - W.TableZ1) * 0.15, z) >= 0, "a beat at z " + z);
                Check(W.BeatAt(0, W.ShearY + 0.5, (W.LandZ1 + W.TableZ0) / 2) == W.BeatShears && W.BeatAt(3, W.ShearY + 0.5, W.ShearZ[1]) == W.BeatShears && W.BeatAt(0, W.ShearY + 0.5, (W.TableZ0 + W.TableZ1) / 2) == W.BeatTable, "the shears and the cutting table are their own beats");
                int cps = W.CheckpointX.Length;
                Check(cps == 7 && new[] { W.CheckpointY.Length, W.CheckpointZ.Length, W.CheckpointYaw.Length, W.CheckpointWidth.Length, W.CheckpointFloorX0.Length, W.CheckpointFloorX1.Length, W.CheckpointFloorZ0.Length,
                                         W.CheckpointFloorZ1.Length }.All(l => l == cps), "CP0..CP6");
                Check(W.BeatBoard == W.BeatRail0 + 1 && W.BeatGate == W.BeatRail0 + 2 * W.RailCount - 1 && W.BeatAt(0, W.BoardY + 0.5, (W.BoardZ0 + W.BoardZ1) / 2) == W.BeatBoard && W.BeatAt(W.MaidX, 2, W.RailZ(1)) == W.BeatRail0 + 2,
                      "the ironing board is its own beat, and the robe chamber is in its rails' beats from wall to wall");
                int[] beatOf = { W.BeatDoorway, W.BeatFork, W.BeatLanding, W.BeatTable, W.BeatBoard, W.BeatBoard, W.BeatGate };
                for (int n = 0; n < cps; n++)
                {
                    double hx = W.CheckpointWidth[n] / 2, hz = W.BodyHalf;
                    Check(W.CheckpointYaw[n] == 0, "CP" + n + " faces the way on");
                    Check(W.CheckpointX[n] - hx >= W.CheckpointFloorX0[n] && W.CheckpointX[n] + hx <= W.CheckpointFloorX1[n] && W.CheckpointZ[n] - hz >= W.CheckpointFloorZ0[n] && W.CheckpointZ[n] + hz <= W.CheckpointFloorZ1[n], "CP" + n + "'s spots stand on its floor");
                    Check(W.BeatAt(W.CheckpointX[n], W.CheckpointY[n] + 0.9, W.CheckpointZ[n]) == beatOf[n], "CP" + n + " stands in " + W.BeatLabel[beatOf[n]]);
                    Check(n == 0 || (W.CheckpointZ[n] > W.CheckpointZ[n - 1] && W.CheckpointY[n] >= W.CheckpointY[n - 1]), "CP" + n + " lies on from CP" + (n - 1));
                }
                // A chest has no checkpoint of its own: whoever falls off one comes back to the fork.
                for (int n = 0; n < cps; n++) Check(W.CheckpointFloorZ1[n] <= W.TopZ1 + 1e-9 || W.CheckpointFloorZ0[n] >= W.LandZ0 - 1e-9, "no checkpoint on the chests");
                Check(W.CheckpointFloorZ1[W.CheckpointFork] == W.TopZ1 && W.CheckpointFloorZ0[W.CheckpointLanding] == W.LandZ0, "the fork's checkpoint before the chests, the landing's after them");
                // Nor have the shears: whoever falls off them comes back to the landing.
                Check(W.CheckpointFloorZ1[W.CheckpointLanding] == W.LandZ1 && W.CheckpointFloorZ0[W.CheckpointTable] == W.TableZ0, "the landing's checkpoint before the shears, the table's after them");
                // The ironing board has two: its south strip before the irons, its nose after them - neither where an iron comes.
                Check(W.CheckpointFloorZ0[W.CheckpointBoard] == W.BoardZ0 && W.CheckpointFloorZ1[W.CheckpointBoard] <= W.FieldZ0 && W.CheckpointFloorZ0[W.CheckpointNose] >= W.FieldZ1 && W.CheckpointFloorZ1[W.CheckpointNose] == W.BoardZ1,
                      "the board's checkpoints stand before and after the dress");
                Check(W.CheckpointWidth[W.CheckpointNose] / 2 + W.BodyHalf < W.BoardHalfAt(W.CheckpointZ[W.CheckpointNose] + W.BodyHalf), "the nose is wide enough for its checkpoint's spots");
            });
            Test("Royal wardrobe ironing board (R1062; the user, 12-14: the floor between the two rails, wider, with irons going about): the board runs from the first rail to its nose; three irons - two shuttles across and one round an oval - never leave the dress, never meet and never come onto a checkpoint's strip; a lane an iron has left can be crossed at a run; a wrinkle is a hop, and an iron presses flat the ones it passes", () => {
                Check(W.IronCount == 3 && W.IronSlide.Length == W.IronCount && W.IronDwell.Length == W.IronCount && W.IronLag.Length == W.IronCount && W.IronShuttleZ.Length == W.IronCount, "three irons");
                Check(Math.Abs(W.BoardZ1 - W.BoardZ0 - W.BoardDeep) < 1e-9 && W.BoardHalf > W.RestHalf && W.NoseHalf >= W.TongueHalf + 1 && W.NoseHalf < W.BoardHalf && W.FieldZ0 >= W.BoardZ0 + 3 && W.FieldZ1 == W.NoseZ0,
                      "the board is wider than a platform and narrows to its nose");
                Check(W.BoardHalfAt(W.BoardZ0) == W.BoardHalf && Math.Abs(W.BoardHalfAt(W.BoardZ1) - W.NoseHalf) < 1e-9 && W.BoardHalfAt((W.NoseZ0 + W.BoardZ1) / 2) < W.BoardHalf, "its width along the way");
                for (int i = 0; i < W.IronCount; i++)
                {
                    Check(Math.Abs(W.IronPeriod / W.IronCycle(i) - Math.Round(W.IronPeriod / W.IronCycle(i))) < 1e-9, "iron " + i + " repeats within the period");
                    double fastest = 0, slowest = double.MaxValue;
                    bool rests = false;
                    for (double t = 0; t < W.IronPeriod; t += 0.02)
                    {
                        double x = W.IronXAt(i, t), z = W.IronZAt(i, t), yaw = W.IronYaw(i, t) * Math.PI / 180;
                        // Its sole's four corners on the dress.
                        foreach (int a in new[] { -1, 1 })
                            foreach (int l in new[] { -1, 1 })
                            {
                                double cx = x + a * W.IronWide / 2 * Math.Cos(yaw) + l * W.IronLong / 2 * Math.Sin(yaw), cz = z - a * W.IronWide / 2 * Math.Sin(yaw) + l * W.IronLong / 2 * Math.Cos(yaw);
                                Check(Math.Abs(cx) <= W.BoardHalf - 0.3 && cz >= W.FieldZ0 + 0.3 && cz <= W.FieldZ1 - 0.3, "iron " + i + " stays on the dress at " + t);
                            }
                        Check(Math.Abs(W.IronXAt(i, t + W.IronPeriod) - x) < 1e-6 && Math.Abs(W.IronZAt(i, t + W.IronPeriod) - z) < 1e-6, "iron " + i + " repeats");
                        Check(Math.Sqrt(Math.Pow(W.IronXAt(i, t + 0.02) - x, 2) + Math.Pow(W.IronZAt(i, t + 0.02) - z, 2)) < 0.25, "iron " + i + " never jumps");
                        double speed = W.IronSpeed(i, t);
                        if (W.IronMoving(i, t)) { fastest = Math.Max(fastest, speed); slowest = Math.Min(slowest, speed); }
                        else rests = true;
                        for (int other = i + 1; other < W.IronCount; other++)
                            Check(!W.IronOver(other, t, 0.3, x - 0.01, x + 0.01, z - 0.01, z + 0.01) && Math.Abs(W.IronZAt(other, t) - z) + Math.Abs(W.IronXAt(other, t) - x) > 2.5, "irons " + i + " and " + other + " never meet");
                    }
                    Check(fastest < 9.5 && fastest > 2, "iron " + i + " goes " + fastest + " m/s at its fastest");
                    Check(rests == (i != W.IronOval), "a shuttle rests at its ends, the oval's iron never does");
                    if (i == W.IronOval) Check(slowest > 0.8, "the oval's iron never creeps: " + slowest + " m/s (it knocks down at 0.8)");
                }
                // A shuttle's lane is free at a place long enough to cross at a run, once a cycle.
                foreach (int i in new[] { 0, 2 })
                    foreach (double x in new[] { -6.0, -3.0, 0.0, 3.0, 6.0 })
                    {
                        double free = 0, best = 0, cross = (W.IronWide + 2 * W.BodyHalf) / W.RunSpeed;
                        for (double t = 0; t < 2 * W.IronCycle(i); t += 0.02)
                        {
                            free = W.IronOver(i, t, W.BodyHalf, x, x, W.IronShuttleZ[i] - W.IronWide / 2, W.IronShuttleZ[i] + W.IronWide / 2) ? 0 : free + 0.02;
                            best = Math.Max(best, free);
                        }
                        Check(best > cross + 0.6, "shuttle " + i + "'s lane is free " + best + " s at x " + x + " (a run across takes " + cross + ")");
                    }
                Check(W.IronCueAt(0, W.IronLag[0] + 0.1) == W.Cue.Stop && W.IronCueAt(0, W.IronLag[0] + W.IronSlide[0] + 0.1) == W.Cue.Off && W.IronCueAt(0, W.IronLag[0] + W.IronSlide[0] + W.IronDwell[0] - 0.1) == W.Cue.Warn && W.IronCueAt(W.IronOval, 3) == W.Cue.Stop,
                      "a shuttle's lamp: red while it goes, dark at an end, blinking before it leaves");
                // The wrinkles.
                Check(W.RidgeTall < W.JumpRise - 0.2 && W.RidgeTall > W.StepLip && W.RidgeCols * W.RidgeCell == 2 * W.BoardHalf && W.RidgeZ(0) - W.RidgeThick / 2 > W.FieldZ0 && W.RidgeZ(W.RidgeRows - 1) + W.RidgeThick / 2 < W.FieldZ1,
                      "a wrinkle is a hop, and the rows lie on the dress from side to side");
                int pressed = 0;
                for (int row = 0; row < W.RidgeRows; row++)
                    for (int col = 0; col < W.RidgeCols; col++)
                    {
                        if (W.RidgePasses(row, col) > 0) pressed++;
                        for (double t = 0; t < W.IronPeriod; t += 0.05)
                        {
                            double flat = W.RidgeFlat(row, col, t), top = W.RidgeTop(row, col, t);
                            Check(flat >= 0 && flat <= 1 && top <= W.BoardY + W.RidgeTall + 1e-9 && top >= W.BoardY - 0.03, "wrinkle " + row + "-" + col + " at " + t);
                            // Under an iron's sole a wrinkle lies flat.
                            for (int i = 0; i < W.IronCount; i++)
                                if (W.IronOver(i, t, 0, W.RidgeX(col) - W.RidgeCell / 2, W.RidgeX(col) + W.RidgeCell / 2, W.RidgeZ(row) - W.RidgeThick / 2, W.RidgeZ(row) + W.RidgeThick / 2))
                                    Check(flat > 0.6, "wrinkle " + row + "-" + col + " is only " + flat + " flat under iron " + i + " at " + t);
                        }
                    }
                Check(pressed >= W.RidgeRows * W.RidgeCols / 2, pressed + " of " + W.RidgeRows * W.RidgeCols + " wrinkles are pressed by an iron at some time");
                // Each of them stands up again between two passes: a wrinkle is there to hop more often than not.
                double up = 0, all = 0;
                for (int row = 0; row < W.RidgeRows; row++)
                    for (int col = 0; col < W.RidgeCols; col++)
                        for (double t = 0; t < W.IronPeriod; t += 0.1)
                        {
                            all++;
                            if (W.RidgeFlat(row, col, t) <= 0) up++;
                        }
                Check(up / all > 0.3 && up / all < 0.9, "the wrinkles stand " + up / all + " of the time");
                Check(W.FallRespawn < W.BoardY + W.PawnHips - W.CatchY1 || W.BoardY - 3.2 > W.CatchY1, "whoever is thrown off the board is caught before the hall's floor");
            });
            Test("Royal wardrobe perfume (R1062; the user, 12-14: either side of every rail something that makes whoever it finds fall, dodged behind the hanging robe - giant maids with scent bottles): a bottle either side of each rail at the height of the robes passing it; the two of a rail never puff at once; a puff finds a pawn on a robe's outer face, on its edge and on its top, and nobody behind it; a hanger's empty place shelters nobody", () => {
                Check(W.SprayPeriod.Length == W.RailCount && W.SprayLong.Length == W.RailCount && W.SprayLag.Length == W.RailCount, "a rhythm a rail");
                for (int rail = 0; rail < W.RailCount; rail++)
                {
                    int up = W.RailUpSide(rail);
                    Check(W.SprayDegrees(rail, up) == 90 && W.SprayDegrees(rail, -up) == 270 && Math.Abs(W.RailPointX(rail, 90) - up * W.RailRadius) < 1e-9, "rail " + rail + "'s robes go up past the maid on side " + up);
                    Check(Math.Abs(W.NozzleY(rail) - (W.Hem(rail, 90) + W.RobeTall / 2)) < 1e-9 && Math.Abs(W.Hem(rail, 90) - W.Hem(rail, 270)) < 1e-6, "both bottles of rail " + rail + " are level with the robes that pass them");
                    Check(W.SprayLong[rail] < W.SprayPeriod[rail] / 2 && W.SprayLong[rail] + W.SprayWarn + 0.5 < W.SprayPeriod[rail] && W.SprayLong[rail] >= 1, "rail " + rail + ": a puff, a pause, a warning");
                    double on = 0;
                    for (double t = 0; t < 10 * W.SprayPeriod[rail]; t += 0.01)
                    {
                        bool west = W.SprayOn(rail, -1, t), east = W.SprayOn(rail, 1, t);
                        Check(!(west && east), "rail " + rail + "'s bottles never puff at once (" + t + ")");
                        if (east) on += 0.01;
                        foreach (int side in new[] { -1, 1 })
                        {
                            var cue = W.SprayCue(rail, side, t);
                            Check((cue == W.Cue.Stop) == W.SprayOn(rail, side, t) && (cue != W.Cue.Warn || W.SprayWait(rail, side, t) <= W.SprayWarn + 1e-9), "bottle " + rail + "/" + side + "'s lamp at " + t);
                            Check(W.SprayShare(rail, side, t) > 0 == W.SprayOn(rail, side, t) || Math.Abs(W.SprayShare(rail, side, t)) < 1e-9, "its puff is seen while it lasts");
                            double squeeze = W.BulbSqueeze(rail, side, t);
                            Check(squeeze >= 0 && squeeze <= 1 && (!W.SprayOn(rail, side, t) || squeeze == 1), "its bulb at " + t);
                        }
                    }
                    Check(Math.Abs(on / (10 * W.SprayPeriod[rail]) - W.SprayLong[rail] / W.SprayPeriod[rail]) < 0.01, "rail " + rail + "'s east bottle puffs " + W.SprayLong[rail] + " s of every " + W.SprayPeriod[rail]);
                    // Whom a puff finds, with a robe right before the bottle.
                    foreach (int side in new[] { -1, 1 })
                    {
                        double clock = double.NaN;
                        int robe = -1;
                        for (double t = 1762000000; t < 1762000000 + 200 && robe < 0; t += 0.01)
                        {
                            if (!W.SprayOn(rail, side, t)) continue;
                            for (int k = 0; k < W.RobeCount; k++)
                                if (!W.RobeEmpty(rail, k, 7) && Math.Abs(W.RobeAngle(rail, k, t) - W.SprayDegrees(rail, side)) < 0.2) { robe = k; clock = t; }
                        }
                        Check(robe >= 0, "a robe passes bottle " + rail + "/" + side + " during a puff");
                        if (robe < 0) continue;
                        double a = W.RobeAngle(rail, robe, clock), hem = W.Hem(rail, a), z = W.RailZ(rail), mid = hem + W.RobeTall / 2;
                        double front = side * (W.RailRadius + W.RobeThick / 2 + 0.23), behind = side * (W.RailRadius - W.RobeThick / 2 - 0.23);
                        Check(W.InSpray(rail, side, front, mid, z) && W.SprayFinds(rail, side, front, mid, z, clock, 7), "a puff finds a pawn on the robe's outer face");
                        Check(W.InSpray(rail, side, behind, mid, z) && W.BehindRobe(rail, behind, mid, z, clock, 7) && !W.SprayFinds(rail, side, behind, mid, z, clock, 7), "and nobody behind the robe");
                        Check(!W.SprayFinds(rail, side, behind, hem + 0.3, z + 0.6, clock, 7) && !W.SprayFinds(rail, side, behind, hem + W.RobeTall - 0.3, z - 0.6, clock, 7), "nor near the robe's corners behind it");
                        Check(W.SprayFinds(rail, side, side * W.RailRadius, mid, z + W.RobeWide / 2 + 0.23, clock, 7) && W.SprayFinds(rail, side, side * W.RailRadius, mid, z - W.RobeWide / 2 - 0.23, clock, 7), "it finds a pawn on the robe's edge");
                        Check(W.SprayFinds(rail, side, side * W.RailRadius, hem + W.RobeTall + W.PawnHips, z, clock, 7), "and one standing on its top");
                        Check(!W.SprayFinds(rail, side, front, mid, z, clock + W.SprayLong[rail] + 0.1, 7) || W.SprayOn(rail, side, clock + W.SprayLong[rail] + 0.1), "between puffs it finds nobody");
                        Check(!W.InSpray(rail, side, -front, mid, z) && !W.InSpray(rail, side, front, mid, z + 4) && !W.InSpray(rail, side, front, hem - 2, z) && !W.InSpray(rail, side, side * 2, mid, z), "its scent keeps to its own side, its stretch of the rail and the robes' height");
                        // Half a robe's width on, with no robe before it: the place behind is found.
                        double gap = 360.0 / W.RobeCount / 2 * Math.PI / 180, bx = side * (W.RailRadius - W.RobeThick / 2 - 0.23) * Math.Cos(gap * 0.6), bz = z + (W.RailRadius - W.RobeThick / 2 - 0.23) * Math.Sin(gap * 0.6);
                        Check(!W.BehindRobe(rail, bx, mid, bz, clock, 7), "between two robes nothing shelters");
                    }
                    for (int k = 0; k < W.RobeCount; k++)
                    {
                        double into = W.RobeIntoSpray(rail, k, up, 1762000000, out double leaves);
                        Check(leaves > into && Math.Abs(leaves - into - 2 * W.SprayHalf / (360 / W.RailTurn[rail])) < 1e-6 && into > 1762000000 - W.RailTurn[rail] && into < 1762000000 + W.RailTurn[rail], "robe " + k + " of rail " + rail + " passes the scent");
                        double mid = (into + leaves) / 2;
                        Check(Math.Abs(W.Wrap(W.RobeAngle(rail, k, mid) - 90 + 180, 360) - 180) < 0.5, "and is before the bottle half way through it");
                    }
                }
                // An empty hanger shelters nobody (rail 2 has two).
                {
                    int rail = 1, side = W.RailUpSide(1), seed = 7, empty = -1;
                    for (int k = 0; k < W.RobeCount; k++) if (W.RobeEmpty(rail, k, seed)) empty = k;
                    Check(empty >= 0, "rail 2 has an empty hanger");
                    double clock = 1762000000;
                    while (Math.Abs(W.RobeAngle(rail, empty, clock) - 90) > 0.2) clock += 0.01;
                    double behind = side * (W.RailRadius - W.RobeThick / 2 - 0.23), mid = W.Hem(rail, 90) + W.RobeTall / 2;
                    Check(!W.BehindRobe(rail, behind, mid, W.RailZ(rail), clock, seed), "behind an empty hanger there is no robe");
                }
                // The bottles and the maids fit between the rails and the chamber's walls; a maid's bottle is at her face.
                Check(W.NozzleX > W.RailRadius + W.RobeThick / 2 + 3 && W.NozzleX < W.MaidX - 5 && W.MaidX + 0.26 * W.MaidTall < W.WideHalf - W.BalconyDeep, "bottle " + W.NozzleX + ", maid " + W.MaidX + ", wall " + W.WideHalf);
                Check(W.MaidStool(0) == 0 && Math.Abs(W.MaidStool(1) - W.RailClimb) < 1e-9 && W.NozzleY(0) > 0.6 * W.MaidTall && W.NozzleY(0) < 0.9 * W.MaidTall && W.MaidStool(1) + W.MaidTall < W.ChandelierFoot - 1,
                      "a maid holds her bottle up before her face; the second rail's stand on stools, under the chandeliers");
                Check(W.SprayPush > 2 && W.SprayDown > 0.3 && W.SprayIn > W.RobeThick / 2 + 0.23 + W.BodyHalf, "a puff blows in toward the rail's middle and reaches whoever hangs behind an empty place");
            });
            Test("King Rush final starts with both kings or exactly first plus twenty-five", () => {
                var r = new KingRushFinalRules(); r.Advance(1, 0, 0, 0); Check(!r.Started, "no kings");
                r.ArriveKing(0, 2); r.Advance(26.999, 1, 0, 0); Check(!r.Started && r.Progress(0) == 0, "not early");
                r.Advance(27, 1, 0, 0); Check(r.StartedAt == 27 && r.Progress(0) == 0, "exact timeout");
                var b = new KingRushFinalRules(); b.ArriveKing(0, 3); b.ArriveKing(1, 7); b.Advance(7, 0, 0, 0); Check(b.StartedAt == 7, "both"); });
            Test("King Rush final accumulates eight unblocked seconds without decay or double seats", () => {
                var r = new KingRushFinalRules(); r.ArriveKing(0, 0); r.ArriveKing(1, 0); r.Advance(0, 0, 0, 0);
                r.Advance(2, 1, 0, 0); Check(r.Progress(0) == .25, "two seconds");
                r.Advance(4, 3, 3, 0); Check(r.Progress(0) == .25 && r.Seated == 0 && r.Progress(1) == 0, "contested single seat");
                r.Advance(5, 0, 0, 0); r.Advance(6, 2, 0, 0); Check(r.Progress(1) == .125 && r.Progress(0) == .25, "takeover retains progress");
                r.Advance(12, 1, 0, 0); Check(r.Winner == 0, "eight total wins"); r.Advance(200, 2, 0, 1); Check(r.Winner == 0, "immutable result"); });
            Test("King Rush final doubles only time after 140 and resolves king falls atomically", () => {
                var r = new KingRushFinalRules(); r.ArriveKing(0, 0); r.ArriveKing(1, 0); r.Advance(139, 0, 0, 1);
                Check(!r.Ended, "early fall respawns"); r.Advance(141, 1, 0, 0); Check(Math.Abs(r.Progress(0) - .375) < 1e-8, "one normal plus one doubled second");
                r.Advance(141.1, 0, 0, 1); Check(r.Winner == 1, "white king falls");
                var b = new KingRushFinalRules(); b.ArriveKing(0, 0); b.ArriveKing(1, 0); b.Advance(140, 0, 0, 3); Check(b.Winner == -1, "simultaneous draw"); });
            Test("King Rush final timeout compares retained gauges and rejects invalid clocks", () => {
                var r = new KingRushFinalRules(); r.ArriveKing(0, 0); r.ArriveKing(1, 0); r.Advance(0, 0, 0, 0); r.Advance(1, 2, 0, 0);
                r.Advance(double.NaN, 1, 0, 0); r.Advance(.5, 1, 0, 0); r.Advance(double.PositiveInfinity, 1, 0, 0);
                Check(r.Progress(0) == 0, "invalid times ignored"); r.Advance(180, 0, 0, 0); Check(r.Winner == 1, "larger gauge");
                var b = new KingRushFinalRules(); b.ArriveKing(0, 0); b.ArriveKing(1, 0); b.Advance(180, 0, 0, 0); Check(b.Winner == -1, "timeout tie"); });
            Test("King Rush final collapse leaves thirty black cells then six then dais only", () => {
                int at50 = 0, at100 = 0, at140 = 0;
                for (int x = 0; x < 8; x++) for (int z = 0; z < 8; z++) { double drop = KingRushFinalRules.TileFallsAt(x, z); if (drop > 50) at50++; if (drop > 100) at100++; if (drop > 140) at140++; }
                Check(at50 == 34 && at100 == 10 && at140 == 4, "central four permanent cells are included"); });
            Test("King Rush last rally needs all four final promotions", () => {
                var g = new KingRushRules(); var r = new KingRushRallyRules(2);
                for (int i = 5; i < 8; i++) g.TryClaim(i, (ulong)i, i % 2);
                r.Advance(g, 4); Check(r.StartedAt < 0 && r.Claimed == 3, "three insufficient"); g.TryClaim(8, 8, 0); r.Advance(g, 5);
                Check(!r.Ready(14.999) && r.Release(15), "four then ten seconds"); });
            Test("King Rush rally waits for every slot and releases once after exactly ten seconds", () => {
                var g = new KingRushRules(); var r = new KingRushRallyRules(0);
                g.TryClaim(0, 1, 0); r.Advance(g, 20); Check(r.StartedAt < 0 && !r.Ready(500), "partial claims cannot start");
                g.TryClaim(1, 2, 1); r.Advance(g, 22); r.Advance(g, 25);
                Check(r.StartedAt == 22 && !r.Ready(31.999) && !r.Release(31.999), "ten full seconds");
                Check(r.Ready(32) && !r.Released && r.Release(32) && !r.Release(33), "gather before one-shot release");
                Check(!new KingRushRallyRules(0).Released, "round reset"); });
            Test("King Rush rally waves are independent and reject invalid clocks", () => {
                var g = new KingRushRules(); var r = new KingRushRallyRules(1);
                g.TryClaim(0, 1, 0); g.TryClaim(1, 2, 0); g.TryClaim(2, 1, 0); g.TryClaim(3, 2, 1);
                r.Advance(g, 20); Check(r.Claimed == 2 && r.StartedAt < 0, "second wave needs three");
                g.TryClaim(4, 3, 1); r.Advance(g, double.NaN); r.Advance(g, 19); Check(r.StartedAt < 0, "invalid and stale");
                r.Advance(g, 21); Check(r.Required == 3 && r.Ready(31) && !r.Ready(double.PositiveInfinity), "valid clock"); });
            Test("King Rush seesaw clamps angle, limits speed and uses exit hysteresis", () => {
                var r = new KingRushSeesawRules(new KingRushRules()); r.Advance(100, 90); Check(r.Angle == 0, "no early movement");
                r.Begin(0); r.Advance(1, 90); Check(r.Angle == 8 && !r.Access(0), "speed limit");
                r.Advance(2, 90); Check(r.Angle == 16 && r.Access(0) && !r.Access(1), "own side");
                r.Advance(3, 33.6); Check(Math.Abs(r.Angle - 14) < .001 && r.Access(0), "hysteresis");
                r.Advance(4, 24); Check(!r.Access(0), "closes below twelve");
                r.Advance(20, -100); Check(r.Angle == -25 && r.Access(1), "opposite clamp"); });
            Test("King Rush seesaw needs four unique exits and opens fallback after twenty", () => {
                var g = new KingRushRules(); var r = new KingRushSeesawRules(g); r.Begin(5);
                for (ulong i = 1; i <= 3; i++) Check(r.Cross(i, 0, 6), "first three");
                Check(!g.IsOpen(1, 0, 6) && !r.Cross(1, 0, 7) && r.Count(0) == 3, "duplicates");
                Check(r.Cross(4, 0, 8) && g.IsOpen(1, 0, 8) && !r.Bridges(27.99), "four completes");
                Check(r.Bridges(28) && g.IsOpen(1, 1, 28), "fallback"); });
            Test("King Rush seesaw overtime lowers threshold and deploys both bridges", () => {
                var r = new KingRushSeesawRules(new KingRushRules()); r.Begin(10); r.Advance(129, 26.4);
                Check(!r.Access(0), "eleven degrees initially closed"); r.Advance(130, 26.4); Check(r.Access(0), "ten degree overtime");
                r.Advance(159.9, 0); Check(!r.Bridges(159.9) && !r.Access(0), "overtime keeps hysteresis gap");
                r.Advance(160, 0); Check(r.Bridges(160) && r.Access(0) && r.Access(1), "time fallback");
                r.Advance(double.NaN, 90); Check(r.Angle == 0, "bad time ignored"); });
            Test("King Rush capture requires entry and reserves each body until release", () => {
                var g = new KingRushRules(); var r = new KingRushCaptureRules(g);
                Check(!r.Deposit(1, 1, 0, 0), "before mission"); r.Begin(10); r.Begin(20);
                Check(r.StartedAt == 10 && r.Deposit(1, 1, 0, 11), "begin once");
                Check(r.Planks(0) == 1 && r.ReleaseAt(1) == 14 && !r.Deposit(1, 1, 0, 15), "dedupe does not expire in pit");
                r.Release(1); Check(r.Deposit(1, 1, 0, 15) && r.Planks(0) == 2, "new capture after real respawn"); });
            Test("King Rush allies return after two seconds without scoring", () => {
                var r = new KingRushCaptureRules(new KingRushRules()); r.Begin(0);
                Check(r.Deposit(1, 0, 0, 1) && r.Planks(0) == 0 && r.Captures(0) == 0 && r.ReleaseAt(1) == 3, "ally");
                Check(!r.Deposit(0, 1, 0, 1) && !r.Deposit(2, 2, 0, 1) && !r.Deposit(2, 1, -1, 1) &&
                    !r.Deposit(2, 1, 0, double.NaN) && !r.Deposit(2, 1, 0, .5), "invalid input"); });
            Test("King Rush six captures finish bridge and fallback supplies missing planks", () => {
                var g = new KingRushRules(); var r = new KingRushCaptureRules(g); r.Begin(0);
                for (ulong id = 1; id <= 6; id++) Check(r.Deposit(id, 1, 0, id), "capture");
                Check(r.Planks(0) == 6 && g.IsOpen(0, 0, 6) && !g.IsOpen(0, 1, 25.99), "six opens own");
                Check(r.VisiblePlanks(1, 26) == 6 && r.Planks(1) == 0 && g.IsOpen(0, 1, 26), "fallback path without fake score");
                r.Deposit(7, 1, 0, 7); Check(r.Planks(0) == 6 && r.Captures(0) == 6, "cap"); });
            Test("King Rush overtime starts at 130s and catches up at exact timestamps", () => {
                var g = new KingRushRules(); var r = new KingRushCaptureRules(g); r.Advance(1000); Check(!r.Started, "no arrival no timer");
                r.Begin(20); r.Advance(149.99); Check(r.Planks(0) == 0, "not early"); r.Advance(150);
                Check(r.Planks(0) == 1 && r.Planks(1) == 1, "first auto plank"); r.Advance(400);
                Check(r.Planks(0) == 6 && r.Planks(1) == 6 && g.OpensAt(0, 0) == 200 && g.OpensAt(0, 1) == 200, "exact completion"); });
            Test("King Rush earned planks combine with overtime without replacing completion", () => {
                var g = new KingRushRules(); var r = new KingRushCaptureRules(g); r.Begin(0);
                for (ulong id = 1; id <= 5; id++) r.Deposit(id, 1, 0, 1);
                r.Advance(130); Check(g.OpensAt(0, 0) == 130 && g.OpensAt(0, 1) == 150 && r.Captures(0) == 5, "mixed completion");
                r.Advance(double.NaN); r.Advance(120); Check(r.Planks(1) == 1, "bad clock ignored"); });
            Test("King Rush gates open at own completion or first plus twenty", () => {
                var r = new KingRushRules(); Check(!r.IsOpen(0, 0, 59), "not yet");
                Check(r.Complete(0, 0, 60) && r.OpensAt(0, 0) == 60 && r.OpensAt(0, 1) == 80, "first team");
                Check(!r.Complete(0, 0, 90) && r.Complete(0, 1, 70) && r.OpensAt(0, 1) == 70, "own sooner");
                Check(!r.IsOpen(1, 0, 900) && !r.Complete(0, 1, double.NaN) && !r.Complete(3, 0, 1), "separate zones"); });
            Test("King Rush pads pause contest, reset departure, and never inherit another pawn's progress", () => {
                var c = new KingRushPadCharge(); c.Step(new ulong[] {1}, 1);
                Check(c.Step(new ulong[] {1,2}, 3) == 0 && c.Seconds == 1 && c.Contested, "contest pause");
                Check(c.Step(new ulong[] {1}, .5) == 1, "resume original"); c.Reset(); c.Step(new ulong[] {1}, 1);
                c.Step(new ulong[] {2,3}, .1); Check(c.Seconds == 0, "original left");
                Check(c.Step(new ulong[] {2}, 1) == 0 && c.Step(new ulong[] {2}, .5) == 2, "new full hold");
                c.Step(new ulong[0], .1); Check(c.Candidate == 0 && c.Seconds == 0, "empty reset"); });
            Test("King Rush limited promotion includes queen but never king", () => {
                var r = new KingRushRules(); Check(r.TryClaim(0, 1, 0) && !r.TryClaim(0, 2, 1) && !r.TryClaim(1, 1, 0), "exclusive and one per wave");
                Check(r.TryClaim(2, 1, 0) && !r.TryClaim(9, 3, 0) && !r.TryClaim(3, 0, 0), "later wave and invalid IDs");
                Check(KingRushPieces.CanPromote(KingRushPiece.Pawn, KingRushPiece.Queen) && !KingRushPieces.CanPromote(KingRushPiece.Pawn, KingRushPiece.King) &&
                    !KingRushPieces.CanPromote(KingRushPiece.King, KingRushPiece.Queen), "promotion types");
                Check(KingRushRules.PadPiece(5) == KingRushPiece.Queen && KingRushRules.PadPiece(0) == KingRushPiece.Knight, "visible schedule"); });
            Test("King Rush facts roundtrip atomically and stale snapshots cannot undo them", () => {
                var a = new KingRushRules(); a.Complete(0, 0, 60); a.TryClaim(0, 123, 1);
                var b = new KingRushRules(); Check(b.Apply(a.Encode()) && b.Encode() == a.Encode(), "roundtrip");
                string before = b.Encode(); Check(b.Apply(new KingRushRules().Encode()) && before == b.Encode(), "stale");
                foreach (var bad in new[] {"", "KR1|NaN|-1|-1|-1", "KR1|60|-1|-1|-1|1,5,0|0,999,1", "KR1|70|-1|-1|-1", "KR1|60|-1|-1|-1|1,123,1", "KR1|-2|-1|-1|-1"})
                    Check(!b.Apply(bad) && b.Encode() == before, "atomic reject: " + bad);
                var random = new Random(32); for (int i = 0; i < 300; i++) { var chars = new char[i]; for (int j = 0; j < i; j++) chars[j] = (char)random.Next(32, 127); b.Apply(new string(chars)); }
                Check(b.Encode() == before, "fuzz preserved"); });
            Test("Sword Fight is selectable and Queen remains planned", () => {
                Check(GameModes.SwordFight.Playable && GameModes.SwordFight.Scene == "SwordFight" && GameModes.Find("queenhill") == null, "scene routing"); });
            Test("Sword ring-out scores once per life and respawns on time", () => {
                var r = new SwordFightRules(); Check(r.RingOut(1, 0) && !r.RingOut(1, 0) && r.Black == 1, "duplicate score");
                r.Advance(2.99); Check(!r.TryRespawn(1), "early respawn"); r.Advance(.02);
                Check(r.TryRespawn(1) && !r.TryRespawn(1) && r.RingOut(1, 0) && r.Black == 2, "new life"); });
            Test("Sword score and timeout end the round without extra scores", () => {
                var r = new SwordFightRules(1); Check(!r.RingOut(0, 0) && !r.RingOut(2, 5), "bad victim");
                Check(r.RingOut(1, 1) && r.Finished && r.Winner == 0 && !r.RingOut(2, 1), "target");
                r = new SwordFightRules(20, 2); r.Advance(double.NaN); r.Advance(double.PositiveInfinity); r.Advance(2);
                Check(r.Finished && r.Winner == -1 && !r.RingOut(1, 0), "time tie"); });
            Test("Sword mode state roundtrips twelve pawns and isolates matches", () => {
                var s = new SwordFightState { Tick = 55, White = 3, Black = 7, Remaining = 123.5f };
                for (ulong i = 1; i <= 12; i++) s.Fighters.Add(new SwordFighterState { Id = i, Alive = true, Drawn = true, X = .3f, Y = .2f, Z = .4f, RW = 1, Flash = .1f });
                var b = SwordFightProtocol.Write(42, s);
                Check(b.Length == SwordFightProtocol.MaxBytes && SwordFightProtocol.Read(b, 42, out var p) && p.Fighters.Count == 12 && p.Fighters[0].Drawn && p.Fighters[0].X == .3f && p.Fighters[0].RW == 1 && p.Black == 7, "roundtrip");
                Check(!SwordFightProtocol.Read(b, 43, out _), "session isolation");
                for (int n = 0; n < b.Length; n++) Check(!SwordFightProtocol.Read(b.Take(n).ToArray(), 42, out _), "truncation"); });
            Test("Sword mode state rejects duplicate and nonfinite data without throwing", () => {
                var s = new SwordFightState(); s.Fighters.Add(new SwordFighterState { Id = 1, RW = 1 }); s.Fighters.Add(new SwordFighterState { Id = 1, RW = 1 });
                Check(!SwordFightProtocol.Read(SwordFightProtocol.Write(1, s), 1, out _), "duplicates");
                s.Fighters.Clear(); s.Remaining = float.NaN;
                Check(!SwordFightProtocol.Read(SwordFightProtocol.Write(1, s), 1, out _), "nan");
                var rng = new Random(9); for (int i = 0; i < 500; i++) { var bytes = new byte[i]; rng.NextBytes(bytes); SwordFightProtocol.Read(bytes, 1, out _); } });
            Test("Physical sword state rejects old magic, invalid rotation and remote offsets", () => {
                var s = new SwordFightState(); s.Fighters.Add(new SwordFighterState { Id = 1, Alive = true, RW = 1 });
                var b = SwordFightProtocol.Write(1, s); b[0] = 0x31;
                Check(!SwordFightProtocol.Read(b, 1, out _), "CFS1 accepted");
                b[0] = 0x32; Check(!SwordFightProtocol.Read(b, 1, out _), "CFS2 accepted");
                foreach (var f in new[] {
                    new SwordFighterState { Id = 1, RW = 0 },
                    new SwordFighterState { Id = 1, RW = float.NaN },
                    new SwordFighterState { Id = 1, RW = 1, X = 5 },
                    new SwordFighterState { Id = 1, RW = 1, Z = float.PositiveInfinity },
                    new SwordFighterState { Id = 1, RW = 1, Drawn = true, Alive = true, Classic = true },
                    new SwordFighterState { Id = 1, RW = 1, Drawn = true, Alive = false } }) {
                    s.Fighters[0] = f; Check(!SwordFightProtocol.Read(SwordFightProtocol.Write(1, s), 1, out _), "bad weapon accepted");
                } });
            Test("Both sword control styles survive absolute full-state updates", () => {
                var s = new SwordFightState();
                s.Fighters.Add(new SwordFighterState { Id = 1, Alive = true, Classic = true, RW = 1 });
                s.Fighters.Add(new SwordFighterState { Id = 2, Alive = true, Drawn = true, RW = 1 });
                var b = SwordFightProtocol.Write(1, s);
                Check(SwordFightProtocol.Read(b, 1, out var p) && p.Fighters[0].Classic && !p.Fighters[0].Drawn &&
                    !p.Fighters[1].Classic && p.Fighters[1].Drawn, "mixed styles");
                b[SwordFightProtocol.HeaderBytes + 8] = 9;
                Check(!SwordFightProtocol.Read(b, 1, out _), "unknown flag"); });
            Test("Two six-player parties stay on opposite teams", () => {
                var r = new TeamReservations(); Check(Reserve(r, 1, 6) && Reserve(r, 7, 6), "admission");
                Check(r.Used(0) == 6 && r.Used(1) == 6 && r.Find(1).Team != r.Find(7).Team, "split");
                Check(!Reserve(r, 13, 1), "overfill"); });
            Test("4+4+4 rejects third party although total free slots are four", () => {
                var r = new TeamReservations(); Reserve(r, 1, 4); Reserve(r, 5, 4);
                Check(!Reserve(r, 9, 4) && r.Count == 8, "party split"); });
            Test("3+3+2+2+1+1 fills exactly six per side", () => {
                var r = new TeamReservations(); int id = 1; foreach (int n in new[] {3,3,2,2,1,1}) { Check(Reserve(r,id,n), "no fit"); id += n; }
                r.Reconcile(new HashSet<ulong>(Ids(1,12)), 1); Check(r.Ready, "not ready"); });
            Test("Pawn Rush early start (R148): three or more a side, even sides, everyone arrived", () => {
                var r = new TeamReservations(); Reserve(r, 1, 3); Reserve(r, 4, 2);
                r.Reconcile(new HashSet<ulong>(Ids(1, 5)), 1); Check(!r.ReadyEarly, "3 v 2");
                Reserve(r, 6, 1); Check(!r.ReadyEarly, "the last one still connecting");
                r.Reconcile(new HashSet<ulong>(Ids(1, 6)), 2); Check(r.Used(0) == 3 && r.Used(1) == 3 && r.ReadyEarly && !r.Ready, "3 v 3");
                Reserve(r, 7, 1); r.Reconcile(new HashSet<ulong>(Ids(1, 7)), 3); Check(!r.ReadyEarly, "4 v 3");
                var two = new TeamReservations(); Reserve(two, 1, 2); Reserve(two, 3, 2); two.Reconcile(new HashSet<ulong>(Ids(1, 4)), 1);
                Check(!two.ReadyEarly, "2 v 2 is too few"); });
            Test("Reservations count members still connecting", () => {
                var r = new TeamReservations(); Reserve(r, 1, 6); Reserve(r, 7, 6);
                r.Reconcile(new HashSet<ulong> {1,7}, 1); Check(!r.Ready && !Reserve(r,13,1), "premature fill"); });
            Test("Retry is idempotent and cannot renew the lease", () => {
                var r = new TeamReservations(); Reserve(r,1,3); Check(Reserve(r,1,3,24) && r.Count == 3, "retry");
                r.Reconcile(new HashSet<ulong> {1},26); Check(r.Count == 0, "lease extended"); });
            Test("Partial join timeout releases whole party", () => {
                var r = new TeamReservations(); Reserve(r,1,4); var removed=r.Reconcile(new HashSet<ulong> {1,2,3},26);
                Check(removed.Count == 1 && r.Count == 0 && Reserve(r,8,6,27), "partial group retained"); });
            // R644 (user 11-14: "그 사람만 나가고, 나머지 파티원과 방은 그대로"): it used to release the whole party.
            Test("A member gone after its party was seated gives up only its own seat; a party with nobody left goes, bots and all", () => {
                var r=new TeamReservations(); Reserve(r,1,3); r.Reconcile(new HashSet<ulong>(Ids(1,3)),1);
                var removed=r.Reconcile(new HashSet<ulong> {1,2},2);
                Check(removed.Count==0&&r.Count==2&&r.Find(3)==null&&r.Find(1)!=null&&r.Find(2)!=null,"the mates lost their seats, or the one gone kept its own");
                // The leader gone: the others keep their seats under the same reservation.
                removed=r.Reconcile(new HashSet<ulong> {2},3);
                Check(removed.Count==0&&r.Count==1&&r.Find(2)!=null&&r.Groups[0].Leader==1,"the party did not outlast its leader");
                removed=r.Reconcile(new HashSet<ulong>(),4);
                Check(removed.Count==1&&r.Count==0,"an empty party kept a seat");
                var bots=new TeamReservations(); ulong lead=500;
                Check(bots.Reserve(lead,77,"t",new[] {lead,BotIdentity.Id(lead,0)},0,out _),"setup: a leader and its bot");
                bots.Reconcile(new HashSet<ulong> {lead},1); bots.Reconcile(new HashSet<ulong>(),2);
                Check(bots.Count==0,"a party's bot stayed without its people");
                var one=new TeamReservations(); Reserve(one,1,3); one.Reconcile(new HashSet<ulong>(Ids(1,3)),1);
                Check(one.RemoveMember(2)&&one.Count==2&&one.Find(2)==null&&!one.RemoveMember(9)&&one.RemoveMember(1)&&one.RemoveMember(3)&&one.Count==0,"RemoveMember"); });
            Test("R703: the round's flow rules pack into one number and back; a number that is not rules is the game as it was", () => {
                for (int relief=0; relief<3; relief++) for (int after=0; after<3; after++) for (int skills=0; skills<3; skills++) {
                    var r=new PawnRushRules{Relief=relief,After=after,Skills=skills}; var back=PawnRushRules.Decode(r.Encode());
                    Check(back.Relief==relief&&back.After==after&&back.EndingMap==0&&back.Skills==skills,"rules changed on the way: "+relief+after+skills); }
                Check(PawnRushRules.Decode(0).Encode()==0&&PawnRushRules.Decode(-5).Encode()==0&&PawnRushRules.Decode(3).Relief==0,"a number that is not rules");
                // R962: a room that says nothing (random matching, 0) relieves once one team has cleared; off is a choice.
                Check(PawnRushRules.ReliefFirst==0&&default(PawnRushRules).Relief==PawnRushRules.ReliefFirst&&PawnRushRules.Decode(0).Relief==PawnRushRules.ReliefFirst&&PawnRushRules.ReliefOff==1
                      &&PawnRushRules.Choices[0][PawnRushRules.ReliefFirst]=="한 팀이 깨면"&&PawnRushRules.Choices[0][PawnRushRules.ReliefOff]=="끔"&&PawnRushRules.Choices[0][PawnRushRules.ReliefBoth]=="두 팀이 깨면","relief's default is one team's clear");
                // R962, R963: the retired throne contest - bits 4 and 11 were its two settings; a number with them set reads
                // as the game without them, and no setting on the panel names it.
                Check(PawnRushRules.Decode(16).Encode()==0&&PawnRushRules.Decode(2048).Encode()==0&&PawnRushRules.Decode(16+2048+1+8).Encode()==1+8,"bits 4 and 11 are no rules");
                Check(!PawnRushRules.Settings.Contains("엔딩")&&!PawnRushRules.Settings.Contains("엔딩 시작")&&!PawnRushRules.Choices.Any(c=>c.Contains("왕좌 차지전")),"the throne contest on the panel");
                var picked=new PawnRushRules().With(0,PawnRushRules.ReliefBoth).With(1,PawnRushRules.AfterDelay);
                Check(picked.Relief==2&&picked.After==2&&picked.EndingMap==0&&picked.Of(0)==2&&picked.Of(1)==2&&picked.Of(2)==0,"With and Of");
                Check(PawnRushRules.Settings.Length==3&&PawnRushRules.Choices.Length==3&&PawnRushRules.Choices[0].Length==3&&PawnRushRules.Choices[1].Length==3&&PawnRushRules.MapSetting==2&&PawnRushRules.Choices[PawnRushRules.MapSetting].Length==PawnRushRules.MapLast+1,"the panel's names");
                Check(PawnRushRules.Ready(1,PawnRushRules.AfterGather)&&PawnRushRules.Ready(0,2)&&PawnRushRules.Ready(1,PawnRushRules.AfterDelay),"what is built so far");
                // JY-skill-lab (X-판17): the crown platform held 1.5 s, its own bit (not on main's room panel); and the hold's count.
                var held=PawnRushRules.Decode(new PawnRushRules{Relief=2,After=1,Skills=2,Hold=PawnRushRules.HoldOn}.Encode());
                Check(held.Hold==1&&held.Relief==2&&held.After==1&&held.Skills==2&&PawnRushRules.Decode(held.Encode()).Hold==1&&PawnRushRules.Decode(128).Hold==1&&PawnRushRules.Decode(127).Hold==0&&new PawnRushRules().Encode()==0,"the hold on the crown platform as a rule");
                int holder=PawnRushFinish.None; float time=0f;
                Check(PawnRushFinish.StepHold(ref holder,ref time,0,0.5f,1.5f)==PawnRushFinish.None&&PawnRushFinish.StepHold(ref holder,ref time,0,1f,1.5f)==PawnRushFinish.None&&PawnRushFinish.StepHold(ref holder,ref time,0,0.6f,1.5f)==0,"a team that holds 1.5 s wins");
                holder=PawnRushFinish.None; time=0f;
                Check(PawnRushFinish.StepHold(ref holder,ref time,1,0.1f,1.5f)==PawnRushFinish.None&&PawnRushFinish.StepHold(ref holder,ref time,1,1.4f,1.5f)==PawnRushFinish.None&&PawnRushFinish.StepHold(ref holder,ref time,PawnRushFinish.None,0.1f,1.5f)==PawnRushFinish.None&&time==0f
                      &&PawnRushFinish.StepHold(ref holder,ref time,1,0.1f,1.5f)==PawnRushFinish.None&&PawnRushFinish.StepHold(ref holder,ref time,0,2f,1.5f)==PawnRushFinish.None&&holder==0,"stepping off, or the other team taking it, starts the count again");
                Check(PawnRushRules.Decode(new PawnRushRules{Skills=PawnRushRules.SkillsChessMoves}.Encode()).Skills==1&&PawnRushRules.Decode(32).Skills==1&&PawnRushRules.Decode(64).Skills==PawnRushRules.SkillsTree&&PawnRushRules.Decode(96).Skills==0&&new PawnRushRules{Skills=PawnRushRules.SkillsTree}.Encode()==64&&new PawnRushRules{Skills=2,EndingMap=3}.Encode()==64,"the skill plan and the skill tree (JY-skill-lab)");
                Check(PawnRushRules.GateDelay==20,"the gate's delay"); });
            Test("R962: a match's size - what a party may pick, never fewer than its members; a room seats its size a side and is ready when both sides are full", () => {
                Check(MatchFormat.Sizes(false).SequenceEqual(new[]{3,4,5,6})&&MatchFormat.Sizes(true).SequenceEqual(new[]{1,2,3,4,5,6})&&MatchFormat.Default==3,"the sizes offered");
                Check(MatchFormat.Allowed(3,false)&&MatchFormat.Allowed(6,false)&&!MatchFormat.Allowed(2,false)&&!MatchFormat.Allowed(7,false)&&MatchFormat.Allowed(1,true)&&!MatchFormat.Allowed(0,true),"what may be picked");
                Check(MatchFormat.For("4",1,false)==4&&MatchFormat.For("",1,false)==3&&MatchFormat.For("x",2,false,6)==6&&MatchFormat.For("3",5,false)==5&&MatchFormat.For("1",1,false)==3&&MatchFormat.For("1",1,true)==1&&MatchFormat.For("2",9,true)==6&&MatchFormat.For("9",1,false)==3,"a party's size");
                Check(MatchFormat.Room("")==6&&MatchFormat.Room("2")==2&&MatchFormat.Room("0")==6&&MatchFormat.Room("7")==6&&MatchFormat.Room("-1")==6&&MatchFormat.Format(4)=="4","a room's size as it says it");
                // R1009: the lobby's mode screen - Pawn Rush offers 3 or 6 a side, Sword Fight plays 4 a side (never fewer than the party)
                Check(MatchFormat.Picks(GameModes.KingRush.Key,true).SequenceEqual(new[]{3,6})&&MatchFormat.Picks(GameModes.SwordFight.Key,false).SequenceEqual(new[]{4})&&MatchFormat.Picks("other",false).SequenceEqual(MatchFormat.Sizes(false)),"the sizes the mode screen offers");
                Check(MatchFormat.Fixed(GameModes.SwordFight.Key)==4&&MatchFormat.Fixed(GameModes.KingRush.Key)==0&&MatchFormat.Fit(4,2)==4&&MatchFormat.Fit(4,5)==5&&MatchFormat.Fit(3,9)==6&&MatchFormat.Allowed(MatchFormat.SwordFightSize,false),"a fixed size fitted to the party");
                // R1023: a room a player made keeps its size for a party of people bigger than a side (spectators' seats).
                Check(MatchFormat.RoomFit(3,5,0)==3&&MatchFormat.RoomFit(3,4,0)==3&&MatchFormat.RoomFit(1,6,0)==1&&MatchFormat.RoomFit(1,7,0)==2
                      &&MatchFormat.RoomFit(3,3,1)==4&&MatchFormat.RoomFit(3,6,1)==6&&MatchFormat.LeastRoom(5,0)==1&&MatchFormat.LeastRoom(3,1)==4
                      &&MatchFormat.SpectatorSeats==4,"a room's size, its spectators' seats not counted in it");
                var r=new TeamReservations{Size=2}; Check(r.Size==2&&new TeamReservations().Size==TeamReservations.TeamSize&&new TeamReservations{Size=0}.Size==1&&new TeamReservations{Size=9}.Size==6,"the room's seats a side");
                Reserve(r,1,2); Reserve(r,3,1); Check(r.Used(0)==2&&r.Used(1)==1&&!r.Ready,"two and one of two a side");
                Check(!r.Reserve(4,104,"t4",new ulong[]{4,5},0,out _)&&r.Count==3,"a party of two went into a room with one seat left");
                Check(!r.Seat(9,0,0)&&!r.Move(3,0),"a full side took one more");
                Reserve(r,6,1); Check(r.Count==4&&!r.Ready,"full, but not everyone has arrived");
                r.Reconcile(new HashSet<ulong>{1,2,3,6},1); Check(r.Ready,"four of four, all arrived: ready");
                var six=new TeamReservations(); Reserve(six,1,2); Reserve(six,3,1); Reserve(six,6,1); six.Reconcile(new HashSet<ulong>{1,2,3,6},1); Check(!six.Ready,"four in a room of twelve");
                var kept=new TeamReservations{Size=2}; kept.Restore(r.Groups); Check(kept.Count==4&&kept.Used(0)==2&&kept.Used(1)==2,"a new host takes the books at the room's size");
                var tight=new TeamReservations{Size=1}; tight.Restore(r.Groups); Check(tight.Used(0)<=1&&tight.Used(1)<=1,"a group that does not fit the size is dropped"); });
            // R1011 (gap D of the 12-05 matchmaking load simulation; the user: "D는 규칙을 안바꾸는 개선을 해주고"): a room found by
            // random matching moves whole parties across to seat one that fits neither side as it stands - never splitting
            // a party - and says the largest party it can still seat ("fit"). The user: "소드 파이트는 4대4 고정".
            Test("R1011: a random-matching room moves whole parties across to seat one that fits neither side; the largest party it seats; Sword Fight takes parties of up to four", () => {
                // [3,1,1] v [1,1,1,1,1] at six a side: one seat a side, and a party of two.
                TeamReservations Five(bool rebalance) { var t=new TeamReservations{Rebalance=rebalance}; Reserve(t,1,3); for (int id=4; id<=10; id++) Reserve(t,id,1); return t; }
                var fixedSides=Five(false); var moving=Five(true);
                Check(fixedSides.Used(0)==5&&fixedSides.Used(1)==5&&fixedSides.Find(1).Team==0&&fixedSides.Groups.Count(g=>g.Team==0)==3,"setup: [3,1,1] v [1,1,1,1,1]");
                Check(fixedSides.MostThatFits==1&&moving.MostThatFits==2,"the largest party it seats: "+fixedSides.MostThatFits+" / "+moving.MostThatFits);
                Check(!Reserve(fixedSides,11,2)&&fixedSides.Count==10,"a room that does not move parties took a party of two");
                var before=moving.Groups.ToDictionary(g=>g.Leader,g=>g.Team);
                Check(Reserve(moving,11,2)&&moving.Used(0)==6&&moving.Used(1)==6&&moving.Find(11).Team==moving.Find(12).Team,"the party of two did not sit down: "+moving.Used(0)+" v "+moving.Used(1));
                var moved=moving.Groups.Where(g=>before.ContainsKey(g.Leader)&&before[g.Leader]!=g.Team).ToList();
                Check(moved.Count==1&&moved[0].Members.Length==1&&moving.Find(1).Team==0,"one player of one, and nobody else, moves across: "+moved.Count);
                Check(moving.Groups.All(g=>g.Members.All(id=>moving.Find(id).Team==g.Team)),"a party was split");
                Check(moving.MostThatFits==0&&!Reserve(moving,13,1),"a full room seats nobody more");
                // The fewest parties move, then the fewest people: [2,2,1] v [3,1] and three more - the one of one goes over.
                var few=new TeamReservations{Rebalance=true}; Reserve(few,1,2); Reserve(few,3,3); Reserve(few,6,2); Reserve(few,8,1); Reserve(few,9,1);
                Check(few.Used(0)==5&&few.Used(1)==4&&few.Find(3).Team==1,"setup: [2,2,1] v [3,1]: "+few.Used(0)+" v "+few.Used(1));
                Check(Reserve(few,20,3)&&few.Used(0)==6&&few.Used(1)==6&&few.Find(20).Team==1&&few.Find(3).Team==1,"the party of three: "+few.Used(0)+" v "+few.Used(1));
                // Never more than both sides have, nor a move no party fits: [3,2] v [3,2] has two seats but no one player
                // to move, so it seats one more; nor with a side asked for (a room a player made puts bots where it is told).
                var shy=new TeamReservations{Rebalance=true}; Reserve(shy,1,3); Reserve(shy,4,3); Reserve(shy,7,2); Reserve(shy,9,2);
                Check(!Reserve(shy,20,3)&&!Reserve(shy,30,2)&&shy.Count==10&&shy.MostThatFits==1,"[3,2] v [3,2] took three or two, or says it fits "+shy.MostThatFits);
                ulong host=500; var bots=new TeamReservations{Rebalance=true}; Reserve(bots,1,5); Reserve(bots,6,5);
                Check(!bots.ReserveBots(host,new[]{BotIdentity.Id(host,0),BotIdentity.Id(host,1)},0,0,out _),"bots asked onto a side moved a party");
                // A new host takes the moved books as they are.
                var kept=new TeamReservations{Rebalance=true}; kept.Restore(moving.Groups); Check(kept.Used(0)==6&&kept.Used(1)==6&&kept.Count==12,"a new host lost a seat");
                // Sword Fight's random matching: four a side, no party bigger than that (방 생성 still seats it: Fit).
                Check(!MatchFormat.TooBig(GameModes.SwordFight.Key,4)&&MatchFormat.TooBig(GameModes.SwordFight.Key,5)&&MatchFormat.TooBig(GameModes.SwordFight.Key,6)
                      &&!MatchFormat.TooBig(GameModes.KingRush.Key,6)&&!MatchFormat.TooBig("other",6)&&MatchFormat.Fit(4,5)==5,"what Sword Fight's random matching takes");
                Check(string.Format(MatchFormat.FixedSizeMessage,MatchFormat.Fixed(GameModes.SwordFight.Key))=="소드 파이트 매칭은 4명까지인 파티만 할 수 있습니다.","the line a party too big reads"); });
            Test("JY-audience-hall: the ending map packs beside the other rules (bits 8-10) and pins the last slot alike in the round and the course table", () => {
                for (int map=0; map<=PawnRushRules.MapLast; map++) {
                    var r=new PawnRushRules{Relief=1,After=2,EndingMap=map}; var back=PawnRushRules.Decode(r.Encode());
                    Check(back.EndingMap==map&&back.Relief==1&&back.After==2,"map changed on the way: "+map); }
                Check(PawnRushRules.Decode(7*256).EndingMap==0&&PawnRushRules.Decode(5*256).EndingMap==0&&PawnRushRules.MapLast==0&&PawnRushRules.Choices[PawnRushRules.MapSetting].Length==1,"R1042: hall E is the only ending, any map number reads as it");
                Check(PawnRushRules.Decode(32+64+128).EndingMap==0,"the skill lab's bits 5-7 are not the map");
                var withMap=new PawnRushRules().With(PawnRushRules.MapSetting,2);
                Check(withMap.EndingMap==0&&withMap.Of(PawnRushRules.MapSetting)==0&&withMap.Relief==0&&withMap.After==0,"With and Of for the map (one choice)");
                Check(PawnRushRules.Decode(2048).EndingMap==0&&PawnRushRules.Decode(2048+3*256).EndingMap==0&&PawnRushRules.Decode(2048+1).Relief==1,"bit 11 (unused, once the retired throne contest's summons) is not the map");
                var options=new[] { new[] { 0, 1 }, new[] { 2 }, new[] { 3, 4, 5, 6 } };
                for (int seed=-20; seed<60; seed++) {
                    var drawn=PawnRushSections.Choose(seed,options);
                    var dflt=(int[])drawn.Clone(); PawnRushSections.PinEnding(dflt,options,PawnRushRules.MapDefault);
                    Check(dflt[2]==6&&dflt[0]==drawn[0]&&dflt[1]==drawn[1],"R1041: map 0 pins the slot's last option (hall E): seed "+seed);
                    for (int map=1; map<=4; map++) {
                        var pin=(int[])drawn.Clone(); PawnRushSections.PinEnding(pin,options,map);
                        Check(pin[2]==options[2][map-1]&&pin[0]==drawn[0]&&pin[1]==drawn[1],"map "+map+" pins only the last slot: seed "+seed); }
                    var past=(int[])drawn.Clone(); PawnRushSections.PinEnding(past,options,5);
                    if (seed==0) { var none=(int[])drawn.Clone(); PawnRushSections.PinEnding(none,new[] { options[0], options[1], new int[0] },0); Check(none[2]==drawn[2],"an empty ending slot is left alone"); }
                    Check(past[2]==drawn[2],"a map past the slot's options leaves the draw"); }
                var hallRows=new List<PawnRushCourseTable.Row> { new PawnRushCourseTable.Row(0,"S1","garden"), new PawnRushCourseTable.Row(0,"S2","yard"),
                    new PawnRushCourseTable.Row(5,"HA","hall A"), new PawnRushCourseTable.Row(5,"HB","hall B"),
                    new PawnRushCourseTable.Row(5,"HC","hall C"), new PawnRushCourseTable.Row(5,"HD","hall D") };
                var hallTable=PawnRushCourseTable.Parse(PawnRushCourseTable.Format(hallRows,"header"));
                for (int seed=0; seed<40; seed++)
                    for (int map=1; map<=4; map++)
                        Check(hallTable.PickNames(seed,map)[5]==hallTable.Names(5)[map-1]&&hallTable.PickNames(seed,map)[0]==hallTable.PickNames(seed)[0],"the course table pins the same hall: seed "+seed+" map "+map); });
            Test("JY-skill-lab: the skill loadout - the game's own is one old skill a piece, any skill sits in any slot, and it goes into a text and back", () => {
                var now=PawnRushLoadout.Preset(0);
                Check(now.system==PawnRushLoadout.One&&now.Plays(0)&&!now.Plays(1)&&!now.Plays(2)&&now.Plays(PawnRushLoadout.UltSlot)&&now.NormalSlots==1&&now.Skill(PieceKind.Pawn,0)==PawnRushSkillIds.TwoSteps&&now.Skill(PieceKind.Knight,0)==PawnRushSkillIds.TurnLeap&&now.Skill(PieceKind.Bishop,0)==PawnRushSkillIds.CrossRope&&now.Skill(PieceKind.Rook,0)==PawnRushSkillIds.ChainPull&&now.Skill(PieceKind.Queen,0)==PawnRushSkillIds.RingShove,"the skills as they are");
                Check(now.Skill(PieceKind.King,0)==0&&now.Skill(PieceKind.Pawn,1)==0&&now.SlotOf(PieceKind.Rook,PawnRushSkillIds.ChainPull)==0&&now.SlotOf(PieceKind.Rook,PawnRushSkillIds.Check)==-1&&now.Stage(PieceKind.Pawn)==1,"no slot for the king, one slot a piece, stage 1");
                var moves=PawnRushLoadout.Preset(1);
                Check(moves.Skill(PieceKind.Pawn,0)==PawnRushSkillIds.EnPassant&&moves.Skill(PieceKind.Queen,0)==PawnRushSkillIds.Check&&PawnRushLoadout.Preset(2).Skill(PieceKind.Pawn,0)==0,"plan 1-na, and the empty one");
                var bundle=PawnRushLoadout.Preset(3);
                Check(PawnRushLoadout.Presets>=5&&bundle.Skill(PieceKind.Pawn,0)==PawnRushSkillIds.TouchMove&&bundle.Skill(PieceKind.Knight,0)==PawnRushSkillIds.BackKick&&bundle.Skill(PieceKind.Bishop,0)==PawnRushSkillIds.Ghost&&bundle.Skill(PieceKind.Rook,0)==PawnRushSkillIds.BackPush&&bundle.Skill(PieceKind.Queen,0)==PawnRushSkillIds.TwoHares&&bundle.Skill(PieceKind.Pawn,1)==0&&PawnRushSkillIds.TouchMove==61&&PawnRushSkillIds.TwoHares==65&&!PawnRushSkillIds.Old(PawnRushSkillIds.Ghost)&&!PawnRushSkillIds.Castle(PawnRushSkillIds.BackPush),"the skill idea book's bundle A, and its numbers");
                var plan3=PawnRushLoadout.Preset(6);
                Check(plan3.Skill(PieceKind.Bishop,0)==PawnRushSkillIds.FlankShot&&plan3.Skill(PieceKind.Rook,0)==PawnRushSkillIds.CastleOver&&plan3.Skill(PieceKind.Queen,0)==PawnRushSkillIds.ScholarThrust&&plan3.Skill(PieceKind.King,0)==PawnRushSkillIds.KingStep
                      &&plan3.Raw(3,1)==PawnRushSkillIds.ChainBehind&&plan3.Raw(5,1)==PawnRushSkillIds.KingSummon&&plan3.Raw(0,1)==PawnRushSkillIds.ChaseAway&&plan3.Raw(1,1)==PawnRushSkillIds.Fork
                      &&plan3.Raw(2,1)==PawnRushSkillIds.Pin&&plan3.Raw(4,1)==PawnRushSkillIds.CheckSeries&&plan3.Raw(0,3)==PawnRushSkillIds.Promote&&plan3.Raw(5,3)==PawnRushSkillIds.KingMarch&&plan3.Raw(0,2)==0
                      &&!PawnRushSkillIds.Old(PawnRushSkillIds.FlankShot)&&!PawnRushSkillIds.Old(PawnRushSkillIds.CheckSeries)&&PawnRushSkillIds.Ultimate(PawnRushSkillIds.QueenSac)&&!PawnRushSkillIds.Ultimate(PawnRushSkillIds.KingRun)
                      &&PawnRushLoadout.Preset(7).Raw(0,2)==0&&PawnRushLoadout.Preset(7).Raw(0,3)==0,"the skill pool's plan 3: its basic, mid and ultimate rows in F, E and Q (the ultimates on a gauge)");
                // The sets (KITS 6.9): 1안-a one normal slot and Q, 2안-a a slot that grows into its endgame shape and Q, 3안-a = 8.
                var setOne=PawnRushLoadout.Preset(9); var setTwo=PawnRushLoadout.Preset(10);
                Check(PawnRushLoadout.SystemOf(9)==PawnRushLoadout.One&&PawnRushLoadout.SystemOf(10)==PawnRushLoadout.Grow&&PawnRushLoadout.SystemOf(8)==PawnRushLoadout.Many&&PawnRushLoadout.SystemOf(0)==0
                      &&setOne.Raw(1,0)==PawnRushSkillIds.LeapFork&&setOne.Raw(2,0)==PawnRushSkillIds.SnipeMid&&setOne.Raw(0,1)==0&&setOne.Raw(4,3)==PawnRushSkillIds.QueenDrop
                      &&setOne.Skill(PieceKind.Pawn,PawnRushLoadout.UltSlot)==PawnRushSkillIds.PassantBang&&setOne.Skill(PieceKind.Rook,0)==PawnRushSkillIds.WallMid,"the set 1안-a: one skill a piece and the ultimate, played with one slot a piece");
                setTwo.system=PawnRushLoadout.Grow;
                Check(setTwo.Skill(PieceKind.Pawn,0)==PawnRushSkillIds.SteeredSteps&&setTwo.Skill(PieceKind.Pawn,0,2)==PawnRushSkillIds.PassedPawn&&setTwo.Skill(PieceKind.King,0,2)==PawnRushSkillIds.KingEscort
                      &&setTwo.Skill(PieceKind.Pawn,1)==0&&setTwo.Skill(PieceKind.Pawn,PawnRushLoadout.UltSlot)==PawnRushSkillIds.PassantBang&&setTwo.Apply(PawnRushLoadout.OpStage+4,2)&&setTwo.Skill(PieceKind.Queen,0)==PawnRushSkillIds.SeriesQuick,"the set 2안-a: the middlegame shape, the endgame shape from stage 2 (a piece's own or the row's), the ultimate");
                Check(PawnRushSkillIds.BaseOf(PawnRushSkillIds.LeapFork)==PawnRushSkillIds.BentLeap&&PawnRushSkillIds.BaseOf(PawnRushSkillIds.SummonQuick)==PawnRushSkillIds.KingSummon&&PawnRushSkillIds.BaseOf(PawnRushSkillIds.Check)==PawnRushSkillIds.Check
                      &&PawnRushSkillIds.Old(PawnRushSkillIds.StepsMid)&&PawnRushSkillIds.Old(PawnRushSkillIds.SummonQuick)&&!PawnRushSkillIds.Old(PawnRushSkillIds.SnipeMid)&&PawnRushSkillIds.OldPiece(PawnRushSkillIds.SummonQuick)==PieceKind.King
                      &&setOne.SlotOf(PieceKind.Pawn,PawnRushSkillIds.SteeredSteps)==0&&setOne.SlotOf(PieceKind.Pawn,PawnRushSkillIds.StepsMid)==0&&PawnRushSkillIds.Snipe(PawnRushSkillIds.SnipeMid),"a set's variant runs on its skill's code, and is found by it");
                var kit2=PawnRushLoadout.Preset(8);
                Check(PawnRushLoadout.Slots==4&&PawnRushLoadout.UltSlot==3&&kit2.Raw(4,0)==PawnRushSkillIds.QueenGlide&&kit2.Raw(4,1)==PawnRushSkillIds.CheckSeries&&kit2.Raw(4,2)==PawnRushSkillIds.EightLines&&kit2.Raw(4,3)==PawnRushSkillIds.QueenDrop
                      &&kit2.Raw(3,0)==PawnRushSkillIds.ChainBehind&&kit2.Raw(3,1)==PawnRushSkillIds.WallCharge&&kit2.Raw(2,0)==PawnRushSkillIds.FlankShot&&kit2.Raw(2,1)==PawnRushSkillIds.SnipeHigh&&PawnRushSkillIds.Snipe(PawnRushSkillIds.SnipeHigh)&&PawnRushSkillIds.Snipe(PawnRushSkillIds.LongSnipe)&&!PawnRushSkillIds.Snipe(PawnRushSkillIds.FlankShot)&&kit2.Raw(0,3)==PawnRushSkillIds.PassantBang
                      &&kit2.Raw(0,2)==0&&kit2.Raw(1,2)==0&&kit2.Raw(5,2)==0&&kit2.Raw(5,1)==PawnRushSkillIds.KingSummon&&kit2.KingSlots
                      &&kit2.Raw(3,3)==PawnRushSkillIds.RankWall&&kit2.Raw(5,3)==PawnRushSkillIds.GeneralCall&&PawnRushSkillIds.Ultimate(PawnRushSkillIds.SeventhRank)&&!PawnRushSkillIds.Ultimate(PawnRushSkillIds.WallCharge)&&!PawnRushSkillIds.Ultimate(PawnRushSkillIds.SnipeHigh)
                      &&PawnRushSkillIds.HighCandidate(PawnRushSkillIds.SeventhRank)&&PawnRushSkillIds.HighCandidate(PawnRushSkillIds.Promote)&&!PawnRushSkillIds.HighCandidate(PawnRushSkillIds.QueenDrop)
                      &&PawnRushSkillIds.TeamUltimate(PawnRushSkillIds.PassantBang)&&PawnRushSkillIds.TeamUltimate(PawnRushSkillIds.GeneralCall)&&!PawnRushSkillIds.TeamUltimate(PawnRushSkillIds.KingMarch)&&PawnRushSkillIds.Ultimate(PawnRushSkillIds.KnightTour),"the kits' second version: each piece's own mix, the queen's third on R, the ultimates on Q");
                var three=PawnRushLoadout.Decode("3|81,88,93,43,12,94,85,82,95,83,0,96,0,89,97,72,84,98|1,1,1,1,1,1|0");
                Check(three.system==PawnRushLoadout.Many&&three.Raw(0,0)==PawnRushSkillIds.SteeredSteps&&three.Raw(0,1)==PawnRushSkillIds.ChaseAway&&three.Raw(0,2)==0&&three.Raw(0,3)==PawnRushSkillIds.Promote&&three.Raw(5,3)==PawnRushSkillIds.KingMarch&&three.Raw(4,1)==PawnRushSkillIds.CheckSeries,"a text from the three slots (F, E, Q): its Q slot is Q's still, R empty");
                var plan2=PawnRushLoadout.Preset(7);
                Check(plan2.Skill(PieceKind.Rook,0)==PawnRushSkillIds.BackRank&&plan2.Raw(3,1)==PawnRushSkillIds.FileCharge&&plan2.Raw(5,1)==PawnRushSkillIds.KingRun&&plan2.Raw(2,0)==PawnRushSkillIds.Fianchetto,"the skill pool's plan 2: the first skills, and what each grows into in the second slots");
                plan2.system=PawnRushLoadout.Grow;
                Check(plan2.Skill(PieceKind.Rook,0)==PawnRushSkillIds.BackRank&&plan2.Skill(PieceKind.Rook,1)==0&&plan2.Apply(PawnRushLoadout.OpStage+3,2)&&plan2.Skill(PieceKind.Rook,0)==PawnRushSkillIds.FileCharge
                      &&plan2.SlotOf(PieceKind.Rook,PawnRushSkillIds.FileCharge)==0&&plan2.Skill(PieceKind.Queen,0)==PawnRushSkillIds.Check,"the growing system: from stage 2 a row plays what its second slot holds, the others stay at stage 1");
                plan2.Set(4,1,0); plan2.Apply(PawnRushLoadout.OpStage+4,3);
                Check(plan2.Skill(PieceKind.Queen,0)==PawnRushSkillIds.Check,"the growing system: an empty second slot leaves the first skill at every stage");
                var plan1=PawnRushLoadout.Preset(5);
                Check(PawnRushLoadout.Presets==18&&plan1.Skill(PieceKind.Pawn,0)==PawnRushSkillIds.SteeredSteps&&plan1.Skill(PieceKind.Knight,0)==PawnRushSkillIds.BentLeap&&plan1.Skill(PieceKind.Bishop,0)==PawnRushSkillIds.LongSnipe&&plan1.Skill(PieceKind.Queen,0)==PawnRushSkillIds.Check
                      &&plan1.Skill(PieceKind.Rook,0)==PawnRushSkillIds.ChainBehind&&plan1.Skill(PieceKind.King,0)==PawnRushSkillIds.KingSummon&&plan1.KingSlots
                      &&PawnRushSkillIds.Old(PawnRushSkillIds.SteeredSteps)&&PawnRushSkillIds.OldPiece(PawnRushSkillIds.SteeredSteps)==PieceKind.Pawn&&!PawnRushSkillIds.Old(PawnRushSkillIds.LongSnipe)
                      &&PawnRushSkillIds.OldPiece(PawnRushSkillIds.ChainBehind)==PieceKind.Rook&&PawnRushSkillIds.OldPiece(PawnRushSkillIds.KingSummon)==PieceKind.King,"the skill pool's plan 1: the pawn's steps, the rook's chain and the king's call run on the old ones' code, the snipe is a new skill");
                var setB=PawnRushLoadout.Preset(11);
                Check(PawnRushLoadout.SystemOf(11)==PawnRushLoadout.Many&&setB.Raw(4,0)==PawnRushSkillIds.SeriesB&&setB.Raw(4,1)==PawnRushSkillIds.EightB&&setB.Raw(4,2)==0&&setB.Raw(1,PawnRushLoadout.UltSlot)==PawnRushSkillIds.Nightmare&&PawnRushSkillIds.TeamUltimate(PawnRushSkillIds.KingWalk)&&PawnRushSkillIds.Driven(PawnRushSkillIds.PromotionRun)&&!PawnRushSkillIds.Driven(PawnRushSkillIds.FamilyFork)&&PawnRushSkillIds.BaseOf(PawnRushSkillIds.SeriesB)==PawnRushSkillIds.CheckSeries&&PawnRushSkillIds.BaseOf(PawnRushSkillIds.EightB)==PawnRushSkillIds.EightLines,"the set 3안-b: the queen's two (series of checks, eight lines; no third), the six driven ultimates on Q");
                // The set 4판's bundle 가 (ROUND1, 11-26): the two slots a piece of the game (the user: "각 캐릭터당 스킬 슬롯은
                // 2개고"), any grades in them, no ultimate and no king.
                var setFour=PawnRushLoadout.Preset(13);
                int setFourThirds=0;
                for(int row=0;row<PawnRushLoadout.Rows;row++)for(int k=2;k<PawnRushLoadout.Slots;k++)if(setFour.Raw(row,k)!=0)setFourThirds++;
                Check(setFourThirds==0&&PawnRushSkillIds.Grade4(PawnRushSkillIds.Trip4)==1&&PawnRushSkillIds.Grade4(PawnRushSkillIds.ForkBonk)==2
                      &&PawnRushSkillIds.Grade4(PawnRushSkillIds.Insolent)==3&&PawnRushSkillIds.Grade4(PawnRushSkillIds.QueensGambit)==3&&PawnRushSkillIds.Grade4(PawnRushSkillIds.CheckChain)==0,
                      "the set 4판: the two slots a piece the game has (nothing in R or Q), and every skill's grade (16 basic, 11 mid, 8 high)");
                int[] gradeCount=new int[4];
                for(int id=PawnRushSkillIds.Trip4;id<=PawnRushSkillIds.QueensGambit;id++)gradeCount[PawnRushSkillIds.Grade4(id)]++;
                Check(gradeCount[0]==0&&gradeCount[1]==16&&gradeCount[2]==11&&gradeCount[3]==8,"the set 4판's grades as ROUND1 4장 gives them");
                Check(PawnRushLoadout.SystemOf(13)==PawnRushLoadout.Many&&setFour.Raw(0,0)==PawnRushSkillIds.Trip4&&setFour.Raw(0,1)==PawnRushSkillIds.Brick&&setFour.Raw(0,2)==0
                      &&setFour.Raw(1,1)==PawnRushSkillIds.BackKick4&&setFour.Raw(4,1)==PawnRushSkillIds.Insolent&&setFour.Raw(5,0)==0&&setFour.Raw(4,PawnRushLoadout.UltSlot)==0
                      &&PawnRushSkillIds.SetFour(PawnRushSkillIds.Trip4)&&PawnRushSkillIds.SetFour(PawnRushSkillIds.QueensGambit)&&!PawnRushSkillIds.SetFour(PawnRushSkillIds.CheckChain)
                      &&!PawnRushSkillIds.SetFour(PawnRushSkillIds.BackKick),"the set 4판's first bundle: two a piece, no Q, no king; its numbers are its own");
                var setFourB=PawnRushLoadout.Preset(14);
                int setFourBThirds=0;
                for(int row=0;row<PawnRushLoadout.Rows;row++)for(int k=2;k<PawnRushLoadout.Slots;k++)if(setFourB.Raw(row,k)!=0)setFourBThirds++;
                Check(PawnRushLoadout.SystemOf(14)==PawnRushLoadout.Many&&setFourBThirds==0&&setFourB.Raw(0,0)==PawnRushSkillIds.PoisonPawn&&setFourB.Raw(0,1)==PawnRushSkillIds.PawnStorm
                      &&setFourB.Raw(4,0)==PawnRushSkillIds.ScholarMate&&setFourB.Raw(4,1)==PawnRushSkillIds.QueenSac4&&setFourB.Raw(5,0)==0
                      &&PawnRushSkillIds.Grade4(setFourB.Raw(4,0))==1&&PawnRushSkillIds.Grade4(setFourB.Raw(4,1))==3,"the set 4판's second bundle: two a piece (the queen a 초급 and a 상급), no Q, no king");
                var setFourC=PawnRushLoadout.Preset(15);
                int setFourCThirds=0;
                for(int row=0;row<PawnRushLoadout.Rows;row++)for(int k=2;k<PawnRushLoadout.Slots;k++)if(setFourC.Raw(row,k)!=0)setFourCThirds++;
                Check(PawnRushLoadout.SystemOf(15)==PawnRushLoadout.Many&&setFourCThirds==0&&setFourC.Raw(0,0)==PawnRushSkillIds.PromoCountdown&&setFourC.Raw(0,1)==PawnRushSkillIds.Pit
                      &&setFourC.Raw(3,0)==PawnRushSkillIds.RookDive&&setFourC.Raw(3,1)==PawnRushSkillIds.Timber&&setFourC.Raw(4,1)==PawnRushSkillIds.ThroneDrop&&setFourC.Raw(5,0)==0
                      &&PawnRushLoadout.Decode(setFourC.Encode()).Same(setFourC),"the set 4판's third bundle: two a piece (the rook's dive and falling tower side by side), no Q, no king");
                var setFourJY=PawnRushLoadout.Preset(16);
                Check(PawnRushLoadout.SystemOf(16)==PawnRushLoadout.Many&&setFourJY.Raw(0,0)==PawnRushSkillIds.StepsDiag&&setFourJY.Raw(0,1)==PawnRushSkillIds.RopePassant
                      &&setFourJY.Raw(1,0)==PawnRushSkillIds.JumpStomp&&setFourJY.Raw(2,1)==PawnRushSkillIds.PinBeam&&setFourJY.Raw(3,1)==PawnRushSkillIds.WallBuild&&setFourJY.Raw(4,0)==PawnRushSkillIds.CrownToss
                      &&PawnRushSkillIds.SetFour(PawnRushSkillIds.WallBuild)&&PawnRushSkillIds.SetFourJY(PawnRushSkillIds.StepsDiag)&&!PawnRushSkillIds.SetFourJY(PawnRushSkillIds.QueensGambit)
                      &&PawnRushSkillIds.Grade4(PawnRushSkillIds.StepsDiag)==1&&PawnRushSkillIds.Grade4(PawnRushSkillIds.PinBeam)==2&&PawnRushSkillIds.Grade4(PawnRushSkillIds.WallBuild)==3
                      &&PawnRushLoadout.Decode(setFourJY.Encode()).Same(setFourJY),"the user's own ten (JY): two a piece, the queen as in 가, their grades");
                // The set 3판 (KITS 6.12, 11-23; 6.13, 11-24): the user's own skills, two a piece (the pawn's and the knight's
                // basics on E: the two steps, the back kick), the bishop's swords and two basics to pick one from, no ultimate
                // (every Q empty) and no king.
                var setThree=PawnRushLoadout.Preset(12);
                bool noUlt=true; for(int row=0;row<PawnRushLoadout.Rows;row++) if(setThree.Raw(row,PawnRushLoadout.UltSlot)!=0) noUlt=false;
                Check(PawnRushLoadout.SystemOf(12)==PawnRushLoadout.Many&&noUlt&&setThree.Raw(0,0)==PawnRushSkillIds.Bolas&&setThree.Raw(0,1)==PawnRushSkillIds.TwoSteps&&setThree.Raw(1,0)==PawnRushSkillIds.HighStomp&&setThree.Raw(1,1)==PawnRushSkillIds.BackKick
                      &&setThree.Raw(2,0)==PawnRushSkillIds.HolySwords&&setThree.Raw(2,1)==PawnRushSkillIds.StoneThrow&&setThree.Raw(2,2)==PawnRushSkillIds.HolyWater
                      &&setThree.Raw(3,0)==PawnRushSkillIds.RollShort&&setThree.Raw(3,1)==PawnRushSkillIds.TowerTrap&&setThree.Raw(4,0)==PawnRushSkillIds.QueenStar&&setThree.Raw(4,1)==PawnRushSkillIds.CheckChain
                      &&!setThree.KingSlots&&PawnRushSkillIds.SetThree(PawnRushSkillIds.Bolas)&&PawnRushSkillIds.SetThree(PawnRushSkillIds.CheckChain)&&!PawnRushSkillIds.SetThree(PawnRushSkillIds.EightB)
                      &&!PawnRushSkillIds.Ultimate(PawnRushSkillIds.RollShort)&&!PawnRushSkillIds.Old(PawnRushSkillIds.Bolas)&&PawnRushSkillIds.BaseOf(PawnRushSkillIds.QueenStar)==PawnRushSkillIds.QueenStar
                      &&PawnRushLoadout.Decode(setThree.Encode()).Same(setThree),"the set 3판: two skills a piece (the bishop's three), no ultimate and no king; it goes into a text and back");
                var basics=PawnRushLoadout.Preset(4);
                Check(basics.Skill(PieceKind.Pawn,0)==PawnRushSkillIds.TwoSteps&&basics.Skill(PieceKind.Knight,0)==PawnRushSkillIds.BentLeap&&basics.Skill(PieceKind.Bishop,0)==PawnRushSkillIds.Fianchetto&&basics.Skill(PieceKind.Rook,0)==PawnRushSkillIds.Castling&&basics.Skill(PieceKind.Queen,0)==PawnRushSkillIds.Check&&basics.Skill(PieceKind.King,0)==PawnRushSkillIds.KingStep&&basics.Skill(PieceKind.Pawn,1)==0&&PawnRushSkillIds.BentLeap==43&&PawnRushSkillIds.Fianchetto==71&&PawnRushSkillIds.KingStep==72&&!PawnRushSkillIds.Old(PawnRushSkillIds.BentLeap)&&!PawnRushSkillIds.Castle(PawnRushSkillIds.KingStep),"the kits' basic row: each piece's opening play, and its numbers");
                Check(PawnRushLoadout.Rows==6&&PawnRushLoadout.Row(PieceKind.King)==5&&PawnRushLoadout.Row(PieceKind.Queen)==4&&PawnRushLoadout.OpStage==24&&PawnRushLoadout.OpSystem==30&&PawnRushLoadout.OpHostOnly==32,"six rows, the king's the last; the numbers of a change");
                Check(!now.KingSlots&&!moves.KingSlots&&!bundle.KingSlots&&basics.KingSlots,"the king's row is empty but in the basic row: empty, he plays his call as he always did");
                var kingSecond=new PawnRushLoadout(); kingSecond.Set(5,1,PawnRushSkillIds.KingStep);
                Check(!kingSecond.KingSlots&&kingSecond.Skill(PieceKind.King,1)==0&&kingSecond.Raw(5,1)==PawnRushSkillIds.KingStep,"a skill in the king's second slot is not played with one slot a piece");
                kingSecond.system=PawnRushLoadout.Many; Check(kingSecond.KingSlots&&kingSecond.SlotOf(PieceKind.King,PawnRushSkillIds.KingStep)==1,"with several slots it is, and he plays his slots");
                for (int id=1; id<=5; id++) Check(PawnRushSkillIds.Old(id)&&now.Skill(PawnRushSkillIds.OldPiece(id),0)==id,"an old skill's own piece: "+id);
                Check(!PawnRushSkillIds.Old(0)&&!PawnRushSkillIds.Old(PawnRushSkillIds.EnPassant),"the new skills are not old");
                Check(PawnRushSkillIds.Castle(PawnRushSkillIds.Castling)&&PawnRushSkillIds.Castle(PawnRushSkillIds.CastleSwap)&&!PawnRushSkillIds.Castle(PawnRushSkillIds.Ward)&&!PawnRushSkillIds.Old(PawnRushSkillIds.Squeeze)&&PawnRushSkillIds.Ward==44&&PawnRushSkillIds.Squeeze==49,"Queen of the Hill's six: their numbers, and the two castlings");
                var mine=new PawnRushLoadout{system=PawnRushLoadout.Many,slotCount=3};
                mine.Set(0,0,PawnRushSkillIds.ChainPull); mine.Set(0,2,PawnRushSkillIds.Check); mine.Set(4,1,PawnRushSkillIds.TwoSteps); mine.Set(9,0,7); mine.Set(0,5,7); mine.SetStage(3,9);
                Check(mine.SlotCount==4&&mine.Skill(PieceKind.Pawn,0)==PawnRushSkillIds.ChainPull&&mine.Skill(PieceKind.Pawn,2)==PawnRushSkillIds.Check&&mine.Skill(PieceKind.Queen,1)==PawnRushSkillIds.TwoSteps&&mine.SlotOf(PieceKind.Pawn,PawnRushSkillIds.Check)==2,"any skill in any slot");
                var back=PawnRushLoadout.Decode(mine.Encode());
                Check(back.Same(mine)&&back.system==PawnRushLoadout.Many&&back.Skill(PieceKind.Pawn,2)==PawnRushSkillIds.Check&&back.stages[3]==3,"into a text and back");
                mine.system=PawnRushLoadout.One;
                Check(mine.Skill(PieceKind.Pawn,2)==0&&mine.Raw(0,2)==PawnRushSkillIds.Check&&mine.SlotOf(PieceKind.Pawn,PawnRushSkillIds.Check)==-1,"one slot a piece plays the first only (the others are kept)");
                mine.system=PawnRushLoadout.Grow; mine.SetStage(0,2);
                Check(mine.Stage(PieceKind.Pawn)==2&&mine.Stage(PieceKind.Rook)==3&&mine.Stage(PieceKind.King)==1&&PawnRushLoadout.Decode(mine.Encode()).Stage(PieceKind.Pawn)==2,"the growing system's stages");
                mine.system=PawnRushLoadout.Many; Check(mine.Stage(PieceKind.Pawn)==1,"stages only with the growing system");
                foreach (var junk in new[]{null,"","1","9|0|1","1|1,2|1,1,1,1,1","1|a,0,0,0,0,0,0,0,0,0,0,0,0,0,0|1,1,1,1,1","1|999,0,0,0,0,0,0,0,0,0,0,0,0,0,0|1,1,1,1,1"})
                    Check(PawnRushLoadout.Decode(junk).Same(now),"a text that is not a loadout is the game as it is: "+junk);
                var copy=new PawnRushLoadout(); copy.CopyFrom(back); Check(copy.Same(back)&&!copy.Same(now)&&!copy.Same(null),"CopyFrom and Same");
                // A change as two numbers (what a client asks of the host), and the manager's lock.
                var room=PawnRushLoadout.Preset(0);
                Check(room.Apply(PawnRushLoadout.OpSystem,PawnRushLoadout.Many)&&!room.Apply(PawnRushLoadout.OpSystem,PawnRushLoadout.Many)&&!room.Apply(PawnRushLoadout.OpSystem,7)&&room.system==PawnRushLoadout.Many,"the system");
                Check(room.Apply(1,PawnRushSkillIds.Check)&&room.Skill(PieceKind.Pawn,1)==PawnRushSkillIds.Check&&!room.Apply(1,PawnRushSkillIds.Check)&&room.Apply(18,PawnRushSkillIds.Fork)&&room.Skill(PieceKind.Queen,2)==0&&room.Apply(PawnRushLoadout.OpSlots,3)&&room.Skill(PieceKind.Queen,2)==PawnRushSkillIds.Fork&&!room.Apply(3,999)&&!room.Apply(-1,1)&&!room.Apply(99,1),"a slot");
                Check(room.Apply(PawnRushLoadout.OpStage+3,2)&&room.stages[3]==2&&!room.Apply(PawnRushLoadout.OpStage+3,2)&&room.Apply(PawnRushLoadout.OpStage,9)&&room.stages[0]==3,"a stage");
                Check(room.Apply(PawnRushLoadout.OpPreset,1)&&room.Skill(PieceKind.Pawn,0)==PawnRushSkillIds.EnPassant&&room.Skill(PieceKind.Pawn,1)==0&&room.system==PawnRushLoadout.Many&&room.stages[3]==2&&!room.Apply(PawnRushLoadout.OpPreset,1)&&!room.Apply(PawnRushLoadout.OpPreset,PawnRushLoadout.Presets),"a loadout that comes with the game fills the slots only");
                Check(room.Apply(PawnRushLoadout.OpPreset,3)&&room.Skill(PieceKind.Queen,0)==PawnRushSkillIds.TwoHares&&room.Skill(PieceKind.Pawn,0)==PawnRushSkillIds.TouchMove&&!room.Apply(PawnRushLoadout.OpPreset,3)&&!room.Apply(PawnRushLoadout.OpPreset,-1),"bundle A as a change");
                Check(room.Apply(PawnRushLoadout.OpPreset,4)&&room.Skill(PieceKind.King,0)==PawnRushSkillIds.KingStep&&room.Skill(PieceKind.Bishop,0)==PawnRushSkillIds.Fianchetto&&room.KingSlots&&!room.Apply(PawnRushLoadout.OpPreset,4)&&!room.Apply(PawnRushLoadout.OpPreset,PawnRushLoadout.Presets)&&room.Apply(PawnRushLoadout.OpPreset,3)&&!room.KingSlots&&room.Apply(20,PawnRushSkillIds.KingStep)&&room.Skill(PieceKind.King,0)==PawnRushSkillIds.KingStep&&room.Apply(20,0),"the basic row as a change (the king's row filled, emptied again by another loadout), no loadout past the last, and the king's first slot is change 20");
                Check(room.Allows(0,false)&&room.Allows(PawnRushLoadout.OpSystem,false)&&!room.Allows(PawnRushLoadout.OpHostOnly,false)&&room.Allows(PawnRushLoadout.OpHostOnly,true),"open: anyone changes it, the manager alone locks it");
                Check(room.Apply(PawnRushLoadout.OpHostOnly,1)&&room.hostOnly&&!room.Apply(PawnRushLoadout.OpHostOnly,1)&&!room.Allows(0,false)&&!room.Allows(PawnRushLoadout.OpPreset,false)&&room.Allows(0,true)&&room.Allows(PawnRushLoadout.OpHostOnly,true),"locked: the manager's alone");
                var kept=PawnRushLoadout.Decode(room.Encode()); Check(kept.hostOnly&&kept.Same(room)&&!PawnRushLoadout.Decode("1|1,0,0,2,0,0,3,0,0,4,0,0,5,0,0|1,1,1,1,1").hostOnly&&PawnRushLoadout.Decode("1|1,0,0,2,0,0,3,0,0,4,0,0,5,0,0|1,1,1,1,1").Same(now),"the lock in the text; a text from before it reads as open");
                var held=new PawnRushLoadout(); held.CopyFrom(room); Check(held.hostOnly&&held.Apply(PawnRushLoadout.OpHostOnly,0)&&!held.hostOnly&&room.hostOnly,"the lock is copied, and opened again");
                // 2026-11-27: the skill test's options (the ultimate, the cooldowns, the unlock cheat - the unlock timing since R965).
                var opts=PawnRushLoadout.Preset(0);
                Check(opts.ultOn&&opts.cooldownStep==0&&opts.unlockTiming==PawnRushLoadout.UnlockAtOnce&&opts.CooldownFactor==1f&&opts.GamesToOpen(PieceKind.Rook,0)==0&&opts.GamesToOpen(PieceKind.Pawn,2)==0&&opts.GamesToOpen(PieceKind.Rook,PawnRushLoadout.UltSlot)==0&&opts.Plays(PawnRushLoadout.UltSlot),"the options start as the game is: the ultimate on, the cooldowns as they are, every slot open");
                Check(opts.Apply(PawnRushLoadout.OpUlt,0)&&!opts.ultOn&&!opts.Plays(PawnRushLoadout.UltSlot)&&!opts.Apply(PawnRushLoadout.OpUlt,0)&&opts.Apply(PawnRushLoadout.OpUlt,1)&&opts.Plays(PawnRushLoadout.UltSlot),"the ultimate off and on");
                Check(opts.Apply(PawnRushLoadout.OpCooldown,1)&&opts.CooldownFactor==0.5f&&opts.Apply(PawnRushLoadout.OpCooldown,2)&&opts.CooldownFactor==0.25f&&opts.Apply(PawnRushLoadout.OpCooldown,3)&&opts.CooldownFactor==0f&&!opts.Apply(PawnRushLoadout.OpCooldown,4)&&!opts.Apply(PawnRushLoadout.OpCooldown,3),"the cooldowns: half, a quarter, none");
                Check(opts.Apply(PawnRushLoadout.OpUnlock,PawnRushLoadout.UnlockGames)&&opts.GamesToOpen(PieceKind.Knight,0)==1&&opts.GamesToOpen(PieceKind.Knight,1)==2&&opts.GamesToOpen(PieceKind.Knight,2)==2&&opts.GamesToOpen(PieceKind.Pawn,0)==1
                      &&opts.GamesToOpen(PieceKind.Knight,PawnRushLoadout.UltSlot)==0&&!opts.Apply(PawnRushLoadout.OpUnlock,3)&&!opts.Apply(PawnRushLoadout.OpUnlock,PawnRushLoadout.UnlockGames),"R965: the unlock timing - F after the opening mini-game, E and R after the middle one");
                Check(opts.gaugeCheat&&opts.Apply(PawnRushLoadout.OpGauge,0)&&!opts.gaugeCheat&&!opts.Apply(PawnRushLoadout.OpGauge,0)&&PawnRushLoadout.OpGauge==39&&!PawnRushLoadout.SlotOp(PawnRushLoadout.OpGauge),"the gauge cheat: on at first, off");
                var optsBack=PawnRushLoadout.Decode(opts.Encode());
                Check(optsBack.Same(opts)&&optsBack.cooldownStep==3&&optsBack.unlockTiming==PawnRushLoadout.UnlockGames&&optsBack.ultOn&&!optsBack.gaugeCheat,"the options in the text and back");
                var nine=PawnRushLoadout.Decode("3|"+string.Join(",",new int[24])+"|1,1,1,1,1,1|0|2|1|0|2|2");
                Check(nine.system==PawnRushLoadout.Many&&!nine.ultOn&&nine.cooldownStep==2&&nine.unlockTiming==PawnRushLoadout.UnlockPawnThree&&nine.gaugeCheat,"a text from before the gauge cheat keeps its options, the cheat on");
                Check(PawnRushLoadout.Decode("3|"+string.Join(",",new int[24])+"|1,1,1,1,1,1|0|2|1|0|2|7").unlockTiming==PawnRushLoadout.UnlockAtOnce,"an unlock cheat's bits from before R965 read as open at once");
                var six=PawnRushLoadout.Decode("3|"+string.Join(",",new int[24])+"|1,1,1,1,1,1|0|2|1");
                Check(six.system==PawnRushLoadout.Many&&six.ultOn&&six.cooldownStep==0&&six.unlockTiming==PawnRushLoadout.UnlockAtOnce&&six.slotCount==2&&six.gaugeCheat,"a text from before the options reads as the game is");
                var ownSlots=new PawnRushLoadout(); ownSlots.Set(0,0,PawnRushSkillIds.Trip4); ownSlots.CopyRulesFrom(opts);
                Check(ownSlots.Raw(0,0)==PawnRushSkillIds.Trip4&&ownSlots.cooldownStep==3&&ownSlots.unlockTiming==PawnRushLoadout.UnlockGames&&!ownSlots.gaugeCheat&&!ownSlots.Same(opts),"the room's rules copied over other slots");
                var slotsOnly=new PawnRushLoadout(); slotsOnly.CopyFrom(opts); slotsOnly.CopySlotsFrom(ownSlots);
                Check(slotsOnly.Raw(0,0)==PawnRushSkillIds.Trip4&&slotsOnly.cooldownStep==3,"the slots alone copied");
                Check(PawnRushLoadout.SlotOp(0)&&PawnRushLoadout.SlotOp(23)&&!PawnRushLoadout.SlotOp(PawnRushLoadout.OpStage)&&!PawnRushLoadout.SlotOp(PawnRushLoadout.OpPiece)&&PawnRushLoadout.OpPiece==38,"which changes are a player's own slots");
                Check(PawnRushSkillIds.FinalCandidate(PawnRushSkillIds.Bolas)&&PawnRushSkillIds.FinalCandidate(PawnRushSkillIds.TwoSteps)&&PawnRushSkillIds.FinalCandidate(PawnRushSkillIds.BackKick)&&PawnRushSkillIds.FinalCandidate(PawnRushSkillIds.Giant)&&!PawnRushSkillIds.FinalCandidate(PawnRushSkillIds.Check)&&!PawnRushSkillIds.FinalCandidate(PawnRushSkillIds.PromotionRun),"the final candidates: the set 4판's and the 3판 ones brought back (2026-11-27)");
                Check(PawnRushSkillIds.GradeOf(PawnRushSkillIds.TwoSteps)==1&&PawnRushSkillIds.GradeOf(PawnRushSkillIds.Bolas)==2&&PawnRushSkillIds.GradeOf(PawnRushSkillIds.HolySwords)==3&&PawnRushSkillIds.GradeOf(PawnRushSkillIds.Giant)==3&&PawnRushSkillIds.GradeOf(PawnRushSkillIds.Check)==0,"the 3판 grades as KITS 6.13 gave them, the 4판's as they are"); });
            Test("R965: the 1st confirmed skills, the game's loadout (two slots, no support, no ultimate, all open) and the unlock timing's pawn of three", () => {
                // The meeting's list (2026-11-30), each piece's in the skill tree's order; the pawn's diagonal hit its own skill.
                Check(PawnRushSkillIds.DiagHit==181&&PawnRushSkillIds.SetFour(PawnRushSkillIds.DiagHit)&&PawnRushSkillIds.SetFourJY(PawnRushSkillIds.DiagHit)&&PawnRushSkillIds.Grade4(PawnRushSkillIds.DiagHit)==1
                      &&PawnRushSkillIds.FinalCandidate(PawnRushSkillIds.DiagHit)&&!PawnRushSkillIds.SetFour(182)&&PawnRushSkillIds.SetFour(PawnRushSkillIds.WallBuild),"the diagonal hit, 181: a set 4판 skill of the user's, a basic");
                int[] pawn={PawnRushSkillIds.StepsDiag,PawnRushSkillIds.DiagHit,PawnRushSkillIds.RopePassant}, knight={PawnRushSkillIds.JumpStomp,PawnRushSkillIds.BackKick4,PawnRushSkillIds.Neigh},
                      bishop={PawnRushSkillIds.PinBeam,PawnRushSkillIds.HolyWater4,PawnRushSkillIds.Sermon,PawnRushSkillIds.CrossRope}, rook={PawnRushSkillIds.Strongman,PawnRushSkillIds.WallBuild,PawnRushSkillIds.Timber,PawnRushSkillIds.GatePig},
                      queen={PawnRushSkillIds.Insolent,PawnRushSkillIds.Procession,PawnRushSkillIds.QueenSac4};
                Check(PawnRushSkillIds.Confirmed.Length==5&&PawnRushSkillIds.Confirmed[0].SequenceEqual(pawn)&&PawnRushSkillIds.Confirmed[1].SequenceEqual(knight)&&PawnRushSkillIds.Confirmed[2].SequenceEqual(bishop)
                      &&PawnRushSkillIds.Confirmed[3].SequenceEqual(rook)&&PawnRushSkillIds.Confirmed[4].SequenceEqual(queen),"the meeting's list, piece by piece");
                Check(PawnRushSkillIds.Confirmed.All(row=>row.All(PawnRushSkillIds.FirstConfirmed))&&!PawnRushSkillIds.FirstConfirmed(0)&&!PawnRushSkillIds.FirstConfirmed(PawnRushSkillIds.Giant)&&!PawnRushSkillIds.FirstConfirmed(PawnRushSkillIds.TwoSteps)
                      &&PawnRushSkillIds.Confirmed.SelectMany(row=>row).Distinct().Count()==17,"seventeen skills, each once; the others are not confirmed");
                for (int row=0; row<5; row++) Check(PawnRushLoadout.RowPieces[row]==new[]{PieceKind.Pawn,PieceKind.Knight,PieceKind.Bishop,PieceKind.Rook,PieceKind.Queen}[row],"the list's rows are the loadout's: "+row);
                // The game's loadout.
                var game=PawnRushLoadout.GameDefault();
                Check(game.system==PawnRushLoadout.Many&&game.slotCount==2&&game.NormalSlots==2&&!game.supportOn&&!game.ultOn&&game.unlockTiming==PawnRushLoadout.UnlockAtOnce&&game.cooldownStep==0&&!game.gaugeCheat&&!game.Plays(PawnRushLoadout.UltSlot),"two slots, no support, no ultimate, every slot open from the start, no cheat");
                Check(game.Skill(PieceKind.Pawn,0)==PawnRushSkillIds.StepsDiag&&game.Skill(PieceKind.Pawn,1)==PawnRushSkillIds.DiagHit&&game.Raw(0,2)==PawnRushSkillIds.RopePassant&&game.Skill(PieceKind.Pawn,2)==0
                      &&game.Skill(PieceKind.Knight,0)==PawnRushSkillIds.JumpStomp&&game.Skill(PieceKind.Knight,1)==PawnRushSkillIds.BackKick4&&game.Raw(1,2)==0
                      &&game.Skill(PieceKind.Bishop,0)==PawnRushSkillIds.PinBeam&&game.Skill(PieceKind.Bishop,1)==PawnRushSkillIds.HolyWater4
                      &&game.Skill(PieceKind.Rook,0)==PawnRushSkillIds.Strongman&&game.Skill(PieceKind.Rook,1)==PawnRushSkillIds.WallBuild
                      &&game.Skill(PieceKind.Queen,0)==PawnRushSkillIds.Insolent&&game.Skill(PieceKind.Queen,1)==PawnRushSkillIds.Procession&&!game.KingSlots,"each piece's first two in F and E, the pawn's rope waiting in R");
                Check(PawnRushLoadout.SystemOf(PawnRushLoadout.FirstPreset)==PawnRushLoadout.Many&&PawnRushLoadout.Presets==PawnRushLoadout.FirstPreset+1&&PawnRushLoadout.Decode(game.Encode()).Same(game),"the 1st confirmed loadout comes with the game, into a text and back");
                var asChange=PawnRushLoadout.Preset(0); Check(asChange.Apply(PawnRushLoadout.OpPreset,PawnRushLoadout.FirstPreset)&&asChange.Raw(0,2)==PawnRushSkillIds.RopePassant&&asChange.Raw(4,1)==PawnRushSkillIds.Procession,"and as a change");
                // The unlock timing: the pawn of three - F from the start, E after the opening mini-game, R after the middle one.
                var three=PawnRushLoadout.GameDefault(); Check(three.Apply(PawnRushLoadout.OpUnlock,PawnRushLoadout.UnlockPawnThree),"the pawn of three picked");
                Check(three.NormalSlotsOf(PieceKind.Pawn)==3&&three.NormalSlotsOf(PieceKind.Rook)==2&&three.Skill(PieceKind.Pawn,2)==PawnRushSkillIds.RopePassant&&three.SlotOf(PieceKind.Pawn,PawnRushSkillIds.RopePassant)==2
                      &&three.Skill(PieceKind.Rook,2)==0&&three.Plays(PieceKind.Pawn,2)&&!three.Plays(PieceKind.Knight,2)&&!three.Plays(2),"the pawn plays three slots, the others two");
                Check(three.GamesToOpen(PieceKind.Pawn,0)==0&&three.GamesToOpen(PieceKind.Pawn,1)==1&&three.GamesToOpen(PieceKind.Pawn,2)==2&&three.GamesToOpen(PieceKind.Bishop,0)==1&&three.GamesToOpen(PieceKind.Bishop,1)==2
                      &&three.GamesToOpen(PieceKind.Pawn,PawnRushLoadout.UltSlot)==0&&three.GamesToOpen(PieceKind.Pawn,-1)==0,"its pawn's F at once, E after one mini-game, R after two; the others as by the mini-games");
                var back=new PawnRushLoadout(); back.CopyFrom(three); Check(back.unlockTiming==PawnRushLoadout.UnlockPawnThree&&back.Same(three)&&PawnRushLoadout.Decode(three.Encode()).unlockTiming==PawnRushLoadout.UnlockPawnThree,"copied, and through a text");
                var odd=new PawnRushLoadout{unlockTiming=9}; Check(odd.GamesToOpen(PieceKind.Pawn,1)==0&&odd.NormalSlotsOf(PieceKind.Pawn)==1,"a timing that is none: open at once");
                Check(PawnRushRules.Decode(0).Skills==PawnRushRules.SkillsNow&&PawnRushLoadout.OpUnlock==37,"the room's rules number and the change numbers as they were"); });
            Test("12-05: each skill's own cooldown and charges (PawnRushSkillTiming) - the arithmetic, the bundles, the fun test's switch picks the bundle", () => {
                string bad=PawnRushSkillTiming.SelfCheck(); Check(bad==null,"the timing's self check: "+bad);
                bool wasOn=PawnRushFunTest.On; PawnRushSkillTiming.FollowSwitch();
                try {
                    // The switch off: origin/main's game - the bundle with nothing of its own.
                    PawnRushFunTest.On=false;
                    Check(PawnRushSkillTiming.Selected==PawnRushSkillTiming.Now&&!PawnRushSkillTiming.AnyCharges&&PawnRushSkillIds.Confirmed.All(row=>row.All(id=>PawnRushSkillTiming.Charges(id)==1)),"the switch off: the game's bundle, one charge each");
                    float own; Check(PawnRushSkillIds.Confirmed.All(row=>row.All(id=>id==PawnRushSkillIds.HolyWater4||!PawnRushSkillTiming.TrySeconds(id,out own))),"and every cooldown its grade's");
                    Check(PawnRushSkillTiming.TrySeconds(PawnRushSkillIds.HolyWater4,out own)&&own==10f,"but for R1023's 성수병: 10 s (was 초급 6 s)");
                    // On: the trial (종합안 3절).
                    PawnRushFunTest.On=true;
                    Check(PawnRushSkillTiming.Selected==PawnRushSkillTiming.Trial&&PawnRushSkillTiming.AnyCharges,"the switch on: the trial");
                    Check(PawnRushSkillTiming.TrySeconds(PawnRushSkillIds.DiagHit,out own)&&own==4f&&PawnRushSkillTiming.Charges(PawnRushSkillIds.DiagHit)==2
                          &&PawnRushSkillTiming.TrySeconds(PawnRushSkillIds.HolyWater4,out own)&&own==10f&&PawnRushSkillTiming.Charges(PawnRushSkillIds.HolyWater4)==1
                          &&PawnRushSkillTiming.TrySeconds(PawnRushSkillIds.JumpStomp,out own)&&own==12f&&PawnRushSkillTiming.TrySeconds(PawnRushSkillIds.BackKick4,out own)&&own==5f
                          &&PawnRushSkillTiming.TrySeconds(PawnRushSkillIds.PinBeam,out own)&&own==10f&&PawnRushSkillTiming.TrySeconds(PawnRushSkillIds.Strongman,out own)&&own==20f
                          &&PawnRushSkillTiming.TrySeconds(PawnRushSkillIds.WallBuild,out own)&&own==15f&&PawnRushSkillTiming.TrySeconds(PawnRushSkillIds.Insolent,out own)&&own==12f
                          &&PawnRushSkillTiming.TrySeconds(PawnRushSkillIds.Procession,out own)&&own==18f&&!PawnRushSkillTiming.TrySeconds(PawnRushSkillIds.StepsDiag,out own)
                          &&PawnRushSkillTiming.Charges(PawnRushSkillIds.StepsDiag)==1,"its numbers: 181 4 s x 2, 147 10 s x 1 (R1023), 176 12, 143 5, 175 10, 178 20, 180 15, 164 12, 165 18; 171 as it was");
                    Check(PawnRushSkillTiming.Notes(id=>0f)==null,"every own line within the packet's 25.5 s");
                    // Set by hand: that bundle, whatever the switch; given back, the switch picks again.
                    PawnRushSkillTiming.Selected=PawnRushSkillTiming.Now;
                    Check(PawnRushSkillTiming.ByHand&&PawnRushSkillTiming.Selected==PawnRushSkillTiming.Now&&!PawnRushSkillTiming.AnyCharges,"set by hand to Now: the game as it is with the switch on");
                    PawnRushFunTest.On=false; PawnRushSkillTiming.Selected=PawnRushSkillTiming.Trial;
                    Check(PawnRushSkillTiming.Selected==PawnRushSkillTiming.Trial&&PawnRushSkillTiming.Charges(PawnRushSkillIds.DiagHit)==2,"set by hand to Trial: the trial with the switch off");
                    PawnRushSkillTiming.FollowSwitch();
                    Check(!PawnRushSkillTiming.ByHand&&PawnRushSkillTiming.Selected==PawnRushSkillTiming.Now,"given back: the switch picks again");
                    Check(PawnRushFunTest.Describe()=="funTest off"&&PawnRushFunTest.DescribeParts().StartsWith("funTest off"),"the switch's log words");
                } finally { PawnRushSkillTiming.FollowSwitch(); PawnRushFunTest.On=wasOn; } });
            Test("JY-skill-lab: the skill tree's two rules (11-26) - one, two or three of F, E and R play, and the support slot's switch", () => {
                var lo=PawnRushLoadout.Preset(16); lo.system=PawnRushLoadout.Many;
                Check(PawnRushLoadout.OpSlots==33&&PawnRushLoadout.OpSupport==34&&PawnRushLoadout.MaxNormal==3&&PawnRushLoadout.GameSlots==2&&lo.slotCount==2&&lo.supportOn
                      &&lo.NormalSlots==2&&lo.Plays(0)&&lo.Plays(1)&&!lo.Plays(2)&&lo.Plays(PawnRushLoadout.UltSlot),"the game's two slots, and the support on");
                lo.Set(0,2,PawnRushSkillIds.Pit);
                Check(lo.Skill(PieceKind.Pawn,2)==0&&lo.Apply(PawnRushLoadout.OpSlots,3)&&lo.Skill(PieceKind.Pawn,2)==PawnRushSkillIds.Pit&&!lo.Apply(PawnRushLoadout.OpSlots,3)
                      &&lo.Apply(PawnRushLoadout.OpSlots,1)&&lo.Skill(PieceKind.Pawn,1)==0&&lo.Skill(PieceKind.Pawn,0)==PawnRushSkillIds.StepsDiag&&lo.Raw(0,1)==PawnRushSkillIds.RopePassant&&lo.SlotOf(PieceKind.Pawn,PawnRushSkillIds.RopePassant)==-1,"three play R, one only F (the others kept)");
                Check(!lo.Apply(PawnRushLoadout.OpSlots,0)&&!lo.Apply(PawnRushLoadout.OpSlots,4)&&lo.slotCount==1,"no count past the normal slots");
                var one=PawnRushLoadout.Preset(9); one.system=PawnRushLoadout.One;
                Check(!one.Apply(PawnRushLoadout.OpSlots,1)&&one.Apply(PawnRushLoadout.OpSlots,2)&&one.system==PawnRushLoadout.Many&&one.NormalSlots==2,"a count is several a piece's (one a piece is one slot already)");
                var grow=PawnRushLoadout.Preset(10); grow.system=PawnRushLoadout.Grow; grow.SetStage(0,2);
                Check(grow.Skill(PieceKind.Pawn,0)==PawnRushSkillIds.PassedPawn&&grow.Apply(PawnRushLoadout.OpSlots,1)&&grow.system==PawnRushLoadout.Many&&grow.Skill(PieceKind.Pawn,0)==PawnRushSkillIds.SteeredSteps,"a count leaves the growing system");
                Check(lo.Apply(PawnRushLoadout.OpSupport,0)&&!lo.supportOn&&!lo.Apply(PawnRushLoadout.OpSupport,0)&&lo.Apply(PawnRushLoadout.OpPreset,13)&&!lo.supportOn&&lo.slotCount==1,"the support's switch; a set leaves both rules as they are");
                var back=PawnRushLoadout.Decode(lo.Encode());
                Check(back.Same(lo)&&back.slotCount==1&&!back.supportOn&&back.Skill(PieceKind.Pawn,0)==PawnRushSkillIds.Trip4,"both in the text and back");
                string empty=string.Join(",",new int[PawnRushLoadout.Rows*PawnRushLoadout.Slots]);
                var old=PawnRushLoadout.Decode("3|"+empty+"|1,1,1,1,1,1|1");
                Check(old.system==PawnRushLoadout.Many&&old.hostOnly&&old.slotCount==PawnRushLoadout.GameSlots&&old.supportOn,"a text from before them: the game's two slots, the support on");
                foreach (var junk in new[]{"3|"+empty+"|1,1,1,1,1,1|0|4|1","3|"+empty+"|1,1,1,1,1,1|0|0|1","3|"+empty+"|1,1,1,1,1,1|0|2|x","3|"+empty+"|1,1,1,1,1,1|0|2"})
                    Check(PawnRushLoadout.Decode(junk).Same(PawnRushLoadout.Preset(0)),"not a loadout: "+junk);
                var copy=new PawnRushLoadout(); copy.CopyFrom(lo); Check(copy.slotCount==1&&!copy.supportOn&&copy.Same(lo),"copied");
                var room=PawnRushLoadout.Preset(0); room.Apply(PawnRushLoadout.OpHostOnly,1);
                Check(!room.Allows(PawnRushLoadout.OpSlots,false)&&!room.Allows(PawnRushLoadout.OpSupport,false)&&room.Allows(PawnRushLoadout.OpSupport,true)&&room.Allows(PawnRushLoadout.OpSlots,true),"locked: the manager's alone"); });
            Test("R704: a station's gate travels with the course state apart from its game's done", () => {
                var a=new PawnRushNetState{Tick=5,StationCount=4};
                for (int st=0; st<4; st++) a.Game[st]=(sbyte)st;
                a.Completed[1]=true; a.Completed[2]=true; a.GateOpen[2]=true; a.GateOpen[3]=true;
                var b=new PawnRushNetState(); Check(PawnRushNetState.Read(a.Write(9UL),9UL,b),"read");
                Check(!b.Completed[0]&&!b.GateOpen[0],"nothing done, nothing open");
                Check(b.Completed[1]&&!b.GateOpen[1],"cleared with its gate still shut (the team has not gathered)");
                Check(b.Completed[2]&&b.GateOpen[2],"cleared and open");
                Check(!b.Completed[3]&&b.GateOpen[3],"the gate's bit is its own");
                var c=new PawnRushNetState(); c.CopyFrom(b); Check(c.Completed[1]&&!c.GateOpen[1]&&c.GateOpen[2]&&c.GateOpen[3],"the copy");
                Check(PawnRushFinish.Needed(6)==4&&PawnRushFinish.Needed(5)==3&&PawnRushFinish.Needed(4)==3&&PawnRushFinish.Needed(3)==2&&PawnRushFinish.Needed(2)==2&&PawnRushFinish.Needed(1)==1,"how many of a team the pad takes: the win's own majority"); });
            Test("R694: a player changes sides alone and the rest of its group stay; one player gives up a seat and takes one", () => {
                var r=new TeamReservations(); Reserve(r,1,3); Reserve(r,4,2); r.Reconcile(new HashSet<ulong>(Ids(1,5)),1);
                Check(r.Find(2).Team==0&&r.Find(4).Team==1,"setup: 1 2 3 white, 4 5 black");
                Check(r.Move(2,1)&&r.Find(2).Team==1&&r.Find(1).Team==0&&r.Find(3).Team==0&&r.Used(0)==2&&r.Used(1)==3,"one member did not move alone");
                Check(!r.Move(2,1)&&!r.Move(9,0)&&!r.Move(2,2),"a move to the same side, by a stranger, or to no side");
                Check(r.Move(1,1)&&r.Find(3).Team==0&&r.Find(3).Leader==3&&r.Find(1).Leader==1&&r.Used(1)==4,"the leader did not move alone, or left its group without a leader");
                r.Remove(1); Check(r.Find(1)==null&&r.Find(3)!=null,"removing the mover took its old group along");
                var full=new TeamReservations(); Reserve(full,1,6); Reserve(full,7,1);
                Check(!full.Move(7,0)&&full.Find(7).Team==1,"a move onto a full side");
                Check(r.Unseat(3)&&r.Find(3)==null&&!r.Unseat(3)&&r.Seat(3,1,5)&&r.Find(3).Team==1&&r.Find(3).Committed&&!r.Seat(3,0,5),"Unseat and Seat");
                var bots=new TeamReservations(); ulong lead=500, bot=BotIdentity.Id(lead,0);
                bots.Reserve(lead,77,"t",new[] {lead,bot},0,out _);
                int was=bots.Find(lead).Team;
                Check(bots.Move(lead,1-was)&&bots.Find(bot).Team==1-was&&!bots.Move(bot,was),"a player's bots did not come along, or a bot moved by itself");
                Check(bots.Unseat(lead)&&bots.Find(bot)!=null&&bots.Count==1,"the bots a player left behind lost their seat"); });
            Test("R644: the waiting room's line of succession, a claim that passes over several in it, and the order by machines alone", () => {
                Func<ulong,int,HostElection.Candidate> Heir=(id,fit)=>new HostElection.Candidate{Id=id,Fitness=fit,PingMs=-1};
                var heirs=new[]{Heir(2,900),Heir(3,800),Heir(4,700),Heir(5,600)};
                var published=new List<ulong>{3,2};
                Check(HostElection.Line(published,new List<ulong>{2,3,4,5},1,heirs).SequenceEqual(new ulong[]{3,2,4,5}),"the line: the published order, then the rest by score");
                Check(HostElection.Line(published,new List<ulong>{2,4,5},3,heirs).SequenceEqual(new ulong[]{2,4,5})&&HostElection.Line(null,new List<ulong>(),1,heirs).Count==0,"the line without the one leaving");
                // Host 1 (number 1) is gone; 3 and 2 before 4 in line are dead as well. 4 claims three up and names both.
                var claims=new Dictionary<ulong,int>{{2,0},{3,0},{4,4},{5,0}};
                var passed=new Dictionary<ulong,ICollection<ulong>>{{4,new List<ulong>{3,2}}};
                int e;
                Check(HostElection.FollowLine(1,1,1,published,claims,heirs,out e,passed)==4&&e==4,"a claim that names everyone before it in line: "+e);
                passed[4]=new List<ulong>{3};
                Check(HostElection.FollowLine(1,1,1,published,claims,heirs,out e,passed)==1&&e==1,"a claim that names only one of the two before it was followed");
                passed.Clear();
                Check(HostElection.FollowLine(1,1,1,published,claims,heirs,out e,passed)==1&&HostElection.FollowLine(1,1,1,published,claims,heirs,out e,null)==1,"a claim out of turn that names nobody was followed");
                passed[4]=new List<ulong>{3,2};claims[4]=9;
                Check(HostElection.FollowLine(1,1,1,published,claims,heirs,out e,passed)==1,"a claim far above what it names was followed");
                // The first in line claims plainly; one passed over that claims after all is followed first, then the one that passed it over.
                claims[4]=0;claims[3]=2;
                Check(HostElection.FollowLine(1,1,1,published,claims,heirs,out e,passed)==3&&e==2,"the first in line: "+e);
                claims[4]=4;
                Check(HostElection.FollowLine(1,1,1,published,claims,heirs,out e,passed)==4&&e==4,"the one passed over came first, then the one that passed it over: "+e);
                // Those it named that Steam has dropped since are no obstacle.
                claims=new Dictionary<ulong,int>{{4,4},{5,0}};
                Check(HostElection.FollowLine(1,1,1,published,claims,heirs,out e,passed)==4&&e==4,"a claim whose passed-over PCs have left the room");
                // Machines alone, best first, whatever they measure against an unknown one's 300 (a room of weak laptops).
                Func<ulong,int,int,HostElection.Candidate> Machine=(id,fit,machine)=>new HostElection.Candidate{Id=id,Fitness=fit,BaseFitness=machine,PingMs=-1};
                Check(HostElection.RankAlone(new[]{Machine(1,120,250),Machine(2,400,200),Machine(3,90,280)}).SequenceEqual(new ulong[]{3,1,2}),"RankAlone");
                Check(HostElection.WaitingMargin>HostElection.StartMargin&&HostElection.StartHost(1,new[]{Machine(1,500,500),Machine(2,540,540)},HostElection.WaitingMargin)==1&&
                      HostElection.StartHost(1,new[]{Machine(1,500,500),Machine(2,560,560)},HostElection.WaitingMargin)==2,"a room that has moved its host moves it again only for 10% more"); });
            Test("Reject spoofed leader, zero IDs, repeated IDs and overlaps", () => {
                var r=new TeamReservations(); Check(!r.Reserve(9,99,"x",new ulong[]{1,2},0,out _),"spoof");
                Check(!r.Reserve(1,99,"x",new ulong[]{1,1},0,out _),"duplicate");
                Check(!r.Reserve(1,99,"x",new ulong[]{1,0},0,out _),"zero");
                Reserve(r,1,3); Check(!Reserve(r,3,2),"overlap"); });
            Test("Existing party cannot change ticket or roster during admission", () => {
                var r=new TeamReservations(); Reserve(r,1,3);
                Check(!r.Reserve(1,101,"new",Ids(1,3),1,out _),"ticket changed"); Check(!Reserve(r,1,4),"roster changed"); });
            // Work order [4] (11-02): made-up members hold seats for 25 s, then the same sender asks again.
            Test("A sender whose party never came waits out the cooldown; a party that came and lost a member does not, nor do bots", () => {
                var r=new TeamReservations(); Reserve(r,1,6); r.Reconcile(new HashSet<ulong> {1},26);
                Check(r.Count==0&&r.CoolingDown(1,26)&&!Reserve(r,1,1,27)&&!Reserve(r,1,6,26+TeamReservations.Cooldown-.5),"asked again during the cooldown");
                Check(Reserve(r,7,6,27)&&Reserve(r,1,1,26+TeamReservations.Cooldown+.5),"the cooldown held up others or never ended");
                var came=new TeamReservations(); Reserve(came,1,2); came.Reconcile(new HashSet<ulong>(Ids(1,2)),1); came.Reconcile(new HashSet<ulong> {1},2);
                Check(came.Count==1&&!came.CoolingDown(1,2),"people who came were made to wait");
                came.Reconcile(new HashSet<ulong>(),3);
                Check(came.Count==0&&!came.CoolingDown(1,3)&&Reserve(came,1,1,4),"people who came and left were made to wait");
                var bots=new TeamReservations(); ulong host=900;
                Check(bots.Reserve(host,77,"t",new[] {host,BotIdentity.Id(host,0)},0,out _)&&bots.ReserveBots(host,BotIdentity.Fill(host,2,6),0,out _),"setup: bots");
                bots.Reconcile(new HashSet<ulong> {host},26);
                Check(bots.Count==4&&!bots.CoolingDown(host,26)&&!bots.CoolingDown(BotIdentity.Id(host,6),26),"bots made someone wait");
                r.StartCooldown(5,0); r.Clear(); Check(!r.CoolingDown(5,1)&&!r.CoolingDown(1,1),"a new room kept the old room's cooldowns"); });
            Test("Fuzzed concurrent admissions never split or exceed team capacity", () => {
                var random=new Random(17);
                for(int run=0;run<1000;run++) { var r=new TeamReservations(); int id=1;
                    for(int request=0;request<30;request++) { int n=random.Next(1,7); Reserve(r,id,n); id+=n; Check(r.Used(0)<=6&&r.Used(1)<=6&&r.Count<=12,"capacity"); }
                } });
            Test("Motion input roundtrip and session isolation", () => {
                var bytes=MotionProtocol.Input(42,new MoveInput {Sequence=10,X=1,Z=-1,Jumps=7});
                Check(MotionProtocol.ReadInput(bytes,42,out var i)&&i.Sequence==10&&i.Jumps==7&&i.Z==-1,"input");
                Check(!MotionProtocol.ReadInput(bytes,43,out _),"cross session"); });
            Test("Reject invalid, oversized and non-finite input", () => {
                Check(!MotionProtocol.ReadInput(new byte[25],1,out _),"truncated");
                foreach(float x in new[]{float.NaN,float.PositiveInfinity,2f}) Check(!MotionProtocol.ReadInput(MotionProtocol.Input(1,new MoveInput {X=x}),1,out _),"invalid input"); });
            Test("Twelve-player snapshot roundtrip stays within packet budget", () => {
                var pawns=Enumerable.Range(1,12).Select(i=>PawnMotor.Spawn((ulong)i,(i-1)/6,(i-1)%6)).ToList();
                var bytes=MotionProtocol.Snapshot(42,7,pawns);
                Check(bytes.Length<MotionProtocol.MaxBytes && MotionProtocol.ReadSnapshot(bytes,42,out uint tick,out var parsed)&&tick==7&&parsed.Count==12,"snapshot"); });
            Test("Malformed snapshots never throw and never accept partial packets", () => {
                var bytes=MotionProtocol.Snapshot(1,1,new[]{PawnMotor.Spawn(1,0,0)});
                for(int n=0;n<bytes.Length;n++) Check(!MotionProtocol.ReadSnapshot(bytes.Take(n).ToArray(),1,out _,out _),"truncation");
                var rng=new Random(4); for(int n=0;n<1200;n++) {var b=new byte[n];rng.NextBytes(b);MotionProtocol.ReadSnapshot(b,1,out _,out _);} });
            Test("Duplicate player IDs and impossible positions are rejected", () => {
                var p=PawnMotor.Spawn(1,0,0); Check(!MotionProtocol.ReadSnapshot(MotionProtocol.Snapshot(1,1,new[]{p,p}),1,out _,out _),"duplicates");
                p.X=float.NaN; Check(!MotionProtocol.ReadSnapshot(MotionProtocol.Snapshot(1,1,new[]{p}),1,out _,out _),"nan"); });
            Test("Old and out-of-order sequence numbers rejected across wraparound", () => {
                Check(!MotionProtocol.Newer(8,10)&&!MotionProtocol.Newer(10,10)&&MotionProtocol.Newer(0,uint.MaxValue),"sequence"); });
            Test("Diagonal motion has the same speed as straight motion", () => {
                var origin=PawnMotor.Spawn(1,0,0); var p=PawnMotor.Advance(origin,new MoveInput {X=1,Z=1},1);
                float distance=(float)Math.Sqrt(Math.Pow(p.X-origin.X,2)+Math.Pow(p.Z-origin.Z,2)); Check(Math.Abs(distance-6)<.001,"diagonal boost"); });
            Test("Jump lands and player stays inside arena", () => {
                var p=PawnMotor.Spawn(1,0,0); p=PawnMotor.Advance(p,new MoveInput{Jump=true},PawnMotor.Step); Check(p.Y>1,"jump");
                for(int i=0;i<600;i++) p=PawnMotor.Advance(p,new MoveInput{X=1,Z=1},PawnMotor.Step);
                Check(p.Y==1&&p.X<=19&&p.Z<=19,"bounds/ground"); });
            Test("Bot IDs cannot collide with Steam IDs and stay owner scoped", () => {
                ulong steam = 76561198000000000UL;
                Check(!BotIdentity.IsBot(steam) && !BotIdentity.IsBot(0), "steam id classified as a bot");
                ulong mine = BotIdentity.Id(steam, 0), theirs = BotIdentity.Id(steam + 1, 0);
                Check(BotIdentity.IsBot(mine) && mine != theirs, "owner not encoded in the id");
                Check(BotIdentity.OwnedBy(mine, steam) && !BotIdentity.OwnedBy(mine, steam + 1), "ownership");
                Check(BotIdentity.Index(BotIdentity.Id(steam, 5)) == 5, "index");
                Check(BotIdentity.Fill(steam, 6).Distinct().Count() == 6, "fill repeats ids"); });
            Test("Declared party bots hold team slots without joining the lobby", () => {
                var r = new TeamReservations(); ulong leader = 500;
                var members = new[] { leader, BotIdentity.Id(leader, 0), BotIdentity.Id(leader, 1) };
                Check(r.Reserve(leader, 77, "t", members, 0, out _), "bot party refused");
                Check(r.Count == 3 && r.Bots == 2, "bot slots not reserved");
                r.Reconcile(new HashSet<ulong> { leader }, 26);
                Check(r.Count == 3 && r.Groups[0].Committed, "absent bots expired the lease"); });
            Test("A leader cannot claim another party's bots and bots cannot send", () => {
                var r = new TeamReservations(); ulong mine = 500, other = 600;
                Check(!r.Reserve(mine, 77, "t", new[] { mine, BotIdentity.Id(other, 0) }, 0, out _), "foreign bot accepted");
                ulong bot = BotIdentity.Id(mine, 0);
                Check(!r.Reserve(bot, 77, "t", new[] { bot }, 0, out _), "bot accepted as sender");
                Check(!r.ReserveBots(mine, new[] { mine }, 0, out _), "human accepted as filler bot");
                Check(r.Count == 0, "rejected requests changed state"); });
            Test("Host filler bots reach a full 6v6 alone and can be removed", () => {
                var r = new TeamReservations(); ulong host = 900;
                Check(r.Reserve(host, 77, "t", new[] { host }, 0, out _), "host reservation");
                for (int guard = 0; guard < 12 && r.Count < 12; guard++) {
                    int size = Math.Min(Math.Min(12 - r.Count, Math.Max(6 - r.Used(0), 6 - r.Used(1))), 6);
                    Check(size > 0 && r.ReserveBots(host, BotIdentity.Fill(host, size, 6 + r.Bots), 0, out _), "filler refused"); }
                r.Reconcile(new HashSet<ulong> { host }, 1);
                Check(r.Count == 12 && r.Used(0) == 6 && r.Used(1) == 6 && r.Ready, "not a full 6v6");
                r.RemoveFillerBots();
                Check(r.Count == 1 && r.Bots == 0, "filler bots survived removal"); });
            Test("Targeted filler respects team choice, capacity and idempotence", () => {
                var r = new TeamReservations(); Reserve(r, 1, 1);
                var bots = BotIdentity.Fill(1, 5, 6);
                Check(r.ReserveBots(1, bots, 0, 0, out var g) && g.Team == 0 && r.Used(0) == 6 && r.Used(1) == 0, "rebalanced explicit team");
                Check(r.ReserveBots(1, bots, 24, 0, out _) && r.Count == 6 && g.Deadline == 25, "retry");
                Check(!r.ReserveBots(1, bots, 24, 1, out _), "retry moved teams");
                Check(!r.ReserveBots(1, BotIdentity.Fill(1, 1, 11), 0, 0, out _) && r.Count == 6, "spilled onto enemy");
                Check(r.ReserveBots(1, BotIdentity.Fill(1, 6, 12), 0, 1, out _) && r.Count == 12, "enemy capacity"); });
            Test("Targeted filler removal preserves human and party-bot reservations", () => {
                var r = new TeamReservations(); ulong host = 1, partyBot = BotIdentity.Id(host, 0);
                r.Reserve(host, 100, "party", new[] { host, partyBot }, 0, out _);
                r.ReserveBots(host, BotIdentity.Fill(host, 3, 6), 0, 0, out _);
                Check(r.RemoveFillerBot(0) && r.FillerBots(0) == 2 && r.Count == 4, "remove one, not group");
                Check(r.RemoveFillerBot(0) && r.RemoveFillerBot(0) && !r.RemoveFillerBot(0), "remove to zero");
                Check(r.Count == 2 && r.Find(host) == r.Find(partyBot) && !r.RemoveFillerBot(1), "party modified"); });
            Test("Targeted filler rejects malformed teams, spoofed owners and humans", () => {
                var r = new TeamReservations(); var bot = BotIdentity.Fill(1, 1, 6);
                Check(!r.ReserveBots(1, bot, 0, 2, out _) && !r.ReserveBots(1, bot, 0, -2, out _), "invalid team");
                Check(!r.ReserveBots(2, bot, 0, 0, out _) && !r.ReserveBots(1, new ulong[] { 1 }, 0, 0, out _), "spoofed filler");
                Check(!r.RemoveFillerBot(2) && r.Count == 0, "invalid mutation"); });
            Test("Bot movement is a valid in-bounds input stream", () => {
                ulong id = BotIdentity.Id(900, 0);
                var brain = new BotBrain(id, 0); var state = PawnMotor.Spawn(id, 0, 0);
                float startX = state.X, startZ = state.Z; bool moved = false;
                for (int i = 0; i < 4000; i++) {
                    var input = brain.Think(state, i * (double)PawnMotor.Step);
                    Check(Math.Abs(input.X) <= 1.01f && Math.Abs(input.Z) <= 1.01f, "input out of range");
                    Check(!float.IsNaN(input.X) && !float.IsNaN(input.Z), "input not finite");
                    state = PawnMotor.Advance(state, input, PawnMotor.Step);
                    moved |= Math.Abs(state.X - startX) > 1 || Math.Abs(state.Z - startZ) > 1; }
                Check(moved, "bot never moved");
                Check(Math.Abs(state.X) <= PawnMotor.Radius && Math.Abs(state.Z) <= PawnMotor.Radius && state.Y >= 1, "bot left the arena"); });
            Test("A jump survives the loss of the packet that first carried it", () => {
                // Client presses on sequence 2; the packet is lost; sequence 3 still carries the count.
                byte consumed=0; var sent=new[]{ new MoveInput{Sequence=1,Jumps=0}, new MoveInput{Sequence=2,Jumps=1}, new MoveInput{Sequence=3,Jumps=1}, new MoveInput{Sequence=4,Jumps=1} };
                int jumps=0; foreach(var input in sent) { if(input.Sequence==2) continue;
                    MotionProtocol.ReadInput(MotionProtocol.Input(5,input),5,out var got); if(MotionProtocol.TakeJump(got.Jumps,ref consumed)) jumps++; }
                Check(jumps==1,"lost press must jump exactly once, got "+jumps);
                byte wrap=255; Check(MotionProtocol.TakeJump(0,ref wrap)&&!MotionProtocol.TakeJump(0,ref wrap),"count wraps"); });
            Test("Old protocol packets are rejected", () => {
                var bytes=MotionProtocol.Input(1,new MoveInput{Sequence=1}); bytes[0]=0x31; // "CFF1" magic, little endian
                Check(!MotionProtocol.ReadInput(bytes,1,out _),"v1 input accepted"); });
            Test("Host silence escalates: unstable, frozen, lost", () => {
                Check(LinkMonitor.Classify(.1f)==LinkHealth.Ok&&LinkMonitor.Classify(.6f)==LinkHealth.Unstable,"unstable");
                Check(LinkMonitor.Classify(2.5f)==LinkHealth.Frozen&&LinkMonitor.Classify(12f)==LinkHealth.Lost,"frozen/lost"); });
            Test("Host silence in a match scene (R295) counts from the host's first packet or the shared start, never while loading", () => {
                Func<float, float, bool> Near = (a, b) => Math.Abs(a - b) < 1e-3f;
                var s = new HostSilence();
                s.Enter(100);
                Check(s.Seconds(110, false) == 0, "a host still loading is not silent");
                s.Heard(112);
                Check(Near(s.Seconds(115, false), 3), "counted from its first packet");
                s.Heard(116);
                Check(Near(s.Seconds(116.5f, false), .5f), "and from each one after");
                s.Enter(200);
                Check(s.Seconds(205, false) == 0 && s.Seconds(206, true) == 0 && Near(s.Seconds(210, true), 4), "or from the shared start");
                s.Enter(300);
                float giveUp = 300 + (float)MatchStart.ClientGiveUp;
                Check(s.Seconds(giveUp - 1, false) == 0 && s.Seconds(giveUp, false) == 0 && Near(s.Seconds(giveUp + 12, false), 12), "a host that never comes is still given up on");
                s.Enter(400);
                Check(s.Seconds(400, true) == 0 && Near(s.Seconds(402, true), 2), "a new host mid-match: counted from the change"); });
            Test("Host watch (R295): every PC notices a host change, not only the two whose roles swap", () => {
                var w = new HostWatch();
                Check(!w.Changed(1, false) && !w.Changed(1, false), "the first look and the same host are no change");
                Check(w.Changed(2, false) && !w.Changed(2, false), "a third PC: the host moved from 1 to 2");
                Check(w.Changed(3, true) && !w.Changed(3, true), "this PC took over");
                Check(w.Changed(4, false), "and handed on");
                var late = new HostWatch();
                Check(!late.Changed(5, true) && late.Changed(5, false), "the role alone"); });
            Test("Back from the result (R1134): a PC on its way back to its room is not silent while its lobby loads", () => {
                var g = new ReturnGrace();
                Func<float, bool, float, float> at = (now, back, silence) => { g.Note(7, back, now); return g.Silence(7, silence, now); };
                Check(at(10, true, 3.5f) == 3.5f, "never away: as before");
                Check(at(20, false, .1f) == 0 && at(28, false, 8f) == 0, "its lobby loading, the room not told yet that it is back");
                Check(at(32, false, 12f) == 12f && at(40, false, 20f) == 20f, "its game gone on the result: its seat after twelve seconds");
                Check(at(50, true, .1f) == 0 && at(53.5f, true, 3.5f) == 0 && at(61.9f, true, 11.9f) == 0, "back, its lobby loading");
                Check(at(55, true, 12f) == 12f && at(62, true, 4f) == 4f && at(80, true, .1f) == .1f && at(84, true, 4f) == 4f, "after that as before");
                Check(g.Silence(8, 5f, 51) == 5f, "one that was not away");
                Check(at(100, false, .1f) == 0 && at(130, true, 8f) == 0 && at(142, true, 5f) == 5f, "and after the next match again");
                g.Note(9, false, 200); g.Clear();
                Check(g.Silence(9, 4f, 202) == 4f, "another room, another host: afresh");
                g.Note(9, false, 210); g.Note(9, true, 211); g.Clear();
                Check(g.Silence(9, 4f, 212) == 4f, "and one just back");
                Check(ReturnGrace.Seconds >= LinkMonitor.LostAfter, "no shorter than a match's host may be silent"); });
            Test("Response time measures send to acknowledgement and ignores stale acks", () => {
                var t=new ResponseTimer(); Check(t.Milliseconds<0,"empty");
                for(uint s=1;s<=5;s++) t.Sent(s,s*0.033);
                t.Acknowledged(3,0.099+0.1); Check(Math.Abs(t.Milliseconds-100)<0.5,"first sample "+t.Milliseconds);
                t.Acknowledged(2,1.0); Check(Math.Abs(t.Milliseconds-100)<0.5,"stale ack changed estimate");
                t.Acknowledged(5,0.165+0.180); Check(t.Milliseconds>100&&t.Milliseconds<180,"smoothing "+t.Milliseconds); });
            Test("Pawn Rush course state (CFP5) round-trips stations with their blocks and refuses damaged packets", () => {
                var a = new PawnRushNetState { Tick = 77, HostTimeMs = 123456, First = 3, Second = 0, StationCount = 4 };
                a.Game[0] = 3; a.Game[1] = 3; a.Game[2] = 0; a.Game[3] = 0;
                a.Progress[0] = .25f; a.Progress[3] = 1f; a.Completed[3] = true;
                var w = new NetBlock(a.Block[0], 0, PawnRushNetState.BlockBytes);
                w.U16(0x2A5); w.U8(0x1D); w.U8(2); w.U8(SkillWire.Ref(0, 1)); w.U8(SkillWire.Ref(0, 4)); w.Unit16(271.5f, 360f);
                a.BlockLength[0] = w.Written;
                var full = new NetBlock(a.Block[2], 0, PawnRushNetState.BlockBytes);
                for (int k = 0; k < PawnRushNetState.BlockBytes; k++) full.U8(k + 1);
                full.U8(99);   // past the end: dropped, never written
                a.BlockLength[2] = full.Written;
                Check(a.BlockLength[0] == 8 && a.BlockLength[2] == PawnRushNetState.BlockBytes, "block lengths " + a.BlockLength[0] + " " + a.BlockLength[2]);
                byte[] bytes = a.Write(42UL);
                Check(bytes.Length == a.Bytes && bytes.Length <= PawnRushNetState.MaxBytes, "size " + bytes.Length);
                var b = new PawnRushNetState();
                Check(PawnRushNetState.Read(bytes, 42UL, b), "read");
                Check(b.Tick == 77 && b.HostTimeMs == 123456 && b.First == 3 && b.Second == 0, "header");
                Check(b.Game[0] == 3 && b.Game[2] == 0 && Math.Abs(b.Progress[0] - .25f) < 1e-4f && b.Progress[3] == 1f && b.Completed[3] && !b.Completed[0], "stations");
                var r = new NetBlock(b.Block[0], 0, b.BlockLength[0]);
                Check(r.ReadU16() == 0x2A5 && r.ReadU8() == 0x1D && r.ReadU8() == 2 && r.ReadU8() == SkillWire.Ref(0, 1) && r.ReadU8() == SkillWire.Ref(0, 4)
                      && Math.Abs(r.ReadUnit16(360f) - 271.5f) < .01f && r.ReadU8() == 0, "block 0 fields, then nothing");
                Check(b.BlockLength[2] == PawnRushNetState.BlockBytes && b.Block[2][31] == 32 && b.BlockLength[1] == 0, "a full block and an empty one");
                var copy = new PawnRushNetState(); copy.CopyFrom(b);
                // R297: a written state's array is reused for the next one of its length, so compare with a copy.
                var sent = (byte[])bytes.Clone();
                Check(copy.Write(42UL).SequenceEqual(sent), "copy writes the same bytes");
                Check(!PawnRushNetState.Read(bytes, 43UL, b), "another match");
                var cut = new byte[bytes.Length - 1]; Array.Copy(bytes, cut, cut.Length);
                Check(!PawnRushNetState.Read(cut, 42UL, b), "short packet");
                var longer = new byte[bytes.Length + 1]; Array.Copy(bytes, longer, bytes.Length);
                Check(!PawnRushNetState.Read(longer, 42UL, b), "long packet");
                bytes[0] ^= 1; Check(!PawnRushNetState.Read(bytes, 42UL, b), "wrong magic"); });
            Test("Pawn Rush course state (CFP5) carries the pads and their choosers, the winner, the clock and the crown finishers", () => {
                var a = new PawnRushNetState { Tick = 9, First = 1, Second = 4, PadFirst = (byte)PieceKind.Knight, PadSecond = (byte)PieceKind.Queen,
                                               PadsUsed = 0x5, Winner = 1, Clock = 187.25f, FinisherCount = 3, StationCount = 4 };
                a.PadChooser[2] = SkillWire.Ref(0, 3);
                a.FinisherSeat[0] = SkillWire.Ref(1, 0); a.FinisherTime[0] = 170.04f;
                a.FinisherSeat[1] = SkillWire.Ref(1, 2); a.FinisherTime[1] = 181.5f;
                a.FinisherSeat[2] = SkillWire.Ref(0, 5); a.FinisherTime[2] = 186.96f;
                byte[] bytes = a.Write(7UL);
                Check(bytes.Length == PawnRushNetState.HeaderBytes + 4 + 3 * PawnRushNetState.FinisherBytes + 4 * PawnRushNetState.StationFixedBytes, "size " + bytes.Length);
                var b = new PawnRushNetState();
                Check(PawnRushNetState.Read(bytes, 7UL, b), "read");
                Check(b.PadFirst == (byte)PieceKind.Knight && b.PadSecond == (byte)PieceKind.Queen && b.PadsUsed == 0x5, "pads");
                Check(b.PadChooser[2] == SkillWire.Ref(0, 3) && b.PadChooser[0] == PawnRushNetState.NoChooser && b.PadChooser[3] == PawnRushNetState.NoChooser, "choosers");
                Check(b.Winner == 1 && Math.Abs(b.Clock - 187.25f) < 1e-4f, "winner and clock");
                Check(b.FinisherCount == 3 && b.FinisherSeat[1] == SkillWire.Ref(1, 2) && Math.Abs(b.FinisherTime[0] - 170f) < 0.051f
                      && Math.Abs(b.FinisherTime[2] - 187f) < 0.051f, "finishers to a tenth");
                var none = new PawnRushNetState().Write(7UL);
                Check(PawnRushNetState.Read(none, 7UL, b) && b.Winner == -1 && b.FinisherCount == 0, "a fresh state: nobody yet");
                bytes[PawnRushNetState.FinisherCountAt] = 13; Check(!PawnRushNetState.Read(bytes, 7UL, b), "more finishers than seats"); });
            Test("Pawn Rush course state (CFP6, R538): each seat's checkpoint and piece round-trip after everything else, too many are refused", () => {
                var a = new PawnRushNetState { Tick = 3, HostTimeMs = 99, StationCount = 2, PartsLength = 5, SeatCount = 3 };
                for (int k = 0; k < 5; k++) a.Parts[k] = (byte)(40 + k);
                a.SeatRef[0] = SkillWire.Ref(0, 0); a.SeatCheckpoint[0] = PawnRushNetState.CheckpointOf(int.MinValue); a.SeatPiece[0] = (byte)PieceKind.Pawn;
                a.SeatRef[1] = SkillWire.Ref(1, 4); a.SeatCheckpoint[1] = PawnRushNetState.CheckpointOf(203); a.SeatPiece[1] = (byte)PieceKind.Queen;
                a.SeatRef[2] = SkillWire.Ref(0, 5); a.SeatCheckpoint[2] = PawnRushNetState.CheckpointOf(-1); a.SeatPiece[2] = (byte)PieceKind.Rook;
                byte[] sent = (byte[])a.Write(11UL).Clone();
                Check(sent.Length == a.Bytes && sent.Length == PawnRushNetState.HeaderBytes + 2 + 2 * PawnRushNetState.StationFixedBytes + 5 + 3 * PawnRushNetState.SeatBytes, "size " + sent.Length);
                var b = new PawnRushNetState();
                Check(PawnRushNetState.Read(sent, 11UL, b) && b.SeatCount == 3 && b.PartsLength == 5 && b.Parts[4] == 44, "read");
                Check(b.SeatRef[0] == SkillWire.Ref(0, 0) && b.SeatCheckpoint[0] == PawnRushNetState.NoCheckpoint && b.SeatPiece[0] == (byte)PieceKind.Pawn, "a seat that has reached no checkpoint");
                Check(b.SeatRef[1] == SkillWire.Ref(1, 4) && b.SeatCheckpoint[1] == 203 && b.SeatPiece[1] == (byte)PieceKind.Queen && b.SeatCheckpoint[2] == -1 && b.SeatPiece[2] == (byte)PieceKind.Rook, "checkpoints and pieces");
                Check(PawnRushNetState.CheckpointOf(100000) == short.MaxValue && PawnRushNetState.CheckpointOf(int.MinValue) == PawnRushNetState.NoCheckpoint, "the checkpoint's range");
                var c = new PawnRushNetState(); c.CopyFrom(b);
                Check(c.SeatCount == 3 && c.SeatCheckpoint[1] == 203 && c.SeatPiece[2] == (byte)PieceKind.Rook, "a copy carries them");
                // Most states carry none: the same packet a seat table shorter.
                a.SeatCount = 0; byte[] bare = (byte[])a.Write(11UL).Clone();
                Check(bare.Length == sent.Length - 3 * PawnRushNetState.SeatBytes && PawnRushNetState.Read(bare, 11UL, b) && b.SeatCount == 0, "a state without the seats");
                var thirteen = (byte[])sent.Clone(); thirteen[PawnRushNetState.FinisherCountAt + 3] = 13;
                Check(!PawnRushNetState.Read(thirteen, 11UL, b), "thirteen seats");
                var cut = new byte[sent.Length - 1]; Array.Copy(sent, cut, cut.Length);
                Check(!PawnRushNetState.Read(cut, 11UL, b), "a seat byte short"); });
            Test("Pawn Rush course state (CFP7, R1131): the course eagles - section, number, seat, what it does - round-trip after the seats, too many are refused", () => {
                var a = new PawnRushNetState { Tick = 4, HostTimeMs = 50, StationCount = 2, PartsLength = 3, SeatCount = 1, EagleCount = 3 };
                a.SeatRef[0] = SkillWire.Ref(1, 2); a.SeatCheckpoint[0] = 7; a.SeatPiece[0] = (byte)PieceKind.Pawn;
                for (int k = 0; k < 3; k++) { a.EagleSlot[k] = (byte)(k == 2 ? 1 : 0); a.EagleId[k] = (byte)(10 + k); a.EagleSeat[k] = SkillWire.Ref(k % 2, k); a.EagleDoing[k] = (byte)(k + 1); }
                byte[] sent = (byte[])a.Write(12UL).Clone();
                Check(sent.Length == a.Bytes && sent.Length == PawnRushNetState.HeaderBytes + 2 + 2 * PawnRushNetState.StationFixedBytes + 3 + PawnRushNetState.SeatBytes + 3 * PawnRushNetState.EagleBytes, "size " + sent.Length);
                var b = new PawnRushNetState();
                Check(PawnRushNetState.Read(sent, 12UL, b) && b.EagleCount == 3 && b.SeatCount == 1 && b.SeatCheckpoint[0] == 7, "read");
                Check(b.EagleSlot[2] == 1 && b.EagleId[1] == 11 && b.EagleSeat[1] == SkillWire.Ref(1, 1) && b.EagleDoing[0] == 1 && b.EagleDoing[2] == 3, "each eagle");
                var c = new PawnRushNetState(); c.CopyFrom(b);
                Check(c.EagleCount == 3 && c.EagleId[2] == 12 && c.EagleDoing[1] == 2, "a copy carries them");
                a.EagleCount = 0; byte[] none = (byte[])a.Write(12UL).Clone();
                Check(none.Length == sent.Length - 3 * PawnRushNetState.EagleBytes && PawnRushNetState.Read(none, 12UL, b) && b.EagleCount == 0, "no eagles: no bytes");
                var many = (byte[])sent.Clone(); many[PawnRushNetState.FinisherCountAt + 4] = (byte)(PawnRushNetState.MaxEagles + 1);
                Check(!PawnRushNetState.Read(many, 12UL, b), "thirteen eagles");
                var cut = new byte[sent.Length - 1]; Array.Copy(sent, cut, cut.Length);
                Check(!PawnRushNetState.Read(cut, 12UL, b), "an eagle byte short"); });
            Test("Pawn Rush course state (CFP5, R508): a round's six stations and its sections' bytes round-trip, too many are refused", () => {
                var a = new PawnRushNetState { Tick = 5, HostTimeMs = 99, StationCount = 6, PadsUsed = 0x3f };
                for (int st = 0; st < 6; st++) { a.Game[st] = (sbyte)(st / 2 * 3); a.Progress[st] = st / 6f; a.Completed[st] = st == 5; a.PadChooser[st] = (byte)(st == 4 ? 7 : PawnRushNetState.NoChooser); }
                a.BlockLength[5] = 3; a.Block[5][0] = 9; a.Block[5][1] = 8; a.Block[5][2] = 7;
                a.PartsLength = 17;
                for (int k = 0; k < a.PartsLength; k++) a.Parts[k] = (byte)(200 - k);
                byte[] bytes = a.Write(11UL);
                Check(bytes.Length == a.Bytes && bytes.Length == PawnRushNetState.HeaderBytes + 6 + 6 * PawnRushNetState.StationFixedBytes + 3 + 17, "size " + bytes.Length);
                var b = new PawnRushNetState();
                Check(PawnRushNetState.Read(bytes, 11UL, b), "read");
                Check(b.StationCount == 6 && b.Game[4] == 6 && b.Completed[5] && !b.Completed[4] && Math.Abs(b.Progress[3] - .5f) < 1e-4f && b.PadsUsed == 0x3f
                      && b.PadChooser[4] == 7 && b.PadChooser[0] == PawnRushNetState.NoChooser, "six stations");
                Check(b.BlockLength[5] == 3 && b.Block[5][2] == 7, "the last station's block");
                Check(b.PartsLength == 17 && b.Parts[0] == 200 && b.Parts[16] == 184, "the sections' bytes");
                var copy = new PawnRushNetState(); copy.CopyFrom(b);
                var sent = (byte[])bytes.Clone();
                Check(copy.Write(11UL).SequenceEqual(sent), "copy writes the same bytes");
                Check(new PawnRushNetState().Write(11UL).Length == PawnRushNetState.HeaderBytes, "no stations, no parts: the header alone");
                var seven = (byte[])sent.Clone(); seven[PawnRushNetState.FinisherCountAt + 1] = 7;
                Check(!PawnRushNetState.Read(seven, 11UL, b), "seven stations");
                var cut = new byte[sent.Length - 1]; Array.Copy(sent, cut, cut.Length);
                Check(!PawnRushNetState.Read(cut, 11UL, b), "a part byte short"); });
            Test("Board (v1.0 A/G/H/I): a1 dark, h1 light, 32 of each, index and square round trips", () => {
                Check(!PawnRushBoard.IsLight(0, 1) && PawnRushBoard.IsLight(7, 1) && PawnRushBoard.IsLight(0, 8) && !PawnRushBoard.IsLight(7, 8), "corners");
                int light = 0;
                for (int f = 0; f < 8; f++)
                    for (int r = 1; r <= 8; r++)
                    {
                        if (PawnRushBoard.IsLight(f, r)) light++;
                        int i = PawnRushBoard.Index(f, r);
                        Check(PawnRushBoard.FileOf(i) == f && PawnRushBoard.RankOf(i) == r, "index " + i);
                        Check(PawnRushBoard.SquareAt(PawnRushBoard.Center(f, r), out int f2, out int r2) && f2 == f && r2 == r, "square at the middle");
                        Check(PawnRushBoard.Parse(PawnRushBoard.Name(f, r), out f2, out r2) && f2 == f && r2 == r, "name");
                    }
                Check(light == 32, "32 light squares");
                Check(Math.Abs(PawnRushBoard.Center(0, 1).V + 7.875f) < 1e-4f && Math.Abs(PawnRushBoard.Center(0, 1).U - 3.125f) < 1e-4f, "a1's middle");
                Check(!PawnRushBoard.SquareAt(new StationPoint(-9.5f, 5f), out _, out _) && !PawnRushBoard.SquareAt(new StationPoint(0f, 1.9f), out _, out _), "off the board"); });
            Test("F en passant: sixteen different offsets, capture only in the window, a function of the clock", () => {
                var offsets = new HashSet<float>();
                for (int i = 0; i < EnPassantRules.Statues; i++) offsets.Add(EnPassantRules.Offset(i));
                Check(offsets.Count == 16, "offsets " + offsets.Count);
                Check(!EnPassantRules.InWindow(.1f) && EnPassantRules.InWindow(.31f) && EnPassantRules.InWindow(1.5f) && !EnPassantRules.InWindow(1.6f)
                      && EnPassantRules.InWindow(1.6f, EnPassantRules.Grace) && !EnPassantRules.InWindow(2f, EnPassantRules.Grace) && !EnPassantRules.InWindow(10f, .15f), "window");
                Check(Math.Abs(EnPassantRules.Displacement(1f) - 2.2f) < 1e-4f && EnPassantRules.Displacement(8f) == 0f
                      && Math.Abs(EnPassantRules.Displacement(3f) - 1.1f) < 1e-3f && EnPassantRules.Displacement(0f) == 0f, "displacement");
                Check(EnPassantRules.Captures(.7f, true, 0f, 1f) && EnPassantRules.Captures(.7f, false, 5.2f, 1f) && !EnPassantRules.Captures(.7f, false, 3f, 1f)
                      && !EnPassantRules.Captures(.9f, true, 0f, 1f) && !EnPassantRules.Captures(.5f, true, 0f, 6f), "capture rule");
                var p = EnPassantRules.Position(100.0, 3); var q = EnPassantRules.Position(100.0, 3);
                Check(p.V == q.V && p.U == q.U && p.V == EnPassantRules.Columns[3], "same time, same place");
                int open = 0; for (int i = 0; i < 16; i++) if (EnPassantRules.InWindow(EnPassantRules.Phase(57.3, i))) open++;
                Check(open <= 3, "a handful open at once: " + open); });
            Test("C drawbridge rope: the spec's speeds, a lone puller never stopped", () => {
                Check(Math.Abs(DrawbridgeRope.Speed(1, 0) - .045f) < .001f && Math.Abs(DrawbridgeRope.Speed(2, 0) - .115f) < .002f
                      && Math.Abs(DrawbridgeRope.Speed(3, 0) - .199f) < .002f && Math.Abs(DrawbridgeRope.Speed(4, 0) - .292f) < .003f, "table");
                Check(Math.Abs(DrawbridgeRope.Speed(1, .5f) - .04f) < 1e-4f && DrawbridgeRope.Speed(0, .5f) == 0f && DrawbridgeRope.Speed(7.2f, 0) <= .35f, "minimum and cap");
                Check(DrawbridgeRope.Speed(1.8f, 0) > DrawbridgeRope.Speed(1, 0) * 1.8f, "sprinting pulls harder than it costs"); });
            Test("J knight's road: the pad's jump, and a piece taken by standing on its tub (R687: no dive needed)", () => {
                Check(KnightRoute.PadRadius == 1.1f && KnightRoute.Reach == 1.2f && KnightRoute.PadUp == 7f, "the pad and the reach");
                // on the piece's tub, however far from the piece itself; or within reach of the piece; else not
                Check(KnightRoute.Takes(1.8f, true) && KnightRoute.Takes(.5f, true) && KnightRoute.Takes(1.1f, false) && !KnightRoute.Takes(1.3f, false) && !KnightRoute.Takes(4f, false), "takes"); });
            Test("G king escort: a road of fifteen joined squares, 31.5 m, five turntables, ends on e8 on the board, the speed table", () => {
                Check(KingEscortPath.Connected() && KingEscortPath.Cells.Length == 15, "joined");
                Check(Math.Abs(KingEscortPath.Length - 31.5f) < .01f, "length " + KingEscortPath.Length);
                int turns = 0; for (int i = 0; i < KingEscortPath.Cells.Length; i++) if (KingEscortPath.Turns(i)) turns++;
                Check(turns == 5 && !KingEscortPath.Turns(KingEscortPath.CellIndex("e8")), "turntables " + turns);
                var p = KingEscortPath.Position(0f, out float dv, out float du);
                Check(Math.Abs(p.V - PawnRushBoard.Center(3, 1).V) < 1e-4f && dv == 0f && du == 1f, "starts on d1 going north");
                // R524: the end is e8's middle, reached going west from f8; the 1.6 m sled (half 0.8) stays on the board,
                // short of its north edge (u 20) where the team door's tunnel starts.
                var g = KingEscortPath.Position(KingEscortPath.Length, out dv, out du);
                var e8 = PawnRushBoard.Center(4, 8);
                Check(g.DistanceTo(e8) < 1e-3f && Math.Abs(dv + 1f) < 1e-4f && Math.Abs(du) < 1e-4f, "ends on e8 going west");
                Check(g.U + .8f < PawnRushBoard.U0 + PawnRushBoard.Cell * PawnRushBoard.N, "the sled stops on the board");
                Check(Math.Abs(KingEscortPath.At(KingEscortPath.Cells.Length - 1) - KingEscortPath.Length) < 1e-4f, "the last cell's s is the end");
                Check(Math.Abs(KingEscortPath.Speed(1.5f, false) - .735f) < 1e-4f && KingEscortPath.Speed(.5f, true) == .11f && KingEscortPath.Speed(9f, false) == 1.1f, "speeds");
                Check(KingEscortPath.IsSand(KingEscortPath.At(5)) && !KingEscortPath.IsSand(KingEscortPath.At(0)), "sand");
                Check(KingEscortPath.RookStop(0) < KingEscortPath.At(8) && KingEscortPath.RookStop(1) < KingEscortPath.At(12), "rooks stop the sled short"); });
            Test("B plank bridge (R528): lenient laying in the nearest free slot, the chasm, the station, the piles", () => {
                Check(PlankBridge.Slots == 10 && PlankBridge.Planks == 10 && PlankBridge.Chasm1 == 16f, "ten slots, ten planks, a 10 m chasm");
                Check(Math.Abs(PlankBridge.SlotX(0) + 1.25f) < 1e-5f && Math.Abs(PlankBridge.SlotX(1) - 1.25f) < 1e-5f && Math.Abs(PlankBridge.SlotZ(0) - 7f) < 1e-5f
                      && Math.Abs(PlankBridge.SlotZ(9) - 15f) < 1e-5f, "slot centres");
                // A carrier on the near floor 1.4 m short of the edge (hips z 4.6): the plank in front of it (1.2 m ahead) lays row 0.
                Check(PlankBridge.Snap(-.3f, 6.0f, 0) == 0 && PlankBridge.Snap(.3f, 6.0f, 0) == 1, "row 0 from the floor, the nearer column");
                Check(PlankBridge.Snap(-.3f, 5.6f, 0) == 0 && PlankBridge.Snap(0f, 5.4f, 0) == -1 && PlankBridge.Snap(2.9f, 7f, 0) == -1, "not from further, not beside the bridge");
                Check(PlankBridge.Snap(0f, 6.0f, 1) == 1 && PlankBridge.Snap(-.3f, 6.0f, 1) == -1 && PlankBridge.Snap(-1.25f, 7f, 3) == -1, "the free column (within 1.5 m), nothing when the row is laid");
                Check(PlankBridge.Snap(-1.25f, 8.6f, 3) == 2 && PlankBridge.Snap(0f, 5.0f, 0, 1.7f) == 0, "the next row from the first, a wider preview");
                Check(PlankBridge.OverChasm(0f, 7f, 0) && !PlankBridge.OverChasm(0f, 7f, 3) && PlankBridge.OverChasm(3f, 7f, 3) && !PlankBridge.OverChasm(0f, 5.9f, 0)
                      && !PlankBridge.OverChasm(0f, 16.1f, 0), "the chasm, a laid row, beside the bridge, the floors");
                Check(PlankBridge.InArea(10f, 20f) && !PlankBridge.InArea(10.5f, 3f) && !PlankBridge.InArea(0f, -.5f), "the station");
                Check(PlankBridge.InCarryArea(-11.5f, 3f) && !PlankBridge.InCarryArea(-11.7f, 3f) && PlankBridge.InCarryArea(0f, 21.5f), "held out a little further");
                Check(PlankBridge.OnPile(-8f, 3.5f) && PlankBridge.OnPile(9f, 4.3f) && !PlankBridge.OnPile(0f, 3.5f), "the piles");
                Check(PlankBridge.Count(0x3FF) == 10 && PlankBridge.Count(0x5) == 2, "counted"); });
            Test("B plank block (R528, R543): every state round-trips, a lying plank on the 0.1 m grid, 31 bytes at most", () => {
                var a = new PlankBoard();
                Check(a.Stock(0) == 5 && a.Stock(1) == 5 && a.TopOf(0) == 4 && a.TopOf(1) == 9, "two full piles");
                a.Laid = 0x3;
                a.State[4] = PlankState.Laid; a.State[9] = PlankState.Laid;
                a.State[3] = PlankState.Carried; a.Seat[3] = 7;
                a.State[8] = PlankState.Lying; a.X[8] = PlankBoard.GridX(-3.04f); a.Z[8] = PlankBoard.GridZ(4.46f); a.Turned[8] = true;
                a.State[0] = PlankState.Lying; a.X[0] = PlankBoard.GridX(9.9f); a.Z[0] = PlankBoard.GridZ(18.2f);
                var buffer = new byte[PawnRushNetState.BlockBytes];
                var w = new NetBlock(buffer, 0, buffer.Length);
                a.Write(ref w);
                Check(w.Written == 2 + 5 + 1 + 2 * 2, "bytes " + w.Written);
                var b = new PlankBoard();
                var r = new NetBlock(buffer, 0, w.Written);
                b.Read(ref r);
                Check(b.Laid == 0x3 && b.LaidCount == 2 && b.Stock(0) == 2 && b.Stock(1) == 3 && b.TopOf(0) == 2, "laid and stock");
                Check(b.State[3] == PlankState.Carried && b.Seat[3] == 7 && b.Seat[8] == PlankBoard.NoSeat, "the carrier");
                Check(b.State[8] == PlankState.Lying && b.Turned[8] && Math.Abs(b.X[8] + 3.0f) < 1e-4f && Math.Abs(b.Z[8] - 4.5f) < 1e-4f, "lying, turned, on the grid");
                Check(b.State[0] == PlankState.Lying && !b.Turned[0] && Math.Abs(b.X[0] - 9.9f) < 1e-4f && Math.Abs(b.Z[0] - 18.2f) < 1e-4f, "lying far side");
                // The worst case: every plank lying.
                var all = new PlankBoard();
                for (int i = 0; i < PlankBridge.Planks; i++) { all.State[i] = PlankState.Lying; all.X[i] = -12.8f + i; all.Z[i] = 23.5f - i; }
                var big = new NetBlock(buffer, 0, buffer.Length);
                all.Write(ref big);
                Check(big.Written == all.Bytes && all.Bytes == 27 && PlankBoard.MaxBytes <= PawnRushNetState.BlockBytes, "worst case " + big.Written);
                var back = new PlankBoard();
                var rb = new NetBlock(buffer, 0, big.Written);
                back.Read(ref rb);
                Check(Math.Abs(back.X[0] + 12.8f) < 1e-4f && Math.Abs(back.Z[0] - 23.5f) < 1e-4f && Math.Abs(back.X[9] + 3.8f) < 1e-4f, "the grid's ends");
                back.Reset();
                Check(back.Stock(0) == 5 && back.LaidCount == 0 && back.State[7] == PlankState.Pile, "reset"); });
            Test("H checkmate hunt: mate in a corner, stalemate with nowhere to go, four checks freeze, deterministic", () => {
                var hunt = new CheckmateHunt();
                foreach (var k in hunt.All) k.State = CheckmateHunt.KingState.Captured;
                var king = hunt.All[0]; king.State = CheckmateHunt.KingState.Free; king.File = 0; king.Rank = 1; king.NextTurn = 0;
                hunt.Step(.1, new[] { PawnRushBoard.Center(1, 2) }, new StationPoint[0]);
                Check(king.State == CheckmateHunt.KingState.Frozen && king.Mated, "a pawn diagonally inside mates a1");
                Check(!hunt.TryCapture(0, PawnRushBoard.Center(5, 5), true, 0f) && hunt.TryCapture(0, PawnRushBoard.Center(0, 1), true, 0f), "a dive captures a frozen king");
                // Stalemate: a1 with its three neighbours held by other kings, a pawn just off the board.
                hunt = new CheckmateHunt();
                for (int i = 0; i < 6; i++) hunt.All[i].State = CheckmateHunt.KingState.Captured;
                string[] at = { "a1", "a2", "b1", "b2" };
                for (int i = 0; i < 4; i++) { var k = hunt.All[i]; k.State = CheckmateHunt.KingState.Free; PawnRushBoard.Parse(at[i], out k.File, out k.Rank); k.NextTurn = i == 0 ? 0 : 99; }
                hunt.Step(.1, new[] { new StationPoint(-9.8f, 3f) }, new StationPoint[0]);
                Check(hunt.All[0].State == CheckmateHunt.KingState.Free && !(hunt.All[0].File == 0 && hunt.All[0].Rank == 1), "stalemate moves it away");
                // Four checks: a pawn next to the king every time its immunity is over.
                hunt = new CheckmateHunt();
                for (int i = 1; i < 6; i++) hunt.All[i].State = CheckmateHunt.KingState.Captured;
                king = hunt.All[0]; king.File = 3; king.Rank = 4; king.NextTurn = 0;
                double t = 0;
                for (int n = 0; n < 4; n++)
                {
                    var below = PawnRushBoard.Center(king.File, king.Rank); below.U -= PawnRushBoard.Cell;
                    hunt.Step(t += .05, new[] { below }, new StationPoint[0]);
                    hunt.Step(t += .3, new[] { below }, new StationPoint[0]);   // its turn comes 0.2 s after the attack
                    hunt.Step(t += 3.5, new[] { new StationPoint(9.9f, 1f) }, new StationPoint[0]);
                }
                Check(king.State == CheckmateHunt.KingState.Frozen && king.Checks == 4 && !king.Mated, "four checks freeze: " + king.Checks + " " + king.State);
                hunt.Step(t += .05, new StationPoint[0], new[] { PawnRushBoard.Center(king.File, king.Rank) });
                Check(king.State == CheckmateHunt.KingState.Free && king.Checks == 0, "an enemy frees it");
                // Same pawns in, same moves out.
                var a = new CheckmateHunt(); var b = new CheckmateHunt();
                var walk = new List<StationPoint>();
                for (int i = 0; i < 400; i++)
                {
                    var pawn = new StationPoint((float)Math.Sin(i * .05) * 7f, 11f + (float)Math.Cos(i * .037) * 8f);
                    a.Step(i * .05, new[] { pawn }, new StationPoint[0]); b.Step(i * .05, new[] { pawn }, new StationPoint[0]);
                }
                for (int i = 0; i < 6; i++) Check(CheckmateHunt.Pack(a.All[i]) == CheckmateHunt.Pack(b.All[i]), "deterministic king " + i);
                var u = new CheckmateHunt.King(); CheckmateHunt.Unpack(CheckmateHunt.Pack(a.All[2]), u);
                Check(u.File == a.All[2].File && u.Rank == a.All[2].Rank && u.Checks == a.All[2].Checks && u.State == a.All[2].State, "pack round trip"); });
            Test("H checkmate hunt: one pawn running at the nearest king finishes within ten minutes", () => {
                var hunt = new CheckmateHunt();
                var me = new StationPoint(0f, 1f);
                double t = 0; const float dt = .05f;
                while (!hunt.Done && t < 600)
                {
                    int target = -1; float best = 1e9f;
                    for (int k = 0; k < 6; k++)
                    {
                        if (hunt.All[k].State == CheckmateHunt.KingState.Captured) continue;
                        float d = PawnRushBoard.Center(hunt.All[k].File, hunt.All[k].Rank).DistanceTo(me);
                        if (d < best) { best = d; target = k; }
                    }
                    var king = hunt.All[target];
                    var goal = PawnRushBoard.Center(king.File, king.Rank);
                    float stop = king.State == CheckmateHunt.KingState.Frozen ? 0f : 1.2f;
                    float dist = goal.DistanceTo(me);
                    if (dist > stop + .01f)
                    {
                        float step = Math.Min(2.5f * dt, dist - stop);
                        me.V += (goal.V - me.V) / dist * step;
                        me.U += (goal.U - me.U) / dist * step;
                    }
                    if (king.State == CheckmateHunt.KingState.Frozen) hunt.TryCapture(target, me, true, 0f);
                    hunt.Step(t += dt, new[] { me }, new StationPoint[0]);
                }
                Check(hunt.Done, "captured " + hunt.Captured + " of 6 in 10 minutes");
                Console.WriteLine("    (one pawn caught all six kings in " + (int)t + " s)"); });
            Test("I check block: seeds 0..999 all give a position; rails off every line, escape off the new lines, same seed same position", () => {
                int doubles = 0, knights = 0, pawns = 0;
                for (int seed = 0; seed < 1000; seed++)
                {
                    var l = CheckBlockGenerator.Generate(seed);
                    Check(l.King.Rank == 7 && l.King.File >= 2 && l.King.File <= 5, "king on c7..f7, seed " + seed);
                    Check(l.Points >= CheckBlockGenerator.MinPoints && l.Points <= CheckBlockGenerator.MaxPoints, "budget " + l.Points);
                    var line = new HashSet<int>();
                    var stand = new List<int>();
                    int rails = 0;
                    foreach (var s in l.Situations)
                    {
                        stand.Add(PawnRushBoard.Index(s.From.File, s.From.Rank));
                        if (s.Kind == CheckBlockGenerator.Kind.Knight) knights++;
                        if (s.Kind == CheckBlockGenerator.Kind.Pawn) pawns++;
                        if (s.Kind != CheckBlockGenerator.Kind.Rail) continue;
                        rails++;
                        foreach (var q in l.LineSquares(s)) line.Add(PawnRushBoard.Index(q.File, q.Rank));
                        Check(l.LineSquares(s).Any(q => q.Is(s.Block.File, s.Block.Rank)), "block square on its line, seed " + seed);
                        bool diagonal = s.DirF != 0 && s.DirR != 0;
                        Check(diagonal ? (s.Shield == PieceKind.Bishop || s.Shield == PieceKind.Queen) : (s.Shield == PieceKind.Rook || s.Shield == PieceKind.Queen || s.Shield == PieceKind.Pawn), "shield moves the rail's way");
                        if (s.Attacker == PieceKind.Queen) Check(s.Shield == (diagonal ? PieceKind.Queen : PieceKind.Rook), "a queen's line needs a heavy shield");
                        if (s.Shield == PieceKind.Pawn) Check(s.Block.Rank > s.RailStart.Rank && s.Block.File == s.RailStart.File, "a pawn only pushes north");
                    }
                    Check(rails == 2 || rails == 3, "rails " + rails);
                    foreach (var s in l.Situations)
                    {
                        if (s.Kind != CheckBlockGenerator.Kind.Rail) continue;
                        Check(!line.Contains(PawnRushBoard.Index(s.RailStart.File, s.RailStart.Rank)) && !line.Contains(PawnRushBoard.Index(s.RailMid.File, s.RailMid.Rank)), "a rail square on a line, seed " + seed);
                        stand.Add(PawnRushBoard.Index(s.RailStart.File, s.RailStart.Rank)); stand.Add(PawnRushBoard.Index(s.RailMid.File, s.RailMid.Rank)); stand.Add(PawnRushBoard.Index(s.Block.File, s.Block.Rank));
                    }
                    Check(stand.Distinct().Count() == stand.Count, "two things on one square, seed " + seed);
                    if (l.Double)
                    {
                        doubles++;
                        Check(l.Escape.File != l.DoubleRook.File && Math.Abs(l.Escape.File - l.DoubleBishop.File) != Math.Abs(l.Escape.Rank - l.DoubleBishop.Rank), "escape square attacked, seed " + seed);
                        Check(Math.Abs(l.Escape.File - l.King.File) <= 1 && Math.Abs(l.Escape.Rank - l.King.Rank) <= 1, "escape next to the king");
                    }
                    var again = CheckBlockGenerator.Generate(seed);
                    Check(again.King.File == l.King.File && again.Situations.Count == l.Situations.Count && again.Double == l.Double
                          && again.Situations.Zip(l.Situations, (x, y) => x.From.Is(y.From.File, y.From.Rank) && x.Kind == y.Kind).All(ok => ok), "same seed, seed " + seed);
                }
                Check(doubles > 50 && knights > 100 && pawns > 50, "every kind comes up: double " + doubles + ", knight " + knights + ", pawn " + pawns); });
            Test("R543 scale: three to six a side, the baseline five; one or two a side play the smallest", () => {
                Check(MiniGameScale.Clamp(1) == 3 && MiniGameScale.Clamp(2) == 3 && MiniGameScale.Clamp(5) == 5 && MiniGameScale.Clamp(9) == 6, "clamp");
                Check(MiniGameScale.Workers(3) == 4 && MiniGameScale.Workers(5) == PawnRushMissions.WorkerCap && MiniGameScale.Workers(6) == 5, "who counts at once");
                // What one player has to do stays about the baseline's share (within a fifth of it).
                Func<Func<int, float>, string, bool> even = (amount, what) =>
                {
                    float share = amount(5) / 5f;
                    for (int n = 3; n <= 6; n++)
                    {
                        float mine = amount(n) / n;
                        if (mine < share * .8f || mine > share * 1.2f) throw new Exception(what + " at " + n + " a side: " + mine + " a player, baseline " + share);
                        if (n > 3 && amount(n) < amount(n - 1)) throw new Exception(what + " shrinks at " + n);
                    }
                    return true;
                };
                even(n => MiniGameScale.PaintBoard(n).CountOf(true), "A squares");
                even(n => MiniGameScale.Planks(n).Planks, "B planks");
                even(n => 1f / MiniGameScale.RopeForce(n), "C rope");
                even(n => MiniGameScale.CapstanTurns(n), "D turns");
                even(n => MiniGameScale.BellTowerCount(n) * MiniGameScale.BellTowerHeight(n), "E metres to climb");
                Check(MiniGameScale.BellTowerCount(5) * MiniGameScale.BellTowerHeight(5) == 6f + 6f + 7.5f + 7.5f + 9f + 9f, "five a side climbs the 45 m the six old towers were");
                even(n => MiniGameScale.EnPassantStatues(n), "F statues");
                even(n => MiniGameScale.KingRoadCells(n) - 1, "G steps");
                even(n => MiniGameScale.CheckmateKings(n), "H kings");
                even(n => MiniGameScale.KnightPieces(n), "J pieces");
                Check(MiniGameScale.PaintBoard(5).Count == 64 && MiniGameScale.Planks(5) == PlankLayout.Baseline && MiniGameScale.RopeForce(5) == 1f
                      && MiniGameScale.EnPassantStatues(5) == EnPassantRules.Statues && MiniGameScale.KingRoadCells(5) == KingEscortPath.Cells.Length
                      && MiniGameScale.CheckmateKings(5) == CheckmateHunt.Kings && MiniGameScale.KingSledCrew(5) == PawnRushMissions.WorkerCap, "five a side is what there was (J was rebuilt in R686)"); });
            Test("R543 A paint board: as many light squares as dark, the 8 x 8 where it was, bigger boards centred on it", () => {
                for (int n = 3; n <= 6; n++)
                {
                    var g = MiniGameScale.PaintBoard(n);
                    Check(g.CountOf(true) == g.CountOf(false) && g.CountOf(true) * 2 == g.Count, "equal halves at " + n);
                    Check(Math.Abs(g.V0 + g.V1) < 1e-4f && Math.Abs((g.U0 + g.U1) * .5f - 11f) < 1e-4f && g.U0 >= 2f - 1e-4f && g.U1 <= 20f + 1e-4f && g.HalfWidth <= 11.25f + 1e-4f, "centred, on the dais, at " + n);
                    for (int i = 0; i < g.Count; i++)
                    {
                        int f = g.FileOf(i), r = g.RankOf(i);
                        Check(g.Index(f, r) == i && g.OnBoard(f, r) && g.SquareAt(g.Center(f, r), out int f2, out int r2) && f2 == f && r2 == r, "index and square at " + n);
                    }
                    Check(g.Count <= 80, "the block's ten bytes of squares at " + n);
                }
                var eight = MiniGameScale.PaintBoard(5);
                for (int f = 0; f < 8; f++)
                    for (int r = 1; r <= 8; r++)
                        Check(eight.Index(f, r) == PawnRushBoard.Index(f, r) && eight.Center(f, r).DistanceTo(PawnRushBoard.Center(f, r)) < 1e-5f && eight.IsLight(f, r) == PawnRushBoard.IsLight(f, r), "the 8 x 8 board");
                Check(MiniGameScale.PaintBoard(3).Files == 6 && MiniGameScale.PaintBoard(4).Ranks == 6 && MiniGameScale.PaintBoard(6).Files == 10, "6 x 6, 8 x 6, 10 x 8"); });
            Test("R543 B planks: two a player over the same 10 m chasm - far rows laid from the start, or six shorter rows", () => {
                int[] planks = { 6, 8, 10, 12 };
                for (int n = 3; n <= 6; n++)
                {
                    var l = PlankLayout.For(n);
                    Check(l.Planks == planks[n - 3] && l.PerPile * 2 == l.Planks && Math.Abs(l.Chasm1 - 16f) < 1e-4f, "planks at " + n + ": " + l.Planks);
                    Check(l.Count(l.PreLaid) == l.Slots - l.Planks && l.Carried(l.PreLaid) == 0 && l.Carried(l.AllLaid) == l.Planks, "laid from the start at " + n);
                    var board = new PlankBoard(l);
                    Check(board.Laid == l.PreLaid && board.Carried == 0 && board.Stock(0) == l.PerPile && board.Stock(1) == l.PerPile && board.TopOf(1) == l.Planks - 1, "a fresh board at " + n);
                    // Every plank lying on a floor is the longest block.
                    for (int i = 0; i < l.Planks; i++) { board.State[i] = PlankState.Lying; board.X[i] = i - 5f; board.Z[i] = 20f - i; board.Turned[i] = (i & 1) != 0; }
                    board.Laid = l.PreLaid | 1;
                    var buffer = new byte[PawnRushNetState.BlockBytes];
                    var w = new NetBlock(buffer, 0, buffer.Length);
                    board.Write(ref w);
                    Check(w.Written == board.Bytes && board.Bytes <= PlankBoard.MaxBytes, "bytes at " + n + ": " + w.Written);
                    var back = new PlankBoard(l);
                    var r = new NetBlock(buffer, 0, w.Written);
                    back.Read(ref r);
                    Check(back.Laid == board.Laid && back.Carried == 1, "laid round trip at " + n);
                    for (int i = 0; i < l.Planks; i++)
                        Check(back.State[i] == PlankState.Lying && back.Turned[i] == board.Turned[i] && Math.Abs(back.X[i] - board.X[i]) < 1e-4f && Math.Abs(back.Z[i] - board.Z[i]) < 1e-4f, "plank " + i + " at " + n);
                    // A block that says nothing is laid still has the rows that were laid from the start.
                    var none = new PlankBoard(l);
                    var zero = new NetBlock(new byte[PawnRushNetState.BlockBytes], 0, 7);
                    none.Read(ref zero);
                    Check(none.Laid == l.PreLaid, "the rows laid from the start stay at " + n);
                }
                var three = PlankLayout.For(3);
                Check(three.PreLaid == 0x3C0 && !three.OverChasm(0f, 13f, three.PreLaid) && three.OverChasm(0f, 11f, three.PreLaid) && three.Snap(-1f, 13f, three.PreLaid) == -1
                      && three.Snap(-1f, 11f, three.PreLaid) == 4, "three a side: rows four and five are there");
                var six = PlankLayout.For(6);
                Check(six.Rows == 6 && Math.Abs(six.Row - 10f / 6f) < 1e-5f && six.PreLaid == 0 && Math.Abs(six.SlotZ(11) - (16f - 5f / 6f)) < 1e-4f && six.Snap(1f, 6.2f, 0) == 1
                      && six.OverChasm(0f, 15.9f, 0x3FF) && !six.OverChasm(0f, 15.9f, 0xFFF), "six a side: six rows of 1.67 m");
                Check(PlankBoard.MaxBytes == 31 && PlankBoard.MaxBytes <= PawnRushNetState.BlockBytes, "the block fits"); });
            Test("R543 C rope and D capstan: a small team's pull is worth more, a big team's less; the bars turn at 70 %", () => {
                Check(Math.Abs(DrawbridgeRope.Speed(3, 0, MiniGameScale.RopeForce(3)) - DrawbridgeRope.Speed(5, 0)) < 1e-4f, "three of three pull as five did");
                Check(DrawbridgeRope.Speed(4, 0, MiniGameScale.RopeForce(6)) < DrawbridgeRope.Speed(4, 0) && DrawbridgeRope.Speed(4, 0, MiniGameScale.RopeForce(4)) > DrawbridgeRope.Speed(4, 0), "heavier at six, lighter at four");
                Check(DrawbridgeRope.Speed(9, 0, MiniGameScale.RopeForce(3)) <= DrawbridgeRope.MaxSpeed + 1e-6f, "never faster than the rope runs");
                Check(Math.Abs(DrawbridgeRope.Speed(1, 5, MiniGameScale.RopeForce(6)) - DrawbridgeRope.MinSpeed) < 1e-6f && DrawbridgeRope.Speed(0, 0, 2f) == 0f, "one puller always gets somewhere");
                Check(Math.Abs(MiniGameScale.CapstanTurnRate - .091f) < 1e-5f && MiniGameScale.CapstanSpeedPushers == 4, "70 % of 0.13 turns a second a pusher");
                for (int n = 3; n <= 6; n++) Check(MiniGameScale.CapstanBars(n) == n, "a bar a player at " + n);
                // Five a side: six turns at the new top speed take about what eight took at the old one.
                float before = 8f / (4 * .13f), now = MiniGameScale.CapstanTurns(5) / (MiniGameScale.CapstanSpeedPushers * MiniGameScale.CapstanTurnRate);
                Check(Math.Abs(now - before) < 2f, "the baseline's time: " + before + " s -> " + now + " s"); });
            Test("R543 E bell towers: a 9 m tower a player, every top out of a dive's reach of every other, clear of the room's gallery and chandeliers", () => {
                Check(BellTowers.DiveReach(0f) > 5f && BellTowers.DiveReach(0f) < BellTowers.MinGap - .5f, "a dive's reach on the level: " + BellTowers.DiveReach(0f));
                Check(BellTowers.DiveReach(1.5f) > BellTowers.MinGap, "a top 1.5 m lower would be in reach: " + BellTowers.DiveReach(1.5f));
                for (int n = 3; n <= 6; n++)
                {
                    var towers = BellTowers.Layout(n);
                    Check(towers.Length == n, "a tower a player at " + n);
                    for (int i = 0; i < towers.Length; i++)
                    {
                        var t = towers[i];
                        float half = BellTowers.Top * .5f;
                        Check(t.Height == 9f, "9 m, every one, at " + n);
                        float south = t.U - half - (BellTowers.Storeys(t.Height) - 1) * BellTowers.Ledge;
                        Check(t.V - half >= BellTowers.WallSide - 1e-4f && t.V + half <= BellTowers.AisleSide + 1e-4f && south >= 2.5f && t.U + half <= 17.5f,
                              "off the gallery's side, inside the station, clear of the entrance band and the gate, at " + n + ": " + t.V + ", " + t.U);
                        // Nothing of a top under a chandelier: a pawn on it (its head 10 m up, higher when it jumps) would stand in the lights.
                        foreach (float cu in BellTowers.ChandelierU)
                        {
                            float dv = Math.Max(0f, Math.Abs(t.V) - half), du = Math.Max(0f, Math.Abs(t.U - cu) - half);
                            Check(t.Height + 1.3f < BellTowers.ChandelierBottom || Math.Sqrt(dv * dv + du * du) >= BellTowers.ChandelierRadius, "under a chandelier at " + n + ": " + t.V + ", " + t.U);
                        }
                        for (int k = i + 1; k < towers.Length; k++)
                            Check(BellTowers.Gap(t, towers[k]) >= BellTowers.MinGap - 1e-4f, "towers " + i + " and " + k + " at " + n + ": " + BellTowers.Gap(t, towers[k]) + " m apart");
                    }
                }
                Check(BellTowers.Storeys(7.5f) == 3 && BellTowers.Storeys(9f) == 3 && BellTowers.Storeys(6f) == 2 && BellTowers.Top == 2f, "storeys of 3 m, tops of 2 m");
                // The towers there were (v +-5; u 5, 11, 17; 6, 7.5 and 9 m) were in reach of each other: 3.6 m apart down a row's step.
                Check(new BellTowers.Tower(-5f, 17f, 9f).Height - 7.5f == 1.5f && 6f - 2.4f < BellTowers.DiveReach(1.5f), "what was wrong before"); });
            Test("R543 F en passant: ten to nineteen statues, every one its own place and its own moment", () => {
                int[] count = { 10, 13, 16, 19 };
                for (int n = 3; n <= 6; n++)
                {
                    var field = EnPassantField.For(n);
                    Check(field.Count == count[n - 3], "statues at " + n);
                    var offsets = new HashSet<float>();
                    for (int i = 0; i < field.Count; i++)
                    {
                        offsets.Add(field.Offset(i));
                        var home = field.Home(i);
                        Check(Math.Abs(home.V) <= 6.75f + 1e-4f && home.U >= 6f - 1e-4f && home.U <= 19.2f + 1e-4f && home.U - EnPassantRules.Advance >= 3.5f, "home on the floor at " + n);
                        for (int k = i + 1; k < field.Count; k++)
                        {
                            var other = field.Home(k);
                            Check(Math.Abs(other.V - home.V) >= 2.2f || Math.Abs(other.U - home.U) >= 3.3f - 1e-3f, "statues " + i + " and " + k + " apart at " + n);
                        }
                    }
                    Check(offsets.Count == field.Count, "offsets at " + n);
                }
                for (int i = 0; i < 16; i++)
                {
                    var was = new StationPoint(EnPassantRules.Columns[i % 4], EnPassantRules.Homes[i / 4]);
                    Check(EnPassantField.Baseline.Home(i).DistanceTo(was) < 1e-5f && Math.Abs(EnPassantField.Baseline.Offset(i) - ((i * 7) % 16) / 16f * 14f) < 1e-5f, "sixteen as they stood, " + i);
                }
                Check(Math.Abs(EnPassantField.For(3).Home(8).V + 2.25f) < 1e-4f && Math.Abs(EnPassantField.For(4).Home(12).V) < 1e-4f && Math.Abs(EnPassantField.For(6).Home(17).V) < 1e-4f
                      && Math.Abs(EnPassantField.For(6).HomeU(1) - 9.3f) < 1e-4f, "a short last row in the middle, five rows 3.3 m apart"); });
            Test("R686 J knight's road: two to four roads side by side, a piece a player, none of the tubs touching, the king's tub beside both gold tubs", () => {
                int[] lanes = { 2, 3, 3, 4 };
                for (int n = 3; n <= 6; n++)
                {
                    var road = KnightRoad.For(n);
                    Check(road.Lanes.Length == lanes[n - 3] && road.Squares.Length == lanes[n - 3] * 4, "roads of four tubs at " + n);
                    Check(road.Pieces == n && road.PieceKinds.Length == n && MiniGameScale.KnightPieces(n) == n, "a piece a player at " + n);
                    Check(road.Joined() && road.Spread(), "joined and apart at " + n);
                    foreach (var lane in road.Lanes) Check(lane[0][1] == '1' && lane[lane.Length - 1][1] == '7', "from rank 1 to rank 7 at " + n);
                    Check(road.SquareSize >= 2.3f && road.SquareSize <= 2.7f && 2 * PawnRushBoard.Cell - road.SquareSize >= 1.8f, "a tub's width and the water between two at " + n);
                    Check(road.SquareAt(road.Center(2)) == 2 && road.SquareAt(new StationPoint(9.9f, 10f)) < 0 && road.SquareAt(road.KingCenter) < 0 && road.OnKing(road.KingCenter), "tubs, water and the king's tub at " + n);
                    Check(road.PieceKinds[road.KingPiece] == PieceKind.King && road.PieceSquares[road.KingPiece] == KnightRoad.KingSquare && road.PieceKinds[0] == PieceKind.Pawn, "a pawn first, the king last on its own tub, at " + n);
                    for (int i = 0; i < road.KingPiece; i++) Check(Array.IndexOf(road.Squares, road.PieceSquares[i]) >= 0, "a piece on a tub of a road at " + n);
                    // every size has both gold tubs, and only they press
                    int gold = 0;
                    for (int i = 0; i < road.Squares.Length; i++) if (road.PressOf(i) >= 0) gold++;
                    Check(gold == 2 && road.PressOf(Array.IndexOf(road.Squares, "c7")) == 0 && road.PressOf(Array.IndexOf(road.Squares, "e7")) == 1 && road.PressOf(-1) < 0, "the two gold tubs at " + n);
                    // the pieces are spread: no road holds more than two, and at least two roads hold one
                    int busy = 0;
                    foreach (var lane in road.Lanes)
                    {
                        int on = 0;
                        for (int i = 0; i < road.KingPiece; i++) if (Array.IndexOf(lane, road.PieceSquares[i]) >= 0) on++;
                        Check(on <= 2, "at most two pieces on a road at " + n);
                        if (on > 0) busy++;
                    }
                    Check(busy >= 2, "pieces on two roads at least at " + n);
                }
                Check(KnightRoad.Baseline.Squares.SequenceEqual(KnightRoad.For(5).Squares) && KnightRoad.Baseline.Pieces == 5, "five a side is the baseline");
                // A gold tub holds for eight seconds after the last pawn left it; the king's tub comes up in 1.2 s, goes under in 2 s.
                // R688: a gold tub counts only while stood on (and a quarter second after), too short to cross from one
                // gold tub to the other, so the two take two players; the king's tub stays up 8 s after both were held
                Check(KnightRoad.Pressed(0f) && KnightRoad.Pressed(.25f) && !KnightRoad.Pressed(.3f) && !KnightRoad.Pressed(-1f), "pressed while stood on");
                Check(KnightRoad.PressGrace < 1f && KnightRoad.HeldUp(0f) && KnightRoad.HeldUp(8f) && !KnightRoad.HeldUp(8.1f) && !KnightRoad.HeldUp(-1f), "held up eight seconds after both");
                float raise = 0f;
                for (int i = 0; i < 60; i++) raise = KnightRoad.Raise(raise, true, .02f);
                Check(Math.Abs(raise - 1f) < 1e-4f && KnightRoad.Raise(1f, true, 5f) == 1f, "up in 1.2 s: " + raise);
                for (int i = 0; i < 50; i++) raise = KnightRoad.Raise(raise, false, .02f);
                Check(Math.Abs(raise - .5f) < 1e-3f, "half way under after a second: " + raise);
                for (int i = 0; i < 60; i++) raise = KnightRoad.Raise(raise, false, .02f);
                Check(raise == 0f && KnightRoad.RaisedEnough > .5f && KnightRoad.RaisedEnough < 1f, "under, and no further");
                // A road whose tubs touch, a king's piece not last, a piece off the roads: refused.
                Check(!new KnightRoad(new[] { new[] { "b1", "a3", "b5", "a7" }, new[] { "c1", "d3", "c5", "d7" } }, new[] { "b5", KnightRoad.KingSquare }, new[] { PieceKind.Pawn, PieceKind.King }, 2.4f).Spread(), "side by side is touching");
                bool threw = false;
                try { new KnightRoad(new[] { new[] { "d1", "c3", "d5", "c7" } }, new[] { KnightRoad.KingSquare, "d5" }, new[] { PieceKind.King, PieceKind.Pawn }, 2.4f); } catch (ArgumentException) { threw = true; }
                Check(threw, "the king's piece is the last");
                threw = false;
                try { new KnightRoad(new[] { new[] { "d1", "c3", "d5", "c7" } }, new[] { "h8", KnightRoad.KingSquare }, new[] { PieceKind.Pawn, PieceKind.King }, 2.4f); } catch (ArgumentException) { threw = true; }
                Check(threw, "a piece stands on a tub"); });
            Test("R543 G king's road: 2,000 seeds a team size - joined, never along itself, rooks and garages fit, a different road nearly every time", () => {
                Check(KingRoad.Baseline.Connected() && KingRoad.Baseline.Apart() && KingRoad.Baseline.RooksFit() && KingRoad.Baseline.TurnCount == 5, "the old road keeps the rules");
                int[] cells = { 11, 13, 15, 17 }, sand = { 2, 3, 4, 5 }, rooks = { 1, 2, 2, 3 };
                for (int n = 3; n <= 6; n++)
                {
                    var seen = new HashSet<string>();
                    int most = 0;
                    for (int seed = 0; seed < 2000; seed++)
                    {
                        var road = KingRoad.Generate(seed, n);
                        string id = string.Join("", road.Cells) + "|" + string.Join("", road.Sand) + "|" + string.Join("", road.RookCells) + string.Join("", road.RookGarages);
                        Check(road != KingRoad.Baseline, "no road for seed " + seed + " at " + n);
                        Check(road.Cells.Length == cells[n - 3] && road.Sand.Length == sand[n - 3] && road.Rooks == rooks[n - 3], "the size's numbers, seed " + seed + " at " + n + ": " + id);
                        Check(road.Cells[0] == "d1" && road.Cells[1] == "d2" && road.Cells[road.Cells.Length - 1] == "e8", "d1 north to e8, seed " + seed + ": " + id);
                        Check(road.Connected() && road.Apart(), "joined and apart, seed " + seed + ": " + id);
                        Check(road.RooksFit(), "rooks and garages, seed " + seed + ": " + id);
                        Check(road.TurnCount >= 3 && road.TurnCount <= road.Cells.Length / 3 + 1, "turns " + road.TurnCount + ", seed " + seed);
                        for (int k = 0; k < road.Rooks; k++)
                        {
                            Check(road.RookStop(k) > (k == 0 ? 0f : road.RookStop(k - 1)) && Array.IndexOf(road.Sand, road.RookCells[k]) < 0, "rook " + k + " stops the sled in turn, seed " + seed);
                            Check(Array.IndexOf(road.Sand, road.RookGarages[k]) < 0, "a garage is no sand, seed " + seed);
                        }
                        foreach (var c in road.Sand) Check(road.CellIndex(c) >= 2 && road.CellIndex(c) < road.Cells.Length - 2, "sand in the middle, seed " + seed);
                        for (int i = 1; i < road.Cells.Length; i++) Check(road.Cells[i][1] != '1', "rank 1 only at the start, seed " + seed);
                        // Files b..g only (the hall's columns and rope posts stand along a and h), a garage never on rank 1.
                        foreach (var c in road.Cells) Check(c[0] >= 'b' && c[0] <= 'g', "the road off files a and h, seed " + seed + ": " + id);
                        foreach (var c in road.RookGarages) Check(c[0] >= 'b' && c[0] <= 'g' && c[1] != '1', "a garage off files a and h and rank 1, seed " + seed + ": " + id);
                        var again = KingRoad.Generate(seed, n);
                        Check(string.Join("", again.Cells) + "|" + string.Join("", again.Sand) + "|" + string.Join("", again.RookCells) + string.Join("", again.RookGarages) == id, "same seed, same road");
                        seen.Add(id);
                        most = Math.Max(most, road.TurnCount);
                    }
                    Check(seen.Count > 250, "roads at " + n + " a side: " + seen.Count + " different in 2,000");
                    Console.WriteLine("    (" + n + " a side: " + seen.Count + " different roads in 2,000 seeds, up to " + most + " turns)");
                }
                Check(KingEscortPath.Speed(4, 0, false, 4) == 1.1f && KingEscortPath.Speed(3, 0, false, 3) == 1.1f && KingEscortPath.Speed(5, 0, false, 5) == 1.1f && KingEscortPath.Speed(9, 0, false, 5) == 1.1f, "the whole crew at full speed");
                Check(Math.Abs(KingEscortPath.Speed(2, 0, false, 4) - .85f) < 1e-5f && Math.Abs(KingEscortPath.Speed(1, 2, false, 4)) < 1e-6f && KingEscortPath.Speed(1, 0, false, 3) > KingEscortPath.Speed(1, 0, false, 4)
                      && KingEscortPath.Speed(1, 0, false, 5) < KingEscortPath.Speed(1, 0, false, 4), "lighter for three, heavier for six"); });
            Test("R543 H kings and I checks: four to seven kings on their own squares; a position for every seed at every team size", () => {
                for (int n = 3; n <= 6; n++)
                {
                    var hunt = new CheckmateHunt(MiniGameScale.CheckmateKings(n));
                    Check(hunt.Count == n + 1 && hunt.All.Length == hunt.Count && !hunt.Done, "kings at " + n);
                    var on = new HashSet<int>();
                    foreach (var k in hunt.All) { Check(!CheckmateHunt.IsPillar(k.File, k.Rank), "not on a pillar"); on.Add(PawnRushBoard.Index(k.File, k.Rank)); }
                    Check(on.Count == hunt.Count, "a square each at " + n);
                    foreach (var k in hunt.All) k.State = CheckmateHunt.KingState.Captured;
                    Check(hunt.Done && hunt.Captured == hunt.Count, "all taken at " + n);
                }
                int[] least = { 1, 2, 2, 3 }, most = { 2, 2, 3, 3 };
                float[] work = new float[4];
                for (int n = 3; n <= 6; n++)
                {
                    var budget = CheckBlockGenerator.BudgetFor(n);
                    for (int seed = 0; seed < 65536; seed += n == 5 ? 1 : 7)
                    {
                        var l = CheckBlockGenerator.Generate(seed, n);
                        int rails = l.Situations.Count(s => s.Kind == CheckBlockGenerator.Kind.Rail);
                        Check(rails >= least[n - 3] && rails <= most[n - 3] && l.Situations.Count <= 6, "lines to block at " + n + ", seed " + seed + ": " + rails);
                        Check(l.Points >= budget.MinPoints && l.Points <= budget.MaxPoints, "budget at " + n + ", seed " + seed + ": " + l.Points);
                        work[n - 3] += l.Points;
                    }
                }
                Check(work[0] / (65536 / 7 + 1) < work[1] / (65536 / 7 + 1) && work[1] / (65536 / 7 + 1) < work[2] / 65536 && work[2] / 65536 < work[3] / (65536 / 7 + 1), "more to do the bigger the team");
                Console.WriteLine("    (a position's points, 3 to 6 a side: " + (int)(work[0] / (65536 / 7 + 1)) + " / " + (int)(work[1] / (65536 / 7 + 1)) + " / " + (int)(work[2] / 65536) + " / " + (int)(work[3] / (65536 / 7 + 1)) + ")");
                for (int seed = 0; seed < 300; seed++)
                {
                    var a = CheckBlockGenerator.Generate(seed); var b = CheckBlockGenerator.Generate(seed, 5);
                    Check(a.King.File == b.King.File && a.Points == b.Points && a.Situations.Count == b.Situations.Count && a.Double == b.Double, "five a side is the position it always was, seed " + seed);
                } });
            Test("Promotion pads: two different pieces a round, the same for every seed holder, never the pawn or the king", () => {
                var seen = new HashSet<PieceKind>();
                for (int seed = 0; seed < 400; seed++)
                {
                    var d = PawnRushPromotion.Choose(seed);
                    var again = PawnRushPromotion.Choose(seed);
                    Check(d.First != d.Second, "the same piece twice, seed " + seed);
                    Check(d.First == again.First && d.Second == again.Second, "not repeatable, seed " + seed);
                    Check(PawnRushPromotion.Gives(d.First) && PawnRushPromotion.Gives(d.Second), "a piece a pad cannot give, seed " + seed);
                    seen.Add(d.First); seen.Add(d.Second);
                }
                Check(seen.Count == 4 && !seen.Contains(PieceKind.Pawn) && !seen.Contains(PieceKind.King), "all four pieces come up");
                Check(PawnRushPromotion.CanPromote(PieceKind.Pawn) && !PawnRushPromotion.CanPromote(PieceKind.Rook), "only a pawn promotes"); });
            Test("Crown platform: more than half the team's players on it at once wins", () => {
                Check(PawnRushFinish.Needed(1) == 1 && PawnRushFinish.Needed(2) == 2 && PawnRushFinish.Needed(3) == 2 && PawnRushFinish.Needed(4) == 3
                      && PawnRushFinish.Needed(5) == 3 && PawnRushFinish.Needed(6) == 4, "majorities");
                Check(PawnRushFinish.Winner(0, 3, 0, 2) == PawnRushFinish.None, "nobody");
                Check(PawnRushFinish.Winner(2, 3, 1, 2) == 0, "white 2 of 3");
                Check(PawnRushFinish.Winner(1, 3, 2, 2) == 1, "black 2 of 2");
                Check(PawnRushFinish.Winner(1, 2, 0, 3) == PawnRushFinish.None, "half is not more than half");
                Check(PawnRushFinish.Winner(3, 5, 2, 3) == 0 && PawnRushFinish.Winner(2, 3, 3, 4) == 1, "both at once: more on the platform");
                Check(PawnRushFinish.Winner(2, 3, 2, 3) == PawnRushFinish.None, "both at once, level: nobody yet");
                Check(PawnRushFinish.Winner(0, 0, 0, 3) == PawnRushFinish.None && !PawnRushFinish.Reached(1, 0), "a team with no players never wins");
                Check(PawnRushFinish.OnPlatform(2f, 0.9f, 2f) && !PawnRushFinish.OnPlatform(2.2f, 0.9f, 2.2f) && !PawnRushFinish.OnPlatform(0f, -1f, 0f)
                      && !PawnRushFinish.OnPlatform(0f, 4f, 0f), "on the platform");
                Check(PawnRushFinish.OnPlatform(3f, 0.9f, 2f, 4.25f) && !PawnRushFinish.OnPlatform(3.1f, 0.9f, 3.1f, 4.25f)
                      && !PawnRushFinish.OnPlatform(3f, 0.9f, 2f), "a wider platform (the 8.5 m throne circle)"); });
            Test("Game mode catalog: unique lobby keys, a playable default, safe lookups", () => {
                Check(GameModes.All.Select(m => m.Key).Distinct().Count() == GameModes.All.Length, "duplicate key");
                Check(GameModes.All.All(m => m.Key.Length > 0 && m.Key.Length <= 16 && m.Key.All(ch => ch >= 'a' && ch <= 'z')), "lobby keys are short lowercase words");
                Check(GameModes.Default.Playable && GameModes.Find("kingrush") == GameModes.KingRush && GameModes.KingRush.Scene == "PawnRush_Round", "default (the 폰 러쉬 match is the section round since R508; course 01 before)");
                Check(GameModes.Find("nope") == null && GameModes.Resolve("") == GameModes.Default && GameModes.IndexOf("swordfight") == 1, "lookup");
                Check(GameModes.All.All(m => m.Playable == (m.Scene.Length > 0)), "playable means a scene");
                // R965: the skill test mode (JY-skill-test-mode, "rushskilltest") went into 폰 러쉬 itself - two modes.
                Check(GameModes.All.Length == 2 && GameModes.Find("rushskilltest") == null
                      && GameModes.PawnRush("kingrush") && !GameModes.PawnRush("rushskilltest") && !GameModes.PawnRush("swordfight") && !GameModes.PawnRush(null), "the 폰 러쉬 round's modes"); });
            Test("Link simulator delays in order and drops about the configured share", () => {
                var sim=new LinkSimulator<int>(7){Profile=new LinkProfile{RoundTripMs=200}}; var got=new List<int>();
                for(int n=0;n<5;n++) sim.Push(n,n*0.01);
                sim.Release(0.099,got.Add); Check(got.Count==0,"released early");
                sim.Release(0.125,got.Add); Check(got.SequenceEqual(new[]{0,1,2}),"order/partial");
                sim.Release(1,got.Add); Check(got.Count==5&&sim.Count==0,"rest");
                var lossy=new LinkSimulator<int>(11){Profile=new LinkProfile{LossPercent=10}}; int kept=0;
                for(int n=0;n<10000;n++) if(lossy.Push(n,0)) kept++;
                Check(kept>8700&&kept<9300,"loss rate "+kept);
                Check(!new LinkProfile().Active&&LinkProfile.Presets.Skip(1).All(p=>p.Active),"presets"); });
            Test("Link simulator jitter lets later packets overtake, still releasing each once", () => {
                var sim=new LinkSimulator<int>(5){Profile=new LinkProfile{RoundTripMs=100,JitterMs=60}}; var got=new List<int>();
                for(int n=0;n<400;n++) sim.Push(n,n*0.005);
                sim.Release(10,got.Add);
                Check(got.Count==400&&got.Distinct().Count()==400,"each once");
                bool overtaken=false; for(int i=1;i<got.Count;i++) if(got[i]<got[i-1]) overtaken=true;
                Check(overtaken,"jitter reorders"); });
            Test("Skill presses: 1000 presses over 10% loss and reordering arrive exactly 1000 times (C1)", () => {
                foreach (var profile in new[]{ new LinkProfile{RoundTripMs=200,LossPercent=5,JitterMs=30}, new LinkProfile{RoundTripMs=300,LossPercent=10,JitterMs=50} })
                {
                    var link=new LinkSimulator<PressPacket>(17){Profile=profile};
                    var rng=new Random(3); byte count=0; int pressed=0, taken=0; uint seq=0, newest=0; byte consumed=0; bool first=true;
                    for(int tick=0; pressed<1000 || tick<pressed*12+600; tick++)
                    {
                        double now=tick/60.0;
                        if(pressed<1000 && rng.Next(8)==0) { count=PressCount.Add(count); pressed++; }
                        link.Push(new PressPacket{Seq=++seq,Count=count},now);
                        link.Release(now,p => {
                            if(!first && !MotionProtocol.Newer(p.Seq,newest)) return;   // an older packet overtaken: its count is stale
                            if(first) { first=false; consumed=0; }
                            newest=p.Seq; taken+=PressCount.Take(p.Count,ref consumed); });
                    }
                    link.Release(1e9,p => { if(MotionProtocol.Newer(p.Seq,newest)) { newest=p.Seq; taken+=PressCount.Take(p.Count,ref consumed); } });
                    Check(taken==1000,$"{profile}: {taken} presses for 1000");
                }
                byte wrap=255; Check(PressCount.Take(0,ref wrap)==1&&PressCount.Take(0,ref wrap)==0,"count wraps"); });
            Test("Skill moments: 1000 over 10% loss both ways, reordering and repeats are drawn exactly once each (C5)", () => {
                foreach (int loss in new[]{5,10})
                {
                    var down=new LinkSimulator<byte[]>(21){Profile=new LinkProfile{RoundTripMs=300,LossPercent=loss,JitterMs=50}};
                    var up=new LinkSimulator<ushort>(22){Profile=new LinkProfile{RoundTripMs=300,LossPercent=loss,JitterMs=50}};
                    var log=new SkillEventLog(); var inbox=new SkillEventInbox(); var drawn=new Dictionary<ushort,int>();
                    var rng=new Random(9); ushort hostAck=0; bool hostAckSet=false; int made=0; var batch=new List<SkillWireEvent>(); var packet=new SkillWirePacket(); var read=new SkillWirePacket();
                    for(int tick=0; tick<60*90; tick++)
                    {
                        double now=tick/60.0; uint ms=(uint)(tick*1000/60);
                        // Bursts: up to 6 moments at once (a rook through a crowd), 1000 in all.
                        if(made<1000 && rng.Next(6)==0) { int n=Math.Min(1000-made,1+rng.Next(6)); for(int i=0;i<n;i++) { log.Add(new SkillWireEvent{Kind=(byte)(made%17),By=1,Target=2,X=made},ms); made++; } }
                        log.Expire(ms);
                        if(tick%2==0)   // 30 Hz, like the snapshots
                        {
                            log.After(hostAckSet?hostAck:(ushort)(log.First-1),SkillWire.EventsThatFit(1011,4,2,1,999),batch);
                            packet.Clear(); packet.HostTimeMs=ms; packet.FirstSeq=log.First; packet.Events.AddRange(batch);
                            for(int i=0;i<4;i++) packet.States.Add(new SkillWireState{Pawn=(byte)i,Stage=1});
                            packet.Wires.Add(new SkillWireObject{Id=1}); packet.Wires.Add(new SkillWireObject{Id=2}); packet.Barricades.Add(new SkillWireBarricade());
                            var ms2=new System.IO.MemoryStream(); var w=new System.IO.BinaryWriter(ms2); SkillWire.Write(w,packet); w.Flush();
                            var bytes=ms2.ToArray(); Check(bytes.Length<=1011,"packet too big "+bytes.Length);
                            down.Push(bytes,now);
                        }
                        down.Release(now,b => {
                            var r=new System.IO.BinaryReader(new System.IO.MemoryStream(b)); Check(SkillWire.Read(r,b.Length,read),"read back");
                            inbox.Window(read.FirstSeq);
                            foreach(var e in read.Events) if(inbox.Accept(e.Seq)) drawn[e.Seq]=drawn.TryGetValue(e.Seq,out int c)?c+1:1; });
                        if(inbox.Started) up.Push(inbox.Acked,now);   // 60 Hz inputs carry the confirmation
                        up.Release(now,a => { if(!hostAckSet||SkillWire.Newer(a,hostAck)) { hostAck=a; hostAckSet=true; } });
                    }
                    Check(made==1000,"made all");
                    Check(drawn.Count==1000,$"loss {loss}%: drawn {drawn.Count} of 1000");
                    Check(drawn.Values.All(c=>c==1),"drawn twice");
                    for(ushort s=1;s<=1000;s++) Check(drawn.ContainsKey(s),"missed "+s);
                    // R112: the test screen's counters say the same.
                    Check(inbox.Missed==0,$"loss {loss}%: {inbox.Missed} counted as missed");
                    Check(inbox.Repeats>0,"the resends until confirmed show as repeats");
                } });
            Test("Skill moments: a late joiner starts from what is kept and gives up on what is gone", () => {
                var log=new SkillEventLog(); for(int i=0;i<30;i++) log.Add(new SkillWireEvent{Kind=1},(uint)(i*100));
                log.Expire(3000);   // older than 1.5 s are dropped: 15 left (1500..2900 ms)
                Check(log.Count==15&&log.First==16,"kept "+log.Count+" from "+log.First);
                var inbox=new SkillEventInbox(); Check(!inbox.Accept(16),"nothing before the first window");
                inbox.Window(log.First); Check(inbox.Acked==15,"starts before the first kept");
                Check(inbox.Accept(17)&&inbox.Acked==15,"a gap holds the confirmation");
                Check(inbox.Accept(16)&&inbox.Acked==17,"filled");
                Check(!inbox.Accept(16)&&!inbox.Accept(17),"repeats");
                inbox.Window(40); Check(inbox.Acked==39,"moments the host gave up on are skipped");
                Check(inbox.Accept(41)&&!inbox.Accept(30),"older than the window");
                // R112: 18..39 never came (22), and 16, 17 and 30 came again or too late (3).
                Check(inbox.Missed==22&&inbox.Repeats==3,$"counted {inbox.Missed} missed, {inbox.Repeats} repeats");
                inbox.Clear(); Check(inbox.Missed==0&&inbox.Repeats==0,"cleared"); });
            Test("Skill moments (R1134): one of a wall that stands is told for longer than the others - each client gives up on the holes between, not on it", () => {
                var log=new SkillEventLog();
                ushort wall=log.Add(new SkillWireEvent{Kind=1,KeepMs=15000},1000);
                for(uint t=1100;t<=5000;t+=100) log.Add(new SkillWireEvent{Kind=2},t);   // 2..41
                log.Expire(5000);
                Check(wall==1&&log.Count==17&&log.First==1&&log.Next==42,$"kept {log.Count} from {log.First}, next {log.Next}");
                var batch=new List<SkillWireEvent>(); log.After(0,99,batch);
                Check(batch[0].Seq==1&&batch[1].Seq==26&&batch[16].Seq==41,"the wall's, then those of the last 1.5 s");
                Check(log.FirstAfter(0)==1&&log.FirstAfter(1)==26&&log.FirstAfter(30)==31&&log.FirstAfter(41)==42,"the oldest still coming to each");
                // One that came in now: the wall's at once, confirmed; the next packet closes the hole.
                var inbox=new SkillEventInbox(); inbox.Window(log.FirstAfter(0));
                foreach(var e in batch) Check(inbox.Accept(e.Seq),"new to it");
                Check(inbox.Acked==1,"confirmed up to the hole: "+inbox.Acked);
                inbox.Window(log.FirstAfter(inbox.Acked)); Check(inbox.Acked==41,"past the hole: "+inbox.Acked);
                foreach(var e in batch) Check(!inbox.Accept(e.Seq),"none twice");
                // As the link takes them (AcceptNext): a number missing between two of a packet's is one the host has let go.
                var next=new SkillEventInbox(); next.Window(log.FirstAfter(0));
                foreach(var e in batch) Check(next.AcceptNext(e.Seq),"new to it");
                Check(next.Acked==41&&next.Missed==24,"the whole packet confirmed at once, past its hole: "+next.Acked+", "+next.Missed);
                foreach(var e in batch) Check(!next.AcceptNext(e.Seq),"none twice");
                var none=new SkillEventInbox(); Check(!none.AcceptNext(0)||none.Acked==0,"before any window");
                // One that had the wall's: not told again.
                log.After(20,99,batch); Check(batch[0].Seq==26,"not again: "+batch[0].Seq);
                log.Expire(16000); Check(log.Count==1&&log.First==1,"the wall's alone"); log.Expire(16001);
                Check(log.Count==0&&log.First==42&&log.FirstAfter(7)==42,"gone in its turn");
                // A moment a little ahead of the clock it is asked by is not old.
                log.Add(new SkillWireEvent{Kind=2},16010); log.Expire(16005); Check(log.Count==1,"not old"); });
            Test("Skill moments (R1134): a wall that went up while a client was cut off, or before another came in, reaches both once within a moment; nothing comes twice, nobody is held up", () => {
                foreach(int skip in new[]{0,65330})   // (and over the numbers' end)
                {
                    var log=new SkillEventLog(); for(int i=0;i<skip;i++) { log.Add(new SkillWireEvent{Kind=9},0); if(i%400==0) log.Expire(60000); } log.Expire(60000);
                    const uint T0=60000; const int N=3;   // 0 steady over 10% loss, 1 cut off 10.0 to 12.4 s, 2 in from 14 s
                    var down=new LinkSimulator<byte[]>[N]; var up=new LinkSimulator<ushort>[N]; var inbox=new SkillEventInbox[N]; var ack=new ushort[N]; var ackSet=new bool[N];
                    var got=new Dictionary<ushort,int>[N]; var at=new Dictionary<ushort,double>[N]; var walls=new List<ushort>(); var wallsSent=new int[N]; var rng=new Random(4);
                    var raised=new Dictionary<ushort,double>();
                    for(int c=0;c<N;c++) { down[c]=new LinkSimulator<byte[]>(31+c){Profile=new LinkProfile{RoundTripMs=60,LossPercent=c==0?10:2,JitterMs=10}}; up[c]=new LinkSimulator<ushort>(41+c){Profile=down[c].Profile}; inbox[c]=new SkillEventInbox(); got[c]=new Dictionary<ushort,int>(); at[c]=new Dictionary<ushort,double>(); }
                    var batch=new List<SkillWireEvent>(); var packet=new SkillWirePacket(); var read=new SkillWirePacket(); int most=0;
                    for(int tick=0;tick<60*32;tick++)
                    {
                        double now=tick/60.0; uint ms=T0+(uint)(tick*1000/60);
                        void Add(uint keep) { ushort n=log.Add(new SkillWireEvent{Kind=1,KeepMs=keep},ms); raised[n]=now; if(keep>0) walls.Add(n); }
                        if(rng.Next(3)==0&&now<30) for(int i=0,n=1+rng.Next(2);i<n;i++) Add(0);
                        if(tick==626||tick==650||tick==680||tick==740) Add(15000);   // three legs in the cut and the first one's end
                        bool Off(int c) => c==1&&now>=10&&now<12.4||c==2&&now<14;
                        if(tick%2==0)
                        {
                            log.Expire(ms); most=Math.Max(most,log.Count);
                            for(int c=0;c<N;c++)
                            {
                                ushort acked=ackSet[c]?ack[c]:unchecked((ushort)(log.First-1));
                                log.After(acked,12,batch); packet.Clear(); packet.HostTimeMs=ms; packet.FirstSeq=log.FirstAfter(acked); packet.Events.AddRange(batch);
                                if(Off(c)) continue;
                                foreach(var e in batch) if(walls.Contains(e.Seq)) wallsSent[c]++;
                                var m=new System.IO.MemoryStream(); var w=new System.IO.BinaryWriter(m); SkillWire.Write(w,packet); w.Flush(); down[c].Push(m.ToArray(),now);
                            }
                        }
                        for(int c=0;c<N;c++)
                        {
                            int me=c;
                            down[c].Release(now,b => {
                                if(Off(me)) return;
                                Check(SkillWire.Read(new System.IO.BinaryReader(new System.IO.MemoryStream(b)),b.Length,read),"read back"); inbox[me].Window(read.FirstSeq);
                                foreach(var e in read.Events) if(inbox[me].AcceptNext(e.Seq)) { got[me][e.Seq]=got[me].TryGetValue(e.Seq,out int g)?g+1:1; at[me][e.Seq]=now; } });
                            if(inbox[c].Started&&!Off(c)) up[c].Push(inbox[c].Acked,now);
                            up[c].Release(now,a => SkillWire.TakeAck(a,ref ack[me],ref ackSet[me]));
                        }
                    }
                    Check(walls.Count==4,"four of the walls'");
                    for(int c=0;c<N;c++)
                    {
                        Check(got[c].Values.All(n=>n==1),$"client {c}: one came twice");
                        foreach(ushort n in walls) Check(got[c].ContainsKey(n),$"client {c}: the wall's {n} never came");
                        Check(unchecked((ushort)(inbox[c].Acked+1))==log.Next,$"client {c}: held up at {inbox[c].Acked}, next {log.Next}");
                    }
                    foreach(ushort n in walls) { Check(at[1][n]<12.4+0.8,$"cut off: told at {at[1][n]:0.00}"); Check(at[2][n]<14+0.25,$"came in: told at {at[2][n]:0.00}"); Check(at[0][n]-raised[n]<0.3,$"steady: told {at[0][n]-raised[n]:0.00} s later"); }
                    // The steady one got every moment; the others only the walls' of what was over 1.5 s old.
                    Check(raised.Keys.All(n=>got[0].ContainsKey(n)),"steady: every moment");
                    Check(got[1].Keys.All(n=>at[1][n]-raised[n]<1.7||walls.Contains(n))&&got[2].Keys.All(n=>at[2][n]-raised[n]<1.7||walls.Contains(n)),"no other that old");
                    Check(wallsSent[0]<=4*8,$"steady: the walls' were sent {wallsSent[0]} times");
                    Check(most<100&&log.Count==0||log.Count<60,$"kept {most} at most");
                } });
            Test("Skill moments (R1134): on a course where three walls of five legs stand among a full match's other moments, a player who comes in has every leg within half a second, and nothing of its first seconds comes later than that", () => {
                foreach(int seed in new[]{1,2,3,4,5,6})
                {
                    // Three rooks' builds, four turns each: a leg's beginning and end, a turn's flourish between them, every leg's end again; nine other moments a second.
                    var rng=new Random(seed); var plan=new List<KeyValuePair<double,uint>>(); const double inAt=20;
                    for(int rook=0;rook<3;rook++)
                    {
                        double t=10+rook*2.6+rng.NextDouble();
                        for(int leg=0;leg<5;leg++) { plan.Add(new KeyValuePair<double,uint>(t,15000)); plan.Add(new KeyValuePair<double,uint>(t,0)); t+=0.5; plan.Add(new KeyValuePair<double,uint>(t,15000)); }
                        for(int leg=0;leg<5;leg++) plan.Add(new KeyValuePair<double,uint>(t,15000));
                    }
                    for(double t=0;t<inAt+5;t+=-Math.Log(1-rng.NextDouble())/9) plan.Add(new KeyValuePair<double,uint>(t,0));
                    plan=plan.OrderBy(p=>p.Key).ToList();
                    var log=new SkillEventLog(); var happened=new Dictionary<ushort,double>(); var standing=new HashSet<ushort>(); var got=new Dictionary<ushort,double>();
                    var down=new LinkSimulator<byte[]>(70+seed){Profile=new LinkProfile{RoundTripMs=80,LossPercent=1,JitterMs=6}}; var up=new LinkSimulator<ushort>(80+seed){Profile=down.Profile};
                    var inbox=new SkillEventInbox(); ushort ack=0; bool ackSet=false; var batch=new List<SkillWireEvent>(); var packet=new SkillWirePacket(); var read=new SkillWirePacket(); int next=0;
                    for(int tick=0;tick<60*30;tick++)
                    {
                        double now=tick/60.0; uint ms=(uint)(100000+tick*1000/60);
                        while(next<plan.Count&&plan[next].Key<=now) { ushort n=log.Add(new SkillWireEvent{Kind=1,KeepMs=plan[next].Value},ms); happened[n]=now; if(plan[next].Value>0&&now<inAt) standing.Add(n); next++; }
                        if(tick%2==0&&now>=inAt)
                        {
                            log.Expire(ms); ushort acked=ackSet?ack:unchecked((ushort)(log.First-1)); log.After(acked,16,batch);
                            packet.Clear(); packet.HostTimeMs=ms; packet.FirstSeq=log.FirstAfter(acked); packet.Events.AddRange(batch);
                            var m=new System.IO.MemoryStream(); var w=new System.IO.BinaryWriter(m); SkillWire.Write(w,packet); w.Flush(); down.Push(m.ToArray(),now);
                        }
                        down.Release(now,b => {
                            Check(SkillWire.Read(new System.IO.BinaryReader(new System.IO.MemoryStream(b)),b.Length,read),"read back"); inbox.Window(read.FirstSeq);
                            foreach(var e in read.Events) if(inbox.AcceptNext(e.Seq)) { Check(!got.ContainsKey(e.Seq),"twice"); got[e.Seq]=now; } });
                        if(inbox.Started) up.Push(inbox.Acked,now);
                        up.Release(now,a => SkillWire.TakeAck(a,ref ack,ref ackSet));
                    }
                    Check(standing.Count==45,"what stands: "+standing.Count);
                    foreach(ushort n in standing) Check(got.ContainsKey(n)&&got[n]<inAt+0.5,$"seed {seed}: a leg's {n} came {(got.ContainsKey(n)?got[n]-inAt:-1):0.00} s after it");
                    foreach(var x in happened) if(x.Value>=inAt&&x.Value<inAt+4) Check(got.ContainsKey(x.Key)&&got[x.Key]-x.Value<0.6,$"seed {seed}: {x.Key} of its first seconds {(got.ContainsKey(x.Key)?got[x.Key]-x.Value:-1):0.00} s late");
                } });
            Test("Skill moments (R1134): one told late is shown as if now up to a second, then not at all - that of something that stands on the course a while, as far on as it is, from 50 ms to its fifteen seconds", () => {
                foreach(double late in new[]{-20.0,0,16,50}) Check(!SkillEventAge.Gone(0,late)&&!SkillEventAge.Gone(15000,late)&&!SkillEventAge.CatchesUp(0,late)&&!SkillEventAge.CatchesUp(15000,late),late+" ms: on time");
                foreach(double late in new[]{51.0,500,1000}) Check(!SkillEventAge.Gone(0,late)&&!SkillEventAge.CatchesUp(0,late)&&!SkillEventAge.Gone(15000,late)&&SkillEventAge.CatchesUp(15000,late),late+" ms: a hit is drawn now, a wall as long as it is by now");
                foreach(double late in new[]{1001.0,8000,15000}) Check(SkillEventAge.Gone(0,late)&&!SkillEventAge.CatchesUp(0,late)&&!SkillEventAge.Gone(15000,late)&&SkillEventAge.CatchesUp(15000,late),late+" ms: a hit is over, a wall still told");
                Check(SkillEventAge.Gone(15000,15001)&&!SkillEventAge.CatchesUp(15000,15001),"nothing stands longer"); });
            Test("Inputs begun anew (R1134): a game that starts again counts from 1 - taken after a silence and a long way back; an overtaken packet never is", () => {
                Check(InputRestart.Is(1,36000,12)&&InputRestart.Is(1,122,1)&&InputRestart.Is(35000,36000,1),"begun anew");
                Check(!InputRestart.Is(1,121,60)&&!InputRestart.Is(35880,36000,60),"not far enough back: the numbers pass the old ones in two seconds");
                Check(!InputRestart.Is(1,36000,0.99)&&!InputRestart.Is(35000,36000,0),"heard a moment ago: overtaken");
                Check(!InputRestart.Is(36000,36000,60)&&!InputRestart.Is(36001,36000,60)&&!InputRestart.Is(uint.MaxValue,5,60),"the same or a newer one is not anew");
                // The host's own rule with it, from a match's 36,000 inputs: the new count is taken from its first packet on, whatever is lost or overtaken.
                var rng=new Random(3); uint last=36000; double at=0; int refused=0,restarts=0; var way=new List<KeyValuePair<double,uint>>();
                for(uint n=1;n<=600;n++) if(rng.Next(10)>0) way.Add(new KeyValuePair<double,uint>(9+n/60.0+rng.NextDouble()*0.05,n));
                foreach(var p in way.OrderBy(x=>x.Key)) {
                    if(!(unchecked((int)(p.Value-last))>0)) { if(!InputRestart.Is(p.Value,last,p.Key-at)) { refused++; continue; } restarts++; }
                    last=p.Value; at=p.Key; }
                Check(restarts==1&&last>=590&&refused<way.Count/2,"taken from the first: "+restarts+", "+refused+" overtaken, "+last); });
            Test("Skills packet: twelve busy pieces, twelve wires and a burst of moments fit in 1024 bytes (C12)", () => {
                const int header=4+1+8;   // the ragdoll protocol's magic, type and match id
                int fit=SkillWire.EventsThatFit(1024-header,12,12,4,999);
                Check(fit>=8,"room for at least eight moments next to everything, got "+fit);
                Check(header+SkillWire.Size(12,12,4,fit)<=1024,"over 1024");
                Check(SkillWire.Size(12,0,0,0)<1024-header,"twelve states alone");
                Check(SkillWire.StateBytes==39&&SkillWire.EventBytes==32&&SkillWire.WireBytes==20,"sizes as documented (R541: 29, 28, 18 before; JY-skill-lab 36 before the kits' second version)"); });
            Test("Skills packet round trip keeps every field within its step and rejects bad packets", () => {
                var p=new SkillWirePacket{HostTimeMs=123456,FirstSeq=65530};
                p.States.Add(new SkillWireState{Pawn=SkillWire.Ref(1,3),Stage=2,Flags=0xA5,Flags2=3,StageTime=1.234f,Cooldown=7.25f,CooldownTotal=12f,Dx=0.6f,Dy=0.8f,Px=-12.345f,Py=1.5f,Pz=33.3f,Qx=4,Qy=-0.5f,Qz=79,Target=SkillWire.Ref(0,5),Other=SkillWire.None,A=2.5f,B=25.5f,C=200,D=7,Skill=14,Cooldown2=3.3f,Cooldown3=12.7f});
                p.Wires.Add(new SkillWireObject{Id=9,Owner=SkillWire.Ref(0,1),X=3,Y=0.02f,Z=-4,Yaw=271,Age=2.5f,Flags=1,Trips=1,Along0=0.33f,Along1=0.5f,Out0=0.62f,Out1=-0.31f});
                p.Barricades.Add(new SkillWireBarricade{Index=0,Standing=false,RegrowLeft=3.4f});
                p.Events.Add(new SkillWireEvent{Seq=65531,TimeMs=123000,Mode=SkillWire.ModeRetiredQueenHill,Kind=9,By=SkillWire.Ref(1,3),Target=SkillWire.None,X=1,Y=2,Z=3,Dx=0,Dy=0,Dz=-1,Ux=-5,Uy=0,Uz=5,Count=3,Size=6.5f,Source=9});
                var ms=new System.IO.MemoryStream(); var w=new System.IO.BinaryWriter(ms); SkillWire.Write(w,p); w.Flush(); var b=ms.ToArray();
                Check(b.Length==SkillWire.Size(1,1,1,1),"length");
                var q=new SkillWirePacket(); Check(SkillWire.Read(new System.IO.BinaryReader(new System.IO.MemoryStream(b)),b.Length,q),"read");
                var s=q.States[0]; var o=q.Wires[0]; var e=q.Events[0];
                Check(s.Pawn==SkillWire.Ref(1,3)&&s.Stage==2&&s.Flags==0xA5&&s.Flags2==3&&Math.Abs(s.StageTime-1.23f)<0.006f,"state head");
                Check(Math.Abs(s.Cooldown-7.25f)<0.051f&&Math.Abs(s.CooldownTotal-12f)<0.01f&&Math.Abs(s.Dx-0.6f)<0.01f&&Math.Abs(s.Dy-0.8f)<0.01f,"state times, dir");
                Check(Math.Abs(s.Px+12.345f)<0.006f&&Math.Abs(s.Pz-33.3f)<0.006f&&Math.Abs(s.Qz-79f)<0.006f,"state points");
                Check(s.Target==SkillWire.Ref(0,5)&&s.Other==SkillWire.None&&Math.Abs(s.A-2.5f)<0.01f&&Math.Abs(s.B-25.5f)<0.01f&&s.C==200&&s.D==7,"state slots");
                Check(s.Skill==14&&Math.Abs(s.Cooldown2-3.3f)<0.051f&&Math.Abs(s.Cooldown3-12.7f)<0.051f,"the skill under way and the other slots' cooldowns (JY-skill-lab)");
                Check(o.Id==9&&Math.Abs(o.Yaw-271f)<1.5f&&Math.Abs(o.Age-2.5f)<0.006f&&Math.Abs(o.Out0-0.62f)<0.011f&&Math.Abs(o.Out1+0.31f)<0.011f&&Math.Abs(o.Along0-0.33f)<0.003f,"wire");
                Check(!q.Barricades[0].Standing&&Math.Abs(q.Barricades[0].RegrowLeft-3.4f)<0.051f,"barricade");
                Check(e.Seq==65531&&e.TimeMs==123000&&e.Mode==1&&e.Kind==9&&Math.Abs(e.Dz+1f)<0.01f&&Math.Abs(e.Ux+5f)<0.006f&&e.Count==3&&Math.Abs(e.Size-6.5f)<0.006f&&e.Source==9,"event");
                Check(SkillWire.Newer(2,65530)&&!SkillWire.Newer(65530,2),"seq wraps");
                var bad=(byte[])b.Clone(); bad[6]=99;   // 99 states
                Check(!SkillWire.Read(new System.IO.BinaryReader(new System.IO.MemoryStream(bad)),bad.Length,q),"too many states");
                Check(!SkillWire.Read(new System.IO.BinaryReader(new System.IO.MemoryStream(b,0,b.Length-1)),b.Length-1,q),"short");
                var badStage=(byte[])b.Clone(); badStage[SkillWire.HeaderBytes+1]=9;
                Check(!SkillWire.Read(new System.IO.BinaryReader(new System.IO.MemoryStream(badStage)),badStage.Length,q),"stage out of range");
                SkillWire.Place(SkillWire.Ref(1,5),out int team,out int slot); Check(team==1&&slot==5&&SkillWire.Ref(2,0)==SkillWire.None,"roster places"); });
            Test("Skills packet (R541): points far down a seven-section round come back to the millimetre (pinned at 320 m before)", () => {
                var p=new SkillWirePacket{HostTimeMs=1,FirstSeq=1};
                p.States.Add(new SkillWireState{Pawn=SkillWire.Ref(1,3),Stage=2,Px=-2000.25f,Py=15.2f,Pz=580.125f,Qx=12,Qy=-0.5f,Qz=-579.5f,Target=SkillWire.None,Other=SkillWire.None});
                p.Wires.Add(new SkillWireObject{Id=9,Owner=SkillWire.Ref(0,1),X=4.5f,Y=7f,Z=566.75f});
                p.Events.Add(new SkillWireEvent{Seq=1,TimeMs=1,Mode=SkillWire.ModeRetiredQueenHill,Kind=9,By=SkillWire.Ref(1,3),Target=SkillWire.None,X=-3,Y=15,Z=575.5f,Dz=-1,Ux=1,Uy=2,Uz=600.25f,Count=1});
                byte[] b=Through(w=>SkillWire.Write(w,p));
                var q=new SkillWirePacket(); Check(b.Length==SkillWire.Size(1,1,0,1)&&SkillWire.Read(new System.IO.BinaryReader(new System.IO.MemoryStream(b)),b.Length,q),"read");
                var s=q.States[0]; var o=q.Wires[0]; var e=q.Events[0];
                Check(Math.Abs(s.Px+2000.25f)<0.0011f&&Math.Abs(s.Pz-580.125f)<0.0011f&&Math.Abs(s.Qz+579.5f)<0.0011f&&Math.Abs(s.Py-15.2f)<0.005f,"state points");
                Check(Math.Abs(o.X-4.5f)<0.0011f&&Math.Abs(o.Z-566.75f)<0.0011f&&Math.Abs(o.Y-7f)<0.005f,"wire");
                Check(Math.Abs(e.Z-575.5f)<0.0011f&&Math.Abs(e.Uz-600.25f)<0.0011f&&Math.Abs(e.Y-15f)<0.005f,"event points"); });
            Test("Wire point (R541): a millimetre across +-8388 m and a centimetre up +-320 m; the edges, the signs, NaN", () => {
                Check(WirePoint.Bytes==8&&WirePoint.FlatSteps==8388607&&Math.Abs(WirePoint.FlatRange-8388.607f)<0.001f,"sizes");
                foreach(float m in new[]{0f,0.0004f,-0.0006f,1.5f,-1.5f,319.9f,320.5f,580.25f,-580.25f,-2000f,8388.6f,-8388.6f})
                {
                    float back=WirePoint.FromFlat(WirePoint.ToFlat(m));
                    Check(Math.Abs(back-m)<=0.0005f+Math.Abs(m)*1e-6f,"across "+m+" came back as "+back);
                }
                Check(WirePoint.ToFlat(9000f)==WirePoint.FlatSteps&&WirePoint.ToFlat(-9000f)==-WirePoint.FlatSteps&&WirePoint.ToFlat(float.NaN)==0,"across: clamped, NaN");
                Check(WirePoint.ToFlat(float.PositiveInfinity)==WirePoint.FlatSteps&&WirePoint.ToFlat(float.NegativeInfinity)==-WirePoint.FlatSteps,"across: infinities");
                foreach(float m in new[]{0f,2.8f,15f,-40f,319f,-319f})
                    Check(Math.Abs(WirePoint.FromHeight(WirePoint.ToHeight(m))-m)<0.005f,"up "+m);
                Check(WirePoint.ToHeight(400f)==short.MaxValue&&WirePoint.ToHeight(-400f)==-short.MaxValue&&WirePoint.ToHeight(float.NaN)==0,"up: clamped, NaN");
                foreach(int x in new[]{0,1,-1,32767,32768,-32768,-32769,65535,65536,-65536,580000,-400000,WirePoint.FlatSteps,-WirePoint.FlatSteps})
                {
                    byte[] bytes=Through(w=>WirePoint.Write(w,x,(short)-7,-x));
                    WirePoint.Read(new System.IO.BinaryReader(new System.IO.MemoryStream(bytes)),out int qx,out short qy,out int qz);
                    Check(bytes.Length==WirePoint.Bytes&&qx==x&&qy==-7&&qz==-x,"24 bits: "+x+" came back as "+qx+", "+qz);
                } });
            Test("Skills packet carries the Sword Fight test's moments (R121) and nothing past them", () => {
                var p=new SkillWirePacket{HostTimeMs=5000,FirstSeq=1};
                p.Events.Add(new SkillWireEvent{Seq=1,TimeMs=4990,Mode=SkillWire.ModeSwordFight,Kind=36,By=SkillWire.Ref(0,2),Target=SkillWire.Ref(1,0),X=6.5f,Y=0.4f,Z=-1,Dx=1,Count=1,Size=3.5f});
                var ms=new System.IO.MemoryStream(); var w=new System.IO.BinaryWriter(ms); SkillWire.Write(w,p); w.Flush(); var b=ms.ToArray();
                var q=new SkillWirePacket(); Check(SkillWire.Read(new System.IO.BinaryReader(new System.IO.MemoryStream(b)),b.Length,q),"read");
                var e=q.Events[0]; Check(e.Mode==SkillWire.ModeSwordFight&&e.Kind==36&&e.Target==SkillWire.Ref(1,0)&&Math.Abs(e.Size-3.5f)<0.006f&&e.TimeMs==4990,"the moment");
                var bad=(byte[])b.Clone(); bad[SkillWire.HeaderBytes+4]=3;   // a mode nobody has
                Check(!SkillWire.Read(new System.IO.BinaryReader(new System.IO.MemoryStream(bad)),bad.Length,q),"unknown mode"); });
            Test("Sword Fight state packet (R121): round trip, skill parts only when present, the budget, bad packets", () => {
                var p=new SwordWirePacket{HostTimeMs=987654,White=3,Black=12,Remaining=3599.9f,Finished=false};
                p.Fighters.Add(new SwordWireFighter{Ref=SkillWire.Ref(0,0),Team=1,Alive=true,Drawn=true,Protection=1.25f,Flash=0.16f,Wx=0.31f,Wy=-0.42f,Wz=1.234f,WRot=0xC0FFEE11u,EdgeCondition=true,Why=6,EdgeTarget=SkillWire.Ref(1,2)});
                p.Fighters.Add(new SwordWireFighter{Ref=SkillWire.Ref(1,2),Team=0,Alive=true,
                    Skill=true,Stage=3,Detail=10,SkillFlags=2,StageTime=0.37f,Cooldown=1.5f,CooldownTotal=2f,Dx=0.6f,Dz=0.8f,Px=4.5f,Py=0.01f,Pz=-6.25f,Ox=-1,Oz=2,Reach=5.95f,Wave=3.3f,Dash=2.05f,PinCandidate=SkillWire.None,Slow=1.5f,Pin=0.8f,
                    Edge=true,EdgeStage=2,EdgeDetail=12,EdgeFlags=3,EdgeTime=0.45f,EdgeCooldownTotal=16f,Carried=SkillWire.Ref(0,0),Ax=7,Az=1,Outx=1,Lx=5.6f,Lz=1.2f,Sx=6.9f,Sy=0.6f,Sz=0.4f,
                    Glow=true,Gx=7,Gz=-0.5f,GOx=1,GAz=1,GAt=6.5f,GTo=14f});
                p.Collapses.Add(new SwordWireCollapse{Id=7,By=SkillWire.Ref(1,2),X0=5,Z0=-1.5f,X1=7,Z1=1.5f,Ox=1,Az=1,Lx=7,Age=1.23f,Crack=0.8f,Open=5f});
                var ms=new System.IO.MemoryStream(); var w=new System.IO.BinaryWriter(ms); SwordWire.Write(w,p); w.Flush(); var b=ms.ToArray();
                Check(b.Length==SwordWire.Size(p)&&b.Length==SwordWire.HeaderBytes+SwordWire.BaseBytes*2+SwordWire.SkillBytes+SwordWire.EdgeBytes+SwordWire.GlowBytes+SwordWire.CollapseBytes,"length "+b.Length);
                var q=new SwordWirePacket(); Check(SwordWire.Read(new System.IO.BinaryReader(new System.IO.MemoryStream(b)),b.Length,q),"read");
                Check(q.HostTimeMs==987654&&q.White==3&&q.Black==12&&Math.Abs(q.Remaining-3599.9f)<0.06f&&!q.Finished,"header");
                var a=q.Fighters[0]; var c=q.Fighters[1]; var k=q.Collapses[0];
                Check(a.Team==1&&a.Alive&&a.Drawn&&!a.Classic&&!a.Skill&&!a.Edge&&!a.Glow&&a.EdgeCondition&&a.Why==6&&a.EdgeTarget==SkillWire.Ref(1,2),"idle fighter");
                Check(Math.Abs(a.Protection-1.25f)<0.006f&&Math.Abs(a.Flash-0.16f)<0.006f&&Math.Abs(a.Wz-1.234f)<0.0002f&&Math.Abs(a.Wy+0.42f)<0.0002f&&a.WRot==0xC0FFEE11u,"life and sword");
                Check(c.Skill&&c.Stage==3&&c.Detail==10&&c.SkillFlags==2&&Math.Abs(c.StageTime-0.37f)<0.006f&&Math.Abs(c.Cooldown-1.5f)<0.051f&&Math.Abs(c.Dx-0.6f)<0.01f&&Math.Abs(c.Pz+6.25f)<0.006f&&Math.Abs(c.Reach-5.95f)<0.026f&&Math.Abs(c.Wave-3.3f)<0.026f&&Math.Abs(c.Pin-0.8f)<0.051f,"F skill");
                Check(c.Edge&&c.EdgeStage==2&&c.EdgeDetail==12&&c.EdgeFlags==3&&Math.Abs(c.EdgeTime-0.45f)<0.006f&&Math.Abs(c.EdgeCooldownTotal-16f)<0.051f&&c.Carried==SkillWire.Ref(0,0)&&Math.Abs(c.Outx-1f)<0.01f&&Math.Abs(c.Sy-0.6f)<0.006f,"E skill");
                Check(c.Glow&&Math.Abs(c.GAt-6.5f)<0.006f&&Math.Abs(c.GTo-14f)<0.006f&&Math.Abs(c.GAz-1f)<0.01f,"glow");
                Check(k.Id==7&&Math.Abs(k.X1-7f)<0.006f&&Math.Abs(k.Z0+1.5f)<0.006f&&Math.Abs(k.Age-1.23f)<0.006f&&Math.Abs(k.Crack-0.8f)<0.051f&&Math.Abs(k.Open-5f)<0.051f,"collapse");
                Check(!SwordWire.Read(new System.IO.BinaryReader(new System.IO.MemoryStream(b,0,b.Length-1)),b.Length-1,q),"short");
                var twice=(byte[])b.Clone(); twice[SwordWire.HeaderBytes+SwordWire.BaseBytes]=twice[SwordWire.HeaderBytes];   // the second fighter's place = the first's
                Check(!SwordWire.Read(new System.IO.BinaryReader(new System.IO.MemoryStream(twice)),twice.Length,q),"a place twice");
                var stage=(byte[])b.Clone(); stage[SwordWire.HeaderBytes+SwordWire.BaseBytes*2]=7;   // the second fighter's F stage
                Check(!SwordWire.Read(new System.IO.BinaryReader(new System.IO.MemoryStream(stage)),stage.Length,q),"stage out of range");
                // The bishop's diagonal pick (SfEdge.Aim = 4) goes through; past it does not.
                var aim=(byte[])b.Clone(); aim[SwordWire.HeaderBytes+SwordWire.BaseBytes*2+SwordWire.SkillBytes]=4;   // the second fighter's E stage
                Check(SwordWire.Read(new System.IO.BinaryReader(new System.IO.MemoryStream(aim)),aim.Length,q)&&q.Fighters[1].EdgeStage==4,"E stage Aim read");
                aim[SwordWire.HeaderBytes+SwordWire.BaseBytes*2+SwordWire.SkillBytes]=5;
                Check(!SwordWire.Read(new System.IO.BinaryReader(new System.IO.MemoryStream(aim)),aim.Length,q),"E stage out of range");
                // Twelve busy fighters and six collapses fit 1024 bytes once what does not fit is left off; lives and swords always go.
                var big=new SwordWirePacket(); for(int i=0;i<12;i++) big.Fighters.Add(new SwordWireFighter{Ref=(byte)i,Alive=true,Skill=true,Edge=true,Glow=true});
                for(int i=0;i<6;i++) big.Collapses.Add(new SwordWireCollapse{Id=(byte)(i+1),X1=1,Z1=1});
                Check(SwordWire.Size(big)>1011,"over before fitting");
                SwordWire.Fit(big,1024-13); Check(SwordWire.Size(big)<=1011&&big.Fighters.Count==12&&big.Fighters[0].Skill&&big.Fighters[0].Edge&&big.Fighters[0].Glow,"fitted, the first ones whole: "+SwordWire.Size(big));
                Check(SwordWire.BaseBytes==17&&SwordWire.SkillBytes==28&&SwordWire.EdgeBytes==29&&SwordWire.GlowBytes==16&&SwordWire.CollapseBytes==26,"sizes as documented"); });
            Test("R819 skill look-back: a client's round trip and playback delay, capped, none before it reports", () => {
                Check(SkillLag.Seconds(0,0)==0f,"nothing reported yet: no look-back");
                Check(Math.Abs(SkillLag.Seconds(40,70)-(40+70+SkillLag.ExtraMs)/1000f)<1e-5f,"a home link: 40 + 70 + the averages");
                Check(Math.Abs(SkillLag.Seconds(0,70)-(70+SkillLag.ExtraMs)/1000f)<1e-5f,"a loopback link: the playback delay alone");
                Check(SkillLag.Seconds(300,160)==SkillLag.MostSeconds&&SkillLag.MostSeconds<=0.25f,"a far link stops at the cap (a dodge still counts)");
                Check(SkillLag.Seconds(-5,-5)==0f,"nonsense is no look-back");
                // a runner at the sprint speed (9.6 m/s) is this far past the picture a 40 ms / 70 ms client aimed at
                float gap=9.6f*SkillLag.Seconds(40,70); Check(gap>1.2f&&gap<1.4f,"the gap the look-back closes: "+gap); });
            Test("R819 skill trail: by time, a straight line between samples, the ends held, the oldest let go", () => {
                var t=new SkillTrail(48,9); var row=new float[9]; var got=new float[9];
                Check(!t.At(1,got)&&t.Count==0,"empty: nothing to give");
                // a piece running along x at 9.6 m/s and jumping (a 0.9 m arc over 0.86 s), 120 steps a second
                for(int i=0;i<200;i++){double time=i/120.0; for(int k=0;k<9;k++) row[k]=0f; row[0]=(float)(9.6*time); row[1]=(float)Math.Max(0,4.2*time-4.905*time*time); row[2]=k2(i); t.Add(time,row);}
                Check(t.Count==48&&Math.Abs(t.Newest-199/120.0)<1e-9&&Math.Abs(t.Oldest-152/120.0)<1e-9,"the newest 48 steps kept");
                double now=199/120.0;
                Check(t.At(now-0.1,got)&&Math.Abs(got[0]-9.6*(now-0.1))<1e-3,"0.1 s back: 0.96 m behind ("+got[0]+")");
                Check(t.At(now-0.1-1/240.0,got)&&Math.Abs(got[0]-9.6*(now-0.1-1/240.0))<1e-3,"between two steps: on the line");
                Check(t.At(now+1,got)&&Math.Abs(got[0]-9.6*now)<1e-3,"after the newest: the newest");
                Check(t.At(0,got)&&Math.Abs(got[0]-9.6*(152/120.0))<1e-3,"before the oldest: the oldest");
                t.Add(now,row); t.Add(now-1,row); Check(t.Count==48&&Math.Abs(t.Newest-now)<1e-9,"a step not after the newest is dropped");
                var u=new SkillTrail(4,1); for(int i=0;i<9;i++) u.Add(i,new float[]{i*2f});
                Check(u.At(6.5,got)&&Math.Abs(got[0]-13f)<1e-5,"a small ring wrapped twice reads in time order: "+got[0]);
                bool threw=false; try{new SkillTrail(1,9);}catch(ArgumentOutOfRangeException){threw=true;} Check(threw,"a trail needs two samples");
                float k2(int i)=>i*0.01f; });
            Test("Playback delay: 70 ms on a steady link, more as the link wobbles, never past 160 ms", () => {
                var d=new PlaybackDelay(); var rng=new Random(4);
                for(int i=0;i<300;i++) d.Arrived(1000+i*33.3+rng.NextDouble()*2,(uint)(i*33.3));
                Check(Math.Abs(d.Milliseconds-70)<0.001,"steady: "+d.Milliseconds);
                for(int i=300;i<600;i++) d.Arrived(1000+i*33.3+rng.NextDouble()*60,(uint)(i*33.3));
                Check(d.Milliseconds>95&&d.Milliseconds<=160,"wobbly: "+d.Milliseconds);
                for(int i=600;i<700;i++) d.Arrived(1000+i*33.3+rng.NextDouble()*400,(uint)(i*33.3));
                Check(d.Milliseconds==160,"capped: "+d.Milliseconds);
                d.Reset(); Check(d.Milliseconds==70,"reset");
                // Losses: one in twenty is ridden out by 70 ms; one in eight waits a snapshot more.
                var lossy=new PlaybackDelay(); var r=new Random(8); uint t=0;
                for(int i=0;i<600;i++) { t+=33; if(r.Next(20)==0) continue; lossy.Arrived(1000+t,t,0); }
                Check(lossy.Milliseconds==70,"5% loss keeps 70: "+lossy.Milliseconds);
                var bad=new PlaybackDelay(); uint t2=0, last=0; int lost=0;
                for(int i=0;i<600;i++) { t2+=33; if(i%8==7) { lost++; continue; } bad.Arrived(1000+t2,t2,lost); lost=0; last=t2; }
                Check(Math.Abs(bad.Milliseconds-103.3)<0.5,"12% loss waits one more snapshot: "+bad.Milliseconds+" share "+bad.LossShare); });
            Test("Playback delay: a 10% link (F12's worst) waits one snapshot more steadily, not on and off, and stops when the losses stop", () => {
                var d=new PlaybackDelay(); var r=new Random(3); uint t=0; int lost=0, on=0, arrivals=0, flips=0; bool was=false;
                for(int i=0;i<30*120;i++) {
                    t+=33; if(r.Next(10)==0) { lost++; continue; }
                    d.Arrived(1000+t,t,lost); lost=0;
                    if(i>30*20) { arrivals++; if(d.Lossy) on++; if(d.Lossy!=was) flips++; }
                    was=d.Lossy; }
                Check(on>arrivals*0.95&&flips<=2,"10% loss: on for "+on+" of "+arrivals+" snapshots, "+flips+" flips");
                Check(Math.Abs(d.Milliseconds-103.3)<0.5,"one more snapshot: "+d.Milliseconds);
                int offAt=-1;
                for(int i=0;i<30*20;i++) { t+=33; d.Arrived(1000+t,t,0); if(offAt<0&&!d.Lossy) offAt=i; if(offAt>=0) Check(!d.Lossy,"stays off"); }
                Check(offAt>=0&&offAt<30*10,"off within 10 s of a clean link: "+offAt+" snapshots");
                var light=new PlaybackDelay(); var r3=new Random(5); uint t3=0; int lost3=0, on3=0;
                for(int i=0;i<30*120;i++) { t3+=33; if(r3.Next(33)==0) { lost3++; continue; } light.Arrived(1000+t3,t3,lost3); lost3=0; if(light.Lossy) on3++; }
                Check(on3==0,"3% loss never waits: "+on3); });
            Test("Playback clock (R123): a host that stops a second is caught up at once, a wobbly link only drifts", () => {
                double rate; bool jumped;
                double p=PlaybackDelay.Advance(1000,1000,1070,10,out rate,out jumped);
                Check(!jumped&&rate==1&&Math.Abs(p-1010)<1e-9,"on target: one frame on at 1x");
                p=PlaybackDelay.Advance(900,1000,1070,10,out rate,out jumped);
                Check(!jumped&&rate==1.15&&Math.Abs(p-911.5)<1e-9,"100 ms behind: 1.15x, no jump");
                p=PlaybackDelay.Advance(750,1000,1070,10,out rate,out jumped);
                Check(!jumped&&rate==1.15,"exactly 250 ms behind: still catching up");
                p=PlaybackDelay.Advance(0,1000,1070,10,out rate,out jumped);
                Check(jumped&&rate==1&&Math.Abs(p-1010)<1e-9,"1 s behind: jumps to the target");
                p=PlaybackDelay.Advance(1065,1000,1070,10,out rate,out jumped);
                Check(!jumped&&rate==0.9&&p==1070,"ahead: slower, never past the newest");
                // A 30 Hz stream at 60 fps, the host stops 1 s: drawn about the delay behind again within a frame of the
                // next snapshot (it used to take about 7 s at 1.15x).
                double play=0, newest=0, worst=0; int jumps=0;
                for(int f=0;f<600;f++) {
                    double now=f*1000.0/60;
                    bool stopped=now>=4000&&now<5000;
                    if(!stopped) newest=Math.Floor(now/33.3)*33.3;
                    double target=newest-70;
                    if(play<=0) play=target;
                    play=PlaybackDelay.Advance(play,target,newest,1000.0/60,out rate,out jumped);
                    if(jumped) jumps++;
                    if(now>5100) worst=Math.Max(worst,target-play); }
                Check(jumps==1,"one jump: "+jumps);
                Check(worst<60,"behind at most "+worst.ToString("0")+" ms from 0.1 s after the stop"); });
            Test("Send schedule (R306 [1]): 30 a second at 60 fps with uneven frames, not 20-25; a slow host sends every frame; no burst after a hitch", () => {
                var r=new Random(11); var s=new SendSchedule(); int sent=0; double last=-1; int old=0;
                for(int f=0;f<600;f++) {
                    double now=f/60.0+(r.NextDouble()-0.5)*0.002;   // ten seconds of frames 1 ms early or late
                    if(s.Due(now,1.0/30)) sent++;
                    if(last<0||now-last>=1.0/30) { old++; last=now; } }   // the old "an interval since the last send"
                Check(sent>=299&&sent<=301,"30 a second: "+sent);
                Check(old<270,"the old way slipped to the next frame: "+old);
                var even=new SendSchedule(); int sixty=0;
                for(int f=0;f<600;f++) if(even.Due(f/60.0+(r.NextDouble()-0.5)*0.002,1.0/60)) sixty++;
                Check(sixty>=599&&sixty<=601,"60 a second at 60 fps, none skipped: "+sixty);
                var slow=new SendSchedule(); int slowSent=0;
                for(int f=0;f<100;f++) if(slow.Due(f*0.05,1.0/30)) slowSent++;
                Check(slowSent==100,"20 fps: every frame, "+slowSent);
                var hitch=new SendSchedule();
                for(int f=0;f<60;f++) hitch.Due(f/60.0,1.0/60);
                Check(hitch.Due(2.0,1.0/60)&&!hitch.Due(2.0,1.0/60)&&!hitch.Due(2.01,1.0/60)&&hitch.Due(2.017,1.0/60),"after a second's stop: one send, then the schedule from there"); });
            Test("Send schedule (R306 [1]): uneven frames near the rate - 5 ms, then 30 ms - keep the beat instead of every other send", () => {
                var s=new SendSchedule(); var before=new SendSchedule(); var g=new InputSendGate(); int sent=0, old=0, inputs=0; double now=0;
                for(int f=0;f<572;f++) {   // ten seconds at about 57 fps (a loopback host with four clients sent 30 of 60 a second)
                    if(s.Due(now,1.0/60)) sent++;
                    if(before.Due(now,1.0/60,0)) old++;
                    if(g.Due(now,false)) inputs++;
                    now+=f%2==0?0.005:0.030; }
                Check(sent>=520,"close to every frame: "+sent);
                Check(old<300,"the schedule before R306 started over after each late frame: "+old);
                Check(inputs>=520,"the input's slots too: "+inputs); });
            Test("Input send gate (R306 [2]): 60 a second when nothing changes, a press sent in its own frame, never over 120 a second", () => {
                var g=new InputSendGate(); int sent=0;
                for(int f=0;f<600;f++) if(g.Due(f/60.0,false)) sent++;   // 60 fps, ten seconds
                Check(sent>=599&&sent<=601,"60 a second: "+sent);
                var p=new InputSendGate(); p.Due(0,false);
                Check(!p.Due(0.005,false),"between slots, nothing new: waits");
                Check(p.Due(0.009,true),"a press 9 ms after a send goes at once");
                Check(!p.Due(0.0167,false)&&!p.Due(0.020,false)&&p.Due(0.022,false),"the next slot about an interval after it");
                var busy=new InputSendGate(); int many=0;
                for(int f=0;f<2400;f++) if(busy.Due(f/240.0,true)) many++;   // 240 fps, the input changing every frame, ten seconds
                Check(many>700&&many<=1201,"more than 60 and at most 120 a second: "+many);
                var fast=new InputSendGate(); fast.Due(0,false);
                Check(!fast.Due(0.004,true)&&fast.Due(0.009,true),"two within 1/120 s: the second waits"); });
            Test("Input change (R306 [2]): starting, stopping and turning 20 degrees are new; a turn of 10, a slower walk and the dead zone are not", () => {
                Check(InputChange.Moved(0,0,1,0)&&InputChange.Moved(1,0,0,0),"start, stop");
                Check(!InputChange.Moved(1,0,0.985f,0.174f),"10 degrees");
                Check(InputChange.Moved(1,0,0.9336f,0.3584f)&&InputChange.Moved(0,1,0.7071f,0.7071f),"21 and 45 degrees");
                Check(!InputChange.Moved(1,0,0.5f,0)&&!InputChange.Moved(0.05f,0,0,0.05f)&&!InputChange.Moved(0,0,0,0),"slower, the dead zone, standing");
                Check(InputChange.Moved(1,0,-1,0),"turned round"); });
            Test("Snapshot rate (R306 [5]): 60 a second up to six players or a small party with bots, 30 above", () => {
                Check(SnapshotRate.SnapshotBytes(4)==298&&SnapshotRate.SnapshotBytes(12)==834,"sizes as HOST_AUTHORITY §6 (R541)");
                for(int players=2;players<=6;players++) Check(SnapshotRate.Interval(players-1,players)==SnapshotRate.Fast,players+" players: 60");
                for(int players=7;players<=12;players++) Check(SnapshotRate.Interval(players-1,players)==SnapshotRate.Normal,players+" players: 30");
                Check(SnapshotRate.Interval(1,12)==SnapshotRate.Fast&&SnapshotRate.Interval(2,12)==SnapshotRate.Fast&&SnapshotRate.Interval(3,12)==SnapshotRate.Normal,"bots filling up to twelve");
                Check(SnapshotRate.Interval(0,1)==SnapshotRate.Fast,"nobody to send to"); });
            Test("Playback delay (R306 [5]): the floor is two intervals and 4 ms - 70 at 30 a second, 37 at 60; a lost snapshot waits one interval more", () => {
                var d=new PlaybackDelay(); var r=new Random(6); uint host=0;
                for(int i=0;i<600;i++) { host=(uint)Math.Round(i*1000.0/60); d.Arrived(5000+i*1000.0/60+r.NextDouble()*2,host); }
                Check(Math.Abs(d.IntervalMs-16.67)<0.3,"interval: "+d.IntervalMs);
                Check(Math.Abs(d.Milliseconds-37.33)<0.5&&Math.Abs(d.FloorMs-37.33)<0.5,"60 a second: "+d.Milliseconds);
                Check(Math.Abs(d.LeadMs-16.6)<0.6,"own pawn 16-17 ms sooner: "+d.LeadMs);
                var thirty=new PlaybackDelay();
                for(int i=0;i<300;i++) thirty.Arrived(1000+i*33.3,(uint)(i*33.3));
                Check(thirty.Milliseconds==70&&Math.Abs(thirty.IntervalMs-33.3)<0.3&&Math.Abs(thirty.LeadMs-32.7)<0.4,"30 a second: "+thirty.Milliseconds+" lead "+thirty.LeadMs);
                // The host goes from 30 to 60 a second (a player left): the floor follows within a few seconds.
                uint t=(uint)(300*33.3); double local=1000+300*33.3;
                for(int i=0;i<180;i++) { t+=(uint)(i%3==0?16:17); local+=i%3==0?16:17; thirty.Arrived(local,t); }
                Check(thirty.Milliseconds<40,"down to 60 a second's floor in 3 s: "+thirty.Milliseconds);
                // A one-second stop says nothing about the rate.
                thirty.Arrived(local+1000,t+1000); Check(thirty.IntervalMs<17.5,"a stop is not an interval: "+thirty.IntervalMs);
                // One in eight lost at 60 a second: one more snapshot is 17 ms, not 33.
                var bad=new PlaybackDelay(); uint t2=0; int lost=0;
                for(int i=0;i<1200;i++) { t2+=(uint)(i%3==0?16:17); if(i%8==7) { lost++; continue; } bad.Arrived(1000+t2,t2,lost); lost=0; }
                Check(bad.Lossy&&Math.Abs(bad.Milliseconds-54)<1,"12% lost at 60: "+bad.Milliseconds);
                bad.Reset(); Check(bad.Milliseconds==70&&Math.Abs(bad.IntervalMs-1000.0/30)<1e-9,"reset"); });
            Test("Snapshot rate (R1054): Sword Fight's budget sends its 4 v 4 at 60, 5 v 5 and up at 30; the default budget stays", () => {
                Check(7L*SnapshotRate.SnapshotBytes(8)*60==237720&&237720<=SnapshotRate.SwordBudgetBytes,"4 v 4: 232 KB/s of 256");
                for(int players=2;players<=8;players++) Check(SnapshotRate.Interval(players-1,players,SnapshotRate.SwordBudgetBytes)==SnapshotRate.Fast,players+" fighters: 60");
                for(int players=9;players<=12;players++) Check(SnapshotRate.Interval(players-1,players,SnapshotRate.SwordBudgetBytes)==SnapshotRate.Normal,players+" fighters: 30");
                Check(SnapshotRate.Interval(7,8)==SnapshotRate.Normal&&SnapshotRate.Interval(7,8,SnapshotRate.FastBudgetBytes)==SnapshotRate.Normal,"the default budget as before: 8 players at 30"); });
            Test("Fast snapshot guard (R1054): the host's line falling behind puts 60 back to 30 until 15 s after the last bad reading; one player's own link does not", () => {
                // n players; the first 'bad' of them with this ping, delivered share and 'queued' bytes waiting.
                Func<int,int,int,float,int,List<LinkLoad>> links=(n,bad,ping,delivered,queued)=>{
                    var l=new List<LinkLoad>();
                    for(int i=0;i<n;i++) l.Add(new LinkLoad{Id=(ulong)(100+i),PingMs=i<bad?ping:40,QueuedBytes=i<bad?queued:0,QueueMs=i<bad&&queued>0?200:3,Delivered=i<bad?delivered:0.99f});
                    return l; };
                var g=new FastSnapshotGuard(); double t=0;
                var calm=links(7,0,40,1f,0); var queue=links(7,4,40,0.99f,20000);
                for(int i=0;i<20;i++) Check(g.Check(t+=0.5,calm,true)==0,"calm");
                Check(!g.Slow&&g.Trips==0,"calm: 60");
                Check(g.Check(t+=0.5,queue,true)==0&&g.Check(t+=0.5,calm,true)==0&&!g.Slow,"one bad reading alone");
                Check(g.Check(t+=0.5,queue,true)==0&&g.Check(t+=0.5,queue,true)==-1&&g.Slow&&g.Trips==1&&g.Hold==15&&g.Reason.Contains("대기열"),"a queue backs up twice in a row: 30 - "+g.Reason);
                Check(g.Check(t+=0.5,queue,true)==0,"still bad");
                for(int i=0;i<29;i++) Check(g.Check(t+=0.5,calm,true)==0&&g.Slow,"held "+i);
                Check(g.Check(t+=0.5,calm,true)==1&&!g.Slow,"back to 60 15 s after the last bad reading");
                g.Check(t+=0.5,queue,true);
                Check(g.Check(t+=0.5,queue,true)==-1&&g.Hold==30,"again within a minute: held 30 s");
                for(int i=0;i<59;i++) Check(g.Check(t+=0.5,calm,true)==0,"held "+i);
                Check(g.Check(t+=0.5,calm,true)==1,"back at 30 s");
                g.Check(t+=0.5,queue,true);
                Check(g.Check(t+=0.5,queue,true)==-1&&g.Stays,"a third trip: 30 to the end of the match");
                for(int i=0;i<600;i++) Check(g.Check(t+=0.5,calm,true)==0,"stays");
                Check(g.Slow,"stays at 30");
                g.Reset(); Check(!g.Slow&&g.Trips==0&&g.Hold==15&&g.Reason=="","reset");
                var solo=new FastSnapshotGuard(); t=0;
                for(int i=0;i<6;i++) Check(solo.Check(t+=0.5,links(7,1,40,0.99f,20000),true)==0,"one player's queue is that connection's");
                // Half the players or more, or it is their own links.
                var h=new FastSnapshotGuard(); t=0;
                for(int i=0;i<4;i++) h.Check(t+=0.5,calm,true);
                var three=links(7,3,140,1f,0); var four=links(7,4,140,1f,0);
                for(int i=0;i<6;i++) Check(h.Check(t+=0.5,three,true)==0,"three of seven pings up 100 ms: their own links");
                Check(h.Check(t+=0.5,four,true)==0&&h.Check(t+=0.5,four,true)==-1&&h.Reason.Contains("핑"),"four of seven: the host's line - "+h.Reason);
                var s=new FastSnapshotGuard(); t=0;
                for(int i=0;i<12;i++) s.Check(t+=0.5,calm,true);
                var starved=links(7,4,40,0.8f,0);
                Check(s.Check(t+=0.5,starved,true)==0&&s.Check(t+=0.5,starved,true)==-1&&s.Reason.Contains("받은 비율"),"four of seven get under 90% of the packets: "+s.Reason);
                // Each player's Steam reports its share every 20 - 30 s: one from before the match or before a switch is old news.
                var stale=new FastSnapshotGuard(); t=0;
                for(int i=0;i<12;i++) Check(stale.Check(t+=0.5,starved,true)==0,"shares from before the match: no trip");
                var newer=links(7,4,40,0.85f,0); var mixed=links(7,4,40,0.8f,0);
                Check(stale.Check(t+=0.5,newer,true)==0&&stale.Check(t+=0.5,newer,true)==-1,"new reports under 90% from four of seven: 30");
                for(int i=0;i<29;i++) Check(stale.Check(t+=0.5,i<4?newer:mixed,true)==0,"held "+i);
                Check(stale.Check(t+=0.5,mixed,true)==1,"reports from before the switch, or made within 5 s of it, do not keep the hold going: 60 again at 15 s");
                var early=new FastSnapshotGuard(); t=0;
                early.Check(t+=0.5,calm,true);
                for(int i=0;i<10;i++) Check(early.Check(t+=0.5,i<5?starved:newer,true)==0,"reports in a match's first 5 s still cover the time before it");
                var lower=links(7,4,40,0.75f,0);
                Check(early.Check(t+=0.5,lower,true)==0&&early.Check(t+=0.5,lower,true)==-1,"a report after them counts: "+early.Reason);
                var one=new FastSnapshotGuard(); t=0;
                one.Check(t+=0.5,links(1,0,40,1f,0),true);
                Check(one.Check(t+=0.5,links(1,1,200,1f,0),true)==0&&one.Check(t+=0.5,links(1,1,200,1f,0),true)==-1,"one player alone: its rise counts");
                var two=new FastSnapshotGuard(); t=0;
                two.Check(t+=0.5,links(2,0,40,1f,0),true);
                for(int i=0;i<4;i++) Check(two.Check(t+=0.5,links(2,1,200,1f,0),true)==0,"one of two: not enough");
                var thirty=new FastSnapshotGuard(); t=0;
                var flood=links(9,9,40,0.99f,30000);
                for(int i=0;i<10;i++) Check(thirty.Check(t+=0.5,flood,false)==0&&!thirty.Slow,"at 30 for the budget: nothing to put back");
                Check(thirty.Check(t+=0.5,flood,true)==-1,"a line bad all along stops 60 the moment it would start");
                var unknown=new FastSnapshotGuard();
                var none=new List<LinkLoad>{new LinkLoad{Id=1,PingMs=-1,QueueMs=-1,Delivered=-1f}};
                for(int i=0;i<10;i++) Check(unknown.Check(i*0.5,none,true)==0,"numbers not known are not bad");
                var zero=new FastSnapshotGuard();
                for(int i=0;i<4;i++) Check(zero.Check(i*0.5,new List<LinkLoad>{new LinkLoad{Id=1,PingMs=0,Delivered=0f}},true)==0,"Steam's zeros before it has measured");
                var later=new List<LinkLoad>{new LinkLoad{Id=1,PingMs=120,Delivered=1f}};
                Check(zero.Check(2,later,true)==0&&zero.Check(2.5,later,true)==0&&!zero.Slow,"a zero ping is not learned as the best");
                Check(unknown.Check(6,new List<LinkLoad>(),true)==0&&unknown.Check(6.5,null,true)==0&&!unknown.Slow,"nobody to send to"); });
            Test("Snapshot rate (R1134): Pawn Rush's budget sends its whole 6 v 6 at 60, a thirteenth person watching puts it at 30; the other budgets stay", () => {
                Check(11L*SnapshotRate.SnapshotBytes(12)*60==550440&&550440<=SnapshotRate.PawnRushBudgetBytes&&SnapshotRate.PawnRushBudgetBytes==573440,"6 v 6: 538 KB/s of 560");
                for(int players=2;players<=12;players++) Check(SnapshotRate.Interval(players-1,players,SnapshotRate.PawnRushBudgetBytes)==SnapshotRate.Fast,players+" players: 60");
                for(int people=2;people<=12;people++) Check(SnapshotRate.Interval(people-1,12,SnapshotRate.PawnRushBudgetBytes)==SnapshotRate.Fast,people+" people and bots up to twelve: 60");
                for(int watching=1;watching<=4;watching++) Check(SnapshotRate.Interval(11+watching,12,SnapshotRate.PawnRushBudgetBytes)==SnapshotRate.Normal,"6 v 6 and "+watching+" watching: 30");
                Check(SnapshotRate.FastBudgetBytes==128*1024&&SnapshotRate.SwordBudgetBytes==256*1024,"the lab's, the yard's and Sword Fight's as before");
                for(int people=2;people<=6;people++) Check(SnapshotRate.Interval(people-1,people)==SnapshotRate.Fast,people+" players: the shared budget has them at 60 already"); });
            Test("Send order (R1134): every tick starts three players further on - each is sent to once a tick, takes every place equally, is never last twice running", () => {
                for(int n=1;n<=23;n++) {
                    var last=new int[n]; var place=new int[n,n]; int before=-1;
                    for(uint t=0;t<(uint)n*4;t++) {
                        var seen=new HashSet<int>();
                        for(int i=0;i<n;i++) { int p=SendOrder.At(t,i,n); Check(p>=0&&p<n&&seen.Add(p),n+" players, tick "+t+": each once"); place[p,i]++; if(i==n-1) { last[p]++; Check(n==1||p!=before,n+" players: last twice running"); before=p; } }
                    }
                    for(int p=0;p<n;p++) { Check(last[p]==4,n+" players: last once a round"); for(int i=0;i<n;i++) Check(place[p,i]==4,"every place alike"); }
                    for(int i=0;i<n;i++) Check(SendOrder.At(0,i,n)==i,"tick 0: the list's own order"); }
                Check(SendOrder.Step(11)==3&&SendOrder.Step(10)==3&&SendOrder.Step(3)==4&&SendOrder.Step(9)==4&&SendOrder.Step(6)==5&&SendOrder.Step(12)==5&&SendOrder.Step(2)==3&&SendOrder.Step(1)==1&&SendOrder.Step(0)==1&&SendOrder.Step(-1)==1,"three places, or the next that shares nothing with the count");
                // The last four places of eleven lost every tick (a thin line's queue full): nobody misses more than two in a row.
                var row=new int[11]; int most=0; for(uint t=0;t<400;t++) for(int i=0;i<11;i++) { int p=SendOrder.At(t,i,11); row[p]=i>=7?row[p]+1:0; most=Math.Max(most,row[p]); }
                Check(most==2,"four of eleven lost: "+most+" in a row");
                for(uint t=uint.MaxValue-12;t!=5;t++) { var seen=new HashSet<int>(); for(int i=0;i<11;i++) Check(seen.Add(SendOrder.At(t,i,11)),"the tick wrapping round"); Check(seen.Count==11,"all of them"); }
                Check(SendOrder.At(7,3,0)==0&&SendOrder.At(7,-2,5)==SendOrder.At(7,0,5),"nobody, an odd place"); });
            Test("Skills' turn (R1134): at 60 a second by Pawn Rush's budget the skills and the course state take turns, 30 a second each; a new moment, a slow host or any other match sends them every time", () => {
                foreach(double fps in new[]{30.0,36,45,60,75,100,144,240}) {
                    var turn=new SkillsTurn(); var snapshots=new SendSchedule(); var states=new SendSchedule(); var rng=new Random(7);
                    int ticks=0, skills=0, both=0; double lastSkills=-1, longest=0;
                    for(double t=1;t<21;t+=1/fps*(1+(rng.NextDouble()-0.5)*0.04)) {
                        if(!snapshots.Due(t,SnapshotRate.Fast)) continue;
                        ticks++;
                        bool state=states.Due(t,1.0/30), skill=turn.Due(t,true,state,5);
                        Check(state||skill,fps+" fps: something always follows the snapshot");
                        if(skill) { if(lastSkills>0) longest=Math.Max(longest,t-lastSkills); lastSkills=t; skills++; if(state) both++; } }
                    Check(skills/20.0>=Math.Min(28.5,ticks/20.0-0.1),fps+" fps: "+(skills/20.0)+" skills' packets a second of "+(ticks/20.0));
                    Check(longest<0.05,fps+" fps: "+longest*1000+" ms without one");
                    if(fps>=59) Check(skills<ticks*(fps==75?0.72:0.53)&&both<ticks*(fps==75?0.22:0.02),fps+" fps: "+skills+" of "+ticks+", "+both+" beside the state"); }
                var a=new SkillsTurn();
                Check(a.Due(1,true,true,1),"the first");
                Check(!a.Due(1.0167,true,true,1)&&a.Due(1.0167,true,false,1),"beside the state: the next tick's");
                Check(a.Due(1.034,true,true,2)&&!a.Due(1.0507,true,true,2),"a new moment goes at once, once");
                Check(a.Due(1.062,true,true,2),"25 ms since the last");
                Check(a.Due(1.063,false,true,2)&&a.Due(1.064,false,true,2),"no turns: every tick");
                a.Reset(); Check(a.Due(1.065,true,true,2),"another host: at once"); });
            Test("Jump cut (R1134): a teleport's flag is on half a second of snapshots at any rate; it is drawn as a cut once, the flagged ones after it blended", () => {
                Check(JumpCut.Snapshots(SnapshotRate.Normal)==15&&JumpCut.Snapshots(SnapshotRate.Fast)==30&&JumpCut.Snapshots(0)==30&&JumpCut.Snapshots(1)==4,"15 at 30, 30 at 60, never under the four of before");
                double fast=1000.0/60, slow=1000.0/30;
                Check(JumpCut.Cuts(false,true,300,fast)&&JumpCut.Cuts(false,true,0.1,fast)&&JumpCut.Cuts(false,true,300,2000),"where the flag begins: a cut, however far");
                Check(!JumpCut.Cuts(true,true,0.16,fast)&&!JumpCut.Cuts(true,true,1.9,fast)&&!JumpCut.Cuts(true,true,0,0),"flagged to flagged, running on: blended");
                Check(JumpCut.Cuts(true,true,40,fast)&&JumpCut.Cuts(true,true,2.5,slow)&&!JumpCut.Cuts(true,true,2.5,100),"put away a second time within the half second: a cut");
                Check(!JumpCut.Cuts(true,false,300,fast)&&!JumpCut.Cuts(false,false,300,fast)&&!JumpCut.Cuts(false,false,3.4,slow),"no flag: blended, as ever (the king's call flies at 100 m/s)");
                // Drawn: a pawn walking at 6 m/s, put 60 m away at 1 s, with every snapshot of 'burst' ms after it lost. Never between the two places.
                foreach(double hz in new[]{30.0,60.0}) foreach(int burst in new[]{0,70,140,300,450}) {
                    int flag=JumpCut.Snapshots(1/hz); double ax=0, at=0; bool aFlag=false; int left=0, cuts=0;
                    for(int i=1;i<(int)(2.2*hz);i++) {
                        double t=i*1000.0/hz; bool gone=t>=1000; double x=gone?60+(t-1000)*0.006:t*0.006;
                        if(gone&&left==0&&cuts==0&&!aFlag&&t-1000<1000.0/hz) left=flag;
                        bool flagged=left>0; if(left>0) left--;
                        if(t>=1000&&t<1000+burst) continue;
                        if(JumpCut.Cuts(aFlag,flagged,Math.Abs(x-ax),t-at)) cuts++;
                        else for(double u=0;u<=1;u+=0.1) { double shown=ax+(x-ax)*u; Check(shown<6.7||shown>59.9,hz+" a second, "+burst+" ms lost: drawn at "+shown); }
                        ax=x; at=t; aFlag=flagged; }
                    Check(cuts==1,hz+" a second, "+burst+" ms lost: "+cuts+" cuts"); } });
            Test("Fast snapshot guard (R1134), Pawn Rush's: only what it reads while they go at 60 makes a trip; then 30 until a minute without a bad reading; the second, whenever it comes, keeps the match at 30", () => {
                // Eleven players: the first 'bad' of them with this many bytes waiting.
                Func<int,List<LinkLoad>> links=bad=>{
                    var l=new List<LinkLoad>();
                    for(int i=0;i<11;i++) l.Add(new LinkLoad{Id=(ulong)(100+i),PingMs=40,QueuedBytes=i<bad?20000:0,QueueMs=i<bad?200:3,Delivered=0.99f,Lost=0f});
                    return l; };
                var calm=links(0); var queue=links(6); const double step=FastSnapshotGuard.PawnRushCheckSeconds;
                var g=FastSnapshotGuard.ForPawnRush(); double t=0;
                Check(step==0.25&&!g.Slow&&!g.Stays&&g.Hold==60&&g.Reason=="","as it starts");
                Check(g.Check(t+=step,new List<LinkLoad>(),false)==0&&g.Check(t+=step,null,false)==0&&g.Check(t+=step,null,true)==0,"nobody to send to");
                for(int i=0;i<40;i++) Check(g.Check(t+=step,queue,false)==0&&!g.Slow&&g.Trips==0,"at 30 a queue is no trip");
                Check(g.Check(t+=step,queue,true)==0&&g.Check(t+=step,calm,true)==0&&!g.Slow,"nor do those at 30 count once they go at 60: one bad reading alone");
                for(int i=0;i<240;i++) Check(g.Check(t+=step,i%2==0?calm:queue,true)==0,"a minute at 60, never two bad ones in a row");
                g.Check(t+=step,calm,true);
                Check(g.Check(t+=step,queue,true)==0&&g.Check(t+=step,queue,true)==-1&&g.Slow&&g.Trips==1&&g.Hold==60&&!g.Stays&&g.TripReason.Contains("6/11"),"half a second of it: 30 - "+g.TripReason);
                for(int i=0;i<100;i++) Check(g.Check(t+=step,calm,false)==0&&g.Slow,"held "+i);
                Check(g.Check(t+=step,queue,false)==0,"bad again");
                for(int i=0;i<239;i++) Check(g.Check(t+=step,calm,false)==0&&g.Slow,"a minute from there "+i);
                Check(g.Check(t+=step,calm,false)==1&&!g.Slow&&g.Trips==1,"the minute is over");
                for(int i=0;i<2400;i++) Check(g.Check(t+=step,calm,i>20)==0,"ten more minutes");
                g.Check(t+=step,queue,true);
                Check(g.Check(t+=step,queue,true)==-1&&g.Trips==2&&g.Stays,"a second trip, however late: 30 to the end");
                for(int i=0;i<2400;i++) Check(g.Check(t+=step,calm,false)==0&&g.Slow,"stays");
                g.Reset();
                Check(!g.Slow&&!g.Stays&&g.Trips==0&&g.Hold==60&&g.Reason==""&&g.TripReason=="","another PC hosts: from the start");
                // Sword Fight's as it was: twice a second, those at 30 count too, 15 s, and its third trip is the one that stays.
                var sword=new FastSnapshotGuard(); Check(sword.Hold==15&&FastSnapshotGuard.CheckSeconds==0.5,"Sword Fight's");
                t=0; sword.Check(t+=0.5,queue,false); sword.Check(t+=0.5,queue,false); Check(sword.Check(t+=0.5,queue,true)==-1,"a line bad all along: 30 at once");
                for(int trip=1;trip<=3;trip++) { while(sword.Slow||sword.Trips<trip) { sword.Check(t+=0.5,sword.Slow?calm:queue,true); if(sword.Stays) break; } Check(sword.Trips==trip&&sword.Stays==(trip==3),"trip "+trip); } });
            Test("Fast snapshot guard (R1134): the round trip the players' own games measure counts like Steam's ping, a player once, and a smaller rise of the ping when it stays for 2 s; Sword Fight's goes by its 80 ms alone", () => {
                // Eleven players: the first 'some' of them say 'theirs', the others 'others'; Steam's ping is 40 for all but the last 'pinged'.
                Func<int,int,int,int,int,List<LinkLoad>> links=(some,theirs,others,pinged,ping)=>{
                    var l=new List<LinkLoad>();
                    for(int i=0;i<11;i++) l.Add(new LinkLoad{Id=(ulong)(100+i),PingMs=i>=11-pinged?ping:40,QueueMs=3,Delivered=0.99f,Lost=0f,TripMs=i<some?theirs:others});
                    return l; };
                Func<FastSnapshotGuard> at60=()=>{ var g=FastSnapshotGuard.ForPawnRush(); double t=-5; for(int i=0;i<12;i++) g.Check(t+=0.25,links(0,0,60,0,0),false); g.Check(0,links(0,0,60,0,0),true); return g; };
                var a=at60();
                for(int i=1;i<20;i++) Check(a.Check(i*0.25,links(11,119,60,0,0),true)==0,"59 ms over its lowest: no trip");
                Check(a.TripReason==""&&a.Check(5,links(6,120,60,0,0),true)==0&&a.TripReason==""&&a.Check(5.25,links(6,120,60,0,0),true)==-1&&a.Reason.Contains("6/11"),"six of eleven 60 ms over theirs, Steam's ping still the same: "+a.Reason);
                string tripped=a.TripReason; Check(tripped==a.Reason,"why it went back");
                Check(a.Check(5.5,links(9,150,60,0,0),false)==0&&a.Reason.Contains("9/11")&&a.TripReason==tripped,"a bad reading while at 30 is not why: "+a.TripReason);
                var b=at60();
                for(int i=1;i<40;i++) Check(b.Check(i*0.25,links(5,900,60,0,0),true)==0,"five of eleven: their own links");
                var both=at60();
                for(int i=1;i<40;i++) { var l=links(5,900,60,0,0); for(int k=0;k<5;k++) { var x=l[k]; x.PingMs=300; l[k]=x; } Check(both.Check(i*0.25,l,true)==0,"both risen at the same five: still five"); }
                var either=at60();
                Check(either.Check(1,links(3,900,60,3,90),true)==0&&either.Check(1.25,links(3,900,60,3,90),true)==-1,"three by one, three more by the other (50 ms): six");
                var unknown=at60();
                for(int i=1;i<40;i++) Check(unknown.Check(i*0.25,links(11,0,0,0,0),true)==0,"0: not known, no round trip of 0 ms");
                Check(unknown.Check(10,links(11,119,0,0,0),true)==0&&unknown.Check(10.25,links(11,119,0,0,0),true)==0&&unknown.Check(10.5,links(11,120,0,0,0),true)==0&&unknown.Check(10.75,links(11,120,0,0,0),true)==-1,"measured from the lowest it ever was");
                // 40 ms more: not for a moment, but for two seconds.
                var slow=at60(); int at=0; for(int i=1;i<=20&&at==0;i++) if(slow.Check(i*0.25,links(0,0,60,6,80),true)<0) at=i;
                Check(at==8&&slow.TripReason.Contains("이어짐"),"six of eleven 40 ms up all along: after 2 s - "+at+" "+slow.TripReason);
                var short6=at60(); for(int i=1;i<60;i++) Check(short6.Check(i*0.25,links(0,0,60,i%7==0?5:6,80),true)==0,"six readings of it, then not: no trip");
                var less=at60(); for(int i=1;i<60;i++) Check(less.Check(i*0.25,links(0,0,60,11,79),true)==0,"39 ms: no trip");
                var sword=new FastSnapshotGuard(); sword.Check(-1,links(0,0,0,0,0),true);
                for(int i=0;i<40;i++) Check(sword.Check(i*0.5,links(0,0,0,11,119),true)==0,"Sword Fight's: 79 ms for as long as it likes");
                Check(sword.Check(20,links(0,0,0,4,120),true)==0&&sword.Check(20.5,links(0,0,0,6,120),true)==0&&sword.Check(21,links(0,0,0,6,120),true)==-1,"80 ms from six: as before"); });
            Test("Line trial (R1134): after a calm second the copies grow to everybody's snapshot twice over in 4 s, more than a second full of skills adds at 60; then the line holds that many bytes, until more players come or it trips", () => {
                // n players at 30 snapshots a second from 'from' to 'to' (s), all well; how many copies went out.
                Func<LineTrial,int,double,double,int> go=(x,n,from,to)=>{
                    int sent=0; for(int k=(int)Math.Round(from*30);k<(int)Math.Round(to*30);k++) { var l=new List<LinkLoad>(); for(int i=0;i<n;i++) l.Add(new LinkLoad{Id=(ulong)(100+i),PingMs=40,Delivered=-1f,TripMs=60,Lost=0f}); sent+=x.Step(k/30.0,n,n*SnapshotRate.SnapshotBytes(12),l); }
                    return sent; };
                int one=SnapshotRate.SnapshotBytes(12); var a=new LineTrial();
                Check(!a.Holds(1)&&!a.Ramping&&!a.GivenUp&&a.Reason=="","nothing tried yet");
                Check(go(a,11,0,1.1)==0&&a.Ramping,"a calm second first");
                int early=go(a,11,1.1,2); go(a,11,2,4); int late=go(a,11,4,5);
                Check(early>0&&early<80&&late>540&&late<=660,"copies a second, slowly more: "+early+", at the end "+late);
                Check(late*one/11.0>30*one+30*(13+SkillWire.HeaderBytes+12*SkillWire.StateBytes+SkillWire.EventBytes/2.0),"as much more as the fullest second at 60 for each: "+late*one/11);
                Check(!a.Holds(11*one)&&go(a,11,5,5.5)==0&&a.Holds(11*one)&&a.Holds(10*one)&&!a.Ramping&&a.Fails==0&&a.Voids==0,"it has passed");
                Check(!a.Holds(12*one)&&go(a,12,60,65.5)>1200&&a.Holds(12*one)&&a.Holds(11*one),"one more to send to: tried again for that");
                a.Again(); Check(!a.Holds(1),"it did not hold after all");
                Check(go(a,12,66,71.5)>1200&&a.Holds(12*one),"and passes again");
                a.Reset(); Check(!a.Holds(1)&&a.Fails==0&&a.Voids==0,"another host's line");
                var alone=new LineTrial(); Check(go(alone,1,0,5.5)>50&&alone.Holds(one),"one player alone"); });
            Test("Line trial (R1134): half the players' round trips up 20 ms, or their losses 3%, stop it at once; ten seconds later once more, and that is all", () => {
                Func<LineTrial,double,double,Func<double,int,LinkLoad>,int> go=(x,from,to,who)=>{
                    int sent=0; for(int k=(int)Math.Round(from*30);k<(int)Math.Round(to*30);k++) { var l=new List<LinkLoad>(); for(int i=0;i<11;i++) { var p=who(k/30.0,i); p.Id=(ulong)(100+i); l.Add(p); } sent+=x.Step(k/30.0,11,11*834,l); }
                    return sent; };
                Func<int,int,float,LinkLoad> says=(trip,ping,lost)=>new LinkLoad{PingMs=ping,Delivered=-1f,TripMs=trip,Lost=lost};
                Func<double,int,LinkLoad> well=(t,i)=>says(60,40,0f);
                foreach(var sign in new Func<double,int,LinkLoad>[]{ (t,i)=>says(t>=3&&i<6?80:60,40,0f), (t,i)=>says(60,t>=3&&i<6?60:40,0f), (t,i)=>says(60,40,t>=3&&i<6?0.03f:0f), (t,i)=>says(t>=3&&i<2?80:60,t>=3&&i>=2&&i<4?60:40,t>=3&&i>=9?0.03f:0f) }) {
                    var a=new LineTrial();
                    Check(go(a,0,3,sign)>0&&a.Ramping&&a.Fails==0,"growing");
                    go(a,3,3.1,sign); Check(a.Fails==1&&!a.Ramping&&!a.GivenUp&&!a.Holds(1)&&a.Reason.Contains("6/11"),"stopped within a tenth of a second: "+a.Reason);
                    Check(go(a,3.1,13,sign)==0,"nothing for ten seconds");
                    Check(go(a,13,18.7,well)>1200&&a.Holds(11*834)&&a.Voids==0,"once more, and now it has the room"); }
                var b=new LineTrial(); Func<double,int,LinkLoad> thin=(t,i)=>says(t>=3&&t<13||t>=15?90:60,40,0f);
                go(b,0,15.2,thin); Check(b.Fails==2&&b.GivenUp&&!b.Holds(1),"twice: given up");
                Check(go(b,15.2,700,well)==0&&!b.Holds(1),"to the end of the match");
                b.Reset(); Check(!b.GivenUp&&go(b,800,805.5,well)>1200&&b.Holds(1),"but another host's line is tried"); });
            Test("Line trial (R1134): it does not take a player's own link, a wobble or a host standing still for a thin line, and never runs without knowing the players", () => {
                Func<LineTrial,int,double,double,Func<double,int,LinkLoad>,int> go=(x,n,from,to,who)=>{
                    int sent=0; for(int k=(int)Math.Round(from*30);k<(int)Math.Round(to*30);k++) { var l=new List<LinkLoad>(); for(int i=0;i<n;i++) { var p=who(k/30.0,i); p.Id=(ulong)(100+i); l.Add(p); } sent+=x.Step(k/30.0,11,11*834,l); }
                    return sent; };
                Func<int,int,float,LinkLoad> says=(trip,ping,lost)=>new LinkLoad{PingMs=ping,Delivered=-1f,TripMs=trip,Lost=lost};
                Action<string,Func<double,int,LinkLoad>> passes=(what,who)=>{ var x=new LineTrial(); go(x,11,0,5.5,who); Check(x.Holds(11*834)&&x.Fails==0&&x.Voids==0,what); };
                passes("five of eleven far up: their own links",(t,i)=>says(t>=3&&i<5?500:60,t>=3&&i<5?400:40,t>=3&&i<5?0.5f:0f));
                passes("19 ms, 2%",(t,i)=>says(t>=3?79:60,t>=3?59:40,t>=3?0.02f:0f));
                passes("everybody up for one snapshot",(t,i)=>says(Math.Abs(t-3)<0.02?200:60,40,0f));
                passes("everybody up for two",(t,i)=>says(t>2.99&&t<3.05?200:60,40,0f));
                passes("a ping that wobbled in the calm second says nothing",(t,i)=>says(60,t<1?40+(int)(t*30)%2*30:90,0f));
                passes("five players' round trips all over the place",(t,i)=>says(i<5?60+(int)(t*30)%2*300:60,40,0f));
                passes("losses that were there before",(t,i)=>says(60,40,0.04f));
                // The host stands still for 0.3 s: everybody's round trip goes up with it.
                var stood=new LineTrial(); Func<double,int,LinkLoad> after=(t,i)=>says(t>=3&&t<3.6?250:60,40,0f);
                go(stood,11,0,3,after); Check(stood.Ramping,"growing"); go(stood,11,3.3,10,after);
                Check(stood.Fails==0&&stood.Voids==1&&stood.Holds(11*834),"void, and over again: "+stood.Voids);
                Action<string,Func<double,int,LinkLoad>> never=(what,who)=>{ var x=new LineTrial(); Check(go(x,11,0,60,who)==0&&!x.Holds(1)&&x.Fails==0,what); };
                never("nobody's round trip steady",(t,i)=>says(60+(int)(t*30)%2*30,40,0f));
                never("six of eleven not heard",(t,i)=>says(i<6?0:60,40,0f));
                never("a line that loses 6% already",(t,i)=>says(60,40,0.06f));
                var few=new LineTrial(); Check(go(few,10,0,60,(t,i)=>says(60,40,0f))==0&&!few.Holds(1),"one of the eleven not connected");
                // Everybody's PC stops as the shared start comes, 1.5 s before it: told of it, the trial begins anew; untold it is the line's.
                Func<double,int,LinkLoad> start=(t,i)=>says(t>=3.1&&t<3.4?130:60,40,0f);
                foreach(bool told in new[]{true,false}) {
                    var x=new LineTrial(); go(x,11,0,3,start); Check(x.Ramping,"growing"); if(told) x.Anew(); Check(x.Ramping==!told&&x.Voids==(told?1:0),"stopped at once: "+x.Voids);
                    go(x,11,3,3.4,start); Check(x.Fails==(told?0:1),(told?"told":"not told")+": "+x.Fails);
                    if(told) { Check(go(x,11,3.4,4.3,start)==0&&!x.Ramping,"another calm second first"); go(x,11,4.3,10.2,start); Check(x.Holds(11*834)&&x.Fails==0&&x.Voids==1,"and through"); x.Anew(); Check(x.Holds(11*834)&&x.Voids==1,"what has passed stays passed"); } }
                { var x=new LineTrial(); x.Anew(); Check(x.Voids==0&&!x.Ramping&&go(x,11,0,5.5,(t,i)=>says(60,40,0f))>1200&&x.Holds(1),"told before anything began"); }
                { var x=new LineTrial(); go(x,11,0,3.1,(t,i)=>says(t>=3&&i<6?80:60,40,0f)); Check(x.Fails==1,"failed"); x.Anew(); Check(go(x,11,3.1,12.9,(t,i)=>says(60,40,0f))==0&&go(x,11,12.9,18.8,(t,i)=>says(60,40,0f))>1200&&x.Holds(1),"the ten seconds after a failure stay ten"); }
                var quiet=new LineTrial(); go(quiet,11,0,3,(t,i)=>says(60,40,0f)); Check(quiet.Ramping,"growing"); go(quiet,11,3,3.1,(t,i)=>says(0,40,0f)); Check(!quiet.Ramping&&quiet.Voids==1&&quiet.Fails==0,"players gone quiet in the middle: void");
                var nobody=new LineTrial(); for(int k=0;k<200;k++) Check(nobody.Step(k/30.0,0,0,new List<LinkLoad>())==0&&nobody.Step(k/30.0,3,2502,null)==0,"nobody to send to"); });
            Test("Fast snapshot guard (R1134): what the players say they missed counts against what it was at 30 a second; not known is not bad", () => {
                Func<int,int,float,float,List<LinkLoad>> links=(n,some,theirs,others)=>{
                    var l=new List<LinkLoad>();
                    for(int i=0;i<n;i++) l.Add(new LinkLoad{Id=(ulong)(100+i),PingMs=40,QueueMs=3,Delivered=0.99f,Lost=i<some?theirs:others});
                    return l; };
                Func<List<LinkLoad>,FastSnapshotGuard> at60=before=>{ var g=FastSnapshotGuard.ForPawnRush(); double t=-5; for(int i=0;i<12;i++) g.Check(t+=0.25,before,false); g.Check(0,before,true); return g; };
                var a=at60(links(11,0,0f,0f));
                for(int i=1;i<20;i++) Check(a.Check(i*0.25,links(11,11,0.09f,0f),true)==0,"9% more: no trip");
                Check(a.Check(5,links(11,6,0.11f,0f),true)==0&&a.Check(5.25,links(11,6,0.11f,0f),true)==-1&&a.Reason.Contains("놓친"),"six of eleven miss 11%: the host's line - "+a.Reason);
                var b=at60(links(11,0,0f,0f));
                for(int i=1;i<40;i++) Check(b.Check(i*0.25,links(11,5,0.9f,0f),true)==0,"five of eleven: their own links");
                var wireless=at60(links(11,11,0.12f,0f));
                for(int i=1;i<40;i++) Check(wireless.Check(i*0.25,links(11,11,0.15f,0f),true)==0,"12% missed at 30 as well: a wireless that loses at any rate");
                Check(wireless.Check(10,links(11,11,0.23f,0f),true)==0&&wireless.Check(10.25,links(11,11,0.23f,0f),true)==-1,"11 points more than at 30: a trip");
                var settling=at60(links(11,11,0.4f,0f));   // the loading's burst still in the average as 60 starts
                for(int i=1;i<20;i++) Check(settling.Check(i*0.25,links(11,11,Math.Max(0f,0.4f-i*0.05f),0f),true)==0,"falling: no trip");
                Check(settling.Check(5,links(11,11,0.11f,0f),true)==0&&settling.Check(5.25,links(11,11,0.11f,0f),true)==-1,"measured from the lowest since");
                var unknown=at60(links(11,11,-1f,-1f));
                for(int i=1;i<40;i++) Check(unknown.Check(i*0.25,links(11,11,-1f,-1f),true)==0,"not known");
                Check(unknown.Check(10,links(11,11,0.05f,0f),true)==0&&unknown.Check(10.25,links(11,11,0.05f,0f),true)==0,"5% from a player first heard at 60");
                var sword=new FastSnapshotGuard();
                for(int i=0;i<40;i++) Check(sword.Check(i*0.5,links(7,7,-1f,-1f),true)==0,"Sword Fight's link does not fill it in"); });
            Test("Playback delay (R1134): a host that keeps stopping raises the floor of 60 a second to its second longest stop of a minute, never past 30 a second's; one stop, or the switch off, changes nothing", () => {
                // Snapshots every 'interval' ms of the host's clock, a stop of 'extra' ms more at the given times (ms); how it ends.
                Func<bool,double,double,int[],int,PlaybackDelay> run=(rides,interval,extra,stops,length)=>{
                    var d=new PlaybackDelay{RidesStops=rides}; double host=0; int next=0;
                    while(host<length) { host+=interval; if(next<stops.Length&&host>=stops[next]) { host+=extra; next++; } uint h=(uint)Math.Round(host); d.Arrived(1000+h,h); }
                    return d; };
                double sixty=1000.0/60;
                var none=run(true,sixty,40,new int[0],10000);
                Check(none.StopsFloorMs==0&&Math.Abs(none.Milliseconds-37.33)<0.5,"no stops: "+none.Milliseconds);
                var one=run(true,sixty,40,new[]{8000},10000);
                Check(one.StopsFloorMs==0&&Math.Abs(one.Milliseconds-37.33)<0.5,"one stop: "+one.Milliseconds);
                var two=run(true,sixty,40,new[]{6000,8000},10000);
                Check(Math.Abs(two.StopsFloorMs-61)<1.6&&Math.Abs(two.Milliseconds-two.StopsFloorMs)<0.5,"two of 57 ms: 61 - "+two.Milliseconds);
                var off=run(false,sixty,40,new[]{6000,8000},10000);
                Check(off.StopsFloorMs==0&&Math.Abs(off.Milliseconds-37.33)<0.5,"switched off: "+off.Milliseconds);
                var kept=run(true,sixty,40,new[]{2000,4000},61000); Check(kept.StopsFloorMs>59,"most of a minute later: "+kept.Milliseconds);
                var old=run(true,sixty,40,new[]{2000,4000},63000);
                Check(old.StopsFloorMs==0&&Math.Abs(old.Milliseconds-37.33)<0.5,"a minute after the first of them: "+old.Milliseconds);
                var longer=run(true,sixty,120,new[]{6000,8000},10000);
                Check(longer.StopsFloorMs==PlaybackDelay.MinMs&&longer.Milliseconds==PlaybackDelay.MinMs,"two of 137 ms: 30 a second's 70 and no more - "+longer.Milliseconds);
                var many=run(true,sixty,30,Enumerable.Range(2,30).Select(i=>i*500).ToArray(),17000);
                Check(Math.Abs(many.StopsFloorMs-50.7)<1.6,"more than it keeps: "+many.StopsFloorMs);
                var thirty=run(true,1000.0/30,60,new[]{6000,7000,8000},10000); var thirtyOff=run(false,1000.0/30,60,new[]{6000,7000,8000},10000);
                Check(thirty.Milliseconds==thirtyOff.Milliseconds&&thirty.Milliseconds==PlaybackDelay.MinMs&&thirty.StopsFloorMs==0,"at 30 a second nothing changes: "+thirty.Milliseconds);
                // The loading's long frames, at 30 a second, are no stops of the match's.
                var loading=new PlaybackDelay{RidesStops=true}; double clock=0;
                for(int i=0;i<150;i++) { clock+=i%10==0?180:1000.0/30; uint h=(uint)Math.Round(clock); loading.Arrived(1000+h,h); }
                for(int i=0;i<180;i++) { clock+=sixty; uint h=(uint)Math.Round(clock); loading.Arrived(1000+h,h); }
                Check(loading.StopsFloorMs==0&&Math.Abs(loading.Milliseconds-37.33)<0.6,"60 a second after a loading at 30: "+loading.Milliseconds);
                // A host whose every frame is slow has no stops: the floor already follows its interval.
                var slowHost=run(true,22,0,new int[0],10000); Check(slowHost.StopsFloorMs==0&&Math.Abs(slowHost.Milliseconds-48)<0.6,"45 fps: "+slowHost.Milliseconds);
                // One or two lost snapshots are no stop of the host's.
                var lossy=new PlaybackDelay{RidesStops=true}; uint at=0; for(int i=0;i<600;i++) { at+=(uint)(i%3==0?16:17); if(i%40<2) continue; lossy.Arrived(1000+at,at,i%40==2?2:0); }
                Check(lossy.StopsFloorMs==0,"two lost in a row: "+lossy.StopsFloorMs);
                // On and off are the same number to the last bit while nothing stops, whatever the arrivals do.
                var x=new PlaybackDelay{RidesStops=true}; var y=new PlaybackDelay(); var rng=new Random(33); uint hx=0;
                for(int i=0;i<4000;i++) { hx+=(uint)(i%3==0?16:17); int lost=rng.Next(12)==0?1:0; if(lost>0) hx+=17; double local=1000+hx+rng.NextDouble()*rng.Next(1,25); x.Arrived(local,hx,lost); y.Arrived(local,hx,lost); Check(x.Milliseconds==y.Milliseconds&&x.JitterMs==y.JitterMs&&x.LossShare==y.LossShare&&x.IntervalMs==y.IntervalMs,"arrival "+i); }
                two.Reset(); Check(two.StopsFloorMs==0&&two.Milliseconds==PlaybackDelay.MinMs&&two.RidesStops,"reset");
                // Switched off, it forgets them at once: on again, it starts from none.
                var again=run(true,sixty,40,new[]{6000,8000},10000); Check(again.StopsFloorMs>59,"they are in it: "+again.StopsFloorMs);
                again.RidesStops=false; Check(again.StopsFloorMs==0,"off: "+again.StopsFloorMs); again.RidesStops=true; Check(again.StopsFloorMs==0,"on again: "+again.StopsFloorMs);
                uint later=(uint)Math.Round(10000+sixty); for(int i=0;i<5;i++) { later+=17; again.Arrived(1000+later,later); }
                Check(again.StopsFloorMs==0&&Math.Abs(again.Milliseconds-37.33)<0.6,"and stays there: "+again.Milliseconds); });
            Test("Playback delay (R1134): a line that holds the snapshots back a moment raises the floor like a host that stops, by when they reached this PC - its own long frame, lost ones and a match's loading do not", () => {
                // 60 a second; 'held': the times (ms) at which the line keeps them back for 'patch' ms and then lets them all go;
                // this PC reads them in frames of 'frame' ms, one of 'own' ms more at each of 'mine'.
                Func<double,int[],double,int[],int,bool,PlaybackDelay> run=(patch,held,own,mine,length,known)=>{
                    var d=new PlaybackDelay{RidesStops=true}; var at=new List<KeyValuePair<double,uint>>(); double host=0;
                    while(host<length) { host+=1000.0/60; double there=host+30; foreach(int h in held) if(host>=h&&host<h+patch) there=h+patch+30; at.Add(new KeyValuePair<double,uint>(there,(uint)Math.Round(host))); }
                    double now=0; int k=0,next=0;
                    while(k<at.Count) { now+=1000.0/60; if(next<mine.Length&&now>=mine[next]) { now+=own; next++; } while(k<at.Count&&at[k].Key<=now) { d.Arrived(now,at[k].Value,0,known?at[k].Key:-1); k++; } }
                    return d; };
                var none=new int[0];
                var calm=run(0,none,0,none,10000,true); Check(calm.StopsFloorMs==0,"a calm line");
                var once=run(60,new[]{8000},0,none,10000,true); Check(once.StopsFloorMs==0,"once: "+once.StopsFloorMs);
                var twice=run(60,new[]{6000,8000},0,none,10000,true);
                Check(twice.StopsFloorMs>60&&twice.StopsFloorMs<=PlaybackDelay.MinMs&&twice.Milliseconds>=twice.StopsFloorMs,"held back 60 ms twice: "+twice.StopsFloorMs);
                var unknown=run(60,new[]{6000,8000},0,none,10000,false); Check(unknown.StopsFloorMs==0,"when it came is not known: as before");
                var mineOnly=run(0,none,120,new[]{5000,6000,7000,8000},10000,true); Check(mineOnly.StopsFloorMs==0,"its own frames of 137 ms: "+mineOnly.StopsFloorMs);
                var old=run(60,new[]{2000,4000},0,none,64100,true); Check(old.StopsFloorMs==0,"a minute later: "+old.StopsFloorMs);
                // The line away for two seconds, twice: what was lost is no stop, neither the host's nor the line's.
                var away=new PlaybackDelay{RidesStops=true}; uint h2=0; int gone=0;
                for(int i=0;i<1500;i++) { h2+=(uint)(i%3==0?16:17); if((i>=300&&i<420)||(i>=900&&i<1020)) { gone++; continue; } away.Arrived(1000+h2,h2,gone,1000+h2); gone=0; }
                Check(away.StopsFloorMs==0,"away for two seconds twice: "+away.StopsFloorMs);
                // The loading at 60 a second (three a side), its frames long: the link counts none before they run, and starts afresh from there.
                var small=new PlaybackDelay(); double clock=0;
                for(int i=0;i<600;i++) { clock+=i%10==0?60:1000.0/60; uint h=(uint)Math.Round(clock); small.Arrived(1000+h,h,0,1000+h); }
                small.RidesStops=true;
                for(int i=0;i<120;i++) { clock+=1000.0/60; uint h=(uint)Math.Round(clock); small.Arrived(1000+h,h,0,1000+h); }
                Check(small.StopsFloorMs==0&&Math.Abs(small.Milliseconds-37.33)<0.6,"after such a loading: "+small.Milliseconds); });
            Test("Playback delay (R1134): three and more snapshots lost in a row, now and then, are a silence of the line's like any other; one or two, or losses all along, are the loss share's", () => {
                // 60 a second; 'burst' lost in a row every 'every' snapshots, and each of the others with 'even'.
                Func<int,int,double,PlaybackDelay> run=(burst,every,even)=>{
                    var d=new PlaybackDelay{RidesStops=true}; var rng=new Random(12); double host=0; int gone=0;
                    for(int i=0;i<3000;i++) { host+=1000.0/60; uint h=(uint)Math.Round(host); if(i%every>=every-burst||rng.NextDouble()<even) { gone++; continue; } d.Arrived(1000+h,h,gone,1000+h); gone=0; }
                    return d; };
                foreach(int burst in new[]{3,4,5,8}) { var d=run(burst,300,0); Check(d.StopsFloorMs==PlaybackDelay.MinMs&&d.Milliseconds>=PlaybackDelay.MinMs,burst+" in a row every 5 s: "+d.StopsFloorMs+", "+d.Milliseconds); }
                foreach(int burst in new[]{1,2}) { var d=run(burst,300,0); Check(d.StopsFloorMs==0,burst+" in a row every 5 s: "+d.StopsFloorMs); }
                Check(run(20,300,0).StopsFloorMs==0,"a third of a second away: longer than a delay can ride");
                foreach(double even in new[]{0.02,0.05,0.08,0.12}) { var d=run(0,300,even); var plain=new PlaybackDelay(); Check(d.StopsFloorMs<=PlaybackDelay.MinMs&&(even<0.08||d.StopsFloorMs==0),"losses all along, "+even+": "+d.StopsFloorMs); }
                // What it is for: the time drawn standing still, on a line that drops 60 ms every 4 s.
                Func<bool,double> still=rides=>{
                    var d=new PlaybackDelay{RidesStops=rides}; double play=0,newest=0,stood=0; int next=0,gone=0; const double way=30;
                    for(int frame=0;frame<60*60;frame++) {
                        double now=frame*1000.0/60;
                        while(next*1000.0/60+way<=now) { double h=next*1000.0/60; next++; if(h%4000<60&&h>1000) { gone++; continue; } newest=h; d.Arrived(now,(uint)Math.Round(h),gone,h+way); gone=0; }
                        double was=play; if(play<=0) play=newest-d.Milliseconds; play=PlaybackDelay.Advance(play,newest-d.Milliseconds,newest,1000.0/60,out _,out _);
                        if(frame>600&&play-was<1000.0/60*0.5) stood+=1000.0/60-(play-was); }
                    return stood; };
                double with=still(true),without=still(false); Check(with<without*0.25&&without>50,"stood still "+with.ToString("0")+" ms of 50 s, without it "+without.ToString("0")); });
            Test("A cooldown longer than the packet's 25.5 s (R1134): a client counts its first seconds from the skill's own whole cooldown; one the packet carries whole is what it is told", () => {
                // A cooldown as the skills packet itself carries it.
                Func<float,float> told=left=>{
                    var packet=new SkillWirePacket(); packet.States.Add(new SkillWireState{Pawn=1,Cooldown=left,CooldownTotal=left});
                    var ms=new System.IO.MemoryStream(); var w=new System.IO.BinaryWriter(ms); SkillWire.Write(w,packet); w.Flush(); var bytes=ms.ToArray();
                    var read=new SkillWirePacket(); Check(SkillWire.Read(new System.IO.BinaryReader(new System.IO.MemoryStream(bytes)),bytes.Length,read),"read back"); return read.States[0].Cooldown; };
                Check(told(30f)==PawnRushSkillTiming.WireSecondsMax&&told(25.4f)==25.4f,"the packet's most: "+told(30f));
                // The host counts 'whole' s down from a moment on, 30 packets a second; the client's view runs on between them.
                Func<float,float,float[]> run=(whole,full)=>{
                    var seen=new List<float>(); float shown=0f; double host=whole; double t=0;
                    for(int frame=0;frame<60*34;frame++) { t+=1/60.0; shown-=1/60f; host=whole-t; if(frame%2==0) shown=PawnRushSkillTiming.Seen(shown,told((float)Math.Max(0,host)),full); seen.Add(shown); }
                    return seen.ToArray(); };
                var high=run(30f,30f);
                Check(Math.Abs(high[0]-30f)<0.05f,"it starts at 30: "+high[0]);
                for(int i=1;i<high.Length;i++) Check(high[i]<=high[i-1]+0.11f&&high[i]>=high[i-1]-0.16f&&(i>=60*30||Math.Abs(high[i]-(30f-i/60f))<0.2f),"frame "+i+": "+high[i-1]+" to "+high[i]);
                Check(high[60*4]<26.1f&&high[60*2]>27.8f,"no standing still at 26: "+high[60*2]+", "+high[60*4]);
                // Twice as long (a room's option), a skill whose own number this PC takes for shorter than it is, and none longer than the packet.
                var room=run(60f,60f); Check(Math.Abs(room[60*20]-40f)<0.2f,"60 s: "+room[60*20]);
                Check(PawnRushSkillTiming.Seen(0f,25.5f,25.5f)==25.5f&&PawnRushSkillTiming.Seen(0f,25.5f,12f)==25.5f&&PawnRushSkillTiming.Seen(0f,25.5f,0f)==25.5f,"a whole not longer than the packet's: as told");
                foreach(float left in new[]{0f,0.1f,6f,12f,20f,25.4f}) Check(PawnRushSkillTiming.Seen(29f,left,30f)==left&&PawnRushSkillTiming.Seen(0f,left,30f)==left,"told "+left+": that");
                Check(PawnRushSkillTiming.Seen(25.3f,25.5f,30f)==25.5f&&PawnRushSkillTiming.Seen(24.3f,25.5f,30f)==25.5f&&PawnRushSkillTiming.Seen(20f,25.5f,30f)==25.5f,"ahead of the host: no second start");
                // Packets held back 1.5 s as the host passes 26: the last "or longer" ones come late to a number that ran on.
                { float shown=0f,was=99f; for(int frame=0;frame<60*12;frame++) { double t=frame/60.0; shown-=1/60f; if(!(t>=3&&t<4.6)&&frame%2==0) shown=PawnRushSkillTiming.Seen(shown,told((float)(30-(t>=4.6&&t<5?t-1.5:t))),30f); if(frame>0) Check(shown<was+1.7f,"at "+t.ToString("0.00")+": "+was+" to "+shown); was=shown; } }
                Check(PawnRushSkillTiming.Seen(3f,25.5f,30f)==30f,"used again: from the whole"); });
            Test("Pawn Rush's sending (R1134), eleven clients on one line from the race's first moment: one without the room for 60 stays at 30, one that has it goes at 60 within 6 s; one that falls to 4.9 Mbps goes back to 30 within 3 s; nobody ever stands still, nor waits long for the skills or the course's state", () => {
                // The host's line, the router's queue in front of it dropping what does not fit, and the game's own order, turns, trial, guard and delay, as SteamPawnRushLink sends.
                Func<double,double,double,double,double,double,double,(double gap,double rest,double first,double down,double back,int fails,int trips,double rate,double delay,string why)> run=(fps,lineKB,dipKB,dipFrom,dipTo,end,bufferMs)=>{
                    const int n=11; const double rtt=30, overhead=60, state=190; int load=n*SnapshotRate.SnapshotBytes(12), copies=0;
                    var trial=new LineTrial(); var guard=FastSnapshotGuard.ForPawnRush(); var send=new SendSchedule(); var states=new SendSchedule(); var turn=new SkillsTurn(); var rng=new Random(5);
                    var delay=Enumerable.Range(0,n).Select(_=>new PlaybackDelay{RidesStops=true}).ToArray(); var lastAt=new double[n]; var missed=new int[n]; var trip=new double[n]; var links=new List<LinkLoad>();
                    double t=0, cap=1, free=0, interval=SnapshotRate.Normal, guardAt=0, copiesAt=0, ping=rtt, gap=0, rest=0, first=-1, down=-1, back=-1; uint tick=0; var restAt=new double[2,n];
                    // The skills (0) or the course's state (1) went out to a player: how long it had none.
                    Action<int,int,bool> got=(kind,k,ok)=>{ if(ok) { rest=Math.Max(rest,t-restAt[kind,k]); restAt[kind,k]=t; } };
                    // What the line does with a packet: how long it waits (ms), or none of it (-1).
                    Func<double,double> put=bytes=>{ if(free-t>bufferMs) return -1; free+=bytes/cap; return free-t; };
                    for(;t<end*1000;t+=1000.0/fps*(1+(rng.NextDouble()-0.5)*0.06)) {
                        cap=(t/1000>=dipFrom&&t/1000<dipTo?dipKB:lineKB)*1.024; free=Math.Max(free,t);   // bytes a ms
                        if(copies>0&&t>=copiesAt) { for(int i=0;i<copies;i++) put(SnapshotRate.SnapshotBytes(12)+overhead); copies=0; }
                        if(!send.Due(t/1000,interval)) continue;
                        ping+=(rtt+free-t-ping)*(1-Math.Exp(-interval*1000/700));
                        tick++; bool fast=interval<SnapshotRate.Normal, held=fast||trial.Ramping, withState=!fast||states.Due(t/1000,SnapshotRate.Normal), withSkills=turn.Due(t/1000,fast,withState,0);
                        double skills=13+SkillWire.HeaderBytes+12*SkillWire.StateBytes;
                        for(int i=0;i<n;i++) {
                            int k=held?SendOrder.At(tick,i,n):i; double all=SnapshotRate.SnapshotBytes(12)+(held&&withSkills?skills:0)+(held&&withState?state:0);
                            double wait=put(Math.Min(all,1200)+overhead); bool whole=(all<=1200||put(all-1200+overhead)>=0)&&wait>=0; if(held) { if(withSkills) got(0,k,whole); if(withState) got(1,k,whole); }
                            if(wait<0) { missed[k]++; continue; }
                            double at=t+wait+rtt/2; if(lastAt[k]>0) gap=Math.Max(gap,at-lastAt[k]);
                            trip[k]+=(rtt+12+wait-trip[k])*(trip[k]>0?0.2:1); delay[k].Arrived(at,(uint)t,missed[k],at); missed[k]=0; lastAt[k]=at; }
                        if(!held) for(int i=0;i<n;i++) { int k=SendOrder.At(tick,i,n); bool ok=put(skills+state+overhead)>=0; got(0,k,ok); got(1,k,ok); }   // the two of them in one packet
                        links.Clear(); for(int k=0;k<n;k++) links.Add(new LinkLoad{Id=(ulong)(k+1),PingMs=(int)ping,TripMs=(int)trip[k],Delivered=-1f,Lost=(float)Math.Round(delay[k].LossShare,2)});
                        if(t>=guardAt) {
                            guardAt=t+FastSnapshotGuard.PawnRushCheckSeconds*1000; int c=guard.Check(t/1000,links,fast);
                            if(c<0) { trial.Again(); if(down<0) down=t/1000; }
                            if(c>0) back=t/1000; }
                        if(!guard.Slow&&!trial.Holds(load)) copies=trial.Step(t/1000,n,load,links);
                        interval=trial.Holds(load)&&!guard.Slow?SnapshotRate.Fast:SnapshotRate.Normal;
                        if(first<0&&interval<SnapshotRate.Normal) first=t/1000;
                        copiesAt=t+interval*500-4; }
                    for(int k=0;k<n;k++) { gap=Math.Max(gap,end*1000-lastAt[k]); for(int kind=0;kind<2;kind++) rest=Math.Max(rest,end*1000-restAt[kind,k]); }
                    return (gap,rest,first,down,back,trial.Fails,guard.Trips,1/interval,delay.Max(d=>d.Milliseconds),trial.Reason+guard.TripReason); };
                foreach(double fps in new[]{60.0,90,144}) foreach(double buffer in new[]{40.0,100.0,250.0}) {
                    string at=fps+" fps, "+buffer+" ms of queue: ";
                    var good=run(fps,4000,0,0,0,30,buffer); Check(good.first>5&&good.first<6&&good.fails==0&&good.trips==0&&good.rate>59&&good.gap<60&&good.rest<80&&good.delay<41,at+"a good line: "+good);
                    var thin=run(fps,700,0,0,0,60,buffer); Check(thin.first<0&&thin.fails==2&&thin.trips==0&&thin.rate<31,at+"5.7 Mbps, both tries: "+thin); Check(thin.gap<100&&thin.rest<120,at+"5.7 Mbps, nobody stands still or waits for a gate: "+thin);
                    var dip=run(fps,4000,600,40,60,140,buffer);
                    Check(dip.trips==1&&dip.down>40&&dip.down<43,at+"a fall in the race: "+dip); Check(dip.gap<100&&dip.rest<200,at+"nobody stands still: "+dip); Check(dip.rate>59&&dip.fails==0&&dip.back>100&&dip.back<125&&dip.delay<71,at+"60 again a minute after: "+dip);
                    // A queue with no room for a tick's packets (12 KB): it was the course's state that found none, for many seconds.
                    var small=run(fps,600,0,0,0,60,20); Check(small.rest<350&&small.gap<120,at+"4.9 Mbps behind 20 ms: "+small);
                    var stays=run(fps,4000,600,40,1000,180,buffer); Check(stays.trips==1&&stays.rate<31&&stays.gap<110&&stays.rest<200&&stays.fails>=1,at+"a line that stays thin: "+stays); } });
            Test("Playback delay (R1054): back from 60 to 30, three longer gaps take the new interval at once - one late send or lost snapshots do not", () => {
                var d=new PlaybackDelay(); uint h=0; double local=1000;
                Action<int> send=gap=>{ h+=(uint)gap; local+=gap; d.Arrived(local,h); };
                for(int i=0;i<300;i++) send(i%3==0?16:17);
                Check(Math.Abs(d.IntervalMs-16.67)<0.3&&d.Milliseconds<40,"at 60: "+d.IntervalMs+" / "+d.Milliseconds);
                send(50); send(16);
                Check(d.IntervalMs<20,"one late send is not a new rate: "+d.IntervalMs);
                send(34); send(33);
                Check(d.IntervalMs<25,"two longer gaps: not yet - "+d.IntervalMs);
                send(33);
                Check(Math.Abs(d.IntervalMs-100.0/3)<0.1&&d.Milliseconds==70,"the third: 30 a second's interval and floor at once - "+d.IntervalMs+" / "+d.Milliseconds);
                var e=new PlaybackDelay(); uint h2=0; int lost=0;
                for(int i=0;i<300;i++) { h2+=(uint)(i%3==0?16:17); if(i>200&&i%2==1) { lost++; continue; } e.Arrived(1000+h2,h2,lost); lost=0; }
                Check(e.IntervalMs<18,"every other snapshot lost at 60: still its interval - "+e.IntervalMs); });
            Test("Playback delay (R1054): its slow averages go by time - a bad patch wears off and losses are forgotten as fast at 60 a second as at 30", () => {
                Check(PlaybackDelay.Share(PlaybackDelay.JitterFade,PlaybackDelay.DefaultIntervalMs)==PlaybackDelay.JitterFade
                      &&PlaybackDelay.Share(1.0/PlaybackDelay.LossAverage,PlaybackDelay.DefaultIntervalMs)==1.0/PlaybackDelay.LossAverage,"exactly as before at 30 a second");
                Check(Math.Abs(PlaybackDelay.Share(0.25,1000.0/60)-(1-Math.Sqrt(0.75)))<1e-12,"half a snapshot's share at 60");
                // The same late snapshot (40 ms), then one clean second.
                Func<double,double> jitterAfter=interval=>{
                    var d=new PlaybackDelay(); int n=0;
                    Action<double> arrive=late=>{ double h=n*interval; d.Arrived(1000+h+late,(uint)Math.Round(h)); n++; };
                    for(int i=0;i<(int)(4000/interval);i++) arrive(0);
                    arrive(40);
                    for(int i=0;i<(int)Math.Round(1000/interval);i++) arrive(0);
                    return d.JitterMs; };
                double j30=jitterAfter(1000.0/30), j60=jitterAfter(1000.0/60);
                Check(j30>5&&Math.Abs(j60-j30)<0.15*j30,"the same jitter one second on: "+j30.ToString("0.00")+" at 30, "+j60.ToString("0.00")+" at 60");
                // One in ten lost for eight seconds, then two clean seconds.
                Func<double,double> lossAfter=interval=>{
                    var d=new PlaybackDelay(); int lost=0, total=(int)(10000/interval), lossy=(int)(8000/interval);
                    for(int i=0;i<total;i++){ double h=i*interval; if(i<lossy&&i%10==9){ lost++; continue; } d.Arrived(1000+h,(uint)Math.Round(h),lost); lost=0; }
                    return d.LossShare; };
                double l30=lossAfter(1000.0/30), l60=lossAfter(1000.0/60);
                Check(l30>0.04&&Math.Abs(l60-l30)<0.1*l30,"the same loss share two seconds on: "+l30.ToString("0.000")+" at 30, "+l60.ToString("0.000")+" at 60"); });
            Test("Press timer (R306 [0]): answered by the first echo of the press's input or a later one, seen when the drawing reaches that snapshot", () => {
                var p=new PressTimer();
                p.Pressed(1000); p.Pressed(1005);   // the second is not timed: one at a time
                p.Arrived(1010,990,5000); Check(p.Answered.Count==0,"an echo from before the press");
                p.Arrived(1040,1000,5030); Check(p.Answered.Last==40,"answered: "+p.Answered.Last);
                p.Drawn(1050,4990); Check(p.Seen.Count==0,"not drawn yet");
                p.Drawn(1081,5030); Check(p.Seen.Last==81&&p.Lost==0,"seen: "+p.Seen.Last);
                p.Pressed(2000); p.Arrived(2010,-1,6000); p.Drawn(3400,6000); Check(p.Lost==0,"not given up yet at 1.4 s");
                p.Drawn(3600,6000); Check(p.Lost==1,"given up after 1.5 s");
                p.Pressed(4000); p.Arrived(4030,4001,7000); Check(p.Answered.Count==2&&Math.Abs(p.Answered.Average-35)<1e-9,"timed again, averaged");
                var a=new LatencyAverage(3); a.Add(1); a.Add(2); a.Add(3); a.Add(10); Check(a.Average==5&&a.Last==10&&a.Count==4,"the last three");
                a.Clear(); Check(a.Average==-1&&a.Last==-1,"cleared"); });
            Test("Latency before (R306): a development build puts items back from the command line, all or some", () => {
                var none=LatencyBefore.Parse(new[]{"game.exe","-autopilot"}); Check(!none.Any&&none.Items=="","none");
                var all=LatencyBefore.Parse(new[]{"-latencyBefore"}); Check(all.Slipping&&all.SlotsOnly&&all.ReadInUpdate&&all.Always30&&all.Items=="[1][2][3][5]","all");
                var some=LatencyBefore.Parse(new[]{"x","-latencyBefore=3,5"}); Check(!some.Slipping&&!some.SlotsOnly&&some.ReadInUpdate&&some.Always30&&some.Items=="[3][5]","some");
                Check(!LatencyBefore.Parse(null).Any&&!LatencyBefore.Parse(new[]{"-latencyBeforeX"}).Any,"nothing asked"); });
            Test("Pioneer checkpoints: the first team to ring a bell opens its section, 20 s for that team", () => {
                var q=new PioneerRules(8);
                Check(q.TryOpen(3,PioneerRules.Black,100)&&!q.TryOpen(3,PioneerRules.White,101),"first ring wins");
                Check(q.IsOpen(3)&&q.Pioneer(3)==PioneerRules.Black&&!q.IsOpen(2),"state");
                Check(q.CanUse(3,PioneerRules.Black,105)&&!q.CanUse(3,PioneerRules.White,119.9)&&q.CanUse(3,PioneerRules.White,120),"exclusive window");
                Check(!q.CanUse(2,PioneerRules.Black,500),"closed section");
                Check(!q.TryOpen(0,0,1)&&!q.TryOpen(9,0,1)&&!q.TryOpen(1,-1,1)&&!q.TryOpen(1,2,1)&&!q.TryOpen(1,0,double.NaN),"bad input"); });
            Test("Pioneer checkpoints: respawn at the higher of own checkpoint and one below the team's best", () => {
                var q=new PioneerRules(8);
                Check(q.RespawnSection(1,PioneerRules.White)==0,"nothing yet = the bridge");
                q.Reach(1,2); q.Reach(1,1); Check(q.PersonalBest(1)==2&&q.RespawnSection(1,PioneerRules.White)==2,"own best, never lowered");
                q.TryOpen(1,PioneerRules.White,1); q.TryOpen(5,PioneerRules.White,2); q.TryOpen(6,PioneerRules.Black,3);
                Check(q.TeamBest(PioneerRules.White)==5&&q.TeamBest(PioneerRules.Black)==6,"team best");
                Check(q.RespawnSection(2,PioneerRules.White)==4&&q.RespawnSection(1,PioneerRules.White)==4,"one below the leader");
                q.Reach(3,7); Check(q.RespawnSection(3,PioneerRules.White)==7,"own checkpoint higher");
                q.Reach(4,0); q.Reach(4,99); Check(q.PersonalBest(4)==0,"bad sections ignored");
                q.Reset(); Check(!q.IsOpen(5)&&q.RespawnSection(3,PioneerRules.White)==0,"reset"); });
            Test("Pioneer checkpoints: openings travel as text and only ever open", () => {
                var host=new PioneerRules(8); host.TryOpen(2,PioneerRules.White,12.5); host.TryOpen(4,PioneerRules.Black,40.25);
                var client=new PioneerRules(8); Check(client.Apply(host.Encode())&&!client.Apply(host.Encode()),"applied once");
                Check(client.Pioneer(2)==PioneerRules.White&&Math.Abs(client.OpenedAt(4)-40.25)<1e-6,"same state");
                Check(client.Apply("")==false&&client.IsOpen(2),"empty keeps state");
                foreach(string bad in new[]{"2:0","x:0:1","2:5:1","9:0:1","2:0:1;junk",new string('1',600)})
                    Check(!new PioneerRules(8).Apply(bad),"rejected "+bad);
                var partial=new PioneerRules(8); Check(!partial.Apply("1:0:10;3:9:10")&&!partial.IsOpen(1),"all or nothing"); });
            Test("Shared chess pieces: the starting values of DESIGN 6.2", () => {
                var pawn=ChessPieces.Stats(PieceKind.Pawn); Check(pawn.Weight==1f&&pawn.Move==1f&&pawn.Climb==1f&&pawn.Sprint&&!pawn.StatusImmune,"pawn");
                var rook=ChessPieces.Stats(PieceKind.Rook); Check(rook.Weight==1.5f&&rook.Climb==0.7f&&rook.Sprint,"rook");
                var king=ChessPieces.Stats(PieceKind.King); Check(king.Weight==3f&&king.Move==0.8f&&king.Sprint&&king.StatusImmune,"king");
                Check(ChessPieces.Stats(PieceKind.Knight).Weight==0.8f&&ChessPieces.Stats(PieceKind.Queen).Weight==2f,"knight, queen");
                Check(ChessPieces.Stats((PieceKind)9).Weight==1f&&!ChessPieces.IsValid(6)&&ChessPieces.IsValid(5)&&!ChessPieces.IsValid(-1),"out of range");
                Check(ChessPieces.Name(PieceKind.Knight)=="나이트"&&ChessPieces.Name(PieceKind.Pawn)=="폰","names"); });
            Test("Shared chess pieces: a pawn promotes to a rook, bishop, knight or the team's one king", () => {
                foreach(var to in new[]{PieceKind.Rook,PieceKind.Bishop,PieceKind.Knight,PieceKind.King})
                    Check(ChessPieces.CanPromote(PieceKind.Pawn,to,0),"pawn to "+to);
                Check(!ChessPieces.CanPromote(PieceKind.Pawn,PieceKind.King,1),"one king per team");
                Check(!ChessPieces.CanPromote(PieceKind.Pawn,PieceKind.Queen,0)&&!ChessPieces.CanPromote(PieceKind.Pawn,PieceKind.Pawn,0),"not the queen, not a pawn");
                Check(!ChessPieces.CanPromote(PieceKind.Rook,PieceKind.Knight,0)&&!ChessPieces.CanPromote(PieceKind.King,PieceKind.Rook,0),"only pawns"); });
            Test("Host fitness: a faster benchmark, more cores and smooth frames score higher", () => {
                int reference = HostFitness.Score(HostFitness.ReferenceBenchMs, 8, 16000, false, 16);
                Check(reference == 1000, "reference machine should score 1000, got " + reference);
                Check(HostFitness.Score(20, 8, 16000, false, 16) > reference && HostFitness.Score(80, 8, 16000, false, 16) < reference, "benchmark");
                Check(HostFitness.Score(40, 2, 16000, false, 16) < reference && HostFitness.Score(40, 64, 16000, false, 16) == reference, "cores capped at 8");
                Check(HostFitness.Score(40, 8, 4000, false, 16) < reference && HostFitness.Score(40, 8, 16000, true, 16) < reference, "memory, editor");
                Check(HostFitness.Score(40, 8, 16000, false, 0) == reference && HostFitness.Score(40, 8, 16000, false, 25) == reference, "no penalty at 40 fps or better");
                Check(HostFitness.Score(40, 8, 16000, false, 50) == reference / 2, "20 fps halves the score");
                Check(HostFitness.Score(0, 8, 16000, false, 16) == 0 && HostFitness.Score(double.NaN, 8, 16000, false, 16) == 0, "unmeasured is zero"); });
            Test("Host election: fitness decides, ping discounts, ties go to the lower ID, bots never host", () => {
                Check(HostElection.Rank(new[] { C(1, 500), C(2, 900), C(3, 700) }).SequenceEqual(new ulong[] { 2, 3, 1 }), "fitness order");
                Check(HostElection.Rank(new[] { C(5, 800), C(3, 800) }).SequenceEqual(new ulong[] { 3, 5 }), "tie to the lower id");
                Check(HostElection.Rank(new[] { C(1, 900, 200), C(2, 500, 20) }).SequenceEqual(new ulong[] { 2, 1 }), "far host discounted");
                Check(HostElection.Rank(new[] { C(1, 900, 60), C(2, 800, 10) }).SequenceEqual(new ulong[] { 1, 2 }), "within the ping budget only fitness counts");
                Check(HostElection.Rank(new[] { C(1, 0), C(2, 400) }).SequenceEqual(new ulong[] { 2, 1 }), "unmeasured below measured");
                Check(!HostElection.Rank(new[] { C(BotIdentity.Id(7, 0), 99999), C(0, 5000), C(4, 1) }).Any(id => id != 4), "bots and zero never rank");
                // R159: before the match the best PC simply hosts (no 15% lead needed any more).
                Check(HostElection.Worth(C(1, 500), C(2, 501), HostElection.StartMargin) && !HostElection.Worth(C(1, 500), C(2, 499), HostElection.StartMargin), "start: the better PC");
                Check(!HostElection.Worth(C(1, 500), C(1, 5000), 1), "never worth handing to yourself"); });
            Test("Host election: a slow host goes only to a clearly stronger machine, so the role cannot bounce back", () => {
                var host = M(1, 150, 400);   // bogged down by hosting
                Check(HostElection.Takeover(host, new[] { M(2, 900, 900), M(3, 1200, 500) }, HostElection.StruggleMargin) == 2, "only a machine 1.5x stronger qualifies");
                Check(HostElection.Takeover(host, new[] { M(3, 1200, 500) }, HostElection.StruggleMargin) == 0, "fast right now is not enough");
                // After the move the new host bogs down in turn; the old one looks fast again, but its machine is weaker.
                Check(HostElection.Takeover(M(2, 150, 900), new[] { M(1, 1000, 400) }, HostElection.StruggleMargin) == 0, "no bounce back");
                Check(HostElection.Takeover(M(1, 150, 0), new[] { M(2, 900, 900) }, HostElection.StruggleMargin) == 0, "unmeasured host keeps it"); });
            Test("Host election at the start (R159): a stronger PC that came in later takes the role, a moment's slow frame does not stop it", () => {
                // The room's creator (1) and a stronger machine (2) that just came in: its frame time dipped as it joined.
                Check(HostElection.StartHost(1, new[] { M(1, 1000, 1000), M(2, 600, 1400) }, HostElection.StartMargin) == 2, "machines compared alone");
                Check(HostElection.StartHost(1, new[] { M(1, 1000, 1000), M(2, 1100, 1100) }, HostElection.StartMargin) == 2, "first place hosts even by a small lead");
                Check(HostElection.StartHost(1, new[] { M(1, 1100, 1100), M(2, 1000, 1000) }, HostElection.StartMargin) == 1, "first place keeps it");
                Check(HostElection.StartHost(2, new[] { M(1, 1000, 1000), M(2, 1000, 1000) }, HostElection.StartMargin) == 1 &&
                      HostElection.StartHost(1, new[] { M(1, 1000, 1000), M(2, 1000, 1000) }, HostElection.StartMargin) == 1, "a tie goes to the lower ID on every PC");
                var bed = new TeamReservations(); TeamReservations.Group g1, g2;
                bool first = bed.Reserve(10, 100, "a", new ulong[] { 10, 11 }, 0, out g1);
                bool second = bed.Reserve(20, 200, "b", new ulong[] { 20 }, 0, out g2);
                Check(first && second, "setup");
                g1.Committed = true;
                var moved = new TeamReservations(); moved.Restore(bed.Groups);
                Check(moved.Count == 3 && moved.Find(11).Leader == 10 && moved.Find(11).Committed && moved.Find(20).Team == g2.Team && !moved.Find(20).Committed, "reservations move whole");
                moved.Restore(new[] { g1, new TeamReservations.Group { Leader = 30, Party = 300, Ticket = "c", Members = new ulong[] { 11, 30 }, Team = 0 } });
                Check(moved.Count == 2 && moved.Find(30) == null, "a clashing group is dropped");
                Check(HostElection.StartHost(1, new[] { M(1, 1000, 1000), M(2, 0, 0) }, HostElection.StartMargin) == 1, "an unknown machine never takes it");
                Check(HostElection.Unknown(M(2, 0, 0)) && !HostElection.Unknown(M(2, 0, 900)) && !HostElection.Unknown(M(2, 700, 0)), "unknown = nothing published yet");
                Check(HostElection.StartHost(1, new[] { M(1, 1000, 1000), M(BotIdentity.Id(1, 0), 9000, 9000) }, HostElection.StartMargin) == 1, "bots never host");
                Check(HostElection.StartHost(1, new[] { M(2, 1400, 1400) }, HostElection.StartMargin) == 2, "the creator without a score counts as unknown");
                var far = new HostElection.Candidate { Id = 2, Fitness = 1400, BaseFitness = 1400, PingMs = 200 };
                Check(HostElection.StartHost(1, new[] { new HostElection.Candidate { Id = 1, Fitness = 1000, BaseFitness = 1000, PingMs = 40 }, far }, HostElection.StartMargin) == 1, "a far-away PC is still discounted"); });
            Test("Host election: the successor is the first published player still here, else the fittest", () => {
                var fallback = new[] { new HostElection.Candidate { Id = 2, Fitness = 300 }, new HostElection.Candidate { Id = 3, Fitness = 900 } };
                Check(HostElection.Successor(new ulong[] { 3, 2 }, new HashSet<ulong> { 1, 2 }, 1, fallback) == 2, "absent published player skipped");
                Check(HostElection.Successor(new ulong[] { 1 }, new HashSet<ulong> { 1, 2, 3 }, 1, fallback) == 3, "the leaver never succeeds itself");
                Check(HostElection.Successor(null, new HashSet<ulong>(), 1, null) == 0, "nobody left");
                Check(HostElection.Decode("3,x,,2,3,0").SequenceEqual(new ulong[] { 3, 2 }) && HostElection.Encode(new ulong[] { 3, 2 }) == "3,2", "encoding"); });
            // R918 (Docs/Player/PRACTICE_YARD_DESIGN_v0.2.md §4-A): the yard's room picks its simulating PC from its own
            // members' data - the one that has it keeps it; about to leave, or unheard by most of the others, gives it up.
            Test("R918 the yard's simulating PC: only a player whose scene is up; the one that has it keeps it against a better PC; about to leave or unheard by most gives it up; else the best machine, the earliest, the lowest number", () => {
                YardRoom.Person P(ulong id, bool ready = true, int lead = 0, int fit = 0, long since = 0, bool soon = false, params ulong[] deaf) =>
                    new YardRoom.Person { Id = id, Ready = ready, Lead = lead, Fit = fit, Since = since, Soon = soon, Deaf = deaf };
                Check(YardRoom.Owner(null) == 0 && YardRoom.Owner(new YardRoom.Person[0]) == 0, "nobody");
                Check(YardRoom.Owner(new[] { P(4, ready: false, lead: 3), P(5, ready: false) }) == 0, "nobody's scene is up: nobody simulates (a lead does not count before that)");
                Check(YardRoom.Owner(new[] { P(4, ready: false, fit: 900), P(5, fit: 100) }) == 5, "the one whose scene is up");
                Check(YardRoom.Owner(new[] { P(4, lead: 1, fit: 100), P(5, fit: 2000), P(6, fit: 3000) }) == 4, "a better PC that comes in later never takes the yard over");
                Check(YardRoom.Owner(new[] { P(4, lead: 1), P(5, lead: 2) }) == 5 && YardRoom.Owner(new[] { P(7, lead: 2), P(5, lead: 2) }) == 5,
                      "two leads (data on its way): the higher number, then the lower id");
                Check(YardRoom.Owner(new[] { P(4, lead: 1, soon: true), P(5, fit: 300), P(6, fit: 800) }) == 6, "about to leave: the best machine of the rest");
                Check(YardRoom.Owner(new[] { P(4, lead: 1, soon: true), P(5, soon: true) }) == 4, "everybody about to leave: the one that has it keeps it");
                Check(YardRoom.Owner(new[] { P(4, lead: 1), P(5, fit: 300, deaf: new ulong[] { 4 }), P(6, fit: 800, deaf: new ulong[] { 4 }) }) == 6,
                      "most of the others hear it no more (a PC that froze or died, still in Steam's list): the next one");
                Check(YardRoom.Owner(new[] { P(4, lead: 1), P(5, fit: 300, deaf: new ulong[] { 4 }), P(6, fit: 800) }) == 4,
                      "one player's bad line (half, not more) does not move the yard away from a PC the others hear");
                Check(YardRoom.Owner(new[] { P(4, lead: 1), P(5, fit: 900, deaf: new ulong[] { 4 }) }) == 5, "two in the yard and one hears the other no more: the other one");
                Check(YardRoom.Owner(new[] { P(4, deaf: new ulong[] { 5 }), P(5, lead: 2, deaf: new ulong[] { 4 }) }) == 5,
                      "two that hear each other no more: the one that has it keeps it (it does not swing to and fro)");
                Check(YardRoom.Owner(new[] { P(4, ready: false, deaf: new ulong[] { 5 }), P(5, lead: 1), P(6) }) == 5, "a player whose scene is down has no say");
                Check(YardRoom.Owner(new[] { P(9, fit: 500, since: 30), P(8, fit: 500, since: 10), P(7, fit: 400, since: 1) }) == 8, "nobody has it: the best machine, then the earliest there");
                Check(YardRoom.Owner(new[] { P(9, since: 10), P(8, since: 10) }) == 8, "then the lower id");
                Check(YardRoom.NextLead(new[] { P(4, lead: 3, soon: true), P(5, ready: false, lead: 6), P(6) }) == 7 && YardRoom.NextLead(new YardRoom.Person[0]) == 1,
                      "the next lead outranks every one in the room, whoever has it"); });
            Test("R918 the yard's room data: the party's call, ids, held seats and seats left", () => {
                Check(YardRoom.Call(0, 3) == "" && YardRoom.Call(77, 3) == "77:3", "a call is room:number, none without a room");
                Check(YardRoom.ParseCall("77:3", out ulong room, out int number) && room == 77 && number == 3, "a call reads back");
                foreach (string bad in new[] { "", "77", ":3", "77:", "0:3", "x:3", "77:x", "-5:2", "7:-1" })
                    Check(!YardRoom.ParseCall(bad, out room, out number) && room == 0 && number == 0, "not a call: '" + bad + "'");
                Check(YardRoom.Ids(new ulong[] { 9, 0, 3, 9 }) == "3,9" && YardRoom.Ids(null) == "", "ids: sorted, no zeros or repeats");
                Check(YardRoom.ParseIds("3,x,,9,3,0").SequenceEqual(new ulong[] { 3, 9 }) && YardRoom.ParseIds("1,2,3", 2).Length == 2 && YardRoom.ParseIds(null).Length == 0, "ids read back, capped");
                string hold = YardRoom.Hold(new ulong[] { 12, 11 }, 1000100);
                Check(hold == "11,12;1000100" && YardRoom.Hold(new ulong[0], 5) == "", "a hold: who and until when");
                Check(YardRoom.ParseHold(hold, out var ids, out long until) && ids.SequenceEqual(new ulong[] { 11, 12 }) && until == 1000100, "a hold reads back");
                Check(!YardRoom.ParseHold("11,12", out ids, out until) && !YardRoom.ParseHold(";9", out ids, out until) && !YardRoom.ParseHold("x;y", out ids, out until), "not a hold");
                Check(YardRoom.Held(hold, new HashSet<ulong> { 1, 2 }, 1000000) == 2 && YardRoom.Held(hold, new HashSet<ulong> { 11 }, 1000000) == 1,
                      "a held seat counts until its player is in");
                Check(YardRoom.Held(hold, null, 1000100) == 0 && YardRoom.Held("", null, 0) == 0, "and no longer once the hold has run out");
                Check(YardRoom.Free(9, 2) == 1 && YardRoom.Free(12, 3) == 0 && YardRoom.Free(-1, -1) == 12, "seats left");
                Check(YardRoom.Fits(9, 0, 3) && !YardRoom.Fits(9, 1, 3) && YardRoom.Fits(0, 0, 12) && !YardRoom.Fits(1, 0, 12), "a party fits beside the players and the held seats");
                Check(YardRoom.Order("3") == 3 && YardRoom.Order("") == YardRoom.Capacity && YardRoom.Order("x") == YardRoom.Capacity, "seats left as the search orders them; unknown counts as empty"); });
            Test("R918 a party alone in its yard moves to a yard of several parties, or to a lone party's busier (or as busy and older) yard - never both ways, never without seats", () => {
                Check(YardRoom.MoveTo(20, 11, 10, 11, 1, 1) && !YardRoom.MoveTo(10, 11, 20, 11, 1, 1), "two players alone, as busy: the newer one's moves to the older, not back");
                Check(YardRoom.MoveTo(10, 11, 20, 9, 1, 1) && !YardRoom.MoveTo(20, 9, 10, 11, 1, 3), "a player alone moves to a party's busier yard; the party does not move to it");
                Check(YardRoom.MoveTo(20, 9, 10, 10, 2, 3) && YardRoom.MoveTo(10, 9, 20, 10, 2, 3), "a party alone moves to a yard of several parties, older or newer, busier or not");
                Check(!YardRoom.MoveTo(20, 9, 10, 2, 5, 3) && !YardRoom.MoveTo(20, 9, 10, 2, 1, 3), "never without seats for all of it");
                Check(!YardRoom.MoveTo(10, 9, 10, 2, 3, 1) && !YardRoom.MoveTo(10, 9, 0, 9, 3, 1), "never to its own yard or to none");
                for (int a = 0; a <= 12; a++)
                    for (int b = 0; b <= 12; b++)
                        Check(!(YardRoom.MoveTo(5, a, 6, b, 1, 1) && YardRoom.MoveTo(6, b, 5, a, 1, 1)), "two lone parties would swap: " + a + " / " + b); });
            // R504: a next in line that never claimed stopped the walk, and the match ended with healthy players after it.
            Test("Host claims (R504): the one right after a next in line that never claims may pass it over, saying so, two epochs up", () => {
                var order = new List<ulong> { 2, 3, 4 };
                int e;
                var claims = new Dictionary<ulong, int> { { 1, 0 }, { 2, 0 }, { 3, 3 }, { 4, 0 } };
                var passed = new Dictionary<ulong, ulong> { { 1, 0 }, { 2, 0 }, { 3, 2 }, { 4, 0 } };
                Check(HostElection.PassOver(order, claims.Keys, 1, 2, null) == 3, "who passes 2 over");
                Check(HostElection.Follow(1, 1, 1, order, claims, null, out e, passed) == 3 && e == 3, "the one after it passes it over");
                Check(HostElection.Follow(1, 1, 1, order, claims, null, out e) == 1 && e == 1, "a walk that knows no passing over");
                passed[3] = 0;
                Check(HostElection.Follow(1, 1, 1, order, claims, null, out e, passed) == 1, "without the word (a PC that took 2 for gone steps back down)");
                passed[3] = 2; claims[3] = 4;
                Check(HostElection.Follow(1, 1, 1, order, claims, null, out e, passed) == 1, "more than two up");
                claims[3] = 0; passed[3] = 0; claims[4] = 3; passed[4] = 2;
                Check(HostElection.Follow(1, 1, 1, order, claims, null, out e, passed) == 1, "only the one right after it may pass it over");
                claims[3] = 3; passed[3] = 2; claims[4] = 0; passed[4] = 0; claims[2] = 2;
                Check(HostElection.Follow(1, 1, 1, order, claims, null, out e, passed) == 3 && e == 3, "the one passed over claims after all: it, then the one after it");
                Check(HostElection.Follow(3, 3, 3, order, claims, null, out e, passed) == 3 && e == 3, "from the new host's record the one passed over is not reached again");
                Check(HostElection.PassOver(order, new List<ulong> { 1, 2, 4 }, 1, 2, null) == 4 &&
                      HostElection.Follow(1, 1, 1, order, new Dictionary<ulong, int> { { 2, 0 }, { 4, 3 } }, null, out e, new Dictionary<ulong, ulong> { { 2, 0 }, { 4, 2 } }) == 4 && e == 3,
                      "a successor gone between them is skipped as well"); });
            Test("Host claims (R295): only the next in line counts, one epoch up, and successors are followed one after another", () => {
                var order = new List<ulong> { 2, 3, 4 };
                int e;
                var claims = new Dictionary<ulong, int> { { 2, 0 }, { 3, 2 }, { 4, 0 }, { 9, 2 } };
                Check(HostElection.Follow(1, 1, 1, order, claims, null, out e) == 1 && e == 1, "out of turn (3 while 2 is here) or outside the order (9)");
                claims[2] = 2;
                Check(HostElection.Follow(1, 1, 1, order, claims, null, out e) == 2 && e == 2, "the next in line takes over");
                claims[2] = 5;
                Check(HostElection.Follow(1, 1, 1, order, claims, null, out e) == 1 && e == 1, "too large a number");
                claims[2] = int.MaxValue;
                Check(HostElection.Follow(1, 1, 1, order, claims, null, out e) == 1 && e == 1, "int.MaxValue");
                claims[2] = 2; claims[3] = 2;
                Check(HostElection.Follow(1, 1, 1, order, claims, null, out e) == 2 && e == 2, "two that both stepped in settle on the one in line");
                claims[3] = 3;
                Check(HostElection.Follow(1, 1, 1, order, claims, null, out e) == 3 && e == 3, "a successor that went quiet is followed by its own");
                // 2 took over at epoch 2 and left before this PC heard of it.
                Check(HostElection.Follow(1, 1, 1, order, new Dictionary<ulong, int> { { 3, 3 }, { 4, 0 } }, null, out e) == 3 && e == 3, "one more for a successor gone");
                Check(HostElection.Follow(1, 1, 1, order, new Dictionary<ulong, int> { { 3, 4 }, { 4, 0 } }, null, out e) == 1, "but not two");
                Check(HostElection.Follow(1, 1, 2, order, new Dictionary<ulong, int> { { 2, 3 } }, null, out e) == 2 && e == 3, "this PC's own epoch counts as seen");
                Check(HostElection.Follow(2, 3, 3, order, new Dictionary<ulong, int> { { 2, 2 }, { 3, 2 } }, null, out e) == 2 && e == 3, "old claims below the record");
                var fallback = new[] { new HostElection.Candidate { Id = 7, Fitness = 900 }, new HostElection.Candidate { Id = 8, Fitness = 300 } };
                Check(HostElection.Follow(1, 1, 1, order, new Dictionary<ulong, int> { { 7, 2 }, { 8, 0 } }, fallback, out e) == 7 && e == 2, "nobody published here: the fittest");
                Check(HostElection.NextEpoch(1) == 2 && HostElection.NextEpoch(-4) == 1 && HostElection.NextEpoch(int.MaxValue) == int.MaxValue, "next epoch never wraps");
                Check(HostElection.ClaimLimit(2, 1) == 4 && HostElection.ClaimLimit(int.MaxValue, 3) == int.MaxValue, "limit never wraps"); });
            Test("Frame monitor: five slow seconds are struggling, one loading hitch is not", () => {
                var m = new FrameMonitor(); double t = 0;
                for (; t < 10; t += .1) m.Add(16, t);
                m.Add(5000, t); Check(m.AverageMs < FrameMonitor.StruggleMs && !m.Struggling(t + 10), "one hitch");
                double slowFrom = -1;
                for (int i = 0; i < 200; i++, t += .1) { m.Add(60, t); if (slowFrom < 0 && m.AverageMs > FrameMonitor.StruggleMs) slowFrom = t; }
                Check(slowFrom > 0 && m.Struggling(t) && m.Struggling(slowFrom + 5.01) && !m.Struggling(slowFrom + 4.9), "sustained slowness");
                for (int i = 0; i < 100; i++, t += .1) m.Add(16, t);
                Check(!m.Struggling(t) && m.AverageMs < 20, "recovered"); });
            Test("Match start: the host starts when everyone is ready or the slowest had its wait", () => {
                Check(MatchStart.ShouldStart(new[] { 100, 100, 100 }, 0), "all ready");
                Check(!MatchStart.ShouldStart(new[] { 100, 99, 100 }, MatchStart.MaxWait - .01), "one short, still waiting");
                Check(MatchStart.ShouldStart(new[] { 100, 20 }, MatchStart.MaxWait), "waited long enough");
                Check(MatchStart.ShouldStart(new int[0], 0), "nobody to wait for");
                Check(MatchStart.ClientGiveUp > MatchStart.MaxWait + MatchStart.Lead, "a client outlasts the host's wait"); });
            Test("Match start: load reports and start times survive the lobby as text", () => {
                Check(MatchStart.Parse("64") == 64 && MatchStart.Parse("140") == 100 && MatchStart.Parse("-3") == 0 && MatchStart.Parse("x") == 0 && MatchStart.Parse(null) == 0, "percent");
                Check(MatchStart.Format(250) == "100", "clamped");
                double at = 1790700000.25;
                Check(Math.Abs(MatchStart.ParseTime(MatchStart.FormatTime(at)) - at) < .001, "time round trip");
                Check(MatchStart.ParseTime("") == 0 && MatchStart.ParseTime("NaN") == 0 && MatchStart.ParseTime("-5") == 0 && MatchStart.ParseTime("Infinity") == 0, "unusable times");
                Check(MatchStart.WorthPublishing(0, -1) && !MatchStart.WorthPublishing(9, 0) && MatchStart.WorthPublishing(10, 0) &&
                      MatchStart.WorthPublishing(100, 95) && !MatchStart.WorthPublishing(100, 100), "publishing"); });
            Test("Load progress fills 0-70 while loading, holds at 72 while switching on, then warms up to 100", () => {
                Check(LoadProgress.Percent(LoadStage.Loading, 0) == 0 && LoadProgress.Percent(LoadStage.Loading, .45) == 35 &&
                      LoadProgress.Percent(LoadStage.Loading, .9) == 70 && LoadProgress.Percent(LoadStage.Loading, 1) == 70, "loading");
                Check(LoadProgress.Percent(LoadStage.Opening, .5) == 72, "opening");
                Check(LoadProgress.Percent(LoadStage.WarmingUp, 0) == 75 && LoadProgress.Percent(LoadStage.WarmingUp, 1) == 99, "warming up never claims ready");
                Check(LoadProgress.Percent(LoadStage.Ready, 0) == 100 && LoadProgress.Percent(LoadStage.Loading, double.NaN) == 0, "ready and bad input"); });
            Test("Warm-up waits for a run of smooth frames, restarts the run on a stutter, and gives up waiting", () => {
                var w = new WarmupMeter();
                for (int i = 0; i < 40; i++) w.Add(16);
                Check(w.Done && w.Fraction == 1, "smooth frames");
                var s = new WarmupMeter();
                for (int i = 0; i < 30; i++) s.Add(16);
                s.Add(400); Check(!s.Done && s.Stable == 0, "a stutter restarts the run");
                for (int i = 0; i < WarmupMeter.StableFrames; i++) s.Add(16);
                Check(s.Done, "smooth again");
                var slow = new WarmupMeter();
                for (int i = 0; i < 200 && !slow.Done; i++) slow.Add(80);
                Check(slow.Done && slow.Elapsed >= WarmupMeter.MaxSeconds && slow.Elapsed < WarmupMeter.MaxSeconds + .1, "never smooth, stops waiting");
                var early = new WarmupMeter();
                for (int i = 0; i < 20; i++) early.Add(5);
                Check(!early.Done && early.Fraction < 1, "too soon even when smooth"); });
            Test("Starters (R538): a started match knows who it started with, who is away, and gives a player back only their own seat", () => {
                var starters = new List<Starters.Seat>();
                for (int k = 0; k < 3; k++) starters.Add(new Starters.Seat { Id = (ulong)(10 + k), Team = 0, Slot = k });
                for (int k = 0; k < 3; k++) starters.Add(new Starters.Seat { Id = (ulong)(20 + k), Team = 1, Slot = k });
                var seated = new HashSet<ulong> { 10, 11, 12, 20, 22 };
                Check(Starters.Away(starters, seated, 0) == 0 && Starters.Away(starters, seated, 1) == 1, "who is away");
                seated.Add(99);   // someone the match did not start with changes nothing
                Check(Starters.Away(starters, seated, 1) == 1 && Starters.Away(null, seated, 0) == 0 && Starters.Away(starters, null, 0) == 0, "strangers and nothing known");
                Check(Starters.SeatOf(starters, 21, out var seat) && seat.Team == 1 && seat.Slot == 1, "a starter's own seat");
                Check(!Starters.SeatOf(starters, 99, out _) && !Starters.SeatOf(starters, 0, out _) && !Starters.SeatOf(null, 21, out _), "nobody else has one");
                Check(TeamReservations.ValidRequest(1, 101, "t", new ulong[] { 1, 2 }) && !TeamReservations.ValidRequest(1, 101, "t", new ulong[] { 2 }) &&
                      !TeamReservations.ValidRequest(1, 101, "t", new ulong[] { 1, 1 }) && !TeamReservations.ValidRequest(1, 101, "t", null), "request shape"); });
            Test("Starters (R538): the room keeps the starters and the team sizes as text", () => {
                var two = new[] { new Starters.Seat { Id = 76561198000000001, Team = 1, Slot = 3 }, new Starters.Seat { Id = 5, Team = 0, Slot = 0 } };
                Check(Starters.Encode(two) == "76561198000000001:1:3;5:0:0", "as text: " + Starters.Encode(two));
                var back = Starters.Decode(Starters.Encode(two));
                Check(back.Count == 2 && back[0].Id == 76561198000000001 && back[0].Team == 1 && back[0].Slot == 3 && back[1].Id == 5 && back[1].Team == 0, "round trip");
                Check(Starters.Encode(new Starters.Seat[0]) == "" && Starters.Decode(null).Count == 0 && Starters.Decode("").Count == 0, "nobody");
                // A zero id, a third team, a seventh seat, a word for a number, a seat taken twice, an id twice, a field too many.
                var messy = Starters.Decode("0:0:0;7:2:0;8:0:6;9:0:x;10:1:1;11:1:1;10:0:2;12:0:0:5");
                Check(messy.Count == 1 && messy[0].Id == 10 && messy[0].Team == 1 && messy[0].Slot == 1, "bad entries kept: " + messy.Count);
                var many = string.Join(";", Enumerable.Range(0, 20).Select(k => (100 + k) + ":" + (k % 2) + ":" + (k / 2 % 6)));
                Check(Starters.Decode(many).Count <= 12, "more starters than a match has seats");
                Check(Starters.EncodeCapacity(6, 5) == "6,5" && Starters.DecodeCapacity("6,5").SequenceEqual(new[] { 6, 5 }), "sizes");
                Check(Starters.DecodeCapacity("") == null && Starters.DecodeCapacity("7,6") == null && Starters.DecodeCapacity("6") == null &&
                      Starters.DecodeCapacity("-1,6") == null && Starters.DecodeCapacity("a,b") == null, "bad sizes"); });
            Test("Chat: a line is one clean line of at most eighty characters, and only chat lines decode", () => {
                Check(ChatText.Clean("  안녕\n하세요\t\t 폰 러시  ") == "안녕 하세요 폰 러시", "white space");
                Check(ChatText.Clean("a\u202Eb\u200Bc\u0007d") == "abc d", "control and format characters");
                Check(ChatText.Clean(new string('가', 200)).Length == ChatText.MaxLength && ChatText.Clean(null) == "" && ChatText.Clean(" \n ") == "", "length");
                string emoji = new string('a', ChatText.MaxLength - 1) + "\U0001F600";
                Check(ChatText.Clean(emoji) == new string('a', ChatText.MaxLength - 1), "surrogate pair kept whole or dropped");
                Check(ChatText.TryDecode(ChatText.Encode(ChatChannel.Party, 1, " 2랭크까지 같이 가자 "), out var channel, out int team, out string text) &&
                      channel == ChatChannel.Party && text == "2랭크까지 같이 가자", "party round trip");
                Check(ChatText.TryDecode(ChatText.Encode(ChatChannel.Team, 1, "부축 갈게"), out channel, out team, out text) &&
                      channel == ChatChannel.Team && team == 1 && text == "부축 갈게", "team round trip");
                Check(ChatText.TryDecode(ChatText.Encode(ChatChannel.All, 0, "gg"), out channel, out _, out _) && channel == ChatChannel.All, "all round trip");
                Check(!ChatText.TryDecode("{\"kind\":\"reserve\"}", out _, out _, out _) && !ChatText.TryDecode("CFC1|x|hi", out _, out _, out _) &&
                      !ChatText.TryDecode("CFC1|a|   ", out _, out _, out _) && !ChatText.TryDecode("CFC1|a", out _, out _, out _) &&
                      !ChatText.TryDecode(null, out _, out _, out _), "not chat");
                Check(ChatText.Label(ChatChannel.Party) == "파티" && ChatText.Label(ChatChannel.All) == "전체" && ChatText.Label(ChatChannel.Team) == "팀", "labels");
                Check(ChatText.Next(ChatChannel.Party, c => true) == ChatChannel.Team && ChatText.Next(ChatChannel.Team, c => true) == ChatChannel.All && ChatText.Next(ChatChannel.All, c => c != ChatChannel.Friend) == ChatChannel.Party &&
                      ChatText.Next(ChatChannel.Party, c => c != ChatChannel.Team) == ChatChannel.All && ChatText.Next(ChatChannel.All, c => false) == ChatChannel.All, "tab order"); });
            Test("Chat: one line a second, numbered per channel, fifty kept per channel, unread counted", () => {
                var throttle = new ChatThrottle();
                Check(throttle.TryPass(10) && !throttle.TryPass(10.5) && throttle.TryPass(11) && !throttle.TryPass(11.99), "one a second");
                var log = new ChatLog();
                log.Add(ChatChannel.Party, 0, "", "캐슬링 님이 파티에 들어왔어요", true, false, 0);
                log.Add(ChatChannel.Party, 7, "퀸사이드", "폰 러시 한 판", false, false, 1);
                var mine = log.Add(ChatChannel.Party, 8, "나이트메어", "ㄱㄱ", false, true, 2);
                var all = log.Add(ChatChannel.All, 7, "퀸사이드", "hi", false, false, 3);
                Check(mine.Number == 3 && all.Number == 1 && log.Unread(ChatChannel.Party) == 2 && log.Unread(ChatChannel.All) == 1, "numbers and unread");
                log.MarkRead(ChatChannel.Party); Check(log.Unread(ChatChannel.Party) == 0 && log.Unread(ChatChannel.All) == 1, "mark read");
                int version = log.Version;
                for (int i = 0; i < ChatLog.Capacity; i++) log.Add(ChatChannel.Team, 7, "퀸사이드", "t" + i, false, false, 4);
                Check(log.In(ChatChannel.Team).Count() == ChatLog.Capacity && log.In(ChatChannel.Party).Count() == 3 && log.Version > version, "capacity");
                log.Add(ChatChannel.Team, 7, "퀸사이드", "last", false, false, 5);
                Check(log.In(ChatChannel.Team).Count() == ChatLog.Capacity && log.In(ChatChannel.Team).First().Text == "t1" && log.In(ChatChannel.Team).Last().Number == 51, "oldest dropped");
                log.Clear(ChatChannel.Team); version = log.Version; log.Clear(ChatChannel.Team);
                Check(!log.In(ChatChannel.Team).Any() && log.Version == version && log.Add(ChatChannel.Team, 7, "", "again", false, false, 6).Number == 1 && log.In(ChatChannel.Party).Count() == 3, "clear"); });
            Test("R862 friend chat: one conversation per friend, unread per friend, the game's limits out and Steam's longer lines in", () => {
                Check(FriendChatText.Outgoing("  안녕\n친구  ") == "안녕 친구" && FriendChatText.Outgoing(new string('a', 200)).Length == ChatText.MaxLength, "outgoing is a chat line");
                Check(FriendChatText.Incoming(new string('b', 500)).Length == FriendChatText.MaxIncoming && FriendChatText.Incoming(" \n ") == "", "incoming keeps a Steam line up to its own limit");
                Check(FriendChatText.Preview("짧은 말") == "짧은 말" && FriendChatText.Preview(new string('c', 60)) == new string('c', FriendChatText.PreviewLength) + "…", "preview");
                Check(ChatText.Label(ChatChannel.Friend) == "친구" && !ChatText.TryDecode(ChatText.Encode(ChatChannel.Friend, 0, "hi"), out _, out _, out _), "a friend line never travels as lobby chat");
                // R1024: the friend channel joined the Tab order, after 전체.
                Check(ChatText.Next(ChatChannel.All, c => true) == ChatChannel.Friend && ChatText.Next(ChatChannel.Friend, c => true) == ChatChannel.Party &&
                      ChatText.Next(ChatChannel.Team, c => c != ChatChannel.All) == ChatChannel.Friend, "Tab reaches the friend channel after 전체");
                var book = new FriendChatBook();
                Check(book.Add(0, false, "hi", 0) == null && book.Add(5, true, "   ", 0) == null && book.Version == 0, "nothing to add");
                var first = book.Add(5, false, "같이 할래?", 1);
                book.Add(5, true, "ㄱㄱ", 2);
                book.Add(9, false, "gg", 3);
                Check(first.Number == 1 && book.Lines(5).Count == 2 && book.Lines(5)[1].Number == 2 && book.Lines(5)[1].Mine && book.Lines(7).Count == 0, "lines per friend");
                Check(book.Unread(5) == 1 && book.Unread(9) == 1 && book.TotalUnread == 2 && book.LastFrom == 9, "unread counts only the friend's lines");
                Check(book.Recent.Count == 2 && book.Recent[0] == 9 && book.Recent[1] == 5, "latest conversation first");
                int version = book.Version;
                book.MarkRead(5);
                Check(book.Unread(5) == 0 && book.TotalUnread == 1 && book.Version > version, "mark read");
                version = book.Version; book.MarkRead(5);
                Check(book.Version == version, "reading twice changes nothing");
                book.Viewing = 9; book.Add(9, false, "한 판 더", 4);
                Check(book.Unread(9) == 1, "a line in the conversation on screen is read as it comes");
                for (int i = 0; i < FriendChatBook.Capacity + 5; i++) book.Add(5, false, "m" + i, 5);
                Check(book.Lines(5).Count == FriendChatBook.Capacity && book.Lines(5)[0].Text == "m5" && book.Lines(5)[FriendChatBook.Capacity - 1].Number == 2 + FriendChatBook.Capacity + 5, "oldest dropped, numbers go on");
                var many = new FriendChatBook();
                many.Add(1, false, "unread, kept", 0);
                for (ulong f = 2; f < 2 + FriendChatBook.ConversationsKept + 3; f++) { many.Add(f, true, "hi", 1); }
                Check(many.Recent.Count == FriendChatBook.ConversationsKept && many.Lines(1).Count == 1 && many.Lines(2).Count == 0 &&
                      many.Lines(1 + FriendChatBook.ConversationsKept + 3).Count == 1, "the quietest read conversations go first"); });
            Test("R1024 chat filter: digits, symbols and spaced-out letters slipped into a swear are starred, ordinary words are not", () => {
                Check(ChatFilter.Mask("시발") == "**" && ChatFilter.Mask("아 씨발 진짜") == "아 ** 진짜", "plain");
                Check(ChatFilter.Mask("시1발") == "***" && ChatFilter.Mask("ㅅ.ㅂ") == "***" && ChatFilter.Mask("씨~!발아") == "****아", "filler between the letters");
                Check(ChatFilter.Mask("f-u-c-k you") == "******* you" && ChatFilter.Mask("FuCk") == "****" && ChatFilter.Mask("s.h.i.t") == "*******", "English, any case");
                Check(ChatFilter.Mask("시 발") == "* *" && ChatFilter.Mask("f u c k") == "* * * *", "spaced out on its own");
                Check(ChatFilter.Mask("개 새로운 맵") == "개 새로운 맵" && ChatFilter.Mask("1등 시 발표") == "1등 시 발표", "a space between two ordinary words is not filler");
                Check(ChatFilter.Mask("1") == "1" && ChatFilter.Mask("gg 1:1 ㄱㄱ") == "gg 1:1 ㄱㄱ" && ChatFilter.Mask("") == "" && ChatFilter.Mask(null) == null, "nothing to hide"); });
            Test("R1024 chat commands: /w names a friend by the start of their name, /r answers, // sends a slash", () => {
                Check(ChatCommands.Parse("안녕").Kind == ChatCommandKind.None && ChatCommands.Parse("안녕").Rest == "안녕", "a plain line");
                Check(ChatCommands.Parse("//샵").Kind == ChatCommandKind.None && ChatCommands.Parse("//샵").Rest == "/샵", "a slash line");
                var w = ChatCommands.Parse(" /w 캐슬링 한 판 ㄱ ");
                Check(w.Kind == ChatCommandKind.Whisper && w.Rest == "캐슬링 한 판 ㄱ", "whisper");
                Check(ChatCommands.Parse("/귓 a b").Kind == ChatCommandKind.Whisper && ChatCommands.Parse("/ㅈ a b").Kind == ChatCommandKind.Whisper &&
                      ChatCommands.Parse("/W a b").Kind == ChatCommandKind.Whisper, "whisper words");
                var r = ChatCommands.Parse("/r   ㅇㅋ 지금 감");
                Check(r.Kind == ChatCommandKind.Reply && r.Rest == "ㅇㅋ 지금 감" && ChatCommands.Parse("/답").Kind == ChatCommandKind.Reply && ChatCommands.Parse("/답").Rest == "", "reply");
                Check(ChatCommands.Parse("/?").Kind == ChatCommandKind.Help && ChatCommands.Parse("/도움").Kind == ChatCommandKind.Help, "help");
                var u = ChatCommands.Parse("/춤 1");
                Check(u.Kind == ChatCommandKind.Unknown && u.Word == "춤", "unknown");
                var friends = new Dictionary<ulong, string> { { 1, "캐슬링" }, { 2, "Pawn King" }, { 3, "Pawn" }, { 4, "퀸사이드" }, { 5, "퀸즈갬빗" } };
                Check(ChatCommands.PickFriend("캐슬링 한 판?", friends, out ulong id, out string line) == FriendPick.Found && id == 1 && line == "한 판?", "whole name");
                Check(ChatCommands.PickFriend("pawn king hi", friends, out id, out line) == FriendPick.Found && id == 2 && line == "hi", "longest name with a space wins");
                Check(ChatCommands.PickFriend("Pawn hi", friends, out id, out line) == FriendPick.Found && id == 3 && line == "hi", "shorter name exactly");
                Check(ChatCommands.PickFriend("캐슬 ㄱㄱ", friends, out id, out line) == FriendPick.Found && id == 1 && line == "ㄱㄱ", "start of one name");
                var names = new List<string>();
                Check(ChatCommands.PickFriend("퀸 ㄱㄱ", friends, out id, out line, names) == FriendPick.Ambiguous && names.Count == 2, "start of two names");
                Check(ChatCommands.PickFriend("\"Pawn King\" yo", friends, out id, out line) == FriendPick.Found && id == 2 && line == "yo", "quoted name");
                Check(ChatCommands.PickFriend("캐슬링", friends, out id, out line) == FriendPick.NoText && id == 1, "a name with nothing to say");
                var twice = new[] { new KeyValuePair<ulong, string>(7, "Rookie"), new KeyValuePair<ulong, string>(7, "Rookie Kim") };
                Check(ChatCommands.PickFriend("Roo hi", twice, out id, out line) == FriendPick.Found && id == 7 && line == "hi", "one friend under two names is not two");
                Check(ChatCommands.PickFriend("룩 hi", friends, out id, out line) == FriendPick.NotFound && ChatCommands.PickFriend("", friends, out id, out line) == FriendPick.NotFound, "no such friend"); });
            Test("R1024 friend chat partner: the latest conversation either way", () => {
                var book = new FriendChatBook();
                Check(book.Partner == 0, "none yet");
                book.Add(5, false, "hi", 1); Check(book.Partner == 5, "who wrote");
                book.Add(9, true, "yo", 2); Check(book.Partner == 9 && book.LastFrom == 5, "who I wrote to; /r still answers 5");
                var log = new ChatLog();
                var e = log.Add(ChatChannel.Friend, 1, "캐슬링", "ㄱㄱ", false, true, 3);
                Check(e.To == 0 && e.ToName == "" && log.Unread(ChatChannel.Friend) == 0, "a sent friend line is not unread"); });
            Test("Result screen: crossing order, the winners' first four marked and the fourth clinches", () => {
                var r = MatchResult.Example(0);
                var order = r.FinishOrder();
                Check(string.Join(",", order.Select(l => l.Player.Name)) == "퀸사이드,프로모션,폰돌이,블리츠,갬빗,오프닝", "crossing order");
                Check(order.Select(l => l.Place).SequenceEqual(new[] { 1, 2, 3, 4, 5, 6 }), "overall places");
                Check(order.Where(l => l.CountsToWin).Select(l => l.Player.Name).SequenceEqual(new[] { "퀸사이드", "폰돌이", "블리츠", "오프닝" }), "winners' four");
                Check(order.Count(l => l.Clinched) == 1 && order.Single(l => l.Clinched).Player.Name == "오프닝" && order.Single(l => l.Clinched).TeamPlace == 4, "fourth clinches");
                Check(order.Single(l => l.Player.Name == "갬빗").TeamPlace == 2 && !order.Single(l => l.Player.Name == "갬빗").CountsToWin, "losers never count");
                Check(r.FinishedCount(0) == 4 && r.FinishedCount(1) == 2 && r.GoalCount(0) == 4 && r.GoalCount(1) == 2, "goal counts");
                Check(r.Players.Single(p => p.Self).Name == "폰돌이" && MatchResult.Example(1).Players.Single(p => p.Self).Name == "갬빗", "whose screen"); });
            Test("Result screen: non-finishers nearest first, distances rounded up, clock, majority and draws", () => {
                var r = MatchResult.Example(1);
                Check(string.Join(",", r.NotFinished(1).Select(p => p.Name)) == "스테일메이트,캐슬링,스큐어,포크", "black nearest first");
                Check(string.Join(",", r.NotFinished(0).Select(p => p.Name)) == "룩앤롤,앙파상", "white nearest first");
                r.Players.Add(new ResultPlayer { Name = "봇", Team = 1, MetersLeft = -1 });
                Check(r.NotFinished(1).Last().Name == "봇", "unknown distance last");
                Check(MatchResult.Meters(12f) == "12m" && MatchResult.Meters(11.2f) == "12m" && MatchResult.Meters(-1) == "-", "meters");
                Check(MatchResult.Clock(252) == "4:12" && MatchResult.Clock(59.99) == "0:59" && MatchResult.Clock(-1) == "-" && MatchResult.Clock(double.NaN) == "-", "clock");
                Check(MatchResult.MajorityOf(2) == 2 && MatchResult.MajorityOf(3) == 2 && MatchResult.MajorityOf(4) == 3 && MatchResult.MajorityOf(5) == 3 && MatchResult.MajorityOf(6) == 4, "majority");
                var draw = MatchResult.Example(0); draw.WinningTeam = -1;
                Check(!draw.FinishOrder().Any(l => l.CountsToWin || l.Clinched), "a draw marks nobody"); });
            Test("Client obstacles follow the host's stamped time, not the Steam clock", () => {
                // Host: obstacle time = its physics time + an offset; snapshots every 1/30 s.
                // Client: receives them late by a varying delay, draws 110 ms behind the newest.
                const double offset = 1759000000.0;
                Func<double, double> Host = ms => ms / 1000.0 + offset;
                double playback = 5000 - 110;
                // The drawn moment (4890) lies between the snapshots stamped 4866.667 and 4900.
                double obstacle = HostObstacleClock.Interpolate(Host(4866.667), Host(4900), (playback - 4866.667) / 33.333);
                Check(Math.Abs(obstacle - Host(playback)) < 1e-5, "interpolated obstacle time is not the drawn moment");
                // The old estimate (Steam clock - 110 ms) misses by the one-way delay plus any clock skew.
                double oneWay = 0.08, skew = 0.3;
                double steamEstimate = Host(5000 + oneWay * 1000) + skew - 0.110;
                Check(Math.Abs(steamEstimate - Host(playback)) > 0.35, "scenario should reproduce the old error");
                Check(HostObstacleClock.Interpolate(1, 2, -1) == 1 && HostObstacleClock.Interpolate(1, 2, 3) == 2, "clamp"); });
            Test("Host obstacle clock runs between samples, never shakes back, resets on a new stream", () => {
                var c = new HostObstacleClock(); Check(!c.HasSample && c.Now(1) == 0, "empty");
                c.Sample(100.0, 10.0, 1.0);
                Check(Math.Abs(c.Now(10.05) - 100.05) < 1e-9, "runs on between samples");
                Check(Math.Abs(c.Now(10.5) - 100.1) < 1e-9, "extrapolation is capped");
                c.Sample(100.02, 10.06, 1.0);   // slightly behind what was already shown
                Check(Math.Abs(c.Now(10.06) - 100.1) < 1e-9, "stepped backwards");
                Check(Math.Abs(c.Now(10.2) - 100.12) < 1e-9, "did not resume");
                c.Sample(50.0, 11.0, 1.0);      // a new match or a teleport: far behind
                Check(Math.Abs(c.Now(11.0) - 50.0) < 1e-9, "large jump back not taken");
                c.Sample(200.0, 12.0, 1.15);
                Check(Math.Abs(c.Now(12.04) - (200.0 + 0.04 * 1.15)) < 1e-9, "playback rate ignored");
                c.Sample(double.NaN, 13.0, 1.0); Check(Math.Abs(c.Now(12.04) - (200.0 + 0.04 * 1.15)) < 1e-9, "NaN accepted");
                // R504: a host that became a client holds the time it showed until the new host's stream (the playback
                // delay behind) passes it; a cleared clock took that stream at once and every obstacle stepped back.
                var h = new HostObstacleClock(); h.Hold(500.0, 20.0);
                Check(h.HasSample && Math.Abs(h.Now(20.0) - 500.0) < 1e-9, "not held from the host's own time");
                h.Sample(499.86, 20.02, 1.0);
                Check(h.Now(20.02) >= 500.0 && h.Now(20.1) >= 500.0, "stepped back to the new host's stream");
                h.Sample(500.05, 20.2, 1.0);
                Check(Math.Abs(h.Now(20.2) - 500.05) < 1e-9, "did not take the new stream once it passed");
                h.Hold(double.NaN, 21.0); Check(Math.Abs(h.Now(20.2) - 500.05) < 1e-9, "NaN held");
                c.Clear(); Check(!c.HasSample, "clear"); });
            Test("Player name: two to twelve Hangul, Latin letters or digits, one space between words", () => {
                Check(!PlayerNames.Check("", false).Ok && PlayerNames.Check("   ", true).Error == "", "empty says nothing");
                Check(PlayerNames.Check("체스러버", false).Ok && PlayerNames.Check(" Knight 7 ", false).Ok, "plain names");
                Check(PlayerNames.Check("룩", false).Error == "2자 이상", "too short");
                Check(PlayerNames.Check("가나다라마바사아자차카타파", false).Error == "12자까지", "too long");
                Check(PlayerNames.Check("룩!", false).Error == "쓸 수 없는 글자" && PlayerNames.Check("<b>퀸</b>", false).Error == "쓸 수 없는 글자", "symbols");
                // R749: Chinese characters, simplified and traditional, alone or mixed; kana still refused.
                Check(PlayerNames.Check("龙骑士", false).Ok && PlayerNames.Check("王小明 7", false).Ok && PlayerNames.Check("國王 Rook", false).Ok, "hanzi names");
                Check(PlayerNames.Check("龙", false).Error == "2자 이상" && PlayerNames.Check("ナイト", false).Error == "쓸 수 없는 글자", "hanzi length, kana");
                Check(PlayerNames.Check("管理员1", false).Error == "쓸 수 없는 말" && PlayerNames.Check("笨 蛋", false).Error == "쓸 수 없는 말", "Chinese banned words");
                Check(PlayerNames.Showable("龙骑士"), "a published hanzi name shows");
                // R790: the Russian alphabet too (Ё included); other Cyrillic letters and Russian banned words refused.
                Check(PlayerNames.Check("Ферзь", false).Ok && PlayerNames.Check("Ёжик 7", false).Ok && PlayerNames.Check("Иван Rook", false).Ok && PlayerNames.Showable("Ферзь"), "Russian names");
                Check(PlayerNames.Check("Ґава", false).Error == "쓸 수 없는 글자" && PlayerNames.Check("Админ", false).Error == "쓸 수 없는 말", "other Cyrillic, Russian banned words");
                Check(PlayerNames.Check("철벽  룩", false).Error == "띄어쓰기는 한 칸", "double space"); });
            Test("Player name: an unfinished syllable waits while typing, then reads as an error", () => {
                var typing = PlayerNames.Check("체스ㄹ", true);
                Check(!typing.Ok && typing.Error == "", "quiet while the IME composes");
                Check(PlayerNames.Check("체스ㄹ", false).Error == "다 쓰지 않은 글자", "named once the field is left");
                Check(PlayerNames.Check("ㅋㅋ", true).Error == "" && PlayerNames.Check("ㅋㅋ", false).Error == "다 쓰지 않은 글자", "jamo only"); });
            Test("Player name: banned words anywhere, and gm only as a whole word", () => {
                Check(PlayerNames.Check("바보 폰", false).Error == "쓸 수 없는 말" && PlayerNames.Check("운 영 자", false).Error == "쓸 수 없는 말", "Korean, spaces ignored");
                Check(PlayerNames.Check("ADMIN1", false).Error == "쓸 수 없는 말" && PlayerNames.Check("gm King", false).Error == "쓸 수 없는 말", "Latin");
                Check(PlayerNames.Check("Sigma", false).Ok && PlayerNames.Check("Ogm2", false).Ok, "gm inside a word is fine"); });
            Test("Player name: tidy keeps one space, others' names show only when already valid and tidy", () => {
                Check(PlayerNames.Tidy("  철벽   룩 ") == "철벽 룩" && PlayerNames.Tidy(null) == "", "tidy");
                Check(PlayerNames.Showable("철벽 룩") && !PlayerNames.Showable(" 철벽 룩") && !PlayerNames.Showable("철벽  룩"), "untidy refused");
                Check(!PlayerNames.Showable("") && !PlayerNames.Showable("관리자") && !PlayerNames.Showable("ㅋㅋ"), "invalid refused"); });
            Test("Player name: suggestions are valid and never repeat the current name", () => {
                foreach (var s in PlayerNames.Suggestions) Check(PlayerNames.Check(s, false).Ok, "suggestion " + s);
                var random = new Random(7);
                string current = PlayerNames.Suggestions[0];
                for (int i = 0; i < 200; i++) { string next = PlayerNames.Suggest(current, random); Check(next != current, "repeated"); current = next; }
                Check(PlayerNames.Suggest("체스러버", null) != "체스러버", "any other name"); });
            Test("Voice packet: round trip, and anything else is refused", () => {
                var voice = new byte[] { 9, 8, 7, 6, 5 };
                var b = VoiceWire.Encode(VoiceChannel.Team, 150, 65535, voice, voice.Length);
                Check(b.Length == VoiceWire.HeaderBytes + 5, "size");
                VoiceChannel ch; int gain, at, len; ushort seq;
                Check(VoiceWire.TryDecode(b, b.Length, out ch, out gain, out seq, out at, out len), "decode");
                Check(ch == VoiceChannel.Team && gain == 150 && seq == 65535 && at == VoiceWire.HeaderBytes && len == 5 && b[at + 4] == 5, "fields");
                Check(VoiceWire.Encode(VoiceChannel.Party, 999, 1, voice, 5)[5] == VoiceWire.MaxGain, "gain capped");
                var bad = (byte[])b.Clone(); bad[0] ^= 1; Check(!VoiceWire.TryDecode(bad, bad.Length, out ch, out gain, out seq, out at, out len), "magic");
                bad = (byte[])b.Clone(); bad[4] = 2; Check(!VoiceWire.TryDecode(bad, bad.Length, out ch, out gain, out seq, out at, out len), "channel");
                Check(!VoiceWire.TryDecode(b, VoiceWire.HeaderBytes, out ch, out gain, out seq, out at, out len), "no voice");
                int big = VoiceWire.HeaderBytes + VoiceWire.MaxPayload + 1;
                Check(!VoiceWire.TryDecode(new byte[big], big, out ch, out gain, out seq, out at, out len), "too big");
                Check(VoiceWire.Newer(1, 65535) && !VoiceWire.Newer(65535, 1) && !VoiceWire.Newer(5, 5), "sequence wraps"); });
            Test("Voice channels: the party when someone else is in it, the team otherwise, the pick when it can be used", () => {
                Check(VoiceRules.Default(true) == VoiceChannel.Party && VoiceRules.Default(false) == VoiceChannel.Team, "default rule");
                Check(VoiceRules.Resolve(null, true, true, true) == VoiceChannel.Party, "party first with a party");
                Check(VoiceRules.Resolve(null, false, true, false) == VoiceChannel.Team, "alone: the team");
                Check(VoiceRules.Resolve(VoiceChannel.Team, true, true, true) == VoiceChannel.Team, "picked the whole team");
                Check(VoiceRules.Resolve(VoiceChannel.Party, false, true, false) == VoiceChannel.Team, "the party left: the team");
                Check(VoiceRules.Resolve(null, true, false, true) == VoiceChannel.Party && VoiceRules.Resolve(VoiceChannel.Team, true, false, true) == VoiceChannel.Party, "lobby: the party");
                Check(VoiceRules.Resolve(null, false, false, false) == null, "nobody to talk to"); });
            Test("Voice heard only from the party or a teammate, and only in a channel I am in", () => {
                Check(VoiceRules.Hear(VoiceChannel.Party, true, false, true, true), "party member");
                Check(!VoiceRules.Hear(VoiceChannel.Party, false, true, true, true), "a teammate cannot speak as party");
                Check(VoiceRules.Hear(VoiceChannel.Team, false, true, true, true), "teammate");
                Check(!VoiceRules.Hear(VoiceChannel.Team, true, false, true, true), "the other team, even a party friend");
                Check(!VoiceRules.Hear(VoiceChannel.Party, true, true, false, true) && !VoiceRules.Hear(VoiceChannel.Team, true, true, true, false), "channel left");
                Check(VoiceRules.Label(VoiceChannel.Party) == "파티" && VoiceRules.Label(VoiceChannel.Team) == "팀", "labels"); });
            Test("Voice level: -60 dB and below is 0, full scale 1; 16-bit PCM measured", () => {
                Check(VoiceLevel.FromRms(0) == 0 && VoiceLevel.FromRms(double.NaN) == 0 && VoiceLevel.FromRms(.0005) == 0, "floor");
                Check(Math.Abs(VoiceLevel.FromRms(1) - 1) < 1e-6 && Math.Abs(VoiceLevel.FromRms(.031623) - .5f) < .01, "scale");
                var pcm = new byte[400];
                for (int i = 0; i < 200; i++) { short s = (short)(i % 2 == 0 ? 16384 : -16384); pcm[2 * i] = (byte)s; pcm[2 * i + 1] = (byte)(s >> 8); }
                Check(Math.Abs(VoiceLevel.Rms(pcm, pcm.Length) - .5) < 1e-6 && VoiceLevel.Rms(pcm, 1) == 0 && VoiceLevel.Rms(null, 4) == 0, "rms"); });
            Test("Voice activation opens at the threshold and holds a moment after", () => {
                var g = new VoiceGate();
                Check(!g.Update(0, .2f, .3f), "quiet");
                Check(g.Update(1, .31f, .3f), "loud opens");
                Check(g.Update(1 + VoiceGate.Hold - .01, .1f, .3f), "held after");
                Check(!g.Update(1 + VoiceGate.Hold + .01, .1f, .3f), "then closes");
                g.Update(5, .9f, .3f); g.Reset(); Check(!g.Open && !g.Update(5.01, 0f, .3f), "reset"); });
            Test("Voice mutes: kept as Steam IDs, junk ignored, capped", () => {
                var m = VoiceMuteList.Parse(" 76561198000000001, x, 76561198000000003,,76561198000000001");
                Check(m.Count == 2 && m.Contains(76561198000000001) && m.Contains(76561198000000003), "parse");
                Check(m.Format() == "76561198000000001,76561198000000003", "format sorted");
                Check(m.Set(5, true) && !m.Set(5, true) && m.Set(5, false) && !m.Set(5, false) && !m.Set(0, true), "set");
                Check(VoiceMuteList.Parse(null).Count == 0 && VoiceMuteList.Parse("").Format() == "", "empty");
                var full = new VoiceMuteList();
                for (ulong id = 1; id <= VoiceMuteList.Capacity + 10; id++) full.Set(id, true);
                Check(full.Count == VoiceMuteList.Capacity, "capped"); });
            Test("Voice stream: waits for its cushion, resamples, drops the oldest past the limit, refills after running dry", () => {
                var s = new VoiceStream(8000, .05, .2);   // 400 samples to start, 1600 at most
                var pcm = new byte[600];   // 300 samples of 0.5
                for (int i = 0; i < 300; i++) { pcm[2 * i] = 0; pcm[2 * i + 1] = 0x40; }
                s.Write(pcm, pcm.Length, 1f, 0);
                var stereo = new float[200];   // 100 stereo frames
                Check(s.Read(stereo, 100, 2, 1, 1f) == 0 && stereo[0] == 0f, "silent until primed");
                s.Write(pcm, pcm.Length, 1f, 0);   // 600 waiting now
                Check(s.Read(stereo, 100, 2, 1, 1f) == 100 && Math.Abs(stereo[0] - .5f) < 1e-4 && stereo[0] == stereo[1], "plays, both channels");
                Check(s.Buffered == 500, "a hundred taken");
                var mono = new float[100];
                Check(s.Read(mono, 100, 1, .5, 1f) == 100 && s.Buffered == 450, "half speed takes half as many");
                for (int i = 0; i < 10; i++) s.Write(pcm, pcm.Length, 1f, 1);
                Check(s.Buffered == 1600, "capped at the limit");
                var lots = new float[2000];
                Check(s.Read(lots, 2000, 1, 1, 1f) < 2000 && !s.Playing, "ran dry");
                s.Write(pcm, pcm.Length, 2f, 2);
                Check(s.Read(mono, 10, 1, 1, 1f) == 0, "waits for the cushion again");
                s.Write(pcm, pcm.Length, 2f, 2);
                Check(s.Read(mono, 10, 1, 1, 1f) == 10, "and plays again");
                s.Clear(); Check(s.Buffered == 0 && !s.Playing, "clear");
                var loud = new VoiceStream(8000, .001, .2);   // starts at once
                loud.Write(pcm, pcm.Length, 4f, 0);
                Check(loud.Read(mono, 1, 1, 1, .5f) == 1 && Math.Abs(mono[0] - .5f) < 1e-4, "gain clipped to 1, then volume"); });
            Test("Skill grades: a ring-out or a crowd is !!, a lone hit earns nothing, a miss on an attack is ?", () => {
                var attack=SkillGradeRule.Attack(3); var move=SkillGradeRule.Move(2);
                Check(SkillGrades.Decide(new SkillTally{Enemies=1,RingOuts=1},attack)==SkillGrade.Brilliant,"ring-out");
                Check(SkillGrades.Decide(new SkillTally{Enemies=3},attack)==SkillGrade.Brilliant,"three at once");
                Check(SkillGrades.Decide(new SkillTally{Enemies=2},attack)==SkillGrade.Great,"two of a big three");
                Check(SkillGrades.Decide(new SkillTally{Enemies=1},attack)==SkillGrade.None,"one is plain");
                Check(SkillGrades.Decide(new SkillTally{Enemies=1},move)==SkillGrade.None&&SkillGrades.Decide(new SkillTally{Enemies=2},move)==SkillGrade.Brilliant,"big two");
                Check(SkillGrades.Decide(new SkillTally(),attack)==SkillGrade.Mistake&&SkillGrades.Decide(new SkillTally(),move)==SkillGrade.None,"miss: attacks only");
                Check(SkillGrades.Decide(new SkillTally{Failed=true},move)==SkillGrade.Mistake,"a skill's own whiff");
                Check(SkillGrades.Decide(new SkillTally{Helped=1},move)==SkillGrade.Great,"a save");
                Check(SkillGrades.Decide(new SkillTally{Enemies=1},new SkillGradeRule{Big=3,OneIsGreat=true})==SkillGrade.Great,"edge skills: one is enough"); });
            Test("Skill grades: the caster's fall is ?? or !?, allies' falls ??, and only !! shows to everyone", () => {
                var attack=SkillGradeRule.Attack(3);
                Check(SkillGrades.Decide(new SkillTally{SelfFell=true},attack)==SkillGrade.Blunder,"fell for nothing");
                Check(SkillGrades.Decide(new SkillTally{SelfFell=true,Enemies=1,RingOuts=1},attack)==SkillGrade.Interesting,"took one with it");
                Check(SkillGrades.Decide(new SkillTally{AllyFalls=1},attack)==SkillGrade.Blunder,"only allies fell");
                Check(SkillGrades.Decide(new SkillTally{AllyFalls=1,RingOuts=1,Enemies=1},attack)==SkillGrade.Brilliant,"an enemy out outweighs");
                Check(SkillGrades.ShowsTo(SkillGrade.Brilliant,false)&&!SkillGrades.ShowsTo(SkillGrade.Mistake,false)&&SkillGrades.ShowsTo(SkillGrade.Mistake,true),"who sees");
                Check(!SkillGrades.ShowsTo(SkillGrade.None,true)&&!SkillGrades.ShowsTo(SkillGrade.Missed,true),"nothing to show");
                Check(SkillGrades.Raises(SkillGrade.Mistake,SkillGrade.Brilliant)&&SkillGrades.Raises(SkillGrade.None,SkillGrade.Brilliant),"a late ring-out raises");
                Check(!SkillGrades.Raises(SkillGrade.Brilliant,SkillGrade.Brilliant)&&!SkillGrades.Raises(SkillGrade.Interesting,SkillGrade.Brilliant)&&!SkillGrades.Raises(SkillGrade.None,SkillGrade.Great),"only to !!, once");
                Check(SkillGrades.Symbol(SkillGrade.Interesting)=="!?"&&SkillGrades.Symbol(SkillGrade.Blunder)=="??","symbols"); });
            Test("Sword Fight prototype: pick, countdown, every fall a point, ten wins, and the respawn is the piece it picked (R640)", () => {
                var r = new SwordMatchRules(7); r.Add(1, 0); r.Add(2, 0); r.Add(3, 1);
                Check(r.Pick(1, PieceKind.Knight) && !r.Pick(2, PieceKind.Knight) && r.Pick(3, PieceKind.Knight), "no doubles in a team, across teams fine");
                Check(!r.Pick(1, PieceKind.Queen) && !r.Pick(2, PieceKind.Pawn), "one pick, never a pawn");
                Check(r.InputLocked && r.RingOut(3).Valid == false, "no points before play");
                r.Advance(15.01); Check(r.Phase == SwordPhase.Countdown && r.Get(2).Picked && r.Get(2).Piece != PieceKind.Knight && r.Get(2).Piece != PieceKind.Pawn, "time up: the rest picked");
                r.Advance(3.01); Check(r.Phase == SwordPhase.Playing && !r.InputLocked, "playing");
                for (int i = 0; i < 9; i++)
                {
                    var o = r.RingOut(3); Check(o.Valid && !o.Stole && o.Feed.Cause == SwordCause.Self, "self fall " + i);
                    Check(!r.RingOut(3).Valid, "once per life " + i);
                    Check(!r.TryRespawn(3), "not before 3 s"); r.Advance(3.01); Check(r.TryRespawn(3) && r.Get(3).Piece == PieceKind.Knight && r.Get(3).Alive, "back as its own knight, flag cleared " + i);
                }
                Check(r.White == 9 && r.Phase == SwordPhase.Playing, "nine");
                r.RingOut(3); Check(r.Phase == SwordPhase.Result && r.Winner == 0 && r.Outs[0] == 10, "ten wins"); });
            Test("Sword Fight prototype: the last enemy within 3 s takes the credit, nobody steals a piece (R640), an ally or a stale hit is no credit", () => {
                var r = new SwordMatchRules(1); r.Add(1, 0); r.Add(2, 1); r.Add(3, 1); r.Pick(1, PieceKind.Rook); r.Pick(2, PieceKind.Queen); r.Pick(3, PieceKind.King);
                r.Advance(1); r.Advance(15); r.Advance(3.01);
                r.Get(1).Piece = PieceKind.Pawn;
                r.Hit(1, 2, SwordCause.PawnStep, 0); r.Advance(2.5);
                var o = r.RingOut(2); Check(o.Credit == 1 && !o.Stole && r.Get(1).Piece == PieceKind.Pawn && r.Steals[0] == 0, "a pawn's credit takes no piece");
                Check(o.Feed.Stolen == 255 && o.Feed.Cause == SwordCause.PawnStep, "feed");
                r.Get(1).Piece = PieceKind.Rook;
                r.Hit(1, 3, SwordCause.Sword, 5); o = r.RingOut(3); Check(o.Credit == 1 && !o.Stole && r.Get(1).Piece == PieceKind.Rook, "a piece's credit: no steal");
                r.Advance(3.1); r.TryRespawn(2); Check(r.Get(2).Piece == PieceKind.Queen, "the fallen queen is back a queen");
                r.Advance(3.1); r.TryRespawn(2); r.TryRespawn(3);
                r.Hit(3, 2, SwordCause.Sword, 0); o = r.RingOut(2); Check(o.Credit == 0 && o.Feed.Cause == SwordCause.Self, "an ally's hit is no credit");
                r.Advance(3.1); r.TryRespawn(2);
                r.Get(1).Piece = PieceKind.Pawn; r.Hit(1, 3, SwordCause.Sword, 0); r.Advance(3.2); o = r.RingOut(3); Check(o.Credit == 0 && !o.Stole, "stale after 3 s");
                r.Advance(3.1); r.TryRespawn(3); r.Hit(1, 3, SwordCause.Sword, 0); o = r.RingOut(3); Check(o.Credit == 1 && !o.Stole, "a pawn that fell is no steal"); });
            Test("Sword Fight prototype: a tie at 4:00 goes to sudden death, the next point wins, 60 s more is a draw; the wire carries it", () => {
                var r = new SwordMatchRules(3); r.Add(1, 0); r.Add(2, 1); r.Advance(15.1); r.Advance(3.1);
                r.RingOut(2); r.RingOut(1); for (int i = 0; i < 2401; i++) r.Advance(.1);
                Check(r.Phase == SwordPhase.SuddenDeath, "tie → sudden death");
                r.Advance(3.1); r.TryRespawn(1); r.TryRespawn(2); r.RingOut(1); Check(r.Phase == SwordPhase.Result && r.Winner == 1, "next point wins");
                var d = new SwordMatchRules(3); d.Add(1, 0); d.Add(2, 1); d.Advance(15.1); d.Advance(3.1); d.Advance(240); Check(d.Phase == SwordPhase.SuddenDeath, "0:0 tie");
                d.Advance(60.1); Check(d.Draw, "60 s → draw");
                var w = new SwordMatchRules(5); w.Add(1, 0); w.Add(2, 1); w.Advance(15.1); w.Advance(3.1); w.Advance(200); w.RingOut(2); w.RingOut(1); w.Advance(10);
                Check(w.Phase == SwordPhase.Playing && w.Remaining > 29 && w.Remaining < 31, "clock");
                string text = SwordMatchWire.Encode(w.State(), id => (byte)id); SwordMatchState back = null;
                Check(text.Length < 400 && SwordMatchWire.Decode(text, b => (ulong)b, out back), "round trip " + text);
                Check(back.White == 1 && back.Black == 1 && back.Phase == SwordPhase.Playing && Math.Abs(back.Clock - w.Clock) < .01 && back.Fighters.Count == 2 && back.Feed.Count == 2 && back.Feed[0].Victim == 2, "same state");
                Check(!SwordMatchWire.Decode("9,0,0|", b => 1, out back) && !SwordMatchWire.Decode("x", b => 1, out back), "junk refused"); });
            // R683 (the 11-15 build test: a Sword Fight room stayed "playing" after its result and everyone who left was taken
            // back into it): the host looked for a new phase before and after Advance only, and the point that wins a match
            // is scored by RingOut, later in the same step - the result was never entered on the host. The rules now hand
            // every phase they enter to the host themselves (TakeEntered).
            Test("R683 Sword Fight: every phase the rules enter is handed to the host once - also the result a fall decides, which Advance never reports", () => {
                var r = new SwordMatchRules(7); r.Add(1, 0); r.Add(3, 1); SwordPhase p;
                Check(!r.TakeEntered(out p) && p == SwordPhase.Pick, "nothing is entered at the start");
                r.Advance(15.01); Check(r.TakeEntered(out p) && p == SwordPhase.Countdown && !r.TakeEntered(out p), "the countdown, once");
                r.Advance(3.01); Check(r.TakeEntered(out p) && p == SwordPhase.Playing && !r.TakeEntered(out p), "play, once");
                for (int i = 0; i < 9; i++) { r.RingOut(3); r.Advance(3.01); r.TryRespawn(3); }
                Check(r.White == 9 && r.Phase == SwordPhase.Playing && !r.TakeEntered(out p), "nine points enter nothing");
                // The host's step: Advance, a look at the phase, then the falls. The tenth point ends the match after the look.
                var before = r.Phase; bool seen = r.Advance(1 / 120.0) || r.Phase != before;
                r.RingOut(3);
                before = r.Phase; seen |= r.Advance(1 / 120.0) || r.Phase != before;
                Check(r.Phase == SwordPhase.Result && r.Winner == 0 && !seen, "setup: a look before and after Advance never sees the tenth point's result");
                Check(r.TakeEntered(out p) && p == SwordPhase.Result && !r.TakeEntered(out p), "the result of the tenth point was not handed to the host");
                // Sudden death: the tie is entered by Advance, the point that ends it by the fall; in the order entered.
                var s = new SwordMatchRules(3); s.Add(1, 0); s.Add(2, 1); s.Advance(15.1); s.Advance(3.1); s.Advance(240);
                Check(s.TakeEntered(out p) && p == SwordPhase.Countdown && s.TakeEntered(out p) && p == SwordPhase.Playing
                      && s.TakeEntered(out p) && p == SwordPhase.SuddenDeath && !s.TakeEntered(out p), "the phases in the order they were entered");
                s.RingOut(1); Check(s.Winner == 1 && s.TakeEntered(out p) && p == SwordPhase.Result && !s.TakeEntered(out p), "the sudden-death point's result");
                // Time up with a lead: Advance enters the result itself, as before.
                var t = new SwordMatchRules(5); t.Add(1, 0); t.Add(2, 1); t.Advance(15.1); t.Advance(3.1); t.RingOut(2); while (t.TakeEntered(out p)) { }
                t.Advance(240); Check(t.Phase == SwordPhase.Result && t.TakeEntered(out p) && p == SwordPhase.Result && !t.TakeEntered(out p), "time up");
                // A new host (SwordFightMatch.TakeOver): the state copied in is no phase entered, the fall it then adopts
                // from the bodies is; a result the old host had already shown is not entered again.
                var q = new SwordMatchRules(7); q.Add(1, 0); q.Add(3, 1); q.Advance(15.01); q.Advance(3.01);
                for (int i = 0; i < 9; i++) { q.RingOut(3); q.Advance(3.01); q.TryRespawn(3); }
                var h = new SwordMatchRules(7); h.Add(1, 0); h.Add(3, 1); h.Restore(q.State(), .05);
                Check(h.Phase == SwordPhase.Playing && h.White == 9 && !h.TakeEntered(out p), "a restored phase was handed over as one entered");
                h.Adopt(3, false, PieceKind.Knight, 3);
                Check(h.Phase == SwordPhase.Result && h.TakeEntered(out p) && p == SwordPhase.Result && !h.TakeEntered(out p), "the point a new host adopts from the bodies");
                var e = new SwordMatchRules(7); e.Add(1, 0); e.Add(3, 1); e.Restore(h.State());
                Check(e.Phase == SwordPhase.Result && !e.TakeEntered(out p), "a result taken over was entered again"); });
            // R655 (승규 님 온라인 시험: 바닥이 감지되지 않고 떨어짐): every PC chose its own board (2 or 2.5 m squares); now the
            // host's square side rides in the state and a client builds that board.
            Test("Sword Fight board size: the host's square side rides in the match state; an older text and a wild size are refused", () => {
                var r = new SwordMatchRules(7); r.Add(1, 0); r.Add(2, 1);
                var s = r.State(); s.Cell = 2.5f;
                string text = SwordMatchWire.Encode(s, id => (byte)id); SwordMatchState back = null;
                Check(SwordMatchWire.Decode(text, b => (ulong)b, out back) && Math.Abs(back.Cell - 2.5f) < 1e-4f, "2.5 m back: " + text);
                s.Cell = 2f; text = SwordMatchWire.Encode(s, id => (byte)id);
                Check(SwordMatchWire.Decode(text, b => (ulong)b, out back) && Math.Abs(back.Cell - 2f) < 1e-4f, "2 m back");
                s.Cell = 0f; text = SwordMatchWire.Encode(s, id => (byte)id);
                Check(SwordMatchWire.Decode(text, b => (ulong)b, out back) && back.Cell == 0f, "not said: 0");
                string head = text.Substring(0, text.IndexOf('|')), tail = text.Substring(text.IndexOf('|'));
                string v40 = head.Substring(0, head.LastIndexOf(',')) + tail;
                Check(!SwordMatchWire.Decode(v40, b => (ulong)b, out back), "an older text (12 header fields) refused");
                Check(!SwordMatchWire.Decode(head.Substring(0, head.LastIndexOf(',')) + ",40" + tail, b => (ulong)b, out back)
                    && !SwordMatchWire.Decode(head.Substring(0, head.LastIndexOf(',')) + ",NaN" + tail, b => (ulong)b, out back), "a wild size refused"); });
            // R502: the old host's last text can be a tenth of a second older than the bodies a new host takes over.
            Test("Sword Fight takeover: the new host's rules take who is out and each piece from the bodies, so no piece stays out or falls for ever", () => {
                var r = new SwordMatchRules(4); r.Add(1, 0); r.Add(2, 1); r.Add(3, 1); r.Pick(1, PieceKind.Rook); r.Pick(2, PieceKind.Queen); r.Pick(3, PieceKind.King);
                r.Advance(15.1); r.Advance(3.1);
                Check(!r.Adopt(1, true, PieceKind.Rook, 0) && !r.Adopt(2, true, PieceKind.Queen, 0) && r.White == 0 && r.Black == 0, "bodies that agree change nothing");
                Check(r.Adopt(2, false, PieceKind.Queen, 2.8) && !r.Get(2).Alive && r.White == 1 && r.Feed.Count == 1 && r.Feed[0].Credit == 0 && r.Feed[0].Cause == SwordCause.Self, "a fall in the gap: the point, no credit");
                Check(!r.TryRespawn(2), "back before the body's own count"); r.Advance(2.85); Check(r.TryRespawn(2) && r.Get(2).Piece == PieceKind.Queen, "back after the body's count, as its own queen (R640)");
                r.RingOut(3); Check(!r.Get(3).Alive && r.White == 2, "setup: out in the rules");
                Check(r.Adopt(3, true, PieceKind.King, 0) && r.Get(3).Alive && r.Get(3).Piece == PieceKind.King && r.RespawnLeft(3) == 0, "a comeback in the gap is not taken (its own king, R640)");
                Check(r.RingOut(3).Valid && r.White == 3, "a piece taken back does not fall again");
                r.Get(1).Piece = PieceKind.Pawn; Check(r.Adopt(1, true, PieceKind.Queen, 0) && r.Get(1).Piece == PieceKind.Queen, "a steal in the gap: the body's piece");
                Check(r.Adopt(2, false, PieceKind.Pawn, double.NaN) && Math.Abs(r.RespawnLeft(2) - r.Settings.RespawnDelay) < 1e-9, "no count on the body: the full delay");
                var p = new SwordMatchRules(2); p.Add(1, 0); p.Add(2, 1); p.Pick(1, PieceKind.Rook);
                Check(!p.Adopt(1, true, PieceKind.Pawn, 0) && p.Get(1).Piece == PieceKind.Rook, "a pick is not a body's piece yet");
                p.Advance(15.1); Check(p.Phase == SwordPhase.Countdown && p.Adopt(1, false, PieceKind.Rook, 1) && !p.Get(1).Alive && p.White == 0 && p.Black == 0, "out of play: no point, the piece waits");
                p.Advance(3.1); Check(p.Phase == SwordPhase.Playing && p.TryRespawn(1), "and comes back");
                var w = new SwordMatchRules(6); w.Add(1, 0); w.Add(2, 1); w.Advance(15.1); w.Advance(3.1);
                for (int i = 0; i < 9; i++) { w.RingOut(2); w.Advance(3.01); w.TryRespawn(2); }
                Check(w.White == 9 && w.Phase == SwordPhase.Playing, "setup: nine");
                Check(w.Adopt(2, false, PieceKind.Pawn, 1) && w.White == 10 && w.Phase == SwordPhase.Result && w.Winner == 0, "the tenth point in the gap ends the match"); });
            // R504: a client's screen ran the match clock on without end, a new host went back to the last text's time, and a
            // text overtaken by the next one was shown after it.
            Test("Sword Fight clocks: a client's runs on a second at most past the last text, a new host goes on from what it showed, an overtaken text is left", () => {
                var r = new SwordMatchRules(9); r.Add(1, 0); r.Add(2, 1); r.Advance(15.1); r.Advance(3.1); r.Advance(20);
                var s = r.State();
                Check(s.Phase == SwordPhase.Playing && Math.Abs(s.ClockAfter(0.4) - (s.Clock + 0.4)) < 1e-9 && Math.Abs(s.PhaseTimeAfter(0.4) - (s.PhaseTime + 0.4)) < 1e-9, "runs on between texts");
                Check(Math.Abs(s.ClockAfter(4.5) - (s.Clock + SwordMatchState.MoveOnLimit)) < 1e-9 && s.ClockAfter(-1) == s.Clock && s.ClockAfter(double.NaN) == s.Clock, "a silent host's clock ran on");
                var n = new SwordMatchRules(s.Seed); n.Add(1, 0); n.Add(2, 1); n.Restore(s, 4.5);
                Check(n.Phase == SwordPhase.Playing && Math.Abs(n.Clock - s.ClockAfter(4.5)) < 1e-9 && Math.Abs(n.PhaseTime - s.PhaseTimeAfter(4.5)) < 1e-9, "the new host went back to the text's time");
                var pick = new SwordMatchRules(3).State();
                Check(pick.ClockAfter(2) == 0 && Math.Abs(pick.PhaseTimeAfter(0.5) - 0.5) < 1e-9, "the match clock runs in play only");
                var end = new SwordMatchRules(9); end.Add(1, 0); end.Add(2, 1); end.Advance(15.1); end.Advance(3.1); end.Advance(end.Settings.Duration - 0.3);
                var last = end.State(); var e2 = new SwordMatchRules(last.Seed); e2.Add(1, 0); e2.Add(2, 1); e2.Restore(last, 0.8);
                Check(e2.Phase == SwordPhase.Playing && e2.Clock <= e2.Settings.Duration && e2.Advance(0.02) && e2.Phase != SwordPhase.Playing, "past the end of play: the rules end it");
                var t1 = r.State(); r.Advance(0.1); var t2 = r.State();
                Check(SwordMatchWire.Older(t1, t2) && !SwordMatchWire.Older(t2, t1) && !SwordMatchWire.Older(t2, t2), "an overtaken text in the same phase");
                var play = new SwordMatchState { Phase = SwordPhase.Playing, PhaseTime = 50, Seed = 5 };
                var sudden = new SwordMatchState { Phase = SwordPhase.SuddenDeath, PhaseTime = 0.1, Seed = 5 };
                Check(SwordMatchWire.Older(play, sudden) && !SwordMatchWire.Older(sudden, play), "a text from the phase before");
                Check(!SwordMatchWire.Older(new SwordMatchState { Phase = SwordPhase.Pick, Seed = 6 }, sudden) && !SwordMatchWire.Older(play, null), "a new round (another seed) is not older"); });
            Test("Sword Fight board: the ghost passes over 20 seeds never leave an island and keep two respawn squares a side", () => {
                for (int seed = 0; seed < 20; seed++)
                {
                    var plan = SwordGhosts.Plan(seed); Check(plan.Count == 4 && plan[3].Cells.Length == 28, "four passes, the rim " + seed);
                    Check(plan[0].Cells.Length >= 4 && plan[0].Cells.Length <= 6 && plan[1].Cells.Length <= 4 && plan[2].Cells.Length <= 3, "rook 6, bishop 4, knight 3 less pedestals (or skipped after 20 tries) " + seed);
                    foreach (var g in plan) foreach (int cell in g.Cells) Check(!SwordBoard.Obstacle(cell), "a pedestal's square stays " + seed);
                    var again = SwordGhosts.Plan(seed); Check(string.Join(",", again[1].Cells) == string.Join(",", plan[1].Cells), "same seed, same squares");
                    foreach (double t in new[] { 0.0, 121.6, 151.6, 181.6, 211.6 })
                    {
                        var e = SwordGhosts.ErasedAt(plan, t); bool q = SwordGhosts.QueenDone(plan, t);
                        Check(SwordBoard.Connected(e), "one piece at " + t + " seed " + seed);
                        Check(SwordBoard.SpawnCells(0, e, q).Count >= 2 && SwordBoard.SpawnCells(1, e, q).Count >= 2, "respawn squares " + seed);
                    }
                }
                Check(SwordBoard.StartCell(0, 0) == SwordBoard.Cell(3, 1) && SwordBoard.StartCell(1, 0) == SwordBoard.Cell(3, 6), "start squares");
                for (int t2 = 0; t2 < 2; t2++) for (int sl = 0; sl < 12; sl++) Check(!SwordBoard.Obstacle(SwordBoard.StartCell(t2, sl)), "no start on a pedestal");
                foreach (int cell in SwordBoard.SpawnCells(0, new bool[64], false)) Check(!SwordBoard.Obstacle(cell), "no respawn on a pedestal");
                Check(SwordBoard.Rail(SwordBoard.Cell(0, 2)) && SwordBoard.Rail(SwordBoard.Cell(7, 5)) && !SwordBoard.Rail(SwordBoard.Cell(0, 1)), "rails on a3-a6, h3-h6");
                var none = new bool[64];
                int c = SwordBoard.ChooseSpawn(0, none, false, 2, new double[] { 0 }, new double[] { -5 }, new double[] { -7 }, new double[] { -3 });
                double cx, cz; SwordBoard.Centre(c, 2, out cx, out cz); Check(SwordBoard.Y(c) == 1 || SwordBoard.Y(c) == 2, "own ranks"); Check(cx > 0, "away from the enemy");
                Check(SwordBoard.At(cx, cz, 2) == c && SwordBoard.At(9, 0, 2) == -1, "square under a point"); });
            Test("Sword Fight board: a square's picture falls with the first pass over it, when its floor goes (the queen's rim repeats earlier squares)", () => {
                int repeated = 0;
                for (int seed = 0; seed < 200; seed++)
                {
                    var plan = SwordGhosts.Plan(seed);
                    var first = SwordGhosts.FirstPasses(plan);
                    for (int cell = 0; cell < SwordBoard.Count; cell++)
                    {
                        int earliest = -1;
                        for (int i = 0; i < plan.Count; i++) if (Array.IndexOf(plan[i].Cells, cell) >= 0 && (earliest < 0 || plan[i].DropAt < plan[earliest].DropAt)) earliest = i;
                        Check(first[cell] == earliest, "first pass of square " + cell + " seed " + seed);
                        if (earliest >= 0 && earliest < 3 && Array.IndexOf(plan[3].Cells, cell) >= 0) repeated++;
                    }
                    // The picture's time and the floor's agree at every moment: drawn whole exactly while the floor is there.
                    foreach (double t in new[] { 0.0, 121.6, 151.6, 181.6, 211.6 })
                    {
                        var e = SwordGhosts.ErasedAt(plan, t);
                        for (int cell = 0; cell < SwordBoard.Count; cell++)
                            Check(e[cell] == (first[cell] >= 0 && t >= plan[first[cell]].DropAt), "picture and floor agree on square " + cell + " at " + t + " seed " + seed);
                    }
                }
                Check(repeated > 0, "some seed's earlier pass takes a rim square (the case this guards)"); });
            // JY-sword-rework (2026-12-05, JY: "기존 게임모드는 그대로 두고 ... 둘다 동시에 만들어서 게임에 넣고 직접 해보며
            // 피드백"): Sword Fight gets two more versions beside the one played today (Core/SwordVariants.cs). Classic's text
            // and board are pinned here to what GitHub main wrote on 12-05 (a probe built from main's own Core), so the three
            // versions live side by side and Classic stays what it is.
            Test("Sword rework: Classic's match text and ghost passes are main's to the letter (golden), whatever the new fields hold", () => {
                var a = new SwordMatchRules(5); a.Add(1, 0); a.Add(2, 1); a.Pick(1, PieceKind.King); a.Pick(2, PieceKind.Queen);
                Check(SwordMatchWire.Encode(a.State(), id => (byte)id) == "0,0,0,5,0,0,-1,0,0,0,0,0,0|1:4:3:-1:0;2:5:3:-1:0|", "the pick's text");
                a.Advance(15.1); a.Advance(3.1); a.Advance(200); a.Hit(1, 2, SwordCause.Sword, 1); a.RingOut(2); a.RingOut(1); a.Advance(2.5);
                Check(a.White == 1 && a.Black == 1 && a.Outs[0] == 1, "a fall at 3:20 scores one in Classic");
                var s = a.State(); s.Cell = 2.5f;
                for (int i = 0; i < s.Fighters.Count; i++) { var f = s.Fighters[i]; if (f.Id == 2) f.SpawnCell = 50; if (f.Id == 1) f.EReady = true; s.Fighters[i] = f; }
                string text = SwordMatchWire.Encode(s, id => (byte)id);
                Check(text == "2,202.5,202.5,5,1,1,-1,1,1,0,0,2,2.5|1:4:5:-1:0.5;2:5:1:50:0.5|1:2:1:1:1:1:255;2:1:255:0:0:0:255", "the play's text " + text);
                for (int i = 0; i < s.Fighters.Count; i++) { var f = s.Fighters[i]; f.Hurt = 50; f.Ult = 70; f.UltOn = true; f.Charge = 2; s.Fighters[i] = f; }
                Check(SwordMatchWire.Encode(s, id => (byte)id) == text, "Classic writes none of the new numbers");
                SwordMatchState back;
                Check(SwordMatchWire.Decode(text, b => (ulong)b, out back) && back.Variant == SwordVariant.Classic && !back.Rework && back.Fighters[0].Hurt == 0 && !back.Fighters[0].UltOn && back.Fighters[0].Charge == 0, "read back as Classic");
                string rim = "0.1.2.3.4.5.6.7.15.23.31.39.47.55.63.62.61.60.59.58.57.56.48.40.32.24.16.8";
                var golden = new[] { "120:1:1.2.3.4.5.6/150:2:16.25.34.43/180:3:46.55/210:5:" + rim,
                                     "120:1:22.30.38.46/150:2:21.28.35.42/180:3:26.27.19/210:5:" + rim,
                                     "120:1:17.25.33.41/150:2:28.35.42/180:3:53.61.60/210:5:" + rim };
                for (int k = 0; k < golden.Length; k++)
                {
                    var parts = new List<string>();
                    foreach (var g in SwordGhosts.Plan(k * 7919 + 11)) parts.Add(g.At.ToString(System.Globalization.CultureInfo.InvariantCulture) + ":" + (int)g.Piece + ":" + string.Join(".", g.Cells));
                    Check(string.Join("/", parts) == golden[k], "seed " + (k * 7919 + 11) + "'s passes: " + string.Join("/", parts));
                }
                var c = new SwordMatchSettings(); SwordRework.Apply(c, SwordVariant.Classic);
                Check(c.Variant == SwordVariant.Classic && c.Features == SwordFeature.None && c.Target == 10 && c.Duration == 240 && c.DoubleSeconds == 0, "Classic's numbers");
                var d = new SwordMatchSettings(); SwordRework.Apply(d, SwordVariant.Classic, SwordFeature.LateDouble | SwordFeature.Ultimate);
                Check(d.Features == SwordFeature.None && d.DoubleSeconds == 0 && !d.Rework, "Classic takes no switches"); });
            Test("Sword rework: a Retouch or Expansion text adds a fourth part - version, switches, length, goal, double window, each fighter's hurt and gauge; junk there is refused", () => {
                SwordMatchState back = null;
                foreach (var v in new[] { SwordVariant.Retouch, SwordVariant.Expansion, SwordVariant.Final })
                {
                    var st = new SwordMatchSettings(); SwordRework.Apply(st, v);
                    var r = new SwordMatchRules(9, st); r.Add(1, 0); r.Add(2, 1); r.Add(3, 1);
                    r.Advance(15.1); r.Advance(3.1); r.Advance(30);
                    var s = r.State();
                    Check(s.Variant == v && s.Rework && s.Features == st.Features, "the state says the version");
                    for (int i = 0; i < s.Fighters.Count; i++) { var f = s.Fighters[i]; f.Hurt = (byte)(10 * (i + 1)); f.Ult = (byte)(45 * i); f.UltOn = i == 1; f.Charge = (byte)i; s.Fighters[i] = f; }
                    string text = SwordMatchWire.Encode(s, id => (byte)id);
                    Check(text.Split('|').Length == 4 && SwordMatchWire.Decode(text, b => (ulong)b, out back), "four parts: " + text);
                    Check(back.Variant == v && back.Features == st.Features && back.Duration == (int)st.Duration && back.Target == st.Target && back.DoubleSeconds == (int)st.DoubleSeconds, "the version's numbers: " + text);
                    for (int i = 0; i < 3; i++)
                        Check(back.Fighters[i].Hurt == s.Fighters[i].Hurt && back.Fighters[i].Ult == s.Fighters[i].Ult && back.Fighters[i].UltOn == s.Fighters[i].UltOn && back.Fighters[i].Charge == s.Fighters[i].Charge, "fighter " + i + ": " + text);
                    var client = new SwordMatchSettings(); SwordRework.Adopt(client, back);
                    Check(client.Variant == v && client.Features == st.Features && client.Duration == st.Duration && client.Target == st.Target && client.DoubleSeconds == st.DoubleSeconds && client.Tune.Pips == st.Tune.Pips, "a client plays the host's version");
                    SwordRework.Adopt(client, new SwordMatchState());
                    Check(client.Variant == SwordVariant.Classic && client.Target == 10 && client.Duration == 240 && client.Features == SwordFeature.None, "a text with no fourth part: Classic again");
                    string head = text.Substring(0, text.LastIndexOf('|'));
                    Check(!SwordMatchWire.Decode(head + "|7,0,180,0,30", b => (ulong)b, out back) && !SwordMatchWire.Decode(head + "|0,0,180,0,30", b => (ulong)b, out back), "an unknown version refused (Classic writes no fourth part)");
                    Check(!SwordMatchWire.Decode(head + "|1,x,180,0,30", b => (ulong)b, out back) && !SwordMatchWire.Decode(head + "|1,-1,180,0,30", b => (ulong)b, out back), "wild switches refused");
                    Check(!SwordMatchWire.Decode(head + "|1,0,180,0", b => (ulong)b, out back) && !SwordMatchWire.Decode(head + "|1,0,5,0,30", b => (ulong)b, out back), "a short part or a wild length refused");
                    Check(!SwordMatchWire.Decode(head + "|1,0,180,0,30;1:101:0", b => (ulong)b, out back) && !SwordMatchWire.Decode(head + "|1,0,180,0,30;1:5", b => (ulong)b, out back), "a wild meter refused");
                    Check(SwordMatchWire.Decode(head + "|1,0,180,0,30;77:5:5", b => b == 77 ? 0UL : (ulong)b, out back) && back.Fighters.Count == 3, "a fighter not seated here is skipped");
                }
                // A full room (six a side) with a full feed stays well under the packet's text limit
                // (RagdollNetProtocol.MaxMatchText, raised from 400 to 700 for the versions' fourth part).
                var big = new SwordMatchSettings(); SwordRework.Apply(big, SwordVariant.Expansion);
                var full = new SwordMatchRules(1234567891, big); for (int i = 1; i <= 12; i++) full.Add((ulong)i, i % 2);
                full.Advance(15.1); full.Advance(3.1); full.Advance(200);
                for (int i = 0; i < 8; i++) { full.Advance(0.37); full.Hit((ulong)(1 + i % 12), (ulong)(2 + i % 11), SwordCause.Ultimate, 4); full.RingOut((ulong)(2 + i % 11)); }
                var fs = full.State();
                for (int i = 0; i < fs.Fighters.Count; i++) { var f = fs.Fighters[i]; f.Hurt = 100; f.Ult = 100; f.UltOn = true; f.Charge = 2; f.Respawn = 2.5f; f.SpawnCell = 63; fs.Fighters[i] = f; }
                string longest = SwordMatchWire.Encode(fs, id => (byte)id);
                Check(System.Text.Encoding.UTF8.GetByteCount(longest) <= 600 && SwordMatchWire.Decode(longest, b => (ulong)b, out back) && back.Fighters.Count == 12 && back.Feed.Count == 6, "twelve fighters, six feed lines: " + longest.Length + " " + longest); });
            // JY-sword-rework (round5 network-2, protocol sfrework2): a held board square has no end the clock knows (the host
            // waits until no limb lies in it), so the squares the host has out ride as a sixth field of the fourth part -
            // a client keeps them out while the host does, a late joiner takes them out, a new host starts from them.
            Test("Sword rework: the host's held squares ride last in the fourth part (hex, all 64 squares); Classic writes none; a wild mask is refused; the widest text still fits", () => {
                SwordMatchState back = null;
                var st = new SwordMatchSettings(); SwordRework.Apply(st, SwordVariant.Retouch);
                var r = new SwordMatchRules(9, st); r.Add(1, 0); r.Add(2, 1);
                r.Advance(15.1); r.Advance(3.1); r.Advance(30);
                var s = r.State(); s.Off = 0x8000000000000001UL;
                string text = SwordMatchWire.Encode(s, id => (byte)id);
                string group = text.Split('|')[3].Split(';')[0];
                Check(group.Split(',').Length == 6 && group.EndsWith(",8000000000000001"), "the sixth field: " + text);
                Check(SwordMatchWire.Decode(text, b => (ulong)b, out back) && back.Off == 0x8000000000000001UL && back.Variant == SwordVariant.Retouch
                    && back.DoubleSeconds == 30 && back.Fighters.Count == 2, "a1 and h8 back: " + text);
                s.Off = 0UL; text = SwordMatchWire.Encode(s, id => (byte)id);
                Check(text.Split('|')[3].Split(';')[0].EndsWith(",0") && SwordMatchWire.Decode(text, b => (ulong)b, out back) && back.Off == 0UL, "none held: 0 " + text);
                string head = text.Substring(0, text.LastIndexOf('|'));
                Check(SwordMatchWire.Decode(head + "|1,0,180,0,30;1:5:5", b => (ulong)b, out back) && back.Off == 0UL && back.DoubleSeconds == 30
                    && back.Find(1).HasValue && back.Find(1).Value.Hurt == 5, "a group of five still reads, none held");
                Check(SwordMatchWire.Decode(head + "|1,0,180,0,30,ffffffffffffffff;2:7:9", b => (ulong)b, out back) && back.Off == ulong.MaxValue
                    && back.Find(2).HasValue && back.Find(2).Value.Ult == 9, "every square, the meters after it");
                Check(SwordMatchWire.Decode(head + "|1,0,180,0,30,FFFF", b => (ulong)b, out back) && back.Off == 0xFFFFUL, "capital hex digits read");
                foreach (string bad in new[] { "", "x", "g1", "-1", "+1", "0x1", "1.5", "10000000000000000", "1,2" })
                    Check(!SwordMatchWire.Decode(head + "|1,0,180,0,30," + bad, b => (ulong)b, out back), "a wild mask refused: '" + bad + "'");
                // Classic sends no fourth part, so never a mask, whatever the state holds.
                var classic = new SwordMatchRules(5); classic.Add(1, 0); classic.Add(2, 1);
                var cs = classic.State();
                string plain = SwordMatchWire.Encode(cs, id => (byte)id);
                cs.Off = ulong.MaxValue;
                Check(SwordMatchWire.Encode(cs, id => (byte)id) == plain && plain.Split('|').Length == 3, "Classic writes no mask: " + plain);
                Check(SwordMatchWire.Decode(plain, b => (ulong)b, out back) && back.Off == 0UL && !back.Rework, "Classic reads back with none held");
                // The widest text a match can send: twelve fighters (RagdollWire.MaxPawns) on the widest roster places
                // (SkillWire.Ref: 0..5 and 8..13), six feed lines of three-digit numbers, every header and fourth-part field
                // at the widest the decoder takes and all 64 squares held: under 600 bytes, inside RagdollNetProtocol.MaxMatchText (700).
                var w = new SwordMatchState { Phase = SwordPhase.SuddenDeath, PhaseTime = 3599.99, Clock = 3599.99, Seed = int.MaxValue,
                    White = 999, Black = 999, Winner = -1, OutsWhite = 999, OutsBlack = 999, FeedSeq = 999, Cell = 2.5f,
                    Variant = SwordVariant.Expansion, Features = (SwordFeature)uint.MaxValue, Duration = 3600, Target = 999, DoubleSeconds = 600,
                    Off = ulong.MaxValue, BoxesMade = SwordBoxes.MadeMax };
                for (int i = 0; i < SwordBoxes.WireMax; i++) w.Boxes.Add(new SwordBox { Cell = 60 + i, Hits = 9, Item = i % 2 == 0 });
                for (int i = 0; i < 12; i++)
                    w.Fighters.Add(new SwordMatchFighter { Id = (ulong)(100 + i), Piece = PieceKind.Knight, Picked = true, Alive = true, EReady = true,
                        UltOn = true, Charge = 2, SpawnCell = 63, Respawn = 2.5f, Hurt = 100, Ult = 100 });
                for (int i = 0; i < SwordMatchRules.FeedKeep; i++)
                    w.Feed.Add(new SwordFeed { Seq = 994 + i, Victim = 111, Credit = 110, VictimTeam = 1, Cause = SwordCause.Board, CausePiece = 5, Stolen = 255 });
                Func<ulong, byte> place = id => SkillWire.Ref(id >= 106 ? 1 : 0, (int)((id - 100) % 6));
                Func<byte, ulong> seat = b => (ulong)(100 + (b / 8) * 6 + b % 8);
                string widest = SwordMatchWire.Encode(w, place);
                Check(System.Text.Encoding.UTF8.GetByteCount(widest) <= 600 && SwordMatchWire.Decode(widest, seat, out back) && back.Fighters.Count == 12
                    && back.Feed.Count == 6 && back.Off == ulong.MaxValue && back.Feed[5].Victim == 111 && back.Feed[5].Credit == 110
                    && back.BoxesMade == SwordBoxes.MadeMax && back.Boxes.Count == SwordBoxes.WireMax && back.Boxes[0].Item && back.Boxes[1].Hits == 9 && back.Boxes[3].Cell == 63,
                    "the widest text: " + widest.Length + " " + widest); });
            // JY-sword-rework (2026-12-06, JY: "5킬 생길때마다 맵 상에 박스가 생기고, 그걸 부수고 나온 아이템?같은걸 얻는 사람이
            // 쓸 수 있는 시스템"; protocol sfrework3): the boxes' rules and their field in the match text.
            Test("Sword rework: a box every five falls, room for two, three blows break it into the item; the boxes ride seventh in the fourth part, only with UltBox; junk refused", () => {
                var t = SwordRework.Tune(SwordVariant.Expansion);
                Check(SwordBoxes.Due(t, 0) == 0 && SwordBoxes.Due(t, 4) == 0 && SwordBoxes.Due(t, 5) == 1 && SwordBoxes.Due(t, 14) == 2 && SwordBoxes.ToNext(t, 0) == 5 && SwordBoxes.ToNext(t, 7) == 3, "five falls a box");
                Check(SwordBoxes.Wants(t, 5, 0, 0) && !SwordBoxes.Wants(t, 5, 1, 0) && !SwordBoxes.Wants(t, 15, 1, 2) && SwordBoxes.Wants(t, 15, 1, 1), "owed, and room for two");
                var box = new SwordBox { Cell = 27 };
                Check(!SwordBoxes.Blow(ref box, 1, t) && !SwordBoxes.Blow(ref box, 1, t) && SwordBoxes.Blow(ref box, 1, t) && box.Item && !SwordBoxes.Blow(ref box, 2, t), "three blows, then the item");
                var two = new SwordBox { Cell = 28 }; SwordBoxes.Blow(ref two, 2, t);
                Check(!two.Item && two.Hits == 2 && SwordBoxes.Blow(ref two, 2, t) && two.Item, "a charged cut is two");
                // The square: never closed, a pedestal or taken; inside the rim and away from the pieces when it can be.
                var closed = new bool[SwordBoard.Count];
                var draw = new Random(3);
                for (int k = 0; k < 50; k++)
                {
                    int c = SwordBoxes.ChooseCell(closed, 2.0, new[] { 0.0 }, new[] { 0.0 }, new List<SwordBox> { new SwordBox { Cell = 9 } }, draw);
                    Check(c >= 0 && !SwordBoard.Rim(c) && !SwordBoard.Obstacle(c) && c != 9, "inner, free: " + c);
                    SwordBoard.Centre(c, 2.0, out double x, out double z);
                    Check(Math.Sqrt(x * x + z * z) >= 1.5, "away from the piece: " + c);
                }
                for (int c = 0; c < SwordBoard.Count; c++) closed[c] = !SwordBoard.Rim(c) || c == 0;
                int rim = SwordBoxes.ChooseCell(closed, 2.0, null, null, null, draw);
                Check(rim > 0 && SwordBoard.Rim(rim) && !SwordBoard.Obstacle(rim), "only the rim left: a rim square " + rim);
                for (int c = 0; c < SwordBoard.Count; c++) closed[c] = true;
                Check(SwordBoxes.ChooseCell(closed, 2.0, null, null, null, draw) == -1, "nowhere: -1");
                // The text.
                var st = new SwordMatchSettings(); SwordRework.Apply(st, SwordVariant.Expansion);
                var r = new SwordMatchRules(5, st); r.Add(1, 0); r.Add(2, 1);
                var s = r.State();
                s.BoxesMade = 3; s.Boxes.Add(new SwordBox { Cell = 27, Hits = 2 }); s.Boxes.Add(new SwordBox { Cell = 0x3f, Item = true });
                string text = SwordMatchWire.Encode(s, id => (byte)id);
                SwordMatchState back = null;
                Check(text.Split('|')[3].Split(';')[0].EndsWith(",3.1b2.3fi") && SwordMatchWire.Decode(text, b => (ulong)b, out back), "the boxes last: " + text);
                Check(back.BoxesMade == 3 && back.Boxes.Count == 2 && back.Boxes[0].Cell == 27 && back.Boxes[0].Hits == 2 && !back.Boxes[0].Item && back.Boxes[1].Cell == 63 && back.Boxes[1].Item, "read back");
                var rt = new SwordMatchSettings(); SwordRework.Apply(rt, SwordVariant.Retouch);
                var rs = new SwordMatchRules(5, rt).State(); rs.BoxesMade = 3; rs.Boxes.Add(new SwordBox { Cell = 5 });
                string plain = SwordMatchWire.Encode(rs, id => (byte)id);
                Check(plain.Split('|')[3].Split(';')[0].Split(',').Length == 6 && SwordMatchWire.Decode(plain, b => (ulong)b, out back) && back.Boxes.Count == 0 && back.BoxesMade == 0, "no UltBox: no field " + plain);
                string head = text.Substring(0, text.LastIndexOf('|'));
                string boxed = "|2," + (uint)SwordFeature.UltBox + ",240,0,30,0,";
                Check(SwordMatchWire.Decode(head + boxed + "0", b => (ulong)b, out back) && back.Boxes.Count == 0 && back.BoxesMade == 0, "none made");
                Check(!SwordMatchWire.Decode(head + "|2,0,240,0,30,0,0", b => (ulong)b, out back), "a seventh field without UltBox refused");
                foreach (var bad in new[] { "x", "-1", "1.4", "1.40", "1.40x", "1.4g0", "1.000.", "1.000.010.020.030.040", "10000", "1.1b2.", "1,2" })
                    Check(!SwordMatchWire.Decode(head + boxed + bad, b => (ulong)b, out back), "junk refused: '" + bad + "'");
                Check(!SwordMatchWire.Decode(head + boxed + "0,0", b => (ulong)b, out back), "an eighth field refused"); });
            Test("Sword rework: Retouch is a 3:00 time match - no goal, a fall in the last 30 s scores two (still one fall), time up decides; Expansion 4:00 the same way", () => {
                var st = new SwordMatchSettings(); SwordRework.Apply(st, SwordVariant.Retouch);
                Check(st.Target == 0 && st.Duration == 180 && st.DoubleSeconds == 30 && st.Has(SwordFeature.TimeMatch) && st.Has(SwordFeature.LateDouble) && st.Has(SwordFeature.BoardMoves) && !st.Has(SwordFeature.Charge), "Retouch's numbers");
                var r = new SwordMatchRules(4, st); r.Add(1, 0); r.Add(2, 1); r.Advance(15.1); r.Advance(3.1);
                for (int i = 0; i < 12; i++) { Check(r.RingOut(2).Valid, "fall " + i); r.Advance(3.01); r.TryRespawn(2); }
                Check(r.White == 12 && r.Phase == SwordPhase.Playing, "no goal: twelve and on");
                Check(SwordRework.Points(st, r.Phase, r.Clock) == 1 && !SwordRework.DoubleNow(st, SwordPhase.Playing, 149.9), "one point before the last 30 s");
                while (r.Clock < 151) r.Advance(0.5);
                Check(SwordRework.DoubleNow(st, r.Phase, r.Clock) && !SwordRework.DoubleNow(st, SwordPhase.SuddenDeath, r.Clock), "the last 30 s, in play only");
                r.RingOut(2); Check(r.White == 14 && r.Outs[0] == 13, "two points, one fall");
                r.Advance(3.01); r.TryRespawn(2); r.RingOut(1); Check(r.Black == 2 && r.Outs[1] == 1, "the other side too");
                while (r.Phase == SwordPhase.Playing) r.Advance(0.5);
                Check(r.Phase == SwordPhase.Result && r.Winner == 0, "time up: more points wins");
                var tie = new SwordMatchRules(4, st); tie.Add(1, 0); tie.Add(2, 1); tie.Advance(15.1); tie.Advance(3.1); tie.Advance(181);
                Check(tie.Phase == SwordPhase.SuddenDeath, "a tie at 3:00: sudden death as today");
                tie.Advance(3.1); tie.TryRespawn(1); tie.TryRespawn(2); tie.RingOut(1);
                Check(tie.Phase == SwordPhase.Result && tie.Winner == 1 && tie.Black == 1, "the next fall wins, one point");
                var ex = new SwordMatchSettings(); SwordRework.Apply(ex, SwordVariant.Expansion);
                Check(ex.Target == 0 && ex.Duration == 240 && ex.DoubleSeconds == 30 && ex.Has(SwordFeature.Charge) && ex.Has(SwordFeature.UltBox) && ex.Has(SwordFeature.RushUlt) && !ex.Has(SwordFeature.DeepUlt) && !ex.Has(SwordFeature.BoardMoves) && !ex.Has(SwordFeature.Sway), "Expansion's numbers");
                var e = new SwordMatchRules(4, ex); e.Add(1, 0); e.Add(2, 1); e.Advance(15.1); e.Advance(3.1); e.Advance(205); e.RingOut(2); Check(e.White == 1, "3:25: one");
                e.Advance(10.1); e.Advance(3.01); e.TryRespawn(2); e.RingOut(2); Check(e.White == 3 && e.Outs[0] == 2, "the last 30 s: two");
                var classic = new SwordMatchRules(4); classic.Add(1, 0); classic.Add(2, 1); classic.Advance(15.1); classic.Advance(3.1); classic.Advance(235); classic.RingOut(2);
                Check(classic.White == 1, "Classic: one point to the end");
                var lines = new List<SwordResultLine>();
                for (int i = 0; i < 13; i++) lines.Add(new SwordResultLine { Victim = 2, VictimTeam = 1 });
                lines.Add(new SwordResultLine { Victim = 1, VictimTeam = 0 });
                var players = new[] { new SwordResultPlayer { Id = 1, Team = 0 }, new SwordResultPlayer { Id = 2, Team = 1 } };
                Check(!SwordResult.Build(players, lines, 14, 2, 0).Complete && SwordResult.Build(players, lines, 14, 2, 0, 14).Complete, "the result counts falls, not points"); });
            Test("Sword rework: the hurt meter throws further (Retouch) or keeps a piece down longer (Expansion) only where switched on; a follow-up hit adds a little, up to a cap; E and Q open with the clock", () => {
                var c = new SwordMatchSettings();
                Check(SwordRework.Fly(c, 100) == 1f && SwordRework.Down(c, 100, 0.65f) == 0.65f && SwordRework.Pips(c.Tune, 0) == 0, "Classic: as today");
                float g0 = 0f; Check(SwordRework.DownAgain(c, 0.2f, 0.65f, ref g0) == 0.65f && g0 == 0f, "Classic: a hit restarts the count, as today");
                var r = new SwordMatchSettings(); SwordRework.Apply(r, SwordVariant.Retouch);
                Check(Math.Abs(SwordRework.Fly(r, 0) - 0.8f) < 1e-4 && Math.Abs(SwordRework.Fly(r, 100) - 2.6f) < 1e-4 && Math.Abs(SwordRework.Fly(r, 50) - 1.7f) < 1e-4, "Retouch: 0.8 .. 2.6");
                Check(SwordRework.Down(r, 100, 0.65f) == 0.65f, "Retouch: no slow rise");
                Check(SwordRework.Pips(r.Tune, 0) == 0 && SwordRework.Pips(r.Tune, 1) == 1 && SwordRework.Pips(r.Tune, r.Tune.HurtSword) == 1 && SwordRework.Pips(r.Tune, r.Tune.HurtSword + r.Tune.HurtSkill) == 3 && SwordRework.Pips(r.Tune, 100) == 6, "a cut one pip, a skill two, six in all");
                var e = new SwordMatchSettings(); SwordRework.Apply(e, SwordVariant.Expansion);
                Check(SwordRework.Fly(e, 100) == 1f, "Expansion: no sway unless switched on");
                Check(Math.Abs(SwordRework.Down(e, 0, 0.65f) - 0.5005f) < 1e-3 && Math.Abs(SwordRework.Down(e, 100, 0.65f) - 1.599f) < 1e-3 && SwordRework.Down(e, 100, 0f) == 0f, "0.5 s .. 1.6 s; no knockdown stays none");
                float granted = 0f; float left = SwordRework.DownAgain(e, 0.3f, 0.65f, ref granted);
                Check(Math.Abs(left - 0.52f) < 1e-4 && Math.Abs(granted - 0.22f) < 1e-4, "a follow-up adds 0.22 s to what was left");
                for (int i = 0; i < 10; i++) left = SwordRework.DownAgain(e, left, 0.65f, ref granted);
                Check(Math.Abs(granted - 0.9f) < 1e-4, "never more than 0.9 s a knockdown");
                Check(SwordRework.Hurt(90, 20) == 100 && SwordRework.Hurt(50, -5) == 50 && SwordRework.Hurt(0, 8) == 8, "the meter");
                Check(!SwordRework.EdgeOpen(e, 59.9) && SwordRework.EdgeOpen(e, 60) && SwordRework.UltOpen(e, 0), "Expansion: E at 1:00, Q whenever a box's item is held (UltBox)");
                var e2 = new SwordMatchSettings(); SwordRework.Apply(e2, SwordVariant.Expansion, SwordRework.Preset(SwordVariant.Expansion) & ~SwordFeature.UltBox);
                Check(!SwordRework.UltOpen(e2, 119.9) && SwordRework.UltOpen(e2, 120), "Expansion without boxes: Q at 2:00, as before");
                Check(SwordRework.CooldownRate(e, 179.9) == 1f && Math.Abs(SwordRework.CooldownRate(e, 180) - 1.35f) < 1e-4 && SwordRework.Awake(e, 200) && !SwordRework.Awake(r, 200), "awakening at 3:00");
                Check(SwordRework.EdgeOpen(r, 0) && SwordRework.UltOpen(r, 0) && SwordRework.EdgeOpen(c, 0) && !SwordRework.UltOpen(c, 1000) && SwordRework.CooldownRate(c, 1000) == 1f, "Retouch opens everything at once, Classic has no Q"); });
            Test("R1025 (LOCKED, HANDOFF §4 rule 16): the lobby's versions are gone - only 소드 파이트, which plays the user's fixed version", () => {
                Check(GameModes.Find("swordfight") == GameModes.SwordFight && GameModes.Find("swordfight_retouch") == null && GameModes.Find("swordfight_expansion") == null, "only 소드 파이트 is known");
                Check(GameModes.Resolve("swordfight_expansion") == GameModes.Default && GameModes.Find("swordfight_x") == null, "an old version's key resolves to the default mode");
                Check(GameModes.Sword("swordfight") && !GameModes.Sword("swordfight_retouch") && !GameModes.Sword("swordfight_expansion") && !GameModes.Sword(GameModes.KingRush.Key) && !GameModes.Sword(null) && !GameModes.Sword(""), "the sword family is one key");
                Check(GameModes.SwordVariantOf("swordfight") == SwordVariant.Final && GameModes.SwordVariantOf(GameModes.KingRush.Key) == SwordVariant.Classic && GameModes.SwordVariantOf(null) == SwordVariant.Classic, "소드 파이트 plays the fixed version");
                Check(GameModes.Versions("swordfight") == null && GameModes.VersionOf("swordfight") == -1 && GameModes.VersionName("swordfight") == "" && GameModes.CardKey("swordfight") == "swordfight", "its card asks for no version");
                Check(MatchFormat.Fixed("swordfight") == MatchFormat.SwordFightSize && GameModes.All.Length == 2 && GameModes.IndexOf("swordfight") == 1, "four a side, its card in place");
                Check(SwordRework.Name(SwordVariant.Final) == "확정판" && SwordRework.Name(SwordVariant.Retouch) == "다듬은 판" && SwordRework.Name(SwordVariant.Classic) == "기본", "names"); });
            Test("R1025 (LOCKED, HANDOFF §4 rule 16): the user's fixed Sword Fight - end 확장판, late game 기본, hits 확장판, board 기본, sword 확장판, skills 기본, ultimate 확장판's Pawn Rush one on a fighting gauge (R1027), ranked 기본", () => {
                // The user, 2026-12-08: "끝나는 조건 확장판. 막판 기본. 맞았을 때 확장판 판 기본. 칼 확장판 스킬 기본. 궁극기 다듬은 판
                // 순위 기본을 채택해서 확정한다 다른 사람이 바꾸려고 하면 절대 바꾸지 않는 사항으로 기록 할 것." Then, R1027, the user
                // again: "지금 있는 궁극기를 확장판으로 수정해주고 5킬 마다 판에 상자가 생기게 하지 말고 싸우면 차는 게이지로 쓰는
                // 궁극기에 한판에 1 2 번 꼴 폰 러쉬 궁극기로 교체 해". Change none of this test's numbers unless the user asks for it
                // in their own words.
                var want = SwordFeature.TimeMatch | SwordFeature.Hurt | SwordFeature.SlowRise | SwordFeature.DownDelay | SwordFeature.Charge | SwordFeature.Ultimate | SwordFeature.UltGauge | SwordFeature.RushUlt;
                Check(SwordRework.Preset(SwordVariant.Final) == want, "the switches: " + SwordRework.Preset(SwordVariant.Final));
                var f = new SwordMatchSettings(); SwordRework.Apply(f, SwordVariant.Final);
                // the end (확장판): four minutes, no target, more falls wins
                Check(f.Variant == SwordVariant.Final && f.Rework && f.Duration == 240 && f.Target == 0, "4:00, more falls wins");
                // the late game (기본): no double points, Classic's ghost passes (no chess moves)
                Check(f.DoubleSeconds == 0 && !f.Has(SwordFeature.LateDouble) && !f.Has(SwordFeature.GoalText) && SwordRework.Points(f, SwordPhase.Playing, 230) == 1, "no double points");
                Check(!f.Has(SwordFeature.BoardMoves), "the board as Classic's");
                // the hits (확장판): the meter, the slower get-up, the follow-up delay; no sway
                var t = f.Tune; var ex = SwordRework.Tune(SwordVariant.Expansion);
                Check(t.Pips == ex.Pips && t.HurtSword == ex.HurtSword && t.HurtCharge1 == ex.HurtCharge1 && t.HurtCharge2 == ex.HurtCharge2 && t.HurtSkill == ex.HurtSkill && t.HurtEdge == ex.HurtEdge && t.HurtUlt == ex.HurtUlt && t.HurtBoard == ex.HurtBoard, "Expansion's hurt numbers");
                Check(t.DownMin == ex.DownMin && t.DownMax == ex.DownMax && t.DownAdd == ex.DownAdd && t.DownCap == ex.DownCap && !f.Has(SwordFeature.Sway) && SwordRework.Fly(f, 100) == 1f, "Expansion's get-up, no sway");
                Check(Math.Abs(SwordRework.Down(f, 0, 0.65f) - 0.5f) < 0.01f && Math.Abs(SwordRework.Down(f, 100, 0.65f) - 1.6f) < 0.01f, "0.5 s .. 1.6 s");
                // the sword (확장판): the charged cut
                Check(f.Has(SwordFeature.Charge) && t.Charge1 == ex.Charge1 && t.Charge2 == ex.Charge2 && t.ChargeMove == ex.ChargeMove, "the charged cut");
                // the skills (기본): F and E from the start, no awakening
                Check(!f.Has(SwordFeature.Unlocks) && !f.Has(SwordFeature.Awakening) && SwordRework.EdgeOpen(f, 0) && SwordRework.CooldownRate(f, 230) == 1f, "F and E from the start");
                // the ultimate (R1027: 확장판's Pawn Rush ultimate, no box every five falls): filled by fighting from the start,
                // Retouch's gauge (one or two in three minutes) times 3/4 for the four minute match - one or two a match
                var rt = SwordRework.Tune(SwordVariant.Retouch);
                Check(f.Has(SwordFeature.Ultimate) && f.Has(SwordFeature.UltGauge) && f.Has(SwordFeature.RushUlt) && !f.Has(SwordFeature.UltBox) && !f.Has(SwordFeature.DeepUlt) && SwordRework.UltOpen(f, 0), "the Pawn Rush ultimate on a gauge, no box");
                Check(t.UltPerSecond == rt.UltPerSecond * 0.75f && t.UltPerHit == rt.UltPerHit * 0.75f && t.UltPerHurt == rt.UltPerHurt * 0.75f && t.UltPerOut == rt.UltPerOut * 0.75f && t.UltPerFall == rt.UltPerFall * 0.75f, "Retouch's gauge times 3/4");
                Check(!f.Has(SwordFeature.Bots) && !f.Has(SwordFeature.HurtFade), "no fighting dummies, no fade");
                // the wire: a client plays the host's fixed version
                var r = new SwordMatchRules(9, f); r.Add(1, 0); r.Add(2, 1);
                r.Advance(15.1); r.Advance(3.1); r.Advance(30);
                string text = SwordMatchWire.Encode(r.State(), id => (byte)id);
                SwordMatchState back = null;
                Check(text.Split('|').Length == 4 && SwordMatchWire.Decode(text, b => (ulong)b, out back) && back.Variant == SwordVariant.Final, "the fourth part says it: " + text);
                var client = new SwordMatchSettings(); SwordRework.Adopt(client, back);
                Check(client.Variant == SwordVariant.Final && client.Features == want && client.Duration == 240 && client.Target == 0 && client.Tune.Pips == 5, "a client plays it"); });
            // R1017 (2026-12-07, the user: "따로 빼줘"): Pawn Rush's fun test is its own mode beside 폰 러쉬, as Sword Fight's
            // versions are, and the switch is off unless a match of that mode turns it on.
            Test("R1017: 폰 러쉬 개선판 is a hidden version of 폰 러쉬 - found, the same round and sizes, picked on 폰 러쉬's card; the fun test is off by default", () => {
                Check(GameModes.Find("pawnrush_fun") == GameModes.PawnRushFun && GameModes.Resolve("pawnrush_fun") == GameModes.PawnRushFun && GameModes.Find("kingrush") == GameModes.KingRush, "found");
                Check(GameModes.PawnRush("pawnrush_fun") && GameModes.PawnRush("kingrush") && !GameModes.PawnRush("swordfight") && !GameModes.Sword("pawnrush_fun"), "the 폰 러쉬 family");
                Check(GameModes.PawnRushFunMode("pawnrush_fun") && !GameModes.PawnRushFunMode("kingrush") && !GameModes.PawnRushFunMode(null), "the fun one");
                Check(GameModes.CardKey("pawnrush_fun") == GameModes.KingRush.Key && GameModes.CardKey("swordfight") == GameModes.SwordFight.Key, "picked on its card");
                Check(GameModes.Versions("pawnrush_fun") == GameModes.PawnRushVersions && GameModes.Versions("swordfight") == null && GameModes.Versions("other") == null, "a card's versions");
                Check(GameModes.VersionOf("pawnrush_fun") == 1 && GameModes.VersionOf("kingrush") == 0 && GameModes.VersionOf("swordfight") == -1 && GameModes.VersionOf("x") == -1, "a key's place");
                Check(GameModes.VersionName("pawnrush_fun") == "개선판" && GameModes.VersionName("kingrush") == "기본" && GameModes.VersionName("swordfight") == "", "names");
                Check(GameModes.PawnRushFun.Scene == GameModes.KingRush.Scene && MatchFormat.Picks("pawnrush_fun", true).SequenceEqual(MatchFormat.Picks("kingrush", true)) && MatchFormat.Fixed("pawnrush_fun") == 0, "the same round, the same sizes");
                Check(Array.IndexOf(GameModes.All, GameModes.PawnRushFun) < 0 && GameModes.All.Length == 2 && GameModes.Default == GameModes.KingRush, "no card of its own, 폰 러쉬 the default");
                Check(!PawnRushFunTest.DefaultOn, "폰 러쉬 stays as it was: the switch is off unless 폰 러쉬 개선판 turns it on"); });
            Test("Sword rework: the board's chess moves - one every 20 s from 0:20, no pedestal square, a rook rolls a whole line, a diagonal never cuts the board or the respawn squares, same seed same moves, only the queen's rim for good", () => {
                var t = SwordRework.Tune(SwordVariant.Retouch);
                var ghosts = SwordMoves.Ghosts(180, t);
                Check(ghosts.Count == 4 && ghosts[0].Cells.Length == 0 && ghosts[1].Cells.Length == 0 && ghosts[2].Cells.Length == 0 && ghosts[3].Cells.Length == 28 && ghosts[3].Piece == PieceKind.Queen && Math.Abs(ghosts[3].At - 120) < 1e-9, "the passes: the queen's rim at 2:00, nothing else erased");
                var kinds = new int[3];
                for (int seed = 0; seed < 40; seed++)
                {
                    var plan = SwordMoves.Plan(seed, 180, t);
                    Check(plan.Count >= 6, "moves " + seed + ": " + plan.Count);
                    var again = SwordMoves.Plan(seed, 180, t);
                    for (int i = 0; i < plan.Count; i++) Check(again[i].At == plan[i].At && again[i].Kind == plan[i].Kind && string.Join(",", again[i].Cells) == string.Join(",", plan[i].Cells), "same seed, same moves");
                    double last = 0;
                    foreach (var m in plan)
                    {
                        kinds[(int)m.Kind]++;
                        Check(m.At >= 20 && m.At > last && m.EndAt(t.BishopOut) < 175, "in order, inside the match " + m.At); last = m.At;
                        Check(m.EndAt(t.BishopOut) <= 119.5 || m.At >= 123.5, "never in the queen's seconds " + m.At);
                        foreach (int c in m.Cells) Check(c >= 0 && c < 64 && !SwordBoard.Obstacle(c) && (m.At < 120 || !SwordBoard.Rim(c)), "a square " + c + " at " + m.At);
                        if (m.Kind == SwordMoveKind.RookSweep)
                        {
                            Check((m.Dx != 0) != (m.Dy != 0) && m.Cells.Length == (m.At < 120 ? 8 : 6), "a rook rolls a whole line, one way");
                            for (int i = 1; i < m.Cells.Length; i++) Check(m.Cells[i] - m.Cells[i - 1] == m.Dx + 8 * m.Dy, "square after square");
                        }
                        else Check(m.Dx == 0 && m.Dy == 0 && m.Cells.Length >= (m.Kind == SwordMoveKind.BishopOut ? 3 : 2), "a diagonal of four, an L of three");
                    }
                    for (double clock = 0; clock < 185; clock += 0.25)
                    {
                        var gone = SwordMoves.OutAt(plan, clock, t.BishopOut);
                        var erased = SwordGhosts.ErasedAt(ghosts, clock); bool queen = SwordGhosts.QueenDone(ghosts, clock);
                        for (int c = 0; c < 64; c++) gone[c] |= erased[c];
                        Check(SwordBoard.Connected(gone), "one piece at " + clock + " seed " + seed);
                        Check(SwordBoard.SpawnCells(0, gone, queen).Count >= 2 && SwordBoard.SpawnCells(1, gone, queen).Count >= 2, "respawn squares at " + clock + " seed " + seed);
                    }
                    Check(SwordMoves.Current(plan, 5, t.BishopOut) == null && SwordMoves.Current(plan, plan[0].At + 0.1, t.BishopOut) == plan[0], "the move running");
                    var busy = SwordMoves.Busy(plan, plan[0].At, t.BishopOut);
                    foreach (int c in plan[0].Cells) Check(busy[c], "a move's squares are kept from respawns");
                }
                Check(kinds[0] > 20 && kinds[1] > 20 && kinds[2] > 20, "all three kinds: " + string.Join(",", kinds));
                Check(SwordMoves.Plan(1, 180, null).Count == 0 && SwordMoves.Plan(1, 180, new SwordTune { MoveEvery = 0 }).Count == 0, "no tune, no moves"); });
            Test("R967 emote keys: each of Ctrl+1 .. plays its own one of a piece's five emotes, Ctrl+1 the free basic one, the king has none", () => {
                Check(EmoteSlots.Count >= 4 && EmoteSlots.Count <= 9, "Ctrl+4 .. Ctrl+9 at most (one number key each)");
                var seen = new bool[EmoteSlots.PerPiece];
                for (int slot = 1; slot <= EmoteSlots.Count; slot++)
                {
                    int e = EmoteSlots.EmoteOf(slot);
                    Check(EmoteSlots.IsValid(slot) && e >= 0 && e < EmoteSlots.PerPiece && !seen[e], "slot " + slot + " plays an emote no other key does");
                    if (e >= 0 && e < seen.Length) seen[e] = true;
                }
                Check(EmoteSlots.EmoteOf(1) == EmoteSlots.Basic, "Ctrl+1 is the free basic one");
                Check(!EmoteSlots.IsValid(0) && !EmoteSlots.IsValid(EmoteSlots.Count + 1)
                      && EmoteSlots.EmoteOf(0) == -1 && EmoteSlots.EmoteOf(EmoteSlots.Count + 1) == -1, "no slot 0, none past the last key");
                for (int kind = 0; kind < ChessPieces.Count; kind++)
                    Check(EmoteSlots.HasEmotes((PieceKind)kind) == ((PieceKind)kind != PieceKind.King), "only the king has none: " + (PieceKind)kind);
                Check(!EmoteSlots.HasEmotes((PieceKind)9), "unknown piece"); });
            Test("R967 emote keys: a skill moment's count carries the piece and the emote in a byte, and nothing else reads as one", () => {
                for (int kind = 0; kind < ChessPieces.Count; kind++)
                    for (int e = 0; e < EmoteSlots.PerPiece; e++)
                    {
                        int packed = EmoteSlots.Pack((PieceKind)kind, e);
                        Check(packed >= 0 && packed <= 255, "fits the moment's byte " + kind + "/" + e);
                        bool ok = EmoteSlots.Unpack(packed, out var back, out int emote);
                        Check(ok == ((PieceKind)kind != PieceKind.King) && (!ok || (back == (PieceKind)kind && emote == e)), "round trip " + kind + "/" + e);
                    }
                Check(!EmoteSlots.Unpack(EmoteSlots.Pack(PieceKind.Pawn, EmoteSlots.PerPiece), out _, out _), "no sixth emote");
                Check(!EmoteSlots.Unpack(-1, out _, out _) && !EmoteSlots.Unpack(255, out _, out _), "a bad count is no emote"); });
            Test("Skill clips (R190): each stage plays its span of the clip, stretched over a set length or at 1x and held", () => {
                var m = new[] { 0f, 0.6f, 0.9f, 1.5f };
                Func<float, float, bool> Near = (a, b) => Math.Abs(a - b) < 1e-4f;
                Check(Near(SkillClipTiming.At(m, SkillClipTiming.Windup, 0f, 0.4f, 1.5f), 0f), "windup starts at mark 0");
                Check(Near(SkillClipTiming.At(m, SkillClipTiming.Windup, 0.2f, 0.4f, 1.5f), 0.3f), "windup stretched: half way");
                Check(Near(SkillClipTiming.At(m, SkillClipTiming.Windup, 0.9f, 0.4f, 1.5f), 0.6f), "windup over: held at mark 1");
                Check(Near(SkillClipTiming.At(m, SkillClipTiming.Active, 0.1f, 0f, 1.5f), 0.7f), "active of no set length: 1x");
                Check(Near(SkillClipTiming.At(m, SkillClipTiming.Active, 2f, 0f, 1.5f), 0.9f), "active held at mark 2");
                Check(Near(SkillClipTiming.At(m, SkillClipTiming.Recovery, 0.45f, 0.45f, 1.5f), 1.5f), "recovery ends at the clip's end");
                Check(Near(SkillClipTiming.At(null, SkillClipTiming.Active, 0f, 0f, 3f), 1f), "no marks: thirds");
                var bad = new[] { 0f, 2f, 1f, 9f };
                Check(Near(SkillClipTiming.At(bad, SkillClipTiming.Active, 5f, 0f, 1.5f), 1.5f), "out of order and out of the clip: in order, inside it");
                Check(Near(SkillClipTiming.At(m, SkillClipTiming.Recovery, -1f, 0.3f, 1.5f), 0.9f), "no time before a stage");
                Check(Near(SkillClipTiming.In(0f, 0.1f, 0.8f), 0f) && Near(SkillClipTiming.In(0.05f, 0.1f, 0.8f), 0.4f)
                      && Near(SkillClipTiming.In(1f, 0.1f, 0.8f), 0.8f) && Near(SkillClipTiming.In(0f, 0f, 2f), 1f), "blend in, capped"); });
            Test("Autopilot (R297): the same seed and steps give the same keys, another seed other keys", () => {
                var a = new AutoPilot(1234); var b = new AutoPilot(1234); var c = new AutoPilot(99);
                bool differs = false;
                for (int i = 0; i < 20000; i++)
                {
                    float dt = i % 7 == 0 ? 0.033f : 0.0167f;
                    var x = a.Step(dt); var y = b.Step(dt); var z = c.Step(dt);
                    Check(x.MoveX == y.MoveX && x.MoveY == y.MoveY && x.Sprint == y.Sprint && x.Jump == y.Jump && x.Skill == y.Skill
                          && x.Click == y.Click, "same seed, step " + i);
                    if (x.MoveX != z.MoveX || x.Jump != z.Jump || x.Skill != z.Skill) differs = true;
                }
                Check(differs, "another seed plays differently"); });
            Test("Autopilot (R297): walks forward on the whole, presses now and then, a move never longer than 1", () => {
                var p = new AutoPilot(7);
                int jumps = 0, skills = 0, clicks = 0, moving = 0, steps = 60 * 600;   // ten minutes at 60 frames a second
                double forward = 0;
                for (int i = 0; i < steps; i++)
                {
                    var f = p.Step(1f / 60f);
                    float length = (float)Math.Sqrt(f.MoveX * f.MoveX + f.MoveY * f.MoveY);
                    Check(length <= 1.0001f, "length " + length);
                    if (length > 0.5f) { moving++; forward += f.MoveY; }
                    if (f.Sprint) Check(length > 0.5f, "no sprint standing still");
                    if (f.Jump) jumps++;
                    if (f.Skill) skills++;
                    if (f.Click) clicks++;
                }
                double minutes = steps / 3600.0;
                Check(moving > steps * 0.7, "mostly walking: " + moving);
                Check(forward / moving > 0.6, "forward on the whole: " + forward / moving);
                Check(jumps / minutes >= 20 && jumps / minutes <= 80, "jumps a minute " + jumps / minutes);
                Check(skills / minutes >= 5 && skills / minutes <= 16, "skill presses a minute " + skills / minutes);
                Check(clicks / minutes >= 9 && clicks / minutes <= 31, "clicks a minute " + clicks / minutes);
                // A press is one step: the next step never repeats it.
                var q = new AutoPilot(7);
                bool last = false;
                for (int i = 0; i < 6000; i++) { var f = q.Step(1f / 60f); Check(!(f.Jump && last), "jump held"); last = f.Jump; } });
            Test("Autopilot (R297): asked on the command line, with a seed of its own or one made from the PC's id", () => {
                uint seed, s1, s2;
                Check(!AutoPilot.Requested(new[] { "game.exe" }, 5, out seed) && !AutoPilot.Requested(null, 5, out seed), "not asked");
                Check(AutoPilot.Requested(new[] { "game.exe", "-autopilot=42" }, 5, out seed) && seed == 42, "given seed");
                Check(!AutoPilot.Requested(new[] { "-autopilot=x" }, 5, out seed), "not a number");
                Check(AutoPilot.Requested(new[] { "-autopilot" }, 76561198000000001UL, out s1)
                      && AutoPilot.Requested(new[] { "-autopilot" }, 76561198000000002UL, out s2) && s1 != s2 && s1 != 0, "every PC its own");
                Check(AutoPilot.Requested(new[] { "-autopilot" }, 0, out seed) && seed != 0, "never 0"); });
            Test("Ragdoll snapshot (R297, R541): 30-byte header, 67 bytes a pawn and 76 while its hook is out of the hand; 12 fit in 1024", () => {
                Check(RagdollWire.HeaderBytes == 30 && RagdollWire.PoseBytes == 67 && RagdollWire.MaxPoseBytes == 76 && RagdollWire.HookBytes == 9, "sizes");
                Check(RagdollWire.HeaderBytes + 12 * RagdollWire.MaxPoseBytes <= RagdollWire.MaxBytes, "12 swung hooks fit");
                var poses = new List<PoseWire>();
                for (int i = 0; i < 14; i++) poses.Add(WirePose(i + 1, 0));
                Check(RagdollWire.Snapshot(9, 1, 2, 0, poses, 12).Length == 834, "12 pawns, hooks put away: 834 bytes (810 from R297, 918 before)");
                poses[3].Hook = 1;
                Check(RagdollWire.Snapshot(9, 1, 2, 0, poses, 12).Length == 834, "a hook in the hand adds nothing");
                poses[5].Hook = 3;
                Check(RagdollWire.Snapshot(9, 1, 2, 0, poses, 12).Length == 843, "a flying hook adds its 9");
                Check(RagdollWire.Snapshot(9, 1, 2, 0, poses, 14).Length == 843, "never more than 12 pawns");
                Check(RagdollWire.Snapshot(9, 1, 2, 0, poses, 0).Length == 30, "none"); });
            Test("Ragdoll snapshot (R297): every field comes back; a hook put away or in the hand reads 0 for its gauge and point", () => {
                var poses = new List<PoseWire>();
                for (int i = 0; i < 12; i++) poses.Add(WirePose(i + 1, (byte)(i % 6)));
                byte[] bytes = RagdollWire.Snapshot(77, 123456, 987654, 4321.25, poses, 12);
                var into = new SnapshotWire();
                Check(RagdollWire.ReadSnapshot(bytes, 77, into), "read");
                Check(into.Tick == 123456 && into.HostTimeMs == 987654 && into.ObstacleTime == 4321.25 && into.Count == 12, "header");
                for (int i = 0; i < 12; i++)
                {
                    PoseWire a = poses[i], b = into.At(i);
                    Check(SameFixed(a, b), "pawn " + i);
                    bool tail = a.Hook >= RagdollWire.HookTail;
                    Check(b.HookCharge == (tail ? a.HookCharge : 0) && b.HookX == (tail ? a.HookX : 0) && b.HookY == (tail ? a.HookY : 0)
                          && b.HookZ == (tail ? a.HookZ : 0), "hook gauge and point, pawn " + i);
                } });
            Test("Ragdoll snapshot (R297): read only if it ends exactly where its last pawn does, every field in range", () => {
                var into = new SnapshotWire();
                byte[] good = RagdollWire.Snapshot(5, 1, 1, 0, new List<PoseWire> { WirePose(1, 0), WirePose(2, 4), WirePose(3, 1) }, 3);
                Check(good.Length == 30 + 67 + 76 + 67 && RagdollWire.ReadSnapshot(good, 5, into), "good");
                Check(!RagdollWire.ReadSnapshot(Resized(good, good.Length - 1), 5, into), "a byte short");
                Check(!RagdollWire.ReadSnapshot(Resized(good, good.Length + 1), 5, into), "a byte over");
                Check(!RagdollWire.ReadSnapshot(Resized(good, good.Length - RagdollWire.HookBytes), 5, into), "a hook's tail short");
                Check(!RagdollWire.ReadSnapshot(Resized(good, 1025), 5, into) && !RagdollWire.ReadSnapshot(Resized(good, 29), 5, into), "too long, too short");
                Check(!RagdollWire.ReadSnapshot(good, 6, into), "another match");
                var bad = (byte[])good.Clone(); bad[0] ^= 1; Check(!RagdollWire.ReadSnapshot(bad, 5, into), "magic");
                bad = (byte[])good.Clone(); bad[4] = 3; Check(!RagdollWire.ReadSnapshot(bad, 5, into), "type");
                bad = (byte[])good.Clone(); bad[29] = 2; Check(!RagdollWire.ReadSnapshot(bad, 5, into), "count 2");
                bad = (byte[])good.Clone(); bad[29] = 4; Check(!RagdollWire.ReadSnapshot(bad, 5, into), "count 4");
                bad = (byte[])good.Clone(); bad[29] = 13; Check(!RagdollWire.ReadSnapshot(bad, 5, into), "count 13");
                // The second pawn (from byte 97): its hook at +63 (R541: id 8, point 8, rotations 44, flags, stamina,
                // escape). As 1 its tail would be read as the third pawn.
                bad = (byte[])good.Clone(); bad[97 + 63] = 1; Check(!RagdollWire.ReadSnapshot(bad, 5, into), "a tail behind a hook in the hand");
                bad = (byte[])good.Clone(); bad[97 + 63] = 6; Check(!RagdollWire.ReadSnapshot(bad, 5, into), "hook 6");
                bad = (byte[])good.Clone(); bad[30 + 60] = 3; Check(!RagdollWire.ReadSnapshot(bad, 5, into), "state 3");
                bad = (byte[])good.Clone(); bad[30 + 64] = 200; Check(!RagdollWire.ReadSnapshot(bad, 5, into), "no such piece");
                bad = (byte[])good.Clone(); Array.Clear(bad, 30, 8); Check(!RagdollWire.ReadSnapshot(bad, 5, into), "id 0");
                bad = (byte[])good.Clone(); Array.Copy(bad, 30, bad, 30 + 67 + 76, 8); Check(!RagdollWire.ReadSnapshot(bad, 5, into), "an id twice");
                Check(!RagdollWire.ReadSnapshot(RagdollWire.Snapshot(5, 1, 1, double.NaN, new List<PoseWire> { WirePose(1, 0) }, 1), 5, into), "NaN clock");
                Check(RagdollWire.ReadSnapshot(good, 5, into) && into.Count == 3, "a refused packet leaves the next one readable"); });
            Test("Ragdoll snapshot (R297): the 16-bit echo of a send time still gives the round trip across its wrap", () => {
                Check(RagdollWire.AckAge(70000, 69950u & 0xFFFF) == 50, "plain");
                Check(RagdollWire.AckAge(65540u, 65500u & 0xFFFF) == 40, "across 65536");
                Check(RagdollWire.AckAge(4000000120u, 4000000020u & 0xFFFF) == 100, "late in the clock");
                Check(RagdollWire.AckAge(123, 0) == -1, "no echo");
                var poses = new List<PoseWire> { WirePose(1, 0) };
                uint sent = 1234567890u;
                poses[0].Ack = (ushort)sent;
                var into = new SnapshotWire();
                Check(RagdollWire.ReadSnapshot(RagdollWire.Snapshot(1, 1, 1, 0, poses, 1), 1, into) && RagdollWire.AckAge(sent + 87, into.At(0).Ack) == 87,
                      "through a packet"); });
            Test("Packets (R297 [3]): every Core packet's bytes for a fixed input are the ones pinned before their buffers were reused", () => {
                string got = GoldenBytes();
                Check(got == Golden, "bytes changed: " + got);
                Check(GoldenBytes() == Golden, "and again, through the reused buffers"); });
            Test("Packets (R297 [3]): reused streams write and read like fresh ones, a short packet after a long one too", () => {
                var streams = new PacketStreams(64);
                var w = streams.Begin();
                for (int i = 0; i < 40; i++) w.Write((ulong)i * 0x0101010101010101UL);   // 320 bytes: past its first capacity
                Check(streams.Finish().Length == 320, "a long packet");
                w = streams.Begin(); w.Write(0xDEADBEEFu); w.Write((short)-2); w.Write(1.5f); w.Write(-0.25d); w.Write((sbyte)-7); w.Write(true);
                byte[] shortOne = streams.Finish();
                byte[] fresh = Through(f => { f.Write(0xDEADBEEFu); f.Write((short)-2); f.Write(1.5f); f.Write(-0.25d); f.Write((sbyte)-7); f.Write(true); });
                Check(shortOne.SequenceEqual(fresh), "the short one's bytes are a fresh writer's");
                var r = streams.Open(new byte[300]);
                r.ReadBytes(300);
                r = streams.Open(shortOne);
                Check(r.ReadUInt32() == 0xDEADBEEFu && r.ReadInt16() == -2 && r.ReadSingle() == 1.5f && r.ReadDouble() == -0.25d && r.ReadSByte() == -7 && r.ReadBoolean(), "read back");
                bool ended = false;
                try { r.ReadByte(); } catch (System.IO.EndOfStreamException) { ended = true; }
                Check(ended, "the short packet ends where it does, not where the long one did");
                r = streams.Open(new byte[] { 1, 2, 3, 4, 5 }, 3);
                ended = false;
                try { r.ReadUInt32(); } catch (System.IO.EndOfStreamException) { ended = true; }
                Check(ended, "only the length asked for");
                var pool = new PacketPool(16);
                Check(pool.Get(10) == pool.Get(10) && pool.Get(10).Length == 10 && pool.Get(9) != pool.Get(10), "one array per length");
                Check(pool.Get(17) != pool.Get(17) && pool.Get(0).Length == 0, "past its largest length: a new array each time"); });
            Test("Flat motion snapshot (R297 [5]): never more than twelve pawns, so a thirteenth no longer makes it unreadable", () => {
                var many = new List<PawnState>();
                for (int i = 1; i <= 13; i++) many.Add(PawnMotor.Spawn((ulong)i, (i - 1) % 2, (i - 1) % 6));
                var bytes = MotionProtocol.Snapshot(5, 1, many);
                Check(bytes.Length == 18 + 12 * 30, "twelve pawns' bytes, got " + bytes.Length);
                Check(MotionProtocol.ReadSnapshot(bytes, 5, out uint tick, out var got) && got.Count == 12 && got[11].Id == 12, "the first twelve, readable"); });
            Test("Skill moments (R297 [5]): a client's 0 is nothing confirmed yet, so a host past 32767 moments still reaches it", () => {
                var log = new SkillEventLog();
                for (uint ms = 0; ms < 40000; ms++) { log.Add(new SkillWireEvent { Mode = SkillWire.ModePawnRush, Kind = 1 }, ms); log.Expire(ms); }
                Check(SkillWire.Newer(log.First, 0) == false, "the log is numbered past 32767 (first " + log.First + ")");
                var batch = new List<SkillWireEvent>();
                log.After(0, 255, batch);
                Check(batch.Count == 0, "taken as a number, 0 hid every moment");
                ushort acked = 0; bool set = false;
                SkillWire.TakeAck(0, ref acked, ref set);
                Check(!set, "0 sets nothing");
                log.After(set ? acked : unchecked((ushort)(log.First - 1)), 255, batch);
                Check(batch.Count == 255, "so the client gets the moments kept, got " + batch.Count);
                ushort confirmed = unchecked((ushort)(log.First + 9));
                SkillWire.TakeAck(confirmed, ref acked, ref set);
                Check(set && acked == confirmed, "its first real confirmation counts, though not newer than 0");
                SkillWire.TakeAck(0, ref acked, ref set);
                SkillWire.TakeAck(unchecked((ushort)(confirmed - 3)), ref acked, ref set);
                Check(acked == confirmed, "a later 0 or an older number changes nothing");
                SkillWire.TakeAck(unchecked((ushort)(confirmed + 5)), ref acked, ref set);
                Check(acked == unchecked((ushort)(confirmed + 5)), "a newer one moves it on"); });
            Test("Metrics box grades (R521): green, orange and red at each number's two lines; grey while nothing is measured", () => {
                Check(NetHealth.Fps(60) == NetGrade.Good && NetHealth.Fps(55) == NetGrade.Good && NetHealth.Fps(45) == NetGrade.Warn
                      && NetHealth.Fps(29) == NetGrade.Bad && NetHealth.Fps(0) == NetGrade.None, "frames: green from 55, orange from 30");
                Check(NetHealth.Ping(40) == NetGrade.Good && NetHealth.Ping(80) == NetGrade.Good && NetHealth.Ping(81) == NetGrade.Warn
                      && NetHealth.Ping(150) == NetGrade.Warn && NetHealth.Ping(151) == NetGrade.Bad, "ping: 80 and 150 ms");
                Check(NetHealth.Ping(0) == NetGrade.None && NetHealth.Ping(-1) == NetGrade.None, "no round trip yet is grey, not green");
                Check(NetHealth.AtMost(0, NetHealth.PingGood, NetHealth.PingWarn) == NetGrade.Good, "Steam's 0 ms on a LAN is green");
                Check(NetHealth.Felt(120) == NetGrade.Good && NetHealth.Felt(200) == NetGrade.Warn && NetHealth.Felt(300) == NetGrade.Bad
                      && NetHealth.Felt(-1) == NetGrade.None, "a press until it shows: 150 and 250 ms");
                Check(NetHealth.Loss(0) == NetGrade.Good && NetHealth.Loss(0.01) == NetGrade.Good && NetHealth.Loss(0.03) == NetGrade.Warn
                      && NetHealth.Loss(0.06) == NetGrade.Bad, "loss: 1% and 5%");
                Check(NetHealth.Jitter(4) == NetGrade.Good && NetHealth.Jitter(20) == NetGrade.Warn && NetHealth.Jitter(31) == NetGrade.Bad, "jitter: 10 and 30 ms");
                Check(NetHealth.Snapshots(60, 60) == NetGrade.Good && NetHealth.Snapshots(54, 60) == NetGrade.Good
                      && NetHealth.Snapshots(40, 60) == NetGrade.Warn && NetHealth.Snapshots(19, 60) == NetGrade.Bad, "60 aimed at: green from 54, orange from 20");
                Check(NetHealth.Snapshots(27, 30) == NetGrade.Good && NetHealth.Snapshots(25, 30) == NetGrade.Warn
                      && NetHealth.Snapshots(0, 30) == NetGrade.Bad && NetHealth.Snapshots(5, 0) == NetGrade.None, "30 aimed at: green from 27; no rate is grey");
                Check(NetHealth.Pace(1.0) == NetGrade.Good && NetHealth.Pace(0.9) == NetGrade.Warn && NetHealth.Pace(0.5) == NetGrade.Bad
                      && NetHealth.Pace(-1) == NetGrade.None, "physics against real time: 95% and 80%");
                Check(NetHealth.Upload(261) == NetGrade.Good && NetHealth.Upload(790) == NetGrade.Good && NetHealth.Upload(1000) == NetGrade.Warn && NetHealth.Upload(1300) == NetGrade.Bad, "upload: 900 and 1200 KB/s");
                Check(NetHealth.Worse(NetGrade.None, NetGrade.Good) == NetGrade.Good && NetHealth.Worse(NetGrade.Warn, NetGrade.Good) == NetGrade.Warn
                      && NetHealth.Worse(NetGrade.Warn, NetGrade.Bad) == NetGrade.Bad, "the head shows the worst; grey counts for nothing");
                Check(NetHealth.AtMost(double.NaN, 1, 2) == NetGrade.None && NetHealth.AtLeast(double.NaN, 2, 1) == NetGrade.None, "NaN is not measured"); });
            Test("Performance line (R1100): what each number shows; ping and packet loss coloured by the metrics box's lines, frames never", () => {
                Check(PerfReadout.Fps(59.6) == "60" && PerfReadout.Fps(144) == "144" && PerfReadout.Fps(0) == PerfReadout.None
                      && PerfReadout.Fps(double.NaN) == PerfReadout.None, "frames: whole, a dash before the first count");
                Check(PerfReadout.Ping(42) == "42" && PerfReadout.Ping(0) == "0" && PerfReadout.Ping(-1) == PerfReadout.None, "ping: Steam's ms, 0 on a LAN, a dash unknown");
                Check(PerfReadout.PingGrade(80) == NetGrade.Good && PerfReadout.PingGrade(81) == NetGrade.Warn && PerfReadout.PingGrade(150) == NetGrade.Warn
                      && PerfReadout.PingGrade(151) == NetGrade.Bad && PerfReadout.PingGrade(0) == NetGrade.Good
                      && PerfReadout.PingGrade(-1) == NetGrade.None, "ping: 80 and 150 ms, a LAN's 0 green, unknown grey");
                Check(PerfReadout.Loss(0) == "0.0" && PerfReadout.Loss(0.012) == "1.2" && PerfReadout.Loss(0.0496) == "5.0" && PerfReadout.Loss(1) == "100.0"
                      && PerfReadout.Loss(-1) == PerfReadout.None && PerfReadout.Loss(double.NaN) == PerfReadout.None, "loss: a percentage to a tenth, a dash unknown");
                Check(PerfReadout.LossGrade(0) == NetGrade.Good && PerfReadout.LossGrade(0.0104) == NetGrade.Good && PerfReadout.LossGrade(0.0106) == NetGrade.Warn
                      && PerfReadout.LossGrade(0.0504) == NetGrade.Warn && PerfReadout.LossGrade(0.0506) == NetGrade.Bad,
                      "graded as shown: 1.0 green, 1.1 orange, 5.0 orange, 5.1 red");
                Check(PerfReadout.LossGrade(-1) == NetGrade.None && PerfReadout.LossGrade(double.NaN) == NetGrade.None, "unknown loss is grey"); });
            Test("Metrics box grades (R521): the lines agree with the snapshot rates, the jitter buffer and twelve players' upload", () => {
                Check(NetHealth.TargetFromInterval(1000.0 / 60) == 60 && NetHealth.TargetFromInterval(1000.0 / 30) == 30
                      && NetHealth.TargetFromInterval(0) == 30 && NetHealth.TargetFromInterval(PlaybackDelay.DefaultIntervalMs) == 30, "a client reads 30 or 60 from the interval");
                int slow = (int)Math.Round(1 / SnapshotRate.Normal);
                Check(NetHealth.Snapshots(slow, slow) == NetGrade.Good && NetHealth.RateWarn < slow, "the slow rate itself is green, and its shortfall orange before red");
                Check(NetHealth.LossWarn <= PlaybackDelay.LossyShare, "red by the time the jitter buffer waits a snapshot more for losses");
                Check(NetHealth.JitterGood > PlaybackDelay.FreeJitterMs, "the jitter that costs nothing is green");
                // R1134: a full Pawn Rush match goes at 60 snapshots a second.
                double twelve = SnapshotRate.SnapshotBytes(12) / SnapshotRate.Interval(11, 12, SnapshotRate.PawnRushBudgetBytes) * 11 / 1024.0;
                Check(twelve < NetHealth.UploadGood && twelve > NetHealth.UploadGood / 2, "twelve players at 60 a second (" + twelve.ToString("0") + " KB/s) are green, not far under the line");
                Check(NetHealth.FpsGood <= 1 / SnapshotRate.Fast, "60 frames a second is green");
                var none = RouteSummary.None;
                Check(!none.Known && none.PingMs < 0, "no route known yet");
                Check(new RouteSummary { Relayed = 1, PingMs = 30 }.Known, "a relayed route is a known one"); });
            Test("Runaway pawn (R531): flung hips are past every speed a course gives, broken numbers too", () => {
                Check(!PawnRushRunaway.Flung(0f, 0f, 0f) && !PawnRushRunaway.Flung(9.6f, 0f, 0f), "standing, the sprint");
                Check(!PawnRushRunaway.Flung(0f, 14f, 8f) && !PawnRushRunaway.Flung(9.6f, 18f, 0f), "a launch pad, one taken at a sprint");
                Check(!PawnRushRunaway.Flung(0f, -34.3f, 0f) && !PawnRushRunaway.Flung(28f, 6f, -4f), "a 60 m fall, the robot arm's hardest hit (29 m/s)");
                Check(!PawnRushRunaway.Flung(32f, 0f, 9.6f) && !PawnRushRunaway.Flung(0f, -49.9f, 0f), "the rook's chain at a sprint, just under the line");
                Check(PawnRushRunaway.Flung(1800f, 550f, -465f) && PawnRushRunaway.Flung(40f, 0f, 40f) && PawnRushRunaway.Flung(0f, -50.5f, 0f),
                      "a wrapping boat's bat (11-09), fast sideways, a fall past the line");
                Check(PawnRushRunaway.Flung(float.NaN, 0f, 0f) && PawnRushRunaway.Flung(0f, float.PositiveInfinity, 0f), "broken numbers"); });
            Test("Unstuck (R786): stuck only after 5 s of pushing within 1 m, barred states start it again, the hold, the cooldown, never forward", () => {
                var w = new StuckWatch();
                for (int i = 0; i < 40; i++) w.Step(.1f, 0f, 0f, i * .5f, true, false);
                Check(!w.Stuck && w.Pushed < 1f, "walking along is never stuck");
                w.Reset();
                for (int i = 0; i < 19; i++) w.Step(.25f, (i % 2) * .4f, 0f, 0f, true, false);
                Check(!w.Stuck && w.StuckWithin(StuckWatch.Slack), "4.75 s flailing within 1 m: not yet, but within the host's slack");
                w.Step(.25f, 0f, .3f, 0f, true, false);
                Check(w.Stuck, "5 s of pushing within 1 m is stuck");
                w.Reset();
                for (int i = 0; i < 12; i++) w.Step(.25f, 0f, 0f, 0f, true, false);
                for (int i = 0; i < 40; i++) w.Step(.25f, 0f, 0f, 0f, false, false);
                Check(w.Pushed == 3f, "letting go of the keys pauses the count");
                for (int i = 0; i < 8; i++) w.Step(.25f, 0f, 0f, 0f, true, false);
                Check(w.Stuck, "and pushing again goes on from there");
                w.Step(.1f, 0f, 0f, 0f, true, true);
                Check(!w.Stuck && w.Pushed == 0f, "held, carried or a respawn waiting: starts again");
                for (int i = 0; i < 60; i++) w.Step(.1f, 0f, 0f, 0f, true, false);
                w.Step(.1f, 0f, 0f, 1.2f, true, false);
                Check(!w.Stuck && w.Pushed < .2f, "moving past 1 m starts again");
                w.Step(.1f, float.NaN, 0f, 0f, true, false);
                Check(!w.Stuck && w.Pushed == 0f, "broken numbers never count");
                var hold = new UnstuckHold();
                bool done = false;
                for (int i = 0; i < 7; i++) done |= hold.Step(.25f, true, true);
                Check(!done && hold.Share > .85f, "1.75 s held: not yet");
                Check(hold.Step(.25f, true, true) && !hold.Step(.25f, true, true), "2 s held: done once");
                hold.Step(.1f, true, false);
                Check(hold.Held == 0f, "letting go starts the hold again");
                for (int i = 0; i < 15; i++) hold.Step(.1f, true, true);
                hold.Step(.1f, false, true);
                Check(hold.Held == 0f, "no longer stuck: the hold starts again");
                Check(StuckWatch.Ready(5f, -1f) && !StuckWatch.Ready(40f, 20f) && StuckWatch.Ready(50f, 20f), "never used, 20 s after, 30 s after");
                Check(StuckWatch.SecondsLeft(40f, 20f) == 10 && StuckWatch.SecondsLeft(50f, 20f) == 0, "seconds left");
                int[] orders = { 1, 2, 3, 4 }, sections = { 0, 0, 2, 2 };
                float[] metres = { 5f, 40f, 10f, 60f }, dist = { 90f, 50f, 12f, 30f };
                Check(StuckWatch.Back(orders, sections, metres, dist, 4, 2, 70f) == 3, "past every checkpoint: the highest");
                Check(StuckWatch.Back(orders, sections, metres, dist, 4, 2, 30f) == 2, "knocked back behind checkpoint 4: checkpoint 3, not 4");
                Check(StuckWatch.Back(orders, sections, metres, dist, 4, 2, 58f) == 3, "a checkpoint 2 m ahead in the same section counts as here");
                Check(StuckWatch.Back(orders, sections, metres, dist, 4, 1, 999f) == 1, "fallen back into an earlier section: its last checkpoint");
                Check(StuckWatch.Back(orders, sections, metres, dist, 4, 0, 1f) == -1, "behind every checkpoint reached: none (the start)");
                Check(StuckWatch.Back(orders, sections, metres, dist, 4, -1, 0f) == 2, "unmeasured: the nearest one");
                Check(StuckWatch.Back(orders, new[] { -1, -1, -1, -1 }, metres, dist, 4, 2, 70f) == -1, "checkpoints the course cannot measure are not taken"); });
            Test("Streamer mode (R792): others' names as a numbered player kept all run, mine and nameless ones stay, codes as dots", () => {
                StreamerMode.Reset();
                Check(StreamerMode.Name(5, "갬빗", false) == "갬빗" && StreamerMode.Code("42 6890 6151") == "42 6890 6151", "off: as they are");
                int before = StreamerMode.Version;
                StreamerMode.Set(true, true);
                Check(StreamerMode.Version != before, "a change moves the version");
                int at = StreamerMode.Version;
                StreamerMode.Set(true, true);
                Check(StreamerMode.Version == at, "the same settings again do not");
                Check(StreamerMode.Number(5) == 1 && StreamerMode.Number(9) == 2 && StreamerMode.Number(5) == 1, "numbers in the order met, kept");
                Check(StreamerMode.Name(5, "갬빗", false) == StreamerMode.Alias(5) && StreamerMode.Alias(5) != StreamerMode.Alias(9), "another player: a numbered player");
                Check(StreamerMode.Alias(9).Contains("2"), "the number shows");
                Check(StreamerMode.Name(9, "폰돌이", true) == "폰돌이" && StreamerMode.Name(0, "BOT 1", false) == "BOT 1", "mine, and one with no id, stay");
                Check(StreamerMode.Listed(3, "앙파상", false).Contains("3") && StreamerMode.Listed(3, "앙파상", true) == "앙파상", "a stored name by its place, mine stays");
                Check(StreamerMode.Code("42 6890 6151") == "●● ●●●● ●●●●" && StreamerMode.Code("") == "" && StreamerMode.Code(null) == null, "codes as dots, the gaps kept");
                StreamerMode.Set(true, false);
                Check(StreamerMode.Code("42 6890") == "42 6890" && StreamerMode.Name(5, "갬빗", false) != "갬빗", "each hides on its own");
                StreamerMode.Reset();
                Check(!StreamerMode.HideNames && !StreamerMode.HideCodes, "reset"); });
            Test("Colour aid (R792): off is the identity, a grey stays grey, red and green apart for a red-green eye, the strength scales it", () => {
                Func<float[], float[], float> gap = (a, b) => { float d = 0f; for (int i = 0; i < 9; i++) d = Math.Max(d, Math.Abs(a[i] - b[i])); return d; };
                var identity = new float[] { 1f, 0f, 0f, 0f, 1f, 0f, 0f, 0f, 1f };
                Check(gap(ColourAid.Matrix(ColourAid.Off, 1f), identity) == 0f && gap(ColourAid.Matrix(ColourAid.Protan, 0f), identity) == 0f
                      && gap(ColourAid.Matrix(9, 1f), identity) == 0f && gap(ColourAid.Matrix(ColourAid.Deutan, float.NaN), identity) == 0f, "off, no strength, unknown: identity");
                for (int kind = ColourAid.Protan; kind <= ColourAid.Tritan; kind++)
                {
                    var m = ColourAid.Matrix(kind, 1f);
                    foreach (float v in m) Check(!float.IsNaN(v) && !float.IsInfinity(v) && Math.Abs(v) < 2f, "a matrix URP's channel mixer can take (-200..200 %)");
                    ColourAid.Apply(m, .5f, .5f, .5f, out float r, out float g, out float b);
                    Check(Math.Abs(r - .5f) < 1e-3f && Math.Abs(g - .5f) < 1e-3f && Math.Abs(b - .5f) < 1e-3f, "a grey stays grey");
                    var half = ColourAid.Matrix(kind, .5f);
                    for (int i = 0; i < 9; i++) Check(Math.Abs(half[i] - (identity[i] + m[i]) * .5f) < 1e-5f, "half strength is halfway");
                }
                foreach (int kind in new[] { ColourAid.Protan, ColourAid.Deutan })
                {
                    ColourAid.Apply(ColourAid.Matrix(kind, 1f), 1f, 0f, 0f, out _, out float rg, out float rb);
                    ColourAid.Apply(ColourAid.Matrix(kind, 1f), 0f, 1f, 0f, out _, out float gg, out float gb);
                    Check(Math.Abs(rb - gb) > .3f, "red and green end up far apart in blue, which a red-green eye sees");
                }
                Check(gap(ColourAid.InAces(identity), identity) < 1e-3f, "in ACEScg the identity stays (near) the identity");
                for (int kind = ColourAid.Protan; kind <= ColourAid.Tritan; kind++)
                {
                    var aces = ColourAid.InAces(ColourAid.Matrix(kind, 1f));
                    ColourAid.Apply(aces, .4f, .4f, .4f, out float r, out float g, out float b);
                    Check(Math.Abs(r - .4f) < 2e-3f && Math.Abs(g - .4f) < 2e-3f && Math.Abs(b - .4f) < 2e-3f, "and a grey stays grey there too");
                    foreach (float v in aces) Check(Math.Abs(v) < 2f, "within the mixer's range there too");
                } });
            Test("Host fitness (R533): the graphics card counts too - a fast one costs nothing, a slow one the square root of how much slower, never under 40%", () => {
                int cpu = HostFitness.Base(40, 8, 16000, false);
                Check(cpu == 1000 && HostFitness.Base(40, 8, 16000, false, 0) == cpu && HostFitness.Base(40, 8, 16000, false, -1) == cpu, "an unmeasured card costs nothing");
                Check(HostFitness.Base(40, 8, 16000, false, 3) == cpu && HostFitness.Base(40, 8, 16000, false, HostFitness.ReferenceGpuMs) == cpu, "a card at or under the reference time costs nothing");
                Check(HostFitness.Base(40, 8, 16000, false, 24) == cpu / 2, "four times slower than the reference: half, got " + HostFitness.Base(40, 8, 16000, false, 24));
                int entry = HostFitness.Base(40, 8, 16000, false, 9), chip = HostFitness.Base(40, 8, 16000, false, 80), worse = HostFitness.Base(40, 8, 16000, false, 400);
                Check(entry < cpu && entry > cpu * 3 / 4, "a somewhat slower card loses a little: " + entry);
                Check(chip == (int)Math.Round(cpu * HostFitness.GpuFloor) && worse == chip, "an integrated chip is floored: " + chip + " / " + worse);
                // The comparison the user asked for (CPU and GPU together): a faster processor with an integrated chip against a
                // somewhat slower processor with a real card.
                Check(HostFitness.Base(30, 8, 16000, false, 80) < HostFitness.Base(40, 8, 16000, false, 4), "a fast CPU does not make up for an integrated chip");
                Check(HostFitness.Base(30, 8, 16000, false, 4) > HostFitness.Base(40, 8, 16000, false, 4), "with good cards on both, the processor decides");
                Check(HostFitness.GpuFactor(double.NaN) == 1 && HostFitness.Base(0, 8, 16000, false, 4) == 0, "nothing measured"); });
            Test("The host of a running match (R536): a PC a tenth better takes it, one of the same class does not; pings and unknown machines as at the start", () => {
                var host = new HostElection.Candidate { Id = 5, Fitness = 400, BaseFitness = 1000, PingMs = 20 };
                Func<int, int, int, HostElection.Candidate> other = (machine, ping, now) => new HostElection.Candidate { Id = 3, Fitness = now > 0 ? now : machine, BaseFitness = machine, PingMs = ping };
                Func<HostElection.Candidate, ulong> elect = c => HostElection.StartHost(5, new[] { host, c }, HostElection.LiveMargin);
                Check(HostElection.LiveMargin > HostElection.StartMargin && HostElection.LiveMargin < HostElection.StruggleMargin, "between the start's margin and a struggling host's");
                Check(elect(other(1099, 20, 0)) == 5 && elect(other(1000, 20, 0)) == 5, "a PC of the same class (a lower Steam ID, too) leaves the host where it is");
                Check(elect(other(1101, 20, 0)) == 3 && elect(other(1500, 20, 0)) == 3, "a tenth better takes the match");
                // Machines alone, as at the start: the newcomer's frame rate has just dipped, the host's is low because it hosts.
                Check(elect(other(1500, 20, 300)) == 3, "frame rates of the moment decided it");
                Check(elect(other(1500, 240, 0)) == 5, "a far-away PC is not the better host");
                Check(elect(other(0, 20, 0)) == 5, "an unmeasured machine took the match"); });
            Test("Leave penalty (R533, rule 3): two desertions free, then 10 minutes, 30 minutes, an hour; each counts for 24 hours", () => {
                Check(LeavePenalty.BanSeconds(0) == 0 && LeavePenalty.BanSeconds(1) == 0 && LeavePenalty.BanSeconds(2) == 0, "two chances");
                Check(LeavePenalty.BanSeconds(3) == 600 && LeavePenalty.BanSeconds(4) == 1800 && LeavePenalty.BanSeconds(5) == 3600 && LeavePenalty.BanSeconds(9) == 3600,
                      "10 minutes, 30 minutes, an hour and an hour from then on");
                double t0 = 1.7e9;
                var leaves = new List<double>();
                Check(LeavePenalty.Count(leaves, t0) == 0 && LeavePenalty.SecondsLeft(leaves, t0) == 0 && LeavePenalty.SecondsLeft(null, t0) == 0, "nothing yet");
                leaves = LeavePenalty.Add(leaves, t0);
                leaves = LeavePenalty.Add(leaves, t0 + 1000);
                Check(LeavePenalty.Count(leaves, t0 + 1001) == 2 && LeavePenalty.SecondsLeft(leaves, t0 + 1001) == 0, "the first two cost nothing");
                leaves = LeavePenalty.Add(leaves, t0 + 2000);
                Check(LeavePenalty.Count(leaves, t0 + 2000) == 3 && LeavePenalty.SecondsLeft(leaves, t0 + 2000) == 600, "the third: 10 minutes from its moment");
                Check(LeavePenalty.SecondsLeft(leaves, t0 + 2599) == 1 && LeavePenalty.SecondsLeft(leaves, t0 + 2600) == 0, "and over after them");
                leaves = LeavePenalty.Add(leaves, t0 + 3000);
                Check(LeavePenalty.SecondsLeft(leaves, t0 + 3000) == 1800, "the fourth: 30 minutes");
                leaves = LeavePenalty.Add(leaves, t0 + 5000);
                Check(LeavePenalty.SecondsLeft(leaves, t0 + 5000) == 3600, "the fifth: an hour");
                leaves = LeavePenalty.Add(leaves, t0 + 9000);
                Check(LeavePenalty.SecondsLeft(leaves, t0 + 9000) == 3600 && LeavePenalty.Count(leaves, t0 + 9000) == 6, "the sixth: an hour again");
                // 24 hours after each one it stops counting: the first two have dropped out, so the next is a fifth, not a seventh.
                double day = LeavePenalty.Window;
                Check(LeavePenalty.Count(leaves, t0 + day - 1) == 6 && LeavePenalty.Count(leaves, t0 + day) == 5 && LeavePenalty.Count(leaves, t0 + day + 1000) == 4, "each drops out after 24 hours");
                Check(LeavePenalty.Count(leaves, t0 + 9000 + day) == 0 && LeavePenalty.SecondsLeft(leaves, t0 + 9000 + day) == 0, "a day after the last: clean");
                var next = LeavePenalty.Add(leaves, t0 + 9000 + day);
                Check(next.Count == 1 && LeavePenalty.SecondsLeft(next, t0 + 9000 + day) == 0, "then the count starts over, and what no longer counts is dropped");
                // A desertion a day after two others is a second (the first of those has dropped out), not a third.
                var spread = LeavePenalty.Add(LeavePenalty.Add(LeavePenalty.Add(null, t0), t0 + 10), t0 + day + 5);
                Check(spread.Count == 2 && LeavePenalty.SecondsLeft(spread, t0 + day + 5) == 0, "the day window slides: " + spread.Count);
                // Kept between runs as text; nonsense is dropped, and so is the far future (a clock set forward).
                string text = LeavePenalty.Encode(leaves);
                var back = LeavePenalty.Decode(text);
                Check(back.SequenceEqual(leaves) && LeavePenalty.Encode(back) == text, "round trip: " + text);
                Check(LeavePenalty.Decode(null).Count == 0 && LeavePenalty.Decode("").Count == 0 && LeavePenalty.Decode("x,-5,1e9,,7").SequenceEqual(new double[] { 7 }), "unreadable entries");
                Check(LeavePenalty.Decode(string.Join(",", Enumerable.Range(1, 40))).Count == LeavePenalty.Kept, "no more than it keeps");
                Check(LeavePenalty.Count(new double[] { t0 + 500 }, t0) == 0 && LeavePenalty.Add(new double[] { t0 + 500 }, t0).Count == 1, "an entry dated after now does not count and is dropped");
                var many = new List<double>();
                for (int i = 0; i < 30; i++) many = LeavePenalty.Add(many, t0 + i);
                Check(many.Count == LeavePenalty.Kept && many[many.Count - 1] == t0 + 29, "the newest are kept");
                Check(LeavePenalty.Clock(600) == "10:00" && LeavePenalty.Clock(59.2) == "1:00" && LeavePenalty.Clock(3600) == "1:00:00" && LeavePenalty.Clock(-3) == "0:00" && LeavePenalty.Clock(3725) == "1:02:05",
                      "the clock: " + LeavePenalty.Clock(600) + " " + LeavePenalty.Clock(59.2) + " " + LeavePenalty.Clock(3725)); });
            Test("War room turret volleys: a turret every 1.5 seconds (R679), never the one before, every turret as often, the same on every PC", () => {
                Check(TurretVolleys.Period == 1.5 && TurretVolleys.Volley(0) == 0 && TurretVolleys.Volley(1.499) == 0 && TurretVolleys.Volley(1.5) == 1
                      && TurretVolleys.Volley(-.001) == -1 && TurretVolleys.Start(7) == 10.5, "a volley every 1.5 seconds of the clock");
                // six: the war room's battery since R679
                foreach (int turrets in new[] { 3, 4, 5, 6, 8 })
                    foreach (int seed in new[] { 1, 2, 77, -5, 20261112, int.MaxValue })
                    {
                        var count = new int[turrets];
                        // Across zero and far along the clock (a shared clock may count from anywhere), through many blocks.
                        foreach (long from in new long[] { -400, 0, 1L << 33 })
                        {
                            int before = TurretVolleys.Turret(seed, from - 1, turrets);
                            for (long n = from; n < from + 4000; n++)
                            {
                                int t = TurretVolleys.Turret(seed, n, turrets);
                                Check(t >= 0 && t < turrets, "one of the turrets: " + t);
                                Check(t != before, "the same turret twice running at volley " + n + ", seed " + seed + ", " + turrets + " turrets");
                                Check(t == TurretVolleys.Turret(seed, n, turrets), "the same answer whenever it is asked");
                                count[t]++;
                                before = t;
                            }
                        }
                        // 12,000 volleys: each turret near its share (a quarter each of four: 2,700 .. 3,300).
                        foreach (int c in count)
                            Check(c > 12000 / turrets * .9 && c < 12000 / turrets * 1.1, "an even share, seed " + seed + ": " + string.Join(" ", count));
                    }
                // What comes after a turret is any of the other three, not a fixed order.
                var follows = new int[4, 4];
                for (long n = 1; n < 6000; n++) follows[TurretVolleys.Turret(9, n - 1, 4), TurretVolleys.Turret(9, n, 4)]++;
                for (int a = 0; a < 4; a++)
                    for (int b = 0; b < 4; b++)
                        Check(a == b ? follows[a, b] == 0 : follows[a, b] > 350 && follows[a, b] < 650, "after turret " + a + " comes " + b + ": " + follows[a, b]);
                // Another round, another order.
                int same = 0;
                for (long n = 0; n < 400; n++) if (TurretVolleys.Turret(11, n, 4) == TurretVolleys.Turret(12, n, 4)) same++;
                Check(same > 60 && same < 140, "two seeds agree only by chance: " + same + " of 400");
                // Two turrets take turns, one fires every time.
                for (long n = -20; n < 20; n++)
                    Check(TurretVolleys.Turret(3, n, 2) != TurretVolleys.Turret(3, n + 1, 2) && TurretVolleys.Turret(3, n, 1) == 0, "two take turns"); });
            Test("R682 Pawn Rush standings: a rank from the section and how far through it, level racers share it, the list keeps this PC's own racer, the track's segments", () => {
                // Six racers: two in the fourth section's mini-game (their team's progress 0.45), one there for the other
                // team (0.2), three in the third section by distance.
                var progress = new[] { PawnRushStandings.Progress(3, .45), PawnRushStandings.Progress(3, .45), PawnRushStandings.Progress(3, .2),
                                       PawnRushStandings.Progress(2, .78), PawnRushStandings.Progress(2, .62), PawnRushStandings.Progress(2, .3) };
                var ranks = new int[6]; var order = new int[6];
                PawnRushStandings.Ranks(progress, 6, ranks);
                Check(ranks[0] == 1 && ranks[1] == 1 && ranks[2] == 3 && ranks[3] == 4 && ranks[4] == 5 && ranks[5] == 6, "ranks: " + string.Join(" ", ranks));
                PawnRushStandings.Order(ranks, 6, order);
                Check(string.Join(" ", order) == "0 1 2 3 4 5", "level racers keep the roster's order: " + string.Join(" ", order));
                // Given in another order, the same ranks; a later section beats any place in an earlier one.
                var mixed = new[] { progress[5], progress[2], progress[0], progress[4], progress[1], progress[3] };
                PawnRushStandings.Ranks(mixed, 6, ranks);
                PawnRushStandings.Order(ranks, 6, order);
                Check(string.Join(" ", ranks) == "6 3 1 5 1 4" && string.Join(" ", order) == "2 4 1 5 3 0", "mixed: " + string.Join(" ", ranks) + " / " + string.Join(" ", order));
                Check(PawnRushStandings.Progress(3, 0) > PawnRushStandings.Progress(2, 1) - 1e-9 && PawnRushStandings.Progress(3, .01) > PawnRushStandings.Progress(2, 5), "a later section is ahead");
                Check(PawnRushStandings.Progress(-1, .5) == .5 && PawnRushStandings.Progress(2, double.NaN) == 2 && PawnRushStandings.Progress(2, -3) == 2, "clamped");
                // The list: its first rows; this PC's own racer takes the last line when it is further down.
                var twelve = new int[12]; var shown = new int[6];
                for (int i = 0; i < 12; i++) twelve[i] = i;
                Check(PawnRushStandings.ListRows(twelve, 12, 3, 6, shown) == 6 && string.Join(" ", shown) == "0 1 2 3 4 5", "own racer in the first six");
                Check(PawnRushStandings.ListRows(twelve, 12, 9, 6, shown) == 6 && string.Join(" ", shown) == "0 1 2 3 4 9", "own racer further down: " + string.Join(" ", shown));
                Check(PawnRushStandings.ListRows(twelve, 4, 3, 6, shown) == 4 && shown[3] == 3, "fewer racers than lines");
                Check(PawnRushStandings.ListRows(twelve, 12, -1, 6, shown) == 6 && shown[5] == 5, "no own racer (a watcher)");
                // The track: a mini-game a fixed share, another section by the root of its length, with gaps, filling 0..1.
                Check(PawnRushStandings.Weight(true, 36) == 1.1 && PawnRushStandings.Weight(true, 900) == 1.1, "a mini-game's share is fixed");
                Check(Math.Abs(PawnRushStandings.Weight(false, 60) - 1) < 1e-9 && PawnRushStandings.Weight(false, 259) == 2 && PawnRushStandings.Weight(false, 20) == .7
                      && PawnRushStandings.Weight(false, 0) == 1, "by the root of the length, 0.7 to 2");
                var weights = new[] { 2, 1.1, 2, 1.1, .7, 1.1, .96 };
                var start = new double[7]; var width = new double[7];
                PawnRushStandings.Layout(weights, 7, .007, start, width);
                Check(start[0] == 0 && Math.Abs(start[6] + width[6] - 1) < 1e-9, "from 0 to 1");
                for (int i = 1; i < 7; i++) Check(Math.Abs(start[i] - (start[i - 1] + width[i - 1] + .007)) < 1e-9, "a gap between neighbours");
                Check(Math.Abs(width[0] / width[1] - 2 / 1.1) < 1e-9 && Math.Abs(width[0] - width[2]) < 1e-12, "shared by weight");
                Check(Math.Abs(PawnRushStandings.OnTrack(start, width, 7, 2, .5) - (start[2] + width[2] * .5)) < 1e-12
                      && PawnRushStandings.OnTrack(start, width, 7, 9, 2) == start[6] + width[6] && PawnRushStandings.OnTrack(start, width, 7, -1, -1) == 0, "a dot's place, clamped"); });
            Test("R624 sword pick on the entrance screen: the earlier pick keeps a piece, the close draws the rest, the same on every PC", () => {
                // The member data's text, both ways; a broken or unpickable one is no pick.
                PieceKind kind; double at;
                Check(SwordPickDraft.Decode(SwordPickDraft.Encode(PieceKind.Queen, 1794508000.125), out kind, out at) && kind == PieceKind.Queen && at == 1794508000.125, "the pick's text round trip");
                foreach (var bad in new[] { "", "x", "1,", ",5", "0,10", "9,10", "2,abc", "2,NaN" })
                    Check(!SwordPickDraft.Decode(bad, out kind, out at) && kind == PieceKind.Pawn, "not a pick: '" + bad + "'");
                const double begun = 1000;
                // Two teammates on the queen: the earlier keeps it; the same moment: the lower id. The other side may take it too.
                var picks = new List<SwordPickDraft.Entry> { Pick(1, 0, PieceKind.Queen, begun + 5.2), Pick(2, 0, PieceKind.Queen, begun + 5.1),
                                                             Pick(3, 1, PieceKind.Queen, begun + 9), Pick(4, 0, PieceKind.Rook, begun + 6), Pick(5, 0, PieceKind.Pawn, 0) };
                var held = SwordPickDraft.Resolve(picks, begun);
                Check(held[2] == PieceKind.Queen && !held.ContainsKey(1) && held[3] == PieceKind.Queen && held[4] == PieceKind.Rook && !held.ContainsKey(5), "earlier keeps it");
                picks[0] = Pick(1, 0, PieceKind.Queen, begun + 5.1);
                held = SwordPickDraft.Resolve(picks, begun);
                Check(held[1] == PieceKind.Queen && !held.ContainsKey(2), "a tie goes to the lower id");
                // A pick left over from an earlier round in the same room does not count, nor a bot's.
                held = SwordPickDraft.Resolve(new List<SwordPickDraft.Entry> { Pick(1, 0, PieceKind.King, begun - 30), Pick(2, 0, PieceKind.King, begun + 1, true) }, begun);
                Check(held.Count == 0, "stale or bot picks count for nothing");
                // Every human holds a piece: the picks close early; the stages from the host's start.
                var all = new List<SwordPickDraft.Entry> { Pick(1, 0, PieceKind.King, begun + 4), Pick(2, 1, PieceKind.Rook, begun + 4), Pick(9, 0, PieceKind.Pawn, 0, true) };
                Check(SwordPickDraft.AllPicked(all, begun) && !SwordPickDraft.AllPicked(picks, begun), "all picked counts humans only");
                Check(SwordPickDraft.StageAt(0, false) == SwordPickDraft.Stage.Found && SwordPickDraft.StageAt(4.99, true) == SwordPickDraft.Stage.Found
                      && SwordPickDraft.StageAt(5, false) == SwordPickDraft.Stage.Picking && SwordPickDraft.StageAt(19.9, false) == SwordPickDraft.Stage.Picking
                      && SwordPickDraft.StageAt(5, true) == SwordPickDraft.Stage.Closed && SwordPickDraft.StageAt(20, false) == SwordPickDraft.Stage.Closed, "found 5 s, cards 15 s");
                Check(SwordPickDraft.Left(0) == 15 && SwordPickDraft.Left(12) == 8 && SwordPickDraft.Left(30) == 0, "seconds left on the cards");
                // The close: picks kept, everyone else one of their side's pieces left, the same draw for the same room.
                foreach (int seed in new[] { SwordPickDraft.Seed(109775240000000001UL), SwordPickDraft.Seed(2), 7 })
                    for (int size = 1; size <= 6; size++)
                    {
                        var room = new List<SwordPickDraft.Entry>();
                        for (int i = 0; i < size; i++)
                        {
                            room.Add(Pick((ulong)(10 + i), 0, i == 0 ? PieceKind.Knight : PieceKind.Pawn, i == 0 ? begun + 3 : 0));
                            room.Add(Pick((ulong)(20 + i), 1, PieceKind.Pawn, 0, i % 2 == 1));
                        }
                        var final = SwordPickDraft.Final(room, begun, seed);
                        Check(final.Count == room.Count && final[10] == PieceKind.Knight, "everyone gets a piece, the pick kept");
                        foreach (int team in new[] { 0, 1 })
                        {
                            var pieces = room.Where(e => e.Team == team).Select(e => final[e.Id]).ToList();
                            Check(pieces.All(p => SwordMatchRules.Pickable.Contains(p)), "a pickable piece");
                            Check(pieces.Distinct().Count() == Math.Min(5, pieces.Count), "no piece twice on a side while five go round: " + string.Join(",", pieces));
                        }
                        var again = SwordPickDraft.Final(room.AsEnumerable().Reverse().ToList(), begun, seed);
                        Check(room.All(e => again[e.Id] == final[e.Id]), "the same draw on every PC, whatever order it reads the room in");
                    }
                // The scene's rules take the draw: a sixth player may double a piece up.
                var rules = new SwordMatchRules(5);
                rules.Add(1, 0); rules.Add(2, 0);
                Check(rules.Assign(1, PieceKind.Queen) && rules.Assign(2, PieceKind.Queen) && !rules.Assign(3, PieceKind.King) && !rules.Assign(1, PieceKind.Pawn), "assign within the pick");
                Check(rules.AllPicked && rules.Advance(.02) && rules.Phase == SwordPhase.Countdown, "all assigned: straight to 3, 2, 1");
                Check(!rules.Assign(1, PieceKind.King), "no assigning after the pick");
                Check(SwordSkillNames.Skill(PieceKind.Queen) == "꼬치 베기" && SwordSkillNames.Edge(PieceKind.Knight) == "벼랑 끝 역전", "skill names"); });
            Test("R689 giant chess: the seed's series never repeats a game in a row, the replay is a function of time, the start rides in tenths", () => {
                const int count = 40;
                for (int seed = 1; seed < 300; seed++)
                {
                    int previous = -1;
                    for (int turn = 0; turn < 12; turn++)
                    {
                        int game = GiantChessReplay.Game(seed, turn, count);
                        Check(game >= 0 && game < count, "a game of the library");
                        Check(game != previous, "never the same game twice in a row, seed " + seed);
                        Check(game == GiantChessReplay.Game(seed, turn, count), "the same seed, the same series");
                        previous = game;
                    }
                }
                Check(GiantChessReplay.Game(5, 3, 1) == 0 && GiantChessReplay.Game(5, 0, 0) == -1, "one game repeats; none is none");
                var seen = new HashSet<int>();
                for (int seed = 1; seed < 200; seed++) seen.Add(GiantChessReplay.Game(seed, 0, count));
                Check(seen.Count > 30, "first games spread over the library: " + seen.Count);

                // Plies 3 and 2 for two games; rest 2, move 3, warn 5, strike .5, end 10: a move is 10.5 replay seconds.
                var timing = new GiantChessReplay.Timing(2, 3, 5, .5, 10);
                int seed2 = 7, first = GiantChessReplay.Game(seed2, 0, count), second = GiantChessReplay.Game(seed2, 1, count);
                Func<int, int> plies = g => g == first ? 3 : 2;
                Check(Math.Abs(timing.Ply - 10.5) < 1e-9 && Math.Abs(timing.Game(3) - 41.5) < 1e-9, "a move, a game");
                var s = GiantChessReplay.Locate(-1, seed2, count, plies, timing);
                Check(s.Cycle == 0 && s.Game == first && s.Ply == 0 && s.Phase == GiantChessReplay.Rest && s.T == 0, "not started: the first game's first rest");
                s = GiantChessReplay.Locate(1, seed2, count, plies, timing);
                Check(s.Ply == 0 && s.Phase == GiantChessReplay.Rest && Math.Abs(s.T - 1) < 1e-9, "resting");
                s = GiantChessReplay.Locate(2.5, seed2, count, plies, timing);
                Check(s.Ply == 0 && s.Phase == GiantChessReplay.Move && Math.Abs(s.T - .5) < 1e-9, "the piece flies");
                s = GiantChessReplay.Locate(10.2, seed2, count, plies, timing);
                Check(s.Ply == 0 && s.Phase == GiantChessReplay.Strike && Math.Abs(s.T - .2) < 1e-9, "the strike");
                s = GiantChessReplay.Locate(10.5 * 2 + 6, seed2, count, plies, timing);
                Check(s.Ply == 2 && s.Phase == GiantChessReplay.Warn && Math.Abs(s.T - 1) < 1e-9, "the third move warns");
                s = GiantChessReplay.Locate(31.5 + 4, seed2, count, plies, timing);
                Check(s.Cycle == 0 && s.Ply == 3 && s.Phase == GiantChessReplay.End && Math.Abs(s.T - 4) < 1e-9, "the game is over: End");
                s = GiantChessReplay.Locate(41.5 + 13, seed2, count, plies, timing);
                Check(s.Cycle == 1 && s.Game == second && s.Ply == 1 && s.Phase == GiantChessReplay.Move && Math.Abs(s.T - .5) < 1e-9, "the next game follows");
                s = GiantChessReplay.Locate(41.5 + 31 + 1, seed2, count, plies, timing);
                Check(s.Cycle == 2 && s.Ply == 0 && s.Phase == GiantChessReplay.Rest, "and the next");
                // Every phase's start, found again from the spot: what the offline N key and the catch-up count on.
                for (double t = 0; t < 200; t += .37)
                {
                    var spot = GiantChessReplay.Locate(t, seed2, count, plies, timing);
                    double start = GiantChessReplay.PhaseStart(spot, seed2, count, plies, timing);
                    Check(Math.Abs(start + spot.T - t) < 1e-6, "phase start + time into it = the time, at " + t);
                    var before = GiantChessReplay.Locate(t - .3, seed2, count, plies, timing);
                    Check(!spot.Before(before), "the replay never goes back, at " + t);
                }
                // The host's start on the wire: tenths after the round's start, 0 = not started; the host keeps the rounded time.
                double origin = 1234.56;
                Check(GiantChessReplay.Encode(double.NaN, origin) == 0 && double.IsNaN(GiantChessReplay.Decode(0, origin)), "not started");
                double start2 = GiantChessReplay.Round(origin + 187.34, origin);
                Check(Math.Abs(start2 - (origin + 187.3)) < 1e-9 && GiantChessReplay.Decode(GiantChessReplay.Encode(start2, origin), origin) == start2, "a tenth, both ways");
                Check(GiantChessReplay.Encode(origin - 5, origin) == 1, "never before the round's start");
                Check(GiantChessReplay.Encode(origin + 1e6, origin) == 65535, "clamped: 109 minutes"); });
            Test("R736 match records: totals, one write a match, a left match replaced by its end, the text both ways", () => {
                string pr = GameModes.KingRush.Key, sf = GameModes.SwordFight.Key;
                // Pawn Rush from a result: second over both teams, one of the winners' heads.
                var result = new MatchResult { WinningTeam = 0, Needed = 2, MatchSeconds = 300 };
                result.Players.Add(new ResultPlayer { Name = "a", Team = 1, FinishSeconds = 200 });
                result.Players.Add(new ResultPlayer { Name = "me", Team = 0, Self = true, Piece = PieceKind.Knight, FinishSeconds = 261.4 });
                result.Players.Add(new ResultPlayer { Name = "b", Team = 0, FinishSeconds = 280 });
                result.Players.Add(new ResultPlayer { Name = "c", Team = 1, MetersLeft = 12 });
                var won = RecordBuild.PawnRush(result);
                Check(won != null && won.Mode == pr && won.Result == RecordResult.Win && won.Piece == PieceKind.Knight, "a win as the knight");
                Check(won.Place == 2 && won.CountsToWin && won.Ours == 2 && won.Theirs == 2, "second, counted, 2 a side");
                Check(RecordText.Headline(won) == "2위 · 4:21" && RecordText.Sub(won) == "", "its lines, place and time only (R804): " + RecordText.Headline(won));
                result.Players[1].FinishSeconds = -1; result.Players[1].MetersLeft = 41.4f; result.WinningTeam = 1;
                var lost = RecordBuild.PawnRush(result);
                Check(lost.Result == RecordResult.Loss && lost.Place == 0 && RecordText.Headline(lost) == "도착 못 함" && RecordText.Sub(lost) == "", "a loss off the platform, no distance (R741)");
                result.Players[1].Self = false;
                Check(RecordBuild.PawnRush(result) == null, "a spectator has no line");
                // Sword Fight: the black side's score first for a black player; how it ended.
                var duel = RecordBuild.SwordFight(1, 7, 10, 1, 180, 240, PieceKind.Rook, 3, 3, 4, 1);
                Check(duel.Result == RecordResult.Win && duel.ScoreOurs == 10 && duel.ScoreTheirs == 7 && duel.End == SwordEnd.Target, "black won 10 : 7");
                Check(RecordBuild.SwordFight(0, 8, 9, 1, 240, 240, PieceKind.Queen, 6, 6, 1, 2).End == SwordEnd.TimeUp, "the clock ran out");
                Check(RecordBuild.SwordFight(0, 5, 5, -1, 300, 240, PieceKind.Queen, 6, 6, 1, 2).Result == RecordResult.Draw, "a draw");
                Check(RecordText.Headline(RecordBuild.SwordFight(0, 8, 9, 1, 240, 240, PieceKind.Queen, 6, 6, 1, 2)) == "8 : 9 · 시간 종료", "the time-up line");
                Check(RecordText.Sub(duel) == "내가 떨어뜨림 4 · 떨어짐 1", "falls caused and taken");
                // The book.
                var book = new RecordBook();
                won.Match = 11; won.FinishSeconds = 261.4; won.When = 1000;
                duel.Match = 12;
                var left = RecordBuild.Left(pr, PieceKind.Pawn, 6, 6); left.Match = 13;
                Check(book.Add(won) && book.Add(duel) && book.Add(left), "three matches");
                Check(!book.Add(won), "the same match is not written twice");
                Check(book.Recent.Count == 3 && book.Recent[0] == left && book.Recent[2] == won, "newest first");
                var all = book.All;
                Check(all.Games == 3 && all.Wins == 2 && all.Left == 1 && all.AllLosses == 1 && RecordText.Rate(all.Wins, all.Games) == "67%", "2 of 3");
                Check(book.Mode(pr).Games == 2 && book.Mode(pr).Firsts == 0 && Math.Abs(book.Mode(pr).BestFinish - 261.4) < 1e-9 && book.Mode(pr).NotFinished == 0, "Pawn Rush totals");
                Check(book.Mode(sf).Knockouts == 4 && book.Mode(sf).Falls == 1 && book.Mode(sf).BestKnockouts == 4, "Sword Fight totals");
                Check(book.PieceGames[(int)PieceKind.Knight] == 1 && book.PieceWins[(int)PieceKind.Knight] == 1 && book.PieceGames[(int)PieceKind.Pawn] == 1 && book.PieceWins[(int)PieceKind.Pawn] == 0, "by piece");
                Check(RecordText.Headline(left) == "" && RecordText.Sub(left) == "" && RecordText.Badge(left.Result) == "탈주", "the left line: the 탈주 badge, no words (R804)");
                // Back into the left match and its end seen: the end takes the "나감"'s place and its count.
                var back = RecordBuild.PawnRush(new MatchResult { WinningTeam = 0, Needed = 1, Players = { new ResultPlayer { Team = 0, Self = true, Piece = PieceKind.Queen, FinishSeconds = 238 } } });
                back.Match = 13;
                Check(book.Add(back) && book.Recent.Count == 3 && book.Recent[0] == back, "the end replaced the left match");
                all = book.All;
                Check(all.Games == 3 && all.Wins == 3 && all.Left == 0 && book.Mode(pr).Firsts == 1 && Math.Abs(book.Mode(pr).BestFinish - 238) < 1e-9, "and its count");
                Check(book.PieceGames[(int)PieceKind.Pawn] == 0 && book.PieceGames[(int)PieceKind.Queen] == 1, "the left match's piece taken back");
                var leftAgain = RecordBuild.Left(pr, PieceKind.Pawn, 6, 6); leftAgain.Match = 13;
                Check(!book.Add(leftAgain), "a left match never replaces an end");
                // The text both ways, and what does not read.
                var copy = RecordBook.Decode(book.Encode());
                Check(copy.Encode() == book.Encode(), "the text both ways");
                Check(copy.Recent.Count == 3 && copy.Recent[0].Match == 13 && copy.Recent[0].Piece == PieceKind.Queen && copy.All.Wins == 3, "the same book");
                Check(RecordBook.Decode("").Recent.Count == 0 && RecordBook.Decode("CFR0\nR|1").All.Games == 0, "nothing, another version");
                Check(RecordBook.Decode(book.Encode().Replace("R|12|", "R|x|")).Recent.Count == 2, "a line that does not read is skipped");
                Check(!book.Add(new MatchRecord { Mode = "a|b" }) && !book.Add(new MatchRecord()), "no mode, no record");
                // Only the last Kept stay in the list; the totals keep every match.
                for (int i = 0; i < RecordBook.Kept + 5; i++) book.Add(new MatchRecord { Match = (ulong)(100 + i), Mode = sf, Result = RecordResult.Loss });
                Check(book.Recent.Count == RecordBook.Kept && book.All.Games == 3 + RecordBook.Kept + 5, "50 kept, all counted");
                // When.
                var offset = TimeSpan.FromHours(9);
                var now = new DateTime(2026, 11, 21, 22, 0, 0);
                double at = new DateTimeOffset(2026, 11, 21, 21, 40, 0, offset).ToUnixTimeSeconds();
                Check(RecordText.When(at, now, offset) == "오늘 21:40" && RecordText.When(at - 86400, now, offset) == "어제 21:40" &&
                      RecordText.When(at - 3 * 86400, now, offset) == "11-18 21:40" && RecordText.When(0, now, offset) == "", "today, yesterday, a date");
                Check(RecordText.Rate(0, 0) == "—" && RecordText.Rate(1, 2) == "50%" && RecordText.Rate(32, 62) == "52%", "rates"); });
            Test("R742 match detail: sections as entered, falls in each, promotions, the line-up from the result, kept with its record", () => {
                var d = new MatchDetail();
                d.Enter("왕실 정원", 0); d.Fall(); d.Checkpoints += 3;
                d.Enter("왕실 정원", 10);   // the same section again: no new line
                d.Enter("도개교", 68); d.Promote(PieceKind.Knight, 112);
                d.Enter("대계단 홀", 140); d.Fall(); d.Fall(); d.Skills = 7; d.Dives = 12; d.Grabs = 3;
                Check(d.Legs.Count == 3 && d.Legs[0].Falls == 1 && d.Legs[2].Falls == 2 && d.Falls == 3, "three sections, falls where they happened");
                Check(d.Promotions.Count == 1 && d.Promotions[0].Leg == "도개교" && d.Promotions[0].Piece == PieceKind.Knight, "promoted in the drawbridge");
                Check(d.LegEnd(0, 261) == 68 && d.LegEnd(2, 261) == 261, "a section's end is the next one's start");
                var result = new MatchResult { WinningTeam = 0, Needed = 2, MatchSeconds = 298 };
                result.Players.Add(new ResultPlayer { Name = "체크메이트", Team = 0, Piece = PieceKind.Queen, FinishSeconds = 242 });
                result.Players.Add(new ResultPlayer { Name = "나", Team = 0, Self = true, Piece = PieceKind.Knight, FinishSeconds = 261 });
                result.Players.Add(new ResultPlayer { Name = "룩마스터", Team = 1, Piece = PieceKind.Rook, FinishSeconds = 290 });
                result.Players.Add(new ResultPlayer { Name = "폰스타", Team = 1, Piece = PieceKind.Pawn });
                var r = RecordBuild.PawnRush(result, d);
                Check(r.Detail == d && d.Duration == 298 && d.Clincher == "나", "the result's end and who decided it");
                Check(d.Players.Count == 4 && d.Players[0].Name == "체크메이트" && d.Players[1].Self && d.Players[1].Place == 2 &&
                      !d.Players[2].Ours && d.Players[2].Place == 3 && d.Players[3].Place == 0 && d.Players[3].Seconds < 0, "ours first, by crossing; a non-finisher");
                // Sword Fight: the falls of the match.
                var s = new MatchDetail { SwordF = 6, SwordE = 1 };
                s.Score(new DetailFall { At = 38, Ours = true, ByMe = true, Victim = "룩마스터", Credit = "나", Cause = "칼" });
                s.Score(new DetailFall { At = 107, Ours = false, OfMe = true, Victim = "나", Credit = "비숍\t킹", Cause = "포크 강하" });
                var sw = RecordBuild.SwordFight(0, 10, 6, 0, 192, 240, PieceKind.Knight, 4, 4, 4, 1, s);
                Check(sw.Detail == s && s.Duration == 192 && s.Score(true) == 1 && s.Score(false) == 1 && s.Feed[1].Credit == "비숍 킹", "the feed, a tab in a name cleaned");
                // Both ways, alone and inside the book.
                var back = MatchDetail.Decode(d.Encode());
                Check(back != null && back.Encode() == d.Encode(), "the detail's text both ways");
                Check(MatchDetail.Unpack(s.Pack()).Encode() == s.Encode() && MatchDetail.Unpack("not base64!") == null && MatchDetail.Decode("D0\nT\t1\t") == null, "packed, and what does not read");
                var book = new RecordBook();
                r.Match = 5; sw.Match = 6;
                book.Add(r); book.Add(sw);
                book.Add(new MatchRecord { Match = 7, Mode = GameModes.KingRush.Key, Result = RecordResult.Loss });   // no detail
                var copy = RecordBook.Decode(book.Encode());
                Check(copy.Encode() == book.Encode() && copy.Recent[2].Detail.Legs.Count == 3 && copy.Recent[1].Detail.Feed.Count == 2 && copy.Recent[0].Detail == null, "kept in the book");
                Check(RecordBook.Decode(book.Encode().Replace("|" + r.Detail.Pack(), "")).Recent.Count == 3, "a line from before R742 (no detail field) still reads"); });
            // R743: the 순위 tab's rules (Core Ranking).
            Test("R743 ranking: the score sorts rate then matches, a line's details both ways and checked, this player's line from the book's ranked matches", () => {
                Check(RankRules.Permille(32, 62) == 516 && RankText.Rate(32, 62) == "51.6" && RankText.Rate(0, 0) == "—", "51.6%");
                Check(RankRules.Score(30, 18) > RankRules.Score(20, 12) && RankRules.Score(84, 60) > RankRules.Score(125, 85), "an equal rate puts more matches first; a higher rate first");
                Check(RankRules.Score(100000, 100000) == 1000 * 100000 + 99999, "the cap stays inside an int");
                Check(!RankRules.Ranked(19) && RankRules.Ranked(20), "from 20 matches (R745: back from R744's 10)");
                int today = RankRules.Day(1795200000);
                Check(!RankRules.Resting(today - 29, today) && RankRules.Resting(today - 30, today) && !RankRules.Resting(0, today), "30 days rest; an unknown day never rests");
                Check(RankText.Last(today, today) == "오늘" && RankText.Last(today - 1, today) == "어제" && RankText.Last(today - 3, today) == "3일 전" &&
                      RankText.Last(today - 35, today) == "쉬는 중 · 35일 전" && RankText.Last(0, today) == "", "the last match");
                Check(RankText.Top(128, 712) == "상위 18%" && RankText.Top(1, 712) == "상위 1%" && RankText.Top(0, 712) == "", "the top share");
                Check(RankText.Games(62, 32) == "62판 · 32승" && RankText.Progress(6, 20) == "6/20판", "matches and wins, matches so far");
                // A line's details (R745, version 2: the ranked matches of the board's mode).
                var d = RankDetails.Pack(new RankEntry { Games = 62, Wins = 32, LastDay = today - 2, Piece = PieceKind.Knight }, "나이트메어");
                var e = RankDetails.Read(7, 128, RankRules.Score(62, 32), d, d.Length);
                Check(e != null && e.Id == 7 && e.Rank == 128 && e.Games == 62 && e.Wins == 32 && e.LastDay == today - 2 &&
                      e.Piece == PieceKind.Knight && e.Name == "나이트메어" && !e.Waiting, "the details both ways");
                Check(RankDetails.Pack(new RankEntry { Games = 62, Wins = 32 }, "가나다라마바사아자차카타").Length <= 15, "twelve Korean letters in 15 ints");
                var big = new int[RankRules.MaxDetails]; Array.Copy(d, big, d.Length);
                Check(RankDetails.Read(7, 1, RankRules.Score(62, 32), big, d.Length) != null, "read from Steam's larger buffer");
                Check(RankDetails.Read(7, 1, RankRules.Score(62, 33), d, d.Length) == null, "a score its numbers do not give");
                var few = RankDetails.Pack(new RankEntry { Games = 19, Wins = 19 }, "ab");
                Check(RankDetails.Read(7, 1, RankRules.Score(19, 19), few, few.Length) == null, "under 20 matches");
                var odd = (int[])d.Clone(); odd[0] = 1;
                Check(RankDetails.Read(7, 1, RankRules.Score(62, 32), odd, odd.Length) == null, "a version 1 line (R743: every match counted) no longer reads");
                var broken = (int[])d.Clone(); broken[6] = -1;   // not UTF-8
                var kept = RankDetails.Read(7, 1, RankRules.Score(62, 32), broken, broken.Length);
                Check(kept != null && kept.Name == "" && kept.Games == 62, "a broken name drops the name, not the line");
                // This player's line from the book: only the ranked matches count (R745), nothing below 20 of them, the
                // newest ranked match's day, the piece played most.
                var book = new RecordBook();
                string pr = GameModes.KingRush.Key, sf = GameModes.SwordFight.Key;
                double t0 = 1795200000, last = t0 + 86400 * 3;
                for (int i = 0; i < 30; i++)
                    book.Add(new MatchRecord { Match = (ulong)(100 + i), Mode = pr, Result = i % 2 == 0 ? RecordResult.Win : RecordResult.Loss,
                                               Piece = i < 20 ? PieceKind.Rook : PieceKind.Knight, When = t0 + i * 60, Ranked = i < 19 });
                Check(book.Mode(pr).Games == 30 && book.Mode(pr).RankedGames == 19 && book.Mode(pr).RankedWins == 10 && book.Mode(pr).Wins == 15, "30 matches, 19 of them ranked");
                Check(RankUpload.From(book, RankBoard.PawnRush) == null, "19 ranked matches: not yet, however many the others");
                var short1 = RankCount.Of(book, RankBoard.PawnRush);
                Check(!short1.Ranked && short1.Have == 19 && short1.Need == 20 && short1.ToGo == 1 &&
                      RankText.Need(short1) == "순위 판 1판을 더 하면 순위에 오릅니다", "one to go");
                book.Add(new MatchRecord { Match = 200, Mode = pr, Result = RecordResult.Left, Piece = PieceKind.Rook, When = last, Ranked = true });
                var line = RankUpload.From(book, RankBoard.PawnRush);
                Check(line != null && line.Self && line.Games == 20 && line.Wins == 10 && line.LastDay == RankRules.Day(last) &&
                      line.Piece == PieceKind.Rook, "20 ranked matches with the left one a loss, the newest day, the rook");
                var up = RankDetails.Pack(line, "ab");
                Check(RankDetails.Read(9, 5, line.Score, up, up.Length) != null, "its own line reads");
                // R746 (user 11-21: "폰 러쉬랑 소드파이트 순위를 구분 지어야 해 … 각각 20판씩 하면 그 후 순위에 찍혀야 돼"): a board
                // for each mode and none over both; a mode's own 20 ranked matches put a player on its board.
                Check(RankRules.Boards.Length == 2 && RankUpload.From(book, RankBoard.SwordFight) == null, "two boards; Pawn Rush's 20 put nobody on Sword Fight's");
                for (int i = 0; i < 20; i++)
                    book.Add(new MatchRecord { Match = (ulong)(300 + i), Mode = sf, Result = i < 15 ? RecordResult.Win : i < 18 ? RecordResult.Loss : RecordResult.Draw,
                                               Piece = PieceKind.Queen, When = last + 60 + i, Ranked = true });
                var sword = RankUpload.From(book, RankBoard.SwordFight);
                var rushStill = RankUpload.From(book, RankBoard.PawnRush);
                Check(sword != null && sword.Games == 20 && sword.Wins == 15 && sword.LastDay == RankRules.Day(last + 79) && sword.Piece == PieceKind.Queen &&
                      rushStill.Games == 20 && rushStill.Wins == 10, "Sword Fight's own 20 on its board; Pawn Rush's line as it was");
                var drawn = RankCount.Of(book, RankBoard.SwordFight);
                Check(drawn.Ranked && drawn.ToGo == 0 && drawn.Draws == 2 && drawn.Losses == 3 && RankRules.Permille(drawn.Wins, drawn.Games) == 750, "a draw is not a win (asked 11-21, kept)");
                var none = RankCount.Of(new RecordBook(), RankBoard.SwordFight);
                Check(none.Have == 0 && none.Need == 20 && RankText.Need(none) == "순위 판 20판을 더 하면 순위에 오릅니다", "nothing yet: 20 to go");
                // The text: the ranked counts and marks are kept; an older book reads, with none of its matches ranked.
                string text = book.Encode();
                var copy = RecordBook.Decode(text);
                Check(copy.Encode() == text && copy.Mode(pr).RankedGames == 20 && copy.Mode(pr).RankedWins == 10 && copy.Mode(sf).RankedDraws == 2 &&
                      copy.Mode(pr).RankedLast == last && copy.Mode(pr).Last == last && copy.All.Last == last + 79, "the ranked counts and the last times are kept");
                Check(copy.Recent.Count == RecordBook.Kept && copy.Recent[0].Ranked && copy.Recent.FindAll(r => r.Ranked).Count == 39, "and each record's mark");
                var before745 = RecordBook.Decode(CutColumns(text, 14, 18));
                Check(before745.Mode(pr).Games == 31 && before745.Mode(pr).Last == last && before745.Mode(pr).RankedGames == 0 && !before745.Recent.Exists(r => r.Ranked) &&
                      RankUpload.From(before745, RankBoard.PawnRush) == null, "a book from before R745 reads, and none of its matches is ranked");
                var before743 = RecordBook.Decode(CutColumns(text, 13, 17));
                Check(before743.Mode(pr).Games == 31 && before743.Mode(pr).Last == 0 && before743.Recent.Count == RecordBook.Kept, "a totals line from before R743 reads");
                var wrong = RecordBook.Decode(text.Replace("M|" + pr + "|31|", "M|" + pr + "|5|"));
                Check(wrong.Mode(pr).Games == 5 && wrong.Mode(pr).RankedGames == 0, "more ranked matches than matches count as none");
                Check(RankRules.BoardName(RankBoard.SwordFight) == "ChessFight_WinRate_SwordFight_v2" && RankRules.BoardName(RankBoard.PawnRush) == "ChessFight_WinRate_PawnRush_v2" && RankRules.ProgressBoard == "ChessFight_Progress" &&
                      RankRules.ModeKey(RankBoard.SwordFight) == sf && RankRules.ModeKey(RankBoard.PawnRush) == pr && RankRules.Title(RankBoard.SwordFight) == "소드 파이트", "the boards' names"); });
            // R745 (user 11-21, the 순위 tab's limits that code alone mends).
            Test("R745 ranked matches: a room matchmaking made, people only, two a side; a match held as 나감 from its start; Steam's count back into a smaller book", () => {
                // Which matches count, by what the room wrote at its start.
                string two = Starters.Encode(new[] { StartSeat(1, 0, 0), StartSeat(2, 0, 1), StartSeat(3, 1, 0), StartSeat(4, 1, 1) });
                Check(RankRules.MinSide == 2 && RankRules.RankedMatch(true, "2,2", two), "2 v 2 of people from matchmaking counts");
                Check(!RankRules.RankedMatch(false, "2,2", two), "a room a player made does not");
                Check(!RankRules.RankedMatch(true, "3,3", two) && !RankRules.RankedMatch(true, "3,2", two), "nor a match with a bot in a seat");
                string one = Starters.Encode(new[] { StartSeat(1, 0, 0), StartSeat(3, 1, 0) });
                Check(!RankRules.RankedMatch(true, "1,1", one), "nor 1 v 1");
                string lone = Starters.Encode(new[] { StartSeat(1, 0, 0), StartSeat(2, 0, 1), StartSeat(5, 0, 2), StartSeat(3, 1, 0) });
                Check(!RankRules.RankedMatch(true, "3,1", lone), "nor 3 v 1");
                Check(!RankRules.RankedMatch(true, "", two) && !RankRules.RankedMatch(true, "2,2", "") && !RankRules.RankedMatch(true, "x", two), "nor a room that does not say");
                var six = new List<Starters.Seat>();
                for (int k = 0; k < 6; k++) { six.Add(StartSeat((ulong)(10 + k), 0, k)); six.Add(StartSeat((ulong)(20 + k), 1, k)); }
                Check(RankRules.RankedMatch(true, "6,6", Starters.Encode(six)), "6 v 6 counts");
                // A match is held as "나감" from its start; its end takes that place.
                var book = new RecordBook();
                string pr = GameModes.KingRush.Key, sf = GameModes.SwordFight.Key;
                var held = RecordBuild.Left(pr, PieceKind.Pawn, 0, 0); held.Match = 50; held.Ranked = true; held.When = 1000;
                Check(book.Hold(held) && book.Recent.Count == 1 && book.Mode(pr).Left == 1 && book.Mode(pr).RankedGames == 1 && book.Mode(pr).RankedWins == 0,
                      "held from the start: a ranked loss unless the end says otherwise");
                Check(RecordBook.Decode(book.Encode()).Mode(pr).Left == 1 && RecordBook.Decode(book.Encode()).Recent[0].Result == RecordResult.Left, "and in the text a killed game leaves behind");
                var later = RecordBuild.Left(pr, PieceKind.Knight, 6, 6); later.Match = 50; later.Ranked = true; later.When = 1100;
                Check(book.Hold(later) && book.Recent.Count == 1 && book.Recent[0].Piece == PieceKind.Knight && book.Recent[0].Ours == 6 && book.Mode(pr).Games == 1 &&
                      book.Mode(pr).RankedGames == 1 && book.PieceGames[(int)PieceKind.Pawn] == 0 && book.PieceGames[(int)PieceKind.Knight] == 1,
                      "held again with the piece and the sides as they are now: still one match");
                var end = new MatchRecord { Match = 50, Mode = pr, Result = RecordResult.Win, Piece = PieceKind.Queen, Place = 1, FinishSeconds = 200, Ranked = true, When = 1200 };
                Check(book.Add(end) && book.Recent.Count == 1 && book.Mode(pr).Left == 0 && book.Mode(pr).Wins == 1 && book.Mode(pr).RankedGames == 1 && book.Mode(pr).RankedWins == 1,
                      "the end takes the held 나감's place");
                Check(!book.Hold(later) && book.Mode(pr).Wins == 1 && book.Recent[0] == end, "a match whose end is written is not held again");
                var other = RecordBuild.Left(pr, PieceKind.Pawn, 2, 2); other.Match = 51; other.When = 1300;
                Check(book.Hold(other) && book.Recent[0] == other && book.Mode(pr).Games == 2 && book.Mode(pr).RankedGames == 1, "a match that does not count is held too, for no board");
                Check(!book.Hold(new MatchRecord { Match = 52, Mode = pr, Result = RecordResult.Win }) && !book.Hold(RecordBuild.Left(pr, PieceKind.Pawn, 1, 1)) && !book.Hold(null),
                      "only the 나감 of a match is held");
                // The whole count as Steam keeps it (the progress board), both ways.
                var big = new RecordBook();
                double t0 = 1795200000;
                for (int i = 0; i < 30; i++)
                {
                    bool win = i % 3 != 0;
                    big.Add(new MatchRecord { Match = (ulong)(100 + i), Mode = pr, Result = win ? RecordResult.Win : RecordResult.Loss, Piece = PieceKind.Rook,
                                              Place = win ? 1 : 0, FinishSeconds = win ? 250.5 - i : -1, When = t0 + i * 100, Ranked = i < 24 });
                }
                for (int i = 0; i < 12; i++)
                    big.Add(new MatchRecord { Match = (ulong)(200 + i), Mode = sf, Result = i < 6 ? RecordResult.Win : i < 10 ? RecordResult.Loss : RecordResult.Draw,
                                              Piece = PieceKind.Queen, Knockouts = 3, Falls = 1, When = t0 + 86400 + i * 100, Ranked = true });
                var mine = RankProgress.From(big);
                var packed = mine.Pack("나이트메어");
                Check(packed.Length <= RankRules.MaxDetails && mine.Score == 42, "it fits Steam's 64 ints; its score is the matches");
                var read = RankProgress.Read(77, mine.Score, packed, packed.Length);
                Check(read != null && read.Id == 77 && read.Name == "나이트메어" && read.Games == 42 && read.Rush.Games == 30 && read.Rush.Wins == 20 && read.Rush.Losses == 10 &&
                      read.Rush.RankedGames == 24 && read.Rush.RankedWins == 16 && read.Rush.Firsts == 20 && read.Rush.NotFinished == 10 && Math.Abs(read.Rush.BestFinish - 221.5) < 0.001,
                      "Pawn Rush's count both ways");
                Check(read.Sword.Games == 12 && read.Sword.Wins == 6 && read.Sword.Draws == 2 && read.Sword.RankedGames == 12 && read.Sword.RankedDraws == 2 &&
                      read.Sword.Knockouts == 36 && read.Sword.Falls == 12 && read.Sword.BestKnockouts == 3, "Sword Fight's");
                Check(read.PieceGames[(int)PieceKind.Rook] == 30 && read.PieceWins[(int)PieceKind.Rook] == 20 && read.PieceGames[(int)PieceKind.Queen] == 12 &&
                      read.RushPiece == PieceKind.Rook && read.SwordPiece == PieceKind.Queen && read.Piece(RankBoard.PawnRush) == PieceKind.Rook, "the pieces");
                Check(RankRules.Day(read.Rush.RankedLast) == RankRules.Day(t0 + 2300) && RankRules.Day(read.Sword.Last) == RankRules.Day(t0 + 86400 + 1100), "the last days");
                Check(RankProgress.Read(77, mine.Score + 1, packed, packed.Length) == null, "a score that is not its matches");
                var more = (int[])packed.Clone(); more[2]++;
                Check(RankProgress.Read(77, mine.Score, more, more.Length) == null, "results that do not add up to the matches");
                var overRanked = (int[])packed.Clone(); overRanked[6] = 31;
                Check(RankProgress.Read(77, mine.Score, overRanked, overRanked.Length) == null, "more ranked matches than matches");
                var otherVersion = (int[])packed.Clone(); otherVersion[0] = 9;
                Check(RankProgress.Read(77, mine.Score, otherVersion, otherVersion.Length) == null && RankProgress.Read(77, mine.Score, packed, 10) == null, "another version, a short line");
                // A new PC, a reinstall: the empty book takes Steam's count (the list of recent matches cannot come back).
                var fresh = new RecordBook();
                Check(read.RestoreInto(fresh) && fresh.All.Games == 42 && fresh.Mode(pr).Wins == 20 && fresh.Mode(pr).RankedGames == 24 && fresh.Mode(sf).RankedDraws == 2 &&
                      fresh.Recent.Count == 0 && fresh.PieceGames[(int)PieceKind.Rook] == 30, "a new PC gets Steam's count, not the list");
                var again = RankUpload.From(fresh, RankBoard.PawnRush);
                var before = RankUpload.From(big, RankBoard.PawnRush);
                Check(again != null && again.Score == before.Score && again.Games == 24 && again.LastDay == before.LastDay, "and stands on the board as it did");
                Check(RecordBook.Decode(fresh.Encode()).Mode(pr).RankedGames == 24, "kept in the text");
                Check(!read.RestoreInto(fresh), "the same count changes nothing");
                // Never the other way: a book that holds more matches is not written over by Steam's smaller count.
                fresh.Add(new MatchRecord { Match = 900, Mode = pr, Result = RecordResult.Win, Piece = PieceKind.Rook, Place = 2, FinishSeconds = 300, When = t0 + 5 * 86400 });
                Check(!read.RestoreInto(fresh) && fresh.Mode(pr).Games == 31 && fresh.Mode(pr).Wins == 21, "a book with more matches stays");
                // Mode by mode: this PC played more Pawn Rush, Steam kept more Sword Fight.
                var pc = new RecordBook();
                for (int i = 0; i < 35; i++) pc.Add(new MatchRecord { Match = (ulong)(500 + i), Mode = pr, Result = RecordResult.Loss, Piece = PieceKind.Pawn, When = t0 + i });
                for (int i = 0; i < 3; i++) pc.Add(new MatchRecord { Match = (ulong)(600 + i), Mode = sf, Result = RecordResult.Win, Piece = PieceKind.Pawn, When = t0 + 100 + i });
                Check(read.RestoreInto(pc) && pc.Mode(pr).Games == 35 && pc.Mode(pr).Wins == 0 && pc.Mode(sf).Games == 12 && pc.Mode(sf).Wins == 6 && pc.Recent.Count == 38,
                      "each mode from where it has more matches; the list stays this PC's");
                // A friend who is not on a board yet, as the 친구 view shows them.
                var friend = read.Waiting(RankBoard.SwordFight);
                Check(friend.Waiting && friend.Rank == 0 && friend.Have == 12 && friend.Need == 20 && friend.Games == 12 && friend.Wins == 6 && friend.Piece == PieceKind.Queen &&
                      RankText.Progress(friend.Have, friend.Need) == "12/20판", "a friend 12 of Sword Fight's 20 along");
                var swordOnly = read.Waiting(RankBoard.SwordFight);
                Check(swordOnly.Have == 12 && swordOnly.Need == 20 && swordOnly.Piece == PieceKind.Queen && read.Count(RankBoard.PawnRush).Ranked, "12 of Sword Fight's 20; on Pawn Rush's board"); });
            // R1052 (the 12-09 build test: everyone in a room a player made got "탈주"; user "커스텀 판은 탈주로 기록하지 말고
            // 실제 랜덤 매칭이 아니니 따로 분류를 해").
            Test("R1052 a room a player made's matches: never 나감, counted apart from random matchmaking, each round of the room its own, older books read", () => {
                string pr = GameModes.KingRush.Key, sf = GameModes.SwordFight.Key;
                var book = new RecordBook();
                var mm = new MatchRecord { Match = 70, Mode = pr, Result = RecordResult.Win, Piece = PieceKind.Rook, Place = 1, FinishSeconds = 300, Ranked = true, When = 1000 };
                Check(book.Add(mm), "a random matchmaking match");
                // A held 나감 of a room a player made is refused, however it comes; so is its "나감" as an end.
                var held = RecordBuild.Left(pr, PieceKind.Pawn, 5, 5); held.Match = 80; held.Custom = true; held.When = 1100;
                Check(!book.Hold(held) && !book.Add(held) && book.Recent.Count == 1 && book.CustomAll.Games == 0 && book.All.Left == 0, "no 나감 for a room a player made");
                // Its end is written, apart.
                var end = new MatchRecord { Match = 80, Mode = pr, Result = RecordResult.Loss, Piece = PieceKind.Knight, Ours = 5, Theirs = 5, Custom = true, When = 1200 };
                Check(book.Add(end) && book.Recent.Count == 2 && book.CustomMode(pr).Games == 1 && book.CustomMode(pr).Losses == 1 && book.CustomAll.Games == 1,
                      "its end counted among the rooms players made");
                Check(book.All.Games == 1 && book.All.Wins == 1 && book.Mode(pr).Games == 1 && book.Mode(pr).Losses == 0 && RecordText.Rate(book.All.Wins, book.All.Games) == "100%",
                      "and not in random matchmaking's totals or win rate");
                Check(book.PieceGames[(int)PieceKind.Knight] == 0 && book.PieceGames[(int)PieceKind.Rook] == 1, "nor in the 도감's pieces");
                var progress = RankProgress.From(book);
                Check(progress.Games == 1 && progress.Rush.Games == 1 && progress.Rush.Wins == 1 && RankUpload.Favourite(book, pr) == PieceKind.Rook,
                      "nor in Steam's backup or the boards' favourite piece");
                // The same room opened again (R1048, the same lobby id): its next match is a match of its own.
                var next = new MatchRecord { Match = 80, Mode = pr, Result = RecordResult.Win, Piece = PieceKind.Pawn, Custom = true, Round = 1, When = 1300 };
                Check(book.Add(next) && book.CustomMode(pr).Games == 2 && book.CustomMode(pr).Wins == 1 && book.Recent.Count == 3, "the room's next round is another match");
                Check(!book.Add(new MatchRecord { Match = 80, Mode = pr, Result = RecordResult.Win, Custom = true, Round = 1, When = 1400 }) && book.CustomMode(pr).Games == 2,
                      "and the same round is not written twice");
                var sword = new MatchRecord { Match = 81, Mode = sf, Result = RecordResult.Draw, Piece = PieceKind.Queen, Knockouts = 2, Custom = true, Round = 3, When = 1500 };
                Check(book.Add(sword) && book.CustomMode(sf).Draws == 1 && book.CustomMode(sf).Knockouts == 2 && book.CustomAll.Games == 3 && book.Mode(sf).Games == 0,
                      "Sword Fight's apart as well");
                // Through the text and back.
                string text = book.Encode();
                var back = RecordBook.Decode(text);
                Check(back.Recent.Count == 4 && back.Recent.Count(r => r.Custom) == 3 && back.Recent.First(r => r.Match == 81).Round == 3 &&
                      back.CustomMode(pr).Games == 2 && back.CustomMode(sf).Draws == 1 && back.All.Games == 1 && back.PieceGames[(int)PieceKind.Knight] == 0,
                      "the text keeps both and their rounds");
                Check(back.Encode() == text, "and writes the same text again");
                // A book an older build wrote (no C lines, records of 19 fields): every match is random matchmaking's, round 0.
                var older = RecordBook.Decode(string.Join("\n", CutColumns(text, 18, 19).Split('\n').Where(l => !l.StartsWith("C|"))));
                Check(older.Recent.Count == 4 && older.Recent.All(r => !r.Custom && r.Round == 0) && older.CustomAll.Games == 0 && older.All.Games == 1,
                      "an older book: nothing custom, its totals its own");
                // A 나감 of a room a player made in a text (none is written) does not read; one of random matchmaking does.
                string forged = text + "R|90|" + pr + "|2|0|1|1|1600|0|-1|-1|0|0|0|0|0|0||0|1|0\n";
                Check(RecordBook.Decode(forged).Recent.Count == 4, "a custom 나감 in a text is skipped");
                Check(RecordBook.Decode(text + "R|91|" + pr + "|2|0|1|1|1600|0|-1|-1|0|0|0|0|0|0||0|0|0\n").Recent.Count == 5, "a random matchmaking 나감 reads"); });
            // R737: party codes and room numbers - the lobby ID's lower 10 digits, read back however it is typed.
            Test("lobby code: the short number", () => {
                const ulong real = 109775245186061991UL;   // a lobby from the logs: upper half 0x01860000, lower 4268906151
                Check(LobbyCode.Short(real) == 4268906151UL && LobbyCode.Plain(real) == "4268906151", "the lower half, copied plain");
                Check(LobbyCode.Format(real) == "42 6890 6151", "fours from the right");
                Check(LobbyCode.Format(LobbyCode.LobbyHigh | 10235012UL) == "1023 5012" && LobbyCode.Format(LobbyCode.LobbyHigh | 7UL) == "7", "shorter ones");
                Check(LobbyCode.Format(0) == "—" && LobbyCode.Plain(0) == "", "none");
                const ulong odd = 0x0170000000001234UL;   // another upper half: shown and copied whole
                Check(LobbyCode.Plain(odd) == odd.ToString() && LobbyCode.Format(odd).Replace(" ", "") == odd.ToString(), "not a usual lobby");
                ulong id;
                Check(LobbyCode.TryRead("42 6890 6151", out id) && id == real, "as shown");
                Check(LobbyCode.TryRead("4268906151", out id) && id == real && LobbyCode.TryRead("42-6890-6151", out id) && id == real, "copied, dashes");
                Check(LobbyCode.TryRead("10 9775 2451 8606 1991", out id) && id == real && LobbyCode.TryRead("109775245186061991", out id) && id == real, "the old whole number");
                Check(LobbyCode.TryRead(odd.ToString(), out id) && id == odd, "an unusual one whole");
                Check(LobbyCode.TryRead("4294967295", out id) && id == (LobbyCode.LobbyHigh | 0xFFFFFFFFUL), "the largest short one");
                Check(!LobbyCode.TryRead("", out id) && !LobbyCode.TryRead(" · ", out id) && !LobbyCode.TryRead("0", out id), "nothing");
                Check(!LobbyCode.TryRead("4268a906151", out id) && !LobbyCode.TryRead("99999999999999999999999", out id), "letters, too long"); });
            // R747: the string table - Korean is the key, a missing line or cell shows the Korean.
            Test("R868 sword result: the line-up, the best piece and the awards from the ring-out lines; a PC that missed lines shows the scores only", () => {
                var roster = new[] {
                    new SwordResultPlayer { Id = 1, Name = "W1", Team = 0, Piece = PieceKind.Knight, Self = true },
                    new SwordResultPlayer { Id = 2, Name = "W2", Team = 0, Piece = PieceKind.Queen },
                    new SwordResultPlayer { Id = 3, Name = "B1", Team = 1, Piece = PieceKind.Rook },
                    new SwordResultPlayer { Id = 4, Name = "B2", Team = 1, Piece = PieceKind.King } };
                var lines = new List<SwordResultLine> {
                    new SwordResultLine { Victim = 3, Credit = 1, VictimTeam = 1, Cause = SwordCause.Sword, CausePiece = PieceKind.Knight },
                    new SwordResultLine { Victim = 4, Credit = 1, VictimTeam = 1, Cause = SwordCause.Skill, CausePiece = PieceKind.Knight },
                    new SwordResultLine { Victim = 2, Credit = 0, VictimTeam = 0, Cause = SwordCause.Self },
                    new SwordResultLine { Victim = 1, Credit = 3, VictimTeam = 0, Cause = SwordCause.Collapse, CausePiece = PieceKind.Rook },
                    new SwordResultLine { Victim = 3, Credit = 1, VictimTeam = 1, Cause = SwordCause.Sword, CausePiece = PieceKind.Knight } };
                var r = SwordResult.Build(roster, lines, 3, 2, 0);
                var w1 = r.Find(1);
                Check(r.Complete && w1.Knockouts == 3 && w1.Falls == 1 && w1.BestStreak == 2 && w1.MainCause == SwordCause.Sword, "W1: 3 ring-outs, 1 fall, 2 in a row, mostly the sword");
                Check(r.Find(2).SelfFalls == 1 && r.Find(2).Falls == 1 && r.Find(3).Falls == 2 && r.Find(3).WallBreaks == 1, "own falls, falls and wall breaks counted");
                Check(r.Best == 1 && r.Team(0).First().Id == 1 && r.Team(1).First().Id == 3, "W1 is the best piece and leads its team; B1 leads the other");
                Check(r.Awards.Count == 3 && r.Awards[0].Award == SwordAward.FinishingBlow && r.Awards[0].Player == 1 && r.Awards[0].Cause == SwordCause.Sword,
                      "the finishing blow is the last line's credit");
                Check(r.Awards[1].Award == SwordAward.IronWall && r.Awards[1].Player == 1 && r.Awards[1].Count == 1, "iron wall: fewest falls, then most ring-outs");
                Check(r.Awards[2].Award == SwordAward.FreeFall && r.Awards[2].Player == 2 && r.Awards[2].Count == 1, "free fall: the most falls on its own");
                // a player who left before the end is still on the board from the lines that named it
                var gone = SwordResult.Build(roster.Where(p => p.Id != 4), lines, 3, 2, 0);
                Check(gone.Find(4) == null && gone.Players.Count == 3 && gone.Complete, "only the roster given (the HUD keeps leavers in its roster)");
                // a PC back in the match mid-way: fewer lines than points
                var late = SwordResult.Build(roster, lines.Skip(2).ToList(), 3, 2, 0);
                Check(!late.Complete && late.Best == 0 && late.Awards.Count == 0, "missed lines: no best piece, no awards");
                // only falls on their own: nobody is the best piece, and no finishing blow
                var own = SwordResult.Build(roster, new List<SwordResultLine> { new SwordResultLine { Victim = 3, VictimTeam = 1, Cause = SwordCause.Self } }, 1, 0, 0);
                Check(own.Complete && own.Best == 0 && !own.Awards.Any(a => a.Award == SwordAward.FinishingBlow) && own.Awards.Any(a => a.Award == SwordAward.FreeFall && a.Player == 3),
                      "a fall on its own: no best piece, no finishing blow, a free fall"); });
            Test("localization: reading the table", () => {
                var problems = new List<string>();
                var table = StringTable.Parse("﻿# comment\r\nko\ten\tzh-Hans\r\n@ready\t1\t0\r\n언어\tLanguage\t语言\r\n" +
                                              "두 줄\\n입니다\tTwo\\nlines\r\n탭\\t칸\tTab\\tcell\t\r\n반만\t\r\n", problems);
                Check(problems.Count == 0, "no problems: " + string.Join(" / ", problems));
                Check(table.Codes.Count == 3 && table.Count == 4 && table.Has("en") && table.Has("ZH-HANS") && !table.Has("ru"), "columns and lines");
                Check(table.Ready("ko") && table.Ready("en") && !table.Ready("zh-Hans") && !table.Ready("ru"), "ready marks");
                Check(table.Get("언어", "en") == "Language" && table.Get("언어", "zh-Hans") == "语言" && table.Get("언어", "ko") == "언어", "a line");
                Check(table.Get("두 줄\n입니다", "en") == "Two\nlines" && table.Get("탭\t칸", "en") == "Tab\tcell", "escapes");
                Check(table.Get("반만", "en") == "반만" && table.Get("탭\t칸", "zh-Hans") == "탭\t칸", "an empty cell shows the Korean");
                Check(table.Get("없는 줄", "en") == "없는 줄" && table.Get("언어", "ru") == "언어" && table.Get(null, "en") == "", "unknown line, language, null");
                Check(table.Translated("en") == 3 && table.Translated("zh-Hans") == 1 && table.Translated("ko") == 4 && table.Translated("ru") == 0, "how much is translated");
                Check(StringTable.Unescape(StringTable.Escape("a\\b\nc\td")) == "a\\b\nc\td" && StringTable.Escape("a\nb") == "a\\nb", "escape round trip");
                problems.Clear();
                var bad = StringTable.Parse("en\tko\n언어\tLanguage\n", problems);
                Check(bad.Count == 0 && problems.Count == 1 && !bad.Has("en"), "a header that does not start with ko");
                problems.Clear();
                var twice = StringTable.Parse("ko\ten\txx\n언어\tLanguage\n언어\tTongue\n\t빈 키\n", problems);
                Check(twice.Get("언어", "en") == "Tongue" && twice.Count == 1 && problems.Count == 3, "unknown code, a line twice, an empty key: " + string.Join(" / ", problems));
                Check(StringTable.Parse("", null).Count == 0 && StringTable.Parse("# only a comment\n", null).Has("ko"), "nothing");
                Check(StringTable.Slots("낙하 {0} · 맞음 {1:0.0} {0}") == "0,1" && StringTable.Slots("{{0}} 없음") == "" && StringTable.Slots("{x} {12}") == "12", "slots");
                problems.Clear();
                StringTable.Parse("ko\ten\n{0}/{1}판\t{1} of {0}\n{0}명\t{0} players {1}\n{0}승\tWins\n", problems);
                Check(problems.Count == 2, "a translation that adds or drops a slot: " + string.Join(" / ", problems)); });
            // 11-23: a name with a syllable Black Han Sans lacks (권등떄이) is drawn all in the body font.
            Test("localization: the display face's letters", () => {
                Check(DisplayGlyphs.Covers("권등때이") && DisplayGlyphs.Covers("라무라밍") && DisplayGlyphs.Covers("sixzerotwo") && DisplayGlyphs.Covers("ㅋㅋ ㅏ"), "common names");
                Check(!DisplayGlyphs.Covers("권등떄이") && !DisplayGlyphs.Covers("쀍") && !DisplayGlyphs.Covers("Ünal") && !DisplayGlyphs.Covers("王"), "a letter the face lacks");
                Check(DisplayGlyphs.Covers("BLACK · PAWN") && DisplayGlyphs.Covers("") && DisplayGlyphs.Covers(null), "punctuation still falls back per glyph");
                Check(!DisplayGlyphs.Covers("a\U0001F600"), "an emoji");
                int hangul = 0;
                for (int c = 0xAC00; c <= 0xD7A3; c++) if (DisplayGlyphs.Has(c)) hangul++;
                Check(hangul == 2581, "the syllables the font file has: " + hangul); });
            Test("localization: picking and showing a language", () => {
                Check(Languages.FromSteam("koreana") == "ko" && Languages.FromSteam("schinese") == "zh-Hans" && Languages.FromSteam("latam") == "es-419" &&
                      Languages.FromSteam("brazilian") == "pt-BR" && Languages.FromSteam(" English ") == "en" && Languages.FromSteam("klingon") == null && Languages.FromSteam(null) == null, "Steam names");
                Check(Languages.SteamName(true, "english", "koreana") == "koreana" && Languages.SteamName(false, "english", "koreana") == "english" &&
                      Languages.SteamName(true, "english", "") == "english" && Languages.SteamName(true, "english", null) == "english",
                      "the test App ID (Spacewar, English only) follows Steam's client language; the real one its own");
                Check(Languages.FromSystem("Korean") == "ko" && Languages.FromSystem("ChineseTraditional") == "zh-Hant" && Languages.FromSystem("Chinese") == "zh-Hans" &&
                      Languages.FromSystem("Portuguese") == "pt-BR" && Languages.FromSystem("Unknown") == null && Languages.FromSystem("") == null, "Windows names");
                Check(Languages.All[0].Code == Loc.Source && Languages.All.Select(l => l.Code).Distinct().Count() == Languages.All.Length &&
                      Languages.All.Select(l => l.Steam).Distinct().Count() == Languages.All.Length, "Korean first, no code or Steam name twice");
                var table = StringTable.Parse("ko\ten\tru\n@ready\t1\t0\n언어\tLanguage\tЯзык\n낙하 {0} · 맞음 {1}\tHits {1}, falls {0}\n틀린 {0}\tBroken {5}\n", null);
                Check(Languages.Choose("ru", "en", "Korean", table) == "ru", "the player's own pick, even half done");
                Check(Languages.Choose("", "en", "ru", table) == "en" && Languages.Choose(null, "ru", "en", table) == "en", "Steam's, else Windows', only when ready");
                Check(Languages.Choose("ja", "ru", null, table) == "ko" && Languages.Choose(null, null, null, null) == "ko", "else Korean");
                int changes = 0;
                Action counted = () => changes++;
                Loc.Changed += counted;
                try
                {
                    Loc.Load(table);
                    Check(Loc.Lang == "ko" && Loc.T("언어") == "언어" && changes == 1, "a new table keeps Korean");
                    Check(Loc.Use("EN") && Loc.Lang == "en" && Loc.T("언어") == "Language" && Loc.Current.Native == "English" && changes == 2, "switched");
                    Check(Loc.Use("en") && changes == 2 && !Loc.Use("ja") && !Loc.Use("xx") && Loc.Lang == "en", "the same again, a column it lacks");
                    Check(Loc.F("낙하 {0} · 맞음 {1}", 3, 7) == "Hits 7, falls 3" && Loc.F("없는 {0}", 1.5) == "없는 1.5", "slots in the language's own order");
                    Check(Loc.F("틀린 {0}", "x") == "틀린 x", "a translation whose slots do not fit shows the Korean");
                    // R756: words already shown follow a change of language (a label built once).
                    Check(Loc.Previous == "ko" && Loc.Again("언어") == "Language" && Loc.Again("엘리트") == "엘리트" && Loc.Again("") == "", "Korean on screen to English");
                    // R865: a line with values (Loc.F) is made again with them; Russian has no text for it, so the Korean
                    // pattern, as Loc.F itself would show.
                    Check(Loc.Use("ru") && Loc.Previous == "en" && Loc.Again("Language") == "Язык" && Loc.Again("Hits 7, falls 3") == "낙하 3 · 맞음 7", "English on screen to Russian");
                    // R865: text kept from two languages ago is found in any column (a status line drawn from what was set).
                    Check(Loc.Use("ko") && Loc.Again("Язык") == "언어" && Loc.Again("Language") == "언어", "Russian back to Korean; an older language too");
                    Check(Loc.Use("en") && Loc.Again("낙하 3 · 맞음 7") == "Hits 7, falls 3" && Loc.Again("낙하 3 · 맞음 7.5") == "Hits 7.5, falls 3", "Korean with values to English");
                    Check(Loc.Again("틀린 x") == "틀린 x" && Loc.Again("낙하 3") == "낙하 3", "a translation that does not fit, or text that only starts like a line, stays");
                    Check(table.KoreanOf("Language", "en") == "언어" && table.KoreanOf("언어", "ko") == "언어" && table.KoreanOf("x", "en") == null && table.KoreanOf("Language", "xx") == null, "the line behind a translation");
                    Loc.Load(StringTable.Parse("ko\tja\n언어\t言語\n", null));
                    Check(Loc.Lang == "ko" && Loc.T("언어") == "언어", "a table without the language shown goes back to Korean");
                }
                finally { Loc.Changed -= counted; Loc.Load(StringTable.Empty); }
                Check(Loc.Lang == "ko" && Loc.T("언어") == "언어", "back to nothing"); });
            // R747: the table the game ships (found up from the test's folder, Temp/...), read with no problems.
            Test("localization: the shipped table", () => {
                string path = null;
                for (var dir = new System.IO.DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory); dir != null && path == null; dir = dir.Parent)
                {
                    var p = System.IO.Path.Combine(dir.FullName, "Assets", "Resources", "Localization", "Strings.txt");
                    if (System.IO.File.Exists(p)) path = p;
                }
                Check(path != null, "Assets/Resources/Localization/Strings.txt not found");
                var problems = new List<string>();
                var table = StringTable.Parse(System.IO.File.ReadAllText(path, System.Text.Encoding.UTF8), problems);
                Check(problems.Count == 0, "problems: " + string.Join(" / ", problems));
                Check(table.Codes[0] == "ko" && table.Count > 0 && table.Has("en"), "Korean first, English there");
                foreach (var code in table.Codes) Check(Languages.Find(code) != null, "a column for a language the game knows: " + code);
                // R755: English and Simplified Chinese are ready, so Steam's or Windows' language picks them by itself;
                // a pick in the settings still wins, and Korean stays the fallback.
                Check(table.Ready("en") && table.Ready("zh-Hans"), "English and Simplified Chinese marked ready");
                Check(Languages.Choose("", Languages.FromSteam("english"), "", table) == "en", "Steam in English starts in English");
                Check(Languages.Choose("", Languages.FromSteam("schinese"), "", table) == "zh-Hans", "Steam in Simplified Chinese starts in Chinese");
                Check(Languages.Choose("", Languages.FromSteam("koreana"), Languages.FromSystem("English"), table) == "ko", "Steam in Korean stays Korean");
                Check(Languages.Choose("", "", Languages.FromSystem("ChineseSimplified"), table) == "zh-Hans", "no Steam, Windows in Chinese");
                // R790: Russian has a column but is not ready yet, so Steam in Russian still starts in Korean.
                Check(table.Has("ru") && !table.Ready("ru"), "Russian there, not ready yet");
                Check(Languages.Choose("", Languages.FromSteam("russian"), "", table) == "ko", "a language not ready yet falls back to Korean");
                Check(Languages.Choose("ko", Languages.FromSteam("english"), "", table) == "ko", "the settings' pick wins over Steam");
                // R865: the rank tab's rules carry values (Loc.F) and are built once; after a change of language they are
                // made again from what is on screen (Loc.Again -> Refill), in the order languages are switched in game.
                string rule = string.Format("· 모드별로 순위 판을 {0}판 이상 하면 순위에 오릅니다", 20);
                string en = table.Refill(rule, "ko", "en"), zh = table.Refill(en, "en", "zh-Hans"), ru = table.Refill(zh, "zh-Hans", "ru");
                Check(en == string.Format(table.Get("· 모드별로 순위 판을 {0}판 이상 하면 순위에 오릅니다", "en"), 20) && en.Contains("20") && en != rule, "a rule with a value: Korean to English: " + en);
                Check(zh != null && zh.Contains("20") && ru != null && ru.Contains("20") && table.Refill(ru, "ru", "ko") == rule, "on to Chinese, Russian and back to Korean");
                string vs = string.Format("· 순위 판: 랜덤 매칭 · 봇 없음 · {0} 대 {0} 이상", 2);
                Check(table.Refill(vs, "ko", "en") == string.Format(table.Get("· 순위 판: 랜덤 매칭 · 봇 없음 · {0} 대 {0} 이상", "en"), 2), "one value used twice"); });
            // R1013: the play-log share of test builds (Core PlayLogShare, Docs/Network/PLAY_LOGS.md).
            Test("R1013 play logs: messages read back, and nothing else does", () => {
                byte[] offer = PlayLogWire.Offer("20261207-213015-ab12_Player.log", 123456789012L, "트레푸스");
                Check(PlayLogWire.TryRead(offer, offer.Length, out var o) && o.Type == PlayLogWire.TypeOffer && o.Key == "20261207-213015-ab12_Player.log"
                      && o.Size == 123456789012L && o.Name == "트레푸스", "an offer");
                byte[] want = PlayLogWire.Want("sections_20261207_213015.csv", 5L << 32);
                Check(PlayLogWire.TryRead(want, want.Length, out var w) && w.Type == PlayLogWire.TypeWant && w.Offset == 5L << 32, "a want");
                byte[] stop = PlayLogWire.Want("a.log", PlayLogWire.Stop);
                Check(PlayLogWire.TryRead(stop, stop.Length, out var s) && s.Offset == PlayLogWire.Stop, "a stop");
                var text = System.Text.Encoding.UTF8.GetBytes(string.Concat(Enumerable.Range(0, 1500).Select(i => "[ChessFight] 끊김 " + i + " · 0.12초\n")));
                byte[] data = PlayLogWire.Data("a.log", 77, text, text.Length);
                Check(data.Length < text.Length / 2, "log text goes deflated: " + data.Length + " of " + text.Length);
                Check(PlayLogWire.TryRead(data, data.Length, out var d) && d.Type == PlayLogWire.TypeData && d.Offset == 77 && d.Raw.SequenceEqual(text), "a deflated piece back as it was");
                var noise = new byte[1000];
                new Random(5).NextBytes(noise);
                byte[] plain = PlayLogWire.Data("a.log", 0, noise, noise.Length);
                Check(plain.Length > noise.Length && PlayLogWire.TryRead(plain, plain.Length, out var p) && p.Raw.SequenceEqual(noise), "noise goes as it is");
                byte[] empty = PlayLogWire.Data("a.log", 3, noise, 0);
                Check(PlayLogWire.TryRead(empty, empty.Length, out var e) && e.Raw.Length == 0 && e.Offset == 3, "an empty piece");
                Func<byte[], int, bool> reads = (b, n) => PlayLogWire.TryRead(b, n, out _);
                var bad = (byte[])offer.Clone(); bad[0] = 0x43;
                Check(!reads(bad, bad.Length), "another magic");
                bad = (byte[])offer.Clone(); bad[1] = 2;
                Check(!reads(bad, bad.Length), "another version");
                Check(!reads(offer, offer.Length - 1) && !reads(data, data.Length - 1) && !reads(want, 3), "cut short");
                var longer = offer.Concat(new byte[] { 0 }).ToArray();
                Check(!reads(longer, longer.Length) && !reads(offer, offer.Length + 1), "one byte too many, a length past the buffer");
                var evil = new List<byte> { PlayLogWire.Magic, PlayLogWire.Version, PlayLogWire.TypeWant, 6 };
                evil.AddRange(System.Text.Encoding.ASCII.GetBytes("../a.b"));
                evil.AddRange(new byte[8]);
                Check(!reads(evil.ToArray(), evil.Count), "a key that leaves the folder");
                // The piece's length sits after the header (4), the key "a.log" (5) and the offset (8).
                const int countAt = 4 + 5 + 8;
                var big = (byte[])plain.Clone(); big[countAt + 2] = 0x10;
                Check(!reads(big, big.Length), "a piece longer than MaxPiece");
                var lying = (byte[])data.Clone(); lying[countAt] = (byte)(lying[countAt] - 1);
                Check(!reads(lying, lying.Length), "a piece that inflates to another length than it says");
                bool threw = false;
                try { PlayLogWire.Want("../x", 0); } catch (ArgumentException) { threw = true; }
                Check(threw, "no message is made with a bad key"); });
            Test("R1013 play logs: sessions, keys, folders and what a build offers", () => {
                string session = PlayLogFiles.NewSession(new DateTime(2026, 12, 7, 21, 30, 15), new Random(1));
                Check(System.Text.RegularExpressions.Regex.IsMatch(session, @"^20261207-213015-[0-9a-f]{4}$"), "a session: " + session);
                string head = "Mono path[0] = 'C:/x'\nInitialize engine version: 6000.3.11f1\n" + PlayLogFiles.Marker + session + " · 1.0\n(Filename: x)\n";
                Check(PlayLogFiles.FindSession(head) == session && PlayLogFiles.FindSession("Initialize engine") == null && PlayLogFiles.FindSession(null) == null, "the marker found");
                string key = PlayLogFiles.LogKey(session);
                Check(key == session + "_Player.log" && PlayLogFiles.ValidKey(key), "a log's key");
                Check(PlayLogFiles.UnmarkedKey(new DateTime(2026, 12, 1, 23, 50, 0)) == "prev-20261201-235000_Player.log", "a log from before R1013");
                Check(PlayLogFiles.ValidKey("sections_20261207_213015.csv") && PlayLogFiles.ValidKey(new string('a', 96)), "good keys");
                foreach (var no in new[] { null, "", "../a.log", "a/b.log", "a\\b.log", "C:x.log", ".hidden", "a..b", "-a", new string('a', 97), "한글.log", "a b.log", "a\nb" })
                    Check(!PlayLogFiles.ValidKey(no), "not a key: " + no);
                Check(PlayLogFiles.Safe("트레푸스") == "트레푸스" && PlayLogFiles.Safe("a/b:c*?\"<>|d") == "a_b_c______d" && PlayLogFiles.Safe("   ") == "player"
                      && PlayLogFiles.Safe(null) == "player" && PlayLogFiles.Safe("dots... ") == "dots" && PlayLogFiles.Safe(new string('x', 50)).Length == 32, "names made safe");
                Check(PlayLogFiles.Folder("승규", 76561198000000001UL) == "승규 (76561198000000001)", "a player's folder");
                var now = new DateTime(2026, 12, 7, 23, 0, 0);
                var current = new PlayLogSource(key, System.IO.Path.Combine("x", "Player.log"));
                var previous = new PlayLogSource(PlayLogFiles.LogKey("20261207-200000-0001"), System.IO.Path.Combine("x", "Player-prev.log"));
                var csvs = new[]
                {
                    (System.IO.Path.Combine("d", "sections_20261207_220000.csv"), now.AddHours(-1)),
                    (System.IO.Path.Combine("d", "sections_20261203_100000.csv"), now.AddDays(-4)),
                    (System.IO.Path.Combine("d", "sections_20261207_210000.csv"), now.AddHours(-2)),
                    (System.IO.Path.Combine("d", "bad name.csv"), now),
                };
                var picked = PlayLogFiles.Pick(current, previous, csvs, now);
                Check(picked.Select(x => x.Key).SequenceEqual(new[] { key, previous.Key, "sections_20261207_210000.csv", "sections_20261207_220000.csv" }),
                      "this run's log, the run before's, the young CSVs oldest first: " + string.Join(", ", picked.Select(x => x.Key)));
                Check(PlayLogFiles.Pick(current, new PlayLogSource(key, System.IO.Path.Combine("x", "Player-prev.log")), null, now).Count == 1, "one key once");
                Check(PlayLogFiles.SizeText(0) == "0 KB" && PlayLogFiles.SizeText(1) == "1 KB" && PlayLogFiles.SizeText(1536) == "2 KB"
                      && PlayLogFiles.SizeText(1 << 20) == "1.0 MB" && PlayLogFiles.SizeText(13002342) == "12.4 MB", "sizes");
                Check(!PlayLogPace.MaySend(PlayLogPace.Mode.Paused, 99f, 0) && !PlayLogPace.MaySend(PlayLogPace.Mode.Busy, .1f, 0)
                      && !PlayLogPace.MaySend(PlayLogPace.Mode.Busy, .3f, 2000) && PlayLogPace.MaySend(PlayLogPace.Mode.Busy, .3f, 0)
                      && PlayLogPace.MaySend(PlayLogPace.Mode.Idle, 0f, 1 << 20), "the pace");
                Check(PlayLogPace.Piece(PlayLogPace.Mode.Busy) == 4 * 1024 && PlayLogPace.Piece(PlayLogPace.Mode.Idle) == PlayLogWire.MaxPiece, "piece sizes"); });
            Test("R1013 play logs: a log goes across in pieces, keeps up as it grows, goes on after a lost piece and with a new collector", () => {
                string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "cf_r1012_" + Guid.NewGuid().ToString("N"));
                System.IO.Directory.CreateDirectory(dir);
                PlayLogSender sender = null;
                PlayLogStore store = null;
                try
                {
                    string log = System.IO.Path.Combine(dir, "Player.log");
                    Action<int, int> write = (from, to) => {
                        var sb = new System.Text.StringBuilder();
                        for (int i = from; i < to; i++) sb.Append("[ChessFight] 줄 ").Append(i).Append(" · 끊김 0.12초 · 물리 담당 그대로\n");
                        System.IO.File.AppendAllText(log, sb.ToString());
                    };
                    write(0, 12000);
                    string key = PlayLogFiles.LogKey("20261207-213015-ab12");
                    var sources = new List<PlayLogSource> { new PlayLogSource(key, log) };
                    string root = System.IO.Path.Combine(dir, "PlayLogs");
                    const ulong id = 76561198000000001UL;
                    string dest = System.IO.Path.Combine(root, PlayLogFiles.Folder("트레푸스", id), key);
                    // The collector keeps its file open for writing: read it shared.
                    Func<string, byte[]> readShared = path => {
                        using (var f = new System.IO.FileStream(path, System.IO.FileMode.Open, System.IO.FileAccess.Read, System.IO.FileShare.ReadWrite | System.IO.FileShare.Delete))
                        {
                            var b = new byte[f.Length];
                            int n = 0;
                            while (n < b.Length) { int r = f.Read(b, n, b.Length - n); if (r <= 0) break; n += r; }
                            return b;
                        }
                    };
                    store = new PlayLogStore(root);
                    sender = new PlayLogSender("트레푸스");
                    sender.Update(sources);
                    float now = 0f;
                    int pieces = 0, largest = 0;
                    byte lastType = 0;
                    // One exchange: the sender's next message, and the collector's answer back unless the message is lost.
                    Func<PlayLogPace.Mode, int, bool, bool> step = (mode, queued, lose) => {
                        byte[] sent = sender.Next(now, mode, queued);
                        if (sent == null) return false;
                        Check(PlayLogWire.TryRead(sent, sent.Length, out var m), "what the sender sends reads back");
                        lastType = m.Type;
                        if (m.Type == PlayLogWire.TypeData) { pieces++; largest = Math.Max(largest, m.Raw.Length); }
                        if (lose) return true;
                        byte[] answer = m.Type == PlayLogWire.TypeOffer ? store.Offer(id, m.Name, m.Key, m.Size)
                                      : store.Data(id, "트레푸스", m.Key, m.Offset, m.Raw, m.Raw.Length, now);
                        Check(answer != null && PlayLogWire.TryRead(answer, answer.Length, out var a) && a.Type == PlayLogWire.TypeWant, "the collector answers");
                        PlayLogWire.TryRead(answer, answer.Length, out var back);
                        sender.OnWant(back.Key, back.Offset);
                        return true;
                    };
                    Check(!sender.CaughtUp, "not across before it is sent");
                    // 1. In the lobby: big pieces until the collector has it all.
                    for (int i = 0; i < 200 && !sender.CaughtUp; i++) { now += .01f; step(PlayLogPace.Mode.Idle, 0, false); }
                    var all = System.IO.File.ReadAllBytes(log);
                    Check(sender.CaughtUp && readShared(dest).SequenceEqual(all), "the whole log across");
                    Check(pieces >= 3 && largest <= PlayLogWire.MaxPiece && sender.Delivered == all.Length,
                          $"in pieces: {pieces}, the largest {largest}, delivered {sender.Delivered} of {all.Length}");
                    // 2. In a match: the log grows, small pieces with a gap between them, none while Steam's queue is full.
                    write(12000, 13000);
                    sender.Update(sources);
                    largest = 0;
                    now += 1f;
                    Check(step(PlayLogPace.Mode.Busy, 0, false) && lastType == PlayLogWire.TypeData, "a piece in a match");
                    Check(!step(PlayLogPace.Mode.Busy, 0, false), "not again within BusyGap");
                    now += .3f;
                    Check(!step(PlayLogPace.Mode.Busy, 5000, false), "not while Steam's queue to the collector is full");
                    Check(!step(PlayLogPace.Mode.Paused, 0, false), "nothing behind a loading screen");
                    for (int i = 0; i < 400 && !sender.CaughtUp; i++) { now += .3f; step(PlayLogPace.Mode.Busy, 0, false); }
                    Check(sender.CaughtUp && largest <= PlayLogPace.BusyPiece && readShared(dest).SequenceEqual(System.IO.File.ReadAllBytes(log)),
                          "kept up in a match with small pieces: the largest " + largest);
                    // 3. A piece lost on the way: nothing more until AnswerWait, then the sender asks again and goes on.
                    write(13000, 14000);
                    sender.Update(sources);
                    now += 1f;
                    Check(step(PlayLogPace.Mode.Idle, 0, true) && lastType == PlayLogWire.TypeData, "a piece sent and lost");
                    now += 1f;
                    Check(!step(PlayLogPace.Mode.Idle, 0, false), "waits for its answer");
                    now += PlayLogPace.AnswerWait;
                    Check(step(PlayLogPace.Mode.Idle, 0, false) && lastType == PlayLogWire.TypeOffer, "asks again where the collector stands");
                    for (int i = 0; i < 200 && !sender.CaughtUp; i++) { now += .01f; step(PlayLogPace.Mode.Idle, 0, false); }
                    Check(sender.CaughtUp && readShared(dest).SequenceEqual(System.IO.File.ReadAllBytes(log)), "goes on after the lost piece");
                    // 4. The collector's game starts again: a new store finds the player's folder by the Steam ID and goes on there.
                    store.Dispose();
                    store = new PlayLogStore(root);
                    long before = System.IO.File.ReadAllBytes(log).Length;
                    write(14000, 14500);
                    sender.Update(sources);
                    for (int i = 0; i < 200 && !sender.CaughtUp; i++) { now += .01f; step(PlayLogPace.Mode.Idle, 0, false); }
                    long grown = System.IO.File.ReadAllBytes(log).Length - before;
                    Check(sender.CaughtUp && readShared(dest).SequenceEqual(System.IO.File.ReadAllBytes(log)), "a new collector goes on in the same file");
                    Check(System.IO.Directory.GetDirectories(root).Length == 1 && store.PlayersThisRun == 1 && store.BytesThisRun == grown,
                          $"one folder, and this run's count: {store.PlayersThisRun} players, {store.BytesThisRun} of {grown} bytes");
                    // 5. A file that is gone is no longer offered.
                    sender.Update(new List<PlayLogSource> { new PlayLogSource("gone.csv", System.IO.Path.Combine(dir, "gone.csv")) });
                    Check(sender.Next(now + 99f, PlayLogPace.Mode.Idle, 0) == null && sender.CaughtUp, "nothing to send");
                }
                finally
                {
                    sender?.Dispose();
                    store?.Dispose();
                    try { System.IO.Directory.Delete(dir, true); } catch (Exception) { }
                } });
            Test("R1054 play logs: the run before's log only from this build, and in a match a file with over 1 MB to go waits for the lobby", () => {
                string session = "20261210-101500-ab12", build = "9f3c2a1b0d4e5f60718293a4b5c6d7e8";
                string head = "Initialize engine version: 6000.3.11f1\n" + PlayLogFiles.Marker + session + " · 0.1.0 · " + build + "\n(Filename: x)\n";
                Check(PlayLogFiles.FindBuild(head) == build && PlayLogFiles.FindSession(head) == session, "the build after the version");
                string old = PlayLogFiles.Marker + session + " · 0.1.0\n(Filename: x)\n";
                Check(PlayLogFiles.FindBuild(old) == null && PlayLogFiles.FindBuild(null) == null && PlayLogFiles.FindBuild("") == null && PlayLogFiles.FindSession(old) == session,
                      "a log from before R1054 names no build");
                Check(PlayLogFiles.SameBuild(head, build) && !PlayLogFiles.SameBuild(head, "0123") && !PlayLogFiles.SameBuild(old, "0.1.0") && !PlayLogFiles.SameBuild(head, "")
                      && !PlayLogFiles.SameBuild(head, null) && PlayLogFiles.SameBuild(PlayLogFiles.Marker + session + " · 0.1.0 · v84\n", "v84"), "the same build only");
                Check(PlayLogPace.WaitsForLobby(PlayLogPace.Mode.Busy, PlayLogPace.BusyBacklog + 1) && !PlayLogPace.WaitsForLobby(PlayLogPace.Mode.Busy, PlayLogPace.BusyBacklog)
                      && !PlayLogPace.WaitsForLobby(PlayLogPace.Mode.Idle, 1L << 30), "over 1 MB to go waits in a match, never in the lobby");
                string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "cf_r1054_" + Guid.NewGuid().ToString("N"));
                System.IO.Directory.CreateDirectory(dir);
                PlayLogSender sender = null;
                PlayLogStore store = null;
                try
                {
                    string big = System.IO.Path.Combine(dir, "Player-prev.log"), small = System.IO.Path.Combine(dir, "sections_20261210_101500.csv");
                    var bigBytes = new byte[(int)PlayLogPace.BusyBacklog + 300 * 1024];
                    new Random(7).NextBytes(bigBytes);
                    System.IO.File.WriteAllBytes(big, bigBytes);
                    System.IO.File.WriteAllText(small, new string('x', 40 * 1024));
                    string bigKey = PlayLogFiles.LogKey(session), smallKey = "sections_20261210_101500.csv";
                    const ulong id = 76561198000000003UL;
                    string root = System.IO.Path.Combine(dir, "PlayLogs");
                    string folder = System.IO.Path.Combine(root, PlayLogFiles.Folder("성한", id));
                    Func<string, long> got = key => {
                        string path = System.IO.Path.Combine(folder, key);
                        if (!System.IO.File.Exists(path)) return 0;
                        using (var f = new System.IO.FileStream(path, System.IO.FileMode.Open, System.IO.FileAccess.Read, System.IO.FileShare.ReadWrite | System.IO.FileShare.Delete)) return f.Length;
                    };
                    store = new PlayLogStore(root);
                    sender = new PlayLogSender("성한");
                    sender.Update(new List<PlayLogSource> { new PlayLogSource(bigKey, big), new PlayLogSource(smallKey, small) });
                    float now = 0f;
                    Func<PlayLogPace.Mode, bool> step = mode => {
                        byte[] sent = sender.Next(now, mode, 0);
                        if (sent == null || !PlayLogWire.TryRead(sent, sent.Length, out var m)) return false;
                        byte[] answer = m.Type == PlayLogWire.TypeOffer ? store.Offer(id, m.Name, m.Key, m.Size)
                                      : store.Data(id, "성한", m.Key, m.Offset, m.Raw, m.Raw.Length, now);
                        if (answer == null || !PlayLogWire.TryRead(answer, answer.Length, out var back)) return false;
                        sender.OnWant(back.Key, back.Offset);
                        return true;
                    };
                    for (int i = 0; i < 300; i++) { now += .3f; step(PlayLogPace.Mode.Busy); }
                    Check(got(smallKey) == 40 * 1024 && got(bigKey) == 0, $"in a match: the small file across ({got(smallKey)}), the big one waits ({got(bigKey)})");
                    for (int i = 0; i < 300 && !sender.CaughtUp; i++) { now += .01f; step(PlayLogPace.Mode.Idle); }
                    Check(sender.CaughtUp && got(bigKey) == bigBytes.Length, "in the lobby the big one goes too: " + got(bigKey));
                }
                finally
                {
                    sender?.Dispose();
                    store?.Dispose();
                    try { System.IO.Directory.Delete(dir, true); } catch (Exception) { }
                } });
            Test("R1013 play logs: the collector writes only in its players' folders, within its limits, and copies its own logs", () => {
                string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "cf_r1012_" + Guid.NewGuid().ToString("N"));
                System.IO.Directory.CreateDirectory(dir);
                PlayLogStore store = null;
                PlayLogSender sender = null;
                try
                {
                    string root = System.IO.Path.Combine(dir, "PlayLogs");
                    store = new PlayLogStore(root);
                    const ulong id = 76561198000000002UL;
                    Func<byte[], PlayLogMessage> read = b => { PlayLogWire.TryRead(b, b.Length, out var m); return m; };
                    foreach (var bad in new[] { "../evil.log", "..\\evil.log", "a/b.log", "C:evil.log", "" })
                        Check(store.Offer(id, "x", bad, 10) == null && store.Data(id, "x", bad, 0, new byte[3], 3, 0f) == null, "no answer to a bad key: " + bad);
                    Check(store.Offer(0, "x", "a.log", 10) == null && !System.IO.Directory.Exists(root), "nobody's, and nothing written");
                    var bytes = System.Text.Encoding.UTF8.GetBytes("hello\n");
                    Check(read(store.Offer(id, "성한/PC", "a.log", 6)).Offset == 0, "a new file starts at 0");
                    Check(read(store.Data(id, "성한/PC", "a.log", 3, bytes, 6, 0f)).Offset == 0, "a piece from another place: where the file stands");
                    Check(read(store.Data(id, "성한/PC", "a.log", 0, bytes, 6, 0f)).Offset == 6, "a piece in place");
                    string folder = System.IO.Path.Combine(root, "성한_PC (" + id + ")");
                    Check(System.IO.Directory.Exists(folder) && System.IO.File.Exists(System.IO.Path.Combine(folder, "a.log")), "the folder by the safe name and the Steam ID");
                    // A later run, another name: the same folder.
                    store.Dispose();
                    store = new PlayLogStore(root);
                    Check(read(store.Offer(id, "성한", "a.log", 6)).Offset == 6 && System.IO.Directory.GetDirectories(root).Length == 1, "found again by the Steam ID");
                    // Too many files: no new one, the ones there go on.
                    for (int i = 0; i < PlayLogLimits.MaxFiles; i++) System.IO.File.WriteAllText(System.IO.Path.Combine(folder, "f" + i + ".csv"), "");
                    store.Dispose();
                    store = new PlayLogStore(root);
                    Check(read(store.Offer(id, "성한", "new.log", 10)).Offset == PlayLogWire.Stop, "no new file past MaxFiles");
                    Check(read(store.Offer(id, "성한", "a.log", 12)).Offset == 6, "an old one goes on");
                    // A sender told to stop sends no more of that file.
                    string csv = System.IO.Path.Combine(dir, "sections_20261207_210000.csv");
                    System.IO.File.WriteAllText(csv, "beat,event\n");
                    sender = new PlayLogSender("성한");
                    sender.Update(new List<PlayLogSource> { new PlayLogSource("sections_20261207_210000.csv", csv) });
                    var first = read(sender.Next(0f, PlayLogPace.Mode.Idle, 0));
                    Check(first.Type == PlayLogWire.TypeOffer, "offered");
                    var answer = read(store.Offer(id, first.Name, first.Key, first.Size));
                    sender.OnWant(answer.Key, answer.Offset);
                    Check(answer.Offset == PlayLogWire.Stop && sender.Next(99f, PlayLogPace.Mode.Idle, 0) == null && sender.CaughtUp, "stopped");
                    // The collector's own logs, copied in as they grow; they are not counted as received.
                    string mine = System.IO.Path.Combine(dir, "Player.log");
                    System.IO.File.WriteAllText(mine, "one\n");
                    const ulong self = 76561198000000003UL;
                    var own = new PlayLogSource(PlayLogFiles.LogKey("20261207-213015-0000"), mine);
                    Check(store.Mirror(self, "승규", own, 0f) == 4 && store.Mirror(self, "승규", own, 1f) == 0, "copied, then nothing new");
                    System.IO.File.AppendAllText(mine, "two\n");
                    Check(store.Mirror(self, "승규", own, 2f) == 4 && store.PlayersThisRun == 0, "only what is new, and not counted");
                    store.Dispose();
                    Check(System.IO.File.ReadAllText(System.IO.Path.Combine(root, "승규 (" + self + ")", own.Key)) == "one\ntwo\n", "the copy");
                }
                finally
                {
                    sender?.Dispose();
                    store?.Dispose();
                    try { System.IO.Directory.Delete(dir, true); } catch (Exception) { }
                } });
            Test("R1116 play records: one match key on every PC (no Steam id), names the log sharing takes, an anonymous key that does not give the id back, JSON numbers and strings", () => {
                const ulong lobby = 109775241000000001UL;
                string k1 = PlayRecordFiles.MatchKey(lobby, 2, 9), k2 = PlayRecordFiles.MatchKey(lobby, 2, 1);
                Check(k1 == k2 && k1.EndsWith("-2") && k1.Length == 10 && !k1.Contains(lobby.ToString()), "the room's hash and its match number, the same on every PC");
                Check(PlayRecordFiles.MatchKey(lobby, 3, 0) != k1 && PlayRecordFiles.MatchKey(lobby + 1, 2, 0) != k1, "the next match or another room differ");
                Check(PlayRecordFiles.LobbyHash(0) == "0" && PlayRecordFiles.MatchKey(0, 5, 3) == "off3", "offline");
                string name = PlayRecordFiles.FileName("20261218-101500-ab12", k1, "host", 0);
                Check(name == "pr_20261218-101500-ab12_" + k1 + "_host.jsonl" && PlayLogFiles.ValidKey(name + ".gz"), "the name, and the sharing takes it gzipped");
                Check(PlayRecordFiles.FileName("a b/c", "k", "pc", 2) == "pr_a-b-c_k_pc_2.jsonl", "no path or odd letters in a name, the part number last");
                // R1125: the Sword Fight record's own files, shared the same way
                string sword = PlayRecordFiles.FileName(PlayRecordFiles.SwordPrefix, "20261220-101500-ab12", k1, "host", 1);
                Check(sword == "sf_20261220-101500-ab12_" + k1 + "_host_1.jsonl" && PlayLogFiles.ValidKey(sword + ".gz") && !sword.StartsWith("pr_"), "a fight's file: sf_, never read as a Pawn Rush one");
                Check(PlayRecordFiles.SwordSharedPattern == "sf_*.jsonl.gz" && PlayRecordFiles.SeatCode(0, 0) == "W1" && PlayRecordFiles.SeatCode(1, 5) == "B6" && PlayRecordFiles.SeatCode(1, -2) == "B1", "the seats as W1..B6");
                var secret = new byte[] { 1, 2, 3, 4 };
                string pk = PlayRecordFiles.PlayerKey(secret, 76561198000000003UL);
                Check(pk.Length == 12 && pk == PlayRecordFiles.PlayerKey(secret, 76561198000000003UL) && pk != PlayRecordFiles.PlayerKey(secret, 76561198000000004UL)
                      && pk != PlayRecordFiles.PlayerKey(new byte[] { 9 }, 76561198000000003UL) && !"76561198000000003".Contains(pk), "the same key for the same player and secret only");
                Check(PlayRecordFiles.PlayerKey(null, 1UL) == "-" && PlayRecordFiles.PlayerKey(secret, 0UL) == "-", "no secret or no id: no key");
                var ci = System.Threading.Thread.CurrentThread.CurrentCulture;
                try
                {
                    System.Threading.Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("ru-RU");
                    Check(PlayRecordFiles.Num(1.5) == "1.5" && PlayRecordFiles.Num(-0.001) == "0" && PlayRecordFiles.Num(2.0) == "2" && PlayRecordFiles.Num(3.14159, 3) == "3.142"
                          && PlayRecordFiles.Num(double.NaN) == "null" && PlayRecordFiles.Num(float.PositiveInfinity) == "null", "a point in every language, no -0, no NaN");
                }
                finally { System.Threading.Thread.CurrentThread.CurrentCulture = ci; }
                Check(PlayRecordFiles.Quote("구간 \"A\"\n\\") == "\"구간 \\\"A\\\"\\n\\\\\"" && PlayRecordFiles.Quote(null) == "null" && PlayRecordFiles.Quote("\u0001") == "\"\\u0001\"", "JSON strings");
            });
            Console.WriteLine($"{passed} core tests passed."); return 0;
        }
        catch(Exception e) {Console.Error.WriteLine(e);return 1;}
    }
}
