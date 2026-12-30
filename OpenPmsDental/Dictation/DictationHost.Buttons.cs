// SCRIBE-1c (docs/specs/scribe-1-dictation.md, section 7; scribing.md, 8.3): the worn microphone's buttons in the main window. Every press is decided by
// DictationButtons; this file gathers what it asks (the microphones and the visit's note, off the UI thread) and does what it answers. Of the modes,
// Note is in this file; Perio is in DictationHost.Perio.cs, Observations in DictationHost.Observations.cs, Treatment in DictationHost.Lists.cs. A press that
// cannot start says why in the Dictation window, or in the Perio Chart or the Chart that is charting, with a tone of its own.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;


namespace OpenPmsDental {
	public sealed partial class DictationHost {
		///<summary>A press is being answered: another one meanwhile is the same finger's.</summary>
		private bool _isPressRead;

		///<summary>A press of a device of the practice (or of any, while Setup > Chart > Dictation learns one: that one is Setup's).</summary>
		private void ButtonSource_Pressed(DictationButtonPress dictationButtonPress) {
			if(_userNum==0 || !_isShown || _isPressRead || _isSetupOpen) {
				return;
			}
			SpeechDevice? speechDevice=DictationDevices.Find(_listDevices,dictationButtonPress.DeviceKey);
			string action=speechDevice?.Buttons.FirstOrDefault(x => string.Equals(x.Button,dictationButtonPress.Button,StringComparison.Ordinal))?.Action??"";
			if(speechDevice==null || action=="") {
				return;
			}
			if(PressWhileChartOpens(action,speechDevice.ProvNum) || PressWhilePerioOpens(action,speechDevice.ProvNum)) {
				return;
			}
			long patNum=_desk.PatNumSelected;
			string modeBefore=GetButtonMode();
			DictationButtonContext dictationButtonContext=new DictationButtonContext { Devices=_listDevices,ModeUnderWay=modeBefore,
				ProvNumUnderWay=modeBefore==SpeechButtonActions.Perio ? _provNumPerio : modeBefore==SpeechButtonActions.Observations ? _provNumObservations
					: _current?.Flow.ProvNum??0,
				UnavailableText=UnavailableText,PatNum=patNum };
			bool isLive=action==SpeechButtonActions.Perio || action==SpeechButtonActions.Observations;
			if(isLive && modeBefore!=action && UnavailableText=="" && !HasLivePhrases) {
				dictationButtonContext.UnavailableText=TextPerioNotServed;
			}
			bool isStart=modeBefore!=action && SpeechButtonActions.IsMode(action) && dictationButtonContext.UnavailableText=="" && patNum>0;
			if(!isStart) {//ending and pausing act at once, and what is refused anyway needs nothing read
				Apply(DictationButtons.Decide(dictationButtonPress,dictationButtonContext),null,speechDevice.ProvNum);
				return;
			}
			if(isLive || action==SpeechButtonActions.Treatment) {
				DecideLive(dictationButtonPress,dictationButtonContext,speechDevice.ProvNum);
				return;
			}
			IDictationNotePlace? dictationNotePlace=FindPlaceInFront(out string windowInTheWay);
			dictationButtonContext.WindowInTheWay=windowInTheWay;
			dictationButtonContext.VisitNote=dictationNotePlace?.GetTarget();
			DictationProcedure? dictationProcedure=dictationNotePlace?.GetProcedure();
			_isPressRead=true;
			InBackground(() => Tuple.Create(_parts.Microphones.GetMicrophones(),
				dictationButtonContext.VisitNote==null && dictationProcedure==null && windowInTheWay=="" ? _parts.Records.GetVisitNote(patNum) : null,
				dictationProcedure==null ? null : GetVisitNote(dictationProcedure)),tuple =>
			{
				_isPressRead=false;
				if(_desk.PatNumSelected!=patNum || GetButtonMode()!=modeBefore) {
					return;//the room went on meanwhile
				}
				if(!IsAsBefore(dictationNotePlace,dictationButtonContext.VisitNote,windowInTheWay)) {
					Refuse(DictationTexts.PressAgain);
					return;
				}
				List<DictationMicrophone> listMicrophones=tuple?.Item1??new List<DictationMicrophone>();
				dictationButtonContext.Microphones=listMicrophones;
				dictationButtonContext.DeviceIdComputer=_dictationComputerSettings.GetDeviceId(listMicrophones);
				dictationButtonContext.VisitNote??=tuple?.Item2;
				if(tuple?.Item3!=null) {//Edit Procedure in front: its visit's group note, or why there is none
					dictationButtonContext.VisitNote=tuple.Item3.Target
						??(tuple.Item3.IsToMake ? new DictationTarget(DictationPlaceKind.GroupNote,dictationProcedure!.PatNum,0) : null);
					dictationButtonContext.VisitNoteProblem=tuple.Item3.Problem;
				}
				Apply(DictationButtons.Decide(dictationButtonPress,dictationButtonContext),dictationNotePlace,speechDevice.ProvNum);
			});
		}

