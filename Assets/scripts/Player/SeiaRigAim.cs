using UnityEngine;

/// <summary>
/// Puts the cutout rig's head, staff and hands on the cursor, but only while the player is
/// clicking (basic attack / draw held), the beam is active, or the shield is active.
/// Runs in LateUpdate so it layers on top of whatever the Animator is playing, and blends in/out.
/// Put it on the rig root (the object with the Animator). Bones are found by name if left empty.
/// </summary>
/// <remarks>
/// The Animator must animate (or have write-defaults reset) the rotations of the bones this drives
/// (Spine, Head, both shoulders/elbows/wrists), otherwise the previous frame's aim pose sticks.
/// The idle clip already animates all of them.
/// </remarks>
[DisallowMultipleComponent]
[DefaultExecutionOrder(100)]
public class SeiaRigAim : MonoBehaviour
{
	private class Arm
	{
		public Transform shoulder, elbow, wrist;
		public float len1, len2, restAngle1, restAngle2, bendSign = 1f;
	}

	[Header("Sources (auto-found if empty)")]
	[SerializeField] private PenAimController aim;
	[SerializeField] private BeamSkill beam;
	[SerializeField] private ShieldSkill shield;

	[Header("Bones (auto-found by name if empty)")]
	[SerializeField] private Transform spine;
	[SerializeField] private Transform head;
	[SerializeField] private Transform staff;
	[Tooltip("Where bolts, the beam and the shield come from: a child of the Staff bone at the top of the wand (found by the name 'StaffTip' if empty).")]
	[SerializeField] private Transform staffTip;
	[Tooltip("Point on the staff where the left wrist sits (child of the Staff bone).")]
	[SerializeField] private Transform leftGrip;
	[SerializeField] private Transform rightShoulder;
	[SerializeField] private Transform rightElbow;
	[SerializeField] private Transform rightWrist;
	[SerializeField] private Transform leftShoulder;
	[SerializeField] private Transform leftElbow;
	[SerializeField] private Transform leftWrist;

	[Header("Tuning")]
	[Tooltip("Angle of the staff in the art when the rig is at rest, in degrees above horizontal (facing right).")]
	[SerializeField] private float staffRestAngle = 40.6f;
	[Range(0f, 1f)] [SerializeField] private float headFollow = 0.45f;
	[SerializeField] private float headMaxAngle = 35f;
	[Range(0f, 1f)] [SerializeField] private float spineFollow = 0.1f;
	[SerializeField] private float spineMaxAngle = 8f;
	[Tooltip("How fast the pose blends in when aiming starts / out when it stops.")]
	[SerializeField] private float blendInSpeed = 14f;
	[SerializeField] private float blendOutSpeed = 7f;
	[Tooltip("How quickly the aim follows the cursor (higher = snappier).")]
	[SerializeField] private float aimSmoothing = 25f;
	[Tooltip("The staff/arm pose stops rising at this angle so the right arm never has to stretch past its reach. The aim itself (AimAngle) is not clamped.")]
	[SerializeField] private float maxUpAngle = 80f;

	public bool IsAiming => m_weight > 0.001f;

	/// <summary>Current aim angle in degrees (0 = level, negative = aiming down), in the rig's facing space.</summary>
	public float AimAngle => m_angle;

	/// <summary>The top of the wand. Skills read this to know where to spawn from.</summary>
	public Transform StaffTip
	{
		get
		{
			if (staffTip == null) staffTip = FindBone("StaffTip");
			return staffTip;
		}
	}

	private float m_weight;
	private float m_angle;
	private bool m_hasAngle;
	private bool m_flipped;
	private float m_baseScaleX;

	private Arm m_right;
	private Arm m_left;
	private Vector3 m_pivotInSpine;   // staff pivot (midpoint between the two grips) in the spine's local space
	private Vector2 m_gripOffset;     // left grip relative to the staff bone, in the staff's local space

