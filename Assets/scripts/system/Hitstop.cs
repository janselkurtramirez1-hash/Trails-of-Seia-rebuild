using System.Collections;
using UnityEngine;

/// <summary>
/// Tiny impact freeze-frame (hitstop) utility. Briefly slows Time.timeScale on heavy hits,
/// kills, blocks, and slams, while respecting existing slow-mo or pause screens.
/// Self-spawns on demand — no scene setup required.
/// </summary>
public class Hitstop : MonoBehaviour
{
	private static Hitstop s_instance;

	private bool m_active;
	private float m_endTime;
	private float m_savedTimeScale = 1f;
	private float m_savedFixedDeltaTime = 0.02f;
	private Coroutine m_routine;

	public static bool IsActive => s_instance != null && s_instance.m_active;

	public static void Trigger(float duration, float freezeScale = 0.04f)
	{
		if (duration <= 0f) return;

		// Do not hijack pause menus, SkillPopup, or cast slow-mo.
		if (s_instance == null || !s_instance.m_active)
		{
			if (Time.timeScale < 0.25f) return;
		}

		if (s_instance == null)
		{
			var go = new GameObject("[Hitstop]");
			DontDestroyOnLoad(go);
			s_instance = go.AddComponent<Hitstop>();
		}

		s_instance.StartFreeze(duration, Mathf.Clamp(freezeScale, 0.005f, 0.25f));
	}

	private void StartFreeze(float duration, float freezeScale)
	{
		float targetEnd = Time.unscaledTime + duration;
		if (m_active)
		{
			if (targetEnd > m_endTime) m_endTime = targetEnd;
			if (freezeScale < Time.timeScale) Time.timeScale = freezeScale;
			return;
		}

		m_active = true;
		m_savedTimeScale = Time.timeScale;
		m_savedFixedDeltaTime = Time.fixedDeltaTime;
		m_endTime = targetEnd;

		Time.timeScale = freezeScale;
		Time.fixedDeltaTime = m_savedFixedDeltaTime * freezeScale;

		if (m_routine != null) StopCoroutine(m_routine);
		m_routine = StartCoroutine(FreezeRoutine());
	}

	private IEnumerator FreezeRoutine()
	{
		while (Time.unscaledTime < m_endTime)
			yield return null;

		Restore();
	}

	private void Restore()
	{
		if (!m_active) return;
		m_active = false;
		m_routine = null;

		// Only restore if nothing else paused the game during the freeze.
		if (Time.timeScale > 0f && Time.timeScale < 0.5f)
		{
			Time.timeScale = m_savedTimeScale;
			Time.fixedDeltaTime = m_savedFixedDeltaTime;
		}
	}

	private void OnDestroy()
	{
		Restore();
		if (s_instance == this) s_instance = null;
	}
}
