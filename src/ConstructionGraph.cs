using System;
using System.Collections.Generic;
using System.Linq;
namespace ApartmentPlan {
// World-space graph. Split crossings/collinear overlaps before native generation,
// so T-junctions use exactly equal endpoint positions rather than visual contact.
public sealed class ConstructionEdge {public Point A,B;public string Use;public double Width;}
public static class ConstructionGraph {
 // Buckets preserve insertion order for endpoint ties. Multi-cell queries only
 // collect earlier indices; split parameters are sorted before edges are emitted.
 internal sealed class EdgeGrid {
  readonly Dictionary<(int,int),List<int>> cells=new Dictionary<(int,int),List<int>>();
  List<int> wide;
  static int Cell(double x){
   double k=Math.Floor(x/32);
   return k>=int.MaxValue?int.MaxValue-1:k<=int.MinValue?int.MinValue:(int)k;
  }
  static bool Range(ConstructionEdge edge,double pad,out int x0,out int x1,out int y0,out int y1){
   x0=Cell(Math.Min(edge.A.X,edge.B.X)-pad);x1=Cell(Math.Max(edge.A.X,edge.B.X)+pad);
   y0=Cell(Math.Min(edge.A.Y,edge.B.Y)-pad);y1=Cell(Math.Max(edge.A.Y,edge.B.Y)+pad);
   long w=(long)x1-x0+1,h=(long)y1-y0+1;
   return w>0&&h>0&&w<=8192&&h<=8192&&w*h<=8192;
  }
  public void Add(int index,ConstructionEdge edge,double pad){
   if(!Range(edge,pad,out int x0,out int x1,out int y0,out int y1)){
    if(wide==null)wide=new List<int>();
    wide.Add(index);return;
   }
   for(int x=x0;x<=x1;x++)for(int y=y0;y<=y1;y++){
    if(!cells.TryGetValue((x,y),out var entries))cells[(x,y)]=entries=new List<int>();
    entries.Add(index);
   }
  }
  public void Reset(){foreach(var bucket in cells.Values)bucket.Clear();wide?.Clear();}
  public List<int> At(Point p){
   cells.TryGetValue((Cell(p.X),Cell(p.Y)),out var entries);
   if(wide==null||wide.Count==0)return entries;
   if(entries==null)return wide;
   var result=new List<int>(entries);result.AddRange(wide);result.Sort();return result;
  }
  public void Collect(ConstructionEdge edge,double pad,HashSet<int> result){
   result.Clear();
   if(wide!=null)result.UnionWith(wide);
   if(!Range(edge,pad,out int x0,out int x1,out int y0,out int y1)){
    foreach(var values in cells.Values)result.UnionWith(values);
    return;
   }
   for(int x=x0;x<=x1;x++)for(int y=y0;y<=y1;y++)
    if(cells.TryGetValue((x,y),out var entries))foreach(int index in entries)result.Add(index);
  }
 }
 internal static bool ParallelRibbons(Point a,Point b,double width,Point c,Point d,double otherWidth){
  var span=b-a;double length=span.Length;
  if(length<.1||(d-c).Length<.1)return false;
  var unit=span*(1/length);
  if(Math.Abs(Layout.Cross(unit,d-c))>.05)return false;
  double offset=Math.Abs(Layout.Cross(unit,c-a));
  if(offset<.02||offset>=(width+otherWidth)/2-.05)return false;
  double u=SiteFrame.Dot(c-a,unit),v=SiteFrame.Dot(d-a,unit);
  return Math.Min(length,Math.Max(u,v))-Math.Max(0,Math.Min(u,v))>.5;
 }
 public static List<ConstructionEdge> Create(Plan plan,bool preserveCurves=true)=>Build(plan,preserveCurves,null);
 internal static List<ConstructionEdge> Build(Plan plan,bool preserveCurves,Func<Point,Point,double,bool> reserve){
  var raw=new List<ConstructionEdge>();
  foreach(var route in plan.ConstructionRoutes.Concat(plan.Routes)){
   var points=preserveCurves&&route.Curves?.Count>0?route.Points:Simplify(route.Points,.35);
   for(int i=1;i<points.Count;i++)if((points[i]-points[i-1]).Length>.1)raw.Add(new ConstructionEdge{A=plan.World(points[i-1]),B=plan.World(points[i]),Use=route.Use=="access"?"aisle":route.Use,Width=route.Width});
  }
  // Raster routes stop when their full footprint reaches another road's ribbon.
  // Extend to its centreline so a visual touch becomes a real junction.
  var extensions=new List<ConstructionEdge>();
  var endpoints=new EdgeGrid();
  if(!plan.Tower&&!plan.VillaExistingRoadsOnly)for(int i=0;i<raw.Count;i++)endpoints.Add(i,raw[i],Math.Max(.03,raw[i].Width/2+2)+1e-8);
  foreach(var e in raw)foreach(var p in new[]{e.A,e.B}){
   if(plan.Tower||plan.VillaExistingRoadsOnly)continue; // Tower endpoints and pedestrian gaps are explicit geometry.
   ConstructionEdge target=null;Point join=default;double best=double.MaxValue;
   var outward=(p-e.A).Length<.001?e.A-e.B:e.B-e.A;
   var nearby=endpoints.At(p);if(nearby==null)continue;
   foreach(int id in nearby){var other=raw[id];if(ReferenceEquals(e,other)||e.Use!="pedestrian"&&other.Use=="pedestrian")continue;
    double reach=Math.Max(.03,other.Width/2+2)+1e-8;
    if(p.X<Math.Min(other.A.X,other.B.X)-reach||p.X>Math.Max(other.A.X,other.B.X)+reach||
       p.Y<Math.Min(other.A.Y,other.B.Y)-reach||p.Y>Math.Max(other.A.Y,other.B.Y)+reach)continue;
    var d=other.B-other.A;double t=Math.Max(0,Math.Min(1,SiteFrame.Dot(p-other.A,d)/SiteFrame.Dot(d,d)));var q=other.A+d*t;double distance=(q-p).Length;
    // Near contact still needs a split and shared node. The short-edge contraction below welds it.
    if(distance<.03){target=other;join=q;best=distance;break;}
    if(plan.Villa&&e.Use!="pedestrian"){if(!ForwardJoin(e,p,other,other.Width/2+2,out q))continue;distance=(q-p).Length;}
    if(SiteFrame.Dot(q-p,outward)<-.001||distance>other.Width/2+2||distance>=best)continue;
    // Do not turn neighbouring parallel aisles into diagonal roads.
    if(e.Use!="pedestrian"&&Math.Abs(Layout.Cross(e.B-e.A,d))/((e.B-e.A).Length*d.Length)<.15&&t>.001&&t<.999)continue;
    if(e.Use=="pedestrian"&&!ClearPath(plan,p,q,e.Width))continue;
    target=other;join=q;best=distance;
   }
   if(target!=null&&best>.000001&&e.Use!="pedestrian"&&raw.Concat(extensions).Any(r=>r.Use!="pedestrian"&&ParallelRibbons(p,join,e.Width,r.A,r.B,r.Width)))continue;
   if(target!=null&&best>.000001)extensions.Add(new ConstructionEdge{A=p,B=join,Use=e.Use,Width=e.Width});
  }
  raw.AddRange(extensions);
  var cuts=raw.Select(e=>new List<double>{0,1}).ToArray();
  var crossingGrid=new EdgeGrid();var neighbors=new HashSet<int>();
  for(int i=0;i<raw.Count;i++){
   double pad=.021+(raw[i].B-raw[i].A).Length*1e-7;
   crossingGrid.Collect(raw[i],pad,neighbors);crossingGrid.Add(i,raw[i],pad);
   foreach(int j in neighbors){
   var a=raw[i];var b=raw[j];if((a.Use=="pedestrian")!=(b.Use=="pedestrian"))continue;var u=a.B-a.A;var v=b.B-b.A;double cross=Layout.Cross(u,v);
   if(Math.Abs(cross)>1e-8){double t=Layout.Cross(b.A-a.A,v)/cross,s=Layout.Cross(b.A-a.A,u)/cross;if(t>=-1e-7&&t<=1+1e-7&&s>=-1e-7&&s<=1+1e-7){cuts[i].Add(Math.Max(0,Math.Min(1,t)));cuts[j].Add(Math.Max(0,Math.Min(1,s)));}}
   else if(Math.Abs(Layout.Cross(b.A-a.A,u))/u.Length<.02){foreach(var p in new[]{b.A,b.B})Cut(a,p,cuts[i]);foreach(var p in new[]{a.A,a.B})Cut(b,p,cuts[j]);}
  }
  }
  var result=new List<ConstructionEdge>();var keys=new HashSet<((long,long),(long,long))>();
  // Main road wins duplicate spans at entrances and shared court connections.
  foreach(int i in Enumerable.Range(0,raw.Count).OrderBy(i=>raw[i].Use=="main"?0:raw[i].Use=="aisleWide"?1:raw[i].Use=="aisle"?2:3)){
   var e=raw[i];var t=cuts[i].Distinct().OrderBy(x=>x).ToList();
   for(int k=1;k<t.Count;k++){var a=e.A+(e.B-e.A)*t[k-1];var b=e.A+(e.B-e.A)*t[k];if((b-a).Length<.000001)continue;if(keys.Add(SpanKey(a,b)))result.Add(new ConstructionEdge{A=a,B=b,Use=e.Use,Width=e.Width});}
  }
  // ConstructionCurves emits the exact alley endpoints. Weld nearby street
  // samples to those nodes so the access graph keeps the same curb position.
  var alleyNodes=plan.VillaExistingRoadsOnly&&plan.VillaRoadOverlap>0
   ?new HashSet<(long,long)>(plan.ConstructionRoutes.Where(r=>r.Use=="aisle").SelectMany(r=>r.Points).Select(q=>RoundedNode(plan.World(q)))):null;
  // Nearby cuts can create sub-10cm junction spans. Dropping that edge alone
  // disconnects the road graph. Contract its two nodes across every incident
  // edge instead, retaining the first (main-road-priority) endpoint.
  while(true){
   var shortEdge=result.FirstOrDefault(e=>(e.B-e.A).Length<.1);if(shortEdge==null)break;
   var a=shortEdge.A;var b=RoundedNode(shortEdge.B);
   if(alleyNodes!=null&&alleyNodes.Contains(b)&&!alleyNodes.Contains(RoundedNode(a))){b=RoundedNode(a);a=shortEdge.B;}
   foreach(var e in result){if(RoundedNode(e.A).Equals(b))e.A=a;if(RoundedNode(e.B).Equals(b))e.B=a;}
   result.Remove(shortEdge);result.RemoveAll(e=>(e.B-e.A).Length<.000001);
  }
  keys.Clear();result.RemoveAll(e=>!keys.Add(SpanKey(e.A,e.B)));
  MergeStraight(result);
  // Raster targets can leave very short path corners/junctions. Collapse only
  // pedestrian nodes, and recheck the full corridor against lots and the site.
  // These short chords represent one authored Bezier, not tiny native paths.
  // ConstructionCurves restores that curve; welding its samples destroys it.
  var curvedWalkNodes=new HashSet<string>(plan.Routes.Concat(plan.ConstructionRoutes).Where(r=>r.Use=="pedestrian"&&r.Curves?.Count>0).SelectMany(r=>r.Points).Select(p=>Key(plan.World(p))));
  bool welded=true;while(welded){welded=false;foreach(var edge in result.ToArray()){
   if(edge.Use!="pedestrian"||(edge.B-edge.A).Length>=edge.Width-.01)continue;
   if(curvedWalkNodes.Contains(Key(edge.A))||curvedWalkNodes.Contains(Key(edge.B)))continue;
   var incident=Incident(result,edge.A).Concat(Incident(result,edge.B)).Distinct().ToList();
   if(incident.Count<=1||incident.Any(e=>e.Use!="pedestrian"))continue;
   var to=(edge.A+edge.B)*.5;
   if(!incident.Where(e=>!ReferenceEquals(e,edge)).All(e=>ClearPath(plan,to,(e.A-edge.A).Length<.03||(e.A-edge.B).Length<.03?e.B:e.A,e.Width)))continue;
   var a=edge.A;var b=edge.B;
   foreach(var other in incident){if((other.A-a).Length<.03||(other.A-b).Length<.03)other.A=to;if((other.B-a).Length<.03||(other.B-b).Length<.03)other.B=to;}
   result.Remove(edge);welded=true;break;
  }}
  MergeStraight(result);
  if(!plan.Tower&&!plan.VillaExistingRoadsOnly)JoinRibbonComponents(result,plan.Villa,plan,reserve);
  if(!plan.Tower&&!plan.Villa)RemoveCoveredJunctionStubs(plan,result);
  return result;
 }
 // Extend the source tangent to the target centreline, never project sideways.
 // A wide ribbon alone is not evidence that parallel streets should be joined.
 static bool ForwardJoin(ConstructionEdge source,Point endpoint,ConstructionEdge target,double maximum,out Point join){
  join=default;var outward=(endpoint-source.A).Length<.001?source.A-source.B:source.B-source.A;
  var direction=VillaGeometry.Unit(outward);var span=target.B-target.A;double cross=Layout.Cross(direction,span);
  if(Math.Abs(cross)<.000001){
   if(Math.Abs(Layout.Cross(direction,target.A-endpoint))>.02)return false;
   join=VillaGeometry.Nearest(endpoint,target.A,target.B);
  }else{
   double travel=Layout.Cross(target.A-endpoint,span)/cross;
   double t=Layout.Cross(target.A-endpoint,direction)/cross;
   if(travel<0||t<0||t>1)return false;join=target.A+span*t;
  }
  double distance=(join-endpoint).Length;
  return distance>.000001&&distance<=maximum&&SiteFrame.Dot(join-endpoint,direction)>0;
 }
 // Join separate vehicle components only where an endpoint already lies in
 // another road ribbon. This does not bridge unrelated roads across empty land.
 static void JoinRibbonComponents(List<ConstructionEdge> edges,bool preserveHeading,Plan plan,Func<Point,Point,double,bool> reserve){
  // Joins change the graph. Keep scratch storage local to this invocation
  // and reuse it for each rebuild without retaining edges between plans.
  var roads=new List<ConstructionEdge>(edges.Count);
  var incident=new Dictionary<(long,long),List<int>>(edges.Count+1);
  var queue=new List<int>(edges.Count);
  var component=new int[edges.Count];EdgeGrid targets=null;
  while(true){
   roads.Clear();foreach(var e in edges)if(e.Use!="pedestrian")roads.Add(e);
   if(roads.Count<2)return;
   if(component.Length<roads.Count)component=new int[roads.Count*2];
   foreach(var bucket in incident.Values)bucket.Clear();
   for(int i=0;i<roads.Count;i++){
    component[i]=-1;
    for(int side=0;side<2;side++){
     var key=RoundedNode(side==0?roads[i].A:roads[i].B);
     if(!incident.TryGetValue(key,out var list))incident[key]=list=new List<int>(3);
     list.Add(i);
    }
   }
   int count=0;
   for(int i=0;i<roads.Count;i++){
    if(component[i]>=0)continue;
    queue.Clear();queue.Add(i);component[i]=count;
    for(int at=0;at<queue.Count;at++){
     var e=roads[queue[at]];
     for(int side=0;side<2;side++)foreach(int k in incident[RoundedNode(side==0?e.A:e.B)])
      if(component[k]<0){component[k]=count;queue.Add(k);}
    }
    count++;
   }
   if(count<2)return;
   if(targets==null)targets=new EdgeGrid();else targets.Reset();
   for(int i=0;i<roads.Count;i++)targets.Add(i,roads[i],roads[i].Width/2+(preserveHeading ? .030001 : 1.001));
   ConstructionEdge source=null,target=null;Point from=default,to=default;double best=double.MaxValue;
   for(int i=0;i<roads.Count;i++)for(int side=0;side<2;side++){
    var p=side==0?roads[i].A:roads[i].B;
    if(preserveHeading&&incident[RoundedNode(p)].Count!=1)continue;
    var nearby=targets.At(p);if(nearby==null)continue;
    foreach(int j in nearby){
    if(component[i]==component[j])continue;var e=roads[j];var d=e.B-e.A;double length2=SiteFrame.Dot(d,d);if(length2<1e-8)continue;
    Point q;if(preserveHeading){if(!ForwardJoin(roads[i],p,e,e.Width/2+.03,out q))continue;}else{double t=SiteFrame.Dot(p-e.A,d)/length2;if(t<0||t>1)continue;q=e.A+d*t;}double gap=(q-p).Length;
    if(gap<=.000001||gap>e.Width/2+.03||gap>=best)continue;
    bool blocked=false;
    foreach(var r in roads)if(ParallelRibbons(p,q,roads[i].Width,r.A,r.B,r.Width)){blocked=true;break;}
    if(blocked)continue;
    source=roads[i];target=e;from=p;to=q;best=gap;
   }}
   if(target==null){
    if(!preserveHeading&&JoinCoveredEnd(edges,roads,incident,component,targets,plan,reserve))continue;
    return;
   }
   // Use exact shared endpoints on both halves, not independent projections.
   if((to-target.A).Length<.1)to=target.A;
   else if((to-target.B).Length<.1)to=target.B;
   else{edges.Add(new ConstructionEdge{A=to,B=target.B,Use=target.Use,Width=target.Width});target.B=to;}
   edges.Add(new ConstructionEdge{A=from,B=to,Use=source.Use,Width=source.Width});
  }
 }
 // A short parking aisle tail can occupy the final metres of an incoming
 // wider street. Replace only a redundant terminal stub. Any strip outside
 // the existing pavement needs a checked, full-width raster reservation.
 static bool JoinCoveredEnd(List<ConstructionEdge> edges,List<ConstructionEdge> roads,
  Dictionary<(long,long),List<int>> incident,int[] component,EdgeGrid targets,Plan plan,Func<Point,Point,double,bool> reserve){
  for(int i=0;i<roads.Count;i++){
   var incoming=roads[i];if(incoming.Use!="aisleWide"&&incoming.Use!="aisle")continue;
   for(int sideIndex=0;sideIndex<2;sideIndex++){
    var end=sideIndex==0?incoming.A:incoming.B;
    if(incident[RoundedNode(end)].Count!=1)continue;
    var near=targets.At(end);if(near==null)continue;
    var start=(end-incoming.A).Length<.001?incoming.B:incoming.A;var dir=VillaGeometry.Unit(end-start);
    foreach(int j in near){
     var cross=roads[j];if(component[i]==component[j]||cross.Use!="aisle"||Math.Abs(SiteFrame.Dot(dir,VillaGeometry.Unit(cross.B-cross.A)))>.0001)continue;
     if(!ForwardJoin(incoming,end,cross,cross.Width/2+1.001,out var hit))continue;
     // When both raster runs stop one cell short, the projected hit
     // can be the free tip itself. Reuse it exactly, never split off a zero edge.
     double da=(hit-cross.A).Length,db=(hit-cross.B).Length;
     if(Math.Min(da,db)<.1){
      var tip=da<db?cross.A:cross.B;
      if((hit-tip).Length>.00001||incident[RoundedNode(tip)].Count!=1)continue;
      hit=tip;
     }
     if(TryTrimTail(edges,roads,incident,plan,reserve,incoming,cross,start,end,dir,hit))return true;
    }
   }
  }
  return false;
 }
 static bool TryTrimTail(List<ConstructionEdge> edges,List<ConstructionEdge> roads,Dictionary<(long,long),List<int>> incident,
  Plan plan,Func<Point,Point,double,bool> reserve,ConstructionEdge incoming,ConstructionEdge cross,Point start,Point end,Point dir,Point hit){
  var root=(hit-cross.A).Length<(hit-cross.B).Length?cross.A:cross.B;
  if(incident[RoundedNode(root)].Count==1)root=(root-cross.A).Length<.01?cross.B:cross.A;
  var arms=incident[RoundedNode(root)];if(arms.Count<3)return false;
  foreach(int k in arms){
   var tail=roads[k];if(tail==cross||tail.Use!="aisle"||tail.Width>incoming.Width)continue;
   var leaf=(tail.A-root).Length<.01?tail.B:tail.A;
   if(incident[RoundedNode(leaf)].Count!=1||(leaf-root).Length>cross.Width/2+1.001||
      (root-hit).Length>=(incoming.Width+tail.Width)/2-.05||
      SiteFrame.Dot(VillaGeometry.Unit(root-leaf),dir)<1-1e-10||
      (leaf-root).Length>(hit-start).Length||edges.Any(e=>e.Use=="pedestrian"&&((e.A-leaf).Length<.03||(e.B-leaf).Length<.03)))continue;
   if(roads.Any(r=>r!=tail&&ParallelRibbons(end,hit,incoming.Width,r.A,r.B,r.Width)))continue;
   // Prefer complete ribbon coverage. A raster cell can leave one metre beyond it.
   var side=new Point(-dir.Y,dir.X)*(incoming.Width/2);
   bool Covered(Point corner)=>arms.Any(n=>{
    var r=roads[n];return r.Use==cross.Use&&r.Width==cross.Width&&
     Math.Abs(SiteFrame.Dot(VillaGeometry.Unit(r.B-r.A),dir))<.0001&&
     (VillaGeometry.Nearest(corner,r.A,r.B)-corner).Length<.001;
   });
   var tipSide=new Point(-dir.Y,dir.X)*(tail.Width/2);
   bool covered=(end-hit).Length<=cross.Width/2+.001&&Covered(hit+side)&&Covered(hit-side)&&
     ((root-hit).Length+tail.Width/2<=incoming.Width/2+.001||
      (leaf-root).Length<=cross.Width/2+.001&&Covered(root+tipSide)&&Covered(root-tipSide));
   Parcel box=null;
   if(!covered){
    if(!ParallelRibbons(end,hit,incoming.Width,root,leaf,tail.Width))continue;
    var outline=VillaGeometry.Box(plan.Local((hit+end)*.5),VillaGeometry.Unit(plan.Local(hit)-plan.Local(end)),incoming.Width,(hit-end).Length);
    box=VillaGeometry.Bounds(outline);
    if(!Layout.Contains(box,plan.Boundary.Select(plan.Local).ToList())||
       plan.Parcels.Any(p=>(p.Kind==0||p.Kind==2||p.Kind==3||p.Kind==4||p.Kind==5||p.Kind==6||p.Kind==7)&&Layout.Overlap(box,p)))continue;
   }
   // The shared root remains on the through street. An access projecting
   // behind that root never used the discarded tail. Apply the same metric
   // tolerance in the planner's world frame and in the native row frame.
   if(plan.Parcels.Any(lot=>{
    if(!lot.Access.HasValue)return false;
    var access=plan.World(lot.Access.Value);
    if((VillaGeometry.Nearest(access,root,leaf)-access).Length>tail.Width/2+1+1e-7)return false;
    return cross.Width<tail.Width||SiteFrame.Dot(access-root,dir)<=1e-7;
   }))continue;
   var contacts=new[]{plan.Local(end),plan.Local(leaf),plan.Local(hit),plan.Local(root)};
   if(plan.Routes.Concat(plan.ConstructionRoutes).Any(r=>r.Use!="pedestrian"&&r.Curves?.Any(c=>
     contacts.Any(q=>c.NearBounds(q,.1)&&(c.At(c.Parameter(q))-q).Length<.1))==true))continue;
   if(!covered){
    if(reserve!=null){
     if(!reserve(plan.Local(end),plan.Local(hit),incoming.Width))continue;
    }else{
     // Replay only on road cells already reserved by the planner. Absent
     // cells can be a manual exclusion and must not be treated as free.
     double area=0;
     foreach(var r in plan.Parcels)if(r.Kind==1&&Layout.Overlap(r,box)){
      area+=Math.Max(0,Math.Min(box.X+box.W,r.X+r.W)-Math.Max(box.X,r.X))*
            Math.Max(0,Math.Min(box.Y+box.D,r.Y+r.D)-Math.Max(box.Y,r.Y));
     }
     if(area+.001<box.Area)continue;
    }
   }
   edges.Remove(tail);
   if((hit-cross.A).Length>=.1&&(hit-cross.B).Length>=.1){
    edges.Add(new ConstructionEdge{A=hit,B=cross.B,Use=cross.Use,Width=cross.Width});cross.B=hit;
   }
   if((end-incoming.A).Length<.001)incoming.A=hit;else incoming.B=hit;
   return true;
  }
  return false;
 }
 // Remove only a leaf wholly covered by a straight through-road of the same
 // role/width. Never weld two junctions or move an existing branch endpoint.
 internal static void RemoveCoveredJunctionStubs(Plan plan,List<ConstructionEdge> edges){
  bool removed=false;
  var curved=plan.Routes.Concat(plan.ConstructionRoutes).Where(r=>r.Curves?.Count>0).ToArray();
  foreach(var stub in edges.ToArray()){
   if(stub.Use!="aisle"&&stub.Use!="aisleWide")continue;
   double length=(stub.B-stub.A).Length;if(length<.1||length>stub.Width/2-.01)continue;
   var ia=Incident(edges,stub.A);var ib=Incident(edges,stub.B);
   Point root,leaf;List<ConstructionEdge> arms;
   if(ia.Count==1&&ib.Count>=3){leaf=stub.A;root=stub.B;arms=ib;}
   else if(ib.Count==1&&ia.Count>=3){leaf=stub.B;root=stub.A;arms=ia;}
   else continue;
   if(curved.Any(r=>r.Curves.Any(c=>c.NearBounds(plan.Local(leaf),stub.Width)&&
      (c.At(c.Parameter(plan.Local(leaf)))-plan.Local(leaf)).Length<stub.Width)))continue;
   if(edges.Any(e=>e.Use=="pedestrian"&&((e.A-leaf).Length<.03||(e.B-leaf).Length<.03)))continue;
   var through=arms.Where(e=>!ReferenceEquals(e,stub)&&e.Use==stub.Use&&Math.Abs(e.Width-stub.Width)<.001).ToArray();
   Point End(ConstructionEdge e)=>(e.A-root).Length<.03?e.B:e.A;
   Point a=default,b=default;bool found=false;
   for(int i=0;i<through.Length&&!found;i++)for(int j=0;j<i;j++){
    var u=End(through[i])-root;var v=End(through[j])-root;
    if(SiteFrame.Dot(u,v)>=0||Math.Abs(Layout.Cross(u,v))>u.Length*v.Length*.0001)continue;
    a=End(through[i]);b=End(through[j]);found=true;break;
   }
   if(!found)continue;
   var axis=VillaGeometry.Unit(b-a);var direction=VillaGeometry.Unit(leaf-root);
   if(Math.Abs(SiteFrame.Dot(axis,direction))>.01)continue;
   var side=new Point(-direction.Y,direction.X)*(stub.Width/2);
   bool Covered(Point q){double t=SiteFrame.Dot(q-a,axis);return t>=0&&t<=(b-a).Length&&Math.Abs(Layout.Cross(axis,q-a))<=stub.Width/2-.001;}
   if(!new[]{root+side,root-side,leaf+side,leaf-side}.All(Covered))continue;
   // Protect explicit access and nearby building/parking/facility footprints.
   bool protectedLot=plan.Parcels.Where(p=>p.Kind==0||p.Kind==4||p.Kind==5||p.Kind==6||p.Kind==7).Any(p=>{
    if(p.Access.HasValue&&(VillaGeometry.Nearest(plan.World(p.Access.Value),root,leaf)-plan.World(p.Access.Value)).Length<=stub.Width/2+1)return true;
    var corners=p.PlacementOutline??new[]{new Point(p.X,p.Y),new Point(p.X+p.W,p.Y),new Point(p.X+p.W,p.Y+p.D),new Point(p.X,p.Y+p.D)};
    var world=corners.Select(plan.World).ToArray();double pad=stub.Width/2+1;
    return world.Min(q=>q.X)<=Math.Max(root.X,leaf.X)+pad&&world.Max(q=>q.X)>=Math.Min(root.X,leaf.X)-pad&&world.Min(q=>q.Y)<=Math.Max(root.Y,leaf.Y)+pad&&world.Max(q=>q.Y)>=Math.Min(root.Y,leaf.Y)-pad;
   });
   if(protectedLot)continue;
   edges.Remove(stub);removed=true;
  }
  if(removed)MergeStraight(edges);
 }
 static bool ClearPath(Plan plan,Point a,Point b,double width){
  a=plan.Local(a);b=plan.Local(b);double pad=width/2;
  var bounds=new Parcel{X=Math.Min(a.X,b.X)-pad,Y=Math.Min(a.Y,b.Y)-pad,W=Math.Abs(a.X-b.X)+width,D=Math.Abs(a.Y-b.Y)+width};
  return (plan.Boundary.Count==0||Layout.Contains(bounds,plan.Boundary.Select(plan.Local).ToList()))&&!plan.Parcels.Any(p=>(p.Kind==0||p.Kind==2||p.Kind==3||p.Kind==5||p.Kind==6)&&Layout.Overlap(bounds,p));
 }
 static List<ConstructionEdge> Incident(List<ConstructionEdge> edges,Point p)=>edges.Where(e=>(e.A-p).Length<.03||(e.B-p).Length<.03).ToList();
 static void MergeStraight(List<ConstructionEdge> edges){
  // Every merge reuses existing endpoints. Index them locally and keep the
  // exact distance test across adjacent cells, including negative coordinates.
  var buckets=new Dictionary<(int,int),HashSet<ConstructionEdge>>();
  (int,int) Cell(Point p)=>((int)Math.Floor(p.X/.03),(int)Math.Floor(p.Y/.03));
  void Index(ConstructionEdge e,Point p,bool add){
   var key=Cell(p);
   if(!buckets.TryGetValue(key,out var bucket))buckets[key]=bucket=new HashSet<ConstructionEdge>();
   if(add)bucket.Add(e);else bucket.Remove(e);
  }
  foreach(var edge in edges){Index(edge,edge.A,true);Index(edge,edge.B,true);}
  ConstructionEdge OnlyNeighbor(ConstructionEdge edge,Point p){
   var (x,y)=Cell(p);ConstructionEdge found=null;
   for(int i=x-1;i<=x+1;i++)for(int j=y-1;j<=y+1;j++){
    if(!buckets.TryGetValue((i,j),out var bucket))continue;
    foreach(var candidate in bucket){
     if(candidate==edge||candidate==found||((candidate.A-p).Length>=.03&&(candidate.B-p).Length>=.03))continue;
     if(found!=null)return null;
     found=candidate;
    }
   }
   return found;
  }
  // Preserve the first eligible edge in the original order. Only edges
  // touching a changed endpoint can become newly eligible after a merge.
  var original=edges.ToArray();
  var indices=new Dictionary<ConstructionEdge,int>();
  var pending=new SortedSet<int>();
  for(int i=0;i<original.Length;i++){indices.Add(original[i],i);pending.Add(i);}
  void Revisit(Point p){
   var (x,y)=Cell(p);
   for(int i=x-1;i<=x+1;i++)for(int j=y-1;j<=y+1;j++)
    if(buckets.TryGetValue((i,j),out var bucket))foreach(var edge in bucket)pending.Add(indices[edge]);
  }
  while(pending.Count>0){
    int index=pending.Min;pending.Remove(index);var e=original[index];
    foreach(var p in new[]{e.A,e.B}){
     var other=OnlyNeighbor(e,p);if(other==null)continue;
     // A role uses one native prefab. Court paving margins can make the
     // planning ribbon wider than its access ribbon, without a native change.
     if(e.Use!=other.Use)continue;
     var a=(e.A-p).Length<.03?e.B:e.A;var b=(other.A-p).Length<.03?other.B:other.A;var u=a-p;var v=b-p;
     if(SiteFrame.Dot(u,v)>=0||Math.Abs(Layout.Cross(u,v))>u.Length*v.Length*.0001)continue;
     var oldA=e.A;var oldB=e.B;
     Index(e,e.A,false);Index(e,e.B,false);Index(other,other.A,false);Index(other,other.B,false);
     e.A=a;e.B=b;Index(e,a,true);Index(e,b,true);e.Width=Math.Max(e.Width,other.Width);pending.Remove(indices[other]);indices.Remove(other);
     Revisit(oldA);Revisit(oldB);Revisit(other.A);Revisit(other.B);break;
    }
  }
  edges.RemoveAll(edge=>!indices.ContainsKey(edge));
 }
 static ((long,long),(long,long)) SpanKey(Point a,Point b){var start=RoundedNode(a);var end=RoundedNode(b);return start.CompareTo(end)<0?(start,end):(end,start);}
 static readonly bool SignedZero=(-0.0).ToString()!=0.0.ToString();
 static long NodeBits(double coordinate){double n=Math.Round(coordinate*100);return n==0&&!SignedZero?0:BitConverter.DoubleToInt64Bits(n);}
 internal static (long,long) RoundedNode(Point p)=>(NodeBits(p.X),NodeBits(p.Y));
 static string Key(Point p)=>Math.Round(p.X*100)+","+Math.Round(p.Y*100);
 static void Cut(ConstructionEdge e,Point p,List<double> values){var d=e.B-e.A;double t=SiteFrame.Dot(p-e.A,d)/SiteFrame.Dot(d,d);if(t>0&&t<1)values.Add(t);}
 static List<Point> Simplify(IList<Point> p,double tolerance){
  if(p.Count<3)return p.ToList();var d=p[p.Count-1]-p[0];double best=0;int index=0;
  for(int i=1;i<p.Count-1;i++){double t=d.Length<.001?0:Math.Max(0,Math.Min(1,SiteFrame.Dot(p[i]-p[0],d)/SiteFrame.Dot(d,d)));double distance=(p[i]-p[0]-d*t).Length;if(distance>best){best=distance;index=i;}}
  if(best<=tolerance)return new List<Point>{p[0],p[p.Count-1]};var left=Simplify(p.Take(index+1).ToList(),tolerance);left.RemoveAt(left.Count-1);left.AddRange(Simplify(p.Skip(index).ToList(),tolerance));return left;
 }
}
}
