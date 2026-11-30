# Let's Open A... engine

Shared by every game in `games/letsopena/` (see `../SERIES_DESIGN.md`). Each game references this folder as a
local Unity package from its `Packages/manifest.json`:

    "com.orion.letsopena.engine": "file:../../engine"

- `Runtime/Sim`  no Unity: rules that every game shares (also compiled by each game's SimRunner and UnityCheck)
- `Runtime/View` Unity: world view, model kit, camera, surface detail, decals, sound
- `Runtime/UI`   Unity: the HUD shell and title screens

Check it compiles on its own (as Unity builds it): `dotnet build "Tools~/EngineCheck"`.

Code moves in here from `bar/` (Let's Open A Bar!) one step at a time, with the bar's tests, balance and soaks
as the gate after every step (tasks E1-E17).
