using System;
using System.Collections.Generic;
using ApartmentPlan;
static class FrameWorkTests {
 public static void Run(){
  var villa=new Plan{Villa=true,VillaExistingRoadsOnly=true};
  var tower=new Plan{Tower=true};
  if(ConstructionPhases.RoadsFirst(villa,0)||ConstructionPhases.RoadsFirst(new Plan(),0))throw new Exception("Unexpected road staging");
  villa.ConstructionRoutes.Add(new PlanRoute());
  foreach(var plan in new[]{tower,villa}){
   if(!ConstructionPhases.PreviewModels(plan,0,false)||ConstructionPhases.PreviewModels(plan,0,true)||ConstructionPhases.PreviewModels(plan,2,false))throw new Exception("Invalid provisional model phase");
   if(ConstructionPhases.ClearModels(true,false,true)||!ConstructionPhases.ClearModels(true,true,true))throw new Exception("Clear before consent or skipped clear");
   if(ConstructionPhases.CanCommit(true,true,0,0)||ConstructionPhases.CanCommit(false,true,1,0)||ConstructionPhases.CanCommit(false,true,0,1)||!ConstructionPhases.CanCommit(false,true,0,0))throw new Exception("Road batch isolation");
  }
  if(!ConstructionPhases.Building(tower,new Parcel{Kind=6,AssetId="parking"})||ConstructionPhases.Building(villa,new Parcel{Kind=6,AssetId="parking"}))throw new Exception("Parking model");
  if(ConstructionPhases.NeedsGeometry(true,true)||!ConstructionPhases.NeedsGeometry(true,false)||!ConstructionPhases.NeedsGeometry(false,true))throw new Exception("Unverified frontage");
  int last=0;
  foreach(int stage in new[]{0,1,2,3})for(int local=0;local<=100;local++){
   int progress=ConstructionPhases.Progress(stage,stage!=2,true,local);
   if(progress<last||progress>=100)throw new Exception("Stage progress regressed or finished early");last=progress;
  }
  Console.WriteLine("PASS staged model visibility, road-only isolation, frontage fallback, monotonic progress");
  int units=0;bool disposed=false;double now=0;
  IEnumerable<int> Items(){try{for(int i=0;i<100;i++){units++;yield return 0;}}finally{disposed=true;}}
  using(var work=new FrameWork(Items(),()=>now)){
   if(work.Step()||units!=64)throw new Exception("unbounded frame units");
   work.Dispose();if(!disposed||!work.Step()||units!=64)throw new Exception("cancel resumed old work");
  }
  units=0;IEnumerable<int> Slow(){for(int i=0;i<10;i++){units++;now+=1;yield return 0;}}
  using(var work=new FrameWork(Slow(),()=>now))if(work.Step()||units!=2)throw new Exception("time budget ignored");
  int applied=0,waits=0;
  IEnumerable<int> Pipeline(){for(int i=0;i<8;i++){waits++;yield return 1;}for(int i=0;i<40;i++)yield return 0;applied++;}
  using(var work=new FrameWork(Pipeline(),()=>0)){
   for(int i=0;i<8;i++)if(work.Step()||waits!=i+1||applied!=0)throw new Exception("native settle frames collapsed");
   if(!work.Step()||applied!=1)throw new Exception("premature completion");
  }
  applied=0;using(var work=new FrameWork(Pipeline(),()=>0)){work.Step();work.Dispose();work.Step();}
  if(applied!=0)throw new Exception("cancelled work committed");
  Console.WriteLine("PASS cooperative work: unit/time limits, eight distinct settle frames, completion gating and cancellation. Not a live Unity timing test.");
 }
}
