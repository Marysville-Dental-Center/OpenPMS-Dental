// The measurements. CountRoundTrips is the one whose figures do not depend on how busy the computer is; MeasureTimes needs a quiet one, except
// for its added latency, which is a check that round trips times latency is what a person waits.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MySqlConnector;
using TestProbeHost;

namespace PerfTests {
	[TestClass]
	public class PerfRunTests {
		///<summary>What a person does, in this order: one line for each click.</summary>
		private static readonly string[] _arrayStepsCount=new[] {
			"module:Appointments","patient:10","patient:40","patient:10",
			"day:1","day:2","day:1","day:-300","day:0","week:1","week:0",
			"clickappt:5","clickappt:9","clickappt:12","openappt","closewindow","openappt","closewindow",
			"minutetick","signaltick","SIGNAL appointment","signaltick","SIGNAL caches","signaltick",
			"selectwindow","typename:S","typename:a","typename:m","closewindow","selectwindow","closewindow",
			"module:Family","patient:40","patient:10","patient:100",
			"module:Account","patient:40","patient:10","patient:100",
			"module:TreatPlan","patient:40","patient:10","patient:100",
			"module:Chart","patient:40","patient:10","patient:100","patient:202","patient:205","patient:202",
			"module:Imaging","patient:40","patient:205","patient:202","patient:40","patient:202",
			"mount:1","document:19","mount:1","document:59","document:59","document:60","mount:1","patient:205","mount:2",
			"module:Manage","module:Appointments","module:Family","module:Account","module:TreatPlan","module:Chart","module:Imaging","module:Appointments",
		};

		///<summary>The steps repeated for times: each was done once before, so what is compiled and loaded once is left out.</summary>
		private static readonly string[] _arrayStepsTime=new[] {
			"module:Appointments","patient:10","patient:40","day:1","day:0","clickappt:5","openappt","closewindow","selectwindow","closewindow",
			"module:Family","patient:10","patient:40","module:Account","patient:10","patient:40","module:TreatPlan","patient:10","patient:40",
			"module:Chart","patient:10","patient:40","module:Imaging","patient:205","patient:202","mount:1","document:59","document:60",
		};

		///<summary>Queries, round trips, bytes and image files of each step, with who asked for them.</summary>
		[TestMethod]
		public void CountRoundTrips() {
			PerfEnv.RequireOn();
			using PerfDb perfDb=new PerfDb();
			WriteSizes(perfDb);
			PerfReport perfReport=new PerfReport("count",true);
			using PerfSession perfSession=new PerfSession(perfDb,true);
			perfReport.Add("1","start",perfSession.ListWire,perfSession.ListLines);
			foreach(string step in _arrayStepsCount) {
				if(step.StartsWith("SIGNAL ",StringComparison.Ordinal)) {
					InsertSignals(perfDb,step=="SIGNAL appointment");
					continue;
				}
				perfSession.Run(step);
				perfReport.Add("1",step,perfSession.ListWire,perfSession.ListLines);
			}
			Assert.IsTrue(perfSession.CountErrors<5,"Too many steps failed: see "+PerfEnv.GetOutFile("count-steps.tsv"));
		}

		///<summary>The same steps without the recorder, with a network's latency added by the relay: 0, 0.3, 3 and 10 ms for each round trip.</summary>
		[TestMethod]
		public void MeasureLatency() {
			PerfEnv.RequireOn();
			using PerfDb perfDb=new PerfDb();
			PerfReport perfReport=new PerfReport("latency",false);
			using PerfSession perfSession=new PerfSession(perfDb,false);
			foreach(string step in _arrayStepsTime) {
				perfSession.Run(step);
			}
			foreach(double latency in new[] { 0,0.3,3,10 }) {
				perfSession.LatencyMs=latency;
				foreach(string step in _arrayStepsTime) {
					perfSession.Run(step);
					perfReport.Add(latency.ToString(CultureInfo.InvariantCulture),step,perfSession.ListWire,perfSession.ListLines);
				}
			}
			Assert.AreEqual(0,perfSession.CountErrors,"Steps failed: see "+PerfEnv.GetOutFile("latency-steps.tsv"));
		}

