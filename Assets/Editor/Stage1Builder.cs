using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Builds the Stage 1 (Town) level in Stage_1.unity. Re-running it rebuilds the whole level.</summary>
public static class Stage1Builder
{
	private const string Art = "Assets/New assets/";
	private const string ScenePath = "Assets/Scenes/Stages/Stage_1.unity";
	private const float ZoneW = 36f;
	private const float ZoneH = 20.25f;
	private const float ZoneY = 6f;
	private const float BlockTop = 2.5f;
	private const float BlockScale = 0.5f;
	private const float PlankThickness = 0.5f;
	private const float EndLength = 40f;
	private const int GroundLayer = 8;

	private static readonly CultureInfo CI = CultureInfo.InvariantCulture;
	private static readonly StringBuilder s_log = new StringBuilder();
	private static readonly List<Vector2> s_groundRanges = new List<Vector2>();
	private static readonly Dictionary<string, Sprite> s_spriteCache = new Dictionary<string, Sprite>();

	private static Transform s_ground, s_plats, s_mech, s_zones, s_props, s_pits, s_tutorial, s_far;
	private static CameraFollow s_cam;
	private static EnemyBase s_zombie, s_ranger, s_tainted;
	private static Sprite s_island, s_plankS, s_plankL, s_groundTile, s_ui, s_knob, s_fill;
	private static CameraDivisionZone s_lastDivision;
	private static System.Random s_rng;
	private static float s_endX;
	private static int s_totalKills;

	private struct DivisionDef
	{
		public string Waves;
		public string Plats;
		public DivisionDef(string waves, string plats) { Waves = waves; Plats = plats; }
	}

	//Waves are split by | and enemies by + ; Z = Zombie, R = Ranger, T = Tainted. Platforms: B block, p small plank, P wide plank (x offset from the middle, @ top height).
	private static readonly DivisionDef[] Divisions =
	{
		new DivisionDef(null, ""),
		new DivisionDef("3Z|2Z", ""),
		new DivisionDef("2Z|1R+2Z", ""),
		new DivisionDef("2R|4Z", "p-9@2.5 p9@2.5"),
		new DivisionDef("3Z|2R+1Z", "B0 p-12@2.5 p12@2.5"),
		new DivisionDef("2Z+1R|2R+2Z", "B-5 B5 P0@5.0"),
		new DivisionDef("3Z|2R|2Z+1R", "B-12 B12 P-5@5.0 P5@5.0 p0@2.5"),
		new DivisionDef("2Z|1T|2R+2Z", "B-12 B12 p-4@2.5 p4@2.5"),
		new DivisionDef("3Z+1R|1T+3Z", "B-5 B5 P0@5.0 p-13@2.5 p13@2.5"),
		new DivisionDef("2R+2Z|1T+2R|2Z", "B-6 B6 P0@5.0 p-14@2.5 p14@2.5"),
		new DivisionDef("4Z|1T+2R|2T+1Z", "B-12 B12 p-4@2.5 p4@2.5 P0@5.0"),
		new DivisionDef("3Z+2R|1T+3Z|2T", "B-9 B9 p-3@2.5 p3@2.5 P0@5.0"),
		new DivisionDef("4Z+2R|2T|1T+2R+1Z", "B-11 B0 B11 P-6@5.0 P6@5.0"),
	};

	private static readonly float[] TransitionLength = { 34f, 60f, 70f, 70f, 64f, 66f, 60f, 70f, 78f, 78f, 76f, 90f };

	[MenuItem("Tools/Stage 1/Build Level")]
	public static void Build()
	{
		s_log.Clear();
		s_groundRanges.Clear();
		s_totalKills = 0;
		s_rng = new System.Random(20261220);

		var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
		if (!LoadAssets()) return;

		Cleanup(scene);
		var root = new GameObject("Stage 1 Level").transform;
		s_ground = Child(root, "Ground");
		s_plats = Child(root, "Platforms");
		s_mech = Child(root, "Mechanics");
		s_zones = Child(root, "Divisions and Transitions");
		s_props = Child(root, "Props");
		s_pits = Child(root, "Pits");
		s_tutorial = Child(root, "Tutorial");
		s_far = Child(root, "Far Background");
		s_cam = UnityEngine.Object.FindAnyObjectByType<CameraFollow>();

		BuildLayout();
		BuildScenery();
		SetupEnvironment();

		EditorSceneManager.MarkSceneDirty(scene);
		EditorSceneManager.SaveScene(scene);
		Debug.Log("Stage1Builder done: " + s_log);
	}

