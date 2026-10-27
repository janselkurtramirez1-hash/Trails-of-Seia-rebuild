using System.Collections.Generic;
using UnityEngine;

public enum PathMove { Start, Walk, Jump, Fall }

/// <summary>One waypoint of a path. 'feet' is where the enemy's feet should be; 'move' is HOW it gets
/// there from the previous waypoint (walk, jump or drop off a ledge).</summary>
public struct PathStep
{
	public Vector2 feet;
	public PathMove move;
}

/// <summary>Describes the body/abilities of whoever is asking for a path. Graphs are cached per profile.</summary>
public struct PathAgentProfile
{
	public LayerMask ground;
	public Vector2 bodySize;
	public float speed;
	public float jumpForce;      // <= 0 means "cannot jump"
	public float gravity;        // positive number (|Physics2D.gravity.y * gravityScale|)
	public float maxFallHeight;  // how far it is willing to drop
}

/// <summary>
/// Lightweight A* for 2D side-scrolling worlds (Terraria style). Unity's NavMesh can't do jumps/drops in 2D,
/// so this samples the physics world lazily on a 0.5-unit grid:
///   Walk  - next cell is standable.
///   Fall  - walk off a ledge and land on the ground below.
///   Jump  - leap to a standable cell within the arc the enemy's jumpForce/speed can actually reach
///           (the arc is sampled with box checks so it can't clip walls or ceilings).
/// Results are cached per body-size/ability profile, so after the first enemy pays for a region the rest are cheap.
/// Assumes terrain surfaces sit on multiples of 0.5 world units (true for normal 1x1 tilemaps).
/// Call ClearCache() if terrain changes at runtime (digging, destructible blocks...).
/// </summary>
public static class PlatformerPathfinder
{
	public const float Cell = 0.5f;
	private const float Skin = 0.03f;

	/// <summary>Safety cap on how many nodes one search may expand.</summary>
	public static int MaxExpansions = 2500;

	private struct Edge
	{
		public Vector2Int to;
		public PathMove move;
		public float cost;
	}

	private class Graph
	{
		public LayerMask ground;
		public float w, h, speed, jumpForce, gravity;
		public int maxFallCells, maxJumpUp, maxJumpDx;
		public readonly Dictionary<Vector2Int, bool> free = new Dictionary<Vector2Int, bool>();
		public readonly Dictionary<Vector2Int, bool> standable = new Dictionary<Vector2Int, bool>();
		public readonly Dictionary<Vector2Int, Edge[]> edges = new Dictionary<Vector2Int, Edge[]>();
	}

	private static readonly Dictionary<int, Graph> s_graphs = new Dictionary<int, Graph>();
	private static readonly List<Edge> s_edgeBuf = new List<Edge>();

