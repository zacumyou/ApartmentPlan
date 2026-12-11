using System;
using System.Collections.Generic;
using System.Linq;

namespace ApartmentPlan {
internal static class TowerJunctions {
 // For a cubic the control hull encloses the whole road centreline.
 static bool Apart(PlanBezier a,PlanBezier b){
  bool Gap(double a0,double a1,double a2,double a3,double b0,double b1,double b2,double b3)=>
   Math.Max(Math.Max(a0,a1),Math.Max(a2,a3))+.00001<Math.Min(Math.Min(b0,b1),Math.Min(b2,b3))||
   Math.Max(Math.Max(b0,b1),Math.Max(b2,b3))+.00001<Math.Min(Math.Min(a0,a1),Math.Min(a2,a3));
  return Gap(a.A.X,a.B.X,a.C.X,a.D.X,b.A.X,b.B.X,b.C.X,b.D.X)||
         Gap(a.A.Y,a.B.Y,a.C.Y,a.D.Y,b.A.Y,b.B.Y,b.C.Y,b.D.Y);
 }
 static double Flatness(PlanBezier c)=>Math.Max((VillaGeometry.Nearest(c.B,c.A,c.D)-c.B).Length,(VillaGeometry.Nearest(c.C,c.A,c.D)-c.C).Length);
 // Subdivision locates crossings; Newton refinement returns parameters of the
 // original cubics. Only a transverse centreline intersection can create a cut.
 internal static void Crossings(PlanBezier a,PlanBezier b,Action<double,double> hit){
  void Visit(PlanBezier x,double x0,double x1,PlanBezier y,double y0,double y1,int depth){
   if(Apart(x,y))return;
   double fx=Flatness(x),fy=Flatness(y);
   if(Math.Max(fx,fy)>.01&&depth<22){
    if(fx>=fy){double m=(x0+x1)*.5;Visit(x.Slice(0,.5),x0,m,y,y0,y1,depth+1);Visit(x.Slice(.5,1),m,x1,y,y0,y1,depth+1);}
    else{double m=(y0+y1)*.5;Visit(x,x0,x1,y.Slice(0,.5),y0,m,depth+1);Visit(x,x0,x1,y.Slice(.5,1),m,y1,depth+1);}
    return;
   }
   var u=x.D-x.A;var v=y.D-y.A;double det=Layout.Cross(u,v);
   if(Math.Abs(det)<1e-10)return;
   double s=x0+(x1-x0)*Layout.Cross(y.A-x.A,v)/det,t=y0+(y1-y0)*Layout.Cross(y.A-x.A,u)/det;
   for(int i=0;i<6;i++){
    if(s<x0-.001||s>x1+.001||t<y0-.001||t>y1+.001)return;
    var delta=b.At(t)-a.At(s);u=a.Tangent(s);v=b.Tangent(t);det=Layout.Cross(u,v);
    if(Math.Abs(det)<.00001*u.Length*v.Length+1e-10)return;
    if(delta.Length<.000001){
     if(s>=-1e-8&&s<=1+1e-8&&t>=-1e-8&&t<=1+1e-8)hit(Math.Max(0,Math.Min(1,s)),Math.Max(0,Math.Min(1,t)));
     return;
    }
    s+=Layout.Cross(delta,v)/det;t+=Layout.Cross(delta,u)/det;
   }
  }
  Visit(a,0,1,b,0,1,0);
 }
 internal static Dictionary<ConstructionCourse,List<double>> CurveCuts(List<ConstructionCourse> source){
  var roads=source.Where(r=>r.Use!="pedestrian").ToList();
  var cuts=new Dictionary<ConstructionCourse,List<double>>();
  void Cut(ConstructionCourse r,double t){
   if(t<=0||t>=1)return;
   if(!cuts.TryGetValue(r,out var list))cuts[r]=list=new List<double>();
   list.Add(t);
  }
  for(int i=0;i<roads.Count;i++)for(int j=0;j<i;j++){
   var a=roads[i];var b=roads[j];if(!a.Curved&&!b.Curved)continue;
   Crossings(a.Curve,b.Curve,(s,t)=>{Cut(a,s);Cut(b,t);});
  }
  return cuts;
 }

