// MA-ROUTE-SECURITY (docs/port-notes/MA-ROUTE-SECURITY.md): what the windows of users, user groups and permissions share once these are saved through the OpenPMS API: a refusal shown
// in the program's words with the window left open, a question of the API's, and this computer's lists read again without a signal of the program's own.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.SecurityArea;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDental {
	public static class SecurityAreaL {
		///<summary>Tests only: takes the text of a refusal instead of the message box.</summary>
		public static Action<string>? ActionShowOverride { get; set; }
		///<summary>Tests only: answers a question instead of the message box.</summary>
		public static Func<string,bool>? FuncAskOverride { get; set; }

		///<summary>Runs a save. False when the OpenPMS API or the program's own rule (ApplicationException) refused it, or the API is away, which was shown, or the user answered No to its question:
		///nothing is saved, and the window stays open.
		///textAgain: what to do when it is not known whether it was saved; null for "Save again".</summary>
		public static bool TrySave(Action actionSave,string? textAgain=null) {
			try {
				actionSave();
				return true;
			}
			catch(ApiConfirmDeclinedException) {
				return false;
			}
			catch(ApiException ex) {
				ShowRefusal(ex,textAgain);
				return false;
			}
			catch(ApplicationException ex) when(!(ex is ODException)) {//as Userods.UpdateBadgeId checks once more what the window has checked
				Show(ex.Message);
				return false;
			}
		}

		///<summary>For a window that saves as it closes. True when it may close: the save is done, or the user closes without it. window: its title, for LogOffL.IsClosedUnsaved.</summary>
		public static bool TrySaveClosing(Action actionSave,string window) {
			return TrySave(actionSave) || LogOffL.IsClosedUnsaved(window,() => Ask(Lans.g("PrefsL","The settings of this window were not saved. Close it without saving them?")));
		}

		public static void ShowRefusal(ApiException apiException,string? textAgain=null) {
			string text=GetText(apiException);
			if(apiException is ApiUnavailableException apiUnavailableException && apiUnavailableException.MayHaveReachedApi) {
				text+="\r\n"+(textAgain??Lans.g("SecurityAreaL","It is not known whether this was saved. Save again to be sure."));//the same request, which does nothing twice
			}
			else if(apiException.Status==0) {
				text+="\r\n"+Lans.g("SecurityAreaL","Nothing was saved.");
			}
			Show(text);
		}

		private static void Show(string text) {
			if(LogOffL.IsToldLater(text)) {
				return;
			}
			if(ActionShowOverride!=null) {
				ActionShowOverride(text);
				return;
			}
			MsgBox.Show(text);
		}

		///<summary>What the API says, in the program's own words where it has them (its detail), with users and groups by their names.</summary>
		public static string GetText(ApiException apiException) {
			string text=apiException.UserDetail!="" ? apiException.UserDetail : apiException.Message;
			if(apiException.References.Count>0) {
				text=RecordNameText.Render(text,apiException.References,RecordNameText.ReadNames(apiException.References,RecordNameReader.ReadAsSeen),isShort:false).Text;
			}
			List<string> listTexts=new List<string> { text };
			listTexts.AddRange(apiException.FieldErrors.Select(x => x.Message).Where(x => !string.IsNullOrWhiteSpace(x) && !text.Contains(x,StringComparison.Ordinal)));
			return string.Join("\r\n",listTexts.Distinct(StringComparer.Ordinal));
		}

		///<summary>A question the API asks before it saves a user (UserEdit). True for Yes.</summary>
		public static bool Confirm(ApiException apiException) {
			if(apiException.ConfirmReason==UserEdit.REASON_ACTS_FOR_CLIENT) {
				return Ask(Lans.g("SecurityAreaL","Other programs work as this user:")+"\r\n"+string.Join("\r\n",apiException.Clients.Select(x => "  "+x))+"\r\n"
					+Lans.g("SecurityAreaL","They stop working once the user is hidden. Hide the user?"));
			}
			return Ask(GetText(apiException));
		}

		public static bool Ask(string question) {
			if(FuncAskOverride!=null) {
				return FuncAskOverride(question);
			}
			return MsgBox.Show(MsgBoxButtons.YesNo,question);
		}

		///<summary>After a save: the lists that changed. Saved through the API, which signals the other computers itself, this computer's lists alone are read again.</summary>
		public static void SetInvalid(params InvalidType[] arrayInvalidTypes) {
			if(SecurityCalls.IsSignalSentByApi()) {
				DataValid.SetInvalidNoSignal(arrayInvalidTypes);
				return;
			}
			DataValid.SetInvalid(arrayInvalidTypes);
		}
	}
}
