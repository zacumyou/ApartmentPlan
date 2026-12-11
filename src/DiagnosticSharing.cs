using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Game.SceneFlow;
using Game.UI;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
namespace ApartmentPlan {
public partial class PlanSystem {
 static readonly HashSet<string> SharedMetricKeys=new HashSet<string>{"DeleteObjects","ForeignObjects","MissingObjects","Errors","CarJunctions","Buildings","Frontage","Bays","ParkingLinks","PedestrianWarnings","Power","Water","Sewage","PowerDemand","PowerSupplied","WaterDemand","WaterSupplied","Trees","RoadCandidates","AisleCandidates","Edges","DiagnosticVersion","FailureStage","FailureFlags","ExpectedBuildings","ExpectedTrees","ExpectedPavement","ExpectedBays","Pavement","AttachedBays","BlockedDeletions","NetworkReplacements","NativeErrorEntities","NativeErrorCode","AttachmentPass","SurfacePass","FrontageMissing","EvidenceTotal","EvidenceOmitted","ValidationCompleted","PreviewTempCount","ReplacementRoots","SubmittedCourses","SubmittedConnections"};
 internal Dictionary<string,int> NativeFailureSnapshot;
 internal readonly List<Dictionary<string,int>> FrontageEvidence=new List<Dictionary<string,int>>();
 internal List<Dictionary<string,int>> NativeFailureEvidence;
 internal int FrontageMissing;
 internal readonly List<Dictionary<string,int>> EntranceEvidence=new List<Dictionary<string,int>>();
 internal readonly List<Dictionary<string,int>> CurveEvidence=new List<Dictionary<string,int>>();
 const string ReportEndpoint="https://chosho.mycafe24.com/ap-report/submit.php";
 string diagnosticShareStatus="AP.ShareDiagnostics",pendingReport;
 bool diagnosticShareDialog,diagnosticShareDisposed;
 int diagnosticShareGeneration,diagnosticTaskGeneration;
 Task<string> diagnosticShareTask;
 CancellationTokenSource diagnosticShareCancel;
 DateTime diagnosticShareNext;
 // Explicit field allowlist: never send clipboard reports, trace text, paths or save data.
 Dictionary<string,int> SharedPlanning(){var mode=Tower?2:Villa?1:0;var d=lastPlanning!=null&&lastPlanning.TryGetValue("planMode",out int m)&&m==mode?new Dictionary<string,int>(lastPlanning):new Dictionary<string,int>{{"version",1},{"planMode",mode},{"outcome",0}};return d;}
 string CreateSharedDiagnostic(){
  var metrics=Status=="AP.NativeBlocked"&&NativeFailureSnapshot!=null?NativeFailureSnapshot:HasCurrentNativeReport?World.GetExistingSystemManaged<ConstructionTool>()?.Metrics:null;
  if(Status=="AP.FrontageRecalculate")metrics=new Dictionary<string,int>{{"DiagnosticVersion",2},{"FrontageMissing",FrontageMissing}};
  if(Status=="AP.ManualRoadFit")metrics=new Dictionary<string,int>{{"DiagnosticVersion",2},{"EvidenceTotal",ManualRoadEvidence.Count},{"EvidenceOmitted",0}};
  if(Status=="AP.CurveFit")metrics=new Dictionary<string,int>{{"DiagnosticVersion",2},{"EvidenceTotal",CurveEvidence.Count},{"EvidenceOmitted",0}};
  if(Status=="AP.EntranceFit")metrics=new Dictionary<string,int>{{"DiagnosticVersion",2},{"EvidenceTotal",EntranceEvidence.Count},{"EvidenceOmitted",0}};
  var evidence=Status=="AP.EntranceFit"?EntranceEvidence:Status=="AP.CurveFit"?CurveEvidence:Status=="AP.ManualRoadFit"?ManualRoadEvidence:Status=="AP.FrontageRecalculate"?FrontageEvidence:Status=="AP.NativeBlocked"?NativeFailureEvidence:null;
  if(Status=="AP.RoadPackMissing"||Status=="AP.RoadAssetsInvalid"){
   evidence=World.GetExistingSystemManaged<InvisibleRoadPrefabs>()?.SharedEvidence()??new List<Dictionary<string,int>>();
   metrics=new Dictionary<string,int>{{"DiagnosticVersion",2},{"EvidenceTotal",evidence.Count},{"EvidenceOmitted",0}};
  }
  // A saved-shape limit is not the last construction result. Share the actual
  // rejected quantity and limit rather than stale native preview metrics.
  if(Status.StartsWith("AP.Limit",StringComparison.Ordinal)){
   evidence=new List<Dictionary<string,int>>();
   if(Status==limitStatus)evidence.Add(new Dictionary<string,int>{{"reason",90},{"ordinal",0},{"connected",(int)Math.Min(int.MaxValue,Math.Max(0,Math.Ceiling(limitCurrent)))},{"edges",(int)Math.Min(int.MaxValue,Math.Max(0,Math.Ceiling(limitMaximum)))}});
   metrics=new Dictionary<string,int>{{"DiagnosticVersion",2},{"EvidenceTotal",evidence.Count},{"EvidenceOmitted",0}};
  }
  if(evidence==null&&Status!="AP.NativeBlocked"&&Draft!=null&&(Draft.RequiredAccessFailures>0||Draft.ParkingAccessFailures>0)){
   evidence=PlanDiagnostics.Evidence(Draft,out int total);
   metrics=new Dictionary<string,int>{{"DiagnosticVersion",2},{"EvidenceTotal",total},{"EvidenceOmitted",Math.Max(0,total-evidence.Count)}};
  }
  var counts=new Dictionary<string,int>{
   {"boundaryPoints",Boundary.Count},{"entrances",Entrances.Count},{"selectedAssets",Selected.Count},
   {"buildings",Draft?.Parcels.Count(p=>p.Kind==0)??0},{"parking",Draft?.Parcels.Sum(p=>p.ParkingSpaces)??0},
   {"accessFailures",Draft?.RequiredAccessFailures??0},{"parkingFailures",Draft?.ParkingAccessFailures??0}};
  return JsonConvert.SerializeObject(new{
   schema=1,consent="ap-diagnostics-v1",reportId=Guid.NewGuid().ToString("D"),
   modVersion=typeof(Mod).Assembly.GetName().Version.ToString(),
   gameVersion=SafeReportCode(UnityEngine.Application.version),status=SafeReportCode(Status),mode=SafeReportCode(Mode),
   layoutPending=LayoutPending,layoutOutdated=LayoutOutdated,buildingPattern=Mod.Options.BuildingPattern,
   planning=SharedPlanning(),failureDetails=(evidence??new List<Dictionary<string,int>>()).Take(24).ToArray(),counts,nativeMetrics=(metrics??new Dictionary<string,int>()).Where(p=>SharedMetricKeys.Contains(p.Key)).Take(64).ToDictionary(p=>p.Key,p=>p.Value)
  });
 }
 static string SafeReportCode(string value)=>value!=null&&Regex.IsMatch(value,@"\A[A-Za-z0-9][A-Za-z0-9_.-]{0,95}\z")?value:"unknown";
 void ConfirmDiagnosticSharing(){
  if(diagnosticShareDisposed||diagnosticShareDialog||diagnosticShareTask!=null)return;
  if(DateTime.UtcNow<diagnosticShareNext){diagnosticShareStatus="AP.ShareWait";Revision++;return;}
  pendingReport=CreateSharedDiagnostic();int generation=++diagnosticShareGeneration;
  diagnosticShareDialog=true;Revision++;
  try{GameManager.instance.userInterface.appBindings.ShowConfirmationDialog(new ConfirmationDialog("AP.ShareTitle","AP.ShareConsent","AP.ShareAgree","AP.ShareCancel"),answer=>{
   if(diagnosticShareDisposed||generation!=diagnosticShareGeneration)return;
   Request("shareDiagnosticsAnswer",generation+"|"+answer);
  });}catch{diagnosticShareDialog=false;pendingReport=null;diagnosticShareStatus="AP.ShareFailed";Revision++;}
 }
 void ApplyDiagnosticSharingAnswer(string value){
  var parts=value.Split('|');
  if(parts.Length!=2||!int.TryParse(parts[0],out int generation)||generation!=diagnosticShareGeneration||!diagnosticShareDialog)return;
  diagnosticShareDialog=false;var payload=pendingReport;pendingReport=null;
  if(parts[1]!="0"||payload==null){Revision++;return;}
  diagnosticShareNext=DateTime.UtcNow.AddSeconds(60);diagnosticShareStatus="AP.ShareSending";
  diagnosticShareCancel=new CancellationTokenSource();
  diagnosticTaskGeneration=generation;diagnosticShareTask=SendDiagnostic(payload,diagnosticShareCancel.Token);Revision++;
 }
 static async Task<string> SendDiagnostic(string payload,CancellationToken token){
  try{
   using(var handler=new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false,UseDefaultCredentials=false})
   using(var client=new HttpClient(handler){Timeout=TimeSpan.FromSeconds(15),MaxResponseContentBufferSize=2048})
   using(var body=new StringContent(payload,Encoding.UTF8,"application/json")){
    using(var response=await client.PostAsync(ReportEndpoint,body,token).ConfigureAwait(false)){
     if((int)response.StatusCode==429)return "AP.ShareWait";
     if((int)response.StatusCode==404||(int)response.StatusCode==503)return "AP.ShareServerUnavailable";
     if(!response.IsSuccessStatusCode)return "AP.ShareFailed";
     var result=JObject.Parse(await response.Content.ReadAsStringAsync().ConfigureAwait(false));
     var sent=JObject.Parse(payload);
     return result.Value<bool?>("accepted")==true&&result.Value<string>("reportId")==sent.Value<string>("reportId")?"AP.ShareSent":"AP.ShareFailed";
    }
   }
  }catch{return "AP.ShareFailed";}
 }
 internal void ResetDiagnosticSharing(){
  diagnosticShareGeneration++;diagnosticShareDialog=false;pendingReport=null;diagnosticShareStatus="AP.ShareDiagnostics";
  diagnosticShareCancel?.Cancel();
 }
 void PollDiagnosticSharing(){
  if(diagnosticShareTask==null||!diagnosticShareTask.IsCompleted)return;
  if(diagnosticShareGeneration==diagnosticTaskGeneration)diagnosticShareStatus=diagnosticShareTask.Status==TaskStatus.RanToCompletion?diagnosticShareTask.Result:"AP.ShareFailed";
  diagnosticShareTask=null;diagnosticShareCancel?.Dispose();diagnosticShareCancel=null;Revision++;
 }
 protected override void OnDestroy(){
  CancelLayout();diagnosticShareDisposed=true;diagnosticShareGeneration++;pendingReport=null;
  diagnosticShareCancel?.Cancel();diagnosticShareCancel?.Dispose();base.OnDestroy();
 }
}
}
