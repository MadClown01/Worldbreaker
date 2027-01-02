using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using Worldbreaker.Systems;
using TileView = Worldbreaker.UI.Tile;
using static GdUnit4.Assertions;

namespace Worldbreaker.Tests;

[TestSuite]
public class BattleSelectionTest
{
	[TestCase(true)]
	[TestCase(false)]
	public async Task EscapePausesAndResumesBattle(bool deployed) => await WithBattle(async scene =>
	{
		var menu = scene.GetNode<CanvasLayer>("PauseMenu");
		var buttons = menu.GetNode<VBoxContainer>("Backdrop/Center/Page/Details");
		var resume = buttons.GetNode<Button>("Resume");
		var camera = scene.GetNode<BattleCamera>("Camera3D");
		var tree = scene.GetTree();
		using var escape = new InputEventKey { Keycode = Key.Escape, Pressed = true };
		if (deployed)
		{
			var strike = scene.GetNode<Button>("BattleHud/FleetAbilities/Abilities/BombardmentButton");
			strike.ButtonPressed = true;
			scene.GetViewport().PushInput(escape, true);
			AssertBool(strike.ButtonPressed || menu.Visible).IsFalse();
		}

		scene.GetViewport().PushInput(escape, true);
		await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
		AssertBool(menu.Visible && resume.HasFocus()).IsTrue();
		AssertBool(buttons.GetNode<Button>("Restart").IsVisibleInTree()).IsTrue();
		AssertBool(camera.CanProcess() || scene.CanProcess()).IsFalse();
		AssertBool(resume.CanProcess()).IsTrue();

		if (deployed)
			resume.EmitSignal(BaseButton.SignalName.Pressed);
		else
			scene.GetViewport().PushInput(escape, true);
		await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
		AssertBool(menu.Visible).IsFalse();
		AssertBool(camera.CanProcess() && scene.CanProcess()).IsTrue();
		AssertBool(scene.GetNode<Control>("BattleHud/LandingPanel").Visible).IsEqual(!deployed);
	}, autoDeploy: deployed);

	[TestCase(true)]
	[TestCase(false)]
	public async Task ActionReportShowsOutcomeAndLosses(bool defeated) => await WithBattle(async scene =>
	{
		var report = scene.GetNode<CanvasLayer>("ActionReport");
		AssertBool(report.Visible).IsFalse();
		var zone = new Tile { Id = 0 };
		var rebel = new Tile { Id = 1, NeighborIds = { 0 } };
		var battle = new Firefight(zone, rebel, new Dictionary<int, Tile> { [0] = zone, [1] = rebel }, zone);
		battle.EnableUnlimitedFleetAbilities();
		int target = defeated ? zone.Id : rebel.Id;
		battle.TryBombard(target);
		battle.TryBombard(target);
		if (defeated)
		{
			battle.TryEndPlayerTurn();
			battle.ResolveEnemyAttack();
		}
		AssertBool(battle.Finished).IsTrue();

		((BattleScene)scene).ShowActionReport(battle);
		await scene.ToSignal(scene.GetTree(), SceneTree.SignalName.ProcessFrame);
		AssertBool(report.Visible).IsTrue();
		AssertBool(scene.GetNode<CanvasLayer>("BattleHud").Visible).IsFalse();
		AssertBool(scene.GetNode<BattleCamera>("Camera3D").CanProcess()).IsFalse();
		var details = report.GetNode<VBoxContainer>("Backdrop/Center/Page/Details");
		AssertString(details.GetNode<Label>("Result").Text).IsEqual(defeated ? "DEFEAT" : "VICTORY");
		AssertString(details.GetNode<Label>("Dispatch").Text).IsNotEmpty();
		var losses = details.GetNode<Label>("Losses").Text;
		AssertString(losses).Contains(defeated ? "Fleet units lost    1" : "Fleet units lost    0");
		AssertString(losses).Contains(defeated ? "Rebel units lost    0" : "Rebel units lost    1");
		AssertBool(details.GetNode<Button>("Restart").HasFocus()).IsTrue();
	});

	[TestCase]
	public async Task HoverShowsTileDetailsAndClearsOffMap() => await WithBattle(async scene =>
	{
		var camera = scene.GetNode<BattleCamera>("Camera3D");
		var label = scene.GetNode<Label>("BattleHud/TileIdentifier");
		var tiles = scene.GetChildren().OfType<TileView>().ToArray();
		var forest = tiles.First(tile => tile.Data.HasPineForest && tile.Data.IsPentagon);
		var ocean = tiles.First(tile => tile.Data.Terrain == TerrainType.Ocean && !tile.Data.IsPentagon);
		await Hover(forest);
		AssertBool(label.Visible).IsTrue();
		AssertString(label.Text).IsEqual($"Tile {forest.Data.Id} · Grassland (pine forest)");
		var city = scene.GetNode<TileView>("Tile_30");
		await Hover(city);
		AssertString(label.Text).IsEqual("Tile 30 · City · Enemy controlled\n+5 requisition per turn\nEnd movement here to capture.");
		await scene.ToSignal(scene.GetTree(), SceneTree.SignalName.ProcessFrame);
		await scene.ToSignal(scene.GetTree(), SceneTree.SignalName.ProcessFrame);
		var marker = scene.GetNode<IncomeMarker>("BattleHud/CityMarkers/City_30");
		AssertBool(marker.Visible).IsTrue();
		AssertInt(marker.Income).IsEqual(5);
		AssertBool(marker.FactionColor.R > marker.FactionColor.B).IsTrue();
		AssertBool(marker.MouseFilter == Control.MouseFilterEnum.Ignore).IsTrue();
		var garrison = scene.GetNode<Control>("BattleHud/UnitBadges").GetChildren().OfType<UnitBadge>()
			.Where(badge => badge.Visible && badge.Display.Kind == Firefight.UnitKind.LineInfantry)
			.MinBy(badge => badge.Position.DistanceSquaredTo(marker.Position));
		AssertBool(marker.GetGlobalRect().Intersects(garrison.GetGlobalRect())).IsFalse();
		await MovePointer(marker.GetGlobalRect().GetCenter());
		AssertString(label.Text).Contains("Enemy controlled");
		await Hover(ocean);
		AssertString(label.Text).IsEqual($"Tile {ocean.Data.Id} · Ocean");
		await MovePointer(new Vector2(-1, -1));
		AssertBool(label.Visible).IsFalse();

		async Task Hover(TileView tile)
		{
			camera.FocusOn(scene.GlobalPosition, tile.GlobalBasis * tile.Data.SurfaceNormal);
			await MovePointer(camera.UnprojectPosition(tile.ToGlobal(tile.Data.Center)));
		}

		async Task MovePointer(Vector2 position)
		{
			using var motion = new InputEventMouseMotion { Position = position };
			camera.GetViewport().PushInput(motion, true);
			var tree = scene.GetTree();
			await tree.ToSignal(tree, SceneTree.SignalName.PhysicsFrame);
			await tree.ToSignal(tree, SceneTree.SignalName.PhysicsFrame);
		}
	});

