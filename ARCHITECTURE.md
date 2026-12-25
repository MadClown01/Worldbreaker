# Worldbreaker architecture

## Scene composition

- [BattleScene](scenes/BattleScene.tscn) is the main scene. It contains a camera, a directional light and one [tile instance](prefabs/tile.tscn).
- The current prototype has separate tile data and rendering scripts. The presenter and scene bootstrapper are planned.

## Model, view and presenter

- **Models** own gameplay state and rules. [Worldbreaker.Systems.Tile](scripts/systems/Tile.cs) stores the centre, vertices, neighbour IDs and pentagon flag. Models refer to neighbouring tiles by ID and work independently of the scene tree.
- **Views** are Godot nodes that render state and report input. The [tile view](Tile.cs) extends `Area3D` and builds an `ArrayMesh` from the tile centre and vertices.
- **Presenters** connect models to views. A `TilePresenter` will bind a tile to its view, translate input into model operations and refresh the view when state changes.

## Planned scene wiring

- In `_Ready()`, a battle scene bootstrapper will create the models and presenters and pass each presenter its model and view.
- For example, when a player clicks a tile, the view emits a signal. The presenter asks the model to apply the action, then updates the view with the result.
