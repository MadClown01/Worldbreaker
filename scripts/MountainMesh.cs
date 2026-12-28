using Godot;
using TileModel = Worldbreaker.Systems.Tile;

namespace Worldbreaker.UI;

internal static class MountainMesh
{
	private const int Rings = 16;
	private const float SummitHeight = 0.82f;
	private const float MassifScale = 1.10f;

	public static ArrayMesh Build(TileModel tile, float faceScale)
	{
		using var random = new RandomNumberGenerator { Seed = 913UL + (ulong)tile.Id };
		using var erosion = new FastNoiseLite { Seed = tile.Id, Frequency = 2.4f, FractalOctaves = 2 };
		var axis = Vector2.Right.Rotated(random.Randf() * Mathf.Tau);
		var summit = new Vector2(random.RandfRange(-0.15f, 0.02f), random.RandfRange(-0.16f, 0f));
		var west = new Vector2(-0.47f, random.RandfRange(0.13f, 0.32f));
		var east = new Vector2(0.45f, random.RandfRange(-0.22f, 0.11f));
		var shoulder = summit + new Vector2(0.19f, 0.34f);
		int sides = tile.Vertices.Count;
		var positions = new Vector3[1 + sides * Rings * (Rings + 1) / 2];
		var coordinates = new Vector2[positions.Length];
		var indices = new int[3 * sides * Rings * Rings];
		int cursor = 0;

		// Subdivide the same fan as the tile face. Adjacent sectors share their entire seam.
		void Place(int index, Vector3 ground, Vector2 point, float radius)
		{
			var p = new Vector2(point.Dot(axis), point.Cross(axis)) / MassifScale;
			// Displace the rock faces together so adjacent ridges share the same fractures.
			var offset = new Vector2(erosion.GetNoise2D(p.X, p.Y), erosion.GetNoise2D(p.X + 5f, p.Y));
			p += offset * 0.075f;

			// Broad, angular faces meet at the summit. Narrower spurs fork below the snowline.
			float relief = Peak((p - summit) * 0.84f, 1.04f);
			relief = Mathf.Max(relief, Peak((p - west).Rotated(0.8f), 0.74f));
			relief = Mathf.Max(relief, Peak((p - east).Rotated(-1.1f), 0.81f));
			relief = Mathf.Max(relief, Spur(p, summit, shoulder, 0.96f, 0.65f));
			relief = Mathf.Max(relief, Spur(p, shoulder, new Vector2(-0.09f, 0.75f), 0.65f, 0.12f));
			relief = Mathf.Max(relief, Spur(p, shoulder, new Vector2(0.59f, 0.51f), 0.65f, 0.19f));
			relief = Mathf.Max(relief, Spur(p, summit, new Vector2(-0.43f, -0.63f), 0.97f, 0.22f));
			relief = Mathf.Max(relief, Spur(p, east, new Vector2(0.27f, -0.72f), 0.76f, 0.15f));
			relief = Mathf.Max(relief, Spur(p, west, new Vector2(-0.72f, -0.22f), 0.68f, 0.16f));
			relief = Mathf.Max(relief, 0.49f - 0.57f * radius / MassifScale + offset.Y * 0.10f);
			float fade = 1f - Mathf.SmoothStep(0.82f, 1f, radius);
			float elevation = Mathf.Clamp(relief, 0f, 1f) * fade;
			coordinates[index] = new Vector2(0f, elevation);
			positions[index] = ground + tile.SurfaceNormal * (SummitHeight * elevation - 0.008f);
		}

		Place(0, tile.Center, Vector2.Zero, 0f);
		for (int ring = 1; ring <= Rings; ring++)
		{
			float radius = (float)ring / Rings;
			for (int step = 0; step < sides * ring; step++)
			{
				int side = step / ring;
				int column = step % ring;
				float t = (float)column / ring;
				var edge = tile.Vertices[side].Lerp(tile.Vertices[(side + 1) % sides], t);
				var ground = tile.Center.Lerp(edge, faceScale * radius);
				var start = Vector2.Right.Rotated(side * Mathf.Tau / sides);
				var end = Vector2.Right.Rotated((side + 1) * Mathf.Tau / sides);
				int outer = Index(sides, ring, step);
				Place(outer, ground, start.Lerp(end, t) * radius, radius);

				int inner = Index(sides, ring - 1, step - side);
				int next = Index(sides, ring, step + 1);
				indices[cursor++] = inner;
				indices[cursor++] = outer;
				indices[cursor++] = next;
				if (column < ring - 1)
				{
					indices[cursor++] = inner;
					indices[cursor++] = next;
					indices[cursor++] = Index(sides, ring - 1, step - side + 1);
				}
			}
		}

		return Shade(positions, coordinates, indices, tile.SurfaceNormal);
	}

