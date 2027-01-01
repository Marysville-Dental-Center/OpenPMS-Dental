// CLOSING-READS (docs/port-notes/TYPED-TEXT.md): a window that asks the OpenPMS API for something as it closes can always be left, also when that is refused.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.ComponentModel;
using System.Windows.Forms;
using CodeBase;
using DataConnectionBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDental {
	///<summary>Under every window (FormODBase, FormFrame): what its closing raises. An exception stopped the closing, at every try: with the server away, or with something refused
	///that would be refused again, nobody could leave the window. Only what the API said, or that it said nothing, is taken here, and a question for the database on a computer that has none: a fault of the program goes on as ever.</summary>
	public static class ClosingWindow {
		///<summary>One try to close raises Closing and FormClosing, with the same arguments, whatever the first one said: the user is asked once, and this is the try that was answered.</summary>
		[ThreadStatic]
		private static CancelEventArgs? _cancelEventArgsAnswered;
		///<summary>Why, as it was shown then.</summary>
		[ThreadStatic]
		private static string? _textAnswered;

		///<summary>The two events that can keep the window open.</summary>
		public static void Raise(Form form,CancelEventArgs e,Action action) {
			try {
				DataValid.WhileClosing(action);
			}
			catch(Exception ex) when(IsTaken(ex) && (!e.Cancel || ReferenceEquals(_cancelEventArgsAnswered,e))) {
				ApiException? apiException=ApiException.FindIn(ex);
				if(apiException is ApiConfirmDeclinedException && !LogOffL.IsClosingWindows) {//the user said No to a question of the save, and goes on in the window
					e.Cancel=true;
					return;
				}
				Log(form,ex);
				bool isAway=apiException!=null && DataValid.IsApiAway(apiException);
				if(!isAway) {//no window should leave a refusal to this: the report says which one did
					CrashReport.Write(ex,"The closing of "+form.GetType().Name,isTerminating:false);
				}
				string text=apiException==null ? Lans.g("ProgramEntry","This can't be done here yet. It has been noted for support.") : isAway ? ex.Message : ClaimsAreaRouted.GetUserText(ex,apiException);
				bool isShutDown=e is FormClosingEventArgs formClosingEventArgs && formClosingEventArgs.CloseReason==CloseReason.WindowsShutDown;
				if(ReferenceEquals(_cancelEventArgsAnswered,e)) {
					if(!e.Cancel && !isShutDown && !LogOffL.IsClosingWindows && text!=_textAnswered) {//Yes was the answer to something else
						MsgBox.Show(Lans.g("ClosingWindow","This window could not finish what it does as it closes:")+"\r\n"+text);
					}
					return;
				}
				if(isShutDown || LogOffL.IsToldLater(form.Text+": "+Lans.g("ClosingWindow","What this window does as it closes may not be finished. Please look at it.")+"\r\n"+text)) {
					return;
				}
				//With no answer to a save it may be done: whoever read that it is not would enter it again.
				string textAfter=apiException!=null && apiException.IsOfSave && apiException.IsMaybeDone ? Lans.g("ClosingWindow","It may have been done all the same: look before you enter it again.")
					: Lans.g("ClosingWindow","What was not finished is not done. What was saved before it stays.");
				e.Cancel=!LogOffL.IsClosedUnsaved(form.Text,() => MsgBox.Show(MsgBoxButtons.YesNo,Lans.g("ClosingWindow","This window could not finish what it does as it closes:")+"\r\n"+text+"\r\n\r\n"
					+textAfter+"\r\n"+Lans.g("ClosingWindow","Close it all the same?")));
				_cancelEventArgsAnswered=e;
				_textAnswered=text;
			}
		}

		///<summary>The two events after it: the window goes, whatever happens. The program's handler of every exception (ProgramEntry) says what was not finished, as before; not when the program closes the windows for
		///a log-off of its own, or Windows shuts down: nothing may stand in the way then.</summary>
		public static void RaiseClosed(Form form,EventArgs e,Action action) {
			_cancelEventArgsAnswered=null;
			try {
				DataValid.WhileClosing(action);
			}
			catch(Exception ex) when(IsTaken(ex)) {
				Log(form,ex);
				if(!LogOffL.IsClosingWindows && !(e is FormClosedEventArgs formClosedEventArgs && formClosedEventArgs.CloseReason==CloseReason.WindowsShutDown)) {
					Application.OnThreadException(ex);
				}
			}
		}

		private static bool IsTaken(Exception ex) {
			return ex is NoDatabaseException || ApiException.FindIn(ex)!=null;
		}

		private static void Log(Form form,Exception ex) {
			ApiLog.Write("The closing of "+form.GetType().Name+" was not finished: "+(ApiException.FindIn(ex)?.ToLogLine()??ex.GetType().Name));//WithoutDatabase has logged who asked
		}
	}
}
