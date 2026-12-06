using UnityEditor;
using UnityEngine;

/// <summary>
/// Menu: Tools/Build Enemy Prefabs. Builds, in edit mode, every new enemy, projectile and hazard prefab from basic shapes
/// (Glop, Raven, Tainted, Mound, Blazard + 2 variants, GlopProjectile, MoundShockwave, GooPuddle) and saves them as real prefab
/// assets under Assets/Prefabs. Every visual is a child called "Visual" so real art can replace it later.
/// Running it again rebuilds and overwrites the prefabs.
/// </summary>
public static class EnemyPrefabBuilder
{
	private const string enemiesFolder = "Assets/Prefabs/Enemies"; //Enemy prefabs
	private const string projectilesFolder = "Assets/Prefabs/Projectiles"; //Projectile prefabs
	private const string hazardsFolder = "Assets/Prefabs/Hazards"; //Hazard prefabs
	private const string ravenAnimationFolder = "Assets/Animations/Raven"; //Wing flap clip

	private static readonly Color glopColor = new Color(0.1f, 0.05f, 0.14f, 1f);
	private static readonly Color ravenColor = new Color(0.27f, 0.11f, 0.4f, 1f);
	private static readonly Color taintedColor = new Color(0.55f, 0.56f, 0.6f, 1f);
	private static readonly Color moundColor = new Color(0.36f, 0.5f, 0.2f, 1f);
	private static readonly Color blazardColor = new Color(1f, 0.5f, 0.1f, 1f);
	private static readonly Color shadowColor = new Color(0f, 0f, 0f, 0.35f);

	[MenuItem("Tools/Build Enemy Prefabs")]
	public static void BuildAll()
	{
		BuilderUtil.GenerateShapeSprites();

		GameObject puddle = BuildGooPuddle();
		GameObject glopProjectile = BuildGlopProjectile(puddle);
		GameObject shockwave = BuildMoundShockwave();

		BuildGlop(glopProjectile, puddle);
		BuildRaven();
		BuildTainted();
		BuildMound(shockwave);
		BuildBlazardWithVariants();

		AssetDatabase.SaveAssets();
		AssetDatabase.Refresh();
		Debug.Log("Enemy prefabs built under Assets/Prefabs. See the report for the references that still need to be dragged in.");
	}

	// ------------------------------------------------------------------ shared pieces

	private static int GroundMask => LayerMask.GetMask(BuilderUtil.GroundLayerName);

	/// <summary>Common EnemyBase set-up: telegraph child, no runtime health bar, ground mask.</summary>
	private static void FinishEnemy(GameObject root, EnemyBase enemy, AttackTelegraph telegraph, float healthBarHeight, float healthBarWidth, bool flying)
	{
		BuilderUtil.SetObject(enemy, "telegraphChild", telegraph);
		BuilderUtil.SetBool(enemy, "showHealthBar", false);
		BuilderUtil.SetInt(enemy, "whatIsGround", GroundMask);

		if (flying)
		{
			BuilderUtil.SetBool(enemy, "canJump", false);
			BuilderUtil.SetBool(enemy, "usePathfinding", false);
			BuilderUtil.SetBool(enemy, "jumpTowardHigherPlayer", false);
		}

		AddHealthBar(root, enemy, healthBarHeight, healthBarWidth);
	}

