using UnityEngine;

/// <summary>
/// Zombie states (create these in the Animator Controller, no transitions needed):
///   Idle (default), Walk, Rise, Fall, Windup, Strike, Hit, Death
///
/// Flow: walking toward the player -> Windup while the ring shrinks -> Strike when the swing lands
/// -> back to Walk / Idle while it repositions. Getting hit plays Hit; dying plays Death.
/// Rise / Fall are optional; if they do not exist the zombie keeps Walk / Idle while jumping.
/// </summary>
public class ZombieAnimator : EnemyAnimatorBase
{
	// Everything is handled by the base class. Add zombie-only behaviour here if you need it.
}
