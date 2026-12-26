// The tests' own window driver: a window that nothing closes fails its test and is taken away, so that the tests after it run.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BPAYTests {
	[TestClass]
	public class LedgerWindowRigTests {
		[TestMethod]
		public void Run_AWindowThatDoesNotClose_FailsWithItsName_AndIsGone() {
			bool isUnitTestWas=ODBuild.IsUnitTest;
			AssertFailedException assertFailedException=Assert.ThrowsExactly<AssertFailedException>(() => LedgerWindowRig.Run(() => {
				using FormStays formStays=new FormStays { ShowInTaskbar=false,Opacity=0 };
				formStays.ShowDialog();
			},timeSpanLimit:TimeSpan.FromSeconds(2)));
			StringAssert.Contains(assertFailedException.Message,nameof(FormStays));
			Assert.IsFalse(assertFailedException.Message.Contains("could not be closed"),assertFailedException.Message);
			Assert.IsFalse(Application.OpenForms.Cast<Form>().Any(x => x is FormStays));
			Assert.AreEqual(isUnitTestWas,ODBuild.IsUnitTest);
			Assert.AreEqual(0,LedgerWindowRig.Run(() => { }).Count,"The next one runs.");
		}

		private sealed class FormStays:Form {
			protected override void OnFormClosing(FormClosingEventArgs e) {
				e.Cancel=true;
			}
		}
	}
}
