using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

[Serializable]
public class EnemySpawnEntry
{
	[Tooltip("Drag a Zombie / Ranger prefab.")]
	public EnemyBase prefab;
	[Min(1)] public int count = 1;
	[Tooltip("Seconds between each enemy of this entry appearing.")]
	public float delayBetweenSpawns = 0.4f;
}

[Serializable]
public class DivisionWave
{
	public string label = "Wave";
	[Tooltip("Pause before this wave's enemies start appearing.")]
	public float delayBeforeWave = 1f;
	public EnemySpawnEntry[] enemies;
}

[RequireComponent(typeof(Collider2D))]
public class CameraDivisionZone : MonoBehaviour
{
	private enum State { Idle, Locked, Cleared }

	[Tooltip("Leave empty to use this object's own position as the camera's fixed viewpoint. Assign a separate child Transform instead if you want to frame the shot differently than where the trigger volume itself sits.")]
	[SerializeField] private Transform viewpointOverride;

	[Tooltip("Drag your Main Camera's CameraFollow component here.")]
	[SerializeField] private CameraFollow cam;
	[SerializeField] private string playerTag = "Player";

	[Header("Zone shape")]
	[Tooltip("Fit the zone rectangle to 16:9 so it matches the camera view. The rectangle is fitted inside the painted collider, centred on it.")]
	[SerializeField] private bool use16x9Shape = true;

	private const float cameraTransitionTime = 0.6f; //Camera transition time

	[Header("Waves (leave empty for a plain camera division with no fight)")]
	[SerializeField] private DivisionWave[] waves;
	[Tooltip("Enemies appear at these points (random one each time). If empty they appear at a random X along the zone's centre height.")]
	[SerializeField] private Transform[] spawnPoints;

	private const float lockPadding = 1.2f; //Lock padding
	[Header("Player lock")]
	[Tooltip("Also stop the player going above/below the zone. Off by default so jumping is never clipped.")]
	[SerializeField] private bool clampVertical;
	[Tooltip("Optional. Switched ON while locked and OFF when cleared — e.g. visible barrier walls or door graphics.")]
	[SerializeField] private GameObject[] activateWhileLocked;

	[Header("Events")]
	public UnityEvent onLocked;
	public UnityEvent onWaveStarted;
	public UnityEvent onCleared;

	private Collider2D m_collider;
	private Rigidbody2D m_playerRb;
	private bool m_playerInside;

	// The division currently claiming the camera/player (fight in progress or camera gliding in).
	private static CameraDivisionZone s_activeFight;
	private State m_state = State.Idle;
	private int m_aliveCount;
	private Coroutine m_waveRoutine;
	private readonly List<EnemyBase> m_spawned = new List<EnemyBase>();

	/// <summary>True while a division fight (or its camera glide) owns the camera. Transition zones must not take the camera back then.</summary>
	public static bool FightInProgress => s_activeFight != null;

	public bool IsLocked => m_state == State.Locked;
	public bool IsCleared => m_state == State.Cleared;

	/// <summary>
	/// The rectangle this zone actually uses: the collider bounds, or the 16:9 rectangle fitted
	/// inside them when use16x9Shape is on. This is the blue square drawn in the scene view.
	/// </summary>
	public Bounds ShapeBounds
	{
		get
		{
			if (m_collider == null) m_collider = GetComponent<Collider2D>();
			Bounds raw = m_collider.bounds;
			return use16x9Shape ? CameraZoneShape.Fit16x9(raw) : raw;
		}
	}

	public Vector3 ViewpointPosition
	{
		get
		{
			if (viewpointOverride != null) return viewpointOverride.position;
			return ShapeBounds.center;
		}
	}

	private void Reset()
	{
		var col = GetComponent<Collider2D>();
		col.isTrigger = true;
	}

	private void Awake()
	{
		m_collider = GetComponent<Collider2D>();
		SetLockObjects(false);
	}

private void OnTriggerEnter2D(Collider2D other)
	{
		TryEnter(other);
	}

	// Retry while overlapping, so a zone that was ignored because another division was active
	// still takes over once that division is cleared and the player is standing in this one.
	private void OnTriggerStay2D(Collider2D other)
	{
		if (m_playerInside) return;
		TryEnter(other);
	}

	private void TryEnter(Collider2D other)
	{
		if (!other.CompareTag(playerTag)) return;
		if (m_playerInside) return;

		// Another division's fight is in progress (or its camera is gliding in): ignore this zone,
		// so touching a neighbouring division at the edge can't steal the camera.
		if (s_activeFight != null && s_activeFight != this) return;

		m_playerInside = true;
		m_playerRb = other.attachedRigidbody;

		// Already fighting in here — the camera is already set.
		if (m_state == State.Locked) return;

		if (cam == null) cam = Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;
		if (cam == null) return;

		bool hasFight = m_state == State.Idle && HasWaves();
		if (hasFight) s_activeFight = this; // claim the camera from the moment it starts gliding in
		cam.TransitionToDivision(this, cameraTransitionTime, hasFight ? OnCameraArrived : (Action)null);
	}

	private void OnTriggerExit2D(Collider2D other)
	{
		if (!other.CompareTag(playerTag)) return;
		m_playerInside = false;
	}

	private void ReleaseActive()
	{
		if (s_activeFight == this) s_activeFight = null;
	}

	private void OnDisable()
	{
		ReleaseActive();
	}

	private bool HasWaves()
	{
		return waves != null && waves.Length > 0;
	}

	// ------------------------------------------------------------------ wave flow

	private void OnCameraArrived()
	{
		// Player might have wandered back out while the camera was gliding.
		if (!m_playerInside || m_state != State.Idle)
		{
			ReleaseActive();
			return;
		}

		m_waveRoutine = StartCoroutine(WaveRoutine());
	}

