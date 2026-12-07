using UnityEngine;

namespace StraitCommander.Mission
{
    /// <summary>
    /// Creates a vessel/prop from Resources/Models/&lt;modelId&gt; (glTF via glTFast).
    /// The returned root always has its bow on +Z. Vessels get a "Visual" child that floats on the waves
    /// (BoatBuoyancy), a shallow draft so the hull sits on the water, and a foam wake.
    /// Falls back to primitive boxes if the model is missing.
    /// </summary>
    public static class ModelFactory
    {
        /// <summary>Multiplier for how deep hulls sit in the water (0 = hull bottom at the waterline, 1 = default, 2 = deeper).</summary>
        public static float DraftScale = 1f;

        public static bool Exists(string modelId)
        {
            return !string.IsNullOrEmpty(modelId) && Resources.Load<GameObject>("Models/" + modelId) != null;
        }

        public static Material Mat(Color c)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh == null) sh = Shader.Find("Standard");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            var m = new Material(sh); m.color = c;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            return m;
        }

        static void Box(Transform parent, Vector3 pos, Vector3 scale, Color c)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false); g.transform.localPosition = pos; g.transform.localScale = scale;
            g.GetComponent<Renderer>().sharedMaterial = Mat(c);
        }

        public static GameObject Create(string name, string modelId, Vector3 fallbackSize, Color fallbackColor, bool isVessel = false)
        {
            var root = new GameObject(name);
            Transform holder = root.transform;
            if (isVessel) { var pv = new GameObject("Visual"); pv.transform.SetParent(root.transform, false); holder = pv.transform; }
            float length = fallbackSize.z, beam = fallbackSize.x;

            GameObject prefab = string.IsNullOrEmpty(modelId) ? null : Resources.Load<GameObject>("Models/" + modelId);
            if (prefab != null)
            {
                var inst = Object.Instantiate(prefab, holder);
                inst.name = "Model"; inst.transform.localPosition = Vector3.zero; inst.transform.localRotation = Quaternion.identity;
                PlayImportedAnimation(inst);
                foreach (var c in inst.GetComponentsInChildren<Collider>()) Object.Destroy(c);
                var rig = root.AddComponent<ModelRig>(); rig.Setup(inst.transform);
                if (isVessel)
                {
                    var rs = inst.GetComponentsInChildren<Renderer>();
                    if (rs.Length > 0)
                    {
                        Bounds bb = rs[0].bounds; foreach (var r in rs) bb.Encapsulate(r.bounds);
                        float draft = Mathf.Clamp(bb.size.y * 0.06f, 0.12f, 0.5f) * DraftScale;
                        if (name == "PatrolBoat" || name.StartsWith("Target_"))
                            Debug.Log("[Boat] " + name + ": model minY=" + bb.min.y.ToString("0.00") + " height=" + bb.size.y.ToString("0.00") + " draft=" + draft.ToString("0.00"));
                        inst.transform.localPosition += new Vector3(0, -bb.min.y - draft, 0);
                        length = bb.size.z; beam = bb.size.x;
                    }
                }
                // Make the bow point to +Z regardless of how the importer converted axes:
                // the propeller / rudder / outboard (stern) must sit at negative Z.
                if (rig.SternNode != null && root.transform.InverseTransformPoint(rig.SternNode.position).z > 0.5f)
                    inst.transform.localRotation = Quaternion.Euler(0, 180, 0);
            }
            else
            {
                if (!string.IsNullOrEmpty(modelId))
                    Debug.LogWarning("[Models] '" + modelId + "' not found in Resources/Models; using placeholder shape. Is glTFast installed (com.unity.cloud.gltfast)?");
                var s = fallbackSize;
                Box(holder, new Vector3(0, s.y * 0.3f, 0), s, fallbackColor);
                Box(holder, new Vector3(0, s.y * 0.9f, -s.z * 0.12f), new Vector3(s.x * 0.6f, s.y * 0.7f, s.z * 0.28f), Color.Lerp(fallbackColor, Color.white, 0.5f));
                Box(holder, new Vector3(0, s.y * 0.35f, s.z * 0.5f), new Vector3(s.x * 0.4f, s.y * 0.5f, s.z * 0.15f), new Color(0.8f, 0.15f, 0.1f));
                root.AddComponent<ModelRig>();
            }

            if (isVessel)
            {
                var b = root.AddComponent<BoatBuoyancy>();
                b.pivot = holder; b.rig = root.GetComponent<ModelRig>(); b.length = length; b.beam = beam;
            }
            return root;
        }

        static void PlayImportedAnimation(GameObject model)
        {
            var animator = model.GetComponentInChildren<Animator>(true);
            if (animator != null && animator.runtimeAnimatorController != null)
            {
                animator.enabled = true;
                animator.Play(0, 0, 0f);
            }

            var animation = model.GetComponentInChildren<Animation>(true);
            if (animation == null) return;
            animation.wrapMode = WrapMode.Loop;
            if (animation.clip != null) { animation.Play(); return; }
            foreach (AnimationState state in animation)
            {
                state.wrapMode = WrapMode.Loop;
                animation.Play(state.name);
                break;
            }
        }
    }
}
