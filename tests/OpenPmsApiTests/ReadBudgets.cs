// READS-G, piece G9 (docs/specs/api-reads.md, sections 1.1, 10 and 15.1): each screen's budget when it reads through the OpenPMS API (ReadBudgets.tsv),
// the screens built so far, and the rig that counts their calls and takes their time.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using DataConnectionBase;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	///<summary>A row of ReadBudgets.tsv, which has the figures of the design's table. MsCable and MsWifi: with 0.3 and 3 ms added to a trip; null: only never slower than the
	///direct read.</summary>
	internal sealed class ReadBudget {
		public const double LATENCY_CABLE=0.3;
		public const double LATENCY_WIFI=3;
		///<summary>What chance does to a time: below it two times are equal.</summary>
		public const double MS_CHANCE=1;
		public string Screen { get; }
		public int Calls { get; }
		public double? MsCable { get; }
		public double? MsWifi { get; }
		public bool HasPicturesAfter { get; }

		public ReadBudget(string screen,int calls,double? msCable,double? msWifi,bool hasPicturesAfter) {
			Screen=screen;
			Calls=calls;
			MsCable=msCable;
			MsWifi=msWifi;
			HasPicturesAfter=hasPicturesAfter;
		}

		public override string ToString() {
			return FormattableString.Invariant($"{Screen}: calls {Calls}, ms {MsCable} / {MsWifi}, pictures after {HasPicturesAfter}");
		}

		public static List<ReadBudget> ReadAll() {
			string path=Path.Combine(ApiAreaTests.FindRepoRoot(),"tests","OpenPmsApiTests","ReadBudgets.tsv");
			return File.ReadAllLines(path).Skip(1).Select(x => x.Split('\t')).Select(x => new ReadBudget(x[0],int.Parse(x[1],CultureInfo.InvariantCulture),ToMs(x[2]),ToMs(x[3]),x[4]=="yes")).ToList();
		}

		private static double? ToMs(string text) {
			return text=="" ? (double?)null : double.Parse(text,CultureInfo.InvariantCulture);
		}

		///<summary>"" when the requests are within the budget, else what is wrong. isPicture: which requests bring a picture after the screen; only for a screen that has them.</summary>
		public string CheckCalls(IReadOnlyList<RecordedRequest> listRequests,Func<RecordedRequest,bool>? isPicture=null) {
			if(isPicture!=null && !HasPicturesAfter) {
				return Screen+": its budget has no pictures that come after it.";
			}
			List<string> listCalls=listRequests.Where(x => isPicture==null || !isPicture(x)).Select(x => x.Method+" "+x.PathAndQuery.Split('?')[0]).ToList();
			return listCalls.Count<=Calls ? "" : Screen+": calls "+listCalls.Count+", budget "+Calls+": "+string.Join(", ",listCalls);
		}

		///<summary>"" when msApi is within the budget for this latency and no slower than msDirect, else what is wrong.</summary>
		public string CheckTime(double latency,double msApi,double msDirect) {
			string measured=Screen+", "+latency.ToString(CultureInfo.InvariantCulture)+" ms added: "+msApi.ToString("0.0",CultureInfo.InvariantCulture)+" ms";
			double? msBudget=latency==LATENCY_CABLE ? MsCable : latency==LATENCY_WIFI ? MsWifi : null;
			if(msBudget!=null && msApi>msBudget.Value) {
				return measured+", its budget is "+msBudget.Value.ToString(CultureInfo.InvariantCulture)+".";
			}
			return msApi<=msDirect+MS_CHANCE ? "" : measured+", the direct read took "+msDirect.ToString("0.0",CultureInfo.InvariantCulture)+".";
		}
	}

	///<summary>A screen that reads through the API, as its package builds it: how staff open it, both ways. Each package adds its screens to All.</summary>
	internal sealed class ReadScreen {
		///<summary>The screens built so far (docs/specs/api-reads.md, section 15.4).</summary>
		public static readonly IReadOnlyList<ReadScreen> All=PatientSearchScreens.GetAll().Concat(ScheduleScreens.GetAll()).Concat(FamilyScreens.GetAll()).Concat(AccountScreens.GetAll()).Concat(TasksScreens.GetAll()).Concat(TreatScreens.GetAll()).Concat(ImagesScreens.GetAll()).Concat(FormsScreens.GetAll()).Concat(ChartScreens.GetAll()).Concat(ProcedureWindowScreens.GetAll()).ToList();

		///<summary>Its row in ReadBudgets.tsv.</summary>
		public string Screen { get; }
		///<summary>What comes before the click and is not counted: the stand-in's answers, the window.</summary>
		public Action<ReadRig> Prepare { get; set; }=_ => { };
		///<summary>The click, until staff can read what they came for, through the API.</summary>
		public Action<ReadRig> Read { get; }
		///<summary>The same click with the reads of today, through ReadRig.Database.</summary>
		public Action<ReadRig> ReadDirect { get; }
		public Func<RecordedRequest,bool>? IsPicture { get; set; }
		///<summary>ReadDirect takes a file from this computer's disk, where a practice's lies on another computer: the times of the two are written down and not compared.</summary>
		public bool IsFileOnThisComputer { get; set; }
		///<summary>The save itself, for a screen whose budget begins with one: the budget counts what comes beside it.</summary>
		public Func<RecordedRequest,bool>? IsSave { get; set; }
		///<summary>After Read, where calls are counted: long enough for a call that comes late.</summary>
		public Action<ReadRig> Settle { get; set; }=_ => { };

		public ReadScreen(string screen,Action<ReadRig> read,Action<ReadRig> readDirect) {
			Screen=screen;
			Read=read;
			ReadDirect=readDirect;
		}

		///<summary>Today's way, also when another screen of the same run has switched saving through the API on: a module that is read so stores its estimates and plans, and a screen's sample rows are written directly.</summary>
		public static void Direct(Action action) {
			Func<ApiArea,bool>? funcBefore=ApiRouting.FuncIsRoutedOverride;
			ApiRouting.FuncIsRoutedOverride=x => false;
			try {
				action();
			}
			finally {
				ApiRouting.FuncIsRoutedOverride=funcBefore;
			}
		}

		public string CheckCalls(ReadBudget readBudget) {
			using ReadRig readRig=new ReadRig();
			Prepare(readRig);
			readRig.Server.ClearRequests();
			Read(readRig);
			Settle(readRig);
			List<RecordedRequest> listRequests=readRig.Server.GetRequests().ToList();
			if(IsSave!=null && listRequests.RemoveAll(x => IsSave(x))!=1) {
				return Screen+": it is to be one save.";
			}
			return readBudget.CheckCalls(listRequests,IsPicture);
		}

		///<summary>The middle of count times, both ways in turn, with this latency; the first of each, which compiles, is left out.</summary>
		public (double msApi,double msDirect) Measure(ReadRig readRig,double latency,int count=15) {
			readRig.SetLatency(latency);
			List<double> listMsApi=new List<double>();
			List<double> listMsDirect=new List<double>();
			for(int i=0;i<=count;i++) {
				foreach((Action<ReadRig> action,List<double> listMs) in new[] { (Read,listMsApi),(ReadDirect,listMsDirect) }) {
					Prepare(readRig);
					Stopwatch stopwatch=Stopwatch.StartNew();
					action(readRig);
					if(i>0) {
						listMs.Add(stopwatch.Elapsed.TotalMilliseconds);
					}
				}
			}
			return (GetMiddle(listMsApi),GetMiddle(listMsDirect));
		}

		private static double GetMiddle(List<double> listMs) {
			return listMs.OrderBy(x => x).ElementAt(listMs.Count/2);
		}
	}

	///<summary>The program's own transport and session against the stand-in, each trip as long as wanted. The stand-in answers with what a test gives it: its time is not the
	///service's, which its own session measures (docs/specs/api-reads.md, section 10).</summary>
	internal sealed class ReadRig:IDisposable {
		private readonly LatencyRelay _latencyRelayApi;
		private readonly LatencyRelay? _latencyRelayDatabase;
		private readonly string? _relayPortsBefore;
		private readonly ApiTransport _apiTransport;
		public FakeApiServer Server { get; }
		public ApiSession Session { get; }
		///<summary>127.0.0.1:port, the way to this computer's MariaDB with the same latency, for the direct reads; "" where only calls are counted.</summary>
		public string Database => _latencyRelayDatabase==null ? "" : "127.0.0.1:"+_latencyRelayDatabase.Port.ToString(CultureInfo.InvariantCulture);

		public ReadRig(bool isWithDatabase=false) {
			Server=ApiTestKit.StartServer();
			_latencyRelayApi=new LatencyRelay(int.Parse(Server.Address.Split(':')[1],CultureInfo.InvariantCulture));
			if(isWithDatabase) {
				_latencyRelayDatabase=new LatencyRelay(3306);
				_relayPortsBefore=Environment.GetEnvironmentVariable(DevDbTls.RELAY_PORTS_VARIABLE);//the way through the relay is the local test server too, with its TLS
				Environment.SetEnvironmentVariable(DevDbTls.RELAY_PORTS_VARIABLE,_latencyRelayDatabase.Port.ToString(CultureInfo.InvariantCulture));
			}
			_apiTransport=ApiTestKit.CreateTransport("127.0.0.1:"+_latencyRelayApi.Port,new List<string>());
			Session=ApiSession.Open(_apiTransport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1",null);
		}

		///<summary>What a screen made for itself, taken back when the rig ends; the last first.</summary>
		public List<Action> ListAtEnd { get; }=new List<Action>();

		public void SetLatency(double ms) {
			_latencyRelayApi.LatencyMs=ms;
			if(_latencyRelayDatabase!=null) {
				_latencyRelayDatabase.LatencyMs=ms;
			}
		}

		public void Dispose() {
			foreach(Action action in Enumerable.Reverse(ListAtEnd)) {
				action();
			}
			_apiTransport.Dispose();
			_latencyRelayApi.Dispose();
			if(_latencyRelayDatabase!=null) {
				_latencyRelayDatabase.Dispose();
				ConnectionStoreBase.ClearConnectionDictionary();//the read-only server's connection went through the relay
				Environment.SetEnvironmentVariable(DevDbTls.RELAY_PORTS_VARIABLE,_relayPortsBefore);
			}
			Server.Dispose();
		}
	}
}
