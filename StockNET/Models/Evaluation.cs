namespace StockNET.Models
{
    /// <summary>
    /// Lines found by the engine, best first, from the side to move's point of view.
    /// </summary>
    public class Evaluation
    {
        public Evaluation(IReadOnlyList<IMove> moves)
        {
            if (moves.Count == 0)
            {
                throw new ArgumentException("An evaluation needs at least one move.", nameof(moves));
            }
            Moves = moves;
        }

        public IReadOnlyList<IMove> Moves { get; }

        public IMove BestMove => Moves[0];

        public double Score => BestMove.Centipawn;
    }
}
