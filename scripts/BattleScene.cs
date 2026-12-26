using System.Collections.Generic;
using System.Linq;
using Godot;
using Worldbreaker.Systems;
using TileView = Worldbreaker.UI.Tile;

namespace Worldbreaker;

public partial class BattleScene : Node3D
{
	[Export] public PackedScene TileScene { get; set; }
	[Export] public PackedScene SpaceshipScene { get; set; }
	[Export] public Material OrbitalTrailMaterial { get; set; }
	[Export] public Material OrbitalShellGlow { get; set; }

	private const int PlanetFrequency = 3;
	private const float PlanetRadius = 6f;
	private const int OrbitingShipCount = 6;
	private const float ShipOrbitRadius = PlanetRadius + 3.4f;
	private const float ShipOrbitSpeed = 0.08f;
	private const float ShipFadeDuration = 0.35f;
	private static readonly Basis ShipOrbitPlane = new(Vector3.Right, Mathf.DegToRad(22f));
	private const float OrbitalTrailLength = PlanetRadius * 6f;
	private const float OrbitalShellRadius = 0.055f;
	// Match the approach whistle before the impact in orbital-bombardment.ogg.
	private const double BombardmentFlightTime = 0.34;
	private readonly Dictionary<int, TileView> _tileViews = new();
	private readonly Queue<PhysicsRayQueryParameters3D> _clickRays = new();

	private BattleCamera _camera;
	private Node3D _orbitingShips;
	private MeshInstance3D[] _shipMeshes;
	private (OmniLight3D Light, Color FullColor)[] _shipLights;
	private float _shipOrbitAngle;
	private float _shipFadeProgress;
	private Firefight _firefight;
	private InfantryPresenter _friendly;
	private InfantryPresenter _enemy;
	private Label _turnLabel;
	private Button _endTurnButton;
	private Button _bombardmentButton;
	private Label _bombardmentStatus;
	private bool _targetingBombardment;
	private bool _bombardmentIncoming;
	private AudioStreamPlayer _shotAudio;
	private AudioStreamPlayer _bombardmentAudio;

	public override void _Ready()
	{
		var tiles = Hexasphere.Create(PlanetFrequency, PlanetRadius);
		var pentagon = tiles.First(tile => tile.IsPentagon);
		var friendlyTile = tiles[pentagon.NeighborIds[0]];
		var enemyTile = tiles[pentagon.NeighborIds.First(id => friendlyTile.NeighborIds.Contains(id))];
		var startingView = (pentagon.SurfaceNormal + friendlyTile.SurfaceNormal + enemyTile.SurfaceNormal).Normalized();
		PlanetTerrain.Assign(tiles, startingView, pentagon, friendlyTile, enemyTile);
		_firefight = new Firefight(friendlyTile, enemyTile, tiles.ToDictionary(tile => tile.Id));
		_camera = GetNode<BattleCamera>("Camera3D");
		_camera.FocusOn(GlobalPosition, GlobalBasis * startingView);
		_camera.SurfaceClicked += QueueTileClick;
		AddPlanetCore();
		AddOrbitingShips();

		foreach (var tile in tiles)
		{
			var view = tile == friendlyTile ? GetNode<TileView>("Area3D")
				: AddTileView(tile == enemyTile ? "EnemyTile" : $"Tile_{tile.Id}");
			view.Setup(tile);
			_tileViews.Add(tile.Id, view);
		}
		_friendly = new InfantryPresenter(_tileViews[friendlyTile.Id], _firefight.Friendly.IsFriendly);
		_enemy = new InfantryPresenter(_tileViews[enemyTile.Id], _firefight.Enemy.IsFriendly);

		_turnLabel = GetNode<Label>("BattleHud/TurnLabel");
		_endTurnButton = GetNode<Button>("BattleHud/EndTurnButton");
		var fleetAbilities = GetNode<Control>("BattleHud/FleetAbilities");
		_bombardmentButton = fleetAbilities.GetNode<Button>("Abilities/BombardmentButton");
		_bombardmentStatus = fleetAbilities.GetNode<Label>("Abilities/BombardmentStatus");
		_bombardmentButton.Toggled += OnBombardmentToggled;
		_shotAudio = GetNode<AudioStreamPlayer>("ShotAudio");
		_bombardmentAudio = GetNode<AudioStreamPlayer>("BombardmentAudio");
		_endTurnButton.Pressed += OnEndTurnPressed;
		Refresh();
	}

