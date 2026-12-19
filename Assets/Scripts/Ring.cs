using UnityEngine;

// A ring the plane flies through. Trigger collider in the hole, solid frame around it.
public class Ring : MonoBehaviour
{
    public enum State { Waiting, Next, Passed }
    [Tooltip("Order to fly through: 0, 1, 2...")]
    public int ringIndex;
    [Tooltip("Flying through this ring wins the game.")]
    public bool isFinalRing;
    public Renderer frame;
    public Color waitingColor = new Color(0.95f, 0.45f, 0.1f);
    public Color nextColor = new Color(0.2f, 1f, 0.4f);
    public Color passedColor = new Color(0.45f, 0.45f, 0.45f);
    public Color finalColor = new Color(1f, 0.8f, 0.1f);

    MaterialPropertyBlock mpb;

    public void SetState(State s)
    {
        if (!frame) return;
        if (mpb == null) mpb = new MaterialPropertyBlock();
        Color c = s == State.Passed ? passedColor : s == State.Next ? (isFinalRing ? finalColor : nextColor) : (isFinalRing ? finalColor * 0.8f : waitingColor);
        float glow = s == State.Next ? 2.5f : 0f;
        frame.GetPropertyBlock(mpb);
        mpb.SetColor("_BaseColor", c);
        mpb.SetColor("_EmissionColor", c * glow);
        frame.SetPropertyBlock(mpb);
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.GetComponentInParent<AircraftController>() && GameManager.I) GameManager.I.RingPassed(this);
    }
}
