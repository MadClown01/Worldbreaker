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
		var city = scene.GetNode<TileView>("Tile_28");
		await Hover(city);
		AssertString(label.Text).IsEqual("Tile 28 · City · Enemy controlled\n+5 requisition per turn\nEnd movement here to capture.");
		await scene.ToSignal(scene.GetTree(), SceneTree.SignalName.ProcessFrame);
		await scene.ToSignal(scene.GetTree(), SceneTree.SignalName.ProcessFrame);
		var marker = scene.GetNode<IncomeMarker>("BattleHud/CityMarkers/City_28");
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
	public async Task StartingInfantryHasLandRouteToEveryEnemyCity() => await WithBattle(scene =>
	{
		var tiles = scene.GetChildren().OfType<TileView>().ToDictionary(view => view.Data.Id);

		var visited = new HashSet<int>();
		var frontier = new Queue<TileView>();
		frontier.Enqueue(scene.GetNode<TileView>("Area3D"));
		while (frontier.TryDequeue(out var view))
		{
			if (!view.Data.IsPassable || view.HasNode("FriendlyBase") || view.HasNode("EnemyBase")
				|| view.HasNode("ShieldGenerator") || !visited.Add(view.Data.Id))
				continue;
			foreach (int neighbor in view.Data.NeighborIds)
				frontier.Enqueue(tiles[neighbor]);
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
	});

	[TestCase("", "Assault Infantry", "10 HP · 2/2 AP")]
	[TestCase("FriendlyBase", "Base", "20 HP")]
	[TestCase("EnemyBase", "Base", "20 HP")]
	public async Task SelectingAnotherEntityClearsFriendlyOrders(string baseName, string title, string health) =>
		await WithBattle(scene => CheckSelection(scene, baseName, title, health));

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
		AssertString(requisition.TooltipText).IsEqual("Base income  +10\nCities (0 × 5)  +0\nTotal  +10 per turn");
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
		// Free a passable tile beside the base for the recruit.
		var destination = scene.GetChildren().OfType<TileView>().First(tile =>
			opening.Data.NeighborIds.Contains(tile.Data.Id) && tile.InputRayPickable
			&& !tile.HasNode("MediumTank") && !tile.HasNode("FieldGun") && !tile.HasNode("FriendlyBase"));
		await ClickTile(camera, destination, MouseButton.Right);
		AssertBool(destination.HasNode("InfantrySquad")).IsTrue();
		var building = (Node3D)scene.FindChild("FriendlyBase", owned: false);
		await Click(camera, building.GetNode<Node3D>("Roof").GlobalPosition);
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
		AssertString(requisition.Text).IsEqual("◆ Requisition: 0 (+10/turn)");
		AssertInt(badges.GetChildCount()).IsEqual(11);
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
			&& !tile.HasNode("MediumTank") && !tile.HasNode("FieldGun") && !tile.HasNode("FriendlyBase"));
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

		var building = scene.FindChild("FriendlyBase", owned: false);
		await Click(camera, building.GetNode<Node3D>("Roof").GlobalPosition);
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
	public async Task ProductionShortcutOnlyShowsWhenBaseNeedsSelecting() => await WithBattle(async scene =>
	{
		var hud = scene.GetNode<CanvasLayer>("BattleHud");
		var next = hud.GetNode<Button>("EndTurnButton");
		var skip = hud.GetNode<Button>("WaitButton");
		var opening = scene.GetNode<TileView>("Area3D");
		var destination = scene.GetChildren().OfType<TileView>().First(tile =>
			opening.Data.NeighborIds.Contains(tile.Data.Id) && tile.InputRayPickable
			&& !tile.HasNode("MediumTank") && !tile.HasNode("FieldGun") && !tile.HasNode("FriendlyBase"));
		await ClickTile(scene.GetNode<BattleCamera>("Camera3D"), destination, MouseButton.Right);
		for (int i = 0; i < 3 && skip.Text == "Skip Unit (Space)"; i++)
			skip.EmitSignal(BaseButton.SignalName.Pressed);

		AssertString(next.Text).IsEqual("Choose Production");
		using var escape = new InputEventKey { Keycode = Key.Escape, Pressed = true };
		scene.GetViewport().PushInput(escape, true);
		AssertString(next.Text).IsEqual("Choose Production (Enter)");
		using var enter = new InputEventKey { Keycode = Key.Enter, Pressed = true };
		scene.GetViewport().PushInput(enter, true);
		AssertString(next.Text).IsEqual("Choose Production");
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

	[TestCase(false)]
	[TestCase(true)]
	public async Task EnemyReinforcementsUseSpaceBesideGarrison(bool extraSpace) => await WithBattle(async scene =>
	{
		// With tile 28 occupied, open a second deployment tile to exercise militia presentation.
		if (extraSpace)
			scene.GetNode<TileView>("Tile_25").Data.Terrain = TerrainType.Grass;

		var hud = scene.GetNode<CanvasLayer>("BattleHud");
		var badges = hud.GetNode<Control>("UnitBadges");
		var wait = hud.GetNode<Button>("WaitButton");
		for (int i = 0; i < 5 && wait.Visible; i++)
			wait.EmitSignal(BaseButton.SignalName.Pressed);
		hud.GetNode<Button>("EndTurnButton").EmitSignal(BaseButton.SignalName.Pressed);

		var tree = scene.GetTree();
		for (int i = 0; i < 60 && badges.GetChildCount() < 11; i++)
			await tree.ToSignal(tree.CreateTimer(0.1), SceneTreeTimer.SignalName.Timeout);

		var enemies = badges.GetChildren().OfType<UnitBadge>().Where(b => !b.Display.Friendly);
		AssertString(hud.GetNode<Label>("RequisitionLabel").Text).IsEqual("◆ Requisition: 20 (+10/turn)");
		AssertInt(enemies.Count(b => b.Display.Kind == Firefight.UnitKind.Infantry)).IsEqual(2);
		AssertBool(scene.GetNode<TileView>("Tile_28").HasNode("InfantrySquad")).IsTrue();
		var militia = enemies.SingleOrDefault(b => b.Display.Kind == Firefight.UnitKind.Militia);
		AssertBool(militia is not null).IsEqual(extraSpace);
		if (!extraSpace)
			return;

		AssertBool(militia.Militia is not null).IsTrue();
		var workers = scene.FindChildren("Soldier*", "Node3D", owned: false)
			.Where(node => node.SceneFilePath == "res://assets/militia.glb").ToArray();
		AssertInt(workers.Length).IsEqual(5);
		AssertBool(workers.All(worker => worker.GetNode<MeshInstance3D>("Rifleman").GetSurfaceOverrideMaterial(1) is not null)).IsTrue();
	});

	[TestCase]
	public async Task BaseBadgeTracksDamageAndDisappearsWhenDestroyed() => await WithBattle(async scene =>
	{
		var camera = scene.GetNode<BattleCamera>("Camera3D");
		var building = (Node3D)scene.FindChild("FriendlyBase", owned: false);
		var roof = building.GetNode<Node3D>("Roof").GlobalPosition;
		var hud = scene.GetNode<CanvasLayer>("BattleHud");
		var badges = hud.GetNode<Control>("UnitBadges");
		var badge = badges.GetNode<UnitBadge>("FriendlyBaseBadge");
		var friendly = badge.GetNode<IncomeMarker>("Income");
		var enemy = badges.GetNode<IncomeMarker>("EnemyBaseBadge/Income");
		AssertInt(friendly.Income).IsEqual(10);
		AssertInt(enemy.Income).IsEqual(10);
		AssertBool(friendly.FactionColor.B > friendly.FactionColor.R).IsTrue();
		AssertBool(enemy.FactionColor.R > enemy.FactionColor.B).IsTrue();
		AssertBool(badges.HasNode("ShieldGeneratorBadge/Income")).IsFalse();
		AssertBool(friendly.GetGlobalRect().Intersects(badge.GetGlobalRect())).IsFalse();
		var bombardment = hud.GetNode<Button>("FleetAbilities/Abilities/BombardmentButton");
		var tree = scene.GetTree();
		camera.FocusOn(scene.GlobalPosition, roof - scene.GlobalPosition);
		using var unlimited = new InputEventKey { PhysicalKeycode = Key.Key0, Pressed = true };
		camera.GetViewport().PushInput(unlimited, true);
		AssertString(hud.GetNode<Label>("FleetAbilities/Abilities/BombardmentStatus").Text).IsEqual("Unlimited uses");

		foreach (int hp in new[] { 13, 6, 0 })
		{
			bombardment.ButtonPressed = true;
			await Click(camera, roof);
			await tree.ToSignal(tree.CreateTimer(0.5), SceneTreeTimer.SignalName.Timeout);
			if (hp > 0)
				AssertInt(badge.Display.Hp).IsEqual(hp);
		}

		AssertBool(badges.HasNode("FriendlyBaseBadge")).IsFalse();
		AssertBool(scene.FindChild("FriendlyBase", owned: false) is null).IsTrue();
		AssertInt(badges.GetNode<UnitBadge>("EnemyBaseBadge").Display.Hp).IsEqual(Firefight.BaseMaxHp);
	});

	[TestCase]
	public async Task EnemyBaseIsShieldedEvenWithUnlimitedBombardment() => await WithBattle(async scene =>
	{
		var camera = scene.GetNode<BattleCamera>("Camera3D");
		var building = (Node3D)scene.FindChild("EnemyBase", owned: false);
		var roof = building.GetNode<Node3D>("Roof").GlobalPosition;
		var hud = scene.GetNode<CanvasLayer>("BattleHud");
		var badges = hud.GetNode<Control>("UnitBadges");
		var badge = badges.GetNode<UnitBadge>("EnemyBaseBadge");
		var bombardment = hud.GetNode<Button>("FleetAbilities/Abilities/BombardmentButton");
		var tree = scene.GetTree();
		camera.FocusOn(scene.GlobalPosition, roof - scene.GlobalPosition);
		using var unlimited = new InputEventKey { PhysicalKeycode = Key.Key0, Pressed = true };
		camera.GetViewport().PushInput(unlimited, true);
		AssertString(hud.GetNode<Label>("FleetAbilities/Abilities/BombardmentStatus").Text).IsEqual("Unlimited uses");

		var generator = (Node3D)scene.FindChild("ShieldGenerator", owned: false);
		var tile = (TileView)generator.GetParent();
		AssertBool(tile.Data.IsPassable && tile.Data.NeighborIds.Contains(30)).IsTrue();
		var arrow = scene.GetNode<StrikeArrow>("StrikeArrow");
		bombardment.ButtonPressed = true;
		await HoverTarget(scene.GetNode<TileView>("Area3D"));
		AssertBool(arrow.Visible).IsFalse();
		await HoverTarget((TileView)building.GetParent());
		AssertBool(arrow.Visible).IsFalse();
		await Click(camera, roof);
		await tree.ToSignal(tree.CreateTimer(0.5), SceneTreeTimer.SignalName.Timeout);
		AssertInt(badge.Display.Hp).IsEqual(Firefight.BaseMaxHp);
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

	private static async Task WithBattle(Func<Node3D, Task> check)
	{
		// GdUnit invokes C# tests on a worker thread. Scene and viewport operations need the main thread.
		var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		Callable.From(RunOnMainThread).CallDeferred();
		await completion.Task;

		async void RunOnMainThread()
		{
			try
			{
				await RunBattle(check);
				completion.SetResult();
			}
			catch (Exception exception)
			{
				completion.SetException(exception);
			}
		}
	}

	private static async Task RunBattle(Func<Node3D, Task> check)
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
			await check(scene);
		}
		finally
		{
			viewport.QueueFree();
		}
	}

	private static async Task CheckSelection(Node3D scene, string baseName, string title, string health)
	{
		var camera = scene.GetNode<BattleCamera>("Camera3D");
		camera.Size = 9;
		var startingView = camera.GlobalPosition - scene.GlobalPosition;
		var friendly = scene.GetNode<TileView>("Area3D");
		var enemy = scene.GetNode<TileView>("EnemyTile");
		var friendlyBase = (TileView)scene.FindChild("FriendlyBase", owned: false).GetParent();
		AssertInt(friendlyBase.Data.Id).IsEqual(34);
		AssertBool(friendlyBase.Data.IsPassable).IsTrue();
		var deployment = new[] { friendly }.Concat(new[] { "FieldGun", "MediumTank" }
			.Select(name => (TileView)scene.FindChild(name, owned: false).GetParent())).ToArray();
		AssertInt(deployment.Select(tile => tile.Data.Id).Distinct().Count()).IsEqual(3);
		AssertBool(deployment.All(tile => tile.Data.IsPassable && friendlyBase.Data.NeighborIds.Contains(tile.Data.Id))).IsTrue();
		var card = scene.GetNode<Control>("BattleHud/UnitCard");
		var tree = scene.GetTree();
		await tree.ToSignal(tree, SceneTree.SignalName.PhysicsFrame);

		var badges = scene.GetNode<Control>("BattleHud/UnitBadges").GetChildren().OfType<UnitBadge>().ToArray();
		AssertInt(badges.Length).IsEqual(10);
		var infantry = badges.Single(b => b.Display.Friendly && b.Display.Kind == Firefight.UnitKind.Infantry);
		AssertBool(infantry.Display.Selected && infantry.Display.Ready).IsTrue();
		AssertInt(infantry.Display.Actions.Value).IsEqual(Firefight.ActionsPerTurn);
		var enemies = badges.Where(b => !b.Display.Friendly && b.Display.Kind.HasValue).ToArray();
		AssertBool(enemies.All(b => !b.Display.Actions.HasValue)).IsTrue();
		AssertInt(enemies.Count(b => b.Display.Kind == Firefight.UnitKind.LineInfantry)).IsEqual(3);
		AssertBool(enemies.Where(b => b.Display.Kind == Firefight.UnitKind.LineInfantry).All(b => b.Display.Overwatch)).IsTrue();
		var baseBadges = badges.Where(b => b.Display.Kind is null && !b.Display.Shield).ToArray();
		AssertInt(baseBadges.Length).IsEqual(2);
		AssertBool(baseBadges.All(b => b.BaseIcon?.ResourcePath == "res://assets/ui/units/base.svg"
			&& b.Display.Hp == Firefight.BaseMaxHp && !b.Display.Actions.HasValue)).IsTrue();

		await ClickTile(camera, friendly);
		AssertString(card.GetNode<Label>("Details/Title").Text).IsEqual("Assault Infantry");
		var combatStats = card.GetNode<Label>("Details/CombatStats");
		AssertBool(combatStats.IsVisibleInTree()).IsTrue();
		AssertString(combatStats.Text).IsEqual("Range 1 · Damage 3");
		var destination = scene.GetChildren().OfType<TileView>()
			.First(tile => tile != friendly && tile.InputRayPickable && friendly.Data.NeighborIds.Contains(tile.Data.Id)
				&& !deployment.Contains(tile));
		AssertBool(destination.InputRayPickable).IsTrue();

		if (baseName.Length > 0)
		{
			var building = (Node3D)scene.FindChild(baseName, owned: false);
			if (baseName == "EnemyBase")
				AssertString(building.GetParent().Name.ToString()).IsEqual("Tile_30");
			camera.FocusOn(scene.GlobalPosition, building.GlobalPosition - scene.GlobalPosition);
			var roof = building.GetNode<Node3D>("Roof").GlobalPosition;
			await Click(camera, roof);
			var badge = baseBadges.Single(b => b.Display.Selected);
			AssertString(badge.Name.ToString()).IsEqual($"{baseName}Badge");
			AssertBool(badge.Visible && badge.GetRect().End.Y < camera.UnprojectPosition(roof).Y).IsTrue();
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
		AssertBool(combatStats.IsVisibleInTree()).IsEqual(baseName.Length == 0);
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
