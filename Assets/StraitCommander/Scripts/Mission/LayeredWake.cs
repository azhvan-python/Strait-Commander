using System.Collections.Generic;
using UnityEngine;

namespace StraitCommander.Mission
{
    /// <summary>Speed gate for the imported four-layer animated glTF stern wake.</summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(250)]
    public class LayeredWake : MonoBehaviour
    {
        static Material sharedFoamMaterial;
        static readonly HashSet<int> normalizedMeshIds = new HashSet<int>();
        public float minSpeed = 2.5f;
        public float trailLength = 24f;
        float anchorClearance;
        Animator animator;
        Animation legacyAnimation;
        bool visible;

        public void Configure(GameObject model)
        {
            if (model == null) return;
            anchorClearance = transform.localPosition.y;
            ApplyReadableFoamMaterial(model);
            animator = model.GetComponentInChildren<Animator>(true);
            legacyAnimation = model.GetComponentInChildren<Animation>(true);
            // Imported renderers start enabled; force the first stop-state to hide them.
            visible = true;
            SetVisible(false);
        }

        void LateUpdate()
        {
            if (!visible || transform.parent == null) return;

            Vector3 origin = transform.position;
            Vector3 back = -transform.forward;
            back.y = 0f;
            if (back.sqrMagnitude < 0.001f) return;
            back.Normalize();

            float highestWater = -WaveField.MaxHeight;
            const int samples = 8;
            for (int i = 0; i <= samples; i++)
            {
                Vector3 sample = origin + back * (trailLength * i / samples);
                highestWater = Mathf.Max(highestWater, WaveField.Height(sample.x, sample.z, Time.time));
            }

            float desiredY = Mathf.Max(transform.parent.position.y + anchorClearance, highestWater + 0.08f);
            if (origin.y < desiredY)
            {
                origin.y = Mathf.Lerp(origin.y, desiredY, 1f - Mathf.Exp(-10f * Time.deltaTime));
                transform.position = origin;
            }
        }

        static void ApplyReadableFoamMaterial(GameObject model)
        {
            if (sharedFoamMaterial == null)
            {
                Shader shader = Shader.Find("Sprites/Default");
                if (shader == null) shader = Shader.Find("Unlit/Transparent");
                if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (shader == null)
                {
                    Debug.LogError("[Wake] No supported transparent unlit shader was found; layered wake materials cannot be repaired.");
                    return;
                }

                sharedFoamMaterial = new Material(shader) { name = "LayeredWake_WhiteFoam", renderQueue = 3000 };
                sharedFoamMaterial.color = Color.white;
                if (sharedFoamMaterial.HasProperty("_Color")) sharedFoamMaterial.SetColor("_Color", Color.white);
                if (sharedFoamMaterial.HasProperty("_BaseColor")) sharedFoamMaterial.SetColor("_BaseColor", Color.white);
                if (sharedFoamMaterial.HasProperty("_MainTex")) sharedFoamMaterial.SetTexture("_MainTex", Texture2D.whiteTexture);

                // Some URP shader variants default to opaque even when their source
                // glTF material requests alpha blending. Keep foam vertex alpha active.
                if (sharedFoamMaterial.HasProperty("_Surface"))
                {
                    sharedFoamMaterial.SetFloat("_Surface", 1f);
                    sharedFoamMaterial.SetFloat("_Blend", 0f);
                    sharedFoamMaterial.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    sharedFoamMaterial.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    sharedFoamMaterial.SetFloat("_ZWrite", 0f);
                    sharedFoamMaterial.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
                    sharedFoamMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    sharedFoamMaterial.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                }
                sharedFoamMaterial.enableInstancing = true;
            }

            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                var filter = renderer.GetComponent<MeshFilter>();
                if (filter != null) NormalizeFoamMeshColors(filter.sharedMesh);
                var skinned = renderer as SkinnedMeshRenderer;
                if (skinned != null) NormalizeFoamMeshColors(skinned.sharedMesh);

                int materialCount = Mathf.Max(1, renderer.sharedMaterials.Length);
                var materials = new Material[materialCount];
                for (int i = 0; i < materials.Length; i++) materials[i] = sharedFoamMaterial;
                renderer.sharedMaterials = materials;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
        }

        static void NormalizeFoamMeshColors(Mesh mesh)
        {
            if (mesh == null || !mesh.isReadable || !normalizedMeshIds.Add(mesh.GetInstanceID())) return;

            // The supplied glTF tints its vertex colors blue. Keep the authored
            // alpha breakup, but make the foam itself white like the wake reference.
            var colors = mesh.colors;
            if (colors == null || colors.Length != mesh.vertexCount)
            {
                colors = new Color[mesh.vertexCount];
                for (int i = 0; i < colors.Length; i++) colors[i] = new Color(1f, 1f, 1f, 0.72f);
            }
            else
            {
                for (int i = 0; i < colors.Length; i++) colors[i] = new Color(1f, 1f, 1f, colors[i].a);
            }
            mesh.colors = colors;
        }

        public void SetSpeed(float metresPerSecond, float maxSpeed)
        {
            SetVisible(metresPerSecond >= minSpeed);
            float rate = Mathf.Lerp(0.72f, 1.2f, Mathf.Clamp01(metresPerSecond / Mathf.Max(1f, maxSpeed)));
            if (animator != null) animator.speed = rate;
            if (legacyAnimation != null)
                foreach (AnimationState state in legacyAnimation) state.speed = rate;
        }

        void SetVisible(bool value)
        {
            if (visible == value) return;
            visible = value;
            if (animator != null) animator.enabled = value;
            if (legacyAnimation != null) legacyAnimation.enabled = value;
            foreach (var r in GetComponentsInChildren<Renderer>(true)) r.enabled = value;
            if (value)
            {
                if (animator != null && animator.runtimeAnimatorController != null) animator.Play(0, 0, 0f);
                PlayLegacyAnimation();
            }
        }

        void PlayLegacyAnimation()
        {
            if (legacyAnimation == null) return;
            if (legacyAnimation.clip != null) { legacyAnimation.Play(); return; }
            foreach (AnimationState state in legacyAnimation)
            {
                state.wrapMode = WrapMode.Loop;
                legacyAnimation.Play(state.name);
                break;
            }
        }
    }
}
