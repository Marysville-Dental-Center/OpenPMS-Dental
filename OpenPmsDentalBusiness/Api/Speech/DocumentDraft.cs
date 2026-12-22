// SCRIBE-7 (docs/specs/scribe-orders-documents-visits.md, section 2; docs/port-notes/SCRIBE-7.md): one document being written from the chart, without a window:
// what it is written from (read off the UI thread, ticked by the user), the draft of the practice's OpenPMS API (a job of kind Document and its draft),
// the user's corrections, what is still to check, and whether it may go out. Nothing here saves, prints or sends anything. Each Write is a job of its
// own; the one before is closed when the new draft is there, so a draft that fails leaves the text before it. A job is closed whatever happens: used
// (accepted), or thrown away, also when its answer comes after nobody waits for it, or does not come at all. Aftercare stands apart, with its tick; what
// is to check (sentences not found, anything in brackets, medicines with their doses and times) is found again after every change. Every public member is
// called on the UI thread, and Changed comes on it. Nothing here logs a text.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;

namespace OpenPmsDentalBusiness.Api.Speech {
	public enum DocumentDraftState {
		///<summary>The chart is being read.</summary>
		Reading,
		ReadFailed,
		///<summary>Nothing written yet.</summary>
		Choosing,
		Writing,
		Written,
	}

	public enum DocumentCheckKind {
		///<summary>A sentence whose paragraph is not found in what the document was written from: right as it stands (Confirm), written anew, or taken out.</summary>
		NotFound,
		///<summary>Something in brackets: written in or taken out before the text goes anywhere.</summary>
		Blank,
		///<summary>A medicine, a dose, or how often or how long: confirmed or taken out before a summary goes anywhere.</summary>
		Medicine,
		///<summary>What the draft asks, or says of itself; it is about no place.</summary>
		Question,
	}

	///<summary>A line of what to check.</summary>
	public sealed class DocumentCheck {
		public DocumentCheckKind Kind { get; }
		public string What { get; }
		public string Why { get; }
		///<summary>In the aftercare; else in the document's own text.</summary>
		public bool IsInAftercare { get; }
		public int Start { get; }
		///<summary>0 for a question.</summary>
		public int Length { get; }
		///<summary>Of a medicine: what a confirmation is for (AftercareFinding.Key).</summary>
		internal string Key { get; }

		public DocumentCheck(DocumentCheckKind documentCheckKind,string what,string why,bool isInAftercare=false,int start=0,int length=0,string key="") {
			Kind=documentCheckKind;
			What=what;
			Why=why;
			IsInAftercare=isInAftercare;
			Start=start;
			Length=length;
			Key=key;
		}

		public bool IsDrug {
			get {
				return Kind==DocumentCheckKind.Medicine;
			}
		}

		///<summary>A person can say that it is right as it stands.</summary>
		public bool CanConfirm {
			get {
				return Kind==DocumentCheckKind.NotFound || Kind==DocumentCheckKind.Medicine;
			}
		}
	}

