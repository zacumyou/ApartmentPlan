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
 internal bool EditableBrush=>BrushSelection.Editable(Mode,Brush!=null,NativeCommitted);
 internal bool CanChooseBoundary=>(CanFill||Mode=="brush")&&Open&&!NativeCommitted&&EditingPlan<0&&(!LayoutPending||Mode=="brush");
 void ChooseBoundary(string method){
  if(!CanChooseBoundary||LayoutPending)return;
  if(Mode=="brush"&&Brush?.Count>0){
   if(method=="polygon")FinishBrush(false);
   return;
  }
  Brush=null;Mode="boundary";Status="AP.Draw";
  if(method=="brush"){Brush=new BrushSelection();Mode="brush";Status="AP.Brush";Activate();}
  else if(method=="fill")ToggleFill();
  Revision++;
 }
 internal void BrushLimit(PlanLimitException limit){
  if(Status==limit.Status&&limitCurrent==limit.Current)return;
  SetLimit(limit.Status,limit.Current,limit.Maximum);Revision++;
 }
 internal void BrushChanged(){
  if(Brush==null)return;
  if(!Brush.Changing){
   Mode="brush";
   Brush.Delay.Cancel();CancelLayout();ClearInputHistory();
   LayoutOutdated=false;Draft=null;Preview.Clear();treePlan=null;treeKey=null;PlannedTrees.Clear();
   Boundary.Clear();Entrances.Clear();VillaConnections.Clear();Entrance=null;
   foreach(var exclusion in Brush.Exclusions)Zones.Remove(exclusion);
   Brush.Exclusions.Clear();NativeAuditAvailable=false;
   Status="AP.Brush";Revision++;
  }
  Brush.Changing=true;
 }
 internal void BrushReleased(){
  if(Brush==null||!Brush.Changing)return;
  Brush.Changing=false;
  if(Brush.Count>0&&Mod.Options.AutoCalculate)Brush.Delay.Release(UnityEngine.Time.realtimeSinceStartupAsDouble);
  Revision++;
 }
 void PollBrush(){
  if(!Open||Mode!="brush"||Brush==null||NativeCommitted||!Mod.Options.AutoCalculate||commands.Count>0||
     !catalogReady||CatalogLoading||LayoutPending||!Brush.Delay.Pending)return;
  var tool=World.GetExistingSystemManaged<PlanTool>();
  if(tool==null||World.GetExistingSystemManaged<Game.Tools.ToolSystem>()?.activeTool!=tool)return;
  if(Brush.Delay.Take(UnityEngine.Time.realtimeSinceStartupAsDouble,Brush.Changing||tool.BrushPressed)){
   try{FinishBrush(true);}
   catch(Exception ex){Trace.Failure("brush.calculate",ex);Status="AP.Error";Revision++;}
  }
 }
 List<PlanRoute> FindBrushEntrances(){
  var streets=new List<PlanRoute>();
  var frontages=CollectVillaExistingRoads(streets);
  var gates=BrushFrontage.Find(Brush,Boundary,streets,Mod.Options.VillaConnectionDistance);
  Entrances.Clear();Entrance=null;
  if(Villa){
   var previous=VillaConnections.ToArray();VillaConnections.Clear();
   VillaConnections.AddRange(previous.Where(c=>c.Manual&&TowerGeometry.Distance(c.Boundary,Boundary)<.1));
   foreach(var gate in gates){
    if(VillaConnections.Any(c=>(c.Boundary-gate.Boundary).Length<5))continue;
    gate.Disabled=previous.Any(c=>c.Disabled&&(c.Boundary-gate.Boundary).Length<20);
    VillaConnections.Add(gate);
   }
   SyncVillaEntrances();villaBoundaryDirty=false;
  }else if(gates.Count>0){
   var options=ConstructionOptions(false);
   foreach(var gate in gates.Take(12)){
    var proposed=new[]{gate.Boundary};
    if(!Tower&&ResidentialLayout.CheckEntranceFootprints(Boundary,proposed,options)!=null)continue;
    if(Tower&&(options.TowerParking!=null||options.TowerWithoutParking)){
     try{TowerLayout.Generate(Boundary,proposed,Array.Empty<Asset>(),options,Zones,true);}
     catch(ArgumentException e) when(e.Message=="AP.Tower.EntranceFit"){continue;}
    }
    Entrances.Add(gate.Boundary);Entrance=gate.Boundary;break;
   }
  }
  if(Entrances.Count==0){
   Status=gates.Count==0?"AP.Villa.NoNearbyRoad":Villa?"AP.Villa.NoConnection":Tower?"AP.Tower.EntranceFit":"AP.EntranceFit";
   Trace.Sample("brush.roads.failed","roads="+streets.Count+" gates="+gates.Count+" frontage="+frontages.Count+" status="+Status,true);
  }
  return frontages;
 }
 void FinishBrush(bool calculate){
  if(Mode!="brush"||Brush==null||Brush.Count==0||NativeCommitted)return;
  Brush.Delay.Cancel();Brush.Changing=false;
  var tool=World.GetExistingSystemManaged<PlanTool>();
  if(tool==null||!tool.BrushBoundary(Brush,out var boundary,out var holes)){
   var limit=Brush.Limit;
   if(limit!=null)SetLimit(limit.Status,limit.Current,limit.Maximum);
   else Status=Brush.Failure=="small"?"AP.BrushSmall":"AP.BrushShape";
   Trace.Sample("brush.finish.failed","reason="+(tool==null?"tool":limit?.Status??Brush.Failure)+" cells="+Brush.Count,true);
   Revision++;return;
  }
  // The cells and undo stack remain authoritative. Only the planner and
  // construction snapshot need a contour. Explicit polygon editing detaches it.
  CancelLayout();Draft=null;Preview.Clear();LayoutOutdated=false;
  Boundary.Clear();Boundary.AddRange(boundary);
  foreach(var exclusion in Brush.Exclusions)Zones.Remove(exclusion);
  Brush.Exclusions.Clear();
  foreach(var hole in holes){
   var exclusion=new ManualZone{Kind=5,Points=hole};
   Brush.Exclusions.Add(exclusion);Zones.Add(exclusion);
  }
  ClearInputHistory();Revision++;
  if(!calculate){Brush=null;Entrances.Clear();VillaConnections.Clear();Entrance=null;Mode="edit";Status="AP.EditBoundary";return;}
  waitForSiteCalculation=false;
  var roads=FindBrushEntrances();
  if(Entrances.Count>0)CalculateLayout(brushRoads:roads);
 }
}

