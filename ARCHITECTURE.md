# Worldbreaker architecture

## Scene composition

- [BattleScene](scenes/BattleScene.tscn) is the main scene. It contains a camera, a directional light and the first [tile instance](prefabs/tile.tscn). The bootstrapper builds the hex grid from the same prefab.

## Model, view and presenter

- **Models** own gameplay state and rules independently of the scene tree. [Tile](scripts/systems/Tile.cs) stores geometry and neighbour IDs. [Firefight](scripts/systems/Firefight.cs) owns infantry positions, movement and attack eligibility, and shot resolution.
- **Views** render state and report input. The [tile view](Tile.cs) builds its mesh and collision shape from the tile geometry. Selection, reachable destinations and valid targets determine which hexes accept input.
- **Presenters** connect models to views. [InfantryPresenter](scripts/InfantryPresenter.cs) updates each infantry marker and label as the unit moves or dies.

## Scene wiring

- In `_Ready()`, the [battle scene bootstrapper](scripts/BattleScene.cs) creates the models and binds the tile views. On a click, it passes the tile ID to the firefight model and refreshes the board and infantry after an accepted action.
