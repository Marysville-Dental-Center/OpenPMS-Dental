// SCRIBE-6 (docs/specs/scribe-orders-documents-visits.md, section 1; docs/port-notes/SCRIBE-6.md): dictated next steps, lab cases and medical history flags of one patient as lines
// of the Chart's Dictation tab. A line writes nothing: Open fills a window the program already has, and that window's own Save saves it; the line is done then. Add to Chart
// does nothing with these lines. A prescription that was said is listed as said and opens nothing, and so is what rests on no line. "In two weeks" counts from the day it was said.
// What was said is patient data: never in a log or an exception.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsDentalBusiness.Speech.Charting {
	///<summary>One order that waits.</summary>
	public sealed class OrderItem {
		public int Id { get; }
		public long JobNum { get; }
		public OrderDraftItem Draft { get; }
		///<summary>Of a lab case: the day it is due, when what was said is a date or could be counted from the day it was said; null otherwise.</summary>
		public DateTime? DateDue { get; }
		///<summary>The day it was due, when that has passed.</summary>
		public DateTime? DateDuePassed { get; }
		///<summary>The day it was dictated, when that was before today; null for today.</summary>
		public DateTime? DateOther { get; }
		///<summary>Another line of its dictation was done before this one came into the list: it may be done already.</summary>
		public bool IsAddedBefore { get; }
		///<summary>What the draft asks, "" for nothing.</summary>
		public string Question { get; }

		///<summary>dateDue: counted from dateDictated, whenever that day is.</summary>
		public OrderItem(int id,long jobNum,OrderDraftItem orderDraftItem,DateTime? dateDue=null,string question="",DateTime? dateDictated=null,bool isAddedBefore=false) {
			Id=id;
			JobNum=jobNum;
			Draft=orderDraftItem;
			DateDue=dateDue<DateTime.Today ? null : dateDue;
			DateDuePassed=dateDue<DateTime.Today ? dateDue : null;
			DateOther=dateDictated?.Date<DateTime.Today ? dateDictated?.Date : null;
			IsAddedBefore=isAddedBefore;
			Question=question=="" ? orderDraftItem.Question : question;
		}

		///<summary>It fills a window of the program.</summary>
		public bool CanOpen {
			get {
				return Draft.Kind!=OrderKind.Unknown && Draft.Kind!=OrderKind.Prescription;
			}
		}

		///<summary>For the window's note or instructions: what to do, and when in the words said.</summary>
		public string GetNote() {
			if(Draft.When=="" || DateDue!=null || (DateOther==null && Draft.Text.Contains(Draft.When,StringComparison.OrdinalIgnoreCase))) {
				return Draft.Text;
			}
			string label=Draft.Kind==OrderKind.LabCase ? Lans.g("Dictation","Due") : Lans.g("Dictation","When");
			string when=DateDuePassed!=null ? DateDuePassed.Value.ToShortDateString() : Draft.When+(DateOther==null ? "" : " ("+Lans.g("Dictation","said on")+" "+DateOther.Value.ToShortDateString()+")");
			return Draft.Text+(Draft.Text=="" ? "" : "\r\n")+label+": "+when;
		}

		///<summary>With the due date in words: for instructions whose window has another one in its field.</summary>
		public string GetNoteWithDue() {
			return DateDue==null ? GetNote() : Draft.Text+(Draft.Text=="" ? "" : "\r\n")+Lans.g("Dictation","Due")+": "+DateDue.Value.ToShortDateString();
		}

		public override string ToString() {
			return nameof(OrderItem);
		}
	}

	///<summary>See the head of this file. Not thread safe: use it from the window's thread.</summary>
	public sealed class DictatedOrders:IChartLineSource {
		private readonly ToothNumberingNomenclature _numbering;
		private readonly Action<OrderItem> _actionOpen;
		private readonly List<OrderItem> _listItems=new List<OrderItem>();
		private readonly List<(long JobNum,int Id,string Text)> _listQuestions=new List<(long,int,string)>();
		///<summary>What was said and rests on no line.</summary>
		private readonly List<(long JobNum,int Id,string Text)> _listWords=new List<(long,int,string)>();
		private readonly List<long> _listJobNums=new List<long>();
		private readonly HashSet<long> _hashSetJobNumsDone=new HashSet<long>();
		private List<Procedure> _listProceduresPlanned=new List<Procedure>();
		private int _idLast;

		///<summary>actionOpen: opens the order's window; it calls SetDone when that was saved. Throws an ApplicationException to show.</summary>
		public DictatedOrders(long patNum,ToothNumberingNomenclature numbering,Action<OrderItem> actionOpen) {
			PatNum=patNum;
			_numbering=numbering;
			_actionOpen=actionOpen;
		}

		public long PatNum { get; }
		///<summary>A code and a provider as staff read them, from the program's caches.</summary>
		public Func<long,string> FuncProcCode { get; set; }=x => ProcedureCodes.GetStringProcCode(x,doThrowIfMissing:false);
		public Func<long,string> FuncProvider { get; set; }=x => Providers.GetAbbr(x);

		///<summary>Puts a draft at the end of the list; false when this dictation is in it already. isAddedBefore: a line of it was done before, as far as this computer knows; the list
		///knows it by itself of its own.</summary>
		public bool AddDraft(DictationListResult dictationListResult,CultureInfo cultureInfo,bool isAddedBefore=false) {
			if(_listJobNums.Contains(dictationListResult.JobNum)) {
				return false;
			}
			_listJobNums.Add(dictationListResult.JobNum);
			_listItems.AddRange(Create(dictationListResult,cultureInfo,ref _idLast,isAddedBefore || _hashSetJobNumsDone.Contains(dictationListResult.JobNum)));
			_listWords.AddRange(GetWordsLeft(dictationListResult).Select(x => (dictationListResult.JobNum,++_idLast,x)));
			if(dictationListResult.Target.Kind!=DictationPlaceKind.LabCase) {//a lab case has them on its line
				_listQuestions.AddRange(dictationListResult.Orders!.Questions.Select(x => (dictationListResult.JobNum,++_idLast,x)));
			}
			return true;
		}

		///<summary>What was said and rests on none of the draft's orders: the recording goes with them, so staff read it first.</summary>
		public static List<string> GetWordsLeft(DictationListResult dictationListResult) {
			string text=dictationListResult.TextTranscribed;
			return UnwrittenWords.GetUncovered(text,dictationListResult.Orders!.Items.SelectMany(x => x.Quotes).Select(x => (x.Start,x.Start+x.Length)))
				.ConvertAll(x => text.Substring(x.Start,x.Length));
		}

		///<summary>A draft's orders, for a list or for the window they fill.</summary>
		public static List<OrderItem> Create(DictationListResult dictationListResult,CultureInfo cultureInfo,ref int idLast,bool isAddedBefore=false) {
			OrderDraft orderDraft=dictationListResult.Orders??throw new ArgumentException("No orders.",nameof(dictationListResult));
			List<OrderItem> listItems=new List<OrderItem>();
			foreach(OrderDraftItem orderDraftItem in orderDraft.Items) {
				bool isLabCase=orderDraftItem.Kind==OrderKind.LabCase;
				DateTime? dateDue=isLabCase ? SpokenDueDate.Read(orderDraftItem.When,dictationListResult.DateDictated,cultureInfo) : null;
				listItems.Add(new OrderItem(++idLast,dictationListResult.JobNum,orderDraftItem,dateDue,isLabCase ? string.Join(" ",orderDraft.Questions) : "",
					dictationListResult.DateDictated,isAddedBefore));
			}
			return listItems;
		}

		///<summary>Its window was saved: the line is done.</summary>
		public void SetDone(OrderItem orderItem) {
			_listItems.Remove(orderItem);
			_hashSetJobNumsDone.Add(orderItem.JobNum);
			TakeAwayQuestions();
		}

		public bool Has(OrderItem orderItem) {
			return _listItems.Contains(orderItem);
		}

		///<summary>The patient's planned procedures an appointment step names: those with its codes that are planned in the active treatment plan and in no planned or scheduled
		///appointment yet; and when it names teeth or a quadrant, only those of these.</summary>
		public List<Procedure> GetProceduresFor(OrderItem orderItem) {
			TreatmentSaid treatmentSaid=TreatmentSaid.Read(orderItem.Draft.WordsQuoted,_numbering);
			if(treatmentSaid.Teeth.Count==0 && treatmentSaid.Areas.Count==0) {
				treatmentSaid=TreatmentSaid.Read(orderItem.Draft.Text,_numbering);//the draft's own words, where the dictation's name none
			}
			return _listProceduresPlanned.FindAll(x => orderItem.Draft.ListCodeNums.Contains(x.CodeNum) && IsOfPlaceSaid(x,treatmentSaid));
		}

		private static bool IsOfPlaceSaid(Procedure procedure,TreatmentSaid treatmentSaid) {
			List<string> listTeeth=ObservationItems.GetTeeth(procedure);
			if(listTeeth.Count>0 && treatmentSaid.Teeth.Count>0) {
				return listTeeth.Exists(x => treatmentSaid.Teeth.Contains(x));
			}
			return !string.IsNullOrEmpty(procedure.ToothNum) || !treatmentSaid.IsOtherArea(procedure.Surf??"");
		}

		private void TakeAwayQuestions() {
			_listQuestions.RemoveAll(x => !_listItems.Exists(y => y.JobNum==x.JobNum));
		}

		#region IChartLineSource
		public IReadOnlyList<IChartLine> ListLines {
			get {
				return _listItems.Select(x => (IChartLine)new OrderLine(this,x)).Concat(_listWords.Select(x => (IChartLine)new WordsLine(x.Text,
					"orderwords"+x.Id.ToString(CultureInfo.InvariantCulture),() => _listWords.RemoveAll(y => y.Id==x.Id)))).Concat(_listQuestions.Select(x => (IChartLine)new QuestionLine(x.Text,
					"orderquestion"+x.Id.ToString(CultureInfo.InvariantCulture),() => _listQuestions.RemoveAll(y => y.Id==x.Id)))).ToList();
			}
		}

		public bool HasPending {
			get {
				return _listItems.Count>0 || _listWords.Count>0;
			}
		}

		public IReadOnlyList<long> ListJobNums {
			get {
				return _listJobNums;
			}
		}

		///<summary>None of these lines is saved by Add to Chart.</summary>
		public ChartLinesSaved Save(long provNum,DateTime date) {
			return new ChartLinesSaved();
		}

		public void Clear() {
			_listItems.Clear();
			_listWords.Clear();
			_listQuestions.Clear();
			_listJobNums.Clear();
		}

		public List<long> TakeJobsDone() {
			List<long> listJobNums=_listJobNums.FindAll(x => !_listItems.Exists(y => y.JobNum==x) && !_listWords.Exists(y => y.JobNum==x));
			_listJobNums.RemoveAll(x => listJobNums.Contains(x));
			return listJobNums;
		}

		public void Refresh(PatientData patientData) {
			if(patientData.PatNum==PatNum) {
				_listProceduresPlanned=(patientData.ListProcedures??new List<Procedure>()).FindAll(x => x.ProcStatus==ProcStat.TP && x.AptNum==0 && x.PlannedAptNum==0);
			}
		}
		#endregion IChartLineSource

		#region Lines
		///<summary>What to look at of an order, whatever window it fills.</summary>
		public static List<string> GetMarkTexts(OrderItem orderItem) {
			OrderDraftItem orderDraftItem=orderItem.Draft;
			List<string> listMarks=new List<string>();
			if(orderDraftItem.Kind==OrderKind.Prescription) {
				listMarks.Add(Lans.g("Dictation","Prescriptions are not dictated: use New Rx"));
				return listMarks;
			}
			if(orderItem.Question!="") {
				listMarks.Add(orderItem.Question);
			}
			if(!orderDraftItem.IsVerified) {
				listMarks.Add(Lans.g("Dictation",DictationDraftTexts.NotFound));
			}
			foreach((OrderDraftFault fault,string text) in new[] {
				(OrderDraftFault.Kind,Lans.g("Dictation","The draft does not say what this is: enter it by hand")),
				(OrderDraftFault.Code,Lans.g("Dictation","The draft named a code that is not one of the practice's")),
				(OrderDraftFault.Provider,Lans.g("Dictation","The draft's provider is not one of the practice's")),
				(OrderDraftFault.Tooth,Lans.g("Dictation","The draft's tooth is not a tooth: check the instructions")),
				(OrderDraftFault.TextTooLong,Lans.g("Dictation","A text of the draft was too long and is cut")),
				(OrderDraftFault.Shape,Lans.g("Dictation","Something of the draft could not be read: check all of this line")),
				(OrderDraftFault.TakenOut,Lans.g("Dictation",DictationDraftTexts.TakenOut)) })
			{
				if((orderDraftItem.Faults&fault)!=0) {
					listMarks.Add(text);
				}
			}
			if(orderDraftItem.Kind==OrderKind.LabCase && orderDraftItem.When!="" && orderItem.DateDue==null) {
				listMarks.Add(orderItem.DateDuePassed==null ? Lans.g("Dictation","No date can be made of when it is due: enter it")
					: Lans.g("Dictation","The day it was due has passed")+": "+orderItem.DateDuePassed.Value.ToShortDateString());
			}
			if(orderItem.DateOther!=null && orderDraftItem.When!="") {
				listMarks.Add(Lans.g("Dictation","Dictated on")+" "+orderItem.DateOther.Value.ToShortDateString()+": "+Lans.g("Dictation","when it is to be counts from then"));
			}
			if(orderItem.IsAddedBefore) {
				listMarks.Add(Lans.g("Dictation","Another line of this dictation was done before: check that this one is not"));
			}
			return listMarks;
		}

		///<summary>Marks in one line, each a sentence.</summary>
		public static string GetMarksInOne(OrderItem orderItem) {
			return string.Join(" ",GetMarkTexts(orderItem).Select(x => x.TrimEnd().EndsWith("?",StringComparison.Ordinal) || x.TrimEnd().EndsWith(".",StringComparison.Ordinal) ? x : x+"."));
		}

		private List<string> GetMarks(OrderItem orderItem) {
			List<string> listMarks=GetMarkTexts(orderItem);
			OrderDraftItem orderDraftItem=orderItem.Draft;
			if(orderDraftItem.Kind==OrderKind.Appointment) {
				List<Procedure> listProcedures=GetProceduresFor(orderItem);
				foreach(long codeNum in orderDraftItem.ListCodeNums) {
					int count=listProcedures.Count(x => x.CodeNum==codeNum);
					string procCode=FuncProcCode(codeNum);
					if(count==0) {
						listMarks.Add(Lans.g("Dictation","Nothing planned and without an appointment has the code")+" "+procCode
							+(_listProceduresPlanned.Exists(x => x.CodeNum==codeNum) ? " "+Lans.g("Dictation","for the tooth that was named") : ""));
					}
					else if(count>1) {
						listMarks.Add(count.ToString(CultureInfo.CurrentCulture)+" "+Lans.g("Dictation","planned procedures have the code")+" "+procCode+": "
							+Lans.g("Dictation","check which belong to this appointment"));
					}
				}
			}
			return listMarks;
		}

		private string GetEffect(OrderItem orderItem) {
			OrderDraftItem orderDraftItem=orderItem.Draft;
			List<string> listParts=new List<string>();
			if(orderDraftItem.Kind==OrderKind.LabCase) {
				if(orderItem.DateDue!=null) {
					string date=orderItem.DateDue.Value.ToString("ddd",CultureInfo.CurrentCulture)+" "+orderItem.DateDue.Value.ToShortDateString();
					listParts.Add(Lans.g("Dictation","Due")+" "+date+(orderDraftItem.When.Any(char.IsLetter) ? " (\""+orderDraftItem.When+"\")" : ""));
				}
				else if(orderDraftItem.When!="") {
					listParts.Add(Lans.g("Dictation","Due")+": \""+orderDraftItem.When+"\"");
				}
				return string.Join(". ",listParts);
			}
			if(orderDraftItem.When!="") {
				listParts.Add(Lans.g("Dictation","When")+": \""+orderDraftItem.When+"\"");
			}
			if(orderDraftItem.Kind==OrderKind.Appointment) {
				List<Procedure> listProcedures=GetProceduresFor(orderItem);
				if(listProcedures.Count>0) {
					listParts.Add(Lans.g("Dictation","With")+" "+string.Join("; ",listProcedures.Select(x => (ObservationItems.GetPlaceText(x,_numbering)+" "
						+FuncProcCode(x.CodeNum)).Trim())));
				}
				if(orderDraftItem.ProvNum!=0) {
					listParts.Add(FuncProvider(orderDraftItem.ProvNum));
				}
			}
			return string.Join(". ",listParts);
		}

		private static string GetKindText(OrderKind orderKind) {
			switch(orderKind) {
				case OrderKind.Appointment: return Lans.g("Dictation","Appointment");
				case OrderKind.Task: return Lans.g("Dictation","Task");
				case OrderKind.Referral: return Lans.g("Dictation","Referral");
				case OrderKind.LabCase: return Lans.g("Dictation","Lab case");
				case OrderKind.Allergy: return Lans.g("Dictation","Allergy");
				case OrderKind.Medication: return Lans.g("Dictation","Medication");
				case OrderKind.Problem: return Lans.g("Dictation","Problem");
				case OrderKind.Prescription: return Lans.g("Dictation","Prescription");
				default: return Lans.g("Dictation","Not known");
			}
		}

		private sealed class OrderLine:ChartTextLine {
			private readonly DictatedOrders _dictatedOrders;
			private readonly OrderItem _orderItem;

			public OrderLine(DictatedOrders dictatedOrders,OrderItem orderItem) {
				_dictatedOrders=dictatedOrders;
				_orderItem=orderItem;
			}

			public override string Key {
				get {
					return "order"+_orderItem.Id.ToString(CultureInfo.InvariantCulture);
				}
			}

			public override string KindText {
				get {
					return GetKindText(_orderItem.Draft.Kind);
				}
			}

			public override ChartLineRole Role {
				get {
					return _orderItem.CanOpen ? ChartLineRole.Order : ChartLineRole.Words;
				}
			}

			public override string ToothNum {
				get {
					return _orderItem.Draft.ListTeeth.Count==1 ? _orderItem.Draft.ListTeeth[0] : "";
				}
			}

			public override string PlaceText {
				get {
					return string.Join(", ",_orderItem.Draft.ListTeeth.Select(x => Tooth.Display(x,_dictatedOrders._numbering)));
				}
			}

			public override string DescriptionText {
				get {
					return _orderItem.Draft.Kind==OrderKind.Prescription ? "" : _orderItem.Draft.Text.Replace("\r\n","; ",StringComparison.Ordinal);
				}
			}

			public override string WordsText {
				get {
					return _orderItem.Draft.WordsQuoted;
				}
			}

			public override IReadOnlyList<string> ListMarks {
				get {
					return _dictatedOrders.GetMarks(_orderItem);
				}
			}

			public override string EffectText {
				get {
					return _dictatedOrders.GetEffect(_orderItem);
				}
			}

			public override IReadOnlyList<ChartLineChoice> ListChoices {
				get {
					return !_orderItem.CanOpen ? Array.Empty<ChartLineChoice>()
						: new[] { new ChartLineChoice(Lans.g("Dictation","Open"),() => _dictatedOrders._actionOpen(_orderItem)) { IsMain=true } };
				}
			}

			public override void Remove() {
				_dictatedOrders._listItems.Remove(_orderItem);
				_dictatedOrders.TakeAwayQuestions();
			}
		}
		#endregion Lines
	}
}