public partial class PlanTool {
 BrushSelection activeBrush;
 Point? lastDab;bool erasing;
 int dabDiameter;
 readonly Dictionary<(int,int),BrushRoadIndex> brushTiles=new Dictionary<(int,int),BrushRoadIndex>();
 readonly Dictionary<(int,int),bool> brushWetMargins=new Dictionary<(int,int),bool>();
 readonly Dictionary<(int,int),bool> brushWetCorners=new Dictionary<(int,int),bool>();
 readonly Dictionary<(int,int),bool> brushBlocked=new Dictionary<(int,int),bool>();
 List<(Point a,Point b)> brushLines=new List<(Point,Point)>();
 List<(Point a,Point b,int width)> brushStrips=new List<(Point,Point,int)>();
 int drawnVersion=-1;bool drawnAtRest;
 double nextCurbPreview;
 void EndDab(){activeBrush?.EndStroke();lastDab=null;}
 void ResetBrushTool(){EndDab();activeBrush=null;ClearBrushObstacles();brushLines.Clear();brushStrips.Clear();drawnVersion=-1;}
 // Search once per visited tile. Subdivide native curves, including custom roads,
 // before comparing their elevation with the terrain along the actual span.
 BrushRoadIndex CollectBrushTile(int tx,int ty){
  const int size=BrushBuildingMask.Size;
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
    if(EntityManager.HasComponent<Game.Net.Composition>(e)){
     var built=EntityManager.GetComponentData<Game.Net.Composition>(e).m_Edge;
     if(EntityManager.HasComponent<NetCompositionData>(built)){
      var data=EntityManager.GetComponentData<NetCompositionData>(built);
      if((data.m_Flags.m_General&(CompositionFlags.General.Elevated|CompositionFlags.General.Tunnel))!=0)continue;
      if(data.m_Width>0&&math.isfinite(data.m_Width))width=data.m_Width;
     }
    }
    var curve=EntityManager.GetComponentData<Game.Net.Curve>(e).m_Bezier;
    int count=Math.Max(1,(int)Math.Ceiling((math.distance(curve.a,curve.b)+math.distance(curve.b,curve.c)+math.distance(curve.c,curve.d))/2));
    var prev=curve.a;
    for(int i=1;i<=count;i++){
     var next=MathUtils.Position(curve,i/(float)count);var mid=(next+prev)*.5f;
     if(Math.Abs(mid.y-TerrainUtils.SampleHeight(ref terrain,mid))<=4)
      index.Add(new RoadFill.Edge(new Point(prev.x,prev.z),new Point(next.x,next.z),width));
     prev=next;
    }
   }
   // A building's mesh may end before its yard. Also query lot owners
   // for large facilities whose origin and mesh lie outside this tile.
   seen.Clear();entities.Clear();
   var objects=World.GetOrCreateSystemManaged<Game.Objects.SearchSystem>().GetStaticSearchTree(true,out var objectsJob);
   objectsJob.Complete();query.Skip=BoundsMask.IsTree;objects.Iterate(ref query);
   foreach(var e in entities)AddBuilding(e);
   entities.Clear();
   var areas=World.GetOrCreateSystemManaged<Game.Areas.SearchSystem>().GetSearchTree(true,out var areasJob);
   areasJob.Complete();
   var lots=new NearbyArea{Box=box,Items=entities};areas.Iterate(ref lots);
   foreach(var lot in entities){
    if(!Live(lot)||!EntityManager.HasComponent<Game.Areas.Lot>(lot)||!EntityManager.HasComponent<Game.Common.Owner>(lot))continue;
    AddBuilding(EntityManager.GetComponentData<Game.Common.Owner>(lot).m_Owner);
   }
   void AddBuilding(Entity e){
    if(!Live(e)||!EntityManager.HasComponent<Game.Buildings.Building>(e)||!seen.Add(e)||
       !EntityManager.HasComponent<Game.Objects.Transform>(e)||!EntityManager.HasComponent<PrefabRef>(e))return;
    var prefab=EntityManager.GetComponentData<PrefabRef>(e).m_Prefab;
    if(!EntityManager.HasComponent<BuildingData>(prefab))return;
    var lot=EntityManager.GetComponentData<BuildingData>(prefab).m_LotSize;
    var tr=EntityManager.GetComponentData<Game.Objects.Transform>(e);
    var center=tr.m_Position;
    double width=lot.x*8,depth=lot.y*8;
    if(width<=0||depth<=0){
     if(!EntityManager.HasComponent<ObjectGeometryData>(prefab))return;
     var bounds=EntityManager.GetComponentData<ObjectGeometryData>(prefab).m_Bounds;
     center+=math.rotate(tr.m_Rotation,(bounds.min+bounds.max)*.5f);
     width=bounds.max.x-bounds.min.x;depth=bounds.max.z-bounds.min.z;
    }
    var right=math.rotate(tr.m_Rotation,new float3(1,0,0));
    if(index.Buildings==null)index.Buildings=new BrushBuildingMask(tx,ty);
    index.Buildings.Add(new Point(center.x,center.z),new Point(right.x,right.z),width,depth);
   }
  }
  return index;
 }
 void ClearBrushObstacles(){brushTiles.Clear();brushBlocked.Clear();brushWetCorners.Clear();brushWetMargins.Clear();}
 Func<int,int,bool> BrushObstacles(out Func<int,int,BrushRoadIndex> dryRoads){
  WaterSurfaceData<SurfaceWater> water=default;bool ready=false;
  bool Wet(double x,double y){
   if(!ready){water=World.GetOrCreateSystemManaged<WaterSystem>().GetSurfaceData(out var job);job.Complete();ready=true;}
   return WaterUtils.SampleDepth(ref water,new float3((float)x,0,(float)y))>.05f;
  }
  bool Corner(int x,int y){
   if(!brushWetCorners.TryGetValue((x,y),out bool wet))brushWetCorners[(x,y)]=wet=Wet(x,y);
   return wet;
  }
  const int size=BrushSelection.Cell;
  BrushRoadIndex Tile(int x,int y){
   int tx=x>>5,ty=y>>5; // 32 cells per tile, including negative coordinates
   if(!brushTiles.TryGetValue((tx,ty),out var roads))brushTiles[(tx,ty)]=roads=CollectBrushTile(tx,ty);
   return roads;
  }
  bool WaterCell(int x,int y){
   int xx=x*size,yy=y*size;
   return Wet(xx+size*.5,yy+size*.5)||Corner(xx,yy)||Corner(xx+size,yy)||Corner(xx,yy+size)||Corner(xx+size,yy+size);
  }
  // Like corners, cell centres are scoped to one stroke. The final
  // construction boundary still collects the current water and obstacles.
  dryRoads=(x,y)=>{
   if(!brushWetMargins.TryGetValue((x,y),out bool wet))brushWetMargins[(x,y)]=wet=WaterCell(x,y);
   return wet?null:Tile(x,y);
  };
  return (x,y)=>{
   if(brushBlocked.TryGetValue((x,y),out bool result))return result;
   var tile=Tile(x,y);
   result=tile.BuildingAt(x,y)||tile.Blocked(new Point((x+.5)*size,(y+.5)*size))||WaterCell(x,y);
   return brushBlocked[(x,y)]=result;
  };
 }
 internal bool BrushPressed=>applyAction.IsPressed()||secondaryApplyAction.IsPressed()||pendingPress;
 internal bool BrushBoundary(BrushSelection brush,out List<Point> outer,out List<List<Point>> holes){
  EndDab();ClearBrushObstacles();outer=null;holes=null;
  var blocked=BrushObstacles(out var roads);
  return brush.FinishRoads(blocked,out outer,out holes,roads);
 }
 void PaintBoundary(PlanSystem s,float3 hit,bool pressed,bool back){
  if(!ReferenceEquals(activeBrush,s.Brush)){ResetBrushTool();activeBrush=s.Brush;}
  if(activeBrush==null)return;
  var cursor=new Point(hit.x,hit.z);int diameter=s.BrushDiameter;
  bool start=pressed||back;
  if(start){
   EndDab();ClearBrushObstacles();erasing=back;
   if(activeBrush.Delay.Pending)s.BrushChanged();
  }
  bool held=erasing?secondaryApplyAction.IsPressed():applyAction.IsPressed();
  if(start||held&&lastDab.HasValue){
   var from=lastDab??cursor;var delta=cursor-from;double travel=delta.Length;
   if(start||travel>=BrushSelection.Cell*.5||diameter!=dabDiameter){
    int steps=Math.Max(1,(int)Math.Ceiling(travel/(diameter*.25)));
    var blocked=erasing?null:BrushObstacles(out _);
    bool wasEmpty=activeBrush.Count==0;int version=activeBrush.Version;
    if(travel<=2048)for(int i=1;i<=steps;i++){
     var point=from+delta*(i/(double)steps);
     if(erasing)activeBrush.Erase(point,diameter*.5);
     else activeBrush.Stamp(point,diameter*.5,blocked);
    }
    if(version!=activeBrush.Version){
     s.BrushChanged();
     if(wasEmpty||activeBrush.Count==0){if(wasEmpty)s.Elevation=hit.y;s.Revision++;}
    }
    var limit=activeBrush.Limit;
    if(limit!=null)s.BrushLimit(limit);
    lastDab=cursor;dabDiameter=diameter;
   }
  }else EndDab();
  DrawBrush(s,hit);
 }
 void DrawBrush(PlanSystem s,float3? cursor){
  if(activeBrush==null||!ReferenceEquals(s.Brush,activeBrush))return;
  bool atRest=!lastDab.HasValue;
  if(atRest&&!BrushPressed)s.BrushReleased();
  if(drawnVersion!=activeBrush.Version||atRest!=drawnAtRest){
   // Keep the cursor responsive. While held, refresh the fitted overlay
   // at most ten times a second. Always flush the last stroke on release.
   double now=UnityEngine.Time.realtimeSinceStartupAsDouble;
   bool live=!atRest&&activeBrush.HasMargin&&activeBrush.Count<=8192;
   if(!live||drawnVersion<0||drawnAtRest||now>=nextCurbPreview){
    if(!(live||atRest)||activeBrush.Count==0||!activeBrush.PreviewInto(BrushObstacles(out var roads),brushLines,brushStrips,roads))
     activeBrush.GridPreview(brushLines,brushStrips);
    if(live)nextCurbPreview=now+.10;
    drawnVersion=activeBrush.Version;drawnAtRest=atRest;
   }
  }
  var overlay=World.GetOrCreateSystemManaged<OverlayRenderSystem>();var buffer=overlay.GetBuffer(out var writer);writer.Complete();
  var blue=new Color(.31f,.76f,.97f,.9f);
  if(cursor.HasValue)buffer.DrawCircle(blue,new Color(.31f,.76f,.97f,.09f),.35f,OverlayRenderSystem.StyleFlags.Projected,new float2(0,1),cursor.Value,s.BrushDiameter);
  var tint=new Color(.24f,.68f,.92f,.18f);
  if(s.Draft==null)foreach(var strip in brushStrips)buffer.DrawLine(tint,tint,0,OverlayRenderSystem.StyleFlags.Projected,new Line3.Segment(WorldPoint(strip.a,s.Elevation),WorldPoint(strip.b,s.Elevation)),strip.width,new float2(0));
  foreach(var line in brushLines)buffer.DrawLine(blue,blue,0,OverlayRenderSystem.StyleFlags.Projected,new Line3.Segment(WorldPoint(line.a,s.Elevation),WorldPoint(line.b,s.Elevation)),.7f,new float2(0));
  foreach(var entrance in s.Entrances)buffer.DrawCircle(new Color(.43f,.95f,.58f,.95f),new Color(.43f,.95f,.58f,.35f),.45f,OverlayRenderSystem.StyleFlags.Projected,new float2(0,1),WorldPoint(entrance,s.Elevation),6);
  overlay.AddBufferWriter(default);
 }
}
}