	[TestCase(false)]
	[TestCase(true)]
	public async Task HoverPreviewsShotAndClearsLossOnInspection(bool fieldGun) => await WithBattle(async scene =>
	{
		var camera = scene.GetNode<BattleCamera>("Camera3D");
		var friendly = fieldGun ? (TileView)scene.FindChild("FieldGun", owned: false).GetParent()
			: scene.GetNode<TileView>("Area3D");
		var arrow = scene.GetNode<StrikeArrow>("StrikeArrow");
		var enemy = scene.GetNode<TileView>("EnemyTile");
		var panel = scene.GetNode<AttackPreview>("BattleHud/AttackPreview");
		var badge = scene.GetNode<UnitBadge>("BattleHud/UnitBadges/Unit_1");
		// Put the starting enemy in range without advancing the turn.
		friendly.Data.NeighborIds.Add(enemy.Data.Id);
		await ClickTile(camera, friendly);
		camera.FocusOn(scene.GlobalPosition, enemy.GlobalBasis * enemy.Data.SurfaceNormal);
		using var motion = new InputEventMouseMotion { Position = camera.UnprojectPosition(enemy.ToGlobal(enemy.Data.Center)) };
		camera.GetViewport().PushInput(motion, true);
		var tree = scene.GetTree();
		await tree.ToSignal(tree, SceneTree.SignalName.PhysicsFrame);
		await tree.ToSignal(tree, SceneTree.SignalName.PhysicsFrame);
		AssertBool(panel.Visible).IsTrue();
		AssertBool(arrow.Visible).IsEqual(fieldGun);
		AssertInt(badge.Display.PredictedLoss).IsEqual(3);
		AssertInt(badge.Display.Hp).IsEqual(10);
		await ClickTile(camera, enemy);
		AssertBool(panel.Visible).IsFalse();
		AssertBool(arrow.Visible).IsFalse();
		AssertInt(badge.Display.PredictedLoss).IsEqual(0);
	});

	[TestCase]
	public async Task FieldGunArcClearsGlobeAndStaysFixedAcrossViews() => await WithBattle(scene =>
	{
		var arrow = scene.GetNode<StrikeArrow>("StrikeArrow");
		var camera = scene.GetNode<BattleCamera>("Camera3D");
		var start = new Vector3(-3, 0, 6);
		var target = new Vector3(3, 0, 6);
		var arc = new BallisticArc(start, target);
		arrow.Aim(arc);
		var vertices = arrow.Mesh.GetFaces();
		AssertBool(vertices.Any(v => v.IsEqualApprox(target))).IsTrue();
		AssertBool(vertices.Any(v => Mathf.Abs(v.X) < 0.2f && v.Z > start.Length() + 1f)).IsTrue();
		AssertBool(vertices.All(v => Mathf.Abs(v.Y) < 0.25f)).IsTrue();

		camera.FocusOn(scene.GlobalPosition, Vector3.Right);
		arrow.Aim(arc);
		AssertBool(vertices.SequenceEqual(arrow.Mesh.GetFaces())).IsTrue();
		return Task.CompletedTask;
	});

	[TestCase]
	public async Task FieldGunShellTracksPreviewAndLightsGroundThroughoutFlight() => await WithBattle(async scene =>
	{
		var camera = scene.GetNode<BattleCamera>("Camera3D");
		var gun = (TileView)scene.FindChild("FieldGun", owned: false).GetParent();
		var enemy = scene.GetNode<TileView>("EnemyTile");
		gun.Data.NeighborIds.Add(enemy.Data.Id);
		await ClickTile(camera, gun);
		camera.FocusOn(scene.GlobalPosition, enemy.GlobalBasis * enemy.Data.SurfaceNormal);
		await ClickTile(camera, enemy, MouseButton.Right);

		var shell = scene.GetNode<MeshInstance3D>("FieldGunShell");
		var light = shell.GetNode<OmniLight3D>("ShellLight");
		var trail = shell.GetNode<MeshInstance3D>("FieldGunTrail");
		var arc = new BallisticArc(gun.Data.Center + gun.Data.SurfaceNormal * 0.79f,
			enemy.Data.Center + enemy.Data.SurfaceNormal * UnitPresenter.RifleHeight);
		// Project onto the axis perpendicular to the lift to recover flight progress.
		var up = (arc.Start.Normalized() + arc.Target.Normalized()).Normalized();
		var axis = (arc.Target - arc.Start).Slide(up);
		var tree = scene.GetTree();
		bool passedApex = false;
		bool shookOnImpact = false;
		var origin = new Vector2(camera.HOffset, camera.VOffset);
		for (int i = 0; i < 180 && GodotObject.IsInstanceValid(shell); i++)
		{
			float t = (shell.Position - arc.Start).Dot(axis) / axis.LengthSquared();
			bool shaking = !new Vector2(camera.HOffset, camera.VOffset).IsEqualApprox(origin);
			if (t < 0.999f)
				AssertBool(shaking).IsFalse();
			else
				shookOnImpact |= shaking;
			AssertBool(shell.Position.DistanceTo(arc.PositionAt(t)) < 0.001f).IsTrue();
			if (t > 0.1f && t < 0.9f)
			{
				AssertBool(trail.Visible && light.GlobalPosition.IsEqualApprox(shell.GlobalPosition)).IsTrue();
				float altitude = shell.Position.Length() - camera.PlanetRadius;
				AssertBool(light.OmniRange > altitude + 1f && light.LightEnergy > 0f).IsTrue();
				passedApex |= t > 0.4f && t < 0.6f;
			}
			await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
		}
		AssertBool(passedApex).IsTrue();
		AssertBool(shookOnImpact).IsTrue();
		AssertBool(GodotObject.IsInstanceValid(shell)).IsFalse();
		await tree.ToSignal(tree.CreateTimer(0.5), SceneTreeTimer.SignalName.Timeout);
		AssertBool(new Vector2(camera.HOffset, camera.VOffset).IsEqualApprox(origin)).IsTrue();
	});

	[TestCase]
	public async Task EAndQTiltWithinMiddleDragLimits() => await WithBattle(scene =>
	{
		var camera = scene.GetNode<BattleCamera>("Camera3D");
		var original = camera.GlobalTransform;
		Hold(Key.E, 1);
		AssertBool(Mathf.IsEqualApprox(original.Basis.Z.AngleTo(camera.GlobalBasis.Z), Mathf.DegToRad(75f))).IsTrue();
		Hold(Key.Q, 0.1);
		AssertBool(Mathf.IsEqualApprox(original.Basis.Z.AngleTo(camera.GlobalBasis.Z),
			Mathf.DegToRad(75f) - camera.OrbitSpeed * 0.1f)).IsTrue();
		Hold(Key.Q, 1);
		AssertBool(camera.GlobalTransform.IsEqualApprox(original)).IsTrue();
		return Task.CompletedTask;

		void Hold(Key key, double seconds)
		{
			using var input = new InputEventKey { PhysicalKeycode = key, Pressed = true };
			Input.ParseInputEvent(input);
			Input.FlushBufferedEvents();
			camera._Process(seconds);
			using var release = new InputEventKey { PhysicalKeycode = key, Pressed = false };
			Input.ParseInputEvent(release);
			Input.FlushBufferedEvents();
		}
	});

