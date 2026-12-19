using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Combined scene: press 1 for boat, 2 for aircraft. R keeps the choice, M/Esc returns to the menu.
public class ModeSelector : MonoBehaviour
{
    public GameObject boatMission;
    public GameObject aircraftMission;
    public FollowCamera followCamera;
    public Transform boatPlayer, aircraftPlayer;
    public Vector3 boatCamOffset = new Vector3(0, 3, -8);
    public Vector3 planeCamOffset = new Vector3(0, 4, -13);
    public float menuOrbitSpeed = 6f;

    static int chosen = -1;            // survives R restarts
    public static bool MenuOpen { get; private set; }
    public static bool Exists { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { chosen = -1; MenuOpen = false; Exists = false; }

    GUIStyle title, opt;
    float orbit;

    void Awake() { Exists = true; }
    void OnDestroy() { Exists = false; MenuOpen = false; }

    void Start()
    {
        if (chosen >= 0) Apply(chosen);
        else
        {
            MenuOpen = true;
            boatMission.SetActive(false);
            aircraftMission.SetActive(false);
            if (followCamera) followCamera.enabled = false;
        }
    }

    void Apply(int mode)
    {
        chosen = mode; MenuOpen = false;
        boatMission.SetActive(mode == 0);
        aircraftMission.SetActive(mode == 1);
        var gm = GameManager.I;
        if (gm) { gm.showRings = mode == 1; gm.RefreshRings(); }
        if (followCamera)
        {
            followCamera.enabled = true;
            if (mode == 0) followCamera.SnapTo(boatPlayer, boatCamOffset, false);
            else followCamera.SnapTo(aircraftPlayer, planeCamOffset, true);
        }
    }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb == null) return;
        if (MenuOpen)
        {
            if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) Apply(0);
            else if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) Apply(1);
            else if (followCamera)
            {
                orbit += menuOrbitSpeed * Time.deltaTime;
                Vector3 center = new Vector3(0, 0, 110);
                followCamera.transform.position = center + Quaternion.Euler(0, orbit, 0) * new Vector3(0, 45, -120);
                followCamera.transform.LookAt(center + Vector3.up * 8);
            }
        }
        else if (kb.escapeKey.wasPressedThisFrame || kb.mKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame)
        {
            chosen = -1;                       // back to the choose-your-ride menu
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
        else if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) SwitchTo(0);
        else if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) SwitchTo(1);
    }

    // Jump straight to the other mission without opening the menu.
    void SwitchTo(int mode)
    {
        chosen = mode;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    void OnGUI()
    {
        if (!MenuOpen) return;
        if (title == null)
        {
            title = new GUIStyle(GUI.skin.label) { fontSize = 56, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            opt = new GUIStyle(GUI.skin.label) { fontSize = 30, alignment = TextAnchor.MiddleCenter };
            title.normal.textColor = opt.normal.textColor = Color.white;
        }
        float w = Screen.width, h = Screen.height;
        GUI.color = new Color(0, 0, 0, 0.45f);
        GUI.DrawTexture(new Rect(w / 2 - 300, h / 2 - 150, 600, 300), Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(0, h / 2 - 130, w, 80), "CHOOSE YOUR RIDE", title);
        GUI.Label(new Rect(0, h / 2 - 30, w, 50), "Press 1  -  Boat", opt);
        GUI.Label(new Rect(0, h / 2 + 30, w, 50), "Press 2  -  Aircraft", opt);
        GUI.Label(new Rect(0, h / 2 + 90, w, 40), "Esc during play brings you back here", GUI.skin.label);
    }
}
