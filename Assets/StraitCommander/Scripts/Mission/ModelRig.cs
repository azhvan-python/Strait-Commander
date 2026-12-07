using System.Collections.Generic;
using UnityEngine;

namespace StraitCommander.Mission
{
    /// <summary>
    /// Animates named parts of an imported boat model by node name:
    /// propellers, rudders, radar scanner, navigation lights (night only).
    /// Weapon nodes stay visible and can be used as missile firing mounts.
    /// </summary>
    public class ModelRig : MonoBehaviour
    {
        public float Speed01;   // 0..1 propeller spin
        public float Rudder;    // -1..1
        public Transform SearchlightHead;
        public Transform SternNode;
        WakeTrail wake;
        LayeredWake layeredWake;
        float wakeBeam = 4f;

        class NavLight { public Transform t; public Renderer[] rends; public Color color; public Light light; }

        readonly List<Transform> props = new List<Transform>();
        readonly List<Transform> radars = new List<Transform>();
        readonly List<Transform> rudders = new List<Transform>();
        readonly List<Quaternion> rudderBase = new List<Quaternion>();
        readonly List<NavLight> navLights = new List<NavLight>();

        public void ConfigureWake(WakeTrail trail, float beam)
        {
            wake = trail;
            wakeBeam = Mathf.Max(1f, beam);
            if (wake != null) { wake.beam = wakeBeam; wake.boat = transform; }
        }

        public void ConfigureLayeredWake(LayeredWake trail)
        {
            layeredWake = trail;
        }

        public void SetWakeSpeed(float metresPerSecond, float maxSpeed)
        {
            if (wake != null) wake.SetSpeed(metresPerSecond, maxSpeed);
            if (layeredWake != null) layeredWake.SetSpeed(metresPerSecond, maxSpeed);
        }

        public void Setup(Transform model)
        {
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name;
                if (n.StartsWith("Missile_Launcher") || n.StartsWith("Kowsar")) continue;

                if (n.Contains("Propeller")) props.Add(t);
                else if (n.StartsWith("Rudder")) { rudders.Add(t); rudderBase.Add(t.localRotation); }
                else if (n.Contains("Radar_Scanner")) radars.Add(t);
                else if (n == "Searchlight_Head") SearchlightHead = t;
                else if (n.StartsWith("NavLight_") || n.StartsWith("Beacon_Lantern"))
                {
                    Color c = n.Contains("Red") ? new Color(1f, 0.1f, 0.08f) : (n.Contains("Green") ? new Color(0.1f, 1f, 0.25f) : (n.StartsWith("Beacon") ? new Color(1f, 0.8f, 0.3f) : new Color(1f, 1f, 0.95f)));
                    navLights.Add(new NavLight { t = t, rends = t.GetComponentsInChildren<Renderer>(true), color = c });
                }
                // the stern is used to detect which way the model faces
                if (SternNode == null && (n.Contains("Propeller") || n.Contains("Rudder") || n.Contains("Outboard") || n.Contains("Propulsion"))) SternNode = t;
            }
        }

        /// <summary>Navigation lights exist only at night: glowing bulbs plus small real lights. In daytime they are dark.</summary>
        public void SetNight(bool night, bool realLights = true)
        {
            foreach (var nl in navLights)
            {
                Color em = night ? nl.color * 4f : Color.black;
                foreach (var r in nl.rends) foreach (var m in r.materials) SetEmission(m, em);

                if (night && realLights && nl.light == null && nl.rends.Length > 0)
                {
                    var g = new GameObject("NavLight_Glow");
                    g.transform.position = nl.rends[0].bounds.center + Vector3.up * 0.3f;
                    g.transform.SetParent(nl.t, true);
                    var l = g.AddComponent<Light>();
                    l.type = LightType.Point; l.color = nl.color; l.range = 14f; l.intensity = 2.5f; l.shadows = LightShadows.None;
                    nl.light = l;
                }
                if (nl.light != null) nl.light.enabled = night;
            }
        }

        static void SetEmission(Material m, Color c)
        {
            if (m.HasProperty("_EmissionColor")) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c); }
            if (m.HasProperty("emissiveFactor")) m.SetColor("emissiveFactor", c);
            if (m.HasProperty("_EmissiveFactor")) m.SetColor("_EmissiveFactor", c);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            foreach (var p in props) p.Rotate(0, 0, Speed01 * 900f * dt, Space.Self);
            foreach (var r in radars) r.Rotate(0, 90f * dt, 0, Space.Self);
            for (int i = 0; i < rudders.Count; i++) rudders[i].localRotation = rudderBase[i] * Quaternion.Euler(0, Rudder * 30f, 0);
        }
    }
}