	[TestCase]
	public async Task MiddleDragTiltsAroundSurfaceAndBackspaceRestoresView() => await WithBattle(scene =>
	{
		var camera = scene.GetNode<BattleCamera>("Camera3D");
		var original = camera.GlobalTransform;
		var normal = original.Basis.Z;
		var focus = scene.GlobalPosition + normal * camera.PlanetRadius;
		camera.Size = 4f;
		int clicks = 0;
		camera.SurfaceClicked += (_, _) => clicks++;

		DragMiddle(camera, 500);
		AssertBool(Mathf.IsEqualApprox(normal.AngleTo(camera.GlobalBasis.Z), Mathf.DegToRad(75f))).IsTrue();
		AssertBool(camera.UnprojectPosition(focus).DistanceTo(camera.GetViewport().GetVisibleRect().GetCenter()) < 0.1f).IsTrue();
		DragMiddle(camera, -500);
		AssertBool(camera.GlobalTransform.IsEqualApprox(original)).IsTrue();
		DragMiddle(camera, 100);
		AssertBool(Mathf.IsEqualApprox(normal.AngleTo(camera.GlobalBasis.Z), 0.4f)).IsTrue();
		using var reset = new InputEventKey { Keycode = Key.Backspace, Pressed = true };
		camera._UnhandledInput(reset);
		AssertBool(camera.GlobalTransform.IsEqualApprox(original)).IsTrue();
		AssertFloat(camera.Size).IsEqual(4f);
		AssertInt(clicks).IsEqual(0);
		return Task.CompletedTask;
	});

	private static void DragMiddle(BattleCamera camera, float pixels)
	{
		using var button = new InputEventMouseButton { ButtonIndex = MouseButton.Middle, Pressed = true };
		using var motion = new InputEventMouseMotion { ScreenRelative = Vector2.Down * pixels };
		camera._UnhandledInput(button);
		camera._Input(motion);
		AssertBool(camera.IsDragging).IsTrue();
		button.Pressed = false;
		camera._Input(button);
		AssertBool(camera.IsDragging).IsFalse();
	}

	[TestCase]
	public async Task LandingPreviewKeepsTerrainAndMatchesDeployment() => await WithBattle(async scene =>
	{
		var camera = scene.GetNode<BattleCamera>("Camera3D");
		var preview = scene.GetNode<Node3D>("LandingPreview");
		var formation = preview.GetNode<Node3D>("Formation");
		var hover = preview.GetNode<MeshInstance3D>("Hover").Mesh;
		var selection = preview.GetNode<MeshInstance3D>("Selection").Mesh;
		var site = scene.GetNode<TileView>("Tile_34");
		var ground = (ShaderMaterial)site.GetNode<MeshInstance3D>("MeshInstance3D").GetActiveMaterial(0);
		AssertBool(ground.GetShaderParameter("highlighted").AsBool()).IsFalse();
		AssertBool(formation.Visible).IsFalse();
		AssertInt(preview.GetNode<MeshInstance3D>("Perimeter").Mesh.GetSurfaceCount()).IsEqual(1);

		using var motion = new InputEventMouseMotion { Position = camera.UnprojectPosition(site.ToGlobal(site.Data.Center)) };
		camera.GetViewport().PushInput(motion, true);
		var tree = scene.GetTree();
		await tree.ToSignal(tree, SceneTree.SignalName.PhysicsFrame);
		await tree.ToSignal(tree, SceneTree.SignalName.PhysicsFrame);
		AssertInt(hover.GetSurfaceCount()).IsEqual(1);
		await ClickTile(camera, site);
		AssertInt(hover.GetSurfaceCount()).IsEqual(0);
		AssertInt(selection.GetSurfaceCount()).IsEqual(1);
		AssertBool(ground.GetShaderParameter("highlighted").AsBool()).IsFalse();
		AssertBool(formation.IsVisibleInTree()).IsTrue();
		AssertInt(formation.FindChildren("*", "Area3D", owned: false).Count).IsEqual(0);
		AssertInt(formation.GetNode<Node3D>("Infantry").GetChildCount()).IsEqual(5);
		var gun = formation.GetNode<Node3D>("FieldGun");
		AssertBool(gun.FindChildren("*", "MeshInstance3D", owned: false).Cast<MeshInstance3D>()
			.All(mesh => mesh.Transparency > 0 && mesh.Transparency < 1)).IsTrue();

		// Choose the tile under the projected gun, then return to the opening site.
		var beacon = formation.GetNode<Node3D>("Beacon");
		var initialBeacon = beacon.Position;
		await ClickTile(camera, scene.GetNode<TileView>("Tile_32"));
		AssertBool(beacon.Position.IsEqualApprox(initialBeacon)).IsFalse();
		var trees = scene.GetNode<MeshInstance3D>("Tile_61/PineCenter");
		await ClickTile(camera, scene.GetNode<TileView>("Area3D"));
		AssertBool(trees.Visible).IsFalse();
		await ClickTile(camera, site);
		AssertBool(trees.Visible).IsTrue();
		var infantryPosition = formation.GetNode<Node3D>("Infantry").GlobalPosition;
		var gunPosition = gun.GlobalPosition;
		var tankPosition = formation.GetNode<Node3D>("Harrow").GlobalPosition;
		scene.GetNode<Button>("BattleHud/LandingPanel/Details/Deploy").EmitSignal(BaseButton.SignalName.Pressed);
		await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
		AssertBool(scene.HasNode("LandingPreview")).IsFalse();
		AssertBool(scene.GetNode<Node3D>("Area3D/InfantrySquad").GlobalPosition.IsEqualApprox(infantryPosition)).IsTrue();
		AssertBool(scene.GetNode<Node3D>("Tile_32/FieldGun").GlobalPosition.IsEqualApprox(gunPosition)).IsTrue();
		AssertBool(scene.GetNode<Node3D>("Tile_35/MediumTank").GlobalPosition.IsEqualApprox(tankPosition)).IsTrue();
	}, autoDeploy: false);

	[TestCase]
	public async Task EveryLandingOptionHasLandRouteToEveryEnemyCity() => await WithBattle(scene =>
	{
		var tiles = scene.GetChildren().OfType<TileView>().ToDictionary(view => view.Data.Id);

		var visited = new HashSet<int>();
		var frontier = new Queue<TileView>();
		var options = tiles.Values.Where(view => view.InputRayPickable).ToArray();
		AssertBool(options.Length > 1).IsTrue();
		frontier.Enqueue(options[0]);
		while (frontier.TryDequeue(out var view))
		{
			if (!view.Data.IsPassable
				|| view.HasNode("ShieldGenerator") || !visited.Add(view.Data.Id))
				continue;
			foreach (int neighbor in view.Data.NeighborIds)
				frontier.Enqueue(tiles[neighbor]);
		}
		foreach (var site in options)
		{
			AssertBool(visited.Contains(site.Data.Id)).IsTrue();
			AssertBool(site.Data.NeighborIds.Any(id => tiles[id].Data.Terrain == TerrainType.City)).IsFalse();
		}
		var cities = tiles.Values.Where(view => view.Data.Terrain == TerrainType.City).ToArray();
		AssertInt(cities.Length).IsEqual(3);
		foreach (var city in cities)
		{
			AssertBool(city.HasNode("InfantrySquad")).IsTrue();
			AssertBool(city.GetNode<MeshInstance3D>("CityCenter").Visible).IsFalse();
			var outline = city.GetNode<MeshInstance3D>("CityOutline");
			var color = ((StandardMaterial3D)outline.MaterialOverride).AlbedoColor;
			AssertBool(color.R > color.B).IsTrue();
			AssertBool(visited.Contains(city.Data.Id)).IsTrue();
		}
		return Task.CompletedTask;
	}, autoDeploy: false);

