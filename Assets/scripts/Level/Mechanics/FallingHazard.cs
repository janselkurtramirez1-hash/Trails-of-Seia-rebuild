using System.Collections;
using UnityEngine;

/// <summary>
/// A hanging object (a shop sign, say) that shakes when the player comes near, then drops straight down.
/// It hurts the player on touch, disappears when it lands, and hangs back up after a few seconds.
/// Needs a trigger Collider2D; a kinematic Rigidbody2D is added automatically.
/// </summary>
[RequireComponent(typeof(Collider2D))]
[RequireComponent(typeof(Rigidbody2D))]
public class FallingHazard : MonoBehaviour
{
	private enum State { Hanging, Warning, Falling, Gone }

	[SerializeField] private float triggerRange = 5f; //Horizontal distance at which it starts to warn
	[SerializeField] private float warnTime = 0.7f;
	[SerializeField] private float fallSpeed = 14f;
	[SerializeField] private int damage = 10;
	[SerializeField] private float resetDelay = 4f;
	[SerializeField] private LayerMask groundMask;
	[SerializeField] private string playerTag = "Player";

	private const float shakeAmount = 0.08f;

	private Collider2D m_col;
	private Renderer[] m_renderers;
	private PlayerController m_player;
	private Vector3 m_home;
	private State m_state;
	private float m_warnStarted;

	private void Reset()
	{
		GetComponent<Collider2D>().isTrigger = true;
	}

	private void Awake()
	{
		m_col = GetComponent<Collider2D>();
		m_col.isTrigger = true;
		m_renderers = GetComponentsInChildren<Renderer>();
		m_home = transform.position;

		var body = GetComponent<Rigidbody2D>();
		body.bodyType = RigidbodyType2D.Kinematic;
	}

	private void OnDisable()
	{
		StopAllCoroutines();
		transform.position = m_home;
		m_state = State.Hanging;
		SetVisible(true);
	}

	private void Update()
	{
		switch (m_state)
		{
			case State.Hanging:
				if (m_player == null) m_player = FindFirstObjectByType<PlayerController>();
				if (m_player != null && Mathf.Abs(m_player.transform.position.x - m_home.x) <= triggerRange)
				{
					m_state = State.Warning;
					m_warnStarted = Time.time;
				}
				break;

			case State.Warning:
				transform.position = m_home + new Vector3(Random.Range(-1f, 1f) * shakeAmount, 0f, 0f);
				if (Time.time - m_warnStarted >= warnTime)
				{
					transform.position = m_home;
					m_state = State.Falling;
				}
				break;

			case State.Falling:
				transform.position += Vector3.down * fallSpeed * Time.deltaTime;
				break;
		}
	}

	private void OnTriggerEnter2D(Collider2D other)
	{
		if (m_state != State.Falling) return;

		if (other.CompareTag(playerTag))
		{
			PlayerHealth health = other.GetComponentInParent<PlayerHealth>();
			if (health != null) health.TakeEnvironmentDamage(damage);
			StartCoroutine(VanishThenReset());
			return;
		}

		if (((1 << other.gameObject.layer) & groundMask.value) != 0)
			StartCoroutine(VanishThenReset());
	}

	private IEnumerator VanishThenReset()
	{
		m_state = State.Gone;
		SetVisible(false);

		yield return new WaitForSeconds(resetDelay);

		transform.position = m_home;
		SetVisible(true);
		m_state = State.Hanging;
	}

	private void SetVisible(bool visible)
	{
		if (m_col != null) m_col.enabled = visible;
		if (m_renderers == null) return;

		foreach (Renderer rend in m_renderers) rend.enabled = visible;
	}

	private void OnDrawGizmosSelected()
	{
		Vector3 home = Application.isPlaying ? m_home : transform.position;
		Gizmos.color = new Color(1f, 0.4f, 0.2f, 0.8f);
		Gizmos.DrawLine(home + Vector3.left * triggerRange, home + Vector3.right * triggerRange);
	}
}
