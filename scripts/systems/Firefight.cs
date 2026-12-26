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

	public Infantry Friendly { get; private set; } = new(friendlyTile, IsFriendly: true);
	public Infantry Enemy { get; private set; } = new(enemyTile, IsFriendly: false);
	public Base FriendlyBase { get; private set; } = new(friendlyBaseTile);
	public Base EnemyBase { get; private set; } = new(enemyBaseTile);
	public bool FriendlySelected { get; private set; }
	public Tile PlayerShotTarget { get; private set; }
	public bool PlayerHasFired => PlayerShotTarget is not null;
	public bool BombardmentUsed { get; private set; }
	public bool UnlimitedFleetAbilities { get; private set; }
	public int ActionsRemaining { get; private set; } = ActionsPerTurn;
	public bool Finished => FriendlyBase.Hp == 0 || EnemyBase.Hp == 0;
	public bool IsEnemyTurn => _phase != Phase.Player;
	public bool CanEndTurn => !Finished && !IsEnemyTurn;
	public bool CanBombard => CanEndTurn && (UnlimitedFleetAbilities || !BombardmentUsed);
	public bool CanSelectFriendly => Friendly.IsAlive && CanEndTurn && ActionsRemaining > 0;
	public bool EnemyIsTargetable => ExpectedShotDamage > 0;
	public int ExpectedShotDamage => ShotDamageAt(Enemy.Tile.Id);

	public int ShotDamageAt(int tileId)
	{
		if (!FriendlySelected || !CanSelectFriendly || PlayerHasFired || !Friendly.Tile.NeighborIds.Contains(tileId))
			return 0;

		if (tileId == EnemyBase.Tile.Id)
			return Math.Min(ShotDamage, EnemyBase.Hp);

		return tileId == Enemy.Tile.Id ? Math.Min(ShotDamage, Enemy.Hp) : 0;
	}

	public void DeselectFriendly() => FriendlySelected = false;

	public bool ClickTile(int tileId) => ClickTile(tileId, out _);

	public bool ClickTile(int tileId, out Tile arrivalFrom)
	{
		arrivalFrom = null;
		if (!CanSelectFriendly)
			return false;

		if (tileId == Friendly.Tile.Id)
		{
			FriendlySelected = true;
			return true;
		}

		if (tileId == EnemyBase.Tile.Id || (Enemy.IsAlive && tileId == Enemy.Tile.Id))
			return TryPlayerShot(tileId);

		if (!FindMovementRoutes().TryGetValue(tileId, out var route))
			return false;

		arrivalFrom = board[route.Previous];
		Friendly = Friendly with { Tile = board[tileId] };
		SpendActions(route.Cost);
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
		if (!CanSelectFriendly || !FriendlySelected)
			return routes;

		int origin = Friendly.Tile.Id;
		int? occupied = Enemy.IsAlive ? Enemy.Tile.Id : null;
		var frontier = new Queue<int>();
		routes.Add(origin, (0, origin));
		frontier.Enqueue(origin);

		while (frontier.TryDequeue(out var current))
		{
			int nextCost = routes[current].Cost + 1;
			if (nextCost > ActionsRemaining)
				continue;

			foreach (int neighbor in board[current].NeighborIds)
			{
				if (neighbor == occupied || neighbor == FriendlyBase.Tile.Id || neighbor == EnemyBase.Tile.Id)
					continue;

				if (board.TryGetValue(neighbor, out var tile) && tile.IsPassable
					&& routes.TryAdd(neighbor, (nextCost, current)))
					frontier.Enqueue(neighbor);
			}
		}

		routes.Remove(origin);
		return routes;
	}

	public void EnableUnlimitedFleetAbilities() => UnlimitedFleetAbilities = true;

	public bool TryBombard(int tileId)
	{
		if (!CanBombard || !board.ContainsKey(tileId))
			return false;

		BombardmentUsed = true;
		if (Friendly.Tile.Id == tileId)
			Friendly = ApplyDamage(Friendly, BombardmentDamage);
		if (Enemy.Tile.Id == tileId)
			Enemy = ApplyDamage(Enemy, BombardmentDamage);

		if (FriendlyBase.Tile.Id == tileId)
			FriendlyBase = FriendlyBase.TakeDamage(BombardmentDamage);
		if (EnemyBase.Tile.Id == tileId)
			EnemyBase = EnemyBase.TakeDamage(BombardmentDamage);

		if (Finished || !Friendly.IsAlive)
			FriendlySelected = false;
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

		PlayerShotTarget = board[tileId];
		SpendActions(ActionsRemaining);
		return true;
	}

	private void SpendActions(int cost)
	{
		ActionsRemaining -= cost;
		FriendlySelected = CanSelectFriendly;
	}

	public bool TryEndPlayerTurn()
	{
		if (!CanEndTurn)
			return false;

		FriendlySelected = false;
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

		if (Friendly.IsAlive && Enemy.Tile.NeighborIds.Contains(Friendly.Tile.Id))
		{
			target = Friendly.Tile;
			Friendly = ApplyDamage(Friendly, ShotDamage);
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

		PlayerShotTarget = null;
		BombardmentUsed = false;
		ActionsRemaining = ActionsPerTurn;
		_phase = Phase.Player;
	}

	private static Infantry ApplyDamage(Infantry target, int damage) => target with { Hp = Math.Max(0, target.Hp - damage) };

	public sealed record Base(Tile Tile, int Hp = 20)
	{
		public Base TakeDamage(int damage) => this with { Hp = Math.Max(0, Hp - damage) };
	}

	public sealed record Infantry(Tile Tile, bool IsFriendly, int Hp = 10)
	{
		public bool IsAlive => Hp > 0;
	}
}
