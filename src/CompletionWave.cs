using System;
using System.Collections.Generic;
namespace ApartmentPlan {
// One short-lived world-space pulse per city. Only the boundary survives the
// construction tool resetting its draft. No entities or materials are created.
internal sealed class CompletionWave {
 internal struct Stroke {
  internal Point A,B,C,D;
  internal double Width,R,G,Blu,Alpha;
 }
 const double Tau=Math.PI*2;
 internal readonly List<Stroke> Strokes=new List<Stroke>(256);
 readonly List<double> angles=new List<double>(64);
 Point[] polygon;
 internal Point Center,Min,Max;
 internal float Height;
 internal bool Placed;
 internal double Radius;
 internal double Duration=>Placed?1.85:1.35;
 double started;
 internal void Clear(){polygon=null;Strokes.Clear();}
 internal bool Active(double now)=>polygon!=null&&now>=started&&now-started<Duration;
 internal void Start(Plan plan,float elevation,bool placed,double now){
  if(plan==null||plan.Boundary.Count<3||(!placed&&(plan.RequiredAccessFailures>0||plan.ParkingAccessFailures>0)))return;
  if(!placed&&Active(now))return;
  var lot=plan.Parcels.Find(h=>h.Kind==0);
  if(lot==null)return;
  var vertices=plan.Boundary;
  var origin=vertices[0];Point sum=default;double area=0;
  Min=Max=origin;
  for(int i=0;i<vertices.Count;i++){
   var v=vertices[i];var a=v-origin;var b=vertices[(i+1)%vertices.Count]-origin;
   double k=Layout.Cross(a,b);area+=k;sum+=(a+b)*k;
   Min=new Point(Math.Min(Min.X,v.X),Math.Min(Min.Y,v.Y));
   Max=new Point(Math.Max(Max.X,v.X),Math.Max(Max.Y,v.Y));
  }
  if(Math.Abs(area)<1e-6)return;
  Center=origin+sum*(1/(3*area));
  // In a U-shaped block the area centroid can be outside the plan.
  if(!Layout.Inside(Center,vertices)){
   double nearest=double.MaxValue;var target=Center;
   foreach(var h in plan.Parcels){
    if(h.Kind!=0)continue;
    var q=plan.World(new Point(h.X+h.W*.5,h.Y+h.D*.5));double d=(q-target).Length;
    if(d<nearest&&Layout.Inside(q,vertices)){nearest=d;Center=q;}
   }
   if(nearest==double.MaxValue)return;
  }
  Radius=0;polygon=vertices.ToArray();
  foreach(var v in polygon)Radius=Math.Max(Radius,(v-Center).Length);
  Height=elevation;Placed=placed;started=now;
 }
 static double Smooth(double x){x=Math.Max(0,Math.Min(1,x));return x*x*(3-2*x);}
 internal void Sample(double now){
  Strokes.Clear();
  if(!Active(now))return;
  double t=(now-started)/Duration;
  double u=1-Math.Pow(1-t,1.65);
  double power=Smooth(t/.085)*(1-Smooth((t-.58)/.42));
  double r=Radius*(.012+u*1.035);
  // Soft colour trail, then a bright, narrow crest. A second crest only
  // follows the final placement, with a short delay instead of a flash.
  if(Placed)Ring(r-Radius*.153,power*.46,t,true);
  Ring(r,power,t,false);
 }
 void Ring(double r,double power,double t,bool echo){
  if(r<.25||power<.004)return;
  angles.Clear();angles.Add(0);angles.Add(Tau);
  // Exact circle/edge intersections split the ring into visible arcs, even
  // when a concave site cuts it several times in the same quadrant.
  for(int i=0;i<polygon.Length;i++){
   var a=polygon[i]-Center;var d=polygon[(i+1)%polygon.Length]-polygon[i];
   double l=SiteFrame.Dot(d,d);if(l<1e-12)continue;
   double foot=-SiteFrame.Dot(a,d)/l;
   var q=a+d*foot;double discriminant=(r*r-SiteFrame.Dot(q,q))/l;
   if(discriminant<0)continue;
   double h=Math.Sqrt(discriminant);
   for(int side=-1;side<=1;side+=2){
    double f=foot+side*h;if(f<0||f>1)continue;
    var hit=a+d*f;double angle=Math.Atan2(hit.Y,hit.X);
    angles.Add(angle<0?angle+Tau:angle);
   }
  }
  angles.Sort();
  double scale=Math.Min(r*.48,Math.Max(.65,Math.Min(8,Radius*.037)));
  for(int j=1;j<angles.Count;j++){
   double start=angles[j-1],span=angles[j]-start;
   if(span*r<.015||!Layout.Inside(Center+Unit(start+span*.5)*r,polygon))continue;
   int count=(int)Math.Ceiling(span/(Tau/24));double step=span/count;
   double handle=r*4/3*Math.Tan(step*.25);
   for(int i=0;i<count;i++){
    var a=Unit(start+i*step);var b=Unit(start+(i+1)*step);
    var p=Center+a*r;var q=Center+b*r;
    var arc=new Stroke{A=p,B=p+new Point(-a.Y,a.X)*handle,C=q-new Point(-b.Y,b.X)*handle,D=q};
    double mix=.5+.5*Math.Sin(2*(start+(i+.5)*step)-t*4);
    double red=Placed?.08+.12*mix:.16+.43*mix;
    double green=Placed?.78+.22*mix:.88-.46*mix;
    double blue=Placed?1-.29*mix:1;
    Layer(arc,scale*2.8,red,green,blue,power*.08);
    Layer(arc,scale*1.62,red,green,blue,power*.16);
    Layer(arc,scale*.78,red,green,blue,power*.38);
    Layer(arc,scale*(echo?.15:.24),.66+.34*red,.76+.24*green,blue*.32+.68,power*.92);
   }
  }
 }
 static Point Unit(double a)=>new Point(Math.Cos(a),Math.Sin(a));
 void Layer(Stroke arc,double width,double r,double g,double b,double alpha){
  arc.Width=width;arc.R=r;arc.G=g;arc.Blu=b;arc.Alpha=alpha;Strokes.Add(arc);
 }
}
}