		///<summary>The start of the program and the first and second time of each step, OPMS_PERF_RUNS times, without the recorder. The program takes
		///the runtime's settings from the environment (DOTNET_TieredPGO, DOTNET_TieredCompilation, DOTNET_ReadyToRun), and OPMS_PERF_PROGRAM names
		///another build of it.</summary>
		[TestMethod]
		public void MeasureTimes() {
			PerfEnv.RequireOn();
			using PerfDb perfDb=new PerfDb();
			PerfReport perfReport=new PerfReport("times",false);
			for(int i=1;i<=PerfEnv.Runs;i++) {
				using PerfSession perfSession=new PerfSession(perfDb,false);
				perfReport.Add(i+"-first","start",perfSession.ListWire,perfSession.ListLines);
				foreach(string pass in new[] { "first","second","third" }) {
					foreach(string step in _arrayStepsTime) {
						perfSession.Run(step);
						perfReport.Add(i+"-"+pass,step,perfSession.ListWire,perfSession.ListLines);
					}
				}
			}
		}

		///<summary>READS-L5 (docs/specs/api-reads.md, section 15.2): the start as it is and with the lists from the OpenPMS API, OPMS_PERF_RUNS times in turn: the calls and the trips that are left, with who
		///asks for them. The other areas are still read from the database, so this start is not without a trip; of the lists that the API has none may be read there after the sign-in.</summary>
		[TestMethod]
		public void MeasureStart_WithTheListsOfTheApi() {
			PerfEnv.RequireOn();
			using PerfDb perfDb=new PerfDb();
			PerfReport perfReport=new PerfReport("startapi",true);
			StringBuilder stringBuilder=new StringBuilder("run\tcall\tkbReceived\tatMs\tmsOfStandIn\tquery\r\n");
			List<string> listCallsFirst=new List<string>();
			for(int i=1;i<=PerfEnv.Runs;i++) {
				foreach(bool isApi in new[] { false,true }) {
					using PerfApi perfApi=isApi ? new PerfApi(perfDb.Name) : null;
					using PerfSession perfSession=new PerfSession(perfDb,i==1,perfApi);
					string run=i+(isApi ? "-api" : "-database");
					perfReport.Add(run,"start",perfSession.ListWire,perfSession.ListLines);
					if(perfApi==null) {
						continue;
					}
					List<(string call,string query,long bytes,double ms,DateTime received)> listCalls=perfApi.GetCalls();
					listCalls.ForEach(x => stringBuilder.Append(run+"\t"+x.call+"\t"+(x.bytes/1024.0).ToString("0.0",CultureInfo.InvariantCulture)+"\t"+PerfReport.GetAtMs(perfSession.ListWire,Stopwatch.GetTimestamp()-(long)((DateTime.Now-x.received).TotalSeconds*Stopwatch.Frequency))+"\t"+x.ms.ToString("0",CultureInfo.InvariantCulture)+"\t"+x.query+"\r\n"));
					if(listCallsFirst.Count==0) {
						listCallsFirst=listCalls.Select(x => x.call).ToList();
					}
				}
			}
			File.WriteAllText(PerfEnv.GetOutFile("startapi-calls.tsv"),stringBuilder.ToString());
			//Without a user: the program's status and the heartbeat. With one: the session, the stream and the lists.
			CollectionAssert.AreEquivalent(new[] { "GET /api/v1/programstatus","POST /api/v1/computers/Heartbeat","POST /api/v1/auth/sessions","GET /api/v1/events","GET /api/v1/referencedata" },
				listCallsFirst,string.Join(", ",listCallsFirst));
		}