	[TestCase("", "Assault Infantry", "10 HP · 2/2 AP")]
	[TestCase("LandingZone", "Landing zone · Tile 34", "One unit per turn across all sites")]
	public async Task SelectingAnotherEntityClearsFriendlyOrders(string siteName, string title, string health) =>
		await WithBattle(scene => CheckSelection(scene, siteName, title, health));

	[TestCase]
	public async Task FieldGunSelectionCoversBarrelAndCrew() => await WithBattle(scene =>
	{
		var unit = (Node3D)scene.FindChild("FieldGun", owned: false);
		var hitbox = unit.GetNode<Area3D>("SelectionArea").GetChild<CollisionShape3D>(0);
		var size = ((BoxShape3D)hitbox.Shape).Size;
		var bounds = new Aabb(hitbox.Position - size / 2, size).Grow(0.01f);
		foreach (var path in new[] { "Barrel", "Crew/Gunner", "Crew/Loader" })
		{
			var mesh = unit.GetNode<MeshInstance3D>($"field_gun/{path}");
			var localTransform = unit.GlobalTransform.AffineInverse() * mesh.GlobalTransform;
			AssertBool(bounds.Encloses(localTransform * mesh.GetAabb())).IsTrue();
		}
		return Task.CompletedTask;
	});

	[TestCase("FieldGun", "Range 3 · Damage 3", "10 HP · 2/2 AP")]
	[TestCase("MediumTank", "Range 2 · Damage 3", "20 HP · 3/3 AP")]
	public async Task InspectingSupportUnitShowsItsCombatStats(string nodeName, string expectedStats, string expectedHealthAndAp) => await WithBattle(async scene =>
	{
		var camera = scene.GetNode<BattleCamera>("Camera3D");
		var model = (Node3D)scene.FindChild(nodeName, owned: false);
		camera.FocusOn(scene.GlobalPosition, model.GlobalPosition - scene.GlobalPosition);
		await Click(camera, model.GlobalPosition);
		var combatStats = scene.GetNode<Label>("BattleHud/UnitCard/Details/CombatStats");
		AssertBool(combatStats.IsVisibleInTree()).IsTrue();
		AssertString(combatStats.Text).IsEqual(expectedStats);
		AssertString(scene.GetNode<Label>("BattleHud/UnitCard/Details/Health").Text).IsEqual(expectedHealthAndAp);
	});

	[TestCase]
	public async Task BadgeStaysAboveUnitAtHeadingAndTopEdge() => await WithBattle(async scene =>
	{
		var camera = scene.GetNode<BattleCamera>("Camera3D");
		var anchor = scene.GetNode<Node3D>("Area3D/InfantrySquad").GlobalPosition;
		var badges = scene.GetNode<Control>("BattleHud/UnitBadges");
		var badge = badges.GetChildren().OfType<UnitBadge>().Single(b => b.Display.Selected);
		var heading = scene.GetNode<Label>("BattleHud/TurnLabel").GetRect();
		var tree = scene.GetTree();
		camera.Size = 9;
		camera.FocusOn(scene.GlobalPosition, anchor - scene.GlobalPosition);
		await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
		await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
		var offset = badge.Position - camera.UnprojectPosition(anchor);

		foreach (float top in new[] { heading.Position.Y, -badge.Size.Y / 2 })
		{
			var target = new Vector2(heading.GetCenter().X, top - offset.Y);
			camera.GlobalPosition += anchor - camera.ProjectPosition(target, camera.ToLocal(anchor).Z * -1);
			await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
			AssertBool(badge.Visible).IsTrue();
			AssertBool(Mathf.Abs(badge.Position.Y - top) <= 1).IsTrue();
			AssertBool(badge.GetRect().End.Y < camera.UnprojectPosition(anchor).Y).IsTrue();
		}
	});