	/// <summary>Real child health bar (Back, Trail, Fill) so the designer can see and restyle it.</summary>
	private static void AddHealthBar(GameObject root, EnemyBase enemy, float height, float width)
	{
		GameObject bar = BuilderUtil.NewChild(root.transform, "HealthBar", new Vector3(0f, height, 0f));
		var display = bar.AddComponent<EnemyHealthBarDisplay>();
		GameObject bars = BuilderUtil.NewChild(bar.transform, "Bars", Vector3.zero);

		BuilderUtil.AddShape(bars.transform, "Back", "Square", new Color(0f, 0f, 0f, 0.8f), Vector3.zero, new Vector3(width + 0.06f, 0.18f, 1f), 50);

		GameObject trailPivot = BuilderUtil.NewChild(bars.transform, "TrailPivot", new Vector3(-width * 0.5f, 0f, 0f));
		trailPivot.transform.localScale = new Vector3(width, 1f, 1f);
		BuilderUtil.AddShape(trailPivot.transform, "Trail", "Square", new Color(1f, 1f, 1f, 0.9f), new Vector3(0.5f, 0f, 0f), new Vector3(1f, 0.12f, 1f), 51);

		GameObject fillPivot = BuilderUtil.NewChild(bars.transform, "FillPivot", new Vector3(-width * 0.5f, 0f, 0f));
		fillPivot.transform.localScale = new Vector3(width, 1f, 1f);
		SpriteRenderer fill = BuilderUtil.AddShape(fillPivot.transform, "Fill", "Square", new Color(0.35f, 0.9f, 0.3f, 1f), new Vector3(0.5f, 0f, 0f), new Vector3(1f, 0.12f, 1f), 52);

		BuilderUtil.SetObject(display, "fillPivot", fillPivot.transform);
		BuilderUtil.SetObject(display, "trailPivot", trailPivot.transform);
		BuilderUtil.SetObject(display, "fillSprite", fill);
		BuilderUtil.SetObject(display, "visualRoot", bars);
		BuilderUtil.SetObject(display, "enemy", enemy);
		BuilderUtil.SetFloat(display, "barWidth", width);
	}

	// ------------------------------------------------------------------ hazards and projectiles

	private static GameObject BuildGooPuddle()
	{
		var root = new GameObject("GooPuddle");
		var circle = root.AddComponent<CircleCollider2D>();
		circle.isTrigger = true;
		circle.radius = 1.2f;
		circle.offset = new Vector2(0f, 0.3f);
		root.AddComponent<GooPuddle>();

		GameObject visual = BuilderUtil.NewChild(root.transform, "Visual", Vector3.zero);
		BuilderUtil.AddShape(visual.transform, "Pool", "Circle", new Color(0.35f, 0.1f, 0.5f, 0.65f), new Vector3(0f, 0.1f, 0f), new Vector3(2.4f, 0.45f, 1f), 1);
		BuilderUtil.AddShape(visual.transform, "Bubble", "Circle", new Color(0.55f, 0.25f, 0.7f, 0.8f), new Vector3(0.4f, 0.2f, 0f), new Vector3(0.3f, 0.15f, 1f), 2);

		return BuilderUtil.SavePrefab(root, hazardsFolder + "/GooPuddle.prefab");
	}

	private static GameObject BuildGlopProjectile(GameObject puddle)
	{
		var root = new GameObject("GlopProjectile");
		var projectile = root.AddComponent<GlopProjectile>();

		GameObject visual = BuilderUtil.NewChild(root.transform, "Visual", Vector3.zero);
		BuilderUtil.AddShape(visual.transform, "Glob", "Circle", new Color(0.18f, 0.06f, 0.26f, 1f), Vector3.zero, new Vector3(0.45f, 0.45f, 1f), 5);
		BuilderUtil.AddShape(visual.transform, "Shine", "Circle", new Color(0.6f, 0.35f, 0.8f, 1f), new Vector3(0.08f, 0.08f, 0f), new Vector3(0.12f, 0.12f, 1f), 6);

		BuilderUtil.SetInt(projectile, "groundMask", GroundMask);
		BuilderUtil.SetObject(projectile, "puddlePrefab", puddle);
		return BuilderUtil.SavePrefab(root, projectilesFolder + "/GlopProjectile.prefab");
	}

	private static GameObject BuildMoundShockwave()
	{
		var root = new GameObject("MoundShockwave");
		var body = root.AddComponent<Rigidbody2D>();
		body.bodyType = RigidbodyType2D.Kinematic;
		body.gravityScale = 0f;

		var box = root.AddComponent<BoxCollider2D>();
		box.isTrigger = true;
		box.size = new Vector2(0.8f, 0.5f);
		var wave = root.AddComponent<MoundShockwave>();

		GameObject visual = BuilderUtil.NewChild(root.transform, "Visual", Vector3.zero);
		BuilderUtil.AddShape(visual.transform, "Dust", "Square", new Color(0.5f, 0.42f, 0.25f, 0.55f), Vector3.zero, new Vector3(0.8f, 0.5f, 1f), 5);

		BuilderUtil.SetInt(wave, "groundMask", GroundMask);
		BuilderUtil.SetObject(wave, "visual", visual);
		return BuilderUtil.SavePrefab(root, projectilesFolder + "/MoundShockwave.prefab");
	}

