using System;
using ChessFight.Gameplay;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using T = ChessFight.PawnRush.RoyalKitchenTimes;

namespace ChessFight.PawnRush
{
    // K3, the kitchen's eleven cooks as the user's Tripo pieces (R1097 follow-up, 2026-12-15; the user: "4명으로 해서 리깅
    // 모델링까지 전부 완벽하게 구현해"): rook, knight, bishop and king, lightened, rigged and given one clip per role in
    // ArtSource/PawnRush/RoyalKitchenModels/rk_k3_tripo_cooks.py (the roles: rk_k3_cook_roles.py) ->
    // Resources/RoyalKitchen/Models/K3/K3_cook_<role>.fbx. The queen was not made, so the saucier is a knight.
    //
    // 12-15 rework (the user, with three Play pictures: "아직 기물마다 어색한 동작이 많고 기물 색 이음매나 이런 부분이
    // 자연스럽지 않아"): the cooks no longer mime at the builder's devices from where the builder stood them. Each works a
    // real thing with both hands, and stands where he can reach it (CookPlaces; the builder's cooks have no colliders, so
    // only the models move):
    //   washer   a plate and a brush over his own tub (the tub stands in his FBX)        4 s loop
    //   scrubber the crank wheel's rim, hand over hand; the wheel (K1 rk_k1_crank_wheel) turns with the drums (CrankWheel)
    //   pump     the rope off the drum on the pump's axle (K1 rk_k1_pump_drum / _post), hauled as the handle rises
    //   chopper  his cleaver through the leeks between the bowls, on his knife's strokes (on a step in his FBX)
    //   board    a knife on his own block; watches his board's trip (his chest turns after it: BoardWatch)
    //   saucier  his own pan on his own stove, tossed on the big pans' beat
    //   keeper   a long poker raking the hearth's embers                                  4.8 s loop
    // Props and stands come in each cook's FBX (painted from the kitchen's library); the devices' grey hands and arms (the
    // pump hand's, the choppers', the board carriers') stop drawing. The cooks never glow (12-16, the user: "기물이
    // 빛나는데 빛나게 하지마"): the pump hand's, the board carriers' and the crank handle's warnings are not put on them
    // (no Hang.warn here); the devices' own models still show theirs.
    //
    // The clips are sampled, not played: KitchenCook reads the kitchen's device clock (ObstacleClock, the one the movers
    // read, so it stays in step online too) and picks the clip time from the device each cook works.
    public sealed partial class RoyalKitchenDressing
    {
        static readonly Hang[] K3Cooks =
        {
            new Hang { zone = K3, model = "K3_cook_washer", on = "RK plate washer", covers = new[] { "RK cooks" } },
            new Hang { zone = K3, model = "K3_cook_scrubber", on = "RK pot scrubber" },
            new Hang
            {
                zone = K3, model = "K3_cook_pump", on = "RK pump hand", under = "RK pump",
                covers = new[] { "RK pump hand's hand", "RK pump hand's arm" },
            },
            Chopper(1), Chopper(2), Chopper(3), Chopper(4),
            Board(1), Board(2),
            new Hang { zone = K3, model = "K3_cook_saucier", on = "RK saucier" },
            new Hang { zone = K3, model = "K3_cook_keeper", on = "RK hearth keeper" },
        };

        static Hang Chopper(int i) => new Hang
        {
            zone = K3, model = "K3_cook_chopper", on = "RK chopper " + i, under = "RK chopper " + i + " knife",
            // not warn: ChopperKnife paints this arm Wood at rest (it was built Figure), so a watch would read it as warned all
            // the time (12-15 Play pictures: four orange choppers); the cleaver's handle model (K2) shows the knife's warning
            covers = new[] { "RK chopper's arm" },
        };

        static Hang Board(int i) => new Hang
        {
            zone = K3, model = "K3_cook_board", on = "RK board chopper " + i, under = "RK carried board " + i,
            covers = new[] { "RK board chopper's hand" },
        };

