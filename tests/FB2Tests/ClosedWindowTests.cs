// A window that is closed must not stay in memory: it would keep its drawing handles (a process may have 10,000) and go on answering events until the program ends. Each window
// is opened as the program opens it, on the scratch database (Fb2Db), closed, and must be gone after a collection. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;

namespace FB2Tests {
	[TestClass]
	public class ClosedWindowTests {
		private bool _isUnitTestBefore;

		[TestInitialize]
		public void Init() {
			Fb2Db.Begin();
			_isUnitTestBefore=ODBuild.IsUnitTest;
			ODBuild.IsUnitTest=true;
		}

		[TestCleanup]
		public void Cleanup() {
			ODBuild.IsUnitTest=_isUnitTestBefore;
		}

		[TestMethod]
		public void TheTasksWindow_IsGoneWhenItIsClosed() {
			StaRunner.Run(() => AssertGone(() => Close(Open(new FormTasks())),"Tasks"));
		}

		private static Form Open(Form form) {
			form.StartPosition=FormStartPosition.Manual;
			form.Location=new Point(-6000,0);
			form.ShowInTaskbar=false;
			form.Show();
			Application.DoEvents();
			return form;
		}

		private static WeakReference Close(Form form) {
			form.Close();
			return new WeakReference(form);
		}

		///<summary>The window is opened and closed in a method of its own, so that no variable here refers to it. Windows' own messages to it are handled first; what they hold ends with them.</summary>
		private static void AssertGone(Func<WeakReference> funcOpenAndClose,string name) {
			OpenAndClose(funcOpenAndClose);//the first of its kind: what is made once and kept, such as WPF's own focus, may refer to it
			WeakReference weakReference=OpenAndClose(funcOpenAndClose);
			OpenAndClose(funcOpenAndClose);
			for(int i=0;i<20 && weakReference.IsAlive;i++) {
				Application.DoEvents();
				Thread.Sleep(20);
				GC.Collect();
				GC.WaitForPendingFinalizers();
			}
			Assert.IsFalse(weakReference.IsAlive,name+": the closed window is still in memory.");
		}

		[MethodImpl(MethodImplOptions.NoInlining)]
		private static WeakReference OpenAndClose(Func<WeakReference> funcOpenAndClose) {
			return funcOpenAndClose();
		}
	}
}
