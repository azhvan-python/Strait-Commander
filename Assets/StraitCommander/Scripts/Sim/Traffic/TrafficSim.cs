using System;
using System.Collections.Generic;
using StraitCommander.Bus;
using StraitCommander.Sim.Inspection;

namespace StraitCommander.Sim.Traffic
{
    /// <summary>A port, oil terminal or inspection checkpoint: berths, queue, inspection policy and statistics.</summary>
    public class PortState
    {
        public MapNodeDef node;
        public int policy = 1;                                  // 0 Light, 1 Standard, 2 Strict
        public readonly List<Ship> serving = new List<Ship>();
        public readonly Queue<Ship> queue = new Queue<Ship>();
        public int calls, inspections, caught, innocentsStopped;
        public float totalWaitMin;
    }

    public class DayStats
    {
        public int day, completed, inspections, caught, innocentsStopped;
        public float totalDelayMin, valueMoved;
        public float traffic0, security0, environment0, reputation0;
    }

    public class DayReport
    {
        public int day, completed, inspections, caught, innocentsStopped;
        public float avgDelayMin, valueMoved;
        public float traffic0, traffic1, security0, security1, environment0, environment1, reputation0, reputation1;
        public List<string> notes = new List<string>();
    }

    /// <summary>
    /// Maritime traffic simulation: ships with origin / destination / cargo sail over a lane graph, slow down when lanes
    /// are crowded, queue at ports and checkpoints, and drive the four indicators. Pure C#, deterministic per seed.
    /// </summary>
    public class TrafficSim
    {
        public readonly TrafficConfig Cfg;
        public readonly MapGraph Graph;
        public readonly Indicators Ind = new Indicators();
        public readonly SimClock Clock = new SimClock();
        public readonly List<Ship> Ships = new List<Ship>();
        public readonly Dictionary<string, PortState> Ports = new Dictionary<string, PortState>();
        public readonly List<DayReport> Reports = new List<DayReport>();
        public readonly List<ThreatAlert> ThreatAlerts = new List<ThreatAlert>();
        public readonly List<string> Log = new List<string>();
        public DayStats Today { get; private set; }
        public event Action<DayReport> DayEnded;

        readonly Random rng;
        int nextShipId = 1, nextAlertId = 1, dayBase;
        bool warming;
        readonly Queue<KeyValuePair<float, float>> completions = new Queue<KeyValuePair<float, float>>();   // (finish minute, delay)
        const float StepMinutes = 2f;

        public int GameDay { get { return Clock.Day - dayBase; } }

        public TrafficSim(TrafficConfig cfg, int seed)
        {
            Cfg = cfg; Graph = new MapGraph(cfg); rng = new Random(seed);
            foreach (var n in cfg.nodes)
                if (n.kind == "port" || n.kind == "terminal" || n.kind == "checkpoint") Ports[n.id] = new PortState { node = n };
            Ind.Traffic = Ind.Security = Ind.Environment = Ind.Reputation = 70f;

            // Pre-roll so the game starts with a strait that is already busy and indicators that are in balance.
            warming = true;
            for (float t = 0f; t < cfg.warmupDays * 1440f; t += StepMinutes) Step(StepMinutes);
            warming = false;
            dayBase = Clock.Day - 1;
            Reports.Clear(); Log.Clear();
            foreach (var p in Ports.Values) { p.calls = p.inspections = p.caught = p.innocentsStopped = 0; p.totalWaitMin = 0f; }
            Today = NewDay();
            // Start with an actionable threat so the response loop is available immediately.
            for (int i = 0; i < Ships.Count; i++)
                if (Ships[i].guilty && !Ships[i].caught && Ships[i].state != ShipState.Done) { CreateAlert(Ships[i]); break; }
            Log.Add("Strait watch begins. All inspection policies are Standard.");
        }

