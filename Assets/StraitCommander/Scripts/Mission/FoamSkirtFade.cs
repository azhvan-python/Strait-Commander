using UnityEngine;

namespace StraitCommander.Mission
{
    /// <summary>Fades the soft waterline foam with vessel speed so a moored boat does not look underway.</summary>
    [DisallowMultipleComponent]
    public class FoamSkirtFade : MonoBehaviour
    {
        Renderer foamRenderer;
        ModelRig rig;
        MaterialPropertyBlock block;
        Color baseColor = Color.white;

        void Awake()
        {
            foamRenderer = GetComponent<Renderer>();
            rig = transform.root.GetComponent<ModelRig>();
            block = new MaterialPropertyBlock();
            if (foamRenderer != null && foamRenderer.sharedMaterial != null) baseColor = foamRenderer.sharedMaterial.color;
        }

        void LateUpdate()
        {
            if (foamRenderer == null || rig == null) return;
            float moving = Mathf.SmoothStep(0.04f, 0.4f, Mathf.Clamp01(rig.Speed01));
            Color tint = baseColor;
            tint.a *= Mathf.Lerp(0.04f, 1f, moving);
            foamRenderer.GetPropertyBlock(block);
            block.SetColor("_Color", tint);
            block.SetColor("_BaseColor", tint);
            foamRenderer.SetPropertyBlock(block);
        }
    }
}
