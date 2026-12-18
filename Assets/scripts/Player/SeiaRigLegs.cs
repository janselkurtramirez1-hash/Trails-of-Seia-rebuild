using UnityEngine;

/// <summary>
/// Procedural walk for the cutout rig's legs. Runs on the rig root, only touches pelvis and legs,
/// so attacking / aiming (SeiaRigAim) keeps working on the upper body at the same time.
/// </summary>
[DefaultExecutionOrder(50)]
public class SeiaRigLegs : MonoBehaviour
{
	[Header("Walk (rig units)")]
	[SerializeField] private float stride = 0.8f;      // how far each foot swings from the middle
	[SerializeField] private float stepHeight = 0.8f;  // how high a foot lifts
	[SerializeField] private float crouch = 0.35f;     // hips drop so the legs can reach
	[SerializeField] private float cadence = 2.8f;     // walk cycles per second at full speed
	[SerializeField] private float fullSpeed = 7f;
	[SerializeField] private float blendSpeed = 10f;

	[Header("Side step while attacking")]
	[SerializeField] private float sideStepLength = 0.35f; // how far each foot steps from its standing spot
	[SerializeField] private float sideStepLift = 0.25f;   // how high the stepping foot lifts
	[SerializeField] private float sideStepCadence = 2.4f; // step-and-follow cycles per second

	private SeiaRigAim m_aim;
	private float m_crab;

	private class Leg
	{
		public Transform hip, knee, ankle;
		public Quaternion hipRest, kneeRest, ankleRest;
		public Vector3 hipPosRest;
		public float straightLength, straightAngle;
		public Vector2 ankleStart;
		public float len1, len2, angle1, angle2, hipX;
	}

	private PlayerController m_player;
	private Rigidbody2D m_body;
	private Collider2D m_collider;
	private Transform m_pelvis;
	private Vector3 m_pelvisRest;
	private Leg m_left, m_right;
	private float m_phase, m_weight;

	private void Awake()
	{
		m_player = GetComponentInParent<PlayerController>();
		m_body = m_player.GetComponent<Rigidbody2D>();
		m_collider = m_player.GetComponent<Collider2D>();
		m_aim = GetComponent<SeiaRigAim>();
		m_pelvis = Find("Pelvis");
		m_pelvisRest = m_pelvis.localPosition;
		m_left = Build("L");
		m_right = Build("R");
	}

	private Leg Build(string side)
	{
		var leg = new Leg { hip = Find(side + "_Hip"), knee = Find(side + "_Knee"), ankle = Find(side + "_Ankle") };
		leg.hipRest = leg.hip.localRotation;
		leg.kneeRest = leg.knee.localRotation;
		leg.ankleRest = leg.ankle.localRotation;
		Vector2 h = Point(leg.hip), k = Point(leg.knee), a = Point(leg.ankle);
		leg.ankleStart = a;
		leg.hipX = h.x;
		leg.hipPosRest = leg.hip.localPosition;
		leg.straightLength = Vector2.Distance(h, a);
		leg.straightAngle = Angle(a - h);
		leg.len1 = Vector2.Distance(h, k);
		leg.len2 = Vector2.Distance(k, a);
		leg.angle1 = Angle(k - h);
		leg.angle2 = Angle(a - k);
		return leg;
	}

	private void LateUpdate()
	{
		float vx = m_body.linearVelocity.x;
		bool walking = m_player.isGrounded && !m_player.isDashing && Mathf.Abs(vx) > 0.2f;
		m_weight = Mathf.MoveTowards(m_weight, walking ? 1f : 0f, blendSpeed * Time.deltaTime);

		m_crab = Mathf.MoveTowards(m_crab, m_aim != null && m_aim.IsAiming ? 1f : 0f, blendSpeed * Time.deltaTime);

		// Walking backwards (aiming behind you) plays the cycle in reverse.
		float direction = Mathf.Sign(vx * transform.lossyScale.x);
		if (walking)
			m_phase = Mathf.Repeat(m_phase + direction * Mathf.Lerp(cadence, sideStepCadence, m_crab) * Mathf.Clamp01(Mathf.Abs(vx) / fullSpeed) * Time.deltaTime, 1f);

		// Small bob: hips are highest as one leg passes under the body.
		float bob = Mathf.Abs(Mathf.Cos(m_phase * Mathf.PI * 2f)) * Mathf.Lerp(0.15f, 0.06f, m_crab);
		m_pelvis.localPosition = m_pelvisRest + Vector3.down * ((crouch * (1f - m_crab) + bob) * m_weight);

		Pose(m_left, m_phase);
		Pose(m_right, Mathf.Repeat(m_phase + 0.5f, 1f));
	}

