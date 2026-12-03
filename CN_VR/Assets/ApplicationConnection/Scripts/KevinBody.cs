using Unity.XR.CoreUtils;
using UnityEngine;

// Kevin als lichaam voor het publiek: staat onder het hoofd van de speler, draait mee met zijn blik en loopt
// als de speler beweegt (Animator-parameter "Speed", m/s). De speler zelf ziet hem niet: zijn camera slaat
// de laag PlayerBody over, de streamcamera voor het grote scherm niet.
public class KevinBody : MonoBehaviour
{
    public Animator animator;
    [Tooltip("Zo ver (meter) staat het lichaam achter de ogen, zodat het hoofd van de speler in Kevins hoofd zit")]
    public float behindEyes = 0.12f;
    public float turnSpeed = 6f;

    XROrigin origin;
    Vector3 lastPos;
    float speed;

    void Start()
    {
        origin = FindFirstObjectByType<XROrigin>();
        foreach (var t in GetComponentsInChildren<Transform>(true)) t.gameObject.layer = PlayerViewStreamer.BodyLayer;
        var cam = Camera.main;
        if (cam != null) cam.cullingMask &= ~(1 << PlayerViewStreamer.BodyLayer);
        lastPos = transform.position;
    }

    void LateUpdate()
    {
        var cam = Camera.main;
        if (cam == null) return;
        var head = cam.transform;
        var look = Vector3.ProjectOnPlane(head.forward, Vector3.up);
        if (look.sqrMagnitude < 0.01f) look = transform.forward;
        look.Normalize();

        var pos = head.position - look * behindEyes;
        pos.y = origin != null ? origin.transform.position.y : head.position.y - 1.6f;
        transform.position = pos;
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look), 1f - Mathf.Exp(-turnSpeed * Time.deltaTime));

        // Snelheid afgevlakt, anders flikkert de animatie tussen lopen en stilstaan.
        var moved = transform.position - lastPos;
        moved.y = 0f;
        lastPos = transform.position;
        float now = Time.deltaTime > 0f ? moved.magnitude / Time.deltaTime : 0f;
        speed = Mathf.Lerp(speed, now, 1f - Mathf.Exp(-8f * Time.deltaTime));
        if (animator != null) animator.SetFloat("Speed", speed);
    }
}
