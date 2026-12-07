using System.Collections.Generic;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using StraitCommander.Bus;
using StraitCommander.Data;
using StraitCommander.Mission;
using StraitCommander.Sim;
using StraitCommander.Sim.Traffic;

namespace StraitCommander.Command
{
    /// <summary>
    /// The command layer: a 2D strategic map with the live traffic simulation (spec section 3.1).
    /// Attach to an empty GameObject in an empty scene and press Play. The map is schematic and not to scale.
    /// Mouse: drag = pan, wheel = zoom, click = select a port, lane or ship.  Keys: Space = pause, 1-5 = speed.
    /// </summary>
    public class StrategicMap : MonoBehaviour
    {
        public int seed = 1;
        public string missionSceneName = "Mission_Sea";

        TrafficSim sim; TrafficConfig cfg; Texture2D mapTex;
        float acc; const float StepMinutes = 2f;
        Vector2 center; float zoom = 1f, minZoom = 0.5f; const float MaxZoom = 6f; bool viewInit;
        enum SelKind { None, Node, Edge, Ship }
        SelKind selKind; string selId; int selShip;
        DayReport report; bool lostShown; string lostWhy;
        string missionSummary;
        readonly List<Rect> blockers = new List<Rect>();
        readonly List<Rect> mapLabelRects = new List<Rect>();
        float vw, vh, viewWidth, viewHeight;
        bool dragging; Vector2 dragLast; float dragMoved;
        bool missionActive, resumeAfterMission;
        float previousTimeScale = 1f;
        Scene commandScene, missionScene;
        string missionLoadError;
        int patrolChoice;
        static readonly string[] PatrolIds = { "patrol_01", "patrol_02", "patrol_03" };
        static readonly string[] PatrolNames = { "Falcon / balanced", "Swift / fast", "Guardian / agile" };

        void OnEnable()
        {
            EventBus.Subscribe<MissionCompleted>(OnMissionCompleted);
            SceneManager.sceneLoaded += OnSceneLoaded;
        }
        void OnDisable()
        {
            EventBus.Unsubscribe<MissionCompleted>(OnMissionCompleted);
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (missionActive && scene.isLoaded && scene.handle != commandScene.handle &&
                (scene.name == missionSceneName || scene.name.StartsWith("CampaignMission_")))
                SceneManager.SetActiveScene(scene);
        }

        static readonly Color Purple = new Color(0.8f, 0.5f, 1f);
        static readonly string[] PolicyTips =
        {
            "Fast clearance, few checks. Traffic flows, but smuggling and pollution risk grow.",
            "Balanced checks and delays.",
            "Many checks: safer and cleaner, but ships queue and shippers lose trust."
        };

        void Start()
        {
            // A 3D mission may hand off here with world time frozen; this phase advances on unscaled time.
            cfg = TrafficConfigLoader.Load(); if (cfg == null) return;
            sim = new TrafficSim(cfg, seed);
            sim.DayEnded += OnDayEnded;
            mapTex = MapTexture.Build(cfg);
        }

        void OnDestroy() { if (sim != null) sim.DayEnded -= OnDayEnded; }
        void OnDayEnded(DayReport r) { report = r; sim.Clock.Paused = true; }

        public void SetMissionSummary(string summary) { missionSummary = summary; }

        void Update()
        {
            if (sim == null || missionActive) return;
            if (!lostShown && sim.Ind.IsLost)
            {
                lostShown = true; sim.Clock.Paused = true;
                lostWhy = sim.Ind.Traffic <= 1f ? "Traffic flow collapsed." : (sim.Ind.Security <= 1f ? "Security collapsed." : "The environment collapsed.");
            }
            acc += sim.Clock.GameMinutesPerRealSecond() * Time.unscaledDeltaTime;
            int guard = 0;
            while (acc >= StepMinutes && guard++ < 400 && !sim.Clock.Paused) { sim.Step(StepMinutes); acc -= StepMinutes; }
            if (sim.Clock.Paused) acc = 0f;
        }

        // ---------------- coordinates ----------------
        Rect MapViewport { get { return new Rect(10f, 68f, Mathf.Max(240f, vw - 356f), Mathf.Max(240f, vh - 78f)); } }

        Vector2 M2S(float mx, float my)
        {
            Rect area = MapViewport;
            return new Vector2((mx - center.x) * zoom + area.center.x, (my - center.y) * zoom + area.center.y);
        }

        void FitView()
        {
            Rect area = MapViewport;
            zoom = Mathf.Max(0.2f, Mathf.Min((area.width - 24f) / cfg.mapWidth, (area.height - 24f) / cfg.mapHeight));
            minZoom = zoom * 0.7f;
            center = new Vector2(cfg.mapWidth * 0.5f, cfg.mapHeight * 0.5f);
        }

        Vector2 LaneOffset(MapNodeDef a, MapNodeDef b)
        {
            Vector2 d = new Vector2(b.x - a.x, b.y - a.y).normalized;
            return new Vector2(-d.y, d.x) * Mathf.Clamp(3.2f * zoom, 2.5f, 5f);
        }

        Vector2 ShipScreen(Ship s)
        {
            if (s.state == ShipState.Sailing && s.route != null && s.edgeIndex < s.route.Count)
            {
                var e = s.route[s.edgeIndex];
                return M2S(s.x, s.y) + LaneOffset(e.from, e.to);
            }
            return M2S(s.x, s.y) + new Vector2((s.id * 37) % 11 - 5, (s.id * 53) % 11 - 5) * 0.9f;
        }

        static Color PolicyColor(int level) { return level == 0 ? UiKit.Warn : (level == 1 ? UiKit.Accent : Purple); }
        static string Hm(float minutes) { return ((int)(minutes / 60f)).ToString() + ":" + ((int)(minutes % 60f)).ToString("00"); }

