using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// De volledige game loop van Home Together (plan: game-flow-full-en.md, 10 stappen, 3 eindes).
///
/// Regels uit het plan:
/// - Kevin loopt vrij rond. Deze code verplaatst, teleporteert of fadet de speler NOOIT.
/// - Het verhaal wacht op Kevin: een stap start pas als hij ergens aankomt. Geluid en licht lokken hem.
/// - Kevin ziet nooit tekst, knoppen of uitslagen. Hij merkt de keuze van het publiek alleen aan wat er gebeurt.
/// - Stemmingen lopen terwijl Kevin met iets anders bezig is.
///
/// Gebruik: zit automatisch in de scene "demo_city_night" (wordt bij Play zelf aangemaakt als hij ontbreekt).
/// Met Tools > Home Together > Game loop in deze scene zetten krijg je markers ("Story_...") die je naar de
/// juiste plek in het huis sleept.
///
/// Testen in de Editor zonder telefoons: 1 / 2 = optie A / B tijdens een stemming, J = samen-actie gelukt,
/// N = huidige wachtstap overslaan. Zonder server beslist Kevin zelf bij elke keuze (wat hij eerst doet).
/// Zonder VR-bril start automatisch de testbesturing (DesktopTestRig): WASD + muis, E = pakken, F = deur, H = hulp.
/// </summary>
[DisallowMultipleComponent]
public partial class HomeTogetherGame : MonoBehaviour // de extra eindscènes staan in HomeTogetherEndings.cs
{
    public const string GameScene = "demo_city_night";

    /// <summary>Exacte namen van de objecten in de Hierarchy (aangeleverd door Renzo, 16/11).</summary>
    [Serializable]
    public class ObjectNames
    {
        public string tree = "ChristmasTree (2)";
        public string phone = "Phone prefab";
        public string note = "StickyNote_Fridge";
        public string flashlight = "Flashlight Grabbable";
        public string backDoor = "Exterior_Door (1)";
        public string cellarDoor = "Door_3B";
        public string fuseBox = "Shield Metall";
        public string attic = "RoofFloor (2)";
        public string gardenWindow = "Exterior_WindowB";
        public string closet = "Closet";
        public string dog = "dog-animated";
        public string burglar = "rob";
        public string marleyHouse = "small_house_1 (2)";
        public string[] presents = { "present_01", "present_05" };
    }

    [Header("Objecten in de scene (exacte naam uit de Hierarchy)")]
    public ObjectNames objects = new ObjectNames();

    /// <summary>De namen die ComputePoints gebruikt (ook vanuit het Tools-menu).</summary>
    public static ObjectNames Names = new ObjectNames();

    /// <summary>Object met deze naam; bij dubbele namen het exemplaar het dichtst bij 'near'.</summary>
    public static GameObject Named(string name, Vector3 near) =>
        string.IsNullOrWhiteSpace(name) ? null : Story.FindExactNear(name, near);

    public enum TestMode { Auto, Altijd, Nooit }

    [Header("Testen zonder VR-bril")]
    [Tooltip("Auto: toetsenbord/muis-besturing als er geen bril actief is. Altijd: ook met bril. Nooit: uit.")]
    public TestMode desktopTest = TestMode.Auto;

    [Header("Algemeen")]
    public bool autoStart = true;
    [Tooltip("Seconden voor een stemming.")] public int voteSeconds = 12;
    [Tooltip("Sneeuw rond het huis (laag om op te lopen, hoopjes en vallende sneeuw).")] public bool snowAroundHouse = true;
    [Tooltip("Een stemming duurt minstens zo lang, ook als Kevin het briefje meteen neerlegt.")] public int minVoteSeconds = 5;
    [Tooltip("Hoe dicht (meter) Kevin bij het midden van de kast moet staan om 'in de kast' te zijn.")] public float closetRadius = 0.75f;
    [Tooltip("Seconden voor de eerste stemming (telefoon): langer, want Kevin leest dan het briefje.")] public int phoneVoteSeconds = 30;
    [Tooltip("De telefoonstemming duurt minstens zo lang, ook als Kevin het briefje meteen neerlegt.")] public int phoneMinVoteSeconds = 12;
    [Tooltip("Seconden voor 'inbreker' als de telefoon niet opgenomen werd.")] public int fastVoteSeconds = 8;
    [Tooltip("Seconden voor de samen-actie.")] public int togetherSeconds = 5;
    [Tooltip("Even wachten na het laden voor het verhaal start.")] public float startDelay = 2f;
    [Tooltip("Volume factor for the snow sounds outside (wind, footsteps in the snow).")] [Range(0f, 1f)] public float snowVolume = 0.5f;

    [Header("Kast (verstoppen)")]
    [Tooltip("Zo ver (meter) zit Kevins hoofd onder de plank van de kast als hij zich verstopt.")] public float closetHeadUnderShelf = 0.15f;
    [Tooltip("Geen plank gevonden: zo veel (meter) zakt het hoofd in de kast.")] public float closetHeadDrop = 0.3f;
    [Tooltip("Zo ver (meter) mag Kevin in de kast met zijn hoofd leunen (lopen met de joystick kan niet).")] public float closetLean = 0.12f;

    [Header("Hond aan het begin")]
    [Tooltip("Na zoveel seconden loopt de hond in het begin vanzelf naar de achterdeur (en krabt tot Kevin de deur aanraakt).")] public float dogWalkAfterSeconds = 5f;
    [Tooltip("Zo ver (meter) van de achterdeur blijft de hond staan (niet met zijn kop door de deur).")] public float dogDoorDistance = 1.3f;
    [Tooltip("Daarna stapt hij tot zo ver (meter) van de achterdeur om er met zijn rechtervoorpoot aan te krabben (krab-animatie). Te klein = kop door de deur, te groot = poot raakt de deur niet.")] public float dogScratchDistance = 0.7f;

    [Header("Playtest 30/11")]
    [Tooltip("Parent van de binnendeur die op slot blijft (rammelt en speelt 'doorlock' als Kevin hem probeert te openen).")]
    public string lockedDoorParent = "Door_2B (6)";
    [Tooltip("Zo ver (meter) staat de 'Main Knob' van de stroomkast naar beneden geschoven tot Kevin de stroom terugzet.")] public float fuseKnobDrop = 0.05f;
    [Tooltip("Loopsnelheid (m/s) van de inbreker als hij binnenkomt.")] public float burglarInSpeed = 0.55f;
    [Tooltip("Na de achterdeur loopt de inbreker tot net voor de opening van deze deur en blijft daar staan.")] public string robStopAt = "Door_3B (1)";
    [Tooltip("Afstand (meter) van het zwarte eindscherm met de keuzeboom voor het hoofd.")] public float endScreenDistance = 2.5f;
    [Tooltip("Zo lang (s) blijft het eindscherm staan voor de sessie stopt.")] public float endScreenSeconds = 30f;

    [Header("Deuren (graden; zet een minteken als een deur de verkeerde kant op zwaait)")]
    [Tooltip("Hoe ver de achterdeur opengaat. De richting kiest de game zelf: altijd naar buiten (Renzo, 30/11).")]
    public float backDoorOpenAngle = 95f;
    public float cellarDoorOpenAngle = 90f;

    [Header("Eigen geluiden (leeg = automatisch gemaakt plaatshouder-geluid)")]
    public List<StorySounds.Override> soundOverrides = new List<StorySounds.Override>();

    [Header("Status (alleen lezen)")]
    public string step = "";
    public bool marleyKnows;
    public bool burglarsFast;
    public bool dogInside;
    public bool lightsOn = true;
    public bool hidden;
    public bool escaped;
    public string ending = "";
    public List<string> choices = new List<string>();

    // ---------- Automatisch in de hoofdscene ----------

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        TryCreate(SceneManager.GetActiveScene());
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => TryCreate(scene);

    static void TryCreate(Scene scene)
    {
        if (scene.name != GameScene) return;
        if (FindFirstObjectByType<HomeTogetherGame>(FindObjectsInactive.Include) != null) return;
        new GameObject("HomeTogether (game loop)").AddComponent<HomeTogetherGame>();
    }

    // ---------- Plekken in het huis ----------

    public static readonly string[] MarkerNames =
    {
        "Story_Kerstboom", "Story_Telefoon", "Story_Briefje", "Story_Zaklamp", "Story_Achterdeur", "Story_Zolderluik",
        "Story_Kelderdeur", "Story_Zekeringkast", "Story_Tuinraam", "Story_Kast", "Story_Marley", "Story_Straat",
    };

    public class Points
    {
        public Vector3 start, forward, right;
        public float floorY;
        public Vector3 tree, phone, note, flashlight, backDoor, attic, cellarDoor, fuseBox, gardenWindow, closet, marley, street;
        /// <summary>Markers waarvan de plek uit een echt object in de scene komt.</summary>
        public readonly HashSet<string> fromObject = new HashSet<string>();

        public Vector3 Get(string marker)
        {
            switch (marker)
            {
                case "Story_Kerstboom": return tree;
                case "Story_Telefoon": return phone;
                case "Story_Briefje": return note;
                case "Story_Zaklamp": return flashlight;
                case "Story_Achterdeur": return backDoor;
                case "Story_Zolderluik": return attic;
                case "Story_Kelderdeur": return cellarDoor;
                case "Story_Zekeringkast": return fuseBox;
                case "Story_Tuinraam": return gardenWindow;
                case "Story_Kast": return closet;
                case "Story_Marley": return marley;
                case "Story_Straat": return street;
            }
            return start;
        }
    }

    public static string MarkerHelp(string marker)
    {
        switch (marker)
        {
            case "Story_Kerstboom": return "Midden van de kerstboom (woonkamer).";
            case "Story_Telefoon": return "Waar de telefoon hangt. Staat er geen object met 'Phone' in de naam, dan komt hier een eenvoudige telefoon.";
            case "Story_Briefje": return "De post-it op de koelkast (StickyNote).";
            case "Story_Zaklamp": return "Zaklamp op het aanrecht. Staat er geen object met 'Flashlight' in de naam, dan komt hier een eenvoudige zaklamp.";
            case "Story_Achterdeur": return "Net BUITEN de achterdeur, waar de hond en de inbreker staan. De dichtstbijzijnde VR-deur wordt de achterdeur.";
            case "Story_Zolderluik": return "Zolderluik in het plafond van de gang.";
            case "Story_Kelderdeur": return "Bij de kelderdeur. De dichtstbijzijnde VR-deur wordt de kelderdeur (op slot tot 'kelder').";
            case "Story_Zekeringkast": return "Zekeringkast met hendel (in de kelder), op ooghoogte.";
            case "Story_Tuinraam": return "Midden van het tuinraam waar Kevin door ontsnapt.";
            case "Story_Kast": return "Midden van de lattenkast (Closet) waar Kevin zich verstopt.";
            case "Story_Marley": return "Voordeur van Marleys huis (buren).";
            case "Story_Straat": return "Op straat, waar het busje stopt.";
        }
        return "";
    }

    /// <summary>
    /// Berekent alle plekken. Per plek: een marker die je met de hand verplaatste wint, anders het echte object
    /// uit de scene (zie Objecten), anders de marker zoals hij staat, anders een gok.
    /// </summary>
    public static Points ComputePoints(Vector3 startPos, Vector3 startForward, float floorY)
    {
        var p = new Points { start = startPos, floorY = floorY };
        p.forward = Story.Flat(startForward).sqrMagnitude > 0.001f ? Story.Flat(startForward).normalized : Vector3.forward;
        p.right = Vector3.Cross(Vector3.up, p.forward);
        Vector3 At(Vector3 v, float h) => new Vector3(v.x, floorY + h, v.z);
        Vector3 Place(string marker, bool hasObject, Func<Vector3> fromObject, Vector3 guess)
        {
            var m = Story.MarkerTransform(marker);
            var sm = m != null ? m.GetComponent<StoryMarker>() : null;
            if (m != null && sm != null && !sm.volgObject) return m.position; // met de hand gezet
            if (hasObject) { p.fromObject.Add(marker); return fromObject(); }
            return m != null ? m.position : guess;
        }

        var N = Names ?? new ObjectNames();
        var treeObj = Named(N.tree, startPos) ?? Story.FindExact("Christmas Tree", "ChristmasTree", "Kerstboom", "Ornamentals");
        p.tree = Place("Story_Kerstboom", treeObj != null, () => Story.Center(treeObj), At(startPos + p.forward * 3f, 1f));

        var noteObj = Named(N.note, p.tree);
        if (noteObj == null) { var sn = FindFirstObjectByType<StickyNote>(FindObjectsInactive.Include); if (sn != null) noteObj = sn.gameObject; }
        p.note = Place("Story_Briefje", noteObj != null, () => Story.Center(noteObj), At(startPos + p.right * 4f, 1.5f));

        var phoneObj = Named(N.phone, p.tree) ?? FindPhone();
        p.phone = Place("Story_Telefoon", phoneObj != null, () => Story.Center(phoneObj), At(startPos - p.forward * 2.5f, 1.4f));

        var flashObj = Named(N.flashlight, p.note) ?? FindFlashlight();
        Vector3 towardStart = Story.FlatDir(p.note, startPos, -p.right);
        p.flashlight = Place("Story_Zaklamp", flashObj != null, () => flashObj.transform.position,
            At(p.note + towardStart * 0.7f + Vector3.Cross(Vector3.up, towardStart) * 0.6f, 0.95f));

        var doorObj = Named(N.backDoor, p.tree);
        var rob = Named(N.burglar, p.tree);
        p.backDoor = Place("Story_Achterdeur", doorObj != null || rob != null,
            () => doorObj != null ? At(Story.Center(doorObj) + Story.FlatDir(p.tree, Story.Center(doorObj), -p.right) * 1.2f, 0f) : rob.transform.position,
            At(startPos - p.right * 5f, 0f));

        var atticObj = Named(N.attic, p.tree);
        p.attic = Place("Story_Zolderluik", atticObj != null,
            () => new Vector3(Story.Center(atticObj).x, Story.Bounds(atticObj).min.y, Story.Center(atticObj).z),
            At(Vector3.Lerp(startPos, p.backDoor, 0.6f), 2.6f));

        var cellarObj = Named(N.cellarDoor, p.tree);
        var stairs = cellarObj != null ? null : Story.FindExact("Stairs");
        p.cellarDoor = Place("Story_Kelderdeur", cellarObj != null || stairs != null,
            () => At(Story.Center(cellarObj != null ? cellarObj : stairs), 1f),
            At(Vector3.Lerp(startPos, p.backDoor, 0.5f) - p.forward * 1.5f, 1f));

        var fuseObj = Named(N.fuseBox, p.cellarDoor);
        p.fuseBox = Place("Story_Zekeringkast", fuseObj != null, () => Story.Center(fuseObj), At(p.cellarDoor - p.forward * 1.5f, 1.4f));

        var win = Named(N.gardenWindow, p.tree) ?? Story.FindNearest("Exterior_Window", p.tree, 8f);
        p.gardenWindow = Place("Story_Tuinraam", win != null, () => Story.Center(win), At(p.tree + p.forward * 1.5f, 1.2f));

        var closetObj = Named(N.closet, p.tree);
        p.closet = Place("Story_Kast", closetObj != null, () => Story.Center(closetObj), At(Vector3.Lerp(startPos, p.backDoor, 0.7f) + p.forward, 1f));

        var marleyObj = Named(N.marleyHouse, p.note);
        Vector3 kitchenSide = Story.FlatDir(p.tree, p.note, p.right);
        p.marley = Place("Story_Marley", marleyObj != null, () => At(Story.Bounds(marleyObj).ClosestPoint(p.note), 0f), At(p.note + kitchenSide * 18f, 0f));
        p.street = Place("Story_Straat", false, null, At(startPos - p.forward * 14f, 0f));
        return p;
    }

    static GameObject FindPhone()
    {
        var go = Story.FindExact("Phone");
        return go != null ? go : Story.FindContains("phone", "headphone", "microphone", "smartphone");
    }

    static GameObject FindFlashlight() => Story.FindContains("flashlight");

    // ---------- Runtime ----------

    class VoteRun
    {
        public string id;
        public bool done, stop, online;
        public int voteId;
        public string winner = "";
        public string forced = "";
    }

    static readonly Dictionary<string, string[]> Options = new Dictionary<string, string[]>
    {
        { "telefoon", new[] { "opnemen", "rinkelen" } },
        { "hond", new[] { "binnen", "buiten" } },
        { "stroom", new[] { "kelder", "zaklamp" } },
        { "inbreker", new[] { "kast", "raam" } },
    };

    Transform head;
    Points P;
    SessionClient session;
    VoteRun activeVote;
    bool debugSkip, debugTogether;
    readonly Dictionary<string, float> dwell = new Dictionary<string, float>();

    VRDoor backDoor, cellarDoor;
    Vector3 doorInside, doorOutside, doorOut;
    GameObject rob, dog, phone, note, flashlight, fuseBox, closet, parcel;
    Animator robAnim, dogAnim;
    XRSimpleInteractable leverTouch;
    XRGrabInteractable receiverGrab; // de hoorn: echt vastpakken en aan je oor houden = opnemen
    Transform receiver, receiverHomeParent;
    Vector3 receiverHomePos;
    Quaternion receiverHomeRot;
    XRGrabInteractable noteGrab, flashGrab;
    Light phoneLight, noteGlow, flashBeam, marleyLight, cellarStrip, closetLight, robTorch;
    readonly List<Light> houseLights = new List<Light>();
    readonly List<Light> treeLights = new List<Light>();
    readonly List<GameObject> windowParts = new List<GameObject>();
    AudioSource clock, fridgeHum, ringing, fuseHum;
    Rigidbody noteBody;

    bool Online => session != null && session.Connected && !string.IsNullOrEmpty(session.Code);

    /// <summary>Tekst over de lopende stemming, voor de testbesturing in de Editor (nooit in de bril).</summary>
    public string ActiveVoteText
    {
        get
        {
            var v = activeVote;
            if (v == null || !Options.TryGetValue(v.id, out var o)) return "";
            return $"{v.id}  (1 = {o[0]}, 2 = {o[1]}){(v.forced != "" ? "  gekozen: " + v.forced : "")}";
        }
    }

    void OnDestroy() => VRDoor.TriedLocked -= OnTriedLockedDoor;

    void OnTriedLockedDoor(VRDoor d) => RattleLockedDoor(d);

    IEnumerator Start()
    {
        if (!autoStart) yield break;
        VRDoor.TriedLocked += OnTriedLockedDoor;
        StorySounds.SetOverrides(soundOverrides);
        StorySounds.SnowVolume = snowVolume;
        Names = objects;
        yield return null; // eerst VRDoorSetup en de XR-rig
        DesktopTestRig.Ensure(this, desktopTest);
        if (snowAroundHouse)
        {
            var cam = Story.Head;
            HomeSnow.Create(transform, FindHouseRoot(Named(Names.tree, cam != null ? cam.position : Vector3.zero)), cam != null ? cam.position : Vector3.zero);
        }
        float t0 = Time.time;
        while ((head = Story.Head) == null && Time.time - t0 < 10f) yield return null;
        if (head == null)
        {
            Debug.LogError("[Home Together] Geen Main Camera gevonden: de game loop start niet.");
            yield break;
        }
        yield return new WaitForSeconds(startDelay);
        Setup();
        StartCoroutine(TipWatcher());
        yield return RunStory();
    }


    // ---------- Testhaakjes (voor geautomatiseerde tests in de Editor; doen hetzelfde als de toetsen N / 1 / 2 / J) ----------
    public Points TestPoints => P;
    public Vector3 TestDoorInside => doorInside;
    public GameObject TestDog => dog;
    public GameObject TestRob => rob;
    public void TestSkip() => debugSkip = true;
    public void TestTogether() => debugTogether = true;
    public void TestReadNote() { if (!noteReading) StartCoroutine(ReadNote()); }
    public bool TestForce(string option) { if (activeVote == null) return false; activeVote.forced = option; return true; }
    /// <summary>Test: meteen naar het zwarte eindscherm (stopt het verhaal).</summary>
    public void TestEndScreen(string end = "held") { StopAllCoroutines(); ending = end; StartCoroutine(EndCredits()); }
    string loggedStep = "";
    Transform originT;
    Vector3 lastSafe;
    bool guardReady;

    /// <summary>
    /// Rand van de wereld: staat er geen grond (collider) meer onder de speler, dan blijft hij op de laatste plek
    /// met grond staan, alsof er een onzichtbare rand is. Zo valt niemand door de map. Dit is geen teleport:
    /// de speler wordt alleen tegengehouden, zoals een muur doet.
    /// </summary>
    Vector3 closetCenter;
    float closetDoorReach, closetSideReach;

    /// <summary>
    /// In de kast (9a) kan het hoofd niet door de (bijna) dichte deuren: leunt Kevin verder, dan schuift de speelruimte
    /// net zoveel terug, zoals een muur je tegenhoudt. Gluren door de kier blijft gewoon kunnen.
    /// </summary>
    void KeepHeadInCloset()
    {
        if (!step.StartsWith("9a") || closetDoors.Count == 0 || closetDoorsK > 0.5f || head == null || originT == null) return;
        Vector3 rel = head.position - closetCenter; rel.y = 0f;
        Vector3 sideDir = Vector3.Cross(Vector3.up, closetFront);
        if (Mathf.Abs(Vector3.Dot(rel, sideDir)) > closetSideReach + 0.3f) return; // niet voor de kast
        float along = Vector3.Dot(rel, closetFront);
        float max = closetDoorReach - 0.12f; // hoofd = ongeveer 12 cm
        if (along <= max || along > closetDoorReach + 0.6f) return;
        var cc = originT.GetComponent<CharacterController>();
        bool was = cc != null && cc.enabled;
        if (was) cc.enabled = false;
        originT.position -= closetFront * (along - max);
        if (was) cc.enabled = true;
    }

    Vector3 lastSafeHead;
    bool headSafeKnown;
    readonly Collider[] wallHits = new Collider[16];

    /// <summary>Zit er een (niet-trigger) collider op lichaamshoogte op deze hoofdpositie? Vloer, trappen en de speler zelf tellen niet.</summary>
    bool BlockedAt(Vector3 headPos)
    {
        float floorY = originT.position.y;
        float top = headPos.y - 0.1f;
        // Only neck to chest under the head, thin: leaning over a table or around a corner is allowed (07/12 APK test),
        // walking with your head into a wall or closed door is not.
        float bottom = Mathf.Max(floorY + 0.35f, headPos.y - 0.5f);
        if (top <= bottom + 0.05f) return false;
        const float r = 0.1f;
        var p1 = new Vector3(headPos.x, bottom + r, headPos.z);
        var p2 = new Vector3(headPos.x, Mathf.Max(top - r, bottom + r), headPos.z);
        int n = Physics.OverlapCapsuleNonAlloc(p1, p2, r, wallHits, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var c = wallHits[i];
            if (c == null || c.transform.IsChildOf(originT) || c is CharacterController) continue;
            if (rob != null && c.transform.IsChildOf(rob.transform)) continue;
            if (dog != null && c.transform.IsChildOf(dog.transform)) continue;
            if (flashlight != null && c.transform.IsChildOf(flashlight.transform)) continue;
            return true;
        }
        return false;
    }

    /// <summary>
    /// Fysiek lopen in VR beweegt alleen het hoofd, niet de CharacterController. Loopt het hoofd in een muur of dichte deur,
    /// dan schuift de speelruimte terug naar de laatste vrije plek (eerst per as, zodat je langs muren schuift).
    /// </summary>
    void KeepHeadOutOfWalls()
    {
        if (head == null || ClosetEnterable || step.StartsWith("9a")) { headSafeKnown = false; return; }
        Vector3 h = head.position;
        if (!headSafeKnown || Story.FlatDist(h, lastSafeHead) > 2f || !BlockedAt(h)) // sprong (verhaal-teleport) of vrij: accepteren
        {
            lastSafeHead = h; headSafeKnown = true; return;
        }
        // Is de laatste vrije plek zelf niet meer vrij (er draaide een deur of verhaal-object in), dan houdt terugduwen
        // Kevin daar voor altijd vast. Dan laten we hem gewoon lopen (Renzo 02/12: vast in de achterdeur).
        if (BlockedAt(new Vector3(lastSafeHead.x, h.y, lastSafeHead.z))) { lastSafeHead = h; return; }
        Vector3 target = lastSafeHead;
        var tryX = new Vector3(lastSafeHead.x, h.y, h.z);
        var tryZ = new Vector3(h.x, h.y, lastSafeHead.z);
        if (!BlockedAt(tryX)) target = tryX;
        else if (!BlockedAt(tryZ)) target = tryZ;
        Vector3 shift = new Vector3(target.x - h.x, 0f, target.z - h.z);
        var cc = originT.GetComponent<CharacterController>();
        bool was = cc != null && cc.enabled;
        if (was) cc.enabled = false;
        originT.position += shift;
        if (was) cc.enabled = true;
        lastSafeHead = new Vector3(target.x, h.y, target.z);
    }

    // ---------- Verstopt in de kast: alleen rondkijken ----------

    bool hiding;
    float hideHeadY, hideBlend, originRestY;
    Vector3 hideAnchor;
    CharacterController hideCc;
    bool hideCcWas;

    /// <summary>
    /// Kevin zit in de kast: lopen met de joystick staat uit (hij kan niet meer door muren glijden), alleen zijn hoofd
    /// draait. Het hoofd komt rustig iets lager te zitten, net onder de plank, en blijft daar (een klein beetje leunen mag).
    /// </summary>
    void BeginHiding()
    {
        SetPlayerFrozen(true);
        if (originT == null || head == null) return;
        hideCc = originT.GetComponent<CharacterController>();
        hideCcWas = hideCc != null && hideCc.enabled;
        if (hideCcWas) hideCc.enabled = false; // anders duwt de capsule hem terug omhoog uit de vloer
        originRestY = originT.position.y;
        Vector3 inside = ClosetInside;
        hideAnchor = new Vector3(inside.x, 0f, inside.z);
        hideHeadY = ClosetHeadHeight(head.position);
        hideBlend = 0f;
        hiding = true;
        Debug.Log($"[Home Together] In de kast: hoofd van {head.position.y - P.floorY:0.00} m naar {hideHeadY - P.floorY:0.00} m boven de vloer.");
    }

    void EndHiding()
    {
        if (!hiding) { SetPlayerFrozen(false); return; }
        hiding = false;
        if (originT != null)
        {
            var p = originT.position;
            originT.position = new Vector3(p.x, originRestY, p.z); // weer rechtop
            lastSafe = originT.position;
        }
        if (hideCcWas && hideCc != null) hideCc.enabled = true;
        headSafeKnown = false;
        SetPlayerFrozen(false);
    }

    /// <summary>Hoogte voor het hoofd in de kast: net onder de plank waar het hoofd nu in of net onder zit.</summary>
    float ClosetHeadHeight(Vector3 h)
    {
        float minY = P.floorY + 0.9f;
        float shelf = float.NegativeInfinity;
        if (closet != null)
        {
            foreach (var r in closet.GetComponentsInChildren<Renderer>())
            {
                var b = r.bounds;
                if (b.size.y > 0.08f || b.size.x < 0.2f || b.size.z < 0.2f) continue; // alleen platte, liggende planken
                if (hideAnchor.x < b.min.x - 0.05f || hideAnchor.x > b.max.x + 0.05f || hideAnchor.z < b.min.z - 0.05f || hideAnchor.z > b.max.z + 0.05f) continue;
                float bottom = b.min.y;
                if (bottom > P.floorY + 1.1f && bottom < h.y + 0.25f && bottom > shelf) shelf = bottom;
            }
        }
        float y = float.IsNegativeInfinity(shelf) ? h.y - closetHeadDrop : Mathf.Min(h.y, shelf - closetHeadUnderShelf);
        return Mathf.Max(y, minY);
    }

    void HoldHeadInCloset()
    {
        if (head == null || originT == null) return;
        hideBlend = Mathf.MoveTowards(hideBlend, 1f, Time.deltaTime / 0.8f);
        Vector3 h = head.position;
        Vector3 flat = new Vector3(h.x, 0f, h.z) - hideAnchor;
        Vector3 excess = flat.magnitude > closetLean ? flat - flat.normalized * closetLean : Vector3.zero;
        Vector3 shift = new Vector3(-excess.x, hideHeadY - h.y, -excess.z);
        // Eerst rustig naar zijn plek zakken (geen sprong), daarna blijft het hoofd daar vast.
        if (hideBlend < 1f) shift *= Mathf.Clamp01(Time.deltaTime * 4f);
        originT.position += shift;
    }

    /// <summary>Springen geeft alleen glitches (door plafonds en muren): elke jump-provider op de XR-rig gaat uit.</summary>
    void DisableJumping()
    {
        if (originT == null) return;
        int n = 0;
        foreach (var b in originT.GetComponentsInChildren<Behaviour>(true))
            if (b != null && b.GetType().Name.IndexOf("Jump", StringComparison.OrdinalIgnoreCase) >= 0) { b.enabled = false; n++; }
        if (n > 0) Debug.Log($"[Home Together] Springen uitgezet ({n} jump-provider(s)).");
    }

    void LateUpdate()
    {
        KeepHeadInCloset();
        if (climbing) return; // tijdens het klimmen door het raam stuurt ClimbOut de speler
        if (hiding) { HoldHeadInCloset(); return; } // geen vloer-check: het lichaam zakt in de kast bewust iets door de vloer
        if (!guardReady || originT == null || DesktopTestRig.Noclip) return;
        KeepHeadOutOfWalls();
        bool ground = Physics.Raycast(originT.position + Vector3.up * 0.5f, Vector3.down, 2.5f, ~0, QueryTriggerInteraction.Ignore);
        if (ground) { lastSafe = originT.position; return; }
        var cc = originT.GetComponent<CharacterController>();
        bool was = cc != null && cc.enabled;
        if (was) cc.enabled = false;
        originT.position = lastSafe;
        if (was) cc.enabled = true;
    }

    void Update()
    {
        // De stap staat alleen in de Console (en de Inspector), nooit in beeld.
        if (step != loggedStep) { loggedStep = step; if (step != "") Debug.Log("[Home Together] Stap: " + step); }
#if ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current;
        if (kb == null) return;
        if (activeVote != null && Options.TryGetValue(activeVote.id, out var opts))
        {
            if (kb.digit1Key.wasPressedThisFrame) activeVote.forced = opts[0];
            if (kb.digit2Key.wasPressedThisFrame) activeVote.forced = opts[1];
        }
        if (kb.nKey.wasPressedThisFrame) debugSkip = true;
        if (kb.jKey.wasPressedThisFrame) debugTogether = true;
        if (Application.isEditor || DesktopTestRig.Active) TestEndingKeys(kb); // 7/8/9/0 = meteen naar een einde
#endif
    }

    // ---------- Opbouw ----------

