using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Rendert de beelden van de trailer als genummerde JPG's (30 fps), rechtstreeks uit de scenes.
/// Starten: Tools > Kerst > Trailerbeelden renderen, of in batch-modus met -executeMethod KerstTrailer.Batch.
/// Map: omgevingsvariabele KERST_TRAILER_OUT (standaard ../Trailer/frames). KERST_SCOUT=1 rendert per shot
/// alleen het middelste beeld, klein, om de camerastandpunten te controleren.
/// De montage (titels, fades, geluid) gebeurt daarna in Blender: Trailer/montage.py.
/// </summary>
public static class KerstTrailer
{
    const string City = "Assets/Scenes/demo_city_night.unity";
    const string Home = "Assets/Scenes/GerbenScene.unity";
    static readonly Vector3 H = new Vector3(-262f, 9f, -50f); // midden van het huis in de stad

    class Shot
    {
        public string name, scene; public int from, to; public Vector3 p0, p1, l0, l1; public float fov0 = 55, fov1 = 55;
        public bool snow, orbit; public float a0, a1, r0, r1, y0, y1;
    }

    static List<Shot> Shots() => new List<Shot>
    {
        new Shot { name = "01_stad", scene = City, from = 90, to = 285, snow = true, fov0 = 50, fov1 = 50,
            p0 = new Vector3(-336, 62, -124), p1 = new Vector3(-303, 33, -88), l0 = H + new Vector3(10, 4, 6), l1 = H },
        new Shot { name = "02_straat", scene = City, from = 285, to = 450, snow = true, fov0 = 52, fov1 = 48,
            p0 = H + new Vector3(-35, -1.5f, -27), p1 = H + new Vector3(-23, -1.2f, -18), l0 = H + new Vector3(0, 1.5f, 0), l1 = H + new Vector3(0, 0.5f, 0) },
        new Shot { name = "03_woonkamer", scene = Home, from = 450, to = 600, fov0 = 58, fov1 = 58,
            p0 = new Vector3(14.7f, 1.55f, -23.6f), p1 = new Vector3(16.5f, 1.45f, -23.9f), l0 = new Vector3(16.2f, 1.25f, -20.5f), l1 = new Vector3(16.6f, 1.25f, -20.5f) },
        new Shot { name = "04_haard", scene = Home, from = 600, to = 720, fov0 = 45, fov1 = 40,
            p0 = new Vector3(14.1f, 0.82f, -20.95f), p1 = new Vector3(14.3f, 0.74f, -20.7f), l0 = new Vector3(14.85f, 0.5f, -20.02f), l1 = new Vector3(14.85f, 0.48f, -20.02f) },
        new Shot { name = "05_boom", scene = Home, from = 720, to = 840, fov0 = 46, fov1 = 44,
            p0 = new Vector3(15.2f, 0.95f, -23.1f), p1 = new Vector3(15.7f, 1.7f, -22.7f), l0 = new Vector3(17.26f, 0.9f, -20.69f), l1 = new Vector3(17.26f, 1.7f, -20.69f) },
        new Shot { name = "06_briefje", scene = City, from = 840, to = 930, fov0 = 50, fov1 = 44,
            p0 = new Vector3(-255.3f, 7.5f, -50.1f), p1 = new Vector3(-255.5f, 7.55f, -49.5f), l0 = new Vector3(-255.68f, 7.62f, -48.9f), l1 = new Vector3(-255.68f, 7.62f, -48.9f) },
        new Shot { name = "07_buiten", scene = City, from = 930, to = 1020, snow = true, fov0 = 46, fov1 = 42,
            p0 = new Vector3(-254.8f, 7.25f, -36.2f), p1 = new Vector3(-256.2f, 7.25f, -37.6f), l0 = new Vector3(-260.2f, 7.1f, -42.5f), l1 = new Vector3(-260.2f, 7.2f, -42.5f) },
        new Shot { name = "08_eetkamer", scene = Home, from = 1020, to = 1110, fov0 = 60, fov1 = 57,
            p0 = new Vector3(19.1f, 1.68f, -26.6f), p1 = new Vector3(19.8f, 1.55f, -27.3f), l0 = new Vector3(22.7f, 0.95f, -29.5f), l1 = new Vector3(22.7f, 0.9f, -29.5f) },
        new Shot { name = "09_voordeur", scene = City, from = 1110, to = 1200, snow = true, fov0 = 50, fov1 = 44,
            p0 = new Vector3(-293f, 7.3f, -45.5f), p1 = new Vector3(-280f, 7.5f, -47.4f), l0 = new Vector3(-272.6f, 7.9f, -48f), l1 = new Vector3(-272.6f, 7.7f, -48f) },
        new Shot { name = "10_keuken", scene = Home, from = 1200, to = 1245, fov0 = 60, fov1 = 57,
            p0 = new Vector3(22.25f, 1.62f, -22.3f), p1 = new Vector3(21.9f, 1.56f, -22.7f), l0 = new Vector3(17.5f, 1.0f, -24.5f), l1 = new Vector3(17.5f, 1.0f, -24.5f) },
        new Shot { name = "11_rondje", scene = City, from = 1245, to = 1380, snow = true, orbit = true, fov0 = 52, fov1 = 52,
            a0 = 150, a1 = 250, r0 = 32, r1 = 38, y0 = 17, y1 = 10, l0 = H + new Vector3(0, 0.5f, 0), l1 = H + new Vector3(0, 1.5f, 0) },
        new Shot { name = "12_slot", scene = City, from = 1380, to = 1550, snow = true, fov0 = 50, fov1 = 52,
            p0 = H + new Vector3(26, -1.0f, -20.5f), p1 = H + new Vector3(30, -0.6f, -24), l0 = H + new Vector3(0, 1.5f, 0), l1 = H + new Vector3(0, 2.8f, 0) },
    };

