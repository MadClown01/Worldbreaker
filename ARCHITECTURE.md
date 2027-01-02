# Worldbreaker architecture

## Scene composition

- [BattleScene](scenes/BattleScene.tscn) is the main scene. The bootstrapper builds the planet from the [tile prefab](prefabs/tile.tscn) and positions the [orbit camera](scripts/BattleCamera.cs) over the landing choices, then the deployed force.
- Open [TerrainGallery](scenes/TerrainGallery.tscn) and press F6 to compare hexagons and pentagons. Cities appear only on hexagons in the gallery. The bottom strip previews the [shared ground colours and lighting](scripts/BiomeSurface.cs) from ice to desert. Left-drag to pan and scroll to zoom.

## Model, view and presenter

- **Models** own gameplay state and rules independently of the scene tree. [Tile](scripts/systems/Tile.cs) stores geometry and neighbour IDs. [Firefight](scripts/systems/Firefight.cs) owns unit positions, movement and attack eligibility, and shot resolution.
- [Hexasphere](scripts/systems/Hexasphere.cs) subdivides an icosahedron and turns the triangle centres into shared tile corners. The original 12 vertices become pentagons.
- **Views** render state and report input. The [tile view](Tile.cs) builds its mesh and collision shape from the tile geometry. Selection, reachable destinations and valid targets determine which hexes accept input.
- Cities and the landing zone share a [dashed control outline](scripts/CityMesh.cs) driven by Firefight. The [site marker](scripts/IncomeMarker.cs) shows city income or the landing zone icon in faction colours. The unit presenter hides the central towers only while a unit is present.
  The [original](legacy/CityMesh.cs.txt) and [first Foundry Hive](legacy/FoundryHiveV1.cs.txt) generators are archived outside the build.
- **Presenters** connect models to views. [UnitPresenter](scripts/UnitPresenter.cs) positions each unit on the terrain and owns its [badge](scripts/UnitBadge.cs). The battle scene projects unit positions into the HUD after camera movement and refreshes badge state when orders resolve.

## Scene wiring

- Left-drag orbits the planet. Middle-drag down tilts up to 75° around the centred surface point. Drag up to reduce tilt or press Backspace to restore top-down at the same location and zoom.
- The [battle scene](scripts/BattleScene.cs) raycasts during the physics update, using left-click for selection or bombardment targeting and right-click for movement or shooting orders.
