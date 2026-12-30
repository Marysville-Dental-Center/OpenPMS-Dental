// READS-G10: the lists that staff work through (docs/port-notes/READS-RECALLS.md): the Billing List and a statement, the Recall List with its reminders and reactivations, the A/R Manager, the Patient Status
// Setter, the receivers of postcards and the patients to export.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDentalBusiness.Api.PatientLists;
using OpenPmsDentalBusiness.Api.RecallsArea;
using OpenPmsDentalBusiness.Api.StatementsArea;
using DbStatement=OpenPmsDentalBusiness.Statement;

namespace ApiTrialTests.Reads {
	public static class PatientListReads {
		public const string BILLING="Billing List";
		public const string STATEMENT="Edit Statement";
		public const string RECALLS="Recall List";
		public const string UNDO="Recall List, how many entries Undo takes away";
		public const string RECEIVABLES="A/R Manager";
		public const string STATUS="Patient Status Setter";
		public const string MAILING="Receivers of postcards";
		public const string EXPORT="Patients to export";
		///<summary>As the program stores that a statement has no last date.</summary>
		private static readonly DateTime _dateNoEnd=new DateTime(2200,1,1);

		public static IEnumerable<ReadTrial> Get() {
			yield return new ReadTrial(BILLING) { Operations=new[] { ApiOperations.GetBillingList },Rights=new[] { EnumPermType.Billing },Cases=GetBillingCases };
			yield return new ReadTrial("Billing List, the statements chosen") { Covers=new[] { "Statements.GetStatements" },Operations=new[] { ApiOperations.GetBillingList },Rights=new[] { EnumPermType.Billing },Cases=GetChosenCases };
			yield return new ReadTrial(STATEMENT) { Operations=new[] { ApiOperations.GetStatementEdit },Rights=new[] { EnumPermType.AccountModule,EnumPermType.Billing },Cases=GetStatementCases };
			yield return new ReadTrial(RECALLS) { Operations=new[] { ApiOperations.ListRecallList },Rights=new[] { EnumPermType.AppointmentsModule },Cases=GetRecallCases };
			yield return new ReadTrial("Recall List, reminders") { Operations=new[] { ApiOperations.ListRecallReminders },Rights=new[] { EnumPermType.AppointmentsModule },Cases=GetReminderCases };
			yield return new ReadTrial("Recall List, reactivations") { Operations=new[] { ApiOperations.ListReactivationList },Rights=new[] { EnumPermType.AppointmentsModule },Cases=GetReactivationCases };
			yield return new ReadTrial(UNDO) { Operations=new[] { ApiOperations.GetRecallUndoCount },Rights=new[] { EnumPermType.SecurityAdmin },
				Cases=x => x.GetDates("SELECT DATE(CommDateTime) FROM commlog GROUP BY DATE(CommDateTime) ORDER BY COUNT(*) DESC,1 LIMIT 3").Append(x.Now.Date).Where(y => y.Year>1880).Distinct()
					.Select(y => new ReadCase(ToDay(y),() => Commlogs.GetRecallUndoCount(y),() => RecallListReads.GetUndoCount(y))) };
			yield return new ReadTrial(RECEIVABLES) { Operations=new[] { ApiOperations.ListReceivableAccounts },Rights=new[] { EnumPermType.Billing },Cases=GetReceivableCases };
			yield return new ReadTrial(STATUS) { Operations=new[] { ApiOperations.ListPatientsForStatus },Rights=new[] { EnumPermType.SecurityAdmin },Cases=GetStatusCases };
			yield return new ReadTrial(MAILING) { Operations=new[] { ApiOperations.ListPatientsForMailing },Rights=new[] { EnumPermType.Advertising },Cases=GetMailingCases };
			yield return new ReadTrial(EXPORT) { Operations=new[] { ApiOperations.ListPatientsForExport },Cases=GetExportCases };
		}

		private static string ToDay(DateTime date) {
			return date.Year<1880 ? "" : date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
		}

		private static string DescribeClinic(long clinicNum) {
			return clinicNum<0 ? "all clinics" : "ClinicNum "+clinicNum;
		}

		///<summary>The box's "All" (-1), what has no clinic where the user may choose it, and the first clinic.</summary>
		private static IEnumerable<long> GetClinicsOfBox(ReadData readData) {
			return new long[] { -1 }.Concat(readData.GetClinicNums().Where(x => x>0).Take(1)).Concat(PrefC.HasClinicsEnabled ? new long[] { 0 } : Array.Empty<long>());
		}

