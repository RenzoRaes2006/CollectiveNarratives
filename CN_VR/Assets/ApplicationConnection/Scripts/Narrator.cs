using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Verteller van de tutorial. Speelt een opname uit Resources/TutorialVoice/<naam> en toont dezelfde zin als
// filmondertitel: witte cursieve tekst zonder bord, laag in je zicht, die je blik traag volgt en zacht in- en uitfadet.
// Zonder opname blijft de ondertitel een geschatte tijd staan.
// 2D-geluid: de stem klinkt "in je hoofd", niet vanuit een plek op straat.
public class Narrator : MonoBehaviour
{
    const float Distance = 1.8f, MinDistance = 0.6f, Below = 0.3f, Follow = 2.5f, FadeIn = 0.25f, FadeOutTime = 0.5f;

    AudioSource audioSource;
    bool skip;
    readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();

    Transform caption;
    CanvasGroup group;
    Text line, info;
    float targetAlpha;

    void Awake()
    {
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.spatialBlend = 0f;
        audioSource.playOnAwake = false;
    }

    // Hoe lang een zin blijft staan: de opname + een korte pauze, of een schatting op basis van de tekst.
    public static float Duration(AudioClip clip, string text) =>
        clip != null ? clip.length + 0.4f : 1.5f + 0.06f * text.Length;

    public IEnumerator Say(string clipName, string text)
    {
        skip = false;
        Build();
        line.text = text;
        targetAlpha = 1f;
        var clip = Load(clipName);
        if (clip != null) audioSource.PlayOneShot(clip);
        float until = Time.time + Duration(clip, text);
        while (Time.time < until && !skip) yield return null;
        if (skip) audioSource.Stop();
        skip = false;
        targetAlpha = 0f; // de volgende Say zet hem meteen weer aan
    }

    // Klein regeltje onder de ondertitel (bv. het aantal kijkers). Leeg = niets.
    public void SetInfo(string text)
    {
        Build();
        info.text = text;
    }

    // Huidige zin meteen afbreken (Editor: N).
    public void Skip() => skip = true;

    public void Stop()
    {
        skip = false;
        if (audioSource != null) audioSource.Stop();
        targetAlpha = 0f;
        if (info != null) info.text = "";
    }

    void LateUpdate()
    {
        if (caption == null) return;
        float speed = 1f / (targetAlpha > group.alpha ? FadeIn : FadeOutTime);
        group.alpha = Mathf.MoveTowards(group.alpha, targetAlpha, speed * Time.deltaTime);

        var cam = Camera.main;
        if (cam == null) return;
        var flat = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
        if (flat.sqrMagnitude < 0.01f) flat = Vector3.ProjectOnPlane(cam.transform.up, Vector3.up); // recht naar boven/beneden kijken
        flat.Normalize();
        // Staat er een muur of deur voor je, dan komt de tekst dichterbij (en kleiner): hij verdwijnt nooit in de muur.
        float dist = Distance;
        if (Physics.Raycast(cam.transform.position, flat, out var hit, Distance + 0.3f, ~0, QueryTriggerInteraction.Ignore))
            dist = Mathf.Clamp(hit.distance - 0.25f, MinDistance, Distance);
        float k = dist / Distance; // zelfde grootte in beeld op elke afstand
        caption.localScale = Vector3.one * (0.001f * k);
        var target = cam.transform.position + flat * dist + Vector3.down * (Below * k);
        // Volgt traag: draai je hoofd snel, dan zweeft de tekst mee in plaats van vast te plakken.
        bool hidden = group.alpha <= 0.01f;
        caption.position = hidden ? target : Vector3.Lerp(caption.position, target, 1f - Mathf.Exp(-Follow * Time.deltaTime));
        caption.rotation = Quaternion.LookRotation(caption.position - cam.transform.position, Vector3.up);
    }

    void Build()
    {
        if (caption != null) return;
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var go = new GameObject("Ondertitel", typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
        go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        go.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 4; // scherpere tekst
        group = go.GetComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        var rt = (RectTransform)go.transform;
        rt.sizeDelta = new Vector2(1400, 400);
        rt.localScale = Vector3.one * 0.001f; // 1,4 m breed op 1,8 m afstand
        caption = go.transform;

        line = Label(caption, font, 64, FontStyle.Italic, new Color(1f, 0.97f, 0.9f), new Vector2(0, 40), new Vector2(1400, 260));
        info = Label(caption, font, 40, FontStyle.Normal, new Color(1f, 0.85f, 0.5f, 0.9f), new Vector2(0, -150), new Vector2(1400, 80));
    }

    static Text Label(Transform parent, Font font, int size, FontStyle style, Color color, Vector2 pos, Vector2 box)
    {
        var t = new GameObject("Tekst", typeof(RectTransform), typeof(Text), typeof(Shadow)).GetComponent<Text>();
        t.transform.SetParent(parent, false);
        t.font = font;
        t.fontSize = size;
        t.fontStyle = style;
        t.color = color;
        t.alignment = TextAnchor.MiddleCenter;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        var shadow = t.GetComponent<Shadow>(); // leesbaar tegen lichte gevels zonder bord erachter
        shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
        shadow.effectDistance = new Vector2(3f, -3f);
        t.rectTransform.anchoredPosition = pos;
        t.rectTransform.sizeDelta = box;
        return t;
    }

    void OnDestroy()
    {
        if (caption != null) Destroy(caption.gameObject);
    }

    AudioClip Load(string clipName)
    {
        if (clips.TryGetValue(clipName, out var clip)) return clip;
        clip = Resources.Load<AudioClip>("TutorialVoice/" + clipName);
        if (clip == null) Debug.LogWarning("[Narrator] clip ontbreekt: " + clipName);
        clips[clipName] = clip; // ook null: de waarschuwing maar één keer
        return clip;
    }
}
