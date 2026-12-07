using UnityEngine;

namespace StraitCommander.Mission
{
    public static class MissionMath
    {
        public static float Flat(Vector3 a, Vector3 b) { a.y = 0; b.y = 0; return Vector3.Distance(a, b); }
        public static float Bearing(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        }
        public static Vector3 Polar(float bearingDeg, float radius)
        {
            float r = bearingDeg * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(r), 0, Mathf.Cos(r)) * radius;
        }
        public static bool IsNight(float t) { return t < 6f || t >= 19f; }
    }
}
