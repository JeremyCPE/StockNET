namespace StockNET.Models
{
    public interface IMove
    {
        /// <summary>Principal variation in UCI notation, null when the game is over.</summary>
        string? TopNextMoves { get; }

        /// <summary>Score in centipawns, from the side to move's point of view.</summary>
        double Centipawn { get; }
    }

    public class CentipawnMove : IMove
    {
        public string? TopNextMoves { get; }
        public double Centipawn { get; }

        public CentipawnMove(string moves, double centipawn)
        {
            TopNextMoves = moves;
            Centipawn = centipawn;
        }
    }

    public class MateMove : IMove
    {
        /// <summary>Beyond any centipawn score, so that a mate always outranks an advantage.</summary>
        public const double MateScore = 100_000;

        public string? TopNextMoves { get; }

        /// <summary>
        /// Moves before mate: positive when the side to move wins, negative when it loses,
        /// zero when it is already checkmated.
        /// </summary>
        public int MateInMoves { get; }

        public double Centipawn => MateInMoves > 0 ? MateScore - MateInMoves : -MateScore - MateInMoves;

        public MateMove(string? moves, int mateInMoves)
        {
            TopNextMoves = moves;
            MateInMoves = mateInMoves;
        }
    }

    public class DrawMove : IMove
    {
        public double Centipawn { get; } = 0;

        public DrawType DrawType { get; }
        public string? TopNextMoves { get; }
        public DrawMove(DrawType drawType = DrawType.Stalemate)
        {
            DrawType = drawType;
        }

        public DrawMove(string moves, DrawType drawType = DrawType.ThreefoldRepetition)
        {
            TopNextMoves = moves;
            DrawType = drawType;
        }
    }

    public enum DrawType
    {
        Stalemate,
        InsufficientMaterial,
        FiftyMoveRule,
        ThreefoldRepetition
    }
}
