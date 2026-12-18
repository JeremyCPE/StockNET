using StockNET.Exceptions;
using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;

namespace StockNET.Core
{
    /// <summary>
    /// Owns the engine process and its standard streams.
    /// https://github.com/official-stockfish/Stockfish/wiki/UCI-&amp;-Commands
    /// </summary>
    internal sealed class StockfishProcess : IDisposable
    {
        private const int ExitGracePeriodMs = 2000;

        private readonly Process _process;
        private readonly BlockingCollection<string> _output = new();
        private bool _disposed;

        /// <param name="path">Path to the Stockfish executable</param>
        /// <param name="arguments">Command line arguments, none for a real engine</param>
        public StockfishProcess(string path, params string[] arguments)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(path);

            _process = new Process
            {
                StartInfo = new ProcessStartInfo(path, arguments)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardError = true,
                    RedirectStandardInput = true,
                    RedirectStandardOutput = true
                }
            };
            _process.OutputDataReceived += (_, e) =>
            {
                if (e.Data is null)
                {
                    _output.CompleteAdding();
                }
                else
                {
                    _output.Add(e.Data);
                }
            };
        }

        internal int Id { get; private set; }

        public void Start()
        {
            try
            {
                _process.Start();
            }
            catch (Win32Exception e)
            {
                throw new StockfishException($"Cannot start the engine '{_process.StartInfo.FileName}'.", e);
            }

            Id = _process.Id;
            _process.BeginOutputReadLine();
            // Drained and ignored: a full stderr pipe would block the engine.
            _process.BeginErrorReadLine();
        }

        public void WriteLine(string command)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            try
            {
                _process.StandardInput.WriteLine(command);
                _process.StandardInput.Flush();
            }
            catch (IOException e)
            {
                throw Stopped([], e);
            }
        }

        /// <summary>
        /// Reads engine output up to and including the first line that matches.
        /// </summary>
        /// <exception cref="TimeoutException">The line did not arrive in time</exception>
        /// <exception cref="StockfishException">The engine stopped</exception>
        public List<string> ReadUntil(Func<string, bool> isLast, TimeSpan timeout)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            List<string> lines = new();
            Stopwatch elapsed = Stopwatch.StartNew();
            while (true)
            {
                TimeSpan left = timeout - elapsed.Elapsed;
                if (!_output.TryTake(out string? line, left > TimeSpan.Zero ? left : TimeSpan.Zero))
                {
                    throw _output.IsCompleted
                        ? Stopped(lines)
                        : new TimeoutException($"The engine did not answer within {timeout.TotalMilliseconds} ms.");
                }

                lines.Add(line);
                if (isLast(line))
                {
                    return lines;
                }
            }
        }

        /// <summary>Builds the exception with the engine's last words, which often give the reason.</summary>
        private StockfishException Stopped(List<string> lines, Exception? innerException = null)
        {
            while (_output.TryTake(out string? line, ExitGracePeriodMs))
            {
                lines.Add(line);
            }
            string lastLine = lines.FindLast(line => line.Length > 0) ?? "none";
            return new StockfishException($"The engine stopped unexpectedly. Last output: {lastLine}", innerException);
        }

        /// <summary>
        /// Asks the engine to quit and kills it if it does not.
        /// </summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            if (Id != 0)
            {
                try
                {
                    WriteLine("quit");
                }
                catch (StockfishException)
                {
                    // Already gone.
                }

                if (!_process.WaitForExit(ExitGracePeriodMs))
                {
                    _process.Kill(entireProcessTree: true);
                    _process.WaitForExit(ExitGracePeriodMs);
                }
            }

            _disposed = true;
            _process.Dispose();
        }
    }
}
