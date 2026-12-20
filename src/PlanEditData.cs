using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using Colossal.Serialization.Entities;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using Unity.Entities;
namespace ApartmentPlan {
// Optional companion buffer: existing SavedPlan/PlanShape byte order is unchanged.
public struct PlanEditByte:IBufferElementData,ISerializable {
 public int Value;
 public void Serialize<T>(T w) where T:IWriter {w.Write(Value);}
 public void Deserialize<T>(T r) where T:IReader {r.Read(out Value);}
}
// Commands address plans by number. Keep every distinct ID reserved before
// assigning a session alias to a duplicate or a negative UI sentinel.
internal static class PlanNumbers {
 internal static int[] Resolve(IEnumerable<int> source){
  var ids=source.ToArray();var reserved=new HashSet<int>(ids);var seen=new HashSet<int>();int next=1;
  for(int i=0;i<ids.Length;i++){
   if(ids[i]>=0&&seen.Add(ids[i]))continue;
   while(reserved.Contains(next))next++;
   ids[i]=next++;
  }
  return ids;
 }
 internal static int Next(IEnumerable<int> source){
  int max=source.DefaultIfEmpty(0).Max();
  if(max<int.MaxValue)return max+1;
  var used=new HashSet<int>(source);int n=1;while(used.Contains(n))n++;return n;
 }
}
public sealed class PlanEditData {
 // Check only the materialized record. Listing and picking still read just the header.
 static bool Finite(double v)=>!double.IsNaN(v)&&!double.IsInfinity(v);
 static bool Coordinate(Point p)=>Finite(p.X)&&Finite(p.Y);
 static bool Optional(Point? p)=>!p.HasValue||Coordinate(p.Value);
 static bool Points(List<Point> p)=>p!=null&&p.TrueForAll(Coordinate);
 static bool Lot(Parcel p)=>p!=null&&Finite(p.X)&&Finite(p.Y)&&Finite(p.W)&&Finite(p.D)&&
  Optional(p.PlacementForward)&&Optional(p.Access)&&Optional(p.RotationShift)&&
  (p.PlacementOutline==null||p.PlacementOutline.Length>=3&&Array.TrueForAll(p.PlacementOutline,Coordinate));
 static bool Route(PlanRoute r)=>r!=null&&Finite(r.Width)&&Points(r.Points)&&r.Curves!=null&&
  r.Curves.TrueForAll(c=>c!=null&&Coordinate(c.A)&&Coordinate(c.B)&&Coordinate(c.C)&&Coordinate(c.D))&&
  r.CornerRadii!=null&&r.CornerRadii.TrueForAll(Finite);
 static bool Usable(Plan p)=>p!=null&&Points(p.Boundary)&&Coordinate(p.Origin)&&Coordinate(p.Forward)&&Coordinate(p.Right)&&
  Finite(p.Area)&&Finite(p.Far)&&p.Shortfall!=null&&p.Shortfall.Length>0&&Array.TrueForAll(p.Shortfall,Finite)&&
  p.Parcels!=null&&p.Parcels.TrueForAll(Lot)&&p.Routes!=null&&p.Routes.TrueForAll(Route)&&
  p.ConstructionRoutes!=null&&p.ConstructionRoutes.TrueForAll(Route)&&
  p.TowerGrassOutlines!=null&&p.TowerGrassOutlines.TrueForAll(Points)&&p.TowerEntryOutlines!=null&&p.TowerEntryOutlines.TrueForAll(Points);
 static bool ValidEdit(PlanEditData item)=>item?.Version==1&&Finite(item.Elevation)&&item.Boundary!=null&&Layout.Valid(item.Boundary)&&
  Points(item.Entrances)&&Usable(item.Draft)&&(item.Ramps==null||item.Ramps.TrueForAll(Lot))&&
  (item.Roads==null||item.Roads.TrueForAll(r=>Points(r?.Points)))&&
  (item.VillaConnections==null||item.VillaConnections.TrueForAll(c=>c!=null&&Coordinate(c.Boundary)&&Coordinate(c.Road)&&Coordinate(c.Tangent)&&Points(c.Arms)))&&
  (item.Zones==null||item.Zones.TrueForAll(z=>Points(z?.Points)))&&(item.AppliedPlans==null||item.AppliedPlans.TrueForAll(Usable));
 internal static bool Readable(PlanEditData d)=>ValidEdit(d)&&(d.Pending==null||ValidEdit(d.Pending));
 public PlanEditData Pending;public List<Plan> AppliedPlans;
 public string Name;
 public List<VillaConnection> VillaConnections=new List<VillaConnection>();public int EditingNumber=-1;
 public int Version=1;public List<Point> Boundary,Entrances;public List<ManualZone> Zones;public List<Parcel> Ramps;
 public Plan Draft;public string[] Selected;public float Elevation;public bool NativeCommitted;
 public List<ManualRoad> Roads=new List<ManualRoad>();
 public Dictionary<string,object> Settings;
}
// Independently readable fields needed by the list, hit testing and ownership checks.
public sealed class PlanEditSummary {
 public string Name;public bool NativeCommitted,Pending;public int? Buildings,Parking;
 public List<Point> Boundary;public List<ManualZone> Exclusions;
 public static PlanEditSummary From(PlanEditData d)=>d==null?null:new PlanEditSummary{
  Name=d.Name,NativeCommitted=d.NativeCommitted,Pending=d.Pending!=null,Boundary=d.Boundary,
  Exclusions=d.Zones?.Where(z=>z.Kind==5).ToList(),
  Buildings=d.AppliedPlans?.Sum(p=>p.Parcels.Count(r=>r.Kind==0)),
  Parking=d.AppliedPlans?.Sum(p=>p.Parcels.Sum(r=>r.ParkingSpaces))??d.Draft?.Parcels.Sum(r=>r.ParkingSpaces)};
}
// The negative version tag cannot be a legacy JSON byte. Pack four octets per
// existing ECS buffer word, preserving the registered city component layout.
public static class PlanArchive {
 public const int Tag=-180,Limit=5_120_000;
 const int CompoundTag=-184;
 public static bool IsArchive(int tag)=>tag==Tag||tag==CompoundTag;
 public static void CheckSize(int bytes){
  if(bytes>Limit)throw new PlanLimitException("AP.LimitEditBytes",bytes,Limit);
 }
 static int Words(int bytes)=>bytes/4+(bytes%4==0?0:1);
 static void Pack(int[] words,int start,byte[] bytes){
  for(int i=0;i<bytes.Length;i++)words[start+i/4]|=bytes[i]<<((i%4)*8);
 }
 static byte[] Unpack(Func<int,int> word,int start,int length){
  var bytes=new byte[length];
  for(int i=0;i<length;i+=4){
   int value=word(start+i/4);
   for(int j=0;j<4&&i+j<length;j++)bytes[i+j]=(byte)(value>>(8*j));
  }
  return bytes;
 }
 public static int[] Encode(PlanEditData data,byte[] json){
  CheckSize(json.Length);return EncodeCompound(data,json);
 }
 // Direct checkpoints stream into gzip. The byte[] path preserves original
 // legacy bytes during migration, including fields unknown to this build.
 public static int[] EncodeCompound(PlanEditData data)=>EncodeCompound(data,null);
 static int PayloadSize(byte[] packed){
  int k=packed.Length-4;
  if(k<14)throw new System.IO.InvalidDataException();
  return packed[k]|packed[k+1]<<8|packed[k+2]<<16|packed[k+3]<<24;
 }
 public static int[] EncodeCompound(PlanEditData data,byte[] json){
  var header=Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(PlanEditSummary.From(data),PlanEditCodec.Settings));
  byte[] compressed;
  using(var output=new System.IO.MemoryStream()){
   using(var stream=new System.IO.Compression.GZipStream(output,System.IO.Compression.CompressionMode.Compress,true)){
    if(json==null)PlanEditCodec.Write(stream,data);else stream.Write(json,0,json.Length);
   }
   compressed=output.ToArray();
  }
  int length=json?.Length??PayloadSize(compressed);
  if(length<=0)throw new System.IO.InvalidDataException();
  var words=new int[4+Words(header.Length)+Words(compressed.Length)];
  words[0]=length>Limit||header.Length>Limit||compressed.Length>Limit+4096?CompoundTag:Tag;words[1]=header.Length;words[2]=compressed.Length;words[3]=length;
  Pack(words,4,header);Pack(words,4+Words(header.Length),compressed);return words;
 }
 static void Validate(Func<int,int> word,int count){
  if(count<4||!IsArchive(word(0))||word(1)<=0||word(2)<=0||word(3)<=0||
     count!=4L+Words(word(1))+Words(word(2)))throw new System.IO.InvalidDataException();
  if(word(0)==Tag&&(word(1)>Limit||word(2)>Limit+4096||word(3)>Limit))throw new System.IO.InvalidDataException();
 }
 public static PlanEditSummary Header(Func<int,int> word,int count){
  Validate(word,count);
  return JsonConvert.DeserializeObject<PlanEditSummary>(Encoding.UTF8.GetString(Unpack(word,4,word(1))),PlanEditCodec.Settings);
 }
 public static PlanEditData Read(Func<int,int> word,int count){
  Validate(word,count);int expected=word(3);
  // Some runtimes return the full output even if the gzip trailer is truncated.
  var packed=Unpack(word,4+Words(word(1)),word(2));
  if(PayloadSize(packed)!=expected)throw new System.IO.InvalidDataException();
  using(var input=new System.IO.MemoryStream(packed))
  using(var stream=new System.IO.Compression.GZipStream(input,System.IO.Compression.CompressionMode.Decompress)){
   // Grow from actual output for large city records. An invalid length in a save
   // must never allocate that many bytes before the gzip data is checked.
   using(var output=new System.IO.MemoryStream(expected<=Limit?expected:0)){
    var chunk=new byte[Math.Min(8192,expected)];
    int n;
    while((n=stream.Read(chunk,0,chunk.Length))>0){
     if(output.Length+n>expected)throw new System.IO.InvalidDataException();
     output.Write(chunk,0,n);
    }
    if(output.Length!=expected)throw new System.IO.InvalidDataException();
    return PlanEditCodec.Decode(output.GetBuffer(),expected);
   }
  }
 }
}
sealed class PlanFieldContract:DefaultContractResolver {
 protected override List<MemberInfo> GetSerializableMembers(Type t)=>base.GetSerializableMembers(t).Where(m=>m is FieldInfo).ToList();
}
public static class PlanEditCodec {
 internal static bool PlanSetting(string key,Type type){
  if(key.StartsWith("Snap",StringComparison.Ordinal)||key.StartsWith("Show",StringComparison.Ordinal)||
     key.EndsWith("Version",StringComparison.Ordinal)||key.EndsWith("Opacity",StringComparison.Ordinal)||
     key=="ViewDistance"||key=="CloseDistance"||key=="AutoCalculate"||key=="DebugLogging")return false;
  return type.IsPrimitive||type==typeof(string)&&(key=="TowerRulesJson"||key=="TowerParkingAsset"||
   key=="TowerSurface"||key=="TowerEntranceSurface"||key=="TreeSpeciesJson"||
   key=="VillaAisleNetwork"||key=="VillaMainNetwork"||key=="MainNetwork"||key=="AisleNetwork"||key=="WalkNetwork");
 }
 public static readonly JsonSerializerSettings Settings=new JsonSerializerSettings{ContractResolver=new PlanFieldContract(),MaxDepth=64};
 static readonly Encoding Utf8=new UTF8Encoding(false,true);
 internal static void Write(System.IO.Stream stream,PlanEditData data){
  using(var writer=new System.IO.StreamWriter(stream,Utf8,4096,true))
  using(var json=new JsonTextWriter(writer))JsonSerializer.CreateDefault(Settings).Serialize(json,data);
 }
 public static byte[] Encode(PlanEditData data){
  using(var bytes=new System.IO.MemoryStream()){
   Write(bytes,data);
   return bytes.ToArray();
  }
 }
 public static PlanEditData Decode(byte[] bytes)=>Decode(bytes,bytes.Length);
 public static PlanEditData Decode(byte[] bytes,int length){
  using(var input=new System.IO.MemoryStream(bytes,0,length,false))
  using(var reader=new System.IO.StreamReader(input,Utf8,false,4096))
  using(var json=new JsonTextReader(reader)){
   var serializer=JsonSerializer.CreateDefault(Settings);
   serializer.CheckAdditionalContent=true;
   return serializer.Deserialize<PlanEditData>(json);
  }
 }
}
}
