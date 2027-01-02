# Worldbreaker architecture

## Scene composition

- [BattleScene](scenes/BattleScene.tscn) is the main scene. The bootstrapper builds the planet from the [tile prefab](prefabs/tile.tscn) and positions the [orbit camera](scripts/BattleCamera.cs) over the landing choices, then the deployed force.
- Open [TerrainGallery](scenes/TerrainGallery.tscn) and press F6 to compare hexagons and pentagons. Cities appear only on hexagons in the gallery. The bottom strip previews the [shared ground colours and lighting](scripts/BiomeSurface.cs) from ice to desert. Left-drag to pan and scroll to zoom.

## Model, view and presenter

- **Models** own gameplay state and rules independently of the scene tree. [Tile](scripts/systems/Tile.cs) stores geometry and neighbour IDs. [Firefight](scripts/systems/Firefight.cs) owns unit positions, movement and attack eligibility, and shot resolution.
- [Hexasphere](scripts/systems/Hexasphere.cs) subdivides an icosahedron and turns the triangle centres into shared tile corners. The original 12 vertices become pentagons.
- **Views** render state and report input. The [tile view](Tile.cs) builds its mesh and collision shape from the tile geometry. Selection, reachable destinations and valid targets determine which hexes accept input.
- Cities and the landing zone share a [dashed control outline](scripts/CityMesh.cs) driven by Firefight. The [site marker](scripts/IncomeMarker.cs) shows a faction-coloured drop icon with a separate income tag for cities. Firefight supplies the arrival tile for both preview and production. The unit presenter hides the central towers only while a unit is present.
  The [original](legacy/CityMesh.cs.txt) and [first Foundry Hive](legacy/FoundryHiveV1.cs.txt) generators are archived outside the build.
- The [landing preview](scripts/LandingPreview.cs) uses the [movement boundary](scripts/MovementBoundary.cs) to trace eligible regions. Its models share unit placement code and have no selection hitboxes.
- **Presenters** connect models to views. [UnitPresenter](scripts/UnitPresenter.cs) positions each unit on the terrain and owns its [badge](scripts/UnitBadge.cs). The battle scene projects unit positions into the HUD after camera movement and refreshes badge state when orders resolve.

## Scene wiring

- [BattleCamera](scripts/BattleCamera.cs) tilts around the centred surface point. See [camera controls](PROTOTYPE.md#battlefield-and-camera).
- The [battle scene](scripts/BattleScene.cs) raycasts during the physics update, using left-click for selection or bombardment targeting and right-click for movement or shooting orders.
