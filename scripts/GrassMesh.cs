using Godot;
using TileModel = Worldbreaker.Systems.Tile;

namespace Worldbreaker.UI;

internal static class GrassMesh
{
	public static ArrayMesh Build(TileModel tile, float faceScale)
	{
		var random = new RandomNumberGenerator { Seed = 4127UL + (ulong)tile.Id };
		var surface = new SurfaceTool();
		surface.Begin(Mesh.PrimitiveType.Triangles);
		var normal = tile.SurfaceNormal;
		var tangent = (Mathf.Abs(normal.Y) > 0.9f ? Vector3.Right : Vector3.Up).Cross(normal).Normalized();
		var bitangent = normal.Cross(tangent);
		float inset = faceScale * 0.90f;
		int sides = tile.Vertices.Count;

		for (int tuft = 0; tuft < sides * 5; tuft++)
		{
			int edge = random.RandiRange(0, sides - 1);
			float u = random.Randf();
			float v = random.Randf();
			if (u + v > 1f)
			{
				u = 1f - u;
				v = 1f - v;
			}

			// Seed each tuft on the rendered triangle so it follows the curved tile's surface.
			var start = tile.Center + inset * (u * (tile.Vertices[edge] - tile.Center)
				+ v * (tile.Vertices[(edge + 1) % sides] - tile.Center));
			float angle = random.Randf() * Mathf.Tau;
			for (int blade = 0; blade < 3; blade++)
			{
				float heading = angle + blade * Mathf.Tau / 3f;
				var lean = tangent * Mathf.Cos(heading) + bitangent * Mathf.Sin(heading);
				AddBlade(surface, start, normal, lean, random);
			}
		}

		return surface.Commit();
	}

	private static void AddBlade(SurfaceTool surface, Vector3 start, Vector3 normal, Vector3 lean,
		RandomNumberGenerator random)
	{
		float height = random.RandfRange(0.065f, 0.14f);
		var halfWidth = normal.Cross(lean) * random.RandfRange(0.012f, 0.023f);
		var root = start + lean * random.RandfRange(0.006f, 0.022f);
		var bend = root + normal * (height * 0.65f) + lean * (height * 0.23f);
		var tip = root + normal * height + lean * (height * random.RandfRange(0.40f, 0.68f));
		var lowerLeft = root - halfWidth;
		var lowerRight = root + halfWidth;
		var upperLeft = bend - halfWidth * 0.55f;
		var upperRight = bend + halfWidth * 0.55f;

		var rootColor = new Color(0.15f, 0.27f, 0.075f);
		var tipColor = new Color(0.29f, 0.47f, 0.12f)
			.Lerp(new Color(0.53f, 0.67f, 0.24f), random.Randf());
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
