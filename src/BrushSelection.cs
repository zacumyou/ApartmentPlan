using System;
using System.Collections.Generic;
using System.Linq;

namespace ApartmentPlan {
// Grid coordinates are world-aligned so changing the camera or stroke direction
// never moves an already selected cell.
internal sealed class BrushSelection {
 internal const int Cell=4;
 internal const int MaxCells=62500; // existing 1 km² site limit
 internal const int HoleCells=4;
 internal int Count {get;private set;}
 internal int Version {get;private set;}
 readonly Dictionary<(int y,int block),ulong> occupied=new Dictionary<(int,int),ulong>();
 // Counterclockwise edges with selected land on their left.
 readonly HashSet<(int x,int y,int d)> border=new HashSet<(int,int,int)>();
 static readonly int[] X={1,0,-1,0},Y={0,1,0,-1};
 readonly HashSet<(int x,int y)> pending=new HashSet<(int,int)>();
 readonly List<(int x,int y)> queue=new List<(int,int)>();
 int xmin,xmax,ymin,ymax;
 internal bool Limited {get;private set;}
 readonly List<List<(int x,int y)>> strokes=new List<List<(int,int)>>();
 List<(int x,int y)> stroke;
 internal void EndStroke(){stroke=null;}
 internal bool Undo(){
  EndStroke();if(strokes.Count==0)return false;
  var previous=strokes[strokes.Count-1];strokes.RemoveAt(strokes.Count-1);
  foreach(var q in previous){
   var key=(q.y,q.x>>6);ulong remaining=occupied[key]&~(1UL<<(q.x&63));
   if(remaining==0)occupied.Remove(key);else occupied[key]=remaining;
   Count--;Toggle(q.x+1,q.y,2);Toggle(q.x+1,q.y+1,3);
   Toggle(q.x,q.y+1,0);Toggle(q.x,q.y,1);
  }
  if(Count>0){xmin=ymin=int.MaxValue;xmax=ymax=int.MinValue;
   foreach(var batch in strokes)foreach(var q in batch){xmin=Math.Min(xmin,q.x);xmax=Math.Max(xmax,q.x);ymin=Math.Min(ymin,q.y);ymax=Math.Max(ymax,q.y);}
  }
  Limited=false;Version++;return true;
 }
 internal bool StillDry(Func<int,int,bool> blocked){foreach(var batch in strokes)foreach(var cell in batch)if(blocked(cell.x,cell.y))return false;return true;}
 internal bool Has(int x,int y)=>occupied.TryGetValue((y,x>>6),out ulong bits)&&(bits&(1UL<<(x&63)))!=0;
 internal static int Index(double v)=>(int)Math.Floor(v/Cell);
 internal bool Stamp(Point center,double radius,Func<int,int,bool> blocked){
  pending.Clear();queue.Clear();
  int seedX=Index(center.X),seedY=Index(center.Y);bool first=Count==0;
  if(!first&&(center.X+radius<(xmin-.5)*Cell||center.X-radius>(xmax+1.5)*Cell||
              center.Y+radius<(ymin-.5)*Cell||center.Y-radius>(ymax+1.5)*Cell))return false;
  if(first&&blocked(seedX,seedY))return false;
  for(int y=Index(center.Y-radius);y<=Index(center.Y+radius);y++){
   double dy=(y+.5)*Cell-center.Y,span=Math.Sqrt(Math.Max(0,radius*radius-dy*dy));
   if(Math.Abs(dy)>radius)continue;
   int left=(int)Math.Ceiling((center.X-span)/Cell-.5),right=(int)Math.Floor((center.X+span)/Cell-.5);
   for(int block=left>>6;block<=right>>6;block++){
    int lo=Math.Max(left,block*64),hi=Math.Min(right,block*64+63);
    ulong mask=(ulong.MaxValue<<(lo&63))&(ulong.MaxValue>>(63-(hi&63)));
    occupied.TryGetValue((y,block),out ulong bits);
    if((mask&~bits)==0)continue;
    for(int x=lo;x<=hi;x++){
     if((bits&(1UL<<(x&63)))!=0||blocked(x,y))continue;
     pending.Add((x,y));
     if(first?x==seedX&&y==seedY:Has(x-1,y)||Has(x+1,y)||Has(x,y-1)||Has(x,y+1))queue.Add((x,y));
    }
   }
  }
  foreach(var seed in queue)pending.Remove(seed);
  for(int i=0;i<queue.Count;i++){
   var q=queue[i];
   for(int d=0;d<4;d++){var v=(q.x+X[d],q.y+Y[d]);if(pending.Remove(v))queue.Add(v);}
  }
  if(queue.Count==0)return false;
  int l=first?seedX:xmin,r=first?seedX:xmax,b=first?seedY:ymin,t=first?seedY:ymax;
  foreach(var q in queue){l=Math.Min(l,q.x);r=Math.Max(r,q.x);b=Math.Min(b,q.y);t=Math.Max(t,q.y);}
  if((r-l+1)*Cell>2048||(t-b+1)*Cell>2048||Count+queue.Count>MaxCells){Limited=true;return false;}
  xmin=l;xmax=r;ymin=b;ymax=t;Limited=false;
  if(stroke==null){stroke=new List<(int,int)>();strokes.Add(stroke);}
  stroke.AddRange(queue);
  foreach(var q in queue){
   var key=(q.y,q.x>>6);occupied.TryGetValue(key,out ulong bits);occupied[key]=bits|(1UL<<(q.x&63));Count++;
   Toggle(q.x,q.y,0);Toggle(q.x+1,q.y,1);Toggle(q.x+1,q.y+1,2);Toggle(q.x,q.y+1,3);
  }
  Version++;return true;
 }
 void Toggle(int x,int y,int d){if(!border.Remove((x+X[d],y+Y[d],(d+2)%4)))border.Add((x,y,d));}
 internal IEnumerable<(Point a,Point b)> Lines(){
  foreach(var e in border){
   int dx=X[e.d],dy=Y[e.d];if(border.Contains((e.x-dx,e.y-dy,e.d)))continue;
   int x=e.x+dx,y=e.y+dy;while(border.Contains((x,y,e.d))){x+=dx;y+=dy;}
   yield return (new Point(e.x*Cell,e.y*Cell),new Point(x*Cell,y*Cell));
  }
 }
 // Opposite vertical border edges delimit contiguous horizontal fill strips.
 internal IEnumerable<(Point a,Point b,int width)> Strips(){
  var rows=new Dictionary<int,List<int>>();
  foreach(var e in border){
   if((e.d&1)==0)continue;int y=e.d==1?e.y:e.y-1;
   if(!rows.TryGetValue(y,out var ends))rows[y]=ends=new List<int>();
   ends.Add(e.x);
  }
  var spans=new HashSet<(int row,int l,int r)>();
  foreach(var row in rows){
   var ends=row.Value;ends.Sort();
   for(int i=1;i<ends.Count;i+=2)spans.Add((row.Key,ends[i-1],ends[i]));
  }
  foreach(var span in spans){
   if(spans.Contains((span.row-1,span.l,span.r)))continue;
   int end=span.row+1;while(spans.Contains((end,span.l,span.r)))end++;
   double y=(span.row+end)*(.5*Cell);
   yield return (new Point(span.l*Cell,y),new Point(span.r*Cell,y),(end-span.row)*Cell);
  }
 }
 internal bool Outline(Func<int,int,bool> blocked,out List<Point> outer,out List<List<Point>> holes){
  outer=null;holes=new List<List<Point>>();
  var remaining=new HashSet<(int x,int y,int d)>(border);
  foreach(var start in border){
   if(!remaining.Contains(start))continue;
   var ring=new List<Point>();var edge=start;
   do{
    if(!remaining.Remove(edge))return false;
    int x=edge.x+X[edge.d],y=edge.y+Y[edge.d],d=edge.d;
    // At a diagonal kiss keep the same land on the left.
    int next=(d+1)%4;
    if(!border.Contains((x,y,next))){next=d;if(!border.Contains((x,y,next)))next=(d+3)%4;}
    if(next!=d)ring.Add(new Point(x*Cell,y*Cell));
    edge=(x,y,next);
   }while(edge!=start);
   double area=Layout.SignedArea(ring);
   if(area<0&&-area<=HoleCells*Cell*Cell&&DryHole(ring,blocked))continue;
   // Shave convex stair tips only. Each triangle fits inside its original
   // 4 m square. For a clockwise exclusion this enlarges the excluded area.
   for(int i=ring.Count-1;i>=0&&ring.Count>3;i--){
    var a=ring[(i+ring.Count-1)%ring.Count];var b=ring[i];var c=ring[(i+1)%ring.Count];
    if((b-a).Length>Cell+.001||(c-b).Length>Cell+.001||Layout.Cross(b-a,c-b)<=0)continue;
    ring.RemoveAt(i);
   }
   for(int i=ring.Count-1;i>=0&&ring.Count>3;i--){
    var a=ring[(i+ring.Count-1)%ring.Count];var b=ring[i];var c=ring[(i+1)%ring.Count];
    if(Math.Abs(Layout.Cross(b-a,c-b))<1e-8)ring.RemoveAt(i);
   }
   if(area>0){if(outer!=null||area>1000000||!Layout.Valid(ring))return false;outer=ring;}
   else holes.Add(ring);
  }
  if(outer==null||holes.Count>PlanLimits.Zones)return false;
  foreach(var hole in holes)if(!SiteFrame.ContainsPolygon(outer,hole,true))return false;
  return true;
 }
 static bool DryHole(List<Point> ring,Func<int,int,bool> blocked){
  int l=Index(ring.Min(p=>p.X)),r=Index(ring.Max(p=>p.X)),b=Index(ring.Min(p=>p.Y)),t=Index(ring.Max(p=>p.Y));
  for(int x=l;x<r;x++)for(int y=b;y<t;y++)if(Layout.Inside(new Point((x+.5)*Cell,(y+.5)*Cell),ring)&&blocked(x,y))return false;
  return true;
 }
}
// Bin each sampled road by its full width and the cell's circumradius.
// The final distance check is shared with the exhaustive benchmark.
internal sealed class BrushRoadIndex {
 const int Bin=32;
 readonly Dictionary<(int,int),List<RoadFill.Edge>> bins=new Dictionary<(int,int),List<RoadFill.Edge>>();
 static int Key(double v)=>(int)Math.Floor(v/Bin);
 internal static double Reach(RoadFill.Edge e)=>e.Width*.5+BrushSelection.Cell*.707106782+.25;
 internal void Add(RoadFill.Edge e){
  double pad=Reach(e);
  for(int x=Key(Math.Min(e.A.X,e.B.X)-pad);x<=Key(Math.Max(e.A.X,e.B.X)+pad);x++)
   for(int y=Key(Math.Min(e.A.Y,e.B.Y)-pad);y<=Key(Math.Max(e.A.Y,e.B.Y)+pad);y++){
    if(!bins.TryGetValue((x,y),out var list))bins[(x,y)]=list=new List<RoadFill.Edge>();
    list.Add(e);
   }
 }
 internal static bool Covers(RoadFill.Edge e,Point center){
  double half=BrushSelection.Cell*.5,r=e.Width*.5+.25;
  var d=e.B-e.A;var m=center-(e.A+e.B)*.5;
  if(Math.Abs(m.X)>Math.Abs(d.X)*.5+half+r||Math.Abs(m.Y)>Math.Abs(d.Y)*.5+half+r)return false;
  // Square against the oriented ribbon, then its two round end caps.
  double length=d.Length;
  if(length>0){
   var t=d*(1/length);double pad=half*(Math.Abs(t.X)+Math.Abs(t.Y));
   if(Math.Abs(SiteFrame.Dot(m,t))<=length*.5+pad&&Math.Abs(Layout.Cross(t,m))<=r+pad&&
      Math.Abs(m.X)<=Math.Abs(d.X)*.5+half+r*Math.Abs(t.Y)&&
      Math.Abs(m.Y)<=Math.Abs(d.Y)*.5+half+r*Math.Abs(t.X))return true;
  }
  bool Cap(Point end){double x=Math.Max(0,Math.Abs(center.X-end.X)-half),y=Math.Max(0,Math.Abs(center.Y-end.Y)-half);return x*x+y*y<=r*r;}
  return Cap(e.A)||Cap(e.B);
 }
 internal bool Blocked(Point center){
  if(bins.TryGetValue((Key(center.X),Key(center.Y)),out var list))
   foreach(var e in list)if(Covers(e,center))return true;
  return false;
 }
}
}
