// MA-ROUTE-PAT (docs/specs/api-patients.md, section 7): the notes the modules save when their box is left or the program loses the focus. Through the OpenPMS API
// nobody waits for a save nobody asked for, and a note that is refused stays in its box as changed, or is shown to copy when the box goes to another patient.
// TYPED-TEXT (docs/port-notes/LOST-CHANGES.md): a save belongs to the sign-in it was made in, and a text that has no box any more waits for its own user when nobody is there to read it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDental {
	///<summary>Why a note is saved now.</summary>
	public enum EnumNoteSave {
		///<summary>The user left the box: a refusal is shown.</summary>
		BoxLeft,
		///<summary>Nobody did anything to it: the program lost the focus, or the mouse left the box.</summary>
		Unasked,
		///<summary>The box goes to another patient, or the module closes.</summary>
		BoxReplaced,
	}

	///<summary>Whose text is typed here. While a question about it stands on the screen, the program can log the user off by itself: the question is closed without an answer, and whoever goes on after it can be in the
	///next user's sign-in.</summary>
	public sealed class TypedTextOwner {
		private readonly long _userNum=Security.CurUser?.UserNum??0;
		private readonly long _generationSignIn=ApiConnection.GetGenerationSignIn();

		public bool IsGone => PatientNoteL.IsLogOffForced || _generationSignIn!=ApiConnection.GetGenerationSignIn();

		///<summary>As PatientNoteL.Tell, for the user who typed it and nobody else.</summary>
		public void Tell(string text) {
			PatientNoteL.Tell(_userNum,text);
		}
	}

	public static class PatientNoteL {
		///<summary>The longest that a log-off waits for the notes under way.</summary>
		public static readonly TimeSpan TimeSpanLogOffMax=TimeSpan.FromSeconds(5);
		///<summary>What could not be shown to its user, on the main window's thread. In memory only: it can be a patient's note.</summary>
		private static readonly List<(long userNum,string text)> _listWaiting=new List<(long userNum,string text)>();
		///<summary>The notes whose save in the background has no answer yet, or whose window has not heard of it. Locked: a save ends on its own thread.</summary>
		private static readonly List<NoteUnderWay> _listUnderWay=new List<NoteUnderWay>();

		private sealed class NoteUnderWay {
			public long UserNum;
			public string Text="";
			public string NoteOf="";
		}

		///<summary>The program logs off by itself (its time ran out, or Windows was locked): nobody may be there to read a message, and it would stand in the way.</summary>
		public static bool IsLogOffForced { get; set; }
		///<summary>Tests only: takes the text instead of its window.</summary>
		public static Action<string>? ActionShowOverride { get; set; }

		///<summary>Saves the note. actionSave uses no control: it can run in the background, and then it is refused once the user who typed the note has signed off. funcPutBack, on the control's thread when the note was
		///refused or got no answer: makes it unsaved in its box again, to be saved when the box is left; false when the box shows something else by now, and the text is shown to be copied. For BoxReplaced it is not
		///called. actionLeft: somebody else changed the note meanwhile, and the user, who was shown both texts, leaves it so; in the background nobody is asked, and it counts as not saved. noteOf: which note of whom, for
		///the message.</summary>
		public static void Save(Control control,EnumNoteSave noteSave,string text,Action actionSave,Func<bool> funcPutBack,string noteOf="",Action<ApiFieldsChangedException>? actionLeft=null) {
			if(PatientCalls.IsDirect()) {
				actionSave();
				return;
			}
			if(noteSave==EnumNoteSave.Unasked || BackgroundSaves.Shared.IsBusy()) {
				SaveInBackground(control,noteSave,text,actionSave,funcPutBack,noteOf);
				return;
			}
			TypedTextOwner typedTextOwner=new TypedTextOwner();
			try {
				if(IsLogOffForced) {
					actionSave();//nobody may be there to answer
				}
				else {
					ChangedElsewhereL.Save(control,actionSave,entered:text);
				}
			}
			catch(ApiConfirmDeclinedException ex) when(!typedTextOwner.IsGone && actionLeft!=null && ex.InnerException is ApiFieldsChangedException) {
				actionLeft((ApiFieldsChangedException)ex.InnerException);
			}
			catch(ApiException ex) {
				if(noteSave==EnumNoteSave.BoxLeft && !typedTextOwner.IsGone && funcPutBack()) {
					if(!(ex is ApiConfirmDeclinedException)) {//the user answered No, and knows
						SetupListsL.ShowRefusal(ex);
					}
					return;
				}
				typedTextOwner.Tell(GetText(ex,text,noteOf));
			}
		}

		private static void SaveInBackground(Control control,EnumNoteSave noteSave,string text,Action actionSave,Func<bool> funcPutBack,string noteOf) {
			long userNum=Security.CurUser?.UserNum??0;
			long generationSignIn=ApiConnection.GetGenerationSignIn();
			ApiException? apiException=null;
			NoteUnderWay noteUnderWay=new NoteUnderWay { UserNum=userNum,Text=text,NoteOf=noteOf };
			lock(_listUnderWay) {
				_listUnderWay.Add(noteUnderWay);
			}
			bool EndUnderWay() {
				lock(_listUnderWay) {
					return _listUnderWay.Remove(noteUnderWay);
				}
			}
			void SaveInSignIn() {
				try {
					ApiConnection.RunInSignIn(generationSignIn,actionSave);
					EndUnderWay();
				}
				catch(ApiException ex) {
					apiException=ex;
					throw;
				}
			}
			void NotSaved() {
				if(!EndUnderWay()) {
					return;//told already, as the program closes
				}
				if(noteSave!=EnumNoteSave.BoxReplaced && generationSignIn==ApiConnection.GetGenerationSignIn() && funcPutBack()) {
					return;
				}
				Tell(userNum,GetText(apiException,text,noteOf));
			}
			BackgroundSaves.Shared.Run(SaveInSignIn,() => control.BeginInvoke(NotSaved));
		}

		private static string GetText(ApiException? apiException,string text,string noteOf) {
			string message=apiException!=null && apiException.IsMaybeSaved ? "" : Lan.g("PatientNoteL","This note was not saved:")+" ";
			if(apiException!=null) {
				message+=SetupListsL.GetText(apiException);
			}
			return message.TrimEnd()+(noteOf=="" ? "" : "\r\n\r\n"+noteOf+":")+"\r\n\r\n"+text;
		}

		#region A text that has no box any more
		///<summary>Shows a text that was typed and could not be saved, to be copied. When the program logs off by itself it waits for the same user's next sign-in on this computer (TellWaiting).</summary>
		public static void Tell(string text) {
			Tell(Security.CurUser?.UserNum??0,text);
		}

		internal static void Tell(long userNum,string text) {
			if(IsLogOffForced || Security.CurUser==null || Security.CurUser.UserNum!=userNum) {
				if(userNum!=0) {
					_listWaiting.Add((userNum,text));
				}
				return;
			}
			Show(userNum,"",new List<string> { text });
		}

		///<summary>After a sign-in: what waited for this user, and nobody else's.</summary>
		public static void TellWaiting() {
			IsLogOffForced=false;
			long userNum=Security.CurUser?.UserNum??0;
			List<string> listTexts=_listWaiting.Where(x => x.userNum==userNum && userNum!=0).Select(x => x.text).ToList();
			_listWaiting.RemoveAll(x => x.userNum==userNum);
			if(listTexts.Count>0) {
				Show(userNum,Lan.g("PatientNoteL","From before you were logged off:")+"\r\n\r\n",listTexts);
			}
		}

		///<summary>The program closes, after it has waited: what still has no answer is shown to the user who typed it, since nobody would hear of it any more. Of one note only what was typed last.</summary>
		public static void TellUnderWay() {
			List<NoteUnderWay> listNotes;
			lock(_listUnderWay) {
				listNotes=_listUnderWay.GroupBy(x => (x.UserNum,x.NoteOf)).Select(x => x.Last()).ToList();
				_listUnderWay.Clear();
			}
			foreach(IGrouping<long,NoteUnderWay> grouping in listNotes.GroupBy(x => x.UserNum)) {
				Tell(grouping.Key,Lan.g("PatientNoteL","It is not known whether this was saved. Look at it when Open PMS is open again.")
					+string.Concat(grouping.Select(x => "\r\n\r\n"+(x.NoteOf=="" ? "" : x.NoteOf+":\r\n\r\n")+x.Text)));
			}
		}

		private static void Show(long userNum,string heading,List<string> listTexts) {
			string text=heading+string.Join("\r\n\r\n",listTexts);
			if(ActionShowOverride!=null) {
				ActionShowOverride(text);
				return;
			}
			using MsgBoxCopyPaste msgBoxCopyPaste=new MsgBoxCopyPaste(text);
			msgBoxCopyPaste.FormClosing+=(sender,e) => {
				if(IsLogOffForced) {//the program closes it, and nobody has read it perhaps: it is shown again
					_listWaiting.AddRange(listTexts.Select(x => (userNum,x)));
				}
			};
			msgBoxCopyPaste.ShowDialog();
		}
		#endregion A text that has no box any more
	}
}