		private static long? ToChoice(long clinicNum) {
			return clinicNum<0 ? (long?)null : clinicNum;
		}

		private static DataTable MakeTable(params string[] arrayColumns) {
			DataTable table=new DataTable(ReadResult.NAME);
			arrayColumns.ToList().ForEach(x => table.Columns.Add(x,typeof(object)));
			return table;
		}

		///<summary>These columns of a table, as texts. A number below 0 is no clinic, as 0 is, and an empty one neither.</summary>
		private static DataTable Copy(DataTable table,params string[] arrayColumns) {
			DataTable tableCopy=MakeTable(arrayColumns);
			foreach(DataRow dataRow in table.Rows) {
				tableCopy.Rows.Add(arrayColumns.Select(x => {
					object value=dataRow[x];
					if(x=="ClinicNum" || x=="SiteNum") {
						return Math.Max(0,PIn.Long(value.ToString()));
					}
					return value is DBNull ? "" : value is DateTime dateTime ? ToDay(dateTime) : value is string ? value : (object)(ReadResult.ToText(value)??"");
				}).ToArray());
			}
			return tableCopy;
		}

		#region Statements
		private static IEnumerable<ReadCase> GetBillingCases(ReadData readData) {
			ReadCase Make(bool isSent,int orderBy,DateTime dateFrom,DateTime dateTo,long clinicNum) {
				List<long> listClinicNums=AppointmentWindowReads.GetClinicNumsShown(readData.User,clinicNum)??new List<long>();
				return new ReadCase((isSent ? "sent" : "not sent")+(orderBy==0 ? ", by billing type" : ", by name")+(dateFrom.Year<1880 ? "" : ", "+ToDay(dateFrom)+" to "+ToDay(dateTo))+", "+DescribeClinic(clinicNum),
					() => ShowBilling(Statements.GetBilling(isSent,orderBy,dateFrom,dateTo,listClinicNums)),
					() => ShowBilling(BillingReads.ReadBilling(AppointmentWindowReads.Ask(BillingReads.AskBilling(isSent,orderBy,dateFrom,dateTo,listClinicNums))))) { Rules=new ReadRules { Keys={ [ReadResult.NAME]="StatementNum" } } };
			}
			DateTime dateMost=readData.GetDates("SELECT DateSent FROM statement WHERE IsSent=1 AND DateSent>'1880-01-01' GROUP BY DateSent ORDER BY COUNT(*) DESC,1 LIMIT 1").DefaultIfEmpty(readData.Now.Date).First();
			foreach(long clinicNum in GetClinicsOfBox(readData)) {
				foreach(int orderBy in new[] { 0,1 }) {
					yield return Make(false,orderBy,DateTime.MinValue,_dateNoEnd,clinicNum);
					yield return Make(true,orderBy,dateMost.AddMonths(-1),dateMost.AddMonths(1),clinicNum);
				}
			}
		}

		private static DataTable ShowBilling(DataTable table) {
			DataTable tableShown=Copy(table,table.Columns.Cast<DataColumn>().Select(x => x.ColumnName).ToArray());
			foreach(DataRow dataRow in tableShown.Rows.Cast<DataRow>().Where(x => (x["name"].ToString()??"")=="")) {
				dataRow["lastStatement"]="";//of a patient who is gone: the program looks for it by the patient, the service by the number (READS-G10, section D)
			}
			return tableShown;
		}

		private static List<long> GetStatementNums(ReadData readData) {
			return readData.GetNums("SELECT statement.StatementNum FROM statement INNER JOIN patient ON patient.PatNum=statement.PatNum WHERE IsSent=0 ORDER BY StatementNum DESC LIMIT 6")
				.Concat(readData.GetNums("SELECT MAX(statement.StatementNum) FROM statement INNER JOIN patient ON patient.PatNum=statement.PatNum WHERE IsSent=1 GROUP BY Mode_,StatementType,IsReceipt,IsInvoice ORDER BY 1 LIMIT 12"))
				.Distinct().ToList();
		}

