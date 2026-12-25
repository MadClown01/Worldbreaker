using System.Collections.Generic;
using Godot;
using RedBlobHexagons;
using Worldbreaker.Systems;
using TileView = Worldbreaker.UI.Tile;

namespace Worldbreaker;

public partial class BattleScene : Node3D
{
	[Export] public PackedScene TileScene { get; set; }

	private const int Columns = 6;
	private const int Rows = 5;
	private static readonly float[] TileShades = [0.31f, 0.39f, 0.35f, 0.44f, 0.37f];

	private Firefight _firefight;
	private TilePresenter _friendly;
	private TilePresenter _enemy;

	public override void _Ready()
	{
		var friendlyHex = new Hex(0, 0);
		var enemyHex = friendlyHex.Neighbor(0);
		var unitLayout = new Layout(Layout.pointy, new Point(1, 1), new Point(0, 0));
		var enemyOffset = unitLayout.HexToPixel(enemyHex);
		var layout = new Layout(Layout.pointy, new Point(1, 1),
			new Point(-enemyOffset.x / 2, -enemyOffset.y / 2));

		var tiles = CreateBoard(layout);
		var friendlyTile = tiles[friendlyHex];
		var enemyTile = tiles[enemyHex];
		_firefight = new Firefight(friendlyTile, enemyTile);
		_friendly = Bind(GetNode<TileView>("Area3D"), _firefight.Friendly);
		_enemy = Bind(AddTileView("EnemyTile"), _firefight.Enemy);

		foreach (var tile in tiles.Values)
		{
			if (tile == friendlyTile || tile == enemyTile)
				continue;

			AddTileView($"Tile_{tile.Id}").Setup(tile, GetTileColor(tile.Id), pickable: false);
		}
		Refresh();
	}

	private static Dictionary<Hex, Tile> CreateBoard(Layout layout)
	{
		var tiles = new Dictionary<Hex, Tile>();
		for (int row = 0; row < Rows; row++)
		{
			for (int column = 0; column < Columns; column++)
			{
				var offset = new OffsetCoord(column - (Columns - 1) / 2, row - Rows / 2);
				var hex = OffsetCoord.RoffsetToCube(OffsetCoord.ODD, offset);
				var tile = new Tile
				{
					Id = row * Columns + column,
					Center = ToBoardPosition(layout.HexToPixel(hex))
				};
				foreach (var corner in layout.PolygonCorners(hex))
					tile.Vertices.Add(ToBoardPosition(corner));

				// The layout returns corners counterclockwise when viewed from above in Godot.
				tile.Vertices.Reverse();
				tiles.Add(hex, tile);
			}
		}

		foreach (var (hex, tile) in tiles)
		{
			foreach (var direction in Hex.directions)
			{
				if (tiles.TryGetValue(hex.Add(direction), out var neighbor))
					tile.NeighborIds.Add(neighbor.Id);
			}
		}

		return tiles;
	}

	private static Vector3 ToBoardPosition(Point point) => new((float)point.x, 0, (float)point.y);

	private static Color GetTileColor(int tileId)
	{
		var shade = TileShades[tileId % TileShades.Length];
		return new Color(shade, shade, shade);
	}

	private TileView AddTileView(string name)
	{
		var view = TileScene.Instantiate<TileView>();
		view.Name = name;
		AddChild(view);
		return view;
	}

	private TilePresenter Bind(TileView view, Firefight.Infantry infantry) =>
		new(view, infantry.Tile, GetTileColor(infantry.Tile.Id), infantry.IsFriendly, OnTileClicked);

	private void OnTileClicked(int tileId)
	{
		if (_firefight.ClickTile(tileId))
			Refresh();
	}

	private void Refresh()
	{
		var selected = _firefight.FriendlySelected;
		var target = _firefight.EnemyIsTargetable;
		var enemyStatus = $"Enemy infantry\n{_firefight.Enemy.Hp} HP";
		if (target)
			enemyStatus += " · Click to fire";
		if (_firefight.Finished)
			enemyStatus += " · Hit";

		_friendly.Refresh(selected ? "Friendly infantry\nSelected" : "Friendly infantry", selected: selected);
		_enemy.Refresh(enemyStatus, target: target);
	}
}