	// ------------------------------------------------------------------ Glop

	private static void BuildGlop(GameObject projectile, GameObject puddle)
	{
		var root = new GameObject("Glop");
		BuilderUtil.MarkAsEnemy(root);
		BuilderUtil.AddEnemyBody(root, 1f);

		var capsule = root.AddComponent<CapsuleCollider2D>();
		capsule.direction = CapsuleDirection2D.Horizontal;
		capsule.size = new Vector2(1.1f, 0.85f);

		var enemy = root.AddComponent<GlopEnemy>();

		GameObject visual = BuilderUtil.NewChild(root.transform, "Visual", Vector3.zero);
		BuilderUtil.AddShape(visual.transform, "Body", "Circle", glopColor, Vector3.zero, new Vector3(1.15f, 0.9f, 1f), 2);
		BuilderUtil.AddShape(visual.transform, "Tint", "Circle", new Color(0.4f, 0.15f, 0.55f, 0.35f), new Vector3(-0.1f, 0.1f, 0f), new Vector3(0.6f, 0.4f, 1f), 3);
		BuilderUtil.AddShape(visual.transform, "Eye", "Circle", new Color(0.85f, 0.7f, 1f, 1f), new Vector3(0.25f, 0.1f, 0f), new Vector3(0.18f, 0.18f, 1f), 4);

		GameObject bulge = BuilderUtil.NewChild(root.transform, "Bulge", new Vector3(0f, -0.38f, 0f));
		BuilderUtil.AddShape(bulge.transform, "Mound", "Circle", new Color(0.08f, 0.04f, 0.1f, 1f), Vector3.zero, new Vector3(0.7f, 0.4f, 1f), 2);
		bulge.SetActive(false);

		GameObject muzzle = BuilderUtil.NewChild(root.transform, "Muzzle", new Vector3(0f, 0.65f, 0f));
		AttackTelegraph telegraph = BuilderUtil.AddTelegraph(root.transform);
		ParticleSystem burst = BuilderUtil.AddBurstParticles(root.transform, "SurfaceBurst", new Vector3(0f, -0.4f, 0f), new Color(0.35f, 0.15f, 0.5f, 1f), 14, 3f, 0.2f, 0.5f);

		BuilderUtil.SetObject(enemy, "visual", visual);
		BuilderUtil.SetObject(enemy, "bulge", bulge);
		BuilderUtil.SetObject(enemy, "muzzle", muzzle.transform);
		BuilderUtil.SetObject(enemy, "surfaceBurst", burst);
		BuilderUtil.SetObject(enemy, "projectilePrefab", projectile);
		BuilderUtil.SetObject(enemy, "puddlePrefab", puddle);
		FinishEnemy(root, enemy, telegraph, 0.85f, 1f, false);

		BuilderUtil.SavePrefab(root, enemiesFolder + "/Glop.prefab");
	}

	// ------------------------------------------------------------------ Raven

