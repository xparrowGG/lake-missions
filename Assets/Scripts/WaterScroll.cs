using UnityEngine;

// Scrolls the water normal map so the lake looks alive.
public class WaterScroll : MonoBehaviour
{
    public Vector2 speed = new Vector2(0.01f, 0.006f);
    Material mat;

    void Start() { mat = GetComponent<Renderer>().material; }

    void Update()
    {
        if (!mat) return;
        Vector2 o = speed * Time.time;
        mat.SetTextureOffset("_BumpMap", o);
        mat.SetTextureOffset("_BaseMap", o * 0.5f);
    }
}
