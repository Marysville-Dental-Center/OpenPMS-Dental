// READS-G10: the windows of appointments (docs/port-notes/READS-APPT.md): Edit Appointment, the lists beside the schedule, Lab Cases, and Schedule with its calendar and its day. The program's own way reads as the
// window does without the API; the other way is the question that the window asks, and what it makes of the answer.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDentalBusiness.Api.Rows;

namespace ApiTrialTests.Reads {
	public static class AppointmentWindowReads {
		private const string PREFIX=ReadResult.NAME+".";
		///<summary>Whoever may open one of the modules may open the window.</summary>
		private static readonly EnumPermType[] _arrayRightsEdit=new[] { EnumPermType.AppointmentsModule,EnumPermType.FamilyModule,EnumPermType.AccountModule,EnumPermType.TPModule,EnumPermType.ChartModule,
			EnumPermType.ImagingModule,EnumPermType.ManageModule };
		private static readonly EnumPermType[] _arrayRightsLists=new[] { EnumPermType.AppointmentsModule };

		public static IEnumerable<ReadTrial> Get() {
			yield return new ReadTrial("Edit Appointment") { Operations=new[] { ApiOperations.GetAppointmentEdit },Rights=_arrayRightsEdit,
				Cases=x => GetAptNums(x).Select(aptNum => new ReadCase("AptNum "+aptNum,() => ReadEdit(Appointments.GetOneApt(aptNum),isNew:false),() => AskEdit(AppointmentEditQuestion.ForStored(aptNum))) {
					Rules=MakeEditRules() }),AsShown=ShowBirthdate };
			yield return new ReadTrial("Edit Appointment, a new one") { Operations=new[] { ApiOperations.GetNewAppointmentEdit },Rights=_arrayRightsEdit,
				Cases=x => GetPatNums(x).SelectMany(patNum => new[] { ApptStatus.Scheduled,ApptStatus.Planned }.Select(apptStatus => new ReadCase("PatNum "+patNum+", "+apptStatus,
					() => ReadEdit(MakeNew(patNum,apptStatus,x.Now),isNew:true),() => AskEdit(AppointmentEditQuestion.ForNew(MakeNew(patNum,apptStatus,x.Now)))) { Rules=MakeEditRules() })),AsShown=ShowBirthdate };
			foreach(AppointmentWorklistKind appointmentWorklistKind in Enum.GetValues<AppointmentWorklistKind>()) {
				yield return new ReadTrial(appointmentWorklistKind switch { AppointmentWorklistKind.Unscheduled => "Unscheduled List",AppointmentWorklistKind.Planned => "Planned Appointment Tracker",_ => "ASAP List" }) {
					Operations=new[] { ApiOperations.ListAppointmentWorklist },Rights=_arrayRightsLists,Cases=x => GetListCases(x,appointmentWorklistKind) };
			}
			yield return new ReadTrial("ASAP List, recalls") { Operations=new[] { ApiOperations.ListRecallList },Rights=_arrayRightsLists,Cases=GetRecallCases };
			yield return new ReadTrial("Confirmation List") { Operations=new[] { ApiOperations.ListConfirmations },Rights=_arrayRightsLists,Cases=GetConfirmationCases };
			yield return new ReadTrial("Lab Cases") { Operations=new[] { ApiOperations.ListLabCasesShown },Cases=GetLabCases };
			yield return new ReadTrial("Schedule, its calendar") { Operations=new[] { ApiOperations.GetScheduleMonth },Cases=GetCalendarCases };
			yield return new ReadTrial("Schedule, Edit Day") { Operations=new[] { ApiOperations.GetScheduleDay },Rights=new[] { EnumPermType.AppointmentsModule,EnumPermType.Schedules },Cases=GetDayCases };
		}

		///<summary>Every page, as the windows read a list. No window waits here.</summary>
		internal static JsonObject Ask(ApiListQuestion apiListQuestion) {
			ApiScreenAnswer<JsonObject> apiScreenAnswer=System.Threading.Tasks.Task.Run(() => ApiScreenReads.ReadAsync(apiListQuestion.MakeCall(),new ApiScreenQuestion(false,default),x => x,CancellationToken.None,
				apiListQuestion.MakeCall)).GetAwaiter().GetResult();
			return apiScreenAnswer.Body!;
		}

		private static DataTable MakeTable(string name,params string[] arrayColumns) {
			DataTable table=new DataTable(name);
			arrayColumns.ToList().ForEach(x => table.Columns.Add(x,typeof(string)));
			return table;
		}

		private static string ToText(DateTime dateTime) {
			return dateTime.Year<1880 ? "" : dateTime.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture);
		}

