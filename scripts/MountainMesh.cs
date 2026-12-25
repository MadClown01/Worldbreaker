using Godot;
using TileModel = Worldbreaker.Systems.Tile;

namespace Worldbreaker.UI;

internal static class MountainMesh
{
	private const int PeakCount = 3;

	public static ArrayMesh Build(TileModel tile, float faceScale)
	{
		var random = new RandomNumberGenerator { Seed = 913UL + (ulong)tile.Id };
		var surface = new SurfaceTool();
		surface.Begin(Mesh.PrimitiveType.Triangles);
		var normal = tile.SurfaceNormal;
		var center = tile.Center;
		var rim = new Vector3[tile.Vertices.Count * 2];
		for (int i = 0; i < tile.Vertices.Count; i++)
		{
			var corner = tile.Vertices[i];
			var midpoint = corner.Lerp(tile.Vertices[(i + 1) % tile.Vertices.Count], 0.5f);
			rim[i * 2] = center.Lerp(corner, faceScale * random.RandfRange(0.63f, 0.83f)) - normal * 0.01f;
			rim[i * 2 + 1] = center.Lerp(midpoint, faceScale * random.RandfRange(0.67f, 0.83f)) - normal * 0.01f;
		}

		int firstEdge = random.RandiRange(0, rim.Length - 1);
		int dominantPeak = random.RandiRange(0, PeakCount - 1);
		float tallest = random.RandfRange(0.54f, 0.78f);
		var valley = center + normal * 0.13f;
		var saddles = new Vector3[PeakCount];
		for (int i = 0; i < PeakCount; i++)
		{
			int edge = (firstEdge + i * rim.Length / PeakCount) % rim.Length;
			saddles[i] = center.Lerp(rim[edge], 0.45f) + normal * random.RandfRange(0.12f, 0.19f);
		}

		// Each peak occupies a wedge of the footprint and shares its saddles with the neighbouring peaks.
		var foothill = new Color(0.36f, 0.35f, 0.31f);
		var rock = new Color(0.54f, 0.53f, 0.49f);
		var peak = new Color(0.69f, 0.68f, 0.63f);
		for (int i = 0; i < PeakCount; i++)
		{
			int start = firstEdge + i * rim.Length / PeakCount;
			int end = firstEdge + (i + 1) * rim.Length / PeakCount;
			int middle = (start + end) / 2;
			float blend = (start + end) % 2 * 0.5f;
			var outerMiddle = rim[middle % rim.Length].Lerp(rim[(middle + 1) % rim.Length], blend);
			float height = i == dominantPeak ? tallest : tallest * random.RandfRange(0.65f, 0.85f);
			var summit = center.Lerp(outerMiddle, random.RandfRange(0.42f, 0.60f)) + normal * height;

			for (int edge = start; edge < end; edge++)
			{
				var slope = foothill.Lerp(rock, random.RandfRange(0.20f, 0.60f));
				AddFace(surface, rim[edge % rim.Length], rim[(edge + 1) % rim.Length], summit, slope);
			}

			var leadingSaddle = saddles[i];
			var trailingSaddle = saddles[(i + 1) % PeakCount];
			AddFace(surface, rim[end % rim.Length], trailingSaddle, summit, rock);
			AddFace(surface, trailingSaddle, valley, summit, rock.Lerp(peak, 0.35f));
			AddFace(surface, valley, leadingSaddle, summit, rock.Lerp(peak, 0.55f));
			AddFace(surface, leadingSaddle, rim[start % rim.Length], summit, rock);
		}
		return surface.Commit();
	}

	private static void AddFace(SurfaceTool surface, Vector3 a, Vector3 b, Vector3 c, Color color)
	{
		surface.SetNormal((c - a).Cross(b - a).Normalized());
		surface.SetColor(color);
		surface.AddVertex(a);
		surface.AddVertex(b);
		surface.AddVertex(c);
	}
}
