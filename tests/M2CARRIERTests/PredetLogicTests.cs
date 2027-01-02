// PREDET-2 (docs/specs/predetermination-decision.md, sections 2 to 5): the Predet column's rules without a window or database: candidates, each
// state's cell and hover text, what a click and Space decide, read-only cells, what the program makes and sends (PredetLogic.GetPlan), the
// PreAuthorization button's checks (PreAuthClaims), Send Claims' checks for one automatic 837 (PredetPreAuths.GetSendProblem), PREDET-4: each
// check's reason for the OpenPMS API and the report's body; the task text, the quiet time, the follow-up settings' JSON and bounds, and the
// Appointments module's copy of the states; section 7 (F4): the one rule for which procedures need a predetermination. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;
using Claim=OpenPmsDentalBusiness.Claim;//the specification's Claim (OpenPMS-Dental-API 6631242) is OpenPmsDentalBusiness.Api.Claim
using ClaimProc=OpenPmsDentalBusiness.ClaimProc;//the specification's ClaimProc (OpenPMS-Dental-API 6631242) is OpenPmsDentalBusiness.Api.ClaimProc

namespace M2CARRIERTests {
	[TestClass]
	public class PredetLogicTests {
		private static readonly CultureInfo _cultureUs=CultureInfo.GetCultureInfo("en-US");

		#region Candidates and cells
		///<summary>A preauthorization of which nobody knows whether it went: its cell says so, whatever an alert of an older server says.</summary>
		[TestMethod]
		public void Cell_InDoubt_SaysToAskFirst() {
			WorkflowPredetermination workflowPredetermination=new WorkflowPredetermination { PatNum=42,ProcNum=11,State=PredetLogic.STATE_WAITING,Decision=PredetLogic.DECISION_YES };
			PredetCell predetCell=PredetLogic.GetCell(true,workflowPredetermination,_cultureUs,isInDoubt:true);
			Assert.AreEqual((PredetCellKind.Yes,"Sent?",true,true),(predetCell.Kind,predetCell.Text,predetCell.IsHighlighted,predetCell.IsToggleable));
			StringAssert.StartsWith(predetCell.ToolTip,"This predetermination may have been sent: nobody knows whether it arrived. Open PMS does not send it again by itself. "
				+"Ask the payer or the clearinghouse before you send it again.");
			PredetLogic.MakeReadOnly(predetCell,"");
			StringAssert.EndsWith(predetCell.ToolTip,"before you send it again.");
			workflowPredetermination.State=PredetLogic.STATE_SENT;//meanwhile: what the API says
			Assert.AreEqual("Sent",PredetLogic.GetCell(true,workflowPredetermination,_cultureUs,isInDoubt:true).Text);
		}

		///<summary>PREDET-SERVER: a ticked one says who sends it; one that somebody made by hand, and one in doubt, read as before.</summary>
		[TestMethod]
		public void Cell_TheServerSendsIt_SaysSo() {
			WorkflowPredetermination ticked=State(PredetLogic.STATE_WAITING);
			PredetCell predetCell=PredetLogic.GetCell(true,ticked,_cultureUs,isSentByServer:true);
			Assert.AreEqual(("☑",true),(predetCell.Text,predetCell.IsToggleable));
			StringAssert.Contains(predetCell.ToolTip,"the practice's server sends it by itself");
			Assert.IsFalse(PredetLogic.GetCell(true,ticked,_cultureUs).ToolTip.Contains("server"));
			Assert.AreEqual("Sent?",PredetLogic.GetCell(true,ticked,_cultureUs,isInDoubt:true,isSentByServer:true).Text);
			WorkflowPredetermination byHand=State(PredetLogic.STATE_WAITING,x => x.Decision=null);
			StringAssert.Contains(PredetLogic.GetCell(true,byHand,_cultureUs,isSentByServer:true).ToolTip,"send it from Insurance Claims");
		}

		[TestMethod]
		public void Candidate_CarrierOrPracticeList_CodeOrRange() {
			Assert.IsTrue(PredetLogic.IsCandidateCode("D2740","D2740",""));
			Assert.IsTrue(PredetLogic.IsCandidateCode("D6058","","D2740,D6010-D6199"));
			Assert.IsFalse(PredetLogic.IsCandidateCode("D1110","D2740","D6010-D6199"));
			Assert.IsFalse(PredetLogic.IsCandidateCode("","D2740","D2740"));
			Assert.IsFalse(PredetLogic.IsCandidateCode("D2740",null,null));
		}

		[TestMethod]
		public void Primary_IsTheLowestOrdinalOfThePatient() {
			List<PatPlan> listPatPlans=new List<PatPlan> { new PatPlan { PatPlanNum=2,PatNum=5,Ordinal=2 },new PatPlan { PatPlanNum=1,PatNum=5,Ordinal=1 },
				new PatPlan { PatPlanNum=3,PatNum=6,Ordinal=1 } };
			Assert.AreEqual(1,PredetLogic.GetPrimary(listPatPlans,5)!.PatPlanNum);
			Assert.IsNull(PredetLogic.GetPrimary(listPatPlans,7));
			Assert.IsNull(PredetLogic.GetPrimary(null,5));
		}

		[TestMethod]
		public void Cells_EveryStateOfTheDesign() {
			PredetCell predetCellBlank=PredetLogic.GetCell(false,null,_cultureUs);
			Assert.AreEqual(PredetCellKind.None,predetCellBlank.Kind);
			Assert.AreEqual("",predetCellBlank.Text);
			Assert.IsTrue(predetCellBlank.IsToggleable,"A blank cell can be ticked: the provider may want any procedure priced.");
			PredetCell predetCellCandidate=PredetLogic.GetCell(true,null,_cultureUs);
			Assert.AreEqual("?",predetCellCandidate.Text);
			Assert.IsTrue(predetCellCandidate.IsHighlighted);
			Assert.AreEqual("☑",PredetLogic.GetCell(true,State(PredetLogic.STATE_WAITING),_cultureUs).Text);
			Assert.AreEqual("☐",PredetLogic.GetCell(true,State(PredetLogic.STATE_DECLINED),_cultureUs).Text);
			PredetCell predetCellSent=PredetLogic.GetCell(true,State(PredetLogic.STATE_SENT,x => x.DateSent=new DateOnly(2026,12,6)),_cultureUs);
			Assert.AreEqual("Sent 12/06",predetCellSent.Text);
			Assert.IsFalse(predetCellSent.IsToggleable);
			StringAssert.Contains(predetCellSent.ToolTip,"12/6/2026");
			Assert.AreEqual("Sent",PredetLogic.GetCell(true,State(PredetLogic.STATE_SENT),_cultureUs).Text);
			PredetCell predetCellAnswered=PredetLogic.GetCell(true,State(PredetLogic.STATE_ANSWERED,x => { x.PlanPays=820.5m; x.PatientPays=430m; }),_cultureUs);
			Assert.AreEqual("$820.50 / $430",predetCellAnswered.Text);
			Assert.IsFalse(predetCellAnswered.IsToggleable);
			Assert.AreEqual("? / ?",PredetLogic.GetCell(true,State(PredetLogic.STATE_ANSWERED),_cultureUs).Text);
			PredetCell predetCellLapsed=PredetLogic.GetCell(true,State(PredetLogic.STATE_LAPSED,x => x.DateLapses=new DateOnly(2026,11,30)),_cultureUs);
			Assert.AreEqual("Lapsed",predetCellLapsed.Text);
			Assert.IsTrue(predetCellLapsed.IsToggleable);
			StringAssert.Contains(predetCellLapsed.ToolTip,"11/30/2026");
			PredetCell predetCellUnknown=PredetLogic.GetCell(true,State("Withdrawn"),_cultureUs);
			Assert.AreEqual(PredetCellKind.Unavailable,predetCellUnknown.Kind);
			Assert.IsFalse(predetCellUnknown.IsToggleable,"A state this version does not know is shown, never changed.");
		}

