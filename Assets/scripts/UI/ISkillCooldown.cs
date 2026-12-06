/// <summary>
/// Implemented by any skill that wants a cooldown slot in the skill bar.
/// CooldownRemaining counts down to 0 (skill usable again), CooldownDuration is the
/// length of the full charge so the UI can draw a fraction.
/// </summary>
public interface ISkillCooldown
{
	float CooldownRemaining { get; }
	float CooldownDuration { get; }
}
