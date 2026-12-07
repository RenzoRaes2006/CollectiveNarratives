using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// In-game menu, in every scene (made at startup, survives scene loads).
// Menu button on the left controller (Editor: M) opens or closes it. While open:
//   A / X (Editor: Enter)      = new game: end the session and load the first scene again (tutorial, new code)
//   B / Y (Editor: Backspace)  = quit the app
// HomeTogetherGame opens it by itself after the end screen.
// The panel sits on the caption layer: the player sees it, the audience on the big screen does not.
public class GameMenu : MonoBehaviour
{
    static GameMenu instance;

    InputAction menuAction, newGameAction, quitAction;
    GameObject panel;
    bool open, busy;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        if (instance != null) return;
        var go = new GameObject("Game menu");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<GameMenu>();
    }

    public static void Open() { if (instance != null) instance.SetOpen(true); }

    void Awake()
    {
        menuAction = new InputAction("Menu", InputActionType.Button);
        menuAction.AddBinding("<XRController>{LeftHand}/menuButton");
        menuAction.AddBinding("<XRController>{LeftHand}/menu");
        menuAction.AddBinding("<Keyboard>/m");
        newGameAction = new InputAction("New game", InputActionType.Button);
        newGameAction.AddBinding("<XRController>{RightHand}/primaryButton");
        newGameAction.AddBinding("<XRController>{LeftHand}/primaryButton");
        newGameAction.AddBinding("<Keyboard>/enter");
        quitAction = new InputAction("Quit", InputActionType.Button);
        quitAction.AddBinding("<XRController>{RightHand}/secondaryButton");
        quitAction.AddBinding("<XRController>{LeftHand}/secondaryButton");
        quitAction.AddBinding("<Keyboard>/backspace");
        menuAction.Enable();
        newGameAction.Enable();
        quitAction.Enable();
        BuildPanel();
        SetOpen(false);
    }

    void OnDestroy()
    {
        menuAction?.Dispose();
        newGameAction?.Dispose();
        quitAction?.Dispose();
    }

    void SetOpen(bool on)
    {
        open = on;
        panel.SetActive(on);
        if (on) PlaceInFront(true);
    }

    void Update()
    {
        if (busy) return;
        if (menuAction.WasPressedThisFrame()) SetOpen(!open);
        if (!open) return;
        PlaceInFront(false);
        if (newGameAction.WasPressedThisFrame()) StartCoroutine(NewGame());
        else if (quitAction.WasPressedThisFrame()) Quit();
    }

    IEnumerator NewGame()
    {
        busy = true;
        SetText("Starting a new game...");
        var session = FindFirstObjectByType<SessionClient>();
        if (session != null)
        {
            // End the session so the big screen and the phones stop; give up after 3 s (no network).
            bool done = false;
            var end = StartCoroutine(EndThen(session, () => done = true));
            for (float until = Time.unscaledTime + 3f; !done && Time.unscaledTime < until;) yield return null;
            if (!done) StopCoroutine(end);
            // The tutorial carries the session object over to the game scene: remove it, the tutorial makes a new one.
            if (session != null && session.gameObject.scene.buildIndex < 0) Destroy(session.gameObject);
        }
        Time.timeScale = 1f;
        DesktopTestRig.Frozen = false;
        SetOpen(false);
        SetText(null);
        busy = false;
        SceneManager.LoadScene(0);
    }

    static IEnumerator EndThen(SessionClient session, System.Action done)
    {
        yield return session.EndSession();
        done();
    }

    static void Quit()
    {
        Debug.Log("[Menu] Quit");
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // ---------- Panel ----------

    Text body;
    const string Options =
#if UNITY_EDITOR
        "A / X  (Enter)      New game\nB / Y  (Backspace)  Quit\n\nMenu button (M) = close";
#else
        "A / X   New game\nB / Y   Quit\n\nMenu button = close";
#endif

    void SetText(string text) => body.text = text ?? Options;

    void BuildPanel()
    {
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        panel = new GameObject("Menu panel", typeof(Canvas));
        panel.transform.SetParent(transform, false);
        panel.layer = PlayerViewStreamer.CaptionLayer;
        var canvas = panel.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 900;
        var rt = (RectTransform)panel.transform;
        rt.sizeDelta = new Vector2(600, 360);
        rt.localScale = Vector3.one * 0.001f; // 60 x 36 cm

        var bg = new GameObject("Background", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        bg.transform.SetParent(panel.transform, false);
        bg.rectTransform.sizeDelta = rt.sizeDelta;
        bg.color = new Color(0f, 0f, 0f, 0.85f);
        bg.raycastTarget = false;

        Label(font, "Home Together", 56, new Vector2(0, 120), FontStyle.Bold);
        body = Label(font, Options, 34, new Vector2(0, -40), FontStyle.Normal);
        foreach (Transform t in panel.transform) t.gameObject.layer = panel.layer;
    }

    Text Label(Font font, string text, int size, Vector2 pos, FontStyle style)
    {
        var t = new GameObject("Text", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        t.transform.SetParent(panel.transform, false);
        t.rectTransform.sizeDelta = new Vector2(560, 220);
        t.rectTransform.anchoredPosition = pos;
        t.font = font;
        t.fontSize = size;
        t.fontStyle = style;
        t.alignment = TextAnchor.MiddleCenter;
        t.color = Color.white;
        t.text = text;
        t.raycastTarget = false;
        return t;
    }

    // 80 cm in front of the eyes, at eye height; follows the head softly so it stays in view.
    void PlaceInFront(bool snap)
    {
        var cam = Camera.main;
        if (cam == null) return;
        var head = cam.transform;
        var forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
        if (forward.sqrMagnitude < 0.01f) forward = head.up;
        forward.Normalize();
        var target = head.position + forward * 0.8f;
        var t = panel.transform;
        t.position = snap ? target : Vector3.Lerp(t.position, target, 1f - Mathf.Exp(-4f * Time.unscaledDeltaTime));
        t.rotation = Quaternion.LookRotation(t.position - head.position, Vector3.up);
    }
}
