using System.Collections.Generic;
using UnityEngine;

namespace StraitCommander.Mission
{
    /// <summary>
    /// Simple keep-out areas for the harbor start: land behind the quay (a straight shoreline), the pier (boxes)
    /// and the breakwater (circles). Boats are pushed back out of them. No physics engine involved.
    /// </summary>
    public static class WorldBounds
    {
        struct Circle { public Vector3 c; public float r; }
        struct Box { public Vector3 c, ax, az; public float hx, hz; }

        static readonly List<Circle> circles = new List<Circle>();
        static readonly List<Box> boxes = new List<Box>();

        public static bool HasCoast { get; private set; }
        public static Vector3 SeaDir { get; private set; }      // unit vector pointing out to sea
        public static float CoastLimit { get; private set; }    // boats must keep Dot(position, SeaDir) >= CoastLimit

        public static void Reset() { HasCoast = false; SeaDir = Vector3.forward; CoastLimit = -1000f; circles.Clear(); boxes.Clear(); }
        public static void SetCoast(Vector3 seaDir, float limit) { HasCoast = true; SeaDir = seaDir.normalized; CoastLimit = limit; }
        public static void AddCircle(Vector3 center, float radius) { circles.Add(new Circle { c = center, r = radius }); }
        public static void AddBox(Vector3 center, Vector3 axisX, Vector3 axisZ, float halfX, float halfZ)
        {
            boxes.Add(new Box { c = center, ax = axisX.normalized, az = axisZ.normalized, hx = halfX, hz = halfZ });
        }

        public static bool NearCoast(Vector3 p, float margin)
        {
            return HasCoast && Vector3.Dot(new Vector3(p.x, 0f, p.z), SeaDir) < CoastLimit + margin;
        }

        public static float SeaBearing() { return Mathf.Atan2(SeaDir.x, SeaDir.z) * Mathf.Rad2Deg; }

        /// <summary>Returns the position moved out of land / pier / breakwater (height is left unchanged).</summary>
        public static Vector3 PushOut(Vector3 p, float radius)
        {
            if (HasCoast)
            {
                float d = Vector3.Dot(new Vector3(p.x, 0f, p.z), SeaDir);
                if (d < CoastLimit) p += SeaDir * (CoastLimit - d);
            }
            for (int i = 0; i < circles.Count; i++)
            {
                Vector3 dv = new Vector3(p.x - circles[i].c.x, 0f, p.z - circles[i].c.z);
                float m = dv.magnitude, min = circles[i].r + radius;
                if (m < min)
                {
                    if (m < 0.01f) dv = SeaDir; else dv /= m;
                    p += dv * (min - m);
                }
            }
            for (int i = 0; i < boxes.Count; i++)
            {
                Box b = boxes[i];
                Vector3 dv = new Vector3(p.x - b.c.x, 0f, p.z - b.c.z);
                float lx = Vector3.Dot(dv, b.ax), lz = Vector3.Dot(dv, b.az);
                float px = b.hx + radius - Mathf.Abs(lx), pz = b.hz + radius - Mathf.Abs(lz);
                if (px > 0f && pz > 0f)
                {
                    if (px < pz) p += b.ax * (lx >= 0f ? px : -px);
                    else p += b.az * (lz >= 0f ? pz : -pz);
                }
            }
            return p;
        }
    }
}
