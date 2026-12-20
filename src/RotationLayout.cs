using System;
using System.Collections.Generic;
using System.Linq;

namespace ApartmentPlan {
public static class RotationLayout {
 // The calculation runs on a private snapshot. An unusable trial never replaces the draft.
 public static bool CanUse(Plan plan,IEnumerable<Asset> assets,LayoutOptions options){
  if(plan==null||!plan.Parcels.Any(p=>p.Kind==0)||plan.RequiredAccessFailures>0||
     plan.ParkingAccessFailures>0||plan.ReferenceStreetsOnly())return false;
  return FrontageNetwork.Missing(plan,assets,options.ParkingAisle,options.ParkingPavingMargin)==0;
 }
 public static bool Manual(Plan plan,Parcel lot)=>lot.Kind==0&&(plan.AllRotation+lot.ManualRotation)%360!=0;
 public static Point OriginalFront(Plan plan,Parcel lot,Asset asset){
  double a=-(plan.AllRotation+lot.ManualRotation)*Math.PI/180;
  var f=BuildingPlacement.Forward(lot,asset);
  return Center(lot)-(lot.RotationShift??default)+new Point(f.X*Math.Cos(a)-f.Y*Math.Sin(a),f.X*Math.Sin(a)+f.Y*Math.Cos(a))*(asset.Depth*.5);
 }
 static Point Center(Parcel p)=>new Point(p.X+p.W*.5,p.Y+p.D*.5);
 static void Move(Parcel lot,Point shift){
  lot.X+=shift.X;lot.Y+=shift.Y;
  var outline=lot.PlacementOutline;
  if(outline!=null){
   for(int i=0;i<outline.Length;i++)outline[i]+=shift;
   if(lot.CompactBounds!=null)lot.CompactBounds=VillaGeometry.BoxBounds(outline);
  }
 }
 // Re-evaluate from the authored slot on every edit. Moving a slider back
 // and forth must not walk a building across the site.
 public static int Apply(Plan plan,IEnumerable<Asset> catalog,IList<ManualZone> zones,int degrees,int index=-1){
  var assets=new Dictionary<string,Asset>();
  foreach(var a in catalog)if(a.Id!=null&&!assets.ContainsKey(a.Id))assets.Add(a.Id,a);
  return ApplyIndexed(plan,assets,zones,degrees,index);
 }
 internal static int ApplyIndexed(Plan plan,Dictionary<string,Asset> assets,IList<ManualZone> zones,int degrees,int index){
  if(degrees<0||degrees>360||index< -1||index>=plan.Parcels.Count)return -1;
  var targets=index<0?plan.Parcels.Where(p=>p.Kind==0).ToList():new List<Parcel>{plan.Parcels[index]};
  if(targets.Count==0||targets[0].Kind!=0)return -1;
  int delta=degrees-(index<0?plan.AllRotation:targets[0].ManualRotation);
  if(delta==0)return 0;
  foreach(var lot in targets){
   if(lot.AssetId==null||!assets.TryGetValue(lot.AssetId,out var asset))return -1;
   BuildingPlacement.Forward(lot,asset);
  }
  foreach(var lot in targets){
   if(lot.RotationShift.HasValue){Move(lot,lot.RotationShift.Value*-1);lot.RotationShift=null;}
   BuildingPlacement.Rotate(lot,assets[lot.AssetId],delta);
  }
  if(index<0)plan.AllRotation=degrees;else targets[0].ManualRotation=degrees;
  if(!targets.Any(p=>Manual(plan,p)))return 0;
  var site=plan.Boundary.Select(plan.Local).ToList();
  var excluded=zones?.Select(z=>z.Points.Select(plan.Local).ToList()).ToList();
  var grid=new SpatialLookup<Box>(32);
  var boxes=new Dictionary<Parcel,Box>();
  void Add(Box b,double pad=0){
   double x=b.Radius(new Point(1,0))+pad,y=b.Radius(new Point(0,1))+pad;
   grid.Add(b,b.C.X-x,b.C.Y-y,b.C.X+x,b.C.Y+y);
  }
  foreach(var p in plan.Parcels){
   if(p.Kind==0&&p.AssetId!=null&&assets.TryGetValue(p.AssetId,out var a)){
    var b=new Box(Center(p),BuildingPlacement.Forward(p,a),a.GeometryWidth>0?a.GeometryWidth:a.Width,a.GeometryDepth>0?a.GeometryDepth:a.Depth);
    boxes[p]=b;Add(b,Limit);
   }else if(p.Kind==0||p.Kind==1||p.Kind==2||p.Kind==3||p.Kind==5||p.Kind==6){
    if(p.PlacementOutline?.Length==4){
     var q=p.PlacementOutline;
     Add(new Box((q[0]+q[2])*.5,VillaGeometry.Unit(q[3]-q[0]),(q[1]-q[0]).Length,(q[3]-q[0]).Length));
    }else Add(new Box(Center(p),new Point(0,1),p.W,p.D));
   }
  }
  foreach(var route in plan.Routes.Concat(plan.ConstructionRoutes)){
   if(route.Width<=0||route.Use=="pedestrian")continue;
   for(int i=1;i<route.Points.Count;i++){
    var a=route.Points[i-1];var b=route.Points[i];double length=(b-a).Length;
    if(length>.001)Add(new Box((a+b)*.5,(b-a)*(1/length),route.Width,length));
   }
  }
  var seen=new HashSet<Box>();var near=new List<Box>();
  int moved=0;
  foreach(var lot in targets){
   if(!Manual(plan,lot))continue;
   var box=boxes[lot];
   double r=Limit+box.W+box.D;
   seen.Clear();near.Clear();bool conflict=false;
   foreach(var n in grid.Within(box.C.X-r,box.C.Y-r,box.C.X+r,box.C.Y+r,seen)){
    if(n==box||(n.C-box.C).Length>r+n.W+n.D)continue;
    near.Add(n);
    if(!conflict&&box.Hits(n,default))conflict=true;
   }
   if(!conflict)continue;
   var shift=Closest(box,near,site,excluded);
   if(shift.Length<.001)continue;
   Move(lot,shift);box.C+=shift;lot.RotationShift=shift;moved++;
  }
  return moved;
 }
 const double Limit=6;
 sealed class Box {
  internal Point C;internal readonly Point F,S;internal readonly double W,D;
  internal Box(Point c,Point f,double w,double d){C=c;F=f;S=new Point(f.Y,-f.X);W=w*.5;D=d*.5;}
  internal double Radius(Point axis)=>W*Math.Abs(SiteFrame.Dot(S,axis))+D*Math.Abs(SiteFrame.Dot(F,axis));
  // Least travel along a ray to leave an overlapping rectangle, using both boxes' axes.
  internal bool Hits(Box other,Point offset)=>Exit(other,offset,default)>0;
  internal double Exit(Box other,Point offset,Point ray){
   var gap=C+offset-other.C;
   double Along(Point axis){
    double r=Radius(axis)+other.Radius(axis),d=SiteFrame.Dot(gap,axis);
    if(Math.Abs(d)>=r-.0001)return 0;
    double v=SiteFrame.Dot(ray,axis);
    return Math.Abs(v)<1e-8?double.PositiveInfinity:(Math.Sign(v)*(r+.015)-d)/v;
   }
   double t=Along(S);if(t<=0)return 0;
   t=Math.Min(t,Along(F));if(t<=0)return 0;
   t=Math.Min(t,Along(other.S));return t<=0?0:Math.Min(t,Along(other.F));
  }
 }
 static Point Closest(Box box,List<Box> near,List<Point> site,List<List<Point>> excluded){
  double best=Limit+.0001;Point result=default;
  for(int i=0;i<16;i++){
   double angle=i*Math.PI/8;
   var dir=box.S*Math.Cos(angle)+box.F*Math.Sin(angle);double t=0;
   for(int pass=0;pass<5&&t<best;pass++){
    double advance=0;
    foreach(var n in near){
     advance=Math.Max(advance,box.Exit(n,dir*t,dir));
     if(t+advance>=best)break;
    }
    if(advance>0){t+=advance;continue;}
    var c=box.C+dir*t;
    if(!Layout.Inside(c,site))break;
    var shape=VillaGeometry.Box(c,box.F,2*box.W,2*box.D);
    // A clipped corner of the lot is not a reason to reject a rotation.
    if(shape.Any(q=>!Layout.Inside(q,site)&&TowerGeometry.Distance(q,site)>1.5))break;
    if(excluded!=null&&excluded.Any(z=>z.Count>=3&&(shape.Any(q=>Layout.Inside(q,z))||z.Any(q=>Layout.Inside(q,shape))||Crosses(shape,z))))break;
    best=t;result=dir*t;break;
   }
  }
  return result;
 }
 static bool Crosses(Point[] shape,List<Point> poly){
  for(int i=0;i<shape.Length;i++)for(int j=0;j<poly.Count;j++){
   var a=shape[i];var b=shape[(i+1)%shape.Length];var c=poly[j];var d=poly[(j+1)%poly.Count];
   if(Layout.Cross(b-a,c-a)*Layout.Cross(b-a,d-a)<0&&Layout.Cross(d-c,a-c)*Layout.Cross(d-c,b-c)<0)return true;
  }
  return false;
 }
}
}
