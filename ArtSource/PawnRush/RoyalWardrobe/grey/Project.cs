// Stand-ins for the project's own classes that the grey-box builder names.
using System;
using System.Collections.Generic;
using UnityEngine;
using ChessFight.Network;

namespace ChessFight.Game
{
    public sealed class CameraSeeThrough : MonoBehaviour { }
    public static class LastSceneArt
    {
        static Vector2 V(float x, float y) => new Vector2(x, y);
        public static readonly Vector2[] CrownOutline =
        {
            V(-11 / 24f, -8 / 24f), V(-12 / 24f, 5 / 24f), V(-5 / 24f, 0), V(0, 10 / 24f), V(5 / 24f, 0), V(12 / 24f, 5 / 24f), V(11 / 24f, -8 / 24f)
        };
    }
    public static class RuntimePanels { public static Font KoreanFont; }
    public static class LitMaterials
    {
        public static Material NewLit(Color c, float s) => new Material { color = c };
        public static Material NewUnlit(Color c) => new Material { color = c };
        public static void MakeTransparent(Material m) { }
    }
}

namespace ChessFight.Gameplay
{
    public interface ICharacterDriver { Transform FollowTarget { get; } }
    public interface IHitReceiver { }
    public static class Teams { public const int None = -1, White = 0, Black = 1; }
    public static class ObstacleClock { public static double Now; public static bool Authority = true; }
    public abstract class Obstacle : MonoBehaviour { }
    public sealed class KillVolume : MonoBehaviour { }
    public sealed class NoClimbSurface : MonoBehaviour { }
    public sealed class GrabOnlySurface : MonoBehaviour { }
    public sealed class Checkpoint : MonoBehaviour { public int number; public void Configure(int n) => number = n; }
}

namespace ChessFight.PawnRush
{
    using ChessFight.Gameplay;

    public static class Arena
    {
        public static readonly Color Walnut = Hex("#5A3A22"), Maple = Hex("#D9B27C");
        static readonly Dictionary<string, Material> made = new Dictionary<string, Material>();
        public static Color Hex(string s) => new Color(Convert.ToInt32(s.Substring(1, 2), 16) / 255f, Convert.ToInt32(s.Substring(3, 2), 16) / 255f, Convert.ToInt32(s.Substring(5, 2), 16) / 255f);
        public static Material Lit(string name, Color c, float glow, float rough)
        {
            if (!made.TryGetValue(name, out var m)) made[name] = m = new Material { name = name, color = c };
            return m;
        }
        public static Material Emissive(Color c, float power) => Lit("M_Emissive", c, power, 1f);
        public static Material TrimGold => Lit("M_TrimGold", Hex("#C9A24A"), 0f, .3f);
    }

    public static class MapLook
    {
        public static Material Water;
        public static void Smooth(GameObject go) { go.GetComponent<MeshFilter>().sharedMesh = Shapes.Cylinder(96); }
    }

    public class CourseKit : ScriptableObject
    {
        public Material floorChecker, wallClimbable, wallNoClimb, glass, trimWhite, trimBlack, rankGold, boardLight, boardDark, hazard, marker, respawnFloor;
    }
    public sealed class SectionKit : CourseKit { }
    public sealed class CourseFloor : MonoBehaviour { public bool sloped; }
    public sealed class IntendedGap : MonoBehaviour { public void Configure(Vector3 size, string why) { } }
    public sealed class ProgressPath : MonoBehaviour { public void Configure(Vector3[] a, Vector3[] b, string[] legs) { } }
    [RequireComponent(typeof(Checkpoint))] public sealed class CourseCheckpoint : MonoBehaviour { public void Configure(int n, int team, float spacing) { } }
    public sealed class VaultCue : MonoBehaviour { public Func<double, RoyalVaultRules.Cue> state; public void Configure(Func<double, RoyalVaultRules.Cue> s) => state = s; }

    public struct SectionBeat { public string name; public Vector3 min, max; public SectionBeat(string n, Vector3 a, Vector3 b) { name = n; min = a; max = b; } }
    public sealed class PawnRushSection : MonoBehaviour
    {
        public enum SlotKind { Obstacle, MiniGame, Final }
        public void Describe(string id, string displayName, SlotKind kind, Vector3 entry, Vector3 exit, float yaw, SectionBeat[] beats) { }
    }
    public sealed class RoyalWardrobeSection : MonoBehaviour
    {
        public const string Id = "Late_3-4_RoyalWardrobe", DisplayName = "wardrobe", ContentName = "Content";
        public static readonly Vector3 Entry = Vector3.zero, Exit = Vector3.zero;
    }

    public sealed class YardImpact : MonoBehaviour
    {
        public enum Body { Box, Ball, Drum }
        public float knockbackForce, speedScale, lift, maxPush, minSpeed, knockdownSpeed, knockdownSeconds, cooldown, staggerCooldown, alongShare, forwardShare, centreSide, ghostSeconds, liftOut, downPush, ghostDelay;
        public bool replaceSpeed, fromCentre, onFloor, judgePart, downBack, shoveThrough;
        public Transform lane, course;
        public Body body;
        public BoxCollider solid;
        public Collider[] alsoSolid;
        public Vector3 liftOutAlong;
    }

    public sealed class WardrobeRound : MonoBehaviour { public static int Now = 0; public int Seed => Now; }
    public sealed class WardrobeDoors : MonoBehaviour
    {
        public BoxCollider[] judges;
        public void Configure(BoxCollider[] a, BoxCollider[] b, BoxCollider[] c, Rigidbody[] d, int[] e, Rigidbody[] f) => judges = a;
        public RoyalWardrobeRules.Cue Lamp(int i) => default;
    }
    public sealed class WardrobeSpray : MonoBehaviour { public void Configure(int rail, int side, Func<int> seed, Transform frame, Transform mist, Transform bulb) { } }
    public sealed class WardrobeTouch : MonoBehaviour
    {
        public void Configure(Func<Vector3, Vector3> away, Func<double, float> push, Func<double, float> down = null, Func<double, bool> bites = null, Collider[] solids = null, bool overlap = false) { }
    }
    public sealed class RoyalWardrobeDressing : MonoBehaviour { }
    public sealed class WardrobeTrunk : MonoBehaviour { public void Configure(BoxCollider a, BoxCollider[] b, Func<int> c) { } }

    public sealed class WardrobeMover : Obstacle
    {
        public Func<double, Vector3> offset, scale;
        public Func<double, Quaternion> turn;
        public void Configure(Func<double, Vector3> offset, Func<double, Quaternion> turn = null, Func<double, double, bool> cuts = null, Func<double, Vector3> scale = null)
        {
            this.offset = offset; this.turn = turn; this.scale = scale;
        }
        public void FollowSeed(Func<int> seed) { }
        public void SeeThroughAlways() { }
    }
}