        // ---------------- queries ----------------
        public int ShipsAtSea { get { int n = 0; foreach (var s in Ships) if (s.state == ShipState.Sailing) n++; return n; } }
        public int ShipsWaiting { get { int n = 0; foreach (var s in Ships) if (s.state == ShipState.Waiting || s.state == ShipState.Queued) n++; return n; } }
        public int ShipsServing { get { int n = 0; foreach (var s in Ships) if (s.state == ShipState.Serving) n++; return n; } }

        public float Congestion(MapGraph.Edge e)
        {
            float r = e.load / Math.Max(1f, e.def.capacity);
            float r2 = r * r;
            return 1f / (1f + 0.15f * r2 * r2);              // 1 = free flow
        }

        // ---------------- player actions ----------------
        public void SetPolicy(string nodeId, int level)
        {
            PortState p;
            if (!Ports.TryGetValue(nodeId, out p)) return;
            level = level < 0 ? 0 : (level > 2 ? 2 : level);
            if (p.policy == level) return;
            p.policy = level;
            AddLog(p.node.name + ": inspection policy set to " + PolicyName(level) + ".");
        }

        public static string PolicyName(int level) { return level == 0 ? "Light" : (level == 1 ? "Standard" : "Strict"); }

        /// <summary>Closes or reopens a lane in both directions.</summary>
        public void SetLaneClosed(string edgeId, bool closed)
        {
            var e = Graph.Find(edgeId); if (e == null) return;
            e.closed = closed;
            var r = Graph.Reverse(e); if (r != null) r.closed = closed;
            AddLog("Lane " + e.from.name + " - " + e.to.name + (closed ? " CLOSED." : " reopened."));
        }

        // ---------------- simulation ----------------
        public void Step(float dtMin)
        {
            Clock.Advance(dtMin);
            Spawn(dtMin);
            for (int i = 0; i < Ships.Count; i++) UpdateShip(Ships[i], dtMin);
            UpdateThreatAlerts(dtMin);
            Ships.RemoveAll(s => s.state == ShipState.Done);
            ServePorts(dtMin);
            UpdateRisks(dtMin);
            UpdateIndicators(dtMin);
            if (!warming && Today != null && GameDay > Today.day) EndDay();
        }

        void Spawn(float dtMin)
        {
            foreach (var sp in Cfg.spawns)
            {
                float p = sp.perHour * Cfg.trafficMultiplier * dtMin / 60f;
                if (rng.NextDouble() < p) SpawnShip(sp);
            }
        }

        ShipTypeDef FindType(string id)
        {
            foreach (var t in Cfg.shipTypes) if (t.id == id) return t;
            return Cfg.shipTypes[0];
        }

        void SpawnShip(SpawnDef sp)
        {
            var type = FindType(sp.shipType);
            string call = null;
            if (sp.portCallChance > 0f && rng.NextDouble() < sp.portCallChance)
            {
                var options = new List<string>();
                foreach (var n in Cfg.nodes) if (n.kind == type.callKind) options.Add(n.id);
                if (options.Count > 0) call = options[rng.Next(options.Count)];
            }
            var route = Graph.Route(sp.entry, call ?? sp.exit);
            if (route == null || route.Count == 0) return;
            var s = new Ship
            {
                id = nextShipId++, type = type, originId = sp.entry, destId = sp.exit, callId = call,
                route = route, edgeIndex = 0, state = ShipState.Waiting, atNode = sp.entry,
                x = Graph.Nodes[sp.entry].x, y = Graph.Nodes[sp.entry].y
            };
            if (rng.NextDouble() < Cfg.guiltyChance)
            {
                s.guilty = true;
                s.violation = rng.NextDouble() < Cfg.pollutionShare ? ViolationKind.Pollution : ViolationKind.Smuggling;
            }
            Ships.Add(s);
            if (s.guilty && !HasOpenAlert()) CreateAlert(s);
        }

        bool HasOpenAlert()
        {
            for (int i = 0; i < ThreatAlerts.Count; i++)
                if (ThreatAlerts[i].status == ThreatAlertStatus.Pending || ThreatAlerts[i].status == ThreatAlertStatus.Dispatched) return true;
            return false;
        }

