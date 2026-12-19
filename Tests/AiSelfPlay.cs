// Konzolový test jádra hry bez Unity: AI hraje samo proti sobě.
// Spuštění (Mono): mcs -out:sim.exe Tests/AiSelfPlay.cs Assets/Scripts/Core/*.cs && mono sim.exe
using System; using System.Linq; using Qvar.Core;
class Sim { static int Main(){
  int wins=0,losses=0,draws=0; 
  for(int seed=1;seed<=40;seed++){
    var st=PrototypeScenario.Create(seed);
    
    var ais=new[]{new SimpleAI(st,0),new SimpleAI(st,1)};
    int guard=0;
    while(st.Outcome==GameOutcome.InProgress){
      var a=ais[st.CurrentSide].NextAction();
      if(a==null){ st.EndTurn(); continue;}
      ais[st.CurrentSide].Execute(a);
      if(++guard>5000){Console.WriteLine("STUCK seed "+seed);return 1;}
    }
    if(st.Outcome==GameOutcome.Victory)wins++; else if(st.Turn>GameState.TurnLimit) draws++; else losses++;
    if(seed<=5) Console.WriteLine($"seed {seed}: {st.Outcome} turn {st.Turn} villages {st.Map.VillageCount(0)}/{st.Map.VillageCount(1)}");
  }
  Console.WriteLine($"P0 wins {wins} losses {losses} timeouts {draws}");
  // basic checks
  var h=new HexCoord(3,1); if(h.Neighbors().Count()!=6) return 2;
  if(new HexCoord(0,0).DistanceTo(new HexCoord(2,0))!=2) return 3;
  if(!new HexCoord(1,0).IsAdjacentTo(new HexCoord(0,0))||!new HexCoord(1,0).IsAdjacentTo(new HexCoord(0,1))) return 4; // odd col shifted down
  if(new HexCoord(1,1).IsAdjacentTo(new HexCoord(0,0))) return 5;
  if(!new HexCoord(2,0).IsAdjacentTo(new HexCoord(1,0))||new HexCoord(2,1).IsAdjacentTo(new HexCoord(1,0))==false) return 6;
  Console.WriteLine("hex OK"); return 0;
}}
