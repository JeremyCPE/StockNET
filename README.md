# StockNET

[![CI](https://github.com/JeremyCPE/StockNET/actions/workflows/ci.yml/badge.svg)](https://github.com/JeremyCPE/StockNET/actions/workflows/ci.yml)

A small .NET 10 library that drives the [Stockfish](https://stockfishchess.org/) chess engine from C#: set a position, get the engine's move, evaluate several lines.

Stockfish is a separate program that talks over standard input and output with the [UCI protocol](https://github.com/official-stockfish/Stockfish/wiki/UCI-&-Commands). StockNET starts the process, waits for its answers, turns them into C# objects and stops it.

## Features

- Set a position from a list of moves or a FEN string; malformed input and illegal moves raise an `ArgumentException`.
- Get the engine's move, or an evaluation with several lines, forced mates, checkmate and stalemate.
- Every wait has a time limit. A search that takes too long is stopped and the engine stays usable.
- A missing, stopped or silent engine raises an exception instead of blocking the caller.
- `Dispose` ends the process, and kills it if it does not quit.
- No dependency besides .NET.

## Installation

StockNET is not published on NuGet. Clone it and reference the project:

```bash
git clone https://github.com/JeremyCPE/StockNET.git
dotnet add YourApp.csproj reference StockNET/StockNET/StockNET.csproj
```

You need:

- the [.NET 10 SDK](https://dotnet.microsoft.com/download);
- a Stockfish executable from the [official download page](https://stockfishchess.org/download/). It is not included here.

## Example

```csharp
using StockNET.Core;
using StockNET.Models;

using Stockfish engine = new("/path/to/stockfish", depth: 12, new Settings(multiPV: 3));

engine.SetPosition("e2e4", "e7e5");
Console.WriteLine(engine.GetBoardVisual());
Console.WriteLine($"Engine's move: {engine.GetNextBestMove() ?? "none, the game is over"}");

engine.SetFenPosition("6k1/5ppp/8/8/8/8/8/K3R3 w - - 0 1");
foreach (IMove move in engine.GetEvaluation(depth: 15).Moves)
{
    Console.WriteLine(move is MateMove mate
        ? $"mate in {mate.MateInMoves}: {move.TopNextMoves}"
        : $"{move.Centipawn / 100:+0.00;-0.00}: {move.TopNextMoves}");
}
```

## API

| Member | Purpose |
| --- | --- |
| `SetPosition(moves)` | Play moves in UCI notation from the initial position |
| `SetFenPosition(fen)` / `GetFenPosition()` | Write or read the position in FEN format |
| `GetNextBestMove()` | Engine's move at `Depth`, `null` when the game is over |
| `GetEvaluation(depth)` | Up to `Settings.MultiPV` lines, best first |
| `GetBoardVisual()` | Text drawing of the board |
| `SkillLevel` | Playing strength, 0 to 20 |
| `SearchTimeout` | Time limit of a search, 1 minute by default |

Scores are in centipawns from the point of view of the side to move. Calls are synchronous and an instance is not thread-safe: use one per thread.

| Exception | Cause |
| --- | --- |
| `StockfishException` | The engine cannot start, stopped, or refused an option |
| `TimeoutException` | The engine did not answer in time |
| `ArgumentException` | Malformed FEN, malformed move or illegal move |

## Architecture

```mermaid
flowchart LR
    App[Your application] --> Stockfish
    Stockfish["Stockfish<br/>UCI commands, parsing"] --> Process["StockfishProcess<br/>process, streams, time limits"]
    Process <-->|stdin / stdout| Engine[(Stockfish executable)]
    Stockfish --> Models["Evaluation, CentipawnMove,<br/>MateMove, DrawMove"]
```

| Folder | Content |
| --- | --- |
| `StockNET` | The library |
| `StockNET.Tests` | Tests with a real engine and with the fake one |
| `StockNET.FakeEngine` | Small program that reproduces engine failures: silence, crash, endless search |

## Tests

```bash
STOCKFISH_PATH=/path/to/stockfish dotnet test
```

Without `STOCKFISH_PATH`, the tests that need a real engine are reported as skipped; the others still run. CI runs them all on Linux, Windows and macOS with the official Stockfish 19.

## Known limits

- Recent Stockfish versions stop on an illegal move. `SetPosition` then raises an `ArgumentException` with the engine's reason, and you need a new `Stockfish` instance.
- FEN checks cover the format and the number of kings, not whether the position can occur in a game.
- `DrawMove` means that the side to move has no legal move. Draws by repetition, by the fifty-move rule or by insufficient material are not identified.

## Credits and license

StockNET started from [Stockfish.NET](https://github.com/Oremiro/Stockfish.NET) by Yaroslav Bondarev and is distributed under the same [MIT License](LICENSE).

Stockfish is a separate program under the [GPL v3](https://github.com/official-stockfish/Stockfish/blob/master/Copying.txt). If you ship it with your application, follow its license.
