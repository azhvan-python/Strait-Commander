namespace StraitCommander.Bus
{
    /// <summary>Published when the player's final decision in the inspection chain is applied.</summary>
    public struct InspectionResolved
    {
        public string vesselName;
        public string decision;        // Release / Fine / Detain
        public bool vesselWasGuilty;
        public float justification;    // 0..1
        public float dTraffic, dSecurity, dEnvironment, dReputation;
    }
}

namespace StraitCommander.Bus
{
    public struct MissionStarted { public MissionInput input; }
    public struct LoudhailerFired { }
}

namespace StraitCommander.Bus
{
    /// <summary>Published when identification reveals the suspect and the chase starts.</summary>
    public struct SuspectConfirmed { }
}

namespace StraitCommander.Bus
{
    /// <summary>Published at the end of every game day by the traffic simulation.</summary>
    public struct DayEnded
    {
        public int day, completed, inspections, caught, innocentsStopped;
        public float avgDelayMin, traffic, security, environment, reputation;
    }
}
