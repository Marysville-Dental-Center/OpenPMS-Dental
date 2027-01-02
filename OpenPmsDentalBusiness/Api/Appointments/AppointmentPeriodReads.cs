// READS-S2 (docs/specs/api-reads.md, section 15; docs/port-notes/READS-S2.md): the days of the schedule from getAppointmentPeriod, everything the Appointments module shows of them in one answer. The
// answer has facts; the words, colours and names are made here, column by column as Appointments.GetPeriodApptsTable makes them from the database, so that the schedule draws the same tables either way.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.AppointmentsArea {
	///<summary>What an answer has. The names are the specification's.</summary>
	[Flags]
	public enum AppointmentPeriodParts {
		None=0,
		Appointments=1,
		Schedules=2,
		Employees=4,
		Providers=8,
		LabCases=16,
		ProductionGoal=32,
		///<summary>With Appointments only.</summary>
		VerifyInsurance=64,
		WaitingRoom=128,
		///<summary>The active allergies and problems of the patients, for the copy of the schedule (ScheduleCopyKeeper). An API without the part refuses it.</summary>
		MedicalAlerts=256,
		///<summary>With Appointments only, and only of a server that has the feature (ImageShareCalls.IsServed).</summary>
		ReadyComparisons=512,
	}

	///<summary>One question for some days of the schedule. Two are equal when they ask the same.</summary>
	public sealed class AppointmentPeriodQuestion:IEquatable<AppointmentPeriodQuestion> {
		///<summary>The most operatories, and the most providers.</summary>
		public const int NUMS_MAX=500;
		public const int PINNED_MAX=100;
		private const string NAME_PARTS="Parts";
		public DateTime DateFrom { get; }
		public DateTime DateTo { get; }
		///<summary>The appointment view, whose operatories and providers the API knows itself; 0 is the view "none", null no view.</summary>
		public long? ApptViewNum { get; set; }
		///<summary>The clinic that the program shows, 0 for all or none. Sent with the view "none", for its operatories only; the hours of the staff are picked by it here.</summary>
		public long ClinicNum { get; set; }
		public IReadOnlyList<long> OperatoryNums { get; set; }=Array.Empty<long>();
		public IReadOnlyList<long> ProvNums { get; set; }=Array.Empty<long>();
		///<summary>The appointments on the pinboard, which come whatever their day.</summary>
		public IReadOnlyList<long> PinnedAptNums { get; set; }=Array.Empty<long>();
		public AppointmentPeriodParts Parts { get; set; }=AppointmentPeriodParts.Appointments|AppointmentPeriodParts.Schedules;

		public AppointmentPeriodQuestion(DateTime dateFrom,DateTime dateTo) {
			DateFrom=dateFrom.Date;
			DateTo=dateTo.Date;
		}

		///<summary>The same question with another pinboard.</summary>
		public AppointmentPeriodQuestion WithPinned(IReadOnlyList<long> pinnedAptNums) {
			return new AppointmentPeriodQuestion(DateFrom,DateTo) { ApptViewNum=ApptViewNum,ClinicNum=ClinicNum,OperatoryNums=OperatoryNums,ProvNums=ProvNums,PinnedAptNums=pinnedAptNums,Parts=Parts };
		}

		public bool Has(AppointmentPeriodParts appointmentPeriodParts) {
			return (Parts & appointmentPeriodParts)==appointmentPeriodParts;
		}

		///<summary>By the names of the specification. isWithSaved: with the appointment that a save is about to make ($Saved), for its header.</summary>
		public KeyValuePair<string,string>[] ToParameters(bool isWithSaved=false) {
			List<KeyValuePair<string,string>> listParameters=new List<KeyValuePair<string,string>> {
				KeyValuePair.Create("DateFrom",AppointmentCalls.ToDate(DateFrom)),
				KeyValuePair.Create("DateTo",AppointmentCalls.ToDate(DateTo)),
			};
			if(ApptViewNum!=null) {
				listParameters.Add(KeyValuePair.Create("ApptViewNum",AppointmentCalls.ToText(ApptViewNum.Value)));
				if(ApptViewNum==0 && ClinicNum!=0) {
					listParameters.Add(KeyValuePair.Create("ClinicNum",AppointmentCalls.ToText(ClinicNum)));
				}
			}
			void AddNums(string name,IEnumerable<string> values) {
				string text=string.Join(",",values);
				if(text!="") {
					listParameters.Add(KeyValuePair.Create(name,text));
				}
			}
			AddNums("OperatoryNums",Sort(OperatoryNums));
			AddNums("ProvNums",Sort(ProvNums));
			AddNums("PinnedAptNums",isWithSaved ? Sort(PinnedAptNums).Append(ApiNamedScreen.KEY_SAVED) : Sort(PinnedAptNums));
			listParameters.Add(KeyValuePair.Create(NAME_PARTS,string.Join(",",Enum.GetValues<AppointmentPeriodParts>().Where(x => x!=AppointmentPeriodParts.None && Has(x)))));
			return listParameters.ToArray();
		}

		private static IEnumerable<string> Sort(IEnumerable<long> enumerableNums) {
			return enumerableNums.Where(x => x>0).Distinct().OrderBy(x => x).Select(AppointmentCalls.ToText);
		}

		public ApiCall MakeCall() {
			return new ApiCall(ApiOperations.GetAppointmentPeriod) { Query=ToParameters() };
		}

		///<summary>As a save names it, so that its answer brings the schedule. isWithSaved: the save makes an appointment, which belongs on the pinboard. Null when no header holds it.</summary>
		public ApiNamedScreen? ToNamed(bool isWithSaved=false) {
			ApiNamedScreen apiNamedScreen=new ApiNamedScreen(ApiOperations.GetAppointmentPeriod,ToParameters(isWithSaved && PinnedAptNums.Count<PINNED_MAX),typeof(JsonObject));
			return apiNamedScreen.IsTooLong ? null : apiNamedScreen;
		}

		///<summary>What events are compared with. Who is waiting is today's, whatever days are shown. funcGetToday: the practice's day.</summary>
		public ApiScreenScope ToScope(Func<DateTime> funcGetToday) {
			//Parts is left out: what the specification compares only when it is sent (documents, definitions) is for the patients' pictures, which are not asked for.
			ApiScreenScope apiScreenScope=new ApiScreenScope(dateFirst:DateFrom,dateLast:DateTo).WithRequest(ToParameters().Select(x => x.Key).Where(x => x!=NAME_PARTS));
			return Has(AppointmentPeriodParts.WaitingRoom) ? apiScreenScope.WithDay(funcGetToday) : apiScreenScope;
		}

		private string GetText() {
			return ClinicNum+"&"+string.Join("&",ToParameters().Select(x => x.Key+"="+x.Value));
		}

		public bool Equals(AppointmentPeriodQuestion? other) {
			return other!=null && (ReferenceEquals(this,other) || GetText()==other.GetText());
		}

		public override bool Equals(object? obj) {
			return Equals(obj as AppointmentPeriodQuestion);
		}

		public override int GetHashCode() {
			return StringComparer.Ordinal.GetHashCode(GetText());
		}
	}

	///<summary>What the answer says of one appointment beside its row in the table.</summary>
	public sealed class AppointmentPeriodRow {
		///<summary>Of the drawing: whoever changes or saves it takes a Copy, which has the version too (ETagShown).</summary>
		public Appointment Appointment { get; }
		///<summary>As getAppointment answers it: a save can send it as If-Match without reading first.</summary>
		public string ETag { get; }
		///<summary>The codes of its procedures, for the length with another provider.</summary>
		public IReadOnlyList<long> CodeNums { get; }
		///<summary>The patient's, in minutes.</summary>
		public int AskToArriveEarly { get; }
		///<summary>The patient may not be scheduled.</summary>
		public bool IsSchedulingRestricted { get; }
		///<summary>As Appointments.GetEstPatientPortion.</summary>
		public decimal PatientPortion { get; }
		///<summary>As Appointments.IsRecallAppointment; null while the preference UnscheduledListNoRecalls is off: nobody asks then.</summary>
		public bool? IsRecallAppointment { get; }
		///<summary>The patient's picture, 0 for none.</summary>
		public long PictureDocNum { get; }

		internal AppointmentPeriodRow(Appointment appointment,AppointmentInPeriod appointmentInPeriod,AppointmentPeriodPatient? patient) {
			Appointment=appointment;
			ETag=appointmentInPeriod.ETag;
			appointment.ETagShown=appointmentInPeriod.ETag;
			CodeNums=appointmentInPeriod.CodeNums;
			AskToArriveEarly=patient?.AskToArriveEarly??0;
			IsSchedulingRestricted=patient?.IsSchedulingRestricted??false;
			PatientPortion=appointmentInPeriod.PatientPortion;
			IsRecallAppointment=appointmentInPeriod.IsRecallAppointment;
			PictureDocNum=patient?.PictureDocNum??0;
		}
	}

	///<summary>An answer, made into the tables that the schedule draws. It is made off the window's thread; afterwards only one thread uses it. A part that was not asked for has an empty table.</summary>
	public sealed class AppointmentPeriodData {
		private readonly IReadOnlyList<WaitingPatient> _listWaiting;
		private readonly IReadOnlyList<AppointmentPeriodLabCasesItem> _listLabCases;
		private readonly Dictionary<long,int> _dictReadyComparisons;
		public AppointmentPeriodQuestion Question { get; }
		///<summary>Operatories of the view that belong to another clinic than the user's: what is in them is not in the answer, so they are not empty.</summary>
		public IReadOnlyList<long> OperatoryNumsNotShown { get; }
		///<summary>As Appointments.GetPeriodApptsTable, by number.</summary>
		public DataTable TableAppointments { get; }
		public DataTable TableApptFields { get; }
		public DataTable TablePatFields { get; }
		public DataTable TableEmpSched { get; }
		public DataTable TableProvSched { get; }
		public DataTable TableSchedule { get; }
		public IReadOnlyDictionary<long,AppointmentPeriodRow> DictRows { get; }
		///<summary>Null when it was not asked for.</summary>
		public decimal? ProductionGoal { get; }

		///<summary>Throws ApiException when a part that was asked for is missing or cannot be read.</summary>
		public AppointmentPeriodData(AppointmentPeriodQuestion appointmentPeriodQuestion,JsonObject jsonObject):this(appointmentPeriodQuestion,ReadParts(jsonObject),jsonObject) {
		}

		internal static AppointmentPeriod ReadParts(JsonObject jsonObject) {
			try {
				return jsonObject.Deserialize<AppointmentPeriod>(ApiJson.Options)!;
			}
			catch(JsonException) {
				throw ApiRowValues.MakeInvalidAnswer(ApiOperations.GetAppointmentPeriod.OperationId,"a part");//the reason could quote a value
			}
		}

		private AppointmentPeriodData(AppointmentPeriodQuestion appointmentPeriodQuestion,AppointmentPeriod appointmentPeriod,JsonObject jsonObject) {
			string operationId=ApiOperations.GetAppointmentPeriod.OperationId;
			void CheckPart(AppointmentPeriodParts part,object? value) {
				if(appointmentPeriodQuestion.Has(part) && value==null) {
					throw ApiRowValues.MakeInvalidAnswer(operationId,part.ToString());//missing is not empty
				}
			}
			CheckPart(AppointmentPeriodParts.Appointments,appointmentPeriod.Appointments);
			CheckPart(AppointmentPeriodParts.Appointments,appointmentPeriod.Patients);
			CheckPart(AppointmentPeriodParts.Schedules,appointmentPeriod.Schedules);
			CheckPart(AppointmentPeriodParts.Employees,appointmentPeriod.Employees);
			CheckPart(AppointmentPeriodParts.Providers,appointmentPeriod.Providers);
			CheckPart(AppointmentPeriodParts.LabCases,appointmentPeriod.LabCases);
			CheckPart(AppointmentPeriodParts.ProductionGoal,appointmentPeriod.ProductionGoal);
			CheckPart(AppointmentPeriodParts.WaitingRoom,appointmentPeriod.WaitingRoom);
			CheckPart(AppointmentPeriodParts.ReadyComparisons,appointmentPeriod.ReadyComparisons);
			_dictReadyComparisons=(appointmentPeriod.ReadyComparisons??new List<AppointmentPeriodReadyComparisonsItem>()).ToDictionary(x => x.PatNum,x => x.Count);
			Question=appointmentPeriodQuestion;
			OperatoryNumsNotShown=appointmentPeriod.OperatoriesNotShown??new List<long>();
			ProductionGoal=appointmentPeriod.ProductionGoal;
			_listWaiting=appointmentPeriod.WaitingRoom??new List<WaitingPatient>();
			_listLabCases=appointmentPeriod.LabCases??new List<AppointmentPeriodLabCasesItem>();
			List<AppointmentInPeriod> listAppointments=appointmentPeriod.Appointments??new List<AppointmentInPeriod>();
			List<AppointmentPeriodPatient> listPatients=appointmentPeriod.Patients??new List<AppointmentPeriodPatient>();
			List<Appointment> listAppointmentRows=AppointmentPeriodTables.ReadRows<Appointment>(jsonObject["Appointments"],operationId);
			Dictionary<long,AppointmentPeriodPatient> dictPatients=listPatients.ToDictionary(x => x.PatNum);
			Dictionary<long,AppointmentPeriodRow> dictRows=new Dictionary<long,AppointmentPeriodRow>();
			for(int i=0;i<listAppointments.Count;i++) {
				dictPatients.TryGetValue(listAppointmentRows[i].PatNum,out AppointmentPeriodPatient? patient);
				dictRows[listAppointmentRows[i].AptNum]=new AppointmentPeriodRow(listAppointmentRows[i],listAppointments[i],patient);
			}
			DictRows=dictRows;
			TableAppointments=AppointmentPeriodTables.MakeAppointments(listAppointments,listAppointmentRows,dictPatients,appointmentPeriodQuestion.Has(AppointmentPeriodParts.VerifyInsurance));
			TableApptFields=AppointmentPeriodTables.MakeFields("ApptFields","AptNum",listAppointments.Select(x => (x.AptNum??0,x.ApptFields)));
			TablePatFields=AppointmentPeriodTables.MakeFields("PatFields","PatNum",listPatients.Select(x => (x.PatNum,x.PatFields)));
			//as the program does it, hours are for a single day
			bool isOneDay=appointmentPeriodQuestion.DateFrom==appointmentPeriodQuestion.DateTo;
			TableEmpSched=AppointmentPeriodTables.MakeEmpSched(isOneDay ? appointmentPeriod.Employees : null,appointmentPeriodQuestion.ClinicNum);
			TableProvSched=AppointmentPeriodTables.MakeProvSched(isOneDay ? appointmentPeriod.Providers : null,appointmentPeriodQuestion.ClinicNum);
			TableSchedule=AppointmentPeriodTables.MakeSchedule(AppointmentPeriodTables.ReadRows<Schedule>(jsonObject["Schedules"],operationId),appointmentPeriod.Schedules);
		}

		///<summary>For a window that has no answer: every table with its columns and no row.</summary>
		public static AppointmentPeriodData MakeEmpty(AppointmentPeriodQuestion appointmentPeriodQuestion) {
			return new AppointmentPeriodData(new AppointmentPeriodQuestion(appointmentPeriodQuestion.DateFrom,appointmentPeriodQuestion.DateTo) { Parts=AppointmentPeriodParts.None },new AppointmentPeriod(),new JsonObject());
		}

		///<summary>How many before and afters of a patient are ready and not shared yet.</summary>
		public int GetCountReadyComparisons(long patNum) {
			return _dictReadyComparisons.TryGetValue(patNum,out int count) ? count : 0;
		}

		///<summary>The lab cases not back yet. opNums: of these operatories; null for all.</summary>
		public int CountLabCasesOut(IEnumerable<long>? opNums) {
			HashSet<long>? hashSetOpNums=opNums?.ToHashSet();
			return _listLabCases.Where(x => hashSetOpNums==null || hashSetOpNums.Contains(x.OperatoryNum??0)).Sum(x => x.NotReceived);
		}

		///<summary>Who is waiting at that moment and how long, as Appointments.GetPeriodWaitingRoomTable. dateTimeNow: the practice's time by the API's clock, not this computer's. Somebody whose arrival is
		///entered for later today is in the answer already, and is shown from then on.</summary>
		public DataTable GetWaitingRoom(DateTime dateTimeNow) {
			return AppointmentPeriodTables.MakeWaitingRoom(_listWaiting,dateTimeNow);
		}
	}

	public static class AppointmentPeriodReads {
		///<summary>For a screen, off the window's thread. An answer without a body: what is shown is still right (304). Throws ApiException.</summary>
		public static async Task<ApiScreenAnswer<AppointmentPeriodData>> ReadAsync(AppointmentPeriodQuestion appointmentPeriodQuestion,ApiScreenQuestion apiScreenQuestion,CancellationToken cancellationToken) {
			ApiCall apiCall=appointmentPeriodQuestion.MakeCall();
			apiCall.IsBackground=apiScreenQuestion.Why==ApiScreenWhy.ByItself;
			return await ApiScreenReads.ReadAsync(apiCall,apiScreenQuestion,x => new AppointmentPeriodData(appointmentPeriodQuestion,x),cancellationToken).ConfigureAwait(false);
		}

		///<summary>What a save brought. Null: not to be used. The appointment that a save made is on the pinboard of the question, by its number now.</summary>
		public static ApiScreenAnswer<AppointmentPeriodData>? ReadSaved(AppointmentPeriodQuestion appointmentPeriodQuestion,ApiNamedScreenAnswer apiNamedScreenAnswer) {
			return ApiScreenReads.ReadSaved(apiNamedScreenAnswer,x => new AppointmentPeriodData(appointmentPeriodQuestion,x));
		}

		///<summary>The practice's time by the API's clock, which counts the minutes that somebody waits; by this computer's before the event stream has said it.</summary>
		public static DateTime GetNow() {
			return FuncGetNowOverride?.Invoke()??PracticeClock.FromApi(ApiConnection.GetEvents()?.GetNow()??DateTimeOffset.Now);
		}

		///<summary>Tests only.</summary>
		public static Func<DateTime>? FuncGetNowOverride { get; set; }

		///<summary>The same on the caller's thread, for the business methods, which have no other way. Throws ApiException.</summary>
		public static AppointmentPeriodData Read(AppointmentPeriodQuestion appointmentPeriodQuestion) {
			return new AppointmentPeriodData(appointmentPeriodQuestion,AppointmentCalls.Send<JsonObject>(appointmentPeriodQuestion.MakeCall()).Value!);
		}

		#region Behind the program's methods
		///<summary>Appointments.GetPeriodApptsTable. An appointment alone, and those of a pinboard, come whatever their day.</summary>
		internal static DataTable GetPeriodApptsTable(DateTime dateStart,DateTime dateEnd,long aptNum,List<long>? listAptNumsPin,List<long>? listOpNums,List<long>? listProvNums,bool isAllWithoutOps,bool isVerifyIns) {
			AppointmentPeriodParts parts=AppointmentPeriodParts.Appointments|(isVerifyIns ? AppointmentPeriodParts.VerifyInsurance : AppointmentPeriodParts.None);
			bool isWithDays=aptNum==0 && dateStart.Year>1880;
			if(!isWithDays) {
				dateStart=dateEnd=DateTime.Today;//the API wants a day, and without an operatory it answers with the pinned ones alone
			}
			long[] arrayOpNums=isWithDays ? GetOpNums(listOpNums,isAllWithoutOps) : Array.Empty<long>();
			long[] arrayProvNums=isWithDays ? listProvNums?.ToArray()??Array.Empty<long>() : Array.Empty<long>();
			long[] arrayPinned=aptNum>0 ? new[] { aptNum } : listAptNumsPin?.Distinct().ToArray()??Array.Empty<long>();
			if(arrayOpNums.Length==0 && arrayPinned.Length==0) {
				return AppointmentPeriodTables.MakeAppointments(new List<AppointmentInPeriod>(),new List<Appointment>(),new Dictionary<long,AppointmentPeriodPatient>(),false);//a view without operatories shows none
			}
			//Providers without operatories are asked for in all operatories: the API gives nothing without one.
			HashSet<long>? hashSetProvNums=isWithDays && isAllWithoutOps && (listOpNums==null || listOpNums.Count==0) && arrayProvNums.Length>0 ? arrayProvNums.ToHashSet() : null;
			DataTable? table=null;
			HashSet<string> hashSetAptNums=new HashSet<string>(StringComparer.Ordinal);
			foreach(AppointmentPeriodQuestion question in Split(dateStart,dateEnd,arrayOpNums,arrayProvNums,arrayPinned,parts)) {
				DataTable tableOne=Read(question).TableAppointments;
				table??=tableOne.Clone();
				foreach(DataRow dataRow in tableOne.Rows.Cast<DataRow>().Where(x => hashSetAptNums.Add(x["AptNum"].ToString()!) && (hashSetProvNums==null || arrayPinned.Contains(GetNum(x,"AptNum"))
					|| hashSetProvNums.Contains(GetNum(x,"ProvNum")) || hashSetProvNums.Contains(GetNum(x,"ProvHyg")))))
				{
					table.ImportRow(dataRow);
				}
			}
			return table!;
		}

		private static long GetNum(DataRow dataRow,string columnName) {
			return PIn.Long(dataRow[columnName].ToString());
		}

		///<summary>Schedules.GetPeriodSchedule.</summary>
		internal static DataTable GetPeriodSchedule(DateTime dateStart,DateTime dateEnd,List<long>? listOpNums,bool isAllWithoutOps) {
			long[] arrayOpNums=GetOpNums(listOpNums,isAllWithoutOps);
			if(arrayOpNums.Length==0) {
				return Schedules.MakePeriodScheduleTable();
			}
			DataTable? table=null;
			HashSet<string> hashSetScheduleNums=new HashSet<string>(StringComparer.Ordinal);
			foreach(AppointmentPeriodQuestion question in Split(dateStart,dateEnd,arrayOpNums,Array.Empty<long>(),Array.Empty<long>(),AppointmentPeriodParts.Schedules)) {
				DataTable tableOne=Read(question).TableSchedule;
				table??=tableOne.Clone();
				foreach(DataRow dataRow in tableOne.Rows.Cast<DataRow>().Where(x => hashSetScheduleNums.Add(x["ScheduleNum"].ToString()!))) {
					table.ImportRow(dataRow);
				}
			}
			return table!;
		}

		///<summary>Schedules.GetPeriodEmployeeSchedTable and GetPeriodProviderSchedTable, which have rows for a single day only.</summary>
		internal static DataTable GetHours(DateTime dateStart,DateTime dateEnd,long clinicNum,bool isProviders) {
			if(dateStart.Date!=dateEnd.Date) {
				return isProviders ? AppointmentPeriodTables.MakeProvSched(null,clinicNum) : AppointmentPeriodTables.MakeEmpSched(null,clinicNum);
			}
			AppointmentPeriodData appointmentPeriodData=Read(new AppointmentPeriodQuestion(dateStart,dateEnd) { ClinicNum=clinicNum,
				Parts=isProviders ? AppointmentPeriodParts.Providers : AppointmentPeriodParts.Employees });
			return isProviders ? appointmentPeriodData.TableProvSched : appointmentPeriodData.TableEmpSched;
		}

		///<summary>Appointments.GetPeriodWaitingRoomTable.</summary>
		internal static DataTable GetWaitingRoom() {
			return AppointmentPeriodTables.MakeWaitingRoom(AppointmentCalls.Send<WaitingRoom>(new ApiCall(ApiOperations.GetWaitingRoom)).Value!.Items,GetNow());
		}

		///<summary>Appointments.GetApptFieldsByApptNums.</summary>
		internal static DataTable GetApptFields(List<long> listAptNums) {
			DataTable table=AppointmentPeriodTables.MakeFields("ApptFields","AptNum",Array.Empty<(long,List<AppointmentPeriodField>)>());
			long[] arrayAptNums=listAptNums.Where(x => x>0).Distinct().ToArray();
			if(arrayAptNums.Length==0) {
				return table;
			}
			foreach(AppointmentPeriodQuestion question in Split(DateTime.Today,DateTime.Today,Array.Empty<long>(),Array.Empty<long>(),arrayAptNums,AppointmentPeriodParts.Appointments)) {
				table.Merge(Read(question).TableApptFields);
			}
			return table;
		}

		///<summary>Appointments.GetPatFields.</summary>
		internal static DataTable GetPatFields(List<long> listPatNums) {
			return AppointmentPeriodTables.MakeFields("PatFields","PatNum",ApiRows.List<PatField>(new PatFieldFilter { PatNums=listPatNums.Where(x => x>0).Distinct().ToList() })
				.Select(x => (x.PatNum,new List<AppointmentPeriodField> { new AppointmentPeriodField { FieldName=x.FieldName,FieldValue=x.FieldValue } })));
		}

		///<summary>UserodApptViews.GetOneForUserAndClinic. Null also when the API gives no answer: the schedule then opens with this computer's view, as for a user who has none yet.</summary>
		internal static UserodApptView? GetUserView(long userNum,long clinicNum) {
			AppointmentSetupSaves.WaitForUserView(TimeSpan.FromSeconds(2));//a window that stored a view asks for it right after
			ApiCall apiCall=new ApiCall(ApiOperations.ListUserodApptViews) { Query=new[] { KeyValuePair.Create("ClinicNum",AppointmentCalls.ToText(clinicNum)),
				KeyValuePair.Create("UserNum",AppointmentCalls.ToText(userNum)) } };
			try {
				ApiUserodApptView? apiUserodApptView=AppointmentCalls.Send<UserodApptViewList>(apiCall).Value!.Items.Find(x => x.UserNum==userNum && (x.ClinicNum??0)==clinicNum);
				return apiUserodApptView==null ? null : new UserodApptView { UserodApptViewNum=apiUserodApptView.UserodApptViewNum??0,UserNum=userNum,ClinicNum=clinicNum,
					ApptViewNum=apiUserodApptView.ApptViewNum??0 };
			}
			catch(ApiException ex) {
				ApiLog.Write("The schedule's last view of user "+userNum.ToString(CultureInfo.InvariantCulture)+" was not read: "+ex.ToLogLine());
				return null;
			}
		}

		///<summary>All operatories, also the hidden ones, stand for "whatever the operatory"; those of a view otherwise.</summary>
		private static long[] GetOpNums(List<long>? listOpNums,bool isAllWithoutOps) {
			return isAllWithoutOps && (listOpNums==null || listOpNums.Count==0) ? Operatories.GetWhere(x => true).Select(x => x.OperatoryNum).ToArray() : listOpNums?.ToArray()??Array.Empty<long>();
		}

		///<summary>One question, or several when a list is longer than the API takes; at least one, also when nothing can be found.</summary>
		private static IEnumerable<AppointmentPeriodQuestion> Split(DateTime dateStart,DateTime dateEnd,long[] arrayOpNums,long[] arrayProvNums,long[] arrayPinned,AppointmentPeriodParts parts) {
			long[][] arrayOps=arrayOpNums.Chunk(AppointmentPeriodQuestion.NUMS_MAX).ToArray();
			long[][] arrayProvs=arrayProvNums.Chunk(AppointmentPeriodQuestion.NUMS_MAX).ToArray();
			long[][] arrayPins=arrayPinned.Chunk(AppointmentPeriodQuestion.PINNED_MAX).ToArray();
			int countDays=arrayOps.Length==0 ? 0 : Math.Max(arrayOps.Length,arrayProvs.Length);
			for(int i=0;i<Math.Max(1,Math.Max(countDays,arrayPins.Length));i++) {
				yield return new AppointmentPeriodQuestion(dateStart,dateEnd) {
					OperatoryNums=i<countDays ? arrayOps[Math.Min(i,arrayOps.Length-1)] : Array.Empty<long>(),ProvNums=arrayProvs.ElementAtOrDefault(i)??Array.Empty<long>(),
					PinnedAptNums=arrayPins.ElementAtOrDefault(i)??Array.Empty<long>(),Parts=parts };
			}
		}
		#endregion Behind the program's methods
	}
}
