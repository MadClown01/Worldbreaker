using System;
using System.Collections.Generic;
using System.Linq;

namespace Worldbreaker.Systems;

public sealed class Firefight(Tile friendlyTile, Tile enemyTile, IReadOnlyDictionary<int, Tile> board,
	Tile friendlyBaseTile, Tile enemyBaseTile)
{
	public const int BombardmentDamage = 7;

	private const int ShotDamage = 3;
	private const int ActionsPerTurn = 2;

	private enum Phase { Player, EnemyAiming, EnemyRecovering }
	private Phase _phase = Phase.Player;

	private readonly Dictionary<UnitKind, Unit> _friendlyUnits = new()
	{
		[UnitKind.Infantry] = new(friendlyTile, IsFriendly: true)
	};
	public IEnumerable<Unit> FriendlyUnits => _friendlyUnits.Values;
	public Unit Friendly => _friendlyUnits[UnitKind.Infantry];
	public Unit SelectedUnit => _selectedKind is UnitKind kind ? _friendlyUnits[kind] : null;
	private UnitKind? _selectedKind;
	private readonly HashSet<UnitKind> _waitingUnits = new();

	internal void AddFriendlyUnit(UnitKind kind, Tile tile) =>
		_friendlyUnits.Add(kind, new Unit(tile, IsFriendly: true, Kind: kind));
	public Unit Enemy { get; private set; } = new(enemyTile, IsFriendly: false);
	public Base FriendlyBase { get; private set; } = new(friendlyBaseTile);
	public Base EnemyBase { get; private set; } = new(enemyBaseTile);
	public bool FriendlySelected => _selectedKind.HasValue;
	public bool BombardmentUsed { get; private set; }
	public bool UnlimitedFleetAbilities { get; private set; }
	public bool Finished => FriendlyBase.Hp == 0 || EnemyBase.Hp == 0;
	public bool IsEnemyTurn => _phase != Phase.Player;
	public bool CanEndTurn => !Finished && !IsEnemyTurn;
	public bool CanBombard => CanEndTurn && (UnlimitedFleetAbilities || !BombardmentUsed);
	public bool CanOrder(Unit unit) => CanEndTurn && unit is { IsAlive: true, ActionsRemaining: > 0 };
	public bool EnemyIsTargetable => ExpectedShotDamage > 0;
	public int ExpectedShotDamage => ShotDamageAt(Enemy.Tile.Id);

	public int ShotDamageAt(int tileId) => ShotDamageAt(SelectedUnit, tileId);

	private int ShotDamageAt(Unit unit, int tileId)
	{
		if (!CanOrder(unit))
			return 0;

		int hp = tileId == EnemyBase.Tile.Id ? EnemyBase.Hp : tileId == Enemy.Tile.Id ? Enemy.Hp : 0;
		return hp > 0 && IsInRange(unit, tileId) ? Math.Min(ShotDamage, hp) : 0;
	}

	public bool HasOrders(Unit unit) => CanOrder(unit)
		&& (unit.Tile.NeighborIds.Any(CanMoveInto) || ShotDamageAt(unit, Enemy.Tile.Id) > 0
			|| ShotDamageAt(unit, EnemyBase.Tile.Id) > 0);

	public Unit NextUnit(UnitKind? after = null) => FriendlyUnits
		.Where(unit => !_waitingUnits.Contains(unit.Kind) && HasOrders(unit))
		.OrderBy(unit => after.HasValue && unit.Kind <= after.Value)
		.ThenBy(unit => unit.Kind)
		.FirstOrDefault();

	public void WaitSelectedUnit()
	{
		if (!HasOrders(SelectedUnit))
			return;

		_waitingUnits.Add(SelectedUnit.Kind);
		DeselectFriendly();
	}

	private bool IsInRange(Unit unit, int target)
	{
		var visited = new HashSet<int> { unit.Tile.Id };
		var frontier = new Queue<int>();
		frontier.Enqueue(unit.Tile.Id);
		for (int step = 0; step < unit.Range && frontier.Count > 0; step++)
		{
			int count = frontier.Count;
			for (int i = 0; i < count; i++)
			{
				foreach (int neighbor in board[frontier.Dequeue()].NeighborIds)
				{
					if (neighbor == target)
						return true;
					if (board.ContainsKey(neighbor) && visited.Add(neighbor))
						frontier.Enqueue(neighbor);
				}
			}
		}
		return false;
	}

	public void DeselectFriendly() => _selectedKind = null;

	public bool ClickTile(int tileId) => ClickTile(tileId, out _);

	public bool ClickTile(int tileId, out Tile arrivalFrom)
	{
		arrivalFrom = null;
		if (!CanEndTurn)
			return false;

		var unit = FriendlyUnits.FirstOrDefault(unit => unit.IsAlive && unit.Tile.Id == tileId);
		if (unit is not null)
		{
			_selectedKind = CanOrder(unit) ? unit.Kind : null;
			if (FriendlySelected)
				_waitingUnits.Remove(unit.Kind);
			return FriendlySelected;
		}

		if (tileId == EnemyBase.Tile.Id || (Enemy.IsAlive && tileId == Enemy.Tile.Id))
			return TryPlayerShot(tileId);

		if (!FindMovementRoutes().TryGetValue(tileId, out var route))
			return false;

		arrivalFrom = board[route.Previous];
		SpendActions(SelectedUnit with { Tile = board[tileId], ActionsRemaining = SelectedUnit.ActionsRemaining - route.Cost });
		return true;
	}

	public IReadOnlyDictionary<int, int> GetReachableTiles() =>
		FindMovementRoutes().ToDictionary(entry => entry.Key, entry => entry.Value.Cost);

	public IReadOnlyList<Tile> GetMovementPath(int tileId)
	{
		var routes = FindMovementRoutes();
		if (!routes.ContainsKey(tileId))
			return Array.Empty<Tile>();

		var path = new List<Tile> { board[tileId] };
		while (routes.TryGetValue(tileId, out var route))
		{
			tileId = route.Previous;
			path.Add(board[tileId]);
		}
		path.Reverse();
		return path;
	}

	private Dictionary<int, (int Cost, int Previous)> FindMovementRoutes()
	{
		var routes = new Dictionary<int, (int Cost, int Previous)>();
		if (!CanOrder(SelectedUnit))
			return routes;

		int origin = SelectedUnit.Tile.Id;
		var frontier = new Queue<int>();
		routes.Add(origin, (0, origin));
		frontier.Enqueue(origin);

		while (frontier.TryDequeue(out var current))
		{
			int nextCost = routes[current].Cost + 1;
			if (nextCost > SelectedUnit.ActionsRemaining)
				continue;

			foreach (int neighbor in board[current].NeighborIds)
			{
				if (CanMoveInto(neighbor) && routes.TryAdd(neighbor, (nextCost, current)))
					frontier.Enqueue(neighbor);
			}
		}

		routes.Remove(origin);
		return routes;
	}

	private bool CanMoveInto(int tileId) =>
		board.TryGetValue(tileId, out var tile) && tile.IsPassable
		&& (!Enemy.IsAlive || tileId != Enemy.Tile.Id)
		&& tileId != FriendlyBase.Tile.Id && tileId != EnemyBase.Tile.Id
		&& !FriendlyUnits.Any(unit => unit.IsAlive && unit.Tile.Id == tileId);

	public void EnableUnlimitedFleetAbilities() => UnlimitedFleetAbilities = true;

	public bool TryBombard(int tileId)
	{
		if (!CanBombard || !board.ContainsKey(tileId))
			return false;

		BombardmentUsed = true;
		var friendlyTarget = FriendlyUnits.FirstOrDefault(unit => unit.IsAlive && unit.Tile.Id == tileId);
		if (friendlyTarget is not null)
			_friendlyUnits[friendlyTarget.Kind] = ApplyDamage(friendlyTarget, BombardmentDamage);
		if (Enemy.Tile.Id == tileId)
			Enemy = ApplyDamage(Enemy, BombardmentDamage);

		if (FriendlyBase.Tile.Id == tileId)
			FriendlyBase = FriendlyBase.TakeDamage(BombardmentDamage);
		if (EnemyBase.Tile.Id == tileId)
			EnemyBase = EnemyBase.TakeDamage(BombardmentDamage);

		if (Finished || SelectedUnit is { IsAlive: false })
			DeselectFriendly();
		return true;
	}

	private bool TryPlayerShot(int tileId)
	{
		int damage = ShotDamageAt(tileId);
		if (damage == 0)
			return false;

		if (tileId == EnemyBase.Tile.Id)
			EnemyBase = EnemyBase.TakeDamage(damage);
		else
			Enemy = ApplyDamage(Enemy, damage);

		SpendActions(SelectedUnit with { ActionsRemaining = 0, ShotTarget = board[tileId] });
		return true;
	}

	private void SpendActions(Unit unit)
	{
		_friendlyUnits[unit.Kind] = unit;
		if (!CanOrder(unit))
			DeselectFriendly();
	}

	public bool TryEndPlayerTurn()
	{
		if (!CanEndTurn)
			return false;

		DeselectFriendly();
		_phase = Phase.EnemyAiming;
		return true;
	}

	public bool ResolveEnemyAttack() => ResolveEnemyAttack(out _);

	public bool ResolveEnemyAttack(out Tile target)
	{
		target = null;
		if (_phase != Phase.EnemyAiming)
			return false;

		_phase = Phase.EnemyRecovering;
		if (!Enemy.IsAlive)
			return false;

		var victim = FriendlyUnits.FirstOrDefault(unit => unit.IsAlive && Enemy.Tile.NeighborIds.Contains(unit.Tile.Id));
		if (victim is not null)
		{
			target = victim.Tile;
			_friendlyUnits[victim.Kind] = ApplyDamage(victim, ShotDamage);
		}
		else if (Enemy.Tile.NeighborIds.Contains(FriendlyBase.Tile.Id))
		{
			target = FriendlyBase.Tile;
			FriendlyBase = FriendlyBase.TakeDamage(ShotDamage);
		}
		return target is not null;
	}

	public void FinishEnemyTurn()
	{
		if (_phase != Phase.EnemyRecovering)
			return;

		foreach (var unit in FriendlyUnits.Where(unit => unit.IsAlive).ToArray())
			_friendlyUnits[unit.Kind] = unit with { ActionsRemaining = ActionsPerTurn, ShotTarget = null };
		_waitingUnits.Clear();
		BombardmentUsed = false;
		_phase = Phase.Player;
	}

	private static Unit ApplyDamage(Unit target, int damage) => target with { Hp = Math.Max(0, target.Hp - damage) };

	public sealed record Base(Tile Tile, int Hp = 20)
	{
		public Base TakeDamage(int damage) => this with { Hp = Math.Max(0, Hp - damage) };
	}

	public enum UnitKind { Infantry, FieldGun, MediumTank }

	public sealed record Unit(Tile Tile, bool IsFriendly, int Hp = 10, UnitKind Kind = UnitKind.Infantry)
	{
		public int ActionsRemaining { get; init; } = ActionsPerTurn;
		public Tile ShotTarget { get; init; }
		public bool IsAlive => Hp > 0;
		public int Range => Kind switch { UnitKind.FieldGun => 3, UnitKind.MediumTank => 2, _ => 1 };
		public string Name => Kind switch
		{
			UnitKind.FieldGun => "Field gun",
			UnitKind.MediumTank => "Medium tank",
			_ => IsFriendly ? "Friendly infantry" : "Enemy infantry"
		};
	}
}
