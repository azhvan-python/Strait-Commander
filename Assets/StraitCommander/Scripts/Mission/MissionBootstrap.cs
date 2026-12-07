using System.Collections.Generic;
using UnityEngine;
using StraitCommander.Bus;

namespace StraitCommander.Mission
{
    /// <summary>
    /// Attach to an empty GameObject in an empty scene and press Play.
    /// Builds the whole intercept mission from code. Uses real models from Resources/Models
    /// (falls back to placeholder shapes when a model is missing).
    /// </summary>
    public class MissionBootstrap : MonoBehaviour
    {
        [Header("Mission input")]
        public string targetTypeId = "dhow"; // fast_boat, dhow, fishing_suspect, decoy_civilian
        [Range(0, 24)] public float timeOfDay = 12f;
        [Range(0, 1)] public float visibility = 1f;
        [Range(0, 1)] public float waveHeight = 0.35f;
        public string patrolShipId = "patrol_01";
        public int civilianTrafficCount = 6;
        public int seed = 1;

        void OnEnable() { EventBus.Subscribe<MissionCompleted>(OnCompleted); }
        void OnDisable() { EventBus.Unsubscribe<MissionCompleted>(OnCompleted); }
        void OnCompleted(MissionCompleted e)
        {
            var r = e.result;
            Debug.Log("[Mission] " + r.outcome + " | " + r.durationSec.ToString("0") + "s | damage " + r.shipDamage01.ToString("0.00") +
                      " | incidents " + r.civilianIncidents + " | evidence " + r.evidenceItems + " | pressure " + r.finalPressure.ToString("0"));
        }

        void Start()
        {
            MissionInput input;
            if (!MissionLaunchContext.TryConsume(out input))
                input = new MissionInput
                {
                    missionType = "intercept", targetTypeId = targetTypeId, timeOfDay = timeOfDay,
                    weather = new WeatherState { visibility = visibility, waveHeight = waveHeight },
                    patrolShipId = patrolShipId, civilianTrafficCount = civilianTrafficCount, seed = seed
                };
            Build(input);
        }

        static Material Mat(Color c) { return ModelFactory.Mat(c); }

        static bool IsSafeWaterSpawn(Vector3 point, List<Bounds> land, float margin)
        {
            if (WorldBounds.NearCoast(point, margin)) return false;
            for (int i = 0; i < land.Count; i++)
            {
                Bounds b = land[i];
                if (point.x >= b.min.x - margin && point.x <= b.max.x + margin &&
                    point.z >= b.min.z - margin && point.z <= b.max.z + margin) return false;
            }
            return true;
        }

        static Vector3 FindSafeWaterSpawn(System.Random rng, float heading, float minDistance, float maxDistance,
            float angleSpread, float scale, List<Bounds> land, float margin)
        {
            for (int i = 0; i < 96; i++)
            {
                float angle = heading + ((float)rng.NextDouble() * 2f - 1f) * angleSpread;
                float distance = (minDistance + (float)rng.NextDouble() * (maxDistance - minDistance)) * scale;
                Vector3 candidate = MissionMath.Polar(angle, distance);
                if (IsSafeWaterSpawn(candidate, land, margin)) return candidate;
            }

            // Deterministic fallback: expand forward until the spawn clears nearby terrain.
            for (int i = 0; i < 48; i++)
            {
                Vector3 candidate = MissionMath.Polar(heading + (i % 2 == 0 ? 1f : -1f) * ((i + 1) / 2) * 4f,
                    (minDistance + 100f + i * 15f) * scale);
                if (IsSafeWaterSpawn(candidate, land, margin)) return candidate;
            }
            return MissionMath.Polar(heading, maxDistance * scale);
        }

        static GameObject Disc(string name, Vector3 pos, float radius, float height, Color c)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(g.GetComponent<Collider>()); g.name = name;
            g.transform.position = pos; g.transform.localScale = new Vector3(radius * 2f, height, radius * 2f);
            g.GetComponent<Renderer>().sharedMaterial = Mat(c);
            return g;
        }

