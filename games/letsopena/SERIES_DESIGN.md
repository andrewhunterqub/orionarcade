# The "Let's Open A…" series: design document

**Status:** agreed with the owner, 30 Nov 2026 (decisions in section 9). Engine work has started: E1 done.
**Scope:** six standalone management games built on one engine taken out of *Let's Open A Bar!* (LOAB): **café, restaurant, bakery, hotel, gym, grocer**. Each game is its own listing on arcade.oriondesign.xyz with its own title screen, saves and leaderboards.
**Not in scope yet:** "It takes a Village" (the shared multiplayer town). This plan is shaped so that it stays possible later; see section 8.

---

## 1. Goals

1. **One engine, many games.** Everything that isn't about bars (building, staff, visitors, the daily loop, money, reputation, calendar, crises, progression, the 3D view, the UI shell, saves, leaderboards) lives in one shared package. A bug fixed there is fixed in every game.
2. **Each game feels like its own game.** It's not a reskin. Each business has its own rhythm of day, its own signature mechanic and mini-game, its own crises and its own career story.
3. **LOAB never gets worse.** LOAB is the first game moved onto the engine. Every extraction step must keep its tests, balance bands, soaks and visuals exactly as they are now.
4. **Adding a game gets cheaper each time.** By the third game, starting a new one should mean writing a content pack and its rules, not touching the engine.

## 2. What LOAB gives us today

LOAB is about 16,900 lines of C#, in two layers:

| Layer | Files | Notes |
|---|---|---|
| **Sim** (no Unity; runs headless in `Tools/SimRunner` for tests, balance and soaks) | `Game`, `GameState`, `Service` (1,900 lines: the night), `Agents`, `Layout`, `Economy`, `Director`, `Content`, `Vibe`, `Calendar`, `Events`, `Crises`, `MiniGames`, `Food`, `Dining`, `Frontage`, `Neighbourhood`, `Rival`, `Scenarios`, `Stories`, `Challenges`, `Trophies`, `Awards`, `Legacy`, `SharedBars`, `SaveMigration`, `Rng` | Mostly generic in *shape*, but bar ideas are written into the core as fixed lists (below) |
| **Game** (Unity view and UI) | `WorldView`, `ModelFactory` (1,440 lines of models built in code), `CameraRig`, `SurfaceDetail`, `Decals`, `Sfx`, `Hud`, `HudPanels`, `HudScreens`, `GameRunner`, `LoabBoard`, `TiltShift` | Art is built in code (models, textures, sound), so a new game needs no outside asset pipeline |

**The bar-specific parts written into the core.** These are what extraction mostly has to unpick:
- `ItemFn { Decor, BarCounter, Seat, Toilet, Games, Stage, Screen, Jukebox, Speaker }`
- `Roles { Bartender, Floor, Door, Cleaner, Chef }`, written as fixed numbers
- `DrinkCat` and `DrinkDef` (kegs, beer lines, responsible service)
- `Seg { Students, YoungPros, Locals, SportsFans, Creatives, AfterWork, Tourists, Couples }`
- `CState`: the bar visit (`ToBar → Queue → Ordering → ToSeat …`)
- "Nights" as the unit of play: opening hours, late licence, takings per night
- Save keys, the leaderboard name and title text that say `loab`

## 3. Architecture

### 3.1 Shape

```
games/letsopena/
  engine/                        Unity package com.orion.letsopena.engine, shared by every game (local "file:" reference)
    Runtime/Sim/                 No Unity: the rules engine (also compiled by each game's SimRunner)
    Runtime/View/                Unity: world view, model kit, camera, detail, decals, sound
    Runtime/UI/                  Unity: HUD shell, title, career, sandbox, scenarios, daily, cards, tabs
    Tests/                       Engine tests that don't depend on any one game
  bar/                           Let's Open A Bar! (moved here from projects/LOAB; still serves at /games/loab)
  cafe/ restaurant/ bakery/ grocer/ gym/ hotel/
                                 One small Unity project per game
    Assets/Pack/Sim/             The game's rules: visit flow, signature systems, content, career, cards
    Assets/Pack/View/            The game's models and street front
    Tools/SimRunner              Tests, balance and soaks for this game (engine + pack)
site/games/<slug>/               Each WebGL build, plus its entry in site/games/games.json
```

The bar keeps its arcade slug `loab` and its save keys, so nobody's saves, leaderboard entries or links break.

**Why separate small projects instead of one big project with a switch:** each build ships only its own content, each game can be released on its own, and a broken café can't block a LOAB release. The cost is a Unity build per game in CI, which is handled by only rebuilding what changed (task E15).

### 3.2 The engine's main ideas

| Engine idea | What it generalises | Example from LOAB → café / gym / hotel |
|---|---|---|
| `GamePack` | Everything a game provides: content, rules, career, branding | `BarPack`, `CafePack`, … |
| `ItemDef` plus capability tags | Replaces `ItemFn`. An item can serve, seat, store, display, cook, sleep, entertain, train … | bar counter = `Serve`; espresso machine = `Serve+Prep(coffee)`; treadmill = `Equipment(cardio)`; bed = `Stay` |
| `RoleDef` | Replaces the fixed `Roles` numbers. Each role has a name, wage, the tasks it does, and when it works | bartender → barista; door → till/front desk; cleaner → housekeeping |
| `ProductDef` | Brings drinks and dishes together. Category, unit cost, price, the station that makes it, preparation time, shelf life | pint, latte, croissant, room night, monthly membership |
| `SegmentDef` | Replaces `Seg`. Who comes, when, what they want, how they hear about you | commuters, remote workers, gym beginners, business travellers |
| `VisitFlow` | Replaces `CState` with a state machine each pack defines from shared steps | bar: enter→queue→order→drink→leave; grocer: enter→browse→pick→till→leave; hotel: arrive→check in→stay (several days)→check out |
| `Session` | Replaces "night". When you open, the parts of the day, and how a day ends | bar 17:00–02:00; bakery 03:00 bake + 07:00–15:00 shop; hotel runs round the clock as one day |
| `Revenue` | How money comes in: per sale, subscription, booking | bar = per sale; gym = memberships plus extras; hotel = room nights plus food and drink |
| Shared systems | Economy, reputation, reviews, calendar and weather, crises, cards and stories, mini-games, career acts, challenges, trophies, awards, legacy and Hall of Fame, neighbourhood and rivals, street front | Each pack supplies its own *content* for each system |