        // The role of each cook (the builder's names), what it reads, and where he stands: a point of the kitchen (the
        // builder's coordinates; y is the step a chopper stands on). rk_k3_cook_roles.PLACES holds the same numbers - the
        // clips were made there. The facings stay the builder's.
        static readonly (string host, KitchenCook.Role role, int index, string piece, Vector3 place)[] CookRoles =
        {
            ("RK plate washer", KitchenCook.Role.Washer, 0, "Rook", new Vector3(-23f, 0f, 15f)),
            ("RK pot scrubber", KitchenCook.Role.Scrubber, 0, "Knight", new Vector3(-23.9f, 0f, 39.5f)),
            ("RK pump hand", KitchenCook.Role.Pump, 0, "Rook", new Vector3(-24.8f, 0f, 53.85f)),
            ("RK chopper 1", KitchenCook.Role.Chopper, 0, "Bishop", new Vector3(-22.48f, 1.8f, 70.6f)),
            ("RK chopper 2", KitchenCook.Role.Chopper, 1, "Bishop", new Vector3(-10.47f, 1.8f, 70.6f)),
            ("RK chopper 3", KitchenCook.Role.Chopper, 2, "Bishop", new Vector3(1.39f, 1.8f, 70.6f)),
            ("RK chopper 4", KitchenCook.Role.Chopper, 3, "Bishop", new Vector3(13.34f, 1.8f, 70.6f)),
            ("RK board chopper 1", KitchenCook.Role.Board, 0, "Bishop", new Vector3(21.5f, 0f, 73f)),
            ("RK board chopper 2", KitchenCook.Role.Board, 1, "Bishop", new Vector3(26.5f, 0f, 74.5f)),
            ("RK saucier", KitchenCook.Role.Saucier, 0, "Knight", new Vector3(24f, 0f, 84f)),
            ("RK hearth keeper", KitchenCook.Role.Keeper, 0, "King", new Vector3(20f, 0f, 97f)),
        };

        static readonly Action<RoyalKitchenDressing> K3CookMotion = d =>
        {
            int n = 0;
            foreach (var (host, role, index, piece, place) in CookRoles)
            {
                string fbx = "K3_cook_" + role.ToString().ToLowerInvariant();
                foreach (var h in d.FindAll(host))
                {
                    var pivot = ModelOn(h, fbx);
                    var model = pivot != null && pivot.childCount > 0 ? pivot.GetChild(0) : null;
                    if (model == null) continue;
                    pivot.position = d.Kitchen.TransformPoint(place);
                    var body = Resources.Load<Material>(MaterialFolder + "RK_Cook_" + piece);
                    foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                        if (body != null) r.sharedMaterial = body;
                    var clip = Clip(K3, fbx);
                    if (clip == null) { Debug.LogWarning("[왕궁 주방 입히기] 요리사 동작 없음: " + fbx); continue; }
                    model.gameObject.AddComponent<KitchenCook>().Configure(d, role, index, clip);
                    n++;
                }
            }
            Debug.Log("[왕궁 주방 입히기] Tripo 요리사 " + n + "명 · 장치 시계에 맞춘 동작");
        };

        // The crank (K1): the scullery model's own stand (wheel, gears, frame, shaft in one piece) is switched off; the split
        // stand stands and the wheel with its gear turns with the drums.
        const string CrankStandWhole = "RK crank stand (wheel, gears, frame, shaft)";
        static readonly Vector3 CrankCentre = new Vector3(-25.6f, 2.9f, 39.5f);

        static readonly Action<RoyalKitchenDressing> K1CrankWheel = d =>
        {
            int off = 0, turning = 0;
            var scullery = ModelOn(d.Kitchen, "rk_k1_scullery");
            if (scullery != null)
                foreach (var t in scullery.GetComponentsInChildren<Transform>(true))
                    if (t.name == CrankStandWhole) { t.gameObject.SetActive(false); off++; }
            var wheel = ModelOn(d.Kitchen, "rk_k1_crank_wheel");
            if (wheel != null)
            {
                wheel.gameObject.AddComponent<CrankWheel>().Configure(CrankCentre);
                turning++;
            }
            Debug.Log("[왕궁 주방 입히기] 크랭크: 통째 받침대 끔 " + off + "개 · 드럼 따라 도는 바퀴 " + turning + "개");
        };

        static AnimationClip Clip(string zone, string fbx)
        {
            foreach (var c in Resources.LoadAll<AnimationClip>(ModelFolder + zone + "/" + fbx))
                if (!c.name.StartsWith("__preview__", StringComparison.Ordinal)) return c;
            return null;
        }

        // The crank wheel's model pivot (a child of the kitchen): turned about the wheel's axle (the kitchen's x through
        // `centre`) by KitchenCook.WheelAngle - the angle the scrubber's clip is sampled at, so his hands stay on the rim.
        public sealed class CrankWheel : MonoBehaviour
        {
            Vector3 restPos, centre;
            Quaternion restRot;

            public void Configure(Vector3 kitchenCentre)
            {
                restPos = transform.localPosition;
                restRot = transform.localRotation;
                centre = kitchenCentre;
            }

            void LateUpdate()
            {
                var q = Quaternion.AngleAxis(KitchenCook.WheelAngle(ObstacleClock.Now), Vector3.right);
                transform.localRotation = q * restRot;
                transform.localPosition = centre + q * (restPos - centre);
            }
        }

