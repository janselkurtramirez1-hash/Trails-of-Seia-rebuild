using UnityEngine;

/// <summary>Gentle scale pulse so the main call-to-action button stands out. Ignores time scale.</summary>
public class ButtonPulse : MonoBehaviour
{
    [SerializeField] private float amount = 0.05f;
    [SerializeField] private float speed = 3.2f;

    private void Update()
    {
        float s = 1f + Mathf.Sin(Time.unscaledTime * speed) * amount;
        transform.localScale = new Vector3(s, s, 1f);
    }
}
