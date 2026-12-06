using System;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Shared helpers for the prefab builder menu scripts (Tools/Build Enemy Prefabs, Tools/Build Level Prefabs, ...):
/// folders, placeholder sprites made from code, child objects, serialized field setters and saving prefab assets.
/// </summary>
public static class BuilderUtil
{
	public const string PlaceholderFolder = "Assets/Sprites/Placeholder"; //Folder of the generated shape sprites
	public const string UiSpriteFolder = "Assets/Sprites/UI"; //Folder of the generated UI textures
	public const string PrefabRoot = "Assets/Prefabs"; //Root of all prefab folders
	public const string EnemySortingLayer = "Enemy"; //Sorting layer of enemy visuals
	public const string EnemyLayerName = "Enemy"; //Physics layer of enemies
	public const string GroundLayerName = "Ground"; //Physics layer of the floor
	public const string EnemyTag = "Enemy"; //Tag of enemies

	private const string spriteLitDefaultGuid = "a97c105638bdf8b4a8650670310a4cd3"; //URP Sprite-Lit-Default, the material the Zombie uses
	private const string particleMaterialPath = "Assets/Essential 2D Particle FX/URP Compatible/URP Materials/particle URP.mat"; //Particle material that works in URP
	private const string enemyPhysicsMaterialPath = "Assets/Materials/PlayerMat.physicsMaterial2D"; //Friction-free physics material
	private const string lineMaterialPath = "Assets/Materials/EnemyLine.mat"; //Material for the dive line

	// ------------------------------------------------------------------ folders and saving

	/// <summary>Creates a folder (and its parents) when it does not exist yet.</summary>
	public static void EnsureFolder(string path)
	{
		if (AssetDatabase.IsValidFolder(path)) return;

		string parent = Path.GetDirectoryName(path).Replace('\\', '/');
		EnsureFolder(parent);
		AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
	}

	/// <summary>Saves a scene object as a prefab asset, destroys the scene object and returns the asset.</summary>
	public static GameObject SavePrefab(GameObject root, string path)
	{
		EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
		GameObject asset = PrefabUtility.SaveAsPrefabAsset(root, path);
		UnityEngine.Object.DestroyImmediate(root);
		Debug.Log("Saved prefab: " + path);
		return asset;
	}

	/// <summary>Loads a prefab asset by path.</summary>
	public static GameObject LoadPrefab(string path)
	{
		var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
		if (asset == null) Debug.LogWarning("Prefab not found: " + path);
		return asset;
	}

	// ------------------------------------------------------------------ hierarchy

	/// <summary>Creates a child object with a local position.</summary>
	public static GameObject NewChild(Transform parent, string childName, Vector3 localPosition)
	{
		var child = new GameObject(childName);
		child.transform.SetParent(parent, false);
		child.transform.localPosition = localPosition;
		return child;
	}

	/// <summary>Adds a SpriteRenderer using one of the generated shapes (Square, Circle, Capsule, Triangle, RoundedSquare).</summary>
	public static SpriteRenderer AddSprite(GameObject target, string spriteName, Color color, int sortingOrder, string sortingLayer = EnemySortingLayer)
	{
		var renderer = target.AddComponent<SpriteRenderer>();
		renderer.sprite = GetSprite(spriteName);
		renderer.color = color;
		renderer.sortingLayerName = sortingLayer;
		renderer.sortingOrder = sortingOrder;

		var material = LoadSpriteMaterial();
		if (material != null) renderer.sharedMaterial = material;
		return renderer;
	}

	/// <summary>Creates a child that is just one shape: a coloured sprite with a position, scale and rotation.</summary>
	public static SpriteRenderer AddShape(Transform parent, string childName, string spriteName, Color color, Vector3 localPosition, Vector3 localScale, int sortingOrder, float rotationZ = 0f)
	{
		GameObject child = NewChild(parent, childName, localPosition);
		child.transform.localScale = localScale;
		child.transform.localRotation = Quaternion.Euler(0f, 0f, rotationZ);
		return AddSprite(child, spriteName, color, sortingOrder);
	}

	/// <summary>Adds a ring-shaped LineRenderer + AttackTelegraph child for the windup indicator.</summary>
	public static AttackTelegraph AddTelegraph(Transform parent)
	{
		GameObject child = NewChild(parent, "Telegraph", Vector3.zero);
		var line = child.AddComponent<LineRenderer>();
		line.enabled = false;
		line.useWorldSpace = true;
		return child.AddComponent<AttackTelegraph>();
	}

