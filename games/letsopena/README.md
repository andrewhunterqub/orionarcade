# The Let's Open A… series

Seven small management games on one shared engine, each its own Unity project and its own page in the arcade
(`arcade.oriondesign.xyz`, and `?tag=lets-open-a` for the whole series). The plan, the task list and the
handover are in [`SERIES_DESIGN.md`](SERIES_DESIGN.md); the bar's own history is in `bar/DEVELOPMENT_PLAN.md`.

| Folder | Game | Arcade slug |
|---|---|---|
| `bar` | Let's Open A Bar! (the original, full game) | `loab` |
| `cafe` | Let's Open A Café! | `cafe` |
| `restaurant` | Let's Open A Restaurant! | `restaurant` |
| `bakery` | Let's Open A Bakery! | `bakery` |
| `grocer` | Let's Open A Shop! | `grocer` |
| `gym` | Let's Open A Gym! | `gym` |
| `hotel` | Let's Open A Hotel! | `hotel` |
| `engine` | The shared engine (Unity package `com.orion.letsopena.engine`) | |

## What's shared and what isn't

The engine holds the state, catalogue, layout and building rules, staff, weather and reviews (`Runtime/Sim`);
the art kit, furniture, people, camera and view (`Runtime/View`); the HUD shell, stylesheet and screen fitting
(`Runtime/UI`, `Runtime/Resources/UI/Series.uss`); the WebGL build (`Editor/SeriesBuild`); and the headless test
kit (`Tools~/SimHarness`). Shared features every series game gets from it: goals, morning events, trophies, the
daily challenge, scenarios, the hands-on timing bar, season reviews, wear and repairs.

Each game keeps its own day simulation (`Assets/Scripts/Sim/<X>Day.cs`), its content and goals, its own tabs
(menu, stock, rooms …), its view and models, and a colour palette (`Assets/Resources/UI/<X>.uss`). The bar still
keeps its own HUD and runner (moving it onto the shared ones is the next big task; see the handover).

## Checks (no Unity needed)

From a game's folder:

```
cd Tools/SimRunner && dotnet run -c Release -- test        # the game's tests plus the shared [series] checks
dotnet run -c Release -- play 28 1                          # a scripted player, printing each day
dotnet run -c Release -- scenarios                          # each scenario five times: wins and what was reached
dotnet run -c Release -- career                             # when the scripted player reaches each goal (24 weeks)
cd ../UnityCheck && dotnet build -c Release                 # compiles the game as Unity would
```

For the bar, also `dotnet run -c Release -- balance` (must stay at 17/18 or better). The engine compiles on its
own with `engine/Tools~/EngineCheck`. CI (`.github/workflows/loab-ci.yml`) runs all of these on every push, and
each game's `<slug>-build.yml` builds it for WebGL and publishes it to `site/games/<slug>`.

## Test hooks for the live build

Add these to the play page's address (`play.html?game=cafe&qa=…`) to reach things quickly:

| Hook | What it does |
|---|---|
| `qa=event` | The first morning event appears on day one |
| `qa=dailyend` | The daily challenge starts on its last day (to see the result screen) |
| `qa=seasonend` | A new career jumps to the last day of autumn (to see the season review) |
| `qa=handson` | The hands-on bar shows all day |

## Making a new game

```
games/letsopena/tools/new-game.sh <slug> "Let's Open A <Thing>!" <ClassPrefix>
```

makes `games/letsopena/<slug>` from the café's skeleton (project settings, packages, scene, palette, a one-line
build script, test runner and compile check) and `.github/workflows/<slug>-build.yml`. Then write the game's
`Assets/Scripts` (copy from the café and rename), add it to `HudShell.SeriesGames`, and add tests.
