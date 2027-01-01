// READS-TP (docs/port-notes/READS-TP.md, 2.3 and 2.7): Edit Treatment Plan of an active, an inactive and a new plan, and the discount plan of a patient: the same read from the database and from the stand-in of the
// API, in one call and without a question to the database; and the save after it. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using BPROCTests;
using CodeBase;
using DataConnectionBase;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using Crud=OpenPmsDentalBusiness.Crud;
using DiscountPlanSub=OpenPmsDentalBusiness.DiscountPlanSub;
using Patient=OpenPmsDentalBusiness.Patient;
using Procedure=OpenPmsDentalBusiness.Procedure;
using TreatPlan=OpenPmsDentalBusiness.TreatPlan;

namespace OpenPmsApi.Tests {
	public partial class TreatModuleTests {
		private static T Place<T>(T form) where T:Form {
			form.StartPosition=FormStartPosition.Manual;
			form.Location=new Point(-6000,0);
			form.ShowInTaskbar=false;
			form.Show();
			return form;
		}

		private static string GetTextOfGrids(params GridOD[] arrayGrids) {
			return string.Join("\n",arrayGrids.Select(x => "== "+x.Title+"\n"+string.Join("\n",x.ListGridRows.Select(y => string.Join(" | ",y.Cells.Select(z => z.Text))))));
		}