        /// <summary>Flat sandy land behind the harbor (harbor-local: shoreline at z = 2, land towards -Z), so the harbor is part of a coast.</summary>
        static void BuildCoastLand(Transform parent)
        {
            float xr = 6000f, zFar = -3500f;
            float[] zs = { 2f, -8f, zFar }, ys = { -0.9f, 1.15f, 1.15f };
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var norms = new List<Vector3>();
            for (int r = 0; r < 3; r++)
            {
                verts.Add(new Vector3(-xr, ys[r], zs[r])); verts.Add(new Vector3(xr, ys[r], zs[r]));
                uvs.Add(new Vector2(-xr / 25f, zs[r] / 25f)); uvs.Add(new Vector2(xr / 25f, zs[r] / 25f));
                norms.Add(Vector3.up); norms.Add(Vector3.up);
            }
            var tris = new List<int>();
            for (int r = 0; r < 2; r++)
            {
                int a = r * 2, b = r * 2 + 1, c = (r + 1) * 2, d = (r + 1) * 2 + 1;
                tris.AddRange(new[] { a, c, b, b, c, d });   // both windings, so it is visible whatever the shader culls
                tris.AddRange(new[] { a, b, c, b, d, c });
            }
            var mesh = new Mesh { name = "CoastLand" };
            mesh.SetVertices(verts); mesh.SetNormals(norms); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0); mesh.RecalculateBounds();
            var go = new GameObject("CoastLand"); go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var m = ModelFactory.Mat(Color.white);
            var sand = Resources.Load<Texture2D>("Textures/sand");
            if (sand != null) m.mainTexture = sand; else m.color = new Color(0.85f, 0.75f, 0.5f);
            go.AddComponent<MeshRenderer>().sharedMaterial = m;
        }

        void Build(MissionInput input)
        {
            var T = MissionTuning.Load();
            if (input.patrolShipId == "patrol_02") { T.patrolMaxSpeed *= 1.18f; T.patrolTurnRate *= 0.92f; }
            else if (input.patrolShipId == "patrol_03") { T.patrolMaxSpeed *= 0.9f; T.patrolTurnRate *= 1.22f; T.patrolAccel *= 1.08f; }
            float S = Mathf.Max(0.5f, T.worldScale);
            T.arenaRadius *= S;
            T.alertRadius *= S;
            ModelFactory.DraftScale = T.vesselDraftScale;
            WorldBounds.Reset();
            bool hasHarbor = T.startInHarbor && ModelFactory.Exists("harbor_south");
            float spread = hasHarbor ? 80f : 180f;     // with a coast behind the harbor, everything is placed in the sea in front of it
            WaveField.Configure(input.weather.waveHeight, input.seed);
            var def = T.GetTarget(input.targetTypeId);
            var rng = new System.Random(input.seed);
            float theta = (float)rng.NextDouble() * 360f;
            float tod = input.timeOfDay;
            bool night = MissionMath.IsNight(tod);
            bool sunset = !night && (tod < 7.5f || tod >= 17f);

            // ---- Sky, light, fog ----
#if UNITY_2022_2_OR_NEWER
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) l.enabled = false;
#else
            foreach (var l in FindObjectsOfType<Light>()) l.enabled = false;