 // Work on the already split graph: an endpoint at a real junction is never free.
 // Extend on the branch bearing only while its tip is already on the host pavement.
 internal static void AttachFreeEnds(List<ConstructionCourse> graph){
  var roads=graph.Where(r=>r.Use!="pedestrian").ToList();
  var degree=roads.SelectMany(r=>new[]{r.Curve.A,r.Curve.D}).GroupBy(q=>q).ToDictionary(g=>g.Key,g=>g.Count());
  var cuts=new Dictionary<ConstructionCourse,List<(double t,Point point)>>();
  var moves=new Dictionary<(ConstructionCourse road,bool start),Point>();
  foreach(var arm in roads.Where(r=>r.Use=="aisle"&&!r.Curved)){
   foreach(bool start in new[]{true,false}){
    var end=start?arm.Curve.A:arm.Curve.D;
    if(degree[end]!=1)continue;
    var delta=end-(start?arm.Curve.D:arm.Curve.A);double reach=Math.Min(4,arm.Width*.5);
    if(delta.Length<reach||reach<=0)continue;
    var direction=delta*(1/delta.Length);
    var ray=TowerGeometry.Line(end,end+direction*reach);
    var hits=new List<(ConstructionCourse host,double t,Point point)>();
    foreach(var host in roads){
     if(host==arm||!host.Curve.NearBounds(end,reach))continue;
     Crossings(ray,host.Curve,(s,t)=>{
      var q=host.Curve.At(t);var tangent=VillaGeometry.Unit(host.Curve.Tangent(t));
      if(s*reach<=.001||s*reach>host.Width*.5+.00001||Math.Abs(Layout.Cross(direction,tangent))<.7)return;
      if(!hits.Any(h=>h.host==host&&(q-h.point).Length<.001))hits.Add((host,t,q));
     });
    }
    if(hits.Count==0)continue;
    var hit=hits[0];
    if(hits.Any(h=>(h.point-hit.point).Length>=.001))continue;
    // Two pieces of a bend can both report the same existing node.
    var hostCurve=hit.host.Curve;
    var node=(hit.point-hostCurve.A).Length<.001?hostCurve.A:hostCurve.D;
    if((hit.point-node).Length<.001){
     if(degree[node]>=2)moves[(arm,start)]=node;
     continue;
    }
    if(hits.Count!=1)continue;
    if(!cuts.TryGetValue(hit.host,out var list))cuts[hit.host]=list=new List<(double,Point)>();
    var existing=list.FindIndex(q=>(q.point-hit.point).Length<.001);
    if(existing<0)list.Add((hit.t,hit.point));
    moves[(arm,start)]=existing<0?hit.point:list[existing].point;
   }
  }
  if(moves.Count==0)return;
  var rebuilt=new List<ConstructionCourse>(graph.Count+cuts.Count);
  foreach(var road in graph){
   if(!cuts.TryGetValue(road,out var split)&&!moves.ContainsKey((road,true))&&!moves.ContainsKey((road,false))){rebuilt.Add(road);continue;}
   var nodes=new List<(double t,Point point)>{(0,moves.TryGetValue((road,true),out var a)?a:road.Curve.A)};
   if(split!=null)nodes.AddRange(split.OrderBy(q=>q.t));
   nodes.Add((1,moves.TryGetValue((road,false),out var d)?d:road.Curve.D));
   for(int i=1;i<nodes.Count;i++){
    var from=nodes[i-1];var to=nodes[i];var piece=road.Curved?road.Curve.Slice(from.t,to.t):TowerGeometry.Line(from.point,to.point);
    piece.A=from.point;piece.D=to.point;
    rebuilt.Add(new ConstructionCourse{Use=road.Use,Width=road.Width,Curved=road.Curved,Curve=piece});
   }
  }
  graph.Clear();graph.AddRange(rebuilt);
 }
}
}
