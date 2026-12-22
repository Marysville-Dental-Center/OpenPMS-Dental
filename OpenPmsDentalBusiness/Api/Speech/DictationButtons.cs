// SCRIBE-1 (docs/specs/scribe-1-dictation.md, section 7; scribing.md, 8.3): the worn microphone and its buttons, as rules without a device or a window.
// DictationDevices: whose a device is, which microphone is used and who speaks, and what Setup > Dictation may assign. DictationButtons: what a press
// does: starts its mode, ends it when it is under way, or ends another and starts its own; Pause, Undo, Back and Next Tooth act on the mode under way
// only. A press that cannot start says why and changes nothing: what is under way goes on. No button saves to a chart.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace OpenPmsDentalBusiness.Api.Speech {
	///<summary>A button's Action, as the API keeps it.</summary>
	public static class SpeechButtonActions {
		public const string Perio="Perio";
		public const string Observations="Observations";
		public const string Treatment="Treatment";
		public const string Note="Note";
		public const string Pause="Pause";
		public const string Undo="Undo";
		public const string Back="Back";
		public const string NextTooth="NextTooth";
		public static IReadOnlyList<string> All { get; }=Array.AsReadOnly(new[] { Perio,Observations,Treatment,Note,Pause,Undo,Back,NextTooth });

		///<summary>The modes this version has; the others can be assigned already.</summary>
		public static IReadOnlyList<string> ModesHere { get; }=Array.AsReadOnly(new[] { Note,Perio,Observations });

		///<summary>An action that starts and ends a mode.</summary>
		public static bool IsMode(string action) {
			return action==Perio || action==Observations || action==Treatment || action==Note;
		}

		public static string GetText(string action) {
			return action==NextTooth ? "Next Tooth" : action;
		}
	}

	///<summary>The microphone a dictation uses, and who speaks into it.</summary>
	public sealed class DictationMicrophoneChoice {
		///<summary>Windows' own ID, "" for Windows' default.</summary>
		public string DeviceId { get; internal set; }="";
		///<summary>The provider the microphone, or the buttons pressed, are assigned to; 0 when neither is: the appointment's then, else the patient's
		///primary provider.</summary>
		public long ProvNum { get; internal set; }
		///<summary>Why nothing starts, in staff words; "" otherwise.</summary>
		public string Problem { get; internal set; }="";
	}

	public static class DictationDevices {
		public const string KindMicrophone="Microphone";
		public const string KindButtons="Buttons";
		public const int MaxDevices=200;
		public const int MaxButtons=40;
		public const string TextNotTheirMicrophone="The microphone connected here and the buttons pressed are assigned to different providers. Connect both "
			+"devices of one provider.";
		private static readonly Regex _regexButton=new Regex("^[A-Za-z0-9_.:-]{1,40}$",RegexOptions.CultureInvariant);

		public static SpeechDevice? Find(IEnumerable<SpeechDevice> listDevices,string deviceKey) {
			return deviceKey=="" ? null : listDevices.FirstOrDefault(x => string.Equals(x.DeviceKey,deviceKey,StringComparison.Ordinal));
		}

		///<summary>The devices whose presses are listened to on this computer: those with a button assigned (IDictationButtonSource.SetDevices).</summary>
		public static List<string> GetKeysListened(IEnumerable<SpeechDevice> listDevices) {
			return listDevices.Where(x => x.Buttons.Count>0).Select(x => x.DeviceKey).Distinct(StringComparer.Ordinal).ToList();
		}

		///<summary>The microphone to record with. provNumPressed: the provider whose buttons were pressed, 0 for Dictate on the screen. deviceIdComputer: the
		///computer's own choice (Setup > Dictation, This Computer), "" for Windows' default. provNumUser: the signed-in user's provider, 0 for none.
		///- With buttons: that provider's connected microphone; when only other providers' are connected, nothing starts; when no assigned one is, the
		///  computer's own, and the provider who pressed speaks.
		///- On the screen: the one assigned microphone connected; of several, the signed-in provider's; else the computer's own.</summary>
		public static DictationMicrophoneChoice ChooseMicrophone(IReadOnlyList<SpeechDevice> listDevices,IReadOnlyList<DictationMicrophone> listConnected,
			long provNumPressed,string deviceIdComputer,long provNumUser)
		{
			List<KeyValuePair<DictationMicrophone,long>> listAssigned=new List<KeyValuePair<DictationMicrophone,long>>();
			foreach(DictationMicrophone dictationMicrophone in listConnected) {
				SpeechDevice? speechDevice=Find(listDevices.Where(x => x.Kind==KindMicrophone),dictationMicrophone.DeviceKey);
				if(speechDevice!=null) {
					listAssigned.Add(new KeyValuePair<DictationMicrophone,long>(dictationMicrophone,speechDevice.ProvNum));
				}
			}
			long provNumWanted=provNumPressed>0 ? provNumPressed : provNumUser;
			foreach(KeyValuePair<DictationMicrophone,long> keyValuePair in listAssigned) {
				if(keyValuePair.Value==provNumWanted || (provNumPressed==0 && listAssigned.Count==1)) {
					return new DictationMicrophoneChoice { DeviceId=keyValuePair.Key.DeviceId,ProvNum=keyValuePair.Value };
				}
			}
			if(provNumPressed>0 && listAssigned.Count>0) {
				return new DictationMicrophoneChoice { Problem=TextNotTheirMicrophone };
			}
			//A computer's own microphone that is not connected now: Windows' default, so staff can still dictate.
			DictationMicrophone? dictationMicrophoneOwn=listConnected.FirstOrDefault(x => x.DeviceId==deviceIdComputer);
			long provNumOwn=dictationMicrophoneOwn==null ? 0 : listAssigned.Where(x => x.Key==dictationMicrophoneOwn).Select(x => x.Value).FirstOrDefault();
			return new DictationMicrophoneChoice { DeviceId=dictationMicrophoneOwn?.DeviceId??"",ProvNum=provNumPressed>0 ? provNumPressed : provNumOwn };
		}

		#region Setup
		///<summary>Why a device cannot be added to the list, "" when it can. A key that is only a name is the same for every device of that model, so a
		///second one is refused.</summary>
		public static string GetAddProblem(IReadOnlyList<SpeechDevice> listDevices,string deviceKey,bool isKeyUnique) {
			if(deviceKey=="") {
				return "Windows does not say which device this is, so it cannot be assigned.";
			}
			if(Find(listDevices,deviceKey)==null) {
				return listDevices.Count>=MaxDevices ? "The list holds at most "+MaxDevices+" devices." : "";
			}
			return isKeyUnique ? "This device is in the list already."
				: "Windows cannot tell this device from another of the same model that is in the list already. Use another model for the second provider.";
		}

		///<summary>What Setup says of a button just pressed; "" for one that does nothing else.</summary>
		public static string GetButtonAdvice(DictationButtonPress dictationButtonPress) {
			return dictationButtonPress.ActsElsewhere ? "This button also types or acts in the window in front. Set the device to send F13 to F24 if it can."
				: "";
		}

		///<summary>Why the whole list cannot be saved, "" when it can: what setSpeechDevices refuses, said before it is sent.</summary>
		public static string GetListProblem(IReadOnlyList<SpeechDevice> listDevices) {
			if(listDevices.Count>MaxDevices) {
				return "The list holds at most "+MaxDevices+" devices.";
			}
			if(listDevices.GroupBy(x => x.DeviceKey,StringComparer.Ordinal).Any(x => x.Count()>1)) {
				return "A device is in the list twice.";
			}
			foreach(SpeechDevice speechDevice in listDevices) {
				if(speechDevice.Name.Trim()=="" || speechDevice.Name.Length>100) {
					return "Give each device a name of at most 100 characters.";
				}
				if(speechDevice.DeviceKey=="" || speechDevice.DeviceKey.Length>200 || (speechDevice.Kind!=KindMicrophone && speechDevice.Kind!=KindButtons)) {
					return speechDevice.Name+": the device could not be recognized. Add it again.";
				}
				if(speechDevice.ProvNum<=0) {
					return speechDevice.Name+": choose the provider who wears it.";
				}
				if(speechDevice.Buttons.Count>MaxButtons) {
					return speechDevice.Name+": at most "+MaxButtons+" buttons.";
				}
				if(speechDevice.Buttons.GroupBy(x => x.Button,StringComparer.Ordinal).Any(x => x.Count()>1)) {
					return speechDevice.Name+": a button is in the list twice.";
				}
				if(speechDevice.Buttons.Any(x => !_regexButton.IsMatch(x.Button) || !SpeechButtonActions.All.Contains(x.Action))) {
					return speechDevice.Name+": choose what each button does.";
				}
			}
			return "";
		}
		#endregion Setup
	}

	public enum DictationButtonResult {
		///<summary>Not a device or button of the practice, or an action with nothing under way to act on: nothing happens, silently.</summary>
		Ignored,
		///<summary>Start the mode Action.</summary>
		Start,
		///<summary>End the mode under way (a note's recording is sent).</summary>
		End,
		///<summary>End the mode under way, then start the mode Action.</summary>
		Switch,
		///<summary>Pause, Undo, Back or Next Tooth on the mode under way.</summary>
		Act,
		///<summary>Nothing starts: say Message.</summary>
		Refused,
	}

	///<summary>The short tones of the program's sound output (a setting of the computer turns them off).</summary>
	public enum DictationTone {
		None,
		Started,
		Ended,
		NotStarted,
		///<summary>SCRIBE-5b: the Perio Chart listens, in an exam of today that the worn Perio button added.</summary>
		StartedInNewExam,
	}

	///<summary>What a press does.</summary>
	public sealed class DictationButtonDecision {
		public DictationButtonResult Result { get; internal set; }
		///<summary>The button's action (SpeechButtonActions), "" when ignored.</summary>
		public string Action { get; internal set; }="";
		///<summary>Windows' ID of the microphone to record with (Start, Switch), "" for Windows' default.</summary>
		public string DeviceId { get; internal set; }="";
		///<summary>Who speaks (Start, Switch).</summary>
		public long ProvNum { get; internal set; }
		///<summary>Where a note goes (Start, Switch of Note).</summary>
		public DictationTarget? Target { get; internal set; }
		public string Message { get; internal set; }="";
		public DictationTone Tone { get; internal set; }
	}

	///<summary>The room's computer when a button is pressed.</summary>
	public sealed class DictationButtonContext {
		///<summary>The practice's list (listSpeechDevices).</summary>
		public IReadOnlyList<SpeechDevice> Devices { get; set; }=Array.Empty<SpeechDevice>();
		public IReadOnlyList<DictationMicrophone> Microphones { get; set; }=Array.Empty<DictationMicrophone>();
		public string DeviceIdComputer { get; set; }="";
		///<summary>The mode under way (SpeechButtonActions), "" for none, and who speaks in it (0: not known).</summary>
		public string ModeUnderWay { get; set; }="";
		public long ProvNumUnderWay { get; set; }
		///<summary>SpeechEntry.GetUnavailableText: "" when the user may dictate and it works.</summary>
		public string UnavailableText { get; set; }="";
		///<summary>The selected patient, 0 for none.</summary>
		public long PatNum { get; set; }
		///<summary>The title of a window that must be finished first (a modal one, or one with unsaved work in the mode's place), "" for none. The note
		///window that Target dictates into is not one.</summary>
		public string WindowInTheWay { get; set; }="";
		///<summary>The visit's note (DictationVisitNote.Choose), null for none.</summary>
		public DictationTarget? VisitNote { get; set; }
		///<summary>What is said when there is none.</summary>
		public string VisitNoteProblem { get; set; }=DictationVisitNote.TextNone;
		///<summary>The modes this version has. SCRIBE-1 has Note, SCRIBE-5 Perio, SCRIBE-2 Observations.</summary>
		public IReadOnlyCollection<string> ModesHere { get; set; }=SpeechButtonActions.ModesHere;
	}

	public static class DictationButtons {
		public const string TextNoPatient="Select a patient first.";
		public const string TextOtherProvider="Another provider's dictation is under way. Its own buttons end it, or the screen.";

		public static string GetNotInThisVersion(string action) {
			return SpeechButtonActions.GetText(action)+" by voice is not in this version.";
		}

		///<summary>What this press does now.</summary>
		public static DictationButtonDecision Decide(DictationButtonPress dictationButtonPress,DictationButtonContext context) {
			SpeechDevice? speechDevice=DictationDevices.Find(context.Devices,dictationButtonPress.DeviceKey);
			SpeechDeviceButton? speechDeviceButton=speechDevice?.Buttons.FirstOrDefault(x => string.Equals(x.Button,dictationButtonPress.Button,StringComparison.Ordinal));
			if(speechDevice==null || speechDeviceButton==null || !SpeechButtonActions.All.Contains(speechDeviceButton.Action)) {
				return new DictationButtonDecision();
			}
			string action=speechDeviceButton.Action;
			bool isUnderWay=context.ModeUnderWay!="";
			if(!SpeechButtonActions.IsMode(action)) {
				if(!isUnderWay || !IsActionOf(context.ModeUnderWay,action)) {
					return new DictationButtonDecision();
				}
				return IsOther(speechDevice,context) ? Refuse(action,TextOtherProvider)
					: new DictationButtonDecision { Result=DictationButtonResult.Act,Action=action };
			}
			if(isUnderWay && IsOther(speechDevice,context)) {
				return Refuse(action,TextOtherProvider);
			}
			if(action==context.ModeUnderWay) {
				return new DictationButtonDecision { Result=DictationButtonResult.End,Action=action,Tone=DictationTone.Ended };
			}
			if(!context.ModesHere.Contains(action)) {
				return Refuse(action,GetNotInThisVersion(action));
			}
			if(context.UnavailableText!="") {
				return Refuse(action,context.UnavailableText);
			}
			DictationMicrophoneChoice dictationMicrophoneChoice=DictationDevices.ChooseMicrophone(context.Devices,context.Microphones,speechDevice.ProvNum,
				context.DeviceIdComputer,0);
			if(dictationMicrophoneChoice.Problem!="") {
				return Refuse(action,dictationMicrophoneChoice.Problem);
			}
			if(context.PatNum<=0) {
				return Refuse(action,TextNoPatient);
			}
			if(context.WindowInTheWay!="") {
				return Refuse(action,"Finish "+context.WindowInTheWay+" first.");
			}
			if(action==SpeechButtonActions.Note && context.VisitNote==null) {
				return Refuse(action,context.VisitNoteProblem);
			}
			return new DictationButtonDecision {
				Result=isUnderWay ? DictationButtonResult.Switch : DictationButtonResult.Start,
				Action=action,
				DeviceId=dictationMicrophoneChoice.DeviceId,
				ProvNum=dictationMicrophoneChoice.ProvNum,
				Target=action==SpeechButtonActions.Note ? context.VisitNote : null,
				Tone=DictationTone.Started,
			};
		}

		///<summary>Whether a mode has the action: a dictated note and treatment pause; Undo and Back take back what perio and observations filled; Next Tooth is
		///perio's alone, since in an exam each tooth is said.</summary>
		private static bool IsActionOf(string mode,string action) {
			return action==SpeechButtonActions.Pause || mode==SpeechButtonActions.Perio
				|| (mode==SpeechButtonActions.Observations && action!=SpeechButtonActions.NextTooth);
		}

		private static bool IsOther(SpeechDevice speechDevice,DictationButtonContext context) {
			return context.ProvNumUnderWay>0 && speechDevice.ProvNum!=context.ProvNumUnderWay;
		}

		private static DictationButtonDecision Refuse(string action,string message) {
			return new DictationButtonDecision { Result=DictationButtonResult.Refused,Action=action,Message=message,Tone=DictationTone.NotStarted };
		}
	}
}
