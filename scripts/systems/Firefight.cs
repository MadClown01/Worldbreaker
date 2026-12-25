namespace Worldbreaker.Systems;

public sealed class Firefight(Tile friendlyTile, Tile enemyTile)
{
	private const int ShotDamage = 3;

	public Infantry Friendly { get; } = new(friendlyTile, IsFriendly: true);
	public Infantry Enemy { get; private set; } = new(enemyTile, IsFriendly: false);
	public bool FriendlySelected { get; private set; }
	public bool Finished { get; private set; }
	public bool EnemyIsTargetable => FriendlySelected && !Finished
		&& Friendly.Tile.NeighborIds.Contains(Enemy.Tile.Id);

	public bool ClickTile(int tileId)
	{
		if (Finished)
			return false;

		if (tileId == Friendly.Tile.Id)
		{
			FriendlySelected = true;
			return true;
		}

		if (tileId != Enemy.Tile.Id || !EnemyIsTargetable)
			return false;

		Enemy = Enemy with { Hp = Enemy.Hp - ShotDamage };
		FriendlySelected = false;
		Finished = true;
		return true;
	}

	public sealed record Infantry(Tile Tile, bool IsFriendly, int Hp = 10);
}
