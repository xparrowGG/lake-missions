using UnityEngine;
using UnityEngine.InputSystem;

// Arcade boat: W/S throttle, A/D steer. Stays on the water surface.
[RequireComponent(typeof(Rigidbody))]
public class BoatController : MonoBehaviour
{
    public float maxSpeed = 15f;
    public float reverseSpeed = 5f;
    public float acceleration = 6f;
    public float turnSpeed = 70f;
    [Tooltip("Child that holds the 3D model; it bobs and tilts for looks.")]
    public Transform visual;
    public float bobAmount = 0.08f, bobSpeed = 1.6f, leanAngle = 8f;

    Rigidbody rb;
    float speed, steer;
    Vector3 visualBase;

    public float CurrentSpeed { get => speed; set => speed = value; }

    void Start()
    {
        rb = GetComponent<Rigidbody>();
        rb.useGravity = false;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.constraints = RigidbodyConstraints.FreezeRotation | RigidbodyConstraints.FreezePositionY;
        if (visual) visualBase = visual.localPosition;
        var gm = GameManager.I;
        if (gm) { gm.controlsHint = "W/S - Forward/Back    A/D - Steer"; gm.showSpeed = true; }
    }

    void FixedUpdate()
    {
        var gm = GameManager.I;
        if (gm && gm.over) { if (!rb.isKinematic) { rb.linearVelocity = Vector3.zero; rb.isKinematic = true; } return; }

        var kb = Keyboard.current;
        float v = 0, h = 0;
        if (kb != null)
        {
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) v += 1;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) v -= 1;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) h += 1;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) h -= 1;
        }
        if (v != 0 && gm) gm.StartTimer();

        float target = v > 0 ? maxSpeed : v < 0 ? -reverseSpeed : 0;
        float rate = v == 0 ? acceleration * 0.5f : acceleration;
        speed = Mathf.MoveTowards(speed, target, rate * Time.fixedDeltaTime);

        steer = Mathf.Lerp(steer, h, 6f * Time.fixedDeltaTime);
        float turnFactor = Mathf.Clamp01(Mathf.Abs(speed) / 3f) * Mathf.Sign(speed == 0 ? 1 : speed);
        rb.MoveRotation(rb.rotation * Quaternion.Euler(0, steer * turnSpeed * turnFactor * Time.fixedDeltaTime, 0));
        rb.linearVelocity = transform.forward * speed;
        rb.angularVelocity = Vector3.zero;
        if (gm) gm.speedValue = Mathf.Abs(speed);
    }

    void Update()
    {
        if (!visual) return;
        float t = Time.time * bobSpeed;
        visual.localPosition = visualBase + Vector3.up * Mathf.Sin(t) * bobAmount;
        float pitch = -Mathf.Clamp(speed / maxSpeed, -1, 1) * 4f + Mathf.Sin(t * 0.8f) * 1.2f;
        visual.localRotation = Quaternion.Euler(pitch, 0, -steer * leanAngle * Mathf.Clamp01(Mathf.Abs(speed) / maxSpeed));
    }
}
