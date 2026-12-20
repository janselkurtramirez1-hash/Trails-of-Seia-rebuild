using UnityEngine;

/// <summary>
/// Swaps the cutout rig's art for the extra poses: blink (head), jump (legs) and lowered arms
/// (when aiming down). Only toggles SpriteRenderers, so SeiaRigAim / SeiaRigLegs keep driving the bones.
/// Put it on the rig root (next to SeiaRigAim). Sprites are found by name if left empty.
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(200)]
public class SeiaRigPoses : MonoBehaviour
{
	[Header("Blink")]
	[SerializeField] private float blinkIntervalMin = 2.5f;
	[SerializeField] private float blinkIntervalMax = 5f;
	[SerializeField] private float blinkDuration = 0.12f;

	[Header("Lowered arms (aiming down)")]
	[Tooltip("Aim angle in degrees (0 = level). Below this the lowered arms are used.")]
	[SerializeField] private float lowerBelowAngle = 0f;
	[SerializeField] private float hysteresis = 6f;

	private static readonly string[] HeadNormal = { "head" };
	private static readonly string[] HeadBlink = { "HeadBlink" };
	private static readonly string[] LegsNormal = { "right_leg", "right_foot", "right_thigjh", "left_leg", "left_foot", "left_thigh" };
	private static readonly string[] LegsJump = { "ThighRJump", "ShoesRJump", "ThighsLJump", "LegsLJump", "ShoesLJump" };
	private static readonly string[] ArmsNormal = { "R-Shoulders", "R-forearm", "L-Shoulders", "L-forearm" } /* hands stay visible in both poses */;
	private static readonly string[] ArmsLowered = { "ShoulderRLower", "ForearmRLower", "ShoulderLLower", "ForearmLLower" };

	private SpriteRenderer[] m_headNormal, m_headBlink, m_legsNormal, m_legsJump, m_armsNormal, m_armsLowered;
	private SeiaRigAim m_aim;
	private PlayerController m_player;
	private float m_nextBlink, m_blinkEnd;
	private bool m_lowered;

	[Header("Lowered arms: snap to the rig")]
	[Tooltip("While lowered, put the pink cuff of each lowered forearm on its hand and stretch the lowered sleeve between the shoulder and that forearm, so the pieces stay joined at any aim angle.")]
	[SerializeField] private bool snapLoweredArms = true;
	[Tooltip("If the hand is farther than the two sleeve pieces can reach, both grow together up to this much.")]
	[SerializeField] private float maxStretch = 1.5f;

	private class LoweredArm
	{
		public SpriteRenderer shoulder, forearm, hand;
		public Transform shoulderBone, elbowBone;
		public Vector3 shoulderScale0, forearmScale0;
		// Anchors measured on the art, in sprite-local units (pixels from the pivot / 50).
		public Vector2 sJoint, sElbow;   // shoulder sleeve: shoulder-joint end, elbow end
		public float lastSide = 1f;
		public Vector2 fElbow, fCuff;    // forearm sleeve: elbow end (flat top), centre of the pink cuff
	}
	private LoweredArm m_armR, m_armL;

	private void Awake()
	{
		m_aim = GetComponent<SeiaRigAim>();
		m_player = GetComponentInParent<PlayerController>();
		m_headNormal = Find(HeadNormal);
		m_headBlink = Find(HeadBlink);
		m_legsNormal = Find(LegsNormal);
		m_legsJump = Find(LegsJump);
		m_armsNormal = Find(ArmsNormal);
		m_armsLowered = Find(ArmsLowered);
		m_armR = BuildLoweredArm("R", new Vector2(0.60f, 1.42f), new Vector2(-0.40f, -1.30f), new Vector2(0.20f, 1.68f), new Vector2(0.24f, -0.02f));
		m_armL = BuildLoweredArm("L", new Vector2(-0.92f, 1.10f), new Vector2(0.24f, -1.14f), new Vector2(-0.26f, 1.72f), new Vector2(0.26f, 0.22f));
		ScheduleBlink();
	}

	private SpriteRenderer[] Find(string[] names)
	{
		var list = new System.Collections.Generic.List<SpriteRenderer>();
		foreach (var sr in GetComponentsInChildren<SpriteRenderer>(true))
			if (System.Array.IndexOf(names, sr.name) >= 0) list.Add(sr);
		return list.ToArray();
	}

	private static void Show(SpriteRenderer[] group, bool visible)
	{
		foreach (var sr in group) sr.enabled = visible;
	}

	private void ScheduleBlink()
	{
		m_nextBlink = Time.unscaledTime + Random.Range(blinkIntervalMin, blinkIntervalMax);
	}

	private void LateUpdate()
	{
		// Blink
		if (m_blinkEnd <= 0f && Time.unscaledTime >= m_nextBlink) m_blinkEnd = Time.unscaledTime + blinkDuration;
		bool blinking = m_blinkEnd > 0f;
		if (blinking && Time.unscaledTime >= m_blinkEnd) { m_blinkEnd = 0f; blinking = false; ScheduleBlink(); }
		Show(m_headNormal, !blinking);
		Show(m_headBlink, blinking);

		// Jump
		bool airborne = m_player != null && !m_player.isGrounded;
		Show(m_legsNormal, !airborne);
		Show(m_legsJump, airborne);

		// Lowered arms
		bool aiming = m_aim != null && m_aim.IsAiming;
		if (!aiming) m_lowered = false;
		else if (!m_lowered && m_aim.AimAngle < lowerBelowAngle) m_lowered = true;
		else if (m_lowered && m_aim.AimAngle > lowerBelowAngle + hysteresis) m_lowered = false;
		Show(m_armsNormal, !m_lowered);
		Show(m_armsLowered, m_lowered);
		if (m_lowered && snapLoweredArms) { SnapArm(m_armR); SnapArm(m_armL); }
	}

