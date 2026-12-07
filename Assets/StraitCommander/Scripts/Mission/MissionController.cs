using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using StraitCommander.Bus;
using StraitCommander.Command;
using StraitCommander.Mission.Core;

namespace StraitCommander.Mission
{
    /// <summary>Runs one intercept mission. Talks to the outside only via MissionInput / MissionCompleted.</summary>
    public class MissionController : MonoBehaviour
    {
        MissionInput input; MissionTuning T;
        PatrolBoat patrol; TargetBoat target; List<CivilianBoat> civilians; Light searchlight;
        ChaseCamera chaseCamera;
        Vector3 forbiddenCenter; float forbiddenRadius;
        readonly PressureMeter pressure = new PressureMeter();

        float elapsed, hold, evidenceTimer, warnCd, incidentCd, hitCd, missileCd, damage, msgTime, speedometerKmh;
        int evidence, incidents, forbiddenEntries, missilesRemaining = 2, missilesFired;
        bool insideForbidden, searchOn, finished, isNight;
        string message = "", messageTitle = "";
        MissionResult result;

        GUIStyle label, center, big, speedValueStyle, msgStyle, msgTitleStyle;
        readonly Dictionary<GUIStyle, GUIStyle> localizedStyles = new Dictionary<GUIStyle, GUIStyle>();
        LineRenderer ring;
        GameObject markerObj;                                   // red 3D diamond above the suspect (hidden until identified)
        Transform[] missileVisuals;
        Transform[] missileLaunchers;

        // --- identification phase ---
        class Contact { public Transform t; public bool isTarget, cleared; public float progress; }
        readonly List<Contact> contacts = new List<Contact>();
        bool revealed; Contact scanning; string scanHint; int clearedCount;
        Vector3 alertCenter; float alertRadius;
        List<Vector3> zones = new List<Vector3>();
        List<Bounds> islandLand = new List<Bounds>();
        int radarZoom = 1;
        static readonly float[] RadarRanges = { 1200f, 3000f, 7000f };
        Texture2D radarTerrain;
        Vector3 radarTerrainPosition;
        float radarTerrainHeading;
        int radarTerrainZoom = -1;
        const int RadarTerrainResolution = 128;
        readonly Color[] radarTerrainPixels = new Color[RadarTerrainResolution * RadarTerrainResolution];

        public void Begin(MissionInput inp, MissionTuning tuning, PatrolBoat p, TargetBoat t,
                          List<CivilianBoat> civs, Vector3 forbidden, float forbiddenR, Light spot, List<Vector3> escapeZones = null, Vector3 alertCtr = default(Vector3), float alertRad = 0f, Transform[] loadedMissiles = null, Transform[] launchers = null, ChaseCamera cameraRig = null, List<Bounds> landAreas = null)
        {
            input = inp; T = tuning; patrol = p; target = t; civilians = civs; searchlight = spot;
            chaseCamera = cameraRig;
            missileVisuals = loadedMissiles ?? new Transform[0];
            missileLaunchers = launchers ?? new Transform[0];
            forbiddenCenter = forbidden; forbiddenRadius = forbiddenR;
            zones = escapeZones ?? new List<Vector3>();
            islandLand = landAreas ?? new List<Bounds>();
            alertCenter = alertCtr; alertRadius = alertRad;
            isNight = MissionMath.IsNight(inp.timeOfDay);
            pressure.WarningRange = T.warningRange; pressure.WarningPressure = T.warningPressure;
            pressure.CutOffPerSec = T.cutOffPressurePerSec; pressure.DecayPerSec = T.decayPerSec;
            pressure.ProximityPerSec = T.proximityPerSec; pressure.SearchlightPerSec = T.searchlightPerSec;
            pressure.Gain = 1f / Mathf.Max(0.2f, target.nerve);
            pressure.Reset(0f);
            if (searchlight != null) searchlight.enabled = false;
            MakeRing();
            if (ring != null) ring.enabled = false;                    // no marker until the vessel is identified
            var mk = target.transform.Find("SuspectMarker"); markerObj = mk != null ? mk.gameObject : null;
            if (markerObj != null) markerObj.SetActive(false);
            target.Brain.Aware = false;                                // it has not noticed the patrol yet
            contacts.Clear();
            contacts.Add(new Contact { t = target.transform, isTarget = true });
            foreach (var cb in civilians) contacts.Add(new Contact { t = cb.transform });
            EventBus.Publish(new MissionStarted { input = input });
            Msg(WorldBounds.HasCoast
                ? "Move into open water, then search the yellow area. Approach each vessel slowly to identify it."
                : "Search the yellow area. Approach each vessel slowly to identify it.", 7f);
            messageTitle = "MISSION BRIEFING";
            if (!T.requireIdentification) Reveal();
        }

        void Msg(string m, float seconds = 3f) { message = m; messageTitle = ""; msgTime = seconds; }

        void Update()
        {
            if (T == null) return;
            if (finished)
            {
                if (MissionLaunchContext.InCampaignMission) return;
                if (Input.GetKeyDown(KeyCode.C)) EnterCommandPhase();
                else if (PlayerInputReader.RestartPressed()) SceneManager.LoadScene(SceneManager.GetActiveScene().name);
                return;
            }

            float dt = Time.deltaTime;
            elapsed += dt; msgTime -= dt;
            speedometerKmh = Mathf.Lerp(speedometerKmh, Mathf.Abs(patrol.Speed) * 3.6f, 1f - Mathf.Exp(-8f * dt));
            warnCd = Mathf.Max(0, warnCd - dt); incidentCd = Mathf.Max(0, incidentCd - dt); hitCd = Mathf.Max(0, hitCd - dt); missileCd = Mathf.Max(0, missileCd - dt);

            Vector3 pp = patrol.transform.position, tp = target.transform.position;
            float dist = MissionMath.Flat(pp, tp);

            if (PlayerInputReader.AbortPressed()) { Finish(MissionOutcome.Aborted); return; }
            if (PlayerInputReader.RadarZoomPressed()) radarZoom = (radarZoom + 1) % RadarRanges.Length;
            if (PlayerInputReader.SearchlightPressed())
            {
                if (!isNight) Msg("The searchlight is only available at night.", 2.5f);
                else { searchOn = !searchOn; if (searchlight) searchlight.enabled = searchOn; }
            }
            if (PlayerInputReader.WarningPressed()) DoWarning(dist);
            if (PlayerInputReader.MissilePressed()) FireMissile();

            Vector3 toT = tp - pp; toT.y = 0;
            Vector3 fwd = patrol.transform.forward; fwd.y = 0;
            float angle = Vector3.Angle(fwd, toT);

            if (!revealed) UpdateIdentification(dt, pp);
            bool cutOff = revealed && DetectCutOff(pp, dist);
            bool lit = revealed && isNight && searchOn && dist < T.searchlightRange && angle < 25f;
            if (cutOff && msgTime <= 0) Msg("Cut-off maneuver!");

            if (revealed)
            {
                if (ring != null)
                {
                    Color rc = dist <= T.warningRange ? new Color(1f, 0.9f, 0.1f, 0.95f) : new Color(1f, 0.25f, 0.1f, 0.5f);
                    ring.startColor = rc; ring.endColor = rc;
                }
                pressure.Tick(dt, dist, cutOff, lit);
            }
            target.Tick(dt, pressure.Value, pp);

            // TargetBoat moves in Tick; use its new position for this frame's contact check.
            tp = target.transform.position;
            dist = MissionMath.Flat(pp, tp);
            CheckCollisions(pp, tp, dist);
            CheckForbiddenAndArena(pp);
            float worldHitSpeed = patrol.ConsumeWorldCollisionSpeed();
            if (worldHitSpeed > 8f && hitCd <= 0f)
            {
                damage += 0.04f;
                hitCd = 1.5f;
                Msg("Contact with the harbor structure!");
            }
            patrol.speedMul = 1f - 0.4f * Mathf.Clamp01(damage);

            // Evidence capture: keep a real target in view
            if (revealed && !target.IsDecoy && target.Brain.State != TargetState.Escaped && dist < T.evidenceRange && angle < 50f)
            {
                evidenceTimer += dt;
                if (evidenceTimer >= T.evidenceInterval) { evidenceTimer = 0; evidence++; Msg("Evidence logged (" + evidence + ")"); }
            }
            else evidenceTimer = Mathf.Max(0, evidenceTimer - dt);

            // End conditions
            if (target.Brain.State == TargetState.Surrender)
            {
                hold = dist <= T.warningRange ? hold + dt : 0f;
                if (hold >= T.controlTime) { Finish(MissionOutcome.Stopped); return; }
            }
            if (target.Brain.State == TargetState.Escaped) { Finish(MissionOutcome.Escaped); return; }
            if (elapsed >= T.timeLimit) { Finish(MissionOutcome.Timeout); return; }
            if (damage >= 1f) { Msg("Vessel disabled!"); Finish(MissionOutcome.Aborted); }
        }

