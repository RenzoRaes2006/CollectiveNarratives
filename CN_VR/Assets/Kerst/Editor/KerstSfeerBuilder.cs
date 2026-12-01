using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Bouwt de kerstsfeer op: sneeuw op de stad (shader), mist, lichtjes in de stadsbomen,
/// en de realistischere kerstbomen + haardblokken in House.prefab.
/// Alles is opnieuw uit te voeren via Tools > Kerst; de gegenereerde assets staan in Assets/Kerst/Generated.
/// </summary>
public static class KerstSfeerBuilder
{
    const string Gen = "Assets/Kerst/Generated";
    const string CityScene = "Assets/Scenes/demo_city_night.unity";
    const string HousePrefab = "Assets/MainScenePrefabs/House.prefab";
    const string CityMats = "Assets/Versatile Studio Assets/Demo City By Versatile Studio/Materials/";
    const string SnowShader = "CN/SnowyLit";
    const string LitShader = "Universal Render Pipeline/Lit";

    // materiaal -> (hoeveelheid sneeuw, kale plekken)
    static readonly Dictionary<string, Vector2> CitySnow = new Dictionary<string, Vector2>
    {
        { "asphalt_2-5_tracks", new Vector2(0.92f, 0.3f) }, { "asphalt_2_tracks", new Vector2(0.92f, 0.3f) },
        { "asphalt_4_tracks", new Vector2(0.92f, 0.3f) }, { "asphalt_extra", new Vector2(0.92f, 0.28f) },
        { "asphalt_highway", new Vector2(0.92f, 0.34f) }, { "asphalt_square", new Vector2(0.95f, 0.15f) },
        { "sideway_tile", new Vector2(1f, 0.06f) }, { "building_bases", new Vector2(0.9f, 0.12f) },
        { "building_facades", new Vector2(0.85f, 0.1f) }, { "highrise_facades", new Vector2(0.85f, 0.1f) },
        { "highway_wall", new Vector2(0.85f, 0.2f) }, { "props_main", new Vector2(0.8f, 0.15f) },
        { "road_sideway_fences", new Vector2(0.8f, 0.2f) }, { "vegetation_main", new Vector2(0.72f, 0.3f) },
        { "vegetation_non_tp", new Vector2(0.8f, 0.25f) },
    };

    // ------------------------------------------------------------------ menu

    [MenuItem("Tools/Kerst/Alles opbouwen (stad + huis)")]
    public static void BuildAll()
    {
        EnsureAssets();
        SetCitySnow(true);
        BuildHouse();
        BuildCityScene();
        AssetDatabase.SaveAssets();
        Debug.Log("[Kerst] Klaar: sneeuw op de stad, mist, lichtjes, kerstbomen en haardhout.");
    }

    [MenuItem("Tools/Kerst/Sneeuw op de stad AAN")] static void SnowOn() { EnsureAssets(); SetCitySnow(true); }
    [MenuItem("Tools/Kerst/Sneeuw op de stad UIT")] static void SnowOff() { SetCitySnow(false); }
    [MenuItem("Tools/Kerst/Alleen huis (kerstbomen + haardhout + dak)")] static void HouseOnly() { EnsureAssets(); BuildHouse(); }

    public static void BatchBuild()
    {
        try { BuildAll(); }
        catch (System.Exception e) { Debug.LogError("[Kerst] MISLUKT: " + e); EditorApplication.Exit(1); return; }
        EditorApplication.Exit(0);
    }

    // ------------------------------------------------------------------ assets

    static Texture2D noiseTex, foliageTex, paletteTex, paletteEmis, logTex, logEmis;
    static Material foliageMat, ornamentMat, logMat, bulbMat, flameMat;
    static Mesh treeBig, treeSmall, logMesh, flameMesh;

    static void EnsureAssets()
    {
        Directory.CreateDirectory(Gen);
        noiseTex = SaveTexture("Sneeuw_Ruis", MakeNoise(256), false, TextureWrapMode.Repeat, false);
        foliageTex = SaveTexture("Kerstboom_Takken", MakeFoliage(256), true, TextureWrapMode.Clamp, true);
        MakePalette(out var pal, out var palE);
        paletteTex = SaveTexture("Kerstboom_Palet", pal, true, TextureWrapMode.Clamp, false, FilterMode.Point);
        paletteEmis = SaveTexture("Kerstboom_Palet_Gloed", palE, true, TextureWrapMode.Clamp, false, FilterMode.Point);
        MakeLogTextures(out var lg, out var lgE);
        logTex = SaveTexture("Haardhout", lg, true, TextureWrapMode.Repeat, false);
        logEmis = SaveTexture("Haardhout_Gloed", lgE, true, TextureWrapMode.Repeat, false);

        foliageMat = Mat("K_Kerstboom_Takken", LitShader, m =>
        {
            m.SetTexture("_BaseMap", foliageTex); m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.12f); m.SetFloat("_Metallic", 0f);
            m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", 0.4f); m.EnableKeyword("_ALPHATEST_ON");
            m.SetFloat("_Cull", (float)CullMode.Off); m.doubleSidedGI = true;
            m.SetFloat("_AlphaToMask", 1f);
            m.SetFloat("_SpecularHighlights", 0f); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            m.renderQueue = (int)RenderQueue.AlphaTest;
            m.SetOverrideTag("RenderType", "TransparentCutout");
        });
        ornamentMat = Mat("K_Kerstboom_Ballen", LitShader, m =>
        {
            m.SetTexture("_BaseMap", paletteTex); m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Metallic", 0.75f); m.SetFloat("_Smoothness", 0.82f);
            m.SetTexture("_EmissionMap", paletteEmis); m.SetColor("_EmissionColor", Color.white * 2.2f);
            m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
        });
        logMat = Mat("K_Haardhout", LitShader, m =>
        {
            m.SetTexture("_BaseMap", logTex); m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Metallic", 0f); m.SetFloat("_Smoothness", 0.08f);
            m.SetTexture("_EmissionMap", logEmis); m.SetColor("_EmissionColor", new Color(1.5f, 0.45f, 0.1f));
            m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
        });
        bulbMat = Mat("K_Stad_Lichtjes", "Universal Render Pipeline/Particles/Unlit", m =>
        {
            m.SetColor("_BaseColor", Color.white);
        });

