// SCRIBE-5b (docs/specs/scribe-structured-entry.md, section 3; scribe-1-dictation.md, section 7; docs/port-notes/SCRIBE-5b.md): voice charting of the Perio
// Chart in the main window's host: what a Perio Chart's session works with (this sign-in's API session, the microphone, the tones), one recorder at a time on
// the computer with dictation, and what the worn microphone's buttons do with it. The window shows it (FormPerio.VoiceCharting.cs).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;
using OpenPmsDentalBusiness.Speech.Readers;

namespace OpenPmsDental {
	public sealed partial class DictationHost {
		public const string TextPerioNotServed="The OpenPMS API on this server does not offer voice charting.";
		public const string TextPerioNotOpened="The Perio Chart did not open.";
		public const string TextPerioUnderWay="Voice charting is on in the Perio Chart. Stop it first.";
		///<summary>What the microphone gives while the tone plays is not listened to: it would be a phrase without words.</summary>
		private static readonly TimeSpan _timeSpanTone=TimeSpan.FromMilliseconds(500);
		private readonly List<IPerioVoicePlace> _listPerioPlaces=new List<IPerioVoicePlace>();
		///<summary>The Perio Chart whose microphone is on, or being found; null for none.</summary>
		private IPerioVoicePlace? _perioPlace;
		private long _provNumPerio;
		///<summary>Whose buttons asked for the last start, 0 for the screen.</summary>
		private long _provNumAsked;
		private bool _isPerioFound;
		private bool _isPerioHeard;
		///<summary>Today's exam was added for this start, and no tone has said so yet.</summary>
		private bool _isPerioExamAdded;
		///<summary>Once voice charting was there it stays for the sign-in (U8).</summary>
		private bool _isPerioShown;

		#region For the Perio Chart
		///<summary>Whether Start Voice Charting is there: dictation is on for the practice, the user may dictate, and the API transcribes live phrases. Else the
		///window is as without dictation.</summary>
		public bool IsPerioShown {
			get {
				return _isShown && _isPerioShown;
			}
		}

		///<summary>The session of one Perio Chart window. Its phrases go through this sign-in's API session, which refuses once the sign-in ended.</summary>
		public PerioVoiceSession CreatePerioSession(IPerioVoiceChart perioVoiceChart,ToothNumberingNomenclature numbering) {
			SpeechClient? speechClient=_speechClient;
			return new PerioVoiceSession(new PerioVoiceOptions(perioVoiceChart,_parts.FuncLiveRecorder,
				_parts.FuncTranscribe??((spokenPhrase,prompt,cancellationToken) => speechClient==null ? PhraseAnswer.FromErrorCode(null)
					: speechClient.TranscribePhrase(spokenPhrase,prompt,cancellationToken)))
			{
				FuncReadTranscriber=() => speechClient!=null && _speechSetup?.HasTranscriber==true ? speechClient.GetTranscriber() : null,
				Numbering=numbering,
				ActionSpeak=(text,actionDone) => _parts.ActionSay(text,() => _parts.ActionInvoke(actionDone)),
				ActionActivity=NoteActivity,TimeProvider=_parts.TimeProvider,ActionBackground=_parts.ActionBackground,ActionInvoke=_parts.ActionInvoke,
				ActionLog=_parts.ActionLog,FuncToneTime=() => _dictationComputerSettings.AreTonesOn ? _timeSpanTone : TimeSpan.Zero,
				FuncIdleTime=() => TimeSpan.FromMinutes(_dictationComputerSettings.PerioPauseMinutes),
			});
		}

