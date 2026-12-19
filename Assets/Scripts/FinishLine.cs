using UnityEngine;

// Trigger box at the end of the boat course.
public class FinishLine : MonoBehaviour
{
    void OnTriggerEnter(Collider other)
    {
        if (other.GetComponentInParent<BoatController>() && GameManager.I) GameManager.I.Win();
    }
}
