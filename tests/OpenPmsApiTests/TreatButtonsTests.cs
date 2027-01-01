// READS-TP (docs/port-notes/READS-TP.md, "The buttons"): what the buttons of the Treatment Plan ask for before they do their work: nothing that the module has already, and no coverage and history where only the patient
// is needed. With a scratch database and the stand-in of the API. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using BPROCTests;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.TreatPlansArea;
using OpenPmsDentalBusiness.Speech.Charting;
using OpenPmsDentalBusiness.Speech.Readers;
using DbClaimProc=OpenPmsDentalBusiness.ClaimProc;
using Procedure=OpenPmsDentalBusiness.Procedure;
using TreatPlan=OpenPmsDentalBusiness.TreatPlan;

namespace OpenPmsApi.Tests {
	public partial class TreatModuleTests {
		///<summary>Add Procedures sends what was entered and nothing else: the provider, the fee and the rest are the API's to fill in, so neither the patient, the coverage nor the fees are read.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AddProcedures_SendsWhatWasEntered_AndAsksTheDatabaseNothing() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.SwitchSavesOn();
				moduleRig.Kit!.Lists.Serve(ApiOperations.CreateProcedures,call => new JsonObject { ["Warnings"]=new JsonArray(),["Items"]=ScreenPractice.ToArray(call.Body["Entries"]!.AsArray().Select((x,i) => {
					JsonObject jsonObject=ApiRowValues.ToJson(ApiRowTables.Get<Procedure>(),new Procedure { ProcNum=9000+i,PatNum=(long)call.Body["PatNum"]!,CodeNum=(long)x!["CodeNum"]!,ProvNum=7,ProcFee=1100,ToothNum="",Surf="",ToothRange="",
						MedicalCode="",DiagnosticCode="",BillingNote="",ClaimNote="",RevCode="",DrugUnit=EnumProcDrugUnit.None });
					jsonObject["ToothNum"]=x!["ToothNum"]!.DeepClone();
					return jsonObject;
				})) });
				long codeNum=ProcedureCodes.GetCodeNum(TreatDb.CROWN);
				List<ProcAddEntry> listProcAddEntries=new List<ProcAddEntry> { new ProcAddEntry { CodeNum=codeNum,ToothEntry="3,5" } };
				foreach(long treatPlanNum in new[] { _treatDb.TreatPlanNumActive,0L }) {
					ProcAddResult? procAddResult=null;
					List<string> listCommands=Watch(() => procAddResult=ProcAddHelper.AddToActivePlan(_treatDb.Tina.PatNum,treatPlanNum,listProcAddEntries,0,DateTime.Today));
					Assert.AreEqual("",string.Join("\n",listCommands));
					JsonObject body=moduleRig.Kit.GetBody();
					Assert.AreEqual("TreatmentPlan",(string)body["Source"]!);
					Assert.AreEqual(treatPlanNum==0 ? null : "["+treatPlanNum+"]",body["TreatPlanNums"]?.ToJsonString());
					CollectionAssert.AreEqual(new[] { "3","5" },body["Entries"]!.AsArray().Select(x => (string)x!["ToothNum"]!).ToArray());
					foreach(JsonNode? jsonNode in body["Entries"]!.AsArray()) {
						Assert.AreEqual("TP",(string)jsonNode!["ProcStatus"]!);
						Assert.AreEqual(DateTime.Today.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),(string)jsonNode["DateTP"]!);
						foreach(string column in new[] { "ProvNum","ClinicNum","ProcFee","PlaceService","MedicalCode","SiteNum" }) {
							Assert.IsFalse(jsonNode.AsObject().ContainsKey(column),column+" is the API's to fill in.");
						}
					}
					Assert.AreEqual(treatPlanNum==0,procAddResult!.IsTreatPlanCreated);
					Assert.AreEqual(treatPlanNum,procAddResult.TreatPlanActive.TreatPlanNum);
					CollectionAssert.AreEqual(new[] { 7L,7L },procAddResult.ListProcedures.Select(x => x.ProvNum).ToArray(),"What the API stored.");
				}
			});
		}

		///<summary>A new procedure that is shown before it is stored: all but its fee is worked out by the one rule from the patient and the appointments, and the fee is asked for once, with the provider and the clinic it got and
		///the day of a completed one. One that existed before has none, and asks nothing.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void TheFeeOfANewProcedure_IsLookedUp_WithoutCoverageAndFees() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				ApiRouting.FuncIsReadRoutedOverride=x => false;
				List<Dictionary<string,string>> listQueries=new List<Dictionary<string,string>>();
				moduleRig.Kit!.Lists.Serve(ApiOperations.LookupFee,call => {
					listQueries.Add(call.Query);
					return new JsonObject { ["CodeNum"]=long.Parse(call.Query["CodeNum"],CultureInfo.InvariantCulture),["Amount"]=812.5,["FeeSched"]=3 };
				});
				PatientData patientData=new PatientData();
				patientData.SetPatNum(_treatDb.Tina.PatNum);
				patientData.FillIfNeeded(EnumPdTable.Patient,EnumPdTable.Appointment);
				long codeNum=ProcedureCodes.GetCodeNum(TreatDb.CROWN);
				DateTime dateDone=DateTime.Today.AddDays(-9);
				foreach((ProcStat procStat,DateTime date,double fee) in new[] { (ProcStat.TP,DateTime.Today,812.5),(ProcStat.C,dateDone,812.5),(ProcStat.EO,DateTime.Today,0d) }) {
					Procedure procedure=new Procedure { CodeNum=codeNum,ToothNum="3",DateTP=date };
					listQueries.Clear();
					Assert.AreEqual("",string.Join("\n",Watch(() => Assert.IsTrue(ChartModules.SetFieldsForEntry(procedure,null,patientData,procStat,0,0,0,funcGetFee:ProcedureFees.Lookup)))));
					Assert.AreEqual(fee,procedure.ProcFee);
					Assert.AreEqual(_treatDb.Tina.PriProv,procedure.ProvNum);
					if(procStat==ProcStat.EO) {
						Assert.AreEqual(0,listQueries.Count);
						continue;
					}
					Dictionary<string,string> dictQuery=listQueries.Single();
					Assert.AreEqual(codeNum+" "+_treatDb.Tina.PatNum+" "+procedure.ProvNum,dictQuery["CodeNum"]+" "+dictQuery["PatNum"]+" "+dictQuery["ProvNum"]);
					Assert.AreEqual(procStat==ProcStat.C ? dateDone.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture) : null,dictQuery.GetValueOrDefault("AsOf"));
				}
				Appointment appointment=new Appointment { PatNum=_treatDb.Tina.PatNum,ProvNum=_treatDb.Tina.PriProv,AptDateTime=DateTime.Today.AddDays(4) };
				Procedure procedureForAppt=new Procedure();
				Assert.AreEqual("",string.Join("\n",Watch(() => procedureForAppt=Procedures.ConstructProcedureForAppt(codeNum,appointment,patientData.Patient,ProcedureFees.Lookup))));
				Assert.AreEqual(812.5,procedureForAppt.ProcFee);
			});
		}

		///<summary>Add Procedures looks at the plan once more before it closes: at the module's own, which follows what others change. What was picked stays when the plan is no longer the active one.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AddProcedures_LooksAtTheModulesPlan_BeforeItCloses() {
			List<string> listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				TreatPlan treatPlan=new TreatPlan { TreatPlanNum=_treatDb.TreatPlanNumActive,PatNum=_treatDb.Tina.PatNum,TPStatus=TreatPlanStatus.Active,Heading="Active Treatment Plan" };
				TreatPlan? treatPlanNow=treatPlan.Copy();
				using OpenPmsDental.FormTreatPlanAddProcs formTreatPlanAddProcs=new OpenPmsDental.FormTreatPlanAddProcs(_treatDb.Tina,treatPlan) { FuncGetTreatPlanNow=() => treatPlanNow };
				const System.Reflection.BindingFlags FLAGS=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
				Type type=typeof(OpenPmsDental.FormTreatPlanAddProcs);
				type.GetMethod("FormTreatPlanAddProcs_Load",FLAGS)!.Invoke(formTreatPlanAddProcs,new object?[] { null,EventArgs.Empty });
				type.GetField("_listProcAddEntries",FLAGS)!.SetValue(formTreatPlanAddProcs,new List<ProcAddEntry> { new ProcAddEntry { CodeNum=ProcedureCodes.GetCodeNum(TreatDb.CROWN),ToothEntry="3" } });
				type.GetMethod("FillGrid",FLAGS)!.Invoke(formTreatPlanAddProcs,null);
				treatPlanNow.TPStatus=TreatPlanStatus.Inactive;
				void ClickOK() => type.GetMethod("butOK_Click",FLAGS)!.Invoke(formTreatPlanAddProcs,new object?[] { null,EventArgs.Empty });
				Assert.AreEqual("",string.Join("\n",Watch(ClickOK)));
				treatPlanNow=null;
				ClickOK();
				Assert.AreEqual(System.Windows.Forms.DialogResult.None,formTreatPlanAddProcs.DialogResult);
				treatPlanNow=treatPlan;
				ClickOK();
				Assert.AreEqual(System.Windows.Forms.DialogResult.OK,formTreatPlanAddProcs.DialogResult);
				Assert.AreEqual(1,formTreatPlanAddProcs.ListProcAddEntries.Count);
			});
			Assert.AreEqual(2,listMessages.Count,string.Join("|",listMessages));
			StringAssert.Contains(listMessages[0],"Procedures can only be added to the Active treatment plan.");
			StringAssert.Contains(listMessages[1],"The treatment plan no longer exists.");
		}

		///<summary>Clicks Add Procs, picks a crown on 3 and 5 and presses Add to Plan countPresses times, or until the window closes. What the window was after each press: closed or open, and its rows.
		///actionServe: gets which press it is, from 1.</summary>
		private static List<string> AddCrowns(int countPresses,Action<ModuleRig,Func<int>> actionServe,out List<string> listMessages) {
			const System.Reflection.BindingFlags FLAGS=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
			List<string> listStates=new List<string>();
			listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.SwitchSavesOn();
				moduleRig.Show(_treatDb.Tina);
				moduleRig.ClickPlan(_treatDb.TreatPlanNumActive);
				actionServe(moduleRig,() => listStates.Count+1);
				moduleRig.Kit!.Server.ClearRequests();
				moduleRig.Call("ToolBarMainAddProcs_Click");
				moduleRig.WaitShown();
			},form => {
				if(!(form is OpenPmsDental.FormTreatPlanAddProcs formTreatPlanAddProcs)) {
					return false;
				}
				formTreatPlanAddProcs.BeginInvoke(new Action(() => {
					Type type=typeof(OpenPmsDental.FormTreatPlanAddProcs);
					System.Reflection.FieldInfo fieldInfo=type.GetField("_listProcAddEntries",FLAGS)!;
					fieldInfo.SetValue(formTreatPlanAddProcs,new List<ProcAddEntry> { new ProcAddEntry { CodeNum=ProcedureCodes.GetCodeNum(TreatDb.CROWN),ToothEntry="3,5" } });
					type.GetMethod("FillGrid",FLAGS)!.Invoke(formTreatPlanAddProcs,null);
					for(int i=0;i<countPresses && formTreatPlanAddProcs.DialogResult==System.Windows.Forms.DialogResult.None;i++) {
						type.GetMethod("butOK_Click",FLAGS)!.Invoke(formTreatPlanAddProcs,new object?[] { null,EventArgs.Empty });
						listStates.Add(formTreatPlanAddProcs.DialogResult+" "+string.Join(";",((List<ProcAddEntry>)fieldInfo.GetValue(formTreatPlanAddProcs)!).Select(x => x.ToothEntry)));
					}
					if(formTreatPlanAddProcs.DialogResult==System.Windows.Forms.DialogResult.None) {
						formTreatPlanAddProcs.DialogResult=System.Windows.Forms.DialogResult.Cancel;
					}
				}));
				return true;
			});
			return listStates;
		}

		///<summary>Refused, and then without an answer: the window stays open with what was picked, and says why. The try after the one without an answer goes with its key, so that nothing is added twice. Before, the
		///window had closed already, and everything that was picked was gone.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AddProcedures_RefusedOrWithoutAnAnswer_KeepsWhatWasPicked() {
			List<string> listKeys=new List<string>();
			List<string> listStates=AddCrowns(3,(moduleRig,funcPress) => moduleRig.Kit!.Lists.Serve(ApiOperations.CreateProcedures,call => {
				listKeys.Add(moduleRig.Kit.Server.GetRequests().Last(x => x.Method=="POST").GetHeader("Idempotency-Key"));
				if(funcPress()==1) {
					throw new FakeSetupListsApi.Refusal(409,"not_on_active_plan","The plan is not the active one any more");
				}
				if(funcPress()==2) {
					throw new FakeSetupListsApi.Refusal(503,"unavailable","The database cannot be reached");
				}
				return new JsonObject { ["Warnings"]=new JsonArray(),["Items"]=ScreenPractice.ToArray(call.Body["Entries"]!.AsArray().Select((x,i) => {
					JsonObject jsonObject=ApiRowValues.ToJson(ApiRowTables.Get<Procedure>(),new Procedure { ProcNum=9200+i,PatNum=(long)call.Body["PatNum"]!,CodeNum=(long)x!["CodeNum"]!,ToothNum="",Surf="",ToothRange="",
						MedicalCode="",DiagnosticCode="",BillingNote="",ClaimNote="",RevCode="" });
					jsonObject["ToothNum"]=x["ToothNum"]!.DeepClone();
					return jsonObject;
				})) };
			}),out List<string> listMessages);
			CollectionAssert.AreEqual(new[] { "None 3,5","None 3,5","OK 3,5" },listStates,string.Join(" | ",listMessages));
			Assert.AreEqual(2,listKeys.Distinct().Count(),"The refused one is over; the one without an answer goes again as the same.");
			Assert.AreEqual(listKeys[^2],listKeys[^1]);
			Assert.IsTrue(listMessages.Count>=3,"The window, and a message for each of the two: "+string.Join(" | ",listMessages));
		}

		///<summary>A practice that requires the recommended code: whoever doesn't take it reads that nothing was added, and can remove the row. Before, nothing was said.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AddProcedures_WithARequiredCodeNotTaken_SaysThatNothingWasAdded() {
			List<string> listMessages;
			List<string> listStates;
			ScratchDb.Connect(_dbName);
			Prefs.UpdateBool(PrefName.ProcEditRequireAutoCodes,true);
			Cache.Refresh(InvalidType.Prefs);
			try {
				listStates=AddCrowns(1,(moduleRig,_) => moduleRig.Kit!.Lists.Serve(ApiOperations.CreateProcedures,call =>
					throw ProceduresApiKit.Question("auto_code","Another code is the recommended one.",("CodeNum",ProcedureCodes.GetCodeNum(TreatDb.CROWN)),("Entry",1))),out listMessages);
			}
			finally {
				ScratchDb.Connect(_dbName);
				Prefs.UpdateBool(PrefName.ProcEditRequireAutoCodes,false);
				Cache.Refresh(InvalidType.Prefs);
			}
			CollectionAssert.AreEqual(new[] { "None 3,5" },listStates,string.Join(" | ",listMessages));
			Assert.AreEqual(1,listMessages.Count(x => x.Contains("Nothing was added. The practice requires the recommended code in place of "+TreatDb.CROWN+".",StringComparison.Ordinal)),string.Join(" | ",listMessages));
		}

		///<summary>Dictation: the provider who speaks goes with what was said, and no fee is read.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void Dictation_SendsWhatWasSaid_AndTheProviderSpeaking() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.SwitchSavesOn();
				ApiRouting.FuncIsReadRoutedOverride=x => false;
				ProcButtonQuicks.Insert(new ProcButtonQuick { Description="Crown",CodeValue=TreatDb.CROWN,Surf="" });
				Cache.Refresh(InvalidType.AllLocal);
				ObservationItems observationItems=new ObservationItems(_treatDb.Dave.PatNum,new ConditionCodes(PracticeCodes.Load(),new WorkCodeChoices(),""),ChartFacts.Load(_treatDb.Dave.PatNum));
				ConditionsReader conditionsReader=new ConditionsReader(ToothNumberingNomenclature.Universal);
				observationItems.Apply(conditionsReader.Read("Crown on 14."));
				observationItems.Apply(conditionsReader.Finish());
				Assert.AreEqual(1,observationItems.ListItems.Count(x => x.IsTicked));
				moduleRig.Kit!.Lists.Serve(ApiOperations.CreateProcedures,call => {
					JsonObject jsonObject=ApiRowValues.ToJson(ApiRowTables.Get<Procedure>(),new Procedure { ProcNum=9100,PatNum=_treatDb.Dave.PatNum,ToothNum="14",Surf="",ToothRange="",MedicalCode="",DiagnosticCode="",BillingNote="",
						ClaimNote="",RevCode="" });
					jsonObject["CodeNum"]=call.Body["Entries"]![0]!["CodeNum"]!.DeepClone();
					return new JsonObject { ["Warnings"]=new JsonArray(),["Items"]=new JsonArray(jsonObject) };
				});
				long provNum=Providers.GetFirst(true).ProvNum;
				ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Clinical;
				ObservationSaveResult? observationSaveResult=null;
				List<string> listCommands=Watch(() => observationSaveResult=new ObservationSaver(provNum,DateTime.Today,ToothNumberingNomenclature.Universal).Save(observationItems));
				Assert.AreEqual("",string.Join("\n",observationItems.ListItems.Select(x => x.SaveError))+observationSaveResult!.Error);
				Assert.AreEqual(1,observationSaveResult.CountSaved);
				Assert.AreEqual("",string.Join("\n",listCommands.Where(x => x.Contains("FROM fee",StringComparison.OrdinalIgnoreCase) || x.Contains("substitutionlink",StringComparison.OrdinalIgnoreCase))));
				JsonObject body=moduleRig.Kit.GetBody();
				Assert.AreEqual("Dictation",(string)body["Source"]!);
				JsonObject entry=body["Entries"]![0]!.AsObject();
				Assert.AreEqual(provNum,(long)entry["ProvNum"]!);
				Assert.AreEqual("EO",(string)entry["ProcStatus"]!);
				Assert.AreEqual("14",(string)entry["ToothNum"]!);
				Assert.IsFalse(entry.ContainsKey("ProcFee") || entry.ContainsKey("PlaceService") || entry.ContainsKey("ClinicNum"));
			});
		}

		///<summary>A procedure that is on a planned appointment is found in the module's rows.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void PlanAppt_OfAProcedureThatIsPlannedAlready_IsRefusedFromTheRows() {
			List<string> listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.SwitchSavesOn();
				ApiRouting.FuncIsRoutedOverride=x => true;
				foreach(JsonObject jsonObjectRow in moduleRig.DictAnswers[(_treatDb.Tina.PatNum,DateTime.Today)]["TreatPlans"]!.AsArray().Where(x => x!["Rows"]!=null).SelectMany(x => x!["Rows"]!.AsArray()).Select(x => x!.AsObject())) {
					jsonObjectRow["PlannedAptNum"]=77;
				}
				moduleRig.Show(_treatDb.Tina);
				moduleRig.ClickPlan(_treatDb.TreatPlanNumActive);
				moduleRig.Grid("gridMain").SetSelected(0,true);
				moduleRig.TakeCalls();
				Assert.AreEqual("",string.Join("\n",Watch(() => moduleRig.Call("CreatePlannedAppt",false))));
				Assert.AreEqual(0,moduleRig.TakeCalls().Count);
			});
			StringAssert.Contains(listMessages.Single(),"already attached to Planned Appointment(s)");
		}

		///<summary>The classic print: the same drawing, and of the database only the patient and the family, who are on the paper with their birth date.</summary>
		[TestMethod]
		[Timeout(240000)]
		public void ClassicPrint_DrawsTheSame_AndReadsNoCoverage() {
			WindowRig.Run(() => {
				List<Bitmap> listBitmaps=new List<Bitmap>();
				foreach(bool isApi in new[] { false,true }) {
					using ModuleRig moduleRig=new ModuleRig(isApi:isApi);
					if(isApi) {
						moduleRig.SwitchSavesOn();
					}
					moduleRig.Show(_treatDb.Tina);
					foreach(long treatPlanNum in new[] { _treatDb.TreatPlanNumActive,_treatDb.TreatPlanNumSigned }) {
						moduleRig.ClickPlan(treatPlanNum);
						Assert.AreEqual(true,moduleRig.Call("TryReadPaper"));
						List<string> listCommands=Watch(() => moduleRig.Call("PrepImageForPrinting"));
						listBitmaps.Add(new Bitmap((Bitmap)moduleRig.GetField("_bitmapToothChart")!));
						if(isApi) {
							Assert.AreEqual("",string.Join("\n",listCommands.Where(x => !x.Contains("patient",StringComparison.OrdinalIgnoreCase) || x.Contains("claimproc",StringComparison.OrdinalIgnoreCase))));
						}
					}
				}
				Assert.AreEqual("",Compare(listBitmaps[0],listBitmaps[2]));
				Assert.AreEqual("",Compare(listBitmaps[1],listBitmaps[3]));
				listBitmaps.ForEach(x => x.Dispose());
			});
		}

		///<summary>The procedures that only a declined plan holds, with the day of the decline: from the module's answer as from the database. None is named when the answer leaves out the rows of a saved plan.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void OnlyDeclined_IsTheSameFromTheModulesAnswer() {
			WindowRig.Run(() => {
				string where=" WHERE TreatPlanNum="+_treatDb.TreatPlanNumSigned;
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				ApiRouting.FuncIsReadRoutedOverride=x => false;
				Dictionary<long,DateTime> GetByApi(Action<JsonObject> actionChange) {
					JsonObject jsonObject=TreatDb.GetAnswer(_treatDb.Tina.PatNum,DateTime.Today)!;
					actionChange(jsonObject);
					return new TreatPlanModuleData(new TreatPlanModuleQuestion(_treatDb.Tina.PatNum,DateTime.Today),jsonObject).GetDeclinedOnly();
				}
				Assert.AreEqual(0,GetByApi(_ => { }).Count,"The signed plan holds them too.");
				OpenPmsDentalBusiness.DataCore.NonQ("UPDATE proctp SET ProcNumOrig=-ProcNumOrig"+where);
				try {
					Dictionary<long,DateTime> dictByDatabase=TreatPlanDeclines.GetDeclinedOnlyForPat(_treatDb.Tina.PatNum);
					Assert.IsTrue(dictByDatabase.Count>1);
					CollectionAssert.AreEquivalent(dictByDatabase.ToList(),GetByApi(_ => { }).ToList());
					Assert.AreEqual(0,GetByApi(jsonObject => {
						JsonObject jsonObjectPlan=jsonObject["TreatPlans"]!.AsArray().Select(x => x!.AsObject()).First(x => (long)x["TreatPlanNum"]! ==_treatDb.TreatPlanNumSigned);
						jsonObjectPlan["IsRowsLeftOut"]=true;
						jsonObjectPlan.Remove("SavedRows");
					}).Count);
				}
				finally {
					OpenPmsDentalBusiness.DataCore.NonQ("UPDATE proctp SET ProcNumOrig=-ProcNumOrig"+where);
				}
			});
		}

		///<summary>The estimates of planned work: those of the database, asked for with their two statuses.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void TheEstimatesOfAPatient_AreAPlainList() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				ApiRouting.FuncIsReadRoutedOverride=x => false;
				List<DbClaimProc> listClaimProcs=ClaimProcs.RefreshForTP(_treatDb.Tina.PatNum);
				Assert.IsTrue(listClaimProcs.Count>3);
				Dictionary<string,string>? dictQuery=null;
				moduleRig.Kit!.Lists.Serve(ApiOperations.ListClaimProcs,call => {
					dictQuery=call.Query;
					return new JsonObject { ["Items"]=ScreenPractice.ToArray(listClaimProcs.Select(x => ApiRowValues.ToJson(ApiRowTables.Get<DbClaimProc>(),x))),["Next"]=null,["ServerDateTime"]=JsonValue.Create(DateTimeOffset.Now) };
				});
				ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Claims;
				string ToText(DbClaimProc x) => ApiRowValues.ToJson(ApiRowTables.Get<DbClaimProc>(),x).ToJsonString();
				List<DbClaimProc> listByApi=new List<DbClaimProc>();
				Assert.AreEqual("",string.Join("\n",Watch(() => listByApi=ClaimProcs.RefreshForTP(_treatDb.Tina.PatNum))));
				CollectionAssert.AreEqual(listClaimProcs.Select(ToText).ToList(),listByApi.Select(ToText).ToList());
				Assert.AreEqual(_treatDb.Tina.PatNum.ToString(CultureInfo.InvariantCulture),dictQuery!["PatNum"]);
				StringAssert.Contains(dictQuery["Statuses"],"Estimate");
				StringAssert.Contains(dictQuery["Statuses"],"CapEstimate");
			});
		}
	}
}