        // ---------------- GUI entry ----------------
        void OnGUI()
        {
            if (missionActive) return;
            if (sim == null)
            {
                GUI.Label(new Rect(20, 20, 800, 30), PersianUi.Translate("traffic_map.json could not be loaded. Check the Console."));
                return;
            }
            UiKit.Ensure();
            float scale = Mathf.Max(0.5f, Screen.height / 720f);
            var old = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            vw = Screen.width / scale; vh = 720f;
            if (!viewInit || Mathf.Abs(vw - viewWidth) > 1f || Mathf.Abs(vh - viewHeight) > 1f)
            {
                FitView(); viewInit = true; viewWidth = vw; viewHeight = vh;
            }

            Event e = Event.current;
            blockers.Clear();
            if (e.type == EventType.Repaint) DrawMap();
            DrawTopBar(); DrawIndicators(); DrawSelection(); DrawThreatAlert(); DrawLog(); DrawLegend();
            if (report != null) DrawReport(); else if (lostShown) DrawLost();
            HandleInput(e);
            GUI.matrix = old;
        }

        void DrawThreatAlert()
        {
            ThreatAlert alert = sim.GetOpenAlert();
            Rect mapArea = MapViewport;
            float panelWidth = Mathf.Min(404f, mapArea.width - 20f);
            float panelX = Mathf.Max(mapArea.x + 10f, mapArea.xMax - panelWidth - 10f);
            Rect r = new Rect(panelX, 68f, panelWidth, string.IsNullOrEmpty(missionLoadError) ? 142f : 164f);
            if (alert == null)
            {
                if (!string.IsNullOrEmpty(missionLoadError))
                {
                    Rect er = new Rect(panelX, 68f, panelWidth, 54f);
                    UiKit.Panel(er); Block(er);
                    UiKit.Txt(new Rect(er.x + 12, er.y + 5, er.width - 24, er.height - 10), missionLoadError, UiKit.SmallC, UiKit.Warn);
                }
                return;
            }
            UiKit.Panel(r); Block(r);
            UiKit.Txt(new Rect(r.x + 14, r.y + 7, r.width - 28, 23), "THREAT ALERT  |  VESSEL #" + alert.shipId, UiKit.Title, UiKit.Bad);
            UiKit.Txt(new Rect(r.x + 14, r.y + 32, r.width - 28, 19), alert.description, UiKit.Small, UiKit.Dim);
            float left = Mathf.Max(0f, alert.remainingMin);
            UiKit.Txt(new Rect(r.x + 14, r.y + 53, 180, 20), "Escape in " + Hm(left), UiKit.Small, left < 90f ? UiKit.Bad : UiKit.Warn);
            UiKit.Txt(new Rect(r.x + 194, r.y + 53, r.width - 208, 20), "Escape score " + alert.EscapeScore.ToString("0") + "/100", UiKit.SmallR, alert.EscapeScore > 65f ? UiKit.Bad : UiKit.Warn);
            UiKit.Bar(new Rect(r.x + 14, r.y + 77, r.width - 28, 8), alert.EscapeScore / 100f, alert.EscapeScore > 65f ? UiKit.Bad : UiKit.Warn);
            if (alert.status == ThreatAlertStatus.Pending)
            {
                if (UiKit.Button(new Rect(r.x + 14, r.y + 96, 202, 34), "PATROL: " + PatrolNames[patrolChoice], false, UiKit.Accent))
                    patrolChoice = (patrolChoice + 1) % PatrolNames.Length;
                if (UiKit.Button(new Rect(r.x + 226, r.y + 96, r.width - 240, 34), "DISPATCH", false, UiKit.Good))
                    DispatchPatrol(alert);
            }
            else UiKit.Txt(new Rect(r.x + 14, r.y + 98, r.width - 28, 30), "PATROL DISPATCHED - simulation clock paused", UiKit.SmallC, UiKit.Accent);
            if (!string.IsNullOrEmpty(missionLoadError))
                UiKit.Txt(new Rect(r.x + 14, r.y + 132, r.width - 28, 24), missionLoadError, UiKit.SmallC, UiKit.Warn);
        }

        void DispatchPatrol(ThreatAlert alert)
        {
            missionLoadError = null;
            resumeAfterMission = !sim.Clock.Paused;
            previousTimeScale = Time.timeScale;
            Time.timeScale = 1f;
            commandScene = gameObject.scene;
            sim.SetAlertDispatched(alert.id, true);
            sim.Clock.Paused = true;
            missionActive = true;
            MissionInput input = new MissionInput
            {
                missionType = "intercept", targetTypeId = alert.targetTypeId,
                timeOfDay = sim.Clock.Hour + sim.Clock.Minute / 60f,
                weather = new WeatherState { visibility = 0.9f, waveHeight = 0.35f },
                patrolShipId = PatrolIds[patrolChoice], civilianTrafficCount = 6, seed = seed + alert.id
            };
            MissionLaunchContext.Begin(input, alert.id);
            DontDestroyOnLoad(gameObject);
            StartCoroutine(LoadMissionAdditive());
        }