### 3.3 Things that are shared and things each game owns

- **Shared everywhere:** building and editing, wear and repair, staff hiring and morale, the money screen, reviews, weather and seasons, the street-front decorator, first-person walkabout (with textures and decals), the title / new career / continue / sandbox / scenarios / daily challenge screens, saves and their migration, sign-in, leaderboards, the Hall of Fame, settings, accessibility, phone layout.
- **Each game owns:** its visit flow, products, items and models, roles, segments, its signature system (section 5), mini-games, crises, cards and stories, career acts and mentor character, trophies, award categories, balance targets, title and theme colours, sound palette.

## 4. The games

Titles are confirmed: every game is "Let's Open A …!". The grocer is "Let's Open A Shop!" (open to change).

| Order | Slug | Working title | Why this position |
|---|---|---|---|
| 1 | `cafe` | **Let's Open A Café!** | Closest to LOAB. Proves the extraction with the least new engine work |
| 2 | `restaurant` | **Let's Open A Restaurant!** | Reuses the dining system heavily; adds bookings and table service |
| 3 | `bakery` | **Let's Open A Bakery!** | First production chain and stock that goes off: the engine's first big stretch |
| 4 | `grocer` | **Let's Open A Shop!** | Self-service browsing and stock control; builds on the bakery's stock systems |
| 5 | `gym` | **Let's Open A Gym!** | First subscription income; memberships kept or lost over months |
| 6 | `hotel` | **Let's Open A Hotel!** | Stays of several days, rooms on several floors; also reuses the bar, café and restaurant |

### 4.1 Café: *Let's Open A Café!*
- **Day:** 07:00–17:00 in three parts: the commuter rush (mostly takeaway, speed is everything), lunch (sandwiches, soup, tables turning over) and the afternoon lull (laptop workers, parents, cake).
- **Signature system: how long people stay vs tables turning over.** Remote workers buy one flat white and sit for three hours. Plug sockets, Wi-Fi and comfy sofas bring them in, but they block seats at lunch. The player sets policy (laptop-free lunch hours, a minimum spend, fewer sockets) and lays out the room around it.
- **Mini-game:** latte art (timing the pour, scored by shape), replacing the pint pull. Rush-hour order calling, replacing the ID check.
- **Content:** espresso drinks, tea, hot chocolate, cakes and pastries (bought in at first, home-baked later), sandwiches, soup; coffee roaster suppliers (quality vs cost); a loyalty card (stamps make regulars).
- **Roles:** barista, counter, kitchen hand, cleaner.
- **Segments:** commuters, remote workers, parents with buggies, students, shoppers, retirees, tourists, dog walkers.
- **Items (about 35 new models):** espresso machine, grinder, pastry cabinet, takeaway counter, condiment station, sofas, window bar, high chairs, bookcase, plants, chalk menu, plug-socket strips, dog bowl, outdoor tables.
- **Crises:** the espresso machine breaks down, the milk delivery doesn't arrive, a coach party, a burst pipe.
- **Career:** a tired café on a high street → a local favourite → roasting your own beans → a second café. The mentor is a retired café owner (new character).

### 4.2 Restaurant: *Let's Open A Restaurant!*
- **Day:** lunch and dinner services, with the day's prep before each.
- **Signature system: bookings and covers.** A booking diary (walk-ins vs bookings, no-shows, deposits), how many times tables turn, timing courses between kitchen and floor, and menu engineering (which dishes make money vs which are popular).
- **Mini-game:** running the pass (send dishes from the tickets in the right order and at the right moment).
- **Content:** starters, mains, desserts, wine pairings, tasting menus, allergens; reuses `Food`/`Dining` (cooking capacity, plate runners, chef morale).
- **Roles:** head chef, line cook, kitchen porter, host, waiter, sommelier.
- **Segments:** couples, families, business lunches, food lovers, celebrations, tourists.
- **Crises:** a food critic visits (scored like the inspector), an allergy scare, a no-show on a full Saturday, an extractor fan failure.
- **Career:** a neighbourhood bistro → a fictional city food guide listing → stars. These are invented guides, not real ones.

### 4.3 Bakery: *Let's Open A Bakery!*
- **Day:** two parts: **the bake** (03:00–07:00, production planning) and **the shop** (07:00–15:00).
- **Signature system: a production chain and waste.** Dough → proving → oven → shelf, with limited oven space and proving time. You decide what to bake and how much before you know the day's trade (weather, day of week and events give hints). Unsold stock is marked down, given away or wasted.
- **Business orders (the first seed for the Village):** standing wholesale orders to fictional cafés and restaurants nearby, plus celebration cakes with deadlines.
- **Mini-game:** scoring and shaping loaves, or decorating cakes to a brief.
- **Content:** breads, viennoiserie, cakes, savouries, seasonal specials (hot cross buns, Christmas stollen).
- **Roles:** baker, pastry chef, counter staff, delivery driver.
- **Crises:** an oven fails mid-bake, the flour order is short, a power cut, a rush on a famous product.
- **Career:** a struggling corner bakery → artisan favourite → wholesale supplier to the town.

### 4.4 Grocer: *Let's Open A Shop!*
- **Day:** 08:00–20:00. Customers come in with a shopping list and browse the aisles themselves.
- **Signature system: stock and shelves.** Shelf and fridge space is limited; wholesale orders take time to arrive; fresh goods go off; prices and offers matter. If someone can't find an item, you lose the sale. Shop layout (where things go, how wide aisles are, what sits by the tills) really matters.
- **Mini-game:** scanning at the till, or tidying shelves.
- **Content:** fresh produce, chilled, bakery, store-cupboard, household, local and premium lines, newspapers and the lottery-style counter (kept fictional and non-gambling), seasonal ranges.
- **Roles:** till staff, shelf stacker, deli counter, security.
- **Segments:** top-up shoppers, families doing the weekly shop, older locals, students, food lovers, commuters.
- **Crises:** a fridge breaks down, shoplifting, a supplier recall, panic buying before snow.
- **Career:** a tired corner shop → a well-loved local → a deli and farm shop.

