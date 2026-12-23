// SCRIBE-5b (docs/specs/scribe-structured-entry.md, sections 1 and 3; docs/port-notes/SCRIBE-5b.md): charting a perio exam by voice, live, without a window.
// LiveVoiceSession gives the texts of what was said, in its order; PerioReader reads them, and what it answers is done on the chart (IPerioVoiceChart) and checked by
// reading the chart back. It lives as long as the window: a mode that is started again does not trust a position that a loss had made doubtful.
// The rule everything here follows: a wrong reading on a patient's chart is far worse than one not read. So
// - a phrase begun before the operator moved, or another exam was selected, is not entered; one that went on after it ends the trust in the position too,
//   because nobody can tell which of its words were for which place;
// - only a named tooth and side, a click on a cell, or a key that moved the cell or changed a value says where the readings go; an option changed does not;
// - words that will never be answered (the end, a lost microphone, a window over the chart) end that trust as a lost phrase does;
// - when the chart does not show what was entered, nothing more is entered, and that is said;
// - a button is done in its order with what was said before it.
// The sound of a phrase is in memory only. What is said is patient data: it is in HeardLast and nowhere else, never in a log or an exception.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Speech.Readers;

namespace OpenPmsDentalBusiness.Api.Speech {
	///<summary>One Perio Chart window's voice charting, for as long as the window is open. Every public member is used on the window's thread.</summary>
	public sealed class PerioVoiceSession:LiveVoiceSession {
		private readonly PerioVoiceOptions _options;
		private readonly IPerioVoiceChart _chart;
		private readonly PerioReader _perioReader;
		private readonly string _prompt;
		private readonly List<PerioVoiceMark> _listMarks=new List<PerioVoiceMark>();
		private readonly List<PerioSite> _listSitesLast=new List<PerioSite>();
		private long _examNum;
		///<summary>Nothing was ever said or clicked in this exam: the first empty cell, which the window selects, is where it starts.</summary>
		private bool _isFresh=true;
		///<summary>Phrases begun before this sample were said for another exam.</summary>
		private long _sampleExam;
		///<summary>The exams that were left, and those of them whose skipped teeth may not be as the operator believes: a "skip" said there was lost. It is asked when they are
		///back.</summary>
		private readonly HashSet<long> _hashSetExamsLeft=new HashSet<long>();
		private readonly HashSet<long> _hashSetExamsSkipDoubted=new HashSet<long>();
		///<summary>The last time the operator moved: the samples taken then, and what the reader was told.</summary>
		private long _sampleTakenAtMove;
		private long _sampleMoved;

		public PerioVoiceSession(PerioVoiceOptions perioVoiceOptions):base(perioVoiceOptions) {
			_options=perioVoiceOptions;
			_chart=perioVoiceOptions.Chart;
			_perioReader=new PerioReader(perioVoiceOptions.Numbering);
			_prompt=PerioPrompt.Get(perioVoiceOptions.Numbering);
			_examNum=_chart.ExamNum;
		}

		#region What the window shows
		///<summary>Paused by the words "stop listening": the microphone still listens for "start listening".</summary>
		public bool IsPausedByVoice { get; private set; }
		///<summary>The last site of the chart was read: there is nothing after it.</summary>
		public bool IsAtEnd { get; private set; }

		public PerioTrust Trust {
			get {
				return _perioReader.Trust;
			}
		}

		///<summary>The question whether the skipped teeth are right is to be asked.</summary>
		public bool IsSkipQuestion {
			get {
				return _perioReader.IsSkipConfirmationWanted;
			}
		}

		public List<int> SkippedTeeth {
			get {
				return PerioReader.GetSkippedTeeth(_chart);
			}
		}

		public PerioSite? Position {
			get {
				return _chart.Current;
			}
		}

		///<summary>The cells the last phrase changed.</summary>
		public IReadOnlyList<PerioSite> SitesLast {
			get {
				return _listSitesLast;
			}
		}

		///<summary>What the operator is still to look at. A mark goes when one of its readings was changed.</summary>
		public IReadOnlyList<PerioVoiceMark> Marks {
			get {
				_listMarks.RemoveAll(x => x.Readings.Any(y => _chart.GetReading(y.Site)!=y.Value));
				return _listMarks;
			}
		}
		#endregion What the window shows

