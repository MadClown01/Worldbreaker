using System.Collections.Generic;
using System.Linq;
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
	private readonly Dictionary<int, TileView> _tileViews = new();

	private Firefight _firefight;
	private InfantryPresenter _friendly;
	private InfantryPresenter _enemy;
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
		_firefight = new Firefight(friendlyTile, enemyTile, tiles.Values.ToDictionary(tile => tile.Id));

		foreach (var tile in tiles.Values)
		{
			var view = tile == friendlyTile ? GetNode<TileView>("Area3D")
				: AddTileView(tile == enemyTile ? "EnemyTile" : $"Tile_{tile.Id}");
			view.Setup(tile, GetTileColor(tile.Id));
			view.Clicked += () => OnTileClicked(tile.Id);
			_tileViews.Add(tile.Id, view);
		}
		_friendly = new InfantryPresenter(_tileViews[friendlyTile.Id], _firefight.Friendly.IsFriendly);
		_enemy = new InfantryPresenter(_tileViews[enemyTile.Id], _firefight.Enemy.IsFriendly);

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
		var friendlyStatus = $"Friendly infantry\n{_firefight.Friendly.Hp} HP";
		if (friendlyHit)
			friendlyStatus += " · Hit";
		else if (_firefight.CanEndTurn)
		{
			friendlyStatus += $" · {_firefight.ActionsRemaining} AP";
			if (_firefight.PlayerHasFired)
				friendlyStatus += "\nShot used";
		}

		var enemyStatus = $"Enemy infantry\n{_firefight.Enemy.Hp} HP";
		if (_firefight.EnemyIsTargetable)
			enemyStatus += " · Click to fire";
		else if (_firefight.PlayerHasFired && !_firefight.IsEnemyTurn)
			enemyStatus += " · Hit";

		_friendly.Refresh(_tileViews[_firefight.Friendly.Tile.Id], _firefight.Friendly.IsAlive, friendlyStatus);
		_enemy.Refresh(_tileViews[_firefight.Enemy.Tile.Id], _firefight.Enemy.IsAlive, enemyStatus);
		RefreshTiles();
		_endTurnButton.Disabled = !_firefight.CanEndTurn;
		_turnLabel.Text = _firefight.IsEnemyTurn ? "Enemy Turn"
			: !_firefight.Friendly.IsAlive ? "Defeat"
			: !_firefight.Enemy.IsAlive ? "Victory"
			: "Your Turn";
	}

	private void RefreshTiles()
	{
		var reachable = _firefight.GetReachableTiles();
		foreach (var (id, view) in _tileViews)
		{
			bool friendly = id == _firefight.Friendly.Tile.Id && _firefight.CanSelectFriendly;
			bool target = id == _firefight.Enemy.Tile.Id && _firefight.EnemyIsTargetable;
			int moveCost = reachable.GetValueOrDefault(id);
			view.InputRayPickable = friendly || target || moveCost > 0;
			view.SetColor((friendly && _firefight.FriendlySelected, target, moveCost) switch
			{
				(true, _, _) => new Color(0.20f, 0.52f, 0.75f),
				(_, true, _) => new Color(0.85f, 0.45f, 0.18f),
				(_, _, 1) => new Color(0.25f, 0.57f, 0.42f),
				(_, _, 2) => new Color(0.22f, 0.43f, 0.34f),
				_ => GetTileColor(id)
			});
		}
	}
}
