# How to test the current build

1. Open Godot 4.7.2 **.NET**, **Import** the repo folder (select `project.godot`), and press **F5** (Run Project). The C# project builds automatically on first run.
2. You spawn in a gray test area with crates and a ramp.

## Step 1 checklist: player + controller
- [ ] Keyboard/mouse: WASD moves relative to the camera; mouse looks; Shift sprints; Space jumps.
- [ ] DualSense: left stick moves (gentle tilt = slow walk), right stick looks, Cross jumps, click L3 to sprint.
- [ ] Top-left text switches between "Keyboard & Mouse" and "Gamepad" when you swap.
- [ ] Top-left text lists your DualSense and shows lightbar/rumble/motion as `true`.
- [ ] Lightbar turns amber on start; T / Triangle cycles its colour and gives a short rumble.
- [ ] Camera doesn't clip through crates (it pulls in when blocked).
- [ ] Jumping off the tall crate stack gives a small rumble on landing.
- [ ] Esc / Options releases the mouse; clicking recaptures it.

Report anything that feels off: speeds, camera distance, sensitivity, etc.

## Step 2 checklist: factory gray box
The warehouse is the brick-walled room behind the spawn (walk forward-right). The door is on the side facing spawn.

**Targeting & carrying** (outside build mode)
- [ ] Near a shelf or machine, the bottom prompt shows `[RMB / L2 / LT] Interact`.
- [ ] Hold RMB / L2 / LT: the **closest** shelf/machine lights up and a menu appears bottom-right.
- [ ] Each option shows its button (E/F/Q/G, Square/Triangle/Circle/Cross, X/Y/B/A).
- [ ] Options you can't do are greyed out with a reason (e.g. "Load Ink (none in hand)").
- [ ] **Tap** an option: exactly one item moves (you can take ink one at a time).
- [ ] **Hold** an option: a bar fills, then as many items as possible move.
- [ ] Stash shelf shows both "Take" and "Store", so you can top up what you're carrying.
- [ ] You can't jump with Cross/A while targeting.
- [ ] Choosing an option: your character walks to the object, turns, leans in, and the items move
      as they lean in. You can't move until it's done (camera still works).
- [ ] Only one item type can be carried; carried items stack in front of you.
- [ ] Counterfeit bricks look like green banded bricks of banknotes.

**Build mode**
- [ ] The build prompt (Tab / Touchpad / View) only appears inside the warehouse.
- [ ] In build mode: grid appears, see-through preview follows where the camera aims, green = OK, red = blocked.
- [ ] Wheel / D-pad left-right changes machine; R / R1 / RB rotates; LMB / Cross / A places (no jumping).
- [ ] Aim at a placed machine: E / Square / X picks it up to move it; X / Circle / B removes it.
- [ ] Can't place on the Stash, outside the room, on other machines, or where you stand.
- [ ] Leaving the room (or Tab / Touchpad) exits build mode; a picked-up machine returns to its spot.

**The chain**
- [ ] Press: load Paper and Ink -> makes Wet Sheets (10s each).
- [ ] Drying Rack: load up to 5 Wet Sheets, all dry at once (30s each) -> Dry Sheets.
- [ ] Cutter: Dry Sheet -> Bill Bundle (5s).
- [ ] Packing Table: 5 Bill Bundles -> Counterfeit Brick (8s) which appears in the Stash by itself.
- [ ] Every machine holds max 5 of each input and 5 output; you carry max 5.
- [ ] Each machine's label shows inputs, progress and output; finished items sit on top of the machine.

Nothing is saved yet: the factory resets every run.

## Debug menu (any level, editor runs only)
- F1 / R3 (click right stick) opens it. Arrow keys / D-pad up-down select, left-right change, Enter / Cross / A use.
- Give 5 of any item, drop carried items, refill the Stash, game speed x1/x2/x5/x10,
  fast-forward machines 60s, test lightbar + rumble (moved here from T / Triangle).
- Controller info (name, lightbar/rumble/motion support) is shown in the menu.

## Step 3 checklist: money & supplies
**Money display**
- [ ] Start with $500. Press Z / D-pad down: balances show top-right for a few seconds.
- [ ] Balances also pop up whenever money changes, with +/- amount.

