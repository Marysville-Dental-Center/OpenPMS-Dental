// PII-MASK (docs/specs/private-fields-on-screens.md, section 2a): a message or a page as its window shows it, masked away from the window's thread: a batch of hundreds of claims takes its time.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Threading.Tasks;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using Etrans=OpenPmsDentalBusiness.Etrans;

namespace OpenPmsDental {
	///<summary>One message of a window: masked for this user once, however often it is opened. There at once for a user who sees everything.</summary>
	public sealed class MessageShown {
		private readonly string? _text;
		private readonly Etrans? _etrans;
		private readonly bool _isPage;
		private readonly bool _isAsItCame;
		private readonly Func<string>? _funcReadForPrint;
		private Task<string>? _task;
		private bool _isOpening;

		///<summary>etrans: the transaction that names the persons, null for none. funcReadForPrint: reads the message anew for a print, away from the window's thread, throws ApiException; null: text is what is printed.</summary>
		///<param name="isAsItCame">The text came through the OpenPMS API as this user may see it: it is shown so, and nobody is looked up.</param>
		public MessageShown(string? text,Etrans? etrans,bool isPage=false,Func<string>? funcReadForPrint=null,bool isAsItCame=false) {
			_text=text;
			_etrans=etrans?.Copy();
			_isPage=isPage;
			_isAsItCame=isAsItCame;
			_funcReadForPrint=funcReadForPrint;
		}

		///<summary>The message for paper, without the sign-in for the clearinghouse. Null: it could not be read, which was said, and nothing is to be printed.</summary>
		public static string? ReadForPrint(Func<string> funcReadForPrint) {
			string? text=null;
			try {
				ClaimL.RunWaiting(Lan.g("MessageShown","Reading the message to print..."),true,null,() => text=MessageTextShown.HideSignIn(funcReadForPrint()));
			}
			catch(ApiException ex) {
				ApiLog.Write(ex.ToLogLine());
				text=null;
				MessageBox.Show(Lan.g("MessageShown","Nothing was printed.")+"\r\n"+ClaimsAreaRouted.GetUserText(ex));
			}
			return text;
		}

		public Task<string> GetAsync() {
			if(_task==null || _task.IsFaulted || _task.IsCanceled) {
				_task=_isAsItCame ? System.Threading.Tasks.Task.FromResult(MessageTextShown.HideSignIn(_text)) : _isPage ? MessageTextShown.GetPageShownAsync(_text,_etrans) : MessageTextShown.GetShownAsync(_text,_etrans);
			}
			return _task;
		}

		///<summary>Fills a box of the window. The message itself is never shown in place of a masked one that could not be made.</summary>
		public async void Fill(Control control) {
			try {
				Task<string> task=GetAsync();
				if(!task.IsCompleted) {
					control.Text=Lan.g("MessageShown","Loading...");
				}
				string shown=await task;
				if(!control.IsDisposed) {
					control.Text=shown;
				}
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				Log(ex);
				if(!control.IsDisposed) {
					control.Text=GetTextFailed();
				}
			}
		}

		///<summary>Opens the message in a window of its own, whose Print has the whole text but the sign-in for the clearinghouse. Nothing for a second click while the first one's window is still coming.</summary>
		public void Open(Form form,bool isModal=true) {
			OpenWhenThere(form,shown => {
				MsgBoxCopyPaste msgBoxCopyPaste=new MsgBoxCopyPaste(shown) { TextPrint=MessageTextShown.HideSignIn(_text) };
				if(_funcReadForPrint!=null) {
					msgBoxCopyPaste.FuncGetTextPrint=() => ReadForPrint(_funcReadForPrint)!;
				}
				if(!isModal) {
					msgBoxCopyPaste.Show(form);
					return;
				}
				using(msgBoxCopyPaste) {
					msgBoxCopyPaste.ShowDialog();
				}
			});
		}

		///<summary>action runs on the window's thread with what is to be shown, unless the window was closed meanwhile.</summary>
		public async void OpenWhenThere(Form form,Action<string> action) {
			if(_isOpening) {
				return;
			}
			_isOpening=true;
			try {
				string shown;
				try {
					Task<string> task=GetAsync();
					form.UseWaitCursor=!task.IsCompleted;
					shown=await task;
				}
				catch(Exception ex) when(!(ex is OutOfMemoryException)) {
					Log(ex);
					if(!form.IsDisposed) {
						MessageBox.Show(form,GetTextFailed());
					}
					return;
				}
				finally {
					form.UseWaitCursor=false;
				}
				if(!form.IsDisposed) {
					action(shown);
				}
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {//of the window that opens
				FriendlyException.Show(Lan.g("MessageShown","The message can't be shown."),ex);
			}
			finally {
				_isOpening=false;
			}
		}

		private static string GetTextFailed() {
			return Lan.g("MessageShown","The message can't be shown just now. Close this window and open it again.");
		}

		///<summary>By its kind only: the text of an error can hold what is masked.</summary>
		private static void Log(Exception ex) {
			Logger.WriteLine("A message could not be masked: "+ex.GetType().Name,"MessageShown");
		}
	}
}
