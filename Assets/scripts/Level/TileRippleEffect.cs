using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Visual-only tile wave. It reads the real ground Tilemap under the wave (found through the collider the wave's
/// floor raycast hit) and lifts a copy of that exact tile — same sprite, material, colour and sorting layer — using a
/// small pool of SpriteRenderers. No copy tilemap and no per-tileset setup, and the real collision tiles never move.
/// </summary>
public class TileRippleEffect : MonoBehaviour
{
	private const float liftHeight = 0.4f; //How high a tile rises
	private const float riseTime = 0.12f; //Seconds to rise
	private const float holdTime = 0.1f; //Seconds held at the top
	private const float fallTime = 0.2f; //Seconds to settle back
	private const int searchRowsAbove = 3; //Rows above the floor cell that are searched for the top tile
	private const int searchRowsBelow = 2; //Rows below the floor cell that are searched for the top tile
	private const int defaultLifterCount = 14; //How many tiles can be lifted at the same time

	[Header("Lifters")]
	[Tooltip("Child SpriteRenderers used to draw a lifted tile. Created automatically at Awake when empty.")]
	[SerializeField] private SpriteRenderer[] lifters;

	private sealed class Lifter
	{
		public SpriteRenderer renderer;
		public Tilemap map;
		public Vector3Int cell;
		public bool busy;
	}

	private static TileRippleEffect s_instance;

	private readonly List<Lifter> m_lifters = new List<Lifter>();

	private static TileRippleEffect Instance
	{
		get
		{
			if (s_instance != null) return s_instance;

			s_instance = FindAnyObjectByType<TileRippleEffect>();
			if (s_instance != null) return s_instance;

			// Nothing in the scene: make one, so a wave works in any level without setup.
			var go = new GameObject("TileRippleEffect");
			s_instance = go.AddComponent<TileRippleEffect>();
			return s_instance;
		}
	}

	private void Awake()
	{
		if (s_instance == null) s_instance = this;
		EnsureLifters();
	}

	private void OnDestroy()
	{
		if (s_instance == this) s_instance = null;
	}

	// ------------------------------------------------------------------ public API

	/// <summary>Tile column under a world position, so a moving wave knows when it enters a new one.</summary>
	public static int GetColumn(Vector3 worldPos, Collider2D floorCollider)
	{
		Tilemap map = ResolveTilemap(worldPos, floorCollider);
		if (map == null) return Mathf.FloorToInt(worldPos.x);
		return map.WorldToCell(worldPos).x;
	}

	/// <summary>
	/// Lifts the top tile of the column under worldPos. The tile is read from the tilemap the floor collider belongs
	/// to, so it always matches the ground the wave is travelling on.
	/// </summary>
	public static void RaiseAt(Vector3 worldPos, Collider2D floorCollider)
	{
		Tilemap map = ResolveTilemap(worldPos, floorCollider);
		if (map == null) return;

		Instance.Raise(map, worldPos);
	}

	// ------------------------------------------------------------------ setup

	private void EnsureLifters()
	{
		if (m_lifters.Count > 0) return;

		if (lifters != null && lifters.Length > 0)
		{
			for (int i = 0; i < lifters.Length; i++)
			{
				if (lifters[i] == null) continue;
				m_lifters.Add(new Lifter { renderer = lifters[i] });
			}
		}

		if (m_lifters.Count > 0) return;

		lifters = new SpriteRenderer[defaultLifterCount];
		for (int i = 0; i < defaultLifterCount; i++)
		{
			var go = new GameObject("RippleLifter" + i);
			go.transform.SetParent(transform, false);
			var sr = go.AddComponent<SpriteRenderer>();
			sr.enabled = false;
			lifters[i] = sr;
			m_lifters.Add(new Lifter { renderer = sr });
		}
	}

	/// <summary>Finds the tilemap the wave is over: from the hit collider, or from whatever collider sits at that point.</summary>
	private static Tilemap ResolveTilemap(Vector3 worldPos, Collider2D floorCollider)
	{
		if (floorCollider != null)
		{
			Tilemap map = floorCollider.GetComponent<Tilemap>();
			if (map == null) map = floorCollider.GetComponentInParent<Tilemap>();
			if (map == null && floorCollider.attachedRigidbody != null) map = floorCollider.attachedRigidbody.GetComponent<Tilemap>();
			if (map != null) return map;
		}

		Collider2D hit = Physics2D.OverlapPoint(worldPos);
		return hit != null ? hit.GetComponentInParent<Tilemap>() : null;
	}

	// ------------------------------------------------------------------ ripple

	private void Raise(Tilemap map, Vector3 worldPos)
	{
		Vector3Int start = map.WorldToCell(worldPos);

		for (int y = start.y + searchRowsAbove; y >= start.y - searchRowsBelow; y--)
		{
			Vector3Int cell = new Vector3Int(start.x, y, start.z);
			if (!map.HasTile(cell)) continue;
			if (IsBusy(map, cell)) return; // never animate one tile twice at once

			Sprite sprite = GetSprite(map, cell);
			if (sprite == null) continue;

			Lifter lifter = TakeLifter();
			if (lifter == null) return;

			Bind(lifter, map, cell, sprite);
			StartCoroutine(RippleRoutine(lifter));
			return;
		}
	}

	private static Sprite GetSprite(Tilemap map, Vector3Int cell)
	{
		Sprite sprite = map.GetSprite(cell);
		if (sprite != null) return sprite;

		Tile tile = map.GetTile(cell) as Tile;
		return tile != null ? tile.sprite : null;
	}

	private bool IsBusy(Tilemap map, Vector3Int cell)
	{
		for (int i = 0; i < m_lifters.Count; i++)
		{
			Lifter lifter = m_lifters[i];
			if (lifter.busy && lifter.map == map && lifter.cell == cell) return true;
		}
		return false;
	}

	private Lifter TakeLifter()
	{
		for (int i = 0; i < m_lifters.Count; i++)
			if (!m_lifters[i].busy && m_lifters[i].renderer != null) return m_lifters[i];

		return null;
	}

	/// <summary>Copies the tile's look and puts the lifter exactly where the tilemap draws that tile.</summary>
	private void Bind(Lifter lifter, Tilemap map, Vector3Int cell, Sprite sprite)
	{
		SpriteRenderer sr = lifter.renderer;

		lifter.map = map;
		lifter.cell = cell;
		lifter.busy = true;

		sr.sprite = sprite;
		sr.color = map.GetColor(cell);
		sr.flipX = false;
		sr.flipY = false;
		sr.enabled = true;

		TilemapRenderer mapRenderer = map.GetComponent<TilemapRenderer>();
		if (mapRenderer != null)
		{
			if (mapRenderer.sharedMaterial != null) sr.sharedMaterial = mapRenderer.sharedMaterial;
			sr.sortingLayerID = mapRenderer.sortingLayerID;
			sr.sortingOrder = mapRenderer.sortingOrder + 1; // draw over the real tile
		}
		else
		{
			sr.sortingOrder = 1;
		}

		// Ride on the tilemap transform so position, rotation and scale all match how the tile is drawn.
		Transform t = sr.transform;
		t.SetParent(map.transform, false);
		t.localRotation = Quaternion.identity;
		t.localScale = Vector3.one;
		t.localPosition = map.CellToLocal(cell) + Vector3.Scale(map.cellSize, map.tileAnchor);
	}

	private IEnumerator RippleRoutine(Lifter lifter)
	{
		Transform t = lifter.renderer.transform;
		Vector3 baseLocal = t.localPosition;

		yield return Animate(t, baseLocal, 0f, 1f, riseTime);
		yield return new WaitForSeconds(holdTime);
		yield return Animate(t, baseLocal, 1f, 0f, fallTime);

		t.localPosition = baseLocal;
		lifter.renderer.enabled = false;
		lifter.busy = false;
		lifter.map = null;
	}

	private static IEnumerator Animate(Transform t, Vector3 baseLocal, float from, float to, float duration)
	{
		float time = 0f;
		while (time < 1f)
		{
			time += Time.deltaTime / Mathf.Max(0.01f, duration);
			float eased = Mathf.SmoothStep(from, to, Mathf.Clamp01(time));
			t.localPosition = baseLocal + Vector3.up * (liftHeight * eased);
			yield return null;
		}

		t.localPosition = baseLocal + Vector3.up * (liftHeight * to);
	}

	private void OnDrawGizmosSelected()
	{
		Gizmos.color = Color.yellow;
		Gizmos.DrawWireCube(transform.position + Vector3.up * (liftHeight * 0.5f), new Vector3(1f, liftHeight, 0f));
	}
}