		private static IEnumerable<ReadCase> GetChosenCases(ReadData readData) {
			List<long> listStatementNums=GetStatementNums(readData);
			if(readData.User.ClinicIsRestricted) {//what is chosen stands in the user's own Billing List
				string clinicNums=string.Join(",",readData.GetClinicNums().Append(0).Distinct());
				listStatementNums=listStatementNums.Intersect(readData.GetNums("SELECT StatementNum FROM statement INNER JOIN patient ON patient.PatNum=statement.PatNum WHERE patient.ClinicNum IN ("+clinicNums+")")).ToList();
			}
			if(listStatementNums.Count>0) {
				yield return new ReadCase(listStatementNums.Count+" statements",() => ShowStatements(Statements.GetStatements(listStatementNums),isWithInvoice:false),
					() => ShowStatements(BillingReads.GetChosen(listStatementNums),isWithInvoice:false)) { Rules=new ReadRules { Keys={ [ReadResult.NAME]="StatementNum" },TablesWithoutOrder=new[] { ReadResult.NAME } } };//each is found by its number
			}
		}

		private static IEnumerable<ReadCase> GetStatementCases(ReadData readData) {
			return GetStatementNums(readData).Select(x => new ReadCase("StatementNum "+x,() => {
				DbStatement statement=Statements.GetStatement(x);
				Patient patient=Patients.GetPat(statement.PatNum);
				return ShowStatement(statement,patient,Patients.GetPat(patient.Guarantor),statement.DocNum);
			},() => {
				StatementEditAnswer statementEditAnswer=BillingReads.GetStatementEdit(x)!;
				return ShowStatement(statementEditAnswer.Statement,statementEditAnswer.Patient,statementEditAnswer.Guarantor,statementEditAnswer.DocNum);
			}));
		}

		private static DataSet ShowStatement(DbStatement statement,Patient? patient,Patient? patientGuarantor,long docNum) {
			DataSet dataSet=new DataSet();
			DataTable table=ShowStatements(new List<DbStatement> { statement },isWithInvoice:true);
			table.TableName="Statement";
			dataSet.Tables.Add(table);
			table=MakeTable("PatNum","LName","FName","MiddleI","Preferred","Email","BillingType","Guarantor","HasSuperBilling","DocNum");
			table.TableName="Beside";
			table.Rows.Add(patient?.PatNum,patient?.LName,patient?.FName,patient?.MiddleI,patient?.Preferred,patient?.Email,patient?.BillingType,patientGuarantor?.PatNum,patientGuarantor?.HasSuperBilling,docNum);
			dataSet.Tables.Add(table);
			return dataSet;
		}

		private static DataTable ShowStatements(List<DbStatement> listStatements,bool isWithInvoice) {
			DataTable table=MakeTable("StatementNum","PatNum","SuperFamily","IsSent","Mode","DateSent","StatementType","LimitedCustomFamily","DateRangeFrom","DateRangeTo","HidePayment","Intermingled","IsReceipt",
				"IsServiceDateView","Note","NoteBold","ShowTransSinceBalZero","SinglePatient","IsInvoice");
			foreach(DbStatement statement in listStatements) {
				table.Rows.Add(statement.StatementNum,statement.PatNum,statement.SuperFamily,statement.IsSent,statement.Mode_,ToDay(statement.DateSent),statement.StatementType,statement.LimitedCustomFamily,
					ToDay(statement.DateRangeFrom),ToDay(statement.DateRangeTo.Year<1880 ? _dateNoEnd : statement.DateRangeTo),statement.HidePayment,statement.Intermingled,statement.IsReceipt,statement.IsServiceDateView,
					statement.Note??"",statement.NoteBold??"",statement.ShowTransSinceBalZero,statement.SinglePatient,isWithInvoice && statement.IsInvoice);
			}
			return table;
		}
		#endregion Statements

