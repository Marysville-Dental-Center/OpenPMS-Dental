// NAMES-2 (docs/specs/record-names-2.md, sections 4 and 5): a stored text (an Audit Trail entry, a task, a task's history, a note) names a record
// by its number in one fixed form, "<kind> #<number>" ("claim #456"), never by a name; the screens that show it name the record when they show
// it. This finds the references in a text (the fixed form, the database labels the program wrote before, the task history's old phrase) and
// shows the text with the names, without a database. The Audit Trail is not named: it shows its references as stored (owner, 2026-12-20:
// "for things like audit trail, mostly is consumed by you, Claude. Those can be IDs").
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace OpenPmsDentalBusiness {
	///<summary>NAMES-2: the words a stored text uses for a record, "<kind> #<number>". One helper writes them, so no writer spells them by hand.</summary>
	public static class RecordReferenceText {
		///<summary>The reference of a record in a stored text: "patient #2", "claim #456", "payment plan #31". The number invariant.</summary>
		public static string Of(RecordKind recordKind,long num) {
			return GetWord(recordKind)+" #"+num.ToString(CultureInfo.InvariantCulture);
		}

		///<summary>The reference, or "none" for no record (0): a change from no payment plan to one.</summary>
		public static string OfOrNone(RecordKind recordKind,long num) {
			return num<=0 ? "none" : Of(recordKind,num);
		}

		///<summary>A reference at a sentence's start: "Task #88 deleted", "Insurance payment #612".</summary>
		public static string Capitalize(string reference) {
			if(string.IsNullOrEmpty(reference) || !char.IsLower(reference[0])) {
				return reference??"";
			}
			return char.ToUpperInvariant(reference[0])+reference.Substring(1);
		}

		///<summary>The word a reference uses for the kind (record-names-2.md, section 4): "plan" for an insurance plan, "image" for a document.</summary>
		public static string GetWord(RecordKind recordKind) {
			switch(recordKind) {
				case RecordKind.InsPlan: return "plan";
				case RecordKind.TaskList: return "task list";
				case RecordKind.Era: return "ERA";
				case RecordKind.PayPlan: return "payment plan";
				case RecordKind.InsPayment: return "insurance payment";
				case RecordKind.EForm: return "eForm";
				case RecordKind.CardTransaction: return "card transaction";
				default: return recordKind.ToString().ToLowerInvariant();
			}
		}
	}

	///<summary>NAMES-2: a record a stored text names, where its words are (Index, Length) and which record they are. Kind null: words the OpenPMS
	///API writes for a record the program does not name ("job #5", "batch #12"); they are shown as written.</summary>
	public sealed class StoredReference {
		public RecordKind? Kind { get; }
		public long Num { get; }
		public int Index { get; }
		public int Length { get; }

		public StoredReference(RecordKind? recordKind,long num,int index,int length) {
			Kind=recordKind;
			Num=num;
			Index=index;
			Length=length;
		}
	}

	///<summary>NAMES-2: where a stored text comes from, for its old phrases (record-names-2.md, section 5.2): a task's history.</summary>
	public sealed class StoredTextSource {
		public bool IsTaskHistory { get; }

		private StoredTextSource(bool isTaskHistory) {
			IsTaskHistory=isTaskHistory;
		}

		///<summary>A task's history (taskhist.Descript).</summary>
		public static StoredTextSource TaskHistory() {
			return new StoredTextSource(isTaskHistory:true);
		}
	}

	public static class StoredTextNames {
		///<summary>The words of the reference form, by kind, the longest first where one holds another ("payment plan" before "plan", "task list"
		///before "task", "insurance payment" before "payment"). "preauthorization" is a claim; "insurance plan" a plan.</summary>
		private static readonly (string word,RecordKind? kind)[] _arrayWords=new (string,RecordKind?)[] {
			("insurance payment",RecordKind.InsPayment),
			("insurance plan",RecordKind.InsPlan),
			("payment plan",RecordKind.PayPlan),
			("preauthorization",RecordKind.Claim),
			("task list",RecordKind.TaskList),
			("clearinghouse",RecordKind.Clearinghouse),
			("appointment",RecordKind.Appointment),
			("adjustment",RecordKind.Adjustment),
			("procedure",RecordKind.Procedure),
			("statement",RecordKind.Statement),
			("provider",RecordKind.Provider),
			("delivery",RecordKind.Delivery),
			("carrier",RecordKind.Carrier),
			("mailing",RecordKind.Mailing),
			("patient",RecordKind.Patient),
			("payment",RecordKind.Payment),
			("card transaction",RecordKind.CardTransaction),
			("clinic",RecordKind.Clinic),
			("supply",RecordKind.Supply),
			("claim",RecordKind.Claim),
			("image",RecordKind.Image),
			("mount",RecordKind.Mount),
			("sheet",RecordKind.Sheet),
			("eForm",RecordKind.EForm),
			("plan",RecordKind.InsPlan),
			("task",RecordKind.Task),
			("user",RecordKind.User),
			("ERA",RecordKind.Era),
			//The OpenPMS API's own words (specification bfb6322, b566a86) for records the program does not name: read so they are never taken for
			//one of the program's, and shown as written.
			("print batch",null),
			("recall type",null),
			("transaction",null),
			("rule set",null),
			("inquiry",null),
			("deposit",null),
			("report",null),
			("batch",null),
			("job",null),
			("run",null),
		};

		private static readonly Regex _regexReference=new Regex(@"(?<![\w#])(?<word>"
			+string.Join("|",_arrayWords.OrderByDescending(x => x.word.Length).Select(x => Regex.Escape(x.word).Replace(@"\ ",@"\s")))
			+@") #(?<num>[1-9][0-9]{0,18})(?![\w])",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromSeconds(1));

		///<summary>The database keys' labels the program and Open Dental wrote before (record-names-2.md, section 5.2, step 2): "PatNum: 2",
		///"ClaimNum:1234", "DocNum 5512", "PatNum #2".</summary>
		private static readonly Dictionary<string,RecordKind> _dictLabels=new Dictionary<string,RecordKind> {
			{ "PatNum",RecordKind.Patient },
			{ "ClaimNum",RecordKind.Claim },
			{ "AptNum",RecordKind.Appointment },
			{ "ProcNum",RecordKind.Procedure },
			{ "TaskNum",RecordKind.Task },
			{ "PayNum",RecordKind.Payment },
			{ "PlanNum",RecordKind.InsPlan },
			{ "InsPlanNum",RecordKind.InsPlan },
			{ "DocNum",RecordKind.Image },
			{ "MountNum",RecordKind.Mount },
			{ "PayPlanNum",RecordKind.PayPlan },
			{ "ClaimPaymentNum",RecordKind.InsPayment },
			{ "EtransNum",RecordKind.Era },
			{ "AdjNum",RecordKind.Adjustment },
			{ "StatementNum",RecordKind.Statement },
			{ "ProvNum",RecordKind.Provider },
			{ "UserNum",RecordKind.User },
			{ "ClinicNum",RecordKind.Clinic },
			{ "SupplyNum",RecordKind.Supply },
		};

		private static readonly Regex _regexLabel=new Regex(@"(?<![\w])(?<label>"+string.Join("|",_dictLabels.Keys.OrderByDescending(x => x.Length))
			+@")(?:\s*[:#]\s*|\s+)(?<num>[1-9][0-9]{0,18})(?![\w])",RegexOptions.CultureInvariant,TimeSpan.FromSeconds(1));

		private static readonly Regex _regexTaskHistoryCopied=Phrase(@"^This task was copied from (?<r1>task (?<n1>\d+))");

		private static Regex Phrase(string pattern) {
			return new Regex(pattern,RegexOptions.CultureInvariant,TimeSpan.FromSeconds(1));
		}

		///<summary>The references of a stored text, in the text's order, none overlapping (record-names-2.md, section 5.2): the reference form, the
		///database labels, then a task history's old phrase ("This task was copied from task 88"). A number in any other words stays as it is.</summary>
		public static List<StoredReference> Find(string? text,StoredTextSource? storedTextSource=null) {
			List<StoredReference> listFound=new List<StoredReference>();
			if(string.IsNullOrEmpty(text)) {
				return listFound;
			}
			string textIn=text!;
			try {
				foreach(Match match in _regexReference.Matches(textIn)) {
					string word=match.Groups["word"].Value;
					RecordKind? recordKind=_arrayWords.First(x => string.Equals(Regex.Replace(x.word,@"\s"," "),Regex.Replace(word,@"\s+"," "),
						StringComparison.OrdinalIgnoreCase)).kind;
					AddFound(listFound,recordKind,match.Groups["num"].Value,match.Index,match.Length);
				}
				foreach(Match match in _regexLabel.Matches(textIn)) {
					AddFound(listFound,_dictLabels[match.Groups["label"].Value],match.Groups["num"].Value,match.Index,match.Length);
				}
				if(storedTextSource!=null && storedTextSource.IsTaskHistory) {
					AddPhrase(listFound,textIn,_regexTaskHistoryCopied,RecordKind.Task);
				}
			}
			catch(RegexMatchTimeoutException) {
				//A text the expressions cannot read in time is shown as written (its references found so far are kept).
			}
			return listFound.OrderBy(x => x.Index).ToList();
		}

		private static void AddPhrase(List<StoredReference> listFound,string text,Regex regex,RecordKind recordKind) {
			foreach(Match match in regex.Matches(text)) {
				for(int i=1;i<=9;i++) {
					Group groupNum=match.Groups["n"+i.ToString(CultureInfo.InvariantCulture)];
					if(!groupNum.Success) {
						continue;
					}
					Group groupWords=match.Groups["r"+i.ToString(CultureInfo.InvariantCulture)];
					Group groupUsed=groupWords.Success ? groupWords : groupNum;
					AddFound(listFound,recordKind,groupNum.Value,groupUsed.Index,groupUsed.Length);
				}
				Group groupList=match.Groups["list"];
				if(groupList.Success) {
					foreach(Match matchNum in Regex.Matches(groupList.Value,@"\d+",RegexOptions.CultureInvariant,TimeSpan.FromSeconds(1))) {
						AddFound(listFound,recordKind,matchNum.Value,groupList.Index+matchNum.Index,matchNum.Length);
					}
				}
			}
		}

		///<summary>Adds a reference unless its words overlap one found already (the earlier source wins).</summary>
		private static void AddFound(List<StoredReference> listFound,RecordKind? recordKind,string number,int index,int length) {
			if(!long.TryParse(number,NumberStyles.None,CultureInfo.InvariantCulture,out long num) || num<=0) {
				return;
			}
			if(listFound.Any(x => index<x.Index+x.Length && x.Index<index+length)) {
				return;
			}
			listFound.Add(new StoredReference(recordKind,num,index,length));
		}

		///<summary>The records the references name (not the OpenPMS API's own words), each once.</summary>
		public static List<(RecordKind kind,long num)> GetRecords(IEnumerable<StoredReference> enumerableReferences) {
			return enumerableReferences.Where(x => x.Kind!=null).Select(x => (x.Kind!.Value,x.Num)).Distinct().ToList();
		}

		///<summary>NAMES-2 for the Alerts and Workflow windows (record-names-2.md, section 5.1): the text's references in the reference form, as
		///NAMES' references (their exact words), after the OpenPMS API's references and the keys.</summary>
		public static List<RecordReference> FindReferenceForm(string? text) {
			List<RecordReference> listReferences=new List<RecordReference>();
			if(string.IsNullOrEmpty(text)) {
				return listReferences;
			}
			foreach(StoredReference storedReference in Find(text).Where(x => x.Kind!=null)) {
				listReferences.Add(new RecordReference(storedReference.Kind!.Value,storedReference.Num,text!.Substring(storedReference.Index,storedReference.Length)));
			}
			return listReferences;
		}

		///<summary>Whether staff use the kind's number, so a name keeps it beside it (record-names-2.md, section 5.3): a patient, a claim, a task,
		///an insurance plan; a payment and an insurance payment while "Show payment and claim numbers" is on.</summary>
		public static bool KeepsNumber(RecordKind recordKind,bool isShowingPaymentNums) {
			switch(recordKind) {
				case RecordKind.Patient:
				case RecordKind.Claim:
				case RecordKind.Task:
				case RecordKind.InsPlan:
					return true;
				case RecordKind.Payment:
				case RecordKind.InsPayment:
					return isShowingPaymentNums;
				default:
					return false;
			}
		}

		///<summary>What stands in a shown text for a named record (record-names-2.md, section 5.3): its name (Short in a list, Full in a window),
		///with its number where staff use it ("Sampleton, Alex, Patient #2", "the claim of ... (claim #456)"); a record that is gone by its kind
		///and number ("a deleted task (task #88)"); null for a record not read or one the user may not see (the stored words stay).</summary>
		public static string? GetShown(RecordName? recordName,bool isShort,bool isShowingPaymentNums) {
			if(recordName==null || recordName.IsHidden) {
				return null;
			}
			string name=isShort ? recordName.Short : recordName.Full;
			string reference=RecordReferenceText.Of(recordName.Kind,recordName.Num);
			if(!recordName.IsFound) {
				return name+" ("+reference+")";
			}
			if(!KeepsNumber(recordName.Kind,isShowingPaymentNums)) {
				return name;
			}
			if(recordName.Kind==RecordKind.Patient) {
				return name+", "+Lans.g("RecordNames","Patient")+" #"+recordName.Num.ToString(CultureInfo.InvariantCulture);
			}
			return name+" ("+reference+")";
		}

		///<summary>The stored text with each reference's words replaced by what GetShown gives (a sentence's first word capitalized); the words of a
		///reference with nothing to show stay as written. Without a database.</summary>
		public static RecordNamedText Render(string? text,IEnumerable<StoredReference> enumerableReferences,RecordNameBook recordNameBook,bool isShort,
			bool isShowingPaymentNums)
		{
			return RenderCore(text,enumerableReferences,recordNameBook,isShort,isShowingPaymentNums,new List<string>());
		}

		///<summary>NAMES-2, Edit Task's boxes (the owner's choice A): the text shown, and each name in it with the stored words it stands for, in order,
		///for ToStored.</summary>
		public static (string text,List<(int start,int length,string shown,string words)> listSpans) RenderForEdit(string? text,
			IEnumerable<StoredReference> enumerableReferences,RecordNameBook recordNameBook,bool isShowingPaymentNums)
		{
			List<string> listWords=new List<string>();
			RecordNamedText recordNamedText=RenderCore(text,enumerableReferences,recordNameBook,isShort:false,isShowingPaymentNums,listWords);
			List<(int,int,string,string)> listSpans=new List<(int,int,string,string)>();
			for(int i=0;i<recordNamedText.ListSpans.Count;i++) {
				RecordNameSpan recordNameSpan=recordNamedText.ListSpans[i];
				listSpans.Add((recordNameSpan.Start,recordNameSpan.Length,recordNamedText.Text.Substring(recordNameSpan.Start,recordNameSpan.Length),listWords[i]));
			}
			return (recordNamedText.Text,listSpans);
		}

		private static RecordNamedText RenderCore(string? text,IEnumerable<StoredReference> enumerableReferences,RecordNameBook recordNameBook,bool isShort,
			bool isShowingPaymentNums,List<string> listWords)
		{
			string textIn=text??"";
			StringBuilder stringBuilder=new StringBuilder();
			List<RecordNameSpan> listSpans=new List<RecordNameSpan>();
			int indexFrom=0;
			foreach(StoredReference storedReference in enumerableReferences.OrderBy(x => x.Index)) {
				if(storedReference.Kind==null || storedReference.Index<indexFrom || storedReference.Index+storedReference.Length>textIn.Length) {
					continue;
				}
				RecordName? recordName=recordNameBook.Get(storedReference.Kind.Value,storedReference.Num);
				string? shown=GetShown(recordName,isShort,isShowingPaymentNums);
				if(shown==null) {
					continue;
				}
				stringBuilder.Append(textIn,indexFrom,storedReference.Index-indexFrom);
				if(IsSentenceStart(textIn,storedReference.Index)) {
					shown=Capitalize(shown);
				}
				listSpans.Add(new RecordNameSpan(stringBuilder.Length,shown.Length,recordName!));
				listWords.Add(textIn.Substring(storedReference.Index,storedReference.Length));
				stringBuilder.Append(shown);
				indexFrom=storedReference.Index+storedReference.Length;
			}
			stringBuilder.Append(textIn,indexFrom,textIn.Length-indexFrom);
			return new RecordNamedText(stringBuilder.ToString(),listSpans);
		}

		///<summary>NAMES-2, Edit Task's boxes (record-names-2.md, section 5.5, the owner's choice A, "Names, saved as numbers"): the shown text back as
		///it is stored. Each name the box showed (in its order, with the words it stood for) is found again from where the last one ended and
		///replaced by its words; a name the user deleted is not found and is gone; everything the user typed stays as typed.</summary>
		public static string ToStored(string? textShown,IEnumerable<(string shown,string words)> enumerableSpans) {
			string text=textShown??"";
			StringBuilder stringBuilder=new StringBuilder();
			int indexFrom=0;
			foreach((string shown,string words) in enumerableSpans) {
				if(string.IsNullOrEmpty(shown)) {
					continue;
				}
				int index=text.IndexOf(shown,indexFrom,StringComparison.Ordinal);
				if(index<0) {
					continue;
				}
				stringBuilder.Append(text,indexFrom,index-indexFrom);
				//A name capitalized at a sentence's start goes back as the words were stored.
				stringBuilder.Append(words);
				indexFrom=index+shown.Length;
			}
			stringBuilder.Append(text,indexFrom,text.Length-indexFrom);
			return stringBuilder.ToString();
		}

		private static bool IsSentenceStart(string text,int index) {
			int i=index-1;
			while(i>=0 && (text[i]==' ' || text[i]=='\t')) {
				i--;
			}
			return i<0 || text[i]=='.' || text[i]=='\n';
		}

		private static string Capitalize(string name) {
			if(name=="" || !char.IsLower(name[0])) {
				return name;
			}
			return char.ToUpper(name[0],CultureInfo.CurrentCulture)+name.Substring(1);
		}
	}

	///<summary>NAMES-2 (record-names-2.md, section 5.1): the Tasks windows' texts with their records named: each task's description and each note,
	///the names read at once for the whole list.</summary>
	public static class TaskTextNames {
		///<summary>The descriptions shown, by TaskNum, and the notes shown, by TaskNoteNum (a text with no reference as it is).</summary>
		public static (Dictionary<long,string> dictDescripts,Dictionary<long,string> dictNotes) Name(IReadOnlyList<Task> listTasks,
			IReadOnlyList<TaskNote>? listTaskNotes,StoredTextNamer storedTextNamer,bool isShort=true)
		{
			List<TaskNote> listNotes=listTaskNotes?.ToList()??new List<TaskNote>();
			List<string?> listTexts=listTasks.Select(x => (string?)x.Descript).Concat(listNotes.Select(x => (string?)x.Note)).ToList();
			List<string> listShown=storedTextNamer.Name(listTexts,null,isShort);
			Dictionary<long,string> dictDescripts=new Dictionary<long,string>();
			for(int i=0;i<listTasks.Count;i++) {
				dictDescripts[listTasks[i].TaskNum]=listShown[i];
			}
			Dictionary<long,string> dictNotes=new Dictionary<long,string>();
			for(int i=0;i<listNotes.Count;i++) {
				dictNotes[listNotes[i].TaskNoteNum]=listShown[listTasks.Count+i];
			}
			return (dictDescripts,dictNotes);
		}

		///<summary>The text shown for a task's description or note: the named text when it was named, else the stored one.</summary>
		public static string Get(Dictionary<long,string> dictShown,long num,string? textStored) {
			return dictShown.TryGetValue(num,out string? shown) ? shown : textStored??"";
		}
	}

	///<summary>NAMES-2 (record-names-2.md, section 5.4): one screen's names of the records its stored texts name: read once a kind, in pages of at
	///most RecordNameReader.MaxRecords, kept while the screen is open (an entry older than MaxAge is read again); only what it has not named is
	///read. The user's permissions and clinics apply (RecordNameReader.ReadAsSeen). A failed read leaves the stored words.</summary>
	public sealed class StoredTextNamer {
		///<summary>The most records one screen names; more keep their words (an Audit Trail is at most a few thousand rows).</summary>
		public const int MaxRecordsPerScreen=5000;
		///<summary>How long a name read for the screen is kept before a refresh reads it again (a claim's status changes).</summary>
		public static readonly TimeSpan MaxAge=TimeSpan.FromMinutes(2);

		private readonly Func<IEnumerable<(RecordKind kind,long num)>,RecordNameBook> _funcRead;
		private readonly TimeProvider _timeProvider;
		private readonly Dictionary<(RecordKind,long),(RecordName recordName,DateTimeOffset dateTimeRead)> _dictNames
			=new Dictionary<(RecordKind,long),(RecordName,DateTimeOffset)>();

		///<summary>funcRead: RecordNameReader.ReadAsSeen for the program; a test gives its own.</summary>
		public StoredTextNamer(Func<IEnumerable<(RecordKind kind,long num)>,RecordNameBook>? funcRead=null,TimeProvider? timeProvider=null) {
			_funcRead=funcRead??RecordNameReader.ReadAsSeen;
			_timeProvider=timeProvider??TimeProvider.System;
		}

		///<summary>Whether a payment's and an insurance payment's number shows beside its name (Account's "Show payment and claim numbers").</summary>
		public bool IsShowingPaymentNums { get; set; }

		///<summary>The book with every record of the references, reading only those not named within MaxAge.</summary>
		public RecordNameBook GetBook(IEnumerable<(RecordKind kind,long num)> enumerableRecords) {
			DateTimeOffset dateTimeNow=_timeProvider.GetUtcNow();
			List<(RecordKind kind,long num)> listRecords=enumerableRecords.Where(x => x.num>0).Distinct().Take(MaxRecordsPerScreen).ToList();
			List<(RecordKind kind,long num)> listToRead=listRecords.Where(x => !_dictNames.TryGetValue(x,out var entry) || dateTimeNow-entry.dateTimeRead>MaxAge).ToList();
			for(int i=0;i<listToRead.Count;i+=RecordNameReader.MaxRecords) {
				RecordNameBook recordNameBookRead=_funcRead(listToRead.Skip(i).Take(RecordNameReader.MaxRecords).ToList());
				foreach(RecordName recordName in recordNameBookRead.GetAll()) {
					_dictNames[(recordName.Kind,recordName.Num)]=(recordName,dateTimeNow);
				}
			}
			RecordNameBook recordNameBook=new RecordNameBook();
			foreach((RecordKind kind,long num) in listRecords) {
				if(_dictNames.TryGetValue((kind,num),out var entry)) {
					recordNameBook.Add(entry.recordName);
				}
			}
			return recordNameBook;
		}

		///<summary>The texts with their records named (record-names-2.md, section 5): each text's references found with its source, the names read
		///for all of them at once, each text shown. A text with no reference is given back as it is, and nothing is read for it.</summary>
		public List<string> Name(IReadOnlyList<string?> listTexts,IReadOnlyList<StoredTextSource?>? listSources,bool isShort) {
			List<List<StoredReference>> listReferences=new List<List<StoredReference>>();
			for(int i=0;i<listTexts.Count;i++) {
				listReferences.Add(StoredTextNames.Find(listTexts[i],listSources!=null && i<listSources.Count ? listSources[i] : null));
			}
			List<(RecordKind kind,long num)> listRecords=StoredTextNames.GetRecords(listReferences.SelectMany(x => x));
			RecordNameBook recordNameBook=listRecords.Count==0 ? RecordNameBook.Empty : GetBook(listRecords);
			List<string> listNamed=new List<string>();
			for(int i=0;i<listTexts.Count;i++) {
				listNamed.Add(listReferences[i].Count==0 ? listTexts[i]??""
					: StoredTextNames.Render(listTexts[i],listReferences[i],recordNameBook,isShort,IsShowingPaymentNums).Text);
			}
			return listNamed;
		}

		///<summary>NAMES-2 (record-names-2.md, section 6.1): the names shown for records of one kind, by number (a grid's column, a window's box):
		///GetShown's text, or the reference form ("procedure #789") for a record the user may not see.</summary>
		public Dictionary<long,string> GetShownByNum(RecordKind recordKind,IEnumerable<long> enumerableNums,bool isShort) {
			List<long> listNums=enumerableNums.Where(x => x>0).Distinct().ToList();
			Dictionary<long,string> dictShown=new Dictionary<long,string>();
			if(listNums.Count==0) {
				return dictShown;
			}
			RecordNameBook recordNameBook=GetBook(listNums.Select(x => (recordKind,x)));
			foreach(long num in listNums) {
				dictShown[num]=StoredTextNames.GetShown(recordNameBook.Get(recordKind,num),isShort,IsShowingPaymentNums)??RecordReferenceText.Of(recordKind,num);
			}
			return dictShown;
		}

		///<summary>One record's name as GetShownByNum gives it; "" for none (0).</summary>
		public string GetShownOne(RecordKind recordKind,long num,bool isShort) {
			return num<=0 ? "" : GetShownByNum(recordKind,new[] { num },isShort)[num];
		}

		///<summary>One text named (a window's box, a message box).</summary>
		public string NameOne(string? text,StoredTextSource? storedTextSource=null,bool isShort=false) {
			return Name(new[] { text },new[] { storedTextSource },isShort)[0];
		}

		///<summary>NAMES-2 (record-names-2.md, section 5.4): a message box's text (an exception's message, a stored text) with its records named in
		///full, read on the calling thread (a message box names a few records). The message itself, which a log may write, keeps its numbers.</summary>
		public static string ForMessage(string? text) {
			if(StoredTextNames.Find(text).Count==0) {
				return text??"";
			}
			StoredTextNamer storedTextNamer=new StoredTextNamer();
			storedTextNamer.IsShowingPaymentNums=GetIsShowingPaymentNums();
			return storedTextNamer.NameOne(text);
		}

		///<summary>Account's "Show payment and claim numbers" (AccountShowPaymentNums); false when the preference cannot be read.</summary>
		public static bool GetIsShowingPaymentNums() {
			try {
				return PrefC.GetBool(PrefName.AccountShowPaymentNums);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				CodeBase.Logger.WriteLine("NAMES-2: the payment numbers' preference could not be read: "+ex.GetType().Name,"RecordNames");
				return false;
			}
		}
	}
}
