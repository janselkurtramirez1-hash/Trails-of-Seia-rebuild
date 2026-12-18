using UnityEngine;

/// <summary>
/// Keeps this object on the tip of the SeiaRig's wand (the "StaffTip" bone child).
/// Put it on the old "wand tip" object that BasicAttackSkill spawns bolts from and that
/// carries the muzzle VFX, so the basic attack and its muzzle flash come out of the wand tip.
/// Does nothing if there is no SeiaRig, so the old wand keeps working without one.
/// </summary>
[DefaultExecutionOrder(200)] // after SeiaRigAim has posed the rig this frame
public class FollowStaffTip : MonoBehaviour
{
	private Transform m_tip;

	private void LateUpdate()
	{
		if (m_tip == null)
		{
			var player = GetComponentInParent<PlayerController>();
			var rig = player != null ? player.GetComponentInChildren<SeiaRigAim>(true) : null;
			if (rig == null) rig = FindAnyObjectByType<SeiaRigAim>();
			if (rig != null) m_tip = rig.StaffTip;
		}

		if (m_tip != null)
			transform.position = m_tip.position;
	}
}