	public sealed class DocumentDraftOptions {
		public DocumentKind Kind { get; }
		public SpeechClient Client { get; }
		public long PatNum { get; }
		public long AptNum { get; set; }
		///<summary>Where the text goes, for the API's record of the job.</summary>
		public SpeechPlace Place { get; set; }=new SpeechPlace { Window="Document" };
		///<summary>Reads what it is written from, of a visit's day (default for a document that has none). In the background, as the three below.</summary>
		public Func<DateTime,DocumentSources> FuncReadSources { get; set; }=x => new DocumentSources();
		///<summary>Of a visit summary: the days to choose from, the last first; null for the other documents.</summary>
		public Func<List<DateTime>>? FuncReadVisits { get; set; }
		public Action<AftercareText> ActionKeepAftercare { get; set; }=x => { };
		public Action<IReadOnlyCollection<long>> ActionForgetAftercare { get; set; }=x => { };
		///<summary>Of a visit summary: its day, default for the last one.</summary>
		public DateTime DateVisit { get; set; }
		///<summary>The API marks general aftercare (Feature Aftercare). An older one writes it into the text like the rest, so no visit summary is written with it.
		///</summary>
		public bool HasAftercare { get; set; }
		///<summary>What to change, and the draft before, go beside the text a document is written from (Feature DocumentChange); else they stand at its end.</summary>
		public bool HasDocumentChange { get; set; }
		///<summary>What is taken out before sending is named by its kind (Feature PlaceholderKinds).</summary>
		public bool HasPlaceholderKinds { get; set; }
		///<summary>Closes a job, as used (true) or thrown away, now or when the API answers again; never throws. On any thread.</summary>
		public Action<long,bool> ActionCloseJob { get; set; }=(x,y) => { };
		///<summary>No answer came to a new job, which the API may have all the same, with the text in it: finds it by this number (SpeechClient.KeyDocumentId of
		///its place) and throws it away, now or later; never throws. In the background.</summary>
		public Action<long> ActionCloseUnanswered { get; set; }=x => { };
		public Action<Action> ActionBackground { get; set; }=x => System.Threading.Tasks.Task.Run(x);
		public Action<Action> ActionInvoke { get; set; }=x => x();
		public Action<string> ActionLog { get; set; }=ApiLog.Write;

		public DocumentDraftOptions(DocumentKind documentKind,SpeechClient speechClient,long patNum) {
			Kind=documentKind;
			Client=speechClient;
			PatNum=patNum;
		}
	}

	public sealed class DocumentDraft {
		private readonly DocumentDraftOptions _options;
		private DocumentSources _documentSources=new DocumentSources();
		private AftercareCheck _aftercareCheck=new AftercareCheck(Array.Empty<string>());
		///<summary>The medicines, doses and times the user confirmed: where, and which (AftercareFinding.Key). Each lets one such place pass.</summary>
		private readonly List<(bool isInAftercare,string key)> _listDrugsConfirmed=new List<(bool isInAftercare,string key)>();
		///<summary>What the text on the screen was written from; null before the first draft.</summary>
		private DocumentRequestText? _requestWritten;
		///<summary>The request under way; an answer to another is dropped.</summary>
		private CancellationTokenSource? _cancellationTokenSource;
		private long _jobNum;
		private string _textUsed="";
		private DateTime _dateVisitOpened;
		private bool _isAskedOnUse;
		///<summary>General aftercare was asked for with the draft on the screen, and none came.</summary>
		private bool _isAftercareNotThere;
		private bool _isClosed;

		public DocumentDraft(DocumentDraftOptions documentDraftOptions) {
			_options=documentDraftOptions;
			DateVisit=documentDraftOptions.DateVisit;
		}

		///<summary>What is shown changed otherwise than by SetMain and SetAftercare.</summary>
		public event Action? Changed;

		#region What it is written from
		public DocumentKind Kind {
			get {
				return _options.Kind;
			}
		}

		public long PatNum {
			get {
				return _options.PatNum;
			}
		}

		///<summary>Of a visit summary: whether it is this day's, default for the patient's last visit (which one is not known while the chart is read).</summary>
		public bool IsOfVisit(DateTime dateVisit) {
			return dateVisit!=default ? DateVisit==dateVisit.Date : DateVisit==default || DateVisit==Visits.FirstOrDefault();
		}

		public DocumentDraftState State { get; private set; }=DocumentDraftState.Reading;
		///<summary>Why the last Write came to nothing, "" for no reason.</summary>
		public string Problem { get; private set; }="";
		///<summary>The visits to choose from; empty for a document that has none.</summary>
		public IReadOnlyList<DateTime> Visits { get; private set; }=Array.Empty<DateTime>();
		public DateTime DateVisit { get; private set; }

		public IReadOnlyList<DocumentSource> Sources {
			get {
				return _documentSources.Items;
			}
		}

		public DocumentNames Names {
			get {
				return _documentSources.Names;
			}
		}

