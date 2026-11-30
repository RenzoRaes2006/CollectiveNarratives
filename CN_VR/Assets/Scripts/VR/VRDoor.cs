using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Deur die je in VR bij de klink vastpakt (grip) en open/dicht trekt of duwt.
/// Het pivot van dit object moet op het scharnier liggen; de deur draait rond de lokale Y-as
/// van de parent. Geen physics nodig: de hoek volgt gewoon je hand.
/// </summary>
public class VRDoor : MonoBehaviour
{
    [Tooltip("Maximale openingshoek in graden, naar beide kanten.")]
    [SerializeField, Range(10f, 180f)] private float maxOpenAngle = 100f;

    [Tooltip("De klinken waaraan je de deur vastpakt (elk met een XRSimpleInteractable).")]
    [SerializeField] private List<XRSimpleInteractable> handles = new List<XRSimpleInteractable>();

    private XRSimpleInteractable activeHandle;
    private IXRSelectInteractor grabbingInteractor;
    private float closedYaw;
    private float yawAtGrab;
    private float handAngleAtGrab;
    private float currentOffset;
    private bool subscribed;
    private bool locked;
    private bool swinging;
    private float swingTarget;
    private float swingSpeed = 90f;
    private float minAngle, maxAngle;
    private bool limitsReady;
    private float lastLockedSound = -10f;

    /// <summary>
    /// Speelt het geluid van een deur op slot (klink rammelt). De game loop vult dit in met zijn eigen geluid;
    /// zonder invulling gebeurt er niets.
    /// </summary>
    public static System.Action<VRDoor, Vector3> PlayLockedSound;

    /// <summary>Op slot: de deur beweegt niet. Pak je de klink toch, dan hoor je het slot (gebruikt door de game loop).</summary>
    public bool Locked
    {
        get => locked;
        set
        {
            locked = value;
            if (value)
            {
                grabbingInteractor = null;
                activeHandle = null;
            }
        }
    }

    /// <summary>Iemand probeert de deur te openen terwijl hij op slot is: speel het slotgeluid (niet vaker dan elke halve seconde).</summary>
    public void TryOpenLocked()
    {
        if (Time.time - lastLockedSound < 0.5f) return;
        lastLockedSound = Time.time;
        Vector3 at = transform.position;
        foreach (var h in handles)
            if (h != null) { at = h.transform.position; break; }
        PlayLockedSound?.Invoke(this, at);
    }

    /// <summary>Hoe ver de deur naar de negatieve kant open kan (graden, negatief) zonder door muren of meubels te gaan.</summary>
    public float MinAngle => limitsReady ? minAngle : -maxOpenAngle;

    /// <summary>Hoe ver de deur naar de positieve kant open kan (graden) zonder door muren of meubels te gaan.</summary>
    public float MaxAngle => limitsReady ? maxAngle : maxOpenAngle;

    /// <summary>Heeft de deur een klink waaraan je hem in VR kunt openen?</summary>
    public bool HasHandles => handles.Exists(h => h != null);

    /// <summary>Is dit een van de klinken van deze deur?</summary>
    public bool IsHandle(XRBaseInteractable interactable) => interactable is XRSimpleInteractable s && handles.Contains(s);

    /// <summary>Huidige openingshoek in graden (0 = dicht).</summary>
    public float OpenAngle => currentOffset;

    /// <summary>Laat de deur vanzelf naar een hoek zwaaien (bv. de achterdeur die openvliegt).</summary>
    public void SwingTo(float angle, float degreesPerSecond = 90f)
    {
        swingTarget = Mathf.Clamp(angle, MinAngle, MaxAngle);
        swingSpeed = Mathf.Max(1f, degreesPerSecond);
        swinging = true;
    }

    private void Awake()
    {
        closedYaw = transform.localEulerAngles.y;
    }

    private void Start() => ComputeSwingLimits();

    /// <summary>
    /// Waar het midden van het deurblad in de wereld zou staan bij deze openingshoek.
    /// Werkt ook voor gespiegelde deuren (negatieve schaal), die in de wereld de andere kant op draaien.
    /// </summary>
    public Vector3 WorldCenterAt(float angle)
    {
        var box = GetComponent<BoxCollider>();
        Vector3 c = box != null ? box.center : Vector3.zero;
        Vector3 e = transform.localEulerAngles;
        Vector3 local = transform.localPosition + Quaternion.Euler(e.x, closedYaw + angle, e.z) * Vector3.Scale(transform.localScale, c);
        return transform.parent != null ? transform.parent.TransformPoint(local) : local;
    }