        var flameTex = SaveTexture("Haardvuur", MakeFlame(64), true, TextureWrapMode.Clamp, false);
        flameMat = Mat("K_Haardvuur", "Universal Render Pipeline/Unlit", m =>
        {
            m.SetTexture("_BaseMap", flameTex); m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 2f); m.SetFloat("_Cull", (float)CullMode.Off);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.One);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One); m.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_ZWrite", 0f); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = (int)RenderQueue.Transparent;
        });
        flameMesh = SaveMesh("Haardvuur_Vlammen", BuildFlame());
        treeBig = SaveMesh("Kerstboom_Groot", BuildTree(false));
        treeSmall = SaveMesh("Kerstboom_Klein", BuildTree(true));
        logMesh = SaveMesh("Haardblok", BuildLog());
        AssetDatabase.SaveAssets();
    }

    static Texture2D SaveTexture(string name, Texture2D tex, bool srgb, TextureWrapMode wrap, bool cutout, FilterMode filter = FilterMode.Bilinear)
    {
        string path = Gen + "/" + name + ".png";
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.sRGBTexture = srgb; imp.wrapMode = wrap; imp.filterMode = filter;
        imp.mipmapEnabled = filter != FilterMode.Point;
        imp.alphaIsTransparency = cutout;
        imp.mipMapsPreserveCoverage = cutout; imp.alphaTestReferenceValue = 0.4f;
        imp.maxTextureSize = 256;
        imp.textureCompression = filter == FilterMode.Point ? TextureImporterCompression.Uncompressed : TextureImporterCompression.Compressed;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Material Mat(string name, string shader, System.Action<Material> setup)
    {
        string path = Gen + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(m, path); }
        else m.shader = Shader.Find(shader);
        setup(m);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Mesh SaveMesh(string name, Mesh mesh)
    {
        string path = Gen + "/" + name + ".asset";
        mesh.name = name;
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
        existing.Clear();
        EditorUtility.CopySerialized(mesh, existing); // zelfde asset (GUID blijft), nieuwe inhoud
        existing.name = name;
        EditorUtility.SetDirty(existing);
        Object.DestroyImmediate(mesh);
        return existing;
    }

    // ------------------------------------------------------------------ stad: sneeuwshader op de materialen

    static void SetCitySnow(bool on)
    {
        var snow = Shader.Find(SnowShader);
        var lit = Shader.Find(LitShader);
        if (snow == null) throw new System.Exception("Shader " + SnowShader + " niet gevonden (compileerfout?)");
        if (noiseTex == null) noiseTex = AssetDatabase.LoadAssetAtPath<Texture2D>(Gen + "/Sneeuw_Ruis.png");
        int n = 0;
        foreach (var kv in CitySnow)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(CityMats + kv.Key + ".mat");
            if (m == null) { Debug.LogWarning("[Kerst] materiaal niet gevonden: " + kv.Key); continue; }
            ApplySnow(m, on, kv.Value.x, kv.Value.y, snow, lit);
            n++;
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[Kerst] Sneeuw op de stad " + (on ? "AAN" : "UIT") + " (" + n + " materialen).");
    }

    static void ApplySnow(Material m, bool on, float amount, float bare, Shader snow, Shader lit)
    {
        int queue = m.renderQueue;
        m.shader = on ? snow : lit;
        m.renderQueue = queue;
        if (on)
        {
            m.SetFloat("_ClearCoatMask", amount);
            m.SetFloat("_ClearCoatSmoothness", bare);
            m.SetFloat("_DetailAlbedoMapScale", 0.13f);
            m.SetTexture("_DetailAlbedoMap", noiseTex);
        }
        else
        {
            m.SetFloat("_ClearCoatMask", 0f); m.SetFloat("_ClearCoatSmoothness", 0f);
            m.SetFloat("_DetailAlbedoMapScale", 1f); m.SetTexture("_DetailAlbedoMap", null);
        }
        EditorUtility.SetDirty(m);
    }

    // ------------------------------------------------------------------ stad: scene

    static void BuildCityScene()
    {
        var scene = EditorSceneManager.OpenScene(CityScene, OpenSceneMode.Single);

        // Lichte winterse nevel: geeft diepte en laat de verre stad in de nacht oplossen.
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = 0.0055f;
        RenderSettings.fogColor = new Color(0.075f, 0.095f, 0.15f);

        var old = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Kerstsfeer");
        if (old != null) Object.DestroyImmediate(old);
        var root = new GameObject("Kerstsfeer");
        root.AddComponent<KerstSfeer>();

        var house = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "House");
        Vector3 center = house != null ? Bounds(house).center : Vector3.zero;

        // Busje van de inbreker op straat (de game laat het aankomen en wegrijden) en extra bomen op het kale plein.
        BuildVan(scene, root.transform);
        int planted = house != null ? PlantTrees(scene, root.transform, Bounds(house)) : 0;
        Debug.Log("[Kerst] Extra bomen geplant: " + planted);

        // Lichtjes in de naaldbomen rond het huis: een enkele mesh, een enkel onbelicht materiaal.
        var mesh = BuildCityTreeLights(scene, center, 110f, out int trees);
        mesh = SaveMesh("Stad_Kerstlichtjes", mesh);
        var lights = new GameObject("Lichtjes in de bomen");
        lights.transform.SetParent(root.transform, false);
        lights.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = lights.AddComponent<MeshRenderer>();
        mr.sharedMaterial = bulbMat;
        mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
        mr.lightProbeUsage = LightProbeUsage.Off; mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
        GameObjectUtility.SetStaticEditorFlags(lights, StaticEditorFlags.BatchingStatic);
        Debug.Log("[Kerst] Lichtjes in " + trees + " bomen, " + mesh.triangles.Length / 3 + " driehoeken.");

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    static Bounds Bounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        var b = rs.Length > 0 ? rs[0].bounds : new Bounds(go.transform.position, Vector3.zero);
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    static readonly Color[] BulbColors =
    {
        new Color(1f, 0.82f, 0.5f), new Color(1f, 0.82f, 0.5f), new Color(1f, 0.16f, 0.12f),
        new Color(0.2f, 0.9f, 0.3f), new Color(0.25f, 0.5f, 1f), new Color(1f, 0.6f, 0.12f),
    };

    static Mesh BuildCityTreeLights(UnityEngine.SceneManagement.Scene scene, Vector3 center, float radius, out int trees)
    {
        var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>(); var uv = new List<Vector2>();
        var rnd = new System.Random(2412);
        trees = 0;
        foreach (var root in scene.GetRootGameObjects())
            foreach (var tr in root.GetComponentsInChildren<Transform>())
            {
                if (!tr.name.StartsWith("tree_")) continue;
                if (tr.parent != null && tr.parent.name.StartsWith("tree_")) continue;
                var b = Bounds(tr.gameObject);
                if (b.size.y < 2.5f || Vector3.Distance(b.center, center) > radius) continue;
                trees++;
                float h = b.size.y, r0 = Mathf.Min(b.extents.x, b.extents.z) * 0.8f;
                int count = Mathf.Clamp(Mathf.RoundToInt(h * 7f), 24, 70);
                float turns = Mathf.Clamp(h * 0.75f, 4f, 8f);
                float phase = (float)rnd.NextDouble() * 6.28f;
                for (int i = 0; i < count; i++)
                {
                    float f = i / (float)(count - 1);
                    float y = Mathf.Lerp(b.min.y + h * 0.22f, b.max.y - h * 0.04f, f);
                    float rr = r0 * (1f - f) + 0.06f;
                    float a = phase + f * turns * 6.2832f + ((float)rnd.NextDouble() - 0.5f) * 0.25f;
                    var p = new Vector3(b.center.x + Mathf.Cos(a) * rr, y, b.center.z + Mathf.Sin(a) * rr);
                    AddOcta(v, t, p, 0.055f);
                    var col = BulbColors[rnd.Next(BulbColors.Length)];
                    for (int k = 0; k < 6; k++) { c.Add(col); uv.Add(new Vector2(0.5f, 0.5f)); }
                }
            }
        var mesh = new Mesh { indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        mesh.SetVertices(v); mesh.SetColors(c); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0);
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        return mesh;
    }

    static void AddOcta(List<Vector3> v, List<int> t, Vector3 p, float r)
    {
        int o = v.Count;
        v.Add(p + Vector3.up * r * 1.3f); v.Add(p - Vector3.up * r * 1.3f);
        v.Add(p + Vector3.right * r); v.Add(p + Vector3.forward * r); v.Add(p - Vector3.right * r); v.Add(p - Vector3.forward * r);
        int[] ring = { 2, 3, 4, 5 };
        for (int i = 0; i < 4; i++)
        {
            int a = o + ring[i], b = o + ring[(i + 1) % 4];
            t.Add(o); t.Add(b); t.Add(a);
            t.Add(o + 1); t.Add(a); t.Add(b);
        }
    }

    // ------------------------------------------------------------------ huis

    static void BuildHouse()
    {
        var root = PrefabUtility.LoadPrefabContents(HousePrefab);
        try
        {
            int trees = 0, logs = 0, roofs = 0;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = mf.sharedMesh; if (mesh == null) continue;
                var mr = mf.GetComponent<MeshRenderer>(); if (mr == null) continue;
                if (mesh.name == "Lite_Tree" || mesh.name == "Kerstboom_Groot" || mesh.name == "Kerstboom_Klein")
                {
                    bool small = mf.transform.lossyScale.y < 0.5f;
                    mf.sharedMesh = small ? treeSmall : treeBig;
                    mr.sharedMaterials = new[] { foliageMat, ornamentMat };
                    mr.shadowCastingMode = small ? ShadowCastingMode.Off : ShadowCastingMode.On;
                    trees++;
                }
                else if (mf.name == "Haard_Vuur")
                {
                    // De gele bol wordt een paar vlamkaarten die zacht flakkeren (KerstVlam).
                    mf.sharedMesh = flameMesh;
                    mr.sharedMaterials = new[] { flameMat };
                    mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
                    mr.lightProbeUsage = LightProbeUsage.Off; mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                    GameObjectUtility.SetStaticEditorFlags(mf.gameObject, 0);
                    if (mf.GetComponent<KerstVlam>() == null) mf.gameObject.AddComponent<KerstVlam>();
                }
                else if (mf.name.StartsWith("Haard_Blok"))
                {
                    mf.sharedMesh = logMesh;
                    mr.sharedMaterials = new[] { logMat };
                    // Niet meer in de lightmap (nieuwe mesh, oude lightmap-UV's kloppen niet): belicht via light probes + eigen gloed.
                    var flags = GameObjectUtility.GetStaticEditorFlags(mf.gameObject) & ~StaticEditorFlags.ContributeGI;
                    GameObjectUtility.SetStaticEditorFlags(mf.gameObject, flags);
                    mr.receiveGI = ReceiveGI.LightProbes;
                    logs++;
                }
            }

            // Sneeuw op het dak: eigen kopie van de dakmaterialen, zodat vloeren binnen (zelfde materiaal) niet wit worden.
            var roofRoot = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == "Roofs");
            if (roofRoot != null)
            {
                var snow = Shader.Find(SnowShader); var lit = Shader.Find(LitShader);
                var copies = new Dictionary<Material, Material>();
                foreach (var mr in roofRoot.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var mats = mr.sharedMaterials; bool changed = false;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        var m = mats[i]; if (m == null || m.shader == null) continue;
                        if (m.shader.name == SnowShader) continue;
                        if (m.shader.name != LitShader || m.GetFloat("_Surface") > 0.5f) continue;
                        if (!copies.TryGetValue(m, out var copy))
                        {
                            string path = Gen + "/Dak_" + m.name + "_Sneeuw.mat";
                            copy = AssetDatabase.LoadAssetAtPath<Material>(path);
                            if (copy == null) { copy = new Material(m); AssetDatabase.CreateAsset(copy, path); }
                            ApplySnow(copy, true, 0.9f, 0.1f, snow, lit);
                            copies[m] = copy;
                        }
                        mats[i] = copy; changed = true;
                    }
                    if (changed) { mr.sharedMaterials = mats; roofs++; }
                }
                Debug.Log("[Kerst] Dakmaterialen: " + string.Join(", ", copies.Keys.Select(k => k.name)));
            }
            PrefabUtility.SaveAsPrefabAsset(root, HousePrefab);
            Debug.Log($"[Kerst] Huis: {trees} kerstbomen, {logs} haardblokken, {roofs} dakdelen met sneeuw.");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    // ------------------------------------------------------------------ stad: extra bomen

    static readonly string[] TreePrefabs = { "tree_1", "tree_2", "tree_3" };

    static int PlantTrees(UnityEngine.SceneManagement.Scene scene, Transform parent, Bounds house)
    {
        Physics.SyncTransforms();
        var rnd = new System.Random(1224);
        float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
        var group = new GameObject("Extra bomen"); group.transform.SetParent(parent, false);
        var prefabs = TreePrefabs.Select(n => AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/Versatile Studio Assets/Demo City By Versatile Studio/Prefabs/" + n + ".prefab")).Where(x => x != null).ToArray();
        if (prefabs.Length == 0) return 0;

        bool Ground(Vector3 p, out float y)
        {
            y = 0;
            if (!Physics.Raycast(new Vector3(p.x, house.max.y + 30f, p.z), Vector3.down, out var hit, 200f, ~0, QueryTriggerInteraction.Ignore)) return false;
            y = hit.point.y; return true;
        }
        // grondhoogte naast het huis
        var ys = new List<float>();
        foreach (var d in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
            if (Ground(house.center + Vector3.Scale(d, house.extents + Vector3.one * 2f), out float gy)) ys.Add(gy);
        if (ys.Count == 0) return 0;
        ys.Sort(); float groundY = ys[ys.Count / 2];

        // waar geen boom mag komen: rijbaan, alles wat boven de grond uitsteekt, verhaalplekken, de speler
        var roads = new List<Bounds>(); var obstacles = new List<Bounds>(); var keepClear = new List<Vector3>(); var trees = new List<Vector3>();
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.StartsWith("Story_") || t.name.StartsWith("XR Origin") || t.name == "rob" || t.name == "Inbrekersbusje") keepClear.Add(t.position);
                if (t.name.StartsWith("tree_") && (t.parent == null || !t.parent.name.StartsWith("tree_"))) trees.Add(t.position);
            }
            if (root.name == "House" || root.name == "Kerstsfeer") continue;
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
            {
                var b = r.bounds;
                if (r.sharedMaterials.Any(m => m != null && m.name.StartsWith("asphalt") && (m.name.Contains("tracks") || m.name.Contains("highway")))) { b.Expand(new Vector3(1.5f, 20f, 1.5f)); roads.Add(b); }
                else if (b.max.y > groundY + 0.35f && b.min.y < groundY + 6f && b.size.x < 80f && b.size.z < 80f) { b.Expand(new Vector3(1.5f, 40f, 1.5f)); obstacles.Add(b); }
            }
        }
        var street = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == "Story_Straat");
        Vector3 streetSide = Vector3.zero;
        if (street != null)
        {
            Vector3 d = street.position - house.center; d.y = 0;
            streetSide = Mathf.Abs(d.x) > Mathf.Abs(d.z) ? new Vector3(Mathf.Sign(d.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(d.z));
        }
        var houseKeep = house; houseKeep.Expand(new Vector3(7f, 60f, 7f));

        int rHouse = 0, rKeep = 0, rTree = 0, rRoad = 0, rObst = 0, rFlat = 0;
        int planted = 0;
        for (int tries = 0; tries < 6000 && planted < 28; tries++)
        {
            float ang = R(0f, 6.2832f), dist = R(9f, 66f);
            var p = new Vector3(house.center.x + Mathf.Cos(ang) * dist, groundY, house.center.z + Mathf.Sin(ang) * dist);
            if (houseKeep.Contains(new Vector3(p.x, house.center.y, p.z))) { rHouse++; continue; }
            if (keepClear.Any(k => (new Vector2(k.x - p.x, k.z - p.z)).magnitude < 6f)) { rKeep++; continue; }
            if (trees.Any(k => (new Vector2(k.x - p.x, k.z - p.z)).magnitude < 5.5f)) { rTree++; continue; }
            var probe = new Vector3(p.x, groundY + 1f, p.z);
            // De rijbaan ligt voor het huis (kant van de straatmarkering); de wegdelen zelf zijn te grote meshes om op te testen.
            if (streetSide != Vector3.zero && Vector3.Dot(p - house.center, streetSide) > Vector3.Dot(house.extents, new Vector3(Mathf.Abs(streetSide.x), 0, Mathf.Abs(streetSide.z))) + 1f) { rRoad++; continue; }
            if (obstacles.Any(b => b.Contains(probe))) { rObst++; continue; }
            bool flat = true;
            foreach (var o in new[] { Vector3.zero, Vector3.right * 2f, Vector3.left * 2f, Vector3.forward * 2f, Vector3.back * 2f })
                if (!Ground(p + o, out float y) || Mathf.Abs(y - groundY) > 0.4f) { flat = false; break; }
            if (!flat) { rFlat++; continue; }

            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefabs[rnd.Next(prefabs.Length)], group.transform);
            go.transform.position = p;
            go.transform.rotation = Quaternion.Euler(0f, R(0f, 360f), 0f);
            go.transform.localScale *= R(0.6f, 0.95f);
            // Niet gebakken: geen lightmap-bijdrage, wel statisch batchen. Geen collider, zodat routes in het verhaal vrij blijven.
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);
            foreach (var l in go.GetComponentsInChildren<Light>(true)) Object.DestroyImmediate(l);
            trees.Add(p); planted++;
        }
        Debug.Log($"[Kerst] bomen: grond={groundY:F2} wegen={roads.Count} obstakels={obstacles.Count} afgekeurd huis={rHouse} verhaal={rKeep} boom={rTree} weg={rRoad} obstakel={rObst} helling={rFlat}");
        return planted;
    }

    // ------------------------------------------------------------------ stad: busje van de inbreker

    static void BuildVan(UnityEngine.SceneManagement.Scene scene, Transform parent)
    {
        // palet: 0 carrosserie, 1 zwart (banden), 2 glas, 3 grijs (bumper), 4 koplamp, 5 achterlicht
        Color[] cols = { new Color(0.17f, 0.2f, 0.27f), new Color(0.03f, 0.03f, 0.03f), new Color(0.05f, 0.07f, 0.1f), new Color(0.38f, 0.38f, 0.4f), new Color(0.95f, 0.9f, 0.65f), new Color(0.55f, 0.04f, 0.04f), Color.gray, Color.gray };
        var pal = new Texture2D(64, 8, TextureFormat.RGB24, false);
        for (int y = 0; y < 8; y++) for (int x = 0; x < 64; x++) pal.SetPixel(x, y, cols[x / 8]);
        pal.Apply();
        var palTex = SaveTexture("Busje_Palet", pal, true, TextureWrapMode.Clamp, false, FilterMode.Point);
        var mat = Mat("K_Busje", SnowShader, m =>
        {
            m.SetTexture("_BaseMap", palTex); m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Metallic", 0.1f); m.SetFloat("_Smoothness", 0.5f);
            m.SetFloat("_ClearCoatMask", 0.9f); m.SetFloat("_ClearCoatSmoothness", 0.08f);
            m.SetFloat("_DetailAlbedoMapScale", 0.6f); m.SetTexture("_DetailAlbedoMap", noiseTex);
        });
        var mesh = SaveMesh("Busje", BuildVanMesh());

        var marker = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == "Story_Straat");
        var cam = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Camera>(true)).FirstOrDefault();
        Vector3 pos = marker != null ? marker.position : new Vector3(-278.7f, 6.25f, -52.1f);
        // rijrichting = "rechts" van het verhaal (zelfde als in HomeTogetherGame: Cross(up, startrichting))
        Vector3 fwd = cam != null ? Vector3.Cross(Vector3.up, Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized) : Vector3.back;
        if (Physics.Raycast(pos + Vector3.up * 5f, Vector3.down, out var hit, 20f, ~0, QueryTriggerInteraction.Ignore)) pos.y = hit.point.y;

        var van = new GameObject("Inbrekersbusje");
        van.transform.SetParent(parent, false);
        van.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(fwd));
        van.AddComponent<MeshFilter>().sharedMesh = mesh;
        van.AddComponent<MeshRenderer>().sharedMaterial = mat;
        var box = van.AddComponent<BoxCollider>(); box.center = new Vector3(0, 1.05f, 0); box.size = new Vector3(1.9f, 2.1f, 4.8f);

        // De inbreker staat (buiten het spel om, bv. in de trailer) naast zijn busje in plaats van tegen de gevel.
        var rob = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "rob");
        if (rob != null)
        {
            Vector3 side = Vector3.Cross(Vector3.up, fwd); // kant van het huis of de andere kant: kies de kant van het huis
            var house = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "House");
            if (house != null && Vector3.Dot(side, house.transform.position - pos) < 0) side = -side;
            Vector3 rp = pos + side * 3.0f + fwd * 3.6f; rp.y = pos.y; // zelfde hoogte als de straat onder het busje
            rob.transform.SetPositionAndRotation(rp, Quaternion.LookRotation(side));
            PrefabUtility.RecordPrefabInstancePropertyModifications(rob.transform);
        }
    }

    static Mesh BuildVanMesh()
    {
        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        Vector2 U(int i) => new Vector2((i + 0.5f) / 8f, 0.5f);
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int col, Vector3 outward)
        {
            Vector3 nr = Vector3.Cross(b - a, c - a).normalized;
            if (Vector3.Dot(nr, outward) < 0) { var tmp = b; b = d; d = tmp; nr = -nr; }
            int o = v.Count; v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            for (int i = 0; i < 4; i++) { n.Add(nr); uv.Add(U(col)); }
            t.AddRange(new[] { o, o + 1, o + 2, o, o + 2, o + 3 });
        }
        void Box(Vector3 c, Vector3 s, int col)
        {
            Vector3 e = s * 0.5f;
            foreach (var ax in new[] { Vector3.right, Vector3.up, Vector3.forward })
                foreach (float sign in new[] { -1f, 1f })
                {
                    Vector3 nn = ax * sign, a1 = ax == Vector3.up ? Vector3.right : Vector3.up, a2 = Vector3.Cross(ax, a1);
                    Vector3 cc = c + Vector3.Scale(nn, e), d1 = Vector3.Scale(a1, e), d2 = Vector3.Scale(a2, e);
                    Quad(cc - d1 - d2, cc + d1 - d2, cc + d1 + d2, cc - d1 + d2, col, nn);
                }
        }
        // zijprofiel (z, y), met de klok mee vanaf linksonder: laadruimte, dak, voorruit, motorkap, neus
        var prof = new[] { new Vector2(-2.4f, 0.42f), new Vector2(-2.4f, 2.1f), new Vector2(0.95f, 2.1f), new Vector2(1.7f, 1.3f), new Vector2(2.4f, 1.12f), new Vector2(2.4f, 0.42f) };
        float hw = 0.95f; Vector3 mid = new Vector3(0, 1.2f, 0);
        for (int i = 0; i < prof.Length; i++)
        {
            Vector2 a = prof[i], b = prof[(i + 1) % prof.Length];
            Vector3 a0 = new Vector3(-hw, a.y, a.x), a1 = new Vector3(hw, a.y, a.x), b1 = new Vector3(hw, b.y, b.x), b0 = new Vector3(-hw, b.y, b.x);
            Vector3 c = (a0 + b1) * 0.5f;
            Quad(a0, a1, b1, b0, 0, c - mid);
        }
        foreach (float sx in new[] { -1f, 1f })
            for (int i = 1; i < prof.Length - 1; i++)
            {
                Vector3 a = new Vector3(sx * hw, prof[0].y, prof[0].x), b = new Vector3(sx * hw, prof[i].y, prof[i].x), c = new Vector3(sx * hw, prof[i + 1].y, prof[i + 1].x);
                int o = v.Count; v.Add(a); v.Add(b); v.Add(c);
                for (int k = 0; k < 3; k++) { n.Add(Vector3.right * sx); uv.Add(U(0)); }
                if (sx < 0) t.AddRange(new[] { o, o + 2, o + 1 }); else t.AddRange(new[] { o, o + 1, o + 2 });
            }
        // ruiten
        Vector3 wn = new Vector3(0, 0.75f, 0.8f).normalized * 0.012f;
        Quad(new Vector3(-0.8f, 1.42f, 1.59f) + wn, new Vector3(0.8f, 1.42f, 1.59f) + wn, new Vector3(0.8f, 2.0f, 1.045f) + wn, new Vector3(-0.8f, 2.0f, 1.045f) + wn, 2, wn);
        foreach (float sx in new[] { -1f, 1f })
            Quad(new Vector3(sx * (hw + 0.01f), 1.4f, 0.3f), new Vector3(sx * (hw + 0.01f), 1.4f, 1.45f), new Vector3(sx * (hw + 0.01f), 1.95f, 0.95f), new Vector3(sx * (hw + 0.01f), 1.95f, 0.3f), 2, Vector3.right * sx);
        // bumpers, lampen
        Box(new Vector3(0, 0.5f, 2.45f), new Vector3(1.94f, 0.22f, 0.14f), 3);
        Box(new Vector3(0, 0.5f, -2.45f), new Vector3(1.94f, 0.22f, 0.14f), 3);
        foreach (float sx in new[] { -1f, 1f })
        {
            Box(new Vector3(sx * 0.68f, 0.86f, 2.4f), new Vector3(0.3f, 0.18f, 0.04f), 4);
            Box(new Vector3(sx * 0.82f, 1.0f, -2.4f), new Vector3(0.14f, 0.36f, 0.04f), 5);
        }
        // wielen
        foreach (float sx in new[] { -1f, 1f })
            foreach (float z in new[] { -1.45f, 1.5f })
            {
                Vector3 c = new Vector3(sx * 0.86f, 0.36f, z); int sides = 12; float r = 0.36f, w = 0.13f;
                for (int i = 0; i < sides; i++)
                {
                    float a0 = i * 6.2832f / sides, a1 = (i + 1) * 6.2832f / sides;
                    Vector3 p0 = new Vector3(0, Mathf.Sin(a0), Mathf.Cos(a0)) * r, p1 = new Vector3(0, Mathf.Sin(a1), Mathf.Cos(a1)) * r;
                    Quad(c + p0 - Vector3.right * w, c + p0 + Vector3.right * w, c + p1 + Vector3.right * w, c + p1 - Vector3.right * w, 1, p0 + p1);
                    foreach (float s2 in new[] { -1f, 1f })
                    {
                        int o = v.Count; v.Add(c + Vector3.right * w * s2); v.Add(c + p0 + Vector3.right * w * s2); v.Add(c + p1 + Vector3.right * w * s2);
                        for (int k = 0; k < 3; k++) { n.Add(Vector3.right * s2); uv.Add(U(s2 * sx > 0 ? 3 : 1)); }
                        if (Vector3.Dot(Vector3.Cross(p0, p1), Vector3.right * s2) > 0) t.AddRange(new[] { o, o + 1, o + 2 }); else t.AddRange(new[] { o, o + 2, o + 1 });
                    }
                }
            }
        var m = new Mesh(); m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateBounds(); m.RecalculateTangents();
        return m;
    }

    // ------------------------------------------------------------------ kerstboom-mesh

    class MB
    {
        public List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
        public List<Vector2> uv = new List<Vector2>();
        public List<int> t0 = new List<int>(), t1 = new List<int>();
        public int Add(Vector3 p, Vector3 nrm, Vector2 u) { v.Add(p); n.Add(nrm.normalized); uv.Add(u); return v.Count - 1; }
        public void Quad(List<int> t, int a, int b, int c, int d) { t.Add(a); t.Add(b); t.Add(c); t.Add(a); t.Add(c); t.Add(d); }
        public Mesh ToMesh()
        {
            var m = new Mesh();
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv);
            m.subMeshCount = 2; m.SetTriangles(t0, 0); m.SetTriangles(t1, 1);
            m.RecalculateBounds(); m.RecalculateTangents();
            return m;
        }
    }

    const float TreeH = 1.86f, TreeR = 0.6f;
    static float TreeRadius(float t) => TreeR * (1f - t) + 0.05f;

    static Mesh BuildTree(bool small)
    {
        var mb = new MB();
        var rnd = new System.Random(small ? 7 : 25);
        float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
        Vector2 green = new Vector2(0.88f, 0.25f), bark = new Vector2(0.88f, 0.75f);
        const float U0 = 0.006f, U1 = 0.744f;
        float y0 = 0.30f, y1 = TreeH * 0.88f;

        // stam
        int ts = 6;
        for (int i = 0; i < ts; i++)
        {
            float a0 = i * 6.2832f / ts, a1 = (i + 1) * 6.2832f / ts;
            Vector3 d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
            int a = mb.Add(d0 * 0.05f, d0, bark), b = mb.Add(d1 * 0.05f, d1, bark);
            int c = mb.Add(d1 * 0.03f + Vector3.up * 0.6f, d1, bark), d = mb.Add(d0 * 0.03f + Vector3.up * 0.6f, d0, bark);
            mb.Quad(mb.t0, a, d, c, b);
        }
        // donkere kern, zodat je niet door de boom heen kijkt
        int cs = 8; int apex = mb.Add(Vector3.up * (TreeH * 0.8f), Vector3.up, green);
        for (int i = 0; i < cs; i++)
        {
            float a0 = i * 6.2832f / cs, a1 = (i + 1) * 6.2832f / cs;
            Vector3 d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
            int a = mb.Add(d0 * TreeR * 0.42f + Vector3.up * (y0 + 0.04f), d0 + Vector3.up * 0.5f, green);
            int b = mb.Add(d1 * TreeR * 0.42f + Vector3.up * (y0 + 0.04f), d1 + Vector3.up * 0.5f, green);
            mb.t0.Add(a); mb.t0.Add(apex); mb.t0.Add(b);
        }

        // takken in kransen
        var tips = new List<Vector3>();
        int tiers = small ? 7 : 12;
        for (int ti = 0; ti < tiers; ti++)
        {
            float t = ti / (float)(tiers - 1);
            float y = Mathf.Lerp(y0, y1, Mathf.Pow(t, 0.92f));
            float r = TreeRadius(t * 0.95f);
            int k = Mathf.RoundToInt(Mathf.Lerp(small ? 7 : 11, 5, t));
            float off = ti * 2.39996f;
            for (int bi = 0; bi < k; bi++)
            {
                float a = off + bi * 6.2832f / k + R(-0.12f, 0.12f);
                Vector3 d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)), s = new Vector3(-d.z, 0, d.x);
                float L = r * R(0.9f, 1.08f), w = Mathf.Max(L * 0.85f, 0.2f);
                float tilt = Mathf.Lerp(-0.22f, 0.4f, Mathf.Pow(t, 1.5f)) + R(-0.05f, 0.05f);
                Vector3 p0 = Vector3.up * (y + R(-0.02f, 0.02f)) + d * 0.02f;
                Vector3 p1 = p0 + d * L * 0.55f + Vector3.up * (L * tilt * 0.55f + L * 0.07f);
                Vector3 p2 = p0 + d * L + Vector3.up * (L * tilt);
                Vector3 nrm = d * 0.75f + Vector3.up * 0.65f;
                Vector3[] ps = { p0, p1, p2 }; float[] vs = { 0f, 0.55f, 1f };
                // liggende kaart (licht dakvormig), staande kaart voor volume van opzij
                int[] l = new int[3], rt = new int[3], up = new int[3], dn = new int[3];
                for (int j = 0; j < 3; j++)
                {
                    Vector3 sag = Vector3.down * w * 0.16f;
                    l[j] = mb.Add(ps[j] - s * w * 0.5f + sag, nrm - s * 0.35f, new Vector2(U0, vs[j]));
                    rt[j] = mb.Add(ps[j] + s * w * 0.5f + sag, nrm + s * 0.35f, new Vector2(U1, vs[j]));
                    up[j] = mb.Add(ps[j] + Vector3.up * w * 0.3f, nrm, new Vector2(U0, vs[j]));
                    dn[j] = mb.Add(ps[j] - Vector3.up * w * 0.3f, nrm, new Vector2(U1, vs[j]));
                }
                int mid0 = mb.Add(p0, nrm, new Vector2((U0 + U1) / 2, 0f)), mid1 = mb.Add(p1, nrm, new Vector2((U0 + U1) / 2, 0.55f)), mid2 = mb.Add(p2, nrm, new Vector2((U0 + U1) / 2, 1f));
                int[] mid = { mid0, mid1, mid2 };
                for (int j = 0; j < 2; j++)
                {
                    mb.Quad(mb.t0, l[j], l[j + 1], mid[j + 1], mid[j]);
                    mb.Quad(mb.t0, mid[j], mid[j + 1], rt[j + 1], rt[j]);
                    mb.Quad(mb.t0, dn[j], dn[j + 1], up[j + 1], up[j]);
                }
                tips.Add(p0 + d * L * 0.86f + Vector3.up * (L * tilt * 0.86f));
            }
        }
        // top
        for (int i = 0; i < 3; i++)
        {
            float a = i * 1.0472f; Vector3 s = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.13f;
            Vector3 b0 = Vector3.up * (TreeH * 0.72f), b1 = Vector3.up * (TreeH * 1.0f);
            Vector3 nrm = Vector3.up;
            int q0 = mb.Add(b0 - s, nrm - s, new Vector2(U0, 0.5f)), q1 = mb.Add(b0 + s, nrm + s, new Vector2(U1, 0.5f));
            int q2 = mb.Add(b1 + s, nrm + s, new Vector2(U1, 1f)), q3 = mb.Add(b1 - s, nrm - s, new Vector2(U0, 1f));
            mb.Quad(mb.t0, q0, q3, q2, q1);
        }

        // kerstballen aan de uiteinden van de takken
        int want = small ? 12 : 26; float ballR = small ? 0.07f : 0.042f;
        var order = Enumerable.Range(0, tips.Count).OrderBy(_ => rnd.Next()).Take(want).ToList();
        int ci = 0;
        foreach (int idx in order)
        {
            var p = tips[idx] + Vector3.down * (ballR + 0.035f);
            float rr = ballR * R(0.85f, 1.15f);
            AddSphere(mb, p, rr, new Vector2((ci % 8 + 0.5f) / 8f, 0.25f), small ? 0 : 1);
            ci++;
        }
        // lichtjes in een spiraal
        int bulbs = small ? 16 : 46; float bulbR = small ? 0.03f : 0.014f; float turns = small ? 3.5f : 6.5f;
        for (int i = 0; i < bulbs; i++)
        {
            float f = i / (float)(bulbs - 1);
            float y = Mathf.Lerp(y0 + 0.05f, y1, f);
            float t = (y - y0) / (y1 - y0);
            float rr = TreeRadius(t * 0.95f) * 0.88f; float tl = Mathf.Lerp(-0.22f, 0.4f, Mathf.Pow(t, 1.5f));
            float a = f * turns * 6.2832f + R(-0.2f, 0.2f);
            var p = new Vector3(Mathf.Cos(a) * rr, y + tl * rr * 0.9f + 0.03f, Mathf.Sin(a) * rr);
            int[] cols = { 0, 0, 1, 2, 3, 4, 5 };
            var u = new Vector2((cols[rnd.Next(cols.Length)] + 0.5f) / 8f, 0.75f);
            int o = mb.v.Count; var tv = new List<Vector3>(); var tt = new List<int>();
            AddOcta(tv, tt, p, bulbR);
            foreach (var q in tv) mb.Add(q, q - p, u);
            foreach (var q in tt) mb.t1.Add(o + q);
        }
        // piek: ster
        {
            Vector2 u = new Vector2(7.5f / 8f, 0.75f);
            Vector3 c = Vector3.up * (TreeH + 0.03f); float ro = small ? 0.14f : 0.1f, ri = ro * 0.42f, dz = ro * 0.22f;
            for (int pl = 0; pl < 2; pl++)
            {
                Vector3 ax = pl == 0 ? Vector3.right : Vector3.forward, nz = pl == 0 ? Vector3.forward : Vector3.right;
                int f = mb.Add(c + nz * dz, nz, u), bk = mb.Add(c - nz * dz, -nz, u);
                var rim = new int[10];
                for (int i = 0; i < 10; i++)
                {
                    float a = 1.5708f + i * 0.62832f; float rr = i % 2 == 0 ? ro : ri;
                    var dir = ax * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a);
                    rim[i] = mb.Add(c + dir * rr, dir, u);
                }
                for (int i = 0; i < 10; i++)
                {
                    int a = rim[i], b = rim[(i + 1) % 10];
                    foreach (int ctr in new[] { f, bk }) { mb.t1.Add(ctr); mb.t1.Add(a); mb.t1.Add(b); mb.t1.Add(ctr); mb.t1.Add(b); mb.t1.Add(a); }
                }
            }
        }
        return mb.ToMesh();
    }

    static void AddSphere(MB mb, Vector3 c, float r, Vector2 uv, int subdiv)
    {
        float tt = (1f + Mathf.Sqrt(5f)) / 2f;
        var vs = new List<Vector3>
        {
            new Vector3(-1, tt, 0), new Vector3(1, tt, 0), new Vector3(-1, -tt, 0), new Vector3(1, -tt, 0),
            new Vector3(0, -1, tt), new Vector3(0, 1, tt), new Vector3(0, -1, -tt), new Vector3(0, 1, -tt),
            new Vector3(tt, 0, -1), new Vector3(tt, 0, 1), new Vector3(-tt, 0, -1), new Vector3(-tt, 0, 1),
        };
        for (int i = 0; i < vs.Count; i++) vs[i] = vs[i].normalized;
        var ts = new List<int> { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                                 3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
        for (int s = 0; s < subdiv; s++)
        {
            var cache = new Dictionary<long, int>(); var nt = new List<int>();
            int Mid(int a, int b)
            {
                long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                if (cache.TryGetValue(key, out int m)) return m;
                vs.Add(((vs[a] + vs[b]) * 0.5f).normalized); cache[key] = vs.Count - 1; return vs.Count - 1;
            }
            for (int i = 0; i < ts.Count; i += 3)
            {
                int a = ts[i], b = ts[i + 1], cc = ts[i + 2], ab = Mid(a, b), bc = Mid(b, cc), ca = Mid(cc, a);
                nt.AddRange(new[] { a, ab, ca, b, bc, ab, cc, ca, bc, ab, bc, ca });
            }
            ts = nt;
        }
        int o = mb.v.Count;
        foreach (var p in vs) mb.Add(c + p * r, p, uv);
        foreach (var i in ts) mb.t1.Add(o + i);
    }

    // ------------------------------------------------------------------ haardblok-mesh (zelfde maat als Unity's Cylinder: straal 0.5, hoogte 2)

    static Mesh BuildLog()
    {
        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        var rnd = new System.Random(11);
        int sides = 10; float[] ys = { -1f, -0.35f, 0.35f, 1f };
        var prof = new float[sides];
        for (int i = 0; i < sides; i++) prof[i] = 0.5f * (0.9f + (float)rnd.NextDouble() * 0.16f);
        var rad = new float[ys.Length, sides + 1];
        for (int j = 0; j < ys.Length; j++)
            for (int i = 0; i <= sides; i++)
                rad[j, i] = i == sides ? rad[j, 0] : prof[i] * (0.97f + (float)rnd.NextDouble() * 0.06f);
        for (int j = 0; j < ys.Length; j++)
            for (int i = 0; i <= sides; i++)
            {
                float a = i * 6.2832f / sides; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                v.Add(d * rad[j, i] + Vector3.up * ys[j]); n.Add(d);
                uv.Add(new Vector2(i / (float)sides * 0.5f, j / (float)(ys.Length - 1)));
            }
        int W = sides + 1;
        for (int j = 0; j < ys.Length - 1; j++)
            for (int i = 0; i < sides; i++)
            {
                int a = j * W + i, b = a + 1, c = a + W + 1, d = a + W;
                t.Add(a); t.Add(d); t.Add(c); t.Add(a); t.Add(c); t.Add(b);
            }
        for (int cap = 0; cap < 2; cap++)
        {
            int j = cap == 0 ? 0 : ys.Length - 1; var nrm = cap == 0 ? Vector3.down : Vector3.up;
            int center = v.Count; v.Add(Vector3.up * ys[j]); n.Add(nrm); uv.Add(new Vector2(0.75f, 0.5f));
            for (int i = 0; i <= sides; i++)
            {
                float a = i * 6.2832f / sides;
                v.Add(new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * rad[j, i] + Vector3.up * ys[j]); n.Add(nrm);
                uv.Add(new Vector2(0.75f + Mathf.Cos(a) * 0.235f, 0.5f + Mathf.Sin(a) * 0.47f));
            }
            for (int i = 0; i < sides; i++)
            {
                int a = center + 1 + i, b = a + 1;
                if (cap == 0) { t.Add(center); t.Add(a); t.Add(b); } else { t.Add(center); t.Add(b); t.Add(a); }
            }
        }
        var m = new Mesh(); m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
        m.RecalculateBounds(); m.RecalculateTangents();
        return m;
    }

    // Drie vlamkaarten achter elkaar, in de maat van de oude bol (die was 1 x 1 x 1).
    static Mesh BuildFlame()
    {
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        float[] zs = { -0.45f, 0f, 0.45f }; float[] xo = { -0.12f, 0.06f, 0.14f }; float[] hs = { 1.05f, 1.35f, 0.95f };
        for (int i = 0; i < 3; i++)
        {
            int o = v.Count; bool flip = i == 1;
            v.Add(new Vector3(-0.62f + xo[i], -0.5f, zs[i])); v.Add(new Vector3(0.62f + xo[i], -0.5f, zs[i]));
            v.Add(new Vector3(0.62f + xo[i], hs[i], zs[i])); v.Add(new Vector3(-0.62f + xo[i], hs[i], zs[i]));
            uv.Add(new Vector2(flip ? 1 : 0, 0)); uv.Add(new Vector2(flip ? 0 : 1, 0)); uv.Add(new Vector2(flip ? 0 : 1, 1)); uv.Add(new Vector2(flip ? 1 : 0, 1));
            t.AddRange(new[] { o, o + 2, o + 1, o, o + 3, o + 2 });
        }
        var m = new Mesh(); m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    static Texture2D MakeFlame(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size, v = (y + 0.5f) / size;
                float tongues = TileNoise(u, v * 0.35f, 4, 41) * 0.6f + TileNoise(u, v * 0.6f, 8, 42) * 0.4f;
                float shape = 1.05f - v * (0.75f + tongues * 0.9f) - Mathf.Pow(Mathf.Abs(u - 0.5f) * 2f, 2.2f) * (0.55f + v);
                float a = SS(0.08f, 0.4f, shape) * SS(0f, 0.06f, v);
                var c = Color.Lerp(new Color(1f, 0.22f, 0.03f), new Color(1f, 0.72f, 0.18f), SS(0.25f, 0.6f, shape));
                c = Color.Lerp(c, new Color(1f, 0.95f, 0.7f), SS(0.65f, 0.95f, shape));
                c.a = a * 0.85f;
                tex.SetPixel(x, y, c);
            }
        tex.Apply();
        return tex;
    }

    // ------------------------------------------------------------------ texturen

    /// <summary>Smoothstep zoals in shaders (Mathf.SmoothStep doet iets anders).</summary>
    static float SS(float e0, float e1, float x) { float t = Mathf.Clamp01((x - e0) / (e1 - e0)); return t * t * (3f - 2f * t); }

    static float Hash(int x, int y, int s)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + s * 1274126177);
            h = (h ^ (h >> 13)) * 1274126177u; h ^= h >> 16;
            return (h & 0xFFFFFF) / (float)0xFFFFFF;
        }
    }

    static float TileNoise(float u, float v, int period, int seed)
    {
        float x = u * period, y = v * period;
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        float fx = x - x0, fy = y - y0; fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
        int W(int i) => ((i % period) + period) % period;
        float a = Hash(W(x0), W(y0), seed), b = Hash(W(x0 + 1), W(y0), seed), c = Hash(W(x0), W(y0 + 1), seed), d = Hash(W(x0 + 1), W(y0 + 1), seed);
        return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
    }

    static Texture2D MakeNoise(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGB24, false);
        var px = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)size, v = y / (float)size;
                float big = TileNoise(u, v, 4, 1) * 0.5f + TileNoise(u, v, 8, 2) * 0.28f + TileNoise(u, v, 16, 3) * 0.15f + TileNoise(u, v, 32, 4) * 0.07f;
                float fine = TileNoise(u, v, 32, 5) * 0.4f + TileNoise(u, v, 64, 6) * 0.35f + TileNoise(u, v, 128, 7) * 0.25f;
                px[y * size + x] = new Color(Mathf.Clamp01((big - 0.5f) * 1.8f + 0.5f), fine, big);
            }
        tex.SetPixels(px); tex.Apply();
        return tex;
    }

    static void Line(Color[] px, int size, float x0, float y0, float x1, float y1, Color col, float thick, int maxX)
    {
        int steps = Mathf.CeilToInt(Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0)) * 1.5f) + 1;
        int rad = Mathf.CeilToInt(thick);
        for (int i = 0; i <= steps; i++)
        {
            float f = i / (float)steps, cx = Mathf.Lerp(x0, x1, f), cy = Mathf.Lerp(y0, y1, f);
            for (int dy = -rad; dy <= rad; dy++)
                for (int dx = -rad; dx <= rad; dx++)
                {
                    int x = Mathf.RoundToInt(cx) + dx, y = Mathf.RoundToInt(cy) + dy;
                    if (x < 0 || y < 0 || x >= maxX || y >= size) continue;
                    if (dx * dx + dy * dy > thick * thick) continue;
                    px[y * size + x] = col;
                }
        }
    }

    static Texture2D MakeFoliage(int size)
    {
        var px = new Color[size * size];
        var rnd = new System.Random(5);
        float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
        int w = (int)(size * 0.75f); float cx = w * 0.5f;
        Color Needle() { float k = R(0f, 1f); return new Color(Mathf.Lerp(0.04f, 0.13f, k), Mathf.Lerp(0.2f, 0.4f, k), Mathf.Lerp(0.09f, 0.16f, k), 1f); }
        Color twig = new Color(0.2f, 0.13f, 0.07f, 1f);

        void Needles(float ax, float ay, float bx, float by, float len)
        {
            float dx = bx - ax, dy = by - ay, L = Mathf.Sqrt(dx * dx + dy * dy); if (L < 1f) return;
            dx /= L; dy /= L;
            for (float s = 0; s <= L; s += 2.2f)
            {
                float px0 = ax + dx * s, py0 = ay + dy * s;
                for (int side = -1; side <= 1; side += 2)
                {
                    float ang = side * R(0.75f, 1.05f), c = Mathf.Cos(ang), sn = Mathf.Sin(ang);
                    float nx = dx * c - dy * sn, ny = dx * sn + dy * c, l = len * R(0.75f, 1.1f);
                    Line(px, size, px0, py0, px0 + nx * l, py0 + ny * l, Needle(), 1.1f, w);
                }
            }
        }

        float top = size - 6f;
        // zijtakjes
        for (float s = 0.04f; s < 0.93f; s += 0.062f)
            for (int side = -1; side <= 1; side += 2)
            {
                float y = s * top + R(-3f, 3f);
                float L = (1f - s) * w * 0.52f + 10f;
                float ang = R(0.6f, 0.78f);
                float ex = cx + side * Mathf.Sin(ang) * L, ey = y + Mathf.Cos(ang) * L;
                ex = Mathf.Clamp(ex, 5f, w - 6f); ey = Mathf.Min(ey, top);
                Line(px, size, cx, y, ex, ey, twig, 1.2f, w);
                Needles(cx, y, ex, ey, 9f);
            }
        Line(px, size, cx, 0, cx, top, twig, 1.6f, w);
        Needles(cx, 0, cx, top, 10f);

        // egale vlakken: donkergroen (kern) en schors (stam)
        for (int y = 0; y < size; y++)
            for (int x = w + 4; x < size; x++)
            {
                float k = Hash(x, y, 9);
                px[y * size + x] = y < size / 2
                    ? new Color(0.035f + k * 0.02f, 0.11f + k * 0.04f, 0.06f, 1f)
                    : new Color(0.2f + k * 0.06f, 0.13f + k * 0.04f, 0.07f, 1f);
            }
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.SetPixels(px); tex.Apply();
        return tex;
    }

    static void MakePalette(out Texture2D pal, out Texture2D emis)
    {
        Color[] balls =
        {
            new Color(0.72f, 0.04f, 0.06f), new Color(0.95f, 0.66f, 0.18f), new Color(0.86f, 0.88f, 0.92f), new Color(0.72f, 0.04f, 0.06f),
            new Color(0.95f, 0.66f, 0.18f), new Color(0.45f, 0.03f, 0.05f), new Color(0.80f, 0.45f, 0.22f), new Color(0.86f, 0.88f, 0.92f),
        };
        Color[] bulbs =
        {
            new Color(1f, 0.8f, 0.45f), new Color(1f, 0.12f, 0.08f), new Color(0.15f, 0.9f, 0.25f), new Color(0.2f, 0.45f, 1f),
            new Color(1f, 0.55f, 0.08f), new Color(1f, 0.35f, 0.6f), new Color(1f, 0.8f, 0.45f), new Color(1f, 0.78f, 0.25f),
        };
        pal = new Texture2D(64, 16, TextureFormat.RGB24, false); emis = new Texture2D(64, 16, TextureFormat.RGB24, false);
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 64; x++)
            {
                int i = x / 8;
                pal.SetPixel(x, y, y < 8 ? balls[i] : bulbs[i]);
                emis.SetPixel(x, y, y < 8 ? Color.black : bulbs[i]);
            }
        pal.Apply(); emis.Apply();
    }

    static void MakeLogTextures(out Texture2D tex, out Texture2D emis)
    {
        int W = 128, H = 64;
        tex = new Texture2D(W, H, TextureFormat.RGB24, false); emis = new Texture2D(W, H, TextureFormat.RGB24, false);
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                Color c, e = Color.black;
                if (x < 64)
                {
                    // schors: verticale groeven (langs de lengte van het blok), verkoolde plekken met gloeiende barsten
                    float u = x / 64f, v = y / 64f;
                    float groove = TileNoise(u, v * 0.25f, 16, 21) * 0.6f + TileNoise(u, v, 32, 22) * 0.4f;
                    float charN = TileNoise(u, v, 4, 23) * 0.65f + TileNoise(u, v, 8, 24) * 0.35f;
                    float charred = SS(0.5f, 0.7f, charN);
                    c = Color.Lerp(new Color(0.15f, 0.09f, 0.055f), new Color(0.46f, 0.31f, 0.19f), groove);
                    c = Color.Lerp(c, new Color(0.02f, 0.018f, 0.016f), charred * 0.9f);
                    float crack = TileNoise(u, v, 16, 25);
                    float glow = charred * SS(0.09f, 0.0f, Mathf.Abs(crack - 0.5f));
                    e = new Color(1f, 0.45f, 0.1f) * glow;
                }
                else
                {
                    // kopse kant: jaarringen, donkere schorsrand
                    float dx = (x - 96f) / 30f, dy = (y - 32f) / 30f, d = Mathf.Sqrt(dx * dx + dy * dy);
                    float wob = TileNoise(x / 64f, y / 64f, 8, 31) * 0.12f;
                    float ring = Mathf.Sin((d + wob) * 30f) * 0.5f + 0.5f;
                    c = Color.Lerp(new Color(0.5f, 0.34f, 0.18f), new Color(0.66f, 0.5f, 0.3f), ring);
                    c = Color.Lerp(c, new Color(0.12f, 0.075f, 0.045f), SS(0.82f, 0.95f, d));
                    c *= 0.85f + Hash(x, y, 33) * 0.15f;
                }
                tex.SetPixel(x, y, c); emis.SetPixel(x, y, e);
            }
        tex.Apply(); emis.Apply();
    }
}