		[TestMethod]
		public void MonthDay_InTheCulturesOrder() {
			DateOnly date=new DateOnly(2026,12,6);
			Assert.AreEqual("12/06",PredetLogic.FormatMonthDay(date,_cultureUs));
			Assert.AreEqual("06/12",PredetLogic.FormatMonthDay(date,CultureInfo.GetCultureInfo("en-GB")));
		}

		[TestMethod]
		public void ReadOnly_DropsTheClickSentences_AndSaysWhy() {
			PredetCell predetCell=PredetLogic.MakeReadOnly(PredetLogic.GetCell(true,State(PredetLogic.STATE_WAITING),_cultureUs),"Saved plans are read-only.");
			Assert.IsFalse(predetCell.IsToggleable);
			Assert.IsFalse(predetCell.ToolTip.Contains("Click",StringComparison.Ordinal),predetCell.ToolTip);
			StringAssert.EndsWith(predetCell.ToolTip,"Saved plans are read-only.");
			Assert.AreEqual("",PredetLogic.MakeReadOnly(PredetLogic.GetCell(false,null,_cultureUs),"Why").ToolTip,"A blank read-only cell says nothing.");
		}
		#endregion Candidates and cells

		#region Decisions
		[TestMethod]
		public void Click_BlankQuestionUntickedLapsedTick_TickedUnticks_OthersDoNothing() {
			foreach(PredetCellKind predetCellKind in new[] { PredetCellKind.None,PredetCellKind.Candidate,PredetCellKind.No,PredetCellKind.Lapsed }) {
				Assert.AreEqual(PredetLogic.DECISION_YES,PredetLogic.GetDecisionForClick(predetCellKind),predetCellKind.ToString());
			}
			Assert.AreEqual(PredetLogic.DECISION_NO,PredetLogic.GetDecisionForClick(PredetCellKind.Yes));
			foreach(PredetCellKind predetCellKind in new[] { PredetCellKind.Sent,PredetCellKind.Answered,PredetCellKind.Unavailable }) {
				Assert.IsNull(PredetLogic.GetDecisionForClick(predetCellKind),predetCellKind.ToString());
			}
		}

		[TestMethod]
		public void Space_OneDecisionForTheSelection() {
			Assert.AreEqual(PredetLogic.DECISION_YES,PredetLogic.GetDecisionForSelection(new[] { PredetCellKind.Yes,PredetCellKind.Candidate,PredetCellKind.Sent }));
			Assert.AreEqual(PredetLogic.DECISION_NO,PredetLogic.GetDecisionForSelection(new[] { PredetCellKind.Yes,PredetCellKind.Yes,PredetCellKind.Sent }));
			Assert.IsNull(PredetLogic.GetDecisionForSelection(new[] { PredetCellKind.Sent,PredetCellKind.Answered }));
			List<(long,PredetCellKind)> listCells=new List<(long,PredetCellKind)> { (1,PredetCellKind.Yes),(2,PredetCellKind.Candidate),(3,PredetCellKind.Sent),
				(4,PredetCellKind.No) };
			CollectionAssert.AreEqual(new long[] { 2,4 },PredetLogic.GetProcNumsForDecision(listCells,PredetLogic.DECISION_YES));
			CollectionAssert.AreEqual(new long[] { 1 },PredetLogic.GetProcNumsForDecision(listCells,PredetLogic.DECISION_NO));
		}

		[TestMethod]
		public void PreAuthNeed_ReadsTheDecision() {
			Assert.AreEqual(PredetPreAuthNeed.Needed,PredetLogic.GetPreAuthNeed(null));
			Assert.AreEqual(PredetPreAuthNeed.OnItsWay,PredetLogic.GetPreAuthNeed(State(PredetLogic.STATE_WAITING)));
			foreach(string state in new[] { PredetLogic.STATE_DECLINED,PredetLogic.STATE_SENT,PredetLogic.STATE_ANSWERED,PredetLogic.STATE_LAPSED }) {
				Assert.AreEqual(PredetPreAuthNeed.NotNeeded,PredetLogic.GetPreAuthNeed(State(state)),state);
			}
		}

		[TestMethod]
		public void PreAuthProcs_RoundTrip_AndBadEntriesSkipped() {
			string text=PredetLogic.FormatPreAuthProcs(new[] { (11L,"D2740"),(12L,"D6010") });
			Assert.AreEqual("11:D2740,12:D6010",text);
			CollectionAssert.AreEqual(new[] { (11L,"D2740"),(12L,"D6010") },PredetLogic.ParsePreAuthProcs(text+",x:D1,:D2,-3:D3").ToArray());
			Assert.AreEqual(0,PredetLogic.ParsePreAuthProcs(null).Count);
		}
		#endregion Decisions

		#region One rule for the need (design section 7, consistency audit F4)
		private const string CODES_PRACTICE="D6010-D6199";

		///<summary>A patient with a primary plan (carrier lists D2740) and a secondary one (carrier lists D2950), and four planned procedures: 11
		///D2740 (the primary carrier's), 12 D6010 (only the practice's list), 13 D2950 (only the secondary carrier's), 14 D1110 (nobody's).</summary>
		private static List<PreAuthNeed> GetCandidates(string practiceCodes,List<ClaimProc>? listClaimProcs=null) {
			Dictionary<long,Carrier> dictCarriers=new Dictionary<long,Carrier> {
				{ 100,new Carrier { CarrierNum=100,CarrierName="Synthetic Primary Dental",PreAuthCodes="D2740" } },
				{ 200,new Carrier { CarrierNum=200,CarrierName="Synthetic Secondary Dental",PreAuthCodes="D2950" } },
			};
			Dictionary<long,string> dictCodes=new Dictionary<long,string> { { 1,"D2740" },{ 2,"D6010" },{ 3,"D2950" },{ 4,"D1110" } };
			List<Procedure> listProcedures=new List<Procedure>();
			for(long codeNum=1;codeNum<=4;codeNum++) {
				listProcedures.Add(new Procedure { ProcNum=10+codeNum,PatNum=5,CodeNum=codeNum,ProcStatus=ProcStat.TP,AptNum=900,ToothNum="",Surf="" });
			}
			List<PatPlan> listPatPlans=new List<PatPlan> { new PatPlan { PatPlanNum=72,PatNum=5,InsSubNum=502,Ordinal=2 },
				new PatPlan { PatPlanNum=71,PatNum=5,InsSubNum=501,Ordinal=1 } };
			List<InsSub> listInsSubs=new List<InsSub> { new InsSub { InsSubNum=501,PlanNum=PLAN_PRI },new InsSub { InsSubNum=502,PlanNum=1002 } };
			List<InsPlan> listInsPlans=new List<InsPlan> { new InsPlan { PlanNum=PLAN_PRI,CarrierNum=100 },new InsPlan { PlanNum=1002,CarrierNum=200 } };
			return CarrierPreAuths.GetNeeds(listProcedures,listPatPlans,listInsSubs,listInsPlans,listClaimProcs??new List<ClaimProc>(),
				x => dictCarriers[x],x => dictCodes[x],practiceCodes);
		}

