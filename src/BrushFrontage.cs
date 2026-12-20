using System;
using System.Collections.Generic;
using System.Linq;

namespace ApartmentPlan {
// Brush routes are evaluated on the live street, not the catalog item's
// default cross section. All points and widths here are world metres.
internal static class BrushFrontage {
 internal static double Reach(double setting)=>setting+2*BrushSelection.Cell;
 // Confirm the original painted cell comes near this curb before allowing
 // the extra distance due to rasterisation and smoothing. Reject the far
 // side of a parallel street or a road entirely outside the painted block.
 internal static bool Touches(BrushSelection brush,Point road,double width,Point boundary,double setting){
  double half=width*.5;var towards=boundary-road;
  if(towards.Length>half+Reach(setting)||towards.Length<half-.1)return false;
  var curb=road+VillaGeometry.Unit(towards)*half;
  double radius=Math.Max(BrushSelection.Cell+.25,setting);
  int l=BrushSelection.Index(curb.X-radius),r=BrushSelection.Index(curb.X+radius);
  int b=BrushSelection.Index(curb.Y-radius),t=BrushSelection.Index(curb.Y+radius);
  for(int y=b;y<=t;y++)for(int x=l;x<=r;x++){
   if(!brush.Has(x,y))continue;
   double dx=Math.Max(0,Math.Abs((x+.5)*BrushSelection.Cell-curb.X)-BrushSelection.Cell*.5);
   double dy=Math.Max(0,Math.Abs((y+.5)*BrushSelection.Cell-curb.Y)-BrushSelection.Cell*.5);
   if(dx*dx+dy*dy<=radius*radius)return true;
  }
  return false;
 }
 // Search contiguous frontage runs, including short overlaps near the ends
 // of long sides. Prefer the middle of each run over junction-adjacent tips.
 internal static List<VillaConnection> Find(BrushSelection brush,List<Point> boundary,List<PlanRoute> roads,double setting){
  var offers=new List<(VillaConnection gate,double span,double width)>();
  double sign=Layout.SignedArea(boundary)>0?1:-1;
  foreach(var street in roads){
   var pts=street.Points;double half=street.Width*.5;
   var run=new List<VillaConnection>();
   void Flush(){
    if(run.Count==0)return;
    var gate=run[run.Count/2];
    double span=(run[0].Road-run[run.Count-1].Road).Length;
    offers.Add((gate,span,street.Width));run.Clear();
   }
   for(int k=0;k<pts.Count;k++){
    var road=pts[k];var tangent=VillaGeometry.Unit(pts[Math.Min(k+1,pts.Count-1)]-pts[Math.Max(0,k-1)]);
    double nearest=half+Reach(setting);Point edge=default,inward=default;int side=-1;
    for(int i=0;i<boundary.Count;i++){
     var a=boundary[i];var d=boundary[(i+1)%boundary.Count]-a;
     double u=Math.Max(0,Math.Min(1,SiteFrame.Dot(road-a,d)/SiteFrame.Dot(d,d)));
     var q=a+d*u;double distance=(road-q).Length;
     if(distance>nearest)continue;
     nearest=distance;side=i;edge=q;inward=VillaGeometry.Unit(new Point(-d.Y,d.X))*sign;
    }
    if(side<0||tangent.Length<.5||SiteFrame.Dot(edge-road,inward)<.5*nearest||
       !Touches(brush,road,street.Width,edge,setting)||!Layout.Inside(edge+inward*4,boundary)||
       Layout.Inside(road,boundary)){Flush();continue;}
    run.Add(new VillaConnection{Road=road,Boundary=edge,Tangent=tangent,Side=side});
   }
   Flush();
  }
  var gates=new List<VillaConnection>();
  foreach(var offer in offers.OrderByDescending(v=>v.span).ThenBy(v=>v.gate.Road.X).ThenBy(v=>v.gate.Road.Y)){
   if(gates.Any(c=>(c.Boundary-offer.gate.Boundary).Length<Math.Max(20,offer.width*2)))continue;
   gates.Add(offer.gate);if(gates.Count==64)break;
  }
  return gates;
 }
}
internal sealed class BrushDelay {
 double due;
 internal bool Pending {get;private set;}
 internal void Cancel()=>Pending=false;
 internal void Release(double now){due=now+.8;Pending=true;}
 internal bool Take(double now,bool busy){
  if(!Pending||busy||now<due)return false;
  Pending=false;return true;
 }
}
}
