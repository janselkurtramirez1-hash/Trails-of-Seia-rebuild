using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Decorative anime-style speed lines that streak from left to right behind a menu page.
/// Put it on a full-stretch child at the top of the page's children so the buttons draw above it.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class SpeedLines : MonoBehaviour
{
    [SerializeField] private int count = 26;
    [SerializeField] private Vector2 speedRange = new Vector2(1400f, 3200f);
    [SerializeField] private Vector2 lengthRange = new Vector2(220f, 700f);
    [SerializeField] private Vector2 thicknessRange = new Vector2(2f, 6f);
    [SerializeField] private Vector2 alphaRange = new Vector2(0.10f, 0.35f);
    [SerializeField] private Color[] colors =
    {
        new Color(1f, 0.27f, 0.85f),
        new Color(0.65f, 0.35f, 1f),
        new Color(1f, 1f, 1f),
    };

    private class Streak
    {
        public RectTransform rect;
        public Image image;
        public float speed;
        public float length;
    }

    private RectTransform m_rect;
    private Streak[] m_streaks;

    private void Awake()
    {
        m_rect = (RectTransform)transform;
        m_streaks = new Streak[count];
        for (int i = 0; i < count; i++)
        {
            var go = new GameObject("Line", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(transform, false);
            var s = new Streak { rect = (RectTransform)go.transform, image = go.GetComponent<Image>() };
            s.image.raycastTarget = false;
            s.rect.anchorMin = s.rect.anchorMax = new Vector2(0f, 0.5f);
            s.rect.pivot = new Vector2(1f, 0.5f); // the head of the streak is its right edge
            Respawn(s, true);
            m_streaks[i] = s;
        }
    }

    private void Update()
    {
        float width = m_rect.rect.width;
        float dt = Time.unscaledDeltaTime;
        foreach (var s in m_streaks)
        {
            var p = s.rect.anchoredPosition;
            p.x += s.speed * dt;
            s.rect.anchoredPosition = p;
            if (p.x - s.length > width) Respawn(s, false);
        }
    }

    private void Respawn(Streak s, bool anywhere)
    {
        float width = Mathf.Max(m_rect.rect.width, 1f);
        float height = Mathf.Max(m_rect.rect.height, 1f);
        s.speed = Random.Range(speedRange.x, speedRange.y);
        s.length = Random.Range(lengthRange.x, lengthRange.y);
        float thickness = Random.Range(thicknessRange.x, thicknessRange.y);
        s.rect.sizeDelta = new Vector2(s.length, thickness);
        float x = anywhere ? Random.Range(0f, width + s.length) : 0f;
        s.rect.anchoredPosition = new Vector2(x, Random.Range(-height * 0.5f, height * 0.5f));
        var c = colors[Random.Range(0, colors.Length)];
        c.a = Random.Range(alphaRange.x, alphaRange.y);
        s.image.color = c;
    }
}
