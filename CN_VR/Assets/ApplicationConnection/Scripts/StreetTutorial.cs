using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Tutorial op straat (tutorial_scene). ApplicationConnection zet eerst de code op bord 1 en roept Begin() aan
// zodra het grote scherm gekoppeld is. Daarna vertelt de verteller het verhaal en leert de speler ondertussen:
//   1. intro  2. rondkijken (links en rechts)  3. naar de voordeur lopen (linker stick)
//   4. de klink vastpakken (grip) en de deur opendoen  5. naar binnen lopen: fade, IsDone, de game start.
// Elke wachtstap is pas klaar als de speler de actie echt doet. Plan: docs/superpowers/specs/2026-11-30-tutorial-narrator-design.md
// Editor zonder bril: N = huidige zin of wachtstap overslaan.
public class StreetTutorial : Tutorial
{
    enum Step { Idle, Intro, Look, Walk, Door, Inside, Done }

    // De zinnen van de verteller (opname: Resources/TutorialVoice/<clip>), in volgorde van het storyboard.
    static readonly (string clip, string line)[] Lines =
    {
        ("tut_01_intro", "This is Kevin. Kevin is standing in the snow on Christmas Eve, which is already a questionable decision."),
        ("tut_02_you", "Oh, and Kevin is you. Congratulations."),
        ("tut_03_look", "Have a look around, Kevin. Turn your head to the left… and to the right."),
        ("tut_04_street", "Lovely street. Lights on every house. Every house except one. That dark one is yours."),
        ("tut_05_walk", "Kevin decides to go home. Kevin does this by pushing the left stick forward. Go on. Push it."),
        ("tut_06_lights", "Strange. The lights are off. Mum always leaves the lights on."),
        ("tut_07_door", "Reach for the door handle. Squeeze GRIP, the button under your middle finger, and pull the door open."),
        ("tut_08_creak", "The door creaks open. Nobody shouts hello."),
        ("tut_11_inside", "Step inside when you're ready."),
        ("tut_13_luck", "Good luck, Kevin. I hear there have been burglars in the neighbourhood."),
        ("tut_12_merry", "Merry Christmas, Kevin."),
    };

    public TutorialSign sign1;
    [Tooltip("Spullen bij de voordeur (loopzone); staan uit tot de speler het huis ziet")]
    public GameObject station2;
    public Narrator narrator;
    [Tooltip("Pijl boven het huis; staat aan van 'that dark one is yours' tot de deur open is")]
    public GameObject homeArrow;
    [Tooltip("De voordeur (VRDoor). Op slot tot de verteller zegt dat je hem mag openen.")]
    public VRDoor door;
    [Tooltip("Klink van de deur: blauw als je ernaar wijst")]
    [FormerlySerializedAs("box")] public ColorOnInteract handle;
    [Tooltip("Zo ver (graden) moet de deur open staan voor de stap 'deur openen' klaar is")]
    public float doorOpenAngle = 35f;
    [Tooltip("Zone voor de voordeur: de stap 'lopen' is klaar zodra het hoofd erin staat")]
    public Collider walkZone;
    public GripHint[] gripHints;
    [Tooltip("Zo ver (graden) moet de speler naar links en naar rechts kijken")]
    public float lookThreshold = 70f;
    [Header("Publiek: filmische shots op het grote scherm (leeg = zicht van de speler)")]
    public Transform shotStreet;
    public Transform shotHouse;
    public Transform shotDoor;

    Step step;
    float startYaw, minYaw, maxYaw;
    bool skipWait;
    Vector3 doorCenter;
    GameObject fade;

    public override TutorialSign Sign => sign1;
    // Voor de debug-overlay: stap en plek van het hoofd t.o.v. de start (x = zijwaarts, z = de straat in).
    public string StepName => Camera.main == null ? step.ToString()
        : $"{step}, head {transform.parent.InverseTransformPoint(Camera.main.transform.position):F1}";

    public static bool LookedAround(float minYaw, float maxYaw, float threshold = 70f) =>
        minYaw <= -threshold && maxYaw >= threshold;

    void Awake()
    {
        ExpandWallsAroundHouse(); // het huis binnen de loopruimte, zodat de speler naar binnen kan
        EnlargeDoorHandles();
        ResetTutorial();
    }

