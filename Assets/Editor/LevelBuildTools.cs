using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Menu: Tools/Level/Add Transition Scenes To Build Settings. Reads the scene names typed into every AreaTransitionZone and
/// LevelEndZone of the open scenes and adds the matching scene assets to Build Settings, so scene loading never fails in a build.
/// </summary>
public static class LevelBuildTools
{
	[MenuItem("Tools/Level/Add Transition Scenes To Build Settings")]
	public static void AddTransitionScenesToBuildSettings()
	{
		var wanted = new List<string>();
		foreach (var zone in Object.FindObjectsByType<AreaTransitionZone>(FindObjectsInactive.Include, FindObjectsSortMode.None))
			zone.CollectSceneNames(wanted);
		foreach (var zone in Object.FindObjectsByType<LevelEndZone>(FindObjectsInactive.Include, FindObjectsSortMode.None))
			zone.CollectSceneNames(wanted);

		var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
		int added = 0;

		foreach (string sceneName in wanted)
		{
			string path = FindScenePath(sceneName);
			if (path == null)
			{
				Debug.LogWarning("No scene asset named \"" + sceneName + "\" was found in the project.");
				continue;
			}

			if (scenes.Exists(scene => scene.path == path)) continue;

			scenes.Add(new EditorBuildSettingsScene(path, true));
			added++;
		}

		EditorBuildSettings.scenes = scenes.ToArray();
		Debug.Log("Added " + added + " scene(s) to Build Settings.");
	}

	private static string FindScenePath(string sceneName)
	{
		foreach (string guid in AssetDatabase.FindAssets(sceneName + " t:Scene"))
		{
			string path = AssetDatabase.GUIDToAssetPath(guid);
			if (Path.GetFileNameWithoutExtension(path) == sceneName) return path;
		}
		return null;
	}
}