		///<summary>What one query costs in round trips with the driver as the program sets it up, with the session's reset off, and with a new
		///connection: the relay's count and, with 10 ms added to each, the time.</summary>
		[TestMethod]
		public void MeasureConnections() {
			PerfEnv.RequireOn();
			StringBuilder stringBuilder=new StringBuilder("case\tqueries\tconnects\tresets\troundTrips\tmsPerQueryAt10ms\tkinds\r\n");
			using MySqlConnection connectionSetup=PerfDb.Open("");
			using WireProxy wireProxy=new WireProxy();
			foreach((string name,string options) in new[] { ("as the program","") ,("ConnectionReset=False","ConnectionReset=False;"),("Pooling=False","Pooling=False;") }) {
				for(int i=0;i<2;i++) {//the pool's connection is made by the first query of the first pass
					wireProxy.LatencyMs=i==0 ? 0 : 10;
					int index=wireProxy.CountCommands;
					Stopwatch stopwatch=Stopwatch.StartNew();
					const int COUNT=20;
					for(int j=0;j<COUNT;j++) {
						using MySqlConnection connection=PerfDb.Open("",wireProxy.Port,options);
						using MySqlCommand command=new MySqlCommand("SELECT "+j,connection);
						command.ExecuteScalar();
					}
					double ms=stopwatch.Elapsed.TotalMilliseconds;
					List<WireCommand> listWire=wireProxy.GetFrom(index);
					stringBuilder.Append(string.Join("\t",name+(i==0 ? " (first)" : ""),COUNT,listWire.Count(x => x.Kind=="Connect"),listWire.Count(x => x.Kind=="Reset"),
						listWire.Sum(x => x.Turns),(ms/COUNT).ToString("0.0",CultureInfo.InvariantCulture),
						string.Join(", ",listWire.GroupBy(x => x.Kind+(x.Kind=="Query" && !x.Sql.StartsWith("SELECT ",StringComparison.Ordinal) ? " "+x.Sql : ""))
							.Select(x => x.Count()+" "+x.Key+" in "+x.Sum(y => y.Turns)+" round trips"))));
					stringBuilder.Append("\r\n");
				}
			}
			File.WriteAllText(PerfEnv.GetOutFile("connections.tsv"),stringBuilder.ToString());
			MySqlConnection.ClearAllPools();
		}

		///<summary>How many connections one workstation holds open at one time: at the start, with modules opened quickly after each other, and when it is left alone.</summary>
		[TestMethod]
		public void MeasureOpenConnections() {
			PerfEnv.RequireOn();
			using PerfDb perfDb=new PerfDb();
			StringBuilder stringBuilder=new StringBuilder("msAdded\tstep\topenAfter\tpeak\r\n");
			using PerfSession perfSession=new PerfSession(perfDb,false);
			double latency=0;
			void Add(string step) {
				(int open,int peak)=perfSession.ResetPeak();
				stringBuilder.Append(latency+"\t"+step+"\t"+open+"\t"+peak+"\r\n");
			}
			Add("start");
			foreach(double latencyMs in new double[] { 0,3 }) {//a slower way keeps each connection longer, so more are needed at one time
				latency=latencyMs;
				perfSession.LatencyMs=latencyMs;
				foreach(string step in new[] { "patient:202","modules:Imaging,Appointments","modules:Imaging,Appointments,Imaging,Appointments,Imaging","patient:205","patient:202","mount:1",
					"modules:Chart,Imaging,Account,Appointments,Family,Imaging","openappt","closewindow" })
				{
					if(step=="openappt") {
						perfSession.Run("module:Appointments");
						perfSession.Run("clickappt:5");
					}
					perfSession.Run(step);
					Add(step);
				}
			}
			using(MySqlConnection connection=PerfDb.Open("")) {
				using MySqlCommand command=new MySqlCommand("SELECT @@max_connections",connection);
				stringBuilder.Append("\tmax_connections of this server\t"+command.ExecuteScalar()+"\t\r\n");
			}
			File.WriteAllText(PerfEnv.GetOutFile("open-connections.tsv"),stringBuilder.ToString());
			Assert.AreEqual(0,perfSession.CountErrors);
		}

