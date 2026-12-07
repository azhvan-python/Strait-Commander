using System.Collections.Generic;
using UnityEngine;
using StraitCommander.Bus;
using StraitCommander.Data;
using StraitCommander.Sim;
using StraitCommander.Sim.Inspection;

namespace StraitCommander.Command
{
    /// <summary>
    /// Playable prototype of the 5-step inspection chain (spec section 5).
    /// Attach to an empty GameObject in an empty scene and press Play.
    /// Evidence from Mission 1 arrives through the EventBus (MissionCompleted).
    /// </summary>
    public class InspectionDemo : MonoBehaviour
    {
        public int seed = 1;

        InspectionConfig cfg; Indicators ind = new Indicators(); InspectionChain chain;
        System.Random rng; int caseNo, evidenceBank;
        readonly List<string> log = new List<string>();
        GUIStyle label, small, title, btn, right;

        void OnEnable() { EventBus.Subscribe<MissionCompleted>(OnMission); }
        void OnDisable() { EventBus.Unsubscribe<MissionCompleted>(OnMission); }

        void OnMission(MissionCompleted e)
        {
            var r = e.result;
            if (r.outcome == MissionOutcome.Stopped && r.evidenceItems > 0) { evidenceBank += r.evidenceItems; Log("Patrol mission delivered " + r.evidenceItems + " evidence item(s)."); }
        }

        void Start() { cfg = InspectionConfigLoader.Load(); rng = new System.Random(seed); NewCase(); }

        void NewCase()
        {
            caseNo++;
            var c = CaseGenerator.Generate(cfg, rng, "case_" + caseNo);
            chain = new InspectionChain(cfg, c, evidenceBank, rng.Next());
            Log("--- New alert: " + c.vesselName + " (evidence on file: " + evidenceBank + ")");
            evidenceBank = 0;
        }

        void Log(string s) { log.Add(s); if (log.Count > 40) log.RemoveAt(0); }

        void Styles()
        {
            if (label != null) return;
            label = new GUIStyle(GUI.skin.label) { font = PersianUi.UiFont(), fontSize = 16, wordWrap = true }; label.normal.textColor = Color.white;
            label.padding = new RectOffset(2, 2, 0, 0);
            small = new GUIStyle(label) { fontSize = 14 };
            title = new GUIStyle(label) { font = PersianUi.UiFont(true), fontSize = 20, fontStyle = FontStyle.Normal };
            right = new GUIStyle(label) { alignment = TextAnchor.MiddleRight };
            btn = new GUIStyle(GUI.skin.button) { font = PersianUi.UiFont(true), fontStyle = FontStyle.Normal, fontSize = 16, wordWrap = true };
        }

        void Label(Rect r, string text, GUIStyle style)
        {
            text = PersianUi.Translate(text);
            TextAnchor old = style.alignment;
            if (PersianUi.ContainsPersian(text)) style.alignment = TextAnchor.MiddleRight;
            GUI.Label(r, text, style);
            style.alignment = old;
        }

        bool Button(Rect r, string text, GUIStyle style)
        {
            return UiKit.Button(r, text);
        }

        void Panel(Rect r) { UiKit.Panel(r); }

        void Bar(Rect r, float v, Color c)
        {
            GUI.color = new Color(1, 1, 1, 0.15f); GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = c; GUI.DrawTexture(new Rect(r.x, r.y, r.width * Mathf.Clamp01(v / 100f), r.height), Texture2D.whiteTexture); GUI.color = Color.white;
        }

        static string Sign(float v) { return (v >= 0 ? "+" : "") + v.ToString("0.0"); }
        static Color DeltaColor(float v, bool goodIsPositive = true) { if (Mathf.Abs(v) < 0.05f) return Color.white; return (v > 0) == goodIsPositive ? new Color(0.5f, 1f, 0.5f) : new Color(1f, 0.45f, 0.4f); }

        void OnGUI()
        {
            if (chain == null) return;
            Styles();
            float scale = Mathf.Max(0.5f, Screen.height / 720f);
            var old = GUI.matrix; GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            float vw = Screen.width / scale;

            Label(new Rect(20, 8, 900, 30), "COMMAND  -  Vessel inspection chain (prototype)", title);
            DrawSteps();
            DrawCase();
            DrawActions();
            DrawLog(vw);
            DrawIndicators(vw);
            GUI.matrix = old;
        }

