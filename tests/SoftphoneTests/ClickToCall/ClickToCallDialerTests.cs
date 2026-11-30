// Click to call (CRM-3c, docs/specs/click-to-call.md, sections 5, 6, 10 and 11.1): the dialer over CRM-3a's softphone on the fake library: its
// state from the service's (absent, not registered, ready), a dial with the API's dial prefix and the patient, a number dialled as stored when
// the API has no prefix or does not answer in time, a refused number places nothing, a call already up places no second one, the extension
// goes to the window, and no number reaches the log. Synthetic 555-01xx numbers only.
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api.Comm;

namespace OpenPmsDentalBusiness.Softphone.Tests {
	//OpenPmsDentalBusiness.Task is the task list's table: Task here is the .NET one.
	using Task=System.Threading.Tasks.Task;

	[TestClass]
	public class ClickToCallDialerTests {
		private static readonly TimeSpan _timeout=TimeSpan.FromSeconds(10);

		[TestMethod]
		public async Task Dialer_FollowsTheSoftphone_AndDialsWithThePrefix() {
			using Fixture fixture=new Fixture();
			Assert.AreEqual(ClickToCallState.Absent,fixture.Dialer.State,"no settings: off, absent");
			int countChanges=0;
			fixture.Dialer.StateChanged+=(sender,e) => countChanges++;
			fixture.TurnOn();
			Assert.AreEqual(ClickToCallState.NotRegistered,fixture.Dialer.State,"on, not started");
			await fixture.Service.StartAsync();
			await fixture.Service.Engine!.WaitForRegistrationAsync(_timeout);
			await WaitUntil(() => fixture.Dialer.State==ClickToCallState.Ready);
			Assert.IsTrue(countChanges>=2,"the state changes are raised");
			fixture.Store.Prefix=new SoftphoneDialPrefix(SoftphoneDialPrefixState.Read,"9","\"e1\"");
			Assert.IsTrue(await fixture.Dialer.DialAsync(new CallTarget(CallKind.Home,"(555)555-0123 x45",7),"FormTest"));
			await WaitUntil(() => fixture.Library.CallUris.Count>0);
			StringAssert.StartsWith(fixture.Library.CallUris[0],"sip:95555550123@pbx.example.com");
			await WaitUntil(() => fixture.Service.Engine!.Calls.Any(x => x.PatNum==7));
			CollectionAssert.AreEqual(new[] { "45" },fixture.Host.ListExtensions,"the extension goes to the window for Send extension");
			//A call is up: the next click places nothing and shows the number in the window.
			Assert.IsTrue(await fixture.Dialer.DialAsync(new CallTarget(CallKind.Work,"(555)555-0147"),"FormTest"));
			Assert.AreEqual(1,fixture.Library.CallUris.Count,"no second call");
			CollectionAssert.AreEqual(new[] { "(555)555-0147" },fixture.Host.ListBusyNumbers);
			await fixture.Service.StopAsync();
			await WaitUntil(() => fixture.Dialer.State==ClickToCallState.NotRegistered);
			fixture.TurnOff();
			await WaitUntil(() => fixture.Dialer.State==ClickToCallState.Absent);
			Assert.IsFalse(await fixture.Dialer.DialAsync(new CallTarget(CallKind.Home,"(555)555-0123"),"FormTest"),"absent: nothing");
		}

		[TestMethod]
		public async Task Dialer_DialsAsStored_WithoutThePrefixOfTheApi() {
			foreach(SoftphoneDialPrefix softphoneDialPrefix in new[] { new SoftphoneDialPrefix(SoftphoneDialPrefixState.NoApi),
				new SoftphoneDialPrefix(SoftphoneDialPrefixState.NoRecord),new SoftphoneDialPrefix(SoftphoneDialPrefixState.Unreachable),
				new SoftphoneDialPrefix(SoftphoneDialPrefixState.Read,"9a") })
			{
				using Fixture fixture=new Fixture();
				fixture.TurnOn();
				await fixture.Service.StartAsync();
				await fixture.Service.Engine!.WaitForRegistrationAsync(_timeout);
				await WaitUntil(() => fixture.Dialer.State==ClickToCallState.Ready);
				fixture.Store.Prefix=softphoneDialPrefix;
				Assert.IsTrue(await fixture.Dialer.DialAsync(new CallTarget(CallKind.Home,"(555)555-0123"),"FormTest"));
				await WaitUntil(() => fixture.Library.CallUris.Count>0);
				StringAssert.StartsWith(fixture.Library.CallUris[0],"sip:5555550123@",softphoneDialPrefix.State.ToString());
				await fixture.Service.StopAsync();
			}
		}

