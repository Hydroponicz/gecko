# Crime: Weapons, Heat, Robberies, Street Dealing — Design

Status: **6a part 1 done** (weapons, stores, black market, heat meter); 6a part 2 (robberies) in progress.
Next: 6a part 2 (robberies), then 6b (street dealing).

## Weapons
| Weapon | Hands | Intimidation | Legit price | Black market (2x) | Where |
|---|---|---|---|---|---|
| Bowie Knife | 1 | 5 | $40 | - | Hardware store |
| Baseball Bat | 2 | 3 | $30 | - | Hardware store |
| Pistol | 1 | 7 | $400 | $800 | Gun shop / black market |
| Pump Shotgun | 2 | 9 | $600 | $1,200 | Gun shop / black market |
| Hunting Rifle | 2 | 6 | $700 | $1,400 | Gun shop / black market |

- Firearms can't fire until combat (step 9), but they intimidate already.
- **Legit gun shops**: half the black-market price, but the gun is **registered** (3x heat when used) and they
  take **clean money only** (they record the sale) - so your first gun comes from the black market.
- Licenses only for assault rifles / automatic weapons (later). Basic guns just cost money.
- **Black market**: phone -> Black market -> Mickey Guns, who meets you (random spot and window like buyers)
  and sells unregistered guns at double price. Stolen guns (later) are unregistered too.
- One of each weapon for now.

### Carrying and free hands
Weapons are holstered on the body, separate from what's in your hands.
- Hands in use: each hand-carried duffel bag uses 1; 1-2 items use 1 hand; 3+ items use both. The back bag uses none.
- One-handed weapons (knife, pistol) need 1 free hand; two-handed (bat, shotgun, rifle) need 2.
- Draw / cycle / holster: mouse wheel or D-pad left/right (on foot, outside build mode).
- Picking up more than your free hands allow puts the weapon away.

## Heat
- 0-100, shown top-right whenever above 0 (amber -> red). Cools off ~6 per game hour.
- Sources (part 2): robberies, hitting/killing, witnesses reporting, registered guns (3x).
- Police react to it in step 7 (GTA-like response, including robberies in progress).

## 6a part 2: Robberies (agreed, next)
- Stores: convenience/bodega, gas station, fast food (and possibly others); robbed stores close 1-3 game days.
- Target the clerk: "Hold up the store" (needs a drawn weapon). Weapon intimidation vs the clerk's random nerve.
- Complies: clerk empties the register into a bag; stay longer = more money and more risk; leave any time.
- Refuses: "Hit them" (more intimidation, heat) or "Kill them" (much more heat, witness risk) - then you
  empty the register yourself, **at the same speed** (the penalty is heat and witnesses, not time).
- Witnesses: customers may be inside; they can run out and report to police (heat spike; police in step 7).
- Later (combat): some customers draw a weapon to stop you (off-duty cops, good guys with guns);
  clerk shotgun under the counter, silent alarms.
- Placeholder: Hit / Kill are targeting options until real melee combat (step 9).

## 6b: Street dealing (agreed)
- Specific drugs: marijuana and cocaine to start (crack, heroin later with production).
- Buy small batches from a dealer contact; sell to customers who walk up at dealing corners; corners dry up.
- Long-term: grow / cook / steal drugs and invest in your own production (grow houses, labs) using the
  factory + worker systems.