		///<summary>The codes completed at the visit, for Use This Next Time.</summary>
		public IReadOnlyList<DocumentCode> Codes {
			get {
				return _documentSources.Codes;
			}
		}

		///<summary>Reads the chart, once, when the window opens.</summary>
		public void Open() {
			DateTime dateVisit=DateVisit;
			InBackground(() => {
				List<DateTime> listVisits=_options.FuncReadVisits?.Invoke()??new List<DateTime>();
				if(_options.FuncReadVisits!=null && dateVisit==default) {
					dateVisit=listVisits.FirstOrDefault();
				}
				if(dateVisit!=default && !listVisits.Contains(dateVisit)) {
					listVisits.Insert(0,dateVisit);//an appointment whose procedures are not complete yet: the list is empty, and says so
				}
				return (listVisits,_options.FuncReadSources(dateVisit));
			},(isRead,read) => {
				Visits=isRead ? read.Item1 : new List<DateTime>();
				DateVisit=dateVisit;
				_dateVisitOpened=dateVisit;
				Show(isRead,read.Item2);
			});
		}

		///<summary>Another visit, before anything is written.</summary>
		public void SetVisit(DateTime dateVisit) {
			if((State!=DocumentDraftState.Choosing && State!=DocumentDraftState.ReadFailed) || dateVisit==DateVisit) {
				return;
			}
			DateVisit=dateVisit;
			State=DocumentDraftState.Reading;
			Problem="";
			Changed?.Invoke();
			InBackground(() => _options.FuncReadSources(dateVisit),Show);
		}

		private void Show(bool isRead,DocumentSources? documentSources) {
			if(!isRead || documentSources==null) {
				_documentSources=new DocumentSources();
				State=DocumentDraftState.ReadFailed;
			}
			else {
				_documentSources=documentSources;
				_aftercareCheck=new AftercareCheck(documentSources.DrugNames);
				IsOwnAftercareWanted=documentSources.AftercareTexts.Count>0;
				State=DocumentDraftState.Choosing;
			}
			Changed?.Invoke();
		}

		public void Tick(int index,bool isTicked) {
			if(State==DocumentDraftState.Writing || index<0 || index>=Sources.Count) {
				return;
			}
			Sources[index].IsTicked=isTicked;
			Problem="";
			Changed?.Invoke();
		}

		///<summary>The practice has aftercare texts of its own for this visit's procedures.</summary>
		public bool HasOwnAftercare {
			get {
				return _documentSources.AftercareTexts.Count>0;
			}
		}

		///<summary>The completed procedures the practice's own texts say nothing about, exams and X-rays aside.</summary>
		public IReadOnlyList<DocumentCode> CodesWithoutOwn {
			get {
				return Codes.Where(x => !x.IsDiagnostic && !_documentSources.AftercareTexts.Any(y => y.CodeNums.Contains(x.CodeNum))).ToList();
			}
		}

		///<summary>The practice's own aftercare is used in the next draft, not the language model's.</summary>
		public bool IsOwnAftercareWanted { get; private set; }

		public void SetOwnAftercareWanted(bool isWanted) {
			if(State!=DocumentDraftState.Writing) {
				IsOwnAftercareWanted=isWanted && HasOwnAftercare;
				Changed?.Invoke();
			}
		}

		///<summary>What the text shown rests on: as it was sent, or before that as it would be.</summary>
		public string TextSources {
			get {
				return (_requestWritten??Build()).TextChart.TrimEnd();
			}
		}

		///<summary>Ticks were changed since the draft was written.</summary>
		public bool AreSourcesChanged {
			get {
				return _requestWritten!=null && Build().TextChart!=_requestWritten.TextChart;
			}
		}

		private DocumentRequestText Build(string change="",string textBefore="") {
			return DocumentRequestText.Build(Kind,Sources,change,textBefore);
		}