		#region Edit Treatment Plan, a current one
		///<summary>getTreatPlanEdit, by the words of the specification, as the database has it now. treatPlanNum: 0 for a new plan.</summary>
		private static JsonObject GetEditAnswer(long patNum,long treatPlanNum) {
			List<Procedure> listProcedures=Procedures.GetProcsByStatusForPat(patNum,new[] { ProcStat.TP,ProcStat.TPi });
			List<TreatPlanAttach> listTreatPlanAttaches=TreatPlanAttaches.GetAllForPatNum(patNum);
			HashSet<long> hashSetLingualClassV=ProcLingualClassVs.GetForPat(patNum);
			JsonNode? ToKey(long key) => key==0 ? null : JsonValue.Create(key);
			string? GetStatus(long aptNum) => aptNum==0 ? null : Appointments.GetOneApt(aptNum)?.AptStatus.ToString();
			return new JsonObject {
				["PatNum"]=patNum,["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(patNum) },["TreatPlan"]=treatPlanNum==0 ? null : ApiRowValues.ToJson(ApiRowTables.Get<TreatPlan>(),TreatPlans.GetOne(treatPlanNum)),["TreatPlanETag"]=treatPlanNum==0 ? null : "\"plan-1\"",
				["TreatPlanNumUnassigned"]=ToKey(TreatPlans.GetUnassigned(patNum).TreatPlanNum),["HasDiscountPlan"]=DiscountPlanSubs.HasDiscountPlan(patNum),
				["Procedures"]=ScreenPractice.ToArray(listProcedures.OrderBy(x => x.ProcNum).Select(x => new JsonObject {
					["ProcNum"]=x.ProcNum,["ProcStatus"]=x.ProcStatus.ToString(),["Priority"]=ToKey(x.Priority),["CodeNum"]=x.CodeNum,["ToothNum"]=x.ToothNum,["ToothRange"]=x.ToothRange,["Surf"]=x.Surf,
					["IsLingualClassV"]=hashSetLingualClassV.Contains(x.ProcNum),["ProcNumLab"]=ToKey(x.ProcNumLab),["ProcDate"]=x.ProcDate.ToString("yyyy-MM-dd"),["AptNum"]=ToKey(x.AptNum),["AptStatus"]=GetStatus(x.AptNum),
					["PlannedAptNum"]=ToKey(x.PlannedAptNum),["PlannedAptStatus"]=GetStatus(x.PlannedAptNum),
					["TreatPlanNums"]=new JsonArray(listTreatPlanAttaches.FindAll(y => y.ProcNum==x.ProcNum).Select(y => (JsonNode)JsonValue.Create(y.TreatPlanNum)).ToArray()) })),
			};
		}

		private static FormTreatPlanCurEdit OpenCurrent(TreatPlan treatPlan) {
			return Place(new FormTreatPlanCurEdit { TreatPlanCur=treatPlan });
		}

		private static string GetTextOfCurrent(FormTreatPlanCurEdit form) {
			return form.Text+"\nType: "+(TreatPlanType)WindowRig.Get<OpenPmsDental.UI.ComboBox>(form,"comboPlanType").SelectedIndex+"\n"+GetTextOfWindow(form)+"\n"+GetTextOfGrids(WindowRig.Get<GridOD>(form,"gridTP"),WindowRig.Get<GridOD>(form,"gridAll"));
		}

		private static void WaitCurrent(ModuleRig moduleRig,FormTreatPlanCurEdit form) {
			moduleRig.WaitUntil(() => WindowRig.Get<Control>(form,"textHeading").Text!="" && WindowRig.Get<Control>(form,"comboPlanType").Enabled,"the plan");
			moduleRig.Pump(50);
		}

		[TestMethod]
		[Timeout(240000)]
		public void ACurrentPlan_OpensTheSame_FromTheDatabase_AndFromTheApi() {
			WindowRig.Run(() => {
				ScratchDb.Connect(_dbName);
				(long patNum,long treatPlanNum)[] arrayPlans=new[] { (_treatDb.Tina.PatNum,_treatDb.TreatPlanNumActive),(_treatDb.Tina.PatNum,_treatDb.TreatPlanNumInactive),(_treatDb.Dave.PatNum,0L),(_treatDb.Tina.PatNum,0L) };
				List<string>[] arrayTexts=new[] { new List<string>(),new List<string>() };
				foreach(bool isApi in new[] { false,true }) {
					using ModuleRig moduleRig=new ModuleRig(isApi:isApi);
					Dictionary<(long,long),JsonObject> dictAnswers=arrayPlans.ToDictionary(x => x,x => GetEditAnswer(x.patNum,x.treatPlanNum));
					if(isApi) {
						moduleRig.Practice!.FuncGetEdit=(x,y) => dictAnswers.GetValueOrDefault((x,y));
						moduleRig.SwitchSavesOn();
						moduleRig.TakeCalls();
					}
					foreach((long patNum,long treatPlanNum) in arrayPlans) {
						//As New TP has a new plan: the window finds the type by itself.
						TreatPlan treatPlan=treatPlanNum!=0 ? TreatPlans.GetOne(treatPlanNum) : new TreatPlan { PatNum=patNum,TPStatus=TreatPlanStatus.Inactive,Heading="New one",Note="" };
						List<string> listCommands=Watch(() => {
							using FormTreatPlanCurEdit form=OpenCurrent(treatPlan);
							WaitCurrent(moduleRig,form);
							arrayTexts[isApi ? 1 : 0].Add(GetTextOfCurrent(form));
						});
						if(isApi) {
							Assert.AreEqual(0,listCommands.Count,string.Join("\n",listCommands));
							CollectionAssert.AreEqual(new[] { "GET /patients/"+patNum+"/TreatPlanEdit" },moduleRig.TakeCalls());
						}
						else {
							Assert.IsTrue(listCommands.Count>0,"The monitor sees today's questions.");
						}
					}
				}
				for(int i=0;i<arrayPlans.Length;i++) {
					Assert.AreEqual(arrayTexts[0][i],arrayTexts[1][i]);
				}
				StringAssert.Contains(arrayTexts[1][0]," | S","An appointment's letter.");
				StringAssert.Contains(arrayTexts[1][1],"Option B");
				StringAssert.Contains(arrayTexts[1][2],"Type: Discount");
			});
		}

		///<summary>READS-CHART: Edit Procedure from a plan's row gets what was used of the benefits before it, by the plan's rule, whether it is given at once or read when an estimate's window needs it.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void EditProcedure_FromThePlan_HasTheSameHistories_BothWays() {
			WindowRig.Run(() => {
				List<string>[] arrayTexts=new[] { new List<string>(),new List<string>() };
				foreach(bool isApi in new[] { false,true }) {
					using ModuleRig moduleRig=new ModuleRig(isApi:isApi);
					if(isApi) {
						ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.TreatmentPlans || x==ApiArea.Procedures;
					}
					moduleRig.Show(_treatDb.Tina);
					foreach(long treatPlanNum in new[] { _treatDb.TreatPlanNumActive,_treatDb.TreatPlanNumInactive }) {
						moduleRig.ClickPlan(treatPlanNum);
						moduleRig.WaitShown();
						foreach(long procNum in moduleRig.Grid("gridMain").ListGridRows.Select(x => x.Tag).OfType<ProcTP>().Select(x => x.ProcNumOrig).ToList()) {
							object?[] arrayArguments=new object?[] { moduleRig.Plans.Single(x => x.TreatPlanNum==treatPlanNum),procNum,null,null };
							Action<FormProcEdit> actionPrepare=(Action<FormProcEdit>)moduleRig.Call("PrepareProcEdit",arrayArguments)!;
							using FormProcEdit formProcEdit=new FormProcEdit(FormProcEdit.GetToOpen(procNum,_treatDb.Tina.PatNum)!,(Patient)arrayArguments[2]!,(Family)arrayArguments[3]!);
							actionPrepare(formProcEdit);
							Assert.AreEqual(isApi,formProcEdit.FuncGetClaimProcHists!=null,"Read only when it is needed.");
							(List<ClaimProcHist> listClaimProcHists,List<ClaimProcHist> listClaimProcHistsLoop)=formProcEdit.FuncGetClaimProcHists?.Invoke()??(formProcEdit.ListClaimProcHists,formProcEdit.ListClaimProcHistsLoop);
							arrayTexts[isApi ? 1 : 0].Add(procNum+": "+ToText(listClaimProcHists)+" before it: "+ToText(listClaimProcHistsLoop));
						}
					}
				}
				Assert.IsTrue(arrayTexts[0].Count>2);
				CollectionAssert.AreEqual(arrayTexts[0],arrayTexts[1]);
				Assert.IsTrue(arrayTexts[1].Any(x => !x.EndsWith("before it: ",StringComparison.Ordinal)),"Some have procedures before them.");
			});
		}

