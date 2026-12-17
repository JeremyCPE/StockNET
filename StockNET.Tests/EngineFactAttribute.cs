namespace StockNET.Tests
{
    /// <summary>
    /// Test that needs a real Stockfish, located by the STOCKFISH_PATH environment variable.
    /// It is reported as skipped when the variable is not set.
    /// </summary>
    public sealed class EngineFactAttribute : FactAttribute
    {
        public static string? EnginePath { get; } = Environment.GetEnvironmentVariable("STOCKFISH_PATH");

        public EngineFactAttribute()
        {
            if (string.IsNullOrEmpty(EnginePath))
            {
                Skip = "Set STOCKFISH_PATH to a Stockfish executable to run this test.";
            }
        }
    }
}
