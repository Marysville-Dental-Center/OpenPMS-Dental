// CLICKS (docs/port-notes/CLICKS.md): one click asks for the same plain row once (ApiClickMemory), and the next click asks again.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ApiClickMemoryTests {
		private static readonly ApiRowTable _tableZip=ApiRowTables.Get(typeof(B.ZipCode));
		private FakeApiServer _server=null!;
		private PrefsFilled _prefsFilled=null!;
		private ApiTransport _transport=null!;
		private ApiSession _apiSession=null!;

		[TestInitialize]
		public void TestInitialize() {
			_prefsFilled=new PrefsFilled();
			_server=ApiTestKit.StartServer();
			_server.Rows=new FakeRowsApi(ApiRowTables.All.ToArray());
			_transport=ApiTestKit.CreateTransport(_server.Address,new List<string>());
			_apiSession=ApiSession.Open(_transport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1",null);
			ApiRows.FuncGetSessionOverride=() => _apiSession;
			_server.ClearRequests();
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRows.FuncGetSessionOverride=null;
			_transport.Dispose();
			_server.Dispose();
			_prefsFilled.Dispose();
		}

		private long AddZip() {
			return _server.Rows!.Add(_tableZip,new JsonObject { ["ZipCodeDigits"]="97301",["City"]="Exampleville" });
		}

		private int CountRequests() {
			return _server.GetRequests().Count;
		}

		///<summary>On a thread as a window's.</summary>
		private static void OnWindowsThread(Action action) {
			Exception? exception=null;
			Thread thread=new Thread(() => {
				try {
					using WindowsFormsSynchronizationContext windowsFormsSynchronizationContext=new WindowsFormsSynchronizationContext();
					SynchronizationContext.SetSynchronizationContext(windowsFormsSynchronizationContext);
					action();
				}
				catch(Exception ex) {
					exception=ex;
				}
			});
			thread.SetApartmentState(ApartmentState.STA);
			thread.Start();
			thread.Join();
			if(exception!=null) {
				throw new AssertFailedException(exception.Message,exception);
			}
		}

		[TestMethod]
		public void OneClick_AsksOnce_AndTheNextOneAgain() {
			long zipCodeNum=AddZip();
			OnWindowsThread(() => {
				B.ZipCode zipCode=ApiRows.Get<B.ZipCode>(zipCodeNum)!;
				zipCode.City="Typed";//what one method does to its row, the next one does not get
				Assert.AreEqual("Exampleville",ApiRows.Get<B.ZipCode>(zipCodeNum)!.City);
				Assert.AreEqual(1,CountRequests());
				Assert.AreEqual(1,ApiRows.List<B.ZipCode>().Count);
				Assert.AreEqual(1,ApiRows.List<B.ZipCode>().Count);
				Assert.AreEqual(2,CountRequests(),"a list is another question, asked once too");
				Application.DoEvents();//the thread takes its next message
				ApiRows.Get<B.ZipCode>(zipCodeNum);
				Assert.AreEqual(3,CountRequests());
			});
		}

		[TestMethod]
		public void AfterAChange_ItIsAskedAgain_WhoeverMadeIt() {
			long zipCodeNum=AddZip();
			OnWindowsThread(() => {
				B.ZipCode zipCode=ApiRows.Get<B.ZipCode>(zipCodeNum)!;
				zipCode.City="Newville";
				ApiRows.Update(zipCode);
				Assert.AreEqual("Newville",ApiRows.Get<B.ZipCode>(zipCodeNum)!.City);
				Task.Run(() => {
					B.ZipCode zipCodeOther=ApiRows.Get<B.ZipCode>(zipCodeNum)!;
					zipCodeOther.City="Otherville";
					ApiRows.Update(zipCodeOther);
				}).GetAwaiter().GetResult();
				Assert.AreEqual("Otherville",ApiRows.Get<B.ZipCode>(zipCodeNum)!.City);
				int count=CountRequests();
				DataConnectionBase.ProgramWrites.Note();//as a write to the database does
				ApiRows.Get<B.ZipCode>(zipCodeNum);
				Assert.AreEqual(count+1,CountRequests());
			});
		}

		[TestMethod]
		public void AWait_IsNoClick() {
			long zipCodeNum=AddZip();
			OnWindowsThread(() => {
				ApiRows.Get<B.ZipCode>(zipCodeNum);
				Thread.Sleep(ApiClickMemory.MS_MAX+100);
				ApiRows.Get<B.ZipCode>(zipCodeNum);
				Assert.AreEqual(2,CountRequests());
			});
		}

		///<summary>Email TP asked its 24 questions 175 times when each answer took a tenth of a second: together they took longer than MS_MAX, and everything was asked again, and again.</summary>
		[TestMethod]
		public void AClickWithSlowAnswers_AsksOnceToo_HoweverLongTheyTake() {
			List<long> listZipCodeNums=Enumerable.Range(0,4).Select(x => AddZip()).ToList();
			_server.AnswerDelayMs=ApiClickMemory.MS_MAX/3;
			OnWindowsThread(() => {
				for(int i=0;i<3;i++) {//as the pages of a paper
					foreach(long zipCodeNum in listZipCodeNums) {
						Assert.AreEqual("Exampleville",ApiRows.Get<B.ZipCode>(zipCodeNum)!.City);
					}
				}
				Assert.AreEqual(listZipCodeNums.Count,CountRequests());
				Thread.Sleep(ApiClickMemory.MS_MAX+100);//something else than an answer: that counts, as before
				ApiRows.Get<B.ZipCode>(listZipCodeNums[0]);
				Assert.AreEqual(listZipCodeNums.Count+1,CountRequests());
			});
		}

		[TestMethod]
		public void AfterAnEventOfTheApi_ItIsAskedAgain_InTheSameClick() {
			long zipCodeNum=AddZip();
			FakeEventsApi fakeEventsApi=new FakeEventsApi();
			_server.Events=fakeEventsApi;
			using ApiEventStream apiEventStream=new ApiEventStream(_apiSession.OpenEventStreamAsync,TimeProvider.System,x => { },new ApiEventStreamOptions());
			using ManualResetEventSlim manualResetEventSlim=new ManualResetEventSlim();
			using ApiEventSubscription apiEventSubscription=apiEventStream.Subscribe("patient.*",x => manualResetEventSlim.Set());
			apiEventStream.Start(() => true);
			Assert.IsTrue(fakeEventsApi.WaitForConnection(1,TimeSpan.FromSeconds(10)));
			int CountZips() => _server.GetRequests().Count(x => x.PathAndQuery.Contains("zipcodes",StringComparison.OrdinalIgnoreCase));
			OnWindowsThread(() => {
				ApiRows.Get<B.ZipCode>(zipCodeNum);
				ApiRows.Get<B.ZipCode>(zipCodeNum);
				Assert.AreEqual(1,CountZips());
				fakeEventsApi.Send(41,"patient.updated","/patients/9",9);//another computer
				Assert.IsTrue(manualResetEventSlim.Wait(TimeSpan.FromSeconds(10)));
				ApiRows.Get<B.ZipCode>(zipCodeNum);
				Assert.AreEqual(2,CountZips());
			});
		}

		[TestMethod]
		public void AFailure_IsNotRemembered_AndAThreadWithoutAWindowAsksEachTime() {
			long zipCodeNum=AddZip();
			OnWindowsThread(() => {
				Assert.IsNull(ApiRows.Get<B.ZipCode>(zipCodeNum+1));
				Assert.IsNull(ApiRows.Get<B.ZipCode>(zipCodeNum+1));
				Assert.AreEqual(2,CountRequests());
			});
			ApiRows.Get<B.ZipCode>(zipCodeNum);
			ApiRows.Get<B.ZipCode>(zipCodeNum);
			Assert.AreEqual(4,CountRequests());
		}
	}
}
