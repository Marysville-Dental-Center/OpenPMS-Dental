// SCRIBE-4b and SCRIBE-6 (docs/port-notes/SCRIBE-4b.md and SCRIBE-6.md): the draft of a dictation whose result is lines: a treatment, next steps, a lab case, medical history.
// It is asked for by itself once the text is there (nothing else can be done with such a dictation), only while the practice has drafts on; a draft the job already has is
// used again. While it is made, and when it fails, the text as dictated is there to be used. An answer that comes after the dictation was closed, or after Dictate Again, is
// dropped. The program never calls the language model's provider: the practice's API does (createSpeechDraft). Every public member is called on the UI thread, and Changed
// comes on it. Nothing here logs a transcript or a draft.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;

namespace OpenPmsDentalBusiness.Api.Speech {
	///<summary>What a draft came to: a treatment or orders. Immutable.</summary>
	public sealed class DictationListResult {
		public DictationTarget Target { get; }
		public long JobNum { get; }
		///<summary>SpeechDraft.Kind, for the job's accept.</summary>
		public string DraftKind { get; }
		public TreatmentDraft? Treatment { get; }
		public OrderDraft? Orders { get; }
		///<summary>The dictation as it was transcribed, cleaned as the text the quotes' places are in.</summary>
		public string TextTranscribed { get; }
		///<summary>To be said with it, "" for nothing: codes of the practice that could not be sent.</summary>
		public string Notice { get; }
		///<summary>The day it was said: "in ten days" counts from it, whenever the dictation is opened.</summary>
		public DateTime DateDictated { get; }

		public DictationListResult(DictationTarget dictationTarget,long jobNum,string draftKind,TreatmentDraft? treatmentDraft,OrderDraft? orderDraft,string textTranscribed,
			string notice="",DateTime? dateDictated=null)
		{
			Target=dictationTarget;
			JobNum=jobNum;
			DraftKind=draftKind;
			Treatment=treatmentDraft;
			Orders=orderDraft;
			TextTranscribed=textTranscribed;
			Notice=notice;
			DateDictated=dateDictated??DateTime.Today;
		}

		public bool IsEmpty {
			get {
				return Treatment!=null ? Treatment.Items.Count==0 : Orders==null || Orders.Items.Count==0;
			}
		}

		///<summary>What was said is never written out by accident.</summary>
		public override string ToString() {
			return nameof(DictationListResult);
		}
	}

	public sealed class DictationListDraftOptions {
		public SpeechClient Client { get; }
		public bool AreDraftsOn { get; }
		///<summary>The practice's lists for the place, from the program's caches; in the background.</summary>
		public Func<DictationTarget,DictationDraftRequest> FuncRequest { get; set; }=DictationDraftRequest.ForList;
		public Action<Action> ActionBackground { get; set; }=x => System.Threading.Tasks.Task.Run(x);
		public Action<Action> ActionInvoke { get; set; }=x => x();
		public Action<string> ActionLog { get; set; }=ApiLog.Write;

		public DictationListDraftOptions(SpeechClient speechClient,bool areDraftsOn) {
			Client=speechClient;
			AreDraftsOn=areDraftsOn;
		}
	}

	///<summary>See the head of this file.</summary>
	public sealed class DictationListDraft {
		private readonly DictationJobFlow _dictationJobFlow;
		private readonly DictationListDraftOptions _options;
		private DictationDraftProblem? _dictationDraftProblem;
		private long _jobNum;
		///<summary>The request under way; an answer to another is dropped.</summary>
		private CancellationTokenSource? _cancellationTokenSource;

		///<summary>Make it before the window: it hears of the flow's changes first.</summary>
		public DictationListDraft(DictationJobFlow dictationJobFlow,DictationListDraftOptions dictationListDraftOptions) {
			_dictationJobFlow=dictationJobFlow;
			_options=dictationListDraftOptions;
			dictationJobFlow.Changed+=FollowFlow;
		}

		public event Action? Changed;

		///<summary>None until the text is there; never ChooseTemplate.</summary>
		public DictationDraftState State { get; private set; }

		///<summary>While Made.</summary>
		public DictationListResult? Result { get; private set; }

		public bool CanTryAgain {
			get {
				return State==DictationDraftState.Failed && _dictationDraftProblem!.CanTryAgain;
			}
		}

		///<summary>The line over the text.</summary>
		public string StatusText {
			get {
				switch(State) {
					case DictationDraftState.Making:
						return DictationListKinds.Making;
					case DictationDraftState.Made:
						return DictationListKinds.MadeForList;
					case DictationDraftState.Failed:
						return _dictationDraftProblem!.Text;
					default:
						return "";
				}
			}
		}

		public void TryAgain() {
			if(!CanTryAgain || _dictationJobFlow.State!=DictationFlowState.Ready) {
				return;
			}
			Ask();
			Changed?.Invoke();
		}

		private void FollowFlow() {
			if(_dictationJobFlow.State!=DictationFlowState.Ready) {
				if(State!=DictationDraftState.None || _jobNum!=0) {
					_jobNum=0;//closed, or Dictate Again; one that does not start gives the text back, and its lines are wanted after all
					Clear();
				}
				return;
			}
			if(_dictationJobFlow.Job!.JobNum==_jobNum) {
				return;
			}
			_jobNum=_dictationJobFlow.Job.JobNum;
			if(_options.AreDraftsOn) {
				Ask();
			}
			else {
				Clear();
				Fail(new DictationDraftProblem(DictationListKinds.DraftsOff,false));
			}
			Changed?.Invoke();
		}

