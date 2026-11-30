# Let's Open A Bakery! (early access)

The fourth game in the Let's Open A... series (`../SERIES_DESIGN.md`), on the shared engine in `../engine`.
Hollins & Daughter has baked on this street for sixty years. Now it's yours.

Plays at <https://arcade.oriondesign.xyz/play.html?game=bakery>.

## The game

- **The bake (04:00-07:00):** your bakers bake tomorrow's plan from the Bake tab, as far as the ovens (three trays
  at a time each) and their hands allow. A proving cabinet makes better bread and pastry; a mixer saves time.
- **Wholesale at 07:00:** standing orders for the café, the restaurant and a deli (from days 5, 8 and 11) go out
  with your driver at trade prices. Three short deliveries and they go elsewhere.
- **The shop (07:00-15:00):** commuters, locals, office workers, families and bread lovers queue for what they
  want; if it's sold out they pick something similar or leave without. Markdown sells what's left at half price
  after 1pm. Whatever's left at closing is wasted.
- Ingredients for everything baked, wages and rent (£140) are paid daily.

## Code

| Folder | What's there |
|---|---|
| `Assets/Scripts/Sim` | `BakeContent` (bakes, shoppers, wholesale customers, items, roles), `BakeState`, `BakeDay` (the bake, the orders, the shop), `BakeGame` |
| `Assets/Scripts/Game` | `BakeRunner`, `BakeView`, `BakeHud` (on the engine's base classes), `BakeModels` (counter, deck oven, proving cabinet, mixer, bread shelves) |

## Checks

    cd Tools/SimRunner && dotnet run -c Release -- test          # 8 tests
    cd Tools/SimRunner && dotnet run -c Release -- play 28 1     # a scripted baker
