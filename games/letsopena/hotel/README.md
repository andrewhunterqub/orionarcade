# Let's Open A Hotel! (early access)

The seventh game in the Let's Open A... series (`../SERIES_DESIGN.md`), on the shared engine in `../engine`.
The Albany: a faded townhouse with five rooms and a lot of potential.

Plays at <https://arcade.oriondesign.xyz/play.html?game=hotel>.

## The game

- **Stays, not visits:** guests book in the morning for tonight (if a room they like is free at a rate they'll
  pay), stay one to four nights, and pay every night their room is occupied.
- **The day (06:00-23:00):** breakfast 7-10 (with a cook and tables), check-outs by 11, housekeepers turn the rooms
  round, check-ins from 2. If a room isn't ready, guests wait in the lobby.
- **Rooms:** singles, doubles, family rooms (day 5) and suites (day 9), each a placeable unit with its own rate.
- **Guests:** business travellers midweek, couples at weekends, families in the holidays, tourists in summer,
  luxury guests for the suite. They review you on the way out (most of them do).
- Wages, rent (£180), laundry and energy are paid daily.
- *Not yet:* more than one floor (series task H2), weddings and events, the hotel bar and restaurant.

## Checks

    cd Tools/SimRunner && dotnet run -c Release -- test          # 8 tests
    cd Tools/SimRunner && dotnet run -c Release -- play 42 1     # a scripted hotelier
