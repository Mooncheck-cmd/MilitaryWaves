using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
internal static class RepairMenuTankReferences
{
    private const string ScenePath = "Assets/Scenes/MainMenu.unity";
    private const string RepairKey = "MilitaryWaves.MainMenuTankReferencesRepaired";

    static RepairMenuTankReferences()
    {
        if (!EditorPrefs.GetBool(RepairKey))
        {
            EditorApplication.delayCall += ConfigureReferences;
        }
    }

    private static void ConfigureReferences()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            return;
        }

        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += ConfigureReferences;
            return;
        }

        var paths = new[]
        {
            "Assets/Import/Is-2/tank/scene.gltf",
            "Assets/Import/Stug-3/scene.gltf",
            "Assets/Import/Sau-2S35/scene.gltf",
            "Assets/Import/Panzer-4/scene.gltf",
            "Assets/Import/BTR(rueng)/scene.gltf"
        };
        var prefabs = new GameObject[paths.Length];
        for (var index = 0; index < paths.Length; index++)
        {
            prefabs[index] = AssetDatabase.LoadAssetAtPath<GameObject>(paths[index]);
            if (prefabs[index] == null)
            {
                Debug.LogError($"Could not load tank scene asset at '{paths[index]}'.");
                return;
            }
        }

        var scene = SceneManager.GetSceneByPath(ScenePath);
        var openedAdditively = !scene.isLoaded;
        if (openedAdditively)
        {
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        }

        if (scene.isDirty)
        {
            Debug.LogError("MainMenu has unsaved changes; save or revert them before repairing tank references.");
            if (openedAdditively)
            {
                EditorSceneManager.CloseScene(scene, true);
            }

            return;
        }

        MainMenuController controller = null;
        foreach (var root in scene.GetRootGameObjects())
        {
            controller = root.GetComponent<MainMenuController>();
            if (controller != null)
            {
                break;
            }
        }

        if (controller == null)
        {
            Debug.LogError("MainMenuController was not found in MainMenu.unity.");
            if (openedAdditively)
            {
                EditorSceneManager.CloseScene(scene, true);
            }

            return;
        }

        var serializedController = new SerializedObject(controller);
        var tankReferences = serializedController.FindProperty("additionalTankPrefabs");
        if (tankReferences == null)
        {
            Debug.LogError("The alternate tank prefab field is missing from MainMenuController.");
            if (openedAdditively)
            {
                EditorSceneManager.CloseScene(scene, true);
            }

            return;
        }

        tankReferences.arraySize = prefabs.Length;
        for (var index = 0; index < prefabs.Length; index++)
        {
            tankReferences.GetArrayElementAtIndex(index).objectReferenceValue = prefabs[index];
        }

        serializedController.ApplyModifiedPropertiesWithoutUndo();
        var saved = EditorSceneManager.SaveScene(scene);
        if (!saved)
        {
            Debug.LogError("Could not save repaired tank references to MainMenu.unity.");
        }
        else
        {
            EditorPrefs.SetBool(RepairKey, true);
            Debug.Log("Repaired the main menu's imported tank prefab references.");
        }

        if (openedAdditively)
        {
            EditorSceneManager.CloseScene(scene, true);
        }
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredEditMode)
        {
            return;
        }

        EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
        EditorApplication.delayCall += ConfigureReferences;
    }
}