		///<summary>Perio, Observations or Treatment pressed, not under way: the microphones are looked for, then it starts, or ends the mode that is and starts.</summary>
		private void DecideLive(DictationButtonPress dictationButtonPress,DictationButtonContext dictationButtonContext,long provNumPressed) {
			long patNum=dictationButtonContext.PatNum;
			_desk.GetBlockingWindow(out string windowInTheWay);
			dictationButtonContext.WindowInTheWay=windowInTheWay;
			_isPressRead=true;
			InBackground(_parts.Microphones.GetMicrophones,listMicrophones => {
				_isPressRead=false;
				if(_desk.PatNumSelected!=patNum || GetButtonMode()!=dictationButtonContext.ModeUnderWay) {
					return;//the room went on meanwhile
				}
				_desk.GetBlockingWindow(out string windowInTheWayNow);
				if(windowInTheWayNow!=windowInTheWay) {
					Refuse(DictationTexts.PressAgain);
					return;
				}
				dictationButtonContext.Microphones=listMicrophones??new List<DictationMicrophone>();
				dictationButtonContext.DeviceIdComputer=_dictationComputerSettings.GetDeviceId(dictationButtonContext.Microphones);
				Apply(DictationButtons.Decide(dictationButtonPress,dictationButtonContext),null,provNumPressed);
			});
		}

		///<summary>Whether the window in front, and the note box a press was meant for, are those of when it came: the note's window can have closed while
		///the microphones were looked for.</summary>
		private bool IsAsBefore(IDictationNotePlace? dictationNotePlace,DictationTarget? dictationTarget,string windowInTheWay) {
			IDictationNotePlace? dictationNotePlaceNow=FindPlaceInFront(out string windowInTheWayNow);
			return ReferenceEquals(dictationNotePlaceNow,dictationNotePlace) && dictationNotePlaceNow?.GetTarget()?.ProcNum==dictationTarget?.ProcNum
				&& windowInTheWayNow==windowInTheWay;//a procedure stays its window's
		}

		///<summary>The mode under way: a note or a treatment while its microphone is found or opened, while it records, and while the window asks about an interrupted
		///recording; Perio and Observations from their start to their stop. "" for none.</summary>
		private string GetMode() {
			if(IsPerioUnderWay()) {
				return SpeechButtonActions.Perio;
			}
			if(IsObservationsUnderWay()) {
				return SpeechButtonActions.Observations;
			}
			if(_current==null) {
				return "";
			}
			DictationFlowState state=_current.Flow.State;
			bool isUnderWay=_current.Flow.MustAskOnClose || (_current.Flow.Job==null && (state==DictationFlowState.New || state==DictationFlowState.Opening));
			return isUnderWay ? SpeechButtonActions.Note : "";
		}

		///<summary>The mode as the worn buttons have it: a treatment is recorded in the Dictation window as a note is, and has a button of its own.</summary>
		private string GetButtonMode() {
			string mode=GetMode();
			return mode==SpeechButtonActions.Note && _current!.Flow.Target.Kind==DictationPlaceKind.Treatment ? SpeechButtonActions.Treatment : mode;
		}

		///<summary>The note box of the window in front when it takes dictation, or Edit Procedure's, whose visit's group note does; windowInTheWay: the
		///title of one that must be finished first. An Edit Procedure window beside the program counts while it has the keyboard: it can be of another
		///patient, or another day, than the Chart the user has gone on to.</summary>
		private IDictationNotePlace? FindPlaceInFront(out string windowInTheWay) {
			Form? formBlocking=_desk.GetBlockingWindow(out windowInTheWay);
			if(formBlocking==null && windowInTheWay!="") {
				return null;
			}
			IDictationNotePlace? dictationNotePlace=_listPlaces.LastOrDefault(x => (formBlocking==null || ReferenceEquals(x.Window,formBlocking))
				&& x.GetTarget()!=null);
			if(dictationNotePlace==null) {
				Form? formInFront=formBlocking??_desk.GetActiveWindow();
				dictationNotePlace=_listPlaces.LastOrDefault(x => formInFront!=null && ReferenceEquals(x.Window,formInFront) && x.GetProcedure()!=null);
			}
			if(dictationNotePlace!=null) {
				windowInTheWay="";
			}
			return dictationNotePlace;
		}

