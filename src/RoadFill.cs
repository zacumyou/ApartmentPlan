using System;
using System.Collections.Generic;
using ApartmentPlan.ThirdParty;
using Path = System.Collections.Generic.List<ApartmentPlan.ThirdParty.IntPoint>;

namespace ApartmentPlan {
public static class RoadFill {
 public struct Edge {
  public Point A,B;
  public double Width;
  public Edge(Point a,Point b,double width){A=a;B=b;Width=width;}
 }

 // Work in centimetres so touching road strips have deterministic shared edges.
 const double Scale=100;
 static IntPoint Integer(Point p)=>new IntPoint((long)Math.Round(p.X*Scale),(long)Math.Round(p.Y*Scale));
 static Point WorldPoint(IntPoint p)=>new Point(p.X/Scale,p.Y/Scale);
 static double Dot(Point a,Point b)=>a.X*b.X+a.Y*b.Y;

 sealed class Region {
  internal readonly Path Path;
  internal readonly List<Point> Points;
  internal readonly double Area;
  readonly IntRect bounds;
  internal Region(Path path){
   Path=path;Points=path.ConvertAll(WorldPoint);
   bounds=Clipper.GetBounds(new List<Path>{path});Area=Math.Abs(Clipper.Area(path));
  }
  internal bool Near(IntPoint p,long reach)=>p.X+reach>=bounds.left&&p.X-reach<=bounds.right&&p.Y+reach>=bounds.top&&p.Y-reach<=bounds.bottom;
  internal bool Contains(IntPoint p)=>p.X>=bounds.left&&p.X<=bounds.right&&p.Y>=bounds.top&&p.Y<=bounds.bottom&&Clipper.PointInPolygon(p,Path)>0;
  internal bool Within(Point seed,double radius){
   foreach(var point in Points){var d=point-seed;if(Dot(d,d)>radius*radius)return false;}
   return true;
  }
 }

 // A snapshot owns geometry, never the list the game edits or clears.
 public sealed class Snapshot {
  readonly List<Edge> edges=new List<Edge>();
  readonly List<Region> regions=new List<Region>();
  readonly List<Path> roadContours=new List<Path>();
  readonly PolyTree roads=new PolyTree();
  sealed class End {
   internal int Count;
   internal double Radius,MinRadius=double.MaxValue;
   internal readonly Path Sides=new Path();
  }
  readonly Dictionary<Region,List<Region>> needsClipping=new Dictionary<Region,List<Region>>();
  public Snapshot(IList<Edge> source){
   foreach(var e in source){
    if(e.Width<=0||(e.B-e.A).Length<.01)continue;
    if(edges.Count>0){
     var prev=edges[edges.Count-1];var a=prev.B-prev.A;var b=e.B-e.A;
     if(prev.Width==e.Width&&(prev.B-e.A).Length<.001&&Dot(a,b)>0&&Math.Abs(Layout.Cross(a,b))<=.00001*a.Length*b.Length){
      edges[edges.Count-1]=new Edge(prev.A,e.B,e.Width);continue;
     }
    }
    edges.Add(e);
   }
   var ends=new Dictionary<IntPoint,End>();
   var union=new Clipper();
   foreach(var e in edges){
    var d=e.B-e.A;var normal=new Point(-d.Y,d.X)*((e.Width*.5+1)/d.Length);
    AddEnd(ends,e.A,normal);AddEnd(ends,e.B,normal);
    union.AddPath(new Path{Integer(e.A-normal),Integer(e.B-normal),Integer(e.B+normal),Integer(e.A+normal)},PolyType.ptSubject,true);
   }
   foreach(var item in ends){
    var end=item.Value;
    if(end.Count<2||Hull(end.Sides).Count<3)continue;
    union.AddPath(RoundCap(item.Key,end.MinRadius),PolyType.ptSubject,true);
   }
   union.Execute(ClipType.ctUnion,roads,PolyFillType.pftNonZero,PolyFillType.pftNonZero);
   for(var node=roads.GetFirst();node!=null;node=node.GetNext()){
    roadContours.Add(node.Contour);
    if(node.IsHole){if(node.ChildCount==0)AddRegion(node.Contour);continue;}
    // Closing the mouth of an open bay produces the pockets between its
    // road outline and the supporting chords of its convex hull.
    var hull=Hull(node.Contour);
    if(hull.Count<3||Math.Abs(Clipper.Area(hull))-Math.Abs(Clipper.Area(node.Contour))<100*Scale*Scale)continue;
    var difference=new Clipper();difference.AddPath(hull,PolyType.ptSubject,true);
    difference.AddPath(node.Contour,PolyType.ptClip,true);
    // Other road components can occupy the bay. Subtract those at selection.
    var pockets=new List<Path>();difference.Execute(ClipType.ctDifference,pockets);
    foreach(var pocket in pockets)if(Clipper.Orientation(pocket))AddRegion(pocket,true);
   }
   // A dead end has a rounded carriageway. Its cap cuts land but should not
   // push the inferred closing chord beyond the road end.
   foreach(var item in ends){
    if(item.Value.Count!=1)continue;
    double r=item.Value.Radius;
    roadContours.Add(RoundCap(item.Key,r));
    foreach(var region in regions)if(region.Near(item.Key,(long)Math.Ceiling(r*1.03*Scale)))needsClipping[region]=null;
   }
   if(edges.Count==2)AddFacingRoads(edges[0],edges[1]);
   regions.Sort((a,b)=>a.Area.CompareTo(b.Area));
  }

