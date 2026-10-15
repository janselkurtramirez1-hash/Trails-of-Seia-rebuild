using System.Collections.Generic;
using UnityEngine;

public class SpellCastController : MonoBehaviour
{
	[Header("References")]
	[SerializeField] private PlayerController controller;
	[SerializeField] private PenAimController aim;
	[SerializeField] private Animator wandAnimator;
	[SerializeField] private GestureTrailDrawer trailDrawer;
	[SerializeField] private GestureRecognizer recognizer;

	[Header("Spells this can cast")]
	[SerializeField] private SwordSkill sword;
	[SerializeField] private BeamSkill beam;
	[SerializeField] private ShieldSkill shield;

	[Header("Slow-mo settings")]
	[Range(0.05f, 1f)] public float slowMoTimeScale = 0.15f;
	[Tooltip("Real-world seconds before drawing unlocks, regardless of slowMoTimeScale. The wand animation itself still plays out visually slow (it's driven by Time.timeScale), but this delay stays fixed so the player isn't kept waiting longer just because the slow-mo is more extreme.")]
	public float wandPullDuration = 0.25f;
	[Tooltip("Real-world seconds the whole cast (wand pull + drawing) is allowed to stay in slow-mo before it auto-cancels and time returns to normal, in case the player never finishes/releases the draw. Measured in real time so it's consistent no matter how extreme slowMoTimeScale is.")]
	public float castTimeoutDuration = 3f;

	private static readonly int PullWand = Animator.StringToHash("PullWand");

	public bool IsDrawing { get; private set; }

	public System.Action<string, List<Vector2>> OnGestureComplete;

	private float m_originalFixedDeltaTime;
	private bool m_casting;
	private bool m_wandReady;
	private Coroutine m_wandPullRoutine;
	private Coroutine m_castTimeoutRoutine;
	private int m_castStartFrame;

	private void Awake()
	{
		m_originalFixedDeltaTime = Time.fixedDeltaTime;
	}

	private void OnDisable()
	{

		if (m_casting)
		{
			Time.timeScale = 1f;
			Time.fixedDeltaTime = m_originalFixedDeltaTime;
			m_casting = false;
		}
	}

	public void BeginCast()
	{
		if (m_casting) return;

		m_casting = true;
		m_wandReady = false;
		controller.isCasting = true;

		m_castStartFrame = Time.frameCount;

		Time.timeScale = slowMoTimeScale;
		Time.fixedDeltaTime = m_originalFixedDeltaTime * slowMoTimeScale;

		if (wandAnimator != null)
			wandAnimator.SetTrigger(PullWand);

		if (m_wandPullRoutine != null) StopCoroutine(m_wandPullRoutine);
		m_wandPullRoutine = StartCoroutine(WandPullThenEnableDrawing());

		if (m_castTimeoutRoutine != null) StopCoroutine(m_castTimeoutRoutine);
		m_castTimeoutRoutine = StartCoroutine(CastTimeoutRoutine());
	}

	private System.Collections.IEnumerator WandPullThenEnableDrawing()
	{
		yield return new WaitForSecondsRealtime(wandPullDuration);
		m_wandPullRoutine = null;
		EnableDrawing();
	}

	private System.Collections.IEnumerator CastTimeoutRoutine()
	{
		yield return new WaitForSecondsRealtime(castTimeoutDuration);
		m_castTimeoutRoutine = null;

		EndCast();
	}

	private void StopAllCastRoutines()
	{
		if (m_wandPullRoutine != null)
		{
			StopCoroutine(m_wandPullRoutine);
			m_wandPullRoutine = null;
		}
		if (m_castTimeoutRoutine != null)
		{
			StopCoroutine(m_castTimeoutRoutine);
			m_castTimeoutRoutine = null;
		}
	}

	private void EnableDrawing()
	{
		m_wandReady = true;
		IsDrawing = true;

		aim.ResetStabilizer();
		trailDrawer.BeginTrail(aim);
	}

	private void Update()
	{
		if (!m_casting) return;

		if (Time.frameCount != m_castStartFrame && InputSystem.CastSpell())
		{
			CancelCast();
			return;
		}

		if (!m_wandReady) return;

		if (InputSystem.DrawHeld())
		{
			trailDrawer.AddPoint(aim.AimWorldPosition);
		}

		if (InputSystem.DrawReleased())
		{
			EndCast();
		}
	}

	private void EndCast()
	{
		StopAllCastRoutines();

		List<Vector2> path = trailDrawer.EndTrail();

		m_casting = false;
		m_wandReady = false;
		IsDrawing = false;
		controller.isCasting = false;
		controller.canMove = true;

		Time.timeScale = 1f;
		Time.fixedDeltaTime = m_originalFixedDeltaTime;

		string recognized = null;
		if (recognizer != null && path.Count >= 2)
		{
			recognized = recognizer.Recognize(path, out float score);
		}

		CastRecognizedSpell(recognized);
		OnGestureComplete?.Invoke(recognized, path);
	}

	private void CancelCast()
	{
		StopAllCastRoutines();

		trailDrawer.EndTrail();

		m_casting = false;
		m_wandReady = false;
		IsDrawing = false;
		controller.isCasting = false;
		controller.canMove = true;

		Time.timeScale = 1f;
		Time.fixedDeltaTime = m_originalFixedDeltaTime;

		OnGestureComplete?.Invoke(null, new List<Vector2>());
	}

	private void CastRecognizedSpell(string name)
	{
		switch (name)
		{
			case "sword":
				sword?.Activate(aim.AimAngleDegrees);
				break;
			case "beam":
				beam?.Activate(aim.AimDirection);
				break;
			case "shield":
				shield?.Activate(aim.AimAngleDegrees);
				break;
			default:

				break;
		}
	}
}
