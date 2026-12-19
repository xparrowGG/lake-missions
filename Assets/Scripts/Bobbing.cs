using UnityEngine;

// Gentle float animation for buoys and logs (visual only).
public class Bobbing : MonoBehaviour
{
    public float amount = 0.12f, speed = 1.4f, tilt = 4f;
    Vector3 basePos; float seed;

    void Start() { basePos = transform.localPosition; seed = Random.value * 10f; }

    void Update()
    {
        float t = Time.time * speed + seed;
        transform.localPosition = basePos + Vector3.up * Mathf.Sin(t) * amount;
        transform.localRotation = Quaternion.Euler(Mathf.Sin(t * 0.9f) * tilt, 0, Mathf.Cos(t * 0.7f) * tilt);
    }
}