		public void AddPerio(IPerioVoicePlace perioVoicePlace) {
			_listPerioPlaces.Add(perioVoicePlace);
			perioVoicePlace.Session.MicrophoneOpened+=() => {
				_isPerioHeard=true;
				PlayTone(_isPerioExamAdded ? DictationTone.StartedInNewExam : DictationTone.Started);
				_isPerioExamAdded=false;
			};
			perioVoicePlace.Session.Ended+=() => PerioEnded(perioVoicePlace);
			PerioOpening? perioOpening=_perioOpening;
			if(perioOpening==null || !ReferenceEquals(perioOpening.Place,perioVoicePlace)) {
				return;
			}
			_parts.ActionInvoke(() => {//once the window is done with its own part
				if(!ReferenceEquals(_perioOpening,perioOpening)) {
					return;//ended meanwhile, which was heard then
				}
				EndPerioOpening();
				if(_desk.PatNumSelected!=perioVoicePlace.PatNum) {
					Refuse(DictationTexts.PressAgain);
					return;
				}
				StartPerioFromButton(perioVoicePlace,perioOpening.ProvNumPressed);
			});
		}

		///<summary>The window closes. isLastWordsLost: something said last is not on the chart, and nobody sees the window any more: it is said once the program
		///is free, unless the user logs off.</summary>
		public void PerioClosed(IPerioVoicePlace perioVoicePlace,string textLastWordsLost) {
			_listPerioPlaces.Remove(perioVoicePlace);
			if(ReferenceEquals(_perioPlace,perioVoicePlace)) {
				_perioPlace=null;
			}
			if(textLastWordsLost=="") {
				return;
			}
			int generation=_generation;
			_parts.ActionInvoke(() => {
				if(generation==_generation && _userNum!=0) {
					_desk.ShowMessage(textLastWordsLost);
				}
			});
		}

		///<summary>Start Voice Charting on the screen (provNumPressed 0), or the worn microphone's Perio. "" when the microphone is being opened, else why not:
		///the window shows it. The session tells how it went. canAddExam: the worn button; with no exam of today it adds one, once a microphone was found,
		///so that a press that cannot start leaves none behind. A second press meanwhile ends the start, and adds nothing.</summary>
		public string StartPerio(IPerioVoicePlace perioVoicePlace,long provNumPressed,bool canAddExam=false) {
			_provNumAsked=provNumPressed;
			if(UnavailableText!="") {
				return UnavailableText;
			}
			if(!IsPerioShown) {
				return TextPerioNotServed;
			}
			if(GetVisitInTheWay()!="") {
				return GetVisitInTheWay();
			}
			if(GetMode()!="") {
				return _perioPlace==null ? DictationTexts.FinishFirst : TextPerioUnderWay;
			}
			string question=perioVoicePlace.GetQuestion(canAddExam);
			if(question!="") {
				return question;
			}
			_perioPlace=perioVoicePlace;
			TellVisitOfOthers();
			_provNumPerio=provNumPressed;
			_isPerioFound=false;
			_isPerioHeard=false;
			_isPerioExamAdded=false;
			bool isExamToAdd=perioVoicePlace.IsExamToAdd;
			List<SpeechDevice> listDevices=_listDevices;
			DictationComputerSettings dictationComputerSettings=_dictationComputerSettings;
			long provNumUser=_provNumUser;
			InBackground(() => {
				List<DictationMicrophone> listMicrophones=_parts.Microphones.GetMicrophones();
				return DictationDevices.ChooseMicrophone(listDevices,listMicrophones,provNumPressed,dictationComputerSettings.GetDeviceId(listMicrophones),provNumUser);
			},dictationMicrophoneChoice => {
				if(!ReferenceEquals(_perioPlace,perioVoicePlace) || _isPerioFound) {
					return;//closed, or stopped, meanwhile
				}
				string problem=dictationMicrophoneChoice==null ? PerioVoiceTexts.MicrophoneFailed : dictationMicrophoneChoice.Problem;
				if(problem=="" && isExamToAdd) {
					problem=perioVoicePlace.AddTodaysExam(out bool isAdded);
					if(!ReferenceEquals(_perioPlace,perioVoicePlace)) {
						return;//stopped, or closed, by what a message shown meanwhile let through
					}
					_isPerioExamAdded=isAdded;
				}
				if(problem!="") {
					_perioPlace=null;
					PlayTone(DictationTone.NotStarted);
					perioVoicePlace.Notice(problem);
					Changed?.Invoke();
					return;
				}
				_isPerioFound=true;
				if(_provNumPerio==0) {
					_provNumPerio=dictationMicrophoneChoice!.ProvNum;
				}
				perioVoicePlace.Session.Start(dictationMicrophoneChoice!.DeviceId);
				Changed?.Invoke();
			});
			Changed?.Invoke();
			return "";
		}