		///<summary>Why it cannot be written now, "" when it can.</summary>
		public string GetWriteProblem() {
			if(State==DocumentDraftState.Reading) {
				return DocumentDraftTexts.Reading;
			}
			if(State==DocumentDraftState.ReadFailed) {
				return DocumentDraftTexts.ReadFailed;
			}
			if(Kind==DocumentKind.VisitSummary && !_options.HasAftercare) {
				return DocumentDraftTexts.SummaryNeedsNewerApi;
			}
			if(Kind==DocumentKind.VisitSummary && Codes.Count==0) {
				return DocumentDraftTexts.NothingCompleted;
			}
			if(Sources.Count==0) {
				return DocumentDraftTexts.NothingToWriteFrom;
			}
			if(!Sources.Any(x => x.IsTicked)) {
				return DocumentDraftTexts.NothingTicked;
			}
			int countOver=Build().Text.Length-DocumentRequestText.MaxLength;
			return countOver<=0 ? "" : DocumentDraftTexts.GetTooLong(countOver,Sources.Where(x => x.IsTicked).OrderByDescending(x => x.Text.Length).First());
		}
		#endregion What it is written from

		#region Writing
		///<summary>What came of a Write.</summary>
		private sealed class Made {
			public DocumentDraftTextParts? Parts;
			public long JobNum;
			public string Problem="";
		}

		///<summary>Asks for a draft. change: one line of what to change in the one on the screen, "" to write it anew from what is ticked.</summary>
		public void Write(string change="") {
			if(State==DocumentDraftState.Writing || GetWriteProblem()!="") {
				Changed?.Invoke();
				return;
			}
			change=string.Join(" ",DictationInsertion.Clean(change).Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries));
			change=DocumentNames.Cut(Names.TakeOut(change),DocumentRequestText.MaxChange);
			string textBefore=change=="" || Main==null ? "" : Names.TakeOut(Main.Text);
			DocumentRequestText documentRequestText;
			if(_options.HasDocumentChange) {
				documentRequestText=Build();
				textBefore=textBefore.Length<=DocumentRequestText.MaxPrevious ? textBefore : "";//too long to go along: the line alone
			}
			else {
				documentRequestText=Build(change,textBefore);
				if(documentRequestText.Text.Length>DocumentRequestText.MaxLength) {//the draft before does not fit any more: the line alone
					documentRequestText=Build(change);
				}
				change="";//both are in the text
				textBefore="";
			}
			bool isAftercareAsked=Kind==DocumentKind.VisitSummary && !IsOwnAftercareWanted && Codes.Any(x => !x.IsDiagnostic);
			//Another day chosen in the window: the appointment it was opened from is not this visit's.
			long aptNum=Kind==DocumentKind.VisitSummary && DateVisit!=_dateVisitOpened ? 0 : _options.AptNum;
			string textAftercareOwn=IsOwnAftercareWanted ? string.Join(DocumentDraftReader.BetweenParagraphs,_documentSources.AftercareTexts.Select(x => x.Text)) : "";
			State=DocumentDraftState.Writing;
			Problem="";
			CancellationTokenSource cancellationTokenSource=new CancellationTokenSource();
			_cancellationTokenSource=cancellationTokenSource;
			Changed?.Invoke();
			_options.ActionBackground(() => {
				Made made=Make(documentRequestText,change,textBefore,aptNum,isAftercareAsked,cancellationTokenSource.Token);
				_options.ActionInvoke(() => {
					if(!ReferenceEquals(_cancellationTokenSource,cancellationTokenSource)) {
						CloseJob(made.JobNum,isUsed:false);//nobody waits for it any more
						return;
					}
					_cancellationTokenSource=null;
					if(made.Parts==null) {
						Problem=made.Problem;
						State=Main==null ? DocumentDraftState.Choosing : DocumentDraftState.Written;
						Changed?.Invoke();
						return;
					}
					CloseJob(_jobNum,isUsed:false);//the draft before
					_jobNum=made.JobNum;
					_requestWritten=documentRequestText;
					_listDrugsConfirmed.Clear();
					_isAskedOnUse=false;
					_textUsed="";
					Main=made.Parts.Main;
					IsAftercareOwn=textAftercareOwn!="";
					Aftercare=IsAftercareOwn ? DocumentDraftReader.FromText(textAftercareOwn) : made.Parts.Aftercare;
					IsAftercareTicked=false;
					_isAftercareNotThere=isAftercareAsked && Aftercare==null;
					State=DocumentDraftState.Written;
					Changed?.Invoke();
				});
			});
		}