		private static PredetRead Read(params (long ProcNum,string State)[] arrayStates) {
			PredetRead predetRead=new PredetRead { PatNum=5 };
			foreach((long ProcNum,string State) state in arrayStates) {
				predetRead.Items.Add(new WorkflowPredetermination { PatNum=5,ProcNum=state.ProcNum,State=state.State });
			}
			return predetRead;
		}

		private static long[] ProcNums(List<PreAuthNeed> listNeeds) {
			return listNeeds.Select(x => x.ProcNum).ToArray();
		}

		[TestMethod]
		public void Listing_PracticeListCountsForThePrimaryPlanOnly() {
			Assert.AreEqual(PredetListing.Carrier,PredetLogic.GetListing("D2740","D2740",CODES_PRACTICE,isPrimary:false));
			Assert.AreEqual(PredetListing.Carrier,PredetLogic.GetListing("D6010","D6010",CODES_PRACTICE,isPrimary:true),"Both list it: the carrier's.");
			Assert.AreEqual(PredetListing.PracticeOnly,PredetLogic.GetListing("D6058","D2740",CODES_PRACTICE,isPrimary:true));
			Assert.AreEqual(PredetListing.None,PredetLogic.GetListing("D6058","D2740",CODES_PRACTICE,isPrimary:false),"A secondary plan: its carrier's list only.");
			Assert.AreEqual(PredetListing.None,PredetLogic.GetListing("D1110","D2740",CODES_PRACTICE,isPrimary:true));
			Assert.AreEqual(PredetListing.None,PredetLogic.GetListing("",null,CODES_PRACTICE,isPrimary:true));
			//The column's "?" is the primary plan's test.
			Assert.IsTrue(PredetLogic.IsCandidateCode("D6058","",CODES_PRACTICE));
		}

		[TestMethod]
		public void Candidates_ThePracticesListMakesAPrimaryEntry_MarkedAsSuch() {
			List<PreAuthNeed> listCandidates=GetCandidates(CODES_PRACTICE);
			CollectionAssert.AreEqual(new long[] { 11,12,13 },ProcNums(listCandidates));
			PreAuthNeed preAuthNeedPractice=listCandidates.Single(x => x.ProcNum==12);
			Assert.IsTrue(preAuthNeedPractice.IsPracticeListOnly);
			Assert.AreEqual(PLAN_PRI,preAuthNeedPractice.PlanNum,"The practice's list counts for the primary plan only.");
			Assert.AreEqual("Synthetic Primary Dental",preAuthNeedPractice.CarrierName);
			Assert.IsFalse(listCandidates.Single(x => x.ProcNum==11).IsPracticeListOnly);
			PreAuthNeed preAuthNeedSecondary=listCandidates.Single(x => x.ProcNum==13);
			Assert.IsFalse(preAuthNeedSecondary.IsPracticeListOnly);
			Assert.AreEqual(2,preAuthNeedSecondary.Ordinal,"A secondary carrier's code is kept, for its predetermination made by hand.");
			//A preauthorization for the primary plan already made: no longer a candidate, as for a carrier's code.
			List<ClaimProc> listClaimProcs=new List<ClaimProc> { new ClaimProc { ProcNum=12,PlanNum=PLAN_PRI,Status=ClaimProcStatus.Preauth } };
			CollectionAssert.AreEqual(new long[] { 11,13 },ProcNums(GetCandidates(CODES_PRACTICE,listClaimProcs)));
			//No practice's list: Open Dental's entries, none marked.
			List<PreAuthNeed> listOpenDental=GetCandidates("");
			CollectionAssert.AreEqual(new long[] { 11,13 },ProcNums(listOpenDental));
			Assert.IsFalse(listOpenDental.Any(x => x.IsPracticeListOnly));
		}

		[TestMethod]
		public void Needs_WithoutTheStates_OpenDentalsRule() {
			List<PreAuthNeed> listCandidates=GetCandidates(CODES_PRACTICE);
			//No API address (null), or the API not answering (not shown): the carriers' lists, every plan; the practice's list is not counted.
			CollectionAssert.AreEqual(new long[] { 11,13 },ProcNums(PredetLogic.GetNeeds(listCandidates,null,isOnItsWayKept:true)));
			PredetRead predetReadNotShown=new PredetRead { PatNum=5,NotShownMessage="The OpenPMS API is not answering." };
			CollectionAssert.AreEqual(new long[] { 11,13 },ProcNums(PredetLogic.GetNeeds(listCandidates,predetReadNotShown,isOnItsWayKept:false)));
			Assert.AreEqual(0,PredetLogic.GetNeeds(null,null,isOnItsWayKept:true).Count);
		}

		[TestMethod]
		public void Needs_WithTheStates_ThePracticesCodeIsNeededThenOnItsWay_TheSecondaryOnlyCodeStillShown() {
			List<PreAuthNeed> listCandidates=GetCandidates(CODES_PRACTICE);
			//Nothing decided: the marker, the reminder and the tag all show the practice's code (the column shows "?") and the secondary-only code
			//(the owner, 2026-12-11: as Open Dental does).
			PredetRead predetRead=Read();
			CollectionAssert.AreEqual(new long[] { 11,12,13 },ProcNums(PredetLogic.GetNeeds(listCandidates,predetRead,isOnItsWayKept:true)),"Marker");
			CollectionAssert.AreEqual(new long[] { 11,12,13 },ProcNums(PredetLogic.GetNeeds(listCandidates,predetRead,isOnItsWayKept:false)),"Reminder");
			string procs=PredetLogic.FormatPreAuthProcs(listCandidates.Select(x => (x.ProcNum,x.ProcCode)).Distinct());
			Assert.AreEqual(("PreAuth","D2740,D6010,D2950"),PredetLogic.GetApptTag(PredetLogic.ParsePreAuthProcs(procs),predetRead.Find,"PreAuth"));
			//The provider ticks the practice's code and declines the secondary-only one.
			predetRead=Read((12,PredetLogic.STATE_WAITING),(13,PredetLogic.STATE_DECLINED));
			CollectionAssert.AreEqual(new long[] { 11,12 },ProcNums(PredetLogic.GetNeeds(listCandidates,predetRead,isOnItsWayKept:true)),"Marker");
			Assert.AreEqual(PredetPreAuthNeed.OnItsWay,PredetLogic.GetPreAuthNeed(predetRead.Find(12)),"[PreAuth on its way]");
			CollectionAssert.AreEqual(new long[] { 11 },ProcNums(PredetLogic.GetNeeds(listCandidates,predetRead,isOnItsWayKept:false)),"Reminder");
			Assert.AreEqual((PredetLogic.TAG_ON_ITS_WAY,"D6010"),
				PredetLogic.GetApptTag(PredetLogic.ParsePreAuthProcs("12:D6010,13:D2950"),predetRead.Find,"PreAuth"),"The tag of an appointment with no flag");
			//Sent: no longer needed anywhere.
			predetRead=Read((11,PredetLogic.STATE_SENT),(12,PredetLogic.STATE_SENT));
			CollectionAssert.AreEqual(new long[] { 13 },ProcNums(PredetLogic.GetNeeds(listCandidates,predetRead,isOnItsWayKept:true)));
		}
		#endregion One rule for the need

