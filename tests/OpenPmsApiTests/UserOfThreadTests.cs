// Who is signed in, at the beginning of each test. Security.CurUser is the thread's own where one was set there, and a test with a timeout runs on a thread of the pool: a user that a test left on such a thread was
// still signed in for a later one that got the same thread, though the test before had signed them out on its own ("The current user has been removed from the cache", now and then). Fictional users.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class UserOfThreadTests {
		[ThreadStatic]
		private static bool _isUserTaken;

		///<summary>Before each test of the suite, on its thread: it has the program's user, which may be one that its class signed in, or nobody.</summary>
		[GlobalTestInitialize]
		public static void TakeUserOfProgram(TestContext testContext) {
			_isUserTaken=true;
			FakeApiServer.ForgetUserOfThread();
		}

		///<summary>A test with a timeout has a thread of its own: the set-up has to be on that one.</summary>
		[TestMethod]
		[Timeout(60000)]
		public void TheSetUp_IsOnTheThreadOfTheTest() {
			Assert.IsTrue(_isUserTaken);
		}

		///<summary>One thread for three tests, as the pool gives it, and what is done between them on another.</summary>
		[TestMethod]
		public void AUserLeftOnAThread_IsNotSignedInForTheNextTest() {
			Userod? userodWas=Security.CurUserOfProgram;
			Userod userodOfClass=new Userod { UserNum=8,UserName="Of the class" };
			long[] arrayUserNums=new long[2];
			Exception? exception=null;
			using SemaphoreSlim semaphoreSlimThread=new SemaphoreSlim(0);
			using SemaphoreSlim semaphoreSlimHere=new SemaphoreSlim(0);
			Thread thread=new Thread(() => {
				try {
					Security.CurUser=new Userod { UserNum=7,UserName="Left behind" };
					for(int i=0;i<arrayUserNums.Length;i++) {
						semaphoreSlimHere.Release();
						semaphoreSlimThread.Wait();
						TakeUserOfProgram(null!);
						arrayUserNums[i]=Security.CurUser?.UserNum??0;
					}
				}
				catch(Exception ex) {
					exception=ex;
				}
				finally {
					semaphoreSlimHere.Release();
				}
			}) { IsBackground=true };
			try {
				thread.Start();
				semaphoreSlimHere.Wait();
				Security.CurUser=null;
				semaphoreSlimThread.Release();
				semaphoreSlimHere.Wait();
				Security.CurUser=userodOfClass;
				semaphoreSlimThread.Release();
				thread.Join();
			}
			finally {
				Security.CurUser=userodWas;
			}
			Assert.IsNull(exception,exception?.ToString());
			CollectionAssert.AreEqual(new long[] { 0,8 },arrayUserNums);
		}
	}
}
