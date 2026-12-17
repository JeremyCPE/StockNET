namespace StockNET.Exceptions
{
    /// <summary>
    /// The engine could not be started, stopped unexpectedly or refused a command.
    /// </summary>
    public class StockfishException : Exception
    {
        public StockfishException(string message, Exception? innerException = null)
            : base(message, innerException) { }
    }
}
