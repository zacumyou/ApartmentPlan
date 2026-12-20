using System;
using System.Collections.Generic;
using System.Linq;
using ApartmentPlan;
class Program {
 static void CheckSilent(bool yes,string label){if(!yes)throw new Exception(label);}
 static void Check(bool yes,string label){if(!yes)throw new Exception(label);Console.WriteLine("PASS "+label);}
 static void Verify(Plan p){var local=p.Boundary.Select(p.Local).ToList();Check(p.Parcels.All(r=>Layout.Contains(r,local)),"whole parcels contained");for(int i=0;i<p.Parcels.Count;i++)for(int j=i+1;j<p.Parcels.Count;j++)if(Layout.Overlap(p.Parcels[i],p.Parcels[j]))throw new Exception("overlap "+i+" "+j);Check(true,"nonoverlapping zones");Check(Math.Abs(p.Parcels.Where(r=>r.Kind==0).Sum(r=>r.FloorArea)/p.Area*100-p.Far)<.001,"FAR denominator and floor area");Check(p.Parcels.Sum(r=>r.Area)<=p.Area+.01,"area conservation");}
 static bool Touches(Parcel a,Parcel b)=>
  ((Math.Abs(a.X+a.W-b.X)<.01||Math.Abs(b.X+b.W-a.X)<.01)&&Math.Min(a.Y+a.D,b.Y+b.D)-Math.Max(a.Y,b.Y)>.01)||
  ((Math.Abs(a.Y+a.D-b.Y)<.01||Math.Abs(b.Y+b.D-a.Y)<.01)&&Math.Min(a.X+a.W,b.X+b.W)-Math.Max(a.X,b.X)>.01);
 public sealed class ReplayInput {public List<Point> Boundary {get;set;} public List<Point> Entrances {get;set;} public List<Asset> Assets {get;set;} public LayoutOptions Options {get;set;} public List<Parcel> Ramps {get;set;} public List<ManualZone> Zones {get;set;} public List<ManualRoad> Roads {get;set;}}
 static void SurfaceParkingTest(){
 var site=new[]{new Point(0,0),new Point(160,0),new Point(160,275),new Point(0,325)};
 var entries=new[]{new Point(60,0),new Point(120,287.5)};
 var assets=new[]{new Asset{Id="L",Width=40,Depth=12,Height=45,Homes=80},new Asset{Id="S",Width=24,Depth=12,Height=30,Homes=40}};
 Check(Newtonsoft.Json.JsonConvert.DeserializeObject<LayoutOptions>("{}").GenerateSurfaceParking,"old options default to parking enabled");
 foreach(bool enabled in new[]{true,false}){
 var o=new LayoutOptions{GenerateSurfaceParking=enabled,ParkingInOpenSpace=true,ContinuousFrontage=true};
 var roundtrip=Newtonsoft.Json.JsonConvert.DeserializeObject<LayoutOptions>(Newtonsoft.Json.JsonConvert.SerializeObject(o));
 Check(roundtrip.GenerateSurfaceParking==enabled,"parking switch roundtrip");
 var p=Layout.Generate(site,entries,assets,roundtrip,null,null);
 Check(p.Parcels.Any(v=>v.Kind==0),"buildings generated");
 Check(p.Parcels.Any(v=>v.Kind==2)==enabled,"parking generation follows switch including infill");
 Check(p.Parcels.Where(v=>v.Kind==0).All(v=>v.Frontage!=null)&&p.RequiredAccessFailures==0,"building frontage retained");
 if(!enabled)Check(p.Courts.All(c=>c.Parking.Count==0&&c.Capacity==0)&&p.ParkingConnections.Count==0,"no stale parking metadata");
 Verify(p);
 System.IO.Directory.CreateDirectory("docs/parking-0120");
 System.IO.File.WriteAllText("docs/parking-0120/"+(enabled?"on":"off")+".json",Newtonsoft.Json.JsonConvert.SerializeObject(p));
 Console.WriteLine("parking="+enabled+" buildings="+p.Parcels.Count(v=>v.Kind==0)+" bays="+p.Parcels.Count(v=>v.Kind==2));
 }}
 static void BoundaryTransitions(){
  int cases=0;
  foreach(var origin in new[]{new Point(0,0),new Point(120,-48)})
  foreach(var direction in new[]{new Point(1,0),new Point(-1,0),new Point(0,1),new Point(3,4)}){
   var end=origin+direction*20;
   var path=new List<Point>{origin,end};
   foreach(int distance in new[]{-30,-20,-12,-1,1,5,20}){
    var next=end+direction*distance;
    bool expected=distance>0;
    Check(Layout.CanAppend(path,next)==expected,"append collinear step "+distance);
    Check(Layout.ValidOpen(new[]{origin,end,next})==expected,"open path collinear step "+distance);
    cases+=2;
   }
   var perpendicular=new Point(-direction.Y,direction.X);
   Check(Layout.CanAppend(path,end+perpendicular*10),"corner allowed");
   Check(Layout.CanAppend(path,end-direction*4+perpendicular*2),"nonoverlapping sharp turn allowed");
   cases+=2;
  }
  Console.WriteLine("PASS "+cases+" boundary transition checks");
 }
 static void Main(string[] args){if(args.Length>0&&args[0]=="--surface-parking"){SurfaceParkingTest();return;}
 if(args.Length==1&&args[0]=="--entrance-cost"){LayoutSweep.Run(null);return;}
 if(args.Length==2&&args[0]=="--mixed-limits"){LayoutSweep.MixedLimits(args[1]);return;}
 if(args.Length==2&&args[0]=="--tower-gallery"){LayoutSweep.SlabGallery(args[1],tower:true);return;}
 if(args.Length==2&&args[0]=="--slab-gallery"){LayoutSweep.SlabGallery(args[1]);return;}
 if(args.Length==2&&args[0]=="--polygon-limits"){LayoutSweep.PolygonLimits(args[1]);return;}
 if(args.Length==2&&args[0]=="--layout-sweep"){LayoutSweep.Run(args[1]);return;}
 if(args.Length==1&&args[0]=="--workflow"){PlanSystem.VerifyWorkflow();LayoutWorkerTests.Run();BrushCurbTests.Run();RotationTests.Run();return;}
 if(args.Length==1&&args[0]=="--boundary-transitions"){BoundaryTransitions();return;}
 if(args.Length>2&&args[0]=="--issue-replay"){
 var input=Newtonsoft.Json.JsonConvert.DeserializeObject<ReplayInput>(System.IO.File.ReadAllText(args[1]));
 var watch=System.Diagnostics.Stopwatch.StartNew();
 try{var result=Layout.Generate(input.Boundary,input.Entrances,input.Assets,input.Options,input.Ramps,input.Zones,input.Roads);var json=Newtonsoft.Json.JsonConvert.SerializeObject(result);System.IO.File.WriteAllText(args[2],json);Console.WriteLine("ms="+watch.ElapsedMilliseconds+" buildings="+result.Parcels.Count(p=>p.Kind==0)+" hash="+Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(json))));}
 catch(ArgumentException e){Console.WriteLine("ms="+watch.ElapsedMilliseconds+" error="+e.Message+" evidence="+Newtonsoft.Json.JsonConvert.SerializeObject(e.Data));}
 return;}
 if(args.Length>0&&args[0]=="--parking-mask"){
 var random=new Random(617);int checkedHits=0;
 for(int t=0;t<120;t++){
  double cell=t%2==0?2:1.5,x0=-47.3,y0=-91.1,extent=40,gap=12;
  var rows=new List<Parcel>();for(int n=0;n<t%7;n++)rows.Add(new Parcel{X=x0-30+random.NextDouble()*200,Y=y0-30+random.NextDouble()*180,W=1+random.NextDouble()*45,D=1+random.NextDouble()*20});
  var mask=ParkingCandidateMask.Build(rows,80,70,x0,y0,cell,extent,gap);
  for(int y=0;y<70;y++)for(int x=0;x<80;x++)foreach(bool rotate in new[]{false,true}){
   var area=new Parcel{X=x0+x*cell,Y=y0+y*cell,W=rotate?18:40,D=rotate?40:18};
   if(rows.Any(r=>Layout.Overlap(r,area,gap))){checkedHits++;if(!mask[x,y])throw new Exception("Candidate mask lost an exact-overlap candidate");}
  }
 }
 Console.WriteLine("PASS conservative mask / fractional-negative origins / clipped-empty-overlapping rows / rotations: "+checkedHits+" eligible candidates retained");return;}