		#region Held only by declined options (section 8, F7)
		private static readonly DateTime _dateDeclined=new DateTime(2026,12,10,14,5,0);

		[TestMethod]
		public void DeclinedOption_TheApisState_ReadOnlyDated_NotACandidate() {
			//The API's DeclinedOption: shown as declined with the decline's date, read-only, whatever the provider decided.
			PredetCell predetCell=PredetLogic.GetCell(true,State(PredetLogic.STATE_DECLINED_OPTION,x => x.Decision=PredetLogic.DECISION_YES),_cultureUs,_dateDeclined);
			Assert.AreEqual(PredetCellKind.DeclinedOption,predetCell.Kind);
			Assert.AreEqual("Declined 12/10",predetCell.Text);
			Assert.IsFalse(predetCell.IsToggleable);
			Assert.IsFalse(predetCell.IsHighlighted,"No candidate: not highlighted as one.");
			Assert.AreEqual("The patient declined the treatment options that hold this procedure on 12/10/2026, so no predetermination is sent for it. "
				+"It counts again once a saved option the patient has not declined holds it, with the provider's decision kept.",predetCell.ToolTip);
			Assert.IsNull(PredetLogic.GetDecisionForClick(PredetCellKind.DeclinedOption),"A click changes nothing.");
			Assert.IsNull(PredetLogic.GetDecisionForSelection(new[] { PredetCellKind.DeclinedOption }),"Space changes nothing.");
			Assert.AreEqual(PredetLogic.DECISION_YES,PredetLogic.GetDecisionForSelection(new[] { PredetCellKind.DeclinedOption,PredetCellKind.Candidate }));
			Assert.AreEqual(PredetPreAuthNeed.NotNeeded,PredetLogic.GetPreAuthNeed(State(PredetLogic.STATE_DECLINED_OPTION)),"Like No and Sent: not needed.");
			//The API says so but the program has not read the declines (another computer's moment): "Declined" without a date.
			Assert.AreEqual("Declined",PredetLogic.GetCell(true,State(PredetLogic.STATE_DECLINED_OPTION),_cultureUs).Text);
			//Undecided and no candidate code: blank, and nothing to decide.
			PredetCell predetCellBlank=PredetLogic.GetCell(false,State(PredetLogic.STATE_DECLINED_OPTION),_cultureUs,_dateDeclined);
			Assert.AreEqual(PredetCellKind.None,predetCellBlank.Kind);
			Assert.AreEqual("",predetCellBlank.Text);
			Assert.IsFalse(predetCellBlank.IsToggleable);
		}

		[TestMethod]
		public void DeclinedOnly_ReadAsDeclinedOption_UnlessSentBeforeThePatientChose() {
			//Procedures 11 to 16, all held only by declined options; 17 also by an open option.
			PredetRead predetRead=Read((11,PredetLogic.STATE_WAITING),(12,PredetLogic.STATE_DECLINED),(13,PredetLogic.STATE_SENT),(14,PredetLogic.STATE_ANSWERED),
				(15,PredetLogic.STATE_LAPSED),(17,PredetLogic.STATE_WAITING));
			predetRead.Items.Single(x => x.ProcNum==11).Decision=PredetLogic.DECISION_YES;
			foreach(long procNum in new long[] { 11,12,13,14,15,16 }) {
				predetRead.DeclinedOnly[procNum]=_dateDeclined;
			}
			Assert.AreEqual(PredetLogic.STATE_DECLINED_OPTION,predetRead.Find(11)!.State,"Waiting: the API answers DeclinedOption");
			Assert.AreEqual(PredetLogic.DECISION_YES,predetRead.Find(11)!.Decision,"The provider's decision is kept.");
			Assert.AreEqual(PredetLogic.STATE_WAITING,predetRead.Items.Single(x => x.ProcNum==11).State,"The read itself is not changed.");
			Assert.AreEqual(PredetLogic.STATE_DECLINED_OPTION,predetRead.Find(12)!.State,"Declined (No)");
			Assert.AreEqual(PredetLogic.STATE_SENT,predetRead.Find(13)!.State,"Sent before the patient chose keeps its state.");
			Assert.AreEqual(PredetLogic.STATE_ANSWERED,predetRead.Find(14)!.State);
			Assert.AreEqual(PredetLogic.STATE_LAPSED,predetRead.Find(15)!.State);
			Assert.AreEqual(PredetLogic.STATE_DECLINED_OPTION,predetRead.Find(16)!.State,"Undecided: no candidate either.");
			Assert.AreEqual(PredetLogic.STATE_WAITING,predetRead.Find(17)!.State,"An open or chosen option holds it: unchanged.");
			Assert.IsNull(predetRead.Find(18),"Neither a state nor a decline.");
			Assert.AreEqual(_dateDeclined,predetRead.GetDateDeclinedOnly(16));
			Assert.IsNull(predetRead.GetDateDeclinedOnly(17));
			//A lapsed estimate on a declined option is not asked for again.
			PredetCell predetCellLapsed=PredetLogic.GetCell(true,predetRead.Find(15),_cultureUs,predetRead.GetDateDeclinedOnly(15));
			Assert.AreEqual("Lapsed",predetCellLapsed.Text);
			Assert.IsFalse(predetCellLapsed.IsToggleable);
			StringAssert.Contains(predetCellLapsed.ToolTip,"Only treatment options the patient declined hold this procedure");
			//The marker, the reminder and the tag: none needed or on its way.
			Assert.AreEqual(PredetPreAuthNeed.NotNeeded,PredetLogic.GetPreAuthNeed(predetRead.Find(11)));
			Assert.AreEqual(PredetPreAuthNeed.NotNeeded,PredetLogic.GetPreAuthNeed(predetRead.Find(16)));
			Assert.AreEqual(("",""),PredetLogic.GetApptTag(PredetLogic.ParsePreAuthProcs("11:D6010,16:D2740"),predetRead.Find,"PreAuth"));
			Assert.AreEqual((PredetLogic.TAG_ON_ITS_WAY,"D2950"),PredetLogic.GetApptTag(PredetLogic.ParsePreAuthProcs("16:D2740,17:D2950"),predetRead.Find,"PreAuth"));
		}

