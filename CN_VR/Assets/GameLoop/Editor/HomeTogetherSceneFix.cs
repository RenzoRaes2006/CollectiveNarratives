using System;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// De stroomkast (Shield Metall) staat in de scene als 'static'. Met static batching worden zijn meshes samengevoegd
/// en kan de 'Main Knob' niet meer bewegen. Bij Play en bij een build haalt dit script 'Batching Static' eraf in de
/// geladen kopie van de scene (het scenebestand zelf verandert niet).
/// </summary>
class HomeTogetherSceneFix : IProcessSceneWithReport
{
    public int callbackOrder => 0;

    public void OnProcessScene(Scene scene, BuildReport report)
    {
        if (scene.name != HomeTogetherGame.GameScene) return;
        string fuse = new HomeTogetherGame.ObjectNames().fuseBox.Trim();
        int changed = 0;
        foreach (var root in scene.GetRootGameObjects())
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (!string.Equals(t.name.Trim(), fuse, StringComparison.OrdinalIgnoreCase)) continue;
                foreach (var c in t.GetComponentsInChildren<Transform>(true))
                {
                    var flags = GameObjectUtility.GetStaticEditorFlags(c.gameObject);
                    if ((flags & StaticEditorFlags.BatchingStatic) == 0) continue;
                    GameObjectUtility.SetStaticEditorFlags(c.gameObject, flags & ~StaticEditorFlags.BatchingStatic);
                    changed++;
                }
            }
        if (changed > 0) Debug.Log($"[Home Together] Stroomkast: 'Batching Static' uit op {changed} objecten (alleen in de geladen scene), de Main Knob kan schuiven.");
    }
}
