using UnityEngine;

/// <summary>
/// Keeps the weld sparks on the tip of the gesture trail while it is being drawn, and stops them when the trail ends.
/// It only reads the LineRenderer, so GestureTrailDrawer and the other spell scripts are untouched.
/// </summary>
[RequireComponent(typeof(LineRenderer))]
public class WeldTipFollower : MonoBehaviour
{
	[SerializeField] private ParticleSystem sparks;
	[SerializeField] private ParticleSystem flare;
	[SerializeField] private int directionLookback = 4; //Points back along the trail used to work out which way the sparks fly

	private LineRenderer m_line;
	private bool m_wasDrawing;

	private void Awake()
	{
		m_line = GetComponent<LineRenderer>();
	}

	private void LateUpdate()
	{
		int count = m_line.positionCount;
		if (count == 0)
		{
			if (m_wasDrawing) StopEffects(false);
			m_wasDrawing = false;
			return;
		}

		Vector3 tip = m_line.GetPosition(count - 1);
		Vector3 back = Vector3.down; //Sparks fly opposite to the drawing direction
		if (count > 1)
		{
			Vector3 from = m_line.GetPosition(Mathf.Max(0, count - 1 - directionLookback));
			Vector3 delta = from - tip;
			delta.z = 0f;
			if (delta.sqrMagnitude > 1e-6f) back = delta.normalized;
		}

		if (sparks != null) sparks.transform.SetPositionAndRotation(tip, Quaternion.LookRotation(back, Vector3.forward));
		if (flare != null) flare.transform.position = tip;

		if (!m_wasDrawing)
		{
			if (sparks != null) { sparks.Play(); sparks.Emit(25); }
			if (flare != null) flare.Play();
		}
		m_wasDrawing = true;
	}

	private void OnDisable()
	{
		StopEffects(true);
		m_wasDrawing = false;
	}

	private void StopEffects(bool clear)
	{
		var behavior = clear ? ParticleSystemStopBehavior.StopEmittingAndClear : ParticleSystemStopBehavior.StopEmitting;
		if (sparks != null) sparks.Stop(false, behavior);
		if (flare != null) flare.Stop(false, behavior);
	}
}
