// READS-TP (docs/port-notes/READS-TP.md, 2.1 and 2.4): Edit Treatment Plan of a saved plan, and what is printed, e-mailed or signed: the same read from the database and from the stand-in of the API, in one call and
// without a question to the database. Synthetic data only.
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
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using Crud=OpenPmsDentalBusiness.Crud;
using Procedure=OpenPmsDentalBusiness.Procedure;
using SheetPrinting=OpenPmsDental.SheetPrinting;
using TreatPlan=OpenPmsDentalBusiness.TreatPlan;

namespace OpenPmsApi.Tests {
	public partial class TreatModuleTests {
		#region Edit Treatment Plan
		///<summary>getTreatPlan, as the database has the plan now.</summary>
		private static JsonObject GetPlanAnswer(long treatPlanNum) {
			TreatPlan treatPlan=TreatPlans.GetOne(treatPlanNum);
			JsonObject jsonObject=ApiRowValues.ToJson(ApiRowTables.Get<TreatPlan>(),treatPlan);
			OpenPmsDentalBusiness.Patient? patient=treatPlan.ResponsParty==0 ? null : Patients.GetLim(treatPlan.ResponsParty);
			jsonObject["ResponsPartyName"]=patient==null ? null : ScreenPractice.ToNode(new PatientNames { PatNum=patient.PatNum,LName=patient.LName,FName=patient.FName,MiddleI=patient.MiddleI,Preferred=patient.Preferred });
			jsonObject["Document"]=null;
			jsonObject["DateTDeclined"]=null;
			jsonObject["TreatPlanNumChosen"]=null;
			return jsonObject;
		}

		private static string GetPath(long treatPlanNum) {
			return "/treatplans/"+treatPlanNum;
		}

		private static FormTreatPlanEdit OpenPlan(TreatPlan treatPlan) {
			FormTreatPlanEdit formTreatPlanEdit=new FormTreatPlanEdit(treatPlan) { StartPosition=FormStartPosition.Manual,Location=new Point(-6000,0),ShowInTaskbar=false };
			formTreatPlanEdit.Show();
			return formTreatPlanEdit;
		}

		private static bool IsFilled(FormTreatPlanEdit formTreatPlanEdit) {
			return WindowRig.Get<Control>(formTreatPlanEdit,"textDateTP").Text!="";
		}

		private static string GetTextOfWindow(Control control) {
			return string.Join("\n",control.Controls.Cast<Control>().Where(x => !(x is OpenPmsDental.UI.ScreenNoticePanel)).OrderBy(x => x.Name,StringComparer.Ordinal).Select(x => x.Name+": "+x.Text+(x.Enabled ? "" : " (off)")
				+(x.Visible ? "" : " (hidden)")+(x is TextBoxBase textBoxBase && textBoxBase.ReadOnly ? " (read-only)" : "")+"\n"+GetTextOfWindow(x)));
		}

		[TestMethod]
		[Timeout(240000)]
		public void ASavedPlan_OpensTheSame_FromTheDatabase_AndFromTheApi() {
			WindowRig.Run(() => {
				ScratchDb.Connect(_dbName);
				TreatPlan treatPlanDeclined=TreatPlans.GetOne(_treatDb.TreatPlanNumDeclined);
				TreatPlan treatPlanWithDoc=treatPlanDeclined.Copy();
				treatPlanWithDoc.DocNum=987654;//its document is gone
				TreatPlans.Update(treatPlanWithDoc,treatPlanDeclined);
				try {
					List<string>[] arrayTexts=new[] { new List<string>(),new List<string>() };
					foreach(bool isApi in new[] { false,true }) {
						using ModuleRig moduleRig=new ModuleRig(isApi:isApi);
						foreach(long treatPlanNum in new[] { _treatDb.TreatPlanNumSigned,_treatDb.TreatPlanNumDeclined }) {
							TreatPlan treatPlan=TreatPlans.GetOne(treatPlanNum);
							if(isApi) {
								moduleRig.Kit!.Lists.Documents[GetPath(treatPlanNum)]=GetPlanAnswer(treatPlanNum);
								moduleRig.SwitchSavesOn();
								moduleRig.TakeCalls();
							}
							List<string> listCommands=Watch(() => {
								using FormTreatPlanEdit formTreatPlanEdit=OpenPlan(treatPlan);
								moduleRig.WaitUntil(() => IsFilled(formTreatPlanEdit),"the plan");
								moduleRig.Pump(50);
								arrayTexts[isApi ? 1 : 0].Add(GetTextOfWindow(formTreatPlanEdit));
							});
							if(isApi) {
								Assert.AreEqual(0,listCommands.Count,string.Join("\n",listCommands));
								CollectionAssert.AreEqual(new[] { "GET "+GetPath(treatPlanNum) },moduleRig.TakeCalls());
							}
							else {
								Assert.IsTrue(listCommands.Count>0,"The monitor sees today's questions.");
							}
						}
					}
					Assert.AreEqual(arrayTexts[0][0],arrayTexts[1][0]);
					Assert.AreEqual(arrayTexts[0][1],arrayTexts[1][1]);
					StringAssert.Contains(arrayTexts[1][0],"Signed plan");
					StringAssert.Contains(arrayTexts[1][0],"Sampleton, Dave");
					StringAssert.Contains(arrayTexts[1][1],"(Missing Document)");
				}
				finally {
					ScratchDb.Connect(_dbName);
					TreatPlans.Update(treatPlanDeclined,treatPlanWithDoc);
				}
			});
		}