	[TestCase(Firefight.UnitKind.Infantry, "ProduceButton", "Assault Infantry")]
	[TestCase(Firefight.UnitKind.LineInfantry, "ProduceLineInfantryButton", "Line Infantry")]
	public async Task WaitingAndProducingInfantryUpdateBadges(Firefight.UnitKind kind, string button, string name) => await WithBattle(async scene =>
	{
		var camera = scene.GetNode<BattleCamera>("Camera3D");
		var hud = scene.GetNode<CanvasLayer>("BattleHud");
		var badges = hud.GetNode<Control>("UnitBadges");
		var requisition = hud.GetNode<Label>("RequisitionLabel");
		AssertString(requisition.TooltipText).IsEqual("Fleet income  +10\nCities (0 × 5)  +0\nTotal  +10 per turn");
		AssertString(requisition.Text).IsEqual("◆ Requisition: 10 (+10/turn)");
		var infantry = badges.GetChildren().OfType<UnitBadge>().Single(b => b.Display.Selected);
		var tank = badges.GetChildren().OfType<UnitBadge>().Single(b => b.Display.Kind == Firefight.UnitKind.MediumTank);
		AssertInt(tank.Display.Hp).IsEqual(20);
		AssertInt(tank.Display.Actions.Value).IsEqual(3);
		hud.GetNode<Button>("WaitButton").EmitSignal(BaseButton.SignalName.Pressed);
		AssertBool(infantry.Display.Selected).IsFalse();
		AssertBool(infantry.Display.Ready).IsFalse();
		AssertBool(infantry.Display.Skipped).IsTrue();
		AssertBool(infantry.Display.Overwatch).IsTrue();
		AssertInt(infantry.Display.Actions.Value).IsEqual(Firefight.ActionsPerTurn);
		AssertBool(badges.GetChildren().OfType<UnitBadge>().Single(b => b.Display.Selected) != infantry).IsTrue();

		var opening = scene.GetNode<TileView>("Area3D");
		await ClickTile(camera, opening);
		AssertBool(infantry.Display.Selected && infantry.Display.Ready && !infantry.Display.Skipped).IsTrue();
		// Move the opening infantry before inspecting production.
		var destination = scene.GetChildren().OfType<TileView>().First(tile =>
			opening.Data.NeighborIds.Contains(tile.Data.Id) && tile.InputRayPickable
			&& !tile.HasNode("MediumTank") && !tile.HasNode("FieldGun") && !tile.HasNode("LandingZone"));
		await ClickTile(camera, destination, MouseButton.Right);
		AssertBool(destination.HasNode("InfantrySquad")).IsTrue();
		await ClickTile(camera, scene.GetNode<TileView>("Tile_34"));
		var produce = hud.GetNode<Button>($"UnitCard/Details/{button}");
		var fieldGun = hud.GetNode<Button>("UnitCard/Details/ProduceFieldGunButton");
		var harrow = hud.GetNode<Button>("UnitCard/Details/ProduceHarrowButton");
		var kestrel = hud.GetNode<Button>("UnitCard/Details/ProduceKestrelButton");
		AssertString(produce.Text).IsEqual($"Produce {name} (10 req)");
		AssertString(fieldGun.Text).IsEqual("Produce Field Gun (30 req)");
		AssertString(harrow.Text).IsEqual("Produce Harrow (30 req)");
		AssertString(kestrel.Text).IsEqual("Produce Kestrel (30 req)");
		AssertBool(kestrel.IsVisibleInTree() && kestrel.Disabled).IsTrue();
		AssertBool(fieldGun.IsVisibleInTree() && fieldGun.Disabled).IsTrue();
		AssertBool(harrow.IsVisibleInTree() && harrow.Disabled).IsTrue();
		AssertBool(produce.IsVisibleInTree() && !produce.Disabled).IsTrue();
		produce.EmitSignal(BaseButton.SignalName.Pressed);
		AssertBool(scene.GetNode<TileView>("Tile_34").HasNode("InfantrySquad")).IsTrue();
		AssertString(requisition.Text).IsEqual("◆ Requisition: 0 (+10/turn)");
		AssertInt(badges.GetChildCount()).IsEqual(9);
		var recruit = badges.GetChildren().OfType<UnitBadge>().Single(b => b.Display.Actions == 0);
		AssertBool(recruit.Display.Overwatch).IsFalse();
		AssertBool(recruit.Display.Kind == kind).IsTrue();
		AssertBool(recruit.LineInfantry is not null && recruit.LineInfantry != recruit.Infantry).IsTrue();
		var squads = scene.FindChildren("InfantrySquad", "Node3D", owned: false);
		var infantrySquads = squads.Where(squad => squad.GetChildren().Any(child => child.SceneFilePath == "res://assets/infantry.glb"));
		AssertInt(infantrySquads.Count()).IsEqual(6);
		AssertBool(recruit.Display.Friendly && !recruit.Display.Ready && !recruit.Display.Fired).IsTrue();
	});

	[TestCase]
	public async Task ProducingKestrelPlacesSelectableModelAboveTile() => await WithBattle(async scene =>
	{
		var camera = scene.GetNode<BattleCamera>("Camera3D");
		var hud = scene.GetNode<CanvasLayer>("BattleHud");
		var opening = scene.GetNode<TileView>("Area3D");
		await ClickTile(camera, opening);
		var destination = scene.GetChildren().OfType<TileView>().First(tile =>
			opening.Data.NeighborIds.Contains(tile.Data.Id) && tile.InputRayPickable
			&& !tile.HasNode("MediumTank") && !tile.HasNode("FieldGun") && !tile.HasNode("LandingZone"));
		await ClickTile(camera, destination, MouseButton.Right);

		var wait = hud.GetNode<Button>("WaitButton");
		var balance = hud.GetNode<Label>("RequisitionLabel");
		var tree = scene.GetTree();
		for (int turn = 0; turn < 2; turn++)
		{
			string previous = balance.Text;
			for (int i = 0; i < 5 && wait.Visible; i++)
				wait.EmitSignal(BaseButton.SignalName.Pressed);
			hud.GetNode<Button>("EndTurnButton").EmitSignal(BaseButton.SignalName.Pressed);
			for (int i = 0; i < 60 && balance.Text == previous; i++)
				await tree.ToSignal(tree.CreateTimer(0.1), SceneTreeTimer.SignalName.Timeout);
		}

		await ClickTile(camera, scene.GetNode<TileView>("Tile_34"));
		var produce = hud.GetNode<Button>("UnitCard/Details/ProduceKestrelButton");
		AssertBool(produce.IsVisibleInTree() && !produce.Disabled).IsTrue();
		produce.EmitSignal(BaseButton.SignalName.Pressed);
		var aircraft = (Node3D)scene.FindChild("Kestrel", owned: false);
		var tile = (TileView)aircraft.GetParent();
		AssertBool((aircraft.Position - tile.Data.Center).Dot(tile.Data.SurfaceNormal) > 1f).IsTrue();
		AssertBool(aircraft.FindChildren("*", "MeshInstance3D", owned: false).Count > 0).IsTrue();
		await Click(camera, aircraft.GlobalPosition);
		AssertString(hud.GetNode<Label>("UnitCard/Details/Title").Text).Contains("Kestrel");
	});

	[TestCase]
	public async Task ProductionShortcutOnlyShowsWhenSiteNeedsSelecting() => await WithBattle(async scene =>
	{
		var camera = scene.GetNode<BattleCamera>("Camera3D");
		var hud = scene.GetNode<CanvasLayer>("BattleHud");
		var next = hud.GetNode<Button>("EndTurnButton");
		var skip = hud.GetNode<Button>("WaitButton");
		var opening = scene.GetNode<TileView>("Area3D");
		var destination = scene.GetChildren().OfType<TileView>().First(tile =>
			opening.Data.NeighborIds.Contains(tile.Data.Id) && tile.InputRayPickable
			&& !tile.HasNode("MediumTank") && !tile.HasNode("FieldGun") && !tile.HasNode("LandingZone"));
		await ClickTile(camera, destination, MouseButton.Right);
		var view = camera.GlobalTransform;
		for (int i = 0; i < 3 && skip.Text == "Skip Unit (Space)"; i++)
			skip.EmitSignal(BaseButton.SignalName.Pressed);

		AssertString(next.Text).IsEqual("Choose Production");
		using var escape = new InputEventKey { Keycode = Key.Escape, Pressed = true };
		scene.GetViewport().PushInput(escape, true);
		AssertString(next.Text).IsEqual("Choose Production (Enter)");
		using var enter = new InputEventKey { Keycode = Key.Enter, Pressed = true };
		scene.GetViewport().PushInput(enter, true);
		AssertString(next.Text).IsEqual("Choose Production");
		AssertBool(camera.GlobalTransform.IsEqualApprox(view)).IsTrue();
	});