	private IEnumerator WaveRoutine()
	{
		m_state = State.Locked;
		SetLockObjects(true);
		onLocked?.Invoke();

		foreach (var wave in waves)
		{
			if (wave.delayBeforeWave > 0f)
				yield return new WaitForSeconds(wave.delayBeforeWave);

			onWaveStarted?.Invoke();

			if (wave.enemies != null)
			{
				foreach (var entry in wave.enemies)
				{
					if (entry.prefab == null) continue;

					for (int i = 0; i < entry.count; i++)
					{
						SpawnEnemy(entry.prefab);
						if (entry.delayBetweenSpawns > 0f)
							yield return new WaitForSeconds(entry.delayBetweenSpawns);
					}
				}
			}

			// Wave over once everything it spawned is dead.
			while (m_aliveCount > 0)
				yield return null;
		}

		m_state = State.Cleared;
		ReleaseActive();
		m_waveRoutine = null;
		SetLockObjects(false);
		onCleared?.Invoke();
	}

	private void SpawnEnemy(EnemyBase prefab)
	{
		Vector3 pos = PickSpawnPosition();
		EnemyBase enemy = Instantiate(prefab, pos, Quaternion.identity);

		// Wave enemies have "no range": they always know where the player is.
		enemy.SetAlwaysAggro(true);
		Bounds zoneBounds = ShapeBounds;
		enemy.SetDivisionBounds(zoneBounds.min.x + lockPadding, zoneBounds.max.x - lockPadding);
		enemy.Removed += OnEnemyRemoved;

		m_spawned.Add(enemy);
		m_aliveCount++;
	}

	private void OnEnemyRemoved(EnemyBase enemy)
	{
		if (this == null) return; // zone destroyed first (scene unload)

		m_spawned.Remove(enemy);
		m_aliveCount = Mathf.Max(0, m_aliveCount - 1);
	}

	private Vector3 PickSpawnPosition()
	{
		if (spawnPoints != null && spawnPoints.Length > 0)
		{
			var point = spawnPoints[UnityEngine.Random.Range(0, spawnPoints.Length)];
			if (point != null) return point.position;
		}

		Bounds b = ShapeBounds;
		return new Vector3(UnityEngine.Random.Range(b.min.x + lockPadding, b.max.x - lockPadding), b.center.y, 0f);
	}

	/// <summary>
	/// Call this from your respawn logic if the player dies mid-fight:
	/// removes the remaining enemies, frees the player and lets the wave trigger again next time they enter.
	/// </summary>
	public void ResetDivision()
	{
		if (m_waveRoutine != null)
		{
			StopCoroutine(m_waveRoutine);
			m_waveRoutine = null;
		}

		foreach (var enemy in m_spawned)
		{
			if (enemy == null) continue;
			enemy.Removed -= OnEnemyRemoved;
			Destroy(enemy.gameObject);
		}

		m_spawned.Clear();
		m_aliveCount = 0;
		m_state = State.Idle;
		ReleaseActive();
		SetLockObjects(false);
	}

	private void SetLockObjects(bool active)
	{
		if (activateWhileLocked == null) return;

		foreach (var go in activateWhileLocked)
			if (go != null) go.SetActive(active);
	}

	// ------------------------------------------------------------------ player lock

	private void FixedUpdate()
	{
		if (m_state != State.Locked || m_playerRb == null) return;

		Bounds b = ShapeBounds;
		Vector2 pos = m_playerRb.position;
		Vector2 vel = m_playerRb.linearVelocity;
		Vector2 clamped = pos;

		float minX = b.min.x + lockPadding;
		float maxX = b.max.x - lockPadding;
		clamped.x = Mathf.Clamp(pos.x, minX, maxX);

		if (pos.x < minX && vel.x < 0f) vel.x = 0f;
		if (pos.x > maxX && vel.x > 0f) vel.x = 0f;

		if (clampVertical)
		{
			float minY = b.min.y + lockPadding;
			float maxY = b.max.y - lockPadding;
			clamped.y = Mathf.Clamp(pos.y, minY, maxY);

			if (pos.y < minY && vel.y < 0f) vel.y = 0f;
			if (pos.y > maxY && vel.y > 0f) vel.y = 0f;
		}

		if (clamped != pos)
		{
			m_playerRb.position = clamped;
			m_playerRb.linearVelocity = vel;
		}
	}

	private void OnDrawGizmos()
	{
		var col = GetComponent<Collider2D>();
		if (col == null) return;

		Bounds raw = col.bounds;
		Bounds shape = use16x9Shape ? CameraZoneShape.Fit16x9(raw) : raw;

		// Painted collider, faint — the shaped rectangle always stays inside it.
		Gizmos.color = new Color(0.2f, 0.6f, 1f, 0.10f);
		Gizmos.DrawWireCube(raw.center, raw.size);

		// What the camera viewpoint, player lock and spawn range actually use.
		Gizmos.color = new Color(0.2f, 0.6f, 1f, 0.25f);
		Gizmos.DrawCube(shape.center, shape.size);
		Gizmos.color = new Color(0.2f, 0.6f, 1f, 1f);
		Gizmos.DrawWireCube(shape.center, shape.size);

		if (spawnPoints != null)
		{
			Gizmos.color = Color.red;
			foreach (var p in spawnPoints)
				if (p != null) Gizmos.DrawWireSphere(p.position, 0.35f);
		}

#if UNITY_EDITOR
		string label = "Division: " + name;
		if (use16x9Shape) label += "  16:9";
		if (waves != null && waves.Length > 0) label += "  (" + waves.Length + " waves)";
		UnityEditor.Handles.Label(col.bounds.center, label);
#endif
	}
}
