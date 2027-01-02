using System.Linq;
using GdUnit4;
using Worldbreaker.Systems;
using static GdUnit4.Assertions;

namespace Worldbreaker.Tests;

[TestSuite]
public class FirefightTest
{
	[TestCase]
	public void OpeningGarrisonFiresOnceOnMovementAlreadyInRange()
	{
		var start = new Tile { Id = 31, NeighborIds = { 61 } };
		var approach = new Tile { Id = 61, NeighborIds = { 31, 62 } };
		var city = new Tile { Id = 62, Terrain = TerrainType.City, NeighborIds = { 61 } };
		var fight = CreateFight(start, new Tile { Id = 1 }, approach, city);
		var guard = fight.AddCityGarrison(city);

		fight.ClickTile(start.Id);
		AssertInt(fight.PreviewMovement(approach.Id).IncomingDamage).IsEqual(2);
		AssertBool(fight.GetUnit(guard.Id).CanOverwatch).IsTrue();
		AssertBool(fight.ClickTile(approach.Id)).IsTrue();
		AssertInt(fight.Friendly.Hp).IsEqual(8);
		AssertBool(fight.GetUnit(guard.Id).CanOverwatch).IsFalse();
		AssertBool(fight.ClickTile(start.Id)).IsTrue();
		AssertInt(fight.Friendly.Hp).IsEqual(8);
	}

	[TestCase]
	public void GarrisonHoldsCityAndFiresWhenTargetEntersRange()
	{
		var start = new Tile { Id = 0, NeighborIds = { 2 } };
		var approach = new Tile { Id = 2, NeighborIds = { 0, 3 } };
		var road = new Tile { Id = 3, NeighborIds = { 2, 4 } };
		var city = new Tile { Id = 4, Terrain = TerrainType.City, NeighborIds = { 3 } };
		var fight = CreateFight(start, new Tile { Id = 1 }, approach, road, city);
		var guard = fight.AddCityGarrison(city);

		fight.TryEndPlayerTurn();
		while (fight.ActingEnemy is not null)
			fight.ResolveEnemyAttack();
		fight.FinishEnemyTurn();
		AssertInt(fight.GetUnit(guard.Id).Tile.Id).IsEqual(city.Id);
		AssertInt(fight.Friendly.Hp).IsEqual(10);

		fight.ClickTile(start.Id);
		AssertBool(fight.ClickTile(approach.Id)).IsTrue();
		AssertInt(fight.Friendly.Hp).IsEqual(8);
		fight.TryEndPlayerTurn();
		fight.ResolveEnemyAttack();
		AssertBool(fight.ResolveEnemyAttack()).IsTrue();
		AssertInt(fight.Friendly.Hp).IsEqual(6);
		AssertInt(fight.GetUnit(guard.Id).Tile.Id).IsEqual(city.Id);
	}

	[TestCase(false)]
	[TestCase(true)]
	public void CrossingFireMatchesPreviewAndStopsOnlyLethalMoves(bool lethal)
	{
		var start = new Tile { Id = 0, NeighborIds = { 2 } };
		var enemy = new Tile { Id = 1, NeighborIds = { 2 } };
		var crossing = new Tile { Id = 2, NeighborIds = { 0, 1, 3 } };
		var city = new Tile { Id = 3, NeighborIds = { 2 }, Terrain = TerrainType.City };
		var fight = CreateFight(start, enemy, crossing, city);
		if (lethal)
			fight.TryBombard(start.Id);
		fight.ClickTile(start.Id);

		var preview = fight.PreviewMovement(city.Id);
		AssertInt(preview.IncomingDamage).IsEqual(3);
		AssertInt(preview.Shots.Single().Shooter.Id).IsEqual(fight.Enemy.Id);
		AssertInt(preview.Shots.Single().Target.Id).IsEqual(crossing.Id);
		AssertBool(fight.Enemy.CanOverwatch).IsTrue();
		AssertBool(fight.ClickTile(city.Id)).IsTrue();
		AssertInt(fight.Friendly.Hp).IsEqual(lethal ? 0 : 7);
		AssertInt(fight.Friendly.Tile.Id).IsEqual(lethal ? crossing.Id : city.Id);
		AssertBool(fight.ControlsSite(city.Id)).IsEqual(!lethal);
		AssertBool(fight.Enemy.CanOverwatch).IsFalse();
		AssertBool(fight.FriendlySelected).IsFalse();
	}

	[TestCase]
	public void OnlyFirstMoverDrawsFireAndCanStillAttack()
	{
		var start = new Tile { Id = 0, NeighborIds = { 2 } };
		var enemy = new Tile { Id = 1, NeighborIds = { 2, 4 } };
		var first = new Tile { Id = 2, NeighborIds = { 0, 1 } };
		var reserve = new Tile { Id = 3, NeighborIds = { 4 } };
		var second = new Tile { Id = 4, NeighborIds = { 3, 1 } };
		var fight = CreateFight(start, enemy, first, reserve, second);
		var tank = fight.AddFriendlyUnit(Firefight.UnitKind.MediumTank, reserve);
		fight.ClickTile(start.Id);
		fight.ClickTile(first.Id);
		AssertInt(fight.Friendly.Hp).IsEqual(7);
		AssertBool(fight.ClickTile(enemy.Id)).IsTrue();
		AssertBool(fight.Friendly.CanOverwatch).IsFalse();
		fight.ClickTile(reserve.Id);
		AssertInt(fight.PreviewMovement(second.Id).IncomingDamage).IsEqual(0);
		fight.ClickTile(second.Id);
		AssertInt(fight.GetUnit(tank.Id).Hp).IsEqual(20);
	}