	private void Awake()
	{
		m_baseScaleX = Mathf.Abs(transform.localScale.x);

		var player = GetComponentInParent<PlayerController>();
		Transform searchRoot = player != null ? player.transform : null;

		if (aim == null && searchRoot != null) aim = searchRoot.GetComponentInChildren<PenAimController>(true);
		if (aim == null) aim = FindAnyObjectByType<PenAimController>();
		if (beam == null && searchRoot != null) beam = searchRoot.GetComponentInChildren<BeamSkill>(true);
		if (beam == null) beam = FindAnyObjectByType<BeamSkill>();
		if (shield == null && searchRoot != null) shield = searchRoot.GetComponentInChildren<ShieldSkill>(true);
		if (shield == null) shield = FindAnyObjectByType<ShieldSkill>();

		if (spine == null) spine = FindBone("Spine");
		if (head == null) head = FindBone("Head");
		if (staff == null) staff = FindBone("Staff");
		if (leftGrip == null) leftGrip = FindBone("L_Grip");
		if (rightShoulder == null) rightShoulder = FindBone("R_Shoulder");
		if (rightElbow == null) rightElbow = FindBone("R_Elbow");
		if (rightWrist == null) rightWrist = FindBone("R_Wrist");
		if (leftShoulder == null) leftShoulder = FindBone("L_Shoulder");
		if (leftElbow == null) leftElbow = FindBone("L_Elbow");
		if (leftWrist == null) leftWrist = FindBone("L_Wrist");

		m_right = BuildArm(rightShoulder, rightElbow, rightWrist);
		m_left = BuildArm(leftShoulder, leftElbow, leftWrist);

		if (spine != null && rightWrist != null && leftGrip != null && staff != null)
		{
			Vector3 mid = (rightWrist.position + leftGrip.position) * 0.5f;
			m_pivotInSpine = spine.InverseTransformPoint(mid);
			m_gripOffset = leftGrip.localPosition;
		}
	}

	private Arm BuildArm(Transform shoulder, Transform elbow, Transform wrist)
	{
		if (shoulder == null || elbow == null || wrist == null) return null;

		var arm = new Arm { shoulder = shoulder, elbow = elbow, wrist = wrist };
		Vector2 s = RigPoint(shoulder);
		Vector2 e = RigPoint(elbow);
		Vector2 w = RigPoint(wrist);
		arm.len1 = Vector2.Distance(s, e);
		arm.len2 = Vector2.Distance(e, w);
		arm.restAngle1 = Mathf.Atan2(elbow.localPosition.y, elbow.localPosition.x) * Mathf.Rad2Deg;
		arm.restAngle2 = Mathf.Atan2(wrist.localPosition.y, wrist.localPosition.x) * Mathf.Rad2Deg;

		Vector2 sw = w - s;
		Vector2 se = e - s;
		float cross = sw.x * se.y - sw.y * se.x;
		arm.bendSign = cross >= 0f ? 1f : -1f;
		return arm;
	}

	private Transform FindBone(string boneName)
	{
		foreach (var t in GetComponentsInChildren<Transform>(true))
			if (t.name == boneName) return t;
		return null;
	}

	private bool WantsAim()
	{
		if (aim == null) return false;
		if (InputSystem.BasicAttackHeld()) return true;
		if (beam != null && beam.IsActive) return true;
		if (shield != null && shield.IsActive) return true;
		return false;
	}

	private void LateUpdate()
	{
		bool wants = WantsAim();
		float dt = Time.unscaledDeltaTime;

		m_weight = Mathf.MoveTowards(m_weight, wants ? 1f : 0f, (wants ? blendInSpeed : blendOutSpeed) * dt);

		if (m_weight <= 0.0001f)
		{
			m_weight = 0f;
			m_hasAngle = false;
			if (m_flipped)
			{
				m_flipped = false;
				SetFlip(false);
			}
			return;
		}

		if (aim == null) return;

		float w = m_weight * m_weight * (3f - 2f * m_weight); // smoothstep

		// Aim direction in the parent's (player's) facing space: +x = the way the player faces.
		Vector2 d = aim.AimDirection;
		Transform par = transform.parent;
		Vector2 dp = par != null ? (Vector2)par.InverseTransformVector(d) : d;
		if (dp.sqrMagnitude > 0.0001f) dp.Normalize();

		// Aiming behind the player: mirror the rig for as long as the aim is active.
		if (wants && Mathf.Abs(dp.x) > 0.05f) m_flipped = dp.x < 0f;
		SetFlip(m_flipped);

		float forward = m_flipped ? -dp.x : dp.x;
		float target = Mathf.Atan2(dp.y, Mathf.Max(0.0001f, forward)) * Mathf.Rad2Deg; // -90..90
		m_angle = m_hasAngle ? Mathf.Lerp(m_angle, target, 1f - Mathf.Exp(-aimSmoothing * dt)) : target;
		m_hasAngle = true;

		// Body and head lean a little toward the aim (added on top of the animation).
		if (spine != null)
			AddZ(spine, Mathf.Clamp(m_angle * spineFollow, -spineMaxAngle, spineMaxAngle) * w);
		if (head != null)
			AddZ(head, Mathf.Clamp(m_angle * headFollow, -headMaxAngle, headMaxAngle) * w);

		AimStaffAndArms(w);
	}

