using System;
namespace ApartmentPlan {
// Pure transition policy shared by the construction tool and offline tests.
internal static class ConstructionPhases {
 internal static bool RoadsFirst(Plan draft,int stage)=>stage==0&&draft!=null&&(draft.Villa||draft.Tower)&&!draft.ReferenceStreetsOnly();
 internal static bool PreviewModels(Plan draft,int stage,bool confirming)=>RoadsFirst(draft,stage)&&!confirming;
 internal static bool Building(Plan draft,Parcel lot)=>lot.Kind==0||draft.Tower&&lot.Kind==6&&!string.IsNullOrEmpty(lot.AssetId);
 internal static bool ClearModels(bool models,bool requested,bool submitted)=>models&&requested&&submitted;
 internal static bool CanCommit(bool models,bool roadsFirst,int expected,int remaining)=>!models&&(!roadsFirst||expected==0&&remaining==0);
 internal static bool NeedsGeometry(bool villa,bool native)=>!villa||!native;
 internal static int Range(int start,int end,int completed,int total)=>total<=0?end:start+(end-start)*Math.Min(total,completed)/total;
 // A user-confirmed two-step operation has a single progress bar. The last
 // recheck happens after preview generation and must not start at 100%.
 internal static int Progress(int stage,bool confirming,bool staged,int local){
  if(stage==1)return 30;
  if(stage==2)return Range(34,85,local,100);
  if(stage==3&&confirming)return Range(85,99,Math.Max(0,local-80),20);
  if(confirming&&staged)return Range(0,30,local,100);
  if(confirming)return Range(0,99,Math.Max(0,local-80),20);
  return local;
 }
}
}