	[TestCase]
	public async Task CycleKeepsUnitsPendingAndUnusedFleetDoesNotBlockEndTurn() => await WithBattle(async scene =>
	{
		var hud = scene.GetNode<CanvasLayer>("BattleHud");
		var menu = hud.GetNode<Control>("FleetAbilities");
		var wait = hud.GetNode<Button>("WaitButton");
		var next = hud.GetNode<Button>("EndTurnButton");
		var strike = menu.GetNode<Button>("Abilities/BombardmentButton");
		var card = hud.GetNode<Control>("UnitCard");
		AssertBool(strike.IsVisibleInTree() && !strike.Disabled).IsTrue();
		var reminder = hud.GetNode<Label>("FleetReminder");
		AssertBool(reminder.Visible).IsFalse();
		AssertBool(card.GetGlobalRect().Encloses(wait.GetGlobalRect())).IsTrue();
		AssertString(wait.Text).IsEqual("Skip Unit (Space)");
		for (int i = 0; i < 3; i++)
		{
			next.EmitSignal(BaseButton.SignalName.Pressed);
			AssertString(next.Text).IsEqual("3 units need orders\nNext Unit (Enter)");
		}
		wait.EmitSignal(BaseButton.SignalName.Pressed);
		AssertString(next.Text).IsEqual("2 units need orders\nNext Unit (Enter)");
		wait.EmitSignal(BaseButton.SignalName.Pressed);
		AssertString(next.Text).IsEqual("1 unit needs orders\nNext Unit (Enter)");
		wait.EmitSignal(BaseButton.SignalName.Pressed);
		if (wait.Visible)
		{
			AssertString(next.Text).IsEqual("Choose Production");
			AssertString(wait.Text).IsEqual("Skip Production (Space)");
			wait.EmitSignal(BaseButton.SignalName.Pressed);
		}
		AssertBool(menu.Visible && reminder.Visible).IsTrue();
		AssertBool(card.Visible || wait.Visible).IsFalse();
		AssertString(next.Text).IsEqual("End Turn (Enter)");

		AssertBool(strike.IsVisibleInTree() && !strike.Disabled).IsTrue();
		strike.ButtonPressed = true;
		AssertBool(next.Disabled && !reminder.Visible).IsTrue();
		await ClickTile(scene.GetNode<BattleCamera>("Camera3D"), scene.GetNode<TileView>("Area3D"));
		var tree = scene.GetTree();
		await tree.ToSignal(tree.CreateTimer(0.5), SceneTreeTimer.SignalName.Timeout);
		AssertBool(strike.Disabled && !next.Disabled && !reminder.Visible).IsTrue();
		AssertString(next.Text).IsEqual("End Turn (Enter)");
	});

	[TestCase]
	public async Task EnemyReinforcementsUseSpaceBesideCity() => await WithBattle(async scene =>
	{
		var existing = scene.FindChildren("InfantrySquad", "Node3D", owned: false).ToHashSet();
		var hud = scene.GetNode<CanvasLayer>("BattleHud");
		var badges = hud.GetNode<Control>("UnitBadges");
		var wait = hud.GetNode<Button>("WaitButton");
		for (int i = 0; i < 5 && wait.Visible; i++)
			wait.EmitSignal(BaseButton.SignalName.Pressed);
		hud.GetNode<Button>("EndTurnButton").EmitSignal(BaseButton.SignalName.Pressed);

		var tree = scene.GetTree();
		for (int i = 0; i < 60 && badges.GetChildCount() < 9; i++)
			await tree.ToSignal(tree.CreateTimer(0.1), SceneTreeTimer.SignalName.Timeout);

		var enemies = badges.GetChildren().OfType<UnitBadge>().Where(b => !b.Display.Friendly);
		AssertString(hud.GetNode<Label>("RequisitionLabel").Text).IsEqual("◆ Requisition: 20 (+10/turn)");
		AssertInt(enemies.Count(b => b.Display.Kind == Firefight.UnitKind.Infantry)).IsEqual(2);
		AssertBool(scene.GetNode<TileView>("Tile_30").HasNode("InfantrySquad")).IsTrue();
		AssertInt(badges.GetChildCount()).IsEqual(9);
		var recruit = scene.FindChildren("InfantrySquad", "Node3D", owned: false).Single(node => !existing.Contains(node));
		var spawn = (TileView)recruit.GetParent();
		AssertBool(scene.GetNode<TileView>("Tile_30").Data.NeighborIds.Contains(spawn.Data.Id)).IsTrue();
	});

	[TestCase]
	public async Task CityIsShieldedEvenWithUnlimitedBombardment() => await WithBattle(async scene =>
	{
		var camera = scene.GetNode<BattleCamera>("Camera3D");
		var city = scene.GetNode<TileView>("Tile_30");
		var hud = scene.GetNode<CanvasLayer>("BattleHud");
		var badges = hud.GetNode<Control>("UnitBadges");
		var bombardment = hud.GetNode<Button>("FleetAbilities/Abilities/BombardmentButton");
		var tree = scene.GetTree();
		camera.FocusOn(scene.GlobalPosition, city.Data.SurfaceNormal);
		using var unlimited = new InputEventKey { PhysicalKeycode = Key.Key0, Pressed = true };
		camera.GetViewport().PushInput(unlimited, true);
		AssertString(hud.GetNode<Label>("FleetAbilities/Abilities/BombardmentStatus").Text).IsEqual("Unlimited uses");

		var generator = (Node3D)scene.FindChild("ShieldGenerator", owned: false);
		var tile = (TileView)generator.GetParent();
		AssertInt(tile.Data.Id).IsEqual(28);
		var arrow = scene.GetNode<StrikeArrow>("StrikeArrow");
		bombardment.ButtonPressed = true;
		await HoverTarget(city);
		AssertBool(arrow.Visible).IsFalse();
		await ClickTile(camera, city);
		await tree.ToSignal(tree.CreateTimer(0.5), SceneTreeTimer.SignalName.Timeout);
		AssertBool(bombardment.ButtonPressed).IsTrue();
		bombardment.ButtonPressed = false;
		camera.FocusOn(scene.GlobalPosition, generator.GlobalPosition - scene.GlobalPosition);
		await ClickTile(camera, tile);
		AssertString(hud.GetNode<Label>("UnitCard/Details/Title").Text).IsEqual("Shield Generator");
		AssertBool(badges.GetNode<UnitBadge>("ShieldGeneratorBadge").Display.Selected).IsTrue();

		async Task HoverTarget(TileView target)
		{
			camera.FocusOn(scene.GlobalPosition, target.GlobalBasis * target.Data.SurfaceNormal);
			using var motion = new InputEventMouseMotion { Position = camera.UnprojectPosition(target.ToGlobal(target.Data.Center)) };
			camera.GetViewport().PushInput(motion, true);
			await tree.ToSignal(tree, SceneTree.SignalName.PhysicsFrame);
			await tree.ToSignal(tree, SceneTree.SignalName.PhysicsFrame);
		}
	});

