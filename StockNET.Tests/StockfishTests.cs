using StockNET.Core;
using StockNET.Models;

namespace StockNET.Tests
{
    /// <summary>
    /// Runs against a real engine. Assertions only use forced results, which do not depend
    /// on the Stockfish version.
    /// </summary>
    public class StockfishTests
    {
        private const string InitialFen = "rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 1";
        private const string StalemateFen = "7k/5Q2/6K1/8/8/8/8/8 b - - 0 1";
        private const string MateInOneFen = "6k1/5ppp/8/8/8/8/8/K3R3 w - - 0 1";
        private const string MateInThreeFen = "6k1/p4p1p/6p1/5r2/3b4/6PP/4qP2/5RK1 b - - 14 36";

        private static Stockfish CreateEngine(Settings? settings = null) =>
            new(EngineFactAttribute.EnginePath!, settings: settings);

        [EngineFact]
        public void Starts_on_the_initial_position()
        {
            using Stockfish engine = CreateEngine();

            Assert.Equal(InitialFen, engine.GetFenPosition());
        }

        [EngineFact]
        public void Plays_the_given_moves()
        {
            using Stockfish engine = CreateEngine();

            engine.SetPosition("e2e4", "e7e6");

            Assert.Equal("rnbqkbnr/pppp1ppp/4p3/8/4P3/8/PPPP1PPP/RNBQKBNR w KQkq - 0 2", engine.GetFenPosition());
        }

        [EngineFact]
        public void Goes_back_to_the_initial_position_without_moves()
        {
            using Stockfish engine = CreateEngine();
            engine.SetPosition("e2e4");

            engine.SetPosition();

            Assert.Equal(InitialFen, engine.GetFenPosition());
        }

        [EngineFact]
        public void Reports_the_illegal_move()
        {
            using Stockfish engine = CreateEngine();

            ArgumentException error = Assert.Throws<ArgumentException>(() => engine.SetPosition("e2e4", "e7e4", "d2d4"));

            Assert.Contains("e7e4", error.Message);
        }

        [EngineFact]
        public void Round_trips_a_fen_position()
        {
            const string fen = "7r/1pr1kppb/2n1p2p/2NpP2P/5PP1/1P6/P6K/R1R2B2 w - - 1 27";
            using Stockfish engine = CreateEngine();

            engine.SetFenPosition(fen);

            Assert.Equal(fen, engine.GetFenPosition());
        }

        [EngineFact]
        public void Draws_the_board()
        {
            using Stockfish engine = CreateEngine();

            engine.SetPosition("e2e4", "e7e6", "d2d4", "d7d5");

            string[] rows = engine.GetBoardVisual().TrimEnd('\n').Split('\n');
            Assert.Equal(17, rows.Length);
            Assert.Equal(" | r | n | b | q | k | b | n | r | 8", rows[1]);
            Assert.Equal(" |   |   |   | p |   |   |   |   | 5", rows[7]);
            Assert.Equal(" |   |   |   | P | P |   |   |   | 4", rows[9]);
        }

        [EngineFact]
        public void Finds_a_mate_in_one()
        {
            using Stockfish engine = CreateEngine();

            engine.SetFenPosition(MateInOneFen);

            Assert.Equal("e1e8", engine.GetNextBestMove());
        }

        [EngineFact]
        public void Has_no_best_move_when_the_game_is_over()
        {
            using Stockfish engine = CreateEngine();

            engine.SetPosition("f2f3", "e7e5", "g2g4", "d8h4");

            Assert.Null(engine.GetNextBestMove());
        }

        [EngineFact]
        public void Evaluates_the_requested_number_of_lines()
        {
            using Stockfish engine = CreateEngine(new Settings(multiPV: 4));

            Evaluation evaluation = engine.GetEvaluation(10);

            Assert.Equal(4, evaluation.Moves.Count);
            Assert.All(evaluation.Moves, move => Assert.IsType<CentipawnMove>(move));
            Assert.Equal(4, evaluation.Moves.Select(move => move.TopNextMoves!.Split(' ')[0]).Distinct().Count());
        }

        [EngineFact]
        public void Returns_distinct_moves_best_first()
        {
            using Stockfish engine = CreateEngine();
            engine.SetFenPosition(MateInOneFen);

            Evaluation evaluation = engine.GetEvaluation(15);

            double[] scores = evaluation.Moves.Select(move => move.Centipawn).ToArray();
            Assert.Equal(scores.OrderDescending(), scores);
            Assert.Equal(3, evaluation.Moves.Select(move => move.TopNextMoves!.Split(' ')[0]).Distinct().Count());
        }

        [EngineFact]
        public void Evaluates_a_forced_mate()
        {
            using Stockfish engine = CreateEngine();
            engine.SetFenPosition(MateInThreeFen);

            Evaluation evaluation = engine.GetEvaluation(15);

            MateMove best = Assert.IsType<MateMove>(evaluation.BestMove);
            Assert.Equal(3, best.MateInMoves);
            Assert.StartsWith("f5f2", best.TopNextMoves);
        }

        [EngineFact]
        public void Tells_checkmate_from_stalemate()
        {
            using Stockfish engine = CreateEngine();

            engine.SetPosition("f2f3", "e7e5", "g2g4", "d8h4");
            MateMove mate = Assert.IsType<MateMove>(engine.GetEvaluation(5).BestMove);

            engine.SetFenPosition(StalemateFen);
            DrawMove draw = Assert.IsType<DrawMove>(engine.GetEvaluation(5).BestMove);

            Assert.Equal(0, mate.MateInMoves);
            Assert.True(mate.Centipawn < 0);
            Assert.Equal(DrawType.Stalemate, draw.DrawType);
            Assert.Equal(0, draw.Centipawn);
        }

        [EngineFact]
        public void Applies_boolean_options()
        {
            using Stockfish engine = CreateEngine(new Settings(uciChess960: true));

            engine.SetPosition("e2e4");

            // The engine writes castling rights with file letters only in Chess960 mode.
            Assert.Contains(" b HAha ", engine.GetFenPosition());
        }

        [EngineFact]
        public void Changes_the_skill_level()
        {
            using Stockfish engine = CreateEngine();

            engine.SkillLevel = 3;

            Assert.Equal(3, engine.SkillLevel);
            Assert.Equal(3, engine.Settings.SkillLevel);
        }
    }
}
