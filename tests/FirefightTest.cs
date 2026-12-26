using System.Linq;
using GdUnit4;
using Worldbreaker.Systems;
using static GdUnit4.Assertions;

namespace Worldbreaker.Tests;

[TestSuite]
public class FirefightTest
{
	[TestCase]
	public void DeselectingInfantryClearsOrdersAndPreservesActionPoints()
	{
		var friendly = new Tile { Id = 0, NeighborIds = { 1, 2 } };
		var enemy = new Tile { Id = 1, NeighborIds = { 0 } };
		var destination = new Tile { Id = 2, NeighborIds = { 0 } };
		var fight = CreateFight(friendly, enemy, destination);
		AssertBool(fight.ClickTile(friendly.Id)).IsTrue();
		AssertBool(fight.EnemyIsTargetable).IsTrue();
		AssertInt(fight.GetMovementPath(destination.Id).Count).IsEqual(2);
		int actionsBefore = fight.ActionsRemaining;

		fight.DeselectFriendly();

		AssertBool(fight.FriendlySelected).IsFalse();
		AssertInt(fight.ExpectedShotDamage).IsEqual(0);
		AssertInt(fight.GetMovementPath(destination.Id).Count).IsEqual(0);
		AssertBool(fight.ClickTile(destination.Id)).IsFalse();
		AssertBool(fight.ClickTile(enemy.Id)).IsFalse();
		AssertInt(fight.ActionsRemaining).IsEqual(actionsBefore);
		AssertInt(fight.Enemy.Hp).IsEqual(10);
		AssertBool(fight.ClickTile(friendly.Id)).IsTrue();
		AssertBool(fight.EnemyIsTargetable).IsTrue();
	}