    void Setup()
    {
        session = FindFirstObjectByType<SessionClient>();
        Debug.Log("[Home Together] Start game loop. " + (Online ? "Online, sessie " + session.Code : "Offline: Kevin beslist zelf (1/2 = keuze forceren in de Editor)."));
        P = ComputePoints(head.position, head.forward, Story.FloorY(head));
        var xrOrigin = FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>();
        originT = xrOrigin != null ? xrOrigin.transform : null;
        if (originT != null) { lastSafe = originT.position; guardReady = true; }
        DisableJumping();

        // Achterdeur en kelderdeur: de VR-deur het dichtst bij de marker.
        var backDoorObj = Named(Names.backDoor, P.tree);
        backDoor = backDoorObj != null ? Story.MakeDoor(backDoorObj) : NearestDoor(P.backDoor, 6f, null);
        Vector3 hinge = backDoorObj != null ? Story.Center(backDoorObj) : backDoor != null ? backDoor.transform.position : P.backDoor;
        doorOut = Story.FlatDir(hinge, P.backDoor, Story.FlatDir(P.tree, hinge, -P.right));
        if (backDoor == null) doorOut = Story.FlatDir(P.tree, P.backDoor, -P.right);
        else
        {
            // Buiten = loodrecht op het (dichte) deurblad, weg van het midden van het huis. De richting naar de marker
            // liep langs de muur in plaats van door de deur (de inbreker liep zo tegen de muur, Renzo 30/11).
            var lb = Story.Bounds(backDoor.gameObject);
            Vector3 axis = lb.size.x < lb.size.z ? Vector3.right : Vector3.forward;
            Transform house = FindHouseRoot(Named(Names.tree, P.tree));
            Vector3 inside = house != null ? Story.Bounds(house.gameObject).center : P.tree;
            doorOut = Vector3.Dot(Story.Flat(lb.center - inside), axis) >= 0f ? axis : -axis;
            hinge = lb.center;
        }
        doorInside = Floor(hinge - doorOut * 1.0f, 0f);
        doorOutside = Floor(hinge + doorOut * 1.3f, 0f);
        if (backDoor != null)
        {
            backDoor.Locked = true;
            backDoorOutAngle = OutwardAngle(backDoor, doorOut, Mathf.Abs(backDoorOpenAngle));
        }
        Debug.Log($"[Home Together] Achterdeur: buiten = {doorOut}, binnen {doorInside}, buiten {doorOutside}, openen naar buiten = {backDoorOutAngle} graden.");

        var cellarObj = Named(Names.cellarDoor, P.tree);
        cellarDoor = cellarObj != null ? Story.MakeDoor(cellarObj) : NearestDoor(P.cellarDoor, 2.5f, backDoor);
        if (cellarDoor == backDoor) cellarDoor = null;
        if (cellarDoor != null) cellarDoor.Locked = true;
        // Binnendeuren (Interior_Door) kun je altijd zelf open maken. De achterdeur en kelderdeur volgen het verhaal.
        // Alle andere buitendeuren gaan op slot.
        // Uitzondering (Renzo, 30/11): de binnendeur onder 'lockedDoorParent' blijft op slot en rammelt als Kevin hem probeert.
        int lockedDoors = 0, freeDoors = 0;
        foreach (var d in FindObjectsByType<VRDoor>(FindObjectsSortMode.None))
        {
            if (d == backDoor || d == cellarDoor) continue;
            bool interior = d.name == "Interior_Door";
            bool storyLocked = interior && d.transform.parent != null && !string.IsNullOrWhiteSpace(lockedDoorParent)
                               && string.Equals(d.transform.parent.name.Trim(), lockedDoorParent.Trim(), StringComparison.OrdinalIgnoreCase);
            d.Locked = !interior || storyLocked;
            if (storyLocked) SetupLockedDoor(d);
            if (interior && !storyLocked) freeDoors++; else lockedDoors++;
        }
        if (lockedDoor == null && !string.IsNullOrWhiteSpace(lockedDoorParent))
            Debug.LogWarning($"[Home Together] Geen Interior_Door onder '{lockedDoorParent}' gevonden: geen deur op slot.");
        Debug.Log($"[Home Together] Deuren: achterdeur '{(backDoor != null ? backDoor.name : "-")}', kelderdeur '{(cellarDoor != null ? cellarDoor.transform.parent?.name + "/" + cellarDoor.name : "-")}', {freeDoors} binnendeuren vrij, {lockedDoors} buitendeuren op slot.");

        // De inbreker staat nog niet klaar: zijn eigen loopscript gaat uit, wij sturen hem.
        rob = Named(Names.burglar, P.tree);
        if (rob != null)
        {
            var walker = rob.GetComponent<RobWalkToTrigger>();
            if (walker != null) walker.enabled = false;
            robAnim = rob.GetComponentInChildren<Animator>();
            rob.SetActive(false);
        }
        // Het busje van de inbreker (scene-object "Inbrekersbusje", Tools > Kerst): staat er pas als het in stap 1 aankomt.
        var vanObj = GameObject.Find("Inbrekersbusje");
        van = vanObj != null ? vanObj.transform : null;
        if (van != null) van.gameObject.SetActive(false);

        dog = Named(Names.dog, P.tree);
        if (dog == null) dog = Story.FindContains("dog", "hotdog");
        if (dog != null)
        {
            dogAnim = dog.GetComponentInChildren<Animator>();
            dog.SetActive(false);
        }

        SetupNote();
        SetupPhone();
        SetupFlashlight();
        SetupFuseBox();

        closet = Named(Names.closet, P.tree);
        SetupClosetDoors();
        closetLight = Story.MakeLight("Kastlampje", P.closet + Vector3.up * 0.6f, LightType.Point, new Color(1f, 0.75f, 0.45f), 0f, 2.5f, transform);
        marleyLight = Story.MakeLight("Licht bij Marley", P.marley + Vector3.up * 3f, LightType.Point, new Color(1f, 0.85f, 0.6f), 0f, 25f, transform);
        SetupCellarLure();

        SetupEscapeWindow();
        SetupMarleyDoor();
        SetupHedges();

        // Tuinraam: de delen in de buurt van de marker.
        var namedWin = Named(Names.gardenWindow, P.gardenWindow);
        if (namedWin != null)
        {
            foreach (var t in namedWin.GetComponentsInChildren<Transform>(true)) windowParts.Add(t.gameObject);
        }
        var win = namedWin != null ? null : Story.FindNearest("Window", P.gardenWindow, 2.5f);
        if (win != null)
        {
            Transform root = win.transform;
            while (root.parent != null && Vector3.Distance(Story.Center(root.parent.gameObject), P.gardenWindow) < 1.2f
                   && Story.Bounds(root.parent.gameObject).size.magnitude < 4f)
                root = root.parent;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name.IndexOf("Glass", StringComparison.OrdinalIgnoreCase) >= 0 || t.name.IndexOf("WindowA", StringComparison.OrdinalIgnoreCase) >= 0
                    || t.name.IndexOf("WindowB", StringComparison.OrdinalIgnoreCase) >= 0)
                    windowParts.Add(t.gameObject);
        }

