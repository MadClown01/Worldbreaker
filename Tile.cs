using Godot;
using System;
using TileModel = Worldbreaker.Systems.Tile;

namespace Worldbreaker.UI
{
	public partial class Tile : Area3D
	{
		public event Action Clicked;
		public TileModel Data { get; private set; }

		private StandardMaterial3D _material;

		public void Setup(TileModel data, Color color, bool pickable)
		{
			Data = data;
			InputRayPickable = pickable;
			_material = new StandardMaterial3D { AlbedoColor = color };
			BuildMesh();
		}

		public override void _InputEvent(Camera3D camera, InputEvent @event, Vector3 eventPosition,
			Vector3 normal, int shapeIdx)
		{
			if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true })
				Clicked?.Invoke();
		}

		public void SetColor(Color color)
		{
			_material.AlbedoColor = color;
		}

		private void BuildMesh()
		{
			var vertices = Data.Vertices;
			var center = Data.Center;
			int n = vertices.Count;

			var positions = new System.Collections.Generic.List<Vector3>();
			var normals = new System.Collections.Generic.List<Vector3>();
			var normal = Vector3.Zero;

			// Godot uses clockwise winding for front faces.
			for (int i = 0; i < n; i++)
				normal += (vertices[(i + 1) % n] - center).Cross(vertices[i] - center);

			var normalDir = normal.Normalized();
			const float faceScale = 0.965f;

			for (int i = 0; i < n; i++)
			{
				positions.Add(center);
				positions.Add(center.Lerp(vertices[i], faceScale));
				positions.Add(center.Lerp(vertices[(i + 1) % n], faceScale));
				normals.Add(normalDir);
				normals.Add(normalDir);
				normals.Add(normalDir);
			}

			var arrays = new Godot.Collections.Array();
			arrays.Resize((int)Mesh.ArrayType.Max);
			arrays[(int)Mesh.ArrayType.Vertex] = positions.ToArray();
			arrays[(int)Mesh.ArrayType.Normal] = normals.ToArray();

			var mesh = new ArrayMesh();
			mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
			mesh.SurfaceSetMaterial(0, _material);

			GetNode<MeshInstance3D>("MeshInstance3D").Mesh = mesh;
			if (InputRayPickable)
				BuildCollision(normalDir);
		}

		private void BuildCollision(Vector3 normal)
		{
			var vertices = Data.Vertices;
			var collisionPoints = new Vector3[vertices.Count * 2];
			for (int i = 0; i < vertices.Count; i++)
			{
				collisionPoints[i * 2] = vertices[i];
				collisionPoints[i * 2 + 1] = vertices[i] - normal * 0.1f;
			}

			AddChild(new CollisionShape3D
			{
				Shape = new ConvexPolygonShape3D { Points = collisionPoints }
			});
		}
	}
}
