using Godot;
using System.Collections.Generic;

namespace Worldbreaker.Systems
{
	public enum TerrainType { Grass, Ice, Ocean, Mountain, City, Tundra, Savannah, Desert }

	public class Tile
	{
		public int Id { get; set; }
		public Vector3 Center { get; set; }
		public Vector3 SurfaceNormal { get; set; } = Vector3.Up;
		public List<Vector3> Vertices { get; set; } = new();
		public List<int> NeighborIds { get; set; } = new();
		public bool IsPentagon { get; set; }
		public TerrainType Terrain { get; set; }
		public bool HasPineForest { get; set; }
		public bool IsPassable => Terrain is TerrainType.Grass or TerrainType.Ice or TerrainType.City
			or TerrainType.Tundra or TerrainType.Savannah or TerrainType.Desert;
	}
}