	// A* scratch buffers (reused, so searches don't allocate).
	private static readonly Dictionary<Vector2Int, float> s_g = new Dictionary<Vector2Int, float>();
	private static readonly Dictionary<Vector2Int, Vector2Int> s_from = new Dictionary<Vector2Int, Vector2Int>();
	private static readonly Dictionary<Vector2Int, PathMove> s_into = new Dictionary<Vector2Int, PathMove>();
	private static readonly HashSet<Vector2Int> s_closed = new HashSet<Vector2Int>();
	private static readonly List<HeapItem> s_heap = new List<HeapItem>();

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		s_graphs.Clear();
	}

	public static void ClearCache()
	{
		s_graphs.Clear();
	}

	// ------------------------------------------------------------------ public API

	/// <summary>
	/// Finds a path from startFeet to goalFeet (both are FEET positions). Fills 'result' (index 0 = start node).
	/// If the goal is unreachable it returns the path to the closest node it could get to and sets reachedGoal=false.
	/// Returns false only if there is no usable start/goal node at all.
	/// </summary>
	public static bool FindPath(PathAgentProfile profile, Vector2 startFeet, Vector2 goalFeet, List<PathStep> result, out bool reachedGoal)
	{
		result.Clear();
		reachedGoal = false;

		Graph g = GetGraph(profile);

		if (!TryGetNode(g, startFeet, 1, g.maxFallCells + 2, 1, out Vector2Int start)) return false;
		if (!TryGetGoalNode(g, goalFeet, 2, 24, 6, out Vector2Int goal)) return false;

		s_g.Clear();
		s_from.Clear();
		s_into.Clear();
		s_closed.Clear();
		s_heap.Clear();

		s_g[start] = 0f;
		HeapPush(start, Heuristic(start, goal));

		Vector2Int best = start;
		float bestH = Heuristic(start, goal);
		bool found = false;
		int expansions = 0;

		while (s_heap.Count > 0 && expansions < MaxExpansions)
		{
			Vector2Int cur = HeapPop();
			if (!s_closed.Add(cur)) continue;

			if (cur == goal)
			{
				found = true;
				best = cur;
				break;
			}

			expansions++;

			float h = Heuristic(cur, goal);
			if (h < bestH)
			{
				bestH = h;
				best = cur;
			}

			float gc = s_g[cur];
			Edge[] edges = GetEdges(g, cur);
			for (int i = 0; i < edges.Length; i++)
			{
				Edge e = edges[i];
				if (s_closed.Contains(e.to)) continue;

				float ng = gc + e.cost;
				if (s_g.TryGetValue(e.to, out float old) && ng >= old) continue;

				s_g[e.to] = ng;
				s_from[e.to] = cur;
				s_into[e.to] = e.move;
				HeapPush(e.to, ng + Heuristic(e.to, goal));
			}
		}

		reachedGoal = found;

		if (!found && best == start)
		{
			// Nowhere better to go than where it already is.
			result.Add(new PathStep { feet = NodeToWorld(start), move = PathMove.Start });
			return false;
		}

		// Walk back from 'best' to 'start'.
		Vector2Int c = best;
		while (c != start)
		{
			result.Add(new PathStep { feet = NodeToWorld(c), move = s_into[c] });
			c = s_from[c];
		}
		result.Add(new PathStep { feet = NodeToWorld(start), move = PathMove.Start });
		result.Reverse();
		return true;
	}

	/// <summary>
	/// Looks for a standable spot (feet position) in the column at worldX with feet Y between yMin and yMax.
	/// Picks the one closest to preferY. Used by the ranger to find firing positions.
	/// </summary>
	public static bool FindStandableInColumn(PathAgentProfile profile, float worldX, float yMin, float yMax, float preferY, out Vector2 feet)
	{
		Graph g = GetGraph(profile);
		int cx = Mathf.RoundToInt(worldX / Cell);
		int y0 = Mathf.CeilToInt(yMin / Cell);
		int y1 = Mathf.FloorToInt(yMax / Cell);

		bool any = false;
		float bestDist = float.MaxValue;
		feet = Vector2.zero;

		for (int y = y0; y <= y1; y++)
		{
			var c = new Vector2Int(cx, y);
			if (!IsStandable(g, c)) continue;

			float d = Mathf.Abs(y * Cell - preferY);
			if (d < bestDist)
			{
				bestDist = d;
				feet = NodeToWorld(c);
				any = true;
			}
		}

		return any;
	}

	// ------------------------------------------------------------------ graph building

	private static Graph GetGraph(PathAgentProfile p)
	{
		int key = System.HashCode.Combine(
			p.ground.value,
			Mathf.RoundToInt(p.bodySize.x * 20f),
			Mathf.RoundToInt(p.bodySize.y * 20f),
			Mathf.RoundToInt(p.speed * 10f),
			Mathf.RoundToInt(p.jumpForce * 10f),
			Mathf.RoundToInt(p.gravity * 10f),
			Mathf.RoundToInt(p.maxFallHeight));

		if (s_graphs.TryGetValue(key, out Graph existing)) return existing;

		var g = new Graph
		{
			ground = p.ground,
			w = Mathf.Max(0.1f, p.bodySize.x),
			h = Mathf.Max(0.2f, p.bodySize.y),
			speed = p.speed,
			jumpForce = p.jumpForce,
			gravity = p.gravity,
			maxFallCells = Mathf.Max(1, Mathf.FloorToInt(p.maxFallHeight / Cell))
		};

		if (p.jumpForce > 0f && p.gravity > 0.01f)
		{
			float apex = (p.jumpForce * p.jumpForce) / (2f * p.gravity);
			float airTime = 2f * p.jumpForce / p.gravity;
			g.maxJumpUp = Mathf.Min(10, Mathf.FloorToInt(apex * 0.9f / Cell));
			g.maxJumpDx = Mathf.Min(10, Mathf.FloorToInt(p.speed * airTime * 0.85f / Cell));
		}

		s_graphs[key] = g;
		return g;
	}

	private static Vector2 NodeToWorld(Vector2Int c)
	{
		return new Vector2(c.x * Cell, c.y * Cell);
	}

	/// <summary>Is the body box free of ground when standing with its feet at this node?</summary>
	private static bool IsFree(Graph g, Vector2Int c)
	{
		if (g.free.TryGetValue(c, out bool cached)) return cached;

		Vector2 center = new Vector2(c.x * Cell, c.y * Cell + g.h * 0.5f + Skin);
		Vector2 size = new Vector2(g.w * 0.9f, Mathf.Max(0.1f, g.h - Skin * 2f));
		bool result = Physics2D.OverlapBox(center, size, 0f, g.ground) == null;

		g.free[c] = result;
		return result;
	}

	/// <summary>Free body space AND solid ground right under the feet.</summary>
	private static bool IsStandable(Graph g, Vector2Int c)
	{
		if (g.standable.TryGetValue(c, out bool cached)) return cached;

		bool result = false;
		if (IsFree(g, c))
		{
			Vector2 probe = new Vector2(c.x * Cell, c.y * Cell - 0.1f);
			result = Physics2D.OverlapBox(probe, new Vector2(Mathf.Min(g.w * 0.5f, 0.5f), 0.2f), 0f, g.ground) != null;

			// Never plan to stand inside a pit (enemies would drop in and never get out).
			if (result && PitZone.Contains(new Vector2(c.x * Cell, c.y * Cell + 0.1f))) result = false;
		}

		g.standable[c] = result;
		return result;
	}

	/// <summary>
	/// Finds the standable node nearest to a feet position: same column first, then neighbours outward (up to
	/// xRange columns each side); within a column it scans from 'up' cells above to 'down' cells below.
	/// </summary>
	private static bool TryGetNode(Graph g, Vector2 feet, int up, int down, int xRange, out Vector2Int node)
	{
		int cx = Mathf.RoundToInt(feet.x / Cell);
		int cy = Mathf.RoundToInt(feet.y / Cell);

		for (int k = 0; k <= xRange * 2; k++)
		{
			// order: 0, -1, +1, -2, +2, ...
			int ox = k == 0 ? 0 : ((k % 2 == 1) ? -((k + 1) / 2) : (k / 2));
			for (int dy = up; dy >= -down; dy--)
			{
				var c = new Vector2Int(cx + ox, cy + dy);
				if (IsStandable(g, c))
				{
					node = c;
					return true;
				}
			}
		}

		node = default(Vector2Int);
		return false;
	}

	/// <summary>
	/// Snaps the GOAL (where the player is) to the standable node that is truly closest to the player's feet.
	/// The old column-first search had a flaw: if the player stood where the enemy's body doesn't fit (a low
	/// ceiling tile over his head), the cell was not standable, so the search dropped straight down the same
	/// column and picked the floor underneath him, and the enemy walked there instead of going around.
	/// Now every nearby cell is scored by sideways + vertical distance, so a free spot beside the player on his
	/// own platform beats a floor 10 units below.
	/// </summary>
	private static bool TryGetGoalNode(Graph g, Vector2 feet, int up, int down, int xRange, out Vector2Int node)
	{
		const float verticalWeight = 0.6f;

		int cx = Mathf.RoundToInt(feet.x / Cell);
		int cy = Mathf.RoundToInt(feet.y / Cell);

		bool found = false;
		float bestScore = float.MaxValue;
		node = default(Vector2Int);

		for (int k = 0; k <= xRange * 2; k++)
		{
			// order: 0, -1, +1, -2, +2, ...
			int ox = k == 0 ? 0 : ((k % 2 == 1) ? -((k + 1) / 2) : (k / 2));
			if (Mathf.Abs(ox) >= bestScore) break; // every remaining column is farther than what we already have

			for (int dy = up; dy >= -down; dy--)
			{
				float score = Mathf.Abs(ox) + Mathf.Abs(dy) * verticalWeight;
				if (score >= bestScore) continue; // cheap reject before any physics query

				var c = new Vector2Int(cx + ox, cy + dy);
				if (!IsStandable(g, c)) continue;

				bestScore = score;
				node = c;
				found = true;
			}
		}

		return found;
	}

	private static Edge[] GetEdges(Graph g, Vector2Int c)
	{
		if (g.edges.TryGetValue(c, out Edge[] cached)) return cached;

		List<Edge> list = s_edgeBuf;
		list.Clear();

		for (int dir = -1; dir <= 1; dir += 2)
		{
			// --- walk / drop off a ledge
			var side = new Vector2Int(c.x + dir, c.y);
			if (IsStandable(g, side))
			{
				list.Add(new Edge { to = side, move = PathMove.Walk, cost = 1f });
			}
			else if (IsFree(g, side))
			{
				for (int d = 1; d <= g.maxFallCells; d++)
				{
					var below = new Vector2Int(side.x, c.y - d);
					if (IsStandable(g, below))
					{
						list.Add(new Edge { to = below, move = PathMove.Fall, cost = 1f + d * 0.3f });
						break;
					}
					if (!IsFree(g, below)) break;
				}
			}

			// --- jumps
			if (g.maxJumpDx <= 0) continue;

			int maxDown = Mathf.Min(g.maxFallCells, 8);
			for (int dx = 1; dx <= g.maxJumpDx; dx++)
			{
				for (int dy = -maxDown; dy <= g.maxJumpUp; dy++)
				{
					if (dy <= 0 && dx <= 1) continue; // plain walk / drop already covers it

					var to = new Vector2Int(c.x + dir * dx, c.y + dy);
					if (!IsStandable(g, to)) continue;
					if (!JumpIsPossible(g, c, to, dir)) continue;

					float cost = 3f + dx * 1.5f + Mathf.Max(dy, 0) * 0.5f; // always pricier than walking the same distance
					list.Add(new Edge { to = to, move = PathMove.Jump, cost = cost });
				}
			}
		}

		Edge[] arr = list.ToArray();
		g.edges[c] = arr;
		return arr;
	}

	/// <summary>
	/// Can a jump from 'from' land on 'to'? Uses the same ballistic maths the enemy uses to jump
	/// (launch with jumpForce, run at 'speed' in the air) and box-checks several points along the arc.
	/// </summary>
	private static bool JumpIsPossible(Graph g, Vector2Int from, Vector2Int to, int dir)
	{
		float dxW = Mathf.Abs(to.x - from.x) * Cell;
		float dyW = (to.y - from.y) * Cell;

		float vy = g.jumpForce;
		float grav = g.gravity;

		float disc = vy * vy - 2f * grav * dyW;
		if (disc < 0f) return false; // can't get that high

		float t = (vy + Mathf.Sqrt(disc)) / grav; // time to come down onto the target height
		if (dxW > g.speed * t * 0.85f) return false; // too far to reach in that time

		const int samples = 6;
		Vector2 origin = NodeToWorld(from);
		Vector2 size = new Vector2(g.w * 0.85f, Mathf.Max(0.1f, g.h - 0.1f));

		for (int i = 1; i <= samples; i++)
		{
			float tau = t * i / (samples + 1);
			float px = dir * Mathf.Min(g.speed * tau, dxW);
			float py = vy * tau - 0.5f * grav * tau * tau;

			Vector2 center = origin + new Vector2(px, py + g.h * 0.5f + Skin);
			if (Physics2D.OverlapBox(center, size, 0f, g.ground) != null) return false;
		}

		return true;
	}

	private static float Heuristic(Vector2Int a, Vector2Int b)
	{
		float dx = a.x - b.x;
		float dy = a.y - b.y;
		return Mathf.Sqrt(dx * dx + dy * dy);
	}

	// ------------------------------------------------------------------ tiny binary min-heap

	private struct HeapItem
	{
		public float f;
		public Vector2Int cell;
	}

	private static void HeapPush(Vector2Int cell, float f)
	{
		s_heap.Add(new HeapItem { f = f, cell = cell });
		int i = s_heap.Count - 1;
		while (i > 0)
		{
			int parent = (i - 1) / 2;
			if (s_heap[parent].f <= s_heap[i].f) break;
			HeapItem tmp = s_heap[parent];
			s_heap[parent] = s_heap[i];
			s_heap[i] = tmp;
			i = parent;
		}
	}

	private static Vector2Int HeapPop()
	{
		Vector2Int top = s_heap[0].cell;
		int last = s_heap.Count - 1;
		s_heap[0] = s_heap[last];
		s_heap.RemoveAt(last);

		int i = 0;
		int n = s_heap.Count;
		while (true)
		{
			int l = i * 2 + 1;
			int r = l + 1;
			int smallest = i;
			if (l < n && s_heap[l].f < s_heap[smallest].f) smallest = l;
			if (r < n && s_heap[r].f < s_heap[smallest].f) smallest = r;
			if (smallest == i) break;
			HeapItem tmp = s_heap[smallest];
			s_heap[smallest] = s_heap[i];
			s_heap[i] = tmp;
			i = smallest;
		}

		return top;
	}
}