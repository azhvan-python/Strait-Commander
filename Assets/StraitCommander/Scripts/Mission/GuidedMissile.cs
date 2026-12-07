using System;
using UnityEngine;

namespace StraitCommander.Mission
{
    /// <summary>Arcade guided missile: steers toward the identified suspect and reports a direct hit.</summary>
    public class GuidedMissile : MonoBehaviour
    {
        TargetBoat target;
        Action<TargetBoat> onNearMiss;
        float passSide = 1f;
        float speed = 135f, turnRate = 120f, life = 22f;

        public void Launch(TargetBoat lockedTarget, Action<TargetBoat> nearMiss, float side)
        {
            target = lockedTarget;
            onNearMiss = nearMiss;
            passSide = side < 0f ? -1f : 1f;
            transform.rotation = Quaternion.LookRotation(GetNearMissPoint() - transform.position, Vector3.up);
            BuildVisual();
        }

        void Update()
        {
            if (target == null || life <= 0f) { Destroy(gameObject); return; }
            float dt = Time.deltaTime;
            life -= dt;
            Vector3 nearMissPoint = GetNearMissPoint();
            Vector3 aim = nearMissPoint - transform.position;

            if (aim.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(aim.normalized, Vector3.up), turnRate * dt);

            Vector3 start = transform.position;
            Vector3 end = start + transform.forward * speed * dt;
            Vector3 closest = ClosestPointOnSegment(nearMissPoint, start, end);
            if ((closest - nearMissPoint).sqrMagnitude <= 1.6f * 1.6f)
            {
                transform.position = closest;
                onNearMiss?.Invoke(target);
                MakeFlash(closest);
                Destroy(gameObject);
                return;
            }
            transform.position = end;
        }

        Vector3 GetNearMissPoint()
        {
            return target.transform.position + target.transform.right * (target.radius + 2.5f) * passSide + Vector3.up * 1.4f;
        }

        static Vector3 ClosestPointOnSegment(Vector3 point, Vector3 start, Vector3 end)
        {
            Vector3 segment = end - start;
            float lengthSq = segment.sqrMagnitude;
            if (lengthSq < 0.0001f) return start;
            float t = Mathf.Clamp01(Vector3.Dot(point - start, segment) / lengthSq);
            return start + segment * t;
        }

        void BuildVisual()
        {
            GameObject model = Resources.Load<GameObject>("Models/kowsar_1_missile_fitted");
            if (model != null)
            {
                var instance = Instantiate(model, transform);
                instance.name = "KowsarMissileModel";
                instance.transform.localPosition = Vector3.zero;
                instance.transform.localRotation = Quaternion.identity;
                var renderers = instance.GetComponentsInChildren<Renderer>();
                if (renderers.Length > 0)
                {
                    Bounds bounds = renderers[0].bounds;
                    foreach (var r in renderers) bounds.Encapsulate(r.bounds);
                    float size = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
                    if (size > 0.01f) instance.transform.localScale = Vector3.one * (2.4f / size);
                }
            }
            else
            {
                Material bodyMat = ModelFactory.Mat(new Color(0.72f, 0.74f, 0.7f));
                Material finMat = ModelFactory.Mat(new Color(0.16f, 0.2f, 0.23f));
                Part("Body", PrimitiveType.Capsule, new Vector3(0f, 0f, 0f), new Vector3(0.34f, 1.25f, 0.34f), Quaternion.Euler(90f, 0f, 0f), bodyMat);
                Part("Nose", PrimitiveType.Sphere, new Vector3(0f, 0f, 0.85f), new Vector3(0.32f, 0.32f, 0.45f), Quaternion.identity, bodyMat);
                Part("TailFinL", PrimitiveType.Cube, new Vector3(-0.32f, 0f, -0.5f), new Vector3(0.48f, 0.05f, 0.34f), Quaternion.identity, finMat);
                Part("TailFinR", PrimitiveType.Cube, new Vector3(0.32f, 0f, -0.5f), new Vector3(0.48f, 0.05f, 0.34f), Quaternion.identity, finMat);
            }

            var trailObject = new GameObject("MissileTrail");
            trailObject.transform.SetParent(transform, false);
            trailObject.transform.localPosition = new Vector3(0f, 0f, -0.7f);
            var trail = trailObject.AddComponent<TrailRenderer>();
            trail.time = 0.75f; trail.minVertexDistance = 0.12f; trail.widthMultiplier = 0.45f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 0.25f), new Keyframe(0.25f, 1f), new Keyframe(1f, 0.05f));
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.95f, 0.72f), 0f), new GradientColorKey(new Color(1f, 0.35f, 0.08f), 1f) },
                             new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = gradient;
            Shader trailShader = Shader.Find("Sprites/Default");
            if (trailShader != null) trail.sharedMaterial = new Material(trailShader);
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
        }

        void Part(string name, PrimitiveType type, Vector3 position, Vector3 scale, Quaternion rotation, Material mat)
        {
            var part = GameObject.CreatePrimitive(type);
            Destroy(part.GetComponent<Collider>());
            part.name = name; part.transform.SetParent(transform, false);
            part.transform.localPosition = position; part.transform.localScale = scale; part.transform.localRotation = rotation;
            part.GetComponent<Renderer>().sharedMaterial = mat;
        }

        static void MakeFlash(Vector3 position)
        {
            var flash = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(flash.GetComponent<Collider>());
            flash.name = "MissileImpact"; flash.transform.position = position;
            flash.AddComponent<MissileImpactFlash>();
        }
    }

    public class MissileImpactFlash : MonoBehaviour
    {
        float age;
        Renderer visual;
        Material material;

        void Awake()
        {
            transform.localScale = Vector3.one * 2f;
            visual = GetComponent<Renderer>();
            material = ModelFactory.Mat(new Color(1f, 0.42f, 0.08f));
            if (material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", new Color(1f, 0.22f, 0.03f) * 3f);
            }
            visual.sharedMaterial = material;
        }

        void Update()
        {
            age += Time.deltaTime;
            float t = Mathf.Clamp01(age / 0.45f);
            transform.localScale = Vector3.one * Mathf.Lerp(2f, 18f, t);
            Color c = material.color; c.a = 1f - t; material.color = c;
            if (age >= 0.45f) Destroy(gameObject);
        }
    }
}
