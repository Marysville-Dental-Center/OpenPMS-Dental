// A claim to Canada's claim networks at a practice whose claims the OpenPMS API keeps (docs/specs/canada-claims-program.md, C5): the API is asked first and told afterwards, the program writes nothing, and
// wherever something stops, nothing goes twice and no answer is lost. The API is in memory and the CDA service is the test's own. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Eclaims;
using Shared.Tests;
using Claim=OpenPmsDentalBusiness.Claim;

namespace BCLAIMTests {
	[TestClass]
	public class CanadaSendTests {
		private CanadaKit _kit=null!;
		private FakeLegacySendApi _api=null!;
		private ClockForTests _clock=null!;
		private bool _isApiKeeping;
		private readonly List<string> _listShown=new List<string>();
		private ClaimLaunchReport _claimLaunchReport=null!;

		[TestInitialize]
		public void TestInitialize() {
			BClaimDb.Begin();
			_kit=new CanadaKit();
			_isApiKeeping=false;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Claims && _isApiKeeping;
			ApiClaims.FuncIsSendingTheApisOverride=() => true;//the setting is off: to Canada's networks the program sends all the same
			ApiClaims.FuncIsCanadaServedOverride=() => true;
			_clock=new ClockForTests();
			_api=new FakeLegacySendApi(_clock) { UserNum=Security.CurUser.UserNum,IsCanada=true };
			LegacySender.FuncMakeApiForTests=() => _api;
			LegacySender.FuncMakeJournalForTests=NewJournal;
			_listShown.Clear();
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiClaims.FuncIsSendingTheApisOverride=null;
			ApiClaims.FuncIsCanadaServedOverride=null;
			LegacySender.FuncMakeApiForTests=null;
			LegacySender.FuncMakeJournalForTests=null;
			_kit?.Dispose();
		}

		private LegacySendJournal NewJournal() {
			return new LegacySendJournal(Path.Combine(_kit.Kit.Folder,"ClaimSends"),"api.example.com:8443",TimeProvider.System,x => { }) { ActionWriting=_actionWriting };
		}

		private Action<LegacySendStep>? _actionWriting;

		///<summary>What staff read at the next heartbeat, or before the next send.</summary>
		private string ShowLeft() {
			List<string> listShown=new List<string>();
			LegacySendRecovery.ShowLeft(NewJournal(),listShown.Add);
			return string.Join("|",listShown);
		}

		private static string GetWritten() {
			return string.Join(" ",new[] { "claim","claimproc","etrans","etransmessagetext","securitylog" }.Select(x => x+"="+DataCore.GetTable("CHECKSUM TABLE "+x).Rows[0][1]));
		}

		private CanadianSendResult Send(Claim claim) {
			_claimLaunchReport=new ClaimLaunchReport { Context=LegacySendContext.EditClaim };
			ClaimSendQueueItem claimSendQueueItem=Claims.GetQueueList(claim.ClaimNum,0,0).Single();
			string written=GetWritten();
			_isApiKeeping=true;
			try {
				return CanadianSender.Send(_kit.ClearinghouseClin,claimSendQueueItem,_claimLaunchReport,_listShown.Add);
			}
			finally {
				_isApiKeeping=false;
				Assert.AreEqual(written,GetWritten(),"The OpenPMS API is the one writer.");
			}
		}

		///<summary>What the program does by itself with the heartbeat.</summary>
		private void Recover() {
			LegacySendRecovery.RunLeft(_api,NewJournal());
		}

		private FinishLegacyClaimSendRequest LastFinish => _api.ListSends.Last().ListFinishes.Last();

		private int CountNotes() {
			return Directory.GetFiles(Path.Combine(_kit.Kit.Folder,"ClaimSends")).Length;
		}

