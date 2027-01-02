// PLAN-RECKON (docs/specs/payment-plans-reckoning.md): the words for how a payment plan stands, and every case of the one reckoning (Data/plan-reckoning-cases.json, the same file that the server is held to): what a window
// shows of its answer adds up to what is due. Made-up amounts only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api.Ledger;

namespace PayPlanTests {
	[TestClass]
	public class PayPlanStandingWordsTests {
		private CultureInfo _cultureInfo=null!;

		[TestInitialize]
		public void Initialize() {
			_cultureInfo=CultureInfo.CurrentCulture;
			CultureInfo.CurrentCulture=new CultureInfo("en-US");
		}

		[TestCleanup]
		public void Cleanup() {
			CultureInfo.CurrentCulture=_cultureInfo;
		}

		private static PayPlanInstallmentShown ToCome(string date,decimal paid,decimal left) {
			return new PayPlanInstallmentShown { Date=DateTime.Parse(date,CultureInfo.InvariantCulture),IsToCome=true,Paid=paid,Left=left };
		}

		[TestMethod]
		public void PaidAhead_SaysWhatItCovers() {
			Assert.AreEqual("",PayPlanStandingWords.GetPaidAhead(0,new PayPlanInstallmentShown[0]));
			Assert.AreEqual("Paid ahead: $150.00",PayPlanStandingWords.GetPaidAhead(150,new PayPlanInstallmentShown[0]));
			PayPlanInstallmentShown february=ToCome("2027-02-01",100,0);
			Assert.AreEqual("Paid ahead: $100.00. Covers 2/1/2027.",PayPlanStandingWords.GetPaidAhead(100,new[] { february,ToCome("2027-03-01",0,100) }));
			Assert.AreEqual("Paid ahead: $150.00. Covers 2/1/2027 and $50.00 of 3/1/2027.",PayPlanStandingWords.GetPaidAhead(150,new[] { february,ToCome("2027-03-01",50,50) }));
			Assert.AreEqual("Paid ahead: $30.00. Covers $30.00 of 2/1/2027.",PayPlanStandingWords.GetPaidAhead(30,new[] { ToCome("2027-02-01",30,70) }));
			Assert.AreEqual("Paid ahead: $350.00. Covers the installments until 4/1/2027 and $50.00 of 5/1/2027.",
				PayPlanStandingWords.GetPaidAhead(350,new[] { february,ToCome("2027-03-01",100,0),ToCome("2027-04-01",100,0),ToCome("2027-05-01",50,50) }));
			Assert.AreEqual("Paid ahead: $300.00. Covers the installments until 4/1/2027.",PayPlanStandingWords.GetPaidAhead(300,new[] { february,ToCome("2027-03-01",100,0),ToCome("2027-04-01",100,0) }));
		}

		[TestMethod]
		public void Overdue_NamesTheDay() {
			Assert.AreEqual("",PayPlanStandingWords.GetOverdue(null));
			Assert.AreEqual("Overdue since 11/1/2026",PayPlanStandingWords.GetOverdue(new DateTime(2026,11,1)));
		}

		[TestMethod]
		public void ToMove_NamesWhoseItIs() {
			PayPlanStandingShown standing=new PayPlanStandingShown { ToMove=80,ListToMove=new List<PayPlanChargeToMove> { new PayPlanChargeToMove { ProvNum=2,ClinicNum=1,Amount=40 },new PayPlanChargeToMove { ProvNum=2,ClinicNum=1,Amount=40 } } };
			string get(params (long,long)[] paid) {
				(string from,string to)=PayPlanStandingWords.GetWhose(standing,paid,x => "Dr. "+(x==1 ? "A" : x==2 ? "B" : "C"),x => x==1 ? "North" : "South");
				return PayPlanStandingWords.GetToMove(standing.ToMove,from,to)+"|"+PayPlanStandingWords.GetButtonMove(to);
			}
			Assert.AreEqual("$80.00 was entered for Dr. A and belongs to Dr. B.|Move to Dr. B",get((1,1),(1,1),(2,1)));
			Assert.AreEqual("$80.00 was entered for South and belongs to North.|Move to North",get((2,2)));
			Assert.AreEqual("$80.00 was entered for others and belongs to Dr. B.|Move to Dr. B",get((1,1),(3,1)));
			standing.ListToMove.Add(new PayPlanChargeToMove { ProvNum=3,ClinicNum=1,Amount=1 });
			Assert.AreEqual("$80.00 was entered for Dr. A and belongs to others.|Move It",get((1,1)));
			Assert.AreEqual("",PayPlanStandingWords.GetToMove(0,"",""));
		}