        IEnumerator LoadMissionAdditive()
        {
            Scene loadedScene = default(Scene);
            Scene existingNamedScene = string.IsNullOrEmpty(missionSceneName) ? default(Scene) : SceneManager.GetSceneByName(missionSceneName);
            bool canLoadNamedScene = !string.IsNullOrEmpty(missionSceneName) && Application.CanStreamedLevelBeLoaded(missionSceneName) &&
                                     (!existingNamedScene.IsValid() || existingNamedScene.handle != commandScene.handle);
            if (canLoadNamedScene)
            {
                AsyncOperation load = SceneManager.LoadSceneAsync(missionSceneName, LoadSceneMode.Additive);
                if (load != null)
                {
                    while (!load.isDone) yield return null;
                    loadedScene = SceneManager.GetSceneByName(missionSceneName);
                }
            }

            // The mission is generated entirely by MissionBootstrap, so a fresh runtime scene is a safe fallback.
            if (!loadedScene.IsValid() || !loadedScene.isLoaded)
            {
                loadedScene = SceneManager.CreateScene("CampaignMission_" + MissionLaunchContext.AlertId);
                if (loadedScene.IsValid() && loadedScene.isLoaded)
                {
                    SceneManager.SetActiveScene(loadedScene);
                    var bootstrapObject = new GameObject("MissionBootstrap");
                    SceneManager.MoveGameObjectToScene(bootstrapObject, loadedScene);
                    bootstrapObject.AddComponent<MissionBootstrap>();
                }
            }

            bool hasBootstrap = false;
            if (loadedScene.IsValid() && loadedScene.isLoaded)
            {
                missionScene = loadedScene;
                SceneManager.SetActiveScene(loadedScene);
                GameObject[] roots = loadedScene.GetRootGameObjects();
                for (int i = 0; i < roots.Length; i++)
                    if (roots[i].GetComponentInChildren<MissionBootstrap>(true) != null) { hasBootstrap = true; break; }
            }
            if (!hasBootstrap)
            {
                if (commandScene.IsValid() && commandScene.isLoaded) SceneManager.SetActiveScene(commandScene);
                if (loadedScene.IsValid() && loadedScene.isLoaded) SceneManager.UnloadSceneAsync(loadedScene);
                sim.SetAlertDispatched(MissionLaunchContext.AlertId, false);
                sim.Clock.Paused = !resumeAfterMission; Time.timeScale = previousTimeScale;
                MissionLaunchContext.End(); missionActive = false;
                missionLoadError = "Unity could not create a mission scene with MissionBootstrap.";
            }
        }

        void OnMissionCompleted(MissionCompleted completed)
        {
            if (!missionActive || !MissionLaunchContext.InCampaignMission || sim == null) return;
            int alertId = MissionLaunchContext.AlertId;
            sim.ApplyMissionResult(alertId, completed.result);
            missionSummary = "Last patrol: " + completed.result.outcome + " | response score " + GetResponseScore(alertId) + "/100";
            StartCoroutine(ReturnToCommand());
        }

        int GetResponseScore(int alertId)
        {
            for (int i = 0; i < sim.ThreatAlerts.Count; i++) if (sim.ThreatAlerts[i].id == alertId) return sim.ThreatAlerts[i].responseScore;
            return 0;
        }

        IEnumerator ReturnToCommand()
        {
            yield return null;
            if (commandScene.IsValid() && commandScene.isLoaded) SceneManager.SetActiveScene(commandScene);
            if (missionScene.IsValid() && missionScene.isLoaded)
            {
                AsyncOperation unload = SceneManager.UnloadSceneAsync(missionScene);
                if (unload != null) while (!unload.isDone) yield return null;
            }
            missionActive = false;
            MissionLaunchContext.End();
            sim.Clock.Paused = !resumeAfterMission;
            Time.timeScale = previousTimeScale;
        }

        // ---------------- map drawing ----------------
        void DrawMap()
        {
            mapLabelRects.Clear();
            GUI.color = new Color(0.04f, 0.12f, 0.2f); GUI.DrawTexture(new Rect(0, 0, vw, vh), Texture2D.whiteTexture); GUI.color = Color.white;
            Rect area = MapViewport;
            UiKit.RRect(area, new Color(0.015f, 0.05f, 0.085f), 12f);
            Vector2 p0 = M2S(0, 0), p1 = M2S(cfg.mapWidth, cfg.mapHeight);
            if (mapTex != null) GUI.DrawTexture(new Rect(p0.x, p0.y, p1.x - p0.x, p1.y - p0.y), mapTex);

            if (cfg.labels != null)
                foreach (var l in cfg.labels)
                {
                    Vector2 p = M2S(l.x, l.y); int keep = UiKit.SmallC.fontSize;
                    if (!area.Contains(p)) continue;
                    UiKit.SmallC.fontSize = Mathf.RoundToInt(l.size * Mathf.Clamp(zoom, 0.8f, 1.8f));
                    float labelWidth = Mathf.Clamp(UiKit.SmallC.CalcSize(new GUIContent(PersianUi.Translate(l.text))).x + 12f, 100f, 300f);
                    Rect labelRect = new Rect(p.x - labelWidth * 0.5f, p.y - 16, labelWidth, 32);
                    mapLabelRects.Add(labelRect);
                    UiKit.Txt(labelRect, l.text, UiKit.SmallC, new Color(1f, 1f, 1f, 0.4f));
                    UiKit.SmallC.fontSize = keep;
                }
            DrawEdges(); DrawNodes(); DrawShips(); DrawThreatMarker();
            UiKit.RBorder(area, new Color(0.32f, 0.76f, 0.92f, 0.46f), 12f, 1.5f);
        }

        void DrawThreatMarker()
        {
            ThreatAlert alert = sim.GetOpenAlert();
            if (alert == null) return;
            Vector2 p = M2S(alert.x, alert.y);
            float pulse = 13f + Mathf.Sin(Time.unscaledTime * 5f) * 3f;
            UiKit.Disc(p, 5f, UiKit.Bad);
            UiKit.RingAt(p, pulse, new Color(1f, 0.3f, 0.25f, 0.85f));
        }

        void DrawEdges()
        {
            MapGraph.Edge selEdge = selKind == SelKind.Edge ? sim.Graph.Find(selId) : null;
            MapGraph.Edge selRev = selEdge != null ? sim.Graph.Reverse(selEdge) : null;
            float w = Mathf.Clamp(2f * Mathf.Sqrt(zoom), 1.5f, 3.5f);
            foreach (var e in sim.Graph.Edges)
            {
                Vector2 off = LaneOffset(e.from, e.to);
                Vector2 a = M2S(e.from.x, e.from.y) + off, b = M2S(e.to.x, e.to.y) + off;
                float ratio = e.load / Mathf.Max(1f, e.def.capacity);
                Color c = e.closed ? UiKit.Bad : Color.Lerp(new Color(0.35f, 0.9f, 0.65f, 0.5f), new Color(1f, 0.35f, 0.25f, 0.95f), Mathf.Clamp01((ratio - 0.35f) / 1.1f));
                if (e == selEdge || e == selRev) UiKit.Line(a, b, w + 4f, new Color(1f, 1f, 1f, 0.3f));
                if (e.closed)
                {
                    int n = Mathf.Max(2, (int)((b - a).magnitude / 12f));
                    for (int i = 0; i < n; i += 2) UiKit.Line(Vector2.Lerp(a, b, i / (float)n), Vector2.Lerp(a, b, (i + 1) / (float)n), w, c);
                }
                else UiKit.Line(a, b, w, c);
            }
        }

