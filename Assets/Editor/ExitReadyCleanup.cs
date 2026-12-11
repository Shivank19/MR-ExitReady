// One-off helper: removes the inactive assignment leftovers (A1/A3 objects) and the milestone-2
// test cube from SampleScene. Safe to run again.
// Run it once from the menu: ExitReady > Remove Assignment Leftovers. Then delete this file.

using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ExitReadyCleanup
{
    private static readonly string[] LeftoverNames =
    {
        "Main Camera", "Canvas", "EventSystem", "Interaction Manager", "[BuildingBlock] Cube",
        "A3TalkingCube", "Controller Buttons Mapper",
    };

    [MenuItem("ExitReady/Remove Assignment Leftovers")]
    public static void Run()
    {
        const string path = "Assets/Scenes/SampleScene.unity";
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (scene.path != path)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        }
        var removed = 0;
        foreach (var go in Resources.FindObjectsOfTypeAll<GameObject>()
                     .Where(g => g.scene == scene && !g.activeSelf && LeftoverNames.Contains(g.name))
                     .ToList())
        {
            if (go == null)
            {
                continue; // already destroyed with a removed parent
            }

            Debug.Log($"[ExitReadyCleanup] Removing inactive leftover '{go.name}'.");
            Object.DestroyImmediate(go);
            removed++;
        }

        // Anything else still pointing at a deleted script (A3TalkingCube, TemplateInteraction).
        foreach (var go in Resources.FindObjectsOfTypeAll<GameObject>().Where(g => g.scene == scene))
        {
            var n = GameObjectUtility.RemoveMonoBehavioursWithMissingScript(go);
            if (n > 0)
            {
                Debug.Log($"[ExitReadyCleanup] Removed {n} missing script(s) from '{go.name}'.");
            }
        }

        // The plain floating cube from milestone 2 is active, so remove it by name at the root.
        foreach (var root in scene.GetRootGameObjects())
        {
            if (root.name == "Cube")
            {
                Debug.Log("[ExitReadyCleanup] Removing the milestone-2 test cube.");
                Object.DestroyImmediate(root);
                removed++;
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"[ExitReadyCleanup] Done: removed {removed} leftover object(s).");
    }
}
