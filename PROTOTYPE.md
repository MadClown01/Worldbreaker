# Worldbreaker prototype

Current rules and controls for a single invasion. See [game design](GAME_DESIGN.md) for longer-term plans.

## Battlefield and camera

- Select a tile inside a cyan perimeter, at least two steps from each enemy city. White outlines the valid tile under the pointer. A gold outline and beacon mark your selection. Check the translucent starting formation, then click Deploy or press Enter to land.
- Press Esc to pause during landing or battle. If targeting or inspecting on your turn, Esc cancels that first. Press Esc again or choose Resume to continue. Restart returns to landing selection and discards the current battle.
- Left-drag orbits the planet, W/S changes latitude, A/D changes longitude and the mouse wheel zooms.
- Hold E or middle-drag down to increase tilt to 75°. Hold Q or middle-drag up to reduce tilt. Backspace restores the top-down view at the same location and zoom.
- Releasing a moving drag lets the view coast and slow to a stop. A new drag stops the coast.
- Hovering over a tile shows its number and terrain, including pine forest where present. Hexagons and pentagons share one sequence starting at 0, assigned in planet generation order.
- Six small spaceships orbit the planet. They fade in at maximum zoom-out and fade out when the player zooms back in.

## Unit orders

- Capitalize the first letter of every word in player-facing unit names. Use the same name for a unit type on both sides. Store the names in [unit_names.tres](resources/unit_names.tres) and use that spelling wherever a unit name appears in the UI.
- The player starts with Assault Infantry, a Field Gun and a Harrow. Left-click a friendly unit to select it. A boundary shows how far it can move with its remaining action points. Right-click an empty tile inside the boundary to move or a valid target to fire.
- The player sees each unit’s action points. The Harrow starts with 20 HP and gets three action points per turn. The Kestrel missile gunship starts with 10 HP and gets four action points per turn. Other units start with 10 HP and get two action points per turn. Moving costs one point per tile. A unit can fire once while it has a point left, and firing spends its remaining points.
- Players can see how many units need orders, including the selected unit. Badges distinguish units awaiting orders, skipped units and units without legal actions. Selection, remaining AP and overwatch are shown independently.
- Enter cycles through pending units without skipping them, then selects a controlled site with room for an affordable reinforcement. The game selects the next pending decision at turn start and when a decision is resolved. End Turn requires confirmation with Enter or a click.
- Skip Unit (Space) removes the selected unit from cycling for this turn. Selecting it manually restores it to the rotation with its remaining AP.

## Combat and movement

- The player can fire at opposing units and the Shield Generator up to one tile away with Assault Infantry, two with Line Infantry, the Harrow and the Kestrel, and three with the Field Gun. Line Infantry and Militia deal 2 damage per shot. Other units deal 3 damage.
- Hovering over a valid target shows its name, predicted HP loss, HP before and after the shot, and a lethal warning if HP will reach zero. Health bars in the preview and on the target’s badge highlight the same predicted loss.
- Field Gun shells follow the previewed arc, illuminate the ground beneath them and briefly shake the camera on impact.
- Units can move through tiles occupied by other units, with one unit per destination tile. Only the Kestrel can cross or hover over oceans and mountains.
- On both sides, a unit ending its turn with an unused shot and at least 1 AP automatically fires once at normal damage when an enemy crosses from outside to inside its range or deploys onto a tile in range. This applies to the starting landing force and reinforcements. Skipping preserves overwatch. Starting defenders are ready. New reinforcements are not.
- All defenders triggered on the same step fire together. During enemy movement, the turn indicator shows Overwatch and the volley finishes before a surviving enemy can shoot. Shooting alone never triggers overwatch. A destroyed unit stops immediately and cannot capture a deployment point or attack.
- An eye on a badge means the unit can cover enemy movement. Hovering over a reachable destination previews the path, highlights the defenders that will fire and shows the HP loss. A lethal preview ends at the fatal step.
- Players can see whose turn it is and whether their infantry has used its shot. Militia fire at range 1. Enemy squads pursue the closest reachable friendly unit by distance to a firing position, breaking ties by lower HP and then tile number. They spend up to 2 AP moving and fire once if they have AP left and their target is in range. If no unit is reachable, mobile enemies advance on an undefended deployment point.

## Orbital bombardment

- Orbital Bombardment targets one tile per player turn and deals 7 damage to units on that tile. Fleet abilities remain visible and can be targeted directly. Players see when targeting is active and how to cancel. Unused bombardment prompts a reminder when End Turn becomes available and never blocks ending the turn.
- A 20 HP Shield Generator on tile 28 blocks movement on its tile and bombardment within two tiles, including its own. Targeting highlights protected tiles in cyan. Clicking one preserves the strike. Destroying the generator with ground fire removes protection immediately.
- Press 1 to select or cancel Orbital Bombardment. Press 0 to enable unlimited fleet ability uses for the current battle.

## Landing zone, cities and production

- Cities and the landing zone share a drop icon and dashed faction outline. The adjacent diamond shows city income. Each city (30, 43 and 62) starts with an enemy Line Infantry squad. These squads hold position and defend up to two tiles away. On the first player turn their overwatch also triggers on movement within range.
- Stop a unit on a city or landing zone to capture it. Control persists until recapture. A side loses when it has neither live units nor controlled sites.
- The Mission Objective panel shows how many cities the rebels still control, starting before deployment. Recaptures increase the count.
- The after-action report shows the outcome and units lost on each side. Click Restart or press Enter to return to landing selection.
- Each side receives 10 requisition per turn plus 5 per controlled city. The landing zone adds no income. Unspent requisition carries over. Hover over the balance for a breakdown.
- Each side can deploy one unit per turn across all its sites. Click a drop icon, an empty site, or the tile of an already selected unit standing on a site to open production. Skip Production (Space) dismisses the prompt for this turn. You can still produce manually.
- Switch deployment points using the highlighted sites or numbered tile buttons. Gold shows the selected site and green marks the arrival tile. Opening production and selecting a deployment point keep the current camera view.
- Assault Infantry and Line Infantry cost 10 each. Field Guns, Harrows and Kestrels cost 30. The enemy recruits Assault Infantry at the end of its turn.
- Reinforcements arrive on the producing city or landing zone if its tile is free. Otherwise they use a free adjacent passable tile, excluding opposing sites and the live generator. They start with 0 AP and can act on their side’s next turn.
