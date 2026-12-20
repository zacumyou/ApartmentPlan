using System;
namespace ApartmentPlan {
public partial class PlanSystem {
 void PickBuilding(Point world){
  if(!Ready||CatalogLoading||LayoutPending||Draft==null||Mode!="replace")return;
  ClearForcedBuilding();
  var local=Draft.Local(world);var mouse=UnityEngine.InputSystem.Mouse.current?.position.ReadValue()??UnityEngine.Vector2.zero;
  ReplacementScreenX=mouse.x/Math.Max(1,UnityEngine.Screen.width);ReplacementScreenY=1-mouse.y/Math.Max(1,UnityEngine.Screen.height);
  ReplacementIndex=Draft.Parcels.FindIndex(r=>r.Kind==0&&r.Hit(local));
  Status=ReplacementIndex>=0?"AP.BuildingEditor":"AP.PickBuilding";Revision++;
 }
}
}
