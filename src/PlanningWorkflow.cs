using System;
using System.Collections.Generic;
using System.Linq;
namespace ApartmentPlan {
public partial class PlanSystem {
 internal BrushSelection Brush;
 sealed class TabDraft {
  internal PlanEditData Plan;
  internal BrushSelection Brush;
  internal string Stage,SettingsKey;
  internal List<Point> ZonePoints,BoundaryRedo;
  internal List<Action> EntranceRedo;
  internal int ZoneKind;
  internal bool ParkingInOpenSpace,WaitForCalculation,VillaBoundaryDirty;
 }
 readonly Dictionary<int,TabDraft> modeDrafts=new Dictionary<int,TabDraft>();
 bool waitForSiteCalculation,villaBoundaryDirty;
 void SiteChanged(){
  waitForSiteCalculation=true;Rebuild();
 }
 internal Point? RejectedGate;
 internal bool CanReviewLayout=>Entrances.Count>0&&Selected.Count>0&&Draft!=null&&!LayoutPending&&!LayoutOutdated;
 void ResetPlanningInputs(){
  waitForSiteCalculation=false;villaBoundaryDirty=false;Brush=null;RejectedGate=null;CancelLayout();ClearInputHistory();ResetDeletionDialog();LayoutOutdated=false;LandscapeOpen=false;
  compoundFullDraft=null;EditingPlan=-1;NativeCommitted=false;
  Boundary.Clear();VillaConnections.Clear();Ramps.Clear();ClearRoadEdit();Entrances.Clear();Zones.Clear();ZonePoints.Clear();
  Elevation=0;ClearForcedBuilding();ReplacementIndex=-1;Draft=null;Entrance=null;Preview.Clear();treePlan=null;treeKey=null;PlannedTrees.Clear();
  EntranceLength=Mod.Options.EntranceLength;Mode="boundary";
 }
 void ForgetCachedPlan(int id){
  foreach(var tab in modeDrafts.Where(entry=>entry.Value.Plan.EditingNumber==id).Select(entry=>entry.Key).ToArray())modeDrafts.Remove(tab);
 }
 void ForgetCompoundSelection(int id){
  ForgetCachedPlan(id);
  if(EditingPlan==id)ResetPlanningInputs();
  if(SelectedPlan==id)SelectedPlan=-1;
  if(HoverPlan==id)HoverPlan=-1;
 }
 void EditBoundaryStage(){
  if(Boundary.Count<3)return;
  CancelCompoundReplacement();if(LayoutPending||layoutDebounce.Pending)SiteChanged();NativeAuditAvailable=false;Mode="edit";Status="AP.EditBoundary";Activate();
 }
 void SwitchPlanMode(int mode){
   // Switching tabs preserves each unfinished draft, including connection exclusions.
   modeDrafts[Mod.Options.PlanMode]=new TabDraft{VillaBoundaryDirty=villaBoundaryDirty,WaitForCalculation=waitForSiteCalculation,Brush=Brush,Stage=Mode,SettingsKey=Draft!=null&&!LayoutOutdated&&!LayoutPending&&!layoutDebounce.Pending?DraftSettingsKey():null,ZoneKind=ZoneKind,ZonePoints=ZonePoints.ToList(),BoundaryRedo=boundaryRedo.ToList(),EntranceRedo=entranceRedo.ToList(),ParkingInOpenSpace=Mod.Options.ParkingInOpenSpace,Plan=new PlanEditData{Elevation=Elevation,Boundary=Boundary.ToList(),Entrances=Entrances.ToList(),Zones=Zones.ToList(),Ramps=Ramps.ToList(),Roads=Roads.ToList(),Draft=Draft,Selected=Selected.ToArray(),VillaConnections=VillaConnections.ToList(),NativeCommitted=NativeCommitted,EditingNumber=EditingPlan}};
   var origin=modeDrafts[Mod.Options.PlanMode];
   var source=origin.Plan;
   bool apartments=(Mod.Options.PlanMode==0&&mode==2)||(Mod.Options.PlanMode==2&&mode==0);
   bool shareDrawing=apartments&&!NativeCommitted&&EditingPlan<0&&(source.Boundary.Count>0||Brush?.Count>0);
   modeDrafts.TryGetValue(mode,out var tab);
   bool newerSite=shareDrawing&&tab!=null&&tab.Plan.EditingNumber<0&&!tab.Plan.NativeCommitted&&
    (!source.Boundary.SequenceEqual(tab.Plan.Boundary)||!source.Entrances.SequenceEqual(tab.Plan.Entrances)||
     !source.Zones.Where(z=>z.Kind==5).SequenceEqual(tab.Plan.Zones.Where(z=>z.Kind==5))||origin.Brush!=tab.Brush);

   bool carrySite=source.Draft!=null&&!NativeCommitted&&Layout.Valid(source.Boundary);
   Trace.Event("plan.mode.changed","from="+Mod.Options.PlanMode+" to="+mode,Trace.LocalTower);
   Mod.Options.PlanMode=mode;ResetPlanningInputs();Mod.Options.ParkingInOpenSpace=false;Status="AP.Draw";SelectedPlan=-1;Activate();Selected.Clear();
   bool reuse=false;
   if(tab!=null&&!newerSite&&(!carrySite||tab.Brush?.Count>0||tab.Plan.Boundary.Count>0)){
    modeDrafts.Remove(mode);
    var d=tab.Plan;
    villaBoundaryDirty=tab.VillaBoundaryDirty;waitForSiteCalculation=tab.WaitForCalculation;Mode=tab.Stage;Brush=tab.Brush;Elevation=d.Elevation;ZoneKind=tab.ZoneKind;ZonePoints.AddRange(tab.ZonePoints);
    boundaryRedo.AddRange(tab.BoundaryRedo);entranceRedo.AddRange(tab.EntranceRedo);
    Mod.Options.ParkingInOpenSpace=tab.ParkingInOpenSpace;
    Boundary.AddRange(d.Boundary);Entrances.AddRange(d.Entrances);Zones.AddRange(d.Zones);Ramps.AddRange(d.Ramps);Roads.AddRange(d.Roads);VillaConnections.AddRange(d.VillaConnections);foreach(var id in d.Selected)Selected.Add(id);Draft=d.Draft;NativeCommitted=d.NativeCommitted;EditingPlan=d.EditingNumber;
    Entrance=Entrances.Count>0?(Point?)Entrances[0]:null;Status=Mode=="entrance"?"AP.PickEntrance":Mode=="edit"?"AP.EditBoundary":Mode=="zone"?"AP.DrawZone":Mode=="road"?RoadHint:Mode=="replace"?"AP.PickBuilding":"AP.Draw";if(!Entrance.HasValue)Draft=null;
    if(Draft!=null){
     reuse=tab.SettingsKey!=null&&tab.SettingsKey==DraftSettingsKey();
     if(reuse&&(Mode=="preview"||Mode=="entrance"))Status=PlanDiagnostics.Status(Draft,Selected.Count>0,Villa);
     RenderDraft();
    }
   }else{
    modeDrafts.Remove(mode);
    LoadDefaultModeAssets();
    if(carrySite||shareDrawing){
     Elevation=source.Elevation;
     Boundary.AddRange(source.Boundary);Zones.AddRange(source.Zones.Where(z=>z.Kind==5));
     Mode=shareDrawing&&origin.Brush!=null?"brush":shareDrawing&&(origin.Stage=="fill"||origin.Stage=="boundary"||origin.Stage=="edit")?origin.Stage:"entrance";
     if(shareDrawing){Brush=origin.Brush;boundaryRedo.AddRange(origin.BoundaryRedo);waitForSiteCalculation=true;}
     Status=Mode=="entrance"?"AP.PickEntrance":Mode=="edit"?"AP.EditBoundary":Mode=="brush"?"AP.Brush":"AP.Draw";
     if(Villa)DetectVillaConnections();
     else{
      Entrances.AddRange(source.Entrances);
      Entrance=Entrances.Count>0?(Point?)Entrances[0]:null;
     }
    }
   }
   if(!reuse&&Entrance.HasValue&&Layout.Valid(Boundary)&&!NativeCommitted)Rebuild();Mod.Options.ApplyAndSave();Revision++;
 }
 void EnterEntranceStage(){
    if(!Layout.Valid(Boundary)){Status="AP.InvalidBoundary";return;}
    bool confirmBoundary=Mode=="boundary"||Mode=="fill"||Mode=="edit"&&(VillaConnections.Count==0||villaBoundaryDirty);
    Mode="entrance";Status="AP.PickEntrance";
    if(confirmBoundary){
     if(Villa)DetectVillaConnections();
     if(Draft==null||waitForSiteCalculation)SiteChanged();
    }
    Activate();
 }
 void ReviewLayout(){if(Mode=="entrance"&&CanReviewLayout)Mode="preview";}
 void Rebuild(Action rejected=null){
  if(Entrances.Count==0||!Layout.Valid(Boundary)){
   CancelLayout();Draft=null;Preview.Clear();LayoutOutdated=false;
   Status=Mode=="entrance"?"AP.PickEntrance":"AP.Draw";Revision++;return;
  }
  if(waitForSiteCalculation||!Mod.Options.AutoCalculate){
   // Deferred edits stay in the input model. A later failure must not roll back
   // just one edit while silently accepting the others against an older plan.
   CancelLayout();LayoutOutdated=true;Status="AP.CalculationNeeded";Revision++;return;
  }
  // Transactional edits retain their immediate rollback callback. Ordinary
  // changes are sampled only after the user stops editing for one second.
  if(rejected!=null){CalculateLayout(rejected);return;}
  CancelLayout();LayoutOutdated=true;ScheduleLayout();Status="AP.LayoutWaiting";Revision++;
 }
 void ChangeAutoCalculation(){
  Mod.Options.AutoCalculate=!Mod.Options.AutoCalculate;Mod.Options.ApplyAndSave();
  if(!Mod.Options.AutoCalculate){
   if(LayoutPending||layoutDebounce.Pending){CancelLayout();LayoutOutdated=true;Status="AP.CalculationNeeded";}
  }else if(!waitForSiteCalculation&&!NativeCommitted&&Layout.Valid(Boundary)&&Entrances.Count>0)CalculateLayout();
  Revision++;
 }
}
}
