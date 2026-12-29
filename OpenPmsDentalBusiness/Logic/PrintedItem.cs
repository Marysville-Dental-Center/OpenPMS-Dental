// What was printed, for its line in the audit trail (docs/port-notes/PRINT-LOG.md): a kind and the record's number, from which the one table here makes the sentence for the
// database and the body for the OpenPMS API (logPrinting), which writes the same sentence.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;

namespace OpenPmsDentalBusiness {
	///<summary>Which sentence it is: the names of logPrinting's Kind.</summary>
	public enum PrintedKind {
		Claim,
		MultipleClaims,
		CdaClaimForm,
		CcdDefaultForm,
		CcdEob,
		CcdDentaideForm,
		CcdClaimAcknowledgement,
		CcdEmployerCertifiedForm,
		CcdPredeterminationAcknowledgement,
		CcdPredeterminationEob,
		CcdEligibility,
		BenefitRequest,
		EtransMessage,
		EraProcedure,
		Image,
		ImagePdf,
		Mount,
		AmendmentFile,
		TreatPlan,
		SignedTreatPlan,
		Statement,
		PerioChart,
		Sheet,
		ProgressNotes,
		OrthoChart,
		GraphicalPerioChart,
		MedicationList,
		MedicalInformation,
		HospitalDayReport,
		AppointmentCard,
		LetterMerge,
		PayPlanCredits,
		PayPlanProduction,
		Receipt,
		GlobalPaymentsV1Receipt,
		GlobalPaymentsV2Receipt,
		XChargeReceipt,
		PayConnectReceipt,
		PaySimpleReceipt,
		TimeCard,
		AccountHistory,
		Check,
		SupplyOrder,
		ClaimForm,
		SheetBatch,
		DayView,
		Report,
		CustomReport,
		AppointmentConflicts,
		AsapList,
		AuditTrail,
		BillingList,
		BirthdayPostcards,
		BlankClaim,
		Certifications,
		ClaimHistory,
		CollectionsExcluded,
		CollectionsSent,
		CollectionsUnsent,
		ConfirmationLabels,
		ConfirmationList,
		ConfirmationPostcards,
		DatabaseMaintenance,
		EhrMeasures,
		EhrPatientList,
		EhrPatientList2014,
		Eob,
		Equipment,
		IncompleteProcNotes,
		InsPayPlansPastDue,
		InsPlanFees,
		LabCases,
		LaserLabels,
		MaintenanceBoard,
		MaintenanceHistory,
		OutstandingInsClaims,
		PatientsSharingEmail,
		PlannedTracker,
		PrintScreen,
		ReactivationLabels,
		ReactivationList,
		ReactivationPostcards,
		RecallLabels,
		RecallList,
		RecallPostcards,
		Reconcile,
		RecurringCharges,
		ReferredProcedures,
		ServiceDateView,
		StaffSchedule,
		SuppliesNeeded,
		SupplyList,
		SupplyUsage,
		TimeCardGrid,
		TimeCards,
		TreatmentFinderLabels,
		TreatmentFinderList,
		UnfinalizedInsPayments,
		UnscheduledList,
	}

	///<summary>What a caller hands to PrinterL with its pages. Its words come from here only, never from the caller. Immutable.</summary>
	public sealed class PrintedItem {
		///<summary>Null for what the API has no kind for (NotInApi).</summary>
		public PrintedKind? Kind { get; private set; }
		///<summary>The patient whose line it is, 0 for none.</summary>
		public long PatNum { get; private set; }
		///<summary>The record's number, 0 for a kind without one and for something that is not stored.</summary>
		public long Num { get; private set; }
		///<summary>The day in the sentence, MinValue for none.</summary>
		public DateTime Date { get; private set; }
		///<summary>What the record is called in the sentence. Never a patient's name, nor a file's.</summary>
		public string Name { get; private set; }="";
		///<summary>For a sheet that is not stored: the number of the practice's own layout, 0 for a built-in one.</summary>
		public long SheetDefNum { get; private set; }
		///<summary>For Report: its name in the API's listReportDefinitions.</summary>
		public string Report { get; private set; }="";
		///<summary>Shown in a viewer that can print by itself, so that the program does not learn whether it was printed.</summary>
		public bool IsPreviewed { get; private set; }

