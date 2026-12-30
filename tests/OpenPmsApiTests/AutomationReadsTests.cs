// PLAIN-READS (docs/port-notes/PLAIN-READS.md): what the automations ask of a patient, through the OpenPMS API, against the fake API's rows, with the questions counted. That both ways give the same
// rows is the trial's (tests/ApiTrialTests/Reads/PlainReads.cs). No database exists in this suite. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using Allergy=OpenPmsDentalBusiness.Allergy;
using AllergyDef=OpenPmsDentalBusiness.AllergyDef;
using Appointment=OpenPmsDentalBusiness.Appointment;
using InsPlan=OpenPmsDentalBusiness.InsPlan;
using InsSub=OpenPmsDentalBusiness.InsSub;
using LabPanel=OpenPmsDentalBusiness.LabPanel;
using LabResult=OpenPmsDentalBusiness.LabResult;
using PatPlan=OpenPmsDentalBusiness.PatPlan;
using PatRestriction=OpenPmsDentalBusiness.PatRestriction;
using ProcNote=OpenPmsDentalBusiness.ProcNote;
using Procedure=OpenPmsDentalBusiness.Procedure;
using RefAttach=OpenPmsDentalBusiness.RefAttach;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class AutomationReadsTests {
		private const long PATIENT=21;
		private const long OTHER=22;
		private PlainRowsKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new PlainRowsKit(ApiArea.Procedures,ApiArea.Appointments,ApiArea.Patients,ApiArea.InsuranceSetup,ApiArea.Clinical);
		}

		[TestCleanup]
		public void TestCleanup() {
			_kit.Dispose();
		}

		private long AddProcedure(string procDate,string status,string? dateComplete=null,long codeNum=3,long patNum=PATIENT) {
			return _kit.Add<Procedure>(new JsonObject { ["PatNum"]=patNum,["ProcDate"]=procDate,["DateComplete"]=dateComplete,["ProcStatus"]=status,["CodeNum"]=codeNum });
		}

		[TestMethod]
		public void ARestriction_IsThatPatientsOwn() {
			_kit.Add<PatRestriction>(new JsonObject { ["PatNum"]=PATIENT,["PatRestrictType"]="ApptSchedule" });
			Assert.IsTrue(PatRestrictions.IsRestricted(PATIENT,PatRestrict.ApptSchedule));
			Assert.AreEqual(1,_kit.TakeRequests().Count);
			Assert.IsFalse(PatRestrictions.IsRestricted(OTHER,PatRestrict.ApptSchedule));
			_kit.TakeRequests();
			Assert.IsFalse(PatRestrictions.IsRestricted(0,PatRestrict.ApptSchedule));
			Assert.AreEqual(0,_kit.TakeRequests().Count,"nobody");
		}

		///<summary>The first in the window's order who referred the patient, not one whom the patient was referred to.</summary>
		[TestMethod]
		public void TheReferralSource_IsTheFirstOfThoseWhoReferred() {
			void add(long referralNum,string refType,int itemOrder) => _kit.Add<RefAttach>(new JsonObject { ["PatNum"]=PATIENT,["ReferralNum"]=referralNum,["RefType"]=refType,["ItemOrder"]=itemOrder });
			add(8,"RefFrom",3);
			add(7,"RefTo",0);
			add(9,"RefFrom",1);
			Assert.AreEqual(9L,RefAttaches.GetReferralNum(PATIENT));
			Assert.AreEqual(0L,RefAttaches.GetReferralNum(OTHER));
		}

		///<summary>Inactive ones are left out on request; a kind that no longer exists is no kind.</summary>
		[TestMethod]
		public void Allergies_AreNamedByTheirKinds() {
			long allergyDefNum=_kit.Add<AllergyDef>(new JsonObject { ["Description"]="Sample latex" });
			long allergyDefNumOld=_kit.Add<AllergyDef>(new JsonObject { ["Description"]="Sample pollen" });
			_kit.Add<Allergy>(new JsonObject { ["PatNum"]=PATIENT,["AllergyDefNum"]=allergyDefNum,["StatusIsActive"]=true });
			_kit.Add<Allergy>(new JsonObject { ["PatNum"]=PATIENT,["AllergyDefNum"]=allergyDefNumOld,["StatusIsActive"]=false });
			_kit.Add<Allergy>(new JsonObject { ["PatNum"]=PATIENT,["AllergyDefNum"]=999999,["StatusIsActive"]=true });
			_kit.TakeRequests();
			Assert.AreEqual("Sample latex",string.Join(",",AllergyDefs.GetAllergyDefs(PATIENT,false).Select(x => x.Description)));
			Assert.AreEqual(2,_kit.TakeRequests().Count,"the allergies, and their kinds");
			Assert.AreEqual("Sample latex,Sample pollen",string.Join(",",AllergyDefs.GetAllergyDefs(PATIENT,true).Select(x => x.Description)));
			Assert.AreEqual(0,AllergyDefs.GetAllergyDefs(OTHER,true).Count);
		}

		[TestMethod]
		public void LabResults_AreThoseOfThePatientsPanels() {
			long labPanelNum=_kit.Add<LabPanel>(new JsonObject { ["PatNum"]=PATIENT });
			long labPanelNumOther=_kit.Add<LabPanel>(new JsonObject { ["PatNum"]=OTHER });
			_kit.Add<LabResult>(new JsonObject { ["LabPanelNum"]=labPanelNum,["TestName"]="Sample test" });
			_kit.Add<LabResult>(new JsonObject { ["LabPanelNum"]=labPanelNumOther,["TestName"]="Another" });
			Assert.AreEqual("Sample test",string.Join(",",LabResults.GetAllForPatient(PATIENT).Select(x => x.TestName)));
		}

		///<summary>Of every plan, each carrier once.</summary>
		[TestMethod]
		public void Carriers_AreThoseOfThePatientsPlans() {
			long planNum=_kit.Add<InsPlan>(new JsonObject { ["CarrierNum"]=31 });
			long planNumSecond=_kit.Add<InsPlan>(new JsonObject { ["CarrierNum"]=32 });
			foreach(long plan in new[] { planNum,planNumSecond,planNum }) {
				long insSubNum=_kit.Add<InsSub>(new JsonObject { ["PlanNum"]=plan });
				_kit.Add<PatPlan>(new JsonObject { ["PatNum"]=PATIENT,["InsSubNum"]=insSubNum });
			}
			_kit.TakeRequests();
			CollectionAssert.AreEquivalent(new long[] { 31,32 },AutomationDoNotBillIns.GetCarrierNumsForPat(PATIENT));
			Assert.AreEqual(3,_kit.TakeRequests().Count,"coverage, subscriptions and plans");
			Assert.AreEqual(0,AutomationDoNotBillIns.GetCarrierNumsForPat(OTHER).Count);
		}

		///<summary>By the day on which it was set complete, not by the day of the procedure.</summary>
		[TestMethod]
		public void ProceduresSetCompleteToday_AreFoundByThatDay() {
			long procNum=AddProcedure("2026-11-01","C","2026-12-01");
			AddProcedure("2026-12-01","C","2026-12-02");
			AddProcedure("2026-12-01","TP","2026-12-01");
			AddProcedure("2026-12-01","C","2026-12-01",codeNum:4);
			CollectionAssert.AreEqual(new[] { procNum },AutomationClinicMismatches.GetCompletedToday(PATIENT,new List<long> { 3 },new DateTime(2026,12,1)).Select(x => x.ProcNum).ToList());
		}

		///<summary>Both days are included; group notes and the notes only when they are asked for.</summary>
		[TestMethod]
		public void CompletedProceduresOfSomeDays_WithTheirNotes() {
			long procNumFirst=AddProcedure("2026-12-01","C");
			long procNumLast=AddProcedure("2026-12-03","C",codeNum:4);
			long procNumGroup=AddProcedure("2026-12-02","EC");
			AddProcedure("2026-11-30","C");
			AddProcedure("2026-12-04","C");
			AddProcedure("2026-12-02","TP");
			long procNumOther=AddProcedure("2026-12-02","C",patNum:OTHER);
			_kit.Add<ProcNote>(new JsonObject { ["PatNum"]=PATIENT,["ProcNum"]=procNumLast,["EntryDateTime"]="2026-12-03T10:00:00-08:00",["Note"]="Sample note",["UserNum"]=5,["Signature"]="",["SigIsTopaz"]=false,
				["UserNum2"]=0,["Signature2"]="" });
			DateTime dateStart=new DateTime(2026,12,1);
			DateTime dateStop=new DateTime(2026,12,3);
			List<long> listPatNums=new List<long> { PATIENT };
			CollectionAssert.AreEqual(new[] { procNumFirst,procNumLast },Procedures.GetCompletedForDateRange(dateStart,dateStop,listPatNums:listPatNums).Select(x => x.ProcNum).ToList());
			_kit.TakeRequests();
			List<Procedure> listProcedures=Procedures.GetCompletedForDateRange(dateStart,dateStop,listPatNums:listPatNums,includeNote:true,includeGroupNote:true);
			Assert.AreEqual(2,_kit.TakeRequests().Count,"the procedures, and their notes");
			Assert.AreEqual(procNumFirst+"|"+procNumLast+"|"+procNumGroup,string.Join("|",listProcedures.Select(x => x.ProcNum)));
			Assert.AreEqual("Sample note",listProcedures.Single(x => x.ProcNum==procNumLast).Note);
			CollectionAssert.AreEqual(new[] { procNumLast },Procedures.GetCompletedForDateRange(dateStart,dateStop,new List<long> { 4 },listPatNums).Select(x => x.ProcNum).ToList());
			CollectionAssert.AreEqual(new[] { procNumFirst,procNumLast,procNumOther },Procedures.GetCompletedForDateRange(dateStart,dateStop).Select(x => x.ProcNum).ToList(),"of everybody");
		}

		///<summary>By the server's time: what has begun already is not in the future.</summary>
		[TestMethod]
		public void FutureAppointments_AreScheduledOnesAfterNow() {
			DateTime dateTimeNow=MiscData.GetNowDateTime();
			long add(DateTime dateTime,string status,long patNum=PATIENT) => _kit.Add<Appointment>(new JsonObject { ["PatNum"]=patNum,["AptStatus"]=status,["AptDateTime"]=PracticeClock.ToApiText(dateTime) });
			long aptNumLater=add(dateTimeNow.AddDays(9),"Scheduled");
			long aptNumSoon=add(dateTimeNow.AddDays(2),"Scheduled");
			add(dateTimeNow.AddHours(-1),"Scheduled");
			add(dateTimeNow.AddDays(3),"Broken");
			add(dateTimeNow.AddDays(3),"Scheduled",OTHER);
			CollectionAssert.AreEqual(new[] { aptNumSoon,aptNumLater },Appointments.GetFutureSchedApts(PATIENT).Select(x => x.AptNum).ToList());
			_kit.TakeRequests();
			Assert.AreEqual(3,Appointments.GetFutureSchedApts(new List<long> { PATIENT,OTHER }).Count);
			Assert.AreEqual(1,_kit.TakeRequests().Count);
			Assert.AreEqual(0,Appointments.GetFutureSchedApts(new List<long>()).Count);
		}
	}
}