        void CreateAlert(Ship ship)
        {
            string target = ship.violation == ViolationKind.Pollution ? "fishing_suspect" : "fast_boat";
            ThreatAlerts.Add(new ThreatAlert
            {
                id = nextAlertId++, shipId = ship.id, targetTypeId = target,
                description = ship.violation == ViolationKind.Pollution ? "Illegal discharge report" : "Suspected smuggling vessel",
                x = ship.x, y = ship.y, createdAtMin = Clock.TotalMinutes, remainingMin = 360f,
                status = ThreatAlertStatus.Pending
            });
            AddLog("THREAT ALERT: " + ThreatAlerts[ThreatAlerts.Count - 1].description + " (vessel #" + ship.id + ").");
        }

        public ThreatAlert GetOpenAlert()
        {
            for (int i = 0; i < ThreatAlerts.Count; i++)
                if (ThreatAlerts[i].status == ThreatAlertStatus.Pending || ThreatAlerts[i].status == ThreatAlertStatus.Dispatched) return ThreatAlerts[i];
            return null;
        }

        public void SetAlertDispatched(int alertId, bool dispatched)
        {
            ThreatAlert alert = FindAlert(alertId);
            if (alert != null && alert.status == ThreatAlertStatus.Pending)
                alert.status = dispatched ? ThreatAlertStatus.Dispatched : ThreatAlertStatus.Pending;
        }

        ThreatAlert FindAlert(int id)
        {
            for (int i = 0; i < ThreatAlerts.Count; i++) if (ThreatAlerts[i].id == id) return ThreatAlerts[i];
            return null;
        }

        Ship FindShip(int id)
        {
            for (int i = 0; i < Ships.Count; i++) if (Ships[i].id == id) return Ships[i];
            return null;
        }

        public void ApplyMissionResult(int alertId, MissionResult result)
        {
            ThreatAlert alert = FindAlert(alertId);
            if (alert == null || alert.status != ThreatAlertStatus.Dispatched) return;
            Ship ship = FindShip(alert.shipId);
            bool lawfulStop = result.outcome == MissionOutcome.Stopped && !result.stoppedDecoy;
            int score = lawfulStop ? 55 : (result.outcome == MissionOutcome.Stopped ? 25 : 0);
            score += result.evidenceItems * 10;
            score -= (int)(result.shipDamage01 * 25f + 0.5f) + result.civilianIncidents * 18 + result.forbiddenEntries * 12;
            alert.responseScore = score < 0 ? 0 : (score > 100 ? 100 : score);
            alert.status = lawfulStop ? ThreatAlertStatus.Resolved : ThreatAlertStatus.Escaped;
            if (ship != null)
            {
                ship.riskAccounted = true;
                if (lawfulStop)
                {
                    ship.caught = true;
                    if (ship.violation == ViolationKind.Smuggling) Ind.SmugglingRisk -= Cfg.riskReductionPerCatch;
                    else Ind.PollutionRisk -= Cfg.riskReductionPerCatch;
                    Ind.Reputation += 1.5f;
                }
                else
                {
                    if (ship.violation == ViolationKind.Smuggling) Ind.SmugglingRisk += Cfg.riskPerUndetected;
                    else Ind.PollutionRisk += Cfg.riskPerUndetected * 1.5f;
                    Ind.Reputation -= result.stoppedDecoy ? 2f : 1f;
                }
            }
            ClampRisks();
            Ind.Reputation = Math.Max(0f, Math.Min(100f, Ind.Reputation));
            AddLog("PATROL RESULT: " + result.outcome + " | response score " + alert.responseScore + "/100.");
        }

