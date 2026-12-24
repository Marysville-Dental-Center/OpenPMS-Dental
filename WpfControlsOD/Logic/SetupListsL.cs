// MA-ROUTE-2 (docs/specs/api-setup-lists-2.md, section 7): what the setup windows share once their lists are saved through the OpenPMS API: a refusal shown
// with the window left open and its row as it is stored, and this computer's lists refreshed without a signal of the program's own.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDental {
	public static class SetupListsL {
		private static readonly MethodInfo _methodInfoClone=typeof(object).GetMethod("MemberwiseClone",BindingFlags.NonPublic|BindingFlags.Instance)!;

		///<summary>Tests only: takes the text of a refusal instead of the message box.</summary>
		public static Action<string>? ActionShowOverride { get; set; }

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
				ShowRefusal(ex);
				return false;
			}
		}

		///<summary>Runs the writes of a program link's setup window as one save of that link (ProgramLinkSave.Run). Refused, the refusal is shown, program is as
		///it was, and false is returned: the window stays open and Save can be pressed again.</summary>
		public static bool TrySaveProgramLink(Program program,Action actionWrites) {
			return TrySaveProgramLink(program,actionWrites,out _);
		}

		///<summary>isLoggedByApi: the API wrote the lines of this window in the security log with the save; the window writes them itself otherwise, also when nothing had to be
		///sent.</summary>
		public static bool TrySaveProgramLink(Program program,Action actionWrites,out bool isLoggedByApi) {
			bool isSent=false;
			bool isSaved=TrySave(() => isSent=ProgramLinkSave.Run(program,actionWrites),program,Copy(program));
			isLoggedByApi=isSent;
			return isSaved;
		}

		public static void ShowRefusal(ApiException apiException) {
			string text=GetText(apiException);
			if(ActionShowOverride!=null) {
				ActionShowOverride(text);
				return;
			}
			MsgBox.Show(text);
		}

		///<summary>The API's words for staff: its sentence, and what it says of each field when that says more.</summary>
		public static string GetText(ApiException apiException) {
			List<string> listTexts=new List<string> { apiException.Message };
			listTexts.AddRange(apiException.FieldErrors.Select(x => x.Message).Where(x => !string.IsNullOrWhiteSpace(x)));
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
			foreach(FieldInfo fieldInfo in row.GetType().GetFields(BindingFlags.Public|BindingFlags.Instance)) {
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
