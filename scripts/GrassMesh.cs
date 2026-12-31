using Godot;
using Worldbreaker.Systems;
using TileModel = Worldbreaker.Systems.Tile;

namespace Worldbreaker.UI;

internal static class GrassMesh
{
	private const int BladesPerTuft = 38;

	public static ArrayMesh Build(TileModel tile, float faceScale, out Vector4[] shadows)
	{
		using var random = new RandomNumberGenerator { Seed = 4127UL + (ulong)tile.Id };
		using var surface = new SurfaceTool();
		surface.Begin(Mesh.PrimitiveType.Triangles);
		int clusters = tile.Terrain switch
		{
			TerrainType.Tundra => 7,
			TerrainType.Savannah => 9,
			TerrainType.Desert => 4,
			_ => 14
		};
		shadows = new Vector4[clusters];
		int sides = tile.Vertices.Count;
		float phase = random.RandfRange(0, sides);
		for (int i = 0; i < clusters; i++)
		{
			// Spread clusters around the perimeter and leave the centre open for units.
			float perimeter = phase + (i + random.RandfRange(0.1f, 0.9f)) * sides / clusters;
			int edge = Mathf.FloorToInt(perimeter) % sides;
			var a = tile.Vertices[edge] - tile.Center;
			var b = tile.Vertices[(edge + 1) % sides] - tile.Center;
			var normal = b.Cross(a).Normalized();
			var tangent = (b - a).Normalized();
			var bitangent = normal.Cross(tangent);
			var along = a.Lerp(b, perimeter - Mathf.Floor(perimeter));
			var start = tile.Center + along * faceScale * random.RandfRange(0.34f, 0.83f);
			float size = random.RandfRange(0.7f, 1.15f);
			float radius = 0.14f * size;
			shadows[i] = new Vector4(start.X, start.Y, start.Z, 1f / (radius * radius));

			if (i == 0 || i == clusters / 2 || tile.Terrain == TerrainType.Desert)
			{
				AddStone(surface, start, normal, tangent, 0.06f * size, tile.Terrain);
				AddStone(surface, start + tangent * 0.075f * size, normal, bitangent, 0.032f * size, tile.Terrain);
				continue;
			}

			for (int blade = 0; blade < BladesPerTuft; blade++)
			{
				float heading = random.Randf() * Mathf.Tau;
				var lean = tangent * Mathf.Cos(heading) + bitangent * Mathf.Sin(heading);
				AddBlade(surface, start, normal, lean, size, random);
			}
		}

		return surface.Commit();
	}

	private static void AddStone(SurfaceTool surface, Vector3 start, Vector3 normal, Vector3 tangent, float radius,
		TerrainType terrain)
	{
		var across = normal.Cross(tangent) * 0.76f;
		var top = start + (normal * 0.72f + tangent * 0.16f) * radius;
		var baseColor = new Color(0.09f, 0.07f, 0.045f);
		var capColor = terrain switch
		{
			TerrainType.Desert => new Color(0.85f, 0.38f, 0.14f),
			TerrainType.Tundra => new Color(0.4f, 0.43f, 0.46f),
			_ => new Color(0.5f, 0.4f, 0.26f)
		};
		var a = start + tangent * radius;
		for (int i = 1; i <= 6; i++)
		{
			float angle = i * Mathf.Tau / 6;
			var b = start + (tangent * Mathf.Cos(angle) + across * Mathf.Sin(angle)) * radius;
			surface.SetNormal((a - top).Cross(b - top).Normalized());
			AddVertex(surface, top, capColor);
			AddVertex(surface, b, baseColor);
			AddVertex(surface, a, baseColor);
			a = b;
		}
	}

	private static void AddBlade(SurfaceTool surface, Vector3 start, Vector3 normal, Vector3 lean, float size,
		RandomNumberGenerator random)
	{
		float height = size * random.RandfRange(0.055f, 0.12f);
		var halfWidth = normal.Cross(lean) * size * random.RandfRange(0.006f, 0.013f);
		var root = start + lean * size * random.RandfRange(0.003f, 0.025f);
		var bend = root + normal * (height * 0.65f) + lean * (height * 0.23f);
		var tip = root + normal * height + lean * (height * random.RandfRange(0.40f, 0.68f));
		var lowerLeft = root - halfWidth;
		var lowerRight = root + halfWidth;
		var upperLeft = bend - halfWidth * 0.55f;
		var upperRight = bend + halfWidth * 0.55f;

		var rootColor = new Color(0.065f, 0.055f, 0.012f);
		var tipColor = new Color(0.36f, 0.32f, 0.045f)
			.Lerp(new Color(0.98f, 0.72f, 0.22f), random.Randf());
		var middleColor = rootColor.Lerp(tipColor, 0.70f);
		surface.SetNormal((normal + lean * 0.40f).Normalized());

		AddVertex(surface, lowerLeft, rootColor);
		AddVertex(surface, lowerRight, rootColor);
		AddVertex(surface, upperLeft, middleColor);
		AddVertex(surface, upperLeft, middleColor);
		AddVertex(surface, lowerRight, rootColor);
		AddVertex(surface, upperRight, middleColor);
		AddVertex(surface, upperLeft, middleColor);
		AddVertex(surface, upperRight, middleColor);
		AddVertex(surface, tip, tipColor);
	}

	private static void AddVertex(SurfaceTool surface, Vector3 position, Color color)
	{
		surface.SetColor(color);
		surface.AddVertex(position);
	}
}
