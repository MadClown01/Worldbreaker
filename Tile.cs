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
		private ShaderMaterial _pasture;
		private MeshInstance3D _forestCenter;
		private int _forestShadowCount;
		private StandardMaterial3D _needles;
		private MeshInstance3D _cityCenter;
		private MeshInstance3D _cityPaving;
		private StandardMaterial3D _cityOutline;

		public void Setup(TileModel data, Vector3 sunlight = default)
		{
			Data = data;
			float variation = (data.Id * 7 % 13) / 12f;
			BaseColor = data.Terrain switch
			{
				TerrainType.City => new Color("766e63"),
				TerrainType.Ice => Colors.White,
				TerrainType.Ocean => new Color(0.065f, 0.24f, 0.41f).Lerp(new Color(0.10f, 0.35f, 0.50f), variation),
				TerrainType.Mountain => new Color("47433e"),
				TerrainType.Tundra => new Color("78806a").Lerp(new Color("989783"), variation),
				TerrainType.Savannah => new Color("ae883e").Lerp(new Color("cda456"), variation),
				TerrainType.Desert => new Color("dc984f").Lerp(new Color("eab566"), variation),
				_ => new Color("60672a").Lerp(new Color("817c34"), variation)
			};
			BuildMesh();
			BuildCollision(data.SurfaceNormal);

			if (data.HasPineForest)
			{
				var forest = PineForestMesh.Build(data, FaceScale, sunlight);
				_pasture.SetShaderParameter("shadow_axis", forest.Axis);
				_pasture.SetShaderParameter("shadows", forest.Shadows);
				_forestShadowCount = forest.Shadows.Length;
				_pasture.SetShaderParameter("shadow_count", _forestShadowCount);
				_needles = new StandardMaterial3D
				{
					VertexColorUseAsAlbedo = true,
					SpecularMode = BaseMaterial3D.SpecularModeEnum.Disabled,
					Roughness = 1f
				};
				AddChild(new MeshInstance3D
				{
					Name = "Pines",
					Mesh = forest.Edge,
					MaterialOverride = _needles
				});
				_forestCenter = new MeshInstance3D
				{
					Name = "PineCenter",
					Mesh = forest.Centre,
					MaterialOverride = _needles
				};
				AddChild(_forestCenter);
			}
			else if (_pasture != null)
			{
				var grass = GrassMesh.Build(Data, FaceScale, out var shadows);
				_pasture.SetShaderParameter("shadows", shadows);
				_pasture.SetShaderParameter("shadow_count", shadows.Length);
				AddChild(new MeshInstance3D
				{
					Name = "Grass",
					Mesh = grass,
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
			if (_forestCenter != null)
			{
				_forestCenter.Visible = !occupied;
				int count = occupied ? Data.Vertices.Count * PineForestMesh.EdgeTreesPerSide : _forestShadowCount;
				_pasture.SetShaderParameter("shadow_count", count);
			}
			if (_cityCenter != null)
				_cityCenter.Visible = !occupied;
		}

		public void SetColor(Color color)
		{
			if (_pasture != null)
			{
				_pasture.SetShaderParameter("tint", color);
				_pasture.SetShaderParameter("highlighted", color != BaseColor);
				if (_needles != null)
					_needles.AlbedoColor = color == BaseColor ? Colors.White : color.Lightened(0.35f);
				return;
			}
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
			if (Data.Terrain is TerrainType.Grass or TerrainType.Tundra or TerrainType.Savannah or TerrainType.Desert)
			{
				_pasture = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/pasture.gdshader") };
				_pasture.SetShaderParameter("tundra", Data.Terrain == TerrainType.Tundra);
				_pasture.SetShaderParameter("desert", Data.Terrain == TerrainType.Desert);
				SetColor(BaseColor);
				mesh.SurfaceSetMaterial(0, _pasture);
			}
			else
			{
				_material = new StandardMaterial3D
				{
					AlbedoColor = BaseColor,
					Roughness = Data.Terrain == TerrainType.Ocean ? 0.23f : 0.9f
				};
				mesh.SurfaceSetMaterial(0, ice ? GD.Load<StandardMaterial3D>("res://resources/ice.tres") : _material);
			}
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