		private void Clear() {
			_cancellationTokenSource?.Cancel();//not disposed: the request may still look at it, and it holds nothing
			_cancellationTokenSource=null;
			State=DictationDraftState.None;
			Result=null;
			_dictationDraftProblem=null;
		}

		private void Fail(DictationDraftProblem dictationDraftProblem) {
			State=DictationDraftState.Failed;
			Result=null;
			_dictationDraftProblem=dictationDraftProblem;
		}

		private void Ask() {
			Clear();
			State=DictationDraftState.Making;
			SpeechJob speechJob=_dictationJobFlow.Job!;
			DictationTarget dictationTarget=_dictationJobFlow.Target;
			DateTime dateDictated=_dictationJobFlow.DateDictated;
			CancellationTokenSource cancellationTokenSource=new CancellationTokenSource();
			_cancellationTokenSource=cancellationTokenSource;
			_options.ActionBackground(() => {
				DictationListResult? result=Make(speechJob,dictationTarget,dateDictated,cancellationTokenSource.Token,out DictationDraftProblem? dictationDraftProblem);
				_options.ActionInvoke(() => {
					if(!ReferenceEquals(_cancellationTokenSource,cancellationTokenSource)) {
						return;//nobody waits for it any more
					}
					_cancellationTokenSource=null;
					if(result==null) {
						Fail(dictationDraftProblem!);
					}
					else {
						State=DictationDraftState.Made;
						Result=result;
					}
					Changed?.Invoke();
				});
			});
		}

		///<summary>In the background: the request from the practice's lists, the draft the job already has or a new one, and what it says.</summary>
		private DictationListResult? Make(SpeechJob speechJob,DictationTarget dictationTarget,DateTime dateDictated,CancellationToken cancellationToken,out DictationDraftProblem? dictationDraftProblem) {
			dictationDraftProblem=null;
			try {
				DictationDraftRequest dictationDraftRequest=_options.FuncRequest(dictationTarget);
				DictationListResult? result=null;
				SpeechDraft? speechDraftBefore=speechJob.Drafts?.FirstOrDefault(x => x!=null && x.Kind==dictationDraftRequest.Kind);
				if(speechDraftBefore!=null) {
					try {
						result=Read(speechJob,dictationTarget,dateDictated,dictationDraftRequest,speechDraftBefore);
					}
					catch(InvalidDataException ex) {
						Log(speechJob,"the draft on the job was not used: "+ex.Message);
					}
				}
				if(result==null || result.IsEmpty) {
					cancellationToken.ThrowIfCancellationRequested();
					result=Read(speechJob,dictationTarget,dateDictated,dictationDraftRequest,_options.Client.CreateDraft(speechJob.JobNum,dictationDraftRequest,cancellationToken));
				}
				if(!result.IsEmpty) {
					return result;
				}
				dictationDraftProblem=new DictationDraftProblem(DictationListKinds.GetNothingFound(dictationTarget.Kind),true);
			}
			catch(OperationCanceledException) {
				dictationDraftProblem=new DictationDraftProblem(DictationDraftTexts.Failed,true);//dropped: nobody waits for it
			}
			catch(ApiException ex) {
				Log(speechJob,"no draft: "+ex.ToLogLine());
				dictationDraftProblem=ex.Code=="context_too_large" ? new DictationDraftProblem(DictationListKinds.ListsTooLong,false)
					: ex.Code=="no_draft_for_kind" ? new DictationDraftProblem(DictationListKinds.OtherKind,false) : DictationDraftTexts.GetProblem(ex);
			}
			catch(InvalidDataException ex) {//its message says what is wrong, none of the draft's words
				Log(speechJob,"a draft was refused: "+ex.Message);
				dictationDraftProblem=new DictationDraftProblem(DictationDraftTexts.Unusable,true);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				Log(speechJob,"no draft: "+ex.GetType().Name);//the type alone: a database's message can quote values
				dictationDraftProblem=new DictationDraftProblem(DictationDraftTexts.Failed,true);
			}
			return null;
		}

		private static DictationListResult Read(SpeechJob speechJob,DictationTarget dictationTarget,DateTime dateDictated,DictationDraftRequest dictationDraftRequest,SpeechDraft speechDraft) {
			string transcript=speechJob.Transcript??"";
			bool isTreatment=dictationTarget.Kind==DictationPlaceKind.Treatment;
			return new DictationListResult(dictationTarget,speechJob.JobNum,speechDraft.Kind,
				isTreatment ? DictationDraftReader.ReadTreatment(speechDraft,dictationDraftRequest,transcript) : null,
				isTreatment ? null : DictationDraftReader.ReadOrders(speechDraft,dictationDraftRequest,transcript),
				DictationInsertion.Clean(transcript).Trim(),dictationDraftRequest.TreatmentLists?.GetLeftOutText()??"",dateDictated);
		}

		private void Log(SpeechJob speechJob,string text) {
			_options.ActionLog("Dictation (speech job "+speechJob.JobNum.ToString(CultureInfo.InvariantCulture)+"): "+text);
		}
	}
}
