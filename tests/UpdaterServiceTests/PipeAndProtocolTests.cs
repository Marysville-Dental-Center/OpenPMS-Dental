// The updater's pipe and its answers (UPDATE-SVC, docs/specs/update-service.md section 6.5): the fixed list of answers and codes, the trust's
// codes in it, the pipe's security descriptor, a real PipeServer on a test pipe name answering status and closing on anything else, and a
// second server of the same name refused (FirstPipeInstance).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalUpdater;

namespace UpdaterServiceTests {
	[TestClass]
	public class PipeAndProtocolTests {
		[TestMethod]
		public void Answers_AreTheFixedList_AndParseBack() {
			CollectionAssert.AreEquivalent(new[] { "busy","no-trusted-key","not-signed","other-key","wrong-signature","not-newer","nothing-to-update",
				"download-failed","check-failed","updater-path","other-service","other-session","not-under-program-files","no-database","copy-failed" },
				UpdaterCodes.ListAllCodes.ToArray(),"The codes of design section 6.5.");
			foreach(string code in UpdaterCodes.ListAllCodes) {
				Assert.AreEqual("refused "+code,UpdaterAnswer.Parse("refused "+code)!.Format());
				Assert.AreEqual("ok last-failed "+code,UpdaterAnswer.Parse("ok last-failed "+code)!.Format());
			}
			Assert.AreEqual("ok idle",UpdaterAnswer.Parse("ok idle")!.Format());
			Assert.AreEqual("ok installing",UpdaterAnswer.Parse("ok installing")!.Format());
			foreach(string line in new[] { "","ok","ok busy","refused","refused something-else","refused busy extra","OK idle","ok idle C:\\path",
				new string('x',100) })
			{
				Assert.IsNull(UpdaterAnswer.Parse(line),line);
			}
		}

		[TestMethod]
		public void TheTrustsRefusalCodes_JoinTheServicesList() {
			IReleaseTrust releaseTrust=new OfficeKeyTrust(new MemoryTrustedKeyStore());
			Assert.AreEqual(OfficeKeyTrust.NAME,releaseTrust.Name);
			CollectionAssert.AreEquivalent(new[] { "no-trusted-key","not-signed","other-key","wrong-signature" },releaseTrust.RefusalCodes.ToArray());
			foreach(string code in releaseTrust.RefusalCodes) {
				Assert.IsTrue(UpdaterCodes.IsCode(code),code);
				Assert.IsFalse(UpdaterCodes.ListServiceCodes.Contains(code),"The service's own list holds no trust code: "+code);
			}
			Assert.AreEqual("",releaseTrust.Describe(),"No key trusted.");
		}

		[TestMethod]
		public void PipeSecurity_DeniesTheNetwork_AndGivesInteractiveUsersReadWriteOnly() {
			PipeSecurity pipeSecurity=PipeServer.GetPipeSecurity();
			List<PipeAccessRule> listRules=pipeSecurity.GetAccessRules(true,false,typeof(SecurityIdentifier)).Cast<PipeAccessRule>().ToList();
			Assert.IsTrue(listRules.Any(x => x.IdentityReference.Value==new SecurityIdentifier(WellKnownSidType.NetworkSid,null).Value
				&& x.AccessControlType==AccessControlType.Deny));
			PipeAccessRule pipeAccessRuleInteractive=listRules.Single(x => x.IdentityReference.Value==new SecurityIdentifier(WellKnownSidType.InteractiveSid,null).Value);
			Assert.AreEqual(AccessControlType.Allow,pipeAccessRuleInteractive.AccessControlType);
			Assert.AreEqual(PipeAccessRights.ReadWrite,pipeAccessRuleInteractive.PipeAccessRights&~PipeAccessRights.Synchronize);
			Assert.IsFalse(listRules.Any(x => x.IdentityReference.Value==new SecurityIdentifier(WellKnownSidType.WorldSid,null).Value),"Nothing for Everyone.");
		}

