using UnityEngine;

/// <summary>
/// "8D" sound without a spatializer plugin: every frame the volume and a low-pass filter follow the angle between
/// where Kevin looks and where the sound is. In front = clear and a bit louder, behind = duller and softer.
/// Voices (StorySounds.IsVoice) only change a little, so they stay easy to understand.
/// Other scripts may keep setting AudioSource.volume: a changed value is taken as the new base volume.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class StoryFocus : MonoBehaviour
{
    AudioSource src;
    AudioLowPassFilter lowPass;
    float baseVolume, applied = -1f, extra = 1f;
    bool voice;

    void Awake()
    {
        src = GetComponent<AudioSource>();
        lowPass = gameObject.AddComponent<AudioLowPassFilter>();
        lowPass.cutoffFrequency = 22000f;
    }

    void Start()
    {
        string id = name.Replace("Sound ", "").ToLowerInvariant(); // StorySounds names the object "Sound <name>"
        voice = StorySounds.IsVoice(id);
        if (id == "wind" || id == "snowstep") extra = StorySounds.SnowVolume;
        Apply();
    }

    void LateUpdate() => Apply();

    void Apply()
    {
        if (src == null) return;
        if (!Mathf.Approximately(src.volume, applied)) baseVolume = src.volume; // someone else set a new volume
        float front = 1f;
        var head = Story.Head;
        if (head != null && src.spatialBlend > 0.5f)
        {
            Vector3 to = transform.position - head.position;
            // 1 = straight ahead, 0 = straight behind; very close sounds (in your hand, at your ear) count as in front
            front = to.sqrMagnitude < 0.25f ? 1f : 0.5f + 0.5f * Vector3.Dot(head.forward, to.normalized);
        }
        if (src.spatialBlend <= 0.5f) { lowPass.cutoffFrequency = 22000f; applied = Mathf.Clamp01(baseVolume * extra); src.volume = applied; return; } // 2D: music
        float gain = voice ? Mathf.Lerp(0.9f, 1.05f, front) : Mathf.Lerp(0.65f, 1.15f, front);
        lowPass.cutoffFrequency = voice ? Mathf.Lerp(9000f, 22000f, front) : Mathf.Lerp(1800f, 22000f, front * front);
        applied = Mathf.Clamp01(baseVolume * gain * extra);
        src.volume = applied;
    }
}
