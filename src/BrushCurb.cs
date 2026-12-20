using System;
using System.Collections.Generic;
using System.Linq;

namespace ApartmentPlan {
// Keep the coarse flood for connectivity and undo. Recover only the dry part
// of actual brush hits on the road, without flooding through the road.
internal sealed class BrushCurb {
 const int Cell=BrushSelection.Cell;
 const double Gap=.25;
 readonly Dictionary<(int,int),List<RoadFill.Edge>> margins=new Dictionary<(int,int),List<RoadFill.Edge>>();
 internal readonly List<(int x,int y,BrushBuildingMask mask)> LotCells=new List<(int,int,BrushBuildingMask)>();
 readonly Func<int,int,bool> has;
 internal BrushCurb(Func<int,int,bool> has){this.has=has;}

 // Split a segment at grid crossings. Each open interval belongs to one
 // cell, so even a very short cut through a wet corner is checked.
 bool Clear(Point a,Point b){
  var d=b-a;
  double First(double x,double dx){
   if(Math.Abs(dx)<1e-9)return double.PositiveInfinity;
   double n=dx>0?Math.Floor(x/Cell)+1:Math.Ceiling(x/Cell)-1;
   return (n*Cell-x)/dx;
  }
  double tx=First(a.X,d.X),ty=First(a.Y,d.Y),t=0;
  bool Test(int x,int y,Point start,Point end){
   if(has(x,y))return true;
   if(!margins.TryGetValue((x,y),out var edges))return false;
   foreach(var e in edges)
    if(TowerRouting.SegmentDistance(start,end,e.A,e.B)<e.Width*.5+.12)return false;
   return true;
  }
  while(t<1-1e-9){
   double next=Math.Min(1,Math.Min(tx,ty));
   var mid=a+d*((t+next)*.5);
   int x=BrushSelection.Index(mid.X),y=BrushSelection.Index(mid.Y);
   var l=a+d*t;var r=a+d*next;
   if(next>t+1e-9&&!Test(x,y,l,r)&&!(Math.Abs(d.X)<1e-9&&Math.Abs(mid.X-x*Cell)<1e-8&&Test(x-1,y,l,r))&&
      !(Math.Abs(d.Y)<1e-9&&Math.Abs(mid.Y-y*Cell)<1e-8&&Test(x,y-1,l,r)))return false;
   if(tx<=next)tx+=Cell/Math.Abs(d.X);
   if(ty<=next)ty+=Cell/Math.Abs(d.Y);
   t=next;
  }
  return true;
 }
 Point Snap(Point p){
  int x=BrushSelection.Index(p.X),y=BrushSelection.Index(p.Y);
  var best=p;double gap=Cell*1.5;
  for(int i=x-1;i<=x;i++)for(int j=y-1;j<=y;j++){
   if(!margins.TryGetValue((i,j),out var list))continue;
   foreach(var e in list){
    var delta=VillaGeometry.Nearest(p,e.A,e.B)-p;
    double length=delta.Length,travel=length-e.Width*.5-Gap;
    if(travel<=0||travel>=gap)continue;
    gap=travel;best=p+delta*(travel/length);
   }
  }
  return gap<Cell*1.5&&Clear(p,best)?best:p;
 }
 internal List<Point> Fit(List<Point> source,IEnumerable<(int x,int y)> cells,Func<int,int,BrushRoadIndex> roads){
  foreach(var q in cells){
   var index=roads(q.x,q.y);
   if(index==null)continue;
   var center=new Point((q.x+.5)*Cell,(q.y+.5)*Cell);
   if(index.BuildingAt(q.x,q.y)){
    if(!index.Blocked(center))LotCells.Add((q.x,q.y,index.Buildings));
    continue;
   }
   var hits=index.Contacts(center);
   if(hits!=null)margins.Add(q,hits);
  }
  if(margins.Count==0)return null;
  var raw=new List<Point>();
  for(int i=0;i<source.Count;i++){
   var p=source[i];var d=source[(i+1)%source.Count]-p;
   int n=Math.Max(1,(int)Math.Round(d.Length/Cell));
   if(raw.Count+n>8192)return null;
   for(int j=0;j<n;j++)raw.Add(p+d*(j/(double)n));
  }
  var fit=raw.Select(Snap).ToList();
  // Do not cut a bend or a wet corner. Fall back only on this short span.
  for(int k=0;k<2;k++)for(int i=0;i<fit.Count;i++){
   int j=(i+1)%fit.Count;
   if(((fit[i]-raw[i]).Length>1e-6||(fit[j]-raw[j]).Length>1e-6)&&!Clear(fit[i],fit[j])){fit[i]=raw[i];fit[j]=raw[j];}
  }
  // Collapse redundant straight samples before doing the inward fit.
  var curb=new HashSet<Point>();
  for(int i=0;i<fit.Count;i++)if((fit[i]-raw[i]).Length>1e-6)curb.Add(fit[i]);
  if(curb.Count==0)return null;
  var simple=new List<Point>();
  foreach(var v in fit){
   while(simple.Count>=2&&(VillaGeometry.Nearest(simple[simple.Count-1],simple[simple.Count-2],v)-simple[simple.Count-1]).Length<.0001)
    simple.RemoveAt(simple.Count-1);
   simple.Add(v);
  }
  // Keep a small chord tolerance on the curb even when the rest of a
  // large brush needs stronger simplification to fit the polygon budget.
  foreach(double cost in new[]{12d,36d,128d}){
   var result=BrushSelection.Reduce(simple,Cell*1.42,cost,curb);
   for(int i=result.Count-1;i>=0&&result.Count>3;i--){
    int next=(i+1)%result.Count;
    if((result[i]-result[next]).Length>=1)continue;
    if(Clear(result[(i+result.Count-1)%result.Count],result[next]))result.RemoveAt(i);
    else if(Clear(result[i],result[(next+1)%result.Count]))result.RemoveAt(next);
   }
   if(!Layout.Valid(result)||Layout.SignedArea(result)>1000000||
      result.Max(p=>p.X)-result.Min(p=>p.X)>2048||result.Max(p=>p.Y)-result.Min(p=>p.Y)>2048)continue;
   if(result.Where((p,i)=>!Clear(p,result[(i+1)%result.Count])).Any())continue;
   return result;
  }
  return null;
 }
}
}