		///<summary>In the background: the job, its draft, and the draft's text. A job whose draft came to nothing is thrown away at once. change and textBefore:
		///what goes beside the text, "" for none.</summary>
		private Made Make(DocumentRequestText documentRequestText,string change,string textBefore,long aptNum,bool isAftercareAsked,CancellationToken cancellationToken) {
			long jobNum=0;
			long documentId=SpeechClient.MakeDocumentId();
			bool isRefused=false;
			string problem;
			try {
				try {
					SpeechJob speechJob=_options.Client.CreateJob(new SpeechJobCreate { Kind=SpeechClient.KindDocument,PatNum=_options.PatNum,
						AptNum=aptNum==0 ? (long?)null : aptNum,Place=SpeechClient.WithDocumentId(_options.Place,documentId),SourceText=documentRequestText.Text },Guid.NewGuid().ToString("N"));
					jobNum=speechJob.JobNum;
				}
				catch(ApiException ex) when(ex.Status>=400 && ex.Status<500) {
					isRefused=true;//no job was made
					throw;
				}
				finally {
					if(jobNum==0 && !isRefused) {
						_options.ActionCloseUnanswered(documentId);
					}
				}
				cancellationToken.ThrowIfCancellationRequested();
				SpeechDraft speechDraft=_options.Client.CreateDraft(jobNum,DocumentDraftReader.KindDocument,new SpeechDraftContext {
					ToothNumbering=DictationDraftRequest.GetNumbering(_documentSources.ToothNumbering),DocumentType=GetDocumentType(Kind),
					Aftercare=isAftercareAsked ? true : (bool?)null,Change=change=="" ? null : change,Previous=textBefore=="" ? null : textBefore,
					Placeholders=_options.HasPlaceholderKinds ? DraftPlaceholders.Kinds : null },cancellationToken);
				return new Made { JobNum=jobNum,Parts=DocumentDraftReader.Read(speechDraft,Kind,documentRequestText,Names,isAftercareAsked) };
			}
			catch(OperationCanceledException) {
				problem=DocumentDraftTexts.Failed;//dropped: nobody waits for it
			}
			catch(ApiException ex) {
				Log(jobNum,"no draft: "+ex.ToLogLine());
				problem=DocumentDraftTexts.GetProblem(ex);
			}
			catch(InvalidDataException ex) {//its message says what is wrong, none of the draft's words
				Log(jobNum,"a draft was refused: "+ex.Message);
				problem=DocumentDraftTexts.Unusable;
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				Log(jobNum,"no draft: "+ex.GetType().Name);
				problem=DocumentDraftTexts.Failed;
			}
			CloseJob(jobNum,isUsed:false);
			return new Made { Problem=problem };
		}

		///<summary>As the specification names the documents.</summary>
		public static string GetDocumentType(DocumentKind documentKind) {
			return documentKind==DocumentKind.ClaimNarrative ? "ClaimNarrative" : documentKind==DocumentKind.ReferralLetter ? "ReferralLetter" : "PatientSummary";
		}

		///<summary>The user does not wait for the draft any more: the text before, if there is one, stays.</summary>
		public void StopWriting() {
			if(State!=DocumentDraftState.Writing) {
				return;
			}
			CancelRequest();
			State=Main==null ? DocumentDraftState.Choosing : DocumentDraftState.Written;
			Changed?.Invoke();
		}

		private void CancelRequest() {
			_cancellationTokenSource?.Cancel();//not disposed: the request may still look at it, and it holds nothing
			_cancellationTokenSource=null;
		}

		private void CloseJob(long jobNum,bool isUsed) {
			if(jobNum!=0) {
				_options.ActionCloseJob(jobNum,isUsed);
			}
		}