  static Path RoundCap(IntPoint key,double radius){
   var center=WorldPoint(key);var cap=new Path();
   for(int i=0;i<Directions.Length;i+=6)
    cap.Add(Integer(center+Directions[i]*(radius/Math.Cos(Math.PI/16))));
   return cap;
  }

  static void AddEnd(Dictionary<IntPoint,End> ends,Point tip,Point normal){
   var key=Integer(tip);
   if(!ends.TryGetValue(key,out var end))ends[key]=end=new End();
   end.Count++;end.Radius=Math.Max(end.Radius,normal.Length);end.MinRadius=Math.Min(end.MinRadius,normal.Length);
   end.Sides.Add(Integer(tip-normal));end.Sides.Add(Integer(tip+normal));
  }
  void AddFacingRoads(Edge a,Edge b){
   var axis=(a.B-a.A)*(1/(a.B-a.A).Length);var other=b.B-b.A;
   if(Math.Abs(Dot(axis,other))<.95*other.Length)return;
   double near=Dot(b.A-a.A,axis),far=Dot(b.B-a.A,axis);
   double low=Math.Max(0,Math.Min(near,far)),high=Math.Min((a.B-a.A).Length,Math.Max(near,far));
   if(high<=low)return;
   AddRegion(Hull(new Path{Integer(a.A+axis*low),Integer(a.A+axis*high),
    Integer(b.A+other*((low-near)/(far-near))),Integer(b.A+other*((high-near)/(far-near)))}),true);
  }
  void AddRegion(Path path,bool open=false){
   if(Math.Abs(Clipper.Area(path))<100*Scale*Scale)return;
   if(open){
    var mouth=new Region(path);regions.Add(mouth);needsClipping[mouth]=null;
   }else{
    var region=UsableRegion(path);if(region!=null)regions.Add(region);
   }
  }

  // Only collapse non-collinear corners if the simplified boundary stays on land.
  static Region UsableRegion(Path path){
   if(path.Count<=128&&Layout.Valid(path.ConvertAll(WorldPoint)))return new Region(path);
   var merged=new Path(path);
   for(int i=0;i<merged.Count&&merged.Count>3;){
    int n=merged.Count;var b=WorldPoint(merged[i]);var c=WorldPoint(merged[(i+1)%n]);
    if((c-b).Length>=1){i++;continue;}
    var a=WorldPoint(merged[(i+n-1)%n]);var d=WorldPoint(merged[(i+2)%n]);
    var first=b-a;var last=d-c;double cross=Layout.Cross(first,last);
    if(Math.Abs(cross)<1e-8){i++;continue;}
    var join=a+first*(Layout.Cross(c-a,last)/cross);
    if((join-b).Length>2||(join-c).Length>2){i++;continue;}
    merged[i]=Integer(join);merged.RemoveAt((i+1)%n);i=Math.Max(0,i-1);
   }
   if(merged.Count<path.Count&&Contained(merged,path))return new Region(merged);
   var clean=Clipper.CleanPolygon(path,1.01*Scale);
   if(Contained(clean,path))return new Region(clean);
   // The plan format rejects sides shorter than one metre. Leave room for
   // that tolerance around tight bends before reducing the vertex count.
   var offset=new ClipperOffset();
   offset.AddPath(path,JoinType.jtMiter,EndType.etClosedPolygon);
   foreach(double clearance in new[]{.15,.45,1.1}){
    var inset=new PolyTree();offset.Execute(ref inset,-clearance*Scale);
    if(inset.ChildCount!=1||inset.Childs[0].ChildCount!=0)continue;
    clean=Clipper.CleanPolygon(inset.Childs[0].Contour,1.01*Scale);
    if(Contained(clean,path))return new Region(clean);
   }
   return null;
  }

  static bool Contained(Path clean,Path path){
   if(!Layout.Valid(clean.ConvertAll(WorldPoint)))return false;
   var check=new Clipper();
   check.AddPath(clean,PolyType.ptSubject,true);check.AddPath(path,PolyType.ptClip,true);
   var excess=new List<Path>();check.Execute(ClipType.ctDifference,excess);
   return excess.Count==0;
  }

  public List<Point> Solve(Point seed,double radius){
   if(edges.Count==0||!(radius>0))return new List<Point>();
   var cursor=Integer(seed);
   foreach(var region in regions){
    if(!region.Contains(cursor))continue;
    if(needsClipping.TryGetValue(region,out var pockets)){
     if(pockets==null)needsClipping[region]=pockets=SubtractRoads(region.Path);
     foreach(var pocket in pockets)
      if(pocket.Contains(cursor)&&pocket.Within(seed,radius))return new List<Point>(pocket.Points);
    }else if(region.Within(seed,radius))return new List<Point>(region.Points);
   }
   if(InsideRoad(cursor))return new List<Point>();
   return VisibleArea(seed,radius,cursor);
  }

