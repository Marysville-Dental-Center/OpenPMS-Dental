// Finance, billing and late charges in locked time, and what the Audit Trail has of a repeating charge's note (docs/specs/api-ledger.md, section 9, bugs 68 and 69). Synthetic data on a scratch database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPAYTests {
	[TestClass]
	public class BulkChargeTests {
		private static readonly DateTime _dateLocked=DateTime.Today.AddDays(-30);

		[TestInitialize]
		public void TestInitialize() {
			BPayDb.Begin();
			BPayDb.LogInWith(EnumPermType.Setup,EnumPermType.AdjustmentCreate,EnumPermType.AdjustmentEdit);
			SetLockDate(DateTime.Today.AddDays(-10));
		}

		[TestCleanup]
		public void TestCleanup() {
			if(BPayDb.SkipReason==null) {
				SetLockDate(DateTime.MinValue);
			}
		}

		private static void SetLockDate(DateTime date) {
			Prefs.UpdateString(PrefName.SecurityLockDate,date.Year<1880 ? "" : POut.Date(date,false));
			Cache.Refresh(InvalidType.Prefs);
		}

		private static void SetText(Form form,string control,string text) {
			LedgerWindowRig.Get<Control>(form,control).Text=text;
		}

		///<summary>The button of a window that is not shown (showing it runs aging).</summary>
		private static List<string> Press(Func<Form> funcForm,string method,params (string control,string text)[] arrayTexts) {
			return LedgerWindowRig.Run(() => {
				using Form form=funcForm();
				foreach((string control,string text) in arrayTexts) {
					SetText(form,control,text);
				}
				LedgerWindowRig.Call(form,method);
			},text => text.Contains("&Yes") ? DialogResult.No : text.Contains("Cancel") && !method.StartsWith("butUndo") ? DialogResult.Cancel : DialogResult.OK);
		}

		private static void AssertLocked(List<string> listMessages) {
			string messages=string.Join("\n",listMessages);
			Assert.AreEqual(1,listMessages.Count,messages);
			StringAssert.Contains(messages,"Locked by Administrator");
		}

		///<summary>The charge date is in locked time: refused before the first question, so before anything is written.</summary>
		[TestMethod]
		public void Run_DatedInLockedTime_IsRefused() {
			string date=_dateLocked.ToShortDateString();
			AssertLocked(Press(() => new FormFinanceCharges(),"butRun_Click",("textDate",date),("textAPR","10"),("textAtLeast","0"),("textOver","0"),("textExcludeLessThan","0")));
			AssertLocked(Press(() => new FormLateCharges(),"butRun_Click",("textDateNewCharges",date),("textExcludeLessThan","1"),("textChargePercent","0"),("textMinCharge","1"),("textMaxCharge","5"),
				("textDateRangeEnd","0"),("textDateRangeStart","30")));
		}

		///<summary>A mistyped billing charge counted as 0, and mistyped days ended the program.</summary>
		[TestMethod]
		public void FinanceCharges_WithSomethingMistyped_DoNotStart() {
			foreach((string control,string text) in new[] { ("textBillingCharge","2,5x"),("textDaysInsPendingExclude","3o") }) {
				List<string> listMessages=Press(() => new FormFinanceCharges(),"butRun_Click",("textDate",DateTime.Today.ToShortDateString()),("textAPR","10"),("textAtLeast","0"),("textOver","0"),
					("textExcludeLessThan","0"),(control,text));
				Assert.AreEqual(1,listMessages.Count,control+": "+string.Join("\n",listMessages));
				StringAssert.Contains(listMessages[0],"Please fix data entry errors first.",control);
			}
		}

		///<summary>A blank billing charge ran with 0.00 for every account, and a blank date as 01/01/0001.</summary>
		[TestMethod]
		public void BillingCharges_WithABlankAmountOrDate_DoNotStart() {
			foreach((string amount,string date,string message) in new[] { ("",DateTime.Today.ToShortDateString(),"the amount of the billing charge"),("2.50","","'Date of new charges'"),
				("2.50",DateTime.Today.ToShortDateString(),"billing type") })
			{
				List<string> listMessages=LedgerWindowRig.Run(() => {
					using FormFinanceCharges formFinanceCharges=new FormFinanceCharges();
					LedgerWindowRig.Get<RadioButton>(formFinanceCharges,"radioBillingCharge").Checked=true;
					SetText(formFinanceCharges,"textBillingCharge",amount);
					SetText(formFinanceCharges,"textDate",date);
					LedgerWindowRig.Call(formFinanceCharges,"butRun_Click");
				},text => DialogResult.OK);
				StringAssert.Contains(listMessages.Last(),message,"\""+amount+"\" \""+date+"\": "+string.Join(" | ",listMessages));
			}
		}

		///<summary>A blank amount was rounded to 0.00 before the window looked whether it is blank: with a blank minimum the late charges could be 0.00.</summary>
		[TestMethod]
		public void LateCharges_WithABlankAmount_DoNotStart() {
			foreach(string control in new[] { "textExcludeLessThan","textMinCharge","textMaxCharge","" }) {
				bool hasErrors=false;
				List<string> listMessages=LedgerWindowRig.Run(() => {
					using FormLateCharges formLateCharges=new FormLateCharges();
					OpenPmsDental.UI.ListBox listBox=LedgerWindowRig.Get<OpenPmsDental.UI.ListBox>(formLateCharges,"listBillType");
					listBox.Items.Add("Example type");
					listBox.SetSelected(0);
					foreach((string name,string text) in new[] { ("textDateNewCharges",DateTime.Today.ToShortDateString()),("textExcludeLessThan","1"),("textMinCharge","1"),("textMaxCharge","5"),
						("textDateRangeEnd","0"),("textDateRangeStart","30") })
					{
						SetText(formLateCharges,name,name==control ? "" : text);
					}
					hasErrors=(bool)LedgerWindowRig.Call(formLateCharges,"HasErrors")!;
				});
				Assert.AreEqual(control!="",hasErrors,control+": "+string.Join(" | ",listMessages));
				Assert.AreEqual(control!="",listMessages.Any(x => x.Contains("must be filled out")),control+": "+string.Join(" | ",listMessages));
			}
		}

		///<summary>With a mistyped date in the filter every charge was in the list, and Send charged also the cards that the date was to keep out.</summary>
		[TestMethod]
		public void RecurringCharges_WithAMistypedDateFilter_AreNotSent() {
			List<string> listMessages=Press(() => new FormCreditRecurringCharges(),"butSend_Click",("textDate","13/45/2026"));
			Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[0],"'Date Filter'");
		}

		///<summary>Calculate with a mistyped number put the stored amount back into the Charge Amount, without a word.</summary>
		[TestMethod]
		public void RepeatingCharge_Calculate_TakesNoMistypedNumber() {
			Patient patient=BPayDb.CreatePatient("Calculate");
			foreach((string total,string number,string expected) in new[] { ("100","1O","25.00"),("1OO","10","25.00"),("100","4","25.00"),("120","4","30.00") }) {
				List<string> listMessages=LedgerWindowRig.Run(() => {
					using FormRepeatChargeEdit formRepeatChargeEdit=new FormRepeatChargeEdit(new RepeatCharge { PatNum=patient.PatNum,ProcCode="BP0001",ChargeAmt=10,DateStart=DateTime.Today });
					SetText(formRepeatChargeEdit,"textChargeAmt","25.00");
					SetText(formRepeatChargeEdit,"textTotalAmount",total);
					SetText(formRepeatChargeEdit,"textNumOfCharges",number);
					LedgerWindowRig.Call(formRepeatChargeEdit,"butCalculate_Click");
					Assert.AreEqual(expected,LedgerWindowRig.Get<Control>(formRepeatChargeEdit,"textChargeAmt").Text,total+" / "+number);
				});
				Assert.AreEqual(total.Contains('O') || number.Contains('O') ? 1 : 0,listMessages.Count,string.Join(" | ",listMessages));
			}
		}

		///<summary>The charges of a run in locked time stay, whoever asks to undo them; those of an open day are deleted.</summary>
		[TestMethod]
		public void Undo_OfARunInLockedTime_IsRefused() {
			long adjType=Defs.GetPositiveAdjTypes()[0].DefNum;
			PrefName[] arrayPrefNames={ PrefName.FinanceChargeAdjustmentType,PrefName.LateChargeAdjustmentType };
			List<string> listOld=arrayPrefNames.Select(x => PrefC.GetString(x)).ToList();
			foreach(PrefName prefName in arrayPrefNames) {
				Prefs.UpdateLong(prefName,adjType);
			}
			Cache.Refresh(InvalidType.Prefs);
			try {
				Patient patient=BPayDb.CreatePatient("Undo");
				Adjustment adjustment=AdjustmentT.MakeAdjustment(patient.PatNum,5,adjDate:_dateLocked,adjType:adjType,provNum:patient.PriProv);
				foreach(bool isLate in new[] { false,true }) {
					List<string> listMessages=Press(() => isLate ? (Form)new FormLateCharges() : new FormFinanceCharges(),"butUndo_Click",("textDateUndo",_dateLocked.ToShortDateString()));
					Assert.AreEqual(1,Adjustments.Refresh(patient.PatNum).Count(x => x.AdjNum==adjustment.AdjNum),(isLate ? "Late\n" : "Finance\n")+string.Join("\n",listMessages));
					AssertLocked(listMessages);
				}
				Adjustments.UndoFinanceOrBillingCharges(_dateLocked,false);
				Assert.AreEqual(0,Adjustments.Refresh(patient.PatNum).Count(x => x.AdjNum==adjustment.AdjNum),"What the button would have deleted.");
			}
			finally {
				for(int i=0;i<arrayPrefNames.Length;i++) {
					Prefs.UpdateString(arrayPrefNames[i],listOld[i]);
				}
				Cache.Refresh(InvalidType.Prefs);
			}
		}

		///<summary>A repeating charge's note may say anything about a patient: the log has that there is one, not its text.</summary>
		[TestMethod]
		public void RepeatingCharge_TheLogHasNoNoteText() {
			Patient patient=BPayDb.CreatePatient("Repeat");
			RepeatCharge repeatCharge=new RepeatCharge { PatNum=patient.PatNum,ProcCode="BP0001",ChargeAmt=10,DateStart=DateTime.Today,Note="Example note about the family",IsEnabled=true };
			RepeatCharges.Insert(repeatCharge);
			RepeatCharge repeatChargeChanged=repeatCharge.Copy();
			repeatChargeChanged.Note="Another example note";
			RepeatCharges.InsertRepeatChargeChangeSecurityLogEntry(repeatCharge,EnumPermType.RepeatChargeCreate,patient);
			RepeatCharges.InsertRepeatChargeChangeSecurityLogEntry(repeatCharge,EnumPermType.RepeatChargeUpdate,patient,repeatChargeChanged,newPat:patient);
			RepeatCharges.InsertRepeatChargeChangeSecurityLogEntry(repeatCharge,EnumPermType.RepeatChargeDelete,patient);
			repeatCharge.Note="";
			RepeatCharges.InsertRepeatChargeChangeSecurityLogEntry(repeatCharge,EnumPermType.RepeatChargeDelete,patient);
			List<string> listTexts=DataCore.GetTable("SELECT LogText FROM securitylog WHERE PatNum="+POut.Long(patient.PatNum)+" AND PermType IN("+POut.Int((int)EnumPermType.RepeatChargeCreate)+","
				+POut.Int((int)EnumPermType.RepeatChargeUpdate)+","+POut.Int((int)EnumPermType.RepeatChargeDelete)+") ORDER BY SecurityLogNum").Select().Select(x => x["LogText"].ToString()!).ToList();
			Assert.AreEqual(4,listTexts.Count);
			Assert.IsFalse(listTexts.Any(x => x.Contains("xample note")),string.Join("\n",listTexts));
			CollectionAssert.AreEqual(new[] { true,false,true,false },listTexts.Select(x => x.Contains("Has a note\r\n")).ToArray(),string.Join("\n",listTexts));
			StringAssert.Contains(listTexts[1],"Note Edited");
			StringAssert.Contains(listTexts[3],"No note\r\n");
		}
	}
}
