using System;
using System.Collections.Generic;
using System.Linq;
namespace ApartmentPlan {
public static class VillaVariety {
 // Nearest house on either side of a frontage row, including gradual bends.
 public static List<int>[] Neighbours(IList<Parcel> lots){
  var result=Enumerable.Range(0,lots.Count).Select(_=>new List<int>()).ToArray();
  if(lots.Count<2)return result;
  var nearby=new SpatialLookup<int>(24);
  double widest=lots.Max(h=>h.W);
  for(int j=0;j<lots.Count;j++){
   var h=lots[j];double x=h.X+h.W/2,y=h.Y+h.D/2;
   double reach=(widest+h.W)/2+10.000001;
   nearby.Add(j,x-reach,y-reach,x+reach,y+reach);
  }
  for(int i=0;i<lots.Count;i++)for(int sign=-1;sign<=1;sign+=2){
   var a=lots[i];var f=a.PlacementForward??new Point(0,1);var side=new Point(f.Y,-f.X);int best=-1;double distance=double.MaxValue;
   foreach(int j in nearby.At(a.X+a.W/2,a.Y+a.D/2)){if(i==j)continue;var b=lots[j];var g=b.PlacementForward??new Point(0,1);if(SiteFrame.Dot(f,g)<.7)continue;
    var delta=new Point(b.X+b.W/2-a.X-a.W/2,b.Y+b.D/2-a.Y-a.D/2);
    if(SiteFrame.Dot(delta,side)*sign<=0||Math.Abs(SiteFrame.Dot(delta,f))>Math.Min(a.D,b.D)*.6||delta.Length>(a.W+b.W)/2+10)continue;
    if(delta.Length<distance){distance=delta.Length;best=j;}
   }
   if(best>=0){if(!result[i].Contains(best))result[i].Add(best);if(!result[best].Contains(i))result[best].Add(i);}
  }return result;
 }
 public static void Assign(IList<Parcel> lots,IList<Asset> assets){
  var links=Neighbours(lots);
  var counts=new Dictionary<string,int>[lots.Count];
  var usage=new Dictionary<string,int>();
  var catalog=new Dictionary<(double,double),Asset[]>();
  // Only neighbours of the last placement change priority. Break exact ties
  // by the original index, like the stable ordering of the full scan.
  var pending=new SortedSet<int>(Comparer<int>.Create((a,b)=>{
   int c=counts[b].Count.CompareTo(counts[a].Count);
   if(c==0)c=links[b].Count.CompareTo(links[a].Count);
   if(c==0)c=lots[a].X.CompareTo(lots[b].X);
   if(c==0)c=lots[a].Y.CompareTo(lots[b].Y);
   return c==0?a.CompareTo(b):c;
  }));
  for(int k=0;k<lots.Count;k++){counts[k]=new Dictionary<string,int>();pending.Add(k);}
  while(pending.Count!=0){
   int i=pending.Min;pending.Remove(i);
   var lot=lots[i];
   if(!catalog.TryGetValue((lot.W,lot.D),out var choices))
    catalog[(lot.W,lot.D)]=choices=assets.Where(a=>!VillaLayout.Excluded(a)&&Math.Abs(a.Width-lot.W)<.001&&Math.Abs(a.Depth-lot.D)<.001).GroupBy(a=>a.Id).Select(g=>g.First()).ToArray();
   // Never change dimensions/frontage merely to vary appearance. With too few
   // compatible choices, minimize repeats rather than dropping a building.
   var asset=choices.OrderBy(a=>counts[i].TryGetValue(a.Id,out var repeats)?repeats:0).ThenBy(a=>usage.TryGetValue(a.Id,out var count)?count:0).ThenBy(a=>a.Id,StringComparer.Ordinal).FirstOrDefault();
   if(asset!=null){lot.AssetId=asset.Id;lot.Homes=asset.Homes;lot.FloorArea=Math.Min(asset.Width*asset.Depth,asset.GeometryWidth>0&&asset.GeometryDepth>0?asset.GeometryWidth*asset.GeometryDepth:asset.Width*asset.Depth*.7)*Math.Max(1,Math.Floor(asset.Height/3));usage[asset.Id]=usage.TryGetValue(asset.Id,out var n)?n+1:1;}
   foreach(int j in links[i]){
    if(!pending.Remove(j))continue;
    string id=lot.AssetId??string.Empty;
    counts[j][id]=counts[j].TryGetValue(id,out var used)?used+1:1;
    pending.Add(j);
   }
  }
 }
}
}
