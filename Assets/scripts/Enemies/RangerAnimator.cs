using UnityEngine;

/// <summary>
/// Ranger states (create these in the Animator Controller, no transitions needed):
///   Idle (default), Walk, Backpedal (optional), Rise, Fall, Windup (draw bow), Strike (release), Hit, Death
///
/// The ranger backs away from the player while keeping distance and strafes, so Backpedal plays when
/// it moves opposite to the way it is facing. If there is no Backpedal state it just uses Walk.
/// </summary>
public class RangerAnimator : EnemyAnimatorBase
{
	[Header("Ranger only")]
	[SerializeField] private string backpedalState = "Backpedal";

	private int m_backpedalHash;

	protected override void FillBlankNames()
	{
		base.FillBlankNames();
		backpedalState = OrDefault(backpedalState, "Backpedal");
	}

	protected override void Awake()
	{
		base.Awake();
		m_backpedalHash = Animator.StringToHash(backpedalState);
	}

	protected override int ChooseLocomotionState()
	{
		int state = base.ChooseLocomotionState();
		if (state != WalkHash || !HasState(m_backpedalHash)) return state;

		// Walking opposite to the facing direction = backing away.
		float vx = Body != null ? Body.linearVelocity.x : 0f;
		bool movingRight = vx > 0f;
		bool backwards = movingRight != Enemy.FacingRight;

		return backwards ? m_backpedalHash : state;
	}
}