	private static void BuildRaven()
	{
		var root = new GameObject("Raven");
		BuilderUtil.MarkAsEnemy(root);
		BuilderUtil.AddEnemyBody(root, 0f);

		var circle = root.AddComponent<CircleCollider2D>();
		circle.radius = 0.4f;

		var enemy = root.AddComponent<RavenEnemy>();

		GameObject visual = BuilderUtil.NewChild(root.transform, "Visual", Vector3.zero);
		BuilderUtil.AddShape(visual.transform, "Body", "Capsule", ravenColor, Vector3.zero, new Vector3(0.45f, 0.45f, 1f), 2, 90f);
		BuilderUtil.AddShape(visual.transform, "Beak", "Triangle", new Color(0.9f, 0.7f, 0.2f, 1f), new Vector3(0.5f, 0.02f, 0f), new Vector3(0.18f, 0.2f, 1f), 3, -90f);
		BuilderUtil.AddShape(visual.transform, "WingL", "Square", new Color(0.18f, 0.07f, 0.28f, 1f), new Vector3(-0.1f, 0.3f, 0f), new Vector3(0.7f, 0.1f, 1f), 1, 20f);
		BuilderUtil.AddShape(visual.transform, "WingR", "Square", new Color(0.18f, 0.07f, 0.28f, 1f), new Vector3(-0.1f, -0.3f, 0f), new Vector3(0.7f, 0.1f, 1f), 1, -20f);

		GameObject diveLineObject = BuilderUtil.NewChild(root.transform, "DiveLine", Vector3.zero);
		var line = diveLineObject.AddComponent<LineRenderer>();
		line.useWorldSpace = true;
		line.positionCount = 2;
		line.widthMultiplier = 0.06f;
		line.startColor = new Color(1f, 0.1f, 0.1f, 0.9f);
		line.endColor = new Color(1f, 0.1f, 0.1f, 0.2f);
		line.sharedMaterial = BuilderUtil.GetLineMaterial();
		line.sortingLayerName = BuilderUtil.EnemySortingLayer;
		line.sortingOrder = 60;
		line.enabled = false;

		AttackTelegraph telegraph = BuilderUtil.AddTelegraph(root.transform);
		ParticleSystem dust = BuilderUtil.AddBurstParticles(root.transform, "DustFx", new Vector3(0f, -0.3f, 0f), new Color(0.7f, 0.65f, 0.55f, 1f), 10, 2.5f, 0.18f, 0.5f);

		AddWingFlap(root);

		BuilderUtil.SetObject(enemy, "diveLine", line);
		BuilderUtil.SetObject(enemy, "dustFx", dust);
		FinishEnemy(root, enemy, telegraph, 0.7f, 0.8f, true);

		BuilderUtil.SavePrefab(root, enemiesFolder + "/Raven.prefab");
	}

	/// <summary>Looping legacy AnimationClip asset that flaps WingL and WingR.</summary>
	private static void AddWingFlap(GameObject root)
	{
		BuilderUtil.EnsureFolder(ravenAnimationFolder);
		string clipPath = ravenAnimationFolder + "/RavenWingFlap.anim";

		var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
		if (clip == null)
		{
			clip = new AnimationClip { frameRate = 30f, legacy = true, wrapMode = WrapMode.Loop };
			clip.SetCurve("Visual/WingL", typeof(Transform), "localEulerAnglesRaw.z", new AnimationCurve(new Keyframe(0f, 20f), new Keyframe(0.15f, -15f), new Keyframe(0.3f, 20f)));
			clip.SetCurve("Visual/WingR", typeof(Transform), "localEulerAnglesRaw.z", new AnimationCurve(new Keyframe(0f, -20f), new Keyframe(0.15f, 15f), new Keyframe(0.3f, -20f)));

			AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
			settings.loopTime = true;
			AnimationUtility.SetAnimationClipSettings(clip, settings);
			AssetDatabase.CreateAsset(clip, clipPath);
		}

		var animation = root.AddComponent<Animation>();
		animation.clip = clip;
		animation.playAutomatically = true;
	}

	// ------------------------------------------------------------------ Tainted

