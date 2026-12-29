using Godot;
using TileModel = Worldbreaker.Systems.Tile;

namespace Worldbreaker.UI;

internal static class PineForestMesh
{
	private const int TreesPerSide = 14;
	internal const int EdgeTreesPerSide = 6;
	private const float GoldenTurn = 0.381966f;
	private static readonly int[] BranchCounts = [7, 7, 6, 5, 4];

	public static (ArrayMesh Edge, ArrayMesh Centre, Vector4[] Shadows, Vector3 Axis) Build(
		TileModel tile, float faceScale, Vector3 sunlight)
	{
		using var random = new RandomNumberGenerator { Seed = 7103UL + (ulong)tile.Id };
		using var centre = new SurfaceTool();
		using var edge = new SurfaceTool();
		centre.Begin(Mesh.PrimitiveType.Triangles);
		edge.Begin(Mesh.PrimitiveType.Triangles);
		var up = tile.SurfaceNormal;
		// Project shadows onto the tile plane and limit their reach near the terminator.
		var projected = sunlight.Slide(up);
		var axis = projected.IsZeroApprox() ? up.Cross(tile.Vertices[0]).Normalized() : projected.Normalized();
		var across = up.Cross(axis);
		float shadowScale = projected.Length() / Mathf.Max(0.65f, -sunlight.Dot(up));
		int sides = tile.Vertices.Count;
		// The shortest centre-to-edge distance bounds crown width even on irregular tiles.
		float inradius = float.PositiveInfinity;
		for (int i = 0; i < sides; i++)
		{
			var start = tile.Vertices[i];
			var inward = (tile.Vertices[(i + 1) % sides] - start).Cross(up).Normalized();
			inradius = Mathf.Min(inradius, (tile.Center - start).Dot(inward) * faceScale);
		}
		int count = sides * TreesPerSide;
		var shadows = new Vector4[count];
		float phase = random.Randf();
		// Work inwards so occupied tiles can keep just the first (perimeter) shadows.
		for (int i = 0; i < count; i++)
		{
			float perimeter = (phase + i * GoldenTurn) * sides + random.RandfRange(-0.085f, 0.085f) + sides;
			float depth = Mathf.Sqrt(1f - (i + 0.5f) / count) * 0.87f;
			// Pull neighbours towards three winding stands, leaving gaps between them.
			float band = (perimeter * 3 / sides + phase) * Mathf.Tau + depth * 3f;
			perimeter -= Mathf.Sin(band) * 0.22f;
			float stand = Mathf.Cos(band);
			depth = Mathf.Clamp(depth + stand * 0.055f + random.RandfRange(-0.06f, 0.06f), 0.04f, 0.86f);
			int side = Mathf.FloorToInt(perimeter) % sides;
			var a = (tile.Vertices[side] - tile.Center) * faceScale;
			var b = (tile.Vertices[(side + 1) % sides] - tile.Center) * faceScale;
			var right = (b - a).Slide(up).Normalized();
			var forward = up.Cross(right);
			var root = tile.Center + a.Lerp(b, perimeter - Mathf.Floor(perimeter)) * depth;
			float height = random.RandfRange(0.31f, 0.61f) + stand * 0.06f;
			float radius = Mathf.Min(inradius * (1f - depth), random.RandfRange(0.17f, 0.234f) + stand * 0.018f);
			shadows[i] = new Vector4(root.Dot(axis), root.Dot(across), height * shadowScale, 1f / (radius * radius));

			var surface = i < sides * EdgeTreesPerSide ? edge : centre;
			float tone = random.Randf();
			var green = new Color(0.004f, 0.016f, 0.012f).Lerp(new Color(0.048f, 0.145f, 0.04f), tone * tone);
			var crown = tone > 0.91f ? new Color(0.65f, 0.39f, 0.055f)
				: green.Lerp(new Color(0.23f, 0.29f, 0.06f), tone * 0.55f);
			float angle = random.RandfRange(0, Mathf.Tau);
			for (int layer = 0; layer < BranchCounts.Length; layer++)
			{
				float t = layer / (BranchCounts.Length - 1f);
				var basePoint = root + up * height * t * 0.62f;
				var tip = root + up * height * (0.45f + t * 0.55f);
				var foliage = green.Darkened(0.75f * (1f - t)).Lerp(crown, t * t);
				angle += random.RandfRange(0.35f, 0.85f);
				AddBranches(surface, random, basePoint, tip, right, forward, angle,
					radius * (1f - 0.59f * t), BranchCounts[layer], foliage);
			}
		}
		return (edge.Commit(), centre.Commit(), shadows, axis);
	}

	private static void AddBranches(SurfaceTool surface, RandomNumberGenerator random, Vector3 bottom,
		Vector3 top, Vector3 right, Vector3 forward, float angle, float radius, int count, Color foliage)
	{
		var up = (top - bottom).Normalized();
		float step = Mathf.Tau / count;
		var inner = bottom.Lerp(top, 0.21f);
		var shade = foliage.Darkened(0.79f);
		var left = right * Mathf.Cos(angle) + forward * Mathf.Sin(angle);
		for (int i = 0; i < count; i++)
		{
			float start = angle + i * step;
			float middle = start + step * random.RandfRange(0.35f, 0.65f);
			var direction = right * Mathf.Cos(middle) + forward * Mathf.Sin(middle);
			var end = bottom.Lerp(top, random.RandfRange(0f, 0.22f)) + direction * radius * random.RandfRange(0.74f, 1f);
			var normal = (up * 0.65f + direction).Normalized();
			var highlight = foliage.Lerp(new Color(0.36f, 0.29f, 0.048f), random.RandfRange(0.01f, 0.09f));
			// Two sloped faces meet at the branch ridge. Recessed gaps stay dark.
			var next = right * Mathf.Cos(start + step) + forward * Mathf.Sin(start + step);
			AddVertex(surface, top, up, foliage);
			AddVertex(surface, end, normal, highlight);
			AddVertex(surface, inner + left * radius * 0.66f, left, shade);
			AddVertex(surface, top, up, foliage);
			AddVertex(surface, inner + next * radius * 0.66f, next, shade);
			AddVertex(surface, end, normal, highlight);
			left = next;
		}
	}

	private static void AddVertex(SurfaceTool surface, Vector3 position, Vector3 normal, Color color)
	{
		surface.SetNormal(normal);
		surface.SetColor(color);
		surface.AddVertex(position);
	}
}
