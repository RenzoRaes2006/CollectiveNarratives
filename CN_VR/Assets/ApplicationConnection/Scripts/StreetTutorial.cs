using System;
using System.Collections;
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

    void Awake() => ResetTutorial();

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
        AllowWalking(true);
        if (fade != null) Destroy(fade);
        Show(null, null);
        if (sign1 != null) { sign1.gameObject.SetActive(true); sign1.Show("", "", ""); } // de nieuwe code komt hier
        if (station2 != null) station2.SetActive(false);
        if (homeArrow != null) homeArrow.SetActive(false);
        if (handle != null) handle.ResetBox();
        if (door != null) { door.SwingTo(0f, 180f); door.Locked = true; }
        var walls = GameObject.Find("Grenzen (onzichtbaar)"); // opnieuw beginnen: de grenzen weer dicht
        if (walls != null) foreach (var col in walls.GetComponentsInChildren<Collider>()) col.enabled = true;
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
        yield return Say(6);
        yield return WaitFor(() => door == null || Mathf.Abs(door.OpenAngle) > doorOpenAngle);
        OpenWallsAtDoor(); // de onzichtbare grens staat op de gevel: anders kan de speler niet naar binnen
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

    static void AllowWalking(bool on)
    {
        var origin = FindFirstObjectByType<XROrigin>();
        if (origin == null) return;
        foreach (var m in origin.GetComponentsInChildren<ContinuousMoveProvider>(true)) m.enabled = on; // linker stick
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

    // Door de deur: het hoofd staat aan de andere kant van de deuropening dan de start van de straat.
    /// <summary>
    /// De onzichtbare muren van de tutorial ("Grenzen (onzichtbaar)", TutorialSceneBuilder) staan tot aan de gevels,
    /// dus ook voor de voordeur: de speler kon na het openen niet naar binnen (Renzo 06/12). Zodra de deur open is,
    /// gaan de muren uit die de deuropening raken (binnen 2,5 m van het midden van de deur); de rest blijft staan.
    /// </summary>
    void OpenWallsAtDoor()
    {
        var walls = GameObject.Find("Grenzen (onzichtbaar)");
        if (walls == null) return;
        // Ook een muur die verder weg staat maar tussen de speler en het huis in ligt (straal door de deur naar binnen).
        var cam = Camera.main;
        Vector3 inside = -Flat(transform.parent.position - doorCenter).normalized;
        Vector3 from = cam != null ? cam.transform.position : doorCenter - inside * 3f;
        from.y = doorCenter.y;
        Vector3 to = doorCenter + inside * 2f;
        var ray = new Ray(from, (to - from).normalized);
        float rayLength = Vector3.Distance(from, to);
        foreach (var col in walls.GetComponentsInChildren<Collider>())
        {
            bool nearDoor = col.bounds.SqrDistance(doorCenter) <= 2.5f * 2.5f;
            if (!nearDoor && !col.Raycast(ray, out _, rayLength)) continue;
            col.enabled = false;
            Debug.Log($"[Tutorial] Onzichtbare muur '{col.name}' bij de deur uitgezet: de speler kan naar binnen.");
        }
    }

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
