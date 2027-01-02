// READS-DEPOSITS, part 2 (docs/port-notes/READS-DEPOSITS.md, sections 5 and 9): the list of ERAs (getEraList) and the ERAs that were posted automatically (getEraAutoProcessedReport) through the
// OpenPMS API, as the rows that the two windows show of the database. Two sums of the report are the program's: what was estimated less what was paid.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using CodeBase;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.Rows;
using DbEtrans=OpenPmsDentalBusiness.Etrans;
using DbEtrans835=OpenPmsDentalBusiness.Etrans835;
using DbEtrans835Attach=OpenPmsDentalBusiness.Etrans835Attach;

namespace OpenPmsDentalBusiness.Api.ClaimsArea {
	///<summary>What a window's filters ask. The dates are always there.</summary>
	public sealed class EraListFilter {
		public DateTime DateFrom;
		public DateTime DateTo;
		///<summary>None: every status.</summary>
		public List<X835Status> ListStatuses=new List<X835Status>();
		public string CarrierName="";
		public string TransRefNum="";
		///<summary>Null: no limit.</summary>
		public decimal? AmountFrom;
		public decimal? AmountTo;
		public string ControlId="";
		///<summary>Null: all that the user may see: the API knows which those are.</summary>
		public List<long>? ListClinicNums;
		public bool IsAutomatableOnly;
		///<summary>The list only, and only with EnteredShort.IsServed: the finalized ones with a claim on which less stands than its ERAs pay. ListStatuses is not asked with it.</summary>
		public bool IsEnteredShortOnly;
		///<summary>The report only. None: all that were posted automatically.</summary>
		public List<X835AutoProcessed> ListAutoProcessed=new List<X835AutoProcessed>();
		public bool HasAcknowledged;
		public bool HasPreauths=true;
		public bool HasZeroPayments=true;
	}

	///<summary>Two are equal when they ask the same.</summary>
	public sealed class EraListQuestion:IApiScreenAsked,IEquatable<EraListQuestion> {
		private static readonly DateTime _dateFirst=new DateTime(1880,1,1);
		private readonly KeyValuePair<string,string>[] _arrayParameters;
		public ApiOperation Operation { get; }
		public bool IsReport => Operation==ApiOperations.GetEraAutoProcessedReport;
		public bool IsEnteredShortOnly { get; }
		///<summary>For the older ones alone: those before this day. Year 1 for the first question.</summary>
		public DateTime DateBefore { get; }
		private volatile bool _isOpening;
		///<summary>The window is opened with it: the API enters that in the Audit Trail before it answers (for the report only when ReportOpenings.IsTold). False once an answer has come: what is asked again
		///opens nothing.</summary>
		public bool IsOpening {
			get => _isOpening;
			set => _isOpening=value;
		}

		private EraListQuestion(ApiOperation apiOperation,KeyValuePair<string,string>[] arrayParameters,DateTime dateBefore) {
			Operation=apiOperation;
			_arrayParameters=arrayParameters;
			DateBefore=dateBefore;
			IsEnteredShortOnly=arrayParameters.Any(x => x.Key=="EnteredShortOnly");
		}

		public static EraListQuestion Of(EraListFilter eraListFilter,bool isReport) {
			List<KeyValuePair<string,string>> listParameters=new List<KeyValuePair<string,string>>();
			void Add(string name,string value) {
				if(value!="") {
					listParameters.Add(KeyValuePair.Create(name,value));
				}
			}
			Add("DateFrom",AppointmentCalls.ToDate(eraListFilter.DateFrom<_dateFirst ? _dateFirst : eraListFilter.DateFrom));
			Add("DateTo",AppointmentCalls.ToDate(eraListFilter.DateTo));
			bool isEnteredShortOnly=eraListFilter.IsEnteredShortOnly && !isReport;
			Add("Status",isEnteredShortOnly ? "" : string.Join(",",eraListFilter.ListStatuses.Distinct().OrderBy(x => x).Select(x => EraNames.Status.GetName((long)x))));
			Add("CarrierName",ToText(eraListFilter.CarrierName,255));
			Add("TransRefNum",ToText(eraListFilter.TransRefNum,60));
			Add("AmountFrom",ToAmount(eraListFilter.AmountFrom));
			Add("AmountTo",ToAmount(eraListFilter.AmountTo));
			Add("ClinicNums",eraListFilter.ListClinicNums==null ? "" : DepositReads.ToText(eraListFilter.ListClinicNums.Distinct().OrderBy(x => x)));
			Add("AutomatableOnly",eraListFilter.IsAutomatableOnly ? "true" : "");
			if(isReport) {
				Add("AutoProcessed",string.Join(",",eraListFilter.ListAutoProcessed.Distinct().OrderBy(x => x).Select(x => EraNames.AutoProcessed.GetName((long)x))));
				Add("Acknowledged",eraListFilter.HasAcknowledged ? "true" : "");
				Add("Preauths",eraListFilter.HasPreauths ? "" : "false");
				Add("ZeroPayments",eraListFilter.HasZeroPayments ? "" : "false");
			}
			else {
				Add("ControlId",ToText(eraListFilter.ControlId,60));
				Add("EnteredShortOnly",isEnteredShortOnly ? "true" : "");
			}
			return new EraListQuestion(isReport ? ApiOperations.GetEraAutoProcessedReport : ApiOperations.GetEraList,listParameters.ToArray(),DateTime.MinValue);
		}

