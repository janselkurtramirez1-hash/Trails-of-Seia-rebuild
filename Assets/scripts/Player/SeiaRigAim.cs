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
	[SerializeField] private SpellCastController spellCast;
	[SerializeField] private PlayerController playerController;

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

	[Header("Heavy Beam Pivoting & Recoil")]
	[Tooltip("Degrees the staff lags behind fast sweeping motion while firing.")]
	[SerializeField] private float beamLagDegrees = 10f;
	[Tooltip("Backward spine lean in degrees while firing the beam.")]
	[SerializeField] private float beamSpineLeanBack = 11f;
	[Tooltip("Rig position kickback units during sustained beam fire.")]
	[SerializeField] private float beamKickbackUnits = 0.16f;
	[Tooltip("Initial recoil whip impulse on the exact frame the beam erupts.")]
	[SerializeField] private float beamBurstKick = 0.36f;

	[Header("Spell Casting Animation")]
	[SerializeField] private float castAnticipationLift = 28f;
	[SerializeField] private float castSpineLift = 7f;
	[SerializeField] private float castSwayAmount = 6f;
	[SerializeField] private float castFlourishKick = 24f;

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
	private float m_prevAngle;
	private float m_angularVel;
	private bool m_hasAngle;
	private bool m_flipped;
	private float m_baseScaleX;
	private Vector3 m_baseLocalPos;
	private float m_recoilImpulse;
	private float m_castFlourish;
	private bool m_subscribed;

	private Arm m_right;
	private Arm m_left;
	private Vector3 m_pivotInSpine;   // staff pivot (midpoint between the two grips) in the spine's local space
	private Vector2 m_gripOffset;     // left grip relative to the staff bone, in the staff's local space

	private void Awake()
	{
		m_baseScaleX = Mathf.Abs(transform.localScale.x);
		m_baseLocalPos = transform.localPosition;

		var player = GetComponentInParent<PlayerController>();
		playerController = player;
		Transform searchRoot = player != null ? player.transform : null;

		if (aim == null && searchRoot != null) aim = searchRoot.GetComponentInChildren<PenAimController>(true);
		if (aim == null) aim = FindAnyObjectByType<PenAimController>();
		if (beam == null && searchRoot != null) beam = searchRoot.GetComponentInChildren<BeamSkill>(true);
		if (beam == null) beam = FindAnyObjectByType<BeamSkill>();
		if (shield == null && searchRoot != null) shield = searchRoot.GetComponentInChildren<ShieldSkill>(true);
		if (shield == null) shield = FindAnyObjectByType<ShieldSkill>();
		if (spellCast == null && searchRoot != null) spellCast = searchRoot.GetComponentInChildren<SpellCastController>(true);
		if (spellCast == null) spellCast = FindAnyObjectByType<SpellCastController>();

		SubscribeEvents();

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

	private void SubscribeEvents()
	{
		if (m_subscribed) return;
		m_subscribed = true;
		if (beam != null) beam.OnFired += HandleBeamFired;
		if (spellCast != null) spellCast.OnGestureComplete += HandleGestureComplete;
	}

	private void OnDestroy()
	{
		if (!m_subscribed) return;
		m_subscribed = false;
		if (beam != null) beam.OnFired -= HandleBeamFired;
		if (spellCast != null) spellCast.OnGestureComplete -= HandleGestureComplete;
	}

	private void HandleBeamFired()
	{
		m_recoilImpulse = 1f;
	}

	private void HandleGestureComplete(string recognizedName, System.Collections.Generic.List<Vector2> path)
	{
		// Crisp forward spell-release flourish! Stronger when a rune was recognized.
		m_castFlourish = string.IsNullOrEmpty(recognizedName) ? 0.45f : 1f;
	}

	private bool WantsAim()
	{
		if (aim == null) return false;
		if (InputSystem.BasicAttackHeld()) return true;
		if (beam != null && beam.IsActive) return true;
		if (shield != null && shield.IsActive) return true;
		if (playerController != null && playerController.isCasting) return true;
		if (spellCast != null && spellCast.IsDrawing) return true;
		return false;
	}

	private void LateUpdate()
	{
		bool wants = WantsAim();
		float dt = Time.unscaledDeltaTime;
		bool isBeamCharging = beam != null && beam.IsCharging;
		bool isBeamFiring = beam != null && beam.IsFiring;
		bool isCasting = (playerController != null && playerController.isCasting) || (spellCast != null && spellCast.IsDrawing);
		bool isDrawing = spellCast != null && spellCast.IsDrawing;

		// Decay recoil whip & spell flourish impulses.
		m_recoilImpulse = Mathf.MoveTowards(m_recoilImpulse, 0f, dt * 4.2f);
		m_castFlourish = Mathf.MoveTowards(m_castFlourish, 0f, dt * 3.8f);

		float blendTarget = wants || m_castFlourish > 0.01f ? 1f : 0f;
		m_weight = Mathf.MoveTowards(m_weight, blendTarget, (wants ? blendInSpeed : blendOutSpeed) * dt);

		if (m_weight <= 0.0001f)
		{
			m_weight = 0f;
			m_hasAngle = false;
			m_angularVel = 0f;
			transform.localPosition = m_baseLocalPos;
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
		// Track the beam's actual heavy-inertia direction while charging AND firing so wand & beam never desync.
		Vector2 d = (isBeamFiring || isBeamCharging) ? beam.AimDirection : aim.AimDirection;
		Transform par = transform.parent;
		Vector2 dp = par != null ? (Vector2)par.InverseTransformVector(d) : d;
		if (dp.sqrMagnitude > 0.0001f) dp.Normalize();

		// Aiming behind the player: mirror the rig for as long as the aim is active.
		if (wants && Mathf.Abs(dp.x) > 0.05f) m_flipped = dp.x < 0f;
		SetFlip(m_flipped);

		float forward = m_flipped ? -dp.x : dp.x;
		float target = Mathf.Atan2(dp.y, Mathf.Max(0.0001f, forward)) * Mathf.Rad2Deg; // -90..90

		// Spell casting anticipation lift & subtle alive sway while drawing runes!
		if (isCasting && !isBeamFiring && !isBeamCharging)
		{
			if (!isDrawing)
				target = Mathf.Clamp(target + castAnticipationLift, -70f, maxUpAngle);
			else
				target = Mathf.Clamp(target + Mathf.Sin(Time.unscaledTime * 7f) * castSwayAmount, -75f, maxUpAngle);
		}

		// Follow beam.AimDirection closely (since BeamSkill itself now enforces the heavy angular inertia!),
		// keeping normal smooth aim when not using the beam.
		m_prevAngle = m_angle;
		if (!m_hasAngle)
		{
			m_angle = target;
			m_prevAngle = target;
		}
		else if (isBeamFiring || isBeamCharging)
		{
			m_angle = Mathf.Lerp(m_angle, target, 1f - Mathf.Exp(-24f * dt));
		}
		else
		{
			m_angle = Mathf.Lerp(m_angle, target, 1f - Mathf.Exp(-aimSmoothing * dt));
		}
		m_hasAngle = true;

		float rawVel = dt > 0.0001f ? (m_angle - m_prevAngle) / dt : 0f;
		m_angularVel = Mathf.Lerp(m_angularVel, rawVel, 1f - Mathf.Exp(-14f * dt));

		// Push back & recoil vibration when shooting the heavy beam!
		float recoilFactor = isBeamFiring ? (1f + m_recoilImpulse * (beamBurstKick / Mathf.Max(0.01f, beamKickbackUnits))) : (m_recoilImpulse * 0.8f);
		Vector3 aimRigDir = new Vector3(Mathf.Cos(m_angle * Mathf.Deg2Rad), Mathf.Sin(m_angle * Mathf.Deg2Rad), 0f);
		float vib = isBeamFiring ? Mathf.Sin(Time.unscaledTime * 68f) * 0.03f : 0f;
		Vector3 desiredLocalPos = m_baseLocalPos - aimRigDir * ((beamKickbackUnits * recoilFactor + vib) * w);
		transform.localPosition = Vector3.Lerp(transform.localPosition, desiredLocalPos, 1f - Mathf.Exp(-22f * dt));

		// Body and head lean toward aim — or lean BACK heavily against beam recoil / lift tall during casting!
		float spineOffset = Mathf.Clamp(m_angle * spineFollow, -spineMaxAngle, spineMaxAngle);
		float headOffset = Mathf.Clamp(m_angle * headFollow, -headMaxAngle, headMaxAngle);

		if (isBeamFiring)
		{
			spineOffset += beamSpineLeanBack + m_recoilImpulse * 9f; // leans backward bracing against beam!
			headOffset -= 5f + m_recoilImpulse * 4f; // head tucks slightly into the blast
		}
		else if (isBeamCharging)
		{
			float cp = beam.ChargeProgress;
			spineOffset += cp * 6f; // gradually draws back while charging!
			headOffset += cp * 3f;
		}
		else if (isCasting)
		{
			spineOffset += castSpineLift + Mathf.Sin(Time.unscaledTime * 6f) * 2.5f;
			headOffset += 4f;
		}

		if (m_castFlourish > 0.01f)
		{
			float snap = Mathf.Sin(m_castFlourish * Mathf.PI);
			spineOffset -= snap * 8f; // forward flourish bow on spell release!
		}

		if (spine != null) AddZ(spine, spineOffset * w);
		if (head != null) AddZ(head, headOffset * w);

		// Extra staff lag/recoil/flourish offset.
		float staffExtraAngle = 0f;
		if (isBeamFiring)
		{
			float sweepLag = Mathf.Clamp(-m_angularVel * 0.09f, -beamLagDegrees, beamLagDegrees);
			float kickJitter = Mathf.Sin(Time.unscaledTime * 55f) * 2.2f + m_recoilImpulse * 12f;
			staffExtraAngle = sweepLag + kickJitter;
		}
		else if (isBeamCharging)
		{
			float cp = beam.ChargeProgress;
			staffExtraAngle = Mathf.Sin(Time.unscaledTime * (22f + cp * 25f)) * (1.2f * cp) + cp * 8f;
		}
		else if (m_castFlourish > 0.01f)
		{
			staffExtraAngle = -Mathf.Sin(m_castFlourish * Mathf.PI) * castFlourishKick;
		}

		AimStaffAndArms(w, staffExtraAngle, isBeamFiring ? 0.14f + m_recoilImpulse * 0.18f : 0f);
	}

	private void AimStaffAndArms(float w, float staffExtraAngle, float pullBack)
	{
		if (m_right == null || m_left == null || staff == null || leftGrip == null || spine == null) return;

		float staffLocal = SignedZ(staff);
		float staffAbs = Mathf.Min(m_angle, maxUpAngle) + staffExtraAngle - staffRestAngle; // wanted absolute angle of the staff bone
		float wristAbs = staffAbs - staffLocal; // so the wrist bone carries it

		// The staff turns about the midpoint between the two hands, pulling back slightly into the chest under beam recoil.
		Vector2 pivot = RigPoint(spine.TransformPoint(m_pivotInSpine));
		if (pullBack > 0.001f)
		{
			Vector2 aimVec = new Vector2(Mathf.Cos(m_angle * Mathf.Deg2Rad), Mathf.Sin(m_angle * Mathf.Deg2Rad));
			pivot -= aimVec * pullBack;
		}
		Vector2 half = Rotate(m_gripOffset * 0.5f, staffAbs);
		Vector2 rightGripTarget = pivot - half;

		SolveArm(m_right, rightGripTarget, wristAbs, w);

		// The right wrist now sits where it should; the left grip rides on the staff from there.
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