	public override void _Process(double delta)
	{
		_shipOrbitAngle = Mathf.PosMod(_shipOrbitAngle + ShipOrbitSpeed * (float)delta, Mathf.Tau);
		_orbitingShips.Basis = ShipOrbitPlane * new Basis(Vector3.Up, _shipOrbitAngle);

		float target = _camera.IsAtMaximumZoomOut ? 1f : 0f;
		float progress = Mathf.MoveToward(_shipFadeProgress, target, (float)delta / ShipFadeDuration);
		if (progress == _shipFadeProgress)
			return;

		_shipFadeProgress = progress;
		float opacity = Mathf.SmoothStep(0f, 1f, progress);
		foreach (var mesh in _shipMeshes)
			mesh.Transparency = 1f - opacity;
		foreach (var (light, fullColor) in _shipLights)
			light.LightColor = Colors.Black.Lerp(fullColor, opacity);
		_orbitingShips.Visible = progress > 0f;
	}

	private void AddOrbitingShips()
	{
		_shipFadeProgress = _camera.IsAtMaximumZoomOut ? 1f : 0f;
		_orbitingShips = new Node3D
		{
			Name = "OrbitingShips",
			Basis = ShipOrbitPlane,
			Visible = _shipFadeProgress > 0f
		};
		AddChild(_orbitingShips);

		for (int i = 0; i < OrbitingShipCount; i++)
		{
			var heading = new Basis(Vector3.Up, Mathf.Tau * i / OrbitingShipCount);
			var ship = SpaceshipScene.Instantiate<Node3D>();
			ship.Transform = new Transform3D(heading, heading.X * ShipOrbitRadius);
			_orbitingShips.AddChild(ship, forceReadableName: true);

			var flash = ship.GetNode<AnimationPlayer>("MuzzleFlashPlayer");
			flash.Play("muzzle_flash");
			flash.Seek(flash.CurrentAnimationLength * i / OrbitingShipCount, update: true);
		}

		_shipMeshes = _orbitingShips.FindChildren("*", nameof(MeshInstance3D), owned: false)
			.Cast<MeshInstance3D>().ToArray();
		_shipLights = _orbitingShips.FindChildren("*", nameof(OmniLight3D), owned: false)
			.Cast<OmniLight3D>().Select(light => (light, light.LightColor)).ToArray();
	}

	private void QueueTileClick(Vector2 position)
	{
		var origin = _camera.ProjectRayOrigin(position);
		var direction = _camera.ProjectRayNormal(position);
		var ray = PhysicsRayQueryParameters3D.Create(origin, origin + direction * _camera.Far);
		ray.CollideWithAreas = true;
		ray.CollideWithBodies = false;
		_clickRays.Enqueue(ray);
	}

	public override void _UnhandledKeyInput(InputEvent @event)
	{
		if (@event.IsActionPressed("fleet_unlimited"))
		{
			_firefight.EnableUnlimitedFleetAbilities();
			Refresh();
		}
		else if (@event.IsActionPressed("fleet_bombardment"))
		{
			if (!_bombardmentButton.Disabled)
				OnBombardmentToggled(!_targetingBombardment);
		}
		else
		{
			return;
		}

		GetViewport().SetInputAsHandled();
	}

	public override void _PhysicsProcess(double delta)
	{
		while (_clickRays.TryDequeue(out var ray))
		{
			var hit = GetWorld3D().DirectSpaceState.IntersectRay(ray);
			if (hit.TryGetValue("collider", out var collider)
				&& collider.AsGodotObject() is TileView { InputRayPickable: true } tile
				&& (tile.GlobalBasis * tile.Data.SurfaceNormal).Dot(ray.From - ray.To) > 0f)
				OnTileClicked(tile.Data.Id);
		}
	}

	private void AddPlanetCore()
	{
		float radius = PlanetRadius * 0.94f;
		AddChild(new MeshInstance3D
		{
			Name = "PlanetCore",
			Mesh = new SphereMesh { Radius = radius, Height = radius * 2f },
			MaterialOverride = new StandardMaterial3D
			{
				ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
				AlbedoColor = new Color(0.10f, 0.11f, 0.12f)
			},
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		});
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
		if (_bombardmentIncoming)
			return;

		if (_targetingBombardment)
		{
			BeginBombardment(_tileViews[tileId].Data);
			return;
		}

		if (!_firefight.ClickTile(tileId))
			return;

		if (tileId == _firefight.Enemy.Tile.Id)
			ShowShot(_firefight.Friendly, _firefight.Enemy);
		Refresh();
	}

	private void OnBombardmentToggled(bool pressed)
	{
		_targetingBombardment = pressed && _firefight.CanBombard && !_bombardmentIncoming;
		Refresh();
	}

	private void OnEndTurnPressed()
	{
		if (_bombardmentIncoming || !_firefight.TryEndPlayerTurn())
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

		var start = attacker.Tile.Center + attacker.Tile.SurfaceNormal * 0.25f;
		var end = defender.Tile.Center + defender.Tile.SurfaceNormal * 0.25f;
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
		tracer.LookAt(ToGlobal(end), GlobalBasis * attacker.Tile.SurfaceNormal);

		var flash = CreateTween();
		flash.TweenInterval(0.18);
		flash.TweenCallback(Callable.From(tracer.QueueFree));
	}

