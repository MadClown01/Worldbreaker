using System.Collections.Generic;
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

		internal const float FaceScale = 0.987f;
		private StandardMaterial3D _material;
		private ShaderMaterial _pasture;
		private MeshInstance3D _forestCenter;
		private int _forestShadowCount;
		private StandardMaterial3D _needles;
		private MeshInstance3D _cityCenter;
		private MeshInstance3D _cityPaving;
		private StandardMaterial3D _siteOutline;

		public void Setup(TileModel data, Vector3 sunlight = default) => Setup(data, sunlight, null);

		internal void Setup(TileModel data, Vector3 sunlight, IReadOnlyDictionary<Vector3, BiomeSurface> corners)
		{
			Data = data;
			float variation = (data.Id * 7 % 13) / 12f;
			BaseColor = data.Terrain switch
			{
				TerrainType.City => new Color("766e63"),
				TerrainType.Ice => Colors.White,
				TerrainType.Ocean => new Color(0.065f, 0.24f, 0.41f).Lerp(new Color(0.10f, 0.35f, 0.50f), variation),
				TerrainType.Mountain => new Color("47433e"),
				_ => BiomeSurface.For(data.Terrain).Ground.LinearToSrgb()
			};
			BuildMesh(corners);
			BuildCollision(data.SurfaceNormal);

			if (data.HasPineForest)
			{
				var forest = PineForestMesh.Build(data, FaceScale, sunlight);
				_pasture.SetShaderParameter("shadow_axis", forest.Axis);
				_pasture.SetShaderParameter("shadow_across", data.SurfaceNormal.Cross(forest.Axis));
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
				AddOutline("CityOutline");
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

		public static Color ControlColor(bool friendly) => friendly ? new Color("559eff") : new Color("ff6545");

		private void AddOutline(string name)
		{
			_siteOutline = new StandardMaterial3D
			{
				ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
				CullMode = BaseMaterial3D.CullModeEnum.Disabled
			};
			AddChild(new MeshInstance3D
			{
				Name = name,
				Mesh = CityMesh.BuildOutline(Data, FaceScale),
				MaterialOverride = _siteOutline,
				CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
			});
		}

		public void MarkLandingZone()
		{
			AddOutline("LandingOutline");
			var beacon = CreateBeacon(_siteOutline);
			beacon.Transform = BeaconTransform(Data);
			AddChild(beacon);
		}

		internal static Transform3D BeaconTransform(TileModel tile)
		{
			var up = tile.SurfaceNormal;
			var axis = (tile.Vertices[0] - tile.Center).Slide(up).Normalized();
			return new Transform3D(new Basis(axis, up, axis.Cross(up)), tile.Center.Lerp(tile.Vertices[0], 0.72f));
		}

		internal static Node3D CreateBeacon(Material light)
		{
			var beacon = new Node3D { Name = "LandingZone" };
			beacon.AddChild(new MeshInstance3D
			{
				Mesh = new CylinderMesh { TopRadius = 0.045f, BottomRadius = 0.095f, Height = 0.48f },
				Position = Vector3.Up * 0.24f,
				MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("243449") }
			});
			beacon.AddChild(new MeshInstance3D
			{
				Mesh = new CylinderMesh { TopRadius = 0.085f, BottomRadius = 0.085f, Height = 0.16f },
				Position = Vector3.Up * 0.53f,
				MaterialOverride = light
			});
			return beacon;
		}

		public void SetSiteControl(bool friendly)
		{
			_siteOutline.AlbedoColor = ControlColor(friendly);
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

		private void BuildMesh(IReadOnlyDictionary<Vector3, BiomeSurface> corners)
		{
			bool ice = Data.Terrain == TerrainType.Ice;
			var mesh = ice ? IceMesh.Build(Data, FaceScale, corners) : BuildFlatFace(corners);
			if (Data.Terrain is TerrainType.Grass or TerrainType.Tundra or TerrainType.Savannah or TerrainType.Desert)
			{
				_pasture = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/pasture.gdshader") };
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

		private ArrayMesh BuildFlatFace(IReadOnlyDictionary<Vector3, BiomeSurface> corners)
		{
			var vertices = Data.Vertices;
			var center = Data.Center;
			int n = vertices.Count;

			var surface = BiomeSurface.For(Data.Terrain);
			using var builder = new SurfaceTool();
			builder.Begin(Mesh.PrimitiveType.Triangles);
			AddPoint(center, surface);
			for (int i = 0; i < n; i++)
			{
				var point = vertices[i];
				var edge = surface != default && corners != null ? corners[point] : surface;
				AddPoint(center.Lerp(point, FaceScale), edge);
				builder.AddIndex(0);
				builder.AddIndex(i + 1);
				builder.AddIndex((i + 1) % n + 1);
			}
			return builder.Commit();

			void AddPoint(Vector3 position, BiomeSurface sample)
			{
				builder.SetNormal(sample.Normal == Vector3.Zero ? Data.SurfaceNormal : sample.Normal.Normalized());
				if (sample != default)
				{
					builder.SetColor(sample.Ground);
					builder.SetUV(sample.Cover);
				}
				builder.AddVertex(position);
			}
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
