using System;

namespace StraitCommander.Sim.Inspection
{
    public static class CaseGenerator
    {
        public static SuspicionCase Generate(InspectionConfig c, Random rng, string id)
        {
            var s = new SuspicionCase { id = id };
            s.vesselName = Pick(c.vesselNames, rng, "Vessel");
            s.company = Pick(c.companies, rng, "Company");
            s.declaredCargo = Pick(c.cargos, rng, "cargo");

            bool guilty = rng.NextDouble() < c.baseGuiltyChance;
            if (guilty)
            {
                s.violation = rng.NextDouble() < c.pollutionShare ? ViolationKind.Pollution : ViolationKind.Smuggling;
                s.severity = c.minSeverity + (float)rng.NextDouble() * (1f - c.minSeverity);
            }
            s.cargoMismatch = rng.NextDouble() < (guilty ? c.cargoMismatchGuilty : c.cargoMismatchInnocent);
            s.abnormalRoute = rng.NextDouble() < (guilty ? c.abnormalRouteGuilty : c.abnormalRouteInnocent);
            s.aisOff = rng.NextDouble() < (guilty ? c.aisOffGuilty : c.aisOffInnocent);
            return s;
        }

        static string Pick(string[] a, Random rng, string fallback)
        {
            return (a == null || a.Length == 0) ? fallback : a[rng.Next(a.Length)];
        }
    }
}
