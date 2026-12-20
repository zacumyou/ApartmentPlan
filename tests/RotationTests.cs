using System;
using ApartmentPlan;
using Newtonsoft.Json;
static class RotationTests {
 static void Check(bool ok){if(!ok)throw new Exception("Rotation regression");}
 public static void Run(){
  var asset=new Asset{Id="long",Width=32,Depth=12};
  var lot=JsonConvert.DeserializeObject<Parcel>("{\"X\":-6,\"Y\":-16,\"W\":12,\"D\":32}");
  var original=BuildingPlacement.Forward(lot,asset);
  Check(lot.ManualRotation==0&&!JsonConvert.SerializeObject(lot).Contains("ManualRotation"));
  var rules=TowerRules.Parse("{}");
  for(int a=1;a<=360;a++){
   rules.Set("Angle",a);Check(rules["Angle"]==a);
   BuildingPlacement.Rotate(lot,asset,1);
   double rad=a*Math.PI/180;
   var f=BuildingPlacement.Forward(lot,asset);
   Check((f-new Point(original.X*Math.Cos(rad),original.X*Math.Sin(rad))).Length<1e-8);
   Check(lot.Hit(new Point(f.Y,-f.X)*15)&&!lot.Hit(f*7));
   Check(((lot.PlacementOutline[0]+lot.PlacementOutline[2])*.5).Length<1e-8);
  }
  lot.CompactBounds=new Parcel();lot.PlacementOutline=VillaGeometry.Box(new Point(),original,25,10);
  BuildingPlacement.Rotate(lot,asset,359);
  lot.ManualRotation=359;
  BuildingPlacement.Rotate(lot,asset,1);
  Check(Math.Abs(lot.CompactBounds.W-10)<1e-8&&Math.Abs(lot.CompactBounds.D-25)<1e-8);
  var plan=new Plan{AllRotation=1};plan.Parcels.Add(lot);
  var loaded=JsonConvert.DeserializeObject<Plan>(JsonConvert.SerializeObject(plan));
  Check(loaded.AllRotation==1&&loaded.Parcels[0].ManualRotation==359&&(BuildingPlacement.Forward(loaded.Parcels[0],asset)-original).Length<1e-8);
  var test=new Plan{Villa=true,Right=new Point(1,0),Forward=new Point(0,1)};
  test.Boundary.AddRange(new[]{new Point(-50,-50),new Point(50,-50),new Point(50,50),new Point(-50,50)});
  var road=new System.Collections.Generic.List<ConstructionEdge>{new ConstructionEdge{A=new Point(-40,10),B=new Point(40,10),Use="main",Width=8}};
  var turned=new Parcel{Kind=0,AssetId=asset.Id,X=-16,Y=-6,W=32,D=12,PlacementForward=new Point(0,1)};
  test.Parcels.Add(turned);
  BuildingPlacement.Rotate(turned,asset,5);turned.ManualRotation=5;
  Check(FrontageNetwork.Missing(test,new[]{asset},8,1,preparedGraph:road)==0);
  BuildingPlacement.Rotate(turned,asset,175);test.AllRotation=175;
  Check(FrontageNetwork.Missing(test,new[]{asset},8,1,preparedGraph:road)==1);
  var warnings=new System.Collections.Generic.List<Parcel>();
  Check(FrontageNetwork.Missing(test,new[]{asset},8,1,preparedGraph:road,rotatedWarnings:warnings)==0&&warnings.Contains(turned));
  Check(FrontageNetwork.Missing(test,new[]{asset},8,1,preparedGraph:new System.Collections.Generic.List<ConstructionEdge>(),rotatedWarnings:warnings)==1);
  test.AllRotation=0;turned.ManualRotation=0;
  Check(FrontageNetwork.Missing(test,new[]{asset},8,1,preparedGraph:road,rotatedWarnings:warnings)==1);
  var small=new Asset{Id="small",Width=16,Depth=16};
  Parcel Lot(double x)=>new Parcel{Kind=0,AssetId="small",X=x,Y=0,W=16,D=16,PlacementForward=new Point(0,1)};
  var first=Lot(0);var b=Lot(16);
  test.Parcels.Clear();test.Parcels.Add(first);test.Parcels.Add(b);
  test.Boundary[0]=new Point(-3.3,-50);test.Boundary[3]=new Point(-3.3,50);
  Check(RotationLayout.Apply(test,new[]{small},null,15,0)==1&&first.X<0&&b.X==16&&!VillaGeometry.Overlap(first.PlacementOutline,b.Corners));
  Check(Array.Exists(first.PlacementOutline,q=>q.X< -3.3)&&Array.TrueForAll(first.PlacementOutline,q=>q.X>= -4.8));
  var forced=ReplacementRules.Forced(first,small,BuildingPlacement.Forward(first,small));
  Check(forced.ManualRotation==15&&forced.RotationShift.HasValue&&forced.PlacementOutline.Length==4);
  test.Parcels[0]=forced;
  Check(RotationLayout.Apply(test,new[]{small},null,0,0)==0&&Math.Abs(forced.X)<1e-7&&
   (BuildingPlacement.Forward(forced,small)-new Point(0,1)).Length<1e-7);
  test.Parcels[0]=first;
  var spatial=new SpatialLookup<int>(1);
  spatial.Add(1,-2147483648,0,2147483647,0);
  spatial.Add(2,2147483647,0,2147483647,0);
  spatial.Add(3,-1,2,1,4);
  Check(spatial.Any(-1e12,-1e12,1e12,1e12,x=>x==2));
  var all=new System.Collections.Generic.List<int>(spatial.Within(-1e12,-1e12,1e12,1e12));
  Check(all.Count==3&&new System.Collections.Generic.List<int>(spatial.Within(0,0,0,0)).Count==1);
  var edges=new ConstructionGraph.EdgeGrid();
  var huge=new ConstructionEdge{A=new Point(-1e12,0),B=new Point(1e12,0),Width=8};
  edges.Add(0,huge,4);edges.Add(1,road[0],4);
  var hits=new System.Collections.Generic.HashSet<int>();
  edges.Collect(huge,4,hits);
  Check(hits.SetEquals(new[]{0,1})&&edges.At(new Point(0,10)).Count==2);
  edges.Reset();edges.Collect(huge,4,hits);Check(hits.Count==0);
  Console.WriteLine("PASS forced rotation reset and spatial index overflow bounds");
  var copy=JsonConvert.DeserializeObject<Plan>(JsonConvert.SerializeObject(test));
  Check(RotationLayout.Apply(copy,new[]{small},null,0,0)==0&&Math.Abs(copy.Parcels[0].X)<1e-7);
  Check(RotationLayout.Apply(test,new[]{small},null,0,0)==0&&Math.Abs(first.X)<1e-7);
  test.Parcels.Add(new Parcel{Kind=1,X=-8,Y=-30,W=8,D=60});
  Check(RotationLayout.Apply(test,new[]{small},null,15,0)==0&&Math.Abs(first.X)<1e-7);
  Check(!RotationLayout.CanUse(new Plan(),new[]{small},new LayoutOptions()));
  Console.WriteLine("PASS manual turn, original street, absent network, nearest free slot, protected road, saved reset");
  Console.WriteLine("PASS full rotation in one-degree increments, picking, compact bounds, legacy and saved angles");
 }
}