		private void Apply(DictationButtonDecision dictationButtonDecision,IDictationNotePlace? dictationNotePlace,long provNumPressed) {
			if(dictationButtonDecision.Result!=DictationButtonResult.Ignored && dictationButtonDecision.Result!=DictationButtonResult.Refused) {
				NoteActivity();//though no key or mouse says so
			}
			switch(dictationButtonDecision.Result) {
				case DictationButtonResult.Start:
				case DictationButtonResult.Switch:
					EndMode();
					if(dictationButtonDecision.Action==SpeechButtonActions.Perio) {
						StartPerioWithButton(_desk.PatNumSelected,provNumPressed);
						break;
					}
					if(dictationButtonDecision.Action==SpeechButtonActions.Observations) {
						StartObservationsWithButton(_desk.PatNumSelected,provNumPressed);
						break;
					}
					if(dictationButtonDecision.Action==SpeechButtonActions.Treatment) {
						StartTreatmentWithButton(_desk.PatNumSelected,provNumPressed);
						break;
					}
					StartWithButton(dictationButtonDecision.Target!,dictationNotePlace,provNumPressed);
					break;
				case DictationButtonResult.End:
					if(dictationButtonDecision.Action==SpeechButtonActions.Perio) {
						StopPerio(_perioPlace!);
						break;
					}
					if(dictationButtonDecision.Action==SpeechButtonActions.Observations) {
						StopObservations();
						break;
					}
					if(_current!=null && _current.Flow.MustAskOnClose) {//while the microphone still opens there is nothing to send yet
						PlayTone(dictationButtonDecision.Tone);
						_current.Flow.StopAndSend();
					}
					break;
				case DictationButtonResult.Act:
					if(IsPerioUnderWay()) {
						ActOnPerio(dictationButtonDecision.Action);
						break;
					}
					if(IsObservationsUnderWay()) {
						ActOnObservations(dictationButtonDecision.Action);
						break;
					}
					if(dictationButtonDecision.Action!=SpeechButtonActions.Pause || _current==null) {
						break;
					}
					if(_current.Flow.IsPaused) {
						_current.Flow.Resume();
					}
					else {
						_current.Flow.Pause();
					}
					break;
				case DictationButtonResult.Refused:
					Refuse(dictationButtonDecision.Message);
					break;
			}
		}

		///<summary>Another mode's button: the mode under way ends as its own button ends it. A note's recording is sent, and what was said to the Perio Chart or the
		///Chart is still entered.</summary>
		private void EndMode() {
			EndPerioOpening();
			if(IsPerioUnderWay()) {
				StopPerio(_perioPlace!);
			}
			else if(IsObservationsUnderWay()) {
				StopObservations();
			}
			else if(_current!=null && _current.Flow.MustAskOnClose) {
				_current.Flow.StopAndSend();
			}
		}

		private void StartWithButton(DictationTarget dictationTarget,IDictationNotePlace? dictationNotePlace,long provNumPressed) {
			string problem=GetBusyText();
			problem=problem=="" ? GetVisitInTheWay() : problem;
			if(problem!="") {
				Refuse(problem);
				return;
			}
			CloseCurrent();
			DictationProcedure? dictationProcedure=dictationNotePlace?.GetProcedure();
			if(dictationProcedure!=null) {
				string problemVisit=StartIntoVisitNote(dictationNotePlace!,dictationProcedure,provNumPressed);
				if(problemVisit!="") {
					Refuse(problemVisit);
				}
				return;
			}
			if(dictationNotePlace!=null) {
				StartInto(dictationNotePlace,dictationTarget,provNumPressed);
				return;
			}
			DictationOpenAs dictationOpenAs=_parts.Records.GetOpenAs(dictationTarget);
			string problemNote=dictationOpenAs==DictationOpenAs.ChartAndCopyText ? "" : _desk.PrepareNote(dictationTarget);
			if(problemNote!="") {
				Refuse(problemNote);
				return;
			}
			if(dictationOpenAs==DictationOpenAs.ChartAndCopyText
				|| !_desk.OpenNote(dictationTarget,dictationOpenAs,x => StartInto(x,x.GetTarget()??dictationTarget,provNumPressed)))
			{
				Refuse(DictationVisitNote.TextNone);
			}
		}

		///<summary>Nothing starts: the tone, and the reason in the Dictation window, which the next press or Close takes away; beside a dictation that is
		///under way or not added yet, which stays as it is.</summary>
		private void Refuse(string message) {
			PlayTone(DictationTone.NotStarted);
			if(IsPerioUnderWay()) {
				_perioPlace!.Notice(message);
				return;
			}
			if(IsObservationsUnderWay()) {
				_observationPlace!.Notice(message);
				return;
			}
			if(GetBusyText()!="") {
				_current?.Window?.BringForward();
				_current?.Window?.Notice(message);
				return;
			}
			CloseCurrent();
			Form? formBlocking=_desk.GetBlockingWindow(out _);
			OpenWindow(new DictationTarget(DictationPlaceKind.Unknown,_desk.PatNumSelected,0),formBlocking==null ? null : new FrontPlace(formBlocking),
				canAddToNote:false).Flow.Refuse(message);
		}

		///<summary>No note box: it says which window is in front, so the reason shows above a blocking one.</summary>
		private sealed class FrontPlace:IDictationNotePlace {
			public Form? Window { get; }

			public FrontPlace(Form form) {
				Window=form;
			}

			public DictationTarget? GetTarget() {
				return null;
			}

			public DictationProcedure? GetProcedure() {
				return null;
			}

			public Rectangle GetNoteBounds() {
				return Rectangle.Empty;
			}

			public bool TryOpen(DictationTarget dictationTarget) {
				return false;
			}

			public void Insert(long jobNum,string text) {
				throw new InvalidOperationException("Not a note box.");
			}
		}
	}
}
