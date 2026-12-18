using UnityEngine;

public class DancingBorder : MonoBehaviour
{
	public float bobHeight = 10f;
	public float bobSpeed = 4f;
	public float swayAngle = 0.8f;
	public float swaySpeed = 2.3f;
	public float pulse = 0.012f;

	private RectTransform m_rect;
	private Vector2 m_home;

	private void Awake()
	{
		m_rect = (RectTransform)transform;
		m_home = m_rect.anchoredPosition;
	}

	private void Update()
	{
		float t = Time.unscaledTime;
		m_rect.anchoredPosition = m_home + new Vector2(0f, Mathf.Sin(t * bobSpeed) * bobHeight);
		m_rect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * swaySpeed) * swayAngle);
		m_rect.localScale = Vector3.one * (1f + Mathf.Sin(t * bobSpeed * 2f) * pulse);
	}
}