### 4.5 Gym: *Let's Open A Gym!*
- **Day:** 06:00–22:00 with morning and evening peaks.
- **Signature system: memberships kept and lost.** Monthly income from members who come back if they're making progress and the gym isn't rammed. Overcrowding at peak times and broken kit drive them away. **January is the big calendar beat:** a flood of New Year joiners, most of whom drift off by February unless the gym keeps them coming.
- **Classes and timetables:** instructors, studio slots, class popularity; personal trainers as staff who earn extra income.
- **Mini-game:** leading a class in rhythm, or spotting technique.
- **Content:** cardio, weights, studio and class types, changing rooms and showers, smoothie bar (reuses café products), membership plans.
- **Roles:** front desk, instructor, personal trainer, cleaner, maintenance.
- **Segments:** beginners, serious lifters, runners, class-goers, older members, students, January joiners.
- **Crises:** a member hurt on broken kit, showers out of order, a heatwave and the air conditioning fails, a rival budget gym opens nearby.
- **Career:** a dingy old gym → a community gym → a leisure centre (pool and courts).

### 4.6 Hotel: *Let's Open A Hotel!*
- **Day:** one round-the-clock day: check-outs in the morning, housekeeping, check-ins in the afternoon, the bar and restaurant in the evening, quiet overnight. The game still advances day by day.
- **Signature system: rooms and bookings.** Room types and rates; a bookings calendar weeks ahead with cancellations and overbooking risk; occupancy and revenue per available room; housekeeping turning rooms round between guests; reviews based on the whole stay.
- **Engine stretch:** **several floors** (stairs and lifts, a view that switches floor), and visitors who stay several days. That's why the hotel is last.
- **Reuse:** breakfast (café), the hotel bar (LOAB), the restaurant (restaurant pack), the function room and weddings (from LOAB).
- **Mini-game:** juggling the front desk (keys, queries, upgrades).
- **Roles:** reception, housekeeping, porter, maintenance, chef, bar staff.
- **Segments:** business travellers, couples on a city break, families, tourists, wedding parties, event crowds.
- **Crises:** overbooked, the lift breaks down, a burst pipe, a noise complaint at 02:00, a famous guest.
- **Career:** a faded townhouse B&B → a boutique hotel → a landmark.

### 4.7 Art and sound for every game
- **Central art (in the engine, shared by every game):** the shaders and materials, the model-building kit, the generated textures (floors, walls, wood, metal, brass, fabric) and wear decals, the people (bodies; each game supplies outfits), the building shell and street, and a **shared furniture library** (seating, tables, lighting, plants and decor, toilets, screens, speakers). A café, restaurant and hotel can furnish most of their rooms from the library on day one, and an improvement there (a better sofa, a new floor texture) appears in every game.
- **Each game adds only its own pieces:** the espresso machine, ovens, shelving, gym kit, hotel beds, plus its own colour schemes and uniforms.
- **Checking shared art:** a change to central art is checked in every game's model gallery (task E12e) before it's pushed.
- The same approach as LOAB: models built in code; detailed textures and wear decals in first person; sound generated in code.
- Each game also needs: a **theme colour set and logo**, a **street front** (shopfront, sign styles, A-board), **about 30–45 item models**, **staff and customer variants** (uniforms, kit), an **arcade thumbnail** (1280×720, from an in-game shot), and **ambient sound** (coffee machine hiss, oven timer, gym music, hotel lobby).

## 5. Releasing

**Owner decision: every game goes into the arcade as soon as it is even remotely playable,** tagged **early access**, and improves in public.

**Early access (listed as soon as this is true):**
- It loads in the browser, on desktop and phone, without errors.
- You can build, open for the day and see a day summary, and the money moves sensibly.
- It has its own save keys (it can't read or overwrite another game's saves).
- It has an arcade entry with the `early-access` tag, a thumbnail (even a rough in-game shot) and controls text.
- Every LOAB check still passes.

**Full release (the early-access tag comes off) when:**
- A full year of the career can be played from start to finish, with at least 3 acts and a final goal.
- Sandbox, at least 3 scenarios and the daily challenge all work.
- Its SimRunner has its own tests, and `balance` passes at least 16 of its own bands; year-long soaks pass on all three difficulties.
- The phone layout, first-person walkabout and accessibility settings all work.
- It has its own save keys and leaderboards (it can't read or overwrite another game's saves).
- Its arcade entry has a proper thumbnail and controls text.
- Every LOAB check still passes.

## 6. Tasks

Each game also gets an **early-access listing** as soon as it has a playable day (the café after C3, the restaurant after R3, the bakery after B3, the grocer after G3, the gym after Y2, the hotel after H3). Its final task removes the early-access tag.

**Sizes:** **S** is about one working session, **M** two or three, **L** a week or more of sessions.
**Gate after every engine task (E):** LOAB tests 69/69, balance at least 17/18, year-long soaks on Relaxed/Standard/Hardcore, the UnityCheck compile clean, and a visual QA pass that matches the current live build.

### Phase E: take the engine out of LOAB (LOAB keeps working throughout)

