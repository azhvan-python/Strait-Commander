using System;

namespace StraitCommander.Mission.Core
{
    /// <summary>Pure C# pressure meter 0..100. No Unity types.</summary>
    public class PressureMeter
    {
        public float Value { get; private set; }
        public float Gain = 1f;               // 1 / target nerve
        public float WarningRange = 120f;
        public float WarningPressure = 15f;
        public float CutOffPerSec = 20f;
        public float DecayPerSec = 5f;
        public float ProximityPerSec = 6f;
        public float SearchlightPerSec = 4f;

        public void Reset(float v = 0f) { Value = Clamp(v); }

        public void AddWarning() { Value = Clamp(Value + WarningPressure * Gain); }
        public void AddImpact(float amount) { Value = Clamp(Value + amount * Gain); }

        public void Tick(float dt, float distance, bool cutOff, bool searchlightLit)
        {
            float delta = 0f;
            if (distance <= WarningRange)
            {
                float closeness = 1f - distance / WarningRange;
                delta += ProximityPerSec * closeness * Gain;
                if (closeness < 0.25f) delta -= DecayPerSec; // barely in range: still fades
            }
            else delta -= DecayPerSec;

            if (cutOff) delta += CutOffPerSec * Gain;
            if (searchlightLit) delta += SearchlightPerSec * Gain;
            Value = Clamp(Value + delta * dt);
        }

        static float Clamp(float v) { return Math.Max(0f, Math.Min(100f, v)); }
    }
}
