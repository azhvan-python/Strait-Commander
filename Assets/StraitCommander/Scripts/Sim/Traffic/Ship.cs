using System.Collections.Generic;
using StraitCommander.Sim.Inspection;

namespace StraitCommander.Sim.Traffic
{
    public enum ShipState { Sailing, Waiting, Queued, Serving, Done }

    public class Ship
    {
        public int id;
        public ShipTypeDef type;
        public string originId, destId, callId;      // callId = port or terminal it visits on the way (may be null)
        public bool leg2;                             // true once the port call is finished
        public List<MapGraph.Edge> route;
        public int edgeIndex;
        public float progressNm;
        public ShipState state;
        public string atNode;                         // node it waits at / is served at
        public float x, y, heading;                   // map position for drawing
        public float delayMin;                        // time lost to congestion, queues, closures and inspections
        public float queueEnterMin;
        public float serviceLeftMin;
        public bool guilty, inspected, caught, riskAccounted;
        public ViolationKind violation = ViolationKind.None;
    }
}
