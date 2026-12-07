using System.Collections.Generic;

namespace StraitCommander.Sim.Inspection
{
    public enum ChainStage { Detection, RadioWarning, Inspection, Decision, Consequences }
    public enum RadioResponse { Responds, Silent, Lies }
    public enum ViolationKind { None, Smuggling, Pollution }
    public enum Decision { Release = 0, Fine = 1, Detain = 2 }
    public enum InspectionApproach { Quick, Thorough, Skip }
    public enum InspectionFinding { NotInspected, Clean, Inconclusive, Violation }

    /// <summary>A suspicious vessel. Flags are visible to the player; violation/severity are hidden ground truth.</summary>
    public class SuspicionCase
    {
        public string id, vesselName, company, declaredCargo;
        public bool cargoMismatch, abnormalRoute, aisOff;      // visible (step 1: detection)
        public ViolationKind violation = ViolationKind.None;   // hidden
        public float severity;                                 // hidden, 0..1
        public bool IsGuilty { get { return violation != ViolationKind.None; } }
    }

    /// <summary>Changes caused by a decision, plus readable explanations for the end-of-day report.</summary>
    public class Effects
    {
        public float dTraffic, dSecurity, dEnvironment, dReputation, dSmuggling, dPollution;
        public List<string> notes = new List<string>();
    }
}
