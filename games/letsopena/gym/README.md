# Let's Open A Gym! (early access)

The sixth game in the Let's Open A... series (`../SERIES_DESIGN.md`), on the shared engine in `../engine`.
Ironworks Gym, above a carpet shop. Keep the kit working, the classes full and the members coming back.

Plays at <https://arcade.oriondesign.xyz/play.html?game=gym>.

## The game

- **Members, not customers:** income is the monthly fee (paid daily across the month) from everyone signed up,
  plus personal training. Six kinds of member (regulars, lifters, class-goers, older members, students and
  January's New Year joiners) visit on their own schedules, mornings and evenings above all.
- **The floor (06:00-22:00):** each visit wants cardio, weights or a class. If nothing's free they wait, then
  give up. Classes need the studio and an instructor at the times you set.
- **Joining and leaving:** each kind has a mood. Happy members stay and bring friends; a packed, grubby, dear gym
  loses them, and prospective members who see a rammed floor don't join.
- **January:** a rush of New Year joiners, most of whom drift off by spring unless you keep them.
- Wages, rent (£160) and kit upkeep are paid daily.

## Checks

    cd Tools/SimRunner && dotnet run -c Release -- test          # 7 tests (one plays a full year)
    cd Tools/SimRunner && dotnet run -c Release -- play 112 1    # a scripted owner, every 4th day
