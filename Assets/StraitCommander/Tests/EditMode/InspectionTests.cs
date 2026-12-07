using System;
using NUnit.Framework;
using StraitCommander.Bus;
using StraitCommander.Sim;
using StraitCommander.Sim.Inspection;

namespace StraitCommander.Tests
{
    public class ConsequenceTests
    {
        InspectionConfig cfg = new InspectionConfig();
        SuspicionCase Innocent() { return new SuspicionCase { vesselName = "T", violation = ViolationKind.None }; }
        SuspicionCase Guilty(ViolationKind k, float sev) { return new SuspicionCase { vesselName = "T", violation = k, severity = sev }; }

        [Test] public void SeizingInnocentWithoutEvidenceHurtsReputationAndTraffic()
        {
            var e = ConsequenceCalculator.Calculate(cfg, Innocent(), Decision.Detain, 0f, false, 0f);
            Assert.AreEqual(-24f, e.dReputation, 0.001f);
            Assert.Less(e.dTraffic, -10f);
        }

        [Test] public void EvidenceReducesTheReputationPenalty()
        {
            var none = ConsequenceCalculator.Calculate(cfg, Innocent(), Decision.Detain, 0f, false, 0f);
            var full = ConsequenceCalculator.Calculate(cfg, Innocent(), Decision.Detain, 1f, false, 0f);
            Assert.Greater(full.dReputation, none.dReputation);
            Assert.AreEqual(-9.6f, full.dReputation, 0.001f);
        }

        [Test] public void ExcessiveActionForMinorCaseIsPenalised()
        {
            var e = ConsequenceCalculator.Calculate(cfg, Guilty(ViolationKind.Smuggling, 0.2f), Decision.Detain, 0f, false, 0f);
            Assert.Less(e.dReputation, 0f);
        }

        [Test] public void ReleasingGuiltySmugglerRaisesSmugglingAndLowersSecurity()
        {
            var e = ConsequenceCalculator.Calculate(cfg, Guilty(ViolationKind.Smuggling, 0.9f), Decision.Release, 0f, false, 0f);
            Assert.Greater(e.dSmuggling, 0f);
            Assert.Less(e.dSecurity, 0f);
        }

        [Test] public void ReleasingGuiltyPolluterHurtsEnvironment()
        {
            var e = ConsequenceCalculator.Calculate(cfg, Guilty(ViolationKind.Pollution, 0.9f), Decision.Release, 0f, false, 0f);
            Assert.Greater(e.dPollution, 0f);
            Assert.Less(e.dEnvironment, 0f);
        }

        [Test] public void JustifiedDetentionRaisesSecurityAndReputation()
        {
            var e = ConsequenceCalculator.Calculate(cfg, Guilty(ViolationKind.Smuggling, 0.9f), Decision.Detain, 1f, false, 0f);
            Assert.Greater(e.dSecurity, 0f);
            Assert.Greater(e.dReputation, 0f);
        }

        [Test] public void ReleasingInnocentHelpsTraffic()
        {
            var e = ConsequenceCalculator.Calculate(cfg, Innocent(), Decision.Release, 0f, false, 0f);
            Assert.Greater(e.dTraffic, 0f);
        }

        [Test] public void LowReputationRaisesInsuranceAndOilVolatility()
        {
            var i = new Indicators(); float ins = i.InsuranceMultiplier, oil = i.OilPriceVolatility;
            i.Reputation = 30f;
            Assert.Greater(i.InsuranceMultiplier, ins);
            Assert.Greater(i.OilPriceVolatility, oil);
        }

        [Test] public void IndicatorsAreClamped()
        {
            var i = new Indicators(); i.Apply(new Effects { dTraffic = -500f, dReputation = 500f });
            Assert.AreEqual(0f, i.Traffic); Assert.AreEqual(100f, i.Reputation); Assert.IsTrue(i.IsLost);
        }
    }

    public class ChainTests
    {
        InspectionConfig cfg = new InspectionConfig();
        [TearDown] public void TearDown() { EventBus.Clear(); }

        [Test] public void StagesMustFollowTheSpecOrder()
        {
            var chain = new InspectionChain(cfg, CaseGenerator.Generate(cfg, new Random(1), "c"), 0, 1);
            Assert.Throws<InvalidOperationException>(() => chain.Inspect(InspectionApproach.Quick));
            Assert.Throws<InvalidOperationException>(() => chain.Decide(Decision.Release, null));
            chain.SendRadioWarning();
            Assert.Throws<InvalidOperationException>(() => chain.SendRadioWarning());
        }

        [Test] public void FullChainAppliesIndicatorsAndPublishesEvent()
        {
            int events = 0; EventBus.Subscribe<InspectionResolved>(e => events++);
            var ind = new Indicators(); float before = ind.Traffic;
            var chain = new InspectionChain(cfg, CaseGenerator.Generate(cfg, new Random(3), "c"), 1, 3);
            chain.SendRadioWarning(); chain.Inspect(InspectionApproach.Thorough); chain.Decide(Decision.Fine, ind);
            Assert.AreEqual(ChainStage.Consequences, chain.Stage);
            Assert.AreEqual(1, events);
            Assert.AreNotEqual(before, ind.Traffic);
        }

        [Test] public void SameSeedGivesSameResult()
        {
            InspectionFinding Run()
            {
                var c = new InspectionChain(cfg, CaseGenerator.Generate(cfg, new Random(7), "c"), 0, 7);
                c.SendRadioWarning(); return c.Inspect(InspectionApproach.Quick);
            }
            Assert.AreEqual(Run(), Run());
        }

        [Test] public void SkippingInspectionCostsNoTimeButGivesNoFinding()
        {
            var chain = new InspectionChain(cfg, CaseGenerator.Generate(cfg, new Random(2), "c"), 0, 2);
            chain.SendRadioWarning(); chain.Inspect(InspectionApproach.Skip);
            Assert.AreEqual(0f, chain.InspectionHours);
            Assert.AreEqual(InspectionFinding.NotInspected, chain.Finding);
        }

        [Test] public void MoreEvidenceNeverLowersJustification()
        {
            var c = CaseGenerator.Generate(cfg, new Random(5), "c");
            var a = new InspectionChain(cfg, c, 0, 5); var b = new InspectionChain(cfg, c, 4, 5);
            Assert.GreaterOrEqual(b.Justification, a.Justification);
        }
    }
}
