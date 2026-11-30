# Let's Open A Restaurant! (early access)

The third game in the Let's Open A... series (`../SERIES_DESIGN.md`), on the shared engine in `../engine`.
Take over Marlowe's, a tired neighbourhood bistro, and win a star in the (fictional) City Food Guide.

Plays at <https://arcade.oriondesign.xyz/play.html?game=restaurant>.

## The game

- **Two services a day:** lunch 12:00-15:00 and dinner 18:00-22:00 (the quiet afternoon is skipped).
- **Parties** of one to six (couples, families, business lunches, groups of friends, food lovers, tourists) wait at
  the door for a free table that fits them, and leave if they wait too long.
- **Waiters** seat them, take the order, run each course from the pass and bring the bill. **Chefs** cook a course
  for a whole table at a time, one chef per range; a prep bench speeds them up and a kitchen porter keeps the
  kitchen clean and quick.
- **Food quality** comes from the dishes, the chef's skill and the ingredients (basic, local or premium).
  Happiness also comes from waits, prices against the crowd's budget, the table, decor, candles, music and cleanliness.
- **The City Food Guide** visits unannounced (from day 7): great food and happy diners earn up to three stars,
  which bring in more diners. Lose your touch and they take them away.
- Rent (£260), wages and about £3.50 per cover are paid each day. Goals pay cash rewards.

## Code

| Folder | What's there |
|---|---|
| `Assets/Scripts/Sim` | No Unity: `RestContent` (items, dishes, crowds, roles), `RestState` (the save), `RestDay` (a day of service), `RestGame` (building, staff, the day, the books, goals, the food guide) |
| `Assets/Scripts/Game` | Unity, on the engine's base classes: `RestRunner` (`PremisesRunner`), `RestView` (`PremisesView`), `RestHud` (`HudShell`), `RestModels` (the pass, the range, the prep bench) |

## Checks

    cd Tools/SimRunner && dotnet run -c Release -- test          # 7 tests
    cd Tools/SimRunner && dotnet run -c Release -- play 28 1     # a scripted player, one line a day
    cd Tools/UnityCheck && dotnet build                          # the Unity scripts compile
