# Let's Make A Product!

A product design studio game in the Let's Open A… family, on the shared engine in `../engine`, built around Orion
Design's seven-stage process. The design, decisions and progress are in [`DESIGN.md`](DESIGN.md).

```
cd Tools/SimRunner && dotnet run -c Release -- test     # this game's tests and the shared [series] checks
dotnet run -c Release -- play 56 1                       # a scripted studio, day by day
dotnet run -c Release -- career                          # when the scripted studio reaches each goal
cd ../UnityCheck && dotnet build -c Release              # compiles the game as Unity would
```
