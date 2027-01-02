// LEGACY-SEND, slice LS-0 (docs/port-notes/LEGACY-LS0.md): Canada's CDAnet. A claim whose answer is missing or cannot be read is neither sent nor simply
// not sent, and its message is taken back from the service's folder, so that it is not sent later; a rejected reversal is told. The CDA service is a
// thread of this test that answers the files in a folder of this run. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Eclaims;
using ApiRouting=OpenPmsDentalBusiness.Api.ApiRouting;//not the whole namespace: it has a Claim and an Etrans of its own

namespace BCLAIMTests {
	[TestClass]
	public class LegacySendCanadaTests {
		private LegacySendKit _kit=null!;
		private TimeSpan _timeSpanWaitOld;
		private Clearinghouse _clearinghouse=null!;

		[TestInitialize]
		public void TestInitialize() {
			BClaimDb.Begin();
			ApiRouting.FuncIsRoutedOverride=x => false;
			_kit=new LegacySendKit();
			_timeSpanWaitOld=Canadian.TimeSpanWaitForAnswer;
			Clearinghouse clearinghouse=_kit.NewClearinghouse(EclaimsCommBridge.ITRANS2);
			clearinghouse.Eformat=ElectronicClaimFormat.Canadian;
			clearinghouse.ISA08=CanadaKit.SOFTWARE_NUMBER;
			clearinghouse.ClientProgram=Path.Combine(_kit.Folder,"service.exe");
			Clearinghouses.Insert(clearinghouse);
			Clearinghouses.RefreshCache();
			_clearinghouse=Clearinghouses.OverrideFields(Clearinghouses.GetClearinghouse(clearinghouse.ClearinghouseNum),0);
			Thread.CurrentThread.CurrentCulture=new CultureInfo("en-CA");
		}

		[TestCleanup]
		public void TestCleanup() {
			Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");
			Canadian.TimeSpanWaitForAnswer=_timeSpanWaitOld;
			ApiRouting.FuncIsRoutedOverride=null;
			_kit?.Dispose();
		}

		#region The service
		///<summary>Runs action with a CDA service that answers each message with funcAnswer: what its output file holds.</summary>
		private void WithService(Func<string,string> funcAnswer,Action action) {
			using ManualResetEventSlim manualResetEventStop=new ManualResetEventSlim();
			Exception? exceptionService=null;
			Thread thread=new Thread(() => {
				try {
					while(!manualResetEventStop.Wait(20)) {
						foreach(string path in Directory.GetFiles(_kit.ExportPath,"input.*")) {
							string extension=Path.GetExtension(path);
							string answer=funcAnswer(File.ReadAllText(path,Encoding.GetEncoding(850)));
							File.Move(path,Path.Combine(_kit.ExportPath,"_nput"+extension));
							string pathTemp=Path.Combine(_kit.Folder,"answer"+extension);
							File.WriteAllText(pathTemp,answer,Encoding.GetEncoding(850));
							File.Move(pathTemp,Path.Combine(_kit.ExportPath,"output"+extension));
						}
					}
				}
				catch(Exception ex) {
					exceptionService=ex;
				}
			});
			thread.Start();
			try {
				action();
			}
			finally {
				manualResetEventStop.Set();
				thread.Join();
			}
			Assert.IsNull(exceptionService,exceptionService?.ToString());
		}

		///<summary>The start every answer has: the message's own prefix and number, version 04, the type, the carrier, no mailbox items.</summary>
		private static string MakeAnswerStart(string message,string type) {
			return "1,0,000,"+message.Substring(0,18)+"04"+type+"777777"+"00000"+"N"+"123456789"+"1234";
		}

		private static string MakeClaimAck(string message) {
			return MakeAnswerStart(message,"11")+"SYNREF00000001"+"A"+"00"+new string(' ',75)+"0012000"+"E"+"00"+"0000"+"01";
		}

