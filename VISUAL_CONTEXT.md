# Worldbreaker visual context

Visual direction for units, fleets and the battlefield. See [Game pillars](GAME_PILLARS.md) for tone and [Game design](GAME_DESIGN.md) for gameplay and player information.

## Art direction

- **Tanks and artillery.** Mix low, sleek armour with tall siege machines.
- **Tone.** Aim for 80% serious military design and 20% absurdity.

### Infantry

Use [09 Black B — Balanced proportions](concept-art/09-black-b-balanced-proportions.png) as the primary modelling reference. Combine the masked siege infantry of the Death Korps of Krieg with H.R. Giger’s biomechanical forms.

- **Formation.** Place five soldiers in a firing line on one hex.
- **Silhouette.** Pair long, tailored black greatcoats with flared steel helmets, broad shoulder plates and heavy boots.
- **Proportions.** Slightly exaggerate helmets, goggles, hands and boots to keep the figures readable at gameplay zoom.
- **Equipment.** Give each soldier a round-lensed gas mask, ribbed breathing tubes, ribcage armour and a compact military backpack.
- **Materials.** Use restrained painted edge highlights to distinguish black wool, dark leather and weathered gunmetal.
- **Faction cues.** Both sides wear the same kit. Use helmet stripes and shoulder plates to identify factions, taking cues from *Company of Heroes*. Use blue for invaders and provisionally use red-orange for rebels.

### Orbital fleet

- **Silhouette.** Give Gothic battleships the profile of an orbital siege weapon. Long, aggressive, blade-like hulls and heavily armoured undersides should read clearly at orbit zoom.
- **Materials.** Use weathered gunmetal, restrained accents of tarnished brass and recessed lighting.
- **Scale.** Tiny windows, repeated structural details and slow, deliberate movement convey enormous size. Use Super Star Destroyers as a reference for scale and presence.
- **Motion.** Ships follow independent orbital paths with their bows pointing along their direction of travel and their guns facing the planet.

## Current prototypes

- **Support units.** The field gun has a short barrel, two wheels and split trails. The medium tank has a low tracked hull and rounded turret. [Field gun prefab](prefabs/field_gun.tscn) · [Medium tank prefab](prefabs/medium_tank.tscn)

- **Infantry.** Three soldiers stand in front and two behind. Squads face the final step of a move or the target of a shot and keep that heading between actions. [Rifleman model](assets/infantry.glb) · [Infantry presenter](scripts/UnitPresenter.cs)
- **Bases.** Both sides use a low bunker with a blue stripe for the invaders and a red-orange stripe for the rebels. [Base prefab](prefabs/base_building.tscn)
- **Orbital ships.** Overlapping steel plates enclose a low citadel and rows of brass-framed windows. Three blue drives sit aft. Amber flashes mark the guns facing the planet. [Spaceship prefab](prefabs/spaceship.tscn)
- **Battlefield.** A thin blue glow outlines the tiled globe against distant stars. As the camera zooms in, the stars fade into a muted blue sky and haze softens distant terrain. [Battle scene](scenes/BattleScene.tscn)

## Open visual decisions

- Which vehicle roles get low or tall silhouettes.
- Rebel highlight colour and markings.
- Battleship ornament and weathering beyond the prototype.
- Where to place the absurd details and which visual traits to avoid.
