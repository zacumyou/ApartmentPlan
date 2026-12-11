using System;
using System.Collections.Generic;
using System.Linq;
namespace ApartmentPlan {
public static class PlanDeletionPolicy {
 public static HashSet<T> Isolated<T>(IEnumerable<T> candidates,Func<T,IEnumerable<T>> neighbours){
  var retained=new HashSet<T>(candidates);bool changed;
  do{changed=false;foreach(var e in retained.ToArray())if(neighbours(e).Any(n=>!retained.Contains(n))){retained.Remove(e);changed=true;}}while(changed);
  return retained;
 }
 public static IEnumerable<T> ForceTargets<T>(IEnumerable<T> requested,HashSet<T> owned,HashSet<T> other,Func<T,bool> live)=>requested.Where(e=>live(e)&&owned.Contains(e)&&!other.Contains(e)).Distinct();
 // Only live recorded roots from this plan enter the deletion set. Recheck nodes
 // against the edges actually being removed, including exclusions for shared ownership.
 public static List<T> CompoundTargets<T>(IEnumerable<T> requested,HashSet<T> liveOwned,HashSet<T> other,HashSet<T> verified,Func<T,bool> isEdge,Func<T,bool> isNode,Func<T,HashSet<T>,bool> exclusive){
  var targets=requested.Distinct().Where(e=>liveOwned.Contains(e)&&!other.Contains(e)&&(!isEdge(e)||verified.Contains(e))).ToList();
  var edges=targets.Where(isEdge).ToHashSet();
  targets.RemoveAll(e=>isNode(e)&&!exclusive(e,edges));
  return targets;
 }
 public static List<T> OldestForNewPlan<T>(IEnumerable<T> plans,int maximum,Func<T,int> number,Func<T,bool> eligible){var all=plans.ToList();return all.Where(eligible).OrderBy(number).Take(Math.Max(0,all.Count-maximum+1)).ToList();}
 public static int Target(bool open,int editing,int selected)=>!open?selected:editing>=0?editing:-2;
 public static bool Allowed(bool ready,bool calculating,bool nativeTool,bool demolition,bool dialog,bool hasTarget,bool ownsObjects,bool built)
  =>ready&&!calculating&&!nativeTool&&!demolition&&!dialog&&hasTarget&&!ownsObjects&&!built;
}
}
