using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Visual-only tile wave. Put it on a COPY of the ground Tilemap called "GroundVisual" (no colliders, sorting order just above
/// the real ground). RaiseAt() lifts the top tile of one column up and back down, so a shockwave looks like it travels through
/// the floor. The real collision tilemap never moves. It registers itself in a static list, so nothing is created at runtime.
/// </summary>
public class TileRippleEffect : MonoBehaviour
{
	private const float liftHeight = 0.4f; //How high a tile rises
	private const float riseTime = 0.12f; //Seconds to rise
	private const float holdTime = 0.1f; //Seconds held at the top
	private const float fallTime = 0.2f; //Seconds to settle back
	private const int searchRowsAbove = 3; //Rows above the given height that are searched for a tile
	private const int searchRowsBelow = 4; //Rows below the given height that are searched for a tile

	[Header("References")]
	[Tooltip("The visual copy of the ground tilemap. Leave empty to use the Tilemap on this object.")]
	[SerializeField] private Tilemap visualMap;

	private static readonly List<TileRippleEffect> s_effects = new List<TileRippleEffect>();

	private readonly Dictionary<Vector3Int, Coroutine> m_running = new Dictionary<Vector3Int, Coroutine>();

	/// <summary>Width of one tile column in world units (the tilemap's cell size).</summary>
	public float ColumnWidth => visualMap != null ? visualMap.cellSize.x * visualMap.transform.lossyScale.x : 1f;

	private void Reset()
	{
		visualMap = GetComponent<Tilemap>();
	}

	private void OnEnable()
	{
		if (visualMap == null) visualMap = GetComponent<Tilemap>();
		if (!s_effects.Contains(this)) s_effects.Add(this);
	}

	private void OnDisable()
	{
		s_effects.Remove(this);

		foreach (var pair in m_running)
		{
			if (pair.Value != null) StopCoroutine(pair.Value);
		}
		m_running.Clear();
	}

	/// <summary>Finds the registered effect whose tilemap covers this world column. Returns null if none does.</summary>
	private static TileRippleEffect FindEffect(Vector3 worldPos)
	{
		for (int i = 0; i < s_effects.Count; i++)
		{
			TileRippleEffect effect = s_effects[i];
			if (effect == null || effect.visualMap == null) continue;

			Vector3Int cell = effect.visualMap.WorldToCell(worldPos);
			BoundsInt bounds = effect.visualMap.cellBounds;
			if (cell.x >= bounds.xMin && cell.x < bounds.xMax) return effect;
		}
		return null;
	}

	/// <summary>Gives the tile column index under a world position, so a moving wave knows when it enters a new column. Falls back to 1-unit columns without a ripple map.</summary>
	public static int GetColumn(Vector3 worldPos)
	{
		TileRippleEffect effect = FindEffect(worldPos);
		if (effect == null) return Mathf.FloorToInt(worldPos.x);
		return effect.visualMap.WorldToCell(worldPos).x;
	}

	/// <summary>Raises the top tile of the column under worldPos (searching near worldPos.y) and lets it fall back.</summary>
	public static void RaiseAt(Vector3 worldPos)
	{
		TileRippleEffect effect = FindEffect(worldPos);
		if (effect != null) effect.Raise(worldPos);
	}

	private void Raise(Vector3 worldPos)
	{
		Vector3Int start = visualMap.WorldToCell(worldPos);

		for (int y = start.y + searchRowsAbove; y >= start.y - searchRowsBelow; y--)
		{
			var cell = new Vector3Int(start.x, y, 0);
			if (!visualMap.HasTile(cell)) continue;

			if (m_running.ContainsKey(cell)) return; // never animate one tile twice at once

			m_running[cell] = StartCoroutine(RippleRoutine(cell));
			return;
		}
	}

	private IEnumerator RippleRoutine(Vector3Int cell)
	{
		var renderer = visualMap.GetComponent<TilemapRenderer>();
		var copy = new GameObject("TileRipple").AddComponent<SpriteRenderer>();
		copy.sprite = visualMap.GetSprite(cell);
		copy.sortingLayerID = renderer.sortingLayerID;
		copy.sortingOrder = renderer.sortingOrder + 1;
		copy.sharedMaterial = renderer.sharedMaterial;
		copy.transform.localScale = visualMap.transform.lossyScale;

		Vector3 rest = visualMap.GetCellCenterWorld(cell);
		copy.transform.position = rest;

		yield return Animate(copy.transform, rest, 0f, 1f, riseTime);
		yield return new WaitForSeconds(holdTime);
		yield return Animate(copy.transform, rest, 1f, 0f, fallTime);

		Destroy(copy.gameObject);
		m_running.Remove(cell);
	}

	private IEnumerator Animate(Transform target, Vector3 rest, float from, float to, float duration)
	{
		float t = 0f;
		while (t < 1f)
		{
			t += Time.deltaTime / Mathf.Max(0.01f, duration);
			float eased = Mathf.SmoothStep(from, to, Mathf.Clamp01(t));
			target.position = rest + new Vector3(0f, liftHeight * eased, 0f);
			yield return null;
		}
	}

	private void OnDrawGizmosSelected()
	{
		if (visualMap == null) return;

		BoundsInt bounds = visualMap.cellBounds;
		Vector3 min = visualMap.CellToWorld(new Vector3Int(bounds.xMin, bounds.yMin, 0));
		Vector3 max = visualMap.CellToWorld(new Vector3Int(bounds.xMax, bounds.yMax, 0));

		Gizmos.color = new Color(0.4f, 1f, 0.4f, 0.6f);
		Gizmos.DrawWireCube((min + max) * 0.5f, max - min);

		// One ripple column: width of a cell, raised by the lift height.
		Gizmos.color = Color.yellow;
		Gizmos.DrawWireCube(new Vector3(transform.position.x, transform.position.y + liftHeight * 0.5f, 0f), new Vector3(ColumnWidth, liftHeight, 0f));
	}
}