if(args.Length>0&&args[0]=="--access-evidence"){
 var accessPlan=new Plan{RequiredAccessFailures=30,AccessEvidenceTotal=30};for(int i=0;i<24;i++)accessPlan.AccessEvidence.Add(new Dictionary<string,int>{{"reason",86},{"ordinal",i},{"flags",7},{"edges",3},{"connected",500}});
 var records=PlanDiagnostics.Evidence(accessPlan,out int total);if(total!=31||records.Count!=24||records[0]["reason"]!=80||records[1]["flags"]!=7)throw new Exception("Access evidence cap/count");
 if(Newtonsoft.Json.JsonConvert.SerializeObject(accessPlan).Contains("AccessEvidence"))throw new Exception("Transient evidence serialized");Console.WriteLine("PASS access aggregate retained / 24 cap / 31 total / transient evidence excluded from saved plan");return;}
if(args.Length>0&&args[0]=="--verify-timing-package"){
 using var zip=System.IO.Compression.ZipFile.OpenRead(args[1]);using var stream=zip.GetEntry("ApartmentPlan.dll").Open();using var buffer=new System.IO.MemoryStream();stream.CopyTo(buffer);buffer.Position=0;
 using var pe=new System.Reflection.PortableExecutable.PEReader(buffer);var md=System.Reflection.Metadata.PEReaderExtensions.GetMetadataReader(pe);bool found=false;
 foreach(var h in md.GetAssemblyDefinition().GetCustomAttributes()){var attribute=md.GetCustomAttribute(h);var bytes=md.GetBlobBytes(attribute.Value);if(!System.Text.Encoding.UTF8.GetString(bytes).Contains("ApartmentPlan.LocalLayoutTiming"))continue;var blob=md.GetBlobReader(attribute.Value);blob.ReadUInt16();if(blob.ReadSerializedString()!="ApartmentPlan.LocalLayoutTiming")continue;var value=blob.ReadSerializedString();if(value!=args[2])throw new Exception("Wrong timing build: "+value);found=true;Console.WriteLine("PASS packaged assembly LocalLayoutTiming="+value);}
 if(!found)throw new Exception("Timing build metadata absent");return;
 }if(args.Length>0&&args[0]=="--manual-connect-timing"){ManualConnectionTimingTests.Run();return;}if(args.Length>0&&args[0]=="--road-node-gaps"){RoadNodeGapTests.Run();return;}if(args.Length>0&&args[0]=="--failure-diagnostics"){
 var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
 var site=new[]{new Point(0,0),new Point(100,0),new Point(100,100),new Point(0,100)};
 var plan=Layout.Frame(site,new Point(50,0));
 var solver=System.Activator.CreateInstance(typeof(ResidentialLayout),flags,null,new object[]{plan,new LayoutOptions(),new Asset[0],null},null);
 var paint=typeof(ResidentialLayout).GetMethod("PaintCurvedMain",flags);
 Check(!(bool)paint.Invoke(solver,new object[]{null,null,false}),"null rounded candidate remains rejected");
 var route=new PlanRoute{Width=16,Points=new System.Collections.Generic.List<Point>{new Point(-1000,-1000),new Point(-900,-1000)}};
 Check(!(bool)paint.Invoke(solver,new object[]{route,null,false}),"outside ribbon remains rejected");
 var failure=(System.ArgumentException)typeof(ResidentialLayout).GetMethod("CurveFailure",flags).Invoke(solver,new object[]{41,0,125.73});
 var evidence=(System.Collections.Generic.Dictionary<string,int>)failure.Data["curveEvidence"];
 Check(evidence["errorCode"]==3&&evidence["edges"]==2,"captures null candidate and grid-bounds rejection across two attempts");
 Check(plan.Routes.Count==0,"diagnostics do not add rejected routes");return;
}
if(args.Length>0&&args[0]=="--flexible"){
 var polygon=new[]{new Point(0,0),new Point(180,0),new Point(180,240),new Point(0,240)};
 var flexibleAssets=new[]{new Asset{Id="A",Width=32,Depth=16,Height=40,Homes=50}};
 var plan=Layout.Generate(polygon,new[]{new Point(90,0)},flexibleAssets,new LayoutOptions{ContinuousFrontage=true,RequireFrontParking=true,MainRoadPedestrian=true,AisleRoadPedestrian=true},null,null);
 Verify(plan);Check(plan.RequiredAccessFailures==0,"generated buildings retain entrance access");
 var old=plan.Parcels.First(p=>p.Kind==0);var snapshot=Newtonsoft.Json.JsonConvert.SerializeObject(plan);
 var f=new Point(0,-1);var half=ReplacementRules.Turn(f,2);Check(half.X==0&&half.Y==1,"180 degree forward reversal");
 var forced=ReplacementRules.Forced(old,new Asset{Id="FORCED",Width=64,Depth=40,Homes=80},half);
 Check(Math.Abs(forced.X+forced.W/2-old.X-old.W/2)<.001&&Math.Abs(forced.Y+forced.D/2-old.Y-old.D/2)<.001,"forced oversized candidate preserves chosen centre");
 Check(snapshot==Newtonsoft.Json.JsonConvert.SerializeObject(plan),"preparing force candidate does not mutate plan");
 var frontagePlan=new Plan{Right=new Point(1,0),Forward=new Point(0,1),Boundary=polygon.ToList()};
 var wide=new Asset{Id="wide",Width=64,Depth=24};frontagePlan.Parcels.Add(new Parcel{Kind=0,AssetId="wide",X=58,Y=12,W=64,D=24,PlacementForward=new Point(0,-1)});
 frontagePlan.Routes.Add(new PlanRoute{Use="main",Width=8,Points=new List<Point>{new Point(80,6),new Point(100,6)}});
 Check(FrontageNetwork.Missing(frontagePlan,new[]{wide},8,1)==0,"short connected main road serves wide building frontage");
 frontagePlan.Routes[0].Points=new List<Point>{new Point(0,100),new Point(20,100)};
 frontagePlan.Routes.Add(new PlanRoute{Use="aisle",Width=8,Points=new List<Point>{new Point(80,6),new Point(100,6)}});
 Check(FrontageNetwork.Missing(frontagePlan,new[]{wide},8,1)==1,"disconnected nearby road still rejected");
 System.IO.File.WriteAllText("ApartmentPlan/docs/flexible-0199-before.json",snapshot);
 plan.Parcels[plan.Parcels.IndexOf(old)]=forced;
 System.IO.File.WriteAllText("ApartmentPlan/docs/flexible-0199-after.json",Newtonsoft.Json.JsonConvert.SerializeObject(plan));
 var road=new ManualRoad{Curved=true,Points=new List<Point>{new Point(0,0),new Point(20,20),new Point(40,0)}};
 var cached=road.OverlaySamples();Check(ReferenceEquals(cached,road.OverlaySamples()),"unchanged overlay curve reuses samples");road.Points[1]=new Point(20,30);Check(!ReferenceEquals(cached,road.OverlaySamples()),"changed controls invalidate overlay cache");return;
 }if(args.Length>0&&args[0]=="--reflow"){
 var plan=new Plan{Right=new Point(1,0),Forward=new Point(0,1),Boundary=new List<Point>{new Point(0,0),new Point(160,0),new Point(160,160),new Point(0,160)}};
 plan.Parcels.Add(new Parcel{Kind=0,X=50,Y=70,W=24,D=20,AssetId="old"});
 plan.Parcels.AddRange(ReplacementRules.Vacated(new Parcel{X=0,Y=0,W=160,D=160},plan.Parcels[0]).Select(p=>{p.Kind=4;return p;}));
 plan.Routes.Add(new PlanRoute{Use="main",Width=8,Points=new List<Point>{new Point(0,20),new Point(160,20)}});
 var asset=new Asset{Id="large",Width=64,Depth=24,Height=40,Homes=50};
 Check(BuildingReflow.Try(plan,0,asset,8,8,24,out var built),"larger asset replans into idle land with access road");
 Check(built.AssetId=="large"&&plan.Routes.Count==3,"chosen asset and connecting roads retained");
 for(int i=0;i<plan.Parcels.Count;i++)for(int j=0;j<i;j++)CheckSilent(!Layout.Overlap(plan.Parcels[i],plan.Parcels[j]),"reflow parcel overlap");
 Check(plan.Parcels.All(p=>Layout.Contains(p,plan.Boundary)),"reflow remains inside boundary");
 var before=Newtonsoft.Json.JsonConvert.SerializeObject(plan);Check(!BuildingReflow.Try(plan,plan.Parcels.IndexOf(built),new Asset{Id="impossible",Width=500,Depth=500},8,8,24,out _),"impossible reflow rejected");Check(before==Newtonsoft.Json.JsonConvert.SerializeObject(plan),"failed reflow leaves plan unchanged");
 System.IO.File.WriteAllText("ApartmentPlan/docs/reflow-0196.json",Newtonsoft.Json.JsonConvert.SerializeObject(plan));
 var polygon=new[]{new Point(0,0),new Point(180,0),new Point(180,240),new Point(0,240)};
 var manual=new ManualRoad{Points=new List<Point>{new Point(-30,100),new Point(210,100)}};
 var generated=Layout.Generate(polygon,new[]{new Point(90,0)},new[]{new Asset{Id="A",Width=32,Depth=16,Height=40,Homes=50}},new LayoutOptions{ContinuousFrontage=true,MainRoadPedestrian=true,AisleRoadPedestrian=true},null,new[]{new ManualZone{Kind=5,Points=new List<Point>{new Point(20,80),new Point(60,80),new Point(60,120),new Point(20,120)}}},new[]{manual});
 Check(generated.Routes.Any(r=>r.Use=="main"&&r.Points.Any(q=>generated.World(q).X<0)&&r.Points.Any(q=>generated.World(q).X>180)),"manual road preserves both exterior endpoints");
 System.IO.File.WriteAllText("ApartmentPlan/docs/exterior-road-0196.json",Newtonsoft.Json.JsonConvert.SerializeObject(generated));return;}
