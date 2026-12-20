using UnityEngine;

/// <summary>
/// Shared base for enemies that fly (Raven, Blazard). EnemyBase assumes walking, ledges and pathfinding,
/// so this adds its own movement helpers: FlyTo, Orbit, StopFlying and ObstacleAvoid.
/// The prefab's Rigidbody2D must have Gravity Scale 0 (a warning appears in the Inspector if not).
/// Do not use FollowPathTo, MoveHorizontal or the ledge checks from a flyer.
/// </summary>
public abstract class FlyingEnemyBase : EnemyBase
{
	private const float avoidRayLength = 1.2f; //Length of the wall/ceiling feeler ray
	private const float avoidRayRadius = 0.3f; //Thickness of the feeler ray
	private const float avoidStrength = 1.6f; //How hard the heading bends away from terrain
	private const float arrivalSlowdown = 3f; //Speed per unit of distance when close to the target
	private const float orbitFollowSpeed = 9f; //Top speed used to chase the orbit point
	private const float orbitFollowAcceleration = 30f; //Acceleration used to chase the orbit point
	private const float orbitCeilingMargin = 0.6f; //Gap kept under a ceiling

	[Header("Flying")]
	[Tooltip("Orbit ring radius shown in the Scene view while selected.")]
	[SerializeField] private float gizmoOrbitRadius = 5f;

	private float m_orbitAngle;
	private bool m_orbitAngleReady;
	private float m_bobTimer;
	private Vector2 m_lastAvoidDirection = Vector2.right;

	/// <summary>Flyers never hop up toward a higher player.</summary>
	protected override bool ShouldHopToHigherPlayer => false;

	/// <summary>Flyers drive their own velocity inside attack routines.</summary>
	protected override bool FreezeDuringAttack => false;

	/// <summary>Stops the whole velocity (the base class only stops X, which is wrong in the air).</summary>
	protected void StopFlying()
	{
		Rb.linearVelocity = Vector2.zero;
	}

	protected override void StopHorizontal()
	{
		StopFlying();
	}

	/// <summary>
	/// Steers rb.linearVelocity smoothly toward a point and faces the direction of travel.
	/// Slows down on arrival, bends away from terrain with ObstacleAvoid.
	/// </summary>
	protected void FlyTo(Vector2 target, float speed, float acceleration)
	{
		Vector2 toTarget = target - (Vector2)transform.position;
		float distance = toTarget.magnitude;

		Vector2 desiredVelocity = Vector2.zero;
		if (distance > 0.05f)
		{
			Vector2 direction = ObstacleAvoid(toTarget / distance);
			desiredVelocity = direction * Mathf.Min(speed, distance * arrivalSlowdown);
		}

		Rb.linearVelocity = Vector2.MoveTowards(Rb.linearVelocity, desiredVelocity, acceleration * Time.fixedDeltaTime);

		if (Mathf.Abs(Rb.linearVelocity.x) > 0.3f)
			FaceDirection(Rb.linearVelocity.x);
	}

	/// <summary>
	/// Moves around a point on a horizontal ring with a sine-wave vertical bob. The start angle is offset by
	/// Personality so a flock never overlaps. Returns the point it is currently chasing.
	/// </summary>
	protected Vector2 Orbit(Vector2 center, float radius, float angularSpeedDegrees, float bobAmplitude, float bobSpeed)
	{
		if (!m_orbitAngleReady)
		{
			m_orbitAngle = Personality * 180f;
			m_orbitAngleReady = true;
		}

		m_orbitAngle += angularSpeedDegrees * Time.fixedDeltaTime;
		m_bobTimer += bobSpeed * Time.fixedDeltaTime;

		Vector2 point = new Vector2(
			center.x + Mathf.Cos(m_orbitAngle * Mathf.Deg2Rad) * radius,
			center.y + Mathf.Sin(m_bobTimer) * bobAmplitude);

		// Stay under ceilings: never aim above the first solid tile over the orbit point.
		if (!IgnoresTerrain && GroundMask.value != 0)
		{
			RaycastHit2D ceiling = Physics2D.Raycast(new Vector2(point.x, center.y), Vector2.up, Mathf.Max(0f, point.y - center.y) + orbitCeilingMargin, GroundMask);
			if (ceiling.collider != null)
				point.y = Mathf.Min(point.y, ceiling.point.y - orbitCeilingMargin);
		}

		FlyTo(point, orbitFollowSpeed, orbitFollowAcceleration);
		return point;
	}

	/// <summary>True for flyers that pass through walls, so they skip all wall and ceiling avoidance.</summary>
	protected virtual bool IgnoresTerrain => false;

	/// <summary>Casts a short ray along the wanted heading and bends it away from walls and ceilings.</summary>
	protected Vector2 ObstacleAvoid(Vector2 desiredDirection)
	{
		m_lastAvoidDirection = desiredDirection;
		if (IgnoresTerrain || GroundMask.value == 0 || desiredDirection.sqrMagnitude < 0.0001f) return desiredDirection;

		RaycastHit2D hit = Physics2D.CircleCast(transform.position, avoidRayRadius, desiredDirection, avoidRayLength, GroundMask);
		if (hit.collider == null) return desiredDirection;

		float closeness = 1f - Mathf.Clamp01(hit.distance / avoidRayLength);
		Vector2 bent = (desiredDirection + hit.normal * avoidStrength * closeness).normalized;
		m_lastAvoidDirection = bent;
		return bent;
	}

	private void OnValidate()
	{
		var body = GetComponent<Rigidbody2D>();
		if (body != null && body.gravityScale != 0f)
			Debug.LogWarning(name + ": a flying enemy needs Rigidbody2D Gravity Scale 0.", this);
	}

	protected override void OnDrawGizmosSelected()
	{
		base.OnDrawGizmosSelected();

		Gizmos.color = new Color(0.6f, 0.4f, 1f);
		Gizmos.DrawWireSphere(transform.position, gizmoOrbitRadius);

		Gizmos.color = Color.green;
		Gizmos.DrawLine(transform.position, (Vector2)transform.position + m_lastAvoidDirection * avoidRayLength);
		Gizmos.DrawWireSphere((Vector2)transform.position + m_lastAvoidDirection * avoidRayLength, avoidRayRadius);
	}
}
