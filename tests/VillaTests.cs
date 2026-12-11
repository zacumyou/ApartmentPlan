using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Newtonsoft.Json;
using ApartmentPlan;
static class VillaTests {
 public static void ExistingRoads(){
  var boundary=new[]{new Point(0,0),new Point(200,0),new Point(200,160),new Point(0,160)};
  var assets=new[]{new Asset{Id="CSKR test",Width=16,Depth=16,Homes=6,Height=9}};
  PlanRoute Road(Point a,Point b,double width)=>new PlanRoute{Use="aisle",Width=width,Points=new List<Point>{a,b},Curves=new List<PlanBezier>{new PlanBezier{A=a,B=a+(b-a)*(1d/3),C=a+(b-a)*(2d/3),D=b}}};
  if(new LayoutOptions().VillaBoundaryOverflow!=0||VillaGeometry.Overflow(-1)!=0||VillaGeometry.Overflow(4.2)!=4||VillaGeometry.Overflow(.16)!=.2)throw new Exception("Villa overflow settings");
  var relaxed=new VillaGeometry.LotBoundary(boundary,1);
  Point[] Lot(double x,double y)=>VillaGeometry.Box(new Point(x,y),new Point(0,1),16,16);
  if(!relaxed.Fits(Lot(7,20))||relaxed.Fits(Lot(6.9,20))||relaxed.Fits(Lot(7.2,7.2))||!relaxed.Fits(Lot(7.4,7.4)))throw new Exception("Villa overhang must follow actual corner distance");
  var notch=new[]{new Point(0,0),new Point(40,0),new Point(40,40),new Point(22,40),new Point(22,26),new Point(18,26),new Point(18,40),new Point(0,40)};
  if(new VillaGeometry.LotBoundary(notch,1).Fits(Lot(20,31)))throw new Exception("Narrow notch bridged");
  var compact=new LayoutOptions{VillaMesh=true};
  var catalogVilla=new Asset{Width=16,Depth=16,GeometryWidth=15.600000381469727,GeometryDepth=15.6};
  var oversized=new Asset{Width=16,Depth=16,GeometryWidth=20,GeometryDepth=19};
  for(int half=0;half<=12;half++){
   compact.VillaGap=-half*.5;
   if(VillaLayout.StreetWidth(catalogVilla,compact)!=16+compact.VillaGap||
      VillaLayout.StreetWidth(oversized,compact)!=16+compact.VillaGap||
      VillaLayout.StreetWidth(assets[0],compact)!=16+compact.VillaGap)
    throw new Exception("Villa street pitch ignored clearance "+compact.VillaGap);
  }
  var existing=new List<PlanRoute>{Road(new Point(-20,40),new Point(220,40),8),Road(new Point(100,-20),new Point(100,180),12),Road(new Point(-20,120),new Point(220,120),8)};
  // Use the same sampling as the native snapshot, including curves across the boundary.
  foreach(var r in existing)r.Points=VillaGeometry.Sample(r.Curves[0],2);
  var o=new LayoutOptions{Villa=true,VillaExistingRoads=existing,ParkingAisle=8,Road=16};
  var p=Layout.Generate(boundary,new Point[0],assets,o,null,null);
  if(!p.VillaExistingRoadsOnly||p.Parcels.Count(r=>r.Kind==0)<30||p.RequiredAccessFailures!=0)throw new Exception("existing road placement failed: "+p.Diagnostics+" buildings="+p.Parcels.Count+" failures="+p.RequiredAccessFailures);
  var newAlleys=ConstructionCurves.Create(p);
  if(newAlleys.Count==0||newAlleys.Count!=p.ConstructionRoutes.Count||
     newAlleys.Any(c=>!new[]{c.Curve.A,c.Curve.D}.All(q=>existing.Any(r=>r.Curves.Any(v=>(v.At(v.Parameter(q))-q).Length<.02)))))
   throw new Exception("open interior streets should accept only connected new alleys");
  if(p.VillaRoadDensity<=0)throw new Exception("missing density");
  var restored=JsonConvert.DeserializeObject<Plan>(JsonConvert.SerializeObject(p));
  if(ConstructionCurves.Create(restored).Count!=newAlleys.Count)throw new Exception("interior alley routes lost on save");
  Console.WriteLine("PASS open interior streets: buildings="+p.Parcels.Count(r=>r.Kind==0)+" alleys="+newAlleys.Count);
  // A closed city grid owns only its three added alleys after a save/load.
  var grid=new[]{new Point(0,0),new Point(240,0),new Point(240,144),new Point(0,144)};
  var gridRoads=new List<PlanRoute>();
  for(int i=0;i<grid.Length;i++){
   var a=grid[i];var b=grid[(i+1)%grid.Length];var t=VillaGeometry.Unit(b-a);var outside=new Point(t.Y,-t.X)*8;
   gridRoads.Add(Road(a+outside-t*10,b+outside+t*10,14));
  }
  foreach(double x in new[]{80d,160d})gridRoads.Add(Road(new Point(x,-13),new Point(x,157),8));
  foreach(var r in gridRoads)r.Points=VillaGeometry.Sample(r.Curves[0],2);
  var gridOptions=new LayoutOptions{Villa=true,VillaExistingRoads=gridRoads,ParkingAisle=8,Road=16};
  var blockPlan=Layout.Generate(grid,new[]{new Point(120,0)},assets,gridOptions,null,null);
  var savedGrid=JsonConvert.DeserializeObject<Plan>(JsonConvert.SerializeObject(blockPlan));
  if(blockPlan.RequiredAccessFailures!=0||savedGrid.ReferenceStreetsOnly()||ConstructionCurves.Create(savedGrid).Count!=3||
    savedGrid.Parcels.Count(r=>r.Kind==0)!=108)throw new Exception("Block alley construction or roundtrip failed: "+blockPlan.Diagnostics);
  var homes=blockPlan.Parcels.Where(h=>h.Kind==0).ToList();
  for(int i=0;i<homes.Count;i++)for(int j=0;j<i;j++)
   if(VillaGeometry.OverlapBoxes(homes[i].PlacementOutline,homes[j].PlacementOutline))throw new Exception("Refill overlapped another building");
  foreach(var route in blockPlan.ConstructionRoutes){
   var a=route.Points.First();var b=route.Points.Last();var t=VillaGeometry.Unit(b-a);
   var strip=VillaGeometry.Box((a+b)*.5,new Point(-t.Y,t.X),(b-a).Length,route.Width);
   if(homes.Any(h=>VillaGeometry.OverlapBoxes(strip,h.PlacementOutline)))throw new Exception("Refill crossed alley");
  }
  Console.WriteLine("PASS block alley refill, 108 homes, 3 alleys, no overlaps or missing access");
  Point RotateGrid(Point q){double angle=37*Math.PI/180;return new Point(320+Math.Cos(angle)*q.X-Math.Sin(angle)*q.Y,-180+Math.Sin(angle)*q.X+Math.Cos(angle)*q.Y);}
  var rotatedRoads=gridRoads.Select(r=>Road(RotateGrid(r.Points.First()),RotateGrid(r.Points.Last()),r.Width)).ToList();
  foreach(var r in rotatedRoads)r.Points=VillaGeometry.Sample(r.Curves[0],2);
  var rotatedGrid=Layout.Generate(grid.Select(RotateGrid).ToList(),new[]{RotateGrid(new Point(120,0))},assets,new LayoutOptions{Villa=true,VillaExistingRoads=rotatedRoads,ParkingAisle=8,Road=16},null,null);
  if(rotatedGrid.RequiredAccessFailures!=0||rotatedGrid.Parcels.Count(h=>h.Kind==0)!=108||rotatedGrid.ConstructionRoutes.Count!=3)throw new Exception("Rotated block refill failed");
  gridOptions.VillaMaxBuildings=106;
  var limited=Layout.Generate(grid,new[]{new Point(120,0)},assets,gridOptions,null,null);
  if(limited.RequiredAccessFailures!=0||limited.Parcels.Count(h=>h.Kind==0)>106)throw new Exception("Refill exceeded building limit");
  var gates=new List<VillaConnection>{new VillaConnection{Boundary=new Point(100,0),Road=new Point(100,-8),Tangent=new Point(1,0),Manual=true}};
  o=new LayoutOptions{Villa=true,VillaCentralRoad=false,VillaConnections=gates,ParkingAisle=8,Road=16};
  var alley=Layout.Generate(boundary,new[]{gates[0].Boundary},assets,o,null,null);
  if(alley.RequiredAccessFailures!=0||!alley.Parcels.Any(r=>r.Kind==0)||ConstructionCurves.Create(alley).Any(c=>c.Use=="main"))throw new Exception("alley-only failed "+alley.Diagnostics+" failures="+alley.RequiredAccessFailures);
  File.WriteAllText("docs/villa-alley-only-033.json",JsonConvert.SerializeObject(alley));
  Console.WriteLine("PASS alley only: buildings="+alley.Parcels.Count(r=>r.Kind==0)+" mainRoads=0");
  o.VillaExistingRoads=new List<PlanRoute>{Road(new Point(-20,-8),new Point(220,-8),8)};
  var outer=Layout.Generate(boundary,new[]{gates[0].Boundary},assets,o,null,null);if(outer.VillaExistingRoadsOnly)throw new Exception("external road mistaken for interior");
  Console.WriteLine("PASS external road excluded");
  var block=new[]{new Point(0,0),new Point(112,0),new Point(112,46),new Point(0,46)};
  var streets=new List<PlanRoute>();
  for(int i=0;i<block.Length;i++){
   var a=block[i];var b=block[(i+1)%block.Length];var t=VillaGeometry.Unit(b-a);var offset=new Point(t.Y,-t.X)*9;
   var road=Road(a+offset-t*10,b+offset+t*10,16);road.Points=VillaGeometry.Sample(road.Curves[0],2);streets.Add(road);
  }
  var fronted=Layout.Generate(block,new Point[0],assets,new LayoutOptions{Villa=true,VillaExistingRoads=streets},null,null);
  if(!fronted.VillaExistingRoadsOnly||fronted.Parcels.Count<8||fronted.RequiredAccessFailures!=0||ConstructionCurves.Create(fronted).Count!=0)throw new Exception("Perimeter street frontage failed");
  Console.WriteLine("PASS existing perimeter streets support buildings without new roads");
  var exclude=new ManualZone{Kind=4,Points=new List<Point>{new Point(21,1),new Point(47,1),new Point(47,20),new Point(21,20)}};
  var loose=Layout.Generate(block,new Point[0],assets,new LayoutOptions{Villa=true,VillaExistingRoads=streets,VillaBoundaryOverflow=4},null,new[]{exclude});
  if(loose.RequiredAccessFailures!=0||!loose.Parcels.Any(h=>h.Kind==0))throw new Exception("Relaxed frontage failed");
  foreach(var h in loose.Parcels.Where(h=>h.Kind==0)){
   var footprint=VillaGeometry.Box(new Point(h.X+h.W/2,h.Y+h.D/2),h.PlacementForward.Value,h.W,h.D).Select(loose.World).ToArray();
   if(VillaGeometry.Overlap(footprint,exclude.Points))throw new Exception("Relaxation crossed reservation");
  }
  Console.WriteLine("PASS villa overhang limits, diagonal corners, notch, reserved area and frontage");
  o.VillaCentralRoad=true;o.VillaExistingRoads.Clear();
  var single=Layout.Generate(boundary,new[]{gates[0].Boundary},assets,o,null,null);
  if(single.RequiredAccessFailures!=0||single.VillaThrough||!single.Parcels.Any(r=>r.Kind==0))throw new Exception("single entrance fallback blocked");
  Console.WriteLine("PASS single entrance without through road");
  var bend=new PlanBezier{A=new Point(-20,70),B=new Point(60,70),C=new Point(140,110),D=new Point(220,110)};
  o.VillaExistingRoads=new List<PlanRoute>{new PlanRoute{Use="aisle",Width=8,Curves=new List<PlanBezier>{bend},Points=VillaGeometry.Sample(bend,2)}};
  var curved=Layout.Generate(boundary,new Point[0],assets,o,null,null);
  if(!curved.VillaExistingRoadsOnly||curved.Parcels.Count<10||curved.RequiredAccessFailures!=0||ConstructionCurves.Create(curved).Count!=0)throw new Exception("curved existing road failed");
  Console.WriteLine("PASS existing curved road: buildings="+curved.Parcels.Count);

 }
 public static void Sketch(){
  Point P(double x,double y)=>new Point((x-137)*(360d/325),(619-y)*(360d/325));
  var boundary=new[]{P(137,619),P(462,619),P(480,568),P(509,517),P(545,475),P(579,443),P(290,121),P(181,207),P(160,235),P(146,270),P(138,310)};
  var gates=new List<VillaConnection>{
   new VillaConnection{Boundary=P(295,127),Road=P(289,101),Junction=true},
   new VillaConnection{Boundary=P(573,448),Road=P(596,445),Junction=true},
   new VillaConnection{Boundary=P(142,619),Road=P(123,633),Junction=true},
   new VillaConnection{Boundary=P(458,619),Road=P(473,633),Junction=true},
   new VillaConnection{Boundary=P(137,420),Road=P(123,420)},
   new VillaConnection{Boundary=P(300,619),Road=P(300,633)},
   new VillaConnection{Boundary=P(430,277),Road=P(442,277)},
   new VillaConnection{Boundary=P(480,568),Road=P(492,578),Tangent=new Point(29,52)}};
  foreach(var gate in gates){gate.Tangent=new Point(1,0);if(gate.Junction)gate.Arms=new List<Point>{new Point(1,0),new Point(-1,0),new Point(0,1),new Point(0,-1)};}
  gates[0].Arms=new List<Point>{new Point(307,-344),new Point(-307,344),new Point(121,99),new Point(-121,-99)};
  gates[1].Arms=new List<Point>{new Point(-307,344),new Point(307,-344),new Point(88,57),new Point(-41,-38)};
  gates[3].Arms=new List<Point>{new Point(-1,0),new Point(0,-1),new Point(19,55)};
  gates[7].Tangent=new Point(29,52);gates[4].Tangent=new Point(0,1);gates[6].Tangent=VillaGeometry.Unit(new Point(289,-322));
  var sides=VillaGeometry.BoundarySides(boundary);var middle=new List<VillaConnection>();
  foreach(var side in sides){var q=VillaGeometry.ChainMidpoint(side);int k=Enumerable.Range(1,side.Count-1).OrderBy(i=>(VillaGeometry.Nearest(q,side[i-1],side[i])-q).Length).First();var tangent=VillaGeometry.Unit(side[k]-side[k-1]);var outward=new Point(tangent.Y,-tangent.X);middle.Add(new VillaConnection{Boundary=q,Road=q+outward*14,Tangent=tangent});}
  gates.RemoveRange(4,gates.Count-4);gates.AddRange(middle);
  var assets=new[]{new Asset{Id="CSKR test 2x2",Width=16,Depth=16,GeometryWidth=11,GeometryDepth=12,Height=9,Homes=6}};
  var options=new LayoutOptions{Villa=true,VillaMesh=true,VillaConnections=gates,ParkingAisle=8,Road=16};
  var plan=Layout.Generate(boundary,new[]{gates[0].Boundary},assets,options,null,null);
  var courses=ConstructionCurves.Create(plan);
  if(Math.Abs((boundary[1]-boundary[0]).Length-360)>.001)throw new Exception("sketch bottom edge is not 360m");
  if(plan.VillaRoots.Count(root=>courses.Any(c=>c.Use=="main"&&((c.Curve.A-root).Length<.1||(c.Curve.D-root).Length<.1)))<4)throw new Exception("two arterial axes missing");
  if(!plan.VillaThrough||plan.VillaEmptyBlocks!=0||VillaRoadRules.EmptyBlocks(plan,ConstructionGraph.Create(plan)).Count!=0)throw new Exception("through road / empty block invariant failed");
  foreach(var gate in gates){var attached=courses.Where(e=>(e.Curve.A-gate.Road).Length<.1||(e.Curve.D-gate.Road).Length<.1).ToArray();
   if(gate.Junction&&attached.Length!=0)throw new Exception("blocked intersection received another branch");
   foreach(var e in attached){var direction=VillaGeometry.Unit((e.Curve.A-gate.Road).Length<.1?e.Curve.Tangent(0):e.Curve.Tangent(1)*-1);if(!VillaGeometry.Approaches(gate).Any(a=>SiteFrame.Dot(a,direction)>.99999))throw new Exception("diagonal external approach");}
  }
  if(!courses.Any(e=>e.Use=="main"&&e.Curved))throw new Exception("arterial Bezier lost");
  if(!courses.Any(e=>e.Curved))throw new Exception("curved roads not preserved into native courses");
  if(!plan.Parcels.Any(r=>r.Kind==0&&r.PlacementForward.HasValue&&Math.Abs(r.PlacementForward.Value.X)>.1&&Math.Abs(r.PlacementForward.Value.Y)>.1))throw new Exception("houses not rotated with contour");
  var details=new List<string>();int missing=FrontageNetwork.Missing(plan,assets,8,1,details);if(missing!=0)throw new Exception("sketch frontage failed");
  var folder=Directory.Exists("docs")?"docs":"ApartmentPlan/docs";
  File.WriteAllText(folder+"/villa-user-sketch.json",JsonConvert.SerializeObject(new{plan,gates,options,missing,details,courses,emptyBlocks=VillaRoadRules.EmptyBlocks(plan,ConstructionGraph.Create(plan))}));
  Console.WriteLine("buildings="+plan.Parcels.Count(p=>p.Kind==0)+" area="+plan.Area+" missingFrontage="+missing+" accessFailures="+plan.RequiredAccessFailures+" "+plan.Diagnostics);
 }
 public static void EntranceJunction(){
  var street=new ConstructionEdge{A=new Point(-20,10),B=new Point(20,10),Width=8,Use="aisle"};
  var path=new List<Point>{new Point(0,-10),new Point(0,16),new Point(1,22),new Point(1,10)};
  if(!VillaRoadRules.TrimEntrance(path,new[]{street})||path.Count!=2||(path.Last()-new Point(0,10)).Length>.001)throw new Exception("Entrance overshot first crossing");
  var plan=new Plan{Villa=true,Right=new Point(1,0),Forward=new Point(0,1)};
  plan.Routes.Add(new PlanRoute{Use="aisle",Width=8,Points=new List<Point>{street.A,street.B}});
  plan.Routes.Add(new PlanRoute{Use="aisle",Width=8,Points=path});
  var edges=ConstructionGraph.Create(plan);
  if(edges.Count!=3||edges.Count(e=>(e.A-path.Last()).Length<.001||(e.B-path.Last()).Length<.001)!=3)throw new Exception("Expected shared T node");
  var split=new[]{new ConstructionEdge{A=new Point(-10,22),B=new Point(0,22)},new ConstructionEdge{A=new Point(0,22),B=new Point(10,22)}};
  if(!VillaRoadRules.StraightEntrance(new Point(0,0),new Point(0,1),32,split,out var end)||Math.Abs(end.Y-22)>.001)throw new Exception("split crossing missed");
  if(VillaRoadRules.StraightEntrance(new Point(0,0),new Point(0,1),20,split,out _))throw new Exception("extended beyond reach");
  if(!VillaRoadRules.StraightEntrance(new Point(0,0),new Point(0,1),32,split.Append(street).ToList(),out end)||Math.Abs(end.Y-10)>.001)throw new Exception("skipped first crossing");
  var fold=new List<Point>{new Point(0,0),new Point(0,20),new Point(1,2)};
  if(VillaRoadRules.TrimEntrance(fold,Array.Empty<ConstructionEdge>()))throw new Exception("Accepted overlapping hairpin");
  // Formerly took two turns of more than 130 degrees to reach the first cross street.
  var site=new[]{new Point(0,0),new Point(160,0),new Point(160,142),new Point(0,160)};
  var gate=new VillaConnection{Boundary=new Point(94,0),Road=new Point(94.8,-8),Tangent=new Point(1,.1),Manual=true};
  foreach(double width in new[]{4d,8d}){
   var options=new LayoutOptions{Villa=true,VillaMesh=true,VillaCentralRoad=false,VillaFollowBoundary=true,VillaConnections=new List<VillaConnection>{gate},ParkingAisle=width,Road=16,VillaRows=2,VillaBoundary=2};
   var layout=Layout.Generate(site,new[]{gate.Boundary},new[]{new Asset{Id="CSKR test",Width=16,Depth=16,Homes=4,Height=12}},options,null,null);
   var built=ConstructionCurves.Create(layout);
   if(layout.RequiredAccessFailures!=0||built.Count==0||built.Any(e=>Math.Abs(e.Width-width)>.001))throw new Exception("Villa alley width mismatch");
   var entrance=built.Single(e=>(e.Curve.A-gate.Road).Length<.01||(e.Curve.D-gate.Road).Length<.01);
   var delta=entrance.Curve.D-entrance.Curve.A;
   if(delta.Length<26||Math.Abs(SiteFrame.Dot(delta,gate.Tangent))>.01)throw new Exception("Unexpected entrance dogleg");
  }
  Console.WriteLine(JsonConvert.SerializeObject(edges));
 }
 static void InteriorStreetChords(){
  var site=new[]{new Point(0,30),new Point(9,11),new Point(30,0),new Point(240,0),new Point(240,160),new Point(0,160)};
  var allowed=VillaGeometry.BoundaryGrid(site,20,40,12,14,8);
  var reserved=VillaGeometry.BoundaryGrid(site,20,40,12,14,8,0,(a,b,w)=>false);
  if(allowed.Count!=reserved.Count)throw new Exception("Straightening changed grid divisions");
  int straightened=0,retainedBends=0;
  for(int i=0;i<allowed.Count;i+=12){
   var a=reserved[i].A;var b=reserved[i+11].D;
   if((allowed[i].A-a).Length>.001||(allowed[i+11].D-b).Length>.001)throw new Exception("Street lost its perimeter connection");
   double Bend(List<PlanBezier> roads)=>roads.Skip(i).Take(12).SelectMany(c=>new[]{c.A,c.B,c.C,c.D}).Max(q=>(VillaGeometry.Nearest(q,a,b)-q).Length);
   if(Bend(reserved)<.1)continue;
   if(Bend(allowed)<.001)straightened++;else retainedBends++;
  }
  if(straightened==0||retainedBends==0)throw new Exception("Expected a straight internal street and a curved boundary street");
 }
 public static void Run(){
  InteriorStreetChords();
  var boundary=new[]{new Point(0,0),new Point(220,0),new Point(220,280),new Point(0,280)};
  var assets=new[]{new Asset{Id="CSKR test 2x2",Width=16,Depth=16,GeometryWidth=11,GeometryDepth=12,Height=9,Homes=6}};
  var gates=new List<VillaConnection>{new VillaConnection{Tangent=new Point(1,0),Arms=new List<Point>{new Point(1,0),new Point(-1,0),new Point(0,-1)},Boundary=new Point(55,0),Road=new Point(55,-8),Junction=true},new VillaConnection{Tangent=new Point(1,0),Boundary=new Point(165,280),Road=new Point(165,288)},new VillaConnection{Boundary=new Point(220,140),Road=new Point(228,140),Disabled=true}};
  Plan Make(bool mesh)=>Layout.Generate(boundary,new[]{gates[0].Boundary},assets,new LayoutOptions{Villa=true,VillaMesh=mesh,VillaConnections=gates,ParkingAisle=8,Road=16},null,null);
  var before=Make(false);var after=Make(true);
  foreach(var p in new[]{before,after}){
   var lots=p.Parcels.Where(r=>r.Kind==0).ToArray();if(lots.Length<10||p.RequiredAccessFailures>0)throw new Exception("villa generation/access failed: "+p.Diagnostics+" through="+p.VillaThrough+" empty="+p.VillaEmptyBlocks);
   for(int i=0;i<lots.Length;i++)for(int j=0;j<i;j++)if(VillaGeometry.Overlap(lots[i].PlacementOutline,lots[j].PlacementOutline))throw new Exception("compact envelopes overlap");
   var details=new List<string>();int missing=FrontageNetwork.Missing(p,assets,8,1,details);if(missing>0)Console.WriteLine(string.Join("\n",details));if(missing>0)throw new Exception("villa frontage missing "+missing);
   if(ConstructionGraph.Create(p).Any(e=>(e.A-gates[2].Road).Length<.1||(e.B-gates[2].Road).Length<.1))throw new Exception("excluded connection built");
  }
  if(after.Parcels.Count(r=>r.Kind==0)<=before.Parcels.Count(r=>r.Kind==0))throw new Exception("random spacing did not increase density");
  // Concave boundary, unavailable geometry and all connections excluded.
  var concave=new[]{new Point(0,0),new Point(220,0),new Point(220,180),new Point(120,180),new Point(120,280),new Point(0,280)};
  var c=Layout.Generate(concave,new[]{gates[0].Boundary},assets,new LayoutOptions{Villa=true,VillaConnections=new List<VillaConnection>{gates[0]},ParkingAisle=8,Road=16},null,null);
  // 0.1.33 allows a single entrance; through-route absence is not an access failure.
  if(c.VillaThrough||c.RequiredAccessFailures!=0)throw new Exception("single entrance frontage or through classification");
  if(c.Parcels.Where(r=>r.Kind==0).Any(r=>!VillaGeometry.Inside(r.PlacementOutline,c.Boundary.Select(c.Local).ToList())))throw new Exception("concave lot escape");
  var none=Layout.Generate(boundary,new[]{gates[0].Boundary},assets,new LayoutOptions{Villa=true,VillaConnections=new List<VillaConnection>()},null,null);
  if(none.RequiredAccessFailures==0||none.Parcels.Any(r=>r.Kind==0))throw new Exception("no approved connection accepted");
  var options=new LayoutOptions();
  if(VillaLayout.Span(16,0,options)!=VillaLayout.Span(16,100,options))throw new Exception("geometry still affects spacing");
  var spans=Enumerable.Range(0,100).Select(i=>VillaLayout.Spacing(16,new Point(i,7),0,options)).ToArray();
  if(spans.Any(v=>v<13||v>14)||spans.Distinct().Count()<90)throw new Exception("random compression range");
  if(VillaLayout.Spacing(16,new Point(1,7),0,options)!=VillaLayout.Spacing(16,new Point(1,7),0,options))throw new Exception("unstable spacing");
  if(VillaLayout.Candidate(new Asset{Id="CSKR Rural",Width=16,Depth=16,Homes=6})||!VillaLayout.Excluded(new Asset{Id="CS KR",Name="rUrAl"}))throw new Exception("Rural filter failed");
  var data=new PlanEditData{Boundary=boundary.ToList(),Entrances=new List<Point>{gates[0].Boundary},Draft=after,VillaConnections=gates,Settings=new Dictionary<string,object>{{"PlanMode",1}}};var restored=PlanEditCodec.Decode(PlanEditCodec.Encode(data));
  if(!restored.Draft.Villa||!restored.VillaConnections[2].Disabled||!restored.Draft.Parcels.First(r=>r.Kind==0).PlacementForward.HasValue)throw new Exception("villa save roundtrip");
  var folder=Directory.Exists("docs")?"docs":"ApartmentPlan/docs";File.WriteAllText(folder+"/villa-comparison.json",JsonConvert.SerializeObject(new{before,after,gates}));
  Console.WriteLine("PASS villa spacing, frontage, excluded connection, save roundtrip: "+before.Parcels.Count(r=>r.Kind==0)+" -> "+after.Parcels.Count(r=>r.Kind==0)+" buildings");
 }
}
