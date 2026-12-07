using UnityEngine;

namespace StraitCommander.Mission
{
    public class ChaseCamera : MonoBehaviour
    {
        public Transform target;
        public Vector3 offset = new Vector3(0, 20, -50);

        [Min(0.5f)] public float missileShotDuration = 2.8f;

        Transform shotMissile;
        float shotTime;
        float shotSide = 1f;

        public void TryMissileShot(Transform missile)
        {
            if (missile == null || shotMissile != null) return;
            shotMissile = missile;
            shotTime = missileShotDuration;
            shotSide = Random.value < 0.5f ? -1f : 1f;
        }

        void LateUpdate()
        {
            if (target == null) return;

            float dt = Time.deltaTime;
            bool cinematic = shotMissile != null && shotTime > 0f;
            Vector3 desired;
            Vector3 look;
            if (cinematic)
            {
                shotTime -= dt;
                if (shotTime > 0f && shotMissile != null)
                {
                    // Keep the camera on a clear broadside angle as the missile crosses frame.
                    Vector3 forward = shotMissile.forward;
                    desired = shotMissile.position - forward * 2f + Vector3.up * 3.5f + shotMissile.right * (18f * shotSide);
                    look = shotMissile.position + forward * 7f + Vector3.up * 1.2f;
                }
                else
                {
                    shotMissile = null;
                    cinematic = false;
                    desired = target.position + Quaternion.Euler(0, target.eulerAngles.y, 0) * offset;
                    look = target.position + target.forward * 20f + Vector3.up * 2f;
                }
            }
            else
            {
                shotMissile = null;
                desired = target.position + Quaternion.Euler(0, target.eulerAngles.y, 0) * offset;
                look = target.position + target.forward * 20f + Vector3.up * 2f;
            }

            transform.position = Vector3.Lerp(transform.position, desired, 1f - Mathf.Exp(-(cinematic ? 8f : 5f) * dt));
            Quaternion q = Quaternion.LookRotation(look - transform.position);
            transform.rotation = Quaternion.Slerp(transform.rotation, q, 1f - Mathf.Exp(-(cinematic ? 9f : 7f) * dt));
        }
    }
}