	private LoweredArm BuildLoweredArm(string side, Vector2 sJoint, Vector2 sElbow, Vector2 fElbow, Vector2 fCuff)
	{
		var a = new LoweredArm { sJoint = sJoint, sElbow = sElbow, fElbow = fElbow, fCuff = fCuff };
		foreach (var sr in m_armsLowered)
		{
			if (sr.name == "Shoulder" + side + "Lower") a.shoulder = sr;
			else if (sr.name == "Forearm" + side + "Lower") a.forearm = sr;
		}
		foreach (var sr in GetComponentsInChildren<SpriteRenderer>(true))
			if (sr.name == side + "-Hand") a.hand = sr;
		foreach (var t in GetComponentsInChildren<Transform>(true))
		{
			if (t.name == side + "_Shoulder") a.shoulderBone = t;
			else if (t.name == side + "_Elbow") a.elbowBone = t;
		}
		if (a.shoulder != null) a.shoulderScale0 = a.shoulder.transform.localScale;
		if (a.forearm != null) a.forearmScale0 = a.forearm.transform.localScale;
		if (a.shoulder == null || a.forearm == null || a.hand == null || a.shoulderBone == null || a.elbowBone == null)
		{
			Debug.LogWarning("SeiaRigPoses: lowered arm '" + side + "' is missing a sprite or bone, so it won't be snapped.", this);
			return null;
		}
		return a;
	}

	/// <summary>
	/// Lowered arms are two sleeve pieces that keep their own proportions. A two-segment solve from the shoulder to
	/// the hand (bending the same way as the rig's elbow) finds the elbow, then each piece is rotated so its ends sit
	/// exactly on the shoulder, the elbow and the hand. Only when the hand is out of reach are both pieces scaled up
	/// together. Works in the rig's own space (before the facing flip), so both sides behave the same.
	/// </summary>
	private void SnapArm(LoweredArm a)
	{
		if (a == null) return;

		Vector2 hand = RigXY(a.hand.transform.TransformPoint(a.hand.sprite.bounds.center));
		Vector2 shoulder = RigXY(a.shoulderBone.position);
		Vector2 rigElbow = RigXY(a.elbowBone.position);

		float len1 = (a.sElbow - a.sJoint).magnitude;
		float len2 = (a.fCuff - a.fElbow).magnitude;

		Vector2 toHand = hand - shoulder;
		float d = toHand.magnitude;
		Vector2 dir = d > 0.0001f ? toHand / d : Vector2.down;

		float k = Mathf.Clamp(d / ((len1 + len2) * 0.999f), 1f, maxStretch);
		float l1 = len1 * k, l2 = len2 * k;
		float dd = Mathf.Clamp(d, Mathf.Abs(l1 - l2) + 0.001f, l1 + l2 - 0.001f);

		float x = (dd * dd + l1 * l1 - l2 * l2) / (2f * dd);
		float h = Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - x * x));
		float cross = Cross(dir, rigElbow - shoulder);
		if (Mathf.Abs(cross) > 0.01f) a.lastSide = Mathf.Sign(cross);
		Vector2 elbow = shoulder + dir * x + new Vector2(-dir.y, dir.x) * (h * a.lastSide);

		float sAng = Angle(elbow - shoulder) - Angle(a.sElbow - a.sJoint);
		Place(a.shoulder.transform, shoulder - Rotate(a.sJoint * k, sAng), sAng, a.shoulderScale0 * k);

		float fAng = Angle(hand - elbow) - Angle(a.fCuff - a.fElbow);
		Place(a.forearm.transform, hand - Rotate(a.fCuff * k, fAng), fAng, a.forearmScale0 * k);
	}

	private static float Cross(Vector2 a, Vector2 b)
	{
		return a.x * b.y - a.y * b.x;
	}

	private Vector2 RigXY(Vector3 world)
	{
		Vector3 p = transform.InverseTransformPoint(world);
		return new Vector2(p.x, p.y);
	}

	private static float Angle(Vector2 v)
	{
		return Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg;
	}

	private static Vector2 Rotate(Vector2 v, float degrees)
	{
		float r = degrees * Mathf.Deg2Rad;
		float c = Mathf.Cos(r), s = Mathf.Sin(r);
		return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
	}

	/// <summary>Puts t at a position and angle given in rig space, keeping it parented where it is.</summary>
	private void Place(Transform t, Vector2 rigPos, float rigAngle, Vector3 localScale)
	{
		Transform p = t.parent;
		Vector3 lp = p.InverseTransformPoint(transform.TransformPoint(new Vector3(rigPos.x, rigPos.y, 0f)));
		t.localPosition = new Vector3(lp.x, lp.y, t.localPosition.z);
		float parentAbs = 0f;
		for (Transform q = p; q != null && q != transform; q = q.parent)
			parentAbs += Mathf.DeltaAngle(0f, q.localEulerAngles.z);
		t.localRotation = Quaternion.Euler(0f, 0f, rigAngle - parentAbs);
		t.localScale = localScale;
	}
}
