using System;
using System.Collections.Generic;
namespace ApartmentPlan {
internal static class DetailGroupState {
 // Persist UI preferences separately from individual plan settings and city data.
 static readonly string[][] Groups={
  new[]{"AP.Detail.Parking","AP.Detail.Networks","AP.Detail.Buildings","AP.Detail.Roads","AP.Detail.Surfaces","AP.Zones"},
  new[]{"AP.Detail.Parking","AP.Detail.Networks","AP.Villa.Rules","AP.Villa.Connection","AP.Detail.Surfaces","AP.Zones"},
  new[]{"AP.Detail.Parking","AP.Detail.Buildings","AP.Detail.Facilities","AP.Detail.Roads","AP.Detail.Turns","AP.Detail.Paths","AP.Detail.Junctions","AP.Detail.Links"}
 };
 internal static string[] Read(string saved)=>(saved??"").Split(new[]{','},StringSplitOptions.RemoveEmptyEntries);
 internal static string Change(string saved,int mode,string key,bool expandOnly){
  if(mode<0||mode>=Groups.Length||string.IsNullOrEmpty(key)||!key.StartsWith(mode+":",StringComparison.Ordinal)||Array.IndexOf(Groups[mode],key.Substring(2))<0)return saved;
  var folded=new SortedSet<string>(Read(saved),StringComparer.Ordinal);
  if(!folded.Remove(key)&&!expandOnly)folded.Add(key);
  return string.Join(",",folded);
 }
}
}
