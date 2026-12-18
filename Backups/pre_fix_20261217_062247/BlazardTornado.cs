using System;
using UnityEngine;

/// <summary>
/// The breakable tornado Blazard rides. It sits on the TornadoHurtbox object (the collider on the enemy layer), so Missile (trigger),
/// Beam and Sword all reach it through IDamageable. Hits do not hurt Blazard, they drain the storm integrity meter. At zero the
/// Broken event fires and Blazard crashes. Integrity slowly regenerates when the tornado has not been hit for a while.
/// Damage by source: Missile 1, Beam 3 per tick, Sword spin 4 per tick, Sword throw 15, Sword return 8.
/// </summary>
public class BlazardTornado : MonoBehaviour, IDamageable
{
	private const int missileIntegrityDamage = 1; //Integrity lost per Missile
	private const int beamIntegrityDamage = 3; //Integrity lost per Beam tick
	private const int swordSpinIntegrityDamage = 4; //Integrity lost per Sword spin tick
	private const int swordThrowIntegrityDamage = 15; //Integrity lost by the thrown Sword
	private const int swordReturnIntegrityDamage = 8; //Integrity lost by the returning Sword
	private const int defaultIntegrityDamage = 1; //Integrity lost by anything else
	private const float regenPerSecond = 3f; //Integrity regained per second
	private const float regenDelay = 2f; //Seconds without a hit before regeneration starts
	private const float hitPunchScale = 1.08f; //Visual size pulse on a hit
	private const float punchRecoverSpeed = 6f; //How fast the pulse settles

	[Header("Storm integrity")]
	[Tooltip("How much damage the tornado takes before it breaks.")]
	[SerializeField] private float maxIntegrity = 30f;

	[Header("Feedback")]
	[Tooltip("Optional. Pulses slightly on every hit.")]
	[SerializeField] private Transform visualToPunch;

	/// <summary>Raised once when integrity reaches zero.</summary>
	public event Action Broken;

	private float m_integrity;
	private float m_lastHitTime = -999f;
	private bool m_broken;
	private Vector3 m_restScale = Vector3.one;

	public float Integrity => m_integrity;
	public float MaxIntegrity => maxIntegrity;

	private void Awake()
	{
		m_integrity = maxIntegrity;
		if (visualToPunch != null) m_restScale = visualToPunch.localScale;
	}

	/// <summary>Refills integrity and re-arms the Broken event. Called when Blazard takes off again.</summary>
	public void ResetIntegrity()
	{
		m_integrity = maxIntegrity;
		m_broken = false;
		m_lastHitTime = -999f;
	}

	public void TakeDamage(DamageInfo info)
	{
		if (m_broken) return;

		m_integrity -= IntegrityDamageFor(info);
		m_lastHitTime = Time.time;

		if (visualToPunch != null) visualToPunch.localScale = m_restScale * hitPunchScale;

		if (m_integrity <= 0f)
		{
			m_integrity = 0f;
			m_broken = true;
			Broken?.Invoke();
		}
	}

	private static int IntegrityDamageFor(DamageInfo info)
	{
		switch (info.source)
		{
			case DamageSource.Missile:
				return missileIntegrityDamage;
			case DamageSource.Beam:
				return beamIntegrityDamage;
			case DamageSource.Sword:
				switch (info.swordPhase)
				{
					case SwordHitPhase.Throw: return swordThrowIntegrityDamage;
					case SwordHitPhase.Return: return swordReturnIntegrityDamage;
					default: return swordSpinIntegrityDamage;
				}
			default:
				return defaultIntegrityDamage;
		}
	}

	private void Update()
	{
		if (!m_broken && m_integrity < maxIntegrity && Time.time - m_lastHitTime >= regenDelay)
			m_integrity = Mathf.Min(maxIntegrity, m_integrity + regenPerSecond * Time.deltaTime);

		if (visualToPunch != null)
			visualToPunch.localScale = Vector3.Lerp(visualToPunch.localScale, m_restScale, punchRecoverSpeed * Time.deltaTime);
	}

	private void OnDrawGizmosSelected()
	{
		var box = GetComponent<BoxCollider2D>();
		if (box == null) return;

		Gizmos.color = Color.cyan;
		Gizmos.DrawWireCube(transform.TransformPoint(box.offset), Vector3.Scale(box.size, transform.lossyScale));
	}
}
