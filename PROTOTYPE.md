# Worldbreaker prototype

Current rules and controls for a single invasion. See [game design](GAME_DESIGN.md) for longer-term plans.

## Battlefield and camera

- Friendly units start on separate tiles adjacent to their base. Left-drag orbits the planet, W/S changes latitude, A/D changes longitude and the mouse wheel zooms.
- Releasing a moving drag lets the view coast and slow to a stop. A new drag stops the coast.
- Hovering over a tile shows its number and terrain, including pine forest where present. Hexagons and pentagons share one sequence starting at 0, assigned in planet generation order.
- Six small spaceships orbit the planet. They fade in at maximum zoom-out and fade out when the player zooms back in.

## Unit orders

- Capitalize the first letter of every word in player-facing unit names. Use the same name for a unit type on both sides. Store the names in [unit_names.tres](resources/unit_names.tres) and use that spelling wherever a unit name appears in the UI.
- The player starts with Assault Infantry, a Field Gun and a Harrow. Left-click a friendly unit to select it. A boundary shows how far it can move with its remaining action points. Right-click an empty tile inside the boundary to move or a valid target to fire.
- The player sees each unit’s action points. The Harrow starts with 20 HP and gets three action points per turn. The Kestrel missile gunship starts with 10 HP and gets four action points per turn. Other units start with 10 HP and get two action points per turn. Moving costs one point per tile. A unit can fire once while it has a point left, and firing spends its remaining points.
- Players can see how many units need orders, including the selected unit. Badges distinguish units awaiting orders, skipped units and units without legal actions. Selection, remaining AP and overwatch are shown independently.
- Enter cycles through pending units without skipping them, then selects the base if production is available. The production prompt shows Enter only when the base needs selecting. The game selects the next pending decision at turn start and when a decision is resolved. End Turn requires confirmation with Enter or a click.
- Skip Unit (Space) removes the selected unit from cycling for this turn. Selecting it manually restores it to the rotation with its remaining AP.

## Combat and movement

- The player can fire at opposing units, bases and the Shield Generator up to one tile away with Assault Infantry, two with Line Infantry, the Harrow and the Kestrel, and three with the Field Gun. Line Infantry and Militia deal 2 damage per shot. Other units deal 3 damage.
- Hovering over a valid target shows its name, predicted HP loss, HP before and after the shot, and a lethal warning if HP will reach zero. Health bars in the preview and on the target’s badge highlight the same predicted loss.
- Field Gun shells follow the previewed arc, illuminate the ground beneath them and briefly shake the camera on impact.
- Units can move through tiles occupied by other units, with one unit per destination tile. Both bases block movement. Only the Kestrel can cross or hover over oceans and mountains.
- On both sides, a unit ending its turn with an unused shot and at least 1 AP automatically fires once at normal damage when an enemy crosses from outside to inside its range. Skipping preserves overwatch. Starting defenders are ready. New reinforcements are not.
- All defenders triggered on the same step fire together. During enemy movement, the turn indicator shows Overwatch and the volley finishes before a surviving enemy can shoot. Shooting alone never triggers overwatch. A destroyed unit stops immediately and cannot capture a city or attack.
- An eye on a badge means the unit can cover enemy movement. Hovering over a reachable destination previews the path, highlights the defenders that will fire and shows the HP loss. A lethal preview ends at the fatal step.
- Players can see whose turn it is and whether their infantry has used its shot. Militia fire at range 1. Enemy squads pursue the closest reachable friendly unit by distance to a firing position, breaking ties by lower HP and then tile number. They spend up to 2 AP moving and fire once if they have AP left and their target is in range. If no unit is reachable, they can fire at an adjacent friendly base.

## Orbital bombardment

- Orbital Bombardment targets one tile per player turn and deals 7 damage to units and bases on that tile. Fleet abilities remain visible and can be targeted directly. Players see when targeting is active and how to cancel. Unused bombardment prompts a reminder when End Turn becomes available and never blocks ending the turn.
- A 20 HP Shield Generator beside the enemy base blocks movement on its tile and bombardment within two tiles, including its own. Targeting highlights protected tiles in cyan. Clicking one preserves the strike. Destroying the generator with ground fire removes protection immediately.
- Press 1 to select or cancel Orbital Bombardment. Press 0 to enable unlimited fleet ability uses for the current battle.

## Bases, cities and production

- The opposing base is on tile 30. Both structures display the name Base and use the same bunker icon. Their badges show faction, remaining health and requisition per turn. Left-clicking a unit or either base shows its name and current HP. Units also show their remaining and maximum AP, firing range in tiles and damage per shot. Selecting an enemy unit or either base clears any active orders. Escape clears the selection. Units that reach zero HP are removed from the board.
- Destroying the enemy base wins the battle. Losing the friendly base ends it in defeat. Each base starts with 20 HP. The turn indicator shows the result when a base reaches zero HP.
- Each city (28, 43 and 62) starts with an enemy Line Infantry squad. These squads hold position and defend up to two tiles away. On the first player turn only, their overwatch also triggers when a unit moves within range from a tile already in range.
- A unit captures a city by stopping on it. Control persists until the opposing side takes it. Each city shows its owner and requisition value, occupied or empty. Hovering shows how to capture or retain it.
- Each player turn starts with 10 requisition plus 5 per controlled city. Unspent requisition carries over. The HUD shows the current balance and income per turn. Hovering breaks income down by base and controlled cities. The friendly base shows production costs and can produce one unit per turn. Assault Infantry and Line Infantry each cost 10 requisition. The Field Gun, Harrow and Kestrel each cost 30.
- The friendly base joins the order rotation when a unit is affordable and has room to deploy. Skip Production (Space) dismisses the prompt for this turn, and the player can still select it manually to produce. At the end of each enemy turn, the enemy base tries to produce one Assault Infantry squad followed by one Militia squad. Each new unit needs a separate passable, unoccupied adjacent tile. Reinforcements start with 0 AP and can act on their side’s next turn.
