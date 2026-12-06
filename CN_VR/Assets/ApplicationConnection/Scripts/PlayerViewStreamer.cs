using System.Collections;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Networking;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Fase 5a: het zicht van de speler op het grote scherm.
// Een extra camera volgt het hoofd (iets afgevlakt, minder schokkerig voor het publiek) en rendert op 720p met 4x MSAA,
// alleen op de momenten dat er een beeld verstuurd wordt (standaard 15 per seconde). Dat beeld gaat als JPEG naar
// POST <server>/api/sessions/{code}/frame; de server duwt het via SignalR meteen door naar /screen.
// Kost het te veel op de Quest (framedrops)? Zet streamEnabled uit, of verlaag fps of resolutie.
public class PlayerViewStreamer : MonoBehaviour
{
    // Uploads die tegelijk onderweg mogen zijn: zo hangt de fps niet af van de ping naar de server.
    // Een const, geen public veld, zodat de scenes niet veranderen.
    const int MaxUploads = 3;

    public SessionClient sessionClient;
    [Tooltip("Uit = geen extra camera en geen netwerkverkeer")]
    public bool streamEnabled = true;
    [Range(1, 15)] public int framesPerSecond = 15;
    public int width = 1280;
    public int height = 720;
    [Range(10, 95)] public int jpegQuality = 75;
    [Tooltip("Anti-aliasing tegen kartelrandjes (1 = uit)")]
    public int msaaSamples = 4;
    [Tooltip("Hoe snel de camera de hoofdbeweging volgt. Lager = rustiger beeld")]
    public float followSpeed = 12f;
    public float fieldOfView = 75f;

    // Laag van de ondertitels en de fade in de bril: die horen niet in het beeld voor het publiek.
    public const int CaptionLayer = 5; // UI

    // Laag van Kevins lichaam (KevinBody): de speler ziet het niet, het publiek wel.
    public const int BodyLayer = 8; // PlayerBody

    // Vast camerastandpunt voor het publiek (filmische shots in de tutorial). Null = het zicht van de speler.
    // Ligt het shot in een scene die ontladen wordt, dan wordt het vanzelf null en volgt de camera weer het hoofd.
    public Transform Shot { get; set; }

    public bool IsStreaming { get; private set; }
    public string LastError { get; private set; } = "";

    Camera _cam;
    RenderTexture _rt;       // de camera rendert hierin (met MSAA)
    RenderTexture _resolved; // zonder MSAA, om uit te lezen
    Texture2D _cpuTexture; // alleen als het toestel geen AsyncGPUReadback kan
    float _next;
    bool _busy;      // vastleggen + JPEG maken
    int _uploads;    // uploads onderweg

    void Awake()
    {
        if (sessionClient == null) sessionClient = FindFirstObjectByType<SessionClient>();
        // Het geluid gaat mee met het beeld (alleen in de echte game). Via code, zodat de scenes niet veranderen.
        if (GetComponent<GameAudioStreamer>() == null)
        {
            var audio = gameObject.AddComponent<GameAudioStreamer>();
            audio.sessionClient = sessionClient;
        }
    }

