// MA-ROUTE-2 (docs/specs/api-setup-lists-2.md, section 7): what the setup windows share once their lists are saved through the OpenPMS API: a refusal shown
// with the window left open and its row as it is stored, and this computer's lists refreshed without a signal of the program's own.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDental {
	public static class SetupListsL {
		private static readonly MethodInfo _methodInfoClone=typeof(object).GetMethod("MemberwiseClone",BindingFlags.NonPublic|BindingFlags.Instance)!;

		///<summary>Tests only: takes the text of a refusal instead of the message box.</summary>
		public static Action<string>? ActionShowOverride { get; set; }
		///<summary>Tests only: answers a question instead of the message box.</summary>
		public static Func<string,bool>? FuncAskOverride { get; set; }
		private const string REASON_STORED_HOST_KEY="stored_host_key";

		///<summary>Runs a save. A refusal of the OpenPMS API is shown and false is returned: the caller stays open. row, when given with the row as it was
		///loaded, gets its values back, since it is often the list's own object: nothing unsaved is shown as saved. Without the API nothing here changes
		///what a save does.</summary>
		public static bool TrySave(Action actionSave,TableBase? row=null,TableBase? rowOld=null) {
			try {
				actionSave();
				return true;
			}
			catch(ApiException ex) {
				if(row!=null && rowOld!=null) {
					Restore(row,rowOld);
				}
				if(!(ex is ApiConfirmDeclinedException)) {//the user answered No, and knows
					ShowRefusal(ex);
				}
				return false;
			}
		}

		///<summary>Runs a read that staff wait for: through the API (isByApi) under the progress window, else at once. False, having said why, when there is no answer, or when it was cancelled; the caller takes the
		///result only when this is true, for after a Cancel the read may still be at work.</summary>
		public static bool TryRead(bool isByApi,Action actionRead) {
			if(!isByApi) {
				actionRead();
				return true;
			}
			ApiException? apiException=null;
			ProgressWin progressWin=new ProgressWin();
			progressWin.ActionMain=() => {
				try {
					actionRead();
				}
				catch(ApiException ex) {
					apiException=ex;
				}
			};
			progressWin.ShowDialog();
			if(apiException!=null) {
				ShowRefusal(apiException);
			}
			return apiException==null && !progressWin.IsCancelled;
		}

		///<summary>Runs the writes of a program link's setup window as one save of that link (ProgramLinkSave.Run). Refused, the refusal is shown, program is as
		///it was, and false is returned: the window stays open and Save can be pressed again.</summary>
		public static bool TrySaveProgramLink(Program program,Action actionWrites) {
			return TrySaveProgramLink(program,actionWrites,out _);
		}

		///<summary>isLoggedByApi: the API wrote the lines of this window in the security log with the save; the window writes them itself otherwise. True as well when nothing was
		///changed: then nothing is sent, and there is no line.</summary>
		public static bool TrySaveProgramLink(Program program,Action actionWrites,out bool isLoggedByApi) {
			bool isByApi=false;
			bool isSaved=TrySave(() => isByApi=ProgramLinkSave.Run(program,actionWrites,Confirm),program,Copy(program));
			isLoggedByApi=isByApi;
			return isSaved;
		}

		///<summary>A question the API asks before it saves a program link. True for Yes.</summary>
		private static bool Confirm(ApiException apiException) {
			string text=apiException.UserDetail!="" ? apiException.UserDetail : apiException.Message;
			if(apiException.ConfirmReason==REASON_STORED_HOST_KEY) {
				text=Lans.g("SetupListsL","The OpenPMS API will send this practice's files to the server at this address. A key of that server is stored already, but no administrator has accepted it yet:")
					+"\r\n\r\n"+text+"\r\n\r\n"
					+Lans.g("SetupListsL","Before you go on, the person who looks after the connection compares this fingerprint, character by character, with the one that the company who runs the server "
					+"gives them. Ask that company by telephone, at a number the practice has from its contract, or look on the company's own website; an e-mail is not enough.")+"\r\n\r\n"
					+Lans.g("SetupListsL","Are the two fingerprints the same? With No nothing is saved. If they are different, an administrator removes the stored key in SSH Host Keys.");
			}
			return FuncAskOverride!=null ? FuncAskOverride(text) : MsgBox.Show(MsgBoxButtons.YesNo,text);
		}

		public static void ShowRefusal(ApiException apiException) {
			Tell(GetText(apiException));
		}

		///<summary>text: translated.</summary>
		public static void Tell(string text) {
			if(ActionShowOverride!=null) {
				ActionShowOverride(text);
				return;
			}
			MsgBox.Show(text);
		}

		///<summary>The API's words for staff: its sentence, and what it says of each field when that says more.</summary>
		public static string GetText(ApiException apiException) {
			List<string> listTexts=new List<string> { apiException.Message };
			//a word alone ("required") says nothing without the field
			listTexts.AddRange(apiException.FieldErrors.Where(x => !string.IsNullOrWhiteSpace(x.Message)).Select(x => x.Message.Trim().Contains(' ') || x.Field=="" ? x.Message : x.Field+": "+x.Message));
			if(apiException is ApiInUseException apiInUseException && apiInUseException.UsedBy.Count>0) {//Named on the screen alone, by the API's names for staff.
				listTexts.Add(SetupListsApi.GetNames(apiInUseException,6).TrimEnd());
			}
			return string.Join("\r\n",listTexts.Distinct(StringComparer.Ordinal));
		}

		///<summary>A copy of the row as it is now, for TrySave and for the business method's old row.</summary>
		public static T Copy<T>(T row) where T:TableBase {
			return (T)_methodInfoClone.Invoke(row,null)!;
		}

		private static void Restore(TableBase row,TableBase rowOld) {
			row.TakeColumnsNotKnown(rowOld);
			foreach(FieldInfo fieldInfo in TableColumns.GetFields(row.GetType())) {
				fieldInfo.SetValue(row,fieldInfo.GetValue(rowOld));
			}
		}

		///<summary>After a save of a setup list. Saved through the API, which signals the other computers itself: this computer's lists alone are read
		///again. Else DataValid.SetInvalid, as before.</summary>
		public static void SetInvalid(params InvalidType[] arrayInvalidTypes) {
			if(SetupListsApi.IsOn()) {
				DataValid.SetInvalidNoSignal(arrayInvalidTypes);
				return;
			}
			DataValid.SetInvalid(arrayInvalidTypes);
		}
	}
}