if(args.Length>0&&args[0]=="--asset-choice"){
 var a=new[]{new Asset{Id="A",Width=32,Depth=16,Height=30,Homes=40},new Asset{Id="B",Width=32,Depth=16,Height=45,Homes=60},new Asset{Id="C",Width=32,Depth=16,Height=60,Homes=80}};
 var random=new Random(19471);var count=new int[3];for(int n=0;n<30000;n++){var order=AssetChoice.Shuffle(a,random);CheckSilent(order.Select(x=>x.Id).Distinct().Count()==3,"permutation");count[Array.IndexOf(a,order[0])]++;}
 Check(count.All(n=>n>9600&&n<10400),"uniform first-choice distribution "+string.Join(",",count));
 var polygon=new[]{new Point(0,0),new Point(320,0),new Point(320,360),new Point(0,360)};
 var options=new LayoutOptions{ContinuousFrontage=true,BuildingPattern=1,MixedDirections=false,RespectTargetFar=false,MainRoadPedestrian=true,AisleRoadPedestrian=true};
 var plan=Layout.Generate(polygon,new[]{new Point(160,0)},a,options,null,null);
 Verify(plan);Console.WriteLine("COUNTS "+string.Join(",",plan.Parcels.Where(x=>x.Kind==0).GroupBy(x=>x.AssetId).Select(g=>g.Key+"="+g.Count())));Check(plan.Parcels.Where(x=>x.Kind==0).Select(x=>x.AssetId).Distinct().Count()==3,"all three selected assets placed");
 var p2=Layout.Generate(polygon,new[]{new Point(160,0)},a,options,null,null);
 Check(string.Join(",",plan.Parcels.Where(x=>x.Kind==0).Select(x=>x.AssetId))==string.Join(",",p2.Parcels.Where(x=>x.Kind==0).Select(x=>x.AssetId)),"same inputs reproduce same distribution");
 var forward=new Point(0,1);var cw=ReplacementRules.Turn(forward,1);Check(cw.X==1&&cw.Y==0,"clockwise quarter-turn");var back=ReplacementRules.Turn(cw,-1);Check((back-forward).Length<.001,"counterclockwise inverse");for(int turn=0;turn<4;turn++)forward=ReplacementRules.Turn(forward,1);Check(forward.X==0&&forward.Y==1,"four rotations restore direction");
 var old=new Parcel{Kind=0,X=0,Y=0,W=48,D=24};var smallerEdit=new Parcel{Kind=0,X=8,Y=4,W=32,D=16,ReplacementBounds=old,PlacementForward=new Point(1,0)};
 var restored=Newtonsoft.Json.JsonConvert.DeserializeObject<Parcel>(Newtonsoft.Json.JsonConvert.SerializeObject(smallerEdit));Check(restored.ReplacementBounds.W==48&&restored.PlacementForward.Value.X==1,"editing bounds and orientation survive serialization");
 var plot=plan.Boundary.Select(plan.Local).ToList();double vx=plot.Min(q=>q.X)-10,vy=plot.Min(q=>q.Y)-10,vw=plot.Max(q=>q.X)-vx+10,vh=plot.Max(q=>q.Y)-vy+10;
 var svg=new System.Text.StringBuilder($"<svg xmlns='http://www.w3.org/2000/svg' width='720' height='820' viewBox='{vx} {vy} {vw} {vh}'><rect x='{vx}' y='{vy}' width='{vw}' height='{vh}' fill='#16262e'/>");
 foreach(var lot in plan.Parcels){var color=lot.Kind==0?(lot.AssetId=="A"?"#edaa55":lot.AssetId=="B"?"#64bdc4":"#be86da"):lot.Kind==1?"#68757c":lot.Kind==2?"#3e708f":"#345444";svg.Append($"<rect x='{lot.X}' y='{lot.Y}' width='{lot.W}' height='{lot.D}' fill='{color}' stroke='#172329' stroke-width='.3'/>");if(lot.Kind==0)svg.Append($"<text x='{lot.X+lot.W/2}' y='{lot.Y+lot.D/2+2}' text-anchor='middle' font-size='7'>{lot.AssetId}</text>");}
 svg.Append("</svg>");System.IO.File.WriteAllText("ApartmentPlan/docs/asset-choice-0192.svg",svg.ToString());Console.WriteLine("ACTUAL layout "+string.Join(", ",plan.Parcels.Where(x=>x.Kind==0).GroupBy(x=>x.AssetId).Select(g=>g.Key+"="+g.Count())));return;}
