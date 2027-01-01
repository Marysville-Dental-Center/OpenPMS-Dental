// HALF-FILLED (docs/port-notes/TYPED-TEXT.md): a window that gets no answer from the OpenPMS API while it opens does not stand there with boxes that were never filled.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDental {
	///<summary>Under every window (FormODBase, FormFrame): what its Load raises. An exception stopped the filling half-way, and the window stood there; with the server back by then, Save stored the boxes that were
	///never filled. Only the absence of an answer is taken here: a refusal, an answer that cannot be used and a fault of the program go on as ever. So does a file that is not given (store_unavailable): that can be
	///one broken picture for good, and the window that could take it away would never open again.</summary>
	public static class OpeningWindow {
		///<summary>When action, the window's Load, throws nothing, this does nothing. isKept: the window stays open, as before.</summary>
		public static void Raise(Form form,bool isKept,Action action) {
			try {
				action();
			}
			catch(ApiException ex) when(!isKept && IsUnanswered(ex)) {
				ApiLog.Write("The opening of "+form.GetType().Name+" was not finished, so it closes: "+ex.ToLogLine());
				//Not every window goes away: a closing handler can say no, and one that fails sets the result back (Form.CheckCloseDialog). Then it stays as it is, without a way to Save.
				(form as IWindowContent)?.DisableContent();
				if(form.DialogResult==DialogResult.None) {
					form.DialogResult=DialogResult.Cancel;//ends ShowDialog, as the X does, with the window's closing handlers
				}
				Application.OnThreadException(ex);//says it, as before
				if(!form.Modal) {
					CloseLater(form);
				}
			}
		}

		///<summary>For a window that ends itself while it loads, or in the middle of other work: it closes once that is done. Nothing when it is gone already: the program's log-off takes a window away also while its
		///message stands there, and what follows the message goes on afterwards.</summary>
		public static void CloseLater(Form form) {
			if(form.IsHandleCreated && !form.IsDisposed) {
				form.BeginInvoke(new Action(form.Close));
			}
		}

		///<summary>For a window that is filled after its Load, when its answer has come. The filling can ask for more: a list that another computer's change has emptied, or a second read. Without an answer the window
		///closes as in Raise. actionNotFilled comes first: the window counts as not filled, so that its closing handlers store nothing, and the keyboard doesn't reach Save, also when one of them says no.</summary>
		public static void Fill(Form form,Action actionFill,Action actionNotFilled) {
			Raise(form,isKept:false,() => {
				try {
					actionFill();
				}
				catch(ApiException ex) when(IsUnanswered(ex)) {
					actionNotFilled();
					throw;
				}
			});
		}

		///<summary>There was no answer. One that a file is not given is none of these.</summary>
		private static bool IsUnanswered(ApiException apiException) {
			return DataValid.IsApiAway(apiException) && apiException.Code!=ApiTransport.CodeStoreUnavailable;
		}
	}
}
