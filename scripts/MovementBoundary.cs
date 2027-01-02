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

	public static void Draw(ImmediateMesh mesh, IEnumerable<TileModel> area) =>
		DrawPerimeter(mesh, area, landing: false);

	public static void DrawLandingArea(ImmediateMesh mesh, IEnumerable<TileModel> area) =>
		DrawPerimeter(mesh, area, landing: true);

	private static void DrawPerimeter(ImmediateMesh mesh, IEnumerable<TileModel> area, bool landing)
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
			if (landing)
			{
				var cyan = new Color("39f4ff");
				var fade = new Color(cyan, 0f);
				var halo = new Color(cyan, 0.55f);
				var left = start + start.Normalized() * 0.06f;
				var right = end + end.Normalized() * 0.06f;
				DrawBand(mesh, left, right, a, b, -0.13f, -0.03f, fade, halo);
				DrawBand(mesh, left, right, a, b, -0.03f, 0.03f, cyan, cyan);
				DrawBand(mesh, left, right, a, b, 0.03f, 0.13f, halo, fade);
				continue;
			}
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
		DrawBand(mesh, start, end, a, b, -halfWidth, halfWidth, color, color);
	}

	public static void DrawTileOutline(ImmediateMesh mesh, TileModel tile, Color color)
	{
		// Inset the ring so a site on the perimeter still shows both outlines.
		mesh.SurfaceBegin(Mesh.PrimitiveType.Triangles);
		for (int i = 0; i < tile.Vertices.Count; i++)
		{
			var start = tile.Vertices[i];
			var end = tile.Vertices[(i + 1) % tile.Vertices.Count];
			var up = tile.SurfaceNormal * 0.065f;
			var a = tile.Center - start;
			var b = tile.Center - end;
			DrawBand(mesh, start + up, end + up, a, b, 0.09f, 0.18f, Backing, Backing);
			up += tile.SurfaceNormal * 0.006f;
			DrawBand(mesh, start + up, end + up, a, b, 0.105f, 0.165f, color, color);
		}
		mesh.SurfaceEnd();
	}

	private static void DrawBand(ImmediateMesh mesh, Vector3 start, Vector3 end, Vector3 a, Vector3 b,
		float outer, float inner, Color outerColor, Color innerColor)
	{
		mesh.SurfaceSetColor(innerColor);
		mesh.SurfaceAddVertex(start + a * inner);
		mesh.SurfaceSetColor(outerColor);
		mesh.SurfaceAddVertex(start + a * outer);
		mesh.SurfaceAddVertex(end + b * outer);
		mesh.SurfaceSetColor(innerColor);
		mesh.SurfaceAddVertex(start + a * inner);
		mesh.SurfaceSetColor(outerColor);
		mesh.SurfaceAddVertex(end + b * outer);
		mesh.SurfaceSetColor(innerColor);
		mesh.SurfaceAddVertex(end + b * inner);
	}
}