	[TestCase(false)]
	[TestCase(true)]
	public void WaitingDefendersFireTogetherBeforeEnemyAttack(bool lethal)
	{
		var start = new Tile { Id = 0, NeighborIds = { 2 } };
		var enemy = new Tile { Id = 1, NeighborIds = { 2 } };
		var crossing = new Tile { Id = 2, NeighborIds = { 0, 1, 3 } };
		var reserve = new Tile { Id = 3, NeighborIds = { 2 } };
		var fight = CreateFight(start, enemy, crossing, reserve);
		fight.AddFriendlyUnit(Firefight.UnitKind.Infantry, reserve);
		if (lethal)
			fight.TryBombard(enemy.Id);
		fight.ClickTile(start.Id);
		fight.WaitSelectedUnit();
		fight.TryEndPlayerTurn();
		AssertBool(fight.MoveEnemy(out _)).IsTrue();
		AssertInt(fight.LastMovementShots.Count).IsEqual(2);
		AssertInt(fight.Enemy.Hp).IsEqual(lethal ? 0 : 4);
		AssertInt(fight.Friendly.Hp).IsEqual(10);
		AssertBool(fight.ResolveEnemyAttack()).IsEqual(!lethal);
		AssertInt(fight.Friendly.Hp).IsEqual(lethal ? 10 : 7);
		AssertBool(fight.Friendly.CanOverwatch).IsFalse();
		fight.FinishEnemyTurn();
		AssertBool(fight.Friendly.CanOverwatch).IsTrue();
		AssertBool(fight.Enemy.CanOverwatch).IsFalse();
	}

	[TestCase(true, 20)]
	[TestCase(false, 15)]
	public void OnlyMovementDestinationsEarnCityIncome(bool stopAtFirstCity, int income)
	{
		var tiles = Enumerable.Range(0, 6).ToDictionary(id => id, id => new Tile { Id = id });
		tiles[0].NeighborIds.Add(1);
		tiles[1].NeighborIds.AddRange([0, 2]);
		tiles[2].NeighborIds.Add(1);
		tiles[1].Terrain = tiles[2].Terrain = TerrainType.City;
		var fight = new Firefight(tiles[0], tiles[3], tiles, tiles[4]);
		AssertInt(fight.RequisitionPerTurn).IsEqual(10);
		AssertBool(fight.ClickTile(0)).IsTrue();
		if (stopAtFirstCity)
			AssertBool(fight.ClickTile(1)).IsTrue();
		AssertBool(fight.ClickTile(2)).IsTrue();
		AssertBool(fight.ControlsSite(1)).IsEqual(stopAtFirstCity);
		AssertBool(fight.ControlsSite(2)).IsTrue();
		AssertInt(fight.Requisition).IsEqual(10);
		AssertInt(fight.ControlledCityCount).IsEqual(stopAtFirstCity ? 2 : 1);
		AssertInt(fight.CityIncome).IsEqual(income - 10);
		AssertInt(fight.RequisitionPerTurn).IsEqual(income);
		AssertBool(fight.TryEndPlayerTurn()).IsTrue();
		fight.ResolveEnemyAttack();
		fight.FinishEnemyTurn();
		AssertInt(fight.Requisition).IsEqual(10 + income);
	}

	[TestCase]
	public void EnemyRetakesVacatedCityBeforePayout()
	{
		var tiles = Enumerable.Range(0, 6).ToDictionary(id => id, id => new Tile { Id = id });
		tiles[1].Terrain = TerrainType.City;
		foreach (int id in new[] { 0, 2, 3 })
		{
			tiles[id].NeighborIds.Add(1);
			tiles[1].NeighborIds.Add(id);
		}
		var fight = new Firefight(tiles[0], tiles[3], tiles, tiles[4]);
		fight.ClickTile(0);
		fight.ClickTile(1);
		fight.ClickTile(2);
		AssertInt(fight.RequisitionPerTurn).IsEqual(15);
		AssertInt(fight.RebelCityCount).IsEqual(0);
		fight.TryEndPlayerTurn();
		fight.ResolveEnemyAttack();
		AssertInt(fight.Enemy.Tile.Id).IsEqual(1);
		AssertBool(fight.ControlsSite(1)).IsFalse();
		AssertInt(fight.RebelCityCount).IsEqual(1);
		AssertInt(fight.CityIncome).IsEqual(0);
		fight.FinishEnemyTurn();
		AssertInt(fight.Requisition).IsEqual(20);
	}

	[TestCase]
	public void NeitherSideCanMoveOntoOrThroughAShieldGenerator()
	{
		var tiles = Enumerable.Range(0, 6).ToDictionary(id => id, id => new Tile { Id = id });
		tiles[0].NeighborIds.Add(1);
		tiles[1].NeighborIds.AddRange([0, 2]);
		tiles[2].NeighborIds.AddRange([1, 3]);
		tiles[3].NeighborIds.Add(2);
		var fight = new Firefight(tiles[0], tiles[3], tiles, tiles[4], tiles[1]);

		AssertBool(fight.ClickTile(0)).IsTrue();
		AssertInt(fight.GetReachableTiles().Count).IsEqual(0);
		AssertInt(fight.GetMovementPath(2).Count).IsEqual(0);
		AssertBool(fight.ClickTile(2)).IsFalse();
		AssertBool(fight.TryEndPlayerTurn()).IsTrue();
		AssertBool(fight.MoveEnemy(out _)).IsFalse();
		AssertInt(fight.Enemy.Tile.Id).IsEqual(3);
	}

	[TestCase]
	public void GeneratorBlocksTwoRingsUntilDestroyedByGroundFire()
	{
		var tiles = Enumerable.Range(0, 7).ToDictionary(id => id, id => new Tile { Id = id });
		tiles[0].NeighborIds.AddRange([1, 4]);
		tiles[1].NeighborIds.AddRange([0, 2]);
		tiles[2].NeighborIds.AddRange([1, 3]);
		tiles[2].Terrain = TerrainType.Mountain;
		tiles[4].NeighborIds.Add(0);
		var fight = new Firefight(tiles[4], tiles[5], tiles, tiles[6], tiles[0]);
		foreach (int id in new[] { 0, 1, 2, 4 })
			AssertBool(fight.TryBombard(id)).IsFalse();
		AssertBool(fight.BombardmentUsed).IsFalse();
		AssertBool(fight.TryBombard(3)).IsTrue();
		for (int i = 0; i < 7; i++)
		{
			AssertBool(fight.ClickTile(4)).IsTrue();
			AssertBool(fight.HasOrders(fight.SelectedUnit)).IsTrue();
			AssertBool(fight.GetReachableTiles().ContainsKey(0)).IsFalse();
			AssertBool(fight.IsShielded(1)).IsTrue();
			AssertBool(fight.ClickTile(0)).IsTrue();
			AssertBool(fight.TryEndPlayerTurn()).IsTrue();
			fight.ResolveEnemyAttack();
			fight.FinishEnemyTurn();
		}
		AssertInt(fight.ShieldGenerator.Hp).IsEqual(0);
		AssertBool(fight.Finished).IsFalse();
		AssertBool(fight.TryBombard(1)).IsTrue();
	}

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
		int actionsBefore = fight.Friendly.ActionsRemaining;

