#nullable enable
// An amount or a date of an ERA that can't be read is empty in the windows and on paper, never 0, 1/1/0001 or a date from elsewhere (EraShown). Synthetic messages, no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using Claim=OpenPmsDentalBusiness.Claim;

namespace BERATests {
	[TestClass]
	public class EraShownTests {
		private const string CLP="CLP*1001*1*60*50*0*12*PCN1001*11";
		private const string NAME="NM1*QC*1*TESTPERSON*PAT****MI*SYNSUB1";
		private const string SVC="SVC*AD:D1110*60*50**1";
		private const string DTM="DTM*472*20261005";
		private const string CAS="CAS*CO*45*10";
		private static readonly EnumEraAmount[] _arrayAmounts=Enum.GetValues<EnumEraAmount>();

		///<summary>The names of the amounts that are not shown. All others are shown as the number that was read.</summary>
		private static string GetEmpty(Func<EnumEraAmount,string> funcShown,Func<EnumEraAmount,bool> funcIsKnown) {
			foreach(EnumEraAmount amount in _arrayAmounts) {
				Assert.AreEqual(funcIsKnown(amount),decimal.TryParse(funcShown(amount),out _),amount.ToString());
			}
			return string.Join(" ",_arrayAmounts.Where(x => funcShown(x)==""));
		}

		[DataTestMethod]
		[DataRow(CLP,CLP,"","")]
		[DataRow(CLP,"CLP*1001*1*6O*50*0*12*PCN1001*11","Fee","")]
		[DataRow(CLP,"CLP*1001*1*60*5O*0*12*PCN1001*11","InsPaid Allowed","")]
		[DataRow(CLP,"CLP*1001*1*60*50*O*12*PCN1001*11","PatientResp Allowed","")]
		[DataRow(SVC,"SVC*AD:D1110*6O*50**1","","Fee")]
		[DataRow(SVC,"SVC*AD:D1110*60*5O**1","","InsPaid Allowed")]
		[DataRow(CAS,"CAS*CO*45*1O","Writeoff","Writeoff")]
		[DataRow(CAS,"CAS*PR*1*1O*1*2*5","Deductible","PatientResp Deductible Allowed")]
		[DataRow(CAS,"CAS*PR*2*1O","PatientPortion","PatientResp PatientPortion Allowed")]
		[DataRow(CAS,"CAS*OA*101*1O","Allowed PreAuthInsEst","Allowed PreAuthInsEst")]
		[DataRow(CAS,"CAS*OA*23*1O","","")]
		[DataRow(CAS,"CAS*PI*96*1O","","")]
		[DataRow(NAME,NAME+"~CAS*PR*1*1O","Deductible","")]
		[DataRow(NAME,NAME+"~CAS*CO*45*1O","Writeoff","")]
		[DataRow(NAME,NAME+"~AMT*AU*1OO","","")]
		public void AnAmountThatIsNone_IsEmpty_AndTheOthersAreShown(string segment,string segmentNew,string emptyClaim,string emptyLine) {
			X835 x835=EraNotReadTests.ReadWith((segment,segmentNew));
			Hx835_Claim claim=x835.ListClaimsPaid.Single();
			Assert.AreEqual(emptyClaim,GetEmpty(x => EraShown.Amount(claim,x),x => EraShown.IsKnown(claim,x)));
			Hx835_Proc proc=claim.ListProcs.Single();
			Assert.AreEqual(emptyLine,GetEmpty(x => EraShown.Amount(proc,x),x => EraShown.IsKnown(proc,x)));
			//with a part that can all be read
			Hx835_Claim claimOther=EraNotReadTests.ReadWith().ListClaimsPaid.Single();
			Assert.AreEqual(emptyClaim,GetEmpty(x => EraShown.Amount(new[] { claimOther,claim },x),x => EraShown.IsKnown(claim,x)));
			if(emptyClaim=="") {
				Assert.AreEqual("120.00",EraShown.Amount(new[] { claimOther,claim },EnumEraAmount.Fee));
			}
			Assert.AreEqual("50.00",EraShown.Payment(x835));
			Assert.AreEqual(!emptyClaim.Contains("Fee"),EraClaimMismatch.IsClaimFeeMismatch(new Claim { ClaimFee=61 },claim),"A fee that can't be read is not compared.");
		}