		///<summary>What another computer's work leaves for this one's signal timer.</summary>
		private static void InsertSignals(PerfDb perfDb,bool isAppointment) {
			using MySqlConnection connection=PerfDb.Open(perfDb.Name);
			//The program reads the signals after the last it saw and before this second: dated back, they could fall into the second it has read already. The wait below lets the second pass.
			string sqlTime="NOW()";
			if(isAppointment) {
				PerfDb.Exec(connection,"INSERT INTO signalod (DateViewing,SigDateTime,FKey,FKeyType,IType,RemoteRole,MsgValue) VALUES (CURDATE(),"+sqlTime+",1,'Provider',"
					+(int)OpenPmsDentalBusiness.InvalidType.Appointment+",0,''),(CURDATE(),"+sqlTime+",1,'Operatory',"+(int)OpenPmsDentalBusiness.InvalidType.Appointment+",0,'')");
			}
			else {
				PerfDb.Exec(connection,"INSERT INTO signalod (SigDateTime,FKey,FKeyType,IType,RemoteRole,MsgValue) VALUES ("+sqlTime+",0,'',"
					+(int)OpenPmsDentalBusiness.InvalidType.Defs+",0,''),("+sqlTime+",0,'',"+(int)OpenPmsDentalBusiness.InvalidType.Prefs+",0,''),("+sqlTime+",0,'',"
					+(int)OpenPmsDentalBusiness.InvalidType.ProcCodes+",0,'')");
			}
			System.Threading.Thread.Sleep(2100);
		}

		private static void WriteSizes(PerfDb perfDb) {
			StringBuilder stringBuilder=new StringBuilder();
			foreach(string table in new[] { "patient","appointment","procedurelog","claim","claimproc","payment","commlog","recall","schedule","document","mountitem" }) {
				stringBuilder.Append(table+"\t"+perfDb.Scalar("SELECT COUNT(*) FROM "+table)+"\r\n");
			}
			stringBuilder.Append("appointments today\t"+perfDb.Scalar("SELECT COUNT(*) FROM appointment WHERE DATE(AptDateTime)=CURDATE()")+"\r\n");
			File.WriteAllText(PerfEnv.GetOutFile("sizes.tsv"),stringBuilder.ToString());
		}
	}

	///<summary>A started program with its relay; Run runs a step and keeps what both sides recorded.</summary>
	internal sealed class PerfSession:IDisposable {
		private readonly WireProxy _wireProxy=new WireProxy();
		private readonly ProbeProcess _probeProcess;
		internal List<WireCommand> ListWire;
		internal List<string> ListLines;
		internal int CountErrors;

		///<summary>perfApi (READS-L5): a stand-in OpenPMS API that the lists come from.</summary>
		internal PerfSession(PerfDb perfDb,bool isRecording,PerfApi perfApi=null) {
			try {
				string pathExe=Path.Combine(PerfEnv.ProgramFolder,"OpenPmsDental.exe");
				_probeProcess=ProbeProcess.StartInProgram(pathExe,typeof(PerfDriverHost),TimeSpan.FromMinutes(5));
				string[] arrayArgs=new[] { "ServerName=127.0.0.1:"+_wireProxy.Port,"DatabaseName="+perfDb.Name,"MySqlUser=root","MySqlPassword=","UserName=Admin",
					"OdPassword="+PerfDb.PASSWORD,"PatNum=1","Module=Appointments" };
				ListLines=ProbeText.SplitList(_probeProcess.Call("Start",pathExe,isRecording ? "1" : "0",ProbeText.JoinList(arrayArgs),perfApi?.Arg??"")).ToList();
				ListWire=_wireProxy.GetFrom(0);
			}
			catch(Exception ex) {
				string error=_probeProcess?.ErrorOutput??"";
				Dispose();
				throw new InvalidOperationException("The program was not started. "+error,ex);
			}
		}

		internal double LatencyMs {
			set { _wireProxy.LatencyMs=value; }
		}

		internal (int open,int peak) ResetPeak() {
			return _wireProxy.ResetPeak();
		}

		internal void Run(string step) {
			int index=_wireProxy.CountCommands;
			try {
				ListLines=ProbeText.SplitList(_probeProcess.Call("Step",step)).ToList();
			}
			catch(InvalidOperationException ex) {//the step's own error: noted, and the next step goes on
				ListLines=new List<string> { "error\t"+ex.Message.Replace('\t',' ').Replace("\r"," ").Replace("\n"," ") };
				CountErrors++;
			}
			ListWire=_wireProxy.GetFrom(index);
		}

		public void Dispose() {
			if(_probeProcess!=null) {
				try {
					_probeProcess.Call("Stop");
				}
				catch(Exception ex) when(ex is InvalidOperationException || ex is TimeoutException || ex is IOException) {
					Trace.WriteLine("The program was ended without its Stop: "+ex.Message);
				}
				_probeProcess.Dispose();
			}
			_wireProxy.Dispose();
		}
	}
}
