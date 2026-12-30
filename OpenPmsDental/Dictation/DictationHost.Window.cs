// SCRIBE-1c (docs/specs/scribe-1-dictation.md, sections 2 to 5; port note SCRIBE-1c): the host's one Dictation window and My dictations: how a dictation
// starts and finds its microphone and speaker, how its text reaches the note, the recordings never sent, and what My dictations' buttons do.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsDental {
	public sealed partial class DictationHost {
		private Current? _current;
		///<summary>The names and places My dictations shows, read once each time it is opened: its list is drawn again at every event.</summary>
		private readonly Dictionary<long,string> _dictNames=new Dictionary<long,string>();
		private readonly Dictionary<(DictationPlaceKind kind,long procNum),string> _dictWheres=new Dictionary<(DictationPlaceKind,long),string>();
		///<summary>Texts corrected in a window that was closed without its user (a log off), or whose note did not open: shown again when the same user
		///opens the dictation while the program runs. In memory alone: a transcript is never written to this computer's disk.</summary>
		private readonly Dictionary<(long userNum,long jobNum),string> _dictCorrections=new Dictionary<(long,long),string>();
		///<summary>SCRIBE-3: the same, of their drafts.</summary>
		private readonly Dictionary<(long userNum,long jobNum),DictationDraftsKept> _dictDraftsKept=new Dictionary<(long,long),DictationDraftsKept>();
		///<summary>SCRIBE-3: the kind of draft each job's text came from, from Add to Note until the note is saved.</summary>
		private readonly Dictionary<long,string> _dictDraftKinds=new Dictionary<long,string>();
		///<summary>SCRIBE-3: what the user sees first, and the auto note they filled last.</summary>
		private DictationDraftChoice _dictationDraftChoice=new DictationDraftChoice();

		///<summary>The dictation in the Dictation window.</summary>
		private sealed class Current {
			public DictationJobFlow Flow { get; }
			///<summary>SCRIBE-3: null while the practice has drafts off.</summary>
			public DictationDrafts? Drafts { get; }
			///<summary>SCRIBE-4b: the lines made of it; null for a note and for an exam.</summary>
			public DictationListDraft? ListDraft { get; }
			public IDictationWindow? Window;
			///<summary>The note box it goes into; null for one opened without its note.</summary>
			public IDictationNotePlace? Place { get; }
			///<summary>Started with a worn button: the tones say what became of it.</summary>
			public bool IsFromButton;
			public DictationFlowState StateHeard;

			public Current(DictationJobFlow dictationJobFlow,IDictationNotePlace? dictationNotePlace,DictationDrafts? dictationDrafts,DictationListDraft? dictationListDraft) {
				ListDraft=dictationListDraft;
				Flow=dictationJobFlow;
				Drafts=dictationDrafts;
				Place=dictationNotePlace;
			}
		}

		#region The Dictation window
		///<summary>Makes room for another dictation: the window on the screen closes, and what it holds stays in My dictations. False while it records, or
		///while its text was corrected and is not in the note: that is said, and it comes to the front.</summary>
		private bool TryFree() {
			string problem=GetBusyText();
			if(problem=="") {
				CloseCurrent();
				return true;
			}
			_desk.ShowMessage(problem);
			_current?.Window?.BringForward();
			return false;
		}

		private string GetBusyText() {
			if(IsPerioUnderWay() || IsObservationsUnderWay()) {
				return DictationTexts.FinishFirst;//one recorder at a time, also before any dictation was opened
			}
			if(_current==null) {
				return "";
			}
			if(GetMode()!="") {
				return DictationTexts.FinishFirst;
			}
			if(_current.Window?.HasCorrectedText!=true) {
				return "";
			}
			string addFirst=_current.Flow.Target.Kind==DictationPlaceKind.Exam ? DictationTexts.AddFirstExam : DictationTexts.AddFirst;
			return _current.Flow.State==DictationFlowState.Ready ? addFirst : DictationTexts.CopyFirst;
		}

		///<summary>Ends what the window holds without a question and closes it. A recording this ends is kept on this computer, and the tone says that it
		///ended; a corrected text is kept for its user.</summary>
		private void CloseCurrent() {
			Current? current=_current;
			if(current==null) {
				return;
			}
			if(current.Flow.State==DictationFlowState.Recording) {
				PlayTone(DictationTone.Ended);
			}
			KeepCorrection(current);
			_current=null;
			current.Flow.Dispose();
			current.Window?.CloseNow();
			Changed?.Invoke();
		}

		///<summary>The text of a window that closes without its user's word, when they corrected it: kept until they open the dictation again.</summary>
		private void KeepCorrection(Current current) {
			if(current.Window?.HasCorrectedText==true && current.Flow.State==DictationFlowState.Ready && current.Flow.Job!=null) {
				KeepCorrection(current,_userNum,current.Flow.Job.JobNum,current.Window.CorrectedText);
			}
		}

		private void KeepCorrection(Current current,long userNum,long jobNum,string text) {
			_dictCorrections[(userNum,jobNum)]=current.Drafts==null ? text : current.Drafts.TextDictated;
			if(current.Drafts!=null) {
				_dictDraftsKept[(userNum,jobNum)]=current.Drafts.GetKept();
			}
		}

		///<summary>What was kept of dictation jobNum's corrections, "" for none; asked once its text is shown.</summary>
		private string TakeCorrection(long jobNum) {
			return _dictCorrections.Remove((_userNum,jobNum),out string? text) ? text : "";
		}

		///<summary>SCRIBE-3: the same for its drafts, null for none.</summary>
		private DictationDraftsKept? TakeDraftsKept(long jobNum) {
			return _dictDraftsKept.Remove((_userNum,jobNum),out DictationDraftsKept? dictationDraftsKept) ? dictationDraftsKept : null;
		}

		private void ForgetCorrections(long userNum,long jobNum) {
			_dictCorrections.Remove((userNum,jobNum));
			_dictDraftsKept.Remove((userNum,jobNum));
			_dictVisitNotesKept.Remove((userNum,jobNum));
		}

		///<summary>SCRIBE-3: As Dictated, Summary and Filled Template of the texts to check, null while the practice has drafts off: the window is then as
		///without them.</summary>
		private DictationDrafts? MakeDrafts(DictationJobFlow dictationJobFlow) {
			if(!_speechSetup!.AreDraftsOn || DictationListKinds.IsForList(dictationJobFlow.Target.Kind)) {
				return null;//it becomes lines, not a note
			}
			long userNum=_userNum;
			DictationTarget dictationTarget=dictationJobFlow.Target;
			return new DictationDrafts(dictationJobFlow,new DictationDraftOptions(_speechClient!) {
				Choice=_dictationDraftChoice,HasTemplateAnswers=_speechSetup.HasTemplateAnswers,HasPlaceholderKinds=_speechSetup.HasPlaceholderKinds,
				FuncToothNumbering=_parts.FuncToothNumbering,
				FuncReadAutoNote=_parts.FuncReadAutoNote,
				FuncReadProcedures=() => _parts.FuncReadProcedures(dictationTarget),
				FuncTakeKept=() => TakeDraftsKept(dictationJobFlow.Job!.JobNum),
				ActionTemplateChosen=(autoNoteNum,autoNoteName) => {
					_dictationDraftChoice=new DictationDraftChoice(_dictationDraftChoice.View,autoNoteNum,autoNoteName);
					InBackground(() => {
						_parts.ActionSaveTemplate(userNum,autoNoteNum);
						return _parts;
					},x => { });
				},
				ActionBackground=_parts.ActionBackground,ActionInvoke=_parts.ActionInvoke,ActionLog=_parts.ActionLog,
			});
		}

		///<summary>Opens the Dictation window. When that fails for whatever reason (its note's window went meanwhile), no dictation is under way after it:
		///the next one starts.</summary>
		private Current OpenWindow(DictationTarget dictationTarget,IDictationNotePlace? dictationNotePlace,bool canAddToNote) {
			SpeechSetup speechSetup=_speechSetup!;
			DictationJobFlow? dictationJobFlow=null;
			dictationJobFlow=new DictationJobFlow(new DictationFlowOptions(dictationTarget,speechSetup,_speechClient!,_outbox!,_parts.FuncRecorder,_userNum) {
				FuncPrompt=() => GetPrompt(dictationJobFlow!.ProvNum),
				Events=_parts.Events,TimeProvider=_parts.TimeProvider,ActionBackground=_parts.ActionBackground,ActionInvoke=_parts.ActionInvoke,
				ActionLog=_parts.ActionLog,ActionActivity=NoteActivity,
			});
			Current current=new Current(dictationJobFlow,dictationNotePlace,MakeDrafts(dictationJobFlow),MakeListDraft(dictationJobFlow));
			if(current.ListDraft!=null) {
				current.ListDraft.Changed+=() => HearListDraft(current);
			}
			_current=current;
			try {
				ShowWindow(current,speechSetup,canAddToNote);
			}
			catch(Exception ex) {
				_parts.ActionLog("Dictation: its window could not be opened: "+ex.GetType().Name);
				if(ReferenceEquals(_current,current)) {
					_current=null;
				}
				dictationJobFlow.Dispose();
				Changed?.Invoke();
				throw;
			}
			return current;
		}

		private void ShowWindow(Current current,SpeechSetup speechSetup,bool canAddToNote) {
			DictationJobFlow dictationJobFlow=current.Flow;
			DictationTarget dictationTarget=dictationJobFlow.Target;
			IDictationNotePlace? dictationNotePlace=current.Place;
			dictationJobFlow.Changed+=() => HearState(current);
			dictationJobFlow.FailedAfterClose+=x => ReadJobs();//it is a row of My dictations now, "Not sent yet"
			string where=_parts.Records.GetWhere(dictationTarget,isShort:false);
			if(current.ListDraft!=null && !speechSetup.AreDraftsOn) {
				where+=(where=="" ? "" : ": ")+DictationListKinds.OnlyText;//said before anything is spoken
			}
			DictationWindowOptions dictationWindowOptions=new DictationWindowOptions(dictationJobFlow) {
				PatientName=_parts.Records.GetPatientName(dictationTarget.PatNum),
				Where=where=="" ? DictationTexts.GetWhere(DictationPlaceKind.Unknown,"","",DateTime.MinValue,CultureInfo.CurrentCulture) : where,
				ListSpeakers=speechSetup.HasSpeakingProvider ? _parts.Records.GetSpeakers() : new List<KeyValuePair<long,string>>(),
				CanAddToNote=canAddToNote,
				IsForExam=dictationTarget.Kind==DictationPlaceKind.Exam,
				FuncAddToNote=x => dictationTarget.Kind==DictationPlaceKind.Exam ? AddToList(current,x) : current.ListDraft!=null ? AddTextOfList(current,x) : AddToNote(current,x),
				ListDraft=current.ListDraft,
				FuncAddLines=() => AddLines(current),
				ActionDictateAgain=() => DictateAgain(current),
				Drafts=current.Drafts,
				FuncPickTemplate=_desk.PickTemplate,
				FuncTakeCorrection=() => dictationJobFlow.Job==null ? "" : TakeCorrection(dictationJobFlow.Job.JobNum),
				SoundOutput=_parts.FuncSoundOutput(),
				KeyDictate=KeyDictate,
				FormOwner=dictationNotePlace?.Window,
				RectangleNote=dictationNotePlace==null ? Rectangle.Empty : dictationNotePlace.GetNoteBounds(),
			};
			current.Window=_desk.OpenWindow(dictationWindowOptions);
			current.Window.Ended+=() => WindowEnded(current);
			ShowCount();
		}

		private void WindowEnded(Current current) {
			if(!ReferenceEquals(_current,current)) {
				return;//the host closed it itself
			}
			KeepCorrection(current);//its owner was closed by force; else the window asked its user
			_current=null;
			current.Flow.Dispose();
			Changed?.Invoke();
			ReadJobs();
			OfferNext();
		}

		///<summary>The prompt, made once for each provider who speaks in this sign-in. In the background.</summary>
		private string GetPrompt(long provNum) {
			lock(_dictPrompts) {
				if(_dictPrompts.TryGetValue(provNum,out string? prompt)) {
					return prompt;
				}
			}
			Func<ApiSession>? funcSession=_funcSession;
			bool hasPracticeTerms=_speechSetup?.HasPracticeTerms??false;
			if(funcSession==null) {//signed out meanwhile
				return "";
			}
			lock(_lockTerms) {//two dictations that begin together ask once
				List<string>? listTerms;
				lock(_dictPrompts) {
					listTerms=_listTerms;
				}
				listTerms??=_parts.FuncReadTerms(funcSession,hasPracticeTerms);
				string promptNew=_parts.FuncReadPrompt(provNum,listTerms);
				lock(_dictPrompts) {
					if(ReferenceEquals(funcSession,_funcSession)) {//else the next sign-in asks for its own
						_listTerms=listTerms;
						_dictPrompts[provNum]=promptNew;
					}
				}
				return promptNew;
			}
		}

		///<summary>Starts a dictation into a note box. provNumPressed: the provider whose worn button was pressed, 0 for Dictate on the screen.</summary>
		private void StartInto(IDictationNotePlace dictationNotePlace,DictationTarget dictationTarget,long provNumPressed) {
			Current current=OpenWindow(dictationTarget,dictationNotePlace,canAddToNote:true);
			current.IsFromButton=provNumPressed>0;
			Record(current,provNumPressed,x => current.Flow.Start(x));
			Changed?.Invoke();
		}

		///<summary>Dictate in a window whose own note takes no text (Edit Procedure): the group note of the procedure's visit opens over it, and the
		///dictation starts there. The window stays as it is, with its unsaved changes; the user comes back to it. "" when the note was opened, else why
		///nothing started.</summary>
		private string StartIntoVisitNote(IDictationNotePlace dictationNotePlace,DictationProcedure dictationProcedure,long provNumPressed) {
			DictationNoteChoice dictationNoteChoice=GetVisitNote(dictationProcedure);
			if(dictationNoteChoice.Problem!="") {
				return dictationNoteChoice.Problem;
			}
			DictationTarget dictationTarget=dictationNoteChoice.Target??new DictationTarget(DictationPlaceKind.GroupNote,dictationProcedure.PatNum,0);
			string problem=_desk.PrepareNote(dictationTarget);
			if(problem!="") {
				return problem;
			}
			Action<IDictationNotePlace> actionShown=x => StartInto(x,x.GetTarget()??dictationTarget,provNumPressed);
			bool isOpened=dictationNoteChoice.IsToMake ? _desk.OpenNewNote(dictationProcedure,actionShown,dictationNotePlace.Window)
				: _desk.OpenNote(dictationTarget,_parts.Records.GetOpenAs(dictationTarget),actionShown,dictationNotePlace.Window);
			return isOpened ? "" : DictationVisitNote.TextNotOpened;
		}

		private DictationNoteChoice GetVisitNote(DictationProcedure dictationProcedure) {
			return dictationProcedure.IsNew ? DictationNoteChoice.Refused(DictationVisitNote.TextSaveFirst)
				: _parts.Records.GetNoteOfProcedure(dictationProcedure.PatNum,dictationProcedure.ProcNum);
		}

		private void DictateAgain(Current current) {
			if(GetVisitInTheWay()!="") {
				_desk.ShowMessage(GetVisitInTheWay());
				return;
			}
			long provNum=current.Flow.ProvNum;
			Record(current,0,deviceId => {
				if(provNum>0) {
					current.Flow.ProvNum=provNum;//who spoke before, or was chosen in the window
				}
				current.Flow.DictateAgain(deviceId);
			});
		}

		///<summary>Finds the microphone and who speaks, off the UI thread (Windows can take a moment), then starts.</summary>
		private void Record(Current current,long provNumPressed,Action<string> actionStart) {
			TellVisitOfOthers();//SCRIBE-8b: a visit's recording is paused before this one's microphone opens
			List<SpeechDevice> listDevices=_listDevices;
			DictationComputerSettings dictationComputerSettings=_dictationComputerSettings;
			long provNumUser=_provNumUser;
			DictationTarget dictationTarget=current.Flow.Target;
			InBackground(() => {
				List<DictationMicrophone> listMicrophones=_parts.Microphones.GetMicrophones();
				DictationMicrophoneChoice dictationMicrophoneChoice=DictationDevices.ChooseMicrophone(listDevices,listMicrophones,provNumPressed,
					dictationComputerSettings.GetDeviceId(listMicrophones),provNumUser);
				long provNum=dictationMicrophoneChoice.ProvNum>0 ? dictationMicrophoneChoice.ProvNum : _parts.Records.GetProvNum(dictationTarget);
				return Tuple.Create(dictationMicrophoneChoice.DeviceId,provNum);
			},tuple => {
				if(!ReferenceEquals(_current,current)) {
					return;//closed meanwhile
				}
				current.Flow.ProvNum=tuple?.Item2??provNumPressed;
				actionStart(tuple?.Item1??"");
				current.Window?.RefreshSpeaker();
			});
		}

		///<summary>The state of the dictation changed: the tones of one started with a button, and the places' Dictate.</summary>
		private void HearState(Current current) {
			DictationFlowState stateBefore=current.StateHeard;
			DictationFlowState state=current.Flow.State;
			if(state==stateBefore) {
				return;
			}
			current.StateHeard=state;
			if(current.IsFromButton) {
				if(state==DictationFlowState.Recording) {
					PlayTone(DictationTone.Started);
				}
				else if(state==DictationFlowState.Interrupted) {
					PlayTone(DictationTone.Ended);
				}
				else if(state==DictationFlowState.Failed && stateBefore==DictationFlowState.Opening) {
					PlayTone(DictationTone.NotStarted);
				}
			}
			ShowCount();
			Changed?.Invoke();
		}

		private void PlayTone(DictationTone dictationTone) {
			if(_dictationComputerSettings.AreTonesOn && dictationTone!=DictationTone.None) {
				_parts.ActionTone(dictationTone);
			}
		}

		///<summary>dictationTargetOther: another note than the one it was dictated for (SCRIBE-4b: the visit's). Add to Note: "" when the text is in the note, or the note opens for it; else why not, and the dictation stays in the window.</summary>
		private string AddToNote(Current current,string text,DictationTarget? dictationTargetOther=null) {
			IDictationNotePlace? dictationNotePlace=current.Place;
			string draftKind=current.Drafts?.DraftKind??"";//asked before the flow closes
			if(dictationNotePlace!=null && dictationNotePlace.TryOpen(current.Flow.Target)) {
				long jobNum=current.Flow.AddToNote(text);
				if(jobNum!=0) {
					_dictDraftKinds[jobNum]=draftKind;
					dictationNotePlace.Insert(jobNum,text);
				}
				return "";
			}
			DictationTarget dictationTarget=dictationTargetOther??current.Flow.Target;
			DictationOpenAs dictationOpenAs=_parts.Records.GetOpenAs(dictationTarget);
			if(dictationOpenAs==DictationOpenAs.ChartAndCopyText) {
				return DictationTexts.NoRecord;
			}
			_desk.GetBlockingWindow(out string title);
			if(title!="") {
				return "Finish "+title+" first.";
			}
			string problem=_desk.PrepareNote(dictationTarget);//before the dictation leaves its window: when it cannot, nothing has changed
			if(problem!="") {
				return problem;
			}
			long jobNumOpened=current.Flow.AddToNote(text);
			if(jobNumOpened==0) {
				return "";
			}
			int generation=_generation;
			long userNum=_userNum;
			KeepCorrection(current,userNum,jobNumOpened,text);//its window is gone; until the note has the text, nothing else holds the corrections
			_dictDraftKinds[jobNumOpened]=draftKind;
			_parts.ActionInvoke(() => {//after the Dictation window is gone
				if(generation!=_generation) {
					return;//logged off meanwhile: it waits in My dictations
				}
				_desk.OpenPatientChart(dictationTarget.PatNum);
				string problemNow=_desk.PrepareNote(dictationTarget);//the Chart of another patient can have opened a draft in its row
				if(problemNow!="") {
					_desk.ShowMessage(problemNow+" "+DictationTexts.StillWaits);
					return;
				}
				bool isOpened=_desk.OpenNote(dictationTarget,dictationOpenAs,x => {
					x.Insert(jobNumOpened,text);
					ForgetCorrections(userNum,jobNumOpened);
				});
				if(!isOpened) {
					_desk.ShowMessage(DictationTexts.NoteNotOpened);
				}
			});
			return "";
		}
		#endregion The Dictation window

		#region Recordings never sent
		///<summary>Offers the next recording the last run of the program did not send, one window after another; nothing while a dictation is open.</summary>
		private void OfferNext() {
			if(_current!=null || _queueOffered.Count==0 || UnavailableText!="") {
				return;
			}
			OpenUnsent(_queueOffered.Dequeue());
		}

		private void OpenUnsent(DictationUnsent dictationUnsent) {
			DictationTarget dictationTarget=dictationUnsent.GetTarget();
			OpenWindow(dictationTarget,null,_parts.Records.GetOpenAs(dictationTarget)!=DictationOpenAs.ChartAndCopyText).Flow.OpenUnsent(dictationUnsent.Id);
		}
		#endregion Recordings never sent

		#region My dictations
		///<summary>The toolbar's Dictations.</summary>
		public void ShowMyDictations() {
			if(!_isShown) {
				return;
			}
			_dictNames.Clear();
			_dictWheres.Clear();
			_desk.ShowMyDictations(new MyDictationsUi {
				FuncShowList=() => MyDictationsLogic.GetShowList(_listAssistants,_userNum,_provNumUser,_parts.Records.GetProviderName),
				FuncRows=GetRows,
				FuncMessage=() => UnavailableText!="" ? UnavailableText : _isJobsReadFailing ? "The list could not be read again, so it may be out of date." : "",
				ActionOpen=OpenRow,
				ActionReadText=ReadText,
				ActionRetry=RetryRow,
				ActionThrowAway=ThrowAwayRow,
			});
			ReadJobs();
		}

		private List<MyDictationRow> GetRows(long provNumShow) {
			DateTimeOffset dateTimeNow=_parts.TimeProvider.GetUtcNow();
			CultureInfo culture=CultureInfo.CurrentCulture;
			Func<long,string> funcName=x => {
				if(!_dictNames.TryGetValue(x,out string? name)) {
					name=_parts.Records.GetPatientName(x);
					_dictNames[x]=name;
				}
				return name;
			};
			Func<DictationTarget,string> funcWhere=x => {
				if(!_dictWheres.TryGetValue((x.Kind,x.ProcNum),out string? where)) {
					where=_parts.Records.GetWhere(x,isShort:true);
					_dictWheres[(x.Kind,x.ProcNum)]=where;
				}
				return where;
			};
			List<MyDictationRow> listRows=new List<MyDictationRow>();
			if(provNumShow==0) {
				listRows.AddRange(MyDictationsLogic.GetUnsentRows(_listUnsent,_speechSetup?.RetentionDays??SpeechSetup.DefaultRetentionDays,
					funcName,funcWhere,dateTimeNow,TimeZoneInfo.Local,culture));
			}
			listRows.AddRange(MyDictationsLogic.GetRows(_listJobs,provNumShow,_userNum,_provNumUser,_hashSetAccepted,funcName,funcWhere,
				dateTimeNow,TimeZoneInfo.Local,culture));
			return listRows;
		}

		///<summary>Open: the patient's Chart, the note's window and the Dictation window on it; without a note that opens, the Chart and the Dictation
		///window with Copy Text.</summary>
		private void OpenRow(MyDictationRow myDictationRow) {
			if(UnavailableText!="") {
				_desk.ShowMessage(UnavailableText);
				return;
			}
			if(myDictationRow.UnsentId=="" && VisitNoteReview.IsVisit(myDictationRow.Job)) {
				SpeechJob speechJob=myDictationRow.Job;
				OpenVisitReview(speechJob.JobNum,speechJob.PatNum,speechJob.AptNum??0,VisitRecorded.Get(speechJob,_parts.TimeProvider.LocalTimeZone));
				return;
			}
			if(!TryFree()) {
				return;
			}
			DictationUnsent? dictationUnsent=_listUnsent.FirstOrDefault(x => x.Id==myDictationRow.UnsentId);
			if(dictationUnsent!=null) {
				OpenUnsent(dictationUnsent);
				return;
			}
			DictationTarget dictationTarget=myDictationRow.Target;
			DictationOpenAs dictationOpenAs=_parts.Records.GetOpenAs(dictationTarget);
			if(dictationOpenAs==DictationOpenAs.ExamList) {
				IObservationPlace? observationPlace=_desk.OpenObservations(dictationTarget.PatNum);
				if(WaitForChart(dictationTarget.PatNum,() => OpenRow(myDictationRow),_desk.ShowMessage)) {
					return;
				}
				if(observationPlace?.PatNum!=dictationTarget.PatNum) {
					_desk.ShowMessage(TextObservationsNotOpened);
					return;
				}
				OpenWindow(dictationTarget,null,canAddToNote:true).Flow.OpenJob(myDictationRow.JobNum);
				return;
			}
			_desk.OpenPatientChart(dictationTarget.PatNum);
			//A dictation still waiting, or failed, needs no note yet; its text does.
			if(dictationOpenAs==DictationOpenAs.ChartAndCopyText || myDictationRow.Job.State!=SpeechJobStates.Ready) {
				OpenWindow(dictationTarget,null,dictationOpenAs!=DictationOpenAs.ChartAndCopyText).Flow.OpenJob(myDictationRow.JobNum);
				return;
			}
			string problem=_desk.PrepareNote(dictationTarget);
			if(problem!="") {
				_desk.ShowMessage(problem);
				return;
			}
			bool isOpened=_desk.OpenNote(dictationTarget,dictationOpenAs,x => OpenWindow(x.GetTarget()??dictationTarget,x,canAddToNote:true)
				.Flow.OpenJob(myDictationRow.JobNum));
			if(!isOpened) {
				OpenWindow(dictationTarget,null,canAddToNote:false).Flow.OpenJob(myDictationRow.JobNum);
			}
		}

		private void ReadText(MyDictationRow myDictationRow,Action<string,string> actionDone) {
			string text="";
			SpeechClient speechClient=_speechClient!;
			Ask(() => text=DictationInsertion.Clean(speechClient.GetJob(myDictationRow.JobNum).Transcript).Trim(),"The text could not be read",
				x => actionDone(text,x));
		}

		private void RetryRow(MyDictationRow myDictationRow,Action<string> actionDone) {
			if(myDictationRow.UnsentId!="") {
				OpenRow(myDictationRow);
				actionDone("");
				return;
			}
			SpeechClient speechClient=_speechClient!;
			Ask(() => {
				try {
					speechClient.RetryJob(myDictationRow.JobNum);
				}
				catch(ApiException ex) when(ex.Status==409 && !ex.IsRecordBusy) {
					_parts.ActionLog("Speech job "+myDictationRow.JobNum.ToString(CultureInfo.InvariantCulture)+" was already retried: "+ex.ToLogLine());
				}
			},"The dictation could not be sent again",x => {
				actionDone(x);
				ReadJobs();
			});
		}

		private void ThrowAwayRow(MyDictationRow myDictationRow,Action<string> actionDone) {
			DictationOutbox? dictationOutbox=_outbox;
			DictationFolder? dictationFolder=_speechSetup?.Folder;
			string problemUnsent="";
			SpeechClient speechClient=_speechClient!;
			Ask(() => {
				if(myDictationRow.UnsentId=="") {
					speechClient.DiscardJob(myDictationRow.JobNum);
					return;
				}
				using DictationClaim? dictationClaim=dictationOutbox?.TryClaim(myDictationRow.UnsentId);
				if(dictationClaim==null) {
					problemUnsent=DictationTexts.InUse;
				}
				else if(dictationFolder==null) {
					dictationOutbox!.Delete(dictationClaim);
				}
				else {
					new DictationSender(dictationOutbox!,dictationFolder,speechClient,false,_parts.ActionLog).ThrowAway(dictationClaim);
				}
			},"The dictation could not be thrown away",x => {
				string problem=x!="" ? x : problemUnsent;
				if(problem=="") {
					ForgetCorrections(_userNum,myDictationRow.JobNum);
					_listJobs.RemoveAll(y => myDictationRow.UnsentId=="" && y.JobNum==myDictationRow.JobNum);
					_listUnsent.RemoveAll(y => y.Id==myDictationRow.UnsentId);
					ShowCount();
				}
				actionDone(problem);
				ReadJobs();
			});
		}

		///<summary>A button of My dictations: its work off the UI thread, then "" or why it failed in staff words.</summary>
		private void Ask(Action actionWork,string failed,Action<string> actionDone) {
			InBackground(() => {
				try {
					actionWork();
					return "";
				}
				catch(ApiException ex) {
					return failed+": "+ex.Message;
				}
			},x => actionDone(x??failed+"."));
		}
		#endregion My dictations
	}
}
