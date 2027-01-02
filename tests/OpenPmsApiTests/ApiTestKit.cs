// API-0: what the tests share: the test certificates (made once per run), a transport to the fake API, a clock the tests move, and the log.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Threading;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography.X509Certificates;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;

//The fake API listens on loopback ports and the certificates are made once for the run: the tests take turns.
[assembly: DoNotParallelize]

namespace OpenPmsApi.Tests {
	///<summary>Preferences, each "0", for as long as a test needs any: this suite has no database, and a new Procedure asks for DxIcdVersion. Where an earlier test
	///left some, those stay.</summary>
	public sealed class PrefsFilled:IDisposable {
		private readonly bool _isFilled;
		///<summary>The few that an earlier test left; null: there were none.</summary>
		private readonly List<OpenPmsDentalBusiness.Pref>? _listPrefsBefore;

		public PrefsFilled() {
			if(!OpenPmsDentalBusiness.Prefs.DictIsNull()) {
				if(OpenPmsDentalBusiness.Prefs.GetContainsKey(nameof(OpenPmsDentalBusiness.PrefName.DxIcdVersion))) {
					return;
				}
				_listPrefsBefore=Enum.GetNames(typeof(OpenPmsDentalBusiness.PrefName)).Where(OpenPmsDentalBusiness.Prefs.GetContainsKey).Select(x => OpenPmsDentalBusiness.Prefs.GetOne(x)).ToList();
			}
			_isFilled=true;
			Dictionary<string,OpenPmsDentalBusiness.Pref> dictBefore=(_listPrefsBefore??new List<OpenPmsDentalBusiness.Pref>()).ToDictionary(x => x.PrefName);
			OpenPmsDentalBusiness.Prefs.FillCacheFromTable(OpenPmsDentalBusiness.Crud.PrefCrud.ListToTable(Enum.GetNames(typeof(OpenPmsDentalBusiness.PrefName))
				.Select(x => dictBefore.TryGetValue(x,out OpenPmsDentalBusiness.Pref? pref) ? pref : new OpenPmsDentalBusiness.Pref { PrefName=x,ValueString="0" }).ToList()));
		}

		public void Dispose() {
			if(!_isFilled) {
				return;
			}
			if(_listPrefsBefore==null) {
				OpenPmsDentalBusiness.Prefs.ClearCache();
				return;
			}
			OpenPmsDentalBusiness.Prefs.FillCacheFromTable(OpenPmsDentalBusiness.Crud.PrefCrud.ListToTable(_listPrefsBefore));
		}
	}

	[TestClass]
	public static partial class ApiTestKit {
		private static TestPki? _testPki;
		///<summary>Done once, when the last test of the suite has run.</summary>
		public static readonly List<Action> ListAtEnd=new List<Action>();

		public static TestPki Pki {
			get {
				return _testPki??throw new InvalidOperationException("The test certificates are made in AssemblyInitialize.");
			}
		}

		[AssemblyInitialize]
		public static void AssemblyInitialize(TestContext testContext) {
			OpenPmsDentalTests.TestCodePages.Register();
			MakeCertificates();
			ReleasedServer.WatchRequests();
			StartMore();
		}

		///<summary>What only this suite has, not the others that use this file (KeptDatabase.cs).</summary>
		static partial void StartMore();

		///<summary>For another suite that uses the fake API (BPAYTests), which this assembly's own initialization is not for; it ends with AssemblyCleanup.</summary>
		public static void MakeCertificates() {
			//CA-GPO: no Group Policy root certificates, whatever the computer has, so a missing office CA means what it says.
			DataConnectionBase.OfficeCaGroupPolicy.FuncRootsForTests=() => new System.Collections.Generic.List<System.Security.Cryptography.X509Certificates.X509Certificate2>();
			_testPki??=new TestPki();
		}

		[AssemblyCleanup]
		public static void AssemblyCleanup() {
			ListAtEnd.ForEach(x => x());
			ListAtEnd.Clear();
			_testPki?.Dispose();
			_testPki=null;
			ReleasedServer.AssertNothingFound();
		}

		public static FakeApiServer StartServer(X509Certificate2? x509Certificate2Server=null) {
			return new FakeApiServer(x509Certificate2Server??Pki.Server,Pki.Ca);
		}

