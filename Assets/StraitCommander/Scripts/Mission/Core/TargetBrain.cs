using System;

namespace StraitCommander.Mission.Core
{
    public enum TargetState { Cruising, Alerted, Evasive, Panic, Surrender, Escaped }

    /// <summary>Pure C# state machine for the target. Movement lives in TargetBoat.</summary>
    public class TargetBrain
    {
        public TargetState State { get; private set; } = TargetState.Cruising;
        public float StateTime { get; private set; }

        public float DetectRange = 250f;
        public float SurrenderThreshold = 80f;
        public float EscapePressure = 20f;     // must be below this to escape
        public float EscapeRadius = 5f;        // distance to zone edge
        public float PanicPressure = 55f;
        public float PanicNoEscapeDist = 250f; // farther than this = "no escape route"
        public float ReactionTime = 1.5f;
        public bool Aware = true;              // false = the vessel has not noticed the patrol yet (it keeps cruising)
        float startledTime;

        public void Startled(float duration)
        {
            if (State == TargetState.Escaped || State == TargetState.Surrender) return;
            startledTime = Math.Max(startledTime, Math.Max(0f, duration));
            Set(TargetState.Panic);
        }

        public void Tick(float dt, float pressure, float distToPlayer, float distToEscape)
        {
            if (State == TargetState.Escaped || State == TargetState.Surrender) return;
            startledTime = Math.Max(0f, startledTime - dt);
            StateTime += dt;

            if (pressure >= SurrenderThreshold) { Set(TargetState.Surrender); return; }

            bool atZone = distToEscape <= EscapeRadius && pressure < EscapePressure;

            switch (State)
            {
                case TargetState.Cruising:
                    if ((Aware && distToPlayer <= DetectRange) || pressure > 5f) Set(TargetState.Alerted);
                    break;
                case TargetState.Alerted:
                    if (atZone) Set(TargetState.Escaped);
                    else if (StateTime >= ReactionTime) Set(TargetState.Evasive);
                    break;
                case TargetState.Evasive:
                    if (atZone) Set(TargetState.Escaped);
                    else if (pressure >= PanicPressure && distToEscape > PanicNoEscapeDist) Set(TargetState.Panic);
                    break;
                case TargetState.Panic:
                    if (atZone) Set(TargetState.Escaped);
                    else if (startledTime <= 0f && pressure < PanicPressure - 10f) Set(TargetState.Evasive);
                    break;
            }
        }

        void Set(TargetState s) { State = s; StateTime = 0f; }
    }
}