	/// <summary>Adds a one-shot burst particle system child that does not play by itself.</summary>
	public static ParticleSystem AddBurstParticles(Transform parent, string childName, Vector3 localPosition, Color color, int count, float speed, float size, float lifetime)
	{
		GameObject child = NewChild(parent, childName, localPosition);
		var particles = child.AddComponent<ParticleSystem>();
		particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

		var main = particles.main;
		main.playOnAwake = false;
		main.loop = false;
		main.duration = 0.5f;
		main.startLifetime = lifetime;
		main.startSpeed = speed;
		main.startSize = size;
		main.startColor = color;
		main.gravityModifier = 0.4f;
		main.simulationSpace = ParticleSystemSimulationSpace.World;

		var emission = particles.emission;
		emission.rateOverTime = 0f;
		emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

		var shape = particles.shape;
		shape.shapeType = ParticleSystemShapeType.Circle;
		shape.radius = 0.25f;

		var renderer = child.GetComponent<ParticleSystemRenderer>();
		var material = AssetDatabase.LoadAssetAtPath<Material>(particleMaterialPath);
		if (material != null) renderer.sharedMaterial = material;
		renderer.sortingLayerName = EnemySortingLayer;
		renderer.sortingOrder = 40;
		return particles;
	}

	/// <summary>Builds the standard Rigidbody2D of an enemy: rotation frozen, friction-free material.</summary>
	public static Rigidbody2D AddEnemyBody(GameObject root, float gravityScale)
	{
		var body = root.AddComponent<Rigidbody2D>();
		body.gravityScale = gravityScale;
		body.constraints = RigidbodyConstraints2D.FreezeRotation;
		body.interpolation = RigidbodyInterpolation2D.Interpolate;
		body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
		var material = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(enemyPhysicsMaterialPath);
		if (material != null) body.sharedMaterial = material;
		return body;
	}

	/// <summary>Puts an enemy root on the Enemy layer and tag.</summary>
	public static void MarkAsEnemy(GameObject root)
	{
		root.layer = LayerMask.NameToLayer(EnemyLayerName);
		root.tag = EnemyTag;
	}

	/// <summary>Sets a layer on an object and all its children.</summary>
	public static void SetLayerRecursive(GameObject root, int layer)
	{
		root.layer = layer;
		foreach (Transform child in root.transform) SetLayerRecursive(child.gameObject, layer);
	}

	/// <summary>Material for the dive line, created once.</summary>
	public static Material GetLineMaterial()
	{
		var material = AssetDatabase.LoadAssetAtPath<Material>(lineMaterialPath);
		if (material != null) return material;

		EnsureFolder("Assets/Materials");
		material = new Material(Shader.Find("Sprites/Default"));
		AssetDatabase.CreateAsset(material, lineMaterialPath);
		return material;
	}

	private static Material LoadSpriteMaterial()
	{
		string path = AssetDatabase.GUIDToAssetPath(spriteLitDefaultGuid);
		return string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<Material>(path);
	}

	// ------------------------------------------------------------------ serialized fields

	/// <summary>Sets an object reference on a private [SerializeField] field.</summary>
	public static void SetObject(UnityEngine.Object target, string field, UnityEngine.Object value)
	{
		SerializedProperty property = Find(target, field, out SerializedObject so);
		if (property == null) return;
		property.objectReferenceValue = value;
		so.ApplyModifiedPropertiesWithoutUndo();
	}

	/// <summary>Sets an int field (also works for LayerMask fields).</summary>
	public static void SetInt(UnityEngine.Object target, string field, int value)
	{
		SerializedProperty property = Find(target, field, out SerializedObject so);
		if (property == null) return;
		property.intValue = value;
		so.ApplyModifiedPropertiesWithoutUndo();
	}

	/// <summary>Sets a float field.</summary>
	public static void SetFloat(UnityEngine.Object target, string field, float value)
	{
		SerializedProperty property = Find(target, field, out SerializedObject so);
		if (property == null) return;
		property.floatValue = value;
		so.ApplyModifiedPropertiesWithoutUndo();
	}

	/// <summary>Sets a bool field.</summary>
	public static void SetBool(UnityEngine.Object target, string field, bool value)
	{
		SerializedProperty property = Find(target, field, out SerializedObject so);
		if (property == null) return;
		property.boolValue = value;
		so.ApplyModifiedPropertiesWithoutUndo();
	}

	/// <summary>Sets a string field.</summary>
	public static void SetString(UnityEngine.Object target, string field, string value)
	{
		SerializedProperty property = Find(target, field, out SerializedObject so);
		if (property == null) return;
		property.stringValue = value;
		so.ApplyModifiedPropertiesWithoutUndo();
	}

	/// <summary>Sets a Vector2 field.</summary>
	public static void SetVector2(UnityEngine.Object target, string field, Vector2 value)
	{
		SerializedProperty property = Find(target, field, out SerializedObject so);
		if (property == null) return;
		property.vector2Value = value;
		so.ApplyModifiedPropertiesWithoutUndo();
	}

	/// <summary>Sets a Color field.</summary>
	public static void SetColor(UnityEngine.Object target, string field, Color value)
	{
		SerializedProperty property = Find(target, field, out SerializedObject so);
		if (property == null) return;
		property.colorValue = value;
		so.ApplyModifiedPropertiesWithoutUndo();
	}

	/// <summary>Sets an enum field by its index.</summary>
	public static void SetEnum(UnityEngine.Object target, string field, int index)
	{
		SerializedProperty property = Find(target, field, out SerializedObject so);
		if (property == null) return;
		property.enumValueIndex = index;
		so.ApplyModifiedPropertiesWithoutUndo();
	}

