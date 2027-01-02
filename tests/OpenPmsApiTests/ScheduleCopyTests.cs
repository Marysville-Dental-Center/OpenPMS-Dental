// The schedule copy (docs/specs/schedule-copy.md): which days are in it and when it is made anew, by a clock that the tests move; what is in it and what never is; when it is thrown away; what it says of
// allergies; and the record of who looked at it, until the API has it. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using CodeBase;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ScheduleCopyTests {
		private const string PRACTICE="api.example.com:8443";
		///<summary>Monday, December 28.</summary>
		private static readonly DateTime _day=PeriodRig.Day;
		private static readonly string _dbName=ScratchDb.NewName();//the list of operatories looks up their categories
		private static string? _skipReason;
		private string _folder="";

		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason==null) {
				if(!B.Prefs.DictIsNull()) {
					B.Prefs.ClearCache();//the tests without a database may have filled it with a few values
				}
				ScratchDb.Create(_dbName);
				B.Security.CurUser=null;
			}
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_skipReason==null) {
				ScratchDb.Drop(_dbName);
			}
			B.Prefs.ClearCache();//the other tests of this assembly have no database
		}

		[TestInitialize]
		public void Initialize() {
			_folder=Path.Combine(Path.GetTempPath(),"opms-schedule-"+Guid.NewGuid().ToString("N"));
		}

		[TestCleanup]
		public void Cleanup() {
			if(Directory.Exists(_folder)) {
				Directory.Delete(_folder,recursive:true);
			}
		}

		#region The rig
		private sealed class KeeperRig:IDisposable {
			public readonly PeriodRig Period=new PeriodRig();
			public readonly ScheduleCopyStore Store;
			public readonly ScheduleCopyKeeper Keeper;
			public DateTime Now=_day.AddHours(10).AddMinutes(42);
			public ScheduleCopyUser? User=new ScheduleCopyUser { UserNum=7,GenerationSignIn=1,IsAllowed=true,IsBirthdateShown=true };
			public ScheduleCopySettings Settings=new ScheduleCopySettings();
			public bool IsForWindowsUser=true;

			public KeeperRig(string folder) {
				if(_skipReason!=null) {
					Assert.Inconclusive(_skipReason);
				}
				ScratchDb.Connect(_dbName);
				B.Operatories.FillCacheFromTable(B.Crud.OperatoryCrud.ListToTable(new List<B.Operatory> { new B.Operatory { OperatoryNum=2,OpName="Room 2",Abbrev="R2",ItemOrder=1 } }));
				Period.Practice.FuncGetPatient=MakePatient;
				Store=new ScheduleCopyStore(folder,PRACTICE);
				Keeper=new ScheduleCopyKeeper(Store,x => SetupListCalls.GetSession().Send<JsonObject>(x),() => Now,() => User,x => IsForWindowsUser,() => Settings);
			}

			///<summary>Now, and what the API was asked, each question as "28-29", with "=" when it was asked whether that changed.</summary>
			public string Step() {
				Period.Kit.Server.ClearRequests();
				Keeper.Step();
				return string.Join(" ",Period.GetReads().Select(x => {
					Dictionary<string,string> dictQuery=ScreenPractice.ReadQuery(x.PathAndQuery.Split('?')[1]);
					Assert.AreEqual(User?.OperatoryNums==null ? "0" : "",dictQuery.GetValueOrDefault("ApptViewNum",""),"Without a view or operatories the API has no appointments.");
					Assert.IsFalse(dictQuery.ContainsKey("ClinicNum"),"whatever clinic is on the screen");
					Assert.AreNotEqual("",x.GetHeader("Openpms-Background"),"The program asks by itself.");
					return dictQuery["DateFrom"].Substring(8)+"-"+dictQuery["DateTo"].Substring(8)+(x.GetHeader("If-None-Match")=="" ? "" : "=")+(dictQuery["Parts"].Contains("MedicalAlerts") ? "" : " without");
				}));
			}

			public string StepAfter(TimeSpan timeSpan) {
				Now+=timeSpan;
				return Step();
			}

			public string GetDays() {
				ScheduleCopy? scheduleCopy=Store.Read(Now);
				return scheduleCopy==null ? "none" : string.Join(" ",scheduleCopy.Days.Select(x => x.Date.ToString("dd",CultureInfo.InvariantCulture)+":"+x.Entries.Count));
			}

			public void Dispose() {
				Period.Dispose();
				B.Operatories.ClearCache();
			}
		}

		private static AppointmentPeriodPatient MakePatient(long patNum) {
			return new AppointmentPeriodPatient { PatNum=patNum,LName="Sampleton",FName="Sam",Birthdate=new DateOnly(1980,3,4),HmPhone="555-0101",WirelessPhone="555-0102",WkPhone="555-0103",HasMedicalAlert=true,
				Address="12 Hidden Street",City="Nowhere",Zip="00000",Email="hidden@example.com",AddrNote="hidden note",ApptModNote="hidden module note",FamFinUrgNote="hidden money note",CreditType="H",
				HasFamilyBalance=true,DiscountPlan="Hidden plan" };
		}

		private static JsonObject MakeHours(DateTime date,B.ScheduleType scheduleType=B.ScheduleType.Provider,B.SchedStatus schedStatus=B.SchedStatus.Open) {
			bool isHours=scheduleType==B.ScheduleType.Provider;
			JsonObject jsonObject=ApiRowValues.ToJson(ApiRowTables.Get<B.Schedule>(),new B.Schedule { ScheduleNum=date.Day*10+(int)scheduleType,SchedDate=date,SchedType=scheduleType,Status=schedStatus,
				ProvNum=isHours ? 3 : 0,StartTime=TimeSpan.FromHours(isHours ? 8 : 0),StopTime=TimeSpan.FromHours(isHours ? 17 : 0),Note="",Ops=new List<long>() });
			jsonObject["ETag"]="\"s\"";
			jsonObject["OperatoryNums"]=new JsonArray();
			return jsonObject;
		}

		private static ScheduleCopy MakeCopy(int minutes=0,long userNum=7,int countPatients=1) {
			DateTime dateTime=_day.AddHours(10).AddMinutes(minutes);
			return new ScheduleCopy { CopiedAt=dateTime,UserNum=userNum,SignedInAt=_day.AddHours(8).AddMinutes(minutes),Days=new List<ScheduleCopyDay> { new ScheduleCopyDay { Date=_day,
				Entries=Enumerable.Range(1,countPatients).Select(x => new ScheduleCopyEntry { Time=_day.AddHours(9),PatNum=x,PatientName="Sampleton, Sam" }).ToList() },
				new ScheduleCopyDay { Date=_day.AddDays(1),Entries=new List<ScheduleCopyEntry> { new ScheduleCopyEntry { Time=_day.AddDays(1).AddHours(9),PatNum=900,PatientName="Sampleton, Alex" } } } } };
		}
		#endregion The rig

		#region Which days, and when
		[TestMethod]
		public void TheCopy_HasTodayAndTheNextOpenDay_AndAsksForBothAtOnceFromThenOn() {
			using KeeperRig rig=new KeeperRig(_folder);
			rig.Period.Store(61);
			rig.Period.Store(62,hour:8);
			rig.Period.Store(63,day:3);//the days between are closed
			rig.Period.Store(64,day:4);
			Assert.AreEqual("28-29 30-05",rig.Step(),"Today and tomorrow, then further on.");
			Assert.AreEqual("28:2 31:1",rig.GetDays());
			ScheduleCopy scheduleCopy=rig.Store.Read(rig.Now)!;
			Assert.AreEqual(rig.Now,scheduleCopy.CopiedAt);
			Assert.AreEqual(7,scheduleCopy.UserNum);
			Assert.IsTrue(scheduleCopy.IsForWindowsUser);
			CollectionAssert.AreEqual(new[] { 8,9 },scheduleCopy.Days[0].Entries.Select(x => x.Time.Hour).ToArray());
			ScheduleCopyEntry scheduleCopyEntry=scheduleCopy.Days[0].Entries[0];
			Assert.AreEqual("R2",scheduleCopyEntry.Operatory);
			Assert.AreEqual(40,scheduleCopyEntry.Minutes);
			Assert.AreEqual("Sampleton, Sam",scheduleCopyEntry.PatientName.Trim());
			Assert.AreEqual(new DateTime(1980,3,4),scheduleCopyEntry.Birthdate);
			Assert.AreEqual("Cell: 555-0102\r\nHm: 555-0101\r\nWk: 555-0103",ScheduleCopyTexts.GetPhones(scheduleCopyEntry));
			Assert.AreEqual("Exam",scheduleCopyEntry.Procedures);
			Assert.AreEqual("Scheduled",scheduleCopyEntry.Status);
			//Not before it is time, then all days in one question
			Assert.AreEqual("",rig.StepAfter(TimeSpan.FromMinutes(14)));
			Assert.AreEqual("28-31",rig.StepAfter(TimeSpan.FromMinutes(1)));
			Assert.AreEqual("28-31=",rig.StepAfter(TimeSpan.FromMinutes(15)),"Only whether something changed.");
			Assert.AreEqual("28:2 31:1",rig.GetDays());
			Assert.AreEqual(rig.Now,rig.Store.Read(rig.Now)!.CopiedAt,"Unchanged is as good as new.");
			//Somebody makes an appointment on a day between
			rig.Period.Store(65,day:1);
			Assert.AreEqual("28-31=",rig.StepAfter(TimeSpan.FromMinutes(15)));
			Assert.AreEqual("28:2 29:1",rig.GetDays());
		}

		///<summary>Not those of the view on the screen: every operatory that the schedule can show to this user.</summary>
		[TestMethod]
		public void ItHasEveryOperatory_ThatTheUserMaySee_AlsoWithoutAnyView() {
			using KeeperRig rig=new KeeperRig(_folder);
			B.Operatories.FillCacheFromTable(B.Crud.OperatoryCrud.ListToTable(new List<B.Operatory> { new B.Operatory { OperatoryNum=2,Abbrev="R2",ItemOrder=1 },
				new B.Operatory { OperatoryNum=3,OpName="Room 3",Abbrev="R3",ItemOrder=2,ClinicNum=8 },new B.Operatory { OperatoryNum=4,Abbrev="old",ItemOrder=3,IsHidden=true } }));
			for(int i=0;i<4;i++) {
				rig.Period.Kit.Open(61+i,x => { x.AptDateTime=_day.AddHours(9+i);x.Op=i==3 ? 1200 : 2+i; });
			}
			rig.Step();
			Assert.AreEqual("R2 R3 ",string.Join(" ",rig.Store.Read(rig.Now)!.Days[0].Entries.Select(x => x.Operatory)),"All but the hidden one; an operatory that this computer does not know yet is shown.");
			//Limited to clinics: theirs, in as many questions as it takes
			rig.User=new ScheduleCopyUser { UserNum=7,GenerationSignIn=2,IsAllowed=true,OperatoryNums=Enumerable.Range(3,1198).Where(x => x!=4).Select(x => (long)x).ToList() };
			Assert.AreEqual("28-29 28-29 28-29 30-05 30-05 30-05 06-11 06-11 06-11",rig.StepAfter(TimeSpan.FromMinutes(1)));
			Assert.AreEqual("28:2",rig.GetDays());
			CollectionAssert.AreEqual(new[] { 10,12 },rig.Store.Read(rig.Now)!.Days[0].Entries.Select(x => x.Time.Hour).ToArray());
			Assert.AreEqual("28-29= 28-29= 28-29= 30-05= 30-05= 30-05= 06-11= 06-11= 06-11=",rig.StepAfter(TimeSpan.FromMinutes(15)));
			//One of them was moved to another clinic, and this computer does not know it yet
			rig.Period.Practice.HashSetOpNumsNotShown.Add(3);
			rig.StepAfter(TimeSpan.FromMinutes(15));
			Assert.AreEqual("28:1",rig.GetDays());
			ScheduleCopy scheduleCopy=rig.Store.Read(rig.Now)!;
			CollectionAssert.AreEqual(new[] { "Room 3" },scheduleCopy.OperatoriesNotShown);
			StringAssert.StartsWith(ScheduleCopyTexts.GetFootnote(scheduleCopy,scheduleCopy.Days[0]),"Not shown to you: Room 3\r\n");
			//None at all
			rig.User=new ScheduleCopyUser { UserNum=7,GenerationSignIn=3,IsAllowed=true,OperatoryNums=new long[0] };
			rig.StepAfter(TimeSpan.FromMinutes(1));
			Assert.AreEqual("28:0",rig.GetDays());
		}

		///<summary>The API sends birth dates to everybody when a view of the schedule has them.</summary>
		[TestMethod]
		public void ForAUserWhoMayNotSeeBirthDates_TheCopyHasNone_AndOneThatHasThemIsMadeNewAtOnce() {
			using KeeperRig rig=new KeeperRig(_folder);
			rig.Period.Store(61);
			rig.Step();
			Func<string> funcGetFile=() => ScheduleCopyFiles.Read<JsonObject>(Directory.GetFiles(_folder,"*.dat").Single(),1024*1024).ToJsonString();
			StringAssert.Contains(funcGetFile(),"1980");
			rig.User=new ScheduleCopyUser { UserNum=7,GenerationSignIn=1,IsAllowed=true };//the right was taken away
			string asked=rig.StepAfter(TimeSpan.FromSeconds(10));
			Assert.AreNotEqual("",asked,"Not only when it is time.");
			Assert.IsFalse(asked.Contains('='),"\"Unchanged\" would keep the birth dates: "+asked);
			Assert.AreEqual("28:1",rig.GetDays());
			Assert.IsNull(rig.Store.Read(rig.Now)!.Days[0].Entries[0].Birthdate);
			Assert.IsFalse(funcGetFile().Contains("1980",StringComparison.Ordinal),"nor in the file");
			//And given back
			rig.User=new ScheduleCopyUser { UserNum=7,GenerationSignIn=1,IsAllowed=true,IsBirthdateShown=true };
			rig.StepAfter(TimeSpan.FromSeconds(10));
			Assert.AreEqual(new DateTime(1980,3,4),rig.Store.Read(rig.Now)!.Days[0].Entries[0].Birthdate);
		}

		[TestMethod]
		public void HoursOfAProvider_MakeADayOpen_AndAHolidayDoesNot() {
			using KeeperRig rig=new KeeperRig(_folder);
			rig.Period.Practice.DictParts["Schedules"]=new JsonArray(MakeHours(_day.AddDays(1)),MakeHours(_day.AddDays(1),B.ScheduleType.Practice,B.SchedStatus.Holiday),
				MakeHours(_day.AddDays(2),B.ScheduleType.Practice),MakeHours(_day.AddDays(3)));
			rig.Step();
			Assert.AreEqual("28:0 31:0",rig.GetDays(),"Neither the holiday nor the day with nothing but a note of the practice.");
		}

		[TestMethod]
		public void APracticeWithNothingForFourteenDays_GivesOneDay() {
			using KeeperRig rig=new KeeperRig(_folder);
			rig.Period.Store(61);
			rig.Period.Store(62,day:15);//too far
			Assert.AreEqual("28-29 30-05 06-11",rig.Step(),"No question is longer than the API takes.");
			Assert.AreEqual("28:1",rig.GetDays());
			rig.Period.Store(63,day:14);
			rig.StepAfter(TimeSpan.FromMinutes(15));
			Assert.AreEqual("28:1 11:1",rig.GetDays());
		}

		[TestMethod]
		public void AtMidnight_TheCopyIsOfTheNewDay_WhileTheProgramRuns() {
			using KeeperRig rig=new KeeperRig(_folder);
			for(int i=0;i<4;i++) {
				rig.Period.Store(61+i,day:i);
			}
			rig.Now=_day.AddHours(23).AddMinutes(55);
			rig.Step();
			Assert.AreEqual("28:1 29:1",rig.GetDays());
			Assert.AreEqual("",rig.StepAfter(TimeSpan.FromMinutes(4)));
			Assert.AreEqual("29-30",rig.StepAfter(TimeSpan.FromMinutes(1)),"At once, not when the quarter of an hour is over.");
			Assert.AreEqual("29:1 30:1",rig.GetDays());
		}

		[TestMethod]
		public void SeveralDaysAhead_AreASetting_AndTheMinutesToo() {
			using KeeperRig rig=new KeeperRig(_folder);
			rig.Settings=new ScheduleCopySettings { DaysAhead=2,Minutes=60 };
			for(int i=0;i<4;i++) {
				rig.Period.Store(61+i,day:i*2);
			}
			rig.Step();
			Assert.AreEqual("28:1 30:1 01:1",rig.GetDays());
			Assert.AreEqual("",rig.StepAfter(TimeSpan.FromMinutes(59)));
			Assert.AreEqual("28-01",rig.StepAfter(TimeSpan.FromMinutes(1)));
		}

		[TestMethod]
		public void ACopyThatFailsInTheMiddle_LeavesTheOldOneWhole() {
			using KeeperRig rig=new KeeperRig(_folder);
			rig.Period.Store(61);
			rig.Period.Store(62,day:9);
			Assert.AreEqual("28-29 30-05 06-11",rig.Step());
			Assert.AreEqual("28:1 06:1",rig.GetDays());
			DateTime dateTimeCopied=rig.Now;
			rig.Period.Store(63,hour:11);
			Func<RecordedRequest,FakeRawAnswer?> funcRaw=rig.Period.Kit.Server.FuncRaw!;
			int count=0;
			rig.Period.Kit.Server.FuncRaw=x => ++count<2 ? funcRaw(x) : new FakeRawAnswer { Status=503 };
			Assert.AreEqual("28-03 04-06",rig.StepAfter(TimeSpan.FromMinutes(15)),"up to the day that was found, in as many questions as it takes");
			Assert.AreEqual("28:1 06:1",rig.GetDays());
			Assert.AreEqual(dateTimeCopied,rig.Store.Read(rig.Now)!.CopiedAt);
		}

		[TestMethod]
		public void WhileTheApiIsAway_TheLastCopyStays_AndItIsAskedAgainSoon() {
			using KeeperRig rig=new KeeperRig(_folder);
			rig.Period.Store(61);
			rig.Period.Store(62,day:1);
			rig.Step();
			DateTime dateTimeCopied=rig.Now;
			rig.Period.Practice.IsDown=true;
			Assert.AreNotEqual("",rig.StepAfter(TimeSpan.FromMinutes(15)));
			Assert.AreEqual("",rig.StepAfter(TimeSpan.FromMinutes(1)));
			Assert.AreNotEqual("",rig.StepAfter(TimeSpan.FromMinutes(1)));
			Assert.AreEqual(dateTimeCopied,rig.Store.Read(rig.Now)!.CopiedAt);
			//The next day it is still there; after its last day it is not
			rig.Now=_day.AddDays(1).AddHours(8);
			rig.Step();
			Assert.AreEqual("28:1 29:1",rig.GetDays());
			rig.Now=_day.AddDays(2);
			rig.Step();
			Assert.AreEqual(0,Directory.GetFiles(_folder,"*.dat").Length);
			rig.Period.Practice.IsDown=false;
			rig.StepAfter(TimeSpan.FromMinutes(2));
			Assert.AreEqual("30:0",rig.GetDays());
		}
		#endregion Which days, and when

		#region Whose it is
		[TestMethod]
		public void ItIsThrownAway_WhenAnotherUserSignsIn_OrItIsNotAllowed_AndStaysWhileNobodyIsSignedIn() {
			using KeeperRig rig=new KeeperRig(_folder);
			rig.Period.Store(61);
			rig.Step();
			rig.User=null;
			Assert.AreEqual("",rig.StepAfter(TimeSpan.FromHours(1)));
			Assert.AreEqual("28:1",rig.GetDays(),"Nobody is signed in: it is for the log-on window.");
			rig.Period.Practice.IsDown=true;
			rig.User=new ScheduleCopyUser { UserNum=8,GenerationSignIn=2,IsAllowed=true };
			rig.StepAfter(TimeSpan.FromMinutes(1));
			Assert.AreEqual("none",rig.GetDays(),"Also when no other can be made.");
			rig.Period.Practice.IsDown=false;
			rig.IsForWindowsUser=false;
			rig.StepAfter(TimeSpan.FromMinutes(2));
			Assert.AreEqual(8,rig.Store.Read(rig.Now)!.UserNum);
			Assert.IsFalse(rig.Store.Read(rig.Now)!.IsForWindowsUser,"The log-on window does not offer it.");
			rig.User=new ScheduleCopyUser { UserNum=8,GenerationSignIn=2,IsAllowed=false };//the right, or a setting
			Assert.AreEqual("",rig.StepAfter(TimeSpan.FromMinutes(1)));
			Assert.AreEqual("none",rig.GetDays());
		}

		[TestMethod]
		public void AnAnswerForSomebodyWhoSignedOffMeanwhile_IsNotKept() {
			using KeeperRig rig=new KeeperRig(_folder);
			rig.Period.Store(61);
			ScheduleCopyKeeper scheduleCopyKeeper=new ScheduleCopyKeeper(rig.Store,x => {
				ApiResponse<JsonObject> apiResponse=SetupListCalls.GetSession().Send<JsonObject>(x);
				rig.User=null;
				return apiResponse;
			},() => rig.Now,() => rig.User,x => true,() => rig.Settings);
			scheduleCopyKeeper.Step();
			Assert.AreEqual("none",rig.GetDays());
		}

		[TestMethod]
		public void AFileThatIsNotToBeUsed_IsThrownAway() {
			ScheduleCopyStore scheduleCopyStore=new ScheduleCopyStore(_folder,PRACTICE);
			scheduleCopyStore.Write(MakeCopy(),_day);
			string path=Directory.GetFiles(_folder).Single();
			Assert.IsFalse(Path.GetFileName(path).Contains("example",StringComparison.OrdinalIgnoreCase),"nothing readable in its name");
			byte[] arrayBytes=File.ReadAllBytes(path);
			Assert.IsFalse(Encoding.UTF8.GetString(arrayBytes).Contains("Sampleton",StringComparison.Ordinal));
			Assert.IsNotNull(scheduleCopyStore.Read(_day.AddDays(1)));
			//Damaged, as also a file that Windows encrypted for somebody else is
			void AssertThrownAway(string what) {
				Assert.IsNull(scheduleCopyStore.Read(_day),what);
				Assert.IsFalse(File.Exists(path),what);
			}
			byte[] arrayDamaged=(byte[])arrayBytes.Clone();
			arrayDamaged[arrayDamaged.Length/2]^=1;
			File.WriteAllBytes(path,arrayDamaged);
			AssertThrownAway("damaged");
			File.WriteAllText(path,"{}");
			AssertThrownAway("not encrypted");
			//Another practice's, under this one's name
			string folderOther=Path.Combine(_folder,"other");
			new ScheduleCopyStore(folderOther,"api.example.org").Write(MakeCopy(),_day);
			File.Move(Directory.GetFiles(folderOther).Single(),path);
			AssertThrownAway("another practice");
			//Of another version of the program
			scheduleCopyStore.Write(MakeCopy(),_day);
			JsonObject jsonObject=ScheduleCopyFiles.Read<JsonObject>(path,1024*1024);
			jsonObject["Format"]=(int)jsonObject["Format"]!+1;
			ScheduleCopyFiles.Write(path,jsonObject,1024*1024);
			AssertThrownAway("another version");
			scheduleCopyStore.Write(MakeCopy(),_day);
			Assert.IsNull(scheduleCopyStore.Read(_day.AddDays(2)),"over");
			Assert.IsFalse(File.Exists(path));
			//Losing it in the middle leaves the old one
			scheduleCopyStore.Write(MakeCopy(),_day);
			File.WriteAllText(path+".new","half");
			Assert.IsNotNull(scheduleCopyStore.Read(_day));
		}

		///<summary>Two programs under one Windows account.</summary>
		[TestMethod]
		public void AnOlderCopy_IsNotWrittenOverANewerOne() {
			ScheduleCopyStore scheduleCopyStore=new ScheduleCopyStore(_folder,PRACTICE);
			scheduleCopyStore.Write(MakeCopy(minutes:10),_day);
			scheduleCopyStore.Write(MakeCopy(minutes:5),_day);
			Assert.AreEqual(10,scheduleCopyStore.Read(_day)!.CopiedAt.Minute);
			scheduleCopyStore.Write(MakeCopy(minutes:8,userNum:8),_day);
			Assert.AreEqual(7,scheduleCopyStore.Read(_day)!.UserNum,"The user who signed in last.");
			scheduleCopyStore.Write(MakeCopy(minutes:20,userNum:8),_day);
			Assert.AreEqual(8,scheduleCopyStore.Read(_day)!.UserNum);
			//A clock that was wrong for a day holds nothing up
			ScheduleCopy scheduleCopy=MakeCopy(minutes:21,userNum:8);
			scheduleCopy.CopiedAt=scheduleCopy.CopiedAt.AddDays(40);
			scheduleCopyStore.Write(scheduleCopy,_day);
			scheduleCopyStore.Write(MakeCopy(minutes:22,userNum:8),_day);
			Assert.AreEqual(22,scheduleCopyStore.Read(_day)!.CopiedAt.Minute);
		}
		#endregion Whose it is

		#region What is in it
		///<summary>A field more on every computer is a decision: it goes into the design first (section 1), then here.</summary>
		[TestMethod]
		public void OnlyWhatTheDesignLists_IsInTheFile() {
			string GetNames(Type type) {
				return string.Join(",",type.GetProperties().Select(x => x.Name).OrderBy(x => x,StringComparer.Ordinal));
			}
			Assert.AreEqual("CopiedAt,Days,IsForWindowsUser,OperatoriesNotShown,SignedInAt,UserNum",GetNames(typeof(ScheduleCopy)));
			Assert.AreEqual("Date,Entries",GetNames(typeof(ScheduleCopyDay)));
			Assert.AreEqual("Alerts,Birthdate,Confirmation,HasMedicalAlert,HmPhone,IsPremed,MedUrgNote,Minutes,Note,Operatory,OperatoryOrder,PatNum,PatientName,Procedures,Provider,Status,Time,WirelessPhone,WkPhone",
				GetNames(typeof(ScheduleCopyEntry)));
			Assert.AreEqual("Allergies,IsNotShown,Problems",GetNames(typeof(ScheduleCopyAlerts)));
			Assert.AreEqual("Items,Word",GetNames(typeof(ScheduleCopyAlertList)));
			Assert.AreEqual("IsPatientsWords,Name,Note,Reaction",GetNames(typeof(ScheduleCopyAlert)));
			using KeeperRig rig=new KeeperRig(_folder);
			rig.Period.Store(61);
			rig.Step();
			string json=ScheduleCopyFiles.Read<JsonObject>(Directory.GetFiles(_folder,"*.dat").Single(),1024*1024).ToJsonString();
			Assert.IsTrue(json.Contains("Sampleton",StringComparison.Ordinal));
			foreach(string hidden in new[] { "hidden","Hidden","Nowhere","00000" }) {
				Assert.IsFalse(json.Contains(hidden,StringComparison.Ordinal),hidden);
			}
		}

		private static ScheduleCopyEntry ReadAlerts(JsonNode? shown,params JsonNode[] arrayPatients) {
			JsonObject jsonObjectAppointment=ApiRowValues.ToJson(ApiRowTables.Get<B.Appointment>(),AppointmentsApiKit.MakeAppointment(61));
			foreach(KeyValuePair<string,JsonNode?> member in ScreenPractice.ToNode(new AppointmentInPeriod()).Where(x => !jsonObjectAppointment.ContainsKey(x.Key)).ToList()) {
				jsonObjectAppointment[member.Key]=member.Value?.DeepClone();
			}
			JsonObject jsonObject=new JsonObject { ["DateFrom"]="2026-12-28",["DateTo"]="2026-12-28",["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(5) },["Schedules"]=new JsonArray(),
				["Appointments"]=new JsonArray(jsonObjectAppointment),
				["Patients"]=new JsonArray(ScreenPractice.ToNode(MakePatient(5))) };
			if(shown!=null) {
				jsonObject["MedicalAlertsShown"]=shown;
				jsonObject["MedicalAlerts"]=arrayPatients.Length==0 && shown.ToJsonString()=="false" ? null : new JsonArray(arrayPatients);
			}
			return ScheduleCopyDays.Get(new[] { new ScheduleCopyDays(jsonObject,x => true,isBirthdateShown:true) },_day).Entries.Single();
		}

		private static JsonObject MakeAlerts(string stateAllergies,string allergies,string stateProblems,string problems,long patNum=5) {
			return new JsonObject { ["PatNum"]=patNum,["AllergiesState"]=stateAllergies,["Allergies"]=JsonNode.Parse(allergies),["ProblemsState"]=stateProblems,["Problems"]=JsonNode.Parse(problems) };
		}

		///<summary>Each word of the API's says something else; none of them may be read as another.</summary>
		[TestMethod]
		public void AllergiesAndProblems_InEachOfTheirWords() {
			using KeeperRig rig=new KeeperRig(_folder);//for the lists in memory
			foreach((string state,string text) in new[] { ("None","None"),("NoneActive","None active"),("NotEntered","Not entered"),("Listed","see the chart"),("AWordOfALaterApi","see the chart") }) {
				ScheduleCopyEntry scheduleCopyEntry=ReadAlerts(true,MakeAlerts(state,"[]",state,"[]"));
				Assert.AreEqual("Allergies: "+text+"\r\nProblems: "+text,ScheduleCopyTexts.GetAlerts(scheduleCopyEntry));
				Assert.IsFalse(ScheduleCopyTexts.IsAlert(scheduleCopyEntry),"The schedule's \"+\" counts what is resolved.");
			}
			ScheduleCopyEntry scheduleCopyEntryListed=ReadAlerts(true,MakeAlerts("Listed","[{\"Description\":\"Penicillin\",\"Reaction\":\"hives\",\"IsUnknown\":false},{\"Description\":\"Latex\",\"Reaction\":\"\",\"IsUnknown\":false},"
				+"{\"Description\":\"\",\"Reaction\":\"\",\"IsUnknown\":true}]","None","[{\"DiseaseName\":\"Asthma\",\"IsUnknown\":false}]"));
			Assert.AreEqual("Allergies: Penicillin (hives), Latex, unknown entry, see the chart\r\nProblems: Asthma",ScheduleCopyTexts.GetAlerts(scheduleCopyEntryListed),"An active entry beside None is told.");
			Assert.IsTrue(ScheduleCopyTexts.IsAlert(scheduleCopyEntryListed));
			ScheduleCopyEntry scheduleCopyEntryOther=ReadAlerts(true,MakeAlerts("None","[]","Listed","[{\"DiseaseName\":\"Other\",\"IsUnknown\":false,\"PatNote\":\"Sleepy knee\",\"IsPatientsWords\":true},"
				+"{\"DiseaseName\":\"Other\",\"IsUnknown\":false,\"PatNote\":\"Internal remark\",\"IsPatientsWords\":false},{\"DiseaseName\":\"Other\",\"IsUnknown\":false},{\"DiseaseName\":\"Gout\",\"IsUnknown\":false,\"PatNote\":\"Internal\"}]"));
			Assert.AreEqual("Allergies: None\r\nProblems: Other (Sleepy knee), Other (Internal remark), Other, Gout",ScheduleCopyTexts.GetAlerts(scheduleCopyEntryOther));
			Assert.AreEqual("Allergies: None\r\nProblems: Other (Sleepy knee), Other, Other, Gout",ScheduleCopyTexts.GetAlerts(scheduleCopyEntryOther,isForPaper:true),"No note of the staff.");
			Assert.AreEqual("",ScheduleCopyTexts.GetAlertsMissing(new ScheduleCopyDay { Entries=new List<ScheduleCopyEntry> { scheduleCopyEntryListed } }));
			Assert.AreEqual("Allergies and problems: not shown to you",ScheduleCopyTexts.GetAlerts(ReadAlerts(false)));
		}

		[TestMethod]
		public void WithoutTheirNames_NothingSaysThatThereAreNone() {
			using KeeperRig rig=new KeeperRig(_folder);
			ScheduleCopyEntry scheduleCopyEntry=ReadAlerts(null);
			Assert.AreEqual("Problem or allergy on file",ScheduleCopyTexts.GetAlerts(scheduleCopyEntry));
			Assert.IsTrue(ScheduleCopyTexts.IsAlert(scheduleCopyEntry));
			ScheduleCopyDay scheduleCopyDay=new ScheduleCopyDay { Entries=new List<ScheduleCopyEntry> { scheduleCopyEntry } };
			StringAssert.Contains(ScheduleCopyTexts.GetAlertsMissing(scheduleCopyDay),"does not mean that there are none");
			scheduleCopyEntry.MedUrgNote="Heart valve";
			scheduleCopyEntry.IsPremed=true;
			Assert.AreEqual("Premedicate\r\nHeart valve",ScheduleCopyTexts.GetAlerts(scheduleCopyEntry));
			//A patient of whom the part says nothing
			Assert.AreEqual("Problem or allergy on file",ScheduleCopyTexts.GetAlerts(ReadAlerts(true,MakeAlerts("None","[]","None","[]",patNum:6))));
			Assert.ThrowsExactly<ApiException>(() => ReadAlerts(true,new JsonObject { ["PatNum"]=5 }),"Half an answer is none.");
		}

		[TestMethod]
		public void AnApiWithoutTheNames_IsAskedWithoutThem() {
			using KeeperRig rig=new KeeperRig(_folder);
			rig.Period.Store(61);
			rig.Period.Store(62,day:1);
			Func<RecordedRequest,FakeRawAnswer?> funcRaw=rig.Period.Kit.Server.FuncRaw!;
			rig.Period.Kit.Server.FuncRaw=x => !Uri.UnescapeDataString(x.PathAndQuery).Contains("MedicalAlerts",StringComparison.Ordinal) ? funcRaw(x) : new FakeRawAnswer { Status=400,
				ContentType="application/problem+json",Body=Encoding.UTF8.GetBytes("{\"type\":\"about:blank\",\"title\":\"Not a part.\",\"status\":400}") };
			Assert.AreEqual("28-29 28-29 without",rig.Step());
			Assert.AreEqual("28:1 29:1",rig.GetDays());
			Assert.AreEqual("28-29= without",rig.StepAfter(TimeSpan.FromMinutes(15)),"It is not asked for again.");
		}
		#endregion What is in it

		#region Who looked at it
		[TestMethod]
		public void OpeningsWithinTenMinutes_AreOneUse_AndEachPrintingIsOne() {
			ScheduleCopyUses scheduleCopyUses=new ScheduleCopyUses(_folder,PRACTICE);
			ScheduleCopy scheduleCopy=MakeCopy();
			DateTime dateTime=_day.AddHours(11);
			scheduleCopyUses.Add(ScheduleCopyUseKind.Opened,scheduleCopy,_day,dateTime);
			scheduleCopyUses.Add(ScheduleCopyUseKind.Opened,scheduleCopy,_day,dateTime.AddMinutes(9));
			scheduleCopyUses.Add(ScheduleCopyUseKind.Printed,scheduleCopy,_day,dateTime.AddMinutes(9));
			scheduleCopyUses.Add(ScheduleCopyUseKind.Printed,scheduleCopy,_day,dateTime.AddMinutes(9));
			scheduleCopyUses.Add(ScheduleCopyUseKind.Opened,scheduleCopy,_day.AddDays(1),dateTime.AddMinutes(9));
			scheduleCopyUses.Add(ScheduleCopyUseKind.Opened,scheduleCopy,_day,dateTime.AddMinutes(10));
			scheduleCopyUses.Add(ScheduleCopyUseKind.Opened,MakeCopy(minutes:15),_day,dateTime.AddMinutes(11));
			CollectionAssert.AreEquivalent(new[] { "Opened 28 11:00","Printed 28 11:09","Printed 28 11:09","Opened 29 11:09","Opened 28 11:10","Opened 28 11:11" },
				scheduleCopyUses.GetAll().Select(x => x.Kind+" "+x.Date.Day+" "+x.UsedAt.ToString("HH:mm",CultureInfo.InvariantCulture)).ToArray());
			Assert.AreEqual(900,scheduleCopyUses.GetAll().Single(x => x.Date!=_day).PatNums.Single(),"only the day that was looked at");
			//The end of the copy takes none of them away
			ScheduleCopyStore scheduleCopyStore=new ScheduleCopyStore(_folder,PRACTICE);
			scheduleCopyStore.Write(scheduleCopy,_day);
			scheduleCopyStore.Delete();
			Assert.IsNull(scheduleCopyStore.Read(_day.AddDays(30)));
			Assert.AreEqual(6,scheduleCopyUses.GetAll().Count);
			Assert.IsFalse(Directory.GetFiles(_folder,"*",SearchOption.AllDirectories).Any(x => Encoding.UTF8.GetString(File.ReadAllBytes(x)).Contains("PatNums",StringComparison.Ordinal)),"encrypted");
		}

		[TestMethod]
		public void AUse_IsSentUntilTheApiHasIt_AlwaysWithTheSameKey() {
			ScheduleCopyUses scheduleCopyUses=new ScheduleCopyUses(_folder,PRACTICE);
			scheduleCopyUses.Add(ScheduleCopyUseKind.Opened,MakeCopy(countPatients:1201),_day,_day.AddHours(11));
			List<ApiCall> listCalls=new List<ApiCall>();
			int Send(DateTime dateTimeNow,Exception? exception) {
				return scheduleCopyUses.Send(7,dateTimeNow,x => {
					listCalls.Add(x);
					if(exception!=null) {
						throw exception;
					}
				});
			}
			DateTime dateTime=_day.AddHours(12);
			Assert.AreEqual(0,Send(dateTime,new ApiUnavailableException("logScheduleCopyUse","No answer.")));
			Assert.AreEqual(0,Send(dateTime.AddMinutes(1),new ApiException("logScheduleCopyUse",403,"forbidden","","Not allowed.")));
			Assert.AreEqual(0,Send(dateTime.AddHours(11),null),"Refused: not again and again.");
			Assert.AreEqual(2,listCalls.Count);
			Assert.AreEqual(1,Send(dateTime.AddHours(13),null),"But it stays, and is sent again.");
			Assert.AreEqual(0,scheduleCopyUses.GetAll().Count);
			Assert.AreEqual(1,listCalls.Select(x => x.IdempotencyKey).Distinct().Count());
			List<ScheduleCopyUse> listUses=((LogScheduleCopyUseRequest)listCalls[2].Body!).Uses;
			CollectionAssert.AreEqual(new[] { 500,500,201 },listUses.Select(x => x.PatNums.Count).ToArray(),"No use has more patients than the API takes.");
			Assert.IsNull(listUses[0].CopyUserNum,"their own");
		}

		[TestMethod]
		public void AUseOfSomebodyElse_IsHandedOverAfterSevenDays() {
			ScheduleCopyUses scheduleCopyUses=new ScheduleCopyUses(_folder,PRACTICE);
			scheduleCopyUses.Add(ScheduleCopyUseKind.Printed,MakeCopy(),_day,_day.AddHours(11));
			List<ApiCall> listCalls=new List<ApiCall>();
			Assert.AreEqual(0,scheduleCopyUses.Send(8,_day.AddDays(7),listCalls.Add));
			Assert.AreEqual(1,scheduleCopyUses.Send(8,_day.AddDays(7).AddHours(12),listCalls.Add));
			Assert.AreEqual(7L,((LogScheduleCopyUseRequest)listCalls.Single().Body!).Uses[0].CopyUserNum);
		}

		[TestMethod]
		public void AUse_AsTheApiGetsIt() {
			using KeeperRig rig=new KeeperRig(_folder);
			ScheduleCopyUses scheduleCopyUses=new ScheduleCopyUses(_folder,PRACTICE);
			scheduleCopyUses.Add(ScheduleCopyUseKind.Opened,MakeCopy(),_day,_day.AddHours(11));
			string key=scheduleCopyUses.GetAll().Single().UseKey;
			rig.Period.Kit.Server.FuncRaw=x => new FakeRawAnswer { Status=204 };
			Assert.AreEqual(1,scheduleCopyUses.Send(7,_day.AddHours(12),x => SetupListCalls.GetSession().Send<ApiEmpty>(x)));
			RecordedRequest recordedRequest=rig.Period.Kit.Server.GetRequests().Single(x => x.Method=="POST");
			Assert.AreEqual("/api/v1/appointments/LogScheduleCopyUse",recordedRequest.PathAndQuery);
			StringAssert.Contains(recordedRequest.GetHeader("Idempotency-Key"),key);
			Assert.AreEqual("{\"Uses\":[{\"ComputerName\":\""+ODEnvironment.MachineName+"\",\"CopiedAt\":\"2026-12-28T10:00:00\",\"Date\":\"2026-12-28\",\"PatNums\":[1],\"Use\":\"Opened\",\"UsedAt\":\"2026-12-28T11:00:00\"}]}",
				AppointmentsApiKit.WithoutZones(JsonNode.Parse(recordedRequest.Body))!.ToJsonString());
			Assert.IsTrue(recordedRequest.Body.Contains("T11:00:00\\u002B00:00",StringComparison.Ordinal) || recordedRequest.Body.Contains("T11:00:00+00:00",StringComparison.Ordinal),"with the practice's offset");
		}

		[TestMethod]
		public void AUseThatCannotBeRead_IsSetAside_AndTheOthersAreSent() {
			ScheduleCopyUses scheduleCopyUses=new ScheduleCopyUses(_folder,PRACTICE);
			scheduleCopyUses.Add(ScheduleCopyUseKind.Printed,MakeCopy(),_day,_day.AddHours(11));
			scheduleCopyUses.Add(ScheduleCopyUseKind.Printed,MakeCopy(),_day,_day.AddHours(12));
			string path=Directory.GetFiles(Path.Combine(_folder,"uses")).First();
			File.WriteAllText(path,"damaged");
			Assert.AreEqual(1,scheduleCopyUses.Send(7,_day.AddHours(13),x => { }));
			Assert.IsTrue(File.Exists(Path.ChangeExtension(path,".unreadable")),"kept, and told in the log once");
			Assert.AreEqual(0,scheduleCopyUses.GetAll().Count);
		}
		#endregion Who looked at it

		[TestMethod]
		public void TheButton_SaysTheDay_WhenItIsNotToday() {
			CultureInfo cultureInfo=CultureInfo.CurrentCulture;
			try {
				CultureInfo.CurrentCulture=new CultureInfo("en-US",false);
				Assert.AreEqual("Show the Copy of 10:42 AM",ScheduleCopyTexts.GetButton(_day.AddHours(10).AddMinutes(42),_day).Replace('\u202F',' '));
				Assert.AreEqual("Show the Copy of Mon 10:42 AM",ScheduleCopyTexts.GetButton(_day.AddHours(10).AddMinutes(42),_day.AddDays(1)).Replace('\u202F',' '));
			}
			finally {
				CultureInfo.CurrentCulture=cultureInfo;
			}
		}

		[TestMethod]
		public void OnlyAnApiThatIsAway_IsAReasonForTheCopy() {
			Assert.IsTrue(ScheduleCopies.IsHelpFor(new ApiUnavailableException("getAppointmentPeriod","No answer.")));
			Assert.IsTrue(ScheduleCopies.IsHelpFor(new ApiException("getAppointmentPeriod",503,"","","Not ready.")));
			Assert.IsFalse(ScheduleCopies.IsHelpFor(new ApiException("getAppointmentPeriod",403,"forbidden","","Not allowed.")));
			Assert.IsFalse(ScheduleCopies.IsHelpFor(new InvalidOperationException()));
			Assert.IsFalse(ScheduleCopies.IsHelpFor(null));
		}
	}
}