		[TestMethod]
		public void Needs_WithTheStates_ADeclinedOnlyCandidateIsNotNeeded_WithoutThemOpenDentalsRule() {
			List<PreAuthNeed> listCandidates=GetCandidates(CODES_PRACTICE);
			PredetRead predetRead=Read();
			predetRead.DeclinedOnly[11]=_dateDeclined;
			CollectionAssert.AreEqual(new long[] { 12,13 },ProcNums(PredetLogic.GetNeeds(listCandidates,predetRead,isOnItsWayKept:true)),"Marker");
			CollectionAssert.AreEqual(new long[] { 12,13 },ProcNums(PredetLogic.GetNeeds(listCandidates,predetRead,isOnItsWayKept:false)),"Reminder");
			//Without the states (no API address, or the API not answering): Open Dental's rule, unchanged.
			CollectionAssert.AreEqual(new long[] { 11,13 },ProcNums(PredetLogic.GetNeeds(listCandidates,null,isOnItsWayKept:true)));
			PredetRead predetReadNotShown=new PredetRead { PatNum=5,NotShownMessage="The OpenPMS API is not answering." };
			predetReadNotShown.DeclinedOnly[11]=_dateDeclined;
			CollectionAssert.AreEqual(new long[] { 11,13 },ProcNums(PredetLogic.GetNeeds(listCandidates,predetReadNotShown,isOnItsWayKept:true)));
		}

		[TestMethod]
		public void Plan_DeclinedOnly_NeverMadeSentOrReported() {
			PatPlan patPlan=new PatPlan { PatPlanNum=7,PatNum=5,InsSubNum=70,Ordinal=1 };
			//An API before specification 0c97d67 still says Waiting for 11; 12 lapsed and the provider asked again; 13 is held by an open option too.
			List<WorkflowPredetermination> listStates=new List<WorkflowPredetermination> {
				State(PredetLogic.STATE_WAITING,x => x.ProcNum=11),State(PredetLogic.STATE_WAITING,x => x.ProcNum=13) };
			List<Procedure> listProcedures=new List<Procedure> { Proc(11,ProcStat.TPi),Proc(12,ProcStat.TPi),Proc(13) };
			PredetPlan predetPlan=PredetLogic.GetPlan(listStates,new[] { 12L },listProcedures,patPlan,PLAN_PRI,new List<ClaimProc>(),new List<Claim>(),
				new long[] { 11,12 });
			CollectionAssert.AreEqual(new long[] { 13 },predetPlan.ListProcNumsToCreate);
			CollectionAssert.AreEqual(new long[] { 11,12 },predetPlan.ListProcNumsDeclinedOnly);
			//Only declined-only ones wanted and no insurance: nothing to report (the API would answer 409 declined_option).
			PredetPlan predetPlanNoIns=PredetLogic.GetPlan(new List<WorkflowPredetermination> { State(PredetLogic.STATE_WAITING,x => x.ProcNum=11) },
				Array.Empty<long>(),listProcedures,null,0,new List<ClaimProc>(),new List<Claim>(),new long[] { 11 });
			Assert.IsTrue(predetPlanNoIns.IsEmpty);
			Assert.AreEqual(0,predetPlanNoIns.ListProcNumsBlocked.Count);
		}
		#endregion Held only by declined options (section 8, F7)

		#region What the program makes and sends
		private const long PLAN_PRI=1001;

		private static Procedure Proc(long procNum,ProcStat procStat=ProcStat.TP) {
			return new Procedure { ProcNum=procNum,PatNum=5,ProcStatus=procStat };
		}

		[TestMethod]
		public void Plan_WaitingAndRenewed_GoInANewPreauth_UnsentOnesAreSent_NothingTwice() {
			PatPlan patPlan=new PatPlan { PatPlanNum=7,PatNum=5,InsSubNum=70,Ordinal=1 };
			List<WorkflowPredetermination> listStates=new List<WorkflowPredetermination> {
				State(PredetLogic.STATE_WAITING,x => x.ProcNum=11),State(PredetLogic.STATE_WAITING,x => x.ProcNum=12),State(PredetLogic.STATE_WAITING,x => x.ProcNum=13),
				State(PredetLogic.STATE_DECLINED,x => x.ProcNum=14),State(PredetLogic.STATE_WAITING,x => x.ProcNum=15),State(PredetLogic.STATE_WAITING,x => x.ProcNum=16) };
			List<Procedure> listProcedures=new List<Procedure> { Proc(11),Proc(12,ProcStat.TPi),Proc(13),Proc(14),Proc(15,ProcStat.C),Proc(16),Proc(17) };
			//13 is in an unsent preauth of the primary plan; 16 in a sent one (sent meanwhile); 17 lapsed and asked again (its preauth was received).
			List<ClaimProc> listClaimProcs=new List<ClaimProc> {
				new ClaimProc { ProcNum=13,PlanNum=PLAN_PRI,Status=ClaimProcStatus.Preauth,ClaimNum=900 },
				new ClaimProc { ProcNum=16,PlanNum=PLAN_PRI,Status=ClaimProcStatus.Preauth,ClaimNum=901 },
				new ClaimProc { ProcNum=17,PlanNum=PLAN_PRI,Status=ClaimProcStatus.Preauth,ClaimNum=902 } };
			List<Claim> listClaims=new List<Claim> { new Claim { ClaimNum=900,ClaimType="PreAuth",ClaimStatus="W" },
				new Claim { ClaimNum=901,ClaimType="PreAuth",ClaimStatus="S" },new Claim { ClaimNum=902,ClaimType="PreAuth",ClaimStatus="R" } };
			PredetPlan predetPlan=PredetLogic.GetPlan(listStates,new[] { 17L },listProcedures,patPlan,PLAN_PRI,listClaimProcs,listClaims);
			Assert.AreEqual("",predetPlan.Reason);
			CollectionAssert.AreEqual(new long[] { 11,12,17 },predetPlan.ListProcNumsToCreate);
			CollectionAssert.AreEqual(new long[] { 900 },predetPlan.ListClaimNumsToSend);
			Assert.AreEqual(70,predetPlan.InsSubNum);
			Assert.AreEqual(PLAN_PRI,predetPlan.PlanNum);
		}

		///<summary>A procedure in a preauthorization that a person holds back is left alone: neither sent nor made a second time.</summary>
		[TestMethod]
		public void Plan_OneHeldBack_IsNotMadeAgain() {
			PatPlan patPlan=new PatPlan { PatPlanNum=7,PatNum=5,InsSubNum=70,Ordinal=1 };
			List<WorkflowPredetermination> listStates=new List<WorkflowPredetermination> { State(PredetLogic.STATE_WAITING,x => x.ProcNum=11) };
			List<ClaimProc> listClaimProcs=new List<ClaimProc> { new ClaimProc { ProcNum=11,PlanNum=PLAN_PRI,Status=ClaimProcStatus.Preauth,ClaimNum=900 } };
			foreach(string claimStatus in new[] { "U","H","I" }) {
				List<Claim> listClaims=new List<Claim> { new Claim { ClaimNum=900,ClaimType="PreAuth",ClaimStatus=claimStatus } };
				Assert.IsTrue(PredetLogic.GetPlan(listStates,Array.Empty<long>(),new List<Procedure> { Proc(11) },patPlan,PLAN_PRI,listClaimProcs,listClaims).IsEmpty,claimStatus);
			}
		}

