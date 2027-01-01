// CODES-SEVERAL (docs/specs/choose-several-codes.md): several codes chosen from the Chart's Procedure List go in as with a procedure button of the same codes, in one save. The rig is that of ChartModuleTests.
// Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using BPROCTests;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using Crud=OpenPmsDentalBusiness.Crud;
using Procedure=OpenPmsDentalBusiness.Procedure;

namespace OpenPmsApi.Tests {
	public partial class ChartModuleTests {
		private const string CODE_QUADRANT="T4341";
		///<summary>D1206 of the new database is in a hidden category.</summary>
		private const string CODE_MOUTH="T1206";

		private static long GetCodeNum(string procCode) => ProcedureCodes.GetCodeNum(procCode);

		///<summary>The lists that these tests need beside the practice's: a fee schedule, a quadrant code, and a button with these codes.</summary>
		private static ProcButton AddListsForSeveralCodes(params string[] arrayProcCodes) {
			if(FeeScheds.GetCount(true)==0) {
				Crud.FeeSchedCrud.Insert(new FeeSched { Description="Sample fees",FeeSchedType=FeeScheduleType.Normal });
			}
			if(GetCodeNum(CODE_QUADRANT)==0) {
				Crud.ProcedureCodeCrud.Insert(new ProcedureCode { ProcCode=CODE_QUADRANT,Descript="scaling, a quadrant",AbbrDesc="SRP",TreatArea=TreatmentArea.Quad,ProcCat=Defs.GetDefsForCategory(DefCat.ProcCodeCats,true)[0].DefNum });
				Crud.ProcedureCodeCrud.Insert(new ProcedureCode { ProcCode=CODE_MOUTH,Descript="varnish",AbbrDesc="Varnish",TreatArea=TreatmentArea.Mouth,ProcCat=Defs.GetDefsForCategory(DefCat.ProcCodeCats,true)[0].DefNum });
			}
			Cache.Refresh(InvalidType.AllLocal);
			ProcButton procButton=new ProcButton { Description="Sample button",Category=Defs.GetDefsForCategory(DefCat.ProcButtonCats,true).FirstOrDefault()?.DefNum??0 };
			procButton.ProcButtonNum=Crud.ProcButtonCrud.Insert(procButton);
			for(int i=0;i<arrayProcCodes.Length;i++) {
				Crud.ProcButtonItemCrud.Insert(new ProcButtonItem { ProcButtonNum=procButton.ProcButtonNum,CodeNum=GetCodeNum(arrayProcCodes[i]),ItemOrder=i });
			}
			Cache.Refresh(InvalidType.AllLocal);
			return procButton;
		}

		///<summary>What createProcedures was sent, each request as its text; the answer stores the procedures as sent.</summary>
		private static List<JsonObject> ServeCreate(ModuleRig moduleRig,Patient patient) {
			List<JsonObject> listBodies=new List<JsonObject>();
			long procNum=90000;
			ServeFee(moduleRig);
			moduleRig.Kit!.Lists.Serve(ApiOperations.CreateProcedures,call => {
				listBodies.Add(call.Body.DeepClone().AsObject());
				JsonArray jsonArray=new JsonArray();
				foreach(JsonNode? jsonNode in call.Body["Entries"]!.AsArray()) {
					JsonObject jsonObject=ApiRowValues.ToJson(ApiRowTables.Get<Procedure>(),new Procedure { PatNum=patient.PatNum,ProcStatus=ProcStat.TP,ProcDate=DateTime.Today,DateTP=DateTime.Today });
					foreach(KeyValuePair<string,JsonNode?> keyValuePair in jsonNode!.AsObject().Where(x => jsonObject.ContainsKey(x.Key))) {
						jsonObject[keyValuePair.Key]=keyValuePair.Value?.DeepClone();
					}
					jsonObject["ProcNum"]=++procNum;
					jsonArray.Add((JsonNode)jsonObject);
				}
				return new JsonObject { ["Items"]=jsonArray,["Warnings"]=new JsonArray() };
			});
			return listBodies;
		}

		///<summary>For the window of a code: without a fee it does not open.</summary>
		private static void ServeFee(ModuleRig moduleRig) {
			moduleRig.Kit!.Lists.Serve(ApiOperations.LookupFee,call => new JsonObject { ["CodeNum"]=GetCodeNum(CODE_QUADRANT),["Amount"]=81.5m,["FeeSched"]=3 });
		}