		[TestMethod]
		public async Task Dialer_ApiTooSlow_DialsAsStored() {
			using Fixture fixture=new Fixture();
			fixture.TurnOn();
			await fixture.Service.StartAsync();
			await fixture.Service.Engine!.WaitForRegistrationAsync(_timeout);
			await WaitUntil(() => fixture.Dialer.State==ClickToCallState.Ready);
			fixture.Store.Delay=TimeSpan.FromSeconds(30);
			fixture.Store.Prefix=new SoftphoneDialPrefix(SoftphoneDialPrefixState.Read,"9","\"e1\"");
			Assert.IsTrue(await fixture.Dialer.DialAsync(new CallTarget(CallKind.Home,"(555)555-0123"),"FormTest"));
			await WaitUntil(() => fixture.Library.CallUris.Count>0);
			StringAssert.StartsWith(fixture.Library.CallUris[0],"sip:5555550123@");
			Assert.IsTrue(fixture.Log.Any(x => x.Contains("did not give the dial prefix in time")));
			await fixture.Service.StopAsync();
		}

		[TestMethod]
		public async Task Dialer_RefusedNumber_PlacesNothing_AndNoNumberInTheLog() {
			using Fixture fixture=new Fixture();
			fixture.TurnOn();
			await fixture.Service.StartAsync();
			await fixture.Service.Engine!.WaitForRegistrationAsync(_timeout);
			await WaitUntil(() => fixture.Dialer.State==ClickToCallState.Ready);
			Assert.IsFalse(await fixture.Dialer.DialAsync(new CallTarget(CallKind.Work,"555-0123 555-0199"),"FormTest"));
			Assert.AreEqual(0,fixture.Library.CallUris.Count);
			Assert.IsTrue(fixture.Log.Any(x => x.Contains("Click to call: the number of FormTest Work could not be dialled")));
			Assert.IsTrue(await fixture.Dialer.DialAsync(new CallTarget(CallKind.Home,"(555)555-0123"),"FormTest"));
			await WaitUntil(() => fixture.Library.CallUris.Count>0);
			await fixture.Service.StopAsync();
			foreach(string line in fixture.Log) {
				Assert.IsFalse(line.Contains("0123") || line.Contains("0199"),"a number in the log: "+line);
			}
		}

		[TestMethod]
		public async Task ApiStore_WithoutTheApi_NoPrefix_AndNoSave() {
			ApiSoftphoneDialPrefixStore store=new ApiSoftphoneDialPrefixStore(() => false,() => throw new InvalidOperationException("no session"),() => 3);
			SoftphoneDialPrefix softphoneDialPrefix=await store.ReadAsync(CancellationToken.None);
			Assert.AreEqual(SoftphoneDialPrefixState.NoApi,softphoneDialPrefix.State);
			Assert.AreEqual("",softphoneDialPrefix.PrefixToDial);
			ApiSoftphoneDialPrefixStore storeNoComputer=new ApiSoftphoneDialPrefixStore(() => true,() => throw new InvalidOperationException("no session"),() => 0);
			Assert.AreEqual(SoftphoneDialPrefixState.NoRecord,(await storeNoComputer.ReadAsync(CancellationToken.None)).State);
			Assert.ThrowsExactly<ArgumentException>(() => { store.SaveAsync("9a","\"e1\"",CancellationToken.None); },"a prefix that is not digits, * and #");
			Assert.ThrowsExactly<OpenPmsDentalBusiness.Api.ApiPreconditionFailedException>(() => { store.SaveAsync("9","",CancellationToken.None); },
				"nothing is sent without the ETag read");
		}

