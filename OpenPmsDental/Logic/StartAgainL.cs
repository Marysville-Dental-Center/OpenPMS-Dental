// RD-9 (docs/port-notes/READS-RD9.md, section 8): the start got no answer from the OpenPMS API. It can be asked again, and beside that button stands the copy of the schedule that this computer has for the Windows user who
// runs the program (docs/specs/schedule-copy.md, section 4): the log-on window, which offers it otherwise, does not come before the server answers.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using Task=System.Threading.Tasks.Task;

namespace OpenPmsDental {
	public static class StartAgainL {
		private const string CAPTION="Open PMS - Dental";
		private const string LAN="FormOpenDental";
		private static readonly TimeSpan _timeSpanBetweenLooks=TimeSpan.FromSeconds(15);

		///<summary>Tests only: answers in place of the message box: its text, and the words of its buttons when it offers the copy (Yes, No, Cancel), else null (Retry, Cancel).</summary>
		public static Func<string,string[]?,DialogResult>? FuncShowOverride { get; set; }

		public static string TextRetry => Lan.g(LAN,"Retry");
		public static string TextClose => Lan.g(LAN,"Close Open PMS");

		///<summary>The copy that the log-on window would offer, by the same rule; null for none. It reads a file: not on a window's thread. Never throws: the start says why it stopped, whatever is wrong with the copy.</summary>
		public static ScheduleCopy? FindCopy() {
			try {
				return ScheduleCopies.GetForLogOn();
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("Schedule copy: not offered at the start: "+ex.GetType().Name);
				return null;
			}
		}

		///<summary>Whether the start asks again. message: why it stopped. scheduleCopy: offered beside Retry as often as somebody wants to look; null: Retry and Cancel, as without one. False: the program ends.</summary>
		public static bool Ask(string message,ScheduleCopy? scheduleCopy) {
			if(scheduleCopy==null) {
				return (FuncShowOverride!=null ? FuncShowOverride(message,null) : MessageBox.Show(message,CAPTION,MessageBoxButtons.RetryCancel))==DialogResult.Retry;
			}
			string text=message+"\r\n\r\n"+Lan.g(LAN,"This computer has a copy of your schedule, for reading only.");
			while(true) {
				string[] arrayLabels={ TextRetry,ScheduleCopyTexts.GetButton(scheduleCopy.CopiedAt,AppointmentPeriodReads.GetNow()),TextClose };
				DialogResult dialogResult=FuncShowOverride!=null ? FuncShowOverride(text,arrayLabels)
					: UiMessageBox.ShowLabels(null,text,CAPTION,MessageBoxButtons.YesNoCancel,arrayLabels,MessageBoxIcon.None,MessageBoxDefaultButton.Button1);
				if(dialogResult!=DialogResult.No) {
					return dialogResult==DialogResult.Yes;
				}
				if(ShowCopy(scheduleCopy)) {
					return true;
				}
			}
		}

		///<summary>True when the API answered again while the copy was open, which its window says: the start goes on by itself then.</summary>
		private static bool ShowCopy(ScheduleCopy scheduleCopy) {
			using CancellationTokenSource cancellationTokenSource=new CancellationTokenSource();
			CancellationToken cancellationToken=cancellationTokenSource.Token;
			int countAnswers=0;
			Task.Run(async () => {
				try {
					while(!ScheduleCopies.IsApiReady()) {
						await Task.Delay(_timeSpanBetweenLooks,cancellationToken).ConfigureAwait(false);
					}
					Interlocked.Increment(ref countAnswers);
				}
				catch(OperationCanceledException) {//the window was closed
					return;
				}
				catch(Exception ex) when(!(ex is OutOfMemoryException)) {
					ApiLog.Write("Schedule copy: whether the API answers again is not known: "+ex.GetType().Name);
				}
			},cancellationToken);
			using FormScheduleCopy formScheduleCopy=FormScheduleCopy.Make(scheduleCopy,() => Volatile.Read(ref countAnswers)>0,isScheduleBehind:false);
			formScheduleCopy.ShowDialog();
			cancellationTokenSource.Cancel();
			return Volatile.Read(ref countAnswers)>0;
		}
	}
}