	private static void BuildTainted()
	{
		var root = new GameObject("Tainted");
		BuilderUtil.MarkAsEnemy(root);
		BuilderUtil.AddEnemyBody(root, 1f);

		var capsule = root.AddComponent<CapsuleCollider2D>();
		capsule.size = new Vector2(1f, 2.2f);

		var enemy = root.AddComponent<TaintedEnemy>();

		// Built facing right: front (shield) on +X, back (cape) on -X.
		GameObject visual = BuilderUtil.NewChild(root.transform, "Visual", Vector3.zero);
		BuilderUtil.AddShape(visual.transform, "Body", "Capsule", taintedColor, Vector3.zero, new Vector3(1f, 1.1f, 1f), 2);
		BuilderUtil.AddShape(visual.transform, "Head", "Circle", new Color(0.85f, 0.85f, 0.82f, 1f), new Vector3(0.05f, 0.8f, 0f), new Vector3(0.55f, 0.55f, 1f), 3);
		BuilderUtil.AddShape(visual.transform, "Cape", "Square", new Color(0.7f, 0.1f, 0.12f, 1f), new Vector3(-0.55f, 0.1f, 0f), new Vector3(0.15f, 1.4f, 1f), 1);

		GameObject shield = BuilderUtil.NewChild(visual.transform, "Shield", new Vector3(0.55f, 0f, 0f));
		BuilderUtil.AddShape(shield.transform, "ShieldPlate", "RoundedSquare", new Color(0.22f, 0.22f, 0.26f, 1f), Vector3.zero, new Vector3(0.28f, 1.3f, 1f), 4);

		GameObject glow = BuilderUtil.NewChild(root.transform, "BackGlow", new Vector3(-0.7f, 0.1f, 0f));
		SpriteRenderer glowSprite = BuilderUtil.AddSprite(glow, "Circle", new Color(1f, 0.15f, 0.15f, 0.8f), 0);
		glow.transform.localScale = new Vector3(0.9f, 1.4f, 1f);
		glowSprite.enabled = false;

		GameObject lane = BuilderUtil.NewChild(root.transform, "BashLane", new Vector3(4f, -0.95f, 0f));
		SpriteRenderer laneSprite = BuilderUtil.AddSprite(lane, "Square", new Color(1f, 0.15f, 0.1f, 0.3f), 0);
		lane.transform.localScale = new Vector3(7f, 0.3f, 1f);
		laneSprite.enabled = false;

		AttackTelegraph telegraph = BuilderUtil.AddTelegraph(root.transform);
		ParticleSystem sparks = BuilderUtil.AddBurstParticles(root.transform, "SparkFx", new Vector3(0.7f, 0.2f, 0f), new Color(1f, 0.9f, 0.4f, 1f), 12, 4f, 0.12f, 0.35f);

		BuilderUtil.SetObject(enemy, "shield", shield.transform);
		BuilderUtil.SetObject(enemy, "backGlow", glowSprite);
		BuilderUtil.SetObject(enemy, "bashLane", laneSprite);
		BuilderUtil.SetObject(enemy, "sparkFx", sparks);
		FinishEnemy(root, enemy, telegraph, 1.5f, 1.2f, false);

		BuilderUtil.SavePrefab(root, enemiesFolder + "/Tainted.prefab");
	}

	// ------------------------------------------------------------------ Mound

