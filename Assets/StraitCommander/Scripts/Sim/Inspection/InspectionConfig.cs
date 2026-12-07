using System;

namespace StraitCommander.Sim.Inspection
{
    /// <summary>All tuning for the inspection chain. Loaded from Resources/inspection_config.json. Every value is PROPOSED.</summary>
    [Serializable]
    public class InspectionConfig
    {
        // --- radio warning ---
        public float guiltyLies = 0.4f, guiltySilent = 0.4f, innocentSilent = 0.15f;

        // --- case generation ---
        public float baseGuiltyChance = 0.45f, pollutionShare = 0.4f, minSeverity = 0.2f;
        public float cargoMismatchGuilty = 0.7f, cargoMismatchInnocent = 0.15f;
        public float abnormalRouteGuilty = 0.6f, abnormalRouteInnocent = 0.2f;
        public float aisOffGuilty = 0.5f, aisOffInnocent = 0.1f;

        // --- inspection ---
        public float quickFindChance = 0.45f, thoroughFindChance = 0.8f;
        public float evidenceFindBonusPerItem = 0.03f, evidenceFindBonusCap = 0.15f;
        public float inconclusiveShare = 0.5f;                 // of missed violations, how many look inconclusive vs clean
        public float falsePositiveChance = 0.05f, innocentInconclusiveChance = 0.15f;
        public float quickHours = 2f, thoroughHours = 6f;
        public float incidentChanceQuick = 0.05f, incidentChanceThorough = 0.12f;
        public int evidenceFromViolation = 2, evidenceFromFalsePositive = 1;

        // --- justification of the final decision ---
        public float evidencePerItem = 0.15f, findingBonus = 0.3f, lieBonus = 0.1f;
        public float evidenceReputationReduction = 0.6f;       // how much full justification cuts the reputation penalty

        // --- consequences ---
        public float severeThreshold = 0.5f;                   // severity at/above this warrants Detain, below warrants Fine
        public float repPerExcessLevel = 12f, repRewardJustified = 3f;
        public float trafficPerLevel = 2.5f, trafficPerExcessLevel = 4f, trafficPerInspectionHour = 0.3f, releaseTrafficBonus = 1f;
        public float securityPerWarrantedLevel = 3f, securityPerDeficit = 4f;
        public float riskPerDeficit = 6f, riskReductionPerLevel = 2f, envPerDeficitPollution = 4f;
        public float incidentSecurityPenalty = 2f, incidentReputationPenalty = 1f;

        // --- generic placeholder names (no real vessels or companies) ---
        public string[] vesselNames = { "Meridian Dawn", "Silver Current", "Northern Tide", "Amber Horizon", "Coral Reach", "Blue Anchorage" };
        public string[] companies = { "Oceanic Freight Co.", "Harbor Star Shipping", "Westwind Marine", "Blue Line Carriers" };
        public string[] cargos = { "crude oil", "refined fuel", "naphtha", "bunker fuel" };
    }
}
