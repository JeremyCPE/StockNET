using StockNET.Exceptions;
using StockNET.Models;
using System.Globalization;
using System.Text.RegularExpressions;

namespace StockNET.Core
{
    /// <summary>
    /// Drives one Stockfish process over the UCI protocol. Instances are not thread-safe:
    /// use one per thread and dispose it to stop the engine.
    /// </summary>
    public partial class Stockfish : IStockfish
    {
        private static readonly TimeSpan DefaultResponseTimeout = TimeSpan.FromSeconds(10);

        private readonly StockfishProcess _process;
        private readonly TimeSpan _responseTimeout;

        /// <summary>Search depth used by <see cref="GetNextBestMove"/>.</summary>
        public int Depth { get; set; }

        /// <summary>Search depth used by <see cref="GetEvaluation"/> when none is given.</summary>
        public int DepthEval { get; set; } = 20;

        /// <summary>Longest time a search may take before it is stopped.</summary>
        public TimeSpan SearchTimeout { get; set; } = TimeSpan.FromMinutes(1);

        /// <summary>Options sent to the engine at startup.</summary>
        public Settings Settings { get; }

        /// <summary>Playing strength, from 0 to 20.</summary>
        public int SkillLevel
        {
            get => Settings.SkillLevel;
            set
            {
                SetOption("Skill Level", value.ToString(CultureInfo.InvariantCulture));
                Settings.SkillLevel = value;
            }
        }

        /// <summary>Starts the engine and waits until it is ready.</summary>
        /// <param name="path">Path to the Stockfish executable</param>
        /// <param name="depth">Search depth used by <see cref="GetNextBestMove"/></param>
        /// <param name="settings">Engine options, default ones when null</param>
        /// <param name="responseTimeout">Longest wait for a reply outside searches, 10 seconds when null</param>
        /// <exception cref="StockfishException">The engine cannot be started or stopped during startup</exception>
        /// <exception cref="TimeoutException">The engine does not answer</exception>
        public Stockfish(
            string path,
            int depth = 2,
            Settings? settings = null,
            TimeSpan? responseTimeout = null)
            : this(new StockfishProcess(path), depth, settings, responseTimeout)
        {
        }

        internal Stockfish(StockfishProcess process, int depth, Settings? settings, TimeSpan? responseTimeout)
        {
            _process = process;
            _responseTimeout = responseTimeout ?? DefaultResponseTimeout;
            Depth = depth;
            Settings = settings ?? new Settings();

            try
            {
                _process.Start();
                _process.WriteLine("uci");
                _process.ReadUntil(line => line == "uciok", _responseTimeout);
                foreach ((string name, string value) in Settings.GetPropertiesAsDictionary())
                {
                    SetOption(name, value);
                }
                Query("ucinewgame");
            }
            catch
            {
                _process.Dispose();
                throw;
            }
        }

        /// <summary>Sets the position reached from the initial one after the given moves.</summary>
        /// <param name="moves">Moves in UCI notation, such as e2e4 or e7e8q</param>
        /// <exception cref="ArgumentException">
        /// A move is malformed or illegal. Recent Stockfish versions stop on an illegal move:
        /// dispose this instance and create another one.
        /// </exception>
        public void SetPosition(params string[] moves)
        {
            foreach (string move in moves)
            {
                if (!MovePattern().IsMatch(move))
                {
                    throw new ArgumentException($"'{move}' is not a move in UCI notation.", nameof(moves));
                }
            }

            ApplyPosition(moves.Length == 0 ? "startpos" : $"startpos moves {string.Join(' ', moves)}", nameof(moves));

            // Older versions ignore the first illegal move and the next ones without reporting it.
            string[] fen = GetFenPosition().Split(' ');
            int played = (int.Parse(fen[5], CultureInfo.InvariantCulture) - 1) * 2 + (fen[1] == "b" ? 1 : 0);
            if (played != moves.Length)
            {
                throw new ArgumentException($"Move {played + 1}, '{moves[played]}', is illegal.", nameof(moves));
            }
        }

        /// <summary>Sets the position from a FEN string.</summary>
        /// <exception cref="ArgumentException">The FEN string is malformed or refused by the engine</exception>
        public void SetFenPosition(string fenPosition)
        {
            // Checked here because a malformed FEN stops or crashes the engine.
            if (!IsWellFormedFen(fenPosition))
            {
                throw new ArgumentException($"'{fenPosition}' is not a valid FEN position.", nameof(fenPosition));
            }

            ApplyPosition($"fen {fenPosition}", nameof(fenPosition));
        }

        /// <summary>Gets the current position in FEN format.</summary>
        public string GetFenPosition()
        {
            const string prefix = "Fen: ";
            return Query("d").Find(line => line.StartsWith(prefix, StringComparison.Ordinal))?[prefix.Length..]
                ?? throw new StockfishException("The engine did not return the position.");
        }

