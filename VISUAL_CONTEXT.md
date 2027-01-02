# Worldbreaker visual context

Visual direction for units, fleets and the battlefield. See [Game pillars](GAME_PILLARS.md) for tone and [Game design](GAME_DESIGN.md) for gameplay and player information. See [visual selling points](VISUAL_SELLING_POINTS.md) for scenes to capture.

## Art direction

Worldbreaker depicts planetary conquest as industrialised horror. From orbit, the player unleashes weapons of disturbing sophistication against inhabited worlds. Wielding that power should feel exhilarating. Seeing what a single order does to the people below should make the player uneasy about giving the next one.

The central image is the beauty of the weapon and the ugliness of what it does. Smooth black armour flows into exposed ribs and tendons. Guns open like living organs. Vast warships move with the deliberate grace of deep-sea predators. Even from orbit, the violence on the ground should feel raw and personal.

## Artistic influences

- **H.R. Giger — weapons.** Give machinery a cold, predatory elegance. Let anatomy shape how each weapon fits together and moves. Keep surfaces slick and immaculately maintained. Avoid Gothic ornament, religious symbols and heavy weathering.
- **John Blanche — imagery.** Use dramatic composition, stark contrasts and raw, expressive depictions of human suffering to show the consequences of an attack.
- **George Orwell — institutions.** Let calm administrative language trivialise the horror the player inflicts.

## Visual design

- **Faction symmetry.** Invaders and rebels share the same military designs, materials and movement. Distinguish them through markings and colour. Convey the imbalance of power through the scale of orbital weapons against the world below.
- **Overhead view.** The battle camera looks down onto the globe. Judge ground models from above at gameplay zoom first. Players should be able to identify the unit, its facing and its faction from the silhouette and upper surfaces.
- **Tile coverage.** Fill every hexagon and pentagon to the same [face scale](Tile.cs), currently 98.7% of the distance from the centre to each corner. Keep terrain relief inside that outline. At gameplay zoom, check that gaps stay even across terrain transitions and around both poles.
- **Tanks and artillery.** Mix low, sleek armour with tall siege machines.
- **Tone.** Aim for 80% serious military design and 20% absurdity.

### Frontier terrain

Follow the approved [biome transitions](concept-art/approved/terrain-biome-transitions.png). Tundra carries patches of snow over sage ground beside the ice caps. Savannah thins the pasture tufts and warms the grass to gold around the desert. Keep the ochre dune ripples low and scatter sandstone near the edges.

- **Visual hierarchy.** Give units and selection, targeting and movement highlights priority over terrain decoration.
- **Biome continuity.** Use continuous planet-space noise and shared edge colours to soften seams between decorative biomes. Keep ground colours muted, including beneath pines.
- **Terrain distinction.** Preserve clear coastlines and distinct mountain and city silhouettes so players can recognise obstacles and objectives at a glance.
- **Visual validation.** Review new terrain in the [Terrain Gallery](scenes/TerrainGallery.tscn) alongside neighbouring biomes, then check the planet at gameplay zoom with units and tactical highlights visible.

Use [The Foundry Basin](concept-art/approved/planet-foundry-basin.png) as the approved landscape reference for the frontier world. Broad grasslands, dark clusters of trees and stepped cliffs frame the river and isolated industrial settlements.

### Grass

Follow [Open Pasture](concept-art/terrain-open-pasture.png) for grass tiles. Layer straw streaks over olive ground, with golden tufts and small stones around an open centre. Keep the face and details within 1,500 triangles per tile.

### Pine forest

On four grass tiles, [pines](scripts/PineForestMesh.cs) replace the tufts and stones. Keep the pasture surface, highlights and movement rules. Follow [Pine Belts](concept-art/terrain-pine-belts.png) with black-green and evergreen crowns, occasional gold tips and small clearings. Cast tapered shadows along the sunlight direction and deepen the shade beneath overlapping crowns. Hide the central trees and their shadows while a unit occupies the tile. Allow 5,000 triangles per forest tile including the ground.