		fight.DeselectFriendly();

		AssertBool(fight.FriendlySelected).IsFalse();
		AssertInt(fight.ExpectedShotDamage).IsEqual(0);
		AssertInt(fight.GetMovementPath(destination.Id).Count).IsEqual(0);
		AssertBool(fight.ClickTile(destination.Id)).IsFalse();
		AssertBool(fight.ClickTile(enemy.Id)).IsFalse();
		AssertInt(fight.Friendly.ActionsRemaining).IsEqual(actionsBefore);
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

		AssertInt(fight.Friendly.ActionsRemaining).IsEqual(0);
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
	public void LosingFriendlyInfantryLeavesFleetAndTurnControlsAvailable()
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
		AssertBool(fight.Finished).IsFalse();
		AssertBool(fight.CanBombard).IsTrue();
		AssertBool(fight.TryEndPlayerTurn()).IsTrue();
		AssertBool(fight.ResolveEnemyAttack()).IsFalse();
		fight.FinishEnemyTurn();
		AssertBool(fight.ClickTile(friendly.Id)).IsFalse();
		fight.LandingZone.NeighborIds.Add(friendly.Id);
		AssertBool(fight.HasProductionOrder).IsTrue();
		AssertBool(fight.Produce(fight.LandingZone.Id, Firefight.UnitKind.Infantry).Tile == fight.LandingZone).IsTrue();
	}

	[TestCase]
	public void DestroyedEnemyInfantryCannotFireOrBlockMovement()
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
		AssertBool(fight.Finished).IsFalse();
		AssertBool(fight.CanBombard).IsTrue();
		AssertBool(fight.TryEndPlayerTurn()).IsTrue();
		AssertBool(fight.ResolveEnemyAttack()).IsFalse();
		fight.FinishEnemyTurn();
		AssertBool(fight.ClickTile(friendly.Id)).IsTrue();
		AssertBool(fight.EnemyIsTargetable).IsFalse();
		AssertBool(fight.ClickTile(enemy.Id)).IsTrue();
		AssertInt(fight.Friendly.Tile.Id).IsEqual(enemy.Id);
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
		AssertInt(fight.Friendly.ActionsRemaining).IsEqual(1);
		AssertBool(fight.ClickTile(enemy.Id)).IsTrue();

		AssertInt(fight.Friendly.Tile.Id).IsEqual(destination.Id);
		AssertInt(fight.Friendly.Hp).IsEqual(10);
		AssertInt(fight.Enemy.Hp).IsEqual(7);
		AssertInt(fight.Friendly.ActionsRemaining).IsEqual(0);
		AssertBool(fight.ClickTile(friendly.Id)).IsFalse();
	}

	[TestCase]
	public void KestrelFliesAcrossOceanAndMountainsButCannotStopOnOccupiedTiles()
	{
		var start = new Tile { Id = 2, NeighborIds = { 3 } };
		var ocean = new Tile { Id = 3, Terrain = TerrainType.Ocean, NeighborIds = { 4 } };
		var peak = new Tile { Id = 4, Terrain = TerrainType.Mountain, NeighborIds = { 5 } };
		var coast = new Tile { Id = 5, NeighborIds = { 6, 1 } };
		var destination = new Tile { Id = 6 };
		var fight = CreateFight(new Tile { Id = 0 }, new Tile { Id = 1 }, start, ocean, peak, coast, destination);
		var kestrel = fight.AddFriendlyUnit(Firefight.UnitKind.Kestrel, start);

		AssertBool(fight.HasOrders(kestrel)).IsTrue();
		AssertBool(fight.ClickTile(start.Id)).IsTrue();
		var reachable = fight.GetReachableTiles();
		AssertInt(reachable.Count).IsEqual(4);
		AssertInt(reachable[destination.Id]).IsEqual(4);
		AssertBool(fight.ClickTile(peak.Id)).IsTrue();
		AssertInt(fight.GetUnit(kestrel.Id).ActionsRemaining).IsEqual(2);
		AssertBool(fight.ClickTile(peak.Id)).IsTrue();
		AssertInt(fight.ShotDamageAt(1)).IsEqual(3);
		AssertBool(fight.ClickTile(1)).IsTrue();
		AssertInt(fight.Enemy.Hp).IsEqual(7);
	}

	[TestCase]
	public void TwoHexMoveCanCrossAnEnemyTileAndSpendsTheTurn()
	{
		var friendly = new Tile { Id = 0, NeighborIds = { 1, 2 } };
		var enemy = new Tile { Id = 1, NeighborIds = { 0, 3, 4 } };
		var intermediate = new Tile { Id = 2, NeighborIds = { 0, 3 } };
		var destination = new Tile { Id = 3, NeighborIds = { 1, 2 } };
		var beyondEnemy = new Tile { Id = 4, NeighborIds = { 1 } };
		var fight = CreateFight(friendly, enemy, intermediate, destination, beyondEnemy);

		AssertBool(fight.ClickTile(friendly.Id)).IsTrue();
		var reachable = fight.GetReachableTiles();
		AssertInt(reachable[intermediate.Id]).IsEqual(1);
		AssertInt(reachable[destination.Id]).IsEqual(2);
		AssertBool(reachable.ContainsKey(enemy.Id)).IsFalse();
		AssertInt(reachable[beyondEnemy.Id]).IsEqual(2);
		AssertInt(fight.GetMovementPath(enemy.Id).Count).IsEqual(0);
		AssertBool(fight.ClickTile(destination.Id, out var arrivalFrom)).IsTrue();
		AssertInt(arrivalFrom.Id).IsEqual(enemy.Id);
		AssertInt(fight.Friendly.Tile.Id).IsEqual(destination.Id);
		AssertInt(fight.Friendly.ActionsRemaining).IsEqual(0);
		AssertBool(fight.ClickTile(enemy.Id)).IsFalse();
		AssertInt(fight.Enemy.Hp).IsEqual(10);

		AssertBool(fight.TryEndPlayerTurn()).IsTrue();
		AssertBool(fight.ResolveEnemyAttack()).IsTrue();
		AssertInt(fight.Friendly.Hp).IsEqual(7);
		fight.FinishEnemyTurn();
		AssertInt(fight.Friendly.ActionsRemaining).IsEqual(2);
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
		AssertInt(fight.Friendly.ActionsRemaining).IsEqual(2);
		AssertInt(fight.GetReachableTiles()[ice.Id]).IsEqual(2);
		AssertBool(fight.ClickTile(ice.Id)).IsTrue();
		AssertInt(fight.Friendly.Tile.Id).IsEqual(ice.Id);
	}

	[TestCase]
	public void UnusedBombardmentDoesNotBlockEndingTurn()
	{
		var fight = CreateFight(new Tile { Id = 0 }, new Tile { Id = 1 });
		AssertBool(fight.CanBombard).IsTrue();
		AssertBool(fight.TryEndPlayerTurn()).IsTrue();
		fight.ResolveEnemyAttack();
		fight.FinishEnemyTurn();
		AssertBool(fight.CanBombard).IsTrue();
		fight.EnableUnlimitedFleetAbilities();
		AssertBool(fight.TryBombard(1)).IsTrue();
		AssertBool(fight.CanBombard).IsTrue();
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
		AssertInt(fight.Friendly.ActionsRemaining).IsEqual(2);
		AssertBool(fight.TryBombard(enemy.Id)).IsFalse();
		AssertBool(fight.TryEndPlayerTurn()).IsTrue();
		AssertBool(fight.TryBombard(enemy.Id)).IsFalse();
		AssertBool(fight.ResolveEnemyAttack()).IsFalse();
		fight.FinishEnemyTurn();

		AssertBool(fight.TryBombard(enemy.Id)).IsTrue();
		AssertInt(fight.Enemy.Hp).IsEqual(0);
		AssertBool(fight.Finished).IsFalse();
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

	[TestCase]
	public void LandingNeedsThreeFreeTilesAndAllowsExactlyTwoStepsFromCity()
	{
		var board = Enumerable.Range(0, 8).ToDictionary(id => id, id => new Tile { Id = id });
		board[0].NeighborIds.AddRange([1, 2, 3, 4, 5]);
		board[1].NeighborIds.AddRange([0, 2, 3, 6]);
		board[6].Terrain = TerrainType.City;
		var fight = new Firefight(board[4], board, board[5]);
		AssertBool(fight.CanEndTurn || fight.CanBombard).IsFalse();
		AssertBool(fight.TryLand(board[1])).IsFalse();
		board[3].Terrain = TerrainType.Ocean;
		AssertBool(fight.TryLand(board[0])).IsFalse();
		board[3].Terrain = TerrainType.Grass;
		AssertBool(fight.TryLand(board[0])).IsTrue();
		AssertBool(fight.TryLand(board[0])).IsFalse();
		AssertBool(fight.FriendlyUnits.Select(unit => unit.Tile.Id).ToHashSet().SetEquals([1, 2, 3])).IsTrue();
		AssertInt(fight.CityIncome).IsEqual(0);
	}

	[TestCase]
	public void LandingTriggersOverwatchOnlyOncePerDefender()
	{
		var zone = new Tile { Id = 0, NeighborIds = { 1, 2, 3 } };
		var first = new Tile { Id = 1 };
		var second = new Tile { Id = 2 };
		var third = new Tile { Id = 3 };
		var defender = new Tile { Id = 4, NeighborIds = { 1, 2 } };
		Tile[] tiles = [zone, first, second, third, defender];
		var fight = new Firefight(defender, tiles.ToDictionary(tile => tile.Id));

		AssertBool(fight.TryLand(zone)).IsTrue();
		AssertInt(fight.Friendly.Hp).IsEqual(7);
		AssertInt(fight.FriendlyUnits.Single(unit => unit.Tile == second).Hp).IsEqual(10);
		AssertBool(fight.LastDeploymentShots.Single().Target == first).IsTrue();
		AssertBool(fight.Enemy.CanOverwatch).IsFalse();
	}

	[TestCase]
	public void LethalOverwatchStillSpendsTheProductionOrder()
	{
		var arrival = new Tile { Id = 2 };
		var city = new Tile { Id = 3, Terrain = TerrainType.City, NeighborIds = { 91 } };
		var fight = CreateFight(new Tile { Id = 0 }, new Tile { Id = 1, NeighborIds = { 91 } }, arrival, city);
		for (int i = 0; i < 4; i++)
			fight.AddCityGarrison(city);
		fight.LandingZone.NeighborIds.Add(arrival.Id);

		var recruit = fight.Produce(fight.LandingZone.Id, Firefight.UnitKind.Infantry);
		AssertBool(recruit.IsAlive).IsFalse();
		AssertBool(fight.GetUnit(recruit.Id).IsAlive).IsFalse();
		AssertBool(recruit.Tile == fight.LandingZone).IsTrue();
		AssertInt(fight.LastDeploymentShots.Count).IsEqual(5);
		AssertBool(fight.EnemyUnits.Any(unit => unit.CanOverwatch)).IsFalse();
		AssertBool(fight.ProductionUsed).IsTrue();
		AssertInt(fight.Requisition).IsEqual(0);
	}

	[TestCase]
	public void EnemyReinforcementTakesOverwatchBeforePlayerActionsReset()
	{
		var friendly = new Tile { Id = 0, NeighborIds = { 31 } };
		var arrival = new Tile { Id = 2 };
		var city = new Tile { Id = 31, Terrain = TerrainType.City, NeighborIds = { 2 } };
		var fight = CreateFight(friendly, new Tile { Id = 1 }, arrival, city);

		AssertBool(fight.TryEndPlayerTurn()).IsTrue();
		fight.ResolveEnemyAttack();
		var recruit = fight.FinishEnemyTurn().Single();
		AssertInt(recruit.Hp).IsEqual(7);
		AssertInt(recruit.ActionsRemaining).IsEqual(0);
		AssertBool(recruit.Tile == city && fight.LastDeploymentShots.Single().Target == city).IsTrue();
		AssertInt(fight.Friendly.ActionsRemaining).IsEqual(Firefight.ActionsPerTurn);
	}

	[TestCase]
	public void CapturedCitySharesProductionLimitWithLandingZone()
	{
		var city = new Tile { Id = 2, Terrain = TerrainType.City, NeighborIds = { 0 } };
		var fight = CreateFight(new Tile { Id = 0, NeighborIds = { 2 } }, new Tile { Id = 1 }, city, new Tile { Id = 3 });
		fight.LandingZone.NeighborIds.Add(3);
		AssertBool(fight.CanProduce(2, Firefight.UnitKind.Infantry)).IsFalse();
		AssertBool(fight.PreviewDeployment(2) is null).IsTrue();
		fight.ClickTile(0);
		fight.ClickTile(2);
		var preview = fight.PreviewDeployment(2);
		AssertInt(preview.Id).IsEqual(0);
		AssertBool(fight.PreviewDeployment(91) == fight.LandingZone).IsTrue();
		var recruit = fight.Produce(2, Firefight.UnitKind.Infantry);
		AssertBool(recruit.Tile == preview).IsTrue();
		AssertBool(fight.PreviewDeployment(91) is null).IsTrue();
		AssertInt(recruit.Tile.Id).IsEqual(0);
		AssertInt(fight.Requisition).IsEqual(0);
		AssertBool(fight.CanProduce(91, Firefight.UnitKind.Infantry)).IsFalse();
	}

	[TestCase]
	public void EnemyUsesCapturedLandingZoneAndPlayerCanRetakeIt()
	{
		var friendly = new Tile { Id = 0, NeighborIds = { 91 } };
		var enemy = new Tile { Id = 1, NeighborIds = { 91 } };
		var fight = CreateFight(friendly, enemy, new Tile { Id = 2 });
		fight.LandingZone.NeighborIds.AddRange([0, 2]);
		fight.TryEndPlayerTurn();
		fight.ResolveEnemyAttack();
		AssertBool(fight.ControlsSite(91)).IsFalse();
		AssertBool(fight.Finished).IsFalse();
		AssertInt(fight.FinishEnemyTurn().Single().Tile.Id).IsEqual(2);
		AssertBool(fight.HasProductionOrder).IsFalse();
		fight.EnableUnlimitedFleetAbilities();
		fight.TryBombard(91);
		fight.TryBombard(91);
		fight.ClickTile(0);
		fight.ClickTile(91);
		AssertBool(fight.ControlsSite(91)).IsTrue();
		AssertInt(fight.CityIncome).IsEqual(0);
	}

	[TestCase(true)]
	[TestCase(false)]
	public void LosingLastUnitAndDeploymentPointEndsBattle(bool losePlayer)
	{
		var friendly = new Tile { Id = 0, NeighborIds = { 30 } };
		var enemy = new Tile { Id = 1, NeighborIds = { 91 } };
		var zone = new Tile { Id = 91 };
		var city = new Tile { Id = 30, Terrain = TerrainType.City };
		Tile[] tiles = [friendly, enemy, zone, city];
		var fight = new Firefight(friendly, enemy, tiles.ToDictionary(tile => tile.Id), zone);
		fight.EnableUnlimitedFleetAbilities();
		int target = losePlayer ? 0 : 1;
		fight.TryBombard(target);
		fight.TryBombard(target);
		AssertBool(fight.Finished).IsFalse();
		if (losePlayer)
		{
			fight.TryEndPlayerTurn();
			fight.ResolveEnemyAttack();
		}
		else
		{
			fight.ClickTile(0);
			fight.ClickTile(30);
		}
		AssertBool(fight.Finished).IsTrue();
		AssertBool(fight.Defeated).IsEqual(losePlayer);
		AssertBool(fight.CanEndTurn || fight.CanBombard).IsFalse();
	}

	[TestCase(Firefight.UnitKind.FieldGun, 3, 3)]
	[TestCase(Firefight.UnitKind.MediumTank, 2, 3)]
	[TestCase(Firefight.UnitKind.LineInfantry, 2, 2)]
	public void UnitCanShootAtItsRangeLimit(Firefight.UnitKind kind, int range, int damage)
	{
		var infantry = new Tile { Id = 0 };
		var support = new Tile { Id = 2, NeighborIds = { 3, 0 } };
		var intermediate = new Tile { Id = 3, Terrain = TerrainType.Mountain, NeighborIds = { 4 } };
		var second = new Tile { Id = 4, NeighborIds = { 5 } };
		var target = new Tile { Id = range == 3 ? 5 : 4 };
		var fight = range == 3
			? CreateFight(infantry, target, support, intermediate, second)
			: CreateFight(infantry, target, support, intermediate);
		fight.AddFriendlyUnit(kind, support);
		target.NeighborIds.Add(30);
		AssertBool(fight.ClickTile(support.Id)).IsTrue();
		AssertInt(fight.GetReachableTiles().Count).IsEqual(0);
		AssertInt(fight.ShotDamageAt(30)).IsEqual(0);
		AssertBool(fight.PreviewShot(30).HasValue).IsFalse();
		var preview = fight.PreviewShot(target.Id).Value;
		AssertInt(preview.Damage).IsEqual(damage);
		AssertInt(preview.RemainingHp).IsEqual(10 - damage);
		AssertInt(fight.ShotDamageAt(target.Id)).IsEqual(damage);
		AssertBool(fight.ClickTile(target.Id)).IsTrue();
		AssertInt(fight.Enemy.Hp).IsEqual(10 - damage);
		AssertInt(fight.FriendlyUnits.Single(unit => unit.Kind == kind).ActionsRemaining).IsEqual(0);
	}

	[TestCase]
	public void FinishingShotShowsOnlyRemainingHealthAsLoss()
	{
		var start = new Tile { Id = 0, NeighborIds = { 1 } };
		var support = new Tile { Id = 2, NeighborIds = { 1 } };
		var fight = CreateFight(start, new Tile { Id = 1 }, support);
		fight.AddFriendlyUnit(Firefight.UnitKind.LineInfantry, support);
		fight.TryBombard(1);
		fight.ClickTile(2);
		fight.ClickTile(1);
		fight.ClickTile(0);

		var preview = fight.PreviewShot(1).Value;
		AssertInt(fight.SelectedUnit.Damage).IsEqual(3);
		AssertInt(preview.Damage).IsEqual(1);
		AssertInt(preview.RemainingHp).IsEqual(0);
		AssertInt(fight.Enemy.Hp).IsEqual(1);
		AssertBool(fight.ClickTile(1)).IsTrue();
		AssertInt(fight.Enemy.Hp).IsEqual(preview.RemainingHp);
		AssertBool(fight.PreviewShot(1).HasValue).IsFalse();
	}

	[TestCase]
	public void EachUnitSpendsAndResetsItsOwnActionPoints()
	{
		var infantry = new Tile { Id = 0, NeighborIds = { 1 } };
		var enemy = new Tile { Id = 1, NeighborIds = { 0 } };
		var tank = new Tile { Id = 2, NeighborIds = { 1 } };
		var gun = new Tile { Id = 3, NeighborIds = { 4 } };
		var destination = new Tile { Id = 4, NeighborIds = { 1 } };
		var fight = CreateFight(infantry, enemy, tank, gun, destination);
		fight.AddFriendlyUnit(Firefight.UnitKind.MediumTank, tank);
		fight.AddFriendlyUnit(Firefight.UnitKind.FieldGun, gun);

		AssertBool(fight.ClickTile(infantry.Id)).IsTrue();
		AssertBool(fight.ClickTile(enemy.Id)).IsTrue();
		AssertBool(fight.ClickTile(tank.Id)).IsTrue();
		AssertInt(fight.SelectedUnit.Hp).IsEqual(20);
		AssertInt(fight.SelectedUnit.ActionsRemaining).IsEqual(3);
		AssertBool(fight.ClickTile(enemy.Id)).IsTrue();
		AssertBool(fight.ClickTile(infantry.Id)).IsFalse();
		AssertBool(fight.ClickTile(gun.Id)).IsTrue();
		AssertBool(fight.ClickTile(destination.Id)).IsTrue();
		AssertInt(fight.SelectedUnit.ActionsRemaining).IsEqual(1);
		AssertBool(fight.ClickTile(enemy.Id)).IsTrue();
		AssertInt(fight.Enemy.Hp).IsEqual(1);

		AssertBool(fight.TryEndPlayerTurn()).IsTrue();
		AssertBool(fight.ResolveEnemyAttack()).IsTrue();
		fight.FinishEnemyTurn();
		foreach (var unit in fight.FriendlyUnits)
		{
			AssertInt(unit.ActionsRemaining).IsEqual(unit.Kind == Firefight.UnitKind.MediumTank ? 3 : 2);
			AssertBool(unit.ShotTarget is null).IsTrue();
		}
	}

	[TestCase]
	public void NextUnitSkipsSpentBlockedAndWaitingUnits()
	{
		var infantry = new Tile { Id = 0, NeighborIds = { 1 } };
		var enemy = new Tile { Id = 1 };
		var gun = new Tile { Id = 2 };
		var tank = new Tile { Id = 3, NeighborIds = { 1 } };
		var fight = CreateFight(infantry, enemy, gun, tank);
		fight.AddFriendlyUnit(Firefight.UnitKind.FieldGun, gun);
		fight.AddFriendlyUnit(Firefight.UnitKind.MediumTank, tank);

		AssertInt(fight.NextUnit().Tile.Id).IsEqual(infantry.Id);
		fight.ClickTile(infantry.Id);
		fight.ClickTile(enemy.Id);
		AssertInt(fight.NextUnit(fight.Friendly.Id).Tile.Id).IsEqual(tank.Id);

		fight.ClickTile(tank.Id);
		fight.WaitSelectedUnit();
		AssertBool(fight.NextUnit() is null).IsTrue();
		AssertBool(fight.ClickTile(tank.Id)).IsTrue();
		AssertInt(fight.SelectedUnit.ActionsRemaining).IsEqual(3);
		AssertBool(fight.NeedsOrders(fight.SelectedUnit)).IsTrue();
		fight.WaitSelectedUnit();

		AssertBool(fight.TryEndPlayerTurn()).IsTrue();
		fight.ResolveEnemyAttack();
		fight.FinishEnemyTurn();
		AssertInt(fight.NextUnit(fight.Friendly.Id).Tile.Id).IsEqual(tank.Id);

		fight.EnableUnlimitedFleetAbilities();
		fight.TryBombard(tank.Id);
		fight.TryBombard(tank.Id);
		fight.TryBombard(tank.Id);
		AssertInt(fight.NextUnit(fight.Friendly.Id).Tile.Id).IsEqual(infantry.Id);
	}

	[TestCase]
	public void EnemyGoesAroundMountainAndFiresAfterTheLastStep()
	{
		var friendly = new Tile { Id = 0 };
		var enemy = new Tile { Id = 1, NeighborIds = { 2, 3 } };
		var mountain = new Tile { Id = 2, Terrain = TerrainType.Mountain, NeighborIds = { 0 } };
		var first = new Tile { Id = 3, NeighborIds = { 4 } };
		var second = new Tile { Id = 4, NeighborIds = { 5 } };
		var firingTile = new Tile { Id = 5, NeighborIds = { 0 } };
		var fight = CreateFight(friendly, enemy, mountain, first, second, firingTile);

		AssertBool(fight.TryEndPlayerTurn()).IsTrue();
		AssertBool(fight.MoveEnemy(out var previous)).IsTrue();
		AssertInt(previous.Id).IsEqual(first.Id);
		AssertInt(fight.Enemy.Tile.Id).IsEqual(second.Id);
		AssertBool(fight.ResolveEnemyAttack()).IsFalse();
		fight.FinishEnemyTurn();

		AssertBool(fight.TryEndPlayerTurn()).IsTrue();
		AssertBool(fight.MoveEnemy(out previous)).IsTrue();
		AssertInt(previous.Id).IsEqual(second.Id);
		AssertInt(fight.Enemy.Tile.Id).IsEqual(firingTile.Id);
		AssertInt(fight.Friendly.Hp).IsEqual(10);
		AssertBool(fight.ResolveEnemyAttack()).IsTrue();
		AssertInt(fight.Friendly.Hp).IsEqual(7);
		AssertBool(fight.ResolveEnemyAttack()).IsFalse();
	}

	[TestCase]
	public void EnemyBreaksTiesByHealthThenSwitchesTargetsAfterAKill()
	{
		var infantry = new Tile { Id = 0 };
		var enemy = new Tile { Id = 1, NeighborIds = { 0, 2, 3 } };
		var tank = new Tile { Id = 2 };
		var gun = new Tile { Id = 3 };
		var fight = CreateFight(infantry, enemy, tank, gun);
		fight.AddFriendlyUnit(Firefight.UnitKind.MediumTank, tank);
		fight.AddFriendlyUnit(Firefight.UnitKind.FieldGun, gun);
		fight.TryBombard(gun.Id);

		AssertBool(fight.TryEndPlayerTurn()).IsTrue();
		AssertBool(fight.ResolveEnemyAttack(out var target)).IsTrue();
		AssertInt(target.Id).IsEqual(gun.Id);
		fight.FinishEnemyTurn();

		AssertBool(fight.TryEndPlayerTurn()).IsTrue();
		AssertBool(fight.ResolveEnemyAttack(out target)).IsTrue();
		AssertInt(target.Id).IsEqual(infantry.Id);
	}

	[TestCase]
	public void FriendlyProductionNeedsASpaceAndKeepsSquadsIndependent()
	{
		var infantry = new Tile { Id = 0 };
		var occupied = new Tile { Id = 2 };
		var mountain = new Tile { Id = 3, Terrain = TerrainType.Mountain };
		var spawn = new Tile { Id = 4, NeighborIds = { 5 } };
		var fight = CreateFight(infantry, new Tile { Id = 1 }, occupied, mountain, spawn, new Tile { Id = 5 });
		fight.AddFriendlyUnit(Firefight.UnitKind.MediumTank, occupied);
		fight.AddFriendlyUnit(Firefight.UnitKind.Infantry, fight.LandingZone);
		fight.LandingZone.NeighborIds.AddRange([2, 3]);
		AssertBool(fight.Produce(91, Firefight.UnitKind.Infantry) is null).IsTrue();
		AssertInt(fight.Requisition).IsEqual(10);
		AssertBool(fight.HasProductionOrder).IsFalse();

		fight.LandingZone.NeighborIds.Add(4);
		AssertBool(fight.HasProductionOrder).IsTrue();
		fight.WaitForProduction();
		AssertBool(fight.HasProductionOrder).IsFalse();
		AssertBool(fight.CanProduce(91, Firefight.UnitKind.Infantry)).IsTrue();
		var reinforcement = fight.Produce(91, Firefight.UnitKind.Infantry);
		AssertInt(reinforcement.Tile.Id).IsEqual(4);
		AssertInt(reinforcement.ActionsRemaining).IsEqual(0);
		AssertInt(fight.Requisition).IsEqual(0);
		AssertBool(fight.Produce(91, Firefight.UnitKind.Infantry) is null).IsTrue();
		AssertBool(fight.ClickTile(4)).IsFalse();
		AssertBool(fight.ClickTile(5)).IsFalse();
		AssertBool(fight.NextUnit()?.Tile == fight.LandingZone).IsTrue();

		fight.TryEndPlayerTurn();
		fight.ResolveEnemyAttack();
		fight.FinishEnemyTurn();
		AssertInt(fight.Requisition).IsEqual(10);
		AssertInt(fight.GetUnit(reinforcement.Id).ActionsRemaining).IsEqual(2);
		AssertBool(fight.ClickTile(4)).IsTrue();
		AssertBool(fight.ClickTile(5)).IsTrue();
		AssertInt(fight.Friendly.Tile.Id).IsEqual(0);
		AssertInt(fight.Friendly.ActionsRemaining).IsEqual(2);
		AssertInt(fight.GetUnit(reinforcement.Id).ActionsRemaining).IsEqual(1);
	}

	[TestCase(Firefight.UnitKind.FieldGun, 2)]
	[TestCase(Firefight.UnitKind.MediumTank, 3)]
	[TestCase(Firefight.UnitKind.Kestrel, 4)]
	public void SupportProductionRequiresSavedRequisition(Firefight.UnitKind kind, int actions)
	{
		var fight = CreateFight(new Tile { Id = 0 }, new Tile { Id = 1 }, new Tile { Id = 2 }, new Tile { Id = 3 });
		fight.LandingZone.NeighborIds.AddRange([2, 3]);

		foreach (int balance in new[] { 10, 20, 30 })
		{
			AssertInt(fight.Requisition).IsEqual(balance);
			AssertBool(fight.CanProduce(91, kind)).IsEqual(balance >= 30);
			AssertBool(fight.Produce(91, Firefight.UnitKind.Militia) is null).IsTrue();
			if (balance < 30)
				AssertBool(fight.Produce(91, kind) is null).IsTrue();

			AssertBool(fight.TryEndPlayerTurn()).IsTrue();
			AssertBool(fight.Produce(91, kind) is null).IsTrue();
			AssertInt(fight.Requisition).IsEqual(balance);
			fight.ResolveEnemyAttack();
			fight.FinishEnemyTurn();
			fight.FinishEnemyTurn();
		}

		AssertBool(fight.HasProductionOrder).IsTrue();
		var reinforcement = fight.Produce(91, kind);
		AssertBool(reinforcement.Kind == kind).IsTrue();
		AssertBool(reinforcement.Tile == fight.LandingZone).IsTrue();
		AssertInt(reinforcement.ActionsRemaining).IsEqual(0);
		AssertInt(fight.Requisition).IsEqual(10);
		AssertBool(fight.HasProductionOrder).IsFalse();
		AssertBool(fight.Produce(91, Firefight.UnitKind.Infantry) is null).IsTrue();
		AssertInt(fight.Requisition).IsEqual(10);

		AssertBool(fight.TryEndPlayerTurn()).IsTrue();
		fight.ResolveEnemyAttack();
		fight.FinishEnemyTurn();
		AssertInt(fight.GetUnit(reinforcement.Id).Hp).IsEqual(kind == Firefight.UnitKind.MediumTank ? 20 : 10);
		AssertInt(fight.GetUnit(reinforcement.Id).ActionsRemaining).IsEqual(actions);
	}

	[TestCase]
	public void EnemyProducesOneSquadAfterItsTurnAndUsesItOnTheNextTurn()
	{
		var friendly = new Tile { Id = 0 };
		var enemy = new Tile { Id = 1, NeighborIds = { 0 } };
		var city = new Tile { Id = 31, Terrain = TerrainType.City, NeighborIds = { enemy.Id, friendly.Id } };
		var fight = CreateFight(friendly, enemy, city);

		AssertBool(fight.TryEndPlayerTurn()).IsTrue();
		AssertBool(fight.ResolveEnemyAttack()).IsTrue();
		var reinforcement = fight.FinishEnemyTurn().Single();
		AssertBool(reinforcement.Tile == city).IsTrue();
		AssertInt(reinforcement.ActionsRemaining).IsEqual(0);
		AssertInt(fight.Friendly.Hp).IsEqual(7);
		AssertInt(fight.EnemyUnits.Count()).IsEqual(2);
		AssertInt(fight.FinishEnemyTurn().Count).IsEqual(0);

		AssertBool(fight.TryEndPlayerTurn()).IsTrue();
		AssertInt(fight.GetUnit(reinforcement.Id).ActionsRemaining).IsEqual(2);
		AssertBool(fight.ResolveEnemyAttack()).IsTrue();
		AssertBool(fight.ResolveEnemyAttack()).IsTrue();
		AssertInt(fight.FinishEnemyTurn().Count).IsEqual(0);
		AssertInt(fight.EnemyUnits.Count()).IsEqual(2);
		AssertInt(fight.Friendly.Hp).IsEqual(1);
	}

	[TestCase]
	public void TankMovementAreaIncludesCrossingsAndShrinksWithRemainingActions()
	{
		var line = Enumerable.Range(0, 5).Select(id => new Tile { Id = id, NeighborIds = { id + 1 } }).ToArray();
		var fight = CreateFight(line[2], new Tile { Id = 9 }, line[0], line[1], line[3], line[4]);
		fight.AddFriendlyUnit(Firefight.UnitKind.MediumTank, line[0]);
		AssertBool(fight.ClickTile(0)).IsTrue();

		var destinations = fight.GetReachableTiles(out var area);
		AssertInt(destinations[3]).IsEqual(3);
		AssertBool(destinations.ContainsKey(2)).IsFalse();
		AssertBool(area.ToHashSet().SetEquals(line.Take(4))).IsTrue();

		AssertBool(fight.ClickTile(1)).IsTrue();
		destinations = fight.GetReachableTiles(out area);
		AssertInt(destinations[3]).IsEqual(2);
		AssertBool(area.ToHashSet().SetEquals(line.Skip(1).Take(3))).IsTrue();
	}

	[TestCase]
	public void UnitWithOnlyAnOccupiedExitCanStillMovePastIt()
	{
		var infantry = new Tile { Id = 0, NeighborIds = { 2 } };
		var tank = new Tile { Id = 2, NeighborIds = { 3 } };
		var destination = new Tile { Id = 3 };
		var fight = CreateFight(infantry, new Tile { Id = 1 }, tank, destination);
		var occupyingUnit = fight.AddFriendlyUnit(Firefight.UnitKind.MediumTank, tank);

		AssertInt(fight.NextUnit().Id).IsEqual(fight.Friendly.Id);
		AssertBool(fight.ClickTile(infantry.Id)).IsTrue();
		AssertBool(fight.GetReachableTiles().ContainsKey(tank.Id)).IsFalse();
		AssertInt(fight.GetMovementPath(destination.Id)[1].Id).IsEqual(tank.Id);
		AssertBool(fight.ClickTile(destination.Id)).IsTrue();
		AssertInt(fight.Friendly.Tile.Id).IsEqual(destination.Id);
		AssertInt(fight.GetUnit(occupyingUnit.Id).Tile.Id).IsEqual(tank.Id);
	}

	[TestCase]
	public void EnemyCanMoveThroughAReinforcementButCannotStopOnIt()
	{
		var friendly = new Tile { Id = 0 };
		var enemy = new Tile { Id = 1 };
		var spawn = new Tile { Id = 2 };
		var destination = new Tile { Id = 3, NeighborIds = { 0 } };
		var city = new Tile { Id = 31, Terrain = TerrainType.City, NeighborIds = { spawn.Id } };
		var fight = CreateFight(friendly, enemy, spawn, destination, city);
		fight.AddCityGarrison(city);
		fight.TryEndPlayerTurn();
		fight.ResolveEnemyAttack();
		var reinforcement = fight.FinishEnemyTurn().Single();

		enemy.NeighborIds.Add(spawn.Id);
		spawn.NeighborIds.Add(destination.Id);
		fight.TryEndPlayerTurn();
		AssertBool(fight.MoveEnemy(out var previous)).IsTrue();
		AssertInt(previous.Id).IsEqual(spawn.Id);
		AssertInt(fight.Enemy.Tile.Id).IsEqual(destination.Id);
		AssertInt(fight.GetUnit(reinforcement.Id).Tile.Id).IsEqual(spawn.Id);
		AssertBool(fight.ResolveEnemyAttack()).IsFalse();
		AssertBool(fight.MoveEnemy(out _)).IsFalse();
		AssertInt(fight.GetUnit(reinforcement.Id).Tile.Id).IsEqual(spawn.Id);
	}

	[TestCase]
	public void EnemySkipsBlockedCityAndProducesOnlyOneUnit()
	{
		var city = new Tile { Id = 42, Terrain = TerrainType.City, NeighborIds = { 2, 3 } };
		var fight = CreateFight(new Tile { Id = 0 }, new Tile { Id = 1 }, city, new Tile { Id = 2 }, new Tile { Id = 3 });
		fight.TryEndPlayerTurn();
		fight.ResolveEnemyAttack();
		AssertBool(fight.FinishEnemyTurn().Single().Tile == city).IsTrue();
	}

	private static Firefight CreateFight(Tile friendly, Tile enemy, params Tile[] otherTiles)
	{
		var zone = new Tile { Id = 91 };
		var city = new Tile { Id = 30, Terrain = TerrainType.City };
		var board = otherTiles.Append(friendly).Append(enemy).Append(zone).Append(city);
		// Keep the isolated city in play without letting it introduce reinforcements.
		return new Firefight(friendly, enemy, board.ToDictionary(tile => tile.Id), zone, generatorTile: city);
	}
}