		[TestMethod]
		public void AClaim_GoesWithTheApisNumbers_AndItsAnswerIsTold() {
			CanadaScenario scenario=CanadaScenario.New();
			Claim claim=scenario.NewClaim();
			CanadianSendResult canadianSendResult=null!;
			_kit.WithService(x => CanadaKit.Eob(x,scenario.Carrier1.ElectID,96550,new[] { 51232,10000,4500 }),() => canadianSendResult=Send(claim));
			Assert.IsTrue(canadianSendResult.IsSent,string.Join("|",_listShown));
			string message=_kit.ListMessages.Single();
			Assert.AreEqual(FakeLegacySendApi.SequenceNumberFirst.ToString("000000"),message.Substring(12,6));
			FinishLegacyClaimSendRequest finishLegacyClaimSendRequest=LastFinish;
			Assert.AreEqual(("Sent","Answered",message),(finishLegacyClaimSendRequest.Result,finishLegacyClaimSendRequest.HandedOver,finishLegacyClaimSendRequest.MessageText));
			Assert.AreEqual(CanadaKit.Eob(message,scenario.Carrier1.ElectID,96550,new[] { 51232,10000,4500 }).Substring(8),finishLegacyClaimSendRequest.ResponseText,"Whole, without what the service wrote before it.");
			Assert.AreEqual(512.32m,finishLegacyClaimSendRequest.CanadianAnswer!.Message.Eob!.Lines[0].Benefit);
			Assert.AreEqual(finishLegacyClaimSendRequest.ResponseText,canadianSendResult.ResponseText);
			Assert.AreEqual(claim.ClaimNum,canadianSendResult.Etrans_!.ClaimNum);
			Assert.AreEqual(("EditClaim",null,null),(_api.ListSends.Single().Request.Context,_api.ListSends.Single().Request.WithFiles,_api.ListSends.Single().Request.WithSignIn));
			Assert.AreEqual(0,CountNotes());
			Assert.AreEqual(0,Directory.GetFiles(_kit.Kit.ExportPath).Length);
		}

		///<summary>Bug 22: what cannot be sent leaves nothing behind, and takes no number.</summary>
		[TestMethod]
		public void AClaimThatCannotBeSent_IsNotEvenAsked() {
			CanadaScenario scenario=CanadaScenario.New();
			Claim claim=scenario.NewClaim("PreAuth");
			Carrier carrierOld=scenario.Carrier1.Copy();
			scenario.Carrier1.CanadianSupportedTypes=CanSupTransTypes.None;
			Carriers.Update(scenario.Carrier1,carrierOld);
			Carriers.RefreshCache();
			StringAssert.Contains(Assert.ThrowsExactly<ApplicationException>(() => Send(claim)).Message,"does not accept electronic Pre Authorizations");
			_kit.ClearinghouseClin.ISA08="";
			Assert.IsFalse(Send(claim).IsSent);
			Assert.AreEqual(CdaCertification.TextNoSoftwareNumber,_listShown.Single());
			ApiClaims.FuncIsCanadaServedOverride=() => false;
			Assert.IsFalse(Send(claim).IsSent);
			Assert.AreEqual(ClaimsLegacySetting.TextCanadaNotSent,_listShown.Last());
			ApiClaims.FuncIsCanadaServedOverride=() => true;
			_kit.ClearinghouseClin.ISA08=CanadaKit.SOFTWARE_NUMBER;
			CanadaKit.SetRegion("en-US");
			Assert.IsFalse(Send(claim).IsSent);
			Assert.AreEqual(ClaimsLegacySetting.TextCanadaRegion,_listShown.Last());
			Assert.IsTrue(ClaimsLegacySetting.IsRegionMixed("en-CA","en-US") && ClaimsLegacySetting.IsRegionMixed("en-US","fr-CA"));
			Assert.IsFalse(ClaimsLegacySetting.IsRegionMixed("en-CA","fr-CA") || ClaimsLegacySetting.IsRegionMixed("en-US","de-DE"));
			Assert.AreEqual(0,_api.ListSends.Count);
		}

