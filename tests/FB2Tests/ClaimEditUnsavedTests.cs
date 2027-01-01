// Edit Claim beside the program: a patient change asks to save what a person typed, and asks nothing where nobody did (docs/specs/fb2d-windows-beside-the-program.md, rule 5);
// and History leaves what is typed. On the scratch database (Fb2Db). Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using BPROCTests;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;

namespace FB2Tests {
	[TestClass]
	public class ClaimEditUnsavedTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private bool _isUnitTestBefore;

		[TestInitialize]
		public void Init() {
			Fb2Db.Begin();
			_isUnitTestBefore=ODBuild.IsUnitTest;
			ODBuild.IsUnitTest=false;//the real message boxes
		}

		[TestCleanup]
		public void Cleanup() {
			ODBuild.IsUnitTest=_isUnitTestBefore;
			FormOpenDental.PatNumCur=0;
		}

		#region Helpers
		///<summary>The claim's window with a new claim, closed again at the end. A message is answered with its first button; another window with Save.</summary>
		private static void Run(Action<FormClaimEdit,Claim> action) {
			ClaimEditReadOnlyTests.ClaimSample claimSample=ClaimEditReadOnlyTests.NewClaim();
			Fb2Db.LogInWith(ClaimEditReadOnlyTests.ArrayPerms);
			WindowRig.Run(() => {
				FormClaimEdit formClaimEdit=ClaimEditReadOnlyTests.Open(claimSample);
				try {
					action(formClaimEdit,claimSample.Claim);
				}
				finally {
					ClaimEditReadOnlyTests.CloseQuietly(formClaimEdit);
				}
			},form => {
				if(form is FormUiMessageBox) {
					form.Controls.OfType<System.Windows.Forms.Button>().First().PerformClick();
					return true;
				}
				MethodInfo? methodInfo=form.GetType().GetMethod("butSave_Click",FLAGS);
				if(methodInfo==null) {
					return false;
				}
				form.BeginInvoke(() => methodInfo.Invoke(form,new object?[] { null,EventArgs.Empty }));
				return true;
			});
		}

		///<summary>As a person types: the box has the cursor.</summary>
		private static void Type(FormClaimEdit formClaimEdit,string nameBox,string text) {
			TextBoxBase textBoxBase=WindowRig.Get<TextBoxBase>(formClaimEdit,nameBox);
			Assert.IsTrue(textBoxBase.Focus(),nameBox);
			textBoxBase.Text=text;
		}
		#endregion Helpers

		[TestMethod]
		[DataRow("textNote")]
		[DataRow("textReasonUnder")]
		[DataRow("textDateSent")]
		public void WhatIsTyped_IsAskedAbout_UntilItIsTakenBack(string nameBox) {
			Run((formClaimEdit,claim) => {
				Assert.IsFalse(formClaimEdit.HasUnsavedChanges(),"As it opened.");
				string before=WindowRig.Get<TextBoxBase>(formClaimEdit,nameBox).Text;
				Type(formClaimEdit,nameBox,nameBox=="textDateSent" ? "9/1/2026" : "Sample text");
				Assert.IsTrue(formClaimEdit.HasUnsavedChanges());
				Type(formClaimEdit,nameBox,before);
				Assert.IsFalse(formClaimEdit.HasUnsavedChanges(),"As it was.");
			});
		}

		[TestMethod]
		public void WhatIsSaved_IsNotAskedAbout() {
			Run((formClaimEdit,claim) => {
				Type(formClaimEdit,"textNote","Sample text");
				formClaimEdit.GetType().GetMethod("UpdateClaim",FLAGS)!.Invoke(formClaimEdit,null);//as Preview, Print and Send do first
				Assert.AreEqual("Sample text",Claims.GetClaim(claim.ClaimNum).ClaimNote);
				Assert.IsFalse(formClaimEdit.HasUnsavedChanges());
				Type(formClaimEdit,"textNote","Another text");
				Assert.IsTrue(formClaimEdit.HasUnsavedChanges());
			});
		}

		///<summary>By Procedure stores the payment, and sets the status and the date in the window by itself.</summary>
		[TestMethod]
		public void APaymentByProcedure_AsksNothing() {
			Run((formClaimEdit,claim) => {
				WindowRig.Call(formClaimEdit,"butPayProc_Click");
				Assert.IsTrue(ClaimProcs.RefreshForClaim(claim.ClaimNum).All(x => x.Status==ClaimProcStatus.Received),"The payment is stored.");
				Assert.AreNotEqual("",WindowRig.Get<TextBoxBase>(formClaimEdit,"textDateRec").Text);
				Assert.IsFalse(formClaimEdit.HasUnsavedChanges());
			});
		}

		[TestMethod]
		public void AClaimProcedureSavedInItsOwnWindow_AsksNothing() {
			Run((formClaimEdit,claim) => {
				typeof(FormClaimEdit).GetField("_hasDoubleClickWarningAlreadyBeenDisplayed",FLAGS)!.SetValue(formClaimEdit,true);
				typeof(FormClaimEdit).GetMethod("gridProc_CellDoubleClick",FLAGS)!.Invoke(formClaimEdit,new object?[] { null,new ODGridClickEventArgs(0,0,MouseButtons.Left) });
				Assert.IsFalse(formClaimEdit.HasUnsavedChanges());
			});
		}

		///<summary>What the window sets by itself, and a claim that it fills again.</summary>
		[TestMethod]
		public void WhatTheWindowFillsIn_AsksNothing() {
			Run((formClaimEdit,claim) => {
				WindowRig.Get<System.Windows.Forms.Control>(formClaimEdit,"butSave").Focus();
				WindowRig.Get<TextBoxBase>(formClaimEdit,"textDateRec").Text=DateTime.Today.ToShortDateString();
				OpenPmsDental.UI.ComboBox comboBox=WindowRig.Get<OpenPmsDental.UI.ComboBox>(formClaimEdit,"comboClaimStatus");
				comboBox.SelectedIndex=comboBox.Items.Count-1;
				Assert.IsFalse(formClaimEdit.HasUnsavedChanges());
				formClaimEdit.FillForm();
				Assert.IsFalse(formClaimEdit.HasUnsavedChanges());
			});
		}

		///<summary>The window that History opens was closed, and the claim was filled again: the note typed before was gone without a word.</summary>
		[TestMethod]
		public void History_LeavesWhatIsTyped() {
			Run((formClaimEdit,claim) => {
				Etranss.Insert(new Etrans { Etype=EtransType.ClaimSent,ClaimNum=claim.ClaimNum,PatNum=claim.PatNum,DateTimeTrans=DateTime.Now,Note="",AckCode="" });
				Type(formClaimEdit,"textNote","Sample text");
				WindowRig.Call(formClaimEdit,"butHistory_Click");
				Assert.AreEqual("Sample text",WindowRig.Get<TextBoxBase>(formClaimEdit,"textNote").Text);
				Assert.IsTrue(formClaimEdit.HasUnsavedChanges());
			});
		}
	}
}
