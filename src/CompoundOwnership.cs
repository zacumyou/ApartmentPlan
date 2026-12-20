using System;
using System.Collections.Generic;
using System.Linq;
using Colossal.Serialization.Entities;
using Game.Common;
using Game.Prefabs;
using Game.Tools;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
namespace ApartmentPlan {
// Entity references are remapped by the city serializer; never store raw indices.
public struct PlanOwnedEntity:IBufferElementData,ISerializable {
 public Entity Entity;
 public void Serialize<T>(T w) where T:IWriter{w.Write(Entity);}
 public void Deserialize<T>(T r) where T:IReader{r.Read(out Entity);}
}
public struct PlanBuiltRoad:IBufferElementData,ISerializable {
 public Entity Entity;
 public void Serialize<T>(T w) where T:IWriter{w.Write(Entity);}
 public void Deserialize<T>(T r) where T:IReader{r.Read(out Entity);}
}
public partial class PlanSystem {
 internal bool HasOwnedObjects(StoredPlan stored){
  if(stored==null||!EntityManager.Exists(stored.Entity)||!EntityManager.HasBuffer<PlanOwnedEntity>(stored.Entity))return false;
  foreach(var item in EntityManager.GetBuffer<PlanOwnedEntity>(stored.Entity,true))if(EntityManager.Exists(item.Entity)&&!EntityManager.HasComponent<Deleted>(item.Entity)&&!EntityManager.HasComponent<Temp>(item.Entity))return true;
  return false;
 }
 internal List<Entity> OwnedObjects(StoredPlan stored){
  var result=new List<Entity>();if(stored==null||!EntityManager.Exists(stored.Entity)||!EntityManager.HasBuffer<PlanOwnedEntity>(stored.Entity))return result;
  foreach(var item in EntityManager.GetBuffer<PlanOwnedEntity>(stored.Entity,true))if(EntityManager.Exists(item.Entity)&&!EntityManager.HasComponent<Deleted>(item.Entity)&&!EntityManager.HasComponent<Temp>(item.Entity))result.Add(item.Entity);
  return result.Distinct().ToList();
 }
 // Owned AP roads are always part of compound demolition, even when an old
 // verified-road buffer exists or a native merge changed their saved curve.
 // Ownership is still required: never sweep other compounds or nearby roads.
 void RecoverLegacyInvisibleRoads(StoredPlan stored,List<Entity> owned){
  var prefabs=World.GetOrCreateSystemManaged<PrefabSystem>();var recovered=new List<Entity>();
  var known=new HashSet<Entity>();
  if(EntityManager.HasBuffer<PlanBuiltRoad>(stored.Entity))foreach(var item in EntityManager.GetBuffer<PlanBuiltRoad>(stored.Entity,true))known.Add(item.Entity);
  foreach(var edge in owned){
   if(!EntityManager.HasComponent<Game.Net.Edge>(edge)||!EntityManager.HasComponent<PrefabRef>(edge))continue;
   bool invisible=prefabs.TryGetPrefab<PrefabBase>(EntityManager.GetComponentData<PrefabRef>(edge).m_Prefab,out var road)&&road.name.StartsWith("AP Invisible ",StringComparison.Ordinal);
   if(CompoundRoadPolicy.DeleteOwnedInvisible(true,invisible)&&known.Add(edge))recovered.Add(edge);
  }
  if(recovered.Count>0){
   if(!EntityManager.HasBuffer<PlanBuiltRoad>(stored.Entity))EntityManager.AddBuffer<PlanBuiltRoad>(stored.Entity);
   var verified=EntityManager.GetBuffer<PlanBuiltRoad>(stored.Entity);foreach(var edge in recovered)verified.Add(new PlanBuiltRoad{Entity=edge});
  }
  Trace.Event("plan.demolition.ownedInvisible","id="+stored.Info.Number+" added="+recovered.Count);
 }
 // Explicit confirmed cleanup only: recover isolated AP internal roads whose
 // complete curve follows this saved plan, never an arbitrary nearby road.
 internal List<Entity> RecoverIsolatedPlannedRoads(StoredPlan stored,bool record=true){
  var result=new List<Entity>();var plan=stored.Edit?.Draft;
  if(plan==null||plan.VillaExistingRoadsOnly||plan.Boundary.Count<3)return result;
  var curves=ConstructionCurves.Create(plan).Where(c=>c.Use!="pedestrian").Select(c=>c.Curve).ToArray();
  var other=OtherCompoundObjects(stored);
  var otherBoundaries=Saved.Where(p=>p.Entity!=stored.Entity).Select(p=>p.Summary?.Boundary??p.HitBoundary??StoredBoundary(p)).Where(b=>b.Count>=3).ToArray();
  var prefabs=World.GetOrCreateSystemManaged<PrefabSystem>();var candidates=new HashSet<Entity>();
  bool LiveRoad(Entity e)=>EntityManager.Exists(e)&&!EntityManager.HasComponent<Deleted>(e)&&!EntityManager.HasComponent<Temp>(e);
  using(var q=EntityManager.CreateEntityQuery(ComponentType.ReadOnly<Game.Net.Edge>(),ComponentType.ReadOnly<Game.Net.Curve>(),ComponentType.ReadOnly<PrefabRef>(),ComponentType.Exclude<Deleted>(),ComponentType.Exclude<Temp>()))
  using(var es=q.ToEntityArray(Allocator.Temp))foreach(var e in es){
   if(other.Contains(e)||EntityManager.HasComponent<Owner>(e))continue;
   if(!prefabs.TryGetPrefab<PrefabBase>(EntityManager.GetComponentData<PrefabRef>(e).m_Prefab,out var prefab)||!prefab.name.StartsWith("AP Invisible ",StringComparison.Ordinal))continue;
   var c=EntityManager.GetComponentData<Game.Net.Curve>(e).m_Bezier;
   var curve=new PlanBezier{A=new Point(c.a.x,c.a.z),B=new Point(c.b.x,c.b.z),C=new Point(c.c.x,c.c.z),D=new Point(c.d.x,c.d.z)};
   if(!CompoundRoadPolicy.Follows(curve,curves,.25))continue;
   var samples=VillaGeometry.Sample(curve,.5);
   if(samples.Any(p=>!Layout.Inside(p,plan.Boundary)||otherBoundaries.Any(b=>Layout.Inside(p,b))))continue;
   candidates.Add(e);
  }
  IEnumerable<Entity> Neighbours(Entity e){var edge=EntityManager.GetComponentData<Game.Net.Edge>(e);foreach(var n in new[]{edge.m_Start,edge.m_End}){
   if(!EntityManager.HasBuffer<Game.Net.ConnectedEdge>(n)){yield return Entity.Null;continue;}
   foreach(var link in EntityManager.GetBuffer<Game.Net.ConnectedEdge>(n,true))if(LiveRoad(link.m_Edge))yield return link.m_Edge;
  }}
  int matched=candidates.Count;
  // Removing a boundary candidate propagates through the entire connected component.
  var isolated=PlanDeletionPolicy.Isolated(candidates,Neighbours);
  foreach(var e in isolated){result.Add(e);var edge=EntityManager.GetComponentData<Game.Net.Edge>(e);foreach(var n in new[]{edge.m_Start,edge.m_End})if(!other.Contains(n)&&LiveRoad(n))result.Add(n);}
  result=result.Distinct().ToList();
  if(!record)return result;
  if(result.Count>0){
   if(!EntityManager.HasBuffer<PlanOwnedEntity>(stored.Entity))EntityManager.AddBuffer<PlanOwnedEntity>(stored.Entity);
   if(!EntityManager.HasBuffer<PlanBuiltRoad>(stored.Entity))EntityManager.AddBuffer<PlanBuiltRoad>(stored.Entity);
   var owned=new HashSet<Entity>(OwnedObjects(stored));var buffer=EntityManager.GetBuffer<PlanOwnedEntity>(stored.Entity);
   foreach(var e in result)if(owned.Add(e))buffer.Add(new PlanOwnedEntity{Entity=e});
   var verified=EntityManager.GetBuffer<PlanBuiltRoad>(stored.Entity);var known=new HashSet<Entity>();foreach(var e in verified)known.Add(e.Entity);
   foreach(var e in isolated)if(known.Add(e))verified.Add(new PlanBuiltRoad{Entity=e});
  }
  Trace.Event("plan.demolition.recovery","id="+stored.Info.Number+" matched="+matched+" isolatedRoads="+isolated.Count+" roots="+result.Count);
  return result;
 }
 HashSet<Entity> OtherCompoundObjects(StoredPlan stored)=>Saved.Where(p=>p.Entity!=stored.Entity).SelectMany(OwnedObjects).ToHashSet();
 internal List<Entity> DirectDemolitionTargets(StoredPlan stored,IEnumerable<Entity> requested){
  var verified=new HashSet<Entity>();
  if(EntityManager.HasBuffer<PlanBuiltRoad>(stored.Entity))foreach(var road in EntityManager.GetBuffer<PlanBuiltRoad>(stored.Entity,true))verified.Add(road.Entity);
  return PlanDeletionPolicy.CompoundTargets(requested,OwnedObjects(stored).ToHashSet(),OtherCompoundObjects(stored),verified,
   e=>EntityManager.HasComponent<Game.Net.Edge>(e),e=>EntityManager.HasComponent<Game.Net.Node>(e),ExclusiveNode);
 }
 bool ExclusiveNode(Entity node,HashSet<Entity> edges){
  if(!EntityManager.HasBuffer<Game.Net.ConnectedEdge>(node))return false;
  foreach(var c in EntityManager.GetBuffer<Game.Net.ConnectedEdge>(node,true)){
   var e=c.m_Edge;
   if(EntityManager.Exists(e)&&!EntityManager.HasComponent<Deleted>(e)&&!EntityManager.HasComponent<Temp>(e)&&!edges.Contains(e))return false;
  }
  return true;
 }
 void BeginDemolition(){
  if(demolitionCountdown>0)return;
  var stored=SelectedStored;if(stored==null||stored.Released)return;var owned=OwnedObjects(stored);if(stored==null||owned.Count==0){Status="AP.NoOwnership";return;}
  Trace.Event("plan.demolition.request","id="+stored.Info.Number+" replacement="+ReplacingCompound(stored.Info.Number));
  RecoverLegacyInvisibleRoads(stored,owned);
  var targets=DirectDemolitionTargets(stored,owned);
  if(ReplacingCompound(stored.Info.Number)&&owned.Except(targets).Any(e=>EntityManager.HasComponent<Game.Net.Edge>(e))){Status="AP.ReplacementProtectedRoad";return;}
  Trace.Event("plan.demolition.protectedRoads","retained="+(owned.Count-targets.Count));
  EnsurePlanningCatalog();
  Open=true;SelectedPlan=-1;Focused=false;NativeAuditAvailable=false;Status="AP.NativeChecking";
  var tool=World.GetOrCreateSystemManaged<ConstructionTool>();World.GetOrCreateSystemManaged<ToolSystem>().activeTool=tool;tool.PrepareDemolition(stored.Info.Number,targets);Revision++;
 }
 internal void StopDemolishedGrass(StoredPlan stored){
  if(EntityManager.HasComponent<PlanGrassWork>(stored.Entity))EntityManager.SetComponentData(stored.Entity,new PlanGrassWork{State=2});
 }
 void CompleteDemolition(string value){
  if(!int.TryParse(value,out int id))return;var stored=Saved.Find(p=>p.Info.Number==id);if(stored==null)return;
  if(EntityManager.HasBuffer<PlanOwnedEntity>(stored.Entity)){
   var remaining=DirectDemolitionTargets(stored,OwnedObjects(stored)).ToHashSet();
   var buffer=EntityManager.GetBuffer<PlanOwnedEntity>(stored.Entity);
   for(int i=buffer.Length-1;i>=0;i--)if(!remaining.Contains(buffer[i].Entity))buffer.RemoveAt(i);
  }
  if(OwnedObjects(stored).Count>0){Status="AP.DemolitionIncomplete";CancelCompoundReplacement();Revision++;return;}
  if(FinishCompoundReplacement(stored))return;
  bool reportHere=EditingPlan==id||EditingPlan<0&&Boundary.Count==0;
  EntityManager.DestroyEntity(stored.Entity);Saved.Remove(stored);ForgetCompoundSelection(id);
  var tools=World.GetOrCreateSystemManaged<ToolSystem>();
  if(tools.activeTool is ConstructionTool active&&active.DemolitionPlan==id){if(Open)Activate();else Exit();}
  if(reportHere)Status="AP.DemolitionApplied";Revision++;
  Trace.Event("plan.demolition.complete","id="+id);
 }
}
public partial class ConstructionTool {
 internal bool Demolishing;int demolitionPlan=-1;
 internal int DemolitionPlan=>demolitionPlan;
 int requestedDemolition=-1;List<Entity> requestedDemolitionTargets;
 internal readonly List<Entity> OwnedEntities=new List<Entity>();
 readonly HashSet<Entity> demolitionTargets=new HashSet<Entity>();
 // ToolSystem changes the active tool before ECS calls OnStartRunning. Keep
 // the request separate from per-run state so initialization cannot erase it.
 internal void PrepareDemolition(int id,IEnumerable<Entity> targets){requestedDemolition=id;requestedDemolitionTargets=targets.ToList();}
 void StartDemolitionRequest(){
  Demolishing=requestedDemolition>=0;demolitionPlan=requestedDemolition;demolitionTargets.Clear();
  if(Demolishing&&requestedDemolitionTargets!=null)foreach(var e in requestedDemolitionTargets)demolitionTargets.Add(e);
  requestedDemolition=-1;requestedDemolitionTargets=null;
 }
 SpatialLookup<PlanBezier> preexistingRoadIndex=new SpatialLookup<PlanBezier>(64);
 static void RoadBounds(PlanBezier c,out double x0,out double y0,out double x1,out double y1){
  x0=Math.Min(Math.Min(c.A.X,c.B.X),Math.Min(c.C.X,c.D.X))-.5;y0=Math.Min(Math.Min(c.A.Y,c.B.Y),Math.Min(c.C.Y,c.D.Y))-.5;
  x1=Math.Max(Math.Max(c.A.X,c.B.X),Math.Max(c.C.X,c.D.X))+.5;y1=Math.Max(Math.Max(c.A.Y,c.B.Y),Math.Max(c.C.Y,c.D.Y))+.5;
 }
 void IndexExistingRoad(PlanBezier c){RoadBounds(c,out var x0,out var y0,out var x1,out var y1);preexistingRoadIndex.Add(c,x0,y0,x1,y1);}
 IEnumerable<PlanBezier> ExistingRoadsNear(PlanBezier c){RoadBounds(c,out var x0,out var y0,out var x1,out var y1);return preexistingRoadIndex.Within(x0,y0,x1,y1);}

