using UnityEngine;

/// <summary>
/// Where a hit came from. Enemies use it to resist or weaken specific attacks.
/// </summary>
public enum DamageSource
{
	Melee,
	Missile,
	Beam,
	Sword
}

/// <summary>
/// Which part of the sword spell landed a Sword hit. None for every other source.
/// </summary>
public enum SwordHitPhase
{
	None,
	Spin,
	Throw,
	Return
}

/// <summary>
/// Data describing one hit. The trailing fields are optional so older calls still compile.
/// </summary>
public struct DamageInfo
{
	public int amount;

	public Vector2 knockback;
	public bool isProjectile;
	public DamageSource source;
	public float stunDuration;
	public SwordHitPhase swordPhase;

	public DamageInfo(int amount, Vector2 knockback, bool isProjectile = false, DamageSource source = DamageSource.Melee, float stunDuration = 0f, SwordHitPhase swordPhase = SwordHitPhase.None)
	{
		this.amount = amount;
		this.knockback = knockback;
		this.isProjectile = isProjectile;
		this.source = source;
		this.stunDuration = stunDuration;
		this.swordPhase = swordPhase;
	}
}

public interface IDamageable
{
	void TakeDamage(DamageInfo info);
}
