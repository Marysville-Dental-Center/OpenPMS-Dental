// SCRIBE-2b (docs/specs/scribe-structured-entry.md, section 4; scribing.md, 8.3 and 8.5; docs/port-notes/SCRIBE-2b.md): the exam dictated onto the tooth chart, in the
// main window's host: what the Chart's session works with (this sign-in's API session, the microphone, the tones), one recorder at a time on the computer with dictation
// and the Perio Chart, what the worn microphone's Observations button does, and Dictate > Exam: one recording, whose text is read into the same list.
// The tab shows it all (ControlChart.Observations.cs).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;
using OpenPmsDentalBusiness.Speech.Readers;

namespace OpenPmsDental {
	public sealed partial class DictationHost {
		public const string TextObservationsNotOpened="The Chart's Dictation tab did not open.";
		public const string TextObservationsUnderWay="Voice charting is on in the Chart. Stop it first.";
		public const string TextObservationsFinishing="The last words are still being read. Try again in a moment.";
		private IObservationPlace? _observationPlace;
		///<summary>The Chart's microphone is on, or being found.</summary>
		private bool _isObserving;
		private bool _isObservationFound;
		private bool _isObservationHeard;
		private long _provNumObservations;

		#region For the Chart
		///<summary>Whether the API transcribes live phrases: Voice Charting can be used. Without them the exam can still be recorded and read afterwards.</summary>
		public bool HasLivePhrases {
			get {
				return IsPerioShown;
			}
		}

		///<summary>The Chart's session, one for as long as the program runs: each start asks for the sign-in's API session anew.</summary>
		public ObservationSession CreateObservationSession(ToothNumberingNomenclature numbering) {
			return new ObservationSession(new ObservationOptions(() => _parts.FuncLiveRecorder(),(spokenPhrase,prompt,cancellationToken) => {
				SpeechClient? speechClient=_speechClientObservations;
				return _parts.FuncTranscribe!=null ? _parts.FuncTranscribe(spokenPhrase,prompt,cancellationToken)
					: speechClient==null ? PhraseAnswer.FromErrorCode(null) : speechClient.TranscribePhrase(spokenPhrase,prompt,cancellationToken);
			}) {
				FuncReadTranscriber=() => _speechClientObservations!=null && _speechSetup?.HasTranscriber==true ? _speechClientObservations.GetTranscriber() : null,
				Numbering=numbering,
				ActionActivity=NoteActivity,TimeProvider=_parts.TimeProvider,ActionBackground=_parts.ActionBackground,ActionInvoke=_parts.ActionInvoke,
				ActionLog=_parts.ActionLog,FuncToneTime=() => _dictationComputerSettings.AreTonesOn ? _timeSpanTone : TimeSpan.Zero,
				FuncIdleTime=() => TimeSpan.FromMinutes(_dictationComputerSettings.PerioPauseMinutes),
			});
		}

		///<summary>The API client of the sign-in the microphone was started in: a phrase still on its way at a log off never goes as the next user's.</summary>
		private SpeechClient? _speechClientObservations;

		///<summary>The Chart module gives itself once.</summary>
		public void SetObservationPlace(IObservationPlace observationPlace) {
			_observationPlace=observationPlace;
			observationPlace.Session.MicrophoneOpened+=() => {
				_isObservationHeard=true;
				PlayTone(DictationTone.Started);
			};
			observationPlace.Session.Ended+=ObservationsEnded;
		}

		///<summary>Whether the Chart's microphone is on, or being opened.</summary>
		public bool IsObserving {
			get {
				return _isObserving;
			}
		}

