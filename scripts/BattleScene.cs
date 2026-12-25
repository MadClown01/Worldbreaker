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
	private Label _turnLabel;
	private Button _endTurnButton;
	private AudioStreamPlayer _shotAudio;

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

		_turnLabel = GetNode<Label>("BattleHud/TurnLabel");
		_endTurnButton = GetNode<Button>("BattleHud/EndTurnButton");
		_shotAudio = GetNode<AudioStreamPlayer>("ShotAudio");
		_endTurnButton.Pressed += OnEndTurnPressed;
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
		if (!_firefight.ClickTile(tileId))
			return;

		if (tileId == _firefight.Enemy.Tile.Id)
			ShowShot(_firefight.Friendly, _firefight.Enemy);
		Refresh();
	}

	private void OnEndTurnPressed()
	{
		if (!_firefight.TryEndPlayerTurn())
			return;

		Refresh();
		var turn = CreateTween();
		turn.TweenInterval(0.65);
		turn.TweenCallback(Callable.From(() =>
		{
			var hit = _firefight.ResolveEnemyAttack();
			if (hit)
				ShowShot(_firefight.Enemy, _firefight.Friendly);
			Refresh(friendlyHit: hit);
		}));
		turn.TweenInterval(0.85);
		turn.TweenCallback(Callable.From(() =>
		{
			_firefight.FinishEnemyTurn();
			Refresh();
		}));
	}

	private void ShowShot(Firefight.Infantry attacker, Firefight.Infantry defender)
	{
		_shotAudio.Play();

		var start = attacker.Tile.Center + Vector3.Up * 0.25f;
		var end = defender.Tile.Center + Vector3.Up * 0.25f;
		var tracer = new MeshInstance3D
		{
			Position = (start + end) / 2f,
			Mesh = new BoxMesh { Size = new Vector3(0.045f, 0.045f, start.DistanceTo(end)) },
			MaterialOverride = new StandardMaterial3D
			{
				ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
				AlbedoColor = new Color(1f, 0.75f, 0.34f)
			},
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		};
		AddChild(tracer);
		tracer.LookAt(ToGlobal(end));

		var flash = CreateTween();
		flash.TweenInterval(0.18);
		flash.TweenCallback(Callable.From(tracer.QueueFree));
	}

	private void Refresh(bool friendlyHit = false)
	{
		var selected = _firefight.FriendlySelected;
		var target = _firefight.EnemyIsTargetable;
		var friendlyStatus = $"Friendly infantry\n{_firefight.Friendly.Hp} HP";
		if (friendlyHit)
			friendlyStatus += " · Hit";
		else if (selected)
			friendlyStatus += " · Selected";
		else if (_firefight.PlayerHasFired && _firefight.CanEndTurn)
			friendlyStatus += " · Shot used";

		var enemyStatus = $"Enemy infantry\n{_firefight.Enemy.Hp} HP";
		if (target)
			enemyStatus += " · Click to fire";
		else if (_firefight.PlayerHasFired && !_firefight.IsEnemyTurn)
			enemyStatus += " · Hit";

		_friendly.Refresh(_firefight.Friendly.IsAlive, friendlyStatus, selected: selected);
		_enemy.Refresh(_firefight.Enemy.IsAlive, enemyStatus, target: target);
		_endTurnButton.Disabled = !_firefight.CanEndTurn;
		_turnLabel.Text = _firefight.IsEnemyTurn ? "Enemy Turn"
			: !_firefight.Friendly.IsAlive ? "Defeat"
			: !_firefight.Enemy.IsAlive ? "Victory"
			: "Your Turn";
	}
}
