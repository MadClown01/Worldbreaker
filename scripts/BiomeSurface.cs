using System.Collections.Generic;
using Godot;
using Worldbreaker.Systems;
using TileModel = Worldbreaker.Systems.Tile;

namespace Worldbreaker.UI;

// Linear ground colour, snow cover and dune strength shared by all faces at a corner.
internal readonly record struct BiomeSurface(Color Ground, Vector2 Cover, Vector3 Normal = default)
{
	public static BiomeSurface For(TerrainType terrain) => terrain switch
	{
		TerrainType.Ice => new(new Color("91a6b4").SrgbToLinear(), Vector2.Right),
		TerrainType.Tundra => new(new Color("828775").SrgbToLinear(), new Vector2(0.32f, 0)),
		TerrainType.Savannah => new(new Color("a99760").SrgbToLinear(), Vector2.Zero),
		TerrainType.Desert => new(new Color("c4a274").SrgbToLinear(), Vector2.Down),
		TerrainType.Grass => new(new Color("787d4f").SrgbToLinear(), Vector2.Zero),
		_ => default
	};

	public static Dictionary<Vector3, BiomeSurface> SharedCorners(IEnumerable<TileModel> tiles)
	{
		var corners = new Dictionary<Vector3, BiomeSurface>();
		var counts = new Dictionary<Vector3, int>();
		foreach (var tile in tiles)
		{
			var surface = For(tile.Terrain);
			if (surface == default)
				continue;

			foreach (var point in tile.Vertices)
			{
				int count = counts.GetValueOrDefault(point) + 1;
				counts[point] = count;
				var previous = corners.GetValueOrDefault(point);
				corners[point] = new BiomeSurface(previous.Ground.Lerp(surface.Ground, 1f / count),
					previous.Cover.Lerp(surface.Cover, 1f / count), previous.Normal + tile.SurfaceNormal);
			}
		}
		return corners;
	}
}