		[TestMethod]
		public void PipeServer_AnswersStatus_ClosesOnAnythingElse_AndASecondServerOfTheNameIsRefused() {
			using TestRelease testRelease=new TestRelease("pipe");
			string pipeName="OpenPmsDentalUpdaterTest-"+Guid.NewGuid().ToString("N");
			PipeServer pipeServer=new PipeServer(pipeName,testRelease.NewRunner(),testRelease.ListLog.Add,doTakeToken:false);
			//The test's own user may connect (the service's descriptor allows INTERACTIVE; a test process may run without it).
			PipeSecurity pipeSecurity=new PipeSecurity();
			pipeSecurity.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User!,PipeAccessRights.FullControl,AccessControlType.Allow));
			pipeServer.Open(pipeSecurity);
			Thread thread=new Thread(pipeServer.Run) { IsBackground=true };
			thread.Start();
			try {
				Assert.AreEqual("ok idle",Send(pipeName,"status"));
				Assert.IsNull(Send(pipeName,"install everything"),"Anything else closes the connection without an answer.");
				Assert.IsNull(Send(pipeName,new string('s',40)),"A request longer than 16 bytes is never read as one.");
				Assert.AreEqual("ok idle",Send(pipeName,"status"),"The server goes on after a bad request.");
				//FirstPipeInstance: a second server of the same name (a squatter, or a second service) cannot be made.
				PipeServer pipeServerSecond=new PipeServer(pipeName,testRelease.NewRunner(),x => { },doTakeToken:false);
				Exception? exception=null;
				try {
					pipeServerSecond.Open(pipeSecurity);
				}
				catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
					exception=ex;
				}
				Assert.IsNotNull(exception,"A second pipe of the name is refused.");
			}
			finally {
				pipeServer.Stop();
				thread.Join(TimeSpan.FromSeconds(10));
			}
		}

		///<summary>The service answers the next one after a client that left without a word, in the middle of one, or before its answer. It answered nobody any more until it was started again.</summary>
		[TestMethod]
		public void PipeServer_GoesOnAfterAClientThatLeaves() {
			using TestRelease testRelease=new TestRelease("pipeleaves");
			string pipeName="OpenPmsDentalUpdaterTest-"+Guid.NewGuid().ToString("N");
			PipeServer pipeServer=new PipeServer(pipeName,testRelease.NewRunner(),testRelease.ListLog.Add,doTakeToken:false);
			PipeSecurity pipeSecurity=new PipeSecurity();
			pipeSecurity.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User!,PipeAccessRights.FullControl,AccessControlType.Allow));
			pipeServer.Open(pipeSecurity);
			Thread thread=new Thread(pipeServer.Run) { IsBackground=true };
			thread.Start();
			try {
				foreach(string begun in new[] { "","sta","status\n" }) {
					using(NamedPipeClientStream namedPipeClientStream=new NamedPipeClientStream(".",pipeName,PipeDirection.InOut)) {
						namedPipeClientStream.Connect(5000);
						namedPipeClientStream.Write(Encoding.ASCII.GetBytes(begun));
					}
					Assert.AreEqual("ok idle",Send(pipeName,"status"),"After a client that sent \""+begun.Trim()+"\" and left.");
				}
			}
			finally {
				pipeServer.Stop();
				thread.Join(TimeSpan.FromSeconds(10));
			}
		}

		private static string? Send(string pipeName,string request) {
			using NamedPipeClientStream namedPipeClientStream=new NamedPipeClientStream(".",pipeName,PipeDirection.InOut);
			namedPipeClientStream.Connect(5000);
			byte[] arrayBytes=Encoding.ASCII.GetBytes(request+"\n");
			try {
				namedPipeClientStream.Write(arrayBytes,0,arrayBytes.Length);
				namedPipeClientStream.Flush();
				string line=SignerProtocol.ReadLine(namedPipeClientStream,64);
				return line=="" ? null : line;//The server closed the connection without an answer.
			}
			catch(Exception ex) when(ex is IOException || ex is InvalidDataException) {
				return null;
			}
		}
	}
}
