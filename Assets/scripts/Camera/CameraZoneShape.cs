using UnityEngine;

/// <summary>
/// Shared helper so division and transition zones can both present a 16:9 rectangle
/// that matches the shape of the camera view.
/// </summary>
public static class CameraZoneShape
{
	public const float Aspect16x9 = 16f / 9f;

	/// <summary>
	/// Largest 16:9 rectangle centred on <paramref name="source"/> that fits inside it.
	/// The painted collider is never exceeded, so nothing you laid out falls outside the zone.
	/// </summary>
	public static Bounds Fit16x9(Bounds source)
	{
		Vector3 size = source.size;
		float width = size.x;
		float height = size.y;

		if (width <= 0f || height <= 0f) return source;

		if (width / Aspect16x9 <= height)
			height = width / Aspect16x9;   // width-limited: keep the painted width
		else
			width = height * Aspect16x9;   // height-limited: keep the painted height

		return new Bounds(source.center, new Vector3(width, height, size.z));
	}
}
