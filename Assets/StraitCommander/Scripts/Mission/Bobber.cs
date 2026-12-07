using UnityEngine;

namespace StraitCommander.Mission
{
    /// <summary>Buoys follow the same waves as the water mesh (height and slope).</summary>
    public class Bobber : MonoBehaviour
    {
        float yaw;
        void Start() { yaw = transform.eulerAngles.y; }
        void LateUpdate()
        {
            Vector3 p = transform.position; float gx, gz;
            p.y = WaveField.Sample(p.x, p.z, Time.time, out gx, out gz);
            transform.position = p;
            Vector3 n = new Vector3(-gx, 1f, -gz).normalized;
            transform.rotation = Quaternion.FromToRotation(Vector3.up, n) * Quaternion.Euler(0f, yaw, 0f);
        }
    }

    public class Spinner : MonoBehaviour
    {
        public float degPerSec = 90f;
        void Update() { transform.Rotate(0f, degPerSec * Time.deltaTime, 0f, Space.World); }
    }
}