        void DrawSteps()
        {
            string[] names = { "1 Detection", "2 Radio warning", "3 Inspection", "4 Decision", "5 Consequences" };
            int cur = (int)chain.Stage; if (chain.Stage == ChainStage.Inspection) cur = 2;
            for (int i = 0; i < names.Length; i++)
            {
                var r = new Rect(20 + i * 86, 44, 84, 24);
                GUI.color = i == cur ? new Color(0.2f, 0.6f, 1f, 0.95f) : (i < cur ? new Color(0.2f, 0.5f, 0.3f, 0.9f) : new Color(1, 1, 1, 0.15f));
                GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = Color.white;
                Label(r, names[i], small);
            }
        }

        void DrawCase()
        {
            var c = chain.Case; Rect p = new Rect(20, 76, 430, 300); Panel(p);
            float y = p.y + 8; float x = p.x + 12;
            Label(new Rect(x, y, 400, 28), "CASE FILE  #" + caseNo, title); y += 32;
            Label(new Rect(x, y, 400, 24), "Vessel: " + c.vesselName + "  (tanker)", label); y += 24;
            Label(new Rect(x, y, 400, 24), "Operator: " + c.company, label); y += 24;
            Label(new Rect(x, y, 400, 24), "Declared cargo: " + c.declaredCargo, label); y += 30;
            Label(new Rect(x, y, 400, 22), "Radar / report flags:", small); y += 22;
            Flag(x, ref y, "Cargo does not match manifest", c.cargoMismatch);
            Flag(x, ref y, "Abnormal route", c.abnormalRoute);
            Flag(x, ref y, "AIS switched off", c.aisOff);
            y += 6;
            Label(new Rect(x, y, 400, 24), "Evidence on file: " + chain.EvidenceItems + "  (justification " + (chain.Justification * 100f).ToString("0") + "%)", label); y += 28;
            if (chain.Stage >= ChainStage.RadioWarning)
            {
                string t = chain.Radio == RadioResponse.Silent ? "Radio: no response." : "Radio: vessel replies that cargo and route are as declared.";
                Label(new Rect(x, y, 400, 44), t, label); y += 44;
            }
        }

        void Flag(float x, ref float y, string text, bool on)
        {
            GUI.color = on ? new Color(1f, 0.55f, 0.3f) : new Color(1, 1, 1, 0.45f);
            Label(new Rect(x + 10, y, 400, 22), (on ? "[!] " : "[ ] ") + text, small); GUI.color = Color.white; y += 20;
        }

        void DrawActions()
        {
            Rect p = new Rect(20, 386, 430, 300); Panel(p); float x = p.x + 12, y = p.y + 10, w = p.width - 24;
            switch (chain.Stage)
            {
                case ChainStage.Detection:
                    Label(new Rect(x, y, w, 60), "Step 1: a suspicious vessel was flagged. Warn it by radio before acting.", label); y += 66;
                    if (Button(new Rect(x, y, w, 40), "Send radio warning", btn)) { var r = chain.SendRadioWarning(); StraitCommander.Mission.AudioBank.Play2D("vhf_warning", 0.8f); Log("Radio warning sent: " + (r == RadioResponse.Silent ? "no answer." : "vessel answers it is compliant.")); }
                    break;
                case ChainStage.RadioWarning:
                    Label(new Rect(x, y, w, 60), "Step 3: dispatch an inspection team. It takes time and carries risk.", label); y += 54;
                    if (Button(new Rect(x, y, w, 40), "Quick inspection  (" + cfg.quickHours + " h, lower detection)", btn)) DoInspect(InspectionApproach.Quick); y += 46;
                    if (Button(new Rect(x, y, w, 40), "Thorough inspection  (" + cfg.thoroughHours + " h, delays traffic)", btn)) DoInspect(InspectionApproach.Thorough); y += 46;
                    if (Button(new Rect(x, y, w, 40), "Skip inspection and decide now", btn)) DoInspect(InspectionApproach.Skip);
                    break;
                case ChainStage.Decision:
                    string rep = chain.Finding == InspectionFinding.NotInspected ? "No inspection was done." :
                                 chain.Finding == InspectionFinding.Violation ? "Team report: evidence of a violation found." :
                                 chain.Finding == InspectionFinding.Inconclusive ? "Team report: inconclusive." : "Team report: nothing found.";
                    if (chain.RadioLieRevealed) rep += " The radio claim was false.";
                    if (chain.Incident) rep += " (A boarding incident occurred.)";
                    Label(new Rect(x, y, w, 80), "Step 4: final decision.\n" + rep, label); y += 84;
                    if (Button(new Rect(x, y, w, 36), "Release", btn)) Decide(Decision.Release); y += 42;
                    if (Button(new Rect(x, y, w, 36), "Fine", btn)) Decide(Decision.Fine); y += 42;
                    if (Button(new Rect(x, y, w, 36), "Detain / seize", btn)) Decide(Decision.Detain);
                    break;
                case ChainStage.Consequences:
                    var c = chain.Case;
                    string truth = c.IsGuilty ? "The vessel WAS guilty (" + c.violation + ", severity " + c.severity.ToString("0.0") + ")." : "The vessel was INNOCENT.";
                    Label(new Rect(x, y, w, 60), "Step 5: consequences applied.\n" + truth, label); y += 66;
                    var e = chain.Result;
                    GUI.color = DeltaColor(e.dTraffic); Label(new Rect(x, y, w, 22), "Traffic  " + Sign(e.dTraffic), small); y += 20;
                    GUI.color = DeltaColor(e.dSecurity); Label(new Rect(x, y, w, 22), "Security  " + Sign(e.dSecurity), small); y += 20;
                    GUI.color = DeltaColor(e.dEnvironment); Label(new Rect(x, y, w, 22), "Environment  " + Sign(e.dEnvironment), small); y += 20;
                    GUI.color = DeltaColor(e.dReputation); Label(new Rect(x, y, w, 22), "Reputation  " + Sign(e.dReputation), small); y += 26;
                    GUI.color = Color.white;
                    if (Button(new Rect(x, y, w, 40), "Next alert", btn)) NewCase();
                    break;
            }
        }

