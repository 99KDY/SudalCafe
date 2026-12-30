using System;
using UnityEngine;

// [25일 추가] 단위 방향으로 이동하는 컵의 중심이 영역과 겹치는 거리 구간입니다.
// 컵 반경만큼 도형을 바깥으로 넓힙니다. 각진 모서리는 원으로 정확히 처리합니다.
internal static class TrickCafeAreaMath
{
    private const double Tiny = 1e-10;

    // 부채꼴(90도) 또는 직사각형을 한 직선으로 자른 결과는 연속된 구간 하나입니다.
    private struct Slice
    {
        public bool Found;
        public double Lo, Hi;

        public void Include(double lo, double hi)
        {
            if (hi - lo <= 1e-7) return;
            if (!Found) { Lo = lo; Hi = hi; Found = true; }
            else { Lo = Math.Min(Lo, lo); Hi = Math.Max(Hi, hi); }
        }

        // p + d*t >= 0 인 쪽으로 구간을 자릅니다.
        private static bool Clip(double p, double d, ref double lo, ref double hi)
        {
            if (Math.Abs(d) < Tiny) return p >= 0;
            if (d > 0) lo = Math.Max(lo, -p / d);
            else hi = Math.Min(hi, -p / d);
            return hi > lo;
        }

        public void Box(Vector2 p, Vector2 d, double x, double z)
        {
            double lo = double.NegativeInfinity, hi = double.PositiveInfinity;
            // 모서리를 스치며 평행하게 움직일 때는 진입으로 세지 않습니다.
            if ((Math.Abs(d.x) < Tiny && Math.Abs(p.x) >= x - 1e-7)
                || (Math.Abs(d.y) < Tiny && Math.Abs(p.y) >= z - 1e-7)) return;

            if (Clip(x + p.x, d.x, ref lo, ref hi) && Clip(x - p.x, -d.x, ref lo, ref hi)
                && Clip(z + p.y, d.y, ref lo, ref hi) && Clip(z - p.y, -d.y, ref lo, ref hi))
                Include(lo, hi);
        }

        public void Disk(Vector2 p, Vector2 d, double radius, bool front = false)
        {
            double a = (double)d.x * d.x + (double)d.y * d.y;
            double b = (double)p.x * d.x + (double)p.y * d.y;
            double cross = (double)p.x * d.y - (double)p.y * d.x;
            double det = a * radius * radius - cross * cross;

            if (a < Tiny || det <= Tiny) return;

            double root = Math.Sqrt(det);
            double lo = (-b - root) / a, hi = (-b + root) / a;

            if (front && (!Clip(p.y - p.x, d.y - d.x, ref lo, ref hi)
                       || !Clip(p.y + p.x, d.y + d.x, ref lo, ref hi))) return;

            Include(lo, hi);
        }

        // 부채꼴의 두 직선 가장자리에도 컵의 반경을 반영합니다.
        public void Side(Vector2 p, Vector2 d, Vector2 axis, float length, float r)
        {
            Vector2 normal = new Vector2(axis.y, -axis.x);
            Box(new Vector2(Vector2.Dot(p, normal), Vector2.Dot(p, axis) - length / 2f),
                new Vector2(Vector2.Dot(d, normal), Vector2.Dot(d, axis)), r, length / 2f);
            Disk(p - axis * length, d, r);
        }
    }

    // 원형 폭탄은 컵의 반지름을 더한 원과 직선이 겹치는 구간입니다.
    public static bool CutDisk(Vector2 p, Vector2 d, float radius, out float enter, out float leave)
    {
        enter = leave = 0f;
        if (radius <= 0f || d.sqrMagnitude < 0.000001f) return false;
        var slice = new Slice();
        slice.Disk(p, d, radius);
        if (!slice.Found || slice.Hi <= 0.00002) return false;
        enter = (float)Math.Max(0, slice.Lo);
        leave = (float)slice.Hi;
        return leave - enter > 0.00001f;
    }

    public static bool Cut(Vector2 p, Vector2 d, Vector2 half, float r, float fanRadius,
        out float enter, out float leave)
    {
        enter = leave = 0;
        if (r <= 0 || d.sqrMagnitude < 0.000001f) return false;

        var s = new Slice();
        if (fanRadius > 0)
        {
            // 동상의 전면 중앙에서 로컬 +Z 방향으로 좌우 45도입니다.
            p.y -= half.y;
            s.Disk(p, d, fanRadius + r, true);
            s.Disk(p, d, r);
            const float k = 0.7071067812f;
            s.Side(p, d, new Vector2(k, k), fanRadius, r);
            s.Side(p, d, new Vector2(-k, k), fanRadius, r);
        }
        else
        {
            s.Box(p, d, half.x + r, half.y);
            s.Box(p, d, half.x, half.y + r);
            for (int i = -1; i <= 1; i += 2)
            {
                for (int j = -1; j <= 1; j += 2)
                {
                    s.Disk(p - new Vector2(i * half.x, j * half.y), d, r);
                }
            }
        }
        if (!s.Found || s.Hi <= 0.00002) return false;

        enter = (float)Math.Max(0, s.Lo);
        leave = (float)s.Hi;
        return leave - enter > 0.00001f;
    }
}
