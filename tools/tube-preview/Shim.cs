// Stand-ins for the few Unity types the tube's drawing code uses, so the same source runs outside the game.
using System;
namespace UnityEngine
{
    public struct Vector2
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
        public float magnitude { get { return (float)Math.Sqrt(x * x + y * y); } }
        public Vector2 normalized { get { float m = magnitude; return m > 1e-6f ? new Vector2(x / m, y / m) : new Vector2(0, 0); } }
        public static Vector2 operator +(Vector2 a, Vector2 b) { return new Vector2(a.x + b.x, a.y + b.y); }
        public static Vector2 operator -(Vector2 a, Vector2 b) { return new Vector2(a.x - b.x, a.y - b.y); }
        public static Vector2 operator *(Vector2 a, float f) { return new Vector2(a.x * f, a.y * f); }
        public static Vector2 operator /(Vector2 a, float f) { return new Vector2(a.x / f, a.y / f); }
        public static Vector2 Lerp(Vector2 a, Vector2 b, float t) { t = Mathf.Clamp01(t); return new Vector2(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t); }
    }
    public struct Color32 { public byte r, g, b, a; public Color32(byte r, byte g, byte b, byte a) { this.r = r; this.g = g; this.b = b; this.a = a; } }
    public struct Rect
    {
        public float x, y, width, height;
        public Rect(float x, float y, float w, float h) { this.x = x; this.y = y; width = w; height = h; }
        public float xMin { get { return x; } } public float xMax { get { return x + width; } }
        public float yMin { get { return y; } } public float yMax { get { return y + height; } }
        public Vector2 center { get { return new Vector2(x + width / 2, y + height / 2); } }
    }
    public static class Mathf
    {
        public const float PI = (float)Math.PI, Deg2Rad = (float)(Math.PI / 180.0);
        public static float Max(float a, float b) { return a > b ? a : b; } public static int Max(int a, int b) { return a > b ? a : b; }
        public static float Min(float a, float b) { return a < b ? a : b; } public static int Min(int a, int b) { return a < b ? a : b; }
        public static float Clamp(float v, float lo, float hi) { return v < lo ? lo : (v > hi ? hi : v); }
        public static int Clamp(int v, int lo, int hi) { return v < lo ? lo : (v > hi ? hi : v); }
        public static float Clamp01(float v) { return Clamp(v, 0f, 1f); }
        public static float Lerp(float a, float b, float t) { return a + (b - a) * Clamp01(t); }
        public static float Cos(float a) { return (float)Math.Cos(a); } public static float Sin(float a) { return (float)Math.Sin(a); }
        public static float Exp(float a) { return (float)Math.Exp(a); } public static float Floor(float a) { return (float)Math.Floor(a); }
        public static float Abs(float a) { return Math.Abs(a); }
        public static int CeilToInt(float a) { return (int)Math.Ceiling(a); } public static int RoundToInt(float a) { return (int)Math.Round(a); }
        public static float PerlinNoise(float x, float y) { return 0.5f + 0.5f * (float)Math.Sin(x * 1.7 + y * 3.1); }
    }
}
