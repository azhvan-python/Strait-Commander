using System;
using StraitCommander.Bus;

namespace StraitCommander.Sim.Inspection
{
    /// <summary>
    /// The five-step chain from spec section 5:
    /// 1 Detection -> 2 Radio warning -> 3 Inspection -> 4 Decision -> 5 Consequences.
    /// Pure C#, deterministic for a given seed.
    /// </summary>
    public class InspectionChain
    {
        readonly InspectionConfig cfg;
        readonly Random rng;

        public SuspicionCase Case { get; private set; }
        public ChainStage Stage { get; private set; }
        public RadioResponse Radio { get; private set; }
        public InspectionApproach Approach { get; private set; }
        public InspectionFinding Finding { get; private set; }
        public float InspectionHours { get; private set; }
        public bool Incident { get; private set; }
        public int EvidenceItems { get; private set; }     // from earlier missions + this inspection
        public Decision? Chosen { get; private set; }
        public Effects Result { get; private set; }

        public InspectionChain(InspectionConfig config, SuspicionCase suspicionCase, int evidenceItems, int seed)
        {
            cfg = config; Case = suspicionCase; EvidenceItems = evidenceItems; rng = new Random(seed);
            Stage = ChainStage.Detection; Finding = InspectionFinding.NotInspected;
        }

        /// <summary>True when the radio claim was a lie AND the inspection proved the violation.</summary>
        public bool RadioLieRevealed { get { return Radio == RadioResponse.Lies && Finding == InspectionFinding.Violation; } }

        /// <summary>How well the decision is backed by evidence (0..1). Evidence reduces the reputation penalty.</summary>
        public float Justification
        {
            get
            {
                if (Finding == InspectionFinding.Clean) return 0f;
                float j = EvidenceItems * cfg.evidencePerItem;
                if (Finding == InspectionFinding.Violation) j += cfg.findingBonus;
                if (RadioLieRevealed) j += cfg.lieBonus;
                return Math.Max(0f, Math.Min(1f, j));
            }
        }

        // Step 2
        public RadioResponse SendRadioWarning()
        {
            Require(ChainStage.Detection);
            double r = rng.NextDouble();
            if (Case.IsGuilty)
                Radio = r < cfg.guiltyLies ? RadioResponse.Lies : (r < cfg.guiltyLies + cfg.guiltySilent ? RadioResponse.Silent : RadioResponse.Responds);
            else
                Radio = r < cfg.innocentSilent ? RadioResponse.Silent : RadioResponse.Responds;
            Stage = ChainStage.RadioWarning;
            return Radio;
        }

        // Step 3
        public InspectionFinding Inspect(InspectionApproach approach)
        {
            Require(ChainStage.RadioWarning);
            Approach = approach;
            if (approach == InspectionApproach.Skip)
            {
                Finding = InspectionFinding.NotInspected; InspectionHours = 0f; Incident = false;
            }
            else
            {
                bool thorough = approach == InspectionApproach.Thorough;
                InspectionHours = thorough ? cfg.thoroughHours : cfg.quickHours;
                float find = (thorough ? cfg.thoroughFindChance : cfg.quickFindChance)
                             + Math.Min(cfg.evidenceFindBonusCap, EvidenceItems * cfg.evidenceFindBonusPerItem);
                find = Math.Min(0.97f, find);
                if (Case.IsGuilty)
                {
                    if (rng.NextDouble() < find) { Finding = InspectionFinding.Violation; EvidenceItems += cfg.evidenceFromViolation; }
                    else Finding = rng.NextDouble() < cfg.inconclusiveShare ? InspectionFinding.Inconclusive : InspectionFinding.Clean;
                }
                else
                {
                    double r = rng.NextDouble();
                    if (r < cfg.falsePositiveChance) { Finding = InspectionFinding.Violation; EvidenceItems += cfg.evidenceFromFalsePositive; }
                    else if (r < cfg.falsePositiveChance + cfg.innocentInconclusiveChance) Finding = InspectionFinding.Inconclusive;
                    else Finding = InspectionFinding.Clean;
                }
                Incident = rng.NextDouble() < (thorough ? cfg.incidentChanceThorough : cfg.incidentChanceQuick);
            }
            Stage = ChainStage.Decision;
            return Finding;
        }

        // Steps 4 and 5
        public Effects Decide(Decision decision, Indicators indicators)
        {
            Require(ChainStage.Decision);
            Chosen = decision;
            float j = Justification;
            Result = ConsequenceCalculator.Calculate(cfg, Case, decision, j, Incident, InspectionHours);
            if (indicators != null) indicators.Apply(Result);
            Stage = ChainStage.Consequences;
            EventBus.Publish(new InspectionResolved
            {
                vesselName = Case.vesselName, decision = decision.ToString(), vesselWasGuilty = Case.IsGuilty, justification = j,
                dTraffic = Result.dTraffic, dSecurity = Result.dSecurity, dEnvironment = Result.dEnvironment, dReputation = Result.dReputation
            });
            return Result;
        }

        void Require(ChainStage s)
        {
            if (Stage != s) throw new InvalidOperationException("Chain is at stage " + Stage + ", expected " + s);
        }
    }
}
