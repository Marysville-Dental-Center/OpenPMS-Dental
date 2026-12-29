// A window that is closed must not stay in memory: it would keep its drawing handles (a process may have 10,000) and go on answering events until the program ends. Each window
// is opened as the program opens it, on the scratch database (Fb2Db), closed, and must be gone after a collection. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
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
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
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

		///<summary>These two are never shown at a practice, and their tables are not in its database, so they are not opened here: each follows the signals as its Load does, and its closing ends that.</summary>
		[TestMethod]
		public void TheWindowsOfDaycare_FollowNoSignalsWhenTheyAreClosed() {
			StaRunner.Run(() => {
				foreach(FrmODBase frmODBase in new FrmODBase[] { new FrmChildCareMap(),new FrmChildCheckIn() }) {
					string name=frmODBase.GetType().Name;
					GlobalFormOpenDental.EventProcessSignalODs+=(EventHandler<List<Signalod>>)Delegate.CreateDelegate(typeof(EventHandler<List<Signalod>>),frmODBase,"GlobalFormOpenDental_EventProcessSignalODs");
					Assert.IsTrue(IsFollowingSignals(frmODBase),name);
					((EventHandler)typeof(FrmODBase).GetField("FormClosed",FLAGS)!.GetValue(frmODBase)!).Invoke(frmODBase,EventArgs.Empty);
					Assert.IsFalse(IsFollowingSignals(frmODBase),name+": the closed window still follows the signals.");
				}
			});
		}

		private static bool IsFollowingSignals(FrmODBase frmODBase) {
			Delegate? handlers=(Delegate?)typeof(GlobalFormOpenDental).GetField("EventProcessSignalODs",BindingFlags.Static|BindingFlags.NonPublic)!.GetValue(null);
			return handlers!=null && handlers.GetInvocationList().Any(x => ReferenceEquals(x.Target,frmODBase));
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
