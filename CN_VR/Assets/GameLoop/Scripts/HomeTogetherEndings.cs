using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Extra eindscènes van Home Together (14/12). Alles hier komt BOVENOP de bestaande eindes (EndingHero,
/// EndingEscaped, EndingPresents, RobTakesPresentWhileHidden): die lopen precies zoals voorheen en dit bestand
/// voegt alleen toe. Met 'cinematicEndings' uit gebeurt er niets van dit bestand.
///
/// Wat erbij komt:
/// - Alle eindes: mama en papa komen thuis (auto op straat, ze rennen naar Kevin, omhelzing), daarna het eindscherm.
/// - Held: een zichtbare agent met zaklamp, de inbreker wordt bij de politieauto in de auto gezet, de hond komt
///   naar Kevin, en stond Kevin bij Marley, dan doet zij ook echt open.
/// - Weg: Marley komt in haar deuropening staan en praat tegen Kevin terwijl het busje wegscheurt.
/// - Cadeau in de kast: Kevin zegt iets als het pakje gepakt wordt; daarna rijdt het busje weg, de kast gaat open,
///   de boom gaat aan en er ligt alleen nog een strik met natte voetstappen naar de achterdeur.
///
/// Zoals overal in de game loop: de speler wordt nooit verplaatst, en elke wachtstap heeft een tijdslimiet.
/// Stemmen zonder opname tonen alleen de ondertitel (op de klok). Opnames kunnen later in
/// Resources/HomeTogetherSounds: parents_held, parents_weg, parents_cadeau, marleysafe, marleyhero, kevin_present.
///
/// Testen (Editor of testbesturing zonder bril): 7 = einde held, 8 = einde weg, 9 = einde cadeau (buiten de kast),
/// 0 = einde cadeau in de kast. Kevin blijft staan waar hij staat (alleen bij 0 gaat hij de kast in).
/// </summary>
public partial class HomeTogetherGame
{
    [Header("Nieuwe eindscènes (14/12)")]
    [Tooltip("Aan: na elk einde komen de extra scènes (ouders komen thuis, agent, Marley...). Uit: de eindes lopen precies zoals voorheen.")]
    public bool cinematicEndings = true;
    [Tooltip("Zo lang (s) wacht het kast-einde tot Kevin bij de lege plek onder de boom staat, daarna komen de ouders toch.")]
    public float emptySpotTimeout = 30f;

    public CallSubtitles.Line[] parentsHeroSubtitles =
    {
        new CallSubtitles.Line(0f, 2.6f, "<b>Mom:</b> Kevin! Oh, thank goodness!"),
        new CallSubtitles.Line(2.6f, 6.4f, "<b>Dad:</b> The officer told us everything. You were so brave."),
        new CallSubtitles.Line(6.4f, 9.6f, "<b>Mom:</b> We're home now. We're all home."),
    };
    public CallSubtitles.Line[] parentsEscapedSubtitles =
    {
        new CallSubtitles.Line(0f, 2.6f, "<b>Mom:</b> Kevin! Oh, thank goodness!"),
        new CallSubtitles.Line(2.6f, 6.4f, "<b>Dad:</b> Marley called us. You did exactly the right thing."),
        new CallSubtitles.Line(6.4f, 9.6f, "<b>Mom:</b> We're home now. We're all home."),
    };
    public CallSubtitles.Line[] parentsPresentsSubtitles =
    {
        new CallSubtitles.Line(0f, 2.6f, "<b>Mom:</b> Kevin! Oh, thank goodness!"),
        new CallSubtitles.Line(2.6f, 5.6f, "<b>Dad:</b> The presents? Forget the presents."),
        new CallSubtitles.Line(5.6f, 9.6f, "<b>Mom:</b> You're safe. That's the only gift we wanted."),
    };
    public CallSubtitles.Line[] marleySafeSubtitles =
    {
        new CallSubtitles.Line(0f, 3.4f, "<b>Marley:</b> Oh, you poor dear. Come here, you're safe with me."),
        new CallSubtitles.Line(3.4f, 7.4f, "<b>Marley:</b> I've called the police, and your parents are on their way."),
    };
    public CallSubtitles.Line[] marleyHeroSubtitles =
    {
        new CallSubtitles.Line(0f, 4f, "<b>Marley:</b> I saw everything from my window. What a brave boy!"),
    };
    public CallSubtitles.Line[] kevinPresentSubtitles =
    {
        new CallSubtitles.Line(0f, 4.2f, "<b>Kevin:</b> No... not that one. That's my present for Mom and Dad."),
    };

    // ---------- Poppetjes uit blokken (zoals de auto's van BuildCar) ----------

    class Figure
    {
        public Transform root, body, legL, legR, armL, armR;
        public bool moving, hug;
        public Transform look; // staat hij stil, dan draait hij hiernaartoe
        public float phase, speed;
        public Animator anim;   // echt model (Resources/HomeTogether/Characters): de animator loopt, de blokken zijn er niet
        public FigurePose pose;
    }

    static readonly Color Skin = new Color(0.93f, 0.76f, 0.63f);

    /// <summary>
    /// Eenvoudig mens uit blokken (zonder colliders): benen, jas, armen, hoofd met haar of een pet. Vooruit = +Z,
    /// de voeten staan op de plek van 'root'.
    /// </summary>
    /// <param name="model">Naam van een prefab in Resources/HomeTogether/Characters (Mama, Papa, Agent). Bestaat die,
    /// dan komt dat model (humanoid, met Idle/Walk/Run op 'Speed') in plaats van de blokken.</param>
    Figure BuildPerson(string name, float height, Color coat, Color legs, Color hair, bool cap, string model = null)
    {
        var root = new GameObject(name).transform;
        root.SetParent(transform, false);
        var f = new Figure { root = root };
        var prefab = string.IsNullOrEmpty(model) ? null : Resources.Load<GameObject>("HomeTogether/Characters/" + model);
        if (prefab != null)
        {
            var inst = Instantiate(prefab, root, false);
            inst.name = "Model";
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            f.anim = inst.GetComponent<Animator>();
            // Op maat: het hoofdbot (onderkant schedel) komt op ongeveer 0,9 x de lengte. Zonder skelet: de hoogte van het model.
            var headBone = f.anim != null && f.anim.isHuman ? f.anim.GetBoneTransform(HumanBodyBones.Head) : null;
            float headY = headBone != null ? headBone.position.y - root.position.y : Story.Bounds(inst).size.y * 0.9f;
            if (headY > 0.05f) inst.transform.localScale *= height * 0.9f / headY;
            f.body = root;
            f.pose = inst.AddComponent<FigurePose>();
            f.pose.facing = root;
            StartCoroutine(AnimateFigure(f));
            return f;
        }
        Transform Pivot(string n, Vector3 local, Transform parent)
        {
            var t = new GameObject(n).transform;
            t.SetParent(parent, false);
            t.localPosition = local;
            return t;
        }
        void Part(string n, PrimitiveType type, Transform parent, Vector3 local, Vector3 size, Color c)
        {
            var g = Story.Block(n, type, Vector3.zero, size, c, parent, false);
            g.transform.localPosition = local;
            g.transform.localRotation = Quaternion.identity;
        }
        var dark = new Color(0.08f, 0.08f, 0.09f);
        f.body = Pivot("Lijf", new Vector3(0f, 0.9f, 0f), root);
        Part("Jas", PrimitiveType.Cube, f.body, new Vector3(0f, 0.32f, 0f), new Vector3(0.4f, 0.64f, 0.24f), coat);
        Part("Hoofd", PrimitiveType.Sphere, f.body, new Vector3(0f, 0.78f, 0f), new Vector3(0.23f, 0.25f, 0.23f), Skin);
        for (int s = -1; s <= 1; s += 2)
            Part("Oog", PrimitiveType.Sphere, f.body, new Vector3(s * 0.045f, 0.8f, 0.1f), Vector3.one * 0.032f, dark);
        Part("Sjaal", PrimitiveType.Cube, f.body, new Vector3(0f, 0.645f, 0f), new Vector3(0.3f, 0.07f, 0.28f), Color.Lerp(coat, Color.white, 0.55f));
        if (cap)
        {
            Part("Pet", PrimitiveType.Cylinder, f.body, new Vector3(0f, 0.9f, 0f), new Vector3(0.26f, 0.035f, 0.26f), hair);
            Part("Klep", PrimitiveType.Cube, f.body, new Vector3(0f, 0.875f, 0.13f), new Vector3(0.2f, 0.02f, 0.12f), hair);
        }
        else Part("Haar", PrimitiveType.Sphere, f.body, new Vector3(0f, 0.82f, -0.03f), new Vector3(0.25f, 0.22f, 0.25f), hair);
        for (int s = -1; s <= 1; s += 2)
        {
            var arm = Pivot(s < 0 ? "Arm L" : "Arm R", new Vector3(s * 0.28f, 0.58f, 0f), f.body);
            Part("Mouw", PrimitiveType.Cube, arm, new Vector3(0f, -0.28f, 0f), new Vector3(0.11f, 0.6f, 0.12f), coat);
            Part("Hand", PrimitiveType.Sphere, arm, new Vector3(0f, -0.61f, 0f), Vector3.one * 0.1f, Skin);
            var leg = Pivot(s < 0 ? "Been L" : "Been R", new Vector3(s * 0.11f, 0.9f, 0f), root);
            Part("Broek", PrimitiveType.Cube, leg, new Vector3(0f, -0.43f, 0f), new Vector3(0.16f, 0.86f, 0.18f), legs);
            Part("Schoen", PrimitiveType.Cube, leg, new Vector3(0f, -0.86f, 0.05f), new Vector3(0.16f, 0.08f, 0.28f), dark);
            if (s < 0) { f.armL = arm; f.legL = leg; } else { f.armR = arm; f.legR = leg; }
        }
        root.localScale = Vector3.one * (height / 1.75f);
        foreach (var r in root.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        StartCoroutine(AnimateFigure(f));
        return f;
    }

    /// <summary>Benen en armen zwaaien tijdens het lopen; bij 'hug' gaan de armen naar voren. Stilstaand kijkt hij naar 'look'.</summary>
    IEnumerator AnimateFigure(Figure f)
    {
        static void Turn(Transform t, float degrees, float k)
        {
            if (t != null) t.localRotation = Quaternion.Slerp(t.localRotation, Quaternion.Euler(degrees, 0f, 0f), k);
        }
        while (f.root != null)
        {
            float dt = Time.deltaTime, k = Mathf.Clamp01(dt * 10f);
            if (f.anim != null)
            {
                // Echt model: de animator mengt Idle / Walk / Run op de loopsnelheid; de open armen doet FigurePose.
                if (f.anim.isActiveAndEnabled) f.anim.SetFloat("Speed", f.moving ? f.speed : 0f, 0.12f, dt);
                if (f.pose != null) f.pose.hug = f.hug;
                if (!f.moving && f.look != null)
                {
                    Vector3 to = Story.Flat(f.look.position - f.root.position);
                    if (to.sqrMagnitude > 0.01f) f.root.rotation = Quaternion.Slerp(f.root.rotation, Quaternion.LookRotation(to), Mathf.Clamp01(dt * 5f));
                }
                yield return null;
                continue;
            }
            if (f.moving) f.phase += dt * 9f;
            float swing = f.moving ? Mathf.Sin(f.phase) * 32f : 0f;
            Turn(f.legL, swing, k);
            Turn(f.legR, -swing, k);
            Turn(f.armL, f.hug ? -55f : -swing * 0.8f, k); // armen open naar Kevin toe
            Turn(f.armR, f.hug ? -55f : swing * 0.8f, k);
            Turn(f.body, f.moving ? 7f : f.hug ? 9f : 0f, k);
            if (!f.moving && f.look != null)
            {
                Vector3 d = Story.Flat(f.look.position - f.root.position);
                if (d.sqrMagnitude > 0.01f) f.root.rotation = Quaternion.Slerp(f.root.rotation, Quaternion.LookRotation(d), Mathf.Clamp01(dt * 5f));
            }
            yield return null;
        }
    }

    /// <summary>
    /// Laat een poppetje naar een plek lopen. Met 'pathfind' om muren en meubels heen (binnen); zonder route blijft hij
    /// staan (nooit door muren) en krijgt 'done' false. Zonder 'pathfind' rechtdoor (buiten, of door de open deur).
    /// Buiten volgt hij de grond (sneeuw, stoep).
    /// </summary>
    IEnumerator FigureGo(Figure f, Vector3 target, float speed, bool pathfind, bool outdoors, Action<bool> done = null)
    {
        var who = f.root;
        if (who == null) { done?.Invoke(false); yield break; }
        List<Vector3> path = null;
        if (pathfind)
        {
            foreach (float r in new[] { 0.25f, 0.15f, 0.08f })
                if ((path = Story.FindPath(who, who.position, target, r)) != null) break;
            if (path == null)
            {
                Debug.Log($"[Home Together] {who.name}: geen route naar {target}, blijft staan.");
                done?.Invoke(false);
                yield break;
            }
        }
        else path = new List<Vector3> { target };
        f.speed = speed;
        f.moving = true;
        foreach (var point in path)
        {
            while (who != null)
            {
                var p = new Vector3(point.x, who.position.y, point.z);
                Vector3 d = p - who.position;
                if (d.sqrMagnitude <= 0.0025f) break;
                who.rotation = Quaternion.Slerp(who.rotation, Quaternion.LookRotation(d), Mathf.Clamp01(Time.deltaTime * 8f));
                Vector3 next = Vector3.MoveTowards(who.position, p, speed * Time.deltaTime);
                if (outdoors) next.y = Mathf.MoveTowards(next.y, GroundY(next, next.y), 2f * Time.deltaTime);
                who.position = next;
                yield return null;
            }
        }
        f.moving = false;
        done?.Invoke(who != null);
    }

    /// <summary>Hoogte van de grond buiten op deze plek (sneeuw, stoep); zonder treffer 'fallback'.</summary>
    float GroundY(Vector3 p, float fallback)
    {
        if (!Physics.Raycast(new Vector3(p.x, P.floorY + 2f, p.z), Vector3.down, out var hit, 6f, ~0, QueryTriggerInteraction.Ignore)) return fallback;
        var t = hit.collider.transform;
        if ((originT != null && t.IsChildOf(originT)) || (rob != null && t.IsChildOf(rob.transform)) || (dog != null && t.IsChildOf(dog.transform))) return fallback;
        return hit.point.y;
    }

    /// <summary>Hoogte van de grond waar Kevin nu op staat.</summary>
    float KevinGroundY => originT != null ? originT.position.y : P.floorY;

    /// <summary>
    /// Staat Kevin in zijn eigen huis? Na de kast altijd (binnen de grenzen van het huis); na het raam alleen als hij
    /// terug naar binnen liep (dan zit er een plafond boven hem).
    /// </summary>
    bool KevinInside()
    {
        if (head == null) return true;
        Vector3 h = head.position;
        if (!houseBounds.Contains(new Vector3(h.x, houseBounds.center.y, h.z))) return false;
        if (!escaped) return true;
        foreach (var hit in Physics.RaycastAll(h, Vector3.up, 6f, ~0, QueryTriggerInteraction.Ignore))
            if (!(originT != null && hit.collider.transform.IsChildOf(originT)) && !hit.collider.transform.IsChildOf(transform)) return true;
        return false;
    }

    /// <summary>Een stem met ondertitel op een plek. Zonder opname loopt alleen de ondertitel (op de klok).</summary>
    IEnumerator Speak(string sound, Vector3 at, CallSubtitles.Line[] lines, float volume = 0.9f)
    {
        var voice = StorySounds.Play(sound, at, volume);
        if (voice != null) { voice.minDistance = 3f; voice.maxDistance = 30f; voice.spatialBlend = 0.7f; }
        CallSubtitles.Play(voice, lines);
        float len = 0f;
        if (voice != null && voice.clip != null) len = voice.clip.length;
        else if (lines != null) foreach (var l in lines) if (l != null) len = Mathf.Max(len, l.end);
        yield return new WaitForSeconds(len + 0.5f);
    }

    // ---------- Na elk einde: wat erbij komt ----------

    /// <summary>
    /// De extra scènes na EndingHero / EndingEscaped / EndingPresents en voor het eindscherm. Het kast-einde met het
    /// pakje heeft zijn eigen route in Step10_Ending (AfterTheftInCloset en dan ParentsComeHome).
    /// </summary>
    IEnumerator EndingExtras()
    {
        Debug.Log($"[Home Together] Extra eindscènes voor '{ending}' (Kevin is {(KevinInside() ? "binnen" : "buiten")}).");
        if (ending == "held")
        {
            StartCoroutine(BurglarCaught());
            // Stond Kevin bij Marley: zij zei "I'm almost there" en doet nu ook echt open.
            if (escaped) yield return MarleyStepsOut(marleyHeroSubtitles, "marleyhero", true);
            else yield return new WaitForSeconds(2f);
        }
        yield return ParentsComeHome();
    }

    // ---------- De ouders komen thuis ----------

    /// <summary>
    /// De auto van mama en papa rijdt de straat in en stopt (achter de politieauto als die er staat), twee portieren,
    /// rennende stappen. Is Kevin binnen, dan komen ze door de achterdeur en om de meubels heen naar hem toe; is hij
    /// buiten, dan rennen ze van de auto naar hem. Ze omhelzen hem, zeggen hun zinnen, en de kerstboom gaat aan.
    /// </summary>
    IEnumerator ParentsComeHome()
    {
        bool inside = KevinInside();
        var cop = transform.Find("Politieauto");
        Vector3 roadDir = P.right;
        if (cop != null && Story.FlatDist(cop.position, P.street) > 1f) roadDir = Story.FlatDir(P.street, cop.position, P.right);
        else if (!inside) roadDir = VisibleRoadDir();
        Vector3 stop = cop != null ? Floor(cop.position, 0f) + roadDir * 7.5f
                                   : Floor(P.street + roadDir * (inside ? 0f : VisibleStopDistance(roadDir)), 0f);
        Vector3 from = stop + roadDir * 40f;
        float lift = cop != null ? Mathf.Max(0f, cop.position.y - P.floorY) : inside ? 0f : LiftToSeeOverHedges(from, stop, 1.0f);

        // De auto: een warme rode gezinsauto met echte koplampen die over de straat (en door de ramen) vegen.
        var car = BuildCar("Auto ouders", false, false, out _, out _).transform;
        var bodywork = car.Find("Carrosserie");
        if (bodywork != null) Story.Paint(bodywork.gameObject, new Color(0.5f, 0.09f, 0.08f));
        var cabin = Story.Block("Cabine", PrimitiveType.Cube, Vector3.zero, new Vector3(1.8f, 0.6f, 2.3f), new Color(0.12f, 0.14f, 0.18f), car, false);
        cabin.transform.localPosition = new Vector3(0f, 1.65f, -0.2f);
        cabin.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Vector3 drive = -roadDir;
        car.SetPositionAndRotation(Floor(from, lift), Quaternion.LookRotation(drive));
        var beams = Story.MakeLight("Koplampen ouders", car.position, LightType.Spot, new Color(1f, 0.95f, 0.8f), 22f, 35f, car);
        beams.spotAngle = 70f;
        beams.transform.localPosition = new Vector3(0f, 0.9f, 2.4f);
        beams.transform.localRotation = Quaternion.Euler(4f, 0f, 0f);
        var engine = StorySounds.Play("engine", from, 0.3f, true);
        Debug.Log($"[Home Together] De ouders komen thuis: auto stopt op {stop} ({lift:0.00} m verhoogd), Kevin is {(inside ? "binnen" : "buiten")}.");
        const float driveSeconds = 6f;
        for (float t = 0f; t < driveSeconds; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / driveSeconds);
            Vector3 at = Vector3.Lerp(from, stop, k);
            car.position = Floor(at, lift);
            if (engine != null) { engine.transform.position = at; engine.volume = Mathf.Lerp(0.3f, 0.8f, k); }
            yield return null;
        }
        car.position = Floor(stop, lift);
        StorySounds.Stop(engine);
        yield return new WaitForSeconds(0.5f);
        StorySounds.Play("slam", stop + Vector3.up, 0.7f, false, null, 0.9f);
        yield return new WaitForSeconds(0.35f);
        StorySounds.Play("slam", stop + Vector3.up, 0.7f, false, null, 0.8f);

        var mum = BuildPerson("Mama", 1.68f, new Color(0.62f, 0.12f, 0.16f), new Color(0.16f, 0.17f, 0.24f), new Color(0.36f, 0.2f, 0.1f), false, "Mama");
        var dad = BuildPerson("Papa", 1.82f, new Color(0.14f, 0.28f, 0.22f), new Color(0.2f, 0.2f, 0.22f), new Color(0.18f, 0.13f, 0.09f), false, "Papa");
        Vector3 across = Vector3.Cross(Vector3.up, doorOut);
        if (inside)
        {
            // Je hoort ze rond het huis rennen; pas bij de achterdeur zie je ze.
            mum.root.gameObject.SetActive(false);
            dad.root.gameObject.SetActive(false);
            yield return Footsteps("snowstep", stop, Floor(doorOutside, 0f), 8, 0.28f, 1f);
            OpenBackDoor(250f);
            mum.root.gameObject.SetActive(true);
            dad.root.gameObject.SetActive(true);
            mum.root.position = Floor(doorOutside + doorOut * 0.4f, 0f);
            dad.root.position = Floor(doorOutside + doorOut * 1.5f + across * 0.2f, 0f);
        }
        else
        {
            Vector3 toKevin = Story.FlatDir(stop, head.position, P.forward);
            float y = GroundY(stop + toKevin * 1.5f, KevinGroundY);
            Vector3 start = stop + toKevin * 1.5f;
            mum.root.position = new Vector3(start.x, y, start.z) - roadDir * 0.7f;
            dad.root.position = new Vector3(start.x, y, start.z) + roadDir * 0.7f;
            StartCoroutine(Footsteps("snowstep", stop, Floor(head.position, 0f), 10, 0.26f, 1f));
        }
        Story.Face(mum.root, head.position);
        Story.Face(dad.root, head.position);
        // "KEVIN!" (de opname 'mum' die er al was) zodra ze er zijn.
        StorySounds.Play("mum", mum.root.position + Vector3.up * 1.5f, 0.9f);

        int arrived = 0;
        StartCoroutine(RunThen(ParentRunsToKevin(mum, 0f, -0.45f, inside), () => arrived++));
        StartCoroutine(RunThen(ParentRunsToKevin(dad, 0.6f, 0.45f, inside), () => arrived++));
        yield return WaitFor(() => arrived >= 2, 25f);

        // Warm licht bij de omhelzing: ook in een donker huis of buiten in de sneeuw zie je ze.
        Vector3 mid = Vector3.Lerp(mum.root.position, dad.root.position, 0.5f);
        // Het licht hangt aan Kevins kant van hen: het valt op hun gezichten, niet op hun rug.
        Vector3 lightAt = mid + Story.FlatDir(mid, head.position, P.forward) * Mathf.Min(0.7f, Story.FlatDist(mid, head.position) * 0.5f);
        var warm = Story.MakeLight("Warm licht thuis", lightAt + Vector3.up * 1.8f, LightType.Point, new Color(1f, 0.78f, 0.5f), 0f, 5f, transform);
        for (float t = 0f; t < 1f; t += Time.deltaTime) { warm.intensity = Mathf.Lerp(0f, 3.5f, t); yield return null; }
        if (ending == "held" && inside) StartCoroutine(DogComesToKevin());

        var lines = ending == "held" ? parentsHeroSubtitles : ending == "weg" ? parentsEscapedSubtitles : parentsPresentsSubtitles;
        yield return Speak("parents_" + ending, mid + Vector3.up * 1.6f, lines);

        // Thuis: de kerstboom gaat (weer) aan. Het eindscherm dooft daarna alles rustig.
        foreach (var l in treeLights) if (l != null) l.enabled = true;
        yield return new WaitForSeconds(1.5f);
    }

    /// <summary>
    /// Eén ouder rent naar Kevin en omhelst hem. Liep Kevin intussen weg, dan loopt de ouder nog één keer mee.
    /// Binnen: eerst recht door de open achterdeur, dan om de meubels heen; zonder route blijft hij bij de deur staan.
    /// </summary>
    IEnumerator ParentRunsToKevin(Figure f, float delay, float sideOffset, bool inside)
    {
        if (delay > 0f) yield return new WaitForSeconds(delay);
        if (inside) yield return FigureGo(f, Floor(doorInside, 0f), 2.6f, false, false);
        for (int attempt = 0; attempt < 2; attempt++)
        {
            Vector3 toward = Story.FlatDir(head.position, f.root.position, P.forward);
            // Niet te dicht: in de bril is iemand op minder dan een meter onprettig (en de armen komen nog naar voren).
            Vector3 spot = head.position + toward * 1.25f + Vector3.Cross(Vector3.up, toward) * sideOffset;
            spot.y = inside ? P.floorY : KevinGroundY;
            float dist = Story.FlatDist(f.root.position, spot);
            bool ok = true;
            if (inside) yield return FigureGo(f, spot, 2.4f, true, false, r => ok = r);
            else yield return FigureGo(f, spot, Mathf.Max(3.2f, dist / 8f), false, true);
            if (!ok || Story.FlatDist(f.root.position, head.position) < 1.9f) break;
        }
        // Kwam hij te dicht uit (het padzoeken koos de dichtstbijzijnde vrije plek), dan zet hij een stap terug.
        if (Story.FlatDist(f.root.position, head.position) < 1f)
        {
            Vector3 away = Story.FlatDir(head.position, f.root.position, -f.root.forward);
            Vector3 back = head.position + away * 1.15f;
            yield return FigureGo(f, new Vector3(back.x, f.root.position.y, back.z), 1f, false, false);
        }
        f.look = head;
        f.hug = Story.FlatDist(f.root.position, head.position) < 2.5f;
        Debug.Log($"[Home Together] {f.root.name} staat op {Story.FlatDist(f.root.position, head.position):0.0} m van Kevin{(f.hug ? " (armen open)" : "")}.");
    }

    /// <summary>Held, Kevin is binnen: de hond komt naar hem toe en blaft twee keer blij.</summary>
    IEnumerator DogComesToKevin()
    {
        if (dog == null || !dog.activeInHierarchy || !dogInside) yield break;
        Vector3 toward = Story.FlatDir(head.position, dog.transform.position, P.forward);
        Vector3 spot = Floor(head.position + toward * 0.9f - Vector3.Cross(Vector3.up, toward) * 0.8f, 0f);
        yield return Story.Walk(dog.transform, spot, 2.5f, dogAnim, 0.2f, 4f); // geen goede route = hij blijft liggen
        if (dog == null) yield break;
        Story.Face(dog.transform, head.position);
        for (int i = 0; i < 2; i++) { StorySounds.Play("bark", dog.transform.position + Vector3.up * 0.4f, 0.7f, false, null, 1.15f); yield return new WaitForSeconds(0.5f); }
    }

    // ---------- Held: agent, inbreker in de politieauto ----------

    Figure officerFigure;

    /// <summary>
    /// Loopt mee met OfficerComes (dat de stappen en de stem speelt): nu zie je de agent ook, met een zaklamp.
    /// Binnen komt hij door de achterdeur en om de meubels heen; buiten komt hij uit het donker naar Kevin toe.
    /// 'near' is de plek waar zijn stem klinkt, 'seconds' hoe lang de stappen duren.
    /// </summary>
    IEnumerator OfficerWalksUp(Vector3 near, float seconds)
    {
        if (officerFigure != null) yield break;
        bool inside = KevinInside();
        var navy = new Color(0.07f, 0.1f, 0.22f);
        var f = officerFigure = BuildPerson("Agent", 1.85f, navy, new Color(0.05f, 0.06f, 0.12f), navy, true, "Agent");
        // Zaklamp in zijn rechterhand: schijnt voor hem uit over de vloer of de sneeuw.
        var torch = Story.MakeLight("Zaklamp agent", f.root.position, LightType.Spot, new Color(1f, 0.97f, 0.88f), 5f, 9f, f.body);
        torch.spotAngle = 45f;
        torch.transform.localPosition = new Vector3(0.3f, f.anim != null ? 1.05f : 0.15f, 0.25f); // bij een model is 'body' de voeten
        torch.transform.localRotation = Quaternion.Euler(28f, 0f, 0f);
        seconds = Mathf.Max(1.5f, seconds);
        if (inside)
        {
            OpenBackDoor(250f);
            f.root.position = Floor(doorOutside + doorOut * 0.3f, 0f);
            Story.Face(f.root, doorInside);
            float speed = Mathf.Clamp((Story.FlatDist(doorOutside, doorInside) + Story.FlatDist(doorInside, near)) / seconds, 1.4f, 3f);
            yield return FigureGo(f, Floor(doorInside, 0f), speed, false, false);
            yield return FigureGo(f, Floor(near, 0f), speed, true, false);
        }
        else
        {
            // Hij komt van de politieauto (of van de straat); van ver weg start hij een stuk dichterbij in het donker.
            var cop = transform.Find("Politieauto");
            Vector3 origin = cop != null ? cop.position : P.street;
            Vector3 dir = Story.FlatDir(near, origin, P.forward);
            float dist = Mathf.Min(Story.FlatDist(near, origin), seconds * 2.8f);
            Vector3 start = near + dir * dist;
            float y = KevinGroundY;
            f.root.position = new Vector3(start.x, GroundY(start, y), start.z);
            Story.Face(f.root, near);
            yield return FigureGo(f, new Vector3(near.x, y, near.z), Mathf.Max(1.4f, dist / seconds), false, true);
        }
        f.look = head;
    }

    /// <summary>
    /// Held: een tweede agent brengt de inbreker terug naar de politieauto en zet hem erin (portier dicht).
    /// Je ziet het vanaf de straat of door het raam, in het licht van de zwaailampen.
    /// </summary>
    IEnumerator BurglarCaught()
    {
        var cop = transform.Find("Politieauto");
        if (cop == null || rob == null) yield break;
        Vector3 carPos = cop.position;
        float sideSign = Vector3.Dot(Story.Flat(head.position - carPos), cop.right) >= 0f ? 1f : -1f; // Kevins kant van de auto
        Vector3 at = carPos + cop.right * sideSign * 1.7f;
        Vector3 start = at + cop.forward * 9f + cop.right * sideSign * 1.5f;
        if (robTorch != null) robTorch.enabled = false;
        rob.SetActive(true);
        rob.transform.position = start;
        Story.Face(rob.transform, at);
        var navy = new Color(0.07f, 0.1f, 0.22f);
        var officer = BuildPerson("Agent bij de auto", 1.8f, navy, new Color(0.05f, 0.06f, 0.12f), navy, true, "Agent");
        Vector3 back = Story.FlatDir(at, start, cop.forward);
        officer.root.position = start + back * 0.9f;
        Story.Face(officer.root, at);
        var spot = Story.MakeLight("Licht op de inbreker", carPos + Vector3.up * 2.2f, LightType.Spot, Color.white, 14f, 14f, transform);
        spot.spotAngle = 60f;
        Debug.Log("[Home Together] Einde held: de inbreker wordt naar de politieauto gebracht.");
        StartCoroutine(FigureGo(officer, at + back * 0.9f, 1.1f, false, false));
        for (float t = 0f; t < 12f && rob != null && Story.FlatDist(rob.transform.position, at) > 0.1f; t += Time.deltaTime)
        {
            // Zelf sturen (geen Story.Walk): rechtdoor, zonder padzoeken, en altijd klaar binnen de tijd.
            if (robAnim != null) { robAnim.speed = 1f; robAnim.applyRootMotion = false; }
            Vector3 p = new Vector3(at.x, rob.transform.position.y, at.z);
            Story.Face(rob.transform, p);
            rob.transform.position = Vector3.MoveTowards(rob.transform.position, p, 1.1f * Time.deltaTime);
            spot.transform.rotation = Quaternion.LookRotation(rob.transform.position + Vector3.up - spot.transform.position);
            yield return null;
        }
        if (robAnim != null) robAnim.speed = 0f;
        if (rob != null) Story.Face(rob.transform, carPos);
        officer.look = rob != null ? rob.transform : null;
        yield return new WaitForSeconds(1.5f);
        StorySounds.Play("slam", carPos + Vector3.up, 0.7f, false, null, 0.85f); // portier: hij zit in de auto
        if (rob != null) rob.SetActive(false);
        officer.look = head;
        if (spot != null) Destroy(spot.gameObject);
    }

    // ---------- Marley in haar deuropening ----------

    Figure marleyFigure;

    /// <summary>
    /// Marley komt in haar deuropening staan en praat tegen Kevin. 'openDoor': de deur gaat hier nog open (warm licht,
    /// deurblad weg); bij het einde "weg" deed EndingEscaped dat al.
    /// </summary>
    IEnumerator MarleyStepsOut(CallSubtitles.Line[] lines, string sound, bool openDoor)
    {
        if (marleyFigure != null) yield break;
        Vector3 door = MarleyDoorPos;
        // Naar buiten = naar Kevin toe als hij voor de deur staat, anders de kant van zijn huis.
        Vector3 outDir = Story.FlatDist(door, head.position) < 6f ? Story.FlatDir(door, head.position, MarleyDoorOut) : MarleyDoorOut;
        if (openDoor)
        {
            var warm = Story.MakeLight("Marleys deur open", door + Vector3.up * 1.6f + outDir * 0.8f, LightType.Point, new Color(1f, 0.75f, 0.45f), 0f, 10f, transform);
            StorySounds.Play("creak", door + Vector3.up, 0.6f, false, null, 0.9f);
            for (float t = 0f; t < 1.5f; t += Time.deltaTime) { warm.intensity = Mathf.Lerp(0f, 7f, t / 1.5f); yield return null; }
            if (marleyDoor != null) Story.SetActive(marleyDoor, false);
        }
        var f = marleyFigure = BuildPerson("Marley", 1.6f, new Color(0.45f, 0.3f, 0.5f), new Color(0.25f, 0.2f, 0.22f), new Color(0.82f, 0.82f, 0.85f), false);
        float y = GroundY(door + outDir * 0.7f, KevinGroundY);
        Vector3 start = door - outDir * 0.5f;
        f.root.position = new Vector3(start.x, y, start.z);
        Story.Face(f.root, door + outDir);
        Vector3 stand = door + outDir * 0.35f;
        yield return FigureGo(f, new Vector3(stand.x, y, stand.z), 0.8f, false, false);
        f.look = head;
        yield return Speak(sound, f.root.position + Vector3.up * 1.5f, lines, 1f);
    }

    // ---------- Cadeau in de kast: het pakje van Kevin ----------

    Vector3 stolenSpot;
    bool stolenSpotKnown;

    /// <summary>Voor de inbreker het pakje pakt: onthoud waar het lag, en Kevin zegt iets zodra het weg is.</summary>
    void BeforeTheftInCloset()
    {
        PresentStandSpot(out var present, out var grabAt);
        if (present == null) return;
        stolenSpot = Floor(grabAt, 0f);
        stolenSpotKnown = true;
        StartCoroutine(KevinSeesTheft(present));
    }

    /// <summary>Het pakje hangt aan de inbreker: Kevin (in de kast) zegt zacht dat het zijn cadeau voor mama en papa was.</summary>
    IEnumerator KevinSeesTheft(GameObject present)
    {
        yield return WaitFor(() => present == null || rob == null || present.transform.IsChildOf(rob.transform), 60f);
        yield return new WaitForSeconds(0.8f);
        var voice = StorySounds.Play("kevin_present", head.position - head.up * 0.1f, 1f, false, head);
        if (voice != null) voice.spatialBlend = 0.3f; // Kevins eigen stem: in je hoofd (zoals de tips)
        CallSubtitles.Play(voice, kevinPresentSubtitles);
    }

    /// <summary>
    /// Na RobTakesPresentWhileHidden (de inbreker is buiten, de achterdeur is dicht): het busje rijdt weg, de kast
    /// zwaait open, de boom gaat aan met het deuntje en een warm licht valt op de lege plek. Daar ligt alleen nog de
    /// strik, met natte voetstappen naar de achterdeur. Het verhaal wacht (met tijdslimiet) tot Kevin er staat.
    /// </summary>
    IEnumerator AfterTheftInCloset()
    {
        // Buiten: portier, motor, het busje rijdt weg.
        StorySounds.Play("slam", P.street + Vector3.up, 0.6f, false, null, 0.7f);
        yield return new WaitForSeconds(0.6f);
        var engine = StorySounds.Play("engine", P.street, 0.8f, true);
        for (float t = 0f; t < 5f; t += Time.deltaTime)
        {
            if (engine != null) { engine.transform.position = Vector3.Lerp(P.street, P.street + P.right * 35f, t / 5f); engine.volume = 0.8f * (1f - t / 5f); }
            yield return null;
        }
        StorySounds.Stop(engine);
        yield return new WaitForSeconds(1f);

        // Het gevaar is voorbij: de kast gaat helemaal open, Kevin mag eruit (en zijn zaklamp mag weer aan).
        StorySounds.Play("creak", P.closet, 0.7f, false, null, 1.2f);
        StartCoroutine(MoveClosetDoors(1f, 1.5f));
        beamForcedOff = false;
        yield return new WaitForSeconds(1.5f);

        // De boom gaat aan en lokt hem naar de woonkamer.
        foreach (var l in treeLights) if (l != null) l.enabled = true;
        var tune = StorySounds.Play("jingle", P.tree, 0.45f, true);
        if (!stolenSpotKnown)
        {
            yield return new WaitForSeconds(4f);
            StorySounds.Stop(tune);
            yield break;
        }
        var spot = Story.MakeLight("Licht op de lege plek", Floor(stolenSpot, 2.2f), LightType.Spot, new Color(1f, 0.85f, 0.6f), 6f, 4f, transform);
        spot.spotAngle = 40f;
        spot.transform.rotation = Quaternion.LookRotation(Vector3.down);
        // Alleen de strik bleef liggen.
        var red = new Color(0.75f, 0.08f, 0.1f);
        var bow = Story.Block("Strik", PrimitiveType.Cube, Floor(stolenSpot, 0.012f), new Vector3(0.05f, 0.02f, 0.05f), red, transform, false);
        for (int s = -1; s <= 1; s += 2)
        {
            var loop = Story.Block("Lus", PrimitiveType.Cube, Vector3.zero, new Vector3(0.11f, 0.012f, 0.05f), red, bow.transform, false);
            loop.transform.localScale = new Vector3(2.2f, 0.6f, 1f);
            loop.transform.localPosition = new Vector3(s * 1.5f, 0f, 0f);
            loop.transform.localRotation = Quaternion.Euler(0f, s * 20f, 0f);
            var tail = Story.Block("Lint", PrimitiveType.Cube, Vector3.zero, Vector3.one, red, bow.transform, false);
            tail.transform.localScale = new Vector3(0.7f, 0.4f, 3f);
            tail.transform.localPosition = new Vector3(s * 0.7f, -0.2f, -1.8f);
            tail.transform.localRotation = Quaternion.Euler(0f, s * 25f, 0f);
        }
        WetFootprints(stolenSpot, Floor(doorInside, 0f));
        Debug.Log($"[Home Together] Einde cadeau (kast): lege plek op {stolenSpot}, wacht tot Kevin er staat.");
        yield return WaitFor(() => Near(stolenSpot, 1.8f) && Looking(stolenSpot, 35f), emptySpotTimeout);
        yield return new WaitForSeconds(2.5f);
        if (tune != null) tune.volume = 0.25f;
        StartCoroutine(StopSoundAfter(tune, 20f)); // EndCredits speelt zijn eigen deuntje
    }

    IEnumerator StopSoundAfter(AudioSource s, float seconds)
    {
        yield return new WaitForSeconds(seconds);
        StorySounds.Stop(s);
    }

    /// <summary>Natte sneeuwvoetstappen op de vloer, van de lege plek tot aan de achterdeur (om de meubels heen).</summary>
    void WetFootprints(Vector3 from, Vector3 to)
    {
        List<Vector3> path = null;
        foreach (float r in new[] { 0.25f, 0.15f, 0.08f })
            if ((path = Story.FindPath(transform, from, to, r)) != null) break;
        if (path == null) path = new List<Vector3> { to };
        var color = new Color(0.82f, 0.88f, 0.96f);
        var parent = new GameObject("Natte voetstappen").transform;
        parent.SetParent(transform, false);
        Vector3 at = from;
        float carry = 0.5f; // de eerste stap ligt een halve meter van het pakje
        bool left = false;
        int count = 0;
        foreach (var point in path)
        {
            Vector3 seg = Story.Flat(point - at);
            float len = seg.magnitude;
            if (len < 0.01f) continue;
            Vector3 dir = seg / len, side = Vector3.Cross(Vector3.up, dir);
            float d = carry;
            for (; d <= len && count < 60; d += 0.45f, count++)
            {
                left = !left;
                var print = Story.Block("Voetstap", PrimitiveType.Cube, Floor(at + dir * d + side * (left ? -0.1f : 0.1f), 0.004f),
                    new Vector3(0.11f, 0.006f, 0.27f), color, parent, false);
                print.transform.rotation = Quaternion.LookRotation(dir);
                print.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            carry = d - len; // de rest van de pas gaat mee naar het volgende stuk
            at = point;
        }
    }

    // ---------- Testen: meteen naar een einde ----------

    /// <summary>
    /// Test: stopt het verhaal en speelt meteen een einde ("held", "weg" of "cadeau"), met Kevin waar hij nu staat.
    /// inCloset = het kast-einde met het pakje (alleen met "cadeau"): Kevin gaat dan de kast in.
    /// </summary>
    public void TestJumpToEnding(string end, bool inCloset = false)
    {
        if (P == null || head == null) return;
        Debug.Log($"[Home Together] TEST: meteen naar einde '{end}'{(inCloset ? " (in de kast)" : "")}.");
        StopAllCoroutines();
        CallSubtitles.Stop();
        StopRinging();
        activeVote = null;
        robWalk = null;
        doorPassThrough = null;
        if (hiding) EndHiding();
        inCloset &= end == "cadeau";
        hidden = inCloset;
        escaped = true; // zo kijkt KevinInside ook of er een plafond boven hem zit
        escaped = end == "weg" || (end == "held" && !KevinInside());
        if (rob != null)
        {
            rob.SetActive(end != "weg");
            rob.transform.position = Floor(doorInside, 0f);
        }
        if (escaped) CallForHelp();
        if (inCloset)
        {
            if (closet != null)
                foreach (var c in closet.GetComponentsInChildren<Collider>()) if (!c.isTrigger) c.enabled = false;
            SetClosetDoors(closetPeekGap);
            BeginHiding();
        }
        StartCoroutine(TipWatcher());
        StartCoroutine(Step10_Ending(end == "held"));
    }

#if ENABLE_INPUT_SYSTEM
    /// <summary>Testtoetsen (alleen Editor / testbesturing): 7 = held, 8 = weg, 9 = cadeau, 0 = cadeau in de kast.</summary>
    void TestEndingKeys(Keyboard kb)
    {
        if (kb.digit7Key.wasPressedThisFrame) TestJumpToEnding("held");
        else if (kb.digit8Key.wasPressedThisFrame) TestJumpToEnding("weg");
        else if (kb.digit9Key.wasPressedThisFrame) TestJumpToEnding("cadeau");
        else if (kb.digit0Key.wasPressedThisFrame) TestJumpToEnding("cadeau", true);
    }
#endif
}

/// <summary>
/// Open armen voor de modellen van de ouders: na de animatie (LateUpdate) draaien de bovenarmen naar voren en iets
/// opzij, de onderarmen iets naar binnen. Werkt op elk humanoid skelet, want het rekent met de richting van de botten.
/// </summary>
public class FigurePose : MonoBehaviour
{
    public bool hug;
    public Transform facing;
    float weight;
    Animator anim;

    void Awake() => anim = GetComponent<Animator>();

    void LateUpdate()
    {
        weight = Mathf.MoveTowards(weight, hug ? 1f : 0f, Time.deltaTime * 2.5f);
        if (weight <= 0.001f || anim == null || !anim.isHuman) return;
        Transform t = facing != null ? facing : transform;
        for (int side = -1; side <= 1; side += 2)
        {
            var upper = anim.GetBoneTransform(side < 0 ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
            var lower = anim.GetBoneTransform(side < 0 ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
            var hand = anim.GetBoneTransform(side < 0 ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            if (upper == null || lower == null || hand == null) continue;
            // Open armen: schuin opzij en iets omlaag, de onderarmen naar voren (niet recht vooruit als een slaapwandelaar).
            Aim(upper, lower.position - upper.position, t.forward * 0.5f + t.right * side * 0.8f - t.up * 0.45f, weight);
            Aim(lower, hand.position - lower.position, t.forward * 0.8f + t.right * side * 0.45f - t.up * 0.05f, weight * 0.8f);
        }
    }

    static void Aim(Transform bone, Vector3 now, Vector3 want, float w)
    {
        if (now.sqrMagnitude < 1e-6f) return;
        bone.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(now, want.normalized), w) * bone.rotation;
    }
}