**Ordering supplies**
- [ ] Pay phones: one near spawn, one outside the factory door. Hold L2 / LT / RMB near one.
- [ ] Menu: Order 5 Paper ($100), 5 Ink ($100), 5 of each ($200). Greyed out if you can't afford it.
- [ ] Ordering walks you to the phone; money is taken; the phone shows "Delivery in 0:30".
- [ ] After ~30s (or debug fast-forward) the supplies appear on the Stash shelves.
- [ ] Build mode now has a **Landline** (cycle past the Packing Table). Placed landlines order supplies too.

**Physical cash** (debug menu: "Give dirty cash" to get money)
- [ ] Give $15,000: wallet fills to $5,000, the rest appears as a duffel bag on your back.
- [ ] Cash Table (next to the Stash shelves): Unpack duffel bags -> stacks of cash appear on the table.
- [ ] Deposit from wallet / Take to wallet: tap = $1,000, hold = all (wallet max $5,000).
- [ ] Pack duffel bag: tap = one bag (up to $10,000), hold = as many as possible (max 3 bags).
- [ ] Carrying 3 bags: "weighed down", no sprint, no jump.
- [ ] Can't pack bags while carrying production items (hands full), and vice versa.

## Step 4 checklist: workers
**Hiring** (place all 4 machines first; give yourself cash with the debug menu)
- [ ] Phone shows "Hire a worker ($200/day - 0/4)". Cap is 4 with all machines; fewer machines = lower cap.
- [ ] Hiring: an orange worker walks in through the door ~10s later. Debug menu can hire instantly.
- [ ] Clock appears at the top of the money pop-up (Z / D-pad down).

**Automatic work** (supplies in the Stash)
- [ ] 1 worker: runs the whole chain alone (Stash -> Press -> Rack -> Cutter -> Packing).
- [ ] 2 workers: split the work (one does Stash->Press + Rack->Cutter, the other the rest).
- [ ] 4 workers: one job each. Bricks appear in the Stash with no help from you.
- [ ] Labels above workers show what they're doing; they lean in to take/give like you do.

