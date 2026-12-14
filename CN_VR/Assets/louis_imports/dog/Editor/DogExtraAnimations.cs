// Maakt vier extra animaties voor de hond (dog-animated) en zet ze in dog.controller:
//   dog_scratch   krabben met de rechtervoorpoot tegen een deur (lus)
//   dog_sit       rechtop gaan zitten, op zijn kont
//   dog_sit_idle  zitten: ademen, staart over de grond, kop draait een beetje (lus)
//   dog_stand_up  weer rechtstaan
// Menu: Tools > Hond > Krab- en zit-animaties maken. Opnieuw uitvoeren mag, alles wordt dan overschreven.
//
// De poses zijn buiten Unity berekend op het skelet van dog-animated.fbx (stilstaande pose uit de take, frame 100)
// met IK zodat de poten die op de grond staan niet schuiven. De bone-rotaties staan in dog_extra_anims.json.
//
// Aansturen vanuit code (Animator.speed moet 1 zijn, bij speed 0 staat alles stil):
//   anim.SetBool("Scratch", true/false);   // vanuit dogwalk; terug naar dogwalk als het false wordt
//   anim.SetTrigger("Sit");                // vanuit dogwalk of dog_scratch -> dog_sit -> dog_sit_idle
//   anim.SetTrigger("StandUp");            // vanuit dog_sit / dog_sit_idle -> dog_stand_up -> dogwalk
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class DogExtraAnimations
{
    const string DogFolder = "Assets/louis_imports/dog/dog-animated";
    const string FbxPath = DogFolder + "/source/dog-animated.fbx";
    const string ControllerPath = DogFolder + "/source/dog.controller";
    const string ClipFolder = DogFolder + "/animations";
    const string WalkState = "dogwalk";

    [Serializable] class ClipData { public string name; public bool loop; public int frames; public float[] rot; public float[] root; }
    [Serializable] class AnimData { public int fps; public string[] bones; public float[] bindRot; public float[] localPos; public string refBone; public float refLen; public ClipData[] clips; }

    [MenuItem("Tools/Hond/Krab- en zit-animaties maken")]
    public static void Build()
    {
        var data = LoadData();
        if (data == null) return;

        var model = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
        if (model == null) { Debug.LogError("[Hond] FBX niet gevonden: " + FbxPath); return; }
        var byName = new Dictionary<string, Transform>();
        foreach (var t in model.GetComponentsInChildren<Transform>(true)) byName[t.name] = t;

        // Eenheden: de FBX is in cm, Unity zet dat (meestal) om naar meter. Meet het op een bot met gekende lengte.
        if (!byName.TryGetValue(data.refBone, out var refT)) { Debug.LogError("[Hond] Bot niet gevonden: " + data.refBone); return; }
        float unit = refT.localPosition.magnitude / data.refLen;

        // Controle: komen de rustrotaties van Unity overeen met wat de berekening verwacht?
        var paths = new string[data.bones.Length];
        int mismatches = 0;
        for (int b = 0; b < data.bones.Length; b++)
        {
            if (!byName.TryGetValue(data.bones[b], out var t)) { Debug.LogError("[Hond] Bot ontbreekt in de FBX: " + data.bones[b]); return; }
            paths[b] = AnimationUtility.CalculateTransformPath(t, model.transform);
            var q = Q(data.bindRot, b);
            if (Quaternion.Angle(q, t.localRotation) > 2f) { mismatches++; Debug.LogWarning($"[Hond] Rustrotatie wijkt af voor {data.bones[b]}: {Quaternion.Angle(q, t.localRotation):0.0} graden"); }
        }
        if (mismatches > 0) Debug.LogWarning($"[Hond] {mismatches} botten wijken af van de verwachte rustpose. De animaties kunnen er vreemd uitzien.");

        if (!AssetDatabase.IsValidFolder(ClipFolder)) AssetDatabase.CreateFolder(DogFolder, "animations");

        var clips = new Dictionary<string, AnimationClip>();
        foreach (var cd in data.clips) clips[cd.name] = BuildClip(data, cd, paths, unit);

        SetupController(clips);
        AssetDatabase.SaveAssets();
        Debug.Log($"[Hond] Klaar: {string.Join(", ", clips.Keys)} in {ClipFolder}, states en parameters (Scratch, Sit, StandUp) in dog.controller.");
    }

    static AnimData LoadData()
    {
        var guid = AssetDatabase.FindAssets("dog_extra_anims t:TextAsset").FirstOrDefault();
        if (guid == null) { Debug.LogError("[Hond] dog_extra_anims.json niet gevonden."); return null; }
        var json = File.ReadAllText(AssetDatabase.GUIDToAssetPath(guid));
        return JsonUtility.FromJson<AnimData>(json);
    }

    static Quaternion Q(float[] a, int i) => new Quaternion(a[i * 4], a[i * 4 + 1], a[i * 4 + 2], a[i * 4 + 3]);

    static AnimationClip BuildClip(AnimData data, ClipData cd, string[] paths, float unit)
    {
        string path = $"{ClipFolder}/{cd.name}.anim";
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        bool isNew = clip == null;
        if (isNew) clip = new AnimationClip();
        clip.ClearCurves();
        clip.frameRate = data.fps;
        int nb = data.bones.Length, nf = cd.frames;
        float dt = 1f / data.fps;
        string[] rc = { "m_LocalRotation.x", "m_LocalRotation.y", "m_LocalRotation.z", "m_LocalRotation.w" };
        string[] pc = { "m_LocalPosition.x", "m_LocalPosition.y", "m_LocalPosition.z" };

        for (int b = 0; b < nb; b++)
        {
            for (int c = 0; c < 4; c++)
            {
                var v = new float[nf];
                for (int f = 0; f < nf; f++) v[f] = cd.rot[(f * nb + b) * 4 + c];
                Set(clip, paths[b], rc[c], v, dt, cd.loop);
            }
            bool isRoot = data.bones[b] == "Bip001";
            for (int c = 0; c < 3; c++)
            {
                var v = new float[isRoot ? nf : 2];
                if (isRoot) for (int f = 0; f < nf; f++) v[f] = cd.root[f * 3 + c] * unit;
                else v[0] = v[1] = data.localPos[b * 3 + c] * unit;
                Set(clip, paths[b], pc[c], v, isRoot ? dt : (nf - 1) * dt, cd.loop && isRoot);
            }
        }
        clip.EnsureQuaternionContinuity();
        var s = AnimationUtility.GetAnimationClipSettings(clip);
        s.loopTime = cd.loop;
        AnimationUtility.SetAnimationClipSettings(clip, s);
        if (isNew) AssetDatabase.CreateAsset(clip, path); else EditorUtility.SetDirty(clip);
        return clip;
    }

    // Keyframes met vloeiende raaklijnen (centrale differentie; bij een lus doorlopend over het einde heen).
    static void Set(AnimationClip clip, string path, string prop, float[] v, float dt, bool loop)
    {
        int n = v.Length;
        var keys = new Keyframe[n];
        for (int i = 0; i < n; i++)
        {
            float prev, next;
            if (loop) { prev = v[i == 0 ? n - 2 : i - 1]; next = v[i == n - 1 ? 1 : i + 1]; }
            else { prev = v[Mathf.Max(i - 1, 0)]; next = v[Mathf.Min(i + 1, n - 1)]; }
            float span = (loop || (i > 0 && i < n - 1)) ? 2f * dt : dt;
            float tan = n > 1 ? (next - prev) / span : 0f;
            keys[i] = new Keyframe(i * dt, v[i], tan, tan);
        }
        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), prop), new AnimationCurve(keys));
    }

    static void SetupController(Dictionary<string, AnimationClip> clips)
    {
        var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (ctrl == null) { Debug.LogError("[Hond] Controller niet gevonden: " + ControllerPath); return; }

        void Param(string n, AnimatorControllerParameterType t) { if (ctrl.parameters.All(p => p.name != n)) ctrl.AddParameter(n, t); }
        Param("Scratch", AnimatorControllerParameterType.Bool);
        Param("Sit", AnimatorControllerParameterType.Trigger);
        Param("StandUp", AnimatorControllerParameterType.Trigger);

        var sm = ctrl.layers[0].stateMachine;
        var ours = new HashSet<string>(clips.Keys);
        var walk = sm.states.Select(s => s.state).FirstOrDefault(s => s.name == WalkState);
        if (walk == null) { Debug.LogError("[Hond] State 'dogwalk' niet gevonden in de controller."); return; }

        // Opnieuw uitvoeren: oude versies van onze states en overgangen weghalen.
        foreach (var tr in walk.transitions.Where(t => t.destinationState != null && ours.Contains(t.destinationState.name)).ToArray()) walk.RemoveTransition(tr);
        foreach (var cs in sm.states.Where(s => ours.Contains(s.state.name)).ToArray()) sm.RemoveState(cs.state);

        AnimatorState Add(string n, Vector3 pos) { var s = sm.AddState(n, pos); s.motion = clips[n]; s.writeDefaultValues = true; return s; }
        var scratch = Add("dog_scratch", new Vector3(300, 360, 0));
        var sit = Add("dog_sit", new Vector3(600, 160, 0));
        var sitIdle = Add("dog_sit_idle", new Vector3(850, 160, 0));
        var stand = Add("dog_stand_up", new Vector3(600, 300, 0));

        AnimatorStateTransition T(AnimatorState from, AnimatorState to, float dur, bool exit = false)
        {
            var t = from.AddTransition(to);
            t.duration = dur; t.hasExitTime = exit; t.exitTime = exit ? 1f : 0f; t.hasFixedDuration = true;
            return t;
        }
        T(walk, scratch, 0.25f).AddCondition(AnimatorConditionMode.If, 0, "Scratch");
        T(scratch, walk, 0.25f).AddCondition(AnimatorConditionMode.IfNot, 0, "Scratch");
        T(walk, sit, 0.15f).AddCondition(AnimatorConditionMode.If, 0, "Sit");
        T(scratch, sit, 0.2f).AddCondition(AnimatorConditionMode.If, 0, "Sit");
        T(sit, sitIdle, 0f, true);
        T(sitIdle, stand, 0.1f).AddCondition(AnimatorConditionMode.If, 0, "StandUp");
        T(sit, stand, 0.15f).AddCondition(AnimatorConditionMode.If, 0, "StandUp");
        T(stand, walk, 0.15f, true);
        EditorUtility.SetDirty(ctrl);
    }
}
