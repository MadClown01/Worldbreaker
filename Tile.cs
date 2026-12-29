using Godot;
using Worldbreaker.Systems;
using TileModel = Worldbreaker.Systems.Tile;

namespace Worldbreaker.UI
{
	public partial class Tile : Area3D
	{
		public const uint SurfacePickingLayer = 1;
		public const uint EntityPickingLayer = 2;

		public TileModel Data { get; private set; }
		public Color BaseColor { get; private set; }

		internal const float FaceScale = 0.965f;
		private StandardMaterial3D _material;
		private MeshInstance3D _cityCenter;
		private MeshInstance3D _cityPaving;
		private StandardMaterial3D _cityOutline;

		public void Setup(TileModel data)
		{
			Data = data;
			float variation = (data.Id * 7 % 13) / 12f;
			BaseColor = data.Terrain switch
			{
				TerrainType.City => new Color("766e63"),
				TerrainType.Ice => Colors.White,
				TerrainType.Ocean => new Color(0.065f, 0.24f, 0.41f).Lerp(new Color(0.10f, 0.35f, 0.50f), variation),
				TerrainType.Mountain => new Color("47433e"),
				_ => new Color(0.22f, 0.36f, 0.12f).Lerp(new Color(0.31f, 0.46f, 0.18f), variation)
			};
			_material = new StandardMaterial3D
			{
				AlbedoColor = BaseColor,
				Roughness = data.Terrain == TerrainType.Ocean ? 0.23f : 0.9f
			};
			BuildMesh();
			BuildCollision(data.SurfaceNormal);

			if (data.Terrain == TerrainType.Grass)
			{
				AddChild(new MeshInstance3D
				{
					Name = "Grass",
					Mesh = GrassMesh.Build(Data, FaceScale),
					MaterialOverride = new StandardMaterial3D
					{
						VertexColorUseAsAlbedo = true,
						CullMode = BaseMaterial3D.CullModeEnum.Disabled,
						Roughness = 0.92f
					},
					CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
				});
			}
			else if (data.Terrain == TerrainType.City)
			{
				(_cityCenter, _cityPaving) = CityMesh.AddDistricts(this);
				_cityOutline = new StandardMaterial3D
				{
					ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
					CullMode = BaseMaterial3D.CullModeEnum.Disabled
				};
				AddChild(new MeshInstance3D
				{
					Name = "CityOutline",
					Mesh = CityMesh.BuildOutline(data, FaceScale),
					MaterialOverride = _cityOutline,
					CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
				});
			}
			else if (data.Terrain == TerrainType.Mountain)
			{
				AddChild(new MeshInstance3D
				{
					Name = "Mountain",
					Mesh = MountainMesh.Build(Data, FaceScale),
					MaterialOverride = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/mountain.gdshader") }
				});
			}
		}

		public void SetCityControl(bool friendly)
		{
			_cityOutline.AlbedoColor = friendly ? new Color("559eff") : new Color("ff6545");
		}

		public void SetOccupied(bool occupied)
		{
			if (_cityCenter != null)
				_cityCenter.Visible = !occupied;
		}

		public void SetColor(Color color)
		{
			_material.AlbedoColor = color;
			if (Data.Terrain == TerrainType.Ice)
				GetNode<MeshInstance3D>("MeshInstance3D").MaterialOverride = color == BaseColor ? null : _material;
			// The textured plaza covers the tile's movement and targeting highlights.
			if (_cityPaving != null)
				_cityPaving.MaterialOverride = color == BaseColor ? null : _material;
		}

		private void BuildMesh()
		{
			bool ice = Data.Terrain == TerrainType.Ice;
			var mesh = ice ? IceMesh.Build(Data, FaceScale) : BuildFlatFace();
			mesh.SurfaceSetMaterial(0, ice ? GD.Load<StandardMaterial3D>("res://resources/ice.tres") : _material);
			GetNode<MeshInstance3D>("MeshInstance3D").Mesh = mesh;
		}

		private ArrayMesh BuildFlatFace()
		{
			var vertices = Data.Vertices;
			var center = Data.Center;
			int n = vertices.Count;

			var positions = new System.Collections.Generic.List<Vector3>();
			var normals = new System.Collections.Generic.List<Vector3>();
			var normalDir = Data.SurfaceNormal;

			for (int i = 0; i < n; i++)
			{
				positions.Add(center);
				positions.Add(center.Lerp(vertices[i], FaceScale));
				positions.Add(center.Lerp(vertices[(i + 1) % n], FaceScale));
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
			return mesh;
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