		#region The Recall List
		private static IEnumerable<ReadCase> GetRecallCases(ReadData readData) {
			//As the window's box of types has them
			string recallTypesShown=PrefC.GetString(PrefName.RecallTypesShowingInList);
			List<OpenPmsDentalBusiness.RecallType> listRecallTypes=string.IsNullOrEmpty(recallTypesShown) ? RecallTypes.GetDeepCopy() : RecallTypes.GetWhere(x => recallTypesShown.Split(',').Contains(x.RecallTypeNum.ToString()));
			ReadCase Make(string name,Action<RecallListFilter>? action=null,List<OpenPmsDentalBusiness.RecallType>? listChosen=null) {
				RecallListFilter filter=new RecallListFilter { DateFrom=DateTime.MinValue,DateTo=DateTime.MaxValue };
				action?.Invoke(filter);
				if(listChosen!=null) {
					filter.RecallTypeNums=listChosen.Select(x => x.RecallTypeNum).ToList();
				}
				string order=filter.Sort==RecallListSort.DueDate ? "DateDue" : filter.Sort==RecallListSort.BillingType ? "billingType,DateDue" : "LName,FName";
				return new ReadCase(name+", "+DescribeClinic(filter.ClinicNum??-1)+", by "+filter.Sort+(filter.DoGroupFamilies ? ", grouped by family" : ""),
					() => Recalls.GetRecallList(filter.DateFrom,filter.DateTo,filter.DoGroupFamilies,filter.ProvNum,Clinics.GetClinicNumsLimit(readData.User,filter.ClinicNum??-1),filter.SiteNum,filter.Sort,filter.ShowReminders,
						PrefC.GetLong(PrefName.RecallMaxNumberReminders),doShowReminded:filter.DoShowReminded,listRecallTypes:listChosen??listRecallTypes),
					() => AppointmentLists.ReadRecalls(AppointmentWindowReads.Ask(RecallListQuestions.AskRecalls(filter)),filter.DoGroupFamilies)) {
					Rules=new ReadRules { Keys={ [ReadResult.NAME]="RecallNum" },OrderColumns={ [ReadResult.NAME]=filter.DoGroupFamilies ? "maxDateDue,Guarantor,DateDue" : order } } };
			}
			DateTime today=readData.Now.Date;
			foreach(long clinicNum in GetClinicsOfBox(readData)) {
				yield return Make("everything due",x => { x.ClinicNum=ToChoice(clinicNum); x.DateTo=today; });
				yield return Make("everything due",x => { x.ClinicNum=ToChoice(clinicNum); x.DateTo=today; x.DoGroupFamilies=true; });
			}
			foreach(RecallListSort recallListSort in new[] { RecallListSort.Alphabetical,RecallListSort.BillingType }) {
				yield return Make("the next two months",x => { x.DateFrom=today; x.DateTo=today.AddMonths(2); x.Sort=recallListSort; });
			}
			yield return Make("without a day, also who was reminded lately",x => x.DoShowReminded=true);
			yield return Make("no reminder yet",x => { x.DateTo=today; x.ShowReminders=RecallListShowNumberReminders.Zero; });
			foreach(long provNum in readData.GetNums("SELECT patient.PriProv FROM recall INNER JOIN patient ON patient.PatNum=recall.PatNum WHERE patient.PriProv>0 GROUP BY patient.PriProv ORDER BY COUNT(*) DESC,patient.PriProv LIMIT 1")) {
				yield return Make("ProvNum "+provNum,x => { x.DateTo=today; x.ProvNum=provNum; });
			}
			if(listRecallTypes.Count>0) {
				yield return Make("RecallTypeNum "+listRecallTypes[0].RecallTypeNum,x => x.DateTo=today,listRecallTypes.Take(1).ToList());
			}
		}

		private static IEnumerable<ReadCase> GetReminderCases(ReadData readData) {
			DateTime date=readData.GetDates("SELECT DATE(CommDateTime) FROM commlog WHERE CommType IN (SELECT DefNum FROM definition WHERE Category="+(int)DefCat.CommLogTypes+" AND ItemValue='RECALL') "
				+"GROUP BY DATE(CommDateTime) ORDER BY COUNT(*) DESC,1 LIMIT 1").DefaultIfEmpty(readData.Now.Date).First();
			foreach(long clinicNum in GetClinicsOfBox(readData)) {
				List<long> listClinicNums=AppointmentWindowReads.GetClinicNumsShown(readData.User,clinicNum)??new List<long>();
				foreach((DateTime from,DateTime to) period in new[] { (date.AddDays(-15),date.AddDays(15)),(DateTime.MinValue,DateTime.MaxValue) }) {
					yield return new ReadCase((period.from.Year<1880 ? "every day" : ToDay(period.from)+" to "+ToDay(period.to))+", "+DescribeClinic(clinicNum),
						() => ShowReminders(Recalls.GetRecentRecalls(period.from,period.to,listClinicNums)),
						() => ShowReminders(RecallListReads.ReadReminders(AppointmentWindowReads.Ask(RecallListQuestions.AskReminders(period.from,period.to,listClinicNums))))) {
						Rules=new ReadRules { OrderColumns={ [ReadResult.NAME]="DateSent" } } };
				}
			}
		}