		///<summary>As much of it as the operation takes; what is stored is not longer.</summary>
		private static string ToText(string text,int length) {
			text=text.Trim();
			return text.Length>length ? text.Substring(0,length) : text;
		}

		private static string ToAmount(decimal? amount) {
			return amount==null ? "" : amount.Value.ToString("0.####",CultureInfo.InvariantCulture);
		}

		public EraListQuestion MakeForOlder(DateTime dateBefore) {
			return new EraListQuestion(Operation,_arrayParameters.Where(x => x.Key!="ItemsBefore").Append(KeyValuePair.Create("ItemsBefore",AppointmentCalls.ToDate(dateBefore))).ToArray(),dateBefore);
		}

		public ApiCall MakeCall() {
			return new ApiCall(Operation) { Query=IsOpening ? _arrayParameters.Append(KeyValuePair.Create(ReportsArea.ReportOpenings.Parameter,"true")).ToArray() : _arrayParameters };
		}

		public ApiNamedScreen? ToNamed() {
			return ApiNamedScreen.Of(new ApiCall(Operation) { Query=_arrayParameters },typeof(JsonObject));
		}

		public ApiScreenScope ToScope() {
			return InsurancePaymentReads.MakeScope(_arrayParameters);
		}

		public bool Equals(EraListQuestion? other) {
			return other!=null && Operation==other.Operation && _arrayParameters.SequenceEqual(other._arrayParameters);
		}

		public override bool Equals(object? obj) {
			return Equals(obj as EraListQuestion);
		}

		public override int GetHashCode() {
			HashCode hashCode=new HashCode();
			hashCode.Add(Operation.OperationId);
			foreach(KeyValuePair<string,string> parameter in _arrayParameters) {
				hashCode.Add(parameter);
			}
			return hashCode.ToHashCode();
		}
	}

	///<summary>The names of the specification for what is stored by its number. A name that this build does not know is None.</summary>
	internal static class EraNames {
		public static readonly ApiRowEnum Status=MakeEnum<X835Status>();
		public static readonly ApiRowEnum AutoProcessed=MakeEnum<X835AutoProcessed>();

		private static ApiRowEnum MakeEnum<T>() where T:struct,Enum {
			return new ApiRowEnum(typeof(T).Name,Enum.GetValues<T>().Select(x => (Enum.GetName(x)!,Convert.ToInt64(x,CultureInfo.InvariantCulture))).ToArray());
		}
	}

	///<summary>An answer, made off the window's thread; afterwards only one thread uses it.</summary>
	public sealed class EraListRows:InsurancePaymentAnswer,IApiPagedData<EraListQuestion> {
		private DateTime _dateNext;
		public EraListQuestion Question { get; }
		///<summary>The oldest first. Each list has one entry for each ERA, in the same order; ListAttached has one for each clinic of an ERA's matched claims.</summary>
		public EraData Data { get; private set; }
		///<summary>Of the question with IsEnteredShortOnly: a row for each claim, the ERA that came last at the end, as in Data.</summary>
		public List<EraShortRow> ListShort { get; }=new List<EraShortRow>();
		///<summary>Null for the other questions.</summary>
		public EraShortSums? SumsShort { get; private set; }

		///<summary>Throws ApiException when something is missing or cannot be read.</summary>
		public EraListRows(EraListQuestion eraListQuestion,JsonObject jsonObject):base(eraListQuestion.Operation) {
			Question=eraListQuestion;
			Data=ReadItems(jsonObject);
			_dateNext=ReadNextOlder(jsonObject,eraListQuestion.DateBefore);
		}

