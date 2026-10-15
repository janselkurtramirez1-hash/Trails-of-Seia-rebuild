using UnityEngine;

public class PenAimController : MonoBehaviour
{
	[Header("References")]
	[SerializeField] private Transform player;
	[SerializeField] private Transform pivotVisual;
	[SerializeField] private Camera targetCamera;

	[Header("Stabilizer (pentab jitter smoothing)")]
	public PenInputStabilizer stabilizer = new PenInputStabilizer();

	public Vector2 AimWorldPosition { get; private set; }
	public float AimAngleDegrees { get; private set; }
	public Vector2 AimDirection { get; private set; } = Vector2.right;

	private void Awake()
	{
		if (targetCamera == null)
			targetCamera = Camera.main;
		if (player == null)
			player = transform;

		if (pivotVisual != null)
			pivotVisual.SetParent(null, true);
	}

	private void Update()
	{
		Vector2 rawScreenPos = InputSystem.PointerScreenPosition();
		Vector2 stableScreenPos = stabilizer.Stabilize(rawScreenPos);

		Vector3 worldPos = targetCamera.ScreenToWorldPoint(
			new Vector3(stableScreenPos.x, stableScreenPos.y, -targetCamera.transform.position.z));
		worldPos.z = 0f;
		AimWorldPosition = worldPos;

		Vector2 toAim = (Vector2)worldPos - (Vector2)player.position;
		if (toAim.sqrMagnitude > 0.0001f)
		{
			AimDirection = toAim.normalized;
			AimAngleDegrees = Mathf.Atan2(AimDirection.y, AimDirection.x) * Mathf.Rad2Deg;
		}

		if (pivotVisual != null)
		{
			pivotVisual.position = player.position;
			pivotVisual.rotation = Quaternion.Euler(0f, 0f, AimAngleDegrees);
		}
	}

	public void SetStabilizerSettings(float newSmoothing, float newDeadzone)
	{
		stabilizer.smoothing = Mathf.Clamp01(newSmoothing);
		stabilizer.deadzoneRadius = Mathf.Max(0f, newDeadzone);
	}

	public void ResetStabilizer()
	{
		Vector2 rawScreenPos = InputSystem.PointerScreenPosition();
		stabilizer.Reset(rawScreenPos);
	}
}
