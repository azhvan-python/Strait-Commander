using UnityEngine;

namespace StraitCommander.Mission
{
    /// <summary>
    /// Makes a boat ride the waves: heave (up/down), pitch and roll from the wave slope under the hull,
    /// plus bow-up trim with speed and banking in turns. Only the visual child is moved; gameplay movement is untouched.
    /// </summary>
    public class BoatBuoyancy : MonoBehaviour
    {
        public Transform pivot;       // visual child that is lifted and tilted
        public ModelRig rig;          // speed / rudder come from here
        public float length = 14f, beam = 4f;
        public float planingLift = 0.3f;     // metres the hull rises at full speed

        float heave, heaveVelocity; Quaternion rot = Quaternion.identity; bool init;

        void LateUpdate()
        {
            if (pivot == null) return;
            Vector3 p = transform.position;
            Vector3 f = transform.forward; f.y = 0f; f.Normalize();
            Vector3 r = Vector3.Cross(Vector3.up, f);
            float t = Time.time, hl = length * 0.4f, hb = beam * 0.5f;
            float waveFade = WaterSurface.WaveFadeAt(p);

            float bow = WaveField.Height(p.x + f.x * hl, p.z + f.z * hl, t) * waveFade;
            float stern = WaveField.Height(p.x - f.x * hl, p.z - f.z * hl, t) * waveFade;
            float port = WaveField.Height(p.x - r.x * hb, p.z - r.z * hb, t) * waveFade;
            float star = WaveField.Height(p.x + r.x * hb, p.z + r.z * hb, t) * waveFade;
            float centre = (bow + stern + port + star) * 0.25f;

            Vector3 along = new Vector3(f.x * hl * 2f, bow - stern, f.z * hl * 2f);
            Vector3 across = new Vector3(r.x * hb * 2f, star - port, r.z * hb * 2f);
            Vector3 n = Vector3.Cross(along, across).normalized;      // surface up-vector

            float sp = rig != null ? Mathf.Clamp01(rig.Speed01) : 0f;
            float rd = rig != null ? Mathf.Clamp(rig.Rudder, -1f, 1f) : 0f;
            n = (n - f * (0.10f * sp) - r * (0.12f * sp * rd)).normalized;  // bow-up when fast, lean into the turn

            Vector3 right = Vector3.Cross(n, f).normalized;
            Vector3 fwd = Vector3.Cross(right, n);
            Quaternion target = Quaternion.LookRotation(fwd, n);

            float dt = Time.deltaTime;
            float heavy = Mathf.Clamp01(length / 45f);
            float targetHeave = centre + sp * planingLift;
            if (!init)
            {
                rot = target;
                heave = targetHeave;
                heaveVelocity = 0f;
            }
            else
            {
                float rotationResponse = Mathf.Lerp(6f, 3.5f, heavy);
                rot = Quaternion.Slerp(rot, target, 1f - Mathf.Exp(-rotationResponse * dt));

                // A damped spring lets the hull lag and bob naturally instead of snapping to wave height.
                float spring = Mathf.Lerp(13f, 8f, heavy);
                float damping = 2f * Mathf.Sqrt(spring) * Mathf.Lerp(0.82f, 0.95f, heavy);
                float acceleration = (targetHeave - heave) * spring - heaveVelocity * damping;
                heaveVelocity = Mathf.Clamp(heaveVelocity + acceleration * dt, -4f, 4f);
                heave += heaveVelocity * dt;
            }
            init = true;

            pivot.position = new Vector3(p.x, heave, p.z);
            pivot.rotation = rot;
        }
    }
}
