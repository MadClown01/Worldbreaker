using GdUnit4;
using Worldbreaker.Systems;
using static GdUnit4.Assertions;

namespace Worldbreaker.Tests;

[TestSuite]
public class FirefightTest
{
	[TestCase]
	public void EnemyRequiresSelectionAndTakesDamageOnlyOnce()
	{
		var friendly = new Tile { Id = 0, NeighborIds = { 1 } };
		var enemy = new Tile { Id = 1, NeighborIds = { 0 } };
		var fight = new Firefight(friendly, enemy);

		AssertBool(fight.EnemyIsTargetable).IsFalse();
		AssertBool(fight.ClickTile(enemy.Id)).IsFalse();
		AssertInt(fight.Enemy.Hp).IsEqual(10);

		AssertBool(fight.ClickTile(friendly.Id)).IsTrue();
		AssertBool(fight.EnemyIsTargetable).IsTrue();
		AssertBool(fight.ClickTile(enemy.Id)).IsTrue();
		AssertInt(fight.Enemy.Hp).IsEqual(7);
		AssertBool(fight.Finished).IsTrue();
		AssertBool(fight.EnemyIsTargetable).IsFalse();

		AssertBool(fight.ClickTile(friendly.Id)).IsFalse();
		AssertBool(fight.ClickTile(enemy.Id)).IsFalse();
		AssertInt(fight.Enemy.Hp).IsEqual(7);
	}

	[TestCase]
	public void NonAdjacentEnemyIsNotTargetable()
	{
		var friendly = new Tile { Id = 0 };
		var enemy = new Tile { Id = 1 };
		var fight = new Firefight(friendly, enemy);

		fight.ClickTile(friendly.Id);

		AssertBool(fight.EnemyIsTargetable).IsFalse();
		AssertBool(fight.ClickTile(enemy.Id)).IsFalse();
		AssertInt(fight.Enemy.Hp).IsEqual(10);
	}
}
