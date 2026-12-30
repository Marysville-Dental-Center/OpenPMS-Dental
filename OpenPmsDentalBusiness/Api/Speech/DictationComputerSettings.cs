// SCRIBE-1d (docs/specs/scribe-1-dictation.md, section 8): what Setup > Chart > Dictation keeps outside the OpenPMS API. This computer's microphone, shortcut key
// and tones are in dictation.xml beside the softphone's audio devices (%LOCALAPPDATA%\OpenPMS-Dental, SoftphoneAudioSettings): screens, microphones
// and foot pedals belong to a computer. Press to start or hold to talk, what the user sees first of a text to check, and the auto note they filled last
// (SCRIBE-3) are the user's own and follow them to every computer: rows of the program's own settings table (forksetting), one per user, never one of
// Open Dental's tables.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Xml;
using System.Xml.Linq;
using CodeBase;
using OpenPmsDentalBusiness.Softphone;

namespace OpenPmsDentalBusiness.Api.Speech {
	///<summary>Dictation's settings of this computer, as last saved. Load again after Setup > Chart > Dictation closed.</summary>
	public sealed class DictationComputerSettings {
		public const string FileName="dictation.xml";
		///<summary>Longer than any ID Windows gives a sound device.</summary>
		public const int MaxIdLength=400;
		///<summary>As the API keeps a device's key.</summary>
		public const int MaxKeyLength=200;
		public const int MaxShortcutLength=40;
		///<summary>SCRIBE-5b: PerioPauseMinutes is 0 (never) to so many.</summary>
		public const int MaxPerioPauseMinutes=60;
		public const int DefaultPerioPauseMinutes=5;
		private const int _maxFileBytes=16*1024;
		private const string _root="Dictation";

		///<summary>Windows' ID of the microphone chosen, "" for Windows' default. Record with GetDeviceId's: an ID can change on the computer.</summary>
		public string MicrophoneDeviceId { get; set; }="";
		///<summary>The microphone's DictationMicrophone.DeviceKey, "" when Windows gives none: finds it again when its ID changed.</summary>
		public string MicrophoneDeviceKey { get; set; }="";
		///<summary>The key that presses Dictate, as DictationShortcut writes it ("Ctrl+Shift+D", "F13"); "" for none. DictationShortcut.Parse gives the
		///Keys to compare with a key message's.</summary>
		public string ShortcutKey { get; set; }="";
		public bool AreTonesOn { get; set; }=true;
		///<summary>SCRIBE-5b: after so many minutes without a reading voice charting, in the Perio Chart and of an exam, pauses itself; 0 for never.</summary>
		public int PerioPauseMinutes { get; set; }=DefaultPerioPauseMinutes;

