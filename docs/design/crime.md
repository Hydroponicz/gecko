# Crime: Weapons, Heat, Robberies, Street Dealing — Design

Status: **6a done** (weapons, stores, black market, heat meter, robberies). Next: 6b.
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

## 6a part 2: Robberies (done)
- Stores: Bodega and Burger Joint (South Street), Gas Station (West Ave); robbed stores close 1-3 game days
  (CLOSED barrier in the doorway, once you've left).

| Store | Register | Clerk nerve |
|---|---|---|
| Bodega | $300-$800 | 1-6 |
| Gas station | $400-$1,000 | 3-9 |
| Fast food | $600-$1,500 | 2-7 |

- Odds (simulated): bat at a gas station ~14% comply, pistol ~71%; knife at a bodega ~83%, bat ~50%.
- The register empties over 12 s (clerk or you). "Take the bag" any time; walking 14 m away without it = nothing.
- Heat: hold-up +10, each hit +8, kill +35, witness gets away +25; x3 when the drawn gun is registered.
- Hits: +3 intimidation each; the third hit knocks the clerk out.
- Witnesses are whoever is in the store when you pull the hold-up: pedestrians walk in, browse 20-60 s and
  leave all the time (max 3 inside), so robbing an empty store is safer - watch the door first.
- Nobody walks into a store that's being robbed or closed.
- When the hold-up starts, everyone inside freezes in **panic for 3-5 s** (hands up), then decides:
  your drawn weapon's intimidation >= their nerve (1-8) -> they cower on the floor; otherwise they run for it.
  "Stay down!" during the panic decides it early. Cowering witnesses may still bolt: 25% on a hit, 60% on a
  kill, 4% every 4 s you stay - 35% if you've put your weapon away. A witness who gets ~16 m out calls the
  police (store flagged for step 7). They follow the never-stuck rules.
- Target the clerk: "Hold up the store" (needs a drawn weapon). Weapon intimidation vs the clerk's random nerve.
- Complies: clerk empties the register into a bag; stay longer = more money and more risk; leave any time.
- Refuses: "Hit them" (more intimidation, heat) or "Kill them" (much more heat, witness risk) - then you
  empty the register yourself, **at the same speed** (the penalty is heat and witnesses, not time).
- Witnesses: customers may be inside; they can run out and report to police (heat spike; police in step 7).
- Later (combat): some customers draw a weapon to stop you (off-duty cops, good guys with guns);
  clerk shotgun under the counter, silent alarms.
- Placeholder: Hit / Kill are targeting options until real melee combat (step 9).

## Pedestrians (6b part 1, done)
- Walking paths are generated along the middle of every sidewalk (points every ~8 m), joined at
  intersections, with a branch to each store door; only the main connected network is used.
- ~12 pedestrians around the player; they spawn 30-75 m away and out of view, and despawn only when
  95 m+ away and out of view (never pop in/out in front of you).
- They wander (not turning back), sometimes (35%) pop into an open store through the doorway.
- Solid. They wait for the player, then step around. Never-stuck watchdog: 2 min without progress ->
  jump to their target, only when out of view.
- Known limitations: they don't avoid each other or cars yet; getting hit by cars / ragdolls come later.

## 6b part 2: Street dealing (built, awaiting test)
- All drugs are sold by the **gram** (1 g of any drug = same pocket space).
- **Pockets**: 40 g total, separate from hands and bags (a pocket view on D-pad left is planned for later;
  D-pad left currently cycles weapons, so that needs sorting out then).
- **Rico** (phone -> Black market) meets you like other contacts and sells batches from your wallet:

| Drug | Batch | Street price | Profit per batch |
|---|---|---|---|
| Marijuana | 20 g for $120 | $10 / g | $80 |
| Cocaine | 10 g for $400 | $60 / g | $200 |

- **Dealing corners** (4, small green street sign, name visible within 25 m): East Ave & South St (mostly weed),
  West Ave & South St (mixed), East Ave & Cross St (mostly coke), West Ave & North St (mostly weed).
- Stand within 5 m on foot with product in your pockets: every 15-40 s a passing pedestrian (within 40 m)
  becomes a customer, walks up and asks for a specific drug; max 2 at a time. They wait ~30 s.
- Target them: "Sell 1 g of ..." or "Send them away". Paid into the wallet (overflow rules as always).
- Each sale: -1 corner demand (max 8, recovers 1 per 3 game hours) and +1 heat. A dried-up corner tells you.
- Leaving the corner (or running out) sends waiting customers on their way.
- Later: police patrols, undercover buyers, rival dealers (steps 7-8).
- Long-term: grow / cook / steal drugs and invest in your own production (grow houses, labs) using the
  factory + worker systems.
