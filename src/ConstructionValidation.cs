using System;
using System.Linq;
using System.Collections.Generic;
using Colossal.Mathematics;
using Game.Common;
using Game.Prefabs;
using Game.Tools;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
namespace ApartmentPlan {
public partial class ConstructionTool {
 sealed class ValidationResult {internal readonly List<Entity> Buildings=new List<Entity>();internal int NewBuildings;internal bool Valid;internal string Detail="";}
 struct FrontageCandidate {internal Bezier4x3 Curve;internal Game.Net.EdgeGeometry Geometry;internal CompositionFlags Flags;}
 // Query the actual frontage bounds, not every edge in the city. The net
 // search tree can lag a preview or a just-applied road by several frames.
 IEnumerable<int> FrontageSnapshotSteps(SpatialLookup<FrontageCandidate> index,List<Entity> buildings,Plan plan){
  var low=new float2(float.MaxValue);var high=new float2(float.MinValue);int visited=0;
  foreach(var b in buildings){
   if(!PreviewBuilding(b))continue;
   var data=EntityManager.GetComponentData<BuildingData>(EntityManager.GetComponentData<PrefabRef>(b).m_Prefab);
   var front=Game.Buildings.BuildingUtils.CalculateFrontPosition(EntityManager.GetComponentData<Game.Objects.Transform>(b),data.m_LotSize.y).xz;
   low=math.min(low,front);high=math.max(high,front);
   if(++visited%32==0)yield return 0;
  }
  if(visited==0)yield break;
  var snapshot=new HashSet<Entity>(stagedRoads);
  using(var nearby=new NativeList<Entity>(Allocator.Temp)){
   var tree=World.GetOrCreateSystemManaged<Game.Net.SearchSystem>().GetNetSearchTree(true,out var job);job.Complete();
   var query=new PlanSystem.WalkRoadQuery{Bounds=new Bounds2(low-9f,high+9f),Items=nearby};tree.Iterate(ref query);
   foreach(var e in nearby)snapshot.Add(e);
  }
  using(var q=EntityManager.CreateEntityQuery(ComponentType.ReadOnly<Temp>(),ComponentType.ReadOnly<Game.Net.EdgeGeometry>(),ComponentType.Exclude<Deleted>()))
  using(var es=q.ToEntityArray(Allocator.Temp))foreach(var e in es)snapshot.Add(e);
  visited=0;
  foreach(var edge in snapshot){
   if(++visited%32==0){SetProgress(ConstructionPhases.Range(90,93,visited,snapshot.Count));yield return 0;}
   if(!EntityManager.Exists(edge)||EntityManager.HasComponent<Deleted>(edge)||!EntityManager.HasComponent<Game.Net.Composition>(edge)||
      !EntityManager.HasComponent<Game.Net.EdgeGeometry>(edge)||!EntityManager.HasComponent<Game.Net.Curve>(edge)||
      !EntityManager.HasBuffer<Game.Buildings.ConnectedBuilding>(edge))continue;
   if(EntityManager.HasComponent<Temp>(edge)&&(EntityManager.GetComponentData<Temp>(edge).m_Flags&TempFlags.Delete)!=0)continue;
   if(plan?.Villa==true&&!VillaInternalRoad(edge,plan))continue;
   var composition=EntityManager.GetComponentData<Game.Net.Composition>(edge).m_Edge;
   if(!EntityManager.HasComponent<NetCompositionData>(composition))continue;
   var flags=EntityManager.GetComponentData<NetCompositionData>(composition).m_Flags;
   if((flags.m_General&(CompositionFlags.General.Elevated|CompositionFlags.General.Tunnel))!=0)continue;
   var geometry=EntityManager.GetComponentData<Game.Net.EdgeGeometry>(edge);
   var min=new float2(float.MaxValue);var max=new float2(float.MinValue);
   foreach(var c in new[]{geometry.m_Start.m_Left,geometry.m_Start.m_Right,geometry.m_End.m_Left,geometry.m_End.m_Right}){
    min=math.min(min,math.min(math.min(c.a.xz,c.b.xz),math.min(c.c.xz,c.d.xz)));
    max=math.max(max,math.max(math.max(c.a.xz,c.b.xz),math.max(c.c.xz,c.d.xz)));
   }
   index.Add(new FrontageCandidate{Curve=EntityManager.GetComponentData<Game.Net.Curve>(edge).m_Bezier,Geometry=geometry,Flags=flags},min.x-8.4,min.y-8.4,max.x+8.4,max.y+8.4);
  }
  Trace.Event("construction.frontage.snapshot","edges="+snapshot.Count+" scans=1");
 }
 bool VillaInternalRoad(Entity edge,Plan plan){
  if(!EntityManager.Exists(edge)||!EntityManager.HasComponent<Game.Net.Curve>(edge))return false;
  if(EntityManager.HasComponent<Temp>(edge)&&EntityManager.GetComponentData<Temp>(edge).m_Original!=Entity.Null&&!plan.VillaExistingRoadsOnly)return false;
  var curve=EntityManager.GetComponentData<Game.Net.Curve>(edge).m_Bezier;var mid=MathUtils.Position(curve,.5f);var world=new Point(mid.x,mid.z);
  if(!plan.VillaExistingRoadsOnly&&!Layout.Inside(world,plan.Boundary))return false;var local=plan.Local(world);
  foreach(var route in plan.Routes.Concat(plan.ConstructionRoutes)){for(int i=1;i<route.Points.Count;i++)if((VillaGeometry.Nearest(local,route.Points[i-1],route.Points[i])-local).Length<1)return true;
   foreach(var c in route.Curves??new List<PlanBezier>())if((c.At(c.Parameter(local))-local).Length<1)return true;
  }return false;
 }
 // Native assignment is stronger evidence than our geometric frontage heuristic.
 // Accept existing perimeter roads too; never accept a pending-deletion edge.
 bool HasNativeFrontage(Entity road){
  if(road==Entity.Null||!EntityManager.Exists(road)||EntityManager.HasComponent<Deleted>(road)||!EntityManager.HasComponent<Game.Net.Edge>(road))return false;
  return !EntityManager.HasComponent<Temp>(road)||(EntityManager.GetComponentData<Temp>(road).m_Flags&TempFlags.Delete)==0;
 }
 bool HasFrontageCandidate(Entity building,SpatialLookup<FrontageCandidate> index,out int tested,out int eligible,out int rejected,out int nearestCm){
  tested=eligible=rejected=0;nearestCm=-1;float nearest=float.MaxValue;
  var data=EntityManager.GetComponentData<BuildingData>(EntityManager.GetComponentData<PrefabRef>(building).m_Prefab);
  if((data.m_Flags&Game.Prefabs.BuildingFlags.NoRoadConnection)!=0){rejected=1;return false;}
  var front=Game.Buildings.BuildingUtils.CalculateFrontPosition(EntityManager.GetComponentData<Game.Objects.Transform>(building),data.m_LotSize.y);
  foreach(var candidate in index.At(front.x,front.z)){
   tested++;
   var curve=candidate.Curve;var flags=candidate.Flags;MathUtils.Distance(curve.xz,front.xz,out float t);
   var side=math.dot(MathUtils.Right(MathUtils.Tangent(curve,t).xz),front.xz-MathUtils.Position(curve,t).xz)>=0?flags.m_Right:flags.m_Left;
   if((side&(CompositionFlags.Side.Raised|CompositionFlags.Side.Lowered))!=0){rejected|=2;continue;}
   eligible++;
   var g=candidate.Geometry;
   foreach(var boundary in new[]{g.m_Start.m_Left,g.m_Start.m_Right,g.m_End.m_Left,g.m_End.m_Right}){float distance=MathUtils.Distance(boundary.xz,front.xz,out _);if(distance<8.4f)return true;nearest=math.min(nearest,distance);}
   rejected|=4;
  }
  if(tested==0)rejected|=8;
  if(nearest<float.MaxValue&&nearest<int.MaxValue/100f)nearestCm=(int)math.round(nearest*100);
  return false;
 }
 IEnumerable<int> ValidateSteps(ValidationResult result){
  failureStage=4;hiddenModels=false;ClearWarnings();ClearEvidence();Metrics.Clear();Metrics["ValidationCompleted"]=0;SetProgress(80);
  var draft=Plans?.Draft;bool roadsFirst=ConstructionPhases.RoadsFirst(draft,villaStage);
  int edges=0,errors=0,blocked=0,replacements=0;var buildings=result.Buildings;
  var candidates=new SpatialLookup<Tuple<Entity,Entity,Game.Objects.Transform>>(8);var matchedBuildings=new HashSet<Entity>();
  temps.CompleteDependency();
  using(var entities=temps.ToEntityArray(Allocator.Temp)){
   var roots=NetworkReplacementRoots(entities);Metrics["PreviewTempCount"]=entities.Length;Metrics["ReplacementRoots"]=roots.Count;Metrics["SubmittedCourses"]=submittedCourses.Count;Metrics["SubmittedConnections"]=submittedConnections.Count;
   var survivors=new List<Entity>();
   foreach(var candidate in entities){
    if((EntityManager.GetComponentData<Temp>(candidate).m_Flags&TempFlags.Delete)==0&&EntityManager.HasComponent<Game.Net.Edge>(candidate)&&EntityManager.HasComponent<Game.Net.Curve>(candidate)&&EntityManager.HasComponent<PrefabRef>(candidate))survivors.Add(candidate);
   }
   var vetoed=new HashSet<Entity>();
   foreach(var e in entities){var t=EntityManager.GetComponentData<Temp>(e);
    if(EntityManager.HasComponent<Error>(e)){errors++;TraceErrors(e);}
    if(t.m_Original!=Entity.Null&&(t.m_Flags&TempFlags.Delete)!=0){
     var original=t.m_Original;
     bool building=EntityManager.HasComponent<Game.Buildings.Building>(original);
     bool edge=EntityManager.HasComponent<Game.Net.Edge>(original);
     bool replaced=edge&&(IsNetworkReplacement(original,roots)||CoversRoadBySurvivors(original,survivors));
     if(NetworkReplacementPolicy.BlocksPlacement(building,edge,replaced)){
      blocked++;vetoed.Add(original);Evidence(original,1,(int)t.m_Flags);WarningEntity(original);warningNotice="AP.Warning.Protected";
     }else if(replaced)replacements++;
    }
    if(EntityManager.HasComponent<Game.Net.Edge>(e))edges++;
    if(t.m_Original==Entity.Null&&(t.m_Flags&TempFlags.Delete)==0&&EntityManager.HasComponent<Game.Buildings.Building>(e)&&EntityManager.HasComponent<Game.Objects.Transform>(e)&&EntityManager.HasComponent<PrefabRef>(e))
    {result.NewBuildings++;var transform=EntityManager.GetComponentData<Game.Objects.Transform>(e);var position=transform.m_Position;
     candidates.Add(Tuple.Create(e,EntityManager.GetComponentData<PrefabRef>(e).m_Prefab,transform),position.x-1,position.z-1,position.x+1,position.z+1);}

   }
   Trace.Event("construction.deletion.classified","networkReplacements="+replacements+" blocked="+blocked+" scopedRoots="+roots.Count);
   if(blocked>0)TraceBlockedDeletions(entities,blocked,vetoed);
  }
  Metrics["Edges"]=edges;Metrics["Errors"]=errors;Metrics["BlockedDeletions"]=blocked;Metrics["NetworkReplacements"]=replacements;
  if(blocked>0){Metrics["FailureFlags"]=1;result.Detail="Native operation would delete an existing object; blocked="+blocked+" (see construction.deletion.* log)";yield break;}
  if(roadsFirst&&!previewModels&&!ConstructionPhases.CanCommit(false,true,expected.Count,result.NewBuildings)){
   Metrics["FailureFlags"]=2;result.Detail="Building preview still present during road-only confirmation";yield break;
  }
  yield return 1;
  foreach(var target in expected){Entity found=Entity.Null;foreach(var c in candidates.At(target.Item2.x,target.Item2.z)){
   if(matchedBuildings.Contains(c.Item1)||c.Item2!=target.Item1||math.distancesq(c.Item3.m_Position,target.Item2)>=1||math.abs(math.dot(c.Item3.m_Rotation.value,target.Item3.value))<=.999)continue;
   if(!PreviewBuilding(c.Item1)||EntityManager.GetComponentData<PrefabRef>(c.Item1).m_Prefab!=target.Item1)continue;found=c.Item1;break;
  }if(found==Entity.Null){WarningObject(target.Item1,target.Item2,target.Item3,true);warningNotice="AP.Warning.Missing";Metrics["FailureFlags"]=2;result.Detail="Native building preview incomplete: "+buildings.Count+"/"+expected.Count;yield break;}if((EntityManager.GetComponentData<Temp>(found).m_Flags&TempFlags.Hidden)!=0)hiddenModels=true;
  buildings.Add(found);matchedBuildings.Add(found);SetProgress(ConstructionPhases.Range(80,83,buildings.Count,expected.Count));yield return 0;}
  if(roadsFirst){
   // There is no committed frontage until the initial road graph settles.
   // Still require every submitted model, deletion checks and zero native errors.
   m_ErrorQuery.CompleteDependency();
   Metrics["Buildings"]=buildings.Count;Metrics["ValidationCompleted"]=1;Metrics["NativeErrorEntities"]=m_ErrorQuery.CalculateEntityCount();
   Metrics["FailureFlags"]=(edges==0?512:0)|(errors>0||!m_ErrorQuery.IsEmptyIgnoreFilter?256:0);
   Notice=draft.RotationWarnings>0?"AP.TurnedRoadStage":"AP.RoadStageHint";result.Valid=Metrics["FailureFlags"]==0;
   result.Detail="road preview edges="+edges+" models="+buildings.Count+" errors="+errors;
   yield break;
  }
  failureStage=5;SetProgress(83);
  foreach(var step in ValidateTreesSteps())yield return step;
  if(appliedTrees.Count!=expectedTrees.Count){Metrics["FailureFlags"]=4;result.Detail="Native tree preview incomplete: "+appliedTrees.Count+"/"+expectedTrees.Count;yield break;}
  failureStage=6;SetProgress(85);
  foreach(var step in ValidatePavementSteps())yield return step;
  string pavement="pavement="+appliedPavement.Count+"/"+expectedPavement.Count;
  if(appliedPavement.Count!=expectedPavement.Count){Metrics["FailureFlags"]=8;result.Detail="Native pavement preview incomplete: "+pavement;yield break;}
  failureStage=7;SetProgress(87);
  foreach(var step in MatchParkingPreviewsSteps())yield return step;
  failureStage=8;SetProgress(89);
  bool villa=draft?.Villa==true,needIndex=false;
  int checkedCount=0;
  foreach(var b in buildings){
   if(!PreviewBuilding(b)){Metrics["FailureFlags"]=16;result.Detail="Preview changed before frontage check";yield break;}
   if(ConstructionPhases.NeedsGeometry(villa,villa&&HasNativeFrontage(EntityManager.GetComponentData<Game.Buildings.Building>(b).m_RoadEdge))){needIndex=true;break;}
   if(++checkedCount%32==0)yield return 0;
  }
  var frontageIndex=new SpatialLookup<FrontageCandidate>(32);
  SetProgress(90);
  if(needIndex)foreach(var step in FrontageSnapshotSteps(frontageIndex,buildings,draft))yield return step;
  int buildingIndex=0,advisory=0;
  int frontage=0,roadCandidates=0,nativeFrontageAccepted=0,attached=0,parkingLinks=0,aisleCandidates=0;
  int totalChecks=buildings.Count+appliedBays.Count,done=0;
  int start=needIndex?93:90;
  SetProgress(start);
  foreach(var b in buildings){if(!PreviewBuilding(b)){Metrics["FailureFlags"]=16;result.Detail="Native preview changed during validation; reopen preview";yield break;}
   var road=EntityManager.GetComponentData<Game.Buildings.Building>(b).m_RoadEdge;
   if(road!=Entity.Null)frontage++;
   // Matched buildings are appended in expected order, independently of ECS query order.
   bool turned=turnedBuildings.Contains(buildingIndex++);
   bool nativeAccepted=(villa||turned)&&HasNativeFrontage(road);
   // A stale or pending-deletion reference is never a usable edge. Let the
   // filtered spatial index test a surviving replacement just as for Entity.Null.
   int tested=0,eligible=0,rejected=0,nearestCm=-1;
   bool geometric=!nativeAccepted&&HasFrontageCandidate(b,frontageIndex,out tested,out eligible,out rejected,out nearestCm);
   if(geometric||nativeAccepted){roadCandidates++;if(nativeAccepted)nativeFrontageAccepted++;}
   else if(turned)advisory++;
   else if(Mod.Options.RequireBuildingRoad||draft?.Villa==true){Evidence(b,3,(road==Entity.Null?2:0)|(!HasNativeFrontage(road)?4:0),new Dictionary<string,int>{{"edges",tested},{"connected",eligible},{"ownerKind",rejected},{"coverageCm",nearestCm},{"marginCm",840}});WarningEntity(b,true);warningNotice="AP.Warning.Frontage";}
   SetProgress(ConstructionPhases.Range(start,99,++done,totalChecks));yield return 0;
  }
  foreach(var bay in appliedBays){
   SetProgress(ConstructionPhases.Range(start,99,done++,totalChecks));yield return 0;
   if(!PreviewExists(bay)||!EntityManager.HasComponent<Game.Objects.Attached>(bay)){Evidence(bay,4);WarningEntity(bay,true);warningNotice="AP.Warning.Parking";continue;}
   var parent=EntityManager.GetComponentData<Game.Objects.Attached>(bay).m_Parent;
   if(!EntityManager.Exists(parent)||EntityManager.HasComponent<Deleted>(parent)||!EntityManager.HasComponent<Game.Net.Edge>(parent)){Evidence(bay,4);WarningEntity(bay,true);warningNotice="AP.Warning.Parking";continue;}attached++;
   int previousAisles=aisleCandidates;
   if(EntityManager.HasBuffer<Game.Net.SubLane>(parent))foreach(var lane in EntityManager.GetBuffer<Game.Net.SubLane>(parent,true))if(EntityManager.Exists(lane.m_SubLane)&&!EntityManager.HasComponent<Deleted>(lane.m_SubLane)&&EntityManager.HasComponent<Game.Net.CarLane>(lane.m_SubLane)){aisleCandidates++;break;}
   if(aisleCandidates==previousAisles){Evidence(bay,4);WarningEntity(bay,true);warningNotice="AP.Warning.Parking";}
   if(ParkingConnected(bay,false,out _,out _))parkingLinks++;
  }
  SetProgress(99);Metrics["ValidationCompleted"]=1;
  // No native error suppression, and Apply runs a fresh validation iterator.
  m_ErrorQuery.CompleteDependency();
  result.Detail="buildings="+buildings.Count+" road="+frontage+" roadCandidates="+roadCandidates+" nativeFrontageAccepted="+nativeFrontageAccepted+" bays="+appliedBays.Count+"/"+expectedBays.Count+" attached="+attached+" aisleCandidates="+aisleCandidates+" parkingLinks="+parkingLinks+" networkEdges="+edges+" "+pavement+" errors="+errors;
  Metrics["AttachedBays"]=attached;Metrics["Frontage"]=frontage;Metrics["ParkingLinks"]=parkingLinks;Metrics["NativeErrorEntities"]=m_ErrorQuery.CalculateEntityCount();Metrics["Trees"]=appliedTrees.Count;Metrics["Buildings"]=buildings.Count;Metrics["RoadCandidates"]=roadCandidates;Metrics["Bays"]=appliedBays.Count;Metrics["AisleCandidates"]=aisleCandidates;Metrics["Edges"]=edges;Metrics["Errors"]=errors;
  bool requireRoad=Mod.Options.RequireBuildingRoad||World.GetExistingSystemManaged<PlanSystem>()?.Draft?.Villa==true;
  Metrics["TurnedRoadWarnings"]=advisory;
  bool roadBlocked=requireRoad&&roadCandidates+advisory!=buildings.Count;
  Notice=roadBlocked?"AP.Native.FrontageNeeded":aisleCandidates!=expectedBays.Count?"AP.Native.ParkingNeeded":advisory>0?"AP.TurnedRoadWarning":"AP.Native.ParkingPending";
  Metrics["FailureFlags"]=(roadBlocked?32:0)|(appliedBays.Count!=expectedBays.Count?64:0)|(attached!=expectedBays.Count||aisleCandidates!=expectedBays.Count?128:0)|(errors>0||!m_ErrorQuery.IsEmptyIgnoreFilter?256:0);
  result.Valid=(expected.Count>0||Plans?.CompoundApplying==true&&(expectedBays.Count>0||edges>0))&&!roadBlocked&&appliedBays.Count==expectedBays.Count&&attached==expectedBays.Count&&aisleCandidates==expectedBays.Count&&(Plans?.Draft?.ReferenceStreetsOnly()==true||Plans?.CompoundApplying==true&&roadCandidates==expected.Count||edges>0||villaStage>=2&&stagedRoads.Any(e=>Live(e)&&EntityManager.HasComponent<Game.Net.Edge>(e)))&&errors==0&&m_ErrorQuery.IsEmptyIgnoreFilter;
  if(!result.Valid&&Metrics["FailureFlags"]==0)Metrics["FailureFlags"]=512;
 }
 // Validation yields across frames. A Temp entity can survive conversion while
 // its building, transform or prefab data has already been removed.
 bool PreviewBuilding(Entity e)=>PreviewExists(e)&&EntityManager.HasComponent<Game.Buildings.Building>(e)&&
  EntityManager.HasComponent<Game.Objects.Transform>(e)&&EntityManager.HasComponent<PrefabRef>(e)&&
  EntityManager.HasComponent<BuildingData>(EntityManager.GetComponentData<PrefabRef>(e).m_Prefab);
 bool PreviewExists(Entity e)=>EntityManager.Exists(e)&&!EntityManager.HasComponent<Deleted>(e)&&EntityManager.HasComponent<Temp>(e)&&(EntityManager.GetComponentData<Temp>(e).m_Flags&TempFlags.Delete)==0;
}
}
