// HALF-FILLED: CDS Triggers records as it closes how many triggers there are. When they could not be read as it opened, its closing failed. Synthetic data only, no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class CdsTriggersClosingTests {
		[TestMethod]
		[Timeout(120000)]
		public void ClosedWithoutItsTriggers_RecordsNothing() {
			using TasksKit tasksKit=new TasksKit();
			ApiSendAsyncTests.RunInWindow(form => {
				using FormCdsTriggers formCdsTriggers=new FormCdsTriggers();
				MethodInfo methodInfo=typeof(FormCdsTriggers).GetMethod("FormEhrTriggers_FormClosing",BindingFlags.Instance|BindingFlags.NonPublic)!;
				methodInfo.Invoke(formCdsTriggers,new object?[] { null,new FormClosingEventArgs(CloseReason.UserClosing,false) });
				return Task.CompletedTask;
			});
			Assert.AreEqual(0,tasksKit.Server.GetRequests().Count(x => x.Method!="GET"));
			Assert.HasCount(0,tasksKit.ListShown);
		}
	}
}