		#region Start, pause, end
		private protected override string Prompt {
			get {
				return _prompt;
			}
		}

		private protected override string TextFailed {
			get {
				return PerioVoiceTexts.Failed;
			}
		}

		private protected override string PrepareStart() {
			_listSitesLast.Clear();
			string problem=_chart.ExamProblem;
			if(problem=="" && _chart.ExamNum!=_examNum) {
				ExamChanged(isNew:false);
			}
			return problem;
		}

		private protected override void OnStarted() {
			PerioSite? perioSite=_chart.Current;
			_perioReader.RecordingStarted();
			_sampleExam=0;
			_sampleMoved=0;
			_sampleTakenAtMove=0;
			if(_isFresh && perioSite!=null && _chart.GetReading(perioSite.Value)==null) {
				_perioReader.PositionSet(0);//where an exam begins; on a cell that is filled, the operator says where
			}
			_isFresh=false;
		}

		private protected override void OnResuming() {
			EndPauseByVoice();
		}

		private void EndPauseByVoice() {
			if(IsPausedByVoice) {
				_perioReader.Read("start listening",_chart);
				IsPausedByVoice=false;
			}
		}

		private protected override bool IsIdleCounted {
			get {
				return State==PerioVoiceState.Listening || IsPausedByVoice;
			}
		}

		private protected override void OnIdle() {
			EndPauseByVoice();
		}

		private protected override void OnFinished() {
			AddChecks(_perioReader.Read("stop",_chart).SitesToCheck);
		}

		///<summary>The position is doubtful from here on, also at the next start.</summary>
		private protected override void OnWordsLost() {
			_perioReader.DropPosition(isSkipPossible:true);
		}

		private protected override void OnEnded() {
			_listSitesLast.Clear();
			IsPausedByVoice=false;
		}
		#endregion Start, pause, end

		#region The operator
		///<summary>The operator clicked a cell or moved with the keys: readings go on from there. What was said before is not entered any more.</summary>
		public void PositionSet() {
			TakeMoment(_perioReader.PositionSet);
		}

		///<summary>The operator typed a value, and the chart went on by itself. Readings go on there. isOnAnotherSide: to another tooth or side; what else is said may then be about
		///the tooth just typed, so it must be named.</summary>
		public void ValueTyped(bool isOnAnotherSide) {
			TakeMoment(x => _perioReader.ValueTyped(x,isOnAnotherSide));
		}

		///<summary>The operator changed an option of the chart, the advance order or the direction, marked teeth, or the exam was loaded again. What was said before is not
		///entered any more, and the tooth and side must be said: this is no position, and it ends no request for one. Before anything was said or clicked in the exam
		///it changes nothing: readings begin where the window begins.</summary>
		public void OptionChanged() {
			if(_isFresh) {
				return;
			}
			TakeMoment(_perioReader.OptionChanged);
		}

		private void TakeMoment(Func<long,IReadOnlyList<PerioSite>> funcTell) {
			_isFresh=false;
			IsAtEnd=false;
			_listSitesLast.Clear();
			AddChecks(funcTell(MarkMoment()));
			NoteEntered();
			NoticeText="";
			DropButtons();
			RaiseChanged();
		}

		///<summary>Another exam is selected, or the one selected can be changed no more. isNew: it was made just now, so readings begin at its first cell.
		///</summary>
		public void ExamChanged(bool isNew) {
			_hashSetExamsLeft.Add(_examNum);
			if(_perioReader.IsSkipConfirmationWanted) {
				_hashSetExamsSkipDoubted.Add(_examNum);
			}
			_examNum=_chart.ExamNum;
			_perioReader.Reset();
			if(_hashSetExamsSkipDoubted.Remove(_examNum)) {
				_perioReader.DropPosition(isSkipPossible:true);
			}
			IsAtEnd=false;
			_listMarks.Clear();
			_listSitesLast.Clear();
			_sampleExam=MarkMoment();
			_isFresh=!isNew && !IsRecording;
			if(isNew) {
				_perioReader.PositionSet(_sampleExam);
			}
			HeardLast="";
			NoticeText="";
			DropButtons();
			if(IsPausedByVoice) {
				IsPausedByVoice=false;//the reader begins anew too
				State=PerioVoiceState.Listening;
			}
			string problem=IsRecording ? _chart.ExamProblem : "";
			if(problem!="") {
				End(GetProblemNow(problem));
				return;
			}
			RaiseChanged();
		}

