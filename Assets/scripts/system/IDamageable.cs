using UnityEngine;

public struct DamageInfo
{
	public int amount;

	public Vector2 knockback;
	public bool isProjectile;

	public DamageInfo(int amount, Vector2 knockback, bool isProjectile = false)
	{
		this.amount = amount;
		this.knockback = knockback;
		this.isProjectile = isProjectile;
	}
}

public interface IDamageable
{
	void TakeDamage(DamageInfo info);
}