		///<summary>Nothing can be typed or saved before the plan is there; a stored copy without its file is said.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ASavedPlan_WhileItIsOnTheWay_TakesNothing_AndSaysThatItsFileIsGone() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				JsonObject jsonObject=GetPlanAnswer(_treatDb.TreatPlanNumDeclined);
				jsonObject["DocNum"]=5;
				jsonObject["Document"]=new JsonObject { ["DocNum"]=5,["Description"]="Sample copy",["IsFileThere"]=false };
				moduleRig.Kit!.Lists.Documents[GetPath(_treatDb.TreatPlanNumDeclined)]=jsonObject;
				using FormTreatPlanEdit formTreatPlanEdit=OpenPlan(TreatPlans.GetOne(_treatDb.TreatPlanNumDeclined));
				Assert.IsFalse(IsFilled(formTreatPlanEdit),"The window does not wait for the answer.");
				Assert.IsFalse(WindowRig.Get<Control>(formTreatPlanEdit,"butSave").Enabled);
				Assert.IsFalse(WindowRig.Get<Control>(formTreatPlanEdit,"textNote").Enabled);
				moduleRig.WaitUntil(() => IsFilled(formTreatPlanEdit),"the plan");
				Assert.IsTrue(WindowRig.Get<Control>(formTreatPlanEdit,"butSave").Enabled);
				Assert.IsTrue(WindowRig.Get<Control>(formTreatPlanEdit,"textNote").Enabled);
				Assert.AreEqual("Sample copy (Unreachable File)",WindowRig.Get<Control>(formTreatPlanEdit,"textDocument").Text);
				Assert.IsFalse(WindowRig.Get<Control>(formTreatPlanEdit,"butDocumentView").Enabled);
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void ASavedPlanThatIsGone_IsSaid_AndTheWindowCloses() {
			List<string> listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.Kit!.Lists.Delete(GetPath(_treatDb.TreatPlanNumDeclined));
				using FormTreatPlanEdit formTreatPlanEdit=OpenPlan(TreatPlans.GetOne(_treatDb.TreatPlanNumDeclined));
				moduleRig.WaitUntil(() => formTreatPlanEdit.DialogResult==DialogResult.Cancel,"the end");
			});
			StringAssert.Contains(listMessages.Single(),"was deleted by someone else");
		}
		#endregion Edit Treatment Plan

		#region Paper
		private static List<string> Watch(Action action) {
			List<string> listCommands=new List<string>();
			QueryMonitor queryMonitor=new QueryMonitor { IsMonitoring=true };
			queryMonitor.Fired+=e => {
				if(e.Tag is DbQueryObj dbQueryObj) {
					lock(listCommands) {
						listCommands.Add(dbQueryObj.Command);
					}
				}
			};
			QueryMonitor.Monitor=queryMonitor;
			try {
				action();
			}
			finally {
				QueryMonitor.Monitor=null;
			}
			return listCommands;
		}

		///<summary>The signature, the rows and the tooth chart of one call are those of the database; the chart is drawn without asking it.</summary>
		[TestMethod]
		[Timeout(240000)]
		public void WhatIsPrinted_IsReadInOneCall_AndDrawnTheSame() {
			WindowRig.Run(() => {
				ScratchDb.Connect(_dbName);
				Procedure procedureLingual=Procedures.Refresh(_treatDb.Tina.PatNum).First(x => x.ToothNum=="19" && x.ProcStatus==ProcStat.TP);
				Procedure procedureOld=procedureLingual.Copy();
				procedureLingual.Surf="L";
				Procedures.Update(procedureLingual,procedureOld);
				ProcLingualClassVs.Set(procedureLingual.ProcNum,true);
				long toothInitialNum=Crud.ToothInitialCrud.Insert(new ToothInitial { PatNum=_treatDb.Tina.PatNum,ToothNum="14",InitialType=ToothInitialType.Missing,DrawingSegment="",DrawText="" });
				try {
					using ModuleRig moduleRig=new ModuleRig(isApi:true);
					moduleRig.SwitchSavesOn();
					moduleRig.Show(_treatDb.Tina);
					foreach(long treatPlanNum in new[] { _treatDb.TreatPlanNumSigned,_treatDb.TreatPlanNumActive }) {
						moduleRig.ClickPlan(treatPlanNum);
						moduleRig.TakeCalls();
						bool isSaved=treatPlanNum==_treatDb.TreatPlanNumSigned;
						Assert.AreEqual(true,moduleRig.Call("TryReadPaper"));
						RecordedRequest recordedRequest=moduleRig.Kit!.Server.GetRequests().Single();
						StringAssert.Contains(recordedRequest.PathAndQuery,"TreatPlanNum="+treatPlanNum);
						StringAssert.Contains(recordedRequest.PathAndQuery,"ToothChart");
						Assert.AreEqual(isSaved,recordedRequest.PathAndQuery.Contains("Signatures",StringComparison.Ordinal));
						Assert.AreNotEqual("",recordedRequest.GetHeader("Openpms-Background"),"The patient is open already.");
						TreatPlan treatPlan=moduleRig.Plans[moduleRig.Grid("gridPlans").SelectedIndices.Single()];
						ToothChartFacts toothChartFacts=((OpenPmsDentalBusiness.Api.TreatPlansArea.TreatPlanModuleData)moduleRig.GetField("_treatPlanPaper")!).ToothChart!;
						if(isSaved) {
							TreatPlan treatPlanDb=TreatPlans.GetOne(treatPlanNum);
							Assert.AreEqual(treatPlanDb.Signature,treatPlan.Signature);
							Assert.AreEqual(treatPlanDb.SignatureText,treatPlan.SignatureText);
							Assert.AreEqual(treatPlanDb.DateTSigned,treatPlan.DateTSigned);
							Assert.IsFalse(treatPlan.HasSignatureUnread);
							List<ProcTP> listProcTPs=(List<ProcTP>)moduleRig.Call("GetRowsForPaper",treatPlan)!;
							List<ProcTP> listProcTPsDb=ProcTPs.RefreshForTP(treatPlanNum);
							Assert.AreEqual(3,listProcTPs.Count);
							CollectionAssert.AreEqual(listProcTPsDb.Select(x => ApiRowValues.ToJson(ApiRowTables.Get<ProcTP>(),x).ToJsonString()).ToList(),
								listProcTPs.Select(x => ApiRowValues.ToJson(ApiRowTables.Get<ProcTP>(),x).ToJsonString()).ToList());
							Assert.AreEqual(OpenPmsDentalBusiness.TreatPlans.GetKeyDataForSignatureHash(treatPlanDb,listProcTPsDb),OpenPmsDentalBusiness.TreatPlans.GetKeyDataForSignatureHash(treatPlan,listProcTPs));
						}
						Assert.IsTrue(toothChartFacts.HashSetLingualClassV.Contains(procedureLingual.ProcNum));
						foreach(bool isCompletedShown in new[] { false,true }) {
							using Bitmap bitmapDb=(Bitmap)SheetPrinting.GetToothChartHelper(_treatDb.Tina.PatNum,isCompletedShown,treatPlan);
							Bitmap? bitmapApi=null;
							List<string> listCommands=Watch(() => bitmapApi=(Bitmap)SheetPrinting.GetToothChartHelper(_treatDb.Tina.PatNum,isCompletedShown,treatPlan,toothChartFacts:toothChartFacts));
							Assert.AreEqual(0,listCommands.Count,string.Join("\n",listCommands));
							Assert.AreEqual("",Compare(bitmapDb,bitmapApi!));
							bitmapApi!.Dispose();
						}
					}
				}
				finally {
					ScratchDb.Connect(_dbName);
					Crud.ToothInitialCrud.Delete(toothInitialNum);
					ProcLingualClassVs.Set(procedureLingual.ProcNum,false);
					Procedures.Update(procedureOld,procedureLingual);
				}
			});
		}

		///<summary>Which columns the sheet's grid is measured with is the plan's own type, as it is drawn: nobody is asked whether the patient has a discount plan now.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void TheSheetOfAPlan_IsMeasuredByThePlansOwnType_WithoutAskingForADiscountPlan() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.Show(_treatDb.Tina);
				moduleRig.ClickPlan(_treatDb.TreatPlanNumSigned);
				TreatPlan treatPlan=TreatPlans.GetOne(_treatDb.TreatPlanNumSigned);
				treatPlan.ListProcTPs=ProcTPs.RefreshForTP(treatPlan.TreatPlanNum);
				foreach(TreatPlanType treatPlanType in new[] { TreatPlanType.Insurance,TreatPlanType.Discount }) {
					treatPlan.TPType=treatPlanType;
					Sheet? sheet=null;
					List<string> listCommands=Watch(() => sheet=(Sheet)moduleRig.Call("TreatPlanToSheet",treatPlan)!);
					Assert.IsTrue(sheet!.SheetFields.Single(x => x.FieldName=="TreatPlanMain").Height>0);
					Assert.IsFalse(listCommands.Exists(x => x.Contains("discountplansub",StringComparison.OrdinalIgnoreCase)),treatPlanType.ToString());
				}
			});
		}

		///<summary>Email, Print and Sign measure the paper, draw it, and draw it once more for the copy that is stored: the coverage and the procedures behind its grids are read for the first of them only.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void OnePaper_ReadsWhatIsBehindItsGridsOnce_HoweverOftenItIsDrawn() {
			WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.Show(_treatDb.Tina);
				moduleRig.ClickPlan(_treatDb.TreatPlanNumSigned);
				TreatPlan treatPlan=TreatPlans.GetOne(_treatDb.TreatPlanNumSigned);
				treatPlan.ListProcTPs=ProcTPs.RefreshForTP(treatPlan.TreatPlanNum);
				static List<string> OfGrids(List<string> listCommands) => listCommands.Where(x => new[] { "FROM patplan","FROM procedurelog","FROM benefit","FROM inssub" }.Any(y => x.Contains(y,StringComparison.OrdinalIgnoreCase))).ToList();
				Sheet? sheet=null;
				Assert.AreNotEqual(0,OfGrids(Watch(() => sheet=(Sheet)moduleRig.Call("TreatPlanToSheet",treatPlan)!)).Count,"This test looks for the wrong words.");
				string[] arrayGrids=new[] { "TreatPlanMain","TreatPlanBenefitsFamily","TreatPlanBenefitsIndividual" }.Where(x => sheet!.SheetFields.Exists(y => y.FieldName==x)).ToArray();
				CollectionAssert.AreEquivalent(arrayGrids,sheet!.DictTreatPlanTables.Keys.ToArray());
				List<string> listAgain=OfGrids(Watch(() => {
					for(int i=0;i<2;i++) {
						string path=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"opms-test-paper-"+Guid.NewGuid().ToString("N")+".pdf");
						try {
							moduleRig.Call("SaveTreatPlanPdf",sheet,path);
							Assert.IsTrue(new System.IO.FileInfo(path).Length>0);
						}
						finally {
							System.IO.File.Delete(path);
						}
					}
				}));
				Assert.AreEqual(0,listAgain.Count,string.Join("\n",listAgain));
				Assert.IsNull(sheet.Copy().DictTreatPlanTables,"Another paper, whose plan can be another one.");
				Assert.AreNotEqual(0,OfGrids(Watch(() => moduleRig.Call("TreatPlanToSheet",treatPlan))).Count,"The next paper reads what is there then.");
			});
		}

		///<summary>A saved plan with a row of a patient who is gone: the module does not show it, as before; the paper and the signature have every row of the plan.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ARowOfAPatientWhoIsGone_IsNotInTheModule_ButOnThePaper_AndInTheSignature() {
			WindowRig.Run(() => {
				ScratchDb.Connect(_dbName);
				long treatPlanNum=_treatDb.TreatPlanNumSigned;
				long procTPNum=Crud.ProcTPCrud.Insert(new ProcTP { TreatPlanNum=treatPlanNum,PatNum=987654,ItemOrder=1,ProcCode=TreatDb.CROWN,Descript="Of somebody else",FeeAmt=70,PatAmt=70,ToothNumTP="",Surf="",Prognosis="",Dx="",ProcAbbr="" });
				try {
					List<string> listTexts=new List<string>();
					foreach(bool isApi in new[] { false,true }) {
						using ModuleRig moduleRig=new ModuleRig(isApi:isApi);
						if(isApi) {
							moduleRig.SwitchSavesOn();
						}
						moduleRig.Show(_treatDb.Tina);
						moduleRig.ClickPlan(treatPlanNum);
						listTexts.Add(moduleRig.GetText());
						if(!isApi) {
							continue;
						}
						moduleRig.TakeCalls();
						Assert.AreEqual(true,moduleRig.Call("TryReadPaper"));
						RecordedRequest recordedRequest=moduleRig.Kit!.Server.GetRequests().Single();
						StringAssert.Contains(recordedRequest.PathAndQuery,"SavedRows");
						StringAssert.Contains(recordedRequest.PathAndQuery,"Signatures");
						TreatPlan treatPlan=moduleRig.Plans[moduleRig.Grid("gridPlans").SelectedIndices.Single()];
						List<ProcTP> listProcTPs=(List<ProcTP>)moduleRig.Call("GetRowsForPaper",treatPlan)!;
						List<ProcTP> listProcTPsDb=ProcTPs.RefreshForTP(treatPlanNum);
						Assert.IsTrue(listProcTPs.Exists(x => x.ProcTPNum==procTPNum));
						CollectionAssert.AreEqual(listProcTPsDb.Select(x => x.ProcTPNum).ToList(),listProcTPs.Select(x => x.ProcTPNum).ToList());
						string keyData=OpenPmsDentalBusiness.TreatPlans.GetKeyDataForSignatureHash(TreatPlans.GetOne(treatPlanNum),listProcTPsDb);
						Assert.AreEqual(keyData,OpenPmsDentalBusiness.TreatPlans.GetKeyDataForSignatureHash(treatPlan,listProcTPs));
						StringAssert.Contains(keyData,"Of somebody else","The signature is of all rows.");
					}
					Assert.AreEqual(listTexts[0],listTexts[1]);
					Assert.IsFalse(listTexts[1].Contains("Of somebody else",StringComparison.Ordinal));
				}
				finally {
					ScratchDb.Connect(_dbName);
					Crud.ProcTPCrud.Delete(procTPNum);
				}
			});
		}

		///<summary>Deleted by somebody else since the module was read: it is said, nothing is printed, and the module is brought again.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void APlanThatIsGone_IsNotPrinted() {
			List<string> listMessages=WindowRig.Run(() => {
				using ModuleRig moduleRig=new ModuleRig(isApi:true);
				moduleRig.SwitchSavesOn();
				moduleRig.Show(_treatDb.Tina);
				moduleRig.ClickPlan(_treatDb.TreatPlanNumDeclined);
				JsonArray arrayPlans=moduleRig.DictAnswers[(_treatDb.Tina.PatNum,DateTime.Today)]["TreatPlans"]!.AsArray();
				arrayPlans.Remove(arrayPlans.First(x => (long)x!["TreatPlanNum"]! ==_treatDb.TreatPlanNumDeclined));
				moduleRig.Practice!.Change();
				Assert.AreEqual(false,moduleRig.Call("TryReadPaper"));
				Assert.IsNull(moduleRig.GetField("_treatPlanPaper"));
			});
			StringAssert.Contains(listMessages.Single(),"was deleted by someone else");
		}
		#endregion Paper
	}
}
