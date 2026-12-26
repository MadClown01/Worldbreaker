# Worldbreaker visual context

Visual direction for units, fleets and the battlefield. See [Game pillars](GAME_PILLARS.md) for tone and [Game design](GAME_DESIGN.md) for gameplay and player information.

## Art direction

- **Infantry.** Start with five soldiers in a firing line on one tile. Gas masks conceal faces, and long tailored coats give the squad a slick silhouette. Use the Death Korps of Krieg as a reference for the masked siege-infantry look.
- **Faction cues.** The invaders and rebels share field-grey kit and look like they come from the same military. Use faction highlights on shoulder plates, helmets and around the squad's base, taking cues from *Company of Heroes*. The invading faction uses blue highlights.
- **Tanks and artillery.** Mix low, sleek armour with tall siege machines.
- **Orbital fleet.** Massive, ornate Gothic battleships with long, blade-like hulls that read clearly at orbit zoom. Use Super Star Destroyers as a reference for scale and presence.
- **Tone.** Aim for 80% serious military design and 20% absurdity.

## Current prototypes

- **Infantry.** Tapered board markers use blue for the invading force and red-orange for the rebels. [Infantry presenter](scripts/InfantryPresenter.cs)
- **Orbital ships.** Simple grey hulls have pointed noses, short wings and blue engines. A small amber spark briefly lights the left hull and wing. [Spaceship prefab](prefabs/spaceship.tscn)
- **Battlefield.** A tiled globe shows grass, mountains, ocean and ice against a dark background. [Battle scene](scenes/BattleScene.tscn)

## Open visual decisions

- Which vehicle roles get low or tall silhouettes.
- Rebel highlight colour and markings.
- Battleship ornament, materials and wear.
- Where to place the absurd details and which visual traits to avoid.
