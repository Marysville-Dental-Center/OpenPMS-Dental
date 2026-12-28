// The schedule copy (docs/specs/schedule-copy.md, sections 3 and 7): keeps it while the program runs, and hands over who looked at it, on a thread of its own that begins after the first screen is drawn.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.AppointmentsArea;

namespace OpenPmsDental {
	public partial class FormOpenDental {
		///<summary>One for the whole run of the program: it notices itself that somebody else has signed in.</summary>
		private ScheduleCopyKeeper? _scheduleCopyKeeper;
		private bool _isScheduleCopyWaiting;

		///<summary>At each sign-in. The program shows its first screen and asks for it before the copy costs anything.</summary>
		private void BeginScheduleCopyThread() {
			if(!ScheduleCopies.IsInThisBuild() || _isScheduleCopyWaiting || IsThreadAlreadyRunning(FormODThreadNames.ScheduleCopy)) {
				return;
			}
			_isScheduleCopyWaiting=true;
			void Start(object? sender,EventArgs e) {
				Application.Idle-=Start;
				_isScheduleCopyWaiting=false;
				if(!IsDisposed && Security.CurUser!=null && !IsThreadAlreadyRunning(FormODThreadNames.ScheduleCopy)) {
					StartScheduleCopyThread();
				}
			}
			Application.Idle+=Start;
		}

		private void StartScheduleCopyThread() {
			_scheduleCopyKeeper??=ScheduleCopies.MakeKeeper();
			bool isFirst=true;
			ODThread odThread=new ODThread((int)TimeSpan.FromSeconds(20).TotalMilliseconds,o => {
				if(isFirst) {//the screens that a start fills ask first
					isFirst=false;
					return;
				}
				_scheduleCopyKeeper.Step();
				ScheduleCopies.SendUses();
			});
			odThread.AddExceptionHandler(ex => Logger.WriteError("The copy of the schedule was not kept: "+ex.GetType().Name,"OpenPmsApi"));
			odThread.GroupName=FormODThreadNames.ScheduleCopy.GetDescription();
			odThread.Name=FormODThreadNames.ScheduleCopy.GetDescription();
			odThread.Start();
		}
	}
}
