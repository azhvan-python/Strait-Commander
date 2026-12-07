namespace StraitCommander.Bus
{
    public enum MissionOutcome { Stopped, Escaped, Timeout, Aborted }

    public struct WeatherState
    {
        public float visibility; // 0..1
        public float waveHeight; // 0..1
    }

    public struct MissionInput
    {
        public string missionType;   // "intercept"
        public string targetTypeId;  // "fast_boat", "dhow", "fishing_suspect", "decoy_civilian"
        public float timeOfDay;      // 0..24
        public WeatherState weather;
        public string patrolShipId;  // selects a patrol performance profile
        public int civilianTrafficCount;
        public int seed;
    }

    public struct MissionResult
    {
        public MissionOutcome outcome;
        public float durationSec;
        public float shipDamage01;
        public int civilianIncidents;
        public int evidenceItems;
        public float finalPressure;
        // EXTRA fields (not in spec v1.0, added so the sim can apply the penalties the spec lists):
        public bool stoppedDecoy;
        public int forbiddenEntries;
    }

    // Events
    public struct MissionRequested { public MissionInput input; }
    public struct MissionCompleted { public MissionResult result; }
}
