// PRINT-LOG (docs/port-notes/PRINT-LOG.md): the lines of what was printed on their way to the OpenPMS API: in order, again with the same key while the API cannot store them, and the
// end of the sign-in. No API: the sender is the test's own, and time passes at once. Synthetic numbers.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.SecurityArea;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class PrintLogQueueTests {
		///<summary>Each wait is over at once, and so much later it is then.</summary>
		private sealed class TimeProviderAtOnce:TimeProvider {
			private long _ticks;
			public override long TimestampFrequency => TimeSpan.TicksPerSecond;
			public override long GetTimestamp() => Interlocked.Read(ref _ticks);

			public override ITimer CreateTimer(TimerCallback callback,object? state,TimeSpan dueTime,TimeSpan period) {
				Interlocked.Add(ref _ticks,dueTime.Ticks);
				return TimeProvider.System.CreateTimer(callback,state,TimeSpan.Zero,Timeout.InfiniteTimeSpan);
			}
		}

		private readonly List<(long num,string key,long generation)> _listSent=new List<(long,string,long)>();
		private readonly List<string> _listLog=new List<string>();
		private long _generation=1;
		private long _userNum=7;

		private PrintLogQueue Make(Func<int,ApiException?> funcRefusal) {
			return new PrintLogQueue((body,key,generation) => {
				int countSent;
				lock(_listSent) {
					_listSent.Add(((long)body["StatementNum"]!,key,generation));
					countSent=_listSent.Count;
				}
				ApiException? apiException=funcRefusal(countSent);
				if(apiException!=null) {
					throw apiException;
				}
			},() => _generation,new TimeProviderAtOnce(),x => {
				lock(_listLog) {
					_listLog.Add(x);
				}
			},funcGetUserNum:() => _userNum);
		}

		private static JsonObject MakeBody(long statementNum) {
			return PrintedItem.OfRecord(PrintedKind.Statement,statementNum,34).ToBody()!;
		}

		private static void WaitUntilEmpty(PrintLogQueue printLogQueue) {
			Assert.IsTrue(SpinWait.SpinUntil(() => printLogQueue.CountQueued()==0,TimeSpan.FromSeconds(30)),"The queue empties.");
		}

		[TestMethod]
		public void ALineThatCannotBeStored_IsSentAgainWithTheSameKey_AndTheNextWaits() {
			PrintLogQueue printLogQueue=Make(x => x<=2 ? MakeRefusal(503,"audit_unavailable") : null);
			printLogQueue.Enqueue(MakeBody(1));
			printLogQueue.Enqueue(MakeBody(2));
			WaitUntilEmpty(printLogQueue);
			CollectionAssert.AreEqual(new[] { 1L,1L,1L,2L },_listSent.Select(x => x.num).ToList());
			Assert.AreEqual(1,_listSent.Take(3).Select(x => x.key).Distinct().Count(),"One key for one print.");
			Assert.AreNotEqual(_listSent[2].key,_listSent[3].key);
			Assert.AreEqual(0,_listLog.Count);
		}

		[TestMethod]
		public void ARefusedLine_IsLoggedWithoutItsName_AndNotSentAgain() {
			PrintLogQueue printLogQueue=Make(x => MakeRefusal(400,"validation_failed"));
			JsonObject body=MakeBody(1);
			body["Name"]="Example";
			printLogQueue.Enqueue(body);
			WaitUntilEmpty(printLogQueue);
			Assert.AreEqual(1,_listSent.Count);
			StringAssert.Contains(_listLog.Single(),"Kind=Statement Action=Printed StatementNum=1 is not in the audit trail");
			Assert.IsFalse(_listLog.Single().Contains("Example"));
		}

		[TestMethod]
		public void AnApiThatIsDown_IsAskedForHours_NotForEver() {
			PrintLogQueue printLogQueue=Make(x => MakeRefusal(503,"audit_unavailable"));
			printLogQueue.Enqueue(MakeBody(1));
			WaitUntilEmpty(printLogQueue);
			Assert.IsTrue(_listSent.Count>1200,"Once a minute for 23 hours, so that a line of the evening is still there in the morning: "+_listSent.Count);
			Assert.AreEqual(1,_listLog.Count);
		}

		[TestMethod]
		public void TheEndOfTheSignIn_TriesOnceMore_AndNeverSendsInTheNextOne() {
			using ManualResetEventSlim manualResetEventSlim=new ManualResetEventSlim();
			PrintLogQueue printLogQueue=Make(x => {
				if(x==1) {
					manualResetEventSlim.Wait(TimeSpan.FromSeconds(30));
				}
				return MakeRefusal(503,"audit_unavailable");
			});
			printLogQueue.Enqueue(MakeBody(1));
			printLogQueue.Enqueue(MakeBody(2));
			Assert.IsTrue(SpinWait.SpinUntil(() => _listSent.Count==1,TimeSpan.FromSeconds(30)));
			System.Threading.Tasks.Task task=System.Threading.Tasks.Task.Run(() => printLogQueue.EndSignIn(TimeSpan.FromSeconds(30)));
			Thread.Sleep(200);//until the end is asked for
			manualResetEventSlim.Set();
			Assert.IsTrue(task.Wait(TimeSpan.FromSeconds(30)));
			CollectionAssert.AreEqual(new[] { 1L,2L },_listSent.Select(x => x.num).ToList());
			Assert.AreEqual(2,_listLog.Count,"Both are told.");
			_generation=2;
			Assert.AreEqual(0,printLogQueue.CountQueued());
		}

		///<summary>Printed as a user logged off, after their session had ended: the number of the sign-in is already the next one's. The API would enter it as whoever signs in next.</summary>
		[TestMethod]
		public void ALineOfSomebodyWhoLeft_IsNeverSentAsTheNextUsers() {
			using ManualResetEventSlim manualResetEventSlim=new ManualResetEventSlim();
			PrintLogQueue printLogQueue=Make(x => {
				_userNum=8;//while the first try is under way
				manualResetEventSlim.Set();
				return x==1 ? MakeRefusal(503,"audit_unavailable") : null;
			});
			printLogQueue.Enqueue(MakeBody(1));
			Assert.IsTrue(manualResetEventSlim.Wait(TimeSpan.FromSeconds(30)));
			WaitUntilEmpty(printLogQueue);
			Assert.AreEqual(1,_listSent.Count);
			StringAssert.Contains(_listLog.Single(),"the sign-in ended");
			printLogQueue.Enqueue(MakeBody(2));
			WaitUntilEmpty(printLogQueue);
			Assert.AreEqual(2,_listSent.Count,"The next user's own goes out.");
		}

		private static ApiException MakeRefusal(int status,string code) {
			return new ApiException("logPrinting",status,code,"","Refused for the test.");
		}
	}
}