		[TestMethod]
		public void ARefusalOfTheService_IsNotSent_AndOneThatNobodyCanRead_IsNotKnown() {
			CanadaScenario scenario=CanadaScenario.New();
			Claim claim=scenario.NewClaim();
			_kit.WithService(x => CanadaKit.Refusal,() => Assert.IsFalse(Send(claim).IsSent));
			Assert.AreEqual("NotSent",LastFinish.Result);
			Assert.IsFalse(_claimLaunchReport.IsUnconfirmed);
			string broken="";
			_kit.WithService(x => broken=CanadaKit.Eob(x,scenario.Carrier1.ElectID,3000,new[] { 1000,1000,1000 }).Replace("080001000","08000x000"),() => Assert.IsFalse(Send(claim).IsSent));
			Assert.AreEqual(("Unknown",broken.Substring(8)),(LastFinish.Result,LastFinish.ResponseText),"A person reads it: it may be a payment.");
			Assert.IsNull(LastFinish.CanadianAnswer);
			Assert.IsTrue(_claimLaunchReport.IsUnconfirmed);
			Assert.AreEqual(0,CountNotes(),"The API has its text.");
		}

		///<summary>Bug 48.</summary>
		[TestMethod]
		public void WithoutAnAnswerInTime_NobodyKnows_UntilItComes() {
			CanadaScenario scenario=CanadaScenario.New();
			Claim claim=scenario.NewClaim();
			Canadian.TimeSpanWaitForAnswer=TimeSpan.FromMilliseconds(300);
			_kit.WithService(x => null,() => Assert.IsFalse(Send(claim).IsSent));
			Assert.AreEqual("Unknown",LastFinish.Result);
			StringAssert.Contains(_listShown.Last(),"If the answer still comes, Open PMS records it by itself.");
			Recover();
			Recover();
			Assert.AreEqual(1,_api.ListSends.Single().ListFinishes.Count,"The API knows that nobody knows.");
			Assert.AreEqual(1,CountNotes());
			string message=_kit.ListMessages.Single();
			_kit.WriteAnswer("."+message.Substring(15,3),CanadaKit.ClaimAck(message,scenario.Carrier1.ElectID));
			Recover();
			Assert.AreEqual(("Sent",message,"A"),(LastFinish.Result,LastFinish.MessageText,LastFinish.CanadianAnswer!.Message.AckCode));
			Assert.AreEqual(0,CountNotes());
			Assert.AreEqual(0,Directory.GetFiles(_kit.Kit.ExportPath).Length);
		}

		///<summary>Bug 49: the carrier's answer came, and the API is away, or the program stops, before it is told.</summary>
		[TestMethod]
		public void AnAnswer_IsToldOnceTheApiIsBack_AndOnlyOnce() {
			foreach(bool isStop in new[] { false,true }) {
				CanadaScenario scenario=CanadaScenario.New();
				Claim claim=scenario.NewClaim();
				string answer="";
				_api.ActionBefore=x => {
					if(x=="finishLegacyClaimSend") {
						throw isStop ? (Exception)new ProgramStopsException() : FakeLegacySendApi.Away(x);
					}
				};
				_kit.WithService(x => answer=CanadaKit.Eob(x,scenario.Carrier1.ElectID,3000,new[] { 1000,1000,1000 }),() => {
					if(isStop) {
						Assert.ThrowsExactly<ProgramStopsException>(() => Send(claim));
					}
					else {
						CanadianSendResult canadianSendResult=Send(claim);
						Assert.IsTrue(canadianSendResult.IsSent);
						Assert.IsNull(canadianSendResult.Outcome);
						StringAssert.Contains(_listShown.Last(),"Open PMS will record it when the OpenPMS API is back.");
					}
				});
				Assert.AreEqual(1,CountNotes());
				_api.ActionBefore=null;
				Recover();
				Recover();
				Assert.AreEqual(1,_api.ListSends.Last().ListFinishes.Count);
				Assert.AreEqual(("Sent",answer.Substring(8)),(LastFinish.Result,LastFinish.ResponseText));
				Assert.AreEqual(_kit.ListMessages.Last(),LastFinish.MessageText,"After a stop too.");
				Assert.AreEqual(0,CountNotes());
			}
		}

