using System;
using System.Linq;
using ApartmentPlan;
static class CompletionWaveTests {
 public static void Run(){
  var wave=new CompletionWave();
  var plan=new Plan{Right=new Point(1,0),Forward=new Point(0,1)};
  plan.Boundary.AddRange(new[]{new Point(0,0),new Point(240,0),new Point(240,144),new Point(0,144)});
  wave.Start(plan,0,false,0);if(wave.Active(0))throw new Exception("empty");
  plan.Parcels.Add(new Parcel{X=15,Y=20,W=16,D=16});
  plan.RequiredAccessFailures=1;wave.Start(plan,0,false,0);if(wave.Active(0))throw new Exception("invalid");
  plan.RequiredAccessFailures=0;
  foreach(int shape in new[]{0,1,2}){
   if(shape==1){
    plan.Boundary.Clear();
    plan.Boundary.AddRange(new[]{new Point(0,0),new Point(160,0),new Point(160,160),new Point(120,160),new Point(120,38),new Point(40,38),new Point(40,160),new Point(0,160)});
   }
   if(shape==2){
    plan.Boundary.Clear();
    plan.Boundary.AddRange(new[]{new Point(5100,3020),new Point(4820,3150),new Point(4870,3260),new Point(5170,3140)});
   }
   foreach(bool placed in new[]{false,true}){
    wave.Clear();wave.Start(plan,40,placed,10);
    if(!wave.Active(10)||!Layout.Inside(wave.Center,plan.Boundary))throw new Exception("origin");
    int peak=0;double previous=0;
    for(int i=0;i<=120;i++){
     double now=10+wave.Duration*i/120;wave.Sample(now);
     peak=Math.Max(peak,wave.Strokes.Count);
     if(wave.Strokes.Count==0)continue;
     double r=wave.Strokes.Max(a=>(a.A-wave.Center).Length);
     if(r<previous-.001&& !placed)throw new Exception("reverse");previous=r;
     foreach(var a in wave.Strokes){
      if(!(a.Alpha>0&&a.Alpha<=1&&a.Width>0))throw new Exception("style");
      for(int j=1;j<5;j++){
       double t=j/5d,u=1-t;
       var q=a.A*(u*u*u)+a.B*(3*u*u*t)+a.C*(3*u*t*t)+a.D*(t*t*t);
       if(!Layout.Inside(q,plan.Boundary))throw new Exception("leaked arc");
      }
     }
    }
    wave.Sample(12);if(wave.Strokes.Count!=0||peak==0)throw new Exception("lifetime");
    Console.WriteLine($"PASS shape={shape} placed={placed} peak={peak}");
   }
  }
  wave.Start(plan,0,false,20);wave.Start(plan,0,false,21);
  if(wave.Active(21.5))throw new Exception("repeated draft");
  wave.Start(plan,0,true,22);plan.Boundary.Clear();wave.Sample(22.25);
  if(!wave.Placed||wave.Strokes.Count==0)throw new Exception("lost after reset");
  wave.Clear();if(wave.Active(22.25)||wave.Strokes.Count!=0)throw new Exception("leftover");
 }
}
