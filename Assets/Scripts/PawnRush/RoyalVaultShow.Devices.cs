using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;
using R = ChessFight.Network.RoyalVaultRules;
using N = ChessFight.PawnRush.RoyalVaultBuilder.Names;

namespace ChessFight.PawnRush
{
    // The clock devices (FX doc D1, D2, D4 - D13): each moment found from the shared clock between the last frame's time and
    // this one's (a rising edge of a Rules function), so every PC plays it at the same moment; the effects ride or sit at
    // the device's own objects (found by the builder's names). The design review's picks: dust where a thing lands or
    // stops, never sparks over a landing edge; the wind shown by the gold dust it carries; the board's grit with its
    // official warning, never instead of it.
    public sealed partial class RoyalVaultShow
    {
        sealed class Piston { public Transform sleeve; public int k, side; }
        sealed class Gem { public Transform root, stone; public TrailRenderer trail; public int i; }
        sealed class Coin { public Transform root; public Loop spin; public int i; }
        sealed class Hammer { public Transform root, head; public TrailRenderer trail; public int i; }
        sealed class Drawer { public Transform root; public int f, r; }
        sealed class RoofDrawer { public Transform root; public int i; }
        sealed class Wind { public VaultWindJet jet; public Collider box; public Loop blow; public int i; }
        sealed class Tile { public Transform root; public int file, rank; }

        readonly List<Piston> pistons = new List<Piston>();
        readonly List<Gem> gems = new List<Gem>();
        readonly List<Coin> coins = new List<Coin>();
        readonly List<Hammer> hammers = new List<Hammer>();
        readonly List<Drawer> drawers = new List<Drawer>();
        readonly List<RoofDrawer> roofDrawers = new List<RoofDrawer>();
        readonly List<Wind> winds = new List<Wind>();
        readonly List<Tile> tiles = new List<Tile>();
        readonly List<Loop> lanterns = new List<Loop>();
        VaultScales scales;
        Loop creak;
        float lastRoll, lastPitch;
        Transform door, doorGlow, rampRolls;
        RollingSpawner rolls;
        MaterialPropertyBlock doorBlock;
        readonly Dictionary<Transform, int> rollKind = new Dictionary<Transform, int>();
        readonly HashSet<Transform> sunk = new HashSet<Transform>();
        readonly HashSet<AudioSource> swapped = new HashSet<AudioSource>();
        readonly HashSet<Transform> rollsSwapped = new HashSet<Transform>();
        readonly List<AudioSource> rollSources = new List<AudioSource>();
        float rollsLookAt, archGlintAt;
        bool exitedBefore;

