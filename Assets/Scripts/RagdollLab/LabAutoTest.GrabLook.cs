using System.Collections;
using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1155 (12-26): how a grab looks, on the PC that simulates it and on one that draws the snapshots. Each of the six
    /// pieces takes hold of two others:
    ///   reaching      its drawn arms point ahead as soon as it reaches, not only once a hand holds something
    ///   holding       the mitten that holds lies on the drawn body of the one it holds and does not sink into it, and no arm is drawn
    ///                 longer than it is (dy, 12-26: never stretch an arm)
    ///   letting go    the arms come back to its sides
    /// The queen holds the knight by its muzzle: running off it pulls that out of her hand, which then lies on its body instead, on both screens.
    /// To one that lies on the floor the captor bends down, until the hand is on it.
    /// And one that poses its own arms (Sword Fight, PoseOverride) is drawn as it was before all this. What is drawn is measured
    /// on the skinned mesh itself. Run alone: RagdollLab.exe -batchmode -nographics -ragdollAutoTest r.txt -ragdollOnly GrabLook
    /// </summary>
    public partial class LabAutoTest
    {
        static readonly PieceKind[] LookKinds = { PieceKind.Pawn, PieceKind.Rook, PieceKind.Knight, PieceKind.Bishop, PieceKind.Queen, PieceKind.King };
        static readonly string[] BodyLook = { "Hips", "Spine", "Spine1", "Spine2", "Neck", "Head" };

        /// <summary>The worst of what was seen on one screen.</summary>
        sealed class LookSeen
        {
            public float reach, gap, sunk, longer, back = 180f;   // degrees off ahead, m off the body, share of a mitten's radius in it, times its length, degrees
            public string reachBy = "-", gapBy = "-", sunkBy = "-", longerBy = "-", backBy = "-";
        }

        IEnumerator GrabLook()
        {
            // What is drawn is a frame's: 60 of them a second of the game, however long this machine takes over one.
            float speed = Time.timeScale;
            Time.timeScale = 1f;
            Time.captureFramerate = 60;
            var seen = new[] { new LookSeen(), new LookSeen() };
            int pairs = 0, held = 0, worn = 0;
            for (int i = 0; i < LookKinds.Length; i++)
                foreach (int step in new[] { 2, 5 })
                {
                    PieceKind a = LookKinds[i], b = LookKinds[(i + step) % LookKinds.Length];
                    pairs++;
                    yield return GrabLookPair(a, b, seen, (h, w) => { held += h ? 1 : 0; worn += w ? 1 : 0; });
                }
            string[] screen = { "잡은 쪽을 계산하는 PC", "스냅샷으로 그리는 PC" };
            for (int s = 0; s < 2; s++)
            {
                LookSeen v = seen[s];
                Report($"붙잡기 모습, 팔 뻗기 ({screen[s]})", worn == pairs && v.reach < 30f,
                    $"손을 내미는 동안 그려진 팔이 정면에서 가장 많이 벗어난 각도 {v.reach:F0}° ({v.reachBy}), 자기 모델을 입은 짝 {worn}/{pairs}");
                Report($"붙잡기 모습, 잡은 장갑이 몸에 닿음 ({screen[s]})", held == pairs && v.gap < 0.05f && v.sunk < 0.5f,
                    $"잡은 짝 {held}/{pairs}, 몸에서 가장 많이 뜬 장갑 {v.gap * 100f:F1} cm ({v.gapBy}), 가장 깊이 박힌 장갑 반지름의 {v.sunk * 100f:F0}% ({v.sunkBy})");
                Report($"붙잡기 모습, 팔이 늘어나지 않음 ({screen[s]})", v.longer < 1.2f,
                    $"잡고 있는 동안 가장 긴 팔이 제 길이의 {v.longer:F2}배 ({v.longerBy})");
                Report($"붙잡기 모습, 놓으면 팔이 제자리 ({screen[s]})", v.back > 60f,
                    $"놓고 0.6초 뒤 팔이 정면에서 {v.back:F0}° 이상 ({v.backBy})");
            }
            seen = new[] { new LookSeen(), new LookSeen() };
            held = 0;
            yield return GrabLookPair(PieceKind.Queen, PieceKind.Knight, seen, (h, w) => held += h ? 1 : 0, runs: true);
            Report("붙잡기 모습, 머리를 잡힌 채 달아나면 몸을 고쳐 잡음", held == 1 && Mathf.Max(seen[0].gap, seen[1].gap) < 0.05f && Mathf.Max(seen[0].longer, seen[1].longer) < 1.2f,
                $"퀸→나이트, 달아나는 동안 몸에서 뜬 장갑 {seen[0].gap * 100f:F1} cm ({screen[0]}) / {seen[1].gap * 100f:F1} cm ({screen[1]}), 팔 {seen[0].longer:F2} / {seen[1].longer:F2}배");
            seen = new[] { new LookSeen(), new LookSeen() };
            held = 0;
            foreach (var (a, b) in new[] { (PieceKind.King, PieceKind.Queen), (PieceKind.Queen, PieceKind.Pawn) })   // the two that reached the least
                yield return GrabLookPair(a, b, seen, (h, w) => held += h ? 1 : 0, lies: true);
            Report("붙잡기 모습, 바닥에 누운 상대는 몸을 숙여 잡음", held == 2 && Mathf.Max(seen[0].gap, seen[1].gap) < 0.05f && Mathf.Max(seen[0].longer, seen[1].longer) < 1.2f,
                $"잡은 짝 {held}/2, 몸에서 가장 많이 뜬 장갑 {seen[0].gap * 100f:F1} cm ({seen[0].gapBy}, {screen[0]}) / {seen[1].gap * 100f:F1} cm ({seen[1].gapBy}, {screen[1]}), 팔 {seen[0].longer:F2} / {seen[1].longer:F2}배");
            yield return GrabLookSwordFight();
            Time.captureFramerate = 0;
            Time.timeScale = speed;
        }

        /// <summary>One takes hold of another, stands with it and pulls it along; that one <paramref name="runs"/> off with it, or it <paramref name="lies"/> there.</summary>
        IEnumerator GrabLookPair(PieceKind a, PieceKind b, LookSeen[] seen, System.Action<bool, bool> done, bool runs = false, bool lies = false)
        {
            var at = new Vector3(-8f, 0f, 3f);
            var far = new Vector3(20f, 0f, 0f);
            var captor = SpawnRush(at, Vector3.forward, "look-captor");
            var other = SpawnRush(at + Vector3.forward * 1.15f, Vector3.back, "look-held");
            var drawn = new[] { SpawnRush(at + far, Vector3.forward, "look-captor-puppet"), SpawnRush(at + far + Vector3.forward * 1.15f, Vector3.back, "look-held-puppet") };
            foreach (var p in new[] { captor, drawn[0] }) { p.Team = Teams.White; p.SetPiece(a); }
            foreach (var p in new[] { other, drawn[1] }) { p.Team = Teams.Black; p.SetPiece(b); }
            foreach (var p in drawn) p.SetNetworkPuppet(true);
            var poses = new List<RagdollPose> { new RagdollPose { id = 1 }, new RagdollPose { id = 2 } };
            var snapshot = new RagdollSnapshot();
            uint step = 0;
            void Send()
            {
                if (step++ % 4 != 0) return;     // 30 Hz out of 120 Hz physics
                captor.CaptureNetworkPose(poses[0]);
                other.CaptureNetworkPose(poses[1]);
                for (int i = 0; i < 2; i++) { poses[i].id = (ulong)(i + 1); poses[i].hips += far; }
                if (!RagdollNetProtocol.ReadSnapshot(RagdollNetProtocol.Snapshot(77, step, step * 8, poses), 77, snapshot)) return;
                for (int i = 0; i < 2; i++) drawn[i].ApplyNetworkPose(snapshot.At(i));
            }
            string pair = ChessPieces.Name(a) + "→" + ChessPieces.Name(b);
            var screens = new[] { (captor, other), (drawn[0], drawn[1]) };

            yield return Sim(0.8f, Send);
            var own = new float[2, 2];
            for (int s = 0; s < 2; s++)
                for (int side = 0; side < 2; side++) own[s, side] = ArmLong(screens[s].Item1, side);
            Drive(captor, Vector3.zero, grab: true);
            yield return Sim(0.5f, Send);
            for (int s = 0; s < 2; s++)
                for (int side = 0; side < 2; side++)
                {
                    float off = ArmOffAhead(screens[s].Item1, side);
                    if (off > seen[s].reach) { seen[s].reach = off; seen[s].reachBy = pair; }
                }

            if (lies)
            {
                Drive(captor, Vector3.zero);
                other.Knockdown("grab-look", 4f);
                yield return Sim(0.8f, Send);
            }
            float holding = 0f;
            Drive(captor, Vector3.forward * 0.35f, grab: true);
            yield return Sim(lies ? 1.2f : 2f, () =>
            {
                if (captor.GripAgeOn(other) >= 0f) holding += Dt;
                if (holding > 0f) Drive(captor, Vector3.zero, grab: true);
                else if (lies) Drive(captor, Flat(other.bodies[(int)BodyId.Chest].position - captor.Hips.position).normalized * 0.5f, grab: true);
                Send();
            });
            bool held = holding > 0.5f;
            if (runs)
            {
                Drive(other, Vector3.forward, sprint: true);
                yield return Sim(0.9f, Send);
            }
            for (int k = 0; held && k < 4; k++)
            {
                Drive(captor, runs || k < 2 ? Vector3.zero : Vector3.back * 0.6f, grab: true);   // stands, then pulls it along
                yield return Sim(0.2f, Send);
                for (int s = 0; s < 2; s++)
                {
                    var body = DrawnPoints(screens[s].Item2, 0.012f, BodyLook);
                    float near = float.MaxValue;
                    for (int side = 0; side < 2; side++)
                    {
                        MittenOn(screens[s].Item1, side, body, out float gap, out float sunk);
                        near = Mathf.Min(near, gap);
                        if (sunk > seen[s].sunk) { seen[s].sunk = sunk; seen[s].sunkBy = pair; }
                        float longer = ArmLong(screens[s].Item1, side) / own[s, side];
                        if (longer > seen[s].longer) { seen[s].longer = longer; seen[s].longerBy = pair; }
                    }
                    if (near > seen[s].gap) { seen[s].gap = near; seen[s].gapBy = pair; }   // (the other mitten only joins it where it reaches)
                }
            }

            Drive(captor, Vector3.zero);
            yield return Sim(0.6f, Send);
            for (int s = 0; s < 2; s++)
                for (int side = 0; side < 2; side++)
                {
                    float off = ArmOffAhead(screens[s].Item1, side);
                    if (off < seen[s].back) { seen[s].back = off; seen[s].backBy = pair; }
                }
            done(held, (a == PieceKind.Pawn || captor.VisualSync.WearsPiece) && (b == PieceKind.Pawn || other.VisualSync.WearsPiece));
            yield return Clear();
        }

        /// <summary>A pawn whose pose somebody else sets (Sword Fight): a grab is drawn as it was, the calmed arms (R145) and no mitten moved.</summary>
        IEnumerator GrabLookSwordFight()
        {
            var captor = SpawnRush(new Vector3(-8f, 0f, 3f), Vector3.forward, "look-sword");
            var other = SpawnRush(new Vector3(-8f, 0f, 4.15f), Vector3.back, "look-sword-held");
            captor.Team = Teams.White;
            other.Team = Teams.Black;
            captor.SetPiece(PieceKind.Knight);
            other.SetPiece(PieceKind.Queen);
            captor.PoseOverride = _ => null;
            yield return Sim(0.8f);
            Drive(captor, Vector3.zero, grab: true);
            yield return Sim(0.5f);
            float reach = Mathf.Min(ArmOffAhead(captor, 0), ArmOffAhead(captor, 1));
            float holding = 0f;
            Drive(captor, Vector3.forward * 0.35f, grab: true);
            yield return Sim(2f, () =>
            {
                if (captor.GripAgeOn(other) >= 0f) holding += Dt;
                if (holding > 0f) Drive(captor, Vector3.zero, grab: true);
            });
            var body = DrawnPoints(other, 0.012f, BodyLook);
            MittenOn(captor, 0, body, out float left, out _);
            MittenOn(captor, 1, body, out float right, out _);
            Report("붙잡기 모습, 검술 대결은 전과 같음", reach > 40f && holding > 0.5f && Mathf.Min(left, right) > 0.05f,
                $"손을 내밀 때 팔 {reach:F0}° (전처럼 옆에 있음), 잡은 시간 {holding:F1} s, 장갑과 몸 사이 {left * 100f:F1} / {right * 100f:F1} cm (전처럼 그대로)");
            yield return Clear();
        }

        /// <summary>Degrees between a drawn arm (its stub's middle to its mitten's) and the way the pawn faces.</summary>
        static float ArmOffAhead(RagdollPawn pawn, int side)
        {
            string name = side == 0 ? "Left" : "Right";
            Vector3 way = Middle(DrawnPoints(pawn, 1f, name + "Hand")) - Middle(DrawnPoints(pawn, 1f, name + "Arm"));
            return Vector3.Angle(way, Flat(pawn.Hips.transform.forward));
        }

        /// <summary>How long a drawn arm is: from the end of its stub in the body to the middle of its mitten.</summary>
        static float ArmLong(RagdollPawn pawn, int side)
        {
            string name = side == 0 ? "Left" : "Right";
            Vector3 mitten = Middle(DrawnPoints(pawn, 1f, name + "Hand"));
            var stub = DrawnPoints(pawn, 1f, name + "Arm");
            stub.Sort((a, b) => (b - mitten).sqrMagnitude.CompareTo((a - mitten).sqrMagnitude));
            return (Middle(stub.GetRange(0, Mathf.Min(20, stub.Count))) - mitten).magnitude;
        }

        /// <summary>How far a drawn mitten is off these points of a body, and how much of its radius is in there.</summary>
        static void MittenOn(RagdollPawn pawn, int side, List<Vector3> body, out float gap, out float sunk)
        {
            var mitten = DrawnPoints(pawn, 1f, side == 0 ? "LeftHand" : "RightHand");
            Vector3 middle = Middle(mitten);
            float radius = 0f, most = 0f, centre = float.MaxValue;
            foreach (Vector3 m in mitten)
            {
                radius += (m - middle).magnitude / mitten.Count;
                most = Mathf.Max(most, (m - middle).magnitude);
            }
            foreach (Vector3 q in body) centre = Mathf.Min(centre, (q - middle).magnitude);
            gap = Mathf.Max(0f, centre - most);   // no nearer than that; found out only when it could touch
            if (gap < 0.05f)
            {
                float near = float.MaxValue;
                foreach (Vector3 q in body)
                    if ((q - middle).magnitude < most + 0.05f)
                        foreach (Vector3 m in mitten) near = Mathf.Min(near, (q - m).sqrMagnitude);
                gap = Mathf.Min(Mathf.Sqrt(near), 1f);
            }
            sunk = Mathf.Max(0f, 1f - centre / Mathf.Max(0.01f, radius));
        }

        static Vector3 Middle(List<Vector3> points)
        {
            Vector3 sum = default;
            foreach (Vector3 p in points) sum += p;
            return points.Count > 0 ? sum / points.Count : sum;
        }

        /// <summary>
        /// What is drawn of a pawn now: points on the faces that hang on these bones (by the end of their names), as its skin moves
        /// them, no farther than <paramref name="apart"/> from one another on a face.
        /// </summary>
        static List<Vector3> DrawnPoints(RagdollPawn pawn, float apart, params string[] on)
        {
            Mesh mesh = pawn.skin.sharedMesh;
            Transform[] bones = pawn.skin.bones;
            Vector3[] vertices = mesh.vertices;
            BoneWeight[] weights = mesh.boneWeights;
            Matrix4x4[] bind = mesh.bindposes;
            int[] faces = mesh.triangles;
            var ours = new bool[bones.Length];
            for (int i = 0; i < bones.Length; i++)
                foreach (string end in on) ours[i] |= bones[i] != null && bones[i].name.EndsWith(end, System.StringComparison.Ordinal);
            var moved = new Matrix4x4[bind.Length];
            for (int i = 0; i < bind.Length; i++) if (bones[i] != null) moved[i] = bones[i].localToWorldMatrix * bind[i];
            var points = new List<Vector3>();
            var place = new Vector3[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                BoneWeight w = weights[i];
                if (!ours[w.boneIndex0]) continue;
                Vector3 v = vertices[i];
                place[i] = moved[w.boneIndex0].MultiplyPoint3x4(v) * w.weight0 + moved[w.boneIndex1].MultiplyPoint3x4(v) * w.weight1
                           + moved[w.boneIndex2].MultiplyPoint3x4(v) * w.weight2 + moved[w.boneIndex3].MultiplyPoint3x4(v) * w.weight3;
                points.Add(place[i]);
            }
            for (int f = 0; f + 2 < faces.Length; f += 3)
            {
                int i = faces[f], j = faces[f + 1], k = faces[f + 2];
                if (!ours[weights[i].boneIndex0] || !ours[weights[j].boneIndex0] || !ours[weights[k].boneIndex0]) continue;
                Vector3 a = place[i], b = place[j], c = place[k];
                int parts = Mathf.CeilToInt(Mathf.Max((a - b).magnitude, Mathf.Max((b - c).magnitude, (c - a).magnitude)) / apart);
                for (int u = 0; parts > 1 && u <= parts; u++)
                    for (int v = 0; u + v <= parts; v++) points.Add((a * u + b * v + c * (parts - u - v)) / parts);
            }
            return points;
        }
    }
}
