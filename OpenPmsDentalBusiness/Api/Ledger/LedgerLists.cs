// READS-PAYMENTS, piece P2 (docs/port-notes/READS-PAYMENTS.md, parts 5 and "The plan of the build"): the practice's lists of money through the OpenPMS API: the history of the recurring charges, the online
// payments, the CareCredit transactions and the entries for an invoice of a super family. The answers have facts; here they are made into the rows that the windows' own code works with from the database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using CodeBase;
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.Workflow;

namespace OpenPmsDentalBusiness.Api.Ledger {
	///<summary>A row of a list and its patient's name, which is null for a patient who is gone. Row has the columns that the list shows. Not a whole row: never saved as one.</summary>
	public sealed class LedgerListItem<T> where T:TableBase {
		public T Row { get; }
		public string? PatientName { get; }

		public LedgerListItem(T row,string? patientName) {
			Row=row;
			PatientName=patientName;
		}
	}

	///<summary>A CareCredit transaction with what its card company said, which the API has read out of the answer.</summary>
	public sealed class CareCreditListItem {
		///<summary>With the columns that the lists show; LastResponseStr is what the company said in words.</summary>
		public CareCreditWebResponse Row { get; set; }=new CareCreditWebResponse();
		public string PatientName { get; set; }="";
		public string Error { get; set; }="";
		public bool IsMerchantClosed { get; set; }
	}

	///<summary>The questions of the lists, and what their answers are made into. Everything that reads an answer runs off the window's thread, reads the pages after the first one and throws ApiException for
	///an answer that cannot be used.</summary>
	public static class LedgerLists {
		///<summary>More is no list that somebody works through; the API gives up to 1000 rows a page.</summary>
		private const int PAGES_MAX=50;

		#region Values
		internal static string ToDate(DateTime date) {
			return date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
		}

		///<summary>For a range that has to be given: an empty box is the first day there can be.</summary>
		private static string ToDateFrom(DateTime date) {
			return ToDate(date.Year<1880 ? new DateTime(1880,1,1) : date);
		}

		///<summary>"" for all that the user may see.</summary>
		private static string ToClinics(IEnumerable<long> listClinicNums) {
			return PrefC.HasClinicsEnabled ? string.Join(",",listClinicNums.Distinct().Select(ProcedureCalls.ToText)) : "";
		}

		private static DateTime FromDate(DateOnly? date) {
			return date?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue;
		}

		private static T Read<T>(JsonObject jsonObject,ApiOperation apiOperation) where T:class {
			try {
				return jsonObject.Deserialize<T>(ApiJson.Options)!;
			}
			catch(JsonException) {
				throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"a row");//the reason could quote a value
			}
		}