		#region Helpers
		private static async Task WaitUntil(Func<bool> condition) {
			DateTime deadline=DateTime.UtcNow+_timeout;
			while(!condition()) {
				if(DateTime.UtcNow>deadline) {
					Assert.Fail("The condition did not come true in time.");
				}
				await Task.Delay(10);
			}
		}

		///<summary>A softphone on the fake library with its own settings folder, a window host that records, a prefix store and the dialer.</summary>
		private sealed class Fixture:IDisposable {
			public readonly string Folder=Path.Combine(Path.GetTempPath(),"ClickToCallDialerTests_"+Guid.NewGuid().ToString("N"));
			public readonly FakeSipLibrary Library=new FakeSipLibrary();
			public readonly RecordingWindowHost Host=new RecordingWindowHost();
			public readonly FakePrefixStore Store=new FakePrefixStore();
			public readonly List<string> Log=new List<string>();
			public readonly SoftphoneService Service;
			public readonly SoftphoneClickToCallDialer Dialer;

			public Fixture() {
				Directory.CreateDirectory(Folder);
				string pathLibrary=Path.Combine(Folder,"opms_sip.dll");
				File.WriteAllBytes(pathLibrary,new byte[] { 0 });//only its existence is looked at: the fake is the library
				Service=new SoftphoneService(SoftphoneSettingsFile.GetPath(Folder),Path.Combine(Folder,SoftphoneAudioSettings.FileName),() => pathLibrary,
					x => Library,null,x => { lock(Log) { Log.Add(x); } }) { WindowHost=Host,DialPrefixStore=Store };
				Service.LoadSettings();
				Dialer=new SoftphoneClickToCallDialer(Service,x => { lock(Log) { Log.Add(x); } });
			}

			public void TurnOn() {
				SoftphoneSettings settings=new SoftphoneSettings { IsEnabled=true,Server="pbx.example.com",UserName="frontdesk01" };
				settings.SetPassword("Example-Sip-Secret-0123");
				SoftphoneSettingsFile.Write(Service.SettingsPath,settings);
				Service.LoadSettings();
			}

			public void TurnOff() {
				File.Delete(Service.SettingsPath);
				Service.LoadSettings();
			}

			public void Dispose() {
				Dialer.Dispose();
				Service.StopAsync().Wait(_timeout);
				Service.Dispose();
				try {
					Directory.Delete(Folder,true);
				}
				catch(IOException) {
					//a temp folder only
				}
			}
		}

		internal sealed class RecordingWindowHost:ISoftphoneWindowHost {
			public readonly List<string> ListBusyNumbers=new List<string>();
			public readonly List<string> ListExtensions=new List<string>();
			public void ShowSoftphone() { }
			public void ShowIncomingCall(SoftphoneCall call) { }
			public void ShowCallerMatch(int callId,SoftphoneCallerMatch callerMatch) { }
			public void ShowMessage(string text) { }
			public void ShowNumberWhileBusy(string number) { ListBusyNumbers.Add(number); }
			public void ShowExtension(string extension) { ListExtensions.Add(extension); }
		}

		internal sealed class FakePrefixStore:ISoftphoneDialPrefixStore {
			public SoftphoneDialPrefix Prefix=new SoftphoneDialPrefix(SoftphoneDialPrefixState.NoApi);
			public TimeSpan Delay=TimeSpan.Zero;

			public async Task<SoftphoneDialPrefix> ReadAsync(CancellationToken cancellationToken) {
				if(Delay>TimeSpan.Zero) {
					try {
						await Task.Delay(Delay,cancellationToken);
					}
					catch(TaskCanceledException) {
						return new SoftphoneDialPrefix(SoftphoneDialPrefixState.Unreachable);
					}
				}
				return Prefix;
			}

			public Task<SoftphoneDialPrefix> SaveAsync(string prefix,string eTag,CancellationToken cancellationToken) {
				Prefix=new SoftphoneDialPrefix(SoftphoneDialPrefixState.Read,prefix,"\"e2\"");
				return Task.FromResult(Prefix);
			}
		}
		#endregion Helpers
	}
}