		private static DataTable ShowReminders(List<Recalls.RecallRecent> listRecallRecents) {
			DataTable table=MakeTable("DateSent","PatNum","PatientName","Age","ReminderType","DueDate","RecallType","RecallStatus");
			listRecallRecents.ForEach(x => table.Rows.Add(x.DateSent.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture),x.PatNum,x.PatientName,x.Age,x.ReminderType,ToDay(x.DueDate),x.RecallType??"",x.RecallStatus??""));
			return table;
		}

		private static IEnumerable<ReadCase> GetReactivationCases(ReadData readData) {
			ReadCase Make(string name,Action<ReactivationListFilter>? action=null) {
				ReactivationListFilter filter=new ReactivationListFilter { DateSince=readData.Now.Date };
				action?.Invoke(filter);
				string order=filter.Sort switch { ReactivationListSort.Alphabetical => "LName,FName",ReactivationListSort.BillingType => "BillingType,DateLastContacted",ReactivationListSort.LastContacted => "DateLastContacted",_ => "DateLastProc" };
				return new ReadCase(name+", "+DescribeClinic(filter.ClinicNum??-1)+", by "+filter.Sort+(filter.DoGroupFamilies ? ", grouped by family" : ""),
					() => ShowReactivations(Reactivations.GetReactivationList(filter.DateSince,filter.DateStop,filter.DoGroupFamilies,filter.DoShowDoNotContact,filter.IsInactiveIncluded,filter.ProvNum,
						Clinics.GetClinicNumsLimit(readData.User,filter.ClinicNum??-1),filter.SiteNum,filter.BillingType,filter.Sort,filter.ShowContacts)),
					() => ShowReactivations(RecallListReads.ReadReactivations(AppointmentWindowReads.Ask(RecallListQuestions.AskReactivations(filter,PrefC.GetInt(PrefName.ReactivationCountContactMax))),filter.DoGroupFamilies))) {
					Rules=new ReadRules { Keys={ [ReadResult.NAME]="PatNum" },OrderColumns={ [ReadResult.NAME]=filter.DoGroupFamilies && filter.Sort==ReactivationListSort.Alphabetical ? "GuarLName,GuarFName" : order } } };
			}
			foreach(long clinicNum in GetClinicsOfBox(readData)) {
				yield return Make("everybody",x => x.ClinicNum=ToChoice(clinicNum));
				yield return Make("everybody",x => { x.ClinicNum=ToChoice(clinicNum); x.DoGroupFamilies=true; });
			}
			foreach(ReactivationListSort reactivationListSort in Enum.GetValues<ReactivationListSort>()) {
				yield return Make("last seen from three years ago to one, with inactive ones",x => { x.DateStop=readData.Now.Date.AddYears(-3); x.DateSince=readData.Now.Date.AddYears(-1); x.IsInactiveIncluded=true; x.Sort=reactivationListSort; });
			}
			yield return Make("never contacted, also who wants none",x => { x.ShowContacts=RecallListShowNumberReminders.Zero; x.DoShowDoNotContact=true; });
		}

		///<summary>The columns that both ways have. Without the practice's type of log entry for it, the program has no table at all.</summary>
		private static DataTable ShowReactivations(DataTable table) {
			string[] arrayColumns=new[] { "PatNum","LName","FName","MiddleI","Preferred","Guarantor","PatStatus","Age","PriProv","BillingType","ClinicNum","SiteNum","PreferRecallMethod","ContactMethod","Email","DateLastProc",
				"DateLastContacted","ContactedCount","ReactivationNum","ReactivationStatus","DoNotContact","ReactivationNote","GuarLName","GuarFName" };
			return table.Columns.Count==0 ? MakeTable(arrayColumns) : Copy(table,arrayColumns);
		}
		#endregion The Recall List

