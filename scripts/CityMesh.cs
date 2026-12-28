using Godot;
using TileModel = Worldbreaker.Systems.Tile;

namespace Worldbreaker.UI;

internal static class CityMesh
{
	private static readonly Color Asphalt = new("293443");
	private static readonly Color Roof = new("adbac2");
	private static readonly Color Glass = new("253e53");
	private static readonly Color LitWindows = new("ffbf64");

	public static ArrayMesh BuildOutline(TileModel tile, float faceScale)
	{
		const float innerScale = 0.925f;
		// Follow each sloping face just above the roads.
		var origin = tile.Center + tile.SurfaceNormal * 0.014f;
		using var outline = new SurfaceTool();
		outline.Begin(Mesh.PrimitiveType.Triangles);
		var corners = tile.Vertices;
		for (int i = 0; i < corners.Count; i++)
		{
			var a = (corners[i] - tile.Center) * faceScale;
			var b = (corners[(i + 1) % corners.Count] - tile.Center) * faceScale;
			Quad(outline, origin + a * innerScale, origin + a, origin + b, origin + b * innerScale, Colors.White);
		}
		return outline.Commit();
	}

	public static (ArrayMesh Perimeter, ArrayMesh Center) Build(TileModel tile, float faceScale)
	{
		using var perimeter = new SurfaceTool();
		using var center = new SurfaceTool();
		perimeter.Begin(Mesh.PrimitiveType.Triangles);
		center.Begin(Mesh.PrimitiveType.Triangles);
		var random = new System.Random(tile.Id);
		var up = tile.SurfaceNormal;
		var origin = tile.Center;
		var corners = tile.Vertices;
		for (int i = 0; i < corners.Count; i++)
		{
			var corner = (corners[i] - origin) * faceScale;
			var next = (corners[(i + 1) % corners.Count] - origin) * faceScale;
			// Follow the sloped tile fan and meet the opposite road at the edge midpoint.
			var left = corner.Lerp(next, 0.43f);
			var right = corner.Lerp(next, 0.57f);
			var pavement = origin + up * 0.006f;
			Quad(perimeter, pavement + left * 0.48f, pavement + left, pavement + right,
				pavement + right * 0.48f, Asphalt);

			var radial = corner.Slide(up);
			var radius = radial.Length();
			var outward = radial.Normalized();
			var across = up.Cross(outward);
			var wall = new Color("536779").Lerp(new Color("91a2ae"), random.NextSingle());
			// Low paired buildings leave the middle clear for a rotating vehicle.
			const float plazaRadius = 0.96f;
			var depth = Mathf.Min(radius * 0.09f, (radius * 0.91f - plazaRadius) / 2.12f);
			if (depth > 0.025f)
			{
				var row = origin + corner * (0.91f - 1.06f * depth / radius);
				for (int side = -1; side <= 1; side += 2)
				{
					var lot = row + across * (side * radius * 0.095f);
					Building(perimeter, lot, up, across * radius * 0.075f, outward * depth,
						radius * (0.13f + random.NextSingle() * 0.13f), wall, random.Next(4) == 0);
				}
			}

			Building(center, origin + corner * 0.44f, up, across * radius * 0.13f,
				outward * radius * 0.145f, radius * (0.26f + random.NextSingle() * 0.31f), wall, i % 3 == 0);
		}

		var axis = (corners[0] - origin).Slide(up);
		var tangent = up.Cross(axis);
		Building(center, origin, up, tangent * 0.16f, axis * 0.16f, axis.Length() * 0.73f, Roof, true);
		Box(center, origin + up * axis.Length() * 0.78f, up, tangent * 0.012f, axis * 0.012f,
			axis.Length() * 0.18f, Glass);
		return (perimeter.Commit(), center.Commit());
	}

	private static void Building(SurfaceTool mesh, Vector3 lot, Vector3 up, Vector3 x, Vector3 z,
		float height, Color wall, bool lit)
	{
		// Sink foundations into the curved ground so their downhill sides don't float.
		const float foundation = 0.07f;
		Box(mesh, lot - up * foundation, up, x, z, height + foundation, wall);
		var roof = lot + up * height;
		Box(mesh, roof - up * 0.075f, up, x * 1.02f, z * 1.02f, 0.045f, lit ? LitWindows : Glass);
		Box(mesh, roof, up, x * 1.06f, z * 1.06f, 0.025f, Roof);
		Box(mesh, roof + up * 0.025f + x * 0.2f, up, x * 0.44f, z * 0.52f, 0.06f, wall);
	}

	private static void Box(SurfaceTool mesh, Vector3 origin, Vector3 up, Vector3 x, Vector3 z,
		float height, Color color)
	{
		var a = origin - x - z;
		var b = origin + x - z;
		var c = origin + x + z;
		var d = origin - x + z;
		var h = up * height;
		Quad(mesh, a + h, b + h, c + h, d + h, color);
		Quad(mesh, a, b, b + h, a + h, color);
		Quad(mesh, b, c, c + h, b + h, color);
		Quad(mesh, c, d, d + h, c + h, color);
		Quad(mesh, d, a, a + h, d + h, color);
	}

	private static void Quad(SurfaceTool mesh, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
	{
		mesh.SetNormal((c - a).Cross(b - a).Normalized());
		mesh.SetColor(color);
		mesh.AddVertex(a);
		mesh.AddVertex(b);
		mesh.AddVertex(c);
		mesh.AddVertex(a);
		mesh.AddVertex(c);
		mesh.AddVertex(d);
	}
}
