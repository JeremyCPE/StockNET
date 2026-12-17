// Minimal UCI engine used by the tests to reproduce failures a real engine rarely shows.
string mode = args.Length > 0 ? args[0] : "";

if (mode == "flood-stderr")
{
    for (int i = 0; i < 5000; i++)
    {
        Console.Error.WriteLine(new string('x', 100));
    }
}

while (Console.ReadLine() is { } command)
{
    switch (command.Split(' ')[0])
    {
        case "uci" when mode == "silent":
            break;
        case "uci" when mode == "exit-at-startup":
            return 1;
        case "uci":
            Console.WriteLine("uciok");
            break;
        case "isready":
            Console.WriteLine("readyok");
            break;
        case "setoption" when mode == "unknown-option":
            Console.WriteLine("No such option: Threads");
            break;
        case "position" when mode == "refuse-position":
            Console.WriteLine("info string CRITICAL ERROR: Illegal move\n");
            return 1;
        case "go" when mode == "exit-during-search":
            return 1;
        case "go" when mode == "endless-search":
            break;
        case "go":
            Console.WriteLine("info depth 1 seldepth 1 multipv 1 score cp 900 nodes 20 nps 1 time 1 pv a2a3");
            Console.WriteLine("info depth 2 seldepth 2 multipv 1 score cp 70 lowerbound nodes 20 nps 1 time 1 pv d2d4");
            Console.WriteLine("info depth 2 seldepth 2 multipv 1 score cp 40 nodes 20 nps 1 time 1 pv e2e4 e7e5");
            Console.WriteLine("info depth 2 seldepth 2 multipv 2 score mate -3 nodes 20 nps 1 time 1 pv f2f3 e7e5");
            Console.WriteLine("bestmove e2e4 ponder e7e5");
            break;
        case "stop":
            Console.WriteLine("bestmove e2e4");
            break;
        case "quit" when mode != "ignore-quit":
            return 0;
    }
}

// A stuck engine also ignores the end of its input.
if (mode == "ignore-quit")
{
    Thread.Sleep(Timeout.Infinite);
}
return 0;
