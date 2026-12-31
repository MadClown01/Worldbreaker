using System;
using System.Linq;
using Godot;
using Worldbreaker.Systems;
using TileModel = Worldbreaker.Systems.Tile;

namespace Worldbreaker.UI;

public partial class TerrainGallery : Node3D
{
	private const int Columns = 3;
	private const float ColumnWidth = 6.4f;
	private const float RowHeight = 3.8f;
	private Camera3D _camera;
	private float _height;
	private float _zoom = 1f;

	public override void _Ready()
	{
		_camera = GetNode<Camera3D>("Camera3D");
		BuildSamples();
		GetViewport().SizeChanged += FitCamera;
		FitCamera();
	}

	internal void BuildSamples()
	{
		var sunlight = -GetNode<DirectionalLight3D>("DirectionalLight3D").Basis.Z;
		var prefab = GD.Load<PackedScene>("res://prefabs/tile.tscn");
		var tiles = Hexasphere.Create(3, 6f);
		var hexagon = tiles.First(tile => !tile.IsPentagon);
		var pentagon = tiles.First(tile => tile.IsPentagon);
		var terrains = Enum.GetValues<TerrainType>();
		_height = Mathf.CeilToInt((terrains.Length + 1f) / Columns) * RowHeight;
		int index = 0;
		foreach (var terrain in terrains)
		{
			AddPair(terrain, terrain == TerrainType.Grass ? "Grassland" : terrain.ToString());
			if (terrain == TerrainType.Grass)
				AddPair(terrain, "Pine forest", true);
		}

		void AddPair(TerrainType terrain, string label, bool forest = false)
		{
			float x = (index % Columns - (Columns - 1) / 2f) * ColumnWidth;
			float y = _height / 2 - (index / Columns + 0.5f) * RowHeight + 0.28f;
			index++;
			AddChild(new Label3D
			{
				Text = label,
				Position = new Vector3(x, y - 1.66f, 0),
				FontSize = 64,
				PixelSize = 0.005f,
				OutlineSize = 0
			});
			AddSample(hexagon, x - 1.44f);
			if (terrain != TerrainType.City)
				AddSample(pentagon, x + 1.44f);

			void AddSample(TileModel source, float offset)
			{
				var view = prefab.Instantiate<Tile>();
				var rotation = new Basis(new Quaternion(source.SurfaceNormal, Vector3.Back));
				view.Transform = new Transform3D(rotation, new Vector3(offset, y, 0) - rotation * source.Center);
				AddChild(view);
				view.Setup(new TileModel
				{
					Id = source.Id,
					Center = source.Center,
					SurfaceNormal = source.SurfaceNormal,
					Vertices = source.Vertices,
					IsPentagon = source.IsPentagon,
					Terrain = terrain,
					HasPineForest = forest
				}, rotation.Inverse() * sunlight);
			}
		}
	}

	private void FitCamera()
	{
		var size = GetViewport().GetVisibleRect().Size;
		_camera.Size = Mathf.Max(_height, Columns * ColumnWidth * size.Y / size.X) / _zoom;
	}

	public override void _UnhandledInput(InputEvent input)
	{
		if (input is InputEventMouseButton { Pressed: true } button)
		{
			_zoom = button.ButtonIndex switch
			{
				MouseButton.WheelUp => Mathf.Min(5f, _zoom * 1.2f),
				MouseButton.WheelDown => Mathf.Max(1f, _zoom / 1.2f),
				_ => _zoom
			};
			FitCamera();
		}
		if (input is InputEventMouseMotion motion && motion.ButtonMask.HasFlag(MouseButtonMask.Left))
		{
			float scale = _camera.Size / GetViewport().GetVisibleRect().Size.Y;
			_camera.Position += new Vector3(-motion.Relative.X, motion.Relative.Y, 0) * scale;
		}
	}
}
