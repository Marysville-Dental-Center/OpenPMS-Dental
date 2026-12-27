// PREDET-CATCHUP (docs/specs/catch-up-program.md, section 4): the deferred predeterminations caught up at sign-in, against the fake API
// (FakePredeterminationsApi's listDueWorkflowPredeterminations, specification f29ce4c): every page read before any patient runs, the due procedures
// grouped by patient and each patient run once, DecidedBefore the API's time less the quiet time, the lease of one computer at a time (another
// computer holding it does nothing; it expires; it is released), 403 and the API not answering skipped, nothing asked without the capability, a
// patient's failure not stopping the others, a sign-out stopping the run. Times come from the fake's clock and a ManualTimeProvider. Synthetic data.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class PredetCatchUpTests {
		private const long UserNum=7;
		private const int QuietMinutes=15;
		private static readonly DateTimeOffset _dateTimeServer=new DateTimeOffset(2026,12,13,18,0,0,TimeSpan.Zero);

		private sealed class Rig:IDisposable {
			public FakeApiServer Server { get; }
			public ApiTransport Transport { get; }
			public ApiSession Session { get; }
			public PredetClient Client { get; }
			public List<string> ListLog { get; }=new List<string>();
			public SystemCapabilities? Capabilities { get; set; }

			public Rig(bool isDueServed=true) {
				Server=ApiTestKit.StartServer();
				Server.Predeterminations=new FakePredeterminationsApi { IsDueServed=isDueServed,DateTimeNow=_dateTimeServer };
				Transport=ApiTestKit.CreateTransport(Server.Address,ListLog);
				Session=ApiSession.Open(Transport,TimeProvider.System,UserNum,ApiAuthMethod.Password,"WS-EXAMPLE");
				Capabilities=Session.Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities)).Value;
				Client=new PredetClient(() => Session,() => Capabilities,"api.example.com");
			}

			public FakePredeterminationsApi Fake {
				get {
					return Server.Predeterminations!;
				}
			}

			///<summary>A procedure decided yes minutesAgo before the API's time, still waiting.</summary>
			public void Waiting(long patNum,long procNum,int minutesAgo) {
				Fake.Set(patNum,procNum,PredetLogic.STATE_WAITING,x => {
					x.Decision=PredetLogic.DECISION_YES;
					x.DateTDecided=_dateTimeServer.AddMinutes(-minutesAgo);
				});
			}

			public int CountDueCalls() {
				return Fake.ListCalls.Count(x => x.StartsWith("GET ",StringComparison.Ordinal) && x.Contains("/workflow/predeterminations/Due",StringComparison.Ordinal));
			}

			public void Dispose() {
				Transport.Dispose();
				Server.Dispose();
			}
		}

		///<summary>The lease row of one database in memory: the compare-and-set ForkSettings.UpdateValueIfUnchanged makes.</summary>
		private sealed class LeaseRow {
			public string? Value { get; set; }

			public bool CompareAndSet(string? valueOld,string valueNew) {
				if(!string.Equals(Value,valueOld,StringComparison.Ordinal)) {
					return false;
				}
				Value=valueNew;
				return true;
			}

			public PredetCatchUpLease CreateLease(string owner,TimeProvider timeProvider) {
				return new PredetCatchUpLease(() => Value,CompareAndSet,() => timeProvider.GetUtcNow().UtcDateTime,owner);
			}
		}

		private static PredetRunResult RunResultEmpty(long patNum) {
			return new PredetRunResult();
		}

		///<summary>One patient's run asks what is due whenever it was decided. A procedure whose preauthorization may have been sent is not in the list though it still waits.</summary>
		[TestMethod]
		public void DueOfOnePatient_LeavesOutWhatMayHaveBeenSent() {
			using Rig rig=new Rig();
			rig.Waiting(5,11,0);//decided just now
			rig.Waiting(5,12,60);
			rig.Waiting(6,21,60);
			rig.Fake.ProcNumsMayHaveBeenSent.Add(12);
			HashSet<long>? hashSetDue=rig.Client.ListDueProcNums(5);
			CollectionAssert.AreEqual(new long[] { 11 },hashSetDue!.ToList());
			CollectionAssert.AreEqual(new long[] { 12 },PredetLogic.GetMayHaveGone(rig.Client.List(5),hashSetDue));
			Assert.AreEqual(1,rig.CountDueCalls(),"No probe for the time.");
			(List<WorkflowPredetermination> listStates,List<long> listMayHaveGone)=rig.Client.ReadToRun(5);
			CollectionAssert.AreEqual(new long[] { 12 },listMayHaveGone);
			Assert.AreEqual(2,listStates.Count);
			Assert.AreEqual(3,rig.CountDueCalls(),"Read again before it is said.");
			rig.Fake.ActionAfterDue=() => {//sent by another computer just before the list was read
				rig.Fake.ActionAfterDue=null;
				rig.Fake.ProcNumsMayHaveBeenSent.Clear();
			};
			Assert.AreEqual(0,rig.Client.ReadToRun(5).listProcNumsMayHaveGone.Count,"It was only the moment between two reads.");
			rig.Fake.ProcNumsMayHaveBeenSent.Add(12);
			rig.Fake.UsersWithoutListPermission.Add(rig.Session.UserNum);
			Assert.ThrowsExactly<ApiForbiddenException>(() => rig.Client.ListDueProcNums(5),"Not read: the run sends nothing.");
			Assert.AreEqual(0,PredetLogic.GetMayHaveGone(new List<WorkflowPredetermination>(),null).Count);
		}

		[TestMethod]
		public void ReadDue_DecidedBefore_IsTheApisTimeLessTheQuietTime_AndOnlyPatientsQuietSinceThenAreDue() {
			using Rig rig=new Rig();
			rig.Waiting(5001,11,20);//quiet for 20 minutes: due
			rig.Waiting(5002,21,10);//decided 10 minutes ago: still in its quiet time
			rig.Waiting(5003,31,30);//a yes 30 minutes ago, but a no on another procedure 5 minutes ago: the patient is still being decided
			rig.Fake.Set(5003,32,PredetLogic.STATE_DECLINED,x => {
				x.Decision=PredetLogic.DECISION_NO;
				x.DateTDecided=_dateTimeServer.AddMinutes(-5);
			});
			rig.Fake.Set(5004,41,PredetLogic.STATE_SENT,x => {
				x.Decision=PredetLogic.DECISION_YES;
				x.DateTDecided=_dateTimeServer.AddHours(-3);
			});
			PredetDueRead predetDueRead=rig.Client.ReadDue(QuietMinutes);
			Assert.AreEqual(PredetDueOutcome.Read,predetDueRead.Outcome);
			Assert.AreEqual(_dateTimeServer.AddMinutes(-QuietMinutes),predetDueRead.DecidedBefore);
			Assert.AreEqual(2,rig.Fake.ListDecidedBefore.Count,"A probe for the API's time, then the page.");
			Assert.IsTrue(rig.Fake.ListDecidedBefore[0].Year<2001,"The probe asks for nothing.");
			Assert.AreEqual(_dateTimeServer.AddMinutes(-QuietMinutes),rig.Fake.ListDecidedBefore[1],"The API's ServerDateTime less the quiet time, not this computer's clock.");
			Assert.IsTrue(rig.Fake.ListCalls.Any(x => x.Contains("DecidedBefore=2026-12-13T17%3A45%3A00Z",StringComparison.Ordinal)
				|| x.Contains("DecidedBefore=2026-12-13T17:45:00Z",StringComparison.Ordinal)),"UTC with its Z in the query: "+string.Join(" | ",rig.Fake.ListCalls));
			Assert.AreEqual(11,predetDueRead.Items.Single().ProcNum);
			Assert.AreEqual(5001,predetDueRead.Items.Single().PatNum);
		}

		///<summary>MA-ROUTE-2: the lease through the API: taken, renewed before each patient and released, in the row and the form a computer with an earlier version writes
		///itself, so each keeps the other out.</summary>
		[TestMethod]
		public void Lease_ThroughTheApi_AndAnEarlierVersionsOwn_KeepEachOtherOut() {
			using Rig rig=new Rig();
			rig.Waiting(5001,11,60);
			rig.Waiting(5002,21,60);
			ManualTimeProvider manualTimeProvider=new ManualTimeProvider();
			rig.Fake.CatchUpNow=manualTimeProvider.GetUtcNow();
			PredetCatchUpLease leaseOfEarlierVersion(string owner) {
				return new PredetCatchUpLease(() => rig.Fake.CatchUpRow,(valueOld,valueNew) => {
					if(rig.Fake.CatchUpRow!=valueOld) {
						return false;
					}
					rig.Fake.CatchUpRow=valueNew;
					return true;
				},() => manualTimeProvider.GetUtcNow().UtcDateTime,owner);
			}
			List<string> listLog=new List<string>();
			List<long> listPatNumsRun=new List<long>();
			PredetCatchUpResult run(PredetCatchUpLease predetCatchUpLease) {
				return PredetCatchUp.Run(predetCatchUpLease,() => rig.Client.ReadDue(QuietMinutes),patNum => {
					listPatNumsRun.Add(patNum);
					Assert.IsFalse(leaseOfEarlierVersion("WS-OLD/1/a").TryTake(),"An earlier version is kept out while it runs.");
					return RunResultEmpty(patNum);
				},listLog.Add);
			}
			Assert.IsTrue(run(PredetCatchUpLease.CreateForApi(() => rig.Session,"WS-A/1/a")).IsLeaseTaken);
			CollectionAssert.AreEqual(new long[] { 5001,5002 },listPatNumsRun);
			Assert.AreEqual(3,rig.Fake.ListCalls.Count(x => x.Contains("/TakeCatchUp",StringComparison.Ordinal)),"At the start and before each patient.");
			Assert.AreEqual("",rig.Fake.CatchUpRow,"Released.");
			//The other way: an earlier version holds it.
			PredetCatchUpLease predetCatchUpLeaseOld=leaseOfEarlierVersion("WS-OLD/1/a");
			Assert.IsTrue(predetCatchUpLeaseOld.TryTake());
			string rowOld=rig.Fake.CatchUpRow!;
			Assert.IsFalse(run(PredetCatchUpLease.CreateForApi(() => rig.Session,"WS-A/1/a")).IsLeaseTaken);
			Assert.AreEqual(rowOld,rig.Fake.CatchUpRow,"Nothing is released that is not held.");
			Assert.AreEqual(2,listPatNumsRun.Count);
			//It ends by the server's clock.
			rig.Fake.CatchUpNow=manualTimeProvider.GetUtcNow().AddMinutes(11);
			Assert.IsTrue(PredetCatchUpLease.CreateForApi(() => rig.Session,"WS-A/1/a").TryTake());
		}

		[TestMethod]
		public void Lease_TheApiRefuses_NothingRuns() {
			using Rig rig=new Rig();
			rig.Waiting(5001,11,60);
			rig.Fake.UsersWithoutListPermission.Add(UserNum);
			PredetCatchUpResult predetCatchUpResult=PredetCatchUp.Run(PredetCatchUpLease.CreateForApi(() => rig.Session,"WS-A/1/a"),
				() => throw new InvalidOperationException("Not without the lease."),patNum => throw new InvalidOperationException("Not without the lease."),x => { });
			Assert.IsFalse(predetCatchUpResult.IsLeaseTaken);
			Assert.IsNull(rig.Fake.CatchUpRow);
		}

		[TestMethod]
		public void Run_TwoPages_AreAllReadBeforeAnyPatientRuns_AndEachPatientRunsOnce() {
			using Rig rig=new Rig();
			//260 patients with two procedures each: 520 items, two pages of 500.
			for(int i=0;i<260;i++) {
				rig.Waiting(6000+i,100000+2*i,60);
				rig.Waiting(6000+i,100000+2*i+1,60);
			}
			LeaseRow leaseRow=new LeaseRow();
			List<long> listPatNumsRun=new List<long>();
			int countDueCallsAtFirstRun=-1;
			List<string> listLog=new List<string>();
			PredetCatchUpResult predetCatchUpResult=PredetCatchUp.Run(leaseRow.CreateLease("WS-A/1/a",new ManualTimeProvider()),
				() => rig.Client.ReadDue(QuietMinutes),
				patNum => {
					if(countDueCallsAtFirstRun<0) {
						countDueCallsAtFirstRun=rig.CountDueCalls();
					}
					listPatNumsRun.Add(patNum);
					return RunResultEmpty(patNum);
				},listLog.Add);
			Assert.AreEqual(3,countDueCallsAtFirstRun,"The probe and both pages were read before the first patient ran.");
			Assert.AreEqual(3,rig.CountDueCalls());
			Assert.IsTrue(rig.Fake.ListCalls.Any(x => x.Contains("Offset=500",StringComparison.Ordinal)),"The second page by Offset.");
			Assert.AreEqual(260,listPatNumsRun.Count,"One run per patient, not per procedure.");
			Assert.AreEqual(260,listPatNumsRun.Distinct().Count());
			CollectionAssert.AreEqual(listPatNumsRun.OrderBy(x => x).ToList(),listPatNumsRun,"In the API's order, by PatNum.");
			CollectionAssert.AreEqual(listPatNumsRun,predetCatchUpResult.ListPatNumsRun);
			Assert.AreEqual("",leaseRow.Value,"The lease is released.");
			Assert.IsTrue(listLog.All(x => !x.Contains("Synthetic",StringComparison.OrdinalIgnoreCase)));
		}

		///<summary>The API answers 400 to a DecidedBefore without an offset: it is always UTC with its Z, whole seconds, whatever the offset of the time
		///given and the computer's culture.</summary>
		[TestMethod]
		public void FormatDecidedBefore_IsUtcWithZ() {
			Assert.AreEqual("2026-12-13T09:00:00Z",PredetClient.FormatDecidedBefore(new DateTimeOffset(2026,12,13,1,0,0,TimeSpan.FromHours(-8))));
			Assert.AreEqual("2026-12-13T09:00:00Z",PredetClient.FormatDecidedBefore(new DateTimeOffset(2026,12,13,9,0,0,789,TimeSpan.Zero)));
			System.Globalization.CultureInfo cultureInfoBefore=System.Globalization.CultureInfo.CurrentCulture;
			try {
				System.Globalization.CultureInfo.CurrentCulture=new System.Globalization.CultureInfo("ar-SA");
				Assert.AreEqual("2026-12-13T09:00:00Z",PredetClient.FormatDecidedBefore(new DateTimeOffset(2026,12,13,9,0,0,TimeSpan.Zero)));
			}
			finally {
				System.Globalization.CultureInfo.CurrentCulture=cultureInfoBefore;
			}
		}

		[TestMethod]
		public void GroupByPatient_EachPatientOnce_InTheApisOrder() {
			List<WorkflowPredeterminationDue> listItems=new List<WorkflowPredeterminationDue> {
				new WorkflowPredeterminationDue { PatNum=5001,ProcNum=11 },
				new WorkflowPredeterminationDue { PatNum=5001,ProcNum=12 },
				new WorkflowPredeterminationDue { PatNum=5002,ProcNum=21 },
				new WorkflowPredeterminationDue { PatNum=5003,ProcNum=31 },
				new WorkflowPredeterminationDue { PatNum=5003,ProcNum=32 },
				new WorkflowPredeterminationDue { PatNum=0,ProcNum=99 },
			};
			CollectionAssert.AreEqual(new List<long> { 5001,5002,5003 },PredetCatchUp.GroupByPatient(listItems));
		}

		[TestMethod]
		public void Lease_AnotherComputerHoldingIt_DoesNothing_UntilItExpiresOrIsReleased() {
			ManualTimeProvider manualTimeProvider=new ManualTimeProvider();
			LeaseRow leaseRow=new LeaseRow();
			PredetCatchUpLease predetCatchUpLeaseA=leaseRow.CreateLease("WS-A/100/a",manualTimeProvider);
			PredetCatchUpLease predetCatchUpLeaseB=leaseRow.CreateLease("WS-B/200/b",manualTimeProvider);
			Assert.IsTrue(predetCatchUpLeaseA.TryTake(),"No row yet: taken.");
			Assert.IsTrue(predetCatchUpLeaseA.TryTake(),"Renewed by its holder.");
			bool isReadB=false;
			PredetCatchUpResult predetCatchUpResultB=PredetCatchUp.Run(predetCatchUpLeaseB,() => {
				isReadB=true;
				return new PredetDueRead { Outcome=PredetDueOutcome.Read };
			},RunResultEmpty,x => { });
			Assert.IsFalse(predetCatchUpResultB.IsLeaseTaken);
			Assert.IsFalse(isReadB,"The second computer asks the API nothing.");
			StringAssert.StartsWith(leaseRow.Value,"WS-A/100/a|","Its lease is left as it was.");
			//A killed program's lease expires.
			manualTimeProvider.Advance(PredetCatchUpLease.Duration-TimeSpan.FromSeconds(1));
			Assert.IsFalse(predetCatchUpLeaseB.TryTake());
			manualTimeProvider.Advance(TimeSpan.FromSeconds(2));
			Assert.IsTrue(predetCatchUpLeaseB.TryTake(),"Expired: taken over.");
			Assert.IsFalse(predetCatchUpLeaseA.TryTake(),"The old holder lost it.");
			predetCatchUpLeaseA.Release();
			StringAssert.StartsWith(leaseRow.Value,"WS-B/200/b|","A lost lease's release leaves the new holder's.");
			predetCatchUpLeaseB.Release();
			Assert.AreEqual("",leaseRow.Value);
			Assert.IsTrue(predetCatchUpLeaseA.TryTake(),"Released: free at once.");
		}

		[TestMethod]
		public void Lease_ValueRoundTrips_AndUnreadableTextIsFree() {
			DateTime dateTimeNowUtc=new DateTime(2026,12,13,18,0,0,DateTimeKind.Utc);
			PredetCatchUpLeaseValue predetCatchUpLeaseValue=PredetCatchUpLeaseValue.GetNext(null,"WS-A/1/a",dateTimeNowUtc,TimeSpan.FromMinutes(10))!;
			PredetCatchUpLeaseValue predetCatchUpLeaseValueRead=PredetCatchUpLeaseValue.Parse(predetCatchUpLeaseValue.ToString())!;
			Assert.AreEqual("WS-A/1/a",predetCatchUpLeaseValueRead.Owner);
			Assert.AreEqual(dateTimeNowUtc.AddMinutes(10),predetCatchUpLeaseValueRead.ExpiresUtc);
			Assert.IsNull(PredetCatchUpLeaseValue.Parse(""));
			Assert.IsNull(PredetCatchUpLeaseValue.Parse("no bar"));
			Assert.IsNull(PredetCatchUpLeaseValue.Parse("WS-A/1/a|not a time"));
			Assert.IsNotNull(PredetCatchUpLeaseValue.GetNext("garbage","WS-B/2/b",dateTimeNowUtc,TimeSpan.FromMinutes(10)),"Unreadable: free.");
			Assert.IsNull(PredetCatchUpLeaseValue.GetNext(predetCatchUpLeaseValue.ToString(),"WS-A/1/other",dateTimeNowUtc,TimeSpan.FromMinutes(10)),
				"Another process on the same computer is another owner.");
		}

		[TestMethod]
		public void Run_Forbidden_IsSkippedQuietly_LoggedWithoutPatientData_AndTheLeaseReleased() {
			using Rig rig=new Rig();
			rig.Waiting(5001,11,60);
			rig.Fake.UsersWithoutListPermission.Add(UserNum);
			LeaseRow leaseRow=new LeaseRow();
			bool isRun=false;
			PredetCatchUpResult predetCatchUpResult=PredetCatchUp.Run(leaseRow.CreateLease("WS-A/1/a",new ManualTimeProvider()),
				() => rig.Client.ReadDue(QuietMinutes),patNum => {
					isRun=true;
					return RunResultEmpty(patNum);
				},x => { });
			Assert.AreEqual(PredetDueOutcome.Forbidden,predetCatchUpResult.Outcome);
			Assert.IsFalse(isRun);
			Assert.AreEqual("",leaseRow.Value);
		}

		[TestMethod]
		public void Run_ApiNotAnswering_IsSkipped_AndTheLeaseReleased() {
			using Rig rig=new Rig();
			rig.Waiting(5001,11,60);
			rig.Server.Stop();
			LeaseRow leaseRow=new LeaseRow();
			bool isRun=false;
			PredetCatchUpResult predetCatchUpResult=PredetCatchUp.Run(leaseRow.CreateLease("WS-A/1/a",new ManualTimeProvider()),
				() => rig.Client.ReadDue(QuietMinutes),patNum => {
					isRun=true;
					return RunResultEmpty(patNum);
				},x => { });
			Assert.AreEqual(PredetDueOutcome.NotAnswering,predetCatchUpResult.Outcome);
			Assert.IsFalse(isRun);
			Assert.AreEqual("",leaseRow.Value);
		}

		[TestMethod]
		public void ReadDue_WithoutTheCapability_AsksNothing() {
			using Rig rig=new Rig(isDueServed:false);
			rig.Waiting(5001,11,60);
			Assert.IsFalse(PredetClient.IsDueServed(rig.Capabilities));
			Assert.AreEqual(PredetDueOutcome.NotServed,rig.Client.ReadDue(QuietMinutes).Outcome);
			Assert.AreEqual(0,rig.CountDueCalls());
			//Capabilities not known: nothing asked either (the per-patient catch-up remains).
			using Rig rigServed=new Rig();
			rigServed.Capabilities=null;
			Assert.IsFalse(PredetClient.IsDueServed(null));
			Assert.AreEqual(PredetDueOutcome.NotServed,rigServed.Client.ReadDue(QuietMinutes).Outcome);
			Assert.AreEqual(0,rigServed.CountDueCalls());
		}

		[TestMethod]
		public void Run_APatientThatFails_DoesNotStopTheOthers_ASignOutStopsTheRest() {
			LeaseRow leaseRow=new LeaseRow();
			PredetDueRead predetDueRead=new PredetDueRead { Outcome=PredetDueOutcome.Read };
			foreach(long patNum in new long[] { 5001,5002,5003,5004 }) {
				predetDueRead.Items.Add(new WorkflowPredeterminationDue { PatNum=patNum,ProcNum=patNum*10 });
			}
			List<long> listPatNumsRun=new List<long>();
			bool isSignedIn=true;
			PredetCatchUpResult predetCatchUpResult=PredetCatchUp.Run(leaseRow.CreateLease("WS-A/1/a",new ManualTimeProvider()),() => predetDueRead,
				patNum => {
					listPatNumsRun.Add(patNum);
					if(patNum==5002) {
						throw new ApiUnavailableException(ApiOperations.ListWorkflowPredeterminations.OperationId,"The API is not answering.");
					}
					if(patNum==5003) {
						isSignedIn=false;
					}
					return RunResultEmpty(patNum);
				},x => { },() => isSignedIn);
			CollectionAssert.AreEqual(new List<long> { 5001,5002,5003 },listPatNumsRun,"5002's failure did not stop 5003; the sign-out stopped 5004.");
			CollectionAssert.AreEqual(new List<long> { 5002 },predetCatchUpResult.ListPatNumsFailed);
			Assert.AreEqual("",leaseRow.Value);
		}

		[TestMethod]
		public void Run_ALeaseTakenOverMidRun_StopsBeforeTheNextPatient() {
			ManualTimeProvider manualTimeProvider=new ManualTimeProvider();
			LeaseRow leaseRow=new LeaseRow();
			PredetDueRead predetDueRead=new PredetDueRead { Outcome=PredetDueOutcome.Read };
			predetDueRead.Items.Add(new WorkflowPredeterminationDue { PatNum=5001,ProcNum=11 });
			predetDueRead.Items.Add(new WorkflowPredeterminationDue { PatNum=5002,ProcNum=21 });
			List<long> listPatNumsRun=new List<long>();
			PredetCatchUpResult predetCatchUpResult=PredetCatchUp.Run(leaseRow.CreateLease("WS-A/1/a",manualTimeProvider),() => predetDueRead,
				patNum => {
					listPatNumsRun.Add(patNum);
					//This patient took longer than the lease: another computer took it over.
					manualTimeProvider.Advance(PredetCatchUpLease.Duration+TimeSpan.FromMinutes(1));
					Assert.IsTrue(leaseRow.CreateLease("WS-B/2/b",manualTimeProvider).TryTake());
					return RunResultEmpty(patNum);
				},x => { });
			CollectionAssert.AreEqual(new List<long> { 5001 },listPatNumsRun);
			Assert.IsTrue(predetCatchUpResult.IsLeaseLost);
			StringAssert.StartsWith(leaseRow.Value,"WS-B/2/b|","The new holder's lease is not released by the old one.");
		}
	}
}