        void DrawNodes()
        {
            float s = Mathf.Clamp(zoom, 0.8f, 1.7f);
            Rect mapArea = MapViewport;
            float alertWidth = Mathf.Min(404f, mapArea.width - 20f);
            float alertX = Mathf.Max(mapArea.x + 10f, mapArea.xMax - alertWidth - 10f);
            Rect[] reserved =
            {
                new Rect(10f, 8f, vw - 20f, 52f),
                new Rect(10f, 68f, 330f, 90f),
                new Rect(vw - 322f, 68f, 312f, 308f),
                new Rect(alertX, 68f, alertWidth, 164f),
                new Rect(10f, vh - 152f, 460f, 142f),
                new Rect(vw - 322f, vh - 118f, 312f, 108f)
            };
            mapLabelRects.AddRange(reserved);
            foreach (var n in cfg.nodes)
            {
                Vector2 p = M2S(n.x, n.y);
                PortState ps; bool has = sim.Ports.TryGetValue(n.id, out ps);
                Color pc = has ? PolicyColor(ps.policy) : UiKit.Dim;
                switch (n.kind)
                {
                    case "entry": UiKit.Disc(p, 7f * s, new Color(0.35f, 0.85f, 1f, 0.9f)); UiKit.RingAt(p, 11f * s, new Color(0.35f, 0.85f, 1f, 0.6f)); break;
                    case "junction": if (zoom > 1.2f) UiKit.Disc(p, 2.5f, new Color(1f, 1f, 1f, 0.4f)); break;
                    case "port": UiKit.Disc(p, 7f * s, Color.white); UiKit.RingAt(p, 10.5f * s, pc); break;
                    case "terminal": UiKit.Diamond(p, 6f * s, new Color(1f, 0.6f, 0.2f)); UiKit.RingAt(p, 11f * s, pc); break;
                    case "checkpoint": UiKit.Diamond(p, 7f * s, new Color(0.9f, 0.95f, 1f)); UiKit.RingAt(p, 12.5f * s, pc); break;
                }
                if (selKind == SelKind.Node && selId == n.id) UiKit.RingAt(p, 18f * s, new Color(1f, 1f, 1f, 0.95f));
                if (n.kind != "junction" || zoom > 1.6f) DrawNodeLabel(n.name, p, s);
                if (has && ps.queue.Count > 0) UiKit.Chip(new Rect(p.x + 12f * s, p.y - 4f, 40, 18), "Q " + ps.queue.Count, UiKit.Warn);
            }
        }

        void DrawNodeLabel(string text, Vector2 point, float scale)
        {
            Rect mapArea = MapViewport;
            int oldSize = UiKit.SmallC.fontSize;
            UiKit.SmallC.fontSize = Mathf.RoundToInt(13f * Mathf.Clamp(scale, 0.9f, 1.25f));
            string display = PersianUi.Translate(text);
            float width = Mathf.Clamp(UiKit.SmallC.CalcSize(new GUIContent(display)).x + 12f, 62f, 148f);
            float height = 20f;
            Rect[] candidates =
            {
                new Rect(point.x - width * 0.5f, point.y - 31f, width, height),
                new Rect(point.x - width * 0.5f, point.y + 13f, width, height),
                new Rect(point.x - width - 15f, point.y - height * 0.5f, width, height),
                new Rect(point.x + 15f, point.y - height * 0.5f, width, height)
            };
            Rect chosen = candidates[0];
            bool placed = false;
            for (int i = 0; i < candidates.Length && !placed; i++)
            {
                Rect candidate = candidates[i];
                if (candidate.x < mapArea.x + 4f || candidate.xMax > mapArea.xMax - 4f || candidate.y < mapArea.y + 4f || candidate.yMax > mapArea.yMax - 4f) continue;
                Rect padded = new Rect(candidate.x - 3f, candidate.y - 2f, candidate.width + 6f, candidate.height + 4f);
                bool overlap = false;
                for (int j = 0; j < mapLabelRects.Count; j++)
                    if (padded.Overlaps(mapLabelRects[j])) { overlap = true; break; }
                if (!overlap) { chosen = candidate; placed = true; }
            }
            if (placed)
            {
                mapLabelRects.Add(new Rect(chosen.x - 3f, chosen.y - 2f, chosen.width + 6f, chosen.height + 4f));
                UiKit.RRect(chosen, new Color(0.015f, 0.055f, 0.09f, 0.58f), 5f);
                UiKit.Txt(chosen, text, UiKit.SmallC, new Color(1f, 1f, 1f, 0.96f));
            }
            UiKit.SmallC.fontSize = oldSize;
        }

        void DrawShips()
        {
            float r = Mathf.Clamp(2.4f * Mathf.Sqrt(zoom), 2f, 5f);
            foreach (var s in sim.Ships)
            {
                Vector2 pos = ShipScreen(s);
                if (pos.x < -20 || pos.x > vw + 20 || pos.y < -20 || pos.y > vh + 20) continue;
                Color c = new Color(s.type.color[0], s.type.color[1], s.type.color[2]);
                UiKit.Disc(pos, r, c);
                if (s.state == ShipState.Waiting || s.state == ShipState.Queued) UiKit.RingAt(pos, r + 2.8f, UiKit.Warn);
                else if (s.state == ShipState.Serving) UiKit.RingAt(pos, r + 2.8f, UiKit.Good);
                else if (zoom > 1.4f) UiKit.Line(pos, pos + new Vector2(Mathf.Cos(s.heading), Mathf.Sin(s.heading)) * (r + 4f), 1.5f, c);
                if (selKind == SelKind.Ship && selShip == s.id) UiKit.RingAt(pos, r + 7f, Color.white);
            }
        }

