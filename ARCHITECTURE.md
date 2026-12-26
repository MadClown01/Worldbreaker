# Worldbreaker architecture

## Scene composition

- [BattleScene](scenes/BattleScene.tscn) is the main scene. The bootstrapper builds the planet from the [tile prefab](prefabs/tile.tscn) and positions the [orbit camera](scripts/BattleCamera.cs) over the starting units.

## Model, view and presenter

- **Models** own gameplay state and rules independently of the scene tree. [Tile](scripts/systems/Tile.cs) stores geometry and neighbour IDs. [Firefight](scripts/systems/Firefight.cs) owns infantry positions, movement and attack eligibility, and shot resolution.
- [Hexasphere](scripts/systems/Hexasphere.cs) subdivides an icosahedron and turns the triangle centres into shared tile corners. The original 12 vertices become pentagons.
- **Views** render state and report input. The [tile view](Tile.cs) builds its mesh and collision shape from the tile geometry. Selection, reachable destinations and valid targets determine which hexes accept input.
- **Presenters** connect models to views. [InfantryPresenter](scripts/InfantryPresenter.cs) positions each squad on the terrain, updates its label and removes it when the unit dies.

## Scene wiring

- The orbit camera distinguishes clicks from drags. The [battle scene](scripts/BattleScene.cs) raycasts during the physics update, using left-click for selection or bombardment targeting and right-click for movement or shooting orders.
