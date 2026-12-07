using System;

namespace StraitCommander.Sim.Traffic
{
    // All content lives in Resources/traffic_map.json. Nothing here is hard-coded game content.
    [Serializable]
    public class MapNodeDef
    {
        public string id, name;
        public string kind;                 // entry | junction | port | terminal | checkpoint
        public float x, y;                  // map units
        public int berths = 1;
        public float serviceMinutes = 60f;  // checkpoints only: how long an inspection stop takes
        public bool placeholder;            // true = name/position is a placeholder, not confirmed
    }

    [Serializable]
    public class MapEdgeDef
    {
        public string id, from, to;         // directed lane
        public float capacity = 10f;        // ships that can sail it at free flow
        public float speedLimitKn = 99f;
    }

    [Serializable]
    public class ShipTypeDef
    {
        public string id, label;
        public string callKind = "port";    // port | terminal : what this ship type calls at
        public float speedKn = 12f;
        public float serviceMinutes = 360f; // loading time in port
        public float value = 1f;            // cargo value units moved per completed passage
        public float pollution = 1f;
        public float[] color = { 1f, 1f, 1f };
    }

    [Serializable]
    public class SpawnDef
    {
        public string entry, exit, shipType;
        public float perHour = 1f;
        public float portCallChance = 0f;
    }

    [Serializable] public class LandDef { public string name; public float[] points; public bool placeholder; }
    [Serializable] public class LabelDef { public string text; public float x, y; public int size = 14; }

    [Serializable]
    public class TrafficConfig
    {
        public float mapWidth = 1000f, mapHeight = 625f, nmPerUnit = 0.25f;
        public float targetShipsPerDay = 70f;
        public float warmupDays = 2f;
        public float trafficMultiplier = 1f;
        public float hardCapFactor = 2f;

        // inspection policy tables: index 0 = Light, 1 = Standard, 2 = Strict
        public float[] serviceFactor = { 0.7f, 1.0f, 1.6f };
        public float[] coverage = { 0.1f, 0.3f, 0.6f };

        // risks and reputation (PROPOSED tuning)
        public float guiltyChance = 0.5f, pollutionShare = 0.4f;
        public float riskPerUndetected = 3f, riskReductionPerCatch = 4f, riskDecayPerHour = 0.02f;
        public float pollutionPerShipHour = 0.004f;
        public float innocentStopReputation = 0.04f, reputationRecoverPerHour = 0.01f;

        public MapNodeDef[] nodes;
        public MapEdgeDef[] edges;
        public ShipTypeDef[] shipTypes;
        public SpawnDef[] spawns;
        public LandDef[] land;
        public LabelDef[] labels;
    }
}
