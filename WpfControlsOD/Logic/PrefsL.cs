// MA-ROUTE-PREFS (docs/port-notes/MA-ROUTE-PREFS.md): a window that saves preferences: its Save is one request to the OpenPMS API once the area is on, with a question when
// another computer changed the same settings, and a refusal shown with the window left open. While the area is off, the save runs as it is written.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.PreferencesArea;

namespace OpenPmsDental {
	public static class PrefsL {
		///<summary>Tests only: takes the text of a refusal instead of the message box.</summary>
		public static Action<string>? ActionShowOverride { get; set; }

		///<summary>Tests only: answers a question instead of the message box.</summary>
		public static Func<string,bool>? FuncAskOverride { get; set; }

		///<summary>Whether the OpenPMS API saves the settings: it then writes the lines of the security log.</summary>
		public static bool IsOn() {
			return PreferenceSave.IsOn();
		}

		///<summary>Runs a window's save. prefsShown: a field of the window, made with it. False when it was refused, which was shown: the window stays open and nothing is saved.
		///</summary>
		public static bool TrySave(PrefsShown prefsShown,Action actionSave,Func<IReadOnlyList<EbillSignIn>?>? funcAskSignIns=null) {
			return TrySave(prefsShown,prefsShown,() => {
				actionSave();
				return true;
			},funcAskSignIns);
		}

		///<summary>For a click that saves by itself, compared with what this computer has now.</summary>
		public static bool TrySave(Action actionSave) {
			return TrySave(null,new object(),() => {
				actionSave();
				return true;
			});
		}

		///<summary>funcSave returns false when it saved nothing (a page refused, the user answered No). saved: the window, or what is kept as long as it.</summary>
		///<summary>funcAskSignIns: PreferenceSave.Run.</summary>
		public static bool TrySave(PrefsShown? prefsShown,object saved,Func<bool> funcSave,Func<IReadOnlyList<EbillSignIn>?>? funcAskSignIns=null) {
			if(!IsOn()) {
				return funcSave();
			}
			try {
				return PreferenceSave.Run(prefsShown,saved,funcSave,AskIsMine,funcAskSignIns);
			}
			catch(OpenPmsDentalBusiness.Api.SetupLists.ApiConfirmDeclinedException) {//the user pressed Cancel, and knows
				return false;
			}
			catch(ApiException ex) {
				ShowRefusal(ex);
				return false;
			}
		}

		///<summary>For a window that saves as it closes. True when it may close: the save is done, or the user closes without it. window: its title, for LogOffL.IsClosedUnsaved.</summary>
		public static bool TrySaveClosing(PrefsShown prefsShown,Action actionSave,string window) {
			return TrySave(prefsShown,actionSave)
				|| LogOffL.IsClosedUnsaved(window,() => Ask(Lans.g("PrefsL","The settings of this window were not saved. Close it without saving them?")));
		}

		private static bool AskIsMine(List<string> listWords) {
			if(LogOffL.IsToldLater(Lans.g("PrefsL","Another computer changed these settings, and yours were not saved:")+"\r\n"+string.Join("\r\n",listWords))) {
				return false;
			}
			return Ask(PrefEdits.GetConflictQuestion(listWords));
		}

		private static bool Ask(string question) {
			if(FuncAskOverride!=null) {
				return FuncAskOverride(question);
			}
			return MsgBox.Show(MsgBoxButtons.YesNo,question);
		}

		///<summary>The API names a setting that it does not take by its name in the database ("ApptAutoRefreshRange: ..."); staff read the window's words for it.</summary>
		private static string GetWithWords(string text) {
			string[] arrayLines=text.Split("\r\n");
			for(int i=0;i<arrayLines.Length;i++) {
				int index=arrayLines[i].IndexOf(": ",StringComparison.Ordinal);
				if(index>0) {
					arrayLines[i]=PreferenceKeys.GetWords(arrayLines[i].Substring(0,index))+arrayLines[i].Substring(index);
				}
			}
			return string.Join("\r\n",arrayLines);
		}

		public static void ShowRefusal(ApiException apiException) {
			string text=GetWithWords(SetupListsL.GetText(apiException));
			if(apiException is ApiUnavailableException apiUnavailableException && apiUnavailableException.MayHaveReachedApi) {
				text+="\r\n"+Lans.g("PrefsL","It is not known whether the settings were saved. Save again to be sure.");//the same request, which does nothing twice
			}
			else if(apiException.Status==0) {
				text+="\r\n"+Lans.g("PrefsL","Nothing was saved. The program goes on with the settings as they are.");
			}
			if(LogOffL.IsToldLater(text)) {
				return;
			}
			if(ActionShowOverride!=null) {
				ActionShowOverride(text);
				return;
			}
			MsgBox.Show(text);
		}
	}
}
