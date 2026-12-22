// SCRIBE-8b (docs/specs/scribe-orders-documents-visits.md, section 3; docs/port-notes/SCRIBE-8.md): what the host does once a visit was recorded: the review of
// its note, the reviewed text into the visit's group note (the note's own window, an open row's draft first, as a dictation's), and the answer on
// recording visits that Medical shows and asks anew. The job is accepted by the note as it is saved (NoteSaved), never here.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsDental {
	public sealed partial class DictationHost {
		///<summary>The corrections of a review that was closed, or whose note is not saved yet; in memory alone.</summary>
		private readonly Dictionary<(long userNum,long jobNum),VisitNoteKept> _dictVisitNotesKept=new Dictionary<(long,long),VisitNoteKept>();
		private IVisitReviewWindow? _visitReview;
		private long _jobNumReview;

		#region The review
		///<summary>What is to be finished before the program shows another patient or opens a note: a blocking window is in front, whose patient would change under
		///it. "" for nothing. The Record Visit window and the red bars answer behind one too.</summary>
		private string GetBlockingText() {
			_desk.GetBlockingWindow(out string title);
			return title=="" ? "" : "Finish "+title+" first.";
		}

		///<summary>The review of a visit's note: from Dictations, or right after it was sent. One at a time; another one's corrections are kept.
		///dateTimeRecorded: in the practice's time; the note is of that day.</summary>
		private void OpenVisitReview(long jobNum,long patNum,long aptNum,DateTime dateTimeRecorded) {
			if(_visitDesk==null || _speechSetup==null || _outbox==null) {
				return;
			}
			if(GetBlockingText()!="") {
				_desk.ShowMessage(GetBlockingText());
				return;
			}
			if(_visitReview!=null && _jobNumReview==jobNum) {
				_visitReview.BringForward();
				return;
			}
			_visitReview?.CloseNow();
			long userNum=_userNum;
			SpeechClient speechClient=_speechClient!;
			DictationJobFlow dictationJobFlow=new DictationJobFlow(new DictationFlowOptions(new DictationTarget(DictationPlaceKind.Unknown,patNum,0,aptNum),_speechSetup,
				speechClient,_outbox,_parts.FuncRecorder,userNum)
			{
				Events=_parts.Events,TimeProvider=_parts.TimeProvider,ActionBackground=_parts.ActionBackground,ActionInvoke=_parts.ActionInvoke,ActionLog=_parts.ActionLog,
			});
			_desk.OpenPatientChart(patNum);
			IVisitReviewWindow visitReviewWindow=_visitDesk.OpenReview(new VisitReviewWindowOptions(dictationJobFlow,speechJob => new VisitNoteReview(speechJob,
				new VisitNoteOptions(speechClient) { FuncToothNumbering=_parts.FuncToothNumbering,ActionBackground=_parts.ActionBackground,ActionInvoke=_parts.ActionInvoke,
					ActionLog=_parts.ActionLog },_dictVisitNotesKept.GetValueOrDefault((userNum,jobNum))))
			{
				PatientName=_parts.Records.GetPatientName(patNum),
				Where=VisitTexts.GetWhere(dateTimeRecorded,CultureInfo.CurrentCulture,isShort:false),
				FuncAddToNote=x => AddVisitToNote(x,dictationJobFlow,patNum,aptNum,dateTimeRecorded),
				FuncGetText=x => x.GetText(_visitParts!.FuncUserName(userNum)),
			});
			_visitReview=visitReviewWindow;
			_jobNumReview=jobNum;
			visitReviewWindow.Ended+=() => VisitReviewEnded(visitReviewWindow,dictationJobFlow,userNum,jobNum);
			dictationJobFlow.OpenJob(jobNum);
		}

		private void VisitReviewEnded(IVisitReviewWindow visitReviewWindow,DictationJobFlow dictationJobFlow,long userNum,long jobNum) {
			if(ReferenceEquals(_visitReview,visitReviewWindow)) {
				_visitReview=null;
				_jobNumReview=0;
			}
			VisitNoteReview? visitNoteReview=visitReviewWindow.Review;
			if(visitNoteReview!=null) {
				if(visitNoteReview.HasCorrections && dictationJobFlow.State==DictationFlowState.Ready) {
					_dictVisitNotesKept[(userNum,jobNum)]=visitNoteReview.GetKept();
				}
				visitNoteReview.Dispose();
			}
			dictationJobFlow.Dispose();
			if(_userNum!=0) {
				ReadJobs();
			}
		}

		///<summary>Add to Note: "" when the visit's group note opens with the text; else why not, and the review stays as it is.</summary>
		private string AddVisitToNote(VisitNoteReview visitNoteReview,DictationJobFlow dictationJobFlow,long patNum,long aptNum,DateTime dateTimeRecorded) {
			if(!visitNoteReview.CanAdd) {
				return visitNoteReview.AddRefusal;
			}
			if(GetBlockingText()!="") {
				return GetBlockingText();
			}
			VisitNotePlace visitNotePlace=_visitParts!.FuncGetNote(patNum,aptNum,dateTimeRecorded.Date);
			if(visitNotePlace.Choice.Problem!="") {
				return visitNotePlace.Choice.Problem;
			}
			DictationTarget dictationTarget=visitNotePlace.Choice.Target??new DictationTarget(DictationPlaceKind.GroupNote,patNum,0);
			string problem=_desk.PrepareNote(dictationTarget);//before the review ends: when it cannot, nothing has changed
			if(problem!="") {
				return problem;
			}
			long userNum=_userNum;
			int generation=_generation;
			long jobNum=dictationJobFlow.Job!.JobNum;
			_dictVisitNotesKept[(userNum,jobNum)]=visitNoteReview.GetKept();//its window goes; until the note is saved nothing else holds the corrections
			VisitNoteText visitNoteText=visitNoteReview.Add(_visitParts.FuncUserName(userNum))!;
			_dictDraftKinds[jobNum]=visitNoteText.DraftKind;
			dictationJobFlow.AddToNote(visitNoteText.Text);
			_parts.ActionInvoke(() => {//after the review's window is gone
				if(generation!=_generation) {
					return;//logged off meanwhile: it waits in Dictations
				}
				if(GetBlockingText()!="") {//opened in the moment the review took to close
					_desk.ShowMessage(GetBlockingText()+" "+DictationTexts.StillWaits);
					return;
				}
				_desk.OpenPatientChart(patNum);
				string problemNow=_desk.PrepareNote(dictationTarget);//the Chart of another patient can have opened a draft in its row
				if(problemNow!="") {
					_desk.ShowMessage(problemNow+" "+DictationTexts.StillWaits);
					return;
				}
				Action<IDictationNotePlace> actionShown=x => x.Insert(jobNum,visitNoteText.Text);
				bool isOpened=visitNotePlace.Choice.IsToMake ? _desk.OpenNewNote(visitNotePlace.Procedure!,actionShown,null)
					: _desk.OpenNote(dictationTarget,_parts.Records.GetOpenAs(dictationTarget),actionShown);
				if(!isOpened) {
					_desk.ShowMessage(DictationTexts.NoteNotOpened);
				}
			});
			return "";
		}
		#endregion The review

		#region The patient's answer
		private string GetConsentLine(VisitConsent visitConsent) {
			return visitConsent.GetLine(visitConsent.Answer==null ? "" : _visitParts!.FuncUserName(visitConsent.Answer.UserNum),CultureInfo.CurrentCulture,
				_parts.TimeProvider.LocalTimeZone);
		}

		///<summary>For Medical: the patient's answer in force, read off the UI thread. actionDone gets the line, and what Record a New Answer opens with, null
		///when the answer or the practice's text could not be read or was never written (the line says so).</summary>
		public void ReadVisitConsent(long patNum,Action<string,VisitConsentWindowOptions?> actionDone) {
			if(!AreVisitsOn) {
				return;
			}
			VisitParts visitParts=_visitParts!;
			Func<ApiSession> funcSession=_funcSession!;
			VisitConsents visitConsents=new VisitConsents(_speechClient!,_parts.ActionLog);
			InBackground(() => {
				VisitSettings visitSettings=visitParts.FuncReadSettings(funcSession);
				return Tuple.Create(visitSettings,visitConsents.Read(patNum,visitSettings.ConsentVersion));
			},tuple => {
				if(tuple==null) {
					actionDone(VisitTexts.ConsentLine+VisitTexts.ConsentNotRead,null);
					return;
				}
				VisitSettings visitSettings=tuple.Item1;
				string line=GetConsentLine(tuple.Item2);
				if(tuple.Item2.State==VisitConsentState.Unreachable || visitSettings.ConsentText=="" || visitSettings.ConsentVersion<=0) {
					actionDone(line,null);
					return;
				}
				actionDone(line,new VisitConsentWindowOptions { PatientName=_parts.Records.GetPatientName(patNum),LastAnswer=line,ConsentText=visitSettings.ConsentText,
					ConsentVersion=visitSettings.ConsentVersion,ActionRecord=(isAgreed,version,actionRecorded) => RecordVisitConsent(patNum,isAgreed,version,actionRecorded) });
			});
		}

		private void RecordVisitConsent(long patNum,bool isAgreed,int consentVersion,Action<string,string,int> actionDone) {
			VisitParts visitParts=_visitParts!;
			Func<ApiSession> funcSession=_funcSession!;
			VisitConsents visitConsents=new VisitConsents(_speechClient!,_parts.ActionLog);
			InBackground(() => {
				VisitConsent visitConsent=visitConsents.Record(patNum,isAgreed,consentVersion,out bool isTextChanged);
				return Tuple.Create(visitConsent,isTextChanged ? visitParts.FuncReadSettings(funcSession) : VisitSettings.Off);
			},tuple => {
				bool isSaved=tuple!=null && tuple.Item1.State!=VisitConsentState.Unreachable;
				if(isSaved) {
					_visitFlow?.ReadConsent();//a decline ends this patient's recording at once
				}
				actionDone(isSaved ? "" : tuple==null ? VisitTexts.ConsentUnusable : tuple.Item1.Problem,tuple?.Item2.ConsentText??"",tuple?.Item2.ConsentVersion??0);
			});
		}
		#endregion The patient's answer
	}
}
