using System;
using Colossal.Mathematics;
using Game;
using Game.Rendering;
using Unity.Mathematics;
using UnityEngine;
namespace ApartmentPlan {
public partial class PlanOverlay:GameSystemBase {

 readonly System.Collections.Generic.Dictionary<string,float> treeDiameters=new System.Collections.Generic.Dictionary<string,float>(StringComparer.Ordinal);
 readonly LocalPerformanceLog performance=new LocalPerformanceLog();
 double writerWaitMs,labelCpuMs;int treeCatalogCount=-1;
 bool measuring;int testedCount,culledCount,lodCount,submittedCount;
 protected override void OnUpdate(){
  BeginLabels();var now=UnityEngine.Time.realtimeSinceStartupAsDouble;measuring=performance.Enabled(now);
  if(!measuring){try{DrawOverlay();}finally{EndLabels();}return;}
  writerWaitMs=labelCpuMs=0;testedCount=culledCount=lodCount=submittedCount=0;long start=System.Diagnostics.Stopwatch.GetTimestamp();
  try{DrawOverlay();}finally{EndLabels();performance.Add(now,(System.Diagnostics.Stopwatch.GetTimestamp()-start)*1000.0/System.Diagnostics.Stopwatch.Frequency,UnityEngine.Time.unscaledDeltaTime*1000,testedCount,culledCount,lodCount,submittedCount,writerWaitMs,labelCpuMs);}
 }
 readonly Plane[] viewPlanes=new Plane[6];
 float3 cameraForward;float pixelsPerUnit;bool orthographic;
 // Projected overlays follow terrain; retain a generous vertical envelope.
 bool InView(float3 a,float3 b,float width,float distance){
  if(measuring)testedCount++;if(!hasCamera)return true;var center=(a+b)*.5f;var size=math.abs(b-a)+new float3(Math.Max(0,width),256,Math.Max(0,width));
  var radius=math.length(size)*.5f;if(math.lengthsq(center-cameraPosition)>(distance+radius)*(distance+radius)){if(measuring)culledCount++;return false;}
  bool visible=GeometryUtility.TestPlanesAABB(viewPlanes,new Bounds((Vector3)center,(Vector3)size));if(measuring&&!visible)culledCount++;return visible;
 }
 bool DetailVisible(float size,float3 center,float minimumPixels){bool visible=!hasCamera||OverlayDetailPolicy.Visible(size,math.dot(center-cameraPosition,cameraForward),pixelsPerUnit,orthographic,minimumPixels);if(measuring&&!visible)lodCount++;return visible;}
 float nextObservation;readonly System.Collections.Generic.List<StoredPlan> visiblePlans=new System.Collections.Generic.List<StoredPlan>();
 readonly System.Collections.Generic.List<bool> visibleBuilt=new System.Collections.Generic.List<bool>();
 readonly Color[] colors=new Color[11];readonly string[] palette=new string[11];bool paletteReady;
 bool UpdatePalette(Settings o){
  bool changed=false;
  void Set(int index,string hex){
   if(paletteReady&&palette[index]==hex)return;
   palette[index]=hex;changed=true;
   if(!ColorUtility.TryParseHtmlString(hex,out colors[index]))colors[index]=Color.white;
  }
  Set(0,o.BuildingColor);Set(1,o.RoadColor);Set(2,o.ParkingColor);Set(3,o.PlaygroundColor);Set(4,o.ParkColor);
  Set(5,o.FacilityColor);Set(6,o.RampColor);Set(7,"#FFFFFF");Set(8,o.PavedColor);Set(9,"#F0DDB5");Set(10,o.InvisibleRoadColor);
  paletteReady=true;return changed;
 }
 float3 cameraPosition;bool hasCamera;
 void DrawOverlay(){recording=false;var s=World.GetExistingSystemManaged<PlanSystem>();var o=Mod.Options;if(s==null||!s.Ready||o==null)return;
  if(UnityEngine.Time.unscaledTime>=nextObservation){nextObservation=UnityEngine.Time.unscaledTime+5;Trace.Sample("overlay.state","open="+s.Open+" draft="+s.Preview.Count+" saved="+s.Saved.Count+" showSaved="+o.ShowSaved+" editAlpha="+o.EditOpacity+" savedAlpha="+o.SavedOpacity);}
  var construction=World.GetExistingSystemManaged<ConstructionTool>();bool warnings=construction?.ShowWarnings==true;
  var activeTool=World.GetExistingSystemManaged<Game.Tools.ToolSystem>()?.activeTool;
  bool showLots=s.Open&&s.Draft!=null&&construction!=null&&activeTool==construction&&construction.ShowBuildingFootprints;
  var wave=s.Wave;double now=UnityEngine.Time.realtimeSinceStartupAsDouble;
  bool pulse=wave.Active(now);
  if(pulse&&!wave.Placed&&(!s.Open||s.Draft==null||s.LayoutPending||s.LayoutOutdated||!(activeTool is PlanTool))){
   wave.Clear();pulse=false;
  }
  if(!pulse&&!showLots&&!warnings&&s.Preview.Count==0&&(!o.ShowSaved||s.Saved.Count==0)&&(!s.Open||s.Boundary.Count==0)){if(marks.IsCreated)ReleaseFrame();visiblePlans.Clear();return;}
  bool drawDraft=s.Open&&(!s.NativeCommitted||s.Mode=="edit")&&activeTool is PlanTool&&s.Draft!=null&&s.Preview.Count>0&&(s.EditingPlan<0||s.Draft.Parcels.Exists(r=>r.Kind==0));
  visiblePlans.Clear();visibleBuilt.Clear();
  // Bound persistent memory even when many large saved plans are visible.
  int estimate=drawDraft||showLots?s.Preview.Count+s.PlannedTrees.Count+(s.Draft.Villa?6*s.Draft.Parcels.Count:0):0;
  foreach(var stored in s.Saved){
   if(stored.Released)continue;
   bool editing=s.Open&&stored.Info.Number==s.EditingPlan;
   if(stored.LibraryState==PlanLibraryState.Removed&&!editing)continue;
   if((!o.ShowSaved&&!editing)||(editing&&(drawDraft||showLots)))continue;
   bool isBuilt=s.IsBuilt(stored);
   if(!isBuilt||stored.Info.Number==s.HoverPlan||stored.Info.Number==s.SelectedPlan){
    visiblePlans.Add(stored);visibleBuilt.Add(isBuilt);
    estimate+=stored.Shapes.Count*6+stored.TreePreview.Count;
   }
  }
  if(!pulse&&!drawDraft&&!showLots&&visiblePlans.Count==0&&!warnings&&!(s.Open&&s.Mode=="road")){if(marks.IsCreated)ReleaseFrame();return;}
  bool changed=UpdatePalette(o);
  var camera=Camera.main;hasCamera=camera!=null;if(hasCamera){cameraPosition=camera.transform.position;cameraForward=camera.transform.forward;orthographic=camera.orthographic;
   pixelsPerUnit=camera.pixelHeight/(2f*(orthographic?Mathf.Max(.001f,camera.orthographicSize):Mathf.Tan(camera.fieldOfView*Mathf.Deg2Rad*.5f)));

  }
  if(treeCatalogCount!=s.Trees.Count){changed=true;treeCatalogCount=s.Trees.Count;treeDiameters.Clear();foreach(var species in s.Trees)if(!treeDiameters.ContainsKey(species.Id))treeDiameters.Add(species.Id,(float)Math.Max(2,species.Radius*2));}
  var overlay=World.GetOrCreateSystemManaged<OverlayRenderSystem>();var buffer=overlay.GetBuffer(out var writer);
  // Animated and interactive layers must keep their immediate draw order.
  recording=hasCamera&&StableView(camera)&&!pulse&&!warnings&&s.Mode!="road"&&estimate<=65536;
  if(recording){
   if(ReuseFrame(s,drawDraft,showLots,changed)){
    if(measuring)submittedCount+=marks.Length;
    SubmitFrame(overlay,buffer,writer);return;
   }
  }else{
   ForgetFrame();
   long waitStart=measuring?System.Diagnostics.Stopwatch.GetTimestamp():0;writer.Complete();
   if(measuring)writerWaitMs+=(System.Diagnostics.Stopwatch.GetTimestamp()-waitStart)*1000.0/System.Diagnostics.Stopwatch.Frequency;
  }
  if(hasCamera)GeometryUtility.CalculateFrustumPlanes(camera,viewPlanes);
  for(int i=0;i<visiblePlans.Count;i++){
   var p=visiblePlans[i];
   bool editing=s.Open&&p.Info.Number==s.EditingPlan;if(!o.ShowSaved&&!editing)continue;if(editing&&(drawDraft||showLots))continue;
   bool active=p.Info.Number==s.HoverPlan||p.Info.Number==s.SelectedPlan;
   bool built=visibleBuilt[i];
   if(!built&&InView(p.BoundsMin,p.BoundsMax,32,o.ViewDistance)){foreach(var shape in p.Shapes)if(p.Edit?.Draft?.Villa!=true||shape.Kind!=0)Draw(buffer,shape,active?Mathf.Max(.9f,o.SavedOpacity):o.SavedOpacity,o.ViewDistance);if(p.Edit?.Draft?.Villa==true)DrawVillaLots(buffer,p.Edit.Draft,p.Shapes.Count>0?p.Shapes[0].A.y:s.Elevation,o.ViewDistance);DrawTrees(buffer,p.TreePreview,s,o.ViewDistance);DrawLabels(overlay,s,p.Edit?.Draft,camera,o.SavedOpacity);}
   if(active)foreach(var shape in p.Shapes)if(shape.Kind==7&&Mathf.Abs(shape.Width-.5f)<.001f){var edge=shape;edge.Width=1.2f;Draw(buffer,edge,1,o.ViewDistance);}
  }
  if(showLots){
   // Maintain the planned footprint until native models are ready, including
   // the clear/rebuild gap between road confirmation and building submission.
   foreach(var lot in s.Draft.Parcels){
    if(!ConstructionPhases.Building(s.Draft,lot))continue;
    var center=new Point(lot.X+lot.W*.5,lot.Y+lot.D*.5);
    var forward=lot.PlacementForward??new Point(0,1);
    var a=s.Draft.World(center-forward*(lot.D*.5));var b=s.Draft.World(center+forward*(lot.D*.5));
    double width=lot.W;
    if(!s.Draft.Villa&&lot.PlacementOutline?.Length==4){
     var q=lot.PlacementOutline;a=s.Draft.World((q[0]+q[1])*.5);b=s.Draft.World((q[2]+q[3])*.5);width=(q[1]-q[0]).Length;
    }
    Draw(buffer,new PlanShape{Kind=0,A=new float3((float)a.X,s.Elevation,(float)a.Y),B=new float3((float)b.X,s.Elevation,(float)b.Y),Width=(float)width},o.EditOpacity,o.ViewDistance);
   }
   DrawLabels(overlay,s,s.Draft,camera,o.EditOpacity);
  }
  if(drawDraft){foreach(var shape in s.Preview)if(!s.Draft.Villa||shape.Kind!=0)Draw(buffer,shape,o.EditOpacity,o.ViewDistance);if(s.Draft.Villa)DrawVillaLots(buffer,s.Draft,s.Elevation,o.ViewDistance);
   DrawTrees(buffer,s.PlannedTrees,s,o.ViewDistance);DrawLabels(overlay,s,s.Draft,camera,o.EditOpacity);
  }
  if(recording){SubmitFrame(overlay,buffer,writer);frameReady=true;return;}
  if(s.Open&&activeTool is PlanTool planTool){int previewCount=planTool.DrawRoadPreview(buffer,s);if(measuring)submittedCount+=previewCount;}
  if(pulse){
   float3 WorldPoint(Point q)=>new float3((float)q.X,wave.Height+.06f,(float)q.Y);
   if(InView(WorldPoint(wave.Min),WorldPoint(wave.Max),0,o.ViewDistance)){
    wave.Sample(now);
    foreach(var arc in wave.Strokes){
     var color=new Color((float)arc.R,(float)arc.G,(float)arc.Blu,(float)arc.Alpha);
     var curve=new Bezier4x3(WorldPoint(arc.A),WorldPoint(arc.B),WorldPoint(arc.C),WorldPoint(arc.D));
     buffer.DrawCurve(color,color,0,OverlayRenderSystem.StyleFlags.Projected,curve,(float)arc.Width);
    }
    if(measuring)submittedCount+=wave.Strokes.Count;
   }
  }
  if(warnings)construction.DrawWarnings(buffer,cameraPosition,hasCamera,o.ViewDistance);
  overlay.AddBufferWriter(default);
 }
 readonly Point[] villaCorners=new Point[4];
 void DrawVillaLots(OverlayRenderSystem.Buffer buffer,Plan plan,float elevation,float distance){
  foreach(var lot in plan.Parcels){if(lot.Kind!=0||!lot.PlacementForward.HasValue)continue;
   var center=new Point(lot.X+lot.W/2,lot.Y+lot.D/2);var world=plan.World(center);
   if(!InView(new float3((float)world.X,elevation,(float)world.Y),new float3((float)world.X,elevation,(float)world.Y),(float)Math.Sqrt(lot.W*lot.W+lot.D*lot.D),distance))continue;
   var full=villaCorners;VillaGeometry.WriteBox(full,center,lot.PlacementForward.Value,lot.W,lot.D);
   var adjusted=lot.PlacementOutline??full;
   float3 W(Point q){var w=plan.World(q);return new float3((float)w.X,elevation+.03f,(float)w.Y);}
   void Fill(Point[] q,float alpha){var color=colors[0];color.a=alpha;if(measuring)submittedCount++;Line(buffer,W((q[0]+q[1])*.5),W((q[2]+q[3])*.5),(float)(q[1]-q[0]).Length,color);}
   Fill(full,.32f);if(lot.PlacementOutline!=null)Fill(adjusted,.12f);
   // One segment per side, not one draw submission per 1.2m dash.
   // Tiny lots retain their fill but omit subpixel border detail.
   if(!DetailVisible((float)Math.Min(lot.W,lot.D),new float3((float)world.X,elevation,(float)world.Y),12))continue;
   var border=colors[0];border.a=1;
   for(int i=0;i<adjusted.Length;i++){if(measuring)submittedCount++;Line(buffer,W(adjusted[i]),W(adjusted[(i+1)%adjusted.Length]),.22f,border);}

  }
 }
 void DrawTrees(OverlayRenderSystem.Buffer buffer,System.Collections.Generic.List<PlannedTree> trees,PlanSystem s,float distance){
  int index=0;foreach(var t in trees){int ordinal=index++;var point=new float3((float)t.Position.X,s.Elevation,(float)t.Position.Y);
   float diameter=treeDiameters.TryGetValue(t.Species,out var knownDiameter)?knownDiameter:4;
   if(!s.LandscapeOpen&&hasCamera&&!OverlayDetailPolicy.Visible(diameter,math.dot(point-cameraPosition,cameraForward),pixelsPerUnit,orthographic,24)&&ordinal%OverlayDetailPolicy.TreeStride(trees.Count)!=0){if(measuring)lodCount++;continue;}
   if(!InView(point,point,diameter,distance)||!DetailVisible(diameter,point,6))continue;
   if(measuring)submittedCount++;if(recording)marks.Add(new Mark{A=point,Width=diameter,Tree=1});else buffer.DrawCircle(new Color(.1f,.3f,.16f,.9f),new Color(.19f,.46f,.23f,.35f),.25f,OverlayRenderSystem.StyleFlags.Projected,new float2(0,1),point,diameter);
  }
 }
 void Draw(OverlayRenderSystem.Buffer buffer,PlanShape shape,float opacity,float distance){if(opacity<=0||shape.Kind<0||shape.Kind>=colors.Length)return;
  // Thin parking/dash details only. Boundary width .5 and active width1.2 bypass LOD.
  if(shape.Kind==7&&shape.Width<.2f&&(!DetailVisible(shape.Width,(shape.A+shape.B)*.5f,.75f)||!DetailVisible(math.distance(shape.A,shape.B),(shape.A+shape.B)*.5f,3)))return;if(!InView(shape.A,shape.B,shape.Width,distance))return;var color=colors[shape.Kind];color.a=math.clamp(opacity,0,1);if(measuring)submittedCount++;Line(buffer,shape.A,shape.B,shape.Width,color);}
}
}






