using UnityEngine;

// Smooth chase camera.
public class FollowCamera : MonoBehaviour
{
    public Transform target;
    public Vector3 offset = new Vector3(0, 3, -8);
    public float lookAhead = 6f;
    public float smooth = 5f;
    [Tooltip("Follow the target's pitch too (aircraft).")]
    public bool followPitch = false;

    void LateUpdate()
    {
        if (!target) return;
        Quaternion rot = followPitch ? target.rotation : Quaternion.Euler(0, target.eulerAngles.y, 0);
        Vector3 want = target.position + rot * offset;
        transform.position = Vector3.Lerp(transform.position, want, 1f - Mathf.Exp(-smooth * Time.deltaTime));
        Vector3 look = target.position + rot * Vector3.forward * lookAhead;
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look - transform.position), 1f - Mathf.Exp(-smooth * 1.5f * Time.deltaTime));
    }

    public void SnapTo(Transform t, Vector3 newOffset, bool pitch)
    {
        target = t; offset = newOffset; followPitch = pitch;
        Quaternion rot = Quaternion.Euler(0, t.eulerAngles.y, 0);
        transform.position = t.position + rot * offset;
        transform.rotation = Quaternion.LookRotation(t.position + rot * Vector3.forward * lookAhead - transform.position);
    }
}
