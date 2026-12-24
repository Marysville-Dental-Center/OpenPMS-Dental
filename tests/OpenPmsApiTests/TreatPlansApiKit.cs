// MA-ROUTE-TP (docs/specs/api-treatment-plans.md, section 11): what the treatment plans area's tests share: a session to the fake API with the area routed, plans
// and rows served as the API serves them, and signing as the service does it (its crates/core/src/tpsig.rs at 5b826db, written here again in C#). No database
// exists in this suite, so a routed writer that touches one fails. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.TreatPlansArea;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	public sealed class TreatPlansApiKit:IDisposable {
		public const long PLAN=61;
		private readonly ApiTransport _transport;
		private readonly PrefsFilled _prefsFilled=new PrefsFilled();
		///<summary>The thread's own: the first control a test makes puts Windows Forms' in its place, which the next test on the thread must not inherit.</summary>
		private readonly SynchronizationContext? _synchronizationContext=SynchronizationContext.Current;
		public FakeApiServer Server { get; }
		public FakeSetupListsApi Api { get; }=new FakeSetupListsApi();
		public List<string> ListLog { get; }=new List<string>();
		///<summary>How often this computer read its cache of multi-visit groups again.</summary>
		public int CountMultiVisitsRefreshed { get; private set; }
		///<summary>The rows of the saved plan, for its signature's key.</summary>
		public List<B.ProcTP> ListRows { get; set; }=new List<B.ProcTP>();

		public TreatPlansApiKit() {
			Server=ApiTestKit.StartServer();
			Server.SetupLists=Api;
			_transport=ApiTestKit.CreateTransport(Server.Address,ListLog);
			ApiSession apiSession=ApiSession.Open(_transport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1",null);
			ApiRows.FuncGetSessionOverride=() => apiSession;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.TreatmentPlans;
			ProcedureSaves.ActionRefreshMultiVisitsOverride=() => CountMultiVisitsRefreshed++;
			B.Security.CurUser=new B.Userod { UserNum=7,UserName="Example" };
			Server.ClearRequests();
		}

		public void Dispose() {
			SynchronizationContext.SetSynchronizationContext(_synchronizationContext);
			B.Security.CurUser=null;
			ProcedureSaves.ActionRefreshMultiVisitsOverride=null;
			ApiRouting.FuncIsRoutedOverride=null;
			ApiRows.FuncGetSessionOverride=null;
			_prefsFilled.Dispose();
			_transport.Dispose();
			Server.Dispose();
		}

		#region Plans
		public static string PathOf(long treatPlanNum) {
			return "/treatplans/"+treatPlanNum.ToString(CultureInfo.InvariantCulture);
		}

		///<summary>A plan as the program reads one: no text is null.</summary>
		public static B.TreatPlan MakePlan(B.TreatPlanStatus treatPlanStatus,Action<B.TreatPlan>? action=null) {
			B.TreatPlan treatPlan=new B.TreatPlan { TreatPlanNum=PLAN,PatNum=5,TPStatus=treatPlanStatus,Heading="Option A",Note="Two crowns.\r\nSecond line.",Signature="",
				SignaturePractice="",SignatureText="",SignaturePracticeText="",DateTP=treatPlanStatus==B.TreatPlanStatus.Saved ? new DateTime(2026,12,1) : DateTime.MinValue,
				UserNumPresenter=treatPlanStatus==B.TreatPlanStatus.Saved ? 7 : 0 };
			action?.Invoke(treatPlan);
			return treatPlan;
		}

		///<summary>The plan stored, and the window's copy of it.</summary>
		public (B.TreatPlan treatPlan,B.TreatPlan treatPlanOld) Open(B.TreatPlanStatus treatPlanStatus,Action<B.TreatPlan>? action=null) {
			B.TreatPlan treatPlanOld=MakePlan(treatPlanStatus,action);
			Store(treatPlanOld);
			return (treatPlanOld.Copy(),treatPlanOld);
		}

		public void Store(B.TreatPlan treatPlan) {
			Api.Documents[PathOf(treatPlan.TreatPlanNum)]=ApiRowValues.ToJson(ApiRowTables.Get<B.TreatPlan>(),treatPlan);
		}

		public void Change(string column,JsonNode? value) {
			Api.Documents[PathOf(PLAN)][column]=value;
		}

		public B.TreatPlan GetStored(long treatPlanNum=PLAN) {
			return TreatPlanCalls.ToPlan(Api.Documents[PathOf(treatPlanNum)],ApiRowTables.Get<B.TreatPlan>().Get!);
		}

		///<summary>Serves an operation on a plan: the columns sent are stored, and what action does beside them.</summary>
		public void ServePlan(ApiOperation apiOperation,Action<FakeSetupListsApi.Call,JsonObject>? action=null,Action<JsonObject>? actionAnswer=null) {
			Api.Serve(apiOperation,call => {
				JsonObject jsonObject=Api.Documents["/treatplans/"+call.Values[0]].DeepClone().AsObject();
				foreach(KeyValuePair<string,JsonNode?> keyValuePair in call.Body.Where(x => jsonObject.ContainsKey(x.Key))) {
					jsonObject[keyValuePair.Key]=keyValuePair.Value?.DeepClone();
				}
				action?.Invoke(call,jsonObject);
				Api.Documents["/treatplans/"+call.Values[0]]=jsonObject;
				JsonObject jsonObjectAnswer=jsonObject.DeepClone().AsObject();
				actionAnswer?.Invoke(jsonObjectAnswer);
				return jsonObjectAnswer;
			},call => "/treatplans/"+call.Values[0]);
		}

		///<summary>Serves an operation that makes a plan: from what it is made (action), under a new number.</summary>
		public void ServeNewPlan(ApiOperation apiOperation,B.TreatPlanStatus treatPlanStatus,Action<FakeSetupListsApi.Call,JsonObject> action) {
			Api.Serve(apiOperation,call => {
				long key=Api.NextKey();
				JsonObject jsonObject=ApiRowValues.ToJson(ApiRowTables.Get<B.TreatPlan>(),MakePlan(treatPlanStatus,x => x.TreatPlanNum=key));
				action(call,jsonObject);
				Api.Documents[PathOf(key)]=jsonObject;
				return jsonObject.DeepClone();
			});
		}

		public void ServeInStep(ApiOperation apiOperation,bool isChanged) {
			Api.Serve(apiOperation,call => new JsonObject { ["Changed"]=isChanged,["ActiveTreatPlanNum"]=PLAN,["UnassignedTreatPlanNum"]=null });
		}
		#endregion Plans

		#region Signing, as the service does it
		///<summary>What the patient's choice and the copy left undone in the next signing.</summary>
		public string? ChoiceProblem { get; set; }
		public string? ArchiveProblem { get; set; }
		///<summary>The two signers' headers of each signing.</summary>
		public List<(string signer,string signer2)> ListSignersSeen { get; }=new List<(string,string)>();
		public static readonly DateTime DateSignedNow=new DateTime(2026,12,23,9,30,0);

		public void ServeSign() {
			ServePlan(ApiOperations.SignTreatPlan,(call,jsonObject) => {
				B.TreatPlan treatPlan=TreatPlanCalls.ToPlan(jsonObject,ApiOperations.SignTreatPlan);
				string keyDataOld=KeyData(treatPlan,ListRows);
				RecordedRequest recordedRequest=Server.GetRequests().Last();
				ListSignersSeen.Add((recordedRequest.GetHeader("Openpms-Signer"),recordedRequest.GetHeader("Openpms-Signer2")));
				if(call.Body["ExpectedKeyText"] is JsonNode jsonNodeKey && (string?)jsonNodeKey!=Convert.ToBase64String(CipherKey(keyDataOld))) {
					throw new FakeSetupListsApi.Refusal(409,"plan_changed","The plan is not as it was read",
						x => x["detail"]="This treatment plan was changed by someone else while it was open here, so it was not signed.");
				}
				JsonObject? patient=call.Body["Patient"] as JsonObject;
				JsonObject? practice=call.Body["Practice"] as JsonObject;
				string signature=treatPlan.Signature;
				string signaturePractice=treatPlan.SignaturePractice;
				treatPlan.SignatureText=(string?)patient?["SignatureText"]??treatPlan.SignatureText;
				treatPlan.SignaturePracticeText=(string?)practice?["SignatureText"]??treatPlan.SignaturePracticeText;
				string keyDataNew=KeyData(treatPlan,ListRows);
				jsonObject["SignatureText"]=treatPlan.SignatureText;
				jsonObject["SignaturePracticeText"]=treatPlan.SignaturePracticeText;
				jsonObject["Signature"]=Seal(patient,signature,keyDataOld,keyDataNew);
				jsonObject["SignaturePractice"]=Seal(practice,signaturePractice,keyDataOld,keyDataNew);
				SetDate(jsonObject,"DateTSigned",patient,(string)jsonObject["Signature"]!);
				SetDate(jsonObject,"DateTPracticeSigned",practice,(string)jsonObject["SignaturePractice"]!);
				jsonObject["SigIsTopaz"]=patient?["Topaz"]!=null || practice?["Topaz"]!=null;
				if(call.Body["NoCopy"]!=null) {
					if(call.Body["Pdf"]!=null || (patient==null && practice==null)) {
						throw new FakeSetupListsApi.Refusal(400,"validation_failed","NoCopy is only with a box, and not with Pdf");
					}
				}
				else if(call.Body["Pdf"]!=null || (string)jsonObject["Signature"]!!="" || (string)jsonObject["SignaturePractice"]!!="") {//its own drawing
					jsonObject["DocNum"]=Api.NextKey();
				}
			},jsonObject => {//what the signature did beside
				jsonObject["ArchiveProblem"]=ArchiveProblem;
				jsonObject["ChoiceProblem"]=ChoiceProblem;
				jsonObject["DeclinedTreatPlanNums"]=new JsonArray(62L);
				jsonObject["ChangedTreatPlanNums"]=new JsonArray();
				jsonObject["ActiveTreatPlanNum"]=ChoiceProblem==null ? 63L : (long?)null;
			});
		}

		private static void SetDate(JsonObject jsonObject,string column,JsonObject? box,string signature) {
			if(box!=null && (box["Strokes"]!=null || box["Digital"]!=null || (box["Topaz"]!=null && box["Topaz"]!["StoredAgain"]==null) || box["Clear"]!=null)) {
				jsonObject[column]=signature=="" ? null
					: JsonValue.Create(OpenPmsDentalBusiness.Api.Email.ApiEmail.ToDateTimeOffset(DateSignedNow)!.Value.ToString("yyyy-MM-dd'T'HH:mm:sszzz",CultureInfo.InvariantCulture));
			}
		}

		private static string Seal(JsonObject? box,string stored,string keyDataOld,string keyDataNew) {
			if(box?["Clear"]!=null) {
				return "";
			}
			if(box?["Topaz"] is JsonObject jsonObjectTopaz) {
				if(jsonObjectTopaz["StoredAgain"]!=null && !SignatureBoxWrapper.IsTopazShaped(stored)) {
					throw new FakeSetupListsApi.Refusal(400,"validation_failed","The box has no signature of a signature pad");
				}
				if((string?)jsonObjectTopaz["KeyText"]!=Convert.ToBase64String(CipherKey(keyDataNew))) {
					throw new FakeSetupListsApi.Refusal(409,"plan_changed","The plan is not as it was read");
				}
				return (string)jsonObjectTopaz["Signature"]!;
			}
			if(box?["Digital"]!=null) {
				return Encrypt(CipherKey(keyDataNew),Electronic("Digitally Signed by Example (UserNum:7)\r\nDate Signed: "
					+box["DigitalAt"]!.GetValue<string>()));
			}
			if(box?["Strokes"] is JsonArray jsonArray) {
				return Encrypt(CipherKey(keyDataNew),Points(jsonArray,(double)box["BoxWidth"]!,(double)box["BoxHeight"]!));
			}
			return stored=="" || keyDataOld==keyDataNew ? stored : Encrypt(CipherKey(keyDataNew),Decrypt(CipherKey(keyDataOld),stored));
		}

		///<summary>tpsig::key_data.</summary>
		public static string KeyData(B.TreatPlan treatPlan,List<B.ProcTP> listRows) {
			return treatPlan.Note+treatPlan.DateTP.ToString("yyyyMMdd",CultureInfo.InvariantCulture)+treatPlan.SignatureText+treatPlan.SignaturePracticeText
				+string.Concat(listRows.Select(x => x.Descript+x.PatAmt.ToString("0.00",CultureInfo.InvariantCulture).Replace("-0.00","0.00")));
		}

		///<summary>tpsig::cipher_key.</summary>
		public static byte[] CipherKey(string keyData) {
			return MD5.HashData(Encoding.UTF8.GetBytes(keyData)).Select(x => x<0x80 ? x : (byte)'?').ToArray();
		}

		public static string Encrypt(byte[] key,string points) {
			using Aes aes=Aes.Create();
			aes.Key=key;
			return Convert.ToBase64String(aes.EncryptCbc(Encoding.UTF8.GetBytes(points),new byte[16]));
		}

		public static string Decrypt(byte[] key,string signature) {
			using Aes aes=Aes.Create();
			aes.Key=key;
			return Encoding.UTF8.GetString(aes.DecryptCbc(Convert.FromBase64String(signature),new byte[16]));
		}

		///<summary>tpsig::electronic.</summary>
		internal static string Electronic(string text) {
			byte[] arrayBytes=Encoding.UTF8.GetBytes(text);
			return "-2147483648,-2147483648;-2147483648,-2147483648;"+string.Join(";",arrayBytes.Chunk(2).Select(x => x[0]+","+(x.Length>1 ? x[1] : int.MinValue)));
		}

		///<summary>tpsig::points: scaled into 331 by 79, whole numbers, 0,0 after each stroke.</summary>
		internal static string Points(JsonArray jsonArrayStrokes,double width,double height) {
			double factor=Math.Min(331/width,79/height);
			List<string> listPoints=new List<string>();
			foreach(JsonNode? stroke in jsonArrayStrokes) {
				foreach(JsonNode? point in stroke!.AsArray()) {
					double x=Math.Floor(Math.Min((double)point![0]!*factor,330));
					double y=Math.Floor(Math.Min((double)point[1]!*factor,78));
					listPoints.Add((x==0 && y==0 ? 1 : x)+","+y);
				}
				listPoints.Add("0,0");
			}
			return string.Join(";",listPoints);
		}
		#endregion Signing, as the service does it

		#region The program's window
		///<summary>Whether the program's own box, as Sign TP and the printed sheet fill it, shows the signature as valid.</summary>
		public static bool IsValidInTheProgram(B.TreatPlan treatPlan,List<B.ProcTP> listRows,string signature) {
			using SignatureBoxWrapper signatureBoxWrapper=new SignatureBoxWrapper { SignatureMode=SignatureBoxWrapper.SigMode.TreatPlan };
			B.TreatPlanSigning.FillSignature(signatureBoxWrapper,false,treatPlan,listRows,signature);
			return signatureBoxWrapper.IsValid && !signatureBoxWrapper.SigIsBlank;
		}
		#endregion The program's window

		public List<string> TakeRequests() {
			List<string> listRequests=Server.GetRequests().Select(x => x.Method+" "+x.PathAndQuery.Substring("/api/v1".Length)).ToList();
			Server.ClearRequests();
			return listRequests;
		}

		public void AssertRequests(params string[] arrayRequests) {
			CollectionAssert.AreEqual(arrayRequests,TakeRequests());
		}

		public JsonObject GetBody() {
			return JsonNode.Parse(Server.GetRequests().Last(x => x.Body!="").Body)!.AsObject();
		}
	}
}
