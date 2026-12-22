// The treatment plans' bugs of docs/specs/api-treatment-plans.md, section 9, outside the windows (BUGS-PROCS): the note, the Chart's priorities, the
// audit's discount amounts and the rules of Sign TP that a window cannot show without a signature pad. The database tests use the scratch database
// of TpDb. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BTPTests {
	[TestClass]
	public class PlanBugsDbTests {
		[TestInitialize]
		public void TestInitialize() {
			TpDb.Begin();
		}

		[TestCleanup]
		public void TestCleanup() {
			PrefT.RevertPrefChanges();
		}

		private static Patient NewPatient(string suffix) {
			return PatientT.CreatePatient(suffix:suffix,lName:"Sample",fName:"Jane");
		}

		///<summary>Plans 5: the module's note box, with a copy read before the patient signed.</summary>
		[TestMethod]
		public void UpdateNote_NeverChangesASignedPlan_AndWritesTheNoteAlone() {
			Patient patient=NewPatient("Note");
			TreatPlan treatPlan=TreatPlanT.CreateTreatPlan(patient.PatNum,"Option A",treatPlanStatus:TreatPlanStatus.Saved,note:"First.");
			TreatPlan treatPlanPractice=treatPlan.Copy();
			treatPlanPractice.SignaturePractice="synthetic";
			TreatPlans.Update(treatPlanPractice);
			Assert.IsTrue(TreatPlans.UpdateNote(treatPlan.TreatPlanNum,"Second."));
			TreatPlan treatPlanDb=TreatPlans.GetOne(treatPlan.TreatPlanNum);
			Assert.AreEqual("Second.",treatPlanDb.Note);
			Assert.AreEqual("synthetic",treatPlanDb.SignaturePractice);
			treatPlanDb.Signature="synthetic";
			TreatPlans.Update(treatPlanDb);
			Assert.IsFalse(TreatPlans.UpdateNote(treatPlan.TreatPlanNum,"Third."));
			treatPlanDb=TreatPlans.GetOne(treatPlan.TreatPlanNum);
			Assert.AreEqual("Second.",treatPlanDb.Note);
			Assert.AreEqual("synthetic",treatPlanDb.Signature);
		}

		[TestMethod]
		public void GetSaveProblem_DeletedOrSignedMeanwhile() {
			Patient patient=NewPatient("Problem");
			TreatPlan treatPlan=TreatPlanT.CreateTreatPlan(patient.PatNum,"Option A",treatPlanStatus:TreatPlanStatus.Saved);
			Assert.AreEqual("",TreatPlans.GetSaveProblem(treatPlan));
			Assert.AreEqual("",TreatPlanSigning.GetChangedMessage(treatPlan,new List<ProcTP>()));
			TreatPlan treatPlanNew=treatPlan.Copy();
			treatPlanNew.Note="Another note.";
			TreatPlans.Update(treatPlanNew,treatPlan);
			Assert.AreEqual("",TreatPlans.GetSaveProblem(treatPlan),"A note is no reason to refuse an edit: only the changed columns are written.");
			Assert.AreNotEqual("",TreatPlanSigning.GetChangedMessage(treatPlan,new List<ProcTP>()),"It is one to refuse a signature, which covers it.");
			treatPlanNew.Signature="synthetic";
			TreatPlans.Update(treatPlanNew,treatPlan);
			StringAssert.Contains(TreatPlans.GetSaveProblem(treatPlan),"was signed");
			TreatPlans.Delete(treatPlan);
			StringAssert.Contains(TreatPlans.GetSaveProblem(treatPlan),"deleted");
		}

		///<summary>Plans 12: a procedure put on the plan after the Chart's list was read stays on it.</summary>
		[TestMethod]
		public void UpdatePriorities_KeepsWhatWasAttachedSince() {
			Patient patient=NewPatient("Priority");
			Procedure procedure=ProcedureT.CreateProcedure(patient,"Z7201",ProcStat.TPi,"",50);
			Procedure procedureSince=ProcedureT.CreateProcedure(patient,"Z7201",ProcStat.TPi,"",50);
			TreatPlan treatPlan=TreatPlanT.CreateTreatPlan(patient.PatNum,"Option A",new List<Procedure> { procedure },TreatPlanStatus.Inactive);
			TreatPlan treatPlanOther=TreatPlanT.CreateTreatPlan(patient.PatNum,"Option B",new List<Procedure> { procedure },TreatPlanStatus.Inactive);
			List<TreatPlanAttach> listTreatPlanAttaches=TreatPlanAttaches.GetAllForTreatPlan(treatPlan.TreatPlanNum);
			TreatPlanAttaches.Insert(new TreatPlanAttach { TreatPlanNum=treatPlan.TreatPlanNum,ProcNum=procedureSince.ProcNum });
			listTreatPlanAttaches[0].Priority=77;
			TreatPlanAttaches.UpdatePriorities(listTreatPlanAttaches);
			List<TreatPlanAttach> listDb=TreatPlanAttaches.GetAllForTreatPlan(treatPlan.TreatPlanNum);
			Assert.AreEqual(2,listDb.Count);
			Assert.AreEqual(77,listDb.Single(x => x.ProcNum==procedure.ProcNum).Priority);
			Assert.AreEqual(0,listDb.Single(x => x.ProcNum==procedureSince.ProcNum).Priority);
			Assert.AreEqual(0,TreatPlanAttaches.GetAllForTreatPlan(treatPlanOther.TreatPlanNum).Single().Priority,"The other plan's own priority.");
		}

		///<summary>Plans 14: near the annual maximum the first procedure by priority takes what is left of it, not the first entered.</summary>
		[TestMethod]
		public void AuditPlans_DiscountAmountsFollowThePriorities() {
			Patient patient=NewPatient("Discount");
			ProcedureCode procedureCode=ProcedureCodeT.CreateProcCode("Z7202");
			long feeSchedNum=FeeSchedT.CreateFeeSched(FeeScheduleType.Normal,"Discount, synthetic",false);
			FeeT.CreateFee(feeSchedNum,procedureCode.CodeNum,60);
			Def def=DefT.CreateDefinition(DefCat.AdjTypes,"Discount, synthetic","-");
			DiscountPlan discountPlan=DiscountPlanT.CreateDiscountPlan("Synthetic plan",defNum:def.DefNum,feeSchedNum:feeSchedNum,annualMax:50);
			DiscountPlanSubT.CreateDiscountPlanSub(patient.PatNum,discountPlan.DiscountPlanNum);
			Procedure procedureLater=ProcedureT.CreateProcedure(patient,"Z7202",ProcStat.TP,"",100,priority:1);
			Procedure procedureFirst=ProcedureT.CreateProcedure(patient,"Z7202",ProcStat.TP,"",100,priority:0);
			TreatPlans.AuditPlans(patient.PatNum,TreatPlanType.Discount);
			Assert.AreEqual(40,Procedures.GetOneProc(procedureFirst.ProcNum,false).DiscountPlanAmt);
			Assert.AreEqual(10,Procedures.GetOneProc(procedureLater.ProcNum,false).DiscountPlanAmt);
		}

		///<summary>Plans 15.</summary>
		[TestMethod]
		public void MissingDiscountPlan_DoesNotStopTheModule() {
			Patient patient=NewPatient("Missing");
			ProcedureT.CreateProcedure(patient,"Z7201",ProcStat.TP,"",100);
			foreach(long discountPlanNum in new long[] { 0,987654321 }) {
				DataCore.NonQ("DELETE FROM discountplansub WHERE PatNum="+POut.Long(patient.PatNum));
				DiscountPlanSubT.CreateDiscountPlanSub(patient.PatNum,discountPlanNum);
				TPModuleData tpModuleData=TreatmentPlanModules.GetModuleData(patient.PatNum,false);
				TreatPlan treatPlan=tpModuleData.ListTreatPlans.Single();
				treatPlan.DateTP=DateTime.Today;
				Assert.AreEqual(1,TreatPlans.GetTreatPlanListProcTP(treatPlan).ListProcTPs.Count);
			}
		}

		///<summary>Plans 17.</summary>
		[TestMethod]
		public void Signal_ForAnyPatientOfTheBatch_AndNoneWithoutAPatient() {
			List<Signalod> listSignalods=new List<Signalod> {
				new Signalod { IType=InvalidType.TPModule,FKeyType=KeyType.PatNum,FKey=11 },
				new Signalod { IType=InvalidType.TPModule,FKeyType=KeyType.PatNum,FKey=12 },
				new Signalod { IType=InvalidType.AccModule,FKeyType=KeyType.PatNum,FKey=13 },
			};
			Assert.IsTrue(Signalods.IsPatientModuleRefreshNeeded(listSignalods,InvalidType.TPModule,12));
			Assert.IsFalse(Signalods.IsPatientModuleRefreshNeeded(listSignalods,InvalidType.TPModule,13));
			Assert.IsFalse(Signalods.IsPatientModuleRefreshNeeded(listSignalods,InvalidType.TPModule,0));
		}

		///<summary>Plans 2 and 3: a signature from a pad this computer cannot read is never erased, and a typed name that would make it invalid is refused.</summary>
		[TestMethod]
		public void PadSignatureThatCannotBeRead_IsKept_AndANameChangeRefused() {
			TreatPlan treatPlan=new TreatPlan { Signature="0A1B2C",SignatureText="Jane Sample",SigIsTopaz=true,DateTSigned=new DateTime(2026,3,2),SignaturePractice="",
				SignaturePracticeText="",Note="",ListProcTPs=new List<ProcTP>() };
			TreatPlanSignBox signBoxPatient=new TreatPlanSignBox { TypedName="Jane Sample" };
			TreatPlanSignBox signBoxPractice=new TreatPlanSignBox { IsBoxChanged=true,FuncGetSignature=x => "practice" };
			Assert.AreEqual("",TreatPlanSigning.GetProblem(treatPlan,signBoxPatient,signBoxPractice),"No name changed.");
			TreatPlan treatPlanSigned=TreatPlanSigning.GetSigned(treatPlan,new List<ProcTP>(),signBoxPatient,signBoxPractice,() => new DateTime(2026,4,1));
			Assert.AreEqual("0A1B2C",treatPlanSigned.Signature);
			Assert.AreEqual(new DateTime(2026,3,2),treatPlanSigned.DateTSigned);
			Assert.AreEqual("practice",treatPlanSigned.SignaturePractice);
			Assert.AreEqual(new DateTime(2026,4,1),treatPlanSigned.DateTPracticeSigned);
			signBoxPractice.IsNameChanged=true;
			signBoxPractice.TypedName="Dr. Example";
			Assert.AreNotEqual("",TreatPlanSigning.GetProblem(treatPlan,signBoxPatient,signBoxPractice));
			signBoxPatient.IsBoxChanged=true;//cleared or signed again
			Assert.AreEqual("",TreatPlanSigning.GetProblem(treatPlan,signBoxPatient,signBoxPractice));
		}
	}
}
