using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Tools/Enemy Navigation. Toggles the planned-route gizmos, and pushes the shared navigation values (a zero-friction
/// collider material, the collider-relative ledge probe, the Ground mask) onto every enemy prefab, so prefabs built
/// before the fix behave like new ones. EnemyBase also applies the frictionless material at runtime, so this is the
/// tidy-up pass rather than a requirement.
/// </summary>
public static class EnemyNavTools
{
	private const string materialPath = "Assets/Materials/EnemyNoFriction.physicsMaterial2D"; //Frictionless collider material
	private const string prefabFolder = "Assets/Prefabs"; //Where enemy prefabs live
	private const string pathGizmosMenu = "Tools/Enemy Navigation/Show Planned Paths"; //Toggle menu item

	private static readonly Vector2 ledgeCheckOffset = new Vector2(0.05f, -0.25f); //Collider-edge ledge probe

	[MenuItem(pathGizmosMenu)]
	private static void TogglePathGizmos()
	{
		EnemyBase.ShowPathGizmos = !EnemyBase.ShowPathGizmos;
		SceneView.RepaintAll();
	}

	[MenuItem(pathGizmosMenu, true)]
	private static bool TogglePathGizmosValidate()
	{
		Menu.SetChecked(pathGizmosMenu, EnemyBase.ShowPathGizmos);
		return true;
	}

	[MenuItem("Tools/Enemy Navigation/Apply Navigation Settings To Enemy Prefabs")]
	public static void ApplyToAllEnemyPrefabs()
	{
		PhysicsMaterial2D material = EnsureMaterial();
		var changed = new List<string>();

		string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { prefabFolder });
		for (int g = 0; g < guids.Length; g++)
		{
			string path = AssetDatabase.GUIDToAssetPath(guids[g]);
			if (string.IsNullOrEmpty(path)) continue;

			GameObject root = PrefabUtility.LoadPrefabContents(path);
			if (root == null) continue;

			// Only touch prefabs that actually hold a land enemy.
			if (root.GetComponentInChildren<EnemyBase>(true) == null)
			{
				PrefabUtility.UnloadPrefabContents(root);
				continue;
			}

			bool touched = false;
			int groundMask = LayerMask.GetMask("Ground");

			EnemyBase[] enemies = root.GetComponentsInChildren<EnemyBase>(true);
			for (int i = 0; i < enemies.Length; i++)
			{
				var so = new SerializedObject(enemies[i]);

				SerializedProperty offset = so.FindProperty("ledgeCheckOffset");
				if (offset != null && offset.vector2Value != ledgeCheckOffset)
				{
					offset.vector2Value = ledgeCheckOffset;
					touched = true;
				}

				SerializedProperty ground = so.FindProperty("whatIsGround");
				if (ground != null && ground.intValue == 0 && groundMask != 0)
				{
					ground.intValue = groundMask;
					touched = true;
				}

				so.ApplyModifiedPropertiesWithoutUndo();
			}

			// Body colliders get the frictionless material (triggers don't touch anything, so they keep theirs).
			Collider2D[] colliders = root.GetComponentsInChildren<Collider2D>(true);
			for (int i = 0; i < colliders.Length; i++)
			{
				if (colliders[i].isTrigger) continue;
				if (colliders[i].sharedMaterial == material) continue;

				colliders[i].sharedMaterial = material;
				touched = true;
			}

			if (touched)
			{
				PrefabUtility.SaveAsPrefabAsset(root, path);
				changed.Add(path);
			}

			PrefabUtility.UnloadPrefabContents(root);
		}

		AssetDatabase.SaveAssets();
		AssetDatabase.Refresh();

		Debug.Log("EnemyNavTools: navigation settings applied to " + changed.Count + " prefab(s): " + string.Join(", ", changed));
	}

	private static PhysicsMaterial2D EnsureMaterial()
	{
		PhysicsMaterial2D material = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(materialPath);
		if (material == null)
		{
			BuilderUtil.EnsureFolder("Assets/Materials");
			material = new PhysicsMaterial2D("EnemyNoFriction");
			AssetDatabase.CreateAsset(material, materialPath);
		}

		// Minimum so the ground tile's own friction (project default 0.4) never wins the combine.
		material.friction = 0f;
		material.bounciness = 0f;
		material.frictionCombine = PhysicsMaterialCombine2D.Minimum;
		EditorUtility.SetDirty(material);

		return material;
	}
}
