// MA-ROUTE-INS (docs/specs/api-insurance-setup.md, section 7): what the windows of insurance setup and fees do around a save once it goes through the OpenPMS API:
// a refusal is shown in the program's words and the window stays open, and this computer reads its lists again.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.InsuranceSetup;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDental {
	public static class InsuranceL {
		///<summary>Tests only: takes the text of a refusal instead of the message box.</summary>
		public static Action<string>? ActionShowOverride { get; set; }
		///<summary>Tests only: answers a question of the API instead of the message box.</summary>
		public static Func<string,bool>? FuncAskOverride { get; set; }

		///<summary>Runs a save. A refusal of the OpenPMS API is shown, and false is returned: the caller stays open. Without the API nothing here changes what a save
		///does.</summary>
		public static bool TrySave(Action actionSave) {
			try {
				actionSave();
				return true;
			}
			catch(ApiException ex) {
				ShowRefusal(ex);
				return false;
			}
		}

		///<summary>Runs a read that staff wait for, through the API under the progress window. False, having said why, when there is no answer, or when it was cancelled.</summary>
		public static bool TryRead(Action actionRead) {
			if(!InsuranceLists.IsOn()) {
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

		///<summary>The same for a window that edits row, loaded as rowOld: refused, row is rowOld again, since the list behind the window shows that row.</summary>
		public static bool TrySave<T>(Action actionSave,T row,T rowOld) where T:TableBase {
			if(TrySave(actionSave)) {
				return true;
			}
			SetupListRefusal.CopyColumns(rowOld,row);
			return false;
		}

		///<summary>Shows why a save was refused: ex is the API's refusal or an exception made of it. Nothing for a save the user stopped at a question. textAfter: what to do now, below it.</summary>
		public static void ShowRefusal(Exception ex,string textAfter="") {
			string text=InsuranceCalls.GetUserText(ex);
			if(text=="") {
				return;
			}
			if(textAfter!="") {
				text+="\r\n\r\n"+textAfter;
			}
			if(ActionShowOverride!=null) {
				ActionShowOverride(text);
				return;
			}
			MsgBox.Show(text);
		}

		///<summary>Puts a question of the API to the user: true for Yes.</summary>
		public static bool Ask(ApiQuestion apiQuestion) {
			return FuncAskOverride!=null ? FuncAskOverride(apiQuestion.Text) : MsgBox.Show(MsgBoxButtons.YesNo,apiQuestion.Text);
		}

		///<summary>After a save of a list this computer keeps. Saved through the API, which signals the other computers itself: this computer's lists alone are read
		///again. Else DataValid.SetInvalid, as before.</summary>
		public static void SetInvalid(params InvalidType[] arrayInvalidTypes) {
			if(InsuranceCalls.IsOn()) {
				DataValid.SetInvalidNoSignal(arrayInvalidTypes);
				return;
			}
			DataValid.SetInvalid(arrayInvalidTypes);
		}
	}
}
