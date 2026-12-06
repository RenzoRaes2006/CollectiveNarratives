using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;

// Het geluid van de speler op het grote scherm (naast PlayerViewStreamer, die het beeld stuurt).
// Een AudioTap op de AudioListener leest de hele mix die de speler hoort (de speler hoort er niets van), maakt er
// mono 16-bit PCM van op een lagere samplerate en stuurt dat een paar keer per seconde naar
// POST <server>/api/sessions/{code}/audio; de server duwt elk blokje via SignalR meteen door naar /screen.
// Alleen in de echte game (demo_city_night): in de tutorial vertelt het grote scherm zijn eigen verhaal.
public class GameAudioStreamer : MonoBehaviour
{
    public SessionClient sessionClient;
    [Tooltip("Uit = geen geluid naar het grote scherm")]
    public bool streamEnabled = true;
    [Tooltip("Samplerate van het geluid naar het grote scherm (Hz)")]
    public int sampleRate = 22050;
    [Tooltip("Zo vaak (s) gaat er een blokje geluid weg")]
    public float sendInterval = 0.2f;
    [Tooltip("Alleen in deze scene (leeg = in elke scene)")]
    public string onlyInScene = "demo_city_night";

    AudioTap _tap;
    float _next;
    bool _uploading; // één tegelijk: zo komen de blokjes op volgorde aan

    public string LastError { get; private set; } = "";

    void Awake()
    {
        if (sessionClient == null) sessionClient = FindFirstObjectByType<SessionClient>();
    }

    void OnDisable()
    {
        StopAllCoroutines();
        _uploading = false;
        RemoveTap();
    }

    void LateUpdate()
    {
        bool want = streamEnabled && sessionClient != null && sessionClient.Connected && sessionClient.Session != null
                    && sessionClient.ScreenPaired
                    && (string.IsNullOrEmpty(onlyInScene) || SceneManager.GetActiveScene().name == onlyInScene);
        var listener = want ? FindFirstObjectByType<AudioListener>() : null;
        // Andere listener (nieuwe scene, nieuwe XR-rig) of niet meer streamen: de oude tap weg.
        if (_tap != null && (listener == null || _tap.gameObject != listener.gameObject)) RemoveTap();
        if (listener == null) return;
        if (_tap == null)
        {
            _tap = listener.gameObject.AddComponent<AudioTap>();
            _tap.Begin(sampleRate);
        }
        if (_uploading || Time.unscaledTime < _next) return;
        _next = Time.unscaledTime + sendInterval;
        var pcm = _tap.Take();
        if (pcm.Length == 0) return;
        var session = sessionClient.Session;
        StartCoroutine(Upload(pcm, $"{sessionClient.ServerUrl}/api/sessions/{session.code}/audio", session.gameToken, sampleRate));
    }

    void RemoveTap()
    {
        if (_tap != null) Destroy(_tap);
        _tap = null;
    }

    IEnumerator Upload(byte[] pcm, string url, string gameToken, int rate)
    {
        _uploading = true;
        using (var req = new UnityWebRequest(url, "POST"))
        {
            req.uploadHandler = new UploadHandlerRaw(pcm) { contentType = "application/octet-stream" };
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("X-Game-Token", gameToken);
            req.SetRequestHeader("X-Audio-Rate", rate.ToString());
            req.timeout = 2;
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success)
            {
                if (LastError != req.error) Debug.LogWarning("[GameAudioStreamer] Failed to send audio: " + req.error);
                LastError = req.error;
            }
            else LastError = "";
        }
        _uploading = false;
    }
}
