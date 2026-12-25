using System;
using Godot;
using TileModel = Worldbreaker.Systems.Tile;
using TileView = Worldbreaker.UI.Tile;

namespace Worldbreaker;

internal sealed class TilePresenter
{
	private readonly TileView _view;
	private readonly Label3D _label;
	private readonly Color _baseColor;
	private MeshInstance3D _marker;

	public TilePresenter(TileView view, TileModel model, Color baseColor, bool isFriendly, Action<int> onTileClicked)
	{
		_view = view;
		_view.Setup(model, baseColor, pickable: true);
		_view.Clicked += () => onTileClicked(model.Id);
		_baseColor = baseColor;

		var markerColor = isFriendly ? new Color(0.35f, 0.75f, 1f) : new Color(1f, 0.34f, 0.24f);
		_marker = new MeshInstance3D
		{
			Position = model.Center + Vector3.Up * 0.16f,
			Mesh = new CylinderMesh { TopRadius = 0.2f, BottomRadius = 0.31f, Height = 0.32f },
			MaterialOverride = new StandardMaterial3D { AlbedoColor = markerColor }
		};
		_view.AddChild(_marker);

		_label = new Label3D
		{
			Position = model.Center + Vector3.Up * 0.76f,
			Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
			FontSize = 48,
			PixelSize = 0.0045f
		};
		_view.AddChild(_label);
	}

	public void Refresh(bool isAlive, string label, bool selected = false, bool target = false)
	{
		if (!isAlive)
		{
			RemoveUnit();
			return;
		}

		_label.Text = label;
		_view.SetColor(selected ? new Color(0.20f, 0.52f, 0.75f)
			: target ? new Color(0.85f, 0.45f, 0.18f)
			: _baseColor);
	}

	private void RemoveUnit()
	{
		if (_marker is null)
			return;

		_marker.QueueFree();
		_marker = null;
		_label.QueueFree();
		_view.InputRayPickable = false;
		_view.SetColor(_baseColor);
	}
}