	/// <summary>Sets the size of an array field and returns a way to fill each element through relative property names.</summary>
	public static void SetObjectInElement(UnityEngine.Object target, string arrayField, int index, int size, string relativeField, UnityEngine.Object value)
	{
		SerializedProperty array = Find(target, arrayField, out SerializedObject so);
		if (array == null) return;

		if (array.arraySize != size) array.arraySize = size;
		SerializedProperty element = array.GetArrayElementAtIndex(index);
		SerializedProperty member = string.IsNullOrEmpty(relativeField) ? element : element.FindPropertyRelative(relativeField);
		if (member == null)
		{
			Debug.LogWarning("Field not found: " + arrayField + "." + relativeField);
			return;
		}

		member.objectReferenceValue = value;
		so.ApplyModifiedPropertiesWithoutUndo();
	}

	private static SerializedProperty Find(UnityEngine.Object target, string field, out SerializedObject so)
	{
		so = new SerializedObject(target);
		SerializedProperty property = so.FindProperty(field);
		if (property == null) Debug.LogWarning("Serialized field not found: " + target.GetType().Name + "." + field);
		return property;
	}

	// ------------------------------------------------------------------ placeholder sprites

	/// <summary>Returns a generated shape sprite, creating all shapes on first use.</summary>
	public static Sprite GetSprite(string spriteName)
	{
		string path = PlaceholderFolder + "/" + spriteName + ".png";
		var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
		if (sprite != null) return sprite;

		GenerateShapeSprites();
		return AssetDatabase.LoadAssetAtPath<Sprite>(path);
	}

	/// <summary>Writes the basic shape PNGs (Square, Circle, Capsule, Triangle, RoundedSquare) used instead of real art.</summary>
	[MenuItem("Tools/Generate Placeholder Shapes")]
	public static void GenerateShapeSprites()
	{
		EnsureFolder(PlaceholderFolder);

		WriteSprite(PlaceholderFolder, "Square", 64, 64, 64f, Vector4.zero, (x, y) => 1f);
		WriteSprite(PlaceholderFolder, "Circle", 64, 64, 64f, Vector4.zero, (x, y) => Mathf.Clamp01(32.5f - Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(32f, 32f))));
		WriteSprite(PlaceholderFolder, "Capsule", 64, 128, 64f, Vector4.zero, (x, y) =>
		{
			float clampedY = Mathf.Clamp(y + 0.5f, 32f, 96f);
			return Mathf.Clamp01(32.5f - Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(32f, clampedY)));
		});
		WriteSprite(PlaceholderFolder, "Triangle", 64, 64, 64f, Vector4.zero, (x, y) =>
		{
			float halfWidth = (1f - (y + 0.5f) / 64f) * 32f;
			return Mathf.Clamp01(halfWidth - Mathf.Abs(x + 0.5f - 32f) + 0.5f);
		});
		WriteSprite(PlaceholderFolder, "RoundedSquare", 64, 64, 64f, new Vector4(20f, 20f, 20f, 20f), (x, y) =>
		{
			const float radius = 18f;
			float dx = Mathf.Max(radius - (x + 0.5f), 0f, (x + 0.5f) - (64f - radius));
			float dy = Mathf.Max(radius - (y + 0.5f), 0f, (y + 0.5f) - (64f - radius));
			return Mathf.Clamp01(radius + 0.5f - Mathf.Sqrt(dx * dx + dy * dy));
		});

		AssetDatabase.Refresh();
	}

	/// <summary>Writes one white texture whose alpha comes from the given function, and imports it as a sprite.</summary>
	public static void WriteSprite(string folder, string spriteName, int width, int height, float pixelsPerUnit, Vector4 border, Func<int, int, float> alphaAt)
	{
		var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
		var pixels = new Color[width * height];
		for (int y = 0; y < height; y++)
			for (int x = 0; x < width; x++)
				pixels[y * width + x] = new Color(1f, 1f, 1f, alphaAt(x, y));
		texture.SetPixels(pixels);
		texture.Apply();

		string assetPath = folder + "/" + spriteName + ".png";
		string diskPath = Path.Combine(Directory.GetCurrentDirectory(), assetPath);
		File.WriteAllBytes(diskPath, texture.EncodeToPNG());
		UnityEngine.Object.DestroyImmediate(texture);

		AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
		var importer = (TextureImporter)AssetImporter.GetAtPath(assetPath);
		importer.textureType = TextureImporterType.Sprite;
		importer.spriteImportMode = SpriteImportMode.Single;
		importer.spritePixelsPerUnit = pixelsPerUnit;
		importer.mipmapEnabled = false;
		importer.alphaIsTransparency = true;
		importer.filterMode = FilterMode.Bilinear;
		importer.spriteBorder = border;
		importer.textureCompression = TextureImporterCompression.Uncompressed;
		importer.SaveAndReimport();
	}
}