	private static void BuildMound(GameObject shockwave)
	{
		var root = new GameObject("Mound");
		BuilderUtil.MarkAsEnemy(root);
		BuilderUtil.AddEnemyBody(root, 1f);

		var capsule = root.AddComponent<CapsuleCollider2D>();
		capsule.size = new Vector2(2f, 3.2f);

		var enemy = root.AddComponent<MoundEnemy>();

		GameObject visual = BuilderUtil.NewChild(root.transform, "Visual", Vector3.zero);
		BuilderUtil.AddShape(visual.transform, "Body", "Capsule", moundColor, Vector3.zero, new Vector3(2f, 1.6f, 1f), 2);
		Color patch = new Color(0.2f, 0.3f, 0.12f, 1f);
		BuilderUtil.AddShape(visual.transform, "PatchA", "Circle", patch, new Vector3(-0.5f, 0.6f, 0f), new Vector3(0.6f, 0.5f, 1f), 3);
		BuilderUtil.AddShape(visual.transform, "PatchB", "Circle", patch, new Vector3(0.4f, -0.2f, 0f), new Vector3(0.8f, 0.6f, 1f), 3);
		BuilderUtil.AddShape(visual.transform, "PatchC", "Circle", patch, new Vector3(-0.3f, -0.9f, 0f), new Vector3(0.5f, 0.4f, 1f), 3);
		BuilderUtil.AddShape(visual.transform, "Eye", "Circle", new Color(1f, 0.9f, 0.4f, 1f), new Vector3(0.45f, 0.9f, 0f), new Vector3(0.28f, 0.28f, 1f), 4);
		Color armColor = new Color(0.3f, 0.43f, 0.16f, 1f);
		BuilderUtil.AddShape(visual.transform, "ArmFront", "Square", armColor, new Vector3(1.1f, -0.1f, 0f), new Vector3(0.55f, 1.7f, 1f), 4);
		BuilderUtil.AddShape(visual.transform, "ArmBack", "Square", armColor, new Vector3(-1.1f, -0.1f, 0f), new Vector3(0.55f, 1.7f, 1f), 1);

		GameObject landingMark = BuilderUtil.NewChild(root.transform, "LandingMark", new Vector3(0f, -1.6f, 0f));
		BuilderUtil.AddSprite(landingMark, "Circle", shadowColor, 0);
		landingMark.transform.localScale = new Vector3(1.8f, 0.3f, 1f);
		landingMark.SetActive(false);

		AttackTelegraph telegraph = BuilderUtil.AddTelegraph(root.transform);
		ParticleSystem dust = BuilderUtil.AddBurstParticles(root.transform, "DustFx", new Vector3(0f, -1.6f, 0f), new Color(0.6f, 0.55f, 0.4f, 1f), 18, 3.5f, 0.3f, 0.6f);

		BuilderUtil.SetObject(enemy, "shockwavePrefab", shockwave);
		BuilderUtil.SetObject(enemy, "landingMark", landingMark.transform);
		BuilderUtil.SetObject(enemy, "dustFx", dust);
		FinishEnemy(root, enemy, telegraph, 2f, 1.6f, false);

		BuilderUtil.SavePrefab(root, enemiesFolder + "/Mound.prefab");
	}

	// ------------------------------------------------------------------ Blazard