if(args.Length>0&&args[0]=="--diagnostic-evidence"){FrontageReportTests.Run();return;}if(args.Length>0&&args[0]=="--road-widths"){
 var input=new ReplayInput{Boundary=new List<Point>{new Point(0,0),new Point(160,0),new Point(160,275),new Point(0,325)},Entrances=new List<Point>{new Point(60,0),new Point(120,287.5)},Assets=new List<Asset>{new Asset{Id="Slab 40m",Width=40,Depth=12,Height=45,Homes=80},new Asset{Id="Slab 24m",Width=24,Depth=12,Height=30,Homes=40}},Options=new LayoutOptions{ContinuousFrontage=true,RequireBuildingRoad=true,MainRoadPedestrian=true,AisleRoadPedestrian=true,Road=16,MainCurveRadius=40,BayWidth=2.85,BayDepth=5.97292232,Play=0,Facility=0}};
 foreach(var width in new[]{4d,8d,16d,32d}){
  input.Options.ParkingAisle=width;input.Options.AccessRoad=width;input.Options.WideParkingAisle=0;
  var plan=Layout.Generate(input.Boundary,input.Entrances,input.Assets,input.Options,input.Ramps,input.Zones,new List<ManualRoad>());
  Verify(plan);
  Check(plan.Parcels.Any(r=>r.Kind==0)&&plan.RequiredAccessFailures==0&&plan.ParkingAccessFailures==0,"building and parking access "+width);
  Check(FrontageNetwork.Missing(plan,input.Assets,width,input.Options.ParkingPavingMargin)==0,"building frontage "+width);
  Console.WriteLine("planned aisle widths="+string.Join(",",plan.Routes.Concat(plan.ConstructionRoutes).Where(r=>r.Use=="aisle").Select(r=>r.Width).Distinct()));
  Console.WriteLine("width="+width+" buildings="+plan.Parcels.Count(r=>r.Kind==0)+" accessFailures="+plan.RequiredAccessFailures);
 }
 return;
}if(args.Length>0&&args[0]=="--batch-audio"){
 var batch=new BatchSnapSound();var kept=new List<string>();
 foreach(var item in new[]{"Add","Snap","Remove","Snap","WrongPrefab","Temp","Snap"})if(batch.Keep(item=="Snap"))kept.Add(item);
 if(string.Join(",",kept)!="Add,Snap,Remove,WrongPrefab,Temp")throw new Exception("Non-snap audio/order changed");
 if(batch.Keep(true))throw new Exception("Later frame repeated snap");
 batch.Reset();if(!batch.Keep(true))throw new Exception("Next construction lost sound");
 Console.WriteLine("Batch audio: mixed queue order preserved, one snap across frames, new batch reset passed");return;
}
if(args.Length>0&&args[0]=="--road-migration"){
 var allowed=new[]{"AP one","AP two"};
 Check(CompoundRoadPolicy.MigrationTarget(false,"AP one",allowed,allowed)==null,"unowned protected");
 Check(CompoundRoadPolicy.MigrationTarget(true,"AP one",allowed,new string[0])=="AP one","known AP exact name");
 Check(CompoundRoadPolicy.MigrationTarget(true,"fallback",allowed,new[]{"AP two"})=="AP two","unique saved AP course recovered");
 Check(CompoundRoadPolicy.MigrationTarget(true,"fallback",allowed,allowed)==null,"ambiguous courses protected");
 Check(CompoundRoadPolicy.MigrationTarget(true,"Alley",allowed,new[]{"Alley"})==null,"ordinary road protected");
 Check(CompoundRoadPolicy.MigrationTarget(true,"",allowed,new string[0])==null,"missing record protected");return;}
