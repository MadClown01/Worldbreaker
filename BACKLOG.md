# Backlog

## Immediate proof of concept — two-hex firefight

- [x] Add a tile scene to the battlefield.
- [x] Implement mesh construction from a tile's centre and vertices.
- [x] Connect one tile model to its view using the [scene wiring](ARCHITECTURE.md#scene-wiring).
- [x] Build a spherical board of hexes and pentagons with a working orbit camera.
- [x] Place one Assault Infantry squad per side on separate hexes.
- [x] Select the friendly unit and indicate the enemy as a valid target.
- [ ] Playtest in the Godot editor and confirm that firing at the enemy visibly reduces its HP.
- [ ] Playtest End Turn and confirm that the enemy's shot lowers friendly HP before control returns.

## Later work

### Asset workflow

- [ ] Automate the three [unit preview views](VISUAL_CONTEXT.md#infantry-modelling-workflow) for each new model.
- [ ] Provide one command to build, check formatting, finish Godot import and run the relevant GdUnit tests.

### Opening the invasion

- [ ] Start the invasion with a small expeditionary force at a single landing site.
- [ ] Play through a full turn cycle and verify that players can identify which units can act.

### Base and reinforcements

- [ ] Allow the player to place buildings directly at a single base.
- [x] Grant requisition each turn and deduct unit costs when reinforcements deploy.
- [ ] Verify that all reinforcements enter play at the base.
- [ ] Lose every ground unit with the base intact and verify that the player can still deploy reinforcements within budget.
- [x] Show the requisition balance, income and deployment costs.
- [ ] Show infrastructure requirements for deployment.
- [ ] Verify that developing surface infrastructure unlocks a more powerful unit for deployment.

### Ground combat

- [x] Replace infantry markers with [five-soldier squads](VISUAL_CONTEXT.md#infantry).
- [ ] Verify that players can recognise infantry and distinguish factions at gameplay zoom.
- [ ] Add tanks and artillery alongside infantry on a fully visible battlefield.
- [x] Allow movement and an attack in the same turn while enforcing one unit per hex.
- [x] Trigger automatic overwatch fire when an enemy moves into range.
- [ ] Verify that wounded units retain their full damage potential.
- [ ] Show the damage range and its probability before the player commits to an attack.
- [ ] Resolve attacks using the same damage distribution as the preview and show the actual damage dealt.

### Fleet suppression

- [ ] Display the current Fleet suppression percentage and the threshold for orbital abilities.
- [ ] Show which enemy buildings contribute to Fleet suppression.
- [ ] Calculate suppression from surviving defence buildings.
- [ ] Grant the rebels fleet abilities as their fleet arrives and verify that each fleet can suppress the other.
- [ ] Verify that destroying an orbital defence weapon or shield generator reduces suppression and that crossing the threshold unlocks orbital abilities.

### Planetary conquest

- [ ] Verify that losing the base ends the invasion without any campaign penalty.
- [ ] Design two planetary objectives and playtest whether they reward different strategies.
- [ ] Show the planet’s victory condition before deployment and track progress during the invasion.
- [ ] Define contrasting rebel tactics and the objectives each prioritises.

### Galaxy campaign

- [ ] Define how Fleet strength affects the ability to breach planetary defences.
- [ ] Show each target’s defences and conquest rewards alongside current Fleet strength.
- [ ] Test a campaign route where conquering a rim world increases Fleet strength for an invasion of an inner world.
