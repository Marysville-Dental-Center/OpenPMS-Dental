// MA-ROUTE-INS (docs/specs/api-insurance-setup.md, section 3.8, S17 and S18): fees, fee schedules, groups and the fee tools once insurance setup is routed, against the fake
// API: the request, the rows afterwards, a refusal, a lost answer. Synthetic fees only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.InsuranceSetup;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class InsuranceFeesTests {
		private InsuranceKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new InsuranceKit();
		}

		[TestCleanup]
		public void TestCleanup() {
			_kit.Dispose();
		}

		private static Fee MakeFee(long feeNum,long codeNum,double amount) {
			return new Fee { FeeNum=feeNum,FeeSched=4,CodeNum=codeNum,Amount=amount,SecDateTEdit=new DateTime(2026,12,1,9,0,0) };
		}

		[TestMethod]
		public void Fee_IsAddedChangedAndDeleted() {
			Fee fee=new Fee { FeeSched=4,CodeNum=2,Amount=55.5 };
			Fees.Insert(fee);
			Assert.AreNotEqual(0,fee.FeeNum);
			Fee feeOld=fee.Copy();
			fee.Amount=60;
			Fees.Update(fee,feeOld);
			Assert.AreEqual("{\"Amount\":60}",_kit.GetBody());
			_kit.Rows.ChangeElsewhere(ApiRowTables.Get<Fee>(),fee.FeeNum,"Amount",61m);
			feeOld=fee.Copy();
			fee.Amount=62;
			Assert.Throws<ApplicationException>(() => Fees.Update(fee,feeOld),"Changed elsewhere.");
			Assert.AreEqual(61m,(decimal)_kit.Get<Fee>(fee.FeeNum)!["Amount"]!);
			Fees.Delete(fee);
			Assert.IsNull(_kit.Get<Fee>(fee.FeeNum));
		}

		///<summary>Edit Fee opened from Edit Claim Procedure: its two audit entries, and no fee is stored for a code without one.</summary>
		[TestMethod]
		public void FeeWindowOpened_IsLogged_AndStoresNoFee() {
			_kit.Serve(ApiOperations.LogFeeWindowOpened,"{\"FeeNum\":0}");
			FeeCalls.LogWindowOpened(2,4,0,3);
			Assert.AreEqual("{\"CodeNum\":2,\"FeeSched\":4,\"ProvNum\":3}",InsuranceKit.Sorted(_kit.GetBody()));
			_kit.AssertRequests("POST /fees/WindowOpened");
			CollectionAssert.Contains(ApiRouting.GetOperationIds(ApiArea.InsuranceSetup).ToList(),"logFeeWindowOpened");
		}

		///<summary>The fees typed in the Procedure Codes window: new, changed and deleted in one request, all or none.</summary>
		[TestMethod]
		public void FeesOfTheGrid_GoInOneRequest_AndANewOneGetsItsKey() {
			List<JsonObject> listBodies=_kit.Serve(ApiOperations.SaveFees,"{\"Deleted\":1,\"FeeNums\":[71,21,null],\"Inserted\":1,\"Updated\":1}");
			List<Fee> listFeesDb=new List<Fee> { MakeFee(20,1,10),MakeFee(21,2,20),MakeFee(22,3,30) };
			List<Fee> listFeesNew=new List<Fee> { MakeFee(20,1,10),MakeFee(21,2,25),MakeFee(0,4,40) };
			Assert.IsTrue(Fees.SynchList(listFeesNew,listFeesDb));
			_kit.AssertRequests("POST /fees/Save");
			JsonArray fees=listBodies.Single()["Fees"]!.AsArray();
			Assert.AreEqual((3,4L,40m),(fees.Count,(long)fees[0]!["CodeNum"]!,(decimal)fees[0]!["Amount"]!));
			Assert.AreEqual((21L,25m),((long)fees[1]!["FeeNum"]!,(decimal)fees[1]!["Amount"]!));
			Assert.AreEqual((22L,true),((long)fees[2]!["FeeNum"]!,fees[2]!["Amount"]==null),"Without an amount it is deleted.");
			StringAssert.StartsWith((string?)fees[1]!["SecDateTEdit"],"2026-12-01T09:00:00","As it was read, so that a change made elsewhere is refused.");
			Assert.AreEqual(71,listFeesNew[2].FeeNum);
			Assert.IsFalse(Fees.SynchList(listFeesDb.Select(x => x.Copy()).ToList(),listFeesDb),"Nothing changed.");
			_kit.AssertRequests();
		}

		///<summary>With a fee schedule group the window changes the group's other clinics' rows along with the fee typed. The API does that itself and logs each fee it is sent,
		///so only the ones typed go, in the order they were typed: the audit trail has the entries it always had.</summary>
		[TestMethod]
		public void FeesOfTheGrid_WithAGroup_OnlyTheTypedOnesGo_InTheirOrder() {
			List<JsonObject> listBodies=_kit.Serve(ApiOperations.SaveFees,"{\"Deleted\":1,\"FeeNums\":[71,21,null],\"Inserted\":1,\"Updated\":1}");
			Fee MakeOfClinic(long feeNum,long codeNum,double amount,long clinicNum) {
				Fee fee=MakeFee(feeNum,codeNum,amount);
				fee.ClinicNum=clinicNum;
				return fee;
			}
			List<Fee> listFeesDb=new List<Fee> { MakeOfClinic(21,2,20,1),MakeOfClinic(22,2,20,2),MakeOfClinic(23,3,30,1),MakeOfClinic(24,3,30,2) };
			List<Fee> listFeesNew=new List<Fee> { MakeOfClinic(21,2,25,1),MakeOfClinic(22,2,25,2),MakeOfClinic(0,4,40,1),MakeOfClinic(0,4,40,2) };
			Assert.IsTrue(FeeCalls.SaveList(listFeesNew,listFeesDb,new List<Fee> { listFeesNew[2],listFeesNew[0],listFeesDb[2] }));
			JsonArray fees=listBodies.Single()["Fees"]!.AsArray();
			Assert.AreEqual(3,fees.Count,"Not the second clinic's.");
			Assert.AreEqual((40d,25d,23L),(fees[0]!["Amount"]!.GetValue<double>(),fees[1]!["Amount"]!.GetValue<double>(),fees[2]!["FeeNum"]!.GetValue<long>()));
			Assert.IsFalse(FeeCalls.SaveList(listFeesNew,listFeesNew.Select(x => x.Copy()).ToList(),new List<Fee> { listFeesNew[0] }),"Typed and changed back.");
		}

		[TestMethod]
		public void FeesOfTheGrid_Refused_StayAsTyped_AndALostAnswerIsNoSecondSave() {
			_kit.Serve(ApiOperations.SaveFees,"{\"Deleted\":0,\"FeeNums\":[71],\"Inserted\":1,\"Updated\":0}");
			List<Fee> listFeesNew=new List<Fee> { MakeFee(0,4,40) };
			_kit.Lists.RefusalNext=InsuranceKit.Refused(409,"fee_changed","A fee was changed on another computer.");
			ApplicationException ex=Assert.Throws<ApplicationException>(() => Fees.SynchList(listFeesNew,new List<Fee>()));
			InsuranceKit.AssertSays("A fee was changed on another computer.",ex);
			Assert.AreEqual((0L,40d),(listFeesNew[0].FeeNum,listFeesNew[0].Amount));
			_kit.TakeRequests();
			_kit.Lists.CountAnswersToLose=1;
			try {
				Fees.SynchList(listFeesNew,new List<Fee>());
			}
			catch(ApplicationException) {
				Fees.SynchList(listFeesNew,new List<Fee>());
			}
			Assert.AreEqual(71,listFeesNew[0].FeeNum);
			Assert.AreEqual(1,_kit.Server.GetRequests().Select(x => x.GetHeader("Idempotency-Key")).Distinct().Count());
		}

		[TestMethod]
		public void FeeSchedules_AreSaved_AndTradePlacesInOneRequest() {
			FeeSched feeSched=InsuranceKit.Filled(new FeeSched { Description="Example UCR",FeeSchedType=FeeScheduleType.Normal,ItemOrder=0 });
			FeeScheds.Insert(feeSched);
			Assert.AreNotEqual(0,feeSched.FeeSchedNum);
			FeeSched feeSchedOld=feeSched.Copy();
			feeSched.IsHidden=true;
			FeeScheds.Update(feeSched,feeSchedOld);
			Assert.AreEqual("{\"IsHidden\":true}",_kit.GetBody());
			_kit.TakeRequests();
			List<JsonObject> listBodies=_kit.Serve(ApiOperations.ReorderFeeScheds);
			FeeSched feeSched1=new FeeSched { FeeSchedNum=1,ItemOrder=3 };
			FeeSched feeSched2=new FeeSched { FeeSchedNum=2,ItemOrder=4 };
			FeeScheds.SwapItemOrder(feeSched1,feeSched2);
			Assert.AreEqual((4,3),(feeSched1.ItemOrder,feeSched2.ItemOrder));
			_kit.AssertRequests("POST /feescheds/Reorder");
			StringAssert.Contains(listBodies.Single().ToJsonString(),"\"FeeSchedNum\":1,\"ItemOrder\":4");
			_kit.Serve(ApiOperations.CleanUpFeeScheds,"{\"Count\":2}");
			Assert.AreEqual(2,FeeScheds.CleanupAllowedScheds());
			_kit.Serve(ApiOperations.HideUnusedFeeScheds,"{\"Count\":3}");
			Assert.AreEqual(3,FeeScheds.HideUnusedScheds());
			_kit.Serve(ApiOperations.GenerateAllowedFeeScheds,"{\"Count\":4}");
			Assert.AreEqual(4,InsPlans.GenerateAllowedFeeSchedules());
		}

		[TestMethod]
		public void FeeSchedNote_IsSavedAndDeleted() {
			FeeSchedNote feeSchedNote=InsuranceKit.Filled(new FeeSchedNote { FeeSchedNum=4,Note="Synthetic note." });
			FeeSchedNotes.Insert(feeSchedNote);
			FeeSchedNote feeSchedNoteOld=feeSchedNote.Copy();
			feeSchedNote.Note="Another.";
			FeeSchedNotes.Update(feeSchedNote,feeSchedNoteOld);
			Assert.AreEqual("{\"Note\":\"Another.\"}",_kit.GetBody());
			FeeSchedNotes.MakeLogEntry(feeSchedNote,"changed");//the API's line
			FeeSchedNotes.Delete(feeSchedNote.FeeSchedNoteNum);
			Assert.IsNull(_kit.Get<FeeSchedNote>(feeSchedNote.FeeSchedNoteNum));
		}

		[TestMethod]
		public void Group_IsSavedWithItsClinics_AndTheirFees() {
			List<JsonObject> listBodies=_kit.Serve(ApiOperations.SaveFeeSchedGroup,"{\"FeeSchedGroupNum\":81,\"Description\":\"North\",\"FeeSchedNum\":4,\"ClinicNums\":\"1,2\"}");
			FeeSchedGroup feeSchedGroup=new FeeSchedGroup { IsNew=true };
			FeeCalls.SaveGroup(feeSchedGroup,"North",4,new List<long> { 1,2 },clinicNumFrom:1);
			Assert.AreEqual("{\"ClinicNums\":[1,2],\"CopyFromClinicNum\":1,\"Description\":\"North\",\"FeeSchedNum\":4}",InsuranceKit.Sorted(listBodies.Single()));
			Assert.AreEqual((81L,"North",4L,2),(feeSchedGroup.FeeSchedGroupNum,feeSchedGroup.Description,feeSchedGroup.FeeSchedNum,feeSchedGroup.ListClinicNumsAll.Count));
			Assert.IsFalse(feeSchedGroup.IsNew);
		}

		#region The fee tools
		private static string MakeRun(string state,int inserted=0,string message="") {
			return "{\"Deleted\":0,\"Done\":1,\"FeeScheds\":1,\"Inserted\":"+inserted+",\"Message\":\""+message+"\",\"Procedures\":0,\"RunNum\":91,\"Skipped\":0,\"State\":\""+state
				+"\",\"Total\":2,\"Unchanged\":0,\"Updated\":0}";
		}

		[TestMethod]
		public void Tool_IsStarted_FollowedAndCounted() {
			List<JsonObject> listBodies=_kit.Serve(ApiOperations.StartFeeToolRun,MakeRun("Running"));
			_kit.Lists.Documents["/fees/ToolRuns/91"]=JsonNode.Parse(MakeRun("Done",inserted:5))!.AsObject();
			List<string> listProgress=new List<string>();
			FeeToolRun feeToolRun=FeeTools.Follow(FeeTools.Start(new FeeToolRunStart { Kind=FeeTools.Clear,FeeSched=4 }),x => listProgress.Add(x.Done+"/"+x.Total));
			Assert.AreEqual((5,"1/2",""),(feeToolRun.Inserted,listProgress.Single(),FeeTools.GetStoppedText(feeToolRun)));
			Assert.AreEqual("{\"FeeSched\":4,\"Kind\":\"Clear\"}",InsuranceKit.Sorted(listBodies.Single()));
			_kit.AssertRequests("POST /fees/ToolRuns","GET /fees/ToolRuns/91");
		}

		///<summary>A tool cancelled stops between two fees; what it had written stays, and staff are told how much.</summary>
		[TestMethod]
		public void Tool_Cancelled_SaysHowManyFeesItWrote() {
			_kit.Serve(ApiOperations.StartFeeToolRun,MakeRun("Running"));
			_kit.Serve(ApiOperations.CancelFeeToolRun,MakeRun("Cancelled",inserted:3));
			FeeToolRun feeToolRun=FeeTools.Follow(FeeTools.Start(new FeeToolRunStart { Kind=FeeTools.Clear,FeeSched=4 }),null,() => true);
			_kit.AssertRequests("POST /fees/ToolRuns","POST /fees/ToolRuns/91/Cancel");
			StringAssert.Contains(FeeTools.GetStoppedText(feeToolRun)," 3");
		}

		[TestMethod]
		public void Tool_AsksWhatTheApiAsks_AndNoStartsNothing() {
			_kit.Serve(ApiOperations.StartFeeToolRun,MakeRun("Done"));
			_kit.Lists.RefusalNext=InsuranceKit.Question(FeeTools.CodeOnlyOverrides,"Only one fee is the clinic's own. Go on?");
			Assert.ThrowsExactly<ApiConfirmDeclinedException>(() => FeeTools.Start(new FeeToolRunStart { Kind=FeeTools.UpdateFees },null,x => null));
			_kit.Lists.RefusalNext=InsuranceKit.Question(FeeTools.CodeOnlyOverrides,"Only one fee is the clinic's own. Go on?");
			FeeTools.Start(new FeeToolRunStart { Kind=FeeTools.UpdateFees },null,x => "No");
			Assert.AreEqual("{\""+FeeTools.CodeOnlyOverrides+"\":\"No\"}",JsonNode.Parse(_kit.GetBody())!["Answers"]!.ToJsonString());
			//A failed run without a window
			_kit.Serve(ApiOperations.StartFeeToolRun,MakeRun("Failed",message:"The practice's database did not answer."));
			ApplicationException ex=Assert.Throws<ApplicationException>(() => FeeTools.Run(new FeeToolRunStart { Kind=FeeTools.Copy }));
			StringAssert.Contains(InsuranceCalls.GetUserText(ex),"The practice's database did not answer.");
		}

		[TestMethod]
		public void AFeeFile_IsReadAsBefore() {
			List<FeeToolRunStartLinesItem> listLines=FeeTools.ToLines(new[] { "D0120\t55.50","D0140\t","\t5" });
			Assert.AreEqual(2,listLines.Count,"A line without a code is no fee.");
			Assert.AreEqual(("D0120",(decimal?)55.5m),(listLines[0].ProcCode,listLines[0].Amount));
			Assert.AreEqual(("D0140",(decimal?)null),(listLines[1].ProcCode,listLines[1].Amount));
			listLines=FeeTools.ToLines(new[] { "D0120\t55.50","D0120\t60","D0140\t5" },new DateTime(2026,1,1));
			Assert.AreEqual("D0120 55.5, D0140 5",string.Join(", ",listLines.Select(x => x.ProcCode+" "+x.Amount!.Value.ToString("0.##",System.Globalization.CultureInfo.InvariantCulture))),
				"The first of a code and date counts, also when a long file goes in several runs.");
		}

		///<summary>Global Update Fees: the progress window says what it always said, and the run is the clinic's.</summary>
		[TestMethod]
		public void UpdateFees_OfAClinic_ReportsInTheToolsOwnWords() {
			List<JsonObject> listBodies=_kit.Serve(ApiOperations.StartFeeToolRun,MakeRun("Running"));
			_kit.Lists.Documents["/fees/ToolRuns/91"]=JsonNode.Parse(MakeRun("Done").Replace("\"Procedures\":0","\"Procedures\":7"))!.AsObject();
			List<string> listShown=new List<string>();
			void Show(CodeBase.ODEventArgs e) => listShown.Add(e.Tag is CodeBase.ProgressBarHelper helper ? helper.LabelTop+"|"+helper.LabelValue+"|"+helper.PercentValue : "");
			CodeBase.ODEvent.Fired+=Show;
			try {
				Assert.AreEqual(7L,FeeTools.UpdateFeesOfClinic(3,"NORTH",3,25000));
			}
			finally {
				CodeBase.ODEvent.Fired-=Show;
			}
			Assert.AreEqual("{\"ClinicNums\":[3],\"Kind\":\"UpdateFees\"}",InsuranceKit.Sorted(listBodies.Single()));
			CollectionAssert.AreEqual(new[] { "|Getting table of fees to update...|","Batch 2/3|NORTH|50%","Batch 3/3|NORTH|100%","|Procedure fees processed NORTH 25000/25000|",
				"|Updating fees...|","|Fees Updated Successfully|" },listShown);
		}

		///<summary>One run a clinic, in the window with Pause that the tool always had: a pause stops the run between two patients, and nothing was finished.</summary>
		[TestMethod]
		public void Writeoffs_AreRunClinicByClinic_AndAPauseStopsTheRun() {
			List<JsonObject> listBodies=_kit.Serve(ApiOperations.StartFeeToolRun,MakeRun("Running"));
			_kit.Lists.Documents["/fees/ToolRuns/91"]=JsonNode.Parse(MakeRun("Done"))!.AsObject();
			List<int> listPercents=new List<int>();
			Assert.AreEqual(0L,FeeTools.UpdateWriteoffsOfClinic(3,listPercents.Add,() => false));
			Assert.AreEqual("{\"ClinicNums\":[3],\"Kind\":\"UpdateWriteoffs\"}",InsuranceKit.Sorted(listBodies.Single()));
			CollectionAssert.AreEqual(new[] { 50 },listPercents);
			_kit.Serve(ApiOperations.CancelFeeToolRun,MakeRun("Cancelled"));
			Assert.IsNull(FeeTools.UpdateWriteoffsOfClinic(3,listPercents.Add,() => true));
			_kit.Serve(ApiOperations.StartFeeToolRun,MakeRun("Failed",message:"The practice's database did not answer."));
			StringAssert.Contains(InsuranceCalls.GetUserText(Assert.Throws<ApplicationException>(() => FeeTools.UpdateWriteoffsOfClinic(3,listPercents.Add,() => false))),
				"The practice's database did not answer.");
		}
		#endregion The fee tools
	}
}