        // ---------------- panels ----------------
        void Block(Rect r) { blockers.Add(r); }

        void DrawTopBar()
        {
            Rect bar = new Rect(10, 8, vw - 20, 52); UiKit.Panel(bar); Block(bar);
            UiKit.Txt(new Rect(26, 14, 230, 40), "DAY " + sim.GameDay + "   " + sim.Clock.Hour.ToString("00") + ":" + sim.Clock.Minute.ToString("00"), UiKit.Title);
            float x = 270;
            if (UiKit.Button(new Rect(x, 17, 62, 34), "PAUSE", sim.Clock.Paused, UiKit.Warn)) sim.Clock.Paused = !sim.Clock.Paused;
            x += 72;
            string[] lbl = { "x1", "x2", "x4", "x8", "x16" };
            for (int i = 0; i < 5; i++)
            {
                if (UiKit.Button(new Rect(x, 17, 50, 34), lbl[i], !sim.Clock.Paused && sim.Clock.SpeedLevel == i + 1)) { sim.Clock.SpeedLevel = i + 1; sim.Clock.Paused = false; }
                x += 56;
            }
            float exitX = vw - 20f - 104f;
            float chipWidth = 124f;
            float cx = exitX - 10f - (chipWidth * 3f + 16f);
            UiKit.Chip(new Rect(cx, 24, chipWidth, 22), "AT SEA  " + sim.ShipsAtSea, UiKit.Accent);
            UiKit.Chip(new Rect(cx + chipWidth + 8f, 24, chipWidth, 22), "WAITING  " + sim.ShipsWaiting, sim.ShipsWaiting > 15 ? UiKit.Bad : UiKit.Warn);
            UiKit.Chip(new Rect(cx + (chipWidth + 8f) * 2f, 24, chipWidth, 22), "DONE TODAY  " + sim.Today.completed, UiKit.Good);
            if (UiKit.Button(new Rect(exitX, 17f, 104f, 34f), "\u0628\u0627\u0632\u06af\u0634\u062a \u0633\u0647\u200c\u0628\u0639\u062f\u06cc", false, UiKit.Accent)) ReturnTo3D();
        }

        void IndRow(float x, float y, float w, string name, float v, float v0, Color col)
        {
            float d = v - v0;
            string ds = Mathf.Abs(d) < 0.05f ? "" : "  (" + (d > 0 ? "+" : "") + d.ToString("0.0") + ")";
            DrawPair(new Rect(x, y - 1, w, 22), name, v.ToString("0") + ds, UiKit.Dim, Mathf.Abs(d) < 0.05f ? Color.white : (d > 0 ? UiKit.Good : UiKit.Bad));
            UiKit.Bar(new Rect(x, y + 24, w, 9), v / 100f, col);
        }

        void DrawIndicators()
        {
            Rect r = new Rect(vw - 322, 68, 312, 308); UiKit.Panel(r); Block(r);
            float x = r.x + 14, w = r.width - 28, y = r.y + 8;
            UiKit.Txt(new Rect(x, y, w, 24), "INDICATORS  (change today)", UiKit.Small, UiKit.Accent); y += 26;
            IndRow(x, y, w, "Traffic Flow", sim.Ind.Traffic, sim.Today.traffic0, new Color(0.3f, 0.7f, 1f)); y += 44;
            IndRow(x, y, w, "Security", sim.Ind.Security, sim.Today.security0, new Color(0.95f, 0.72f, 0.2f)); y += 44;
            IndRow(x, y, w, "Environment", sim.Ind.Environment, sim.Today.environment0, new Color(0.3f, 0.85f, 0.4f)); y += 44;
            IndRow(x, y, w, "Reputation", sim.Ind.Reputation, sim.Today.reputation0, Purple); y += 46;
            DrawPair(new Rect(x, y, w, 20), "Smuggling risk", sim.Ind.SmugglingRisk.ToString("0"), UiKit.Dim); y += 20;
            DrawPair(new Rect(x, y, w, 20), "Pollution risk", sim.Ind.PollutionRisk.ToString("0"), UiKit.Dim); y += 20;
            DrawPair(new Rect(x, y, w, 20), "Insurance cost", "x" + sim.Ind.InsuranceMultiplier.ToString("0.00"), UiKit.Dim); y += 20;
            DrawPair(new Rect(x, y, w, 20), "Oil volatility", "x" + sim.Ind.OilPriceVolatility.ToString("0.00"), UiKit.Dim);
        }

        void DrawLog()
        {
            Rect area = MapViewport;
            float width = Mathf.Min(460f, area.width * 0.47f);
            Rect r = new Rect(area.x + 10f, area.yMax - 142f, width, 132f); UiKit.Panel(r, 0.94f); Block(r);
            UiKit.Txt(new Rect(r.x + 12, r.y + 4, 300, 20), "EVENT LOG", UiKit.Small, UiKit.Accent);
            float lineY = r.y + 26;
            if (!string.IsNullOrEmpty(missionSummary))
            {
                UiKit.Txt(new Rect(r.x + 12, lineY, r.width - 24, 18), FitLogLine(missionSummary, r.width - 24), UiKit.Small, UiKit.Accent);
                lineY += 18;
            }
            int n = Mathf.Min(string.IsNullOrEmpty(missionSummary) ? 5 : 4, sim.Log.Count);
            for (int i = 0; i < n; i++)
            {
                string line = sim.Log[sim.Log.Count - 1 - i];
                UiKit.Txt(new Rect(r.x + 12, lineY + i * 18, r.width - 24, 18), FitLogLine(line, r.width - 24), UiKit.Small, i == 0 ? Color.white : new Color(1f, 1f, 1f, 0.6f));
            }
        }