        // Lichten in huis (de boom gaat als laatste uit). Alleen lampen van het huis zelf, niet de straatlantaarns.
        Transform houseRoot = FindHouseRoot(Named(Names.tree, P.tree));
        houseBounds = houseRoot != null ? Story.Bounds(houseRoot.gameObject) : new Bounds(P.tree, Vector3.one * 20f);
        houseBounds.Expand(0.5f);
        foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            if (!l.enabled || l.type == LightType.Directional || l.transform.IsChildOf(transform) || l == flashBeam) continue;
            if (houseRoot != null ? !(l.transform.IsChildOf(houseRoot) || houseBounds.Contains(l.transform.position))
                                  : Story.FlatDist(l.transform.position, P.tree) > 18f) continue;
            if (flashlight != null && l.transform.IsChildOf(flashlight.transform)) continue;
            if (Story.FlatDist(l.transform.position, P.tree) < 1.5f) treeLights.Add(l); else houseLights.Add(l);
            // De lampen van het huis zitten niet in de gebakken lightmap: het zijn realtime lampen. URP geeft elk object
            // maar een paar lampen; "Important" zorgt dat de huislampen altijd voorrang krijgen op de verhaal-lichtjes
            // (gloed briefje, telefoonlampje, Marleys lamp...). Anders verdrong zo'n lichtje een huislamp en leek die uit te gaan.
            if (!l.bakingOutput.isBaked) l.renderMode = LightRenderMode.ForcePixel;
        }

        AddMissingColliders(houseRoot);
        SetupBoobyTrap();
        SetupCandyCane();

        // Ambient geluid op het echte voorwerp (klok); zonder klok op een vaste plek in de kamer.
        var clockObj = Story.FindContains("clock", "block");
        clock = StorySounds.Play("tick", clockObj != null ? Story.Center(clockObj) : Floor(P.start - P.right * 2f, 1.8f), 0.35f, true);
    }

    /// <summary>
    /// Meubels zonder collider: de speler (en de inbreker, via het padzoeken) liepen er dwars doorheen.
    /// Elk object op lichaamshoogte in het huis zonder collider krijgt een doos rond zijn mesh.
    /// </summary>
    void AddMissingColliders(Transform houseRoot)
    {
        if (houseRoot == null) return;
        int added = 0;
        float floorY = P.floorY;
        foreach (var mf in houseRoot.GetComponentsInChildren<MeshFilter>(false))
        {
            var go = mf.gameObject;
            if (mf.sharedMesh == null || go.GetComponent<Collider>() != null || go.GetComponentInParent<VRDoor>() != null) continue;
            var r = go.GetComponent<MeshRenderer>();
            if (r == null || !r.enabled) continue;
            string n = go.name.ToLowerInvariant();
            if (n.Contains("glass") || n.Contains("window") || n.Contains("light") || n.Contains("lamp") || n.Contains("door") || n.Contains("handle") || n.Contains("pommel") || n.Contains("curtain")) continue;
            var b = r.bounds;
            if (b.min.y > floorY + 1.0f || b.max.y < floorY + 0.3f) continue;        // niet op lichaamshoogte
            if (Mathf.Max(b.size.x, b.size.z) < 0.25f) continue;                       // te klein
            if (b.size.y < 0.3f && b.min.y < floorY + 0.15f) continue;                 // plat op de vloer (kleed, tegel); een zitkussen telt wel (de tafel stond in de zetel, 14/12)
            if (b.size.x > 8f || b.size.z > 8f) continue;                              // hele vloeren/muren hebben er al een
            var box = go.AddComponent<BoxCollider>();
            // Renderer bounds, not sharedMesh.bounds: with static batching sharedMesh is the combined mesh of the whole
            // batch, and the box ended up tens of metres away from the wall (players walked through walls, 14/12).
            box.center = go.transform.InverseTransformPoint(b.center);
            var s = go.transform.InverseTransformVector(b.size);
            box.size = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
            added++;
        }
        Debug.Log($"[Home Together] {added} meubels kregen een collider (speler en inbreker lopen er niet meer doorheen).");
    }

    Vector3 Floor(Vector3 v, float h) => new Vector3(v.x, P.floorY + h, v.z);

    /// <summary>Het huis van Kevin: de bovenste parent van de kerstboom met "House" in de naam.</summary>
    public static Transform FindHouseRoot(GameObject treeObj)
    {
        Transform root = null;
        for (var t = treeObj != null ? treeObj.transform : null; t != null; t = t.parent)
            if (t.name.IndexOf("House", StringComparison.OrdinalIgnoreCase) >= 0) root = t;
        return root;
    }

    float backDoorOutAngle = 95f;

    /// <summary>
    /// Openingshoek (+ of -) waarbij het deurblad naar buiten zwaait: beide kanten proberen en kijken welke kant
    /// het midden van het blad naar 'outDir' brengt (zoals bij de kast en het vluchtraam).
    /// </summary>
    static float OutwardAngle(VRDoor door, Vector3 outDir, float angle)
    {
        var t = door.transform;
        Vector3 up = t.parent != null ? t.parent.up : Vector3.up;
        Vector3 rel = Story.Center(door.gameObject) - t.position; // van het scharnier naar het midden van het blad
        float plus = Vector3.Dot(Quaternion.AngleAxis(angle, up) * rel - rel, outDir);
        float minus = Vector3.Dot(Quaternion.AngleAxis(-angle, up) * rel - rel, outDir);
        return plus >= minus ? angle : -angle;
    }

    VRDoor NearestDoor(Vector3 near, float max, VRDoor except)
    {
        VRDoor best = null;
        float bestD = max;
        foreach (var d in FindObjectsByType<VRDoor>(FindObjectsSortMode.None))
        {
            if (d == except) continue;
            float dist = Vector3.Distance(d.transform.position, near);
            if (dist < bestD) { bestD = dist; best = d; }
        }
        return best;
    }

    void SetupNote()
    {
        note = Named(Names.note, P.note);
        if (note == null)
        {
            var sticky = FindFirstObjectByType<StickyNote>(FindObjectsInactive.Include);
            note = sticky != null ? sticky.gameObject : null;
        }
        noteGlow = Story.MakeLight("Gloed briefje", P.note + Story.FlatDir(P.note, P.start, Vector3.zero) * 0.25f, LightType.Point, new Color(1f, 0.9f, 0.4f), 0f, 3f, transform);
        noteGlow.renderMode = LightRenderMode.ForcePixel;
        if (note == null)
        {
            Debug.LogWarning("[Home Together] Geen StickyNote gevonden: Kevin 'leest' het briefje door ernaar te kijken op Story_Briefje.");
            return;
        }
        noteBody = note.GetComponent<Rigidbody>();
        if (noteBody == null) noteBody = note.AddComponent<Rigidbody>();
        noteBody.isKinematic = true;
        noteBody.useGravity = false;
        // Dezelfde tekst als de opname (Engels).
        var stickyNote = note.GetComponent<StickyNote>();
        if (stickyNote != null && !string.IsNullOrWhiteSpace(noteText)) stickyNote.Text = noteText;
        // Text hidden on the fridge, so players have to grab the note to read it (ReadNote shows it again afterwards).
        var noteLabel = note.GetComponentInChildren<TMPro.TextMeshPro>();
        if (noteLabel != null) noteLabel.GetComponent<Renderer>().enabled = false;
        noteGrab = Story.AddInteractable<XRGrabInteractable>(note);
        noteGrab.throwOnDetach = false;
        // Vastpakken (E / grip-knop aan de binnenkant van de controller) = lezen: groot in beeld, mama leest voor.
        noteGrab.selectEntered.AddListener(_ => { if (!noteRead && !noteReading) StartCoroutine(ReadNote()); });
        noteGrab.enabled = false; // pas vanaf stap 2 (de keuken)
    }

    bool noteReading, noteRead;
    readonly List<Behaviour> frozenMovement = new List<Behaviour>();

    [Tooltip("Zo lang blijft het briefje in beeld als er (nog) geen voorlees-opname 'note' is.")]
    public float noteReadSecondsWithoutVoice = 6f;

    [Tooltip("Tekst op de post-it op de koelkast (Engels, zoals de opname 'note').")]
    [TextArea(2, 5)] public string noteText = "Kevin,\nDon't forget to lock all doors\nx Mom";

    /// <summary>
    /// Kevin leest het briefje: het komt groot voor zijn ogen, mama's stem leest het voor (geluid "note"), Kevin kan even
    /// niet lopen. Daarna hangt het briefje terug op de koelkast en kan het niet meer gepakt worden.
    /// </summary>
    IEnumerator ReadNote()
    {
        noteReading = true;
        noteGrab.enabled = false; // loslaten uit de hand: wij nemen het over
        if (looseNoteGrab != null) looseNoteGrab.enabled = false;
        yield return null;
        if (looseNote != null) { if (noteGlow != null) noteGlow.transform.SetParent(transform, true); Destroy(looseNote); }

        // Het briefje in de scene is "static" (samengevoegd met de keuken), dus verplaatsen werkt niet:
        // we tonen een leeskopie voor Kevins ogen en verbergen ondertussen het echte briefje.
        var originals = note.GetComponentsInChildren<Renderer>();
        foreach (var r in originals) r.enabled = false;
        var view = MakeNoteView();
        SetPlayerFrozen(true);

        var clip = StorySounds.Get("note");
        bool hasVoice = Resources.Load<AudioClip>("HomeTogetherSounds/note") != null;
        if (hasVoice) CallSubtitles.Play(StorySounds.Play("note", head.position + head.forward * 0.3f, 1f, false, head), noteSubtitles);
        float until = Time.time + (hasVoice && clip != null ? clip.length + 0.6f : noteReadSecondsWithoutVoice);
        while (Time.time < until && !Skip()) yield return null;

        // Terug op de koelkast, niet meer bruikbaar.
        Destroy(view);
        foreach (var r in originals) if (r != null) r.enabled = true;
        SetPlayerFrozen(false);
        noteRead = true;
        noteReading = false;
    }

    /// <summary>Leeskopie van de post-it: 20 cm groot op 35 cm voor de ogen, met dezelfde kleur en tekst.</summary>
    GameObject MakeNoteView()
    {
        var sticky = note.GetComponent<StickyNote>();
        var paperT = note.transform.Find("Paper");
        var paperR = paperT != null ? paperT.GetComponent<Renderer>() : note.GetComponentInChildren<Renderer>();

        var view = new GameObject("Briefje (lezen)");
        view.transform.SetParent(head, false);
        view.transform.localPosition = new Vector3(0f, -0.02f, 0.35f);
        view.transform.localRotation = Quaternion.identity;

        var paper = Story.Block("Papier", PrimitiveType.Cube, view.transform.position, new Vector3(0.2f, 0.2f, 0.002f), new Color(1f, 0.92f, 0.35f), view.transform, false);
        paper.transform.localPosition = Vector3.zero;
        paper.transform.localRotation = Quaternion.identity;
        if (paperR != null && paperR.sharedMaterial != null) paper.GetComponent<Renderer>().sharedMaterial = paperR.sharedMaterial;
        paper.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        var textGo = new GameObject("Tekst", typeof(RectTransform));
        textGo.transform.SetParent(view.transform, false);
        textGo.transform.localPosition = new Vector3(0f, 0f, -0.0015f); // net voor het papier, naar Kevin toe
        var tmp = textGo.AddComponent<TMPro.TextMeshPro>();
        var label = note.GetComponentInChildren<TMPro.TextMeshPro>();
        tmp.text = sticky != null ? sticky.Text : (label != null ? label.text : "");
        if (label != null && label.font != null) tmp.font = label.font;
        tmp.color = sticky != null ? sticky.InkColor : new Color(0.1f, 0.16f, 0.45f);
        tmp.alignment = TMPro.TextAlignmentOptions.Center;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 0.05f;
        tmp.fontSizeMax = 2f;
        tmp.rectTransform.sizeDelta = new Vector2(0.17f, 0.17f);
        return view;
    }

    /// <summary>Kevin kan even niet lopen of draaien met de joystick (en de testbesturing staat stil). Kijken kan wel.</summary>
    void SetPlayerFrozen(bool frozen)
    {
        DesktopTestRig.Frozen = frozen;
        if (frozen)
        {
            frozenMovement.Clear();
            var origin = FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>();
            if (origin == null) return;
            foreach (var b in origin.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.Locomotion.LocomotionProvider>())
                if (b.enabled) { b.enabled = false; frozenMovement.Add(b); }
        }
        else
        {
            foreach (var b in frozenMovement) if (b != null) b.enabled = true;
            frozenMovement.Clear();
        }
    }

    [Header("Telefoon")]
    [Tooltip("Zo dicht (meter, hoorn tot hoofd) moet Kevin de hoorn bij zijn oor houden om op te nemen.")]
    public float receiverEarDistance = 0.35f;
    [Tooltip("Zo lang (seconden) moet de hoorn aan zijn oor zijn voor het gesprek begint.")]
    public float receiverEarSeconds = 0.3f;

    [Header("Ondertitels (tijden in seconden van de opname)")]
    public CallSubtitles.Line[] marleyCallSubtitles =
    {
        new CallSubtitles.Line(0.0f, 1.45f, "<b>Marley:</b> Oh hello Kevin."),
        new CallSubtitles.Line(1.45f, 3.7f, "<b>Marley:</b> I am glad you picked up the phone."),
        new CallSubtitles.Line(3.7f, 6.3f, "<b>Marley:</b> I saw a van stopping next to your house."),
        new CallSubtitles.Line(6.3f, 9.8f, "<b>Marley:</b> If something happens, you know you can come to me."),
    };
    public CallSubtitles.Line[] voicemailSubtitles =
    {
        new CallSubtitles.Line(0.5f, 2.6f, "<b>Marley:</b> I saw a van stopping next to your house."),
        new CallSubtitles.Line(2.6f, 8.4f, "<b>Marley:</b> If something happens, you know you can come to me."),
    };
    public CallSubtitles.Line[] marleyDoorSubtitles =
    {
        new CallSubtitles.Line(0f, 4f, "<b>Marley:</b> Hold on a minute darling, I'm almost there!"),
    };
    public CallSubtitles.Line[] whisperSubtitles =
    {
        new CallSubtitles.Line(0f, 2.3f, "<b>Burglar:</b> I don't think anyone is home."),
    };
    public CallSubtitles.Line[] noteSubtitles =
    {
        new CallSubtitles.Line(0f, 2.6f, "<b>Mom:</b> Kevin, don't forget to lock all doors."),
        new CallSubtitles.Line(2.6f, 4.1f, "<b>Mom:</b> x Mom"),
    };
    // Timed on police.mp3 (8.7 s): the pause between the two sentences is at about 3.5-3.9 s.
    public CallSubtitles.Line[] policeSubtitles =
    {
        new CallSubtitles.Line(0f, 3.7f, "<b>Police:</b> Kevin, this is the police. Everything is alright now."),
        new CallSubtitles.Line(3.7f, 8.7f, "<b>Police:</b> The burglar is gone and you are safe. You can come inside now."),
    };
    [Tooltip("Hint als Kevin de hoorn vasthoudt maar niet aan zijn oor brengt.")]
    public string receiverEarHint = "Hold the receiver to your ear";

    void SetupPhone()
    {
        phone = Named(Names.phone, P.phone) ?? FindPhone();
        if (phone == null)
        {
            phone = Story.Block("Telefoon (story)", PrimitiveType.Cube, P.phone, new Vector3(0.18f, 0.26f, 0.09f), new Color(0.2f, 0.05f, 0.05f), transform);
            Story.Block("Hoorn", PrimitiveType.Capsule, P.phone + Vector3.up * 0.05f + Story.FlatDir(P.phone, P.start, Vector3.forward) * 0.06f,
                new Vector3(0.05f, 0.11f, 0.05f), new Color(0.1f, 0.1f, 0.1f), phone.transform, true);
        }
        SetupReceiver();
        phoneLight = Story.MakeLight("Rood lampje telefoon", P.phone + Story.FlatDir(P.phone, P.start, Vector3.zero) * 0.15f, LightType.Point, Color.red, 0f, 1.5f, transform);
    }

    /// <summary>
    /// De hoorn wordt een echt grijpbaar voorwerp (XRGrabInteractable). Opnemen = de hoorn vastpakken (grip) en aan je
    /// oor houden; één keer op een knop drukken is niet meer genoeg. Loslaten = de hoorn gaat terug op de haak.
    /// Heeft de telefoon al een XRGrabInteractable (in de scene gezet), dan wordt die gebruikt.
    /// </summary>
    void SetupReceiver()
    {
        // Oud: een XRSimpleInteractable op de hele telefoon (1 klik = opnemen). Die zou de grip opvangen: weg ermee.
        foreach (var simple in phone.GetComponentsInChildren<XRSimpleInteractable>(true)) Destroy(simple);

        receiverGrab = phone.GetComponentInChildren<XRGrabInteractable>(true);
        receiver = receiverGrab != null ? receiverGrab.transform : FindReceiver(phone);
        if (receiverGrab == null)
        {
            Story.EnsureCollider(receiver.gameObject, 0.04f);
            receiverGrab = receiver.gameObject.AddComponent<XRGrabInteractable>(); // zet zelf een Rigidbody erbij
        }
        var body = receiver.GetComponent<Rigidbody>();
        if (body == null) body = receiver.gameObject.AddComponent<Rigidbody>();
        body.isKinematic = true; // ligt op de haak en valt niet: loslaten = terug op de haak
        body.useGravity = false;
        receiverGrab.throwOnDetach = false;
        receiverGrab.useDynamicAttach = true; // vastpakken waar je hand is
        receiverGrab.retainTransformParent = true;
        // The controllers' Near-Far Interactors use far attach mode Far: grabbed from a distance, the receiver stayed
        // on the ray. Near = it jumps into your hand at once.
        receiverGrab.farAttachMode = UnityEngine.XR.Interaction.Toolkit.Attachment.InteractableFarAttachMode.Near;

        receiverHomeParent = receiver.parent;
        receiverHomePos = receiver.localPosition;
        receiverHomeRot = receiver.localRotation;
        receiverGrab.selectExited.AddListener(_ => { if (isActiveAndEnabled) StartCoroutine(HangUpReceiver()); });
        receiverGrab.enabled = false; // pas vastpakken als de telefoon rinkelt
        Debug.Log($"[Home Together] Telefoon: hoorn = '{receiver.name}' (vastpakken en aan je oor houden om op te nemen).");
    }

    /// <summary>De hoorn in het telefoonmodel: een kind met receiver/handset/hoorn in de naam, anders de hele telefoon.</summary>
    static Transform FindReceiver(GameObject phoneObj)
    {
        foreach (var t in phoneObj.GetComponentsInChildren<Transform>(true))
        {
            if (t == phoneObj.transform) continue;
            string n = t.name.ToLowerInvariant();
            if ((n.Contains("receiver") || n.Contains("handset") || n.Contains("hoorn")) && t.GetComponentInChildren<Renderer>() != null) return t;
        }
        return phoneObj.transform;
    }

    /// <summary>Losgelaten: de hoorn glijdt terug op de haak.</summary>
    IEnumerator HangUpReceiver()
    {
        yield return null; // XRI zet eerst zijn eigen rigidbody-stand terug
        if (receiverGrab == null || receiverGrab.isSelected) yield break;
        var body = receiver.GetComponent<Rigidbody>();
        if (body != null) { body.isKinematic = true; body.useGravity = false; }
        if (receiver.parent != receiverHomeParent) receiver.SetParent(receiverHomeParent, true);
        Vector3 p0 = receiver.localPosition;
        Quaternion r0 = receiver.localRotation;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.35f)
        {
            if (receiverGrab.isSelected) yield break; // opnieuw vastgepakt
            receiver.localPosition = Vector3.Lerp(p0, receiverHomePos, t);
            receiver.localRotation = Quaternion.Slerp(r0, receiverHomeRot, t);
            yield return null;
        }
        receiver.localPosition = receiverHomePos;
        receiver.localRotation = receiverHomeRot;
    }

    /// <summary>Na het gesprek: de hoorn op slot zodra Kevin hem loslaat (niet uit zijn hand trekken).</summary>
    IEnumerator LockReceiverWhenHungUp(float notBefore)
    {
        while (receiverGrab != null && (Time.time < notBefore || receiverGrab.isSelected)) yield return null;
        if (receiverGrab != null) receiverGrab.enabled = false;
    }

    float receiverEarSince = -1f, receiverHeldSince = -1f;
    bool receiverHintShown;

    /// <summary>
    /// Opgenomen = de hoorn is vastgepakt én aan Kevins oor (dicht bij zijn hoofd). Met de testbesturing zonder bril
    /// (E = vastpakken) hangt de hoorn vast voor de camera; daar telt vastpakken als opnemen.
    /// </summary>
    bool ReceiverAtEar()
    {
        if (receiverGrab == null || !receiverGrab.enabled || !receiverGrab.isSelected)
        {
            receiverEarSince = receiverHeldSince = -1f;
            return false;
        }
        if (receiverHeldSince < 0f) receiverHeldSince = Time.time;
        if (DesktopTestRig.Active) return true;
        bool atEar = Vector3.Distance(Story.Center(receiver.gameObject), head.position) < receiverEarDistance;
        if (!atEar)
        {
            receiverEarSince = -1f;
            // Houdt hij de hoorn al even vast zonder hem aan zijn oor te brengen: een korte hint.
            if (!receiverHintShown && Time.time - receiverHeldSince > 2.5f) { receiverHintShown = true; CallSubtitles.Hint(receiverEarHint, 3f); }
            return false;
        }
        if (receiverEarSince < 0f) receiverEarSince = Time.time;
        return Time.time - receiverEarSince >= receiverEarSeconds;
    }

    void SetupFlashlight()
    {
        flashlight = Named(Names.flashlight, P.flashlight) ?? FindFlashlight();
        if (flashlight == null)
        {
            flashlight = Story.Block("Flashlight (story)", PrimitiveType.Cylinder, P.flashlight, new Vector3(0.05f, 0.1f, 0.05f), new Color(0.15f, 0.15f, 0.2f), transform);
            flashlight.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var rb = flashlight.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            var beam = Story.MakeLight("Spot Light", flashlight.transform.position, LightType.Spot, new Color(1f, 0.95f, 0.8f), 4f, 15f, flashlight.transform);
            beam.transform.rotation = Quaternion.LookRotation(flashlight.transform.up);
            beam.spotAngle = 40f;
        }
        flashGrab = Story.AddInteractable<XRGrabInteractable>(flashlight);
        flashBeam = flashlight.GetComponentInChildren<Light>(true);
        if (flashBeam != null) flashBeam.enabled = false;
        if (flashBeam != null)
        {
            // Greep zo leggen dat de straal naar voren wijst: in de hand (en met de testhand) schijnt hij waar je naar wijst.
            Vector3 beamFwd = flashBeam.transform.forward;
            Vector3 up = Mathf.Abs(Vector3.Dot(beamFwd, flashlight.transform.up)) > 0.9f ? flashlight.transform.forward : flashlight.transform.up;
            var grip = new GameObject("Greep (straal vooruit)").transform;
            grip.SetParent(flashlight.transform, false);
            grip.SetPositionAndRotation(flashlight.transform.position, Quaternion.LookRotation(beamFwd, up));
            flashGrab.attachTransform = grip;
            flashGrab.useDynamicAttach = false;
        }
        // Echte physics: de zaklamp ligt met zwaartekracht op het aanrecht en valt als je hem loslaat (zweeft nooit).
        Story.EnsureCollider(flashlight, 0.04f);
        var flashBody = flashGrab.GetComponent<Rigidbody>(); // XRGrabInteractable gebruikt de Rigidbody op zijn eigen object
        if (flashBody == null) flashBody = flashlight.GetComponent<Rigidbody>();
        if (flashBody == null) flashBody = flashlight.AddComponent<Rigidbody>();
        flashBody.mass = Mathf.Max(flashBody.mass, 0.3f);
        SupportFromBelow(flashlight);
        MakeDynamic(flashBody);
        flashGrab.selectExited.AddListener(_ => StartCoroutine(DropAfterRelease(flashGrab, flashBody)));
        flashGrab.enabled = false; // op slot tot het publiek "zaklamp" kiest
    }

    IEnumerator DropAfterRelease(XRGrabInteractable grab, Rigidbody body)
    {
        yield return null; // XRI zet eerst zijn eigen rigidbody-stand terug
        if (body != null && grab != null && !grab.isSelected && body.transform.parent != head) MakeDynamic(body);
    }

    static void MakeDynamic(Rigidbody body)
    {
        body.isKinematic = false;
        body.useGravity = true;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        body.WakeUp();
    }

    /// <summary>
    /// Heeft het meubel onder een voorwerp geen collider (het aanrecht uit het pakket), dan valt het met physics
    /// tot op de vloer. Dan komt er een onzichtbaar plankje net onder, zodat het blijft liggen waar het lag.
    /// </summary>
    void SupportFromBelow(GameObject go)
    {
        var b = Story.Bounds(go);
        if (b.min.y < P.floorY + 0.1f) return;
        Vector3 from = new Vector3(b.center.x, b.min.y + 0.02f, b.center.z);
        // Hoogste collider eronder (binnen 1,5 m).
        float hitTop = float.NegativeInfinity;
        foreach (var h in Physics.RaycastAll(from, Vector3.down, 1.5f, ~0, QueryTriggerInteraction.Ignore))
            if (!h.collider.transform.IsChildOf(go.transform) && !h.collider.transform.IsChildOf(transform)) hitTop = Mathf.Max(hitTop, h.point.y);
        // Hoogste meubel eronder zonder collider (bovenkant van zijn mesh, niet hoger dan het voorwerp zelf).
        float meshTop = float.NegativeInfinity;
        foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            if (r.transform.IsChildOf(go.transform) || r.transform.IsChildOf(transform) || !r.enabled) continue;
            var rb = r.bounds;
            if (b.center.x < rb.min.x || b.center.x > rb.max.x || b.center.z < rb.min.z || b.center.z > rb.max.z) continue;
            if (rb.max.y > b.min.y + 0.03f || rb.max.y < b.min.y - 1.5f || rb.size.y > 3f) continue;
            meshTop = Mathf.Max(meshTop, rb.max.y);
        }
        float surface = Mathf.Max(hitTop, meshTop);
        if (float.IsNegativeInfinity(surface) || surface < P.floorY + 0.1f) return; // valt gewoon op de vloer
        // Het voorwerp hing in de lucht (de marker lag boven het aanrecht): leg het er echt op (Renzo 02/12).
        float drop = b.min.y - surface;
        if (drop > 0.003f) go.transform.position -= Vector3.up * (drop - 0.002f);
        if (meshTop <= hitTop + 0.01f) return; // er ligt al een collider onder
        var shelf = new GameObject("Onzichtbaar plankje (" + go.name + ")");
        shelf.transform.SetParent(transform, false);
        shelf.transform.position = new Vector3(b.center.x, surface - 0.01f, b.center.z);
        var box = shelf.AddComponent<BoxCollider>();
        box.size = new Vector3(Mathf.Max(b.size.x, 0.25f) + 0.15f, 0.02f, Mathf.Max(b.size.z, 0.25f) + 0.15f);
    }

    Vector3 knobRest;

    /// <summary>
    /// De hele stroomkast (Shield Metall) is het ding dat Kevin vastpakt (geen rode hendel meer, Renzo 30/11).
    /// Zijn 'Main Knob' staat naar beneden geschoven tot Kevin de stroom terugzet; dan schuift hij snel omhoog.
    /// </summary>
    void SetupFuseBox()
    {
        fuseBox = Named(Names.fuseBox, P.fuseBox);
        if (fuseBox == null)
        {
            Vector3 facing = Story.FlatDir(P.fuseBox, P.cellarDoor, P.forward);
            fuseBox = Story.Block("Zekeringkast (story)", PrimitiveType.Cube, P.fuseBox, new Vector3(0.4f, 0.5f, 0.12f), new Color(0.45f, 0.47f, 0.5f), transform);
            fuseBox.transform.rotation = Quaternion.LookRotation(facing);
            Debug.LogWarning($"[Home Together] Geen '{Names.fuseBox}' gevonden: er staat een eenvoudige grijze kast op Story_Zekeringkast.");
        }
        else BoxColliderAround(fuseBox);
        leverTouch = fuseBox.GetComponent<XRSimpleInteractable>();
        if (leverTouch == null) leverTouch = fuseBox.AddComponent<XRSimpleInteractable>(); // na de collider: die neemt hij mee
        leverTouch.enabled = false;

        foreach (var t in fuseBox.GetComponentsInChildren<Transform>(true))
            if (string.Equals(t.name.Trim(), "Main Knob", StringComparison.OrdinalIgnoreCase)) { knob = t; break; }
        if (knob == null) { Debug.LogWarning($"[Home Together] Geen 'Main Knob' onder '{fuseBox.name}': er schuift niets bij de stroom."); return; }
        var mf = knob.GetComponent<MeshFilter>();
        if (mf != null && mf.sharedMesh != null && mf.sharedMesh.name.StartsWith("Combined Mesh"))
            Debug.LogWarning("[Home Together] 'Main Knob' is static gebatcht en kan niet bewegen. Zet 'Batching Static' uit op de stroomkast (of laat HomeTogetherSceneFix dat doen).");
        knobRest = knob.localPosition;
        // Naar beneden (in de wereld), in de assen van zijn parent.
        Vector3 down = knob.parent != null ? knob.parent.InverseTransformDirection(Vector3.down) : Vector3.down;
        knob.localPosition = knobRest + down.normalized * fuseKnobDrop;
    }

    Transform knob;

    IEnumerator SlideKnobUp(float seconds)
    {
        if (knob == null) yield break;
        Vector3 from = knob.localPosition;
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            knob.localPosition = Vector3.Lerp(from, knobRest, t / seconds);
            yield return null;
        }
        knob.localPosition = knobRest;
    }

    /// <summary>Eén BoxCollider rond alle meshes, in de eigen assen van het object (ook als het gedraaid staat).</summary>
    static void BoxColliderAround(GameObject go)
    {
        if (go.GetComponent<Collider>() != null) return;
        var t = go.transform;
        bool any = false;
        var local = new Bounds();
        foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            var mb = mf.sharedMesh.bounds; // in de assen van de mesh zelf: geen te grote wereld-bounds bij een scheve kast
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 p = t.InverseTransformPoint(mf.transform.TransformPoint(corner));
                if (!any) { local = new Bounds(p, Vector3.zero); any = true; } else local.Encapsulate(p);
            }
        }
        if (!any) { Story.EnsureCollider(go); return; }
        var box = go.AddComponent<BoxCollider>();
        box.center = local.center;
        box.size = Vector3.Max(local.size, Vector3.one * 0.05f);
    }

    /// <summary>
    /// Het punt op de voorkant van een kast (het vlak dat naar 'facing' kijkt) en de richting van dat vlak.
    /// Eerst met een straal op de colliders, anders met de echte (gedraaide) vorm van het model in plaats van
    /// de wereld-bounds, die bij een scheve kast te groot zijn (dan zweeft de hendel ervoor).
    /// </summary>
    static void FrontFace(GameObject box, Vector3 facing, out Vector3 face, out Vector3 normal)
    {
        Vector3 c = Story.Center(box);
        float best = float.PositiveInfinity;
        face = c; normal = facing;
        bool hit = false;
        foreach (var h in Physics.RaycastAll(c + facing * 1.5f + Vector3.up * 0.1f, -facing, 1.6f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (!h.collider.transform.IsChildOf(box.transform) || h.distance >= best) continue;
            best = h.distance; face = h.point - Vector3.up * 0.1f; normal = h.normal; hit = true;
        }
        if (hit) { normal = Story.FlatDir(Vector3.zero, normal, facing); return; }

        // Grootste mesh van de kast, in zijn eigen assen.
        MeshFilter mf = null; float size = -1f;
        foreach (var f in box.GetComponentsInChildren<MeshFilter>())
        {
            if (f.sharedMesh == null) continue;
            float s = f.sharedMesh.bounds.size.sqrMagnitude * f.transform.lossyScale.sqrMagnitude;
            if (s > size) { size = s; mf = f; }
        }
        if (mf == null)
        {
            var b = Story.Bounds(box);
            face = c + facing * (Mathf.Abs(facing.x) * b.extents.x + Mathf.Abs(facing.z) * b.extents.z);
            return;
        }
        var t = mf.transform;
        var mb = mf.sharedMesh.bounds;
        Vector3[] axes = { t.right, -t.right, t.forward, -t.forward, t.up, -t.up };
        Vector3[] local = { Vector3.right, Vector3.left, Vector3.forward, Vector3.back, Vector3.up, Vector3.down };
        int bi = 0; float bd = -2f;
        for (int i = 0; i < 6; i++)
        {
            float d = Vector3.Dot(Story.Flat(axes[i]).normalized, facing);
            if (Mathf.Abs(axes[i].y) < 0.7f && d > bd) { bd = d; bi = i; }
        }
        Vector3 localFace = mb.center + Vector3.Scale(local[bi], mb.extents);
        face = t.TransformPoint(localFace);
        normal = Story.FlatDir(Vector3.zero, axes[bi], facing);
    }

    // ---------- Hulpjes voor wachten en kijken ----------

    bool Near(Vector3 p, float r) => Story.FlatDist(head.position, p) < r;
    bool Looking(Vector3 p, float angle) => Vector3.Angle(head.forward, p - head.position) < angle;
    bool InKitchen() => Near(P.note, 2.3f);
    bool InHall() => Near(doorInside, 3f) || Near(P.attic, 2f);
    bool InLiving() => Near(P.tree, 3.5f);

    bool Dwell(string key, bool condition, float seconds)
    {
        float v = condition ? (dwell.TryGetValue(key, out var x) ? x : 0f) + Time.deltaTime : 0f;
        dwell[key] = v;
        return v >= seconds;
    }

    bool Skip()
    {
        if (!debugSkip) return false;
        debugSkip = false;
        return true;
    }

    IEnumerator WaitFor(Func<bool> condition, float timeout = float.PositiveInfinity)
    {
        float end = Time.time + timeout;
        while (!condition() && Time.time < end && !Skip()) yield return null;
    }

    // Opnemen = de hoorn vastpakken en aan je oor houden (niet meer: één klik, of even naar de telefoon kijken).
    bool PhonePicked() => ReceiverAtEar();
    bool FlashTaken() => (flashGrab != null && flashGrab.isSelected) || Dwell("flash", flashlight != null && Near(flashlight.transform.position, 0.8f) && Looking(flashlight.transform.position, 30f), 1.2f);
    bool LeverPulled() => (leverTouch != null && leverTouch.isSelected) || Dwell("lever", NearFuseBox(1.0f) && Looking(knob != null ? knob.position : P.fuseBox, 35f), 0.8f);

    /// <summary>Dicht bij de stroomkast: gemeten tot de rand van de kast, niet tot het midden (de kast is ruim een meter groot).</summary>
    bool NearFuseBox(float r)
    {
        if (fuseBox == null) return Near(P.fuseBox, r);
        var b = Story.Bounds(fuseBox);
        Vector3 h = head.position;
        return Story.FlatDist(h, b.ClosestPoint(new Vector3(h.x, b.center.y, h.z))) < r;
    }
    bool InCloset()
    {
        if (Near(P.closet, closetRadius)) return true;
        if (closet == null) return false;
        var b = Story.Bounds(closet);
        b.Expand(new Vector3(0.3f, 10f, 0.3f));
        return b.Contains(head.position);
    }

    /// <summary>Een deur zonder klink kan Kevin niet vastpakken: die gaat open zodra hij ervoor staat (als hij niet op slot is).</summary>
    void OpenIfNoHandle(VRDoor door, Vector3 at, float angle)
    {
        if (door != null && !door.Locked && !door.HasHandles && Mathf.Abs(door.OpenAngle) < 5f && Near(at, 1.2f))
            door.SwingTo(angle, 90f);
    }

    bool OutsideWindow()
    {
        Vector3 outDir = escapeWindow != null ? escapeOut : Story.FlatDir(P.tree, P.gardenWindow, P.forward);
        return Vector3.Dot(Story.Flat(head.position - P.gardenWindow), outDir) > 0.4f;
    }

    // ---------- Stemmen ----------

    IEnumerator Vote(VoteRun run, int seconds, string message = "")
    {
        activeVote = run;
        if (Online)
        {
            VoteResult res = null;
            bool finished = false, stopSent = false;
            StartCoroutine(session.RunVote(run.id, seconds, r => { res = r; finished = true; }, message));
            while (!finished)
            {
                if ((run.stop || run.forced != "") && !stopSent)
                {
                    stopSent = true;
                    StartCoroutine(session.StopVote());
                }
                yield return null;
            }
            if (res != null)
            {
                run.online = true;
                run.voteId = res.voteId;
                run.winner = res.winner ?? "";
            }
        }
        else
        {
            float end = Time.time + seconds;
            while (Time.time < end && !run.stop && run.forced == "") yield return null;
        }
        if (run.forced != "") run.winner = run.forced;
        Debug.Log($"[Home Together] Stemming {run.id}: {(run.winner == "" ? "gelijkspel / geen stemmen, Kevin beslist" : run.winner)}");
        run.done = true;
        if (activeVote == run) activeVote = null;
    }

    /// <summary>Bij gelijkspel telt wat Kevin doet. Zo kloppen de keuzes op de telefoons aan het einde.</summary>
    void KevinDecides(VoteRun run, string option)
    {
        if (run.winner == "" && run.online && run.voteId > 0) StartCoroutine(session.Decide(run.voteId, option));
        run.winner = option;
    }

    IEnumerator Together(string label, Action<bool> done)
    {
        bool ok = false;
        for (int attempt = 0; attempt < 2 && !ok; attempt++)
        {
            debugTogether = false;
            if (Online)
            {
                var before = session.LastTogether;
                yield return session.StartTogether(label, togetherSeconds);
                float end = Time.time + togetherSeconds + 4f;
                while (session.LastTogether == before && Time.time < end && !debugTogether) yield return null;
                ok = debugTogether || (session.LastTogether != null && session.LastTogether != before && session.LastTogether.success);
            }
            else
            {
                float end = Time.time + togetherSeconds;
                while (Time.time < end && !debugTogether) yield return null;
                ok = debugTogether;
            }
            Debug.Log($"[Home Together] Samen-actie poging {attempt + 1}: {(ok ? "gelukt" : "mislukt")}");
            if (!ok && attempt == 0) yield return new WaitForSeconds(1.5f);
        }
        done(ok);
    }

    // ---------- Booby trap: a side job for the waiting moments ----------

    readonly List<GameObject> trapItems = new List<GameObject>();

    /// <summary>
    /// A few things to grab (paint can, marbles, rope, box of nails). Purely a side job for the fixed waits: it blocks
    /// nothing and the story never checks it. The table they went on is gone (playtest 14/12: in the way, unused).
    /// </summary>
    void SetupBoobyTrap()
    {
        var avoid = new List<Vector3> { P.closet, doorInside, P.phone, P.gardenWindow, P.fuseBox, P.cellarDoor, P.note, P.flashlight, P.tree };

        // One thing near each room, on the floor.
        Vector3[] near = { P.note, doorInside, P.phone, P.tree };
        string[] names = { "Verfblik", "Knikkers", "Touw", "Doos spijkers" };
        for (int i = 0; i < names.Length; i++)
        {
            if (!FreeFloorSpot(near[i], new Vector3(0.3f, 0.25f, 0.3f), 0.8f, 3f, avoid, out var at)) continue;
            avoid.Add(at);
            var item = MakeTrapItem(names[i], at);
            var grab = Story.AddInteractable<XRGrabInteractable>(item);
            grab.throwOnDetach = false;
            grab.farAttachMode = UnityEngine.XR.Interaction.Toolkit.Attachment.InteractableFarAttachMode.Near;
            var body = item.GetComponent<Rigidbody>();
            body.mass = 0.5f;
            MakeDynamic(body);
            // Playtest 14/12: nobody saw you could do anything with these. A soft glow until you pick it up once.
            var glow = Story.MakeLight("Gloed " + names[i], at + Vector3.up * 0.35f, LightType.Point, new Color(1f, 0.85f, 0.5f), 0.6f, 1.2f, item.transform);
            grab.selectEntered.AddListener(_ => { if (glow != null) Destroy(glow.gameObject); });
            trapItems.Add(item);
        }
        Debug.Log($"[Home Together] Booby trap: {trapItems.Count} things to grab.");
        if (trapItems.Count > 0) StartCoroutine(TrapHint());
    }

    /// <summary>The candy cane on the kitchen counter can be picked up (playtest 14/12: everyone tried). Nothing else.</summary>
    void SetupCandyCane()
    {
        var cane = Named("Candy Cane", P.note);
        if (cane == null || Story.FlatDist(Story.Center(cane), P.note) > 4f) { Debug.LogWarning("[Home Together] No 'Candy Cane' in the kitchen."); return; }
        Story.EnsureCollider(cane, 0.03f);
        var grab = Story.AddInteractable<XRGrabInteractable>(cane);
        grab.throwOnDetach = false;
        var body = cane.GetComponent<Rigidbody>();
        body.mass = 0.2f;
        body.isKinematic = true; // it hangs in the kitchen: stays put until picked up, falls only once let go
        body.useGravity = false;
        grab.selectExited.AddListener(_ => StartCoroutine(DropAfterRelease(grab, body)));
    }

    /// <summary>The first time Kevin stands next to one of the trap things (and nobody is talking), he thinks out loud once.</summary>
    IEnumerator TrapHint()
    {
        yield return new WaitUntil(() => head != null && !CallSubtitles.Busy && trapItems.Exists(i => i != null && Near(i.transform.position, 1.5f)));
        const string text = "<b>Kevin:</b> Paint, marbles, rope... I could build a trap with this stuff. Let's collect it on that little table.";
        var voice = StorySounds.Play("tip_trap", head.position - head.up * 0.1f, 1f, false, head); // recorded like the tips (ElevenLabs, Kevin's voice)
        if (voice != null) voice.spatialBlend = 0.3f; // Kevin's own voice: in your head
        CallSubtitles.Play(voice, new[] { new CallSubtitles.Line(0f, voice != null ? voice.clip.length + 0.3f : 5f, text) });
    }

    GameObject MakeTrapItem(string name, Vector3 floorAt)
    {
        var root = new GameObject(name);
        root.transform.SetParent(transform, false);
        root.transform.position = floorAt;
        Collider col;
        switch (name)
        {
            case "Verfblik":
                Story.Block("Blik", PrimitiveType.Cylinder, floorAt + Vector3.up * 0.09f, new Vector3(0.16f, 0.09f, 0.16f), new Color(0.75f, 0.2f, 0.15f), root.transform, false);
                Story.Block("Deksel", PrimitiveType.Cylinder, floorAt + Vector3.up * 0.185f, new Vector3(0.165f, 0.006f, 0.165f), new Color(0.6f, 0.6f, 0.62f), root.transform, false);
                var c = root.AddComponent<CapsuleCollider>(); c.center = Vector3.up * 0.095f; c.radius = 0.08f; c.height = 0.19f; col = c;
                break;
            case "Knikkers":
                Story.Block("Pot", PrimitiveType.Cylinder, floorAt + Vector3.up * 0.07f, new Vector3(0.11f, 0.07f, 0.11f), new Color(0.7f, 0.85f, 0.95f), root.transform, false);
                Color[] colors = { Color.red, Color.blue, Color.green, Color.yellow, new Color(1f, 0.5f, 0f) };
                for (int k = 0; k < 5; k++)
                    Story.Block("Knikker", PrimitiveType.Sphere, floorAt + new Vector3((k % 3 - 1) * 0.03f, 0.15f + (k / 3) * 0.025f, (k % 2) * 0.02f - 0.01f), Vector3.one * 0.03f, colors[k], root.transform, false);
                var c2 = root.AddComponent<CapsuleCollider>(); c2.center = Vector3.up * 0.08f; c2.radius = 0.06f; c2.height = 0.17f; col = c2;
                break;
            case "Touw":
                for (int k = 0; k < 3; k++)
                    Story.Block("Lus", PrimitiveType.Cylinder, floorAt + Vector3.up * (0.015f + k * 0.03f), new Vector3(0.28f - k * 0.04f, 0.015f, 0.28f - k * 0.04f), new Color(0.75f, 0.62f, 0.38f), root.transform, false);
                var b = root.AddComponent<BoxCollider>(); b.center = Vector3.up * 0.045f; b.size = new Vector3(0.28f, 0.09f, 0.28f); col = b;
                break;
            default:
                Story.Block("Doos", PrimitiveType.Cube, floorAt + Vector3.up * 0.05f, new Vector3(0.18f, 0.1f, 0.12f), new Color(0.2f, 0.35f, 0.6f), root.transform, false);
                var b2 = root.AddComponent<BoxCollider>(); b2.center = Vector3.up * 0.05f; b2.size = new Vector3(0.18f, 0.1f, 0.12f); col = b2;
                break;
        }
        root.AddComponent<Rigidbody>();
        return root;
    }

    /// <summary>A free spot on Kevin's floor (indoors, nothing in the way, away from the story places) near 'near'.</summary>
    bool FreeFloorSpot(Vector3 near, Vector3 size, float minR, float maxR, List<Vector3> avoid, out Vector3 spot)
    {
        for (float r = minR; r <= maxR; r += 0.4f)
            for (int a = 0; a < 16; a++)
            {
                Vector3 p = Floor(near + Quaternion.Euler(0f, a * 22.5f, 0f) * Vector3.forward * r, 0f);
                spot = p;
                if (!houseBounds.Contains(p + Vector3.up)) continue;
                if (!Physics.Raycast(p + Vector3.up * 0.5f, Vector3.down, out var floorHit, 0.8f, ~0, QueryTriggerInteraction.Ignore) || Mathf.Abs(floorHit.point.y - P.floorY) > 0.08f) continue;
                if (!Physics.Raycast(p + Vector3.up, Vector3.up, 3f, ~0, QueryTriggerInteraction.Ignore)) continue; // indoors: a ceiling above
                bool far = true;
                foreach (var v in avoid) if (Story.FlatDist(v, p) < 1.3f) { far = false; break; }
                if (!far) continue;
                // Square footprint: the table is turned toward the tree afterwards, any rotation must fit.
                float half = Mathf.Max(size.x, size.z) / 2f + 0.15f;
                if (Physics.CheckBox(p + Vector3.up * (size.y / 2f + 0.03f), new Vector3(half, size.y / 2f, half), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)) continue;
                return true;
            }
        spot = near;
        return false;
    }

    // ---------- Tips when Kevin is stuck ----------

    [Serializable]
    public class Tip
    {
        [Tooltip("The tip is for every step whose name starts with this (see the 'step' status field).")] public string step;
        [Tooltip("Recording: Resources/HomeTogetherSounds/<sound> (no file = only the subtitle).")] public string sound;
        [TextArea(1, 3)] public string text;
        [Tooltip("Seconds before this tip; 0 = tipAfterSeconds.")] public float after;
        public Tip() { }
        public Tip(string step, string sound, string text, float after = 0f) { this.step = step; this.sound = sound; this.text = text; this.after = after; }
    }

    [Header("Tips (Kevin talks to himself when he is stuck)")]
    [Tooltip("Seconds in the same step before Kevin says his tip (never during a vote).")] public float tipAfterSeconds = 15f;
    [Tooltip("Still stuck this many seconds after the tip: Kevin says it again.")] public float tipRepeatSeconds = 30f;

    /// <summary>The story sets this to the current step once its task is done: no (more) tips for that step.</summary>
    string tipDoneFor;
    public Tip[] tips =
    {
        new Tip("0", "tip_0", "<b>Kevin:</b> The dog wants to go out. Maybe I should open the back door for him."),
        new Tip("3 De telefoon (", "tip_3a", "<b>Kevin:</b> Mom left me a note on the fridge. Maybe I should read it.", 8f), // playtest 14/12: this first tip came far too late
        new Tip("3 De telefoon rinkelt", "tip_3b", "<b>Kevin:</b> Maybe I should answer the phone."),
        new Tip("5", "tip_5", "<b>Kevin:</b> The dog is back at the door. I should go and check on him."),
        new Tip("7a", "tip_7a", "<b>Kevin:</b> There's light in the electrical room. Maybe I can fix the power there."),
        new Tip("7b", "tip_7b", "<b>Kevin:</b> I need some light. I think the flashlight is in the kitchen."),
        new Tip("8a", "tip_8a", "<b>Kevin:</b> Someone is in the house! I have to hide in the closet."),
        new Tip("8b", "tip_8b", "<b>Kevin:</b> Someone is in the house! I have to get out through the window."),
        new Tip("9b", "tip_9b", "<b>Kevin:</b> Marley's lights are on. I should ring her doorbell."),
        new Tip("10 Einde: cadeau", "tip_10", "<b>Kevin:</b> The tree lights are back on. Is something waiting for me by the tree?"),
    };

    /// <summary>
    /// Is Kevin longer than tipAfterSeconds in the same step, he says the tip for that step (first person, recorded
    /// voice + subtitle, also on the big screen), and again every tipRepeatSeconds while he is still stuck.
    /// Never during a vote, while other subtitles are on, or once the step's task is done (tipDoneFor): the dog tip
    /// came after the dog was already inside (playtest 14/12).
    /// </summary>
    IEnumerator TipWatcher()
    {
        string current = null;
        float nextAt = 0f;
        Tip tip = null;
        while (step != "Einde")
        {
            // The clock stands still during a vote: right after a vote nobody has been stuck yet.
            if (step != current || activeVote != null || tipDoneFor == step)
            {
                if (step != current) { tip = null; foreach (var t in tips) if (t != null && !string.IsNullOrEmpty(t.step) && step.StartsWith(t.step)) { tip = t; break; } }
                current = step;
                nextAt = Time.time + (tip != null && tip.after > 0f ? tip.after : tipAfterSeconds);
            }
            if (Time.time > nextAt && !CallSubtitles.Busy)
            {
                nextAt = Time.time + tipRepeatSeconds;
                if (tip != null)
                {
                    Debug.Log($"[Home Together] Tip ({step}): {tip.text}");
                    var voice = string.IsNullOrEmpty(tip.sound) ? null : StorySounds.Play(tip.sound, head.position - head.up * 0.1f, 1f, false, head);
                    if (voice != null) voice.spatialBlend = 0.3f; // Kevin's own voice: in your head
                    CallSubtitles.Play(voice, voice != null ? new[] { new CallSubtitles.Line(0f, voice.clip.length + 0.3f, tip.text) }
                                                            : new[] { new CallSubtitles.Line(0f, 4.5f, tip.text) });
                }
            }
            yield return null;
        }
    }

    // ---------- Het verhaal ----------

    IEnumerator RunStory()
    {
        yield return Step0_LetDogOut();
        yield return Step1_HomeAlone();
        yield return Step2_TheNote();
        yield return Step3_ThePhone();
        yield return Step4And5_AtticAndDog();
        var power = new VoteRun { id = "stroom" };
        yield return Step6_PowerOut(power);
        yield return Step7_CellarOrFlashlight(power);
        yield return Step8_SomeoneComesIn();
        bool success = false;
        if (hidden) yield return Step9a_Closet(ok => success = ok);
        else yield return Step9b_Snow(ok => success = ok);
        yield return Step10_Ending(success);
    }

    // 0. De hond is binnen en wil naar buiten: na een paar seconden loopt hij vanzelf naar de achterdeur en krabt.
    // Pas als Kevin de deur aanraakt (klink vastpakken) gaat de deur vanzelf open, loopt de hond naar buiten
    // en gaat de deur weer dicht zodra Kevin uit de deuropening is (Renzo 02/12).
    IEnumerator Step0_LetDogOut()
    {
        step = "0 De hond naar buiten";
        dogInside = false;
        if (dog == null || backDoor == null) yield break; // zonder hond of achterdeur geen opdracht
        // Voor de deur, ver genoeg zodat zijn kop niet door de dichte deur steekt (doorInside ligt 1 m van de deur).
        Vector3 spot = Floor(doorInside - doorOut * (dogDoorDistance - 1f), 0f);
        // Kevin begint in de keuken, de hond zit bij de kerstboom (zit-animatie).
        dog.SetActive(true);
        dog.transform.position = Floor(P.tree - Story.FlatDir(P.start, P.tree, P.forward) * 0.6f, 0f);
        Story.Face(dog.transform, P.start);
        DogSitNow();
        // Na een paar seconden staat de hond hoe dan ook op en loopt hij (zichtbaar) naar de achterdeur.
        yield return WaitFor(() => false, dogWalkAfterSeconds);
        yield return DogWalk(spot, 1.6f);
        Story.Face(dog.transform, doorOutside);
        yield return new WaitForSeconds(0.6f); // staat even stil voor de deur, dan pas het gekrab
        // Nog een stapje tot tegen de deur, zodat zijn poot de deur raakt (rechtdoor, geen padzoeken).
        Vector3 scratchSpot = Floor(doorInside - doorOut * (dogScratchDistance - 1f), 0f);
        if (dogScratchDistance < dogDoorDistance) yield return DogWalk(scratchSpot, 0.8f, -1f);
        Story.Face(dog.transform, doorOutside);

        // Krabben aan de deur (krab-animatie met de rechtervoorpoot) tot Kevin de deur aanraakt; pas dan zwaait de deur vanzelf open.
        var scratch = StorySounds.Play("scratch", Floor(spot, 0.4f), 0.6f, true, dog.transform);
        DogScratch(true);
        BeginWaitForBackDoorTouch();
        yield return WaitFor(BackDoorTouched);
        tipDoneFor = step;
        EndWaitForBackDoorTouch();
        StorySounds.Stop(scratch);
        StartCoroutine(DogStopScratching());
        OpenBackDoor(120f);
        yield return WaitFor(() => Mathf.Abs(backDoor.OpenAngle) > Mathf.Abs(backDoorOutAngle) - 5f, 3f);

        // The dog runs out and on into the garden, away from the door, and never turns back to Kevin (playtest: players
        // thought they had to follow him). He disappears once Kevin can't see him.
        yield return DogWalk(Floor(doorOutside + doorOut * 1.5f, 0f), 3f);
        StartCoroutine(DogRunsOff());

        // De hond is erdoor: de deur gaat pas dicht als Kevin binnen staat en uit de deuropening is, anders klemt
        // de dichtgaande deur hem vast (Renzo 02/12).
        yield return new WaitForSeconds(0.5f);
        yield return new WaitUntil(KevinClearOfBackDoor);
        CloseBackDoor();
        yield return WaitFor(() => Mathf.Abs(backDoor.OpenAngle) < 3f, 3f);
    }

    IEnumerator DogRunsOff()
    {
        var run = StartCoroutine(Story.Walk(dog.transform, DogRunTarget(14f), 4f, dogAnim, 0.2f));
        // Gone as soon as Kevin can't see him (out of view, behind a wall or the closed door); step 5 needs him again.
        while (dog.activeSelf && (step.StartsWith("0") || step.StartsWith("1")) && DogSeen()) yield return null;
        StopCoroutine(run);
        foreach (var c in dog.GetComponentsInChildren<Collider>(true)) if (!c.isTrigger) c.enabled = true; // Walk turned them off
        if (dogAnim != null) dogAnim.speed = 0f;
        if (step.StartsWith("0") || step.StartsWith("1")) dog.SetActive(false);
    }

    bool DogSeen()
    {
        Vector3 d = dog.transform.position + Vector3.up * 0.4f;
        return head != null && Looking(d, 55f) && Vector3.Distance(head.position, d) < 25f && !BlockedView(head.position, d, new List<Bounds>());
    }

    /// <summary>
    /// Where the dog runs to in the garden: the direction (roughly away from the back door) with the longest free run,
    /// stopping 1 m before a hedge. Hedges have no collider, so the path search walked him straight through (playtest 14/12).
    /// </summary>
    Vector3 DogRunTarget(float max)
    {
        Vector3 from = Floor(doorOutside + doorOut * 1.5f, 0.4f);
        var hedges = HedgesNear(from, max + 5f);
        Vector3 side = Vector3.Cross(Vector3.up, doorOut);
        Vector3 best = from;
        float bestReach = -1f;
        foreach (float k in new[] { 0.35f, -0.35f, 0f, 0.8f, -0.8f })
        {
            var ray = new Ray(from, (doorOut + side * k).normalized);
            float reach = max;
            foreach (var h in hedges)
            {
                var b = h;
                b.Expand(2f); // 1 m on each side
                if (b.IntersectRay(ray, out float d)) reach = Mathf.Min(reach, d);
            }
            if (reach > bestReach) { bestReach = reach; best = ray.GetPoint(reach); }
        }
        return Floor(best, 0f);
    }

    /// <summary>The bounds of hedges and bushes within 'reach' of 'center' (the city pack's hedges have no collider).</summary>
    static List<Bounds> HedgesNear(Vector3 center, float reach)
    {
        var hedges = new List<Bounds>();
        foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            string n = r.name;
            if (n.IndexOf("hedge", StringComparison.OrdinalIgnoreCase) < 0 && n.IndexOf("bush", StringComparison.OrdinalIgnoreCase) < 0) continue;
            if (Story.FlatDist(r.bounds.center, center) > reach) continue;
            hedges.Add(r.bounds);
        }
        return hedges;
    }

    [Header("Haag en tuinpoortje")]
    [Tooltip("Breedte (m) van het poortje in de haag, waar de weg van de achterdeur naar Marley door de haag gaat.")]
    public float gateWidth = 1.2f;

    /// <summary>
    /// The city pack's hedges have no collider, so players walked straight through them (playtest 14/12), mostly on the
    /// way from the back door to Marley. Every hedge near the house gets a collider, and where that route crosses a hedge
    /// the hedge has an opening (cut in the scene: hedge_with_base (119)/(120)) where a small gate goes, opened by its
    /// handle (VRDoor, like the house doors).
    /// </summary>
    void SetupHedges()
    {
        var hedges = new List<Bounds>();
        foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            if (r.name.IndexOf("hedge", StringComparison.OrdinalIgnoreCase) >= 0 && Story.FlatDist(r.bounds.center, P.tree) < 40f) hedges.Add(r.bounds);

        // The hedges are static batched: a BoxCollider on the hedge itself would get the size of the combined mesh.
        // So each one gets its own collider object on its world bounds (the hedges stand straight in X/Z).
        var root = new GameObject("Hagen (colliders)");
        root.transform.SetParent(transform, false);
        foreach (var b in hedges)
        {
            // shortcut: corner pieces are skipped (their square bounds would block the open inside of the corner);
            // they stand outside the garden, give them a rotated collider if players ever reach them.
            if (b.size.x > 2f && b.size.z > 2f) continue;
            var go = new GameObject("Haag");
            go.transform.SetParent(root.transform, false);
            go.transform.position = b.center;
            go.AddComponent<BoxCollider>().size = b.size;
        }

        // Where does the straight line back door -> Marley's door cross a hedge row? Each hedge is stretched by the gate
        // width along its row, so the opening itself still counts as part of the row.
        Vector3 from = doorOutside, to = MarleyDoorPos;
        var ray = new Ray(new Vector3(from.x, 0f, from.z), Story.Flat(to - from).normalized);
        float routeLen = Story.FlatDist(from, to), hit = float.MaxValue;
        Bounds crossed = default;
        foreach (var hb in hedges)
        {
            var b = hb;
            bool row = b.size.x >= b.size.z; // a hedge row runs along its longest side
            b.center = new Vector3(b.center.x, 0f, b.center.z);
            b.size = new Vector3(b.size.x + (row ? gateWidth : 0f), 1f, b.size.z + (row ? 0f : gateWidth));
            if (b.IntersectRay(ray, out float d) && d < routeLen && d < hit) { hit = d; crossed = hb; }
        }
        if (hit < float.MaxValue)
        {
            bool alongX = crossed.size.x >= crossed.size.z;
            Vector3 c = ray.GetPoint(hit + (alongX ? crossed.extents.z : crossed.extents.x));
            Vector3 at = alongX ? new Vector3(c.x, 0f, crossed.center.z) : new Vector3(crossed.center.x, 0f, c.z);
            BuildGate(new Vector3(at.x, GroundY(at, KevinGroundY), at.z), alongX ? Vector3.right : Vector3.forward);
            Debug.Log($"[Home Together] {hedges.Count} hagen dicht gemaakt, tuinpoortje op {at:F2}.");
        }
        else Debug.LogWarning($"[Home Together] {hedges.Count} hagen dicht gemaakt, maar geen haag tussen de achterdeur en Marley: geen tuinpoortje.");
    }

    /// <summary>A small wooden garden gate between two posts; it swings on its hinge when you pull or push the handle.</summary>
    void BuildGate(Vector3 groundCenter, Vector3 along)
    {
        var wood = new Color(0.42f, 0.27f, 0.15f);
        Vector3 across = Vector3.Cross(Vector3.up, along);
        float half = gateWidth / 2f, h = 1.1f;
        var root = new GameObject("Tuinpoortje");
        root.transform.SetParent(transform, false);
        root.transform.position = groundCenter;
        root.transform.rotation = Quaternion.LookRotation(across);
        Story.Block("Paal links", PrimitiveType.Cube, groundCenter - along * (half + 0.05f) + Vector3.up * 0.65f, new Vector3(0.1f, 1.3f, 0.1f), wood, root.transform);
        Story.Block("Paal rechts", PrimitiveType.Cube, groundCenter + along * (half + 0.05f) + Vector3.up * 0.65f, new Vector3(0.1f, 1.3f, 0.1f), wood, root.transform);

        // The leaf hangs on a hinge at the left post; VRDoor turns the hinge around its Y axis.
        var hinge = new GameObject("Poortje (scharnier)");
        hinge.transform.SetParent(root.transform, false);
        hinge.transform.position = groundCenter - along * half;
        hinge.transform.rotation = root.transform.rotation;
        float w = gateWidth - 0.04f;
        foreach (var (name, y, size) in new[] { ("Plank onder", 0.25f, new Vector3(w, 0.12f, 0.04f)), ("Plank boven", h - 0.1f, new Vector3(w, 0.12f, 0.04f)) })
            Story.Block(name, PrimitiveType.Cube, Vector3.zero, size, wood, hinge.transform, false).transform.localPosition = new Vector3(-(0.02f + w / 2f), y, 0f);
        for (int i = 0; i < 5; i++)
            Story.Block("Lat " + i, PrimitiveType.Cube, Vector3.zero, new Vector3(0.12f, h - 0.1f, 0.03f), wood, hinge.transform, false)
                .transform.localPosition = new Vector3(-(0.08f + i * (w - 0.12f) / 4f), h / 2f, 0.025f);
        // One collider for the whole leaf: it stops the player like the hedge does.
        var leaf = hinge.AddComponent<BoxCollider>();
        leaf.center = new Vector3(-(0.02f + w / 2f), h / 2f, 0f);
        leaf.size = new Vector3(w, h, 0.08f);
        var rb = hinge.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.useGravity = false;

        var handle = Story.Block("Klink poortje", PrimitiveType.Cube, Vector3.zero, new Vector3(0.12f, 0.05f, 0.12f), new Color(0.15f, 0.15f, 0.15f), hinge.transform, false);
        handle.transform.localPosition = new Vector3(-(w - 0.1f), h * 0.8f, 0f);
        handle.transform.localRotation = Quaternion.identity;
        handle.AddComponent<BoxCollider>().size = Vector3.one * 1.5f; // grab zone a bit bigger than the handle
        var door = hinge.AddComponent<VRDoor>();
        door.SetHandles(new[] { handle.AddComponent<XRSimpleInteractable>() });
    }


    bool waitingForBackDoorTouch, backDoorTouched;

    /// <summary>De achterdeur is op slot (draait niet mee): de klink vastpakken = Kevin doet open (via RattleLockedDoor).</summary>
    void BeginWaitForBackDoorTouch()
    {
        backDoorTouched = false;
        waitingForBackDoorTouch = true;
    }

    void EndWaitForBackDoorTouch() => waitingForBackDoorTouch = false;

    /// <summary>Kevin raakt de achterdeur aan: klink vastgepakt (of E/F in de testbesturing), of zonder klink: ervoor staan en ernaar kijken.</summary>
    bool BackDoorTouched()
    {
        if (backDoorTouched) return true;
        if (backDoor.HasHandles) return false;
        return Dwell("backdoor", Near(Story.Center(backDoor.gameObject), 1.1f) && Looking(Story.Center(backDoor.gameObject), 35f), 0.8f);
    }

    /// <summary>
    /// Staat Kevin binnen en ver genoeg van de deuropening (en van het draaivlak van de deur)? Dan kan de deur dicht
    /// zonder hem vast te klemmen.
    /// </summary>
    bool KevinClearOfBackDoor()
    {
        if (head == null || backDoor == null) return true;
        Vector3 doorCenter = Story.Center(backDoor.gameObject);
        Vector3 hinge = backDoor.transform.position;
        float swing = Story.FlatDist(doorCenter, hinge) * 2f + 0.3f; // breedte van het deurblad + marge
        bool inside = Vector3.Dot(Story.Flat(head.position - hinge), doorOut) < -0.3f;
        bool clear = Story.FlatDist(head.position, hinge) > Mathf.Max(1.2f, swing) && Story.FlatDist(head.position, doorCenter) > 1.2f;
        if (originT != null)
        {
            var cc = originT.GetComponent<CharacterController>();
            if (cc != null && Story.FlatDist(originT.TransformPoint(cc.center), doorCenter) < 1.2f) clear = false;
        }
        return inside && clear;
    }

    Transform van;

    /// <summary>Zet het busje van de inbreker (als het in de scene staat) op de weg, met de neus in de rijrichting.</summary>
    void PlaceVan(Vector3 at, bool visible, float lift = 0f)
    {
        if (van == null) return;
        van.gameObject.SetActive(visible);
        van.SetPositionAndRotation(Floor(at, 0f) + Vector3.up * lift, Quaternion.LookRotation(P.right));
    }

    /// <summary>
    /// Eenvoudige auto uit blokken (zonder colliders): carrosserie, ramen, koplampen en achterlichten. Met politie=true
    /// wit met een zwaailichtbalk (blauw + rood) op het dak. Vooruit = +Z. Geeft de twee lampjes van de balk terug.
    /// </summary>
    GameObject BuildCar(string name, bool police, bool tallVan, out Renderer barBlue, out Renderer barRed)
    {
        var root = new GameObject(name).transform;
        root.SetParent(transform, false);
        float h = tallVan ? 1.9f : 1.0f, len = tallVan ? 5.0f : 4.6f;
        Color body = police ? new Color(0.92f, 0.92f, 0.95f) : new Color(0.12f, 0.13f, 0.16f);
        var b = Story.Block("Carrosserie", PrimitiveType.Cube, Vector3.zero, new Vector3(2f, h, len), body, root, false);
        b.transform.localPosition = new Vector3(0f, 0.35f + h * 0.5f, 0f);
        if (police)
        {
            var stripe = Story.Block("Streep", PrimitiveType.Cube, Vector3.zero, new Vector3(2.02f, 0.25f, len * 0.9f), new Color(0.1f, 0.2f, 0.7f), root, false);
            stripe.transform.localPosition = new Vector3(0f, 0.35f + h * 0.5f, 0f);
            var cabin = Story.Block("Cabine", PrimitiveType.Cube, Vector3.zero, new Vector3(1.8f, 0.7f, 2.4f), new Color(0.15f, 0.17f, 0.22f), root, false);
            cabin.transform.localPosition = new Vector3(0f, 0.35f + h + 0.35f, -0.3f);
        }
        float roof = 0.35f + h + (police ? 0.7f : 0f);
        void Lamp(string n, Vector3 local, Vector3 size, Color c)
        {
            var l = Story.Block(n, PrimitiveType.Cube, Vector3.zero, size, c, root, false);
            l.transform.localPosition = local;
            MakeGlowing(l.GetComponent<Renderer>(), c);
        }
        for (int s = -1; s <= 1; s += 2)
        {
            Lamp("Koplamp", new Vector3(s * 0.7f, 0.75f, len * 0.5f + 0.01f), new Vector3(0.35f, 0.2f, 0.05f), new Color(1f, 0.97f, 0.85f));
            Lamp("Achterlicht", new Vector3(s * 0.75f, 0.85f, -len * 0.5f - 0.01f), new Vector3(0.3f, 0.2f, 0.05f), new Color(1f, 0.08f, 0.05f));
        }
        barBlue = barRed = null;
        if (police)
        {
            // Grote, felle balk (Renzo 02/12: de zwaailichten moeten veel harder opvallen).
            var blue = Story.Block("Zwaailicht blauw", PrimitiveType.Cube, Vector3.zero, new Vector3(0.9f, 0.4f, 0.55f), new Color(0.1f, 0.3f, 1f), root, false);
            blue.transform.localPosition = new Vector3(-0.47f, roof + 0.2f, -0.3f);
            var red = Story.Block("Zwaailicht rood", PrimitiveType.Cube, Vector3.zero, new Vector3(0.9f, 0.4f, 0.55f), new Color(1f, 0.1f, 0.08f), root, false);
            red.transform.localPosition = new Vector3(0.47f, roof + 0.2f, -0.3f);
            barBlue = blue.GetComponent<Renderer>(); barRed = red.GetComponent<Renderer>();
            MakeGlowing(barBlue, new Color(0.1f, 0.3f, 1f));
            MakeGlowing(barRed, new Color(1f, 0.1f, 0.08f));
        }
        foreach (var r in root.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return root.gameObject;
    }

    /// <summary>Zwaailichtbalk: blauw en rood om beurten fel en donker (synchroon met de zwaailampen).</summary>
    IEnumerator FlashBar(Renderer blue, Renderer red, Func<bool> whileTrue)
    {
        // HDR-kleuren (ver boven 1): de balk gloeit fel, ook van ver weg en met bloom.
        var blueOn = new Color(0.15f, 0.35f, 1f) * 6f; var redOn = new Color(1f, 0.12f, 0.08f) * 6f;
        while (blue != null && red != null && whileTrue())
        {
            SetUnlitColor(blue, StrobeOn(Time.time, false) ? blueOn : blueOn * 0.01f);
            SetUnlitColor(red, StrobeOn(Time.time, true) ? redOn : redOn * 0.01f);
            yield return null;
        }
    }

    /// <summary>
    /// Politie-stroboscoop: blauw en rood om beurten, elk met een snelle dubbele flits (cyclus 0,6 s: ongeveer
    /// 7 flitsen per seconde in totaal).
    /// </summary>
    static bool StrobeOn(float time, bool red)
    {
        float c = Mathf.Repeat(time, 0.6f) - (red ? 0.3f : 0f);
        return (c >= 0f && c < 0.07f) || (c >= 0.11f && c < 0.18f);
    }

    IEnumerator PoliceStrobe(Light l, bool red, float intensity)
    {
        while (l != null)
        {
            l.intensity = StrobeOn(Time.time, red) ? intensity : 0f;
            yield return null;
        }
    }

    /// <summary>Draaiende spot op het dak: zwaait als een echte zwaailamp over de huizen en de sneeuw.</summary>
    IEnumerator PoliceBeacon(Light l, float degreesPerSecond, float phase)
    {
        while (l != null)
        {
            l.transform.rotation = Quaternion.Euler(8f, Time.time * degreesPerSecond + phase, 0f);
            yield return null;
        }
    }

    static void SetUnlitColor(Renderer r, Color c)
    {
        var m = r.material;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", c * 2f);
    }

    /// <summary>
    /// Hoeveel hoger moet een voertuig rijden om vanaf Kevins plek boven de hagen uit te komen? Test de zichtlijn naar
    /// het dak op een paar plekken langs de route en neemt de kleinste verhoging waarmee hij op een flink stuk zichtbaar is.
    /// </summary>
    float LiftToSeeOverHedges(Vector3 from, Vector3 to, float roofHeight)
    {
        if (head == null) return 0f;
        // De hagen uit het stadspakket hebben geen collider: die tellen we via hun mesh-grenzen mee.
        Vector3 mid = Vector3.Lerp(from, to, 0.5f);
        var hedges = HedgesNear(head.position, Vector3.Distance(head.position, mid) + Vector3.Distance(from, to));
        const int samples = 9;
        for (float lift = 0f; lift <= 2.5f; lift += 0.25f)
        {
            int seen = 0;
            for (int i = 0; i < samples; i++)
            {
                Vector3 roof = Floor(Vector3.Lerp(from, to, i / (samples - 1f)), roofHeight - 0.3f + lift);
                if (!BlockedView(head.position, roof, hedges)) seen++;
            }
            if (seen >= 3) return lift;
        }
        return 0f;
    }

    /// <summary>
    /// Welke kant van de straat (langs P.right of ertegenin) zie je vanaf waar Kevin nu staat het best?
    /// Vanaf Marleys deur ligt de ene kant achter Kevins huis.
    /// </summary>
    Vector3 VisibleRoadDir()
    {
        int Score(Vector3 dir)
        {
            int seen = 0;
            for (float d = 5f; d <= 40f; d += 5f)
                if (!BlockedView(head.position, Floor(P.street + dir * d, 2.8f), new List<Bounds>())) seen++;
            return seen;
        }
        return Score(-P.right) > Score(P.right) ? -P.right : P.right;
    }

    /// <summary>Eerste plek langs de straat (vanaf P.street) waar Kevin een auto kan zien: daar stopt de politie.</summary>
    float VisibleStopDistance(Vector3 dir)
    {
        for (float d = 0f; d <= 35f; d += 2.5f)
            if (!BlockedView(head.position, Floor(P.street + dir * d, 2.8f), new List<Bounds>())) return d + 2.5f;
        return 0f;
    }

    /// <summary>Staat er iets (collider of haag) tussen het oog en dit punt?</summary>
    bool BlockedView(Vector3 eye, Vector3 point, List<Bounds> hedges)
    {
        float dist = Vector3.Distance(eye, point);
        var ray = new Ray(eye, point - eye);
        foreach (var b in hedges)
            if (b.IntersectRay(ray, out float d) && d < dist - 0.5f) return true;
        foreach (var hit in Physics.RaycastAll(ray, dist, ~0, QueryTriggerInteraction.Ignore))
        {
            var t = hit.collider.transform;
            if (t.IsChildOf(transform) || (originT != null && t.IsChildOf(originT)) || (van != null && t.IsChildOf(van))) continue;
            if ((dog != null && t.IsChildOf(dog.transform)) || (rob != null && t.IsChildOf(rob.transform))) continue;
            return true;
        }
        return false;
    }

    // 1. Alleen thuis: na 15 s rijdt het busje voorbij, koplampen over het plafond.
    IEnumerator Step1_HomeAlone()
    {
        step = "1 Alleen thuis";
        yield return WaitFor(() => false, 8f);
        Vector3 a = P.street - P.right * 20f, b = P.street;
        var engine = StorySounds.Play("engine", a, 0.9f, true);
        var beam = Story.MakeLight("Koplampen busje", a + Vector3.up * 1f, LightType.Spot, new Color(1f, 0.95f, 0.8f), 30f, 40f, transform);
        beam.spotAngle = 50f;
        for (float t = 0f; t < 6f; t += Time.deltaTime)
        {
            Vector3 pos = Vector3.Lerp(a, b, Mathf.SmoothStep(0f, 1f, t / 6f)) + Vector3.up * 1f;
            engine.transform.position = pos;
            beam.transform.position = pos;
            PlaceVan(pos, true);
            beam.transform.rotation = Quaternion.LookRotation(Floor(P.start, 2.6f) - pos);
            yield return null;
        }
        StorySounds.Stop(engine);
        beam.enabled = false;
        yield return new WaitForSeconds(0.8f);
        StorySounds.Play("slam", P.street, 0.7f, false, null, 1.3f); // portier
    }

    // 2. Het briefje: de keuken lokt (gloed, gezoem, magneetje). Kerstbal rolt naar de telefoon.
    IEnumerator Step2_TheNote()
    {
        step = "2 Het briefje";
        if (noteGrab != null) noteGrab.enabled = true; // vanaf nu kan Kevin het briefje pakken
        StartCoroutine(FlashNote()); // blink only once the note can be grabbed (after the van arrived), until Kevin reads it
        float next = Time.time + 20f;
        while (!InKitchen() && !Skip())
        {
            if (Time.time > next) { next = Time.time + 20f; }
            yield return null;
        }
        // Kevin is in de keuken: een magneetje naast de post-it valt van de koelkast (tik op de vloer), zodat hij
        // naar het briefje kijkt (Renzo 02/12).
        yield return new WaitForSeconds(1f);
        if (!noteRead && !noteReading) StartCoroutine(MagnetFalls());
        yield return new WaitForSeconds(2f);
        StartCoroutine(RollBauble());
    }

    /// <summary>Een rood magneetje valt (met echte zwaartekracht) van de koelkast naast de post-it en tikt op de vloer.</summary>
    IEnumerator MagnetFalls()
    {
        Vector3 notePos = note != null ? Story.Center(note) : P.note;
        Vector3 outDir = Story.FlatDir(notePos, head != null ? head.position : P.start, P.forward); // van de koelkast naar Kevin
        Vector3 side = Vector3.Cross(Vector3.up, outDir);
        Vector3 at = notePos + Vector3.up * 0.09f + side * 0.06f + outDir * 0.03f;
        if (note != null && !noteRead && !noteReading) NoteFalls(outDir);
        var magnet = Story.Block("Magneetje koelkast", PrimitiveType.Cylinder, at, new Vector3(0.035f, 0.006f, 0.035f), new Color(0.85f, 0.1f, 0.1f), transform, false);
        magnet.transform.rotation = Quaternion.LookRotation(Vector3.up, outDir); // plat tegen de koelkastdeur
        yield return new WaitForSeconds(0.4f); // even zichtbaar op de deur, dan laat hij los
        var col = magnet.AddComponent<BoxCollider>();
        col.size = new Vector3(1f, 2f, 1f);
        var body = magnet.AddComponent<Rigidbody>();
        body.mass = 0.02f;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        body.AddForce(outDir * 0.01f + Vector3.up * 0.005f, ForceMode.Impulse);
        body.AddTorque(side * 0.0005f, ForceMode.Impulse);
        var noteBodyLoose = looseNote != null ? looseNote.GetComponent<Rigidbody>() : null;
        if (noteBodyLoose != null && !noteReading)
        {
            MakeDynamic(noteBodyLoose);
            noteBodyLoose.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic; // thin paper: don't fall through the floor
            noteBodyLoose.AddForce(outDir * 0.004f, ForceMode.Impulse);
        }
        // Tik zodra hij de vloer raakt (of na hooguit 1,5 s).
        float t0 = Time.time;
        while (Time.time - t0 < 1.5f && !(Time.time - t0 > 0.15f && body.linearVelocity.y > -0.3f && Mathf.Abs(body.linearVelocity.y) < 0.3f))
            yield return null;
        var clack = StorySounds.Play("magnet", magnet.transform.position, 1f);
        if (clack != null) { clack.minDistance = 3f; clack.maxDistance = 25f; }
    }

    GameObject looseNote;
    Renderer looseNotePaper;
    XRGrabInteractable looseNoteGrab;

    /// <summary>
    /// Playtest 14/12: players saw the magnet fall and wanted to pick it up. Now the note falls with it and glows on the
    /// floor; picking it up reads it (ReadNote), after which it hangs on the fridge again. The scene note is static
    /// (can't move), so a copy falls while the real one is hidden.
    /// </summary>
    void NoteFalls(Vector3 outDir)
    {
        var paperT = note.transform.Find("Paper");
        var paperR = paperT != null ? paperT.GetComponent<Renderer>() : note.GetComponentInChildren<Renderer>();
        if (paperR == null) return;
        var b = paperR.bounds;
        float w = Mathf.Max(Mathf.Max(b.size.x, b.size.z), 0.05f), h = Mathf.Max(b.size.y, 0.05f);
        Vector3 normal = b.size.x < b.size.z ? Vector3.right : Vector3.forward; // the paper's thin side = out of the fridge door
        if (Vector3.Dot(normal, outDir) < 0f) normal = -normal;
        looseNote = Story.Block("Briefje (gevallen)", PrimitiveType.Cube, b.center + normal * 0.005f, new Vector3(w, h, 0.004f), new Color(1f, 0.92f, 0.35f), transform, false);
        looseNote.transform.rotation = Quaternion.LookRotation(normal);
        looseNotePaper = looseNote.GetComponent<Renderer>();
        if (paperR.sharedMaterial != null) looseNotePaper.sharedMaterial = paperR.sharedMaterial;
        foreach (var r in note.GetComponentsInChildren<Renderer>()) r.enabled = false;
        if (noteGrab != null) noteGrab.enabled = false;

        var col = looseNote.AddComponent<BoxCollider>();
        col.size = new Vector3(1f, 1f, 3f); // a bit thicker than the paper, so it lands instead of slipping through the floor
        var body = looseNote.AddComponent<Rigidbody>();
        body.mass = 0.01f;
        body.linearDamping = 1.5f; // paper: drifts down a bit slower than the magnet
        body.isKinematic = true; // stays on the door until the magnet lets go (MagnetFalls)
        looseNoteGrab = Story.AddInteractable<XRGrabInteractable>(looseNote);
        looseNoteGrab.throwOnDetach = false;
        looseNoteGrab.selectEntered.AddListener(_ => { if (!noteRead && !noteReading) StartCoroutine(ReadNote()); });
        if (noteGlow != null) { noteGlow.transform.SetParent(looseNote.transform, true); StartCoroutine(GlowAboveLooseNote()); }
    }

    /// <summary>The note's glow stays just above the note on the floor (the note itself may turn while falling).</summary>
    IEnumerator GlowAboveLooseNote()
    {
        while (looseNote != null && noteGlow != null)
        {
            noteGlow.transform.position = looseNote.transform.position + Vector3.up * 0.25f;
            yield return null;
        }
    }

    IEnumerator RollBauble()
    {
        Vector3 from = Floor(P.tree, 0.06f), to = Floor(P.phone, 0.06f);
        var ball = Story.Block("Kerstbal", PrimitiveType.Sphere, from, Vector3.one * 0.08f, new Color(0.8f, 0.05f, 0.05f), transform, false);
        for (float t = 0f; t < 1.6f; t += Time.deltaTime)
        {
            ball.transform.position = Vector3.Lerp(from, to, 1f - Mathf.Pow(1f - t / 1.6f, 2f));
            yield return null;
        }
    }

    // 3. De telefoon: stemming loopt zolang Kevin het briefje leest. Legt hij het neer, dan rinkelt de telefoon.
    IEnumerator Step3_ThePhone()
    {
        step = "3 De telefoon (Kevin leest)";
        // Wachten tot Kevin het briefje pakt (E / grip). De gloed en het gezoem lokken hem. Na 30 s start de stemming toch.
        float giveUp = Time.time + 30f;
        yield return WaitFor(() => noteReading || noteRead || note == null || Time.time > giveUp);
        tipDoneFor = step;

        // De stemming loopt zolang Kevin leest; klaar met lezen = stemming klaar (minstens minVoteSeconds).
        var vote = new VoteRun { id = "telefoon" };
        StartCoroutine(Vote(vote, phoneVoteSeconds));
        float readStart = Time.time;
        while (!vote.done && Time.time - readStart < phoneVoteSeconds)
        {
            if (!noteReading && Time.time - readStart >= phoneMinVoteSeconds) break;
            yield return null;
        }
        vote.stop = true;
        yield return new WaitUntil(() => vote.done);

        step = "3 De telefoon rinkelt";
        StartRinging();
        if (vote.winner == "rinkelen")
        {
            // Net voor Kevin de hoorn kan pakken stopt het rinkelen. Gefluister buiten bij de garage.
            yield return WaitFor(() => Near(P.phone, 1.2f));
            tipDoneFor = step;
            StopRinging();
            yield return new WaitForSeconds(1.2f);
            CallSubtitles.Play(StorySounds.Play("whisper", doorOutside + Vector3.up * 1.6f, 0.9f), whisperSubtitles);
            burglarsFast = true;
        }
        else
        {
            // Opnemen (of gelijkspel: blijft rinkelen, Kevin beslist). Opnemen = de hoorn vastpakken en aan je oor houden.
            // Neemt hij na 25 s bij de telefoon niet op (en houdt hij de hoorn niet vast): laten rinkelen.
            float atPhoneSince = -1f;
            bool picked = false;
            receiverHintShown = false;
            if (receiverGrab != null) receiverGrab.enabled = true;
            while (!Skip())
            {
                if (PhonePicked()) { picked = true; tipDoneFor = step; StartCoroutine(RobPastPhoneWindow()); break; }
                if (Near(P.phone, 1.5f)) { if (atPhoneSince < 0f) atPhoneSince = Time.time; }
                bool holding = receiverGrab != null && receiverGrab.isSelected;
                if (vote.winner == "" && !holding && atPhoneSince > 0f && Time.time - atPhoneSince > 25f) break;
                yield return null;
            }
            if (vote.winner == "") KevinDecides(vote, picked || vote.winner == "opnemen" ? "opnemen" : "rinkelen");
            StopRinging();
            // Kevin nam niet op (gelijkspel): het antwoordapparaat speelt Marleys bericht, als die opname er is.
            if (!picked && Resources.Load<AudioClip>("HomeTogetherSounds/voicemail") != null)
            {
                var machine = StorySounds.Play("voicemail", P.phone, 0.9f);
                CallSubtitles.Play(machine, voicemailSubtitles);
            }
            if (vote.winner == "opnemen" || picked)
            {
                // Marley aan de lijn, uit de hoorn in zijn hand (zonder hoorn: dicht bij zijn linkeroor).
                // Achter hem flitst Marleys licht aan en uit. Ondertitels lopen mee met de opname.
                AudioSource call = picked && receiver != null
                    ? StorySounds.Play("marley", Story.Center(receiver.gameObject), 1f, false, receiver)
                    : StorySounds.Play("marley", head.position - head.right * 0.15f, 1f, false, head);
                if (call != null) { call.minDistance = 0.6f; call.maxDistance = 6f; }
                CallSubtitles.Play(call, marleyCallSubtitles);
                var callClip = StorySounds.Get("marley");
                StartCoroutine(LockReceiverWhenHungUp(Time.time + (callClip != null ? callClip.length : 3f)));
                marleyKnows = true;
                // Het licht flitst bij "I'll turn my light on", aan het einde van de zin.
                var marleyClip = StorySounds.Get("marley");
                yield return new WaitForSeconds(marleyClip != null ? Mathf.Max(2.5f, marleyClip.length - 1.5f) : 2.5f);
                // Duidelijk aan: sterk licht met een schakelaar-klik bij elke flits, en het blijft daarna fel branden.
                // Niet tot in het huis van Kevin: verhaal-lampen hebben geen schaduw, dus met een groter bereik schijnt
                // Marleys lamp dwars door de muren en flitsen de kamers mee (leek alsof het licht in huis uitging).
                marleyLight.range = MarleyLightRangeOutsideHouse();
                for (int i = 0; i < 4; i++)
                {
                    marleyLight.intensity = 40f;
                    yield return new WaitForSeconds(0.5f);
                    marleyLight.intensity = 0f;
                    yield return new WaitForSeconds(0.35f);
                }
                marleyLight.intensity = 25f; // blijft aan
            }
            else
            {
                burglarsFast = true;
                StartCoroutine(LockReceiverWhenHungUp(0f));
            }
        }
        choices.Add("telefoon=" + vote.winner);
    }

    /// <summary>Bereik van Marleys lamp dat net stopt voor het huis van Kevin (minstens 4 m, zodat haar gevel licht wordt).</summary>
    float MarleyLightRangeOutsideHouse()
    {
        float toHouse = Mathf.Sqrt(houseBounds.SqrDistance(marleyLight.transform.position));
        return Mathf.Max(4f, toHouse - 0.3f);
    }

    void StartRinging()
    {
        ringing = StorySounds.Play("ring", P.phone, 0.4f, true);
        StartCoroutine(RingLouder());
    }

    IEnumerator RingLouder()
    {
        float t0 = Time.time;
        while (ringing != null)
        {
            float t = Time.time - t0;
            ringing.volume = Mathf.Min(1f, 0.4f + t * 0.04f);
            phoneLight.intensity = (t % 3f) < 1f ? 3f : 0f; // knippert bij elke rinkel
            yield return null;
        }
        phoneLight.intensity = 0f;
    }

    void StopRinging()
    {
        StorySounds.Stop(ringing);
        ringing = null;
    }

    // 4. Iets op zolder (stemming hond loopt mee) en 5. De hond aan de achterdeur.
    IEnumerator Step4And5_AtticAndDog()
    {
        step = "4 Iets op zolder";
        yield return WaitFor(InHall, 8f);
        var vote = new VoteRun { id = "hond" };
        StartCoroutine(Vote(vote, voteSeconds));
        for (int i = 0; i < 3; i++) // drie trage stappen boven zijn hoofd, van voor naar achter
        {
            StorySounds.Play("creak", Floor(P.attic + P.forward * (1.5f - i * 1.5f), 2.4f), 0.9f); // boven in het plafond bij het zolderluik
            yield return new WaitForSeconds(1.1f);
        }
        StartCoroutine(Dust(P.attic));
        yield return new WaitForSeconds(1.5f);
        yield return new WaitUntil(() => vote.done);

        step = "5 De hond";
        if (dog != null)
        {
            dog.SetActive(true);
            dog.transform.position = Floor(doorOutside, 0f);
            Story.Face(dog.transform, doorInside);
            if (dogAnim != null) dogAnim.speed = 0f;
            // Warm licht op de hond, zodat Kevin hem goed ziet staan.
            dogLamp = Story.MakeLight("Licht bij hond", Floor(doorOutside, 1.8f), LightType.Point, new Color(1f, 0.85f, 0.6f), 3f, 5f, transform);
        }
        // Hond moet buiten blijven: de inbreker is er, dus geen gekrab maar vooral geblaf. Hond moet binnen: geblaf en gekrab tot hij binnen is.
        bool keepOut = vote.winner == "buiten";
        var scratch = keepOut ? null : StorySounds.Play("scratch", Floor(doorOutside, 0.4f), 0.4f, true);
        if (!keepOut) DogScratch(true); // krab-animatie zolang hij binnen wil
        float barkEvery = keepOut ? 3f : 5f;
        float t0 = Time.time, nextBark = Time.time + (keepOut ? 2f : 6f);
        yield return WaitFor(() =>
        {
            float t = Time.time - t0;
            if (scratch != null) scratch.volume = Mathf.Min(1f, 0.4f + t * 0.03f);
            if (Time.time > nextBark) { StorySounds.Play("bark", Floor(doorOutside, 0.5f), 1f); nextBark = Time.time + barkEvery; }
            return Near(doorInside, 1.4f);
        });
        tipDoneFor = step;

        if (vote.winner == "binnen")
        {
            // De deur zwaait vanzelf open, de hond komt (met padzoeken, door de deuropening) binnen, vlak langs Kevin,
            // en gaat naast de kast liggen. De deur gaat vanzelf weer dicht.
            StorySounds.Stop(scratch);
            StartCoroutine(DogStopScratching());
            OpenBackDoor(120f);
            var wind = StorySounds.Play("wind", Floor(doorOutside, 1.2f), 0.8f, true);
            yield return new WaitForSeconds(0.8f);
            if (dog != null)
            {
                // Tijdens het lopen staan zijn colliders uit (Story.Walk): hij mag rakelings langs (of door) Kevin.
                yield return DogWalk(Floor(doorInside - doorOut * 0.3f, 0f), 3f);
                StartCoroutine(DogLiesDownByCloset());
            }
            dogInside = true;
            if (dogLamp != null) { Destroy(dogLamp.gameObject); dogLamp = null; }
            yield return new WaitForSeconds(1f);
            CloseBackDoor();
            StorySounds.Stop(wind);
        }
        else
        {
            // Laten (of gelijkspel): Kevin opent zelf. De hond staat er zielig bij, jankt en loopt langzaam weg. Daarna zware stappen in de sneeuw.
            // Bij de keuze "buiten" blijft de deur dicht (de inbreker is er): alleen geblaf, de hond verdwijnt als Kevin bij de deur komt.
            if (!keepOut)
            {
                if (backDoor != null) backDoor.Locked = false;
                yield return WaitFor(() =>
                {
                    OpenIfNoHandle(backDoor, doorInside, backDoorOutAngle);
                    return backDoor == null ? Near(doorInside, 0.7f) : Mathf.Abs(backDoor.OpenAngle) > 25f;
                }, 25f);
                if (vote.winner == "") KevinDecides(vote, "buiten");
            }
            StorySounds.Stop(scratch);
            StartCoroutine(DogStopScratching());
            yield return new WaitForSeconds(2.5f);
            yield return new WaitForSeconds(1.5f);
            if (dog != null)
            {
                yield return DogWalk(DogRunTarget(15f), 1.4f); // langzaam weg, niet door de haag
                yield return WaitFor(() => !DogSeen(), 6f);
                dog.SetActive(false);
            }
            if (dogLamp != null) { Destroy(dogLamp.gameObject); dogLamp = null; }
            yield return WaitFor(() => backDoor == null || Mathf.Abs(backDoor.OpenAngle) < 10f, 8f);
            CloseBackDoor();
            yield return new WaitForSeconds(3f);
            // Zware stappen in de sneeuw, en tegelijk loopt de inbreker buiten voorbij het tuinraam.
            StartCoroutine(RobPastWindow());
        }
        choices.Add("hond=" + vote.winner);
    }

    Light dogLamp;

    /// <summary>Waar de hond is (binnen) of anders de boom: voor geblaf en gerinkel van zijn halsband.</summary>
    Vector3 DogSpot => dog != null && dogInside && dog.activeSelf ? dog.transform.position : P.tree;

    /// <summary>
    /// Ligplek van de hond: naast de kast (Closet) op de vloer, aan de kant van de woonkamer en een beetje naar voren,
    /// niet ervoor (daar moet Kevin de kast in kunnen) en niet erin.
    /// </summary>
    Vector3 DogRestSpot()
    {
        Vector3 c = closet != null ? Story.Center(closet) : P.closet;
        Vector3 side = Vector3.Cross(Vector3.up, closetFront);
        float reach = closetSideReach > 0.05f ? closetSideReach : 0.6f;
        Vector3 a = c + side * (reach + 0.45f) + closetFront * 0.25f;
        Vector3 b = c - side * (reach + 0.45f) + closetFront * 0.25f;
        return Floor(Story.FlatDist(a, P.tree) <= Story.FlatDist(b, P.tree) ? a : b, 0f);
    }

    /// <summary>De hond loopt (om meubels en muren heen) naar zijn plek naast de kast en gaat daar liggen.</summary>
    IEnumerator DogLiesDownByCloset()
    {
        if (dog == null) yield break;
        Vector3 spot = DogRestSpot();
        yield return DogWalk(spot, 2.2f);
        Story.Face(dog.transform, doorInside);
        DogSitDown(); // gaat zitten (zit-animatie) en blijft zitten tot hij weer moet lopen
        Debug.Log($"[Home Together] De hond zit naast de kast op {dog.transform.position}.");
    }

    // ---- Hond: animaties uit dog.controller (dogwalk, dog_scratch, dog_sit, dog_sit_idle, dog_stand_up) ----
    // Parameters: Scratch (bool), Sit en StandUp (triggers). Stilstaan zonder animatie = dogwalk bevriezen (speed 0),
    // zoals voorheen. Zonder de extra states (Tools > Hond > Krab- en zit-animaties maken niet gedaan) valt alles terug
    // op dat bevriezen.
    bool dogWalking;

    bool DogHasExtraAnims => dogAnim != null && dogAnim.isActiveAndEnabled && dogAnim.runtimeAnimatorController != null
        && dogAnim.HasState(0, Animator.StringToHash("dog_sit_idle"));

    bool DogInState(params string[] names)
    {
        if (dogAnim == null || !dogAnim.isActiveAndEnabled) return false;
        var now = dogAnim.GetCurrentAnimatorStateInfo(0);
        var next = dogAnim.IsInTransition(0) ? dogAnim.GetNextAnimatorStateInfo(0) : now;
        foreach (var n in names) if (now.IsName(n) || next.IsName(n)) return true;
        return false;
    }

    /// <summary>Krabben met de rechtervoorpoot aan (true) of uit (false).</summary>
    void DogScratch(bool on)
    {
        if (!DogHasExtraAnims) return;
        dogAnim.speed = 1f;
        dogAnim.SetBool("Scratch", on);
    }

    /// <summary>Stopt het krabben en blijft dan stilstaan (bevroren dogwalk), tenzij hij intussen al loopt.</summary>
    IEnumerator DogStopScratching()
    {
        if (!DogHasExtraAnims) yield break;
        dogAnim.SetBool("Scratch", false);
        yield return new WaitForSeconds(0.3f); // overgang terug naar dogwalk
        if (!dogWalking && dogAnim != null && DogInState("dogwalk")) dogAnim.speed = 0f;
    }

    /// <summary>Zit meteen, zonder neerzit-beweging (bv. als hij er al zit wanneer het verhaal begint).</summary>
    void DogSitNow()
    {
        if (!DogHasExtraAnims) { if (dogAnim != null) dogAnim.speed = 0f; return; }
        dogAnim.speed = 1f;
        dogAnim.SetBool("Scratch", false);
        dogAnim.ResetTrigger("StandUp");
        dogAnim.Play("dog_sit_idle", 0, 0f);
    }

    /// <summary>Gaat zitten (neerzit-animatie) en blijft dan zitten.</summary>
    void DogSitDown()
    {
        if (!DogHasExtraAnims) { if (dogAnim != null) dogAnim.speed = 0f; return; }
        dogAnim.speed = 1f;
        dogAnim.SetBool("Scratch", false);
        dogAnim.ResetTrigger("StandUp");
        dogAnim.SetTrigger("Sit");
    }

    /// <summary>Staat op als hij zit (rechtstaan-animatie) en wacht tot hij weer in dogwalk is; stopt ook het krabben.</summary>
    IEnumerator DogStandUp()
    {
        if (!DogHasExtraAnims) yield break;
        dogAnim.ResetTrigger("Sit");
        dogAnim.SetBool("Scratch", false);
        if (!DogInState("dog_sit", "dog_sit_idle", "dog_stand_up")) yield break;
        dogAnim.speed = 1f;
        dogAnim.SetTrigger("StandUp");
        float until = Time.time + 2.5f;
        yield return null;
        while (Time.time < until && dogAnim != null && !DogInState("dogwalk")) yield return null;
        dogAnim.ResetTrigger("StandUp");
    }

    /// <summary>Story.Walk voor de hond: eerst rechtstaan / stoppen met krabben, zodat hij nooit zittend over de vloer schuift.</summary>
    IEnumerator DogWalk(Vector3 target, float speed, float radius = 0.2f)
    {
        if (dog == null) yield break;
        yield return DogStandUp();
        dogWalking = true;
        yield return Story.Walk(dog.transform, target, speed, dogAnim, radius);
        dogWalking = false;
    }

    [Header("Inbreker voorbij het raam (stap 5)")]
    [Tooltip("Hier begint de inbreker als je de voetstappen in de sneeuw hoort; hij loopt (langs het raam) tot aan de achterdeur.")]
    public string robRouteStart = "hedge_with_base (120)";
    [Tooltip("Loopsnelheid (m/s) van de inbreker op die route: traag sluipen.")] public float robRouteSpeed = 0.7f;

    /// <summary>
    /// De voetstappen in de sneeuw horen bij de inbreker: hij sluipt van de haag tot aan de achterdeur en komt zo
    /// voorbij het raam. Hij volgt een route rond het huis (nooit door deuren of muren) en verdwijnt bij de deur.
    /// </summary>
    IEnumerator RobPastWindow()
    {
        var hedge = Named(robRouteStart, doorOutside);
        Vector3 to = Floor(doorOutside + doorOut * 0.6f, 0f);
        Vector3 from;
        if (hedge != null)
        {
            // Naast de haag (niet erin), aan de kant van het huis.
            var hb = Story.Bounds(hedge);
            Vector3 edge = hb.ClosestPoint(new Vector3(to.x, hb.center.y, to.z));
            from = Floor(edge + Story.FlatDir(hb.center, to, doorOut) * 0.5f, 0f);
        }
        else
        {
            Debug.LogWarning($"[Home Together] '{robRouteStart}' niet gevonden: de inbreker start naast het tuinraam.");
            Vector3 outDir = Story.FlatDir(P.tree, P.gardenWindow, P.forward);
            from = Floor(P.gardenWindow + outDir * 1.8f - Vector3.Cross(Vector3.up, outDir) * 4f, 0f);
        }
        yield return RobSneaksPast(from, to);
    }

    [Tooltip("Window behind the phone: when Kevin answers, the burglar sneaks past outside it.")] public string phoneWindow = "Window_1B (7)";

    /// <summary>Kevin answers the phone (step 3): outside, the burglar sneaks past the window behind the phone and is gone.</summary>
    IEnumerator RobPastPhoneWindow()
    {
        var win = Named(phoneWindow, P.phone);
        if (win == null) { Debug.LogWarning($"[Home Together] '{phoneWindow}' not found: no burglar past the phone window."); yield break; }
        var wb = Story.Bounds(win);
        Vector3 n = wb.size.x < wb.size.z ? Vector3.right : Vector3.forward;
        Vector3 inside = houseBounds.size.sqrMagnitude > 0.01f ? houseBounds.center : P.tree;
        if (Vector3.Dot(Story.Flat(wb.center - inside), n) < 0f) n = -n; // outward
        Vector3 side = Vector3.Cross(Vector3.up, n);
        yield return RobSneaksPast(Floor(wb.center + n * 1.4f + side * 4f, 0f), Floor(wb.center + n * 1.4f - side * 4f, 0f));
    }

    IEnumerator RobSneaksPast(Vector3 from, Vector3 to)
    {
        if (rob == null) { yield return Footsteps("snowstep", from, to, 12, 0.6f, 1f); yield break; }
        rob.SetActive(true);
        rob.transform.position = from;
        Story.Face(rob.transform, to);
        // Voetstappen lopen met hem mee.
        bool continuous = IsLongRecording("snowstep");
        var steps = continuous ? StorySounds.Play("snowstep", rob.transform.position, 1f, true, rob.transform) : null;
        bool walking = true;
        if (!continuous) StartCoroutine(StepsWith(rob.transform, () => walking, 0.6f));
        // Zwak koud licht op hem, anders is hij in het donker buiten niet te zien.
        var glow = Story.MakeLight("Licht op inbreker (raam)", rob.transform.position + Vector3.up * 2f, LightType.Point, new Color(0.7f, 0.8f, 1f), 1.2f, 4f, rob.transform);
        yield return Story.Walk(rob.transform, to, robRouteSpeed, robAnim, 0.35f); // met route: om het huis, niet door deuren
        walking = false;
        StorySounds.Stop(steps);
        if (glow != null) Destroy(glow.gameObject);
        if (!step.StartsWith("8") && !step.StartsWith("9")) rob.SetActive(false); // pas bij stap 8 komt hij echt binnen
    }

    IEnumerator StepsWith(Transform who, Func<bool> whileTrue, float interval)
    {
        while (who != null && whileTrue())
        {
            StorySounds.Play("snowstep", Floor(who.position, 0f), 1f);
            yield return new WaitForSeconds(interval);
        }
    }

    void OpenBackDoor(float speed)
    {
        if (backDoor == null) return;
        backDoor.Locked = true; // gaat vanzelf open, Kevin hoeft niets te doen
        backDoor.SwingTo(backDoorOutAngle, speed); // altijd naar buiten
        StartDoorPassThrough();
    }

    void CloseBackDoor()
    {
        if (backDoor == null) return;
        backDoor.SwingTo(0f, 90f);
        backDoor.Locked = true;
        StartDoorPassThrough();
    }

    Coroutine doorPassThrough;

    void StartDoorPassThrough()
    {
        if (doorPassThrough != null) StopCoroutine(doorPassThrough);
        doorPassThrough = StartCoroutine(DoorCollidersOffWhileSwinging(backDoor));
    }

    /// <summary>Terwijl de deur vanzelf zwaait, duwt het deurblad niemand weg en klemt het niemand vast.</summary>
    IEnumerator DoorCollidersOffWhileSwinging(VRDoor door)
    {
        var cols = new List<Collider>();
        foreach (var c in door.GetComponentsInChildren<Collider>())
            if (c.enabled && !c.isTrigger) { c.enabled = false; cols.Add(c); }
        yield return null;
        while (door != null && door.Swinging) yield return null;
        foreach (var c in cols) if (c != null) c.enabled = true;
        doorPassThrough = null;
    }

    IEnumerator Dust(Vector3 from)
    {
        for (int i = 0; i < 14; i++)
        {
            var speck = Story.Block("Stof", PrimitiveType.Cube, from + new Vector3(UnityEngine.Random.Range(-0.25f, 0.25f), 0f, UnityEngine.Random.Range(-0.25f, 0.25f)),
                Vector3.one * 0.015f, new Color(0.8f, 0.78f, 0.7f), transform, false);
            StartCoroutine(Fall(speck.transform, UnityEngine.Random.Range(0.3f, 0.6f)));
            yield return new WaitForSeconds(0.12f);
        }
    }

    IEnumerator Fall(Transform t, float speed)
    {
        while (t != null && t.position.y > P.floorY)
        {
            t.position += Vector3.down * speed * Time.deltaTime;
            yield return null;
        }
        if (t != null) Destroy(t.gameObject);
    }

    Light engineRoomLight;

    /// <summary>Is de opname een hele reeks stappen (langer dan 1,5 s) in plaats van één stap?</summary>
    static bool IsLongRecording(string sound)
    {
        var clip = StorySounds.Get(sound);
        return clip != null && clip.length > 1.5f;
    }

    IEnumerator Footsteps(string sound, Vector3 from, Vector3 to, int steps, float interval, float volume)
    {
        if (IsLongRecording(sound))
        {
            // Echte opname met een reeks stappen: één geluid dat meeschuift van 'from' naar 'to'.
            float dur = Mathf.Max(1f, steps * interval);
            var src = StorySounds.Play(sound, from, volume, true);
            for (float t = 0f; t < dur && src != null; t += Time.deltaTime)
            {
                src.transform.position = Vector3.Lerp(from, to, t / dur);
                yield return null;
            }
            StorySounds.Stop(src);
            yield break;
        }
        for (int i = 0; i < steps; i++)
        {
            StorySounds.Play(sound, Vector3.Lerp(from, to, (float)i / Mathf.Max(1, steps - 1)), volume);
            yield return new WaitForSeconds(interval);
        }
    }

    // 6. De stroom valt uit.
    IEnumerator Step6_PowerOut(VoteRun vote)
    {
        step = "6 De stroom valt uit";
        yield return WaitFor(InLiving, 10f);
        StorySounds.Play("clunk", P.fuseBox, 1f);
        StartCoroutine(Vote(vote, voteSeconds));
        yield return Blackout();
        yield return new WaitUntil(() => vote.done);
    }

    // Wat de stroomuitval uitzet, om het bij de hendel terug te zetten.
    Bounds houseBounds;
    readonly List<Light> darkened = new List<Light>();
    readonly List<(Material mat, Color color)> darkEmission = new List<(Material, Color)>();
    readonly List<(Renderer r, UnityEngine.Rendering.LightProbeUsage usage)> darkProbes = new List<(Renderer, UnityEngine.Rendering.LightProbeUsage)>();
    readonly List<(ReflectionProbe p, float intensity)> darkReflections = new List<(ReflectionProbe, float)>();

    bool IsStoryRenderer(Renderer r) =>
        r.transform.IsChildOf(transform) || (flashlight != null && r.transform.IsChildOf(flashlight.transform)) || (originT != null && r.transform.IsChildOf(originT));

    /// <summary>
    /// Ook het licht zonder Light-component gaat uit in het huis (Renzo 30/11, na het gebakken licht van Gerben):
    /// lichtgevende materialen (kerstlichtjes, vlammetje), gebakken light probes en reflection probes.
    /// </summary>
    void DarkenBakedAndEmissive()
    {
        darkEmission.Clear(); darkProbes.Clear(); darkReflections.Clear();
        foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (!r.enabled || IsStoryRenderer(r) || !houseBounds.Intersects(r.bounds)) continue;
            if (r.lightProbeUsage != UnityEngine.Rendering.LightProbeUsage.Off)
            {
                darkProbes.Add((r, r.lightProbeUsage));
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; // dan alleen het (bijna zwarte) omgevingslicht
            }
            bool glows = false;
            foreach (var m in r.sharedMaterials)
                if (m != null && m.HasProperty("_EmissionColor") && m.IsKeywordEnabled("_EMISSION") && m.GetColor("_EmissionColor").maxColorComponent > 0.01f) glows = true;
            if (!glows) continue;
            foreach (var m in r.materials) // eigen kopie per renderer: het gedeelde materiaal blijft onaangeroerd
                if (m != null && m.HasProperty("_EmissionColor"))
                {
                    darkEmission.Add((m, m.GetColor("_EmissionColor")));
                    m.SetColor("_EmissionColor", Color.black);
                }
        }
        var probeArea = houseBounds;
        probeArea.Expand(4f);
        foreach (var rp in FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None))
        {
            if (!probeArea.Contains(rp.transform.position)) continue;
            darkReflections.Add((rp, rp.intensity));
            rp.intensity = 0f;
        }
        Debug.Log($"[Home Together] Stroomuitval: {darkened.Count} lampen, {darkEmission.Count} lichtgevende materialen, {darkProbes.Count} objecten zonder light probes, {darkReflections.Count} reflection probes uit.");
    }

    void RestoreBakedAndEmissive()
    {
        foreach (var (m, c) in darkEmission) if (m != null) m.SetColor("_EmissionColor", c);
        foreach (var (r, u) in darkProbes) if (r != null) r.lightProbeUsage = u;
        foreach (var (rp, i) in darkReflections) if (rp != null) rp.intensity = i;
        darkEmission.Clear(); darkProbes.Clear(); darkReflections.Clear();
    }
    LightmapData[] savedLightmaps;
    UnityEngine.Rendering.AmbientMode savedAmbientMode;
    Color savedAmbient;
    float savedAmbientIntensity, savedReflection;

    bool IsStoryLight(Light l) =>
        l.transform.IsChildOf(transform) || (flashlight != null && l.transform.IsChildOf(flashlight.transform)) || l == flashBeam;

    IEnumerator Blackout()
    {
        lightsOn = false;
        darkened.Clear();
        // ALLE lampen gaan uit (huis, straat, maan), behalve die van het verhaal zelf (zaklamp, lichtstreep, kastlampje).
        var tree = new List<Light>();
        foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            if (!l.enabled || IsStoryLight(l)) continue;
            if (treeLights.Contains(l)) { tree.Add(l); continue; }
            l.enabled = false;
            darkened.Add(l);
        }
        // Gebakken licht (lightmaps) en omgevingslicht ook weg, anders blijft alles verlicht.
        savedLightmaps = LightmapSettings.lightmaps;
        LightmapSettings.lightmaps = new LightmapData[0];
        savedAmbientMode = RenderSettings.ambientMode;
        savedAmbient = RenderSettings.ambientLight;
        savedAmbientIntensity = RenderSettings.ambientIntensity;
        savedReflection = RenderSettings.reflectionIntensity;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.015f, 0.02f, 0.04f); // heel zwak blauw: net je handen zien
        RenderSettings.reflectionIntensity = 0.05f;
        DarkenBakedAndEmissive();
        if (fridgeHum != null) fridgeHum.Pause();
        yield return new WaitForSeconds(0.6f);
        // De boom gaat als laatste uit, lichtje per lichtje van boven naar beneden.
        tree.Sort((a, b) => b.transform.position.y.CompareTo(a.transform.position.y));
        foreach (var l in tree)
        {
            if (lightsOn) yield break; // de stroom is al terug
            if (l != null) { l.enabled = false; darkened.Add(l); }
            yield return new WaitForSeconds(0.35f);
        }
    }

    void LightsBack()
    {
        lightsOn = true;
        foreach (var l in darkened) if (l != null) l.enabled = true;
        darkened.Clear();
        if (savedLightmaps != null) LightmapSettings.lightmaps = savedLightmaps;
        RenderSettings.ambientMode = savedAmbientMode;
        RenderSettings.ambientLight = savedAmbient;
        RenderSettings.ambientIntensity = savedAmbientIntensity;
        RenderSettings.reflectionIntensity = savedReflection;
        RestoreBakedAndEmissive();
        if (fridgeHum != null) fridgeHum.UnPause();
        Debug.Log("[Home Together] Stroom terug: alle lampen, lichtgevende materialen en probes weer aan.");
    }

    // 7a. De kelder of 7b. De zaklamp.
    IEnumerator Step7_CellarOrFlashlight(VoteRun vote)
    {
        bool cellarOpen = vote.winner != "zaklamp";
        bool flashOpen = vote.winner != "kelder";
        step = cellarOpen && flashOpen ? "7 Kelder of zaklamp (Kevin kiest)" : cellarOpen ? "7a De kelder" : "7b De zaklamp";

        if (cellarOpen)
        {
            // Achter de kelderdeur flakkert duidelijk licht (lichtstreep onder de deur + lamp erachter), zichtbaar vanuit de gang.
            cellarLure = true;
            StartCoroutine(CellarLure());
            // Klein warm licht in de kelderkamer bij de zekeringkast: het enige licht in het donkere huis, lokt Kevin naar beneden.
            if (engineRoomLight == null)
                engineRoomLight = Story.MakeLight("Licht kelderkamer", P.fuseBox + Vector3.up * 0.4f, LightType.Point, new Color(1f, 0.6f, 0.25f), 0f, 5f, transform);
            // flakkert mee in CellarLure
            if (cellarDoor != null) cellarDoor.Locked = false;
            leverTouch.enabled = true;
        }
        if (flashOpen)
        {
            flashGrab.enabled = true;
            StartCoroutine(FlashlightLure()); // de zaklamp op het aanrecht flikkert tot Kevin hem pakt
        }

        string chosen = "";
        yield return WaitFor(() =>
        {
            if (cellarOpen) OpenIfNoHandle(cellarDoor, P.cellarDoor, cellarDoorOpenAngle);
            if (cellarOpen && LeverPulled()) chosen = "kelder";
            else if (flashOpen && FlashTaken()) chosen = "zaklamp";
            return chosen != "";
        });
        tipDoneFor = step;
        if (chosen == "") chosen = cellarOpen ? "kelder" : "zaklamp"; // overgeslagen met N
        if (vote.winner == "") KevinDecides(vote, chosen);
        choices.Add("stroom=" + chosen);

        if (chosen == "kelder")
        {
            // Kevin zet de stroom terug: de Main Knob schuift snel omhoog (klonk), licht aan. Boven is de kelderdeur ineens dicht.
            flashGrab.enabled = false;
            leverTouch.enabled = false;
            StartCoroutine(SlideKnobUp(0.15f));
            StorySounds.Play("clunk", P.fuseBox, 1f);
            StorySounds.Stop(fuseHum);
            cellarLure = false;
            LightsBack();
            // Dicht, maar NIET op slot: Kevin staat in de kelder en moet er zelf weer uit kunnen.
            if (cellarDoor != null) { cellarDoor.SwingTo(0f, 400f); cellarDoor.Locked = false; StorySounds.Play("slam", P.cellarDoor, 0.4f); }
            yield return new WaitForSeconds(2f);
            if (cellarDoor != null && !cellarDoor.HasHandles) StartCoroutine(KeepCellarPassable());
            if (dogInside) StorySounds.Play("bark", DogSpot + Vector3.up * 0.4f, 0.8f); else StorySounds.Play("creak", Floor(doorInside, 0.5f), 0.8f);
        }
        else
        {
            // Zaklamp: alleen zien waar hij op schijnt. Natte voetstappen in de gang.
            StorySounds.Stop(fuseHum);
            cellarLure = false;
            if (engineRoomLight != null) engineRoomLight.enabled = false;
            leverTouch.enabled = false;
            TakeFlashlightToHead();
            for (int i = 0; i < 6; i++)
            {
                Vector3 p = Vector3.Lerp(doorInside, P.tree, i / 8f) + Vector3.Cross(Vector3.up, doorOut) * (i % 2 == 0 ? 0.12f : -0.12f);
                Story.Block("Natte voetstap", PrimitiveType.Cube, Floor(p, 0.005f), new Vector3(0.12f, 0.005f, 0.28f), new Color(0.15f, 0.17f, 0.2f), transform, false);
            }
            yield return new WaitForSeconds(3f);
            StorySounds.Play("creak", Floor(P.tree, 0f), 0.8f);
            if (dogInside) StorySounds.Play("bark", DogSpot + Vector3.up * 0.4f, 0.8f);
        }
    }

    /// <summary>
    /// Kevin neemt de zaklamp (vastpakken of ernaar kijken): vanaf nu schijnt hij altijd waar Kevin kijkt, tot het einde
    /// (Renzo, 30/11). De zaklamp hangt rechtsonder in beeld aan het hoofd; de straal volgt elke frame de kijkrichting.
    /// </summary>
    bool flashlightTaken;

    /// <summary>
    /// Het publiek koos de zaklamp: hij ligt op het aanrecht en flikkert (straal + gloed), als een lamp met een
    /// bijna lege batterij, zodat Kevin hem in het donker vindt. Stopt zodra hij hem pakt.
    /// </summary>
    IEnumerator FlashlightLure()
    {
        if (flashlight == null) yield break;
        if (flashBeam == null)
        {
            flashBeam = Story.MakeLight("Spot Light", flashlight.transform.position, LightType.Spot, new Color(1f, 0.95f, 0.8f), 0f, 15f, flashlight.transform);
            flashBeam.spotAngle = 40f;
        }
        flashBeam.renderMode = LightRenderMode.ForcePixel;
        // Een kleine gloed rond de zaklamp zelf: ook te zien als de straal tegen de muur wijst.
        var glow = Story.MakeLight("Gloed zaklamp", Story.Center(flashlight) + Vector3.up * 0.12f, LightType.Point, new Color(1f, 0.9f, 0.7f), 0f, 1.2f, transform);
        float steady = Mathf.Max(flashBeam.intensity, 3f);
        float nextBlip = Time.time + 0.4f, blipUntil = 0f;
        while (!flashlightTaken && step.StartsWith("7") && flashlight != null)
        {
            if (Time.time > nextBlip)
            {
                // Een reeksje snelle uit-flitsen, dan even rustig aan.
                blipUntil = Time.time + UnityEngine.Random.Range(0.25f, 0.6f);
                nextBlip = blipUntil + UnityEngine.Random.Range(0.6f, 1.6f);
            }
            bool blipping = Time.time < blipUntil;
            float on = blipping ? (Mathf.PerlinNoise(Time.time * 25f, 0.3f) > 0.5f ? 1f : 0.05f) : 0.85f + 0.15f * Mathf.PerlinNoise(Time.time * 4f, 0.7f);
            flashBeam.enabled = true;
            flashBeam.intensity = steady * on;
            if (glow != null) { glow.transform.position = Story.Center(flashlight) + Vector3.up * 0.12f; glow.intensity = 0.8f * on; }
            yield return null;
        }
        if (glow != null) Destroy(glow.gameObject);
        if (!flashlightTaken && flashBeam != null && flashlight != null && flashBeam.transform.IsChildOf(flashlight.transform) && flashlight.transform.parent != head)
            flashBeam.enabled = false; // overgeslagen of de kelder gekozen: weer uit
    }

    void TakeFlashlightToHead()
    {
        if (flashlight == null || head == null) return;
        flashlightTaken = true;
        // Uit de hand halen: het uitzetten van de interactable laat hem los. DropAfterRelease laat hem daarna niet vallen,
        // want hij hangt dan al aan het hoofd.
        if (flashGrab != null) flashGrab.enabled = false;
        var flashBody = flashlight.GetComponent<Rigidbody>();
        if (flashBody != null) { flashBody.isKinematic = true; flashBody.useGravity = false; }
        foreach (var c in flashlight.GetComponentsInChildren<Collider>()) c.enabled = false;
        flashlight.transform.SetParent(head, false);
        flashlight.transform.localPosition = new Vector3(0.2f, -0.25f, 0.3f);
        flashlight.transform.localRotation = Quaternion.identity;
        if (flashBeam != null)
            flashlight.transform.rotation = Quaternion.FromToRotation(flashBeam.transform.forward, head.forward) * flashlight.transform.rotation;
        else
            flashBeam = Story.MakeLight("Spot Light", flashlight.transform.position, LightType.Spot, new Color(1f, 0.95f, 0.8f), 0f, 15f, flashlight.transform);
        flashBeam.enabled = true;
        flashBeam.intensity = Mathf.Max(flashBeam.intensity, flashBeamIntensity); // het belangrijkste licht in het donkere huis
        flashBeam.range = Mathf.Max(flashBeam.range, 15f);
        flashBeam.renderMode = LightRenderMode.ForcePixel; // ook na de stroom tegelijk met de (Important) huislampen zichtbaar
        flashBeam.spotAngle = 40f;
        StartCoroutine(BeamFollowsGaze());
        Debug.Log("[Home Together] Zaklamp genomen: schijnt waar Kevin kijkt.");
    }

    [Tooltip("Sterkte van de zaklamp als Kevin hem heeft (hij volgt dan zijn kijkrichting).")] public float flashBeamIntensity = 7f;

    bool beamForcedOff;

    IEnumerator BeamFollowsGaze()
    {
        while (flashBeam != null && head != null && step != "Einde")
        {
            flashBeam.transform.SetPositionAndRotation(head.position + head.forward * 0.25f - head.up * 0.1f, head.rotation);
            if (flashBeam.enabled == beamForcedOff) flashBeam.enabled = !beamForcedOff; // aan, ook als de lichten terugkomen; uit terwijl de inbreker bezig is en Kevin in de kast zit
            yield return null;
        }
    }

    IEnumerator KeepCellarPassable()
    {
        while (!step.StartsWith("10") && step != "Einde")
        {
            OpenIfNoHandle(cellarDoor, P.cellarDoor, cellarDoorOpenAngle);
            yield return null;
        }
    }

    // ---------- Licht achter de kelderdeur (lokken) ----------

    bool cellarLure;
    Light cellarGlow;
    Color cellarSlitColor = new Color(1f, 0.62f, 0.25f);

    /// <summary>
    /// Licht achter de kelderdeur, zichtbaar vanuit de gang: een gloeiende streep op de vloer net voor de deur (alsof het
    /// licht eronderdoor valt, ook zonder lamp zichtbaar), een lampje vlak voor de deur en een sterkere lamp erachter.
    /// Alles hangt onder dit object, dus Blackout zet het niet uit.
    /// </summary>
    void SetupCellarLure()
    {
        Vector3 c = cellarDoor != null ? Story.Center(cellarDoor.gameObject) : P.cellarDoor;
        // Normaal van de deur = zijn dunste as; 'achter' = de kant van de zekeringkast (de kelder).
        Vector3 n = Story.FlatDir(c, P.fuseBox, -P.forward);
        float width = 0.8f, thick = 0.12f, height = 2f;
        if (cellarDoor != null)
        {
            var b = Story.Bounds(cellarDoor.gameObject);
            Vector3 axis = b.size.x < b.size.z ? Vector3.right : Vector3.forward;
            n = Vector3.Dot(Story.Flat(P.fuseBox - c), axis) >= 0f ? axis : -axis;
            width = Mathf.Max(b.size.x, b.size.z);
            thick = Mathf.Min(b.size.x, b.size.z);
            height = b.size.y;
        }
        cellarBehindDir = n;
        Vector3 floorC = Floor(c, 0f);
        Vector3 side = Vector3.Cross(Vector3.up, n);
        Vector3 face = floorC - n * (thick * 0.5f + 0.012f); // net voor de deur, aan de kant van de gang
        cellarStrip = Story.MakeLight("Lichtstreep kelder", floorC - n * (thick * 0.5f + 0.25f) + Vector3.up * 0.05f, LightType.Point, cellarSlitColor, 0f, 2.5f, transform);
        cellarGlow = Story.MakeLight("Licht achter kelderdeur", floorC + n * 0.6f + Vector3.up * 0.4f, LightType.Point, cellarSlitColor, 0f, 6f, transform);
        // Lichtgevende kieren rond de deur (onder, links, rechts, boven): onverlicht, dus ook zichtbaar met maar 1 lamp per object.
        GlowStrip("Lichtspleet onder kelderdeur", face - n * 0.03f + Vector3.up * 0.025f, n, new Vector3(width * 0.95f, 0.035f, 0.02f)); // iets voor de plint
        GlowStrip("Lichtspleet links kelderdeur", face + side * (width * 0.5f) + Vector3.up * (height * 0.5f), n, new Vector3(0.02f, height, 0.02f));
        GlowStrip("Lichtspleet rechts kelderdeur", face - side * (width * 0.5f) + Vector3.up * (height * 0.5f), n, new Vector3(0.02f, height, 0.02f));
        GlowStrip("Lichtspleet boven kelderdeur", face + Vector3.up * height, n, new Vector3(width, 0.02f, 0.02f));
        // Een gloeiend peertje boven de stroomkast in de kelder (zichtbaar zodra de deur op een kier staat).
        GlowStrip("Peertje kelder", P.fuseBox + Vector3.up * 0.75f, n, Vector3.one * 0.08f, PrimitiveType.Sphere);
    }

    Vector3 cellarBehindDir = Vector3.forward;
    readonly List<Renderer> cellarSlits = new List<Renderer>();

    void GlowStrip(string name, Vector3 at, Vector3 facing, Vector3 size, PrimitiveType type = PrimitiveType.Cube)
    {
        var go = Story.Block(name, type, at, Vector3.one, cellarSlitColor, transform, false);
        go.transform.rotation = Quaternion.LookRotation(facing);
        go.transform.localScale = size;
        var r = go.GetComponent<Renderer>();
        MakeGlowing(r, cellarSlitColor);
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.enabled = false;
        cellarSlits.Add(r);
    }

    /// <summary>Onverlicht materiaal (zelf lichtgevend): zichtbaar in het donker, zonder lamp.</summary>
    static void MakeGlowing(Renderer r, Color color)
    {
        var shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader != null)
        {
            r.material = new Material(shader);
            r.material.SetColor("_BaseColor", color);
            return;
        }
        // Geen URP-Unlit in de build: oplichten met emissie op het standaardmateriaal.
        var m = r.material;
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", color * 2f);
    }

    static void SetGlow(Renderer r, Color color)
    {
        if (r == null) return;
        var m = r.material;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", color * 2f);
    }

    /// <summary>Flakkert de lichten achter de kelderdeur zolang het donker is en de kelder lokt.</summary>
    IEnumerator CellarLure()
    {
        foreach (var r in cellarSlits) if (r != null) r.enabled = true;
        // De kelderdeur gaat op een kier (van de gang weg): het licht valt de gang in.
        if (cellarDoor != null && Mathf.Abs(cellarDoor.OpenAngle) < 5f) cellarDoor.SwingTo(OutwardAngle(cellarDoor, cellarBehindDir, 14f), 30f);
        while (cellarLure && !lightsOn)
        {
            float k = (0.7f + 0.3f * Mathf.PerlinNoise(Time.time * 5f, 0.3f)) * (UnityEngine.Random.value < 0.03f ? 0.2f : 1f);
            if (cellarStrip != null) cellarStrip.intensity = 6f * k;
            if (cellarGlow != null) cellarGlow.intensity = 14f * k;
            if (engineRoomLight != null) engineRoomLight.intensity = 5f * k;
            foreach (var r in cellarSlits) SetGlow(r, cellarSlitColor * k);
            yield return null;
        }
        if (cellarStrip != null) cellarStrip.intensity = 0f;
        if (cellarGlow != null) cellarGlow.intensity = 0f;
        if (engineRoomLight != null) engineRoomLight.intensity = 0f;
        foreach (var r in cellarSlits) if (r != null) r.enabled = false;
    }

    // ---------- Binnendeur op slot (Door_2B (6)) ----------

    VRDoor lockedDoor;
    float lockedRattleReady;

    /// <summary>
    /// De binnendeur die op slot blijft: de klink vastpakken rammelt hem (VRDoor.TriedLocked, zoals elke deur op slot).
    /// Duwen (met het hoofd tegen de deur lopen) doet hetzelfde.
    /// </summary>
    void SetupLockedDoor(VRDoor d)
    {
        lockedDoor = d;
        StartCoroutine(PushLockedDoor());
        Debug.Log($"[Home Together] Deur op slot: {d.transform.parent.name}/{d.name}.");
    }

    [Tooltip("What Kevin says at a locked door (recording: Resources/HomeTogetherSounds/tip_locked, optional).")]
    public string doorLockedLine = "<b>Kevin:</b> The door is locked.";

    /// <summary>
    /// Kevin tries a locked door (handle, pushing, or the test controls): it rattles and he says it is locked
    /// (playtest 14/12). Returns false for doors that aren't locked.
    /// </summary>
    public bool RattleLockedDoor(VRDoor d)
    {
        if (d != null && d == backDoor && waitingForBackDoorTouch) { backDoorTouched = true; return true; } // touching it = Kevin opens it
        if (d == null || !d.Locked) return false;
        if (Time.time < lockedRattleReady || d.Swinging || Mathf.Abs(d.OpenAngle) > 5f) return true; // the story is opening it
        var clip = StorySounds.Get("doorlock");
        lockedRattleReady = Time.time + Mathf.Max(1.5f, clip != null ? clip.length : 0f); // geluid niet over elkaar
        StartCoroutine(Rattle(d));
        if (!CallSubtitles.Busy && head != null)
        {
            var voice = StorySounds.Play("tip_locked", head.position - head.up * 0.1f, 1f, false, head);
            if (voice != null) voice.spatialBlend = 0.3f; // Kevin's own voice: in your head
            CallSubtitles.Play(voice, new[] { new CallSubtitles.Line(0f, voice != null ? voice.clip.length + 0.3f : 2.5f, doorLockedLine) });
        }
        return true;
    }

    IEnumerator Rattle(VRDoor d)
    {
        StorySounds.Play("doorlock", Story.Center(d.gameObject), 0.9f);
        float[] angles = { 3f, -2f, 1.5f, 0f };
        foreach (float a in angles)
        {
            d.SwingTo(a, 120f);
            yield return new WaitForSeconds(0.075f);
        }
        d.SwingTo(0f, 120f);
    }

    IEnumerator PushLockedDoor()
    {
        while (lockedDoor != null)
        {
            if (head != null)
            {
                var b = Story.Bounds(lockedDoor.gameObject);
                Vector3 h = head.position;
                Vector3 closest = b.ClosestPoint(new Vector3(h.x, Mathf.Clamp(h.y, b.min.y, b.max.y), h.z));
                if (Story.FlatDist(h, closest) < 0.32f && Looking(b.center, 60f)) RattleLockedDoor(lockedDoor); // ertegen duwen
            }
            yield return new WaitForSeconds(0.1f);
        }
    }

    // 8. Iemand komt binnen.
    IEnumerator Step8_SomeoneComesIn()
    {
        step = "8 Iemand komt binnen";
        yield return WaitFor(() => InLiving() || InKitchen(), 20f);

        // The vote starts at once. Meanwhile someone works on the lock of the back door, louder and louder; only when
        // the vote is over does the door fly open (BAM) and the burglar come in (playtest 07/12).
        StartCoroutine(TensionMusic());
        var vote = new VoteRun { id = "inbreker" };
        StartCoroutine(Vote(vote, burglarsFast ? fastVoteSeconds : voteSeconds, burglarsFast ? "They're faster than expected." : ""));
        yield return CrackLockUntil(() => vote.done);
        OpenBackDoor(500f);
        StorySounds.Play("slam", doorInside + Vector3.up * 1f, 1f);

        if (rob != null)
        {
            rob.SetActive(true);
            rob.transform.position = Floor(doorOutside, 0f);
            Story.Face(rob.transform, doorInside);
            if (!lightsOn)
            {
                // In het donker: een vreemde lichtbundel over het plafond.
                robTorch = Story.MakeLight("Zaklamp inbreker", rob.transform.position + Vector3.up * 1.5f, LightType.Spot, Color.white, 6f, 15f, rob.transform);
                robTorch.spotAngle = 35f;
                StartCoroutine(SweepTorch());
            }
            StartCoroutine(Footsteps("step", doorOutside, doorInside, 4, 0.6f, 1f));
            // Hij loopt traag door (met padzoeken) naar de woonkamer terwijl de stemming loopt: Kevin moet snel kiezen.
            robWalk = StartCoroutine(BurglarToDoorway());
        }
        yield return new WaitUntil(() => vote.done);

        bool closetOpen = vote.winner != "raam";
        bool windowOpen = vote.winner != "kast";
        step = closetOpen && windowOpen ? "8c Kast of raam (Kevin kiest)" : closetOpen ? "8a Naar de kast" : "8b Naar het raam";
        if (closetOpen)
        {
            // Kastje gaat op een kier, warm lampje achter de latten. Staat het licht aan, dan klikt het ganglicht uit.
            closetLight.intensity = 3f;
            closetLight.range = 3.5f;
            StartCoroutine(MoveClosetDoors(1f, 1.4f));
            ClosetEnterable = true;
            StorySounds.Play("creak", P.closet, 0.6f, false, null, 1.4f);
            // Kevin moet er echt in kunnen stappen (ook met de joystick): de kast houdt hem niet meer tegen.
            if (closet != null)
                foreach (var c in closet.GetComponentsInChildren<Collider>()) if (!c.isTrigger) c.enabled = false;
            // Het ganglicht blijft aan (Renzo 02/12): lampen in huis gaan alleen uit bij de stroomuitval.
        }
        if (windowOpen)
        {
            if (escapeWindow != null) StartCoroutine(BreakEscapeWindow()); else OpenWindow();
            windowHint = true; StartCoroutine(WindowHint());
        }

        StopRobWalk();
        robChasing = true;
        StartCoroutine(RobChases());
        string chosen = "";
        float nextLure = Time.time + 6f;
        yield return WaitFor(() =>
        {
            // Lokken: de kast kraakt zacht zolang Kevin er niet is (het open raam lokt al met wind).
            if (closetOpen && Time.time > nextLure) { StorySounds.Play("creak", P.closet, 0.5f, false, null, 1.4f); nextLure = Time.time + 6f; }
            if (closetOpen && InCloset()) chosen = "kast";
            else if (windowOpen && (escapeTouched || OutsideWindow())) chosen = "raam";
            // Makkelijker (Renzo 30/11): naar het open raam kijken en er kort dichtbij staan = erdoor klimmen.
            else if (windowOpen && Dwell("raam", Near(P.gardenWindow, windowClimbDistance) && Looking(P.gardenWindow, 30f), 0.5f)) { escapeTouched = true; chosen = "raam"; }
            return chosen != "";
        });
        robChasing = false;
        tipDoneFor = step;
        windowHint = false;
        if (chosen == "raam")
        {
            if (escapeTouch != null) escapeTouch.enabled = false;
            if (escapeTouched && !OutsideWindow()) yield return ClimbOut(); // vastgepakt: rustig door het raam naar buiten
            CallForHelp();
        }
        if (chosen == "") chosen = closetOpen ? "kast" : "raam";
        if (vote.winner == "") KevinDecides(vote, chosen);
        ClosetEnterable = false;
        hidden = chosen == "kast";
        escaped = chosen == "raam";
        choices.Add("inbreker=" + chosen);
    }


    /// <summary>Picking and forcing the lock at the back door: 'breakin' and 'doorlock' in turns, louder each time.</summary>
    IEnumerator CrackLockUntil(Func<bool> done)
    {
        float t0 = Time.time;
        for (int i = 0; !done(); i++)
        {
            float vol = Mathf.Lerp(0.35f, 1f, (Time.time - t0) / 8f);
            var s = StorySounds.Play(i % 2 == 0 ? "doorlock" : "breakin", Floor(doorOutside, 1.1f), vol);
            float len = s != null && s.clip != null ? s.clip.length : 1.5f;
            float until = Time.time + len + UnityEngine.Random.Range(0.2f, 0.7f);
            while (Time.time < until && !done()) yield return null;
            if (done()) StorySounds.Stop(s);
        }
    }

    [Tooltip("Volume of the tension music (HomeTogetherSounds/tension) from the break-in to the end screen.")] [Range(0f, 1f)] public float tensionVolume = 0.5f;
    AudioSource tension;

    /// <summary>Tension music (2D, loop) from the break-in until the end screen. No file = nothing happens.</summary>
    IEnumerator TensionMusic()
    {
        if (tension != null || StorySounds.Get("tension") == null) yield break;
        tension = StorySounds.Play("tension", head.position, 0f, true, head);
        tension.spatialBlend = 0f;
        for (float t = 0f; t < 3f && tension != null; t += Time.deltaTime) { tension.volume = tensionVolume * t / 3f; yield return null; }
        if (tension != null) tension.volume = tensionVolume;
    }

    IEnumerator FadeOutTension(float seconds)
    {
        var s = tension;
        tension = null;
        if (s == null) yield break;
        float v0 = s.volume;
        for (float t = 0f; t < seconds && s != null; t += Time.deltaTime) { s.volume = v0 * (1f - t / seconds); yield return null; }
        StorySounds.Stop(s);
    }

    Coroutine robWalk;

    /// <summary>
    /// De inbreker komt recht door de achterdeur binnen en loopt dan (om muren en meubels heen) tot net voor de opening
    /// van 'robStopAt'. Daar blijft hij staan. Geen route: een waarschuwing, en hij blijft staan (nooit door muren, nooit een sprong).
    /// </summary>
    IEnumerator BurglarToDoorway()
    {
        // 1. Recht door de open deuropening naar binnen (geen padzoeken: het open deurblad en de deurpost zitten vlakbij).
        Vector3 inDoor = Floor(doorInside, 0f);
        Debug.Log($"[Home Together] Inbreker: {rob.transform.position} -> deur binnen {inDoor}");
        yield return Story.Walk(rob.transform, inDoor, burglarInSpeed, robAnim, -1f);
        // 2. Daarna alleen tot de opening van 'robStopAt' (Renzo, 30/11): net voor de deuropening, aan zijn kant.
        var stopObj = Named(robStopAt, doorInside);
        if (stopObj == null) { Debug.LogWarning($"[Home Together] Inbreker: '{robStopAt}' niet gevonden, hij blijft net binnen de achterdeur."); robWalk = null; yield break; }
        GameObject frame = null;
        foreach (var t in stopObj.GetComponentsInChildren<Transform>(true))
            if (t.name.EndsWith("Frame", StringComparison.OrdinalIgnoreCase) && t.GetComponent<Renderer>() != null) { frame = t.gameObject; break; }
        var fb = Story.Bounds(frame != null ? frame : stopObj);
        Vector3 n = fb.size.x < fb.size.z ? Vector3.right : Vector3.forward; // dwars door de opening
        float side = Vector3.Dot(Story.Flat(rob.transform.position - fb.center), n) >= 0f ? 1f : -1f;
        Vector3 target = Floor(fb.center + n * side * 0.3f, 0f);
        List<Vector3> path = null;
        foreach (float r in new[] { 0.25f, 0.15f, 0.08f })
            if ((path = Story.FindPath(rob.transform, rob.transform.position, target, r)) != null) break;
        if (path == null)
            Debug.LogWarning($"[Home Together] Inbreker: geen route naar de opening van '{robStopAt}' ({target}) vanaf {rob.transform.position}. Hij blijft staan.");
        else
        {
            Debug.Log($"[Home Together] Inbreker naar de opening van '{robStopAt}': " + string.Join(" -> ", path.ConvertAll(v => v.ToString("F2"))));
            yield return WalkPath(rob.transform, path, burglarInSpeed, robAnim);
        }
        Story.Face(rob.transform, fb.center - n * side); // kijkt de opening in
        robWalk = null;
    }

    /// <summary>Loopt een al berekende route af (geen nieuwe zoektocht, nooit een sprong). Colliders uit tijdens het lopen.</summary>
    static IEnumerator WalkPath(Transform who, List<Vector3> path, float speed, Animator anim)
    {
        if (anim != null) { anim.speed = 1f; anim.applyRootMotion = false; }
        var cols = new List<Collider>();
        foreach (var c in who.GetComponentsInChildren<Collider>()) if (c.enabled && !c.isTrigger) { c.enabled = false; cols.Add(c); }
        foreach (var point in path)
        {
            var p = new Vector3(point.x, who.position.y, point.z);
            while (who != null && (who.position - p).sqrMagnitude > 0.0025f)
            {
                Vector3 dir = p - who.position;
                if (dir.sqrMagnitude > 0.0001f) who.rotation = Quaternion.Slerp(who.rotation, Quaternion.LookRotation(dir), Time.deltaTime * 8f);
                who.position = Vector3.MoveTowards(who.position, p, speed * Time.deltaTime);
                yield return null;
            }
        }
        foreach (var c in cols) if (c != null) c.enabled = true;
        if (anim != null) anim.speed = 0f;
    }

    void StopRobWalk()
    {
        if (robWalk != null) StopCoroutine(robWalk);
        robWalk = null;
    }

    // ---------- Kastdeuren ----------

    readonly List<Transform> closetDoors = new List<Transform>();
    readonly List<Quaternion> closetDoorsOpen = new List<Quaternion>();
    readonly List<Quaternion> closetDoorsClosed = new List<Quaternion>();
    float closetDoorsK; // 0 = dicht, 1 = helemaal open
    Vector3 closetFront = Vector3.forward;

    [Tooltip("Hoe ver de kastdeuren openstaan als Kevin erin zit (0 = dicht, 1 = open): een kier om door te kijken.")]
    [Range(0f, 0.5f)] public float closetPeekGap = 0.18f;
    [Tooltip("Hoe ver (graden) de kastdeuren opengaan bij de keuze kast.")] public float closetDoorOpenAngle = 100f;

    /// <summary>Kan Kevin nu in de kast stappen? (de testbesturing gebruikt dit voor E = in de kast)</summary>
    public bool ClosetEnterable { get; private set; }
    /// <summary>Plek in de kast (op de vloer) en de richting waarin de kast opent.</summary>
    public Vector3 ClosetInside => Floor((closet != null ? Story.Center(closet) : P.closet) - closetFront * 0.12f, 0f);
    public Vector3 ClosetFront => closetFront;

    /// <summary>
    /// De deuren van de kast ("Left Door" / "Right Door") staan in de prefab open. Bij de start gaan ze dicht;
    /// pas als het publiek "kast" kiest (of bij gelijkspel) zwaaien ze open. Dicht = de draaiing rond hun eigen
    /// scharnieras (lokale Z, zoals in de prefab) eraf halen.
    /// </summary>
    void SetupClosetDoors()
    {
        if (closet == null) return;
        foreach (var t in closet.GetComponentsInChildren<Transform>(true))
        {
            if (t == closet.transform) continue;
            // Deur = naam met "Door", of een deel dat in de prefab flink rond zijn eigen Z-as opengedraaid staat.
            float twistDeg = 2f * Mathf.Atan2(Mathf.Abs(t.localRotation.z), Mathf.Abs(t.localRotation.w)) * Mathf.Rad2Deg;
            bool named = t.name.IndexOf("Door", StringComparison.OrdinalIgnoreCase) >= 0;
            if (!named && !(twistDeg > 20f && t.GetComponent<Renderer>() != null)) continue;
            // Dicht = de draaiing rond de scharnieras (lokale Z) eraf halen, ook als de deur in de scene al (bijna) dicht staat.
            Quaternion now = t.localRotation;
            float len = Mathf.Sqrt(now.z * now.z + now.w * now.w);
            Quaternion closed = len < 0.0001f ? now : now * Quaternion.Inverse(new Quaternion(0f, 0f, now.z / len, now.w / len));
            closetDoors.Add(t);
            closetDoorsClosed.Add(closed);
            t.localRotation = closed;
        }
        // Open = vanuit dicht 'closetDoorOpenAngle' graden rond de scharnieras, naar de kant waar de deur van de kast weg zwaait.
        Vector3 body = Story.Center(closet);
        Vector3 openCenters = Vector3.zero;
        for (int i = 0; i < closetDoors.Count; i++)
        {
            var t = closetDoors[i];
            Quaternion plus = closetDoorsClosed[i] * Quaternion.Euler(0f, 0f, closetDoorOpenAngle);
            Quaternion minus = closetDoorsClosed[i] * Quaternion.Euler(0f, 0f, -closetDoorOpenAngle);
            t.localRotation = plus;
            Vector3 cPlus = Story.Center(t.gameObject);
            t.localRotation = minus;
            Vector3 cMinus = Story.Center(t.gameObject);
            bool usePlus = Story.FlatDist(cPlus, body) >= Story.FlatDist(cMinus, body);
            closetDoorsOpen.Add(usePlus ? plus : minus);
            openCenters += usePlus ? cPlus : cMinus;
            t.localRotation = closetDoorsClosed[i];
        }
        var cb = Story.Bounds(closet);
        Debug.Log($"[Home Together] Kast '{closet.name}': {closetDoors.Count} deuren, midden {cb.center}, grootte {cb.size}");
        if (closetDoors.Count == 0) { Debug.LogWarning("[Home Together] Geen kastdeuren ('Door' in de naam) gevonden onder " + closet.name); return; }
        // Open deuren steken naar voren uit: daar is de voorkant van de kast.
        closetFront = Story.FlatDir(body, openCenters / closetDoors.Count, Story.FlatDir(P.closet, doorInside, -P.forward));
        // Hoe ver de dichte deuren van het midden liggen (langs de voorkant) en hoe breed de kast is.
        var closedBounds = Story.Bounds(closet);
        closetCenter = closedBounds.center;
        Vector3 sideDir = Vector3.Cross(Vector3.up, closetFront);
        closetDoorReach = Mathf.Abs(closetFront.x) * closedBounds.extents.x + Mathf.Abs(closetFront.z) * closedBounds.extents.z;
        closetSideReach = Mathf.Abs(sideDir.x) * closedBounds.extents.x + Mathf.Abs(sideDir.z) * closedBounds.extents.z;
    }

    IEnumerator MoveClosetDoors(float to, float seconds)
    {
        float from = closetDoorsK;
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            SetClosetDoors(Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / seconds)));
            yield return null;
        }
        SetClosetDoors(to);
    }

    void SetClosetDoors(float k)
    {
        closetDoorsK = k;
        for (int i = 0; i < closetDoors.Count; i++)
            if (closetDoors[i] != null) closetDoors[i].localRotation = Quaternion.Slerp(closetDoorsClosed[i], closetDoorsOpen[i], k);
    }

    IEnumerator SweepTorch()
    {
        while (robTorch != null && robTorch.enabled && !step.StartsWith("9a"))
        {
            float a = Mathf.Sin(Time.time * 0.8f) * 50f;
            Vector3 dir = Quaternion.AngleAxis(a, Vector3.up) * (-doorOut) + Vector3.up * 0.6f;
            robTorch.transform.rotation = Quaternion.LookRotation(dir);
            yield return null;
        }
    }

    // ---------- Vluchtraam (Exterior_WindowA) ----------

    [Header("Vluchtraam")]
    [Tooltip("Het raam dat bij 'raam' opengaat: 'Ouder/Kind' (zoals Window_1B (8)/Exterior_Window_GlassB) of alleen een naam (het exemplaar het dichtst bij Story_Tuinraam).")]
    public string escapeWindowPath = "Window_1B (8)/Exterior_Window_GlassB";
    [Tooltip("Seconden voor de animatie waarin Kevin door het raam naar buiten klimt.")] public float climbOutSeconds = 2.5f;
    [Tooltip("Hoe ver (graden) het raam openwaait.")] public float escapeWindowOpenAngle = 75f;
    [Tooltip("Zo dicht (meter) bij het open raam en ernaar kijken (0,5 s) = Kevin klimt erdoor.")] public float windowClimbDistance = 1.2f;

    GameObject escapeWindow;
    XRSimpleInteractable escapeTouch;
    bool escapeTouched;
    Vector3 escapeOut = Vector3.forward; // van binnen naar buiten, loodrecht op het raam

    /// <summary>Zoek 'Ouder/Kind': de ouder het dichtst bij 'near', daarin het kind met die naam. Of gewoon een naam.</summary>
    static GameObject FindByPath(string path, Vector3 near)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        int slash = path.IndexOf('/');
        if (slash < 0) return Named(path, near);
        var parent = Named(path.Substring(0, slash), near);
        if (parent == null) return null;
        string child = path.Substring(slash + 1).Trim();
        foreach (var t in parent.GetComponentsInChildren<Transform>(true))
            if (t != parent.transform && string.Equals(t.name.Trim(), child, StringComparison.OrdinalIgnoreCase)) return t.gameObject;
        return null;
    }

    void SetupEscapeWindow()
    {
        escapeWindow = FindByPath(escapeWindowPath, P.gardenWindow);
        if (escapeWindow == null) { Debug.LogWarning($"[Home Together] Geen '{escapeWindowPath}' gevonden: het oude tuinraam wordt gebruikt."); return; }
        P.gardenWindow = Story.Center(escapeWindow); // alles (licht, wind, 'buiten') draait nu rond dit raam
        foreach (var t in escapeWindow.GetComponentsInChildren<Transform>(true)) windowParts.Add(t.gameObject);

        // Buitenkant: het glas is dun in de richting van het raam; buiten = weg van het midden van het huis.
        var gb = Story.Bounds(escapeWindow);
        Vector3 n = gb.size.x < gb.size.z ? Vector3.right : Vector3.forward;
        Transform house = FindHouseRoot(Named(Names.tree, P.tree));
        Vector3 inside = house != null ? Story.Bounds(house.gameObject).center : P.tree;
        if (Vector3.Dot(Story.Flat(gb.center - inside), n) < 0f) n = -n;
        escapeOut = n;

        // Vastpakken gebeurt op een onzichtbare zone in het raam: het glas zelf verdwijnt als het raam opengaat.
        var zone = new GameObject("Vluchtraam (vastpakken)");
        zone.transform.SetParent(transform, false);
        zone.transform.position = gb.center;
        zone.transform.rotation = Quaternion.LookRotation(escapeOut);
        var box = zone.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(Mathf.Max(gb.size.x, gb.size.z, 0.6f), Mathf.Max(gb.size.y, 0.8f), 0.3f);
        escapeTouch = zone.AddComponent<XRSimpleInteractable>();
        escapeTouch.selectEntered.AddListener(_ => escapeTouched = true);
        escapeTouch.enabled = false; // pas als het raam kapot is
        string path = escapeWindow.name; for (var q = escapeWindow.transform.parent; q != null && q.parent != null; q = q.parent) path = q.name + "/" + path;
        Debug.Log($"[Home Together] Vluchtraam: {path}");
    }

    /// <summary>Het raam gaat kapot: glasgerinkel, glas weg, scherven, het raam waait open en er waait sneeuw naar binnen (alleen hier).</summary>
    IEnumerator BreakEscapeWindow()
    {
        Vector3 c = P.gardenWindow;
        Vector3 inward = -escapeOut;
        StorySounds.Play(Resources.Load<AudioClip>("HomeTogetherSounds/glassbreak") != null ? "glassbreak" : "glass", c, 1f);
        StorySounds.Play("wind", c, 0.8f, true);
        foreach (var part in windowParts)
            if (part != null && part.name.IndexOf("Glass", StringComparison.OrdinalIgnoreCase) >= 0) part.SetActive(false);
        // Scherven vallen naar binnen op de vloer.
        for (int i = 0; i < 12; i++)
        {
            var shard = Story.Block("Scherf", PrimitiveType.Cube, c + inward * 0.1f + new Vector3(UnityEngine.Random.Range(-0.3f, 0.3f), UnityEngine.Random.Range(-0.3f, 0.3f), UnityEngine.Random.Range(-0.3f, 0.3f)),
                new Vector3(UnityEngine.Random.Range(0.02f, 0.07f), 0.004f, UnityEngine.Random.Range(0.02f, 0.06f)), new Color(0.75f, 0.85f, 0.9f), transform, false);
            shard.transform.rotation = UnityEngine.Random.rotation;
            StartCoroutine(Fall(shard.transform, UnityEngine.Random.Range(1.5f, 3f)));
        }
        StartCoroutine(SnowThroughWindow(c, inward));
        escapeTouch.enabled = true;

        // Het raam waait open, naar buiten (weg van de kamer).
        var t = escapeWindow.transform;
        Quaternion start = t.rotation;
        Vector3 pivot = t.position;
        float sign = 1f;
        {
            Vector3 rel = Story.Center(escapeWindow) - pivot;
            Vector3 a = Quaternion.AngleAxis(escapeWindowOpenAngle, Vector3.up) * rel, b = Quaternion.AngleAxis(-escapeWindowOpenAngle, Vector3.up) * rel;
            sign = Vector3.Dot(a, inward) < Vector3.Dot(b, inward) ? 1f : -1f; // de kant die het minst de kamer in steekt
        }
        for (float k = 0f; k < 1f; k += Time.deltaTime / 0.5f)
        {
            t.rotation = start;
            t.RotateAround(pivot, Vector3.up, sign * escapeWindowOpenAngle * Mathf.SmoothStep(0f, 1f, k));
            yield return null;
        }
        t.rotation = start;
        t.RotateAround(pivot, Vector3.up, sign * escapeWindowOpenAngle);
    }

    /// <summary>Sneeuw die alleen door het kapotte raam naar binnen waait.</summary>
    IEnumerator SnowThroughWindow(Vector3 window, Vector3 inward)
    {
        var go = new GameObject("Sneeuw door het raam");
        go.transform.SetParent(transform, false);
        go.transform.position = window - inward * 0.3f;
        go.transform.rotation = Quaternion.LookRotation(inward);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.startLifetime = 3f;
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.05f);
        main.gravityModifier = 0.15f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 400;
        var em = ps.emission; em.rateOverTime = 70f;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(0.8f, 0.9f, 0.05f);
        var noise = ps.noise; noise.enabled = true; noise.strength = 0.4f; noise.frequency = 0.5f;
        var col = ps.collision; col.enabled = true; col.type = ParticleSystemCollisionType.World; col.mode = ParticleSystemCollisionMode.Collision3D; col.quality = ParticleSystemCollisionQuality.Low; col.lifetimeLoss = 0.6f;
        var flakes = FindFirstObjectByType<HomeSnow>();
        var r = go.GetComponent<ParticleSystemRenderer>();
        var src = flakes != null ? flakes.GetComponentInChildren<ParticleSystemRenderer>() : null;
        if (src != null) r.sharedMaterial = src.sharedMaterial;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ps.Play();
        yield break;
    }

    /// <summary>Kevin is buiten: bij Marley gaan de lampen aan, ook een lamp boven haar voordeur (daar moet hij heen).</summary>
    void CallForHelp()
    {
        marleyLight.range = 80f;
        marleyLight.intensity = 25f;
        if (marleyPorch == null)
            marleyPorch = Story.MakeLight("Lamp voordeur Marley", MarleyDoorPos + Vector3.up * 2.4f + MarleyDoorOut * 0.6f, LightType.Point, new Color(1f, 0.85f, 0.6f), 6f, 8f, transform);
        Debug.Log("[Home Together] Raam: Kevin is buiten, lampen bij Marley aan.");
    }

    // ---------- Door het raam naar buiten ----------

    bool climbing;

    /// <summary>
    /// Kevin pakt het open raam vast: in een rustige beweging klimt hij erdoor (iets bukken onder het kozijn)
    /// en staat hij buiten in de sneeuw. Daarna is hij weer vrij om te lopen. (Op vraag van Renzo, 26/11.)
    /// </summary>
    IEnumerator ClimbOut()
    {
        if (originT == null || head == null || escapeWindow == null) yield break;
        climbing = true;
        SetPlayerFrozen(true);
        var cc = originT.GetComponent<CharacterController>();
        bool ccWas = cc != null && cc.enabled;
        if (ccWas) cc.enabled = false;

        Vector3 c = Story.Center(escapeWindow);
        Vector3 h0 = head.position;
        float eye = Mathf.Max(1.0f, h0.y - P.floorY);
        // Grond buiten: kan lager liggen dan de vloer binnen.
        // Land on the first spot straight out from the window that has ground under it. Right under the window there
        // can be a gap with no collider at all (07/12: the house bounds now include House5, so no snow there and the
        // city collider has a hole): landing there put Kevin in the floor and the ground guard pinned him in place.
        Vector3 land = new Vector3(c.x, 0f, c.z) + escapeOut * 1.3f;
        float groundY = P.floorY;
        for (float d = 1.3f; d <= 8f; d += 0.25f)
        {
            var q = new Vector3(c.x, 0f, c.z) + escapeOut * d;
            if (!Physics.Raycast(new Vector3(q.x, P.floorY + 2f, q.z), Vector3.down, out var hit, 6f, ~0, QueryTriggerInteraction.Ignore)) continue;
            land = q;
            groundY = hit.point.y;
            break;
        }
        Vector3 p0 = h0;
        Vector3 p1 = new Vector3(c.x, 0f, c.z) - escapeOut * 0.35f; p1.y = h0.y;               // voor het raam
        Vector3 p2 = new Vector3(c.x, 0f, c.z) + escapeOut * 0.3f; p2.y = Mathf.Min(h0.y, c.y + 0.1f) - 0.1f; // er gebukt door
        Vector3 p3 = new Vector3(land.x, groundY + eye, land.z);                                   // buiten, rechtop
        StorySounds.Play("creak", c, 0.5f);
        float dur = Mathf.Max(1f, climbOutSeconds);
        for (float t = 0f; t < dur; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / dur) * 3f;
            Vector3 want = k < 1f ? Vector3.Lerp(p0, p1, Mathf.SmoothStep(0f, 1f, k))
                         : k < 2f ? Vector3.Lerp(p1, p2, Mathf.SmoothStep(0f, 1f, k - 1f))
                         : Vector3.Lerp(p2, p3, Mathf.SmoothStep(0f, 1f, k - 2f));
            originT.position += want - head.position;
            yield return null;
        }
        originT.position += p3 - head.position;
        StorySounds.Play("snowstep", Floor(p3, 0f), 0.8f);
        if (ccWas && cc != null) cc.enabled = true;
        lastSafe = originT.position;
        headSafeKnown = false;
        SetPlayerFrozen(false);
        climbing = false;
    }

    // ---------- Marleys voordeur ----------

    [Header("Marley")]
    [Tooltip("Naam van Marleys voordeur (leeg = automatisch: een deel met 'door' in de naam in Marleys huis, anders de marker Story_Marley).")]
    public string marleyDoorName = "";
    [Tooltip("Naam van Marleys deurbel in de scene (Renzo, 26/11). Niet gevonden = er komt een eenvoudige bel naast de deur.")]
    public string marleyBellName = "doorbell";
    [Tooltip("Zo lang (s) wacht het verhaal tot Kevin bij Marley aanbelt, daarna gaat het toch verder.")] public float marleyDoorTimeout = 90f;

    Light marleyPorch;
    GameObject marleyDoor;
    XRSimpleInteractable marleyTouch;
    bool marleyTouched;
    Vector3 MarleyDoorPos => marleyDoor != null ? Floor(Story.Center(marleyDoor), 0f) : Floor(P.marley, 0f);
    Vector3 MarleyDoorOut => Story.FlatDir(P.marley, P.tree, P.forward);

    void SetupMarleyDoor()
    {
        // Eerst de deurbel: die hangt naast Marleys voordeur, dus huis en deur zoeken we vanaf de bel.
        // (07/12: Viktor verving het oude huis 'small_house_1 (2)' door 'House2' met een nieuwe deur en deurbel.)
        var sceneBell = FindByPath(marleyBellName, P.marley);
        var house = Named(Names.marleyHouse, sceneBell != null ? Story.Center(sceneBell) : P.marley);
        if (house == null && sceneBell != null)
        {
            var root = FindHouseRoot(sceneBell);
            if (root != null) house = root.gameObject;
        }
        if (house == null) Debug.LogWarning($"[Home Together] Marleys huis '{Names.marleyHouse}' niet gevonden (en geen huis rond de deurbel).");
        AddMarleyHouseCollider(house);
        if (!string.IsNullOrWhiteSpace(marleyDoorName)) marleyDoor = FindByPath(marleyDoorName, sceneBell != null ? Story.Center(sceneBell) : P.marley);
        if (marleyDoor == null) marleyDoor = FindMarleyDoorLeaf(sceneBell != null ? Story.Center(sceneBell) : P.marley, house);

        // Deurbel: het object 'doorbell' uit de scene. Indrukken = de dialoog begint.
        if (sceneBell != null)
        {
            bellPos = Story.Center(sceneBell);
            bellLight = Story.MakeLight("Lampje deurbel", bellPos + MarleyDoorOut * 0.15f, LightType.Point, new Color(1f, 0.8f, 0.4f), 0f, 1.2f, transform);
            Story.EnsureCollider(sceneBell, 0.08f); // zonder collider kan je hand de bel niet raken
            marleyTouch = Story.AddInteractable<XRSimpleInteractable>(sceneBell);
            marleyTouch.selectEntered.AddListener(_ => marleyTouched = true);
            marleyTouch.enabled = false;
            float fromMarker = Story.FlatDist(bellPos, P.marley);
            Debug.Log($"[Home Together] Deurbel Marley: '{sceneBell.name}' op {bellPos} ({fromMarker:0.0} m van Story_Marley), huis '{(house != null ? house.name : "-")}', deur '{(marleyDoor != null ? marleyDoor.name : "-")}'.");
            if (fromMarker > 6f) Debug.LogWarning("[Home Together] De deurbel hangt ver van de marker Story_Marley: zet de marker voor Marleys nieuwe voordeur.");
            return;
        }
        // Geen bel in de scene: een knopje naast de voordeur.
        Vector3 side = Vector3.Cross(Vector3.up, MarleyDoorOut);
        Vector3 at = MarleyDoorPos + Vector3.up * 1.3f + side * 0.75f + MarleyDoorOut * 0.06f;
        var plate = Story.Block("Deurbel Marley", PrimitiveType.Cube, at, new Vector3(0.09f, 0.14f, 0.03f), new Color(0.85f, 0.8f, 0.65f), transform);
        plate.transform.rotation = Quaternion.LookRotation(MarleyDoorOut);
        var button = Story.Block("Knop", PrimitiveType.Cylinder, at + MarleyDoorOut * 0.02f, new Vector3(0.04f, 0.01f, 0.04f), new Color(1f, 0.85f, 0.3f), plate.transform, false);
        button.transform.rotation = Quaternion.FromToRotation(Vector3.up, MarleyDoorOut);
        bellPos = at;
        bellLight = Story.MakeLight("Lampje deurbel", at + MarleyDoorOut * 0.15f, LightType.Point, new Color(1f, 0.8f, 0.4f), 0f, 1.2f, transform);
        marleyTouch = Story.AddInteractable<XRSimpleInteractable>(plate);
        marleyTouch.selectEntered.AddListener(_ => marleyTouched = true);
        marleyTouch.enabled = false;
        Debug.LogWarning($"[Home Together] Geen '{marleyBellName}' in de scene: eenvoudige deurbel gemaakt bij {at}. Marleys deur: {(marleyDoor != null ? marleyDoor.name : "geen object, marker Story_Marley")} op {MarleyDoorPos}");
    }

    /// <summary>
    /// Het deurblad van Marleys voordeur: het dichtstbijzijnde 'Exterior_Door…'-blad (geen kozijn, slot, scharnier of
    /// klink) binnen 3 m van de bel. Zonder treffer: het oude zoeken naar een deel met 'door' in het huis.
    /// </summary>
    GameObject FindMarleyDoorLeaf(Vector3 near, GameObject house)
    {
        string[] notLeaf = { "frame", "lock", "hinge", "handle", "pommel", "wall", "baseboard", "bell" };
        GameObject best = null;
        float bestD = 3f;
        foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            var t = r.transform;
            // naar boven tot het object met 'door' in de naam (de mesh zit soms een niveau dieper)
            while (t != null && t.name.IndexOf("door", StringComparison.OrdinalIgnoreCase) < 0) t = t.parent;
            if (t == null || t.IsChildOf(transform)) continue;
            string n = t.name.ToLowerInvariant();
            bool skip = false;
            foreach (var w in notLeaf) if (n.Contains(w)) { skip = true; break; }
            if (skip) continue;
            float d = Vector3.Distance(Story.Center(t.gameObject), near);
            if (d < bestD) { bestD = d; best = t.gameObject; }
        }
        if (best != null || house == null) return best;
        float bd = float.MaxValue;
        foreach (var t in house.GetComponentsInChildren<Transform>(true))
        {
            if (t == house.transform || t.name.IndexOf("door", StringComparison.OrdinalIgnoreCase) < 0 || t.GetComponentInChildren<Renderer>() == null) continue;
            float d = Story.FlatDist(Story.Center(t.gameObject), near);
            if (d < bd) { bd = d; best = t.gameObject; }
        }
        return best;
    }

    /// <summary>
    /// Marleys huis had geen collider: Kevin liep er dwars door (Renzo 02/12). Een MeshCollider op hetzelfde model komt
    /// uit Resources (een prefab, zodat de collision-mesh ook in de Quest-build meegaat; het model zelf is niet
    /// leesbaar en in de scene statisch gebatcht). Zonder prefab: een doos rond het huis.
    /// </summary>
    void AddMarleyHouseCollider(GameObject house)
    {
        if (house == null) return;
        var mr = house.GetComponent<MeshRenderer>();
        // Heeft het huis al colliders (het nieuwe House2 van Viktor, 07/12: muren, deur...), dan niets toevoegen:
        // de collider-prefab hieronder is de vorm van het oude huis en zou onzichtbare muren maken.
        foreach (var c in house.GetComponentsInChildren<Collider>())
            if (!c.isTrigger) return;
        var prefab = Resources.Load<GameObject>("HomeTogether/MarleyHouseCollider");
        GameObject col;
        if (prefab != null)
        {
            col = Instantiate(prefab, house.transform, false);
            col.transform.localPosition = Vector3.zero;
            col.transform.localRotation = Quaternion.identity;
            col.transform.localScale = Vector3.one;
        }
        else
        {
            col = new GameObject("MarleyHouseCollider (doos)");
            col.transform.SetParent(transform, false);
            var b = mr != null ? mr.bounds : Story.Bounds(house);
            col.transform.position = b.center;
            col.AddComponent<BoxCollider>().size = b.size;
        }
        col.name = "Collider Marleys huis";
        Debug.Log($"[Home Together] Marleys huis '{house.name}' kreeg een collider ({(prefab != null ? "mesh" : "doos")}).");
    }

    Light bellLight;
    Vector3 bellPos;

    /// <summary>
    /// Kevin drukt op Marleys deurbel: eerst de bel, 1,5 s stilte, dan haar stem achter de deur
    /// ("Hold on a minute darling, I'm almost there"). Het verhaal loopt intussen gewoon door.
    /// </summary>
    IEnumerator AtMarleysDoor()
    {
        marleyTouched = false;
        if (marleyTouch != null) marleyTouch.enabled = true;
        if (bellLight != null) StartCoroutine(Pulse(bellLight, 0.3f, 1.5f, () => marleyTouch != null && marleyTouch.enabled));
        yield return WaitFor(() => marleyTouched, marleyDoorTimeout);
        if (marleyTouch != null) marleyTouch.enabled = false;
        if (!marleyTouched) yield break; // niet aangebeld: het verhaal gaat toch verder
        var bell = StorySounds.Play("doorbell", bellPos, 0.45f); // playtest 14/12: too loud
        float bellLen = bell != null && bell.clip != null ? bell.clip.length : 1.5f;
        yield return new WaitForSeconds(bellLen + 1.5f);
        // Achter de deur, maar duidelijk hoorbaar (Renzo 02/12: was te zacht): vol volume tot 4 m, minder 3D.
        var marleyVoice = StorySounds.Play("marleydoor", bellPos + Vector3.up * 0.3f - MarleyDoorOut * 0.4f, 1f);
        if (marleyVoice != null) { marleyVoice.minDistance = 4f; marleyVoice.maxDistance = 30f; marleyVoice.spatialBlend = 0.6f; }
        else Debug.LogWarning("[Home Together] Geen opname 'marleydoor' (staat het bestand als Git LFS-verwijzing op de schijf? Doe dan 'git lfs pull').");
        CallSubtitles.Play(marleyVoice, marleyDoorSubtitles); // zonder opname staat de zin er toch, op de klok
    }

    bool windowHint;

    /// <summary>Het open raam is de vluchtroute: koud licht valt naar binnen en pulseert, met een lichtspoor naar het raam.</summary>
    IEnumerator WindowHint()
    {
        var cold = new Color(0.6f, 0.75f, 1f);
        var main = Story.MakeLight("Licht raam", P.gardenWindow + Vector3.up * 0.3f, LightType.Point, cold, 0f, 7f, transform);
        var path = Story.MakeLight("Lichtspoor raam", Floor(Vector3.Lerp(doorInside, P.gardenWindow, 0.55f), 0.4f), LightType.Point, cold, 0f, 4f, transform);
        StartCoroutine(Pulse(main, 4f, 10f, () => windowHint));
        StartCoroutine(Pulse(path, 1f, 4f, () => windowHint));
        float next = Time.time + 3f;
        while (windowHint)
        {
            if (Time.time > next) { StorySounds.Play("wind", P.gardenWindow, 0.7f); next = Time.time + 5f; }
            yield return null;
        }
        yield return null;
        if (main != null) Destroy(main.gameObject);
        if (path != null) Destroy(path.gameObject);
    }

    void OpenWindow()
    {
        // Een windvlaag gooit het tuinraam open: glas weg, wind en sneeuw naar binnen.
        StorySounds.Play("glass", P.gardenWindow, 1f);
        StorySounds.Play("wind", P.gardenWindow, 0.9f, true);
        foreach (var part in windowParts)
        {
            if (part == null) continue;
            foreach (var c in part.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            if (part.name.IndexOf("Glass", StringComparison.OrdinalIgnoreCase) >= 0) part.SetActive(false);
        }
        if (windowParts.Count == 0) Debug.LogWarning("[Home Together] Geen raam gevonden bij Story_Tuinraam: zet de marker op het tuinraam.");
    }

    // 9a. In de kast: de inbreker loopt langs en blijft staan. Dan de samen-actie.
    IEnumerator Step9a_Closet(Action<bool> done)
    {
        step = "9a In de kast";
        StopRobWalk(); // vanaf nu stuurt deze stap de inbreker
        BeginHiding(); // vanaf nu alleen nog rondkijken, hoofd onder de plank
        beamForcedOff = true; // flashlight off while hiding, or the burglar would see the light (BeamFollowsGaze keeps it off)
        if (flashBeam != null) flashBeam.enabled = false;
        // Kevin staat in de kast: de deuren gaan zacht dicht tot een kier. Hij kijkt door de spleet naar de gang.
        StorySounds.Play("creak", P.closet, 0.4f, false, null, 1.6f);
        StartCoroutine(MoveClosetDoors(closetPeekGap, 1.2f));
        closetLight.intensity = 0.25f; // bijna donker binnen: alleen strepen licht van buiten
        closetLight.range = 1.2f;

        // Playtest 07/12: the burglar stands in front of the closet 5 s after Kevin steps in, then walks to the
        // tree, and the joint action runs while he is there.
        Vector3 front = Floor(P.closet + closetFront * 1.1f, 0f);
        AudioSource breath = null;
        bool atTree = true;
        if (rob != null)
        {
            if (!rob.activeSelf) { rob.SetActive(true); rob.transform.position = Floor(doorInside, 0f); }
            // Zaklamp van de inbreker: die zie je door de kier over de deuren glijden.
            if (robTorch == null)
            {
                robTorch = Story.MakeLight("Zaklamp inbreker", rob.transform.position + Vector3.up * 1.5f, LightType.Spot, Color.white, 6f, 15f, rob.transform);
                robTorch.spotAngle = 35f;
            }
            StartCoroutine(TorchOnCloset());
            StartCoroutine(Footsteps("step", rob.transform.position, front, 5, 0.6f, 0.9f));
            yield return WalkTimed(rob.transform, front, robToClosetSeconds, robAnim);
            Story.Face(rob.transform, P.closet);
            breath = StorySounds.Play("breath", rob.transform.position + Vector3.up * 1.6f, 0.8f, true, rob.transform);
            yield return new WaitForSeconds(1.5f); // he listens at the closet for a moment
            StorySounds.Stop(breath);
            var stand = PresentStandSpot(out _, out _);
            StartCoroutine(Footsteps("step", rob.transform.position, stand, 5, 0.6f, 0.7f));
            atTree = false;
            StartCoroutine(RunThen(Story.Walk(rob.transform, stand, 1.1f, robAnim, 0.3f), () => atTree = true));
        }
        StartCoroutine(CreakWhenMovingTooFast());
        bool result = false;
        yield return JointAction(ok => result = ok);
        yield return WaitFor(() => atTree, 8f); // the ending moves him again: not two walks at once
        // Gelukt (held): Kevin mag eruit zoals voorheen. Anders blijft hij in de (dichte) kast zitten tot de inbreker
        // met het pakje buiten is (Step10_Ending, Renzo 02/12).
        if (result) EndHiding();
        done(result);
    }

    /// <summary>
    /// Kevin zit in de kast en de samen-actie hielp niet: de inbreker loopt (met padzoeken) naar de kerstboom, pakt
    /// present_05 op, draagt het mee en loopt door de achterdeur naar buiten. Zolang hij bezig is blijft de kast dicht
    /// en zijn de zaklamp van Kevin en het kastlampje uit (Renzo 02/12).
    /// </summary>
    IEnumerator RunThen(IEnumerator routine, Action then)
    {
        yield return routine;
        then();
    }

    IEnumerator RobTakesPresentWhileHidden()
    {
        beamForcedOff = true; // BeamFollowsGaze zet hem anders meteen weer aan
        if (flashBeam != null) flashBeam.enabled = false;
        if (closetLight != null) closetLight.intensity = 0f;
        if (rob == null) yield break;
        if (!rob.activeSelf) { rob.SetActive(true); rob.transform.position = Floor(doorInside, 0f); }
        Vector3 standAt = PresentStandSpot(out var present, out var grabAt);
        if (Story.FlatDist(rob.transform.position, standAt) > 0.3f)
        {
            StartCoroutine(Footsteps("step", rob.transform.position, standAt, 6, 0.7f, 0.7f));
            yield return WalkTimed(rob.transform, standAt, 3f, robAnim);
        }
        Story.Face(rob.transform, grabAt);
        yield return new WaitForSeconds(0.6f);
        if (present != null)
        {
            // Oppakken: geen physics meer, vast aan de inbreker op heuphoogte voor hem.
            foreach (var c in present.GetComponentsInChildren<Collider>()) c.enabled = false;
            foreach (var rb in present.GetComponentsInChildren<Rigidbody>()) rb.isKinematic = true;
            present.transform.SetParent(rob.transform, true);
            present.transform.position = rob.transform.position + Vector3.up * 1.0f + rob.transform.forward * 0.35f;
            Debug.Log("[Home Together] Inbreker pakt 'present_05' en loopt naar buiten.");
        }
        else Debug.LogWarning("[Home Together] 'present_05' niet gevonden: de inbreker loopt zonder pakje naar buiten.");
        yield return new WaitForSeconds(0.4f);
        // 7 s from the tree to the back door; the door slams as soon as he is outside.
        if (robTorch != null) robTorch.enabled = false;
        StartCoroutine(Footsteps("step", rob.transform.position, doorInside, 9, 0.7f, 0.7f));
        yield return WalkTimed(rob.transform, doorInside, robTreeToDoorSeconds, robAnim);
        yield return Story.Walk(rob.transform, Floor(doorOutside + doorOut * 0.6f, 0f), 2f, robAnim, -1f);
        CloseBackDoor();
        StorySounds.Play("slam", doorInside + Vector3.up, 0.6f);
        rob.SetActive(false);
        yield return new WaitForSeconds(1.5f);
    }

    [Header("Kast (tijden, playtest 07/12)")]
    [Tooltip("Seconds from stepping into the closet until the burglar stands in front of it.")] public float robToClosetSeconds = 5f;
    [Tooltip("Seconds for the burglar from the Christmas tree to the back door (ending 'presents').")] public float robTreeToDoorSeconds = 7f;

    /// <summary>Where the burglar stands to take present_05 under the tree.</summary>
    Vector3 PresentStandSpot(out GameObject present, out Vector3 grabAt)
    {
        var treeObj = Named(Names.tree, P.tree);
        Vector3 treePos = treeObj != null ? Story.Center(treeObj) : P.tree;
        present = Named("present_05", treePos);
        grabAt = present != null ? present.transform.position : treePos;
        return Floor(grabAt + Story.FlatDir(grabAt, P.closet, P.forward) * 0.6f, 0f);
    }

    /// <summary>Walks a route around obstacles in about 'seconds' (faster if the route is long, never slower than 0.6 m/s).</summary>
    IEnumerator WalkTimed(Transform who, Vector3 target, float seconds, Animator anim)
    {
        target = new Vector3(target.x, who.position.y, target.z);
        List<Vector3> path = null;
        foreach (float r in new[] { 0.3f, 0.2f, 0.12f, 0.07f })
            if ((path = Story.FindPath(who, who.position, target, r)) != null) break;
        if (path == null) { yield return Story.Walk(who, target, 1f, anim, -1f); yield break; }
        float len = 0f;
        Vector3 at = who.position;
        foreach (var p in path) { len += Story.FlatDist(at, p); at = p; }
        float speed = Mathf.Max(0.6f, len / Mathf.Max(0.5f, seconds));
        yield return WalkPath(who, path, speed, anim);
    }

    /// <summary>De inbreker schijnt langzaam heen en weer over de kastdeuren, zolang Kevin erin zit.</summary>
    IEnumerator TorchOnCloset()
    {
        Vector3 side = Vector3.Cross(Vector3.up, closetFront);
        while (robTorch != null && robTorch.enabled && step.StartsWith("9a"))
        {
            Vector3 target = P.closet + side * Mathf.Sin(Time.time * 0.9f) * 0.6f + Vector3.up * (0.2f + 0.2f * Mathf.Sin(Time.time * 0.5f));
            robTorch.transform.rotation = Quaternion.Slerp(robTorch.transform.rotation, Quaternion.LookRotation(target - robTorch.transform.position), Time.deltaTime * 4f);
            yield return null;
        }
    }

    IEnumerator CreakWhenMovingTooFast()
    {
        Quaternion last = head.rotation;
        float cooldown = 0f;
        while (step.StartsWith("9a"))
        {
            float speed = Quaternion.Angle(last, head.rotation) / Mathf.Max(Time.deltaTime, 0.001f);
            last = head.rotation;
            cooldown -= Time.deltaTime;
            if (speed > 150f && cooldown <= 0f) { StorySounds.Play("creak", P.closet, 0.5f, false, null, 1.6f); cooldown = 1.5f; }
            yield return null;
        }
    }

    // 9b. Door de sneeuw: hekje kraakt achter hem, voetstappen volgen hem. Dan de samen-actie.
    IEnumerator Step9b_Snow(Action<bool> done)
    {
        step = "9b Door de sneeuw";
        StopRobWalk();
        if (rob != null) rob.SetActive(false);
        yield return new WaitForSeconds(1f);
        StartCoroutine(Follower());
        // Kevin is vrij buiten; bij Marley branden de lampen. Pas aan haar deur gaat het verhaal verder.
        yield return AtMarleysDoor();
        tipDoneFor = step;
        yield return new WaitForSeconds(2f); // terwijl Marley eraan komt, gebeurt de rest (inbreker weg, enz.)
        yield return JointAction(done);
    }

    [Header("Inbreker achter Kevin aan (8, binnen)")]
    [Tooltip("Speed (m/s) of the burglar coming after Kevin in the house. Slower than walking: Kevin can always get away.")] public float robChaseSpeed = 0.9f;
    [Tooltip("The burglar stops this far (m) behind Kevin: pressure, never caught.")] public float robChaseGap = 4f;

    bool robChasing;

    /// <summary>
    /// Playtest 14/12: the burglar did too little. Once the vote is over he slowly comes after Kevin through the house
    /// with his torch, until Kevin is in the closet or out of the window (never outside). First a route to where Kevin
    /// is now, then along Kevin's own trail (walkable, no walls). He stops 'robChaseGap' behind Kevin: never caught.
    /// </summary>
    IEnumerator RobChases()
    {
        if (rob == null || head == null || !rob.activeSelf) yield break;
        List<Vector3> trail = null;
        foreach (float r in new[] { 0.25f, 0.15f, 0.08f })
            if ((trail = Story.FindPath(rob.transform, rob.transform.position, Floor(head.position, 0f), r)) != null) break;
        if (trail == null) { Debug.LogWarning("[Home Together] Inbreker: geen route naar Kevin, hij volgt niet."); yield break; }
        trail.Insert(0, rob.transform.position);
        if (robTorch == null && !lightsOn) // only in the dark, like when he comes in
        {
            robTorch = Story.MakeLight("Zaklamp inbreker", rob.transform.position + Vector3.up * 1.5f, LightType.Spot, Color.white, 6f, 15f, rob.transform);
            robTorch.spotAngle = 35f;
        }
        if (robTorch != null) robTorch.enabled = true;
        if (robAnim != null) robAnim.applyRootMotion = false;
        int next = 1;
        while (robChasing && rob.activeSelf && head != null)
        {
            RecordTrail(trail);
            Vector3 kevin = Floor(head.position, 0f);
            bool walk = next < trail.Count && Story.FlatDist(rob.transform.position, kevin) > robChaseGap;
            if (walk)
            {
                Vector3 p = trail[next];
                Vector3 dir = Story.Flat(p - rob.transform.position);
                if (dir.sqrMagnitude > 0.0001f) rob.transform.rotation = Quaternion.Slerp(rob.transform.rotation, Quaternion.LookRotation(dir), Time.deltaTime * 6f);
                rob.transform.position = Vector3.MoveTowards(rob.transform.position, p, robChaseSpeed * Time.deltaTime);
                if ((rob.transform.position - p).sqrMagnitude < 0.01f) next++;
            }
            else Story.Face(rob.transform, kevin);
            if (robAnim != null) robAnim.speed = walk ? 1f : 0f;
            if (robTorch != null) robTorch.transform.rotation = Quaternion.Slerp(robTorch.transform.rotation, Quaternion.LookRotation(head.position - robTorch.transform.position), Time.deltaTime * 3f);
            yield return null;
        }
        // No cleanup here: step 9a/9b already took over the burglar (walk, animation) by now.
    }

    void RecordTrail(List<Vector3> trail)
    {
        Vector3 at = Floor(head.position, 0f);
        if (Story.FlatDist(at, trail[trail.Count - 1]) > 0.5f) trail.Add(at);
    }

    /// <summary>
    /// Voetstappen in de sneeuw achter Kevin, alleen als hij echt beweegt (Renzo 02/12): stilstaan = stil.
    /// Het ritme volgt zijn tempo (een stap per ~0,7 m), het geluid blijft hetzelfde.
    /// </summary>
    IEnumerator Follower()
    {
        const float minSpeed = 0.3f, stride = 0.7f;
        Vector3 lastPos = head.position;
        float speed = 0f, sinceStep = 0f;
        bool continuous = IsLongRecording("snowstep");
        AudioSource src = continuous ? StorySounds.Play("snowstep", Floor(head.position, 0f), 0.9f, true) : null;
        float vol = 0f; // own copy: StoryFocus changes src.volume every frame
        if (src != null) src.volume = vol;
        while (step.StartsWith("9b"))
        {
            float moved = Story.FlatDist(head.position, lastPos);
            lastPos = head.position;
            if (moved > 1f) moved = 0f; // verhaal-teleport, geen stap
            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            speed = Mathf.Lerp(speed, moved / dt, Mathf.Clamp01(dt * 6f)); // afgevlakt: hoofdwiebelen telt niet
            Vector3 toMarley = Story.FlatDir(head.position, P.marley, P.forward);
            Vector3 behind = Floor(head.position - toMarley * 5f, 0f);
            bool walking = speed > minSpeed;
            if (continuous)
            {
                // Eén doorlopende opname achter Kevin: hoorbaar zolang hij loopt, stil als hij stilstaat.
                if (src != null)
                {
                    src.transform.position = behind;
                    vol = Mathf.MoveTowards(vol, walking ? 0.9f : 0f, dt * 4f);
                    src.volume = vol;
                }
            }
            else if (walking)
            {
                sinceStep += moved;
                if (sinceStep >= stride) { sinceStep = 0f; StorySounds.Play("snowstep", behind, 0.9f); }
            }
            else sinceStep = stride * 0.6f; // eerste stap komt snel als hij weer begint te lopen
            yield return null;
        }
        StorySounds.Stop(src);
    }

    IEnumerator JointAction(Action<bool> done)
    {
        string label;
        bool strong;
        if (dogInside) { label = "Make the dog bark"; strong = true; }
        else if (marleyKnows) { label = "Make Marley turn on the light"; strong = true; }
        else { label = "Make the phone ring"; strong = false; }

        bool success = false;
        yield return Together(label, ok => success = ok);
        choices.Add("samen=" + (success ? "gelukt" : "mislukt"));
        if (success)
        {
            if (dogInside && dog != null)
            {
                for (int i = 0; i < 4; i++) { StorySounds.Play("bark", dog.transform.position + Vector3.up * 0.4f, 1f); yield return new WaitForSeconds(0.45f); }
                StartCoroutine(DogWalk(Floor(doorInside, 0f), 4f, 0.2f)); // staat eerst op als hij zat
            }
            else if (marleyKnows)
            {
                marleyLight.intensity = 12f;
                Story.MakeLight("Buitenlamp Marley", Floor(Vector3.Lerp(P.marley, P.gardenWindow, 0.5f), 4f), LightType.Point, new Color(1f, 0.9f, 0.7f), 8f, 30f, transform);
            }
            else
            {
                StartRinging();
                yield return new WaitForSeconds(4f);
                StopRinging();
            }
        }
        if (rob != null && rob.activeSelf) Story.Face(rob.transform, dogInside && dog != null ? dog.transform.position : P.marley);
        done(success && strong);
    }

    // 10. Het einde. Elk einde heeft een duidelijk slot in de wereld (geen tekst): het gevaar is voorbij,
    // er komt iemand of iets naar Kevin toe, en pas als hij dat gezien heeft gaan de lichten rustig uit.
    IEnumerator Step10_Ending(bool strongSuccess)
    {
        ending = strongSuccess ? "held" : escaped ? "weg" : "cadeau";
        step = "10 Einde: " + ending;
        tipDoneFor = step; // the presents tip only once the tree lights are back on (EndingPresents)
        Debug.Log("[Home Together] Einde: " + ending + " (" + string.Join(", ", choices) + ")");
        // Het einde gaat pas naar de website als het zwarte eindscherm komt (EndCredits): anders toont het grote scherm
        // de keuzes al over Kevins beeld terwijl hij het einde nog speelt.

        // In de kast en het pakjes-einde: de kast blijft dicht en donker tot de inbreker met het pakje buiten is,
        // dan meteen het eindscherm met de keuzeboom (Renzo 02/12). Met een tijdslimiet: het spel eindigt altijd.
        if (hidden && ending == "cadeau")
        {
            bool robOut = false;
            if (cinematicEndings) BeforeTheftInCloset();
            StartCoroutine(RunThen(RobTakesPresentWhileHidden(), () => robOut = true));
            yield return WaitFor(() => robOut, 90f);
            if (!robOut) Debug.LogWarning("[Home Together] Inbreker na 90 s nog niet buiten: het spel eindigt toch.");
            EndHiding();
            // Extra (14/12, HomeTogetherEndings.cs): busje weg, kast open, lege plek onder de boom, ouders komen thuis.
            if (cinematicEndings) { yield return AfterTheftInCloset(); yield return ParentsComeHome(); }
            yield return EndCredits();
            yield break;
        }

        // Zat Kevin in de kast: de deuren zwaaien helemaal open, hij mag eruit.
        if (hidden)
        {
            StorySounds.Play("creak", P.closet, 0.7f, false, null, 1.2f);
            StartCoroutine(MoveClosetDoors(1f, 1.5f));
            closetLight.intensity = 0f;
        }

        if (ending == "held") yield return EndingHero();
        else if (ending == "weg") yield return EndingEscaped();
        else yield return EndingPresents();

        // Extra (14/12, HomeTogetherEndings.cs): na elk einde komen de ouders thuis (en bij held nog wat meer).
        if (cinematicEndings) yield return EndingExtras();
        yield return EndCredits();
    }

    // HELD: de inbreker schrikt en rent weg, de politie komt echt aan (sirene stopt, zwaailichten blijven),
    // dan komt een agent naar Kevin toe en zegt dat alles in orde is en dat hij naar binnen mag.
    IEnumerator EndingHero()
    {
        if (rob != null && rob.activeSelf)
        {
            Story.Face(rob.transform, head.position);
            StorySounds.Play("growl", rob.transform.position + Vector3.up * 1.5f, 0.6f, false, null, 0.7f);
            yield return new WaitForSeconds(0.8f);
            yield return RobLeaves(3f); // zichtbaar weg door de achterdeur
            CloseBackDoor();
        }
        // Rennende stappen rond het huis, naar de straat.
        StartCoroutine(Footsteps("snowstep", doorOutside + doorOut * 3f, P.street + P.right * 8f, 12, 0.22f, 1f));

        // De politie komt van rechts en stopt voor het huis: de sirene zwelt aan en valt stil, de lichten blijven.
        Vector3 stop = Floor(P.street, 0f);
        if (escaped)
        {
            // Kevin is outside at Marley's: always from the right, on the road, stopping where he can see it.
            // Playtest 14/12: picking the side from where Kevin stood, lifted over the hedges, looked like driving through them.
            stop = Floor(P.street + P.right * VisibleStopDistance(P.right), 0f);
            yield return PoliceArrives(P.street + P.right * 45f, stop, 7f, 0f, 0.6f, 1f);
        }
        else yield return PoliceArrives(stop + P.right * 40f, stop, 7f, 0f, 0.6f, 1f); // zichtbare politieauto met zwaailichten
        StorySounds.Play("slam", stop + Vector3.up, 0.6f, false, null, 0.8f); // portier
        yield return new WaitForSeconds(2.5f);

        yield return OfficerComes(true);
    }

    // WEG: Marley doet open (warm licht, haar deur), achter Kevin rennen de inbrekers naar hun busje en scheuren weg.
    // Dan komt de politie (Marley belde) en schijnt blauw licht over zijn huis in de verte. Kevin staat veilig bij Marley.
    IEnumerator EndingEscaped()
    {
        Vector3 door = MarleyDoorPos;
        var warm = Story.MakeLight("Marleys deur open", door + Vector3.up * 1.6f + MarleyDoorOut * 0.8f, LightType.Point, new Color(1f, 0.75f, 0.45f), 0f, 10f, transform);
        StorySounds.Play("creak", door + Vector3.up, 0.6f, false, null, 0.9f);
        for (float t = 0f; t < 1.5f; t += Time.deltaTime) { warm.intensity = Mathf.Lerp(0f, 7f, t / 1.5f); yield return null; }
        if (marleyDoor != null) Story.SetActive(marleyDoor, false); // de deur staat open: je kijkt haar warme gang in
        if (cinematicEndings) StartCoroutine(MarleyStepsOut(marleySafeSubtitles, "marleysafe", false)); // extra: Marley zelf in de deuropening
        yield return new WaitForSeconds(1.5f);

        // Achter hem: rennende stappen, busdeur, motor, het busje rijdt weg met zijn koplampen.
        if (rob != null) rob.SetActive(false);
        StartCoroutine(Footsteps("snowstep", doorOutside, P.street, 8, 0.25f, 1f));
        yield return new WaitForSeconds(2f);
        StorySounds.Play("slam", P.street + Vector3.up, 0.8f, false, null, 0.7f);
        var engine = StorySounds.Play("engine", P.street, 1f, true);
        // Het busje moet vanaf Marleys deur te zien zijn: zo nodig rijdt het net boven de hagen uit (Renzo 02/12).
        // Het rijdt de kant op die je vanaf Marleys deur kunt zien (de andere kant ligt achter Kevins huis).
        Vector3 vanFrom = P.street, vanTo = P.street + VisibleRoadDir() * 40f;
        // Zo hoog dat ongeveer de bovenste helft boven de haag uitkomt (de haag verbergt de wielen).
        float vanLift = LiftToSeeOverHedges(vanFrom, vanTo, 1.3f);
        Renderer _b, _r;
        Transform fakeVan = van == null ? BuildCar("Busje inbrekers (einde)", false, true, out _b, out _r).transform : null;
        var vanExtras = new List<GameObject>();
        Transform vanBody = van != null ? van : fakeVan;
        if (vanBody != null)
        {
            PlaceVan(vanFrom, true);
            if (van != null) van.rotation = Quaternion.LookRotation(vanTo - vanFrom);
            // Lampen op het busje zelf (fel, onverlicht materiaal) en een zwak licht erop: in het donker zie je het rijden.
            var vb = Story.Bounds(vanBody.gameObject);
            Vector3 fwd = (vanTo - vanFrom).normalized, side = Vector3.Cross(Vector3.up, fwd);
            float halfLen = Mathf.Max(Vector3.Dot(vb.extents, new Vector3(Mathf.Abs(fwd.x), 0f, Mathf.Abs(fwd.z))), 1.5f);
            float lampY = vb.min.y + 0.7f;
            for (int s = -1; s <= 1; s += 2)
            {
                foreach (var (sign, col, name) in new[] { (1f, new Color(1f, 0.97f, 0.85f), "Koplamp"), (-1f, new Color(1f, 0.08f, 0.05f), "Achterlicht") })
                {
                    var lamp = Story.Block(name + " busje", PrimitiveType.Cube, new Vector3(vb.center.x, lampY, vb.center.z) + fwd * sign * (halfLen + 0.02f) + side * s * 0.7f,
                        new Vector3(0.35f, 0.25f, 0.35f), col, vanBody, false);
                    var ls = vanBody.lossyScale;
                    lamp.transform.localScale = new Vector3(0.35f / ls.x, 0.25f / ls.y, 0.35f / ls.z);
                    MakeGlowing(lamp.GetComponent<Renderer>(), col);
                    vanExtras.Add(lamp);
                }
            }
            var fill = Story.MakeLight("Licht op busje", vb.center + Vector3.up * 1f + Story.FlatDir(vb.center, head.position, side) * 3f, LightType.Point, new Color(0.8f, 0.85f, 1f), 18f, 8f, vanBody); // aan Kevins kant: je ziet de zijkant
            vanExtras.Add(fill.gameObject);
        }
        var lamps = Story.MakeLight("Koplampen busje", Floor(P.street, 1f + vanLift), LightType.Spot, Color.white, 20f, 30f, transform);
        lamps.spotAngle = 70f;
        lamps.transform.rotation = Quaternion.LookRotation(P.right);
        var tail = Story.MakeLight("Achterlichten busje", Floor(P.street, 1f + vanLift), LightType.Point, new Color(1f, 0.1f, 0.05f), 2f, 4f, transform);
        Debug.Log($"[Home Together] Einde weg: busje rijdt {vanLift:0.00} m hoger zodat Kevin het boven de hagen ziet.");
        for (float t = 0f; t < 7f; t += Time.deltaTime)
        {
            Vector3 at = Vector3.Lerp(vanFrom, vanTo, Mathf.SmoothStep(0f, 1f, t / 7f));
            if (engine != null) { engine.transform.position = at; engine.volume = 1f - t / 7f; }
            PlaceVan(at, true, vanLift);
            if (van != null) van.rotation = Quaternion.LookRotation(vanTo - vanFrom);
            lamps.transform.position = Floor(at + (vanTo - vanFrom).normalized * 2.6f, 1f + vanLift);
            lamps.transform.rotation = Quaternion.LookRotation(vanTo - vanFrom);
            tail.transform.position = Floor(at - (vanTo - vanFrom).normalized * 2.8f, 1f + vanLift);
            if (fakeVan != null) fakeVan.SetPositionAndRotation(Floor(at, vanLift), Quaternion.LookRotation(vanTo - vanFrom));
            yield return null;
        }
        foreach (var e in vanExtras) if (e != null) Destroy(e);
        PlaceVan(P.street, false);
        StorySounds.Stop(engine);
        Destroy(lamps.gameObject);
        Destroy(tail.gameObject);
        if (fakeVan != null) Destroy(fakeVan.gameObject);

        // Even later: sirene van links, de politieauto met zwaailichten komt aanrijden en stopt waar de sirene stopt.
        yield return new WaitForSeconds(2f);
        // Always from the right, on the road (not lifted over the hedges), stopping on a stretch Kevin can see.
        yield return PoliceArrives(P.street + P.right * 45f, P.street + P.right * VisibleStopDistance(P.right), 6f, 0f, 0.5f, 0.5f);
        yield return new WaitForSeconds(3f);
    }

    /// <summary>
    /// De politie rijdt zichtbaar aan: een witte auto met een zwaailichtbalk op het dak (en blauw/rood licht in de
    /// omgeving), synchroon met de sirene. Waar de sirene stopt, stopt de auto; de zwaailichten blijven draaien.
    /// </summary>
    IEnumerator PoliceArrives(Vector3 from, Vector3 to, float seconds, float lift, float startVolume, float endVolume)
    {
        var siren = StorySounds.Play("siren", from, startVolume, true);
        var car = BuildCar("Politieauto", true, false, out var barBlue, out var barRed).transform;
        Vector3 dir = Story.FlatDir(from, to, P.right);
        float roof = 0.35f + 1.0f + 0.7f + 0.2f + lift;
        // Fel en ver (Renzo 02/12): stroboscoop-puntlichten plus twee draaiende spots. ForcePixel zodat URP ze niet
        // wegvalt achter de limiet van lampen per object.
        var blue = Story.MakeLight("Zwaailicht blauw", Floor(from, roof), LightType.Point, new Color(0.2f, 0.4f, 1f), 0f, 45f, transform);
        var red = Story.MakeLight("Zwaailicht rood", Floor(from, roof), LightType.Point, new Color(1f, 0.15f, 0.1f), 0f, 40f, transform);
        var beamBlue = Story.MakeLight("Zwaailamp blauw (draaiend)", Floor(from, roof), LightType.Spot, new Color(0.2f, 0.4f, 1f), 80f, 60f, transform);
        var beamRed = Story.MakeLight("Zwaailamp rood (draaiend)", Floor(from, roof), LightType.Spot, new Color(1f, 0.15f, 0.1f), 70f, 60f, transform);
        foreach (var l in new[] { blue, red, beamBlue, beamRed }) l.renderMode = LightRenderMode.ForcePixel;
        beamBlue.spotAngle = beamRed.spotAngle = 35f;
        StartCoroutine(PoliceStrobe(blue, false, 55f));
        StartCoroutine(PoliceStrobe(red, true, 45f));
        StartCoroutine(PoliceBeacon(beamBlue, 300f, 0f));
        StartCoroutine(PoliceBeacon(beamRed, 300f, 180f));
        StartCoroutine(FlashBar(barBlue, barRed, () => car != null));
        Debug.Log($"[Home Together] Politieauto rijdt aan ({lift:0.00} m verhoogd).");
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / seconds);
            Vector3 at = Vector3.Lerp(from, to, k);
            if (siren != null) { siren.transform.position = at; siren.volume = Mathf.Lerp(startVolume, endVolume, k); }
            car.SetPositionAndRotation(Floor(at, lift), Quaternion.LookRotation(dir));
            blue.transform.position = Floor(at - Vector3.Cross(Vector3.up, dir) * 0.4f, roof);
            red.transform.position = Floor(at + Vector3.Cross(Vector3.up, dir) * 0.4f, roof);
            beamBlue.transform.position = blue.transform.position + Vector3.up * 0.3f;
            beamRed.transform.position = red.transform.position + Vector3.up * 0.3f;
            yield return null;
        }
        car.SetPositionAndRotation(Floor(to, lift), Quaternion.LookRotation(dir));
        StorySounds.Stop(siren); // aangekomen: stilte, alleen nog de zwaailichten
    }

    // CADEAU: de inbreker loopt weg, deur dicht, busje weg: het gevaar is voorbij. De kerstboom gaat weer aan
    // met het deuntje en een warm licht op de lege plek: alles is weg, op één pakje na.
    IEnumerator EndingPresents()
    {
        if (rob != null && rob.activeSelf) yield return RobLeaves(0.9f);
        CloseBackDoor();
        StorySounds.Play("slam", doorInside + Vector3.up, 0.6f);
        yield return new WaitForSeconds(1.5f);
        var engine = StorySounds.Play("engine", P.street, 0.8f, true);
        for (float t = 0f; t < 5f; t += Time.deltaTime)
        {
            if (engine != null) { engine.transform.position = Vector3.Lerp(P.street, P.street + P.right * 35f, t / 5f); engine.volume = 0.8f * (1f - t / 5f); }
            yield return null;
        }
        StorySounds.Stop(engine);
        yield return new WaitForSeconds(1.5f);

        // De boom gaat weer aan, het deuntje lokt Kevin naar de woonkamer.
        foreach (var t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
            if ((t.name.StartsWith("present", StringComparison.OrdinalIgnoreCase) || Array.IndexOf(Names.presents, t.name) >= 0) && !t.IsChildOf(transform)) t.gameObject.SetActive(false);
        foreach (var l in treeLights) if (l != null) l.enabled = true;
        tipDoneFor = null;
        var tune = StorySounds.Play("jingle", P.tree, 0.6f, true);
        Vector3 spotPos = Floor(P.tree - Story.FlatDir(P.start, P.tree, P.forward) * 0.5f, 0f);
        parcel = Story.Block("Pakje", PrimitiveType.Cube, Floor(spotPos, 0.08f), Vector3.one * 0.16f, new Color(0.7f, 0.1f, 0.1f), transform);
        var spot = Story.MakeLight("Licht op het pakje", Floor(spotPos, 2.2f), LightType.Spot, new Color(1f, 0.85f, 0.6f), 6f, 4f, transform);
        spot.spotAngle = 35f;
        spot.transform.rotation = Quaternion.LookRotation(Vector3.down);
        // Geen tekst in de wereld (Renzo, 30/11): wachten tot Kevin echt bij het pakje staat en ernaar kijkt.
        yield return WaitFor(() => Near(parcel.transform.position, 1.8f) && Looking(parcel.transform.position, 30f), 90f);
        tipDoneFor = step;
        yield return new WaitForSeconds(3f);
        if (tune != null) tune.volume = 0.3f;
        yield return OfficerComes(false);
        StorySounds.Stop(tune);
    }

    /// <summary>
    /// Een politieagent komt naar Kevin toe (stappen in de sneeuw vanaf de straat) en zegt dat alles in orde is en dat
    /// hij naar binnen mag (geluid "police", Renzo 02/12: vervangt mama's stem).
    /// </summary>
    IEnumerator OfficerComes(bool urgent)
    {
        Vector3 from = Floor(P.street, 0f);
        Vector3 near = Floor(head.position + Story.FlatDir(head.position, from, P.forward) * 1.5f, 0f);
        if (cinematicEndings) StartCoroutine(OfficerWalksUp(near, (urgent ? 10 : 8) * (urgent ? 0.3f : 0.45f))); // extra: de agent is ook te zien
        yield return Footsteps("snowstep", from, near, urgent ? 10 : 8, urgent ? 0.3f : 0.45f, 1f);
        // Rustig, niet te luid (Renzo 02/12): gewoon een stem van iemand die 1,5 m voor hem staat.
        var voice = StorySounds.Play("police", near + Vector3.up * 1.7f, 0.75f);
        CallSubtitles.Play(voice, policeSubtitles);
        float len = voice != null && voice.clip != null ? voice.clip.length : 3f;
        yield return new WaitForSeconds(len + 1.5f);
    }

    /// <summary>Rustig afsluiten: het deuntje, alle lichten doven langzaam, dan het zwarte eindscherm met de keuzeboom.</summary>
    IEnumerator EndCredits()
    {
        StartCoroutine(FadeOutTension(4f));
        var tune = StorySounds.Play("jingle", head.position + Vector3.up * 0.5f, 0.5f, true, head);
        var lights = new List<Light>();
        var start = new List<float>();
        foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.enabled) { lights.Add(l); start.Add(l.intensity); }
        for (float t = 0f; t < 5f; t += Time.deltaTime)
        {
            for (int i = 0; i < lights.Count; i++) if (lights[i] != null) lights[i].intensity = start[i] * (1f - t / 5f);
            yield return null;
        }
        StorySounds.Stop(tune);
        // Zwart, met bovenaan de naam van de game en daaronder de hele keuzeboom (het gekozen pad in goud).
        // Dit is de enige tekst die Kevin ooit ziet. Het grote scherm krijgt het einde nu pas.
        step = "Einde";
        foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) l.enabled = false;
        var screen = BuildEndScreen();
        if (Online) StartCoroutine(session.SetEnding(ending));
        for (float t = 0f; t < endScreenSeconds; t += Time.deltaTime)
        {
            KeepEndScreen(screen.transform, t == 0f);
            yield return null;
        }
        if (Online) yield return session.EndSession();
        GameMenu.Open(); // new game or quit
    }

    // ---------- Eindscherm: zwart met de keuzeboom ----------

    static readonly string[] TreeOrder = { "telefoon", "hond", "stroom", "inbreker" };

    /// <summary>Engelse namen voor het eindscherm (vragen, opties uit Options, de samen-actie en de eindes).</summary>
    static readonly Dictionary<string, string> EndLabels = new Dictionary<string, string>
    {
        { "telefoon", "The phone rings" }, { "opnemen", "Answer it" }, { "rinkelen", "Let it ring" },
        { "hond", "The dog wants in" }, { "binnen", "Let him in" }, { "buiten", "Keep him out" },
        { "stroom", "The power goes out" }, { "kelder", "Electrical room" }, { "zaklamp", "Flashlight" },
        { "inbreker", "Someone breaks in" }, { "kast", "Hide in the closet" }, { "raam", "Out the window" },
        { "samen", "All together" }, { "gelukt", "It worked" }, { "mislukt", "It failed" },
        { "einde", "Ending" }, { "held", "Hero of the street" }, { "weg", "Just in time" }, { "cadeau", "The presents are gone" },
    };

    static readonly Color Gold = new Color(0.96f, 0.77f, 0.26f);
    static readonly Color Grey = new Color(0.42f, 0.42f, 0.45f);
    static readonly Color Question = new Color(0.75f, 0.75f, 0.78f);
    int endLayer;

    static string EndLabel(string id) => EndLabels.TryGetValue(id, out var s) ? s : id;

    GameObject BuildEndScreen()
    {
        endLayer = LayerMask.NameToLayer("UI");
        if (endLayer < 0) endLayer = 5;
        var root = new GameObject("Eindscherm (keuzeboom)");
        root.transform.SetParent(transform, false);
        root.layer = endLayer;

        var picked = new Dictionary<string, string>();
        foreach (var c in choices)
        {
            int eq = c.IndexOf('=');
            if (eq > 0) picked[c.Substring(0, eq)] = c.Substring(eq + 1);
        }
        picked["einde"] = ending;

        var rows = new List<(string id, string[] options)>();
        foreach (var id in TreeOrder) if (Options.TryGetValue(id, out var o)) rows.Add((id, o));
        rows.Add(("samen", new[] { "gelukt", "mislukt" }));
        rows.Add(("einde", new[] { "held", "weg", "cadeau" }));

        EndText(root.transform, "Home Together", new Vector2(0f, 0.98f), 2.4f, Color.white, 3f);
        float y = 0.62f;
        foreach (var (id, options) in rows)
        {
            picked.TryGetValue(id, out var chosen);
            EndText(root.transform, EndLabel(id), new Vector2(0f, y), 0.75f, Question, 2.4f);
            float span = options.Length == 2 ? 1.1f : 0.95f;
            for (int i = 0; i < options.Length; i++)
            {
                float x = (i - (options.Length - 1) * 0.5f) * span;
                bool on = chosen == options[i];
                EndText(root.transform, on ? "<b>" + EndLabel(options[i]) + "</b>" : EndLabel(options[i]), new Vector2(x, y - 0.13f), 1.15f, on ? Gold : Grey, span * 0.95f);
            }
            y -= 0.30f;
        }
        Debug.Log("[Home Together] Eindscherm: " + string.Join(", ", choices) + ", einde=" + ending);
        return root;
    }

    void EndText(Transform parent, string text, Vector2 pos, float size, Color color, float width)
    {
        var go = new GameObject("Tekst", typeof(RectTransform));
        go.layer = endLayer;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        var t = go.AddComponent<TMPro.TextMeshPro>();
        t.text = text;
        t.richText = true;
        t.alignment = TMPro.TextAlignmentOptions.Center;
        t.color = color;
        t.enableAutoSizing = true;
        t.fontSizeMin = size * 0.4f;
        t.fontSizeMax = size;
        t.fontSize = size;
        t.rectTransform.sizeDelta = new Vector2(width, size * 0.16f);
    }

    /// <summary>
    /// Houdt het eindscherm voor het hoofd (volgt rustig mee) en alles behalve het scherm zwart: elke camera
    /// (ook die van het spelerzicht naar het grote scherm) wist naar zwart en tekent alleen de laag van het scherm.
    /// </summary>
    void KeepEndScreen(Transform screen, bool snap)
    {
        if (head == null || screen == null) return;
        Vector3 fwd = Story.FlatDir(Vector3.zero, head.forward, P.forward);
        Vector3 want = head.position + fwd * endScreenDistance + Vector3.up * 0.1f;
        Quaternion rot = Quaternion.LookRotation(fwd);
        float k = snap ? 1f : 1f - Mathf.Exp(-2.5f * Time.deltaTime);
        screen.position = Vector3.Lerp(screen.position, want, k);
        screen.rotation = Quaternion.Slerp(screen.rotation, rot, k);
        if (snap || Time.frameCount % 15 == 0)
            foreach (var cam in FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.black;
                cam.cullingMask = 1 << endLayer;
            }
    }

    IEnumerator RobLeaves(float speed)
    {
        if (robTorch != null) robTorch.enabled = false;
        yield return Story.Walk(rob.transform, doorInside, speed, robAnim);
        yield return Story.Walk(rob.transform, doorOutside + doorOut * 10f, speed, robAnim);
        rob.SetActive(false);
    }

    /// <summary>The note blinks (light + paper) until Kevin picks it up, so players see they should grab it.</summary>
    IEnumerator FlashNote()
    {
        var paperT = note != null ? note.transform.Find("Paper") : null;
        var paper = paperT != null ? paperT.GetComponent<Renderer>() : null;
        Color paperColor = paper != null ? paper.material.color : Color.white;
        while (!noteRead && !noteReading && (step.StartsWith("1") || step.StartsWith("2") || step.StartsWith("3")))
        {
            float k = Mathf.PingPong(Time.time * 1.5f, 1f);
            k *= k; // short bright flash, longer dim pause
            if (noteGlow != null) noteGlow.intensity = Mathf.Lerp(0.3f, 9f, k);
            var flashing = looseNotePaper != null ? looseNotePaper : paper; // fallen to the floor: that one glows
            if (flashing != null) flashing.material.color = Color.Lerp(paperColor, Color.white, k);
            yield return null;
        }
        if (noteGlow != null) noteGlow.intensity = 0f;
        if (paper != null) paper.material.color = paperColor;
    }

    IEnumerator Pulse(Light l, float min, float max, Func<bool> whileTrue)
    {
        while (l != null && whileTrue())
        {
            l.intensity = Mathf.Lerp(min, max, 0.5f + 0.5f * Mathf.Sin(Time.time * 2f));
            yield return null;
        }
        if (l != null) l.intensity = 0f;
    }
}
