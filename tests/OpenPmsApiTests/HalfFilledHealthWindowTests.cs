// CLOSING-READS: windows of a patient's health record that ask the server while they are filled. When one of the questions gets no answer, the window says so and closes: left open half filled, its Save stored
// the boxes that were never filled as the user's choice. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class HalfFilledHealthWindowTests {
		private TasksKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new TasksKit();
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Patients || x==ApiArea.Clinical;
			_kit.Server.FuncRaw=x => new FakeRawAnswer { Status=503,ContentType="application/problem+json",
				Body=System.Text.Encoding.UTF8.GetBytes("{\"type\":\"about:blank\",\"title\":\"The database cannot be reached\",\"status\":503}") };
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			_kit.Dispose();
		}

		private static Form Make(string window) {
			return window switch {
				nameof(FormEhrLabOrderEdit2014) => new FormEhrLabOrderEdit2014 { IsNew=true,EhrLabCur=new B.EhrLab { PatNum=3 } },
				nameof(FormHL7MsgEdit) => new FormHL7MsgEdit { HL7MsgCur=new B.HL7Msg { HL7MsgNum=4,PatNum=3,MsgText="",Note="Sample note" } },
				nameof(FormEncounterEdit) => new FormEncounterEdit(new B.Encounter { EncounterNum=4,PatNum=3,Note="Sample note" }),
				_ => new FormReconcileMedication(new B.Patient { PatNum=3 }) { ListMedicationPatsNew=new List<B.MedicationPat>() },
			};
		}

		[TestMethod]
		[Timeout(120000)]
		[DataRow(nameof(FormEhrLabOrderEdit2014))]
		[DataRow(nameof(FormEncounterEdit))]
		[DataRow(nameof(FormHL7MsgEdit))]
		[DataRow(nameof(FormReconcileMedication))]
		public void OpenedWithTheServerAway_SaysSo_AndCloses_AndSavesNothing(string window) {
			ApiSendAsyncTests.RunInWindow(form => {
				using Form formShown=Make(window);
				formShown.ShowInTaskbar=false;
				Assert.AreEqual(DialogResult.Cancel,formShown.ShowDialog(form));
				return Task.CompletedTask;
			});
			Assert.AreEqual("This could not be read. Please try again.",string.Join(" | ",_kit.ListShown));
			Assert.IsFalse(_kit.Server.GetRequests().Any(x => x.Method!="GET"));
		}

		///<summary>The others have the same first line: what fills the window runs inside TryRead.</summary>
		[TestMethod]
		[DataRow("FormVitalsignEdit2014","FormVitalsignEdit2014_Load")]
		[DataRow("FormEhrLabOrderEdit2014","FormLabPanelEdit_Load")]
		[DataRow("FormEhrLabImageEdit","FormEhrLabeImageEdit_Load")]
		[DataRow("FormEhrNotPerformedEdit","FormEhrNotPerformedEdit_Load")]
		[DataRow("FormEhrAptObsEdit","FormEhrAptObsEdit_Load")]
		[DataRow("FormVaccineObsEdit","FormVaccineObsEdit_Load")]
		[DataRow("FormEncounterEdit","FormEncounters_Load")]
		[DataRow("FormHL7MsgEdit","FormHL7DefSegmentEdit_Load")]
		[DataRow("FormSupplyEdit","FormSupplyEdit_Load")]
		[DataRow("FormReconcileMedication","FormReconcileMedication_Load")]
		[DataRow("FormReconcileAllergy","FormReconcileAllergy_Load")]
		[DataRow("FormReconcileProblem","FormReconcileProblem_Load")]
		public void ItsLoad_FillsTheWindow_OrCloses(string window,string load) {
			string source=File.ReadAllText(Path.Combine(FrontDeskTests.FindRoot(),"OpenPmsDental","Forms",window+".cs")).Replace("\r\n","\n");
			int index=source.IndexOf(" void "+load+"(",System.StringComparison.Ordinal);
			Assert.IsTrue(index>0,load);
			string body=source.Substring(index,source.IndexOf("\n\t\t}",index,System.StringComparison.Ordinal)-index);
			StringAssert.Contains(body,"if(!TaskSideWindows.TryRead(this,FillWindow)) {");
			StringAssert.Contains(body,"DialogResult=DialogResult.Cancel;");
		}
	}
}
