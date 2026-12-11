using System;
using System.Collections.Generic;
using System.Linq;
using Colossal.Mathematics;
using Game.Common;
using Game.Net;
using Game.Prefabs;
using Game.Rendering;
using Game.Simulation;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace ApartmentPlan {
public partial class PlanSystem {
 internal int BrushDiameter=64;
 internal bool CanChooseBoundary=>(CanFill||Mode=="brush")&&Open&&!NativeCommitted&&EditingPlan<0&&!LayoutPending;
 void ChooseBoundary(string method){
  if(!CanChooseBoundary)return;
  if(Mode=="brush"&&Brush?.Count>0){
   if(method=="polygon")FinishBrush(false);
   return;
  }
  Brush=null;Mode="boundary";Status="AP.Draw";
  if(method=="brush"){Brush=new BrushSelection();Mode="brush";Status="AP.Brush";Activate();}
  else if(method=="fill")ToggleFill();
  Revision++;
 }
 void FinishBrush(bool finish){
  if(Mode!="brush"||Brush==null||Brush.Count==0)return;
  var tool=World.GetExistingSystemManaged<PlanTool>();
  if(tool==null||!tool.BrushBoundary(Brush,out var boundary,out var holes)){Status="AP.BrushShape";Revision++;return;}
  Boundary.AddRange(boundary);
  foreach(var hole in holes)Zones.Add(new ManualZone{Kind=5,Points=hole});
  Brush=null;Mode=finish?"boundary":"edit";Status="AP.EditBoundary";ClearInputHistory();Revision++;
  if(finish)EnterEntranceStage();
 }
}

public partial class PlanTool {
 BrushSelection activeBrush;
 Point? lastDab;
 int dabDiameter;
 readonly Dictionary<(int,int),BrushRoadIndex> brushTiles=new Dictionary<(int,int),BrushRoadIndex>();
 readonly Dictionary<(int,int),bool> brushWetCorners=new Dictionary<(int,int),bool>();
 readonly Dictionary<(int,int),bool> brushBlocked=new Dictionary<(int,int),bool>();
 List<(Point a,Point b)> brushLines=new List<(Point,Point)>();
 List<(Point a,Point b,int width)> brushStrips=new List<(Point,Point,int)>();
 int drawnVersion=-1;
 void EndDab(){activeBrush?.EndStroke();lastDab=null;}
 void ResetBrushTool(){EndDab();activeBrush=null;ClearBrushObstacles();brushLines.Clear();brushStrips.Clear();drawnVersion=-1;}
 // Search once per visited tile. Subdivide native curves, including custom roads,
 // before comparing their elevation with the terrain along the actual span.
 BrushRoadIndex CollectBrushRoads(int tx,int ty){
  const int size=128;
  var index=new BrushRoadIndex();
  var box=new Bounds2(new float2(tx*size-8,ty*size-8),new float2((tx+1)*size+8,(ty+1)*size+8));
  var terrain=World.GetOrCreateSystemManaged<TerrainSystem>().GetHeightData();
  var tree=World.GetOrCreateSystemManaged<Game.Net.SearchSystem>().GetNetSearchTree(true,out var job);job.Complete();
  using(var entities=new NativeList<Entity>(Allocator.Temp)){
   var query=new NearbyEntity{Box=box,Items=entities};tree.Iterate(ref query);
   var seen=new HashSet<Entity>();
   foreach(var e in entities){
    if(!seen.Add(e)||!Live(e)||!EntityManager.HasComponent<Road>(e)||!EntityManager.HasComponent<Game.Net.Curve>(e)||!EntityManager.HasComponent<PrefabRef>(e))continue;
    var prefab=EntityManager.GetComponentData<PrefabRef>(e).m_Prefab;if(!EntityManager.HasComponent<NetGeometryData>(prefab))continue;
    double width=EntityManager.GetComponentData<NetGeometryData>(prefab).m_DefaultWidth;
    var curve=EntityManager.GetComponentData<Game.Net.Curve>(e).m_Bezier;
    int count=Math.Max(1,(int)Math.Ceiling((math.distance(curve.a,curve.b)+math.distance(curve.b,curve.c)+math.distance(curve.c,curve.d))/4));
    var prev=curve.a;
    for(int i=1;i<=count;i++){
     var next=MathUtils.Position(curve,i/(float)count);var mid=(next+prev)*.5f;
     if(Math.Abs(mid.y-TerrainUtils.SampleHeight(ref terrain,mid))<=4)
      index.Add(new RoadFill.Edge(new Point(prev.x,prev.z),new Point(next.x,next.z),width));
     prev=next;
    }
   }
  }
  return index;
 }
 void ClearBrushObstacles(){brushTiles.Clear();brushBlocked.Clear();brushWetCorners.Clear();}
 Func<int,int,bool> BrushObstacles(){
  WaterSurfaceData<SurfaceWater> water=default;bool ready=false;
  bool Wet(double x,double y){
   if(!ready){water=World.GetOrCreateSystemManaged<WaterSystem>().GetSurfaceData(out var job);job.Complete();ready=true;}
   return WaterUtils.SampleDepth(ref water,new float3((float)x,0,(float)y))>.05f;
  }
  bool Corner(int x,int y){
   if(!brushWetCorners.TryGetValue((x,y),out bool wet))brushWetCorners[(x,y)]=wet=Wet(x,y);
   return wet;
  }
  return (x,y)=>{
   if(brushBlocked.TryGetValue((x,y),out bool result))return result;
   const int size=BrushSelection.Cell;
   var center=new Point((x+.5)*size,(y+.5)*size);
   int tx=(int)Math.Floor(center.X/128),ty=(int)Math.Floor(center.Y/128);
   if(!brushTiles.TryGetValue((tx,ty),out var roads))brushTiles[(tx,ty)]=roads=CollectBrushRoads(tx,ty);
   int xx=x*size,yy=y*size;
   result=roads.Blocked(center)||Wet(center.X,center.Y)||Corner(xx,yy)||Corner(xx+size,yy)||Corner(xx,yy+size)||Corner(xx+size,yy+size);
   return brushBlocked[(x,y)]=result;
  };
 }
 internal bool BrushBoundary(BrushSelection brush,out List<Point> outer,out List<List<Point>> holes){
  EndDab();ClearBrushObstacles();outer=null;holes=null;
  var blocked=BrushObstacles();
  return brush.StillDry(blocked)&&brush.Outline(blocked,out outer,out holes);
 }
 void PaintBoundary(PlanSystem s,float3 hit,bool pressed,bool back){
  if(!ReferenceEquals(activeBrush,s.Brush)){ResetBrushTool();activeBrush=s.Brush;}
  if(activeBrush==null)return;
  var cursor=new Point(hit.x,hit.z);int diameter=s.BrushDiameter;
  if(back){EndDab();if(!activeBrush.Undo())s.Request("boundaryMethod","polygon");s.Revision++;}
  else if(pressed||applyAction.IsPressed()&&lastDab.HasValue){
   if(pressed){EndDab();ClearBrushObstacles();}
   var from=lastDab??cursor;var delta=cursor-from;double travel=delta.Length;
   if(pressed||travel>=BrushSelection.Cell*.5||diameter!=dabDiameter){
    int steps=Math.Max(1,(int)Math.Ceiling(travel/(diameter*.25)));
    var blocked=BrushObstacles();bool wasEmpty=activeBrush.Count==0;
    if(travel<=2048)for(int i=1;i<=steps;i++)activeBrush.Stamp(from+delta*(i/(double)steps),diameter*.5,blocked);
    if(wasEmpty&&activeBrush.Count>0){s.Elevation=hit.y;s.Revision++;}
    string status=activeBrush.Limited?"AP.BrushShape":"AP.Brush";
    if(s.Status!=status){s.Status=status;s.Revision++;}
    lastDab=cursor;dabDiameter=diameter;
   }
  }else EndDab();
  DrawBrush(s,hit);
 }
 void DrawBrush(PlanSystem s,float3? cursor){
  if(activeBrush==null||!ReferenceEquals(s.Brush,activeBrush))return;
  if(drawnVersion!=activeBrush.Version){
   brushLines=activeBrush.Lines().ToList();brushStrips=activeBrush.Strips().ToList();drawnVersion=activeBrush.Version;
  }
  var overlay=World.GetOrCreateSystemManaged<OverlayRenderSystem>();var buffer=overlay.GetBuffer(out var writer);writer.Complete();
  var blue=new Color(.31f,.76f,.97f,.9f);
  if(cursor.HasValue)buffer.DrawCircle(blue,new Color(.31f,.76f,.97f,.09f),.35f,OverlayRenderSystem.StyleFlags.Projected,new float2(0,1),cursor.Value,s.BrushDiameter);
  var tint=new Color(.24f,.68f,.92f,.18f);
  foreach(var strip in brushStrips)buffer.DrawLine(tint,tint,0,OverlayRenderSystem.StyleFlags.Projected,new Line3.Segment(WorldPoint(strip.a,s.Elevation),WorldPoint(strip.b,s.Elevation)),strip.width,new float2(0));
  foreach(var line in brushLines)buffer.DrawLine(blue,blue,0,OverlayRenderSystem.StyleFlags.Projected,new Line3.Segment(WorldPoint(line.a,s.Elevation),WorldPoint(line.b,s.Elevation)),.7f,new float2(0));
  overlay.AddBufferWriter(default);
 }
}
}
