# Roadmap

One testable slice at a time. Each slice is built on `preview`, tested, then merged to `main`.

1. ✅ **Player** — third-person movement + camera, keyboard/mouse + gamepad.
2. ✅ **Factory gray box** — empty room, placement grid, the four machines, Stash, hand-carrying.
   Also the first on-screen **button prompts** (keyboard / Xbox / PlayStation glyphs).
   Also: **debug menu** (F1 / R3) for testing: give items, refill Stash, game speed, fast-forward.
3. ✅ **Money & supplies** — wallet + bank, physical cash (cash table, duffel bags), pay phones + landlines, supply deliveries.
4. ✅ **Workers** — automatic job split, cap by jobs + building size, game clock, daily wages, pathfinding with fail-safes.
5. ✅ **Vehicles & selling**
   - 5a ✅ drivable sedan, trunk, drive-in loading bay, in-car targeting, gray-box streets.
   - 5b ✅ arrange sales by phone, buyers and distributors, getting paid.
6. **Robberies & street dealing** — starting-money sources. See docs/design/crime.md.
   - 6a part 1 ✅ weapons, hardware store, gun shop, black market, heat meter.
   - 6a part 2 ✅ robberies (clerks, intimidation, hit/kill, witnesses, store closures).
   - 6b part 1 ✅ pedestrians on the sidewalks; customers come and go in stores (witnesses).
   - 6b part 2 ⏳ (built, awaiting test): street dealing at corners (marijuana, cocaine, by the gram, pockets, Rico).
7. **Police & heat**
8. **Custom DualSense layer** — adaptive triggers, touchpad, HD haptics (USB), our code owns all controller output.
9. **Combat** — guns, melee, player health.
   Also: **bail out of moving vehicles** at any speed (dive + tumble/ragdoll), damage scaling with speed;
   the abandoned car keeps rolling. Needs player health, so it lands here.

10. **Vehicle damage** — crash cage (hybrid soft-body deformation) + detachable parts, mechanical damage.
    Start with a 1-2 day spike on one car. Needs vehicles modelled as separate parts (body, doors, hood,
    trunk lid, bumpers, wheels, windows).

After that: laundering, territory, crew hierarchy, more properties.