        void UpdateThreatAlerts(float dt)
        {
            for (int i = 0; i < ThreatAlerts.Count; i++)
            {
                ThreatAlert alert = ThreatAlerts[i];
                if (alert.status != ThreatAlertStatus.Pending) continue;
                Ship ship = FindShip(alert.shipId);
                if (ship == null || ship.caught)
                {
                    alert.status = ThreatAlertStatus.Cleared;
                    AddLog("Threat alert cleared: vessel already intercepted.");
                    continue;
                }
                alert.x = ship.x; alert.y = ship.y;
                alert.remainingMin -= dt;
                if (alert.remainingMin <= 0f)
                {
                    alert.remainingMin = 0f; alert.status = ThreatAlertStatus.Escaped; alert.responseScore = 0;
                    ship.riskAccounted = true;
                    if (ship.violation == ViolationKind.Smuggling) Ind.SmugglingRisk += Cfg.riskPerUndetected;
                    else Ind.PollutionRisk += Cfg.riskPerUndetected * 1.5f;
                    Ind.Reputation = Math.Max(0f, Ind.Reputation - 1f);
                    ClampRisks();
                    AddLog("Threat escaped before patrol response. Risk increased.");
                }
            }
        }

        void UpdateShip(Ship s, float dt)
        {
            switch (s.state)
            {
                case ShipState.Waiting: TryEnter(s, dt); break;
                case ShipState.Sailing: Sail(s, dt); break;
                case ShipState.Queued: s.delayMin += dt; break;
            }
        }

        void TryEnter(Ship s, float dt)
        {
            if (s.route == null)
            {
                s.route = Graph.Route(s.atNode, s.destId);
                s.edgeIndex = 0;
                if (s.route == null || s.route.Count == 0) { s.route = null; s.delayMin += dt; return; }
            }
            var e = s.route[s.edgeIndex];
            if (e.closed)
            {
                var alt = Graph.Route(s.atNode, s.route[s.route.Count - 1].to.id);       // try another way round
                if (alt != null && alt.Count > 0) { s.route = alt; s.edgeIndex = 0; e = alt[0]; }
            }
            if (e.closed || e.load >= e.def.capacity * Cfg.hardCapFactor) { s.delayMin += dt; return; }
            e.load++; s.progressNm = 0f; s.state = ShipState.Sailing;
        }

        void Sail(Ship s, float dt)
        {
            var e = s.route[s.edgeIndex];
            float free = Math.Min(s.type.speedKn, e.def.speedLimitKn);
            float factor = Congestion(e);
            s.delayMin += dt * (1f - factor);
            s.progressNm += free * factor * dt / 60f;
            if (s.progressNm >= e.lengthNm) { e.load--; Arrive(s, e.to); return; }
            float t = e.lengthNm > 0f ? s.progressNm / e.lengthNm : 1f;
            s.x = e.from.x + (e.to.x - e.from.x) * t; s.y = e.from.y + (e.to.y - e.from.y) * t;
            s.heading = (float)Math.Atan2(e.to.y - e.from.y, e.to.x - e.from.x);
        }

        void Arrive(Ship s, MapNodeDef node)
        {
            s.atNode = node.id; s.x = node.x; s.y = node.y;
            s.edgeIndex++;
            bool end = s.edgeIndex >= s.route.Count;

            if (node.kind == "checkpoint" && !end)
            {
                PortState cp = Ports[node.id];
                if (rng.NextDouble() < Cfg.coverage[cp.policy]) { Enqueue(s, cp); return; }      // selected for inspection
            }
            if (end)
            {
                if (s.callId != null && !s.leg2 && node.id == s.callId) { Enqueue(s, Ports[node.id]); return; }
                Complete(s); return;
            }
            s.state = ShipState.Waiting;
        }

        void Enqueue(Ship s, PortState ps)
        {
            s.state = ShipState.Queued; s.queueEnterMin = Clock.TotalMinutes; s.atNode = ps.node.id;
            ps.queue.Enqueue(s);
        }

        void ServePorts(float dt)
        {
            foreach (var ps in Ports.Values)
            {
                for (int i = ps.serving.Count - 1; i >= 0; i--)
                {
                    var s = ps.serving[i];
                    s.serviceLeftMin -= dt;
                    if (s.serviceLeftMin <= 0f) { ps.serving.RemoveAt(i); FinishService(s, ps); }
                }
                while (ps.serving.Count < ps.node.berths && ps.queue.Count > 0) StartService(ps.queue.Dequeue(), ps);
            }
        }