if(args.Length>0&&args[0]=="--planning-observation"){PlanningObservationTests.Run();return;}if(args.Length>0&&args[0]=="--junction-stubs"){JunctionStubTests.Run();return;}if(args.Length>0&&args[0]=="--road-fill"){RoadFillTests.Run();return;}if(args.Length>0&&args[0]=="--tower-replay"){var input=Newtonsoft.Json.JsonConvert.DeserializeObject<ReplayInput>(System.IO.File.ReadAllText(args[1]));var timer=System.Diagnostics.Stopwatch.StartNew();Plan plan;try{plan=Layout.Generate(input.Boundary,input.Entrances,input.Assets,input.Options,input.Ramps,input.Zones,input.Roads);}catch(Exception e){Console.WriteLine("elapsedMs="+timer.ElapsedMilliseconds+" error="+e.Message);return;}Console.WriteLine("elapsedMs="+timer.ElapsedMilliseconds+" "+plan.Diagnostics);System.IO.File.WriteAllText("docs/tower-slow-output-021.json",Newtonsoft.Json.JsonConvert.SerializeObject(plan));return;}
if(args.Length>0&&(args[0]=="--performance"||args[0]=="--performance-timing"||args[0]=="--routing-performance")){
 var sites=new[]{new[]{new Point(0,0),new Point(180,0),new Point(180,340),new Point(0,300)}};
 if(args[0]=="--routing-performance")sites[0]=new[]{new Point(0,0),new Point(300,0),new Point(300,300),new Point(0,300)};
 for(int run=0;run<3;run++){
 var options=new LayoutOptions{ContinuousFrontage=true,RequireBuildingRoad=true,ParkingAisle=7,AccessRoad=7,ParkingPavingMargin=0,BayWidth=3.7,BayDepth=6.2,ParkingOrientation=1,MainRoadPedestrian=true,AisleRoadPedestrian=true};
 if(args[0]=="--performance-timing")options.FunctionTiming=new LayoutFunctionTiming();
 if(args[0]=="--performance-timing")options.Timing=(stage,ms)=>{if(stage.StartsWith("housing."))Console.WriteLine(stage+"="+ms);};
 if(args[0]=="--routing-performance")options.MaxAccessLength=12;
 long allocated=GC.GetAllocatedBytesForCurrentThread();var watch=System.Diagnostics.Stopwatch.StartNew();
 var result=Layout.Generate(sites[0],new[]{new Point(70,0),new Point(180,240)},new[]{new Asset{Id="Doan",Width=40,Depth=32,Height=111,Homes=144},new Asset{Id="Deep front",Width=24,Depth=40,Height=50,Homes=60}},options,null,null);
 options.FunctionTiming?.Flush(Console.WriteLine);
 if(args[0]=="--routing-performance")System.IO.File.WriteAllText("docs/routing-performance-output.json",Newtonsoft.Json.JsonConvert.SerializeObject(result));
 var ms=watch.ElapsedMilliseconds;allocated=GC.GetAllocatedBytesForCurrentThread()-allocated;
 result.LayoutTimings.Clear();var json=Newtonsoft.Json.JsonConvert.SerializeObject(result);var hash=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(json)));
 Console.WriteLine("run="+run+" ms="+ms+" allocated="+allocated+" hash="+hash+" buildings="+result.Parcels.Count(p=>p.Kind==0));
 }return;}
if(args.Length==2&&args[0]=="--brush"){BrushTests.Run(args[1]);return;}
if(args.Length>0&&args[0]=="--villa-entrance-junction"){VillaTests.EntranceJunction();return;}
if(args.Length>0&&args[0]=="--completion-wave"){CompletionWaveTests.Run();return;}
if(args.Length>0&&args[0]=="--villa-existing"){VillaTests.ExistingRoads();return;}
if(args.Length>0&&args[0]=="--villa-junction"){ConstructionTests.VillaJunction();ConstructionTests.VillaNodeSimplify();return;}
if(args.Length>0&&args[0]=="--boundary-snap"){SnapTests.Run();return;}
if(args.Length>0&&args[0]=="--tower-junctions"){TowerTests.JunctionTopology();return;}
if(args.Length>0&&args[0]=="--tower-without-parking"){TowerTests.WithoutParking(args.Length>1?args[1]:null);return;}
if(args.Length>0&&args[0]=="--tower-feedback"){TowerFeedbackTests.Run();return;}
if(args.Length>0&&args[0]=="--tower"){TowerTests.Run();return;}
if(args.Length>0&&args[0]=="--compound-road-policy"){
 PlanBezier Line(double x,double y,double xx,double yy){var a=new Point(x,y);var d=new Point(xx,yy);return new PlanBezier{A=a,B=a+(d-a)*(1d/3),C=a+(d-a)*(2d/3),D=d};}
 var oldRoad=Line(-100,0,100,0);var newRoad=Line(0,0,0,80);
 Check(CompoundRoadPolicy.RecoverLegacyInvisible(false,true,true,false,newRoad.Slice(.2,.8),new[]{newRoad}),"owned legacy AP split road recovered");
 Check(!CompoundRoadPolicy.RecoverLegacyInvisible(false,false,true,false,newRoad,new[]{newRoad}),"unowned existing AP road protected");
 Check(!CompoundRoadPolicy.RecoverLegacyInvisible(true,true,true,false,newRoad,new[]{newRoad}),"explicit verified-road decisions preserved");
 Check(!CompoundRoadPolicy.RecoverLegacyInvisible(false,true,false,false,newRoad,new[]{newRoad}),"legacy ordinary roads protected");
 Check(!CompoundRoadPolicy.RecoverLegacyInvisible(false,true,true,true,newRoad,new[]{newRoad}),"existing-road-only plan protected");
 Check(!CompoundRoadPolicy.RecoverLegacyInvisible(false,true,true,false,oldRoad,new[]{newRoad}),"unplanned AP road protected");
 Check(!CompoundRoadPolicy.NewlyPlanned(oldRoad.Slice(.5,.8),new[]{newRoad},new[]{oldRoad}),"split existing road protected");
 Check(CompoundRoadPolicy.NewlyPlanned(newRoad.Slice(.1,.8),new[]{newRoad},new[]{oldRoad}),"planned new branch removable");
 Check(!CompoundRoadPolicy.NewlyPlanned(oldRoad,new[]{oldRoad},new[]{oldRoad}),"planned overlap does not claim old road");
 Check(!CompoundRoadPolicy.NewlyPlanned(Line(5,5,50,50),new[]{newRoad},new[]{oldRoad}),"unplanned new fragment protected");
 Check(!CompoundRoadPolicy.NewlyPlanned(newRoad,new PlanBezier[0],new[]{oldRoad}),"missing provenance fails closed");
 Check(CompoundRoadPolicy.CaptureCandidate(false,false,false,false,false,true),"new merged entrance road captured");
 Check(!CompoundRoadPolicy.CaptureCandidate(true,false,false,false,false,true),"existing merged original protected");
 Check(!CompoundRoadPolicy.CaptureCandidate(false,false,true,false,false,true),"replacement protected");
 Check(!CompoundRoadPolicy.CaptureCandidate(false,true,false,false,false,true),"deleted merge fragment excluded");
 Check(!CompoundRoadPolicy.CaptureCandidate(false,false,false,true,false,true),"owned child excluded");
 Check(!CompoundRoadPolicy.CaptureCandidate(false,false,false,false,true,true),"combined junction excluded");
 var merged=Line(0,0,0,80);var pieces=new[]{Line(0,0,0,40),Line(0,40,0,80)};
 Check(CompoundRoadPolicy.NewlyPlanned(merged,pieces,new[]{oldRoad}),"new courses merged at entrance remain removable");
 Check(!CompoundRoadPolicy.NewlyPlanned(merged,pieces,new[]{Line(0,31,0,33)}),"short preexisting span inside long merge protected");
 Check(!CompoundRoadPolicy.NewlyPlanned(merged,pieces,new[]{Line(0,0,0,20)}),"mixed old and new entrance preserved");
 Check(CompoundRoadPolicy.NewlyPlanned(merged,pieces,new[]{Line(-20,40,20,40)}),"crossing is not collinear ownership");
 Check(!CompoundRoadPolicy.NewlyPlanned(Line(0,1,0,2),pieces,new[]{Line(0,-1000,0,1000)}),"tiny new candidate inside long old road protected");return;}
