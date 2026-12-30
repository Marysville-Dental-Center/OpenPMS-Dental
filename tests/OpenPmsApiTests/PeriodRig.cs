// READS-S2 (docs/specs/api-reads.md, sections 4 and 15; docs/port-notes/READS-S2.md): what the tests of the schedule share: the practice's appointments as the API serves the days of them, with a number for
// every change, and the program's open schedule without its window. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Threading;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	///<summary>getAppointmentPeriod, over the appointments that a FakeSetupListsApi stores as documents; also inside the answer of a save that names it.</summary>
	internal sealed class PeriodPractice:ScreenPractice {
		private const string PATH="/api/v1/appointments/Period";
		private readonly FakeSetupListsApi _fakeSetupListsApi;
		///<summary>The parts of the answer beside the appointments and their patients, by name.</summary>
		public Dictionary<string,JsonNode> DictParts { get; }=new Dictionary<string,JsonNode> { ["Schedules"]=new JsonArray() };
		///<summary>Operatories of another clinic than the user's: what is in them is left out, and the answer names those that were asked for.</summary>
		public HashSet<long> HashSetOpNumsNotShown { get; }=new HashSet<long>();
		///<summary>The facts of an appointment beside its columns.</summary>
		public Func<long,AppointmentInPeriod> FuncGetFacts=_ => new AppointmentInPeriod();
		public Func<long,AppointmentPeriodPatient> FuncGetPatient=patNum => new AppointmentPeriodPatient { PatNum=patNum,LName="Sampleton",FName="Sam" };

		public PeriodPractice(FakeApiServer fakeApiServer,FakeSetupListsApi fakeSetupListsApi):base(fakeApiServer) {
			_fakeSetupListsApi=fakeSetupListsApi;
		}

		protected override bool IsOfScreen(string path) {
			return path==PATH;
		}

		protected override JsonObject Make(string path,Dictionary<string,string> dictQuery,JsonObject? jsonObjectSaved) {
			long aptNumSaved=(long?)jsonObjectSaved?["Appointment"]?["AptNum"]??0;
			HashSet<string> hashSetPinned=dictQuery.GetValueOrDefault("PinnedAptNums","").Split(',').Select(x => x==ApiNamedScreen.KEY_SAVED ? aptNumSaved.ToString(CultureInfo.InvariantCulture) : x).ToHashSet();
			string[] arrayOpNums=dictQuery.GetValueOrDefault("OperatoryNums","").Split(',');
			//As the API: neither a view (0 is the view "none", every operatory) nor operatories, no appointments
			bool IsInOperatory(JsonObject document) => dictQuery.ContainsKey("ApptViewNum") || arrayOpNums.Contains(((long?)document["Op"]??0).ToString(CultureInfo.InvariantCulture));
			JsonArray jsonArrayAppointments=new JsonArray();
			HashSet<long> hashSetPatNums=new HashSet<long>();
			foreach(JsonObject document in _fakeSetupListsApi.Documents.Where(x => x.Key.StartsWith("/appointments/",StringComparison.Ordinal)).OrderBy(x => x.Key,StringComparer.Ordinal).Select(x => x.Value)) {
				string date=((string?)document["AptDateTime"]??"").Split('T')[0];
				bool isOnDays=!((string?)document["AptStatus"]).In("UnschedList","Planned") && string.CompareOrdinal(date,dictQuery["DateFrom"])>=0 && string.CompareOrdinal(date,dictQuery["DateTo"])<=0
					&& IsInOperatory(document) && !HashSetOpNumsNotShown.Contains((long?)document["Op"]??0);
				long aptNum=(long)document["AptNum"]!;
				if(!isOnDays && !hashSetPinned.Contains(aptNum.ToString(CultureInfo.InvariantCulture))) {
					continue;
				}
				AppointmentInPeriod appointmentInPeriod=FuncGetFacts(aptNum);
				appointmentInPeriod.ETag=FakeSetupListsApi.ETagOf(document);
				JsonObject appointment=document.DeepClone().AsObject();
				foreach(KeyValuePair<string,JsonNode?> member in ToNode(appointmentInPeriod).Where(x => !appointment.ContainsKey(x.Key)).ToList()) {
					appointment[member.Key]=member.Value?.DeepClone();
				}
				jsonArrayAppointments.Add((JsonNode)appointment);
				hashSetPatNums.Add((long)document["PatNum"]!);
			}
			JsonObject jsonObject=new JsonObject {
				["DateFrom"]=dictQuery["DateFrom"],["DateTo"]=dictQuery["DateTo"],["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(hashSetPatNums.Select(x => (JsonNode)x).ToArray()) },
				["Appointments"]=jsonArrayAppointments,["Patients"]=new JsonArray(hashSetPatNums.Select(x => (JsonNode)ToNode(FuncGetPatient(x))).ToArray()),
			};
			List<long> listNotShown=HashSetOpNumsNotShown.Where(x => dictQuery.ContainsKey("ApptViewNum") || arrayOpNums.Contains(x.ToString(CultureInfo.InvariantCulture))).ToList();
			if(listNotShown.Count>0) {
				jsonObject["OperatoriesNotShown"]=AppointmentCalls.ToArray(listNotShown);
			}
			foreach(string part in dictQuery["Parts"].Split(',').Where(DictParts.ContainsKey)) {
				jsonObject[part]=DictParts[part].DeepClone();
			}
			return jsonObject;
		}
	}

	///<summary>The kit's session and saves, a clock of its own, and a queue in place of the window's thread.</summary>
	internal sealed class PeriodRig:IDisposable {
		public static readonly DateTime Day=new DateTime(2026,12,28);
		private readonly ConcurrentQueue<Action> _queueWindow=new ConcurrentQueue<Action>();
		public readonly AppointmentsApiKit Kit=new AppointmentsApiKit();
		public readonly PeriodPractice Practice;
		public readonly TimersClock Clock=new TimersClock();
		public readonly ApiEventStream Stream;
		public readonly AppointmentPeriodScreen Screen;
		public readonly List<AppointmentPeriodData> ListDrawn=new List<AppointmentPeriodData>();
		public readonly List<ScreenLoadState> ListStates=new List<ScreenLoadState>();
		public Exception? ExceptionFailed;
		public long SignIn=1;
		///<summary>So many times the session cannot be opened.</summary>
		public int CountNoSession;
		public int CountOpened;

		public PeriodRig() {
			B.Defs.FillCacheFromTable(B.Crud.DefCrud.ListToTable(new List<B.Def>(),"Def"));
			B.Providers.FillCacheFromTable(B.Crud.ProviderCrud.ListToTable(new List<B.Provider>()));
			B.Clinics.FillCacheFromTable(B.Crud.ClinicCrud.ListToTable(new List<B.Clinic>()));
			PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Utc,true);
			Practice=new PeriodPractice(Kit.Server,Kit.Api);
			Stream=new ApiEventStream((x,y) => throw new InvalidOperationException(),Clock,isPosition:true,_ => { });
			Stream.History.NotePosition(new ApiEventPosition("s1",Practice.Num,DateTimeOffset.UnixEpoch),out _);
			Screen=new AppointmentPeriodScreen(new ApiScreenSurroundings {
				FuncGetStream=async cancellationToken => {
					await System.Threading.Tasks.Task.Yield();
					Interlocked.Increment(ref CountOpened);
					return Interlocked.Decrement(ref CountNoSession)>=0 ? throw new ApiUnavailableException("getAppointmentPeriod","No answer.") : Stream;
				},
				FuncGetSignIn=() => SignIn,FuncGetTimeZone=() => TimeZoneInfo.Utc,TimeProvider_=Clock,ActionInvoke=_queueWindow.Enqueue,
			},ListDrawn.Add,(x,ex) => {
				ListStates.Add(x);
				ExceptionFailed=ex;
			});
		}

		public static AppointmentPeriodQuestion MakeQuestion(int day=0,params long[] pinnedAptNums) {
			return new AppointmentPeriodQuestion(Day.AddDays(day),Day.AddDays(day)) { ApptViewNum=4,PinnedAptNums=pinnedAptNums };
		}

		///<summary>Stored, with the document that the API serves.</summary>
		public void Store(long aptNum,int day=0,double hour=9,long patNum=5) {
			Kit.Open(aptNum,x => { x.AptDateTime=Day.AddDays(day).AddHours(hour);x.PatNum=patNum; });
		}

		///<summary>Some seconds pass, with whatever is asked and drawn in them; as many more as the program needs until it has the answers (ScreenWaiting).</summary>
		public void Settle(int seconds=10) {
			for(int i=0;i<seconds;i++) {
				PassASecond();
			}
			ScreenWaiting.PassUntil(() => !ScreenWaiting.IsUnderWay<AppointmentPeriodData>(Screen.State,Screen.Question!=null,Screen.Saved),PassASecond,"an answer");
			RunWindow();
		}

		private void PassASecond() {
			for(int i=0;i<4;i++) {
				Thread.Sleep(3);
				ApiEventsFollowedTests.WaitUntil(() => !Practice.IsReading,"the reads");
				RunWindow();
			}
			Clock.Advance(TimeSpan.FromSeconds(1));
		}

		public void RunWindow() {
			while(_queueWindow.TryDequeue(out Action? action)) {
				action();
			}
		}

		///<summary>Opens a day, and forgets what that took.</summary>
		public void Open(int day=0,params long[] pinnedAptNums) {
			Screen.Ask(MakeQuestion(day,pinnedAptNums));
			Settle();
			Assert.AreEqual(ScreenLoadState.Shown,Screen.State,ExceptionFailed?.ToString()??"");
			Forget();
		}

		public void Forget() {
			ListDrawn.Clear();
			ListStates.Clear();
			Kit.Server.ClearRequests();
		}

		public List<RecordedRequest> GetReads() {
			return Kit.Server.GetRequests().Where(x => x.Method=="GET").ToList();
		}

		///<summary>The questions for the schedule: the day of the month, and which appointments beside it.</summary>
		public List<string> GetDaysAsked() {
			return GetReads().Where(x => x.PathAndQuery.Contains("/appointments/Period",StringComparison.Ordinal)).Select(x => {
				Dictionary<string,string> dictQuery=PeriodPractice.ReadQuery(x.PathAndQuery.Split('?')[1]);
				return dictQuery["DateFrom"].Substring(8)+(dictQuery.TryGetValue("PinnedAptNums",out string? pinned) ? " "+pinned : "");
			}).ToList();
		}

		///<summary>The event of a change arrives.</summary>
		public void Happens(long num,int day=0,long patNum=5) {
			ApiEvent apiEvent=new ApiEvent { EventNum=num,Type="appointment.updated",PatNum=patNum,Days=new[] { Day.AddDays(day) } };
			if(Stream.History.Add(apiEvent,out _)) {
				(Screen.Saved as IApiEventFollower)?.Hear(new ApiEventNews(ApiEventNewsKind.Event,apiEvent,"s1"));
			}
		}

		///<summary>moveAppointment, and createRecallAppointment for the pinboard; each change has its number.</summary>
		public void ServeSaves() {
			ServeSaves(Kit,Practice);
		}

		public static void ServeSaves(AppointmentsApiKit kit,PeriodPractice practice) {
			foreach(ApiOperation apiOperation in new[] { ApiOperations.MoveAppointment,ApiOperations.CreateRecallAppointment }) {
				kit.ServePlaced(apiOperation,(call,stored,answer) => {
					stored["AptStatus"]="Scheduled";
					if(apiOperation==ApiOperations.CreateRecallAppointment) {
						stored["AptStatus"]="UnschedList";
						stored["AptDateTime"]=null;
						stored["Op"]=null;
					}
					practice.Change();
				});
			}
		}

		public void Dispose() {
			Screen.Dispose();
			Stream.Dispose();
			Kit.Dispose();
			PracticeClock.FuncGetPracticeTimeOverride=null;
			B.Defs.ClearCache();
			B.Providers.ClearCache();
			B.Clinics.ClearCache();
		}
	}
}
