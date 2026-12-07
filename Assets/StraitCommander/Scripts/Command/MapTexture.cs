using System.Collections.Generic;
using UnityEngine;
using StraitCommander.Sim.Traffic;

namespace StraitCommander.Command
{
    /// <summary>
    /// Builds the base map picture. If Resources/Map/base_map.png exists it is used (this is where the final art goes).
    /// Otherwise the schematic land polygons from traffic_map.json are painted with textured terrain, beach edges and bathymetric water.
    /// </summary>
    public static class MapTexture
    {
        public static Texture2D Build(TrafficConfig cfg)
        {
            var custom = Resources.Load<Texture2D>("Map/base_map");
            if (custom != null) return custom;

            int w = 1024, h = Mathf.Max(64, Mathf.RoundToInt(w * cfg.mapHeight / cfg.mapWidth));
            var land = new bool[w * h];
            if (cfg.land != null) foreach (var poly in cfg.land) Fill(poly.points, land, w, h, cfg.mapWidth, cfg.mapHeight);

            // Distance fields give the water a readable shallow-to-deep transition
            // and keep the coastline detail tied to the actual map polygons.
            float[] seaDistance = DistanceField(land, w, h, true);
            float[] landDistance = DistanceField(land, w, h, false);
            var px = new Color32[w * h];
            Color deep = new Color(0.025f, 0.12f, 0.25f);
            Color mid = new Color(0.045f, 0.29f, 0.43f);
            Color shallow = new Color(0.16f, 0.48f, 0.55f);
            Color shore = new Color(0.78f, 0.72f, 0.57f);
            Color inland = new Color(0.68f, 0.63f, 0.49f);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    float d = land[i] ? landDistance[i] : seaDistance[i];
                    float broad = Mathf.PerlinNoise(x * 0.006f + 17.3f, y * 0.006f + 8.1f) - 0.5f;
                    float detail = Mathf.PerlinNoise(x * 0.027f + 3.7f, y * 0.027f + 21.4f) - 0.5f;
                    float grain = Mathf.PerlinNoise(x * 0.11f + 41.2f, y * 0.11f + 6.9f) - 0.5f;
                    Color c;
                    if (land[i])
                    {
                        float shoreBlend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(d / 12f));
                        c = Color.Lerp(shore, inland, shoreBlend);
                        float terrain = broad * 0.055f + detail * 0.025f + grain * 0.008f;
                        c += new Color(terrain, terrain * 0.96f, terrain * 0.82f, 0f);
                        // A narrow warm beach edge separates islands from the sea.
                        float beach = 1f - Mathf.Clamp01(d / 2.3f);
                        c = Color.Lerp(c, new Color(0.91f, 0.81f, 0.61f), beach * 0.68f);
                    }
                    else
                    {
                        float depth = Mathf.Clamp01(d / 54f);
                        float depthBlend = Mathf.SmoothStep(0f, 1f, depth);
                        c = Color.Lerp(shallow, mid, Mathf.Min(1f, depthBlend * 1.8f));
                        if (depthBlend > 0.5f) c = Color.Lerp(c, deep, (depthBlend - 0.5f) * 1.35f);
                        float waterNoise = broad * 0.025f + detail * 0.012f + grain * 0.004f;
                        c += new Color(waterNoise * 0.7f, waterNoise, waterNoise * 1.05f, 0f);

                        // Subtle bathymetric contours add scale without competing with icons.
                        float contour = 0f;
                        contour = Mathf.Max(contour, 1f - Mathf.Clamp01(Mathf.Abs(d - 14f) / 1.8f));
                        contour = Mathf.Max(contour, 1f - Mathf.Clamp01(Mathf.Abs(d - 31f) / 2.2f));
                        contour = Mathf.Max(contour, 1f - Mathf.Clamp01(Mathf.Abs(d - 55f) / 2.8f));
                        c = Color.Lerp(c, new Color(0.27f, 0.59f, 0.64f), contour * 0.20f);
                    }
                    c.a = 1f; px[i] = c;
                }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(px); tex.Apply();
            return tex;
        }

        // Two-pass chamfer distance transform (orthogonal + diagonal neighbors).
        // The small diagonal error is not visible at the map's display scale.
        static float[] DistanceField(bool[] land, int w, int h, bool targetLand)
        {
            const float diagonal = 1.41421356f;
            const float far = 100000f;
            var distance = new float[land.Length];
            for (int i = 0; i < distance.Length; i++)
                distance[i] = land[i] == targetLand ? 0f : far;

            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    if (x > 0) distance[i] = Mathf.Min(distance[i], distance[i - 1] + 1f);
                    if (y > 0) distance[i] = Mathf.Min(distance[i], distance[i - w] + 1f);
                    if (x > 0 && y > 0) distance[i] = Mathf.Min(distance[i], distance[i - w - 1] + diagonal);
                    if (x + 1 < w && y > 0) distance[i] = Mathf.Min(distance[i], distance[i - w + 1] + diagonal);
                }

            for (int y = h - 1; y >= 0; y--)
                for (int x = w - 1; x >= 0; x--)
                {
                    int i = y * w + x;
                    if (x + 1 < w) distance[i] = Mathf.Min(distance[i], distance[i + 1] + 1f);
                    if (y + 1 < h) distance[i] = Mathf.Min(distance[i], distance[i + w] + 1f);
                    if (x + 1 < w && y + 1 < h) distance[i] = Mathf.Min(distance[i], distance[i + w + 1] + diagonal);
                    if (x > 0 && y + 1 < h) distance[i] = Mathf.Min(distance[i], distance[i + w - 1] + diagonal);
                }
            return distance;
        }

        // even-odd scanline polygon fill; map y points down, texture rows go up, so rows are flipped
        static void Fill(float[] pts, bool[] land, int w, int h, float mw, float mh)
        {
            if (pts == null || pts.Length < 6) return;
            int n = pts.Length / 2; var xs = new List<float>();
            for (int py = 0; py < h; py++)
            {
                float y = (py + 0.5f) / h * mh; xs.Clear();
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n; float y1 = pts[i * 2 + 1], y2 = pts[j * 2 + 1];
                    if ((y1 <= y && y2 > y) || (y2 <= y && y1 > y))
                    {
                        float x1 = pts[i * 2], x2 = pts[j * 2];
                        xs.Add(x1 + (y - y1) / (y2 - y1) * (x2 - x1));
                    }
                }
                xs.Sort();
                for (int k = 0; k + 1 < xs.Count; k += 2)
                {
                    int xa = Mathf.Clamp(Mathf.RoundToInt(xs[k] / mw * w), 0, w - 1), xb = Mathf.Clamp(Mathf.RoundToInt(xs[k + 1] / mw * w), 0, w - 1);
                    for (int x = xa; x <= xb; x++) land[(h - 1 - py) * w + x] = true;
                }
            }
        }

    }
}