	private static void BuildBlazardWithVariants()
	{
		var root = new GameObject("Blazard");
		BuilderUtil.MarkAsEnemy(root);
		BuilderUtil.AddEnemyBody(root, 0f);

		var capsule = root.AddComponent<CapsuleCollider2D>();
		capsule.size = new Vector2(0.9f, 1.8f);

		var enemy = root.AddComponent<BlazardEnemy>();

		GameObject visual = BuilderUtil.NewChild(root.transform, "Visual", Vector3.zero);
		BuilderUtil.AddShape(visual.transform, "Body", "Capsule", blazardColor, Vector3.zero, new Vector3(0.9f, 0.9f, 1f), 2);
		BuilderUtil.AddShape(visual.transform, "Flame", "Triangle", new Color(1f, 0.25f, 0.05f, 1f), new Vector3(0f, 1.15f, 0f), new Vector3(0.7f, 0.9f, 1f), 1);
		BuilderUtil.AddShape(visual.transform, "Eye", "Circle", new Color(1f, 0.95f, 0.6f, 1f), new Vector3(0.2f, 0.4f, 0f), new Vector3(0.2f, 0.2f, 1f), 3);

		// The tornado he rides (off by default, moves with him).
		GameObject tornado = BuilderUtil.NewChild(root.transform, "Tornado", new Vector3(0f, 0.1f, 0f));
		GameObject tornadoVisual = BuilderUtil.NewChild(tornado.transform, "TornadoVisual", Vector3.zero);
		BuildTornadoLooks(tornadoVisual.transform);

		GameObject hurtbox = BuilderUtil.NewChild(tornado.transform, "TornadoHurtbox", Vector3.zero);
		hurtbox.layer = LayerMask.NameToLayer(BuilderUtil.EnemyLayerName);
		hurtbox.tag = BuilderUtil.EnemyTag;
		var hurtCollider = hurtbox.AddComponent<BoxCollider2D>();
		hurtCollider.size = new Vector2(1.8f, 2.8f);
		hurtCollider.isTrigger = false;
		// Solid for hits, but never pushes against the floor or the player while he sweeps low.
		hurtCollider.excludeLayers = LayerMask.GetMask(BuilderUtil.GroundLayerName, "Player");
		var tornadoHealth = hurtbox.AddComponent<BlazardTornado>();
		BuilderUtil.SetObject(tornadoHealth, "visualToPunch", tornadoVisual.transform);

		GameObject damageObject = BuilderUtil.NewChild(tornado.transform, "TornadoDamage", Vector3.zero);
		var damageCollider = damageObject.AddComponent<BoxCollider2D>();
		damageCollider.isTrigger = true;
		damageCollider.size = new Vector2(1.9f, 2.9f);
		tornado.SetActive(false);

		// Echo tornado of the Suburbs variant (off by default, only used when "Use Echo Tornado" is on).
		GameObject echo = BuilderUtil.NewChild(root.transform, "EchoTornado", Vector3.zero);
		GameObject echoVisual = BuilderUtil.NewChild(echo.transform, "TornadoVisual", Vector3.zero);
		BuildTornadoLooks(echoVisual.transform);
		var echoCollider = echo.AddComponent<BoxCollider2D>();
		echoCollider.isTrigger = true;
		echoCollider.size = new Vector2(1.9f, 2.9f);
		echo.SetActive(false);

		GameObject marker = BuilderUtil.NewChild(root.transform, "LaneMarker", Vector3.zero);
		BuilderUtil.AddSprite(marker, "Square", new Color(1f, 0.15f, 0.1f, 0.25f), 0);
		marker.SetActive(false);

		AttackTelegraph telegraph = BuilderUtil.AddTelegraph(root.transform);
		ParticleSystem crash = BuilderUtil.AddBurstParticles(root.transform, "CrashFx", new Vector3(0f, 0f, 0f), new Color(1f, 0.55f, 0.1f, 1f), 30, 6f, 0.35f, 0.7f);

		BuilderUtil.SetObject(enemy, "tornado", tornado);
		BuilderUtil.SetObject(enemy, "tornadoHurtbox", tornadoHealth);
		BuilderUtil.SetObject(enemy, "tornadoDamage", damageCollider);
		BuilderUtil.SetObject(enemy, "laneMarker", marker.transform);
		BuilderUtil.SetObject(enemy, "crashFx", crash);
		BuilderUtil.SetObject(enemy, "echoTornado", echo.transform);
		BuilderUtil.SetObject(enemy, "echoDamage", echoCollider);
		BuilderUtil.SetInt(enemy, "maxHealthValue", 120);
		BuilderUtil.SetBool(enemy, "useEchoTornado", false);
		FinishEnemy(root, enemy, telegraph, 1.5f, 1.4f, true);

		GameObject basePrefab = BuilderUtil.SavePrefab(root, enemiesFolder + "/Blazard.prefab");

		SaveBlazardVariant(basePrefab, "Blazard_Plateau", 120, false);
		SaveBlazardVariant(basePrefab, "Blazard_Suburbs", 200, true);
	}

	/// <summary>Stacked widening circles from orange to red: the tornado.</summary>
	private static void BuildTornadoLooks(Transform parent)
	{
		for (int i = 0; i < 5; i++)
		{
			float k = i / 4f;
			Color color = Color.Lerp(new Color(1f, 0.6f, 0.15f, 0.9f), new Color(0.8f, 0.1f, 0.05f, 0.9f), k);
			BuilderUtil.AddShape(parent, "Layer" + i, "Circle", color, new Vector3(0f, -1.1f + i * 0.55f, 0f), new Vector3(0.7f + k * 1.1f, 0.5f, 1f), 5 + i);
		}
	}

	/// <summary>A real prefab variant that differs from Blazard only in serialized values.</summary>
	private static void SaveBlazardVariant(GameObject basePrefab, string variantName, int health, bool echo)
	{
		var instance = (GameObject)PrefabUtility.InstantiatePrefab(basePrefab);
		instance.name = variantName;

		var blazard = instance.GetComponent<BlazardEnemy>();
		BuilderUtil.SetInt(blazard, "maxHealthValue", health);
		BuilderUtil.SetBool(blazard, "useEchoTornado", echo);

		PrefabUtility.SaveAsPrefabAsset(instance, enemiesFolder + "/" + variantName + ".prefab");
		Object.DestroyImmediate(instance);
		Debug.Log("Saved prefab variant: " + variantName);
	}
}
