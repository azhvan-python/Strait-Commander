using System.Collections.Generic;
using UnityEngine;
using StraitCommander.Mission.Core;

namespace StraitCommander.Mission
{
    /// <summary>Moves the target according to the TargetBrain state.</summary>
    public class TargetBoat : MonoBehaviour
    {
        public TargetBrain Brain = new TargetBrain();
        public string TypeId;
        public bool IsDecoy;
        public float maxSpeed = 20, agility = 60, nerve = 1, fuel = 200;
        public float radius = 6f;
        public ModelRig rig;
        public float Speed { get; private set; }

        List<Vector3> zones; float zoneRadius, arena;
        float t, panicTimer, panicHeading, cruiseHeading, cruiseTimer, noiseSeed;
        System.Random rng;

        public void Init(TargetTypeDef def, MissionTuning T, List<Vector3> escapeZones, int seed)
        {
            TypeId = def.id; IsDecoy = def.id == "decoy_civilian";
            radius = def.radius; maxSpeed = def.maxSpeed; agility = def.agility; nerve = def.nerve; fuel = def.fuel;
            zones = escapeZones; zoneRadius = T.escapeZoneRadius; arena = T.arenaRadius;
            rng = new System.Random(seed * 7919 + 13);
            noiseSeed = (seed % 1000) * 3.1f + 0.5f;
            Brain.SurrenderThreshold = T.surrenderThreshold;
            Brain.EscapePressure = T.escapePressure;
            cruiseHeading = transform.eulerAngles.y;
        }

        float Rand(float a, float b) { return a + (float)rng.NextDouble() * (b - a); }

        public float DistToEscape()
        {
            float best = float.MaxValue;
            foreach (var z in zones) best = Mathf.Min(best, MissionMath.Flat(transform.position, z));
            return Mathf.Max(0f, best - zoneRadius);
        }

        Vector3 NearestZone()
        {
            Vector3 b = zones[0]; float bd = float.MaxValue;
            foreach (var z in zones) { float d = MissionMath.Flat(transform.position, z); if (d < bd) { bd = d; b = z; } }
            return b;
        }

        public void Tick(float dt, float pressure, Vector3 playerPos)
        {
            t += dt;
            Brain.Tick(dt, pressure, MissionMath.Flat(transform.position, playerPos), DistToEscape());

            float cur = transform.eulerAngles.y, desired = cur, frac = 0f;
            switch (Brain.State)
            {
                case TargetState.Cruising:
                    cruiseTimer -= dt;
                    if (cruiseTimer <= 0) { cruiseHeading += Rand(-25, 25); cruiseTimer = Rand(4, 9); }
                    if (transform.position.magnitude > arena) cruiseHeading = MissionMath.Bearing(transform.position, Vector3.zero);
                    if (WorldBounds.NearCoast(transform.position, 150f)) cruiseHeading = WorldBounds.SeaBearing();
                    desired = cruiseHeading; frac = 0.35f; break;
                case TargetState.Alerted:
                    frac = 0.7f; break;
                case TargetState.Evasive:
                    desired = MissionMath.Bearing(transform.position, NearestZone()) + Mathf.Sin(t * 1.7f) * 28f;
                    frac = 0.85f + 0.15f * Mathf.Sin(t * 2.3f); break;
                case TargetState.Panic:
                    panicTimer -= dt;
                    if (panicTimer <= 0) { panicHeading = cur + Rand(-110, 110); panicTimer = Rand(0.5f, 1.1f); }
                    desired = panicHeading; frac = 1f; break;
                case TargetState.Surrender:
                case TargetState.Escaped:
                    frac = 0f; break;
            }

            // Speed is never perfectly constant: boats lose speed in hard turns and fluctuate with engine and sea.
            frac *= 1f - 0.18f * Mathf.Clamp01(Mathf.Abs(Mathf.DeltaAngle(cur, desired)) / 60f);
            frac *= 1f + 0.06f * (Mathf.PerlinNoise(t * 0.6f, noiseSeed) * 2f - 1f);
            if (fuel <= 0f) frac = Mathf.Min(frac, 0.3f);
            fuel -= frac * dt;

            Speed = Mathf.MoveTowards(Speed, maxSpeed * frac, maxSpeed * 0.22f * dt);
            float yaw = Mathf.MoveTowardsAngle(cur, desired, agility * dt * Mathf.Clamp(0.4f + Speed / Mathf.Max(1f, maxSpeed), 0.4f, 1f));
            transform.rotation = Quaternion.Euler(0, yaw, 0);
            transform.position += transform.forward * Speed * dt;
            transform.position = WorldBounds.PushOut(transform.position, radius);
            if (rig != null) { rig.Speed01 = Speed / Mathf.Max(1f, maxSpeed); rig.Rudder = Mathf.Clamp(Mathf.DeltaAngle(cur, desired) / 45f, -1f, 1f); rig.SetWakeSpeed(Speed, maxSpeed); }
        }
    }
}
