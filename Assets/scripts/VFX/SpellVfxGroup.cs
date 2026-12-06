using UnityEngine;

/// <summary>
/// Groups every ParticleSystem under one VFX object so a single Play/Stop call drives the whole effect.
/// The systems live in the scene as ordinary children, so each one stays editable in the Inspector.
/// </summary>
public class SpellVfxGroup : MonoBehaviour
{
	[Tooltip("Leave empty to use every ParticleSystem found on this object and its children.")]
	[SerializeField] private ParticleSystem[] systems;

	private ParticleSystem[] m_systems;

	public ParticleSystem[] Systems
	{
		get
		{
			if (m_systems == null || m_systems.Length == 0)
				m_systems = systems != null && systems.Length > 0
					? systems
					: GetComponentsInChildren<ParticleSystem>(true);
			return m_systems;
		}
	}

	public void Play()
	{
		foreach (var system in Systems)
			if (system != null) system.Play();
	}

	public void Stop()
	{
		foreach (var system in Systems)
			if (system != null) system.Stop(true, ParticleSystemStopBehavior.StopEmitting);
	}

	public void StopAndClear()
	{
		foreach (var system in Systems)
			if (system != null) system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
	}
}