	// ------------------------------------------------------------------ setup

	private static bool LoadAssets()
	{
		s_island = SpriteOf("PLATFORMS/PLATEAU/FLOATING PLATFORM.png", "FLOATING PLATFORM_0");
		s_plankS = SpriteOf("PLATFORMS/PLATEAU/FLOATING PLATFORM 2.png", "FLOATING PLATFORM 2_2");
		s_plankL = SpriteOf("PLATFORMS/PLATEAU/FLOATING PLATFORM 2.png", "FLOATING PLATFORM 2_3");
		s_groundTile = SpriteOf("PLATFORMS/PLATEAU/LONG GROUND PLATFORM.png", "LONG GROUND PLATFORM_0");
		s_ui = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
		s_fill = AssetDatabase.LoadAssetAtPath<Sprite>(Art + "Stage 1/GroundFill.png");
		s_knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

		s_zombie = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Zombie.prefab").GetComponent<EnemyBase>();
		s_ranger = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Ranger.prefab").GetComponent<EnemyBase>();
		s_tainted = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemies/Tainted.prefab").GetComponent<EnemyBase>();

		bool ok = s_island != null && s_plankS != null && s_plankL != null && s_groundTile != null && s_ui != null && s_knob != null && s_zombie != null && s_ranger != null && s_tainted != null;
		if (!ok) Debug.LogError("Stage1Builder: a sprite or enemy prefab was not found.");
		return ok;
	}

	private static Sprite SpriteOf(string file, string subName = null)
	{
		string key = file + "|" + subName;
		if (s_spriteCache.TryGetValue(key, out Sprite cached)) return cached;

		Sprite best = null;
		float bestArea = -1f;
		foreach (UnityEngine.Object o in AssetDatabase.LoadAllAssetsAtPath(Art + file))
		{
			var s = o as Sprite;
			if (s == null) continue;

			if (subName != null)
			{
				if (s.name == subName) { best = s; break; }
				continue;
			}

			float area = s.rect.width * s.rect.height;
			if (area > bestArea) { bestArea = area; best = s; }
		}

		s_spriteCache[key] = best;
		return best;
	}

	private static void Cleanup(UnityEngine.SceneManagement.Scene scene)
	{
		foreach (GameObject go in scene.GetRootGameObjects())
		{
			if (go.name == "Platform" || go.name == "Stage 1 Level" || go.name == "Stage1Backdrop")
				UnityEngine.Object.DestroyImmediate(go);
		}
	}

	private static Transform Child(Transform parent, string name)
	{
		var t = new GameObject(name).transform;
		t.SetParent(parent, false);
		return t;
	}

	private static GameObject Node(string name, Transform parent, Vector3 pos)
	{
		var go = new GameObject(name);
		go.transform.SetParent(parent, false);
		go.transform.localPosition = pos;
		return go;
	}

	private static SpriteRenderer AddSprite(GameObject go, Sprite sprite, string layer, int order)
	{
		var sr = go.AddComponent<SpriteRenderer>();
		sr.sprite = sprite;
		sr.sortingLayerName = layer;
		sr.sortingOrder = order;
		return sr;
	}

	private static void Edit(Component c, Action<SerializedObject> apply)
	{
		var so = new SerializedObject(c);
		apply(so);
		so.ApplyModifiedPropertiesWithoutUndo();
	}

	// ------------------------------------------------------------------ layout