		///<summary>An answer whose fields the API does not take is told with its text alone, and never given up.</summary>
		[TestMethod]
		public void AnAnswerThatTheApiRefuses_IsNotLost() {
			CanadaScenario scenario=CanadaScenario.New();
			Claim claim=scenario.NewClaim();
			bool isEveryOneRefused=false;
			_api.ActionFinishing=x => {
				if(x.CanadianAnswer!=null || isEveryOneRefused) {
					throw FakeLegacySendApi.Refuse("finishLegacyClaimSend",400,"validation_failed");
				}
			};
			_kit.WithService(x => CanadaKit.ClaimAck(x,scenario.Carrier1.ElectID),() => Assert.IsFalse(Send(claim).IsSent,"At the API nobody knows, so the window does not say that it went."));
			Assert.IsTrue(_claimLaunchReport.IsUnconfirmed);
			StringAssert.Contains(_listShown.Last(),CanadianFinish.TextNotReadable);
			Assert.IsFalse(_listShown.Last().Contains("If the answer still comes"),"It has come.");
			Assert.AreEqual("Unknown",LastFinish.Result);
			Assert.AreNotEqual("",LastFinish.ResponseText??"");
			isEveryOneRefused=true;
			Claim claimNext=scenario.NewClaim();
			_kit.WithService(x => CanadaKit.ClaimAck(x,scenario.Carrier1.ElectID),() => Send(claimNext));
			Recover();
			Assert.AreEqual(1,CountNotes(),"It stays until the API takes it.");
			_api.ActionFinishing=null;
			Recover();
			Assert.AreEqual("Sent",LastFinish.Result);
			Assert.AreEqual(0,CountNotes());
		}

		///<summary>What a claim's answer asks of staff after a stop (rejected, wanted on paper) is an alert of the API's, and is not said a second time by the program.</summary>
		[TestMethod]
		public void AClaimsAnswerAfterAStop_IsToldToTheApi_WhichAlertsStaff() {
			foreach(string status in new[] { "R","M","A" }) {
				CanadaScenario scenario=CanadaScenario.New();
				Claim claim=scenario.NewClaim();
				_api.ActionBefore=x => {
					if(x=="finishLegacyClaimSend") {
						throw new ProgramStopsException();
					}
				};
				_kit.WithService(x => CanadaKit.ClaimAck(x,scenario.Carrier1.ElectID,status),() => Assert.ThrowsExactly<ProgramStopsException>(() => Send(claim)));
				_api.ActionBefore=null;
				Recover();
				Assert.AreEqual(("Sent",status),(LastFinish.Result,LastFinish.CanadianAnswer!.Message.AckCode));
				Assert.AreEqual("",ShowLeft());
				Recover();
				Assert.AreEqual((1,0),(_api.ListSends.Last().ListFinishes.Count,CountNotes()),"Told once.");
			}
		}

		private sealed class FollowUpWindow:ICanadianFollowUpWindow {
			public readonly List<string> ListDone=new List<string>();
			public bool IsPrinterBroken;
			public bool IsSecondSent=true;
			public string AckCodeSecond="A";

			private void Print(string what) {
				ListDone.Add("print "+what);
				if(IsPrinterBroken) {
					throw new InvalidOperationException("No printer.");
				}
			}

			public void PrintClaim(Claim claim) => Print("claim "+claim.ClaimNum);
			public void PrintAnswer(OpenPmsDentalBusiness.Etrans etrans,string text) => Print("answer "+etrans.ClaimNum);
			public void Show(string text) => ListDone.Add("show "+text.Split("\r\n")[0]);
			public void ShowProviderTransfer(Claim claim) => ListDone.Add("transfer "+claim.ClaimNum);

			public bool TryReadSecond(long claimNum,bool isToSend,out Claim? claim,out ClaimSendQueueItem? claimSendQueueItem) {
				claim=new Claim { ClaimNum=claimNum };
				claimSendQueueItem=isToSend ? new ClaimSendQueueItem { ClaimNum=claimNum } : null;
				return true;
			}

