using System.Collections.Generic;
using Godot;
using TileModel = Worldbreaker.Systems.Tile;

namespace Worldbreaker.UI;

internal static class IceMesh
{
	private const int StepsPerSide = 8;
	private const int FaultColumn = StepsPerSide / 2;
	private static readonly float[] Radii =
		[0.1f, 0.2f, 0.3f, 0.39f, 0.48f, 0.55f, 0.62f, 0.68f, 0.75f, 0.81f, 0.87f, 0.94f, 1f];
	private static readonly Color BlueIce = new Color("627f94").SrgbToLinear();
	private static readonly Color Snow = new Color("a9b5b9").SrgbToLinear();
	private static readonly Color Fracture = new Color("354f63").SrgbToLinear();

	public static ArrayMesh Build(TileModel tile, float faceScale,
		IReadOnlyDictionary<Vector3, BiomeSurface> corners = null)
	{
		using var random = new RandomNumberGenerator { Seed = 421UL + (ulong)tile.Id };
		using var wind = new FastNoiseLite { Frequency = 1.6f, FractalOctaves = 3 };
		using var surface = new SurfaceTool();
		surface.Begin(Mesh.PrimitiveType.Triangles);
		int sides = tile.Vertices.Count;
		int count = sides * StepsPerSide;
		int faultSide = random.RandiRange(0, sides - 1);
		float drift = random.RandfRange(-0.2f, 0.2f);
		var up = tile.SurfaceNormal;
		float planetRadius = tile.Center.Length();
		surface.SetNormal(up);
		surface.SetUV(SnowUv(tile.Center, planetRadius));
		surface.SetColor(SnowCover(wind, tile.Center));
		surface.AddVertex(tile.Center);

		for (int ring = 0; ring < Radii.Length; ring++)
		{
			float radius = Radii[ring];
			float bend = 0.5f + drift * (radius - 0.5f) + random.RandfRange(-0.08f, 0.08f);
			float strength = Mathf.SmoothStep(0.55f, 0.75f, radius) * (1f - Mathf.SmoothStep(0.75f, 1f, radius));
			float slope = Mathf.SmoothStep(0.55f, 1f, radius);
			for (int step = 0; step < count; step++)
			{
				int side = step / StepsPerSide;
				int column = step % StepsPerSide;
				var a = tile.Center.Lerp(tile.Vertices[side], faceScale);
				var b = tile.Center.Lerp(tile.Vertices[(side + 1) % sides], faceScale);
				float t = (float)column / StepsPerSide;
				float cut = side == faultSide ? strength : 0f;
				if (side == (faultSide + 2) % sides && tile.Id % 2 == 0)
					cut = strength * 0.75f;
				// Narrow the colour band without lifting the ice above the snowfield.
				int offset = column - FaultColumn;
				if (cut > 0f && Mathf.Abs(offset) <= 1)
					t = Mathf.Lerp(t, bend + offset * 0.022f, strength);
				var edge = a.Lerp(b, t);
				var ground = radius == 1f ? edge : tile.Center.Lerp(edge, radius);
				var color = SnowCover(wind, ground);
				if (offset == 0)
					color = color.Lerp(Fracture, cut);
				if (corners != null && radius > 0.55f)
				{
					var left = corners[tile.Vertices[side]];
					var right = corners[tile.Vertices[(side + 1) % sides]];
					float thaw = 1f - Mathf.Lerp(left.Cover.X, right.Cover.X, t);
					var rim = left.Ground.Lerp(right.Ground, t);
					color = color.Lerp(rim, slope * Mathf.Min(1f, 2f * thaw));
				}

				// Keep the centre level and meet the inset tile outline exactly.
				var flat = tile.Center + (ground - tile.Center).Slide(up);
				var position = radius == 1f ? edge : flat.Lerp(ground, slope);
				surface.SetNormal(up.Lerp(position.Normalized(), slope).Normalized());
				surface.SetUV(SnowUv(position, planetRadius));
				surface.SetColor(color);
				surface.AddVertex(position);

				int outer = 1 + ring * count + step;
				int next = 1 + ring * count + (step + 1) % count;
				surface.AddIndex(ring == 0 ? 0 : outer - count);
				surface.AddIndex(outer);
				surface.AddIndex(next);
				if (ring > 0)
				{
					surface.AddIndex(outer - count);
					surface.AddIndex(next);
					surface.AddIndex(next - count);
				}
			}
		}
		return surface.Commit();
	}

	// Stretch the shared fine detail along the same wind direction as the broad snowfields.
	private static Vector2 SnowUv(Vector3 point, float planetRadius) =>
		new Vector2(0.5f, 0.5f) + new Vector2(point.X + point.Z * 0.35f, point.Z * 2.8f - point.X)
			* (0.23f / planetRadius);

	private static Color SnowCover(FastNoiseLite wind, Vector3 point)
	{
		// Sample in planet space so the long snow streaks continue across tile boundaries.
		float streak = wind.GetNoise3D(point.X + point.Z * 0.35f, point.Y, point.Z * 2.8f - point.X);
		return BlueIce.Lerp(Snow, Mathf.SmoothStep(-0.24f, 0.26f, streak));
	}
}
