// READS-RD6 (docs/port-notes/READS-RD6.md, part 2): Edit Claim Procedure read through the OpenPMS API, with a scratch database and the stand-in of the API: a row looks the same, read from either; opening is one
// question for what is shown and one for the estimate; what is typed is estimated without waiting, the newest counts, and Save waits for it. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using System.Windows.Forms;
using BPROCTests;
using CodeBase;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ClaimsArea;
using OpenPmsDentalBusiness.Api.Rows;
using ClaimProc=OpenPmsDentalBusiness.ClaimProc;
using ClaimProcEditData=OpenPmsDentalBusiness.Api.ClaimsArea.ClaimProcEditData;
using Crud=OpenPmsDentalBusiness.Crud;
using InsPlan=OpenPmsDentalBusiness.InsPlan;
using InsSub=OpenPmsDentalBusiness.InsSub;
using Patient=OpenPmsDentalBusiness.Patient;
using PatPlan=OpenPmsDentalBusiness.PatPlan;
using Procedure=OpenPmsDentalBusiness.Procedure;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ClaimProcEditReadTests {
		private static readonly string _dbName=ScratchDb.NewName();
		private static string? _skipReason;
		private static string _folderTemp="";
		private static ClaimEditDb _claimEditDb=null!;

		#region The practice
		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			if(!Prefs.DictIsNull()) {
				Prefs.ClearCache();//the tests without a database may have filled it with a few values
			}
			_folderTemp=Directory.CreateTempSubdirectory("OpmsClaimProcEdit").FullName;
			LocalWindowSizes.PathOverride=Path.Combine(_folderTemp,"WindowSizes.txt");//not this computer's own
			ScratchDb.Create(_dbName);
			Cache.Refresh(InvalidType.AllLocal);
			_claimEditDb=ClaimEditDb.Fill();
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			OpenPmsDentalBusiness.Api.PracticeClock.FuncGetPracticeTimeOverride=null;
			if(_skipReason==null) {
				ScratchDb.Drop(_dbName);
				LocalWindowSizes.PathOverride=null;
				Directory.Delete(_folderTemp,recursive:true);
			}
			Prefs.ClearCache();//the other tests of this assembly have no database
			Security.CurUser=null;
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
			ClaimWindowRig.UsePracticeTime();
		}

		private static List<ClaimProc> GetRows() {
			ScratchDb.Connect(_dbName);
			return Crud.ClaimProcCrud.SelectMany("SELECT * FROM claimproc WHERE PatNum="+_claimEditDb.Family.Anna.PatNum+" ORDER BY ClaimProcNum");
		}

		private static ClaimProc GetPaid() => GetRows().First(x => x.ClaimNum==_claimEditDb.ClaimNumSent && x.Status==ClaimProcStatus.Received && x.ProcNum!=0);

		private static ClaimProc GetNotReceived() => GetRows().First(x => x.ClaimNum==_claimEditDb.ClaimNumSent && x.Status==ClaimProcStatus.NotReceived);

		private static ClaimProc GetTotal() => GetRows().First(x => x.ClaimNum==_claimEditDb.ClaimNumSent && x.ProcNum==0);

		private static ClaimProc GetPreAuth() => GetRows().First(x => x.ClaimNum==_claimEditDb.ClaimNumPreAuth);

		private static ClaimProc GetEstimate() => GetRows().First(x => x.ClaimNum==0);
		#endregion The practice

		#region The rig
		///<summary>getClaimProcEditData and getNewClaimProcEditData.</summary>
		private sealed class ClaimProcEditPractice:ScreenPractice {
			private readonly JsonObject _jsonObject;

			public ClaimProcEditPractice(FakeApiServer fakeApiServer,JsonObject jsonObject):base(fakeApiServer) {
				_jsonObject=jsonObject;
			}

			protected override bool IsOfScreen(string path) => path.EndsWith("/EditData",StringComparison.Ordinal) || path.EndsWith("/NewEditData",StringComparison.Ordinal);

			protected override JsonObject? Make(string path,Dictionary<string,string> dictQuery,JsonObject? jsonObjectSaved) => _jsonObject.Count==0 ? null : (JsonObject)_jsonObject.DeepClone();
		}

		///<summary>As the database has it now, while the program still reads it there.</summary>
		private static JsonObject MakeAnswer(ClaimProc claimProc) {
			ClaimEditFacts? claimEditFacts=claimProc.ClaimNum==0 ? null : _claimEditDb.GetFacts(claimProc.ClaimNum);
			Patient anna=Patients.GetPat(claimProc.PatNum);
			List<PatPlan> listPatPlans=PatPlans.Refresh(anna.PatNum);
			List<InsSub> listInsSubs=listPatPlans.Select(x => x.InsSubNum).Append(claimProc.InsSubNum).Distinct().Select(x => InsSubs.GetOne(x)).ToList();
			List<InsPlan> listInsPlans=listInsSubs.Select(x => Crud.InsPlanCrud.SelectOne(x.PlanNum)).ToList();
			Procedure? procedure=claimProc.ProcNum==0 ? null : Procedures.GetOneProc(claimProc.ProcNum,false);
			JsonObject? jsonObjectFees=null;
			if(procedure!=null) {
				long feeSchedNum=FeeScheds.GetFeeSched(anna,listInsPlans,listPatPlans,listInsSubs,procedure.ProvNum);
				InsPlan insPlan=listInsPlans.First(x => x.PlanNum==claimProc.PlanNum);
				decimal allowed=InsPlans.GetAllowedForProc(procedure,claimProc,listInsPlans,new List<SubstitutionLink>(),null,new BlueBookEstimateData(listInsPlans,listInsSubs,listPatPlans,new List<Procedure> { procedure },
					new List<SubstitutionLink>()),null);
				long substCodeNum=ProcedureCodes.GetSubstituteCodeNum(ProcedureCodes.GetStringProcCode(procedure.CodeNum),procedure.ToothNum,insPlan.PlanNum,new List<SubstitutionLink>());
				jsonObjectFees=new JsonObject { ["FeeSched"]=feeSchedNum==0 ? (long?)null : feeSchedNum,["PpoFeeSched"]=null,["AllowedFeeSched"]=insPlan.AllowedFeeSched==0 ? (long?)null : insPlan.AllowedFeeSched,["SubstCodeNum"]=substCodeNum==procedure.CodeNum ? (long?)null : substCodeNum,
					["CarrierAllowed"]=allowed==-1 ? (decimal?)null : allowed };
			}
			JsonArray ToArray<T>(IEnumerable<T> rows) where T:TableBase => ScreenPractice.ToArray(rows.Select(x => ApiRowValues.ToJson(ApiRowTables.Get<T>(),x)));
			return new JsonObject {
				["ClaimProcNum"]=claimProc.ClaimProcNum,["PatNum"]=claimProc.PatNum,["Covers"]=new JsonArray(claimProc.PatNum),
				["Claim"]=claimEditFacts==null ? null : ApiRowValues.ToJson(ApiRowTables.Get<OpenPmsDentalBusiness.Claim>(),claimEditFacts.Claim),
				["Procedure"]=procedure==null ? null : ApiRowValues.ToJson(ApiRowTables.Get<Procedure>(),procedure),
				["OtherClaimProcsOfClaim"]=ToArray(claimEditFacts==null ? new List<ClaimProc>() : claimEditFacts.ClaimProcs.FindAll(x => x.ClaimProcNum!=claimProc.ClaimProcNum)),
				["People"]=ScreenPractice.ToArray(new[] { anna.PatNum }.Concat(listInsSubs.Select(x => x.Subscriber)).Distinct().Select(x => Crud.PatientCrud.SelectOne(x))
					.Select(x => ScreenPractice.ToNode(new ClaimWindowPerson { PatNum=x.PatNum,LName=x.LName,FName=x.FName,MiddleI=x.MiddleI,Preferred=x.Preferred }))),
				["Fees"]=jsonObjectFees,["PayPlans"]=new JsonArray(),["IsOrthoLinked"]=false,["InsBlueBookLogs"]=new JsonArray(),["NextInsBlueBookLog"]=null,["BlueBookText"]=null,
			};
		}

		private sealed class RowRig:ClaimWindowRig {
			public ClaimProcEditPractice? Practice;
			///<summary>Of the body of a preview: its row's estimate. Null: the row as it was sent.</summary>
			public Func<JsonObject,JsonObject>? FuncEstimate;
			public readonly List<JsonObject> ListPreviews=new List<JsonObject>();
			public volatile bool IsPreviewDown;
			///<summary>While set, the first answer waits for it, and no other.</summary>
			public ManualResetEventSlim? HoldFirstPreview;
			public readonly JsonObject Answer=new JsonObject();
			public FormClaimProc Window=null!;
			public readonly ClaimProc Row;

			public RowRig(ClaimProc claimProc,bool isApi):base(_dbName,isApi) {
				Row=claimProc;
				if(isApi) {
					Answer=MakeAnswer(claimProc);
					Route(x => Practice=new ClaimProcEditPractice(x,Answer));
					Func<RecordedRequest,FakeRawAnswer?>? funcRaw=Kit!.Server.FuncRaw;
					Kit.Server.FuncRaw=x => x.PathAndQuery.EndsWith("/claimprocs/Preview",StringComparison.Ordinal) ? MakePreview(x) : funcRaw!(x);
				}
				SignIn();
			}

			private FakeRawAnswer MakePreview(RecordedRequest recordedRequest) {
				JsonObject jsonObject=JsonNode.Parse(recordedRequest.Body)!.AsObject();
				int count;
				lock(ListPreviews) {
					ListPreviews.Add(jsonObject);
					count=ListPreviews.Count;
				}
				if(count==1) {
					HoldFirstPreview?.Wait(TimeSpan.FromSeconds(20));
				}
				if(IsPreviewDown) {
					return new FakeRawAnswer { Status=503,ContentType="application/problem+json",Body=Encoding.UTF8.GetBytes("{\"type\":\"about:blank\",\"title\":\"Not now.\",\"status\":503}") };
				}
				JsonObject jsonObjectRow=FuncEstimate?.Invoke(jsonObject)??(JsonObject)jsonObject["ClaimProcs"]![0]!.DeepClone();
				jsonObjectRow.Remove("ProcIndex");
				return new FakeRawAnswer { Status=200,Body=Encoding.UTF8.GetBytes(new JsonObject { ["Items"]=new JsonArray(new JsonObject { ["ProcIndex"]=0,["ProcNum"]=Row.ProcNum,["ClaimProcs"]=new JsonArray(jsonObjectRow) }) }
					.ToJsonString()) };
			}

			///<summary>listInsSubsOpener: what the window gets of the one that opens it; null: those of the patient's coverages.</summary>
			public void Open(bool doSaveToDb=false,List<InsSub>? listInsSubsOpener=null,bool areInsPlansOfClaim=false) {
				Patient anna=Patients.GetPat(Row.PatNum);
				List<PatPlan> listPatPlans=PatPlans.Refresh(anna.PatNum);
				List<InsSub> listInsSubs=listInsSubsOpener??listPatPlans.Select(x => InsSubs.GetOne(x.InsSubNum)).ToList();
				List<ClaimProcHist> listLoop=new List<ClaimProcHist>();
				Window=new FormClaimProc(Row,null,Patients.GetFamily(anna.PatNum),anna,listInsSubs.Select(x => Crud.InsPlanCrud.SelectOne(x.PlanNum)).ToList(),null,ref listLoop,listPatPlans,doSaveToDb,listInsSubs) {
					IsInClaim=Row.ClaimNum>0,IsLogTheApis=IsApi,IsOpenedFromProcEdit=Row.ClaimNum==0,AreInsPlansOfClaim=areInsPlansOfClaim };
				ShowAway(Window);
			}

			public void WaitShown() {
				if(IsApi) {
					WaitUntil(() => WindowRig.Get<bool>(Window,"_isFilled") && !WindowRig.Get<bool>(Window,"_isEstimateWaiting"),"the row and its estimate");
				}
				Pump(150);
			}

			public string TextOf(string name) => WindowRig.Get<Control>(Window,name).Text;

			///<summary>Types it and leaves the field.</summary>
			public void Type(string name,string text) {
				WindowRig.Get<Control>(Window,name).Text=text;
				WindowRig.Call(Window,"ComputeAmounts");
			}

			public int CountPreviews {
				get {
					lock(ListPreviews) {
						return ListPreviews.Count;
					}
				}
			}
		}

		///<summary>The estimate gives a claim's row that is not received its amount too; the window keeps the one it shows.</summary>
		private static JsonObject ToEstimate(ClaimProc claimProc) {
			ClaimProc claimProcEstimate=claimProc.Copy();
			if(claimProcEstimate.Status==ClaimProcStatus.NotReceived) {
				claimProcEstimate.InsPayEst=claimProcEstimate.InsEstTotal;
			}
			return ToJson(claimProcEstimate);
		}

		private static JsonObject ToJson(ClaimProc claimProc) => ApiRowValues.ToJson(ApiRowTables.Get<ClaimProc>(),claimProc);
		#endregion The rig

		#region Both ways
		///<summary>The subscriber is of another family. The claim's answer has the plan in any case; Edit Procedure's has those of the family. "(other fam):" stands when nobody of the family is covered by it.</summary>
		[TestMethod]
		[Timeout(240000)]
		public void APlanOfAnotherFamily_IsNamedAsThat_WhicheverWindowOpensTheRow() {
			ScratchDb.Connect(_dbName);
			ClaimProc claimProc=GetNotReceived();
			PatPlan patPlan=PatPlans.Refresh(claimProc.PatNum).Single(x => x.InsSubNum==claimProc.InsSubNum);
			string ReadText(bool isApi,bool isFromClaim) {
				string text="";
				WindowRig.Run(() => {
					ScratchDb.Connect(_dbName);
					List<InsSub> listInsSubs=InsSubs.RefreshForFam(Patients.GetFamily(claimProc.PatNum));
					if(isApi && isFromClaim) {
						listInsSubs=PatPlans.Refresh(claimProc.PatNum).Select(x => x.InsSubNum).Append(claimProc.InsSubNum).Distinct().Select(x => InsSubs.GetOne(x)).ToList();
					}
					using RowRig rowRig=new RowRig(GetNotReceived(),isApi);
					rowRig.Open(listInsSubsOpener:listInsSubs,areInsPlansOfClaim:isFromClaim);
					rowRig.WaitShown();
					text=rowRig.TextOf("textInsPlan");
				});
				return text;
			}
			string textCovered=ReadText(isApi:false,isFromClaim:true);
			Assert.IsFalse(textCovered.Contains("(other fam):",StringComparison.Ordinal),textCovered);
			DataCore.NonQ("DELETE FROM patplan WHERE PatPlanNum="+POut.Long(patPlan.PatPlanNum));
			try {
				foreach((bool isApi,bool isFromClaim) in new[] { (false,true),(true,true),(false,false),(true,false) }) {
					Assert.AreEqual("(other fam):"+textCovered,ReadText(isApi,isFromClaim),"Nobody is covered. API "+isApi+", from the claim "+isFromClaim);
				}
				Crud.PatPlanCrud.Insert(new PatPlan { PatNum=_claimEditDb.Family.Ben.PatNum,Ordinal=1,InsSubNum=patPlan.InsSubNum,PatID="" });
				foreach(bool isApi in new[] { false,true }) {
					Assert.AreEqual(textCovered,ReadText(isApi,isFromClaim:false),"The brother is covered. API "+isApi);
				}
			}
			finally {
				ScratchDb.Connect(_dbName);
				DataCore.NonQ("DELETE FROM patplan WHERE PatNum="+POut.Long(_claimEditDb.Family.Ben.PatNum));
				Crud.PatPlanCrud.Insert(patPlan,true);
			}
		}

		///<summary>Paid with a check, not received, by total, of a preauthorization, an estimate from Edit Procedure.</summary>
		[TestMethod]
		[Timeout(240000)]
		public void ARow_LooksTheSame_FromTheDatabase_AndFromTheApi() {
			WindowRig.Run(() => {
				foreach((string name,Func<ClaimProc> funcGet) in new (string,Func<ClaimProc>)[] { ("paid",GetPaid),("not received",GetNotReceived),("total",GetTotal),("preauthorization",GetPreAuth),("estimate",GetEstimate) }) {
					string text;
					Bitmap bitmap;
					ClaimProc claimProcEstimated;
					ClaimProc claimProcInitial;
					using(RowRig rowRigDb=new RowRig(funcGet(),isApi:false)) {
						rowRigDb.Open();
						rowRigDb.WaitShown();
						rowRigDb.Draw().Dispose();//the first picture of a process can differ from its own second one
						text=rowRigDb.GetText();
						bitmap=rowRigDb.Draw();
						claimProcEstimated=rowRigDb.Row.Copy();
						claimProcInitial=rowRigDb.Window.ClaimProcInitial;
					}
					using RowRig rowRig=new RowRig(funcGet(),isApi:true) { FuncEstimate=_ => ToEstimate(claimProcEstimated) };
					rowRig.Open();
					rowRig.WaitShown();
					rowRig.Draw().Dispose();
					//The box of the estimates that a claim's row does not show is filled from the estimate there, and from the amount shown here. Nobody sees it, and nothing reads it.
					string WithoutHidden(string value) => System.Text.RegularExpressions.Regex.Replace(value,"textPatPortion1: [0-9.]*    \\(hidden\\)","");
					Assert.AreEqual(WithoutHidden(text),WithoutHidden(rowRig.GetText()),name);
					using(Bitmap bitmapApi=rowRig.Draw()) {
						Assert.AreEqual("",ClaimWindowRig.Compare(bitmap,bitmapApi),name);
					}
					bitmap.Dispose();
					Assert.IsFalse(Crud.ClaimProcCrud.UpdateComparison(claimProcEstimated,rowRig.Row),name+": the row");
					Assert.IsFalse(Crud.ClaimProcCrud.UpdateComparison(claimProcInitial,rowRig.Window.ClaimProcInitial),name+": the row before anything is typed");
					if(name=="not received") {
						StringAssert.Contains(text,"textFee: 1100.00");
						StringAssert.Contains(text,"Fictional Dental");
					}
				}
			});
		}

		///<summary>What it shows and the estimate go out together; the window asks the database nothing. A row by total has no estimate.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void Opening_IsTwoCallsAtOnce_AndNoQuestionToTheDatabase() {
			WindowRig.Run(() => {
				foreach((ClaimProc claimProc,bool isEstimated) in new[] { (GetNotReceived(),true),(GetTotal(),false) }) {
					using RowRig rowRig=new RowRig(claimProc,isApi:true);
					rowRig.Open();//what is read once per start is read
					rowRig.WaitShown();
					FormClaimProc formClaimProcFirst=rowRig.Window;
					rowRig.TakeCalls();
					Patient anna=Patients.GetPat(claimProc.PatNum);
					List<PatPlan> listPatPlans=PatPlans.Refresh(anna.PatNum);
					List<InsSub> listInsSubs=listPatPlans.Select(x => InsSubs.GetOne(x.InsSubNum)).ToList();
					List<ClaimProcHist> listLoop=new List<ClaimProcHist>();
					rowRig.Window=new FormClaimProc(claimProc,null,Patients.GetFamily(anna.PatNum),anna,listInsSubs.Select(x => Crud.InsPlanCrud.SelectOne(x.PlanNum)).ToList(),null,ref listLoop,listPatPlans,false,listInsSubs)
						{ IsInClaim=true,StartPosition=FormStartPosition.Manual,Location=new Point(-6000,0),ShowInTaskbar=false };
					List<string> listCommands=ClaimWindowRig.Listen(() => {
						rowRig.Window.Show();
						rowRig.WaitShown();
					});
					Assert.AreEqual(0,listCommands.Count,string.Join("\n",listCommands));
					List<string> listCalls=rowRig.TakeCalls();
					listCalls.Sort(StringComparer.Ordinal);
					List<string> listExpected=new List<string> { "GET /claimprocs/"+claimProc.ClaimProcNum+"/EditData" };
					if(isEstimated) {
						listExpected.Add("POST /claimprocs/Preview");
					}
					CollectionAssert.AreEqual(listExpected,listCalls);
					ApiScreen<ClaimProcEditQuestion,ClaimProcEditData> apiScreenFirst=WindowRig.Get<ApiScreen<ClaimProcEditQuestion,ClaimProcEditData>>(formClaimProcFirst,"_apiScreenClaimProc");
					Assert.IsNotNull(apiScreenFirst.Question);
					formClaimProcFirst.Dispose();
					Assert.IsNull(apiScreenFirst.Question,"It would ask again when the day changes, for a window that is gone.");
				}
			});
		}

		///<summary>What a window made and has not saved: what it is for is said by its numbers, and one that is missing is left out.</summary>
		[TestMethod]
		public void ARowThatIsNotStored_IsAskedForByItsNumbers() {
			ClaimProcEditQuestion claimProcEditQuestion=new ClaimProcEditQuestion(new ClaimProc { PatNum=5,InsSubNum=6,PlanNum=7,ClaimNum=9 });
			ApiCall apiCall=claimProcEditQuestion.MakeCall();
			Assert.AreEqual("getNewClaimProcEditData",apiCall.Operation.OperationId);
			Assert.AreEqual("PatNum=5&InsSubNum=6&PlanNum=7&ClaimNum=9",string.Join("&",apiCall.Query!.Select(x => x.Key+"="+x.Value)));
			Assert.AreEqual(claimProcEditQuestion,new ClaimProcEditQuestion(new ClaimProc { PatNum=5,InsSubNum=6,PlanNum=7,ClaimNum=9 }));
			Assert.AreNotEqual(claimProcEditQuestion,new ClaimProcEditQuestion(new ClaimProc { PatNum=5,InsSubNum=6,PlanNum=7,ClaimNum=9,ProcNum=8 }));
			Assert.AreEqual("getClaimProcEditData",new ClaimProcEditQuestion(new ClaimProc { ClaimProcNum=4,PatNum=5 }).MakeCall().Operation.OperationId);
		}

		[TestMethod]
		public void AMemberIsMissing_TheAnswerIsRefused_AndNoValueIsQuoted() {
			ClaimProc claimProc=GetNotReceived();
			JsonObject jsonObject=MakeAnswer(claimProc);
			ClaimProcEditQuestion claimProcEditQuestion=new ClaimProcEditQuestion(claimProc);
			Assert.AreEqual(1,new ClaimProcEditData(claimProcEditQuestion,(JsonObject)jsonObject.DeepClone()).ListOtherClaimProcsOfClaim.Count(x => x.ProcNum!=0));
			foreach(string part in new[] { "Claim","Procedure","OtherClaimProcsOfClaim","People","Fees","PayPlans","IsOrthoLinked","InsBlueBookLogs","NextInsBlueBookLog" }) {
				JsonObject jsonObjectLess=(JsonObject)jsonObject.DeepClone();
				Assert.IsTrue(jsonObjectLess.Remove(part));
				ApiException apiException=Assert.ThrowsExactly<ApiException>(() => new ClaimProcEditData(claimProcEditQuestion,jsonObjectLess),part);
				Assert.IsFalse(apiException.Message.Contains("Sample",StringComparison.Ordinal),part);
			}
		}

		///<summary>Whether the blue book estimates a row was read out of the rules and their history; the plans say it.</summary>
		[TestMethod]
		public void WhetherTheBlueBookIsUsed_IsTheSame_WithoutReadingItsRules() {
			ClaimProc claimProc=GetNotReceived();
			ClaimProc claimProcSecond=GetEstimate();
			List<PatPlan> listPatPlans=PatPlans.Refresh(claimProc.PatNum);
			List<InsSub> listInsSubs=listPatPlans.Select(x => InsSubs.GetOne(x.InsSubNum)).ToList();
			List<InsPlan> listInsPlans=listInsSubs.Select(x => Crud.InsPlanCrud.SelectOne(x.PlanNum)).ToList();
			string valueWas=PrefC.GetString(PrefName.AllowedFeeSchedsAutomate);
			List<bool> listUsed=new List<bool>();
			try {
				foreach(AllowedFeeSchedsAutomate allowedFeeSchedsAutomate in new[] { AllowedFeeSchedsAutomate.BlueBook,AllowedFeeSchedsAutomate.None }) {
					Prefs.UpdateRaw(nameof(PrefName.AllowedFeeSchedsAutomate),((int)allowedFeeSchedsAutomate).ToString());
					Cache.Refresh(InvalidType.Prefs);
					foreach(bool isEnabled in new[] { true,false }) {
						listInsPlans.ForEach(x => { x.IsBlueBookEnabled=isEnabled;x.PlanType=""; });
						BlueBookEstimateData blueBookEstimateData=new BlueBookEstimateData(listInsPlans,listInsSubs,listPatPlans,new List<Procedure>(),new List<SubstitutionLink>());
						foreach(ClaimProc claimProcAsked in new[] { claimProc,claimProcSecond }) {
							bool isUsed=BlueBookEstimateData.IsUsedFor(claimProcAsked,listInsPlans,listInsSubs,listPatPlans);
							Assert.AreEqual(blueBookEstimateData.IsValidForEstimate(claimProcAsked,false),isUsed);
							listUsed.Add(isUsed);
						}
					}
				}
			}
			finally {
				Prefs.UpdateRaw(nameof(PrefName.AllowedFeeSchedsAutomate),valueWas);
				Cache.Refresh(InvalidType.Prefs);
			}
			CollectionAssert.AreEqual(new[] { true,true,false,false,false,false,false,false },listUsed);
		}
		#endregion Both ways

		#region While somebody types
		[TestMethod]
		[Timeout(180000)]
		public void WhatIsTyped_IsEstimated_AsOneRowAlone_AndTheNewestCounts() {
			WindowRig.Run(() => {
				using ManualResetEventSlim holdFirst=new ManualResetEventSlim();
				using RowRig rowRig=new RowRig(GetNotReceived(),isApi:true);
				rowRig.Open();
				rowRig.WaitShown();
				ClaimProc claimProcInitial=rowRig.Window.ClaimProcInitial.Copy();
				lock(rowRig.ListPreviews) {
					rowRig.ListPreviews.Clear();
				}
				rowRig.HoldFirstPreview=holdFirst;
				rowRig.FuncEstimate=x => {
					JsonObject jsonObjectRow=(JsonObject)x["ClaimProcs"]![0]!.DeepClone();
					jsonObjectRow["InsEstTotal"]=10*(int)jsonObjectRow["PercentOverride"]!;
					jsonObjectRow["Remarks"]="Not of the estimate";
					return jsonObjectRow;
				};
				rowRig.Type("textPercentOverride","40");
				rowRig.WaitUntil(() => rowRig.CountPreviews==1,"the first estimate asked for");
				rowRig.Type("textPercentOverride","55");
				WindowRig.Get<Control>(rowRig.Window,"textDedApplied").Text="-";//somebody is typing there when the answer comes
				rowRig.WaitUntil(() => rowRig.TextOf("textInsEstTotal")=="550.00","the newer estimate");
				holdFirst.Set();
				rowRig.Pump(300);
				Assert.AreEqual("550.00",rowRig.TextOf("textInsEstTotal"),"An older answer that comes later is dropped.");
				Assert.AreEqual("-",rowRig.TextOf("textDedApplied"));
				Assert.AreNotEqual("Not of the estimate",rowRig.Row.Remarks);
				Assert.IsFalse(Crud.ClaimProcCrud.UpdateComparison(claimProcInitial,rowRig.Window.ClaimProcInitial),"It stays as before anything was typed.");
				JsonObject jsonObject=rowRig.ListPreviews[1];
				Assert.IsTrue((bool)jsonObject["OnlyRow"]!);
				Assert.IsFalse((bool)jsonObject["History"]!,"From a claim the benefits that were used do not count.");
				Assert.AreEqual(1,((JsonArray)jsonObject["Procedures"]!).Count);
				Assert.AreEqual(1,((JsonArray)jsonObject["ClaimProcs"]!).Count);
				Assert.AreEqual("NotReceived",(string?)jsonObject["ClaimProcs"]![0]!["Status"]);
			});
		}

		[TestMethod]
		public void FromEditProcedure_TheUsedBenefitsCount_AndTheProcedureIsSentAsItIsThere() {
			ClaimProc claimProc=GetEstimate();
			Procedure procedure=Procedures.GetOneProc(claimProc.ProcNum,false);
			procedure.ProcFee=333;
			JsonObject jsonObject=(JsonObject)ClaimProcEstimate.MakeCall(claimProc,procedure,isHistory:true).Body!;
			Assert.IsTrue((bool)jsonObject["History"]!);
			Assert.AreEqual(333m,(decimal)jsonObject["Procedures"]![0]!["Procedure"]!["ProcFee"]!);
			jsonObject=(JsonObject)ClaimProcEstimate.MakeCall(claimProc,null,isHistory:false).Body!;
			Assert.AreEqual(claimProc.ProcNum,(long)jsonObject["Procedures"]![0]!["ProcNum"]!);
			Assert.IsNull(jsonObject["Procedures"]![0]!["Procedure"]!["ProcFee"],"The stored values count.");
		}

		///<summary>Save right after typing: the estimate of what was typed is in the row. When it cannot be had, nothing is saved, and the window stays with what was typed.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void Save_WaitsForTheEstimate_AndWithoutOneNothingIsSaved() {
			List<string> listMessages=WindowRig.Run(() => {
				using RowRig rowRig=new RowRig(GetNotReceived(),isApi:true);
				rowRig.Open();
				rowRig.WaitShown();
				rowRig.FuncEstimate=x => {
					JsonObject jsonObjectRow=(JsonObject)x["ClaimProcs"]![0]!.DeepClone();
					jsonObjectRow["InsEstTotal"]=321;
					return jsonObjectRow;
				};
				rowRig.IsPreviewDown=true;
				rowRig.Type("textPercentOverride","30");
				WindowRig.CallWith(rowRig.Window,"butSave_Click",EventArgs.Empty);
				Assert.AreEqual(DialogResult.None,rowRig.Window.DialogResult);
				Assert.AreEqual("30",rowRig.TextOf("textPercentOverride"));
				rowRig.IsPreviewDown=false;
				rowRig.Type("textPercentOverride","35");
				WindowRig.CallWith(rowRig.Window,"butSave_Click",EventArgs.Empty);
				Assert.AreEqual(DialogResult.OK,rowRig.Window.DialogResult);
				Assert.AreEqual(321d,rowRig.Row.InsEstTotal);
				Assert.AreEqual(35,rowRig.Row.PercentOverride);
			});
			Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[0],"nothing was saved");
		}

		[TestMethod]
		[Timeout(180000)]
		public void TheRowIsGone_IsSaid_AndTheWindowCloses() {
			List<string> listMessages=WindowRig.Run(() => {
				using RowRig rowRig=new RowRig(GetNotReceived(),isApi:true);
				rowRig.Answer.Clear();
				rowRig.Open();
				rowRig.WaitUntil(() => rowRig.Window.DialogResult==DialogResult.Cancel,"closed");
			});
			Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[0],"This claim procedure has been deleted by another user.");
		}

		///<summary>ALT+S with the amount still being typed: it is saved as when its box is left with the mouse. It was lost without a word.</summary>
		[TestMethod]
		[Timeout(240000)]
		public void TheAmountTypedLast_IsSaved_WithAltS() {
			WindowRig.Run(() => {
				foreach(bool isApi in new[] { false,true }) {
					foreach((string name,Func<ClaimProc,double> funcGet) in new (string,Func<ClaimProc,double>)[] { ("textInsPayAmt",x => x.InsPayAmt),("textInsPayEst",x => x.InsPayEst),("textDedApplied",x => x.DedApplied),
						("textWriteOff",x => x.WriteOff),("textInsEstTotalOverride",x => x.InsEstTotalOverride) })
					{
						using RowRig rowRig=new RowRig(GetNotReceived(),isApi);
						rowRig.Open();
						rowRig.WaitShown();
						TextBoxBase textBox=WindowRig.Get<TextBoxBase>(rowRig.Window,name);
						Assert.IsTrue(textBox.Visible && textBox.Enabled && !textBox.ReadOnly,name);
						textBox.Focus();
						textBox.Text="7.21";
						WindowRig.PressAlt(textBox,'s');
						rowRig.WaitUntil(() => rowRig.Window.DialogResult==DialogResult.OK,name+" is saved. API "+isApi);
						Assert.AreEqual(7.21,funcGet(rowRig.Row),0.001,name+". API "+isApi);
					}
				}
			});
		}

		///<summary>The save is refused: the cursor is in the box again, and a D is typed there. On the button it would be Delete's.</summary>
		[TestMethod]
		[Timeout(120000)]
		public void AfterARefusedAltS_ALetterGoesIntoTheBox() {
			List<string> listMessages=WindowRig.Run(() => {
				using RowRig rowRig=new RowRig(GetNotReceived(),isApi:true);
				rowRig.Open();
				rowRig.WaitShown();
				TextBoxBase textBox=WindowRig.Get<TextBoxBase>(rowRig.Window,"textInsPayAmt");
				textBox.Focus();
				textBox.Text="7.x";
				textBox.Select(3,0);
				WindowRig.PressAlt(textBox,'s');
				WindowRig.PressLetter(textBox,'d');
				Assert.AreEqual("7.xd",textBox.Text);
				Assert.IsTrue(rowRig.Window.Visible);
				Assert.AreEqual(DialogResult.None,rowRig.Window.DialogResult);
			});
			Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[0],"Please fix data entry errors first.");
		}
		#endregion While somebody types
	}
}
