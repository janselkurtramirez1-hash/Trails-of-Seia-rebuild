using UnityEngine;

public class ShieldSkill : MonoBehaviour
{
	[SerializeField] private Transform player;
	[SerializeField] private Transform shieldVisual;
	[SerializeField] private float blockArcDegrees = 90f;
	[SerializeField] private float shieldDistance = 0.8f;
	[Tooltip("How long the shield stays up after casting.")]
	[SerializeField] private float activeDuration = 3f;

	public bool IsActive { get; private set; }
	public float FacingAngleDegrees { get; private set; }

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

	private void PositionVisual()
	{
		if (shieldVisual == null || player == null) return;

		Vector2 dir = new Vector2(
			Mathf.Cos(FacingAngleDegrees * Mathf.Deg2Rad),
			Mathf.Sin(FacingAngleDegrees * Mathf.Deg2Rad));
		shieldVisual.position = (Vector2)player.position + dir * shieldDistance;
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