        // On a cook model (the FBX root): evaluates its one clip each frame at the time its device gives.
        public sealed class KitchenCook : MonoBehaviour
        {
            public enum Role { Washer, Scrubber, Pump, Chopper, Board, Saucier, Keeper }

            // The crank wheel turns WheelPerDrum degrees for each degree the drums turn (a 6.4 s run: about 330); the
            // scrubber's clip is WheelStep degrees of it (two hand-over-hand strokes). rk_k3_cook_roles: WHEEL_PER_DRUM,
            // WHEEL_STEP.
            public const float WheelPerDrum = 1.5f, WheelStep = 90f;
            const float WasherLoop = 4f, KeeperLoop = 4.8f;
            // How much of the turn to his board the board cook's chest takes while he watches it, and how fast it follows.
            const float BoardTurn = .85f, BoardTurnMax = 55f, TurnRate = 5f;

            public static float WheelAngle(double t) => WheelPerDrum * T.DrumTurn(t);

            Role role;
            int index;
            AnimationClip clip;
            PlayableGraph graph;
            AnimationClipPlayable playable;
            Transform chest, board;
            float yaw;

            public void Configure(RoyalKitchenDressing dressing, Role r, int i, AnimationClip c)
            {
                role = r;
                index = i;
                clip = c;
                chest = Find(transform, "Chest");
                if (r == Role.Board)
                {
                    var found = dressing.FindAll("RK carried board " + (i + 1));
                    board = found.Count > 0 ? found[0] : null;
                }
                var animator = GetComponent<Animator>() ?? gameObject.AddComponent<Animator>();
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                graph = PlayableGraph.Create("RK cook " + r);
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                var output = AnimationPlayableOutput.Create(graph, "cook", animator);
                playable = AnimationClipPlayable.Create(graph, clip);
                playable.SetApplyFootIK(false);
                output.SetSourcePlayable(playable);
                graph.Play();
            }

            void OnDestroy()
            {
                if (graph.IsValid()) graph.Destroy();
            }

            void LateUpdate()
            {
                if (!graph.IsValid()) return;
                double t = ObstacleClock.Now;
                float len = clip.length;
                float at;
                float want = 0f;
                switch (role)
                {
                    case Role.Washer: at = Mod(t, WasherLoop); break;
                    case Role.Keeper: at = Mod(t, KeeperLoop); break;
                    // by the wheel's angle: still while the drums stop, backwards while they roll back
                    case Role.Scrubber: at = Mod(WheelAngle(t) / WheelStep, 1.0) * len; break;
                    case Role.Pump: at = Mod(t, T.PumpCycle); break;               // the clip is one handle cycle
                    case Role.Chopper: at = Mod(t - T.ChopAt[index], T.ChopCycle); break;
                    case Role.Board:
                        at = Mod(t - T.BoardAt[index], T.BoardCycle);
                        if (board != null)
                            want = Vector3.SignedAngle(Flat(Facing), Flat(board.position - transform.position), Vector3.up)
                                   * BoardTurn * BoardWatch(at);
                        break;
                    case Role.Saucier: at = Mod(t, T.TossEvery); break;            // one big pan tosses every TossEvery
                    default: at = 0f; break;
                }
                playable.SetTime(Mathf.Clamp(at, 0f, len));
                graph.Evaluate(0f);
                yaw = Mathf.Lerp(yaw, Mathf.Clamp(want, -BoardTurnMax, BoardTurnMax), 1f - Mathf.Exp(-TurnRate * Time.deltaTime));
                if (chest != null && Mathf.Abs(yaw) > .01f) chest.rotation = Quaternion.AngleAxis(yaw, Vector3.up) * chest.rotation;
            }

            // 0 at his block, 1 while he watches his board go (rk_k3_cook_roles.board: up from the block 2.0 - 2.6 s, back
            // down to it 9.2 - 10 s)
            static float BoardWatch(float u) => Smooth((u - 2.2f) / .7f) * (1f - Smooth((u - 8.9f) / .7f));

            static float Smooth(float k)
            {
                k = Mathf.Clamp01(k);
                return k * k * (3f - 2f * k);
            }

            // the builder's cook it hangs on (its pivot's parent): his facing
            Vector3 Facing => transform.parent != null && transform.parent.parent != null ? transform.parent.parent.forward : transform.forward;

            static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward; }

            static float Mod(double a, double b) => (float)(a - b * Math.Floor(a / b));

            static Transform Find(Transform t, string name)
            {
                if (t.name == name) return t;
                for (int i = 0; i < t.childCount; i++)
                {
                    var f = Find(t.GetChild(i), name);
                    if (f != null) return f;
                }
                return null;
            }
        }
    }
}