    [MenuItem("Tools/Kerst/Trailerbeelden renderen")]
    public static void Render()
    {
        string outDir = System.Environment.GetEnvironmentVariable("KERST_TRAILER_OUT") ?? Path.GetFullPath("../Trailer/frames");
        bool scout = System.Environment.GetEnvironmentVariable("KERST_SCOUT") == "1";
        string only = System.Environment.GetEnvironmentVariable("KERST_SHOTS"); // bv. "07,10": alleen die shots
        Directory.CreateDirectory(outDir);
        int W = scout ? 480 : 1920, Hh = scout ? 270 : 1080;
        var rt = new RenderTexture(W, Hh, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4, hideFlags = HideFlags.HideAndDontSave };
        var tex = new Texture2D(W, Hh, TextureFormat.RGB24, false) { hideFlags = HideFlags.HideAndDontSave };

        foreach (var group in Shots().Where(s => only == null || only.Split(',').Any(o => s.name.StartsWith(o))).GroupBy(s => s.scene))
        {
            EditorSceneManager.OpenScene(group.Key, OpenSceneMode.Single);
            // De VR-speler (handen/controllers) hoort niet in beeld; de scene wordt niet opgeslagen.
            foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                if (root.name.StartsWith("XR Origin")) root.SetActive(false);
            var camGo = new GameObject("__trailercam") { hideFlags = HideFlags.DontSave };
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f; cam.farClipPlane = 1500; cam.targetTexture = rt; cam.enabled = false;
            var flame = Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None).FirstOrDefault(m => m.name == "Haard_Vuur");
            Vector3 flameScale = flame != null ? flame.transform.localScale : Vector3.one;
            Flakes flakes = null;

            foreach (var s in group)
            {
                if (s.snow && flakes == null) flakes = new Flakes();
                if (flakes != null) flakes.go.SetActive(s.snow);
                int a = scout ? (s.from + s.to) / 2 : s.from, b = scout ? a + 1 : s.to;
                for (int f = a; f < b; f++)
                {
                    float u = (f - s.from) / (float)Mathf.Max(1, s.to - s.from - 1), e = u * u * (3 - 2 * u) * 0.6f + u * 0.4f, t = f / 30f;
                    Vector3 look = Vector3.Lerp(s.l0, s.l1, e), pos;
                    if (s.orbit)
                    {
                        float ang = Mathf.Lerp(s.a0, s.a1, e) * Mathf.Deg2Rad, r = Mathf.Lerp(s.r0, s.r1, e);
                        pos = H + new Vector3(Mathf.Cos(ang) * r, Mathf.Lerp(s.y0, s.y1, e) - (H.y - 6.2f), Mathf.Sin(ang) * r);
                    }
                    else pos = Vector3.Lerp(s.p0, s.p1, e);
                    // heel lichte handcamera-beweging
                    pos += new Vector3(Mathf.PerlinNoise(t * 0.35f, 1f) - 0.5f, Mathf.PerlinNoise(t * 0.3f, 7f) - 0.5f, 0) * (s.snow ? 0.12f : 0.025f);
                    cam.transform.position = pos; cam.transform.LookAt(look); cam.fieldOfView = Mathf.Lerp(s.fov0, s.fov1, e);
                    if (flame != null)
                    {
                        float h = Mathf.PerlinNoise(t * 5f, 0.3f) - 0.5f, w = Mathf.PerlinNoise(0.7f, t * 4f) - 0.5f;
                        flame.transform.localScale = new Vector3(flameScale.x * (1 + w * 0.16f), flameScale.y * (1 + h * 0.32f), flameScale.z);
                    }
                    if (s.snow) flakes.Update(cam.transform, t);
                    cam.Render();
                    RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, W, Hh), 0, 0); RenderTexture.active = null;
                    string file = scout ? "scout_" + s.name + ".jpg" : "f_" + f.ToString("00000") + ".jpg";
                    File.WriteAllBytes(Path.Combine(outDir, file), tex.EncodeToJPG(scout ? 85 : 93));
                }
                Debug.Log("[Trailer] shot " + s.name + " klaar");
            }
            if (flame != null) flame.transform.localScale = flameScale;
            if (flakes != null) Object.DestroyImmediate(flakes.go);
            cam.targetTexture = null; Object.DestroyImmediate(camGo);
        }
        rt.Release();
        Debug.Log("[Trailer] klaar: " + outDir);
    }

    public static void Batch()
    {
        try { Render(); } catch (System.Exception e) { Debug.LogError("[Trailer] MISLUKT: " + e); EditorApplication.Exit(1); return; }
        EditorApplication.Exit(0);
    }

    /// <summary>Vallende sneeuw als een enkele mesh van naar de camera gedraaide vlokjes; volgt de camera, zelfde beeld bij elke render.</summary>
    class Flakes
    {
        public GameObject go; Mesh mesh; const int N = 9000; const float Box = 46f, BoxY = 26f;
        Vector3[] seed = new Vector3[N]; float[] speed = new float[N], size = new float[N], phase = new float[N];
        Vector3[] v = new Vector3[N * 4];

        public Flakes()
        {
            var rnd = new System.Random(12);
            float R() => (float)rnd.NextDouble();
            var uv = new Vector2[N * 4]; var tri = new int[N * 6];
            for (int i = 0; i < N; i++)
            {
                seed[i] = new Vector3(R() * Box, R() * BoxY, R() * Box); speed[i] = 0.9f + R() * 0.9f; size[i] = 0.02f + R() * R() * 0.05f; phase[i] = R() * 6.28f;
                uv[i * 4] = new Vector2(0, 0); uv[i * 4 + 1] = new Vector2(1, 0); uv[i * 4 + 2] = new Vector2(1, 1); uv[i * 4 + 3] = new Vector2(0, 1);
                int o = i * 4, k = i * 6; tri[k] = o; tri[k + 1] = o + 2; tri[k + 2] = o + 1; tri[k + 3] = o; tri[k + 4] = o + 3; tri[k + 5] = o + 2;
            }
            mesh = new Mesh { indexFormat = IndexFormat.UInt32, hideFlags = HideFlags.DontSave };
            mesh.vertices = v; mesh.uv = uv; mesh.triangles = tri; mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
            var dot = new Texture2D(32, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(15.5f, 15.5f)) / 15.5f;
                dot.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(1 - d * d)));
            }
            dot.Apply();
            var m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { hideFlags = HideFlags.DontSave };
            m.SetTexture("_BaseMap", dot); m.SetColor("_BaseColor", new Color(0.92f, 0.95f, 1f, 0.85f));
            m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0); m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha); m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = (int)RenderQueue.Transparent;
            go = new GameObject("__trailersneeuw") { hideFlags = HideFlags.DontSave };
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = m; mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
        }

        static float Wrap(float x, float c, float size) { float d = (x - c) % size; if (d < -size / 2) d += size; if (d > size / 2) d -= size; return c + d; }

        public void Update(Transform cam, float t)
        {
            Vector3 c = cam.position, right = cam.right, up = cam.up;
            for (int i = 0; i < N; i++)
            {
                var p = seed[i];
                p.y -= speed[i] * t; p.x += Mathf.Sin(t * 0.7f + phase[i]) * 0.35f + t * 0.25f; p.z += Mathf.Cos(t * 0.5f + phase[i] * 1.7f) * 0.3f;
                p = new Vector3(Wrap(p.x, c.x, Box), Wrap(p.y, c.y + 3f, BoxY), Wrap(p.z, c.z, Box));
                float s = size[i]; int o = i * 4;
                v[o] = p - right * s - up * s; v[o + 1] = p + right * s - up * s; v[o + 2] = p + right * s + up * s; v[o + 3] = p - right * s + up * s;
            }
            mesh.vertices = v;
        }
    }
}
