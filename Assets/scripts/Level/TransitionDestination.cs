using UnityEngine;

/// <summary>
/// Empty marker that shows where an AreaTransitionZone puts the player (TeleportWithinScene mode). Draws a gizmo so it can be
/// placed in the Scene view.
/// </summary>
public class TransitionDestination : MonoBehaviour
{
	private const float markerSize = 0.8f; //Gizmo size

	private void OnDrawGizmos()
	{
		Gizmos.color = new Color(0.2f, 1f, 0.5f, 0.8f);
		Gizmos.DrawWireSphere(transform.position, markerSize * 0.5f);
		Gizmos.DrawLine(transform.position + Vector3.left * markerSize, transform.position + Vector3.right * markerSize);
		Gizmos.DrawLine(transform.position + Vector3.down * markerSize, transform.position + Vector3.up * markerSize);
	}
}
