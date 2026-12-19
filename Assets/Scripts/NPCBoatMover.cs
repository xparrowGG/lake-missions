using UnityEngine;

// Moves an NPC boat back and forth between its start point and start + offset.
[RequireComponent(typeof(Rigidbody))]
public class NPCBoatMover : MonoBehaviour
{
    public Vector3 offset = new Vector3(20, 0, 0);
    public float speed = 4f;
    public Transform visual;

    Rigidbody rb;
    Vector3 a, b;
    bool toB = true;
    float turn;

    void Start()
    {
        rb = GetComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        a = transform.position; b = a + offset;
        transform.rotation = Quaternion.LookRotation((b - a).normalized);
    }

    void FixedUpdate()
    {
        if (GameManager.I && GameManager.I.over) return;
        Vector3 target = toB ? b : a;
        Vector3 pos = Vector3.MoveTowards(rb.position, target, speed * Time.fixedDeltaTime);
        Vector3 dir = target - rb.position;
        if (dir.sqrMagnitude > 0.01f)
            rb.MoveRotation(Quaternion.RotateTowards(rb.rotation, Quaternion.LookRotation(dir.normalized), 120f * Time.fixedDeltaTime));
        rb.MovePosition(pos);
        if ((pos - target).sqrMagnitude < 0.01f) toB = !toB;
    }

    void Update()
    {
        if (visual) visual.localPosition = Vector3.up * Mathf.Sin(Time.time * 1.7f + GetInstanceID()) * 0.07f;
    }
}
