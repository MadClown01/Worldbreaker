# Worldbreaker

The player invades a planet and must take control of it. The enemy starts on the surface, and the battlefield wraps around the planet as a hexasphere.

The invasion is turn-based, inspired by *Warhammer 40,000: Gladius – Relics of War*. See [Game pillars](GAME_PILLARS.md) for the tone and intended player experience.

## Order preview principles

- Show only what players need for the immediate decision. Keep detailed stats available through inspection.
- Preview the consequences of movement, shooting and bombardment before players commit.
- Deterministic previews must match the outcome exactly. Cap predicted HP loss at the target’s remaining HP.

## Invasion and campaign design

See the [current prototype](PROTOTYPE.md) for playable rules and controls. The following sections include planned mechanics.

### Galaxy campaign

- Conquering planets increases **Fleet strength**. Players can take lower-value worlds on the galactic rim to build up enough strength to break through the heavier defences of high-value inner worlds.
- Victory conditions vary by planet to encourage different invasion strategies.
- When choosing a target, players need to see its victory condition and rewards and compare its defences with their Fleet strength. During the invasion, they need to track progress towards that objective.

### Opening the invasion

- Initially, the player lands a small expeditionary force at the only available landing site.
- On the first turn, players need to know where their force landed and which units can act.

### Base and reinforcements

- The player develops one base and places buildings directly. Fortifications are a low priority for now.
- The fleet has effectively unlimited manpower. Losing every ground unit does not end the invasion. The surviving base can still produce units within budget.
- Destruction of the player’s base ends the invasion in defeat. The player suffers no campaign penalty.
- In the current design, developing infrastructure on the planet unlocks more powerful units.
- Before deploying, players need to see the infrastructure required to unlock stronger units.

### Ground combat

- The initial roster includes infantry, tanks and artillery. Only one unit can occupy a hex.
- Units have hit points. Losing hit points does not reduce damage output.
- Damage is randomised. Before attacking, players see a probability and damage range, for example “80% chance to deal 4–8 damage”. Rolls can fall outside that range.
- The health bar distinguishes guaranteed HP loss from possible additional loss. Flag possible kills separately and reserve the lethal warning for guaranteed kills.
- Early battles have no fog of war or terrain effects. Terrain should play an important role in later combat.

### Orbital command

- The player commands a fleet and directs the invasion from aboard a ship overlooking the planet.
- As the invasion drags on, the rebel fleet arrives and gives the defenders access to fleet abilities. Opposing fleets at the same planet can suppress each other.
- The **Fleet suppression** percentage starts high. Enemy buildings such as orbital defence weapons and shield generators keep it high until the player destroys them.
- Players need to see the current percentage, identify which buildings contribute to suppression and see how it changes after destroying one.
- Very low suppression unlocks devastating orbital abilities. Players need to know how low suppression must fall and when those abilities become available.

## Open questions

- What probability should the displayed damage range cover?
- How does Fleet strength affect an invasion, and what else can conquering a planet unlock?
- How do rebel priorities change their tactics on the front line?
- How much does each defence building contribute to Fleet suppression, and at what percentage do orbital abilities unlock?
- What can the fleet do from orbit once suppression is low enough?
- In the long term, should players choose between landing sites?
- How should a base expand beyond its starting tile?
- Which buildings unlock which units?
- How does the rebel fleet arrive, and how much warning does the player get?
- How does suppression from an opposing fleet combine with suppression from surface defences?
- Which victory conditions call for distinct strategies, and how are they assigned to planets?