			public CanadianSendResult? TrySend(ClaimSendQueueItem claimSendQueueItem,out bool isUnconfirmed) {
				ListDone.Add("send "+claimSendQueueItem.ClaimNum);
				isUnconfirmed=false;
				return !IsSecondSent ? null : new CanadianSendResult { IsSent=true,AckCode=AckCodeSecond,ResponseText="",Etrans_=new OpenPmsDentalBusiness.Etrans { ClaimNum=claimSendQueueItem.ClaimNum },
					Outcome=new CanadianOutcome { Eob="None" } };
			}
		}

		///<summary>A printer that fails ended everything after a claim that went: the one to the second plan was neither sent nor printed, and nobody said so.</summary>
		[TestMethod]
		public void WhatFollowsAClaim_GoesOnWhenAPrintFails() {
			string Follow(FollowUpWindow followUpWindow,string next,string ackCode="A") {
				CanadianFollowUp.Run(followUpWindow,new Claim { ClaimNum=1 },new CanadianSendResult { IsSent=true,AckCode=ackCode,ResponseText="",Etrans_=new OpenPmsDentalBusiness.Etrans { ClaimNum=1 },
					Outcome=new CanadianOutcome { Eob="Posted",SecondClaim=new CanadianOutcomeSecondClaim { ClaimNum=2,Next=next } } });
				return string.Join("|",followUpWindow.ListDone);
			}
			Assert.AreEqual("print answer 1|transfer 1|send 2|print claim 2|print answer 2",Follow(new FollowUpWindow { AckCodeSecond="M" },"Send"));
			string notPrinted="|show "+CanadianFollowUp.TextNotPrinted;
			Assert.AreEqual("print claim 1"+notPrinted+"|print answer 1"+notPrinted+"|transfer 1|send 2|print answer 2"+notPrinted,Follow(new FollowUpWindow { IsPrinterBroken=true },"Send",ackCode:"M"));
			Assert.AreEqual("print answer 1"+notPrinted+"|transfer 1|print claim 2"+notPrinted,Follow(new FollowUpWindow { IsPrinterBroken=true },"Print"));
			StringAssert.EndsWith(Follow(new FollowUpWindow { IsSecondSent=false },"Send"),"|send 2|show "+CanadianFollowUp.TextSecondNotSent);
		}

		///<summary>The note could not take the answer, so its file stayed in the service's folder, with a patient's data, after the API had it.</summary>
		[TestMethod]
		public void OnceTheApiHasTheAnswer_NothingStaysInTheFolder() {
			_actionWriting=x => {
				if(x==LegacySendStep.Known) {
					throw new IOException("There is not enough space on the disk.");
				}
			};
			CanadaScenario scenario=CanadaScenario.New();
			Claim claim=scenario.NewClaim();
			_kit.WithService(x => CanadaKit.ClaimAck(x,scenario.Carrier1.ElectID),() => Assert.IsTrue(Send(claim).IsSent));
			Assert.AreEqual("Sent",LastFinish.Result);
			Assert.AreEqual((0,0),(Directory.GetFiles(_kit.Kit.ExportPath).Length,CountNotes()));
		}

		///<summary>The first carrier's answer is kept with the second one's inside it; a claim to the second plan repeats only the first one's own words.</summary>
		[TestMethod]
		public void TheFirstCarriersEob_GoesWithoutTheAnswerInsideIt() {
			CanadaScenario scenario=CanadaScenario.New(hasSecond:true);
			CanadaKit.NewEtransNumbers();
			Claim claim=scenario.NewClaim();
			_kit.WithService(x => CanadaKit.Eob(x,scenario.Carrier1.ElectID,30000,new[] { 10000,10000,10000 }),//the first plan pays all of it, so no second claim is made by itself
				() => Canadian.SendClaim(_kit.ClearinghouseClin,Claims.GetQueueList(claim.ClaimNum,0,0).Single(),false,true,null,null,null));
			OpenPmsDentalBusiness.Etrans etransAnswer=Etranss.GetEtrans(Etranss.GetHistoryOneClaim(claim.ClaimNum).First(x => x.AckEtransNum!=0).AckEtransNum);
			string own=EtransMessageTexts.GetMessageText(etransAnswer.EtransMessageTextNum);
			string embedded=CanadaKit.Eob(_kit.ListMessages.First(),scenario.Carrier2!.ElectID,3000,new[] { 1000,1000,1000 }).Substring(8);
			Etranss.SetMessage(etransAnswer.EtransNum,CanadaKit.Eob(_kit.ListMessages.First(),scenario.Carrier1.ElectID,30000,new[] { 10000,10000,10000 },embedded).Substring(8));
			Claim claimSecond=scenario.NewClaim("S");
			CanadianClaimData canadianClaimData=Canadian.LoadClaimData(Claims.GetQueueList(claimSecond.ClaimNum,0,0).Single(),_kit.ClearinghouseClin);
			Assert.AreEqual(own,canadianClaimData.PrimaryEob);
			Assert.AreEqual(own,CanadianAnswerReader.WithoutEmbedded(own),"One without another inside stays as it is.");
			Assert.AreEqual("No message",CanadianAnswerReader.WithoutEmbedded("No message"));
		}

