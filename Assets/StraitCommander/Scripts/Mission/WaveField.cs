using UnityEngine;

namespace StraitCommander.Mission
{
    /// <summary>
    /// One shared wave function used by BOTH the water mesh and everything that floats,
    /// so boats always sit exactly on the visible surface. Sum of 5 travelling sine waves.
    /// </summary>
    public static class WaveField
    {
        struct Wave { public float dx, dz, k, w, amp, phase; }
        static Wave[] waves;
        public static float MaxHeight { get; private set; }

        /// <param name="waveHeight01">0 = calm, 1 = storm (about +-1.9 m).</param>
        public static void Configure(float waveHeight01, int seed)
        {
            float A = Mathf.Lerp(0.10f, 0.65f, Mathf.Clamp01(waveHeight01));
            float[] dirs = { 20f, -35f, 70f, 115f, 165f };
            float[] len = { 140f, 90f, 60f, 45f, 28f };
            float[] frac = { 1f, 0.7f, 0.45f, 0.3f, 0.16f };
            var rng = new System.Random(seed * 31 + 7);
            waves = new Wave[len.Length]; MaxHeight = 0f;
            for (int i = 0; i < waves.Length; i++)
            {
                float a = (dirs[i] + (float)rng.NextDouble() * 20f - 10f) * Mathf.Deg2Rad;
                float k = 2f * Mathf.PI / len[i];
                waves[i] = new Wave { dx = Mathf.Sin(a), dz = Mathf.Cos(a), k = k, w = Mathf.Sqrt(9.81f * k), amp = A * frac[i], phase = (float)rng.NextDouble() * 6.2832f };
                MaxHeight += waves[i].amp;
            }
        }

        public static float Height(float x, float z, float t)
        {
            if (waves == null) return 0f;
            float h = 0f;
            for (int i = 0; i < waves.Length; i++)
            {
                var w = waves[i];
                h += w.amp * Mathf.Sin(w.k * (w.dx * x + w.dz * z) - w.w * t + w.phase);
            }
            return h;
        }

        /// <summary>Height plus slope (dh/dx, dh/dz) for lighting normals.</summary>
        public static float Sample(float x, float z, float t, out float gx, out float gz)
        {
            gx = 0f; gz = 0f;
            if (waves == null) return 0f;
            float h = 0f;
            for (int i = 0; i < waves.Length; i++)
            {
                var w = waves[i];
                float ph = w.k * (w.dx * x + w.dz * z) - w.w * t + w.phase;
                h += w.amp * Mathf.Sin(ph);
                float c = w.amp * w.k * Mathf.Cos(ph);
                gx += c * w.dx; gz += c * w.dz;
            }
            return h;
        }
    }
}
