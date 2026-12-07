using UnityEngine;
using StraitCommander.Sim.Inspection;

namespace StraitCommander.Data
{
    public static class InspectionConfigLoader
    {
        public static InspectionConfig Load()
        {
            var ta = Resources.Load<TextAsset>("inspection_config");
            if (ta != null)
            {
                try { var c = JsonUtility.FromJson<InspectionConfig>(ta.text); if (c != null) return c; }
                catch (System.Exception e) { Debug.LogWarning("inspection_config.json parse error: " + e.Message); }
            }
            else Debug.LogWarning("inspection_config.json not found in a Resources folder; using defaults.");
            return new InspectionConfig();
        }
    }
}
