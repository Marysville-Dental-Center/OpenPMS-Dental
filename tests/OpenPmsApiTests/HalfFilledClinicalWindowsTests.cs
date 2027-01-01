// HALF-FILLED: windows of the medical history ask for a code's name before they show what is stored. With the server away in that moment their boxes stood there empty, and Save, once the server was
// back, stored them so. Now they say so and close. Synthetic data only, no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using BPROCTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class HalfFilledClinicalWindowsTests {
		private TasksKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new TasksKit();
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Clinical;
			_kit.Server.FuncRaw=x => new FakeRawAnswer { Status=503,ContentType="application/problem+json",
				Body=System.Text.Encoding.UTF8.GetBytes("{\"type\":\"about:blank\",\"title\":\"The database cannot be reached\",\"status\":503}") };
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			_kit.Dispose();
		}

		[TestMethod]
		[Timeout(120000)]
		public void TheMedicationOfAPatient_SaysSo_AndCloses() {
			OpenWithTheServerAway(() => new FormMedPat { MedicationPatCur=new B.MedicationPat { MedicationPatNum=3,PatNum=5,MedDescript="Sample",RxCui=777,PatNote="The note",
				DateStart=new DateTime(2026,1,2),DateStop=new DateTime(2026,2,3) } });
		}

		[TestMethod]
		[Timeout(120000)]
		public void TheAllergyOfAPatient_SaysSo_AndCloses() {
			OpenWithTheServerAway(() => new FormAllergyEdit { AllergyCur=new B.Allergy { AllergyNum=4,PatNum=5,AllergyDefNum=6,Reaction="Rash",StatusIsActive=true,
				DateAdverseReaction=new DateTime(2026,1,5) } });
		}

		[TestMethod]
		[Timeout(120000)]
		public void TheProblemOfAPatient_SaysSo_AndCloses() {
			B.DiseaseDefs.FillCacheFromTable(B.Crud.DiseaseDefCrud.ListToTable(new List<B.DiseaseDef> { new B.DiseaseDef { DiseaseDefNum=8,DiseaseName="Sample problem",SnomedCode="123",ICD9Code="",
				Icd10Code="" } },"DiseaseDef"));
			try {
				WindowRig.Run(() => {
					FrmDiseaseEdit frmDiseaseEdit=new FrmDiseaseEdit(new B.Disease { DiseaseNum=7,PatNum=5,DiseaseDefNum=8,PatNote="The note",SnomedProblemType="55607006" });
					WindowRig.Call(frmDiseaseEdit,"FrmDiseaseEdit_Load");
					Assert.IsFalse(frmDiseaseEdit.IsDialogOK);
				});
				AssertSaidAndNothingSent();
			}
			finally {
				B.DiseaseDefs.ClearCache();
			}
		}

		///<summary>A problem of the list of definitions that is hidden stays hidden.</summary>
		[TestMethod]
		[Timeout(120000)]
		public void TheDefinitionOfAProblem_SaysSo_AndCloses() {
			B.DiseaseDef diseaseDef=new B.DiseaseDef { DiseaseDefNum=8,DiseaseName="Sample problem",ICD9Code="",Icd10Code="J45",SnomedCode="123",IsHidden=true };
			OpenWithTheServerAway(() => new FormDiseaseDefEdit(diseaseDef));
			Assert.IsTrue(diseaseDef.IsHidden);
		}

		///<summary>The windows of a child and of a child's parent: with nothing read, Save can't be pressed, whatever the read failed of. Here there is neither a database nor an address of the API.</summary>
		[TestMethod]
		[Timeout(120000)]
		public void AChild_AndItsParent_CannotBeSavedHalfFilled() {
			WindowRig.Run(() => {
				FrmChildEdit frmChildEdit=new FrmChildEdit { ChildCur=new B.Child { ChildNum=3,FName="Sam",LName="Sample",ChildRoomNumPrimary=4,BadgeId="77",Notes="The note" } };
				AssertNotSaved(frmChildEdit,"FrmChildEdit_Load");
				Assert.AreEqual("The note",frmChildEdit.ChildCur.Notes);
				FrmChildParentLinkEdit frmChildParentLinkEdit=new FrmChildParentLinkEdit {
					ChildParentLinkCur=new B.ChildParentLink { ChildParentLinkNum=5,ChildNum=3,ChildParentNum=6,Relationship="Aunt" } };
				AssertNotSaved(frmChildParentLinkEdit,"FrmChildParentLinkEdit_Load");
				Assert.AreEqual("Aunt",frmChildParentLinkEdit.ChildParentLinkCur.Relationship);
			});
		}

		private static void AssertNotSaved(FrmODBase frmODBase,string load) {
			try {
				WindowRig.Call(frmODBase,load);
			}
			catch(System.Reflection.TargetInvocationException) {//no answer of the API: the program's own message for what was not expected
			}
			Assert.IsFalse(frmODBase.IsDialogOK);
			Assert.IsFalse(WindowRig.Get<WpfControls.UI.Button>(frmODBase,"butSave").IsEnabled,load);
		}

		private void OpenWithTheServerAway(Func<Form> funcMake) {
			ApiSendAsyncTests.RunInWindow(form => {
				CultureInfo.CurrentCulture=new CultureInfo("en-US");//elsewhere no name of a drug is asked for
				using Form formShown=funcMake();
				formShown.ShowInTaskbar=false;
				Assert.AreEqual(DialogResult.Cancel,formShown.ShowDialog(form));
				return Task.CompletedTask;
			});
			AssertSaidAndNothingSent();
		}

		private void AssertSaidAndNothingSent() {
			Assert.AreEqual("This could not be read. Please try again.",string.Join(" | ",_kit.ListShown));
			Assert.AreNotEqual(0,_kit.Server.GetRequests().Count,"It asked.");
			Assert.AreEqual(0,_kit.Server.GetRequests().Count(x => x.Method!="GET"));
		}
	}
}
