using System;
using System.Collections.Generic;
using ApartmentPlan;
static class SnapTests {
 static void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS snap "+name);}
 static bool Near(Point p,double x,double y)=>(p-new Point(x,y)).Length<.001;
 public static void Run(){
  foreach(float pixel in new[]{.02f,.2f,.75f,3f,8f}){
   float diameter=BoundarySnap.RenderSize(2.4f,pixel,8,16)/pixel;
   float width=BoundarySnap.RenderSize(.35f,pixel,1.5f,4)/pixel;
   Check(diameter>=7.99f&&diameter<=16.01f&&width>=1.49f&&width<=4.01f,"screen limits "+pixel);
  }
  var empty=new List<Point>();var road=new[]{new SnapEdge(new Point(0,0),new Point(100,0),1)};
  var first=BoundarySnap.Solve(new Point(33,3),empty,road,new Point(1,0),8,12,true,true);Check(Near(first.Position,33,0)&&first.Kind==1,"first point on road edge");
  var pts=new[]{new Point(0,0),new Point(40,0),new Point(40,40)};
  // 90 degree vertical FOV, 1200 pixel viewport. The same click switches
  // between free and snapped as the camera moves away from the ground hit.
  double near=BoundarySnap.ZoomScale(50,1,1200,false),far=BoundarySnap.ZoomScale(200,1,1200,false);
  foreach(var sample in new[]{(near,false),(far,true)}){
   var result=BoundarySnap.Solve(new Point(33,2),empty,road,new Point(1,0),8*sample.Item1,12*sample.Item1,false,false);
   Check((result.Kind==1)==sample.Item2,"zoom controls edge capture");
   result=BoundarySnap.Solve(new Point(4,0),pts,Array.Empty<SnapEdge>(),new Point(1,0),8*sample.Item1,12*sample.Item1,false,false);
   Check(result.Close==sample.Item2,"zoom controls polygon closure");
   Check((BoundaryEditing.Hit(pts,new Point(1,0),false,out _,3.5*sample.Item1)>=0)==sample.Item2,"zoom controls existing vertex pickup");
  }
  Check(near==.125&&far==.5&&BoundarySnap.ZoomScale(2000,1,1200,false)==1,"screen scale and distance cap");
  Check(BoundarySnap.ZoomScale(5,.02,1200,true)==near&&BoundarySnap.ZoomScale(200,.02,1200,true)==near,"orthographic size independent of depth");
  Check(BoundarySnap.ZoomScale(50,1,2400,false)==near/2,"pixel height");
  Check(BoundarySnap.ZoomScale(-1,1,1200,false)==1&&BoundarySnap.ZoomScale(1,1,0,false)==1,"invalid view fallback");
  var close=BoundarySnap.Solve(new Point(6,2),pts,road,new Point(1,0),8,12,true,true);Check(close.Close&&Near(close.Position,0,0),"closure wins over road");
  var corner=BoundarySnap.Solve(new Point(2,39),pts,Array.Empty<SnapEdge>(),new Point(1,0),8,12,true,true);Check(Near(corner.Position,0,40)&&corner.Guides.Count==2,"two guide constraints make exact fourth corner");
  var crossing=BoundarySnap.Solve(new Point(42,2),new[]{new Point(40,40)},road,new Point(1,0),8,12,true,true);Check(Near(crossing.Position,40,0),"road and perpendicular intersection");
  var free=BoundarySnap.Solve(new Point(3,5),empty,Array.Empty<SnapEdge>(),new Point(1,0),8,12,false,false);Check(Near(free.Position,3,5)&&free.Kind==0,"disabled sources preserve cursor");
  var end=BoundarySnap.Solve(new Point(103,2),empty,road,new Point(1,0),8,12,false,false);Check(Near(end.Position,100,0),"finite edge cannot extend beyond road");
  Check(!Layout.CanAppend(new[]{new Point(0,0),new Point(40,0),new Point(40,40)},new Point(20,-10)),"crossing segment rejected");
  Check(Layout.ValidOpen(new[]{new Point(0,0),new Point(40,0),new Point(40,40)}),"open three point drawing valid");
 }
}
