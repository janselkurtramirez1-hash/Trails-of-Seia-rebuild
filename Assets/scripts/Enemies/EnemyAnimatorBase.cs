using UnityEngine;

/// <summary>
/// Drives an enemy's Animator purely from script: it calls states directly
/// (CrossFade / Play) and the Animator Controller needs NO transitions and NO parameters.
///
/// Controller setup: just add one state per name used below, set Idle as the default state.
/// Clips that should hold their last frame (Windup, Death) can simply be non-looping.
/// </summary>
[RequireComponent(typeof(EnemyBase))]
public abstract class EnemyAnimatorBase : MonoBehaviour
{
	[Header("References")]
	[Tooltip("Leave empty to auto-find on this object or a child (your sprite object).")]
	[SerializeField] protected Animator animator;
	protected const int layer = 0; //Layer

	[Header("State names (must match the state names in the Animator Controller)")]
	[SerializeField] protected string idleState = "Idle";
	[SerializeField] protected string walkState = "Walk";
	[SerializeField] protected string riseState = "Rise";
	[SerializeField] protected string fallState = "Fall";
	[Tooltip("Plays while the attack charge-up (shrinking ring) runs.")]
	[SerializeField] protected string windupState = "Windup";
	[Tooltip("Plays at the moment the attack lands / the arrow is released.")]
	[SerializeField] protected string strikeState = "Strike";
	[SerializeField] protected string hitState = "Hit";
	[SerializeField] protected string deathState = "Death";

	protected const float crossFadeTime = 0.08f; //Cross fade time
	protected const float strikeTime = 0.3f; //Strike time
	protected const float hitTime = 0.2f; //Hit time

	protected const float walkSpeedThreshold = 0.15f; //Walk speed threshold
	protected const float airVerticalThreshold = 0.1f; //Air vertical threshold

	protected EnemyBase Enemy { get; private set; }
	protected Rigidbody2D Body { get; private set; }

	protected int IdleHash { get; private set; }
	protected int WalkHash { get; private set; }
	protected int RiseHash { get; private set; }
	protected int FallHash { get; private set; }
	protected int WindupHash { get; private set; }
	protected int StrikeHash { get; private set; }
	protected int HitHash { get; private set; }
	protected int DeathHash { get; private set; }

	private int m_currentState;
	private float m_lockUntil;
	private bool m_holdingWindup;
	private bool m_dead;

	protected virtual void Reset()
	{
		animator = GetComponentInChildren<Animator>();
	}

	/// <summary>
	/// Unity keeps the values saved in the Inspector over the defaults written in this script. A state name that was
	/// blank when the component was added therefore stays blank, no matter what the script says. Blank names fall
	/// back to the default names here (also runs in the editor whenever the component is edited).
	/// </summary>
	protected virtual void FillBlankNames()
	{
		idleState = OrDefault(idleState, "Idle");
		walkState = OrDefault(walkState, "Walk");
		riseState = OrDefault(riseState, "Rise");
		fallState = OrDefault(fallState, "Fall");
		windupState = OrDefault(windupState, "Windup");
		strikeState = OrDefault(strikeState, "Strike");
		hitState = OrDefault(hitState, "Hit");
		deathState = OrDefault(deathState, "Death");
	}

	protected static string OrDefault(string value, string fallback)
	{
		return string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
	}

	protected virtual void OnValidate()
	{
		FillBlankNames();
	}

	protected virtual void Awake()
	{
		Enemy = GetComponent<EnemyBase>();
		Body = GetComponent<Rigidbody2D>();
		if (animator == null) animator = GetComponentInChildren<Animator>();

		FillBlankNames();

		IdleHash = Animator.StringToHash(idleState);
		WalkHash = Animator.StringToHash(walkState);
		RiseHash = Animator.StringToHash(riseState);
		FallHash = Animator.StringToHash(fallState);
		WindupHash = Animator.StringToHash(windupState);
		StrikeHash = Animator.StringToHash(strikeState);
		HitHash = Animator.StringToHash(hitState);
		DeathHash = Animator.StringToHash(deathState);
	}