    void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
    void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        // Lopende coroutines tellen anders nooit af, en dan stopt de stream na een heractivering.
        StopAllCoroutines();
        _busy = false;
        _uploads = 0;
    }

    // Na een scenewissel (de sessie gaat mee) de instellingen van de nieuwe hoofdcamera overnemen, zoals skybox en culling.
    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        var main = Camera.main;
        if (_cam == null || main == null) return;
        _cam.CopyFrom(main);
        ApplyStreamSettings();
    }

    void OnDestroy()
    {
        if (_rt != null) _rt.Release();
        if (_resolved != null) _resolved.Release();
        if (_cpuTexture != null) Destroy(_cpuTexture);
    }

    void LateUpdate()
    {
        var head = Camera.main != null ? Camera.main.transform : null;
        bool want = streamEnabled && head != null && sessionClient != null && sessionClient.Connected
                    && sessionClient.Session != null && sessionClient.ScreenPaired;
        IsStreaming = want;
        if (!want)
        {
            if (_cam != null && !_busy) _cam.enabled = false;
            return;
        }
        if (_cam == null) CreateCamera(head.GetComponent<Camera>());

        if (Shot != null)
            _cam.transform.SetPositionAndRotation(Shot.position, Shot.rotation); // harde cut, zoals in een film
        else
        {
            // Volgen: positie meteen, draaien afgevlakt.
            _cam.transform.position = head.position;
            _cam.transform.rotation = Quaternion.Slerp(_cam.transform.rotation, head.rotation, 1f - Mathf.Exp(-followSpeed * Time.unscaledDeltaTime));
        }

        if (!_busy && _uploads < MaxUploads && Time.unscaledTime >= _next)
        {
            _next = Time.unscaledTime + 1f / framesPerSecond;
            StartCoroutine(CaptureAndSend());
        }
    }

    void CreateCamera(Camera main)
    {
        _rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
        {
            name = "Spelerzicht",
            antiAliasing = Mathf.Max(1, msaaSamples)
        };
        _resolved = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Spelerzicht-uitlezen" };
        var go = new GameObject("Spelerzicht-camera");
        go.transform.SetParent(transform, false);
        _cam = go.AddComponent<Camera>();
        _cam.CopyFrom(main);
        ApplyStreamSettings();
    }

    void ApplyStreamSettings()
    {
        _cam.stereoTargetEye = StereoTargetEyeMask.None; // gewone camera, niet voor de bril
        _cam.targetTexture = _rt;
        _cam.fieldOfView = fieldOfView;
        _cam.cullingMask &= ~(1 << CaptionLayer);
        _cam.cullingMask |= 1 << BodyLayer;
        _cam.enabled = false;
    }

    IEnumerator CaptureAndSend()
    {
        _busy = true;
        // Oplopend nummer (ms sinds de start): de server gooit een beeld weg dat onderweg ingehaald werd.
        long seq = (long)(Time.realtimeSinceStartupAsDouble * 1000);

        // De camera rendert alleen in deze ene frame.
        _cam.enabled = true;
        yield return new WaitForEndOfFrame();
        _cam.enabled = false;
        // MSAA-beeld eerst platmaken, uitlezen kan alleen zonder MSAA.
        Graphics.Blit(_rt, _resolved);

        byte[] pixels = null;
        if (SystemInfo.supportsAsyncGPUReadback)
        {
            var request = AsyncGPUReadback.Request(_resolved, 0, TextureFormat.RGBA32);
            yield return new WaitUntil(() => request.done);
            if (!request.hasError) pixels = request.GetData<byte>().ToArray();
        }
        else
        {
            if (_cpuTexture == null) _cpuTexture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            var previous = RenderTexture.active;
            RenderTexture.active = _resolved;
            _cpuTexture.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
            RenderTexture.active = previous;
            pixels = _cpuTexture.GetRawTextureData();
        }
        if (pixels == null)
        {
            _busy = false;
            yield break;
        }

        // JPEG maken op een achtergrond-thread (EncodeArrayToJPG mag dat), zodat de bril niet hapert.
        int w = width, h = height, quality = jpegQuality;
        var encode = Task.Run(() => ImageConversion.EncodeArrayToJPG(pixels, GraphicsFormat.R8G8B8A8_SRGB, (uint)w, (uint)h, 0, quality));
        yield return new WaitUntil(() => encode.IsCompleted);
        var session = sessionClient.Session;
        _busy = false;
        if (encode.IsFaulted || session == null) yield break;

        // Niet wachten op de upload: het volgende beeld mag al vastgelegd worden.
        StartCoroutine(Upload(encode.Result, $"{sessionClient.ServerUrl}/api/sessions/{session.code}/frame", session.gameToken, seq));
    }

    IEnumerator Upload(byte[] jpeg, string url, string gameToken, long seq)
    {
        _uploads++;
        using (var req = new UnityWebRequest(url, "POST"))
        {
            req.uploadHandler = new UploadHandlerRaw(jpeg) { contentType = "image/jpeg" };
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("X-Game-Token", gameToken);
            req.SetRequestHeader("X-Frame-Seq", seq.ToString());
            req.timeout = 2;
            yield return req.SendWebRequest();
            // 429 = te snel na het vorige beeld, of ingehaald door een nieuwer beeld: geen probleem.
            if (req.result != UnityWebRequest.Result.Success && req.responseCode != 429)
            {
                if (LastError != req.error) Debug.LogWarning("[PlayerViewStreamer] Failed to send frame: " + req.error);
                LastError = req.error;
            }
            else LastError = "";
        }
        _uploads--;
    }
}