        int SetupDevices()
        {
            for (int k = 0; k <= 12; k++)
                foreach (int side in new[] { -1, 1 })
                {
                    var s = Find(N.CoinPiston(k, side) + " sleeve");
                    if (s != null) pistons.Add(new Piston { sleeve = s, k = k, side = side });
                }
            var gemTint = new[] { new Color(1f, .35f, .4f, .25f), new Color(.4f, 1f, .6f, .25f), new Color(.9f, .95f, 1f, .25f) };
            for (int i = 0; i < R.GemCount; i++)
            {
                var root = Find(N.Gem(i));
                if (root == null) continue;
                var stone = FindUnder(root, N.GemStone) ?? root;
                gems.Add(new Gem { root = root, stone = stone, trail = Trail(stone, .25f, .5f, gemTint[i % gemTint.Length]), i = i });
            }
            for (int i = 0; i < R.BridgeCoinCount; i++)
            {
                var root = Find(N.BridgeCoin(i));
                if (root == null) continue;
                coins.Add(new Coin { root = root, i = i, spin = AddLoop(transform, Vector3.zero, "RvBridgeSpin", 3f, 18f, i, false) });
                if (coins[coins.Count - 1].spin != null) coins[coins.Count - 1].spin.a.transform.position = root.position + Vector3.down * .5f;
            }
            for (int i = 0; i < 2; i++)
            {
                var root = Find(N.Hammer(i));
                if (root == null) continue;
                var head = FindUnder(root, N.HammerHead) ?? root;
                hammers.Add(new Hammer { root = root, head = head, trail = Trail(head, .18f, 1.2f, new Color(1f, .9f, .7f, .2f)), i = i });
                var axle = AddLoop(transform, Vector3.zero, "RvHammerAxle", 3f, 20f, i);
                if (axle != null) axle.a.transform.position = root.position;
            }
            for (int f = 0; f < R.ClimbFiles; f++)
                for (int r = 0; r < R.ClimbRows; r++)
                {
                    var root = Find(N.ClimbDrawer(f, r));
                    if (root != null) drawers.Add(new Drawer { root = root, f = f, r = r });
                }
            for (int i = 0; i < 3; i++)
            {
                var root = Find(N.RoofDrawer(i));
                if (root != null) roofDrawers.Add(new RoofDrawer { root = root, i = i });
            }
            for (int i = 0; i < 2; i++)
            {
                var root = Find(N.WindJet(i));
                if (root == null || !root.TryGetComponent<VaultWindJet>(out var jet)) continue;
                var w = new Wind { jet = jet, box = root.GetComponent<Collider>(), i = i };
                w.blow = AddLoop(transform, Vector3.zero, "RvWindBlow", 3f, 18f, i, false);
                if (w.blow != null) w.blow.a.transform.position = root.position;
                winds.Add(w);
            }
            scales = GetComponentInChildren<VaultScales>(true);
            if (scales != null)
            {
                creak = AddLoop(scales.transform, Vector3.up * 3f, "RvScaleCreak", 3f, 18f, 0, false);
                lastRoll = scales.Roll;
                lastPitch = scales.Pitch;
            }
            door = Find(N.VaultDoor);
            if (door != null) DoorGlow();
            for (int file = 1; file <= R.BoardFiles; file++)
                for (int rank = 1; rank <= R.BoardRanks; rank++)
                {
                    if (!R.BoardTileRank(rank)) continue;
                    var root = Find(N.BoardTile(file, rank));
                    if (root != null) tiles.Add(new Tile { root = root, file = file, rank = rank });
                }
            rampRolls = Find(N.RampRolls);
            rolls = rampRolls != null ? rampRolls.GetComponent<RollingSpawner>() : null;
            Lanterns();
            return pistons.Count + gems.Count + coins.Count + hammers.Count + drawers.Count + roofDrawers.Count + winds.Count
                   + (scales != null ? 1 : 0) + (door != null ? 1 : 0) + tiles.Count;
        }