		///<summary>Voice Charting on the screen (provNumPressed 0), or the worn microphone's Observations. "" when the microphone is being opened, else why not:
		///the tab shows it. The session tells how it went.</summary>
		public string StartObservations(long provNumPressed) {
			if(UnavailableText!="") {
				return UnavailableText;
			}
			if(!HasLivePhrases) {
				return TextPerioNotServed;
			}
			if(_isObserving) {
				return IsObservationsUnderWay() ? TextObservationsUnderWay : TextObservationsFinishing;
			}
			if(GetVisitInTheWay()!="") {
				return GetVisitInTheWay();
			}
			if(GetMode()!="") {
				return IsPerioUnderWay() ? TextPerioUnderWay : DictationTexts.FinishFirst;
			}
			IObservationPlace observationPlace=_observationPlace!;
			long patNum=observationPlace.PatNum;
			string problem=observationPlace.GetStartProblem(provNumPressed);
			if(problem!="") {
				return problem;
			}
			_isObserving=true;
			TellVisitOfOthers();
			_isObservationFound=false;
			_isObservationHeard=false;
			_provNumObservations=provNumPressed;
			_speechClientObservations=_speechClient;
			List<SpeechDevice> listDevices=_listDevices;
			DictationComputerSettings dictationComputerSettings=_dictationComputerSettings;
			long provNumUser=_provNumUser;
			InBackground(() => {
				List<DictationMicrophone> listMicrophones=_parts.Microphones.GetMicrophones();
				DictationMicrophoneChoice dictationMicrophoneChoice=DictationDevices.ChooseMicrophone(listDevices,listMicrophones,provNumPressed,
					dictationComputerSettings.GetDeviceId(listMicrophones),provNumUser);
				//A microphone at a desk speaks for the appointment's provider, which can be changed in the tab.
				long provNum=dictationMicrophoneChoice.ProvNum>0 ? dictationMicrophoneChoice.ProvNum
					: _parts.Records.GetProvNum(new DictationTarget(DictationPlaceKind.Exam,patNum,0));
				return Tuple.Create(dictationMicrophoneChoice,provNum);
			},tuple => {
				if(!_isObserving || _isObservationFound) {
					return;//stopped meanwhile
				}
				string problemStart=tuple==null ? PerioVoiceTexts.MicrophoneFailed : tuple.Item1.Problem;
				if(problemStart=="") {
					//The patient, or who dictated what is in the list, can be another by now.
					problemStart=observationPlace.PrepareStart(patNum,tuple!.Item2,provNumPressed!=0 ? DictationSpeaker.Pressed
						: tuple.Item1.ProvNum>0 ? DictationSpeaker.OfMicrophone : DictationSpeaker.Guessed);
				}
				if(problemStart!="") {
					_isObserving=false;
					PlayTone(DictationTone.NotStarted);
					observationPlace.Notice(problemStart);
					Changed?.Invoke();
					return;
				}
				_isObservationFound=true;
				_provNumObservations=tuple!.Item2;
				observationPlace.Session.Start(tuple.Item1.DeviceId);
				Changed?.Invoke();
			});
			Changed?.Invoke();
			return "";
		}

		///<summary>Stop, on the screen or with a button: what was said before is still read into the list.</summary>
		public void StopObservations() {
			if(!_isObserving) {
				return;
			}
			if(!_isObservationFound) {
				_isObserving=false;//the microphone is still being looked for
				Changed?.Invoke();
				return;
			}
			_observationPlace!.Session.Stop();
		}

		///<summary>Another patient, a log off, a window the program closes by force: no answer is read after this. True when words that were spoken are not in the
		///list.</summary>
		public bool StopObservationsNow() {
			if(!_isObserving) {
				return false;
			}
			bool isFound=_isObservationFound;
			_isObserving=false;
			if(!isFound) {
				Changed?.Invoke();
				return false;
			}
			if(_observationPlace!.Session.IsOn) {
				PlayTone(DictationTone.Ended);
			}
			bool isAnythingLost=_observationPlace.Session.StopNow();
			Changed?.Invoke();
			return isAnythingLost;
		}

		///<summary>Dictate > Exam: one recording, in the Dictation window; its text is then read into the Chart's list (AddToList).</summary>
		public void DictateExam(long patNum,Form? formOwner) {
			DictateList(DictationPlaceKind.Exam,patNum,0,formOwner);
		}

		///<summary>Recordings whose every line was added to the chart, or passed over: their jobs are closed.</summary>
		public void ExamsDone(IReadOnlyCollection<long> listJobNums) {
			NoteSaved(listJobNums);
		}

		///<summary>Recordings of which something was added to the chart, here or by an earlier run of the program on this computer, and that are not closed yet.</summary>
		private readonly HashSet<long> _hashSetOnChart=new HashSet<long>();

		///<summary>Lines of these recordings are about to be added to the chart, or a window one of them filled was saved: were the program to end before they are closed, or were the rest
		///thrown away, their lines wait for a person when they come again.</summary>
		public void NoteOnChart(IReadOnlyCollection<long> listJobNums) {
			List<long> listNew=listJobNums.Where(x => x>0 && _hashSetOnChart.Add(x)).ToList();
			if(listNew.Count==0 || _outbox==null) {
				return;
			}
			DictationOutbox dictationOutbox=_outbox;
			InBackground(() => {
				foreach(long jobNum in listNew) {
					dictationOutbox.NoteOnChart(jobNum);
				}
				return dictationOutbox;
			},x => { });
		}