	[TestCase]
	public void EachSideCanShootOncePerTurn()
	{
		var friendly = new Tile { Id = 0, NeighborIds = { 1, 2 } };
		var enemy = new Tile { Id = 1, NeighborIds = { 0 } };
		var destination = new Tile { Id = 2, NeighborIds = { 0 } };
		var fight = CreateFight(friendly, enemy, destination);

		AssertBool(fight.EnemyIsTargetable).IsFalse();
		AssertBool(fight.ClickTile(enemy.Id)).IsFalse();
		AssertInt(fight.Enemy.Hp).IsEqual(10);

		AssertBool(fight.ClickTile(friendly.Id)).IsTrue();
		AssertBool(fight.EnemyIsTargetable).IsTrue();
		AssertBool(fight.ClickTile(enemy.Id)).IsTrue();
		AssertInt(fight.Enemy.Hp).IsEqual(7);
		AssertBool(fight.CanEndTurn).IsTrue();
		AssertBool(fight.EnemyIsTargetable).IsFalse();

		AssertInt(fight.ActionsRemaining).IsEqual(0);
		AssertBool(fight.GetReachableTiles().ContainsKey(destination.Id)).IsFalse();
		AssertBool(fight.ClickTile(destination.Id)).IsFalse();
		AssertInt(fight.Friendly.Tile.Id).IsEqual(friendly.Id);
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
		var fight = CreateFight(friendly, enemy);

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
		var fight = CreateFight(friendly, enemy);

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
		var fight = CreateFight(friendly, enemy);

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

	[TestCase]
	public void UnitCanFireAfterMovingOneHex()
	{
		var friendly = new Tile { Id = 0, NeighborIds = { 1, 2 } };
		var enemy = new Tile { Id = 1, NeighborIds = { 0, 2 } };
		var destination = new Tile { Id = 2, NeighborIds = { 0, 1 } };
		var fight = CreateFight(friendly, enemy, destination);
		AssertBool(fight.ClickTile(destination.Id)).IsFalse();

		AssertBool(fight.ClickTile(friendly.Id)).IsTrue();
		AssertBool(fight.ClickTile(destination.Id)).IsTrue();
		AssertInt(fight.ActionsRemaining).IsEqual(1);
		AssertBool(fight.ClickTile(enemy.Id)).IsTrue();

		AssertInt(fight.Friendly.Tile.Id).IsEqual(destination.Id);
		AssertInt(fight.Enemy.Hp).IsEqual(7);
		AssertInt(fight.ActionsRemaining).IsEqual(0);
		AssertBool(fight.ClickTile(friendly.Id)).IsFalse();
	}

	[TestCase]
	public void TwoHexMoveSpendsTheTurnAndCannotCrossAnOccupiedHex()
	{
		var friendly = new Tile { Id = 0, NeighborIds = { 1, 2 } };
		var enemy = new Tile { Id = 1, NeighborIds = { 0, 3, 4 } };
		var intermediate = new Tile { Id = 2, NeighborIds = { 0, 3 } };
		var destination = new Tile { Id = 3, NeighborIds = { 1, 2 } };
		var blocked = new Tile { Id = 4, NeighborIds = { 1 } };
		var fight = CreateFight(friendly, enemy, intermediate, destination, blocked);

		AssertBool(fight.ClickTile(friendly.Id)).IsTrue();
		var reachable = fight.GetReachableTiles();
		AssertInt(reachable[intermediate.Id]).IsEqual(1);
		AssertInt(reachable[destination.Id]).IsEqual(2);
		AssertBool(reachable.ContainsKey(enemy.Id)).IsFalse();
		AssertBool(fight.ClickTile(blocked.Id)).IsFalse();
		AssertBool(fight.ClickTile(destination.Id, out var arrivalFrom)).IsTrue();
		AssertInt(arrivalFrom.Id).IsEqual(intermediate.Id);
		AssertInt(fight.Friendly.Tile.Id).IsEqual(destination.Id);
		AssertInt(fight.ActionsRemaining).IsEqual(0);
		AssertBool(fight.ClickTile(enemy.Id)).IsFalse();
		AssertInt(fight.Enemy.Hp).IsEqual(10);

		AssertBool(fight.TryEndPlayerTurn()).IsTrue();
		AssertBool(fight.ResolveEnemyAttack()).IsTrue();
		AssertInt(fight.Friendly.Hp).IsEqual(7);
		fight.FinishEnemyTurn();
		AssertInt(fight.ActionsRemaining).IsEqual(2);
		AssertInt(fight.Friendly.Tile.Id).IsEqual(destination.Id);
	}

	[TestCase]
	public void MountainsAndOceanBlockDestinationsAndRoutes()
	{
		var friendly = new Tile { Id = 0, NeighborIds = { 2, 3, 4 } };
		var enemy = new Tile { Id = 1 };
		var ocean = new Tile { Id = 2, Terrain = TerrainType.Ocean, NeighborIds = { 0, 5 } };
		var mountain = new Tile { Id = 3, Terrain = TerrainType.Mountain, NeighborIds = { 0, 5 } };
		var land = new Tile { Id = 4, NeighborIds = { 0, 6 } };
		var blocked = new Tile { Id = 5, NeighborIds = { 2, 3 } };
		var ice = new Tile { Id = 6, Terrain = TerrainType.Ice, NeighborIds = { 4 } };
		var fight = CreateFight(friendly, enemy, ocean, mountain, land, blocked, ice);

		AssertBool(fight.ClickTile(friendly.Id)).IsTrue();
		AssertBool(fight.ClickTile(ocean.Id)).IsFalse();
		AssertBool(fight.ClickTile(mountain.Id)).IsFalse();
		AssertBool(fight.ClickTile(blocked.Id)).IsFalse();
		AssertInt(fight.ActionsRemaining).IsEqual(2);
		AssertInt(fight.GetReachableTiles()[ice.Id]).IsEqual(2);
		AssertBool(fight.ClickTile(ice.Id)).IsTrue();
		AssertInt(fight.Friendly.Tile.Id).IsEqual(ice.Id);
	}

	[TestCase]
	public void BombardmentHitsOneTileAndResetsOnTheNextPlayerTurn()
	{
		var friendly = new Tile { Id = 0 };
		var enemy = new Tile { Id = 1 };
		var fight = CreateFight(friendly, enemy);

		AssertBool(fight.TryBombard(-1)).IsFalse();
		AssertBool(fight.TryBombard(enemy.Id)).IsTrue();
		AssertInt(fight.Enemy.Hp).IsEqual(3);
		AssertInt(fight.Friendly.Hp).IsEqual(10);
		AssertInt(fight.ActionsRemaining).IsEqual(2);
		AssertBool(fight.TryBombard(enemy.Id)).IsFalse();
		AssertBool(fight.TryEndPlayerTurn()).IsTrue();
		AssertBool(fight.TryBombard(enemy.Id)).IsFalse();
		AssertBool(fight.ResolveEnemyAttack()).IsFalse();
		fight.FinishEnemyTurn();

		AssertBool(fight.TryBombard(enemy.Id)).IsTrue();
		AssertInt(fight.Enemy.Hp).IsEqual(0);
		AssertBool(fight.Finished).IsTrue();
	}

	[TestCase]
	public void BombardmentCanHitEmptyTerrainOrFriendlyInfantry()
	{
		var friendly = new Tile { Id = 0 };
		var enemy = new Tile { Id = 1 };
		var ocean = new Tile { Id = 2, Terrain = TerrainType.Ocean };
		var fight = CreateFight(friendly, enemy, ocean);

		AssertBool(fight.TryBombard(ocean.Id)).IsTrue();
		AssertInt(fight.Friendly.Hp).IsEqual(10);
		AssertInt(fight.Enemy.Hp).IsEqual(10);
		AssertBool(fight.CanBombard).IsFalse();
		AssertBool(fight.TryEndPlayerTurn()).IsTrue();
		fight.ResolveEnemyAttack();
		fight.FinishEnemyTurn();

		AssertBool(fight.TryBombard(friendly.Id)).IsTrue();
		AssertInt(fight.Friendly.Hp).IsEqual(3);
		AssertInt(fight.Enemy.Hp).IsEqual(10);
	}

	[TestCase]
	public void UnlimitedFleetAbilitiesRemoveTheUseLimitDuringPlayerTurns()
	{
		var friendly = new Tile { Id = 0 };
		var enemy = new Tile { Id = 1 };
		var empty = new Tile { Id = 2 };
		var fight = CreateFight(friendly, enemy, empty);

		AssertBool(fight.TryBombard(empty.Id)).IsTrue();
		AssertBool(fight.CanBombard).IsFalse();
		fight.EnableUnlimitedFleetAbilities();
		AssertBool(fight.CanBombard).IsTrue();
		AssertBool(fight.TryBombard(enemy.Id)).IsTrue();
		AssertInt(fight.Enemy.Hp).IsEqual(3);
		AssertBool(fight.CanBombard).IsTrue();

		AssertBool(fight.TryEndPlayerTurn()).IsTrue();
		AssertBool(fight.TryBombard(empty.Id)).IsFalse();
		fight.ResolveEnemyAttack();
		fight.FinishEnemyTurn();
		AssertBool(fight.TryBombard(empty.Id)).IsTrue();
		AssertBool(fight.CanBombard).IsTrue();
	}

	private static Firefight CreateFight(Tile friendly, Tile enemy, params Tile[] otherTiles) =>
		new(friendly, enemy, otherTiles.Append(friendly).Append(enemy).ToDictionary(tile => tile.Id));
}
