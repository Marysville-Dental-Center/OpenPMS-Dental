// The program's side (UPDATE-SVC, docs/specs/update-service.md section 8): the pull through the service and its fallbacks (8.3), the
// messages of the refusals (8.4), a release that changes the updater itself, Help > Update's rows (8.1) and Update Setup's (4.1). A recorder
// answers for the service; no service, pipe, window or database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace UpdaterServiceTests {
	[TestClass]
	public class UpdaterPullTests {
		private class RecordingProbe:IUpdaterProbe {
			public UpdaterServiceInfo ServiceInfo=new UpdaterServiceInfo { IsInstalled=true,IsRunning=true,ProcessId=1234 };
			public string TrustedFingerprint="";
			public string StatusAnswer="ok idle";
			public readonly List<string> ListSent=new List<string>();

			public UpdaterServiceInfo GetService() {
				return ServiceInfo;
			}

			public string GetTrustedFingerprint() {
				return TrustedFingerprint;
			}

			public UpdaterAnswer? Send(string request) {
				ListSent.Add(request);
				return UpdaterAnswer.Parse(StatusAnswer);
			}
		}

		private static ReleaseKeyRow NewKeyRow(string computer="SERVER1") {
			using ECDsa ecdsa=ECDsa.Create(ECCurve.NamedCurves.nistP256);
			return ReleaseKeyRow.Create(ecdsa.ExportSubjectPublicKeyInfo(),ReleaseKeyProvider.Platform,computer,new DateTime(2026,12,13,18,4,11,DateTimeKind.Utc));
		}

		[TestMethod]
		public void OkInstalling_EndsThePull() {
			RecordingProbe recordingProbe=new RecordingProbe();
			UpdaterPullResult updaterPullResult=UpdaterPull.Run(recordingProbe,true,false,NewKeyRow(),() => UpdaterAnswer.Installing(),x => Assert.Fail(x),
				() => { Assert.Fail("No trust step."); return false; });
			Assert.AreEqual(UpdaterPullOutcome.Installing,updaterPullResult.Outcome);
			CollectionAssert.AreEqual(new[] { "status" },recordingProbe.ListSent,"status first, then update through the caller's progress window.");
		}

		[TestMethod]
		public void TheServiceIsNotUsed_WithoutItOrForAnotherDatabaseOrAChangedUpdater() {
			RecordingProbe recordingProbe=new RecordingProbe();
			Func<UpdaterAnswer?> funcFail=() => { Assert.Fail("update must not be sent."); return null; };
			Assert.AreEqual(UpdaterPullOutcome.UseCopier,UpdaterPull.Run(recordingProbe,false,false,null,funcFail,x => { },() => false).Outcome);
			Assert.AreEqual(UpdaterPullOutcome.UseCopier,UpdaterPull.Run(recordingProbe,true,true,null,funcFail,x => { },() => false).Outcome);
			recordingProbe.ServiceInfo=new UpdaterServiceInfo { IsInstalled=false };
			Assert.AreEqual(UpdaterPullOutcome.UseCopier,UpdaterPull.Run(recordingProbe,true,false,null,funcFail,x => { },() => false).Outcome);
			recordingProbe.ServiceInfo=new UpdaterServiceInfo { IsInstalled=true,IsRunning=false };
			Assert.AreEqual(UpdaterPullOutcome.UseCopier,UpdaterPull.Run(recordingProbe,true,false,null,funcFail,x => { },() => false).Outcome);
			recordingProbe.ServiceInfo=new UpdaterServiceInfo { IsInstalled=true,IsRunning=true,ProcessId=5 };
			recordingProbe.StatusAnswer="not an answer";//The pipe is not the service's, or it did not answer.
			Assert.AreEqual(UpdaterPullOutcome.UseCopier,UpdaterPull.Run(recordingProbe,true,false,null,funcFail,x => { },() => false).Outcome);
			Assert.AreEqual(0,recordingProbe.ListSent.Count(x => x=="update"));
		}

		[TestMethod]
		public void NoTrustedKey_RunsTheTrustStep_ThenAsksAgain() {
			RecordingProbe recordingProbe=new RecordingProbe();
			ReleaseKeyRow releaseKeyRow=NewKeyRow();
			Queue<UpdaterAnswer> queueAnswers=new Queue<UpdaterAnswer>(new[] { UpdaterAnswer.Refused(UpdaterCodes.NO_TRUSTED_KEY),UpdaterAnswer.Installing() });
			List<string> listTold=new List<string>();
			int countTrust=0;
			UpdaterPullResult updaterPullResult=UpdaterPull.Run(recordingProbe,true,false,releaseKeyRow,() => queueAnswers.Dequeue(),listTold.Add,
				() => { countTrust++; return true; });
			Assert.AreEqual(UpdaterPullOutcome.Installing,updaterPullResult.Outcome);
			Assert.AreEqual(1,countTrust);
			StringAssert.Contains(listTold.Single(),ReleaseKeys.ShortGroups(releaseKeyRow.Fingerprint));
			//Other key, and the administrator says No: the copier, with the refusal's message.
			queueAnswers=new Queue<UpdaterAnswer>(new[] { UpdaterAnswer.Refused(UpdaterCodes.OTHER_KEY) });
			updaterPullResult=UpdaterPull.Run(recordingProbe,true,false,releaseKeyRow,() => queueAnswers.Dequeue(),x => { },() => false);
			Assert.AreEqual(UpdaterPullOutcome.RefusedUseCopier,updaterPullResult.Outcome);
			Assert.AreEqual(UpdaterCodes.OTHER_KEY,updaterPullResult.Code);
			//No key published: no trust step to offer.
			queueAnswers=new Queue<UpdaterAnswer>(new[] { UpdaterAnswer.Refused(UpdaterCodes.NO_TRUSTED_KEY) });
			updaterPullResult=UpdaterPull.Run(recordingProbe,true,false,null,() => queueAnswers.Dequeue(),x => Assert.Fail(x),() => { Assert.Fail(); return false; });
			Assert.AreEqual(UpdaterPullOutcome.RefusedUseCopier,updaterPullResult.Outcome);
		}

		[TestMethod]
		public void Refusals_HaveTheirMessages_AndTheSignatureOnesAreLogged() {
			Dictionary<string,string> dictExpected=new Dictionary<string,string> {
				{ UpdaterCodes.NOT_SIGNED,"This release is not signed with the office's release key." },
				{ UpdaterCodes.WRONG_SIGNATURE,"This release's signature does not match it; it may have been changed after it was published." },
				{ UpdaterCodes.NOT_NEWER,"The updater installs only a newer build." },
				{ UpdaterCodes.OTHER_SERVICE,"Another service runs from the program folder." },
				{ UpdaterCodes.OTHER_SESSION,"The program is open in another user's session." },
				{ UpdaterCodes.CHECK_FAILED,"The updater could not install it (check-failed)." },
			};
			foreach(KeyValuePair<string,string> pair in dictExpected) {
				Assert.AreEqual(pair.Value+" An administrator can install it now.",UpdaterPull.GetRefusalMessage(pair.Key));
			}
			foreach(string code in UpdaterCodes.ListAllCodes) {
				string message=UpdaterPull.GetRefusalMessage(code);
				Assert.IsFalse(message.Contains("Open Dental"),message);
				Assert.AreEqual(code==UpdaterCodes.NOT_SIGNED || code==UpdaterCodes.WRONG_SIGNATURE,UpdaterPull.IsSignatureRefusal(code),code);
			}
			RecordingProbe recordingProbe=new RecordingProbe();
			UpdaterPullResult updaterPullResult=UpdaterPull.Run(recordingProbe,true,false,NewKeyRow(),() => UpdaterAnswer.Refused(UpdaterCodes.NOT_SIGNED),
				x => { },() => false);
			Assert.AreEqual(UpdaterPullOutcome.RefusedUseCopier,updaterPullResult.Outcome);
			Assert.AreEqual(UpdaterPull.GetRefusalMessage(UpdaterCodes.NOT_SIGNED),updaterPullResult.Message);
			//Already installing (another session's request): busy, then the copier.
			recordingProbe.StatusAnswer="ok installing";
			Assert.AreEqual(UpdaterCodes.BUSY,UpdaterPull.Run(recordingProbe,true,false,null,() => null,x => { },() => false).Code);
		}

		[TestMethod]
		public void AReleaseThatChangesTheUpdater_GoesThroughTheCopier() {
			string folderUpdater=TestPaths.NewTempFolder("updaterfiles");
			try {
				File.WriteAllText(Path.Combine(folderUpdater,"OpenPmsDentalUpdater.dll"),"updater 1");
				ReleaseManifest releaseManifest=new ReleaseManifest();
				Assert.IsFalse(UpdaterPull.IsUpdaterChanged(releaseManifest,folderUpdater),"A release before UPDATE-SVC lists no updater file.");
				byte[] arrayBytes=System.Text.Encoding.UTF8.GetBytes("updater 1");
				releaseManifest.ListFiles.Add(new ReleaseManifestFile { RelativePath="OpenPmsDentalUpdater.dll",Size=arrayBytes.Length,
					Sha256=ReleaseManifest.ComputeSha256(arrayBytes) });
				Assert.IsFalse(UpdaterPull.IsUpdaterChanged(releaseManifest,folderUpdater));
				File.WriteAllText(Path.Combine(folderUpdater,"OpenPmsDentalUpdater.dll"),"updater 2");
				Assert.IsTrue(UpdaterPull.IsUpdaterChanged(releaseManifest,folderUpdater));
				File.Delete(Path.Combine(folderUpdater,"OpenPmsDentalUpdater.dll"));
				Assert.IsTrue(UpdaterPull.IsUpdaterChanged(releaseManifest,folderUpdater),"Not installed yet.");
			}
			finally {
				TestPaths.DeleteFolder(folderUpdater);
			}
		}

		[TestMethod]
		public void HelpUpdate_ShowsTheSignature_HowThisComputerUpdates_AndTrustReleaseKey() {
			ReleaseKeyRow releaseKeyRow=NewKeyRow();
			UpdaterServiceInfo updaterServiceInfo=new UpdaterServiceInfo { IsInstalled=true,IsRunning=true,ProcessId=9 };
			UpdateCheckResult updateCheckResult=new UpdateCheckResult { Published="0.4, build 5c2e9b17d3f0" };
			UpdateCheck.AddUpdater(updateCheckResult,PublishedSignatureState.SignedWithPublishedKey,releaseKeyRow,updaterServiceInfo,releaseKeyRow.Fingerprint);
			StringAssert.EndsWith(updateCheckResult.Published,", signed with the office's release key "+ReleaseKeys.ShortGroups(releaseKeyRow.Fingerprint));
			StringAssert.StartsWith(updateCheckResult.UpdatesHere,"Without an administrator");
			Assert.IsFalse(updateCheckResult.ShowTrust);
			updateCheckResult=new UpdateCheckResult { Published="0.4" };
			UpdateCheck.AddUpdater(updateCheckResult,PublishedSignatureState.NotSigned,releaseKeyRow,updaterServiceInfo,releaseKeyRow.Fingerprint);
			Assert.AreEqual("With an administrator for this release: it is not signed with the key the updater trusts",updateCheckResult.UpdatesHere);
			Assert.IsFalse(updateCheckResult.ShowTrust,"The updater trusts the key; the release is what is wrong.");
			updateCheckResult=new UpdateCheckResult { Published="0.4" };
			UpdateCheck.AddUpdater(updateCheckResult,PublishedSignatureState.NotSigned,releaseKeyRow,updaterServiceInfo,new string('c',64));
			Assert.AreEqual("0.4, not signed",updateCheckResult.Published);
			Assert.AreEqual("With an administrator once: the updater does not trust the published key yet",updateCheckResult.UpdatesHere);
			Assert.IsTrue(updateCheckResult.ShowTrust,"Trust Release Key when the updater does not trust the published key.");
			updateCheckResult=new UpdateCheckResult { Published="0.4" };
			UpdateCheck.AddUpdater(updateCheckResult,PublishedSignatureState.NotSigned,releaseKeyRow,new UpdaterServiceInfo(),"");
			StringAssert.Contains(updateCheckResult.UpdatesHere,"not installed yet");
			Assert.IsFalse(updateCheckResult.ShowTrust,"Nothing to trust with: the next update installs the updater.");
			updateCheckResult=new UpdateCheckResult { Published="None" };
			UpdateCheck.AddUpdater(updateCheckResult,PublishedSignatureState.NothingPublished,null,updaterServiceInfo,releaseKeyRow.Fingerprint);
			Assert.AreEqual("None",updateCheckResult.Published);
			Assert.AreEqual("With an administrator: no release key is published",updateCheckResult.UpdatesHere);
		}

		[TestMethod]
		public void UpdateSetup_NamesTheServer_AndAllowsTheKeyOnlyThere() {
			Func<string,bool> funcIsThisComputer=x => x=="SERVER1";
			Assert.AreEqual("Not named (set it in Setup > Preferences > Main Window - General > Miscellaneous)",ReleaseKeys.DescribeUpdateServerForSetup(""));
			Assert.AreEqual("SERVER1 (set in Setup > Preferences > Main Window - General > Miscellaneous)",ReleaseKeys.DescribeUpdateServerForSetup(" SERVER1 "));
			StringAssert.StartsWith(ReleaseKeys.GetCreateKeyRefusal("",funcIsThisComputer),"Name the update server first");
			Assert.AreEqual("Create it on the update server, SERVER2.",ReleaseKeys.GetCreateKeyRefusal("SERVER2",funcIsThisComputer));
			Assert.AreEqual("",ReleaseKeys.GetCreateKeyRefusal("SERVER1",funcIsThisComputer));
			Assert.AreEqual("None: every computer needs an administrator for each update",ReleaseKeys.DescribeKeyForSetup(null,"SERVER1",funcIsThisComputer,null));
			ReleaseKeyRow releaseKeyRow=NewKeyRow();
			StringAssert.StartsWith(ReleaseKeys.DescribeKeyForSetup(releaseKeyRow,"SERVER1",funcIsThisComputer,null),ReleaseSigning.FormatFingerprint(releaseKeyRow.Fingerprint)+" (in the TPM of SERVER1");
			StringAssert.Contains(ReleaseKeys.DescribeKeyForSetup(releaseKeyRow,"SERVER2",funcIsThisComputer,null),"which is not the update server");
			StringAssert.Contains(ReleaseKeys.GetKeyCreatedMessage(releaseKeyRow,isReplace:false),ReleaseSigning.FormatFingerprint(releaseKeyRow.Fingerprint));
		}

		///<summary>Regression (v0.4): with Update Server set to one of the key computer's addresses, the key is created and releases are signed
		///(the role and signing accept the address), so the Release key row must not say the key is not on the update server.</summary>
		[TestMethod]
		public void UpdateSetup_KeyRow_AcceptsTheServerByAddress_AsTheRoleDoes() {
			ReleaseKeyRow releaseKeyRow=NewKeyRow();//Computer SERVER1
			string address="192.0.2.10";//documentation range (RFC 5737)
			//On the key computer: SERVER1 is this computer, and so is its address.
			Func<string,bool> funcOnServer=x => x=="SERVER1" || x==address;
			Assert.AreEqual("",ReleaseKeys.GetCreateKeyRefusal(address,funcOnServer),"The role accepts the address: Create is enabled.");
			Assert.AreEqual(ReleaseSigningPlan.ThisComputer,ReleaseKeys.GetSigningPlan(releaseKeyRow,funcOnServer),"Releases published here are signed.");
			string text=ReleaseKeys.DescribeKeyForSetup(releaseKeyRow,address,funcOnServer,null);
			StringAssert.StartsWith(text,ReleaseSigning.FormatFingerprint(releaseKeyRow.Fingerprint)+" (in the TPM of SERVER1");
			Assert.IsFalse(text.Contains("which is not the update server"),text);
			//On another computer: neither name is this computer; the names resolve to one computer, or they do not.
			Func<string,bool> funcOnWorkstation=x => false;
			Func<string,string,bool> funcSameComputer=(x,y) => (x=="SERVER1" && y==address) || (x==address && y=="SERVER1");
			Assert.IsFalse(ReleaseKeys.DescribeKeyForSetup(releaseKeyRow,address,funcOnWorkstation,funcSameComputer).Contains("which is not the update server"));
			StringAssert.Contains(ReleaseKeys.DescribeKeyForSetup(releaseKeyRow,address,funcOnWorkstation,(x,y) => false),"which is not the update server");
			StringAssert.Contains(ReleaseKeys.DescribeKeyForSetup(releaseKeyRow,address,funcOnWorkstation,null),"which is not the update server");
			//The key on this computer, the preference naming another computer: still the warning.
			StringAssert.Contains(ReleaseKeys.DescribeKeyForSetup(releaseKeyRow,"192.0.2.20",funcOnServer,(x,y) => false),"which is not the update server");
			//Case is ignored, and a blank preference names no server to differ from.
			Assert.IsFalse(ReleaseKeys.DescribeKeyForSetup(releaseKeyRow,"server1",funcOnWorkstation,null).Contains("which is not the update server"));
			Assert.IsFalse(ReleaseKeys.DescribeKeyForSetup(releaseKeyRow," ",funcOnWorkstation,null).Contains("which is not the update server"));
			//The resolver: two address literals resolve without a lookup.
			Assert.IsTrue(ReleaseKeys.ResolveToSameComputer("192.0.2.10"," 192.0.2.10 "));
			Assert.IsFalse(ReleaseKeys.ResolveToSameComputer("192.0.2.10","192.0.2.20"));
		}

		///<summary>Regression (v0.4): over Remote Desktop, ODEnvironment.MachineName is the client's name. A key recorded under it was in the
		///server's TPM, but the server never signed with it and Update Setup said it was not on the update server. The key row records
		///GetThisComputerName (Environment.MachineName), the name every check compares with.</summary>
		[TestMethod]
		public void ReleaseKey_MadeOverRemoteDesktop_IsTheServersKey() {
			string serverName=ReleaseKeys.GetThisComputerName();
			Assert.AreEqual(Environment.MachineName,serverName);
			string clientName="RDP-CLIENT-"+Guid.NewGuid().ToString("N").Substring(0,6);//ODEnvironment.MachineName in a remote session
			ReleasePublishSigner releasePublishSigner=new ReleasePublishSigner();//the default FuncIsThisComputer
			//The key row as Create Release Key now writes it, over Remote Desktop or at the console: this computer holds it and signs.
			ReleaseKeyRow releaseKeyRow=NewKeyRow(serverName);
			Assert.AreEqual(ReleaseSigningPlan.ThisComputer,ReleaseKeys.GetSigningPlan(releaseKeyRow,releasePublishSigner.FuncIsThisComputer));
			Assert.AreEqual("",ReleaseKeys.GetUnsignedWarning(releaseKeyRow,releasePublishSigner.FuncIsThisComputer));
			Assert.IsFalse(ReleaseKeys.DescribeKeyForSetup(releaseKeyRow,serverName,releasePublishSigner.FuncIsThisComputer,null)
				.Contains("which is not the update server"));
			//A row written by v0.4 over Remote Desktop names the client: it is not this computer's key and is not recognized; Update Setup warns,
			//and Replace Release Key on the server writes the server's name.
			ReleaseKeyRow releaseKeyRowClient=NewKeyRow(clientName);
			Assert.AreEqual(ReleaseSigningPlan.OtherComputer,ReleaseKeys.GetSigningPlan(releaseKeyRowClient,releasePublishSigner.FuncIsThisComputer));
			StringAssert.Contains(ReleaseKeys.DescribeKeyForSetup(releaseKeyRowClient,serverName,releasePublishSigner.FuncIsThisComputer,(x,y) => false),
				"on "+clientName+", which is not the update server");
		}
	}
}