		///<summary>A total is empty when a part of it can't be read, so no difference is shown that isn't real. In the order of the windows: the ERA's three, the claim's three, the line's two.</summary>
		[DataTestMethod]
		[DataRow(CLP,CLP,"50.00|0.00|50.00","0.00|10.00|50.00","10.00|50.00")]
		[DataRow(CLP,"CLP*1001*1*60*5O*0*12*PCN1001*11","|0.00|","0.00|10.00|50.00","10.00|50.00")]
		[DataRow(CLP,"CLP*1001*1*6O*50*0*12*PCN1001*11","50.00|0.00|50.00","0.00|10.00|","10.00|50.00")]
		[DataRow(SVC,"SVC*AD:D1110*6O*50**1","50.00|0.00|50.00","0.00|10.00|50.00","10.00|")]
		[DataRow(SVC,"SVC*AD:D1110*60*5O**1","50.00|0.00|50.00","0.00|10.00|50.00","10.00|50.00")]
		[DataRow(CAS,"CAS*CO*45*1O","50.00|0.00|50.00","0.00||","|")]
		[DataRow(NAME,NAME+"~CAS*CO*45*1O","50.00|0.00|50.00","|10.00|","10.00|50.00")]
		[DataRow(CAS,CAS+"~PLB*1999999999*20261231*WO:SYNREF1*5","50.00|5.00|45.00","0.00|10.00|50.00","10.00|50.00")]
		[DataRow(CAS,CAS+"~PLB*1999999999*20261231*WO:SYNREF1*5*L6:SYNREF2*1.O","50.00||","0.00|10.00|50.00","10.00|50.00")]
		public void ATotalWithAPartThatCannotBeRead_IsEmpty(string segment,string segmentNew,string era,string ofClaim,string ofLine) {
			X835 x835=EraNotReadTests.ReadWith((segment,segmentNew));
			Hx835_Claim claim=x835.ListClaimsPaid.Single();
			Hx835_Proc proc=claim.ListProcs.Single();
			Assert.AreEqual(era,EraShown.InsPaidSum(x835)+"|"+EraShown.ProvAdjustmentSum(x835)+"|"+EraShown.PaymentCalc(x835));
			Assert.AreEqual(ofClaim,EraShown.Sum(claim.ListClaimAdjustments)+"|"+EraShown.Sum(claim.ListProcs.SelectMany(x => x.ListProcAdjustments))+"|"+EraShown.InsPaidCalc(claim));
			Assert.AreEqual(ofLine,EraShown.Sum(proc.ListProcAdjustments)+"|"+EraShown.InsPaidCalc(proc));
		}

		[TestMethod]
		public void TheColumnsOfTheEraWindow_AreEmpty() {
			foreach((string segment,string segmentNew,string columns) in new[] { (CLP,CLP,""),(CLP,"CLP*1001*1*6O*5O*O*12*PCN1001*11","ClaimFee InsPaid Allowed"),(CAS,"CAS*CO*45*1O","Writeoff"),(CAS,"CAS*PR*1*1O*1*2*1O","PatPort Deduct"),
				(DTM,"DTM*472*20261340","DateService"),(DTM,"DTM*472*00000000","DateService") })
			{
				Hx835_Claim claim=EraNotReadTests.ReadWith((segment,segmentNew)).ListClaimsPaid.Single();
				string[] arrayColumns=new[] { "DateService","ClaimFee","InsPaid","PatPort","Deduct","Writeoff","Allowed" };
				Assert.AreEqual(columns,string.Join(" ",arrayColumns.Where(x => DisplayFields.EraClaimPaid.GetCellText(x,claim,"")=="")));
			}
		}

		///<summary>The totals of the ERA payment window. The sum of the cells that are there would look like the whole.</summary>
		[DataTestMethod]
		[DataRow("","40.00","","",DisplayName="Blank, and the ERA's total can't be read")]
		[DataRow("","40.00","88.00","",DisplayName="Blank, and less than the ERA's total")]
		[DataRow("","88.00","88.00","88.00",DisplayName="Blank, and the other row has it all")]
		[DataRow("0","40.00","","40.00",DisplayName="A 0 that was entered")]
		[DataRow("48","40.00","","88.00",DisplayName="Entered")]
		public void ATotalOfRows_IsEmpty_WhileAnAmountThatCannotBeReadIsMissing(string text,string textOther,string textEob,string total) {
			ClaimProc claimProc=new ClaimProc();
			ClaimProc claimProcOther=new ClaimProc();
			EraRowsNotRead eraRowsNotRead=new EraRowsNotRead();
			eraRowsNotRead.SetAmounts(claimProc,new[] { nameof(ClaimProc.InsPayAmt) });
			string GetTotal(string name) => eraRowsNotRead.GetTotalText(new[] { (claimProc,name,text),(claimProcOther,name,textOther) },textEob);
			Assert.AreEqual(total,GetTotal(nameof(ClaimProc.InsPayAmt)));
			Assert.AreNotEqual("",GetTotal(nameof(ClaimProc.DedApplied)),"A cell that is blank for another reason counts as 0, as always.");
		}

