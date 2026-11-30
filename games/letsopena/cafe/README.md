# Let's Open A Café! (early access)

The second game in the Let's Open A... series (`../SERIES_DESIGN.md`), built on the shared engine in
`../engine`. Take on a tired high-street café and turn it into the place everyone wants their morning coffee.

Plays at <https://arcade.oriondesign.xyz/play.html?game=cafe>.

## The game

- **A day** runs from 07:00 to 17:00. Customers come in by the hour, each kind on its own curve:
  commuters early and in a hurry, remote workers mid-morning, parents after the school run, shoppers at
  lunchtime, students in the afternoon, retirees mid-morning. Some come in pairs.
- They **queue at the till**, order, **wait at the counter** while a barista makes it (one drink per barista
  per espresso machine), then take it away or **find a seat** and stay a while. Too long a queue and they walk out.
- **Bakes** need a pastry cabinet; **food** needs a kitchen corner (from day 4).
- Happiness comes from short waits, fair prices, a seat, comfy furniture, decor, the right music and a clean room.
  Happy customers tell their friends: each crowd's awareness grows (Money tab).
- **Laptops:** remote workers are loyal but hold tables. Welcome them, ban them at lunch or ask for a minimum spend.
- Rent (£110) and wages are paid every day. Goals pay cash rewards.

## Code

| Folder | What's there |
|---|---|
| `Assets/Scripts/Sim` | No Unity: `CafeContent` (items, products, crowds, roles), `CafeState` (the save), `CafeDay` (the day), `CafeGame` (building, staff, the day, the books, goals) |
| `Assets/Scripts/Game` | Unity: `CafeRunner` (boot, clock, input, saves), `CafeView` (room, furniture, people), `CafeModels` (counter, espresso machine, pastry cabinet, kitchen corner), `CafeHud` (UI on the engine UiKit) |
| `Assets/Editor/CafeBuild.cs` | WebGL build to `site/games/cafe` |

From the engine: the save base (`PremisesState`), the catalogue, the grid and pathfinding (`Layout`), random
numbers, the model kit and furniture library, the camera, sound, surface detail and the UiKit.

## Checks

    cd Tools/SimRunner && dotnet run -c Release -- test         # 8 tests
    cd Tools/SimRunner && dotnet run -c Release -- play 28 1    # a scripted player, one line a day
    cd Tools/UnityCheck && dotnet build                         # the Unity scripts compile

CI runs the tests (`loab-ci.yml`) and builds the game (`cafe-build.yml`, using the series workflow
`letsopena-build.yml`) on every push that touches the café or the engine.