	[TestCase]
	public async Task SwitchingSitesPreviewsActualArrivalAndClearsAfterProduction() => await WithBattle(async scene =>
	{
		var camera = scene.GetNode<BattleCamera>("Camera3D");
		var hud = scene.GetNode<CanvasLayer>("BattleHud");
		var objective = hud.GetNode<Label>("ObjectivePanel/Details/Objective");
		var city = scene.GetNode<TileView>("Tile_62");
		var tree = scene.GetTree();
		using var unlimited = new InputEventKey { PhysicalKeycode = Key.Key0, Pressed = true };
		camera.GetViewport().PushInput(unlimited, true);
		for (int i = 0; i < 2; i++)
		{
			camera.FocusOn(scene.GlobalPosition, city.Data.SurfaceNormal);
			hud.GetNode<Button>("FleetAbilities/Abilities/BombardmentButton").ButtonPressed = true;
			await ClickTile(camera, city);
			await tree.ToSignal(tree.CreateTimer(0.55), SceneTreeTimer.SignalName.Timeout);
		}
		AssertBool(city.HasNode("InfantrySquad")).IsFalse();
		AssertString(objective.Text).IsEqual("Capture all rebel cities (3 remaining)");
		var infantry = scene.GetNode<TileView>("Area3D");
		camera.FocusOn(scene.GlobalPosition, infantry.Data.SurfaceNormal + city.Data.SurfaceNormal);
		await ClickTile(camera, infantry);
		await ClickTile(camera, city, MouseButton.Right);
		AssertBool(city.HasNode("InfantrySquad")).IsTrue();
		AssertString(objective.Text).IsEqual("Capture all rebel cities (2 remaining)");

		var marker = hud.GetNode<IncomeMarker>("CityMarkers/City_62");
		var landing = hud.GetNode<IncomeMarker>("CityMarkers/LandingMarker");
		var title = hud.GetNode<Label>("UnitCard/Details/Title");
		await ClickTile(camera, city);
		AssertString(title.Text).IsEqual("Assault Infantry");
		await ClickTile(camera, city);
		AssertString(title.Text).IsEqual("City · Tile 62");
		AssertBool(marker.Selected).IsTrue();
		await ClickTile(camera, city);
		AssertString(title.Text).IsEqual("Assault Infantry");
		var point = camera.ProjectPosition(marker.GetGlobalRect().GetCenter(), 6);
		await Click(camera, point);
		AssertBool(marker.Available && marker.Selected && landing.Available).IsTrue();
		var choices = hud.GetNode<HBoxContainer>("UnitCard/Details/DeploymentSites");
		AssertBool(choices.IsVisibleInTree()).IsTrue();
		var arrival = hud.GetNode<Label>("Arrival");
		var details = hud.GetNode<Label>("UnitCard/Details/CombatStats");
		AssertString(details.Text).IsEqual("Arrival · Tile 41");
		var view = camera.GlobalTransform;
		choices.GetNode<Button>("Site_34").EmitSignal(BaseButton.SignalName.Pressed);
		AssertBool(landing.Selected && !marker.Selected).IsTrue();
		AssertString(details.Text).IsEqual("Arrival · Tile 34");
		AssertBool(camera.GlobalTransform.IsEqualApprox(view)).IsTrue();
		var zone = scene.GetNode<TileView>("Tile_34");
		camera.FocusOn(scene.GlobalPosition, zone.Data.SurfaceNormal);
		await scene.ToSignal(tree, SceneTree.SignalName.PhysicsFrame);
		AssertBool(arrival.Visible).IsTrue();
		AssertBool(arrival.GetGlobalRect().HasPoint(camera.UnprojectPosition(zone.ToGlobal(zone.Data.Center)))).IsTrue();
		choices.GetNode<Button>("Site_62").EmitSignal(BaseButton.SignalName.Pressed);
		hud.GetNode<Button>("UnitCard/Details/ProduceButton").EmitSignal(BaseButton.SignalName.Pressed);
		AssertBool(scene.GetNode<TileView>("Tile_41").HasNode("InfantrySquad")).IsTrue();
		AssertBool(choices.Visible || arrival.Visible || landing.Available || marker.Available).IsFalse();
	});

	[TestCase]
	public async Task ChooseLandingAndProduceWithUnitOnZone() => await WithBattle(async scene =>
	{
		var camera = scene.GetNode<BattleCamera>("Camera3D");
		var hud = scene.GetNode<CanvasLayer>("BattleHud");
		var title = hud.GetNode<Label>("ObjectivePanel/Details/Title");
		var objective = hud.GetNode<Label>("ObjectivePanel/Details/Objective");
		AssertString(title.Text).IsEqual("Mission Objective:");
		AssertBool(title.GetThemeFontSize("font_size") > objective.GetThemeFontSize("font_size")).IsTrue();
		AssertBool(objective.IsVisibleInTree()).IsTrue();
		AssertString(objective.Text).IsEqual("Capture all rebel cities (3 remaining)");
		var deploy = hud.GetNode<Button>("LandingPanel/Details/Deploy");
		AssertBool(hud.GetNode<Button>("EndTurnButton").Visible).IsFalse();
		var invalid = scene.GetNode<TileView>("Tile_87");
		camera.FocusOn(scene.GlobalPosition, invalid.Data.SurfaceNormal);
		await ClickTile(camera, invalid);
		AssertBool(deploy.Disabled).IsTrue();

		var zone = scene.GetNode<TileView>("Tile_32");
		camera.FocusOn(scene.GlobalPosition, zone.Data.SurfaceNormal);
		await ClickTile(camera, zone);
		AssertBool(deploy.Disabled).IsFalse();
		AssertString(deploy.Text).IsEqual("Deploy (enter)");
		using var enter = new InputEventKey { Keycode = Key.Enter, Pressed = true };
		camera.GetViewport().PushInput(enter, true);
		AssertBool(zone.HasNode("LandingZone") && zone.HasNode("LandingOutline")).IsTrue();
		var marker = hud.GetNode<IncomeMarker>("CityMarkers/LandingMarker");
		AssertInt(marker.Income).IsEqual(0);
		AssertBool(marker.FactionColor.B > marker.FactionColor.R).IsTrue();
		await ClickTile(camera, zone, MouseButton.Right);
		AssertBool(zone.HasNode("InfantrySquad")).IsTrue();
		var cardTitle = hud.GetNode<Label>("UnitCard/Details/Title");
		AssertString(cardTitle.Text).IsEqual("Assault Infantry");
		await ClickTile(camera, zone);
		AssertString(cardTitle.Text).IsEqual("Landing zone · Tile 32");
		AssertBool(marker.Selected).IsTrue();
		var produce = hud.GetNode<Button>("UnitCard/Details/ProduceButton");
		AssertBool(produce.IsVisibleInTree() && !produce.Disabled).IsTrue();
		produce.EmitSignal(BaseButton.SignalName.Pressed);
		AssertBool(scene.GetNode<TileView>("Area3D").HasNode("InfantrySquad")).IsTrue();
	}, autoDeploy: false);

	private static async Task WithBattle(Func<Node3D, Task> check, bool autoDeploy = true)
	{
		// GdUnit invokes C# tests on a worker thread. Scene and viewport operations need the main thread.
		var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		Callable.From(RunOnMainThread).CallDeferred();
		await completion.Task;

		async void RunOnMainThread()
		{
			try
			{
				await RunBattle(check, autoDeploy);
				completion.SetResult();
			}
			catch (Exception exception)
			{
				completion.SetException(exception);
			}
		}
	}

