using UnityEngine;

public class PlayerAnimator : MonoBehaviour
{
	private Rigidbody2D m_rb;
	private PlayerController m_controller;
	private Animator m_anim;
	private static readonly int Move = Animator.StringToHash("Move");
	private static readonly int JumpState = Animator.StringToHash("JumpState");
	private static readonly int IsJumping = Animator.StringToHash("IsJumping");
	private static readonly int WallGrabbing = Animator.StringToHash("WallGrabbing");
	private static readonly int IsDashing = Animator.StringToHash("IsDashing");
	private static readonly int IsCasting = Animator.StringToHash("IsCasting");

	private void Start()
	{
		m_anim = GetComponentInChildren<Animator>();
		m_controller = GetComponent<PlayerController>();
		m_rb = GetComponent<Rigidbody2D>();
	}

	private void Update()
	{

		m_anim.SetFloat(Move, Mathf.Abs(m_rb.linearVelocity.x));

		float verticalVelocity = m_rb.linearVelocity.y;
		m_anim.SetFloat(JumpState, verticalVelocity);

		if (!m_controller.isGrounded && !m_controller.actuallyWallGrabbing)
		{
			m_anim.SetBool(IsJumping, true);
		}
		else
		{
			m_anim.SetBool(IsJumping, false);
		}

		if(!m_controller.isGrounded && m_controller.actuallyWallGrabbing)
		{
			m_anim.SetBool(WallGrabbing, true);
		} else
		{
			m_anim.SetBool(WallGrabbing, false);
		}

		m_anim.SetBool(IsDashing, m_controller.isDashing);

		m_anim.SetBool(IsCasting, m_controller.isCasting);
	}
}
