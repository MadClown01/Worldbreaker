# Worldbreaker roadmap

Replace floating unit text with tactical badges. At normal zoom, players should be able to pick out unit types, sides, wounded units and units with legal orders in a crowded line without reading names. Keep combat, turn order and camera controls unchanged.

## 1. Prototype the starting formation

- [x] Draw three original off-white SVG silhouettes in `assets/ui/units/` on a common 32 × 32 grid. Use a helmet for infantry, a spoked wheel with an elevated barrel for the field gun and a low tracked hull with a turret for the medium tank. Check that the gun and tank remain distinct at 20 px.
- [x] Build `prefabs/unit_badge.tscn` with a C# `UnitBadge` control. Start with a 40 px square face, dark outline, chamfered corners, a thin HP bar below and two friendly AP diamonds. Reserve an outer white outline for selection.
- [x] Use the same symbol on both sides. Match the infantry colours in [UnitPresenter](scripts/UnitPresenter.cs) with steel blue (#4c69a0) for friendly units and burnt orange (#af5d42) for enemies. Give enemies a pointed top so side remains readable in greyscale.
- [x] Preview the three starting units and the opposing Assault Infantry squad at normal zoom. Check contrast over bright and dark terrain and leave model silhouettes and facing visible. Settle the icon shapes before producing larger artwork.

## 2. Replace the labels with live badges

- [x] Add a full-viewport `UnitBadges` control beneath the existing panels in [BattleHud](scenes/BattleScene.tscn). Keep one badge per live unit ID, including reinforcements. Remove it on death and clear stale hover or inspection references.
- [x] Have [UnitPresenter](scripts/UnitPresenter.cs) expose the current tile's world-space anchor. Keep model placement, facing and hitboxes intact. Project the anchor with `Camera3D.UnprojectPosition` after camera movement each frame and keep the badge above the model even near the turn heading or top edge.
- [x] Replace both status-string loops in [BattleScene.Refresh](scripts/BattleScene.cs) with one structured view state derived from [Firefight.Unit](scripts/systems/Firefight.cs). Use kind and side independently. Expose the existing HP and AP limits from the model so bars, diamonds and text share one source.
- [x] Fill the HP bar proportionally. During player orders, illuminate one diamond per remaining friendly AP. Subdue units without legal orders using `HasOrders`, preserving side and icon contrast. Keep Skip Unit distinct from spending AP. Show a spent-round mark only when `ShotTarget` records a shot.
- [x] Follow manual selection and automatic cycling with the white outline and existing tile highlight. Clear the active outline on inspection of an enemy or deployment point, Escape and death. Remove the old unit `Label3D` and decouple damage preview positioning from `UnitPresenter.LabelHeight`.

## 3. Next up — expand regression testing and play through a turn

### Automated regression tests

- [ ] Review [FirefightTest](tests/FirefightTest.cs) and fill gaps around firing twice, Skip Unit and AP reset, enemy targeting and when reinforcements can act.
- [ ] Extend [BattleSelectionTest](tests/BattleSelectionTest.cs) where coverage is missing for inspection clearing orders, badge removal on death and selection after a turn change.
- [ ] Cover badge state for each unit kind and side, partial HP, Skip Unit, zero AP without firing, firing and turn reset.
- [ ] Run the regression suite. When fixing a reported bug, reproduce it with a failing test first where practical.

Run the [five-minute smoke test](BACKLOG.md#five-minute-smoke-test-in-godot) after the regression suite.

## 4. Share a playable build with friends

After the turn smoke test, find out whether friends can play an invasion on their own and what makes them want to try again.

- [ ] Export a versioned desktop build for the platforms friends use. Include brief launch instructions, controls, the victory condition and a way to send feedback.
- [ ] Test the packaged build on a machine without the project or Godot editor. Verify that a player can start a battle, reach victory or defeat, quit and play again.
- [ ] Share the build privately. Use the [playtesting questions](PLAYTESTING.md) after the invasion.
- [ ] Review the [backlog](BACKLOG.md) after playtesting and prioritise the next stage.

## 5. Make badges work around the globe

- [ ] Use [BattleCamera.Size](scripts/BattleCamera.cs) for the orthographic zoom bands. Start with full badges below 9, compact 24 px faction icons from 9 to below 14 and minimal faction markers at 14–15. Preserve selection at every zoom. Tune against projected tile spacing.
- [ ] Cull offscreen and far-side units before drawing or hit testing. Test visibility at the tile surface so raised icons cannot peek through the planet. Check both poles, the horizon, pentagons, camera coast and impact shake.
- [ ] When markers overlap, prefer the selected unit, then the nearer visible tile, then stable unit ID. Compact before hiding lower-priority markers. Keep hidden markers out of picking and restore them as space opens up.

## 6. Connect input and combat feedback

- [ ] Set badge visuals and tooltips to ignore GUI mouse events. Resolve visible badge rectangles in draw order, topmost first, for both hover and click. Pass the owning tile through the existing selection and order handlers before falling back to world raycasts.
- [ ] Preserve HUD priority, drag detection and surface-only orbital targeting. Left-click selects or inspects. Right-click uses the existing order checks. Verify that dragging from a badge never issues an order.
- [x] Retain valid-target tile highlights. Clear the compact attack preview and predicted HP loss on the target badge when the pointer leaves or orders change.
- [ ] Check that the attack preview stays clear of badges and tooltips as badge picking and tooltips are added.
- [ ] Show a brief flash and floating HP loss at impact. Use actual HP lost for incoming fire, outgoing fire and bombardment. Keep lethal feedback alive independently of the removed badge. Verify one effect per hit, including overkill.

## 7. Add details on demand

- [ ] Hovering either the model or badge shows type, side, current and maximum HP, range in tiles, friendly AP and weapon status. Distinguish fired from out of AP. Keep the existing tile number visible, clamp the tooltip to the viewport and hide it during drags.
- [ ] Extend `BattleHud/UnitCard` with a larger unit illustration, the same details and available orders or inspection-only status. Preserve `Details/Title`, `Details/Health`, deployment point inspection and `Details/ProduceButton`. Keep enemy information consistent with what the battle already reveals.
- [ ] Check that an inspected unit can differ from the unit accepting orders. Refresh the card after movement, attacks, cycling and turn changes. Close it when the inspected unit dies.

## 8. Verify and document

- [ ] Extend [BattleSelectionTest](tests/BattleSelectionTest.cs) for badge clicks, HUD priority and bombardment. Retain the existing deployment and combat tests.
- [ ] In Godot, compare a crowded line at close, normal, far and maximum zoom. Check side recognition in greyscale and verify that no hidden marker intercepts input. At normal zoom, identify wounded units and units with orders before opening a tooltip.
- [ ] Repeat the smoke test. Update [architecture](ARCHITECTURE.md) for badge ownership and picking. Update [prototype controls](PROTOTYPE.md) for badge interactions. Retire the badge checklist once verified.
