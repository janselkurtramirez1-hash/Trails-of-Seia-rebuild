using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Menu: Tools/Build Enemy Test Arena. Builds Assets/Scenes/EnemyTestArena.unity: a flat floor (with a GroundVisual copy for
/// the Mound tile ripple), the player prefab, a ScreenWipe, a RunStatsTracker, a ResultsScreen and one CameraDivisionZone wave
/// per enemy in a row, plus a transition zone and an end zone. Everything is a normal scene object the designer can edit.
/// Run Tools/Build Enemy Prefabs and Tools/Build Level and UI Prefabs first.
/// </summary>
public static class ArenaSceneBuilder
{
	private const string scenePath = "Assets/Scenes/EnemyTestArena.unity"; //Scene asset
	private const string playerPrefabPath = "Assets/Prefabs/Main function.prefab"; //Player, camera, UI and managers
	private const string tilePath = "Assets/Prefabs/Level/ArenaTile.asset"; //Floor tile
	private const int floorLengthTiles = 360; //Floor length in tiles
	private const int floorRows = 3; //Floor thickness in tiles
	private const float floorTopY = -4f; //World height of the floor surface
	private const float startX = -6f; //Player start

	private struct ArenaFight
	{
		public string label;
		public string prefabPath;
		public int count;

		public ArenaFight(string label, string prefabPath, int count)
		{
			this.label = label;
			this.prefabPath = prefabPath;
			this.count = count;
		}
	}

	[MenuItem("Tools/Build Enemy Test Arena")]
	public static void Build()
	{
		var fights = new List<ArenaFight>
		{
			new ArenaFight("Glop", "Assets/Prefabs/Enemies/Glop.prefab", 1),
			new ArenaFight("Raven flock", "Assets/Prefabs/Enemies/Raven.prefab", 3),
			new ArenaFight("Tainted", "Assets/Prefabs/Enemies/Tainted.prefab", 1),
			new ArenaFight("Mound", "Assets/Prefabs/Enemies/Mound.prefab", 1),
			new ArenaFight("Blazard Plateau", "Assets/Prefabs/Enemies/Blazard_Plateau.prefab", 1),
			new ArenaFight("Blazard Suburbs", "Assets/Prefabs/Enemies/Blazard_Suburbs.prefab", 1)
		};

		BuilderUtil.EnsureFolder("Assets/Scenes");
		EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

		// Player, camera, UI and managers.
		GameObject playerRoot = (GameObject)PrefabUtility.InstantiatePrefab(BuilderUtil.LoadPrefab(playerPrefabPath));
		var cameraFollow = playerRoot.GetComponentInChildren<CameraFollow>();
		Camera camera = playerRoot.GetComponentInChildren<Camera>();
		GameObject player = FindPlayer(playerRoot);
		if (player != null) player.transform.position = new Vector3(startX, floorTopY + 2f, 0f);

		float viewHeight = camera != null && camera.orthographic ? camera.orthographicSize * 2f : 12f;
		float viewWidth = viewHeight * 16f / 9f;

		BuildFloor();

		// Screen wipe, stats tracker, results screen.
		InstantiatePrefab("Assets/Prefabs/UI/ScreenWipe.prefab", Vector3.zero);
		InstantiatePrefab("Assets/Prefabs/Level/RunStatsTracker.prefab", Vector3.zero);
		GameObject results = InstantiatePrefab("Assets/Prefabs/UI/ResultsScreen.prefab", Vector3.zero);
		InstantiatePrefab("Assets/Prefabs/UI/BossHealthBar.prefab", Vector3.zero);

		// Start zone, one zone per fight, then the end zone.
		CameraDivisionZone startZone = BuildZone("Division_Start", 0, viewWidth, viewHeight, cameraFollow, null, 0);
		var fightZones = new List<CameraDivisionZone>();
		for (int i = 0; i < fights.Count; i++)
		{
			var prefab = BuilderUtil.LoadPrefab(fights[i].prefabPath);
			fightZones.Add(BuildZone("Division_" + fights[i].label, i + 1, viewWidth, viewHeight, cameraFollow, prefab, fights[i].count, fights[i].label));
		}
		CameraDivisionZone endZone = BuildZone("Division_End", fights.Count + 1, viewWidth, viewHeight, cameraFollow, null, 0);

		if (cameraFollow != null) BuilderUtil.SetObject(cameraFollow, "startingDivision", startZone);

		// Transition zone at the right side of the start area, teleporting into the first fight zone.
		float firstFightCentre = ZoneCentreX(1, viewWidth);
		GameObject destination = InstantiatePrefab("Assets/Prefabs/Level/TransitionDestination.prefab", new Vector3(firstFightCentre - viewWidth * 0.35f, floorTopY + 1.5f, 0f));
		destination.name = "TransitionDestination_Glop";
		GameObject transition = InstantiatePrefab("Assets/Prefabs/Level/AreaTransitionZone.prefab", new Vector3(ZoneCentreX(0, viewWidth) + viewWidth * 0.35f, floorTopY, 0f));
		var transitionZone = transition.GetComponent<AreaTransitionZone>();
		BuilderUtil.SetEnum(transitionZone, "mode", (int)AreaTransitionMode.TeleportWithinScene);
		BuilderUtil.SetObject(transitionZone, "destination", destination.transform);
		BuilderUtil.SetObject(transitionZone, "destinationZone", fightZones[0]);

		// End zone: unlocked when the last fight is cleared, final area.
		GameObject end = InstantiatePrefab("Assets/Prefabs/Level/LevelEndZone.prefab", new Vector3(ZoneCentreX(fights.Count + 1, viewWidth), floorTopY, 0f));
		var endComponent = end.GetComponent<LevelEndZone>();
		BuilderUtil.SetObject(endComponent, "resultsScreen", results.GetComponent<ResultsScreen>());
		BuilderUtil.SetObject(endComponent, "requiredClearedZone", fightZones[fightZones.Count - 1]);
		BuilderUtil.SetBool(endComponent, "isFinalArea", true);

		EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(), scenePath);
		AddSceneToBuildSettings(scenePath);
		Debug.Log("Built " + scenePath + " (" + endZone.name + " is the last zone).");
	}

	private static GameObject FindPlayer(GameObject root)
	{
		foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
		{
			if (child.CompareTag("Player")) return child.gameObject;
		}
		return null;
	}

	private static GameObject InstantiatePrefab(string path, Vector3 position)
	{
		var instance = (GameObject)PrefabUtility.InstantiatePrefab(BuilderUtil.LoadPrefab(path));
		instance.transform.position = position;
		return instance;
	}

	private static float ZoneCentreX(int index, float viewWidth)
	{
		return startX + 2f + index * viewWidth;
	}

	/// <summary>One 16:9 division the size of the camera view, with an optional single-prefab wave.</summary>
	private static CameraDivisionZone BuildZone(string zoneName, int index, float width, float height, CameraFollow cameraFollow, GameObject enemyPrefab, int count, string waveLabel = "Wave")
	{
		var go = new GameObject(zoneName);
		go.transform.position = new Vector3(ZoneCentreX(index, width), floorTopY + height * 0.4f, 0f);

		var box = go.AddComponent<BoxCollider2D>();
		box.isTrigger = true;
		box.size = new Vector2(width, height);

		var zone = go.AddComponent<CameraDivisionZone>();
		if (cameraFollow != null) BuilderUtil.SetObject(zone, "cam", cameraFollow);

		if (enemyPrefab != null)
		{
			var so = new SerializedObject(zone);
			SerializedProperty waves = so.FindProperty("waves");
			waves.arraySize = 1;
			SerializedProperty wave = waves.GetArrayElementAtIndex(0);
			wave.FindPropertyRelative("label").stringValue = waveLabel;
			wave.FindPropertyRelative("delayBeforeWave").floatValue = 1f;

			SerializedProperty enemies = wave.FindPropertyRelative("enemies");
			enemies.arraySize = 1;
			SerializedProperty entry = enemies.GetArrayElementAtIndex(0);
			entry.FindPropertyRelative("prefab").objectReferenceValue = enemyPrefab.GetComponent<EnemyBase>();
			entry.FindPropertyRelative("count").intValue = count;
			entry.FindPropertyRelative("delayBetweenSpawns").floatValue = 0.6f;
			so.ApplyModifiedPropertiesWithoutUndo();
		}

		return zone;
	}

	/// <summary>Floor tilemap with a collider, plus a GroundVisual copy (no collider) for the Mound tile ripple.</summary>
	private static void BuildFloor()
	{
		var tile = AssetDatabase.LoadAssetAtPath<Tile>(tilePath);
		if (tile == null)
		{
			tile = ScriptableObject.CreateInstance<Tile>();
			tile.sprite = BuilderUtil.GetSprite("Square");
			tile.color = new Color(0.35f, 0.38f, 0.45f, 1f);
			tile.colliderType = Tile.ColliderType.Grid;
			AssetDatabase.CreateAsset(tile, tilePath);
		}

		var grid = new GameObject("ArenaGrid");
		grid.AddComponent<Grid>();

		var ground = new GameObject("Ground");
		ground.transform.SetParent(grid.transform, false);
		ground.layer = LayerMask.NameToLayer(BuilderUtil.GroundLayerName);
		var groundMap = ground.AddComponent<Tilemap>();
		var groundRenderer = ground.AddComponent<TilemapRenderer>();
		groundRenderer.sortingLayerName = "Ground";
		groundRenderer.sortingOrder = 0;

		var body = ground.AddComponent<Rigidbody2D>();
		body.bodyType = RigidbodyType2D.Static;
		var tileCollider = ground.AddComponent<TilemapCollider2D>();
		var composite = ground.AddComponent<CompositeCollider2D>();
		tileCollider.compositeOperation = Collider2D.CompositeOperation.Merge;
		composite.geometryType = CompositeCollider2D.GeometryType.Polygons;

		// GroundVisual: same tiles, no colliders, a little above the real ground. The Mound ripple lifts these copies.
		var visual = new GameObject("GroundVisual");
		visual.transform.SetParent(ground.transform, false);
		var visualMap = visual.AddComponent<Tilemap>();
		var visualRenderer = visual.AddComponent<TilemapRenderer>();
		visualRenderer.sortingLayerName = "Ground";
		visualRenderer.sortingOrder = 1;
		var ripple = visual.AddComponent<TileRippleEffect>();
		BuilderUtil.SetObject(ripple, "visualMap", visualMap);

		int bottomY = Mathf.RoundToInt(floorTopY) - floorRows;
		int fromX = -20;
		int toX = floorLengthTiles - 20;
		var positions = new Vector3Int[(toX - fromX) * floorRows];
		var tiles = new TileBase[positions.Length];
		int index = 0;
		for (int x = fromX; x < toX; x++)
		{
			for (int row = 0; row < floorRows; row++)
			{
				positions[index] = new Vector3Int(x, bottomY + row, 0);
				tiles[index] = tile;
				index++;
			}
		}

		groundMap.SetTiles(positions, tiles);
		visualMap.SetTiles(positions, tiles);
	}

	private static void AddSceneToBuildSettings(string path)
	{
		var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
		foreach (var scene in scenes)
			if (scene.path == path) return;

		scenes.Add(new EditorBuildSettingsScene(path, true));
		EditorBuildSettings.scenes = scenes.ToArray();
	}
}
