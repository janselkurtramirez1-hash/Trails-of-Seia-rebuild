using UnityEngine;

/// <summary>Shows a hint at the top of the screen while the player stands inside this trigger zone.</summary>
[RequireComponent(typeof(Collider2D))]
public class TutorialPrompt : MonoBehaviour
{
	[TextArea(2, 4)]
	[SerializeField] private string message = "Hint";
	[SerializeField] private string playerTag = "Player";

	private void Reset()
	{
		GetComponent<Collider2D>().isTrigger = true;
	}

	private void OnTriggerEnter2D(Collider2D other)
	{
		if (other.CompareTag(playerTag)) TutorialOverlay.Show(this, message);
	}

	private void OnTriggerExit2D(Collider2D other)
	{
		if (other.CompareTag(playerTag)) TutorialOverlay.Hide(this);
	}

	private void OnDisable()
	{
		TutorialOverlay.Hide(this);
	}

	private void OnDrawGizmos()
	{
		var col = GetComponent<Collider2D>();
		if (col == null) return;

		Gizmos.color = new Color(1f, 0.9f, 0.3f, 0.2f);
		Gizmos.DrawCube(col.bounds.center, col.bounds.size);
		Gizmos.color = new Color(1f, 0.9f, 0.3f, 1f);
		Gizmos.DrawWireCube(col.bounds.center, col.bounds.size);
	}
}