    /// <summary>
    /// De grijpzone van de klink zat net achter het deurblad: vanaf de straat raakte de straal eerst de deur zelf
    /// (test 06/12: deur op 2,00 m, klink op 2,08 m), dus aanwijzen en vastpakken lukte niet altijd (Renzo 06/12).
    /// De grijpzone wordt een blokje van 25 cm rond de klink, zodat hij aan beide kanten door het deurblad steekt.
    /// </summary>
    void EnlargeDoorHandles()
    {
        if (door == null) return;
        foreach (var h in door.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.Interactables.XRSimpleInteractable>(true))
        {
            if (!door.IsHandle(h)) continue;
            var box = h.GetComponent<BoxCollider>();
            if (box == null) continue;
            Vector3 s = h.transform.lossyScale;
            const float size = 0.25f;
            box.size = new Vector3(
                Mathf.Max(Mathf.Abs(box.size.x), size / Mathf.Max(0.0001f, Mathf.Abs(s.x))),
                Mathf.Max(Mathf.Abs(box.size.y), size / Mathf.Max(0.0001f, Mathf.Abs(s.y))),
                Mathf.Max(Mathf.Abs(box.size.z), size / Mathf.Max(0.0001f, Mathf.Abs(s.z))));
            // Iets naar de straatkant geschoven: zo steekt de zone duidelijk voor het deurblad uit (daar staat de speler).
            Vector3 street = Flat(transform.parent != null ? transform.parent.position - DoorCenter() : -h.transform.forward).normalized;
            box.center = h.transform.InverseTransformPoint(h.transform.position + street * 0.06f);
            Debug.Log($"[Tutorial] Grijpzone van de klink '{h.name}' vergroot tot {size * 100:0} cm.");
        }
    }

    public override void Begin()
    {
        IsDone = false;
        StopAllCoroutines();
        if (sign1 != null) sign1.gameObject.SetActive(false); // de koppelcode weg: vanaf nu alleen de verteller (ondertitels)
        StartCoroutine(Run());
    }

    public override void ResetTutorial()
    {
        StopAllCoroutines();
        IsDone = false;
        bool started = step != Step.Idle;
        step = Step.Idle;
        if (narrator != null) narrator.Stop();
        AllowWalking(false); // no walking before the big screen starts the game; looking and turning still work
        if (fade != null) Destroy(fade);
        Show(null, null);
        if (sign1 != null) { sign1.gameObject.SetActive(true); sign1.Show("", "", ""); } // de nieuwe code komt hier
        if (station2 != null) station2.SetActive(false);
        if (homeArrow != null) homeArrow.SetActive(false);
        if (handle != null) handle.ResetBox();
        StopHandleGlow();
        if (door != null) { door.SwingTo(0f, 180f); door.Locked = true; }
        ShowGripHints(false);
        if (started) MovePlayerToStart();
    }

    IEnumerator Run()
    {
        step = Step.Intro;
        Show(shotStreet, "intro");
        yield return Say(0);
        yield return Say(1);

        step = Step.Look;
        var cam = Camera.main;
        startYaw = cam != null ? cam.transform.eulerAngles.y : 0f;
        minYaw = maxYaw = 0f;
        yield return Say(2);
        yield return WaitFor(() => LookedAround(minYaw, maxYaw, lookThreshold));
        if (station2 != null) station2.SetActive(true); // nu ziet de speler zijn huis
        if (homeArrow != null) homeArrow.SetActive(true);
        Show(shotHouse, "house");
        if (door != null) door.Locked = true;
        yield return Say(3);

        step = Step.Walk;
        yield return Say(4);
        yield return WaitFor(() => walkZone == null || (Camera.main != null && walkZone.bounds.Contains(Camera.main.transform.position)));

        step = Step.Door;
        Show(shotDoor, "door");
        doorCenter = DoorCenter(); // nu staat de deur nog dicht
        yield return Say(5);
        if (door != null) door.Locked = false;
        if (handle != null) handle.ResetBox(); // wijzen van ver tijdens het lopen telt niet
        ShowGripHints(true);
        StartCoroutine(GlowHandle());
        yield return Say(6);
        yield return WaitFor(() => door == null || Mathf.Abs(door.OpenAngle) > doorOpenAngle);
        ShowGripHints(false);
        if (homeArrow != null) homeArrow.SetActive(false);
        yield return Say(7);
        yield return Say(8);

        step = Step.Inside;
        yield return WaitFor(WentThrough);
        Show(shotDoor, "inside");
        yield return Say(9);
        yield return Say(10);
        yield return FadeOut(1.5f); // binnen: beeld naar zwart, dan laadt het huis

        step = Step.Done;
        IsDone = true;
    }

