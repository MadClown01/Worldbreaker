using System;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using TileView = Worldbreaker.UI.Tile;
using static GdUnit4.Assertions;

namespace Worldbreaker.Tests;

[TestSuite]
public class BattleSelectionTest
{
	[TestCase(false, "Enemy infantry", "10 HP")]
	[TestCase(true, "Friendly base", "20 HP")]
	public async Task SelectingAnotherEntityClearsFriendlyOrders(bool selectBase, string title, string health)
	{
		// GdUnit invokes C# tests on a worker thread. Scene and viewport operations need the main thread.
		var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		Callable.From(RunOnMainThread).CallDeferred();
		await completion.Task;

		async void RunOnMainThread()
		{
			try
			{
				await CheckSelection(selectBase, title, health);
				completion.SetResult();
			}
			catch (Exception exception)
			{
				completion.SetException(exception);
			}
		}
	}

	private static async Task CheckSelection(bool selectBase, string title, string health)
	{
		var tree = (SceneTree)Engine.GetMainLoop();
		var viewport = new SubViewport { Size = new Vector2I(1280, 720), OwnWorld3D = true };
		tree.Root.AddChild(viewport);
		try
		{
			var scene = GD.Load<PackedScene>("res://scenes/BattleScene.tscn").Instantiate<Node3D>();
			viewport.AddChild(scene);
			await CheckSelection(scene, selectBase, title, health);
		}
		finally
		{
			viewport.QueueFree();
		}
	}

	private static async Task CheckSelection(Node3D scene, bool selectBase, string title, string health)
	{
		scene.GetNode<AudioStreamPlayer>("ArtilleryAmbience").Stop();
		var camera = scene.GetNode<BattleCamera>("Camera3D");
		camera.Size = 9;
		var startingView = camera.GlobalPosition - scene.GlobalPosition;
		var friendly = scene.GetNode<TileView>("Area3D");
		var enemy = scene.GetNode<TileView>("EnemyTile");
		var destination = scene.GetNode<TileView>("Tile_0");
		var card = scene.GetNode<Control>("BattleHud/UnitCard");
		var tree = scene.GetTree();
		await tree.ToSignal(tree, SceneTree.SignalName.PhysicsFrame);

		await ClickTile(camera, friendly);
		AssertBool(destination.InputRayPickable).IsTrue();
		AssertBool(enemy.InputRayPickable).IsTrue();

		if (selectBase)
		{
			var building = (Node3D)scene.FindChild("FriendlyBase", owned: false);
			camera.FocusOn(scene.GlobalPosition, building.GlobalPosition - scene.GlobalPosition);
			await Click(camera, building.GetNode<Node3D>("Roof").GlobalPosition);
		}
		else
		{
			await ClickTile(camera, enemy);
		}

		AssertBool(card.Visible).IsTrue();
		AssertString(card.GetNode<Label>("Details/Title").Text).IsEqual(title);
		AssertString(card.GetNode<Label>("Details/Health").Text).IsEqual(health);
		AssertBool(destination.InputRayPickable).IsFalse();
		AssertBool(enemy.InputRayPickable).IsFalse();

		camera.FocusOn(scene.GlobalPosition, startingView);
		await ClickTile(camera, enemy, MouseButton.Right);
		await ClickTile(camera, enemy);
		AssertString(card.GetNode<Label>("Details/Health").Text).IsEqual("10 HP");
		await ClickTile(camera, friendly);
		AssertBool(destination.InputRayPickable).IsTrue();
		AssertBool(enemy.InputRayPickable).IsTrue();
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