		///<summary>A transport to address with the test client certificate and the office CA (or another collection), logging into listLog;
		///apiFailFast, when given, is told of each answer and each call that got none (PERF-FIX).</summary>
		public static ApiTransport CreateTransport(string address,List<string> listLog,TimeProvider? timeProvider=null,
			X509Certificate2Collection? x509Certificate2CollectionCa=null,ApiFailFast? apiFailFast=null,ApiServerClock? apiServerClock=null)
		{
			ApiAddress apiAddress=ApiAddress.Parse(address);
			ApiServerCertificateValidator apiServerCertificateValidator=new ApiServerCertificateValidator(
				x509Certificate2CollectionCa??Pki.GetOfficeCaCollection(),TimeProvider.System);
			Action<string> actionLog=line => {
				lock(listLog) {
					listLog.Add(line);
				}
			};
			HttpClient httpClient=ApiHttp.CreateHttpClient(apiAddress,Pki.Client,apiServerCertificateValidator,actionLog);
			return new ApiTransport(apiAddress,httpClient,apiServerCertificateValidator,actionLog,true,timeProvider,apiFailFast,apiServerClock);
		}
	}

	///<summary>A clock the tests move by hand.</summary>
	public sealed class ManualTimeProvider:TimeProvider {
		private DateTimeOffset _dateTimeNow;
		private readonly object _lock=new object();

		public ManualTimeProvider() {
			_dateTimeNow=DateTimeOffset.UtcNow;
		}

		///<summary>Now, or three hours earlier in the last three hours of the day: for tests that let up to three hours pass and have something of "today",
		///which would become yesterday's when they run shortly before midnight.</summary>
		public static ManualTimeProvider MakeWithinTheDay() {
			ManualTimeProvider manualTimeProvider=new ManualTimeProvider();
			if(manualTimeProvider.GetLocalNow().TimeOfDay>=TimeSpan.FromHours(21)) {
				manualTimeProvider.Advance(TimeSpan.FromHours(-3));
			}
			return manualTimeProvider;
		}

		public override DateTimeOffset GetUtcNow() {
			lock(_lock) {
				return _dateTimeNow;
			}
		}

		public void Advance(TimeSpan timeSpan) {
			List<ManualTimer> listTimersDue;
			lock(_lock) {
				_dateTimeNow+=timeSpan;
				listTimersDue=_listTimers.FindAll(x => x.Due<=_dateTimeNow);
				foreach(ManualTimer manualTimer in listTimersDue) {
					if(manualTimer.Period>TimeSpan.Zero) {
						manualTimer.Due=_dateTimeNow+manualTimer.Period;
					}
					else {
						_listTimers.Remove(manualTimer);
					}
				}
			}
			listTimersDue.ForEach(x => x.Callback(x.State));
		}

		private readonly List<ManualTimer> _listTimers=new List<ManualTimer>();

		///<summary>Runs on the thread that advances the time past it: once for each Advance, also a repeating one whose period went by several times. TimersClock runs it each time.</summary>
		public override ITimer CreateTimer(TimerCallback callback,object? state,TimeSpan dueTime,TimeSpan period) {
			ManualTimer manualTimer=new ManualTimer(this,callback,state);
			manualTimer.Change(dueTime,period);
			return manualTimer;
		}

		private sealed class ManualTimer:ITimer {
			private readonly ManualTimeProvider _manualTimeProvider;
			public readonly TimerCallback Callback;
			public readonly object? State;
			public DateTimeOffset Due;
			public TimeSpan Period;

			public ManualTimer(ManualTimeProvider manualTimeProvider,TimerCallback callback,object? state) {
				_manualTimeProvider=manualTimeProvider;
				Callback=callback;
				State=state;
			}

			public bool Change(TimeSpan dueTime,TimeSpan period) {
				lock(_manualTimeProvider._lock) {
					_manualTimeProvider._listTimers.Remove(this);
					Period=period;
					if(dueTime!=Timeout.InfiniteTimeSpan) {
						Due=_manualTimeProvider._dateTimeNow+dueTime;
						_manualTimeProvider._listTimers.Add(this);
					}
				}
				return true;
			}

			public void Dispose() {
				lock(_manualTimeProvider._lock) {
					_manualTimeProvider._listTimers.Remove(this);
				}
			}

			public System.Threading.Tasks.ValueTask DisposeAsync() {
				Dispose();
				return default;
			}
		}

		///<summary>To the same time of another day: 24 hours are not always a day where the clock is changed for summer time.</summary>
		public void AdvanceDays(int days) {
			DateTime dateTimeLocal=DateTime.SpecifyKind(GetLocalNow().DateTime.AddDays(days),DateTimeKind.Unspecified);
			lock(_lock) {
				_dateTimeNow=new DateTimeOffset(dateTimeLocal).ToUniversalTime();
			}
		}
	}
}