		public bool IsOnChart(long jobNum) {
			return _hashSetOnChart.Contains(jobNum);
		}
		#endregion For the Chart

		///<summary>What of an exam was not on the chart at a log off that could not ask, by user: told to them when they are back, while the program runs. In memory alone.
		///</summary>
		private readonly Dictionary<long,string> _dictNotAdded=new Dictionary<long,string>();

		private void KeepNotAdded() {
			if(_userNum==0 || _observationPlace==null) {
				return;
			}
			StopObservationsNow();
			string text=_observationPlace.TakeNotAdded();
			if(text!="") {
				_dictNotAdded[_userNum]=text;
			}
		}

		private void TellNotAdded() {
			if(!_dictNotAdded.Remove(_userNum,out string? text)) {
				return;
			}
			int generation=_generation;
			_parts.ActionInvoke(() => {
				if(generation==_generation) {
					_desk.ShowMessage(text);
				}
			});
		}

		///<summary>Add to List: "" when the text is in the Chart's list, else why not, and the dictation stays in the window. The job stays in Dictations until its lines
		///are dealt with (ExamsDone): they are in this computer's memory only.</summary>
		private string AddToList(Current current,string text) {
			_desk.GetBlockingWindow(out string title);
			if(title!="") {
				return "Finish "+title+" first.";
			}
			long patNum=current.Flow.Target.PatNum;
			IObservationPlace? observationPlace=_desk.OpenObservations(patNum);
			if(observationPlace==null || observationPlace.PatNum!=patNum) {
				return _desk.GetChartState(patNum)==DictationChartState.OnTheWay ? TextChartLoading : TextObservationsNotOpened;
			}
			long provNum=current.Flow.Job?.ProvNum??current.Flow.ProvNum;
			DateTime dateDictated=current.Flow.DateDictated;
			string problem=observationPlace.GetStartProblem(provNum);
			if(problem!="") {
				return problem;
			}
			long jobNum=current.Flow.AddToNote(text);
			if(jobNum==0) {
				return "";
			}
			ForgetCorrections(_userNum,jobNum);
			observationPlace.ReadTranscript(text,jobNum,provNum,dateDictated);
			return "";
		}

		private void ObservationsEnded() {
			if(!_isObserving) {
				return;
			}
			PlayTone(_isObservationHeard ? DictationTone.Ended : DictationTone.NotStarted);
			_isObserving=false;
			Changed?.Invoke();
		}

		///<summary>From its start until it is stopped; the last words being read hold nothing up.</summary>
		private bool IsObservationsUnderWay() {
			return _isObserving && _observationPlace!.Session.State!=PerioVoiceState.Finishing;
		}

		///<summary>Undo, Back and Pause of the worn microphone, in the Chart. Back takes back the last phrase as Undo does: a list has no place to go back to.</summary>
		private void ActOnObservations(string action) {
			ObservationSession observationSession=_observationPlace!.Session;
			switch(action) {
				case SpeechButtonActions.Undo:
				case SpeechButtonActions.Back:
					observationSession.Undo();
					break;
				case SpeechButtonActions.Pause:
					if(observationSession.State==PerioVoiceState.Paused) {
						observationSession.Resume();
					}
					else {
						observationSession.Pause();
					}
					break;
			}
		}

		///<summary>The worn microphone's Observations: the Chart of the selected patient on its Dictation tab, and voice charting there.</summary>
		private void StartObservationsWithButton(long patNum,long provNumPressed) {
			IObservationPlace? observationPlace=_desk.OpenObservations(patNum);
			if(WaitForChart(patNum,() => StartObservationsWithButton(patNum,provNumPressed),Refuse,SpeechButtonActions.Observations,provNumPressed)) {
				return;
			}
			if(observationPlace==null || observationPlace.PatNum!=patNum) {
				Refuse(TextObservationsNotOpened);
				return;
			}
			string problem=StartObservations(provNumPressed);
			if(problem!="") {
				PlayTone(DictationTone.NotStarted);
				observationPlace.Notice(problem);
			}
		}
	}
}
