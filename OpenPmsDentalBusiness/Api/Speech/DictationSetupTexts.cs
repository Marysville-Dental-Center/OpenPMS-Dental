// SCRIBE-1d (docs/specs/scribe-1-dictation.md, section 8): what Setup > Dictation says: the microphones to choose from and what Test found, the
// providers' devices and their buttons, whether dictation is on, who may review for whom, how the transcription computer is, and what the API's
// refusals mean to staff. A record is named, never numbered; a provider hidden since is named and marked. Texts of devices and of the API are cleaned
// and bounded. No window, no device; only GetFolderProblem reaches the share.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace OpenPmsDentalBusiness.Api.Speech {
	///<summary>The Transcription Computer tab's lines.</summary>
	public sealed class DictationComputerLines {
		public string State { get; internal set; }="";
		///<summary>Something is wrong: it is off, or it cannot reach the folder.</summary>
		public bool IsStateWarning { get; internal set; }
		public string RunsOn { get; internal set; }="";
		public bool IsRunsOnWarning { get; internal set; }
		public string Model { get; internal set; }="";
		public string Version { get; internal set; }="";
		public string RunningSince { get; internal set; }="";
		public string LastHeard { get; internal set; }="";
		public string Waiting { get; internal set; }="";
		public string Oldest { get; internal set; }="";
	}

	///<summary>A line of This Computer's microphones.</summary>
	public sealed class DictationMicrophoneItem {
		public string Text { get; internal set; }="";
		///<summary>Null for Windows' default and for one not connected.</summary>
		public DictationMicrophone? Microphone { get; internal set; }
		///<summary>The microphone kept is not connected now: it stays chosen.</summary>
		public bool IsNotConnected { get; internal set; }
	}

	public static class DictationSetupTexts {
		///<summary>What the transcription needs, in Hz.</summary>
		public const int SampleRateNeeded=16000;
		private const string _notKnown="Not known";
		private static readonly Regex _regexItem=new Regex(@"^Items\[(\d{1,4})\](?:\.Buttons\[(\d{1,4})\])?",RegexOptions.CultureInvariant);
		private static readonly IReadOnlyDictionary<string,string> _dictKeyTexts=new Dictionary<string,string>(StringComparer.Ordinal) {
			{ "PageUp","Page Up" },{ "PageDown","Page Down" },{ "CapsLock","Caps Lock" },{ "PrintScreen","Print Screen" },{ "NumLock","Num Lock" },
			{ "ScrollLock","Scroll Lock" },{ "Left","Left Arrow" },{ "Right","Right Arrow" },{ "Up","Up Arrow" },{ "Down","Down Arrow" },
			{ "VolumeUp","Volume Up" },{ "VolumeDown","Volume Down" },{ "VolumeMute","Mute" },{ "MediaNext","Next Track" },
			{ "MediaPrevious","Previous Track" },{ "MediaStop","Stop" },{ "MediaPlayPause","Play/Pause" },{ "NumEnter","Number pad Enter" },
			{ "NumAdd","Number pad +" },{ "NumSubtract","Number pad -" },{ "NumMultiply","Number pad *" },{ "NumDivide","Number pad /" },
			{ "NumDecimal","Number pad ." },{ "BrowserBack","Browser Back" },{ "BrowserForward","Browser Forward" },{ "BrowserHome","Browser Home" },
		};
		///<summary>The media buttons remotes have, by their number in the HID tables (page 0x0C).</summary>
		private static readonly IReadOnlyDictionary<string,string> _dictConsumerTexts=new Dictionary<string,string>(StringComparer.Ordinal) {
			{ "00B0","Play" },{ "00B1","Pause" },{ "00B2","Record" },{ "00B3","Fast Forward" },{ "00B4","Rewind" },{ "00B5","Next Track" },
			{ "00B6","Previous Track" },{ "00B7","Stop" },{ "00CD","Play/Pause" },{ "00CF","Voice Command" },{ "00E2","Mute" },{ "00E9","Volume Up" },
			{ "00EA","Volume Down" },{ "0223","Home" },{ "0224","Back" },{ "0225","Forward" },
		};

		///<summary>What a tab says to a user who may only look.</summary>
		public static string GetReadOnlyNote() {
			return "Only a user with the permission "+GroupPermissions.GetDesc(EnumPermType.SecurityAdmin)+" can change this.";
		}

		///<summary>A device's name, bounded, for a line of the program's own words.</summary>
		public static string CleanName(string? name) {
			string text=ApiTransport.CleanText(name,100);
			return text=="" ? "Unknown device" : text;
		}

		#region This computer
		///<summary>Windows' default, then those connected; the one kept last, "not connected", when it is not there. indexSelected: the one kept.</summary>
		public static List<DictationMicrophoneItem> GetMicrophoneItems(IReadOnlyList<DictationMicrophone> listConnected,
			DictationComputerSettings dictationComputerSettings,out int indexSelected)
		{
			DictationMicrophone? dictationMicrophoneDefault=listConnected.FirstOrDefault(x => x.IsDefault);
			List<DictationMicrophoneItem> listItems=new List<DictationMicrophoneItem> { new DictationMicrophoneItem {
				Text="Windows' default"+(dictationMicrophoneDefault==null ? "" : ": "+CleanName(dictationMicrophoneDefault.Name)) } };
			listItems.AddRange(listConnected.Select(x => new DictationMicrophoneItem { Text=CleanName(x.Name),Microphone=x }));
			indexSelected=0;
			if(dictationComputerSettings.MicrophoneDeviceId=="" && dictationComputerSettings.MicrophoneDeviceKey=="") {
				return listItems;
			}
			DictationMicrophone? dictationMicrophone=dictationComputerSettings.FindMicrophone(listConnected);
			if(dictationMicrophone==null) {
				listItems.Add(new DictationMicrophoneItem { Text="The microphone chosen before (not connected)",IsNotConnected=true });
				indexSelected=listItems.Count-1;
			}
			else {
				indexSelected=listItems.FindIndex(x => x.Microphone==dictationMicrophone);
			}
			return listItems;
		}

		///<summary>What Test found: the device's own sample rate (0: not known), with a warning when it is too low, or that nothing was heard.</summary>
		public static string GetTestText(int sampleRate,float peakLevel,out bool isWarning) {
			if(peakLevel<=DictationJobFlow.LevelFloor) {
				isWarning=true;
				return "Nothing was heard. Check that the microphone is on and not muted, and that the right one is chosen.";
			}
			isWarning=sampleRate>0 && sampleRate<SampleRateNeeded;
			if(sampleRate<=0) {
				return "The microphone works. It is played back now.";
			}
			string rate=FormatRate(sampleRate);
			return isWarning ? "The microphone works, but gives only "+rate+"; dictation needs "+FormatRate(SampleRateNeeded)+". With less, more words are "
				+"misheard: use another microphone if you can. It is played back now."
				: "The microphone works and gives "+rate+", which is enough for dictation. It is played back now.";
		}

		///<summary>What is said of a microphone about to be assigned; "" when its sample rate is enough or not known.</summary>
		public static string GetRateAdvice(int sampleRate) {
			return sampleRate<=0 || sampleRate>=SampleRateNeeded ? "" : "This microphone gives only "+FormatRate(sampleRate)+"; dictation needs "
				+FormatRate(SampleRateNeeded)+". More words are misheard with it.";
		}

		private static string FormatRate(int sampleRate) {
			return sampleRate.ToString("N0",CultureInfo.CurrentCulture)+" Hz";
		}
		#endregion This computer

		#region Providers' devices
		///<summary>The buttons' names as staff read them: "F13", "Play/Pause", "Number pad 7".</summary>
		public static string GetButtonText(string button) {
			string name=ApiTransport.CleanText(button,40);
			if(name.StartsWith("Key.",StringComparison.Ordinal)) {
				name=name.Substring(4);
				if(_dictKeyTexts.TryGetValue(name,out string? textKey)) {
					return textKey;
				}
				if(name.Length==4 && name.StartsWith("Num",StringComparison.Ordinal)) {
					return "Number pad "+name.Substring(3);
				}
				return name.StartsWith("SC",StringComparison.Ordinal) || name.StartsWith("VK",StringComparison.Ordinal) ? "Button "+name.Substring(2) : name;
			}
			if(name.StartsWith("Consumer.",StringComparison.Ordinal)) {
				name=name.Substring(9);
				return _dictConsumerTexts.TryGetValue(name,out string? textConsumer) ? textConsumer : "Media button "+name;
			}
			return name;
		}

		///<summary>An action as the lists offer it; the modes that are not in this version say so.</summary>
		public static string GetActionText(string action) {
			string text=SpeechButtonActions.GetText(ApiTransport.CleanText(action,40));
			return SpeechButtonActions.IsMode(action) && !SpeechButtonActions.ModesHere.Contains(action) ? text+" (coming in a later version)" : text;
		}

		public static string GetKindText(string kind) {
			return kind==DictationDevices.KindMicrophone ? "Microphone" : kind==DictationDevices.KindButtons ? "Buttons" : ApiTransport.CleanText(kind,40);
		}

		///<summary>"F13 Note, F14 Pause"; a button device without any says so.</summary>
		public static string GetButtonsText(SpeechDevice speechDevice) {
			if(speechDevice.Buttons.Count==0) {
				return speechDevice.Kind==DictationDevices.KindButtons ? "No button set" : "";
			}
			return string.Join(", ",speechDevice.Buttons.Take(DictationDevices.MaxButtons).Select(x => GetButtonText(x.Button)+" "
				+SpeechButtonActions.GetText(ApiTransport.CleanText(x.Action,40))));
		}

		///<summary>Whether the key is a device's own (an address or a serial number), not only its model's.</summary>
		public static bool IsKeyUnique(string deviceKey) {
			return !deviceKey.StartsWith("name:",StringComparison.Ordinal);
		}

		///<summary>A device as the list names it, marked when Windows knows it only by its model.</summary>
		public static string GetDeviceText(SpeechDevice speechDevice) {
			return CleanName(speechDevice.Name)+(IsKeyUnique(speechDevice.DeviceKey) ? "" : " (model only)");
		}

		///<summary>Whether a device is connected to this computer. Windows lists the microphones; a button device is known to be there when it is pressed.
		///</summary>
		public static string GetConnectedText(SpeechDevice speechDevice,IReadOnlyList<DictationMicrophone> listConnected) {
			return speechDevice.Kind!=DictationDevices.KindMicrophone ? "Not known" : listConnected.Any(x => x.DeviceKey==speechDevice.DeviceKey) ? "Yes" : "No";
		}

		///<summary>The line under the list.</summary>
		public static string GetDevicesNote(IReadOnlyList<SpeechDevice> listDevices,bool canChange) {
			string note=!canChange ? GetReadOnlyNote() : listDevices.Count==0 ? "No device yet. Connect the microphone a provider wears to this computer and add it, "
				+"then their buttons. Every computer of the practice then knows them." : "Every computer of the practice knows these devices. Each change is saved "
				+"at once.";
			return listDevices.All(x => IsKeyUnique(x.DeviceKey)) ? note : note+" Model only: Windows cannot tell it from another of the same model.";
		}

		///<summary>What is said of a device that Windows knows only by its model; "" for any other.</summary>
		public static string GetModelAdvice(string deviceKey) {
			return IsKeyUnique(deviceKey) ? "" : "Windows knows this device only by its model: any other of the same model counts as this one. Give another "
				+"provider a different model.";
		}

		///<summary>A provider by name, marked when hidden.</summary>
		public static string GetProviderText(IReadOnlyList<ApiSettingChoice> listProviders,long provNum) {
			ApiSettingChoice? apiSettingChoice=listProviders.FirstOrDefault(x => x.Num==provNum);
			return apiSettingChoice==null ? "A provider this computer does not know" : apiSettingChoice.ToString();
		}

		///<summary>Those offered for a record: the ones not hidden, and those it has already.</summary>
		public static List<ApiSettingChoice> GetOffered(IReadOnlyList<ApiSettingChoice> listChoices,IReadOnlyCollection<long> numsHad) {
			return listChoices.Where(x => !x.IsHidden || numsHad.Contains(x.Num)).ToList();
		}

		///<summary>The list's order: by provider, then microphones before buttons, then by name.</summary>
		public static List<SpeechDevice> GetOrdered(IReadOnlyList<SpeechDevice> listDevices,IReadOnlyList<ApiSettingChoice> listProviders) {
			return listDevices.OrderBy(x => GetProviderText(listProviders,x.ProvNum),StringComparer.CurrentCultureIgnoreCase).ThenBy(x => x.ProvNum)
				.ThenBy(x => x.Kind==DictationDevices.KindMicrophone ? 0 : 1).ThenBy(x => x.Name,StringComparer.CurrentCultureIgnoreCase).ToList();
		}

		///<summary>The list with speechDeviceNew in the place of the device of the same key, or added. The list given is not changed.</summary>
		public static List<SpeechDevice> GetListWith(IReadOnlyList<SpeechDevice> listDevices,SpeechDevice speechDeviceNew) {
			List<SpeechDevice> listNew=listDevices.ToList();
			int index=listNew.FindIndex(x => string.Equals(x.DeviceKey,speechDeviceNew.DeviceKey,StringComparison.Ordinal));
			if(index<0) {
				listNew.Add(speechDeviceNew);
			}
			else {
				listNew[index]=speechDeviceNew;
			}
			return listNew;
		}

		public static SpeechDevice Copy(SpeechDevice speechDevice) {
			return new SpeechDevice { DeviceKey=speechDevice.DeviceKey,Kind=speechDevice.Kind,Name=speechDevice.Name,ProvNum=speechDevice.ProvNum,
				Buttons=speechDevice.Buttons.Select(x => new SpeechDeviceButton { Button=x.Button,Action=x.Action }).ToList() };
		}

		///<summary>The action a button just learned starts with: Note when no other button of the device has it, else "" (staff choose).</summary>
		public static string GetActionNew(IEnumerable<SpeechDeviceButton> listButtons) {
			return listButtons.Any(x => x.Action==SpeechButtonActions.Note) ? "" : SpeechButtonActions.Note;
		}

		///<summary>A refusal of setSpeechDevices in staff words: each field the API names ("Items[1].DeviceKey") by the device's name in the list
		///sent.</summary>
		public static string GetDevicesSaveProblem(ApiException apiException,IReadOnlyList<SpeechDevice> listSent) {
			List<string> listLines=new List<string>();
			foreach(ApiFieldError apiFieldError in apiException.FieldErrors) {
				Match match=_regexItem.Match(apiFieldError.Field);
				SpeechDevice? speechDevice=match.Success ? GetAt(listSent,match.Groups[1].Value) : null;
				string name=speechDevice==null ? "" : CleanName(speechDevice.Name)+": ";
				switch(apiFieldError.Code!="" ? apiFieldError.Code : apiException.Code) {
					case "duplicate_device":
						listLines.Add(speechDevice==null ? "A device is in the list twice." : name+"this device is in the list twice.");
						break;
					case "duplicate_button":
						SpeechDeviceButton? speechDeviceButton=speechDevice==null || !match.Groups[2].Success ? null
							: GetAt(speechDevice.Buttons,match.Groups[2].Value);
						listLines.Add(name+(speechDeviceButton==null ? "a button" : "the button "+GetButtonText(speechDeviceButton.Button))+" is in the list twice.");
						break;
					case "no_such_provider":
						listLines.Add(name+"its provider is no longer in the practice. Choose another provider.");
						break;
					default:
						listLines.Add(name+apiFieldError.Message);
						break;
				}
			}
			return listLines.Count==0 ? apiException.Message : string.Join(Environment.NewLine,listLines.Distinct());
		}

		private static T? GetAt<T>(IReadOnlyList<T> list,string number) where T:class {
			return int.TryParse(number,NumberStyles.None,CultureInfo.InvariantCulture,out int index) && index<list.Count ? list[index] : null;
		}
		#endregion Providers' devices

		#region Practice
		///<summary>The Speech part with dictation's two settings first: on or off, and the folder. The others keep the catalog's order. SCRIBE-3: the setting
		///that turns drafts on says what then leaves the practice, in Edit Setting, whatever the catalog describes.</summary>
		public static ApiSettingsSection WithDictationFirst(ApiSettingsSection apiSettingsSection) {
			List<SystemSetting> listFirst=new List<SystemSetting>();
			foreach(string key in new[] { SpeechSetup.KeyEnabled,SpeechSetup.KeyDictationFolder }) {
				SystemSetting? systemSetting=apiSettingsSection.Entries.FirstOrDefault(x => x.Key==key);
				if(systemSetting!=null) {
					systemSetting.Order=int.MinValue+listFirst.Count;//the editor orders a group's rows by it, and the groups by their first entry
					listFirst.Add(systemSetting);
				}
			}
			SystemSetting? systemSettingDrafts=apiSettingsSection.Entries.FirstOrDefault(x => x.Key==SpeechSetup.KeyDraftsEnabled);
			if(systemSettingDrafts!=null) {
				systemSettingDrafts.Description=DictationDraftTexts.SettingDescription;
			}
			foreach(SystemSetting systemSetting in apiSettingsSection.Entries) {
				if(_dictVisitTexts.TryGetValue(systemSetting.Key,out (string label,string description) texts)) {
					systemSetting.Group=GroupVisits;
					systemSetting.Label=texts.label;
					systemSetting.Description=texts.description;
				}
			}
			apiSettingsSection.Entries=listFirst.Concat(apiSettingsSection.Entries.Where(x => !listFirst.Contains(x))).ToList();
			return apiSettingsSection;
		}

		public const string GroupVisits="Recorded visits";
		///<summary>SCRIBE-8b: the settings of recorded visits in the words staff read elsewhere, whatever the catalog says ("ambient recording"): what each does, and
		///that the texts are the practice's own.</summary>
		private static readonly IReadOnlyDictionary<string,(string label,string description)> _dictVisitTexts=
			new Dictionary<string,(string label,string description)>(StringComparer.Ordinal)
		{
			{ VisitSettings.KeyEnabled,("Record visits","Offers Record Visit in Edit Appointment and the Chart, for the appointment types chosen. "+VisitsLaw) },
			{ VisitSettings.KeyAppointmentTypes,("Appointment types recorded","Record Visit is offered at these types alone, for example consultations and new patient exams.") },
			{ VisitSettings.KeyConsentText,("Consent text","What the patient reads, or is read, and agrees to before their first recording. Your practice's own words. When you change it, "
				+"every patient is asked again.") },
			{ VisitSettings.KeyConsentVersion,("Consent text, times changed","An answer stands for the text it was given to.") },
			{ VisitSettings.KeyAnnouncement,("Announcement read aloud","Read aloud as each recording starts, so that it is in the recording; then everyone in the room is asked. Your practice's own words.") },
			{ VisitSettings.KeyResumeLine,("Said when it records again","The line to say when a paused recording goes on.") },
			{ VisitSettings.KeyMaxMinutes,("A recording stops after","The most a visit is recorded; staff are told 5 minutes before.") },
			{ VisitSettings.KeyAgreeSeconds,("Wait for \"Did everyone agree?\"","Besides the time the announcement takes to read. Without an answer the recording is then deleted.") },
			{ VisitSettings.KeyOtherPatientSeconds,("Pause after another patient is opened","Staff are asked at once whether to stop. Without an answer the recording is paused after this time.") },
		};

		///<summary>Whether dictation is on with the settings as saved, in one line under them.</summary>
		public static string GetPracticeNote(ApiSettingsEditor apiSettingsEditor) {
			ApiSettingRow? apiSettingRowEnabled=apiSettingsEditor.FindRow(SpeechSetup.KeyEnabled);
			if(apiSettingRowEnabled==null) {
				return "The OpenPMS API does not offer dictation yet.";
			}
			if(apiSettingsEditor.GetEditText(apiSettingRowEnabled)!="true") {
				return "Dictation is off.";
			}
			string folder=GetFolder(apiSettingsEditor.FindRow(SpeechSetup.KeyDictationFolder)?.Value);
			if(folder=="") {
				return "Dictation stays off until the dictation folder is named.";
			}
			return DictationFolder.TryParse(folder,out string problem)==null ? problem : "Dictation is on for users with the permission Dictate."
				+(AreDraftsOn(apiSettingsEditor) ? " "+DictationDraftTexts.SettingsNote : "");
		}

		///<summary>SCRIBE-8b: what the practice has to know of recorded visits, and what is missing before Record Visit is offered, with the settings as they are on
		///the screen; "" while they are off, or the API has none.</summary>
		public static string GetVisitsNote(ApiSettingsEditor apiSettingsEditor) {
			ApiSettingRow? apiSettingRow=apiSettingsEditor.FindRow(VisitSettings.KeyEnabled);
			if(apiSettingRow==null || apiSettingsEditor.GetEditText(apiSettingRow)!="true") {
				return "";
			}
			List<string> listMissing=new List<string>();
			if(!IsOn(apiSettingsEditor,SpeechSetup.KeyEnabled)) {
				listMissing.Add("dictation turned on");
			}
			if(!IsOn(apiSettingsEditor,SpeechSetup.KeyDraftsEnabled)) {
				listMissing.Add("drafts turned on");
			}
			if(IsEmpty(apiSettingsEditor,VisitSettings.KeyConsentText)) {
				listMissing.Add("your consent text");
			}
			if(IsEmpty(apiSettingsEditor,VisitSettings.KeyAnnouncement)) {
				listMissing.Add("your announcement");
			}
			if(IsEmpty(apiSettingsEditor,VisitSettings.KeyAppointmentTypes)) {
				listMissing.Add("the appointment types");
			}
			return (listMissing.Count==0 ? "Recording visits is on. " : "Record Visit is not offered yet. Missing: "+string.Join(", ",listMissing)+". ")+VisitsLaw;
		}

		///<summary>Also asked before it is turned on.</summary>
		public const string VisitsLaw="Recording laws differ by state, and many need everyone's consent: the consent text and the announcement are your practice's own. "
			+"Get legal advice on them.";
		public const string AskVisitsOn="Offer to record visits?\r\n\r\n"+VisitsLaw+"\r\n\r\nWhat is said in a recorded visit is transcribed in the practice, and its text then leaves "
			+"the practice as a draft's does: the OpenPMS API sends it to its language model provider, with the patient's name, birth date, numbers and address taken out. "
			+"The recording itself never leaves, and is deleted once its note is saved.";

		public static bool IsTurningVisitsOn(JsonObject jsonObjectChanges) {
			return jsonObjectChanges.TryGetPropertyValue(VisitSettings.KeyEnabled,out JsonNode? jsonNode) && jsonNode is JsonValue jsonValue
				&& jsonValue.TryGetValue(out bool isOn) && isOn;
		}

		private static bool IsOn(ApiSettingsEditor apiSettingsEditor,string key) {
			ApiSettingRow? apiSettingRow=apiSettingsEditor.FindRow(key);
			return apiSettingRow!=null && apiSettingsEditor.GetEditText(apiSettingRow)=="true";
		}

		private static bool IsEmpty(ApiSettingsEditor apiSettingsEditor,string key) {
			ApiSettingRow? apiSettingRow=apiSettingsEditor.FindRow(key);
			return apiSettingRow==null || (apiSettingRow.Value is JsonArray jsonArray ? jsonArray.Count==0 : (apiSettingRow.Value?.ToString()??"").Trim()=="");
		}

		///<summary>Whether the practice has drafts on, as the settings were read or saved; false when they are not there.</summary>
		public static bool AreDraftsOn(ApiSettingsEditor? apiSettingsEditor) {
			ApiSettingRow? apiSettingRow=apiSettingsEditor?.FindRow(SpeechSetup.KeyDraftsEnabled);
			return apiSettingRow!=null && !apiSettingRow.IsChanged && apiSettingsEditor!.GetEditText(apiSettingRow)=="true";
		}

		public static bool IsTurningDraftsOn(JsonObject jsonObjectChanges) {
			return jsonObjectChanges.TryGetPropertyValue(SpeechSetup.KeyDraftsEnabled,out JsonNode? jsonNode) && jsonNode is JsonValue jsonValue
				&& jsonValue.TryGetValue(out bool areOn) && areOn;
		}

		///<summary>What is wrong with a changed dictation folder before it is saved; "" when nothing: it is not among the changes, is cleared, or this
		///computer can make and delete a file there. isRefused: it is no shared folder's path, which the API refuses too; else staff may save it all the
		///same. funcTest: DictationFolder.GetTestProblem, which reaches the share.</summary>
		public static string GetFolderProblem(JsonObject jsonObjectChanges,Func<DictationFolder,string> funcTest,out bool isRefused) {
			isRefused=false;
			if(!jsonObjectChanges.TryGetPropertyValue(SpeechSetup.KeyDictationFolder,out JsonNode? jsonNode)) {
				return "";
			}
			string folder=GetFolder(jsonNode);
			if(folder=="") {
				return "";
			}
			DictationFolder? dictationFolder=DictationFolder.TryParse(folder,out string problem);
			if(dictationFolder==null) {
				isRefused=true;
				return problem;
			}
			return funcTest(dictationFolder);
		}

		private static string GetFolder(JsonNode? jsonNode) {
			return jsonNode is JsonValue jsonValue && jsonValue.TryGetValue(out string? text) ? (text??"").Trim() : "";
		}

		///<summary>The providers a user may review for, as the list shows them.</summary>
		public static string GetProvidersText(IReadOnlyList<ApiSettingChoice> listProviders,IEnumerable<long> provNums) {
			return string.Join("; ",provNums.Distinct().Select(x => GetProviderText(listProviders,x)));
		}

		public static string GetUserText(IReadOnlyList<ApiSettingChoice> listUsers,long userNum) {
			ApiSettingChoice? apiSettingChoice=listUsers.FirstOrDefault(x => x.Num==userNum);
			return apiSettingChoice==null ? "A user this computer does not know" : apiSettingChoice.ToString();
		}

		///<summary>A refusal of setSpeechReviewAssistants, each field by the user's name in the list sent.</summary>
		public static string GetAssistantsSaveProblem(ApiException apiException,IReadOnlyList<SpeechReviewAssistant> listSent,
			IReadOnlyList<ApiSettingChoice> listUsers)
		{
			List<string> listLines=new List<string>();
			foreach(ApiFieldError apiFieldError in apiException.FieldErrors) {
				Match match=_regexItem.Match(apiFieldError.Field);
				SpeechReviewAssistant? speechReviewAssistant=match.Success ? GetAt(listSent,match.Groups[1].Value) : null;
				listLines.Add((speechReviewAssistant==null ? "" : GetUserText(listUsers,speechReviewAssistant.UserNum)+": ")+apiFieldError.Message);
			}
			return listLines.Count==0 ? apiException.Message : string.Join(Environment.NewLine,listLines.Distinct());
		}
		#endregion Practice

		#region Transcription computer
		///<summary>The tab's lines. Times in the practice's zone and the current culture; ages by the server's clock.</summary>
		public static DictationComputerLines GetComputerLines(DictationComputerRead dictationComputerRead) {
			DictationComputerLines dictationComputerLines=new DictationComputerLines();
			ApiPracticeTime apiPracticeTime=dictationComputerRead.PracticeTime;
			SpeechTranscriber? speechTranscriber=dictationComputerRead.Transcriber;
			if(speechTranscriber!=null) {
				bool isOff=speechTranscriber.State=="Offline";
				bool isNever=isOff && speechTranscriber.DateTimeLastHeard==null;
				dictationComputerLines.State=isNever ? "No transcription computer has reported to the OpenPMS API yet. Recordings wait until one does."
					: DictationTexts.GetTranscriberState(speechTranscriber);
				dictationComputerLines.IsStateWarning=isOff || speechTranscriber.Problem=="FolderUnreachable";
				bool isCpu=false;
				dictationComputerLines.RunsOn=isOff ? "Not running" : OrNotKnown(DictationTexts.GetTranscriberDevice(speechTranscriber,out isCpu));
				dictationComputerLines.IsRunsOnWarning=isCpu;
				dictationComputerLines.Model=OrNotKnown(ApiTransport.CleanText(speechTranscriber.Model,100));
				dictationComputerLines.Version=OrNotKnown(ApiTransport.CleanText(speechTranscriber.Version,60));
				dictationComputerLines.RunningSince=isOff ? "Not running" : OrNotKnown(apiPracticeTime.Format(speechTranscriber.DateTimeStarted));
				dictationComputerLines.LastHeard=speechTranscriber.DateTimeLastHeard==null ? (isNever ? "Never" : _notKnown)
					: GetAge(speechTranscriber.ServerDateTime-speechTranscriber.DateTimeLastHeard.Value)+" ago ("
						+apiPracticeTime.Format(speechTranscriber.DateTimeLastHeard)+")";
			}
			SpeechQueue? speechQueue=dictationComputerRead.Queue;
			if(speechQueue==null) {
				dictationComputerLines.Waiting=_notKnown;
				dictationComputerLines.Oldest=_notKnown;
				return dictationComputerLines;
			}
			dictationComputerLines.Waiting=speechQueue.Waiting.ToString("N0",CultureInfo.CurrentCulture)
				+(speechQueue.Transcribing>0 ? ", and "+speechQueue.Transcribing.ToString("N0",CultureInfo.CurrentCulture)+" being transcribed" : "");
			dictationComputerLines.Oldest=speechQueue.OldestWaiting==null || speechQueue.Waiting<=0 ? "None"
				: "Has waited "+GetAge(speechQueue.ServerDateTime-speechQueue.OldestWaiting.Value)+" (since "+apiPracticeTime.Format(speechQueue.OldestWaiting)+")";
			return dictationComputerLines;
		}

		private static string OrNotKnown(string text) {
			return text=="" ? _notKnown : text;
		}

		///<summary>"less than a minute", "12 minutes", "3 hours", "2 days".</summary>
		public static string GetAge(TimeSpan age) {
			if(age<TimeSpan.FromMinutes(1)) {
				return "less than a minute";
			}
			int number=age.TotalHours<1 ? (int)age.TotalMinutes : age.TotalDays<1 ? (int)age.TotalHours : (int)age.TotalDays;
			string unit=age.TotalHours<1 ? "minute" : age.TotalDays<1 ? "hour" : "day";
			return number.ToString(CultureInfo.CurrentCulture)+" "+unit+(number==1 ? "" : "s");
		}
		#endregion Transcription computer
	}
}