        void DoInspect(InspectionApproach a)
        {
            var f = chain.Inspect(a);
            Log("Inspection (" + a + "): " + f + (chain.Incident ? ", boarding incident!" : "."));
        }

        void Decide(Decision d)
        {
            var e = chain.Decide(d, ind);
            Log("Decision: " + d + " on " + chain.Case.vesselName + ".");
            foreach (var n in e.notes) Log("  " + n);
            if (ind.IsLost) Log("!!! An indicator reached zero: you lose (PROPOSED rule).");
        }

        void DrawLog(float vw)
        {
            Rect p = new Rect(470, 76, vw - 470 - 470, 610); Panel(p);
            Label(new Rect(p.x + 12, p.y + 8, 300, 26), "REPORT LOG", title);
            float y = p.y + 40;
            int start = Mathf.Max(0, log.Count - 22);
            for (int i = start; i < log.Count; i++) { float h = small.CalcHeight(new GUIContent(log[i]), p.width - 24); Label(new Rect(p.x + 12, y, p.width - 24, h), log[i], small); y += h + 2; }
        }

        void DrawIndicators(float vw)
        {
            Rect p = new Rect(vw - 450, 76, 430, 360); Panel(p); float x = p.x + 12, y = p.y + 8, w = p.width - 24;
            Label(new Rect(x, y, w, 26), "INDICATORS", title); y += 34;
            Row(x, ref y, w, "Traffic Flow", ind.Traffic, new Color(0.3f, 0.7f, 1f));
            Row(x, ref y, w, "Security", ind.Security, new Color(0.9f, 0.7f, 0.2f));
            Row(x, ref y, w, "Environment", ind.Environment, new Color(0.3f, 0.85f, 0.4f));
            Row(x, ref y, w, "Reputation", ind.Reputation, new Color(0.8f, 0.5f, 1f));
            y += 6;
            Label(new Rect(x, y, w, 22), "Smuggling risk  " + ind.SmugglingRisk.ToString("0") + "     Pollution risk  " + ind.PollutionRisk.ToString("0"), small); y += 24;
            Label(new Rect(x, y, w, 22), "Insurance cost  x" + ind.InsuranceMultiplier.ToString("0.00") + "     Oil volatility  x" + ind.OilPriceVolatility.ToString("0.00"), small); y += 30;
            Label(new Rect(x, y, w, 22), "Evidence waiting for next case: " + evidenceBank, small); y += 26;
            if (Button(new Rect(x, y, 200, 30), "+1 evidence (test)", btn)) evidenceBank++;
        }

        void Row(float x, ref float y, float w, string name, float v, Color c)
        {
            Label(new Rect(x, y, 200, 24), name, label);
            Label(new Rect(x + w - 60, y, 60, 24), v.ToString("0"), right);
            Bar(new Rect(x, y + 26, w, 10), v, c); y += 46;
        }
    }
}
