using UnityEngine;
using UnityEngine.UI;

public class CinematicBorders : MonoBehaviour
{
	private const float barShare = 0.1f;
	private const float bobShare = 0.45f;
	private const float bobSpeed = 1.3f;
	private const float tiltDegrees = 5f;
	private const float tiltSpeed = 0.8f;
	private const float widthFactor = 1.9f;
	private const float bodyFactor = 3f;
	private const int canvasOrder = -50;

	private RectTransform m_top;
	private RectTransform m_bottom;

	private void Awake()
	{
		var canvasObject = new GameObject("CinematicBordersCanvas");
		canvasObject.transform.SetParent(transform, false);
		var canvas = canvasObject.AddComponent<Canvas>();
		canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		canvas.sortingOrder = canvasOrder;

		m_top = CreateBar(canvasObject.transform, "TopBar", 1f);
		m_bottom = CreateBar(canvasObject.transform, "BottomBar", 0f);
	}

	private static RectTransform CreateBar(Transform parent, string barName, float anchorY)
	{
		var go = new GameObject(barName);
		go.transform.SetParent(parent, false);
		var image = go.AddComponent<Image>();
		image.color = Color.black;
		image.raycastTarget = false;

		var rect = go.GetComponent<RectTransform>();
		rect.anchorMin = new Vector2(0.5f, anchorY);
		rect.anchorMax = new Vector2(0.5f, anchorY);
		rect.pivot = new Vector2(0.5f, 0.5f);
		return rect;
	}

	private void LateUpdate()
	{
		float time = Time.unscaledTime;
		float bar = Screen.height * barShare;
		float width = Screen.width * widthFactor;
		float body = bar * bodyFactor;

		float topVisible = bar * (1f + bobShare * Mathf.Sin(time * bobSpeed));
		float bottomVisible = bar * (1f + bobShare * Mathf.Sin(time * bobSpeed + Mathf.PI));
		float topTilt = tiltDegrees * Mathf.Sin(time * tiltSpeed);
		float bottomTilt = tiltDegrees * Mathf.Sin(time * tiltSpeed + Mathf.PI * 0.5f);

		Place(m_top, width, body, body * 0.5f - topVisible, topTilt);
		Place(m_bottom, width, body, bottomVisible - body * 0.5f, bottomTilt);
	}

	private static void Place(RectTransform rect, float width, float height, float y, float tilt)
	{
		rect.sizeDelta = new Vector2(width, height);
		rect.anchoredPosition = new Vector2(0f, y);
		rect.localRotation = Quaternion.Euler(0f, 0f, tilt);
	}
}
