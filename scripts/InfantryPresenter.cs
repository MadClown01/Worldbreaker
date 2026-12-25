using Godot;
using TileView = Worldbreaker.UI.Tile;

namespace Worldbreaker;

internal sealed class InfantryPresenter
{
	private readonly Label3D _label;
	private MeshInstance3D _marker;
	private TileView _tile;

	public InfantryPresenter(TileView tile, bool isFriendly)
	{
		_tile = tile;
		var markerColor = isFriendly ? new Color(0.35f, 0.75f, 1f) : new Color(1f, 0.34f, 0.24f);
		_marker = new MeshInstance3D
		{
			Position = tile.Data.Center + Vector3.Up * 0.16f,
			Mesh = new CylinderMesh { TopRadius = 0.2f, BottomRadius = 0.31f, Height = 0.32f },
			MaterialOverride = new StandardMaterial3D { AlbedoColor = markerColor }
		};
		tile.AddChild(_marker);

		_label = new Label3D
		{
			Position = tile.Data.Center + Vector3.Up * 0.76f,
			Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
			FontSize = 48,
			PixelSize = 0.0045f
		};
		tile.AddChild(_label);
	}

	public void Refresh(TileView tile, bool isAlive, string label)
	{
		if (!isAlive)
		{
			RemoveUnit();
			return;
		}

		if (_tile != tile)
		{
			_marker.Reparent(tile, keepGlobalTransform: false);
			_label.Reparent(tile, keepGlobalTransform: false);
			_marker.Position = tile.Data.Center + Vector3.Up * 0.16f;
			_label.Position = tile.Data.Center + Vector3.Up * 0.76f;
			_tile = tile;
		}

		_label.Text = label;
	}

	private void RemoveUnit()
	{
		if (_marker is null)
			return;

		_marker.QueueFree();
		_marker = null;
		_label.QueueFree();
	}
}