        void StartService(Ship s, PortState ps)
        {
            bool checkpoint = ps.node.kind == "checkpoint";
            float factor = Cfg.serviceFactor[ps.policy];
            float baseMin = checkpoint ? ps.node.serviceMinutes : s.type.serviceMinutes;
            s.serviceLeftMin = baseMin * factor;
            s.state = ShipState.Serving; ps.serving.Add(s);
            ps.calls++; ps.totalWaitMin += Clock.TotalMinutes - s.queueEnterMin;
            s.delayMin += checkpoint ? s.serviceLeftMin : Math.Max(0f, baseMin * (factor - 1f));

            bool inspect = checkpoint || rng.NextDouble() < Cfg.coverage[ps.policy];
            if (!inspect) return;
            s.inspected = true; ps.inspections++; if (!warming) Today.inspections++;
            if (s.guilty)
            {
                s.caught = true; ps.caught++; if (!warming) Today.caught++;
                if (s.violation == ViolationKind.Smuggling) Ind.SmugglingRisk -= Cfg.riskReductionPerCatch; else Ind.PollutionRisk -= Cfg.riskReductionPerCatch;
                ClampRisks();
                AddLog("Inspection at " + ps.node.name + ": " + s.type.label + " caught - " + (s.violation == ViolationKind.Smuggling ? "smuggling." : "illegal discharge."));
            }
            else
            {
                ps.innocentsStopped++; if (!warming) Today.innocentsStopped++;
                Ind.Reputation -= Cfg.innocentStopReputation;
                if (Ind.Reputation < 0f) Ind.Reputation = 0f;
            }
        }

        void FinishService(Ship s, PortState ps)
        {
            if (ps.node.kind == "checkpoint") { s.state = ShipState.Waiting; return; }      // continues on its route
            s.leg2 = true; s.route = null; s.edgeIndex = 0; s.state = ShipState.Waiting;     // route to the exit is computed on the next step
        }

        void Complete(Ship s)
        {
            s.state = ShipState.Done;
            completions.Enqueue(new KeyValuePair<float, float>(Clock.TotalMinutes, s.delayMin));
            if (!warming) { Today.completed++; Today.totalDelayMin += s.delayMin; Today.valueMoved += s.type.value; }
            if (s.guilty && !s.caught && !s.riskAccounted)
            {
                if (s.violation == ViolationKind.Smuggling) Ind.SmugglingRisk += Cfg.riskPerUndetected; else Ind.PollutionRisk += Cfg.riskPerUndetected * 1.5f;
                s.riskAccounted = true;
                ClampRisks();
                for (int i = 0; i < ThreatAlerts.Count; i++)
                    if (ThreatAlerts[i].shipId == s.id && ThreatAlerts[i].status == ThreatAlertStatus.Pending)
                    {
                        ThreatAlerts[i].status = ThreatAlertStatus.Escaped;
                        ThreatAlerts[i].remainingMin = 0f;
                        ThreatAlerts[i].responseScore = 0;
                        AddLog("Threat vessel escaped into open waters.");
                    }
            }
        }

        void ClampRisks()
        {
            if (Ind.SmugglingRisk < 0f) Ind.SmugglingRisk = 0f; if (Ind.SmugglingRisk > 100f) Ind.SmugglingRisk = 100f;
            if (Ind.PollutionRisk < 0f) Ind.PollutionRisk = 0f; if (Ind.PollutionRisk > 100f) Ind.PollutionRisk = 100f;
        }

