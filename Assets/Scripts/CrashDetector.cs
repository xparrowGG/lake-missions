using UnityEngine;

// On the player vehicle: touching any solid collider that is not a SafeSurface = lose.
public class CrashDetector : MonoBehaviour
{
    [Tooltip("Ignore crashes for this many seconds after start.")]
    public float graceTime = 0.5f;

    void OnCollisionEnter(Collision c)
    {
        if (Time.timeSinceLevelLoad < graceTime) return;
        if (c.collider.GetComponentInParent<SafeSurface>()) return;
        if (GameManager.I) GameManager.I.Lose();
    }
}
