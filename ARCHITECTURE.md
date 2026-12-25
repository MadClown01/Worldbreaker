# Worldbreaker architecture

## Scene composition

- [BattleScene](scenes/BattleScene.tscn) is the main scene. It contains a camera, a directional light and the first [tile instance](prefabs/tile.tscn). The bootstrapper builds the hex grid from the same prefab.

## Model, view and presenter

- **Models** own gameplay state and rules independently of the scene tree. [Tile](scripts/systems/Tile.cs) stores geometry and neighbour IDs. [Firefight](scripts/systems/Firefight.cs) owns the infantry, selection, target eligibility and shot resolution.
- **Views** render state and report input. The [tile view](Tile.cs) builds a mesh from the tile geometry and adds a pickable collision shape on occupied hexes.
- **Presenters** connect models to views. [TilePresenter](scripts/TilePresenter.cs) binds a tile model to its view, forwards clicks by tile ID and updates the infantry marker's label and tile highlight.

## Scene wiring

- In `_Ready()`, the [battle scene bootstrapper](scripts/BattleScene.cs) creates the models and binds the tile views. On a click, it passes the tile ID to the firefight model and refreshes both presenters after an accepted action.