        // Hold position next to a vessel (close and slow) to identify it. Ordinary traffic is cleared; the reported vessel is confirmed.
        void UpdateIdentification(float dt, Vector3 pp)
        {
            Contact best = null; float bd = T.identifyRange;
            foreach (var c in contacts)
            {
                if (c.cleared) continue;
                float d = MissionMath.Flat(pp, c.t.position);
                if (d < bd) { bd = d; best = c; }
            }
            scanning = null; scanHint = null;
            float decay = 0.5f * dt / Mathf.Max(0.1f, T.identifyTime);
            foreach (var c in contacts) if (c != best) c.progress = Mathf.Max(0f, c.progress - decay);
            if (best == null) return;
            if (Mathf.Abs(patrol.Speed) <= T.identifyMaxSpeed)
            {
                scanning = best;
                best.progress += dt / Mathf.Max(0.1f, T.identifyTime);
                if (best.progress >= 1f) { Resolve(best); scanning = null; }
            }
            else scanHint = "Slow down below " + (T.identifyMaxSpeed * 3.6f).ToString("0") + " km/h to identify this vessel.";
        }

        void Resolve(Contact c)
        {
            c.progress = 1f;
            if (c.isTarget) Reveal();
            else { c.cleared = true; clearedCount++; Msg("Vessel identified: ordinary traffic, nothing suspicious.", 3f); }
        }

        void Reveal()
        {
            revealed = true; target.Brain.Aware = true;
            if (ring != null) ring.enabled = true;
            if (markerObj != null) markerObj.SetActive(true);
            EventBus.Publish(new SuspectConfirmed());
            Msg(target.IsDecoy ? "This vessel shows suspicious indicators and is moving off. Follow it."
                               : "SUSPICIOUS VESSEL CONFIRMED! It has spotted you and is fleeing. Stop it!", 6f);
        }

        void MakeRing()
        {
            var sh = Shader.Find("Sprites/Default"); if (sh == null) return;
            var g = new GameObject("RangeRing"); g.transform.SetParent(target.transform, false);
            g.transform.localPosition = new Vector3(0, WaveField.MaxHeight + 0.4f, 0); g.transform.localRotation = Quaternion.Euler(90, 0, 0);
            ring = g.AddComponent<LineRenderer>();
            ring.useWorldSpace = false; ring.loop = true; ring.alignment = LineAlignment.TransformZ; ring.widthMultiplier = 1.6f;
            int n = 72; ring.positionCount = n;
            for (int i = 0; i < n; i++) { float a = i * Mathf.PI * 2f / n; ring.SetPosition(i, new Vector3(Mathf.Cos(a) * T.warningRange, Mathf.Sin(a) * T.warningRange, 0)); }
            ring.sharedMaterial = new Material(sh);
            ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void DoWarning(float dist)
        {
            if (!revealed) { Msg("Identify a vessel first: get within " + T.identifyRange.ToString("0") + " m, slow down and hold position.", 4f); return; }
            if (warnCd > 0) { Msg("Loudhailer recharging"); return; }
            if (dist > T.warningRange) { Msg("Suspect is " + dist.ToString("0") + " m away. Loudhailer range is " + T.warningRange.ToString("0") + " m (yellow ring).", 4f); return; }
            pressure.AddWarning(); warnCd = T.warningCooldown; Msg("Warning issued");
            EventBus.Publish(new LoudhailerFired());
        }

        void FireMissile()
        {
            if (!revealed) { Msg("Identify the reported vessel before launching."); return; }
            if (missilesRemaining <= 0) { Msg("Kowsar missiles depleted."); return; }
            if (missileCd > 0f) { Msg("Launcher reloading."); return; }
            if (target.Brain.State == TargetState.Surrender || target.Brain.State == TargetState.Escaped) { Msg("Target is no longer a valid lock."); return; }
            float range = MissionMath.Flat(patrol.transform.position, target.transform.position);
            if (range > 2200f) { Msg("Target is outside missile range (2,200 m)."); return; }

            var projectile = new GameObject("KowsarMissile");
            if (missileLaunchers.Length > 0 && missileLaunchers[missilesFired % missileLaunchers.Length] != null)
            {
                Transform launcher = missileLaunchers[missilesFired % missileLaunchers.Length];
                Bounds bounds = new Bounds(launcher.position, Vector3.zero);
                var renderers = launcher.GetComponentsInChildren<Renderer>();
                if (renderers.Length > 0) { bounds = renderers[0].bounds; for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds); }
                Vector3 forward = patrol.transform.forward;
                float forwardRadius = Mathf.Abs(forward.x) * bounds.extents.x + Mathf.Abs(forward.y) * bounds.extents.y + Mathf.Abs(forward.z) * bounds.extents.z;
                projectile.transform.position = bounds.center + forward * (forwardRadius + 1.2f) + Vector3.up * 0.4f;
            }
            else projectile.transform.position = patrol.transform.TransformPoint(new Vector3((missilesFired % 2 == 0 ? -1f : 1f) * 1.05f, 2.6f, 3.5f));
            float passSide = (missilesFired % 2 == 0) ? -1f : 1f;
            projectile.AddComponent<GuidedMissile>().Launch(target, OnMissileNearMiss, passSide);
            if (chaseCamera != null) chaseCamera.TryMissileShot(projectile.transform);
            if (missilesFired < missileVisuals.Length && missileVisuals[missilesFired] != null)
                missileVisuals[missilesFired].gameObject.SetActive(false);
            missilesRemaining--; missilesFired++; missileCd = 1.2f;
            Msg("Kowsar away — tracking target!");
        }

