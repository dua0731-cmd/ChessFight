// As much of UnityEngine as the moving floors use (Tools/BotBench/floors.py compiles them without Unity).
using System;

namespace UnityEngine
{
    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
    }

    public struct Vector4
    {
        public float x, y, z, w;
        public Vector4(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
    }

    public static class Mathf
    {
        public const float PI = (float)Math.PI;
        public static float Abs(float a) => Math.Abs(a);
        public static float Min(float a, float b) => Math.Min(a, b);
        public static int Min(int a, int b) => Math.Min(a, b);
        public static float Max(float a, float b) => Math.Max(a, b);
        public static int Max(int a, int b) => Math.Max(a, b);
        public static float Sin(float a) => (float)Math.Sin(a);
        public static float Cos(float a) => (float)Math.Cos(a);
        public static float Sqrt(float a) => (float)Math.Sqrt(a);
        public static float Sign(float a) => a < 0f ? -1f : 1f;
        public static float Clamp01(float a) => a < 0f ? 0f : a > 1f ? 1f : a;
        public static float Clamp(float a, float b, float c) => a < b ? b : a > c ? c : a;
        public static int Clamp(int a, int b, int c) => a < b ? b : a > c ? c : a;
        public static float Lerp(float a, float b, float k) => a + (b - a) * Clamp01(k);
        public static float SmoothStep(float a, float b, float k) { k = Clamp01(k); return a + (b - a) * k * k * (3f - 2f * k); }
        public static float MoveTowards(float a, float b, float d) => Math.Abs(b - a) <= d ? b : a + Math.Sign(b - a) * d;
        public static int FloorToInt(float a) => (int)Math.Floor(a);
        public static int RoundToInt(float a) => (int)Math.Round(a);
    }
}
