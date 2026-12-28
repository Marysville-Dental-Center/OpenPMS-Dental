// The schedule copy (docs/specs/schedule-copy.md, sections 1, 3 and 6): when it is made, of which days, when it is thrown away, its settings, and who may be shown it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Xml;
using System.Xml.Linq;
using CodeBase;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Softphone;

namespace OpenPmsDentalBusiness.Api.AppointmentsArea {
	///<summary>The practice's settings of the copy, in forksetting. A database without the rows reads as the defaults.</summary>
	public sealed class ScheduleCopySettings {
		public const string KEY_ON="ScheduleCopyOn";
		public const string KEY_MINUTES="ScheduleCopyMinutes";
		public const string KEY_DAYS_AHEAD="ScheduleCopyDaysAhead";
		public const int MINUTES_MIN=5;
		public const int MINUTES_MAX=240;
		public const int DAYS_AHEAD_MIN=1;
		public const int DAYS_AHEAD_MAX=5;
		///<summary>The security log's name for these settings.</summary>
		private const string LOG_PREFIX="Appts - General preferences";

		public bool IsOn { get; set; }=true;
		public int Minutes { get; set; }=15;
		///<summary>So many open days after today.</summary>
		public int DaysAhead { get; set; }=1;

		public static ScheduleCopySettings FromCache() {
			ScheduleCopySettings scheduleCopySettings=new ScheduleCopySettings();
			scheduleCopySettings.IsOn=(ForkSettings.GetCachedOrDefault(KEY_ON,"1")??"").Trim()!="0";
			scheduleCopySettings.Minutes=ReadNumber(KEY_MINUTES,scheduleCopySettings.Minutes,MINUTES_MIN,MINUTES_MAX);
			scheduleCopySettings.DaysAhead=ReadNumber(KEY_DAYS_AHEAD,scheduleCopySettings.DaysAhead,DAYS_AHEAD_MIN,DAYS_AHEAD_MAX);
			return scheduleCopySettings;
		}

		private static int ReadNumber(string key,int valueDefault,int min,int max) {
			return int.TryParse(ForkSettings.GetCachedOrDefault(key,""),NumberStyles.None,CultureInfo.InvariantCulture,out int value) ? Math.Clamp(value,min,max) : valueDefault;
		}

		public static bool Save(string key,string value) {
			return ForkSettings.Save(new List<ForkSetting> { new ForkSetting { SettingKey=key,SettingValue=value } },EnumPermType.Setup,LOG_PREFIX).Count>0;
		}
	}

	///<summary>Whether this Windows user's computer keeps a copy at all: a computer that several people use under one Windows account may not want one.</summary>
	public static class ScheduleCopyComputerSetting {
		private const string FILE_NAME="schedulecopy.xml";
		private const string ROOT="ScheduleCopy";
		private const string NAME_OFF="Off";

		private static string GetPath() {
			return Path.Combine(ScheduleCopyFiles.GetFolder(),FILE_NAME);
		}

		///<summary>False when nothing was saved. A file that cannot be read counts as off: somebody turned it off once.</summary>
		public static bool IsOff() {
			try {
				return File.Exists(GetPath()) && SoftphoneXml.Child(SoftphoneXml.Load(GetPath(),4096,ROOT),NAME_OFF).Trim()!="false";
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException || ex is XmlException || ex is InvalidDataException) {
				ApiLog.Write("Schedule copy: this computer's setting could not be read ("+ex.GetType().Name+"); it keeps no copy.");
				return true;
			}
		}

		///<summary>Throws IOException or UnauthorizedAccessException.</summary>
		public static void Save(bool isOff) {
			Directory.CreateDirectory(ScheduleCopyFiles.GetFolder());
			SoftphoneXml.Save(GetPath(),new XElement(ROOT,new XElement(NAME_OFF,isOff ? "true" : "false")));
		}
	}

	///<summary>Who is signed in to Open PMS, for the copy.</summary>
	public sealed class ScheduleCopyUser {
		public long UserNum { get; set; }
		///<summary>Another number is another sign-in.</summary>
		public long GenerationSignIn { get; set; }
		///<summary>They may see the schedule, and the copy is on for the practice and this computer.</summary>
		public bool IsAllowed { get; set; }
		///<summary>They may see birth dates (Patients.IsBirthdateHidden). Without it the copy has none.</summary>
		public bool IsBirthdateShown { get; set; }
		///<summary>The operatories of the clinics that the user is limited to. Null for no limit: every operatory that is not hidden.</summary>
		public IReadOnlyList<long>? OperatoryNums { get; set; }
	}

