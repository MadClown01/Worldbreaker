using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Worldbreaker.Systems;

internal static class PlanetTerrain
{
	private const int GeneratedMountainCount = 8;
	private static readonly int[] FixedMountainIds = [36, 84, 91];
	private const int FixedOceanId = 63;
	private static readonly int[] CityTileIds = [28, 43, 62];
	private static readonly int[] PineForestIds = [3, 39, 61, 87];
	private static readonly float PolarIceCutoff = Mathf.Sin(Mathf.DegToRad(60f));
	private static readonly float DesertRadiusCosine = Mathf.Cos(Mathf.DegToRad(29f));
	private static readonly float DesertLatitudeLimit = Mathf.Sin(Mathf.DegToRad(20f));

	public static void Assign(IReadOnlyList<Tile> tiles, Vector3 startingDirection, params Tile[] openingTiles)
	{
		var opening = openingTiles.SelectMany(tile => tile.NeighborIds.Append(tile.Id)).ToHashSet();
		var continentCenter = startingDirection.Rotated(Vector3.Up, 0.72f);
		var ridgeNormal = startingDirection.Cross(Vector3.Up).Normalized();

		foreach (var tile in tiles)
			tile.Terrain = Mathf.Abs(tile.SurfaceNormal.Y) >= PolarIceCutoff ? TerrainType.Ice : TerrainType.Grass;

		foreach (int id in CityTileIds)
		{
			if (id < tiles.Count)
				tiles[id].Terrain = TerrainType.City;
		}

		if (FixedOceanId < tiles.Count)
			tiles[FixedOceanId].Terrain = TerrainType.Ocean;

		var terrainCandidates = tiles.Where(tile => tile.Terrain == TerrainType.Grass && !opening.Contains(tile.Id))
			.Select(tile => (Tile: tile, Elevation: Elevation(tile.SurfaceNormal, continentCenter)))
			.OrderBy(entry => entry.Elevation)
			.ThenBy(entry => entry.Tile.Id)
			.ToArray();

		// Fixed ocean is additional to the generated half of the board.
		foreach (var entry in terrainCandidates.Take(tiles.Count / 2))
			entry.Tile.Terrain = TerrainType.Ocean;

		foreach (var entry in terrainCandidates.Skip(tiles.Count / 2)
			.OrderBy(entry => Mathf.Abs(entry.Tile.SurfaceNormal.Dot(ridgeNormal)) - 0.25f * entry.Elevation)
			.Take(GeneratedMountainCount))
			entry.Tile.Terrain = TerrainType.Mountain;

		foreach (int id in FixedMountainIds)
		{
			if (id < tiles.Count)
				tiles[id].Terrain = TerrainType.Mountain;
		}

		foreach (var tile in tiles)
			tile.HasPineForest = tile.Terrain == TerrainType.Grass && PineForestIds.Contains(tile.Id);

		AssignBiomes(tiles, continentCenter);
	}

	private static void AssignBiomes(IReadOnlyList<Tile> tiles, Vector3 continentCenter)
	{
		var openLand = tiles.Where(tile => tile.Terrain == TerrainType.Grass && !tile.HasPineForest);
		foreach (var tile in openLand)
		{
			if (tile.NeighborIds.Any(id => tiles[id].Terrain == TerrainType.Ice))
				tile.Terrain = TerrainType.Tundra;
			else if (Mathf.Abs(tile.SurfaceNormal.Y) < DesertLatitudeLimit
				&& tile.SurfaceNormal.Dot(continentCenter) > DesertRadiusCosine)
				tile.Terrain = TerrainType.Desert;
		}

		// Re-evaluate the remaining grass only after the entire desert is known.
		foreach (var tile in openLand)
		{
			if (tile.NeighborIds.Any(id => tiles[id].Terrain == TerrainType.Desert))
				tile.Terrain = TerrainType.Savannah;
		}
	}

	private static float Elevation(Vector3 normal, Vector3 continentCenter) =>
		normal.Dot(continentCenter)
		+ 0.28f * Mathf.Sin(3.2f * normal.X - 4.7f * normal.Z)
		+ 0.22f * Mathf.Sin(4.4f * normal.Y + 2.9f * normal.Z);
}
