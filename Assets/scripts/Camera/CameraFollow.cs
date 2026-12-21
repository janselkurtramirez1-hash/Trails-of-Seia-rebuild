using System;
using System.Collections;
using UnityEngine;

public enum CameraFollowMode
{
	Fixed,
	Following
}

public class CameraFollow : MonoBehaviour
{
	[Header("Follow target (used only while Following)")]
	[SerializeField] private Transform target;
	private const float smoothSpeed = 0.125f; //Smooth speed
	public Vector3 offset;

	[Header("Look-Ahead & Vertical Softness")]
	[SerializeField] private bool enableLookAhead = true;
	[SerializeField] private float lookAheadDistance = 2.6f;
	[SerializeField] private float lookAheadSpeed = 4.2f;
	[SerializeField] private float verticalDeadZone = 0.55f;
	[SerializeField] private float horizontalSmooth = 7.5f;
	[SerializeField] private float verticalSmooth = 4.6f;

	[Header("Starting division")]
	[Tooltip("Which division the camera should be locked to at scene start, before the player has triggered any zone yet.")]
	[SerializeField] private CameraDivisionZone startingDivision;

	[Header("Division transition")]
	[Tooltip("Shape of the glide from wherever the camera is to a division's viewpoint. 0 = start, 1 = arrived.")]
	[SerializeField] private AnimationCurve divisionTransitionCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

	public CameraFollowMode Mode { get; private set; } = CameraFollowMode.Fixed;
	public bool IsTransitioning => m_transitionRoutine != null;

	private Vector3 m_minBounds;
	private Vector3 m_maxBounds;
	private bool m_hasBounds;

	private Camera m_camera;
	private float m_baseView;
	private float m_zoomFactor = 1f;
	private Coroutine m_zoomRoutine;

	private Coroutine m_transitionRoutine;

	private Vector3 m_appliedShake;
	private float m_shakeMagnitude;
	private float m_shakeDuration;
	private float m_shakeTimer;

	private Rigidbody2D m_targetRb;
	private PenAimController m_targetAim;
	private float m_lookAheadX;
	private float m_trackedY;
	private bool m_hasTrackedY;

	private void Awake()
	{
		Current = this;
		m_camera = GetComponent<Camera>();
		if (m_camera == null) m_camera = Camera.main;

		if (m_camera != null)
			m_baseView = m_camera.orthographic ? m_camera.orthographicSize : m_camera.fieldOfView;
	}

	private void Start()
	{
		CacheTargetRefs();
		if (startingDivision != null)
			SnapToDivision(startingDivision);
	}

	private void CacheTargetRefs()
	{
		if (target == null) return;
		m_targetRb = target.GetComponent<Rigidbody2D>();
		m_targetAim = target.GetComponentInChildren<PenAimController>(true);
	}

