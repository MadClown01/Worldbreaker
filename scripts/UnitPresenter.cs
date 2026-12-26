using Godot;
using TileView = Worldbreaker.UI.Tile;

namespace Worldbreaker;

internal sealed class UnitPresenter
{
	private const float ModelScale = 0.56f;
	public const float RifleHeight = 1.41f * ModelScale;
	public const float LabelHeight = 1.79f * ModelScale + 0.4f;

	// Rear rifles aim between the front soldiers along local +Z.
	private static readonly Vector3[] Formation =
	[
		new(-0.61f, 0, 0.24f), new(0, 0, 0.24f), new(0.61f, 0, 0.24f),
		new(-0.36f, 0, -0.37f), new(0.25f, 0, -0.37f)
	];

	private readonly Node3D[] _soldiers = new Node3D[Formation.Length];
	private readonly Label3D _label;
	private Node3D _squad = new() { Name = "InfantrySquad" };
	private TileView _tile;

	public UnitPresenter(PackedScene infantry, TileView tile, bool isFriendly)
	{
		_tile = tile;
		var color = isFriendly ? new Color("4c69a0") : new Color("af5d42");
		StandardMaterial3D faction = null;
		for (int i = 0; i < Formation.Length; i++)
		{
			var soldier = infantry.Instantiate<Node3D>();
			soldier.Name = $"Soldier{i + 1}";
			soldier.Scale = Vector3.One * ModelScale;
			_soldiers[i] = soldier;
			var rifleman = soldier.GetNode<MeshInstance3D>("Rifleman");
			if (faction is null)
			{
				faction = (StandardMaterial3D)rifleman.GetActiveMaterial(1).Duplicate();
				faction.AlbedoColor = color;
			}
			rifleman.SetSurfaceOverrideMaterial(1, faction);
			_squad.AddChild(soldier);
		}

		var hitbox = new BoxShape3D { Size = new Vector3(0.57f, 1.07f, 0.58f) };
		var selectionArea = AddSelectionArea();
		foreach (var offset in Formation)
			AddHitbox(selectionArea, hitbox, offset + new Vector3(0, 0.46f, 0.06f));
		_label = Attach(tile);
	}

	public UnitPresenter(PackedScene vehicle, TileView tile, string name, Vector3 bounds)
	{
		_tile = tile;
		_soldiers = [];
		_squad.Name = name;
		_squad.AddChild(vehicle.Instantiate<Node3D>());
		AddHitbox(AddSelectionArea(), new BoxShape3D { Size = bounds }, Vector3.Up * bounds.Y / 2);
		_label = Attach(tile);
	}

	private Area3D AddSelectionArea()
	{
		var selectionArea = new Area3D
		{
			Name = "SelectionArea",
			CollisionLayer = TileView.EntityPickingLayer,
			CollisionMask = 0,
			Monitoring = false,
			Monitorable = false
		};
		_squad.AddChild(selectionArea);
		return selectionArea;
	}

	private static void AddHitbox(Area3D area, BoxShape3D shape, Vector3 position) =>
		area.AddChild(new CollisionShape3D { Shape = shape, Position = position });

	private Label3D Attach(TileView tile)
	{
		tile.AddChild(_squad);

		var label = new Label3D
		{
			Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
			FontSize = 48,
			PixelSize = 0.0045f
		};
		tile.AddChild(label);
		_squad.Basis = new Basis(new Quaternion(Vector3.Up, tile.Data.SurfaceNormal));
		PlaceOnTile();
		label.Position = tile.Data.Center + tile.Data.SurfaceNormal * LabelHeight;
		return label;
	}

	public void Refresh(bool isAlive, string label)
	{
		if (!isAlive)
		{
			RemoveUnit();
			return;
		}

		_label.Text = label;
	}

	public void MoveTo(TileView tile, Vector3 previousCenter)
	{
		_squad.Reparent(tile, keepGlobalTransform: false);
		_label.Reparent(tile, keepGlobalTransform: false);
		_tile = tile;
		Face(tile.Data.Center - previousCenter);
	}

	public void Face(Vector3 direction)
	{
		var normal = _tile.Data.SurfaceNormal;
		_squad.Basis = Basis.LookingAt(direction.Slide(normal), normal, useModelFront: true);
		PlaceOnTile();
	}

	private void PlaceOnTile()
	{
		var normal = _tile.Data.SurfaceNormal;
		var center = _tile.Data.Center;
		_squad.Position = center;
		for (int i = 0; i < _soldiers.Length; i++)
		{
			var offset = Formation[i];
			var height = SurfaceHeight(_tile.Data, _squad.Basis * offset);
			_soldiers[i].Position = offset + Vector3.Up * height;
		}
		if (_label is not null)
			_label.Position = center + normal * LabelHeight;
	}

	// Match the triangle fan used by Tile.BuildMesh, including on pentagons.
	private static float SurfaceHeight(Systems.Tile tile, Vector3 offset)
	{
		var normal = tile.SurfaceNormal;
		var corners = tile.Vertices;
		for (int i = 0; i < corners.Count; i++)
		{
			var a = corners[i] - tile.Center;
			var b = corners[(i + 1) % corners.Count] - tile.Center;
			var hit = Geometry3D.RayIntersectsTriangle(offset + normal, -normal, Vector3.Zero, a, b);
			if (hit.VariantType == Variant.Type.Vector3)
				return hit.AsVector3().Dot(normal);
		}
		return 0f;
	}

	private void RemoveUnit()
	{
		if (_squad is null)
			return;

		_squad.QueueFree();
		_squad = null;
		_label.QueueFree();
	}
}