		///<summary>The exam has another number now: what is charted in it was saved as a new exam, because another user changed it. Nothing on the chart changed, so everything goes on
		///as it was.</summary>
		public void ExamSavedAsNew() {
			if(_hashSetExamsLeft.Contains(_examNum)) {
				_hashSetExamsLeft.Add(_chart.ExamNum);
			}
			_examNum=_chart.ExamNum;
		}

		private static string GetProblemNow(string problem) {
			return problem==PerioVoiceTexts.NoExam ? PerioVoiceTexts.ExamGone : problem==PerioVoiceTexts.ReadOnlyExam ? PerioVoiceTexts.ExamNowReadOnly : problem;
		}

		///<summary>What was said before this moment is not for where the chart is now.</summary>
		private long MarkMoment() {
			if(IsRecording) {
				_sampleMoved=MarkMoment(out _sampleTakenAtMove);
				return _sampleMoved;
			}
			return 0;
		}

		///<summary>Undo, Back, Repeat or Next Tooth, of the panel (isOnScreen) or of the worn microphone. It waits for what was said before it, as the same word
		///would. On the screen, with nothing on its way, Next Tooth goes on from the cell that is seen there; not while the tooth and side are asked for, which it does not
		///answer.</summary>
		public void Press(PerioVoiceButton button,bool isOnScreen) {
			if(State!=PerioVoiceState.Listening && (State!=PerioVoiceState.Paused || IsPausedByVoice)) {
				return;
			}
			DoInOrder(() => Do(button),() => button==PerioVoiceButton.NextTooth && isOnScreen && Trust==PerioTrust.Known && TryNextTooth());
		}

		///<summary>From the cell on the screen to the first of the next side, as a click there would.</summary>
		private bool TryNextTooth() {
			PerioSite? perioSiteFrom=_chart.Current;
			PerioSite? perioSite=perioSiteFrom;
			for(int i=0;i<4 && perioSite!=null;i++) {
				PerioSite? perioSiteNext=_chart.GetNext(perioSite.Value);
				if(perioSiteNext==null || perioSiteNext.Value==perioSite.Value) {
					return false;
				}
				perioSite=perioSiteNext;
				if(!perioSite.Value.IsSameSide(perioSiteFrom!.Value)) {
					if(!_chart.Select(perioSite.Value)) {
						return false;
					}
					PositionSet();
					return true;
				}
			}
			return false;
		}

		private void Do(PerioVoiceButton button) {
			if(IsCovered()) {
				_perioReader.DropPosition(isSkipPossible:false);
				NotEntered(null,PerioVoiceTexts.Covered);
				return;
			}
			switch(button) {
				case PerioVoiceButton.Undo:
					Apply(_perioReader.Read("undo",_chart),null);
					break;
				case PerioVoiceButton.Back:
					Apply(_perioReader.Read("back",_chart),null);
					break;
				case PerioVoiceButton.NextTooth:
					Apply(_perioReader.Read("next tooth",_chart),null);
					break;
				case PerioVoiceButton.Repeat:
					Apply(_perioReader.Read("repeat",_chart),null);
					break;
			}
		}

		private void DropButtons() {
			if(DropHeld()) {
				NoticeText=PerioVoiceTexts.ButtonDropped;
			}
		}

		///<summary>The operator looked at every marked place, and it is right.</summary>
		public void MarksChecked() {
			_listMarks.Clear();
			RaiseChanged();
		}

		///<summary>The teeth marked skipped are right.</summary>
		public void SkippedTeethConfirmed() {
			_perioReader.SkippedTeethConfirmed();
			RaiseChanged();
		}
		#endregion The operator

		#region What was heard
		private protected override void BeforeHeard() {
			if(_chart.ExamNum!=_examNum) {
				ExamChanged(isNew:false);//the window had not said so
			}
		}