**Avoidance & fail-safes**
- [ ] Workers walk around machines, each other, and you. You bump into them (they're solid).
- [ ] Stand in a narrow gap: they wait ("Waiting for you to move") and continue when you move.
- [ ] Build mode: place a machine on a worker -> they pop out to a free spot and carry on.
- [ ] Wall a machine in completely -> "Can't reach the ..." until you open a path.
- [ ] Build machines all around a worker (not on them) -> they pop out to the open area within ~1s.
- [ ] Stand in the only gap for 2+ minutes -> the waiting worker is moved to a safe spot.
- [ ] Machines can't be placed in the doorway.

**Wages**
- [ ] Put cash on the cash table, debug "Skip to 5:59 AM": at 6:00 a payday message shows; $200 per worker leaves the table.
- [ ] Not enough cash: unpaid workers quit and walk out.
- [ ] Target a worker -> "Let go": they drop their items at the Stash and leave.

## Step 4 fixes (round 2)
- [ ] Workers taking Ink/Paper walk to that exact shelf (not the cash table).
- [ ] 1 worker: moves Bill Bundles to the Packing Table / unblocks full machines before restocking the press.
- [ ] Holding Target: the camera swings to the target and follows a moving worker; release to get control back.
- [ ] Idle workers (e.g. hired with an empty Stash) wait on open floor away from the door, Stash and machines.
- [ ] Idle activities: leaning on an outer wall, smoking (glowing tip, raised to mouth), beer bottle (sips), arms crossed.
- [ ] Hire several workers at once: they come in on separate tiles, no pile-up in the doorway.
- [ ] Let a worker go while standing right next to them: no walking over, they drop items at the Stash,
      step around you and walk out (still solid, nobody gets wedged).

## Step 5a checklist: vehicles
The sedan is parked on the avenue east of the warehouse, facing the loading bay. Debug menu: "Bring the car here".
- [ ] Within ~6 m of the car: prompt "Get in the Sedan" (Triangle / Y / F); you walk to the driver's door and get in. Moving the stick cancels.
- [ ] From the passenger side / in front / behind: you walk around the nearer end of the car, not into it.
- [ ] Park with the driver's door against a wall: you get in on the passenger side and slide across (~1s).
- [ ] Driving: R2 / W gas, L2 / S brake then reverse, left stick / A-D steer, Square / X / Space handbrake.
- [ ] Feels arcade: responsive, less steering at speed, handbrake swings the rear out. Note anything floaty, twitchy, too slow/fast.
- [ ] Camera: right stick / mouse looks around, swings back behind the car after a moment.
- [ ] Flip it: it stays flipped. Triangle = "Crawl out". Target the car: "Push it back over" (walk to its side, ~2s shove).
- [ ] Speed: the on-screen km/h should reach ~100 in about 6-7 s and top out around 115. Tell me if not.
- [ ] Hard turns at 50+ km/h: the car leans and may slide, but shouldn't tip over (a big ramp/crash still can).
- [ ] Braking/accelerating: a little dip and squat, settling quickly, no pogo bouncing.
- [ ] Get out (Triangle / Y / F) only when nearly stopped; you appear by the door (other side if blocked).
- [ ] Drive into the warehouse through the side loading bay; machines can't be built on the yellow bay.
- [ ] Park in the bay and get out (also with the driver's side near a wall): the car stays put, no jolt or flip.
- [ ] "LOADING BAY" floor text reads correctly when facing the bay door.
- [ ] Workers walk around the parked car.
- [ ] Trunk: stand behind the car, Triangle / Y / F opens it (lid swings up); closed trunk can't be targeted.
- [ ] Open trunk: L2 at the back: Load what you carry, Take items back (tap 1, hold all). Triangle again closes it.
- [ ] Trunk holds a mix: e.g. 20 bricks + 1 bag, or 12 bricks + 3 bags (bags take 4 spaces); cargo shows on the rear deck.
- [ ] Holding bricks with a bag on your back: both "Load Counterfeit Brick" and "Load the bag on your back" are offered.
- [ ] "Take out..." opens a list of everything in the trunk.
- [ ] In the car, hold D-pad up (or right mouse) near a worker: targeting menu + camera turns to them.
- [ ] Gray-box streets and buildings around the area; nothing to fall through.

## Step 5b checklist: selling
Debug helpers: "Put bricks in the car's trunk" (5 / 20), "Give 5" Counterfeit Brick, "Skip ahead 1 hour".
- [ ] Any phone: main menu shows Call the supplier / Hire a worker / Arrange a sale. Sub-menus open instantly, last option is Back.
- [ ] Arrange a sale -> Call Tommy: a message says where and when; the objective line (top-left) shows it with distance.
- [ ] An amber beam marks the spot; when the window opens it turns green and Tommy (hat, green) is standing there.
- [ ] L2 on Tommy: "Sell bricks you're carrying" (tap 1, hold all) and "Sell from the Sedan's trunk" (car parked nearby).
- [ ] From the driver's seat: D-pad up targets Tommy, sell from the trunk without getting out.
- [ ] Cash: wallet fills first, the rest becomes duffel bags (in the trunk when selling from the car).
- [ ] Full wallet + bricks in hand: the cash goes into a bag slung on your back while you keep holding bricks.
- [ ] More cash than you can carry: the rest is put down as duffel bags on the ground; L2 a bag to pick it up.
- [ ] Tommy buys max 5 per deal; after 8 total he's unavailable for 2 game days (phone shows until when).
- [ ] Pier 9 Freight: needs 10+ bricks (so trunk), pays less per brick, never on cooldown. Car within ~12 m of the dock.
- [ ] Pressing a greyed-out option shows why (e.g. "needs 10+") and buzzes the controller.
- [ ] Miss a window: "got tired of waiting"; contacts walk away / disappear only once you're out of view.

## Step 6a part 1 checklist: weapons, stores, black market, heat
Debug helpers: "Give weapon", "Give $1,000 clean money", "Heat -20/+20" (Enter clears).
- [ ] Hardware store (yellow HARDWARE sign, East Ave, north of the factory): L2 the clerk -> buy a Bowie Knife ($40) / Baseball Bat ($30).
- [ ] Gun shop (red GUNS & AMMO sign, East Ave, south): guns are cheaper but greyed out without clean money ("clean money only").
      With debug clean money: buying works and warns the gun is registered (3x heat later).
- [ ] Phone -> Black market -> Mickey Guns: arranges a meeting; he sells unregistered guns at double price from your wallet.
- [ ] Mouse wheel / D-pad left-right cycles: holstered -> each usable weapon -> holstered. HUD shows "Weapon: ...".
- [ ] Weapon appears in your right hand (gray box shape). Knife/pistol usable while carrying 1-2 items or one hand bag;
      bat/shotgun/rifle only with both hands free (a back bag is fine). Picking up a big stack puts a 2-handed weapon away.
- [ ] Heat meter: debug +20 shows "HEAT [##........] 20" top right; it cools down over game time; hidden at 0.

## Step 6a part 2 checklist: robberies
Stores: Bodega + Burger Joint on South Street (south of spawn), Gas Station on West Ave. Debug: "Give weapon", "Reopen all robbed stores", heat.
- [ ] L2 the clerk with no weapon drawn: "Hold up the store" greyed out ("draw a weapon first").
- [ ] Draw a weapon, hold up: either hands go up ("Take it!") and the register empties (status counts up), or "Get out of my store!".
- [ ] "Take the bag" any time: paid into wallet / back bag (overflow on the ground). Heat meter jumps.
- [ ] Refused: "Hit them" (slumps; may then comply; third hit = out cold), "Kill them" (falls, dark), "Leave it".
- [ ] Clerk down/dead: stand at the counter front and the register empties at the same speed; take the bag.
- [ ] Walking away without the bag: "You left ... without the money".
- [ ] Sometimes a purple customer is inside; they may run out the door. If they get away: "called the police!" + heat.
- [ ] L2 the customer with a weapon: "Stay down!" makes them cower (if your weapon is scary enough) or they bolt.
- [ ] After you leave, the store shows a red CLOSED barrier for 1-3 game days (debug can reopen).
- [ ] Registered gun drawn: heat from the robbery is 3x.

## Step 6b part 1 checklist: pedestrians
- [ ] People (various colours) walk the sidewalks around you; never appear or vanish in plain view.
- [ ] Walk/drive around: roughly a dozen nearby at any time; they turn at corners, don't walk through buildings.
- [ ] Some walk into the Bodega / Burger Joint / Gas Station / Hardware / Gun shop through the door, browse a while, and leave.
      Nobody walks through walls or counters (the Gas Station, Hardware and Gun shop doors now face their street).
- [ ] Hold up a store with people inside: they freeze with hands up for 3-5 s, then cower (weapon scary enough) or run.
      "Stay down!" during the freeze decides early. Holster your weapon while they cower and they may run.
- [ ] The Sedan now spawns facing the warehouse loading bay.
- [ ] Hold up a store while people are inside: they become the (purple) witnesses; an empty store has no witnesses.
- [ ] Nobody walks into a store during a robbery or while it's CLOSED.
- [ ] Stand in someone's way: they stop, then step around you.
- [ ] Debug menu open: cyan labels above pedestrians / witnesses / workers show what they're doing, distance to target,
      seconds without progress (of 120) and rescues. "NPC debug labels while playing" keeps them on with the menu closed.

## Step 6b part 2 checklist: street dealing
Debug: "Give 10 g < marijuana / cocaine >", "Skip ahead 1 hour".
- [ ] Phone -> Black market now lists Mickey Guns and Rico. Rico meets you and sells 20 g marijuana ($120) / 10 g cocaine ($400).
- [ ] "Pockets: 20 g marijuana, ..." shows under Carrying; pockets hold 40 g total (Rico greys out when full).
- [ ] Four corners with a small green street sign (East Ave & South St, West Ave & South St, East Ave & Cross St, West Ave & North St).
- [ ] Stand on a corner with drugs: every 15-40 s a passer-by walks up, stops near you and asks ("Got any cocaine?").
- [ ] L2 them: "Sell 1 g of ..." ($10 weed / $60 coke into the wallet, +1 heat) or "Send them away".
- [ ] They want specific drugs (corner-dependent); without it the sell option is greyed out.
- [ ] Walk off the corner: customers give up and wander away. After ~8 sales the corner "has dried up for now".
- [ ] Debug menu open: corner label shows demand / customers / next customer timer; customer labels show what they want.
