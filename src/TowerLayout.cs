using System;
using System.Linq;
using System.Collections.Generic;
namespace ApartmentPlan {
public static class TowerLayout {
 sealed class Court {public Point Gate,Center,Forward,Side,Anchor;public double W,D;public Point[] Envelope,Stem;}
 public static Plan Generate(IList<Point> boundary,IList<Point> entries,IList<Asset> assets,LayoutOptions o,IList<ManualZone> zones,bool entrancesOnly=false){
  var clock=System.Diagnostics.Stopwatch.StartNew();string stage="validation";long phase=0,attempted=0,boundaryRejected=0,courtRejected=0,frontRejected=0;
  o.Observation?.Stage("validation");
  void Stage(string next){o.Observation?.Stage(next);o.Timing?.Invoke("tower."+stage,clock.ElapsedMilliseconds-phase);stage=next;phase=clock.ElapsedMilliseconds;o.Diagnostic?.Invoke("stage="+stage);}
  o.Diagnostic?.Invoke("begin entries="+entries.Count+" assets="+assets.Count+" zones="+(zones?.Count??0)+" rules="+(o.TowerRules??new TowerRules()).Encode()+" parkingSize="+(o.TowerParking==null?"missing":o.TowerParking.Width+"x"+o.TowerParking.Depth)+" roadWidth="+o.Road+" aisleWidth="+o.ParkingAisle);
  try{
  if(!Layout.Valid(boundary))throw new ArgumentException("InvalidBoundary");if(entries.Count==0)throw new ArgumentException("EntranceFit");if(o.TowerParking==null&&!o.TowerWithoutParking)throw new ArgumentException("AP.Tower.SelectParking");
  var timer=System.Diagnostics.Stopwatch.StartNew();
  var p=SiteFrame.Create(boundary,entries[0]);p.Tower=true;p.TowerAlgorithmVersion=1;p.TowerSurface=o.TowerSurface;p.TowerEntranceSurface=o.TowerEntranceSurface;
  var rules=o.TowerRules??new TowerRules();p.TowerWalkGap=rules["RoadWalkGap"];var poly=boundary.Select(p.Local).ToList();var zonesLocal=(zones??new List<ManualZone>()).Select(z=>z.Points.Select(p.Local).ToArray()).ToList();
  if(p.Area>1000000)throw new PlanLimitException("AP.LimitSiteArea",p.Area,1000000);
  var bounds=VillaGeometry.Bounds(poly);if(Math.Max(bounds.W,bounds.D)>2048)throw new PlanLimitException("AP.LimitSiteExtent",Math.Max(bounds.W,bounds.D),2048);
  var siteBoundary=new TowerBoundary(poly);
  bool Fits(IList<Point> shape)=>siteBoundary.Contains(shape)&&!zonesLocal.Any(z=>VillaGeometry.Overlap(shape,z));
  var courts=new List<Court>();var lots=new List<Parcel>();double width=o.ParkingAisle,radius=rules["RoadRadius"],apron=2*radius;
  PlanRoute Add(IEnumerable<PlanBezier> curves,string use,double w){var r=TowerGeometry.Route(curves,use,w);p.Routes.Add(r);return r;}
  Stage("entranceCourts");
  foreach(var entry in entries){
   var gateWorld=SiteFrame.Nearest(boundary,entry,out var inward);var f=new Point(SiteFrame.Dot(inward,p.Right),SiteFrame.Dot(inward,p.Forward));var side=new Point(f.Y,-f.X);var gate=p.Local(gateWorld);var asset=o.TowerParking;
   if(asset==null){
    // A parking-free gate only needs a road to the first aisle junction.
    double length=rules["EntranceInset"];
    var tip=gate+f*length;
    var driveway=VillaGeometry.Box((gate+tip)*.5,f,o.Road,length);
    if(!Fits(driveway)||courts.Any(q=>VillaGeometry.Overlap(q.Envelope,driveway)))throw new ArgumentException("AP.Tower.EntranceFit");
    // Keep the approach clear, leaving the last half aisle open to the joining road.
    double reserved=Math.Max(.01,length-width/2);
    courts.Add(new Court{Envelope=driveway,Stem=VillaGeometry.Box(gate+f*(reserved/2),f,o.Road,reserved),Anchor=tip});
    if(!entrancesOnly)Add(new[]{TowerGeometry.Line(gate,tip)},"main",o.Road);
    continue;
   }
   // Match the incoming road width; leave enough diagonal length for both fillets.
   // Keep the original parking center whenever the taper fits its existing court.
   double islandWidth=asset.Width;
   double islandDepth=asset.Depth;
   double halfWidth=islandWidth/2+radius,neck=Math.Max(Math.Min(halfWidth-Math.Sqrt(2)*radius*Math.Tan(Math.PI/8)-.5,o.Road/2-o.TowerTurnWidth/2),radius*.5);
   double bottom=-islandDepth/2-(islandWidth/2-neck)-o.TowerTurnWidth/Math.Sqrt(2)-1;
   double shoulder=bottom+halfWidth-neck,outerBottom=bottom-radius,outerTop=islandDepth/2+apron;
   var c=new Court{Gate=gate,Forward=f,Side=side,W=islandWidth,D=islandDepth};c.Center=gate+f*(rules["EntranceInset"]+Math.Max(islandDepth/2+apron,-outerBottom));c.Envelope=VillaGeometry.Box(c.Center+f*((outerBottom+outerTop)/2),f,islandWidth+2*apron,outerTop-outerBottom);c.Stem=VillaGeometry.Box(gate+f*(rules["EntranceInset"]/2),f,o.Road,rules["EntranceInset"]);c.Anchor=c.Center-side*(islandWidth/2+radius);
   if(!Fits(c.Envelope)||courts.Any(q=>VillaGeometry.Overlap(q.Envelope,c.Envelope)))throw new ArgumentException("AP.Tower.EntranceFit");courts.Add(c);
   Point At(double x,double y)=>c.Center+side*x+f*y;
   {var lot=new Parcel{Kind=6,AssetId=asset.Id,X=c.Center.X-islandWidth/2,Y=c.Center.Y-islandDepth/2,W=islandWidth,D=islandDepth,PlacementForward=f*-1,PlacementOutline=VillaGeometry.Box(c.Center,f,islandWidth,islandDepth)};lots.Add(lot);p.Parcels.Add(lot);}
   // Counter-clockwise one-way loop; taper only the entrance end at 45 degrees.
   Point[] RingPoints(double offset){double h=halfWidth+offset,n=neck+(Math.Sqrt(2)-1)*offset,b=bottom-offset,t=islandDepth/2+radius+offset,s=shoulder-(Math.Sqrt(2)-1)*offset;
    return new[]{At(-n,b),At(n,b),At(h,s),At(h,t),At(-h,t),At(-h,s)};
   }
   var ring=TowerGeometry.Fillet(RingPoints(0),radius,true);if(ring==null)throw new ArgumentException("AP.Tower.EntranceFit");
   if(entrancesOnly)continue;
   Add(ring,"turnaround",o.TowerTurnWidth);var mouth=At(0,bottom);Add(new[]{TowerGeometry.Line(gate,mouth)},"main",o.Road);
   // Two continuous U-shaped surfaces; no raster fragments and no unsupported hole.
   if(o.TowerEntrancePaving){
    var outer=TowerGeometry.Route(TowerGeometry.Fillet(RingPoints(radius),apron,true),"",0).Points;
    for(int sign=-1;sign<=1;sign+=2){var half=outer.Where(q=>sign*SiteFrame.Dot(q-c.Center,side)>=-.001).ToList();
     var bottomPoint=At(0,outerBottom);var top=At(0,outerTop);
     // Order the outer half by angle, then return along the parking rectangle.
     half=half.OrderBy(q=>Math.Atan2(SiteFrame.Dot(q-c.Center,f),sign*SiteFrame.Dot(q-c.Center,side))).ToList();
     var outline=new List<Point>{bottomPoint};outline.AddRange(half);outline.Add(top);outline.Add(At(0,islandDepth/2));outline.Add(At(sign*islandWidth/2,islandDepth/2));outline.Add(At(sign*islandWidth/2,-islandDepth/2));outline.Add(At(0,-islandDepth/2));p.TowerEntryOutlines.Add(TowerGeometry.SurfaceNodes(outline));
    }
   }
  }
  if(entrancesOnly)return p;
  var selected=assets.Where(a=>a.Id!=o.TowerParking?.Id&&a.Width>0&&a.Depth>0).ToList();if(selected.Count==0)return p;
  double angle=((rules["Angle"]+o.GridRotation)%360)*Math.PI/180;var forward=new Point(Math.Sin(angle),-Math.Cos(angle));var right=new Point(-forward.Y,forward.X);double gap=Math.Max(0,rules["BuildingGap"]-rules["GapTolerance"]),step=rules["PackingStep"];
  bool EscapeFits(Point center,Asset asset,Point[] lot,Point facing,bool boundaryOnly=false){
   var forward=facing;var right=new Point(-facing.Y,facing.X);
   var mid=center+forward*(asset.Depth/2+width/2);double half=Math.Max(1,asset.Width/2-4);
   // Reject boundary-facing dead pockets before packing, not by deleting an
   // apartment after road routing fails. Other apartments remain higher priority.
   if(siteBoundary.Distance(mid)>2*(radius+rules["FrontCurveGap"]+width))return true;
   foreach(var arm in new[]{Tuple.Create(mid,forward),Tuple.Create(mid-right*half,right*-1),Tuple.Create(mid+right*half,right)})foreach(int sign in new[]{-1,1}){
    var turn=arm.Item1+arm.Item2*(radius+rules["FrontCurveGap"]+width);var side=new Point(-arm.Item2.Y,arm.Item2.X)*sign;
    var cs=TowerGeometry.Fillet(new[]{arm.Item1,turn,turn+side*(radius+width)},radius,false);if(cs==null)continue;
    var route=TowerGeometry.Route(cs,"aisle",width);bool clear=true;
    for(int i=1;i<route.Points.Count;i++){var a=route.Points[i-1];var b=route.Points[i];var ribbon=VillaGeometry.Box((a+b)*.5,VillaGeometry.Unit(b-a),width-.02,(b-a).Length);
     if(!(boundaryOnly?siteBoundary.Contains(ribbon):Fits(ribbon))||VillaGeometry.Overlap(ribbon,lot)||!boundaryOnly&&courts.Any(c=>VillaGeometry.Overlap(ribbon,c.Envelope)||VillaGeometry.Overlap(ribbon,c.Stem))){clear=false;break;}}
    if(clear)return true;
   }return false;
  }
  Stage("candidates");
  var candidates=new List<Parcel>();
  for(double y=bounds.Y;y<bounds.Y+bounds.D;y+=step)for(double x=bounds.X;x<bounds.X+bounds.W;x+=step){o.Cancellation.ThrowIfCancellationRequested();foreach(var a in selected){
    attempted++;var center=new Point(x,y);var original=VillaGeometry.Box(center,forward,a.Width,a.Depth);
    if(!Fits(original)||original.Any(q=>siteBoundary.Distance(q)<rules["BuildingBoundary"]-.001)){boundaryRejected++;continue;}
    var originalFront=VillaGeometry.Box(center+forward*(a.Depth/2+width/2),right,width,Math.Max(2,a.Width-8));
    bool boundaryBlocked=!siteBoundary.Contains(originalFront)||!EscapeFits(center,a,original,forward,true);
    var facings=boundaryBlocked&&rules["BoundaryTurn"]>0?new[]{right,right*-1}:new[]{forward};
    // Keep the shared bearing unless the original front has no boundary escape.
    // Then try both quarter-turns at exactly the same center, preferring more room.
    foreach(var facing in facings.Length==1?(IEnumerable<Point>)facings:facings.OrderByDescending(f=>siteBoundary.Distance(center+f*(a.Depth/2+width/2)))){
     bool rotated=facings.Length>1;var lateral=new Point(-facing.Y,facing.X);var shape=rotated?VillaGeometry.Box(center,facing,a.Width,a.Depth):original;
     if(rotated&&(!Fits(shape)||shape.Any(q=>siteBoundary.Distance(q)<rules["BuildingBoundary"]-.001))||courts.Any(c=>TowerGeometry.Distance(shape,c.Envelope)<gap||VillaGeometry.Overlap(shape,c.Envelope)||VillaGeometry.Overlap(shape,c.Stem))){courtRejected++;continue;}
     var access=center+facing*(a.Depth/2+width/2);var front=rotated?VillaGeometry.Box(access,lateral,width,Math.Max(2,a.Width-8)):originalFront;
     if(!Fits(front)||courts.Any(c=>VillaGeometry.Overlap(front,c.Envelope)||VillaGeometry.Overlap(front,c.Stem))||!EscapeFits(center,a,shape,facing)){frontRejected++;continue;}
     candidates.Add(new Parcel{Kind=0,AssetId=a.Id,X=x-a.Width/2,Y=y-a.Depth/2,W=a.Width,D=a.Depth,Homes=a.Homes,FloorArea=(a.Footprint>0?a.Footprint:a.Width*a.Depth*o.FootprintRatio)*Math.Max(1,a.Height/o.FloorHeight),PlacementForward=facing,PlacementOutline=shape,Access=center+facing*(a.Depth/2),AccessEstimated=false});
    }
   }}
  o.Diagnostic?.Invoke("candidates accepted="+candidates.Count+" attempted="+attempted+" boundaryOrZone="+boundaryRejected+" facingOrCourt="+courtRejected+" frontOrEscape="+frontRejected);
  o.Observation?.Set("candidates",candidates.Count);Stage("packing");
  var packings=new List<List<Parcel>>();var packingKeys=new HashSet<string>();
  var candidateIndex=candidates.Select((q,i)=>new{q,i}).ToDictionary(x=>x.q,x=>x.i);
  // Every candidate is either on the shared bearing or a quarter-turn
  // from it. In that frame both footprints are axis-aligned rectangles.
  var lotBounds=candidates.ToDictionary(q=>q,q=>VillaGeometry.Bounds(q.PlacementOutline.Select(point=>new Point(SiteFrame.Dot(point,right),SiteFrame.Dot(point,forward))).ToArray()));
  bool TooClose(Parcel first,Parcel second){
   var a=lotBounds[first];var b=lotBounds[second];
   double dx=Math.Max(0,Math.Max(a.X-b.X-b.W,b.X-a.X-a.W));
   double dy=Math.Max(0,Math.Max(a.Y-b.Y-b.D,b.Y-a.Y-a.D));
   double threshold=gap-.001;
   if(threshold<=0)return a.X<b.X+b.W-.001&&b.X<a.X+a.W-.001&&a.Y<b.Y+b.D-.001&&b.Y<a.Y+a.D-.001;
   double delta=dx*dx+dy*dy-threshold*threshold;
   if(Math.Abs(delta)>1e-7)return delta<0;
   return TowerGeometry.Distance(first.PlacementOutline,second.PlacementOutline)<threshold;
  }
  var candidateGroups=candidates.GroupBy(q=>q.AssetId).OrderBy(g=>g.Key,StringComparer.Ordinal).ToList();
  // Select the least-used feasible asset, then its next spatial candidate.
  // Rejected candidates never become feasible as the packing only grows, so
  // each queue is consumed once per sweep instead of rescanning the full list.
  for(int sweep=0;sweep<16;sweep++){
   o.Cancellation.ThrowIfCancellationRequested();double a=sweep*Math.PI/8;var axis=new Point(Math.Cos(a),Math.Sin(a));var chosen=new List<Parcel>();var counts=new Dictionary<string,int>();
   var queues=candidateGroups.ToDictionary(g=>g.Key,g=>g.OrderBy(q=>SiteFrame.Dot(new Point(q.X+q.W/2,q.Y+q.D/2),axis)).ToArray());
   var offsets=candidateGroups.ToDictionary(g=>g.Key,g=>0);
   while(chosen.Count<rules["MaxBuildings"]){
    o.Cancellation.ThrowIfCancellationRequested();Parcel next=null;
    foreach(var group in candidateGroups.OrderBy(g=>counts.TryGetValue(g.Key,out var count)?count:0)){
     var queue=queues[group.Key];
     while(offsets[group.Key]<queue.Length){var candidate=queue[offsets[group.Key]++];if(chosen.Any(q=>TooClose(q,candidate)))continue;next=candidate;break;}
     if(next!=null)break;
    }
    if(next==null)break;chosen.Add(next);counts[next.AssetId]=counts.TryGetValue(next.AssetId,out var count)?count+1:1;
   }
   string key=string.Join(",",chosen.Select(q=>candidateIndex[q]).OrderBy(i=>i));if(packingKeys.Add(key))packings.Add(chosen);
  }
  long packingMs=timer.ElapsedMilliseconds;
  List<Parcel> best=null;int routeBase=p.Routes.Count,packingAttempts=0;ArgumentException routingFailure=null;
  // A maximum-count packing is not necessarily road-connectable. Try a bounded
  // set of complete alternatives before considering a connected subset.
  var ranked=packings.OrderByDescending(q=>q.Select(l=>l.AssetId).Distinct().Count());
  var trials=(o.Variation==null?ranked.ThenByDescending(q=>q.Count):ranked.ThenByDescending(q=>o.Variation.Enough(q.Count)).ThenByDescending(o.Variation.Score)).Take(3).ToList();
  var originalTrials=new HashSet<List<Parcel>>(trials);
  var partialBuildings=new List<Parcel>();var partialRoutes=new List<PlanRoute>();
  int oppositeStart=int.MaxValue,reliefAttempts=0;bool triedGateLots=false;
  for(int trial=0;trial<trials.Count;trial++){
   var packing=trials[trial];
   packingAttempts++;best=packing;lots.AddRange(best);p.Parcels.AddRange(best);
   o.Diagnostic?.Invoke("packing attempt="+packingAttempts+" selected="+best.Count+" assetKinds="+best.Select(q=>q.AssetId).Distinct().Count()+" alternatives="+packings.Count);o.Observation?.Set("packed",best.Count);Stage("routing");
   var router=new TowerRouting(p,poly,lots,courts.Select(c=>c.Stem).Concat(zonesLocal).ToList(),right,forward,o,rules,siteBoundary);
   foreach(var court in courts)router.Anchors.Add(!o.TowerWithoutParking&&trial>=oppositeStart?court.Center+court.Side*(court.W/2+radius):court.Anchor);
   void KeepConnected(List<Parcel> connectedBuildings,int count){
    if(count<=partialBuildings.Count)return;
    partialBuildings=connectedBuildings.GetRange(0,count);
    partialRoutes=p.Routes.GetRange(routeBase,p.Routes.Count-routeBase);
   }
   try{router.Build(best,o.TowerWithoutParking?(Action<List<Parcel>,int>)KeepConnected:null);routingFailure=null;break;}
   catch(ArgumentException e) when(e.Message=="AP.Tower.RoutingRetryFit"){
    // Move the repeatedly blocked frontage within the same packing. Keep
    // the asset mix, orientation options, lot count and original spacing.
    if(trial<oppositeStart&&originalTrials.Contains(packing)&&router.FailedFrontages.Count>0){
     var failed=router.FailedFrontages.OrderByDescending(item=>item.Value).First().Key;
     var others=packing.Where(q=>q!=failed).ToList();
     var alternative=candidateGroups.First(g=>g.Key==failed.AssetId)
      .Where(q=>q!=failed&&!others.Any(l=>TooClose(q,l)))
      .OrderBy(q=>(q.Access.Value-failed.Access.Value).Length)
      .FirstOrDefault(q=>(q.Access.Value-failed.Access.Value).Length>=width+radius);
     if(alternative!=null){
      var repaired=packing.Select(q=>q==failed?alternative:q).ToList();
      string key=string.Join(",",repaired.Select(q=>candidateIndex[q]).OrderBy(i=>i));
      if(packingKeys.Add(key))trials.Insert(trial+1,repaired);
     }
    }
    if(trial==trials.Count-1&&oppositeStart==int.MaxValue){
     oppositeStart=trials.Count;if(!o.TowerWithoutParking)trials.Add(trials[0]);
     // Include independent sweep directions after the dense arrangements
     // fail. These are complete packings evaluated with identical rules.
     var tested=new HashSet<Parcel>(originalTrials.SelectMany(q=>q));
     trials.AddRange(packings.Where(q=>!originalTrials.Contains(q))
      .OrderByDescending(q=>q.Select(l=>l.AssetId).Distinct().Count())
      .ThenBy(q=>q.Count(l=>tested.Contains(l))/(double)Math.Max(1,q.Count))
      .ThenByDescending(q=>q.Count).Take(2));
    }
    // After full-density alternatives fail, free one blocked frontage at
    // a time and rebuild the entire network.
    if(trial==trials.Count-1&&(o.TowerWithoutParking||candidateGroups.Count>1)&&packing.Count>1&&reliefAttempts<2){
     var counts=packing.GroupBy(q=>q.AssetId).ToDictionary(g=>g.Key,g=>g.Count());
     var blocked=router.FailedFrontages.Where(item=>counts.TryGetValue(item.Key.AssetId,out var n)&&(o.TowerWithoutParking||n>1))
      .OrderByDescending(item=>item.Value).Select(item=>item.Key).FirstOrDefault();
     if(blocked!=null&&packing.Contains(blocked)){
      trials.Add(packing.Where(q=>q!=blocked).ToList());reliefAttempts++;
     }
    }
    if(o.TowerWithoutParking&&trial==trials.Count-1&&partialBuildings.Count==0&&!triedGateLots){
     // A dense layout can obstruct the first connection in every ordering.
     // Give nearby individual frontages a chance with the obstacles removed.
     triedGateLots=true;
     foreach(var lot in candidates.OrderBy(q=>courts.Min(c=>(c.Anchor-q.Access.Value).Length)).Take(8)){
      if(!trials.Any(t=>t.Count==1&&t[0]==lot))trials.Add(new List<Parcel>{lot});
     }
    }
    routingFailure=e;lots.RemoveAll(q=>best.Contains(q));p.Parcels.RemoveAll(q=>best.Contains(q));p.Routes.RemoveRange(routeBase,p.Routes.Count-routeBase);
   }
  }
  if(routingFailure!=null&&partialBuildings.Count==0)throw routingFailure;
  if(partialBuildings.Count>0&&(routingFailure!=null||partialBuildings.Count>best.Count)){
   if(routingFailure==null){
    lots.RemoveAll(best.Contains);p.Parcels.RemoveAll(best.Contains);p.Routes.RemoveRange(routeBase,p.Routes.Count-routeBase);
   }
   best=partialBuildings;lots.AddRange(best);p.Parcels.AddRange(best);p.Routes.AddRange(partialRoutes);
   p.Diagnostics="parking-free connected buildings="+best.Count;
  }
  if(best==null||best.Count==0)throw new ArgumentException("AP.Tower.ConnectionFit");
  p.Diagnostics+=" packingAttempts="+packingAttempts;
  Stage("frontJoins");TowerFrontJoins.Apply(p,poly,lots,courts.Select(c=>c.Stem).Concat(zonesLocal).ToList(),o,rules,assets);
  // Bake the same junction geometry into the preview before siting walks.
  // Keep the ordered one-way parking loops for entrance and paving consumers.
  var nativeRoads=TowerConstruction.Create(p,zonesLocal,out bool squared);
  if(squared){
   p.Routes.RemoveAll(r=>r.Use=="aisle"||r.Use=="main");
   foreach(var road in nativeRoads.Where(r=>r.Use=="aisle"||r.Use=="main")){
    var c=road.Curve;var local=new PlanBezier{A=p.Local(c.A),B=p.Local(c.B),C=p.Local(c.C),D=p.Local(c.D)};
    p.Routes.Add(TowerGeometry.Route(new[]{local},road.Use,road.Width));
   }
  }
  p.TowerAlgorithmVersion=2;
  Stage("overlayRibbons");
  // Build preview ribbons from the same analytic routes used for native construction.
  foreach(var route in p.Routes){var overlay=route.Curves.SelectMany(c=>VillaGeometry.Sample(c,4)).ToList();for(int i=1;i<overlay.Count;i++){var a=overlay[i-1];var b=overlay[i];if((b-a).Length<.001)continue;var shape=VillaGeometry.Box((a+b)*.5,VillaGeometry.Unit(b-a),route.Width,(b-a).Length);var parcel=VillaGeometry.Bounds(shape,route.Use=="pedestrian"?9:1);parcel.InvisibleRoad=route.Use=="turnaround";parcel.PlacementOutline=shape;p.Parcels.Add(parcel);}}
  long roadsMs=timer.ElapsedMilliseconds-packingMs;
  Stage("walks");
  TowerWalks.Generate(p,poly,lots,zonesLocal,o,rules,right,forward);
  Stage("parks");
  TowerWalks.Parks(p,poly,zonesLocal,o);
  Stage("summary");
  p.Homes=best.Sum(q=>q.Homes);p.Far=best.Sum(q=>q.FloorArea)/p.Area*100;p.RequestedParcels=p.Parcels.Count;p.ParcelLimit=o.MaxParcels;if(p.Parcels.Count>o.MaxParcels)throw new PlanLimitException("AP.LimitParcels",p.Parcels.Count,o.MaxParcels);
  p.Diagnostics+=" timingMs packing="+packingMs+" roads="+roadsMs+" walks="+(timer.ElapsedMilliseconds-packingMs-roadsMs)+" total="+timer.ElapsedMilliseconds;
  p.Diagnostics+=" rotated="+best.Count(q=>SiteFrame.Dot(q.PlacementForward.Value,forward)<.99)+" tower building-first buildings="+best.Count+" entries="+entries.Count+" entry-surfaces="+p.TowerEntryOutlines.Count;o.Diagnostic?.Invoke("result buildings="+best.Count+" routes="+p.Routes.Count+" parcels="+p.Parcels.Count+" accessFailures="+p.RequiredAccessFailures+" summary="+p.Diagnostics);return p;
  }catch(Exception e){o.Diagnostic?.Invoke("failed stage="+stage+" type="+e.GetType().Name+" reason="+e.Message+" attempted="+attempted+" boundaryOrZone="+boundaryRejected+" facingOrCourt="+courtRejected+" frontOrEscape="+frontRejected);throw;}
  finally{o.Observation?.Set("attempted",attempted);o.Observation?.Set("boundaryRejected",boundaryRejected);o.Observation?.Set("courtRejected",courtRejected);o.Observation?.Set("frontRejected",frontRejected);o.Timing?.Invoke("tower."+stage,clock.ElapsedMilliseconds-phase);o.Timing?.Invoke("tower.total",clock.ElapsedMilliseconds);}
 }
}
}

