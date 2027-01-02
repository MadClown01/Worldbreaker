using Godot;
using TileView = Worldbreaker.UI.Tile;

namespace Worldbreaker;

internal sealed class UnitPresenter
{
	private const float ModelScale = 0.56f;
	public const float RifleHeight = 1.41f * ModelScale;
	public Vector3 Anchor => _squad.GlobalPosition;

	// Rear rifles aim between the front soldiers along local +Z.
	private static readonly Vector3[] Formation =
	[
		new(-0.61f, 0, 0.24f), new(0, 0, 0.24f), new(0.61f, 0, 0.24f),
		new(-0.36f, 0, -0.37f), new(0.25f, 0, -0.37f)
	];

	private readonly Node3D[] _soldiers;
	public UnitBadge Badge { get; }
	private readonly Node3D _squad = new() { Name = "InfantrySquad" };
	private readonly float _altitude;
	private TileView _tile;

	public UnitPresenter(PackedScene infantry, TileView tile, bool isFriendly, UnitBadge badge)
	{
		_tile = tile;
		_soldiers = PopulateSquad(_squad, infantry, isFriendly);
		var hitbox = new BoxShape3D { Size = new Vector3(0.57f, 1.07f, 0.58f) };
		var selectionArea = AddSelectionArea();
		foreach (var offset in Formation)
			AddHitbox(selectionArea, hitbox, offset + new Vector3(0, 0.46f, 0.06f));
		Badge = badge;
		Attach(tile);
	}

	internal static Node3D[] PopulateSquad(Node3D squad, PackedScene infantry, bool isFriendly)
	{
		var soldiers = new Node3D[Formation.Length];
		var color = isFriendly ? new Color("4c69a0") : new Color("af5d42");
		StandardMaterial3D faction = null;
		for (int i = 0; i < Formation.Length; i++)
		{
			var soldier = infantry.Instantiate<Node3D>();
			soldier.Name = $"Soldier{i + 1}";
			soldier.Scale = Vector3.One * ModelScale;
			soldiers[i] = soldier;
			var rifleman = soldier.GetNode<MeshInstance3D>("Rifleman");
			if (faction is null)
			{
				faction = (StandardMaterial3D)rifleman.GetActiveMaterial(1).Duplicate();
				faction.AlbedoColor = color;
			}
			rifleman.SetSurfaceOverrideMaterial(1, faction);
			squad.AddChild(soldier);
		}
		return soldiers;
	}

	public UnitPresenter(PackedScene vehicle, TileView tile, string name, Vector3 bounds, UnitBadge badge, float altitude = 0f)
	{
		_altitude = altitude;
		_tile = tile;
		_soldiers = [];
		_squad.Name = name;
		_squad.AddChild(vehicle.Instantiate<Node3D>());
		AddHitbox(AddSelectionArea(), new BoxShape3D { Size = bounds }, altitude > 0 ? Vector3.Zero : Vector3.Up * bounds.Y / 2);
		Badge = badge;
		Attach(tile);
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

	private void Attach(TileView tile)
	{
		tile.AddChild(_squad);
		tile.SetOccupied(true);
		PlaceStartingModel(_squad, _soldiers, tile.Data, _altitude);
	}

	public void MoveTo(TileView tile, Vector3 previousCenter)
	{
		_squad.Reparent(tile, keepGlobalTransform: false);
		_tile.SetOccupied(false);
		_tile = tile;
		_tile.SetOccupied(true);
		Face(tile.Data.Center - previousCenter);
	}

	public void Face(Vector3 direction)
	{
		var normal = _tile.Data.SurfaceNormal;
		_squad.Basis = Basis.LookingAt(direction.Slide(normal), normal, useModelFront: true);
		PlaceOnTile(_squad, _soldiers, _tile.Data, _altitude);
	}

	internal static void PlaceStartingModel(Node3D model, Node3D[] soldiers, Systems.Tile tile, float altitude = 0f)
	{
		model.Basis = new Basis(new Quaternion(Vector3.Up, tile.SurfaceNormal));
		PlaceOnTile(model, soldiers, tile, altitude);
	}

	private static void PlaceOnTile(Node3D model, Node3D[] soldiers, Systems.Tile tile, float altitude)
	{
		model.Position = tile.Center + tile.SurfaceNormal * altitude;
		for (int i = 0; i < soldiers.Length; i++)
		{
			var offset = Formation[i];
			var height = SurfaceHeight(tile, model.Basis * offset);
			soldiers[i].Position = offset + Vector3.Up * height;
		}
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

	public void RemoveUnit()
	{
		_tile.SetOccupied(false);
		_squad.QueueFree();
		Badge.QueueFree();
	}
}
