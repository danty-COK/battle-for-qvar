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

        // Černá voda: načtení qvar.json, základny a nábor jen na nádvoří
        var cvJson = System.IO.File.ReadAllText("Assets/Resources/Data/cerna_voda.json");
        var cv = Scenarios.BlackWater(cvJson);
        if (cv.Map.Width != 15 || cv.Map.Height != 11) return 6;
        if (cv.Map[new HexCoord(1, 5)] != Terrain.Keep || cv.Map[new HexCoord(7, 5)] != Terrain.Bridge) return 7;
        if (TerrainRules.Get(MoveType.Mounted, Terrain.Swamp).MoveCost < TerrainStats.Impassable) return 8; // jízda přes bažinu ne
        if (TerrainRules.Get(MoveType.Mounted, Terrain.Ford).MoveCost != 2) return 9;
        var cvState = PrototypeScenario.Create(1, "les", "koruna", Scenarios.BlackWater(cvJson));
        var free = cvState.FreeRecruitHexes(0);
        Console.WriteLine("Černá voda: volná nádvoří LA " + string.Join(" ", free));
        if (free.Any(h => !cvState.Map.AllowsRecruit(h))) return 10;
        Valley();
        Console.WriteLine("--- Černá voda ---");
        return Matrix(seed => Scenarios.BlackWater(cvJson));
    }

    static int Valley()
    {
        Console.WriteLine("--- Zkušební údolí ---");
        return Matrix(seed => Scenarios.Valley());
    }

    static int Matrix(Func<int, ScenarioDef> scen)
    {
        var ids = UnitDatabase.Factions.Select(f => f.Id).ToArray();
        Console.WriteLine("hráč \\ AI   " + string.Join("  ", ids.Select(i => i.PadLeft(9))));
        foreach (var a in ids)
        {
            Console.Write(a.PadRight(11));
            foreach (var b in ids)
            {
                int wins = 0, recruits = 0;
                const int games = 10;
                for (int seed = 1; seed <= games; seed++)
                {
                    var st = PrototypeScenario.Create(seed, a, b, scen(seed));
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