	private void FixedUpdate()
	{
		RemoveShake();

		if (Mode != CameraFollowMode.Following || target == null) return;

		float dt = Time.fixedDeltaTime;
		if (m_targetRb == null) CacheTargetRefs();

		// Horizontal velocity + slight aim look-ahead so upcoming gaps & enemies read earlier.
		float targetLook = 0f;
		if (enableLookAhead)
		{
			float vx = m_targetRb != null ? m_targetRb.linearVelocity.x : 0f;
			if (Mathf.Abs(vx) > 0.35f)
				targetLook = Mathf.Clamp(vx / 7f, -1f, 1f) * lookAheadDistance;
			else if (m_targetAim != null && InputSystem.BasicAttackHeld())
				targetLook = Mathf.Clamp(m_targetAim.AimDirection.x, -1f, 1f) * (lookAheadDistance * 0.55f);
		}
		m_lookAheadX = Mathf.Lerp(m_lookAheadX, targetLook, 1f - Mathf.Exp(-lookAheadSpeed * dt));

		// Soft vertical dead-zone so tiny hops don't bob the screen.
		float desiredRawY = target.position.y + offset.y;
		if (!m_hasTrackedY)
		{
			m_trackedY = desiredRawY;
			m_hasTrackedY = true;
		}
		else if (Mathf.Abs(desiredRawY - m_trackedY) > verticalDeadZone)
		{
			m_trackedY = desiredRawY - Mathf.Sign(desiredRawY - m_trackedY) * verticalDeadZone;
		}

		Vector3 current = transform.position;
		float desiredX = target.position.x + offset.x + m_lookAheadX;
		float smoothedX = Mathf.Lerp(current.x, desiredX, 1f - Mathf.Exp(-horizontalSmooth * dt));
		float smoothedY = Mathf.Lerp(current.y, m_trackedY, 1f - Mathf.Exp(-verticalSmooth * dt));
		Vector3 smoothedPosition = new Vector3(smoothedX, smoothedY, current.z);

		if (m_hasBounds)
		{
			smoothedPosition.x = Mathf.Clamp(smoothedPosition.x, m_minBounds.x, m_maxBounds.x);
			smoothedPosition.y = Mathf.Clamp(smoothedPosition.y, m_minBounds.y, m_maxBounds.y);
		}

		transform.position = smoothedPosition;
	}

	private void LateUpdate()
	{
		RemoveShake();

		if (m_shakeTimer <= 0f) return;

		m_shakeTimer -= Time.unscaledDeltaTime;
		float fade = Mathf.Clamp01(m_shakeTimer / m_shakeDuration);
		float magnitude = m_shakeMagnitude * fade * fade;
		float time = Time.unscaledTime * 35f;

		m_appliedShake = new Vector3(
			(Mathf.PerlinNoise(time, 0.37f) - 0.5f) * 2f * magnitude,
			(Mathf.PerlinNoise(7.13f, time) - 0.5f) * 2f * magnitude,
			0f);

		transform.position += m_appliedShake;
	}

	private void RemoveShake()
	{
		if (m_appliedShake == Vector3.zero) return;

		transform.position -= m_appliedShake;
		m_appliedShake = Vector3.zero;
	}

	public void Shake(float magnitude, float duration)
	{
		if (duration <= 0f) return;

		m_shakeMagnitude = magnitude;
		m_shakeDuration = duration;
		m_shakeTimer = duration;
	}

	/// <summary>
	/// Keeps a continuous rumble alive without overwriting a stronger active impact shake
	/// (used while firing the beam so the initial blast punch decays smoothly into sustained tremor).
	/// </summary>
	public void MaintainShake(float magnitude, float duration = 0.14f)
	{
		if (duration <= 0f || magnitude <= 0f) return;

		float currentActive = m_shakeTimer > 0f && m_shakeDuration > 0f
			? m_shakeMagnitude * (m_shakeTimer / m_shakeDuration) * (m_shakeTimer / m_shakeDuration)
			: 0f;

		if (magnitude >= currentActive)
		{
			m_shakeMagnitude = magnitude;
			m_shakeDuration = duration;
			m_shakeTimer = duration;
		}
	}

	public void ZoomPulse(float factor, float inTime, float outTime)
	{
		if (m_camera == null) return;

		if (m_zoomRoutine != null)
			StopCoroutine(m_zoomRoutine);

		m_zoomRoutine = StartCoroutine(ZoomPulseRoutine(factor, inTime, outTime));
	}

	private IEnumerator ZoomPulseRoutine(float factor, float inTime, float outTime)
	{
		float from = m_zoomFactor;
		float t = 0f;

		while (t < inTime)
		{
			t += Time.unscaledDeltaTime;
			m_zoomFactor = Mathf.Lerp(from, factor, Mathf.SmoothStep(0f, 1f, t / inTime));
			ApplyZoom();
			yield return null;
		}

		m_zoomFactor = factor;
		ApplyZoom();

		t = 0f;
		while (t < outTime)
		{
			t += Time.unscaledDeltaTime;
			m_zoomFactor = Mathf.Lerp(factor, 1f, Mathf.SmoothStep(0f, 1f, t / outTime));
			ApplyZoom();
			yield return null;
		}

		m_zoomFactor = 1f;
		ApplyZoom();
		m_zoomRoutine = null;
	}

