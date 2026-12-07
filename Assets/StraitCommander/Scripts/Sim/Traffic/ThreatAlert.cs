namespace StraitCommander.Sim.Traffic
{
    public enum ThreatAlertStatus { Pending, Dispatched, Resolved, Escaped, Cleared }

    /// <summary>A time-limited response opportunity tied to a live guilty vessel.</summary>
    public class ThreatAlert
    {
        public int id, shipId;
        public string targetTypeId, description;
        public float x, y, createdAtMin, remainingMin;
        public ThreatAlertStatus status;
        public int responseScore = -1;
        public float EscapeScore { get { return 100f * (1f - remainingMin / 360f); } }
    }
}