        static string FitLogLine(string value, float width)
        {
            if (string.IsNullOrEmpty(value)) return value;
            GUIStyle style = UiKit.Small;
            if (style.CalcSize(new GUIContent(PersianUi.Translate(value))).x <= width) return value;
            int length = value.Length;
            while (length > 8 && style.CalcSize(new GUIContent(PersianUi.Translate(value.Substring(0, length) + "…"))).x > width) length -= 2;
            return value.Substring(0, Mathf.Max(1, length)) + "…";
        }

        void DrawLegend()
        {
            Rect r = new Rect(vw - 322, vh - 118, 312, 108); UiKit.Panel(r, 0.9f); Block(r);
            int index = 0;
            foreach (var t in cfg.shipTypes)
            {
                float entryX = r.x + 14 + (index % 2) * 142f;
                float entryY = r.y + 8 + (index / 2) * 22f;
                UiKit.Disc(new Vector2(entryX + 6, entryY + 10), 5f, new Color(t.color[0], t.color[1], t.color[2]));
                UiKit.Txt(new Rect(entryX + 18, entryY, 116, 20), t.label, UiKit.Small);
                index++;
            }
            float y = r.y + 54, x = r.x + 14;
            UiKit.RingAt(new Vector2(x + 6, y + 10), 6f, UiKit.Warn); UiKit.Txt(new Rect(x + 18, y, 120, 20), "waiting", UiKit.Small);
            UiKit.RingAt(new Vector2(x + 106, y + 10), 6f, UiKit.Good); UiKit.Txt(new Rect(x + 118, y, 120, 20), "in service", UiKit.Small);
            UiKit.Txt(new Rect(x, y + 22, 290, 20), "Ring colour on ports = inspection policy", UiKit.Small, UiKit.Dim);
        }

        void DrawSelection()
        {
            if (selKind == SelKind.None)
            {
                Rect hint = new Rect(10, 68, 330, 78); UiKit.Panel(hint, 0.85f); Block(hint);
                UiKit.Txt(new Rect(hint.x + 14, hint.y + 8, hint.width - 28, 22), "Click a port, lane or ship", UiKit.Small, UiKit.Accent);
                UiKit.Txt(new Rect(hint.x + 14, hint.y + 30, hint.width - 28, 40), "Ports and the checkpoint: set inspection policy.\nLanes: close or reopen. Drag = pan, wheel = zoom.", UiKit.Small, UiKit.Dim);
                return;
            }
            if (selKind == SelKind.Node) DrawNodePanel();
            else if (selKind == SelKind.Edge) DrawEdgePanel();
            else DrawShipPanel();
        }

        void Row(float x, float y, float w, string a, string b, Color? col = null)
        {
            DrawPair(new Rect(x, y, w, 20), a, b, UiKit.Dim, col);
        }

        static void DrawPair(Rect rect, string label, string value, Color? labelColor = null, Color? valueColor = null)
        {
            bool rtl = PersianUi.ContainsPersian(PersianUi.Translate(label));
            if (!rtl)
            {
                UiKit.Txt(rect, label, UiKit.Small, labelColor);
                UiKit.Txt(rect, value, UiKit.SmallR, valueColor);
                return;
            }

            float valueWidth = rect.width * 0.4f;
            UiKit.Txt(new Rect(rect.x + valueWidth + 8f, rect.y, rect.width - valueWidth - 8f, rect.height), label, UiKit.SmallR, labelColor);
            UiKit.Txt(new Rect(rect.x, rect.y, valueWidth, rect.height), value, UiKit.Small, valueColor);
        }

        void DrawNodePanel()
        {
            MapNodeDef n; if (!sim.Graph.Nodes.TryGetValue(selId, out n)) { selKind = SelKind.None; return; }
            PortState ps; bool has = sim.Ports.TryGetValue(n.id, out ps);
            Rect r = new Rect(10, 68, 330, has ? 352 : 118); UiKit.Panel(r); Block(r);
            float x = r.x + 14, w = r.width - 28, y = r.y + 8;
            UiKit.Txt(new Rect(x, y, w, 26), n.name, UiKit.Title); y += 30;
            string kind = n.kind == "checkpoint" ? "Inspection checkpoint" : (n.kind == "terminal" ? "Oil terminal" : (n.kind == "port" ? "Port" : (n.kind == "entry" ? "Entry / exit point" : "Waypoint")));
            UiKit.Txt(new Rect(x, y, w, 20), kind + (n.placeholder ? "   (placeholder)" : ""), UiKit.Small, UiKit.Dim); y += 26;
            if (!has) { UiKit.Txt(new Rect(x, y, w, 40), "Ships enter and leave the strait here.", UiKit.Small, UiKit.Dim); return; }

            Row(x, y, w, "Berths in use", ps.serving.Count + " / " + n.berths); y += 22;
            Row(x, y, w, "Ships queuing", ps.queue.Count.ToString(), ps.queue.Count >= 4 ? UiKit.Bad : (ps.queue.Count > 0 ? UiKit.Warn : UiKit.Good)); y += 22;
            Row(x, y, w, "Average wait", (ps.calls > 0 ? ps.totalWaitMin / ps.calls / 60f : 0f).ToString("0.0") + " h"); y += 22;
            Row(x, y, w, "Inspections", ps.inspections.ToString()); y += 22;
            Row(x, y, w, "Violations caught", ps.caught.ToString(), UiKit.Good); y += 22;
            Row(x, y, w, "Innocent ships stopped", ps.innocentsStopped.ToString(), ps.innocentsStopped > 0 ? UiKit.Warn : (Color?)null); y += 30;

            UiKit.Txt(new Rect(x, y, w, 20), "INSPECTION POLICY", UiKit.Small, UiKit.Accent); y += 24;
            float bw = (w - 12) / 3f;
            for (int i = 0; i < 3; i++)
                if (UiKit.Button(new Rect(x + i * (bw + 6), y, bw, 34), TrafficSim.PolicyName(i), ps.policy == i, PolicyColor(i))) sim.SetPolicy(n.id, i);
            y += 44;
            UiKit.Txt(new Rect(x, y, w, 54), PolicyTips[ps.policy], UiKit.Small, new Color(1f, 1f, 1f, 0.8f));
        }

