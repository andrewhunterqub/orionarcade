# Let's Open A Shop! (early access)

The fifth game in the Let's Open A... series (`../SERIES_DESIGN.md`), on the shared engine in `../engine`.
Patel's Corner Shop: one till, four aisles, two fridges and a produce stand. Be the shop that always has milk.

Plays at <https://arcade.oriondesign.xyz/play.html?game=grocer>.

## The game

- **Self-service (08:00-20:00):** top-up shoppers, families, older locals, students, commuters and food lovers
  come in with a list, walk to the right fixture for each thing (shelves, chillers, the produce stand, the bread
  rack), take what's there, and queue at a till. What's missing, they go without, and remember.
- **Stock:** each evening set tomorrow's order per range on the Stock tab. It's paid for on delivery, has to fit
  on your fixtures, and is out by 8 with a shelf stacker (10 without). Fruit and veg, bread, dairy and chilled
  food partly go off overnight.
- **Markups:** corner shops can charge more, but past about 75% on cost, baskets shrink.
- **Staff:** till staff (one per till), a shelf stacker, security (without it, a little stock walks out).
- Stock, wages and rent (£150) are paid daily.

## Checks

    cd Tools/SimRunner && dotnet run -c Release -- test          # 8 tests
    cd Tools/SimRunner && dotnet run -c Release -- play 28 1     # a scripted shopkeeper
