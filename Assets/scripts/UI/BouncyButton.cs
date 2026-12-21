using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class BouncyButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
	public float hoverScale = 1.1f;
	public float pressScale = 0.9f;
	public float hoverTilt = -2f;
	public float stiffness = 260f;
	public float damping = 12f;

	private float m_scale = 1f;
	private float m_velocity;
	private bool m_hover;
	private bool m_press;

	private void OnEnable()
	{
		m_scale = 0.7f;
		m_velocity = 0f;
		m_hover = false;
		m_press = false;
	}

	public void OnPointerEnter(PointerEventData eventData) { if (!m_hover) Sfx.Play("ui_move", 0.5f); m_hover = true; }
	public void OnPointerExit(PointerEventData eventData) { m_hover = false; m_press = false; }
	public void OnPointerDown(PointerEventData eventData) { Sfx.Play("ui_confirm", 0.6f); m_press = true; }
	public void OnPointerUp(PointerEventData eventData) { m_press = false; }

	private void Update()
	{
		var selectable = GetComponent<Selectable>();
		bool live = selectable == null || selectable.IsInteractable();
		float target = !live ? 1f : m_press ? pressScale : m_hover ? hoverScale : 1f;
		float dt = Mathf.Min(Time.unscaledDeltaTime, 0.033f);
		m_velocity += (target - m_scale) * stiffness * dt;
		m_velocity *= Mathf.Exp(-damping * dt);
		m_scale += m_velocity * dt;
		transform.localScale = Vector3.one * m_scale;
		transform.localRotation = Quaternion.Euler(0f, 0f, live && m_hover ? hoverTilt : 0f);
	}
}
