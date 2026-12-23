<img src="assets/deskcells.svg" width="72" alt="DeskCells logo">

# DeskCells
A lightweight Windows desktop organizer with customizable zones.


> Status: all six proofs of concept pass their automated checks; there is no release yet. See the [plan](docs/poc-plan.md) and [results](docs/poc-results.md) (Korean).

## Development

Requires Windows and the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```
dotnet build
dotnet test
dotnet run --project src/DeskCells
```

Starting the app opens its settings; starting it again brings them back. `--background` shows only the zones.

## License

[MIT](LICENSE)
