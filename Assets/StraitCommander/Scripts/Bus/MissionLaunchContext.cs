namespace StraitCommander.Bus
{
    /// <summary>One-shot handoff from the command map to an additively loaded mission scene.</summary>
    public static class MissionLaunchContext
    {
        static MissionInput pendingInput;
        static bool hasPendingInput;
        public static bool InCampaignMission { get; private set; }
        public static int AlertId { get; private set; }

        public static void Begin(MissionInput input, int alertId)
        {
            pendingInput = input; hasPendingInput = true;
            AlertId = alertId; InCampaignMission = true;
        }

        public static bool TryConsume(out MissionInput input)
        {
            input = pendingInput;
            if (!hasPendingInput) return false;
            hasPendingInput = false;
            return true;
        }

        public static void End()
        {
            hasPendingInput = false; InCampaignMission = false; AlertId = 0;
        }
    }
}
