using System;
using System.Linq;
using System.Collections.Generic;
using ApartmentPlan;
static class RoadFillTests {
 public static void Run(){
  var square=new List<RoadFill.Edge>{new RoadFill.Edge(new Point(-100,-100),new Point(100,-100),12),new RoadFill.Edge(new Point(100,-100),new Point(100,100),12),new RoadFill.Edge(new Point(100,100),new Point(-100,100),12),new RoadFill.Edge(new Point(-100,100),new Point(-100,-100),12)};

  void Test(string name,List<RoadFill.Edge> edges,Point seed,double radius,bool expected){var p=RoadFill.Solve(seed,edges,radius);if((p.Count>=3)!=expected)throw new Exception(name+" count="+p.Count);if(expected&&p.Any(q=>Math.Abs(q.X)>100||Math.Abs(q.Y)>100))throw new Exception("outside");Console.WriteLine("PASS "+name+" vertices="+p.Count);}
  Test("Closed",square,new Point(0,0),250,true);
  Test("Open U",square.Take(3).ToList(),new Point(0,0),250,true);
  var loose=square.Select(e=>new RoadFill.Edge(e.A+(e.B-e.A)*.08,e.B+(e.A-e.B)*.08,e.Width)).ToList();Test("Loose corners",loose,new Point(0,0),250,true);
  Test("No roads",new List<RoadFill.Edge>(),new Point(0,0),250,false);
  Test("Single road",square.Take(1).ToList(),new Point(0,0),250,false);
  Test("On road",square,new Point(100,0),250,false);
  Test("Too small radius",square,new Point(0,0),50,false);
  Test("Outside",square,new Point(170,0),250,false);
  var flanks=new List<RoadFill.Edge>{
   new RoadFill.Edge(new Point(-28,-55),new Point(28,-55),12),
   new RoadFill.Edge(new Point(-28,55),new Point(28,55),12)};
  Test("Two open sides",flanks,new Point(0,0),150,true);
  var snapshot=new RoadFill.Snapshot(square);
  var first=snapshot.Solve(new Point(0,0),250);first.Clear();
  var second=snapshot.Solve(new Point(40,0),250);
  if(second.Count!=4||Math.Abs(Layout.SignedArea(second))!=186*186)throw new Exception("Cached block changed on hover");
 }
}