		private static string MakeReversalAnswer(string message,string status) {
			return MakeAnswerStart(message,"12")+"000001"+"SYNREF00000001"+status+"00"+"Synthetic disposition".PadRight(75)+"0012000"+"00";
		}
		#endregion The service

		#region Synthetic data
		private static Claim InsertClaim() {
			CanadianNetwork canadianNetwork=new CanadianNetwork { Abbrev="SYN",Descript="Synthetic network",CanadianTransactionPrefix="SYNPREFIX   " };
			canadianNetwork.CanadianNetworkNum=CanadianNetworks.Insert(canadianNetwork);
			CanadianNetworks.RefreshCache();
			ClaimScenario scenario=ClaimScenario.Create();
			Carrier carrier=Carriers.GetCarrier(scenario.PlanDental.CarrierNum);
			Carrier carrierOld=carrier.Copy();
			carrier.IsCDA=true;
			carrier.ElectID="777777";
			carrier.CDAnetVersion="04";
			carrier.CanadianEncryptionMethod=1;
			carrier.CanadianNetworkNum=canadianNetwork.CanadianNetworkNum;
			carrier.CanadianSupportedTypes=CanSupTransTypes.ClaimReversal_02;
			Carriers.Update(carrier,carrierOld);
			Carriers.RefreshCache();
			Provider provider=Providers.GetProv(scenario.Patient_.PriProv).Copy();
			provider.IsCDAnet=true;
			provider.NationalProvID="123456789";
			provider.CanadianOfficeNum="1234";
			Providers.Update(provider);
			Providers.RefreshCache();
			Claim claim=BClaimDb.CreateClaim(scenario.Patient_,scenario.PlanDental,scenario.InsSubNumDental,"P",EnumClaimMedType.Dental,"W",scenario.Procedure_.ProcDate);
			BClaimDb.CreateClaimProc(scenario.Procedure_,scenario.PlanDental,scenario.InsSubNumDental,claim.ClaimNum,ClaimProcStatus.NotReceived);
			return claim;
		}

		private string Send(Claim claim) {
			try {
				Canadian.SendClaim(_clearinghouse,Claims.GetQueueList(claim.ClaimNum,0,0).Single(),false,true,null,null,null);
				return "";
			}
			catch(ApplicationException ex) {
				return ex.Message;
			}
		}

		private static Etrans GetRequest(long claimNum) {
			return Etranss.GetAllForOneClaim(claimNum).Where(x => x.Etype==EtransType.Claim_CA).OrderBy(x => x.EtransNum).Last();
		}
		#endregion Synthetic data

		///<summary>Bug 4: after 120 seconds without an answer the claim was "failed", and the service could still send the message when it came back.</summary>
		[TestMethod]
		public void NoAnswer_NobodyKnows_AndTheMessageIsTakenBack() {
			Canadian.TimeSpanWaitForAnswer=TimeSpan.FromMilliseconds(300);
			Claim claim=InsertClaim();
			string error=Send(claim);
			StringAssert.Contains(error,"It is not known whether this claim was sent.");
			StringAssert.Contains(error,"The message was removed, so it is not sent later.");
			StringAssert.EndsWith(error,"If it is not there: ask the carrier or the network before you send it again. Send Claims marks this claim with a warning.");
			Assert.AreEqual(0,Directory.GetFiles(_kit.ExportPath).Length,"A service that starts later finds nothing to send.");
			Assert.AreEqual("W",Claims.GetClaim(claim.ClaimNum).ClaimStatus);
			StringAssert.StartsWith(GetRequest(claim.ClaimNum).Note,UnconfirmedSends.NoteStart);
			StringAssert.StartsWith(Claims.GetQueueList(claim.ClaimNum,0,0).Single().Warnings,"May have been sent");
			//Sent again by a person who asked the carrier, and answered.
			Canadian.TimeSpanWaitForAnswer=TimeSpan.FromSeconds(30);
			WithService(MakeClaimAck,() => Assert.AreEqual("",Send(claim)));
			Assert.IsFalse((GetRequest(claim.ClaimNum).Note??"").StartsWith(UnconfirmedSends.NoteStart,StringComparison.Ordinal),"Answered: no doubt.");
			Claim claimDb=Claims.GetClaim(claim.ClaimNum);
			Assert.AreEqual("S",claimDb.ClaimStatus);
			Assert.AreEqual("SYNREF00000001",claimDb.CanadaTransRefNum);
			Assert.AreEqual(0,UnconfirmedSends.GetForClaims(new List<long> { claim.ClaimNum }).Count);
		}

