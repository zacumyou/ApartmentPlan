using System;
using System.Collections.Generic;
using System.Linq;

namespace ApartmentPlan {
// Grid coordinates are world-aligned so changing the camera or stroke direction
// never moves an already selected cell.
internal sealed class BrushSelection {
 internal const int Cell=4;
 internal readonly BrushDelay Delay=new BrushDelay();
 internal bool Changing {get;set;}
 internal bool HasMargin=>touched.Count!=0;
 internal readonly List<ManualZone> Exclusions=new List<ManualZone>();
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
 // Remember only obstacle cells actually reached by a stroke. A neighbour
 // outside the brush must never be filled merely because a road is nearby.
 readonly HashSet<(int x,int y)> touched=new HashSet<(int,int)>();
 readonly List<(int x,int y)> fringe=new List<(int,int)>();
 int xmin,xmax,ymin,ymax;
 sealed class Stroke {
  internal bool Erase;
  internal readonly List<(int x,int y)> Cells=new List<(int,int)>(),Margins=new List<(int,int)>(),Cuts=new List<(int,int)>();
 }
 readonly List<Stroke> strokes=new List<Stroke>();
 // Explicit cuts, including the smallest brush, must survive dry-hole repair.
 readonly HashSet<(int x,int y)> cuts=new HashSet<(int,int)>();
 Stroke stroke;
 void Begin(bool erase){
  if(stroke!=null&&stroke.Erase!=erase)EndStroke();
  if(stroke==null){stroke=new Stroke{Erase=erase};strokes.Add(stroke);}
 }
 internal void EndStroke(){
  if(stroke!=null&&stroke.Erase)BoundsFromBorder();
  stroke=null;
 }
 void BoundsFromBorder(){
  xmin=ymin=int.MaxValue;xmax=ymax=int.MinValue;
  foreach(var e in border){
   xmin=Math.Min(xmin,e.x);xmax=Math.Max(xmax,e.x-1);
   ymin=Math.Min(ymin,e.y);ymax=Math.Max(ymax,e.y-1);
  }
 }
 void ChangeCell(int x,int y,bool add){
  var key=(y,x>>6);occupied.TryGetValue(key,out ulong bits);
  ulong bit=1UL<<(x&63);
  if(add){occupied[key]=bits|bit;Count++;}
  else{bits&=~bit;if(bits==0)occupied.Remove(key);else occupied[key]=bits;Count--;}
  FlipCell(x,y,add);
 }
 void FlipCell(int x,int y,bool add){
  if(add){Toggle(x,y,0);Toggle(x+1,y,1);Toggle(x+1,y+1,2);Toggle(x,y+1,3);}
  else{Toggle(x,y,1);Toggle(x,y+1,0);Toggle(x+1,y+1,3);Toggle(x+1,y,2);}
 }
 internal bool Undo(){
  EndStroke();if(strokes.Count==0)return false;
  var previous=strokes[strokes.Count-1];strokes.RemoveAt(strokes.Count-1);
  foreach(var q in previous.Margins)if(previous.Erase)touched.Add(q);else touched.Remove(q);
  foreach(var q in previous.Cuts)if(previous.Erase)cuts.Remove(q);else cuts.Add(q);
  foreach(var q in previous.Cells)ChangeCell(q.x,q.y,previous.Erase);
  BoundsFromBorder();Limit=null;Version++;return true;
 }
 internal bool Erase(Point center,double radius){
  if(Count==0)return false;
  bool changed=false;
  for(int y=Index(center.Y-radius);y<=Index(center.Y+radius);y++){
   double dy=(y+.5)*Cell-center.Y;
   if(Math.Abs(dy)>radius)continue;
   double span=Math.Sqrt(Math.Max(0,radius*radius-dy*dy));
   int left=(int)Math.Ceiling((center.X-span)/Cell-.5),right=(int)Math.Floor((center.X+span)/Cell-.5);
   for(int x=left;x<=right;x++){
    var q=(x,y);bool filled=Has(x,y);
    if(!filled&&!touched.Contains(q))continue;
    Begin(true);changed=true;
    if(touched.Remove(q))stroke.Margins.Add(q);
    if(!filled)continue;
    ChangeCell(x,y,false);stroke.Cells.Add(q);
    if(cuts.Add(q))stroke.Cuts.Add(q);
   }
  }
  if(!changed)return false;
  if(Count==0){stroke.Margins.AddRange(touched);touched.Clear();}
  Limit=null;Version++;return true;
 }
 internal static bool Editable(string mode,bool brush,bool committed)=>brush&&!committed&&(mode=="brush"||mode=="preview");
 internal bool Has(int x,int y)=>occupied.TryGetValue((y,x>>6),out ulong bits)&&(bits&(1UL<<(x&63)))!=0;
 internal static int Index(double v)=>(int)Math.Floor(v/Cell);
 internal bool Stamp(Point center,double radius,Func<int,int,bool> blocked){
  pending.Clear();queue.Clear();fringe.Clear();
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
     if((bits&(1UL<<(x&63)))!=0)continue;
     // Keep only actual brush hits. Partial lot cells are recovered at
     // contour time, never as a way for the flood to cross a building.
     if(blocked(x,y)){if(!touched.Contains((x,y)))fringe.Add((x,y));continue;}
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
  if(queue.Count==0&&(fringe.Count==0||first||!fringe.Any(q=>Adjacent(q.x,q.y))))return false;
  int l=first?seedX:xmin,r=first?seedX:xmax,b=first?seedY:ymin,t=first?seedY:ymax;
  foreach(var q in queue){l=Math.Min(l,q.x);r=Math.Max(r,q.x);b=Math.Min(b,q.y);t=Math.Max(t,q.y);}
  int extent=Math.Max(r-l+1,t-b+1)*Cell;
  if(extent>2048){Limit=new PlanLimitException("AP.LimitSiteExtent",extent,2048);return false;}
  if(Count+queue.Count>MaxCells){Limit=new PlanLimitException("AP.LimitSiteArea",(Count+queue.Count)*Cell*Cell,MaxCells*Cell*Cell);return false;}
  xmin=l;xmax=r;ymin=b;ymax=t;Limit=null;
  Begin(false);stroke.Cells.AddRange(queue);
  foreach(var q in queue){
   if(cuts.Remove(q))stroke.Cuts.Add(q);
   ChangeCell(q.x,q.y,true);
  }
  foreach(var q in fringe)if(Adjacent(q.x,q.y)&&touched.Add(q))stroke.Margins.Add(q);
  Version++;return true;
 }
 bool Adjacent(int x,int y){
  for(int i=x-1;i<=x+1;i++)for(int j=y-1;j<=y+1;j++)if(Has(i,j))return true;
  return false;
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
 internal IEnumerable<(Point a,Point b,int width)> Strips()=>EnumerateStrips(new StripWork());
 sealed class StripWork {
  internal readonly Dictionary<int,List<int>> Rows=new Dictionary<int,List<int>>();
  internal readonly List<List<int>> Pool=new List<List<int>>();
  internal readonly HashSet<(int row,int l,int r)> Spans=new HashSet<(int,int,int)>();
 }
 StripWork work;
 internal void GridPreview(List<(Point a,Point b)> edges,List<(Point a,Point b,int width)> fills){
  if(work==null)work=new StripWork();
  edges.Clear();fills.Clear();
  edges.AddRange(Lines());fills.AddRange(EnumerateStrips(work));
 }
 IEnumerable<(Point a,Point b,int width)> EnumerateStrips(StripWork scratch){
  var rows=scratch.Rows;
  rows.Clear();
  foreach(var e in border){
   if((e.d&1)==0)continue;int y=e.d==1?e.y:e.y-1;
   if(!rows.TryGetValue(y,out var ends)){
    if(rows.Count==scratch.Pool.Count)scratch.Pool.Add(new List<int>());
    ends=scratch.Pool[rows.Count];ends.Clear();rows.Add(y,ends);
   }
   ends.Add(e.x);
  }
  var spans=scratch.Spans;spans.Clear();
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
 // Draw the same contour on release, once per change. Do not mutate the
 // drawing or overwrite the last size warning while preparing a preview.
 internal bool Preview(Func<int,int,bool> blocked,out List<(Point a,Point b)> lines,out List<(Point a,Point b,int width)> strips,Func<int,int,BrushRoadIndex> roads=null){
  lines=new List<(Point a,Point b)>();strips=new List<(Point a,Point b,int width)>();
  if(PreviewInto(blocked,lines,strips,roads))return true;
  lines=null;strips=null;return false;
 }
 readonly List<double> scanHits=new List<double>();
 internal bool PreviewInto(Func<int,int,bool> blocked,List<(Point a,Point b)> edges,List<(Point a,Point b,int width)> spans,Func<int,int,BrushRoadIndex> roads){
  edges.Clear();spans.Clear();
  var limit=Limit;string failure=Failure;
  List<Point> outer;List<List<Point>> holes;
  try{if(!FinishRoads(blocked,out outer,out holes,roads))return false;}
  finally{Limit=limit;Failure=failure;}
  void Add(List<Point> path){for(int i=0;i<path.Count;i++)edges.Add((path[i],path[(i+1)%path.Count]));}
  Add(outer);foreach(var h in holes)Add(h);
  // Even/odd scan conversion includes the excluded polygons. Cap the
  // number of overlay calls on sites approaching the size limit.
  int low=(int)Math.Floor(outer.Min(p=>p.Y)),high=(int)Math.Ceiling(outer.Max(p=>p.Y));
  int step=Math.Max(1,(high-low+639)/640);
  var hits=scanHits;
  for(int row=low;row<high;row+=step){
   int height=Math.Min(step,high-row);double y=row+height*.5;
   hits.Clear();
   foreach(var e in edges){
    if((e.a.Y>y)==(e.b.Y>y))continue;
    hits.Add(e.a.X+(e.b.X-e.a.X)*((y-e.a.Y)/(e.b.Y-e.a.Y)));
   }
   hits.Sort();
   for(int k=1;k<hits.Count;k+=2){
    // Consecutive identical spans draw the same rectangle. Coalesce
    // before the overlay cap so large sites can keep their fitted edges.
    if(spans.Count>0){
     var last=spans[spans.Count-1];
     if(last.a.X==hits[k-1]&&last.b.X==hits[k]&&last.a.Y+last.width*.5==row){
      double mid=last.a.Y+height*.5;
      spans[spans.Count-1]=(new Point(last.a.X,mid),new Point(last.b.X,mid),last.width+height);
      continue;
     }
    }
    if(spans.Count>=1536)return false;
    spans.Add((new Point(hits[k-1],y),new Point(hits[k],y),height));
   }
  }
  return true;
 }
 // Recheck water and roads once on completion. Work on a copy only if the
 // scene changed, so a failed conversion never consumes a stroke or its undo.
 static int LowBit(ulong value){
  int n=0;
  if((uint)value==0){value>>=32;n=32;}
  if((value&65535)==0){value>>=16;n+=16;}
  if((value&255)==0){value>>=8;n+=8;}
  if((value&15)==0){value>>=4;n+=4;}
  if((value&3)==0){value>>=2;n+=2;}
  return (value&1)==0?n+1:n;
 }
 internal bool Finish(Func<int,int,bool> blocked,out List<Point> outer,out List<List<Point>> holes)=>FinishRoads(blocked,out outer,out holes,null);
 internal bool FinishRoads(Func<int,int,bool> blocked,out List<Point> outer,out List<List<Point>> holes,Func<int,int,BrushRoadIndex> roads){
  BrushSelection clipped=null;
  foreach(var row in occupied)for(ulong bits=row.Value;bits!=0;bits&=bits-1){
   int bit=LowBit(bits);var q=(x:row.Key.block*64+bit,y:row.Key.y);
   if(!blocked(q.x,q.y))continue;
   if(clipped==null){clipped=new BrushSelection();clipped.border.UnionWith(border);}
   clipped.FlipCell(q.x,q.y,false);
  }
  var target=clipped??this;
  bool Protected(int x,int y)=>cuts.Contains((x,y))||blocked(x,y);
  var rawHoles=new List<List<Point>>();
  bool ok=target.Trace(Protected,out outer,out holes,out var raw,rawHoles);
  if(ok&&clipped==null&&roads!=null&&touched.Count>0){
   var curb=new BrushCurb(Has);
   var fitted=curb.Fit(raw,touched,roads);
   if(fitted!=null&&Layout.SignedArea(fitted)>=Layout.SignedArea(outer)&&Encloses(fitted,holes))outer=fitted;
   if(curb.LotCells.Count>0)BrushLotTrim.Recover(curb.LotCells,Adjacent,outer==fitted?outer:raw,rawHoles,ref outer,ref holes);
  }
  if(target!=this){Limit=target.Limit;Failure=target.Failure;}
  return ok;
 }
 internal string Failure {get;private set;}
 internal PlanLimitException Limit {get;private set;}
 // Pick a low-cost chain of inward chords. Positive winding puts selected
 // land on the left for both the outer loop and clockwise exclusions.
 // Every skipped vertex must be on the right of the chord and projections
 // must be ordered. This can only subtract strips from painted land.
 internal static List<Point> Reduce(List<Point> ring,double tolerance,double penalty,HashSet<Point> curb=null){
  int n=ring.Count,anchor=0;double longest=-1;
  for(int i=0;i<n;i++){
   var v=ring[i];var incoming=v-ring[(i+n-1)%n];var outgoing=ring[(i+1)%n]-v;
   double score=Math.Max(incoming.Length,outgoing.Length)+(Layout.Cross(incoming,outgoing)<0?4096:0);
   var p=ring[anchor];
   if(score>longest||score==longest&&(v.X<p.X||v.X==p.X&&v.Y<p.Y)){anchor=i;longest=score;}
  }
  var path=new Point[n+1];var prev=new int[n+1];var cost=new double[n+1];
  var onCurb=curb==null?null:new bool[n+1];
  for(int i=0;i<=n;i++){
   path[i]=ring[(i+anchor)%n];
   if(onCurb!=null)onCurb[i]=curb.Contains(path[i]);
  }
  for(int i=1;i<=n;i++){
   prev[i]=i-1;cost[i]=cost[i-1]+penalty;
   double twiceArea=0;
   for(int j=i-2;j>=Math.Max(0,i-96);j--){
    var d=path[i]-path[j];
    twiceArea+=Layout.Cross(path[j+1]-path[j],d);
    double candidate=cost[j]+penalty+twiceArea*.5;
    if(candidate>cost[i]||twiceArea<0)continue;
    double len2=SiteFrame.Dot(d,d);
    if(len2<1)continue;
    bool safe=true;double last=0;
    for(int k=j+1;k<i;k++){
     var u=path[k]-path[j];double cross=Layout.Cross(d,u),along=SiteFrame.Dot(d,u);
     double limit=onCurb!=null&&onCurb[k] ? .25 : tolerance;
     if(cross>0||cross*cross>limit*limit*len2||along<last||along>len2){safe=false;break;}
     last=along;
    }
    if(safe){prev[i]=j;cost[i]=candidate;}
   }
  }
  var result=new List<Point>();
  for(int i=n;i>0;i=prev[i])result.Add(path[i]);
  result.Reverse();return result;
 }
 // Estimate local directions from evenly spaced samples. Keep the original
 // grid as the hard limit: a moving average alone can cut across concavities.
 static List<Point> Smooth(List<Point> ring,double area){
  if(area<1600||ring.Count<14||ring.Count>4096)return null;
  var raw=new List<Point>();
  for(int i=0;i<ring.Count;i++){
   var p=ring[i];var d=ring[(i+1)%ring.Count]-p;
   // Keep the one-metre bevels at diagonal contacts intact.
   if(d.X!=0&&d.Y!=0)return null;
   int steps=(int)(d.Length/Cell);
   if(raw.Count+steps>8192)return null;
   for(int j=0;j<steps;j++)raw.Add(p+d*(j/(double)steps));
  }
  int n=raw.Count;var guide=new Point[n];
  int start=0;
  for(int i=0;i<n;i++){
   Point sum=default;
   for(int j=-3;j<=3;j++)sum+=raw[(i+j+n)%n];
   guide[i]=sum*(1d/7);
   if(guide[i].X<guide[start].X||guide[i].X==guide[start].X&&guide[i].Y<guide[start].Y)start=i;
  }
  foreach(double error in new[]{1.5,2.25,3.0}){
   var fit=SupportLoop(raw,guide,start,error);
   if(fit==null||fit.Count>128||fit.Count>=ring.Count)continue;
   double size=Layout.SignedArea(fit);
   if(size<area*.95||size>area||!SiteFrame.ContainsPolygon(ring,fit,true))continue;
   return fit;
  }
  return null;
 }
 static List<Point> SupportLoop(List<Point> raw,Point[] guide,int start,double error){
  int n=raw.Count;
  // Split the smoothed path at its largest remaining deviation. Limit work
  // to the vertex budget of the destination polygon.
  var split=new int[128];int pending=1;split[0]=start+n;
  var lines=new List<(Point normal,double shift,int index)>();
  int lo=start;
  while(pending>0){
   int hi=split[--pending];var a=guide[lo%n];var d=guide[hi%n]-a;
   double len2=SiteFrame.Dot(d,d),worst=error*error;int pivot=-1;
   for(int j=lo+1;j<hi;j++){
    var v=guide[j%n]-a;
    double t=len2<1e-8?0:Math.Max(0,Math.Min(1,SiteFrame.Dot(d,v)/len2));
    var residual=v-d*t;double dist=SiteFrame.Dot(residual,residual);
    if(dist>worst){pivot=j;worst=dist;}
   }
   if(pivot>=0){
    if(lines.Count+pending+2>split.Length)return null;
    split[pending++]=hi;split[pending++]=pivot;continue;
   }
   if(len2<1)return null;
   // Slide the fitted line inwards until all the original steps on this
   // span lie outside it. Adjacent lines meet at a shared corner.
   var normal=new Point(-d.Y,d.X)*(1/Math.Sqrt(len2));double shift=0;
   for(int j=lo;j<=hi;j++)shift=Math.Max(shift,SiteFrame.Dot(raw[j%n]-a,normal));
   lines.Add((normal,shift+.005,lo%n));lo=hi;
  }
  if(lines.Count<3)return null;
  var result=new List<Point>(lines.Count);
  for(int i=0;i<lines.Count;i++){
   var u=lines[(i+lines.Count-1)%lines.Count];var v=lines[i];
   var bisector=u.normal+v.normal;
   double projection=SiteFrame.Dot(bisector,u.normal);
   if(projection<.35)return null;
   var join=guide[v.index]+bisector*(Math.Max(u.shift,v.shift)/projection);
   if((join-raw[v.index]).Length>Cell*2.5)return null;
   result.Add(join);
  }
  return result;
 }
 static List<Point> Fit(List<Point> ring,double area){
  double minimum=area>0?100:1;
  if(ring.Count<=6&&Layout.Valid(ring,minimum))return ring;
  // Prefer accurate fits. Spend more of the error budget only if needed.
  foreach(double penalty in new[]{12d,36d,108d,512d}){
   var reduced=Reduce(ring,penalty<=36?Cell*1.42:Cell*2,penalty);
   if(reduced.Count<=128&&Layout.Valid(reduced,minimum)&&Layout.SignedArea(reduced)*area>0&&
      Math.Abs(Layout.SignedArea(reduced)-area)<=Math.Abs(area)*.08)return reduced;
  }
  return Layout.Valid(ring,minimum)?ring:null;
 }
 // Cancel common grid edges before invoking the polygon clipper. Non-grid
 // contours (curbs and bevels) remain independent winding paths.
 internal void AddMargin(int x,int y)=>FlipCell(x,y,true);
 internal bool MergeGridHole(List<Point> path){
  for(int i=0;i<path.Count;i++){
   var p=path[i];var q=path[(i+1)%path.Count];
   if(p.X%Cell!=0||p.Y%Cell!=0||p.X!=q.X&&p.Y!=q.Y)return false;
  }
  for(int i=0;i<path.Count;i++){
   var p=path[i];var q=path[(i+1)%path.Count];
   int x=Index(p.X),y=Index(p.Y),ex=Index(q.X),ey=Index(q.Y);
   int d=x<ex?0:y<ey?1:x>ex?2:3;
   while(x!=ex||y!=ey){Toggle(x,y,d);x+=X[d];y+=Y[d];}
  }
  return true;
 }
 internal bool MarginLoops(Func<List<Point>,bool> emit){
  var remaining=new HashSet<(int x,int y,int d)>(border);
  foreach(var start in border){
   if(!remaining.Contains(start))continue;
   var ring=ReadLoop(start,remaining,false);
   if(ring==null||!emit(ring))return false;
  }
  return true;
 }
 List<Point> ReadLoop((int x,int y,int d) start,HashSet<(int x,int y,int d)> remaining,bool bevel){
   var ring=new List<Point>();var edge=start;
   do{
    if(!remaining.Remove(edge))return null;
    int x=edge.x+X[edge.d],y=edge.y+Y[edge.d],d=edge.d;
    int next=(d+1)%4;
    if(!border.Contains((x,y,next))){next=d;if(!border.Contains((x,y,next)))next=(d+3)%4;}
    var p=new Point(x*Cell,y*Cell);
    if(next!=d){
     // Two corners meet at a grid point. Bevel both into the selected
     // squares, leaving an open gap instead of a self-touching polygon.
     if(bevel&&border.Contains((x,y,(next+2)%4))){
      ring.Add(p-new Point(X[d],Y[d]));ring.Add(p+new Point(X[next],Y[next]));
     }else ring.Add(p);
    }
    edge=(x,y,next);
   }while(edge!=start);
   return ring;
 }
 internal bool Outline(Func<int,int,bool> blocked,out List<Point> outer,out List<List<Point>> holes)=>Trace(blocked,out outer,out holes,out _);
 bool Trace(Func<int,int,bool> blocked,out List<Point> outer,out List<List<Point>> holes,out List<Point> source,List<List<Point>> rawHoles=null){
  Limit=null;Failure="trace";outer=null;holes=new List<List<Point>>();
  source=null;
  var remaining=new HashSet<(int x,int y,int d)>(border);
  foreach(var start in border){
   if(!remaining.Contains(start))continue;
   var ring=ReadLoop(start,remaining,true);
   if(ring==null)return false;
   double area=Layout.SignedArea(ring);
   if(area<0&&-area<=HoleCells*Cell*Cell&&DryHole(ring,blocked))continue;
   if(area>1000000){Limit=new PlanLimitException("AP.LimitSiteArea",area,1000000);return false;}
   if(area>0&&outer!=null){Failure="disconnected";return false;}
   if(area>0&&area<100){Failure="small";return false;}
   if(area<0&&holes.Count>=PlanLimits.Zones){Limit=new PlanLimitException("AP.LimitZones",holes.Count+1,PlanLimits.Zones);return false;}
   if(area>0){
    source=ring;
    outer=Smooth(ring,area)??Fit(ring,area);
    if(outer==null){Failure="fit vertices="+ring.Count+" area="+area;return false;}
   }else{
    var hole=Fit(ring,area);
    if(hole==null){Failure="hole vertices="+ring.Count;return false;}
    rawHoles?.Add(ring);holes.Add(hole);
   }
  }
  if(outer==null){Failure="noLand";return false;}
  // A close shoreline or enclosed obstacle takes precedence over smoothing.
  if(!Encloses(outer,holes)){
   outer=Fit(source,Layout.SignedArea(source));
   if(outer==null||!Encloses(outer,holes)){Failure="exclusion";return false;}
  }
  Failure=null;
  return true;
 }
 static bool Encloses(List<Point> outer,List<List<Point>> holes){
  foreach(var h in holes)if(!SiteFrame.ContainsPolygon(outer,h,true))return false;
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
 internal BrushBuildingMask Buildings;
 internal bool BuildingAt(int x,int y)=>Buildings!=null&&Buildings.Blocked(x,y);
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
 internal List<RoadFill.Edge> Contacts(Point center){
  List<RoadFill.Edge> hits=null;
  if(bins.TryGetValue((Key(center.X),Key(center.Y)),out var list))
   foreach(var e in list)if(Covers(e,center))(hits??(hits=new List<RoadFill.Edge>())).Add(e);
  return hits;
 }
 internal bool Blocked(Point center){
  if(bins.TryGetValue((Key(center.X),Key(center.Y)),out var list))
   foreach(var e in list)if(Covers(e,center))return true;
  return false;
 }
}
}
