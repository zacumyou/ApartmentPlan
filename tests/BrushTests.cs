using System;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Newtonsoft.Json;
namespace ApartmentPlan {
internal static class BrushTests {
 static void Require(bool ok,string message){if(!ok)throw new Exception(message);}
 static Point P(double x,double y)=>new Point(x,y);
 static void HoleTests(){
  foreach(string mode in new[]{"dry","pond","wide"}){
   var s=new BrushSelection();
   bool Wet(int x,int y)=>mode=="pond"&&x==5&&y==5;
   bool Gap(int x,int y)=>mode=="wide"?x>=4&&x<=7&&y>=4&&y<=7:x==5&&y==5;
   for(int y=0;y<13;y++)for(int x=0;x<13;x++)if(!Gap(x,y))s.Stamp(P(x*4+2,y*4+2),2,Wet);
   Require(s.Outline(Wet,out var outer,out var holes),"hole contour "+mode);
   Require(holes.Count==(mode=="dry"?0:1),"hole classification "+mode);
   if(holes.Count>0)Require(Layout.Inside(P(22,22),holes[0]),"missing exclusion");
   s.EndStroke();s.Stamp(P(54,46),2,Wet);Require(s.Has(13,11),"second stroke");
   s.Undo();Require(!s.Has(13,11)&&s.Has(12,11),"undo stroke");
   Require(s.Outline(Wet,out _,out var restored)&&restored.Count==holes.Count,"undo outline");
  }
 }
 internal static void Run(string folder){
  var even=new BrushSelection();
  var odd=new BrushSelection();
  bool OpenCell(int x,int y)=>false;
  even.Stamp(P(0,0),38,OpenCell);
  odd.Stamp(P(0,0),38.5,OpenCell);
  Require(!even.Has(9,0)&&odd.Has(9,0),"77 m diameter must include the cell at (38,2)");
  HoleTests();Directory.CreateDirectory(folder);
  foreach(string name in new[]{"open","grid","junctions","coast","pond"}){
   var edges=new List<RoadFill.Edge>();
   void Road(Point a,Point b,double width){
    int pieces=(int)Math.Ceiling((b-a).Length/6);
    for(int i=0;i<pieces;i++)edges.Add(new RoadFill.Edge(a+(b-a)*(i/(double)pieces),a+(b-a)*((i+1d)/pieces),width));
   }
   if(name=="grid"||name=="junctions"){
    for(int x=0;x<=440;x+=88)Road(P(x,0),P(x+(name=="grid"?0:38),310),8);
    for(int y=0;y<=310;y+=96)Road(P(0,y),P(440,y+(name=="grid"?0:47)),12);
    if(name=="junctions")for(int j=0;j<30;j++){int x=(j*89)%420,y=(j*61)%270;Road(P(x,y),P(x+24,y+19),5);}
   }
   bool Wet(double x,double y)=>name=="coast"&&y>170+44*Math.Sin(x*.028)||name=="pond"&&Math.Pow((x-210)/48,2)+Math.Pow((y-145)/37,2)<1;
   var strokes=new List<Point>();
   for(int y=18,j=0;y<=300;y+=12,j++)for(int i=0;i<51;i++)strokes.Add(P(j%2==0?20+8*i:420-8*i,y));
   var refreshTimes=new List<double>();var commitTimes=new List<double>();var baseline=new List<double>();var fast=new List<double>();string reference=null;
   for(int trial=-1;trial<5;trial++)foreach(bool indexed in trial%2==0?new[]{true,false}:new[]{false,true}){
    var watch=Stopwatch.StartNew();var s=new BrushSelection();var index=new BrushRoadIndex();
    if(indexed)foreach(var edge in edges)index.Add(edge);
    var cache=new Dictionary<(int,int),bool>();int classified=0;
    bool Blocked(int x,int y){
     if(indexed&&cache.TryGetValue((x,y),out bool value))return value;
     classified++;var center=P(x*4+2,y*4+2);
     bool blocked=indexed?index.Blocked(center):edges.Any(edge=>BrushRoadIndex.Covers(edge,center));
     blocked|=Wet(center.X,center.Y)||Wet(x*4,y*4)||Wet(x*4+4,y*4)||Wet(x*4,y*4+4)||Wet(x*4+4,y*4+4);
     if(indexed)cache[(x,y)]=blocked;return blocked;
    }
    long refreshTicks=0;
    foreach(var at in strokes)if(s.Stamp(at,32,Blocked)&&indexed){
     long start=Stopwatch.GetTimestamp();var lines=s.Lines().ToList();var strips=s.Strips().ToList();refreshTicks+=Stopwatch.GetTimestamp()-start;
    }
    long commitStart=Stopwatch.GetTimestamp();
    if(indexed){cache.Clear();Require(s.StillDry(Blocked),"final obstacle validation");}

    Require(s.Outline(Blocked,out var outer,out var holes),"outline "+name);
    watch.Stop();double refresh=1000d*refreshTicks/Stopwatch.Frequency;
    double commit=1000d*(Stopwatch.GetTimestamp()-commitStart)/Stopwatch.Frequency;
    if(indexed&&trial>=0){refreshTimes.Add(refresh);commitTimes.Add(commit);}
    var cells=new List<int[]>();for(int y=-10;y<=90;y++)for(int x=-10;x<=120;x++)if(s.Has(x,y))cells.Add(new[]{x,y});
    if(indexed&&trial==4){
     Require(cells.Count==s.Count,"count mismatch");
     if(name=="grid")Require(!s.Has(30,10)&&s.Has(10,10),"jumped a closed road");
     if(name=="pond")Require(holes.Count==1&&holes.Any(h=>Layout.Inside(P(210,145),h)),"pond was selected");
     if(name=="coast")Require(!s.Has(52,64),"selected open water");
     foreach(var cell in cells)Require(!Blocked(cell[0],cell[1]),"selected obstacle");
     double area=s.Strips().Sum(segment=>(segment.b-segment.a).Length*segment.width);
     Require(Math.Abs(area-s.Count*16)<.001,"overlay coverage");
    }
    var signature=string.Join("|",cells.Select(c=>c[0]+","+c[1]))+"/"+JsonConvert.SerializeObject(new[]{outer}.Concat(holes));
    if(reference==null)reference=signature;else Require(signature==reference,"index changed selected cells or contour");
    if(trial>=0)(indexed?fast:baseline).Add(watch.Elapsed.TotalMilliseconds-refresh-commit);
    if(trial==4&&indexed){
     double[][] Ring(List<Point> points)=>points.Select(p=>new[]{p.X,p.Y}).ToArray();
     var bands=s.Strips().ToArray();
     var output=new{name,rows=bands.Sum(b=>b.width/BrushSelection.Cell),bands=bands.Length,outer=Ring(outer),holes=holes.Select(Ring),roads=edges.Select(e=>new[]{e.A.X,e.A.Y,e.B.X,e.B.Y,e.Width}),cells,classified};
     File.WriteAllText(Path.Combine(folder,name+".json"),JsonConvert.SerializeObject(output));
    }
   }
   baseline.Sort();fast.Sort();refreshTimes.Sort();commitTimes.Sort();Console.WriteLine($"{name}: {baseline[2]:F2} -> {fast[2]:F2} ms, {strokes.Count} dabs, overlay={refreshTimes[2]:F2} ms, commit={commitTimes[2]:F2} ms, identical cells and loops");
  }
 }
}
}
