using UnityEngine;

namespace StraitCommander.Mission
{
    /// <summary>
    /// Player boat: throttle lever, rudder, brake. No physics engine, but speed is NOT fixed to the lever:
    /// speed = thrust - water resistance, so it builds up gradually, coasts when you let go, drops in hard turns,
    /// slows going up a wave and surges down it, and flickers a little with engine/sea noise.
    /// maxSpeed is the top speed at full throttle in calm water.
    /// </summary>
    public class PatrolBoat : MonoBehaviour
    {
        public float maxSpeed = 26f, accel = 6f, brakeDecel = 14f, turnRate = 60f, drift = 1.6f;
        public float speedMul = 1f;
        public float throttleRate = 0.5f;     // how fast the throttle lever moves (per second)
        public float turnDrag = 0.35f;        // speed lost in hard turns (0 = none)
        public float waveSlopeEffect = 1.5f;  // how much wave slope speeds up / slows down the boat
        public float roughness;               // 0..1 sea state, more resistance when rough
        public bool InputEnabled = true;
        public float radius = 7f;
        public ModelRig rig;
        public float Speed { get; private set; }
        public float Lever { get; private set; }
        public Vector3 Velocity { get; private set; }
        float worldCollisionSpeed;
        float rudder;

        public void Configure(MissionTuning t)
        {
            radius = t.collisionRadius; maxSpeed = t.patrolMaxSpeed; turnDrag = t.patrolTurnDrag; throttleRate = t.patrolThrottleRate; waveSlopeEffect = t.waveSlopeEffect; accel = t.patrolAccel; brakeDecel = t.patrolBrake; turnRate = t.patrolTurnRate;
        }

        public void Nudge(Vector3 delta) { delta.y = 0; transform.position += delta; }

        /// <summary>Hitting something solid takes the way off the boat.</summary>
        public void Bump() { Speed *= 0.6f; Velocity *= 0.6f; }

        public float ConsumeWorldCollisionSpeed()
        {
            float speed = worldCollisionSpeed;
            worldCollisionSpeed = 0f;
            return speed;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            float th = 0, rd = 0; bool brake = false;
            if (InputEnabled) { th = PlayerInputReader.Throttle(); rd = PlayerInputReader.Rudder(); brake = PlayerInputReader.Brake(); }

            Lever = Mathf.Clamp(Lever + th * throttleRate * dt, -0.25f, 1f);
            if (brake) Lever = Mathf.MoveTowards(Lever, 0f, 4.0f * dt);
            if (!InputEnabled) Lever = Mathf.MoveTowards(Lever, 0f, 0.5f * dt);

            rudder = Mathf.MoveTowards(rudder, rd, 2.2f * dt);

            // --- forces (acceleration units, m/s^2) ---
            float surge = 1f + 0.08f * (Mathf.PerlinNoise(Time.time * 0.8f, 7.3f) * 2f - 1f);        // engine and sea flicker
            // Braking releases the throttle immediately, so engine thrust cannot fight the brake.
            float effectiveLever = brake ? 0f : Lever;
            float thrust = accel * effectiveLever * speedMul * surge;
            float safeMaxSpeed = Mathf.Max(1f, maxSpeed);
            float c1 = 0.3f * accel / safeMaxSpeed;                                                   // hull friction (linear)
            float c2 = 0.7f * accel / (safeMaxSpeed * safeMaxSpeed) * (1f + 0.5f * roughness);       // wave-making drag (quadratic)
            float drag = c1 * Speed + c2 * Speed * Mathf.Abs(Speed);
            float speed01 = Mathf.Clamp01(Mathf.Abs(Speed) / safeMaxSpeed);
            float turnLoss = turnDrag * accel * Mathf.Abs(rudder) * speed01 * speed01 * Mathf.Sign(Speed);                          // scrubbing speed in a hard turn
            Vector3 fl = transform.forward; fl.y = 0f; fl.Normalize();
            Vector3 pp = transform.position;
            float gx, gz;
            WaveField.Sample(pp.x, pp.z, Time.time, out gx, out gz);
            float slope = (gx * fl.x + gz * fl.z) * WaterSurface.WaveFadeAt(pp);
            float waveA = -9.81f * slope * waveSlopeEffect;                                           // uphill slows, downhill speeds up

            float a = thrust - drag - turnLoss + waveA;
            float newSpeed = Speed + a * dt;
            if (brake)
            {
                newSpeed = Mathf.MoveTowards(newSpeed, 0f, brakeDecel * dt);
            }
            // Waves can add energy, but must never push the boat beyond its configured top speed.
            // Reverse remains available for maneuvering at a lower limit.
            Speed = Mathf.Clamp(newSpeed, -safeMaxSpeed * 0.25f, safeMaxSpeed);
            if (Mathf.Abs(Speed) < 0.03f && Mathf.Abs(effectiveLever) < 0.01f) Speed = 0f;
            if (rig != null) { rig.Speed01 = Mathf.Abs(Speed) / safeMaxSpeed; rig.Rudder = rudder; rig.SetWakeSpeed(Mathf.Abs(Speed), safeMaxSpeed); }
            float steer = Mathf.Clamp01(Mathf.Abs(Speed) / (safeMaxSpeed * 0.35f));
            transform.Rotate(0, rudder * turnRate * steer * Mathf.Sign(Speed) * dt, 0);

            Velocity = Vector3.Lerp(Velocity, transform.forward * Speed, 1f - Mathf.Exp(-drift * dt));
            Vector3 proposed = transform.position + new Vector3(Velocity.x, 0, Velocity.z) * dt;
            Vector3 resolved = WorldBounds.PushOut(proposed, radius);
            if ((resolved - proposed).sqrMagnitude > 0.0004f)
            {
                worldCollisionSpeed = Mathf.Max(worldCollisionSpeed, Mathf.Abs(Speed));
                Bump();
            }
            transform.position = resolved;
        }
    }
}