	///<summary>Makes the copy new while the program runs. One thread calls Step, often; it asks the API only when it is time.</summary>
	public sealed class ScheduleCopyKeeper {
		///<summary>The next open day is looked for up to here.</summary>
		public const int DAYS_SEARCHED_MAX=14;
		///<summary>The longest question of getAppointmentPeriod, in days after its first.</summary>
		private const int DAYS_QUESTION_MAX=6;
		private static readonly TimeSpan _timeSpanAfterFailure=TimeSpan.FromMinutes(2);
		private readonly ScheduleCopyStore _scheduleCopyStore;
		private readonly Func<ApiCall,ApiResponse<JsonObject>> _funcSend;
		private readonly Func<DateTime> _funcGetNow;
		private readonly Func<ScheduleCopyUser?> _funcGetUser;
		private readonly Func<long,bool> _funcIsForWindowsUser;
		private readonly Func<ScheduleCopySettings> _funcGetSettings;
		private ScheduleCopyUser? _scheduleCopyUser;
		private DateTime _dateTimeSignedIn;
		private DateTime _dateTimeTried;
		private DateTime _dateTimeNext;
		///<summary>The API refused the part of the allergies and problems; not asked for again in this sign-in.</summary>
		private bool _isWithoutAlerts;
		///<summary>Of the last copy: the next one asks up to there at once.</summary>
		private DateTime _dateLast;
		///<summary>The last answers, by question, so that the API can say that nothing changed.</summary>
		private Dictionary<AppointmentPeriodQuestion,(string eTag,ScheduleCopyDays scheduleCopyDays)> _dictAnswers=new Dictionary<AppointmentPeriodQuestion,(string,ScheduleCopyDays)>();

		///<param name="funcSend">In the signed-in user's session. Throws ApiException.</param>
		///<param name="funcGetNow">The practice's time.</param>
		///<param name="funcGetUser">Null while nobody is signed in.</param>
		///<param name="funcIsForWindowsUser">Whether the Windows user is the one linked to this UserNum. It may ask the domain.</param>
		public ScheduleCopyKeeper(ScheduleCopyStore scheduleCopyStore,Func<ApiCall,ApiResponse<JsonObject>> funcSend,Func<DateTime> funcGetNow,Func<ScheduleCopyUser?> funcGetUser,
			Func<long,bool> funcIsForWindowsUser,Func<ScheduleCopySettings> funcGetSettings)
		{
			_scheduleCopyStore=scheduleCopyStore;
			_funcSend=funcSend;
			_funcGetNow=funcGetNow;
			_funcGetUser=funcGetUser;
			_funcIsForWindowsUser=funcIsForWindowsUser;
			_funcGetSettings=funcGetSettings;
		}

		///<summary>Whatever is due now: throws away a copy that is over, or that the signed-in user is not for or may not have, and makes a new one.</summary>
		public void Step() {
			DateTime dateTimeNow=_funcGetNow();
			ScheduleCopyUser? scheduleCopyUser=_funcGetUser();
			if(scheduleCopyUser==null) {//nobody is signed in: the copy stays for its user
				Forget();
				_scheduleCopyStore.Read(dateTimeNow);//throws away one that is over
				return;
			}
			if(!scheduleCopyUser.IsAllowed) {
				Forget();
				_scheduleCopyStore.Delete();
				return;
			}
			if(_scheduleCopyUser==null || _scheduleCopyUser.UserNum!=scheduleCopyUser.UserNum || _scheduleCopyUser.GenerationSignIn!=scheduleCopyUser.GenerationSignIn) {
				Forget();
				_scheduleCopyUser=scheduleCopyUser;
				_dateTimeSignedIn=dateTimeNow;
				ScheduleCopy? scheduleCopyKept=_scheduleCopyStore.Read(dateTimeNow);
				if(scheduleCopyKept!=null && scheduleCopyKept.UserNum!=scheduleCopyUser.UserNum) {
					_scheduleCopyStore.Delete();
				}
			}
			else if(_scheduleCopyUser.IsBirthdateShown!=scheduleCopyUser.IsBirthdateShown) {//made new at once, and from whole answers: "unchanged" would keep what was made for the other
				_scheduleCopyUser=scheduleCopyUser;
				_dictAnswers=new Dictionary<AppointmentPeriodQuestion,(string,ScheduleCopyDays)>();
				_dateTimeNext=dateTimeNow;
			}
			ScheduleCopySettings scheduleCopySettings=_funcGetSettings();
			TimeSpan timeSpanBetween=TimeSpan.FromMinutes(scheduleCopySettings.Minutes);
			bool isNewDay=_dateTimeTried.Date!=dateTimeNow.Date;
			if(!isNewDay && dateTimeNow<_dateTimeNext && _dateTimeNext-dateTimeNow<=timeSpanBetween) {
				return;
			}
			_dateTimeTried=dateTimeNow;
			_dateTimeNext=dateTimeNow+_timeSpanAfterFailure;
			try {
				Copy(scheduleCopyUser,scheduleCopySettings,dateTimeNow);
				_dateTimeNext=dateTimeNow+timeSpanBetween;
			}
			catch(ApiException ex) {//the copy that is there stays, with its time
				ApiLog.Write("Schedule copy: not made now: "+ex.ToLogLine());
			}
			finally {
				_scheduleCopyStore.Read(dateTimeNow);
			}
		}

