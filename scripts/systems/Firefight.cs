using System;
using System.Collections.Generic;

namespace Worldbreaker.Systems;

public sealed class Firefight(Tile friendlyTile, Tile enemyTile, IReadOnlyDictionary<int, Tile> board)
{
	public const int BombardmentDamage = 7;

	private const int ShotDamage = 3;
	private const int ActionsPerTurn = 2;

	private enum Phase { Player, EnemyAiming, EnemyRecovering }
	private Phase _phase = Phase.Player;

	public Infantry Friendly { get; private set; } = new(friendlyTile, IsFriendly: true);
	public Infantry Enemy { get; private set; } = new(enemyTile, IsFriendly: false);
	public bool FriendlySelected { get; private set; }
	public bool PlayerHasFired { get; private set; }
	public bool BombardmentUsed { get; private set; }
	public bool UnlimitedFleetAbilities { get; private set; }
	public int ActionsRemaining { get; private set; } = ActionsPerTurn;
	public bool Finished => !Friendly.IsAlive || !Enemy.IsAlive;
	public bool IsEnemyTurn => _phase != Phase.Player;
	public bool CanEndTurn => !Finished && !IsEnemyTurn;
	public bool CanBombard => CanEndTurn && (UnlimitedFleetAbilities || !BombardmentUsed);
	public bool CanSelectFriendly => CanEndTurn && ActionsRemaining > 0;
	public bool EnemyIsTargetable => FriendlySelected && CanSelectFriendly && !PlayerHasFired
		&& Friendly.Tile.NeighborIds.Contains(Enemy.Tile.Id);

	public bool ClickTile(int tileId)
	{
		if (!CanSelectFriendly)
			return false;

		if (tileId == Friendly.Tile.Id)
		{
			FriendlySelected = true;
			return true;
		}

		if (tileId == Enemy.Tile.Id)
			return TryPlayerShot();

		if (!GetReachableTiles().TryGetValue(tileId, out var cost))
			return false;

		Friendly = Friendly with { Tile = board[tileId] };
		SpendActions(cost);
		return true;
	}

	public IReadOnlyDictionary<int, int> GetReachableTiles()
	{
		var costs = new Dictionary<int, int>();
		if (!CanSelectFriendly || !FriendlySelected)
			return costs;

		int origin = Friendly.Tile.Id;
		int occupied = Enemy.Tile.Id;
		var frontier = new Queue<int>();
		costs.Add(origin, 0);
		frontier.Enqueue(origin);

		while (frontier.TryDequeue(out var current))
		{
			int nextCost = costs[current] + 1;
			if (nextCost > ActionsRemaining)
				continue;

			foreach (int neighbor in board[current].NeighborIds)
			{
				if (neighbor != occupied && board.TryGetValue(neighbor, out var tile) && tile.IsPassable
					&& costs.TryAdd(neighbor, nextCost))
					frontier.Enqueue(neighbor);
			}
		}

		costs.Remove(origin);
		return costs;
	}

	public void EnableUnlimitedFleetAbilities() => UnlimitedFleetAbilities = true;

	public bool TryBombard(int tileId)
	{
		if (!CanBombard || !board.ContainsKey(tileId))
			return false;

		BombardmentUsed = true;
		if (Friendly.Tile.Id == tileId)
			Friendly = ApplyDamage(Friendly, BombardmentDamage);
		else if (Enemy.Tile.Id == tileId)
			Enemy = ApplyDamage(Enemy, BombardmentDamage);

		if (Finished)
			FriendlySelected = false;
		return true;
	}

	private bool TryPlayerShot()
	{
		if (!EnemyIsTargetable)
			return false;

		Enemy = ApplyDamage(Enemy, ShotDamage);
		PlayerHasFired = true;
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

	public bool ResolveEnemyAttack()
	{
		if (_phase != Phase.EnemyAiming)
			return false;

		_phase = Phase.EnemyRecovering;
		if (!Enemy.Tile.NeighborIds.Contains(Friendly.Tile.Id))
			return false;

		Friendly = ApplyDamage(Friendly, ShotDamage);
		return true;
	}

	public void FinishEnemyTurn()
	{
		if (_phase != Phase.EnemyRecovering)
			return;

		PlayerHasFired = false;
		BombardmentUsed = false;
		ActionsRemaining = ActionsPerTurn;
		_phase = Phase.Player;
	}

	private static Infantry ApplyDamage(Infantry target, int damage) => target with { Hp = Math.Max(0, target.Hp - damage) };

	public sealed record Infantry(Tile Tile, bool IsFriendly, int Hp = 10)
	{
		public bool IsAlive => Hp > 0;
	}
}
