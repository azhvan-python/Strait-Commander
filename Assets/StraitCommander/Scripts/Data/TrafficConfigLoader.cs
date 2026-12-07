using UnityEngine;
using StraitCommander.Sim.Traffic;

namespace StraitCommander.Data
{
    public static class TrafficConfigLoader
    {
        public static TrafficConfig Load()
        {
            var ta = Resources.Load<TextAsset>("traffic_map");
            if (ta == null) { Debug.LogError("traffic_map.json not found in a Resources folder."); return null; }
            try
            {
                var c = JsonUtility.FromJson<TrafficConfig>(ta.text);
                if (c == null || c.nodes == null || c.edges == null || c.shipTypes == null || c.spawns == null) { Debug.LogError("traffic_map.json is incomplete."); return null; }
                return c;
            }
            catch (System.Exception e) { Debug.LogError("traffic_map.json parse error: " + e.Message); return null; }
        }
    }
}