    /// <summary>
    /// Zoekt per kant hoe ver de deur kan draaien voor hij een muur of meubel raakt (bv. het kastje onder de lavabo),
    /// zodat het deurblad er niet door gaat. Wat de dichte deur al raakt (kozijn, muur ernaast) telt niet mee,
    /// net als triggers, de speler en losse voorwerpen met physics.
    /// </summary>
    public void ComputeSwingLimits()
    {
        minAngle = -maxOpenAngle;
        maxAngle = maxOpenAngle;
        limitsReady = true;
        var box = GetComponent<BoxCollider>();
        if (box == null) return;

        Quaternion startRot = transform.localRotation;
        Vector3 e = transform.localEulerAngles;
        Vector3 half = Vector3.Scale(box.size, transform.lossyScale) * 0.5f;
        half = new Vector3(Mathf.Abs(half.x), Mathf.Abs(half.y), Mathf.Abs(half.z));
        // Iets kleiner, zodat vloer, latei en een muur waar de open deur tegenaan ligt niet meetellen.
        half = new Vector3(Mathf.Max(0.005f, half.x - 0.02f), Mathf.Max(0.05f, half.y - 0.06f), Mathf.Max(0.005f, half.z - 0.02f));

        var ignore = new HashSet<Collider>();
        SetYaw(e, closedYaw);
        foreach (var c in Overlap(box, half)) ignore.Add(c);

        maxAngle = FreeAngle(box, half, e, 1f, ignore);
        minAngle = -FreeAngle(box, half, e, -1f, ignore);
        transform.localRotation = startRot;
        Physics.SyncTransforms();
    }

    private float FreeAngle(BoxCollider box, Vector3 half, Vector3 e, float sign, HashSet<Collider> ignore)
    {
        const float step = 2f;
        float free = 0f;
        for (float a = step; a <= maxOpenAngle + 0.01f; a += step)
        {
            SetYaw(e, closedYaw + sign * a);
            foreach (var c in Overlap(box, half))
                if (Blocks(c, ignore))
                    return Mathf.Max(0f, free - step); // kleine marge
            free = a;
        }
        return maxOpenAngle;
    }

    private void SetYaw(Vector3 e, float yaw)
    {
        transform.localRotation = Quaternion.Euler(e.x, yaw, e.z);
        Physics.SyncTransforms();
    }

    private Collider[] Overlap(BoxCollider box, Vector3 half) =>
        Physics.OverlapBox(box.transform.TransformPoint(box.center), half, box.transform.rotation, ~0, QueryTriggerInteraction.Ignore);

    private bool Blocks(Collider c, HashSet<Collider> ignore)
    {
        if (c == null || ignore.Contains(c) || c.isTrigger) return false;
        if (c.transform.IsChildOf(transform)) return false;
        if (transform.parent != null && c.transform.IsChildOf(transform.parent)) return false; // eigen kozijn
        if (c is CharacterController) return false;
        var rb = c.attachedRigidbody;
        if (rb != null && !rb.isKinematic) return false; // losse spullen worden gewoon weggeduwd
        if (rb != null && rb.GetComponent<VRDoor>() != null) return false; // andere deuren bewegen zelf ook
        return true;
    }

    /// <summary>Stel de klinken in (gebruikt door VRDoorSetup bij het starten).</summary>
    public void SetHandles(IEnumerable<XRSimpleInteractable> newHandles)
    {
        Unsubscribe();
        handles = new List<XRSimpleInteractable>(newHandles);
        if (isActiveAndEnabled)
            Subscribe();
    }

    private void OnEnable() => Subscribe();

    private void OnDisable()
    {
        Unsubscribe();
        grabbingInteractor = null;
        activeHandle = null;
    }

    private void Subscribe()
    {
        if (subscribed) return;
        foreach (var h in handles)
        {
            if (h == null) continue;
            h.selectEntered.AddListener(OnGrab);
            h.selectExited.AddListener(OnRelease);
        }
        subscribed = true;
    }

    private void Unsubscribe()
    {
        if (!subscribed) return;
        foreach (var h in handles)
        {
            if (h == null) continue;
            h.selectEntered.RemoveListener(OnGrab);
            h.selectExited.RemoveListener(OnRelease);
        }
        subscribed = false;
    }

    private void OnGrab(SelectEnterEventArgs args)
    {
        if (locked) { TryOpenLocked(); return; }
        swinging = false;
        grabbingInteractor = args.interactorObject;
        activeHandle = args.interactableObject as XRSimpleInteractable;
        yawAtGrab = currentOffset;
        handAngleAtGrab = HandAngle();
    }

    private void OnRelease(SelectExitEventArgs args)
    {
        if (args.interactorObject == grabbingInteractor)
        {
            grabbingInteractor = null;
            activeHandle = null;
        }
    }

    private void Update()
    {
        if (swinging)
        {
            currentOffset = Mathf.MoveTowards(currentOffset, swingTarget, swingSpeed * Time.deltaTime);
            if (Mathf.Approximately(currentOffset, swingTarget)) swinging = false;
            ApplyAngle();
            return;
        }

        if (grabbingInteractor == null || activeHandle == null || locked)
            return;

        float delta = Mathf.DeltaAngle(handAngleAtGrab, HandAngle());
        currentOffset = Mathf.Clamp(yawAtGrab + delta, MinAngle, MaxAngle);
        ApplyAngle();
    }

    private void ApplyAngle()
    {
        Vector3 euler = transform.localEulerAngles;
        euler.y = closedYaw + currentOffset;
        transform.localEulerAngles = euler;
    }

    /// <summary>Hoek (graden) van de hand rond het scharnier, gemeten in de ruimte van de parent.</summary>
    private float HandAngle()
    {
        Vector3 handWorld = grabbingInteractor.GetAttachTransform(activeHandle).position;
        Vector3 hand = transform.parent != null ? transform.parent.InverseTransformPoint(handWorld) : handWorld;
        Vector3 fromHinge = hand - transform.localPosition;
        return Mathf.Atan2(fromHinge.x, fromHinge.z) * Mathf.Rad2Deg;
    }
}
