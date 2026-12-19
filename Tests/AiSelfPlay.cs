// Konzolový test jádra hry bez Unity: AI hraje samo proti sobě pro všechny dvojice frakcí.
// Spuštění (Mono): mcs -out:sim.exe Tests/AiSelfPlay.cs Assets/Scripts/Core/*.cs && mono sim.exe
using System;
using System.Linq;
using Qvar.Core;

class AiSelfPlay
{
    static int Main()
    {
        // základní kontrola hexové geometrie (odd-q: liché sloupce posunuté dolů)
        if (new HexCoord(3, 1).Neighbors().Count() != 6) return 2;
        if (new HexCoord(0, 0).DistanceTo(new HexCoord(2, 0)) != 2) return 3;
        if (!new HexCoord(1, 0).IsAdjacentTo(new HexCoord(0, 0)) || !new HexCoord(1, 0).IsAdjacentTo(new HexCoord(0, 1))) return 4;
        if (new HexCoord(1, 1).IsAdjacentTo(new HexCoord(0, 0))) return 5;

        var ids = UnitDatabase.Factions.Select(f => f.Id).ToArray();
        Console.WriteLine("hráč \\ AI   " + string.Join("  ", ids.Select(i => i.PadLeft(9))));
        foreach (var a in ids)
        {
            Console.Write(a.PadRight(11));
            foreach (var b in ids)
            {
                int wins = 0, recruits = 0;
                const int games = 20;
                for (int seed = 1; seed <= games; seed++)
                {
                    var st = PrototypeScenario.Create(seed, a, b);
                    var ais = new[] { new SimpleAI(st, 0), new SimpleAI(st, 1) };
                    int guard = 0;
                    while (st.Outcome == GameOutcome.InProgress)
                    {
                        var act = ais[st.CurrentSide].NextAction();
                        if (act == null) { st.EndTurn(); continue; }
                        if (act.Recruited != null) recruits++;
                        ais[st.CurrentSide].Execute(act);
                        if (++guard > 20000) { Console.WriteLine($"\nZASEKNUTO {a} vs {b} seed {seed}"); return 1; }
                    }
                    if (st.Outcome == GameOutcome.Victory) wins++;
                }
                Console.Write($"  {wins,2}/{games} r{recruits / games,2}");
            }
            Console.WriteLine();
        }
        Console.WriteLine("(počet výher strany vlevo nahoře / her, r = průměr najatých jednotek na hru)");
        return 0;
    }
}
