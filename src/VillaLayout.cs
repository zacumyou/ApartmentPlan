using System;
using System.Collections.Generic;
using System.Linq;
namespace ApartmentPlan {
public sealed class VillaConnection {public Point Boundary,Road,Tangent;public List<Point> Arms=new List<Point>();public int Side;public bool Junction,Disabled,Manual;}
public static class VillaLayout {
 // Only the strip reserved against building lots is reduced. Keep the actual road intact.
 internal static double Inset(double width,double requested)=>Math.Min(Math.Max(0,width/2-.1),Math.Max(0,Math.Min(3,Math.Round(requested,1))));
 public static bool Excluded(Asset a)=>(a.Id+" "+a.Name).IndexOf("Rural",StringComparison.OrdinalIgnoreCase)>=0;
 public static bool Candidate(Asset a)=>!Excluded(a)&&a.Homes>0&&Math.Abs(a.Width-16)<.1&&Math.Abs(a.Depth-16)<.1&&System.Text.RegularExpressions.Regex.IsMatch(a.Id+" "+a.Name,@"CS[\s_-]*(KR|Korean)",System.Text.RegularExpressions.RegexOptions.IgnoreCase);
 // Geometry is deliberately ignored. The stable coordinate hash avoids reshuffling on rebuild.
 public static double Span(double lot,double geometry,LayoutOptions o)=>lot-(o.VillaMesh?2.5:0)+o.VillaGap;
 // Apply signed clearance to the pitch, not as a cap on vacant lot margins.
 // Catalog bounds can cover almost the entire lot, including ground details.
 internal static double StreetWidth(Asset asset,LayoutOptions o){
  if(o.VillaGap>=0)return Math.Max(asset.Width,Span(asset.Width,asset.GeometryWidth,o));
  return Math.Max(1,asset.Width+o.VillaGap);
 }
 public static double Spacing(double lot,Point at,int axis,LayoutOptions o){
  uint h;unchecked{h=(uint)(int)Math.Round(at.X*100)*73856093u^(uint)(int)Math.Round(at.Y*100)*19349663u^(uint)(axis+1)*83492791u;h^=h>>16;h*=2246822519u;h^=h>>13;}
  return lot-(o.VillaMesh?2+h/(double)uint.MaxValue:0)+o.VillaGap;
 }

 // Measure road coverage along the block itself. A road crossing a corner, or
 // a single street beside an undeveloped site, should not suppress new streets.
 static double PerimeterFrontage(IList<Point> boundary,List<PlanRoute> roads,double reach){
  if(roads.Count==0)return 0;
  var segments=roads.SelectMany(r=>r.Points.Skip(1).Select((b,i)=>new {A=r.Points[i],B=b,Axis=VillaGeometry.Unit(b-r.Points[i]),Radius=r.Width/2+reach})).ToArray();
  double total=0,covered=0;
  var faces=new List<Point>();
  for(int i=0;i<boundary.Count;i++){
   var a=boundary[i];var delta=boundary[(i+1)%boundary.Count]-a;
   double length=delta.Length;if(length<.01)continue;
   var axis=VillaGeometry.Unit(delta);int samples=(int)Math.Ceiling(length/4);double frontage=0;
   for(int j=0;j<samples;j++){
    var point=a+delta*((j+.5)/samples);
    if(segments.Any(e=>Math.Abs(SiteFrame.Dot(axis,e.Axis))>.9&&(VillaGeometry.Nearest(point,e.A,e.B)-point).Length<=e.Radius+.01))frontage+=length/samples;
   }
   if(frontage>=Math.Min(8,length)*.8)faces.Add(axis);
   covered+=frontage;total+=length;
  }
  return covered>=total*.5&&faces.Any(a=>faces.Any(b=>SiteFrame.Dot(a,b)<.5))?covered:0;
 }