		///<summary>The Total Payment row has the amounts of the claim itself: its cell showed 0.00 for one that can't be read.</summary>
		[DataTestMethod]
		[DataRow(CLP,CLP,"")]
		[DataRow(CLP,"CLP*1001*1*60*5O*0*12*PCN1001*11","InsPayAmt AllowedOverride")]
		[DataRow(SVC,"SVC*AD:D1110*60*5O**1","AllowedOverride")]
		[DataRow(CAS,"CAS*CO*45*1O","")]
		[DataRow(NAME,NAME+"~CAS*PR*1*1O","DedApplied")]
		[DataRow(NAME,NAME+"~CAS*CO*45*1O","WriteOff")]
		public void TheTotalPaymentRow_HasNoAmountOfTheClaimThatCannotBeRead(string segment,string segmentNew,string names) {
			Hx835_Claim claim=EraNotReadTests.ReadWith((segment,segmentNew)).ListClaimsPaid.Single();
			string GetNames(bool canWriteOff) => string.Join(" ",EraRowsNotRead.GetNamesTotalRow(new List<Hx835_Claim> { claim },new List<Hx835_Proc>(),canWriteOff));
			Assert.AreEqual(names,GetNames(true));
			Assert.AreEqual(names=="WriteOff" ? "" : names,GetNames(false),"No write-off is entered with a supplemental payment: its 0.00 is right.");
			Assert.AreEqual(segmentNew.StartsWith("CAS*CO"),EraRowsNotRead.GetNames(new ClaimProc(),claim.ListProcs,true).Contains("WriteOff"));
			Assert.IsFalse(EraRowsNotRead.GetNames(new ClaimProc(),claim.ListProcs,false).Contains("WriteOff"));
		}

		[TestMethod]
		public void ThePayment_IsEmpty_WhenTheEraDoesNotSayIt() {
			foreach((string segment,string shown) in new[] { ("BPR*I*5O*C*CHK************20261020",""),("BPR*I**C*CHK************20261020",""),("","") ,("BPR*I*0*C*CHK************20261020","0.00") }) {
				X835 x835=EraNotReadTests.ReadWith(("BPR*I*50*C*CHK************20261020",segment));
				Assert.AreEqual(shown,EraShown.Payment(x835),segment);
				Assert.AreEqual(shown=="" ? "not known" : "0",EraShown.PaymentForLog(x835),"The audit trail has no payment of 0.");
				StringAssert.Contains(x835.GetHumanReadable(),"Amount: "+(shown=="" ? "" : "0")+"\r\n");
			}
			StringAssert.Contains(EraNotReadTests.ReadWith(("BPR*I*50*C*CHK************20261020","BPR*I*50*C*CHK************20261340")).GetHumanReadable(),"Effective Pay Date: \r\n");
		}

		[DataTestMethod]
		[DataRow("","DTM*472*20261005","5","5")]
		[DataRow("","DTM*472*20261340","","")]
		[DataRow("","DTM*472*00000000","","")]
		[DataRow("","DTM*150*20261005~DTM*151*20261007","5-7","5-7")]
		[DataRow("","DTM*150*20261005~DTM*151*20261340","","")]
		[DataRow("DTM*232*20261001~DTM*233*20261031","DTM*472*20261005","1-31","5")]
		[DataRow("DTM*232*20261001~DTM*233*20261031","DTM*472*20261340","1-31","")]
		[DataRow("DTM*232*20261001~DTM*233*20261031","","1-31","1-31")]
		[DataRow("DTM*232*20261340~DTM*233*20261031","","","")]
		[DataRow("DTM*232*20261340~DTM*233*20261031","DTM*472*20261005","","5")]
		[DataRow("DTM*232*20261001~DTM*233*20261340","","","")]
		public void ADateThatIsNone_IsEmpty_AndNoOtherIsShownForIt(string datesClaim,string datesLine,string shownClaim,string shownLine) {
			Hx835_Claim claim=EraNotReadTests.ReadWith((NAME,NAME+(datesClaim=="" ? "" : "~"+datesClaim)),(DTM,datesLine)).ListClaimsPaid.Single();
			string Expect(string days) => string.Join(" to ",days.Split('-',StringSplitOptions.RemoveEmptyEntries).Select(x => new DateTime(2026,10,int.Parse(x)).ToShortDateString()));
			Assert.AreEqual(Expect(shownClaim),EraShown.DatesService(claim));
			Assert.AreEqual(Expect(shownLine),EraShown.DatesService(claim.ListProcs.Single()));
			Claim claimOfYears=new Claim { ClaimType="P",DateService=new DateTime(2020,1,1) };
			Assert.AreEqual(!claim.IsDateServiceNotRead,EraClaimMismatch.IsDateOfServiceMismatch(claimOfYears,claim),"Dates that can't be read are not compared.");
		}
	}
}
