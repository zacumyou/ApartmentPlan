using System;
using System.Linq;
namespace ApartmentPlan {
public partial class PlanSystem {
 void RemoveReplacementPaving(Parcel old){
  if(old.ReplacementBounds==null)return;var b=old.ReplacementBounds;
  // Only strips inside the original, exclusively occupied building slot.
  var remove=Draft.Parcels.Where(p=>p.Kind==8&&p.X>=b.X-.001&&p.Y>=b.Y-.001&&p.X+p.W<=b.X+b.W+.001&&p.Y+p.D<=b.Y+b.D+.001).ToList();
  foreach(var p in remove){int index=Draft.Parcels.IndexOf(p);if(index<ReplacementIndex)ReplacementIndex--;Draft.Parcels.Remove(p);}
 }
 void RotateBuildings(string value,bool all){
  if(!Open||NativeCommitted||NativeBusy||CompoundApplying||LayoutPending||LayoutOutdated||Draft==null||Mode!="replace"&&(!all||Mode!="preview"))return;
  if(!all){
   var parts=value.Split('|');
   if(parts.Length!=2||!int.TryParse(parts[0],out var index)||index!=ReplacementIndex||index<0||index>=Draft.Parcels.Count)return;
   value=parts[1];
  }
  if(!int.TryParse(value,out int degrees)||degrees<0||degrees>360)return;
  if(RotationLayout.ApplyIndexed(Draft,AssetsById,Zones,degrees,all?-1:ReplacementIndex)<0)return;
  ClearForcedBuilding();
  NativeAuditAvailable=false;
  RenderDraft();Status="AP.Rotated";
 }
}
}
