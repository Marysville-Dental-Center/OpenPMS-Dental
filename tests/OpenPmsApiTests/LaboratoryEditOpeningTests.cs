// HALF-FILLED: Edit Laboratory reads the turnaround times before it shows the lab slip. With the server away in that moment the window stood there without them, and Save ended the program.
// Synthetic data only, no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class LaboratoryEditOpeningTests {
		private TasksKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new TasksKit();
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Appointments;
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
		public void OpenedWithTheServerAway_SaysSo_AndCloses() {
			ApiSendAsyncTests.RunInWindow(form => {
				using Form formShown=new FormLaboratoryEdit { LaboratoryCur=new B.Laboratory { LaboratoryNum=3,Description="Sample Lab" } };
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