		///<summary>In a list of plans: one line for each thing, and nothing from a server that says nothing.</summary>
		[TestMethod]
		public void NoteOfList_OneLineForEach() {
			Assert.AreEqual("",PayPlanStandingWords.GetNoteOfList(null,null,null));
			Assert.AreEqual("",PayPlanStandingWords.GetNoteOfList(null,0,0));
			Assert.AreEqual("",PayPlanStandingWords.GetNoteOfList(null,-5,-5));
			Assert.AreEqual("Overdue since 11/1/2026\r\n$80.00 was entered for others than it belongs to.",PayPlanStandingWords.GetNoteOfList(new DateOnly(2026,11,1),0,80));
			Assert.AreEqual("Paid ahead: $150.00",PayPlanStandingWords.GetNoteOfList(null,150,0));
		}

		///<summary>A day of several lines has its figures on the last one; what is still to come is found by its date; a line of a payment has none.</summary>
		[TestMethod]
		public void Lines_TheLastOfADay_AndThoseToCome() {
			List<PayPlanInstallmentShown> listInstallments=new List<PayPlanInstallmentShown> { new PayPlanInstallmentShown { Date=new DateTime(2026,12,1),Paid=60,Left=40,ListPayPlanChargeNums=new List<long> { 5,6 } },
				ToCome("2027-02-01",0,100),new PayPlanInstallmentShown { IsToCome=true,Left=70 } };
			Dictionary<int,(decimal paid,decimal left)> dict=PayPlanStandingWords.GetOfLines(listInstallments,new List<PayPlanLineShown> { new PayPlanLineShown { Date=new DateTime(2026,12,1),ListPayPlanChargeNums=new List<long> { 5 } },
				new PayPlanLineShown { Date=new DateTime(2026,12,1),ListPayPlanChargeNums=new List<long> { 6 } },new PayPlanLineShown(),new PayPlanLineShown { Date=new DateTime(2027,2,1) } });
			CollectionAssert.AreEquivalent(new[] { 1,3 },dict.Keys);
			Assert.AreEqual((60m,40m),dict[1]);
			Assert.AreEqual((0m,100m),dict[3]);
		}

		[TestMethod]
		public void EveryCase_TheLinesAddUpToWhatIsDue() {
			using JsonDocument jsonDocument=JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Data","plan-reckoning-cases.json")));
			int count=0;
			foreach(JsonElement jsonCase in jsonDocument.RootElement.GetProperty("Cases").EnumerateArray()) {
				string what=jsonCase.GetProperty("What").GetString()!;
				JsonElement jsonExpected=jsonCase.GetProperty("Expected");
				List<PayPlanInstallmentShown> listInstallments=jsonExpected.GetProperty("Installments").EnumerateArray().Select(x => new PayPlanInstallmentShown {
					Date=x.GetProperty("Date").GetDateTime(),IsToCome=x.GetProperty("IsToCome").GetBoolean(),Paid=x.GetProperty("Paid").GetInt64()/100m,Left=x.GetProperty("Left").GetInt64()/100m,
					ListPayPlanChargeNums=x.GetProperty("Charges").EnumerateArray().Select(y => y.GetInt64()).ToList() }).ToList();
				List<PayPlanLineShown> listLines=jsonCase.GetProperty("Plan").GetProperty("Charges").EnumerateArray().OrderBy(x => x.GetProperty("date").GetString(),StringComparer.Ordinal)
					.Select(x => new PayPlanLineShown { Date=x.GetProperty("date").GetDateTime(),ListPayPlanChargeNums=new List<long> { x.GetProperty("num").GetInt64() } }).ToList();
				Dictionary<int,(decimal paid,decimal left)> dictLines=PayPlanStandingWords.GetOfLines(listInstallments,listLines);
				Assert.AreEqual(listInstallments.Count,dictLines.Count,what+": one line for each installment");
				decimal paidAhead=jsonExpected.GetProperty("PaidAhead").GetInt64()/100m;
				decimal leftDue=dictLines.Where(x => !listInstallments.Single(y => y.ListPayPlanChargeNums.Contains(listLines[x.Key].ListPayPlanChargeNums[0])).IsToCome).Sum(x => x.Value.left);
				decimal due=jsonExpected.GetProperty("Due").GetInt64()/100m;
				if(due<=leftDue) {//more given back than paid adds to what is due, and lies on no installment
					Assert.AreEqual(due,leftDue-paidAhead,what);
				}
				Assert.AreEqual(paidAhead>0,PayPlanStandingWords.GetPaidAhead(paidAhead,listInstallments)!="",what);
				DateOnly? overdueSince=jsonExpected.GetProperty("OverdueSince").GetString() is string day ? DateOnly.ParseExact(day,"yyyy-MM-dd",CultureInfo.InvariantCulture) : (DateOnly?)null;
				string note=PayPlanStandingWords.GetNoteOfList(overdueSince,paidAhead,0);
				Assert.AreEqual((overdueSince==null ? "" : "Overdue since "+overdueSince.Value.ToShortDateString())+(overdueSince!=null && paidAhead>0 ? "\r\n" : "")
					+(paidAhead>0 ? "Paid ahead: "+paidAhead.ToString("c") : ""),note,what);
				count++;
			}
			Assert.AreEqual(COUNT_CASES,count);
		}

		private const int COUNT_CASES=58;
	}
}