		private void Forget() {
			_scheduleCopyUser=null;
			_dateTimeTried=DateTime.MinValue;
			_dateTimeNext=DateTime.MinValue;
			_dateLast=DateTime.MinValue;
			_isWithoutAlerts=false;
			_dictAnswers=new Dictionary<AppointmentPeriodQuestion,(string,ScheduleCopyDays)>();
		}

		private void Copy(ScheduleCopyUser scheduleCopyUser,ScheduleCopySettings scheduleCopySettings,DateTime dateTimeNow) {
			DateTime dateToday=dateTimeNow.Date;
			DateTime dateEnd=dateToday.AddDays(DAYS_SEARCHED_MAX);
			Dictionary<AppointmentPeriodQuestion,(string,ScheduleCopyDays)> dictAnswers=new Dictionary<AppointmentPeriodQuestion,(string,ScheduleCopyDays)>();
			List<ScheduleCopyDay> listDays=new List<ScheduleCopyDay>();
			DateTime dateFrom=dateToday;
			DateTime dateTo=_dateLast>dateToday ? _dateLast : dateToday.AddDays(scheduleCopySettings.DaysAhead);
			while(dateFrom<=dateEnd && listDays.Count<=scheduleCopySettings.DaysAhead) {
				dateTo=new[] { dateTo,dateFrom.AddDays(DAYS_QUESTION_MAX),dateEnd }.Min();
				Dictionary<AppointmentPeriodQuestion,(string eTag,ScheduleCopyDays scheduleCopyDays)> dictOfDays;
				try {
					dictOfDays=MakeQuestions(dateFrom,dateTo,scheduleCopyUser.OperatoryNums).ToDictionary(x => x,x => Ask(x,scheduleCopyUser.IsBirthdateShown));
				}
				catch(ApiException ex) when(!_isWithoutAlerts && (ex.Status==400 || ex.Status==422)) {
					ApiLog.Write("Schedule copy: made without the names of allergies and problems, which this OpenPMS API does not give: "+ex.ToLogLine());
					_isWithoutAlerts=true;
					dictOfDays=MakeQuestions(dateFrom,dateTo,scheduleCopyUser.OperatoryNums).ToDictionary(x => x,x => Ask(x,scheduleCopyUser.IsBirthdateShown));
				}
				foreach(KeyValuePair<AppointmentPeriodQuestion,(string,ScheduleCopyDays)> answer in dictOfDays) {
					dictAnswers[answer.Key]=answer.Value;
				}
				List<ScheduleCopyDays> listOfDays=dictOfDays.Values.Select(x => x.scheduleCopyDays).ToList();
				for(DateTime date=dateFrom;date<=dateTo && listDays.Count<=scheduleCopySettings.DaysAhead;date=date.AddDays(1)) {
					if(date==dateToday || listOfDays.Exists(x => x.IsOpen(date))) {
						listDays.Add(ScheduleCopyDays.Get(listOfDays,date));
					}
				}
				dateFrom=dateTo.AddDays(1);
				dateTo=_dateLast>=dateFrom ? _dateLast : dateEnd;
			}
			ScheduleCopyUser? scheduleCopyUserNow=_funcGetUser();
			if(scheduleCopyUserNow==null || !scheduleCopyUserNow.IsAllowed || scheduleCopyUserNow.UserNum!=scheduleCopyUser.UserNum || scheduleCopyUserNow.GenerationSignIn!=scheduleCopyUser.GenerationSignIn
				|| scheduleCopyUserNow.IsBirthdateShown!=scheduleCopyUser.IsBirthdateShown)
			{
				return;//signed off, or another right, while it was asked for: the next step looks again
			}
			_dictAnswers=dictAnswers;
			_dateLast=listDays.Max(x => x.Date);
			List<string> listOperatoriesNotShown=dictAnswers.Values.SelectMany(x => x.Item2.OperatoryNumsNotShown).Distinct().Select(x => Operatories.GetOperatory(x)?.OpName??"").Where(x => x!="").ToList();
			_scheduleCopyStore.Write(new ScheduleCopy { CopiedAt=dateTimeNow,UserNum=scheduleCopyUser.UserNum,SignedInAt=_dateTimeSignedIn,IsForWindowsUser=_funcIsForWindowsUser(scheduleCopyUser.UserNum),
				Days=listDays,OperatoriesNotShown=listOperatoriesNotShown },dateTimeNow);
		}