		///<summary>A number below 0 is no clinic, as 0 is (Clinics.IsInClinics).</summary>
		private static long ToClinic(long clinicNum) {
			return Math.Max(clinicNum,0);
		}

		private static string DescribeClinic(long clinicNum) {
			return clinicNum<0 ? "all clinics" : "ClinicNum "+clinicNum;
		}

		///<summary>The clinic box of a list: "All" (-1), and the first clinic that the user may choose.</summary>
		private static IEnumerable<long> GetClinicsOfBox(ReadData readData) {
			return new long[] { -1 }.Concat(readData.GetClinicNums().Where(x => x>0).Take(1));
		}

		#region Edit Appointment
		private static ReadRules MakeEditRules() {
			return new ReadRules { Keys={ [PREFIX+"Procedures"]="ProcNum",[PREFIX+"Appointments"]="AptNum",[PREFIX+"Fields"]="FieldName",[PREFIX+"LabCases"]="LabCaseNum",[PREFIX+"Portions"]="ProcNum",
					[PREFIX+"Requirements"]="ReqStudentNum",[PREFIX+"Patient"]="field" },
				NumberColumns=new[] { "ProcFee","Amount" },OrderColumns={ [PREFIX+"Appointments"]="AptDateTime",[PREFIX+"Communications"]="commDateTime" },
				TablesWithoutOrder=new[] { PREFIX+"Portions",PREFIX+"LabCases",PREFIX+"Requirements" } };//a portion is found by its procedure; the others come without an order from the database
		}

		///<summary>Of each status those with the most procedures, and those with lab cases.</summary>
		private static List<long> GetAptNums(ReadData readData) {
			return new[] { "AptStatus=1","AptStatus=2","AptStatus=3","AptStatus=5","AptStatus=6","AptStatus=7" }.SelectMany(x => readData.GetNums("SELECT appointment.AptNum FROM appointment "
					+"LEFT JOIN procedurelog ON (procedurelog.AptNum=appointment.AptNum OR procedurelog.PlannedAptNum=appointment.AptNum) AND procedurelog.PatNum=appointment.PatNum "
					+"WHERE appointment."+x+" AND appointment.PatNum>0 GROUP BY appointment.AptNum ORDER BY COUNT(procedurelog.ProcNum) DESC,appointment.AptNum LIMIT 2"))
				.Concat(readData.GetNums("SELECT AptNum FROM labcase WHERE AptNum>0 ORDER BY LabCaseNum DESC LIMIT 2"))
				.Concat(readData.GetNums("SELECT PlannedAptNum FROM labcase WHERE PlannedAptNum>0 ORDER BY LabCaseNum DESC LIMIT 1")).Distinct().Where(x => Appointments.GetOneApt(x)!=null).ToList();
		}

		private static List<long> GetPatNums(ReadData readData) {
			return readData.GetNums("SELECT PatNum FROM procedurelog WHERE ProcStatus=1 GROUP BY PatNum ORDER BY COUNT(*) DESC,PatNum LIMIT 2");
		}

		private static Appointment MakeNew(long patNum,ApptStatus apptStatus,DateTime now) {
			return new Appointment { PatNum=patNum,AptStatus=apptStatus,AptDateTime=apptStatus==ApptStatus.Planned ? DateTime.MinValue : now.Date.AddHours(9) };
		}

		private static DataSet ReadEdit(Appointment appointment,bool isNew) {
			ApptEdit.LoadData loadData=ApptEdit.GetLoadData(appointment,isNew);
			loadData.ListAppointments.RemoveAll(x => x.AptNum==appointment.AptNum);//the window has this one already
			loadData.TableComms.Rows.Cast<DataRow>().Where(x => ((HideInFlags)PIn.Int(x["EmailMessageHideIn"].ToString())).HasFlag(HideInFlags.ApptEdit)).ToList().ForEach(x => loadData.TableComms.Rows.Remove(x));//FillComm
			return ShowEdit(appointment,loadData,IsPlanOfAppointment(appointment) ? InsPlans.GetCarrierName(appointment.InsPlan1,loadData.ListInsPlans) : GetCarrierName(loadData,PriSecMed.Primary),
				IsPlanOfAppointment(appointment) ? InsPlans.GetCarrierName(appointment.InsPlan2,loadData.ListInsPlans) : GetCarrierName(loadData,PriSecMed.Secondary));
		}

		///<summary>As FormApptEdit: an appointment that is over has the plans of its day.</summary>
		private static bool IsPlanOfAppointment(Appointment appointment) {
			return appointment.AptStatus==ApptStatus.Complete || appointment.AptStatus==ApptStatus.Broken || appointment.AptStatus==ApptStatus.PtNote || appointment.AptStatus==ApptStatus.PtNoteCompleted;
		}

