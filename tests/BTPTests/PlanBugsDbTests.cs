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
using OpenPmsDentalTests;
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
			TreatPlan treatPlanHeading=treatPlan.Copy();
			treatPlanHeading.Heading="Option B";
			TreatPlans.Update(treatPlanHeading);
			Assert.AreEqual("",TreatPlans.UpdateNote(treatPlan.TreatPlanNum,"Second."));
			TreatPlan treatPlanDb=TreatPlans.GetOne(treatPlan.TreatPlanNum);
			Assert.AreEqual("Second.",treatPlanDb.Note);
			Assert.AreEqual("Option B",treatPlanDb.Heading);
			foreach(bool isPractice in new[] { false,true }) {//RULES-B, B5: the practice's signature alone locks the plan too
				treatPlanDb.Signature=isPractice ? "" : "synthetic";
				treatPlanDb.SignaturePractice=isPractice ? "synthetic" : "";
				TreatPlans.Update(treatPlanDb);
				StringAssert.Contains(TreatPlans.UpdateNote(treatPlan.TreatPlanNum,"Third."),"was signed");
				treatPlanDb=TreatPlans.GetOne(treatPlan.TreatPlanNum);
				Assert.AreEqual("Second.",treatPlanDb.Note);
				Assert.AreEqual(isPractice ? "" : "synthetic",treatPlanDb.Signature);
			}
		}

		private static string GetPlanLogs(Patient patient) {
			return DataCore.GetScalar("SELECT IFNULL(GROUP_CONCAT(LogText ORDER BY SecurityLogNum SEPARATOR ';'),'') FROM securitylog WHERE PermType="
				+(int)EnumPermType.TreatPlanEdit+" AND PatNum="+patient.PatNum);
		}

		///<summary>RULES-B, B6 (docs/specs/inventory-answers.md): the note of a saved plan needs TreatPlanEdit, with its date limit, and is logged.</summary>
		[TestMethod]
		public void UpdateNote_OfASavedPlan_NeedsTreatPlanEdit_AndIsLogged() {
			Patient patient=NewPatient("NotePerm");
			TreatPlan treatPlan=TreatPlanT.CreateTreatPlan(patient.PatNum,"Option A",treatPlanStatus:TreatPlanStatus.Saved,note:"First.");
			TreatPlan treatPlanActive=TreatPlanT.CreateTreatPlan(patient.PatNum,"Active Treatment Plan",treatPlanStatus:TreatPlanStatus.Active,note:"First.");
			void SetDate(DateTime date) {
				TreatPlan treatPlanNew=TreatPlans.GetOne(treatPlan.TreatPlanNum);
				treatPlanNew.DateTP=date;
				TreatPlans.Update(treatPlanNew);
				treatPlan=TreatPlans.GetOne(treatPlan.TreatPlanNum);
			}
			SetDate(DateTime.Today);
			using(TestUser testUser=new TestUser(EnumPermType.TPModule)) {
				Assert.IsTrue(TreatPlanSigning.IsNoteLocked(treatPlan),"The box is read only.");
				StringAssert.Contains(TreatPlans.UpdateNote(treatPlan.TreatPlanNum,"Second."),GroupPermissions.GetDesc(EnumPermType.TreatPlanEdit));
				Assert.IsFalse(TreatPlanSigning.IsNoteLocked(treatPlanActive),"An active plan's needs no permission.");
				Assert.AreEqual("",TreatPlans.UpdateNote(treatPlanActive.TreatPlanNum,"Second."));
			}
			Assert.AreEqual("First.",TreatPlans.GetOne(treatPlan.TreatPlanNum).Note);
			Assert.AreEqual("Second.",TreatPlans.GetOne(treatPlanActive.TreatPlanNum).Note);
			Assert.AreEqual("",GetPlanLogs(patient));
			using(TestUser testUser=new TestUser().Grant(EnumPermType.TreatPlanEdit,daysNewer:5)) {
				Assert.IsFalse(TreatPlanSigning.IsNoteLocked(treatPlan));
				Assert.AreEqual("",TreatPlans.UpdateNote(treatPlan.TreatPlanNum,"Second."));
				Assert.AreEqual("",TreatPlans.UpdateNote(treatPlan.TreatPlanNum,"Second."));//typed and typed back: nothing changed, nothing logged
				Assert.AreEqual("Edit TP: "+DateTime.Today.ToShortDateString(),GetPlanLogs(patient),"As the edit window logs it, once.");
				SetDate(DateTime.Today.AddDays(-30));
				Assert.IsTrue(TreatPlanSigning.IsNoteLocked(treatPlan),"Past the permission's days.");
				Assert.AreNotEqual("",TreatPlans.UpdateNote(treatPlan.TreatPlanNum,"Third."));
			}
			Assert.AreEqual("Second.",TreatPlans.GetOne(treatPlan.TreatPlanNum).Note);
		}

		///<summary>RULES-B, B7: a plan signed by either party is not deleted, nor any of its rows.</summary>
		[TestMethod]
		public void DeleteSaved_ASignedPlan_IsRefused() {
			Patient patient=NewPatient("Delete");
			TreatPlan treatPlan=TreatPlanT.CreateTreatPlan(patient.PatNum,"Option A",treatPlanStatus:TreatPlanStatus.Saved);
			treatPlan=TreatPlans.GetOne(treatPlan.TreatPlanNum);
			ProcTPs.InsertOrUpdate(new ProcTP { TreatPlanNum=treatPlan.TreatPlanNum,PatNum=patient.PatNum,Descript="Crown",ProcCode="Z7301",ToothNumTP="",Surf="",
				Prognosis="",Dx="",ProcAbbr="" },true);
			foreach(bool isPractice in new[] { false,true }) {
				TreatPlan treatPlanSigned=treatPlan.Copy();//signed after the caller read it
				treatPlanSigned.Signature=isPractice ? "" : "synthetic";
				treatPlanSigned.SignaturePractice=isPractice ? "synthetic" : "";
				Assert.IsTrue(TreatPlanSigning.IsSigned(treatPlanSigned));
				TreatPlans.Update(treatPlanSigned);
				Assert.AreEqual("Clear the signature first.",TreatPlans.DeleteSaved(treatPlan));
				StringAssert.Contains(TreatPlanSigning.GetDeleteProblem(treatPlan,treatPlan),"was signed","Signed while the window was open.");
				Assert.AreEqual("Clear the signature first.",TreatPlanSigning.GetDeleteProblem(treatPlanSigned,treatPlanSigned));
				StringAssert.Contains(TreatPlanSigning.GetDeleteProblem(treatPlanSigned,treatPlan),"Save first","Cleared in the window, not saved yet.");
				Assert.IsNotNull(TreatPlans.GetOne(treatPlan.TreatPlanNum));
				Assert.AreEqual(1,ProcTPs.RefreshForTP(treatPlan.TreatPlanNum).Count);
			}
			Assert.AreEqual("",GetPlanLogs(patient));
			Assert.IsFalse(TreatPlanSigning.IsSigned(treatPlan));
			TreatPlans.Update(treatPlan);
			Assert.AreEqual("",TreatPlanSigning.GetDeleteProblem(treatPlan,treatPlan));
			Assert.AreEqual("",TreatPlans.DeleteSaved(treatPlan));
			Assert.IsNull(TreatPlans.GetOne(treatPlan.TreatPlanNum));
			Assert.AreEqual(0,ProcTPs.RefreshForTP(treatPlan.TreatPlanNum).Count);
			Assert.AreEqual("Delete TP: "+treatPlan.DateTP.ToShortDateString(),GetPlanLogs(patient));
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
			Procedure procedure=ProcedureT.CreateProcedure(patient,"Z7301",ProcStat.TPi,"",50);
			Procedure procedureSince=ProcedureT.CreateProcedure(patient,"Z7301",ProcStat.TPi,"",50);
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
			ProcedureCode procedureCode=ProcedureCodeT.CreateProcCode("Z7302");
			long feeSchedNum=FeeSchedT.CreateFeeSched(FeeScheduleType.Normal,"Discount, synthetic",false);
			FeeT.CreateFee(feeSchedNum,procedureCode.CodeNum,60);
			Def def=DefT.CreateDefinition(DefCat.AdjTypes,"Discount, synthetic","-");
			DiscountPlan discountPlan=DiscountPlanT.CreateDiscountPlan("Synthetic plan",defNum:def.DefNum,feeSchedNum:feeSchedNum,annualMax:50);
			DiscountPlanSubT.CreateDiscountPlanSub(patient.PatNum,discountPlan.DiscountPlanNum);
			Procedure procedureLater=ProcedureT.CreateProcedure(patient,"Z7302",ProcStat.TP,"",100,priority:1);
			Procedure procedureFirst=ProcedureT.CreateProcedure(patient,"Z7302",ProcStat.TP,"",100,priority:0);
			TreatPlans.AuditPlans(patient.PatNum,TreatPlanType.Discount);
			Assert.AreEqual(40,Procedures.GetOneProc(procedureFirst.ProcNum,false).DiscountPlanAmt);
			Assert.AreEqual(10,Procedures.GetOneProc(procedureLater.ProcNum,false).DiscountPlanAmt);
		}

		///<summary>A priority that was hidden later keeps its place: the module shows its procedures there, and near the annual maximum the stored discounts follow what the plan shows.</summary>
		[TestMethod]
		public void DiscountAmounts_FollowThePlansOrder_AlsoWithAHiddenPriority() {
			Patient patient=NewPatient("Hidden");
			ProcedureCode procedureCode=ProcedureCodeT.CreateProcCode("Z7303");
			long feeSchedNum=FeeSchedT.CreateFeeSched(FeeScheduleType.Normal,"Discount, synthetic",false);
			FeeT.CreateFee(feeSchedNum,procedureCode.CodeNum,60);
			Def def=DefT.CreateDefinition(DefCat.AdjTypes,"Discount, synthetic","-");
			DiscountPlan discountPlan=DiscountPlanT.CreateDiscountPlan("Synthetic plan",defNum:def.DefNum,feeSchedNum:feeSchedNum,annualMax:50);
			DiscountPlanSub discountPlanSub=DiscountPlanSubT.CreateDiscountPlanSub(patient.PatNum,discountPlan.DiscountPlanNum);
			Def defFirst=DefT.CreateDefinition(DefCat.TxPriorities,"Sample first");
			Def defLater=DefT.CreateDefinition(DefCat.TxPriorities,"Sample later");
			void SetDef(Def defCur,int itemOrder,bool isHidden) {
				DataCore.NonQ("UPDATE definition SET ItemOrder="+POut.Int(itemOrder)+",IsHidden="+POut.Bool(isHidden)+" WHERE DefNum="+POut.Long(defCur.DefNum));
				Defs.RefreshCache();
			}
			SetDef(defFirst,9001,false);
			SetDef(defLater,9002,false);
			Procedure procedureLater=ProcedureT.CreateProcedure(patient,"Z7303",ProcStat.TP,"",100);
			Procedure procedureFirst=ProcedureT.CreateProcedure(patient,"Z7303",ProcStat.TP,"",100);
			DataCore.NonQ("UPDATE procedurelog SET Priority="+POut.Long(defLater.DefNum)+" WHERE ProcNum="+POut.Long(procedureLater.ProcNum));
			DataCore.NonQ("UPDATE procedurelog SET Priority="+POut.Long(defFirst.DefNum)+" WHERE ProcNum="+POut.Long(procedureFirst.ProcNum));
			string GetStored() {
				return "first "+Procedures.GetOneProc(procedureFirst.ProcNum,false).DiscountPlanAmt+", later "+Procedures.GetOneProc(procedureLater.ProcNum,false).DiscountPlanAmt;
			}
			void ClearStored() {
				DataCore.NonQ("UPDATE procedurelog SET DiscountPlanAmt=0 WHERE PatNum="+POut.Long(patient.PatNum));
			}
			try {
				foreach(bool isHidden in new[] { false,true }) {
					SetDef(defFirst,9001,isHidden);
					ClearStored();
					TreatPlans.AuditPlans(patient.PatNum,TreatPlanType.Discount);
					Assert.AreEqual("first 40, later 10",GetStored(),"The module's audit. Hidden: "+isHidden);
					ClearStored();
					DiscountPlanSubs.UpdateAssociatedDiscountPlanAmts(new List<DiscountPlanSub> { discountPlanSub });
					Assert.AreEqual("first 40, later 10",GetStored(),"The discount plan's save. Hidden: "+isHidden);
					//Update Fees sorts with the same function; the module sorts by the priorities of the plan's own rows.
					List<Procedure> listProcedures=Procedures.GetManyProc(new List<long> { procedureLater.ProcNum,procedureFirst.ProcNum },false);
					List<TreatPlanAttach> listTreatPlanAttaches=listProcedures.Select(x => new TreatPlanAttach { ProcNum=x.ProcNum,Priority=x.Priority }).ToList();
					string expected=procedureFirst.ProcNum+" "+procedureLater.ProcNum;
					Assert.AreEqual(expected,string.Join(" ",Procedures.SortListByTreatPlanPriority(listProcedures.ToList(),listTreatPlanAttaches).Select(x => x.ProcNum)),"The module. Hidden: "+isHidden);
					Assert.AreEqual(expected,string.Join(" ",Procedures.SortListByTreatPlanPriority(listProcedures.ToList()).Select(x => x.ProcNum)),"Update Fees. Hidden: "+isHidden);
				}
			}
			finally {
				DataCore.NonQ("UPDATE procedurelog SET Priority=0 WHERE PatNum="+POut.Long(patient.PatNum));
				DataCore.NonQ("DELETE FROM treatplanattach WHERE ProcNum IN("+POut.Long(procedureFirst.ProcNum)+","+POut.Long(procedureLater.ProcNum)+")");
				DataCore.NonQ("DELETE FROM definition WHERE DefNum IN("+POut.Long(defFirst.DefNum)+","+POut.Long(defLater.DefNum)+")");
				Defs.RefreshCache();
			}
		}

		///<summary>Plans 15.</summary>
		[TestMethod]
		public void MissingDiscountPlan_DoesNotStopTheModule() {
			Patient patient=NewPatient("Missing");
			ProcedureT.CreateProcedure(patient,"Z7301",ProcStat.TP,"",100);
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
