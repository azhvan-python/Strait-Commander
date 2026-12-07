using System;
using UnityEngine;

namespace StraitCommander.Mission
{
    [Serializable]
    public class TargetTypeDef
    {
        public string id;
        public string modelId;        // file name in Resources/Models (no extension)
        public float radius = 6f;     // collision radius (m)
        public float maxSpeed = 20f;
        public float agility = 60f;   // deg/s
        public float nerve = 1f;      // >1 resists pressure
        public float fuel = 200f;     // seconds at full speed
        public float[] size = { 4f, 2f, 12f };
        public float[] color = { 0.3f, 0.3f, 0.3f };
    }

    /// <summary>All tunable values. Loaded from Resources/mission_tuning.json.</summary>
    [Serializable]
    public class MissionTuning
    {
        // Spec 6.7 values
        public float warningRange = 120f;
        public float civilianSafeDistance = 30f;
        public float warningPressure = 15f;
        public float cutOffPressurePerSec = 20f;
        public float decayPerSec = 5f;
        public float controlTime = 5f;
        public float surrenderThreshold = 80f;
        // Extra (PROPOSED defaults, tune freely)
        public float escapePressure = 20f;
        public float warningCooldown = 3f;
        public float timeLimit = 300f;
        // identification phase (PROPOSED): find the reported vessel among the traffic before the chase starts
        public bool requireIdentification = true;   // false = old behaviour: the suspect is marked and chased from the start
        public float identifyRange = 70f;       // metres
        public float identifyTime = 3f;         // seconds to hold position next to a vessel
        public float identifyMaxSpeed = 20f;    // m/s (72 km/h): you must slow down to identify
        public float alertRadius = 450f;        // size of the yellow "reported area" on the radar
        public float proximityPerSec = 6f;
        public float searchlightPerSec = 4f;
        public float searchlightRange = 200f;
        public float evidenceRange = 150f;
        public float evidenceInterval = 4f;
        public float collisionRadius = 4.5f;
        public float targetCollisionDamage = 0.08f;
        public float civilianCollisionDamage = 0.05f;
        public float escapeZoneRadius = 70f;
        public float vesselDraftScale = 1f;    // how deep boats sit in the water (0 = on top, 1 = default, 2 = deeper)
        public bool startInHarbor = true;      // the mission starts moored in the harbor (false = open sea)
        public float worldScale = 3f;          // multiplies the size of the whole sea area (1 = old size)
        public float arenaRadius = 1700f;      // base value, multiplied by worldScale at load
        public float patrolMaxSpeed = 45f;
        public float patrolAccel = 5.5f;
        public float patrolBrake = 12f;
        public float patrolTurnRate = 75f;
        public float patrolThrottleRate = 0.5f;  // throttle lever speed: lower = slower build-up
        public float patrolTurnDrag = 0.35f;     // speed lost in hard turns
        public float waveSlopeEffect = 1.5f;     // wave slope speeds up / slows down the boat
        public string patrolModelId = "fast_boat";                     // model of the player boat (Resources/Models)
        public float[] patrolSearchlightOffset = { 0f, 2f, 2.4f };     // used when the model has no Searchlight_Head node
        public TargetTypeDef[] targetTypes;

        public static MissionTuning Load()
        {
            MissionTuning t = null;
            var ta = Resources.Load<TextAsset>("mission_tuning");
            if (ta != null) { try { t = JsonUtility.FromJson<MissionTuning>(ta.text); } catch (Exception e) { Debug.LogWarning("mission_tuning.json parse error: " + e.Message); } }
            else Debug.LogWarning("mission_tuning.json not found in a Resources folder; using defaults.");
            if (t == null) t = new MissionTuning();
            if (t.targetTypes == null || t.targetTypes.Length == 0) t.targetTypes = new[] { new TargetTypeDef { id = "fast_boat", maxSpeed = 24f, agility = 75f, fuel = 150f } };
            return t;
        }

        public TargetTypeDef GetTarget(string id)
        {
            foreach (var d in targetTypes) if (d.id == id) return d;
            Debug.LogWarning("Unknown targetTypeId '" + id + "', using first.");
            return targetTypes[0];
        }
    }
}