	protected virtual void OnEnable()
	{
		if (Enemy == null) Enemy = GetComponent<EnemyBase>();

		Enemy.Hit += HandleHit;
		Enemy.Died += HandleDied;
		Enemy.AttackWindupStarted += HandleWindupStarted;
		Enemy.AttackStruck += HandleStruck;
	}

	protected virtual void OnDisable()
	{
		if (Enemy == null) return;

		Enemy.Hit -= HandleHit;
		Enemy.Died -= HandleDied;
		Enemy.AttackWindupStarted -= HandleWindupStarted;
		Enemy.AttackStruck -= HandleStruck;
	}

	protected virtual void Start()
	{
		if (animator == null)
		{
			Debug.LogWarning(name + ": EnemyAnimator has no Animator assigned or found.", this);
			enabled = false;
			return;
		}

		WarnIfMissing(idleState, IdleHash, true);
		WarnIfMissing(walkState, WalkHash, true);
		WarnIfMissing(windupState, WindupHash, true);
		WarnIfMissing(strikeState, StrikeHash, true);
		WarnIfMissing(hitState, HitHash, true);
		WarnIfMissing(deathState, DeathHash, true);
		// Rise / Fall are optional: when missing, the Idle or Walk state is used while airborne.

		PlayNow(IdleHash);
	}

	private void Update()
	{
		if (m_dead || animator == null) return;

		// Safety: the attack ended without a strike (cancelled, or the shot got blocked).
		if (m_holdingWindup && !Enemy.IsAttacking)
			m_holdingWindup = false;

		if (m_holdingWindup) return;
		if (Time.time < m_lockUntil) return;

		FadeTo(ChooseLocomotionState());
	}

	// ------------------------------------------------------------------ what to play

	/// <summary>Picks the looping state for the current movement. Subclasses may override (e.g. backpedal).</summary>
	protected virtual int ChooseLocomotionState()
	{
		Vector2 v = Body != null ? Body.linearVelocity : Vector2.zero;

		if (!Enemy.OnGround)
		{
			if (v.y > airVerticalThreshold && HasState(RiseHash)) return RiseHash;
			if (v.y < -airVerticalThreshold && HasState(FallHash)) return FallHash;
		}

		if (Mathf.Abs(v.x) > walkSpeedThreshold)
			return WalkHash;

		return IdleHash;
	}

	// ------------------------------------------------------------------ enemy events

	protected virtual void HandleHit()
	{
		if (m_dead) return;

		m_holdingWindup = false;
		PlayNow(HitHash);
		m_lockUntil = Time.time + hitTime;
	}

	protected virtual void HandleDied()
	{
		m_dead = true;
		m_holdingWindup = false;
		PlayNow(DeathHash);
	}

	protected virtual void HandleWindupStarted()
	{
		if (m_dead) return;

		m_holdingWindup = true;
		PlayNow(WindupHash);
	}

	protected virtual void HandleStruck()
	{
		if (m_dead) return;

		m_holdingWindup = false;
		PlayNow(StrikeHash);
		m_lockUntil = Time.time + strikeTime;
	}

	// ------------------------------------------------------------------ state calling

	/// <summary>Smoothly blends to a looping state. Does nothing if it is already the current one.</summary>
	protected void FadeTo(int stateHash)
	{
		if (stateHash == m_currentState) return;

		m_currentState = stateHash;

		if (crossFadeTime <= 0f) animator.Play(stateHash, layer, 0f);
		else animator.CrossFadeInFixedTime(stateHash, crossFadeTime, layer);
	}

	/// <summary>Jumps straight into a state from its first frame, even if it is already playing (restarts one-shots).</summary>
	protected void PlayNow(int stateHash)
	{
		m_currentState = stateHash;
		animator.Play(stateHash, layer, 0f);
	}

	protected bool HasState(int stateHash)
	{
		return animator != null && animator.HasState(layer, stateHash);
	}

	private void WarnIfMissing(string stateName, int hash, bool required)
	{
		if (required && !animator.HasState(layer, hash))
		{
			string controller = animator.runtimeAnimatorController != null ? animator.runtimeAnimatorController.name : "(none)";
			Debug.LogWarning(name + ": Animator Controller '" + controller + "' has no state named \"" + stateName
				+ "\" on layer " + layer + ". The State name fields on this component must match the state names in the controller exactly (case sensitive).", this);
		}
	}
}