  bool InsideRoad(IntPoint p){
   var parent=(PolyNode)roads;
   while(true){
    PolyNode child=null;
    foreach(var node in parent.Childs){
     int hit=Clipper.PointInPolygon(p,node.Contour);
     if(hit<0)return true;
     if(hit>0){child=node;break;}
    }
    if(child==null)return parent!=roads&&!parent.IsHole;
    parent=child;
   }
  }

  List<Region> SubtractRoads(Path envelope){
   var clip=new Clipper();clip.AddPath(envelope,PolyType.ptSubject,true);
   clip.AddPaths(roadContours,PolyType.ptClip,true);
   var land=new PolyTree();clip.Execute(ClipType.ctDifference,land,PolyFillType.pftNonZero,PolyFillType.pftNonZero);
   var regionsLeft=new List<Region>();
   for(var part=land.GetFirst();part!=null;part=part.GetNext()){
    if(part.IsHole||part.ChildCount!=0)continue;
    var region=UsableRegion(part.Contour);if(region!=null)regionsLeft.Add(region);
   }
   return regionsLeft;
  }

  List<Point> VisibleArea(Point seed,double radius,IntPoint cursor){
   // Disconnected roads have no common outline. Keep nearest visible samples
   // and real end points; an envelope is meaningful only if it surrounds the click.
   int count=Directions.Length;var nearest=new double[count];var tipRange=new double[count];var tips=new Point[count];
   for(int i=0;i<count;i++){nearest[i]=double.PositiveInfinity;tipRange[i]=double.PositiveInfinity;}
   foreach(var e in edges){
    var a=e.A-seed;var b=e.B-seed;var d=b-a;
    var t=Math.Max(0,Math.Min(1,-Dot(a,d)/Dot(d,d)));var foot=a+d*t;
    if(Dot(foot,foot)>radius*radius)continue;
    double start=Angle(a),end=Angle(b);if(end<start)end+=count;
    if(end-start>count*.5){double old=start;start=end;end=old+count;if(end<start)end+=count;}
    for(int j=(int)Math.Ceiling(start);j<=Math.Floor(end);j++){
     int i=j%count;double cross=Layout.Cross(Directions[i],d);
     if(Math.Abs(cross)<1e-8)continue;
     double distance=Layout.Cross(a,d)/cross;
     if(distance>0&&distance<=radius&&distance<nearest[i])nearest[i]=distance;
    }
    TrackTip(a,radius,tipRange,tips);TrackTip(b,radius,tipRange,tips);
   }
   var samples=new Path();
   for(int i=0;i<count;i++){
    if(nearest[i]<=radius)samples.Add(Integer(seed+Directions[i]*nearest[i]));
    if(tipRange[i]<=radius&&tipRange[i]<=nearest[i]+1)samples.Add(Integer(seed+tips[i]));
   }
   var hull=Hull(samples);
   if(hull.Count<3||Clipper.PointInPolygon(cursor,hull)<=0)return new List<Point>();
   foreach(var land in SubtractRoads(hull))if(land.Contains(cursor))return land.Points;
   return new List<Point>();
  }
 }

 static readonly Point[] Directions=MakeDirections();
 static Point[] MakeDirections(){
  var rays=new Point[96];
  for(int i=0;i<rays.Length;i++){double a=i*2*Math.PI/rays.Length;rays[i]=new Point(Math.Cos(a),Math.Sin(a));}
  return rays;
 }
 static double Angle(Point d){double a=Math.Atan2(d.Y,d.X)*Directions.Length/(2*Math.PI);return a<0?a+Directions.Length:a;}
 static void TrackTip(Point d,double radius,double[] ranges,Point[] tips){
  double distance=d.Length;if(distance>radius)return;
  int i=(int)Math.Round(Angle(d))%ranges.Length;
  if(distance<ranges[i]){ranges[i]=distance;tips[i]=d;}
 }
 static Path Hull(Path points){
  var sorted=new Path(points);sorted.Sort((a,b)=>a.X==b.X?a.Y.CompareTo(b.Y):a.X.CompareTo(b.X));
  var hull=new Path();if(sorted.Count<3)return hull;
  for(int pass=0;pass<2;pass++){
   int first=hull.Count;
   for(int i=0;i<sorted.Count;i++){
    var p=sorted[pass==0?i:sorted.Count-1-i];
    if(hull.Count>first&&hull[hull.Count-1]==p)continue;
    while(hull.Count>=first+2){
     var a=hull[hull.Count-2];var b=hull[hull.Count-1];
     if((b.X-a.X)*(p.Y-a.Y)>(b.Y-a.Y)*(p.X-a.X))break;
     hull.RemoveAt(hull.Count-1);
    }
    hull.Add(p);
   }
   if(hull.Count>0)hull.RemoveAt(hull.Count-1);
  }
  return hull;
 }

 public static List<Point> Solve(Point seed,IList<Edge> roads,double radius)=>new Snapshot(roads).Solve(seed,radius);
}
}