 static PlanBezier RoadCurve(Colossal.Mathematics.Bezier4x3 c)=>new PlanBezier{A=new Point(c.a.x,c.a.z),B=new Point(c.b.x,c.b.z),C=new Point(c.c.x,c.c.z),D=new Point(c.d.x,c.d.z)};
 internal void SaveVerifiedRoads(Entity plan){
  if(!EntityManager.HasBuffer<PlanBuiltRoad>(plan))EntityManager.AddBuffer<PlanBuiltRoad>(plan);
  var buffer=EntityManager.GetBuffer<PlanBuiltRoad>(plan);if(Plans?.CompoundApplying!=true)buffer.Clear();
  foreach(var e in OwnedEntities.Distinct())if(EntityManager.Exists(e)&&EntityManager.HasComponent<Game.Net.Edge>(e))buffer.Add(new PlanBuiltRoad{Entity=e});
 }
 void CaptureOwnership(){
  OwnedEntities.Clear();OwnedEntities.AddRange(stagedRoads.Where(Live));OwnedEntities.AddRange(appliedTrees);OwnedEntities.AddRange(appliedBuildings);OwnedEntities.AddRange(appliedBays);OwnedEntities.AddRange(appliedPavement);
  int unverified=CollectNewRoads(OwnedEntities);
  Trace.Event("plan.ownership.capture","roots="+OwnedEntities.Count);
  if(unverified>0)Trace.Event("construction.ownership.unverified","newRoads="+unverified+"; excluded from deletion ownership",true);
 }
 int CollectNewRoads(List<Entity> result){
  int unverified=0;var planned=submittedCourses.GroupBy(c=>c.Prefab).ToDictionary(g=>g.Key,g=>g.Select(c=>RoadCurve(c.Curve)).ToArray());
  using(var entities=temps.ToEntityArray(Allocator.Temp))foreach(var e in entities){
   if(Plans?.Draft?.ReferenceStreetsOnly()==true)continue;
   var t=EntityManager.GetComponentData<Temp>(e);
   // Existing roads (including their split/replacement previews) are never owned.
   if(!CompoundRoadPolicy.CaptureCandidate(t.m_Original!=Entity.Null,(t.m_Flags&TempFlags.Delete)!=0,(t.m_Flags&TempFlags.Replace)!=0,EntityManager.HasComponent<Owner>(e),EntityManager.HasComponent<Game.Net.Node>(e),(t.m_Flags&TempFlags.Combine)!=0))continue;
   if(EntityManager.HasComponent<Game.Net.Edge>(e)){
    if(!EntityManager.HasComponent<Game.Net.Curve>(e)||!EntityManager.HasComponent<PrefabRef>(e)||!planned.TryGetValue(EntityManager.GetComponentData<PrefabRef>(e).m_Prefab,out var courses)||!CompoundRoadPolicy.NewlyPlanned(RoadCurve(EntityManager.GetComponentData<Game.Net.Curve>(e).m_Bezier),courses,ExistingRoadsNear(RoadCurve(EntityManager.GetComponentData<Game.Net.Curve>(e).m_Bezier)))){unverified++;continue;}
    result.Add(e);
   }else if(EntityManager.HasComponent<Game.Net.Node>(e))result.Add(e);
  }
  return unverified;
 }
 bool OwnedNode(Entity node){
  if(!EntityManager.HasBuffer<Game.Net.ConnectedEdge>(node))return false;
  foreach(var e in EntityManager.GetBuffer<Game.Net.ConnectedEdge>(node,true))if(Live(e.m_Edge)&&!demolitionTargets.Contains(e.m_Edge))return false;
  return true;
 }
 bool AllowedDeletion(Entity entity){
  var seen=new HashSet<Entity>();while(entity!=Entity.Null&&EntityManager.Exists(entity)&&seen.Add(entity)){
   if(demolitionTargets.Contains(entity))return !EntityManager.HasComponent<Game.Net.Node>(entity)||OwnedNode(entity);
   if(EntityManager.HasComponent<Game.Net.Node>(entity))return OwnedNode(entity);
   if(!EntityManager.HasComponent<Owner>(entity))return false;entity=EntityManager.GetComponentData<Owner>(entity).m_Owner;
  }return false;
 }
 IEnumerable<int> SubmitDemolition(){
  foreach(var target in demolitionTargets){
   if(!Live(target))continue;if(EntityManager.HasComponent<Game.Net.Node>(target)&&!OwnedNode(target))continue;
   var definition=EntityManager.CreateEntity(typeof(CreationDefinition));definitions.Add(definition);
   EntityManager.SetComponentData(definition,new CreationDefinition{m_Original=target,m_Flags=CreationFlags.Delete});
   if(EntityManager.HasComponent<Game.Net.Edge>(target)){
    var edge=EntityManager.GetComponentData<Game.Net.Edge>(target);var c=EntityManager.GetComponentData<Game.Net.Curve>(target);
    EntityManager.AddComponentData(definition,new NetCourse{m_Curve=c.m_Bezier,m_Length=c.m_Length,m_FixedIndex=-1,m_StartPosition=new CoursePos{m_Entity=edge.m_Start,m_Position=c.m_Bezier.a,m_Rotation=Game.Net.NetUtils.GetNodeRotation(c.m_Bezier.b-c.m_Bezier.a),m_CourseDelta=0},m_EndPosition=new CoursePos{m_Entity=edge.m_End,m_Position=c.m_Bezier.d,m_Rotation=Game.Net.NetUtils.GetNodeRotation(c.m_Bezier.d-c.m_Bezier.c),m_CourseDelta=1}});
   }else if(EntityManager.HasComponent<Game.Net.Node>(target)){
    var node=EntityManager.GetComponentData<Game.Net.Node>(target);var position=new CoursePos{m_Entity=target,m_Position=node.m_Position,m_Rotation=node.m_Rotation};var end=position;end.m_CourseDelta=1;
    EntityManager.AddComponentData(definition,new NetCourse{m_Curve=new Colossal.Mathematics.Bezier4x3(node.m_Position,node.m_Position,node.m_Position,node.m_Position),m_Length=0,m_FixedIndex=-1,m_StartPosition=position,m_EndPosition=end});
   }else if(EntityManager.HasComponent<Game.Areas.Area>(target)&&EntityManager.HasBuffer<Game.Areas.Node>(target)){
    // Area deletion uses the original node buffer, as native AreaToolSystem.
    var nodes=EntityManager.GetBuffer<Game.Areas.Node>(target,true).ToNativeArray(Allocator.Temp);
    try{EntityManager.AddBuffer<Game.Areas.Node>(definition).CopyFrom(nodes);}finally{nodes.Dispose();}
   }else if(EntityManager.HasComponent<Game.Objects.Transform>(target)){
    var t=EntityManager.GetComponentData<Game.Objects.Transform>(target);
    EntityManager.AddComponentData(definition,new ObjectDefinition{m_Position=t.m_Position,m_Rotation=t.m_Rotation,m_Probability=100,m_ParentMesh=-1,m_PrefabSubIndex=-1,m_Scale=1});
   }else throw new InvalidOperationException("Unsupported compound member "+target);
   yield return 0;
  }
  using(var publish=new NativeArray<Entity>(definitions.ToArray(),Allocator.Temp))EntityManager.AddComponent<Updated>(publish);
  yield return 1;
  Trace.Event("plan.demolition.preview","id="+demolitionPlan+" definitions="+definitions.Count);
 }
 bool ValidateDemolition(out string detail){
  // Ordinary demolition discards the highlighted native preview. Only replacement
  // can apply its Temp deletions, so only that route validates collateral changes.
  if(!Plans.ReplacingCompound(demolitionPlan)){
   var stored=Plans.Saved.Find(p=>p.Info.Number==demolitionPlan);
   var count=stored==null?0:Plans.DirectDemolitionTargets(stored,demolitionTargets).Count;
   if(count==0&&stored!=null)count=Plans.RecoverIsolatedPlannedRoads(stored,record:false).Count;
   Metrics.Clear();Metrics["DeleteObjects"]=count;Notice="";detail="directTargets="+count;
   return count>0;
  }
  ClearEvidence();int deleted=0,foreign=0,errors=0;var foreignKinds=new int[7];var covered=new HashSet<Entity>();temps.CompleteDependency();
  using(var entities=temps.ToEntityArray(Allocator.Temp))foreach(var e in entities){
   var t=EntityManager.GetComponentData<Temp>(e);if(EntityManager.HasComponent<Error>(e)){errors++;TraceErrors(e);}
   if((t.m_Flags&TempFlags.Delete)==0||t.m_Original==Entity.Null)continue;deleted++;covered.Add(t.m_Original);if(!AllowedDeletion(t.m_Original)){foreign++;foreignKinds[EvidenceKind(t.m_Original)]++;Evidence(t.m_Original,61,(int)t.m_Flags);}
  }
  int missing=demolitionTargets.Count(e=>Live(e)&&!EntityManager.HasComponent<Game.Net.Node>(e)&&!covered.Contains(e));
  m_ErrorQuery.CompleteDependency();Metrics.Clear();Metrics["DeleteObjects"]=deleted;Metrics["ForeignObjects"]=foreign;Metrics["MissingObjects"]=missing;Metrics["Errors"]=errors;
  Notice=foreign>0?"AP.DemolitionForeign":"";detail="delete="+deleted+" foreign="+foreign+" missing="+missing+" errors="+errors;
  if(foreign>0)detail+=" foreignKinds[edge,node,building,tree,area,other,missing]="+string.Join(",",new[]{foreignKinds[1],foreignKinds[2],foreignKinds[3],foreignKinds[4],foreignKinds[5],foreignKinds[6],foreignKinds[0]});
  return deleted>0&&foreign==0&&missing==0&&errors==0&&m_ErrorQuery.IsEmptyIgnoreFilter;
 }
 // Explicit recovery path: discard native preview (including foreign deletions),
 // then mark only surviving recorded compound roots for native deletion cleanup.
 int forceDemolitionStage;
 internal bool CanForceDemolition=>!Valid&&CanDeleteDirectly&&Plans.Status!="AP.NoDemolitionTargets";
 bool CanDeleteDirectly=>Demolishing&&submitted&&!committed&&!applyRequested&&forceDemolitionStage==0&&frame>=8;
 internal void RequestForceDemolition(){if(CanDeleteDirectly)forceDemolitionStage=1;}

