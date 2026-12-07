using NUnit.Framework;
using StraitCommander.Bus;
using StraitCommander.Mission.Core;

namespace StraitCommander.Tests
{
    public class EventBusTests
    {
        [TearDown] public void TearDown() { EventBus.Clear(); }

        [Test] public void EventRoundTrips()
        {
            MissionResult got = default; int calls = 0;
            EventBus.Subscribe<MissionCompleted>(e => { got = e.result; calls++; });
            EventBus.Publish(new MissionCompleted { result = new MissionResult { outcome = MissionOutcome.Stopped, evidenceItems = 3 } });
            Assert.AreEqual(1, calls);
            Assert.AreEqual(MissionOutcome.Stopped, got.outcome);
            Assert.AreEqual(3, got.evidenceItems);
        }

        [Test] public void UnsubscribeStopsDelivery()
        {
            int calls = 0; System.Action<MissionCompleted> h = e => calls++;
            EventBus.Subscribe(h); EventBus.Unsubscribe(h);
            EventBus.Publish(new MissionCompleted());
            Assert.AreEqual(0, calls);
        }
    }

    public class PressureMeterTests
    {
        [Test] public void WarningAddsPressure() { var p = new PressureMeter(); p.AddWarning(); Assert.AreEqual(15f, p.Value, 0.001f); }
        [Test] public void ClampedTo100() { var p = new PressureMeter(); for (int i = 0; i < 20; i++) p.AddWarning(); Assert.AreEqual(100f, p.Value, 0.001f); }
        [Test] public void DecaysWhenOutOfRange() { var p = new PressureMeter(); p.Reset(50); p.Tick(2f, 500f, false, false); Assert.AreEqual(40f, p.Value, 0.001f); }
        [Test] public void CutOffRaisesPressure() { var p = new PressureMeter(); p.Tick(1f, 30f, true, false); Assert.Greater(p.Value, 20f); }
        [Test] public void HighNerveReducesGain() { var p = new PressureMeter { Gain = 0.5f }; p.AddWarning(); Assert.AreEqual(7.5f, p.Value, 0.001f); }
    }

    public class TargetBrainTests
    {
        [Test] public void AlertedWhenPlayerClose() { var b = new TargetBrain(); b.Tick(0.1f, 0, 200f, 600f); Assert.AreEqual(TargetState.Alerted, b.State); }
        [Test] public void StaysCruisingWhenFar() { var b = new TargetBrain(); b.Tick(0.1f, 0, 600f, 600f); Assert.AreEqual(TargetState.Cruising, b.State); }
        [Test] public void BecomesEvasiveAfterReaction() { var b = new TargetBrain(); b.Tick(0.1f, 0, 100f, 600f); b.Tick(2f, 0, 100f, 600f); Assert.AreEqual(TargetState.Evasive, b.State); }
        [Test] public void SurrendersAtThreshold() { var b = new TargetBrain(); b.Tick(0.1f, 85f, 50f, 600f); Assert.AreEqual(TargetState.Surrender, b.State); }
        [Test] public void EscapesAtZoneWithLowPressure() { var b = new TargetBrain(); b.Tick(0.1f, 0, 100f, 600f); b.Tick(2f, 0, 100f, 600f); b.Tick(0.1f, 5f, 100f, 0f); Assert.AreEqual(TargetState.Escaped, b.State); }
        [Test] public void NoEscapeAtZoneUnderHighPressure() { var b = new TargetBrain(); b.Tick(0.1f, 0, 100f, 600f); b.Tick(2f, 0, 100f, 600f); b.Tick(0.1f, 40f, 100f, 0f); Assert.AreNotEqual(TargetState.Escaped, b.State); }
        [Test] public void PanicWhenHighPressureAndFarFromZone() { var b = new TargetBrain(); b.Tick(0.1f, 0, 100f, 600f); b.Tick(2f, 0, 100f, 600f); b.Tick(0.1f, 60f, 100f, 600f); Assert.AreEqual(TargetState.Panic, b.State); }
    }
}
