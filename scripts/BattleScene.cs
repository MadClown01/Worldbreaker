using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Worldbreaker.Systems;
using TileView = Worldbreaker.UI.Tile;

namespace Worldbreaker;

public partial class BattleScene : Node3D
{
	[Export] public PackedScene UnitBadgeScene { get; set; }
	[Export] public PackedScene TileScene { get; set; }
	[Export] public PackedScene SpaceshipScene { get; set; }
	[Export] public PackedScene ShieldGeneratorScene { get; set; }
	[Export] public PackedScene InfantryScene { get; set; }
	[Export] public PackedScene MilitiaScene { get; set; }
	[Export] public PackedScene FieldGunScene { get; set; }
	[Export] public PackedScene MediumTankScene { get; set; }
	[Export] public PackedScene KestrelScene { get; set; }
	[Export] public UnitNameCatalog UnitNames { get; set; }
	[Export] public Material OrbitalTrailMaterial { get; set; }
	[Export] public Material OrbitalShellGlow { get; set; }

	private const int PlanetFrequency = 3;
	private const float PlanetRadius = 6f;
	private const int GeneratorTileId = 28;
	private const int SceneTileId = 31;
	private const int InitialViewTileId = 34;
	private const double EnemyActionDelay = 0.35;
	private const double OverwatchRecovery = 0.2;
	private const float ShipFadeDuration = 0.35f;
	private const float ShipOrbitSpeed = 0.022f;
	private const float ReferenceOrbitRadius = PlanetRadius + 6.8f;
	private static readonly Basis PlanetFacingRoll = new(Vector3.Back, -Mathf.Pi / 2f);
	private static readonly (float Altitude, float Inclination, float Phase)[] ShipOrbits =
	{
		(6.8f, 22f, 0f),
		(5.9f, 15f, 46f),
		(7.7f, 28f, 124f),
		(6.8f, 22f, 168f),
		(7.7f, 28f, 239f),
		(5.9f, 15f, 307f)
	};
	private const float OrbitalTrailLength = PlanetRadius * 6f;
	private const float OrbitalShellRadius = 0.055f;
	// Match the approach whistle before the impact in orbital-bombardment.ogg.
	private const double BombardmentFlightTime = 0.34;
	private readonly Dictionary<int, TileView> _tileViews = new();
	private readonly Queue<(PhysicsRayQueryParameters3D Ray, MouseButton Button)> _clickRays = new();
	private readonly PhysicsRayQueryParameters3D _hoverRay = new() { CollideWithAreas = true, CollideWithBodies = false };
	private readonly ImmediateMesh _movementArrow = new();
	private readonly ImmediateMesh _movementBoundary = new();
	private Label3D _damagePreview;
	private AttackPreview _attackPreview;
	private readonly StrikeArrow _strikeArrow = new() { Name = "StrikeArrow", Visible = false };
	private Vector2? _pointerPosition;
	private Label _tileIdentifier;
	private int? _hoveredTileId;
	private int? _previewTileId;
	private readonly List<UnitBadge> _previewShooters = new();
	private enum Inspection { None, Unit, Site, ShieldGenerator }
	private int _inspectedUnitId;
	private Inspection _inspection;

	private BattleCamera _camera;
	private Node3D _orbitingShips;
	private MeshInstance3D[] _shipMeshes;
	private (OmniLight3D Light, Color FullColor)[] _shipLights;
	private readonly (Node3D Ship, Basis Plane, float Radius, float Speed, float Angle)[] _orbits =
		new (Node3D, Basis, float, float, float)[ShipOrbits.Length];
	private float _shipFadeProgress;
	private Firefight _firefight;
	private readonly Dictionary<int, UnitPresenter> _units = new();
	private Node3D _generator;
	private UnitBadge _generatorBadge;
	private Control _landingPanel;
	private CanvasLayer _pauseMenu;
	private Button _resumeButton;
	private Button _deployButton;
	private Button _siteButton;
	private HBoxContainer _deploymentSites;
	private readonly Dictionary<int, Button> _siteChoices = new();
	private Label _arrivalLabel;
	private Tile _arrivalTile;
	private LandingPreview _landingPreview;
	private int _siteId;
	private float _battleZoom;
	private Control _unitBadges;
	private readonly Dictionary<int, IncomeMarker> _siteMarkers = new();
	private Control _unitCard;
	private Label _unitCardTitle;
	private Label _unitCardHp;
	private Label _unitCardCombatStats;
	private Label _objectiveLabel;
	private Label _turnLabel;
	private Label _requisitionLabel;
	private Button _endTurnButton;
	private Button _waitButton;
	private readonly Dictionary<Firefight.UnitKind, Button> _produceButtons = new();
	private Label _fleetReminder;
	private Control _skipSlot;
	private PanelContainer _fleetPanel;
	private StyleBoxFlat _targetingPanel;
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
		var openingTile = tiles[pentagon.NeighborIds[0]];
		var enemyTile = tiles[pentagon.NeighborIds.First(id => openingTile.NeighborIds.Contains(id))];
		var terrainDirection = (pentagon.SurfaceNormal + openingTile.SurfaceNormal + enemyTile.SurfaceNormal).Normalized();
		PlanetTerrain.Assign(tiles, terrainDirection, pentagon, openingTile, enemyTile);
		_firefight = new Firefight(enemyTile, tiles.ToDictionary(tile => tile.Id), tiles[GeneratorTileId]);
		_camera = GetNode<BattleCamera>("Camera3D");
		_camera.PlanetRadius = PlanetRadius;
		_battleZoom = _camera.Size;
		_camera.Size = 12f;
		_camera.FocusOn(GlobalPosition, GlobalBasis * tiles[InitialViewTileId].SurfaceNormal);
		_camera.SurfaceClicked += QueueTileClick;
		_camera.ProcessPriority = ProcessPriority - 1;
		_unitBadges = GetNode<Control>("BattleHud/UnitBadges");
		GetWindow().MouseExited += OnPointerExited;
		GetNode<PlanetAtmosphere>("WorldEnvironment").Initialize(_camera, PlanetRadius);
		AddPlanetCore();
		AddOrbitingShips();

		var sunlight = -GetNode<DirectionalLight3D>("DirectionalLight3D").Basis.Z;
		var corners = UI.BiomeSurface.SharedCorners(tiles);
		foreach (var tile in tiles)
		{
			var view = tile.Id == SceneTileId ? GetNode<TileView>("Area3D")
				: AddTileView(tile == enemyTile ? "EnemyTile" : $"Tile_{tile.Id}");
			view.Setup(tile, sunlight, corners);
			_tileViews.Add(tile.Id, view);
		}
		_deploymentSites = GetNode<HBoxContainer>("BattleHud/UnitCard/Details/DeploymentSites");
		_arrivalLabel = GetNode<Label>("BattleHud/Arrival");
		AddUnitPresenter(_firefight.Enemy);
		foreach (var city in tiles.Where(tile => tile.Terrain == TerrainType.City))
		{
			AddUnitPresenter(_firefight.AddCityGarrison(city));
			AddSiteMarker(city, Firefight.CityRequisition);
		}
		AddGenerator(tiles[GeneratorTileId]);
		AddOrderPreview();