 void AdvanceForceDemolition(){
  if(forceDemolitionStage==1){ClearDefinitions();applyMode=ApplyMode.Clear;forceDemolitionStage=2;return;}
  var stored=Plans.Saved.Find(p=>p.Info.Number==demolitionPlan);
  if(stored==null){forceDemolitionStage=0;return;}
  var recovered=Plans.RecoverIsolatedPlannedRoads(stored);foreach(var road in recovered)demolitionTargets.Add(road);
  var targets=Plans.DirectDemolitionTargets(stored,demolitionTargets);
  if(targets.Count==0){forceDemolitionStage=0;Valid=false;Status("AP.NoDemolitionTargets");return;}
  Plans.StopDemolishedGrass(stored);
  var refresh=new HashSet<Entity>();
  foreach(var e in targets)if(EntityManager.HasComponent<Game.Net.Edge>(e)){var edge=EntityManager.GetComponentData<Game.Net.Edge>(e);refresh.Add(edge.m_Start);refresh.Add(edge.m_End);}
  foreach(var node in refresh.ToList())if(EntityManager.Exists(node)&&EntityManager.HasBuffer<Game.Net.ConnectedEdge>(node))foreach(var edge in EntityManager.GetBuffer<Game.Net.ConnectedEdge>(node,true))refresh.Add(edge.m_Edge);
  foreach(var e in targets)EntityManager.AddComponent<Deleted>(e);
  foreach(var e in refresh)if(Live(e))EntityManager.AddComponent<Updated>(e);
  Trace.Event("plan.demolition.force","id="+demolitionPlan+" roots="+targets.Count+" preserved="+(demolitionTargets.Count-targets.Count));
  forceDemolitionStage=0;committed=true;frame=0;Valid=false;Plans.NativeAuditAvailable=false;
  Plans.Request("nativeScheduleDemolition",demolitionPlan.ToString());Status("AP.DemolitionApplied");Plans.Sound(PlanSound.Demolish);
 }
 void AuditDemolition(){
  var remaining=demolitionTargets.Where(Live).ToList();Trace.Event("plan.demolition.audit","id="+demolitionPlan+" remaining="+remaining.Count);
  // Retained junction nodes shared with outside roads are no longer owned.
  var stored=Plans.Saved.Find(p=>p.Info.Number==demolitionPlan);if(stored!=null&&EntityManager.HasBuffer<PlanOwnedEntity>(stored.Entity)){
   var b=EntityManager.GetBuffer<PlanOwnedEntity>(stored.Entity);for(int i=b.Length-1;i>=0;i--)if(!Live(b[i].Entity)||EntityManager.HasComponent<Game.Net.Node>(b[i].Entity)&&!OwnedNode(b[i].Entity))b.RemoveAt(i);
  }

 }
}
}