if(args.Length>0&&args[0]=="--villa-variety"){
 var lots=Enumerable.Range(0,12).Select(i=>new Parcel{Kind=0,X=i*13,Y=0,W=16,D=16,AssetId="A",PlacementForward=new Point(0,1)}).ToList();
 var varietyAssets=new[]{new Asset{Id="A",Width=16,Depth=16,Homes=2,Height=9},new Asset{Id="B",Width=16,Depth=16,Homes=4,Height=12},new Asset{Id="Rural C",Width=16,Depth=16},new Asset{Id="Wrong size",Width=24,Depth=16}};
 VillaVariety.Assign(lots,varietyAssets);var links=VillaVariety.Neighbours(lots);
 Check(links.SelectMany((ns,i)=>ns.Select(j=>lots[i].AssetId!=lots[j].AssetId)).All(b=>b),"adjacent row varietyAssets differ with two choices");
 Check(lots.All(p=>p.AssetId=="A"||p.AssetId=="B")&&lots.Select((p,i)=>p.X==i*13&&p.W==16&&p.D==16).All(b=>b),"positions and dimensions retained; excluded varietyAssets unused");
 var ids=string.Join(",",lots.Select(p=>p.AssetId));VillaVariety.Assign(lots,varietyAssets);Check(ids==string.Join(",",lots.Select(p=>p.AssetId)),"stable assignment");
 VillaVariety.Assign(lots,new[]{varietyAssets[0]});Check(lots.Count==12&&lots.All(p=>p.AssetId=="A"&&p.Homes==2),"single asset preserves buildings and metadata");return;}
if(args.Length>1&&(args[0]=="--villa-replay"||args[0]=="--villa-block-layout")){
 var input=Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(args[1]));var options=input["Options"].ToObject<LayoutOptions>();options.VillaMesh=true;
 var replayPlan=Layout.Generate(input["Boundary"].ToObject<List<Point>>(),input["Entrances"].ToObject<List<Point>>(),input["Assets"].ToObject<List<Asset>>(),options,input["Ramps"].ToObject<List<Parcel>>(),input["Zones"].ToObject<List<ManualZone>>());
 var houses=replayPlan.Parcels.Where(r=>r.Kind==0).ToList();var adjacent=VillaVariety.Neighbours(houses);Console.WriteLine("adjacent repeated pairs="+adjacent.SelectMany((ns,i)=>ns.Where(j=>j>i&&houses[i].AssetId==houses[j].AssetId)).Count());
 var courses=ConstructionCurves.Create(replayPlan);if(args[0]=="--villa-block-layout"){
 Check(replayPlan.VillaThrough&&replayPlan.VillaEmptyBlocks==0&&replayPlan.RequiredAccessFailures==0,"elongated site through route and occupied blocks");
 var junctions=new HashSet<string>();foreach(var a in courses.Where(c=>c.Use=="main"))foreach(var b in courses.Where(c=>c.Use=="aisle"))foreach(var q in new[]{a.Curve.A,a.Curve.D})if(new[]{b.Curve.A,b.Curve.D}.Any(v=>(v-q).Length<.05))junctions.Add(Math.Round(q.X,1)+","+Math.Round(q.Y,1));
 Check(junctions.Count>=3,"distributed alley/arterial junctions: "+junctions.Count);
 Check(replayPlan.Parcels.Count(r=>r.Kind==0)>=100,"housing retained on elongated fixture");
 Check(adjacent.SelectMany((ns,i)=>ns.Where(j=>j>i&&houses[i].AssetId==houses[j].AssetId)).Count()==0,"neighbour variety retained");
 }
System.IO.File.WriteAllText("docs/villa-access-replay.json",Newtonsoft.Json.JsonConvert.SerializeObject(new{plan=replayPlan,courses}));
 Console.WriteLine("buildings="+replayPlan.Parcels.Count(r=>r.Kind==0)+" paths="+courses.Count(c=>c.Use=="pedestrian")+" warnings="+replayPlan.VillaPedestrianWarnings+" failures="+replayPlan.RequiredAccessFailures+" "+replayPlan.Diagnostics);return;}
if(args.Length>0&&args[0]=="--villa-sketch"){VillaTests.Sketch();return;}if(args.Length>0&&args[0]=="--villa"){VillaTests.Run();return;}if(args.Length>0&&args[0]=="--limits"){
 Check(new LayoutOptions().MaxParcels==4800,"raised parcel budget");
 foreach(var c in new[]{new{W=1100d,H=1000d,Key="AP.LimitSiteArea",Max=1000000d},new{W=2100d,H=100d,Key="AP.LimitSiteExtent",Max=2048d}}){
 try{Layout.Generate(new List<Point>{new Point(0,0),new Point(c.W,0),new Point(c.W,c.H),new Point(0,c.H)},new List<Point>{new Point(c.W/2,0)},new List<Asset>(),new LayoutOptions(),new List<Parcel>(),new List<ManualZone>());throw new Exception("Expected limit");}
 catch(PlanLimitException e){Check(e.Status==c.Key&&e.Maximum==c.Max&&e.Current>e.Maximum,"specific site rejection with measured values");}}
 return;}
