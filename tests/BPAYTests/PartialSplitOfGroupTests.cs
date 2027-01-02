// Edit Payment, Add Partials on a row that stands for several charges (Group By Provider, or Clinic and Provider): the amount is shared among them in their order, each up to what it has left. It went whole on the first charge, and the
// others got splits of 0.00. Synthetic data on a scratch database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPAYTests {
	[TestClass]
	public class PartialSplitOfGroupTests {
		private const string PROC_CODE="BPGRP";
		private Patient _patient=null!;
		private Payment _payment=null!;
		private Func<OpenPmsDentalBusiness.Api.ApiArea,bool>? _funcReadWas;

		[TestInitialize]
		public void TestInitialize() {
			BPayDb.Begin();
			_funcReadWas=OpenPmsDentalBusiness.Api.ApiRouting.FuncIsReadRoutedOverride;
			OpenPmsDentalBusiness.Api.ApiRouting.FuncIsReadRoutedOverride=x => false;//the window's charges from the scratch database
			BPayDb.LogInWith(EnumPermType.PaymentCreate,EnumPermType.PaymentEdit,EnumPermType.AccountModule);//without the first the window closes unfilled
			_patient=BPayDb.CreatePatient("Group");
			long provNum=ProviderT.CreateProvider("GrpP");
			ProcedureCodeT.CreateProcCode(PROC_CODE);
			Cache.Refresh(InvalidType.ProcCodes);
			for(int i=0;i<3;i++) {
				ProcedureT.CreateProcedure(_patient,PROC_CODE,ProcStat.C,"",new[] { 100,60,40 }[i],DateTime.Today.AddDays(i-10),provNum:provNum);
			}
			//With a type: without one and without an amount it is an income transfer.
			_payment=new Payment { PatNum=_patient.PatNum,PayType=Defs.GetDefsForCategory(DefCat.PaymentTypes,true).First().DefNum,PayDate=DateTime.Today,PayAmt=0,DateEntry=DateTime.Today };
			Payments.Insert(_payment);
		}

		[TestCleanup]
		public void TestCleanup() {
			OpenPmsDentalBusiness.Api.ApiRouting.FuncIsReadRoutedOverride=_funcReadWas;
		}

		///<summary>Selects every row of the charges, clicks Add Partials and types the amount. The amounts of the splits that were made, and the messages.</summary>
		private (string splits,List<string> listMessages) AddPartials(int groupBy,string amount) {
			string splits="";
			List<string> listMessages=LedgerWindowRig.Run(() => {
				FormPayment formPayment=new FormPayment(_patient,Patients.GetFamily(_patient.PatNum),Payments.GetPayment(_payment.PayNum),false) { IsNew=true };
				LedgerWindowRig.WithOpen(formPayment,() => {
					LedgerWindowRig.Get<OpenPmsDental.UI.ComboBox>(formPayment,"comboGroupBy").SelectedIndex=groupBy;
					LedgerWindowRig.Call(formPayment,"FillGridCharges");
					GridOD gridCharges=LedgerWindowRig.Get<GridOD>(formPayment,"gridCharges");
					Assert.AreEqual(groupBy==0 ? 3 : 1,gridCharges.ListGridRows.Count,"result: "+formPayment.DialogResult+", charges: "+string.Join(" ",LedgerWindowRig.Get<List<AccountEntry>>(formPayment,"_listAccountEntriesCharges").Select(x => x.GetType().Name+" "+x.AmountEnd)));
					gridCharges.SetAll(true);
					int countBefore=LedgerWindowRig.Get<List<PaySplit>>(formPayment,"_listPaySplits").Count;
					LedgerWindowRig.Call(formPayment,"CreatePartialSplitClickHelper",gridCharges);
					splits=string.Join(" ",LedgerWindowRig.Get<List<PaySplit>>(formPayment,"_listPaySplits").Skip(countBefore).Select(x => x.SplitAmt.ToString("0.00",CultureInfo.InvariantCulture)));
				});
			},funcAnswer:x => DialogResult.OK,funcDialog:form => {
				if(!(form is FormAmountEdit)) {
					return false;
				}
				LedgerWindowRig.Get<Control>(form,"textAmount").Text=amount;
				LedgerWindowRig.Call(form,"butOK_Click");
				return true;
			});
			return (splits,listMessages);
		}

		[TestMethod]
		[DataRow("130.00","100.00 30.00",false)]
		[DataRow("200.00","100.00 60.00 40.00",false)]
		[DataRow("100.00","100.00",false)]
		[DataRow("230.00","100.00 60.00 70.00",true)]
		public void AGroup_SharesTheAmount_InTheOrderOfItsCharges(string amount,string splits,bool isAsked) {
			(string splitsMade,List<string> listMessages)=AddPartials(groupBy:1,amount);
			Assert.AreEqual(splits,splitsMade);
			Assert.AreEqual(isAsked,listMessages.Exists(x => x.Contains("One or more Outstanding Charges will be negative",StringComparison.Ordinal)),string.Join(" | ",listMessages));
		}

		///<summary>Each charge has its own row and is asked about by itself, as before.</summary>
		[TestMethod]
		public void WithoutAGroup_EachChargeGetsWhatIsTyped() {
			Assert.AreEqual("30.00 30.00 30.00",AddPartials(groupBy:0,"30.00").splits);
		}

		///<summary>The cases that the web program is held to as well (Data/group-amount.json).</summary>
		[TestMethod]
		public void EveryCase_IsSharedByTheOneRule() {
			using JsonDocument jsonDocument=JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Data","group-amount.json")));
			JsonElement jsonRoot=jsonDocument.RootElement;
			List<JsonElement> listCases=(jsonRoot.ValueKind==JsonValueKind.Array ? jsonRoot : jsonRoot.GetProperty("Cases")).EnumerateArray().ToList();
			Assert.AreEqual(20,listCases.Count);
			foreach(JsonElement jsonCase in listCases) {
				string name=jsonCase.GetProperty("Name").GetString()!;
				List<decimal> listAmounts=PaymentEdit.ShareAmongCharges(jsonCase.GetProperty("Charges").EnumerateArray().Select(x => x.GetProperty("Left").GetInt64()/100m).ToList(),jsonCase.GetProperty("Amount").GetInt64()/100m,
					out bool isAbove);
				CollectionAssert.AreEqual(jsonCase.GetProperty("Splits").EnumerateArray().Select(x => x.ValueKind==JsonValueKind.Null ? 0m : x.GetInt64()/100m).ToList(),listAmounts,name);
				Assert.AreEqual(jsonCase.GetProperty("IsAboveWhatIsLeft").GetBoolean(),isAbove,name);
			}
		}
	}
}