		private static void SetTeeth(ModuleRig moduleRig,params string[] arrayTeeth) {
			object toothChartRelay=moduleRig.GetField("_toothChartRelay")!;
			PropertyInfo propertyInfo=toothChartRelay.GetType().GetProperty("SelectedTeeth")!;
			MethodInfo methodInfo=toothChartRelay.GetType().GetMethod("SetSelected",new[] { typeof(string),typeof(bool) })!;
			foreach(string toothNum in ((List<string>)propertyInfo.GetValue(toothChartRelay)!).ToList()) {
				methodInfo.Invoke(toothChartRelay,new object[] { toothNum,false });
			}
			foreach(string toothNum in arrayTeeth) {
				methodInfo.Invoke(toothChartRelay,new object[] { toothNum,true });
			}
			CollectionAssert.AreEquivalent(arrayTeeth,(List<string>)propertyInfo.GetValue(toothChartRelay)!);
		}

		///<summary>Chooses the codes in the list that the Chart opens.</summary>
		private static bool ChooseCodes(Form form,string[] arrayProcCodes) {
			if(!(form is FormProcCodes formProcCodes)) {
				return false;
			}
			formProcCodes.BeginInvoke(new Action(() => {
				Assert.IsTrue(formProcCodes.CanAllowMultipleSelections);
				formProcCodes.ListProcedureCodesSelected=arrayProcCodes.Select(x => ProcedureCodes.GetProcCode(x).Copy()).ToList();
				formProcCodes.CodeNumSelected=formProcCodes.ListProcedureCodesSelected[0].CodeNum;
				formProcCodes.DialogResult=DialogResult.OK;
			}));
			return true;
		}

		private static string GetEntries(JsonObject jsonObjectBody) {
			return string.Join("; ",jsonObjectBody["Entries"]!.AsArray().Select(x => ProcedureCodes.GetStringProcCode((long)x!["CodeNum"]!)+" "+(string?)x["ToothNum"]+(string?)x["Surf"]));
		}

		///<summary>An exam and an extraction, with two teeth marked: three procedures in the order chosen, in one request, the same as the button's.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void SeveralCodesOfTheList_GoInAsWithAButton_InOneSave() {
			string[] arrayProcCodes=new[] { "D7140","D0120",CODE_MOUTH };
			WindowRig.Run(() => {
				ScratchDb.Connect(_dbName);
				ProcButton procButton=AddListsForSeveralCodes(arrayProcCodes);
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.RouteSaves();
				moduleRig.Show(_chartDb.Anna);
				typeof(ControlChart).GetField("_procStatNew",FLAGS)!.SetValue(moduleRig.Module,ProcStat.TP);
				List<JsonObject> listBodies=ServeCreate(moduleRig,_chartDb.Anna);
				SetTeeth(moduleRig,"3","14");
				moduleRig.Call("ProcButtonClicked",procButton,null);
				moduleRig.WaitShown();
				SetTeeth(moduleRig,"3","14");
				moduleRig.Call("butAddProc_Click",null,EventArgs.Empty);
				moduleRig.WaitShown();
				Assert.AreEqual(2,listBodies.Count,"One save each.");
				Assert.AreEqual("D7140 3; D7140 14; D0120 ; "+CODE_MOUTH+" ",GetEntries(listBodies[1]));
				Assert.AreEqual(listBodies[0].ToJsonString(),listBodies[1].ToJsonString());
			},form => ChooseCodes(form,arrayProcCodes));
		}