        TrailRenderer Trail(Transform on, float time, float width, Color colour)
        {
            var go = new GameObject("Vault trail");
            go.transform.SetParent(on, false);
            var t = go.AddComponent<TrailRenderer>();
            t.time = time;
            t.minVertexDistance = .1f;
            t.widthMultiplier = width;
            t.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(colour, 0f), new GradientColorKey(colour, 1f) },
                      new[] { new GradientAlphaKey(colour.a, 0f), new GradientAlphaKey(0f, 1f) });
            t.colorGradient = g;
            t.sharedMaterial = Additive(dotTex, Color.white);
            t.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            t.receiveShadows = false;
            t.emitting = false;
            return t;
        }

        void Lanterns()
        {
            var text = Resources.Load<TextAsset>("RoyalVault/Models/Coins/rv_forecourt_lamps");
            if (text == null) return;
            int n = 0;
            foreach (var line in text.text.Split('\n'))
            {
                var p = line.Trim().Split(' ');
                if (p.Length < 3 || !float.TryParse(p[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float x)
                    || !float.TryParse(p[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float y)
                    || !float.TryParse(p[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float z)) continue;
                var l = AddLoop(transform, Vector3.zero, "RvLantern", 1f, 7f, n++);
                if (l != null) { l.a.transform.position = At(x, y, z); lanterns.Add(l); }
            }
        }

        // The warm light that leaks from behind the round door while it stands open (concept 03). R1003 (12-04, the user
        // with a picture of the open doorway: "여기 빛을 꽉 채워줘"): the soft dot faded to nothing well inside the bigger
        // opening (DoorOpeningRadius 3.2) - now a disc even out to DoorGlowSolid of its radius (a little brighter in the
        // middle) and only then fading, DoorGlowOver wider than the opening so the wall's bore hides its rim from every
        // side.
        const float DoorGlowOver = 1.6f, DoorGlowSolid = .82f;
        static Texture2D doorGlowTex;

        static Texture2D DoorGlowTexture()
        {
            if (doorGlowTex != null) return doorGlowTex;
            const int S = 128;
            doorGlowTex = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Vault door glow" };
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float dx = (x + .5f) / S * 2f - 1f, dy = (y + .5f) / S * 2f - 1f, d = Mathf.Sqrt(dx * dx + dy * dy);
                    float rim = Mathf.Clamp01((1f - d) / (1f - DoorGlowSolid));
                    float a = (.8f + .2f * Mathf.Clamp01(1f - d / DoorGlowSolid)) * rim * rim * (3f - 2f * rim);
                    doorGlowTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            doorGlowTex.Apply();
            return doorGlowTex;
        }

        void DoorGlow()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "Vault door glow";
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            go.transform.position = DoorCentre() + Dir(Vector3.forward) * .8f;
            go.transform.rotation = frame.rotation;   // faces -z: toward the runners
            go.transform.localScale = Vector3.one * (2f * ((float)R.DoorOpeningRadius + DoorGlowOver));
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = Additive(DoorGlowTexture(), new Color(1f, .851f, .627f) * 2f);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            doorGlow = go.transform;
            doorBlock = new MaterialPropertyBlock();
        }

        Vector3 DoorCentre() => At(0, R.Finale + R.DoorCentreAbove, R.DoorZ);

        // ------------------------------------------------------------------ the moments

        void Devices(double t0, double t1)
        {
            // D1 pistons: the bottom of the stroke - a soft hydraulic thump and a little dust at the sleeve's top
            foreach (var p in pistons)
            {
                double a0 = R.TowerTop(p.k, p.side, t0) - R.TowerTop(p.k, p.side, t0 - .05), a1 = R.TowerTop(p.k, p.side, t1) - R.TowerTop(p.k, p.side, t1 - .05);
                if (a0 < 0 && a1 >= 0)
                {
                    var top = SleeveTop(p.sleeve);
                    Play("RvPistonThump", top, 2f, 16f);
                    Dust(top, 8, .45f, .6f);
                }
            }
            // D2 gems: a whoosh through the bottom of the swing, the chain's creak at each end
            foreach (var g in gems)
            {
                double s0 = R.GemAngle(g.i, t0), s1 = R.GemAngle(g.i, t1);
                if ((s0 < 0) != (s1 < 0)) Play("RvGemWhoosh", g.stone.position, 4f, 30f);
                double v0 = s0 - R.GemAngle(g.i, t0 - .05), v1 = s1 - R.GemAngle(g.i, t1 - .05);
                if ((v0 < 0) != (v1 < 0)) Play("RvGemChain", g.root.position, 3f, 22f, 1f, .8f);
            }
            // D4 bridge coins: a bell as the lamp warns, the unlock and gears as they start, the clank and dust as they stop (the
            // three move together: one sound each, at their middle)
            int starts = 0, stops = 0, warns = 0;
            Vector3 startAt = Vector3.zero, stopAt = Vector3.zero, warnAt = Vector3.zero;
            foreach (var c in coins)
            {
                bool still0 = R.BridgeCoinStill(c.i, t0), still1 = R.BridgeCoinStill(c.i, t1);
                var at = c.root.position;
                if (still0 && !still1) { starts++; startAt += at; }
                if (!still0 && still1) { stops++; stopAt += at; Dust(at + Vector3.down * .3f, 14, 4.2f, .9f); }
                if (still1 && R.BridgeCoinTurnsIn(c.i, t0) > .6 && R.BridgeCoinTurnsIn(c.i, t1) <= .6) { warns++; warnAt += at; }
                if (!still1 && System.Math.Floor(t1 * 10) != System.Math.Floor(t0 * 10))   // gear sparks under the turning coin, ten times a second
                    Sparks(at + Vector3.down * .6f + Random.insideUnitSphere * .8f, Vector3.down, 2, 1.5f);
            }
            if (starts > 0) Play("RvBridgeStart", startAt / starts, 4f, 30f);
            if (stops > 0) Play("RvBridgeStop", stopAt / stops, 4f, 30f);
            if (warns > 0) Play("RvBridgeWarn", warnAt / warns + Vector3.up, 3f, 26f);
            // D5 hammers: a heavy whoosh as each head passes the bottom
            foreach (var h in hammers)
            {
                double a0 = R.HammerAngle(h.i, t0), a1 = R.HammerAngle(h.i, t1);
                if (a1 < a0) Play("RvHammerWhoosh", h.head.position, 4f, 30f);
            }
            // D6 drawer face: a nervous rattle as its lamp warns, the thunk and a puff as it punches out
            foreach (var d in drawers)
            {
                var at = d.root.position + Dir(Vector3.back) * .2f;
                if (!R.ClimbCellWarn(d.f, d.r, t0) && R.ClimbCellWarn(d.f, d.r, t1)) Play("RvDrawerRattle", at, 2f, 16f, 1f, .7f);
                if (!R.ClimbCellPunching(d.f, d.r, t0) && R.ClimbCellPunching(d.f, d.r, t1))
                {
                    Play("RvDrawerPunch", at, 3f, 24f);
                    for (int i = 0; i < 7; i++)
                        Emit(dust, at + Random.insideUnitSphere * .3f, Dir(Vector3.back) * Random.Range(.4f, 1.2f) + Random.insideUnitSphere * .3f,
                             Random.Range(.2f, .35f), Random.Range(.6f, 1f), Color.white);
                }
            }
            // D7 roof drawers: the warning rattle, the slide out, the slam (dust, a few coins thrown out over the pit), the slide in
            foreach (var d in roofDrawers)
            {
                double o0 = R.DrawerOut(d.i, t0), o1 = R.DrawerOut(d.i, t1);
                var at = d.root.position;
                if (!R.DrawerWarn(d.i, t0) && R.DrawerWarn(d.i, t1)) Play("RvDrawerRattle", at, 3f, 22f, .85f);
                if (o0 <= 0 && o1 > 0) Play("RvRoofSlide", at, 4f, 26f);
                if (o0 < .999 && o1 >= .999)
                {
                    Play("RvRoofSlam", at, 4f, 32f);
                    Dust(at, 12, .8f, 1.2f);
                    var outward = Dir(new Vector3(-(float)R.DrawerSide[d.i], 0f, 0f));
                    for (int i = 0; i < 4; i++)
                        Emit(gold, at + Vector3.up * .6f, (outward * Random.Range(2f, 3.5f) + Vector3.up * Random.Range(2f, 3f)), .14f, Random.Range(.9f, 1.3f), Color.white);
                }
                if (o0 >= .999 && o1 < .999) Play("RvRoofSlide", at, 4f, 26f, .92f, .8f);
            }
            // D8 wind: the hiss and white steam at the vents as the lamps warn; the blast's own sound and gold dust carried by it
            foreach (var w in winds)
            {
                if (!R.WindWarning(w.i, t0) && R.WindWarning(w.i, t1)) { Play("RvWindWarn", Upwind(w), 3f, 22f); Steam(w); }
                if (R.WindBlowing(w.i, t1)) Carry(w, (float)(t1 - t0));
            }
            // D11 door: the countdown's ticks (the last higher), the unlocking, the swing open, the swing shut, the boom and dust
            // as it shuts, the locking
            if (door != null)
            {
                int c0 = R.DoorCountdown(t0), c1 = R.DoorCountdown(t1);
                var centre = DoorCentre();
                if (c1 > 0 && c1 != c0) Play("RvDoorTick", centre + Vector3.up * 3f, 4f, 30f, c1 == 1 ? 1.25f : 1f);
                // R1003 (12-04, the user: "사운드도 모델에 맞게 금고실 문 같은 컨셉으로 사운드 교체해"): a bank vault door's
                // sounds on the hinged leaf's own motion (ElevenLabs takes, Sound/door_sfx.py), each started where its beat falls:
                // RvDoorUnlock (the wheel's ratchet, then the bolts drawn: its clunk DoorUnlockHitAt in) as the bolts start to
                // draw in; RvDoorOpen (a huge hinge's groan) as the leaf starts swinging open, RvDoorClose (the same groan,
                // another take) as it starts swinging shut; RvDoorShut (the boom, DoorShutBoomAt in) as the leaf is home;
                // RvDoorLock (the bolts shot home, DoorLockClackAt in, then the wheel spun back) as the bolts are out. All
                // from the opening's centre. The dust at the leaf's foot.
                double d0 = R.DoorOpen(t0), d1 = R.DoorOpen(t1);
                var foot = At(0, R.Finale + .3, R.DoorWallZ0 - .6);
                double shut = 2 * R.DoorSwing + R.DoorOpenHold;
                if (Passes(t0, t1, -R.DoorUnlock * DoorBoltShare - DoorUnlockHitAt)) Play("RvDoorUnlock", centre, 4f, 30f);
                if (Passes(t0, t1, 0)) Play("RvDoorOpen", centre, 5f, 36f);
                if (Passes(t0, t1, R.DoorSwing + R.DoorOpenHold)) Play("RvDoorClose", centre, 5f, 36f);
                if (Passes(t0, t1, shut - DoorShutBoomAt)) Play("RvDoorShut", centre, 5f, 40f);
                if (Passes(t0, t1, shut + R.DoorLock * DoorBoltShare - DoorLockClackAt)) Play("RvDoorLock", centre, 4f, 30f);
                if (d0 <= 0 && d1 > 0) Dust(foot, 16, 2.8f, 1f);
                if (d0 > 0 && d1 <= 0) Dust(foot, 24, 3.4f, 1.2f);
            }
            // D12 board: the tiles that warn, open and shut this frame - one sound each at their middle, grit and dust at each
            Tiles(t0, t1);
            // D13 the arch: glints round it, and a gold burst and a chime when this player passes under it
            Arch();
        }

        // A sleeve's top from its mesh (its renderer is off under the coin field's model, and a switched-off renderer's
        // bounds are not to be trusted).
        static Vector3 SleeveTop(Transform sleeve)
        {
            if (!sleeve.TryGetComponent<MeshFilter>(out var mf) || mf.sharedMesh == null) return sleeve.position;
            var b = mf.sharedMesh.bounds;
            return sleeve.TransformPoint(new Vector3(b.center.x, b.max.y, b.center.z));
        }

        // R1003: where the door takes' beats fall (s into the clip, measured by Sound/door_sfx.py): RvDoorUnlock's loudest
        // clunk, RvDoorShut's boom, RvDoorLock's clack. DoorBoltShare: the part of DoorUnlock / DoorLock the bolts travel
        // in (RoyalVaultRules.DoorBoltsIn: the last 0.6 of the unlocking, the first 0.6 of the locking).
        const double DoorUnlockHitAt = .21, DoorShutBoomAt = .07, DoorLockClackAt = .02, DoorBoltShare = .6;

        // R1003: the leaf model's handle wheel and bolts (RvVaultDoor's "RV9 door wheel" and "RV9 door bolt 1".."10", in the
        // leaf root's frame), posed from the clock after the leaf has moved: the wheel turned DoorWheelTurn (unlocking
        // anticlockwise as the balcony sees it) about the leaf's axis through the opening's centre, each bolt drawn in
        // DoorBoltsIn x DoorBoltTravel towards that centre (rv_vault_leaf_model.py's slots are that long). Looked for every
        // half second until the dressing has put the model on; without it (the grey box) nothing turns.
        sealed class DoorPart { public Transform t; public Vector3 pos, inward; public Quaternion rot; }
        DoorPart doorWheel;
        readonly List<DoorPart> doorBolts = new List<DoorPart>();
        float doorPartsLookAt;
        const string DoorWheelModel = "RV9 door wheel", DoorBoltModel = "RV9 door bolt ";
        const float DoorBoltTravel = .32f;

        static Vector3 DoorLeafCentre() => new Vector3(-(float)R.DoorHingeX, (float)R.DoorCentreAbove, 0f);

        void DoorLate()
        {
            if (door == null) return;
            if (doorWheel == null && Time.time >= doorPartsLookAt) FindDoorParts();
            if (doorWheel == null || doorWheel.t == null) return;
            double now = ObstacleClock.Now;
            var centre = DoorLeafCentre();
            var turn = Quaternion.AngleAxis(-(float)(R.DoorWheelTurn(now) % 1.0 * 360.0), Vector3.forward);
            PoseDoorPart(doorWheel, centre + turn * (doorWheel.pos - centre), turn * doorWheel.rot);
            float drawn = (float)R.DoorBoltsIn(now) * DoorBoltTravel;
            foreach (var bolt in doorBolts)
                if (bolt.t != null) PoseDoorPart(bolt, bolt.pos + bolt.inward * drawn, bolt.rot);
        }

        void PoseDoorPart(DoorPart p, Vector3 pos, Quaternion rot) => p.t.SetPositionAndRotation(door.TransformPoint(pos), door.rotation * rot);

        DoorPart DoorPartOf(Transform t) => new DoorPart { t = t, pos = door.InverseTransformPoint(t.position), rot = Quaternion.Inverse(door.rotation) * t.rotation };

        void FindDoorParts()
        {
            doorPartsLookAt = Time.time + .5f;
            var wheel = FindUnder(door, DoorWheelModel);
            if (wheel == null) return;
            doorWheel = DoorPartOf(wheel);
            var centre = DoorLeafCentre();
            for (int i = 1; i <= 16; i++)
            {
                var b = FindUnder(door, DoorBoltModel + i);
                if (b == null) continue;
                var part = DoorPartOf(b);
                var mesh = b.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null ? mf.sharedMesh.bounds.center : Vector3.zero;
                var mid = door.InverseTransformPoint(b.TransformPoint(mesh));
                var outward = new Vector3(mid.x - centre.x, mid.y - centre.y, 0f);
                part.inward = outward.sqrMagnitude > 1e-6f ? -outward.normalized : Vector3.zero;
                doorBolts.Add(part);
            }
        }

        // Whether the clock step t0 -> t1 passes `phase` s into the door's period (any period; phase may be negative).
        static bool Passes(double t0, double t1, double phase) =>
            System.Math.Floor((t1 - phase) / R.DoorPeriod) > System.Math.Floor((t0 - phase) / R.DoorPeriod);

        Vector3 Upwind(Wind w)
        {
            if (w.box == null) return w.jet.transform.position;
            var b = w.box.bounds;
            var way = w.jet.Way.normalized;
            return b.center - way * Mathf.Abs(Vector3.Dot(b.extents, new Vector3(Mathf.Abs(way.x), Mathf.Abs(way.y), Mathf.Abs(way.z))));
        }

        void Steam(Wind w)
        {
            var from = Upwind(w);
            var way = w.jet.Way.normalized;
            for (int i = 0; i < 10; i++)
            {
                var at = from + new Vector3(0f, Random.Range(-1f, 1f), 0f) + Vector3.Cross(way, Vector3.up) * Random.Range(-2.5f, 2.5f);
                Emit(steam, at, way * Random.Range(.6f, 1.4f) + Vector3.up * .2f, Random.Range(.3f, .5f), Random.Range(.5f, .8f), Color.white);
            }
        }

        // About forty gold motes a second, blown across the walk at the wind's speed.
        void Carry(Wind w, float dt)
        {
            int n = Mathf.Min(6, Mathf.RoundToInt(40f * dt + Random.value * .5f));
            if (n <= 0) return;
            var from = Upwind(w);
            var way = w.jet.Way.normalized;
            float speed = (float)R.WindDrift * 1.6f;   // a little ahead of a carried pawn: the gold leads the push
            var across = Vector3.Cross(way.normalized, Vector3.up);
            float lifeAcross = 6.5f / speed;
            for (int i = 0; i < n; i++)
            {
                var at = from + across * Random.Range(-2.6f, 2.6f) + Vector3.up * Random.Range(-1.1f, 1.1f);
                Emit(goldFloat, at, way.normalized * speed * Random.Range(.85f, 1.1f) + Random.insideUnitSphere * .3f, Random.Range(.04f, .07f), lifeAcross, Color.white);
            }
        }

        void Tiles(double t0, double t1)
        {
            int warned = 0, opened = 0, shut = 0;
            Vector3 warnAt = Vector3.zero, openAt = Vector3.zero, shutAt = Vector3.zero;
            foreach (var tile in tiles)
            {
                var at = tile.root.position;
                if (!R.BoardTileWarn(tile.file, tile.rank, t0) && R.BoardTileWarn(tile.file, tile.rank, t1))
                {
                    warned++; warnAt += at;
                    for (int i = 0; i < 3; i++)
                        Emit(grit, at + Dir(new Vector3(Random.Range(.1f, 1.4f), .05f, Random.Range(-.7f, .7f))), Vector3.up * Random.Range(.3f, .8f), Random.Range(.03f, .06f), .6f, Color.white);
                }
                double o0 = R.BoardTileOpen(tile.file, tile.rank, t0), o1 = R.BoardTileOpen(tile.file, tile.rank, t1);
                if (o0 <= 0 && o1 > 0) { opened++; openAt += at; Dust(at + Dir(new Vector3(.75f, 0f, 0f)), 4, .6f, .5f); }
                if (o0 > 0 && o1 <= 0) { shut++; shutAt += at; }
            }
            if (warned > 0) Play("RvTileWarn", warnAt / warned, 3f, 26f, 1f, Mathf.Min(1f, .6f + .1f * warned));
            if (opened > 0) Play("RvTileOpen", openAt / opened, 3f, 28f, 1f, Mathf.Min(1f, .6f + .1f * opened));
            if (shut > 0) Play("RvTileClose", shutAt / shut, 3f, 28f, 1f, Mathf.Min(1f, .6f + .1f * shut));
        }

        void Arch()
        {
            float archZ = (float)R.ArchZ0, floor = (float)R.Finale;
            if (Time.time >= archGlintAt)
            {
                archGlintAt = Time.time + .25f;
                float a = Random.Range(0f, Mathf.PI);
                var p = new Vector3(Mathf.Cos(a) * 3.2f, floor + 4.2f + Mathf.Sin(a) * 3f, archZ - .3f);
                Glint(At(p.x, p.y, p.z), .25f, .35f, GlintWarm);
            }
            var me = MiniGameBase.LocalDriver;
            if (me == null || me.FollowTarget == null) { exitedBefore = false; return; }
            var local = Local(me.FollowTarget.position);
            bool past = local.z >= archZ && local.z < archZ + 6f && Mathf.Abs(local.x) < 7f && local.y > floor - 1f;
            if (past && !exitedBefore)
            {
                var at = me.FollowTarget.position + Vector3.up;
                for (int i = 0; i < 30; i++)
                    Emit(gold, at, Random.insideUnitSphere * 3f + Vector3.up * 2.5f, Random.Range(.06f, .12f), Random.Range(.5f, .8f), Color.white);
                Flash(at, new Color(1f, .85f, .55f), 3f, 6f, .3f);
                Play("RvExitChime", at, 3f, 20f);
            }
            exitedBefore = past;
        }

        // ------------------------------------------------------------------ loops and what moves with time, every frame

        void Loops(double now, bool live)
        {
            foreach (var c in coins)
                if (c.spin != null)
                {
                    float omega = Mathf.Abs((float)R.BridgeCoinOmega(c.i, now));
                    Ease(c.spin, omega > 1f, Mathf.Clamp01(omega / 60f), 6f);
                    c.spin.a.pitch = Mathf.Lerp(.85f, 1.1f, Mathf.Clamp01(omega / 90f));
                }
            foreach (var w in winds) Ease(w.blow, R.WindBlowing(w.i, now), 1f, 8f);
            foreach (var g in gems)
                if (g.trail != null)
                {
                    float speed = Mathf.Abs((float)(R.GemAngle(g.i, now) - R.GemAngle(g.i, now - .05))) / .05f;
                    g.trail.emitting = speed > 40f * 2f * Mathf.PI / 3.4f * .6f;   // over 60 % of its fastest
                }
            foreach (var h in hammers)
                if (h.trail != null) h.trail.emitting = true;
            if (scales != null && creak != null)
            {
                float speed = Mathf.Abs(scales.RollSpeed) + Mathf.Abs(scales.PitchSpeed);
                Ease(creak, speed > .02f, Mathf.Clamp01(speed / .6f), 3f);
                float roll = scales.StopRoll, pitch = scales.StopPitch;   // R1194: the host's, on every PC
                bool hitStop = (Mathf.Abs(roll) >= .999f && Mathf.Abs(lastRoll) < .999f) || (Mathf.Abs(pitch) >= .999f && Mathf.Abs(lastPitch) < .999f);
                if (hitStop && live)
                {
                    var at = scales.transform.position;
                    Play("RvScaleClunk", at + Vector3.up * 2f, 4f, 32f);
                    foreach (int col in new[] { R.ScaleWest, R.ScaleEast })
                        foreach (int row in new[] { -1, 1 })
                        {
                            var pan = Find(N.ScalePan(col, row));
                            if (pan == null) continue;
                            Dust(pan.position + Vector3.down * .6f, 5, 2f, .5f);
                            Glint(pan.position + Vector3.up * .3f + Random.insideUnitSphere, .3f, .25f, GlintWhite);
                        }
                }
                lastRoll = roll;
                lastPitch = pitch;
            }
            if (doorGlow != null)
            {
                float open = (float)R.DoorOpen(now);
                var r = doorGlow.GetComponent<MeshRenderer>();
                r.enabled = open > .01f;
                if (r.enabled)
                {
                    r.GetPropertyBlock(doorBlock);
                    ChessFight.Game.LitMaterials.SetColor(doorBlock, new Color(1f, .851f, .627f) * (2f * open));
                    r.SetPropertyBlock(doorBlock);
                }
            }
            if (live) RollWarnings(now);
            Rolls();
        }

        // D10 the mint's holes: a puff and the dispenser's rumble as the glow first lights in its 0.8 s warning. R1194: by the clock,
        // at the same moment on every PC (the blinking glow was looked at every 0.05 s, so one PC saw its first blink and
        // another only the second, 0.19 s on).
        void RollWarnings(double now)
        {
            var schedule = rolls != null ? rolls.Schedule : null;
            if (schedule == null) return;
            for (int i = 0; i < schedule.Count; i++)
            {
                double lit = schedule[i].Time - R.RollWarning;
                if (!R.Blink(lit)) lit = (System.Math.Floor(lit * 8.0) + 1.0) / 8.0;
                if (lit <= before) continue;
                if (lit > now) break;
                var hole = rampRolls.Find(N.RampRollGlow + " " + (schedule[i].Lane + 1));
                if (hole == null) continue;
                Play("RvRollWarn", hole.position, 3f, 24f);
                for (int n = 0; n < 6; n++)
                    Emit(steam, hole.position + Random.insideUnitSphere * .4f, Vector3.up * Random.Range(.6f, 1.2f), Random.Range(.3f, .5f), .7f, Color.white);
            }
        }

        // D10 the mint: the rolls' sound swapped for metal, the clatter and sparks where each sinks into the grate.
        void Rolls()
        {
            if (rampRolls == null || Time.time < rollsLookAt) return;
            rollsLookAt = Time.time + .05f;
            for (int c = 0; c < rampRolls.childCount; c++)
            {
                var child = rampRolls.GetChild(c);
                if (!rollKind.TryGetValue(child, out int kind))
                    rollKind[child] = kind = child.name.StartsWith(N.RampRoll) ? (child.name.Contains("coin") ? 2 : 3) : 0;
                if (kind == 0) continue;
                if (!child.gameObject.activeSelf) { sunk.Remove(child); continue; }
                bool coin = kind == 2;
                if (!rollsSwapped.Contains(child))   // the spawner makes a roll's voices the first frame it sounds; once found, done
                {
                    child.GetComponentsInChildren(true, rollSources);
                    foreach (var a in rollSources)
                    {
                        if (!a.loop || swapped.Contains(a)) continue;
                        var mine = Clip(coin ? "RvCoinRoll" : "RvBarRoll");
                        if (mine == null) continue;
                        bool playing = a.isPlaying;
                        a.clip = mine;
                        if (playing) a.Play();
                        swapped.Add(a);
                        rollsSwapped.Add(child);
                    }
                }
                float z = Local(child.position).z;
                if (z > (float)R.RampRollDrainZ + 1f) { sunk.Remove(child); continue; }   // a pooled roll back at the top
                if (!sunk.Contains(child) && z < (float)R.RampRollDrainZ + .3f)
                {
                    sunk.Add(child);
                    Play("RvRollSink", child.position, 3f, 26f, coin ? 1f : .85f);
                    Sparks(child.position, Vector3.up, 10, 3f);
                }
            }
        }
    }
}
