// PREDET-2 (docs/specs/predetermination-decision.md, sections 2 to 4) on a scratch database (see ScratchDb): the PreAuthorization button's rows
// made without a window (PreAuthClaims.Create), the program making and sending the predeterminations the provider ticked (PredetPreAuths.Run): a
// check that stops it leaves no claim and, since PREDET-4, raises no alert of the program's own but gives the OpenPMS API's report (the reason, the
// plan or none, the procedures, the claim), a claim made once and sent (or its reason reported), never a second claim for the same procedures, an
// alert of PREDET-2 removed once sent; the appointment table's procedures behind the PreAuth tag, a code only the practice's list names included
// (section 7, F4); and the program's two settings read with their defaults. PREDET-CATCHUP (docs/specs/catch-up-program.md, section 4): the
// catch-up at sign-in's lease row in forksetting (a compare-and-set: one computer at a time, an expired lease taken over, released), and two
// catch-ups of the same due patient making one preauthorization (the run's guard). Synthetic rows
// only, made-up "Z" codes. Skipped (inconclusive) when the local MariaDB does not answer.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;
using Claim=OpenPmsDentalBusiness.Claim;//the specification's Claim (OpenPMS-Dental-API 6631242) is OpenPmsDentalBusiness.Api.Claim
using ClaimProc=OpenPmsDentalBusiness.ClaimProc;//the specification's ClaimProc (OpenPMS-Dental-API 6631242) is OpenPmsDentalBusiness.Api.ClaimProc

namespace M2CARRIERTests {
	[TestClass]
	public class PredetDbTests {
		private static readonly string DB_NAME=ScratchDb.NewName();
		private static string _skipReason;
		private static readonly DateTime _date=new DateTime(2031,6,10);
		private static long _opNum;
		private static long _codeNumCrown;
		private static long _codeNumBridge;
		private static long _clearinghouseDefaultBefore;

		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			try {
				Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");
				ScratchDb.Create(DB_NAME);
			}
			catch(Exception ex) {
				_skipReason="Could not build the scratch database: "+ex.GetBaseException().Message;
				return;
			}
			_opNum=Operatories.Insert(new Operatory { OpName="PREDET Op",Abbrev="PRD",ItemOrder=91 });
			_codeNumCrown=AddProcCode("Z7212","Synthetic crown");
			_codeNumBridge=AddProcCode("Z7262","Synthetic bridge");
			Cache.Refresh(InvalidType.Operatories,InvalidType.ProcCodes);
			_clearinghouseDefaultBefore=PrefC.GetLong(PrefName.ClearinghouseDefaultDent);
		}

		///<summary>The claims' files: a connection that takes files sends nothing without one.</summary>
		private static readonly string _folderExport=Path.Combine(Path.GetTempPath(),"predet_"+Guid.NewGuid().ToString("N"));