	private static async Task RunBattle(Func<Node3D, Task> check, bool autoDeploy)
	{
		var tree = (SceneTree)Engine.GetMainLoop();
		var viewport = new SubViewport { Size = new Vector2I(1280, 720), OwnWorld3D = true };
		tree.Root.AddChild(viewport);
		try
		{
			var scene = GD.Load<PackedScene>("res://scenes/BattleScene.tscn").Instantiate<Node3D>();
			viewport.AddChild(scene);
			scene.GetNode<AudioStreamPlayer>("ArtilleryAmbience").Stop();
			await tree.ToSignal(tree, SceneTree.SignalName.PhysicsFrame);
			if (autoDeploy)
			{
				var camera = scene.GetNode<BattleCamera>("Camera3D");
				var deploy = scene.GetNode<Button>("BattleHud/LandingPanel/Details/Deploy");
				AssertBool(deploy.IsVisibleInTree() && deploy.Disabled).IsTrue();
				await ClickTile(camera, scene.GetNode<TileView>("Tile_34"));
				AssertBool(deploy.Disabled).IsFalse();
				deploy.EmitSignal(BaseButton.SignalName.Pressed);
				await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
				await tree.ToSignal(tree, SceneTree.SignalName.PhysicsFrame);
				AssertBool(deploy.IsVisibleInTree()).IsFalse();
			}
			await check(scene);
		}
		finally
		{
			viewport.QueueFree();
		}
	}

	private static async Task CheckSelection(Node3D scene, string siteName, string title, string health)
	{
		var camera = scene.GetNode<BattleCamera>("Camera3D");
		camera.Size = 9;
		var startingView = camera.GlobalPosition - scene.GlobalPosition;
		var friendly = scene.GetNode<TileView>("Area3D");
		var enemy = scene.GetNode<TileView>("EnemyTile");
		var zone = (TileView)scene.FindChild("LandingZone", owned: false).GetParent();
		AssertInt(zone.Data.Id).IsEqual(34);
		AssertBool(zone.Data.IsPassable).IsTrue();
		var deployment = new[] { friendly }.Concat(new[] { "FieldGun", "MediumTank" }
			.Select(name => (TileView)scene.FindChild(name, owned: false).GetParent())).ToArray();
		AssertInt(deployment.Select(tile => tile.Data.Id).Distinct().Count()).IsEqual(3);
		AssertBool(deployment.All(tile => tile.Data.IsPassable && zone.Data.NeighborIds.Contains(tile.Data.Id))).IsTrue();
		var card = scene.GetNode<Control>("BattleHud/UnitCard");
		var tree = scene.GetTree();
		await tree.ToSignal(tree, SceneTree.SignalName.PhysicsFrame);

		var badges = scene.GetNode<Control>("BattleHud/UnitBadges").GetChildren().OfType<UnitBadge>().ToArray();
		AssertInt(badges.Length).IsEqual(8);
		var infantry = badges.Single(b => b.Display.Friendly && b.Display.Kind == Firefight.UnitKind.Infantry);
		AssertBool(infantry.Display.Selected && infantry.Display.Ready).IsTrue();
		AssertInt(infantry.Display.Actions.Value).IsEqual(Firefight.ActionsPerTurn);
		var enemies = badges.Where(b => !b.Display.Friendly && b.Display.Kind.HasValue).ToArray();
		AssertBool(enemies.All(b => !b.Display.Actions.HasValue)).IsTrue();
		AssertInt(enemies.Count(b => b.Display.Kind == Firefight.UnitKind.LineInfantry)).IsEqual(3);
		AssertInt(enemies.Count(b => b.Display.Kind == Firefight.UnitKind.LineInfantry && b.Display.Fired)).IsEqual(1);
		AssertInt(infantry.Display.Hp).IsEqual(8);
		AssertBool(badges.All(b => b.Display.Kind.HasValue || b.Display.Shield)).IsTrue();

		await ClickTile(camera, friendly);
		AssertString(card.GetNode<Label>("Details/Title").Text).IsEqual("Assault Infantry");
		var combatStats = card.GetNode<Label>("Details/CombatStats");
		AssertBool(combatStats.IsVisibleInTree()).IsTrue();
		AssertString(combatStats.Text).IsEqual("Range 1 · Damage 3");
		var destination = scene.GetChildren().OfType<TileView>()
			.First(tile => tile != friendly && tile.InputRayPickable && friendly.Data.NeighborIds.Contains(tile.Data.Id)
				&& tile != zone && !deployment.Contains(tile));
		AssertBool(destination.InputRayPickable).IsTrue();

		if (siteName.Length > 0)
		{
			await ClickTile(camera, zone);
		}
		else
		{
			camera.FocusOn(scene.GlobalPosition, enemy.GlobalBasis * enemy.Data.SurfaceNormal);
			await ClickTile(camera, enemy);
		}

		AssertBool(badges.Any(b => b.Display.Kind.HasValue && b.Display.Selected)).IsFalse();
		AssertBool(card.Visible).IsTrue();
		AssertString(card.GetNode<Label>("Details/Title").Text).IsEqual(title);
		AssertString(card.GetNode<Label>("Details/Health").Text).IsEqual(health);
		AssertBool(combatStats.IsVisibleInTree()).IsTrue();
		if (siteName.Length > 0)
			AssertString(combatStats.Text).IsEqual("Arrival · Tile 34");
		AssertBool(destination.InputRayPickable).IsFalse();
		AssertBool(enemy.InputRayPickable).IsFalse();

		camera.FocusOn(scene.GlobalPosition, startingView);
		await ClickTile(camera, destination, MouseButton.Right);
		AssertBool(friendly.HasNode("InfantrySquad")).IsTrue();
		await ClickTile(camera, friendly);
		AssertBool(destination.InputRayPickable).IsTrue();
		AssertBool(infantry.Display.Selected).IsTrue();
		var initialPosition = infantry.Position;
		await ClickTile(camera, destination, MouseButton.Right);
		AssertBool(destination.HasNode("InfantrySquad")).IsTrue();
		AssertBool(infantry.Position != initialPosition).IsTrue();
		AssertInt(infantry.Display.Actions.Value).IsEqual(Firefight.ActionsPerTurn - 1);
		AssertBool(infantry.Display.Fired).IsFalse();
		await ClickTile(camera, destination);
		AssertString(card.GetNode<Label>("Details/Health").Text).IsEqual("8 HP · 1/2 AP");
	}

	private static Task ClickTile(BattleCamera camera, TileView tile, MouseButton button = MouseButton.Left) =>
		Click(camera, tile.ToGlobal(tile.Data.Center), button);

	private static async Task Click(BattleCamera camera, Vector3 point, MouseButton button = MouseButton.Left)
	{
		var viewport = camera.GetViewport();
		var position = camera.UnprojectPosition(point);
		using var press = new InputEventMouseButton { ButtonIndex = button, Position = position, Pressed = true };
		using var release = new InputEventMouseButton { ButtonIndex = button, Position = position, Pressed = false };
		viewport.PushInput(press, true);
		viewport.PushInput(release, true);
		var tree = camera.GetTree();
		await tree.ToSignal(tree, SceneTree.SignalName.PhysicsFrame);
		await tree.ToSignal(tree, SceneTree.SignalName.PhysicsFrame);
	}
}
