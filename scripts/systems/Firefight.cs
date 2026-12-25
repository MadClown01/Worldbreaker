using System;

namespace Worldbreaker.Systems;

public sealed class Firefight(Tile friendlyTile, Tile enemyTile)
{
	private const int ShotDamage = 3;

	private enum Phase { Player, EnemyAiming, EnemyRecovering }
	private Phase _phase = Phase.Player;

	public Infantry Friendly { get; private set; } = new(friendlyTile, IsFriendly: true);
	public Infantry Enemy { get; private set; } = new(enemyTile, IsFriendly: false);
	public bool FriendlySelected { get; private set; }
	public bool PlayerHasFired { get; private set; }
	public bool Finished => !Friendly.IsAlive || !Enemy.IsAlive;
	public bool IsEnemyTurn => _phase != Phase.Player;
	public bool CanEndTurn => !Finished && !IsEnemyTurn;
	public bool EnemyIsTargetable => FriendlySelected && CanEndTurn && !PlayerHasFired
		&& Friendly.Tile.NeighborIds.Contains(Enemy.Tile.Id);

	public bool ClickTile(int tileId)
	{
		if (!CanEndTurn || PlayerHasFired)
			return false;

		if (tileId == Friendly.Tile.Id)
		{
			FriendlySelected = true;
			return true;
		}

		if (tileId != Enemy.Tile.Id || !EnemyIsTargetable)
			return false;

		Enemy = ApplyShot(Enemy);
		FriendlySelected = false;
		PlayerHasFired = true;
		return true;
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

		Friendly = ApplyShot(Friendly);
		return true;
	}

	public void FinishEnemyTurn()
	{
		if (_phase != Phase.EnemyRecovering)
			return;

		PlayerHasFired = false;
		_phase = Phase.Player;
	}

	private static Infantry ApplyShot(Infantry target) => target with { Hp = Math.Max(0, target.Hp - ShotDamage) };

	public sealed record Infantry(Tile Tile, bool IsFriendly, int Hp = 10)
	{
		public bool IsAlive => Hp > 0;
	}
}
