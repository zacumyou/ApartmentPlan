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
 static void RecoveryTests(){
  bool Dry(int x,int y)=>false;
  var block=new BrushSelection();
  for(int y=0;y<22;y++)for(int x=0;x<28;x++)block.Stamp(P(x*4+2,y*4+2),2,Dry);
  block.EndStroke();
  int count=block.Count;
  // A changed shoreline, an island touching it at a single corner and two
  // diagonal wet cells must not be swallowed, even on a second attempt.
  bool Wet(int x,int y)=>y==0&&x<4||x==4&&y==1||x==13&&y==12||x==14&&y==13;
  Require(block.Finish(Wet,out var p,out var hs)&&Layout.Valid(p),"diagonal shore");
  for(int y=0;y<22;y++)for(int x=0;x<28;x++){
   var c=P(x*4+2,y*4+2);
   Require((Layout.Inside(c,p)&&!hs.Any(h=>Layout.Inside(c,h)))!=Wet(x,y),"lost cell or water intrusion");
  }
  Require(block.Preview(Wet,out _,out var rows)&&!rows.Any(r=>r.a.X<54&&r.b.X>54&&Math.Abs(r.a.Y-50)<1),"preview over water");
  Require(!block.Finish((x,y)=>x==14,out _,out _),"silent island loss");
  Require(block.Count==count&&block.Finish(Dry,out var original,out var restored)&&restored.Count==0&&Layout.SignedArea(original)==count*16,"non-destructive retry");
  Require(block.Undo()&&block.Count==0,"undo after recheck");
  block.Stamp(P(2,2),2,Dry);
  Require(!block.Finish(Dry,out _,out _)&&block.Count==1,"tiny selection");
  var neck=new BrushSelection();
  for(int x=0;x<35;x++){
   bool thin=x>=12&&x<23;
   for(int y=0;y<(thin?1:12);y++)neck.Stamp(P(x*4+2,y*4+2),2,Dry);
  }
  Require(neck.Finish(Dry,out var connected,out _)&&Layout.Inside(P(70,2),connected),"narrow neck");
  foreach(int deg in new[]{0,14,31,43,66,113}){
   double a=deg*Math.PI/180;
   var s=new BrushSelection();
   for(int j=0;j<21;j++)for(int i=0;i<=36;i++){
    double x=(j%2==0?i:36-i)*14-252,y=j*14-140;
    s.Stamp(P(x*Math.Cos(a)-y*Math.Sin(a),x*Math.Sin(a)+y*Math.Cos(a)),32,Dry);
   }
   Require(s.Finish(Dry,out var outline,out var holes)&&holes.Count==0&&Layout.Valid(outline),"rotated contour "+deg);
   Require(s.Preview(Dry,out var border,out var strips)&&border.Select(e=>e.a).SequenceEqual(outline),"release and finish must agree "+deg);
   Require(Math.Abs(strips.Sum(b=>(b.b-b.a).Length*b.width)-Layout.SignedArea(outline))<s.Count*.16,"scan fill "+deg);
   if(deg==31)Require(outline.Count<=50,"jagged diagonal");
   Require(Layout.SignedArea(outline)>=s.Count*16*.95&&Layout.SignedArea(outline)<=s.Count*16,"rotated area "+deg);
   for(int i=0;i<outline.Count;i++){
    var start=outline[i];var d=outline[(i+1)%outline.Count]-start;
    var inward=P(-d.Y,d.X)*(.001/d.Length);
    for(int k=0;k<d.Length*4;k++){
     var test=start+d*((k+.5)/Math.Ceiling(d.Length*4))+inward;
     Require(s.Has(BrushSelection.Index(test.X),BrushSelection.Index(test.Y)),"outside painted cells "+deg);
    }
   }
  }
 }
 static void FrontageTests(){
  var delay=new BrushDelay();delay.Release(1);
  Require(!delay.Take(1.799,false)&&!delay.Take(1.8,true),"early or held brush");
  delay.Release(2);Require(!delay.Take(2.79,false)&&delay.Take(2.8,false)&&!delay.Take(3,false),"one run per pause");
  delay.Release(4);delay.Cancel();Require(!delay.Take(6,false),"manual mode");
  foreach(double width in new[]{8d,18d,32d,48d})foreach(bool curved in new[]{false,true}){
   double curb=-width/2;
   var bez=new PlanBezier{A=P(-70,curb),B=P(10,curb-(curved?6:0)),C=P(110,curb),D=P(196,curb)};
   var route=new PlanRoute{Width=width,Points=VillaGeometry.Sample(bez)};
   var brush=new BrushSelection();var index=new BrushRoadIndex();
   for(int i=1;i<route.Points.Count;i++)index.Add(new RoadFill.Edge(route.Points[i-1],route.Points[i],width));
   bool Blocked(int x,int y)=>index.Blocked(P(4*x+2,4*y+2));
   for(int y=12;y<=112;y+=10)for(int x=14;x<=115;x+=10)brush.Stamp(P(x,y),32,Blocked);
   brush.EndStroke();
   int before=brush.Count;
   Require(brush.Finish(Blocked,out var outer,out _),"missing shape");
   var streets=new List<PlanRoute>{route};
   var gates=BrushFrontage.Find(brush,outer,streets,4);
   Require(gates.Count>0&&gates.All(g=>route.Points.Contains(g.Road)&&TowerGeometry.Distance(g.Boundary,outer)<.001),"contact "+width+" "+curved);
   Require(brush.Stamp(P(129,97),32,Blocked)&&brush.Count>before&&brush.Undo()&&brush.Count==before,"paint after calculation");
   route.Points=route.Points.Select(q=>q+P(0,-10)).ToList();
   Require(BrushFrontage.Find(brush,outer,streets,4).Count==0,"unpainted gap");
  }
 }
 internal static void Run(string folder){
  var even=new BrushSelection();
  var odd=new BrushSelection();
  bool OpenCell(int x,int y)=>false;
  even.Stamp(P(0,0),38,OpenCell);
  odd.Stamp(P(0,0),38.5,OpenCell);
  Require(!even.Has(9,0)&&odd.Has(9,0),"77 m diameter must include the cell at (38,2)");
  HoleTests();RecoveryTests();FrontageTests();Directory.CreateDirectory(folder);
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
    if(indexed)cache.Clear();
    Require(s.Finish(Blocked,out var outer,out var holes),"outline "+name);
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
