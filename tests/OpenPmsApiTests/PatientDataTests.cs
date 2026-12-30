// PLAIN-READS (docs/port-notes/PLAIN-READS.md, "PatientData"): PatientData filling itself through the OpenPMS API: each table when it is first asked for, the questions counted, what is asked about procedures in one
// question, and the history of the benefits from the coverage that is there. No database exists in this suite: a reader that asks it fails. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class PatientDataTests {
		private const long PATIENT=21;
		private const long OTHER=22;
		private PlainRowsKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new PlainRowsKit(ApiArea.Clinical,ApiArea.Procedures,ApiArea.Claims,ApiArea.Appointments,ApiArea.Patients,ApiArea.InsuranceSetup);
			PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Local,true);
			B.Defs.FillCacheFromTable(B.Crud.DefCrud.ListToTable(new List<B.Def>(),"Def"));
			B.ProcedureCodes.FillCacheFromTable(B.Crud.ProcedureCodeCrud.ListToTable(new List<B.ProcedureCode> { new B.ProcedureCode { CodeNum=31,ProcCode="Z0001" } },"ProcedureCode"));
		}

		[TestCleanup]
		public void TestCleanup() {
			B.ProcedureCodes.ClearCache();
			B.Defs.ClearCache();
			PracticeClock.FuncGetPracticeTimeOverride=null;
			_kit.Dispose();
		}

		private static string ToDay(DateTime date) => date.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture);

		///<summary>The Chart's answer with these procedures.</summary>
		private void MakeChart(params ChartModuleRow[] arrayRows) {
			ChartPractice chartPractice=new ChartPractice(_kit.Server);
			JsonObject jsonObject=ChartPractice.MakeEmpty(PATIENT);
			jsonObject["ProgressNotes"]=ScreenPractice.ToArray(arrayRows.Select(ScreenPractice.ToNode));
			chartPractice.DictAnswers[(PATIENT,false,false)]=jsonObject;
		}

		private static ChartModuleRow MakeProcedure(long procNum,string procStatus,Action<ChartModuleProcedure>? action=null) {
			ChartModuleProcedure chartModuleProcedure=new ChartModuleProcedure { CodeNum=31,ProcStatus=procStatus };
			action?.Invoke(chartModuleProcedure);
			return new ChartModuleRow { ObjectType="Procedure",ObjectNum=procNum,Date=new DateOnly(2026,11,2),Procedure=chartModuleProcedure };
		}

		///<summary>A check that needs a payment, then a claim, then an ortho case asks once, and once more after a Clear. It is no second opening of the record.</summary>
		[TestMethod]
		public void WhatStandsOnProcedures_IsOneQuestion() {
			MakeChart(MakeProcedure(501,"C",x => { x.HasAdjustments=true; x.HasPaySplits=true; x.IsOnOrthoCase=true; }),
				MakeProcedure(502,"TP",x => { x.PreauthClaimNums=new List<long> { 71 }; x.MultiVisit=new ProcedureMultiVisit { GroupProcMultiVisitNum=9,IsInProcess=true }; }),
				MakeProcedure(503,"C",x => x.IsOnClaim=true),MakeProcedure(504,"EC",x => x.GroupProcNums=new List<long> { 501,503 }));
			B.PatientData patientData=new B.PatientData { PatNum=PATIENT };
			patientData.FillIfNeeded(B.EnumPdTable.PaySplit);
			Assert.AreEqual("reread",_kit.Server.GetRequests().Single().DictHeaders.GetValueOrDefault("Openpms-Background"));
			patientData.FillIfNeeded(B.EnumPdTable.Adjustment);
			patientData.FillIfNeeded(B.EnumPdTable.ClaimProc,B.EnumPdTable.OrthoCase);
			patientData.FillIfNeeded(B.EnumPdTable.ProcMultiVisit,B.EnumPdTable.ProcGroupItem);
			CollectionAssert.AreEqual(new[] { "GET /chartmodules/21?Parts=ProgressNotes" },_kit.TakeRequests());
			CollectionAssert.AreEqual(new[] { 501L },patientData.ListPaySplits.Select(x => x.ProcNum).ToList());
			CollectionAssert.AreEqual(new[] { 501L },patientData.ListAdjustments.Select(x => x.ProcNum).ToList());
			CollectionAssert.AreEqual(new[] { 501L },patientData.ListOrthoProcLinks.Select(x => x.ProcNum).ToList());
			CollectionAssert.AreEquivalent(new[] { "502 71 Preauth","503 NotReceived" },
				patientData.ListClaimProcs.Select(x => x.ProcNum+(x.Status==B.ClaimProcStatus.Preauth ? " "+x.ClaimNum : "")+" "+x.Status).ToList());
			CollectionAssert.AreEqual(new[] { "502 9" },patientData.ListProcMultiVisits.Select(x => x.ProcNum+" "+x.GroupProcMultiVisitNum).ToList());
			CollectionAssert.AreEqual(new[] { "504 501","504 503" },patientData.ListProcGroupItems.Select(x => x.GroupNum+" "+x.ProcNum).ToList());
			patientData.ClearAndFill(B.EnumPdTable.ProcMultiVisit);
			Assert.AreEqual(1,_kit.TakeRequests().Count);
			patientData.FillIfNeeded(B.EnumPdTable.ProcMultiVisit);
			Assert.AreEqual(0,_kit.TakeRequests().Count);
		}

		///<summary>One list each, and only when it is asked for. Nobody has none.</summary>
		[TestMethod]
		public void EachTable_IsItsOwnList() {
			_kit.Add<B.ToothInitial>(new JsonObject { ["PatNum"]=PATIENT,["ToothNum"]="3" });
			_kit.Add<B.ToothInitial>(new JsonObject { ["PatNum"]=OTHER,["ToothNum"]="4" });
			B.PatientData patientData=new B.PatientData { PatNum=PATIENT };
			patientData.FillIfNeeded(B.EnumPdTable.ToothInitial);
			Assert.AreEqual("3",patientData.ListToothInitials.Single().ToothNum);
			CollectionAssert.AreEqual(new[] { "GET /toothinitials?PatNum=21" },_kit.TakeRequests());
			patientData.FillIfNeeded(B.EnumPdTable.ToothInitial);
			Assert.AreEqual(0,_kit.TakeRequests().Count);
			foreach((B.EnumPdTable enumPdTable,int countQuestions) in new[] { (B.EnumPdTable.Allergy,1),(B.EnumPdTable.Disease,1),(B.EnumPdTable.MedicationPat,1),(B.EnumPdTable.OrthoChart,2),(B.EnumPdTable.OrthoHardware,1),
				(B.EnumPdTable.PatField,1),(B.EnumPdTable.RefAttach,1),(B.EnumPdTable.PayorType,1),(B.EnumPdTable.PatRestriction,1),(B.EnumPdTable.EhrMeasureEvent,1),(B.EnumPdTable.Appointment,1),(B.EnumPdTable.Procedure,1) })
			{
				patientData.FillIfNeeded(enumPdTable);
				Assert.AreEqual(countQuestions,_kit.TakeRequests().Count,enumPdTable.ToString());
			}
			Assert.AreEqual(0,B.ToothInitials.GetPatientData(0).Count+B.Allergies.GetPatientData(0).Count+B.PatFields.GetPatientData(0).Count+B.OrthoCases.Refresh(0).Count+B.Procedures.GetProcsMultApts(new List<long> { 0 }).Count);
			Assert.AreEqual(0,_kit.TakeRequests().Count,"nothing is asked for nobody");
		}

		#region The history of the benefits
		private void AddClaimProc(long patNum,long procNum,DateTime date,string status="Received",long claimNum=71) {
			_kit.Add<B.ClaimProc>(new JsonObject { ["PatNum"]=patNum,["ProcNum"]=procNum==0 ? null : (JsonNode?)procNum,["InsSubNum"]=41,["PlanNum"]=51,["ClaimNum"]=claimNum,["ProcDate"]=ToDay(date),["Status"]=status,
				["InsPayAmt"]=12.5,["InsPayEst"]=20,["DedApplied"]=5 });
		}

		private static B.PatientData MakeCovered(params B.Benefit[] arrayBenefits) {
			return new B.PatientData { PatNum=PATIENT,ListPatients=new List<B.Patient> { new B.Patient { PatNum=PATIENT,Guarantor=PATIENT } },
				ListPatPlans=new List<B.PatPlan> { new B.PatPlan { PatPlanNum=61,PatNum=PATIENT,InsSubNum=41 } },ListInsSubs=new List<B.InsSub> { new B.InsSub { InsSubNum=41,PlanNum=51 } },
				ListInsPlans=new List<B.InsPlan> { new B.InsPlan { PlanNum=51 } },ListBenefits=arrayBenefits.ToList() };
		}

		///<summary>It is worked out from the coverage that is there already, which is not read again. Before, it was worked out from an empty object and stopped with an error.</summary>
		[TestMethod]
		public void TheHistory_IsOfTheCoverageThatIsThere() {
			long procNum=_kit.Add<B.Procedure>(new JsonObject { ["PatNum"]=PATIENT,["CodeNum"]=31,["ProcDate"]=ToDay(DateTime.Today),["ProcStatus"]="C",["Surf"]="MO",["ToothNum"]="3" });
			AddClaimProc(PATIENT,procNum,DateTime.Today);
			AddClaimProc(PATIENT,procNum,DateTime.Today,"NotReceived");
			AddClaimProc(PATIENT,procNum,DateTime.Today,"Estimate");
			AddClaimProc(PATIENT,0,DateTime.Today,"Supplemental");
			AddClaimProc(PATIENT,procNum,DateTime.Today.AddYears(-1));
			AddClaimProc(OTHER,procNum,DateTime.Today);
			B.PatientData patientData=MakeCovered();
			_kit.TakeRequests();
			patientData.FillIfNeeded(B.EnumPdTable.ClaimProcHist);
			CollectionAssert.AreEqual(new[] { "Received Z0001 12.5 5 MO 3","NotReceived Z0001 20 5 MO 3","Supplemental  12.5 5  " },
				patientData.ListClaimProcHists.Select(x => string.Join(" ",x.Status,x.StrProcCode,x.Amount.ToString(System.Globalization.CultureInfo.InvariantCulture),x.Deduct,x.Surf,x.ToothNum)).ToList());
			Assert.IsTrue(patientData.ListClaimProcHists.All(x => x.PlanNum==51 && x.InsSubNum==41 && x.PatNum==PATIENT));
			List<string> listRequests=_kit.TakeRequests();
			Assert.AreEqual(2,listRequests.Count,string.Join("\n",listRequests));
			Assert.IsTrue(listRequests[0].StartsWith("GET /claimprocs?",StringComparison.Ordinal) && listRequests[1].StartsWith("GET /procedurelogs?",StringComparison.Ordinal),string.Join("\n",listRequests));
		}

		///<summary>With a benefit of the whole family the others of the family count, too; a claim that is being edited does not.</summary>
		[TestMethod]
		public void TheHistory_OfAFamily_AndWithoutOneClaim() {
			AddClaimProc(PATIENT,0,DateTime.Today,claimNum:71);
			AddClaimProc(OTHER,0,DateTime.Today,claimNum:72);
			B.PatientData patientData=MakeCovered(new B.Benefit { PlanNum=51,CoverageLevel=B.BenefitCoverageLevel.Family });
			long[] GetPatNums(long excludeClaimNum) => B.ClaimProcs.GetHistList(PATIENT,patientData.ListBenefits,patientData.ListPatPlans,patientData.ListInsPlans,excludeClaimNum,DateTime.Today,patientData.ListInsSubs)
				.Select(x => x.PatNum).ToArray();
			CollectionAssert.AreEqual(new[] { PATIENT,OTHER },GetPatNums(-1));
			CollectionAssert.AreEqual(new[] { OTHER },GetPatNums(71));
		}
		#endregion The history of the benefits

		///<summary>An appointment loses its last procedure, one keeps another. Asked for the planned ones, a planned one counts besides, and whoever deletes takes the planned ones alone (DeletePlannedApptsLeftEmpty).</summary>
		[TestMethod]
		public void AppointmentsThatWouldBeEmpty() {
			long AddAppointment(string aptStatus) => _kit.Add<B.Appointment>(new JsonObject { ["PatNum"]=PATIENT,["AptStatus"]=aptStatus,["AptDateTime"]="2026-12-01T09:00:00-08:00" });
			long aptNumFull=AddAppointment("Scheduled"),aptNumOne=AddAppointment("Scheduled"),aptNumPlanned=AddAppointment("Planned");
			long AddProcedure(long aptNum,long aptNumOfPlan) => _kit.Add<B.Procedure>(new JsonObject { ["PatNum"]=PATIENT,["CodeNum"]=31,["ProcDate"]="2026-12-01",["ProcStatus"]="TP",["AptNum"]=aptNum==0 ? null : (JsonNode?)aptNum,
				["PlannedAptNum"]=aptNumOfPlan==0 ? null : (JsonNode?)aptNumOfPlan });
			long procNumFirst=AddProcedure(aptNumFull,0),procNumOne=AddProcedure(aptNumOne,aptNumPlanned);
			AddProcedure(aptNumFull,0);
			List<B.Procedure> listProcedures=B.Procedures.GetManyProc(new List<long> { procNumFirst,procNumOne },includeNote:false);
			CollectionAssert.AreEquivalent(new[] { aptNumOne },B.Appointments.GetApptsGoingToBeEmpty(listProcedures).Select(x => x.AptNum).ToList());
			CollectionAssert.AreEquivalent(new[] { aptNumPlanned,aptNumOne },B.Appointments.GetApptsGoingToBeEmpty(listProcedures,isForPlanned:true).Select(x => x.AptNum).ToList());
		}
	}
}