		private void Log(long jobNum,string text) {
			_options.ActionLog("Document (speech job "+jobNum.ToString(CultureInfo.InvariantCulture)+"): "+text);
		}

		private void InBackground<T>(Func<T> func,Action<bool,T> actionShow) {
			_options.ActionBackground(() => {
				T value=default!;
				bool isRead=false;
				try {
					value=func();
					isRead=true;
				}
				catch(Exception ex) when(!(ex is OutOfMemoryException)) {
					_options.ActionLog("Document: the chart could not be read: "+ex.GetType().Name);//the type alone: a database's message can quote values
				}
				_options.ActionInvoke(() => {
					if(!_isClosed) {
						actionShow(isRead,value);
					}
				});
			});
		}
		#endregion Writing

		#region The text
		///<summary>The document's own text with the user's corrections; null before the first draft.</summary>
		public DictationDraftText? Main { get; private set; }
		///<summary>Null for none, and once it was taken out.</summary>
		public DictationDraftText? Aftercare { get; private set; }
		///<summary>It is the practice's own text, not the language model's.</summary>
		public bool IsAftercareOwn { get; private set; }
		public bool IsAftercareTicked { get; private set; }

		///<summary>The user typed.</summary>
		public void SetMain(string text) {
			if(State==DocumentDraftState.Written) {
				Main!.Edit(text);
			}
		}

		public void SetAftercare(string text) {
			if(State==DocumentDraftState.Written) {
				Aftercare?.Edit(text);
			}
		}

		public void TickAftercare(bool isTicked) {
			IsAftercareTicked=isTicked && Aftercare!=null;
			Changed?.Invoke();
		}

		public void TakeOutAftercare() {
			if(State!=DocumentDraftState.Written) {
				return;
			}
			Aftercare=null;
			IsAftercareTicked=false;
			Changed?.Invoke();
		}

		///<summary>The line over the text: to read it, how much there is to check, and what did not come.</summary>
		public string GetDraftLine() {
			if(Main==null) {
				return "";
			}
			if(Main.TextMade=="" && GetText()=="") {
				return DocumentDraftTexts.OnlyQuestions;
			}
			string line=DocumentDraftTexts.GetDraftLine(GetChecks().Count);
			return !_isAftercareNotThere ? line : line+" "+(Main.Questions.Count>0 ? DocumentDraftTexts.AftercareNotThereAsks : DocumentDraftTexts.AftercareNotThere);
		}

		///<summary>What to check in the text's order: sentences not found, then blanks, then medicines; then the aftercare's; then the questions.</summary>
		public List<DocumentCheck> GetChecks() {
			List<DocumentCheck> listChecks=new List<DocumentCheck>();
			if(Main==null) {
				return listChecks;
			}
			listChecks.AddRange(GetMarks(Main,false));
			if(Kind==DocumentKind.VisitSummary) {
				listChecks.AddRange(GetMedicines(Main,false));
				if(Aftercare!=null) {
					listChecks.AddRange(GetMarks(Aftercare,true));
					listChecks.AddRange(GetMedicines(Aftercare,true));
				}
			}
			listChecks.AddRange(Main.Questions.Select(x => new DocumentCheck(DocumentCheckKind.Question,x,DocumentDraftTexts.GetWhyQuestion(x))));
			return listChecks;
		}

		private static IEnumerable<DocumentCheck> GetMarks(DictationDraftText dictationDraftText,bool isInAftercare) {
			return dictationDraftText.GetMarked().Where(x => x.Length>0)
				.Select(x => new DocumentCheck(DocumentCheckKind.NotFound,x.What,DocumentDraftTexts.NotFound,isInAftercare,x.Start,x.Length))
				.Concat(DocumentNames.GetBlanks(dictationDraftText.Text).Select(x => new DocumentCheck(DocumentCheckKind.Blank,x.text,DocumentDraftTexts.GetWhyBlank(x.text),
					isInAftercare,x.start,x.text.Length)));
		}

