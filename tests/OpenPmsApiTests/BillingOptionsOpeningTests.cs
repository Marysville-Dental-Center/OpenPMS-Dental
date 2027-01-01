// HALF-FILLED: Billing Options reads the insurance filing codes before it sets its filters. With the server away in that moment the window stood there with no filter set, and Create, once the server was back,
// would have made the statements of everybody. No database: the lists come from a stand-in. Synthetic data only.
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
	public class BillingOptionsOpeningTests {
		private TasksKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			ListsStandIn.KeepCaches();
			_kit=new TasksKit();
			TasksKit.FillDefs(new B.Def { DefNum=1,Category=B.DefCat.BillingTypes,ItemName="Standard" });
			ListsStandIn listsStandIn=new ListsStandIn();
			listsStandIn.Add(nameof(B.InsFilingCodes),false,"insfilingcode.*");
			listsStandIn.Add(nameof(B.ClinicPrefs),false,"clinicpref.*");
			listsStandIn.FuncAnswer=x => x.Lists.Any(y => y.Name==nameof(B.InsFilingCodes)) ? throw new ApiException("getReferenceData",503,"","","The database cannot be reached") : x;
			ApiLists.ListsOverride=new ListsInMemory(listsStandIn,() => null);
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.ReferenceData;
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			ApiLists.ListsOverride=null;
			_kit.Dispose();
			ListsStandIn.RestoreCaches();
		}

		[TestMethod]
		[Timeout(120000)]
		public void OpenedWithTheServerAway_SaysSo_AndCloses() {
			ApiSendAsyncTests.RunInWindow(form => {
				using FormBillingOptions formBillingOptions=new FormBillingOptions { ShowInTaskbar=false };
				Assert.AreEqual(DialogResult.Cancel,formBillingOptions.ShowDialog(form));
				return Task.CompletedTask;
			});
			Assert.AreEqual("This could not be read. Please try again.",string.Join(" | ",_kit.ListShown));
			Assert.AreEqual(0,_kit.Server.GetRequests().Count(x => x.Method!="GET"));
		}
	}
}
