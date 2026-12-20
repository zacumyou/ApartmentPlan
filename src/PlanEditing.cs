using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using Colossal.Serialization.Entities;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using Unity.Entities;
namespace ApartmentPlan {
public partial class PlanSystem {
 internal int SelectedPlan=-1,EditingPlan=-1,HoverPlan=-1;

 internal StoredPlan SelectedStored=>Saved.Find(p=>p.Info.Number==SelectedPlan);
 // One contract for capture and restore. Mode-specific choices belong to
 // the draft, while UI, input, version and diagnostic preferences belong to the player.
 static readonly PropertyInfo[] PlanProperties=typeof(Settings)
  .GetProperties(BindingFlags.Public|BindingFlags.Instance|BindingFlags.DeclaredOnly)
  .Where(p=>p.CanRead&&p.CanWrite&&PlanEditCodec.PlanSetting(p.Name,p.PropertyType)).ToArray();
 Dictionary<string,object> PlanSettings()=>PlanProperties.ToDictionary(p=>p.Name,p=>p.GetValue(Mod.Options));
 string DraftSettingsKey()=>JsonConvert.SerializeObject(PlanSettings());
 PlanEditData CurrentEdit(){
  var settings=PlanSettings();
  return new PlanEditData{VillaConnections=VillaConnections,Boundary=Boundary,Entrances=Entrances,Zones=Zones,Ramps=Ramps,Roads=Roads,Draft=Draft,Selected=Selected.ToArray(),Elevation=Elevation,NativeCommitted=NativeCommitted,Settings=settings};
 }
 byte[] CaptureEdit()=>PlanEditCodec.Encode(CurrentEdit());
 PlanEditData ReadEdit(Entity e){
  if(!EntityManager.HasBuffer<PlanEditByte>(e))return null;
  var b=EntityManager.GetBuffer<PlanEditByte>(e,true);
  try{
   PlanEditData d;
   if(b.Length>0&&PlanArchive.IsArchive(b[0].Value))d=PlanArchive.Read(i=>b[i].Value,b.Length);
   else{
    if(b.Length>PlanArchive.Limit)return null;
    var bytes=new byte[b.Length];
    for(int i=0;i<b.Length;i++){int value=b[i].Value;if(value<0||value>255)return null;bytes[i]=(byte)value;}
    d=PlanEditCodec.Decode(bytes);
   }
   return PlanEditData.Readable(d)?d:null;
  }catch(Exception ex){Trace.Failure("restore.edit",ex);return null;}
 }
 void WriteArchive(Entity e,int[] words){
  if(!EntityManager.HasBuffer<PlanEditByte>(e))EntityManager.AddBuffer<PlanEditByte>(e);
  var b=EntityManager.GetBuffer<PlanEditByte>(e);
  b.ResizeUninitialized(words.Length);
  for(int i=0;i<words.Length;i++)b[i]=new PlanEditByte{Value=words[i]};
 }
 void RestoreEdit(StoredPlan stored){
  var e=stored.Entity;
  if(!EntityManager.HasBuffer<PlanEditByte>(e))return;
  var b=EntityManager.GetBuffer<PlanEditByte>(e,true);
  if(b.Length>0&&PlanArchive.IsArchive(b[0].Value)){
   try{stored.Summary=PlanArchive.Header(i=>b[i].Value,b.Length);stored.LoadEdit=()=>ReadEdit(e);}
   catch(Exception ex){Trace.Failure("restore.header",ex);}
   return;
  }
  // Legacy cities pay the JSON conversion once. Persist the new format on the next city save.
  var edit=ReadEdit(e);if(edit==null)return;
  var bytes=new byte[b.Length];for(int i=0;i<b.Length;i++)bytes[i]=(byte)b[i].Value;
  var words=PlanArchive.Encode(edit,bytes);
  WriteArchive(e,words);stored.Summary=PlanEditSummary.From(edit);stored.LoadEdit=()=>ReadEdit(e);
 }
 internal void InspectPlan(int id,bool fromLibrary=false){if(!Saved.Any(p=>p.Info.Number==id&&(!p.Released||fromLibrary&&!p.Hidden)))return;NativeAuditAvailable=false;SelectedPlan=id;if(Status=="AP.LimitSavedPlans")Status="AP.Ready";Open=false;Focused=false;Exit();SelectCompoundInfo();Revision++;}
 void EditStored(){
  
  var stored=SelectedStored;if(stored==null)return;Catalog();var original=ReadEdit(stored.Entity);
  // A missing legacy buffer permits boundary-only editing. A damaged payload must not be overwritten.
  if(original==null&&EntityManager.HasBuffer<PlanEditByte>(stored.Entity)&&EntityManager.GetBuffer<PlanEditByte>(stored.Entity,true).Length>0){Status="AP.LegacyUneditable";return;}
  var d=stored.Released?original:original?.Pending??original;
  var boundary=d?.Boundary??StoredBoundary(stored);if(!Layout.Valid(boundary)){Status="AP.LegacyUneditable";return;}
  CancelCompoundReplacement();RestoreCompoundDraft();CancelLayout();waitForSiteCalculation=false;villaBoundaryDirty=false;LayoutOutdated=false;Mod.Options.GenerateSurfaceParking=true;Mod.Options.ParkingInOpenSpace=false;
  Brush=null;Boundary.Clear();Boundary.AddRange(boundary);Entrances.Clear();VillaConnections.Clear();Zones.Clear();Ramps.Clear();ClearRoadEdit();ZonePoints.Clear();Preview.Clear();ReplacementIndex=-1;
  NativeAuditAvailable=false;EditingPlan=stored.Released?-1:stored.Info.Number;SelectedPlan=-1;NativeCommitted=false;
  Elevation=d?.Elevation??stored.Shapes[0].A.y;
  if(d!=null){
   VillaConnections.AddRange(d.VillaConnections??new List<VillaConnection>());Entrances.AddRange(d.Entrances);Zones.AddRange(d.Zones??new List<ManualZone>());Ramps.AddRange(d.Ramps??new List<Parcel>());Roads.AddRange(d.Roads??new List<ManualRoad>());
   Selected.Clear();foreach(var id in d.Selected??new string[0])if(AssetById(id)!=null)Selected.Add(id);
   Mod.Options.ParkingInOpenSpace=false;Mod.Options.PlanMode=0;Mod.Options.SlabAngle=0;Mod.Options.GrassSurfaces=false;Mod.Options.VillaTreeDensity=30;Mod.Options.TreePlacementMode=0;Mod.Options.BuildingPattern=0;Mod.Options.AllowMainTJunctions=true;
   // Old villa saves used the shared main-road preference; preserve their selection.
   Mod.Options.VillaRoadOverlap=0; // Do not inherit overlap permission from another site.
   Mod.Options.VillaBoundaryOverflow=0; // Absent in plans saved before 0.1.213.
   Mod.Options.VillaAisleNetwork="Alley"; // Older villas always used the built-in alley.
   Mod.Options.VillaMainNetwork=d.Settings!=null&&!d.Settings.ContainsKey("VillaMainNetwork")&&d.Settings.TryGetValue("MainNetwork",out var oldVillaMain)?Convert.ToString(oldVillaMain):"Small Road";
   if(d.Settings!=null)foreach(var property in PlanProperties){
    if(!d.Settings.TryGetValue(property.Name,out var value)||value==null)continue;
    try{
     var converted=Convert.ChangeType(value,property.PropertyType,System.Globalization.CultureInfo.InvariantCulture);
     if(converted is float f&&(float.IsNaN(f)||float.IsInfinity(f))||converted is double n&&(double.IsNaN(n)||double.IsInfinity(n)))continue;
     if(property.Name=="PlanMode"&&((int)converted<0||(int)converted>2))continue;
     property.SetValue(Mod.Options,converted);
    }catch(Exception ex) when(ex is FormatException||ex is InvalidCastException||ex is OverflowException){Trace.Event("restore.invalidSetting",property.Name);}
   }
   bool parkingReset=Mod.Options.ParkingInOpenSpace;Mod.Options.ParkingInOpenSpace=false;
   string savedAisle=AisleNetworkId;
   ApplyNetworkPreferences();Draft=d.Draft;RenderDraft();Mode=!stored.Released&&IsBuilt(stored)?"edit":"preview";
   LayoutOutdated=!NativeCommitted&&(parkingReset||savedAisle!=AisleNetworkId);
   Status=LayoutOutdated?(parkingReset?"AP.CalculationNeeded":"AP.NetworkRecalculate"):"AP.EditingSaved";
  }else{Draft=null;Mode="entrance";Status="AP.LegacyEdit";}
  Entrance=Entrances.Count>0?(Point?)Entrances[0]:null;EntranceLength=Mod.Options.EntranceLength;Open=true;Activate();Trace.Event("plan.edit.open","id="+EditingPlan+" mode="+Mode);Revision++;
 }
 internal bool IsBuilt(StoredPlan p)=>WasConstructed(p.Entity)||p.Summary?.NativeCommitted==true;
 bool WasConstructed(Entity e)=>EntityManager.HasComponent<PlanConstructionState>(e)&&EntityManager.GetComponentData<PlanConstructionState>(e).Applied!=0;
 void RecordConstruction(){
  var stored=Saved.Find(p=>p.Info.Number==EditingPlan);if(stored==null)return;
  var tool=World.GetExistingSystemManaged<ConstructionTool>();
  if((Draft.Villa?Mod.Options.VillaTileLots:Mod.Options.TileBuildingLots)&&tool!=null)foreach(var entity in tool.OwnedEntities)if(EntityManager.Exists(entity)&&EntityManager.HasComponent<Game.Buildings.Building>(entity)&&!(Draft.Tower&&EntityManager.HasComponent<Game.Prefabs.PrefabRef>(entity)&&Draft.Parcels.Where(r=>r.Kind==6).Any(r=>BuildingPrefabs.TryGetValue(r.AssetId,out var parking)&&parking==EntityManager.GetComponentData<Game.Prefabs.PrefabRef>(entity).m_Prefab))&&!EntityManager.HasComponent<PlanTileLot>(entity))EntityManager.AddComponent<PlanTileLot>(entity);
  if(GrassEnabled&&!EntityManager.HasComponent<PlanGrassWork>(stored.Entity))EntityManager.AddComponentData(stored.Entity,new PlanGrassWork{State=0});
  RestoreGrowableProtection();
  FinishCompoundAddition(stored);
  // Only the final construction callback arrives here, never the road checkpoint.
  Wave.Start(Draft,Elevation,true,UnityEngine.Time.realtimeSinceStartupAsDouble);
  ForgetCachedPlan(stored.Info.Number);ResetPlanningInputs();InspectPlan(stored.Info.Number);NativeAuditAvailable=true;
  Trace.Event("plan.construction.recorded","id="+stored.Info.Number);
  QueueStoredAudit(stored.Info.Number);
 }
 void BuildStored(){
  var stored=SelectedStored;if(stored==null||!stored.Released&&IsBuilt(stored))return;
  EditStored();if(EditingPlan!=(stored.Released?-1:stored.Info.Number)||!Open)return;if(Draft!=null)BeginConstruction();else Status="AP.LegacyBuild";
 }
 void BeginConstruction(){
  FrontageEvidence.Clear();FrontageMissing=0;
  if(RoadPoints.Count>0){Status="AP.RoadPending";return;}
  EnsurePlanningCatalog();
  if(!catalogReady||CatalogLoading){Status="AP.CatalogLoading";return;}
  var usedAssets=new HashSet<string>(Draft?.Parcels.Where(p=>p.Kind==0).Select(p=>p.AssetId)??Enumerable.Empty<string>());
  foreach(var a in Assets.Where(a=>usedAssets.Contains(a.Id)))EnsureAccessProfile(a);
  if(LayoutPending){Status="AP.Calculating";return;}if(LayoutOutdated)return;
  if(NativeCommitted){Status="AP.AlreadyBuilt";return;}
  if(CompoundEditing&&(Draft?.Villa==true||Draft?.Tower==true)){Status="AP.AdditionsSlabOnly";return;}
  if(!World.GetOrCreateSystemManaged<InvisibleRoadPrefabs>().Available){Status="AP.RoadPackMissing";return;}
  if(networkRevision!=World.GetOrCreateSystemManaged<InvisibleRoadPrefabs>().Revision){CatalogNetworks();Status="AP.CatalogLoading";return;}
  if(LayoutOutdated)return;
  if(Draft?.ReferenceStreetsOnly()!=true&&(Draft?.VillaExistingRoadsOnly!=true&&Network("main")==null||!ApartmentAisle(Network("aisle")))){Status="AP.NetworkUnavailable";return;}
  if(Draft?.Villa==true&&(Draft.RequiredAccessFailures>0)){Status="AP.Villa.NoConnection";return;}
  if(Draft==null||!Draft.Parcels.Exists(p=>p.Kind==0)){Status="AP.NeedBuildings";return;}
  if(Draft.Parcels.Any(p=>p.Kind==2&&p.ParkingSpaces>0)&&!ResolveParkingDecal(out _)){Status="AP.ParkingDecalMissing";return;}
  if(Draft.Parcels.Any(p=>p.Kind==2&&p.ParkingSpaces>0&&(Math.Abs((p.ParkingAlongX?p.W:p.D)/p.ParkingSpaces-ParkingPitch)>.01||(p.ParkingAlongX?p.D:p.W)+.01<DecalDepth))){Status="AP.ParkingDecalRecalculate";return;}
  frontageDetails.Clear();
  var rotatedWarnings=new List<Parcel>();
  int missingFronts=FrontageNetwork.Missing(Draft,Assets,Network("aisle")?.Width??0,Mod.Options.ParkingPavingMargin,frontageDetails,evidence:FrontageEvidence,rotatedWarnings:rotatedWarnings,catalog:AssetsById);
  Draft.RotationWarnings=rotatedWarnings.Count;
  FrontageMissing=missingFronts;
  foreach(var detail in frontageDetails)Trace.Event("construction.frontage.missing",detail);
  Trace.Event("construction.frontage.network","missing="+missingFronts+" network="+(Network("aisle")?.Id??"existing"));
  if(missingFronts>0){Status="AP.FrontageRecalculate";return;}
  if(!Draft.Villa&&Entrances.Count==0){Status="AP.PickEntrance";return;}
  if(Draft.RequiredAccessFailures>0){Status="AP.AccessIncomplete";return;}
  CatalogTrees();if(CompoundEditing){BeginCompoundReplacement();return;}
  Mode="preview";Status="AP.NativeChecking";World.GetOrCreateSystemManaged<Game.Tools.ToolSystem>().activeTool=World.GetOrCreateSystemManaged<ConstructionTool>();
 }
 internal static List<Point> StoredBoundary(StoredPlan p)=>p.Shapes.Where(s=>s.Kind==7&&Math.Abs(s.Width-.5f)<.001f).Select(s=>new Point(s.A.x,s.A.z)).ToList();
 internal object StoredSummary(StoredPlan p)=>p==null?null:new{listed=!p.Hidden,name=p.Summary?.Name,canDelete=CanDeleteTarget(p.Info.Number),deleteReason=DeletionReason(p.Info.Number),parked=p.Info.Number==occupancyPlan?ParkedCount:null,occupiedHomes=p.Info.Number==occupancyPlan?OccupiedHomes:null,parkingCapacity=p.Info.Number==occupancyPlan?LiveParkingCapacity:null,homeCapacity=p.Info.Number==occupancyPlan?LiveHomeCapacity:null,owned=p.Released?0:OwnedObjects(p).Count,id=p.Info.Number,area=p.Info.Area,far=p.Info.Far,homes=p.Info.Homes,built=!p.Released&&IsBuilt(p),buildings=p.Summary?.Buildings??p.Shapes.Count(s=>s.Kind==0),parking=p.Summary?.Parking,editable=p.BoundaryEditable,legacy=p.Summary==null};
}
}





