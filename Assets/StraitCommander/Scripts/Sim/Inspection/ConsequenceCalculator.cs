using System;

namespace StraitCommander.Sim.Inspection
{
    /// <summary>
    /// Step 5 of the chain. Compares the decision with what the case actually warranted.
    /// excess  = decision stronger than warranted  -> external reaction (reputation, traffic).
    /// deficit = decision weaker than warranted    -> leniency (smuggling / pollution rise).
    /// Evidence (justification 0..1) reduces the reputation penalty and gives a small reward when the action was right.
    /// </summary>
    public static class ConsequenceCalculator
    {
        public static Effects Calculate(InspectionConfig c, SuspicionCase cs, Decision d, float justification, bool incident, float inspectionHours)
        {
            var e = new Effects();
            int level = (int)d;
            bool guilty = cs.IsGuilty;
            int warranted = !guilty ? 0 : (cs.severity >= c.severeThreshold ? 2 : 1);
            int excess = Math.Max(0, level - warranted);
            int deficit = Math.Max(0, warranted - level);
            int matched = Math.Min(level, warranted);
            float j = Math.Max(0f, Math.Min(1f, justification));

            // Reputation
            if (excess > 0)
            {
                float pen = excess * c.repPerExcessLevel * (1f - c.evidenceReputationReduction * j);
                e.dReputation -= pen;
                e.notes.Add((guilty ? "Excessive action for this case" : "Action against an innocent vessel") + ": external reaction, reputation -" + pen.ToString("0.0")
                            + " (evidence justified " + (j * 100f).ToString("0") + "% of it).");
            }
            if (guilty && level > 0 && excess == 0)
            {
                float reward = c.repRewardJustified * j;
                e.dReputation += reward;
                e.notes.Add("Well-justified enforcement: reputation +" + reward.ToString("0.0") + ".");
            }
            if (incident)
            {
                e.dReputation -= c.incidentReputationPenalty; e.dSecurity -= c.incidentSecurityPenalty;
                e.notes.Add("Boarding incident: security -" + c.incidentSecurityPenalty.ToString("0") + ", reputation -" + c.incidentReputationPenalty.ToString("0") + ".");
            }

            // Traffic
            e.dTraffic -= level * c.trafficPerLevel + excess * c.trafficPerExcessLevel + inspectionHours * c.trafficPerInspectionHour;
            if (level == 0) e.dTraffic += c.releaseTrafficBonus;
            if (inspectionHours > 0f) e.notes.Add("Inspection took " + inspectionHours.ToString("0") + " h and delayed traffic.");

            // Security
            e.dSecurity += matched * c.securityPerWarrantedLevel - deficit * c.securityPerDeficit;

            // Smuggling / pollution drivers
            float riskChange = deficit * c.riskPerDeficit - matched * c.riskReductionPerLevel;
            if (guilty && cs.violation == ViolationKind.Smuggling) e.dSmuggling += riskChange;
            if (guilty && cs.violation == ViolationKind.Pollution)
            {
                e.dPollution += riskChange;
                e.dEnvironment += matched * 1f - deficit * c.envPerDeficitPollution;
            }
            if (deficit > 0) e.notes.Add("Leniency: the vessel was guilty (" + cs.violation + "). " + (cs.violation == ViolationKind.Smuggling ? "Smuggling" : "Pollution") + " risk +" + (deficit * c.riskPerDeficit).ToString("0") + ", security -" + (deficit * c.securityPerDeficit).ToString("0") + ".");
            if (!guilty && level == 0) e.notes.Add("Correct release: traffic keeps flowing.");
            return e;
        }
    }
}
