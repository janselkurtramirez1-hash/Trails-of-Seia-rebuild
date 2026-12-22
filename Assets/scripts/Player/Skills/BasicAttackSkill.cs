using UnityEngine;

public class BasicAttackSkill : MonoBehaviour
{
	[SerializeField] private Transform player;
	[Tooltip("The wand/pivotVisual object PenAimController already rotates to track the aim — drag your existing 'Wand' object here. Bolts spawn from its position/rotation. Leave empty to fall back to player position + spawnDistance.")]
	[SerializeField] private Transform wandTip;
	[SerializeField] private GameObject energyBallPrefab;
	[Tooltip("Scene VFX parented to the wand tip. Played once per shot.")]
	[SerializeField] private SpellVfxGroup muzzleVfx;
	private static readonly float[] fireRates = { 6f, 7f, 8f, 9f }; //Shots per second at fire rate upgrade 0 to 3
	private const float spawnDistance = 0.5f; //Spawn distance
	private const int poolSize = 20; //Pool size

	private float m_cooldown;

	private void Start()
	{
		if (energyBallPrefab != null && PoolManager.instance != null)
			PoolManager.instance.CreatePool(energyBallPrefab, poolSize);
	}

	private void Update()
	{
		if (m_cooldown > 0f) m_cooldown -= Time.deltaTime;
	}

	public void TryFire(Vector2 aimDirection, float aimAngleDegrees)
	{
		if (m_cooldown > 0f) return;
		if (energyBallPrefab == null || PoolManager.instance == null) return;

		float fireRate = fireRates[Mathf.Clamp(SkillTreeManager.Level(SkillId.BasicAttack), 0, fireRates.Length - 1)];
		m_cooldown = 1f / Mathf.Max(fireRate, 0.01f);

		if (muzzleVfx != null)
			muzzleVfx.Play();

		Vector2 spawnPos = wandTip != null
			? (Vector2)wandTip.position
			: (Vector2)player.position + aimDirection * spawnDistance;

		PoolManager.instance.ReuseObject(energyBallPrefab, spawnPos, Quaternion.Euler(0f, 0f, aimAngleDegrees));
		Sfx.Play("bolt_skill_shot", 0.36f, 0.09f);
	}
}
