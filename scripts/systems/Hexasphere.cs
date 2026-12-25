using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Worldbreaker.Systems;

public static class Hexasphere
{
	private static readonly float GoldenRatio = (1f + Mathf.Sqrt(5f)) / 2f;
	private static readonly Vector3[] IcosahedronVertices =
	[
		new(-1, GoldenRatio, 0), new(1, GoldenRatio, 0),
		new(-1, -GoldenRatio, 0), new(1, -GoldenRatio, 0),
		new(0, -1, GoldenRatio), new(0, 1, GoldenRatio),
		new(0, -1, -GoldenRatio), new(0, 1, -GoldenRatio),
		new(GoldenRatio, 0, -1), new(GoldenRatio, 0, 1),
		new(-GoldenRatio, 0, -1), new(-GoldenRatio, 0, 1)
	];
	// Each face's indices are sorted so shared edges yield the same subdivision keys.
	private static readonly Vector3I[] IcosahedronFaces =
	[
		new(0, 5, 11), new(0, 1, 5), new(0, 1, 7), new(0, 7, 10), new(0, 10, 11),
		new(1, 5, 9), new(4, 5, 11), new(2, 10, 11), new(6, 7, 10), new(1, 7, 8),
		new(3, 4, 9), new(2, 3, 4), new(2, 3, 6), new(3, 6, 8), new(3, 8, 9),
		new(4, 5, 9), new(2, 4, 11), new(2, 6, 10), new(6, 7, 8), new(1, 8, 9)
	];

	public static IReadOnlyList<Tile> Create(int frequency, float radius)
	{
		ArgumentOutOfRangeException.ThrowIfLessThan(frequency, 1);
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(radius);

		var subdivisionIds = new Dictionary<Vector3I, int>();
		var cells = new List<Cell>();
		var faceVertices = new int[frequency + 1, frequency + 1];

		foreach (var face in IcosahedronFaces)
		{
			for (int a = 0; a <= frequency; a++)
			{
				for (int b = 0; b <= frequency - a; b++)
				{
					int c = frequency - a - b;
					var weights = new Vector3I(a, b, c);
					var key = GetSubdivisionKey(face, weights, frequency);
					if (!subdivisionIds.TryGetValue(key, out int id))
					{
						var vertex = (IcosahedronVertices[face.X] * a
							+ IcosahedronVertices[face.Y] * b
							+ IcosahedronVertices[face.Z] * c).Normalized() * radius;
						id = cells.Count;
						subdivisionIds.Add(key, id);
						cells.Add(new Cell(vertex));
					}
					faceVertices[a, b] = id;
				}
			}

			for (int a = 0; a < frequency; a++)
			{
				for (int b = 0; b < frequency - a; b++)
				{
					int nextA = faceVertices[a + 1, b];
					int nextB = faceVertices[a, b + 1];
					AddTriangle(cells, faceVertices[a, b], nextA, nextB, radius);
					if (a + b < frequency - 1)
						AddTriangle(cells, nextA, nextB, faceVertices[a + 1, b + 1], radius);
				}
			}
		}

		return cells.Select(CreateTile).ToArray();
	}

	private static Vector3I GetSubdivisionKey(Vector3I face, Vector3I weights, int frequency)
	{
		// Encode only nonzero weights. A point on a shared edge then has the same
		// integer representation in both faces, without a floating-point weld.
		var key = new Vector3I(-1, -1, -1);
		int next = 0;
		for (int i = 0; i < 3; i++)
		{
			if (weights[i] > 0)
				key[next++] = face[i] * (frequency + 1) + weights[i];
		}
		return key;
	}

	private static void AddTriangle(List<Cell> cells, int a, int b, int c, float radius)
	{
		var corner = (cells[a].Center + cells[b].Center + cells[c].Center).Normalized() * radius;
		cells[a].AddCorner(corner, b, c);
		cells[b].AddCorner(corner, c, a);
		cells[c].AddCorner(corner, a, b);
	}

	private static Tile CreateTile(Cell cell, int id)
	{
		var normal = cell.Center.Normalized();
		var reference = Mathf.Abs(normal.Y) > 0.9f ? Vector3.Right : Vector3.Up;
		var tangent = reference.Cross(normal).Normalized();
		var bitangent = normal.Cross(tangent);
		// Godot's front faces use clockwise winding when viewed from outside.
		var corners = cell.Corners
			.OrderByDescending(corner => Mathf.Atan2(corner.Dot(bitangent), corner.Dot(tangent)))
			.ToList();

		return new Tile
		{
			Id = id,
			Center = cell.Center,
			SurfaceNormal = normal,
			Vertices = corners,
			NeighborIds = cell.Neighbors.OrderBy(neighbor => neighbor).ToList(),
			IsPentagon = corners.Count == 5
		};
	}

	private sealed class Cell(Vector3 center)
	{
		public Vector3 Center { get; } = center;
		public List<Vector3> Corners { get; } = new();
		public HashSet<int> Neighbors { get; } = new();

		public void AddCorner(Vector3 corner, int firstNeighbor, int secondNeighbor)
		{
			Corners.Add(corner);
			Neighbors.Add(firstNeighbor);
			Neighbors.Add(secondNeighbor);
		}
	}
}