        void DrawEdgePanel()
        {
            var e = sim.Graph.Find(selId); if (e == null) { selKind = SelKind.None; return; }
            Rect r = new Rect(10, 68, 330, 214); UiKit.Panel(r); Block(r);
            float x = r.x + 14, w = r.width - 28, y = r.y + 8;
            UiKit.Txt(new Rect(x, y, w, 26), "Shipping lane", UiKit.Title); y += 30;
            UiKit.Txt(new Rect(x, y, w, 20), e.from.name + "  >  " + e.to.name, UiKit.Small, UiKit.Dim); y += 26;
            Row(x, y, w, "Ships sailing it", e.load + " / " + e.def.capacity.ToString("0")); y += 22;
            Row(x, y, w, "Speed (congestion)", (sim.Congestion(e) * 100f).ToString("0") + "%", sim.Congestion(e) < 0.7f ? UiKit.Bad : UiKit.Good); y += 22;
            Row(x, y, w, "Length", e.lengthNm.ToString("0") + " nm"); y += 22;
            Row(x, y, w, "Status", e.closed ? "CLOSED" : "open", e.closed ? UiKit.Bad : UiKit.Good); y += 32;
            if (UiKit.Button(new Rect(x, y, w, 34), e.closed ? "Reopen lane (both ways)" : "Close lane (both ways)", e.closed, UiKit.Bad)) sim.SetLaneClosed(e.Id, !e.closed);
            y += 42;
            UiKit.Txt(new Rect(x, y, w, 36), "Ships reroute if they can; otherwise they wait.", UiKit.Small, UiKit.Dim);
        }

        void DrawShipPanel()
        {
            Ship s = null; foreach (var q in sim.Ships) if (q.id == selShip) { s = q; break; }
            if (s == null) { selKind = SelKind.None; return; }
            Rect r = new Rect(10, 68, 330, 214); UiKit.Panel(r); Block(r);
            float x = r.x + 14, w = r.width - 28, y = r.y + 8;
            UiKit.Txt(new Rect(x, y, w, 26), s.type.label + "  #" + s.id, UiKit.Title, new Color(s.type.color[0], s.type.color[1], s.type.color[2])); y += 30;
            Row(x, y, w, "From", sim.Graph.Nodes[s.originId].name); y += 22;
            Row(x, y, w, "To", sim.Graph.Nodes[s.destId].name); y += 22;
            Row(x, y, w, "Calling at", s.callId != null ? sim.Graph.Nodes[s.callId].name : "(passing through)"); y += 22;
            Row(x, y, w, "State", s.state.ToString()); y += 22;
            Row(x, y, w, "Time lost", Hm(s.delayMin) + " h", s.delayMin > 240f ? UiKit.Warn : (Color?)null); y += 22;
            Row(x, y, w, "Inspected", s.inspected ? "yes" : "no"); y += 22;
            if (s.caught) Row(x, y, w, "Result", "VIOLATION FOUND", UiKit.Bad);
        }

        void DrawReport()
        {
            GUI.color = new Color(0, 0, 0, 0.55f); GUI.DrawTexture(new Rect(0, 0, vw, vh), Texture2D.whiteTexture); GUI.color = Color.white;
            Block(new Rect(0, 0, vw, vh));
            float w = 580, h = 430, x = (vw - w) / 2f, y = (vh - h) / 2f;
            UiKit.Panel(new Rect(x, y, w, h));
            UiKit.Txt(new Rect(x, y + 12, w, 40), "DAY " + report.day + " REPORT", UiKit.Big, UiKit.Accent);
            float cx = x + 30, cw = w - 60, cy = y + 66;
            Row(cx, cy, cw, "Ships completed", report.completed.ToString()); cy += 22;
            Row(cx, cy, cw, "Average delay", Hm(report.avgDelayMin) + " h", report.avgDelayMin > 240f ? UiKit.Warn : (Color?)null); cy += 22;
            Row(cx, cy, cw, "Inspections / violations caught", report.inspections + " / " + report.caught); cy += 22;
            Row(cx, cy, cw, "Innocent ships stopped", report.innocentsStopped.ToString(), report.innocentsStopped > 0 ? UiKit.Warn : (Color?)null); cy += 32;
            DeltaRow(cx, cy, cw, "Traffic Flow", report.traffic0, report.traffic1); cy += 24;
            DeltaRow(cx, cy, cw, "Security", report.security0, report.security1); cy += 24;
            DeltaRow(cx, cy, cw, "Environment", report.environment0, report.environment1); cy += 24;
            DeltaRow(cx, cy, cw, "Reputation", report.reputation0, report.reputation1); cy += 34;
            int shown = Mathf.Min(4, report.notes.Count);
            for (int i = 0; i < shown; i++) { UiKit.Txt(new Rect(cx, cy, cw, 20), "-  " + report.notes[i], UiKit.Small, new Color(1f, 0.95f, 0.7f)); cy += 20; }
            if (UiKit.Button(new Rect(x + w / 2f - 174, y + h - 54, 164, 38), "Continue", true)) { report = null; sim.Clock.Paused = false; }
            if (UiKit.Button(new Rect(x + w / 2f + 10, y + h - 54, 164, 38), "\u0628\u0627\u0632\u06af\u0634\u062a \u0633\u0647\u200c\u0628\u0639\u062f\u06cc", false, UiKit.Accent)) ReturnTo3D();
        }