		private PrintedItem() {
		}

		#region Make
		///<summary>A list or a window's content, without a patient.</summary>
		public static PrintedItem Of(PrintedKind printedKind) {
			return new PrintedItem { Kind=printedKind };
		}

		public static PrintedItem OfPatient(PrintedKind printedKind,long patNum) {
			return new PrintedItem { Kind=printedKind,PatNum=patNum };
		}

		///<summary>patNum: the record's patient; the API knows it by the record. date and name: what the sentence says of the record.</summary>
		public static PrintedItem OfRecord(PrintedKind printedKind,long num,long patNum=0,DateTime date=default,string? name=null,bool isPreviewed=false) {
			return new PrintedItem { Kind=printedKind,Num=num,PatNum=patNum,Date=date,Name=name??"",IsPreviewed=isPreviewed };
		}

		public static PrintedItem OfClaim(PrintedKind printedKind,Claim claim) {
			return OfRecord(printedKind,claim.ClaimNum,claim.PatNum,claim.DateService);
		}

		public static PrintedItem OfSheet(Sheet sheet) {
			return new PrintedItem { Kind=PrintedKind.Sheet,Num=sheet.SheetNum,PatNum=sheet.PatNum,Date=sheet.DateTimeSheet,Name=sheet.Description??"",SheetDefNum=sheet.SheetDefNum };
		}

		public static PrintedItem OfDay(DateTime date) {
			return new PrintedItem { Kind=PrintedKind.DayView,Date=date };
		}

		///<summary>title: the report's name as its window has it. One that the API doesn't have (PrintedReports) is sent with this name.</summary>
		public static PrintedItem OfReport(string? title) {
			string report=PrintedReports.GetReport(title??"");
			return new PrintedItem { Kind=report=="" ? PrintedKind.CustomReport : PrintedKind.Report,Report=report,Name=title??"" };
		}

		public static PrintedItem OfImage(PrintedKind printedKind,Document document,bool isPreviewed=false) {
			return OfRecord(printedKind,document.DocNum,document.PatNum,document.DateCreated,document.Description,isPreviewed);
		}

		///<summary>What the API has no kind for: the result of a query. The line is written into the database as before; through the API there is none.</summary>
		public static PrintedItem NotInApi(string words) {
			return new PrintedItem { Name=words };
		}
		#endregion Make

		#region Words and body
		///<summary>The sentence of the line, in English like the API's.</summary>
		public string GetWords() {
			if(Kind==null) {
				return Name;
			}
			string printed=IsPreviewed ? "previewed" : "printed";
			IEnumerable<string> words=GetRule(Kind.Value).Words.Split(' ').Select(x => {
				switch(x) {
					case "{name}":
						return Name.Trim();
					case "{from}":
						return HasDate() ? "from "+Date.ToShortDateString() : "";
					case "{date}":
						return Date.ToShortDateString();
					default:
						return x.Replace("{printed}",printed).Replace("{Printed}",char.ToUpperInvariant(printed[0])+printed.Substring(1));
				}
			});
			return string.Join(" ",words.Where(x => x!=""));
		}

		private bool HasDate() {
			return Date.Year>=1880;
		}

		///<summary>The body of logPrinting: only the members that the kind takes, as another one is refused. Null when the API has no kind for it. Throws InvalidOperationException
		///when the number or the patient that the kind needs is missing.</summary>
		public JsonObject? ToBody() {
			if(Kind==null) {
				return null;
			}
			Rule rule=GetRule(Kind.Value);
			JsonObject jsonObject=new JsonObject { ["Kind"]=Kind.Value.ToString(),["Action"]=IsPreviewed ? "Previewed" : "Printed" };
			if(rule.TakesPatNum || (Kind==PrintedKind.Sheet && Num==0 && PatNum!=0)) {
				jsonObject["PatNum"]=CheckNum(PatNum,"PatNum");
			}
			if(rule.MemberNum!="" && Num!=0) {
				jsonObject[rule.MemberNum]=Num;
				return jsonObject;
			}
			switch(Kind.Value) {
				case PrintedKind.Sheet:
					jsonObject["Date"]=ToText(Date);
					if(SheetDefNum!=0) {
						jsonObject["SheetDefNum"]=SheetDefNum;
					}
					else {
						jsonObject["Name"]=GetNameSent();
					}
					return jsonObject;
				case PrintedKind.DayView:
					jsonObject["Date"]=ToText(Date);
					return jsonObject;
				case PrintedKind.ClaimForm:
				case PrintedKind.SheetBatch:
				case PrintedKind.CustomReport:
					jsonObject["Name"]=GetNameSent();
					return jsonObject;
				case PrintedKind.Report:
					jsonObject["Report"]=Report;
					return jsonObject;
				case PrintedKind.EraProcedure://the payer's row belongs to no procedure
					return jsonObject;
			}
			if(rule.MemberNum!="") {
				CheckNum(Num,rule.MemberNum);
			}
			return jsonObject;
		}