		[TestCleanup]
		public void TestCleanupFolder() {
			if(Directory.Exists(_folderExport)) {
				Directory.Delete(_folderExport,true);
			}
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_skipReason!=null || Environment.GetEnvironmentVariable("M2CARRIER_TEST_KEEP_DB")=="1") {
				return;
			}
			try {
				ScratchDb.Drop(DB_NAME);
			}
			catch(Exception) {
				//Harmless to leave behind; the name is unique to this run.
			}
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
			ScratchDb.Connect(DB_NAME);
			Security.CurUser=new Userod { UserNum=1,UserName="predet" };
			Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");
			DataCore.NonQ("UPDATE carrier SET PreAuthCodes=''");
			Carriers.RefreshCache();
			Prefs.UpdateLong(PrefName.ClearinghouseDefaultDent,_clearinghouseDefaultBefore);
			Cache.Refresh(InvalidType.Prefs,InvalidType.ClearHouses);
		}

		#region Helpers
		private static long AddProcCode(string procCode,string descript) {
			return ProcedureCodes.Insert(new ProcedureCode { ProcCode=procCode,Descript=descript,AbbrDesc=procCode,ProcTime="/X/",
				DefaultNote="",DefaultClaimNote="",DefaultTPNote="",AlternateCode1="",MedicalCode="",SubstitutionCode="",LaymanTerm="",
				CanadaTimeUnits=1,BaseUnits=0,DrugNDC="",RevenueCodeDefault="",DiagnosticCodes="",PaintText="",TaxCode="" });
		}

		private static Patient AddInsuredPatient(string preAuthCodes,out InsPlan insPlan,out InsSub insSub) {
			Carrier carrier=new Carrier { CarrierName="Synthetic Predet Dental",Address="",Address2="",City="",State="",Zip="",Phone="",ElectID="",
				CDAnetVersion="",TIN="",PreAuthCodes=preAuthCodes,ApptTextBackColor=Color.Black };
			Carriers.Insert(carrier);
			Carriers.RefreshCache();
			Patient patient=new Patient { LName="Predet",FName="Synthetic",PatStatus=PatientStatus.Patient,Birthdate=new DateTime(1980,2,3) };
			Patients.Insert(patient,false);
			insPlan=new InsPlan { CarrierNum=carrier.CarrierNum,GroupName="Synthetic Group",GroupNum="SG-2",PlanNote="",PlanType="",ClaimFormNum=0 };
			InsPlans.Insert(insPlan);
			insSub=new InsSub { PlanNum=insPlan.PlanNum,Subscriber=patient.PatNum,SubscriberID="SYN0002",SubscNote="",BenefitNotes="" };
			InsSubs.Insert(insSub);
			PatPlans.Insert(new PatPlan { PatNum=patient.PatNum,InsSubNum=insSub.InsSubNum,Ordinal=1,Relationship=Relat.Self,PatID="" });
			return patient;
		}

		private static Procedure AddProc(long patNum,long codeNum,long aptNum=0) {
			Procedure procedure=new Procedure { PatNum=patNum,CodeNum=codeNum,ProcStatus=ProcStat.TP,ProcDate=_date,DateTP=_date,ProcFee=900,ToothNum="3",
				Surf="",ToothRange="",AptNum=aptNum,ProvNum=1,ClinicNum=0 };
			procedure.ProcNum=OpenPmsDentalBusiness.Crud.ProcedureCrud.Insert(procedure);
			return procedure;
		}

		private static long AddClearinghouse() {
			Clearinghouse clearinghouse=new Clearinghouse { Description="Synthetic Predet clearinghouse",Eformat=ElectronicClaimFormat.x837D_5010_dental,
				CommBridge=EclaimsCommBridge.None,ExportPath=Directory.CreateDirectory(_folderExport).FullName,Payors="",ISA02="",ISA04="",ISA05="ZZ",SenderTIN="991234567",ISA07="ZZ",ISA08="SYNRECEIVER",
				ISA15="T",GS03="SYNRECEIVER",SenderName="Synthetic Billing",SenderTelephone="5035550199",ISA16="",SeparatorData="",SeparatorSegment="",
				Password="",ResponsePath="",ClientProgram="",LoginID="",LocationID="",IsClaimExportAllowed=true,IsEraDownloadAllowed=EraBehaviors.None };
			Clearinghouses.Insert(clearinghouse);
			clearinghouse.HqClearinghouseNum=clearinghouse.ClearinghouseNum;
			Clearinghouses.Update(clearinghouse);
			Prefs.UpdateLong(PrefName.ClearinghouseDefaultDent,clearinghouse.ClearinghouseNum);
			Cache.Refresh(InvalidType.Prefs,InvalidType.ClearHouses);
			return clearinghouse.ClearinghouseNum;
		}

		private static List<WorkflowPredetermination> Waiting(Patient patient,params Procedure[] arrayProcedures) {
			return arrayProcedures.Select(x => new WorkflowPredetermination { PatNum=patient.PatNum,ProcNum=x.ProcNum,State=PredetLogic.STATE_WAITING,
				Decision=PredetLogic.DECISION_YES }).ToList();
		}

		private static List<Claim> GetPreAuths(long patNum) {
			return Claims.Refresh(patNum).FindAll(x => x.ClaimType=="PreAuth");
		}

		private static List<AlertItem> GetAlerts(long patNum) {
			return AlertItems.RefreshForType(AlertType.PredeterminationNotSent).FindAll(x => x.FKey==patNum);
		}
		#endregion Helpers

		[TestMethod]
		public void Create_MakesTheButtonsRows_WithoutAWindow() {
			AddClearinghouse();
			Patient patient=AddInsuredPatient("Z7212",out InsPlan insPlan,out InsSub insSub);
			Procedure procedureCrown=AddProc(patient.PatNum,_codeNumCrown);
			Procedure procedureBridge=AddProc(patient.PatNum,_codeNumBridge);
			PreAuthClaimResult preAuthClaimResult=PreAuthClaims.Create(patient,Patients.GetFamily(patient.PatNum),
				new List<long> { procedureCrown.ProcNum,procedureBridge.ProcNum },insPlan.PlanNum,insSub.InsSubNum,x => true);
			Assert.AreEqual("",preAuthClaimResult.Reason);
			Assert.IsNotNull(preAuthClaimResult.Claim);
			Claim claim=Claims.GetClaim(preAuthClaimResult.Claim.ClaimNum);
			Assert.AreEqual("PreAuth",claim.ClaimType);
			Assert.AreEqual("W",claim.ClaimStatus);
			Assert.AreEqual(insPlan.PlanNum,claim.PlanNum);
			List<ClaimProc> listClaimProcs=ClaimProcs.RefreshForClaim(claim.ClaimNum);
			CollectionAssert.AreEquivalent(new[] { procedureCrown.ProcNum,procedureBridge.ProcNum },listClaimProcs.Select(x => x.ProcNum).ToList());
			Assert.IsTrue(listClaimProcs.All(x => x.Status==ClaimProcStatus.Preauth));
			Assert.AreEqual(0,CarrierPreAuths.GetNeedsForProcNums(new List<long> { procedureCrown.ProcNum }).Count,"The [PreAuth] flag clears as with the button.");
		}

		///<summary>No 837 goes without a claim identifier, and Edit Claim, whose Save fills it in, is not opened: a new preauthorization has it, and one that waits without it gets it before it is
		///sent. One that somebody typed stays.</summary>
		[TestMethod]
		public void Run_ThePreauthorizationHasItsClaimIdentifier_WithoutEditClaim() {
			string prefixBefore=PrefC.GetString(PrefName.ClaimIdPrefix);
			try {
				Prefs.UpdateString(PrefName.ClaimIdPrefix,"[PatNum]/");
				Cache.Refresh(InvalidType.Prefs);
				AddClearinghouse();
				Patient patient=AddInsuredPatient("Z7212",out _,out _);
				Procedure procedure=AddProc(patient.PatNum,_codeNumCrown);
				long claimNum=PredetPreAuths.Run(patient.PatNum,Waiting(patient,procedure),new List<long>()).ListClaimNumsCreated.Single();
				string expected=patient.PatNum+"/"+claimNum;
				Assert.AreEqual(expected,Claims.GetClaim(claimNum).ClaimIdentifier,"A new one.");
				//One that an earlier version made, still waiting.
				DataCore.NonQ("UPDATE claim SET ClaimIdentifier='',ClaimStatus='W' WHERE ClaimNum="+POut.Long(claimNum));
				PredetCheck predetCheck=PredetPreAuths.Send(claimNum);
				Assert.AreEqual(expected,Claims.GetClaim(claimNum).ClaimIdentifier,"One that waits without it.");
				Assert.IsFalse(predetCheck.Text.Contains("Claim identifier"),predetCheck.Text);
				DataCore.NonQ("UPDATE claim SET ClaimIdentifier='TYPED',ClaimStatus='W' WHERE ClaimNum="+POut.Long(claimNum));
				PredetPreAuths.Send(claimNum);
				Assert.AreEqual("TYPED",Claims.GetClaim(claimNum).ClaimIdentifier);
			}
			finally {
				Prefs.UpdateString(PrefName.ClaimIdPrefix,prefixBefore);
				Cache.Refresh(InvalidType.Prefs);
			}
		}

		///<summary>PREDET-4: a stopped run makes nothing and raises no alert of the program's own; it gives the API's report (the patient, the plan,
		///the procedure, the reason), again on every attempt.</summary>
		[TestMethod]
		public void Run_ACheckThatStopsTheButton_LeavesNoClaim_NoProgramAlert_AndAReportForTheApi() {
			Prefs.UpdateLong(PrefName.ClearinghouseDefaultDent,0);
			Cache.Refresh(InvalidType.Prefs);
			Patient patient=AddInsuredPatient("Z7212",out InsPlan insPlan,out _);
			Procedure procedure=AddProc(patient.PatNum,_codeNumCrown);
			PredetRunResult predetRunResult=PredetPreAuths.Run(patient.PatNum,Waiting(patient,procedure),new List<long>());
			Assert.AreEqual(0,predetRunResult.ListClaimNumsCreated.Count);
			PredetNotSent predetNotSent=predetRunResult.ListNotSent.Single();
			Assert.AreEqual(PredetReasons.NO_CLEARINGHOUSE,predetNotSent.Reason);
			Assert.AreEqual(patient.PatNum,predetNotSent.PatNum);
			Assert.AreEqual(insPlan.PlanNum,predetNotSent.PlanNum);
			CollectionAssert.AreEqual(new[] { procedure.ProcNum },predetNotSent.ProcNums);
			Assert.AreEqual(0,predetNotSent.ClaimNum);
			Assert.AreEqual(0,GetPreAuths(patient.PatNum).Count);
			Assert.AreEqual(0,GetAlerts(patient.PatNum).Count,"No alert of the program's own: the API raises it from the report.");
			//Tried again (the module opened again): reported again, still no program alert.
			PredetRunResult predetRunResultAgain=PredetPreAuths.Run(patient.PatNum,Waiting(patient,procedure),new List<long>());
			Assert.AreEqual(PredetReasons.NO_CLEARINGHOUSE,predetRunResultAgain.ListNotSent.Single().Reason);
			Assert.AreEqual(0,GetAlerts(patient.PatNum).Count);
		}

		///<summary>A preauthorization reported as one that may have been sent is left alone, and not reported again; another procedure gets its own.</summary>
		[TestMethod]
		public void Run_WhatMayHaveBeenSent_IsLeftAlone_AndNotReportedAgain() {
			Patient patient=AddInsuredPatient("Z7212",out InsPlan insPlan,out InsSub insSub);
			AddClearinghouse();
			Procedure procedureCrown=AddProc(patient.PatNum,_codeNumCrown);
			long claimNum=PreAuthClaims.Create(patient,Patients.GetFamily(patient.PatNum),new List<long> { procedureCrown.ProcNum },insPlan.PlanNum,insSub.InsSubNum,x => true)
				.Claim!.ClaimNum;
			List<long> listMayHaveGone=new List<long> { procedureCrown.ProcNum };
			PredetRunResult predetRunResult=PredetPreAuths.Run(patient.PatNum,Waiting(patient,procedureCrown),new List<long>(),listMayHaveGone);
			Assert.IsFalse(predetRunResult.IsChanged);
			Assert.AreEqual(0,predetRunResult.ListNotSent.Count);
			CollectionAssert.AreEqual(listMayHaveGone,predetRunResult.ListProcNumsMayHaveGone,"The column says Sent?.");
			Procedure procedureBridge=AddProc(patient.PatNum,_codeNumBridge);
			predetRunResult=PredetPreAuths.Run(patient.PatNum,Waiting(patient,procedureCrown,procedureBridge),new List<long>(),listMayHaveGone);
			Assert.AreEqual(1,predetRunResult.ListClaimNumsCreated.Count);
			Assert.AreNotEqual(claimNum,predetRunResult.ListClaimNumsCreated[0]);
			CollectionAssert.AreEqual(new[] { procedureBridge.ProcNum },ClaimProcs.RefreshForClaim(predetRunResult.ListClaimNumsCreated[0]).Select(x => x.ProcNum).ToList());
			Assert.IsFalse(predetRunResult.ListClaimNumsSent.Contains(claimNum));
			Assert.IsFalse(predetRunResult.ListNotSent.Any(x => x.ProcNums.Contains(procedureCrown.ProcNum)));
			Assert.AreEqual("W",Claims.GetClaim(claimNum).ClaimStatus);
			//A procedure ticked later that is in the same preauthorization waits with it.
			predetRunResult=PredetPreAuths.Run(patient.PatNum,Waiting(patient,procedureCrown,procedureBridge),new List<long>(),new List<long> { procedureBridge.ProcNum });
			Assert.IsTrue(predetRunResult.ListProcNumsMayHaveGone.Contains(procedureBridge.ProcNum));
		}

		///<summary>PREDET-4: a patient without a plan is reported as NoInsurance, with no plan; an alert PREDET-2 raised before is removed once the
		///predeterminations go out.</summary>
		[TestMethod]
		public void Run_NoInsurance_IsReportedWithoutAPlan_AndAPredet2AlertGoesOnceSent() {
			Patient patientNoPlan=new Patient { LName="Predet",FName="Uninsured",PatStatus=PatientStatus.Patient,Birthdate=new DateTime(1981,4,5) };
			Patients.Insert(patientNoPlan,false);
			Procedure procedureNoPlan=AddProc(patientNoPlan.PatNum,_codeNumCrown);
			PredetNotSent predetNotSent=PredetPreAuths.Run(patientNoPlan.PatNum,Waiting(patientNoPlan,procedureNoPlan),new List<long>()).ListNotSent.Single();
			Assert.AreEqual(PredetReasons.NO_INSURANCE,predetNotSent.Reason);
			Assert.AreEqual(0,predetNotSent.PlanNum);
			Assert.IsNull(predetNotSent.ToBody().PlanNum);
			//An alert of PREDET-2 left from before the upgrade: removed by a run with nothing left to report.
			AddClearinghouse();
			Patient patient=AddInsuredPatient("Z7212",out _,out _);
			Procedure procedure=AddProc(patient.PatNum,_codeNumCrown);
			AlertItems.Insert(new AlertItem { Type=AlertType.PredeterminationNotSent,Description="Predetermination not sent: synthetic",ItemValue="",
				FKey=patient.PatNum,ClinicNum=-1,Severity=SeverityType.Medium,Actions=ActionType.MarkAsRead|ActionType.Delete,FormToOpen=FormType.None });
			Assert.AreEqual(1,GetAlerts(patient.PatNum).Count);
			PredetRunResult predetRunResult=PredetPreAuths.Run(patient.PatNum,Waiting(patient,procedure),new List<long>());
			if(predetRunResult.ListNotSent.Count==0) {
				Assert.AreEqual(0,GetAlerts(patient.PatNum).Count);
			}
			else {
				//The synthetic practice cannot send it (no export folder): the report waits for the API; the old alert stays until then.
				Assert.AreNotEqual(PredetReasons.NO_INSURANCE,predetRunResult.ListNotSent[0].Reason);
				Assert.AreEqual(predetRunResult.ListClaimNumsCreated.Single(),predetRunResult.ListNotSent[0].ClaimNum);
				CollectionAssert.AreEqual(new[] { procedure.ProcNum },predetRunResult.ListNotSent[0].ProcNums);
				Assert.AreEqual(1,GetAlerts(patient.PatNum).Count);
				PredetPreAuths.ClearAlerts(patient.PatNum);
				Assert.AreEqual(0,GetAlerts(patient.PatNum).Count);
			}
		}

		[TestMethod]
		public void Run_MakesOneClaim_TriesToSendIt_AndNeverMakesASecond() {
			AddClearinghouse();
			Patient patient=AddInsuredPatient("Z7212",out _,out _);
			Procedure procedureCrown=AddProc(patient.PatNum,_codeNumCrown);
			Procedure procedureBridge=AddProc(patient.PatNum,_codeNumBridge);
			List<WorkflowPredetermination> listStates=Waiting(patient,procedureCrown,procedureBridge);
			PredetRunResult predetRunResult=PredetPreAuths.Run(patient.PatNum,listStates,new List<long>());
			Assert.AreEqual(1,predetRunResult.ListClaimNumsCreated.Count,string.Join(" | ",predetRunResult.ListNotSent.Select(x => x.GetLogText())));
			List<Claim> listClaims=GetPreAuths(patient.PatNum);
			Assert.AreEqual(1,listClaims.Count);
			Assert.AreEqual(2,ClaimProcs.RefreshForClaim(listClaims[0].ClaimNum).Count,"One preauthorization per patient and plan.");
			//The synthetic practice lacks what an 837 needs (or the export folder): the claim waits in Send Claims and the reason is for the API's report.
			if(predetRunResult.ListClaimNumsSent.Count==0) {
				Assert.AreEqual("W",Claims.GetClaim(listClaims[0].ClaimNum).ClaimStatus);
				PredetNotSent predetNotSent=predetRunResult.ListNotSent.Single();
				Assert.AreEqual(listClaims[0].ClaimNum,predetNotSent.ClaimNum);
				CollectionAssert.AreEqual(new[] { procedureCrown.ProcNum,procedureBridge.ProcNum }.OrderBy(x => x).ToList(),predetNotSent.ProcNums);
				Assert.IsTrue(PredetReasons.IsReportable(predetNotSent.Reason));
				Assert.IsTrue(predetNotSent.ClearinghouseNum>0,"The clearinghouse it was sent through.");
				Assert.AreEqual(0,GetAlerts(patient.PatNum).Count,"No alert of the program's own.");
			}
			//Run again (the API still says Waiting until it is sent): the unsent claim is sent again, no second one is made.
			PredetRunResult predetRunResultAgain=PredetPreAuths.Run(patient.PatNum,listStates,new List<long>());
			Assert.AreEqual(0,predetRunResultAgain.ListClaimNumsCreated.Count);
			Assert.AreEqual(1,GetPreAuths(patient.PatNum).Count);
		}

		///<summary>Staff may hold a preauthorization back in Edit Claim. The next run neither makes a second one nor sends the one held, which keeps its status.</summary>
		[TestMethod]
		public void Run_OneThatAPersonHoldsBack_IsNotMadeAgain() {
			AddClearinghouse();
			foreach(string claimStatus in new[] { "U","H","I" }) {
				Patient patient=AddInsuredPatient("Z7212",out _,out _);
				Procedure procedure=AddProc(patient.PatNum,_codeNumCrown);
				long claimNum=PredetPreAuths.Run(patient.PatNum,Waiting(patient,procedure),new List<long>()).ListClaimNumsCreated.Single();
				DataCore.NonQ("UPDATE claim SET ClaimStatus='"+claimStatus+"' WHERE ClaimNum="+POut.Long(claimNum));
				PredetRunResult predetRunResult=PredetPreAuths.Run(patient.PatNum,Waiting(patient,procedure),new List<long>());
				Assert.IsFalse(predetRunResult.IsChanged,claimStatus);
				Assert.AreEqual(0,predetRunResult.ListNotSent.Count,claimStatus);
				Assert.AreEqual(claimStatus,GetPreAuths(patient.PatNum).Single().ClaimStatus);
			}
		}

		[TestMethod]
		public void Run_SentElsewhere_IsSkipped_RenewedLapsedOne_GetsANewClaim() {
			AddClearinghouse();
			Patient patient=AddInsuredPatient("Z7212",out InsPlan insPlan,out InsSub insSub);
			Procedure procedure=AddProc(patient.PatNum,_codeNumCrown);
			PreAuthClaimResult preAuthClaimResult=PreAuthClaims.Create(patient,Patients.GetFamily(patient.PatNum),new List<long> { procedure.ProcNum },
				insPlan.PlanNum,insSub.InsSubNum,x => true);
			DataCore.NonQ("UPDATE claim SET ClaimStatus='R' WHERE ClaimNum="+POut.Long(preAuthClaimResult.Claim.ClaimNum));
			//Received long ago and lapsed: the provider ticks it again, the program makes a new one.
			PredetRunResult predetRunResult=PredetPreAuths.Run(patient.PatNum,new List<WorkflowPredetermination>(),new List<long> { procedure.ProcNum });
			Assert.AreEqual(1,predetRunResult.ListClaimNumsCreated.Count,string.Join(" | ",predetRunResult.ListNotSent.Select(x => x.GetLogText())));
			Assert.AreEqual(2,GetPreAuths(patient.PatNum).Count);
		}

		///<summary>Design section 8 (F7): the patient signed option B; the crown only option A held is never put in a preauthorization or reported,
		///even when the API (one before specification 0c97d67) still says Waiting; the bridge, on the chosen option, is made as before.</summary>
		[TestMethod]
		public void Run_AProcedureOnlyDeclinedOptionsHold_IsNeverMadeOrReported() {
			Prefs.UpdateLong(PrefName.ClearinghouseDefaultDent,0);
			Cache.Refresh(InvalidType.Prefs);
			Patient patient=AddInsuredPatient("Z7212,Z7262",out _,out _);
			Procedure procedureCrown=AddProc(patient.PatNum,_codeNumCrown);
			Procedure procedureBridge=AddProc(patient.PatNum,_codeNumBridge);
			long treatPlanNumA=AddSavedOption(patient.PatNum,"Option A: crown",procedureCrown);
			long treatPlanNumB=AddSavedOption(patient.PatNum,"Option B: bridge",procedureBridge);
			DataCore.NonQ("INSERT INTO treatplandecline (TreatPlanNum,TreatPlanNumChosen,DateTDeclined) VALUES ("+POut.Long(treatPlanNumA)+","
				+POut.Long(treatPlanNumB)+",'2031-06-09 10:00:00')");
			//Only the crown wanted: nothing to make, nothing to report (the API would answer 409 declined_option).
			PredetRunResult predetRunResult=PredetPreAuths.Run(patient.PatNum,Waiting(patient,procedureCrown),new List<long> { procedureCrown.ProcNum });
			Assert.AreEqual(0,predetRunResult.ListClaimNumsCreated.Count);
			Assert.AreEqual(0,predetRunResult.ListNotSent.Count);
			Assert.AreEqual(0,GetPreAuths(patient.PatNum).Count);
			//Both wanted, no clearinghouse: the report names the bridge only.
			predetRunResult=PredetPreAuths.Run(patient.PatNum,Waiting(patient,procedureCrown,procedureBridge),new List<long>());
			CollectionAssert.AreEqual(new[] { procedureBridge.ProcNum },predetRunResult.ListNotSent.Single().ProcNums);
			//With a clearinghouse: one preauthorization, the bridge alone.
			AddClearinghouse();
			predetRunResult=PredetPreAuths.Run(patient.PatNum,Waiting(patient,procedureCrown,procedureBridge),new List<long>());
			Assert.AreEqual(1,predetRunResult.ListClaimNumsCreated.Count,string.Join(" | ",predetRunResult.ListNotSent.Select(x => x.GetLogText())));
			CollectionAssert.AreEqual(new[] { procedureBridge.ProcNum },ClaimProcs.RefreshForClaim(predetRunResult.ListClaimNumsCreated[0]).Select(x => x.ProcNum)
				.Distinct().ToList());
			Assert.IsTrue(predetRunResult.ListNotSent.All(x => !x.ProcNums.Contains(procedureCrown.ProcNum)));
		}

		///<summary>A saved option holding the procedures (a proctp row each), as the Treatment Plan module saves one.</summary>
		private static long AddSavedOption(long patNum,string heading,params Procedure[] arrayProcedures) {
			long treatPlanNum=TreatPlans.Insert(new TreatPlan { PatNum=patNum,Heading=heading,TPStatus=TreatPlanStatus.Saved,DateTP=_date,Note="",
				Signature="",SignaturePractice="" });
			for(int i=0;i<arrayProcedures.Length;i++) {
				ProcTPs.Insert(new ProcTP { TreatPlanNum=treatPlanNum,PatNum=patNum,ProcNumOrig=arrayProcedures[i].ProcNum,ItemOrder=i,ProcCode="",Descript="",
					ToothNumTP=arrayProcedures[i].ToothNum,Surf="",Prognosis="",Dx="",FeeAmt=arrayProcedures[i].ProcFee,ProcAbbr="" });
			}
			return treatPlanNum;
		}

		[TestMethod]
		public void ApptTable_CarriesTheProceduresBehindTheTag() {
			Patient patient=AddInsuredPatient("Z7212",out _,out _);
			Appointment appointment=new Appointment { PatNum=patient.PatNum,AptStatus=ApptStatus.Scheduled,AptDateTime=_date.AddHours(9),Op=_opNum,
				Pattern="XXXX",PatternSecondary="",ProvNum=1,ProcDescript="",Note="",ProvBarText="",ProcsColored="",ColorOverride=Color.Empty };
			Appointments.Insert(appointment);
			Procedure procedure=AddProc(patient.PatNum,_codeNumCrown,appointment.AptNum);
			AddProc(patient.PatNum,_codeNumBridge,appointment.AptNum);
			DataRow dataRow=Appointments.GetPeriodApptsTable(DateTime.MinValue,DateTime.MinValue,appointment.AptNum,false).Rows.Cast<DataRow>()
				.Single(x => PIn.Long(x["AptNum"].ToString())==appointment.AptNum);
			Assert.AreEqual("PreAuth",dataRow[Appointments.PreAuthFlagColumn].ToString());
			Assert.AreEqual(procedure.ProcNum.ToString(CultureInfo.InvariantCulture)+":Z7212",dataRow[Appointments.PreAuthProcsColumn].ToString());
			//Declined by the provider: the tag goes.
			List<(long ProcNum,string ProcCode)> listProcs=PredetLogic.ParsePreAuthProcs(dataRow[Appointments.PreAuthProcsColumn].ToString());
			WorkflowPredetermination workflowPredetermination=new WorkflowPredetermination { PatNum=patient.PatNum,ProcNum=procedure.ProcNum,
				State=PredetLogic.STATE_DECLINED };
			Assert.AreEqual(("",""),PredetLogic.GetApptTag(listProcs,x => x==procedure.ProcNum ? workflowPredetermination : null,"PreAuth"));
		}

		[TestMethod]
		public void ApptTable_PracticesListCode_BehindTheTag_ButNoFlag() {
			//F4 (design section 7): the carrier lists the crown, the practice's list the bridge.
			Patient patient=AddInsuredPatient("Z7212",out _,out _);
			PredetSettings.Save("Z7262",PredetSettings.GetQuietMinutes());
			ForkSettings.ClearCache();
			try {
				Appointment appointmentBoth=AddAppointment(patient.PatNum,9);
				Procedure procedureCrown=AddProc(patient.PatNum,_codeNumCrown,appointmentBoth.AptNum);
				Procedure procedureBridge=AddProc(patient.PatNum,_codeNumBridge,appointmentBoth.AptNum);
				Appointment appointmentBridge=AddAppointment(patient.PatNum,11);
				Procedure procedureBridgeOnly=AddProc(patient.PatNum,_codeNumBridge,appointmentBridge.AptNum);
				DataRow dataRowBoth=GetApptRow(appointmentBoth.AptNum);
				//The flag and codes stay Open Dental's; the procedures column lists both, for the decisions.
				Assert.AreEqual("PreAuth",dataRowBoth[Appointments.PreAuthFlagColumn].ToString());
				Assert.AreEqual("Z7212",dataRowBoth[Appointments.PreAuthCodesColumn].ToString());
				CollectionAssert.AreEquivalent(new[] { (procedureCrown.ProcNum,"Z7212"),(procedureBridge.ProcNum,"Z7262") },
					PredetLogic.ParsePreAuthProcs(dataRowBoth[Appointments.PreAuthProcsColumn].ToString()));
				DataRow dataRowBridge=GetApptRow(appointmentBridge.AptNum);
				Assert.AreEqual("",dataRowBridge[Appointments.PreAuthFlagColumn].ToString(),"No flag without the decisions: Open Dental's.");
				List<(long ProcNum,string ProcCode)> listProcs=PredetLogic.ParsePreAuthProcs(dataRowBridge[Appointments.PreAuthProcsColumn].ToString());
				Assert.AreEqual(("PreAuth","Z7262"),PredetLogic.GetApptTag(listProcs,x => null,Appointments.GetPreAuthFlagText()),"Undecided, with the states");
				//The Chart reminder's read: Open Dental's without the practice's list, a marked candidate with it.
				List<long> listProcNums=new List<long> { procedureBridgeOnly.ProcNum };
				Assert.AreEqual(0,CarrierPreAuths.GetNeedsForProcNums(listProcNums).Count);
				List<PreAuthNeed> listCandidates=CarrierPreAuths.GetNeedsForProcNums(listProcNums,isPracticeListCounted:true);
				Assert.AreEqual(1,listCandidates.Count);
				Assert.IsTrue(listCandidates[0].IsPracticeListOnly);
				Assert.AreEqual(0,PredetLogic.GetNeeds(listCandidates,null,isOnItsWayKept:false).Count);
				Assert.AreEqual(1,PredetLogic.GetNeeds(listCandidates,new PredetRead { PatNum=patient.PatNum },isOnItsWayKept:false).Count);
			}
			finally {
				DataCore.NonQ("DELETE FROM forksetting WHERE SettingKey='"+PredetSettings.KEY_CANDIDATE_CODES+"'");
				ForkSettings.ClearCache();
			}
		}

		private static DataRow GetApptRow(long aptNum) {
			return Appointments.GetPeriodApptsTable(DateTime.MinValue,DateTime.MinValue,aptNum,false).Rows.Cast<DataRow>()
				.Single(x => PIn.Long(x["AptNum"].ToString())==aptNum);
		}

		private static Appointment AddAppointment(long patNum,int hour) {
			Appointment appointment=new Appointment { PatNum=patNum,AptStatus=ApptStatus.Scheduled,AptDateTime=_date.AddHours(hour),Op=_opNum,
				Pattern="XXXX",PatternSecondary="",ProvNum=1,ProcDescript="",Note="",ProvBarText="",ProcsColored="",ColorOverride=Color.Empty };
			Appointments.Insert(appointment);
			return appointment;
		}

		///<summary>PREDET-CATCHUP: the lease row's compare-and-set on the database: a row made once (a second insert loses), written only over the exact
		///value (letter case counts), and the lease of one computer at a time on it, taken over once expired and released.</summary>
		[TestMethod]
		public void CatchUpLease_OnTheDatabase_OneComputerAtATime() {
			DataCore.NonQ("DELETE FROM forksetting WHERE SettingKey='"+PredetCatchUpLease.KEY+"'");
			Assert.IsTrue(ForkSettings.UpdateValueIfUnchanged(PredetCatchUpLease.KEY,null,"a"),"No row: made.");
			Assert.IsFalse(ForkSettings.UpdateValueIfUnchanged(PredetCatchUpLease.KEY,null,"b"),"A row already made: the second insert loses.");
			Assert.IsFalse(ForkSettings.UpdateValueIfUnchanged(PredetCatchUpLease.KEY,"A","c"),"Letter case counts.");
			Assert.IsTrue(ForkSettings.UpdateValueIfUnchanged(PredetCatchUpLease.KEY,"a","d"));
			Assert.AreEqual("d",ForkSettings.GetValue(PredetCatchUpLease.KEY));
			DataCore.NonQ("DELETE FROM forksetting WHERE SettingKey='"+PredetCatchUpLease.KEY+"'");
			DateTime dateTimeNowUtc=MiscData.GetNowDateTime().ToUniversalTime();
			PredetCatchUpLease predetCatchUpLeaseA=new PredetCatchUpLease(() => ForkSettings.GetValue(PredetCatchUpLease.KEY),
				(valueOld,valueNew) => ForkSettings.UpdateValueIfUnchanged(PredetCatchUpLease.KEY,valueOld,valueNew),() => dateTimeNowUtc,"WS-A/100/a");
			PredetCatchUpLease predetCatchUpLeaseB=new PredetCatchUpLease(() => ForkSettings.GetValue(PredetCatchUpLease.KEY),
				(valueOld,valueNew) => ForkSettings.UpdateValueIfUnchanged(PredetCatchUpLease.KEY,valueOld,valueNew),() => dateTimeNowUtc,"WS-B/200/b");
			Assert.IsTrue(predetCatchUpLeaseA.TryTake());
			Assert.IsFalse(predetCatchUpLeaseB.TryTake(),"Held by the other computer.");
			dateTimeNowUtc=dateTimeNowUtc.Add(PredetCatchUpLease.Duration).AddSeconds(1);
			Assert.IsTrue(predetCatchUpLeaseB.TryTake(),"Expired: taken over.");
			predetCatchUpLeaseB.Release();
			Assert.AreEqual("",ForkSettings.GetValue(PredetCatchUpLease.KEY));
			//The program's lease, on the database server's clock.
			PredetCatchUpLease predetCatchUpLeaseDb=PredetCatchUpLease.CreateForDatabase(PredetCatchUpLease.GetOwner("WS-C",300));
			Assert.IsTrue(predetCatchUpLeaseDb.TryTake());
			Assert.IsFalse(PredetCatchUpLease.CreateForDatabase(PredetCatchUpLease.GetOwner("WS-C",300)).TryTake(),"Another process, same computer.");
			predetCatchUpLeaseDb.Release();
			Assert.AreEqual("",ForkSettings.GetValue(PredetCatchUpLease.KEY));
		}

		///<summary>PREDET-CATCHUP: the same patient due at two sign-ins (the synthetic practice cannot send, so the API still lists it): one
		///preauthorization, made by the first catch-up; the second makes none (the run's guard), and tries to send the one made.</summary>
		[TestMethod]
		public void CatchUp_TwoSignIns_MakeOnePreauthorization() {
			DataCore.NonQ("DELETE FROM forksetting WHERE SettingKey='"+PredetCatchUpLease.KEY+"'");
			AddClearinghouse();
			Patient patient=AddInsuredPatient("Z7212",out _,out _);
			Procedure procedureCrown=AddProc(patient.PatNum,_codeNumCrown);
			Procedure procedureBridge=AddProc(patient.PatNum,_codeNumBridge);
			List<WorkflowPredetermination> listStates=Waiting(patient,procedureCrown,procedureBridge);
			PredetDueRead predetDueRead=new PredetDueRead { Outcome=PredetDueOutcome.Read };
			predetDueRead.Items.AddRange(listStates.Select(x => new WorkflowPredeterminationDue { PatNum=x.PatNum,ProcNum=x.ProcNum }));
			List<PredetRunResult> listRunResults=new List<PredetRunResult>();
			for(int signIn=0;signIn<2;signIn++) {
				PredetCatchUpResult predetCatchUpResult=PredetCatchUp.Run(PredetCatchUpLease.CreateForDatabase(PredetCatchUpLease.GetOwner("WS-"+signIn,400)),
					() => predetDueRead,patNum => {
						PredetRunResult predetRunResult=PredetPreAuths.Run(patNum,listStates,new List<long>());
						listRunResults.Add(predetRunResult);
						return predetRunResult;
					},x => { });
				Assert.IsTrue(predetCatchUpResult.IsLeaseTaken,"The first catch-up released the lease.");
				CollectionAssert.AreEqual(new List<long> { patient.PatNum },predetCatchUpResult.ListPatNumsRun,"Once per patient, not per procedure.");
			}
			Assert.AreEqual(1,listRunResults[0].ListClaimNumsCreated.Count,string.Join(" | ",listRunResults[0].ListNotSent.Select(x => x.GetLogText())));
			Assert.AreEqual(0,listRunResults[1].ListClaimNumsCreated.Count,"The guard: a preauthorization only for procedures not already in one.");
			Assert.AreEqual(1,GetPreAuths(patient.PatNum).Count);
			Assert.AreEqual(2,ClaimProcs.RefreshForClaim(GetPreAuths(patient.PatNum)[0].ClaimNum).Count);
		}

		[TestMethod]
		public void Settings_DefaultsWithoutRows() {
			DataCore.NonQ("DELETE FROM forksetting WHERE SettingKey IN ('"+PredetSettings.KEY_CANDIDATE_CODES+"','"+PredetSettings.KEY_QUIET_MINUTES+"')");
			ForkSettings.ClearCache();
			Assert.AreEqual("",PredetSettings.GetCandidateCodes());
			Assert.AreEqual(15,PredetSettings.GetQuietMinutes());
		}
	}
}
