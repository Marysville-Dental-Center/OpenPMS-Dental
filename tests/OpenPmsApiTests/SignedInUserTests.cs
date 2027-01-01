// Who is signed in, for a thread in the background (Security.SyncCurUser): threads of the pool are used again after somebody else has logged on. No database exists in this suite. Fictional users only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using Crud=OpenPmsDentalBusiness.Crud;
using Task=System.Threading.Tasks.Task;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class SignedInUserTests {
		private readonly Userod? _userodWas=Security.CurUser;

		[TestInitialize]
		public void TestInitialize() {
			Userods.FillCacheFromTable(Crud.UserodCrud.ListToTable(new List<Userod> { new Userod { UserNum=7,UserName="Seven" },new Userod { UserNum=8,UserName="Eight" } },"Userod"));
			Security.CurUser=new Userod { UserNum=7,UserName="Only a name" };
		}

		[TestCleanup]
		public void TestCleanup() {
			Security.CurUser=_userodWas;
			Userods.ClearCache();
		}

		///<summary>The first one who needs the list of users fills it, and takes the signed-in user's row from it. When that is a thread in the background, it has whoever logs on next as its user, too.</summary>
		[TestMethod]
		public void AThreadThatFilledTheListOfUsers_DoesNotKeepTheUserBefore() {
			using ManualResetEventSlim manualResetEventSlimSynced=new ManualResetEventSlim();
			using ManualResetEventSlim manualResetEventSlimSwitched=new ManualResetEventSlim();
			List<string> listNames=new List<string>();
			Task task=Task.Factory.StartNew(() => {
				Security.SyncCurUser();
				listNames.Add(Security.CurUser.UserName);
				manualResetEventSlimSynced.Set();
				Assert.IsTrue(manualResetEventSlimSwitched.Wait(TimeSpan.FromSeconds(30)));
				listNames.Add(Security.CurUser.UserName);
			},CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default);//a thread of its own
			Assert.IsTrue(manualResetEventSlimSynced.Wait(TimeSpan.FromSeconds(30)));
			Security.CurUser=new Userod { UserNum=8,UserName="Eight" };
			manualResetEventSlimSwitched.Set();
			Assert.IsTrue(task.Wait(TimeSpan.FromSeconds(30)));
			CollectionAssert.AreEqual(new[] { "Seven","Eight" },listNames);
		}

		///<summary>A line of the audit trail is sent on whatever thread is free, also on one that has a user of its own: it is still whoever is signed in.</summary>
		[TestMethod]
		public void OnAThreadWithAUserOfItsOwn_TheProgramsUserIsStillKnown() {
			(long ofThread,long ofProgram) found=(0,0);
			Task task=Task.Factory.StartNew(() => {
				Security.SetUserCurT(new Userod { UserNum=9,UserName="Nine" });
				found=(Security.CurUser.UserNum,Security.CurUserOfProgram.UserNum);
			},CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default);//a thread of its own
			Assert.IsTrue(task.Wait(TimeSpan.FromSeconds(30)));
			Assert.AreEqual((9L,7L),found);
		}

		///<summary>Whatever user such a thread has: its questions end no session and open none for that user.</summary>
		[TestMethod]
		public void OnAThreadWithAUserOfItsOwn_TheSessionStaysTheSignedInUsers() {
			using FakeApiServer fakeApiServer=ApiTestKit.StartServer();
			using ApiTransport apiTransport=ApiTestKit.CreateTransport(fakeApiServer.Address,new List<string>());
			void OnSuchAThread(Action action) {
				Task task=Task.Factory.StartNew(() => {
					Security.SetUserCurT(new Userod { UserNum=9,UserName="Nine" });
					action();
				},CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default);
				Assert.IsTrue(task.Wait(TimeSpan.FromSeconds(30)));
			}
			ApiConnection.EndSession();//of a class before
			ApiConnection.TransportOverride=apiTransport;
			try {
				ApiConnection.NoteSignIn(Security.CurUser,ApiAuthMethod.Password);
				ApiSession? apiSession=null;
				OnSuchAThread(() => apiSession=ApiConnection.GetSession());//the first one who needs it
				Assert.AreEqual(7L,apiSession!.UserNum,"Opened for whoever is signed in.");
				long generationSignIn=ApiConnection.GetGenerationSignIn();
				long generationOnThread=0;
				OnSuchAThread(() => generationOnThread=ApiConnection.GetGenerationSignIn());
				Assert.AreEqual(generationSignIn,generationOnThread);
				Assert.AreEqual(generationSignIn,ApiConnection.GetGenerationSignIn());
				Assert.IsTrue(apiSession!.IsOpen);
				Assert.AreSame(apiSession,ApiConnection.GetSession());
			}
			finally {
				ApiConnection.EndSession();
				ApiConnection.TransportOverride=null;
			}
		}
	}
}
