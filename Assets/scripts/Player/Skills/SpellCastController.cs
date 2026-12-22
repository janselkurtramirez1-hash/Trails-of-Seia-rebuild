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
	[SerializeField] private HealSkill heal;

	[Header("Slow-mo settings")]
	[Range(0.05f, 1f)] public float slowMoTimeScale = 0.15f;
	public const float wandPullDuration = 0.25f; //Wand pull duration
	public const float castTimeoutDuration = 3f; //Cast timeout duration

	private static readonly int PullWand = Animator.StringToHash("PullWand");

	public bool IsDrawing { get; private set; }

	public System.Action<string, List<Vector2>> OnGestureComplete;
	/// <summary>Raised for every finished (not cancelled) gesture with at least 2 points. Name is null when under the match threshold; score is the recognizer's best score from 0 to 1.</summary>
	public System.Action<string, float> OnGestureScored;

	private float m_originalFixedDeltaTime;
	private bool m_casting;
	private bool m_wandReady;
	private Coroutine m_wandPullRoutine;
	private Coroutine m_castTimeoutRoutine;
	private int m_castStartFrame;

	private const float MinGestureExtentPixels = 24f; //Smaller scribbles are ignored instead of guessed at
	private const float MinScreenPointDistance = 1.5f; //Pointer samples closer than this are skipped
	private readonly List<Vector2> m_screenPath = new List<Vector2>(); //Pointer path in screen pixels, so camera movement while drawing cannot bend the shape

	private void Awake()
	{
		m_originalFixedDeltaTime = Time.fixedDeltaTime;
		slowMoTimeScale = GameSettings.EffectiveCastTimeScale();

		//Heal takes no aim, so a reference is all it needs — resolve it if the field was left empty.
		if (heal == null) heal = GetComponent<HealSkill>();
		if (heal == null) heal = GetComponentInParent<HealSkill>();
		if (heal == null) heal = GetComponentInChildren<HealSkill>();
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
		Sfx.Play("spell_slowmo_enter", 0.7f);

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
		m_screenPath.Clear();
		RecordScreenPoint();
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
			RecordScreenPoint();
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
		float gestureScore = 0f;
		bool scored = false;
		if (recognizer != null && path.Count >= 2)
		{
			//The shape is judged from the pointer path in screen pixels; the world-space trail only drives the visible line.
			if (m_screenPath.Count >= 2)
			{
				if (ScreenExtent(m_screenPath) >= MinGestureExtentPixels)
					recognized = recognizer.Recognize(m_screenPath, out gestureScore);
			}
			else
			{
				recognized = recognizer.Recognize(path, out gestureScore);
			}
			scored = true;
		}
		m_screenPath.Clear();

		CastRecognizedSpell(recognized);
		if (scored && string.IsNullOrEmpty(recognized)) Sfx.Play("spell_cast_fail", 0.55f, 0.05f);
		if (scored) OnGestureScored?.Invoke(recognized, Mathf.Clamp01(gestureScore));
		OnGestureComplete?.Invoke(recognized, path);
	}

	/// <summary>Cancels a cast that is in progress (slow-mo ends, nothing is cast). Does nothing when not casting.</summary>
	public void CancelActiveCast()
	{
		if (m_casting) CancelCast();
	}

	private void CancelCast()
	{
		StopAllCastRoutines();

		trailDrawer.EndTrail();
		m_screenPath.Clear();

		m_casting = false;
		m_wandReady = false;
		IsDrawing = false;
		controller.isCasting = false;
		controller.canMove = true;

		Time.timeScale = 1f;
		Time.fixedDeltaTime = m_originalFixedDeltaTime;
		Sfx.Play("spell_cast_fail", 0.45f, 0.05f);

OnGestureComplete?.Invoke(null, new List<Vector2>());
	}

private void CastRecognizedSpell(string name)
	{
switch (name)
		{
			case "sword":
				if (CanUse(SkillId.Sword)) sword?.Activate(aim.AimAngleDegrees);
				break;
			case "beam":
				if (CanUse(SkillId.Beam)) beam?.Activate(aim.AimDirection);
				break;
			case "shield":
				if (CanUse(SkillId.Shield)) shield?.Activate(aim.AimAngleDegrees);
				break;
			case "heal":
				if (CanUse(SkillId.Heal)) heal?.Activate();
				break;
			default:
				break;
		}
	}


private void RecordScreenPoint()
	{
		Vector2 screen = InputSystem.PointerScreenPosition();
		if (m_screenPath.Count > 0 && (screen - m_screenPath[m_screenPath.Count - 1]).sqrMagnitude < MinScreenPointDistance * MinScreenPointDistance) return;
		m_screenPath.Add(screen);
	}

	private static float ScreenExtent(List<Vector2> points)
	{
		Vector2 min = points[0], max = points[0];
		foreach (var p in points)
		{
			min = Vector2.Min(min, p);
			max = Vector2.Max(max, p);
		}
		return Mathf.Max(max.x - min.x, max.y - min.y);
	}


private static bool CanUse(SkillId id)
	{
		if (SkillTreeManager.IsActive(id)) return true;

		string reason = SkillTreeManager.IsAcquired(id) ? " is unlocked but not active" : " is not unlocked yet";
		SkillTreeUI.Toast(SkillInfo.DisplayName(id) + reason);
		return false;
	}
}
