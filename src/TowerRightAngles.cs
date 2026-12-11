using System;
using System.Collections.Generic;
using System.Linq;
namespace ApartmentPlan {
internal static class TowerRightAngles {
 static Point Far(ConstructionCourse road,Point at)=>road.Curve.A.Equals(at)?road.Curve.D:road.Curve.A;
 static Point Away(ConstructionCourse road,Point at){
  var c=road.Curve;return VillaGeometry.Unit(c.A.Equals(at)?c.B-c.A:c.C-c.D);
 }
 static void SetLine(ConstructionCourse road,Point at,Point joint){
  var far=Far(road,at);road.Curve=road.Curve.A.Equals(at)?TowerGeometry.Line(joint,far):TowerGeometry.Line(far,joint);road.Curved=false;
 }
 internal static bool Apply(Plan plan,List<ConstructionCourse> courses,IList<Point[]> excluded){
  var nodes=new Dictionary<Point,List<ConstructionCourse>>();
  foreach(var road in courses.Where(r=>r.Use!="pedestrian")){
   foreach(var q in new[]{road.Curve.A,road.Curve.D}){
    if(!nodes.TryGetValue(q,out var list))nodes[q]=list=new List<ConstructionCourse>();
    list.Add(road);
   }
  }
  var boundary=plan.Boundary.Select(plan.Local).ToList();
  var obstacles=plan.Parcels.Where(p=>p.Kind==0||p.Kind==6).Select(p=>p.PlacementOutline??p.Corners).ToList();
  if(excluded!=null)obstacles.AddRange(excluded);
  bool Fits(PlanBezier curve,ConstructionCourse branch,ConstructionCourse first,ConstructionCourse second){
   foreach(var other in courses){
    if(other==branch||other==first||other==second||other.Use=="pedestrian")continue;
    bool crossing=false;
    TowerJunctions.Crossings(curve,other.Curve,(s,t)=>{
     var q=curve.At(s);
     if((q-curve.A).Length>.001&&(q-curve.D).Length>.001||
        (q-other.Curve.A).Length>.001&&(q-other.Curve.D).Length>.001)crossing=true;
    });
    if(crossing)return false;
   }
   double width=branch.Width;
   var points=VillaGeometry.Sample(curve,.5);
   for(int i=1;i<points.Count;i++){
    var a=plan.Local(points[i-1]);var b=plan.Local(points[i]);var delta=b-a;
    var ribbon=VillaGeometry.Box((a+b)*.5,VillaGeometry.Unit(delta),width-.02,delta.Length);
    if(boundary.Count>=3&&!VillaGeometry.Inside(ribbon,boundary)||obstacles.Any(o=>VillaGeometry.Overlap(ribbon,o)))return false;
   }
   return true;
  }
  PlanBezier AlignHandle(ConstructionCourse road,Point at,Point direction){
   var c=road.Curve;bool start=c.A.Equals(at);var offset=Far(road,at)-at;
   double handle=Math.Min(Math.Abs(SiteFrame.Dot(offset,direction))*.5,((start?c.B:c.C)-at).Length);
   var control=at+direction*handle;
   return new PlanBezier{A=c.A,B=start?control:c.B,C=start?c.C:control,D=c.D};
  }
  bool changed=false;
  foreach(var node in nodes){
   var arms=node.Value;var at=node.Key;if(arms.Count!=3&&arms.Count!=4)continue;
   // Prefer the straight through road over a fillet sharing its tangent.
   ConstructionCourse first=null,second=null;double best=double.NegativeInfinity;
   for(int i=0;i<arms.Count;i++)for(int j=0;j<i;j++){
    var a=arms[i];var b=arms[j];var dot=SiteFrame.Dot(Away(a,at),Away(b,at));
    if(dot>-.8661)continue;
    double score=(dot<-.9999?16:0)+(a.Use==b.Use?4:0)+(a.Use=="main"&&b.Use=="main"?4:0)+(a.Curved?0:1)+(b.Curved?0:1)-dot;
    if(score>best){first=a;second=b;best=score;}
   }
   if(first==null)continue;
   var axis=Away(first,at);var reverse=Away(second,at);
   if(SiteFrame.Dot(axis,reverse)>-.999999){
    // Where the entrance and aisle meet on a slight kink, retain the main
    // road bearing. Two equal arms share their through bearing symmetrically.
    axis=first.Use=="main"?axis:second.Use=="main"?reverse*-1:VillaGeometry.Unit(axis-reverse);
    var throughA=AlignHandle(first,at,axis);var throughB=AlignHandle(second,at,axis*-1);
    if(!Fits(throughA,first,first,second)||!Fits(throughB,second,first,second))continue;
    first.Curve=throughA;first.Curved=!TowerConstruction.Straight(throughA);
    second.Curve=throughB;second.Curved=!TowerConstruction.Straight(throughB);changed=true;
   }
   var normal=new Point(-axis.Y,axis.X);
   foreach(var branch in arms){
    if(branch==first||branch==second||branch.Use!="aisle")continue;
    if(Math.Abs(SiteFrame.Dot(Away(branch,at),axis))<.001)continue;
    var c=branch.Curve;var far=Far(branch,at);var offset=far-at;
    var foot=at+axis*SiteFrame.Dot(offset,axis);
    // Remove the terminal fillet altogether when the incoming straight meets
    // this through span at a right angle. Keep both outer host endpoints fixed.
    if(arms.Count==3&&!first.Curved&&!second.Curved&&first.Use==second.Use&&first.Width==second.Width&&
       (foot-at).Length<=branch.Width+.001&&
       (VillaGeometry.Nearest(foot,Far(first,at),Far(second,at))-foot).Length<.001&&
       (foot-Far(first,at)).Length>.1&&(foot-Far(second,at)).Length>.1&&
       (far-foot).Length>.5&&Math.Abs(SiteFrame.Dot(Away(branch,far),axis))<.002){
     var line=TowerGeometry.Line(far,foot);
     if(Fits(line,branch,first,second)){
      SetLine(first,at,foot);SetLine(second,at,foot);SetLine(branch,at,foot);changed=true;continue;
     }
    }
    // An oblique approach or a curved through road keeps the existing node.
    // Change only the approaching handle; the far endpoint and tangent stay fixed.
    double lateral=SiteFrame.Dot(offset,normal);
    if(Math.Abs(lateral)<.1)continue;
    var corrected=AlignHandle(branch,at,normal*Math.Sign(lateral));
    if(Fits(corrected,branch,first,second)){branch.Curve=corrected;branch.Curved=!TowerConstruction.Straight(corrected);changed=true;}
   }
  }
  return changed;
 }
}
}
