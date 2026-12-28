// The order in which money that is on no charge pays the open charges: insurance payments by total by their first rows, then payment splits by patient and number, last those of other
// patients that came with a payment plan, by date, plan and number. The same whatever the order in which the database gives the rows. Synthetic data on a scratch database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPAYTests {
	[TestClass]
	public class CreditOrderTests {
		private const string PROC_CODE="BPORD";
		private Patient _patientOutside=null!;
		private Patient _patientFirst=null!;
		private Patient _patientSecond=null!;
		private Patient _patientThird=null!;
		private long _provNumPaid;
		private long _provNumOther;

		///<summary>A family of three. The money is of the first and the second for one provider, whose only charge is the third's; their own charges are of another provider. So whoever's money
		///comes first pays the third's charge and leaves their own open.</summary>
		[TestInitialize]
		public void TestInitialize() {
			BPayDb.Begin();
			_patientOutside=BPayDb.CreatePatient("Outside");
			_patientFirst=BPayDb.CreatePatient("First");
			_patientSecond=BPayDb.CreatePatient("Second",_patientFirst.PatNum);
			_patientThird=BPayDb.CreatePatient("Third",_patientFirst.PatNum);
			_provNumPaid=ProviderT.CreateProvider("OrdP");
			_provNumOther=ProviderT.CreateProvider("OrdO");
			ProcedureCodeT.CreateProcCode(PROC_CODE);
			Cache.Refresh(InvalidType.ProcCodes);
			CreateCharge(_patientFirst,_provNumOther);
			CreateCharge(_patientSecond,_provNumOther);
			CreateCharge(_patientThird,_provNumPaid);
		}

		private static void CreateCharge(Patient patient,long provNum) {
			ProcedureT.CreateProcedure(patient,PROC_CODE,ProcStat.C,"",50,DateTime.Today,provNum:provNum);
		}

		private List<long> GetPatNums() {
			return new List<long> { _patientFirst.PatNum,_patientSecond.PatNum,_patientThird.PatNum };
		}

		///<summary>What is left on the charges, by patient, for account data that was read before.</summary>
		private string GetOpenCharges(PaymentEdit.ConstructChargesData constructChargesData) {
			PaymentEdit.LoadData loadData=new PaymentEdit.LoadData { ConstructChargesData=constructChargesData };
			List<AccountEntry> listAccountEntries=PaymentEdit.ConstructAndLinkChargeCredits(_patientFirst.PatNum,GetPatNums(),loadData:loadData).ListAccountEntries;
			decimal Open(Patient patient) {
				return listAccountEntries.Where(x => x.PatNum==patient.PatNum && x.GetType()==typeof(Procedure)).Sum(x => x.AmountEnd);
			}
			return Open(_patientFirst).ToString("0")+" "+Open(_patientSecond).ToString("0")+" "+Open(_patientThird).ToString("0");
		}

		[TestMethod]
		public void SplitsOnNoCharge_PayTheSameCharges_InWhateverOrderTheyAreRead() {
			Payment payment=PaymentT.MakePaymentNoSplits(_patientFirst.PatNum,100,DateTime.Today);
			PaySplitT.CreateOne(_patientSecond.PatNum,50,payment.PayNum,_provNumPaid,datePay:DateTime.Today);//has the lower number
			PaySplitT.CreateOne(_patientFirst.PatNum,50,payment.PayNum,_provNumPaid,datePay:DateTime.Today);
			PaymentEdit.ConstructChargesData constructChargesData=PaymentEdit.GetConstructChargesData(_patientFirst.PatNum,GetPatNums());
			PaymentEdit.ConstructChargesData constructChargesDataReversed=constructChargesData.Copy();
			constructChargesDataReversed.ListPaySplits.Reverse();
			Assert.AreEqual("50 0 0",GetOpenCharges(constructChargesData),"The first patient's money comes first.");
			Assert.AreEqual("50 0 0",GetOpenCharges(constructChargesDataReversed),"Read in another order.");
		}

		[TestMethod]
		public void SplitsOfOtherPatients_ComeLast() {
			PaymentEdit.ConstructChargesData constructChargesData=PaymentEdit.GetConstructChargesData(_patientFirst.PatNum,GetPatNums());
			PaySplit NewSplit(long splitNum,Patient patient,int daysAgo=0,long payPlanNum=0) {
				return new PaySplit { SplitNum=splitNum,PatNum=patient.PatNum,ProvNum=_provNumPaid,SplitAmt=10,DatePay=DateTime.Today.AddDays(-daysAgo),PayPlanNum=payPlanNum };
			}
			List<PaySplit> listPaySplits=new List<PaySplit> { NewSplit(4,_patientOutside,payPlanNum:1),NewSplit(9,_patientFirst),NewSplit(5,_patientSecond),NewSplit(7,_patientFirst,daysAgo:1),
				NewSplit(1,_patientOutside,payPlanNum:2),NewSplit(12,_patientOutside,daysAgo:3,payPlanNum:2),NewSplit(3,_patientOutside,payPlanNum:1) };
			foreach(bool isReversed in new[] { false,true }) {
				constructChargesData.ListPaySplits=(isReversed ? Enumerable.Reverse(listPaySplits) : listPaySplits).ToList();
				GetOpenCharges(constructChargesData);
				Assert.AreEqual("7 9 5 12 3 4 1",string.Join(" ",constructChargesData.ListPaySplits.Select(x => x.SplitNum)),"By patient and number, the others by date, plan and number; reversed: "+isReversed);
			}
		}

		[TestMethod]
		public void InsurancePaymentsByTotal_PayTheSameCharges_InWhateverOrderTheyAreRead() {
			ClaimProc NewByTotal(long claimProcNum,long claimNum,Patient patient,double insPayAmt) {
				return new ClaimProc { ClaimProcNum=claimProcNum,ClaimNum=claimNum,PatNum=patient.PatNum,ProvNum=_provNumPaid,Status=ClaimProcStatus.Received,InsPayAmt=insPayAmt };
			}
			//The first patient's claim was paid in two rows, one before and one after the second patient's.
			List<ClaimProc> listClaimProcs=new List<ClaimProc> { NewByTotal(3,1,_patientFirst,20),NewByTotal(5,2,_patientSecond,50),NewByTotal(9,1,_patientFirst,30) };
			foreach(bool isReversed in new[] { false,true }) {
				List<PayAsTotal> listPayAsTotals=ClaimProcs.GetOutstandingClaimPayByTotal(GetPatNums(),(isReversed ? Enumerable.Reverse(listClaimProcs) : listClaimProcs).ToList());
				Assert.AreEqual("1:50 2:50",string.Join(" ",listPayAsTotals.Select(x => x.ClaimNum+":"+x.SummedInsPayAmt.ToString("0"))),"By the first row; reversed: "+isReversed);
				PaymentEdit.ConstructChargesData constructChargesData=PaymentEdit.GetConstructChargesData(_patientFirst.PatNum,GetPatNums());
				constructChargesData.ListInsPayAsTotal=listPayAsTotals;
				Assert.AreEqual("50 0 0",GetOpenCharges(constructChargesData),"Reversed: "+isReversed);
			}
		}
	}
}
