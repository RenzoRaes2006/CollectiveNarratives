using System.Collections;
using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// In-game menu, in every scene (made at startup, survives scene loads).
// Menu button on the left controller (Editor: M) opens or closes it. While open:
//   lower buttons A / X (Editor: Enter) = new game: end the session and load the first scene again (tutorial, new code)
//   upper buttons B / Y (Editor: Backspace) = quit the app
// HomeTogetherGame opens it by itself after the end screen.
// The buttons light up on the controllers themselves (green = new game, red = quit), for people new to VR.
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
        ShowMarkers(on);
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

    static readonly Color NewGameColor = new Color(0.25f, 0.85f, 0.35f);
    static readonly Color QuitColor = new Color(0.95f, 0.3f, 0.25f);

    Text status;
    GameObject rows;
    Font font;
    Sprite dot;

    const string Footer = "Menu button = close";

    // null = the normal menu; otherwise only this message (e.g. while a new game loads).
    void SetText(string text)
    {
        rows.SetActive(text == null);
        status.text = text ?? Footer;
    }

    void BuildPanel()
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        dot = MakeDot();
        panel = new GameObject("Menu panel", typeof(Canvas));
        panel.transform.SetParent(transform, false);
        var canvas = panel.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = short.MaxValue; // above the tutorial sign and captions
        var rt = (RectTransform)panel.transform;
        rt.sizeDelta = new Vector2(600, 440);
        rt.localScale = Vector3.one * 0.001f; // 60 x 44 cm

        var bg = Box(panel.transform, Vector2.zero, rt.sizeDelta, Color.black);
        // Opaque material: it writes depth, so the tutorial sign or captions behind it cannot shine through.
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit != null)
        {
            bg.material = new Material(lit);
            bg.material.SetColor("_BaseColor", Color.black);
            bg.material.SetFloat("_Smoothness", 0f);
        }
        Label(panel.transform, "Home Together", 56, new Vector2(0, 170), new Vector2(560, 80), TextAnchor.MiddleCenter, FontStyle.Bold);
        rows = new GameObject("Rows", typeof(RectTransform));
        rows.transform.SetParent(panel.transform, false);
        Label(rows.transform, "Press a glowing button\non your controller", 30, new Vector2(0, 85), new Vector2(560, 80), TextAnchor.MiddleCenter, FontStyle.Normal);
        Row("New game", -10f, NewGameColor);
        Row("Quit", -100f, QuitColor);
        status = Label(panel.transform, Footer, 22, new Vector2(0, -185), new Vector2(560, 60), TextAnchor.MiddleCenter, FontStyle.Normal);
        status.color = new Color(0.75f, 0.75f, 0.78f);
        foreach (var t in panel.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = PlayerViewStreamer.CaptionLayer;
    }

    void Row(string text, float y, Color color)
    {
        Box(rows.transform, new Vector2(-130, y), new Vector2(60, 60), color).sprite = dot;
        Label(rows.transform, text, 48, new Vector2(80, y), new Vector2(300, 80), TextAnchor.MiddleLeft, FontStyle.Bold);
    }

    // ---------- Glowing buttons on the controllers ----------

    readonly List<GripHint> markers = new List<GripHint>();

    // Made fresh each time: a new scene brings a new rig.
    void ShowMarkers(bool on)
    {
        foreach (var m in markers) if (m != null) Destroy(m.gameObject);
        markers.Clear();
        if (!on) return;
        var origin = FindFirstObjectByType<XROrigin>();
        if (origin == null) return;
        foreach (var c in origin.GetComponentsInChildren<Transform>(true))
        {
            float side = c.name == "Left Controller" ? -1f : c.name == "Right Controller" ? 1f : 0f;
            if (side == 0f) continue;
            Marker(c, "Button_A", "NEW GAME", NewGameColor, side, -0.015f); // A on the right, X on the left
            Marker(c, "Button_B", "QUIT", QuitColor, side, 0.045f);         // B on the right, Y on the left
        }
    }

    void Marker(Transform controller, string button, string text, Color color, float side, float up)
    {
        Renderer part = null;
        foreach (var r in controller.GetComponentsInChildren<Renderer>(true)) if (r.name == button) { part = r; break; }
        if (part == null) return;
        var go = new GameObject(text + " button");
        go.SetActive(false); // set the fields before GripHint builds itself
        go.transform.SetParent(controller, false);
        go.transform.position = part.bounds.size != Vector3.zero ? part.bounds.center : part.transform.position;
        var hint = go.AddComponent<GripHint>();
        hint.text = text;
        hint.color = color;
        hint.size = 0.016f; // the buttons are only 1.5 cm apart
        hint.labelOffset = new Vector3(side * (0.04f + 0.009f * text.Length), up, 0f); // outside the controller, longer words further out
        go.SetActive(true);
        hint.SetVisible(true);
        foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = PlayerViewStreamer.CaptionLayer;
        markers.Add(hint);
    }

    // Round sprite made in code: the built-in UI knob sprite is editor-only.
    static Sprite MakeDot()
    {
        const int n = 64;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(n / 2f - d)));
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
    }

    static Image Box(Transform parent, Vector2 pos, Vector2 size, Color color)
    {
        var img = new GameObject("Box", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        img.transform.SetParent(parent, false);
        img.rectTransform.anchoredPosition = pos;
        img.rectTransform.sizeDelta = size;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    Text Label(Transform parent, string text, int size, Vector2 pos, Vector2 box, TextAnchor align, FontStyle style)
    {
        var t = new GameObject("Text", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        t.transform.SetParent(parent, false);
        t.rectTransform.sizeDelta = box;
        t.rectTransform.anchoredPosition = pos;
        t.font = font;
        t.fontSize = size;
        t.fontStyle = style;
        t.alignment = align;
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