		[TestMethod]
		public void AnswersThatSayNothing_AndOnesThatSayNo() {
			Canadian.TimeSpanWaitForAnswer=TimeSpan.FromSeconds(30);
			Claim claim=InsertClaim();
			WithService(x => "1,1042,000,",() => StringAssert.Contains(Send(claim),"It is not known whether this claim was sent."));//a time out
			StringAssert.StartsWith(GetRequest(claim.ClaimNum).Note,UnconfirmedSends.NoteStart);
			WithService(x => "1,0,000,"+x.Substring(0,18)+"04"+"99"+new string(' ',60),() => StringAssert.Contains(Send(claim),"It is not known"));//no message type
			WithService(x => "1,1013,000,",() => Assert.IsFalse(Send(claim).Contains("It is not known")));//no certificate: it never left
			Assert.AreEqual("failed",GetRequest(claim.ClaimNum).Note);
			Assert.AreEqual("W",Claims.GetClaim(claim.ClaimNum).ClaimStatus);
			foreach(string code in new[] { "1042","1043","1045","7098","7099","7504","UNKNOWN","" }) {
				Assert.IsTrue(Canadian.IsAnswerLost(code),code);
			}
			foreach(string code in new[] { "1013","1026","1033","1034","7403" }) {
				Assert.IsFalse(Canadian.IsAnswerLost(code),code);
			}
		}

		///<summary>Bug 18: the request's code was tested in place of the answer's, so a rejected reversal looked like a done one.</summary>
		[TestMethod]
		public void ARejectedReversal_IsTold() {
			Canadian.TimeSpanWaitForAnswer=TimeSpan.FromSeconds(30);
			Claim claim=InsertClaim();
			WithService(MakeClaimAck,() => Assert.AreEqual("",Send(claim)));
			Claim claimSent=Claims.GetClaim(claim.ClaimNum);
			InsPlan insPlan=InsPlans.RefreshOne(claimSent.PlanNum);
			InsSub insSub=InsSubs.GetOne(claimSent.InsSubNum);
			WithService(x => MakeReversalAnswer(x,"R"),() => {
				ApplicationException ex=Assert.ThrowsExactly<ApplicationException>(() => CanadianOutput.SendClaimReversal(_clearinghouse,claimSent,insPlan,insSub,true,null));
				StringAssert.Contains(ex.Message,"Reversal was rejected by clearinghouse.");
			});
			WithService(x => "1,0,000,"+x.Substring(0,18)+"04"+"12"+"777777",() => {
				//Shorter than any message: an error of the service, told before.
				Assert.ThrowsExactly<ApplicationException>(() => CanadianOutput.SendClaimReversal(_clearinghouse,claimSent,insPlan,insSub,true,null));
			});
			WithService(x => MakeReversalAnswer(x,"A"),() =>
				Assert.AreEqual("A",Etranss.GetEtrans(CanadianOutput.SendClaimReversal(_clearinghouse,claimSent,insPlan,insSub,true,null)).AckCode));
			StringAssert.Contains(CanadianOutput.GetReversalProblem("R",isAnswerRead:false),"not known whether the claim was reversed");
			Assert.AreEqual("",CanadianOutput.GetReversalProblem("A",isAnswerRead:true));
		}
	}
}