	private void ApplyZoom()
	{
		if (m_camera == null) return;

		if (m_camera.orthographic)
			m_camera.orthographicSize = m_baseView * m_zoomFactor;
		else
			m_camera.fieldOfView = m_baseView * m_zoomFactor;
	}

	public void SetTarget(Transform targetToSet)
	{
		target = targetToSet;
		CacheTargetRefs();
		m_hasTrackedY = false;
	}

	/// <summary>The camera in the scene (registered in Awake). Lets effects call Current.Shake without a reference.</summary>
	public static CameraFollow Current { get; private set; }

	/// <summary>Instantly puts the camera on the follow target (plus offset), keeping its depth. Used after teleporting the player when no division zone is given.</summary>
	public void SnapToTarget()
	{
		if (target == null) return;

		StopTransitionRoutine();
		RemoveShake();

		m_lookAheadX = 0f;
		m_trackedY = target.position.y + offset.y;
		m_hasTrackedY = true;
		Vector3 desired = target.position + offset;
		transform.position = new Vector3(desired.x, desired.y, transform.position.z);
	}

	public void SnapToDivision(CameraDivisionZone zone)
	{
		StopTransitionRoutine();
		RemoveShake();

		Mode = CameraFollowMode.Fixed;
		m_hasBounds = false;

		// ViewpointPosition is a world position (collider bounds center, or the override transform).
		Vector3 viewpoint = zone.ViewpointPosition;
		transform.position = new Vector3(viewpoint.x, viewpoint.y, transform.position.z);
	}

	/// <summary>
	/// Smoothly glides the camera to the division's fixed viewpoint, then calls onArrived.
	/// Duration 0 (or less) behaves like SnapToDivision and calls onArrived immediately.
	/// Interrupted (and onArrived never called) if another zone grabs the camera mid-glide.
	/// </summary>
	public void TransitionToDivision(CameraDivisionZone zone, float duration, Action onArrived = null)
	{
		if (duration <= 0f)
		{
			SnapToDivision(zone);
			onArrived?.Invoke();
			return;
		}

		StopTransitionRoutine();
		RemoveShake();

		// Fixed mode so FixedUpdate stops following the player while we glide.
		Mode = CameraFollowMode.Fixed;
		m_hasBounds = false;

		m_transitionRoutine = StartCoroutine(TransitionRoutine(zone.ViewpointPosition, duration, onArrived));
	}

	private IEnumerator TransitionRoutine(Vector3 viewpoint, float duration, Action onArrived)
	{
		Vector3 from = transform.position;
		Vector3 to = new Vector3(viewpoint.x, viewpoint.y, from.z);

		float t = 0f;
		while (t < 1f)
		{
			t += Time.deltaTime / duration;

			RemoveShake();
			transform.position = Vector3.LerpUnclamped(from, to, divisionTransitionCurve.Evaluate(Mathf.Clamp01(t)));
			yield return null;
		}

		RemoveShake();
		transform.position = to;
		m_transitionRoutine = null;

		onArrived?.Invoke();
	}

	private void StopTransitionRoutine()
	{
		if (m_transitionRoutine == null) return;

		StopCoroutine(m_transitionRoutine);
		m_transitionRoutine = null;
	}

	public void EnterTransition(CameraTransitionZone zone)
	{
		StopTransitionRoutine();

		Mode = CameraFollowMode.Following;
		m_hasTrackedY = false;
		m_hasBounds = zone.HasBounds;
		if (m_hasBounds)
		{
			m_minBounds = zone.MinBounds;
			m_maxBounds = zone.MaxBounds;
		}
	}
}
