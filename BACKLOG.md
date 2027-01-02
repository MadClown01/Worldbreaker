# Backlog

## Five-minute smoke test in Godot

Repeat after significant changes and before signing off a milestone.

- [ ] Start a battle and identify friendly and enemy units at normal zoom.
- [ ] Move one tile and fire. Check AP, the shot indicator and visible enemy HP loss.
- [ ] Skip another unit and manually reselect it. Move a unit onto a deployment site, then click its tile again and produce infantry. Check selection and readiness after each action.
- [ ] End the turn, watch enemy actions and confirm incoming fire reduces friendly HP. Confirm control returns and identify which units can act.
- [ ] Rotate and zoom the planet. Check that selection stays clear and badges remain readable.

## Completed battlefield setup

- [x] Add a tile scene to the battlefield.
- [x] Implement mesh construction from a tile's centre and vertices.
- [x] Connect one tile model to its view using the [scene wiring](ARCHITECTURE.md#scene-wiring).
- [x] Build a spherical board of hexes and pentagons with a working orbit camera.
- [x] Place one Assault Infantry squad per side on separate hexes.
- [x] Select the friendly unit and indicate the enemy as a valid target.

## Later work

### Asset workflow

- [ ] Automate the three [unit preview views](VISUAL_CONTEXT.md#infantry-modelling-workflow) for each new model.
- [ ] Provide one command to build, check formatting, finish Godot import and run the relevant GdUnit tests.

### Opening the invasion

- [x] Choose a landing zone and deploy the expeditionary force.

### Reinforcements

- [x] Grant requisition each turn and deduct unit costs when reinforcements deploy.
- [x] Test production from controlled cities and landing zones for both sides, including spawn priority, occupied-site fallback and overwatch on arrival.
- [x] Lose every ground unit while holding a deployment point and verify that the player can still deploy reinforcements within budget.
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

- [ ] Verify that losing the last unit and deployment point ends the invasion without any campaign penalty.
- [ ] Design two planetary objectives and playtest whether they reward different strategies.
- [ ] Show the planet’s victory condition before deployment and track progress during the invasion.
- [ ] Define contrasting rebel tactics and the objectives each prioritises.

### Galaxy campaign

- [ ] Define how Fleet strength affects the ability to breach planetary defences.
- [ ] Show each target’s defences and conquest rewards alongside current Fleet strength.
- [ ] Test a campaign route where conquering a rim world increases Fleet strength for an invasion of an inner world.