	private static float Peak(Vector2 offset, float height)
	{
		float cliff = Mathf.Max(2.15f * offset.X, -1.65f * offset.X);
		float slope = Mathf.Max(1.48f * offset.Y, -2.05f * offset.Y);
		return height - Mathf.Max(cliff, slope) - 0.52f * Mathf.Min(cliff, slope);
	}

	private static float Spur(Vector2 point, Vector2 start, Vector2 end, float top, float foot)
	{
		var span = end - start;
		float t = Mathf.Clamp((point - start).Dot(span) / span.LengthSquared(), 0f, 1f);
		return Mathf.Lerp(top, foot, t) - 1.92f * point.DistanceTo(start + span * t);
	}

	private static int Index(int sides, int ring, int step) =>
		ring == 0 ? 0 : 1 + sides * ring * (ring - 1) / 2 + step % (sides * ring);

	private static ArrayMesh Shade(Vector3[] positions, Vector2[] coordinates, int[] indices, Vector3 up)
	{
		var normals = new Vector3[positions.Length];
		var curvature = new float[positions.Length];
		for (int i = 0; i < indices.Length; i += 3)
		{
			int a = indices[i];
			int b = indices[i + 1];
			int c = indices[i + 2];
			var normal = (positions[c] - positions[a]).Cross(positions[b] - positions[a]).Normalized();
			float mean = (coordinates[a].Y + coordinates[b].Y + coordinates[c].Y) / 3f;
			for (int j = i; j < i + 3; j++)
			{
				int vertex = indices[j];
				normals[vertex] += normal;
				curvature[vertex] += coordinates[vertex].Y - mean;
			}
		}

		// Bake dark cuts and pale exposed ribs so the relief survives ambient light on the far hemisphere.
		var key = (Mathf.Abs(up.Y) > 0.95f ? Vector3.Right : Vector3.Up).Cross(up).Normalized();
		var shale = new Color("242328");
		var iron = new Color("655d53");
		var granite = new Color("afa38b");
		var colors = new Color[positions.Length];
		for (int i = 0; i < colors.Length; i++)
		{
			normals[i] = normals[i].Normalized();
			float exposure = Mathf.SmoothStep(-0.15f, 0.22f, curvature[i]);
			float light = Mathf.SmoothStep(-0.4f, 0.5f, normals[i].Dot(key));
			coordinates[i].X = light;
			var rock = iron.Lerp(granite, light * 0.75f + normals[i].Dot(up) * 0.25f);
			colors[i] = new Color(shale.Lerp(rock, 0.29f + 0.71f * exposure).SrgbToLinear(), exposure);
		}

		using var arrays = new Godot.Collections.Array();
		arrays.Resize((int)Mesh.ArrayType.Max);
		arrays[(int)Mesh.ArrayType.Vertex] = positions;
		arrays[(int)Mesh.ArrayType.Normal] = normals;
		arrays[(int)Mesh.ArrayType.Color] = colors;
		arrays[(int)Mesh.ArrayType.TexUV] = coordinates;
		arrays[(int)Mesh.ArrayType.Index] = indices;
		var mesh = new ArrayMesh();
		mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
		return mesh;
	}
}
