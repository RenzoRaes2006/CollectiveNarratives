using UnityEngine;
using UnityEngine.UI;

// Gloeiende pijl boven Kevins huis: wijst naar beneden, deint zacht op en neer en draait altijd naar de speler.
// Onverlicht (UI), dus goed zichtbaar in het donker. Zet dit object boven de voordeur.
public class HomeArrow : MonoBehaviour
{
    public Color color = new Color(1f, 0.82f, 0.25f);
    [Tooltip("Hoogte van de pijl in meter")] public float size = 1.2f;

    Transform arrow;
    Vector3 basePos;

    void Awake()
    {
        var go = new GameObject("Pijl", typeof(Canvas));
        go.transform.SetParent(transform, false);
        go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        var rt = (RectTransform)go.transform;
        rt.sizeDelta = new Vector2(100, 100);
        rt.localScale = Vector3.one * (size / 100f);
        var t = new GameObject("Tekst", typeof(RectTransform), typeof(Text), typeof(Outline)).GetComponent<Text>();
        t.transform.SetParent(go.transform, false);
        t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.text = "▼"; // ▼
        t.fontSize = 90;
        t.alignment = TextAnchor.MiddleCenter;
        t.color = color;
        t.raycastTarget = false;
        t.rectTransform.sizeDelta = rt.sizeDelta;
        t.GetComponent<Outline>().effectColor = new Color(0.4f, 0.2f, 0f, 0.8f);
        arrow = go.transform;
        basePos = arrow.localPosition;
    }

    void LateUpdate()
    {
        arrow.localPosition = basePos + Vector3.up * (Mathf.Sin(Time.time * 2.5f) * 0.15f);
        var cam = Camera.main;
        if (cam == null) return;
        var away = arrow.position - cam.transform.position;
        away.y = 0f; // rechtop blijven, alleen meedraaien rond de verticale as
        if (away.sqrMagnitude > 0.01f) arrow.rotation = Quaternion.LookRotation(away, Vector3.up);
    }
}
