// The real softphone (opms_sip.dll, PJSIP) without a phone system (docs/specs/crm.md, section 4.1.7): softphones on 127.0.0.1 calling
// each other, each a copy of the DLL under its own name (an independent PJSIP), and a minimal registrar in the test. No sound device (the
// null one). Inconclusive when tools\Build-Softphone.ps1 has not built the DLL. Synthetic names and 555-01xx numbers only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenPmsDentalBusiness.Softphone.Tests {
	using Task=System.Threading.Tasks.Task;

	[TestClass]
	public class LiveSoftphoneTests {
		private const string User="frontdesk01";
		private const string Password="Example-Sip-Secret-0123";
		private static readonly TimeSpan Timeout=TimeSpan.FromSeconds(15);

		[TestMethod]
		public async Task Register_RightPassword_IsRegistered_UnregisteredOnStop_PasswordNeverSent() {
			using TestRegistrar registrar=new TestRegistrar(User,Password);
			using LiveSoftphone a=LiveSoftphone.Create("a");
			await a.StartAsync(RegisterOptions(registrar.Port,Password));
			SoftphoneRegistration registration=await a.Engine.WaitForRegistrationAsync(Timeout);
			Assert.AreEqual(SoftphoneRegistrationState.Registered,registration.State,registration.GetText());
			Assert.AreEqual(1,registrar.GetBindings().Count);
			await a.Engine.StopAsync();
			Assert.AreEqual(0,registrar.GetBindings().Count,"the stop did not unregister");
			Assert.IsTrue(registrar.GetRequests().Count>=3);
			Assert.IsFalse(registrar.GetRequests().Any(x => x.Contains(Password)),"the password went over the network in clear");
			Assert.IsFalse(a.LogLines.Any(x => x.Contains(Password)),"the password reached the log");
		}

		[TestMethod]
		public async Task Register_WrongPassword_Fails() {
			using TestRegistrar registrar=new TestRegistrar(User,Password);
			using LiveSoftphone a=LiveSoftphone.Create("a");
			await a.StartAsync(RegisterOptions(registrar.Port,"not-the-password"));
			SoftphoneRegistration registration=await a.Engine.WaitForRegistrationAsync(Timeout);
			Assert.AreEqual(SoftphoneRegistrationState.Failed,registration.State);
			Assert.IsTrue(registration.Code==401 || registration.Code==403,"code "+registration.Code);
			StringAssert.StartsWith(registration.GetText(),"Wrong user name or password");
			Assert.AreEqual(0,registrar.GetBindings().Count);
		}

		[TestMethod]
		public async Task Register_PhoneSystemDoesNotAnswer_Fails() {
			using TestRegistrar registrar=new TestRegistrar(User,Password) { IsAnswering=false };
			using LiveSoftphone a=LiveSoftphone.Create("a");
			await a.StartAsync(RegisterOptions(registrar.Port,Password));
			//SIP's transaction timeout over UDP is 32 seconds.
			SoftphoneRegistration registration=await a.Engine.WaitForRegistrationAsync(TimeSpan.FromSeconds(45));
			Assert.AreEqual(SoftphoneRegistrationState.Failed,registration.State);
			Assert.AreEqual(408,registration.Code);
			Assert.AreEqual("The phone system does not answer (408)",registration.GetText());
		}

		///<summary>The owner's choice (2026-11-29): one SIP device per workstation, each with its own credentials; the phone system's ring group rings
		///them together.</summary>
		[TestMethod]
		public async Task TwoWorkstations_EachItsOwnDevice_BothRegistered_EachWithItsOwnPassword() {
			using TestRegistrar registrar=new TestRegistrar(new[] { ("frontdesk01","Example-Sip-Secret-0101"),("frontdesk02","Example-Sip-Secret-0102") });
			using LiveSoftphone a=LiveSoftphone.Create("a");
			using LiveSoftphone b=LiveSoftphone.Create("b");
			SoftphoneEngineOptions optionsA=RegisterOptions(registrar.Port,"Example-Sip-Secret-0101");
			optionsA.UserName="frontdesk01";
			SoftphoneEngineOptions optionsB=RegisterOptions(registrar.Port,"Example-Sip-Secret-0102");
			optionsB.UserName="frontdesk02";
			await a.StartAsync(optionsA);
			await b.StartAsync(optionsB);
			Assert.AreEqual(SoftphoneRegistrationState.Registered,(await a.Engine.WaitForRegistrationAsync(Timeout)).State);
			Assert.AreEqual(SoftphoneRegistrationState.Registered,(await b.Engine.WaitForRegistrationAsync(Timeout)).State);
			Assert.AreEqual(1,registrar.GetBindings("frontdesk01").Count);
			Assert.AreEqual(1,registrar.GetBindings("frontdesk02").Count);
			await a.Engine.StopAsync();
			Assert.AreEqual(0,registrar.GetBindings("frontdesk01").Count);
			Assert.AreEqual(1,registrar.GetBindings("frontdesk02").Count,"one workstation's stop removed the other's registration");
			//One workstation's password does not register the other's device.
			SoftphoneEngineOptions optionsWrong=RegisterOptions(registrar.Port,"Example-Sip-Secret-0102");
			optionsWrong.UserName="frontdesk01";
			await a.StartAsync(optionsWrong);
			Assert.AreEqual(SoftphoneRegistrationState.Failed,(await a.Engine.WaitForRegistrationAsync(Timeout)).State);
		}

		///<summary>The other way (the owner's first choice, superseded 2026-11-29): one account registered from several computers keeps a binding
		///each.</summary>
		[TestMethod]
		public async Task TwoWorkstations_OneAccount_BothRegistered() {
			using TestRegistrar registrar=new TestRegistrar(User,Password);
			using LiveSoftphone a=LiveSoftphone.Create("a");
			using LiveSoftphone b=LiveSoftphone.Create("b");
			await a.StartAsync(RegisterOptions(registrar.Port,Password));
			await b.StartAsync(RegisterOptions(registrar.Port,Password));
			Assert.AreEqual(SoftphoneRegistrationState.Registered,(await a.Engine.WaitForRegistrationAsync(Timeout)).State);
			Assert.AreEqual(SoftphoneRegistrationState.Registered,(await b.Engine.WaitForRegistrationAsync(Timeout)).State);
			List<string> listBindings=registrar.GetBindings();
			Assert.AreEqual(2,listBindings.Count,"one binding replaced the other: "+string.Join(" | ",listBindings));
			Assert.IsFalse(registrar.GetRequests().Any(x => x.Contains("+sip.instance")),"SIP outbound (RFC 5626) is on");
			await a.Engine.StopAsync();
			Assert.AreEqual(1,registrar.GetBindings().Count,"one workstation's stop removed the other's registration");
		}

		[TestMethod]
		public async Task Call_AnswerHoldResumeDtmfHangup() {
			using LiveSoftphone a=LiveSoftphone.Create("a");
			using LiveSoftphone b=LiveSoftphone.Create("b");
			await a.StartAsync(DirectOptions("alice"));
			await b.StartAsync(DirectOptions("bob"));
			SoftphoneCall call=await a.Engine.CallAsync("sip:bob@127.0.0.1:"+b.Engine.LocalPort,"5550101");
			SoftphoneCall incoming=await b.WaitForIncomingAsync();
			Assert.AreEqual(SoftphoneCallStatus.RingingHere,incoming.Status);
			await LiveSoftphone.WaitUntil(() => a.Call?.Status==SoftphoneCallStatus.RingingRemote,"the caller hears ringing");
			await b.Engine.AnswerAsync(incoming.CallId);
			await LiveSoftphone.WaitUntil(() => a.Call?.Status==SoftphoneCallStatus.Connected && b.Call?.Status==SoftphoneCallStatus.Connected,"connected");
			await a.Engine.HoldAsync(call.CallId);
			await LiveSoftphone.WaitUntil(() => a.Call?.Status==SoftphoneCallStatus.OnHold && b.Call?.Status==SoftphoneCallStatus.HeldByOtherSide,"on hold");
			await a.Engine.UnholdAsync(call.CallId);
			await LiveSoftphone.WaitUntil(() => a.Call?.Status==SoftphoneCallStatus.Connected && b.Call?.Status==SoftphoneCallStatus.Connected,"resumed");
			await a.Engine.SendDtmfAsync(call.CallId,"12#");
			await LiveSoftphone.WaitUntil(() => new string(b.Digits.ToArray())=="12#","the tones arrived: "+new string(b.Digits.ToArray()));
			await a.Engine.SetMuteAsync(true);
			Assert.IsTrue(a.Engine.IsMuted);
			await a.Engine.HangupAsync(call.CallId);
			await LiveSoftphone.WaitUntil(() => a.Engine.Calls.Count==0 && b.Engine.Calls.Count==0,"both ended");
			SoftphoneCall ended=a.CallsSeen.Last(x => x.CallId==call.CallId);
			Assert.AreEqual(SoftphoneCallStatus.Ended,ended.Status);
			Assert.AreNotEqual(DateTime.MinValue,ended.ConnectedUtc);
		}

		[TestMethod]
		public async Task Call_Declined_EndsBusy_TheOtherWayRound() {
			using LiveSoftphone a=LiveSoftphone.Create("a");
			using LiveSoftphone b=LiveSoftphone.Create("b");
			await a.StartAsync(DirectOptions("alice"));
			await b.StartAsync(DirectOptions("bob"));
			SoftphoneCall call=await b.Engine.CallAsync("sip:alice@127.0.0.1:"+a.Engine.LocalPort,"5550102");
			SoftphoneCall incoming=await a.WaitForIncomingAsync();
			await a.Engine.DeclineAsync(incoming.CallId);
			await LiveSoftphone.WaitUntil(() => b.Engine.Calls.Count==0 && a.Engine.Calls.Count==0,"both ended");
			SoftphoneCall ended=b.CallsSeen.Last(x => x.CallId==call.CallId);
			Assert.AreEqual(486,ended.LastCode);
			Assert.AreEqual("Busy",ended.GetStatusText());
		}

		[TestMethod]
		public async Task BlindTransfer_ToAThirdSoftphone() {
			using LiveSoftphone a=LiveSoftphone.Create("a");
			using LiveSoftphone b=LiveSoftphone.Create("b");
			using LiveSoftphone c=LiveSoftphone.Create("c");
			await a.StartAsync(DirectOptions("alice"));
			await b.StartAsync(DirectOptions("bob"));
			await c.StartAsync(DirectOptions("carol"));
			SoftphoneCall call=await a.Engine.CallAsync("sip:bob@127.0.0.1:"+b.Engine.LocalPort,"5550103");
			await b.Engine.AnswerAsync((await b.WaitForIncomingAsync()).CallId);
			await LiveSoftphone.WaitUntil(() => a.Call?.Status==SoftphoneCallStatus.Connected,"connected");
			await a.Engine.TransferAsync(call.CallId,"sip:carol@127.0.0.1:"+c.Engine.LocalPort);
			SoftphoneCall incomingC=await c.WaitForIncomingAsync();
			await c.Engine.AnswerAsync(incomingC.CallId);
			await LiveSoftphone.WaitUntil(() => b.Engine.Calls.Any(x => x.Direction==SoftphoneCallDirection.Transferred && x.Status==SoftphoneCallStatus.Connected)
				&& c.Call?.Status==SoftphoneCallStatus.Connected,"bob talks to carol");
			await LiveSoftphone.WaitUntil(() => a.Engine.Calls.Count==0,"alice left after the transfer");
			Assert.IsTrue(a.TransferCodes.Contains(200),"the transfer's final status: "+string.Join(",",a.TransferCodes));
		}

		[TestMethod]
		public async Task Srtp_Mandatory_BothSides_IsEncrypted() {
			using LiveSoftphone a=LiveSoftphone.Create("a");
			using LiveSoftphone b=LiveSoftphone.Create("b");
			SoftphoneEngineOptions optionsA=DirectOptions("alice");
			optionsA.SrtpMode=SipSrtpMode.Mandatory;
			optionsA.IsSecureSignaling=false;//over UDP, for the test only: the program offers SRTP over TLS only
			SoftphoneEngineOptions optionsB=DirectOptions("bob");
			optionsB.SrtpMode=SipSrtpMode.Mandatory;
			optionsB.IsSecureSignaling=false;
			await a.StartAsync(optionsA);
			await b.StartAsync(optionsB);
			await a.Engine.CallAsync("sip:bob@127.0.0.1:"+b.Engine.LocalPort,"5550104");
			await b.Engine.AnswerAsync((await b.WaitForIncomingAsync()).CallId);
			await LiveSoftphone.WaitUntil(() => a.Call?.IsSecure==true && b.Call?.IsSecure==true,"SRTP on both sides");
			Assert.AreEqual("Connected (encrypted)",a.Call!.GetStatusText());
		}

		[TestMethod]
		public async Task Tls_SelfSignedPeer_RefusedWithTheCheck_TakenWithout_WithSrtp() {
			using LiveSoftphone a=LiveSoftphone.Create("a");
			using LiveSoftphone b=LiveSoftphone.Create("b");
			SoftphoneEngineOptions optionsB=DirectOptions("bob");
			optionsB.Transport=SipTransportKind.Tls;
			optionsB.IsVerifyServer=false;
			optionsB.SrtpMode=SipSrtpMode.Optional;
			await b.StartAsync(optionsB);
			string uriB="sip:bob@127.0.0.1:"+b.Engine.LocalPort+";transport=tls";
			//With the check: Schannel's self-signed listener certificate is not trusted.
			SoftphoneEngineOptions optionsChecked=DirectOptions("alice");
			optionsChecked.Transport=SipTransportKind.Tls;
			optionsChecked.IsVerifyServer=true;
			await a.StartAsync(optionsChecked);
			SoftphoneCall callChecked=await a.Engine.CallAsync(uriB,"5550105");
			await LiveSoftphone.WaitUntil(() => a.Engine.Calls.Count==0,"the call over an untrusted TLS connection ended");
			Assert.AreEqual(SoftphoneCallStatus.Ended,a.CallsSeen.Last(x => x.CallId==callChecked.CallId).Status);
			Assert.AreEqual(0,b.IncomingCalls.Count,"the call reached the other side over an untrusted connection");
			await a.Engine.StopAsync();
			//Without the check: connected, and the media is SRTP (keys over TLS).
			SoftphoneEngineOptions optionsOff=DirectOptions("alice");
			optionsOff.Transport=SipTransportKind.Tls;
			optionsOff.IsVerifyServer=false;
			optionsOff.SrtpMode=SipSrtpMode.Optional;
			await a.StartAsync(optionsOff);
			await a.Engine.CallAsync(uriB,"5550105");
			await b.Engine.AnswerAsync((await b.WaitForIncomingAsync()).CallId);
			await LiveSoftphone.WaitUntil(() => a.Call?.Status==SoftphoneCallStatus.Connected && a.Call.IsSecure && b.Call?.IsSecure==true,"TLS and SRTP");
		}

		///<summary>A workstation whose encrypted calls are set to Optional calls out, whatever the transport: encrypted over TLS when the phone
		///system has SRTP, plain otherwise. PJSIP refuses the call itself when SRTP is asked for over UDP or TCP.</summary>
		[DataTestMethod]
		[DataRow(SipTransportKind.Udp,false,false)]
		[DataRow(SipTransportKind.Tcp,false,false)]
		[DataRow(SipTransportKind.Udp,true,false)]
		[DataRow(SipTransportKind.Tcp,true,false)]
		[DataRow(SipTransportKind.Tls,false,false)]
		[DataRow(SipTransportKind.Tls,true,true)]
		public async Task Srtp_Optional_CallsOut(SipTransportKind transport,bool hasPhoneSystemSrtp,bool isEncrypted) {
			using LiveSoftphone workstation=LiveSoftphone.Create("a");
			using LiveSoftphone phoneSystem=LiveSoftphone.Create("b");
			await workstation.StartAsync(WorkstationOptions(transport));
			await phoneSystem.StartAsync(PhoneSystemOptions(transport,hasPhoneSystemSrtp));
			await workstation.Engine.CallAsync(DialString.ToUri("5550108","127.0.0.1",phoneSystem.Engine.LocalPort,transport),"5550108");
			await phoneSystem.Engine.AnswerAsync((await phoneSystem.WaitForIncomingAsync()).CallId);
			await AssertConnectedAsync(workstation,phoneSystem,isEncrypted);
		}

		///<summary>And it rings when the phone system calls it.</summary>
		[DataTestMethod]
		[DataRow(SipTransportKind.Udp,false,false)]
		[DataRow(SipTransportKind.Tcp,false,false)]
		[DataRow(SipTransportKind.Udp,true,false)]
		[DataRow(SipTransportKind.Tcp,true,false)]
		[DataRow(SipTransportKind.Tls,false,false)]
		[DataRow(SipTransportKind.Tls,true,true)]
		public async Task Srtp_Optional_IsCalled(SipTransportKind transport,bool hasPhoneSystemSrtp,bool isEncrypted) {
			using LiveSoftphone workstation=LiveSoftphone.Create("a");
			using LiveSoftphone phoneSystem=LiveSoftphone.Create("b");
			await workstation.StartAsync(WorkstationOptions(transport));
			await phoneSystem.StartAsync(PhoneSystemOptions(transport,hasPhoneSystemSrtp));
			await phoneSystem.Engine.CallAsync(DialString.ToUri("5550109","127.0.0.1",workstation.Engine.LocalPort,transport),"5550109");
			await workstation.Engine.AnswerAsync((await workstation.WaitForIncomingAsync()).CallId);
			await AssertConnectedAsync(workstation,phoneSystem,isEncrypted);
		}

		[TestMethod]
		public async Task NoDialledNumber_InTheLog() {
			using LiveSoftphone a=LiveSoftphone.Create("a");
			using LiveSoftphone b=LiveSoftphone.Create("b");
			SoftphoneEngineOptions optionsA=DirectOptions("alice");
			optionsA.LogLevel=3;
			await a.StartAsync(optionsA);
			await b.StartAsync(DirectOptions("bob"));
			SoftphoneCall call=await a.Engine.CallAsync("sip:5550123@127.0.0.1:"+b.Engine.LocalPort,"5550123");
			await b.Engine.AnswerAsync((await b.WaitForIncomingAsync()).CallId);
			await LiveSoftphone.WaitUntil(() => a.Call?.Status==SoftphoneCallStatus.Connected,"connected");
			await a.Engine.HangupAsync(call.CallId);
			await LiveSoftphone.WaitUntil(() => a.Engine.Calls.Count==0,"ended");
			await a.Engine.StopAsync();
			Assert.IsTrue(a.LogLines.Count>0,"PJSIP logged nothing at level 3");
			string found=a.LogLines.FirstOrDefault(x => x.Contains("5550123"))??"";
			Assert.AreEqual("",found,"a dialled number reached the log");
		}

		[TestMethod]
		public async Task Shutdown_WithACallUp_IsClean_AndTheEngineStartsAgain() {
			using LiveSoftphone a=LiveSoftphone.Create("a");
			using LiveSoftphone b=LiveSoftphone.Create("b");
			await a.StartAsync(DirectOptions("alice"));
			await b.StartAsync(DirectOptions("bob"));
			await a.Engine.CallAsync("sip:bob@127.0.0.1:"+b.Engine.LocalPort,"5550106");
			await b.Engine.AnswerAsync((await b.WaitForIncomingAsync()).CallId);
			await LiveSoftphone.WaitUntil(() => a.Call?.Status==SoftphoneCallStatus.Connected,"connected");
			System.Threading.Thread thread=a.Engine.EngineThread!;
			await a.Engine.StopAsync();
			Assert.IsTrue(thread.Join(Timeout),"the engine thread did not end");
			Assert.AreEqual(0,a.Engine.Calls.Count);
			await LiveSoftphone.WaitUntil(() => b.Engine.Calls.Count==0,"the other side saw the call end");
			//The same DLL, PJSIP destroyed and created again in the same process.
			await a.StartAsync(DirectOptions("alice"));
			await a.Engine.CallAsync("sip:bob@127.0.0.1:"+b.Engine.LocalPort,"5550107");
			await b.WaitForIncomingAsync();
		}

		[TestMethod]
		public async Task AudioDevices_AreListed() {
			using LiveSoftphone a=LiveSoftphone.Create("a");
			await a.StartAsync(DirectOptions("alice"));
			IReadOnlyList<SoftphoneAudioDevice> listDevices=await a.Engine.GetAudioDevicesAsync();
			//A test computer may have no sound device at all: only the call itself is checked, and every name is clean text.
			Assert.IsTrue(listDevices.All(x => x.Name.Length>0 && !x.Name.Any(char.IsControl)));
		}

		private static SoftphoneEngineOptions RegisterOptions(int registrarPort,string password) {
			return new SoftphoneEngineOptions { Server="127.0.0.1",Port=registrarPort,Transport=SipTransportKind.Udp,UserName=User,Password=password,
				IsRegister=true,BindAddress="127.0.0.1",IsNullAudio=true,SrtpMode=SipSrtpMode.Off };
		}

		private static async Task AssertConnectedAsync(LiveSoftphone workstation,LiveSoftphone phoneSystem,bool isEncrypted) {
			await LiveSoftphone.WaitUntil(() => workstation.Call?.Status==SoftphoneCallStatus.Connected
				&& phoneSystem.Call?.Status==SoftphoneCallStatus.Connected && workstation.Call.IsSecure==isEncrypted
				&& phoneSystem.Call.IsSecure==isEncrypted,"connected, "+(isEncrypted ? "encrypted" : "not encrypted"));
		}

		///<summary>What the program gives its softphone for a workstation's settings with SRTP on Optional; on 127.0.0.1, without registration
		///and sound.</summary>
		private static SoftphoneEngineOptions WorkstationOptions(SipTransportKind transport) {
			SoftphoneSettings settings=new SoftphoneSettings { Server="127.0.0.1",Transport=transport,Port=SoftphoneSettings.GetDefaultPort(transport),
				UserName=User,VerifyServerCertificate=false,SrtpMode=SipSrtpMode.Optional };
			SoftphoneEngineOptions options=SoftphoneEngineOptions.FromSettings(settings,"");
			options.IsRegister=false;
			options.BindAddress="127.0.0.1";
			options.IsNullAudio=true;
			return options;
		}

		///<summary>The other side: plain calls only, or SRTP offered and taken over any transport, as some phone systems do.</summary>
		private static SoftphoneEngineOptions PhoneSystemOptions(SipTransportKind transport,bool hasSrtp) {
			SoftphoneEngineOptions options=DirectOptions("pbx");
			options.Transport=transport;
			options.IsVerifyServer=false;
			options.SrtpMode=hasSrtp ? SipSrtpMode.Optional : SipSrtpMode.Off;
			return options;
		}

		private static SoftphoneEngineOptions DirectOptions(string user) {
			return new SoftphoneEngineOptions { Server="127.0.0.1",Port=5060,Transport=SipTransportKind.Udp,UserName=user,Password="",IsRegister=false,
				BindAddress="127.0.0.1",IsNullAudio=true,SrtpMode=SipSrtpMode.Off,IsSecureSignaling=false };
		}
	}

	///<summary>One softphone of the live tests: its own copy of opms_sip.dll (loaded once per process and kept), an engine whose events are
	///raised on its thread and recorded here.</summary>
	internal sealed class LiveSoftphone:IDisposable {
		private static readonly Dictionary<string,SipLibrary> _dictLibraries=new Dictionary<string,SipLibrary>(StringComparer.Ordinal);
		public readonly SoftphoneEngine Engine;
		public readonly ConcurrentQueue<string> LogLines=new ConcurrentQueue<string>();
		public readonly ConcurrentQueue<SoftphoneCall> IncomingCalls=new ConcurrentQueue<SoftphoneCall>();
		public readonly ConcurrentQueue<SoftphoneCall> CallsSeen=new ConcurrentQueue<SoftphoneCall>();
		public readonly ConcurrentQueue<char> Digits=new ConcurrentQueue<char>();
		public readonly ConcurrentQueue<int> TransferCodes=new ConcurrentQueue<int>();
		private int _incomingTaken;

		private LiveSoftphone(SipLibrary sipLibrary) {
			Engine=new SoftphoneEngine(sipLibrary,null,null,x => LogLines.Enqueue(x));
			Engine.IncomingCall+=(sender,e) => IncomingCalls.Enqueue(e.Call);
			Engine.CallChanged+=(sender,e) => CallsSeen.Enqueue(e.Call);
			Engine.DtmfReceived+=(sender,e) => Digits.Enqueue(e.Digit);
			Engine.TransferProgress+=(sender,e) => {
				if(e.IsFinal) {
					TransferCodes.Enqueue(e.Code);
				}
			};
		}

		///<summary>The softphone named name (a, b, c: each its own copy of the DLL). Inconclusive when the DLL has not been built.</summary>
		public static LiveSoftphone Create(string name) {
			string source=Path.Combine(AppContext.BaseDirectory,SipLibrary.FileName);
			if(!File.Exists(source)) {
				Assert.Inconclusive("opms_sip.dll is not built: run tools\\Build-Softphone.ps1, then build the test project.");
			}
			lock(_dictLibraries) {
				if(!_dictLibraries.TryGetValue(name,out SipLibrary? sipLibrary)) {
					string folder=Path.Combine(AppContext.BaseDirectory,"softphone-copies");
					Directory.CreateDirectory(folder);
					string copy=Path.Combine(folder,"opms_sip_"+name+".dll");
					File.Copy(source,copy,overwrite:true);
					sipLibrary=SipLibrary.Load(copy);
					_dictLibraries[name]=sipLibrary;
				}
				return new LiveSoftphone(sipLibrary);
			}
		}

		///<summary>The newest call this softphone has.</summary>
		public SoftphoneCall? Call => Engine.Calls.LastOrDefault();

		public Task StartAsync(SoftphoneEngineOptions options) {
			return Engine.StartAsync(options);
		}

		///<summary>The next incoming call not taken yet.</summary>
		public async Task<SoftphoneCall> WaitForIncomingAsync() {
			await WaitUntil(() => IncomingCalls.Count>_incomingTaken,"an incoming call");
			return IncomingCalls.ToArray()[_incomingTaken++];
		}

		public static async Task WaitUntil(Func<bool> condition,string what) {
			DateTime deadline=DateTime.UtcNow.AddSeconds(15);
			while(!condition()) {
				if(DateTime.UtcNow>deadline) {
					Assert.Fail("Not in 15 seconds: "+what);
				}
				await Task.Delay(20);
			}
		}

		public void Dispose() {
			//Each test leaves its softphones stopped, so the next one gets the DLL copy free.
			if(!Engine.StopAsync().Wait(TimeSpan.FromSeconds(10))) {
				throw new TimeoutException("A softphone did not stop in 10 seconds.");
			}
		}
	}
}