		///<summary>A number with more digits than its field was cut, and named another message.</summary>
		[TestMethod]
		public void ANumberThatIsTooLongForItsField_IsNotSent() {
			CanadaScenario scenario=CanadaScenario.New();
			Claim claim=scenario.NewClaim();
			_api.SequenceNumberNext=1000000;
			_kit.WithService(x => CanadaKit.ClaimAck(x,scenario.Carrier1.ElectID),() => Assert.IsFalse(Send(claim).IsSent));
			Assert.AreEqual(("NotSent",0),(LastFinish.Result,_kit.ListMessages.Count));
		}

		[TestMethod]
		public void AStopWhileTheServiceHasTheMessage_SendsNothingAgain() {
			CanadaScenario scenario=CanadaScenario.New();
			Claim claim=scenario.NewClaim();
			_claimLaunchReport=new ClaimLaunchReport();
			_kit.WithService(x => null,() => {
				Canadian.TimeSpanWaitForAnswer=TimeSpan.FromMilliseconds(300);
				_api.ActionBefore=x => {
					if(x=="finishLegacyClaimSend") {
						throw new ProgramStopsException();
					}
				};
				Assert.ThrowsExactly<ProgramStopsException>(() => Send(claim));
			});
			_api.ActionBefore=null;
			Recover();
			Assert.AreEqual("Unknown",LastFinish.Result);
			Assert.AreEqual(1,_kit.ListMessages.Count);
			Assert.IsTrue(_api.IsOpen(claim.ClaimNum),"A person says what became of it.");
			_kit.WithService(x => CanadaKit.ClaimAck(x,scenario.Carrier1.ElectID),() => Assert.IsFalse(Send(claim).IsSent));
			Assert.AreEqual(1,_kit.ListMessages.Count,"Refused: it may have gone.");
		}

		///<summary>Bug 47: the second carrier's answer, inside the first's, is told whole, and its form is apart from the first one's.</summary>
		[TestMethod]
		public void AnAnswerInsideTheAnswer_IsToldWhole() {
			CanadaScenario scenario=CanadaScenario.New(hasSecond:true);
			Claim claim=scenario.NewClaim();
			string embedded="";
			_kit.WithService(x => {
				embedded=CanadaKit.Eob(x,scenario.Carrier2!.ElectID,3000,new[] { 1000,1000,1000 }).Substring(8);
				return CanadaKit.Eob(x,scenario.Carrier1.ElectID,3000,new[] { 1000,1000,1000 },embedded);
			},() => Assert.IsTrue(Send(claim).IsSent));
			Assert.IsTrue(LastFinish.ResponseText!.EndsWith(embedded,StringComparison.Ordinal));
			Assert.AreEqual(embedded,LastFinish.CanadianAnswer!.Embedded!.Text);
			Assert.AreEqual(CanadaKit.Eob(_kit.ListMessages.Single(),scenario.Carrier1.ElectID,3000,new[] { 1000,1000,1000 }).Substring(8),CanadianAnswerReader.WithoutEmbedded(LastFinish.ResponseText));
		}
	}
}