		///<summary>The primary plan answered, and somebody made one for the secondary plan, which waits: OpenPMS API 1.0 says Waiting again then. The primary plan is not asked a second time, unless its answer lapsed and the
		///provider said yes again.</summary>
		[TestMethod]
		public void Plan_Answered_BesideANewerOneOfAnotherPlan_IsNotMadeAgain() {
			PatPlan patPlan=new PatPlan { PatPlanNum=7,PatNum=5,InsSubNum=70,Ordinal=1 };
			List<Procedure> listProcedures=new List<Procedure> { Proc(11) };
			List<ClaimProc> listClaimProcs=new List<ClaimProc> { new ClaimProc { ProcNum=11,PlanNum=PLAN_PRI,Status=ClaimProcStatus.Preauth,ClaimNum=900 },
				new ClaimProc { ProcNum=11,PlanNum=PLAN_PRI+1,Status=ClaimProcStatus.Preauth,ClaimNum=901 } };
			List<Claim> listClaims=new List<Claim> { new Claim { ClaimNum=900,ClaimType="PreAuth",ClaimStatus="R" },new Claim { ClaimNum=901,ClaimType="PreAuth",ClaimStatus="W" } };
			PredetPlan Plan(Action<WorkflowPredetermination> actionMore,params long[] arrayProcNumsRenewed) {
				return PredetLogic.GetPlan(new List<WorkflowPredetermination> { State(PredetLogic.STATE_WAITING,x => {
					x.ProcNum=11;
					x.DateTDecided=new DateTimeOffset(2026,12,10,12,0,0,TimeSpan.Zero);
					actionMore(x);
				}) },arrayProcNumsRenewed,listProcedures,patPlan,PLAN_PRI,listClaimProcs,listClaims);
			}
			Assert.IsTrue(Plan(x => x.ClaimNum=901).IsEmpty);
			Assert.IsTrue(Plan(x => (x.ClaimNum,x.DateLapses)=(901,new DateOnly(2027,6,1))).IsEmpty,"still good");
			CollectionAssert.AreEqual(new long[] { 11 },Plan(x => (x.ClaimNum,x.DateLapses)=(901,new DateOnly(2026,12,1))).ListProcNumsToCreate,"lapsed, and yes again after that");
			CollectionAssert.AreEqual(new long[] { 11 },Plan(x => x.ClaimNum=901,11).ListProcNumsToCreate,"asked again here");
			CollectionAssert.AreEqual(new long[] { 11 },Plan(x => x.ClaimNum=null).ListProcNumsToCreate,"as the API says it of a lapsed one that is asked again");
			listClaims[0].ClaimStatus="W";
			CollectionAssert.AreEqual(new long[] { 900 },Plan(x => x.ClaimNum=901).ListClaimNumsToSend,"not sent yet: that one goes");
			listClaimProcs.RemoveAt(0);
			CollectionAssert.AreEqual(new long[] { 11 },Plan(x => x.ClaimNum=901).ListProcNumsToCreate,"the primary plan was never asked");
		}

		///<summary>The API says Waiting also for a procedure in an unsent preauthorization that somebody made by hand, with no decision: a person sends
		///it. It goes by itself only when it also holds a procedure the provider said yes to.</summary>
		[TestMethod]
		public void Plan_MadeByHand_WithoutADecision_IsNotSentByItself() {
			PatPlan patPlan=new PatPlan { PatPlanNum=7,PatNum=5,InsSubNum=70,Ordinal=1 };
			WorkflowPredetermination byHand=State(PredetLogic.STATE_WAITING,x => { x.ProcNum=11; x.Decision=null; });
			List<Procedure> listProcedures=new List<Procedure> { Proc(11),Proc(12) };
			List<ClaimProc> listClaimProcs=new List<ClaimProc> {
				new ClaimProc { ProcNum=11,PlanNum=PLAN_PRI,Status=ClaimProcStatus.Preauth,ClaimNum=900 },
				new ClaimProc { ProcNum=12,PlanNum=PLAN_PRI,Status=ClaimProcStatus.Preauth,ClaimNum=900 } };
			List<Claim> listClaims=new List<Claim> { new Claim { ClaimNum=900,ClaimType="PreAuth",ClaimStatus="W" } };
			Assert.IsTrue(PredetLogic.GetPlan(new List<WorkflowPredetermination> { byHand },Array.Empty<long>(),listProcedures,patPlan,PLAN_PRI,listClaimProcs,
				listClaims).IsEmpty);
			StringAssert.Contains(PredetLogic.GetCell(true,byHand,_cultureUs).ToolTip,"send it from Insurance Claims");
			PredetPlan predetPlan=PredetLogic.GetPlan(new List<WorkflowPredetermination> { byHand,State(PredetLogic.STATE_WAITING,x => x.ProcNum=12) },
				Array.Empty<long>(),listProcedures,patPlan,PLAN_PRI,listClaimProcs,listClaims);
			CollectionAssert.AreEqual(new long[] { 900 },predetPlan.ListClaimNumsToSend);
			Assert.AreEqual(0,predetPlan.ListProcNumsToCreate.Count);
		}

		[TestMethod]
		public void Plan_NoInsurance_IsAReason_NothingWanted_IsEmpty() {
			List<WorkflowPredetermination> listStates=new List<WorkflowPredetermination> { State(PredetLogic.STATE_WAITING,x => x.ProcNum=11) };
			PredetPlan predetPlan=PredetLogic.GetPlan(listStates,Array.Empty<long>(),new List<Procedure> { Proc(11) },null,0,new List<ClaimProc>(),new List<Claim>());
			Assert.AreEqual("The patient has no insurance plan.",predetPlan.Reason);
			Assert.AreEqual(PredetReasons.NO_INSURANCE,predetPlan.ReasonCode);
			CollectionAssert.AreEqual(new long[] { 11 },predetPlan.ListProcNumsBlocked);
			Assert.IsTrue(PredetLogic.GetPlan(new List<WorkflowPredetermination>(),Array.Empty<long>(),new List<Procedure>(),null,0,new List<ClaimProc>(),
				new List<Claim>()).IsEmpty);
		}