if(args.Length>0&&args[0]=="--court-infill"){CourtInfillTests.Run();return;}if(args.Length>0&&args[0]=="--nearby-entrances"){NearbyEntranceTests.Run(args.Length>1?args[1]:"after");return;}if(args.Length>0&&args[0]=="--road-clearance"){RoadClearanceTests.Run();return;} if(args.Length>0&&args[0]=="--surface-merge"){SurfaceMergeTests.Run();return;} if(args.Length>0&&args[0]=="--walk-curves"){ConnectionUpdateTests.WalkCurves();return;} if(args.Length>0&&args[0]=="--entrance-walks"){ConnectionUpdateTests.EntranceWalks(args.Length>1?args[1]:"after");return;} if(args.Length>0&&args[0]=="--connection-update"){ConnectionUpdateTests.Run();return;} if(args.Length>0&&args[0]=="--parking-finish"){ParkingFinishTests.Run(args.Length>1?args[1]:"after");return;}
  if(args.Length>0&&args[0]=="--patterns-junctions"){PatternJunctionTests.Run();return;}
  if(args.Length>0&&args[0]=="--frontage-diagnostics"){FrontageReportTests.Run();return;}
  if(args.Length>1&&args[0]=="--frontage-report"){FrontageReportTests.Capture(args[1]);return;}
  if(args.Length>0&&args[0]=="--diagonal"){DiagonalRoadTests.Run(args.Length>1?args[1]:"after");return;}
  if(args.Length>0&&args[0]=="--wide-access"){WideAccessTests.Run();return;}
  if(args.Length>0&&args[0]=="--network-replacement"){NetworkReplacementTests.Run();return;}
  if(args.Length>0&&args[0]=="--native-geometry"){NativeGeometryTests.Run();return;}
  if(args.Length>0&&args[0]=="--enhancement"){EnhancementTests.Run();return;}
  if(args.Length>1&&args[0]=="--villa-trees"){
   var input=Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText("docs/villa-access-replay.json"));var plan=input["plan"].ToObject<Plan>();
   var species=new[]{new TreeSpecies{Id="small",Radius=1.5},new TreeSpecies{Id="medium",Radius=2.5},new TreeSpecies{Id="large",Radius=3}};
   var green=new GreenSpace(plan);int density=args[1]=="before"?12:30;var trees=green.Trees(species,density,6,73471);
   foreach(var tree in trees)if(!green.Fits(plan.Local(tree.Position),species.Single(t=>t.Id==tree.Species).Radius))throw new Exception("villa tree footprint");
   if(Newtonsoft.Json.JsonConvert.SerializeObject(trees)!=Newtonsoft.Json.JsonConvert.SerializeObject(green.Trees(species,density,6,73471)))throw new Exception("unstable trees");
   System.IO.File.WriteAllText("docs/villa-trees-"+args[1]+".json",Newtonsoft.Json.JsonConvert.SerializeObject(new{Plan=plan,Trees=trees,Density=density,Edge=trees.Count(t=>green.BoundaryDistance(t.Position)<=12)}));
   Console.WriteLine("Trees="+trees.Count+" edge="+trees.Count(t=>green.BoundaryDistance(t.Position)<=12));return;
  }
  if(args.Length>0&&args[0]=="--landscape"){LandscapeTests.Run();return;}
  if(args.Length>0&&args[0]=="--terrain-settlement"){LoopTests.Terrain();return;}
  if(args.Length>0&&args[0]=="--loops"){LoopTests.Run(args.Length>1?args[1]:"after");return;}
  if(args.Length>0&&args[0]=="--layout-worker"){LayoutWorkerTests.Run();return;}
  if(args.Length>0&&args[0]=="--single-entry"){ParkingDecalPreview.SingleEntry(args.Length>1?args[1]:"before");return;}
  if(args.Length>0&&args[0]=="--compound-additions"){CompoundAdditionTests.Run();return;}
  if(args.Length>0&&args[0]=="--retention"){
   PlanEditTests.LibrarySlots();SetbackTests.Deletion();
   Console.WriteLine("PASS manual library quota, legacy membership and demolition guards");return;
  }
  if(args.Length>0&&args[0]=="--deletion-policy"){SetbackTests.Deletion();return;}
  if(args.Length>0&&args[0]=="--setbacks"){SetbackTests.Run();return;}
  if(args.Length>0&&args[0]=="--management"){ManagementTests.Run();return;}
  if(args.Length>0&&args[0]=="--alley-preview"){ParkingDecalPreview.Run(8);return;}
  if(args.Length>0&&args[0]=="--narrow-preview"){ParkingDecalPreview.Run(4);return;}
  if(args.Length>0&&args[0]=="--cs-kr-preview"){ParkingDecalPreview.Run();return;}
  if(args.Length>0&&args[0]=="--frontage-road"){FrontageRoadTests.Run();return;}
  if(args.Length>0&&args[0]=="--manual-road"){ManualRoadTests.Run();return;}
  if(args.Length>0&&args[0]=="--short-curves"){ShortCurveTests.Run();return;}
  if(args.Length>0&&args[0]=="--plan-edit"){PlanEditTests.Run();return;}
  if(args.Length>0&&args[0]=="--native-access"){ConstructionTests.NativeAccess();return;}
  if(args.Length>0&&args[0]=="--doan-repro"){ConstructionTests.DoanRepro();return;}
  if(args.Length>0&&args[0]=="--construction"){ConstructionTests.Run();return;}
  if(args.Length>0&&args[0]=="--frame-work"){FrameWorkTests.Run();return;}
  if(args.Length>0&&args[0]=="--open-space-parking"){OpenSpaceParkingTests.Run();return;}
  if(args.Length>0&&args[0]=="--corners-editing"){CornerEditingTests.Run();return;}
  if(args.Length>0&&args[0]=="--slab-variants"){JunctionStubTests.Variants();return;}
  if(args.Length>0&&args[0]=="--master"){MasterPlanTests.Run();return;}
  if(args.Length>0&&args[0]=="--review"){ReviewTests.Run();return;}
  if(args.Length>0&&args[0]=="--codec"){Codec.Test();return;}
  if(args.Length>0&&args[0]=="--parking-traffic"){ParkingTrafficTests.Run();return;}
  if(args.Length>0&&args[0]=="--parking-options"){ParkingOptionsTests.Run();return;}
  if(args.Length>0&&args[0]=="--offset-preview"){MasterPlanTests.Preview(args.Length>1?args[1]:"offset-reference");return;}

  if(args.Length>0&&args[0]=="--preview"){
   var polygon=new[]{new Point(0,0),new Point(280,0),new Point(280,210),new Point(210,245),new Point(60,200),new Point(0,130)};
   var watch=System.Diagnostics.Stopwatch.StartNew();var sample=Layout.Generate(polygon,new Point(140,0),new[]{new Asset{Id="Slab",Width=52,Depth=16,Height=45,Homes=80},new Asset{Id="Short slab",Width=36,Depth=16,Height=45,Homes=60}},new LayoutOptions(),null);
   var bars=sample.Parcels.Where(r=>r.Kind==0&&r.W>r.D).ToList();Console.WriteLine("Rows="+string.Join(",",bars.Select(r=>r.Y))+" "+sample.Diagnostics);
   var directory=System.IO.Path.GetFullPath(System.IO.Path.Combine(AppContext.BaseDirectory,"../../../../docs"));System.IO.Directory.CreateDirectory(directory);System.IO.File.WriteAllText(System.IO.Path.Combine(directory,"layout-reference.json"),System.Text.Json.JsonSerializer.Serialize(sample,new System.Text.Json.JsonSerializerOptions{IncludeFields=true}));Console.WriteLine("Generation ms="+watch.ElapsedMilliseconds+" buildings="+sample.Parcels.Count(r=>r.Kind==0)+" developed="+sample.Parcels.Where(r=>r.Kind!=4).Sum(r=>r.Area)/sample.Area);return;
  }