		///<summary>The same start again, once the question that stood in its way is answered.</summary>
		public string StartPerioAgain(IPerioVoicePlace perioVoicePlace) {
			return StartPerio(perioVoicePlace,_provNumAsked);
		}

		///<summary>Whether this window's microphone is on, or being opened.</summary>
		public bool IsPerioOn(IPerioVoicePlace perioVoicePlace) {
			return ReferenceEquals(_perioPlace,perioVoicePlace);
		}

		///<summary>Stop, on the screen or with a button: what was said before is still entered.</summary>
		public void StopPerio(IPerioVoicePlace perioVoicePlace) {
			if(!ReferenceEquals(_perioPlace,perioVoicePlace)) {
				return;
			}
			if(!_isPerioFound) {
				_perioPlace=null;//the microphone is still being looked for
				Changed?.Invoke();
				return;
			}
			perioVoicePlace.Session.Stop();
		}
		#endregion For the Perio Chart

		private void PerioEnded(IPerioVoicePlace perioVoicePlace) {
			if(!ReferenceEquals(_perioPlace,perioVoicePlace)) {
				return;
			}
			PlayTone(_isPerioHeard ? DictationTone.Ended : DictationTone.NotStarted);
			_perioPlace=null;
			Changed?.Invoke();
		}

		///<summary>Perio is the mode under way from its start until it is stopped; the last words being read hold nothing up.</summary>
		private bool IsPerioUnderWay() {
			return _perioPlace!=null && _perioPlace.Session.State!=PerioVoiceState.Finishing;
		}

		///<summary>Undo, Back, Next Tooth and Pause of the worn microphone, in the Perio Chart.</summary>
		private void ActOnPerio(string action) {
			PerioVoiceSession perioVoiceSession=_perioPlace!.Session;
			switch(action) {
				case SpeechButtonActions.Undo:
					perioVoiceSession.Press(PerioVoiceButton.Undo,isOnScreen:false);
					break;
				case SpeechButtonActions.Back:
					perioVoiceSession.Press(PerioVoiceButton.Back,isOnScreen:false);
					break;
				case SpeechButtonActions.NextTooth:
					perioVoiceSession.Press(PerioVoiceButton.NextTooth,isOnScreen:false);
					break;
				case SpeechButtonActions.Pause:
					if(perioVoiceSession.State==PerioVoiceState.Paused) {
						perioVoiceSession.Resume();
					}
					else {
						perioVoiceSession.Pause();
					}
					break;
			}
		}

		///<summary>READS-CHART: how long a press of the worn Perio button holds for a window whose exams are still coming. Our own value: long enough for a slow answer, and short enough that the
		///microphone never opens when whoever pressed has gone on to something else.</summary>
		private static readonly TimeSpan _timeSpanPerioOpening=TimeSpan.FromSeconds(20);
		public const string TextPerioTooLong="The Perio Chart took too long to open. Please press the button again once its exams are shown.";

		///<summary>A press of the worn Perio button that goes on once the window has its exams. Nothing waits for it: it is kept here until AddPerio, or until it ends.</summary>
		private sealed class PerioOpening {
			public readonly IPerioVoicePlace Place;
			public readonly long ProvNumPressed;
			public System.Threading.ITimer? Timer;

			public PerioOpening(IPerioVoicePlace perioVoicePlace,long provNumPressed) {
				Place=perioVoicePlace;
				ProvNumPressed=provNumPressed;
			}
		}

		private PerioOpening? _perioOpening;

