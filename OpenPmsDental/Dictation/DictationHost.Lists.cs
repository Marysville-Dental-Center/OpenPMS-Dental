// SCRIBE-4b and SCRIBE-6 (docs/specs/scribe-structured-entry.md, section 6; docs/specs/scribe-orders-documents-visits.md, section 1; docs/port-notes/SCRIBE-4b.md and
// SCRIBE-6.md): the dictations whose result is lines, in the main window's host: one recording in the Dictation window, whose text the practice's API makes a draft of
// (DictationListDraft); the lines go into the list of the Chart's Dictation tab, or into the window Dictate was pressed in (Edit Lab Case, Medical). They go there by
// themselves while that is on the screen for the same patient, and with Add to List otherwise. The text as dictated can always go into the visit's note. Also what the worn
// microphone's Treatment does, and what the tab says of the recording under way.
// Nothing here writes to the chart, and nothing logs a word of a dictation.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsDental {
	///<summary>A window that a dictation of its own kind fills: nothing of it is saved but by the window's own Save.</summary>
	public interface IDictationDraftPlace:IDictationNotePlace {
		///<summary>Puts the draft into the window's fields. False when the window has closed: the lines then go into the Chart's list.</summary>
		bool TryTakeDraft(DictationListResult dictationListResult);
	}

	///<summary>A dictation for the Chart's list as its tab says it. Immutable.</summary>
	public sealed class DictationRecorded {
		public DictationPlaceKind Kind { get; }
		public DictationFlowState State { get; }
		public bool IsPaused { get; }
		///<summary>Its lines are being written.</summary>
		public bool IsWriting { get; }
		///<summary>Why it waits, or why there are no lines; "" for nothing to say.</summary>
		public string Text { get; }
		///<summary>Something went wrong, or nothing is heard.</summary>
		public bool IsProblem { get; }

		public DictationRecorded(DictationPlaceKind kind,DictationFlowState state,bool isPaused,bool isWriting,string text,bool isProblem) {
			Kind=kind;
			State=state;
			IsPaused=isPaused;
			IsWriting=isWriting;
			Text=text;
			IsProblem=isProblem;
		}
	}

	public sealed partial class DictationHost {
		#region For the Chart
		///<summary>The recording for the Chart's list of this patient that is in the Dictation window, null for none.</summary>
		public DictationRecorded? GetRecorded(long patNum) {
			if(_current==null || patNum==0 || _current.Flow.Target.PatNum!=patNum || !DictationListKinds.IsForList(_current.Flow.Target.Kind) || _current.Place is IDictationDraftPlace) {
				return null;
			}
			DictationJobFlow dictationJobFlow=_current.Flow;
			DictationListDraft? dictationListDraft=_current.ListDraft;
			bool isReady=dictationJobFlow.State==DictationFlowState.Ready;
			string text=isReady ? dictationListDraft?.StatusText??"" : dictationJobFlow.StatusText;
			bool isProblem=dictationJobFlow.State==DictationFlowState.Failed || dictationJobFlow.State==DictationFlowState.Interrupted
				|| (isReady && dictationListDraft?.State==DictationDraftState.Failed);
			return new DictationRecorded(dictationJobFlow.Target.Kind,dictationJobFlow.State,dictationJobFlow.IsPaused,isReady && dictationListDraft?.State==DictationDraftState.Making,
				text,isProblem);
		}

		///<summary>Dictate, in the Chart: one recording in the Dictation window. procNum: the planned procedure it is dictated of, 0 for none. Pressed again while it records it
		///is stopped and sent (StopRecorded).</summary>
		public void DictateList(DictationPlaceKind dictationPlaceKind,long patNum,long procNum,Form? formOwner) {
			if(UnavailableText!="") {
				_desk.ShowMessage(UnavailableText);
				return;
			}
			if(_isObserving || GetVisitInTheWay()!="") {
				_desk.ShowMessage(_isObserving ? TextObservationsUnderWay : GetVisitInTheWay());
				return;
			}
			if(!TryFree()) {
				return;
			}
			StartList(dictationPlaceKind,patNum,procNum,0,formOwner==null ? null : new FrontPlace(formOwner));
		}

		private void StartList(DictationPlaceKind dictationPlaceKind,long patNum,long procNum,long provNumPressed,IDictationNotePlace? dictationNotePlace) {
			Current current=OpenWindow(new DictationTarget(dictationPlaceKind,patNum,procNum),dictationNotePlace,canAddToNote:true);
			current.IsFromButton=provNumPressed>0;
			Record(current,provNumPressed,x => current.Flow.Start(x));
			Changed?.Invoke();
		}

		///<summary>The button that started it, pressed again.</summary>
		public void StopRecorded() {
			if(_current?.Flow.State==DictationFlowState.Recording) {
				_current.Flow.StopAndSend();
			}
		}

		///<summary>Pause of the tab, and Resume.</summary>
		public void PauseRecorded() {
			if(_current?.Flow.State!=DictationFlowState.Recording) {
				return;
			}
			if(_current.Flow.IsPaused) {
				_current.Flow.Resume();
			}
			else {
				_current.Flow.Pause();
			}
			Changed?.Invoke();
		}
		#endregion For the Chart

		#region For a window that a dictation fills
		///<summary>Dictate in Edit Lab Case or Medical; pressed again while it records, stops and sends it.</summary>
		public void DictateInto(IDictationDraftPlace dictationDraftPlace) {
			if(IsRecordingFor(dictationDraftPlace)) {
				_current!.Flow.StopAndSend();
				return;
			}
			if(UnavailableText!="" || GetVisitInTheWay()!="") {
				_desk.ShowMessage(UnavailableText!="" ? UnavailableText : GetVisitInTheWay());
				return;
			}
			DictationTarget? dictationTarget=dictationDraftPlace.GetTarget();
			if(dictationTarget==null || !TryFree()) {
				return;
			}
			StartList(dictationTarget.Kind,dictationTarget.PatNum,0,0,dictationDraftPlace);
		}
		#endregion For a window that a dictation fills

		///<summary>The worn microphone's Treatment: the Chart of the selected patient on its Dictation tab, and a treatment recorded there. It is never one of a planned procedure that
		///happens to be selected: whoever wears the microphone does not see that.</summary>
		private void StartTreatmentWithButton(long patNum,long provNumPressed) {
			IObservationPlace? observationPlace=_desk.OpenObservations(patNum);
			if(WaitForChart(patNum,() => StartTreatmentWithButton(patNum,provNumPressed),Refuse,SpeechButtonActions.Treatment,provNumPressed)) {
				return;
			}
			if(observationPlace==null || observationPlace.PatNum!=patNum) {
				Refuse(TextObservationsNotOpened);
				return;
			}
			string problem=observationPlace.GetStartProblem(provNumPressed);
			if(problem!="") {
				PlayTone(DictationTone.NotStarted);
				observationPlace.Notice(problem);
				return;
			}
			problem=_isObserving ? TextObservationsFinishing : GetBusyText();
			problem=problem=="" ? GetVisitInTheWay() : problem;
			if(problem!="") {
				Refuse(problem);
				return;
			}
			CloseCurrent();
			Form? formOwner=_desk.GetActiveWindow();
			StartList(DictationPlaceKind.Treatment,patNum,0,provNumPressed,formOwner==null ? null : new FrontPlace(formOwner));
		}

		#region The lines
		private DictationListDraft? MakeListDraft(DictationJobFlow dictationJobFlow) {
			if(!DictationListKinds.IsDrafted(dictationJobFlow.Target.Kind)) {
				return null;
			}
			return new DictationListDraft(dictationJobFlow,new DictationListDraftOptions(_speechClient!,_speechSetup!.AreDraftsOn) {
				FuncRequest=_parts.FuncListRequest,ActionBackground=_parts.ActionBackground,ActionInvoke=_parts.ActionInvoke,ActionLog=_parts.ActionLog,
			});
		}

		///<summary>The state of a draft changed: the tab says it, and lines that are made go into the list by themselves when that is what is on the screen.</summary>
		private void HearListDraft(Current current) {
			if(!ReferenceEquals(_current,current)) {
				return;
			}
			Changed?.Invoke();
			if(current.ListDraft!.State!=DictationDraftState.Made) {
				return;
			}
			int generation=_generation;
			_parts.ActionInvoke(() => {//after the window has drawn it
				if(generation==_generation && ReferenceEquals(_current,current) && current.ListDraft.State==DictationDraftState.Made && CanAddByItself(current)) {
					AddLines(current);
				}
			});
		}

		private bool CanAddByItself(Current current) {
			if(current.Window?.HasCorrectedText==true) {
				return false;//closing the window would lose what was typed
			}
			if(current.Place is IDictationDraftPlace) {
				return true;
			}
			_desk.GetBlockingWindow(out string title);
			return title=="" && _observationPlace!=null && _observationPlace.IsShown && _observationPlace.PatNum==current.Flow.Target.PatNum
				&& _observationPlace.GetStartProblem(GetProvNumOfLines(current))=="";
		}

		///<summary>The provider of dictated treatment gets every entry; orders are nobody's entries, so another provider's go beside the lines that wait.</summary>
		private static long GetProvNumOfLines(Current current) {
			return current.Flow.Target.Kind==DictationPlaceKind.Treatment ? current.Flow.Job?.ProvNum??current.Flow.ProvNum : 0;
		}

		///<summary>Add to List: "" when the lines are where they belong, else why not, and the dictation stays in the window. The job stays in Dictations until its lines are dealt with.
		///</summary>
		private string AddLines(Current current) {
			DictationListResult? dictationListResult=current.ListDraft?.Result;
			if(dictationListResult==null || (current.Flow.Actions&DictationActions.AddToNote)==0) {
				return "";
			}
			if(current.Place is IDictationDraftPlace dictationDraftPlace && dictationDraftPlace.TryTakeDraft(dictationListResult)) {
				CloseTaken(current,dictationListResult);
				return "";
			}
			_desk.GetBlockingWindow(out string title);
			if(title!="") {
				return "Finish "+title+" first.";
			}
			long patNum=current.Flow.Target.PatNum;
			IObservationPlace? observationPlace=_desk.OpenObservations(patNum);
			if(observationPlace==null || observationPlace.PatNum!=patNum) {
				return _desk.GetChartState(patNum)==DictationChartState.OnTheWay ? TextChartLoading : TextObservationsNotOpened;
			}
			long provNum=GetProvNumOfLines(current);
			string problem=observationPlace.GetStartProblem(provNum);
			if(problem=="") {
				problem=observationPlace.AddDraft(dictationListResult,provNum);
			}
			if(problem=="") {
				CloseTaken(current,dictationListResult);
			}
			return problem;
		}

		private void CloseTaken(Current current,DictationListResult dictationListResult) {
			_dictDraftKinds[dictationListResult.JobNum]=dictationListResult.DraftKind;
			ForgetCorrections(_userNum,dictationListResult.JobNum);
			current.Flow.AddToNote(dictationListResult.TextTranscribed);
			Changed?.Invoke();
		}

		///<summary>Add as Dictated: the text into the window it was dictated in, or into the visit's note.</summary>
		private string AddTextOfList(Current current,string text) {
			if(current.Place is IDictationDraftPlace dictationDraftPlace && dictationDraftPlace.TryOpen(current.Flow.Target)) {
				return AddToNote(current,text);
			}
			//Dictated on another day it belongs to that day's visit.
			DateTime dateDictated=current.Flow.DateDictated;
			DateTime dateToday=_parts.TimeProvider.GetLocalNow().Date;
			DictationTarget? dictationTarget=dateDictated==dateToday ? _parts.Records.GetVisitNote(current.Flow.Target.PatNum)
				: _parts.Records.GetVisitNoteOf(current.Flow.Target.PatNum,dateDictated);
			return dictationTarget==null ? DictationListKinds.GetNoVisitNote(dateDictated,dateToday) : AddToNote(current,text,dictationTarget);
		}
		#endregion The lines
	}
}