		[TestMethod]
		public void ButtonChecks_ClearinghouseAndProcedures() {
			Assert.AreNotEqual("",PreAuthClaims.GetClearinghouseProblem(0,false,0));
			Assert.AreNotEqual("",PreAuthClaims.GetClearinghouseProblem(5,true,0));
			Assert.AreEqual("",PreAuthClaims.GetClearinghouseProblem(5,true,6));
			Procedure procedure1=new Procedure { ProcNum=1,ClinicNum=1,ProcFee=100 };
			Procedure procedure2=new Procedure { ProcNum=2,ClinicNum=2,ProcFee=100 };
			Procedure procedureZero=new Procedure { ProcNum=3,ClinicNum=1,ProcFee=0 };
			StringAssert.Contains(PreAuthClaims.GetProcedureProblem(new List<Procedure> { procedure1 },x => true,false,true,ClaimZeroDollarProcBehavior.Allow),
				"Do not bill to ins");
			StringAssert.Contains(PreAuthClaims.GetProcedureProblem(new List<Procedure> { procedure1,procedure2 },x => false,true,true,ClaimZeroDollarProcBehavior.Allow),
				"same clinic");
			Assert.AreEqual("",PreAuthClaims.GetProcedureProblem(new List<Procedure> { procedure1,procedure2 },x => false,false,true,ClaimZeroDollarProcBehavior.Allow));
			StringAssert.Contains(PreAuthClaims.GetProcedureProblem(new List<Procedure> { procedureZero },x => false,false,true,ClaimZeroDollarProcBehavior.Block),"$0");
			Assert.AreNotEqual("",PreAuthClaims.GetProcedureProblem(new List<Procedure>(),x => false,false,true,ClaimZeroDollarProcBehavior.Allow));
		}

		[TestMethod]
		public void SendChecks_As837ForOneClaim() {
			ClaimSendQueueItem claimSendQueueItem=new ClaimSendQueueItem { Ordinal=1,MissingData="" };
			Assert.AreEqual("",PredetPreAuths.GetSendProblem(ElectronicClaimFormat.x837D_5010_dental,EnumClaimMedType.Dental,claimSendQueueItem));
			StringAssert.Contains(PredetPreAuths.GetSendProblem(ElectronicClaimFormat.Renaissance,EnumClaimMedType.Dental,claimSendQueueItem),"not an 837");
			StringAssert.Contains(PredetPreAuths.GetSendProblem(ElectronicClaimFormat.x837D_4010,EnumClaimMedType.Dental,claimSendQueueItem),"Set its Format to 5010");
			StringAssert.Contains(PredetPreAuths.GetSendProblem(ElectronicClaimFormat.x837D_5010_dental,EnumClaimMedType.Medical,claimSendQueueItem),"type");
			claimSendQueueItem.NoSendElect=NoSendElectType.NoSendElect;
			StringAssert.Contains(PredetPreAuths.GetSendProblem(ElectronicClaimFormat.x837D_5010_dental,EnumClaimMedType.Dental,claimSendQueueItem),"no electronic");
			claimSendQueueItem.NoSendElect=NoSendElectType.SendElect;
			claimSendQueueItem.MissingData="Billing Provider NPI";
			StringAssert.Contains(PredetPreAuths.GetSendProblem(ElectronicClaimFormat.x837D_5010_dental,EnumClaimMedType.Dental,claimSendQueueItem),
				"Billing Provider NPI");
		}

		///<summary>PREDET-4: each check gives the OpenPMS API's reason with its own words, one of the specification's closed list; no procedure left is
		///the one reason not reported.</summary>
		[TestMethod]
		public void Checks_GiveTheApisReason() {
			Assert.AreEqual(PredetReasons.NO_CLEARINGHOUSE,PreAuthClaims.GetClearinghouseCheck(0,false,0).Reason);
			Assert.AreEqual(PredetReasons.NO_CLEARINGHOUSE,PreAuthClaims.GetClearinghouseCheck(5,true,0).Reason);
			Assert.IsFalse(PreAuthClaims.GetClearinghouseCheck(5,true,6).IsProblem);
			Procedure procedure1=new Procedure { ProcNum=1,ClinicNum=1,ProcFee=100,PlaceService=PlaceOfService.Office };
			Procedure procedure2=new Procedure { ProcNum=2,ClinicNum=2,ProcFee=100,PlaceService=PlaceOfService.Office };
			Procedure procedureHospital=new Procedure { ProcNum=4,ClinicNum=1,ProcFee=100,PlaceService=PlaceOfService.InpatHospital };
			Procedure procedureZero=new Procedure { ProcNum=3,ClinicNum=1,ProcFee=0 };
			Assert.AreEqual(PredetReasons.DO_NOT_BILL_TO_INSURANCE,
				PreAuthClaims.GetProcedureCheck(new List<Procedure> { procedure1 },x => true,false,true,ClaimZeroDollarProcBehavior.Allow).Reason);
			Assert.AreEqual(PredetReasons.MIXED_CLINICS,
				PreAuthClaims.GetProcedureCheck(new List<Procedure> { procedure1,procedure2 },x => false,true,true,ClaimZeroDollarProcBehavior.Allow).Reason);
			Assert.AreEqual(PredetReasons.MIXED_PLACES_OF_SERVICE,
				PreAuthClaims.GetProcedureCheck(new List<Procedure> { procedure1,procedureHospital },x => false,false,false,ClaimZeroDollarProcBehavior.Allow).Reason);
			Assert.AreEqual(PredetReasons.ZERO_FEE,
				PreAuthClaims.GetProcedureCheck(new List<Procedure> { procedureZero },x => false,false,true,ClaimZeroDollarProcBehavior.Block).Reason);
			PredetCheck predetCheckNone=PreAuthClaims.GetProcedureCheck(new List<Procedure>(),x => false,false,true,ClaimZeroDollarProcBehavior.Allow);
			Assert.AreEqual(PredetReasons.NOT_TREATMENT_PLANNED,predetCheckNone.Reason);
			Assert.IsFalse(PredetReasons.IsReportable(predetCheckNone.Reason),"Nothing to ask the payer: not reported.");
			ClaimSendQueueItem claimSendQueueItem=new ClaimSendQueueItem { Ordinal=2,MissingData="" };
			Assert.AreEqual(PredetReasons.CLEARINGHOUSE_NOT_837,PredetPreAuths.GetSendCheck(ElectronicClaimFormat.Renaissance,EnumClaimMedType.Dental,claimSendQueueItem).Reason);
			Assert.AreEqual(PredetReasons.CLAIM_TYPE_MISMATCH,
				PredetPreAuths.GetSendCheck(ElectronicClaimFormat.x837_5010_med_inst,EnumClaimMedType.Dental,claimSendQueueItem).Reason);
			claimSendQueueItem.NoSendElect=NoSendElectType.NoSendSecondaryElect;
			Assert.AreEqual(PredetReasons.NO_ELECTRONIC_CLAIMS,
				PredetPreAuths.GetSendCheck(ElectronicClaimFormat.x837D_5010_dental,EnumClaimMedType.Dental,claimSendQueueItem).Reason);
			claimSendQueueItem.NoSendElect=NoSendElectType.SendElect;
			claimSendQueueItem.HasIcd9=true;
			Assert.AreEqual(PredetReasons.ICD9_CODES,PredetPreAuths.GetSendCheck(ElectronicClaimFormat.x837D_5010_dental,EnumClaimMedType.Dental,claimSendQueueItem).Reason);
			claimSendQueueItem.HasIcd9=false;
			claimSendQueueItem.MissingData="Subscriber ID";
			Assert.AreEqual(PredetReasons.MISSING_INFORMATION,
				PredetPreAuths.GetSendCheck(ElectronicClaimFormat.x837D_5010_dental,EnumClaimMedType.Dental,claimSendQueueItem).Reason);
			Assert.AreEqual(15,PredetReasons.All.Count,"The specification's list.");
			Assert.IsTrue(PredetReasons.All.All(PredetReasons.IsReportable));
		}

