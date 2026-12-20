using System.Collections.Generic;
using Colossal.Mathematics;
using Game.Rendering;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace ApartmentPlan {
public partial class PlanOverlay {
 // The game clears the overlay each frame. Retain only our world-space
 // commands, never the game's Buffer, camera, or an ECS lookup.
 struct Mark {
  public float3 A,B;
  public float Width;
  public Color Color;
  public byte Tree;
 }
 [BurstCompile]
 struct ReplayPlan:IJob {
  [ReadOnly] public NativeArray<Mark> Marks;
  public OverlayRenderSystem.Buffer Buffer;
  public void Execute(){
   for(int i=0;i<Marks.Length;i++){
    var m=Marks[i];
    if(m.Tree!=0)Buffer.DrawCircle(new Color(.1f,.3f,.16f,.9f),new Color(.19f,.46f,.23f,.35f),.25f,OverlayRenderSystem.StyleFlags.Projected,new float2(0,1),m.A,m.Width);
    else Buffer.DrawLine(m.Color,m.Color,0,OverlayRenderSystem.StyleFlags.Projected,new Line3.Segment(m.A,m.B),m.Width,new float2(0));
   }
  }
 }
 NativeList<Mark> marks;
 JobHandle replay;
 bool recording,frameReady;
 Matrix4x4 lastView,lastProjection;
 Plan lastDraft;
 (int revision,int shapes,int trees,int catalog,int hover,int selected,int editing) lastPlan;
 (bool draft,bool lots,bool landscape,float elevation,float edit,float saved,int distance,float pixels,bool ortho) lastDisplay;
 readonly List<(StoredPlan plan,bool built,int trees)> lastSaved=new List<(StoredPlan,bool,int)>();
 void ForgetFrame(){frameReady=false;lastDraft=null;lastSaved.Clear();}
 void ReleaseFrame(){
  ForgetFrame();replay.Complete();replay=default;
  if(marks.IsCreated)marks.Dispose();
 }
 bool StableView(Camera camera){
  var view=camera.worldToCameraMatrix;var projection=camera.projectionMatrix;
  bool same=lastView.Equals(view)&&lastProjection.Equals(projection);
  lastView=view;lastProjection=projection;return same;
 }
 bool ReuseFrame(PlanSystem s,bool draft,bool lots,bool changed){
  var o=Mod.Options;
  var plan=(s.Revision,s.Preview.Count,s.PlannedTrees.Count,s.CatalogRevision,s.HoverPlan,s.SelectedPlan,s.EditingPlan);
  var display=(draft,lots,s.LandscapeOpen,s.Elevation,o.EditOpacity,o.SavedOpacity,o.ViewDistance,pixelsPerUnit,orthographic);
  // A label refresh is also a periodic full refresh for external changes.
  bool hit=frameReady&&!changed&&!updateLabels&&lastDraft==s.Draft&&lastPlan.Equals(plan)&&
   lastDisplay.Equals(display)&&lastSaved.Count==visiblePlans.Count;
  if(hit)for(int i=0;i<visiblePlans.Count;i++){
   var saved=lastSaved[i];var current=visiblePlans[i];
   if(saved.plan!=current||saved.built!=visibleBuilt[i]||saved.trees!=current.TreePreview.Count){hit=false;break;}
  }
  if(hit)return true;
  ForgetFrame();lastDraft=s.Draft;lastPlan=plan;lastDisplay=display;
  for(int i=0;i<visiblePlans.Count;i++)lastSaved.Add((visiblePlans[i],visibleBuilt[i],visiblePlans[i].TreePreview.Count));
  // Complete the last reader before resizing/replacing our native storage.
  replay.Complete();
  if(!marks.IsCreated)marks=new NativeList<Mark>(256,Allocator.Persistent);
  else marks.Clear();
  return false;
 }
 void SubmitFrame(OverlayRenderSystem overlay,OverlayRenderSystem.Buffer buffer,JobHandle writer){
  if(marks.Length==0)return;
  replay=new ReplayPlan{Marks=marks.AsArray(),Buffer=buffer}.Schedule(JobHandle.CombineDependencies(writer,replay));
  overlay.AddBufferWriter(replay);
 }
 void Line(OverlayRenderSystem.Buffer buffer,float3 a,float3 b,float width,Color color){
  if(recording)marks.Add(new Mark{A=a,B=b,Width=width,Color=color});
  else buffer.DrawLine(color,color,0,OverlayRenderSystem.StyleFlags.Projected,new Line3.Segment(a,b),width,new float2(0));
 }
}
}
