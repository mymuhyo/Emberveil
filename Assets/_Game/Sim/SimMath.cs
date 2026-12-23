using System;

namespace Emberveil.Sim
{
    /// <summary>Ground-plane vector. X runs from the Dawn base to the Dusk base, Y runs north.</summary>
    public struct Vec2 : IEquatable<Vec2>
    {
        public float X, Y;
        public Vec2(float x, float y) { X = x; Y = y; }

        public static readonly Vec2 Zero = new Vec2(0f, 0f);

        public float SqrLength => X * X + Y * Y;
        public float Length => (float)Math.Sqrt(X * X + Y * Y);

        public Vec2 Normalized
        {
            get
            {
                float l = Length;
                return l > 1e-5f ? new Vec2(X / l, Y / l) : Zero;
            }
        }

        public static Vec2 operator +(Vec2 a, Vec2 b) => new Vec2(a.X + b.X, a.Y + b.Y);
        public static Vec2 operator -(Vec2 a, Vec2 b) => new Vec2(a.X - b.X, a.Y - b.Y);
        public static Vec2 operator -(Vec2 a) => new Vec2(-a.X, -a.Y);
        public static Vec2 operator *(Vec2 a, float s) => new Vec2(a.X * s, a.Y * s);

        public static float Dot(Vec2 a, Vec2 b) => a.X * b.X + a.Y * b.Y;
        public static float Distance(Vec2 a, Vec2 b) => (a - b).Length;
        public static float SqrDistance(Vec2 a, Vec2 b) => (a - b).SqrLength;
        public static Vec2 Lerp(Vec2 a, Vec2 b, float t) => a + (b - a) * t;

        public static Vec2 ClosestOnSegment(Vec2 p, Vec2 a, Vec2 b)
        {
            Vec2 ab = b - a;
            float d = ab.SqrLength;
            if (d < 1e-8f) return a;
            float t = Dot(p - a, ab) / d;
            return a + ab * Math.Max(0f, Math.Min(1f, t));
        }

        public static float DistanceToSegment(Vec2 p, Vec2 a, Vec2 b) => Distance(p, ClosestOnSegment(p, a, b));

        public bool Equals(Vec2 o) => X == o.X && Y == o.Y;
        public override bool Equals(object o) => o is Vec2 v && Equals(v);
        public override int GetHashCode() => (X.GetHashCode() * 397) ^ Y.GetHashCode();
        public override string ToString() => $"({X:0.0}, {Y:0.0})";
    }

    /// <summary>Small seeded generator, so a match replays identically from its seed.</summary>
    public sealed class SimRandom
    {
        uint _state;
        public SimRandom(int seed) { _state = (uint)seed * 2654435769u + 1u; if (_state == 0) _state = 1u; }

        public uint NextUInt()
        {
            _state ^= _state << 13;
            _state ^= _state >> 17;
            _state ^= _state << 5;
            return _state;
        }

        public float Value() => (NextUInt() & 0xFFFFFF) / 16777216f;
        public float Range(float min, float max) => min + (max - min) * Value();
        public int Range(int min, int maxExclusive) => maxExclusive <= min ? min : min + (int)(NextUInt() % (uint)(maxExclusive - min));
    }
}
