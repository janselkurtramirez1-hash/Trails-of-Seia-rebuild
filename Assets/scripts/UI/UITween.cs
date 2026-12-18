using System.Collections;
using UnityEngine;

public static class UITween
{
	public static float EaseOutBack(float t, float s = 1.70158f)
	{
		t = Mathf.Clamp01(t) - 1f;
		return 1f + (s + 1f) * t * t * t + s * t * t;
	}

	public static float EaseInBack(float t, float s = 1.70158f)
	{
		t = Mathf.Clamp01(t);
		return (s + 1f) * t * t * t - s * t * t;
	}

	public static float EaseOutCubic(float t)
	{
		t = 1f - Mathf.Clamp01(t);
		return 1f - t * t * t;
	}

	public static IEnumerator Punch(Transform target, float amount, float duration)
	{
		if (target == null) yield break;

		float elapsed = 0f;
		while (elapsed < duration)
		{
			elapsed += Time.unscaledDeltaTime;
			float k = Mathf.Clamp01(elapsed / duration);
			if (target == null) yield break;
			target.localScale = Vector3.one * (1f + amount * Mathf.Sin(k * Mathf.PI * 3f) * (1f - k));
			yield return null;
		}

		if (target != null) target.localScale = Vector3.one;
	}
}

public static class MenuInput
{
	public static bool Escape()
	{
#if ENABLE_INPUT_SYSTEM
		var kb = UnityEngine.InputSystem.Keyboard.current;
		if (kb != null && kb.escapeKey.wasPressedThisFrame) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
		if (Input.GetKeyDown(KeyCode.Escape)) return true;
#endif
		return false;
	}

	public static bool Left()
	{
#if ENABLE_INPUT_SYSTEM
		var kb = UnityEngine.InputSystem.Keyboard.current;
		if (kb != null && (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame)) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
		if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)) return true;
#endif
		return false;
	}

	public static bool Right()
	{
#if ENABLE_INPUT_SYSTEM
		var kb = UnityEngine.InputSystem.Keyboard.current;
		if (kb != null && (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame)) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
		if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D)) return true;
#endif
		return false;
	}

	public static bool Confirm()
	{
#if ENABLE_INPUT_SYSTEM
		var kb = UnityEngine.InputSystem.Keyboard.current;
		if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
		if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space)) return true;
#endif
		return false;
	}
}