 public static Plan Generate(IList<Point> boundary,IList<Point> entries,IList<Asset> assets,LayoutOptions o,IList<ManualZone> zones){
  o.Observation?.Stage("validation");
  if(!Layout.Valid(boundary))throw new ArgumentException("InvalidBoundary");
  // Original lot frontage must touch the street; legacy setback is not an access margin.
  const double frontageSetback=0;
  var gates=o.VillaConnections.Where(c=>!c.Disabled).ToList();
  var origin=gates.Count>0?gates[0].Boundary:entries.Count>0?entries[0]:boundary[0];
  var p=ResidentialLayout.SlabFrame(boundary,origin,o.GridRotation);p.Villa=true;p.VillaRoadOverlap=o.VillaRoadOverlap;
  var poly=boundary.Select(p.Local).ToList();double x0=poly.Min(q=>q.X),x1=poly.Max(q=>q.X),y0=poly.Min(q=>q.Y),y1=poly.Max(q=>q.Y);
  if(p.Area>1000000)throw new PlanLimitException("AP.LimitSiteArea",p.Area,1000000);
  if(Math.Max(x1-x0,y1-y0)>2048)throw new PlanLimitException("AP.LimitSiteExtent",Math.Max(x1-x0,y1-y0),2048);
  var selected=assets.Where(a=>!Excluded(a)&&a.Width>0&&a.Depth>0).ToList();if(selected.Count==0)return p;
  var reserved=(zones??new List<ManualZone>()).Select(z=>z.Points.Select(p.Local).ToList()).ToList();
  bool Clear(Parcel r)=>Layout.Contains(r,poly)&&!reserved.Any(z=>r.Corners.Any(q=>Layout.Inside(q,z))||z.Any(q=>q.X>=r.X&&q.X<=r.X+r.W&&q.Y>=r.Y&&q.Y<=r.Y+r.D)||!NoCross(r,z));
  double depth=selected.Max(a=>Span(a.Depth,a.GeometryDepth,o)),aisle=o.ParkingAisle,margin=o.VillaBoundary;
  double lotDepth=selected.Max(a=>a.Depth);double pitch=(o.VillaRows==2?lotDepth+depth:depth)+aisle+2*frontageSetback;
  double rowStart=y0+margin+(o.VillaRows==2?(lotDepth+depth)/2:0)+aisle/2+frontageSetback;
  double rowEnd=rowStart+Math.Max(0,Math.Floor((y1-margin-aisle/2-rowStart-.01)/pitch))*pitch;
  o.Observation?.Stage("roads");
  var routes=p.Routes;
  var existing=(o.VillaExistingRoads??new List<PlanRoute>()).Where(r=>r.Points.Count>1).ToList();
  p.VillaExistingRoadLength=existing.Sum(r=>r.Points.Skip(1).Select((q,i)=>Layout.Inside((q+r.Points[i])*.5,boundary)&&TowerGeometry.Distance((q+r.Points[i])*.5,boundary)>r.Width/2+2?(q-r.Points[i]).Length:0).Sum());
  double perimeter=PerimeterFrontage(boundary,existing,o.VillaFrontageReach);
  p.VillaExistingRoadLength+=perimeter;
  p.VillaRoadDensity=p.VillaExistingRoadLength/p.Area*10000; // metres per hectare
  p.VillaExistingRoadsOnly=p.VillaExistingRoadLength>1;
  if(!p.VillaExistingRoadsOnly&&aisle<=0){p.RequiredAccessFailures=1;return p;}
  Parcel Ribbon(Point a,Point b,double width)=>new Parcel{Kind=1,X=Math.Min(a.X,b.X)-(Math.Abs(a.X-b.X)<.01?width/2:0),Y=Math.Min(a.Y,b.Y)-(Math.Abs(a.Y-b.Y)<.01?width/2:0),W=Math.Max(width,Math.Abs(a.X-b.X)),D=Math.Max(width,Math.Abs(a.Y-b.Y))};
  void Add(Point a,Point b,double width,string use){if((b-a).Length<2)return;routes.Add(new PlanRoute{Use=use,Width=width,Points=new List<Point>{a,b}});}
  // Clip full road width, including reserved zones, rather than just its centreline.
  void Scan(bool vertical,double at,double width,string use){
   double lo=vertical?rowStart:x0+margin,hi=vertical?rowEnd:x1-margin,start=double.NaN;
   for(double t=lo;t<=hi+1;t+=1){o.Cancellation.ThrowIfCancellationRequested();Point a=vertical?new Point(at,t):new Point(t,at),b=vertical?new Point(at,t+1):new Point(t+1,at);bool ok=t+1<=hi&&Clear(Ribbon(a,b,width));
    if(ok&&double.IsNaN(start))start=t;
    if(!ok&&!double.IsNaN(start)){if(t-start>=width*2)Add(vertical?new Point(at,start):new Point(start,at),vertical?new Point(at,t):new Point(t,at),width,use);start=double.NaN;}
   }
  }
  var contour=new List<PlanBezier>();var roots=new List<Point>();int mains=0,gridPieces=0;
  bool ClearShape(IList<Point> shape)=>VillaGeometry.Inside(shape,poly)&&ClearZones(shape);
  bool ClearZones(IList<Point> shape)=>!reserved.Any(z=>shape.Any(q=>Layout.Inside(q,z))||z.Any(q=>Layout.Inside(q,shape))||!EdgesClear(shape,z));
  if(p.VillaExistingRoadsOnly){
   poly=poly.Select(q=>new Point(Math.Round(q.X,8),Math.Round(q.Y,8))).ToList();
   foreach(var r in existing){
    Point LocalRoad(Point world){var q=p.Local(world);return new Point(Math.Round(q.X,8),Math.Round(q.Y,8));}
    var curves=(r.Curves??new List<PlanBezier>()).Select(c=>new PlanBezier{A=LocalRoad(c.A),B=LocalRoad(c.B),C=LocalRoad(c.C),D=LocalRoad(c.D)}).ToList();
    // For straight native segments use the measured centreline. A rotated snapshot can
    // have an extra sample when its length falls a few ulps above an exact step.
    var samples=r.Points.Select(LocalRoad).ToList();
    if(curves.Count==1){
     var curve=curves[0];var d=curve.D-curve.A;
     if(SiteFrame.Dot(curve.C-curve.B,d)>=0&&(VillaGeometry.Nearest(curve.B,curve.A,curve.D)-curve.B).Length<1e-7&&(VillaGeometry.Nearest(curve.C,curve.A,curve.D)-curve.C).Length<1e-7){
      curve.B=curve.A+d*(1d/3);curve.C=curve.A+d*(2d/3);
      samples=VillaGeometry.Sample(curve,2);
     }
    }
    routes.Add(new PlanRoute{Use="aisle",Width=r.Width,Points=samples,Curves=curves});contour.AddRange(curves);
    p.VillaRoots.Add(r.Points[0]);roots.Add(p.Local(r.Points[0]));
   }
  }else{
  double usable=x1-x0-2*margin;mains=Math.Max(1,(int)Math.Ceiling(usable/o.VillaMainSpacing));
  // The perimeter road is authored as Beziers; native generation restores them
  // after graph crossings split the sampled centreline.
  bool Corridor(Point a,Point b,double width){var tangent=VillaGeometry.Unit(b-a);if(tangent.Length<.1)return true;return ClearShape(VillaGeometry.Box((a+b)*.5,new Point(-tangent.Y,tangent.X),(b-a).Length,width));}
  var sides=VillaGeometry.BoundarySides(poly);
  // Interpolating four boundary chains folds the streets back across one
  // another when a chain doubles back by an entire housing row.
  bool DoublesBack(List<Point> side){
   var axis=VillaGeometry.Unit(side[side.Count-1]-side[0]);
   double furthest=0;
   foreach(var vertex in side){
    double station=SiteFrame.Dot(vertex-side[0],axis);
    if(furthest-station>=pitch)return true;
    furthest=Math.Max(furthest,station);
   }
   return false;
  }
  bool followBoundary=o.GridRotation==0&&o.VillaFollowBoundary&&!sides.Any(DoublesBack);
  if(followBoundary){foreach(var c in VillaGeometry.BoundaryGrid(poly,lotDepth+aisle/2+margin+frontageSetback,2*lotDepth+aisle+2*frontageSetback,selected.Max(a=>Span(a.Width,a.GeometryWidth,o)),Math.Max(depth,(lotDepth+depth)/2),aisle,frontageSetback,Corridor)){
   var pts=VillaGeometry.Sample(c);if(pts.Skip(1).Where((q,i)=>!Corridor(pts[i],q,aisle)).Any())continue;
   contour.Add(c);routes.Add(new PlanRoute{Use="aisle",Width=aisle,Points=pts});
  }}else{for(int i=0;i<mains;i++)Scan(true,x0+margin+usable*(i+.5)/mains,aisle,"aisle");for(double y=rowStart;y<y1-margin-aisle/2;y+=pitch)Scan(false,y,aisle,"aisle");}
  gridPieces=routes.Count;
  var rootDirections=new List<Point>();var arterialGates=new HashSet<VillaConnection>();
  var approaches=new List<Tuple<VillaConnection,Point,Point,Point>>();
  foreach(var gate in gates)foreach(var direction in VillaGeometry.Approaches(gate)){
   if(!VillaGeometry.RayEntry(gate.Road,direction,boundary,out var entry)||(entry-gate.Road).Length>64)continue;
   var local=p.Local(entry);var inward=new Point(SiteFrame.Dot(direction,p.Right),SiteFrame.Dot(direction,p.Forward));
   var inside=local+inward*Math.Max(32,o.Road*2.5);
   if(Corridor(local+inward*(o.Road/2+.1),inside,o.Road))approaches.Add(Tuple.Create(gate,direction,inside,inward));
  }
  PlanBezier Line(Point a,Point b)=>new PlanBezier{A=a,B=a+(b-a)*(1d/3),C=a+(b-a)*(2d/3),D=b};
  // Continue the entrance tangents first; round their intersection once.
  List<PlanBezier> Spine(Point a,Point b,Point inwardA,Point inwardB){
   double cross=Layout.Cross(inwardA,inwardB);
   if(Math.Abs(cross)>.05){
    double ta=Layout.Cross(b-a,inwardB)/cross,tb=Layout.Cross(b-a,inwardA)/cross;
    if(ta>24&&tb>24){
     var corner=a+inwardA*ta;double cut=Math.Min(Math.Min(ta,tb)*.55,Math.Max(64,o.Road*5));
     var start=corner-inwardA*cut;var end=corner-inwardB*cut;
     double angle=Math.Acos(Math.Max(-1,Math.Min(1,SiteFrame.Dot(inwardA,inwardB*-1))));double handle=cut*(4d/3)*Math.Tan(angle/4)/Math.Max(.0001,Math.Tan(angle/2));
     var bend=new PlanBezier{A=start,B=start+inwardA*handle,C=end+inwardB*handle,D=end};
     var trial=new List<PlanBezier>{Line(a,start),bend,Line(end,b)};bool clear=true;
     foreach(var c in trial){var pts=VillaGeometry.Sample(c);for(int i=1;i<pts.Count;i++)if(!Corridor(pts[i-1],pts[i],o.Road)){clear=false;break;}}
     if(clear)return trial;
    }
   }

   var axis=VillaGeometry.Unit(b-a);double trim=Math.Min(16,(b-a).Length*.1);var aa=a-inwardA*trim;var ab=a+axis*trim;var ba=b-axis*trim;var bb=b-inwardB*trim;
   return new List<PlanBezier>{new PlanBezier{A=aa,B=aa+inwardA*(trim*2/3),C=ab-axis*(trim*2/3),D=ab},Line(ab,ba),new PlanBezier{A=ba,B=ba+axis*(trim*2/3),C=bb+inwardB*(trim*2/3),D=bb}};
  }
  var mainCurves=new List<PlanBezier>();var usedPairs=new List<Tuple<Point,Point>>();
  for(int pass=0;o.VillaCentralRoad&&pass<2;pass++){
   Tuple<VillaConnection,Point,Point,Point> first=null,last=null;List<PlanBezier> best=null;double bestScore=double.MinValue;
   foreach(var a in approaches.Where(a=>!arterialGates.Contains(a.Item1)))foreach(var b in approaches.Where(b=>!arterialGates.Contains(b.Item1))){
    var delta=b.Item3-a.Item3;double span=delta.Length;if(a.Item1==b.Item1||SiteFrame.Dot(a.Item2,b.Item2)>.5||span<64)continue;
    if(pass==1&&Math.Abs(SiteFrame.Dot(VillaGeometry.Unit(delta),VillaGeometry.Unit(usedPairs[0].Item2-usedPairs[0].Item1)))>.65)continue;
    var pieces=Spine(a.Item3,b.Item3,a.Item4,b.Item4);var pts=pieces.SelectMany(c=>VillaGeometry.Sample(c)).ToList();bool valid=true;
    for(int i=1;i<pts.Count;i++)if(!Corridor(pts[i-1],pts[i],o.Road)){valid=false;break;}if(!valid)continue;
    if(pass==1){var other=mainCurves.SelectMany(c=>VillaGeometry.Sample(c)).ToList();bool crossing=false;for(int i=1;i<pts.Count;i++)for(int j=1;j<other.Count;j++)if(Layout.Cross(pts[i]-pts[i-1],other[j-1]-pts[i-1])*Layout.Cross(pts[i]-pts[i-1],other[j]-pts[i-1])<0&&Layout.Cross(other[j]-other[j-1],pts[i-1]-other[j-1])*Layout.Cross(other[j]-other[j-1],pts[i]-other[j-1])<0)crossing=true;if(!crossing)continue;}
    var longAxis=x1-x0>y1-y0?new Point(1,0):new Point(0,1);double centrality=VillaGeometry.MidpointPenalty(boundary,a.Item1.Boundary)+VillaGeometry.MidpointPenalty(boundary,b.Item1.Boundary);
    double score=span*(pass==0?.25+Math.Abs(SiteFrame.Dot(VillaGeometry.Unit(delta),longAxis)):1)-centrality*Math.Max(x1-x0,y1-y0)*4;
    if(score<=bestScore)continue;bestScore=score;best=pieces;first=a;last=b;
   }
   if(best==null)break;mainCurves.AddRange(best);usedPairs.Add(Tuple.Create(first.Item3,last.Item3));
   foreach(var c in best){contour.Add(c);routes.Add(new PlanRoute{Use="main",Width=o.Road,Points=VillaGeometry.Sample(c)});}
   Add(p.Local(first.Item1.Road),best[0].A,o.Road,"main");Add(best.Last().D,p.Local(last.Item1.Road),o.Road,"main");
   foreach(var a in new[]{first,last}){arterialGates.Add(a.Item1);p.VillaRoots.Add(a.Item1.Road);rootDirections.Add(a.Item2);roots.Add(p.Local(a.Item1.Road));}
  }
  // Reserve a buildable housing row beside every arterial before placing homes.
  // Crossing streets remain connected; narrow parallel strips are merged away.
  var arterialSegments=routes.Where(r=>r.Use=="main").SelectMany(r=>r.Points.Skip(1).Select((b,i)=>Tuple.Create(r.Points[i],b))).ToArray();var cleaned=new List<PlanRoute>();
  foreach(var r in routes){if(r.Use=="main"){cleaned.Add(r);continue;}var chunk=new List<Point>();
   for(int i=0;i<r.Points.Count;i++){var q=r.Points[i];var tangent=VillaGeometry.Unit(r.Points[Math.Min(i+1,r.Points.Count-1)]-r.Points[Math.Max(0,i-1)]);
    bool narrow=arterialSegments.Any(e=>Math.Abs(SiteFrame.Dot(tangent,VillaGeometry.Unit(e.Item2-e.Item1)))>.8&&(VillaGeometry.Nearest(q,e.Item1,e.Item2)-q).Length<(o.Road+aisle)/2+lotDepth+2*frontageSetback);
    if(narrow){if(chunk.Count>1&&(chunk.Last()-chunk[0]).Length>=8)cleaned.Add(new PlanRoute{Use=r.Use,Width=r.Width,Points=chunk});chunk=new List<Point>();}else chunk.Add(q);
   }if(chunk.Count>1&&(chunk.Last()-chunk[0]).Length>=8)cleaned.Add(new PlanRoute{Use=r.Use,Width=r.Width,Points=chunk});
  }routes.Clear();routes.AddRange(cleaned);
  // On long narrow sites use continuous cross streets between the perimeter
  // alleys. Tiny Bezier pieces must not become independently pruned branches.
  var longSide=sides.OrderByDescending(side=>side.Skip(1).Select((v,i)=>(v-side[i]).Length).Sum()).First();
  var longDirection=VillaGeometry.Unit(longSide.Last()-longSide[0]);var crossDirection=new Point(-longDirection.Y,longDirection.X);
  double longMin=poly.Min(v=>SiteFrame.Dot(v,longDirection)),longMax=poly.Max(v=>SiteFrame.Dot(v,longDirection)),crossMin=poly.Min(v=>SiteFrame.Dot(v,crossDirection)),crossMax=poly.Max(v=>SiteFrame.Dot(v,crossDirection));
  if(followBoundary&&(longMax-longMin)>(crossMax-crossMin)*2.2){
   bool Transverse(PlanRoute r)=>r.Points.Count>1&&Math.Abs(SiteFrame.Dot(VillaGeometry.Unit(r.Points.Last()-r.Points[0]),longDirection))<.65;
   routes.RemoveAll(r=>r.Use!="main"&&Transverse(r));
   contour.RemoveAll(c=>!mainCurves.Contains(c)&&Math.Abs(SiteFrame.Dot(VillaGeometry.Unit(c.D-c.A),longDirection))<.65);
   var longitudinal=routes.Where(r=>r.Use!="main").SelectMany(r=>r.Points.Skip(1).Select((b,i)=>Tuple.Create(r.Points[i],b))).ToArray();
   double minimumPitch=2*lotDepth+aisle,targetPitch=Math.Max(80,selected.Max(a=>Span(a.Width,a.GeometryWidth,o))*6);
   int divisions=Math.Max(1,(int)Math.Round((longMax-longMin-2*(lotDepth+aisle/2+margin))/targetPitch));
   for(int k=1;k<divisions;k++){
    double station=longMin+(longMax-longMin)*k/divisions;var hits=new List<Point>();
    foreach(var e in longitudinal){double a=SiteFrame.Dot(e.Item1,longDirection),b=SiteFrame.Dot(e.Item2,longDirection);if(Math.Abs(b-a)<.001||station<Math.Min(a,b)||station>Math.Max(a,b))continue;hits.Add(e.Item1+(e.Item2-e.Item1)*((station-a)/(b-a)));}
    if(hits.Count<2)continue;var firstHit=hits.OrderBy(v=>SiteFrame.Dot(v,crossDirection)).First();var lastHit=hits.OrderByDescending(v=>SiteFrame.Dot(v,crossDirection)).First();
    if((lastHit-firstHit).Length<minimumPitch||!Corridor(firstHit,lastHit,aisle))continue;
    Add(firstHit,lastHit,aisle,"aisle");
   }
  }
  var internalSegments=routes.SelectMany(r=>r.Points.Skip(1).Select((b,i)=>new ConstructionEdge{A=r.Points[i],B=b,Width=r.Width})).ToList();
  foreach(var gate in gates){
   if(arterialGates.Contains(gate))continue;
   // Extra entrances near a corner add a short redundant bend. Arterial
   // through connections remain eligible; only secondary approaches are filtered.
   if(roots.Count>0&&!gate.Manual&&(VillaGeometry.BoundarySides(boundary).Any(side=>(side[0]-gate.Boundary).Length<lotDepth*2+aisle)||VillaGeometry.MidpointPenalty(boundary,gate.Boundary)>.35)){p.VillaRejectedConnections.Add(gate.Road);continue;}
   o.Cancellation.ThrowIfCancellationRequested();bool joined=false;
   foreach(var worldDirection in VillaGeometry.Approaches(gate)){
    if(!VillaGeometry.RayEntry(gate.Road,worldDirection,boundary,out var worldEntry)||(worldEntry-gate.Road).Length>64)continue;
    var q=p.Local(worldEntry);var road=p.Local(gate.Road);var inward=new Point(SiteFrame.Dot(worldDirection,p.Right),SiteFrame.Dot(worldDirection,p.Forward));
    var inside=q+inward*Math.Max(16,aisle*2);
    if(!Corridor(q+inward*(aisle/2+.1),inside,aisle))continue;
    if(VillaRoadRules.StraightEntrance(q,inward,(inside-q).Length+Math.Max(lotDepth,aisle*2),internalSegments,out var hit)&&
       (hit-q).Length>=aisle/2+.1&&(hit-road).Length>=2&&Corridor(q+inward*(aisle/2+.1),hit,aisle)){
     Add(road,hit,aisle,"aisle");internalSegments.Add(new ConstructionEdge{A=road,B=hit,Width=aisle});
     roots.Add(hit);p.VillaRoots.Add(gate.Road);rootDirections.Add(worldDirection);joined=true;break;
    }
    var choices=internalSegments.Select(r=>new{Segment=r,Point=VillaGeometry.Nearest(inside,r.A,r.B)}).OrderBy(c=>(c.Point-inside).Length).ToList();
    foreach(var c in choices){
     // Finish perpendicular to the receiving street. Preserve the straight
     // external approach for at least two road widths before any turn.
     var t=VillaGeometry.Unit(c.Segment.B-c.Segment.A);var n=new Point(-t.Y,t.X);
     var elbow=c.Point+n*SiteFrame.Dot(inside-c.Point,n);
     if((c.Point-elbow).Length<8)elbow=c.Point+n*(SiteFrame.Dot(inside-c.Point,n)<0?-12:12);
     var path=new List<Point>{road,inside,elbow,c.Point};
     // A lone street end has no cross traffic. Join it directly instead
     // of offsetting it by 12 m just to approach it at a right angle.
     var link=c.Point-inside;
     bool atA=(c.Point-c.Segment.A).Length<.01,atB=(c.Point-c.Segment.B).Length<.01;
     if((atA||atB)&&link.Length>=2&&link.Length<=Math.Max(aisle*2,lotDepth*1.5)&&
        SiteFrame.Dot(inward,link)>0&&SiteFrame.Dot(atA?t:t*-1,link)>0&&
        !internalSegments.Any(e=>!ReferenceEquals(e,c.Segment)&&(VillaGeometry.Nearest(c.Point,e.A,e.B)-c.Point).Length<.03)&&
        Corridor(inside,c.Point,aisle))path.RemoveAt(2);
     else if((inside-elbow).Length<2)path.RemoveAt(2);
     if(path.Count==4&&ConstructionGraph.ParallelRibbons(road,inside,aisle,elbow,c.Point,aisle))
      path.RemoveAt(2); // The overshooting elbow would fold back alongside the entrance.
     if(!VillaRoadRules.TrimEntrance(path,internalSegments))continue;
     bool ok=true;for(int k=2;k<path.Count;k++)if(!Corridor(path[k-1],path[k],aisle)){ok=false;break;}
     if(!ok)continue;
     for(int k=1;k<path.Count;k++){Add(path[k-1],path[k],aisle,"aisle");if((path[k]-path[k-1]).Length>=2)internalSegments.Add(new ConstructionEdge{A=path[k-1],B=path[k],Width=aisle});}roots.Add(path.Last());p.VillaRoots.Add(gate.Road);rootDirections.Add(worldDirection);joined=true;break;
    }
    if(joined)break;
   }
   if(!joined)p.VillaRejectedConnections.Add(gate.Road);
  }
  // Only keep components reachable from an approved external connection.
  foreach(var r in routes.Where(r=>r.Points.Count>2)){var c=contour.FirstOrDefault(c=>r.Points.All(q=>c.NearBounds(q)&&(c.At(c.Parameter(q))-q).Length<.08));if(c!=null)r.Curves=new List<PlanBezier>{c};}
  var graph=ConstructionGraph.Create(p);var reached=new HashSet<ConstructionEdge>();
  var reachedNodes=new Dictionary<(int,int),List<Point>>();
  (int,int) NodeCell(Point q)=>((int)Math.Floor(q.X/.03),(int)Math.Floor(q.Y/.03));
  void Reach(ConstructionEdge edge){
   reached.Add(edge);
   foreach(var q in new[]{edge.A,edge.B}){
    var key=NodeCell(q);
    if(!reachedNodes.TryGetValue(key,out var nodes))reachedNodes[key]=nodes=new List<Point>();
    nodes.Add(q);
   }
  }
  bool TouchesNetwork(Point q){
   var (x,y)=NodeCell(q);
   for(int i=x-1;i<=x+1;i++)for(int j=y-1;j<=y+1;j++)
    if(reachedNodes.TryGetValue((i,j),out var nodes))foreach(var v in nodes)if((v-q).Length<.03)return true;
   return false;
  }
  foreach(var e in graph)if(roots.Any(q=>Distance(p.World(q),e.A,e.B)<.1))Reach(e);
  bool changed=true;while(changed){changed=false;foreach(var e in graph)if(!reached.Contains(e)&&(TouchesNetwork(e.A)||TouchesNetwork(e.B))){Reach(e);changed=true;}}
  p.VillaThrough=VillaRoadRules.Through(reached.ToList(),p.VillaRoots,rootDirections,o.Road);
  routes.Clear();foreach(var e in reached)routes.Add(new PlanRoute{Use=e.Use,Width=e.Width,Points=new List<Point>{p.Local(e.A),p.Local(e.B)}});
  }
  var occupied=new List<Point[]>();

  var roadSegments=routes.SelectMany(r=>r.Points.Skip(1).Select((b,i)=>new{A=r.Points[i],B=b,Width=r.Width,Use=r.Use})).ToArray();

  foreach(var r in roadSegments){var tangent=VillaGeometry.Unit(r.B-r.A);var box=VillaGeometry.Box((r.A+r.B)*.5,new Point(-tangent.Y,tangent.X),(r.B-r.A).Length,r.Width);var parcel=VillaGeometry.BoxBounds(box,1);parcel.PlacementOutline=box;p.Parcels.Add(parcel);double inset=Inset(r.Width,o.VillaRoadOverlap);
   occupied.Add(inset==0?box:VillaGeometry.Box((r.A+r.B)*.5,new Point(-tangent.Y,tangent.X),(r.B-r.A).Length,r.Width-2*inset));}

  var frontageGrid=new ConstructionGraph.EdgeGrid();
  for(int i=0;i<roadSegments.Length;i++){
   var e=roadSegments[i];frontageGrid.Add(i,new ConstructionEdge{A=e.A,B=e.B},e.Width/2+8);
  }
  int Support(Point q){
   var nearby=frontageGrid.At(q);double best=double.PositiveInfinity;int found=-1;
   if(nearby!=null)foreach(int i in nearby){
    var e=roadSegments[i];double d=(VillaGeometry.Nearest(q,e.A,e.B)-q).Length;
    if(d<best){best=d;found=i;}
   }
   if(best<=8)return found;
   for(int i=0;i<roadSegments.Length;i++){
    var e=roadSegments[i];double d=(VillaGeometry.Nearest(q,e.A,e.B)-q).Length;
    if(d<best){best=d;found=i;}
   }
   return found;
  }
  var roadBounds=occupied.Select(b=>VillaGeometry.BoxBounds(b)).ToArray();
  var roadIndex=new SpatialLookup<int>(16);
  for(int i=0;i<roadBounds.Length;i++){var b=roadBounds[i];roadIndex.Add(i,b.X,b.Y,b.X+b.W,b.Y+b.D);}
  // Retain only curve pieces whose centreline survived reachability filtering.
  if(!p.VillaExistingRoadsOnly){
  contour=contour.Where(c=>roadSegments.Any(e=>c.NearBounds((e.A+e.B)*.5)&&(c.At(c.Parameter((e.A+e.B)*.5))-(e.A+e.B)*.5).Length<.1)).ToList();
  foreach(var curve in contour){
   var spans=roadSegments.Where(e=>curve.NearBounds((e.A+e.B)*.5)&&(curve.At(curve.Parameter((e.A+e.B)*.5))-(e.A+e.B)*.5).Length<.08&&(curve.At(curve.Parameter(e.A))-e.A).Length<.08&&(curve.At(curve.Parameter(e.B))-e.B).Length<.08)
    .Select(e=>new{Start=Math.Min(curve.Parameter(e.A),curve.Parameter(e.B)),End=Math.Max(curve.Parameter(e.A),curve.Parameter(e.B)),e.Use,e.Width}).OrderBy(e=>e.Start).ToArray();
   for(int i=0;i<spans.Length;){var s0=spans[i];double end=s0.End;int j=i+1;while(j<spans.Length&&spans[j].Use==s0.Use&&spans[j].Start-end<.005){end=spans[j].End;j++;}
    if(end-s0.Start>.0001)routes.Add(new PlanRoute{Use=s0.Use,Width=s0.Width,Curves=new List<PlanBezier>{curve.Slice(s0.Start,end)}});i=j;
   }
  }
  }
  o.Observation?.Stage("candidates");o.Observation?.Set("connections",roots.Count);o.Observation?.Set("rejectedConnections",p.VillaRejectedConnections.Count);o.Observation?.Set("gridPieces",gridPieces);
  bool mixedSizes=selected.Select(a=>(a.Width,a.Depth)).Distinct().Skip(1).Any();
  if(mixedSizes)selected=selected.OrderByDescending(a=>a.Width*a.Depth).ThenBy(a=>a.Id,StringComparer.Ordinal).ToList();
  int index=0;var candidates=new List<Parcel>();var mainCandidates=new HashSet<Parcel>();
  var candidateCenters=new SpatialLookup<Parcel>(8);
  double minX=poly.Min(q=>q.X),maxX=poly.Max(q=>q.X),minY=poly.Min(q=>q.Y),maxY=poly.Max(q=>q.Y);
  bool rectangular=poly.Count==4&&poly.All(v=>(v.X==minX||v.X==maxX)&&(v.Y==minY||v.Y==maxY));
  double overflow=VillaGeometry.Overflow(o.VillaBoundaryOverflow);
  var lotBoundary=overflow>0?new VillaGeometry.LotBoundary(poly,overflow):null;
  bool InSite(Point[] corners){
   if(lotBoundary!=null)return lotBoundary.Fits(corners);
   if(!rectangular)return VillaGeometry.Inside(corners,poly);
   bool border=false;
   foreach(var q in corners){
    if(q.X<minX-.001||q.X>maxX+.001||q.Y<minY-.001||q.Y>maxY+.001)return false;
    if(q.X<=minX+.001||q.X>=maxX-.001||q.Y<=minY+.001||q.Y>=maxY-.001)border=true;
   }
   return !border||VillaGeometry.Inside(corners,poly);
  }
  // Keep the original road selection stable. Retry borderline frontage samples
  // only after alley selection, when a spurious half-metre setback can cost a lot.
  bool axisBox=poly.Count==4&&poly.All(v=>Math.Min(Math.Abs(v.X-minX),Math.Abs(v.X-maxX))<1e-7&&Math.Min(Math.Abs(v.Y-minY),Math.Abs(v.Y-maxY))<1e-7);
  bool WithinBox(Point[] corners){
   foreach(var q in corners)if(q.X<minX-1e-7||q.X>maxX+1e-7||q.Y<minY-1e-7||q.Y>maxY+1e-7)return false;
   return true;
  }
  var retry=new List<(Point at,Point tangent,double width,int sign,string use,Asset asset)>();
  var tangents=roadSegments.Select(e=>VillaGeometry.Unit(e.B-e.A)).ToArray();
  var gapLimits=roadSegments.Select(e=>-Math.Max(.5,Inset(e.Width,o.VillaRoadOverlap))-.000001).ToArray();
  // Only a winning house retains its envelope. Curb footprints are scratch
  // space for one candidate, owned by this invocation, never by the plan.
  var fullLot=new Point[4];var envelope=new Point[4];
  void Place(Point roadPoint,Point tangent,double nativeWidth,int sign,string use,Asset retryAsset=null){
   o.Cancellation.ThrowIfCancellationRequested();
   o.Observation?.Add("attempted");var a=retryAsset??selected[index++%selected.Count];double width=Spacing(a.Width,roadPoint,0,o),d=Spacing(a.Depth,roadPoint,1,o);
   var outward=new Point(-tangent.Y,tangent.X)*sign;var forward=outward*-1;
   bool streetFront=p.VillaExistingRoadsOnly;
   double inset=Inset(nativeWidth,o.VillaRoadOverlap);
   var curbCenter=roadPoint+outward*(nativeWidth/2+frontageSetback+a.Depth/2);
   var center=curbCenter-outward*inset;
   if(streetFront){width=o.VillaGap<0?StreetWidth(a,o):Math.Max(a.Width,width);d=Math.Max(a.Depth,d);}
   VillaGeometry.WriteBox(envelope,center,forward,width,d);
   VillaGeometry.WriteBox(fullLot,center,forward,a.Width,a.Depth);
   // The chosen boundary may lie just behind the sidewalk. Move the whole
   // lot inward only as far as native frontage can still reach the road.
   double setback=0;
   if(streetFront||inset>0){
    while(setback<=Math.Min(7.5,o.VillaFrontageReach+1)&&
          (!InSite(fullLot)||!InSite(envelope))){
     if(lotBoundary==null&&streetFront&&axisBox&&WithinBox(fullLot)&&WithinBox(envelope)){
      if(retryAsset!=null)break;
      retry.Add((roadPoint,tangent,nativeWidth,sign,use,a));
     }
     // Do not step past the original curb when the site ends at the sidewalk.
     if(rectangular&&lotBoundary==null){
      // Moving further along this normal cannot bring an outward corner back.
      foreach(var q in fullLot)if(q.X<minX-.001&&outward.X<=0||q.X>maxX+.001&&outward.X>=0||
       q.Y<minY-.001&&outward.Y<=0||q.Y>maxY+.001&&outward.Y>=0)return;
     }
     double step=setback<inset?Math.Min(.5,inset-setback):.5;
     if(!streetFront&&setback>=inset)return;
     setback+=step;center=inset==0?center+outward*step:curbCenter+outward*(setback-inset);VillaGeometry.WriteBox(envelope,center,forward,width,d);
     VillaGeometry.WriteBox(fullLot,center,forward,a.Width,a.Depth);
    }
    if(setback>Math.Min(7.5,o.VillaFrontageReach+1))return;
   }
   double lx=center.X-a.Width/2,ly=center.Y-a.Depth/2;
   if(candidateCenters.Any(lx,ly,lx,ly,c=>(new Point(c.X-lx,c.Y-ly)).Length<.4&&SiteFrame.Dot(c.PlacementForward.Value,forward)>.999))return;
   // A successful setback loop has already checked both boxes against the site.
   if(lotBoundary==null?((reserved.Count!=0||!streetFront&&inset==0)&&(!ClearShape(envelope)||!ClearShape(fullLot))):
      ((!streetFront&&inset==0&&(!InSite(envelope)||!InSite(fullLot)))||
       (reserved.Count!=0&&(!ClearZones(envelope)||!ClearZones(fullLot))))){o.Observation?.Add("boundaryRejected");return;}
   // Negative house spacing applies between houses. Check every street against the native lot.
   // A flat frontage tangent can cut the neighbouring sample of a curved curb.
   // Road overlap is a maximum. Back off only on the supporting side and check
   // every other street, the full lot and the site again at the new position.
   while(true){
    var bounds=VillaGeometry.BoxBounds(fullLot);
    int hit=-1;
    if(!roadIndex.Any(bounds.X,bounds.Y,bounds.X+bounds.W,bounds.Y+bounds.D,i=>{
     var road=roadBounds[i];
     if(road.X>bounds.X+bounds.W||bounds.X>road.X+road.W||road.Y>bounds.Y+bounds.D||bounds.Y>road.Y+road.D||
        !VillaGeometry.OverlapBoxes(occupied[i],fullLot))return false;
     hit=i;return true;
    }))break;
    var edge=roadSegments[hit];
    if(streetFront||Math.Abs(SiteFrame.Dot(tangent,tangents[hit]))<.94||
       SiteFrame.Dot(VillaGeometry.Nearest(center,edge.A,edge.B)-center,forward)<=0||
       setback>=inset+1){o.Observation?.Add("roadRejected");return;}
    double step=Math.Min(.25,inset+1-setback);
    setback+=step;center=curbCenter+outward*(setback-inset);
    VillaGeometry.WriteBox(fullLot,center,forward,a.Width,a.Depth);
    VillaGeometry.WriteBox(envelope,center,forward,width,d);
    if(!InSite(fullLot)||!InSite(envelope)||reserved.Count!=0&&(!ClearZones(fullLot)||!ClearZones(envelope)))return;
   }
   lx=center.X-a.Width/2;ly=center.Y-a.Depth/2;
   // The supporting street must be internal along the full frontage, not an external approach.
   if(!streetFront&&(!Layout.Inside(roadPoint,poly)||Enumerable.Range(0,poly.Count).Min(i=>(VillaGeometry.Nearest(roadPoint,poly[i],poly[(i+1)%poly.Count])-roadPoint).Length)<nativeWidth/2+2))return;
   // Do not place frontage across a junction or a sharply curving approach.
   var side=new Point(forward.Y,-forward.X);var front=center+forward*(a.Depth/2);
   for(int offset=-1;offset<=1;offset++){
    var target=front+side*(offset*a.Width*.45);var nearby=frontageGrid.At(target);bool supported=false;
    if(nearby!=null)foreach(int id in nearby){
     if(Math.Abs(SiteFrame.Dot(tangents[id],side))<.94)continue;
     var e=roadSegments[id];var delta=VillaGeometry.Nearest(target,e.A,e.B)-target;
     double gap=delta.Length-e.Width/2;
     if(SiteFrame.Dot(delta,forward)>0&&gap>=gapLimits[id]&&gap<=Math.Min(7.9,setback+frontageSetback+2)){supported=true;break;}
    }
    if(!supported){o.Observation?.Add("frontRejected");return;}
   }
   var lot=new Parcel{Kind=0,AssetId=a.Id,X=center.X-a.Width/2,Y=center.Y-a.Depth/2,W=a.Width,D=a.Depth,Homes=a.Homes,PlacementForward=forward,CompactBounds=VillaGeometry.BoxBounds(envelope),PlacementOutline=envelope};
   lot.FloorArea=Math.Min(a.Width*a.Depth,a.GeometryWidth>0&&a.GeometryDepth>0?a.GeometryWidth*a.GeometryDepth:a.Width*a.Depth*.7)*Math.Max(1,Math.Floor(a.Height/3));
   envelope=new Point[4];
   candidateCenters.Add(lot,lot.X-.4,lot.Y-.4,lot.X+.4,lot.Y+.4);
   candidates.Add(lot);if(use=="main")mainCandidates.Add(lot);
  }
  double spacing=selected.Max(a=>p.VillaExistingRoadsOnly?StreetWidth(a,o):Span(a.Width,a.GeometryWidth,o));
  // Curved/perimeter frontage gets priority over the central orthogonal infill.
  foreach(var curve in contour){var points=VillaGeometry.Sample(curve,.5);double travel=0,next=spacing/2;
   for(int i=1;i<points.Count;i++){double length=(points[i]-points[i-1]).Length;while(next<=travel+length){double u=(next-travel)/Math.Max(.0001,length);var at=points[i-1]+(points[i]-points[i-1])*u;var tangent=VillaGeometry.Unit(curve.Tangent((i-1+u)/(points.Count-1)));
     var support=roadSegments[Support(at)];foreach(int sign in new[]{-1,1})Place(at,tangent,support.Width,sign,support.Use);next+=spacing;}travel+=length;}
  }
  foreach(var r in roadSegments.Where(r=>(r.B-r.A).Length>=spacing+12)){
   var tangent=VillaGeometry.Unit(r.B-r.A);if(contour.Any(c=>c.NearBounds((r.A+r.B)*.5)&&(c.At(c.Parameter((r.A+r.B)*.5))-(r.A+r.B)*.5).Length<.1))continue;
   for(double at=8+spacing/2;at<(r.B-r.A).Length-8;at+=spacing)foreach(int sign in o.VillaRows==1?new[]{1}:new[]{-1,1})Place(r.A+tangent*at,tangent,r.Width,sign,r.Use);
  }
  // Fill leftover frontage with shifted candidates; fixed row phase must not
  // strand a whole house-width near intersections or the end of a curve.
  foreach(var curve in contour){
   var pts=VillaGeometry.Sample(curve,1);for(int i=1;i<pts.Count-1;i++){
   var at=pts[i];var tangent=VillaGeometry.Unit(curve.Tangent(i/(double)(pts.Count-1)));
   var nearest=roadSegments[Support(at)];
   if((VillaGeometry.Nearest(at,nearest.A,nearest.B)-at).Length>.1)continue;
   foreach(int sign in new[]{-1,1})Place(at,tangent,nearest.Width,sign,nearest.Use);
  }}
  // Include half-metre positions for fractional clearance even on split roads.
  double frontageStep=p.VillaExistingRoadsOnly&&o.VillaGap<0&&o.VillaGap%1!=0?.5:1;
  // Graph cuts are not frontage ends: inspect short pieces and their endpoints too.
  // Place checks frontage across all adjacent segments and still rejects junction overlap.
  foreach(var r in roadSegments){
   var tangent=VillaGeometry.Unit(r.B-r.A);double length=(r.B-r.A).Length;if(length<.01)continue;
   for(double at=0;at<=length;at+=Math.Min(frontageStep,length))foreach(int sign in o.VillaRows==1?new[]{1}:new[]{-1,1})Place(r.A+tangent*at,tangent,r.Width,sign,r.Use);
  }
  // Compare packing orders rather than locking the first candidate forever.
  // Then replace one obstructing house with two compatible candidates when possible.
  bool Conflict(Parcel a,Parcel b)=>Layout.Overlap(a.CompactBounds,b.CompactBounds)&&VillaGeometry.OverlapBoxes(a.PlacementOutline,b.PlacementOutline);
  o.Observation?.Set("candidates",candidates.Count);o.Observation?.Stage("packing");
  var packed=new List<Parcel>();
  // Give each feasible footprint one turn per round before density infill.
  var representatives=new List<Parcel>();
  if(mixedSizes){
   var queues=candidates.GroupBy(c=>(c.W,c.D)).OrderByDescending(g=>g.Key.W*g.Key.D)
    .Select(g=>g.OrderByDescending(mainCandidates.Contains).Reverse().ToList()).ToList();
   while(queues.Count>1&&representatives.Count<o.VillaMaxBuildings){
    o.Cancellation.ThrowIfCancellationRequested();
    foreach(var queue in queues){
     while(queue.Count>0){
      int last=queue.Count-1;var lot=queue[last];queue.RemoveAt(last);if(representatives.Any(q=>Conflict(lot,q)))continue;
      representatives.Add(lot);break;
     }
     if(representatives.Count>=o.VillaMaxBuildings)break;
    }
    // Reserve one representative per size, then let compact rows compete for the remaining frontage.
    if(p.VillaExistingRoadsOnly&&o.VillaGap<0)break;
    queues.RemoveAll(queue=>queue.Count==0);
   }
  }
  var orders=new List<IEnumerable<Parcel>>{candidates,candidates.AsEnumerable().Reverse(),candidates.OrderBy(c=>c.X),candidates.OrderBy(c=>c.Y),candidates.OrderByDescending(c=>c.X),candidates.OrderByDescending(c=>c.Y)};
  if(o.Variation!=null){
   // Replace two existing sweeps, keeping each frontage in uninterrupted order.
   var fresh=new List<Parcel>();var rest=new List<Parcel>();
   foreach(var c in candidates)(o.Variation.Fresh(c)?fresh:rest).Add(c);
   orders[4]=fresh.Concat(rest);
   orders[5]=fresh.AsEnumerable().Reverse().Concat(rest.AsEnumerable().Reverse());
  }
  // Keep corners available to the longest continuous frontage. Split a road
  // side into independent runs across junctions and gaps in candidate coverage.
  (double,double,double) RowKey(Parcel lot){
   var f=lot.PlacementForward.Value;var center=new Point(lot.X+lot.W/2,lot.Y+lot.D/2);
   return (Math.Round(f.X,5),Math.Round(f.Y,5),Math.Round(SiteFrame.Dot(center,f)+lot.D/2,2));
  }
  double Along(Parcel lot){var f=lot.PlacementForward.Value;return (lot.X+lot.W/2)*f.Y-(lot.Y+lot.D/2)*f.X;}
  double PackedWidth(Parcel lot)=>(lot.PlacementOutline[1]-lot.PlacementOutline[0]).Length;
  bool prioritizeRows=p.VillaExistingRoadsOnly&&o.VillaGap<0;
  if(prioritizeRows){
   var runs=new List<List<Parcel>>();
   foreach(var side in candidates.GroupBy(RowKey)){
    List<Parcel> run=null;Parcel previous=null;
    foreach(var c in side.OrderBy(Along)){
     if(previous==null||Along(c)-Along(previous)>(PackedWidth(c)+PackedWidth(previous))*.5+2){
      run=new List<Parcel>();runs.Add(run);
     }
     run.Add(c);previous=c;
    }
   }
   var longest=runs.OrderByDescending(run=>Along(run[run.Count-1])-Along(run[0])+PackedWidth(run[0])).ToList();
   orders.Insert(0,longest.SelectMany(run=>run));
   orders.Insert(1,longest.SelectMany(run=>run.AsEnumerable().Reverse()));
  }
  int RowScore(List<Parcel> lots){
   int score=0;
   foreach(var side in lots.GroupBy(RowKey)){
    Parcel previous=null;int chain=0;
    foreach(var c in side.OrderBy(Along)){
     if(previous!=null&&Along(c)-Along(previous)<=(PackedWidth(c)+PackedWidth(previous))*.5+2)score+=++chain;
     else chain=0;
     previous=c;
    }
   }
   return score;
  }
  int bestMain=-1,bestRowScore=-1;double bestVariation=double.NegativeInfinity;
  foreach(var order in orders){
   var trial=new List<Parcel>(representatives);
   var grid=new SpatialLookup<Parcel>(24);
   void Index(Parcel c){var b=c.CompactBounds;grid.Add(c,b.X,b.Y,b.X+b.W,b.Y+b.D);}
   foreach(var c in trial)Index(c);
   Parcel checking=null;
   Predicate<Parcel> overlaps=q=>Conflict(checking,q);
   foreach(var c in mainCandidates.Count==0?order:order.OrderByDescending(mainCandidates.Contains)){
    if(trial.Count>=o.VillaMaxBuildings)break;
    var b=c.CompactBounds;
    checking=c;
    if(grid.Any(b.X,b.Y,b.X+b.W,b.Y+b.D,overlaps))continue;
    trial.Add(c);Index(c);
   }
   int main=trial.Count(mainCandidates.Contains);
   if(o.Variation!=null){
    double merit=o.Variation.Score(trial);
    if(main<bestMain||main==bestMain&&merit<bestVariation)continue;
    int alignment=prioritizeRows?RowScore(trial):0;
    if(main>bestMain||merit>bestVariation||alignment>bestRowScore){
     packed=trial;bestMain=main;bestVariation=merit;bestRowScore=alignment;
    }
    continue;
   }
   if(main<bestMain||main==bestMain&&trial.Count<packed.Count)continue;
   int score=prioritizeRows?RowScore(trial):0;
   if(main>bestMain||trial.Count>packed.Count||score>bestRowScore){packed=trial;bestMain=main;bestRowScore=score;}
  }
  var protectedLots=new HashSet<Parcel>(representatives);
  if(packed.Count<o.VillaMaxBuildings){
   // A replacement must touch the old lot. Retain original candidate order for ties.
   var possible=new SpatialLookup<int>(20);var active=new SpatialLookup<Parcel>(20);
   var live=new HashSet<Parcel>();
   void Track(Parcel q){var b=q.CompactBounds;active.Add(q,b.X,b.Y,b.X+b.W,b.Y+b.D);live.Add(q);}
   foreach(var q in packed)Track(q);
   for(int k=0;k<candidates.Count;k++){var bounds=candidates[k].CompactBounds;possible.Add(k,bounds.X,bounds.Y,bounds.X+bounds.W,bounds.Y+bounds.D);}
   for(int pass=0;pass<4&&packed.Count<o.VillaMaxBuildings;pass++){
    bool improved=false;foreach(var old in packed.ToArray()){
     if(protectedLots.Contains(old))continue;
     o.Cancellation.ThrowIfCancellationRequested();var area=old.CompactBounds;
     var choices=possible.Within(area.X,area.Y,area.X+area.W,area.Y+area.D).Where(k=>{
      var c=candidates[k];if(ReferenceEquals(c,old)||!Conflict(c,old))return false;
      var box=c.CompactBounds;
      return !active.Any(box.X,box.Y,box.X+box.W,box.Y+box.D,q=>!ReferenceEquals(q,old)&&live.Contains(q)&&Conflict(c,q));
     }).OrderBy(k=>k).Select(k=>candidates[k]).ToArray();
     Parcel a=null,b=null;for(int i=0;i<choices.Length&&a==null;i++)for(int j=i+1;j<choices.Length;j++)if(!Conflict(choices[i],choices[j])&&(!mainCandidates.Contains(old)||mainCandidates.Contains(choices[i])||mainCandidates.Contains(choices[j]))){a=choices[i];b=choices[j];break;}
     if(a==null)continue;live.Remove(old);Track(a);Track(b);packed.Remove(old);packed.Add(a);packed.Add(b);improved=true;if(packed.Count>=o.VillaMaxBuildings)break;
    }if(!improved)break;
   }
  }
  p.Parcels.AddRange(packed);o.Observation?.Set("packed",packed.Count);o.Observation?.Stage("pruning");
  // Merge empty road-enclosed wedges into neighbouring housing blocks. Never
  // remove the through road or a street required by an already placed house.
  List<ConstructionEdge> currentGraph=null;
  for(int pass=0;!p.VillaExistingRoadsOnly&&pass<32;pass++){
   var checkGraph=currentGraph??ConstructionGraph.Create(p);currentGraph=checkGraph;var empty=VillaRoadRules.EmptyBlocks(p,checkGraph);if(empty.Count==0)break;
   bool removed=false;
   var faceEdges=new List<ConstructionEdge>();var faceIndex=new ConstructionGraph.EdgeGrid();
   foreach(var face in empty)for(int i=0;i<face.Count;i++){
    var edge=new ConstructionEdge{A=face[i],B=face[(i+1)%face.Count]};
    faceIndex.Add(faceEdges.Count,edge,.100001);faceEdges.Add(edge);
   }
   var routePairs=routes.Where(r=>r.Points.Count==2).ToArray();
   var pairIndex=new ConstructionGraph.EdgeGrid();
   for(int i=0;i<routePairs.Length;i++){
    var points=routePairs[i].Points;
    pairIndex.Add(i,new ConstructionEdge{A=points[0],B=points[1]},.030001);
   }
   var triedChains=new HashSet<HashSet<PlanRoute>>(HashSet<PlanRoute>.CreateSetComparer());
   foreach(var candidate in routes.Where(r=>r.Use!="main"&&r.Points.Count==2&&(r.Points[1]-r.Points[0]).Length>=.1).OrderByDescending(r=>(r.Points[1]-r.Points[0]).Length).ToArray()){
    var a=p.World(candidate.Points[0]);var b=p.World(candidate.Points[1]);
    var middle=(a+b)*.5;var nearby=faceIndex.At(middle);
    if(nearby==null||!nearby.Any(i=>(VillaGeometry.Nearest(middle,faceEdges[i].A,faceEdges[i].B)-middle).Length<.1))continue;
    var chain=new HashSet<PlanRoute>{candidate};var pending=new List<Point>(candidate.Points);
    for(int cursor=0;cursor<pending.Count;cursor++){var q=pending[cursor];var incident=pairIndex.At(q).Select(i=>routePairs[i]).Where(r=>(r.Points[0]-q).Length<.03||(r.Points[1]-q).Length<.03).ToArray();if(incident.Length!=2)continue;foreach(var r in incident)if(r.Use!="main"&&chain.Add(r))foreach(var v in r.Points)pending.Add(v);}
    if(!triedChains.Add(chain))continue;
    var originalRoutes=routes.ToList();var originalLots=p.Parcels.ToList();
    routes.RemoveAll(r=>chain.Contains(r));
    var next=ConstructionGraph.Create(p);var unsupported=new List<Parcel>();int missing=FrontageNetwork.Missing(p,selected,aisle,frontageSetback,null,unsupported,preparedGraph:next);p.Parcels.RemoveAll(r=>unsupported.Contains(r));
    if(VillaRoadRules.EmptyBlocks(p,next).Count<empty.Count&&(missing==0||FrontageNetwork.Missing(p,selected,aisle,frontageSetback)==0)){currentGraph=unsupported.Count==0?next:null;removed=true;break;}
    routes.Clear();routes.AddRange(originalRoutes);p.Parcels.Clear();p.Parcels.AddRange(originalLots);
   }
   if(!removed)break;
  }
  for(int pass=0;!p.VillaExistingRoadsOnly&&pass<64;pass++){
   var network=currentGraph??ConstructionGraph.Create(p);bool removed=false;
   var leafIndex=new ConstructionGraph.EdgeGrid();
   for(int i=0;i<network.Count;i++)leafIndex.Add(i,network[i],.030001);
   foreach(var r in routes.Where(r=>r.Use!="main"&&r.Points.Count==2).ToArray()){
    var a=p.World(r.Points[0]);var b=p.World(r.Points[1]);
    bool Leaf(Point q){
     if(p.VillaRoots.Any(root=>(root-q).Length<.1))return false;
     var local=leafIndex.At(q);
     return local!=null&&local.Count(i=>(network[i].A-q).Length<.03||(network[i].B-q).Length<.03)==1;
    }
    if(!Leaf(a)&&!Leaf(b))continue;
    // Curve metadata is kept only for supported sampled spans.
    var midpoint=(r.Points[0]+r.Points[1])*.5;
    if(contour.Any(c=>c.NearBounds(midpoint)&&(c.At(c.Parameter(midpoint))-midpoint).Length<.1))continue;
    int at=routes.IndexOf(r);routes.RemoveAt(at);
    var trialGraph=ConstructionGraph.Create(p);
    if(FrontageNetwork.Missing(p,selected,aisle,frontageSetback,preparedGraph:trialGraph)==0){currentGraph=trialGraph;removed=true;break;}routes.Insert(at,r);
   }if(!removed)break;
  }
  o.Observation?.Stage("curves");
  // Reconstruct only surviving Bezier intervals after pruning. Metadata alone
  // must never bridge a removed road span in the native construction output.
  if(!p.VillaExistingRoadsOnly){
  routes.RemoveAll(r=>r.Points.Count==0&&r.Curves?.Count>0);
  var finalEdges=ConstructionGraph.Create(p);
  foreach(var c in contour){var intervals=finalEdges.Where(e=>c.NearBounds(p.Local((e.A+e.B)*.5))&&(c.At(c.Parameter(p.Local(e.A)))-p.Local(e.A)).Length<.08&&(c.At(c.Parameter(p.Local(e.B)))-p.Local(e.B)).Length<.08&&(c.At(c.Parameter(p.Local((e.A+e.B)*.5)))-p.Local((e.A+e.B)*.5)).Length<.08).Select(e=>new{Start=Math.Min(c.Parameter(p.Local(e.A)),c.Parameter(p.Local(e.B))),End=Math.Max(c.Parameter(p.Local(e.A)),c.Parameter(p.Local(e.B))),e.Width,e.Use}).OrderBy(e=>e.Start).ToArray();
   for(int i=0;i<intervals.Length;){var a=intervals[i];double end=a.End;int j=i+1;while(j<intervals.Length&&intervals[j].Use==a.Use&&intervals[j].Start-end<.0001){end=intervals[j].End;j++;}if(end-a.Start>.0001)routes.Add(new PlanRoute{Use=a.Use,Width=a.Width,Curves=new List<PlanBezier>{c.Slice(a.Start,end)}});i=j;}
  }
  }
  var committedEdges=ConstructionGraph.Create(p);
  // A new alley cuts previously packed rows. Reuse validated frontage samples
  // near the cut, keeping the new alley's own houses and other rows fixed.
  void RefillFrontage(){
   var live=new HashSet<Parcel>(p.Parcels.Where(h=>h.Kind==0));
   int capacity=Math.Min(o.VillaMaxBuildings,o.MaxParcels-p.ConstructionRoutes.Count);
   if(live.Count>=capacity)return;
   foreach(var sample in retry)Place(sample.at,sample.tangent,sample.width,sample.sign,sample.use,sample.asset);
   var barriers=new SpatialLookup<Point[]>(32);
   var nearbyCuts=new SpatialLookup<(Point a,Point b,double radius)>(32);
   double reach=selected.Max(a=>a.Width*3+a.Depth);
   foreach(var route in p.ConstructionRoutes){
    var a=route.Points[0];var b=route.Points[1];var axis=VillaGeometry.Unit(b-a);
    var strip=VillaGeometry.Box((a+b)*.5,new Point(-axis.Y,axis.X),(b-a).Length,route.Width-2*Inset(route.Width,o.VillaRoadOverlap));
    var box=VillaGeometry.BoxBounds(strip);
    barriers.Add(strip,box.X,box.Y,box.X+box.W,box.Y+box.D);
    double pad=reach+route.Width/2;
    nearbyCuts.Add((a,b,pad),box.X-pad,box.Y-pad,box.X+box.W+pad,box.Y+box.D+pad);
   }
   Point center=default;
   Predicate<(Point a,Point b,double radius)> close=cut=>(VillaGeometry.Nearest(center,cut.a,cut.b)-center).Length<=cut.radius;
   bool NearCut(Parcel h){
    center=new Point(h.X+h.W/2,h.Y+h.D/2);
    return nearbyCuts.Any(center.X,center.Y,center.X,center.Y,close);
   }
   var occupiedLots=new SpatialLookup<Parcel>(24);
   void Track(Parcel h){var b=h.CompactBounds;occupiedLots.Add(h,b.X,b.Y,b.X+b.W,b.Y+b.D);}
   foreach(var h in live)Track(h);
   var footprint=new Point[4];
   Predicate<Point[]> hitsRoad=strip=>VillaGeometry.OverlapBoxes(strip,footprint);
   Parcel current=null;
   Predicate<Parcel> blockedByLot=h=>live.Contains(h)&&Conflict(current,h);
   // Stable source order resolves ties independently of hash and grid order.
   foreach(var row in candidates.Where(NearCut).GroupBy(RowKey)){
    o.Cancellation.ThrowIfCancellationRequested();
    var old=row.Where(live.Contains).Where(h=>!protectedLots.Contains(h)).ToList();
    foreach(var h in old)live.Remove(h);
    var trial=new List<Parcel>();
    double end=double.NegativeInfinity;
    // Earliest finish maximises the number of non-overlapping intervals on
    // one straight frontage. Signed clearance is already in the envelope.
    foreach(var h in row.OrderBy(q=>Along(q)+PackedWidth(q)*.5)){
     double mid=Along(h),half=PackedWidth(h)*.5;
     if(mid-half<end-.000001)continue;
     var bounds=h.CompactBounds;current=h;
     if(occupiedLots.Any(bounds.X,bounds.Y,bounds.X+bounds.W,bounds.Y+bounds.D,blockedByLot))continue;
     VillaGeometry.WriteBox(footprint,new Point(h.X+h.W/2,h.Y+h.D/2),h.PlacementForward.Value,h.W,h.D);
     double r=(h.W+h.D)/2,x=h.X+h.W/2,y=h.Y+h.D/2;
     if(barriers.Any(x-r,y-r,x+r,y+r,hitsRoad))continue;
     // Row keys are rounded for rotated blocks. Check the actual corners.
     if(trial.Count>0&&Conflict(h,trial[trial.Count-1]))continue;
     trial.Add(h);end=mid+half;
     if(live.Count+trial.Count>=capacity)break;
    }
    foreach(var h in old)live.Add(h);
    if(trial.Count<=old.Count)continue;
    // Keep unrelated homes in place. Only take connected exchanges whose
    // proposed intervals displace fewer originals than they contribute.
    var visited=new HashSet<Parcel>();
    var remove=new List<Parcel>();var add=new List<Parcel>();
    foreach(var seed in trial){
     if(live.Contains(seed)||!visited.Add(seed))continue;
     remove.Clear();add.Clear();add.Add(seed);
     for(int i=0;i<add.Count;i++){
      foreach(var prior in old){
       if(visited.Contains(prior)||!Conflict(prior,add[i]))continue;
       visited.Add(prior);remove.Add(prior);
       foreach(var next in trial)if(!visited.Contains(next)&&Conflict(prior,next)){visited.Add(next);add.Add(next);}
      }
     }
     if(add.Count<=remove.Count||live.Count+add.Count-remove.Count>capacity||
        o.Variation!=null&&o.Variation.Score(add)<o.Variation.Score(remove)||
        add.Count(mainCandidates.Contains)<remove.Count(mainCandidates.Contains))continue;
     foreach(var h in remove){p.Parcels.Remove(h);live.Remove(h);}
     foreach(var h in add){live.Add(h);p.Parcels.Add(h);Track(h);}
    }
    if(live.Count>=capacity)break;
   }
  }
  if(p.VillaExistingRoadsOnly){
   o.Observation?.Stage("blockAlleys");
   VillaBlockAlleys.Add(p,poly,existing,reserved,selected,o,committedEdges);
   if(p.ConstructionRoutes.Count>0){
    o.Observation?.Stage("frontageRefill");
    RefillFrontage();
    committedEdges=ConstructionGraph.Create(p);
   }
  }
  p.VillaEmptyBlocks=p.VillaExistingRoadsOnly?0:VillaRoadRules.EmptyBlocks(p,committedEdges).Count;
  p.Parcels.RemoveAll(r=>r.Kind==1);occupied.Clear();occupied.AddRange(p.Parcels.Where(r=>r.Kind==0).Select(r=>r.PlacementOutline));

  if(p.VillaExistingRoadsOnly){
   foreach(var alley in p.ConstructionRoutes){
    var a=alley.Points[0];var b=alley.Points[1];var axis=VillaGeometry.Unit(b-a);
    var box=VillaGeometry.Box((a+b)*.5,new Point(-axis.Y,axis.X),(b-a).Length,alley.Width);
    var parcel=VillaGeometry.BoxBounds(box,1);parcel.PlacementOutline=box;p.Parcels.Add(parcel);
   }
  }
  else{
  foreach(var edge in committedEdges){var a=p.Local(edge.A);var b=p.Local(edge.B);var t=VillaGeometry.Unit(b-a);var box=VillaGeometry.Box((a+b)*.5,new Point(-t.Y,t.X),(b-a).Length,edge.Width);var parcel=VillaGeometry.BoxBounds(box,1);parcel.PlacementOutline=box;p.Parcels.Add(parcel);occupied.Add(box);}

  }
  if(!p.VillaExistingRoadsOnly){
  if(p.VillaExistingRoadsOnly){occupied.AddRange(roadSegments.Select(r=>{var t=VillaGeometry.Unit(r.B-r.A);return VillaGeometry.Box((r.A+r.B)*.5,new Point(-t.Y,t.X),(r.B-r.A).Length,r.Width);}));occupied.AddRange(p.Parcels.Where(r=>r.Kind==1).Select(r=>r.PlacementOutline));}
  // Coalesce unused cells into strips; existing tree/Grass Sprites integration consumes green parcels.
  o.Observation?.Stage("parks");
   var tiles=new SpatialLookup<int>(16);
   var obstacles=occupied.Select(shape=>VillaGeometry.BoxBounds(shape)).ToArray();
   for(int i=0;i<obstacles.Length;i++){var b=obstacles[i];tiles.Add(i,b.X,b.Y,b.X+b.W,b.Y+b.D);}
   const double cell=4;
   for(double y=y0;y+cell<=y1;y+=cell){
    o.Cancellation.ThrowIfCancellationRequested();double start=double.NaN;
    for(double x=x0;x<=x1;x+=cell){
     var tile=new Parcel{Kind=4,X=x,Y=y,W=cell,D=cell};var corners=tile.Corners;
     bool free=x+cell<=x1&&Clear(tile)&&!tiles.Any(x,y,x+cell,y+cell,i=>{
      var b=obstacles[i];
      return b.X<=x+cell&&b.X+b.W>=x&&b.Y<=y+cell&&b.Y+b.D>=y&&VillaGeometry.OverlapBoxes(occupied[i],corners);
     });
     if(free&&double.IsNaN(start))start=x;
     if(!free&&!double.IsNaN(start)){p.Parcels.Add(new Parcel{Kind=4,X=start,Y=y,W=x-start,D=cell});start=double.NaN;}
    }
   }
   p.GrassPockets.AddRange(p.Parcels.Where(r=>r.Kind==4));
  }
  VillaVariety.Assign(p.Parcels.Where(r=>r.Kind==0).ToList(),selected);
  o.Observation?.Stage("summary");
  p.Homes=p.Parcels.Sum(r=>r.Homes);p.Far=p.Parcels.Sum(r=>r.FloorArea)/p.Area*100;p.RequestedParcels=p.Parcels.Count;p.ParcelLimit=o.MaxParcels;
  if(p.Parcels.Count>o.MaxParcels)throw new PlanLimitException("AP.LimitParcels",p.Parcels.Count,o.MaxParcels);
  p.VillaPedestrianWarnings=0;
  p.Diagnostics="villa connections="+roots.Count+"/"+gates.Count+" local axes="+mains+" gridPieces="+gridPieces;
  p.RequiredAccessFailures=roots.Count==0?1:FrontageNetwork.Missing(p,selected,aisle,frontageSetback,preparedGraph:committedEdges);
  if(p.VillaExistingRoadsOnly){p.Diagnostics+=" existingRoadLength="+p.VillaExistingRoadLength.ToString("F1")+" densityMPerHa="+p.VillaRoadDensity.ToString("F1");}
  return p;
 }
 static bool EdgesClear(IList<Point> a,IList<Point> b){for(int i=0;i<a.Count;i++)for(int j=0;j<b.Count;j++){var p=a[i];var q=a[(i+1)%a.Count];var r=b[j];var s=b[(j+1)%b.Count];if(Layout.Cross(q-p,r-p)*Layout.Cross(q-p,s-p)<-1e-8&&Layout.Cross(s-r,p-r)*Layout.Cross(s-r,q-r)<-1e-8)return false;}return true;}
 static bool NoCross(Parcel r,List<Point> z){foreach(var a in r.Corners)foreach(var b in r.Corners)for(int i=0;i<z.Count;i++){var c=z[i];var d=z[(i+1)%z.Count];if(Layout.Cross(b-a,c-a)*Layout.Cross(b-a,d-a)<-1e-8&&Layout.Cross(d-c,a-c)*Layout.Cross(d-c,b-c)<-1e-8)return false;}return true;}
 static double Distance(Point p,Point a,Point b){var d=b-a;return(p-a-d*Math.Max(0,Math.Min(1,SiteFrame.Dot(p-a,d)/SiteFrame.Dot(d,d)))).Length;}
}
}