    // Tijdens een zin kan de speler niet lopen (wel rondkijken en draaien): zo staat niemand al binnen
    // terwijl de verteller nog bezig is.
    IEnumerator Say(int i)
    {
        if (narrator == null) yield break;
        AllowWalking(false);
        yield return narrator.Say(Lines[i].clip, Lines[i].line);
        AllowWalking(true);
    }

    // Wat het publiek ziet (shot) en hoort: de cue laat het grote scherm zijn eigen stukje verhaal vertellen.
    void Show(Transform shot, string cue)
    {
        var streamer = FindFirstObjectByType<PlayerViewStreamer>();
        if (streamer != null) streamer.Shot = shot;
        var session = FindFirstObjectByType<SessionClient>();
        if (cue != null && session != null && session.Connected && session.Session != null) StartCoroutine(session.Cue(cue));
    }

    static float walkSpeed = -1f; // the rig's own speed, read once

    static void AllowWalking(bool on)
    {
        var origin = FindFirstObjectByType<XROrigin>();
        if (origin == null) return;
        // Left stick: speed 0 instead of disabling the component. Disabling it (also from Awake, before XRI is set up)
        // left the stick dead on the Quest (07/12 APK test).
        foreach (var m in origin.GetComponentsInChildren<ContinuousMoveProvider>(true))
        {
            if (walkSpeed < 0f) walkSpeed = m.moveSpeed;
            m.enabled = true;
            m.moveSpeed = on ? walkSpeed : 0f;
        }
        foreach (var m in origin.GetComponentsInChildren<ConstrainedMoveProvider>(true)) m.enabled = on; // grab move
    }

    IEnumerator WaitFor(Func<bool> done)
    {
        skipWait = false;
        while (!done() && !skipWait) yield return null;
        skipWait = false;
    }

    void Update()
    {
        if (step == Step.Idle || step == Step.Done) return;
        if (EditorNextPressed()) SkipStep();

        var cam = Camera.main;
        if (step == Step.Look && cam != null)
        {
            float yaw = Mathf.DeltaAngle(startYaw, cam.transform.eulerAngles.y);
            minYaw = Mathf.Min(minYaw, yaw);
            maxYaw = Mathf.Max(maxYaw, yaw);
        }
    }

    // Huidige zin of wachtstap overslaan (Editor: N). Ook voor testen.
    public void SkipStep()
    {
        if (step == Step.Idle || step == Step.Done) return;
        if (narrator != null) narrator.Skip();
        skipWait = true;
    }

    // Zwart vlak vlak voor de ogen (kind van de camera) dat langzaam dichtgaat.
    IEnumerator FadeOut(float seconds)
    {
        var cam = Camera.main;
        if (cam == null) yield break;
        fade = new GameObject("Fade", typeof(Canvas));
        fade.transform.SetParent(cam.transform, false);
        fade.transform.localPosition = new Vector3(0f, 0f, 0.2f);
        var canvas = fade.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 1000;
        var rt = (RectTransform)fade.transform;
        rt.sizeDelta = new Vector2(100f, 100f);
        rt.localScale = Vector3.one * 0.01f; // 1 x 1 m op 20 cm: dekt het hele zicht
        var black = new GameObject("Zwart", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        black.transform.SetParent(fade.transform, false);
        black.rectTransform.sizeDelta = rt.sizeDelta;
        black.raycastTarget = false;
        fade.layer = black.gameObject.layer = PlayerViewStreamer.CaptionLayer; // niet in het publieksbeeld
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            black.color = new Color(0f, 0f, 0f, t / seconds);
            yield return null;
        }
        black.color = Color.black;
    }