		///<summary>In aftercare every one, the practice's own text's too; in the summary those whose phrase is not in what it was written from.</summary>
		private IEnumerable<DocumentCheck> GetMedicines(DictationDraftText dictationDraftText,bool isInAftercare) {
			List<AftercareFinding> listFindings=isInAftercare ? _aftercareCheck.FindAll(dictationDraftText.Text)
				: _aftercareCheck.FindNew(dictationDraftText.Text,(_requestWritten??Build()).TextChart);
			List<(bool isInAftercare,string key)> listConfirmed=_listDrugsConfirmed.ToList();
			return listFindings.Where(x => !listConfirmed.Remove((isInAftercare,x.Key))).Select(x => new DocumentCheck(DocumentCheckKind.Medicine,x.Text,
				isInAftercare ? DocumentDraftTexts.MedicineInAftercare : DocumentDraftTexts.Medicine,isInAftercare,x.Start,x.Length,x.Key)).ToList();
		}

		///<summary>The user says that this is right as it stands: a medicine, a dose or a time, or a sentence that was not found.</summary>
		public void Confirm(DocumentCheck documentCheck) {
			if(!documentCheck.CanConfirm || State!=DocumentDraftState.Written) {
				return;
			}
			if(documentCheck.IsDrug) {
				_listDrugsConfirmed.Add((documentCheck.IsInAftercare,documentCheck.Key));
			}
			else {
				DictationDraftText? dictationDraftText=documentCheck.IsInAftercare ? Aftercare : Main;
				DictationDraftSpan? dictationDraftSpan=dictationDraftText?.GetMarked().FirstOrDefault(x => x.Start==documentCheck.Start && x.Length==documentCheck.Length);
				if(dictationDraftSpan!=null) {
					dictationDraftText!.Confirm(dictationDraftSpan);
				}
			}
			Changed?.Invoke();
		}

		///<summary>The words a sentence's paragraph rests on, for the place the cursor is at; null where there is none.</summary>
		public DictationDraftSpan? FindAt(int index) {
			return Main?.FindAt(index);
		}

		///<summary>The whole of what goes out.</summary>
		public string GetText() {
			string text=DictationInsertion.Clean(Main?.Text).Trim();
			string textAftercare=DictationInsertion.Clean(Aftercare?.Text).Trim();
			return textAftercare=="" ? text : (text=="" ? "" : text+DocumentDraftReader.BetweenParagraphs)+DocumentDraftTexts.AftercareHeading+"\r\n"+textAftercare;
		}

		///<summary>Why it cannot be used, printed, sent or filed now, "" when it can.</summary>
		public string GetUseProblem() {
			if(State==DocumentDraftState.Writing) {
				return DocumentDraftTexts.StillWriting;
			}
			string text=GetText();
			if(State!=DocumentDraftState.Written || text=="") {
				return DocumentDraftTexts.NoText;
			}
			List<(int start,string text)> listBlanks=DocumentNames.GetBlanks(text);
			if(listBlanks.Count>0) {
				return DocumentDraftTexts.GetBlankLeft(listBlanks[0].text);
			}
			int countDrugs=GetChecks().Count(x => x.IsDrug);
			if(countDrugs>0) {
				return DocumentDraftTexts.GetDrugsLeft(countDrugs);
			}
			return Aftercare!=null && !IsAftercareTicked ? DocumentDraftTexts.AftercareUnticked : "";
		}

		///<summary>Using it with sentences still marked: what to ask, once for each draft; "" to go on.</summary>
		public string TakeAskOnUse() {
			int count=_isAskedOnUse ? 0 : GetChecks().Count(x => x.Kind==DocumentCheckKind.NotFound);
			if(count==0) {
				return "";
			}
			_isAskedOnUse=true;
			return DocumentDraftTexts.GetAskOnUse(count);
		}

		///<summary>The user corrected the text.</summary>
		public bool IsCorrected {
			get {
				return Main!=null && (Main.Text!=Main.TextMade || (Aftercare!=null && Aftercare.Text!=Aftercare.TextMade));
			}
		}