	private void AimStaffAndArms(float w)
	{
		if (m_right == null || m_left == null || staff == null || leftGrip == null || spine == null) return;

		float staffLocal = SignedZ(staff);
		float staffAbs = Mathf.Min(m_angle, maxUpAngle) - staffRestAngle;            // wanted absolute angle of the staff bone
		float wristAbs = staffAbs - staffLocal;                // so the wrist bone carries it

		// The staff turns about the midpoint between the two hands, which stays with the chest,
		// so both arms can keep hold of it at any angle.
		Vector2 pivot = RigPoint(spine.TransformPoint(m_pivotInSpine));
		Vector2 half = Rotate(m_gripOffset * 0.5f, staffAbs);
		Vector2 rightGripTarget = pivot - half;

		SolveArm(m_right, rightGripTarget, wristAbs, w);

		// The right wrist now sits where it should; the left grip rides on the staff from there.
		// Always at full weight and matched to the staff's current angle (not the final one), so the left hand stays on the grip while the pose blends in and out.
		SolveArm(m_left, RigPoint(leftGrip), AbsZ(staff), 1f);
	}

	private void SolveArm(Arm arm, Vector2 target, float wristAbs, float w)
	{
		Vector2 s = RigPoint(arm.shoulder);
		Vector2 toT = target - s;
		float dist = Mathf.Clamp(toT.magnitude, 0.001f, (arm.len1 + arm.len2) * 0.999f);
		float baseAngle = Mathf.Atan2(toT.y, toT.x) * Mathf.Rad2Deg;

		float cosA = (arm.len1 * arm.len1 + dist * dist - arm.len2 * arm.len2) / (2f * arm.len1 * dist);
		float a = Mathf.Acos(Mathf.Clamp(cosA, -1f, 1f)) * Mathf.Rad2Deg;

		float seg1 = baseAngle + arm.bendSign * a;
		Vector2 e = s + new Vector2(Mathf.Cos(seg1 * Mathf.Deg2Rad), Mathf.Sin(seg1 * Mathf.Deg2Rad)) * arm.len1;
		Vector2 reach = s + toT.normalized * dist;
		Vector2 ew = reach - e;
		float seg2 = Mathf.Atan2(ew.y, ew.x) * Mathf.Rad2Deg;

		float shoulderLocal = Mathf.DeltaAngle(AbsZ(arm.shoulder.parent), seg1 - arm.restAngle1);
		SetZ(arm.shoulder, Mathf.LerpAngle(SignedZ(arm.shoulder), shoulderLocal, w));

		float elbowLocal = Mathf.DeltaAngle(AbsZ(arm.shoulder), seg2 - arm.restAngle2);
		SetZ(arm.elbow, Mathf.LerpAngle(SignedZ(arm.elbow), elbowLocal, w));

		float wristLocal = Mathf.DeltaAngle(AbsZ(arm.elbow), wristAbs);
		SetZ(arm.wrist, Mathf.LerpAngle(SignedZ(arm.wrist), wristLocal, w));
	}

	private void SetFlip(bool flipped)
	{
		Vector3 s = transform.localScale;
		s.x = m_baseScaleX * (flipped ? -1f : 1f);
		transform.localScale = s;
	}

	private Vector2 RigPoint(Vector3 worldPoint)
	{
		Vector3 p = transform.InverseTransformPoint(worldPoint);
		return new Vector2(p.x, p.y);
	}

	private Vector2 RigPoint(Transform t)
	{
		return RigPoint(t.position);
	}

	private static Vector2 Rotate(Vector2 v, float degrees)
	{
		float r = degrees * Mathf.Deg2Rad;
		float c = Mathf.Cos(r), s = Mathf.Sin(r);
		return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
	}

	private static float SignedZ(Transform t)
	{
		return Mathf.DeltaAngle(0f, t.localEulerAngles.z);
	}

	/// <summary>Sum of local z rotations from t up to (not including) the rig root.</summary>
	private float AbsZ(Transform t)
	{
		float sum = 0f;
		while (t != null && t != transform)
		{
			sum += SignedZ(t);
			t = t.parent;
		}
		return sum;
	}

	private static void SetZ(Transform t, float z)
	{
		t.localRotation = Quaternion.Euler(0f, 0f, z);
	}

	private static void AddZ(Transform t, float delta)
	{
		SetZ(t, SignedZ(t) + delta);
	}
}
