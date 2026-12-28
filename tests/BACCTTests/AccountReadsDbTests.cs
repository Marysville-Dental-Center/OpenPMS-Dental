// What the Account module reads beside its rows (docs/port-notes/READS-RD6.md, D1 and D2): the warning about procedures that are not complete, and who of the super family was merged.
// Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Data;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace BACCTTests {
	[TestClass]
	public class AccountReadsDbTests {
		private bool _isSuperFamiliesBefore;

		[TestInitialize]
		public void TestInitialize() {
			TestDbAssembly.ConnectOrSkip();
			_isSuperFamiliesBefore=PrefC.GetBool(PrefName.ShowFeatureSuperfamilies);
		}

		[TestCleanup]
		public void TestCleanup() {
			if(TestDbAssembly.SkipReason==null) {
				Prefs.UpdateBool(PrefName.ShowFeatureSuperfamilies,_isSuperFamiliesBefore);
			}
		}

		private static AccountModules.LoadData GetAll(Patient patient,DateTime dateFrom) {
			return AccountModules.GetAll(patient.PatNum,dateFrom,DateTime.Today.AddDays(1),false,false,false,false,false,false);
		}

		///<summary>A claim of three days ago for a procedure of thirty days ago.</summary>
		private static Procedure CreateProcedureOnClaim(Patient patient,ProcStat procStat) {
			(InsPlan insPlan,InsSub insSub,PatPlan _)=SalesTaxData.AddInsurance(patient);
			Procedure procedure=SalesTaxData.CreateProc(patient,SalesTaxData.CODE_PLAIN,100,procStat,DateTime.Today.AddDays(-30));
			Claim claim=new Claim {
				PatNum=patient.PatNum,PlanNum=insPlan.PlanNum,InsSubNum=insSub.InsSubNum,PatRelat=Relat.Self,ClaimType="P",ClaimStatus="S",
				DateService=DateTime.Today.AddDays(-3),DateSent=DateTime.Today.AddDays(-3),ProvTreat=procedure.ProvNum,ProvBill=procedure.ProvNum,ClaimFee=100,
			};
			Claims.Insert(claim);
			ClaimProcs.Insert(new ClaimProc {
				ClaimNum=claim.ClaimNum,ProcNum=procedure.ProcNum,PatNum=patient.PatNum,PlanNum=insPlan.PlanNum,InsSubNum=insSub.InsSubNum,
				ProvNum=procedure.ProvNum,Status=ClaimProcStatus.NotReceived,FeeBilled=100,InsPayEst=80,AllowedOverride=-1,CopayAmt=-1,PaidOtherIns=-1,
				ProcDate=procedure.ProcDate,DateCP=procedure.ProcDate,LineNumber=1,
			});
			return procedure;
		}

		[TestMethod]
		public void ProceduresNotComplete_ACompleteOneOutsideTheDateRange_IsNotNamed() {
			Patient patient=SalesTaxData.CreatePatient("Daterange");
			Procedure procedure=CreateProcedureOnClaim(patient,ProcStat.C);
			DataTable tableAccount=GetAll(patient,DateTime.Today.AddDays(-10)).DataSetMain.Tables["account"]!;
			string procNum=procedure.ProcNum.ToString();
			Assert.IsTrue(tableAccount.Select().Any(x => x["ClaimNum"].ToString()!="0" && x["procsOnObj"].ToString()!.Split(',').Contains(procNum)),"The claim is within the range.");
			Assert.IsFalse(tableAccount.Select().Any(x => x["ProcNum"].ToString()==procNum),"Its procedure is not.");
			Assert.AreEqual(0,AccountModules.GetProceduresNotComplete(tableAccount).Count);
		}

		[TestMethod]
		[DataRow(-10)]
		[DataRow(-60)]
		public void ProceduresNotComplete_NamesTheOneThatIsNot(int daysFrom) {
			Patient patient=SalesTaxData.CreatePatient("Notcomplete");
			Procedure procedure=CreateProcedureOnClaim(patient,ProcStat.TP);
			DataTable tableAccount=GetAll(patient,DateTime.Today.AddDays(daysFrom)).DataSetMain.Tables["account"]!;
			Assert.AreEqual(procedure.ProcNum,AccountModules.GetProceduresNotComplete(tableAccount).Single().ProcNum);
		}

		[TestMethod]
		public void SuperFamily_ThePatientMergedIntoAnother_IsKnown() {
			Patient patientHead=SalesTaxData.CreatePatient("Superhead"),patientOther=SalesTaxData.CreatePatient("Superother"),patientMerged=SalesTaxData.CreatePatient("Supermerged");
			foreach(Patient patient in new[] { patientHead,patientOther,patientMerged }) {
				Patient patientOld=patient.Copy();
				patient.SuperFamily=patientHead.PatNum;
				if(patient==patientMerged) {
					patient.Guarantor=patientOther.PatNum;//not in the family of the patient whose account it is
				}
				OpenPmsDentalBusiness.Crud.PatientCrud.Update(patient,patientOld);
			}
			PatientLinks.Insert(new PatientLink { PatNumFrom=patientMerged.PatNum,PatNumTo=patientOther.PatNum,LinkType=PatientLinkType.Merge });
			Prefs.UpdateBool(PrefName.ShowFeatureSuperfamilies,true);
			AccountModules.LoadData loadData=GetAll(patientHead,DateTime.MinValue);
			CollectionAssert.IsSubsetOf(new[] { patientOther.PatNum,patientMerged.PatNum },loadData.SuperFamilyMembers.Select(x => x.PatNum).ToList());
			Assert.IsTrue(PatientLinks.WasPatientMerged(patientMerged.PatNum,loadData.ListMergeLinks));
			Assert.IsFalse(PatientLinks.WasPatientMerged(patientOther.PatNum,loadData.ListMergeLinks));
		}
	}
}