	private static void BuildLayout()
	{
		float x = 0f;
		for (int i = 0; i < Divisions.Length; i++)
		{
			BuildDivision(i + 1, x, Divisions[i]);
			x += ZoneW;

			if (i < TransitionLength.Length)
			{
				BuildTransition(i + 1, x, TransitionLength[i]);
				x += TransitionLength[i];
			}
		}

		s_endX = x;
		Ground(x, x + EndLength, 0f);
		var end = UnityEngine.Object.FindAnyObjectByType<LevelEndZone>();
		if (end != null)
		{
			end.transform.position = new Vector3(x + 30f, 0f, 0f);
			Edit(end, so => so.FindProperty("requiredClearedZone").objectReferenceValue = s_lastDivision);
		}

		var wall = Node("Left wall", s_ground, new Vector3(-1.5f, ZoneY, 0f));
		wall.layer = GroundLayer;
		wall.AddComponent<BoxCollider2D>().size = new Vector2(1f, 30f);
		var rightWall = Node("Right wall", s_ground, new Vector3(x + EndLength + 0.5f, ZoneY, 0f));
		rightWall.layer = GroundLayer;
		rightWall.AddComponent<BoxCollider2D>().size = new Vector2(1f, 30f);

		s_log.Append("stage length " + (x + EndLength).ToString("0") + " units, " + Divisions.Length + " wave divisions, " + TransitionLength.Length + " transitions, " + s_totalKills + " kills. ");
	}

