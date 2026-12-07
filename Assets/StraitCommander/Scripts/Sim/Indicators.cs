using System;
using StraitCommander.Sim.Inspection;

namespace StraitCommander.Sim
{
    /// <summary>The three conflicting indicators + Reputation, and the risk drivers behind them. Pure C#.</summary>
    public class Indicators
    {
        public float Traffic = 60f, Security = 60f, Environment = 70f, Reputation = 70f;   // 0..100
        public float SmugglingRisk = 20f, PollutionRisk = 20f;                               // 0..100 hidden drivers

        // Derived effects of Reputation (spec section 2). Coefficients PROPOSED, move to data later.
        public float InsuranceMultiplier { get { return 1f + Math.Max(0f, 70f - Reputation) * 0.02f; } }
        public float OilPriceVolatility { get { return 1f + Math.Max(0f, 70f - Reputation) * 0.03f; } }

        // Lose condition PROPOSED: any of the three main indicators reaches zero.
        public bool IsLost { get { return Traffic <= 1f || Security <= 1f || Environment <= 1f; } }

        public void Apply(Effects e)
        {
            Traffic = C(Traffic + e.dTraffic);
            Security = C(Security + e.dSecurity);
            Environment = C(Environment + e.dEnvironment);
            Reputation = C(Reputation + e.dReputation);
            SmugglingRisk = C(SmugglingRisk + e.dSmuggling);
            PollutionRisk = C(PollutionRisk + e.dPollution);
        }

        static float C(float v) { return Math.Max(0f, Math.Min(100f, v)); }
    }
}