		private static string GetCarrierName(ApptEdit.LoadData loadData,PriSecMed priSecMed) {
			InsSub insSub=InsSubs.GetSub(PatPlans.GetInsSubNum(loadData.ListPatPlans,PatPlans.GetOrdinal(priSecMed,loadData.ListPatPlans,loadData.ListInsPlans,loadData.ListInsSubs)),loadData.ListInsSubs);
			return InsPlans.GetCarrierName(insSub.PlanNum,loadData.ListInsPlans);
		}

		private static DataSet AskEdit(AppointmentEditQuestion appointmentEditQuestion) {
			AppointmentEditData appointmentEditData=new AppointmentEditData(appointmentEditQuestion,AppointmentCalls.Send<JsonObject>(appointmentEditQuestion.MakeCall()).Value!);
			if(appointmentEditData.HasMoreComms) {//as Reads_ReadOlderComms
				appointmentEditData.LoadData.TableComms=AppointmentEditData.AddOlderComms(appointmentEditData.LoadData.TableComms,ApiRows.List(new CommlogFilter { PatNum=appointmentEditData.Patient.PatNum }));
			}
			Appointment? appointment=appointmentEditData.Appointment;
			bool isPlanOfAppointment=appointment!=null && IsPlanOfAppointment(appointment);
			return ShowEdit(appointment,appointmentEditData.LoadData,(isPlanOfAppointment ? appointmentEditData.PlanAppt1 : appointmentEditData.PlanPat1).CarrierName,
				(isPlanOfAppointment ? appointmentEditData.PlanAppt2 : appointmentEditData.PlanPat2).CarrierName);
		}

		///<summary>What the window's lists and boxes show. appointment: null or not stored for a new one.</summary>
		private static DataSet ShowEdit(Appointment? appointment,ApptEdit.LoadData loadData,string carrierName1,string carrierName2) {
			DataSet dataSet=new DataSet();
			DataTable table=MakeTable("Plans","Primary","Secondary");
			table.Rows.Add(carrierName1,carrierName2);
			dataSet.Tables.Add(table);
			table=MakeTable("Procedures","ProcNum","ProcStatus","Priority","ToothNum","Surf","ToothRange","CodeNum","ProcFee","ProcDate","ProvNum","ClinicNum","AptNum","PlannedAptNum","Note");
			loadData.ListProceduresForAppointment.ForEach(x => table.Rows.Add(x.ProcNum,x.ProcStatus,x.Priority,x.ToothNum,x.Surf,x.ToothRange,x.CodeNum,x.ProcFee.ToString(CultureInfo.InvariantCulture),
				ToText(x.ProcDate),x.ProvNum,ToClinic(x.ClinicNum),x.AptNum,x.PlannedAptNum,x.Note));
			dataSet.Tables.Add(table);
			table=MakeTable("Portions","ProcNum","Amount");
			loadData.ListProcPortions.ForEach(x => table.Rows.Add(x.ProcNum,x.Amount.ToString(CultureInfo.InvariantCulture)));
			dataSet.Tables.Add(table);
			table=MakeTable("Appointments","AptNum","AptStatus","AptDateTime","NextAptNum","ProcDescript");
			loadData.ListAppointments.ForEach(x => table.Rows.Add(x.AptNum,x.AptStatus,ToText(x.AptDateTime),x.NextAptNum,x.ProcDescript));
			dataSet.Tables.Add(table);
			table=MakeTable("Fields","ApptFieldNum","FieldName","FieldValue");
			loadData.TableApppointmentFields.Rows.Cast<DataRow>().ToList().ForEach(x => table.Rows.Add(x["ApptFieldNum"].ToString(),x["FieldName"].ToString(),x["FieldValue"].ToString()));
			dataSet.Tables.Add(table);
			table=MakeTable("Communications","commDateTime","CommlogNum","CommSource","CommType","EmailMessageNum","Subject","Note");
			loadData.TableComms.Rows.Cast<DataRow>().ToList().ForEach(x => table.Rows.Add(ToText((DateTime)x["commDateTime"]),x["CommlogNum"].ToString(),x["CommSource"].ToString(),x["CommType"].ToString(),
				x["EmailMessageNum"].ToString(),x["Subject"].ToString(),x["Note"].ToString()));
			dataSet.Tables.Add(table);
			table=MakeTable("Patient","field","value");
			loadData.TablePatients.Rows.Cast<DataRow>().ToList().ForEach(x => table.Rows.Add(x["field"].ToString(),x["value"].ToString()));
			dataSet.Tables.Add(table);
			if((appointment?.AptNum??0)==0) {//a new one has neither
				return dataSet;
			}
			table=MakeTable("Appointment","AptNum","PatNum","AptStatus","AptDateTime","Pattern","Confirmed","Op","ProvNum","ProvHyg","ClinicNum","Note","ProcDescript","Priority","UnschedStatus","AppointmentTypeNum");
			table.Rows.Add(appointment!.AptNum,appointment.PatNum,appointment.AptStatus,ToText(appointment.AptDateTime),appointment.Pattern,appointment.Confirmed,appointment.Op,appointment.ProvNum,appointment.ProvHyg,
				ToClinic(appointment.ClinicNum),appointment.Note,appointment.ProcDescript,appointment.Priority,appointment.UnschedStatus,appointment.AppointmentTypeNum);
			dataSet.Tables.Add(table);
			table=MakeTable("LabCases","LabCaseNum","LaboratoryNum","ProvNum","Instructions","DateTimeSent","DateTimeDue","DateTimeRecd","DateTimeChecked");
			loadData.ListLabCases.ForEach(x => table.Rows.Add(x.LabCaseNum,x.LaboratoryNum,x.ProvNum,x.Instructions,ToText(x.DateTimeSent),ToText(x.DateTimeDue),ToText(x.DateTimeRecd),ToText(x.DateTimeChecked)));
			dataSet.Tables.Add(table);
			table=MakeTable("Requirements","ReqStudentNum","Descript","ProvNum","DateCompleted");
			(loadData.ListReqStudents??new List<ReqStudent>()).ForEach(x => table.Rows.Add(x.ReqStudentNum,x.Descript,x.ProvNum,ToText(x.DateCompleted)));
			dataSet.Tables.Add(table);
			return dataSet;
		}