        void DeltaRow(float x, float y, float w, string name, float a, float b)
        {
            float d = b - a;
            DrawPair(new Rect(x, y, w, 22), name,
                a.ToString("0") + "  >  " + b.ToString("0") + "   (" + (d >= 0 ? "+" : "") + d.ToString("0.0") + ")",
                UiKit.Dim, Mathf.Abs(d) < 0.5f ? Color.white : (d > 0 ? UiKit.Good : UiKit.Bad));
        }

        void DrawLost()
        {
            GUI.color = new Color(0, 0, 0, 0.6f); GUI.DrawTexture(new Rect(0, 0, vw, vh), Texture2D.whiteTexture); GUI.color = Color.white;
            Block(new Rect(0, 0, vw, vh));
            float w = 520, h = 250, x = (vw - w) / 2f, y = (vh - h) / 2f;
            UiKit.Panel(new Rect(x, y, w, h));
            UiKit.Txt(new Rect(x, y + 16, w, 40), "THE STRAIT HAS FAILED", UiKit.Big, UiKit.Bad);
            UiKit.Txt(new Rect(x + 30, y + 78, w - 60, 40), lostWhy + " An indicator reached zero.", UiKit.Center);
            UiKit.Txt(new Rect(x + 30, y + 116, w - 60, 40), "DAY " + sim.GameDay + ".  Tip: do not close the strait for long, and balance inspections.", UiKit.SmallC, UiKit.Dim);
            if (UiKit.Button(new Rect(x + w / 2f - 174, y + h - 60, 164, 38), "Restart", true, UiKit.Bad)) RestartScene();
            if (UiKit.Button(new Rect(x + w / 2f + 10, y + h - 60, 164, 38), "\u0628\u0627\u0632\u06af\u0634\u062a \u0633\u0647\u200c\u0628\u0639\u062f\u06cc", false, UiKit.Accent)) ReturnTo3D();
        }

        // ---------------- input ----------------
        bool OverUI(Vector2 m) { foreach (var r in blockers) if (r.Contains(m)) return true; return false; }

        void HandleInput(Event e)
        {
            if (report != null || lostShown) return;
            Vector2 m = e.mousePosition; bool over = OverUI(m);
            switch (e.type)
            {
                case EventType.ScrollWheel:
                    if (!over)
                    {
                        float oldZoom = zoom;
                        zoom = Mathf.Clamp(zoom * (1f - e.delta.y * 0.08f), minZoom, MaxZoom);
                        Vector2 mapCenter = MapViewport.center;
                        Vector2 mm = new Vector2((m.x - mapCenter.x) / oldZoom + center.x, (m.y - mapCenter.y) / oldZoom + center.y);
                        center = mm - new Vector2((m.x - mapCenter.x) / zoom, (m.y - mapCenter.y) / zoom);
                        e.Use();
                    }
                    break;
                case EventType.MouseDown:
                    if (!over) { dragging = true; dragLast = m; dragMoved = 0f; }
                    break;
                case EventType.MouseDrag:
                    if (dragging) { Vector2 d = m - dragLast; dragLast = m; center -= d / zoom; dragMoved += d.magnitude; e.Use(); }
                    break;
                case EventType.MouseUp:
                    if (dragging) { dragging = false; if (dragMoved < 4f && e.button == 0) Pick(m); e.Use(); }
                    break;
                case EventType.KeyDown:
                    if (e.keyCode == KeyCode.Space) { sim.Clock.Paused = !sim.Clock.Paused; e.Use(); }
                    else if (e.keyCode >= KeyCode.Alpha1 && e.keyCode <= KeyCode.Alpha5) { sim.Clock.SpeedLevel = e.keyCode - KeyCode.Alpha1 + 1; sim.Clock.Paused = false; e.Use(); }
                    else if (e.keyCode == KeyCode.Escape)
                    {
                        if (selKind != SelKind.None) selKind = SelKind.None;
                        else ReturnTo3D();
                        e.Use();
                    }
                    break;
            }
        }

        void ReturnTo3D()
        {
            var controller = GetComponent<MissionController>();
            if (controller != null)
            {
                Time.timeScale = 1f;
                controller.enabled = true;
                Destroy(this);
                return;
            }

            if (!string.IsNullOrEmpty(missionSceneName) && Application.CanStreamedLevelBeLoaded(missionSceneName))
            {
                Time.timeScale = 1f;
                SceneManager.LoadScene(missionSceneName, LoadSceneMode.Single);
                return;
            }

            missionLoadError = "No 3D return scene is configured.";
        }

        void RestartScene()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        static float DistToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a; float len2 = ab.sqrMagnitude;
            float t = len2 > 0.0001f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2) : 0f;
            return Vector2.Distance(p, a + ab * t);
        }

        void Pick(Vector2 m)
        {
            Ship bestShip = null; float bd = 9f;
            foreach (var s in sim.Ships) { float d = Vector2.Distance(ShipScreen(s), m); if (d < bd) { bd = d; bestShip = s; } }
            if (bestShip != null) { selKind = SelKind.Ship; selShip = bestShip.id; return; }

            MapNodeDef bn = null; bd = 16f;
            foreach (var n in cfg.nodes)
            {
                if (n.kind == "junction" && zoom < 1.2f) continue;
                float d = Vector2.Distance(M2S(n.x, n.y), m); if (d < bd) { bd = d; bn = n; }
            }
            if (bn != null) { selKind = SelKind.Node; selId = bn.id; return; }

            MapGraph.Edge be = null; bd = 7f;
            foreach (var e in sim.Graph.Edges)
            {
                Vector2 off = LaneOffset(e.from, e.to);
                float d = DistToSegment(m, M2S(e.from.x, e.from.y) + off, M2S(e.to.x, e.to.y) + off);
                if (d < bd) { bd = d; be = e; }
            }
            if (be != null) { selKind = SelKind.Edge; selId = be.Id; return; }
            selKind = SelKind.None;
        }
    }
}
