// The text of a message to patients that is typed in Edit Message and kept in a setting (Setup, Confirmations, Reactivation and Recall): it is not lost when its save is refused.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public static class MessageTextL {
		///<summary>Edit Message with the text. funcSave saves what was typed; when it returns false, which it has said, the window comes again with what was typed, until that is saved or the user cancels.
		///When the program logs the user off meanwhile, nothing is offered to whoever is there next: what was typed waits for the same user's next sign-in (PatientNoteL.TellWaiting).
		///funcEdit: for tests, instead of the window; null for Cancel.</summary>
		public static void Edit(PrefName prefName,string message,Func<string,bool> funcSave,Func<string,string?>? funcEdit=null) {
			funcEdit=funcEdit??(x => AskInWindow(prefName,x));
			TypedTextOwner typedTextOwner=new TypedTextOwner();
			string? messageTyped=funcEdit(message);
			while(messageTyped!=null && !funcSave(messageTyped)) {
				string messageNotSaved=messageTyped;
				messageTyped=typedTextOwner.IsGone ? null : funcEdit(messageNotSaved);
				if(messageTyped==null && typedTextOwner.IsGone) {//the program closed the refusal, or the window that offered the text again: nobody cancelled
					typedTextOwner.Tell(Lan.g(nameof(MessageTextL),"This message may not have been saved:")+"\r\n\r\n"+messageNotSaved);
				}
			}
		}

		private static string? AskInWindow(PrefName prefName,string message) {
			FrmRecallMessageEdit frmRecallMessageEdit=new FrmRecallMessageEdit(prefName);
			frmRecallMessageEdit.MessageVal=message;
			frmRecallMessageEdit.ShowDialog();
			return frmRecallMessageEdit.IsDialogOK ? frmRecallMessageEdit.MessageVal : null;
		}
	}
}
