// How a side's windows are worked in (WindowThread). No database and no service.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace ApiTrialTests {
	[TestClass]
	[DoNotParallelize]
	public class WindowThreadTests {
		private static TrialContext _trialContext=new TrialContext();
		///<summary>One for all, as a side has: it answers every window of the process, so a second one would answer the first one's.</summary>
		private static readonly WindowThread _windowThread=new WindowThread(() => _trialContext);

		///<summary>A line of the Audit Trail has the short date of the program, not that of en-US, in the windows, in a thread beside them, and in what the service is told at the sign-in.</summary>
		[TestMethod]
		public void ASide_HasTheShortDateOfTheProgram() {
			Assert.AreEqual("01/01/0001",_windowThread.Run(() => DateTime.MinValue.ToShortDateString()));
			Assert.AreEqual("MM/dd/yyyy",_windowThread.Run(() => ApiLogFormats.Make(CultureInfo.CurrentCulture).ShortDate));
			string text="";
			Thread thread=new Thread(() => text=DateTime.MinValue.ToShortDateString());
			thread.Start();
			thread.Join();
			Assert.AreEqual("01/01/0001",text);
		}

		///<summary>What it holds is half of a row: neither the action's Save nor the answer to a question as it closes may write it.</summary>
		[TestMethod]
		public void AWindowThatDidNotLoad_IsNotSaved() {
			TrialContext trialContext=new TrialContext();
			trialContext.Windows[nameof(FormMadeUp)]=form => ((FormMadeUp)form).Save();
			trialContext.Answers["Save the changes?"]=DialogResult.Yes;
			using FormMadeUp formMadeUp=new FormMadeUp { IsLoadBroken=true };
			DialogResult dialogResult=Show(trialContext,formMadeUp);
			Assert.IsFalse(formMadeUp.IsSaved,string.Join("\n",trialContext.Said));
			Assert.AreEqual(DialogResult.No,formMadeUp.Answer,string.Join("\n",trialContext.Said));
			Assert.AreEqual(DialogResult.Cancel,dialogResult);
			StringAssert.Contains(trialContext.Said[0],"No such row.");
			Assert.IsTrue(trialContext.Said.Any(x => x.StartsWith(SideHost.FAILED+"a window that did not load: "+nameof(FormMadeUp),StringComparison.Ordinal)));
		}

		[TestMethod]
		public void AWindowThatLoaded_IsSaved() {
			TrialContext trialContext=new TrialContext();
			trialContext.Windows[nameof(FormMadeUp)]=form => ((FormMadeUp)form).Save();
			using FormMadeUp formMadeUp=new FormMadeUp();
			Assert.AreEqual(DialogResult.OK,Show(trialContext,formMadeUp));
			Assert.IsTrue(formMadeUp.IsSaved);
			Assert.AreEqual("Window: "+nameof(FormMadeUp),string.Join("\n",trialContext.Said));
		}

		///<summary>The window behind it did load, and its own click goes on.</summary>
		[TestMethod]
		public void AWindowThatDidNotLoad_IsNotTheOneBehindIt() {
			TrialContext trialContext=new TrialContext();
			using FormMadeUpInside formMadeUpInside=new FormMadeUpInside { IsLoadBroken=true };
			trialContext.Windows[nameof(FormMadeUpInside)]=form => ((FormMadeUp)form).Save();
			trialContext.Windows[nameof(FormMadeUp)]=form => {
				formMadeUpInside.ShowDialog(form);
				((FormMadeUp)form).Save();
			};
			using FormMadeUp formMadeUp=new FormMadeUp();
			Assert.AreEqual(DialogResult.OK,Show(trialContext,formMadeUp));
			Assert.IsTrue(formMadeUp.IsSaved);
			Assert.IsFalse(formMadeUpInside.IsSaved);
			Assert.AreEqual(1,trialContext.Said.Count(x => x.Contains("did not load")),string.Join("\n",trialContext.Said));
		}

		///<summary>The program shows it on the progress window's own thread, and the thread of the windows waits for the answer: pasting a schedule on a holiday stood until the time was up.</summary>
		[TestMethod]
		public void AMessageOverAProgressWindow_IsAnswered() {
			TrialContext trialContext=new TrialContext();
			_trialContext=trialContext;
			DialogResult dialogResult=DialogResult.None;
			bool isOnOtherThread=false;
			Thread thread=new Thread(() => _windowThread.Run(() => {
#pragma warning disable CS0618 // the windows that show a message this way use it
				Action actionClose=ODProgress.Show();
#pragma warning restore CS0618
				try {
					FormProgressBase formProgressBase=ODProgress.FormProgressActive;
					isOnOtherThread=formProgressBase.InvokeRequired;
					formProgressBase.Invoke(() => dialogResult=formProgressBase.MsgBoxShow("1 holidays exist."));//as ODMessageBox does it, whatever window of the computer is in front
				}
				finally {
					actionClose();
				}
				return true;
			}));
			thread.IsBackground=true;
			thread.Start();
			bool isAnswered=thread.Join(TimeSpan.FromSeconds(20));
			if(!isAnswered) {//so that the other tests have their thread again
				FormUiMessageBox formUiMessageBox=Application.OpenForms.Cast<Form>().OfType<FormUiMessageBox>().Last();
				formUiMessageBox.Invoke(() => formUiMessageBox.Close());
				thread.Join(TimeSpan.FromSeconds(20));
			}
			Assert.IsTrue(isAnswered,"Nobody answered.");
			Assert.IsTrue(isOnOtherThread);
			Assert.AreEqual(DialogResult.OK,dialogResult);
			Assert.AreEqual("Message [OK]: 1 holidays exist. -> OK",string.Join("\n",trialContext.Said));
		}

		///<summary>The program keeps a click in the account until the aging in the background has ended: it would come after the action's end.</summary>
		[TestMethod]
		public void AClickInTheAccount_WaitsForItsAging_BeforeAndAfter() {
			_windowThread.Run(() => {
				using AccountMadeUp accountMadeUp=new AccountMadeUp();
				accountMadeUp.StartAging();
				WindowParts.Press(accountMadeUp,nameof(AccountMadeUp.butLook_Click));
				Assert.IsTrue(accountMadeUp.WasAged,"Before the click.");
				Assert.IsTrue(accountMadeUp.IsAged(),"What the click started.");
				return DialogResult.OK;
			});
		}

		///<summary>A form that is still referred to keeps the font handles of its controls, also after Dispose: a long run would reach the 10,000 handles a process may have.</summary>
		[TestMethod]
		public void AWindowThatHadItsAnswer_IsNotKept() {
			WeakReference weakReference=ShowAndDispose();
			ShowAndDispose();//Windows Forms itself may refer to the last one
			for(int i=0;i<20 && weakReference.IsAlive;i++) {
				Thread.Sleep(20);
				GC.Collect();
				GC.WaitForPendingFinalizers();
			}
			Assert.IsFalse(weakReference.IsAlive);
		}

		[MethodImpl(MethodImplOptions.NoInlining)]
		private static WeakReference ShowAndDispose() {
			TrialContext trialContext=new TrialContext();
			trialContext.Windows[nameof(FormMadeUp)]=form => ((FormMadeUp)form).Save();
			using FormMadeUp formMadeUp=new FormMadeUp();
			Show(trialContext,formMadeUp);
			return new WeakReference(formMadeUp);
		}

		private static DialogResult Show(TrialContext trialContext,Form form) {
			_trialContext=trialContext;
			return _windowThread.Run(() => form.ShowDialog());
		}

		private sealed class AccountMadeUp:ControlAccount {
			private readonly AccountAgingAfterShow _accountAging=new AccountAgingAfterShow(guarantorNum => {
				Thread.Sleep(300);
				return null;
			});

			public bool WasAged { get; private set; }

			public AccountMadeUp() {
				WindowParts.Set(this,"_accountAgingAfterShow",_accountAging);
			}

			public void StartAging() {
				_accountAging.Start(1);
			}

			public bool IsAged() {
				return _accountAging.GetPendingAsync().IsCompleted;
			}

			public void butLook_Click(object? sender,EventArgs e) {
				WasAged=IsAged();
				StartAging();
			}
		}

		private class FormMadeUp:Form {
			public bool IsLoadBroken { get; set; }
			public bool IsSaved { get; private set; }
			///<summary>To the question it asks as it closes without a save.</summary>
			public DialogResult Answer { get; private set; }

			public void Save() {
				IsSaved=true;
				DialogResult=DialogResult.OK;
			}

			protected override void OnLoad(EventArgs e) {
				base.OnLoad(e);
				if(IsLoadBroken) {
					throw new InvalidOperationException("No such row.");
				}
			}

			protected override void OnFormClosing(FormClosingEventArgs e) {
				if(!IsSaved) {
					Answer=UiMessageBox.Show("Save the changes?","",MessageBoxButtons.YesNoCancel);
				}
				base.OnFormClosing(e);
			}
		}

		private sealed class FormMadeUpInside:FormMadeUp {
		}
	}
}
