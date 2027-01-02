// PREDET-SERVER (docs/specs/predetermination-decision.md, section 9): where the practice's server makes and sends the ticked predeterminations (the feature SentByServer), the program makes, sends and
// reports nothing, by any way: the quiet time, another patient, leaving the module, opening the plan, the catch-up at sign-in. Without it the program does it as before. The server can change that while
// the program is open. Against the stand-in of the API; the run itself, which needs a database, is PredetDbTests'. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using BPROCTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;
using Patient=OpenPmsDentalBusiness.Patient;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class PredetSentByServerTests {
		private const long UserNum=7;
		private const long PatNum=4001;
		private const long ProcNum=11;
		private static readonly DateTimeOffset _dateTimeServer=new DateTimeOffset(2026,12,13,18,0,0,TimeSpan.Zero);
		private FakeApiServer _fakeApiServer=null!;
		private ApiTransport _apiTransport=null!;
		///<summary>The patients of the program's own runs.</summary>
		private readonly List<long> _listRuns=new List<long>();

		[TestInitialize]
		public void TestInitialize() {
			_fakeApiServer=ApiTestKit.StartServer();
			_fakeApiServer.Predeterminations=new FakePredeterminationsApi { DateTimeNow=_dateTimeServer };
			_apiTransport=ApiTestKit.CreateTransport(_fakeApiServer.Address,new List<string>());
			ApiConnection.TransportOverride=_apiTransport;
			Security.CurUser=new Userod { UserNum=UserNum,UserName="example" };
			ApiConnection.NoteSignIn(Security.CurUser,ApiAuthMethod.Password);
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.SetupLists;//the catch-up's lease is the API's
			PredetPreAuths.FuncRunOverride=(patNum,listStates,listRenewed,listMayHaveGone) => {
				lock(_listRuns) {
					_listRuns.Add(patNum);
				}
				return new PredetRunResult();
			};
			Fake.Set(PatNum,ProcNum,PredetLogic.STATE_WAITING,x => {
				x.Decision=PredetLogic.DECISION_YES;
				x.DateTDecided=_dateTimeServer.AddDays(-1);
			});
		}

		[TestCleanup]
		public void TestCleanup() {
			PredetPreAuths.FuncRunOverride=null;
			PredetL.FuncClientOverride=null;
			ApiRouting.FuncIsRoutedOverride=x => false;
			ApiRouting.FuncIsReadRoutedOverride=null;
			ApiConnection.EndSession();
			ApiConnection.TransportOverride=null;
			Security.CurUser=null;
			_apiTransport.Dispose();
			_fakeApiServer.Dispose();
		}

		private FakePredeterminationsApi Fake => _fakeApiServer.Predeterminations!;

		private int CountRuns() {
			lock(_listRuns) {
				return _listRuns.Count;
			}
		}

		private static PredetClient MakeClient() {
			return new PredetClient(ApiConnection.GetSession,ApiConnection.GetCapabilities,"api.example.com");
		}

		private static PredetRunResult RunPatient(params long[] arrayRenewed) {
			return PredetPreAuths.RunAndReport(MakeClient(),PatNum,arrayRenewed.ToList(),_dateTimeServer);
		}

		///<summary>The same session all the time: what the server says now counts, not what it said at the sign-in.</summary>
		[TestMethod]
		public void TheServerChangesWhileTheProgramIsOpen_EachRunAsks() {
			foreach(bool isSentByServer in new[] { false,true,false,true }) {
				Fake.IsSentByServer=isSentByServer;
				_listRuns.Clear();
				PredetRunResult predetRunResult=RunPatient();
				Assert.AreEqual(isSentByServer,predetRunResult.IsLeftToServer);
				Assert.AreEqual(isSentByServer ? 0 : 1,CountRuns());
				Assert.AreEqual(isSentByServer ? 0 : 1,RunPatientAgain(isSentByServer),"An estimate that lapsed and was asked for again.");
			}
			Assert.AreEqual(0,Fake.ListCalls.Count(x => x.Contains("ReportNotSent")),"The program reports nothing of it.");
		}

		private int RunPatientAgain(bool isSentByServer) {
			_listRuns.Clear();
			Assert.AreEqual(isSentByServer,RunPatient(ProcNum).IsLeftToServer);
			return CountRuns();
		}

		///<summary>Nobody knows who sends: nothing is made, and the next time tries again.</summary>
		[TestMethod]
		public void WhoSendsCannotBeAsked_NothingIsMade() {
			bool isStatesRead=false;
			PredetClient predetClient=new PredetClient(() => {
				if(isStatesRead && Fake.ListCalls.Any(x => x.Contains("/workflow/predeterminations/Due"))) {
					throw new ApiUnavailableException(ApiOperations.GetCapabilities.OperationId,"The API is not answering.");
				}
				isStatesRead=true;
				return ApiConnection.GetSession();
			},ApiConnection.GetCapabilities,"api.example.com");
			Assert.ThrowsExactly<ApiUnavailableException>(() => PredetPreAuths.RunAndReport(predetClient,PatNum,new List<long>(),_dateTimeServer));
			Assert.AreEqual(0,CountRuns());
		}

		[TestMethod]
		public void NothingTicked_TheServerIsNotAskedWhoSends() {
			ApiConnection.GetSession();
			int countBefore=_fakeApiServer.GetRequests().Count(x => x.PathAndQuery.EndsWith("/capabilities"));
			Fake.Set(PatNum,ProcNum,PredetLogic.STATE_DECLINED,x => x.Decision=PredetLogic.DECISION_NO);
			Assert.IsFalse(RunPatient().IsLeftToServer);
			Assert.AreEqual(countBefore,_fakeApiServer.GetRequests().Count(x => x.PathAndQuery.EndsWith("/capabilities")));
		}

		[TestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public void TheCatchUpAtSignIn(bool isSentByServer) {
			Fake.IsSentByServer=isSentByServer;
			PredetCatchUpResult? predetCatchUpResult=PredetL.RunCatchUp();
			if(isSentByServer) {
				Assert.IsNull(predetCatchUpResult);
				Assert.AreEqual(0,CountRuns());
				Assert.IsNull(Fake.CatchUpRow,"Not even its lease.");
				Assert.IsFalse(Fake.ListCalls.Any(x => x.Contains("/Due")));
				return;
			}
			CollectionAssert.AreEqual(new[] { PatNum },predetCatchUpResult!.ListPatNumsRun);
			CollectionAssert.AreEqual(new[] { PatNum },_listRuns);
		}

		[TestMethod]
		[DataRow("quiet time",false)]
		[DataRow("quiet time",true)]
		[DataRow("another patient",false)]
		[DataRow("another patient",true)]
		[DataRow("leaving the module",false)]
		[DataRow("leaving the module",true)]
		[DataRow("opening the plan",false)]
		[DataRow("opening the plan",true)]
		public void EachWayOfTheModule(string way,bool isSentByServer) {
			Fake.IsSentByServer=isSentByServer;
			PredetL.FuncClientOverride=MakeClient;
			ApiConnection.GetSession();
			int CountAsked() => _fakeApiServer.GetRequests().Count(x => x.PathAndQuery.EndsWith("/capabilities"));
			int countBefore=CountAsked();
			WindowRig.Run(() => {
				using ControlTreat controlTreat=new ControlTreat();
				_=controlTreat.Handle;
				if(way=="opening the plan") {
					PredetRead predetRead=MakeClient().Read(PatNum);
					Assert.AreEqual(isSentByServer,predetRead.IsSentByServer);
					Call(controlTreat,"PredetStartRunIfDue",predetRead);
				}
				else {
					typeof(ControlTreat).GetField("_predetPatNumPending",FLAGS)!.SetValue(controlTreat,PatNum);
					switch(way) {
						case "quiet time":
							Call(controlTreat,"PredetTimerQuiet_Tick",null,EventArgs.Empty);
							break;
						case "another patient":
							Call(controlTreat,"PredetRefreshModuleData",PatNum+1);
							break;
						default:
							Call(controlTreat,"PredetModuleUnselected");
							break;
					}
				}
				HashSet<long> hashSetRunning=(HashSet<long>)typeof(ControlTreat).GetField("_hashSetPredetRunning",FLAGS)!.GetValue(controlTreat)!;
				Assert.AreEqual(1,hashSetRunning.Count,"The way starts a run.");
				Stopwatch stopwatch=Stopwatch.StartNew();
				while(hashSetRunning.Count>0) {
					Assert.IsTrue(stopwatch.Elapsed<TimeSpan.FromSeconds(30),"The run didn't end.");
					Application.DoEvents();
					Thread.Sleep(5);
				}
			});
			Assert.AreEqual(countBefore+1,CountAsked(),"Asked once.");
			Assert.AreEqual(isSentByServer ? 0 : 1,CountRuns(),way);
		}

		///<summary>The server sent it some minutes later: its event has the states read again, for the patient on the screen, also when the server did not send yet as they were read. Not while the program's own run is at them.</summary>
		[TestMethod]
		public void TheServersEvent_ShowsTheNewState() {
			PredetL.FuncClientOverride=MakeClient;
			List<long> listRead=new List<long>();
			PredetL.FuncReadOverride=patNum => {
				listRead.Add(patNum);
				return null;//nothing to draw: a module without a grid's rows
			};
			try {
				WindowRig.Run(() => {
					using ControlTreat controlTreat=new ControlTreat();
					controlTreat.PatientCur=new Patient { PatNum=PatNum };
					foreach((bool isSentByServer,long[]? arrayPatNums,int countExpected,bool isRunning) in new[] { (false,new[] { PatNum },1,false),(false,new[] { PatNum },0,true),(true,new[] { PatNum+1 },0,false),
						(true,new[] { PatNum+1,PatNum },1,false),(true,(long[]?)null,1,false) })
					{
						HashSet<long> hashSetRunning=(HashSet<long>)typeof(ControlTreat).GetField("_hashSetPredetRunning",FLAGS)!.GetValue(controlTreat)!;
						hashSetRunning.Clear();
						if(isRunning) {
							hashSetRunning.Add(PatNum);
						}
						listRead.Clear();
						typeof(ControlTreat).GetField("_predetRead",FLAGS)!.SetValue(controlTreat,new PredetRead { PatNum=PatNum,IsSentByServer=isSentByServer });
						controlTreat.PredetStatesChanged(arrayPatNums);
						Assert.AreEqual(countExpected,listRead.Count,isSentByServer+" "+string.Join(",",arrayPatNums??Array.Empty<long>()));
						if(!isRunning) {
							continue;
						}
						controlTreat.PredetStatesChanged(arrayPatNums);
						Call(controlTreat,"PredetRunEnded",PatNum);
						Assert.AreEqual((1,0),(listRead.Count,hashSetRunning.Count),"Read once after the run, or the cell would say that it will be sent until the next visit.");
						hashSetRunning.Add(PatNum);
						Call(controlTreat,"PredetRunEnded",PatNum);
						Assert.AreEqual(1,listRead.Count,"Nothing was told during this one.");
					}
				});
			}
			finally {
				PredetL.FuncReadOverride=null;
			}
		}

		///<summary>The column says who sends as it is now, not as it was at the sign-in.</summary>
		[TestMethod]
		public void TheColumn_KnowsWhoSendsNow() {
			ApiConnection.GetSession();
			foreach(bool isSentByServer in new[] { false,true,false }) {
				Fake.IsSentByServer=isSentByServer;
				Assert.AreEqual(isSentByServer,MakeClient().Read(PatNum).IsSentByServer);
			}
		}

		private static PredetNotSent MakeNotSent(string reason,long claimNum,params long[] arrayProcNums) {
			return new PredetNotSent { PatNum=PatNum,PlanNum=5,ProcNums=arrayProcNums.ToList(),Reason=reason,ClaimNum=claimNum };
		}

		///<summary>Another computer or the server was first while this program was at it: a refusal is only reported for what is still to be sent, and in no other preauthorization.</summary>
		[TestMethod]
		public void RefusedBecauseAnotherWasFirst_IsNotReported() {
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.TasksCommlog;//the old alerts are looked for through the API
			Fake.Set(PatNum,ProcNum+1,PredetLogic.STATE_WAITING,x => {
				x.Decision=PredetLogic.DECISION_YES;
				x.DateTDecided=_dateTimeServer.AddDays(-1);
			});
			PredetRunResult RunRefused(Action actionMeanwhile,params PredetNotSent[] arrayNotSent) {
				PredetPreAuths.FuncRunOverride=(patNum,listStates,listRenewed,listMayHaveGone) => {
					actionMeanwhile();
					PredetRunResult predetRunResultRefused=new PredetRunResult();
					predetRunResultRefused.ListNotSent.AddRange(arrayNotSent);
					return predetRunResultRefused;
				};
				return RunPatient();
			}
			int CountReported() => Fake.ListCalls.Count(x => x.Contains("ReportNotSent"));
			PredetRunResult predetRunResult=RunRefused(() => { },MakeNotSent(PredetReasons.OTHER,0,ProcNum));
			Assert.AreEqual((1,false),(CountReported(),predetRunResult.IsDoneMeanwhile),"Nobody was first: as ever.");
			predetRunResult=RunRefused(() => Fake.Set(PatNum,ProcNum,PredetLogic.STATE_SENT,x => x.ClaimNum=90),MakeNotSent(PredetReasons.OTHER,0,ProcNum,ProcNum+1));
			Assert.AreEqual((2,true),(CountReported(),predetRunResult.IsChanged));
			CollectionAssert.AreEqual(new[] { ProcNum+1 },predetRunResult.ListNotSent.Single().ProcNums);
			//Made and not sent yet, by another, as its own one could not be made.
			predetRunResult=RunRefused(() => Fake.ListStates.Find(x => x.ProcNum==ProcNum+1)!.ClaimNum=91,MakeNotSent(PredetReasons.OTHER,0,ProcNum+1));
			Assert.AreEqual((2,0),(CountReported(),predetRunResult.ListNotSent.Count));
			//Its own one: that it was not sent is a fact.
			RunRefused(() => Fake.ListStates.Find(x => x.ProcNum==ProcNum+1)!.ClaimNum=92,MakeNotSent(PredetReasons.SEND_FAILED,92,ProcNum+1));
			Assert.AreEqual(3,CountReported());
			//Made by this run and then not found: its number is not in the report, and it is nobody else's.
			PredetPreAuths.FuncRunOverride=(patNum,listStates,listRenewed,listMayHaveGone) => {
				Fake.ListStates.Find(x => x.ProcNum==ProcNum+1)!.ClaimNum=93;
				PredetRunResult predetRunResultMissing=new PredetRunResult();
				predetRunResultMissing.ListClaimNumsCreated.Add(93);
				predetRunResultMissing.ListNotSent.Add(MakeNotSent(PredetReasons.PREAUTHORIZATION_MISSING,0,ProcNum+1));
				return predetRunResultMissing;
			};
			RunPatient();
			Assert.AreEqual(4,CountReported());
			//The server began to do it: it reports its own. But one that may have gone is always said, or the server would send it again.
			predetRunResult=RunRefused(() => Fake.IsSentByServer=true,MakeNotSent(PredetReasons.SEND_FAILED,92,ProcNum+1));
			Assert.AreEqual((4,true),(CountReported(),predetRunResult.IsDoneMeanwhile));
			Fake.IsSentByServer=false;
			RunRefused(() => Fake.IsSentByServer=true,MakeNotSent(PredetReasons.MAY_HAVE_BEEN_SENT,92,ProcNum+1));
			Assert.AreEqual(5,CountReported());
		}

		///<summary>A lapsed one that is ticked again is the server's as any other: it says Waiting from then on, and the cell no longer offers a new one.</summary>
		[TestMethod]
		public void ALapsedOne_TickedAgain_IsTheServers() {
			Fake.IsSentByServer=true;
			Fake.Set(PatNum,ProcNum,PredetLogic.STATE_LAPSED,x => x.Decision=PredetLogic.DECISION_YES);
			MakeClient().Decide(PatNum,new List<long> { ProcNum },PredetLogic.DECISION_YES,"key-1");
			WorkflowPredetermination workflowPredetermination=MakeClient().List(PatNum).Single();
			Assert.AreEqual(PredetLogic.STATE_WAITING,workflowPredetermination.State);
			Assert.IsTrue(RunPatient(ProcNum).IsLeftToServer);
			StringAssert.Contains(PredetLogic.GetCell(true,workflowPredetermination,System.Globalization.CultureInfo.InvariantCulture,isSentByServer:true).ToolTip,"the practice's server sends it by itself");
		}

		///<summary>How the server's sending is, which it says with the states: paused is said in the cell, a problem in its hover text. What a later server says counts as on.</summary>
		[TestMethod]
		public void HowTheServerSends_IsSaid() {
			string GetCell(string serverSending,out string toolTip) {
				Fake.IsSentByServer=serverSending!="";
				Fake.ServerSending=serverSending;
				PredetRead predetRead=MakeClient().Read(PatNum);
				Assert.AreEqual((serverSending!="",serverSending=="" ? null : serverSending),(predetRead.IsSentByServer,predetRead.ServerSending));
				PredetCell predetCell=PredetLogic.GetCell(true,predetRead.Find(ProcNum),System.Globalization.CultureInfo.InvariantCulture,isSentByServer:predetRead.IsSentByServer,serverSending:predetRead.ServerSending);
				toolTip=predetCell.ToolTip;
				return predetCell.Text;
			}
			Assert.AreEqual(PredetLogic.TEXT_PAUSED,GetCell(PredetServerSending.Paused,out string toolTip));
			StringAssert.StartsWith(toolTip,"Waiting: the sending is turned off.");
			Assert.AreEqual(PredetLogic.TEXT_YES,GetCell(PredetServerSending.Failing,out toolTip));
			StringAssert.Contains(toolTip,"see Alerts");
			foreach(string serverSending in new[] { PredetServerSending.On,"Something" }) {
				Assert.AreEqual(PredetLogic.TEXT_YES,GetCell(serverSending,out toolTip));
				StringAssert.Contains(toolTip,"sends it by itself, some minutes after the last tick");
				StringAssert.Contains(toolTip,"When that is done, take the tick away and set it again");
			}
			Assert.AreEqual(PredetLogic.TEXT_YES,GetCell("",out toolTip));
			Assert.IsFalse(toolTip.Contains("server"),toolTip);
			Fake.IsSentByServer=true;
			Fake.ServerSending=PredetServerSending.Paused;
			Assert.AreEqual(PredetServerSending.Paused,MakeClient().DecideWithServer(PatNum,new List<long> { ProcNum },PredetLogic.DECISION_YES,"key-2").ServerSending);
			Assert.IsTrue(RunPatient().IsLeftToServer,"Paused: nobody sends, the program neither.");
		}

		///<summary>No second preauthorization while the server begins with them or stops: what the API answers then is no failure to tell anybody of.</summary>
		[TestMethod]
		[DataRow(409,"record_busy",true)]
		[DataRow(409,"claims_owned_by_program",true)]
		[DataRow(409,"conflict",false)]
		[DataRow(422,"validation_failed",false)]
		[DataRow(503,"record_busy",false)]
		public void NoPreauthorizationBecauseAnotherIsAtIt(int status,string code,bool isAnotherAtIt) {
			Assert.AreEqual(isAnotherAtIt,PreAuthClaims.IsAnotherAtIt(new ApiException("createClaimsFromProcedures",status,code,"","Refused.")));
		}

		///<summary>The API refuses a report because it was sent meanwhile: done, and the states are read again.</summary>
		[TestMethod]
		public void AReportOfWhatWasSentMeanwhile_CountsAsDone() {
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.TasksCommlog;//the old alerts are looked for through the API
			PredetPreAuths.FuncRunOverride=(patNum,listStates,listRenewed,listMayHaveGone) => {
				PredetRunResult predetRunResultRefused=new PredetRunResult();
				predetRunResultRefused.ListNotSent.Add(MakeNotSent(PredetReasons.MAY_HAVE_BEEN_SENT,90,ProcNum));
				Fake.Set(PatNum,ProcNum,PredetLogic.STATE_SENT,x => {
					x.Decision=PredetLogic.DECISION_YES;
					x.ClaimNum=90;
				});
				return predetRunResultRefused;
			};
			PredetRunResult predetRunResult=RunPatient();
			Assert.AreEqual(PredetReportOutcome.SentMeanwhile,predetRunResult.ListReportOutcomes.Single());
			Assert.IsTrue(predetRunResult.IsChanged);
		}

		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		private static void Call(ControlTreat controlTreat,string method,params object?[] arrayArgs) {
			MethodInfo? methodInfo=typeof(ControlTreat).GetMethod(method,FLAGS);
			Assert.IsNotNull(methodInfo,"No method "+method);
			methodInfo!.Invoke(controlTreat,arrayArgs);
		}
	}
}
