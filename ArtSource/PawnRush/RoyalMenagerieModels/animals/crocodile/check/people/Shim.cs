// The little of Unity that BridgeCrocodile (RoyalMenagerieMovers.cs) and RoyalMenagerieTimes*.cs use, so that people.py can run
// the game's own code outside Unity (2026-12-25). Section frame = world here: every parent is at the origin, unturned.
using System;
using System.Collections.Generic;

namespace UnityEngine
{
    public class SerializeFieldAttribute : Attribute { }
    public struct Vector2
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
        public float magnitude => MathF.Sqrt(x * x + y * y);
        public static Vector2 operator +(Vector2 a, Vector2 b) => new Vector2(a.x + b.x, a.y + b.y);
        public static Vector2 operator -(Vector2 a, Vector2 b) => new Vector2(a.x - b.x, a.y - b.y);
        public static Vector2 operator *(float k, Vector2 a) => new Vector2(a.x * k, a.y * k);
        public static Vector2 operator *(Vector2 a, float k) => new Vector2(a.x * k, a.y * k);
        public static implicit operator Vector2(Vector4 v) => new Vector2(v.x, v.y);
        public static implicit operator Vector2(Vector3 v) => new Vector2(v.x, v.y);
    }
    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public Vector3(float x, float y) { this.x = x; this.y = y; z = 0f; }
        public static Vector3 zero => default;
        public static Vector3 up => new Vector3(0, 1, 0);
        public static Vector3 down => new Vector3(0, -1, 0);
        public static Vector3 forward => new Vector3(0, 0, 1);
        public static Vector3 back => new Vector3(0, 0, -1);
        public static Vector3 right => new Vector3(1, 0, 0);
        public static Vector3 left => new Vector3(-1, 0, 0);
        public static Vector3 one => new Vector3(1, 1, 1);
        public float sqrMagnitude => x * x + y * y + z * z;
        public float magnitude => MathF.Sqrt(sqrMagnitude);
        public Vector3 normalized { get { float m = magnitude; return m > 1e-5f ? this * (1f / m) : zero; } }
        public float this[int i] { get => i == 0 ? x : i == 1 ? y : z; set { if (i == 0) x = value; else if (i == 1) y = value; else z = value; } }
        public static Vector3 operator +(Vector3 a, Vector3 b) => new Vector3(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new Vector3(a.x - b.x, a.y - b.y, a.z - b.z);
        public static Vector3 operator -(Vector3 a) => new Vector3(-a.x, -a.y, -a.z);
        public static Vector3 operator *(Vector3 a, float k) => new Vector3(a.x * k, a.y * k, a.z * k);
        public static Vector3 operator *(float k, Vector3 a) => a * k;
        public static Vector3 operator /(Vector3 a, float k) => a * (1f / k);
        public static float Dot(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z;
        public static Vector3 Cross(Vector3 a, Vector3 b) => new Vector3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
        public static Vector3 Lerp(Vector3 a, Vector3 b, float k) => a + (b - a) * Mathf.Clamp01(k);
        public static Vector3 LerpUnclamped(Vector3 a, Vector3 b, float k) => a + (b - a) * k;
        public static float Distance(Vector3 a, Vector3 b) => (a - b).magnitude;
        public static Vector3 MoveTowards(Vector3 a, Vector3 b, float d) { var v = b - a; float m = v.magnitude; return m <= d || m < 1e-9f ? b : a + v * (d / m); }
        public static float Angle(Vector3 a, Vector3 b) => MathF.Acos(Mathf.Clamp(Dot(a.normalized, b.normalized), -1f, 1f)) * Mathf.Rad2Deg;
        public static Vector3 ProjectOnPlane(Vector3 v, Vector3 n) => v - n * (Dot(v, n) / Dot(n, n));
        public static Vector3 ClampMagnitude(Vector3 v, float m) => v.magnitude > m ? v.normalized * m : v;
        public static implicit operator Vector3(Vector2 v) => new Vector3(v.x, v.y, 0f);
        public static implicit operator Vector3(Vector4 v) => new Vector3(v.x, v.y, v.z);
    }
    public struct Vector4
    {
        public float x, y, z, w;
        public Vector4(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
        public float this[int i] { get => i == 0 ? x : i == 1 ? y : i == 2 ? z : w; set { if (i == 0) x = value; else if (i == 1) y = value; else if (i == 2) z = value; else w = value; } }
        public static Vector4 LerpUnclamped(Vector4 a, Vector4 b, float k) => new Vector4(a.x + (b.x - a.x) * k, a.y + (b.y - a.y) * k, a.z + (b.z - a.z) * k, a.w + (b.w - a.w) * k);
        public static Vector4 Lerp(Vector4 a, Vector4 b, float k) => LerpUnclamped(a, b, Mathf.Clamp01(k));
        public static implicit operator Vector4(Vector3 v) => new Vector4(v.x, v.y, v.z, 0f);
    }
    public struct Quaternion
    {
        public float x, y, z, w;
        public Quaternion(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
        public static Quaternion identity => new Quaternion(0, 0, 0, 1);
        public static Quaternion AngleAxis(float deg, Vector3 axis) { var a = axis.normalized; float h = deg * Mathf.Deg2Rad * .5f, s = MathF.Sin(h); return new Quaternion(a.x * s, a.y * s, a.z * s, MathF.Cos(h)); }
        public static Quaternion Euler(float x, float y, float z) => AngleAxis(y, Vector3.up) * AngleAxis(x, Vector3.right) * AngleAxis(z, Vector3.forward);
        public static Quaternion Inverse(Quaternion q) => new Quaternion(-q.x, -q.y, -q.z, q.w);
        // (the kangaroos' table names it; nothing here turns by it: the nearer way, put back to length)
        public static Quaternion Slerp(Quaternion a, Quaternion b, float k) { k = Mathf.Clamp01(k); float s = a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w < 0f ? -k : k, j = 1f - k; var q = new Quaternion(a.x * j + b.x * s, a.y * j + b.y * s, a.z * j + b.z * s, a.w * j + b.w * s); float l = MathF.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w); return new Quaternion(q.x / l, q.y / l, q.z / l, q.w / l); }
        public static Quaternion operator *(Quaternion a, Quaternion b) => new Quaternion(
            a.w * b.x + a.x * b.w + a.y * b.z - a.z * b.y, a.w * b.y + a.y * b.w + a.z * b.x - a.x * b.z,
            a.w * b.z + a.z * b.w + a.x * b.y - a.y * b.x, a.w * b.w - a.x * b.x - a.y * b.y - a.z * b.z);
        public static Vector3 operator *(Quaternion q, Vector3 v) { var u = new Vector3(q.x, q.y, q.z); var t = 2f * Vector3.Cross(u, v); return v + q.w * t + Vector3.Cross(u, t); }
        public static Quaternion LookRotation(Vector3 f) => LookRotation(f, Vector3.up);
        public static Quaternion LookRotation(Vector3 f, Vector3 up) { f = f.normalized; float yaw = MathF.Atan2(f.x, f.z) * Mathf.Rad2Deg, pitch = -MathF.Asin(Mathf.Clamp(f.y, -1f, 1f)) * Mathf.Rad2Deg; return Euler(pitch, yaw, 0f); }
        public static float Angle(Quaternion a, Quaternion b) => 2f * MathF.Acos(MathF.Min(1f, MathF.Abs(a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w))) * Mathf.Rad2Deg;
    }
    public static class Mathf
    {
        public const float PI = MathF.PI, Deg2Rad = PI / 180f, Rad2Deg = 180f / PI, Infinity = float.PositiveInfinity, Epsilon = 1e-45f;
        public static float Abs(float a) => MathF.Abs(a);
        public static int Abs(int a) => Math.Abs(a);
        public static float Sqrt(float a) => MathF.Sqrt(a);
        public static float Sin(float a) => MathF.Sin(a);
        public static float Cos(float a) => MathF.Cos(a);
        public static float Tan(float a) => MathF.Tan(a);
        public static float Asin(float a) => MathF.Asin(a);
        public static float Acos(float a) => MathF.Acos(a);
        public static float Atan(float a) => MathF.Atan(a);
        public static float Atan2(float a, float b) => MathF.Atan2(a, b);
        public static float Exp(float a) => MathF.Exp(a);
        public static float Pow(float a, float b) => MathF.Pow(a, b);
        public static float Floor(float a) => MathF.Floor(a);
        public static float Ceil(float a) => MathF.Ceiling(a);
        public static float Round(float a) => MathF.Round(a);
        public static int FloorToInt(float a) => (int)MathF.Floor(a);
        public static int CeilToInt(float a) => (int)MathF.Ceiling(a);
        public static int RoundToInt(float a) => (int)MathF.Round(a);
        public static float Min(float a, float b) => a < b ? a : b;
        public static int Min(int a, int b) => a < b ? a : b;
        public static float Max(float a, float b) => a > b ? a : b;
        public static int Max(int a, int b) => a > b ? a : b;
        public static float Max(params float[] a) { float m = a[0]; foreach (var v in a) if (v > m) m = v; return m; }
        public static float Min(params float[] a) { float m = a[0]; foreach (var v in a) if (v < m) m = v; return m; }
        public static float Clamp(float v, float a, float b) => v < a ? a : v > b ? b : v;
        public static int Clamp(int v, int a, int b) => v < a ? a : v > b ? b : v;
        public static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
        public static float Lerp(float a, float b, float k) => a + (b - a) * Clamp01(k);
        public static float LerpUnclamped(float a, float b, float k) => a + (b - a) * k;
        public static float InverseLerp(float a, float b, float v) => a == b ? 0f : Clamp01((v - a) / (b - a));
        public static float Repeat(float t, float l) => Clamp(t - MathF.Floor(t / l) * l, 0f, l);
        public static float DeltaAngle(float a, float b) { float d = Repeat(b - a, 360f); return d > 180f ? d - 360f : d; }
        public static float LerpAngle(float a, float b, float k) => a + DeltaAngle(a, b) * Clamp01(k);
        public static float MoveTowards(float a, float b, float d) => Abs(b - a) <= d ? b : a + Sign(b - a) * d;
        public static float Sign(float a) => a >= 0f ? 1f : -1f;
        public static float SmoothStep(float a, float b, float k) { k = Clamp01(k); return Lerp(a, b, k * k * (3f - 2f * k)); }
    }
    public static class Time { public static float fixedTime, fixedDeltaTime = 1f / 60f; }
    public static class Application { public static bool isPlaying => true; }
    public enum QueryTriggerInteraction { Ignore }
    public class Object { }
    public class GameObject : Object { public bool activeSelf; public void SetActive(bool on) { activeSelf = on; } }
    public class Component : Object
    {
        public Transform transform = Transform.Home;
        public GameObject gameObject = new GameObject();
        public T GetComponentInParent<T>() where T : class => this as T;
        public T GetComponent<T>() where T : class => this as T;
    }
    public class Transform : Component
    {
        public static readonly Transform Home = new Transform();
        public Transform parent;
        public Vector3 position, localPosition, forward = Vector3.forward;
        public Quaternion rotation = Quaternion.identity, localRotation = Quaternion.identity;
        public Vector3 TransformPoint(Vector3 p) => p;
        public Vector3 InverseTransformPoint(Vector3 p) => p;
        public Vector3 InverseTransformDirection(Vector3 p) => p;
        public Vector3 TransformDirection(Vector3 p) => p;
        public Transform Find(string name) => null;
    }
    public class Renderer : Component { public bool enabled; }
    public class Rigidbody : Component { public bool isKinematic; public Vector3 position; }
    public class Collider : Component { }
    public static class Physics
    {
        public static readonly List<Collider> All = new List<Collider>();
        public static Vector3 gravity => new Vector3(0f, -9.81f, 0f);
        public static int OverlapBoxNonAlloc(Vector3 c, Vector3 half, Collider[] into, Quaternion turn, int mask, QueryTriggerInteraction q)
        {
            int n = 0;
            var inv = Quaternion.Inverse(turn);
            foreach (var one in All)
            {
                var d = inv * (((ChessFight.Gameplay.ILaunchable)one).LaunchFrom + Vector3.up * .3f - c);
                if (MathF.Abs(d.x) <= half.x + .2f && MathF.Abs(d.y) <= half.y + .3f && MathF.Abs(d.z) <= half.z + .2f) into[n++] = one;
            }
            return n;
        }
    }
}
namespace ChessFight.Gameplay
{
    using UnityEngine;
    public interface ILaunchable { Vector3 LaunchFrom { get; } void Launch(Vector3 velocity); }
    public interface IMachineCarry { bool Carry(Vector3 hips, Vector3 velocity, Vector3 facing, float lean); void Drop(Vector3 velocity); }
    public interface ICharacterDriver { Transform FollowTarget { get; } }
}
namespace ChessFight.ProtectKing { }
namespace ChessFight.PawnRush
{
    using UnityEngine;
    using ChessFight.Gameplay;
    public static class ObstacleClock { public static double Now; public static bool Authority = true; }
    static class MenagerieHash
    {
        public static double Hash01(params long[] k)
        {
            unchecked { uint h = 2166136261u; foreach (long v in k) h = (h ^ (uint)v) * 16777619u; h ^= h >> 13; h *= 0x5bd1e995u; h ^= h >> 15; return h / 4294967296.0; }
        }
    }
    public static class LaunchPad { public static Vector3 ArcVelocity(Vector3 a, Vector3 b, float c, float g) => Vector3.up; }
    public interface IMenageriePicture { void PosePicture(double time); }
    static class MenagerieReach
    {
        static readonly Collider[] near = new Collider[256];
        public static List<ILaunchable> Launchables(Vector3 c, Vector3 half, Quaternion turn)
        {
            var l = new List<ILaunchable>();
            int n = Physics.OverlapBoxNonAlloc(c, half, near, turn, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) l.Add((ILaunchable)near[i]);
            return l;
        }
    }
    public abstract class RampartMover : Component
    {
        protected double phase = 0;
        protected Vector3 StartPosition = default;
        protected Quaternion StartRotation = Quaternion.identity;
        protected abstract void Local(double time, out Vector3 offset, out Quaternion turn);
        protected virtual void FixedUpdate() { }
        public void Step() => FixedUpdate();
        public void Preview(double t) { }
    }
}
