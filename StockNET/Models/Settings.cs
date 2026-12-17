namespace StockNET.Models
{
    public class Settings
    {
        public int Threads { get; set; }
        public bool Ponder { get; set; }
        public int MultiPV { get; set; }
        public int SkillLevel { get; set; }
        public int MoveOverhead { get; set; }
        public bool UCIChess960 { get; set; }

        public Settings(
            int threads = 1,
            bool ponder = false,
            int multiPV = 3,
            int skillLevel = 20,
            int moveOverhead = 30,
            bool uciChess960 = false
        )
        {
            Ponder = ponder;
            Threads = threads;
            MultiPV = multiPV;
            SkillLevel = skillLevel;
            MoveOverhead = moveOverhead;
            UCIChess960 = uciChess960;
        }

        public Dictionary<string, string> GetPropertiesAsDictionary()
        {
            return new Dictionary<string, string>
            {
                ["Threads"] = Threads.ToString(),
                ["Ponder"] = ToUci(Ponder),
                ["MultiPV"] = MultiPV.ToString(),
                ["Skill Level"] = SkillLevel.ToString(),
                ["Move Overhead"] = MoveOverhead.ToString(),
                ["UCI_Chess960"] = ToUci(UCIChess960),
            };
        }

        // UCI only accepts lower case booleans; engines ignore "True" and "False".
        private static string ToUci(bool value) => value ? "true" : "false";
    }
}
