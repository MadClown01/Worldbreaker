using System;
using System.Collections.Generic;
using System.Linq;

namespace Worldbreaker.Systems;

public sealed class Firefight(Tile friendlyTile, Tile enemyTile, IReadOnlyDictionary<int, Tile> board,
	Tile friendlyBaseTile, Tile enemyBaseTile, Tile generatorTile = null)
{
	public const int ShieldRadius = 2;
	public const int BombardmentDamage = 7;

	public const int UnitMaxHp = 10;
	public const int BaseMaxHp = 20;
	public const int ActionsPerTurn = 2;
	public const int BaseRequisition = 10;
	public const int CityRequisition = 5;

	private static readonly Dictionary<UnitKind, int> ProductionCosts = new()
	{
		[UnitKind.Infantry] = 10,
		[UnitKind.LineInfantry] = 10,
		[UnitKind.FieldGun] = 30,
		[UnitKind.MediumTank] = 30,
		[UnitKind.Kestrel] = 30
	};

	private enum Phase { Player, EnemyMoving, EnemyAiming, EnemyRecovering }
	private Phase _phase = Phase.Player;
	private bool _openingPlayerTurn = true;
	private Tile _enemyShotTarget;

	private readonly Dictionary<int, Unit> _units = new()
	{
		[0] = new(friendlyTile, isFriendly: true, id: 0),
		[1] = new(enemyTile, isFriendly: false, id: 1)
	};
	private int _nextUnitId = 2;
	private int? _selectedId;
	private readonly HashSet<int> _waitingUnits = new();
	private readonly HashSet<int> _friendlyCities = new();
	private readonly Queue<int> _enemyTurns = new();
	private bool _friendlyProduced;
	private bool _friendlyBaseWaiting;

	public IEnumerable<Unit> FriendlyUnits => _units.Values.Where(unit => unit.IsFriendly);
	public IEnumerable<Unit> EnemyUnits => _units.Values.Where(unit => !unit.IsFriendly);
	public Unit Friendly => _units[0];
	public Unit Enemy => _units[1];
	public Unit SelectedUnit => _selectedId is int id ? _units[id] : null;
	public Unit ActingEnemy => _enemyTurns.TryPeek(out int id) ? _units[id] : null;
	public Unit GetUnit(int id) => _units[id];

	internal Unit AddFriendlyUnit(UnitKind kind, Tile tile) => AddUnit(tile, true, kind);

	internal Unit AddCityGarrison(Tile city) => AddUnit(city, false, UnitKind.LineInfantry);

	private Unit AddUnit(Tile tile, bool friendly, UnitKind kind, int? actionsRemaining = null)
	{
		var unit = new Unit(tile, friendly, kind, _nextUnitId++)
		{
			ActionsRemaining = actionsRemaining ?? GetUnitActionsPerTurn(kind)
		};
		_units.Add(unit.Id, unit);
		CaptureCity(tile, friendly);
		return unit;
	}

	public int Requisition { get; private set; } = BaseRequisition;
	public int ControlledCityCount => _friendlyCities.Count;
	public int CityIncome => CityRequisition * ControlledCityCount;
	public int RequisitionPerTurn => BaseRequisition + CityIncome;
	public bool ControlsCity(int tileId) => _friendlyCities.Contains(tileId);

	private void CaptureCity(Tile tile, bool friendly)
	{
		if (tile.Terrain != TerrainType.City)
			return;

		if (friendly)
			_friendlyCities.Add(tile.Id);
		else
			_friendlyCities.Remove(tile.Id);
	}

	public bool HasProductionOrder => !_friendlyBaseWaiting && CanUseFriendlyProduction
		&& ProductionCosts.Values.Any(cost => Requisition >= cost) && FindSpawnTile(FriendlyBase) is not null;

	private bool CanUseFriendlyProduction => CanEndTurn && !_friendlyProduced;

	public static int GetProductionCost(UnitKind kind) => ProductionCosts[kind];

	public bool CanProduce(UnitKind kind) => CanUseFriendlyProduction
		&& ProductionCosts.TryGetValue(kind, out int cost) && Requisition >= cost
		&& FindSpawnTile(FriendlyBase) is not null;

	public void WaitForProduction()
	{
		if (HasProductionOrder)
			_friendlyBaseWaiting = true;
	}

	public Unit Produce(UnitKind kind)
	{
		if (!CanUseFriendlyProduction || !ProductionCosts.TryGetValue(kind, out int cost) || Requisition < cost)
			return null;

		var unit = ProduceAt(FriendlyBase, kind);
		if (unit is null)
			return null;

		Requisition -= cost;
		_friendlyProduced = true;
		return unit;
	}

	private Unit ProduceAt(Base basis, UnitKind kind)
	{
		var tile = FindSpawnTile(basis);
		return tile is null ? null : AddUnit(tile, basis == FriendlyBase, kind, actionsRemaining: 0);
	}

	private Tile FindSpawnTile(Base basis)
	{
		foreach (int id in basis.Tile.NeighborIds.OrderBy(id => id))
			if (CanTraverse(id, false) && IsUnoccupied(id))
				return board[id];

		return null;
	}

	public Base FriendlyBase { get; private set; } = new(friendlyBaseTile);
	public Base EnemyBase { get; private set; } = new(enemyBaseTile);
	public Base ShieldGenerator { get; private set; } = generatorTile is null ? null : new(generatorTile);

	private bool HasGeneratorAt(int tileId) => ShieldGenerator is { Hp: > 0 } && ShieldGenerator.Tile.Id == tileId;

	public bool IsShielded(int tileId) => ShieldGenerator is { Hp: > 0 }
		&& IsInRange(ShieldGenerator.Tile.Id, tileId, ShieldRadius);
	public bool FriendlySelected => _selectedId.HasValue;
	public bool BombardmentUsed { get; private set; }
	public bool UnlimitedFleetAbilities { get; private set; }
	public bool Finished => FriendlyBase.Hp == 0 || EnemyBase.Hp == 0;
	public bool IsEnemyTurn => _phase != Phase.Player;
	public bool CanEndTurn => !Finished && !IsEnemyTurn;
	public bool CanBombard => CanEndTurn && (UnlimitedFleetAbilities || !BombardmentUsed);

	public bool CanOrder(Unit unit) => CanEndTurn && unit is { IsAlive: true, ActionsRemaining: > 0 };
	public bool EnemyIsTargetable => ExpectedShotDamage > 0;
	public int ExpectedShotDamage => ShotDamageAt(Enemy.Tile.Id);

	public readonly record struct ShotPreview(Unit TargetUnit, int Hp, int Damage)
	{
		public int RemainingHp => Hp - Damage;
	}

	public ShotPreview? PreviewShot(int tileId) => PreviewShot(SelectedUnit, tileId);

	public int ShotDamageAt(int tileId) => ShotDamageAt(SelectedUnit, tileId);

	private int ShotDamageAt(Unit unit, int tileId) => PreviewShot(unit, tileId)?.Damage ?? 0;

	private ShotPreview? PreviewShot(Unit unit, int tileId)
	{
		if (!CanOrder(unit))
			return null;

		var building = tileId == EnemyBase.Tile.Id ? EnemyBase : HasGeneratorAt(tileId) ? ShieldGenerator : null;
		var target = building is null ? EnemyAt(tileId) : null;
		int hp = building?.Hp ?? target?.Hp ?? 0;
		if (hp == 0 || !IsInRange(unit, tileId))
			return null;
		return new ShotPreview(target, hp, Math.Min(unit.Damage, hp));
	}

	public bool HasOrders(Unit unit) => CanOrder(unit)
		&& (EnemyUnits.Any(enemy => ShotDamageAt(unit, enemy.Tile.Id) > 0)
			|| ShotDamageAt(unit, EnemyBase.Tile.Id) > 0
			|| ShieldGenerator is { Hp: > 0 } && ShotDamageAt(unit, ShieldGenerator.Tile.Id) > 0
			|| FindMovementRoutes(unit, unit.ActionsRemaining).Keys.Any(IsUnoccupied));

	public bool IsSkipped(Unit unit) => _waitingUnits.Contains(unit.Id);

	public bool NeedsOrders(Unit unit) => unit.IsFriendly && !IsSkipped(unit) && HasOrders(unit);

	public Unit NextUnit(int? after = null) => FriendlyUnits
		.Where(NeedsOrders)
		.OrderBy(unit => after.HasValue && unit.Id <= after.Value)
		.ThenBy(unit => unit.Id)
		.FirstOrDefault();

	public void WaitSelectedUnit()
	{
		if (!HasOrders(SelectedUnit))
			return;

		_waitingUnits.Add(SelectedUnit.Id);
		DeselectFriendly();
	}

	private bool IsInRange(Unit unit, int target) => IsInRange(unit.Tile.Id, target, unit.Range);

	private bool IsInRange(int origin, int target, int range)
	{
		if (origin == target)
			return true;

		var visited = new HashSet<int> { origin };
		var frontier = new Queue<int>();
		frontier.Enqueue(origin);
		for (int step = 0; step < range && frontier.Count > 0; step++)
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

	public void DeselectFriendly() => _selectedId = null;

	public bool ClickTile(int tileId) => ClickTile(tileId, out _);

	public bool ClickTile(int tileId, out Tile arrivalFrom)
	{
		arrivalFrom = null;
		if (!CanEndTurn)
			return false;

		var unit = FriendlyUnits.FirstOrDefault(unit => unit.IsAlive && unit.Tile.Id == tileId);
		if (unit is not null)
		{
			_selectedId = CanOrder(unit) ? unit.Id : null;
			if (FriendlySelected)
				_waitingUnits.Remove(unit.Id);
			return FriendlySelected;
		}

		if (tileId == EnemyBase.Tile.Id || HasGeneratorAt(tileId) || EnemyAt(tileId) is not null)
			return TryPlayerShot(tileId);

		var move = PreviewMovement(tileId);
		if (move.Path.Count == 0)
			return false;

		arrivalFrom = move.Path[^2];
		SpendActions(ResolveMovement(SelectedUnit, move));
		return true;
	}

	public IReadOnlyDictionary<int, int> GetReachableTiles() => GetReachableTiles(out _);

	public IReadOnlyDictionary<int, int> GetReachableTiles(out IEnumerable<Tile> movementArea)
	{
		var routes = FindMovementRoutes();
		var destinations = routes.Where(entry => IsUnoccupied(entry.Key)).ToDictionary(entry => entry.Key, entry => entry.Value.Cost);
		// Include the origin and occupied crossings so the perimeter has no gaps around units.
		movementArea = destinations.Count == 0 ? [] : routes.Keys.Select(id => board[id]).Append(SelectedUnit.Tile);
		return destinations;
	}

	public sealed record OverwatchShot(Unit Shooter, Tile Target);
	public sealed record Movement(IReadOnlyList<Tile> Path, IReadOnlyList<OverwatchShot> Shots, int IncomingDamage);
	public IReadOnlyList<OverwatchShot> LastMovementShots { get; private set; } = [];

	public IReadOnlyList<Tile> GetMovementPath(int tileId) => PreviewMovement(tileId).Path;

	public Movement PreviewMovement(int tileId)
	{
		var routes = FindMovementRoutes();
		if (!routes.ContainsKey(tileId) || !IsUnoccupied(tileId))
			return new([], [], 0);

		return PlanMovement(SelectedUnit, tileId, routes);
	}

	private Movement PlanMovement(Unit mover, int tileId, Dictionary<int, (int Cost, int Previous)> routes)
	{
		var path = new List<Tile> { board[tileId] };
		while (tileId != mover.Tile.Id)
		{
			tileId = routes[tileId].Previous;
			path.Add(board[tileId]);
		}
		path.Reverse();

		var defenders = (mover.IsFriendly ? EnemyUnits : FriendlyUnits).Where(unit => unit.CanOverwatch);
		var fired = new HashSet<int>();
		var shots = new List<OverwatchShot>();
		int damage = 0;
		for (int i = 1; i < path.Count; i++)
		{
			// All defenders covering the same crossing fire simultaneously.
			foreach (var shooter in defenders)
			{
				if (fired.Contains(shooter.Id) || !IsInRange(shooter, path[i].Id))
					continue;
				// Some starting units deploy inside a garrison's range.
				if (!(_openingPlayerTurn && shooter.IsGarrison) && IsInRange(shooter, path[i - 1].Id))
					continue;
				fired.Add(shooter.Id);
				shots.Add(new(shooter, path[i]));
				damage += shooter.Damage;
			}
			if (damage >= mover.Hp)
			{
				path.RemoveRange(i + 1, path.Count - i - 1);
				break;
			}
		}
		return new(path, shots, Math.Min(mover.Hp, damage));
	}

	private Unit ResolveMovement(Unit mover, Movement move)
	{
		LastMovementShots = move.Shots;
		foreach (var (shooter, target) in move.Shots)
			_units[shooter.Id] = shooter with { ActionsRemaining = 0, ShotTarget = target };

		var result = ApplyDamage(mover, move.IncomingDamage) with
		{
			Tile = move.Path[^1],
			ActionsRemaining = mover.ActionsRemaining - (move.Path.Count - 1)
		};
		if (result.IsAlive)
			CaptureCity(result.Tile, result.IsFriendly);
		return result;
	}

	private Dictionary<int, (int Cost, int Previous)> FindMovementRoutes()
	{
		if (!CanOrder(SelectedUnit))
			return new();

		int origin = SelectedUnit.Tile.Id;
		var routes = FindMovementRoutes(SelectedUnit, SelectedUnit.ActionsRemaining);
		routes.Remove(origin);
		return routes;
	}

	private Dictionary<int, (int Cost, int Previous)> FindMovementRoutes(Unit mover, int budget)
	{
		int origin = mover.Tile.Id;
		var routes = new Dictionary<int, (int Cost, int Previous)>();
		var frontier = new Queue<int>();
		routes.Add(origin, (0, origin));
		frontier.Enqueue(origin);

		while (frontier.TryDequeue(out var current))
		{
			int nextCost = routes[current].Cost + 1;
			if (nextCost > budget)
				continue;

			foreach (int neighbor in board[current].NeighborIds)
			{
				if (CanTraverse(neighbor, mover.Kind == UnitKind.Kestrel) && routes.TryAdd(neighbor, (nextCost, current)))
					frontier.Enqueue(neighbor);
			}
		}

		return routes;
	}

	private bool CanTraverse(int tileId, bool flying) =>
		board.TryGetValue(tileId, out var tile) && (flying || tile.IsPassable)
		&& tileId != FriendlyBase.Tile.Id && tileId != EnemyBase.Tile.Id && !HasGeneratorAt(tileId);

	private bool IsUnoccupied(int tileId) => !_units.Values.Any(unit => unit.IsAlive && unit.Tile.Id == tileId);

	public void EnableUnlimitedFleetAbilities() => UnlimitedFleetAbilities = true;

	public bool TryBombard(int tileId)
	{
		if (!CanBombard || !board.ContainsKey(tileId) || IsShielded(tileId))
			return false;

		BombardmentUsed = true;
		var target = _units.Values.FirstOrDefault(unit => unit.IsAlive && unit.Tile.Id == tileId);
		if (target is not null)
			_units[target.Id] = ApplyDamage(target, BombardmentDamage);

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
		else if (HasGeneratorAt(tileId))
			ShieldGenerator = ShieldGenerator.TakeDamage(damage);
		else
		{
			var enemy = EnemyAt(tileId);
			_units[enemy.Id] = ApplyDamage(enemy, damage);
		}

		SpendActions(SelectedUnit with { ActionsRemaining = 0, ShotTarget = board[tileId] });
		return true;
	}

	private void SpendActions(Unit unit)
	{
		_units[unit.Id] = unit;
		if (!CanOrder(unit))
			DeselectFriendly();
	}

	public bool TryEndPlayerTurn()
	{
		if (!CanEndTurn)
			return false;

		_openingPlayerTurn = false;
		DeselectFriendly();
		foreach (var enemy in EnemyUnits.Where(unit => unit.IsAlive).ToArray())
		{
			_units[enemy.Id] = enemy with { ActionsRemaining = GetUnitActionsPerTurn(enemy.Kind), ShotTarget = null };
			if (!enemy.IsGarrison || FriendlyUnits.Any(unit => unit.IsAlive && IsInRange(enemy, unit.Tile.Id))
				|| IsInRange(enemy, FriendlyBase.Tile.Id))
				_enemyTurns.Enqueue(enemy.Id);
		}
		_phase = _enemyTurns.Count > 0 ? Phase.EnemyMoving : Phase.EnemyRecovering;
		return true;
	}

	public bool MoveEnemy(out Tile arrivalFrom)
	{
		arrivalFrom = null;
		if (Finished || _phase != Phase.EnemyMoving)
			return false;

		_phase = Phase.EnemyAiming;
		_enemyShotTarget = null;
		var enemy = ActingEnemy;

		var routes = FindMovementRoutes(enemy, enemy.IsGarrison ? 0 : int.MaxValue);
		var targets = from unit in FriendlyUnits
					  where unit.IsAlive
					  from route in routes
					  where route.Value.Cost == 0 || IsUnoccupied(route.Key)
					  where IsInRange(enemy with { Tile = board[route.Key] }, unit.Tile.Id)
					  orderby route.Value.Cost, unit.Hp, unit.Tile.Id, route.Key
					  select (Unit: unit, FiringTile: route.Key);
		var (unitTarget, destination) = targets.FirstOrDefault();
		if (unitTarget is null)
		{
			if (IsInRange(enemy, FriendlyBase.Tile.Id))
				_enemyShotTarget = FriendlyBase.Tile;
			return false;
		}

		while (routes[destination].Cost > 0
			&& (routes[destination].Cost > enemy.ActionsRemaining || !IsUnoccupied(destination)))
			destination = routes[destination].Previous;

		var move = PlanMovement(enemy, destination, routes);
		enemy = ResolveMovement(enemy, move);
		_units[enemy.Id] = enemy;
		if (enemy.IsAlive && enemy.ActionsRemaining > 0 && IsInRange(enemy, unitTarget.Tile.Id))
			_enemyShotTarget = unitTarget.Tile;

		if (move.Path.Count == 1)
			return false;

		arrivalFrom = move.Path[^2];
		return true;
	}

	public bool ResolveEnemyAttack() => ResolveEnemyAttack(out _);

	public bool ResolveEnemyAttack(out Tile target)
	{
		target = null;
		// Model-only callers can resolve the turn without presenting the move separately.
		if (_phase == Phase.EnemyMoving)
			MoveEnemy(out _);
		if (Finished || _phase != Phase.EnemyAiming)
			return false;

		int enemyId = _enemyTurns.Dequeue();
		_phase = _enemyTurns.Count > 0 ? Phase.EnemyMoving : Phase.EnemyRecovering;
		if (_enemyShotTarget is null)
			return false;

		target = _enemyShotTarget;
		int damage = _units[enemyId].Damage;
		_units[enemyId] = _units[enemyId] with { ActionsRemaining = 0 };
		if (target == FriendlyBase.Tile)
			FriendlyBase = FriendlyBase.TakeDamage(damage);
		else
		{
			var victim = FriendlyUnits.First(unit => unit.IsAlive && unit.Tile == _enemyShotTarget);
			_units[victim.Id] = ApplyDamage(victim, damage);
		}
		return true;
	}

	public IReadOnlyList<Unit> FinishEnemyTurn()
	{
		if (!IsEnemyTurn || (_phase != Phase.EnemyRecovering && !Finished))
			return [];

		_enemyTurns.Clear();
		var produced = new List<Unit>(2);
		if (!Finished && ProduceAt(EnemyBase, UnitKind.Infantry) is Unit infantry)
		{
			produced.Add(infantry);
			if (ProduceAt(EnemyBase, UnitKind.Militia) is Unit militia)
				produced.Add(militia);
		}

		foreach (var unit in FriendlyUnits.Where(unit => unit.IsAlive).ToArray())
			_units[unit.Id] = unit with { ActionsRemaining = GetUnitActionsPerTurn(unit.Kind), ShotTarget = null };
		_waitingUnits.Clear();
		_friendlyProduced = false;
		_friendlyBaseWaiting = false;
		BombardmentUsed = false;
		if (!Finished)
			Requisition += RequisitionPerTurn;
		_phase = Phase.Player;
		return produced;
	}

	private Unit EnemyAt(int tileId) => EnemyUnits.FirstOrDefault(unit => unit.IsAlive && unit.Tile.Id == tileId);

	private static Unit ApplyDamage(Unit target, int damage) => target with { Hp = Math.Max(0, target.Hp - damage) };

	public sealed record Base(Tile Tile, int Hp = BaseMaxHp)
	{
		public Base TakeDamage(int damage) => this with { Hp = Math.Max(0, Hp - damage) };
	}

	public enum UnitKind { Infantry, FieldGun, MediumTank, Militia, LineInfantry, Kestrel }

	public static int GetUnitMaxHp(UnitKind kind) => kind == UnitKind.MediumTank ? 20 : UnitMaxHp;
	public static int GetUnitActionsPerTurn(UnitKind kind) => kind switch
	{
		UnitKind.Kestrel => 4,
		UnitKind.MediumTank => 3,
		_ => ActionsPerTurn
	};

	public sealed record Unit(Tile Tile, bool IsFriendly, int Hp, UnitKind Kind = UnitKind.Infantry, int Id = 0)
	{
		public Unit(Tile tile, bool isFriendly, UnitKind kind = UnitKind.Infantry, int id = 0)
			: this(tile, isFriendly, GetUnitMaxHp(kind), kind, id)
		{
		}

		public int ActionsRemaining { get; init; } = GetUnitActionsPerTurn(Kind);
		public Tile ShotTarget { get; init; }
		public bool IsAlive => Hp > 0;
		public bool IsGarrison => !IsFriendly && Kind == UnitKind.LineInfantry && Tile.Terrain == TerrainType.City;
		public bool CanOverwatch => IsAlive && ActionsRemaining > 0 && ShotTarget is null;
		public int Damage => Kind is UnitKind.Militia or UnitKind.LineInfantry ? 2 : 3;
		public int Range => Kind switch { UnitKind.FieldGun => 3, UnitKind.Kestrel or UnitKind.MediumTank or UnitKind.LineInfantry => 2, _ => 1 };
	}
}