        void OnMissileNearMiss(TargetBoat hit)
        {
            if (hit == null || hit != target) return;
            pressure.AddImpact(35f);
            target.Brain.Startled(4f);
            if (target.IsDecoy)
            {
                incidents++;
                Msg("Missile burst beside the decoy. Civilian engagement penalty!");
            }
            else Msg("Missile burst beside the suspect. The close pass sent it into a panic!");
        }

        bool DetectCutOff(Vector3 pp, float dist)
        {
            var s = target.Brain.State;
            if (s == TargetState.Surrender || s == TargetState.Escaped) return false;
            Vector3 local = target.transform.InverseTransformPoint(pp);
            return local.z > target.radius + 6f && local.z < 60f + target.radius && Mathf.Abs(local.x) < 20f && patrol.Speed > 6f
                   && dist > (patrol.radius + target.radius) * 1.2f
                   && Mathf.Abs(Vector3.Dot(patrol.transform.forward, target.transform.forward)) < 0.9f;
        }

        void CheckCollisions(Vector3 pp, Vector3 tp, float dist)
        {
            float tr = patrol.radius + target.radius;
            if (dist < tr)
            {
                Push(pp, tp, tr - dist);
                patrol.Bump();
                if (hitCd <= 0) { damage += T.targetCollisionDamage; hitCd = 1.5f; Msg("Collision with target!"); }
            }
            foreach (var c in civilians)
            {
                Vector3 cp = c.transform.position;
                float d = MissionMath.Flat(pp, cp);
                float cr = patrol.radius + c.radius;
                if (d < cr)
                {
                    Push(pp, cp, cr - d);
                    patrol.Bump();
                    if (incidentCd <= 0) { damage += T.civilianCollisionDamage; incidents++; incidentCd = 2.5f; Msg("Collision with civilian vessel!"); }
                }
                else if (d - c.radius < T.civilianSafeDistance && patrol.Speed > 12f && incidentCd <= 0)
                {
                    incidents++; incidentCd = 4f; Msg("Unsafe pass near civilian vessel");
                }
            }
        }

        void Push(Vector3 from, Vector3 other, float amount)
        {
            Vector3 away = from - other; away.y = 0;
            if (away.sqrMagnitude < 0.01f) away = -patrol.transform.forward;
            patrol.Nudge(away.normalized * amount);
        }

        void CheckForbiddenAndArena(Vector3 pp)
        {
            bool inside = MissionMath.Flat(pp, forbiddenCenter) < forbiddenRadius;
            if (inside && !insideForbidden) { forbiddenEntries++; Msg("Entered forbidden waters! Reputation penalty."); }
            insideForbidden = inside;
            if (pp.magnitude > T.arenaRadius)
            {
                patrol.Nudge(-pp.normalized * (pp.magnitude - T.arenaRadius));
                Msg("Leaving patrol area");
            }
        }

        void Finish(MissionOutcome o)
        {
            finished = true; patrol.InputEnabled = false;
            result = new MissionResult
            {
                outcome = o, durationSec = elapsed, shipDamage01 = Mathf.Clamp01(damage),
                civilianIncidents = incidents, evidenceItems = evidence, finalPressure = pressure.Value,
                stoppedDecoy = o == MissionOutcome.Stopped && target.IsDecoy, forbiddenEntries = forbiddenEntries
            };
            EventBus.Publish(new MissionCompleted { result = result });
        }

        void EnterCommandPhase()
        {
            if (MissionLaunchContext.InCampaignMission) return;
            if (!finished || GetComponent<StrategicMap>() != null) return;
            Time.timeScale = 0f; // Freeze the 3D mission while the 2D simulation uses unscaled time.
            var command = gameObject.AddComponent<StrategicMap>();
            command.seed = input.seed;
            command.SetMissionSummary("Last patrol: " + result.outcome + "  |  evidence " + result.evidenceItems + "  |  damage " + (result.shipDamage01 * 100f).ToString("0") + "%");
            enabled = false;
        }

        // ================= HUD (English, resolution independent) =================
        Texture2D disc, ringTex; GUIStyle small, smallC, right, bigL;
        static readonly Color Good = new Color(0.45f, 0.95f, 0.55f), Warn = new Color(1f, 0.72f, 0.25f), Bad = new Color(1f, 0.38f, 0.33f);
        static readonly Color Accent = new Color(0.35f, 0.85f, 1f), PanelBg = new Color(0.035f, 0.06f, 0.1f, 0.84f), Dim = new Color(1f, 1f, 1f, 0.55f);

