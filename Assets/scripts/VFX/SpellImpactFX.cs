using UnityEngine;

/// <summary>
/// Plays the impact VFX objects that live in the scene. No prefab is instantiated: each slot is a real
/// object in the hierarchy, so the particles can be tweaked in the Inspector while the game runs.
/// </summary>
public class SpellImpactFX : MonoBehaviour
{
	public static SpellImpactFX instance;

	[Tooltip("Scene VFX slots, cycled one per hit so overlapping impacts do not cut each other off.")]
	[SerializeField] private SpellVfxGroup[] slots;

	private int m_next;

	private void Awake()
	{
		instance = this;
	}

	private void OnDestroy()
	{
		if (instance == this)
			instance = null;
	}

	public void PlayAt(Vector2 point)
	{
		if (slots == null || slots.Length == 0) return;

		SpellVfxGroup slot = slots[m_next];
		m_next = (m_next + 1) % slots.Length;
		if (slot == null) return;

		Vector3 position = slot.transform.position;
		slot.transform.position = new Vector3(point.x, point.y, position.z);
		slot.Play();
	}
}