		private static string ToText(List<ClaimProcHist> listClaimProcHists) {
			return string.Join(" ; ",listClaimProcHists.Select(x => string.Join(",",typeof(ClaimProcHist).GetFields().Where(y => !y.IsStatic).Select(y => y.Name+"="+y.GetValue(x)))).OrderBy(x => x,StringComparer.Ordinal));
		}

		///<summary>The save asks for what is planned by now, and takes the plan and its ETag from the same answer: one read, one save. A procedure completed meanwhile is not sent.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ACurrentPlan_IsSaved_AfterOneMoreQuestion() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				JsonObject jsonObject=GetEditAnswer(_treatDb.Tina.PatNum,_treatDb.TreatPlanNumInactive);
				moduleRig.Practice!.FuncGetEdit=(_,__) => jsonObject;
				moduleRig.SwitchSavesOn();
				moduleRig.Kit!.Lists.Serve(ApiOperations.SaveTreatPlanEdit,call => jsonObject["TreatPlan"]!.DeepClone(),_ => null!);//any ETag, which is compared below
				using FormTreatPlanCurEdit form=OpenCurrent(TreatPlans.GetOne(_treatDb.TreatPlanNumInactive));
				WaitCurrent(moduleRig,form);
				List<long> listProcNums=WindowRig.Get<GridOD>(form,"gridTP").GetTags<Procedure>().Select(x => x.ProcNum).ToList();
				Assert.AreEqual(2,listProcNums.Count);
				JsonArray arrayProcedures=jsonObject["Procedures"]!.AsArray();
				arrayProcedures.Remove(arrayProcedures.First(x => (long)x!["ProcNum"]! ==listProcNums[0]));//completed meanwhile
				WindowRig.Get<Control>(form,"textNote").Text="Only the second";
				moduleRig.TakeCalls();
				WindowRig.Call(form,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,form.DialogResult);
				List<RecordedRequest> listRequests=moduleRig.Kit.Server.GetRequests().ToList();
				Assert.AreEqual("GET, POST",string.Join(", ",listRequests.Select(x => x.Method)));
				Assert.AreEqual("reread",listRequests[0].GetHeader("Openpms-Background"));
				Assert.AreEqual("\"plan-1\"",listRequests[1].GetHeader("If-Match"));
				JsonObject body=moduleRig.Kit.GetBody();
				Assert.AreEqual("Only the second",(string)body["Note"]!);
				Assert.IsFalse(body.ContainsKey("Heading"),"Only what changed.");
				CollectionAssert.AreEqual(new[] { listProcNums[1] },body["ProcNums"]!.AsArray().Select(x => (long)x!).ToList());
			});
		}

		private static void SetOnPlan(JsonObject jsonObject,long treatPlanNum,long procNum,bool isOnPlan) {
			JsonObject jsonObjectProcedure=jsonObject["Procedures"]!.AsArray().Select(x => x!.AsObject()).Single(x => (long)x["ProcNum"]! ==procNum);
			List<long> listTreatPlanNums=jsonObjectProcedure["TreatPlanNums"]!.AsArray().Select(x => (long)x!).Where(x => x!=treatPlanNum).ToList();
			if(isOnPlan) {
				listTreatPlanNums.Add(treatPlanNum);
			}
			jsonObjectProcedure["TreatPlanNums"]=new JsonArray(listTreatPlanNums.Select(x => (JsonNode)JsonValue.Create(x)).ToArray());
		}

		private static List<long> GetProcNums(FormTreatPlanCurEdit form,string grid) {
			return WindowRig.Get<GridOD>(form,grid).GetTags<Procedure>().Select(x => x.ProcNum).ToList();
		}

		///<summary>As staff move it with the arrow between the lists.</summary>
		private static void Move(FormTreatPlanCurEdit form,string grid,string button,long procNum) {
			GridOD gridOD=WindowRig.Get<GridOD>(form,grid);
			gridOD.SetAll(false);
			gridOD.SetSelected(GetProcNums(form,grid).IndexOf(procNum),true);
			WindowRig.Call(form,button);
		}

		private static string GetSent(JsonObject body) {
			return string.Join(",",body["ProcNums"]!.AsArray().Select(x => (long)x!).OrderBy(x => x));
		}

		///<summary>While the plan is open here a colleague puts a procedure on it and takes one off; the user puts another one on. All three are so afterwards. The colleague's came off, and the other one on again.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ACurrentPlan_KeepsWhatAColleaguePutOnIt_AndLeavesOffWhatTheyTookOff() {
			List<string> listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				long treatPlanNum=_treatDb.TreatPlanNumInactive;
				JsonObject jsonObject=GetEditAnswer(_treatDb.Tina.PatNum,treatPlanNum);
				moduleRig.Practice!.FuncGetEdit=(_,__) => jsonObject;
				moduleRig.SwitchSavesOn();
				moduleRig.Kit!.Lists.Serve(ApiOperations.SaveTreatPlanEdit,call => jsonObject["TreatPlan"]!.DeepClone(),_ => null!);
				using FormTreatPlanCurEdit form=OpenCurrent(TreatPlans.GetOne(treatPlanNum));
				WaitCurrent(moduleRig,form);
				List<long> listOnPlan=GetProcNums(form,"gridTP");
				List<long> listOthers=GetProcNums(form,"gridAll");
				Assert.AreEqual(2,listOnPlan.Count);
				SetOnPlan(jsonObject,treatPlanNum,listOthers[0],isOnPlan:true);
				SetOnPlan(jsonObject,treatPlanNum,listOnPlan[0],isOnPlan:false);
				Move(form,"gridAll","butLeft_Click",listOthers[1]);
				moduleRig.TakeCalls();
				WindowRig.Call(form,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,form.DialogResult);
				Assert.AreEqual(string.Join(",",new[] { listOnPlan[1],listOthers[0],listOthers[1] }.OrderBy(x => x)),GetSent(moduleRig.Kit.GetBody()));
			});
			Assert.AreEqual(0,listMessages.Count,string.Join(" | ",listMessages));
		}

		///<summary>No answer came, though the plan was saved: pressed again, the same request goes with the same key, and nothing is read before. Changed since, what this window had changed itself is not taken for a
		///colleague's.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ACurrentPlan_AfterASaveWithoutAnAnswer_SendsTheSameAgain_AndKnowsItsOwnChanges() {
			List<string> listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				long treatPlanNum=_treatDb.TreatPlanNumInactive;
				JsonObject jsonObject=GetEditAnswer(_treatDb.Tina.PatNum,treatPlanNum);
				moduleRig.Practice!.FuncGetEdit=(_,__) => jsonObject;
				moduleRig.SwitchSavesOn();
				moduleRig.Kit!.Lists.Serve(ApiOperations.SaveTreatPlanEdit,call => {
					List<long> listProcNums=call.Body["ProcNums"]!.AsArray().Select(x => (long)x!).ToList();
					foreach(long procNum in jsonObject["Procedures"]!.AsArray().Select(x => (long)x!["ProcNum"]!).ToList()) {
						SetOnPlan(jsonObject,treatPlanNum,procNum,listProcNums.Contains(procNum));
					}
					if(call.Body["Note"]!=null) {
						jsonObject["TreatPlan"]!["Note"]=call.Body["Note"]!.DeepClone();
					}
					return jsonObject["TreatPlan"]!.DeepClone();
				},_ => null!);
				foreach(bool isChangedSince in new[] { false,true }) {
					using FormTreatPlanCurEdit form=OpenCurrent(TreatPlans.GetOne(treatPlanNum));
					WaitCurrent(moduleRig,form);
					List<long> listOnPlan=GetProcNums(form,"gridTP");
					long procNumAdded=GetProcNums(form,"gridAll")[0];
					Move(form,"gridTP","butRight_Click",listOnPlan[0]);
					Move(form,"gridAll","butLeft_Click",procNumAdded);
					WindowRig.Get<Control>(form,"textNote").Text="Typed "+isChangedSince;
					moduleRig.TakeCalls();
					moduleRig.Kit.Lists.CountAnswersToLose=10;//also those of the transport's own retries
					WindowRig.Call(form,"butSave_Click");
					moduleRig.Kit.Lists.CountAnswersToLose=0;
					Assert.AreEqual(DialogResult.None,form.DialogResult);
					string sent=GetSent(moduleRig.Kit.GetBody());
					string key=moduleRig.Kit.Server.GetRequests().Last().GetHeader("Idempotency-Key");
					moduleRig.TakeCalls();
					if(isChangedSince) {//both back as they were
						Move(form,"gridAll","butLeft_Click",listOnPlan[0]);
						Move(form,"gridTP","butRight_Click",procNumAdded);
						WindowRig.Get<Control>(form,"textNote").Text="And more";
					}
					WindowRig.Call(form,"butSave_Click");
					Assert.AreEqual(DialogResult.OK,form.DialogResult);
					List<RecordedRequest> listRequests=moduleRig.Kit.Server.GetRequests().ToList();
					if(isChangedSince) {
						Assert.AreEqual("GET, POST",string.Join(", ",listRequests.Select(x => x.Method)));
						Assert.AreEqual(string.Join(",",listOnPlan.OrderBy(x => x)),GetSent(moduleRig.Kit.GetBody()));
						Assert.AreEqual("And more",(string?)moduleRig.Kit.GetBody()["Note"],"The note stored is this window's own, not a colleague's.");
						continue;
					}
					Assert.AreEqual("POST",string.Join(", ",listRequests.Select(x => x.Method)));
					Assert.AreEqual(sent,GetSent(moduleRig.Kit.GetBody()));
					Assert.AreEqual(key,listRequests[0].GetHeader("Idempotency-Key"));
				}
			});
			Assert.AreEqual(2,listMessages.Count,string.Join(" | ",listMessages));
		}

		///<summary>A colleague changed the note since: nothing is saved, and the window stays with what was typed.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ACurrentPlan_ChangedElsewhere_IsNotSaved_AndOneThatIsGoneCloses() {
			List<string> listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				JsonObject? jsonObject=GetEditAnswer(_treatDb.Tina.PatNum,_treatDb.TreatPlanNumInactive);
				moduleRig.Practice!.FuncGetEdit=(_,__) => jsonObject;
				moduleRig.SwitchSavesOn();
				using(FormTreatPlanCurEdit form=OpenCurrent(TreatPlans.GetOne(_treatDb.TreatPlanNumInactive))) {
					WaitCurrent(moduleRig,form);
					jsonObject!["TreatPlan"]!["Note"]="Another's";
					WindowRig.Get<Control>(form,"textNote").Text="Mine";
					moduleRig.TakeCalls();
					WindowRig.Call(form,"butSave_Click");
					Assert.AreEqual(DialogResult.None,form.DialogResult);
					Assert.AreEqual("Mine",WindowRig.Get<Control>(form,"textNote").Text);
					Assert.AreEqual(1,moduleRig.TakeCalls().Count,"Nothing was sent to be saved.");
				}
				jsonObject=null;
				using FormTreatPlanCurEdit formGone=OpenCurrent(TreatPlans.GetOne(_treatDb.TreatPlanNumInactive));
				moduleRig.WaitUntil(() => formGone.DialogResult==DialogResult.Cancel,"the end");
			});
			Assert.AreEqual(2,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[0],"was changed on another computer");
			StringAssert.Contains(listMessages[1],"no longer exists");
		}
		#endregion Edit Treatment Plan, a current one

		#region The discount plan of a patient
		private static JsonObject GetSubAnswer(DiscountPlanSub discountPlanSub) {
			JsonObject jsonObject=ApiRowValues.ToJson(ApiRowTables.Get<DiscountPlanSub>(),discountPlanSub);
			jsonObject["DiscountPlan"]=ApiRowValues.ToJson(ApiRowTables.Get<OpenPmsDentalBusiness.DiscountPlan>(),DiscountPlans.GetPlan(discountPlanSub.DiscountPlanNum));
			Patient patient=Patients.GetLim(discountPlanSub.PatNum);
			jsonObject["PatientName"]=ScreenPractice.ToNode(new PatientNames { PatNum=patient.PatNum,LName=patient.LName,FName=patient.FName,MiddleI=patient.MiddleI,Preferred=patient.Preferred });
			return jsonObject;
		}

		[TestMethod]
		[Timeout(180000)]
		public void TheDiscountPlanOfAPatient_OpensTheSame_BothWays_AndSaysWhenItWasChanged() {
			List<string> listMessages=WindowRig.Run(() => {
				List<string> listTexts=new List<string>();
				foreach(bool isApi in new[] { false,true }) {
					using ModuleRig moduleRig=new ModuleRig(isApi:isApi);
					DiscountPlanSub discountPlanSub=DiscountPlanSubs.GetSubForPat(_treatDb.Dave.PatNum);
					string path="/discountplansubs/"+discountPlanSub.DiscountSubNum;
					if(isApi) {
						moduleRig.Kit!.Lists.Documents[path]=GetSubAnswer(discountPlanSub);
						moduleRig.SwitchSavesOn();
						ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.InsuranceSetup;
						moduleRig.TakeCalls();
					}
					List<string> listCommands=Watch(() => {
						using FormDiscountPlanSubEdit form=Place(new FormDiscountPlanSubEdit { DiscountPlanSubCur=discountPlanSub });
						moduleRig.WaitUntil(() => WindowRig.Get<Control>(form,"textName").Text!="","the plan");
						moduleRig.Pump(50);
						listTexts.Add(GetTextOfWindow(form));
					});
					if(!isApi) {
						Assert.IsTrue(listCommands.Count>0,"The monitor sees today's questions.");
						continue;
					}
					Assert.AreEqual(0,listCommands.Count,string.Join("\n",listCommands));
					CollectionAssert.AreEqual(new[] { "GET "+path },moduleRig.TakeCalls());
					//Another plan since, then dropped
					moduleRig.Kit!.Lists.Documents[path]["DiscountPlanNum"]=discountPlanSub.DiscountPlanNum+1;
					for(int i=0;i<2;i++) {
						using FormDiscountPlanSubEdit form=Place(new FormDiscountPlanSubEdit { DiscountPlanSubCur=discountPlanSub });
						moduleRig.WaitUntil(() => form.DialogResult==DialogResult.Cancel,"the end");
						Assert.IsTrue(form.IsChangedElsewhere);
						moduleRig.Kit.Lists.Delete(path);
					}
				}
				Assert.AreEqual(listTexts[0],listTexts[1]);
				StringAssert.Contains(listTexts[1],"Example members");
				StringAssert.Contains(listTexts[1],"Sampleton, Dave");
			});
			Assert.AreEqual(2,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[0],"changed by another user");
			StringAssert.Contains(listMessages[1],"removed by another user");
		}
		#endregion The discount plan of a patient
	}
}
