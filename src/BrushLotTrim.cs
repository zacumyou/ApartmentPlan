using System;
using System.Collections.Generic;
using System.Linq;
using ApartmentPlan.ThirdParty;
using Path=System.Collections.Generic.List<ApartmentPlan.ThirdParty.IntPoint>;

namespace ApartmentPlan {
// A partial cell is never a flood seed. Add its dry area to the contour
// only after subtracting all actual lots, including overlapping lots.
internal static class BrushLotTrim {
 const int Cell=BrushSelection.Cell,Scale=10000;
 static Path Ring(IEnumerable<Point> ring)=>ring.Select(p=>new IntPoint((long)Math.Round(p.X*Scale),(long)Math.Round(p.Y*Scale))).ToList();
 static List<Point> Read(Path path,bool outside){
  // Integer clipping can leave nearly collinear vertices at grid crossings.
  var points=Clipper.CleanPolygon(path,3).Select(p=>new Point(p.X/(double)Scale,p.Y/(double)Scale)).ToList();
  if((Layout.SignedArea(points)>0)!=outside)points.Reverse();
  // Short remnants at a cell edge may only be cut into painted land.
  for(int i=points.Count-1;i>=0&&points.Count>3;i--){
   int n=points.Count;
   var u=points[i]-points[(i+n-1)%n];var v=points[(i+1)%n]-points[i];
   if((u.Length<1||v.Length<1)&&Layout.Cross(u,v)>=0)points.RemoveAt(i);
  }
  double min=outside?100:1;
  if(points.Count>6){
   // Chamfer convex one-cell steps before simplification. Long straight
   // boundaries and the measured faces of the cut-out lots stay fixed.
   var guide=new List<Point>(points.Count);
   for(int i=0;i<points.Count;i++){
    var p=points[i];var u=p-points[(i+points.Count-1)%points.Count];var v=points[(i+1)%points.Count]-p;
    bool step=outside&&Math.Min(u.Length,v.Length)==Cell&&u.X*u.Y==0&&v.X*v.Y==0&&Layout.Cross(u,v)>0;
    if(step){guide.Add(p-u*(2/u.Length));guide.Add(p+v*(2/v.Length));}
    else guide.Add(p);
   }
   var reduced=BrushSelection.Reduce(guide,Cell*1.42,12);
   if(Layout.Valid(reduced,min)&&(Layout.SignedArea(reduced)>0)==outside)return reduced;
  }
  return Layout.Valid(points,min)?points:null;
 }
 internal static void Recover(List<(int x,int y,BrushBuildingMask mask)> touched,Func<int,int,bool> adjacent,
                              List<Point> source,List<List<Point>> rawHoles,ref List<Point> outer,ref List<List<Point>> holes){
  var grid=new BrushSelection();
  var masks=new HashSet<BrushBuildingMask>();
  foreach(var q in touched){
   if(!adjacent(q.x,q.y))continue;
   masks.Add(q.mask);
   grid.AddMargin(q.x,q.y);
  }
  if(masks.Count==0)return;
  var clip=new Clipper(Clipper.ioStrictlySimple);
  bool Subject(List<Point> path)=>clip.AddPath(Ring(path),PolyType.ptSubject,true);
  if(!Subject(source))return;
  foreach(var h in rawHoles)if(!grid.MergeGridHole(h)&&!Subject(h))return;
  var lots=masks.SelectMany(m=>m.Lots).Distinct().ToArray();
  // A loop entirely inside one convex lot is removed by the clip anyway.
  // Keep mixed loops, including those next to roads, cuts or other lots.
  bool Margin(List<Point> path){
   foreach(var lot in lots){
    bool inside=true;
    foreach(var p in path){
     var d=p-lot.center;
     if(Math.Abs(SiteFrame.Dot(d,lot.right))>=lot.width*.5-.001||
        Math.Abs(Layout.Cross(lot.right,d))>=lot.depth*.5-.001){inside=false;break;}
    }
    if(inside)return true;
   }
   return Subject(path);
  }
  if(!grid.MarginLoops(Margin))return;
  foreach(var lot in lots){
   var f=new Point(-lot.right.Y,lot.right.X);
   // Guard against rounding into a rotated lot. Keep exact grid contacts.
   double pad=lot.right.X==0||lot.right.Y==0?0:.002;
   var box=Ring(VillaGeometry.Box(lot.center,f,lot.width+pad,lot.depth+pad));
   if(!Clipper.Orientation(box))box.Reverse();
   if(!clip.AddPath(box,PolyType.ptClip,true))return;
  }
  var result=new PolyTree();
  if(!clip.Execute(ClipType.ctDifference,result,PolyFillType.pftNonZero,PolyFillType.pftNonZero))return;
  var land=result.Childs.OrderByDescending(p=>Math.Abs(Clipper.Area(p.Contour))).FirstOrDefault();
  if(land==null||land.Childs.Count>PlanLimits.Zones)return;
  var edge=Read(land.Contour,true);
  if(edge==null||Layout.SignedArea(edge)>1000000||edge.Max(p=>p.X)-edge.Min(p=>p.X)>2048||edge.Max(p=>p.Y)-edge.Min(p=>p.Y)>2048)return;
  var exclusions=new List<List<Point>>();
  foreach(var child in land.Childs){
   var hole=Read(child.Contour,false);
   if(hole==null||!SiteFrame.ContainsPolygon(edge,hole,true))return;
   exclusions.Add(hole);
  }
  if(Layout.SignedArea(edge)+exclusions.Sum(h=>Layout.SignedArea(h))<=Layout.SignedArea(outer)+holes.Sum(h=>Layout.SignedArea(h)))return;
  outer=edge;holes=exclusions;
 }
}
}