		///<summary>The birth date is masked for who may not see it, and for everybody while the practice masks it; the answer has none then (READS-APPT).</summary>
		private static void ShowBirthdate(ReadShown readShown) {
			if(Security.IsAuthorized(EnumPermType.PatientDOBView,true) && !PrefC.GetBool(PrefName.PatientDOBMasked)) {
				return;
			}
			ReadTable readTable=readShown.Result.Get(PREFIX+"Patient");
			string field=Lans.g("FormApptEdit","Birthdate");
			int position=readTable.GetPosition("value");
			readTable.Rows.Where(x => readTable.Get(x,"field")==field).ToList().ForEach(x => x[position]=DateTime.MinValue.ToShortDateString());
		}
		#endregion Edit Appointment

		#region Unscheduled, planned, ASAP
		///<summary>As the window opens; and with a provider, codes, days, another order and what each window has of its own.</summary>
		private static IEnumerable<ReadCase> GetListCases(ReadData readData,AppointmentWorklistKind appointmentWorklistKind) {
			string where=appointmentWorklistKind switch { AppointmentWorklistKind.Unscheduled => "AptStatus IN (3,5)",AppointmentWorklistKind.Planned => "AptStatus=6",_ => "Priority="+POut.Int((int)ApptPriority.ASAP) };
			long provNum=readData.GetNums("SELECT ProvNum FROM appointment WHERE "+where+" AND ProvNum>0 GROUP BY ProvNum ORDER BY COUNT(*) DESC,ProvNum LIMIT 1").FirstOrDefault();
			long siteNum=readData.GetNums("SELECT SiteNum FROM patient WHERE SiteNum>0 GROUP BY SiteNum ORDER BY COUNT(*) DESC,SiteNum LIMIT 1").FirstOrDefault();
			DateTime date=readData.GetDates("SELECT DATE(AptDateTime) FROM appointment WHERE "+where+" AND AptDateTime>='1880-01-01' ORDER BY AptDateTime LIMIT 1").DefaultIfEmpty(readData.Now.Date).First();
			ReadCase Make(string name,string order,Func<AppointmentListFilter> funcMakeFilter,bool isWithBroken=false,params ApptStatus[] arrayApptStatuses) {
				return new ReadCase(name+", by "+order,() => ReadList(appointmentWorklistKind,funcMakeFilter(),order,isWithBroken,arrayApptStatuses,readData.User),
					() => AskList(appointmentWorklistKind,funcMakeFilter(),order,isWithBroken,arrayApptStatuses)) { Rules=new ReadRules { Keys={ [ReadResult.NAME]="AptNum" },
						OrderColumns={ [ReadResult.NAME]=order switch { "Status" => "unschedStatus,AptDateTime","Name" => "patient",_ => "AptDateTime" } } } };
			}
			foreach(long clinicNum in GetClinicsOfBox(readData)) {
				if(appointmentWorklistKind==AppointmentWorklistKind.Asap) {//its order is the day's alone, and it has no days to choose
					yield return Make(DescribeClinic(clinicNum),"Date",() => new AppointmentListFilter { ClinicNum=clinicNum });
					yield return Make(DescribeClinic(clinicNum)+", unscheduled and planned","Date",() => new AppointmentListFilter { ClinicNum=clinicNum },false,ApptStatus.UnschedList,ApptStatus.Planned);
				}
				else {
					yield return Make(DescribeClinic(clinicNum),"Status",() => new AppointmentListFilter { ClinicNum=clinicNum });
					yield return Make(DescribeClinic(clinicNum)+", broken ones too","Name",() => new AppointmentListFilter { ClinicNum=clinicNum },isWithBroken:appointmentWorklistKind==AppointmentWorklistKind.Unscheduled);
					yield return Make(DescribeClinic(clinicNum)+", from "+date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)+" for 30 days","Date",
						() => new AppointmentListFilter { ClinicNum=clinicNum,DateFrom=date,DateTo=date.AddDays(30) },isWithBroken:appointmentWorklistKind==AppointmentWorklistKind.Unscheduled);
				}
			}
			yield return Make("ProvNum "+provNum+", codes D0000 to D4999","Date",() => new AppointmentListFilter { ProvNum=provNum,CodeFrom="D0000",CodeTo="D4999" });
			if(siteNum>0) {
				yield return Make("SiteNum "+siteNum,"Date",() => new AppointmentListFilter { SiteNum=siteNum });
			}
			yield return Make("a code that nobody has","Date",() => new AppointmentListFilter { CodeFrom="Z0000",CodeTo="Z0001" });
		}

		private static DataTable ReadList(AppointmentWorklistKind appointmentWorklistKind,AppointmentListFilter filter,string order,bool isWithBroken,ApptStatus[] arrayApptStatuses,Userod userod) {
			List<long> listClinicNums=Clinics.GetClinicNumsLimit(userod,filter.ClinicNum??-1);
			string orderBy=order switch { "Status" => "status","Name" => "alph",_ => "date" };
			List<Appointment> listAppointments=appointmentWorklistKind switch {
				AppointmentWorklistKind.Unscheduled => Appointments.RefreshUnsched(orderBy,filter.ProvNum,filter.SiteNum,isWithBroken,listClinicNums,filter.CodeFrom,filter.CodeTo,filter.DateFrom,filter.DateTo),
				AppointmentWorklistKind.Planned => Appointments.RefreshPlannedTracker(orderBy,filter.ProvNum,filter.SiteNum,listClinicNums,filter.CodeFrom,filter.CodeTo,filter.DateFrom,filter.DateTo),
				_ => Appointments.RefreshASAP(filter.ProvNum,filter.SiteNum,listClinicNums,arrayApptStatuses.ToList(),filter.CodeFrom,filter.CodeTo),
			};
			Dictionary<long,string> dictNames=Patients.GetLimForPats(listAppointments.Select(x => x.PatNum).Distinct().ToList()).ToDictionary(x => x.PatNum,x => x.GetNameLF());
			return ShowList(listAppointments.Select(x => (x,dictNames.GetValueOrDefault(x.PatNum))));
		}

		private static DataTable AskList(AppointmentWorklistKind appointmentWorklistKind,AppointmentListFilter filter,string order,bool isWithBroken,ApptStatus[] arrayApptStatuses) {
			ApiListQuestion apiListQuestion=AppointmentLists.AskWorklist(appointmentWorklistKind,filter,appointmentWorklistKind==AppointmentWorklistKind.Asap ? "" : order,isWithBroken,arrayApptStatuses);
			return ShowList(AppointmentLists.ReadWorklist(apiListQuestion,Ask(apiListQuestion)).Select(x => (x.Appointment,x.PatientName)));
		}

		private static DataTable ShowList(IEnumerable<(Appointment appointment,string? name)> rows) {
			DataTable table=MakeTable("Appointments","AptNum","PatNum","patient","AptDateTime","AptStatus","unschedStatus","ProvNum","ProvHyg","IsHygiene","ClinicNum","ProcDescript","Note","Pattern","Priority");
			foreach((Appointment appointment,string? name) in rows) {
				table.Rows.Add(appointment.AptNum,appointment.PatNum,name??"",ToText(appointment.AptDateTime),appointment.AptStatus,Defs.GetName(DefCat.RecallUnschedStatus,appointment.UnschedStatus),appointment.ProvNum,
					appointment.ProvHyg,appointment.IsHygiene,ToClinic(appointment.ClinicNum),appointment.ProcDescript,appointment.Note,appointment.Pattern,appointment.Priority);
			}
			return table;
		}
		#endregion Unscheduled, planned, ASAP

		#region Recalls of the ASAP list
		private static IEnumerable<ReadCase> GetRecallCases(ReadData readData) {
			ReadCase Make(string name,Func<AppointmentListFilter> funcMakeFilter,int numReminders,bool isGrouped) {
				return new ReadCase(name+(isGrouped ? ", grouped by family" : ""),() => {
					AppointmentListFilter filter=funcMakeFilter();
					return Recalls.GetRecallList(filter.DateFrom,filter.DateTo.Year<1880 ? DateTime.MaxValue : filter.DateTo,isGrouped,filter.ProvNum,Clinics.GetClinicNumsLimit(readData.User,filter.ClinicNum??-1),filter.SiteNum,
						RecallListSort.DueDate,(RecallListShowNumberReminders)(numReminders+1),PrefC.GetLong(PrefName.RecallMaxNumberReminders),isAsap:true,filter.CodeFrom,filter.CodeTo);
				},() => {
					ApiListQuestion apiListQuestion=AppointmentLists.AskAsapRecalls(funcMakeFilter(),numReminders,isGrouped);
					return AppointmentLists.ReadRecalls(Ask(apiListQuestion),isGrouped);
				}) { Rules=new ReadRules { Keys={ [ReadResult.NAME]="RecallNum" },OrderColumns={ [ReadResult.NAME]=isGrouped ? "maxDateDue,Guarantor,DateDue" : "DateDue,LName" } } };
			}
			foreach(long clinicNum in GetClinicsOfBox(readData)) {
				yield return Make(DescribeClinic(clinicNum),() => new AppointmentListFilter { ClinicNum=clinicNum },-1,isGrouped:false);
				yield return Make(DescribeClinic(clinicNum),() => new AppointmentListFilter { ClinicNum=clinicNum },-1,isGrouped:true);
			}
			yield return Make("no reminder yet, for a year from today",() => new AppointmentListFilter { DateFrom=readData.Now.Date,DateTo=readData.Now.Date.AddYears(1) },0,isGrouped:false);
		}
		#endregion Recalls of the ASAP list

		#region Confirmation List
		private static IEnumerable<ReadCase> GetConfirmationCases(ReadData readData) {
			DateTime date=readData.GetDates("SELECT DATE(AptDateTime) FROM appointment WHERE AptStatus=1 GROUP BY DATE(AptDateTime) ORDER BY COUNT(*) DESC,1 LIMIT 1").DefaultIfEmpty(readData.Now.Date).First();
			long defNumConfirmed=readData.GetNums("SELECT Confirmed FROM appointment WHERE AptStatus=1 GROUP BY Confirmed ORDER BY COUNT(*) DESC,Confirmed LIMIT 1").FirstOrDefault();
			long provNum=readData.GetNums("SELECT ProvNum FROM appointment WHERE AptStatus=1 AND ProvNum>0 GROUP BY ProvNum ORDER BY COUNT(*) DESC,ProvNum LIMIT 1").FirstOrDefault();
			ReadCase Make(string name,DateTime dateFrom,DateTime dateTo,long clinicNum,string kind="",long provNumChosen=0,long defNum=0,bool isGrouped=false) {
				return new ReadCase(dateFrom.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)+" to "+dateTo.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)+", "+DescribeClinic(clinicNum)+name,
					() => Appointments.GetConfirmList(dateFrom,dateTo,provNumChosen,Clinics.GetClinicNumsLimit(readData.User,clinicNum),kind=="" || kind=="Recall",kind=="" || kind=="NotRecall",
						kind=="" || kind=="HygienePrescheduled",defNum,isGrouped),
					() => AppointmentLists.ReadConfirmations(Ask(AppointmentLists.AskConfirmations(dateFrom,dateTo,provNumChosen,clinicNum,defNum,kind,isGrouped)),isGrouped)) {
					Rules=new ReadRules { Keys={ [ReadResult.NAME]="AptNum" },OrderColumns={ [ReadResult.NAME]=isGrouped ? "Guarantor,AptDateTime" : "AptDateTime" } } };
			}
			foreach(long clinicNum in GetClinicsOfBox(readData)) {
				yield return Make("",date,date,clinicNum);
				yield return Make(", grouped by family",date.AddDays(-3),date.AddDays(3),clinicNum,isGrouped:true);
			}
			foreach(string kind in new[] { "Recall","NotRecall","HygienePrescheduled" }) {
				yield return Make(", "+kind,date.AddDays(-3),date.AddDays(3),-1,kind);
			}
			yield return Make(", ProvNum "+provNum+", DefNum "+defNumConfirmed,date,date.AddDays(7),-1,provNumChosen:provNum,defNum:defNumConfirmed);
			yield return Make("",new DateTime(1990,1,1),new DateTime(1990,1,2),-1);
		}
		#endregion Confirmation List

		#region Lab Cases
		private static IEnumerable<ReadCase> GetLabCases(ReadData readData) {
			DateTime date=readData.GetDates("SELECT DATE(appointment.AptDateTime) FROM labcase INNER JOIN appointment ON appointment.AptNum=labcase.AptNum GROUP BY DATE(appointment.AptDateTime) ORDER BY COUNT(*) DESC,1 LIMIT 1")
				.DefaultIfEmpty(readData.Now.Date).First();
			ReadCase Make(DateTime dateFrom,DateTime dateTo,bool isWithCompleted,bool isWithUnattached,long clinicNum) {
				List<long>? listClinicNums=GetClinicNumsShown(readData.User,clinicNum);
				return new ReadCase((dateFrom.Year<1880 ? "" : dateFrom.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)+" to "+dateTo.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)+", ")+DescribeClinic(clinicNum)
						+(isWithCompleted ? ", completed ones" : "")+(isWithUnattached ? ", unattached ones" : ""),
					() => ReadLabCases(dateFrom,dateTo,isWithCompleted,isWithUnattached,listClinicNums),
					() => AppointmentLists.ReadLabCases(Ask(AppointmentLists.AskLabCases(dateFrom,dateTo,isWithCompleted,isWithUnattached,clinicNum<0 ? null : listClinicNums)))) {
					Rules=new ReadRules { Keys={ [ReadResult.NAME]="LabCaseNum" },OrderColumns={ [ReadResult.NAME]="AptDateTime" } } };
			}
			foreach(long clinicNum in GetClinicsOfBox(readData)) {
				yield return Make(DateTime.MinValue,DateTime.MinValue,false,false,clinicNum);
				yield return Make(DateTime.MinValue,DateTime.MinValue,true,true,clinicNum);
			}
			yield return Make(date,date,true,false,-1);
		}

		///<summary>The clinics of the box (ComboBoxClinicPicker.ListClinicNumsToShow); null: every one.</summary>
		internal static List<long>? GetClinicNumsShown(Userod userod,long clinicNum) {
			if(!PrefC.HasClinicsEnabled) {
				return null;
			}
			List<long> listClinicNums=Clinics.GetClinicNumsLimit(userod,clinicNum);
			return listClinicNums.Count==0 ? null : listClinicNums;
		}

		///<summary>As FormLabCases: it takes those of the clinics from the table itself, by the operatories, a planned one also by its own clinic.</summary>
		private static DataTable ReadLabCases(DateTime dateFrom,DateTime dateTo,bool isWithCompleted,bool isWithUnattached,List<long>? listClinicNums) {
			DataTable table=LabCases.Refresh(dateFrom,dateTo.Year<1880 ? new DateTime(2100,1,1) : dateTo,isWithCompleted,isWithUnattached);
			if(listClinicNums==null) {
				return table;
			}
			List<long> listOpNums=listClinicNums.SelectMany(x => Operatories.GetOpsForClinic(x)).Select(x => x.OperatoryNum).ToList();
			foreach(DataRow dataRow in table.Rows.Cast<DataRow>().ToList()) {
				bool isShown=dataRow["AptNum"].ToString()=="0" || listOpNums.Contains(PIn.Long(dataRow["OpNum"].ToString()))
					|| (dataRow["aptStatus"].ToString()==nameof(ApptStatus.Planned) && listClinicNums.Contains(PIn.Long(dataRow["ClinicNum"].ToString())));
				if(!isShown) {
					table.Rows.Remove(dataRow);
				}
			}
			return table;
		}
		#endregion Lab Cases

		#region Schedule
		private static List<long> GetProvNums(ReadData readData) {
			return readData.GetNums("SELECT ProvNum FROM schedule WHERE ProvNum>0 AND SchedType="+POut.Int((int)ScheduleType.Provider)+" GROUP BY ProvNum ORDER BY COUNT(*) DESC,ProvNum LIMIT 10");
		}

		private static List<long> GetEmployeeNums(ReadData readData) {
			return readData.GetNums("SELECT EmployeeNum FROM schedule WHERE EmployeeNum>0 GROUP BY EmployeeNum ORDER BY COUNT(*) DESC,EmployeeNum LIMIT 10");
		}

		private static DateTime GetFullestDay(ReadData readData) {
			return readData.GetDates("SELECT SchedDate FROM schedule WHERE SchedDate>='1880-01-01' GROUP BY SchedDate ORDER BY COUNT(*) DESC,1 LIMIT 1").DefaultIfEmpty(readData.Now.Date).First();
		}

		///<summary>The clinic box of Schedule: 0 is Headquarters.</summary>
		private static IEnumerable<long> GetClinicsOfSchedule(ReadData readData) {
			return readData.GetClinicNums().Take(2);
		}

		///<summary>The month of the fullest day, for everybody who has hours, with and without the notes; the providers of one clinic's operatories; three years, near the most that the API gives.</summary>
		private static IEnumerable<ReadCase> GetCalendarCases(ReadData readData) {
			DateTime date=GetFullestDay(readData);
			date=new DateTime(date.Year,date.Month,1);
			List<long> listProvNums=GetProvNums(readData);
			List<long> listEmployeeNums=GetEmployeeNums(readData);
			ReadCase Make(string name,DateTime dateTo,List<long> listEmployeeNumsChosen,long clinicNum,bool isWithNotes,bool isInClinicOnly) {
				return new ReadCase(date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)+" to "+dateTo.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)+", ClinicNum "+clinicNum+name,
					() => Schedules.GetPeriod(date,dateTo,new List<long>(listProvNums),new List<long>(listEmployeeNumsChosen),isWithNotes,isWithNotes,clinicNum,isInClinicOnly,includeEmpNotes:true),() => {
						ScheduleCalendarQuestion scheduleCalendarQuestion=new ScheduleCalendarQuestion(date,dateTo,
							new ScheduleScope(listProvNums,listEmployeeNumsChosen,clinicNum) { HasPracticeNotes=isWithNotes,HasClinicNotes=isWithNotes },isInClinicOnly);
						return OpenPmsDentalBusiness.Api.AppointmentsArea.ScheduleReads.ReadCalendar(scheduleCalendarQuestion,Ask(scheduleCalendarQuestion)).Table;
					});
			}
			DateTime dateMonthEnd=date.AddMonths(1).AddDays(-1);
			foreach(long clinicNum in GetClinicsOfSchedule(readData)) {
				yield return Make(", with notes",dateMonthEnd,listEmployeeNums,clinicNum,isWithNotes:true,isInClinicOnly:false);
				yield return Make(", providers alone",dateMonthEnd,new List<long>(),clinicNum,isWithNotes:false,isInClinicOnly:false);
				if(clinicNum>0) {
					yield return Make(", in its operatories",dateMonthEnd,listEmployeeNums,clinicNum,isWithNotes:true,isInClinicOnly:true);
				}
			}
			yield return Make(", with notes",date.AddDays(ScheduleCalendarQuestion.DAYS_MAX-1),listEmployeeNums,GetClinicsOfSchedule(readData).First(),isWithNotes:true,isInClinicOnly:false);
		}

		private static IEnumerable<ReadCase> GetDayCases(ReadData readData) {
			List<long> listProvNums=GetProvNums(readData);
			List<long> listEmployeeNums=GetEmployeeNums(readData);
			foreach(DateTime date in new[] { GetFullestDay(readData),new DateTime(1990,1,1) }) {
				foreach(long clinicNum in GetClinicsOfSchedule(readData)) {
					yield return new ReadCase(date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)+", ClinicNum "+clinicNum,
						() => ShowDay(Schedules.RefreshDayEditForPracticeProvsEmps(date,new List<long>(listProvNums),new List<long>(listEmployeeNums),clinicNum)),
						() => ShowDay(OpenPmsDentalBusiness.Api.AppointmentsArea.ScheduleReads.ReadDay(date,new ScheduleScope(listProvNums,listEmployeeNums,clinicNum)).ListSchedules)) {
						Rules=new ReadRules { Keys={ [ReadResult.NAME]="ScheduleNum" },TablesWithoutOrder=new[] { ReadResult.NAME } } };//the window sorts them
				}
			}
		}

		private static DataTable ShowDay(List<Schedule> listSchedules) {
			DataTable table=MakeTable("Day","ScheduleNum","SchedDate","SchedType","ProvNum","EmployeeNum","ClinicNum","StartTime","StopTime","Note","Status","Ops");
			listSchedules.ForEach(x => table.Rows.Add(x.ScheduleNum,ToText(x.SchedDate),x.SchedType,x.ProvNum,x.EmployeeNum,ToClinic(x.ClinicNum),x.StartTime.ToString("c",CultureInfo.InvariantCulture),
				x.StopTime.ToString("c",CultureInfo.InvariantCulture),x.Note,x.Status,string.Join(",",x.Ops.Distinct().OrderBy(y => y))));
			return table;
		}
		#endregion Schedule
	}
}
