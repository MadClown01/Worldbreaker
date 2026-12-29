using Godot;
using TileModel = Worldbreaker.Systems.Tile;

namespace Worldbreaker.UI;

internal static class CityMesh
{
	public static (MeshInstance3D Center, MeshInstance3D Paving) AddDistricts(Tile tile)
	{
		var data = tile.Data;
		var up = data.SurfaceNormal;
		var axis = (data.Vertices[0] - data.Center).Slide(up).Normalized();
		var frame = new Transform3D(new Basis(axis, up, axis.Cross(up)), data.Center);
		var model = GD.Load<PackedScene>("res://assets/foundry_hive.glb").Instantiate<Node3D>();
		var center = model.GetNode<MeshInstance3D>("CityCenter");
		var perimeter = model.GetNode<MeshInstance3D>("CityPerimeter");
		var paving = model.GetNode<MeshInstance3D>("CityPaving");
		foreach (var district in new[] { perimeter, center, paving })
		{
			district.Owner = null;
			model.RemoveChild(district);
			district.Transform = frame * district.Transform;
			tile.AddChild(district);
		}
		model.Free();
		return (center, paving);
	}

	public static ArrayMesh BuildOutline(TileModel tile, float faceScale)
	{
		const int dashesPerEdge = 3;
		const float innerScale = 0.885f;
		const float outerScale = 0.955f;
		// Follow each sloping face just above the roads.
		var origin = tile.Center + tile.SurfaceNormal * 0.014f;
		using var outline = new SurfaceTool();
		outline.Begin(Mesh.PrimitiveType.Triangles);
		var corners = tile.Vertices;
		for (int i = 0; i < corners.Count; i++)
		{
			var a = (corners[i] - tile.Center) * faceScale;
			var b = (corners[(i + 1) % corners.Count] - tile.Center) * faceScale;
			for (int dash = 0; dash < dashesPerEdge; dash++)
			{
				var left = a.Lerp(b, (dash + 0.15f) / dashesPerEdge);
				var right = a.Lerp(b, (dash + 0.85f) / dashesPerEdge);
				Quad(outline, origin + left * innerScale, origin + left * outerScale,
					origin + right * outerScale, origin + right * innerScale, Colors.White);
			}
		}
		return outline.Commit();
	}

	private static void Quad(SurfaceTool mesh, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
	{
		Triangle(mesh, a, b, c, color);
		Triangle(mesh, a, c, d, color);
	}

	private static void Triangle(SurfaceTool mesh, Vector3 a, Vector3 b, Vector3 c, Color color)
	{
		mesh.SetNormal((c - a).Cross(b - a).Normalized());
		mesh.SetColor(color);
		mesh.AddVertex(a);
		mesh.AddVertex(b);
		mesh.AddVertex(c);
	}
}