	private void BeginBombardment(Tile tile)
	{
		_targetingBombardment = false;
		_bombardmentIncoming = true;
		_bombardmentAudio.Play();
		Refresh();

		var normal = tile.SurfaceNormal;
		var surface = tile.Center + normal * (tile.Terrain == TerrainType.Mountain ? 0.82f : 0.12f);
		var orientation = new Basis(new Quaternion(Vector3.Up, normal));
		var material = new StandardMaterial3D
		{
			ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
			AlbedoColor = new Color(0.62f, 0.84f, 1f)
		};
		var shell = new MeshInstance3D
		{
			Name = "IncomingOrbitalStrike",
			Position = surface + normal * OrbitalTrailLength,
			Mesh = new SphereMesh { Radius = OrbitalShellRadius, Height = OrbitalShellRadius * 2f, RadialSegments = 12, Rings = 6 },
			MaterialOverride = new StandardMaterial3D
			{
				ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
				AlbedoColor = new Color(0.84f, 0.95f, 1f)
			},
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		};
		shell.AddChild(new MeshInstance3D
		{
			Name = "ShellGlow",
			Mesh = new QuadMesh { Size = new Vector2(0.52f, 0.52f) },
			MaterialOverride = OrbitalShellGlow,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		});
		shell.AddChild(new OmniLight3D
		{
			Name = "ShellLight",
			LightColor = new Color(0.58f, 0.79f, 1f),
			LightEnergy = 10.5f,
			OmniRange = 9f,
			OmniAttenuation = 0.8f
		});

		var trail = new MeshInstance3D
		{
			Name = "OrbitalTrail",
			Basis = orientation,
			Position = surface + normal * (OrbitalTrailLength / 2f),
			Scale = new Vector3(1f, OrbitalTrailLength, 1f),
			Mesh = new CylinderMesh
			{
				Height = 1f, BottomRadius = 0.09f, TopRadius = 0.01f,
				RadialSegments = 8, Rings = 0, CapTop = false, CapBottom = false
			},
			MaterialOverride = OrbitalTrailMaterial,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		};
		var targetRing = new MeshInstance3D
		{
			Name = "OrbitalTargetRing",
			Basis = orientation,
			Position = surface,
			Mesh = new TorusMesh { InnerRadius = 0.53f, OuterRadius = 0.61f, Rings = 32, RingSegments = 8 },
			MaterialOverride = material,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		};
		AddChild(targetRing);
		AddChild(trail);
		AddChild(shell);

		var descent = CreateTween();
		descent.TweenProperty(shell, "position", surface + normal * OrbitalShellRadius, BombardmentFlightTime)
			.SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
		descent.TweenCallback(Callable.From(() =>
		{
			shell.QueueFree();
			trail.QueueFree();
			targetRing.QueueFree();
			_bombardmentIncoming = false;
			bool landed = _firefight.TryBombard(tile.Id);
			if (landed)
				ShowBombardmentImpact(surface + normal * 0.50f);
			Refresh(friendlyHit: landed && tile.Id == _firefight.Friendly.Tile.Id);
		}));
	}

	private void ShowBombardmentImpact(Vector3 position)
	{
		_camera.ShakeImpact();
		var impact = new Sprite3D
		{
			Name = "OrbitalImpact",
			Texture = _bombardmentButton.Icon,
			Position = position,
			Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
			PixelSize = 0.0045f,
			Scale = Vector3.One * 0.35f,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		};
		AddChild(impact);

		var plume = CreateTween();
		plume.TweenProperty(impact, "scale", Vector3.One * 1.25f, 0.32)
			.SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
		plume.TweenProperty(impact, "modulate:a", 0f, 0.55);
		plume.TweenCallback(Callable.From(impact.QueueFree));
	}

	private void Refresh(bool friendlyHit = false)
	{
		_targetingBombardment &= _firefight.CanBombard;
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
		_bombardmentButton.Disabled = _bombardmentIncoming || !_firefight.CanBombard;
		_bombardmentButton.SetPressedNoSignal(_targetingBombardment);
		_bombardmentStatus.Text = _bombardmentIncoming ? "Strike incoming"
			: _targetingBombardment ? "Select one tile"
			: _firefight.UnlimitedFleetAbilities ? "Unlimited uses"
			: _firefight.BombardmentUsed ? "Used this turn"
			: $"{Firefight.BombardmentDamage} damage · Once per turn";
		_endTurnButton.Disabled = _bombardmentIncoming || !_firefight.CanEndTurn;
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
			if (_targetingBombardment || _bombardmentIncoming)
			{
				view.InputRayPickable = _targetingBombardment;
				view.SetColor(view.BaseColor);
				continue;
			}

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
				_ => view.BaseColor
			});
		}
	}
}