		///<summary>A button is set up with its four quadrants, and enters them one after the other. A quadrant code of the list says nothing of which one it is: Edit Procedure asks.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AQuadrantCodeOfTheList_WithoutATooth_IsAskedAbout_AndNeverUpperRightByItself() {
			int countWindows=0;
			WindowRig.Run(() => {
				ScratchDb.Connect(_dbName);
				ProcButton procButton=AddListsForSeveralCodes("D0120",CODE_QUADRANT);
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.RouteSaves();
				moduleRig.Show(_chartDb.Anna);
				typeof(ControlChart).GetField("_procStatNew",FLAGS)!.SetValue(moduleRig.Module,ProcStat.TP);
				List<JsonObject> listBodies=ServeCreate(moduleRig,_chartDb.Anna);
				SetTeeth(moduleRig);
				moduleRig.Call("ProcButtonClicked",procButton,null);
				moduleRig.WaitShown();
				Assert.AreEqual("D0120 ; "+CODE_QUADRANT+" UR",GetEntries(listBodies.Single()),"The button's way, as before.");
				Assert.AreEqual(0,countWindows);
				listBodies.Clear();
				SetTeeth(moduleRig);
				moduleRig.Call("butAddProc_Click",null,EventArgs.Empty);
				moduleRig.WaitShown();
				Assert.AreEqual("D0120 ",GetEntries(listBodies.Single()));
				Assert.AreEqual(1,countWindows);
				//With a tooth marked the quadrant is known
				listBodies.Clear();
				SetTeeth(moduleRig,"19");
				moduleRig.Call("butAddProc_Click",null,EventArgs.Empty);
				moduleRig.WaitShown();
				Assert.AreEqual("D0120 ; "+CODE_QUADRANT+" LL",GetEntries(listBodies.Single()));
				Assert.AreEqual(1,countWindows);
			},form => {
				if(form is FormProcEdit) {
					countWindows++;
				}
				return ChooseCodes(form,new[] { "D0120",CODE_QUADRANT });
			});
		}

		///<summary>An exam, a code that needs a window, and another one. The exam's save gets no answer, or the fee for the window: neither the window nor the last one comes after it, and both are named.</summary>
		[DataTestMethod]
		[Timeout(180000)]
		[DataRow(false)]
		[DataRow(true)]
		public void WhenOneStepGetsNoAnswer_NothingAfterItIsEntered_AndItIsNamed(bool isFee) {
			int countWindows=0;
			int countCreates=0;
			List<string> listMessages=WindowRig.Run(() => {
				ScratchDb.Connect(_dbName);
				AddListsForSeveralCodes("D0120");
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.RouteSaves();
				moduleRig.Show(_chartDb.Anna);
				typeof(ControlChart).GetField("_procStatNew",FLAGS)!.SetValue(moduleRig.Module,ProcStat.TP);
				List<string> listCodes=new List<string>();
				List<JsonObject> listBodies=ServeCreate(moduleRig,_chartDb.Anna);
				FakeSetupListsApi.Refusal refusal=new FakeSetupListsApi.Refusal(503,"unavailable","The database cannot be reached");
				if(isFee) {
					moduleRig.Kit!.Lists.Serve(ApiOperations.LookupFee,call => throw refusal);
				}
				else {
					moduleRig.Kit!.Lists.Serve(ApiOperations.CreateProcedures,call => {
						listCodes.Add(GetEntries(call.Body));
						throw refusal;
					});
				}
				SetTeeth(moduleRig);
				moduleRig.Call("butAddProc_Click",null,EventArgs.Empty);
				moduleRig.WaitShown();
				listCodes.AddRange(listBodies.Select(GetEntries));
				countCreates=listCodes.Count;
				Assert.IsTrue(listCodes.TrueForAll(x => x=="D0120 "),string.Join(" | ",listCodes));
			},form => {
				if(form is FormProcEdit) {
					countWindows++;
				}
				return ChooseCodes(form,new[] { "D0120",CODE_QUADRANT,CODE_MOUTH });
			});
			Assert.AreEqual(0,countWindows);
			Assert.IsTrue(countCreates>0);
			Assert.AreEqual(1,listMessages.Count(x => x.Contains("These codes were not entered: "+CODE_QUADRANT+", "+CODE_MOUTH,StringComparison.Ordinal)),string.Join(" | ",listMessages));
		}

		///<summary>The program logs the user off while Edit Procedure is open: what comes after it is not entered, by nobody, and the same user reads it at the next sign-in.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void WhenTheUserIsLoggedOffBehindTheWindow_TheRestIsNotEntered_AndWaitsForThem() {
			long userNum=0;
			List<JsonObject> listBodies=new List<JsonObject>();
			try {
				List<string> listMessages=WindowRig.Run(() => {
					ScratchDb.Connect(_dbName);
					AddListsForSeveralCodes("D0120");
					using ModuleRig moduleRig=new ModuleRig(isApi:true);
					userNum=Security.CurUser.UserNum;
					moduleRig.RouteSaves();
					moduleRig.Show(_chartDb.Anna);
					typeof(ControlChart).GetField("_procStatNew",FLAGS)!.SetValue(moduleRig.Module,ProcStat.TP);
					listBodies=ServeCreate(moduleRig,_chartDb.Anna);
					SetTeeth(moduleRig);
					moduleRig.Call("butAddProc_Click",null,EventArgs.Empty);
				},form => {
					if(form is FormProcEdit) {
						PatientNoteL.IsLogOffForced=true;//as LogOffNow sets it before it closes the windows
					}
					return ChooseCodes(form,new[] { "D0120",CODE_QUADRANT,CODE_MOUTH });
				});
				Assert.IsFalse(listMessages.Exists(x => x.Contains("not entered",StringComparison.Ordinal)),"Nobody may be there.");
			}
			finally {
				PatientNoteL.IsLogOffForced=false;
			}
			Assert.AreEqual("D0120 ",GetEntries(listBodies.Single()));
			string text=LogOffL.TakeWaiting(userNum).Single(x => x.Contains("not entered",StringComparison.Ordinal));
			StringAssert.Contains(text,"These codes were not entered: "+CODE_QUADRANT+", "+CODE_MOUTH);
			StringAssert.Contains(text,_chartDb.Anna.LName);
		}
	}
}