	private static void BuildDivision(int n, float x0, DivisionDef def)
	{
		float cx = x0 + ZoneW / 2f;

		if (n == 1)
		{
			Ground(x0, x0 + 15f, 0f);
			Ground(x0 + 18.5f, x0 + 25f, 0f);
			Ground(x0 + 29.5f, x0 + 36f, 0f);
			Pit(x0 + 15f, x0 + 18.5f);
			Pit(x0 + 25f, x0 + 29.5f);
			Prompt("Prompt move", x0 + 1f, x0 + 11f, "<b>A</b> / <b>D</b> or the arrow keys   -   Move");
			Prompt("Prompt jump", x0 + 11f, x0 + 15f, "<b>Space</b>   -   Jump over the gap");
			Prompt("Prompt high jump", x0 + 19f, x0 + 25f, "Hold <b>Space</b> longer to jump higher");
		}
		else
		{
			Ground(x0, x0 + ZoneW, 0f);
		}

		var zone = Node("D" + n + (def.Waves == null ? " tutorial" : " wave"), s_zones, new Vector3(cx, ZoneY, 0f));
		var box = zone.AddComponent<BoxCollider2D>();
		box.isTrigger = true;
		box.size = new Vector2(ZoneW, ZoneH);
		var division = zone.AddComponent<CameraDivisionZone>();

		var barriers = Node("Barriers", zone.transform, Vector3.zero);
		foreach (float side in new[] { -1f, 1f })
		{
			var b = Node("Barrier", barriers.transform, new Vector3(side * 18.6f, 0f, 0f));
			b.layer = GroundLayer;
			b.AddComponent<BoxCollider2D>().size = new Vector2(1.2f, 26f);
			var sr = AddSprite(b, s_ui, "Closer Objects", 5);
			sr.drawMode = SpriteDrawMode.Sliced;
			sr.size = new Vector2(1.2f, 26f);
			sr.color = new Color(0.4f, 0.85f, 1f, 0.35f);
		}
		barriers.SetActive(false);

		var spawns = new List<Transform>();

		if (!string.IsNullOrEmpty(def.Plats))
		{
			int planksUsed = 0;
			foreach (string token in def.Plats.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
			{
				char kind = token[0];
				string rest = token.Substring(1);
				float top = kind == 'B' ? BlockTop : 2.5f;
				int at = rest.IndexOf('@');
				if (at >= 0)
				{
					top = float.Parse(rest.Substring(at + 1), CI);
					rest = rest.Substring(0, at);
				}

				float rx = float.Parse(rest, CI);
				if (kind == 'B')
				{
					Block(cx + rx, s_plats);
				}
				else
				{
					Plank(cx + rx, top, kind == 'P', s_plats, "Plank");
					if (planksUsed < 2) spawns.Add(Spawn(zone.transform, rx, top + 1.2f));
					planksUsed++;
				}
			}
		}

		// Ground spawns go on the nearest free floor to each edge (never inside or under a block or plank).
		Physics2D.SyncTransforms();
		spawns.Insert(0, Spawn(zone.transform, -FreeGroundOffset(cx, -1f), 1f));
		spawns.Insert(1, Spawn(zone.transform, FreeGroundOffset(cx, 1f), 1f));

		Edit(division, so =>
		{
			so.FindProperty("cam").objectReferenceValue = s_cam;

			var lockObjects = so.FindProperty("activateWhileLocked");
			lockObjects.arraySize = 1;
			lockObjects.GetArrayElementAtIndex(0).objectReferenceValue = barriers;

			var spawnProp = so.FindProperty("spawnPoints");
			spawnProp.arraySize = spawns.Count;
			for (int i = 0; i < spawns.Count; i++) spawnProp.GetArrayElementAtIndex(i).objectReferenceValue = spawns[i];

			if (def.Waves == null) return;

			string[] waveDefs = def.Waves.Split('|');
			var waves = so.FindProperty("waves");
			waves.arraySize = waveDefs.Length;
			for (int w = 0; w < waveDefs.Length; w++)
			{
				string[] entries = waveDefs[w].Split('+');
				SerializedProperty wave = waves.GetArrayElementAtIndex(w);
				wave.FindPropertyRelative("label").stringValue = "Wave " + (w + 1);
				wave.FindPropertyRelative("delayBeforeWave").floatValue = w == 0 ? 1.5f : 2f;

				SerializedProperty list = wave.FindPropertyRelative("enemies");
				list.arraySize = entries.Length;
				for (int e = 0; e < entries.Length; e++)
				{
					string entry = entries[e];
					int count = int.Parse(entry.Substring(0, entry.Length - 1), CI);
					char type = entry[entry.Length - 1];
					SerializedProperty item = list.GetArrayElementAtIndex(e);
					item.FindPropertyRelative("prefab").objectReferenceValue = type == 'Z' ? s_zombie : type == 'R' ? s_ranger : s_tainted;
					item.FindPropertyRelative("count").intValue = count;
					item.FindPropertyRelative("delayBetweenSpawns").floatValue = 0.6f;
					s_totalKills += count;
				}
			}
		});

		if (n == 2) Prompt("Prompt shoot", x0, x0 + ZoneW, "<b>Left Click</b> or <b>Left Ctrl</b>   -   Shoot toward your mouse\nDefeat every enemy to open the way");
		s_lastDivision = division;
	}

	/// <summary>Distance from the division's middle to the free floor closest to the edge on one side (room for the widest body).</summary>
	private static float FreeGroundOffset(float cx, float side)
	{
		for (float d = 16.5f; d >= 5f; d -= 0.5f)
		{
			if (Physics2D.OverlapBox(new Vector2(cx + side * d, 1.6f), new Vector2(3.4f, 2.9f), 0f, 1 << GroundLayer) == null) return d;
		}
		Debug.LogWarning("Stage1Builder: no free floor for a spawn near x=" + cx);
		return 16.5f;
	}

	private static Transform Spawn(Transform zone, float relX, float worldY)
	{
		var s = Node("Spawn point", zone, new Vector3(relX, worldY - ZoneY, 0f));
		return s.transform;
	}

	private static void BuildTransition(int n, float t0, float length)
	{
		var zone = Node("T" + n + " transition", s_zones, new Vector3(t0 + length / 2f, ZoneY, 0f));
		var box = zone.AddComponent<BoxCollider2D>();
		box.isTrigger = true;
		box.size = new Vector2(length, ZoneH);
		var tz = zone.AddComponent<CameraTransitionZone>();
		Edit(tz, so => so.FindProperty("cam").objectReferenceValue = s_cam);

		switch (n)
		{
			case 1: //Street: one gap, the tutorial carries on
				Ground(t0, t0 + 11f, 0f);
				Ground(t0 + 16f, t0 + length, 0f);
				Pit(t0 + 11f, t0 + 16f);
				break;

			case 2: //Rooftop hop: a staircase of planks over a pit
				Ground(t0, t0 + 6f, 0f);
				Ground(t0 + 46f, t0 + length, 0f);
				Pit(t0 + 6f, t0 + 46f);
				float[] steps = { 2.0f, 3.8f, 5.6f, 7.4f, 5.6f, 3.8f, 2.0f };
				for (int i = 0; i < steps.Length; i++) Plank(t0 + 10f + i * 5f, steps[i], false, s_plats, "Step");
				break;

			case 3: //Ferry: two moving platforms
				Ground(t0, t0 + 8f, 0f);
				Ground(t0 + 38f, t0 + 46f, 0f);
				Pit(t0 + 8f, t0 + 38f);
				Pit(t0 + 46f, t0 + length);
				Moving(t0 + 12f, 0f, true, new Vector2(22f, 0f), 4f, 0f);
				Moving(t0 + 50f, 0f, true, new Vector2(16f, 0f), 4f, 0f);
				break;

			case 4: //Crumbling bridge
				Ground(t0, t0 + 8f, 0f);
				Ground(t0 + 56f, t0 + length, 0f);
				Pit(t0 + 8f, t0 + 56f);
				for (int i = 0; i < 6; i++) Crumble(t0 + 12f + i * 8f, 0f, true, 0.8f);
				break;

			case 5: //Elevator up the cliff, planks back down
				Ground(t0, t0 + 8f, 0f);
				Ground(t0 + 14f, t0 + 50f, 9f);
				Pit(t0 + 8f, t0 + 14f);
				Pit(t0 + 50f, t0 + length);
				Moving(t0 + 11f, 0f, true, new Vector2(0f, 9f), 2.5f, 0f);
				Plank(t0 + 54f, 6.8f, false, s_plats, "Step");
				Plank(t0 + 58.5f, 4.6f, false, s_plats, "Step");
				Plank(t0 + 62f, 2.4f, false, s_plats, "Step");
				break;

			case 6: //Bounce awnings over a pit
				Ground(t0, t0 + 8f, 0f);
				Ground(t0 + 58f, t0 + length, 0f);
				Pit(t0 + 8f, t0 + 58f);
				foreach (float px in new[] { 15f, 26f, 37f, 48f }) Bounce(t0 + px, 2.0f);
				break;

			case 7: //Midway shrine: the Heal pickup
				Ground(t0, t0 + length, 0f);
				Shrine(t0 + 30f);
				Prompt("Prompt shrine", t0 + 16f, t0 + 27f, "Something glows up ahead   -   walk into the light");
				break;

			case 8: //Falling signs
				Ground(t0, t0 + length, 0f);
				foreach (float sx in new[] { 12f, 26f, 40f, 54f }) Sign(t0 + sx, 9.5f);
				Block(t0 + 33f, s_plats);
				Block(t0 + 47f, s_plats);
				break;

			case 9: //Ferry, then a lift, then planks back down
				Ground(t0, t0 + 8f, 0f);
				Ground(t0 + 38f, t0 + 46f, 0f);
				Ground(t0 + 53f, t0 + 62f, 7f);
				Pit(t0 + 8f, t0 + 38f);
				Pit(t0 + 46f, t0 + 53f);
				Pit(t0 + 62f, t0 + length);
				Moving(t0 + 12f, 0f, true, new Vector2(22f, 0f), 4f, 0f);
				Moving(t0 + 50f, 0f, true, new Vector2(0f, 7f), 2.5f, 0f);
				Plank(t0 + 66f, 5.2f, false, s_plats, "Step");
				Plank(t0 + 70f, 3.4f, false, s_plats, "Step");
				Plank(t0 + 74f, 1.6f, false, s_plats, "Step");
				break;

			case 10: //Blinking platforms
				Ground(t0, t0 + 8f, 0f);
				Ground(t0 + 70f, t0 + length, 0f);
				Pit(t0 + 8f, t0 + 70f);
				for (int i = 0; i < 10; i++) Timed(t0 + 13f + i * 6f, i % 2 == 0 ? 0.8f : 2.2f, false, i * 0.7f, 1.8f, 1.2f);
				break;

			case 11: //Fast crumbling run
				Ground(t0, t0 + 6f, 0f);
				Ground(t0 + 70f, t0 + length, 0f);
				Pit(t0 + 6f, t0 + 70f);
				for (int i = 0; i < 14; i++) Crumble(t0 + 9f + i * 4.5f, i % 2 == 0 ? 0f : 1.2f, false, 0.5f);
				break;

			case 12: //Final gauntlet: a bit of everything
				Ground(t0, t0 + 6f, 0f);
				Ground(t0 + 32f, t0 + 38f, 0f);
				Ground(t0 + 62f, t0 + 68f, 0f);
				Ground(t0 + 84f, t0 + length, 0f);
				Pit(t0 + 6f, t0 + 32f);
				Pit(t0 + 38f, t0 + 62f);
				Pit(t0 + 68f, t0 + 84f);
				Moving(t0 + 10f, 0f, true, new Vector2(18f, 0f), 4.5f, 0f);
				Sign(t0 + 35f, 9.5f);
				for (int i = 0; i < 3; i++) Crumble(t0 + 42f + i * 8f, 0f, true, 0.7f);
				Sign(t0 + 65f, 9.5f);
				Timed(t0 + 72f, 1.0f, false, 0f, 1.6f, 1.4f);
				Timed(t0 + 78f, 1.0f, false, 0.9f, 1.6f, 1.4f);
				break;
		}
	}

	// ------------------------------------------------------------------ building blocks

	private static void Ground(float a, float b, float top)
	{
		float len = b - a;
		var go = Node("Ground " + a.ToString("0"), s_ground, new Vector3((a + b) / 2f, top, 0f));
		go.layer = GroundLayer;

		float depth = top + 8f;
		var box = go.AddComponent<BoxCollider2D>();
		box.size = new Vector2(len + 0.2f, depth);
		box.offset = new Vector2(0f, -depth / 2f);

		float tileW = s_groundTile.bounds.size.x;
		float tileH = s_groundTile.bounds.size.y;
		const float seamOverlap = 1.6f; // each tile reaches this far into its neighbour, so no gap can show
		int count = Mathf.Max(1, Mathf.RoundToInt(len / (tileW - 2f)));
		float step = len / count;
		for (int i = 0; i < count; i++)
		{
			float left = -len / 2f + step * i - (i > 0 ? seamOverlap : 0f);
			float right = -len / 2f + step * (i + 1) + (i < count - 1 ? seamOverlap : 0f);
			var tile = Node("Tile", go.transform, new Vector3((left + right) / 2f, -0.42f * tileH, 0f));
			tile.transform.localScale = new Vector3((right - left) / tileW, 1f, 1f);
			AddSprite(tile, s_groundTile, "Ground", 0);
		}

		// Solid dark fill behind the tiles: shows through any seam and covers the empty space under the ground.
		if (s_fill != null && len > 4f)
		{
			float fillTop = -3f, fillDepth = 40f;
			var fill = Node("Fill", go.transform, new Vector3(0f, fillTop - fillDepth / 2f, 0f));
			var fsr = AddSprite(fill, s_fill, "Ground", -1);
			fsr.drawMode = SpriteDrawMode.Tiled;
			fsr.size = new Vector2(len - 2f, fillDepth);
		}

		if (top == 0f) s_groundRanges.Add(new Vector2(a, b));
	}

	private static void Block(float cx, Transform parent)
	{
		Vector2 size = s_island.bounds.size;
		float h = size.y * BlockScale;
		float solidDepth = 0.92f * h;

		var go = Node("Block", parent, new Vector3(cx, BlockTop, 0f));
		go.layer = GroundLayer;
		var box = go.AddComponent<BoxCollider2D>();
		box.size = new Vector2(size.x * BlockScale * 0.9f, solidDepth);
		box.offset = new Vector2(0f, -solidDepth / 2f);

		var vis = Node("Visual", go.transform, new Vector3(0f, -0.42f * h, 0f));
		vis.transform.localScale = new Vector3(BlockScale, BlockScale, 1f);
		AddSprite(vis, s_island, "Ground", 1);
	}

	private static GameObject Plank(float cx, float top, bool wide, Transform parent, string name)
	{
		Vector2 size = s_island.bounds.size;
		float sx = wide ? 0.5f : 0.28f;
		float sy = 0.2f;
		float w = size.x * sx;
		float h = size.y * sy;

		var go = Node(name, parent, new Vector3(cx, top, 0f));
		go.layer = GroundLayer;
		var box = go.AddComponent<BoxCollider2D>();
		box.size = new Vector2(w * 0.9f, PlankThickness);
		box.offset = new Vector2(0f, -PlankThickness / 2f);

		var vis = Node("Visual", go.transform, new Vector3(0f, -0.42f * h, 0f));
		vis.transform.localScale = new Vector3(sx, sy, 1f);
		AddSprite(vis, s_island, "Ground", 1);
		return go;
	}

	private static void Moving(float cx, float top, bool wide, Vector2 travel, float speed, float start)
	{
		GameObject go = Plank(cx, top, wide, s_mech, "Moving platform");
		var rb = go.AddComponent<Rigidbody2D>();
		rb.bodyType = RigidbodyType2D.Kinematic;
		var mp = go.AddComponent<MovingPlatform>();
		Edit(mp, so =>
		{
			so.FindProperty("travel").vector2Value = travel;
			so.FindProperty("speed").floatValue = speed;
			so.FindProperty("pauseAtEnds").floatValue = 1f;
			so.FindProperty("startProgress").floatValue = start;
		});
	}

	private static void Crumble(float cx, float top, bool wide, float delay)
	{
		GameObject go = Plank(cx, top, wide, s_mech, "Crumbling platform");
		var cp = go.AddComponent<CrumblingPlatform>();
		Edit(cp, so => so.FindProperty("crumbleDelay").floatValue = delay);
		go.GetComponentInChildren<SpriteRenderer>().color = new Color(0.85f, 0.7f, 0.6f, 1f);
	}

	private static void Timed(float cx, float top, bool wide, float phase, float solid, float gone)
	{
		GameObject go = Plank(cx, top, wide, s_mech, "Timed platform");
		var tp = go.AddComponent<TimedPlatform>();
		Edit(tp, so =>
		{
			so.FindProperty("solidTime").floatValue = solid;
			so.FindProperty("goneTime").floatValue = gone;
			so.FindProperty("phaseSeconds").floatValue = phase;
		});
		go.GetComponentInChildren<SpriteRenderer>().color = new Color(0.75f, 0.9f, 1f, 1f);
	}

	private static void Bounce(float cx, float top)
	{
		var go = Node("Bounce awning", s_mech, new Vector3(cx, top, 0f));
		go.layer = GroundLayer;
		var box = go.AddComponent<BoxCollider2D>();
		box.size = new Vector2(3f, 0.6f);
		box.offset = new Vector2(0f, -0.3f);
		var bp = go.AddComponent<BouncePad>();
		Edit(bp, so => so.FindProperty("bounceSpeed").floatValue = 17f);

		var vis = Node("Visual", go.transform, new Vector3(0f, -0.3f, 0f));
		var sr = AddSprite(vis, s_ui, "Ground", 2);
		sr.drawMode = SpriteDrawMode.Sliced;
		sr.size = new Vector2(3f, 0.6f);
		sr.color = new Color(1f, 0.35f, 0.5f, 1f);
	}

	private static void Sign(float cx, float y)
	{
		var go = Node("Falling sign", s_mech, new Vector3(cx, y, 0f));
		var box = go.AddComponent<BoxCollider2D>();
		box.isTrigger = true;
		box.size = new Vector2(2.4f, 1.2f);
		var hazard = go.AddComponent<FallingHazard>();
		Edit(hazard, so =>
		{
			so.FindProperty("groundMask").FindPropertyRelative("m_Bits").intValue = 1 << GroundLayer;
			so.FindProperty("damage").intValue = 10;
		});

		var sr = AddSprite(go, s_ui, "Closer Objects", 1);
		sr.drawMode = SpriteDrawMode.Sliced;
		sr.size = new Vector2(2.6f, 1.4f);
		sr.color = new Color(0.55f, 0.32f, 0.15f, 1f);
	}

	private static void Pit(float a, float b)
	{
		var go = Node("Pit", s_pits, new Vector3((a + b) / 2f, -14f, 0f));
		var box = go.AddComponent<BoxCollider2D>();
		box.isTrigger = true;
		box.size = new Vector2(b - a + 4f, 6f);
		go.AddComponent<PitZone>();
	}

	private static void Prompt(string name, float x0, float x1, string message)
	{
		var go = Node(name, s_tutorial, new Vector3((x0 + x1) / 2f, ZoneY, 0f));
		var box = go.AddComponent<BoxCollider2D>();
		box.isTrigger = true;
		box.size = new Vector2(x1 - x0, ZoneH);
		var prompt = go.AddComponent<TutorialPrompt>();
		Edit(prompt, so => so.FindProperty("message").stringValue = message);
	}

	private static void Shrine(float x)
	{
		var orb = Node("Heal light", s_mech, new Vector3(x, 3.2f, 0f));
		orb.transform.localScale = new Vector3(2f, 2f, 1f);
		var sr = AddSprite(orb, s_knob, "Closer Objects", 3);
		sr.color = new Color(1f, 0.92f, 0.45f, 0.9f);

		var zone = Node("Heal pickup", s_mech, new Vector3(x, 4f, 0f));
		var box = zone.AddComponent<BoxCollider2D>();
		box.isTrigger = true;
		box.size = new Vector2(3f, 8f);
		var pickup = zone.AddComponent<SkillPickupZone>();
		Edit(pickup, so =>
		{
			so.FindProperty("skill").enumValueIndex = (int)SkillId.Heal;
			so.FindProperty("acquireAtLevelStart").boolValue = false;
			so.FindProperty("popupTitle").stringValue = "Heal learned!";
			so.FindProperty("popupBody").stringValue = "You found your first spell.\n\nPress <b>Q</b>: time slows down.\nHold <b>Left Click</b> and draw a <b>square</b>, then let go to cast Heal.\nPress <b>Q</b> again to cancel.\n\nHeal restores health, then needs time to recharge.";
		});
	}

	// ------------------------------------------------------------------ scenery

	private static void BuildScenery()
	{
		float total = s_endX + EndLength;

		Sprite hills = SpriteOf("Stage 1/Hills 1.png", "Hills 1_1");
		if (hills != null)
		{
			for (float x = 0f; x < total + 70f; x += 66f)
			{
				var h = Node("Hills", s_far, new Vector3(x, -hills.bounds.min.y - 2f, 0f));
				var sr = AddSprite(h, hills, "Lower Background", 0);
				sr.color = new Color(0.88f, 0.94f, 1f, 1f);
			}
		}

		string[] clouds = { "Stage 1/Cloud 1.png", "Stage 1/Cloud 2.png", "Stage 1/Cloud 3.png" };
		for (float x = -10f; x < total + 20f; x += 34f)
		{
			Sprite cloud = SpriteOf(clouds[s_rng.Next(clouds.Length)]);
			if (cloud == null) continue;

			float scale = 0.7f + (float)s_rng.NextDouble() * 0.4f;
			var c = Node("Cloud", s_far, new Vector3(x + (float)s_rng.NextDouble() * 20f, 11f + (float)s_rng.NextDouble() * 6f, 0f));
			c.transform.localScale = new Vector3(scale, scale, 1f);
			AddSprite(c, cloud, "Background", s_rng.Next(5));
		}

		foreach (Vector2 range in s_groundRanges)
		{
			if (range.y - range.x < 14f) continue;

			float x = range.x + 6f + (float)s_rng.NextDouble() * 6f;
			while (x < range.y - 6f)
			{
				Prop(x);
				x += 11f + (float)s_rng.NextDouble() * 9f;
			}
		}
	}

	private static void Prop(float x)
	{
		double r = s_rng.NextDouble();
		string file;
		float scale;
		int order;
		if (r < 0.18) { file = "Stage 1/House.png"; scale = 1f; order = 0; }
		else if (r < 0.30) { file = "Stage 1/House 2.png"; scale = 1f; order = 0; }
		else if (r < 0.48) { file = "Stage 1/Tree " + (s_rng.Next(3) + 1) + ".png"; scale = 0.9f; order = 1; }
		else if (r < 0.60) { file = "Stage 1/Lamp post.png"; scale = 0.6f; order = 2; }
		else if (r < 0.72) { file = "Stage 1/Fence.png"; scale = 0.9f; order = 3; }
		else { file = s_rng.Next(2) == 0 ? "Stage 1/Bush 1.png" : "Stage 1/Bush 2.png"; scale = 0.5f; order = 4; }

		Sprite sprite = SpriteOf(file);
		if (sprite == null) return;

		var go = Node(System.IO.Path.GetFileNameWithoutExtension(file), s_props, new Vector3(x, -sprite.bounds.min.y * scale - 0.3f, 0f));
		go.transform.localScale = new Vector3(scale, scale, 1f);
		AddSprite(go, sprite, "Background objects", order);
	}

	private static void SetupEnvironment()
	{
		GameObject env = GameObject.Find("Main function/environment");
		if (env != null)
		{
			foreach (string child in new[] { "Background", "Foreground" })
			{
				Transform t = env.transform.Find(child);
				if (t != null) t.gameObject.SetActive(false);
			}
		}

		Sprite sky = SpriteOf("Stage 1/Background.png");
		if (sky != null)
		{
			var backdrop = new GameObject("Stage1Backdrop");
			AddSprite(backdrop, sky, "Default", -32000);
			backdrop.AddComponent<CameraBackdrop>();
		}

		GameObject player = GameObject.Find("Main function/Player");
		if (player != null) player.transform.position = new Vector3(4f, 3f, 0f);
	}
}
