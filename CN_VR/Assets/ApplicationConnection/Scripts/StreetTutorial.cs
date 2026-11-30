using System;
using System.Collections;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.Serialization;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Tutorial op straat (tutorial_scene). ApplicationConnection zet eerst de code op bord 1 en roept Begin() aan
// zodra het grote scherm gekoppeld is. Daarna vertelt de verteller het verhaal en leert de speler ondertussen:
//   1. intro  2. rondkijken (links en rechts)  3. naar de voordeur lopen (linker stick)
//   4. de klink vastpakken (grip) en de deur opendoen  5. het publiek  6. door de deur lopen: IsDone, de game start.
// Elke wachtstap is pas klaar als de speler de actie echt doet. Plan: docs/superpowers/specs/2026-11-30-tutorial-narrator-design.md
// Editor zonder bril: N = huidige zin of wachtstap overslaan.
public class StreetTutorial : Tutorial
{
    enum Step { Idle, Intro, Look, Walk, Door, Audience, Inside, Done }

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
        ("tut_09_audience", "One more thing, Kevin. You are not alone tonight. A room full of people is watching you, and they will decide what happens next."),
        ("tut_10_wisely", "They don't always choose wisely."),
        ("tut_11_inside", "Step inside when you're ready."),
        ("tut_12_merry", "Merry Christmas, Kevin."),
    };

    public TutorialSign sign1;
    [Tooltip("Bord 2 met de voordeur; staat uit tot de speler het huis ziet")]
    public GameObject station2;
    public TutorialSign sign2;
    public Narrator narrator;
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

    Step step;
    float startYaw, minYaw, maxYaw;
    bool skipWait;
    Vector3 doorCenter;
    SessionClient session;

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
        if (sign1 != null) sign1.Show("", "", ""); // de koppelcode weg: vanaf nu alleen de verteller
        StartCoroutine(Run());
    }

    public override void ResetTutorial()
    {
        StopAllCoroutines();
        IsDone = false;
        bool started = step != Step.Idle;
        step = Step.Idle;
        if (narrator != null) narrator.Stop();
        if (sign1 != null) { sign1.gameObject.SetActive(true); sign1.Show("", "", ""); } // de nieuwe code komt hier
        if (sign2 != null) sign2.Show("", "", "");
        if (station2 != null) station2.SetActive(false);
        if (handle != null) handle.ResetBox();
        if (door != null) { door.SwingTo(0f, 180f); door.Locked = true; }
        ShowGripHints(false);
        if (started) MovePlayerToStart();
    }

    IEnumerator Run()
    {
        step = Step.Intro;
        yield return Say(0, sign1);
        yield return Say(1, sign1);

        step = Step.Look;
        var cam = Camera.main;
        startYaw = cam != null ? cam.transform.eulerAngles.y : 0f;
        minYaw = maxYaw = 0f;
        yield return Say(2, sign1);
        yield return WaitFor(() => LookedAround(minYaw, maxYaw, lookThreshold));
        if (station2 != null) station2.SetActive(true); // nu ziet de speler zijn huis
        if (door != null) door.Locked = true;
        yield return Say(3, sign1);

        step = Step.Walk;
        yield return Say(4, sign1); // de speler staat nog bij bord 1
        yield return WaitFor(() => walkZone == null || (Camera.main != null && walkZone.bounds.Contains(Camera.main.transform.position)));
        sign1.Show("", "", "");
        sign1.gameObject.SetActive(false); // vanaf hier praat de verteller op bord 2, naast de deur

        step = Step.Door;
        doorCenter = DoorCenter(); // nu staat de deur nog dicht
        yield return Say(5, sign2);
        if (door != null) door.Locked = false;
        if (handle != null) handle.ResetBox(); // wijzen van ver tijdens het lopen telt niet
        ShowGripHints(true);
        yield return Say(6, sign2);
        yield return WaitFor(() => door == null || Mathf.Abs(door.OpenAngle) > doorOpenAngle);
        ShowGripHints(false);
        yield return Say(7, sign2);

        step = Step.Audience;
        yield return Say(8, sign2);
        yield return Say(9, sign2);
        yield return Say(10, sign2);

        step = Step.Inside;
        yield return WaitFor(WentThrough);
        yield return Say(11, sign2);

        step = Step.Done;
        IsDone = true;
    }

    IEnumerator Say(int i, TutorialSign sign)
    {
        if (narrator == null) yield break;
        yield return narrator.Say(Lines[i].clip, Lines[i].line, sign);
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
        if ((step == Step.Audience || step == Step.Inside) && sign2 != null)
        {
            if (session == null) session = FindFirstObjectByType<SessionClient>();
            int viewers = session != null ? session.Viewers : 0;
            sign2.SetTitle($"{viewers} {(viewers == 1 ? "viewer has" : "viewers have")} joined");
        }
    }

    // Huidige zin of wachtstap overslaan (Editor: N). Ook voor testen.
    public void SkipStep()
    {
        if (step == Step.Idle || step == Step.Done) return;
        if (narrator != null) narrator.Skip();
        skipWait = true;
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