CornerEditingTests.Run();
var box=new List<Point>{new Point(0,0),new Point(400,0),new Point(400,400),new Point(0,400)};var assets=new[]{new Asset{Id="A",Width=32,Depth=40,Height=45,Homes=90},new Asset{Id="B",Width=24,Depth=32,Height=30,Homes=60,Footprint=500}};var o=new LayoutOptions();var p=Layout.Generate(box,new Point(200,0),assets,o,null);Verify(p);Check(p.Parcels.Any(r=>r.Kind==0)&&p.Parcels.Where(r=>r.Kind==0).Select(r=>r.AssetId).Distinct().Count()==2,"multiple assets placed");Check(new[]{1,2,4}.All(k=>p.Parcels.Any(r=>r.Kind==k))&&!p.Parcels.Any(r=>r.Kind==3||r.Kind==5),"roads parking green without automatic facilities");Check(p.Parcels[0].W==8&&p.Parcels[0].D==15,"default entrance 8 x 15");
  box.Reverse();Verify(Layout.Generate(box,new Point(200,0),assets,o,null));Check(true,"clockwise boundary");
  var concave=new List<Point>{new Point(0,0),new Point(300,0),new Point(300,100),new Point(150,100),new Point(150,300),new Point(0,300)};Verify(Layout.Generate(concave,new Point(75,0),assets,o,null));
  Check(!Layout.Valid(new[]{new Point(0,0),new Point(100,100),new Point(0,100),new Point(100,0)}),"self crossing rejected");
  var notch=new[]{new Point(0,0),new Point(100,0),new Point(100,100),new Point(60,100),new Point(60,20),new Point(40,20),new Point(40,100),new Point(0,100)};Check(!Layout.Contains(new Parcel{X=10,Y=10,W=80,D=80},notch),"concave notch cannot enter parcel");
  var ramp=new Parcel{Kind=6,X=80,Y=20,W=8,D=20};Verify(Layout.Generate(box,new Point(200,0),assets,o,new[]{ramp}));
  try{Layout.Generate(box,new Point(0,0),assets,o,null);throw new Exception("bad entrance accepted");}catch(ArgumentException){Check(true,"corner entrance rejected");}
  var small=new[]{new Point(0,0),new Point(40,0),new Point(40,40),new Point(0,40)};var tiny=Layout.Generate(small,new Point(20,0),assets,o,null);Check(!tiny.Parcels.Any(r=>r.Kind==0),"small site does not force oversized buildings");
  var reference=new[]{new Point(0,0),new Point(280,0),new Point(280,210),new Point(210,245),new Point(60,200),new Point(0,130)};
  var slabs=new[]{new Asset{Id="Slab",Width=52,Depth=16,Height=45,Homes=80},new Asset{Id="Tower",Width=24,Depth=24,Height=55,Homes=100}};
  var residential=Layout.Generate(reference,new Point(140,0),slabs,new LayoutOptions{TargetFar=50},null);Verify(residential);
  Check(residential.Parcels.Count(r=>r.Kind==0)>=6,"reference site forms multiple residential rows");
  Check(residential.Parcels.Sum(r=>r.Area)/residential.Area>.98,"irregular polygon coverage above 98 percent");
  Check(residential.Parcels.Count<=1200,"coalesced overlay budget");
  var roads=residential.Parcels.Where(r=>r.Kind==1).ToList();var reached=new HashSet<Parcel>{roads[0]};bool changed=true;
  while(changed){changed=false;foreach(var road in roads)if(!reached.Contains(road)&&reached.Any(r=>Touches(r,road))){reached.Add(road);changed=true;}}
  Check(reached.Count==roads.Count,"all circulation connects to entrance");
  Check(residential.Parcels.Where(r=>r.Kind==2).All(r=>r.ParkingSpaces>=4&&Math.Min(r.W,r.D)>=5&&r.ParkingSpaces==Math.Floor((r.ParkingAlongX?r.W:r.D)/2.5+.001)),"parking bay depth width and capacity");
  var high=Layout.Generate(reference,new Point(140,0),slabs,new LayoutOptions{TargetFar=600},null);
  Check(high.Parcels.Count(r=>r.Kind==0)==residential.Parcels.Count(r=>r.Kind==0),"default composition independent of FAR target");
  var limited=Layout.Generate(reference,new Point(140,0),slabs,new LayoutOptions{TargetFar=50,RespectTargetFar=true},null);
  Check(limited.Parcels.Count(r=>r.Kind==0)<residential.Parcels.Count(r=>r.Kind==0),"optional FAR limit retained");
  foreach(var bay in residential.Parcels.Where(r=>r.Kind==2))Check(residential.Parcels.Any(r=>r.Kind==1&&Layout.Overlap(r,bay,.01)),"parking touches access road");
  var docs=System.IO.Path.GetFullPath(System.IO.Path.Combine(AppContext.BaseDirectory,"../../../../docs"));System.IO.Directory.CreateDirectory(docs);System.IO.File.WriteAllText(System.IO.Path.Combine(docs,"layout-reference.json"),System.Text.Json.JsonSerializer.Serialize(residential,new System.Text.Json.JsonSerializerOptions{IncludeFields=true}));
  var lowDemand=Layout.Generate(reference,new Point(140,0),slabs,new LayoutOptions{SurfaceParkingShare=.1},null);
  var highDemand=Layout.Generate(reference,new Point(140,0),slabs,new LayoutOptions{SurfaceParkingShare=1},null);
  Check(new[]{lowDemand,highDemand}.All(plan=>plan.Parcels.Where(r=>r.Kind==0).All(b=>ParkingFrontRules.Served(b,plan.Parcels,40,4))),"parking demand alternatives preserve mandatory front parking");
  ReviewTests.Run();MasterPlanTests.Run();ParkingOptionsTests.Run();ParkingTrafficTests.Run();Codec.Test();SnapTests.Run();Console.WriteLine("Representative geometry checks passed; game runtime not tested.");
 }
}







