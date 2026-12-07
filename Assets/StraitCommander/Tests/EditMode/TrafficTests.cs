using System.Collections.Generic;
using NUnit.Framework;
using StraitCommander.Sim;
using StraitCommander.Sim.Traffic;

namespace StraitCommander.Tests
{
    public class TrafficTests
    {
        static MapNodeDef N(string id, string kind, float x, float y, int berths) { return new MapNodeDef { id = id, name = id, kind = kind, x = x, y = y, berths = berths, serviceMinutes = 60f }; }
        static MapEdgeDef E(string id, string a, string b) { return new MapEdgeDef { id = id, from = a, to = b, capacity = 10f }; }

        // A --- B(checkpoint) --- C, with a port P hanging off B
        static TrafficConfig Cfg(float guilty = 0.1f)
        {
            var c = new TrafficConfig { targetShipsPerDay = 60f, warmupDays = 1f, guiltyChance = guilty };
            c.nodes = new[] { N("A", "entry", 0, 0, 1), N("B", "checkpoint", 100, 0, 2), N("C", "entry", 200, 0, 1), N("P", "port", 100, 40, 1) };
            c.edges = new[] { E("A__B", "A", "B"), E("B__A", "B", "A"), E("B__C", "B", "C"), E("C__B", "C", "B"), E("B__P", "B", "P"), E("P__B", "P", "B") };
            c.shipTypes = new[] { new ShipTypeDef { id = "tanker", label = "Tanker", callKind = "port", speedKn = 12f, serviceMinutes = 300f, value = 3f, pollution = 1.5f } };
            c.spawns = new[]
            {
                new SpawnDef { entry = "A", exit = "C", shipType = "tanker", perHour = 3f, portCallChance = 0.1f },
                new SpawnDef { entry = "C", exit = "A", shipType = "tanker", perHour = 1f }
            };
            return c;
        }

        static void Run(TrafficSim s, float days) { for (float t = 0f; t < days * 1440f; t += 2f) s.Step(2f); }

        [Test] public void RouteGoesThroughTheCheckpoint()
        {
            var g = new MapGraph(Cfg());
            var r = g.Route("A", "C");
            Assert.AreEqual(2, r.Count);
            Assert.AreEqual("B", r[0].to.id);
        }

        [Test] public void NoRouteWhenTheOnlyLaneIsClosed()
        {
            var g = new MapGraph(Cfg());
            g.Find("A__B").closed = true;
            Assert.IsNull(g.Route("A", "C"));
        }

        [Test] public void ClockRunsOneDayInThreeRealMinutesAtSpeedOne()
        {
            var c = new SimClock();
            Assert.AreEqual(1440f, c.GameMinutesPerRealSecond() * 180f, 0.01f);
            c.SpeedLevel = 3; Assert.AreEqual(4f * 8f, c.GameMinutesPerRealSecond(), 0.01f);
            c.Paused = true; Assert.AreEqual(0f, c.GameMinutesPerRealSecond());
        }

        [Test] public void WarmupLeavesABusyStrait()
        {
            var s = new TrafficSim(Cfg(), 1);
            Assert.Greater(s.Ships.Count, 3);
            Assert.Greater(s.Ind.Traffic, 20f);
            Assert.AreEqual(1, s.GameDay);
        }

        [Test] public void SameSeedGivesSameWorld()
        {
            var a = new TrafficSim(Cfg(), 5); var b = new TrafficSim(Cfg(), 5);
            Run(a, 2f); Run(b, 2f);
            Assert.AreEqual(a.Ships.Count, b.Ships.Count);
            Assert.AreEqual(a.Ind.Traffic, b.Ind.Traffic, 0.0001f);
            Assert.AreEqual(a.Today.completed, b.Today.completed);
        }

        [Test] public void ADayReportIsProducedAfterOneDay()
        {
            var s = new TrafficSim(Cfg(), 2); DayReport got = null;
            s.DayEnded += r => got = r;
            Run(s, 1.1f);
            Assert.IsNotNull(got);
            Assert.AreEqual(1, got.day);
            Assert.Greater(got.completed, 0);
            Assert.AreEqual(1, s.Reports.Count);
        }

        [Test] public void ClosingTheOnlyLaneBuildsQueuesAndHurtsTraffic()
        {
            var open = new TrafficSim(Cfg(), 3); var shut = new TrafficSim(Cfg(), 3);
            shut.SetLaneClosed("B__C", true);
            Run(open, 1.5f); Run(shut, 1.5f);
            Assert.Greater(shut.ShipsWaiting, open.ShipsWaiting);
            Assert.Less(shut.Ind.Traffic, open.Ind.Traffic);
        }

        [Test] public void StrictInspectionTradesTrafficForSecurity()
        {
            float trafficLight = 0f, trafficStrict = 0f, secLight = 0f, secStrict = 0f;
            for (int seed = 1; seed <= 4; seed++)
            {
                var light = new TrafficSim(Cfg(0.3f), seed); var strict = new TrafficSim(Cfg(0.3f), seed);
                light.SetPolicy("B", 0); strict.SetPolicy("B", 2);
                Run(light, 4f); Run(strict, 4f);
                trafficLight += light.Ind.Traffic; trafficStrict += strict.Ind.Traffic;
                secLight += light.Ind.Security; secStrict += strict.Ind.Security;
            }
            Assert.Less(trafficStrict, trafficLight);
            Assert.Greater(secStrict, secLight);
        }

        [Test] public void InspectionsNeverCatchMoreThanTheyInspect()
        {
            var s = new TrafficSim(Cfg(0.3f), 7); s.SetPolicy("B", 2);
            Run(s, 3f);
            foreach (var p in s.Ports.Values) Assert.LessOrEqual(p.caught, p.inspections);
        }

        [Test] public void StopsInnocentShipsLowersReputation()
        {
            var s = new TrafficSim(Cfg(0f), 4);     // nobody is guilty, so every inspection stops an innocent ship
            s.SetPolicy("B", 2);
            float before = s.Ind.Reputation;
            Run(s, 3f);
            Assert.Less(s.Ind.Reputation, before);
        }
    }
}
