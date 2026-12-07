using System;
using System.Collections.Generic;

namespace StraitCommander.Sim.Traffic
{
    /// <summary>The shipping network: nodes (ports, terminals, checkpoints...) and directed lanes. Pure C#.</summary>
    public class MapGraph
    {
        public class Edge
        {
            public MapEdgeDef def; public MapNodeDef from, to;
            public float lengthNm;
            public bool closed;
            public int load;                    // ships currently sailing this lane
            public string Id { get { return def.id; } }
        }

        public readonly Dictionary<string, MapNodeDef> Nodes = new Dictionary<string, MapNodeDef>();
        public readonly List<Edge> Edges = new List<Edge>();
        readonly Dictionary<string, List<Edge>> outgoing = new Dictionary<string, List<Edge>>();

        public MapGraph(TrafficConfig cfg)
        {
            foreach (var n in cfg.nodes) { Nodes[n.id] = n; outgoing[n.id] = new List<Edge>(); }
            foreach (var d in cfg.edges)
            {
                MapNodeDef f = Nodes[d.from], t = Nodes[d.to];
                float dx = t.x - f.x, dy = t.y - f.y;
                var e = new Edge { def = d, from = f, to = t, lengthNm = (float)Math.Sqrt(dx * dx + dy * dy) * cfg.nmPerUnit };
                Edges.Add(e); outgoing[f.id].Add(e);
            }
        }

        public Edge Find(string edgeId)
        {
            foreach (var e in Edges) if (e.def.id == edgeId) return e;
            return null;
        }

        public Edge Reverse(Edge e)
        {
            foreach (var o in outgoing[e.to.id]) if (o.to.id == e.from.id) return o;
            return null;
        }

        /// <summary>Shortest route over open lanes (Dijkstra). Empty list if from == to, null if there is no open route.</summary>
        public List<Edge> Route(string from, string to)
        {
            if (from == to) return new List<Edge>();
            var dist = new Dictionary<string, float>();
            var prev = new Dictionary<string, Edge>();
            var done = new HashSet<string>();
            foreach (var id in Nodes.Keys) dist[id] = float.MaxValue;
            dist[from] = 0f;
            while (true)
            {
                string u = null; float best = float.MaxValue;
                foreach (var kv in dist) if (!done.Contains(kv.Key) && kv.Value < best) { best = kv.Value; u = kv.Key; }
                if (u == null || u == to) break;
                done.Add(u);
                foreach (var e in outgoing[u])
                {
                    if (e.closed) continue;
                    float nd = best + e.lengthNm;
                    if (nd < dist[e.to.id]) { dist[e.to.id] = nd; prev[e.to.id] = e; }
                }
            }
            if (!prev.ContainsKey(to)) return null;
            var path = new List<Edge>(); string cur = to;
            while (cur != from) { var e = prev[cur]; path.Add(e); cur = e.from.id; }
            path.Reverse();
            return path;
        }
    }
}