#endif
            Color fogCol, waterCol; float sun;
            string skyName;
            if (night) { skyName = "sky_night"; fogCol = new Color(0.2f, 0.28f, 0.42f); waterCol = new Color(0.04f, 0.1f, 0.2f); sun = 0.15f; }
            else if (sunset) { skyName = "sky_sunset"; fogCol = new Color(0.82f, 0.62f, 0.5f); waterCol = new Color(0.25f, 0.28f, 0.4f); sun = 0.7f; }
            else { skyName = "sky_day"; fogCol = new Color(0.75f, 0.85f, 0.9f); waterCol = new Color(0.08f, 0.36f, 0.5f); sun = 1.2f; }

            var cam = Camera.main;
            if (cam == null) { var cg = new GameObject("Main Camera"); cg.tag = "MainCamera"; cam = cg.AddComponent<Camera>(); cg.AddComponent<AudioListener>(); }
            cam.farClipPlane = Mathf.Max(8000f, T.arenaRadius * 4f + 6000f);
            var skyTex = Resources.Load<Texture2D>("Sky/" + skyName);
            var skySh = Shader.Find("Skybox/Panoramic");
            if (skyTex != null && skySh != null)
            {
                var sm = new Material(skySh); sm.SetTexture("_MainTex", skyTex);
                if (sm.HasProperty("_Exposure")) sm.SetFloat("_Exposure", night ? 0.7f : 1f);
                if (sm.HasProperty("_Rotation")) sm.SetFloat("_Rotation", theta); // sun position varies with seed
                RenderSettings.skybox = sm; cam.clearFlags = CameraClearFlags.Skybox;
            }
            else { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = fogCol; Debug.LogWarning("[Sky] panorama not found, using flat color."); }

            var lg = new GameObject("Sun"); var sunL = lg.AddComponent<Light>();
            sunL.type = LightType.Directional; sunL.intensity = sun; sunL.color = Color.Lerp(Color.white, fogCol, 0.3f);
            lg.transform.rotation = Quaternion.Euler(night ? 30f : (sunset ? 12f : 50f), (float)rng.NextDouble() * 360f, 0);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = fogCol * (night ? 0.45f : 0.6f);
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Exponential; RenderSettings.fogColor = fogCol;
            RenderSettings.fogDensity = Mathf.Lerp(0.0004f, 0.012f, 1f - input.weather.visibility);

            // ---- Water ----
            // Moving water mesh centred on the camera; heights come from WaveField (shared with the boats).
            var water = new GameObject("Water");
            water.AddComponent<MeshFilter>(); water.AddComponent<MeshRenderer>();
            var wsurf = water.AddComponent<WaterSurface>(); wsurf.follow = cam.transform; wsurf.maxRadius = T.arenaRadius * 2f + 6000f;
            var wm = Mat(waterCol);
            var nrm = Resources.Load<Texture2D>("Textures/water_normal");
            if (nrm != null && wm.HasProperty("_BumpMap"))
            {
                wm.SetTexture("_BumpMap", nrm); wm.EnableKeyword("_NORMALMAP");
                wm.SetFloat("_BumpScale", 0.5f + input.weather.waveHeight * 1.5f);
                wm.SetTextureScale("_BumpMap", Vector2.one);
            }
            if (wm.HasProperty("_Smoothness")) wm.SetFloat("_Smoothness", 0.92f);
            if (wm.HasProperty("_Glossiness")) wm.SetFloat("_Glossiness", 0.92f);
            water.GetComponent<Renderer>().sharedMaterial = wm;
            water.AddComponent<WaterScroll>();

            // ---- Escape zones (islands) and forbidden waters ----
            // Three escape islands in a seed-dependent order, each sized to the same escape-zone footprint
            // and centred on its zone.
            var zones = new List<Vector3>();
            var islandLand = new List<Bounds>();
            float[] zoneAngles = hasHarbor ? new[] { 55f, -55f, 8f } : new[] { 35f, -35f, 90f };
            foreach (float za in zoneAngles) zones.Add(MissionMath.Polar(theta + za, 1300f * S));
            string[] islandModels = { "island_naz", "island_qeshm", "kharg_island_rotating_beacons" };
            for (int i = islandModels.Length - 1; i > 0; i--) { int j = rng.Next(i + 1); string tmp = islandModels[i]; islandModels[i] = islandModels[j]; islandModels[j] = tmp; }
            for (int zi = 0; zi < zones.Count; zi++)
            {
                Vector3 z = zones[zi];
                if (ModelFactory.Exists(islandModels[zi]))
                {
                    var isl = ModelFactory.Create("EscapeIsland_" + zi, islandModels[zi], Vector3.one, Color.gray);
                    var rs = isl.GetComponentsInChildren<Renderer>();
                    if (rs.Length > 0)
                    {
                        Bounds b0 = rs[0].bounds; foreach (var rr in rs) b0.Encapsulate(rr.bounds);
                        float sc = T.escapeZoneRadius * 2.1f / Mathf.Max(b0.size.x, b0.size.z);
                        isl.transform.localScale = Vector3.one * sc;
                        isl.transform.rotation = Quaternion.Euler(0, (float)rng.NextDouble() * 360f, 0);
                        isl.transform.position = Vector3.zero;
                        Bounds b1 = rs[0].bounds; foreach (var rr in rs) b1.Encapsulate(rr.bounds);
                        isl.transform.position = new Vector3(z.x - b1.center.x, 0f, z.z - b1.center.z);
                        b1 = rs[0].bounds; foreach (var rr in rs) b1.Encapsulate(rr.bounds);
                        islandLand.Add(b1);
                    }
                    else islandLand.Add(new Bounds(z, new Vector3(T.escapeZoneRadius * 2f, 2f, T.escapeZoneRadius * 2f)));
                }
                else
                {
                    Disc("EscapeZone", z + Vector3.up * 0.5f, T.escapeZoneRadius, 3f, new Color(0.55f, 0.45f, 0.3f));
                    islandLand.Add(new Bounds(z, new Vector3(T.escapeZoneRadius * 2f, 2f, T.escapeZoneRadius * 2f)));
                }
            }
            Vector3 forbidden = MissionMath.Polar(theta + (hasHarbor ? -75f : 120f), 700f * S);
            float forbR = 150f * S;
            Disc("ForbiddenWaters", forbidden + Vector3.up * (WaveField.MaxHeight + 0.2f), forbR, 0.1f, new Color(0.7f, 0.1f, 0.1f));
            int nBorder = Mathf.RoundToInt(24 * S); float stepB = 360f / nBorder;
            for (int i = 0; i < nBorder; i++)
            {
                var b = ModelFactory.Create("BorderBuoy" + i, "buoy_border", new Vector3(2, 5, 2), new Color(0.9f, 0.7f, 0.1f));
                b.transform.position = forbidden + MissionMath.Polar(i * stepB, forbR);
                b.transform.rotation = Quaternion.Euler(0, i * stepB + 90f, 0);
                b.AddComponent<Bobber>(); var brg = b.GetComponent<ModelRig>(); if (brg != null) brg.SetNight(night, false);
            }
            int nNav = Mathf.RoundToInt(6 * S);
            for (int i = 0; i < nNav; i++)
            {
                var b = ModelFactory.Create("NavBuoy" + i, "buoy_nav", new Vector3(2, 5, 2), new Color(0.9f, 0.2f, 0.1f));
                b.transform.position = MissionMath.Polar(theta + ((float)rng.NextDouble() * 2f - 1f) * spread, (150f + (float)rng.NextDouble() * 950f) * S);
                b.AddComponent<Bobber>(); var brg = b.GetComponent<ModelRig>(); if (brg != null) brg.SetNight(night, false);
            }

            // ---- Harbor: the mission starts moored alongside the quay ----
            // Model layout (local): land at -Z, quay edge at z = 2, open basin in front, pier on the right, breakwater on the left.
            if (hasHarbor)
            {
                Vector3 berth = new Vector3(0f, 0f, 60f);                    // spawn clear of the quay in open water
                var hb = ModelFactory.Create("Harbor", "harbor_south", Vector3.one, new Color(0.8f, 0.7f, 0.5f));
                hb.transform.rotation = Quaternion.Euler(0, theta, 0);
                hb.transform.position = -(hb.transform.rotation * berth);   // the berth ends up at the world origin = where the patrol boat starts
                BuildCoastLand(hb.transform);
                // Keep the boat's full collision radius seaward of the visual shoreline.
                WorldBounds.SetCoast(MissionMath.Polar(theta, 1f), 2f - berth.z + T.collisionRadius);
                Vector3 ax = hb.transform.right, az = hb.transform.forward;
                WorldBounds.AddBox(hb.transform.TransformPoint(new Vector3(27.5f, 0f, 13f)), ax, az, 6f, 11f);       // pier
                WorldBounds.AddBox(hb.transform.TransformPoint(new Vector3(24.5f, 0f, 27f)), ax, az, 9.5f, 3f);      // pier head
                float[,] bw = { { -37f, 10f }, { -33f, 14f }, { -28f, 18f }, { -22f, 21.5f }, { -16f, 24.5f }, { -10f, 27f }, { -8f, 28f } };
                for (int bi = 0; bi < bw.GetLength(0); bi++)
                    WorldBounds.AddCircle(hb.transform.TransformPoint(new Vector3(bw[bi, 0], 0f, bw[bi, 1])), 4.5f);   // breakwater
            }

            // ---- Patrol boat ----
            string heidarModel = "heidar_110_fast_boat";
            bool hasFastBoatModel = ModelFactory.Exists(heidarModel);
            string legacyHeidarModel = "heidar_110_with_kowsar1_missiles";
            bool hasLegacyHeidarModel = !hasFastBoatModel && ModelFactory.Exists(legacyHeidarModel);
            string patrolModel = hasFastBoatModel ? heidarModel : (hasLegacyHeidarModel ? legacyHeidarModel : T.patrolModelId);
            var pg = ModelFactory.Create("PatrolBoat", patrolModel, new Vector3(4.3f, 2.9f, 14.4f), new Color(0.85f, 0.88f, 0.92f), true);
            pg.transform.position = Vector3.zero; pg.transform.rotation = Quaternion.Euler(0, theta, 0);
            var patrol = pg.AddComponent<PatrolBoat>(); patrol.Configure(T); patrol.roughness = input.weather.waveHeight; patrol.rig = pg.GetComponent<ModelRig>();
            var spotG = new GameObject("Searchlight"); var visual = pg.transform.Find("Visual"); spotG.transform.SetParent(visual != null ? visual : pg.transform, false);
            Transform[] missileLaunchers;
            Transform[] missileVisuals;
            if (hasFastBoatModel)
            {
                missileLaunchers = FindModelParts(pg.transform, "Missile_Launcher_Port", "Missile_Launcher_Starboard");
                missileVisuals = FindModelParts(pg.transform, "Missile_Launcher_Port_Caps", "Missile_Launcher_Starboard_Caps");
            }
            else if (hasLegacyHeidarModel)
            {
                missileLaunchers = new Transform[0];
                missileVisuals = new Transform[0];
            }
            else AddMissileLaunchers(visual != null ? visual : pg.transform, out missileLaunchers, out missileVisuals);
            var head = patrol.rig != null ? patrol.rig.SearchlightHead : null;
            spotG.transform.localPosition = head != null ? spotG.transform.parent.InverseTransformPoint(head.position) + new Vector3(0, 0, 1f) : new Vector3(T.patrolSearchlightOffset[0], T.patrolSearchlightOffset[1], T.patrolSearchlightOffset[2]);
            spotG.transform.localRotation = Quaternion.identity; // bow = +Z
            var spot = spotG.AddComponent<Light>(); spot.type = LightType.Spot; spot.range = 260f; spot.spotAngle = 35f; spot.intensity = 60f; spot.enabled = false;
            var chase = cam.gameObject.GetComponent<ChaseCamera>(); if (chase == null) chase = cam.gameObject.AddComponent<ChaseCamera>();
            chase.target = pg.transform;
            cam.transform.position = pg.transform.position + Quaternion.Euler(0, theta, 0) * chase.offset;

            // ---- Target ----
            Color tc = new Color(def.color[0], def.color[1], def.color[2]);
            var tg = ModelFactory.Create("Target_" + def.id, def.modelId, new Vector3(def.size[0], def.size[1], def.size[2]), tc, true);
            tg.transform.position = FindSafeWaterSpawn(rng, theta, 130f, 195f, 14f, S, islandLand, def.radius + 22f);
            tg.transform.rotation = Quaternion.Euler(0, theta + (float)(rng.NextDouble() * 120.0 - 60.0), 0);
            var target = tg.AddComponent<TargetBoat>(); target.Init(def, T, zones, input.seed); target.rig = tg.GetComponent<ModelRig>();
            // Red spinning diamond above the suspect so you can always tell which vessel is the target.
            var mk = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(mk.GetComponent<Collider>()); mk.name = "SuspectMarker";
            mk.transform.SetParent(tg.transform, false); mk.transform.localPosition = new Vector3(0, 11f, 0);
            mk.transform.localScale = Vector3.one * 3f; mk.transform.localRotation = Quaternion.Euler(45, 45, 0);
            mk.GetComponent<Renderer>().sharedMaterial = Mat(new Color(1f, 0.1f, 0.05f)); mk.AddComponent<Spinner>();

            // The radar only reports an AREA; the suspect is somewhere inside it, mixed with ordinary traffic.
            Vector3 alertCtr = tg.transform.position + MissionMath.Polar((float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 0.4f * T.alertRadius);

            // ---- Civilian traffic ----
            // The traffic pool includes the same vessel types a suspect can be (dhows, fishing boats), so the suspect
            // cannot be picked out by its shape. The first three civilians are exact look-alikes of the suspect.
            string largeCivilianModel = ModelFactory.Exists("iranian_civilian_ship_large") ? "iranian_civilian_ship_large" : "civilian_large";
            string[] cModels = { "civilian_small", "civilian_medium", largeCivilianModel, "dhow", "fishing_boat" };
            float[] cRadius = { 4.5f, 8f, 17f, 9f, 5f };
            Vector3[] cSize = { new Vector3(2.5f, 2.2f, 9f), new Vector3(5.4f, 5f, 18f), new Vector3(9.7f, 12f, 42f), new Vector3(6f, 5f, 22f), new Vector3(2.8f, 3f, 10f) };
            float[] cSpeedMin = { 9f, 6f, 4.5f, 5f, 5f }, cSpeedMax = { 13f, 10f, 7.5f, 9f, 8f };
            var civs = new List<CivilianBoat>();
            var occupiedShipPositions = new List<Vector3> { Vector3.zero, tg.transform.position };
            float minimumShipGap = 120f * S;
            int nCiv = Mathf.RoundToInt(input.civilianTrafficCount * S);
            for (int i = 0; i < nCiv; i++)
            {
                bool lookAlike = i < 3;
                int k = i % 5; if (rng.NextDouble() < 0.3) k = rng.Next(5);
                Vector3 pos = Vector3.zero;
                for (int attempt = 0; attempt < 80; attempt++)
                {
                    pos = i < 3   // the first three civilians are inside the reported area so there is something to check
                        ? alertCtr + MissionMath.Polar((float)rng.NextDouble() * 360f, (0.2f + 0.8f * (float)rng.NextDouble()) * T.alertRadius)
                        : MissionMath.Polar(theta + ((float)rng.NextDouble() * 2f - 1f) * spread, (150f + (float)rng.NextDouble() * 950f) * S);
                    bool separated = IsSafeWaterSpawn(pos, islandLand, cRadius[k] + 12f) &&
                                     MissionMath.Flat(pos, tg.transform.position) >= minimumShipGap && MissionMath.Flat(pos, Vector3.zero) >= minimumShipGap;
                    for (int j = 2; separated && j < occupiedShipPositions.Count; j++)
                        if (MissionMath.Flat(pos, occupiedShipPositions[j]) < minimumShipGap) separated = false;
                    if (separated) break;
                }
                var cg = ModelFactory.Create("Civilian_" + i, lookAlike ? def.modelId : cModels[k], lookAlike ? new Vector3(def.size[0], def.size[1], def.size[2]) : cSize[k], lookAlike ? tc : new Color(0.55f, 0.55f, 0.6f), true);
                cg.transform.position = pos; cg.transform.rotation = Quaternion.Euler(0, (float)rng.NextDouble() * 360f, 0);
                var cb = cg.AddComponent<CivilianBoat>();
                cb.speed = lookAlike ? def.maxSpeed * (0.28f + 0.1f * (float)rng.NextDouble()) : cSpeedMin[k] + (float)rng.NextDouble() * (cSpeedMax[k] - cSpeedMin[k]);
                cb.arena = T.arenaRadius; cb.radius = lookAlike ? def.radius : cRadius[k]; cb.rig = cg.GetComponent<ModelRig>();
                occupiedShipPositions.Add(pos);
                civs.Add(cb);
            }

            // Navigation lights exist only at night.
            if (patrol.rig != null) patrol.rig.SetNight(night);
            if (target.rig != null) target.rig.SetNight(night);
            foreach (var cv in civs) if (cv.rig != null) cv.rig.SetNight(night);

            var audio = gameObject.AddComponent<MissionAudio>();
            audio.Begin(patrol, target, civs, input.weather.waveHeight);
            var ctrl = gameObject.AddComponent<MissionController>();
            ctrl.Begin(input, T, patrol, target, civs, forbidden, forbR, spot, zones, alertCtr, T.alertRadius, missileVisuals, missileLaunchers, chase, islandLand);
        }

        static Transform[] FindModelParts(Transform root, string first, string second)
        {
            Transform a = null, b = null;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == first) a = t;
                else if (t.name == second) b = t;
            }
            if (a == null && b == null) return new Transform[0];
            if (a == null) return new[] { b };
            if (b == null) return new[] { a };
            return new[] { a, b };
        }

        static void AddMissileLaunchers(Transform parent, out Transform[] launchers, out Transform[] loadedMissiles)
        {
            Material launcherMat = Mat(new Color(0.16f, 0.19f, 0.22f));
            Material missileMat = Mat(new Color(0.72f, 0.74f, 0.7f));
            launchers = new Transform[2];
            loadedMissiles = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                float x = i == 0 ? -0.9f : 0.9f;
                var rail = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Destroy(rail.GetComponent<Collider>()); rail.name = "KowsarLauncher";
                rail.transform.SetParent(parent, false); rail.transform.localPosition = new Vector3(x, 1.45f, -0.4f);
                rail.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); rail.transform.localScale = new Vector3(0.22f, 0.9f, 0.22f);
                rail.GetComponent<Renderer>().sharedMaterial = launcherMat;
                launchers[i] = rail.transform;
                var missile = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                Destroy(missile.GetComponent<Collider>()); missile.name = "KowsarMissile";
                missile.transform.SetParent(rail.transform, false); missile.transform.localPosition = new Vector3(0f, 0f, 0.05f);
                missile.transform.localScale = new Vector3(0.48f, 0.9f, 0.48f);
                missile.GetComponent<Renderer>().sharedMaterial = missileMat;
                loadedMissiles[i] = missile.transform;
            }
        }

    }
}
