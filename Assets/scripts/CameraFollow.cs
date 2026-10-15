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
	[SerializeField] private float smoothSpeed = 0.125f;
	public Vector3 offset;

	[Header("Starting division")]
	[Tooltip("Which division the camera should be locked to at scene start, before the player has triggered any zone yet.")]
	[SerializeField] private CameraDivisionZone startingDivision;

	public CameraFollowMode Mode { get; private set; } = CameraFollowMode.Fixed;

	private Vector3 m_minBounds;
	private Vector3 m_maxBounds;
	private bool m_hasBounds;

	private void Start()
	{
		if (startingDivision != null)
			SnapToDivision(startingDivision);
	}

	private void FixedUpdate()
	{
		if (Mode != CameraFollowMode.Following || target == null) return;

		Vector3 desiredPosition = target.localPosition + offset;
		var localPosition = transform.localPosition;
		Vector3 smoothedPosition = Vector3.Lerp(localPosition, desiredPosition, smoothSpeed);

		if (m_hasBounds)
		{
			smoothedPosition = new Vector3(
				Mathf.Clamp(smoothedPosition.x, m_minBounds.x, m_maxBounds.x),
				Mathf.Clamp(smoothedPosition.y, m_minBounds.y, m_maxBounds.y),
				Mathf.Clamp(smoothedPosition.z, m_minBounds.z, m_maxBounds.z));
		}

		transform.localPosition = smoothedPosition;
	}

	public void SetTarget(Transform targetToSet)
	{
		target = targetToSet;
	}

	public void SnapToDivision(CameraDivisionZone zone)
	{
		Mode = CameraFollowMode.Fixed;
		m_hasBounds = false;

		Vector3 viewpoint = zone.ViewpointPosition;
		var pos = transform.localPosition;
		transform.localPosition = new Vector3(viewpoint.x, viewpoint.y, pos.z);
	}

	public void EnterTransition(CameraTransitionZone zone)
	{
		Mode = CameraFollowMode.Following;
		m_hasBounds = zone.HasBounds;
		if (m_hasBounds)
		{
			m_minBounds = zone.MinBounds;
			m_maxBounds = zone.MaxBounds;
		}
	}
}