		///<summary>For every operatory that the user may see, whatever view and clinic their schedule shows: the view "none" of all clinics, whose operatories the API knows; for a user who is limited to clinics their
		///operatories by number, in several questions when there are more than one takes. Without either, the API answers with no appointments at all.</summary>
		private IEnumerable<AppointmentPeriodQuestion> MakeQuestions(DateTime dateFrom,DateTime dateTo,IReadOnlyList<long>? operatoryNums) {
			AppointmentPeriodParts appointmentPeriodParts=AppointmentPeriodParts.Appointments|AppointmentPeriodParts.Schedules|(_isWithoutAlerts ? AppointmentPeriodParts.None : AppointmentPeriodParts.MedicalAlerts);
			if(operatoryNums==null) {
				return new[] { new AppointmentPeriodQuestion(dateFrom,dateTo) { ApptViewNum=0,Parts=appointmentPeriodParts } };
			}
			return operatoryNums.Where(x => x>0).Distinct().OrderBy(x => x).Chunk(AppointmentPeriodQuestion.NUMS_MAX).DefaultIfEmpty(Array.Empty<long>())
				.Select(x => new AppointmentPeriodQuestion(dateFrom,dateTo) { OperatoryNums=x,Parts=appointmentPeriodParts }).ToList();
		}

		///<summary>As the program's schedule: nothing of an operatory that is hidden, or of a clinic that is not the user's.</summary>
		private static bool IsOpShown(AppointmentPeriodQuestion appointmentPeriodQuestion,long operatoryNum) {
			if(appointmentPeriodQuestion.ApptViewNum==null) {
				return appointmentPeriodQuestion.OperatoryNums.Contains(operatoryNum);
			}
			return operatoryNum>0 && Operatories.GetOperatory(operatoryNum)?.IsHidden!=true;
		}

		private (string,ScheduleCopyDays) Ask(AppointmentPeriodQuestion appointmentPeriodQuestion,bool isBirthdateShown) {
			ApiCall apiCall=appointmentPeriodQuestion.MakeCall();
			apiCall.IsBackground=true;//the program asks by itself: nobody opened a patient's record
			bool isKnown=_dictAnswers.TryGetValue(appointmentPeriodQuestion,out (string eTag,ScheduleCopyDays scheduleCopyDays) answer) && answer.eTag!="";
			if(isKnown) {
				apiCall.IfNoneMatch=answer.eTag;
			}
			ApiResponse<JsonObject> apiResponse=_funcSend(apiCall);
			if(apiResponse.IsUnchanged && isKnown) {
				return answer;
			}
			if(apiResponse.Value==null) {
				throw ApiRowValues.MakeInvalidAnswer(apiCall.Operation.OperationId,"a body");
			}
			return (apiResponse.ETag,new ScheduleCopyDays(apiResponse.Value,x => IsOpShown(appointmentPeriodQuestion,x),isBirthdateShown));
		}
	}

	///<summary>The copy of this computer, for the program.</summary>
	public static class ScheduleCopies {
		///<summary>Whether the copy may be printed at all (decided by the owner; schedule-copy.md, section 9). The one place in the code.</summary>
		public static bool IsPrintAllowed => true;

		///<summary>Whether this build reads the schedule through the API, without which there is no copy.</summary>
		public static bool IsInThisBuild() {
			return ApiRouting.IsReadInThisBuild(ApiArea.Appointments);
		}

		private static string GetPractice() {
			return ApiConnection.GetAddressText();
		}

		public static ScheduleCopyStore GetStore() {
			return new ScheduleCopyStore(ScheduleCopyFiles.GetFolder(),GetPractice());
		}

		public static ScheduleCopyUses GetUses() {
			return new ScheduleCopyUses(ScheduleCopyFiles.GetFolder(),GetPractice());
		}

		public static ScheduleCopyKeeper MakeKeeper() {
			return new ScheduleCopyKeeper(GetStore(),x => SetupLists.SetupListCalls.GetSession().Send<JsonObject>(x),AppointmentPeriodReads.GetNow,GetUser,IsForWindowsUser,ScheduleCopySettings.FromCache);
		}