		private static TEnum ReadEnum<TEnum>(string text,ApiOperation apiOperation,string name) where TEnum:struct,Enum {
			return Enum.TryParse(text,out TEnum value) && Enum.IsDefined(value) ? value : throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,name);
		}

		///<summary>The rows of all pages, each once: a row that came in at the front meanwhile moves the others by one.</summary>
		///<param name="count">How many there are in all.</param>
		private static List<TRow> ReadPages<TList,TRow>(ApiListQuestion apiListQuestion,JsonObject jsonObject,ApiOperation apiOperation,Func<TList,List<TRow>> funcGetRows,Func<TList,int> funcGetCount,
			Func<TRow,long> funcGetKey) where TList:class
		{
			TList page=Read<TList>(jsonObject,apiOperation);
			List<TRow> listRows=funcGetRows(page).ToList();
			for(int i=1;funcGetRows(page).Count>0 && listRows.Count<funcGetCount(page);i++) {
				if(i>=PAGES_MAX) {
					throw new ApiException(apiOperation.OperationId,200,"invalid_answer","",Lans.g("ApiListWindow","There are too many rows to show. Fewer days show them."));
				}
				page=Read<TList>(LedgerCalls.Read<JsonObject>(apiOperation,null,apiListQuestion.MakeCall().Query!.Select(x => (x.Key,x.Value))
					.Append(("Offset",listRows.Count.ToString(CultureInfo.InvariantCulture))).ToArray()).Value!,apiOperation);
				listRows.AddRange(funcGetRows(page));
			}
			return listRows.DistinctBy(funcGetKey).ToList();
		}

		private static JsonObject ReadFirst(ApiListQuestion apiListQuestion,ApiOperation apiOperation) {
			return LedgerCalls.Read<JsonObject>(apiOperation,null,apiListQuestion.MakeCall().Query!.Select(x => (x.Key,x.Value)).ToArray()).Value!;
		}

		private static DataTable MakeTable(params (string name,Type type)[] arrayColumns) {
			DataTable table=new DataTable();
			foreach((string name,Type type) in arrayColumns) {
				table.Columns.Add(name,type);
			}
			return table;
		}
		#endregion Values

		#region Income transfers
		///<summary>Those of the family: payments without a type.</summary>
		public static ApiListQuestion AskTransfers(IReadOnlyCollection<long> listPatNums) {
			return new ApiListQuestion(ApiOperations.ListPayments,new (string,string?)[] { ("PatNums",string.Join(",",listPatNums.Distinct().Select(ProcedureCalls.ToText))),("PayType","0") },patNums:listPatNums);
		}

		public static List<Payment> ReadTransfers(ApiListQuestion apiListQuestion,JsonObject jsonObject) {
			ApiOperation apiOperation=ApiOperations.ListPayments;
			return ReadPages<JsonObject,Payment>(apiListQuestion,jsonObject,apiOperation,x => LedgerCalls.ToRows<Payment>(x["Items"],apiOperation),
				x => x["Next"]==null ? 0 : int.MaxValue,x => x.PayNum);//this list only says whether there are more
		}
		#endregion Income transfers

		#region Online Payments
		public static ApiListQuestion AskOnlinePayments(DateTime dateFrom,DateTime dateTo,IEnumerable<ProcessStat> listProcessStats,IEnumerable<CreditCardSource> listCreditCardSources) {
			return new ApiListQuestion(ApiOperations.ListOnlinePayments,new (string,string?)[] { ("DateFrom",ToDateFrom(dateFrom)),("DateTo",ToDateFrom(dateTo)),
				("ProcessStatuses",string.Join(",",listProcessStats)),("Sources",string.Join(",",listCreditCardSources)) },dateFrom,dateTo);
		}

		///<summary>By clinic, day and name, as the API lists them.</summary>
		public static List<LedgerListItem<Payment>> ReadOnlinePayments(ApiListQuestion apiListQuestion,JsonObject jsonObject) {
			ApiOperation apiOperation=ApiOperations.ListOnlinePayments;
			return ReadPages<OnlinePaymentList,OnlinePayment>(apiListQuestion,jsonObject,apiOperation,x => x.Items,x => x.Count,x => x.PayNum).Select(x =>
				new LedgerListItem<Payment>(new Payment { PayNum=x.PayNum,PatNum=x.PatNum,ClinicNum=x.ClinicNum??0,PayDate=FromDate(x.PayDate),PayAmt=(double)x.PayAmt,PayNote=x.PayNote,PayType=x.PayType??0,
						ProcessStatus=ReadEnum<ProcessStat>(x.ProcessStatus,apiOperation,nameof(x.ProcessStatus)) },
					x.PatientName==null ? null : Patients.GetNameLFnoPref(x.PatientName.LName,x.PatientName.FName,x.PatientName.MiddleI))).ToList();
		}
		#endregion Online Payments

		#region CareCredit Transactions
		///<param name="view">Approved, BatchScreens or BatchErrors.</param>
		public static ApiListQuestion AskCareCredit(string view,DateTime dateFrom,DateTime dateTo,IEnumerable<long> listClinicNums,long patNum,IEnumerable<CareCreditWebStatus>? listStatuses=null,
			bool isWithAcknowledged=false)
		{
			return new ApiListQuestion(ApiOperations.ListCareCreditResponses,new (string,string?)[] { ("View",view),("DateFrom",ToDateFrom(dateFrom)),("DateTo",ToDateFrom(dateTo)),("ClinicNums",ToClinics(listClinicNums)),
				("PatNum",patNum>0 ? ProcedureCalls.ToText(patNum) : ""),("Statuses",string.Join(",",listStatuses??Array.Empty<CareCreditWebStatus>())),("IncludeAcknowledged",isWithAcknowledged ? "true" : "") },
				dateFrom,dateTo);
		}

		public static List<CareCreditListItem> ReadCareCredit(ApiListQuestion apiListQuestion,JsonObject jsonObject) {
			ApiOperation apiOperation=ApiOperations.ListCareCreditResponses;
			return ReadPages<SystemCareCreditResponseList,SystemCareCreditResponseRow>(apiListQuestion,jsonObject,apiOperation,x => x.Items,x => x.TotalCount,x => x.CareCreditWebResponseNum).Select(x =>
				new CareCreditListItem {
					Row=new CareCreditWebResponse { CareCreditWebResponseNum=x.CareCreditWebResponseNum,PatNum=x.PatNum,PayNum=x.PayNum,ClinicNum=x.ClinicNum,Amount=(double)(x.Amount??0),RefNumber=x.RefNumber??"",
						MerchantNumber=x.MerchantNumber??"",LastResponseStr=x.ErrorDescription??"",ProcessingStatus=ReadEnum<CareCreditWebStatus>(x.ProcessingStatus,apiOperation,nameof(x.ProcessingStatus)),
						ServiceType=ReadEnum<CareCreditServiceType>(x.ServiceType,apiOperation,nameof(x.ServiceType)),TransType=ReadEnum<CareCreditTransType>(x.TransType,apiOperation,nameof(x.TransType)),
						DateTimeEntry=PracticeClock.FromApi(x.DateTimeEntry),DateTimePending=PracticeClock.FromApi(x.DateTimePending),DateTimeCompleted=PracticeClock.FromApi(x.DateTimeCompleted),
						DateTimeExpired=PracticeClock.FromApi(x.DateTimeExpired),DateTimeLastError=PracticeClock.FromApi(x.DateTimeLastError) },
					PatientName=x.PatientName==null ? "" : Patients.GetNameLF(x.PatientName.LName,x.PatientName.FName,x.PatientName.Preferred,x.PatientName.MiddleI),
					Error=x.ErrorDescription??"",IsMerchantClosed=x.IsMerchantClosed }).ToList();
		}
		#endregion CareCredit Transactions

		#region Card Transactions
		///<summary>The patient portal's payments as XWebResponses.GetApprovedTransactions has them, for All of Card Transactions, and the day and the amount of the payment that each is on. No token: Alias is empty. Waits for the answer.</summary>
		public static DataTable ReadPortalPayments(CardListFilter cardListFilter) {
			ApiOperation apiOperation=ApiOperations.ListPortalPayments;
			ApiListQuestion apiListQuestion=new ApiListQuestion(apiOperation,new (string,string?)[] { ("DateFrom",ToDateFrom(cardListFilter.DateFrom)),("DateTo",ToDateFrom(cardListFilter.DateTo)),
				("PatNum",cardListFilter.PatNum>0 ? ProcedureCalls.ToText(cardListFilter.PatNum) : ""),("ClinicNums",ToClinics(cardListFilter.ListClinicNums??new List<long>())) });
			DataTable table=MakeTable(("Patient",typeof(string)),("DateTUpdate",typeof(DateTime)),("TransactionID",typeof(string)),("MaskedAcctNum",typeof(string)),("ExpDate",typeof(string)),("Amount",typeof(double)),
				("PaymentNum",typeof(long)),("TransactionStatus",typeof(string)),("doesPaymentExist",typeof(int)),("Clinic",typeof(string)),("PatNum",typeof(long)),("ResponseNum",typeof(long)),("Alias",typeof(string)),
				("isXWeb",typeof(int)),("PayDate",typeof(DateTime)),("PayAmt",typeof(double)),("ClinicNum",typeof(long)));
			foreach(PortalPayment portalPayment in ReadPages<PortalPaymentList,PortalPayment>(apiListQuestion,ReadFirst(apiListQuestion,apiOperation),apiOperation,x => x.Items,x => x.Count,x => x.Number*2+(x.Processor=="XWeb" ? 1 : 0))) {
				bool isXWeb=portalPayment.Processor=="XWeb";
				table.Rows.Add(portalPayment.PatientName.LName+", "+portalPayment.PatientName.FName,PracticeClock.FromApi(portalPayment.DateTime),portalPayment.TransactionID,portalPayment.CardNumberMasked??(isXWeb ? "" : "CC Not Saved"),
					portalPayment.CardExpiration?.ToString("MM/yy",CultureInfo.InvariantCulture)??"",(double)portalPayment.Amount,portalPayment.PayNum??0,
					isXWeb ? ((int)GetXWebStatus(portalPayment)).ToString(CultureInfo.InvariantCulture) : portalPayment.Type=="Void" ? "VOID" : portalPayment.Type=="Return" ? "RETURN" : portalPayment.CanVoid ? "SALE" : "",
					portalPayment.PaymentExists ? 1 : 0,portalPayment.ClinicNum>0 ? Clinics.GetAbbr(portalPayment.ClinicNum.Value) : "Unassigned",portalPayment.PatNum,portalPayment.Number,"",isXWeb ? 1 : 0,
					FromDate(portalPayment.PayDate),(double)(portalPayment.PayAmt??0),portalPayment.ClinicNum??0);
			}
			return table;
		}

		private static XWebTransactionStatus GetXWebStatus(PortalPayment portalPayment) {
			if(portalPayment.IsDeclined) {
				return XWebTransactionStatus.HpfExpired;
			}
			switch(portalPayment.Type) {
				case "Void":
					return XWebTransactionStatus.DtgPaymentVoided;
				case "Return":
					return XWebTransactionStatus.DtgPaymentReturned;
				default:
					return portalPayment.IsPartial ? XWebTransactionStatus.HpfCompletePaymentApprovedPartial : XWebTransactionStatus.HpfCompletePaymentApproved;
			}
		}
		#endregion Card Transactions

		#region X-Charge Reconcile
		///<summary>One part of listXChargeDifferences: Rows, Payments, RowsWithoutPayment, PaymentsWithoutRow or Batches. Waits for the answer.</summary>
		public static XChargeDifferences ReadXCharge(string part,DateTime dateFrom,DateTime dateTo) {
			return LedgerCalls.Read<XChargeDifferences>(ApiOperations.ListXChargeDifferences,null,("DateFrom",ToDateFrom(dateFrom)),("DateTo",ToDateFrom(dateTo)),("Parts",part)).Value!;
		}

		///<summary>The columns of the reports of X-Charge's rows.</summary>
		public static DataTable MakeXChargeRows(List<XChargeRow>? listXChargeRows) {
			DataTable table=MakeTable(("TransactionDateTime",typeof(DateTime)),("TransType",typeof(string)),("ClerkID",typeof(string)),("ItemNum",typeof(string)),("PatNum",typeof(long)),("CreditCardNum",typeof(string)),
				("Expiration",typeof(string)),("Result",typeof(string)),("Amount",typeof(double)));
			foreach(XChargeRow xChargeRow in listXChargeRows??new List<XChargeRow>()) {
				table.Rows.Add(PracticeClock.FromApi(xChargeRow.TransactionDateTime),xChargeRow.TransType,xChargeRow.ClerkID,xChargeRow.ItemNum,xChargeRow.PatNum??0,xChargeRow.CreditCardNum,xChargeRow.Expiration,
					xChargeRow.Result,(double)xChargeRow.Amount);
			}
			return table;
		}

		///<summary>The columns of the reports of payments; with isCounted, the first is the number of the row.</summary>
		public static DataTable MakeXChargePayments(List<XChargePayment>? listXChargePayments,List<PatientNames> listPatientNames,bool isCounted) {
			DataTable table=MakeTable(("PatNum",typeof(long)),("LName",typeof(string)),("FName",typeof(string)),("DateEntry",typeof(DateTime)),("PayDate",typeof(DateTime)),("PayNote",typeof(string)),("PayAmt",typeof(double)));
			Dictionary<long,PatientNames> dictNames=listPatientNames.GroupBy(x => x.PatNum).ToDictionary(x => x.Key,x => x.First());
			foreach(XChargePayment xChargePayment in listXChargePayments??new List<XChargePayment>()) {
				PatientNames? patientNames=dictNames.GetValueOrDefault(xChargePayment.PatNum);
				table.Rows.Add(xChargePayment.PatNum,patientNames?.LName??"",patientNames?.FName??"",FromDate(xChargePayment.DateEntry),FromDate(xChargePayment.PayDate),xChargePayment.PayNote,(double)xChargePayment.PayAmt);
			}
			if(isCounted) {
				table.Columns.Add("Count",typeof(long)).SetOrdinal(0);
				for(int i=0;i<table.Rows.Count;i++) {
					table.Rows[i]["Count"]=i+1;
				}
			}
			return table;
		}
		#endregion X-Charge Reconcile

		#region Invoice of a super family
		///<summary>As Patients.GetSuperFamProcAdjustsPPCharges, newest first. Waits for the answer.</summary>
		public static DataTable ReadInvoiceChoices(long superFamily) {
			ApiOperation apiOperation=ApiOperations.ListInvoiceChoices;
			ApiListQuestion apiListQuestion=new ApiListQuestion(apiOperation,new (string,string?)[] { ("SuperFamily",ProcedureCalls.ToText(superFamily)) });
			Dictionary<long,string> dictNames=new Dictionary<long,string>();
			List<InvoiceChoice> listInvoiceChoices=ReadPages<InvoiceChoiceList,InvoiceChoice>(apiListQuestion,ReadFirst(apiListQuestion,apiOperation),apiOperation,x => {
					x.Patients.ForEach(y => dictNames[y.PatNum]=y.LName+", "+y.FName);
					return x.Items;
				},x => x.TotalCount,x => GetInvoiceKey(x,apiOperation)*4+(x.Type=="Procedure" ? 0 : x.Type=="Adjustment" ? 1 : 2));
			DataTable table=MakeTable(("PriKey",typeof(string)),("Date",typeof(DateTime)),("PatNum",typeof(string)),("Prov",typeof(string)),("Amount",typeof(double)),("Code",typeof(string)),("Tooth",typeof(string)),
				("AdjType",typeof(string)),("ChargeType",typeof(string)),("PatName",typeof(string)));
			foreach(InvoiceChoice invoiceChoice in listInvoiceChoices) {
				table.Rows.Add(ProcedureCalls.ToText(GetInvoiceKey(invoiceChoice,apiOperation)),FromDate(invoiceChoice.Date),ProcedureCalls.ToText(invoiceChoice.PatNum),
					ProcedureCalls.ToText(invoiceChoice.ProvNum??0),(double)invoiceChoice.Amount,invoiceChoice.CodeNum==null ? "" : ProcedureCalls.ToText(invoiceChoice.CodeNum.Value),
					invoiceChoice.ToothNum??"",invoiceChoice.Type=="Adjustment" ? ProcedureCalls.ToText(invoiceChoice.AdjType??0) : "",
					invoiceChoice.Type=="PayPlanCharge" ? ((int)PayPlanChargeType.Debit).ToString(CultureInfo.InvariantCulture) : "",dictNames.GetValueOrDefault(invoiceChoice.PatNum,""));
			}
			return table;
		}

		private static long GetInvoiceKey(InvoiceChoice invoiceChoice,ApiOperation apiOperation) {
			return (invoiceChoice.Type=="Procedure" ? invoiceChoice.ProcNum : invoiceChoice.Type=="Adjustment" ? invoiceChoice.AdjNum : invoiceChoice.Type=="PayPlanCharge" ? invoiceChoice.PayPlanChargeNum : null)
				??throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,nameof(invoiceChoice.Type));
		}
		#endregion Invoice of a super family
	}
}
