// READS-G10: the day of the schedule (docs/port-notes/READS-S2.md): each of its methods as the program calls it, and the whole day as the Appointments module puts it together.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using CodeBase;
using DataConnectionBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDentalBusiness.Api.Rows;

namespace ApiTrialTests.Reads {
	public static class ScheduleReads {
		private static readonly EnumPermType[] _arrayRights=new[] { EnumPermType.AppointmentsModule };
		private static readonly ApiOperation[] _arrayOperations=new[] { ApiOperations.GetAppointmentPeriod };
		///<summary>Texts in the program's table that the module takes for numbers.</summary>
		private static readonly string[] _arrayNumberColumns=new[] { "productionVal","netProductionVal","estPatientPortionRaw" };

		///<summary>What the module shows at once: the days, for one clinic or all, by one view.</summary>
		private sealed class Period {
			public DateTime DateFrom;
			public DateTime DateTo;
			public long ClinicNum;
			///<summary>0: none, which shows every operatory of the clinic.</summary>
			public long ApptViewNum;
			public List<long> OpNums=new List<long>();
			public List<long> ProvNums=new List<long>();
			public List<long> PinnedAptNums=new List<long>();
			public AppointmentPeriodParts Parts;

			public override string ToString() {
				return DateFrom.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)+(DateTo==DateFrom ? "" : " to "+DateTo.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture))+", ClinicNum "+ClinicNum
					+", ApptViewNum "+ApptViewNum+(PinnedAptNums.Count==0 ? "" : ", pinned "+string.Join(" ",PinnedAptNums));
			}
		}

		///<summary>What the module has of a day when it draws it.</summary>
		private sealed class ScheduleDay {
			public DataTable Appointments=null!;
			public DataTable ApptFields=null!;
			public DataTable PatFields=null!;
			public DataTable Employees=null!;
			public DataTable Providers=null!;
			public DataTable Schedule=null!;
			public DataTable WaitingRoom=null!;
			///<summary>Null when the view does not show it.</summary>
			public decimal? ProductionGoal;
			public int LabCasesOut;
		}

		public static IEnumerable<ReadTrial> Get() {
			yield return Make("Schedule, the day as the module shows it",null,x => GetPeriods(x).Select(y => new ReadCase(y.ToString(),() => ReadDay(y,x.Now),() => AskDay(y,x.Now)) {
				Rules=new ReadRules { NumberColumns=_arrayNumberColumns,
					Keys={ ["result.Appointments"]="AptNum",["result.ApptFields"]="AptNum,FieldName",["result.PatFields"]="PatNum,FieldName",["result.Schedule"]="ScheduleNum",["result.WaitingRoom"]="AptNum" },
					TablesWithoutOrder=new[] { "result.ApptFields","result.PatFields" } } }),x => {//a field is found by its name
				ShowAppointments(x.Result.Get("result.Appointments"));
				ShowSchedule(x.Result.Get("result.Schedule"),x.User);
				ShowWaitingRoom(x.Result.Get("result.WaitingRoom"),x.User);
				ShowEmployees(x.Result.Get("result.Employees"));
				ShowFields(x.Result.Get("result.PatFields"));
			});
			yield return Make("Appointments.GetPeriodApptsTable","Appointments.GetPeriodApptsTable",x => GetPeriods(x).Select(y => MakeCase(y.ToString(),"AptNum",() => Appointments.GetPeriodApptsTable(
					y.DateFrom,y.DateTo,0,false,new List<long>(y.PinnedAptNums),new List<long>(y.OpNums),new List<long>(y.ProvNums),allowRunQueryOnNoOps:false,includeVerifyIns:y.Parts.HasFlag(AppointmentPeriodParts.VerifyInsurance))))
				.Concat(GetAptNums(x,3).Select(y => MakeCase("AptNum "+y+" alone","AptNum",() => Appointments.GetPeriodApptsTable(x.Now.Date,x.Now.Date,y,false)))),
				x => ShowAppointments(x.Result.Get(ReadResult.NAME)));
			yield return Make("Appointments.GetApptFieldsByApptNums","Appointments.GetApptFieldsByApptNums",x => {
				List<long> listAptNums=x.GetNums("SELECT AptNum FROM apptfield GROUP BY AptNum ORDER BY COUNT(*) DESC,AptNum LIMIT 50").Concat(GetAptNums(x,1)).ToList();
				return new[] { MakeCase(listAptNums.Count+" appointments","AptNum,FieldName",() => Appointments.GetApptFieldsByApptNums(new List<long>(listAptNums))),
					MakeCase("no appointment","AptNum,FieldName",() => Appointments.GetApptFieldsByApptNums(new List<long>())) };
			});
			yield return new ReadTrial("Appointments.GetPatFields") { Covers=new[] { "Appointments.GetPatFields" },Operations=new[] { ApiRowTables.Get<PatField>().List! },
				Rights=new[] { EnumPermType.FamilyModule,EnumPermType.AppointmentsModule,EnumPermType.ChartModule },Cases=x => {
					List<long> listPatNums=x.GetNums("SELECT PatNum FROM patfield WHERE PatNum>0 GROUP BY PatNum ORDER BY COUNT(*) DESC,PatNum LIMIT 50");
					return new[] { MakeCase(listPatNums.Count+" patients","PatNum,FieldName",() => Appointments.GetPatFields(new List<long>(listPatNums))) };
				},AsShown=x => ShowFields(x.Result.Get(ReadResult.NAME)) };
			yield return new ReadTrial("Appointments.GetPeriodWaitingRoomTable") { Covers=new[] { "Appointments.GetPeriodWaitingRoomTable" },Operations=new[] { ApiOperations.GetWaitingRoom },Rights=_arrayRights,
				Cases=x => new[] { MakeCase("now","AptNum",() => Appointments.GetPeriodWaitingRoomTable(x.Now)) },
				AsShown=x => ShowWaitingRoom(x.Result.Get(ReadResult.NAME),x.User) };
			yield return Make("Schedules.GetPeriodEmployeeSchedTable","Schedules.GetPeriodEmployeeSchedTable",x => GetPeriods(x).GroupBy(y => (y.DateFrom,y.DateTo,y.ClinicNum)).Select(y => y.First())
				.Select(y => MakeCase(y.ToString(),"",() => Schedules.GetPeriodEmployeeSchedTable(y.DateFrom,y.DateTo,y.ClinicNum))),x => ShowEmployees(x.Result.Get(ReadResult.NAME)));
			yield return Make("Schedules.GetPeriodProviderSchedTable","Schedules.GetPeriodProviderSchedTable",x => GetPeriods(x).GroupBy(y => (y.DateFrom,y.DateTo,y.ClinicNum)).Select(y => y.First())
				.Select(y => MakeCase(y.ToString(),"",() => Schedules.GetPeriodProviderSchedTable(y.DateFrom,y.DateTo,y.ClinicNum))));
			yield return Make("Schedules.GetPeriodSchedule","Schedules.GetPeriodSchedule",x => GetPeriods(x).Select(y => MakeCase(y.ToString(),"ScheduleNum",
				() => Schedules.GetPeriodSchedule(y.DateFrom,y.DateTo,new List<long>(y.OpNums),false))),x => ShowSchedule(x.Result.Get(ReadResult.NAME),x.User));
			yield return new ReadTrial("UserodApptViews.GetOneForUserAndClinic") { Covers=new[] { "UserodApptViews.GetOneForUserAndClinic" },Operations=new[] { ApiOperations.ListUserodApptViews },
				Cases=x => x.GetClinicNums().Select(clinicNum => new ReadCase("ClinicNum "+clinicNum,() => UserodApptViews.GetOneForUserAndClinic(x.User.UserNum,clinicNum))) };
		}

		private static ReadTrial Make(string name,string? covers,Func<ReadData,IEnumerable<ReadCase>> cases,Action<ReadShown>? asShown=null) {
			return new ReadTrial(name) { Covers=covers==null ? Array.Empty<string>() : new[] { covers },Rights=_arrayRights,Operations=_arrayOperations,Cases=cases,AsShown=asShown };
		}

		///<param name="keys">"" for rows without a number, which are paired by their place.</param>
		private static ReadCase MakeCase(string name,string keys,Func<object?> read) {
			ReadCase readCase=new ReadCase(name,read);
			readCase.Rules.NumberColumns=_arrayNumberColumns;
			if(keys!="") {
				readCase.Rules.Keys[ReadResult.NAME]=keys;
			}
			if(keys.EndsWith(",FieldName",StringComparison.Ordinal)) {
				readCase.Rules.TablesWithoutOrder=new[] { ReadResult.NAME };//a field is found by its name
			}
			return readCase;
		}

		#region The arguments
		///<summary>The fullest days, one with blockouts, today, a day without anything and a week, for the user's clinics and their views.</summary>
		private static List<Period> GetPeriods(ReadData readData) {
			List<DateTime> listDates=readData.GetDates("SELECT DATE(AptDateTime) FROM appointment WHERE AptStatus IN (1,2,5) AND AptDateTime>='1880-01-01' GROUP BY DATE(AptDateTime) ORDER BY COUNT(*) DESC,1 LIMIT 2");
			listDates.AddRange(readData.GetDates("SELECT SchedDate FROM schedule WHERE SchedDate>='1880-01-01' GROUP BY SchedDate ORDER BY COUNT(*) DESC,1 LIMIT 1"));
			listDates.Add(readData.Now.Date);
			listDates.Add(new DateTime(1990,1,1));
			listDates=listDates.Distinct().ToList();
			List<long> listPinned=GetAptNums(readData,2);
			long clinicNumWas=Clinics.ClinicNum;
			List<Period> listPeriods=new List<Period>();
			try {
				foreach(long clinicNum in readData.GetClinicNums().Take(4)) {
					Clinics.SetClinicNumT(clinicNum);//the view "none" is of the clinic that is chosen
					foreach(long apptViewNum in readData.GetNums("SELECT ApptViewNum FROM apptview WHERE ClinicNum="+POut.Long(clinicNum)+" ORDER BY ItemOrder,ApptViewNum LIMIT 2").Prepend(0)) {
						AppointmentPeriodParts parts=GetParts(apptViewNum);
						Period MakePeriod(DateTime dateFrom,DateTime dateTo) => new Period { DateFrom=dateFrom,DateTo=dateTo,ClinicNum=clinicNum,ApptViewNum=apptViewNum,OpNums=ApptViewItems.GetOpsForView(apptViewNum),
							ProvNums=ApptViewItems.GetProvsForView(apptViewNum),Parts=dateFrom==dateTo ? parts : parts&~(AppointmentPeriodParts.Employees|AppointmentPeriodParts.Providers) };
						listPeriods.AddRange(listDates.Take(apptViewNum==0 ? listDates.Count : 2).Select(x => MakePeriod(x,x)));
						DateTime dateMonday=listDates[0].AddDays(-((int)listDates[0].DayOfWeek+6)%7);
						listPeriods.Add(MakePeriod(dateMonday,dateMonday.AddDays(6)));
						if(apptViewNum==0 && listPinned.Count>0) {
							Period period=MakePeriod(listDates.Last(),listDates.Last());
							period.PinnedAptNums=listPinned;
							listPeriods.Add(period);
						}
					}
				}
			}
			finally {
				Clinics.SetClinicNumT(clinicNumWas);
			}
			return listPeriods;
		}

		///<summary>As ControlAppt.GetPeriodParts: only what the view shows.</summary>
		private static AppointmentPeriodParts GetParts(long apptViewNum) {
			List<ApptViewItem> listApptViewItems=ApptViewItems.GetWhere(x => x.ApptViewNum==apptViewNum);
			AppointmentPeriodParts parts=AppointmentPeriodParts.Appointments|AppointmentPeriodParts.Schedules|AppointmentPeriodParts.LabCases|AppointmentPeriodParts.WaitingRoom|AppointmentPeriodParts.Employees
				|AppointmentPeriodParts.Providers;
			if(apptViewNum==0 || listApptViewItems.Exists(x => x.ElementDesc=="Production" || x.ElementDesc=="NetProduction")) {//"none" does not show it, but the goal is to be compared once at least
				parts|=AppointmentPeriodParts.ProductionGoal;
			}
			if(listApptViewItems.Exists(x => x.ElementDesc==EnumApptViewElement.VerifyIns_V.GetDescription())) {
				parts|=AppointmentPeriodParts.VerifyInsurance;
			}
			return parts;
		}

		///<summary>The newest of the operatories that the user may see.</summary>
		private static List<long> GetAptNums(ReadData readData,int count) {
			return readData.GetNums("SELECT AptNum FROM appointment WHERE AptStatus IN (1,2,5) "+(IsLimited(readData.User) ? "AND Op IN ("+string.Join(",",GetOpNums(readData.User).DefaultIfEmpty(0))+") " : "")
				+"ORDER BY AptNum DESC LIMIT "+POut.Int(count));
		}
		#endregion The arguments

		#region The whole day
		///<summary>As ControlAppt puts it together: RefreshAppointmentsIfNeeded, RefreshSchedulesIfNeeded, RefreshWaitingRoomTable, FillProductionGoal, CountLabCasesOut.</summary>
		private static ScheduleDay ReadDay(Period period,DateTime now) {
			ScheduleDay scheduleDay=new ScheduleDay {
				Appointments=Appointments.GetPeriodApptsTable(period.DateFrom,period.DateTo,0,false,new List<long>(period.PinnedAptNums),new List<long>(period.OpNums),new List<long>(period.ProvNums),
					allowRunQueryOnNoOps:false,includeVerifyIns:period.Parts.HasFlag(AppointmentPeriodParts.VerifyInsurance)),
				Employees=Schedules.GetPeriodEmployeeSchedTable(period.DateFrom,period.DateTo,period.ClinicNum),
				Providers=Schedules.GetPeriodProviderSchedTable(period.DateFrom,period.DateTo,period.ClinicNum),
				Schedule=Schedules.GetPeriodSchedule(period.DateFrom,period.DateTo,new List<long>(period.OpNums),false),
				WaitingRoom=Appointments.GetPeriodWaitingRoomTable(now),
				LabCasesOut=LabCases.GetForPeriod(period.DateFrom,period.DateTo,GetOpNumsOfClinic(period)).Count(x => x.DateTimeChecked.Year<=1880 && x.DateTimeRecd.Year<=1880),
			};
			scheduleDay.ApptFields=Appointments.GetApptFields(scheduleDay.Appointments);
			scheduleDay.PatFields=Appointments.GetPatFields(scheduleDay.Appointments.Rows.Cast<DataRow>().Select(x => PIn.Long(x["PatNum"].ToString())).Distinct().ToList());
			if(period.Parts.HasFlag(AppointmentPeriodParts.ProductionGoal)) {
				bool isByOps=PrefC.GetBool(PrefName.ApptModuleProductionUsesOps);
				scheduleDay.ProductionGoal=Providers.GetProductionGoalForProviders(isByOps ? new List<long>() : new List<long>(period.ProvNums),isByOps ? new List<long>(period.OpNums) : new List<long>(),
					period.DateFrom,period.DateTo);
			}
			return scheduleDay;
		}

		private static ScheduleDay AskDay(Period period,DateTime now) {
			AppointmentPeriodData appointmentPeriodData=AppointmentPeriodReads.Read(new AppointmentPeriodQuestion(period.DateFrom,period.DateTo) { ApptViewNum=period.ApptViewNum,ClinicNum=period.ClinicNum,
				PinnedAptNums=period.PinnedAptNums,Parts=period.Parts });
			return new ScheduleDay { Appointments=appointmentPeriodData.TableAppointments,ApptFields=appointmentPeriodData.TableApptFields,PatFields=appointmentPeriodData.TablePatFields,
				Employees=appointmentPeriodData.TableEmpSched,Providers=appointmentPeriodData.TableProvSched,Schedule=appointmentPeriodData.TableSchedule,WaitingRoom=appointmentPeriodData.GetWaitingRoom(now),
				ProductionGoal=appointmentPeriodData.ProductionGoal,LabCasesOut=appointmentPeriodData.CountLabCasesOut(GetOpNumsOfClinic(period)) };
		}

		///<summary>Null for all.</summary>
		private static List<long>? GetOpNumsOfClinic(Period period) {
			return PrefC.HasClinicsEnabled && period.ClinicNum>0 ? Operatories.GetOpsForClinic(period.ClinicNum).Select(x => x.OperatoryNum).ToList() : null;
		}
		#endregion The whole day

		#region What the window shows this user
		private static bool IsLimited(Userod userod) {
			return PrefC.HasClinicsEnabled && userod.ClinicIsRestricted;
		}

		private static HashSet<long> GetClinicNums(Userod userod) {
			return Clinics.GetForUserod(userod).Select(x => x.ClinicNum).ToHashSet();
		}

		private static HashSet<long> GetOpNums(Userod userod) {
			HashSet<long> hashSetClinicNums=GetClinicNums(userod);
			return Operatories.GetWhere(x => hashSetClinicNums.Contains(x.ClinicNum)).Select(x => x.OperatoryNum).ToHashSet();
		}

		///<summary>The module sorts them (RefreshAppointmentsIfNeeded). The birth date is given only when one of the practice's views shows it, to everybody then (the specification of getAppointmentPeriod).
		///</summary>
		private static void ShowAppointments(ReadTable readTable) {
			readTable.SortByNumber("AptNum");
			if(ApptViewItems.GetWhere(x => x.ElementDesc==EnumApptViewElement.Birthdate.GetDescription()).Count==0) {
				readTable.Change("Birthdate",x => DateTime.MinValue.ToShortDateString());
			}
		}

		///<summary>The program takes its column EmployeeNum, which only helps to build the table, out of it again, but not when the clinic has no employees. No screen reads it.</summary>
		private static void ShowEmployees(ReadTable readTable) {
			if(readTable.Rows.Count==0) {
				readTable.RemoveColumn("EmployeeNum");
			}
		}

		///<summary>A field whose value is NULL in the database is shown empty, as a row of the table has it.</summary>
		private static void ShowFields(ReadTable readTable) {
			readTable.Change("FieldValue",x => x??"");
		}

		///<summary>READS-S2, part B, 1: a user limited to clinics gets the waiting patients of their operatories. The program's read has no such limit; its screen filters.</summary>
		private static void ShowWaitingRoom(ReadTable readTable,Userod userod) {
			if(IsLimited(userod)) {
				HashSet<long> hashSetOpNums=GetOpNums(userod);
				readTable.RemoveWhere(x => !hashSetOpNums.Contains(PIn.Long(readTable.Get(x,"OpNum"))));
			}
		}

		///<summary>READS-S2, part B, 1: likewise the hours of the employees and providers of their clinics, and the notes and holidays of the practice and these clinics. And part D: "ops" has all operatories of
		///a provider's hours, where the program's read has only those asked for.</summary>
		private static void ShowSchedule(ReadTable readTable,Userod userod) {
			if(IsLimited(userod)) {
				HashSet<long> hashSetClinicNums=GetClinicNums(userod);
				HashSet<long> hashSetEmployeeNums=hashSetClinicNums.SelectMany(x => Employees.GetEmpsForClinic(x)).Select(x => x.EmployeeNum).ToHashSet();
				HashSet<long> hashSetProvNums=hashSetClinicNums.SelectMany(x => Providers.GetProvsForClinic(x)).Select(x => x.ProvNum).ToHashSet();
				readTable.RemoveWhere(x => {
					long GetNum(string column) => PIn.Long(readTable.Get(x,column));
					return GetNum("SchedType") switch {
						(long)ScheduleType.Practice => GetNum("ClinicNum")!=0 && !hashSetClinicNums.Contains(GetNum("ClinicNum")),
						(long)ScheduleType.Employee => !hashSetEmployeeNums.Contains(GetNum("EmployeeNum")),
						(long)ScheduleType.Provider => !hashSetProvNums.Contains(GetNum("ProvNum")),
						_ => false,
					};
				});
			}
			string typeProvider=((int)ScheduleType.Provider).ToString(CultureInfo.InvariantCulture);
			List<string?[]> listRows=readTable.Rows.Where(x => readTable.Get(x,"SchedType")==typeProvider).ToList();
			if(listRows.Count==0) {
				return;
			}
			using DataTable table=new DataConnection().GetTable("SELECT ScheduleNum,OperatoryNum FROM scheduleop WHERE ScheduleNum IN ("+string.Join(",",listRows.Select(x => PIn.Long(readTable.Get(x,"ScheduleNum"))))
				+") ORDER BY ScheduleNum,ScheduleOpNum");
			ILookup<string?,string> lookupOps=table.Rows.Cast<DataRow>().ToLookup(x => x["ScheduleNum"].ToString(),x => x["OperatoryNum"].ToString()!);
			int position=readTable.GetPosition("ops");
			listRows.ForEach(x => x[position]=string.Join(",",lookupOps[readTable.Get(x,"ScheduleNum")].Distinct()));
		}
		#endregion What the window shows this user
	}
}