### Ice caps

Keep [polar ice](scripts/IceMesh.cs) visibly traversable from above. Sweep [fine snow streaks](resources/ice.tres) across blue-grey ice and keep the centres flat for units. Paint fine fractures into the surface with no raised edges.

### Mountains

Make [mountains](scripts/MountainMesh.cs) read as impassable from above. Give each massif one dominant angular summit, two lower peaks and branching buttresses that reach the hex rim. Use the cities’ dark iron and muted stone on opposing cliff faces, with [ivory snow](shaders/mountain.gdshader) concentrated on the summits.

### Cities

Use the [Foundry Hive](concept-art/approved/city-foundry-hive.png) as the approved city reference. Keep the ivory roofs, dark iron, amber windows and looping industrial roads faction-neutral. Show ownership with a dashed faction-coloured outline just inside the solid neon-blue movement boundary.

- Export [the Blender source](art/city/FoundryHive.blend) to [foundry_hive.glb](assets/foundry_hive.glb) with active vertex colours for baked occlusion. Preserve the shared origin and mesh names `CityPerimeter`, `CityCenter` and `CityPaving`.
- [build.py](art/city/build.py) regenerates both files in Blender 4.5 and overwrites manual edits.

### Infantry

Use [09 Black B — Balanced proportions](concept-art/09-black-b-balanced-proportions.png) as the primary modelling reference. Combine masked siege infantry with biomechanical forms.

- **Formation.** Place five soldiers in a firing line on one hex.
- **Silhouette.** Pair long, tailored black greatcoats with flared steel helmets, broad shoulder plates and heavy boots.
- **Proportions.** Slightly exaggerate helmets, goggles, hands and boots to keep the figures readable at gameplay zoom.
- **Equipment.** Give each soldier a round-lensed gas mask, ribbed breathing tubes, ribcage armour and a compact military backpack.
- **Materials.** Use restrained painted edge highlights to distinguish black wool, dark leather and smooth gunmetal.
- **Faction cues.** Both sides wear the same kit. Use helmet stripes and shoulder plates to identify factions, taking cues from *Company of Heroes*. Use blue for invaders and provisionally use red-orange for rebels.

#### Infantry modelling workflow

- Start from [InfantryMaster.blend](art/infantry/InfantryMaster.blend) in Blender 4.3 or later. Save a copy for each variant. Keep editable sources under `art/` in a folder with `.gdignore` and game exports under `assets/`.
- In Pose Mode, rotate the limbs from the shoulders and hips outwards. Adjust the coat and pauldrons separately. The rifle follows the right hand. Pose the left hand to meet it or hide the separate Rifle object for crew poses. Select all bones and press Alt+R, Alt+G and Alt+S to reset.
- For a static variant, duplicate the posed meshes, convert them to meshes to bake the pose, then clear parenting while keeping transforms. Export only the baked objects as GLB. Keep vertex colours, Uniform and Faction materials, the origin between the boots and local +Z forward in Godot.
- Review front, side and gameplay camera views before replacing an asset. Check faction colours, grip, foot placement and tile coverage. Finish Godot import before running GdUnit.
- To reconstruct the original master, run `blender -b --factory-startup --python-exit-code 1 -P art/infantry/build.py` from the repository root. This overwrites the master from [infantry.glb](assets/infantry.glb) and discards manual changes. The script checks the source hash because its weights depend on triangle order.

### Rebel militia

Use [Factory Worker](concept-art/rebel-militia-factory-worker-01.png) as the approved militia concept. [Model](assets/militia.glb) Keep the face hidden behind a welding hood. The leather apron and industrial prosthetics identify the worker’s trade, while the red-orange armband marks allegiance.

### Field gun

Use [Badger](concept-art/field-gun-02-badger.png) as the approved reference. The [prefab](prefabs/field_gun.tscn) pairs the [gun](assets/badger.glb) with a [seated gunner and standing loader](assets/field_gun_crew.glb) adapted from the infantry mesh.

