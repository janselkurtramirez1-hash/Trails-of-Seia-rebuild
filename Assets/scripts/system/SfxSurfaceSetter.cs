using UnityEngine;

/// <summary>
/// Chooses which footstep clip the player uses ("step_grass" or "step_stone", both in Resources/SFX).
/// Put one in a stage to set it when the scene starts, or give it a trigger Collider2D to switch the surface
/// when the player walks in.
/// </summary>
public class SfxSurfaceSetter : MonoBehaviour
{
	[Tooltip("Clip name in Resources/SFX: step_grass or step_stone.")]
	[SerializeField] private string surface = "step_stone";
	[Tooltip("On: applied when the scene starts. Off: only applied when the player enters a trigger on this object.")]
	[SerializeField] private bool applyOnStart = true;
	[SerializeField] private string playerTag = "Player";

	private void Start()
	{
		if (applyOnStart) Sfx.StepSurface = surface;
	}

	private void OnTriggerEnter2D(Collider2D other)
	{
		if (other.CompareTag(playerTag)) Sfx.StepSurface = surface;
	}
}