		private protected override void ReadPhrase(PhraseHeard phraseHeard,long end) {
			//A phrase begun before a click, or another exam, that was still going on after it: whose are its words? Its last 200 ms are quiet that was kept.
			bool isAcross=phraseHeard.Phrase.SpeechStart<_sampleMoved
				&& end-SamplesKept>_sampleTakenAtMove;
			if(phraseHeard.Phrase.SpeechStart<_sampleExam) {
				if(isAcross) {
					_perioReader.DropPosition(isSkipPossible:true);
				}
				if(PerioReader.IsSkipPossible(phraseHeard.IsLost ? null : phraseHeard.Text)) {
					_hashSetExamsSkipDoubted.UnionWith(_hashSetExamsLeft);
					if(_hashSetExamsSkipDoubted.Remove(_examNum)) {
						_perioReader.DropPosition(isSkipPossible:true);//it is shown again already
					}
				}
				NotEntered(phraseHeard.Text??"",PerioVoiceTexts.OtherExam);
				return;
			}
			if(!_perioReader.IsPaused && IsCovered()) {
				_perioReader.DropPosition(isSkipPossible:true);
				NotEntered(phraseHeard.Text??"",PerioVoiceTexts.Covered);
				return;
			}
			string problem=_chart.ExamProblem;
			if(problem!="") {
				_perioReader.DropPosition(isSkipPossible:true);
				End(GetProblemNow(problem));
				return;
			}
			PerioReading perioReading=_perioReader.Read(phraseHeard,_chart);
			if(perioReading.Reason==PerioNotReadReason.SpokenBeforeMove && isAcross) {
				_perioReader.DropPosition(isSkipPossible:false);//the reader has asked for the skipped teeth if it must
			}
			Apply(perioReading,phraseHeard.Text??"");
		}

		///<summary>A window over the chart waits for the operator, and may be about to change what is under it. Not once it was stopped: the last words were said
		///before the window opened, which may be the note that is dictated next.</summary>
		private bool IsCovered() {
			return State!=PerioVoiceState.Finishing && _chart.IsCovered;
		}

		///<summary>words: null for a button.</summary>
		private void NotEntered(string? words,string notice) {
			HeardLast=words??HeardLast;
			IsLastEntered=false;
			NoticeText=notice;
			_listSitesLast.Clear();
		}

		///<summary>Does what the reader answered, all of it at the sites it names, and looks whether the chart shows it. words: null for a button.</summary>
		private void Apply(PerioReading perioReading,string? words) {
			if(!perioReading.IsRead) {
				AddChecks(perioReading.SitesToCheck);
				if(perioReading.Reason!=PerioNotReadReason.Paused) {
					NotEntered(words,PerioVoiceTexts.GetNotRead(perioReading));
				}
				return;
			}
			string problem=_chart.GetProblem(perioReading.Actions);
			if(problem!="") {
				_perioReader.DropPosition(isSkipPossible:false);
				NotEntered(words,problem);
				return;
			}
			_listSitesLast.Clear();
			HeardLast=words??HeardLast;
			IsLastEntered=true;
			IsAtEnd=perioReading.IsAtEnd;
			NoticeText="";
			NoteEntered();
			bool isDone=true;
			foreach(PerioAction perioAction in perioReading.Actions) {
				switch(perioAction.Kind) {
					case PerioActionKind.Reading:
					case PerioActionKind.Clear:
					case PerioActionKind.Flag:
						isDone&=_chart.Do(perioAction);
						if(!_listSitesLast.Contains(perioAction.Site)) {
							_listSitesLast.Add(perioAction.Site);
						}
						break;
					case PerioActionKind.Skip:
						isDone&=_chart.Do(perioAction);
						break;
				}
			}
			if(perioReading.Position!=null) {
				isDone&=_chart.Select(perioReading.Position.Value);
			}
			if(!isDone || !IsOnChart(perioReading)) {
				AddChecks(_listSitesLast);
				_perioReader.DropPosition(isSkipPossible:false);
				IsLastEntered=false;
				End(PerioVoiceTexts.Disagree);
				return;
			}
			AddChecks(perioReading.SitesToCheck);
			AddMarks(perioReading);
			foreach(PerioAction perioAction in perioReading.Actions.Where(x => x.Kind==PerioActionKind.Command)) {
				DoCommand(perioAction.Command,perioReading);
			}
		}

