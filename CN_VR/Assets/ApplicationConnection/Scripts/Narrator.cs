using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Verteller van de tutorial. Speelt een opname uit Resources/TutorialVoice/<naam> en zet dezelfde zin
// als ondertitel op een bord. Zonder opname blijft de ondertitel een geschatte tijd staan.
// 2D-geluid: de stem klinkt "in je hoofd", niet vanuit een plek op straat.
public class Narrator : MonoBehaviour
{
    AudioSource audioSource;
    bool skip;
    readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();

    void Awake()
    {
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.spatialBlend = 0f;
        audioSource.playOnAwake = false;
    }

    // Hoe lang een zin blijft staan: de opname + een korte pauze, of een schatting op basis van de tekst.
    public static float Duration(AudioClip clip, string line) =>
        clip != null ? clip.length + 0.4f : 1.5f + 0.06f * line.Length;

    public IEnumerator Say(string clipName, string line, TutorialSign sign)
    {
        skip = false;
        if (sign != null) sign.SetSubtitle(line);
        var clip = Load(clipName);
        if (clip != null) audioSource.PlayOneShot(clip);
        float until = Time.time + Duration(clip, line);
        while (Time.time < until && !skip) yield return null;
        if (skip) audioSource.Stop();
        skip = false;
    }

    // Huidige zin meteen afbreken (Editor: N).
    public void Skip() => skip = true;

    public void Stop()
    {
        skip = false;
        if (audioSource != null) audioSource.Stop();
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
