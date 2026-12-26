# Worldbreaker visual context

Visual direction for units, fleets and the battlefield. See [Game pillars](GAME_PILLARS.md) for tone and [Game design](GAME_DESIGN.md) for gameplay and player information.

## Art direction

- **Infantry.** Start with five soldiers in a firing line on one tile. Gas masks conceal faces, and long tailored coats give the squad a slick silhouette. Use the Death Korps of Krieg as a reference for the masked siege-infantry look.
- **Faction cues.** The invaders and rebels share field-grey kit and look like they come from the same military. Use faction highlights on shoulder plates, helmets and around the squad's base, taking cues from *Company of Heroes*. The invading faction uses blue highlights.
- **Tanks and artillery.** Mix low, sleek armour with tall siege machines.
- **Tone.** Aim for 80% serious military design and 20% absurdity.

### Orbital fleet

- **Silhouette.** Give Gothic battleships the profile of an orbital siege weapon. Long, aggressive, blade-like hulls and heavily armoured undersides should read clearly at orbit zoom.
- **Materials.** Use weathered gunmetal, restrained accents of tarnished brass and recessed lighting.
- **Scale.** Tiny windows, repeated structural details and slow, deliberate movement convey enormous size. Use Super Star Destroyers as a reference for scale and presence.
- **Motion.** Ships follow independent orbital paths with their bows pointing along their direction of travel and their guns facing the planet.

## Current prototypes

- **Infantry.** Tapered board markers use blue for the invading force and red-orange for the rebels. [Infantry presenter](scripts/InfantryPresenter.cs)
- **Invading base.** A low bunker with a blue stripe sits on the continent's eastern coast. [Base prefab](prefabs/base_building.tscn)
- **Orbital ships.** Overlapping steel plates enclose a low citadel and rows of brass-framed windows. Three blue drives sit aft. Amber flashes mark the guns facing the planet. [Spaceship prefab](prefabs/spaceship.tscn)
- **Battlefield.** A thin blue glow outlines the tiled globe against distant stars. As the camera zooms in, the stars fade into a muted blue sky and haze softens distant terrain. [Battle scene](scenes/BattleScene.tscn)

## Open visual decisions

- Which vehicle roles get low or tall silhouettes.
- Rebel highlight colour and markings.
- Battleship ornament and weathering beyond the prototype.
- Where to place the absurd details and which visual traits to avoid.