		///<summary>There is a text, or one is being written, that went nowhere as it stands now: Edit Claim is not saved under it. One that was copied or attached
		///holds nothing up until it is changed.</summary>
		public bool HasUnusedText {
			get {
				return State==DocumentDraftState.Writing || (State==DocumentDraftState.Written && GetText()!="" && GetText()!=_textUsed);
			}
		}

		///<summary>A corrected text that went nowhere yet: closing asks.</summary>
		public bool HasUnusedCorrections {
			get {
				return IsCorrected && GetText()!=_textUsed;
			}
		}
		#endregion The text

		#region Use This Next Time
		///<summary>Why the aftercare cannot be kept for these codes, "" when it can.</summary>
		public string GetKeepProblem(IReadOnlyCollection<long> listCodeNums) {
			if(State!=DocumentDraftState.Written || Aftercare==null) {
				return DocumentDraftTexts.NoText;
			}
			if(!IsAftercareTicked) {
				return DocumentDraftTexts.AftercareUnticked;
			}
			string text=DictationInsertion.Clean(Aftercare.Text).Trim();
			List<AftercareFinding> listFindings=_aftercareCheck.FindAll(text);
			if(listFindings.Count>0) {//one patient's medicine is no advice for the next, whoever confirmed it for this one
				return DocumentDraftTexts.GetKeepNamesMedicine(listFindings.Select(x => x.Text));
			}
			if(DocumentNames.HasBlank(text)) {
				return DocumentDraftTexts.Blank+".";
			}
			return Names.IsPatientNamed(text) ? DocumentDraftTexts.KeepNamesPatient : AftercareTexts.GetProblem(new AftercareText(listCodeNums,text));
		}

		///<summary>Keeps the aftercare as the practice's own for these codes. actionDone gets what to say, on the UI thread.</summary>
		public void KeepAftercare(IReadOnlyCollection<long> listCodeNums,Action<bool,string> actionDone) {
			AftercareText aftercareText=new AftercareText(listCodeNums,DictationInsertion.Clean(Aftercare?.Text).Trim());
			ChangeOwn(() => _options.ActionKeepAftercare(aftercareText),DocumentDraftTexts.Kept,actionDone);
		}

		///<summary>The practice's own texts in the aftercare are not used any more, for all the codes each is for.</summary>
		public void ForgetAftercare(Action<bool,string> actionDone) {
			List<long> listCodeNums=_documentSources.AftercareTexts.SelectMany(x => x.CodeNums).Distinct().ToList();
			ChangeOwn(() => _options.ActionForgetAftercare(listCodeNums),DocumentDraftTexts.Forgotten,actionDone);
		}

		private void ChangeOwn(Action action,string textDone,Action<bool,string> actionDone) {
			_options.ActionBackground(() => {
				string problem="";
				try {
					action();
				}
				catch(ApplicationException ex) {//says why, in staff words, and none of the text
					problem=ex.Message;
				}
				catch(Exception ex) when(!(ex is OutOfMemoryException)) {
					_options.ActionLog("Document: the practice's aftercare text was not saved: "+ex.GetType().Name);
					problem=DocumentDraftTexts.KeepFailed;
				}
				_options.ActionInvoke(() => {
					if(!_isClosed) {
						actionDone(problem=="",problem=="" ? textDone : problem);
					}
				});
			});
		}
		#endregion Use This Next Time

		#region The end
		///<summary>The text went into the claim, was printed, filed or opened in the program's own window: its job is closed as used. The window may go on
		///with it.</summary>
		public void MarkUsed() {
			_textUsed=GetText();
			CloseJob(_jobNum,isUsed:true);
			_jobNum=0;
		}

		///<summary>The window closed: what is under way is dropped, and a job not used is thrown away. Its text is gone.</summary>
		public void Close() {
			if(_isClosed) {
				return;
			}
			_isClosed=true;
			CancelRequest();
			CloseJob(_jobNum,isUsed:false);
			_jobNum=0;
		}
		#endregion The end
	}
}