		///<summary>PREDET-4: the report's body carries numbers and the reason only: no plan with NoInsurance, the procedures once each, the
		///clearinghouse's number as the only detail, an unknown reason as Other.</summary>
		[TestMethod]
		public void NotSent_Body_NumbersAndTheReasonOnly() {
			PredetNotSent predetNotSent=new PredetNotSent { PatNum=42,PlanNum=7,ProcNums=new List<long> { 12,11,12 },Reason=PredetReasons.SEND_FAILED,ClaimNum=501,
				ClearinghouseNum=3 };
			WorkflowPredeterminationNotSent workflowPredeterminationNotSent=predetNotSent.ToBody();
			Assert.AreEqual(42,workflowPredeterminationNotSent.PatNum);
			Assert.AreEqual(7L,workflowPredeterminationNotSent.PlanNum);
			CollectionAssert.AreEqual(new long[] { 11,12 },workflowPredeterminationNotSent.ProcNums);
			Assert.AreEqual("SendFailed",workflowPredeterminationNotSent.Reason);
			Assert.AreEqual(501L,workflowPredeterminationNotSent.ClaimNum);
			Assert.AreEqual("clearinghouse 3",workflowPredeterminationNotSent.Detail);
			Assert.AreEqual("patient 42, plan 7, procedure(s) 11,12, preauthorization 501: SendFailed",predetNotSent.GetLogText());
			WorkflowPredeterminationNotSent workflowPredeterminationNoPlan=new PredetNotSent { PatNum=42,PlanNum=7,ProcNums=new List<long> { 11 },
				Reason=PredetReasons.NO_INSURANCE }.ToBody();
			Assert.IsNull(workflowPredeterminationNoPlan.PlanNum);
			Assert.IsNull(workflowPredeterminationNoPlan.ClaimNum);
			Assert.IsNull(workflowPredeterminationNoPlan.Detail);
			Assert.AreEqual(PredetReasons.OTHER,new PredetNotSent { PatNum=42,ProcNums=new List<long> { 11 },Reason="Something new" }.ToBody().Reason);
		}

		[TestMethod]
		public void TaskText_NumbersAndCodes() {
			string text=PredetPreAuths.GetWithdrawTaskText("D2740","3",new DateOnly(2026,12,6),501);
			StringAssert.StartsWith(text,"Withdraw the predetermination of D2740 #3 with the payer");
			StringAssert.Contains(text,"preauthorization #501");
		}

		[TestMethod]
		public void QuietTime_DefaultAndBounds() {
			Assert.AreEqual(15,PredetLogic.ParseQuietMinutes(null));
			Assert.AreEqual(15,PredetLogic.ParseQuietMinutes("0"));
			Assert.AreEqual(15,PredetLogic.ParseQuietMinutes("241"));
			Assert.AreEqual(15,PredetLogic.ParseQuietMinutes("ten"));
			Assert.AreEqual(1,PredetLogic.ParseQuietMinutes(" 1 "));
			Assert.AreEqual(240,PredetLogic.ParseQuietMinutes("240"));
		}
		#endregion What the program makes and sends

		#region The follow-up settings and the appointments' copy
		[TestMethod]
		public void FollowUpSettings_Json_Defaults_Bounds() {
			JsonElement jsonElement=JsonDocument.Parse("{\"PortionRiseTolerance\":\"x\",\"DaysBeforeAppointment\":4,\"Task\":{\"TaskListNum\":21,\"PriorityDefNum\":null},"
				+"\"Other\":1}").RootElement;
			PredetFollowUpSettings predetFollowUpSettings=PredetFollowUpSettings.FromJson(jsonElement);
			Assert.AreEqual(300m,predetFollowUpSettings.PortionRiseTolerance,"A value of the wrong type keeps the default.");
			Assert.AreEqual(4,predetFollowUpSettings.DaysBeforeAppointment);
			Assert.AreEqual(7,predetFollowUpSettings.DefaultDaysToAnswer);
			Assert.AreEqual(21,predetFollowUpSettings.TaskListNum);
			Assert.AreEqual(0,predetFollowUpSettings.Check().Count);
			predetFollowUpSettings.TaskListNum=0;
			JsonObject jsonObject=predetFollowUpSettings.ToJson(jsonElement);
			Assert.AreEqual(1,jsonObject["Other"]!.GetValue<int>());
			Assert.IsNull(jsonObject["Task"]);
			Assert.IsTrue(jsonObject.ContainsKey("Task"),"No task list: Task is sent as null (the API's default list).");
			predetFollowUpSettings.DaysBeforeAppointment=31;
			predetFollowUpSettings.AnswersNeeded=0;
			Assert.AreEqual(2,predetFollowUpSettings.Check().Count);
		}

		[TestMethod]
		public void StatesCache_ReadOnce_ThenAgainAfterTheMaxAge() {
			TimeProviderManual timeProvider=new TimeProviderManual(new DateTimeOffset(2026,12,6,10,0,0,TimeSpan.Zero));
			PredetStatesCache predetStatesCache=new PredetStatesCache(timeProvider);
			Assert.IsNull(predetStatesCache.Get(5));
			Assert.IsTrue(predetStatesCache.StartRead(5));
			Assert.IsFalse(predetStatesCache.StartRead(5),"Being read: not twice.");
			predetStatesCache.Set(5,new PredetRead { PatNum=5 });
			Assert.IsNotNull(predetStatesCache.Get(5));
			Assert.IsFalse(predetStatesCache.StartRead(5));
			timeProvider.Advance(PredetStatesCache.MaxAge+TimeSpan.FromSeconds(1));
			Assert.IsNull(predetStatesCache.Get(5));
			Assert.IsTrue(predetStatesCache.StartRead(5));
			predetStatesCache.Set(5,null);
			Assert.IsFalse(predetStatesCache.Get(5)!.IsShown,"A read that gave nothing is kept as not shown.");
		}
		#endregion The follow-up settings and the appointments' copy

		private static WorkflowPredetermination State(string state,Action<WorkflowPredetermination>? actionMore=null) {
			WorkflowPredetermination workflowPredetermination=new WorkflowPredetermination { PatNum=5,ProcNum=1,State=state,
				Decision=state==PredetLogic.STATE_WAITING ? PredetLogic.DECISION_YES : null };
			actionMore?.Invoke(workflowPredetermination);
			return workflowPredetermination;
		}

		private sealed class TimeProviderManual:TimeProvider {
			private DateTimeOffset _dateTimeNow;

			public TimeProviderManual(DateTimeOffset dateTimeNow) {
				_dateTimeNow=dateTimeNow;
			}

			public override DateTimeOffset GetUtcNow() {
				return _dateTimeNow;
			}

			public void Advance(TimeSpan timeSpan) {
				_dateTimeNow+=timeSpan;
			}
		}
	}
}
