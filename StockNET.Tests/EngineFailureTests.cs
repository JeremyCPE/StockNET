using StockNET.Core;
using StockNET.Exceptions;
using StockNET.Models;
using System.Diagnostics;

namespace StockNET.Tests
{
    /// <summary>
    /// Runs against StockNET.FakeEngine, which reproduces the failures on demand.
    /// </summary>
    public class EngineFailureTests
    {
        private static readonly string FakeEnginePath = Path.Combine(
            AppContext.BaseDirectory,
            OperatingSystem.IsWindows() ? "StockNET.FakeEngine.exe" : "StockNET.FakeEngine");

        private static StockfishProcess CreateProcess(string mode) => new(FakeEnginePath, mode);

        private static Stockfish CreateEngine(string mode, TimeSpan? responseTimeout = null) =>
            new(CreateProcess(mode), depth: 2, settings: null, responseTimeout);

        private static bool IsRunning(int processId)
        {
            try
            {
                using Process process = Process.GetProcessById(processId);
                return !process.HasExited;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        [Fact]
        public void Missing_executable_is_reported()
        {
            StockfishException error = Assert.Throws<StockfishException>(() => new Stockfish("no-such-engine"));

            Assert.Contains("no-such-engine", error.Message);
        }

        [Fact]
        public void Silent_engine_times_out_and_is_stopped()
        {
            StockfishProcess process = CreateProcess("silent");

            Assert.Throws<TimeoutException>(() => new Stockfish(process, 2, null, TimeSpan.FromMilliseconds(300)));

            Assert.False(IsRunning(process.Id));
        }

        [Fact]
        public void Engine_that_exits_at_startup_is_reported()
        {
            Assert.Throws<StockfishException>(() => CreateEngine("exit-at-startup"));
        }

        [Fact]
        public void Unknown_option_is_reported()
        {
            StockfishException error = Assert.Throws<StockfishException>(() => CreateEngine("unknown-option"));

            Assert.Contains("No such option", error.Message);
        }

        [Fact]
        public void Position_that_stops_the_engine_is_reported_with_its_reason()
        {
            using Stockfish engine = CreateEngine("refuse-position");

            ArgumentException error = Assert.Throws<ArgumentException>(() => engine.SetPosition("e2e4"));

            Assert.Contains("CRITICAL ERROR: Illegal move", error.Message);
        }

        [Fact]
        public void Engine_that_exits_during_a_search_is_reported()
        {
            using Stockfish engine = CreateEngine("exit-during-search");

            Assert.Throws<StockfishException>(() => engine.GetNextBestMove());
        }

        [Fact]
        public void Search_that_takes_too_long_is_stopped_and_the_engine_stays_usable()
        {
            using Stockfish engine = CreateEngine("endless-search");
            engine.SearchTimeout = TimeSpan.FromMilliseconds(200);

            Assert.Throws<TimeoutException>(() => engine.GetNextBestMove());

            engine.SkillLevel = 5;
            Assert.Equal(5, engine.SkillLevel);
        }

        [Fact]
        public void Full_stderr_does_not_block_the_engine()
        {
            using Stockfish engine = CreateEngine("flood-stderr");

            Assert.Equal("e2e4", engine.GetNextBestMove());
        }

        [Theory]
        [InlineData("normal")]
        [InlineData("ignore-quit")]
        public void Dispose_ends_the_process(string mode)
        {
            StockfishProcess process = CreateProcess(mode);
            Stockfish engine = new(process, 2, null, null);
            Assert.True(IsRunning(process.Id));

            engine.Dispose();
            engine.Dispose();

            Assert.False(IsRunning(process.Id));
            Assert.Throws<ObjectDisposedException>(() => engine.GetNextBestMove());
        }

        [Fact]
        public void Evaluation_keeps_the_final_score_of_each_line_in_engine_order()
        {
            using Stockfish engine = CreateEngine("normal");

            Evaluation evaluation = engine.GetEvaluation(2);

            Assert.Equal(2, evaluation.Moves.Count);
            Assert.Equal(40, evaluation.Score);
            Assert.Equal("e2e4 e7e5", evaluation.BestMove.TopNextMoves);
            MateMove losing = Assert.IsType<MateMove>(evaluation.Moves[1]);
            Assert.Equal(-3, losing.MateInMoves);
            Assert.True(losing.Centipawn < evaluation.Score);
        }

        [Theory]
        [InlineData("")]
        [InlineData("not a position")]
        [InlineData("rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR")]
        [InlineData("rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP w KQkq - 0 1")]
        [InlineData("rnbqkbnr/pppppppp/9/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 1")]
        [InlineData("rnbqkbnr/ppppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 1")]
        [InlineData("3kk3/8/8/8/8/8/8/3KK3 w - - 0 0")]
        [InlineData("rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 1\nquit")]
        public void Malformed_fen_is_rejected(string fen)
        {
            using Stockfish engine = CreateEngine("normal");

            Assert.Throws<ArgumentException>(() => engine.SetFenPosition(fen));
        }

        [Theory]
        [InlineData("e4")]
        [InlineData("e2e9")]
        [InlineData("e7e8k")]
        [InlineData("e2e4\nquit")]
        public void Malformed_move_is_rejected(string move)
        {
            using Stockfish engine = CreateEngine("normal");

            Assert.Throws<ArgumentException>(() => engine.SetPosition(move));
        }

        [Fact]
        public void Search_depth_must_be_positive()
        {
            using Stockfish engine = CreateEngine("normal");

            Assert.Throws<ArgumentOutOfRangeException>(() => engine.GetEvaluation(0));
        }
    }
}
