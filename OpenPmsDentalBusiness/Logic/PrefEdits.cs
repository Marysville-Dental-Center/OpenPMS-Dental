// BUGS-PREFERENCES (docs/port-notes/BUGS-PREFERENCES.md): what a user changed in Setup > Preferences, compared with what the window showed when it
// opened, so that a save writes nothing else and never puts an old value over another computer's change.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenPmsDentalBusiness {
	///<summary>The Preferences window's settings while it is open. The window calls the same code twice for each page: once after it is filled, between
	///StartRecording and EndRecording, when each Update... only remembers the value its box shows and the value stored; and at Save, when an Update...
	///writes a setting whose box shows something else now. A setting that another computer changed meanwhile, and the user as well, is not written: it
	///waits in ListConflicts until the user has said whose value stays (SaveConflicts). Without a recording (a page used by itself) every setting is
	///written when it differs from the stored one, as Prefs.Update... does.</summary>
	public class PrefEdits {
		private readonly Dictionary<string,Shown> _dictShown=new Dictionary<string,Shown>(StringComparer.Ordinal);
		private readonly List<Conflict> _listConflicts=new List<Conflict>();
		///<summary>What the window showed and whether something was written, at the start of a save (UndoSave).</summary>
		private readonly List<(string key,string value,string? valueStored)> _listShownAtSave=new List<(string,string,string?)>();
		private bool _hasWrittenAtSave;
		private string _page="";

		///<summary>True between StartRecording and EndRecording: nothing is written.</summary>
		public bool IsRecording { get; private set; }

		///<summary>True once a setting has been written: the other computers must hear of it (InvalidType.Prefs).</summary>
		public bool HasWritten { get; private set; }

		///<summary>The settings the user changed and another computer as well, since StartSave: "page: setting", as the window names them.</summary>
		public List<string> ListConflicts {
			get {
				return _listConflicts.Select(x => x.Text).ToList();
			}
		}

		#region The window's steps
		///<summary>From here on the settings of a page are remembered. page is its name as the window shows it.</summary>
		public void StartRecording(string page) {
			_page=page;
			IsRecording=true;
		}

		public void EndRecording() {
			IsRecording=false;
		}

		///<summary>At the start of each Save, after the preferences were read again (Prefs.RefreshCache): forgets the conflicts of a save that was
		///refused.</summary>
		public void StartSave() {
			_listConflicts.Clear();
			_listShownAtSave.Clear();
			_listShownAtSave.AddRange(_dictShown.Select(x => (x.Key,x.Value.Value,x.Value.ValueStored)));
			_hasWrittenAtSave=HasWritten;
		}

		///<summary>MA-ROUTE-PREFS: the save was collected into one request and is not done (a page refused, or the OpenPMS API did): what it changed counts as not saved, so that
		///the next Save sends it again.</summary>
		public void UndoSave() {
			_listConflicts.Clear();
			foreach((string key,string value,string? valueStored) in _listShownAtSave) {
				_dictShown[key].Value=value;
				_dictShown[key].ValueStored=valueStored;
			}
			HasWritten=_hasWrittenAtSave;
		}

		///<summary>After the last page: writes the user's values over the other computer's when isMine, else leaves the other computer's.</summary>
		public void SaveConflicts(bool isMine) {
			List<Conflict> listConflicts=_listConflicts.ToList();
			_listConflicts.Clear();
			if(!isMine) {
				return;
			}
			foreach(Conflict conflict in listConflicts) {
				Write(conflict.Key,conflict.ValueNew,conflict.FuncGetStored,conflict.FuncWrite);
			}
		}
		#endregion The window's steps

		///<summary>The value the box showed when the window opened, or the stored one when it was not recorded.</summary>
		public string GetShown(PrefName prefName) {
			if(_dictShown.TryGetValue(prefName.ToString(),out Shown? shown)) {
				return shown.Value;
			}
			return PrefC.GetString(prefName);
		}

		///<summary>One setting, or several that are saved together under one key. valueNew: what the box or boxes show, as one text that is compared
		///with what they showed. funcGetStored: the stored value or values, as one text. funcWrite: writes them and returns true when something
		///changed. label: the setting as the window names it. Returns true when it was written now. isProgramOwn: preferences that stay with the program (MA-ROUTE-PREFS): while
		///the window's save is collected for the OpenPMS API, they are written once that is done.</summary>
		public bool Save(string key,string valueNew,Func<string?> funcGetStored,Func<bool> funcWrite,string label,bool isProgramOwn=false) {
			if(isProgramOwn && Api.PreferencesArea.PreferenceSave.IsCollecting) {
				Func<bool> funcWriteOwn=funcWrite;
				funcWrite=() => {
					Api.PreferencesArea.PreferenceSave.AfterSaved(() => funcWriteOwn());
					return true;
				};
			}
			if(IsRecording) {
				_dictShown[key]=new Shown { Value=valueNew,ValueStored=funcGetStored(),Text=(_page=="" ? "" : _page+": ")+GetPlain(label) };
				return false;
			}
			if(!_dictShown.TryGetValue(key,out Shown? shown)) {
				return Write(key,valueNew,funcGetStored,funcWrite);
			}
			if(shown.Value==valueNew) {
				return false;//not changed here: whatever is stored now stays
			}
			string? valueStored=funcGetStored();
			if(valueStored!=shown.ValueStored && valueStored!=valueNew) {
				_listConflicts.Add(new Conflict { Key=key,ValueNew=valueNew,FuncGetStored=funcGetStored,FuncWrite=funcWrite,
					Text=shown.Text });
				return false;
			}
			return Write(key,valueNew,funcGetStored,funcWrite);
		}

		private bool Write(string key,string valueNew,Func<string?> funcGetStored,Func<bool> funcWrite) {
			bool isWritten=funcWrite();
			HasWritten|=isWritten;
			if(_dictShown.TryGetValue(key,out Shown? shown)) {//Save can be pressed again when a later page was refused
				shown.Value=valueNew;
				shown.ValueStored=funcGetStored();
			}
			return isWritten;
		}

		#region Preferences
		public bool UpdateBool(PrefName prefName,bool value,string label,Action? actionWritten=null) {
			return SavePref(prefName,POut.Bool(value),() => Prefs.UpdateBool(prefName,value),label,actionWritten);
		}

		public bool UpdateInt(PrefName prefName,int value,string label,Action? actionWritten=null) {
			return UpdateLong(prefName,value,label,actionWritten);
		}

		public bool UpdateByte(PrefName prefName,byte value,string label) {
			return UpdateLong(prefName,value,label);
		}

		public bool UpdateLong(PrefName prefName,long value,string label,Action? actionWritten=null) {
			return SavePref(prefName,POut.Long(value),() => Prefs.UpdateLong(prefName,value),label,actionWritten);
		}

		public bool UpdateString(PrefName prefName,string value,string label,Action? actionWritten=null) {
			return SavePref(prefName,value,() => Prefs.UpdateString(prefName,value),label,actionWritten);
		}

		///<summary>doRounding and doUseEnUSFormat: as Prefs.UpdateDouble.</summary>
		public bool UpdateDouble(PrefName prefName,double value,string label,bool doRounding=true,bool doUseEnUSFormat=false) {
			return SavePref(prefName,POut.Double(value,doRounding,doUseEnUSFormat),() => Prefs.UpdateDouble(prefName,value,doRounding,doUseEnUSFormat),label);
		}

		public bool UpdateYN(PrefName prefName,System.Windows.Forms.CheckState checkState,string label) {
			return SavePref(prefName,checkState.ToString(),() => Prefs.UpdateYN(prefName,checkState),label);
		}

		///<summary>For a preference stored as a date with a time of which only the time counts. The same time on another date is no change: the
		///stored date is the day it was saved.</summary>
		public bool UpdateTime(PrefName prefName,DateTime value,string label) {
			return SavePref(prefName,GetTimeText(value),() => GetTimeText(PrefC.GetDateT(prefName))!=GetTimeText(value) && Prefs.UpdateDateT(prefName,value),label);
		}

		private bool SavePref(PrefName prefName,string valueNew,Func<bool> funcWrite,string label,Action? actionWritten=null) {
			return Save(prefName.ToString(),valueNew,() => Prefs.IsValueKnown(prefName.ToString()) ? PrefC.GetRawFilled(prefName.ToString(),null) : "",() => {//one that was not told is empty in the window, too
				if(!funcWrite()) {
					return false;
				}
				if(actionWritten!=null) {
					Api.PreferencesArea.PreferenceSave.AfterSaved(actionWritten);
				}
				return true;
			},label);
		}

		///<summary>The time as a text to compare, blank for none (0001-01-01). To the second, as it is stored.</summary>
		public static string GetTimeText(DateTime dateTime) {
			Meth.NoCheckMiddleTierRole();
			return dateTime==DateTime.MinValue ? "" : dateTime.ToString("HH:mm:ss",CultureInfo.InvariantCulture);
		}
		#endregion Preferences

		///<summary>The question about the conflicts. Yes writes the user's values.</summary>
		public static string GetConflictQuestion(List<string> listConflicts) {
			Meth.NoCheckMiddleTierRole();
			return Lans.g("FormPreferences","Another computer changed these settings while this window was open, and you changed them as well:")+"\r\n\r\n"
				+string.Join("\r\n",listConflicts.Distinct())+"\r\n\r\n"
				+Lans.g("FormPreferences","Save your values over the other computer's? No keeps the other computer's.");
		}

		///<summary>A label on one line, without its mark for the keyboard and without the colon at its end.</summary>
		private static string GetPlain(string label) {
			return string.Join(" ",(label??"").Split(new[] { '\r','\n' },StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim())).Trim().TrimEnd(':');
		}

		private class Shown {
			public string Value="";
			public string? ValueStored;
			///<summary>"page: setting", as the window names them.</summary>
			public string Text="";
		}

		private class Conflict {
			public string Key="";
			public string ValueNew="";
			public string Text="";
			public Func<string?> FuncGetStored=() => null;
			public Func<bool> FuncWrite=() => false;
		}
	}
}
