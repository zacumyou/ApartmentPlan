using System;
using System.Collections.Generic;
namespace ApartmentPlan {
// Broad phase only. Callers still perform the original exact geometry checks.
internal sealed class SpatialLookup<T> {
 readonly double size;
 readonly Dictionary<(int,int),List<T>> cells=new Dictionary<(int,int),List<T>>();
 readonly List<T> large=new List<T>();
 internal SpatialLookup(double cellSize){size=cellSize;}
 int Cell(double value){
  double cell=Math.Floor(value/size);
  return cell>=int.MaxValue?int.MaxValue-1:cell<=int.MinValue?int.MinValue:(int)cell;
 }
 static bool Wide(int x0,int z0,int x1,int z1){
  long w=(long)x1-x0+1,h=(long)z1-z0+1;
  return w>4096||h>4096||w*h>4096;
 }
 internal void Add(T value,double minX,double minZ,double maxX,double maxZ){
  int x0=Cell(minX),z0=Cell(minZ),x1=Cell(maxX),z1=Cell(maxZ);
  if(Wide(x0,z0,x1,z1)){large.Add(value);return;}
  for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++){
   if(!cells.TryGetValue((x,z),out var list))cells[(x,z)]=list=new List<T>();list.Add(value);
  }
 }
 // Existence queries can stop at the first hit. Predicates must tolerate
 // duplicate visits when an item spans multiple cells.
 internal bool Any(double minX,double minZ,double maxX,double maxZ,Predicate<T> test){
  int x0=Cell(minX),z0=Cell(minZ),x1=Cell(maxX),z1=Cell(maxZ);
  if(Wide(x0,z0,x1,z1)){
   foreach(var cell in cells)if(cell.Key.Item1>=x0&&cell.Key.Item1<=x1&&cell.Key.Item2>=z0&&cell.Key.Item2<=z1)
    foreach(var item in cell.Value)if(test(item))return true;
  }else for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++)if(cells.TryGetValue((x,z),out var list))
   foreach(var item in list)if(test(item))return true;
  foreach(var item in large)if(test(item))return true;
  return false;
 }
 internal IEnumerable<T> Within(double minX,double minZ,double maxX,double maxZ,HashSet<T> scratch=null){
  var seen=scratch??new HashSet<T>();
  int x0=Cell(minX),z0=Cell(minZ),x1=Cell(maxX),z1=Cell(maxZ);
  if(Wide(x0,z0,x1,z1)){
   foreach(var cell in cells)if(cell.Key.Item1>=x0&&cell.Key.Item1<=x1&&cell.Key.Item2>=z0&&cell.Key.Item2<=z1)
    foreach(var value in cell.Value)if(seen.Add(value))yield return value;
  }else for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++)if(cells.TryGetValue((x,z),out var list))foreach(var value in list)if(seen.Add(value))yield return value;
  foreach(var value in large)if(seen.Add(value))yield return value;
 }
 internal IEnumerable<T> At(double x,double z){
  if(cells.TryGetValue((Cell(x),Cell(z)),out var list))foreach(var value in list)yield return value;
  foreach(var value in large)yield return value;
 }
}
}