| ID | Task | Size | Depends on | Done when |
|---|---|---|---|---|
| E1 ✅ | Move LOAB to `games/letsopena/bar`; create `games/letsopena/engine` as a local Unity package (`Runtime/Sim`, `Runtime/View`, `Runtime/UI`, one assembly definition). The bar references it by a `file:` path. SimRunner and UnityCheck compile engine and game sources together; CI paths updated | S | none | LOAB builds in CI from the package with nothing moved yet |
| E2 ✅ | Move the clearly generic files: `Rng` (namespace `Orion.LetsOpenA`), `CameraRig`, `TiltShift`, `Sfx`, `SurfaceDetail`, `Decals` (namespace `Orion.LetsOpenA.View`). Add `engine/Tools~/EngineCheck`, which compiles the engine on its own as Unity does, to CI. `Calendar`, `Layout`, `SaveMigration` and `Frontage` read the bar's game state, so they move with E3 | S | E1 | The gate passes; no behaviour changes |
| E3 ✅ | Add the `GamePack` interface and `BarPack`. *Done so far:* `PremisesState` (shared save fields; the bar's `GameState` extends it), `Catalog` (items, floors, walls, suppliers, traits, themes, districts, vibe axes; `ItemFn.BarCounter` is now `Counter`), `GamePack`/`BarPack` installed from `Game`'s static constructor. `Layout` and the finish and street-front fields are in the engine too. *Left for later tasks:* `Calendar` (needs products, E6), `Frontage` (needs segments, E7), `SaveMigration`.  Everything that reads `Content.*` goes through the pack | M | E2 | LOAB runs entirely through `BarPack` |
| E4 ✅ | Replace `Roles` with `RoleDef` (name, wage band, tasks, when they work, uniform). Old saves map role numbers to ids | M | E3 | Old LOAB saves load; staff behave the same |
| E5 🟡 | Replace `ItemFn` with capability tags (`Serve`, `Seat`, `Toilet`, `Entertain`, `Store`, `Display`, `Prep`, `Equipment`, `Stay` …) | M | E3 | The scoring in `Layout`, `Vibe` and `Service` reads tags; LOAB numbers unchanged |
| E6 | Bring `DrinkDef` and the dish definition together as `ProductDef` (category, station, prep time, shelf life, revenue type). LOAB's drinks and food become two product lists | M | E3 | Menus, pricing, stock and kegs unchanged |
| E7 | Replace `Seg` with `SegmentDef` (preferences, arrival curve across the session, how they hear about you, review style) | M | E3 | Same arrivals and satisfaction in a balance run |
| E8 | Replace `CState` with `VisitFlow`: a state machine each pack builds from shared steps (enter, queue, order, consume, browse, pick, checkout, use-equipment, stay, leave). Split `Service.cs` (1,900 lines) into the engine loop and LOAB's bar visit | L | E5–E7 | The bar flow reproduces today's numbers within balance tolerance |
| E9 | Replace "night" with `Session`: opening hours, parts of the day, more than one part per day (bake then shop), and days with no closing time (hotel) | M | E8 | LOAB unchanged; a test pack with a two-part day runs in SimRunner |
| E10 | Add `Revenue` types: per sale (today), subscription, booking. Economy and the money screen read them | M | E9 | A test pack with subscriptions balances in SimRunner |
| E11 | Make content come from packs for each system: crises, cards and stories, mini-games, career acts, scenarios, challenges, trophies, award categories, legacy text | M | E3 | LOAB's content lives entirely in `BarPack` |
| E12a ✅ | **Shared art kit into the engine:** the shaders (Halo, Decal, TiltShift) and materials (Lit, Glow, …) move to the package's `Resources`; the material and colour cache, glow, and the building blocks (`Part`, `BevelBox`, `Rod`, `Group`, `Merge`, stools) become a public `ModelKit`; `SurfaceDetail` textures and `Decals` become engine services | M | E2 | The bar looks identical (side-by-side QA shots) |
| E12b ✅ | **Shared furniture library:** models that suit any premises move out of the bar into the engine, made from a model id plus colours (not bar `ItemDef`s). Seating (chairs, stools, tables, booths, sofas, rugs, beanbags), lighting (Edison bulbs, candles, festoon, chandelier, neon), decor (plants, ferns, frames, bookshelves, chalkboard, curtains, fireplace, fish tank, dog bed), and basics (toilets, TV, speakers, piano). Bar-only models stay in the bar's pack (bar counter, taps, kegs, pool, darts, pinball, jukebox …) | L | E12a, E5 | The bar looks identical; a café test scene builds from the library alone |
| E12c 🟡 | **Shared people and building:** customer and staff bodies with outfits each pack supplies (uniforms, gym kit, chef whites); the building shell (walls, floors, windows, neighbours, the street, street front, lighting, weather and seasonal decorations) | L | E12a | The bar looks identical | *Started: `People.cs` (`Person`, `PeopleKit`) and `PremisesView` (room, shopfront, street, furniture, ghost, selection) from the café; the bar moves on later.*
| E12d | `WorldView` stops naming bar items: packs register their own models and any special visuals (the trophy shelf, the chef in the hatch) | M | E12b, E12c | The bar looks identical |
| E12e | **Model gallery:** a QA page (`?qa=gallery`) that lays out every model in the kit, the furniture library and the current pack, by day and in first person with textures and decals, for checking shared art changes across games | S | E12b | Screenshot of the gallery for each game in its QA folder |
| E12f ✅ | **Shared UI theme:** the base stylesheet and panel settings move into the engine; each game overrides colours, fonts and logo in a small theme file | S | E13 | The bar's UI is unchanged; a test theme recolours everything |
| E13 🟡 | UI shell: the HUD tabs, title / new career / continue / sandbox / scenarios / daily screens, cards and the summary at the end of the day are driven by the pack (names, tabs, theme colours, logo, mentor) | L | E11 | LOAB's UI is pixel-identical in QA shots, on desktop and phone | *Now also: `HudShell` (top bar, tabs, side panel, goal, open and speed buttons, toasts, modals) and `PremisesRunner` (camera, building, selection, saves by slug), from the café.*
| E14 🟡 | Saves and online features named per game: save keys `<slug>_save*` (LOAB keeps `loab_save`), leaderboards and shared items keyed by game in Firestore, and a matching `firestore.rules` update (the owner publishes) | S | E3 | Two games in the same browser never see each other's saves |
| E15 🟡 | Build pipeline: a CI job for each game (path filters: engine changes rebuild every game, a game's own changes rebuild only that game), output to `site/games/<slug>`, and a `games.json` entry | M | E1 | LOAB deploys as today; a "hello" test game deploys to `/games/hello` and isn't listed |
| E16 ✅ | `tools/new-game.sh <slug> "<Title>" <Prefix>`: makes `games/letsopena/<slug>` from the café's skeleton with an empty pack, SimRunner, CI entry and checklist | S | E13–E15 | A new game shell runs in the browser in under an hour |
| E17 🟡 | Engine tests: the shared rules tested with a tiny test pack, separate from LOAB | M | E8–E10 | Engine tests run in CI alongside the game tests |

### Phase C: café (proves the engine)

| ID | Task | Size | Depends on |
|---|---|---|---|
| C1 ✅ | `CafePack` set-up: title, theme colours, logo, mentor, street front, save keys, arcade entry | S | E16 |
| C1a ✅ | **Early access listing:** as soon as C3 gives a playable day, list it in the arcade tagged `early-access` | S | C3 |
| C2 🟡 | Products, suppliers (roasters), roles, segments, items (data) | M | C1 |
| C3 ✅ | Café visit flow: takeaway vs sit-in; a three-part day | M | C2, E9 |
| C4 🟡 | Signature system: how long people stay vs tables turning over, laptop policies, sockets and Wi-Fi | M | C3 |
| C5 🟡 | Latte-art and order-calling mini-games | M | C3 |
| C6 🟡 | Loyalty cards (regulars), home baking unlock, crises (machine breaks, milk delivery) | M | C3 |
| C7 🟡 | Career (3 acts and a final goal), scenarios ×3, daily challenge, trophies, award categories | M | C4–C6 |
| C8 | Models (about 35), uniforms, ambient sound, first-person textures | L | C2 |
| C9 | Balance bands and tuning, year-long soaks, phone layout QA, thumbnail, list in the arcade | M | C7, C8 |

### Phase R: restaurant

| ID | Task | Size | Depends on |
|---|---|---|---|
| R1 🟡 | Pack set-up, products (courses, wine, tasting menus, allergens), roles, segments, items | M | C9 |
| R2 | Bookings diary: walk-ins and bookings, no-shows, deposits, table turns | L | R1 |
| R3 🟡 | Table service: hosts, waiters, course timing between kitchen and floor; generalise LOAB's `Dining` into the engine | L | R1 |
| R4 ✅ | Menu engineering on the money screen (which dishes make money vs which are popular) | S | R3 |
| R5 🟡 | Running-the-pass mini-game; crises (critic, allergy, no-shows, extractor fan) | M | R3 |
| R6 🟡 | Career with a fictional food guide and stars, scenarios, daily challenge, trophies, awards | M | R2–R5 |
| R7 | Models (about 40), table settings, kitchen line, sound | L | R1 |
| R8 | Balance, soaks, QA, thumbnail, list in the arcade | M | R6, R7 |

### Phase B: bakery

| ID | Task | Size | Depends on |
|---|---|---|---|
| B1 🟡 | Pack set-up, products (breads, viennoiserie, cakes, seasonal), roles, items | M | R8 |
| B2 | **Engine:** a production chain (ingredients → process with stages and capacity → stock that goes off) as a shared system | L | B1 |
| B3 🟡 | The two-part day: production planning (03:00) then the shop (07:00); markdowns and waste | M | B2, E9 |
| B4 🟡 | Business orders: wholesale to fictional cafés and restaurants nearby, celebration cakes with deadlines | M | B3 |
| B5 🟡 | Loaf-shaping or cake-decorating mini-game; crises (oven fails, short flour order, power cut) | M | B3 |
| B6 🟡 | Career, scenarios, daily challenge, trophies, awards | M | B3–B5 |
| B7 | Models (about 30: ovens, proving cabinets, racks, display), flour-dust decals, sound | L | B1 |
| B8 | Balance, soaks, QA, thumbnail, list in the arcade | M | B6, B7 |

### Phase G: grocer

| ID | Task | Size | Depends on |
|---|---|---|---|
| G1 🟡 | Pack set-up, product ranges, roles, segments, items (shelving, fridges, tills, self-checkout) | M | B8 |
| G2 🟡 | **Engine:** stock control (orders, delivery times, shelf space, fresh goods going off), reusing B2's perishable stock | M | G1 |
| G3 🟡 | Self-service visit flow: shopping lists, browsing paths, items not found and the lost sale, till queues | L | G1, E8 |
| G4 🟡 | Pricing and offers, local lines, seasonal ranges | M | G2 |
| G5 🟡 | Till-scanning mini-game; shoplifting (generalises the door check); crises (fridge breaks, recall, panic buying) | M | G3 |
| G6 🟡 | Career, scenarios, daily challenge, trophies, awards | M | G2–G5 |
| G7 | Models (about 35), product packaging generated in code, sound | L | G1 |
| G8 | Balance, soaks, QA, thumbnail, list in the arcade | M | G6, G7 |

### Phase Y: gym

| ID | Task | Size | Depends on |
|---|---|---|---|
| Y1 🟡 | Pack set-up, membership plans, roles, segments, items (cardio, weights, studio, changing rooms) | M | G8 |
| Y2 🟡 | Members kept and lost: monthly income, progress, crowding at peak times; the January joiners | L | Y1, E10 |
| Y3 🟡 | Classes and timetable: instructors, studio slots; personal trainer income | M | Y1 |
| Y4 🟡 | Equipment wear and injury risk (generalises wear); crises (injury, showers, heatwave, rival budget gym) | M | Y2 |
| Y5 🟡 | Class-rhythm or spotting mini-game; smoothie bar (reuses café products) | M | Y3 |
| Y6 🟡 | Career (up to a leisure centre with pool and courts), scenarios, daily challenge, trophies, awards | M | Y2–Y5 |
| Y7 | Models (about 40), animations of people using the equipment, gym sound | L | Y1 |
| Y8 | Balance (over years, not nights: memberships are slow), soaks, QA, thumbnail, list in the arcade | M | Y6, Y7 |

### Phase H: hotel

| ID | Task | Size | Depends on |
|---|---|---|---|
| H1 🟡 | Pack set-up, room types and rates, roles, segments, items | M | Y8 |
| H2 | **Engine:** several floors (stairs and lifts, building and switching floors in the view, walking between floors in first person) | L | H1, E12d |
| H3 🟡 | Guests who stay several days; the round-the-clock day (check-out, housekeeping, check-in, evening, overnight) | L | H1, E9 |
| H4 🟡 | Bookings calendar: advance bookings, cancellations, overbooking, rate setting, occupancy and revenue per room | L | H3 |
| H5 🟡 | Housekeeping turnover and room condition (wear and decals on rooms) | M | H3 |
| H6 | Reuse: café breakfast, bar, restaurant and function room / weddings, as optional extensions | M | H3, C9, R8 |
| H7 🟡 | Front-desk mini-game; crises (overbooking, lift, burst pipe, noise, famous guest) | M | H3 |
| H8 🟡 | Career (B&B → boutique → landmark), scenarios, daily challenge, trophies, awards | M | H4–H7 |
| H9 | Models (about 45: rooms, lobby, lift), sound | L | H1 |
| H10 | Balance, soaks, QA, thumbnail, list in the arcade | M | H8, H9 |

### Running alongside

| ID | Task | Size |
|---|---|---|
| X1 | A **series hub** in the arcade: a "Let's Open A…" collection card linking the games, without merging them | S |
| X2 | *Parked (owner: separate for now).* A **series profile** (trophy count across games, shared Hall of Fame tab) | M |
| X3 | Cross-promotion inside games (for example, the café's mentor mentions the bar down the road), with no gameplay dependency | S |
| X4 | Keep `DEVELOPMENT_PLAN.md`-style plans and progress logs, one per game | ongoing |

## 6a. Progress and how the café was built (30 Nov, overnight)

- **Done:** E1, E2, E3, E4, E12a, E12b. **Partly done:** E5 (`ItemFn` gains `Station` and `Display`; capability tags not needed yet), E13 (`UiKit` helpers in the engine; the bar's HUD uses them), E14 (the café saves under its own `cafe_` keys; the bar keeps `loab_`), E15 (reusable `letsopena-build.yml`; the café uses it, the bar still has its own workflow).
- **The café went first, on the engine as it stands.** Rather than extract the bar's whole night (E6–E10, the biggest and riskiest part) before the café could exist, the café has its own compact day loop (`CafeDay`: queue, till, baristas per machine, seats, parties, reviews) on top of the shared state, catalogue, layout and pathfinding, model kit, furniture library, camera and UiKit. That got it to early access in one night. **Listed in the arcade on 30 Nov at about 21:15** (tagged early access), with a latte-art pour when drinks back up (C5, part), stamp-card loyalty (C6, part) and the laptop policy (C4, part).
- **The restaurant followed the same night** (about 23:00): `tools/new-game.sh` made the project, and its view, HUD and runner are thin subclasses of the engine's `PremisesView`, `HudShell` and `PremisesRunner`, which were taken out of the café first. Its day: two services, parties at tables, waiters, chefs per range, a porter, ingredient quality and the City Food Guide.
- **Then the bakery, the shop, the gym and the hotel**, the same way, overnight into Tuesday. All six games are in the arcade in early access by Tuesday morning. Each has its own simulation (with a scripted player and tests), models, palette and title; the hotel is single-storey for now (H2, several floors, is still to do). The generic parts of `CafeDay` (arrivals by hour, the queue, seats) are the starting point for `VisitFlow` and `Session` (E8, E9), and the bar moves onto them later, with its balance as the gate.

## 6b. Where things stand (Monday 30 November, late evening)

| Game | Folder / arcade slug | Status | Tests |
|---|---|---|---|
| Let's Open A Bar! | `bar` / `loab` | Full game; now on the shared engine for state, catalogue, layout, art kit, furniture, UI helpers | 69, balance 17/18 |
| Let's Open A Café! | `cafe` / `cafe` | Early access, live, thumbnail | 9 + 6 series |
| Let's Open A Restaurant! | `restaurant` / `restaurant` | Early access, live, thumbnail | 7 + 6 series |
| Let's Open A Bakery! | `bakery` / `bakery` | Early access, live, thumbnail | 8 + 6 series |
| Let's Open A Shop! | `grocer` / `grocer` | Early access, live, thumbnail | 8 + 6 series |
| Let's Open A Gym! | `gym` / `gym` | Early access, live, thumbnail | 7 + 6 series |
| Let's Open A Hotel! | `hotel` / `hotel` | Early access, single storey, live, thumbnail | 8 + 6 series |

**Shared engine (`games/letsopena/engine`)**: `PremisesState`, `Catalog`/`GamePack`, `Layout` (grid, paths, seats), `PremisesGame` (building, staff, weather, ratings), `Rng`; view: `ModelKit`, `FurnitureLibrary` (30 models), `People`, `PremisesView`, `PremisesRunner`, `CameraRig`, `SurfaceDetail`, `Decals`, `Sfx`, `TiltShift`, shared shaders and materials; UI: `UiKit`, `HudShell`. Every series game is a thin layer on these; the bar uses the lower half (it keeps its own view, HUD and runner for now).

**Centralised on 30 Nov / 1 Dec** (after measuring how much code was repeated in three or more games):

| What | Was repeated | Now in the engine | Each game keeps |
|---|---|---|---|
| Aspect-ratio fitting | bar only | `UI/AspectFit` (1366x800 landscape, 800x1366 portrait, `ar-tall`/`ar-wide`, phone boost, large text) | nothing |
| Stylesheets | 88% | `Resources/UI/Series.uss` (all layout) | an 8-colour palette (`--brand*` variables), ~60 lines |
| WebGL build scripts | 81% | `Editor/SeriesBuild` | one line: `SeriesBuild.BuildWebGL("cafe", "Let's Open A Café!")` |
| Runners (clock, saves, boot) | 79% | `PremisesRunner`: `BootScene`, `MakeRig`, `OpenUp`, `SkipDay`, `NextDay`, `TickClock`, `Save`, default building hooks | its types, save fix-ups, extra keys |
| Day cycle | each game's own | `PremisesGame`: `IsOpen`, `InReport`, `Open`, `Tick`, `NextDay` | the day itself |
| HUD tabs and screens | 56% | `HudShell`: `BuildPanel`, `StaffPanel`, `Kpi`, `Reviews`, `TitleScreen`, `NewGameModal` | its own tabs (menu, money …), intro, help, report figures |
| Names, days, seasons | 100% identical | `Sim/Names` | nothing |
| Test runners | 44% | `Tools~/SimHarness` (`Harness.T`, `RunDay`, six `[series]` checks every game runs) | its own tests and scripted player |

| Morning events (crises) | new | `Sim/Events` + `PremisesGame` (roll, save, choose, shared effects, today's demand), `HudShell.ShowEvent`, runner asks before opening | five events in its own `<Game>Events.cs` |

**Morning events (1 Dec, early hours):** the crises in C6, R5, B5, G5, Y4 and H7 are one shared system. Some mornings (about one in three allowed mornings, with at least three days between them, never before day 3) something happens and you choose: the café's espresso machine plays up, a critic books the restaurant, the bakery's oven won't heat, the shop's fridge dies, a budget gym opens nearby, a pipe bursts in the hotel. Choices cost money, change today's demand, nudge the star rating, staff morale, word of mouth or item wear. Every game has five. The mini-games in those tasks now have a first form (the shared hands-on bar, below). `qa=event` in the URL shows the first event on day one for QA.

| Trophies | new | `Sim/Trophies` (nine common), `PremisesGame.CheckTrophies` at closing, toast, `HudShell.TrophyButton`/`ShowTrophies` | two of its own (`GameTrophies`) |

**Trophies (1 Dec, early hours):** the trophy part of C7, R6, B6, G6, Y6 and H8. Nine common (first day, week, month, year, four and five stars, a team of five, £25,000, ten crises handled) and two per game (café: 150 served in a day, five perfect latte-art pours; restaurant: a guide star, 120 covers; bakery: 300 sold, a day with no waste; shop: 250 served, a day with nothing missing; gym: 1,000 members, 60 class places; hotel: every room sold with eight or more, 300 guests). Targets checked against 12-week scripted runs. Scenarios, the daily challenge and longer careers followed (below).

| Goals | 100% identical | `Sim/Goals` (`Goal.Of`), `PremisesGame.CheckGoals`, `HudShell.ShowGoal` | its goal list |
| Daily challenge | new | `PremisesRunner.StartDaily` (date seed, own save key, today's best), `HudShell` button, intro and result | two one-line hooks (`MakeCareer`, `Bind`) |

**Daily challenge (1 Dec, early hours):** the daily-challenge part of C7, R6, B6, G6, Y6 and H8. Every title screen has a Daily challenge button: today's start is the same for everyone (seeded by the date: place, staff, weather, morning events), seven days, finish with as much cash as you can. It saves under `<slug>_daily_v1`, so careers are untouched; today's best is kept in the browser. A `[series]` test checks the same seed plays out the same. Online leaderboards for it would need Firestore rules (owner decision).

| Scenarios | new | `Sim/Scenarios` (`Rescue`, `Profit` factories), `PremisesGame.StartScenario/CheckScenario`, runner start/result and save key, `HudShell` list and result | its targets, and any scenario of its own |

**Scenarios (1 Dec, early hours):** the scenario part of C7, R6, B6, G6, Y6 and H8. Every game has "The rescue" (a run-down place with a two-star rating to turn round) and "Make it pay" (trading profit in a set time; building spend doesn't count against you); the café adds "The new offices" (150 in a day), the restaurant "Chasing a star" (a guide star in 56 days), the gym "Grow the club" (400 members in 28 days). Targets tuned so the scripted player wins some but not all (`dotnet run -c Release -- scenarios` prints wins and what it reached):

| Game | The rescue | Make it pay |
|---|---|---|
| Café | 3.4★ in 28 days | £1,500 in 14 |
| Restaurant | 4.0★ in 28 | £4,000 in 14 |
| Bakery | 3.0★ in 28 | £2,300 in 14 |
| Shop | 2.7★ in 35 | £5,000 in 14 |
| Gym | 3.8★ in 28 | £1,800 in 42 |
| Hotel | 2.8★ in 42 | £3,500 in 21 |

| Hands-on mini-game | café only | `PremisesGame.Assist*` hooks, `HudShell` timing-bar panel, P key | what helping does in its day |

**Hands-on (1 Dec, early hours):** the café's latte-art pour became a shared timing bar (a marker sweeps, press when it's over the green; accuracy is quality), shown whenever two or more jobs are waiting. Each game says what helping does: the café pours a drink (perfect = latte art), the restaurant cooks the next ticket on the pass (quality counts towards the food score), the bakery serves the next customer, the shop puts the next basket through a till, the gym helps a member who's waiting for kit, the hotel checks the next guest in or out. Misses cost a little goodwill. This is the mini-game part of C5, R5, B5, G5, Y5 and H7 in a first form; each could grow its own look later.

**Longer careers (1 Dec, early hours):** each game's six goals are followed by five shared long-game goals (£15,000 in the bank, through the first year, four stars from 60 reviews, £40,000, 4.5 stars from 150), so a career is eleven goals ("Goal n of 11" in the goal box). Goals further down count and pay if reached first, so one hard goal (four stars, for a struggling shop) no longer stalls everything after it. `dotnet run -c Release -- career` shows when the scripted player reaches each over 24 weeks: café, bakery and shop 6 of 11, hotel 5, restaurant and gym 10. The scripted players are average; the rating goals are the hard part for them (café 3.6★, shop 2.8★, hotel 3.1★).

| Season review | new | `PremisesGame.MarkSeasonStart/LastSeason`, `HudShell.ShowSeasonReview`, runner shows it on the first morning of a season | nothing |

**Season review and the arcade (1 Dec, early hours):** every 28 days a career shows the season in review (trading profit, rating and its change, reviews, trophies) and a placing in the town's (fictional) Small Business Awards: highly commended from 3.3★, bronze 3.7★, silver 4.1★, gold 4.5★, bronze and up needing a profit. On the arcade, tags have friendly names ("Let's Open A…", "Early access"), `?tag=lets-open-a` opens the library filtered to the series, and every series title screen has an "All of them" button that goes there.

**Menu engineering (R4) and smaller things (1 Dec, early hours):** the restaurant's Money tab classes each dish against the rest of its course from a running average of sales: stars (popular and profitable), plough horses (popular, low margin: raise the price), puzzles (profitable, rarely ordered: push it), dogs (drop it). Every game's How to play gains a shared section on the series features, and Enter on the end-of-day report goes on to the next morning.

**Café Wi-Fi (C4) (1 Dec, morning):** the Café tab has free Wi-Fi (£6 a day, booked with the rent): 30% more remote workers hear about you and anyone on a laptop stays 30% longer, which fills a quiet morning but holds tables at the busy times; it works with the laptop policy (no laptops 12 till 2, or a minimum spend).

**Gym smoothie bar (Y5, first part) (1 Dec, morning):** from day 8 the gym can build a smoothie bar (£1,800, under Decor). Happy visitors sometimes buy one on the way out (a fifth to three in ten, £4.50 each, £1.60 to make); it shows in the books and the report. The class-rhythm mini-game half of Y5 is covered for now by the shared hands-on bar.

**Wear and repairs (Y4, shared), shop offers (G4) (1 Dec, morning):** the Build tab's selected-item card shows wear and a Repair button (up to a third of the price, in proportion to the wear) in every game. The gym's kit also wears with every use, and kit past half-worn puts members off ("worn-out kit" complaints). The shop's Stock tab has a special offer: one range a quarter off, more shoppers come in for it, it's twice as likely to be on their list and they buy one more; bread sold more than twice as much on offer in a five-day test.

Not centralised yet: the bar (it keeps its own 1,200-line HUD and 700-line runner; moving it onto `HudShell`/`PremisesRunner` is the biggest remaining step and needs pixel-comparison QA), and each game's day simulation and view (these are what make the games different).

**Tooling**: `tools/new-game.sh` makes a new game; `letsopena-build.yml` builds any game (race-safe when several land at once); `loab-ci.yml` runs every game's tests and compile checks on each push.

## 6c. Handover (Tuesday 1 December, morning)

*Written for the owner at the end of the overnight autonomous run (30 Nov evening to 1 Dec 12:00).*

**Done, live and checked in the browser**
- Seven games in the arcade: the bar (full) and café, restaurant, bakery, shop, gym, hotel (early access), each with a thumbnail and the "Let's Open A…" tag; `?tag=lets-open-a` filters the arcade to the series.
- The shared engine now carries almost everything the six series games have in common (table in 6b): layout and stylesheet, aspect-ratio fitting (landscape, portrait, ultra-wide, phone), the WebGL build, the game loop and saves, the HUD tabs and screens, names, goals, morning events, trophies, the daily challenge, scenarios, the hands-on mini-game, season reviews, wear and repairs, and a headless test kit with 11 `[series]` checks every game runs.
- Game-specific additions: menu engineering for the restaurant (R4), special offers for the shop (G4), worn kit and a smoothie bar at the gym (Y4, Y5), hotel occupancy / average rate / revenue per available room (H4), free Wi-Fi at the café (C4), and the shop's opening stock now fits its fixtures.
- Checked on desktop, a phone held sideways and an upright tablet; fixes from that: the hands-on panel and side panels in portrait, the goal box covering side panels, "Seats 1" on gym kit, long item names, report notes coloured by meaning.
- Every change was compiled, tested headless, built by CI, deployed and checked with screenshots (desktop, and phone or tablet where layout changed). Fixes found that way: the open button clipping on a portrait tablet, the hotel tagline beside its button on touch screens, the hands-on panel position, the goal box covering the side panel, touch wording, unearned trophies showing filled stars, crowded shop and restaurant rows.

**For developers:** `games/letsopena/README.md` explains the layout, the headless checks (`test`, `play`, `scenarios`, `career`), the live-build test hooks (`qa=event`, `qa=dailyend`, `qa=seasonend`, `qa=handson`) and how to start a new game with `tools/new-game.sh` (fixed this morning: it would have built a new game over the café; checked with a dry run).

**Gates at hand-over (10:00):** bar 69/69 tests, balance 17/18, every game's and the engine's compile check 0 errors, `npm run check` OK; series tests café 24, restaurant 22, bakery 22, shop 23, gym 22, hotel 22 (each includes the 11 shared `[series]` checks).

**Not done / next**
1. Move the bar onto the shared HUD and runner (E13 for LOAB). The biggest remaining duplication (the bar keeps a 1,200-line HUD and a 700-line runner), but it has many bar-only features (sandbox, scenarios, daily, visiting, walk mode), so it needs a careful step-by-step move with screenshot comparison. Recommended as the next big piece.
2. Each game's own deep systems: the bakery's production chain (B2), the restaurant's bookings diary (R2), the hotel's floors (H2), the gym's classes and smoothie bar (Y3/Y5), the café's laptop and linger rules (C4).
3. Art: each game still uses the shared furniture with recolours; per-game models (C8, R7, B7, G7, Y7, H9) and sound.
4. Balance: the scripted players are average, so rating goals are hard for them in the café, shop and hotel; real play will tell whether the targets are right.

**Owner decisions needed**
- Online leaderboards for the daily challenge and trophies would need new Firestore collections and rules (the owner publishes `firestore.rules`).
- When to take the early-access tag off each game (section 5 lists the criteria).
- Whether to start the bar migration (item 1 above) next.

## 7. Risks

| Risk | What we do about it |
|---|---|
| Extraction quietly changes LOAB's balance | The gate after every E task; extract in small steps; balance numbers recorded before and after each step in the progress log |
| The engine is shaped around guesses | Only generalise when the café (and later games) actually need it. E8–E10 use a tiny test pack, and nothing extra gets built until a real game needs it |
| CI time and Unity licence use grow with each game | Path-filtered builds (E15). Builds for different games don't cancel each other |
| Games feel like reskins | Each game has a signature system (section 4) that the "done" list requires |
| The view and UI are big files with bar names in them (`WorldView` 1,750 lines, `Hud`×3 about 3,300 lines) | E12a–f and E13 are the largest tasks; do them after the sim work, with pixel-comparison QA |
| Firestore rules aren't published (already true for LOAB) | E14 includes the rules change; it's still the owner's action to publish them |

## 8. Keeping "It takes a Village" possible

Nothing here builds the Village, but these choices keep it within reach:
- **The sim stays plain, repeatable C#** with no Unity, so a server can run it later as the single source of truth.
- **Business orders (B4) and stock control (G2)** are the first trade between premises; the bakery's wholesale orders stand in for player-run cafés.
- **Funded services (library, school)** need a non-cash measure of success; `Revenue` (E10) should keep room for one.
- **Each pack's `SegmentDef`** should describe people in terms that could later become shared townspeople moving between premises.

## 9. Owner decisions (30 Nov 2026)

1. **Titles:** "Let's Open A …!" for all six.
2. **Repo layout:** everything under `games/letsopena/` (`bar`, `cafe`, `restaurant`, `bakery`, `grocer`, `gym`, `hotel`, plus the shared `engine`). LOAB has moved there.
3. **Mentors:** a new mentor for each game.
4. **Series profile (X2):** keep games separate for now. X2 is parked.
5. **Release order:** café → restaurant → bakery → grocer → gym → hotel.
6. **Releasing:** every game goes into the arcade as soon as it's even remotely ready, tagged early access (section 5).
