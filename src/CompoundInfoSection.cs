using Game.Tools;
using Game.SceneFlow;
using Game.UI;
using Unity.Entities;
namespace ApartmentPlan {
public partial class PlanSystem {
 // Compound selection is metadata-only: never select a representative building.
 void SelectCompoundInfo(){World.GetOrCreateSystemManaged<ToolSystem>().selected=Entity.Null;}
 void CloseCompoundInfo(){SelectedPlan=-1;Focused=false;}
 StoredPlan releaseTarget;
 bool CanRelease(StoredPlan target)=>Ready&&!Open&&!DeletionBusy&&!CompoundApplying&&replacementPlan<0&&target!=null&&
  ReferenceEquals(target,SelectedStored)&&!target.Released&&EntityManager.Exists(target.Entity)&&IsBuilt(target);
 void ConfirmReleaseCompound(string value){
  var target=SelectedStored;
  if(deletionDialogOpen||!CanRelease(target)||!int.TryParse(value,out int id)||id!=target.Info.Number)return;
  int generation=++deletionDialogGeneration;
  deletionDialogOpen=true;releaseTarget=target;
  try{
   GameManager.instance.userInterface.appBindings.ShowConfirmationDialog(new ConfirmationDialog("AP.ReleaseCompound","AP.ReleaseCompoundMessage","Common.DIALOG_ACTION[Yes]","Common.DIALOG_ACTION[No]"),answer=>{
    if(generation!=deletionDialogGeneration)return;
    if(answer==0)Request("releaseCompoundAnswer",generation.ToString());else ResetDeletionDialog();
   });
  }catch{ResetDeletionDialog();throw;}
 }
 void FinishReleaseCompound(string value){
  if(!int.TryParse(value,out int generation)||generation!=deletionDialogGeneration)return;
  var target=releaseTarget;ResetDeletionDialog();
  if(!CanRelease(target))return;
  // Only the metadata receives this tag. Keep the remapped ownership buffer for
  // growable protection and to keep other compounds from claiming these roads.
  EntityManager.AddComponent<PlanManagementReleased>(target.Entity);
  target.Released=true;
  ForgetCompoundSelection(target.Info.Number);CloseCompoundInfo();ClearOccupancy();
  if(migrationPlan==target.Info.Number)ClearRoadMigration();
  storedAudits.Remove(target.Info.Number);NativeAuditAvailable=false;
  RebuildPickIndex();Revision++;
 }
 void TickCompoundInfo(){
  if(SelectedPlan<0)return;
  var tools=World.GetExistingSystemManaged<ToolSystem>();
  if(Open||SelectedStored==null||tools!=null&&tools.selected!=Entity.Null){CloseCompoundInfo();Revision++;}
 }
}
}