		#region The other lists
		private static IEnumerable<ReadCase> GetReceivableCases(ReadData readData) {
			foreach(long clinicNum in PrefC.HasClinicsEnabled ? readData.GetClinicNums() : new List<long> { 0 }) {
				yield return new ReadCase(PrefC.HasClinicsEnabled ? "ClinicNum "+clinicNum : "every account",() => {
					List<PatAging> listPatAgings=Patients.GetAgingList(clinicNum);
					List<ClinicBalBegans> listClinicBalBegans=new List<ClinicBalBegans>();
					Patients.SetDateBalBegan(clinicNum,ref listPatAgings,ref listClinicBalBegans);
					return ShowReceivables(listPatAgings);
				},() => ShowReceivables(PatientListCalls.GetReceivableAccounts(clinicNum))) { Rules=new ReadRules { Keys={ [ReadResult.NAME]="PatNum" },
					TablesWithoutOrder=new[] { ReadResult.NAME } } };//the database gives them in any order, the answer by name
			}
		}

		private static DataTable ShowReceivables(List<PatAging> listPatAgings) {
			DataTable table=MakeTable("PatNum","PatName","ClinicNum","PriProv","BillingType","Bal_0_30","Bal_31_60","Bal_61_90","BalOver90","BalTotal","InsEst","AmountDue","PayPlanDue","DateLastPay","DateLastProc",
				"DateBalBegan","HasInsPending","HasUnsentProcs");
			listPatAgings.ForEach(x => table.Rows.Add(x.PatNum,x.PatName,Math.Max(0,x.ClinicNum),x.PriProv,x.BillingType,TreatPlanReads.ToShown(x.Bal_0_30),TreatPlanReads.ToShown(x.Bal_31_60),TreatPlanReads.ToShown(x.Bal_61_90),
				TreatPlanReads.ToShown(x.BalOver90),TreatPlanReads.ToShown(x.BalTotal),TreatPlanReads.ToShown(x.InsEst),TreatPlanReads.ToShown(x.AmountDue),TreatPlanReads.ToShown(x.PayPlanDue),ToDay(x.DateLastPay),
				ToDay(x.DateLastProc),ToDay(x.DateBalBegan),x.HasInsPending,x.HasUnsentProcs));
			return table;
		}

		private static IEnumerable<ReadCase> GetStatusCases(ReadData readData) {
			foreach(long clinicNum in GetClinicsOfBox(readData)) {
				List<long> listClinicNums=AppointmentWindowReads.GetClinicNumsShown(readData.User,clinicNum)??new List<long>();
				foreach((PatientStatus patientStatus,bool isWithoutPlanned,bool isWithoutCompleted,bool isWithoutAppointments) in new[] { (PatientStatus.Patient,false,true,true),(PatientStatus.Patient,true,true,true),
					(PatientStatus.Inactive,false,true,false) })
				{
					DateTime dateSince=readData.Now.Date.AddYears(-2);
					yield return new ReadCase(patientStatus+", without"+(isWithoutPlanned ? " treatment planned" : "")+(isWithoutCompleted ? " completed" : "")+(isWithoutAppointments ? " appointments" : "")+" since "+ToDay(dateSince)+", "
						+DescribeClinic(clinicNum),() => {
							List<Patient> listPatients=Patients.GetPatsToChangeStatus(patientStatus,dateSince,isWithoutPlanned,isWithoutCompleted,isWithoutAppointments,listClinicNums);
							List<PatientLink> listPatientLinks=PatientLinks.GetLinks(listPatients.Select(x => x.PatNum).ToList(),PatientLinkType.Merge);
							return ShowStatus(listPatients.FindAll(x => !PatientLinks.WasPatientMerged(x.PatNum,listPatientLinks)),isRouted:false);
						},() => ShowStatus(PatientListCalls.GetPatientsForStatus(patientStatus,dateSince,isWithoutPlanned,isWithoutCompleted,isWithoutAppointments,listClinicNums),isRouted:true)) {
						Rules=new ReadRules { Keys={ [ReadResult.NAME]="PatNum" } } };
				}
			}
		}

		private static DataTable ShowStatus(List<Patient> listPatients,bool isRouted) {
			DataTable table=MakeTable("PatNum","PatStatus","LName","FName","MiddleI","Birthdate","ClinicNum");
			bool isHidden=!isRouted && Patients.IsBirthdateHidden();//the answer is without it
			listPatients.ForEach(x => table.Rows.Add(x.PatNum,x.PatStatus,x.LName,x.FName,x.MiddleI??"",isHidden ? "" : ToDay(x.Birthdate),Math.Max(0,x.ClinicNum)));
			return table;
		}

