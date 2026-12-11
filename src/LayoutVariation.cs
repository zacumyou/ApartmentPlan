using System;
using System.Collections.Generic;
using System.Linq;
namespace ApartmentPlan {
// Snapshot only building centres in the fixed site frame. No reference to a live
// plan, its game objects, or a growing chain of earlier alternatives.
internal sealed class LayoutVariation {
 internal sealed class Centres {
  readonly SpatialLookup<Point> grid=new SpatialLookup<Point>(16);
  internal readonly int Count,InitialCount;
  internal Centres(Plan plan){
   foreach(var lot in plan.Parcels)if(lot.Kind==0){
    var c=new Point(lot.X+lot.W*.5,lot.Y+lot.D*.5);
    grid.Add(c,c.X,c.Y,c.X,c.Y);Count++;
   }
   InitialCount=plan.PreviousCentres?.InitialCount??Count;
  }
  internal bool Near(Point c,double radius)=>grid.Any(c.X-radius,c.Y-radius,c.X+radius,c.Y+radius,
   old=>(old.X-c.X)*(old.X-c.X)+(old.Y-c.Y)*(old.Y-c.Y)<=radius*radius);
 }
 readonly Centres current,earlier;
 readonly int access,parking;
 internal readonly int Sequence;
 internal LayoutVariation(Plan plan,int sequence){
  current=new Centres(plan);earlier=plan.PreviousCentres;Sequence=sequence;
  access=plan.RequiredAccessFailures;parking=plan.ParkingAccessFailures;
 }
 internal int Scan(int i,int size,int stride,bool horizontal){
  bool reverse=horizontal?Sequence%3!=2:Sequence%3!=1;
  return reverse?2+((size-3)/stride)*stride-i:i;
 }
 static Point Center(Parcel p)=>new Point(p.X+p.W*.5,p.Y+p.D*.5);
 static double Radius(Parcel p)=>Math.Max(2,Math.Min(9,Math.Min(p.W,p.D)*.32));
 // Prefer a new location over reusing the last two locations, but never
 // earn a better score simply by omitting lots.
 internal bool Fresh(Parcel p)=>!current.Near(Center(p),Radius(p));
 internal double Score(List<Parcel> lots){
  double score=lots.Count;
  foreach(var p in lots){
   var c=Center(p);var r=Radius(p);
   if(current.Near(c,r))score-=.52;
   if(earlier!=null&&earlier.Near(c,r))score-=.24;
  }
  return score;
 }
 internal bool Enough(int n)=>n>0&&n*5>=Math.Max(current.InitialCount,current.Count)*4;
 internal bool Accept(Plan result){
  if(result==null||result.RequiredAccessFailures>access||result.ParkingAccessFailures>parking)return false;
  int n=0,changed=0;
  foreach(var p in result.Parcels)if(p.Kind==0){
   n++;if(!current.Near(Center(p),Radius(p)))changed++;
  }
  if(!Enough(n)||changed*8<n)return false;
  result.PreviousCentres=current;
  return true;
 }
}
}
