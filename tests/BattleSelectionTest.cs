using System;
using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using TileView = Worldbreaker.UI.Tile;
using static GdUnit4.Assertions;

namespace Worldbreaker.Tests;

[TestSuite]
public class BattleSelectionTest
{
	[TestCase("", "Enemy infantry", "10 HP")]
	[TestCase("FriendlyBase", "Friendly base", "20 HP")]
	[TestCase("EnemyBase", "Enemy base", "20 HP")]
	public async Task SelectingAnotherEntityClearsFriendlyOrders(string baseName, string title, string health)
	{
		// GdUnit invokes C# tests on a worker thread. Scene and viewport operations need the main thread.
		var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		Callable.From(RunOnMainThread).CallDeferred();
		await completion.Task;

		async void RunOnMainThread()
		{
			try
			{
				await CheckSelection(baseName, title, health);
				completion.SetResult();
			}
			catch (Exception exception)
			{
				completion.SetException(exception);
			}
		}
	}

	private static async Task CheckSelection(string baseName, string title, string health)
	{
		var tree = (SceneTree)Engine.GetMainLoop();
		var viewport = new SubViewport { Size = new Vector2I(1280, 720), OwnWorld3D = true };
		tree.Root.AddChild(viewport);
		try
		{
			var scene = GD.Load<PackedScene>("res://scenes/BattleScene.tscn").Instantiate<Node3D>();
			viewport.AddChild(scene);
			await CheckSelection(scene, baseName, title, health);
		}
		finally
		{
			viewport.QueueFree();
		}
	}

	private static async Task CheckSelection(Node3D scene, string baseName, string title, string health)
	{
		scene.GetNode<AudioStreamPlayer>("ArtilleryAmbience").Stop();
		var camera = scene.GetNode<BattleCamera>("Camera3D");
		camera.Size = 9;
		var startingView = camera.GlobalPosition - scene.GlobalPosition;
		var friendly = scene.GetNode<TileView>("Area3D");
		var enemy = scene.GetNode<TileView>("EnemyTile");
		var friendlyBase = (TileView)scene.FindChild("FriendlyBase", owned: false).GetParent();
		var deployment = new[] { friendly }.Concat(new[] { "FieldGun", "MediumTank" }
			.Select(name => (TileView)scene.FindChild(name, owned: false).GetParent())).ToArray();
		AssertInt(deployment.Select(tile => tile.Data.Id).Distinct().Count()).IsEqual(3);
		AssertBool(deployment.All(tile => tile.Data.IsPassable && friendlyBase.Data.NeighborIds.Contains(tile.Data.Id))).IsTrue();
		var card = scene.GetNode<Control>("BattleHud/UnitCard");
		var tree = scene.GetTree();
		await tree.ToSignal(tree, SceneTree.SignalName.PhysicsFrame);

		await ClickTile(camera, friendly);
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
			await Click(camera, building.GetNode<Node3D>("Roof").GlobalPosition);
		}
		else
		{
			camera.FocusOn(scene.GlobalPosition, enemy.GlobalBasis * enemy.Data.SurfaceNormal);
			await ClickTile(camera, enemy);
		}

		AssertBool(card.Visible).IsTrue();
		AssertString(card.GetNode<Label>("Details/Title").Text).IsEqual(title);
		AssertString(card.GetNode<Label>("Details/Health").Text).IsEqual(health);
		AssertBool(destination.InputRayPickable).IsFalse();
		AssertBool(enemy.InputRayPickable).IsFalse();

		camera.FocusOn(scene.GlobalPosition, startingView);
		await ClickTile(camera, destination, MouseButton.Right);
		AssertBool(friendly.HasNode("InfantrySquad")).IsTrue();
		await ClickTile(camera, friendly);
		AssertBool(destination.InputRayPickable).IsTrue();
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