		///<summary>%LOCALAPPDATA%\OpenPMS-Dental\dictation.xml.</summary>
		public static string GetDefaultPath() {
			return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),ProgramNames.LocalAppDataFolderName,FileName);
		}

		///<summary>This computer's settings; the defaults when nothing was saved or the file cannot be read (the log says so). Never throws.</summary>
		public static DictationComputerSettings Load() {
			return Load(GetDefaultPath());
		}

		///<summary>As Load, from a file (the tests' own).</summary>
		public static DictationComputerSettings Load(string path) {
			try {
				if(!File.Exists(path)) {
					return new DictationComputerSettings();
				}
				XElement root=SoftphoneXml.Load(path,_maxFileBytes,_root);
				DictationComputerSettings dictationComputerSettings=new DictationComputerSettings {
					MicrophoneDeviceId=SoftphoneXml.Child(root,"MicrophoneDeviceId"),
					MicrophoneDeviceKey=SoftphoneXml.Child(root,"MicrophoneDeviceKey"),
					ShortcutKey=SoftphoneXml.Child(root,"ShortcutKey").Trim(),
					AreTonesOn=SoftphoneXml.Child(root,"Tones").Trim()!="false",
					PerioPauseMinutes=ParseMinutes(SoftphoneXml.Child(root,"PerioPauseMinutes").Trim()),
				};
				string problem=dictationComputerSettings.GetProblem();
				if(problem!="") {
					ApiLog.Write("Dictation: this computer's settings are not used: "+problem);
					return new DictationComputerSettings();
				}
				return dictationComputerSettings;
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException || ex is XmlException || ex is InvalidDataException) {
				ApiLog.Write("Dictation: this computer's settings could not be read: "+ex.GetType().Name);
				return new DictationComputerSettings();
			}
		}

		///<summary>Saves them for this computer. Throws ArgumentException for a value that cannot be kept, IOException or UnauthorizedAccessException.
		///</summary>
		public void Save() {
			Save(GetDefaultPath());
		}

		public void Save(string path) {
			string problem=GetProblem();
			if(problem!="") {
				throw new ArgumentException(problem);
			}
			string folder=Path.GetDirectoryName(path)??"";
			if(folder!="") {
				Directory.CreateDirectory(folder);
			}
			SoftphoneXml.Save(path,new XElement(_root,
				new XElement("MicrophoneDeviceId",MicrophoneDeviceId),
				new XElement("MicrophoneDeviceKey",MicrophoneDeviceKey),
				new XElement("ShortcutKey",ShortcutKey),
				new XElement("Tones",AreTonesOn ? "true" : "false"),
				new XElement("PerioPauseMinutes",PerioPauseMinutes.ToString(CultureInfo.InvariantCulture))));
		}

		///<summary>The default for a file saved before there was the setting, -1 for what is no number of minutes.</summary>
		private static int ParseMinutes(string text) {
			if(text=="") {
				return DefaultPerioPauseMinutes;
			}
			return int.TryParse(text,NumberStyles.None,CultureInfo.InvariantCulture,out int minutes) ? minutes : -1;
		}

		private string GetProblem() {
			if(MicrophoneDeviceId.Length>MaxIdLength || MicrophoneDeviceKey.Length>MaxKeyLength || MicrophoneDeviceId.Any(char.IsControl)
				|| MicrophoneDeviceKey.Any(char.IsControl))
			{
				return "The microphone's ID is too long or has control characters.";
			}
			if(ShortcutKey!="" && DictationShortcut.GetProblem(DictationShortcut.Parse(ShortcutKey))!="") {
				return "The shortcut key is not one that can be used.";
			}
			if(PerioPauseMinutes<0 || PerioPauseMinutes>MaxPerioPauseMinutes) {
				return "Voice perio can pause itself after 1 to "+MaxPerioPauseMinutes+" minutes, or 0 for never.";
			}
			return "";
		}

		///<summary>The microphone chosen among those connected: by its ID, else by its key (the ID changed); null when it is not connected, or when
		///Windows' default is chosen.</summary>
		public DictationMicrophone? FindMicrophone(IReadOnlyList<DictationMicrophone> listConnected) {
			if(MicrophoneDeviceId=="" && MicrophoneDeviceKey=="") {
				return null;
			}
			return listConnected.FirstOrDefault(x => string.Equals(x.DeviceId,MicrophoneDeviceId,StringComparison.Ordinal))
				??listConnected.FirstOrDefault(x => MicrophoneDeviceKey!="" && string.Equals(x.DeviceKey,MicrophoneDeviceKey,StringComparison.Ordinal));
		}

		///<summary>The ID to record with now ("" for Windows' default): what DictationDevices.ChooseMicrophone and DictationButtonContext take as the
		///computer's own.</summary>
		public string GetDeviceId(IReadOnlyList<DictationMicrophone> listConnected) {
			return FindMicrophone(listConnected)?.DeviceId??"";
		}

		#region The user's own
		private const string _keyHoldToTalk="DictationHoldToTalk";
		private const string _keyShowFirst="DictationShowFirst";
		private const string _keyTemplate="DictationTemplate";

		///<summary>Whether Dictate records while it is held (true), or from one press to the next (false, the default). Reads the database: call it on a
		///background thread. A database that does not answer reads as false.</summary>
		public static bool GetIsHoldToTalk(long userNum) {
			if(userNum<=0) {
				return false;
			}
			try {
				return ForkSettings.GetValue(GetKeyHoldToTalk(userNum))=="1";
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("Dictation: press or hold could not be read: "+ex.GetType().Name);//a database message can quote values
				return false;
			}
		}

		///<summary>Keeps it for the user on every computer. No permission and no log entry: it is the user's own, as the size of a window is. Throws an
		///ApplicationException in staff words. Call it on a background thread.</summary>
		public static void SetIsHoldToTalk(long userNum,bool isHold) {
			SetUserValue(userNum,GetKeyHoldToTalk(userNum),isHold ? "1" : "0","0","press or hold","whether you press or hold Dictate");
		}

		///<summary>Saves a value of the user's own. valueDefault: what no row means.</summary>
		private static void SetUserValue(long userNum,string key,string valueNew,string valueDefault,string whatLogged,string whatSaid) {
			if(userNum<=0) {
				throw new ArgumentException("No user is signed in.",nameof(userNum));
			}
			//Twice: the same user can save on another computer between the read and the write.
			try {
				for(int i=0;i<2;i++) {
					string? valueOld=ForkSettings.GetValue(key);
					if((valueOld??valueDefault)==valueNew || ForkSettings.UpdateOwnValueIfUnchanged(key,valueOld,valueNew)) {
						return;
					}
				}
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("Dictation: "+whatLogged+" could not be saved: "+ex.GetType().Name);//a database message can quote values
				throw new ApplicationException("The database did not take "+whatSaid+". Try again.",ex);
			}
			throw new ApplicationException("The setting was changed on another computer at the same time. Save it again.");
		}

		///<summary>SCRIBE-3: what the user sees first of a text to check while the practice has drafts on, and the auto note they filled last. Reads the database:
		///call it on a background thread. A database that does not answer reads as As Dictated and none.</summary>
		public static DictationDraftChoice GetDraftChoice(long userNum) {
			if(userNum<=0) {
				return new DictationDraftChoice();
			}
			try {
				Dictionary<string,string> dictValues=ForkSettings.GetValues(new[] { GetKeyShowFirst(userNum),GetKeyTemplate(userNum) });
				DictationView dictationView=dictValues.TryGetValue(GetKeyShowFirst(userNum),out string? view) && Enum.TryParse(view,out DictationView viewKept)
					&& Enum.IsDefined(viewKept) ? viewKept : DictationView.AsDictated;
				AutoNote? autoNote=dictValues.TryGetValue(GetKeyTemplate(userNum),out string? template)
					&& long.TryParse(template,NumberStyles.None,CultureInfo.InvariantCulture,out long autoNoteNum) ? GetAutoNote(autoNoteNum) : null;
				return new DictationDraftChoice(dictationView,autoNote?.AutoNoteNum??0,autoNote?.AutoNoteName??"");
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("Dictation: what is shown first could not be read: "+ex.GetType().Name);
				return new DictationDraftChoice();
			}
		}

		///<summary>One of the practice's auto notes, null when it is gone. In the background: the cache may have to be read.</summary>
		public static AutoNote? GetAutoNote(long autoNoteNum) {
			return AutoNotes.GetWhere(x => x.AutoNoteNum==autoNoteNum).FirstOrDefault();
		}

		///<summary>As SetIsHoldToTalk.</summary>
		public static void SetShowFirst(long userNum,DictationView dictationView) {
			SetUserValue(userNum,GetKeyShowFirst(userNum),dictationView.ToString(),DictationView.AsDictated.ToString(),"what is shown first","what you see first");
		}

		///<summary>The auto note the user filled last. As SetIsHoldToTalk.</summary>
		public static void SetTemplate(long userNum,long autoNoteNum) {
			SetUserValue(userNum,GetKeyTemplate(userNum),autoNoteNum.ToString(CultureInfo.InvariantCulture),"0","the template last used","the template you used last");
		}

		///<summary>The user's rows in forksetting: "DictationShowFirst12" (a DictationView) and "DictationTemplate12" (an AutoNoteNum).</summary>
		public static string GetKeyShowFirst(long userNum) {
			return _keyShowFirst+userNum.ToString(CultureInfo.InvariantCulture);
		}

		public static string GetKeyTemplate(long userNum) {
			return _keyTemplate+userNum.ToString(CultureInfo.InvariantCulture);
		}

		///<summary>The user's row in forksetting: "DictationHoldToTalk12".</summary>
		public static string GetKeyHoldToTalk(long userNum) {
			return _keyHoldToTalk+userNum.ToString(CultureInfo.InvariantCulture);
		}
		#endregion The user's own
	}

	///<summary>The shortcut key as it is kept and shown, the same text in every language: "F13", "Ctrl+Shift+D".</summary>
	public static class DictationShortcut {
		private const Keys _modifiers=Keys.Control | Keys.Shift | Keys.Alt;
		private const string _textWhichKeys="Use a letter or digit together with Ctrl and Shift, or one of the keys F13 to F24 (a foot pedal can send those).";
		///<summary>The main window's menu has them.</summary>
		private static readonly Keys[] _arrayTaken=new[] { Keys.Control | Keys.Shift | Keys.C,Keys.Control | Keys.Shift | Keys.F,
			Keys.Control | Keys.Shift | Keys.W };

		///<summary>The Keys of a text, modifiers and one key, as a key message carries them (Form.ProcessCmdKey's keyData); Keys.None for "" or a text
		///that is not one.</summary>
		public static Keys Parse(string? text) {
			string[] arrayParts=(text??"").Trim().Split('+');
			if(arrayParts.Length>4) {
				return Keys.None;
			}
			Keys keys=Keys.None;
			for(int i=0;i<arrayParts.Length-1;i++) {
				Keys modifier=arrayParts[i]=="Ctrl" ? Keys.Control : arrayParts[i]=="Shift" ? Keys.Shift : arrayParts[i]=="Alt" ? Keys.Alt : Keys.None;
				if(modifier==Keys.None || (keys & modifier)!=0) {
					return Keys.None;
				}
				keys|=modifier;
			}
			Keys key=ParseKey(arrayParts[arrayParts.Length-1]);
			return key==Keys.None ? Keys.None : keys | key;
		}

		///<summary>The text of a key message's Keys, "" for a key that has none here.</summary>
		public static string Format(Keys keys) {
			string text=FormatKey(keys & Keys.KeyCode);
			if(text=="") {
				return "";
			}
			return ((keys & Keys.Control)!=0 ? "Ctrl+" : "")+((keys & Keys.Alt)!=0 ? "Alt+" : "")+((keys & Keys.Shift)!=0 ? "Shift+" : "")+text;
		}

		///<summary>Why the keys cannot be the shortcut, in staff words; "" when they can: a letter or digit with Ctrl and Shift, or F13 to F24. Ctrl or Alt
		///alone are the note box's and the menus', Ctrl with Alt types on many keyboards, and F1 to F12 are the modules'.</summary>
		public static string GetProblem(Keys keys) {
			Keys key=keys & Keys.KeyCode;
			Keys modifiers=keys & ~Keys.KeyCode;
			if(FormatKey(key)=="" || (modifiers & ~_modifiers)!=0) {
				return _textWhichKeys;
			}
			if(_arrayTaken.Contains(keys)) {
				return Format(keys)+" already does something else in Open PMS. Choose another key.";
			}
			if(key>=Keys.F1 && key<=Keys.F12) {
				return "The Appointments and Chart modules use F1 to F12. "+_textWhichKeys;
			}
			return IsFunctionKey(key) || modifiers==(Keys.Control | Keys.Shift) ? "" : _textWhichKeys;
		}

		private static bool IsFunctionKey(Keys key) {
			return key>=Keys.F1 && key<=Keys.F24;
		}

		private static string FormatKey(Keys key) {
			if(IsFunctionKey(key)) {
				return "F"+((int)key-(int)Keys.F1+1).ToString(CultureInfo.InvariantCulture);
			}
			if(key>=Keys.A && key<=Keys.Z) {
				return ((char)('A'+(key-Keys.A))).ToString();
			}
			if(key>=Keys.D0 && key<=Keys.D9) {
				return ((char)('0'+(key-Keys.D0))).ToString();
			}
			return "";
		}

		private static Keys ParseKey(string text) {
			if(text.Length==1 && text[0]>='A' && text[0]<='Z') {
				return Keys.A+(text[0]-'A');
			}
			if(text.Length==1 && text[0]>='0' && text[0]<='9') {
				return Keys.D0+(text[0]-'0');
			}
			if(text.Length>=2 && text.Length<=3 && text[0]=='F' && int.TryParse(text.Substring(1),NumberStyles.None,CultureInfo.InvariantCulture,out int number)
				&& number>=1 && number<=24 && text=="F"+number.ToString(CultureInfo.InvariantCulture))
			{
				return Keys.F1+(number-1);
			}
			return Keys.None;
		}
	}
}
