using UnityEngine;

[System.Serializable]
public class PenInputStabilizer
{
	[Range(0f, 1f)]
	public float smoothing = 0.35f;
	public float deadzoneRadius = 1.5f;

	private Vector2 m_smoothedPosition;
	private bool m_initialized;

	public Vector2 Stabilize(Vector2 rawPosition)
	{
		if (!m_initialized)
		{
			m_smoothedPosition = rawPosition;
			m_initialized = true;
			return m_smoothedPosition;
		}

		Vector2 delta = rawPosition - m_smoothedPosition;

		if (delta.magnitude < deadzoneRadius)
		{
			return m_smoothedPosition;
		}

		m_smoothedPosition = Vector2.Lerp(m_smoothedPosition, rawPosition, 1f - smoothing);
		return m_smoothedPosition;
	}

	public void Reset(Vector2 position)
	{
		m_smoothedPosition = position;
		m_initialized = true;
	}
}