		private void BeginPerioOpening(IPerioVoicePlace perioVoicePlace,long provNumPressed) {
			EndPerioOpening();
			PerioOpening perioOpening=new PerioOpening(perioVoicePlace,provNumPressed);
			_perioOpening=perioOpening;
			perioOpening.Timer=_parts.TimeProvider.CreateTimer(_ => _parts.ActionInvoke(() => {
				if(ReferenceEquals(_perioOpening,perioOpening)) {
					EndPerioOpening();
					Refuse(TextPerioTooLong);
				}
			}),null,_timeSpanPerioOpening,System.Threading.Timeout.InfiniteTimeSpan);
		}

		///<summary>Without a word: whoever ends it says why.</summary>
		private void EndPerioOpening() {
			EndChartOpening();
			_perioOpening?.Timer?.Dispose();
			_perioOpening=null;
		}

		///<summary>A worn button pressed while the exams are coming. Perio again ends the start, as while its microphone is looked for; Undo, Back, Next Tooth and Pause have nothing to act on yet and are
		///refused with the tone, over the window that says that it is loading. True: done with. Another mode's button goes on as always, and its start ends this one (EndMode).</summary>
		private bool PressWhilePerioOpens(string action,long provNumPressed) {
			if(_perioOpening==null || (SpeechButtonActions.IsMode(action) && action!=SpeechButtonActions.Perio)) {
				return false;
			}
			if(provNumPressed!=0 && _perioOpening.ProvNumPressed!=0 && provNumPressed!=_perioOpening.ProvNumPressed) {
				Refuse(DictationButtons.TextOtherProvider);
				return true;
			}
			NoteActivity();
			if(action==SpeechButtonActions.Perio) {
				EndPerioOpening();
				PlayTone(DictationTone.Ended);
				return true;
			}
			PlayTone(DictationTone.NotStarted);
			return true;
		}

		///<summary>The window closed before its exams came: by the user, or by the program for another patient.</summary>
		public void PerioOpeningClosed(IPerioVoicePlace perioVoicePlace) {
			if(_perioOpening!=null && ReferenceEquals(_perioOpening.Place,perioVoicePlace)) {
				EndPerioOpening();
				PlayTone(DictationTone.NotStarted);
			}
		}

		///<summary>The worn microphone's Perio: the Perio Chart of the selected patient, opened where it is not open yet, and voice charting in it.</summary>
		private void StartPerioWithButton(long patNum,long provNumPressed) {
			IPerioVoicePlace? perioVoicePlace=_desk.OpenPerioChart(patNum);
			if(perioVoicePlace==null && WaitForChart(patNum,() => StartPerioWithButton(patNum,provNumPressed),Refuse,SpeechButtonActions.Perio,provNumPressed)) {
				return;
			}
			if(perioVoicePlace!=null && perioVoicePlace.PatNum==patNum && perioVoicePlace.IsOpening) {
				BeginPerioOpening(perioVoicePlace,provNumPressed);
				return;//it goes on as soon as the exams are there (AddPerio)
			}
			if(perioVoicePlace==null || perioVoicePlace.PatNum!=patNum || !_listPerioPlaces.Contains(perioVoicePlace)) {
				Refuse(TextPerioNotOpened);
				return;
			}
			StartPerioFromButton(perioVoicePlace,provNumPressed);
		}

		private void StartPerioFromButton(IPerioVoicePlace perioVoicePlace,long provNumPressed) {
			string problem=StartPerio(perioVoicePlace,provNumPressed,canAddExam:true);
			if(problem!="") {
				PlayTone(DictationTone.NotStarted);
				perioVoicePlace.Notice(problem);
			}
		}

		///<summary>Log off, or a window the program closes by force: no answer is applied after this.</summary>
		private void StopPerioNow() {
			EndPerioOpening();
			IPerioVoicePlace? perioVoicePlace=_perioPlace;
			_perioPlace=null;
			if(perioVoicePlace==null) {
				return;
			}
			if(perioVoicePlace.Session.IsOn) {
				PlayTone(DictationTone.Ended);
			}
			perioVoicePlace.Session.StopNow();
		}
	}
}
