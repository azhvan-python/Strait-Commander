using UnityEngine;

namespace StraitCommander.Mission
{
    /// <summary>Ordinary traffic. It drifts off its heading now and then, exactly like the suspect does while unaware.</summary>
    public class CivilianBoat : MonoBehaviour
    {
        [Tooltip("Cruising speed in metres per second.")]
        public float speed = 6f;
        public float arena = 900f;
        public float radius = 8f;
        public ModelRig rig;
        float targetYaw, wanderTimer, actualSpeed;
        float noiseSeed;

        void Start()
        {
            targetYaw = transform.eulerAngles.y; wanderTimer = Random.Range(3f, 8f);
            actualSpeed = speed * Random.Range(0.82f, 0.96f);
            noiseSeed = Random.value * 100f;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            wanderTimer -= dt;
            if (wanderTimer <= 0f) { targetYaw += Random.Range(-18f, 18f); wanderTimer = Random.Range(5f, 11f); }
            Vector3 p = transform.position;
            if (p.magnitude > arena * 0.88f) targetYaw = MissionMath.Bearing(p, Vector3.zero);
            if (WorldBounds.NearCoast(p, 180f))
            {
                float sea = WorldBounds.SeaBearing();
                // Bias the turn away from land early, rather than letting collision push the boat sideways.
                targetYaw = Mathf.LerpAngle(targetYaw, sea, Mathf.InverseLerp(180f, 35f, Vector3.Dot(p, WorldBounds.SeaDir) - WorldBounds.CoastLimit));
            }
            float waveFade = WaterSurface.WaveFadeAt(p);
            WaveField.Sample(p.x, p.z, Time.time, out float gx, out float gz);
            float headingRad = transform.eulerAngles.y * Mathf.Deg2Rad;
            float alongSlope = (gx * Mathf.Sin(headingRad) + gz * Mathf.Cos(headingRad)) * waveFade;
            float waveSpeed = Mathf.Clamp(1f - alongSlope * 0.8f, 0.88f, 1.12f);
            float desiredSpeed = speed * waveSpeed * (0.94f + 0.06f * Mathf.PerlinNoise(Time.time * 0.18f, noiseSeed));
            actualSpeed = Mathf.MoveTowards(actualSpeed, desiredSpeed, Mathf.Max(0.5f, speed * 0.12f) * dt);
            float speed01 = Mathf.Clamp01(actualSpeed / Mathf.Max(1f, speed));
            float turnRate = Mathf.Lerp(22f, 11f, speed01);
            float yaw = Mathf.MoveTowardsAngle(transform.eulerAngles.y, targetYaw, turnRate * dt);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            Vector3 proposed = p + transform.forward * actualSpeed * dt;
            Vector3 resolved = WorldBounds.PushOut(proposed, radius);
            if ((resolved - proposed).sqrMagnitude > 0.01f)
            {
                Vector3 away = resolved - proposed;
                if (away.sqrMagnitude > 0.01f) targetYaw = Mathf.Atan2(away.x, away.z) * Mathf.Rad2Deg;
                actualSpeed *= 0.72f;
            }
            transform.position = resolved;
            if (rig != null)
            {
                rig.Speed01 = speed01;
                rig.Rudder = Mathf.Clamp(Mathf.DeltaAngle(yaw, targetYaw) / 35f, -1f, 1f);
                rig.SetWakeSpeed(actualSpeed, speed);
            }
        }
    }
}
