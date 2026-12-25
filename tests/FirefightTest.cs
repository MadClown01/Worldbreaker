using GdUnit4;
using Worldbreaker.Systems;
using static GdUnit4.Assertions;

namespace Worldbreaker.Tests;

[TestSuite]
public class FirefightTest
{
	[TestCase]
	public void EachSideCanShootOncePerTurn()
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
		AssertBool(fight.CanEndTurn).IsTrue();
		AssertBool(fight.EnemyIsTargetable).IsFalse();

		AssertBool(fight.ClickTile(friendly.Id)).IsFalse();
		AssertBool(fight.ClickTile(enemy.Id)).IsFalse();
		AssertInt(fight.Enemy.Hp).IsEqual(7);

		AssertBool(fight.TryEndPlayerTurn()).IsTrue();
		AssertBool(fight.IsEnemyTurn).IsTrue();
		AssertBool(fight.TryEndPlayerTurn()).IsFalse();
		AssertBool(fight.ClickTile(friendly.Id)).IsFalse();
		AssertInt(fight.Friendly.Hp).IsEqual(10);

		AssertBool(fight.ResolveEnemyAttack()).IsTrue();
		AssertInt(fight.Friendly.Hp).IsEqual(7);
		AssertBool(fight.ResolveEnemyAttack()).IsFalse();
		AssertInt(fight.Friendly.Hp).IsEqual(7);
		fight.FinishEnemyTurn();

		AssertBool(fight.CanEndTurn).IsTrue();
		AssertBool(fight.ClickTile(friendly.Id)).IsTrue();
		AssertBool(fight.ClickTile(enemy.Id)).IsTrue();
		AssertInt(fight.Enemy.Hp).IsEqual(4);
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

		AssertBool(fight.TryEndPlayerTurn()).IsTrue();
		AssertBool(fight.ResolveEnemyAttack()).IsFalse();
		AssertInt(fight.Friendly.Hp).IsEqual(10);
		fight.FinishEnemyTurn();
		AssertBool(fight.CanEndTurn).IsTrue();
	}

	[TestCase]
	public void DefeatEndsTheFirefightAtZeroHp()
	{
		var friendly = new Tile { Id = 0, NeighborIds = { 1 } };
		var enemy = new Tile { Id = 1, NeighborIds = { 0 } };
		var fight = new Firefight(friendly, enemy);

		for (int turn = 0; turn < 4; turn++)
		{
			AssertBool(fight.TryEndPlayerTurn()).IsTrue();
			AssertBool(fight.ResolveEnemyAttack()).IsTrue();
			fight.FinishEnemyTurn();
		}

		AssertInt(fight.Friendly.Hp).IsEqual(0);
		AssertBool(fight.Friendly.IsAlive).IsFalse();
		AssertBool(fight.Enemy.IsAlive).IsTrue();
		AssertBool(fight.IsEnemyTurn).IsFalse();
		AssertBool(fight.Finished).IsTrue();
		AssertBool(fight.TryEndPlayerTurn()).IsFalse();
		AssertBool(fight.ClickTile(friendly.Id)).IsFalse();
	}

	[TestCase]
	public void VictoryEndsTheFirefightWhenTheEnemyDies()
	{
		var friendly = new Tile { Id = 0, NeighborIds = { 1 } };
		var enemy = new Tile { Id = 1, NeighborIds = { 0 } };
		var fight = new Firefight(friendly, enemy);

		for (int turn = 0; turn < 3; turn++)
		{
			AssertBool(fight.ClickTile(friendly.Id)).IsTrue();
			AssertBool(fight.ClickTile(enemy.Id)).IsTrue();
			AssertBool(fight.TryEndPlayerTurn()).IsTrue();
			AssertBool(fight.ResolveEnemyAttack()).IsTrue();
			fight.FinishEnemyTurn();
		}

		AssertBool(fight.ClickTile(friendly.Id)).IsTrue();
		AssertBool(fight.ClickTile(enemy.Id)).IsTrue();
		AssertInt(fight.Enemy.Hp).IsEqual(0);
		AssertBool(fight.Enemy.IsAlive).IsFalse();
		AssertBool(fight.Friendly.IsAlive).IsTrue();
		AssertBool(fight.Finished).IsTrue();
		AssertBool(fight.TryEndPlayerTurn()).IsFalse();
	}
}
