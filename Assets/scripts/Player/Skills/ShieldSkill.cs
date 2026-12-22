using UnityEngine;

[DefaultExecutionOrder(200)] // after SeiaRigAim, so the shield sits on the wand tip of the current frame
public class ShieldSkill : MonoBehaviour, ISkillCooldown
{
	[SerializeField] private Transform player;
	[SerializeField] private Transform shieldVisual;
	private const float baseBlockArcDegrees = 90f; //Block arc degrees
	private const float wideBlockArcDegrees = 160f; //Block arc degrees from upgrade 3
	private const float shieldDistance = 0.8f; //Shield distance
	private const float baseActiveDuration = 3f; //Active duration
	private const float longActiveDuration = 5f; //Active duration from upgrade 2
	private const int barrierHealth = 20; //Damage the barrier absorbs per cast (upgrade 1)

	public bool IsActive { get; private set; }
	public float FacingAngleDegrees { get; private set; }

	private float ActiveDuration => SkillTreeManager.Level(SkillId.Shield) >= 2 ? longActiveDuration : baseActiveDuration;
	private float BlockArcDegrees => SkillTreeManager.Level(SkillId.Shield) >= 3 ? wideBlockArcDegrees : baseBlockArcDegrees;
	private int m_barrier;

	/// <summary>Health left on the barrier of the current cast (upgrade 1). 0 without the upgrade.</summary>
	public int BarrierHealth => m_barrier;

	public float CooldownRemaining => IsActive ? Mathf.Max(0f, m_activeTimer) : 0f;
	public float CooldownDuration => ActiveDuration;

	private float m_activeTimer;

	private void Awake()
	{

		if (shieldVisual != null)
			shieldVisual.SetParent(null, true);
	}

	public void Activate(float startAngleDegrees)
	{
		IsActive = true;
		m_activeTimer = ActiveDuration;
		m_barrier = SkillTreeManager.Level(SkillId.Shield) >= 1 ? barrierHealth : 0;
		FacingAngleDegrees = startAngleDegrees;

		if (shieldVisual != null) shieldVisual.gameObject.SetActive(true);
		PositionVisual();
		Sfx.Play("shield_skill_up", 0.78f, 0.04f);
	}

	public void Deactivate()
	{
		IsActive = false;
		m_barrier = 0;
		if (shieldVisual != null) shieldVisual.gameObject.SetActive(false);
	}

	public void SetAim(float aimAngleDegrees)
	{
		if (!IsActive) return;
		FacingAngleDegrees = aimAngleDegrees;
		PositionVisual();
	}

	private void Update()
	{
		if (!IsActive) return;

		m_activeTimer -= Time.deltaTime;
		if (m_activeTimer <= 0f)
		{
			Deactivate();
		}
	}

	private Transform m_tip;

	/// <summary>Tip of the wand on the rig; the shield is held there. Null if there is no rig.</summary>
	private Transform StaffTip
	{
		get
		{
			if (m_tip == null)
			{
				var rig = player != null ? player.GetComponentInChildren<SeiaRigAim>(true) : null;
				if (rig == null) rig = FindAnyObjectByType<SeiaRigAim>();
				if (rig != null) m_tip = rig.StaffTip;
			}
			return m_tip;
		}
	}

	//Keeps the shield glued to the wand tip after the rig has posed for this frame.
	private void LateUpdate()
	{
		if (IsActive) PositionVisual();
	}

	private void PositionVisual()
	{
		if (shieldVisual == null || player == null) return;

		Vector2 dir = new Vector2(
			Mathf.Cos(FacingAngleDegrees * Mathf.Deg2Rad),
			Mathf.Sin(FacingAngleDegrees * Mathf.Deg2Rad));
		Transform tip = StaffTip;
		shieldVisual.position = tip != null ? (Vector2)tip.position : (Vector2)player.position + dir * shieldDistance;
		shieldVisual.rotation = Quaternion.Euler(0f, 0f, FacingAngleDegrees);
	}

	/// <summary>Soaks up damage with the barrier (upgrade 1) while the shield is up. Returns the damage that gets through.</summary>
	public int AbsorbDamage(int amount)
	{
		if (!IsActive || m_barrier <= 0) return amount;

		int absorbed = Mathf.Min(amount, m_barrier);
		m_barrier -= absorbed;
		if (m_barrier <= 0)
			Sfx.Play("shield_skill_break", 0.85f, 0.04f);
		return amount - absorbed;
	}

	public bool TryBlock(Vector2 incomingDirectionFromAttacker)
	{
		if (!IsActive) return false;

		Vector2 towardAttacker = -incomingDirectionFromAttacker;
		float incomingAngle = Mathf.Atan2(towardAttacker.y, towardAttacker.x) * Mathf.Rad2Deg;
		float diff = Mathf.Abs(Mathf.DeltaAngle(FacingAngleDegrees, incomingAngle));

		bool blocked = diff <= BlockArcDegrees / 2f;
		if (blocked)
		{
			Sfx.Play("shield_skill_block", 0.85f, 0.05f);
			Hitstop.Trigger(0.045f, 0.05f);
			if (CameraFollow.Current != null) CameraFollow.Current.Shake(0.14f, 0.12f);
		}
		return blocked;
	}
}
