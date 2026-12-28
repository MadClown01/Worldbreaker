using Godot;
using TileModel = Worldbreaker.Systems.Tile;

namespace Worldbreaker.UI;

internal static class IceMesh
{
	private const float FlatRadius = 0.58f;
	private const float MaxRidgeHeight = 0.065f;

	public static ArrayMesh Build(TileModel tile)
	{
		using var surface = new SurfaceTool();
		surface.Begin(Mesh.PrimitiveType.Triangles);
		using var random = new RandomNumberGenerator { Seed = 421UL + (ulong)tile.Id };
		var snow = new Color("edf7fa").SrgbToLinear();
		var shadow = new Color("91c9df").SrgbToLinear();
		var fissure = new Color("468fac").SrgbToLinear();
		var up = tile.SurfaceNormal;
		int sides = tile.Vertices.Count;
		var inner = new Vector3[sides];
		var crest = new Vector3[sides];
		for (int i = 0; i < sides; i++)
		{
			var radial = (tile.Vertices[i] - tile.Center).Slide(up);
			inner[i] = tile.Center + radial * FlatRadius;
			crest[i] = tile.Center + radial * random.RandfRange(0.71f, 0.88f)
				+ up * random.RandfRange(0f, MaxRidgeHeight);
		}

		void Triangle(Vector3 a, Vector3 b, Vector3 c, Color color)
		{
			surface.SetNormal((c - a).Cross(b - a).Normalized());
			surface.SetColor(color);
			surface.AddVertex(a);
			surface.AddVertex(b);
			surface.AddVertex(c);
		}

		int crack = random.RandiRange(0, sides - 1);
		for (int i = 0; i < sides; i++)
		{
			int next = (i + 1) % sides;
			var rim = tile.Vertices[i];
			var end = tile.Vertices[next];
			var shade = snow.Lerp(shadow, random.RandfRange(0.2f, 0.85f));
			Triangle(tile.Center, inner[i], inner[next], snow);
			Triangle(inner[i], crest[next], inner[next], snow);

			// Split two facets to taper a hairline crack from the crest at both ends.
			var lip = crest[i];
			if (i == crack)
			{
				lip = crest[i].Lerp(crest[next], 0.035f);
				Triangle(inner[i], crest[i], lip, fissure);
				Triangle(crest[i], end, lip, fissure);
			}
			Triangle(inner[i], lip, crest[next], Colors.White);
			Triangle(lip, end, crest[next], shade);
			// Full-size outer edges meet the neighbouring ice face without a dark gap.
			Triangle(crest[i], rim, end, shade.Lerp(snow, 0.55f));
		}
		return surface.Commit();
	}
}
