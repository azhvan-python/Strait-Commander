using UnityEngine;

namespace StraitCommander.Mission
{
    /// <summary>Scrolls the water normal map so the surface shimmers.</summary>
    public class WaterScroll : MonoBehaviour
    {
        public Vector2 speed = new Vector2(0.02f, 0.013f);
        Material m;
        void Start() { m = GetComponent<Renderer>().sharedMaterial; }
        void Update()
        {
            if (m != null && m.HasProperty("_BumpMap")) m.SetTextureOffset("_BumpMap", speed * Time.time);
        }
    }
}
