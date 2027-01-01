// The Audit Trail's lines of a payment plan's charge (bug 71 of docs/specs/api-ledger.md): the plan, the charge and what became of it, one line for each charge, from every window. Synthetic data on a
// scratch database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using DataConnectionBase;
using ForkMigrationTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPAYTests {
	[TestClass]
	public class PayPlanChargeLogTests {
		private Patient _patient=null!;
		private PayPlan _payPlan=null!;
		private Procedure _procedure=null!;

		[TestInitialize]
		public void TestInitialize() {
			BPayDb.Begin();
			BPayDb.LogInWith(EnumPermType.AccountModule,EnumPermType.PayPlanEdit,EnumPermType.PayPlanChargeDateEdit);
			_patient=BPayDb.CreatePatient("PlanLine");
			_procedure=BPayDb.CreateProcedure(_patient,ProcStat.C,500);
			_payPlan=PayPlans.GetOne(PayPlanT.CreateDynamicPaymentPlan(_patient.PatNum,_patient.PatNum,DateTime.Today,0,0,20,new List<Procedure> { _procedure },new List<Adjustment>(),
				PayPlanFrequency.Monthly,dynamicPayPlanTPOptions:DynamicPayPlanTPOptions.TreatAsComplete,runService:false,doInsertChargeForToday:false).PayPlanNum);
		}

		private PayPlanCharge MakeCharge(double principal,double interest,DateTime date) {
			return new PayPlanCharge { PayPlanNum=_payPlan.PayPlanNum,PatNum=_patient.PatNum,Guarantor=_patient.PatNum,ChargeDate=date,Principal=principal,Interest=interest,
				ChargeType=PayPlanChargeType.Debit,Note="",LinkType=PayPlanLinkType.Procedure,FKey=_procedure.ProcNum };
		}

		private PayPlanCharge AddCharge(double principal,double interest,DateTime date) {
			PayPlanCharge payPlanCharge=MakeCharge(principal,interest,date);
			payPlanCharge.PayPlanChargeNum=PayPlanCharges.Insert(payPlanCharge);
			return payPlanCharge;
		}

		///<summary>The lines of this patient, with the plan each is keyed to.</summary>
		private List<string> GetLines() {
			return DataCore.GetTable("SELECT LogText,FKey FROM securitylog WHERE PermType="+POut.Int((int)EnumPermType.PayPlanChargeEdit)+" AND PatNum="+POut.Long(_patient.PatNum)
				+" ORDER BY SecurityLogNum").Rows.Cast<DataRow>().Select(x => {
					Assert.AreEqual(_payPlan.PayPlanNum.ToString(),x["FKey"].ToString(),x["LogText"].ToString());
					return x["LogText"].ToString()!;
				}).ToList();
		}

		private string Line(DateTime date,string rest) {
			return "Payment plan #"+_payPlan.PayPlanNum+", charge of "+date.ToShortDateString()+": "+rest;
		}

		///<summary>Edit Payment Plan Charge, worked by the test: Delete, or Save after action.</summary>
		private static Func<Form,bool> OnCharge(Action<Form>? action) {
			return form => {
				if(!(form is FormPayPlanChargeEdit)) {
					return false;
				}
				if(action==null) {
					LedgerWindowRig.Call(form,"butDelete_Click");
					return true;
				}
				action(form);
				LedgerWindowRig.Call(form,"butSave_Click");
				return true;
			};
		}

		[TestMethod]
		public void Lines_SayThePlanTheChargeAndTheAmounts() {
			PayPlanCharge payPlanCharge=new PayPlanCharge { PayPlanNum=31,ChargeDate=new DateTime(2026,12,1),Principal=1100,Interest=5.867 };
			string start="Payment plan #31, charge of "+new DateTime(2026,12,1).ToShortDateString()+": ";
			Assert.AreEqual(start+"added, principal 1100.00, interest 5.87.",PayPlanChargeLog.GetAdded(payPlanCharge));
			Assert.AreEqual(start+"deleted, principal 1100.00, interest 5.87.",PayPlanChargeLog.GetDeleted(payPlanCharge));
			Assert.AreEqual(start+"principal and interest zeroed out, from 1100.00 and 5.87.",PayPlanChargeLog.GetZeroed(payPlanCharge));
			Assert.AreEqual(start+"Charge Date, Principal, and Note changed.",PayPlanChargeLog.GetChanged(payPlanCharge,new List<string> { "Charge Date","Principal","Note" }));
		}

		[TestMethod]
		public void SeveralChargesOfOneDate_ChangedZeroedDeleted_EachHasItsLine() {
			DateTime date=DateTime.Today;
			List<PayPlanCharge> listPayPlanCharges=new List<PayPlanCharge> { AddCharge(20,0,date),AddCharge(30,1.5,date) };
			DynamicPaymentPlanModuleData dynamicPaymentPlanModuleData=PayPlanEdit.GetDynamicPaymentPlanModuleData(_payPlan);
			void WithSelected(string method,Func<Form,bool>? funcDialog,DialogResult dialogResult=DialogResult.Yes) {
				LedgerWindowRig.Run(() => {
					FormPayPlanChargeSelection formPayPlanChargeSelection=new FormPayPlanChargeSelection(listPayPlanCharges,dynamicPaymentPlanModuleData);
					LedgerWindowRig.WithOpen(formPayPlanChargeSelection,() => {
						object listBox=LedgerWindowRig.Get<object>(formPayPlanChargeSelection,"listBoxPayPlanCharges");
						listBox.GetType().GetProperty("SelectedIndex")!.SetValue(listBox,0);
						LedgerWindowRig.Call(formPayPlanChargeSelection,method);
					});
				},text => dialogResult,funcDialog);
			}
			WithSelected("butOK_Click",OnCharge(x => LedgerWindowRig.Get<Control>(x,"textPrincipal").Text="25.00"));
			WithSelected("butZeroOutCharges_Click",null);
			WithSelected("listBoxPayPlanCharges_DoubleClick",OnCharge(null));
			CollectionAssert.AreEqual(new List<string> { Line(date,"Principal changed."),Line(date,"principal and interest zeroed out, from 25.00 and 0.00."),
				Line(date,"principal and interest zeroed out, from 30.00 and 1.50."),Line(date,"deleted, principal 0.00, interest 0.00.") },GetLines());
		}

		///<summary>The dynamic plan's window: what Edit Payment Plan Charge left. A new charge is stored on its plan, and its line names the plan.</summary>
		[TestMethod]
		public void DynamicPlan_AddedAndChanged_NameThePlan() {
			DateTime date=DateTime.Today.AddMonths(1);
			LedgerWindowRig.Run(() => {
				FormPayPlanDynamic formPayPlanDynamic=new FormPayPlanDynamic(_payPlan);
				LedgerWindowRig.WithOpen(formPayPlanDynamic,() => {
					PayPlanCharge payPlanCharge=MakeCharge(20,0,date);
					LedgerWindowRig.Call(formPayPlanDynamic,"SaveEditedCharge",payPlanCharge,payPlanCharge.Copy(),new List<string>());
					Assert.AreEqual(_payPlan.PayPlanNum,payPlanCharge.PayPlanNum);
					PayPlanCharge payPlanChargeOld=payPlanCharge.Copy();
					payPlanCharge.ChargeDate=date.AddDays(1);
					LedgerWindowRig.Call(formPayPlanDynamic,"SaveEditedCharge",payPlanCharge,payPlanChargeOld,new List<string> { "Charge Date" });
				});
			});
			CollectionAssert.AreEqual(new List<string> { Line(date,"added, principal 20.00, interest 0.00."),Line(date,"Charge Date changed.") },GetLines());
			Assert.AreEqual(date.AddDays(1),PayPlanCharges.GetForPayPlan(_payPlan.PayPlanNum).Single().ChargeDate);
		}

		///<summary>Add Charge: the next expected charge, stored as it is shown: before, no line at all.</summary>
		[TestMethod]
		public void DynamicPlan_AddCharge_WithNothingChanged_HasItsLine() {
			DateTime date=DateTime.Today.AddMonths(1);
			LedgerWindowRig.Run(() => {
				FormPayPlanDynamic formPayPlanDynamic=new FormPayPlanDynamic(_payPlan);
				LedgerWindowRig.WithOpen(formPayPlanDynamic,() => {
					LedgerWindowRig.Set(formPayPlanDynamic,"_isScheduleMissing",false);//as when the OpenPMS API answered
					LedgerWindowRig.Get<DynamicPaymentPlanModuleData>(formPayPlanDynamic,"_dynamicPaymentPlanData").ListPayPlanChargesExpected=new List<PayPlanCharge> { MakeCharge(20,0,date) };
					LedgerWindowRig.Call(formPayPlanDynamic,"butAddCharge_Click");
				});
			},funcDialog:OnCharge(x => { }));
			CollectionAssert.AreEqual(new List<string> { Line(date,"added, principal 20.00, interest 0.00.") },GetLines());
			Assert.AreEqual(1,PayPlanCharges.GetForPayPlan(_payPlan.PayPlanNum).Count);
		}

		///<summary>ALT+S with the amount override still being typed: the plan was saved with the old one. What is no number is said, and nothing is saved by that press.</summary>
		[TestMethod]
		[DataRow("80.00")]
		[DataRow("abc")]
		public void DynamicPlan_TheOverrideTypedLast_IsTakenOver_WithAltS(string typed) {
			List<string> listMessages=LedgerWindowRig.Run(() => {
				FormPayPlanDynamic formPayPlanDynamic=new FormPayPlanDynamic(_payPlan);
				LedgerWindowRig.WithOpen(formPayPlanDynamic,() => {
					if(typed=="80.00") {
						LedgerWindowRig.Get<Control>(formPayPlanDynamic,"textAPR").Text="x";//Save stops at it: how a plan is stored is not this test's
					}
					OpenPmsDental.UI.GridOD gridOD=LedgerWindowRig.Get<OpenPmsDental.UI.GridOD>(formPayPlanDynamic,"gridLinkedProduction");
					LedgerWindowRig.Get<OpenPmsDental.UI.TabControl>(formPayPlanDynamic,"tabControl1").SelectedIndex=1;//the production's tab: a grid behind another one takes no focus
					gridOD.SetSelected(new System.Drawing.Point(gridOD.Columns.Count-1,0));
					Control control=LedgerWindowRig.Get<Control>(gridOD,"textEdit");
					control.Focus();
					control.Text=typed;
					LedgerWindowRig.Press(control,'s');
					Assert.IsFalse(formPayPlanDynamic.IsDisposed);
					Assert.AreEqual(DialogResult.None,formPayPlanDynamic.DialogResult);
					Assert.AreEqual(typed=="abc" ? 0 : 80,LedgerWindowRig.Get<DynamicPaymentPlanModuleData>(formPayPlanDynamic,"_dynamicPaymentPlanData").ListPayPlanProductionEntries.Single().AmountOverride);
				});
			});
			Assert.AreEqual(typed=="abc" ? 1 : 0,listMessages.Count(x => x.Contains("The amount override is not a number, so it was not changed.")),string.Join(" | ",listMessages));
		}

		///<summary>Every place that logs a charge says which one. Read from the source, because the Account module can't run here.</summary>
		[TestMethod]
		public void NoWindow_WritesALineWithoutTheCharge() {
			string folder=Path.GetDirectoryName(TestDb.FindRepoFile(Path.Combine("OpenPmsDental","OpenPmsDental.csproj")))!;
			List<string> listFound=new List<string>();
			foreach(string path in new[] { "Forms","Main Modules","Logic" }.SelectMany(x => Directory.GetFiles(Path.Combine(folder,x),"*.cs",SearchOption.AllDirectories))) {
				if(Regex.IsMatch(File.ReadAllText(path),@"MakeLogEntr(y|ies)\(EnumPermType\.PayPlanChargeEdit,")) {
					listFound.Add(Path.GetFileName(path));
				}
			}
			CollectionAssert.AreEqual(new List<string>(),listFound);
		}
	}
}
