using System;
using System.Collections.Generic;
using System.Linq;
namespace ApartmentPlan {
public static class VillaGeometry {
 internal static double Overflow(double value)=>double.IsNaN(value)||double.IsInfinity(value)?0:Math.Round(Math.Max(0,Math.Min(4,value)),1,MidpointRounding.AwayFromZero);
 // A per-frame building test. Streets, entrances and reserved zones keep the
 // original polygon. Positive offsets use Euclidean distance at convex corners.
 internal sealed class LotBoundary {
  readonly IList<Point> site;
  readonly Point[] normals;
  readonly bool convex;
  readonly double limit;
  readonly double left,right,bottom,top;
  internal LotBoundary(IList<Point> polygon,double metres){
   site=polygon;limit=metres+1e-7;
   left=site.Min(p=>p.X)-limit;right=site.Max(p=>p.X)+limit;
   bottom=site.Min(p=>p.Y)-limit;top=site.Max(p=>p.Y)+limit;
   int winding=Math.Sign(Layout.SignedArea(site));convex=true;normals=new Point[site.Count];
   for(int i=0;i<site.Count;i++){
    var v=site[(i+1)%site.Count]-site[i];
    normals[i]=Unit(new Point(v.Y,-v.X))*winding;
    if(Layout.Cross(v,site[(i+2)%site.Count]-site[i])*winding< -1e-8)convex=false;
   }
  }
  internal bool Fits(Point[] box){
   foreach(var q in box)if(q.X<left||q.X>right||q.Y<bottom||q.Y>top)return false;
   if(!Layout.Inside((box[0]+box[2])*.5,site))return false;
   foreach(var q in box){
    if(Layout.Inside(q,site))continue;
    bool close=false;
    for(int i=0;i<site.Count;i++){
     var delta=Nearest(q,site[i],site[(i+1)%site.Count])-q;
     if(SiteFrame.Dot(delta,delta)<=limit*limit){close=true;break;}
    }
    if(!close)return false;
   }
   // The rounded offset of a convex polygon is convex. For a concave site
   // also bound the protrusion at every cut, including a notch between corners.
   if(convex)return true;
   for(int i=0;i<site.Count;i++){
    var a=site[i];var b=site[(i+1)%site.Count];
    double depth=0;
    foreach(var q in box)depth=Math.Max(depth,SiteFrame.Dot(q-a,normals[i]));
    if(depth<=limit)continue;
    if(Layout.Inside(a,box)||Layout.Inside(b,box))return false;
    for(int k=0;k<4;k++){
     var c=box[k];var d=box[(k+1)%4];
     if(Layout.Cross(b-a,c-a)*Layout.Cross(b-a,d-a)<0&&Layout.Cross(d-c,a-c)*Layout.Cross(d-c,b-c)<0)return false;
    }
   }
   return true;
  }
 }
 public static Point Unit(Point p)=>p.Length>.00001?p*(1/p.Length):new Point();
 public static Point Nearest(Point p,Point a,Point b){var d=b-a;double ll=SiteFrame.Dot(d,d);return ll<1e-8?a:a+d*Math.Max(0,Math.Min(1,SiteFrame.Dot(p-a,d)/ll));}
 public static Point[] Box(Point c,Point forward,double w,double d){
  var points=new Point[4];WriteBox(points,c,forward,w,d);return points;
 }
 internal static void WriteBox(Point[] points,Point c,Point forward,double w,double d){
  var side=new Point(forward.Y,-forward.X)*(w/2);var front=forward*(d/2);
  points[0]=c-side-front;points[1]=c+side-front;points[2]=c+side+front;points[3]=c-side+front;
 }
 // Project each vertex once per separating axis. This inner loop also runs
 // for rejected building candidates, so keep it free of iterator allocations.
 static void Project(IList<Point> vertices,Point axis,out double min,out double max){
  min=max=SiteFrame.Dot(vertices[0],axis);
  for(int i=1;i<vertices.Count;i++){
   double value=SiteFrame.Dot(vertices[i],axis);
   min=Math.Min(min,value);max=Math.Max(max,value);
  }
 }
 // Same separating axes and epsilon as the polygon test, without interface dispatch.
 internal static bool OverlapBoxes(Point[] a,Point[] b){
  if(a.Length!=4||b.Length!=4)return Overlap((IList<Point>)a,b);
  for(int side=0;side<2;side++){
   var v=side==0?a:b;
   for(int i=0;i<4;i++){
    var edge=v[(i+1)&3]-v[i];var axis=new Point(-edge.Y,edge.X);
    double lowA=SiteFrame.Dot(a[0],axis),highA=lowA,lowB=SiteFrame.Dot(b[0],axis),highB=lowB;
    for(int j=1;j<4;j++){
     double x=SiteFrame.Dot(a[j],axis),y=SiteFrame.Dot(b[j],axis);
     lowA=Math.Min(lowA,x);highA=Math.Max(highA,x);lowB=Math.Min(lowB,y);highB=Math.Max(highB,y);
    }
    if(highA<=lowB+.00001||highB<=lowA+.00001)return false;
   }
  }
  return true;
 }
 public static bool Overlap(IList<Point> a,IList<Point> b){
  for(int side=0;side<2;side++){
   var poly=side==0?a:b;
   for(int i=0;i<poly.Count;i++){
    var edge=poly[(i+1)%poly.Count]-poly[i];var axis=new Point(-edge.Y,edge.X);
    Project(a,axis,out double amin,out double amax);
    Project(b,axis,out double bmin,out double bmax);
    if(amax<=bmin+.00001||bmax<=amin+.00001)return false;
   }
  }
  return true;
 }
 public static bool Inside(IList<Point> shape,IList<Point> poly){
  for(int i=0;i<shape.Count;i++)if(!Layout.Inside(shape[i],poly))return false;
  for(int i=0;i<shape.Count;i++){var a=shape[i];var b=shape[(i+1)%shape.Count];if(!Layout.Inside((a+b)*.5,poly))return false;
   for(int j=0;j<poly.Count;j++){var c=poly[j];var d=poly[(j+1)%poly.Count];if(Layout.ProperCrossing(a,b,c,d))return false;}}
  return true;
 }
 // Array fast path for the four-corner boxes in the villa solvers.
 internal static Parcel BoxBounds(Point[] points,int kind=0){
  double x=points[0].X,y=points[0].Y,r=x,t=y;
  for(int i=1;i<points.Length;i++){var q=points[i];x=Math.Min(x,q.X);y=Math.Min(y,q.Y);r=Math.Max(r,q.X);t=Math.Max(t,q.Y);}
  return new Parcel{Kind=kind,X=x,Y=y,W=r-x,D=t-y};
 }
 public static Parcel Bounds(IList<Point> points,int kind=0)=>new Parcel{Kind=kind,X=points.Min(p=>p.X),Y=points.Min(p=>p.Y),W=points.Max(p=>p.X)-points.Min(p=>p.X),D=points.Max(p=>p.Y)-points.Min(p=>p.Y)};
 public static List<PlanBezier> Contour(IList<Point> poly,double offset){
  var vertices=new List<Point>();double winding=Layout.SignedArea(poly)>0?1:-1;
  for(int i=0;i<poly.Count;i++){var a=Unit(poly[i]-poly[(i+poly.Count-1)%poly.Count]);var b=Unit(poly[(i+1)%poly.Count]-poly[i]);var na=new Point(-a.Y,a.X)*winding;var nb=new Point(-b.Y,b.X)*winding;double den=1+SiteFrame.Dot(na,nb);if(den<.15)return new List<PlanBezier>();vertices.Add(poly[i]+(na+nb)*(offset/den));}
  var before=new Point[vertices.Count];var after=new Point[vertices.Count];
  for(int i=0;i<vertices.Count;i++){var prev=vertices[(i+vertices.Count-1)%vertices.Count]-vertices[i];var next=vertices[(i+1)%vertices.Count]-vertices[i];double trim=Math.Min(16,Math.Min(prev.Length,next.Length)*.3);before[i]=vertices[i]+Unit(prev)*trim;after[i]=vertices[i]+Unit(next)*trim;}
  var curves=new List<PlanBezier>();for(int i=0;i<vertices.Count;i++){var v=vertices[i];curves.Add(new PlanBezier{A=before[i],B=before[i]+(v-before[i])*.6666667,C=after[i]+(v-after[i])*.6666667,D=after[i]});int j=(i+1)%vertices.Count;curves.Add(new PlanBezier{A=after[i],B=after[i]+(before[j]-after[i])*(1d/3),C=after[i]+(before[j]-after[i])*(2d/3),D=before[j]});}return curves;
 }
 internal static int SampleSteps(PlanBezier curve,double step)=>Math.Max(2,(int)Math.Ceiling(((curve.B-curve.A).Length+(curve.C-curve.B).Length+(curve.D-curve.C).Length)/step));
 public static List<Point> Sample(PlanBezier curve,double step=2){
  int count=SampleSteps(curve,step);
  var points=new List<Point>(count+1);
  for(int i=0;i<=count;i++)points.Add(curve.At(i/(double)count));
  return points;
 }
 public static List<List<Point>> BoundarySides(IList<Point> poly){
  int n=poly.Count;var corners=Enumerable.Range(0,n).OrderByDescending(i=>1-SiteFrame.Dot(Unit(poly[i]-poly[(i+n-1)%n]),Unit(poly[(i+1)%n]-poly[i]))).Take(4).OrderBy(i=>i).ToArray();var sides=new List<List<Point>>();
  for(int k=0;k<corners.Length;k++){int end=corners[(k+1)%corners.Length];var side=new List<Point>{poly[corners[k]]};for(int i=(corners[k]+1)%n;i!=end;i=(i+1)%n)side.Add(poly[i]);side.Add(poly[end]);sides.Add(side);}return sides;
 }
 public static Point ChainMidpoint(IList<Point> side){double length=Enumerable.Range(1,side.Count-1).Sum(i=>(side[i]-side[i-1]).Length),run=0;for(int i=1;i<side.Count;i++){double d=(side[i]-side[i-1]).Length;if(run+d>=length/2)return side[i-1]+(side[i]-side[i-1])*((length/2-run)/d);run+=d;}return side[0];}
 public static double MidpointPenalty(IList<Point> boundary,Point point){var sides=BoundarySides(boundary);var side=sides.OrderBy(s=>Enumerable.Range(1,s.Count-1).Min(i=>(Nearest(point,s[i-1],s[i])-point).Length)).First();double length=Enumerable.Range(1,side.Count-1).Sum(i=>(side[i]-side[i-1]).Length);return(point-ChainMidpoint(side)).Length/Math.Max(1,length);}
 // Four boundary chains define a curvilinear grid independently of the arterials.
 public static List<PlanBezier> BoundaryGrid(IList<Point> poly,double inset,double spacing,double frontage=0,double houseDepth=0,double roadWidth=0,double setback=0)=>
  BoundaryGrid(poly,inset,spacing,frontage,houseDepth,roadWidth,setback,null);
 internal static List<PlanBezier> BoundaryGrid(IList<Point> poly,double inset,double spacing,double frontage,double houseDepth,double roadWidth,double setback,Func<Point,Point,double,bool> corridor){
  int n=poly.Count;var corners=Enumerable.Range(0,n).OrderByDescending(i=>1-SiteFrame.Dot(Unit(poly[i]-poly[(i+n-1)%n]),Unit(poly[(i+1)%n]-poly[i]))).Take(4).OrderBy(i=>i).ToArray();
  if(corners.Length<4)return new List<PlanBezier>();double winding=Layout.SignedArea(poly)>0?1:-1;var inner=new List<Point>();
  for(int i=0;i<n;i++){var a=Unit(poly[i]-poly[(i+n-1)%n]);var b=Unit(poly[(i+1)%n]-poly[i]);var na=new Point(-a.Y,a.X)*winding;var nb=new Point(-b.Y,b.X)*winding;double den=1+SiteFrame.Dot(na,nb);if(den<.15)return new List<PlanBezier>();inner.Add(poly[i]+(na+nb)*(inset/den));}
  List<Point> Chain(int from,int to){var result=new List<Point>{inner[from]};for(int i=(from+1)%n;i!=to;i=(i+1)%n)result.Add(inner[i]);result.Add(inner[to]);return result;}
  var bottom=Chain(corners[0],corners[1]);var right=Chain(corners[1],corners[2]);var top=Chain(corners[2],corners[3]);top.Reverse();var left=Chain(corners[3],corners[0]);left.Reverse();
  double Length(List<Point> a)=>a.Skip(1).Select((q,i)=>(q-a[i]).Length).Sum();
  Point Along(List<Point> a,double t){double target=Math.Max(0,Math.Min(1,t))*Length(a),run=0;for(int i=1;i<a.Count;i++){double d=(a[i]-a[i-1]).Length;if(target<=run+d||i==a.Count-1){double u=(target-run)/Math.Max(.001,d);var p0=a[Math.Max(0,i-2)];var p1=a[i-1];var p2=a[i];var p3=a[Math.Min(a.Count-1,i+1)];var m1=Unit(p2-p0)*d;var m2=Unit(p3-p1)*d;return p1*(2*u*u*u-3*u*u+1)+m1*(u*u*u-2*u*u+u)+p2*(-2*u*u*u+3*u*u)+m2*(u*u*u-u*u);}run+=d;}return a.Last();}
  Point Map(double u,double v){var blend=bottom[0]*((1-u)*(1-v))+bottom.Last()*(u*(1-v))+top[0]*((1-u)*v)+top.Last()*(u*v);return Along(bottom,u)*(1-v)+Along(top,u)*v+Along(left,v)*(1-u)+Along(right,v)*u-blend;}
  int cols=Math.Max(1,(int)Math.Floor((Length(bottom)+Length(top))*.5/spacing)),rows=Math.Max(1,(int)Math.Floor((Length(left)+Length(right))*.5/spacing));
  // Soft preference for blocks with at least a pair of buildable lots. Keep
  // the original division available; never reject a site for odd capacities.
  if(frontage>0&&houseDepth>0){
   double Score(int cx,int cy){double score=0;
    for(int i=0;i<cx;i++)for(int j=0;j<cy;j++){
     var a=Map(i/(double)cx,j/(double)cy);var b=Map((i+1d)/cx,j/(double)cy);var c=Map((i+1d)/cx,(j+1d)/cy);var d=Map(i/(double)cx,(j+1d)/cy);
     double w=Math.Max(0,Math.Min((b-a).Length,(c-d).Length)-roadWidth-2*setback),h=Math.Max(0,Math.Min((d-a).Length,(c-b).Length)-roadWidth-2*setback);
     double Fit(double x,double y){int along=(int)Math.Floor((x+.01)/frontage),rows=Math.Min(2,(int)Math.Floor((y+.01)/houseDepth));int capacity=along*rows;int paired=(along/2*2)*rows;if(rows==2)paired=capacity;
      double unused=x*y-capacity*frontage*houseDepth;return paired*2+(capacity-paired)*.25-unused/(frontage*houseDepth)*.2-(capacity<2?2:0);}
     // A long single-row strip must not outscore a distributed street grid.
     double narrow=Math.Max(0,houseDepth*2-Math.Min(w,h))/houseDepth;
     double longBlock=Math.Max(0,Math.Max(w,h)-Math.Max(80,frontage*6))/frontage;
     score+=Math.Max(Fit(w,h),Fit(h,w))-narrow*12-longBlock*12;
    }return score;
   }
   int baseCols=cols,baseRows=rows;double best=Score(cols,rows);
   for(int cx=Math.Max(1,baseCols-2);cx<=baseCols+2;cx++)for(int cy=Math.Max(1,baseRows-2);cy<=baseRows+2;cy++){
    double score=Score(cx,cy)-.5*(Math.Abs(cx-baseCols)+Math.Abs(cy-baseRows));if(score>best+.001){best=score;cols=cx;rows=cy;}
   }
  }
  // Elongated sites need a ladder, not small cells that are later pruned
  // into an uneven collection of short cross streets.
  double across=(Length(bottom)+Length(top))*.5,along=(Length(left)+Length(right))*.5;
  if(frontage>0&&Math.Max(across,along)>Math.Min(across,along)*2.2){
   double crossPitch=Math.Max(80,frontage*6);
   if(across>along){cols=Math.Max(1,(int)Math.Round(across/crossPitch));rows=Math.Max(1,(int)Math.Floor(along/(houseDepth*2+roadWidth)));}
   else{rows=Math.Max(1,(int)Math.Round(along/crossPitch));cols=Math.Max(1,(int)Math.Floor(across/(houseDepth*2+roadWidth)));}
  }
  var result=new List<PlanBezier>();
  void Curve(Func<double,Point> eval){const int parts=12;for(int i=0;i<parts;i++){double a=i/(double)parts,b=(i+1)/(double)parts,h=.0001;var p=eval(a);var q=eval(b);var da=(eval(Math.Min(1,a+h))-eval(Math.Max(0,a-h)))*(1/(Math.Min(1,a+h)-Math.Max(0,a-h)));var db=(eval(Math.Min(1,b+h))-eval(Math.Max(0,b-h)))*(1/(Math.Min(1,b+h)-Math.Max(0,b-h)));result.Add(new PlanBezier{A=p,B=p+da*((b-a)/3),C=q-db*((b-a)/3),D=q});}}
  void Street(Func<double,Point> path,bool interior){
   if(interior&&roadWidth>0){
    var a=path(0);var b=path(1);var chord=b-a;var axis=Unit(chord);
    // Keep endpoints on the perimeter street. Only replace mild boundary
    // curvature when the entire straight road ribbon fits inside the site.
    double bend=0,previous=0;bool monotone=true;
    for(int k=1;k<24;k++){
     var point=path(k/24d);double along=SiteFrame.Dot(point-a,axis);
     if(along<previous||along>chord.Length){monotone=false;break;}
     bend=Math.Max(bend,(Nearest(point,a,b)-point).Length);previous=along;
    }
    // Limit lateral movement to the centre of one buildable row or half a grid pitch.
    double shiftLimit=Math.Min(houseDepth+roadWidth/2,spacing/2);
    if(monotone&&bend>.01&&bend<=shiftLimit&&
       (corridor!=null?corridor(a,b,roadWidth):Inside(Box((a+b)*.5,new Point(-axis.Y,axis.X),chord.Length,roadWidth),poly))){
     Curve(t=>a+chord*t);return;
    }
   }
   Curve(path);
  }
  for(int i=0;i<=cols;i++){double u=i/(double)cols;Street(t=>Map(u,t),i>0&&i<cols);}
  for(int j=0;j<=rows;j++){double v=j/(double)rows;Street(t=>Map(t,v),j>0&&j<rows);}
  return result;
 }
 // At a junction only a continuation of an existing arm is eligible; occupied
 // directions and diagonal fifth arms are never manufactured. Mid-edge joins are perpendicular.
 public static List<Point> Approaches(VillaConnection gate){
  var arms=(gate.Arms??new List<Point>()).Where(a=>a.Length>.1).Select(Unit).ToList();
  if(gate.Junction){return arms.Select(a=>a*-1).Where(a=>!arms.Any(b=>SiteFrame.Dot(a,b)>.94)).ToList();}
  if(gate.Tangent.Length<.1)return new List<Point>();var t=Unit(gate.Tangent);return new List<Point>{new Point(-t.Y,t.X),new Point(t.Y,-t.X)};
 }
 public static bool RayEntry(Point origin,Point direction,IList<Point> boundary,out Point entry){double best=double.MaxValue;entry=default;
  for(int i=0;i<boundary.Count;i++){var a=boundary[i];var d=boundary[(i+1)%boundary.Count]-a;double cross=Layout.Cross(direction,d);if(Math.Abs(cross)<1e-8)continue;double t=Layout.Cross(a-origin,d)/cross,u=Layout.Cross(a-origin,direction)/cross;if(t>0&&t<best&&u>=0&&u<=1){var q=origin+direction*t;if(Layout.Inside(q+direction*.5,boundary)){best=t;entry=q;}}}return best<double.MaxValue;
 }
}
}
