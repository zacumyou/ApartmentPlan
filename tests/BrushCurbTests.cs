using System;
using System.Linq;
using System.Collections.Generic;
namespace ApartmentPlan {
internal static class BrushCurbTests {
 static void Require(bool ok,string detail){if(!ok)throw new Exception("Curb "+detail);}
 static void BuildingLots(){
  var masks=new Dictionary<(int,int),BrushBuildingMask>();
  for(int j=-1;j<=0;j++)for(int i=-1;i<=0;i++){
   var mask=masks[(i,j)]=new BrushBuildingMask(i,j);
   mask.Add(new Point(0,0),new Point(1,0),8,8);
  }
  bool Blocked(int x,int y)=>masks[(x>>5,y>>5)].Blocked(x,y);
  Require(Blocked(-1,-1)&&Blocked(0,0)&&!Blocked(1,0)&&!Blocked(-2,-1),"lot tile seam and contact");
  var brush=new BrushSelection();
  Require(!brush.Stamp(new Point(1,1),32,Blocked)&&brush.Count==0,"starting on lot");
  brush.Stamp(new Point(8,0),32,Blocked);brush.EndStroke();
  Require(!brush.Has(0,0),"building cannot flood");
  var street=new BrushRoadIndex{Buildings=masks[(0,0)]};
  street.Add(new RoadFill.Edge(new Point(8,-48),new Point(8,48),8));
  bool Guard(int x,int y)=>Blocked(x,y)||street.Blocked(new Point(x*4+2,y*4+2));
  var edge=new BrushSelection();edge.Stamp(new Point(-12,0),32,Guard);
  Require(edge.FinishRoads(Guard,out var outline,out _,(x,y)=>Blocked(x,y)?null:street)&&
   !Layout.Inside(new Point(2,1),outline)&&edge.Undo()&&edge.Count==0,"building next to curb and undo");
  Require(brush.Finish(Blocked,out _,out var holes)&&holes.Count==1&&Math.Abs(Layout.SignedArea(holes[0]))>=64,"small lot hole");
  var changed=new BrushSelection();changed.Stamp(new Point(8,0),32,(x,y)=>false);changed.EndStroke();
  Require(changed.Finish(Blocked,out _,out holes)&&holes.Count==1,"new building before confirmation");
  var rotated=new BrushBuildingMask(0,0);
  rotated.Add(new Point(16,16),new Point(1,1),16,8);
  Require(rotated.Blocked(6,4)&&!rotated.Blocked(6,1),"rotated corner vs bounds");
  var full=new BrushBuildingMask(-1,0);full.Add(new Point(-64,64),new Point(0,1),128,128);
  Require(full.Blocked(-32,31)&&full.Blocked(-1,0)&&!full.Blocked(0,0),"full row");
 }
 static void Repaint(){
  bool Dry(int x,int y)=>false;
  Require(BrushSelection.Editable("preview",true,false)&&!BrushSelection.Editable("preview",false,false)&&
          !BrushSelection.Editable("preview",true,true)&&!BrushSelection.Editable("road",true,false),"preview input");
  var b=new BrushSelection();var center=new Point(0,0);
  b.Stamp(center,40,Dry);b.EndStroke();int count=b.Count;
  Require(b.Finish(Dry,out _,out _)&&b.Stamp(new Point(-40,0),16,Dry),"extend after preview");
  b.EndStroke();int bigger=b.Count;
  Require(bigger>count&&b.Erase(center,4),"erase");
  b.EndStroke();
  bool ok=b.Finish(Dry,out _,out var holes);
  Require(b.Count==bigger-4&&ok&&holes.Count==1,$"keep small cut {b.Count}/{bigger} {ok} {b.Failure} {holes.Count}");
  Require(b.Stamp(center,4,Dry)&&b.Finish(Dry,out _,out holes)&&holes.Count==0,"refill");
  Require(b.Undo()&&b.Finish(Dry,out _,out holes)&&holes.Count==1&&b.Undo()&&b.Count==bigger,"undo cuts");
  for(int i=-4;i<4;i++)b.Erase(new Point(i*4,-36),10);
  b.EndStroke();
  Require(b.Count<bigger&&b.Finish(Dry,out _,out _)&&b.Undo()&&b.Count==bigger&&b.Undo()&&b.Count==count,"drag undo");
  Require(b.Erase(center,100)&&b.Count==0&&b.Undo()&&b.Count==count,"clear undo");
  var lines=new List<(Point,Point)>();var fills=new List<(Point,Point,int)>();
  for(int i=0;i<3;i++){
   b.GridPreview(lines,fills);
   Require(lines.SequenceEqual(b.Lines())&&fills.SequenceEqual(b.Strips()),"cached strips after edit");
   if(i==0){b.Erase(new Point(-4,0),8);b.EndStroke();}
   if(i==1)b.Undo();
  }
  var square=new BrushSelection();
  for(int x=0;x<10;x++)for(int y=0;y<10;y++)square.Stamp(new Point(4*x+2,4*y+2),2,Dry);
  Require(square.Preview(Dry,out _,out var bands)&&bands.Count==1&&bands[0].width==40,"merge identical fill bands");
  foreach(double angle in new[]{0,.15,.31,.72,1.24}){
   var idx=new BrushRoadIndex{Buildings=new BrushBuildingMask(0,0)};
   idx.Buildings.Add(new Point(64,64),new Point(Math.Cos(angle),Math.Sin(angle)),40,24);
   var brush=new BrushSelection();
   for(int i=0;i<4;i++)for(int j=0;j<4;j++)brush.Stamp(new Point(16+i*32,16+j*32),32,idx.BuildingAt);
   brush.EndStroke();
   Require(brush.FinishRoads(idx.BuildingAt,out _,out holes,(x,y)=>idx)&&holes.Count==1,"trim hole");
   var area=-Layout.SignedArea(holes[0]);
   Require(area>=959.9999&&area<961&&holes[0].Count==4,"lot fit "+angle+" "+area);
   brush.Erase(new Point(62,62),32);brush.EndStroke();
   Require(brush.FinishRoads(idx.BuildingAt,out _,out holes,(x,y)=>idx)&&holes.Any(h=>Layout.Inside(new Point(62,62),h)&&-Layout.SignedArea(h)>2000),"retain cut around lot");
   Require(brush.Undo()&&brush.FinishRoads(idx.BuildingAt,out _,out holes,(x,y)=>idx)&&Math.Abs(-Layout.SignedArea(holes.Single())-area)<.001,"restore after cut");
  }
 }
 public static void Run(){
  Repaint();
  BuildingLots();
  foreach(int angle in new[]{0,7,32,45,71,137}){
   double a=angle*Math.PI/180;
   Point P(double x,double y)=>new Point(x*Math.Cos(a)-y*Math.Sin(a),x*Math.Sin(a)+y*Math.Cos(a));
   var index=new BrushRoadIndex();var brush=new BrushSelection();
   var roads=new[]{new RoadFill.Edge(P(-8,-12),P(244,-12),24),new RoadFill.Edge(P(-8,-12),P(-8,220),16),
    new RoadFill.Edge(P(210,-12),P(210,220),20)};
   foreach(var r in roads)index.Add(r);
   bool Mask(int x,int y)=>index.Blocked(new Point(x*4+2,y*4+2));
   for(int y=10;y<=144;y+=12)for(int x=10;x<200;x+=12)brush.Stamp(P(x,y),32,Mask);
   brush.EndStroke();int count=brush.Count;
   Require(brush.FinishRoads(Mask,out var poly,out _,(x,y)=>index),"shape "+angle);
   Require(brush.Preview(Mask,out var lines,out _,(x,y)=>index)&&lines.Select(l=>l.a).SequenceEqual(poly),"preview");
   double[] gaps={TowerGeometry.Distance(P(0,72),poly),TowerGeometry.Distance(P(100,0),poly),TowerGeometry.Distance(P(200,72),poly)};
   Console.WriteLine("Brush "+angle+" gaps "+string.Join(", ",gaps.Select(g=>g.ToString("F2"))));
   foreach(var r in roads)for(int i=0;i<poly.Count;i++)
    Require(TowerRouting.SegmentDistance(r.A,r.B,poly[i],poly[(i+1)%poly.Count])>=r.Width/2,"road overlap");
   Require(gaps.Max()<.6,"three streets "+angle);
   brush.Stamp(P(90,167),32,Mask);
   Require(brush.Undo()&&brush.Count==count&&brush.FinishRoads(Mask,out var back,out _,(x,y)=>index)&&Math.Abs(Layout.SignedArea(poly)-Layout.SignedArea(back))<.01,"undo");
   if(angle!=0)continue;
   Require(brush.FinishRoads(Mask,out var coast,out _,(x,y)=>x>=14&&x<30&&y==0?null:index)&&
    TowerGeometry.Distance(P(96,0),coast)>=3.99,"water along road");
   var gap=new BrushSelection();
   for(int i=0;i<12;i++)gap.Stamp(P(54+i*8,41),24,Mask);
   Require(gap.FinishRoads(Mask,out var open,out _,(x,y)=>index)&&open.Min(p=>p.Y)>=16,"unpainted gap");
  }
 }
}
}
