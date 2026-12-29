// PAYER-FREQ (docs/specs/payer-history-frequencies.md, sections 1.5 and 1.6): why a Treatment Plan row's insurance is $0 (TpFrequencyReason:
// the program's limit and the API's override note, the tooltip, primary before secondary, nothing for any other estimate), and the Appointments
// module's marks against the fake API (PayerHistoryMarks: one read per view with its dates, 31 days a read, every page; each mark from each state,
// "?" for a line to check; none without the capability or the permission; the bubble's lines; the double-click's target; a failure logged once),
// and the wiring read from the source. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;
using ClaimProc=OpenPmsDentalBusiness.ClaimProc;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class PayerHistoryMarksTests {
		private const long UserNum=7;
		private const long PatNum=4101;
		private static readonly CultureInfo _cultureUs=CultureInfo.GetCultureInfo("en-US");
		private const string NoteYears="Frequency limit 2 per 3 years, last 03/04/2025, per the payer";
		private const string NoteLifetime="Frequency limit 1 per lifetime, last 11/02/2019, per the payer";
		private const string NoteBenefitYear="Frequency limit 2 per benefit year, last 06/15/2026, per the payer";

		#region 1.5 The Treatment Plan row
		private static ClaimProc Estimate(string estimateNote="",double insEstTotalOverride=-1,string remarks="") {
			return new ClaimProc { EstimateNote=estimateNote,InsEstTotalOverride=insEstTotalOverride,Remarks=remarks };
		}

		[TestMethod]
		public void Row_TheProgramsLimit() {
			TpFrequencyReason tpFrequencyReason=TpFrequencyReason.Get(Estimate("Frequency Limitation"),null);
			Assert.AreEqual(" - Frequency Limitation",tpFrequencyReason.Suffix);
			Assert.AreEqual("Primary: Frequency Limitation",tpFrequencyReason.ToolTip);
			Assert.AreEqual(" - Frequency Limitation",TpFrequencyReason.Get(Estimate("Frequency Limitation",insEstTotalOverride:0),null).Suffix,
				"an override of $0 still shows $0 for the limit");
			Assert.AreEqual("",TpFrequencyReason.Get(Estimate("Frequency Limitation",insEstTotalOverride:45),null).Suffix,
				"staff's own estimate: insurance is not $0, no reason");
			Assert.AreEqual("Primary: Over annual max, Frequency Limitation",
				TpFrequencyReason.Get(Estimate("Over annual max, Frequency Limitation"),null).ToolTip,"the whole note in the tooltip");
		}

		[TestMethod]
		public void Row_TheApisOverride_TheTextBeforeTheFirstComma() {
			TpFrequencyReason tpFrequencyReason=TpFrequencyReason.Get(Estimate(insEstTotalOverride:0,remarks:NoteYears),null);
			Assert.AreEqual(" - Frequency limit 2 per 3 years",tpFrequencyReason.Suffix);
			Assert.AreEqual("Primary: "+NoteYears,tpFrequencyReason.ToolTip);
			Assert.AreEqual(" - Frequency limit 1 per lifetime",TpFrequencyReason.Get(Estimate(insEstTotalOverride:0,remarks:NoteLifetime),null).Suffix);
			Assert.AreEqual(" - Frequency limit 2 per benefit year",TpFrequencyReason.Get(Estimate(insEstTotalOverride:0,remarks:NoteBenefitYear),null).Suffix);
			Assert.AreEqual(" - Frequency limit 2 per year",TpFrequencyReason.Get(Estimate(insEstTotalOverride:0,remarks:"Frequency limit 2 per year"),null).Suffix,
				"no comma: the whole note");
			Assert.AreEqual("",TpFrequencyReason.Get(Estimate(insEstTotalOverride:-1,remarks:NoteYears),null).Suffix,"the override taken away: no reason");
			Assert.AreEqual("",TpFrequencyReason.Get(Estimate(insEstTotalOverride:0,remarks:"Patient asked for a courtesy, approved by the office"),null).Suffix,
				"staff's own $0 with their own remark: not the API's");
		}

		[TestMethod]
		public void Row_TheApisOverride_TheRemarksFirstLineOnly() {
			TpFrequencyReason tpFrequencyReason=TpFrequencyReason.Get(Estimate(insEstTotalOverride:0,remarks:NoteYears+"\r\nPatient asked about the cost"),null);
			Assert.AreEqual(" - Frequency limit 2 per 3 years",tpFrequencyReason.Suffix,"the API's line before staff's remark");
			Assert.AreEqual("Primary: "+NoteYears,tpFrequencyReason.ToolTip,"staff's own remark stays out of the tooltip");
			Assert.AreEqual("",TpFrequencyReason.Get(Estimate(insEstTotalOverride:0,remarks:"Patient asked about the cost\r\n"+NoteYears),null).Suffix,
				"the API's reason is only ever the first line");
		}

		[TestMethod]
		public void Row_ZeroForFrequency_WhateverShowMaxDed() {
			Assert.IsTrue(TpFrequencyReason.IsZeroForFrequency(Estimate(insEstTotalOverride:0,remarks:NoteYears)),"the API's $0 in the remark");
			Assert.IsTrue(TpFrequencyReason.IsZeroForFrequency(Estimate(NoteYears,insEstTotalOverride:0)),"the API's $0 in the estimate's note");
			Assert.IsTrue(TpFrequencyReason.IsZeroForFrequency(Estimate("Frequency Limitation",insEstTotalOverride:0)),"the program's $0");
			Assert.IsFalse(TpFrequencyReason.IsZeroForFrequency(Estimate(insEstTotalOverride:-1,remarks:NoteYears)),"no override: the estimate as computed");
			Assert.IsFalse(TpFrequencyReason.IsZeroForFrequency(Estimate(insEstTotalOverride:0,remarks:"Courtesy, approved by the office")),
				"staff's own $0: as Open Dental shows it");
			Assert.IsFalse(TpFrequencyReason.IsZeroForFrequency(null));
			ClaimProc claimProc=Estimate(insEstTotalOverride:0,remarks:NoteYears);
			claimProc.BaseEst=80;
			Assert.AreEqual(0m,TpCoverageFacts.Of(claimProc,isPrimary:true).WithoutMax,"Ins Max and Deduct off: the primary's $0");
			Assert.AreEqual(0m,TpCoverageFacts.Of(claimProc,isPrimary:false).WithoutMax,"Ins Max and Deduct off: the secondary's $0");
			claimProc.InsEstTotalOverride=-1;
			Assert.AreEqual(80m,TpCoverageFacts.Of(claimProc,isPrimary:true).WithoutMax,"no $0 of the API's: the estimate as computed");
		}

		[TestMethod]
		public void Row_TheApisOverride_InTheEstimatesNote() {
			TpFrequencyReason tpFrequencyReason=TpFrequencyReason.Get(Estimate(NoteYears,insEstTotalOverride:0),null);
			Assert.AreEqual(" - Frequency limit 2 per 3 years",tpFrequencyReason.Suffix,"the API's note in EstimateNote");
			Assert.AreEqual("Primary: "+NoteYears,tpFrequencyReason.ToolTip);
			Assert.AreEqual(" - Frequency limit 1 per lifetime",
				TpFrequencyReason.Get(Estimate("Over annual max, "+NoteLifetime,insEstTotalOverride:0),null).Suffix,"after another note of the program's");
			Assert.AreEqual("Primary: Over annual max, "+NoteLifetime,
				TpFrequencyReason.Get(Estimate("Over annual max, "+NoteLifetime,insEstTotalOverride:0),null).ToolTip,"the whole note in the tooltip");
			Assert.AreEqual(" - Frequency limit 2 per benefit year",
				TpFrequencyReason.Get(Estimate(NoteBenefitYear,insEstTotalOverride:0,remarks:NoteYears),null).Suffix,"the estimate's note before the remark");
			Assert.AreEqual("",TpFrequencyReason.Get(Estimate(NoteYears,insEstTotalOverride:-1),null).Suffix,"no $0 override: not the API's $0");
		}

		[TestMethod]
		public void Row_PrimaryThenSecondary_EachPlansNoteInTheTooltip() {
			TpFrequencyReason tpFrequencyReasonSec=TpFrequencyReason.Get(Estimate(),Estimate(insEstTotalOverride:0,remarks:NoteLifetime));
			Assert.AreEqual(" - Frequency limit 1 per lifetime",tpFrequencyReasonSec.Suffix,"the secondary's when the primary has none");
			Assert.AreEqual("Secondary: "+NoteLifetime,tpFrequencyReasonSec.ToolTip);
			TpFrequencyReason tpFrequencyReasonBoth=TpFrequencyReason.Get(Estimate("Frequency Limitation"),Estimate(insEstTotalOverride:0,remarks:NoteYears));
			Assert.AreEqual(" - Frequency Limitation",tpFrequencyReasonBoth.Suffix,"one reason per row: the primary's");
			Assert.AreEqual("Primary: Frequency Limitation\r\nSecondary: "+NoteYears,tpFrequencyReasonBoth.ToolTip);
			Assert.AreSame(TpFrequencyReason.None,TpFrequencyReason.Get(null,null),"no plan: nothing");
			Assert.AreSame(TpFrequencyReason.None,TpFrequencyReason.Get(Estimate("Over annual max"),Estimate()),"another reason: nothing");
			Assert.AreEqual(" - Limite",TpFrequencyReason.Get(Estimate("Frequency Limitation"),null,x => x=="Frequency Limitation" ? "Limite" : x).Suffix,
				"the program's words translated, the API's as written");
		}

		[TestMethod]
		public void Row_Wiring_WhateverShowMaxDed_DiscountPlanAsBefore() {
			string source=ClaimsReviewFailureTests.ReadSource("OpenPmsDentalBusiness","Db Multi Table","TreatmentPlanModules.cs");
			int indexDiscount=source.IndexOf("if(tpRowFacts.DiscountPlanAmt!=null) {\r\n\t\t\t\t\tif(tpRowFacts.IsOverFrequency) {",StringComparison.Ordinal);
			Assert.IsTrue(indexDiscount>0,"the discount plan's reason as before");
			int indexReason=source.IndexOf("row.Description+=tpRowFacts.FrequencyReason.Suffix;",StringComparison.Ordinal);
			Assert.IsTrue(indexReason>indexDiscount,"in the discount plan's else");
			string between=source.Substring(indexDiscount,indexReason-indexDiscount);
			StringAssert.Contains(between,"else {//PAYER-FREQ");
			Assert.IsFalse(between.Contains("showMaxDeductions"),"shown whatever Show Max/Ded is set to");
			StringAssert.Contains(source.Substring(indexReason,600),"row.Description+=tpRowFacts.FrequencyReason.Suffix;");
			StringAssert.Contains(source.Substring(indexReason,600),"row.DescriptionToolTip=tpRowFacts.FrequencyReason.ToolTip;");
			Assert.AreEqual(1,CountOf(source,"TpFrequencyReason.Get("),"computes nothing else: only the description and its tooltip");
			string sourceTreat=ClaimsReviewFailureTests.ReadSource("OpenPmsDental","Main Modules","ControlTreat.cs");
			StringAssert.Contains(sourceTreat,"PayerFreqAddToolTip(row,_listTpRowsMain[i].DescriptionToolTip);");
			StringAssert.Contains(sourceTreat,"PayerFreqInitialize();");
			StringAssert.Contains(ClaimsReviewFailureTests.ReadSource("OpenPmsDental","Main Modules","ControlTreat.PayerHistory.cs"),
				"gridMain.FuncGetCellToolTip=PayerFreqGetCellToolTip;");
		}

		private static int CountOf(string text,string value) {
			int count=0;
			for(int index=text.IndexOf(value,StringComparison.Ordinal);index>=0;index=text.IndexOf(value,index+value.Length,StringComparison.Ordinal)) {
				count++;
			}
			return count;
		}
		#endregion 1.5 The Treatment Plan row

		#region 1.6 The Appointments module
		private static WorkflowFrequencyCheck Check(string state,decimal owes=0m,params WorkflowFrequencyLine[] arrayLines) {
			return new WorkflowFrequencyCheck { AptNum=77,PatNum=PatNum,State=state,PatientOwes=owes,Lines=arrayLines.ToList() };
		}

		private static WorkflowFrequencyLine LineOver(string procCode,int quantity,string period,int periods,params string[] arrayDates) {
			return new WorkflowFrequencyLine { ProcCode=procCode,Over=true,How="Estimate",
				Limit=new WorkflowFrequencyLimit { Quantity=quantity,Period=period,Periods=periods,Per="Patient",Held=true },
				Services=arrayDates.Select(x => new WorkflowFrequencyService { Date=DateOnly.ParseExact(x,"yyyy-MM-dd",CultureInfo.InvariantCulture) }).ToList() };
		}

		private static WorkflowFrequencyLine LineCheck(string procCode,string checkReason) {
			return new WorkflowFrequencyLine { ProcCode=procCode,Over=false,How="Check",CheckReason=checkReason };
		}

		[TestMethod]
		public void Mark_EachState() {
			Assert.AreEqual("$",PayerHistoryMarks.GetMark(Check(PayerHistoryClient.StateRead,508m)));
			Assert.AreEqual("$",PayerHistoryMarks.GetMark(Check(PayerHistoryClient.StateReadEarlier,40m)),"read at booking");
			Assert.AreEqual("",PayerHistoryMarks.GetMark(Check(PayerHistoryClient.StateRead,0m)),"nothing owed");
			Assert.AreEqual("?",PayerHistoryMarks.GetMark(Check(PayerHistoryClient.StateUnread)));
			Assert.AreEqual("?",PayerHistoryMarks.GetMark(Check(PayerHistoryClient.StateRead,0m,LineCheck("D0274","NoTooth"))),"a line to check by hand");
			Assert.AreEqual("$",PayerHistoryMarks.GetMark(Check(PayerHistoryClient.StateRead,95m,LineCheck("D0274","NoTooth"))),"owing wins");
			Assert.AreEqual("",PayerHistoryMarks.GetMark(Check(PayerHistoryClient.StateWaiting)));
			Assert.AreEqual("",PayerHistoryMarks.GetMark(Check(PayerHistoryClient.StateMissed)));
			Assert.AreEqual("",PayerHistoryMarks.GetMark(null),"not listed");
			Assert.AreEqual(PayerHistoryMarkOpen.TreatPlan,PayerHistoryMarks.GetOpen("$"),"as OpenTreatPlan");
			Assert.AreEqual(PayerHistoryMarkOpen.ApptEdit,PayerHistoryMarks.GetOpen("?"),"where Read Payer History is");
			Assert.AreEqual(PayerHistoryMarkOpen.None,PayerHistoryMarks.GetOpen(""));
		}

		[TestMethod]
		public void Bubble_TheLines() {
			Assert.AreEqual("Payer history: patient owes $508.00 (D1110 over limit: 2 per year, last 6/15/2026)",
				PayerHistoryMarks.GetBubbleLine(Check(PayerHistoryClient.StateRead,508m,LineOver("D1110",2,"Years",1,"2026-01-12","2026-06-15")),_cultureUs));
			Assert.AreEqual("Payer history: patient owes $1,208.00 (D1110 over limit: 2 per year, last 6/15/2026, and 2 more)",
				PayerHistoryMarks.GetBubbleLine(Check(PayerHistoryClient.StateRead,1208m,LineOver("D1110",2,"Years",1,"2026-06-15"),
					LineOver("D2740",1,"Years",5,"2023-03-02"),LineOver("D0210",1,"Years",3,"2025-03-04")),_cultureUs));
			Assert.AreEqual("Payer history: not read, check the payer's site",PayerHistoryMarks.GetBubbleLine(Check(PayerHistoryClient.StateUnread),_cultureUs));
			Assert.AreEqual("Payer history: check by hand (D0274: the payer names no tooth)",
				PayerHistoryMarks.GetBubbleLine(Check(PayerHistoryClient.StateRead,0m,LineCheck("D0274","NoTooth")),_cultureUs));
			Assert.AreEqual("",PayerHistoryMarks.GetBubbleLine(Check(PayerHistoryClient.StateWaiting),_cultureUs),"no mark, no line");
			Assert.AreEqual("1 per 5 years per tooth",PayerHistoryMarks.GetLimitText(new WorkflowFrequencyLimit { Quantity=1,Period="Years",Periods=5,Per="Tooth" },_cultureUs));
			Assert.AreEqual("2 per benefit year",PayerHistoryMarks.GetLimitText(new WorkflowFrequencyLimit { Quantity=2,Period="ServiceYear",Periods=1,Per="Patient" },_cultureUs));
			Assert.AreEqual("1 per lifetime",PayerHistoryMarks.GetLimitText(new WorkflowFrequencyLimit { Quantity=1,Period="Lifetime",Periods=1,Per="Patient" },_cultureUs));
			Assert.AreEqual("D4341 over limit",PayerHistoryMarks.GetOverText(new WorkflowFrequencyLine { ProcCode="D4341",Over=true,How="Override" },_cultureUs),
				"the payer gave no limit or service");
		}

		[TestMethod]
		public void Bubble_TheApisReason_AsItWroteIt() {
			WorkflowFrequencyLine workflowFrequencyLine=LineOver("D1110",2,"Years",1,"2026-06-15");
			workflowFrequencyLine.Reason="Frequency limit 2 per year, last 06/15/2026, per the payer";
			Assert.AreEqual("Payer history: patient owes $508.00 (D1110: Frequency limit 2 per year, last 06/15/2026, per the payer)",
				PayerHistoryMarks.GetBubbleLine(Check(PayerHistoryClient.StateRead,508m,workflowFrequencyLine),_cultureUs));
			workflowFrequencyLine.Reason="  ";
			Assert.AreEqual("D1110 over limit: 2 per year, last 6/15/2026",PayerHistoryMarks.GetOverText(workflowFrequencyLine,_cultureUs),
				"no reason: the program's own words");
			WorkflowFrequencyLine workflowFrequencyLineCheck=LineCheck("D2740","NoTooth");
			workflowFrequencyLineCheck.Reason="Check by hand: the payer shows a D2740 on a tooth it does not name";
			workflowFrequencyLineCheck.CheckByHand=true;
			Assert.AreEqual("Payer history: check by hand (D2740: the payer names no tooth)",
				PayerHistoryMarks.GetBubbleLine(Check(PayerHistoryClient.StateRead,0m,workflowFrequencyLineCheck),_cultureUs),
				"a line to check keeps the program's own words, which are translated");
		}

		[TestMethod]
		public void Shown_OnlyWithTheCapabilityAndThePermissions() {
			Assert.IsTrue(PayerHistoryMarks.IsShown(true,true,true));
			Assert.IsFalse(PayerHistoryMarks.IsShown(false,true,true),"without the capability");
			Assert.IsFalse(PayerHistoryMarks.IsShown(true,false,true),"without TPModule");
			Assert.IsFalse(PayerHistoryMarks.IsShown(true,true,false),"without AppointmentsModule");
			using(Rig rig=new Rig(x => x.IsReadListed=false)) {
				Assert.IsTrue(PayerHistoryMarks.IsServed(rig.ReadCapabilities()),"the marks need only the list");
			}
			using(Rig rig=new Rig(x => x.IsFeatureListed=false)) {
				Assert.IsFalse(PayerHistoryMarks.IsServed(rig.ReadCapabilities()));
			}
			Assert.IsFalse(PayerHistoryMarks.IsServed(null));
		}

		[TestMethod]
		public void ReadView_OneReadWithItsDates_EveryPage() {
			using Rig rig=new Rig(x => x.PageLimitMax=2);
			for(long aptNum=1;aptNum<=5;aptNum++) {
				rig.Fake.Set(aptNum,PatNum+aptNum,PayerHistoryClient.StateRead,x => x.PatientOwes=10m);
			}
			rig.Fake.Set(9,PatNum,PayerHistoryClient.StateUnread,x => x.AptDateTime=new DateTimeOffset(2026,12,30,9,0,0,TimeSpan.FromHours(-8)));
			PayerHistoryView payerHistoryView=rig.Marks.ReadView(new DateTime(2026,12,20),new DateTime(2026,12,26));
			Assert.IsFalse(payerHistoryView.IsFailed);
			CollectionAssert.AreEquivalent(new long[] { 1,2,3,4,5 },payerHistoryView.ByAptNum.Keys.ToList(),"the week's visits, not the 30th");
			List<string> listGets=rig.Fake.ListCalls.Where(x => x.StartsWith("GET",StringComparison.Ordinal)).ToList();
			Assert.AreEqual(3,listGets.Count,"three pages of one read");
			StringAssert.StartsWith(listGets[0],"GET /api/v1/workflow/frequencychecks?DateFrom=2026-12-20&DateTo=2026-12-26&Offset=0&Limit=200");
			StringAssert.Contains(listGets[1],"Offset=2");
			Assert.AreEqual("$",PayerHistoryMarks.GetMark(payerHistoryView.Get(3)));
			Assert.IsNull(payerHistoryView.Get(9));
		}

		[TestMethod]
		public void ReadView_AtMost31DaysARead() {
			List<(DateTime DateFrom,DateTime DateTo)> listSpans=PayerHistoryMarks.GetSpans(new DateTime(2026,12,1),new DateTime(2027,1,31));
			Assert.AreEqual(2,listSpans.Count);
			Assert.AreEqual((new DateTime(2026,12,1),new DateTime(2026,12,31)),listSpans[0]);
			Assert.AreEqual((new DateTime(2027,1,1),new DateTime(2027,1,31)),listSpans[1]);
			Assert.AreEqual(1,PayerHistoryMarks.GetSpans(new DateTime(2026,12,21),new DateTime(2026,12,21)).Count,"a day");
			using Rig rig=new Rig();
			Assert.IsFalse(rig.Marks.ReadView(new DateTime(2026,12,1),new DateTime(2027,1,31)).IsFailed,"the API refuses more than 31 days: two reads");
			Assert.AreEqual(2,rig.Fake.ListCalls.Count(x => x.StartsWith("GET",StringComparison.Ordinal)));
		}

		[TestMethod]
		public void ReadView_Refused_NoMarks_LoggedOnceWithItsCode() {
			using Rig rig=new Rig(x => x.UsersWithoutListPermission.Add(UserNum));
			rig.Fake.Set(77,PatNum,PayerHistoryClient.StateRead,x => x.PatientOwes=508m);
			PayerHistoryView payerHistoryView=rig.Marks.ReadView(new DateTime(2026,12,21),new DateTime(2026,12,21));
			Assert.IsTrue(payerHistoryView.IsFailed);
			Assert.AreEqual(0,payerHistoryView.ByAptNum.Count,"no marks");
			rig.Marks.ReadView(new DateTime(2026,12,21),new DateTime(2026,12,21));
			Assert.AreEqual(1,rig.ListApiLog.Count,"once, not at each refresh");
			StringAssert.Contains(rig.ListApiLog[0],"listWorkflowFrequencyChecks: status=403 code=forbidden");
			Assert.IsFalse(rig.ListApiLog[0].Contains("Synthetic detail"));
		}

		[TestMethod]
		public void Wiring_TheModuleAndThePanel() {
			string sourceAppt=ClaimsReviewFailureTests.ReadSource("OpenPmsDental","Main Modules","ControlAppt.cs");
			StringAssert.Contains(ClaimsReviewFailureTests.MethodBody(sourceAppt,"private void RefreshAppointmentsIfNeeded("),"PayerHistoryRequestView(dateStart,dateEnd);",
				"one read per view, on the module's refresh");
			StringAssert.Contains(sourceAppt,"PayerHistoryInitialize();");
			string source=ClaimsReviewFailureTests.ReadSource("OpenPmsDental","Main Modules","ControlAppt.PayerHistory.cs");
			string request=ClaimsReviewFailureTests.MethodBody(source,"private void PayerHistoryRequestView(");
			StringAssert.Contains(request,"EnumPermType.TPModule");
			StringAssert.Contains(request,"EnumPermType.AppointmentsModule");
			StringAssert.Contains(request,"PayerHistoryMarks.IsServedKept()");
			StringAssert.Contains(request,"PayerHistoryClient.EventUpdated","read again on the event");
			StringAssert.Contains(request,"x => BeginInvoke(x)");
			StringAssert.Contains(ClaimsReviewFailureTests.MethodBody(source,"private void contrApptPanel_PayerHistoryMarkDoubleClicked("),
				"GlobalFormOpenDental.GoToModule(EnumModuleType.TreatPlan,patNum:e.PatNum);");
			string sourcePanel=ClaimsReviewFailureTests.ReadSource("OpenPmsDental","UI","Appt","ControlApptPanel.cs");
			StringAssert.Contains(sourcePanel,"pointDraw=DrawPayerHistoryMark(g,pointDraw,dataRoww,widthAppt,heightAppt);");
			Assert.IsTrue(sourcePanel.IndexOf("DrawPayerHistoryMark(",StringComparison.Ordinal)>sourcePanel.IndexOf("#region UR\r\n\t\t\tpointDraw=new Point(",StringComparison.Ordinal),
				"after the upper right elements");
			StringAssert.Contains(sourcePanel,"y=DrawBubblePayerHistory(g,fontBubble,dataRow,x,y,_rectangleBubble.Width);");
			string doubleClick=ClaimsReviewFailureTests.MethodBody(sourcePanel,"protected override void OnDoubleClick(");
			Assert.IsTrue(doubleClick.IndexOf("TryPayerHistoryMarkDoubleClick()",StringComparison.Ordinal)<doubleClick.IndexOf("OnApptDoubleClicked(appt)",StringComparison.Ordinal),
				"the mark first; elsewhere on the appointment unchanged");
			string sourceMark=ClaimsReviewFailureTests.ReadSource("OpenPmsDental","UI","Appt","ControlApptPanel.PayerHistory.cs");
			StringAssert.Contains(sourceMark,"UiTheme.Warning","the theme's warning colour");
			StringAssert.Contains(sourceMark,"PayerHistoryMarkOpen.TreatPlan");
		}

		private sealed class Rig:IDisposable {
			public FakeApiServer Server { get; }
			public ApiTransport Transport { get; }
			public ApiSession Session { get; }
			public PayerHistoryMarks Marks { get; }
			public List<string> ListLog { get; }=new List<string>();
			public List<string> ListApiLog { get; }=new List<string>();

			public Rig(Action<FakePayerHistoryApi>? actionFake=null) {
				Server=ApiTestKit.StartServer();
				Server.PayerHistory=new FakePayerHistoryApi();
				actionFake?.Invoke(Server.PayerHistory);
				Transport=ApiTestKit.CreateTransport(Server.Address,ListLog);
				Session=ApiSession.Open(Transport,TimeProvider.System,UserNum,ApiAuthMethod.Password,"WS-EXAMPLE");
				Marks=new PayerHistoryMarks(() => Session,x => { lock(ListApiLog) { ListApiLog.Add(x); } });
			}

			public FakePayerHistoryApi Fake {
				get {
					return Server.PayerHistory!;
				}
			}

			public SystemCapabilities ReadCapabilities() {
				return Session.Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities)).Value!;
			}

			public void Dispose() {
				Transport.Dispose();
				Server.Dispose();
			}
		}
		#endregion 1.6 The Appointments module
	}
}
