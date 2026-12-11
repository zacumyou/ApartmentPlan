#if AP_LOCAL_TIMING
using System;
using System.Reflection;
using Game;
using Unity.Entities;
namespace ApartmentPlan {
// Local compatibility workaround for the inspected WE 2.1.0 r7 binary only.
// Rendering records SetBuffer for the next MainLoop. Cleanup in between can
// immediately remove the last cleanup buffer, freeing the target before playback.
public partial class TemplateWriteWatch:GameSystemBase {
 const string Disposal="BelzontWE.WETemplateDisposalSystem";
 static readonly Guid ModuleId=new Guid("223efdcd-1c91-4a83-b66c-fe1d1b154744");
 ComponentSystemBase writer,disposal,held;
 EntityQuery layouts,dirty;
 bool inspected,possibleWrite,reported;
 void Bind(){
  inspected=true;
  foreach(var system in World.Systems){
   var type=system.GetType();
   if(type.FullName!=Disposal||type.Module.ModuleVersionId!=ModuleId)continue;
   var update=type.Assembly.GetType("BelzontWE.WETemplateUpdateSystem");
   if(update==null)return;
   var instance=World.GetExistingSystemManaged(update);
   if(instance==null)return;
   const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
   if(!(update.GetField("m_entitiesToBeUpdatedInMain",flags)?.GetValue(instance) is EntityQuery a)||
      !(update.GetField("m_dirtyInstancingWeQuery",flags)?.GetValue(instance) is EntityQuery b))return;
   // Borrow the writer's own queries. Their lifetime belongs to WE.
   layouts=a;dirty=b;writer=instance;disposal=system;
   var index=TypeManager.GetTypeIndex(type.Assembly.GetType("BelzontWE.WETemplateUpdater"));
   Trace.Event("compat.we.bound","updater=0x"+index.Value.ToString("X")+" bytes="+TypeManager.GetTypeInfo(index).SizeInChunk,true);
   return;
  }
 }
 protected override void OnUpdate(){
  if(Mod.Options==null||World.GetExistingSystemManaged<PlanSystem>()?.Open!=true)return;
  try{
   if(!inspected)Bind();
   if(writer!=null&&writer.Enabled&&(!layouts.IsEmpty||!dirty.IsEmpty))possibleWrite=true;
  }catch(Exception e){writer=null;Trace.Failure("compat.we.probe",e);}
 }
 internal void Hold(){
  if(!possibleWrite||held!=null)return;
  possibleWrite=false;
  if(disposal==null||!disposal.Enabled)return;
  // The game's CleanUpSystem can create new remnants during Cleanup, so
  // checking the disposal query before that phase is too early.
  held=disposal;held.Enabled=false;
 }
 internal void Release(bool run){
  var target=held;held=null;possibleWrite=false;
  if(target==null)return;
  target.Enabled=true;
  if(!run)return;
  target.Update();
  if(!reported){reported=true;Trace.Event("compat.we.cleanup.afterPlayback","deferred once",true);}
 }
 protected override void OnDestroy(){Release(false);base.OnDestroy();}
}
public partial class TemplateCleanupHold:GameSystemBase {
 protected override void OnUpdate()=>World.GetExistingSystemManaged<TemplateWriteWatch>()?.Hold();
}
public partial class TemplateCleanupResume:GameSystemBase {
 protected override void OnUpdate()=>World.GetExistingSystemManaged<TemplateWriteWatch>()?.Release(true);
}
}
#endif
