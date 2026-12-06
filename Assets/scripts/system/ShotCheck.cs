using UnityEngine;

/// <summary>
/// Shared "is the line of fire clear?" test used by every enemy that shoots (Ranger, Glop).
/// A projectile starting at 'from' and flying along 'direction' must not spawn inside terrain
/// and must not hit terrain before it covers 'distance'.
/// </summary>
public static class ShotCheck
{
	/// <summary>
	/// True if a shot fired from 'from' along 'direction' would reach 'distance' without touching the blocker mask,
	/// and wouldn't spawn inside a wall in the first place. An empty mask counts as clear.
	/// </summary>
	public static bool IsClear(Vector2 from, Vector2 direction, float distance, LayerMask blockers, float spawnDistance, float clearRadius)
	{
		if (blockers.value == 0) return true;

		Vector2 spawn = from + direction * spawnDistance;

		// The projectile would be killed the instant it appears.
		if (Physics2D.OverlapCircle(spawn, clearRadius, blockers) != null) return false;

		// A wall between the muzzle and the target (circle cast = respects the projectile's thickness at corners).
		float remaining = Mathf.Max(0f, distance - spawnDistance);
		RaycastHit2D hit = Physics2D.CircleCast(spawn, clearRadius, direction, remaining, blockers);
		return hit.collider == null;
	}
}