    /// <summary>
    /// De onzichtbare muren van de tutorial ("Grenzen (onzichtbaar)", TutorialSceneBuilder) stonden tot aan de gevels,
    /// dus het huis lag erbuiten en de speler kon niet naar binnen (Renzo 06/12). Hier wordt alleen de loopruimte
    /// groter: de vier muren schuiven naar buiten tot het hele huis van de deur (plus 1 m) erbinnen valt. Verder
    /// verandert er niets: de muren blijven staan en blijven aan.
    /// </summary>
    void ExpandWallsAroundHouse()
    {
        var walls = GameObject.Find("Grenzen (onzichtbaar)");
        if (walls == null || door == null) return;
        Transform frame = walls.transform; // de muren staan recht in de assen van deze parent
        Bounds house = HouseBounds();
        if (house.size == Vector3.zero) return;

        // Huidige loopruimte en het huis, in de assen van de muren.
        var colliders = walls.GetComponentsInChildren<BoxCollider>(true);
        if (colliders.Length == 0) return;
        bool first = true;
        Vector2 min = Vector2.zero, max = Vector2.zero;
        foreach (var c in colliders)
        {
            Vector3 p = frame.InverseTransformPoint(c.transform.TransformPoint(c.center));
            Vector3 half = c.size * 0.5f;
            Vector2 lo = new Vector2(p.x - half.x, p.z - half.z), hi = new Vector2(p.x + half.x, p.z + half.z);
            if (first) { min = lo; max = hi; first = false; }
            else { min = Vector2.Min(min, lo); max = Vector2.Max(max, hi); }
        }
        // Binnenkant van de muren (de dikte telt niet mee).
        const float thick = 0.3f;
        min += Vector2.one * thick; max -= Vector2.one * thick;
        foreach (var corner in Corners(house))
        {
            Vector3 l = frame.InverseTransformPoint(corner);
            min = Vector2.Min(min, new Vector2(l.x - 1f, l.z - 1f));
            max = Vector2.Max(max, new Vector2(l.x + 1f, l.z + 1f));
        }

        float width = max.x - min.x + 2f * thick, length = max.y - min.y + 2f * thick;
        float midX = (min.x + max.x) / 2f, midZ = (min.y + max.y) / 2f;
        foreach (var c in colliders)
        {
            var t = c.transform;
            float y = t.localPosition.y;
            if (t.name.EndsWith("Achter")) { t.localPosition = new Vector3(midX, y, min.y - thick / 2f); c.size = new Vector3(width, c.size.y, thick); }
            else if (t.name.EndsWith("Voor")) { t.localPosition = new Vector3(midX, y, max.y + thick / 2f); c.size = new Vector3(width, c.size.y, thick); }
            else if (t.name.EndsWith("Links")) { t.localPosition = new Vector3(min.x - thick / 2f, y, midZ); c.size = new Vector3(thick, c.size.y, length); }
            else if (t.name.EndsWith("Rechts")) { t.localPosition = new Vector3(max.x + thick / 2f, y, midZ); c.size = new Vector3(thick, c.size.y, length); }
            else if (t.name == "Vloer")
            {
                // De vloer onder de hele (grotere) loopruimte, op dezelfde hoogte (gelijk met de vloer van het huis).
                t.localPosition = new Vector3(midX, y, midZ);
                c.size = new Vector3(width, c.size.y, length);
                c.center = new Vector3(0f, c.center.y, 0f);
                continue;
            }
            c.center = Vector3.zero;
        }

        // De collision van de stad (één grote mesh, "city_part_collider") heeft op de plek van het huis nog een
        // onzichtbare vorm: daar liep de speler tegenaan (test 06/12, 2,7 m voor de deur). In de tutorial staat alles
        // binnen de muren op de eigen vloer en het huis, dus die stads-collision mag hier uit. Alleen in deze scene.
        foreach (var col in FindObjectsByType<MeshCollider>(FindObjectsSortMode.None))
        {
            if (col.gameObject.scene != gameObject.scene || !col.enabled || col.name != "city_part_collider") continue;
            col.enabled = false;
            Debug.Log("[Tutorial] Stads-collision 'city_part_collider' uit in de tutorial (onzichtbare muur bij het huis).");
        }

        Physics.SyncTransforms();
        Debug.Log($"[Tutorial] Loopruimte vergroot tot {width:0.0} x {length:0.0} m, zodat het huis erbinnen valt.");
    }

    [Tooltip("Het huis van Kevin in de tutorial: de loopruimte wordt zo groot dat dit hele huis erbinnen valt.")]
    public string houseName = "House2";

