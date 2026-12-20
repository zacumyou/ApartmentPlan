using System;
using System.Collections.Generic;

namespace ApartmentPlan {
// One 128 m tile, one bit per brush cell. Rasterize the building lot once,
// including its yard. Shared edges alone do not consume the next cell.
internal sealed class BrushBuildingMask {
 internal const int Side=32,Size=Side*BrushSelection.Cell;
 internal readonly List<(Point center,Point right,double width,double depth)> Lots=new List<(Point,Point,double,double)>();
 readonly uint[] rows=new uint[Side];
 readonly int x0,y0;
 internal BrushBuildingMask(int tx,int ty){x0=tx*Side;y0=ty*Side;}
 internal bool Blocked(int x,int y)=>(uint)(x-x0)<Side&&(uint)(y-y0)<Side&&(rows[y-y0]&(1u<<(x-x0)))!=0;

 internal void Add(Point center,Point right,double width,double depth){
  const double cell=BrushSelection.Cell,half=cell*.5;
  double len=right.Length;
  if(!(width>0&&depth>0&&len>1e-8))return;
  double u=right.X/len,v=right.Y/len,a=Math.Abs(u),b=Math.Abs(v);
  double w=width*.5,d=depth*.5,sx=a*w+b*d,sy=b*w+a*d;
  // World X/Z separating axes limit the scan to intersecting cell rows.
  int l=Math.Max(0,(int)Math.Floor((center.X-sx)/cell)-x0);
  int r=Math.Min(Side-1,(int)Math.Ceiling((center.X+sx)/cell)-1-x0);
  int bottom=Math.Max(0,(int)Math.Floor((center.Y-sy)/cell)-y0);
  int top=Math.Min(Side-1,(int)Math.Ceiling((center.Y+sy)/cell)-1-y0);
  if(l>r||bottom>top)return;
  Lots.Add((center,new Point(u,v),width,depth));
  uint span=(uint.MaxValue<<l)&(uint.MaxValue>>(Side-1-r));
  if(a==0||b==0){
   for(int y=bottom;y<=top;y++)rows[y]|=span;
   return;
  }
  // Remaining axes are the rotated lot edges. Test the entire cell.
  double pad=half*(a+b);
  for(int y=bottom;y<=top;y++){
   if((rows[y]&span)==span)continue;
   double dy=(y+y0)*cell+half-center.Y;
   double dx=(l+x0)*cell+half-center.X;
   double along=dx*u+dy*v,across=dy*u-dx*v;
   uint hits=0;
   for(int x=l;x<=r;x++,along+=cell*u,across-=cell*v)
    if(Math.Abs(along)<w+pad&&Math.Abs(across)<d+pad)hits|=1u<<x;
   rows[y]|=hits;
  }
 }
}
}
