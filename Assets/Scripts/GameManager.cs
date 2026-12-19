using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Central game state: timer, win/lose, rings, restart (R), HUD.
public class GameManager : MonoBehaviour
{
    public static GameManager I;

    [Header("Timer")]
    [Tooltip("0 = no limit. Otherwise you lose when the timer reaches this many seconds.")]
    public float timeLimit = 0f;
    [Tooltip("Show the timer counting down from Start Time instead of up.")]
    public bool countDown = false;
    public float startTime = 60f;

    [Header("Rings (aircraft)")]
    public bool showRings = false;
    public int ringsPassed = 0;
    public List<Ring> rings = new List<Ring>();

    [Header("Input")]
    public Key restartKey = Key.R;

    [Header("HUD (set by the active vehicle)")]
    public string controlsHint = "";
    public bool showSpeed;
    public float speedValue;

    [Header("State (read only)")]
    public bool started, over, won;
    public float elapsed;

    string banner = "";
    string sub = "";
    float bannerAlpha;
    GUIStyle big, mid, small, timerStyle;
    Texture2D white;

    public int TotalRings => rings.Count;

    void Awake()
    {
        I = this;
        rings.Sort((a, b) => a.ringIndex.CompareTo(b.ringIndex));
    }

    void Start() { RefreshRings(); }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb != null && kb[restartKey].wasPressedThisFrame) Restart();

        if (started && !over)
        {
            elapsed += Time.deltaTime;
            if (countDown && elapsed >= startTime) Lose("TIME UP");
            else if (!countDown && timeLimit > 0 && elapsed >= timeLimit) Lose("TIME UP");
        }
        if (over) bannerAlpha = Mathf.MoveTowards(bannerAlpha, 1f, Time.deltaTime / 0.3f);
    }

    public void StartTimer() { if (!started && !over) started = true; }

    readonly HashSet<Ring> passed = new HashSet<Ring>();

    // Any ring counts once, in any order. The final ring always wins, even if others were skipped.
    public void RingPassed(Ring r)
    {
        if (over || passed.Contains(r)) return;
        passed.Add(r);
        ringsPassed = passed.Count;
        RefreshRings();
        if (r.isFinalRing || ringsPassed >= TotalRings) Win();
    }

    public void RefreshRings()
    {
        Ring next = null;
        foreach (var r in rings) if (r && !passed.Contains(r) && !r.isFinalRing) { next = r; break; }
        foreach (var r in rings)
        {
            if (!r) continue;
            if (passed.Contains(r)) r.SetState(Ring.State.Passed);
            else if (r == next || (next == null && r.isFinalRing)) r.SetState(Ring.State.Next);
            else r.SetState(Ring.State.Waiting);
        }
    }

    public void Win()
    {
        if (over) return;
        over = true; won = true;
        banner = "YOU WIN";
        sub = "Time: " + Format(elapsed) + "\nPress R to restart";
    }

    public void Lose(string why = "YOU LOSE")
    {
        if (over) return;
        over = true; won = false;
        banner = why == "TIME UP" ? "YOU LOSE - TIME UP" : "YOU LOSE";
        sub = "Time: " + Format(elapsed) + "\nPress R to restart";
    }

    public static void Restart()
    {
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public static string Format(float t)
    {
        t = Mathf.Max(0, t);
        int m = (int)(t / 60f);
        return m.ToString("00") + ":" + (t - m * 60).ToString("00.00");
    }

    void InitStyles()
    {
        if (big != null) return;
        white = Texture2D.whiteTexture;
        big = new GUIStyle(GUI.skin.label) { fontSize = 64, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        mid = new GUIStyle(GUI.skin.label) { fontSize = 26, alignment = TextAnchor.MiddleCenter };
        small = new GUIStyle(GUI.skin.label) { fontSize = 18 };
        timerStyle = new GUIStyle(GUI.skin.label) { fontSize = 36, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        big.normal.textColor = mid.normal.textColor = small.normal.textColor = timerStyle.normal.textColor = Color.white;
    }

    void Shadowed(Rect r, string text, GUIStyle s)
    {
        var c = s.normal.textColor;
        s.normal.textColor = new Color(0, 0, 0, 0.6f * c.a);
        GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), text, s);
        s.normal.textColor = c;
        GUI.Label(r, text, s);
    }

    void OnGUI()
    {
        if (ModeSelector.MenuOpen) return;
        InitStyles();
        float w = Screen.width, h = Screen.height;

        // Timer
        float shown = countDown ? startTime - elapsed : elapsed;
        GUI.color = new Color(0, 0, 0, 0.35f);
        GUI.DrawTexture(new Rect(w / 2 - 110, 12, 220, 54), white);
        GUI.color = Color.white;
        Shadowed(new Rect(w / 2 - 110, 12, 220, 54), Format(shown), timerStyle);

        if (showRings) Shadowed(new Rect(w - 230, 20, 210, 40), "Rings: " + ringsPassed + " / " + TotalRings, mid);
        Shadowed(new Rect(16, h - 40, 900, 30), "R - Restart" + (ModeSelector.Exists ? "    Esc - Menu    1 Boat / 2 Aircraft" : ""), small);
        if (!string.IsNullOrEmpty(controlsHint)) Shadowed(new Rect(16, h - 68, 900, 30), controlsHint, small);
        if (showSpeed) Shadowed(new Rect(16, 20, 300, 40), "Speed: " + Mathf.RoundToInt(speedValue * 3.6f) + " km/h", mid);

        if (over)
        {
            Color band = won ? new Color(0.1f, 0.65f, 0.25f, 0.85f * bannerAlpha) : new Color(0.8f, 0.1f, 0.1f, 0.85f * bannerAlpha);
            GUI.color = band;
            GUI.DrawTexture(new Rect(0, h / 2 - 110, w, 220), white);
            GUI.color = new Color(1, 1, 1, bannerAlpha);
            Shadowed(new Rect(0, h / 2 - 95, w, 90), banner, big);
            Shadowed(new Rect(0, h / 2 + 5, w, 90), sub, mid);
            GUI.color = Color.white;
        }
    }
}