        /// <summary>Gets a text drawing of the current position.</summary>
        public string GetBoardVisual()
        {
            return string.Concat(Query("d")
                .Where(line => line.StartsWith(" +", StringComparison.Ordinal) || line.StartsWith(" |", StringComparison.Ordinal))
                .Select(line => $"{line}\n"));
        }

        /// <summary>
        /// Gets the engine's move for the current position in UCI notation, null when the game is over.
        /// </summary>
        /// <exception cref="TimeoutException">The search exceeded <see cref="SearchTimeout"/></exception>
        public string? GetNextBestMove()
        {
            string move = Search(Depth)[^1].Split(' ')[1];
            return move == "(none)" ? null : move;
        }

        /// <summary>
        /// Evaluates the current position and returns up to <see cref="Settings.MultiPV"/> lines, best first.
        /// </summary>
        /// <param name="depth">Search depth, <see cref="DepthEval"/> when null</param>
        /// <exception cref="TimeoutException">The search exceeded <see cref="SearchTimeout"/></exception>
        public Evaluation GetEvaluation(int? depth = null)
        {
            SortedDictionary<int, IMove> moves = new();
            bool checkmated = false;
            foreach (string line in Search(depth ?? DepthEval))
            {
                checkmated |= line.StartsWith("info depth 0 score mate 0", StringComparison.Ordinal);

                // The last line of each rank wins, interim "lowerbound" and "upperbound" scores
                // included: skipping them would mix moves from different depths.
                Match match = EvaluationPattern().Match(line);
                if (match.Success)
                {
                    int rank = int.Parse(match.Groups["rank"].Value, CultureInfo.InvariantCulture);
                    int score = int.Parse(match.Groups["score"].Value, CultureInfo.InvariantCulture);
                    string variation = match.Groups["moves"].Value;
                    moves[rank] = match.Groups["type"].Value == "mate"
                        ? new MateMove(variation, score)
                        : new CentipawnMove(variation, score);
                }
            }

            if (moves.Count == 0)
            {
                moves[1] = checkmated ? new MateMove(null, 0) : new DrawMove();
            }
            return new Evaluation(moves.Values.ToList());
        }

        /// <summary>Stops the engine.</summary>
        public void Dispose()
        {
            _process.Dispose();
            GC.SuppressFinalize(this);
        }

        private void SetOption(string name, string value)
        {
            string? error = Query($"setoption name {name} value {value}")
                .Find(line => line.StartsWith("No such option", StringComparison.Ordinal));
            if (error is not null)
            {
                throw new StockfishException(error);
            }
        }

        private void ApplyPosition(string position, string parameterName)
        {
            Query("ucinewgame");
            try
            {
                Query($"position {position}");
            }
            catch (StockfishException e)
            {
                // The engine was alive just before: it stopped because of this position.
                throw new ArgumentException($"The engine refused the position. {e.Message}", parameterName, e);
            }
        }

        /// <summary>Sends a command and returns everything the engine answers to it.</summary>
        private List<string> Query(string command)
        {
            _process.WriteLine(command);
            _process.WriteLine("isready");
            return _process.ReadUntil(line => line == "readyok", _responseTimeout);
        }

        /// <summary>Runs a search and returns its output, "bestmove" line included.</summary>
        private List<string> Search(int depth)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(depth, 1);

            static bool IsBestMove(string line) => line.StartsWith("bestmove ", StringComparison.Ordinal);

            _process.WriteLine($"go depth {depth}");
            try
            {
                return _process.ReadUntil(IsBestMove, SearchTimeout);
            }
            catch (TimeoutException)
            {
                // Leave the engine idle so that the instance stays usable.
                _process.WriteLine("stop");
                _process.ReadUntil(IsBestMove, _responseTimeout);
                throw;
            }
        }

        private static bool IsWellFormedFen(string fen)
        {
            if (!FenPattern().IsMatch(fen))
            {
                return false;
            }

            string board = fen[..fen.IndexOf(' ')];
            return board.Count(c => c == 'K') == 1
                && board.Count(c => c == 'k') == 1
                && board.Split('/').All(rank => rank.Sum(c => char.IsAsciiDigit(c) ? c - '0' : 1) == 8);
        }

        [GeneratedRegex(@"\A[a-h][1-8][a-h][1-8][qrbn]?\z")]
        private static partial Regex MovePattern();

        // Castling accepts file letters for Chess960; the two counters are optional.
        [GeneratedRegex(@"\A([pnbrqkPNBRQK1-8]+/){7}[pnbrqkPNBRQK1-8]+ [wb] (-|[KQkqA-Ha-h]{1,4}) (-|[a-h][36])( \d{1,4} \d{1,4})?\z")]
        private static partial Regex FenPattern();

        [GeneratedRegex(@"\Ainfo depth \d+ .*?multipv (?<rank>\d+) score (?<type>cp|mate) (?<score>-?\d+) .*?pv (?<moves>.+)\z")]
        private static partial Regex EvaluationPattern();
    }
}
