using System;using System.Linq;using System.Collections.Generic;using System.IO;using ApartmentPlan;
static class JunctionStubTests {
 static List<ConstructionEdge> Roads(double w,double len=6)=>new List<ConstructionEdge>{new ConstructionEdge{A=new Point(-40,0),B=new Point(0,0),Use="aisle",Width=w},new ConstructionEdge{A=new Point(0,0),B=new Point(40,0),Use="aisle",Width=w},new ConstructionEdge{A=new Point(0,0),B=new Point(0,len),Use="aisle",Width=w}};
 static Plan Plan()=>new Plan{Right=new Point(1,0),Forward=new Point(0,1)};
 static void Check(bool b,string s){if(!b)throw new Exception(s);}
 public static void Variants(){
  foreach(int angle in new[]{0,37}){
   double a=angle*Math.PI/180;
   Point R(double x,double y)=>new Point(x*Math.Cos(a)-y*Math.Sin(a)+310,x*Math.Sin(a)+y*Math.Cos(a)-650);
   var site=new[]{R(0,0),R(320,0),R(320,224),R(0,224)};
   var assets=new[]{new Asset{Id="CSKR test",Width=40,Depth=16,Homes=60,Height=40}};
   var options=new LayoutOptions{ParkingAisle=8,Road=16,ContinuousFrontage=true,MainRoadPedestrian=true,AisleRoadPedestrian=true,ParallelGap=24};
   Plan previous=null;
   for(int index=-1;index<3;index++){
    if(previous!=null)options.Variation=new LayoutVariation(previous,index);
    var result=Layout.GenerateHousing(site,new[]{R(128,0)},assets,options,null,null);
    var details=new List<string>();
    var built=ConstructionCurves.Create(result).Select(c=>new ConstructionEdge{A=c.Curve.A,B=c.Curve.D,Width=c.Width,Use=c.Use}).ToList();
    Check(result.RequiredAccessFailures==0&&result.ParkingAccessFailures==0&&result.Parcels.Any(l=>l.Kind==0),"walk/parking or empty plan");
    Check(FrontageNetwork.Missing(result,assets,8,1,details)==0&&FrontageNetwork.Missing(result,assets,8,1,details,preparedGraph:built)==0,
      "slab "+angle+" variant "+index+" "+details.FirstOrDefault());
    if(index<0||options.Variation.Accept(result))previous=result;
    Console.WriteLine("PASS slab "+angle+" variant "+index+" gate and built endpoints");
   }
  }
 }
 public static void Run(){var p=Plan();var before=Roads(24);var after=Roads(24);ConstructionGraph.RemoveCoveredJunctionStubs(p,after);Check(after.Count==1,"wide stub");
 var cross=Roads(24);cross.Add(new ConstructionEdge{A=new Point(0,-40),B=new Point(0,0),Use="aisle",Width=24});ConstructionGraph.RemoveCoveredJunctionStubs(p,cross);Check(cross.Count==3&&cross.Any(e=>e.A.Y==-40),"incoming branch lost");
 var narrow=Roads(8);ConstructionGraph.RemoveCoveredJunctionStubs(p,narrow);Check(narrow.Count==3,"narrow end");
 var longer=Roads(24,18);ConstructionGraph.RemoveCoveredJunctionStubs(p,longer);Check(longer.Count==3,"outside ribbon");
 var protectedPlan=Plan();protectedPlan.Parcels.Add(new Parcel{Kind=0,X=-5,Y=15,W=10,D=10,Access=new Point(0,12)});var access=Roads(24);ConstructionGraph.RemoveCoveredJunctionStubs(protectedPlan,access);Check(access.Count==3,"access");
 var branch=Roads(24);branch.Add(new ConstructionEdge{A=new Point(0,6),B=new Point(30,6),Use="aisle",Width=24});ConstructionGraph.RemoveCoveredJunctionStubs(p,branch);Check(branch.Count==4,"junctions");
 var mixed=Roads(24);mixed[0].Use="main";ConstructionGraph.RemoveCoveredJunctionStubs(p,mixed);Check(mixed.Count==3,"mixed role");
 var walk=Roads(24);walk.Add(new ConstructionEdge{A=new Point(0,6),B=new Point(0,30),Use="pedestrian",Width=2});ConstructionGraph.RemoveCoveredJunctionStubs(p,walk);Check(walk.Count==4,"walk");
 // Keep both crossing axes, including an 8m aisle whose edge meets a 4m tail.
 foreach(bool protect in new[]{false,true}){
  var layout=Plan();var leaf=new Point(4,2);
  void Line(Point a,Point b,double width=4)=>layout.Routes.Add(new PlanRoute{Use=width==4?"aisle":"aisleWide",Width=width,Points=new List<Point>{a,b}});
  Line(new Point(-20,0),new Point(6,0));Line(new Point(4,-20),leaf);Line(new Point(0,30),new Point(0,1),8);
  if(protect)layout.Parcels.Add(new Parcel{Kind=0,Access=leaf});
  var built=ConstructionGraph.Create(layout);
  Check(built.Count(e=>e.A.Length<.01||e.B.Length<.01)==(protect?0:3),"covered junction or protected access");
 }
 foreach(int obstacle in new[]{-1,0,2,4,5,9}){
  var layout=Plan();layout.Boundary=new List<Point>{new Point(-30,-30),new Point(30,-30),new Point(30,30),new Point(-30,30)};
  void Line(Point a,Point b)=>layout.Routes.Add(new PlanRoute{Use="aisle",Width=8,Points=new List<Point>{a,b}});
  Line(new Point(-20,0),new Point(5,0));Line(new Point(0,-20),new Point(0,5));Line(new Point(4,20),new Point(4,5));
  if(obstacle!=9)layout.Parcels.Add(new Parcel{Kind=1,X=0,Y=0,W=8,D=5});
  if(obstacle>=0&&obstacle!=9)layout.Parcels.Add(new Parcel{Kind=obstacle,X=7,Y=1,W=1,D=1});
  var built=ConstructionGraph.Create(layout);var hit=new Point(4,0);
  Check(built.Count(e=>(e.A-hit).Length<.01||(e.B-hit).Length<.01)==(obstacle<0?3:0),"width-aware raster reservation "+obstacle);
 }
 var integrated=Plan();foreach(var e in before)integrated.Routes.Add(new PlanRoute{Use=e.Use,Width=e.Width,Points=new List<Point>{e.A,e.B}});var generated=ConstructionCurves.Create(integrated);Check(generated.Count==1,"production");
 File.WriteAllText("docs/junction-stub-0123.json",Newtonsoft.Json.JsonConvert.SerializeObject(new{before,after,narrow,generated}));Console.WriteLine("PASS width24 covered6m stub 3->1; narrow/long/access/junction/mixed/walk preserved; production passed");}
}
