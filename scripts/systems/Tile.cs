using Godot;
using System.Collections.Generic;

namespace Worldbreaker.Systems
{
	public class Tile
	{
		public int Id { get; set; }
		public Vector3 Center { get; set; }
		public Vector3 SurfaceNormal { get; set; } = Vector3.Up;
		public List<Vector3> Vertices { get; set; } = new();
		public List<int> NeighborIds { get; set; } = new();
		public bool IsPentagon { get; set; }
	}
}