		private EraData ReadItems(JsonObject jsonObject) {
			EraData eraData=new EraData();
			if(Question.IsReport) {
				foreach(EraAutoProcessedReportItemsItem item in ReadFacts<List<EraAutoProcessedReportItemsItem>>(Need(jsonObject,"Items"),"Items")) {
					Add(eraData,item.EtransNum,item.Etrans835Num,item.DateTimeTrans,item.Note,item.PatientName,item.PayerName,item.Status,item.InsPaidIfKnown,item.UnknownAmounts,item.PaymentMethodCode,
						item.ControlId,item.TransRefNum,item.AutoProcessed,item.IsApproved,item.ClinicNums);
					eraData.ListSums.Add(new EraDataSums { InsPayEst=(double)item.Sums.InsPayEst,InsPayAmt=(double)item.Sums.InsPayAmt,WriteOffEst=(double)item.Sums.WriteOffEst,
						WriteOff=(double)item.Sums.WriteOff });
				}
				return eraData;
			}
			List<EraListItem> listItems=ReadFacts<List<EraListItem>>(Need(jsonObject,"Items"),"Items");
			EraListDataEnteredShort? eraListDataEnteredShort=null;
			if(Question.IsEnteredShortOnly) {
				eraListDataEnteredShort=ReadFacts<EraListDataEnteredShort>(Need(jsonObject,"EnteredShort"),"EnteredShort");
				listItems.Reverse();//these come with the newest first
			}
			else if(TypedPayments.IsServed()) {
				eraData.DictionaryOnNoClaim=new Dictionary<long,string>();
			}
			List<EraShortRow> listShort=new List<EraShortRow>();
			foreach(EraListItem item in listItems) {
				if(eraData.DictionaryOnNoClaim!=null && item.EtransNum!=null) {
					eraData.DictionaryOnNoClaim[item.EtransNum.Value]=GetTextOnNoClaim(item);
				}
				Add(eraData,item.EtransNum,item.Etrans835Num,item.DateTimeTrans,item.Note,item.PatientName,item.PayerName,item.Status,item.InsPaidIfKnown,item.UnknownAmounts,item.PaymentMethodCode,
					item.ControlId,item.TransRefNum,item.AutoProcessed,item.IsApproved,item.ClinicNums);
				if(eraListDataEnteredShort!=null) {
					DbEtrans etrans=eraData.ListEtrans[eraData.ListEtrans.Count-1];
					listShort.AddRange((item.EnteredShort??throw MakeInvalid("EnteredShort")).Select(x => new EraShortRow(etrans,item.PayerName??"",x)));
				}
			}
			if(eraListDataEnteredShort!=null) {
				ListShort.InsertRange(0,listShort);//what is read later is older
				(SumsShort??=new EraShortSums()).Add(eraListDataEnteredShort);
			}
			return eraData;
		}

		///<summary>Never 0 for an amount that is not known.</summary>
		private static string GetTextOnNoClaim(EraListItem item) {
			if(item.Finished!=null) {
				return Lans.g("TableEtrans835s","Finished");
			}
			decimal? amount=item.NotEnteredPaidIfKnown;
			return amount==null ? Lans.g("TableEtrans835s","open the ERA") : amount.Value==0 ? "" : amount.Value.ToString("F");
		}

		private void Add(EraData eraData,long? etransNum,long? etrans835Num,DateTimeOffset dateTimeTrans,string note,string? patientName,string? payerName,string? status,decimal? insPaid,
			List<string> listUnknownAmounts,string? paymentMethodCode,string? controlId,string? transRefNum,string? autoProcessed,bool? isApproved,List<long> listClinicNums)
		{
			long etransNumKnown=etransNum??throw MakeInvalid("EtransNum");
			eraData.ListEtrans.Add(new DbEtrans { EtransNum=etransNumKnown,Etype=EtransType.ERA_835,DateTimeTrans=PracticeClock.FromApi(dateTimeTrans),Note=note });
			eraData.ListEtrans835s.Add(new DbEtrans835 { Etrans835Num=etrans835Num??0,EtransNum=etransNumKnown,PatientName=patientName??"",PayerName=payerName??"",
				Status=(X835Status)(EraNames.Status.GetValue(status??"")??0),InsPaid=(double)(insPaid??0),PaymentMethodCode=paymentMethodCode??"",ControlId=controlId??"",TransRefNum=transRefNum??"",
				AutoProcessed=(X835AutoProcessed)(EraNames.AutoProcessed.GetValue(autoProcessed??"")??0),IsApproved=isApproved??false });
			if(insPaid==null && listUnknownAmounts.Contains("InsPaid")) {
				eraData.HashSetInsPaidNotRead.Add(etransNumKnown);
			}
			eraData.ListAttached.AddRange(listClinicNums.Distinct().Select(x => new DbEtrans835Attach { EtransNum=etransNumKnown,ClinicNum=x }));
		}

		public bool IsOlderLeft => _dateNext.Year>1;

		public EraListQuestion MakeQuestionForOlder() {
			return Question.MakeForOlder(_dateNext);
		}

		public void AddOlder(EraListQuestion questionOlder,JsonObject jsonObject) {
			DateTime dateNext=ReadNextOlder(jsonObject,questionOlder.DateBefore);
			EraData eraData=ReadItems(jsonObject);
			eraData.ListEtrans.AddRange(Data.ListEtrans);
			eraData.ListEtrans835s.AddRange(Data.ListEtrans835s);
			eraData.ListAttached.AddRange(Data.ListAttached);
			eraData.ListSums.AddRange(Data.ListSums);
			eraData.HashSetInsPaidNotRead.UnionWith(Data.HashSetInsPaidNotRead);
			foreach(KeyValuePair<long,string> keyValuePair in Data.DictionaryOnNoClaim??new Dictionary<long,string>()) {
				(eraData.DictionaryOnNoClaim??=new Dictionary<long,string>())[keyValuePair.Key]=keyValuePair.Value;
			}
			Data=eraData;
			_dateNext=dateNext;
		}
	}
}
