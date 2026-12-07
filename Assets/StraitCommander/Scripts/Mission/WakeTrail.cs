using System.Collections.Generic;
using UnityEngine;

namespace StraitCommander.Mission
{
    /// <summary>Short water-plane foam trail built from recent boat positions and conformed to the shared waves.</summary>
    [DisallowMultipleComponent]
    public class WakeTrail : MonoBehaviour
    {
        public float beam = 4f;
        public float length = 26f;
        public float minSpeed = 2.5f;
        public float sternOffset = 2f;
        public Transform boat;

        const float MinSampleInterval = 0.04f;
        const int MaxSamples = 20;
        readonly List<Vector3> samples = new List<Vector3>(MaxSamples);
        readonly List<float> ages = new List<float>(MaxSamples);
        readonly List<Vector3> vertices = new List<Vector3>(MaxSamples * 2);
        readonly List<Color> colors = new List<Color>(MaxSamples * 2);
        readonly List<Vector2> uv = new List<Vector2>(MaxSamples * 2);
        readonly List<int> triangles = new List<int>((MaxSamples - 1) * 6);
        Mesh mesh;
        Material material;
        MeshFilter filter;
        MeshRenderer meshRenderer;
        float sampleTimer;
        float currentSpeed;
        float speedFraction;

        public void SetSpeed(float metresPerSecond, float maxSpeed)
        {
            currentSpeed = Mathf.Max(0f, metresPerSecond);
            speedFraction = Mathf.Clamp01(currentSpeed / Mathf.Max(1f, maxSpeed));
        }

        void Awake()
        {
            filter = gameObject.AddComponent<MeshFilter>();
            meshRenderer = gameObject.AddComponent<MeshRenderer>();
            mesh = new Mesh { name = "BoatWake" };
            mesh.MarkDynamic();
            filter.sharedMesh = mesh;
            // Keep the known working sprite shader first: URP's runtime Unlit
            // transparency variants may be stripped when no matching asset exists.
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Unlit/Transparent");
            if (shader != null)
            {
                material = new Material(shader) { name = "BoatWakeMaterial", renderQueue = 3000 };
                material.color = Color.white;
                if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);
                if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
                if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", Texture2D.whiteTexture);
                // URP Unlit is opaque by default. Explicitly enable alpha blending for
                // the per-vertex fade used by the wake mesh.
                if (material.HasProperty("_Surface"))
                {
                    material.SetFloat("_Surface", 1f);
                    material.SetFloat("_Blend", 0f);
                    material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    material.SetFloat("_ZWrite", 0f);
                    material.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
                    material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                }
                else if (material.HasProperty("_Cull"))
                    material.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
                meshRenderer.sharedMaterial = material;
            }
            meshRenderer.enabled = material != null;
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            for (int i = ages.Count - 1; i >= 0; i--)
            {
                ages[i] += dt;
                if (ages[i] > 2.4f) { ages.RemoveAt(i); samples.RemoveAt(i); }
            }
            while (samples.Count > 1 && MissionMath.Flat(samples[0], samples[samples.Count - 1]) > length)
            {
                samples.RemoveAt(samples.Count - 1);
                ages.RemoveAt(ages.Count - 1);
            }

            sampleTimer += dt;
            float sampleInterval = Mathf.Clamp(beam * 0.4f / Mathf.Max(minSpeed, currentSpeed), MinSampleInterval, 0.16f);
            if (currentSpeed >= minSpeed && sampleTimer >= sampleInterval)
            {
                sampleTimer %= sampleInterval;
                Vector3 point = boat != null ? boat.TransformPoint(Vector3.back * sternOffset) : transform.position;
                if (samples.Count == 0 || MissionMath.Flat(samples[0], point) > 0.7f)
                {
                    samples.Insert(0, point);
                    ages.Insert(0, 0f);
                    if (samples.Count > MaxSamples) { samples.RemoveAt(samples.Count - 1); ages.RemoveAt(ages.Count - 1); }
                }
            }
            Rebuild();
        }

