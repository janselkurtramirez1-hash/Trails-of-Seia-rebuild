using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>How an AreaTransitionZone moves the player.</summary>
public enum AreaTransitionMode
{
	/// <summary>Wipe closed, load another scene, the new scene wipes open.</summary>
	LoadScene,
	/// <summary>Wipe closed, move the player to a TransitionDestination in the same scene, frame the camera, wipe open.</summary>
	TeleportWithinScene
}

/// <summary>
/// Trigger placed at the end of an area. When the player walks in, the screen wipes closed, the game moves on (new scene or a
/// teleport inside the scene) and the screen wipes open. Fires once per entry. It can stay locked until a CameraDivisionZone
/// is cleared (requiredClearedZone, or call Unlock() from the zone's onCleared event). While drawing a spell it waits.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class AreaTransitionZone : MonoBehaviour
{
	private const float defaultWipeDuration = 0.6f; //Default wipe time in seconds
	private const float defaultHoldTime = 0.15f; //Default pause while the screen is closed

	[Header("Mode")]
	[SerializeField] private AreaTransitionMode mode = AreaTransitionMode.LoadScene;
	[Tooltip("LoadScene mode: name of the scene to load. It must be in Build Settings (Tools > Level > Add Transition Scenes To Build Settings).")]
	[SerializeField] private string targetSceneName;
	[Tooltip("TeleportWithinScene mode: where the player appears (a TransitionDestination prefab).")]
	[SerializeField] private Transform destination;
	[Tooltip("TeleportWithinScene mode, optional: the camera division to frame after the teleport. Empty = the camera snaps to the player.")]
	[SerializeField] private CameraDivisionZone destinationZone;

	[Header("Wipe")]
	[SerializeField] private WipeStyle wipeStyle = WipeStyle.Iris;
	[SerializeField] private float closeDuration = defaultWipeDuration;
	[SerializeField] private float openDuration = defaultWipeDuration;
	[Tooltip("Seconds the screen stays closed before the next area shows.")]
	[SerializeField] private float holdTime = defaultHoldTime;
	[Tooltip("Leave empty to use the ScreenWipe of the scene.")]
	[SerializeField] private ScreenWipe screenWipe;

	[Header("Lock")]
	[Tooltip("Optional. The zone does nothing until this division is cleared.")]
	[SerializeField] private CameraDivisionZone requiredClearedZone;
	[SerializeField] private string playerTag = "Player";

	private bool m_unlocked;
	private bool m_running;
	private bool m_fired;

	/// <summary>True while the required division has not been cleared (and Unlock was not called).</summary>
	public bool IsLocked => requiredClearedZone != null && !requiredClearedZone.IsCleared && !m_unlocked;

	/// <summary>Opens the zone. Wire this to a CameraDivisionZone's onCleared event.</summary>
	public void Unlock()
	{
		m_unlocked = true;
	}

	/// <summary>Scene names this zone needs in Build Settings.</summary>
	public void CollectSceneNames(List<string> names)
	{
		if (mode == AreaTransitionMode.LoadScene && !string.IsNullOrEmpty(targetSceneName)) names.Add(targetSceneName);
	}

	private void Reset()
	{
		GetComponent<Collider2D>().isTrigger = true;
	}

	private void OnTriggerEnter2D(Collider2D other)
	{
		TryStart(other);
	}

	private void OnTriggerStay2D(Collider2D other)
	{
		// Retry here: covers "was drawing a spell when he entered" and "the zone was locked when he entered".
		TryStart(other);
	}

	private void OnTriggerExit2D(Collider2D other)
	{
		if (other.CompareTag(playerTag) && !m_running) m_fired = false;
	}

	private void TryStart(Collider2D other)
	{
		if (m_running || m_fired || !other.CompareTag(playerTag)) return;
		if (IsLocked) return;

		var controller = other.GetComponentInParent<PlayerController>();
		if (controller == null) return;
		if (controller.spellCast != null && controller.spellCast.IsDrawing) return;

		if (screenWipe == null) screenWipe = ScreenWipe.Current;
		m_fired = true;
		StartCoroutine(TransitionRoutine(controller));
	}

	private IEnumerator TransitionRoutine(PlayerController controller)
	{
		m_running = true;

		var body = controller.GetComponent<Rigidbody2D>();
		controller.canMove = false;
		if (body != null) body.linearVelocity = Vector2.zero;

		// Close the screen.
		if (screenWipe != null)
		{
			bool closed = false;
			screenWipe.Close(wipeStyle, closeDuration, () => closed = true);
			while (!closed) yield return null;
		}

		yield return new WaitForSecondsRealtime(holdTime);

		if (mode == AreaTransitionMode.LoadScene)
		{
			if (string.IsNullOrEmpty(targetSceneName))
			{
				Debug.LogWarning("AreaTransitionZone: no Target Scene Name set.", this);
				RestoreControl(controller, body);
				yield break;
			}

			// The screen is already closed: tell the next scene to open from black, then load.
			if (screenWipe != null) ScreenWipe.PrepareOpenInNextScene(wipeStyle, openDuration);
			SceneManager.LoadSceneAsync(targetSceneName);

			// The new scene takes over; this object is destroyed with the old one.
			yield break;
		}

		// Teleport inside the scene while the screen is covered.
		if (destination != null)
		{
			controller.transform.position = destination.position;
			if (body != null)
			{
				body.position = destination.position;
				body.linearVelocity = Vector2.zero;
			}
		}

		var cam = CameraFollow.Current;
		if (cam != null)
		{
			if (destinationZone != null) cam.SnapToDivision(destinationZone);
			else cam.SnapToTarget();
		}

		yield return new WaitForFixedUpdate();

		if (screenWipe != null)
		{
			bool opened = false;
			screenWipe.Open(wipeStyle, openDuration, () => opened = true);
			while (!opened) yield return null;
		}

		RestoreControl(controller, body);
	}

	private void RestoreControl(PlayerController controller, Rigidbody2D body)
	{
		controller.canMove = true;
		if (body != null) body.linearVelocity = Vector2.zero;
		m_running = false;
	}

	private void OnDrawGizmos()
	{
		var col = GetComponent<Collider2D>();
		if (col == null) return;

		Color zoneColor = IsLockedInEditor() ? new Color(1f, 0.3f, 0.3f) : new Color(0.2f, 0.9f, 1f);
		Gizmos.color = new Color(zoneColor.r, zoneColor.g, zoneColor.b, 0.25f);
		Gizmos.DrawCube(col.bounds.center, col.bounds.size);
		Gizmos.color = zoneColor;
		Gizmos.DrawWireCube(col.bounds.center, col.bounds.size);

		if (mode == AreaTransitionMode.TeleportWithinScene && destination != null)
		{
			Gizmos.color = Color.green;
			Gizmos.DrawLine(col.bounds.center, destination.position);
		}
	}

	private bool IsLockedInEditor()
	{
		return requiredClearedZone != null && !m_unlocked;
	}

#if UNITY_EDITOR
	private void OnValidate()
	{
		if (mode != AreaTransitionMode.LoadScene || string.IsNullOrEmpty(targetSceneName)) return;

		foreach (var scene in UnityEditor.EditorBuildSettings.scenes)
		{
			if (System.IO.Path.GetFileNameWithoutExtension(scene.path) == targetSceneName) return;
		}

		Debug.LogWarning("AreaTransitionZone: scene \"" + targetSceneName + "\" is not in Build Settings. Use Tools > Level > Add Transition Scenes To Build Settings.", this);
	}
#endif
}
