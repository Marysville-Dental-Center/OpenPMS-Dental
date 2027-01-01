// HALF-FILLED: Edit EHR Measure Event and Edit Lab Panel read the patient before they show the row. With the server away in that moment the boxes stood there empty, and Save, once the server was back, stored
// them so.
// Synthetic data only, no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class EhrRowsOpeningTests {
		private TasksKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new TasksKit();
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Patients;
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
		[DataRow(true)]
		[DataRow(false)]
		public void OpenedWithTheServerAway_SaysSo_AndCloses(bool isPanel) {
			ApiSendAsyncTests.RunInWindow(form => {
				using Form formShown=isPanel ? (Form)new FormEhrLabPanelEdit { PanelCur=new B.LabPanel { LabPanelNum=3,PatNum=5,ServiceName="Sample" } }
					: new FormEhrMeasureEventEdit(new B.EhrMeasureEvent { EhrMeasureEventNum=3,PatNum=5,DateTEvent=new DateTime(2026,12,1),MoreInfo="Sample" });
				formShown.ShowInTaskbar=false;
				Assert.AreEqual(DialogResult.Cancel,formShown.ShowDialog(form));
				return Task.CompletedTask;
			});
			Assert.AreEqual("This could not be read. Please try again.",string.Join(" | ",_kit.ListShown));
			Assert.AreNotEqual(0,_kit.Server.GetRequests().Count,"It asked.");
			Assert.AreEqual(0,_kit.Server.GetRequests().Count(x => x.Method!="GET"));
		}
	}
}