        void Rebuild()
        {
            int count = samples.Count;
            if (count < 2 || material == null) { mesh.Clear(); meshRenderer.enabled = false; return; }
            meshRenderer.enabled = true;
            vertices.Clear(); colors.Clear(); uv.Clear(); triangles.Clear();
            // The center churn and the two broken, diverging shoulders make the
            // classic V-shaped wake visible from a distance without a solid ribbon.
            AddRibbon(count, 0);
            AddRibbon(count, -1);
            AddRibbon(count, 1);
            mesh.Clear();
            mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetUVs(0, uv); mesh.SetTriangles(triangles, 0, false);
            mesh.RecalculateBounds();
        }

        void AddRibbon(int count, int branch)
        {
            int firstVertex = vertices.Count;
            float traveled = 0f;
            // Keep the wake readable as soon as the boat is underway; a pure
            // speed/maxSpeed ratio made it almost transparent at normal speeds.
            float speedGain = Mathf.Lerp(0.52f, 1f, speedFraction);

            for (int i = 0; i < count; i++)
            {
                Vector3 here = samples[i];
                if (i > 0) traveled += MissionMath.Flat(samples[i - 1], here);
                Vector3 tangent;
                if (i == 0) tangent = samples[0] - samples[1];
                else if (i == count - 1) tangent = samples[i - 1] - samples[i];
                else tangent = samples[i - 1] - samples[i + 1];
                tangent.y = 0f;
                if (tangent.sqrMagnitude < 0.001f) tangent = transform.forward;
                tangent.Normalize();
                Vector3 side = new Vector3(-tangent.z, 0f, tangent.x);

                float age01 = Mathf.Clamp01(ages[i] / 2.4f);
                float fade = (1f - age01) * (1f - age01);
                fade *= 1f - Mathf.SmoothStep(length * 0.72f, length, traveled);
                float centerOffset = 0f;
                float halfWidth = beam * Mathf.Lerp(0.07f, 0.12f, speedFraction);
                float alpha = fade * speedGain * 0.62f;

                if (branch != 0)
                {
                    float sign = branch < 0 ? -1f : 1f;
                    float spread = 0.19f * traveled + beam * 0.2f;
                    float ripple = Mathf.Sin(traveled * 0.19f + (sign > 0f ? 2.7f : 0f)) * beam * 0.035f;
                    centerOffset = sign * spread + ripple;
                    halfWidth = beam * Mathf.Lerp(0.11f, 0.17f, speedFraction);
                    float breakup = Mathf.PerlinNoise(traveled * 0.16f + branch * 9.7f, 2.4f);
                    breakup = Mathf.Lerp(0.12f, 1f, Mathf.SmoothStep(0.28f, 0.76f, breakup));
                    alpha = fade * speedGain * 0.78f * breakup;
                }

                float v = i / (float)Mathf.Max(1, count - 1);
                float waterFade = WaterSurface.WaveFadeAt(here);
                AddWakeVertex(here + side * (centerOffset - halfWidth), alpha * waterFade, 0f, v);
                AddWakeVertex(here + side * (centerOffset + halfWidth), alpha * waterFade, 1f, v);
            }

            for (int i = 0; i < count - 1; i++)
                AddQuad(firstVertex + i * 2, firstVertex + i * 2 + 1, firstVertex + i * 2 + 2, firstVertex + i * 2 + 3);
        }

        void AddWakeVertex(Vector3 point, float alpha, float u, float v)
        {
            float waterFade = WaterSurface.WaveFadeAt(point);
            point.y = WaveField.Height(point.x, point.z, Time.time) * waterFade + 0.035f;
            vertices.Add(transform.InverseTransformPoint(point));
            colors.Add(new Color(1f, 1f, 1f, alpha));
            uv.Add(new Vector2(u, v));
        }

        void AddQuad(int a, int b, int c, int d)
        {
            // This ordering gives the strips upward-facing normals. The previous
            // winding exposed their backs to the water renderer and read as black slashes.
            triangles.Add(a); triangles.Add(c); triangles.Add(b);
            triangles.Add(b); triangles.Add(c); triangles.Add(d);
        }

        void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
            if (material != null) Destroy(material);
        }
    }
}