- Keep the short elevated barrel, layered shield and blue recognition stripes visible from above. Both models face local +Z and share the infantry scale of 0.56.
- The [standalone loader](assets/field_gun_loader.glb) holds a shell and faces local +Z with the origin between the boots.

### Medium tank

Use [04 Bastion × Harrow](concept-art/medium-tank-04-bastion-harrow.png) as the approved modelling reference. [Model](assets/medium_tank.glb) · [Prefab](prefabs/medium_tank.tscn)

Earlier concepts include [01 Bastion](concept-art/medium-tank-01-bastion.png), [02 Ossuary](concept-art/medium-tank-02-ossuary.png) and [03 Harrow](concept-art/medium-tank-03-harrow.png).

- **Silhouette.** Taper the armoured cheeks towards the long cannon and ribbed mantlet. Wrap the swept gill vents onto the turret shoulders so they remain visible from above.
- **Materials.** Pick out the edges of satin gunmetal and recess a narrow red visor beneath the brow.
- **Faction cues.** Carry twin blue invader stripes across the turret roof and side skirts so they read from above.

### Kestrel missile gunship

Use the [approved Kestrel](concept-art/approved/gunship-kestrel.png) as the modelling reference. [Model](assets/kestrel.glb) · [Prefab](prefabs/kestrel.tscn)

- Keep both fan ducts open from above. Flank the pointed nose with two triple missile pods and run twin blue stripes along the spine.
- Run [build.py](art/kestrel/build.py) in Blender 4.3 to regenerate the [editable model](art/kestrel/Kestrel.blend) and GLB. This overwrites manual edits.

### Orbital fleet

Use [01 Lancet](concept-art/orbital-01-lancet.png) as the approved reference for hull shape and materials. Move the guns from the belly shown in the concept to the flanks.

- **Silhouette.** Taper a single blade-like hull to a needle bow. Frame the broadside gun ports with sweeping ribs that read clearly at orbit zoom.
- **Materials.** Let narrow highlights trace the curves of seamless black armour. Recess cold lights deep between the ribs.
- **Scale.** Tiny windows, repeated structural details and slow, deliberate movement convey enormous size. Use Super Star Destroyers as a reference for scale and presence.
- **Motion.** Ships follow independent orbits bow-first, keeping one flank towards the planet. Fire broadside from that flank while continuing along the orbit.

## Current prototypes

- **Field gun.** A short barrel sits between two wheels above split trails. [Field gun prefab](prefabs/field_gun.tscn)
- **Infantry.** Three soldiers stand in front and two behind. Squads face the final step of a move or the target of a shot and keep that heading between actions. [Rifleman model](assets/infantry.glb) · [Infantry presenter](scripts/UnitPresenter.cs)
- **Landing zone.** Keep the underlying terrain visible. Match the beacon light and dashed perimeter to the controlling faction.
- **Orbital ships.** Overlapping steel plates enclose a low citadel and rows of brass-framed windows. Three blue drives sit aft. Amber flashes mark the guns facing the planet. [Spaceship prefab](prefabs/spaceship.tscn)
- **Battlefield.** A thin blue glow outlines the tiled globe against distant stars. As the camera zooms in, the stars fade into a muted blue sky and haze softens distant terrain. [Battle scene](scenes/BattleScene.tscn)

## Possible future direction — faction contrasts

These contrasts are an idea for a future move away from faction symmetry. Keep both sides visually symmetric for now.

| Invaders | Defenders |
|---|---|
| Obsidian, gunmetal, cold blue | Earth, ochre, blood red |
| Smooth, continuous surfaces | Rough, fractured textures |
| Deliberate, graceful movement | Frantic, desperate movement |
| Unnatural anatomy | Recognisable humanity |
| Mechanical precision | Visceral destruction |
| Silence and restraint | Chaos and suffering |

## Open visual decisions

- Which other vehicle roles get low or tall silhouettes.
- Rebel highlight colour and markings.
- How the fleet’s biomechanical weapons move as they prepare to fire.
- Where to place the absurd details and which visual traits to avoid.
