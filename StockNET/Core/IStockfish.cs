using StockNET.Models;

namespace StockNET.Core
{
    public interface IStockfish : IDisposable
    {
        void SetPosition(params string[] moves);
        string GetBoardVisual();
        string GetFenPosition();
        void SetFenPosition(string fenPosition);
        string? GetNextBestMove();
        Evaluation GetEvaluation(int? depth = null);
    }
}