        void UpdateRisks(float dt)
        {
            float hours = dt / 60f;
            float load = 0f;
            foreach (var s in Ships) if (s.state != ShipState.Done) load += s.type.pollution;
            Ind.PollutionRisk += load * Cfg.pollutionPerShipHour * hours;            // more traffic -> more pollution
            Ind.SmugglingRisk -= Ind.SmugglingRisk * Cfg.riskDecayPerHour * hours;
            Ind.PollutionRisk -= Ind.PollutionRisk * Cfg.riskDecayPerHour * hours;
            ClampRisks();
            if (Ind.Reputation < 70f) Ind.Reputation += (70f - Ind.Reputation) * Cfg.reputationRecoverPerHour * hours;
        }

        void UpdateIndicators(float dt)
        {
            while (completions.Count > 0 && completions.Peek().Key < Clock.TotalMinutes - 1440f) completions.Dequeue();
            float count = completions.Count, sumDelay = 0f, n = 0f;
            foreach (var c in completions) { sumDelay += c.Value; n += 1f; }
            foreach (var s in Ships) if (s.state == ShipState.Waiting || s.state == ShipState.Queued) { sumDelay += s.delayMin; n += 1f; }   // ships stuck right now count too
            float ratio = Math.Min(1f, count / Math.Max(1f, Cfg.targetShipsPerDay));
            float delayScore = n > 0f ? 1f / (1f + sumDelay / n / 240f) : 0f;
            float trafficTarget = 100f * (0.65f * ratio + 0.35f * delayScore);
            float k = Math.Min(1f, dt / 60f * 0.5f);
            Ind.Traffic += (trafficTarget - Ind.Traffic) * k;
            Ind.Security += ((100f - Ind.SmugglingRisk * 0.9f) - Ind.Security) * k;
            Ind.Environment += ((100f - Ind.PollutionRisk * 0.9f) - Ind.Environment) * k;
        }

        DayStats NewDay()
        {
            return new DayStats { day = GameDay, traffic0 = Ind.Traffic, security0 = Ind.Security, environment0 = Ind.Environment, reputation0 = Ind.Reputation };
        }

        void EndDay()
        {
            var d = Today;
            var r = new DayReport
            {
                day = d.day, completed = d.completed, inspections = d.inspections, caught = d.caught, innocentsStopped = d.innocentsStopped,
                avgDelayMin = d.completed > 0 ? d.totalDelayMin / d.completed : 0f, valueMoved = d.valueMoved,
                traffic0 = d.traffic0, traffic1 = Ind.Traffic, security0 = d.security0, security1 = Ind.Security,
                environment0 = d.environment0, environment1 = Ind.Environment, reputation0 = d.reputation0, reputation1 = Ind.Reputation
            };
            if (r.avgDelayMin > 240f) r.notes.Add("Heavy delays: ships lost on average " + (r.avgDelayMin / 60f).ToString("0.0") + " h.");
            if (r.innocentsStopped > 0) r.notes.Add(r.innocentsStopped + " innocent vessel(s) were stopped for inspection.");
            if (r.caught > 0) r.notes.Add(r.caught + " violation(s) caught.");
            if (Ind.SmugglingRisk > 40f) r.notes.Add("Smuggling risk is high. Consider stricter inspection.");
            if (Ind.PollutionRisk > 40f) r.notes.Add("Pollution risk is high. Check discharge controls.");
            foreach (var p in Ports.Values) if (p.queue.Count >= 4) r.notes.Add("Long queue at " + p.node.name + " (" + p.queue.Count + " ships).");
            Reports.Add(r);
            AddLog("DAY " + r.day + " report is ready.");
            EventBus.Publish(new Bus.DayEnded
            {
                day = r.day, completed = r.completed, inspections = r.inspections, caught = r.caught, innocentsStopped = r.innocentsStopped,
                avgDelayMin = r.avgDelayMin, traffic = Ind.Traffic, security = Ind.Security, environment = Ind.Environment, reputation = Ind.Reputation
            });
            Today = NewDay();
            if (DayEnded != null) DayEnded(r);
        }

        void AddLog(string s)
        {
            Log.Add(Clock.Hour.ToString("00") + ":" + Clock.Minute.ToString("00") + "  " + s);
            if (Log.Count > 60) Log.RemoveAt(0);
        }
    }
}