		///<summary>Whether the chart holds what the phrase was to leave there.</summary>
		private bool IsOnChart(PerioReading perioReading) {
			Dictionary<PerioSite,int?> dictValues=new Dictionary<PerioSite,int?>();
			foreach(PerioAction perioAction in perioReading.Actions) {
				switch(perioAction.Kind) {
					case PerioActionKind.Reading:
						dictValues[perioAction.Site]=perioAction.Value;
						break;
					case PerioActionKind.Clear:
						dictValues[perioAction.Site]=null;
						break;
					case PerioActionKind.Flag:
						if(((_chart.GetFlags(perioAction.Site) & perioAction.Flag)!=0)!=perioAction.IsOn) {
							return false;
						}
						break;
					case PerioActionKind.Skip:
						if(_chart.IsSkipped(perioAction.Tooth)!=perioAction.IsOn) {
							return false;
						}
						break;
				}
			}
			return dictValues.All(x => _chart.GetReading(x.Key)==x.Value) && (perioReading.Position==null || _chart.Current==perioReading.Position);
		}

		private void AddMarks(PerioReading perioReading) {
			if(perioReading.Actions.Any(x => x.Command==PerioCommand.Undo)) {
				return;//what it brings back was marked when it was said
			}
			if(perioReading.MaybeTooth!=null) {
				_listMarks.Add(new PerioVoiceMark(PerioVoiceMarkKind.MaybeTooth,
					GetReadings(perioReading.Actions.Where(x => x.Kind==PerioActionKind.Reading).Select(x => x.Site)),perioReading.MaybeTooth.Value));
			}
			IReadOnlyList<PerioReadingAt> listHigh=GetReadings(perioReading.Actions.Where(x => x.IsHigh).Select(x => x.Site));
			if(listHigh.Count>0) {
				_listMarks.Add(new PerioVoiceMark(PerioVoiceMarkKind.High,listHigh));
			}
		}

		private void AddChecks(IReadOnlyList<PerioSite> listPerioSites) {
			IReadOnlyList<PerioReadingAt> listReadings=GetReadings(listPerioSites);
			if(listReadings.Count>0) {
				_listMarks.Add(new PerioVoiceMark(PerioVoiceMarkKind.Check,listReadings));
			}
		}

		private IReadOnlyList<PerioReadingAt> GetReadings(IEnumerable<PerioSite> listPerioSites) {
			return listPerioSites.Distinct().Where(x => _chart.GetReading(x)!=null).Select(x => new PerioReadingAt(x,_chart.GetReading(x)!.Value)).ToList();
		}

		private void DoCommand(PerioCommand perioCommand,PerioReading perioReading) {
			if(!IsRecording) {
				return;
			}
			switch(perioCommand) {
				case PerioCommand.Stop:
					EndAsked();
					break;
				case PerioCommand.StopListening:
					if(State==PerioVoiceState.Listening) {
						IsPausedByVoice=true;
						State=PerioVoiceState.Paused;
					}
					break;
				case PerioCommand.StartListening:
					if(IsPausedByVoice) {
						IsPausedByVoice=false;
						State=PerioVoiceState.Listening;
					}
					break;
				case PerioCommand.Repeat:
					Speak(PerioVoiceTexts.GetSpoken(perioReading.Repeated));
					break;
				case PerioCommand.GiveFeedback:
				case PerioCommand.StopGivingFeedback:
					NoticeText=PerioVoiceTexts.NoFeedback;
					break;
				case PerioCommand.TripletsOn:
				case PerioCommand.TripletsOff:
					_chart.SetTriplets(perioCommand==PerioCommand.TripletsOn);
					break;
				case PerioCommand.CreateExam:
				case PerioCommand.CopyPreviousExam:
					_chart.CreateExam(perioCommand==PerioCommand.CopyPreviousExam);
					break;
			}
		}

		private void Speak(string text) {
			if(text=="") {
				NoticeText=PerioVoiceTexts.NothingToRepeat;
				return;
			}
			if(State!=PerioVoiceState.Listening) {
				_options.ActionSpeak(text,() => { });//the microphone is closed already
				return;
			}
			//The microphone would hear the numbers, and they would be readings.
			CloseMicrophoneWhile(x => _options.ActionSpeak(text,x));
		}
		#endregion What was heard
	}
}
