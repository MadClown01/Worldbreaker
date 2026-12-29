using System.Collections.Generic;
using Godot;
using TileModel = Worldbreaker.Systems.Tile;

namespace Worldbreaker.UI;

internal static class MovementBoundary
{
	private static readonly Color Backing = new("072467");
	private static readonly Color NeonBlue = new("00bfff");

	internal static Dictionary<(Vector3 Start, Vector3 End), TileModel> FindEdges(IEnumerable<TileModel> area)
	{
		var edges = new Dictionary<(Vector3, Vector3), TileModel>();
		foreach (var tile in area)
		{
			// Hexasphere shares exact corners and winds every face clockwise.
			var corners = tile.Vertices;
			for (int i = 0; i < corners.Count; i++)
			{
				var a = corners[i];
				var b = corners[(i + 1) % corners.Count];
				if (!edges.Remove((b, a)))
					edges.Add((a, b), tile);
			}
		}
		return edges;
	}

	public static void Draw(ImmediateMesh mesh, IEnumerable<TileModel> area)
	{
		var edges = FindEdges(area);
		if (edges.Count == 0)
			return;

		// Adjacent boundary edges share a corner. Average their inward directions
		// to join the strips at both convex and concave turns on the globe.
		var inward = new Dictionary<Vector3, Vector3>();
		foreach (var ((start, end), tile) in edges)
		{
			var direction = (tile.Center - (start + end) * 0.5f).Slide(tile.SurfaceNormal).Normalized();
			inward[start] = inward.GetValueOrDefault(start) + direction;
			inward[end] = inward.GetValueOrDefault(end) + direction;
		}

		mesh.SurfaceBegin(Mesh.PrimitiveType.Triangles);
		foreach (var (start, end) in edges.Keys)
		{
			var a = inward[start].Slide(start.Normalized()).Normalized();
			var b = inward[end].Slide(end.Normalized()).Normalized();
			DrawStrip(mesh, start, end, a, b, 0.06f, 0.045f, Backing);
			DrawStrip(mesh, start, end, a, b, 0.042f, 0.05f, NeonBlue);
		}
		mesh.SurfaceEnd();
	}

	private static void DrawStrip(ImmediateMesh mesh, Vector3 start, Vector3 end, Vector3 a, Vector3 b,
		float halfWidth, float height, Color color)
	{
		start += start.Normalized() * height;
		end += end.Normalized() * height;
		a *= halfWidth;
		b *= halfWidth;
		mesh.SurfaceSetColor(color);
		mesh.SurfaceAddVertex(start + a);
		mesh.SurfaceAddVertex(start - a);
		mesh.SurfaceAddVertex(end - b);
		mesh.SurfaceAddVertex(start + a);
		mesh.SurfaceAddVertex(end - b);
		mesh.SurfaceAddVertex(end + b);
	}
}