		///<summary>As the API takes it: 1 to 255 characters.</summary>
		private string GetNameSent() {
			string name=Name.Trim();
			if(name=="") {
				throw new InvalidOperationException(Kind+" has no Name.");
			}
			return name.Length>255 ? name.Substring(0,255) : name;
		}

		private long CheckNum(long num,string member) {
			if(num<=0) {
				throw new InvalidOperationException(Kind+" has no "+member+".");
			}
			return num;
		}

		private static string ToText(DateTime date) {
			return date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
		}
		#endregion Words and body

		#region The table
		private sealed class Rule {
			public readonly string MemberNum;
			public readonly bool TakesPatNum;
			public readonly string Words;

			public Rule(string memberNum,bool takesPatNum,string words) {
				MemberNum=memberNum;
				TakesPatNum=takesPatNum;
				Words=words;
			}
		}

		private static Rule GetRule(PrintedKind printedKind) {
			return _dictRules[printedKind];
		}

		///<summary>For each kind: the member of the record's number (blank for none), whether PatNum is sent with it, and its words.</summary>
		private static readonly IReadOnlyDictionary<PrintedKind,Rule> _dictRules=new Dictionary<PrintedKind,Rule> {
			[PrintedKind.Claim]=new Rule("ClaimNum",false,"Claim {from} {printed}"),
			[PrintedKind.MultipleClaims]=new Rule("ClaimNum",false,"Multiple claims {printed}"),
			[PrintedKind.CdaClaimForm]=new Rule("ClaimNum",false,"CDA claim form {printed}"),
			[PrintedKind.CcdDefaultForm]=new Rule("EtransNum",false,"Default form {printed}"),
			[PrintedKind.CcdEob]=new Rule("EtransNum",false,"EOB form {printed}"),
			[PrintedKind.CcdDentaideForm]=new Rule("EtransNum",false,"Dentaide form {printed}"),
			[PrintedKind.CcdClaimAcknowledgement]=new Rule("EtransNum",false,"Claim acknowledgement form {printed}"),
			[PrintedKind.CcdEmployerCertifiedForm]=new Rule("EtransNum",false,"Employer certified form {printed}"),
			[PrintedKind.CcdPredeterminationAcknowledgement]=new Rule("EtransNum",false,"Predetermination acknowledgement form {printed}"),
			[PrintedKind.CcdPredeterminationEob]=new Rule("EtransNum",false,"Predetermination EOB form {printed}"),
			[PrintedKind.CcdEligibility]=new Rule("EtransNum",false,"Eligibility form {printed}"),
			[PrintedKind.BenefitRequest]=new Rule("EtransNum",false,"Electronic benefit request {from} {printed}"),
			[PrintedKind.EtransMessage]=new Rule("EtransNum",false,"Etrans message text {from} {printed}"),
			[PrintedKind.EraProcedure]=new Rule("ProcNum",false,"{Printed} 835 Procedure {name}"),
			[PrintedKind.Image]=new Rule("DocNum",false,"Patient image {name} {from} {printed}"),
			[PrintedKind.ImagePdf]=new Rule("DocNum",false,"Patient PDF {name} {from} {printed}"),
			[PrintedKind.Mount]=new Rule("MountNum",false,"Patient mount {name} {from} {printed}"),
			[PrintedKind.AmendmentFile]=new Rule("EhrAmendmentNum",false,"Patient image {name} {from} {printed}"),
			[PrintedKind.TreatPlan]=new Rule("TreatPlanNum",false,"Treatment plan {name} {from} {printed}"),
			[PrintedKind.SignedTreatPlan]=new Rule("TreatPlanNum",false,"Signed treatment plan {from} {printed}"),
			[PrintedKind.Statement]=new Rule("StatementNum",false,"Statement {from} {printed}"),
			[PrintedKind.PerioChart]=new Rule("PerioExamNum",false,"Perio chart {from} {printed}"),
			[PrintedKind.Sheet]=new Rule("SheetNum",false,"{name} sheet {from} {printed}"),
			[PrintedKind.ProgressNotes]=new Rule("",true,"Progress notes {printed}"),
			[PrintedKind.OrthoChart]=new Rule("",true,"Ortho chart {printed}"),
			[PrintedKind.GraphicalPerioChart]=new Rule("",true,"Graphical perio chart {printed}"),
			[PrintedKind.MedicationList]=new Rule("",true,"Medications {printed}"),
			[PrintedKind.MedicalInformation]=new Rule("",true,"Medications information {printed}"),
			[PrintedKind.HospitalDayReport]=new Rule("",true,"Day report for hospital {printed}"),
			[PrintedKind.AppointmentCard]=new Rule("",true,"Appointment reminder postcard {printed}"),
			[PrintedKind.LetterMerge]=new Rule("LetterMergeNum",true,"Letter merge {name} {printed}"),
			[PrintedKind.PayPlanCredits]=new Rule("",true,"Payment plan credits {printed}"),
			[PrintedKind.PayPlanProduction]=new Rule("",true,"Attached PayPlan Production {printed}"),
			[PrintedKind.Receipt]=new Rule("",true,"Receipt {printed}"),
			[PrintedKind.GlobalPaymentsV1Receipt]=new Rule("",true,"Global Payments V1 receipt {printed}"),
			[PrintedKind.GlobalPaymentsV2Receipt]=new Rule("",true,"Global Payments V2 receipt {printed}"),
			[PrintedKind.XChargeReceipt]=new Rule("",true,"X-Charge receipt {printed}"),
			[PrintedKind.PayConnectReceipt]=new Rule("",true,"PayConnect receipt {printed}"),
			[PrintedKind.PaySimpleReceipt]=new Rule("",true,"PaySimple receipt {printed}"),
			[PrintedKind.TimeCard]=new Rule("EmployeeNum",false,"Time card for {name} {printed}"),
			[PrintedKind.AccountHistory]=new Rule("AccountNum",false,"Accounting transaction history for {name} {printed}"),
			[PrintedKind.Check]=new Rule("JournalEntryNum",false,"Check {name} sheet {from} {printed}"),
			[PrintedKind.SupplyOrder]=new Rule("SupplyOrderNum",false,"Supplies order {from} {printed}"),
			[PrintedKind.ClaimForm]=new Rule("ClaimFormNum",false,"Claim form {name} {printed}"),
			[PrintedKind.SheetBatch]=new Rule("SheetDefNum",false,"Batch of {name} {printed}"),
			[PrintedKind.DayView]=new Rule("",false,"Daily appointment view for {date} {printed}"),
			[PrintedKind.Report]=new Rule("",false,"Report {printed} {name}"),
			[PrintedKind.CustomReport]=new Rule("",false,"Report {printed} {name}"),
			[PrintedKind.AppointmentConflicts]=new Rule("",false,"Operatory Merge - conflict appointment List {printed}."),
			[PrintedKind.AsapList]=new Rule("",false,"ASAP list {printed}"),
			[PrintedKind.AuditTrail]=new Rule("",false,"Audit trail {printed}"),
			[PrintedKind.BillingList]=new Rule("",false,"Billing list {printed}"),
			[PrintedKind.BirthdayPostcards]=new Rule("",false,"Birthday report postcards {printed}"),
			[PrintedKind.BlankClaim]=new Rule("",false,"Blank claim {printed}"),
			[PrintedKind.Certifications]=new Rule("",false,"Certifications {printed}"),
			[PrintedKind.ClaimHistory]=new Rule("",false,"Claim history list {printed}"),
			[PrintedKind.CollectionsExcluded]=new Rule("",false,"TSI collections Excluded {printed}"),
			[PrintedKind.CollectionsSent]=new Rule("",false,"TSI collections sent {printed}"),
			[PrintedKind.CollectionsUnsent]=new Rule("",false,"TSI collections unsent {printed}"),
			[PrintedKind.ConfirmationLabels]=new Rule("",false,"Confirmation list labels {printed}"),
			[PrintedKind.ConfirmationList]=new Rule("",false,"Confirmation list {printed}"),
			[PrintedKind.ConfirmationPostcards]=new Rule("",false,"Confirmation list postcards {printed}"),
			[PrintedKind.DatabaseMaintenance]=new Rule("",false,"Database Maintenance log {printed}"),
			[PrintedKind.EhrMeasures]=new Rule("",false,"Meaningful Use measures {printed}"),
			[PrintedKind.EhrPatientList]=new Rule("",false,"Patient List {Printed}"),
			[PrintedKind.EhrPatientList2014]=new Rule("",false,"{Printed} patient list from EHR"),
			[PrintedKind.Eob]=new Rule("",false,"EOB {printed}"),
			[PrintedKind.Equipment]=new Rule("",false,"Equipment list {printed}"),
			[PrintedKind.IncompleteProcNotes]=new Rule("",false,"Incomplete Procedure Notes report {printed}"),
			[PrintedKind.InsPayPlansPastDue]=new Rule("",false,"Past due insurance payment plans report {printed}"),
			[PrintedKind.InsPlanFees]=new Rule("",false,"Check Insurance Plan Fees list {printed}"),
			[PrintedKind.LabCases]=new Rule("",false,"Lab case list {printed}"),
			[PrintedKind.LaserLabels]=new Rule("",false,"Laser labels {printed}"),
			[PrintedKind.MaintenanceBoard]=new Rule("",false,"Maintenance board {printed}"),
			[PrintedKind.MaintenanceHistory]=new Rule("",false,"Maintenance history {printed}"),
			[PrintedKind.OutstandingInsClaims]=new Rule("",false,"Outstanding insurance report {printed}"),
			[PrintedKind.PatientsSharingEmail]=new Rule("",false,"Patients sharing an e-mail address {printed}"),
			[PrintedKind.PlannedTracker]=new Rule("",false,"Planned appointment tracker list {printed}"),
			[PrintedKind.PrintScreen]=new Rule("",false,"Print screen {printed}"),
			[PrintedKind.ReactivationLabels]=new Rule("",false,"Reactivation list labels {printed}"),
			[PrintedKind.ReactivationList]=new Rule("",false,"Reactivation list {printed}"),
			[PrintedKind.ReactivationPostcards]=new Rule("",false,"Reactivation list postcards {printed}"),
			[PrintedKind.RecallLabels]=new Rule("",false,"Recall list labels {printed}"),
			[PrintedKind.RecallList]=new Rule("",false,"Recall list {printed}"),
			[PrintedKind.RecallPostcards]=new Rule("",false,"Recall list postcards {printed}"),
			[PrintedKind.Reconcile]=new Rule("",false,"Reconcile list {printed}"),
			[PrintedKind.RecurringCharges]=new Rule("",false,"CreditCard recurring charges list {printed}"),
			[PrintedKind.ReferredProcedures]=new Rule("",false,"Referred procedure tracking list {printed}"),
			[PrintedKind.ServiceDateView]=new Rule("",false,"Service date view {printed}"),
			[PrintedKind.StaffSchedule]=new Rule("",false,"Staff schedule {printed}"),
			[PrintedKind.SuppliesNeeded]=new Rule("",false,"Supplies needed list {printed}"),
			[PrintedKind.SupplyList]=new Rule("",false,"Supplies list {printed}"),
			[PrintedKind.SupplyUsage]=new Rule("",false,"Supply usage report {printed}"),
			[PrintedKind.TimeCardGrid]=new Rule("",false,"{Printed} employee time card grid."),
			[PrintedKind.TimeCards]=new Rule("",false,"Employee time cards {printed}"),
			[PrintedKind.TreatmentFinderLabels]=new Rule("",false,"Treatment finder labels {printed}"),
			[PrintedKind.TreatmentFinderList]=new Rule("",false,"Treatment finder list {printed}"),
			[PrintedKind.UnfinalizedInsPayments]=new Rule("",false,"Unfinalized Payment report {printed}"),
			[PrintedKind.UnscheduledList]=new Rule("",false,"Unscheduled appointment list {printed}"),
		};
		#endregion The table
	}
}
