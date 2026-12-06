using UnityEngine;

public class InputSystem : MonoBehaviour
{

	static readonly string HorizontalInput = "Horizontal";
	static readonly string JumpInput = "Jump";
	static readonly string DashInput = "Dash";

	static readonly string SwordInput = "Fire1";
	static readonly string BeamInput = "Fire2";
	static readonly string ShieldInput = "Fire3";
	static readonly KeyCode CastKey = KeyCode.Q;

	public static float HorizontalRaw()
	{
		return Input.GetAxisRaw(HorizontalInput);
	}

	public static bool Jump()
	{
		return Input.GetButtonDown(JumpInput);
	}

	public static bool JumpHeld()
	{
		return Input.GetButton(JumpInput);
	}

	public static bool Dash()
	{
		return Input.GetButtonDown(DashInput);
	}

	public static bool SwordDown()
	{
		return Input.GetButtonDown(SwordInput);
	}

	public static bool BeamHeld()
	{
		return Input.GetButton(BeamInput);
	}

	public static bool ShieldHeld()
	{
		return Input.GetButton(ShieldInput);
	}

	public static bool BasicAttackHeld()
	{
		return Input.GetButton(SwordInput);
	}

	public static bool CastSpell()
	{
		return Input.GetKeyDown(CastKey);
	}

	public static bool DrawHeld()
	{
		return Input.GetButton(SwordInput);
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
		return Input.GetButton(SwordInput);
	}

}
