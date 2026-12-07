namespace StraitCommander.Sim.Traffic
{
    /// <summary>Game clock with pause and speed levels 1..5. One day = 3 real minutes at speed 1 (spec placeholder).</summary>
    public class SimClock
    {
        public static readonly float[] SpeedMultipliers = { 0f, 1f, 2f, 4f, 8f, 16f };
        public float TotalMinutes;
        public int SpeedLevel = 1;
        public bool Paused;
        public float RealSecondsPerDay = 180f;

        public int Day { get { return (int)(TotalMinutes / 1440f) + 1; } }
        public float MinuteOfDay { get { return TotalMinutes % 1440f; } }
        public int Hour { get { return (int)(MinuteOfDay / 60f); } }
        public int Minute { get { return (int)(MinuteOfDay % 60f); } }

        public float GameMinutesPerRealSecond()
        {
            if (Paused) return 0f;
            int lvl = SpeedLevel < 1 ? 1 : (SpeedLevel > 5 ? 5 : SpeedLevel);
            return 1440f / RealSecondsPerDay * SpeedMultipliers[lvl];
        }

        public void Advance(float minutes) { TotalMinutes += minutes; }
    }
}
