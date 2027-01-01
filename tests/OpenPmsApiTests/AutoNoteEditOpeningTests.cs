// HALF-FILLED: Edit Auto Note asks for the procedure codes before it shows the note's text. With the server away in that moment the box stood there empty, and Save, once the server was back, stored it so.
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
	public class AutoNoteEditOpeningTests {
		private TasksKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new TasksKit();
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.SetupLists;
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
				using Form formShown=new FormAutoNoteEdit { AutoNoteCur=new B.AutoNote { AutoNoteNum=3,AutoNoteName="Sample",MainText="The text of the note" } };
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