		private static ScheduleCopyUser? GetUser() {
			Userod? userod=Security.CurUser;
			if(userod==null || !Security.IsUserLoggedIn) {
				return null;
			}
			return new ScheduleCopyUser { UserNum=userod.UserNum,GenerationSignIn=ApiConnection.GetGenerationSignIn(),
				IsAllowed=GroupPermissions.HasPermission(userod,EnumPermType.AppointmentsModule,0) && ScheduleCopySettings.FromCache().IsOn && !ScheduleCopyComputerSetting.IsOff(),
				IsBirthdateShown=!Patients.IsBirthdateHidden(),OperatoryNums=GetOperatoryNums(userod) };
		}

		///<summary>Those of the user's clinics, those of no clinic, which everybody sees, and those in a view of either; null for a user without a limit.</summary>
		public static List<long>? GetOperatoryNums(Userod userod) {
			List<long> listClinicNums=Clinics.GetClinicNumsOfAll(userod);
			if(listClinicNums.Count==0) {
				return null;
			}
			HashSet<long> hashSetViews=ApptViews.GetWhere(x => listClinicNums.Contains(x.ClinicNum)).Select(x => x.ApptViewNum).ToHashSet();
			HashSet<long> hashSetOfViews=ApptViewItems.GetWhere(x => x.OpNum>0 && hashSetViews.Contains(x.ApptViewNum)).Select(x => x.OpNum).ToHashSet();
			return Operatories.GetWhere(x => listClinicNums.Contains(x.ClinicNum) || hashSetOfViews.Contains(x.OperatoryNum),true).Select(x => x.OperatoryNum).ToList();
		}

		///<summary>By the rule of program start (DomainLogin.GetStartupUsers): this Windows user, of the practice's domain, with an active account that is linked to the user.</summary>
		private static bool IsForWindowsUser(long userNum) {
			try {
				return DomainLogin.IsEnabled() && DomainLogin.GetStartupUsers("",Environment.UserName).ContainsKey(userNum);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {//the domain does not answer; asked again with the next copy
				ApiLog.Write("Schedule copy: whose Windows account this is could not be asked ("+ex.GetType().Name+").");
				return false;
			}
		}

		///<summary>For the schedule: the copy of the user who is signed in, null for none. Not on a window's thread.</summary>
		public static ScheduleCopy? GetForUser(long userNum) {
			ScheduleCopy? scheduleCopy=IsInThisBuild() ? GetStore().Read(AppointmentPeriodReads.GetNow()) : null;
			if(scheduleCopy==null || scheduleCopy.UserNum!=userNum) {
				return null;
			}
			if(Patients.IsBirthdateHidden()) {//since the copy was made
				scheduleCopy.Days.SelectMany(x => x.Entries).ForEach(x => x.Birthdate=null);
			}
			return scheduleCopy;
		}

		///<summary>For the log-on window: the copy, when its user is linked to the Windows user who runs the program. Null for none. Not on a window's thread.</summary>
		public static ScheduleCopy? GetForLogOn() {
			ScheduleCopy? scheduleCopy=IsInThisBuild() ? GetStore().Read(AppointmentPeriodReads.GetNow()) : null;
			return scheduleCopy!=null && scheduleCopy.IsForWindowsUser ? scheduleCopy : null;
		}

		///<summary>Whether the API answers and is ready, asked now. Not on a window's thread.</summary>
		public static bool IsApiReady() {
			try {
				return ApiConnection.GetTransport().Send<SystemHealth>(new ApiCall(ApiOperations.GetHealth) { Timeout=ApiHttp.ConnectTimeout,IsRetryAllowed=false,IsBackground=true }).Status<300;
			}
			catch(ApiException) {//the transport has logged it
				return false;
			}
		}

		///<summary>Whether a schedule that failed is one that the copy helps with: the API is away or not itself. A refusal is not.</summary>
		public static bool IsHelpFor(Exception? exception) {
			return exception is ApiException apiException && apiException.Code!="signed_out" && (ImagesArea.ImagesCalls.IsWithoutAnswer(apiException) || apiException.Status==408 || apiException.Status==429);
		}

		///<summary>Hands the uses over to the API that the signed-in user may hand over.</summary>
		public static void SendUses() {
			long userNum=Security.IsUserLoggedIn ? Security.CurUser?.UserNum??0 : 0;
			if(userNum>0) {
				GetUses().Send(userNum,AppointmentPeriodReads.GetNow(),x => SetupLists.SetupListCalls.GetSession().Send<ApiEmpty>(x));
			}
		}
	}
}
