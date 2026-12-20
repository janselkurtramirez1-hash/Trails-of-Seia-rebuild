using UnityEngine;

public class InputSystem : MonoBehaviour
{

	/// <summary>True while a window (skill popup) is open: every gameplay input reads as not pressed.</summary>
	public static bool Blocked;

	/// <summary>When true, HorizontalRaw() returns ScriptedHorizontal even while Blocked. Used by cutscenes to walk the player.</summary>
	public static bool ScriptedMove;
	public static float ScriptedHorizontal;

	static readonly string HorizontalInput = "Horizontal";
	static readonly string JumpInput = "Jump";
	static readonly string DashInput = "Dash";

	static readonly string SwordInput = "Fire1";
	static readonly string BeamInput = "Fire2";
	static readonly string ShieldInput = "Fire3";
	static readonly KeyCode CastKey = KeyCode.Q;

	public static float HorizontalRaw()
	{
		if (ScriptedMove) return ScriptedHorizontal;
		return Blocked ? 0f : Input.GetAxisRaw(HorizontalInput);
	}

	public static bool Jump()
	{
		return !Blocked && Input.GetButtonDown(JumpInput);
	}

	public static bool JumpHeld()
	{
		return !Blocked && Input.GetButton(JumpInput);
	}

	public static bool Dash()
	{
		return !Blocked && Input.GetButtonDown(DashInput);
	}

	public static bool SwordDown()
	{
		return !Blocked && Input.GetButtonDown(SwordInput);
	}

	public static bool BeamHeld()
	{
		return !Blocked && Input.GetButton(BeamInput);
	}

	public static bool ShieldHeld()
	{
		return !Blocked && Input.GetButton(ShieldInput);
	}

	public static bool BasicAttackHeld()
	{
		return !Blocked && Input.GetButton(SwordInput);
	}

	public static bool CastSpell()
	{
		return !Blocked && Input.GetKeyDown(CastKey);
	}

	public static bool DrawHeld()
	{
		return !Blocked && Input.GetButton(SwordInput);
	}

	public static bool DrawReleased()
	{
		return Input.GetButtonUp(SwordInput) || Input.GetKeyDown(KeyCode.Escape);
	}

	public static Vector3 PointerScreenPosition()
	{
		return Input.mousePosition;
	}
	
	public static bool SwordHeld()
	{
		return !Blocked && Input.GetButton(SwordInput);
	}

}
