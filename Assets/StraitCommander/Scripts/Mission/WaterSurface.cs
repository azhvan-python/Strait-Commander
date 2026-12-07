using UnityEngine;

namespace StraitCommander.Mission
{
    /// <summary>
    /// A round water mesh centred on the camera. Fine near the camera, coarse far away, flat at the horizon.
    /// Heights come from WaveField every frame, so the sea really moves and matches the floating boats.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public class WaterSurface : MonoBehaviour
    {
        static WaterSurface activeSurface;
        public Transform follow;
        public float maxRadius = 9000f;
        public float waveFadeStart = 900f, waveFadeEnd = 1500f;

        const int Rings = 150, Segs = 192;
        Mesh mesh; Vector3[] verts, norms; Vector2[] uvs;
        float[] ringR, cosA, sinA;

        void Awake() { activeSurface = this; }

        /// <summary>Wave fade shared by the rendered surface and boats riding on it.</summary>
        public static float WaveFadeAt(Vector3 position)
        {
            if (activeSurface == null || activeSurface.follow == null) return 1f;
            Vector3 center = activeSurface.follow.position;
            float dx = position.x - center.x, dz = position.z - center.z;
            float distance = Mathf.Sqrt(dx * dx + dz * dz);
            return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(activeSurface.waveFadeStart, activeSurface.waveFadeEnd, distance));
        }

        void Start()
        {
            ringR = new float[Rings]; cosA = new float[Segs]; sinA = new float[Segs];
            float a = 1.2f, b = (maxRadius - a * (Rings - 1)) / Mathf.Pow(Rings - 1, 3);
            for (int j = 0; j < Rings; j++) ringR[j] = a * j + b * j * j * j;
            for (int i = 0; i < Segs; i++) { float ang = i * 2f * Mathf.PI / Segs; cosA[i] = Mathf.Cos(ang); sinA[i] = Mathf.Sin(ang); }

            int n = Rings * Segs;
            verts = new Vector3[n]; norms = new Vector3[n]; uvs = new Vector2[n];
            var tans = new Vector4[n]; for (int i = 0; i < n; i++) tans[i] = new Vector4(1, 0, 0, 1);

            // Both windings, so the surface is visible whatever the shader's culling is.
            var tris = new int[(Rings - 1) * Segs * 12]; int t = 0;
            for (int j = 0; j < Rings - 1; j++)
                for (int i = 0; i < Segs; i++)
                {
                    int i1 = (i + 1) % Segs;
                    int p00 = j * Segs + i, p01 = j * Segs + i1, p10 = (j + 1) * Segs + i, p11 = (j + 1) * Segs + i1;
                    tris[t++] = p00; tris[t++] = p01; tris[t++] = p10;
                    tris[t++] = p01; tris[t++] = p11; tris[t++] = p10;
                    tris[t++] = p00; tris[t++] = p10; tris[t++] = p01;
                    tris[t++] = p01; tris[t++] = p10; tris[t++] = p11;
                }

            mesh = new Mesh { name = "WaterSurface" };
            mesh.MarkDynamic();
            Rebuild(Vector3.zero, 0f);
            mesh.triangles = tris; mesh.tangents = tans;
            GetComponent<MeshFilter>().sharedMesh = mesh;
        }

        void LateUpdate()
        {
            if (mesh == null) return;
            Vector3 c = follow != null ? follow.position : Vector3.zero;
            Rebuild(c, Time.time);
        }

        void Rebuild(Vector3 c, float time)
        {
            for (int j = 0; j < Rings; j++)
            {
                float r = ringR[j];
                float fade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(waveFadeStart, waveFadeEnd, r));
                bool waves = fade > 0.001f;
                for (int i = 0; i < Segs; i++)
                {
                    int idx = j * Segs + i;
                    float x = c.x + cosA[i] * r, z = c.z + sinA[i] * r;
                    float h = 0f, gx = 0f, gz = 0f;
                    if (waves) { h = WaveField.Sample(x, z, time, out gx, out gz) * fade; gx *= fade; gz *= fade; }
                    verts[idx] = new Vector3(x, h, z);
                    norms[idx] = waves ? new Vector3(-gx, 1f, -gz).normalized : Vector3.up;
                    uvs[idx] = new Vector2(x / 15f, z / 15f);
                }
            }
            mesh.vertices = verts; mesh.normals = norms; mesh.uv = uvs;
            mesh.bounds = new Bounds(new Vector3(c.x, 0f, c.z), new Vector3(maxRadius * 2f, 40f, maxRadius * 2f));
        }
    }
}