	private void Pose(Leg leg, float phase)
	{
		leg.hip.localPosition = leg.hipPosRest;
		leg.hip.localRotation = leg.hipRest;
		leg.knee.localRotation = leg.kneeRest;
		leg.ankle.localRotation = leg.ankleRest;
		if (m_weight <= 0f) return;

		float t = phase * Mathf.PI * 2f;
		float lift = Mathf.Max(0f, Mathf.Sin(t)) * stepHeight; // one foot lifts while the other stays planted
		// Each foot stays on its own side of the body, so they never cross.
		float x = Mathf.Lerp(leg.ankleStart.x, leg.hipX, 0.35f) - Mathf.Cos(t) * stride;
		Vector2 target = new Vector2(x, leg.ankleStart.y + lift + GroundOffset(x));

		Vector2 hip = Point(leg.hip);
		Vector2 to = target - hip;
		float dist = Mathf.Clamp(to.magnitude, Mathf.Abs(leg.len1 - leg.len2) + 0.01f, (leg.len1 + leg.len2) * 0.999f);
		float cos = (leg.len1 * leg.len1 + dist * dist - leg.len2 * leg.len2) / (2f * leg.len1 * dist);
		float outward = leg == m_left ? 1f : -1f; // front view: knees bend out to their own side
		float thigh = Angle(to) + outward * Mathf.Acos(Mathf.Clamp(cos, -1f, 1f)) * Mathf.Rad2Deg;
		float rad = thigh * Mathf.Deg2Rad;
		Vector2 knee = hip + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * leg.len1;
		float shin = Angle(hip + to.normalized * dist - knee);

		float hipZ = Mathf.DeltaAngle(leg.angle1, thigh);
		float kneeZ = Mathf.DeltaAngle(leg.angle2, shin) - hipZ;
		leg.hip.localRotation = Quaternion.Slerp(leg.hipRest, Quaternion.Euler(0f, 0f, hipZ), m_weight);
		leg.knee.localRotation = Quaternion.Slerp(leg.kneeRest, Quaternion.Euler(0f, 0f, kneeZ), m_weight);
		// Keep the sole flat on the floor.
		leg.ankle.localRotation = Quaternion.Slerp(leg.ankleRest, Quaternion.Euler(0f, 0f, -(hipZ + kneeZ)), m_weight);

		if (m_crab > 0f) SideStep(leg, t);
	}

	// Step and follow: one foot steps out, then the other follows. The legs stay straight.
	private void SideStep(Leg leg, float t)
	{
		// Her standing pose is the widest the legs can go, so the swing is centred a step INWARD from it:
		// the outer end of the swing lands exactly on the standing spot and never goes past it.
		float inward = leg == m_left ? -1f : 1f;
		float x = leg.ankleStart.x + inward * sideStepLength - Mathf.Cos(t) * sideStepLength;
		float y = leg.ankleStart.y + Mathf.Max(0f, Mathf.Sin(t)) * sideStepLift + GroundOffset(x);

		Vector2 hip = Point(leg.hip);
		float dx = Mathf.Clamp(x - hip.x, -leg.straightLength * 0.9f, leg.straightLength * 0.9f);
		float drop = Mathf.Sqrt(leg.straightLength * leg.straightLength - dx * dx);
		float hipZ = Mathf.DeltaAngle(leg.straightAngle, Angle(new Vector2(dx, -drop)));

		// Slide the hip (hidden under the skirt) so the foot lands exactly where it should.
		float raise = (y - (hip.y - drop)) * m_weight * m_crab;
		leg.hip.localPosition = leg.hipPosRest + Vector3.up * raise;
		leg.hip.localRotation = Quaternion.Slerp(leg.hip.localRotation, Quaternion.Euler(0f, 0f, hipZ * m_weight), m_crab);
		leg.knee.localRotation = Quaternion.Slerp(leg.knee.localRotation, leg.kneeRest, m_crab);
		leg.ankle.localRotation = Quaternion.Slerp(leg.ankle.localRotation, Quaternion.Euler(0f, 0f, -hipZ * m_weight), m_crab);
	}

	// Physics raycast: how much higher/lower the floor is under this foot than under the body.
	private float GroundOffset(float rigX)
	{
		float feetY = m_collider.bounds.min.y;
		float worldX = transform.TransformPoint(new Vector3(rigX, 0f, 0f)).x;
		var hit = Physics2D.Raycast(new Vector2(worldX, feetY + 0.3f), Vector2.down, 0.6f, m_player.GroundMask);
		if (!hit || hit.distance <= 0f) return 0f;
		return Mathf.Clamp(hit.point.y - feetY, -0.15f, 0.15f) / Mathf.Abs(transform.lossyScale.y);
	}

	private Vector2 Point(Transform t) => transform.InverseTransformPoint(t.position);

	private static float Angle(Vector2 v) => Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg;

	private Transform Find(string boneName)
	{
		foreach (var t in GetComponentsInChildren<Transform>(true))
			if (t.name == boneName) return t;
		return null;
	}
}