        static Texture2D MakeDisc(int n)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = x - (n - 1) / 2f, dy = y - (n - 1) / 2f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy) / (n / 2f);
                    t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01((1f - r) * (n / 2f))));
                }
            t.Apply(); return t;
        }

        static Texture2D MakeRingTex(int n, float thickness)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = x - (n - 1) / 2f, dy = y - (n - 1) / 2f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy) / (n / 2f);
                    float a = Mathf.Clamp01((1f - r) * (n / 2f)) * Mathf.Clamp01((r - (1f - thickness)) * (n / 2f));
                    t.SetPixel(x, y, new Color(1, 1, 1, a));
                }
            t.Apply(); return t;
        }

        void EnsureStyles()
        {
            if (label != null) return;
            label = new GUIStyle(GUI.skin.label) { font = StraitCommander.Command.PersianUi.UiFont(true), fontSize = 20, fontStyle = FontStyle.Normal, wordWrap = false };
            label.padding = new RectOffset(2, 2, 0, 0);
            label.alignment = TextAnchor.MiddleLeft;
            label.normal.textColor = Color.white;
            center = new GUIStyle(label) { alignment = TextAnchor.MiddleCenter };
            right = new GUIStyle(label) { alignment = TextAnchor.MiddleRight };
            small = new GUIStyle(label) { font = StraitCommander.Command.PersianUi.UiFont(), fontSize = 16, fontStyle = FontStyle.Normal };
            smallC = new GUIStyle(small) { alignment = TextAnchor.MiddleCenter };
            big = new GUIStyle(label) { fontSize = 36, alignment = TextAnchor.MiddleCenter };
            speedValueStyle = new GUIStyle(big) { fontSize = 30, clipping = TextClipping.Clip, wordWrap = false };
            bigL = new GUIStyle(label) { fontSize = 36, alignment = TextAnchor.MiddleLeft };
            msgStyle = new GUIStyle(center) { font = StraitCommander.Command.PersianUi.UiFont(), fontSize = 21, wordWrap = true };
            msgTitleStyle = new GUIStyle(center) { fontSize = 18, wordWrap = false };
            disc = MakeDisc(64); ringTex = MakeRingTex(160, 0.02f);
        }

        void OnDestroy()
        {
            if (radarTerrain != null) Destroy(radarTerrain);
        }

        // ---- drawing helpers ----
        void RRect(Rect r, Color fill, float radius)
        {
            radius = Mathf.Min(radius, Mathf.Min(r.width, r.height) * 0.5f);
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, fill, 0f, radius);
        }
        void RBorder(Rect r, Color c, float radius, float width)
        {
            radius = Mathf.Min(radius, Mathf.Min(r.width, r.height) * 0.5f);
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, c, width, radius);
        }
        void Panel(Rect r, float a = 1f)
        {
            Color bg = PanelBg; bg.a *= a;
            RRect(r, bg, 10f); RBorder(r, new Color(0.35f, 0.8f, 1f, 0.28f * a), 10f, 1.5f);
        }
        void Rule(float x, float y, float width, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(new Rect(x, y, width, 1f), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }
        void Txt(Rect r, string s, GUIStyle st, Color? col = null)
        {
            s = PersianUi.Translate(s);
            GUIStyle drawStyle = st;
            if (PersianUi.ContainsPersian(s))
            {
                if (!localizedStyles.TryGetValue(st, out drawStyle))
                {
                    drawStyle = new GUIStyle(st);
                    if (drawStyle.alignment == TextAnchor.UpperLeft) drawStyle.alignment = TextAnchor.UpperRight;
                    else if (drawStyle.alignment == TextAnchor.MiddleLeft) drawStyle.alignment = TextAnchor.MiddleRight;
                    else if (drawStyle.alignment == TextAnchor.LowerLeft) drawStyle.alignment = TextAnchor.LowerRight;
                    localizedStyles.Add(st, drawStyle);
                }
            }
            Color keep = st.normal.textColor; Color c = col ?? Color.white;
            drawStyle.fontSize = st.fontSize;
            drawStyle.wordWrap = st.wordWrap || r.height >= st.fontSize * 2.1f;
            if (PersianUi.ContainsPersian(s) && !drawStyle.wordWrap && r.width > 0f)
            {
                float measured = drawStyle.CalcSize(new GUIContent(s)).x;
                if (measured > r.width)
                {
                    int minSize = Mathf.Max(10, st.fontSize - 7);
                    while (drawStyle.fontSize > minSize && drawStyle.CalcSize(new GUIContent(s)).x > r.width)
                        drawStyle.fontSize--;
                }
            }
            drawStyle.normal.textColor = new Color(0, 0, 0, 0.85f * c.a); GUI.Label(new Rect(r.x + 1.5f, r.y + 1.5f, r.width, r.height), s, drawStyle);
            drawStyle.normal.textColor = c; GUI.Label(r, s, drawStyle);
            drawStyle.normal.textColor = keep;
        }
        void Chip(Rect r, string text, Color col)
        {
            RRect(r, new Color(0.03f, 0.05f, 0.08f, 0.8f), r.height * 0.5f);
            RBorder(r, new Color(col.r, col.g, col.b, 0.5f), r.height * 0.5f, 1.2f);
            Txt(r, text, smallC, col);
        }
        void Pill(Rect r, string text, Color col, float fill)
        {
            RRect(r, new Color(0.03f, 0.05f, 0.08f, 0.8f), r.height * 0.5f);
            if (fill > 0.02f) RRect(new Rect(r.x, r.y, Mathf.Max(r.height, r.width * Mathf.Clamp01(fill)), r.height), new Color(col.r, col.g, col.b, 0.35f), r.height * 0.5f);
            RBorder(r, new Color(col.r, col.g, col.b, 0.8f), r.height * 0.5f, 1.4f);
            Txt(r, text, smallC, col);
        }
        void Bar(Rect r, float frac, Color fill)
        {
            RRect(new Rect(r.x - 1, r.y - 1, r.width + 2, r.height + 2), new Color(0, 0, 0, 0.5f), r.height * 0.5f + 1f);
            RRect(r, new Color(1, 1, 1, 0.12f), r.height * 0.5f);
            float w = r.width * Mathf.Clamp01(frac);
            if (w > 1f) RRect(new Rect(r.x, r.y, Mathf.Max(w, r.height), r.height), fill, r.height * 0.5f);
        }
        void DrawDisc(Vector2 p, float r, Color c) { GUI.color = c; GUI.DrawTexture(new Rect(p.x - r, p.y - r, r * 2f, r * 2f), disc); GUI.color = Color.white; }
        void DrawRingAt(Vector2 p, float r, Color c) { GUI.color = c; GUI.DrawTexture(new Rect(p.x - r, p.y - r, r * 2f, r * 2f), ringTex); GUI.color = Color.white; }
        static string Mmss(float s) { return ((int)(s / 60f)) + ":" + ((int)(s % 60f)).ToString("00"); }

        static string StateName(TargetState s)
        {
            switch (s)
            {
                case TargetState.Cruising: return "Cruising";
                case TargetState.Alerted: return "Alerted";
                case TargetState.Evasive: return "Evading";
                case TargetState.Panic: return "Panicking";
                case TargetState.Surrender: return "Surrendered";
                case TargetState.Escaped: return "Escaped";
            }
            return s.ToString();
        }

        void OnGUI()
        {
            if (T == null || target == null) return;
            EnsureStyles();
            float scale = Mathf.Max(0.5f, Screen.height / 720f);
            var old = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            float vw = Screen.width / scale, vh = 720f;

            DrawHeading(); DrawStatus(vw); DrawStats(vw); DrawInstruments(vh); DrawRadar(vw, vh);
            if (!finished)
            {
                if (revealed) DrawTargetMarker(vw, vh, scale);
                else { DrawContactMarkers(vw, vh, scale); DrawScanUI(vw, vh); }
            }
            if (msgTime > 0) DrawToast(vw);
            DrawKeys(vw, vh);
            if (finished) DrawResult(vw, vh);
            GUI.matrix = old;
        }

        void DrawHeading()
        {
            float hdg = Mathf.Repeat(patrol.transform.eulerAngles.y, 360f);
            string[] dirs = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
            Chip(new Rect(12, 12, 158, 30), "HDG " + hdg.ToString("000") + "\u00b0  " + dirs[Mathf.RoundToInt(hdg / 45f) % 8], Accent);
        }

        void DrawToast(float vw)
        {
            float a = Mathf.Clamp01(msgTime / 0.5f);
            float w = Mathf.Min(vw - 32f, 720f);
            float titleHeight = string.IsNullOrEmpty(messageTitle) ? 0f : 30f;
            float bodyHeight = Mathf.Min(56f, msgStyle.CalcHeight(new GUIContent(message), w - 48f));
            float h = titleHeight + bodyHeight + (titleHeight > 0f ? 34f : 22f);
            float x = (vw - w) / 2f, y = 118f;
            Panel(new Rect(x, y, w, h), a);
            if (titleHeight > 0f)
            {
                Txt(new Rect(x + 24f, y + 7f, w - 48f, titleHeight), messageTitle, msgTitleStyle, new Color(0.35f, 0.85f, 1f, a));
                Rule(x + 24f, y + 38f, w - 48f, new Color(0.35f, 0.8f, 1f, 0.32f * a));
            }
            Txt(new Rect(x + 24f, y + 12f + titleHeight, w - 48f, bodyHeight + 8f), message, msgStyle, new Color(1f, 0.96f, 0.78f, a));
        }

        void DrawKeys(float vw, float vh)
        {
            float w = Mathf.Min(vw - 24f, 1120f), x = (vw - w) / 2f, y = vh - 50f;
            Panel(new Rect(x, y, w, 42), 0.9f);
            Txt(new Rect(x + 12f, y + 1f, w - 24f, 19f), "W/S Throttle  ·  A/D Rudder  ·  Space Brake", smallC, Dim);
            Txt(new Rect(x + 12f, y + 21f, w - 24f, 19f), "F Loudhailer  ·  V Missile  ·  L Searchlight  ·  X Radar  ·  M Mute  ·  Esc Abort", smallC, Dim);
        }

        void DrawStatus(float vw)
        {
            float w = 610, x = (vw - w) / 2f, y = 10;
            if (!revealed)
            {
                Panel(new Rect(x, y, w, 90));
                Txt(new Rect(x + 16, y + 6, w - 32, 28), "SEARCH  -  identify the reported vessel", label, Accent);
                string line = "Checked: " + clearedCount;
                if (alertRadius > 0f)
                {
                    Vector3 pp = patrol.transform.position;
                    float ad = MissionMath.Flat(pp, alertCenter);
                    float rel = Mathf.DeltaAngle(patrol.transform.eulerAngles.y, MissionMath.Bearing(pp, alertCenter));
                    string side = Mathf.Abs(rel) > 150f ? "behind you" : (Mathf.Abs(rel) < 15f ? "ahead" : Mathf.Abs(rel).ToString("0") + "\u00b0 " + (rel > 0 ? "right" : "left"));
                    line = "Reported area: " + ad.ToString("0") + " m, " + side + "      Checked: " + clearedCount;
                }
                Txt(new Rect(x + 16, y + 38, w - 32, 22), line, small);
                Txt(new Rect(x + 16, y + 60, w - 32, 22), "Get within " + T.identifyRange.ToString("0") + " m, slow below " + (T.identifyMaxSpeed * 3.6f).ToString("0") + " km/h and hold position.", small, Dim);
                return;
            }
            Panel(new Rect(x, y, w, 92));
            var st = target.Brain.State;
            Color sc = st == TargetState.Surrender ? Good : (st == TargetState.Escaped ? Bad : (st == TargetState.Panic ? Warn : Accent));
            RRect(new Rect(x + 16, y + 15, 7, 7), sc, 4f);
            Txt(new Rect(x + 30, y + 5, 330, 28), "TEST TARGET  ·  " + StateName(st), label, Color.white);
            Txt(new Rect(x + w - 198, y + 5, 180, 28), "PRESSURE  " + pressure.Value.ToString("0"), right, sc);
            Rule(x + 16, y + 36, w - 32, new Color(0.7f, 0.88f, 1f, 0.18f));
            Rect br = new Rect(x + 16, y + 45, w - 32, 15);
            Bar(br, pressure.Value / 100f, Color.Lerp(new Color(0.3f, 0.85f, 0.5f), new Color(0.98f, 0.25f, 0.2f), pressure.Value / 100f));
            GUI.color = new Color(1, 1, 1, 0.9f);
            GUI.DrawTexture(new Rect(br.x + br.width * 0.2f - 1, br.y - 4, 2, br.height + 8), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(br.x + br.width * T.surrenderThreshold / 100f - 1, br.y - 4, 2, br.height + 8), Texture2D.whiteTexture);
            GUI.color = Color.white;
            Txt(new Rect(br.x + 2, y + 64, 180, 20), "ESCAPE RISK  ·  20", small, Dim);
            Txt(new Rect(br.x + br.width - 190, y + 64, 190, 20), "SURRENDER  ·  " + T.surrenderThreshold.ToString("0"), small, Dim);
        }

        void StatRow(float x, float y, float w, string name, string val, Color col)
        {
            // PersianUi switches translated strings to right alignment. Keep labels and values
            // in separate columns so both right-aligned strings cannot occupy the same edge.
            float labelWidth = Mathf.Min(116f, w * 0.58f);
            float gap = 8f;
            float valueWidth = Mathf.Max(52f, w - labelWidth - gap);
            Txt(new Rect(x, y, labelWidth, 24), name, small, Dim);
            Txt(new Rect(x + labelWidth + gap, y - 1f, valueWidth, 26), val, right, col);
        }

        void DrawStats(float vw)
        {
            float w = 258, x = vw - w - 12, y = 10;
            Panel(new Rect(x, y, w, 174));
            Txt(new Rect(x + 14, y + 3, w - 28, 22), "MISSION DATA", small, Accent);
            Rule(x + 14, y + 27, w - 28, new Color(0.7f, 0.88f, 1f, 0.2f));
            float left = Mathf.Max(0, T.timeLimit - elapsed);
            float rowX = x + 14f, rowW = w - 28f;
            StatRow(rowX, y + 32, rowW, "TIME", Mmss(left), left < 30f ? Bad : Color.white);
            Rule(rowX, y + 57, rowW, new Color(1f, 1f, 1f, 0.08f));
            StatRow(rowX, y + 59, rowW, "EVIDENCE", evidence.ToString(), Color.white);
            Rule(rowX, y + 84, rowW, new Color(1f, 1f, 1f, 0.08f));
            StatRow(rowX, y + 86, rowW, "DAMAGE", (damage * 100f).ToString("0") + "%", damage > 0.5f ? Bad : (damage > 0.2f ? Warn : Color.white));
            Rule(rowX, y + 111, rowW, new Color(1f, 1f, 1f, 0.08f));
            StatRow(rowX, y + 113, rowW, "INCIDENTS", incidents.ToString(), incidents > 0 ? Bad : Color.white);
            Rule(rowX, y + 138, rowW, new Color(1f, 1f, 1f, 0.08f));
            StatRow(rowX, y + 140, rowW, "KOWSAR", missilesRemaining + " / 2", missilesRemaining == 0 ? Bad : Good);
        }

        void DrawGauge(Vector2 c, float R, float value, float max)
        {
            int N = 45; float frac = Mathf.Clamp01(value / Mathf.Max(1f, max));
            var old = GUI.matrix;
            for (int i = 0; i < N; i++)
            {
                float t = i / (float)(N - 1);
                bool lit = t <= frac + 0.0001f;
                Color col = Color.Lerp(Color.Lerp(Accent, Warn, Mathf.InverseLerp(0.4f, 0.8f, t)), Bad, Mathf.InverseLerp(0.8f, 1f, t));
                GUI.color = lit ? col : new Color(1, 1, 1, 0.16f);
                GUIUtility.RotateAroundPivot(-135f + 270f * t, c);
                GUI.DrawTexture(new Rect(c.x - 1.5f, c.y - R, 3f, (i % 5 == 0) ? 16f : 9f), Texture2D.whiteTexture);
                GUI.matrix = old;
            }
            // A fine, eased needle makes the readout feel like a real instrument while the digital value stays precise.
            float needleAngle = -135f + 270f * frac;
            GUIUtility.RotateAroundPivot(needleAngle, c);
            GUI.color = new Color(1f, 0.88f, 0.46f, 0.95f);
            GUI.DrawTexture(new Rect(c.x - 2f, c.y - R + 22f, 4f, R - 31f), Texture2D.whiteTexture);
            GUI.matrix = old;
            GUI.color = new Color(1f, 0.88f, 0.46f, 1f);
            DrawDisc(c, 5f, new Color(1f, 0.88f, 0.46f, 1f));
            GUI.color = Color.white;
        }

        void DrawInstruments(float vh)
        {
            float x = 12, w = 410, h = 206, y = vh - h - 50;
            Panel(new Rect(x, y, w, h));
            Txt(new Rect(x + 18, y + 6, 190, 20), "VESSEL SPEED", small, Accent);
            Rule(x + 18, y + 29, 190, new Color(0.7f, 0.88f, 1f, 0.18f));
            GUI.color = new Color(0.7f, 0.88f, 1f, 0.16f);
            GUI.DrawTexture(new Rect(x + 224, y + 14, 1f, h - 28), Texture2D.whiteTexture);
            GUI.color = Color.white;
            Vector2 gc = new Vector2(x + 106, y + 109);
            float gmax = Mathf.Ceil(patrol.maxSpeed * 3.6f / 20f) * 20f;
            float kmh = speedometerKmh;
            DrawGauge(gc, 50f, kmh, gmax);
            // Keep the numeric readout and unit within the instrument's left panel area.
            Txt(new Rect(x + 38, gc.y - 22, 136, 34), kmh.ToString("0"), speedValueStyle);
            Txt(new Rect(x + 46, gc.y + 10, 120, 18), "KM/H", smallC, Dim);

            // throttle lever
            Rect tb = new Rect(x + 200, y + 24, 14, 132);
            RRect(tb, new Color(1, 1, 1, 0.12f), 7f);
            float lf = Mathf.Clamp01((patrol.Lever + 0.25f) / 1.25f);
            float fh = Mathf.Max(14f, tb.height * lf);
            RRect(new Rect(tb.x, tb.y + tb.height - fh, tb.width, fh), Accent, 7f);
            GUI.color = new Color(1, 1, 1, 0.8f);
            GUI.DrawTexture(new Rect(tb.x - 3, tb.y + tb.height * 0.8f, tb.width + 6, 1.5f), Texture2D.whiteTexture);
            GUI.color = Color.white;
            Txt(new Rect(x + 188, y + 160, 40, 18), "THR", smallC, Dim);

            float cx = x + 236, cw = w - 236 - 14;
            bool ready = warnCd <= 0f;
            Txt(new Rect(cx, y + 14, cw, 18), "LOUDHAILER", small, Dim);
            Pill(new Rect(cx, y + 34, cw, 28), ready ? "READY  [F]" : "recharging", ready ? Good : Warn, ready ? 1f : 1f - warnCd / Mathf.Max(0.1f, T.warningCooldown));
            Txt(new Rect(cx, y + 72, cw, 18), "SEARCHLIGHT", small, Dim);
            if (isNight) Pill(new Rect(cx, y + 92, cw, 28), searchOn ? "ON  [L]" : "off  [L]", searchOn ? Good : Dim, searchOn ? 1f : 0f);
            else Pill(new Rect(cx, y + 92, cw, 28), "night only", new Color(1, 1, 1, 0.35f), 0f);
            if (target.Brain.State == TargetState.Surrender)
            {
                Txt(new Rect(cx, y + 130, cw, 18), "HOLD  " + hold.ToString("0.0") + " / " + T.controlTime.ToString("0") + " s", small, Good);
                Bar(new Rect(cx, y + 152, cw, 10), hold / Mathf.Max(0.1f, T.controlTime), Good);
            }
        }

        Vector2 RadarPos(Vector3 world, Vector2 c, float k)
        {
            Vector3 d = world - patrol.transform.position; d.y = 0;
            Vector3 l = Quaternion.Euler(0, -patrol.transform.eulerAngles.y, 0) * d;
            return new Vector2(c.x + l.x * k, c.y - l.z * k);
        }

        bool IsLandAt(Vector3 point)
        {
            if (WorldBounds.NearCoast(point, 0f)) return true;
            for (int i = 0; i < islandLand.Count; i++)
            {
                Bounds b = islandLand[i];
                if (point.x >= b.min.x && point.x <= b.max.x && point.z >= b.min.z && point.z <= b.max.z) return true;
            }
            return false;
        }

        void UpdateRadarTerrain(float range)
        {
            float heading = patrol.transform.eulerAngles.y;
            if (radarTerrain != null && radarTerrainZoom == radarZoom &&
                MissionMath.Flat(radarTerrainPosition, patrol.transform.position) < 24f &&
                Mathf.Abs(Mathf.DeltaAngle(radarTerrainHeading, heading)) < 3f) return;

            if (radarTerrain == null)
                radarTerrain = new Texture2D(RadarTerrainResolution, RadarTerrainResolution, TextureFormat.RGBA32, false)
                { name = "MissionRadarTerrain", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };

            Color sea = new Color(0.025f, 0.16f, 0.24f, 0.97f);
            Color land = new Color(0.58f, 0.43f, 0.25f, 0.98f);
            Vector3 rightAxis = patrol.transform.right; rightAxis.y = 0f; rightAxis.Normalize();
            Vector3 forwardAxis = patrol.transform.forward; forwardAxis.y = 0f; forwardAxis.Normalize();
            for (int y = 0; y < RadarTerrainResolution; y++)
            for (int x = 0; x < RadarTerrainResolution; x++)
            {
                float nx = ((x + 0.5f) / RadarTerrainResolution) * 2f - 1f;
                float nz = ((y + 0.5f) / RadarTerrainResolution) * 2f - 1f;
                int index = y * RadarTerrainResolution + x;
                if (nx * nx + nz * nz > 1f) { radarTerrainPixels[index] = Color.clear; continue; }
                Vector3 world = patrol.transform.position + rightAxis * (nx * range) + forwardAxis * (nz * range);
                radarTerrainPixels[index] = IsLandAt(world) ? land : sea;
            }
            radarTerrain.SetPixels(radarTerrainPixels);
            radarTerrain.Apply(false, false);
            radarTerrainPosition = patrol.transform.position;
            radarTerrainHeading = heading;
            radarTerrainZoom = radarZoom;
        }

        void DrawRadarLegend(Vector2 centerPoint, float radius)
        {
            Rect legend = new Rect(centerPoint.x - 68f, centerPoint.y + radius - 38f, 136f, 18f);
            RRect(legend, new Color(0.015f, 0.04f, 0.07f, 0.92f), 6f);
            RBorder(legend, new Color(0.5f, 0.75f, 0.82f, 0.5f), 6f, 1f);
            RRect(new Rect(legend.x + 9f, legend.y + 5f, 10f, 8f), new Color(0.58f, 0.43f, 0.25f), 2f);
            Txt(new Rect(legend.x + 22f, legend.y, 40f, 18f), "LAND", smallC, Color.white);
            RRect(new Rect(legend.x + 75f, legend.y + 5f, 10f, 8f), new Color(0.025f, 0.35f, 0.52f), 2f);
            Txt(new Rect(legend.x + 87f, legend.y, 42f, 18f), "SEA", smallC, Accent);
        }

        void DrawRadar(float vw, float vh)
        {
            float R = 106f, range = RadarRanges[radarZoom], k = R / range;
            Vector2 c = new Vector2(vw - R - 20f, vh - R - 58f);
            DrawDisc(c, R + 4f, new Color(0.35f, 0.8f, 1f, 0.35f));
            DrawDisc(c, R + 1.5f, new Color(0.02f, 0.05f, 0.08f, 0.95f));
            DrawDisc(c, R, new Color(0.03f, 0.1f, 0.14f, 0.9f));
            UpdateRadarTerrain(range);
            if (radarTerrain != null)
            {
                GUI.color = Color.white;
                GUI.DrawTexture(new Rect(c.x - R, c.y - R, R * 2f, R * 2f), radarTerrain, ScaleMode.StretchToFill, true);
            }
            DrawRingAt(c, R * 0.5f, new Color(0.35f, 0.8f, 1f, 0.22f));
            DrawRingAt(c, R * 0.999f, new Color(0.35f, 0.8f, 1f, 0.5f));
            GUI.color = new Color(0.35f, 0.8f, 1f, 0.14f);
            GUI.DrawTexture(new Rect(c.x - 0.75f, c.y - R, 1.5f, R * 2f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(c.x - R, c.y - 0.75f, R * 2f, 1.5f), Texture2D.whiteTexture);
            GUI.color = Color.white;

            // rotating sweep line with a fading tail
            var oldM = GUI.matrix; float sweep = Time.time * 110f;
            for (int i = 0; i < 7; i++)
            {
                GUI.color = new Color(0.35f, 1f, 0.7f, 0.32f * (1f - i / 7f));
                GUIUtility.RotateAroundPivot(sweep - i * 5f, c);
                GUI.DrawTexture(new Rect(c.x - 0.75f, c.y - R + 2f, 1.5f, R - 2f), Texture2D.whiteTexture);
                GUI.matrix = oldM;
            }
            GUI.color = Color.white;

            var brown = new Color(0.75f, 0.55f, 0.3f, 0.95f);
            foreach (var z in zones)
            {
                Vector2 p = RadarPos(z, c, k); Vector2 d = p - c; float r = Mathf.Max(3f, T.escapeZoneRadius * k);
                if (d.magnitude <= R - r) DrawRingAt(p, r, brown);
                else DrawDisc(c + d.normalized * (R - 5f), 4f, brown);
            }
            Vector2 fp = RadarPos(forbiddenCenter, c, k);
            if ((fp - c).magnitude <= R) DrawDisc(fp, Mathf.Max(3f, forbiddenRadius * k), new Color(0.9f, 0.15f, 0.15f, 0.4f));

            if (alertRadius > 0f && !revealed)
            {
                Vector2 ap = RadarPos(alertCenter, c, k); Vector2 ad = ap - c;
                if (ad.magnitude <= R) { DrawDisc(ap, Mathf.Max(6f, alertRadius * k), new Color(1f, 0.85f, 0.1f, 0.22f)); DrawRingAt(ap, Mathf.Max(6f, alertRadius * k), new Color(1f, 0.85f, 0.1f, 0.7f)); }
                else DrawDisc(c + ad.normalized * (R - 5f), 4f, new Color(1f, 0.85f, 0.1f, 0.95f));
            }
            foreach (var ct in contacts)
            {
                if (ct.isTarget && revealed) continue;
                Vector2 p = RadarPos(ct.t.position, c, k);
                if ((p - c).magnitude < R - 2f)
                    DrawDisc(p, 2.6f, ct.cleared ? new Color(0.4f, 0.95f, 0.45f, 0.95f) : new Color(0.85f, 0.88f, 0.95f, 0.95f));
            }
            if (revealed && target.Brain.State != TargetState.Escaped)
            {
                Vector2 tp = RadarPos(target.transform.position, c, k); Vector2 dd = tp - c;
                if (dd.magnitude > R - 5f) tp = c + dd.normalized * (R - 5f);
                DrawDisc(tp, Mathf.Max(4f, T.warningRange * k), new Color(1f, 0.9f, 0.1f, 0.2f));
                DrawDisc(tp, 4.6f, new Color(1f, 0.2f, 0.15f, 1f));
            }
            DrawDisc(c, 4f, Color.white);
            GUI.color = Color.white; GUI.DrawTexture(new Rect(c.x - 1, c.y - 16, 2, 12), Texture2D.whiteTexture);

            // north marker on the rim
            float nr = -patrol.transform.eulerAngles.y * Mathf.Deg2Rad;
            Vector2 np = c + new Vector2(Mathf.Sin(nr), -Mathf.Cos(nr)) * (R - 11f);
            Txt(new Rect(np.x - 8, np.y - 9, 16, 18), "N", smallC, Accent);
            Txt(new Rect(c.x - R, c.y - R - 22f, R * 2f, 18), "RADAR  " + range.ToString("0") + " m   [X]", smallC, Dim);
            DrawRadarLegend(c, R);
        }

        // Before identification every vessel looks the same: neutral "contact" marks.
        void DrawContactMarkers(float vw, float vh, float scale)
        {
            var cam = Camera.main; if (cam == null) return;
            Texture2D w = Texture2D.whiteTexture; var old = GUI.matrix;
            foreach (var ct in contacts)
            {
                if (ct.t == null) continue;
                float d = MissionMath.Flat(patrol.transform.position, ct.t.position);
                if (d > 600f) continue;
                Vector3 sp = cam.WorldToScreenPoint(ct.t.position + Vector3.up * 8f);
                if (sp.z < 0f) continue;
                Vector2 p = new Vector2(sp.x / scale, (Screen.height - sp.y) / scale);
                if (p.x < 30 || p.x > vw - 30 || p.y < 130 || p.y > vh - 70) continue;
                Color col = ct.cleared ? Good : (ct == scanning ? new Color(1f, 0.9f, 0.2f) : new Color(1f, 1f, 1f, 0.9f));
                GUI.color = col;
                GUIUtility.RotateAroundPivot(45f, p);
                GUI.DrawTexture(new Rect(p.x - 5, p.y - 5, 10, 10), w);
                GUI.matrix = old; GUI.color = Color.white;
                Chip(new Rect(p.x - 52, p.y + 9, 104, 20), ct.cleared ? "CLEAR" : d.ToString("0") + " m", col);
            }
            GUI.matrix = old;
        }

        void DrawScanUI(float vw, float vh)
        {
            if (scanning != null)
            {
                float w = 360, x = (vw - w) / 2f, y = vh * 0.52f;
                Panel(new Rect(x, y, w, 64), 0.9f);
                Txt(new Rect(x, y + 6, w, 26), "IDENTIFYING  " + (scanning.progress * 100f).ToString("0") + "%", center, new Color(1f, 0.9f, 0.3f));
                Bar(new Rect(x + 18, y + 40, w - 36, 12), scanning.progress, new Color(1f, 0.9f, 0.3f));
            }
            else if (scanHint != null)
            {
                float w = 500, x = (vw - w) / 2f, y = vh * 0.52f;
                Panel(new Rect(x, y, w, 40), 0.9f);
                Txt(new Rect(x, y + 8, w, 24), scanHint, center, Warn);
            }
        }

        void DrawTargetMarker(float vw, float vh, float scale)
        {
            var cam = Camera.main; if (cam == null || target.Brain.State == TargetState.Escaped) return;
            Texture2D w = Texture2D.whiteTexture;
            Vector3 sp = cam.WorldToScreenPoint(target.transform.position + Vector3.up * 11f);
            Vector2 c = new Vector2(vw / 2f, vh / 2f);
            Vector2 p = new Vector2(sp.x / scale, (Screen.height - sp.y) / scale);
            bool behind = sp.z < 0f;
            if (behind) p = c - (p - c);
            bool onScreen = !behind && p.x > 40 && p.x < vw - 40 && p.y > 130 && p.y < vh - 70;
            float dist = MissionMath.Flat(patrol.transform.position, target.transform.position);
            var old = GUI.matrix;
            GUI.color = new Color(1f, 0.2f, 0.15f, 1f);
            if (onScreen)
            {
                GUIUtility.RotateAroundPivot(45f, p);
                GUI.DrawTexture(new Rect(p.x - 10, p.y - 10, 20, 20), w);
                GUI.matrix = old;
            }
            else
            {
                Vector2 d = p - c; if (d.sqrMagnitude < 1f) d = Vector2.up;
                float k = Mathf.Min((vw / 2f - 60f) / Mathf.Max(1f, Mathf.Abs(d.x)), (vh / 2f - 140f) / Mathf.Max(1f, Mathf.Abs(d.y)));
                Vector2 e = c + d * k;
                float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
                GUIUtility.RotateAroundPivot(ang, e);
                GUI.DrawTexture(new Rect(e.x - 22, e.y - 5, 30, 10), w);
                GUI.matrix = old;
                Vector2 tip = e + d.normalized * 12f;
                GUIUtility.RotateAroundPivot(ang + 45f, tip);
                GUI.DrawTexture(new Rect(tip.x - 9, tip.y - 9, 18, 18), w);
                GUI.matrix = old;
                p = e;
            }
            GUI.color = Color.white;
            Chip(new Rect(p.x - 70, p.y + 14, 140, 24), "SUSPECT  " + dist.ToString("0") + " m", new Color(1f, 0.5f, 0.45f));
        }

        void DrawResult(float vw, float vh)
        {
            float w = 420, x = 30, y = 120, h = 400;
            Panel(new Rect(x, y, w, h), 1f);
            string title, sub; Color col; int stars = 0;
            switch (result.outcome)
            {
                case MissionOutcome.Stopped:
                    title = "TARGET STOPPED"; col = Good;
                    sub = result.stoppedDecoy ? "It was a decoy. Reputation penalty." : "The vessel was held under control.";
                    if (!result.stoppedDecoy)
                    {
                        stars = 1;
                        if (result.shipDamage01 < 0.25f && result.civilianIncidents == 0) stars++;
                        if (result.evidenceItems >= 2) stars++;
                    }
                    break;
                case MissionOutcome.Escaped: title = "TARGET ESCAPED"; col = Bad; sub = "The suspect reached open waters."; break;
                case MissionOutcome.Timeout: title = "TIME'S UP"; col = Warn; sub = revealed ? "The suspect got away." : "The reported vessel was never identified."; break;
                default: title = "MISSION ABORTED"; col = new Color(0.8f, 0.8f, 0.85f); sub = result.shipDamage01 >= 1f ? "Patrol vessel disabled." : "Mission cancelled."; break;
            }
            Txt(new Rect(x, y + 12, w, 44), title, big, col);
            Txt(new Rect(x + 20, y + 58, w - 40, 22), sub, smallC, Dim);

            // rating: three diamonds
            var old = GUI.matrix;
            for (int i = 0; i < 3; i++)
            {
                Vector2 sp = new Vector2(x + w / 2f + (i - 1) * 46f, y + 108f);
                GUI.color = i < stars ? new Color(1f, 0.82f, 0.2f) : new Color(1f, 1f, 1f, 0.18f);
                GUIUtility.RotateAroundPivot(45f, sp);
                GUI.DrawTexture(new Rect(sp.x - 12, sp.y - 12, 24, 24), Texture2D.whiteTexture);
                GUI.matrix = old;
            }
            GUI.color = Color.white;

            string[] names = { "Duration", "Ship damage", "Evidence items", "Civilian incidents", "Forbidden waters entries" };
            string[] vals = { Mmss(result.durationSec), (result.shipDamage01 * 100f).ToString("0") + "%", result.evidenceItems.ToString(), result.civilianIncidents.ToString(), result.forbiddenEntries.ToString() };
            bool[] bad = { false, result.shipDamage01 > 0.3f, false, result.civilianIncidents > 0, result.forbiddenEntries > 0 };
            for (int i = 0; i < names.Length; i++)
            {
                float ry = y + 148 + i * 32;
                Txt(new Rect(x + 24, ry, 260, 26), names[i], small, Dim);
                Txt(new Rect(x + w - 124, ry - 2, 100, 26), vals[i], right, bad[i] ? Bad : Color.white);
                GUI.color = new Color(1, 1, 1, 0.08f); GUI.DrawTexture(new Rect(x + 24, ry + 27, w - 48, 1), Texture2D.whiteTexture); GUI.color = Color.white;
            }
            if (result.stoppedDecoy) Txt(new Rect(x + 24, y + 148 + 5 * 32, w - 48, 26), "Decoy stopped: reputation lost", small, Bad);
            Rect commandButton = new Rect(x + 20, y + h - 52, 182, 34);
            Rect restartButton = new Rect(x + w - 202, y + h - 52, 182, 34);
            if (UiKit.Button(commandButton, "2D COMMAND  [C]", true, Accent)) EnterCommandPhase();
            if (UiKit.Button(restartButton, "RESTART  [R]")) SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }
    }
}
