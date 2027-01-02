using System.Collections.Generic;
using System.Linq;
using Godot;
using Worldbreaker.Systems;
using TileView = Worldbreaker.UI.Tile;

namespace Worldbreaker;

internal sealed class LandingPreview
{
	private static readonly Color Gold = new("ffd171");
	private readonly Node3D _root = new() { Name = "LandingPreview" };
	private readonly Node3D _formation = new() { Name = "Formation", Visible = false };
	private readonly Node3D _infantry = new() { Name = "Infantry" };
	private readonly Node3D _gun = new() { Name = "FieldGun" };
	private readonly Node3D _tank = new() { Name = "Harrow" };
	private readonly Node3D[] _soldiers;
	private readonly Node3D _beacon;
	private readonly ImmediateMesh _hover;
	private readonly ImmediateMesh _selection;
	private Tile _hovered;
	private readonly List<TileView> _previewTiles = new();
	public Tile Selected { get; private set; }

	public LandingPreview(BattleScene scene, IEnumerable<TileView> sites)
	{
		scene.AddChild(_root);
		var perimeter = AddOverlay("Perimeter", translucent: true);
		UI.MovementBoundary.DrawLandingArea(perimeter, sites.Select(site => site.Data));
		_hover = AddOverlay("Hover");
		_selection = AddOverlay("Selection");

		_root.AddChild(_formation);
		_formation.AddChild(_infantry);
		_formation.AddChild(_gun);
		_formation.AddChild(_tank);
		_soldiers = UnitPresenter.PopulateSquad(_infantry, scene.InfantryScene, isFriendly: true);
		_gun.AddChild(scene.FieldGunScene.Instantiate<Node3D>());
		_tank.AddChild(scene.MediumTankScene.Instantiate<Node3D>());
		foreach (var mesh in _formation.FindChildren("*", "MeshInstance3D", owned: false).Cast<MeshInstance3D>())
		{
			mesh.Transparency = 0.45f;
			mesh.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
		}

		_beacon = TileView.CreateBeacon(new StandardMaterial3D
		{
			AlbedoColor = Gold,
			ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
		});
		_beacon.Name = "Beacon";
		_formation.AddChild(_beacon);
	}

	private ImmediateMesh AddOverlay(string name, bool translucent = false)
	{
		var mesh = new ImmediateMesh();
		_root.AddChild(new MeshInstance3D
		{
			Name = name,
			Mesh = mesh,
			MaterialOverride = new StandardMaterial3D
			{
				ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
				CullMode = BaseMaterial3D.CullModeEnum.Disabled,
				VertexColorUseAsAlbedo = true,
				Transparency = translucent ? BaseMaterial3D.TransparencyEnum.Alpha : BaseMaterial3D.TransparencyEnum.Disabled
			},
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		});
		return mesh;
	}

	public void Hover(Tile tile)
	{
		if (tile == Selected)
			tile = null;
		if (tile == _hovered)
			return;

		_hovered = tile;
		_hover.ClearSurfaces();
		if (tile is not null)
			UI.MovementBoundary.DrawTileOutline(_hover, tile, Colors.White);
	}

	public void Select(Tile site, IEnumerable<TileView> formation)
	{
		ClearFormation();
		_previewTiles.AddRange(formation);
		Selected = _previewTiles.Count > 0 ? site : null;
		Hover(null);
		_selection.ClearSurfaces();
		_formation.Visible = Selected is not null;
		if (Selected is null)
			return;

		// Clear central trees just as the real formation will.
		foreach (var tile in _previewTiles)
			tile.SetOccupied(true);
		UI.MovementBoundary.DrawTileOutline(_selection, site, Gold);
		_beacon.Transform = TileView.BeaconTransform(site);
		UnitPresenter.PlaceStartingModel(_infantry, _soldiers, _previewTiles[0].Data);
		UnitPresenter.PlaceStartingModel(_gun, [], _previewTiles[1].Data);
		UnitPresenter.PlaceStartingModel(_tank, [], _previewTiles[2].Data);
	}

	private void ClearFormation()
	{
		foreach (var tile in _previewTiles)
			tile.SetOccupied(false);
		_previewTiles.Clear();
	}

	public void Remove()
	{
		ClearFormation();
		_root.Hide();
		_root.QueueFree();
	}
}
