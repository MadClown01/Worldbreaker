using System;
using System.Collections.Generic;
using System.Linq;

namespace Worldbreaker.Systems;

public sealed class Firefight(Tile enemyTile, IReadOnlyDictionary<int, Tile> board, Tile generatorTile = null)
{
	public const int ShieldRadius = 2;
	public const int BombardmentDamage = 7;

	public const int UnitMaxHp = 10;
	public const int GeneratorMaxHp = 20;
	public const int ActionsPerTurn = 2;
	public const int FleetRequisition = 10;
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
		[1] = new(enemyTile, isFriendly: false, id: 1)
	};
	private int _nextUnitId = 2;
	private int? _selectedId;
	private readonly HashSet<int> _waitingUnits = new();
	private readonly HashSet<int> _friendlySites = new();
	private readonly Tile[] _cities = board.Values.Where(tile => tile.Terrain == TerrainType.City).OrderBy(tile => tile.Id).ToArray();
	private int _enemyRequisition;
	private readonly Queue<int> _enemyTurns = new();
	private bool _productionSkipped;

	internal Firefight(Tile friendlyTile, Tile enemyTile, IReadOnlyDictionary<int, Tile> board,
		Tile landingZone, Tile generatorTile = null) : this(enemyTile, board, generatorTile)
	{
		PlaceLandingForce(landingZone, friendlyTile);
	}

	public Tile LandingZone { get; private set; }

	public IReadOnlyList<Tile> LandingFormation(Tile site)
	{
		if (LandingZone is not null || !board.TryGetValue(site.Id, out var tile) || tile != site || !CanLandOn(site)
			|| site.NeighborIds.Any(id => board[id].Terrain == TerrainType.City))
			return [];

		var formation = site.NeighborIds.Order().Select(id => board[id]).Where(CanLandOn).Take(3).ToArray();
		return formation.Length == 3 ? formation : [];
	}

	private bool CanLandOn(Tile tile) => tile.IsPassable && tile.Terrain != TerrainType.City
		&& !HasGeneratorAt(tile.Id) && IsUnoccupied(tile.Id);

	public bool TryLand(Tile site)
	{
		var formation = LandingFormation(site);
		if (formation.Count == 0)
			return false;

		PlaceLandingForce(site, formation[0]);
		AddFriendlyUnit(UnitKind.FieldGun, formation[1]);
		AddFriendlyUnit(UnitKind.MediumTank, formation[2]);
		var shots = new List<OverwatchShot>();
		foreach (var unit in FriendlyUnits.OrderBy(unit => unit.Id).ToArray())
			ResolveDeployment(unit, shots);
		LastDeploymentShots = shots;
		return true;
	}

	private void PlaceLandingForce(Tile site, Tile infantry)
	{
		LandingZone = site;
		_friendlySites.Add(site.Id);
		_units.Add(0, new Unit(infantry, isFriendly: true, id: 0));
	}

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
		CaptureSite(tile, friendly);
		return unit;
	}

	public bool ProductionUsed { get; private set; }
	public int Requisition { get; private set; } = FleetRequisition;
	public int ControlledCityCount => _cities.Count(city => ControlsSite(city.Id));
	public int RebelCityCount => _cities.Length - ControlledCityCount;
	public int CityIncome => CityRequisition * ControlledCityCount;
	public int RequisitionPerTurn => FleetRequisition + CityIncome;
	public bool IsSite(int id) => LandingZone?.Id == id || board[id].Terrain == TerrainType.City;
	public bool ControlsSite(int id) => _friendlySites.Contains(id);

	private IEnumerable<Tile> Sites(bool friendly)
	{
		if (LandingZone is not null && ControlsSite(LandingZone.Id) == friendly)
			yield return LandingZone;
		foreach (var city in _cities)
			if (ControlsSite(city.Id) == friendly)
				yield return city;
	}

	private void CaptureSite(Tile tile, bool friendly)
	{
		if (!IsSite(tile.Id))
			return;

		if (friendly)
			_friendlySites.Add(tile.Id);
		else
			_friendlySites.Remove(tile.Id);
	}

	public Tile ProductionSite => _productionSkipped ? null
		: Sites(true).FirstOrDefault(site => PreviewDeployment(site.Id) is not null);

	public bool HasProductionOrder => ProductionSite is not null;

	public static int GetProductionCost(UnitKind kind) => ProductionCosts[kind];

	// All unit types use the same arrival tile, including aircraft.
	public Tile PreviewDeployment(int siteId) => CanEndTurn && !ProductionUsed && ControlsSite(siteId)
		&& ProductionCosts.Values.Any(cost => Requisition >= cost) ? FindSpawnTile(board[siteId]) : null;

	public bool CanProduce(int siteId, UnitKind kind) => ProductionCosts.TryGetValue(kind, out int cost)
		&& Requisition >= cost && PreviewDeployment(siteId) is not null;

	public void WaitForProduction()
	{
		if (HasProductionOrder)
			_productionSkipped = true;
	}

	public Unit Produce(int siteId, UnitKind kind)
	{
		if (!CanProduce(siteId, kind))
			return null;

		var unit = ProduceAt(board[siteId], kind);
		Requisition -= GetProductionCost(kind);
		ProductionUsed = true;
		return unit;
	}

	private Unit ProduceAt(Tile site, UnitKind kind)
	{
		var tile = FindSpawnTile(site);
		if (tile is null)
			return null;

		var shots = new List<OverwatchShot>();
		var unit = ResolveDeployment(AddUnit(tile, ControlsSite(site.Id), kind, actionsRemaining: 0), shots);
		LastDeploymentShots = shots;
		return unit;
	}

	private Tile FindSpawnTile(Tile site)
	{
		if (CanTraverse(site.Id, false) && IsUnoccupied(site.Id))
			return site;

		foreach (int id in site.NeighborIds.Order())
			if (CanTraverse(id, false) && IsUnoccupied(id)
				&& (!IsSite(id) || ControlsSite(id) == ControlsSite(site.Id)))
				return board[id];

		return null;
	}

	public Generator ShieldGenerator { get; private set; } = generatorTile is null ? null : new(generatorTile);

	private bool HasGeneratorAt(int tileId) => ShieldGenerator is { Hp: > 0 } && ShieldGenerator.Tile.Id == tileId;

	public bool IsShielded(int tileId) => ShieldGenerator is { Hp: > 0 }
		&& IsInRange(ShieldGenerator.Tile.Id, tileId, ShieldRadius);
	public bool FriendlySelected => _selectedId.HasValue;
	public bool BombardmentUsed { get; private set; }
	public bool UnlimitedFleetAbilities { get; private set; }
	public bool Defeated => LandingZone is not null && _friendlySites.Count == 0 && !FriendlyUnits.Any(unit => unit.IsAlive);
	public bool Finished => Defeated || (LandingZone is not null && !EnemyUnits.Any(unit => unit.IsAlive) && !Sites(false).Any());
	public bool IsEnemyTurn => _phase != Phase.Player;
	public bool CanEndTurn => LandingZone is not null && !Finished && !IsEnemyTurn;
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

		var building = HasGeneratorAt(tileId) ? ShieldGenerator : null;
		var target = building is null ? EnemyAt(tileId) : null;
		int hp = building?.Hp ?? target?.Hp ?? 0;
		if (hp == 0 || !IsInRange(unit, tileId))
			return null;
		return new ShotPreview(target, hp, Math.Min(unit.Damage, hp));
	}

	public bool HasOrders(Unit unit) => CanOrder(unit)
		&& (EnemyUnits.Any(enemy => ShotDamageAt(unit, enemy.Tile.Id) > 0)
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

		if (HasGeneratorAt(tileId) || EnemyAt(tileId) is not null)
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
	public IReadOnlyList<OverwatchShot> LastDeploymentShots { get; private set; } = [];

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

		var fired = new HashSet<int>();
		var shots = new List<OverwatchShot>();
		int damage = 0;
		for (int i = 1; i < path.Count; i++)
		{
			// All defenders covering the same crossing fire simultaneously.
			foreach (var shot in GetOverwatchShots(mover, path[i], path[i - 1]))
			{
				if (!fired.Add(shot.Shooter.Id))
					continue;
				shots.Add(shot);
				damage += shot.Shooter.Damage;
			}
			if (damage >= mover.Hp)
			{
				path.RemoveRange(i + 1, path.Count - i - 1);
				break;
			}
		}
		return new(path, shots, Math.Min(mover.Hp, damage));
	}

	private IEnumerable<OverwatchShot> GetOverwatchShots(Unit mover, Tile target, Tile previous = null)
	{
		var defenders = mover.IsFriendly ? EnemyUnits : FriendlyUnits;
		foreach (var shooter in defenders)
		{
			if (!shooter.CanOverwatch || !IsInRange(shooter, target.Id))
				continue;
			// A deployment has no previous tile. Opening garrisons can also fire on movement within range.
			if (previous is not null && !(_openingPlayerTurn && shooter.IsGarrison) && IsInRange(shooter, previous.Id))
				continue;
			yield return new(shooter, target);
		}
	}

	private Unit ResolveDeployment(Unit unit, List<OverwatchShot> shots)
	{
		var volley = GetOverwatchShots(unit, unit.Tile).ToArray();
		shots.AddRange(volley);
		unit = ResolveOverwatch(unit, volley);
		_units[unit.Id] = unit;
		return unit;
	}

	private Unit ResolveOverwatch(Unit mover, IReadOnlyList<OverwatchShot> shots)
	{
		foreach (var (shooter, target) in shots)
			_units[shooter.Id] = shooter with { ActionsRemaining = 0, ShotTarget = target };
		return ApplyDamage(mover, shots.Sum(shot => shot.Shooter.Damage));
	}

	private Unit ResolveMovement(Unit mover, Movement move)
	{
		LastMovementShots = move.Shots;
		var result = ResolveOverwatch(mover, move.Shots) with
		{
			Tile = move.Path[^1],
			ActionsRemaining = mover.ActionsRemaining - (move.Path.Count - 1)
		};
		if (result.IsAlive)
			CaptureSite(result.Tile, result.IsFriendly);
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
		&& !HasGeneratorAt(tileId);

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

		if (Finished || SelectedUnit is { IsAlive: false })
			DeselectFriendly();
		return true;
	}

	private bool TryPlayerShot(int tileId)
	{
		int damage = ShotDamageAt(tileId);
		if (damage == 0)
			return false;

		if (HasGeneratorAt(tileId))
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
		_enemyRequisition += FleetRequisition + CityRequisition * RebelCityCount;
		DeselectFriendly();
		foreach (var enemy in EnemyUnits.Where(unit => unit.IsAlive).ToArray())
		{
			_units[enemy.Id] = enemy with { ActionsRemaining = GetUnitActionsPerTurn(enemy.Kind), ShotTarget = null };
			if (!enemy.IsGarrison || FriendlyUnits.Any(unit => unit.IsAlive && IsInRange(enemy, unit.Tile.Id)))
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
			// Without a reachable defender, advance on an undefended deployment point.
			var site = Sites(true).Where(site => routes.ContainsKey(site.Id) && IsUnoccupied(site.Id))
				.OrderBy(site => routes[site.Id].Cost).FirstOrDefault();
			if (site is null)
				return false;
			destination = site.Id;
		}

		while (routes[destination].Cost > 0
			&& (routes[destination].Cost > enemy.ActionsRemaining || !IsUnoccupied(destination)))
			destination = routes[destination].Previous;

		var move = PlanMovement(enemy, destination, routes);
		enemy = ResolveMovement(enemy, move);
		_units[enemy.Id] = enemy;
		if (unitTarget is not null && enemy.IsAlive && enemy.ActionsRemaining > 0 && IsInRange(enemy, unitTarget.Tile.Id))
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
		var victim = FriendlyUnits.First(unit => unit.IsAlive && unit.Tile == _enemyShotTarget);
		_units[victim.Id] = ApplyDamage(victim, damage);
		return true;
	}

	public IReadOnlyList<Unit> FinishEnemyTurn()
	{
		if (!IsEnemyTurn || (_phase != Phase.EnemyRecovering && !Finished))
			return [];

		_enemyTurns.Clear();
		var produced = new List<Unit>(1);
		const UnitKind recruit = UnitKind.Infantry;
		if (!Finished && _enemyRequisition >= GetProductionCost(recruit))
		{
			foreach (var site in Sites(false))
			{
				if (ProduceAt(site, recruit) is not Unit infantry)
					continue;

				produced.Add(infantry);
				_enemyRequisition -= GetProductionCost(recruit);
				break;
			}
		}

		foreach (var unit in FriendlyUnits.Where(unit => unit.IsAlive).ToArray())
			_units[unit.Id] = unit with { ActionsRemaining = GetUnitActionsPerTurn(unit.Kind), ShotTarget = null };
		_waitingUnits.Clear();
		ProductionUsed = false;
		_productionSkipped = false;
		BombardmentUsed = false;
		if (!Finished)
			Requisition += RequisitionPerTurn;
		_phase = Phase.Player;
		return produced;
	}

	private Unit EnemyAt(int tileId) => EnemyUnits.FirstOrDefault(unit => unit.IsAlive && unit.Tile.Id == tileId);

	private static Unit ApplyDamage(Unit target, int damage) => target with { Hp = Math.Max(0, target.Hp - damage) };

	public sealed record Generator(Tile Tile, int Hp = GeneratorMaxHp)
	{
		public Generator TakeDamage(int damage) => this with { Hp = Math.Max(0, Hp - damage) };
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