    // Het huis van Kevin: het object houseName uit de scene (House2, Renzo 06/12). Niet gevonden: de grootste parent
    // van de deur die nog een huis is (hooguit 30 m breed), niet de hele stad.
    Bounds HouseBounds()
    {
        var house = string.IsNullOrEmpty(houseName) ? null : GameObject.Find(houseName);
        if (house != null)
        {
            var parts = house.GetComponentsInChildren<Renderer>();
            if (parts.Length > 0)
            {
                Bounds hb = parts[0].bounds;
                foreach (var r in parts) hb.Encapsulate(r.bounds);
                Debug.Log($"[Tutorial] Huis '{house.name}': midden {hb.center}, grootte {hb.size}.");
                return hb;
            }
        }
        Bounds best = default;
        for (var t = door.transform; t != null; t = t.parent)
        {
            var renderers = t.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) continue;
            Bounds b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            if (b.size.x > 30f || b.size.z > 30f) break;
            best = b;
        }
        return best;
    }

    static IEnumerable<Vector3> Corners(Bounds b)
    {
        for (int i = 0; i < 4; i++)
            yield return new Vector3((i & 1) == 0 ? b.min.x : b.max.x, b.center.y, (i & 2) == 0 ? b.min.z : b.max.z);
    }

    // Door de deur: het hoofd staat aan de andere kant van de deuropening dan de start van de straat.
    bool WentThrough()
    {
        var cam = Camera.main;
        if (cam == null || door == null) return true;
        var street = Flat(transform.parent.position - doorCenter).normalized;
        return Vector3.Dot(Flat(cam.transform.position - doorCenter), street) < -0.4f;
    }

    // Midden van de deuropening: het midden van het dichte deurblad.
    Vector3 DoorCenter()
    {
        if (door == null) return transform.position;
        var r = door.GetComponent<Renderer>();
        return r != null ? r.bounds.center : door.transform.position;
    }

    static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    // Sessie kwijt midden in de tutorial: speler terug naar de start, voor bord 1 met de nieuwe code.
    void MovePlayerToStart()
    {
        var origin = FindFirstObjectByType<XROrigin>();
        if (origin == null || transform.parent == null) return;
        origin.transform.SetPositionAndRotation(transform.parent.position, transform.parent.rotation);
        Physics.SyncTransforms();
    }

    [Tooltip("Colour the street-side door handle pulses in until the door is open")]
    public Color handleGlowColor = new Color(1f, 0.8f, 0.2f);
    Light glowLight;
    Renderer[] glowParts;
    Color[] glowColors;

    // Door step: the handle you see from the street pulses (colour + small light), so players know to grab it.
    // The inside knob (the ColorOnInteract one) is skipped: it is not visible from the street and keeps its own colours.
    IEnumerator GlowHandle()
    {
        if (door == null) yield break;
        StopHandleGlow();
        glowParts = door.GetComponentsInChildren<Renderer>()
            .Where(r => r.transform != door.transform && (handle == null || r.transform != handle.transform) && r.name.ToLower().Contains("handle"))
            .ToArray();
        glowColors = glowParts.Select(r => r.material.color).ToArray();
        Vector3 at = glowParts.Length > 0 ? glowParts[0].bounds.center : (handle != null ? handle.transform.position : DoorCenter());
        glowLight = new GameObject("Door handle glow").AddComponent<Light>();
        glowLight.type = LightType.Point;
        glowLight.color = handleGlowColor;
        glowLight.range = 0.8f;
        glowLight.transform.position = at + Flat(transform.parent.position - doorCenter).normalized * 0.15f;
        while (step == Step.Door && door != null && Mathf.Abs(door.OpenAngle) <= doorOpenAngle)
        {
            float k = 0.5f + 0.5f * Mathf.Sin(Time.time * 6f);
            bool hover = handle != null && handle.IsHovered;
            for (int i = 0; i < glowParts.Length; i++)
                if (glowParts[i] != null) glowParts[i].material.color = hover ? handle.hoverColor : Color.Lerp(glowColors[i], handleGlowColor, k);
            glowLight.intensity = hover ? 1.5f : Mathf.Lerp(0.2f, 1.5f, k);
            yield return null;
        }
        StopHandleGlow();
    }

    void StopHandleGlow()
    {
        if (glowLight != null) Destroy(glowLight.gameObject);
        if (glowParts != null)
            for (int i = 0; i < glowParts.Length; i++)
                if (glowParts[i] != null) glowParts[i].material.color = glowColors[i];
        glowParts = null;
    }

    void ShowGripHints(bool on)
    {
        if (gripHints == null) return;
        foreach (var hint in gripHints) if (hint != null) hint.SetVisible(on);
    }

    static bool EditorNextPressed()
    {
#if UNITY_EDITOR && ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.nKey.wasPressedThisFrame;
#else
        return false;
#endif
    }
}
