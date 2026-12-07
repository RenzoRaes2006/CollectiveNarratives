using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Ondertitels voor de gesprekken in Home Together: Marley aan de telefoon, het antwoordapparaat en Marley achter
/// haar deur. Zelfde stijl als de verteller in de tutorial (witte cursieve filmondertitel, laag in je zicht, volgt je
/// blik traag). De zinnen lopen mee met de opname (AudioSource.time); zonder opname lopen ze op de klok.
/// De teksten en tijden staan in de Inspector van HomeTogetherGame (Ondertitels).
/// </summary>
public class CallSubtitles : MonoBehaviour
{
    [Serializable]
    public class Line
    {
        [Tooltip("Begin (seconden in de opname).")] public float start;
        [Tooltip("Einde (seconden in de opname).")] public float end;
        [TextArea(1, 3)] public string text;

        public Line() { }
        public Line(float start, float end, string text) { this.start = start; this.end = end; this.text = text; }
    }

    const float Distance = 1.6f, MinDistance = 0.5f, Below = 0.32f, Follow = 3f, FadeIn = 0.15f, FadeOutTime = 0.35f;

    static CallSubtitles instance;

    Transform caption;
    CanvasGroup group;
    Text line;
    float targetAlpha;
    Coroutine running;

    static CallSubtitles Instance
    {
        get
        {
            if (instance == null) instance = new GameObject("Ondertitels gesprek").AddComponent<CallSubtitles>();
            return instance;
        }
    }

    /// <summary>
    /// Toont de zinnen terwijl 'source' speelt. Is 'source' null (geen opname), dan lopen ze op de klok.
    /// Een nieuwe aanroep vervangt de vorige.
    /// </summary>
    public static void Play(AudioSource source, Line[] lines)
    {
        if (lines == null || lines.Length == 0) return;
        var s = Instance;
        s.Build();
        if (s.running != null) s.StopCoroutine(s.running);
        s.running = s.StartCoroutine(s.Run(source, lines));
    }

    /// <summary>Korte hint in dezelfde stijl (bv. "Hold the receiver to your ear").</summary>
    public static void Hint(string text, float seconds)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        Play(null, new[] { new Line(0f, seconds, text) });
    }

    public static void Stop()
    {
        if (instance == null) return;
        if (instance.running != null) instance.StopCoroutine(instance.running);
        instance.running = null;
        instance.targetAlpha = 0f;
        instance.SendToScreen(null);
    }

    IEnumerator Run(AudioSource source, Line[] lines)
    {
        bool hadSource = source != null;
        float t0 = Time.time, last = 0f;
        foreach (var l in lines) if (l != null) last = Mathf.Max(last, l.end);

        while (true)
        {
            float t;
            if (hadSource)
            {
                // De opname is klaar (of het geluid is opgeruimd): stoppen.
                if (source == null || (!source.isPlaying && Time.time - t0 > 0.2f)) break;
                t = source.time;
            }
            else
            {
                t = Time.time - t0;
                if (t > last) break;
            }

            string text = null;
            foreach (var l in lines)
                if (l != null && t >= l.start && t < l.end) { text = l.text; break; }

            if (!string.IsNullOrEmpty(text))
            {
                line.text = text;
                targetAlpha = 1f;
            }
            else targetAlpha = 0f;
            SendToScreen(text);
            yield return null;
        }
        targetAlpha = 0f;
        SendToScreen(null);
        running = null;
    }

    /// <summary>True while subtitles or a hint are on screen.</summary>
    public static bool Busy => instance != null && instance.running != null;

    string sent = "";
    SessionClient session;

    /// <summary>The big screen shows the same line ("sub:&lt;text&gt;"), and clears it ("sub:") when it disappears here.</summary>
    void SendToScreen(string text)
    {
        text ??= "";
        if (text == sent) return;
        sent = text;
        if (session == null) session = FindFirstObjectByType<SessionClient>();
        if (session != null && session.Connected && !string.IsNullOrEmpty(session.Code)) session.StartCoroutine(session.Cue("sub:" + text));
    }

    void LateUpdate()
    {
        if (caption == null) return;
        float speed = 1f / (targetAlpha > group.alpha ? FadeIn : FadeOutTime);
        group.alpha = Mathf.MoveTowards(group.alpha, targetAlpha, speed * Time.deltaTime);

        var head = Story.Head;
        if (head == null && Camera.main != null) head = Camera.main.transform;
        if (head == null) return;
        var flat = Vector3.ProjectOnPlane(head.forward, Vector3.up);
        if (flat.sqrMagnitude < 0.01f) flat = Vector3.ProjectOnPlane(head.up, Vector3.up);
        flat.Normalize();
        // Staat er een muur voor je, dan komt de tekst dichterbij (en kleiner): hij verdwijnt nooit in de muur.
        float dist = Distance;
        if (Physics.Raycast(head.position, flat, out var hit, Distance + 0.3f, ~0, QueryTriggerInteraction.Ignore))
            dist = Mathf.Clamp(hit.distance - 0.2f, MinDistance, Distance);
        float k = dist / Distance;
        caption.localScale = Vector3.one * (0.001f * k);
        var target = head.position + flat * dist + Vector3.down * (Below * k);
        bool hidden = group.alpha <= 0.01f;
        caption.position = hidden ? target : Vector3.Lerp(caption.position, target, 1f - Mathf.Exp(-Follow * Time.deltaTime));
        caption.rotation = Quaternion.LookRotation(caption.position - head.position, Vector3.up);
    }

    void Build()
    {
        if (caption != null) return;
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var go = new GameObject("Ondertitel", typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
        go.transform.SetParent(transform, false);
        go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        go.GetComponent<Canvas>().sortingOrder = 100;
        go.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 4;
        group = go.GetComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;
        var rt = (RectTransform)go.transform;
        rt.sizeDelta = new Vector2(1300, 360);
        rt.localScale = Vector3.one * 0.001f;
        caption = go.transform;

        line = new GameObject("Tekst", typeof(RectTransform), typeof(Text), typeof(Shadow)).GetComponent<Text>();
        line.transform.SetParent(caption, false);
        line.font = font;
        line.fontSize = 58;
        line.fontStyle = FontStyle.Italic;
        line.supportRichText = true;
        line.color = new Color(1f, 0.97f, 0.9f);
        line.alignment = TextAnchor.MiddleCenter;
        line.horizontalOverflow = HorizontalWrapMode.Wrap;
        line.verticalOverflow = VerticalWrapMode.Overflow;
        line.raycastTarget = false;
        var shadow = line.GetComponent<Shadow>(); // leesbaar tegen lichte muren zonder bord erachter
        shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
        shadow.effectDistance = new Vector2(3f, -3f);
        line.rectTransform.sizeDelta = new Vector2(1300, 240);

        // Zelfde laag als de tutorial-ondertitels: zichtbaar in de bril, niet in de stream naar het grote scherm.
        foreach (var t in caption.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = PlayerViewStreamer.CaptionLayer;
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }
}