		_objectiveLabel = GetNode<Label>("BattleHud/ObjectivePanel/Details/Objective");
		_turnLabel = GetNode<Label>("BattleHud/TurnLabel");
		_requisitionLabel = GetNode<Label>("BattleHud/RequisitionLabel");
		_tileIdentifier = GetNode<Label>("BattleHud/TileIdentifier");
		_unitCard = GetNode<Control>("BattleHud/UnitCard");
		_attackPreview = new AttackPreview { Name = "AttackPreview" };
		_unitCard.AddSibling(_attackPreview);
		_attackPreview.Configure(_unitCard);
		_siteButton = _unitCard.GetNode<Button>("Details/SiteButton");
		_siteButton.Pressed += () => InspectSite(_firefight.GetUnit(_inspectedUnitId).Tile.Id);
		_unitCardTitle = _unitCard.GetNode<Label>("Details/Title");
		_unitCardHp = _unitCard.GetNode<Label>("Details/Health");
		_unitCardCombatStats = _unitCard.GetNode<Label>("Details/CombatStats");
		_endTurnButton = GetNode<Button>("BattleHud/EndTurnButton");
		_waitButton = GetNode<Button>("BattleHud/WaitButton");
		_skipSlot = _unitCard.GetNode<Control>("Details/SkipSlot");
		_skipSlot.CustomMinimumSize = _waitButton.GetCombinedMinimumSize();
		_skipSlot.ItemRectChanged += AlignSkipButton;
		_unitCard.ItemRectChanged += AlignSkipButton;
		_fleetReminder = GetNode<Label>("BattleHud/FleetReminder");
		BindProductionButton(Firefight.UnitKind.Infantry, "Details/ProduceButton");
		BindProductionButton(Firefight.UnitKind.LineInfantry, "Details/ProduceLineInfantryButton");
		BindProductionButton(Firefight.UnitKind.FieldGun, "Details/ProduceFieldGunButton");
		BindProductionButton(Firefight.UnitKind.MediumTank, "Details/ProduceHarrowButton");
		BindProductionButton(Firefight.UnitKind.Kestrel, "Details/ProduceKestrelButton");
		var abilities = GetNode<Control>("BattleHud/FleetAbilities/Abilities");
		_fleetPanel = GetNode<PanelContainer>("BattleHud/FleetAbilities");
		_targetingPanel = (StyleBoxFlat)_fleetPanel.GetThemeStylebox("panel").Duplicate();
		_targetingPanel.BorderColor = new Color("ffb578");
		_targetingPanel.SetBorderWidthAll(3);
		_bombardmentButton = abilities.GetNode<Button>("BombardmentButton");
		_bombardmentStatus = abilities.GetNode<Label>("BombardmentStatus");
		_bombardmentButton.Toggled += OnBombardmentToggled;
		_shotAudio = GetNode<AudioStreamPlayer>("ShotAudio");
		_bombardmentAudio = GetNode<AudioStreamPlayer>("BombardmentAudio");
		_pauseMenu = GetNode<CanvasLayer>("PauseMenu");
		var menu = _pauseMenu.GetNode<VBoxContainer>("Backdrop/Center/Page/Details");
		_resumeButton = menu.GetNode<Button>("Resume");
		_resumeButton.Shortcut = new Shortcut { Events = [new InputEventKey { Keycode = Key.Escape }] };
		_resumeButton.Pressed += ResumeBattle;
		menu.GetNode<Button>("Restart").Pressed += RestartBattle;
		GetNode<Button>("ActionReport/Backdrop/Center/Page/Details/Restart").Pressed += RestartBattle;
		_endTurnButton.Pressed += OnTurnButtonPressed;
		_waitButton.Pressed += OnWaitPressed;
		_landingPanel = GetNode<Control>("BattleHud/LandingPanel");
		_deployButton = _landingPanel.GetNode<Button>("Details/Deploy");
		_deployButton.Pressed += Deploy;
		foreach (var view in _tileViews.Values)
			view.InputRayPickable = _firefight.LandingFormation(view.Data).Count > 0;
		_landingPreview = new LandingPreview(this, _tileViews.Values.Where(view => view.InputRayPickable));
		Refresh();
	}

	private void AddSiteMarker(Tile site, int income)
	{
		var marker = new IncomeMarker { Name = income == 0 ? "LandingMarker" : $"City_{site.Id}", Income = income };
		GetNode<Control>("BattleHud/CityMarkers").AddChild(marker);
		_siteMarkers.Add(site.Id, marker);

		var choice = new Button
		{
			Name = $"Site_{site.Id}",
			Text = $"Tile {site.Id}",
			SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
			FocusMode = Control.FocusModeEnum.None
		};
		choice.Pressed += () => InspectSite(site.Id);
		_deploymentSites.AddChild(choice);
		_siteChoices.Add(site.Id, choice);
	}

	private void ChooseLanding(Tile tile)
	{
		var formation = _firefight.LandingFormation(tile);
		_landingPreview.Select(tile, formation.Select(slot => _tileViews[slot.Id]));
		_deployButton.Disabled = _landingPreview.Selected is null;
	}

	private void Deploy()
	{
		if (_landingPreview?.Selected is not Tile site || !_firefight.TryLand(site))
			return;

		_landingPreview.Remove();
		_landingPreview = null;
		_tileViews[site.Id].MarkLandingZone();
		AddSiteMarker(site, 0);
		var direction = site.SurfaceNormal;
		foreach (var unit in _firefight.FriendlyUnits)
		{
			ShowDeployment(unit);
			direction += unit.Tile.SurfaceNormal;
		}
		_camera.Size = _battleZoom;
		_camera.FocusOn(GlobalPosition, GlobalBasis * direction);
		_hoveredTileId = null;
		_tileIdentifier.Hide();
		SelectNextOrder();
		Refresh();
	}

	public override void _ExitTree()
	{
		GetWindow().MouseExited -= OnPointerExited;
	}

	public override void _Input(InputEvent @event)
	{
		if (@event.IsActionPressed("ui_cancel"))
		{
			GetViewport().SetInputAsHandled();
			if (!_firefight.IsEnemyTurn && (_targetingBombardment || _inspection != Inspection.None))
			{
				_targetingBombardment = false;
				_firefight.DeselectFriendly();
				_inspection = Inspection.None;
				Refresh();
				return;
			}

			_clickRays.Clear();
			ProcessMode = ProcessModeEnum.Disabled;
			_pauseMenu.Show();
			_resumeButton.GrabFocus();
			return;
		}

		if (@event is InputEventMouse mouse)
			_pointerPosition = mouse.Position;

		if (@event is not InputEventKey { Keycode: Key.Space or Key.Enter or Key.KpEnter } key)
			return;

		// Handle both edges before GUI input so a focused button cannot also activate.
		GetViewport().SetInputAsHandled();
		if (!key.Pressed || key.Echo)
			return;

		if (_firefight.LandingZone is null)
		{
			if (key.Keycode != Key.Space)
				Deploy();
			return;
		}

		if (key.Keycode == Key.Space)
			OnWaitPressed();
		else
			OnTurnButtonPressed();
	}

	private void OnPointerExited() => _pointerPosition = null;

	public override void _Process(double delta)
	{
		UpdateBadgePositions();
		foreach (ref var orbit in _orbits.AsSpan())
		{
			orbit.Angle = Mathf.PosMod(orbit.Angle + orbit.Speed * (float)delta, Mathf.Tau);
			var heading = orbit.Plane * new Basis(Vector3.Up, orbit.Angle);
			orbit.Ship.Transform = new Transform3D(heading * PlanetFacingRoll, heading.X * orbit.Radius);
		}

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

	private UnitBadge AddBadge(string name)
	{
		var badge = UnitBadgeScene.Instantiate<UnitBadge>();
		badge.Name = name;
		_unitBadges.AddChild(badge);
		return badge;
	}

	private void UpdateBadgePositions()
	{
		// Leave room for the formation above the projected tile centre.
		float clearance = 0.75f * _unitBadges.Size.Y / _camera.Size;
		var towardsCamera = _camera.GlobalBasis.Z;
		foreach (var presenter in _units.Values)
			PositionBadge(presenter.Badge, presenter.Anchor);
		if (_generatorBadge is not null)
			PositionBadge(_generatorBadge, _generator.GlobalPosition);
		foreach (var (id, marker) in _siteMarkers)
		{
			var tile = _tileViews[id];
			var anchor = tile.ToGlobal(tile.Data.Center);
			marker.Visible = (anchor - GlobalPosition).Dot(towardsCamera) > 0;
			// Keep the centre column clear for the garrison badge and action pips.
			if (marker.Visible)
				marker.Position = (_camera.UnprojectPosition(anchor) + new Vector2(32, -clearance - marker.Size.Y)).Round();
		}

		_arrivalLabel.Visible = _arrivalTile is not null && (GlobalBasis * _arrivalTile.SurfaceNormal).Dot(towardsCamera) > 0;
		if (_arrivalLabel.Visible)
			_arrivalLabel.Position = (_camera.UnprojectPosition(ToGlobal(_arrivalTile.Center)) - _arrivalLabel.Size / 2).Round();

		void PositionBadge(UnitBadge badge, Vector3 anchor)
		{
			badge.Visible = (anchor - GlobalPosition).Dot(towardsCamera) > 0;
			if (badge.Visible)
			{
				var centre = _camera.UnprojectPosition(anchor);
				var position = centre - new Vector2(badge.Size.X / 2, badge.Size.Y + clearance);
				badge.Position = position.Round();
			}
		}
	}

	private void AddUnitPresenter(Firefight.Unit unit)
	{
		var tile = _tileViews[unit.Tile.Id];
		var badge = AddBadge($"Unit_{unit.Id}");
		var presenter = unit.Kind switch
		{
			Firefight.UnitKind.FieldGun => new UnitPresenter(FieldGunScene, tile, "FieldGun", new Vector3(1.58f, 1.01f, 1.6f), badge),
			Firefight.UnitKind.MediumTank => new UnitPresenter(MediumTankScene, tile, "MediumTank", new Vector3(1f, 0.72f, 1.58f), badge),
			Firefight.UnitKind.Kestrel => new UnitPresenter(KestrelScene, tile, "Kestrel", new Vector3(1.88f, 0.38f, 1.4f), badge, KestrelAltitude),
			Firefight.UnitKind.Militia => new UnitPresenter(MilitiaScene, tile, unit.IsFriendly, badge),
			_ => new UnitPresenter(InfantryScene, tile, unit.IsFriendly, badge)
		};
		_units.Add(unit.Id, presenter);
	}

	private void BindProductionButton(Firefight.UnitKind kind, string path)
	{
		var button = _unitCard.GetNode<Button>(path);
		button.Text = $"Produce {UnitNames.GetDisplayName(kind)} ({Firefight.GetProductionCost(kind)} req)";
		button.Pressed += () => OnProducePressed(kind);
		_produceButtons.Add(kind, button);
	}

	private void OnProducePressed(Firefight.UnitKind kind)
	{
		if (_targetingBombardment || _bombardmentIncoming)
			return;

		var unit = _firefight.Produce(_siteId, kind);
		if (unit is not null)
		{
			ShowDeployment(unit);
			SelectNextOrder();
		}
		Refresh();
	}

	private void AddGenerator(Tile tile)
	{
		var up = tile.SurfaceNormal;
		var west = up.Cross(Vector3.Up).Normalized();
		_generator = ShieldGeneratorScene.Instantiate<Node3D>();
		_generator.Name = "ShieldGenerator";
		_generator.Transform = new Transform3D(new Basis(up.Cross(west), up, west), tile.Center);
		_tileViews[tile.Id].AddChild(_generator);
		_generatorBadge = AddBadge("ShieldGeneratorBadge");
	}

	private void AddOrbitingShips()
	{
		_shipFadeProgress = _camera.IsAtMaximumZoomOut ? 1f : 0f;
		_orbitingShips = new Node3D
		{
			Name = "OrbitingShips",
			Visible = _shipFadeProgress > 0f
		};
		AddChild(_orbitingShips);

		for (int i = 0; i < ShipOrbits.Length; i++)
		{
			var (altitude, inclination, phase) = ShipOrbits[i];
			var plane = new Basis(Vector3.Right, Mathf.DegToRad(inclination));
			float radius = PlanetRadius + altitude;
			// Circular orbital speed in radians per second scales with radius to the power -3/2.
			float speed = ShipOrbitSpeed * Mathf.Pow(ReferenceOrbitRadius / radius, 1.5f);
			var ship = SpaceshipScene.Instantiate<Node3D>();
			_orbits[i] = (ship, plane, radius, speed, Mathf.DegToRad(phase));
			_orbitingShips.AddChild(ship, forceReadableName: true);

			var flash = ship.GetNode<AnimationPlayer>("MuzzleFlashPlayer");
			flash.Play("muzzle_flash");
			flash.Seek(flash.CurrentAnimationLength * i / ShipOrbits.Length, update: true);
		}

		_shipMeshes = _orbitingShips.FindChildren("*", nameof(MeshInstance3D), owned: false)
			.Cast<MeshInstance3D>().ToArray();
		_shipLights = _orbitingShips.FindChildren("*", nameof(OmniLight3D), owned: false)
			.Cast<OmniLight3D>().Select(light => (light, light.LightColor)).ToArray();
	}

	private Tile SiteAt(Vector2 position)
	{
		foreach (var (id, marker) in _siteMarkers)
			if (marker.Visible && marker.GetGlobalRect().HasPoint(position))
				return _tileViews[id].Data;
		return null;
	}

	private void QueueTileClick(Vector2 position, MouseButton button)
	{
		if (button == MouseButton.Left && _firefight.LandingZone is not null && !_targetingBombardment
			&& !_bombardmentIncoming && SiteAt(position) is Tile site)
		{
			InspectSite(site.Id);
			return;
		}

		var origin = _camera.ProjectRayOrigin(position);
		var direction = _camera.ProjectRayNormal(position);
		var ray = PhysicsRayQueryParameters3D.Create(origin, origin + direction * _camera.Far);
		ray.CollideWithAreas = true;
		ray.CollideWithBodies = false;
		_clickRays.Enqueue((ray, button));
	}

	public override void _UnhandledKeyInput(InputEvent @event)
	{
		if (_firefight.LandingZone is null)
			return;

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
		while (_clickRays.TryDequeue(out var click))
		{
			var (ray, button) = click;
			var tile = PickTile(ray, _targetingBombardment);
			if (tile is null)
				continue;

			if (_firefight.LandingZone is null)
			{
				if (button == MouseButton.Left)
					ChooseLanding(tile.Data);
			}
			else if (button == MouseButton.Left)
				OnTileSelected(tile);
			else
				OnTileOrdered(tile);

			if (_firefight.Finished)
				return;
		}
		UpdateHover();
	}

	private TileView PickTile(PhysicsRayQueryParameters3D ray, bool surfaceOnly = false)
	{
		ray.CollisionMask = surfaceOnly ? TileView.SurfacePickingLayer
			: TileView.SurfacePickingLayer | TileView.EntityPickingLayer;
		var hit = GetWorld3D().DirectSpaceState.IntersectRay(ray);
		if (!hit.TryGetValue("collider", out var collider) || collider.AsGodotObject() is not Area3D area)
			return null;

		var entity = area.CollisionLayer == TileView.EntityPickingLayer ? area.GetParent() : null;
		var tile = area as TileView ?? entity?.GetParent() as TileView;
		return tile is not null && (tile.GlobalBasis * tile.Data.SurfaceNormal).Dot(ray.From - ray.To) > 0f
			? tile : null;
	}

	private void AddOrderPreview()
	{
		AddChild(_strikeArrow);
		AddChild(new MeshInstance3D
		{
			Name = "MovementBoundary",
			Mesh = _movementBoundary,
			MaterialOverride = new StandardMaterial3D
			{
				ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
				CullMode = BaseMaterial3D.CullModeEnum.Disabled,
				VertexColorUseAsAlbedo = true
			},
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		});
		AddChild(new MeshInstance3D
		{
			Name = "MovementPreview",
			Mesh = _movementArrow,
			MaterialOverride = new StandardMaterial3D
			{
				ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
				CullMode = BaseMaterial3D.CullModeEnum.Disabled,
				AlbedoColor = new Color(0.75f, 1f, 0.87f)
			},
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		});
		_damagePreview = new Label3D
		{
			Name = "DamagePreview",
			Visible = false,
			Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
			FontSize = 48,
			PixelSize = 0.0045f,
			Modulate = new Color(1f, 0.76f, 0.40f)
		};
		AddChild(_damagePreview);
	}

	private void UpdateHover()
	{
		var viewport = GetViewport();
		TileView hovered = null;
		Tile inspected = null;
		if (_pointerPosition is Vector2 pointer
			&& viewport.GetVisibleRect().HasPoint(pointer) && viewport.GuiGetHoveredControl() is null)
		{
			_hoverRay.From = _camera.ProjectRayOrigin(pointer);
			_hoverRay.To = _hoverRay.From + _camera.ProjectRayNormal(pointer) * _camera.Far;
			hovered = PickTile(_hoverRay, _targetingBombardment);
			inspected = _targetingBombardment || _landingPreview is not null ? hovered?.Data : SiteAt(pointer) ?? hovered?.Data;
		}
		if (inspected?.Id != _hoveredTileId)
		{
			_hoveredTileId = inspected?.Id;
			_tileIdentifier.Visible = inspected is not null;
			if (inspected is not null)
				_tileIdentifier.Text = DescribeTile(inspected);
		}

		if (_landingPreview is not null)
		{
			_landingPreview.Hover(!_camera.IsDragging && hovered is { InputRayPickable: true } ? hovered.Data : null);
			return;
		}

		bool preview = _firefight.CanOrder(_firefight.SelectedUnit)
			&& !_targetingBombardment && !_bombardmentIncoming && !_camera.IsDragging
			&& hovered is { InputRayPickable: true } && hovered.Data.Id != _firefight.SelectedUnit?.Tile.Id;
		UpdateOrderPreview(preview ? hovered : null);
	}

	private string DescribeTile(Tile tile)
	{
		if (_firefight.LandingZone is null && tile.Terrain != TerrainType.City)
		{
			if (tile == _firefight.ShieldGenerator.Tile)
				return $"Tile {tile.Id} · Shield Generator";
			if (tile.NeighborIds.Any(id => _tileViews[id].Data.Terrain == TerrainType.City))
				return $"Tile {tile.Id} · Too close to an enemy city";
			return _firefight.LandingFormation(tile).Count > 0
				? $"Tile {tile.Id} · Available for landing"
				: $"Tile {tile.Id} · Requires clear ground and three free neighbours";
		}
		if (tile == _firefight.LandingZone)
			return $"Tile {tile.Id} · Landing zone\n" + (_firefight.ControlsSite(tile.Id)
				? "Click the drop icon to deploy." : "Enemy controlled · End movement here to capture.");
		if (tile.Terrain == TerrainType.City)
		{
			if (_firefight.LandingZone is null)
				return $"Tile {tile.Id} · Enemy city\nLand at least 2 steps away.";
			bool friendly = _firefight.ControlsSite(tile.Id);
			string owner = friendly ? "You control this city" : "Enemy controlled";
			string hint = friendly ? "Click the drop icon to deploy." : "End movement here to capture.";
			return $"Tile {tile.Id} · City · {owner}\n+{Firefight.CityRequisition} requisition per turn\n{hint}";
		}
		string terrain = tile.Terrain == TerrainType.Grass ? "Grassland" : tile.Terrain.ToString();
		if (tile.HasPineForest)
			terrain += " (pine forest)";
		return $"Tile {tile.Id} · {terrain}";
	}

	private void UpdateOrderPreview(TileView hovered)
	{
		if (hovered?.Data.Id == _previewTileId)
			return;

		ClearOrderPreview();
		if (hovered is null)
			return;

		_previewTileId = hovered.Data.Id;
		if (_firefight.PreviewShot(hovered.Data.Id) is { } attack)
		{
			if (_firefight.SelectedUnit is { Kind: Firefight.UnitKind.FieldGun } gun)
				_strikeArrow.Aim(FieldGunArc(gun, hovered.Data, attack.TargetUnit));
			var badge = attack.TargetUnit is { } unit ? _units[unit.Id].Badge
				: _generatorBadge;
			_attackPreview.ShowShot(attack, badge, UnitNames);
		}
		else
		{
			var move = _firefight.PreviewMovement(hovered.Data.Id);
			DrawMovementArrow(move.Path);
			if (move.IncomingDamage == 0)
				return;

			foreach (var shot in move.Shots)
			{
				var badge = _units[shot.Shooter.Id].Badge;
				badge.Refresh(badge.Display with { Threat = true });
				_previewShooters.Add(badge);
			}
			var end = move.Path[^1];
			_damagePreview.Position = end.Center + end.SurfaceNormal * 1.77f;
			string lethal = move.IncomingDamage >= _firefight.SelectedUnit.Hp ? " · Lethal" : "";
			_damagePreview.Text = $"Overwatch −{move.IncomingDamage} HP{lethal}";
			_damagePreview.Show();
		}
	}

	private void ClearOrderPreview()
	{
		_previewTileId = null;
		_strikeArrow.Hide();
		_attackPreview.Clear();
		foreach (var badge in _previewShooters)
			badge.Refresh(badge.Display with { Threat = false });
		_previewShooters.Clear();
		_movementArrow.ClearSurfaces();
		_damagePreview.Hide();
	}

	private void DrawMovementArrow(IReadOnlyList<Tile> path)
	{
		if (path.Count < 2)
			return;

		float height = _firefight.SelectedUnit.Kind == Firefight.UnitKind.Kestrel ? KestrelAltitude : 0.3f;
		_movementArrow.SurfaceBegin(Mesh.PrimitiveType.Triangles);
		for (int i = 1; i < path.Count; i++)
		{
			var start = path[i - 1].Center + path[i - 1].SurfaceNormal * height;
			var end = path[i].Center + path[i].SurfaceNormal * height;
			var forward = (end - start).Normalized();
			var side = forward.Cross((start + end).Normalized()).Normalized();
			if (i == 1)
				start += forward * 0.26f;

			if (i == path.Count - 1)
			{
				var tip = end;
				end -= forward * 0.27f;
				_movementArrow.SurfaceAddVertex(tip);
				_movementArrow.SurfaceAddVertex(end + side * 0.14f);
				_movementArrow.SurfaceAddVertex(end - side * 0.14f);
			}

			var width = side * 0.045f;
			_movementArrow.SurfaceAddVertex(start - width);
			_movementArrow.SurfaceAddVertex(start + width);
			_movementArrow.SurfaceAddVertex(end + width);
			_movementArrow.SurfaceAddVertex(start - width);
			_movementArrow.SurfaceAddVertex(end + width);
			_movementArrow.SurfaceAddVertex(end - width);
		}
		_movementArrow.SurfaceEnd();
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

	private void InspectSite(int id)
	{
		_firefight.DeselectFriendly();
		SelectSite(id);
		Refresh();
	}

	private void SelectSite(int id)
	{
		_inspection = Inspection.Site;
		_siteId = id;
	}

	private void OnTileSelected(TileView tile)
	{
		if (_targetingBombardment)
		{
			if (!_firefight.IsShielded(tile.Data.Id))
				BeginBombardment(tile.Data);
			return;
		}

		int tileId = tile.Data.Id;
		var unit = _firefight.FriendlyUnits.Concat(_firefight.EnemyUnits)
			.FirstOrDefault(unit => unit.IsAlive && unit.Tile.Id == tileId);
		bool switchingSite = _inspection == Inspection.Site && _firefight.ControlsSite(_siteId)
			&& _firefight.ControlsSite(tileId) && tileId != _siteId;
		if (_firefight.IsSite(tileId) && (unit is null || switchingSite))
		{
			InspectSite(tileId);
			return;
		}
		var inspection = unit is not null ? Inspection.Unit
			: _firefight.ShieldGenerator.Hp > 0 && tileId == GeneratorTileId ? Inspection.ShieldGenerator : Inspection.None;
		if (inspection == Inspection.None)
			return;

		_inspection = inspection;
		if (unit is not null)
			_inspectedUnitId = unit.Id;
		if (unit is { IsFriendly: true } && !_bombardmentIncoming)
			_firefight.ClickTile(tileId);
		else
			_firefight.DeselectFriendly();
		Refresh();
	}

	private void OnTileOrdered(TileView tile)
	{
		int tileId = tile.Data.Id;
		var unit = _firefight.SelectedUnit;
		if (_targetingBombardment || _bombardmentIncoming || !tile.InputRayPickable
			|| unit is null || _firefight.FriendlyUnits.Any(friendly => friendly.IsAlive && friendly.Tile.Id == tileId))
			return;

		// Capture the target before a lethal shot removes it from the board.
		var victim = unit.Kind == Firefight.UnitKind.FieldGun ? _firefight.PreviewShot(tileId)?.TargetUnit : null;
		if (!_firefight.ClickTile(tileId, out var arrivalFrom))
			return;

		if (arrivalFrom is not null)
			ShowMovement(_firefight.GetUnit(unit.Id), arrivalFrom);
		else
			ShowShot(unit, tile.Data, victim);
		if (!_firefight.HasOrders(_firefight.SelectedUnit))
		{
			_firefight.DeselectFriendly();
			SelectNextOrder(unit.Id);
		}
		Refresh();
	}

	private void OnWaitPressed()
	{
		if (_targetingBombardment || _bombardmentIncoming)
			return;

		if (_inspection == Inspection.Site && _firefight.ControlsSite(_siteId) && _firefight.HasProductionOrder)
		{
			_firefight.WaitForProduction();
			SelectNextOrder();
		}
		else if (_firefight.HasOrders(_firefight.SelectedUnit))
		{
			int id = _firefight.SelectedUnit.Id;
			_firefight.WaitSelectedUnit();
			SelectNextOrder(id);
		}
		Refresh();
	}

	private bool SelectNextOrder(int? after = null)
	{
		var unit = _firefight.NextUnit(after);
		if (unit is not null)
		{
			_firefight.ClickTile(unit.Tile.Id);
			_inspection = Inspection.Unit;
			_inspectedUnitId = unit.Id;
			return true;
		}

		_firefight.DeselectFriendly();
		var site = _firefight.ProductionSite;
		if (site is not null && _inspection == Inspection.Site && _firefight.PreviewDeployment(_siteId) is not null)
			site = _tileViews[_siteId].Data;
		if (site is null)
			_inspection = Inspection.None;
		else
			SelectSite(site.Id);
		return _inspection == Inspection.Site;
	}

	private void OnBombardmentToggled(bool pressed)
	{
		_targetingBombardment = pressed && _firefight.CanBombard && !_bombardmentIncoming;
		if (_targetingBombardment)
		{
			_firefight.DeselectFriendly();
			_inspection = Inspection.None;
		}
		Refresh();
	}

	private void OnTurnButtonPressed()
	{
		if (_targetingBombardment || _bombardmentIncoming || !_firefight.CanEndTurn)
			return;

		if (SelectNextOrder(_firefight.SelectedUnit?.Id))
		{
			Refresh();
			return;
		}

		if (!_firefight.TryEndPlayerTurn())
			return;

		Refresh();
		PlayEnemyTurn();
	}

	private void PlayEnemyTurn()
	{
		var enemy = _firefight.ActingEnemy;
		if (enemy is null || _firefight.Finished)
		{
			foreach (var produced in _firefight.FinishEnemyTurn())
				ShowDeployment(produced);
			SelectNextOrder();
			Refresh();
			return;
		}

		var movement = CreateTween();
		movement.TweenInterval(EnemyActionDelay);
		movement.TweenCallback(Callable.From(PlayEnemyMovement));
	}

	private void PlayEnemyMovement()
	{
		double delay = EnemyActionDelay;
		if (_firefight.MoveEnemy(out var arrivalFrom))
		{
			ShowMovement(_firefight.ActingEnemy, arrivalFrom);
			Refresh();
			if (_firefight.LastMovementShots.Count > 0)
			{
				_turnLabel.Text = "Overwatch";
				delay = Math.Max(delay, _shotAudio.Stream.GetLength() + OverwatchRecovery);
			}
		}

		var turn = CreateTween();
		turn.TweenInterval(delay);
		turn.TweenCallback(Callable.From(() =>
		{
			var attacker = _firefight.ActingEnemy;
			if (_firefight.ResolveEnemyAttack(out var target))
				ShowShot(attacker, target);
			Refresh();
		}));
		turn.TweenInterval(0.45);
		turn.TweenCallback(Callable.From(PlayEnemyTurn));
	}

	private void ShowMovement(Firefight.Unit mover, Tile arrivalFrom)
	{
		if (mover.IsAlive)
			_units[mover.Id].MoveTo(_tileViews[mover.Tile.Id], arrivalFrom.Center);
		foreach (var shot in _firefight.LastMovementShots)
			ShowShot(shot.Shooter, shot.Target, mover);
	}

	private void ShowDeployment(Firefight.Unit unit)
	{
		AddUnitPresenter(unit);
		foreach (var shot in _firefight.LastDeploymentShots.Where(shot => shot.Target == unit.Tile))
			ShowShot(shot.Shooter, shot.Target, unit);
	}

	private const float KestrelAltitude = 1.25f;

	private static float ShotHeight(Firefight.Unit unit) => unit.Kind switch
	{
		Firefight.UnitKind.FieldGun => 0.79f,
		Firefight.UnitKind.MediumTank => 0.54f,
		Firefight.UnitKind.Kestrel => KestrelAltitude,
		_ => UnitPresenter.RifleHeight
	};

	private static BallisticArc FieldGunArc(Firefight.Unit gun, Tile target, Firefight.Unit victim)
	{
		var start = gun.Tile.Center + gun.Tile.SurfaceNormal * ShotHeight(gun);
		float height = victim is null ? 0.4f : ShotHeight(victim);
		return new BallisticArc(start, target.Center + target.SurfaceNormal * height);
	}

	private void ShowShot(Firefight.Unit attacker, Tile target, Firefight.Unit targetUnit = null)
	{
		var shooter = _units[attacker.Id];
		shooter.Face(target.Center - attacker.Tile.Center);
		_shotAudio.Play();

		if (attacker.Kind == Firefight.UnitKind.FieldGun)
		{
			FireShell(FieldGunArc(attacker, target, targetUnit));
			return;
		}

		var start = attacker.Tile.Center + attacker.Tile.SurfaceNormal * ShotHeight(attacker);
		bool hitGenerator = target == _firefight.ShieldGenerator.Tile && _firefight.ShieldGenerator.Hp > 0;
		var victim = targetUnit ?? _firefight.FriendlyUnits.FirstOrDefault(unit => unit.Tile == target && unit.IsAlive) ?? _firefight.Enemy;
		var end = target.Center + target.SurfaceNormal * (hitGenerator ? 0.4f : ShotHeight(victim));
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

	private void FireShell(BallisticArc arc)
	{
		const float trailDuration = 0.12f;
		const float attenuation = 1.5f;
		const float groundEnergy = 5f;
		float duration = Mathf.Clamp(arc.Start.DistanceTo(arc.Target) * 0.12f, 0.45f, 0.85f);
		CreateShell(out var shell, out var trail, out var light);
		shell.Name = "FieldGunShell";
		trail.Name = "FieldGunTrail";
		light.LightColor = new Color("ffb55d");
		light.OmniAttenuation = attenuation;
		AddChild(shell);
		shell.AddChild(trail);

		void Advance(float t)
		{
			shell.Position = arc.PositionAt(t);
			var tail = arc.PositionAt(Mathf.Max(0f, t - trailDuration / duration)) - shell.Position;
			trail.Visible = !tail.IsZeroApprox();
			if (trail.Visible)
			{
				trail.Position = tail / 2f;
				trail.Basis = new Basis(new Quaternion(Vector3.Up, tail.Normalized()))
					.ScaledLocal(new Vector3(0.7f, tail.Length(), 0.7f));
			}

			// Compensate for distance falloff so the moving pool of light survives the apex.
			float altitude = Mathf.Max(0.8f, shell.Position.Length() - PlanetRadius);
			light.OmniRange = altitude + 2.2f;
			light.LightEnergy = groundEnergy * Mathf.Pow(altitude, attenuation);
		}

		Advance(0f);
		var flight = CreateTween();
		flight.TweenMethod(Callable.From<float>(Advance), 0f, 1f, duration);
		flight.TweenCallback(Callable.From(() =>
		{
			trail.Hide();
			_camera.ShakeImpact(intensity: 0.5f);
			shell.Scale = Vector3.One * 3f;
			light.LightEnergy = 18f;
		}));
		flight.TweenProperty(light, "light_energy", 0f, 0.16);
		flight.Parallel().TweenProperty(shell, "scale", Vector3.One * 0.1f, 0.16);
		flight.TweenCallback(Callable.From(shell.QueueFree));
	}

	private void CreateShell(out MeshInstance3D shell, out MeshInstance3D trail, out OmniLight3D light)
	{
		shell = new MeshInstance3D
		{
			Name = "IncomingOrbitalStrike",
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
		light = new OmniLight3D
		{
			Name = "ShellLight",
			LightColor = new Color(0.58f, 0.79f, 1f),
			LightEnergy = 10.5f,
			OmniRange = 9f,
			OmniAttenuation = 0.8f
		};
		shell.AddChild(light);

		trail = new MeshInstance3D
		{
			Name = "OrbitalTrail",
			Mesh = new CylinderMesh
			{
				Height = 1f,
				BottomRadius = 0.09f,
				TopRadius = 0.01f,
				RadialSegments = 8,
				Rings = 0,
				CapTop = false,
				CapBottom = false
			},
			MaterialOverride = OrbitalTrailMaterial,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		};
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
		CreateShell(out var shell, out var trail, out _);
		shell.Position = surface + normal * OrbitalTrailLength;
		trail.Basis = orientation;
		trail.Position = surface + normal * (OrbitalTrailLength / 2f);
		trail.Scale = new Vector3(1f, OrbitalTrailLength, 1f);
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
			{
				ShowBombardmentImpact(surface + normal * 0.50f);
				SelectNextOrder();
			}
			Refresh();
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

	private void Refresh()
	{
		ClearOrderPreview();
		_targetingBombardment &= _firefight.CanBombard;
		int pending = 0;
		foreach (var (id, presenter) in _units)
		{
			var unit = _firefight.GetUnit(id);
			if (!unit.IsAlive)
			{
				presenter.RemoveUnit();
				_units.Remove(id);
				continue;
			}

			bool showActions = unit.IsFriendly && _firefight.CanEndTurn;
			bool ready = _firefight.NeedsOrders(unit);
			if (ready)
				pending++;
			presenter.Badge.Refresh(new UnitBadge.State(unit.Kind, unit.IsFriendly, unit.Hp,
				showActions ? unit.ActionsRemaining : null, unit.ShotTarget is not null,
				ready, _firefight.SelectedUnit?.Id == id, Skipped: showActions && _firefight.IsSkipped(unit),
				Overwatch: !_firefight.Finished && unit.CanOverwatch));
		}
		if (_generatorBadge is not null)
		{
			if (_firefight.ShieldGenerator.Hp == 0)
			{
				_generator.QueueFree();
				_generatorBadge.QueueFree();
				_generatorBadge = null;
			}
			else
				_generatorBadge.Refresh(new UnitBadge.State(null, false, _firefight.ShieldGenerator.Hp, Actions: null,
					Fired: false, Ready: false, Selected: _inspection == Inspection.ShieldGenerator, Shield: true));
		}
		if (_firefight.Finished)
		{
			ShowActionReport(_firefight);
			return;
		}

		RefreshUnitCard();
		RefreshDeployment();
		UpdateBadgePositions();
		RefreshTiles();
		if (_targetingBombardment)
			_fleetPanel.AddThemeStyleboxOverride("panel", _targetingPanel);
		else
			_fleetPanel.RemoveThemeStyleboxOverride("panel");
		_bombardmentButton.Disabled = _bombardmentIncoming || !_firefight.CanBombard;
		_bombardmentButton.SetPressedNoSignal(_targetingBombardment);
		_bombardmentStatus.Text = _bombardmentIncoming ? "Strike incoming"
			: _targetingBombardment && _firefight.ShieldGenerator.Hp > 0 ? "Select target · Esc to cancel\nCyan tiles shielded"
			: _targetingBombardment ? "Select target · Esc to cancel"
			: _firefight.UnlimitedFleetAbilities ? "Unlimited uses"
			: _firefight.BombardmentUsed ? "Used this turn"
			: $"Available · {Firefight.BombardmentDamage} damage";
		bool canGuide = !_targetingBombardment && !_bombardmentIncoming && _firefight.CanEndTurn;
		RefreshTurnControls(pending, canGuide);
		bool landing = _firefight.LandingZone is null;
		_landingPanel.Visible = landing;
		_requisitionLabel.Visible = _endTurnButton.Visible = _fleetPanel.Visible = !landing;
		_turnLabel.Text = landing ? "Choose a landing zone"
			: _firefight.IsEnemyTurn ? "Enemy Turn"
			: "Your Turn";
		_objectiveLabel.Text = $"Capture all rebel cities ({_firefight.RebelCityCount} remaining)";
		_requisitionLabel.Text = $"◆ Requisition: {_firefight.Requisition} (+{_firefight.RequisitionPerTurn}/turn)";
		_requisitionLabel.TooltipText = $"Fleet income  +{Firefight.FleetRequisition}\n"
			+ $"Cities ({_firefight.ControlledCityCount} × {Firefight.CityRequisition})  +{_firefight.CityIncome}\n"
			+ $"Total  +{_firefight.RequisitionPerTurn} per turn";
	}

	internal void ShowActionReport(Firefight battle)
	{
		var report = GetNode<CanvasLayer>("ActionReport");
		if (report.Visible)
			return;

		// Let the final shot and impact finish behind the report.
		SetProcessInput(false);
		SetProcessUnhandledKeyInput(false);
		SetPhysicsProcess(false);
		_camera.ProcessMode = ProcessModeEnum.Disabled;
		GetNode<CanvasLayer>("BattleHud").Hide();

		var details = report.GetNode<VBoxContainer>("Backdrop/Center/Page/Details");
		var result = details.GetNode<Label>("Result");
		result.Text = battle.Defeated ? "DEFEAT" : "VICTORY";
		result.Modulate = new Color(battle.Defeated ? "ff9279" : "78e6ca");
		details.GetNode<Label>("Dispatch").Text = battle.Defeated
			? "The rebels hold every deployment point. No units remain to testify at the inquiry. Command has been cleared of all charges."
			: "The last rebel unit is gone. In the first free election under Fleet supervision, the planet voted unanimously to cancel all future elections.";
		details.GetNode<Label>("Losses").Text =
			$"Fleet units lost    {battle.FriendlyUnits.Count(unit => !unit.IsAlive)}      /      Rebel units lost    {battle.EnemyUnits.Count(unit => !unit.IsAlive)}";
		report.Show();
		details.GetNode<Button>("Restart").GrabFocus();
	}

	private void ResumeBattle()
	{
		_pauseMenu.Hide();
		ProcessMode = ProcessModeEnum.Inherit;
	}

	private void RestartBattle()
	{
		var error = GetTree().ReloadCurrentScene();
		if (error != Error.Ok)
			GD.PushError($"Could not restart battle ({error}).");
	}

	private void AlignSkipButton()
	{
		_waitButton.GlobalPosition = _skipSlot.GlobalPosition;
		_waitButton.Size = _skipSlot.Size;
	}

	private void RefreshTurnControls(int pending, bool canGuide)
	{
		bool production = _firefight.HasProductionOrder;
		bool atSite = _inspection == Inspection.Site && _firefight.ControlsSite(_siteId);
		bool done = pending == 0 && !production;
		_endTurnButton.Text = pending > 0
			? (pending == 1 ? "1 unit needs orders" : $"{pending} units need orders") + "\nNext Unit (Enter)"
			: done ? "End Turn (Enter)"
			: atSite ? "Choose Production" : "Choose Production (Enter)";
		_endTurnButton.TooltipText = pending > 0 ? "Cycle units without skipping any. Use Space to skip the selected unit." : "";
		_endTurnButton.Disabled = !canGuide;
		_endTurnButton.Modulate = canGuide && done ? new Color("a9ebbf") : Colors.White;
		_fleetReminder.Visible = canGuide && done && _firefight.CanBombard && !_firefight.BombardmentUsed;

		_waitButton.Text = atSite ? "Skip Production (Space)" : "Skip Unit (Space)";
		_waitButton.TooltipText = atSite ? "Select a controlled deployment point to produce later this turn."
			: "Keep AP and overwatch. Select this unit to give orders again this turn.";
		_skipSlot.Visible = _waitButton.Visible = canGuide && (atSite ? production : _firefight.HasOrders(_firefight.SelectedUnit));
	}

	private void RefreshSiteChoices(bool choosing)
	{
		int choices = 0;
		foreach (var (id, button) in _siteChoices)
		{
			bool friendly = _firefight.ControlsSite(id);
			bool selected = _inspection == Inspection.Site && id == _siteId;
			bool available = choosing && _firefight.PreviewDeployment(id) is not null;
			_siteMarkers[id].Refresh(TileView.ControlColor(friendly), available, selected);
			button.Visible = choosing && friendly;
			if (!button.Visible)
				continue;

			choices++;
			button.Disabled = !available;
			button.Modulate = selected ? new Color("ffd171") : Colors.White;
			string site = _firefight.LandingZone.Id == id ? "Landing zone" : "City";
			button.TooltipText = $"{site} · Tile {id}" + (available ? "" : " · No free adjacent land");
		}
		_deploymentSites.Visible = choices > 1;
	}

	private void RefreshDeployment()
	{
		bool showProduction = _inspection == Inspection.Site && _firefight.ControlsSite(_siteId);
		bool choosing = showProduction && !_bombardmentIncoming && _firefight.CanEndTurn && !_firefight.ProductionUsed;
		_arrivalTile = choosing ? _firefight.PreviewDeployment(_siteId) : null;
		RefreshSiteChoices(choosing);

		foreach (var (kind, button) in _produceButtons)
		{
			button.Visible = showProduction;
			button.Disabled = !choosing || !_firefight.CanProduce(_siteId, kind);
			int shortfall = Firefight.GetProductionCost(kind) - _firefight.Requisition;
			button.TooltipText = _arrivalTile is not null && shortfall > 0 ? $"Need {shortfall} more requisition" : "";
		}

		if (_inspection != Inspection.Site)
			return;

		string name = _firefight.LandingZone.Id == _siteId ? "Landing zone" : "City";
		_unitCardTitle.Text = $"{name} · Tile {_siteId}";
		_unitCardHp.Text = !showProduction ? "Enemy controlled"
			: !_firefight.CanEndTurn || _bombardmentIncoming ? "Deployment unavailable"
			: _firefight.ProductionUsed ? "Already deployed this turn"
			: _arrivalTile is null ? "No free deployment tile" : "One unit per turn across all sites";
		_unitCardCombatStats.Visible = _arrivalTile is not null;
		if (_arrivalTile is not null)
			_unitCardCombatStats.Text = $"Arrival · Tile {_arrivalTile.Id}";
	}

	private void RefreshUnitCard()
	{
		_unitCard.Visible = _inspection != Inspection.None;
		if (!_unitCard.Visible)
			return;

		var unit = _inspection == Inspection.Unit ? _firefight.GetUnit(_inspectedUnitId) : null;
		_siteButton.Visible = unit is { IsAlive: true, IsFriendly: true } && _firefight.ControlsSite(unit.Tile.Id);
		if (_inspection == Inspection.Site)
			return;

		int hp = unit?.Hp ?? _firefight.ShieldGenerator.Hp;
		if (hp == 0)
		{
			_inspection = Inspection.None;
			_unitCard.Hide();
			return;
		}
		_unitCardTitle.Text = _inspection == Inspection.ShieldGenerator ? "Shield Generator"
			: UnitNames.GetDisplayName(unit.Kind);
		_unitCardHp.Text = unit is null
			? $"{hp} HP"
			: $"{hp} HP · {unit.ActionsRemaining}/{Firefight.GetUnitActionsPerTurn(unit.Kind)} AP";
		_unitCardCombatStats.Visible = unit is not null || _inspection == Inspection.ShieldGenerator;
		if (_inspection == Inspection.ShieldGenerator)
			_unitCardCombatStats.Text = $"Blocks bombardment · Radius {Firefight.ShieldRadius}";
		if (unit is not null)
			_unitCardCombatStats.Text = $"Range {unit.Range} · Damage {unit.Damage}";
	}

	private void RefreshTiles()
	{
		var reachable = _firefight.GetReachableTiles(out var movementArea);
		_movementBoundary.ClearSurfaces();
		if (!_targetingBombardment && !_bombardmentIncoming)
			UI.MovementBoundary.Draw(_movementBoundary, movementArea);
		foreach (var (id, view) in _tileViews)
		{
			if (_firefight.IsSite(id))
			{
				bool controlled = _firefight.ControlsSite(id);
				view.SetSiteControl(controlled);
				if (_hoveredTileId == id)
					_tileIdentifier.Text = DescribeTile(view.Data);
			}

			if (_firefight.LandingZone is null)
				continue;

			if (_targetingBombardment || _bombardmentIncoming)
			{
				view.InputRayPickable = _targetingBombardment;
				view.SetColor(_targetingBombardment && _firefight.IsShielded(id) ? new Color("23d9ef") : view.BaseColor);
				continue;
			}

			bool friendly = _firefight.FriendlyUnits.Any(unit => unit.Tile.Id == id && _firefight.CanOrder(unit));
			bool target = _firefight.ShotDamageAt(id) > 0;
			view.InputRayPickable = friendly || target || reachable.ContainsKey(id);
			bool selected = friendly && _firefight.SelectedUnit?.Tile.Id == id;
			view.SetColor(_inspection == Inspection.Site && id == _siteId ? new Color("ffd171")
				: _arrivalTile?.Id == id ? new Color("78e6b5")
				: _siteMarkers.TryGetValue(id, out var marker) && marker.Available ? new Color("3484cf")
				: selected ? new Color(0.20f, 0.52f, 0.75f)
				: target ? new Color(0.85f, 0.45f, 0.18f) : view.BaseColor);
		}
	}
}
