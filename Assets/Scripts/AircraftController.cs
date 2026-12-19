using UnityEngine;
using UnityEngine.InputSystem;

// Simple arcade plane.
//   W / S        = speed up / slow down (speed stays where you leave it)
//   A / D        = turn left / right
//   Space / Up   = climb      Ctrl / Down = dive
// The nose and wings level out by themselves when you let go.
[RequireComponent(typeof(Rigidbody))]
public class AircraftController : MonoBehaviour
{
    [Header("Speed")]
    public float maxSpeed = 35f;
    public float liftOffSpeed = 18f;
    public float acceleration = 8f;
    public float throttleRate = 0.7f;

    [Header("Handling")]
    public float pitchSpeed = 40f;
    public float maxPitch = 35f;
    public float levelOutSpeed = 30f;
    public float rollSpeed = 120f;
    public float maxBank = 45f;
    public float turnRate = 55f;

    [Header("World")]
    [Tooltip("Below this height (world Y) the plane counts as crashed into water.")]
    public float waterLevel = 0f;

    [Header("Visuals")]
    public Transform visual;
    [Tooltip("Parent of the wheels; folds away once airborne.")]
    public Transform landingGear;
    public Transform[] wheels;
    public float wheelRadius = 0.35f;
    [Tooltip("Height above the runway at which the gear folds up.")]
    public float gearUpHeight = 5f;

    Rigidbody rb;
    float throttle, speed, pitch, yaw, bank, groundY, gearScale = 1f;

    public float Speed => speed;

    // Puts the plane in level flight at the given speed (used for tests or mid-air spawns).
    public void Launch(float spd)
    {
        speed = spd; throttle = Mathf.Clamp01(spd / maxSpeed); pitch = 0; bank = 0;
        yaw = transform.eulerAngles.y;
    }

    void Start()
    {
        rb = GetComponent<Rigidbody>();
        rb.useGravity = false;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.constraints = RigidbodyConstraints.FreezeRotation;
        yaw = transform.eulerAngles.y;
        groundY = transform.position.y;
        var gm = GameManager.I;
        if (gm)
        {
            gm.controlsHint = "W/S - Faster/Slower    A/D - Turn    Space - Up    Ctrl - Down";
            gm.showSpeed = true;
        }
    }

    void FixedUpdate()
    {
        var gm = GameManager.I;
        if (gm && gm.over) { if (!rb.isKinematic) { rb.linearVelocity = Vector3.zero; rb.isKinematic = true; } return; }

        var kb = Keyboard.current;
        float t = 0, p = 0, r = 0;
        if (kb != null)
        {
            if (kb.wKey.isPressed) t += 1;
            if (kb.sKey.isPressed) t -= 1;
            if (kb.spaceKey.isPressed || kb.upArrowKey.isPressed) p += 1;
            if (kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed || kb.downArrowKey.isPressed) p -= 1;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) r -= 1;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) r += 1;
        }
        float dt = Time.fixedDeltaTime;
        throttle = Mathf.Clamp01(throttle + t * throttleRate * dt);
        speed = Mathf.MoveTowards(speed, throttle * maxSpeed, acceleration * dt);
        if (speed > 0.5f && gm) gm.StartTimer();

        bool flying = speed >= liftOffSpeed;
        float lift = Mathf.Clamp01(speed / liftOffSpeed);

        // Pitch: only climbs once fast enough; levels out when no key is held.
        if (p != 0 && (flying || p < 0)) pitch += p * pitchSpeed * dt;
        else pitch = Mathf.MoveTowards(pitch, 0, levelOutSpeed * dt);
        pitch = Mathf.Clamp(pitch, flying ? -maxPitch : -maxPitch * lift, flying ? maxPitch : 0f);

        // Bank and turn; wings level out by themselves. Slow ground steering on the runway.
        bank = Mathf.MoveTowards(bank, r * maxBank * (flying ? 1f : 0f), rollSpeed * dt);
        float steer = flying ? bank / maxBank : r * 0.5f * Mathf.Clamp01(speed / 5f);
        yaw += steer * turnRate * dt;

        Quaternion rot = Quaternion.Euler(-pitch, yaw, 0);
        rb.MoveRotation(rot);
        float sink = Mathf.Lerp(7f, 0f, lift);
        rb.linearVelocity = rot * Vector3.forward * speed + Vector3.down * sink;

        if (gm) gm.speedValue = speed;
        if (transform.position.y < waterLevel + 0.2f && gm) gm.Lose();
    }

    void Update()
    {
        if (visual) visual.localRotation = Quaternion.Euler(0, 0, -bank);

        // Wheels spin with speed; gear folds up high in the air and comes back down near the ground.
        foreach (var w in wheels) if (w) w.Rotate(Vector3.up, speed / Mathf.Max(0.05f, wheelRadius) * Mathf.Rad2Deg * Time.deltaTime, Space.Self);
        if (landingGear)
        {
            bool up = transform.position.y > groundY + gearUpHeight;
            gearScale = Mathf.MoveTowards(gearScale, up ? 0f : 1f, Time.deltaTime * 1.2f);
            landingGear.localScale = new Vector3(1f, gearScale, 1f);
            landingGear.gameObject.SetActive(gearScale > 0.02f);
        }
    }
}
