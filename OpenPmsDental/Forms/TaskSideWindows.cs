// READS-TASKS, pieces B4 and B5 (docs/port-notes/READS-TASKS.md, part 6): a window beside the Tasks area that asks the OpenPMS API once and does not follow what changes.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDental {
	internal static class TaskSideWindows {
		///<summary>On the window's thread. It is given up when the window closes.</summary>
		internal static ScreenLoader<T> CreateLoader<T>(Form form,Action<ScreenLoadState>? actionStateChanged=null) {
			ScreenLoader<T> screenLoader=new ScreenLoader<T>(SynchronizationContext.Current!,actionStateChanged);
			form.FormClosed+=(sender,e) => screenLoader.Dispose();
			return screenLoader;
		}

		///<summary>textGone: for a task that is not there any more.</summary>
		internal static void TellNoAnswer(Form form,Exception exception,string textGone="This could not be read. Please try again.") {
			Tell(form,exception is ApiException apiException && apiException.Status==404 ? textGone : "This could not be read. Please try again.");
		}

		///<summary>Reads what a window shows, on the window's thread. False when the OpenPMS API gave no answer: it was said, and the caller leaves what is shown, or doesn't open.
		///isTold: the window said already, for a read before this one, that there is no answer.</summary>
		internal static bool TryRead(Form form,Action action,bool isTold=false) {
			try {
				action();
				return true;
			}
			catch(ApiException ex) {
				if(!isTold) {
					TellNoAnswer(form,ex);
				}
				return false;
			}
		}

		internal static void Tell(Form form,string text) {
			if(SetupListsL.ActionShowOverride!=null) {//tests
				SetupListsL.ActionShowOverride(text);
				return;
			}
			MsgBox.Show(form,text);
		}
	}
}
