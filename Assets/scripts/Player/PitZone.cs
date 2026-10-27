using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Put this on a GameObject with a BoxCollider2D set to "Is Trigger" and place it at the bottom of a pit.
/// When the player touches it they take damage and are put back on the ledge they fell from (PitRespawn).
/// Make the box wide enough to cover the whole pit, and tall enough that a fast fall can't skip through it.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class PitZone : MonoBehaviour
{
	private const int damage = 15; //Damage
	[Tooltip("Enemies that fall into the pit die (otherwise they would be stuck at the bottom and a wave could never finish).")]
	[SerializeField] private bool killEnemies = true;

	private static readonly List<PitZone> s_all = new List<PitZone>();
	private Collider2D m_col;

	private void Reset()
	{
		GetComponent<Collider2D>().isTrigger = true;
	}

	private void OnEnable()
	{
		m_col = GetComponent<Collider2D>();
		if (!s_all.Contains(this)) s_all.Add(this);
		PlatformerPathfinder.ClearCache(); // enemy routes must know about the pit
	}

	private void OnDisable()
	{
		s_all.Remove(this);
		PlatformerPathfinder.ClearCache();
	}

	/// <summary>True if the point is inside (or right at the edge of) any pit zone. Enemy pathfinding uses this to avoid pits.</summary>
	public static bool Contains(Vector2 p)
	{
		for (int i = 0; i < s_all.Count; i++)
		{
			PitZone z = s_all[i];
			if (z == null || z.m_col == null) continue;

			Bounds b = z.m_col.bounds;
			if (p.x >= b.min.x - 0.3f && p.x <= b.max.x + 0.3f && p.y >= b.min.y - 0.3f && p.y <= b.max.y + 0.3f)
				return true;
		}
		return false;
	}

	private void OnTriggerEnter2D(Collider2D other)
	{
		PitRespawn player = other.GetComponentInParent<PitRespawn>();
		if (player != null)
		{
			player.Fall(damage);
			return;
		}

		if (!killEnemies) return;

		EnemyBase enemy = other.GetComponentInParent<EnemyBase>();
		if (enemy != null) enemy.Kill();
	}

	private void OnDrawGizmos()
	{
		Collider2D c = GetComponent<Collider2D>();
		if (c == null) return;

		Gizmos.color = new Color(1f, 0f, 0f, 0.25f);
		Gizmos.DrawCube(c.bounds.center, c.bounds.size);
		Gizmos.color = Color.red;
		Gizmos.DrawWireCube(c.bounds.center, c.bounds.size);
	}
}
