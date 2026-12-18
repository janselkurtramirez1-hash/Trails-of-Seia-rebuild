using UnityEngine;

[DefaultExecutionOrder(200)] // after SeiaRigAim, so the shield sits on the wand tip of the current frame
public class ShieldSkill : MonoBehaviour, ISkillCooldown
{
	[SerializeField] private Transform player;
	[SerializeField] private Transform shieldVisual;
	private const float blockArcDegrees = 90f; //Block arc degrees
	private const float shieldDistance = 0.8f; //Shield distance
	private const float activeDuration = 3f; //Active duration

	public bool IsActive { get; private set; }
	public float FacingAngleDegrees { get; private set; }

	public float CooldownRemaining => IsActive ? Mathf.Max(0f, m_activeTimer) : 0f;
	public float CooldownDuration => activeDuration;

	private float m_activeTimer;

	private void Awake()
	{

		if (shieldVisual != null)
			shieldVisual.SetParent(null, true);
	}

	public void Activate(float startAngleDegrees)
	{
		IsActive = true;
		m_activeTimer = activeDuration;
		FacingAngleDegrees = startAngleDegrees;

		if (shieldVisual != null) shieldVisual.gameObject.SetActive(true);
		PositionVisual();
	}

	public void Deactivate()
	{
		IsActive = false;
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

	public bool TryBlock(Vector2 incomingDirectionFromAttacker)
	{
		if (!IsActive) return false;

		Vector2 towardAttacker = -incomingDirectionFromAttacker;
		float incomingAngle = Mathf.Atan2(towardAttacker.y, towardAttacker.x) * Mathf.Rad2Deg;
		float diff = Mathf.Abs(Mathf.DeltaAngle(FacingAngleDegrees, incomingAngle));

		return diff <= blockArcDegrees / 2f;
	}
}