		private static IEnumerable<ReadCase> GetMailingCases(ReadData readData) {
			ReadCase Make(string name,List<long> listClinicNums,Action<MailingListFilter>? action=null) {
				MailingListFilter filter=new MailingListFilter { PatStatuses=new[] { PatientStatus.Patient },ClinicNums=listClinicNums };
				action?.Invoke(filter);
				return new ReadCase(name,() => ShowMailing(Patients.GetPatientsWithFirstLastAppointments(filter.PatStatuses.ToList(),filter.IsWithoutNextAppointment,listClinicNums,filter.AgeFrom,filter.AgeTo,filter.DateNotSeenSince,
						filter.DateSeenSince,filter.BillingTypes.Select(x => Defs.GetDef(DefCat.BillingTypes,x)).ToList(),filter.PreferContactMethod==null ? -1 : (int)filter.PreferContactMethod.Value),isRouted:false),
					() => ShowMailing(PatientListCalls.GetReceivers(filter),isRouted:true)) { Rules=new ReadRules { Keys={ [ReadResult.NAME]="PatNum" },OrderColumns={ [ReadResult.NAME]="LName,FName" } } };
			}
			List<long> listClinicNumsAll=PrefC.HasClinicsEnabled ? Clinics.GetForUserod(readData.User).Select(x => x.ClinicNum).ToList() : new List<long>();
			yield return Make("the user's clinics",listClinicNumsAll);
			yield return Make("the user's clinics, 20 to 60 years old, without a next appointment",listClinicNumsAll,x => { x.AgeFrom=20; x.AgeTo=60; x.IsWithoutNextAppointment=true; });
			yield return Make("the user's clinics, not seen for six months but within three years",listClinicNumsAll,x => { x.DateNotSeenSince=readData.Now.Date.AddMonths(-6); x.DateSeenSince=readData.Now.Date.AddYears(-3); });
			foreach(long billingType in readData.GetNums("SELECT BillingType FROM patient WHERE BillingType IN (SELECT DefNum FROM definition WHERE Category="+(int)DefCat.BillingTypes+") GROUP BY BillingType ORDER BY COUNT(*) DESC,BillingType LIMIT 1")) {
				yield return Make("the user's clinics, inactive ones too, BillingType "+billingType,listClinicNumsAll,x => { x.PatStatuses=new[] { PatientStatus.Patient,PatientStatus.Inactive }; x.BillingTypes=new[] { billingType }; });
			}
		}

		private static DataTable ShowMailing(DataTable tablePatients,bool isRouted) {
			DataTable table=Copy(tablePatients,"PatNum","LName","FName","Preferred","Birthdate","Email","PatStatus","PreferContactMethod","ClinicNum","Address","Address2","City","State","Zip","NextAptNum","DateTimeLastApt",
				"DateTimeNextApt");
			if(!isRouted && Patients.IsBirthdateHidden()) {
				table.Rows.Cast<DataRow>().ToList().ForEach(x => x["Birthdate"]="");
			}
			return table;
		}

		private static IEnumerable<ReadCase> GetExportCases(ReadData readData) {
			ReadCase Make(string name,string lastName="",long provNum=0,long clinicNum=0) {
				return new ReadCase(name,() => Copy(Patients.GetExportList(0,"",lastName,provNum,clinicNum,0,Clinics.GetClinicNumsOfAll(readData.User)),"PatNum","LName","FName","Provider","Clinic","Site"),
					() => Copy(PatientListCalls.GetExport(0,"",lastName,provNum,clinicNum,0),"PatNum","LName","FName","Provider","Clinic","Site")) {
					Rules=new ReadRules { Keys={ [ReadResult.NAME]="PatNum" },OrderColumns={ [ReadResult.NAME]="LName,FName" } } };
			}
			yield return Make("everybody");
			yield return Make("with \"ol\" in the last name","ol");
			foreach(long provNum in readData.GetNums("SELECT PriProv FROM patient WHERE PatStatus=0 AND PriProv IN (SELECT ProvNum FROM provider) GROUP BY PriProv ORDER BY COUNT(*) DESC,PriProv LIMIT 1")) {
				yield return Make("ProvNum "+provNum,provNum:provNum);
			}
			foreach(long clinicNum in readData.GetClinicNums().Where(x => x>0).Take(1)) {
				yield return Make("ClinicNum "+clinicNum,clinicNum:clinicNum);
			}
		}
		#endregion The other lists
	}
}
