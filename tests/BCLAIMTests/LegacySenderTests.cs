// LEGACY-SEND, slice LS-4 (docs/specs/legacy-claims-sending.md, sections 6.2 to 6.4 and 14): a send at a practice whose claims the OpenPMS API keeps: what is asked before, what is said after, the
// note on this computer, and every stop in between: afterwards the claim is sent, not sent or not known, never offered for a send while it may have gone, and nothing is left that could still go. The
// API and the connection are stand-ins; no database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Eclaims;
using Shared.Tests;
using ApiException=OpenPmsDentalBusiness.Api.ApiException;
using ApiQuestion=OpenPmsDentalBusiness.Api.ApiQuestion;
using FinishLegacyClaimSendRequest=OpenPmsDentalBusiness.Api.FinishLegacyClaimSendRequest;
using ProblemMayBeWithPayerItem=OpenPmsDentalBusiness.Api.ProblemMayBeWithPayerItem;

namespace BCLAIMTests {
	[TestClass]
	public class LegacySenderTests {
		private const string API="api.example.com:8443";
		private const string COMPUTER="WORKSTATION-1";
		private const long USER=7;
		private const long CLAIM=501;
		private LegacySendKit _kit=null!;
		private ClockForTests _clock=null!;
		private FakeLegacySendApi _api=null!;
		private readonly List<string> _listShown=new List<string>();
		private string JournalPath => Path.Combine(_kit.Folder,"ClaimSends");

		[TestInitialize]
		public void TestInitialize() {
			_kit=new LegacySendKit();
			_clock=new ClockForTests();
			_api=new FakeLegacySendApi(_clock) { UserNum=USER };
			_listShown.Clear();
			ClaimsNextInsurance.FuncAskProgram=x => throw new AssertFailedException("asked: "+x.Code);
		}

		[TestCleanup]
		public void TestCleanup() {
			ClaimsNextInsurance.FuncAskProgram=null;
			ClaimsNextInsurance.ActionPrintProgram=null;
			ClaimsNextInsurance.ActionSendProgram=null;
			_kit?.Dispose();
		}

		#region The stand-ins
		///<summary>A connection: its file, and what the receiver got. ActionAt sees each point of it and may stop the program there.</summary>
		private sealed class StandInBatch:ILegacyBatch {
			private readonly LegacySendKit _kit;
			private readonly EclaimsCommBridge _eclaimsCommBridge;
			public Action<string>? ActionAt;
			public Func<ClaimLaunchResult> FuncResult=() => ClaimLaunchResult.Sent(ClaimHandedOver.Answered,textDone:"Upload successful.");
			public int CountReceived;
			public string Path_="";

			public StandInBatch(LegacySendKit legacySendKit,EclaimsCommBridge eclaimsCommBridge) {
				_kit=legacySendKit;
				_eclaimsCommBridge=eclaimsCommBridge;
			}

			public string MakeFile(int batchNum,ClaimLaunchReport claimLaunchReport,Action<string> actionMessage,out string error) {
				error="";
				ActionAt?.Invoke("make");
				Path_=Path.Combine(_kit.ExportPath,"claims"+batchNum+".txt");
				if(!claimLaunchReport.FuncBeforeFile!(Path_)) {
					return "";
				}
				ActionAt?.Invoke("noted");
				File.WriteAllText(Path_,"ISA*SYNTHETIC "+batchNum+"~",Encoding.ASCII);
				x837Controller.CopyToArchive(Path_,true);
				ActionAt?.Invoke("written");
				return "ISA*SYNTHETIC "+batchNum+"~";
			}

			public ClaimLaunchResult HandOver(int batchNum,string messageText,ClaimLaunchReport claimLaunchReport,Action<string> actionMessage) {
				ActionAt?.Invoke("hand-over");
				if(!LegacyBatchFiles.IsHandedOverByFile(_eclaimsCommBridge)) {
					CountReceived++;
				}
				ActionAt?.Invoke("received");
				return FuncResult();
			}

			///<summary>The vendor's program, for a connection that takes files: it takes whatever is there.</summary>
			public void TakeFiles() {
				foreach(string path in Directory.GetFiles(_kit.ExportPath)) {
					File.Delete(path);
					CountReceived++;
				}
			}
		}

		private LegacySendJournal MakeJournal(string api=API) {
			return new LegacySendJournal(JournalPath,api,_clock,x => { });
		}

		private StandInBatch MakeBatch(EclaimsCommBridge eclaimsCommBridge=EclaimsCommBridge.ClaimConnect) {
			return new StandInBatch(_kit,eclaimsCommBridge);
		}

		private bool Send(StandInBatch standInBatch,ClaimLaunchReport? claimLaunchReport=null,EclaimsCommBridge eclaimsCommBridge=EclaimsCommBridge.ClaimConnect,params long[] arrayClaimNums) {
			Clearinghouse clearinghouse=_kit.NewClearinghouse(eclaimsCommBridge);
			clearinghouse.HqClearinghouseNum=3;
			List<ClaimSendQueueItem> listItems=(arrayClaimNums.Length==0 ? new[] { CLAIM } : arrayClaimNums)
				.Select(x => new ClaimSendQueueItem { ClaimNum=x,ClaimStatus="W",PatName="Sample, Pat",Carrier="Synthetic Dental",DateService=new DateTime(2026,12,1) }).ToList();
			bool isSent=new LegacySender(_api,MakeJournal(),standInBatch,_clock,clearinghouse,listItems,claimLaunchReport??new ClaimLaunchReport(),_listShown.Add,COMPUTER,_api.UserNum).Run();
			Assert.IsTrue(listItems.All(x => x.ClaimStatus==(isSent ? "S" : "W")));
			return isSent;
		}

		///<summary>The program starts again on this computer, for the user.</summary>
		private int Recover(long userNum=USER,bool? isDelivered=null) {
			_api.UserNum=userNum;
			_api.ActionBefore=null;
			_api.ActionAfter=null;
			return new LegacySendRecovery(_api,MakeJournal(),_clock,userNum,(claimNum,dateTimeSince) => isDelivered).Run();
		}

		private List<string> GetNotes() {
			return LegacySendKit.GetNames(JournalPath);
		}

		private static void StopAt(StandInBatch standInBatch,string point) {
			standInBatch.ActionAt=x => {
				if(x==point) {
					throw new ProgramStopsException();
				}
			};
		}
		#endregion The stand-ins

		#region A send that nothing stops
		[TestMethod]
		public void Sent_AskedFirst_ToldAfter_AndTheNoteIsGone() {
			StandInBatch standInBatch=MakeBatch();
			standInBatch.ActionAt=x => Assert.AreEqual(1,_api.ListSends.Count,"Nothing is made, noted or handed over before the API began the send: "+x);
			standInBatch.FuncResult=() => ClaimLaunchResult.Sent(ClaimHandedOver.Answered,textDone:"Upload successful.",acknowledgment:"ISA*ACK~");
			ClaimLaunchReport claimLaunchReport=new ClaimLaunchReport { Context=LegacySendContext.EditClaim,IsResendReplacement=true };
			Assert.IsTrue(Send(standInBatch,claimLaunchReport));
			FakeLegacySendApi.Send send=_api.ListSends.Single();
			CollectionAssert.AreEqual(new[] { CLAIM },send.Request.ClaimNums);
			Assert.AreEqual((3L,"EditClaim",COMPUTER,true,true),(send.Request.ClearinghouseNum,send.Request.Context,send.Request.ComputerName,send.Request.IsResend,send.Request.AsReplacement));
			Assert.IsNull(send.Request.Answers);
			Assert.IsNull(send.Request.SendAnyway);
			FinishLegacyClaimSendRequest finish=send.ListFinishes.Single();
			Assert.AreEqual(("Sent","Answered","ISA*SYNTHETIC 41~","ISA*ACK~"),(finish.Result,finish.HandedOver,finish.MessageText,finish.Acknowledgment),"The batch has the API's number.");
			Assert.IsNull(finish.Reason);
			Assert.IsTrue(claimLaunchReport.IsLoggedByApi);
			Assert.IsFalse(claimLaunchReport.IsUnconfirmed);
			CollectionAssert.AreEqual(new[] { "Upload successful." },_listShown);
			Assert.AreEqual(0,GetNotes().Count);
			//Not a Resend, and the original again.
			Assert.IsTrue(Send(MakeBatch(),new ClaimLaunchReport(),arrayClaimNums:502));
			Assert.AreEqual(("SendClaims",(bool?)null,(bool?)null),(_api.ListSends[1].Request.Context,_api.ListSends[1].Request.IsResend,_api.ListSends[1].Request.AsReplacement));
			Assert.IsTrue(Send(MakeBatch(),new ClaimLaunchReport { IsResendReplacement=false },arrayClaimNums:502));
			Assert.AreEqual((true,(bool?)null),(_api.ListSends[2].Request.IsResend,_api.ListSends[2].Request.AsReplacement));
		}

		[TestMethod]
		public void NotSent_TheClaimIsAsItWas_AndNoFileStays() {
			StandInBatch standInBatch=MakeBatch();
			standInBatch.FuncResult=() => ClaimLaunchResult.NotSent("Synthetic refusal,\r\n  in two lines");
			ClaimLaunchReport claimLaunchReport=new ClaimLaunchReport();
			Assert.IsFalse(Send(standInBatch,claimLaunchReport));
			FinishLegacyClaimSendRequest finish=_api.ListSends.Single().ListFinishes.Single();
			Assert.AreEqual(("NotSent","Synthetic refusal, in two lines"),(finish.Result,finish.Reason));
			Assert.IsNull(finish.MessageText);
			Assert.IsNull(finish.HandedOver);
			Assert.IsFalse(claimLaunchReport.IsUnconfirmed);
			CollectionAssert.AreEqual(new[] { "Error sending.\r\nSynthetic refusal,\r\n  in two lines" },_listShown);
			Assert.IsFalse(File.Exists(standInBatch.Path_));
			Assert.AreEqual(0,GetNotes().Count);
			Assert.IsTrue(Send(MakeBatch()),"It may be sent again.");
		}

		[TestMethod]
		public void NotKnown_StaffAreToldWhatToDo_AndNobodySendsItAgain() {
			StandInBatch standInBatch=MakeBatch();
			standInBatch.FuncResult=() => ClaimLaunchResult.NotKnown("The operation has timed out.");
			ClaimLaunchReport claimLaunchReport=new ClaimLaunchReport();
			Assert.IsFalse(Send(standInBatch,claimLaunchReport));
			FinishLegacyClaimSendRequest finish=_api.ListSends.Single().ListFinishes.Single();
			Assert.AreEqual(("Unknown","The operation has timed out.","ISA*SYNTHETIC 41~"),(finish.Result,finish.Reason,finish.MessageText));
			Assert.IsTrue(claimLaunchReport.IsUnconfirmed);
			StringAssert.StartsWith(_listShown.Single(),"It is not known whether this claim was sent.\r\nThe operation has timed out.\r\n\r\nAsk the clearinghouse about batch 41, Synthetic clearinghouse.");
			StringAssert.Contains(_listShown.Single(),"A claim that is not listed there may still have arrived.");
			Assert.IsFalse(File.Exists(standInBatch.Path_));
			//The API refuses it now, whoever tries.
			StandInBatch standInBatchAgain=MakeBatch();
			claimLaunchReport=new ClaimLaunchReport();
			Assert.IsFalse(Send(standInBatchAgain,claimLaunchReport));
			Assert.IsTrue(claimLaunchReport.IsSentBefore,"\"Not sent\" alone would be wrong.");
			Assert.AreEqual(0,standInBatchAgain.CountReceived);
			Assert.AreEqual("",standInBatchAgain.Path_,"No file, no number.");
			Assert.AreEqual(41,_api.BatchNumLast);
			//Until a person said that the clearinghouse does not have it.
			_api.Settle(CLAIM,isSent:false);
			Assert.IsTrue(Send(MakeBatch()));
		}

		///<summary>Nothing left behind may go later: a file that the vendor's program would still find there makes the result not known.</summary>
		[TestMethod]
		public void AFileThatCannotBeRemoved_IsNotKnown_WhereAProgramTakesFiles() {
			foreach((EclaimsCommBridge eclaimsCommBridge,string result) in new[] { (EclaimsCommBridge.WebMD,"Unknown"),(EclaimsCommBridge.Lantek,"Unknown"),(EclaimsCommBridge.EDS,"NotSent") }) {
				StandInBatch standInBatch=MakeBatch(eclaimsCommBridge);
				FileStream? fileStream=null;
				standInBatch.ActionAt=x => {
					if(x=="hand-over") {
						fileStream=new FileStream(standInBatch.Path_,FileMode.Open,FileAccess.Read,FileShare.Read);
					}
				};
				standInBatch.FuncResult=() => ClaimLaunchResult.NotSent("did not start");
				ClaimLaunchReport claimLaunchReport=new ClaimLaunchReport();
				Assert.IsFalse(Send(standInBatch,claimLaunchReport,eclaimsCommBridge,600+(long)eclaimsCommBridge));
				fileStream!.Dispose();
				Assert.AreEqual(result,_api.ListSends.Last().Answer.State,eclaimsCommBridge.ToString());
				StringAssert.Contains(_listShown.Last(),"This file could not be removed. Delete it, so it is never sent: "+standInBatch.Path_);
			}
		}

		///<summary>A format with a file for each claim: only those whose file was taken may have gone.</summary>
		[TestMethod]
		public void SomeFilesTaken_IsToldByClaim() {
			StandInBatch standInBatch=MakeBatch(EclaimsCommBridge.Renaissance);
			ClaimLaunchReport claimLaunchReport=new ClaimLaunchReport();
			standInBatch.ActionAt=x => {
				if(x=="written") {
					claimLaunchReport.DictOutcomes[CLAIM]=ClaimSendOutcome.NotKnown;
					claimLaunchReport.DictOutcomes[502]=ClaimSendOutcome.NotSent;
				}
			};
			standInBatch.FuncResult=() => ClaimLaunchResult.NotKnown("no space");
			Assert.IsFalse(Send(standInBatch,claimLaunchReport,EclaimsCommBridge.Renaissance,CLAIM,502,503));
			CollectionAssert.AreEqual(new[] { "Unknown","NotSent","NotSent" },_api.ListSends.Single().Answer.Claims.Select(x => x.State).ToList());
		}

		///<summary>An error nobody expected while the file is made: the API is told that nothing went, and the error goes on to the window as before.</summary>
		[TestMethod]
		public void AnUnexpectedErrorInTheFile_IsNotSent_AndGoesOn_AndOneInTheHandOver_IsNotKnown() {
			StandInBatch standInBatch=MakeBatch();
			standInBatch.ActionAt=x => throw new InvalidOperationException("synthetic");
			Assert.ThrowsExactly<InvalidOperationException>(() => Send(standInBatch));
			Assert.AreEqual("NotSent",_api.ListSends.Single().Answer.State);
			standInBatch=MakeBatch();
			standInBatch.ActionAt=x => {
				if(x=="received") {
					throw new InvalidOperationException("synthetic");
				}
			};
			Assert.IsFalse(Send(standInBatch));
			Assert.AreEqual("Unknown",_api.ListSends.Last().Answer.State);
			Assert.AreEqual(0,GetNotes().Count);
		}
		#endregion A send that nothing stops

		#region What the API asks and refuses
		private static ApiException Question(string code,params string[] arrayChoices) {
			return WithQuestion(new ApiQuestion(code,"Synthetic question?",arrayChoices.Select(x => (x,x)).ToList(),new List<long> { 777 }));
		}

		private static ApiException WithQuestion(ApiQuestion apiQuestion) {
			ApiException apiException=FakeLegacySendApi.Refuse("beginLegacyClaimSend",409,"question");
			apiException.Question=apiQuestion;
			return apiException;
		}

		private void AskOnce(ApiException apiException) {
			_api.ActionBefore=x => {
				if(x=="beginLegacyClaimSend") {
					_api.ActionBefore=null;
					throw apiException;
				}
			};
		}

		[TestMethod]
		[DataRow("Print")]
		[DataRow("Send")]
		[DataRow("WaitingToSend")]
		public void TheNextInsurancesQuestion_IsAskedBefore_AndCarriedOutAfter(string answer) {
			List<string> listDone=new List<string>();
			ClaimsNextInsurance.FuncAskProgram=x => {
				listDone.Add("asked with "+_api.ListSends.Count+" begun");
				return answer;
			};
			ClaimsNextInsurance.ActionPrintProgram=x => listDone.Add("Print "+string.Join(",",x)+" "+_api.ListSends.Single().Answer.State);
			ClaimsNextInsurance.ActionSendProgram=x => listDone.Add("Send "+string.Join(",",x)+" "+_api.ListSends.Single().Answer.State);
			_api.ListNextInsuranceClaimNums=new List<long> { 778 };//the API says which it set waiting; the question's may have changed since
			AskOnce(Question("next_insurance_claims","WaitingToSend","Send","Print","DoNothing"));
			Assert.IsTrue(Send(MakeBatch()));
			Assert.AreEqual(answer,_api.ListSends.Single().Request.Answers!["next_insurance_claims"]);
			CollectionAssert.AreEqual(answer=="WaitingToSend" ? new[] { "asked with 0 begun" } : new[] { "asked with 0 begun",answer+" 778 Sent" },listDone);
		}

		[TestMethod]
		public void AQuestionCancelled_OrNobodyThere_NothingGoes() {
			foreach(ClaimLaunchReport claimLaunchReport in new[] { new ClaimLaunchReport(),new ClaimLaunchReport { IsNobodyAsked=true } }) {
				ClaimsNextInsurance.FuncAskProgram=x => claimLaunchReport.IsNobodyAsked ? throw new AssertFailedException("asked") : (string?)null;
				AskOnce(Question("next_insurance_claims","Send"));
				StandInBatch standInBatch=MakeBatch();
				Assert.IsFalse(Send(standInBatch,claimLaunchReport));
				Assert.AreEqual((0,0,0),(_api.ListSends.Count,standInBatch.CountReceived,GetNotes().Count));
				Assert.AreEqual(0,_listShown.Count);
			}
		}

		private static ApiException MayBeWithPayer() {
			ApiException apiException=FakeLegacySendApi.Refuse("beginLegacyClaimSend",409,"may_be_with_payer");
			apiException.MayBeWithPayer=new[] { new ProblemMayBeWithPayerItem { DeliveryNum=88,ClaimNum=CLAIM,ClaimIdentifier="SYN501" } };
			return apiException;
		}

		///<summary>From before the setting changed: the OpenPMS API's own delivery of the claim may be with the payer.</summary>
		[TestMethod]
		public void AClaimThatMayBeWithThePayer_GoesOnlyWhenAPersonSaysSo() {
			List<string> listAsked=new List<string>();
			ClaimLaunchReport claimLaunchReport=new ClaimLaunchReport { FuncAskWarning=x => {
				listAsked.Add(x);
				return false;
			} };
			AskOnce(MayBeWithPayer());
			Assert.IsFalse(Send(MakeBatch(),claimLaunchReport));
			StringAssert.Contains(listAsked.Single(),"Sample, Pat");
			CollectionAssert.AreEqual(new[] { CLAIM },claimLaunchReport.ListClaimNumsNotConfirmed);
			Assert.AreEqual((0,0),(_api.ListSends.Count,_listShown.Count),"Staff chose it: nothing to say.");
			//Yes: that delivery is named, and the clearinghouse's own question about it is answered with it.
			claimLaunchReport=new ClaimLaunchReport { FuncAskWarning=x => true };
			AskOnce(MayBeWithPayer());
			Assert.IsTrue(Send(MakeBatch(),claimLaunchReport));
			CollectionAssert.AreEqual(new[] { 88L },_api.ListSends.Single().Request.SendAnyway);
			CollectionAssert.AreEqual(new[] { CLAIM },claimLaunchReport.ListClaimNumsConfirmed);
			//Nobody is there: it is not sent, and "not taken" would be wrong.
			claimLaunchReport=new ClaimLaunchReport { IsNobodyAsked=true };
			AskOnce(MayBeWithPayer());
			Assert.IsFalse(Send(MakeBatch(),claimLaunchReport,arrayClaimNums:502));
			Assert.IsTrue(claimLaunchReport.IsSentBefore);
			Assert.AreEqual(1,_api.ListSends.Count);
			Assert.AreEqual(0,GetNotes().Count);
		}

		[TestMethod]
		public void ARefusal_IsShown_AndNothingLeaves() {
			foreach((int status,string code,bool isSentBefore) in new[] { (409,"claim_being_sent",true),(409,"already_sent",true),(409,"claim_seat_held",false),(422,"claims_invalid",false),
				(422,"canada_not_served",false),(409,"older_program_running",false),(404,"not_found",false) })
			{
				_listShown.Clear();
				AskOnce(FakeLegacySendApi.Refuse("beginLegacyClaimSend",status,code));
				StandInBatch standInBatch=MakeBatch();
				ClaimLaunchReport claimLaunchReport=new ClaimLaunchReport();
				Assert.IsFalse(Send(standInBatch,claimLaunchReport));
				StringAssert.Contains(_listShown.Single(),"Synthetic refusal: "+code);
				Assert.AreEqual(isSentBefore,claimLaunchReport.IsSentBefore,code);
				Assert.IsFalse(claimLaunchReport.IsUnconfirmed);
				Assert.AreEqual((0,"",0),(_api.ListSends.Count,standInBatch.Path_,GetNotes().Count),code);
			}
		}

		[TestMethod]
		public void TheApiAway_NothingLeaves() {
			AskOnce(FakeLegacySendApi.Away("beginLegacyClaimSend"));
			StandInBatch standInBatch=MakeBatch();
			Assert.IsFalse(Send(standInBatch));
			CollectionAssert.AreEqual(new[] { LegacySender.TextNotAnswering },_listShown);
			Assert.AreEqual(("",0),(standInBatch.Path_,GetNotes().Count));
		}

		///<summary>The API began the send and its answer was lost: nothing goes, and the send is ended from the note, so the claims can be sent again.</summary>
		[TestMethod]
		public void TheBeginsAnswerLost_NothingLeaves_AndTheSendIsEnded() {
			_api.ActionAfter=x => throw FakeLegacySendApi.Refuse(x,504,"gateway");
			StandInBatch standInBatch=MakeBatch();
			Assert.IsFalse(Send(standInBatch));
			CollectionAssert.AreEqual(new[] { LegacySender.TextBeginLost },_listShown);
			Assert.AreEqual(("Sending",0),(_api.ListSends.Single().Answer.State,standInBatch.CountReceived));
			Assert.AreEqual(1,Recover());
			Assert.AreEqual("NotSent",_api.ListSends.Single().Answer.State,"The same send, by its key.");
			Assert.AreEqual(0,GetNotes().Count);
			Assert.IsTrue(Send(MakeBatch()));
		}

		///<summary>A question about the folder stood open, or the computer slept: somebody may have settled the send meanwhile, and sent the claims again elsewhere.</summary>
		[TestMethod]
		public void TooLate_NothingIsHandedOver() {
			foreach((string point,EclaimsCommBridge eclaimsCommBridge) in new[] { ("make",EclaimsCommBridge.ClaimConnect),("written",EclaimsCommBridge.ClaimConnect),("make",EclaimsCommBridge.None) }) {
				_listShown.Clear();
				StandInBatch standInBatch=MakeBatch(eclaimsCommBridge);
				StandInBatch standInBatchElsewhere=MakeBatch();
				standInBatch.ActionAt=x => {
					if(x!=point) {
						return;
					}
					_clock.Advance(TimeSpan.FromMinutes(20));
					Assert.IsTrue(_api.IsOpen(CLAIM));
					_api.Settle(CLAIM,isSent:false);
					Assert.IsTrue(Send(standInBatchElsewhere));
					_listShown.Clear();
				};
				Assert.IsFalse(Send(standInBatch,eclaimsCommBridge:eclaimsCommBridge),point);
				Assert.AreEqual((0,1),(standInBatch.CountReceived,standInBatchElsewhere.CountReceived),"Once.");
				StringAssert.Contains(_listShown.Single(),LegacySender.TextTooLate);
				Assert.AreEqual(0,GetNotes().Count);
				CollectionAssert.AreEqual(new string[0],LegacySendKit.GetNames(_kit.ExportPath).Except(new[] { Path.GetFileName(standInBatchElsewhere.Path_) }).ToList());
				File.Delete(standInBatchElsewhere.Path_);
				_api=new FakeLegacySendApi(_clock) { UserNum=USER };
			}
		}
		#endregion What the API asks and refuses

		#region The result
		///<summary>The API away at the result: the claims went, staff read so, and the note tells the API later, with the text. They are not sent again.</summary>
		[TestMethod]
		[DataRow("Sent")]
		[DataRow("NotSent")]
		[DataRow("Unknown")]
		public void TheApiAwayAtTheResult_IsToldLater(string result) {
			StandInBatch standInBatch=MakeBatch();
			standInBatch.FuncResult=() => result=="Sent" ? ClaimLaunchResult.Sent(ClaimHandedOver.Answered) : result=="NotSent" ? ClaimLaunchResult.NotSent("refused") : ClaimLaunchResult.NotKnown("lost");
			_api.ActionBefore=x => {
				if(x=="finishLegacyClaimSend") {
					throw FakeLegacySendApi.Away(x);
				}
			};
			Assert.AreEqual(result=="Sent",Send(standInBatch));
			StringAssert.EndsWith(_listShown.Single(),result=="Sent" ? LegacySender.TextWentLater : result=="NotSent" ? LegacySender.TextNotSentLater : LegacySender.TextNotKnownLater);
			Assert.AreEqual(1,GetNotes().Count);
			//Still away: the note stays.
			Assert.AreEqual(0,new LegacySendRecovery(_api,MakeJournal(),_clock,USER,(claimNum,dateTimeSince) => null).Run());
			Assert.AreEqual(1,GetNotes().Count);
			Assert.AreEqual(1,Recover());
			Assert.AreEqual(result,_api.ListSends.Single().Answer.State);
			FinishLegacyClaimSendRequest finish=_api.ListSends.Single().ListFinishes.Single();
			Assert.AreEqual(result=="NotSent" ? null : "ISA*SYNTHETIC 41~",finish.MessageText,"From the copy the program keeps.");
			Assert.AreEqual(result=="Sent" ? "Answered" : null,finish.HandedOver);
			Assert.AreEqual(1,standInBatch.CountReceived);
			Assert.AreEqual(0,GetNotes().Count);
		}

		[TestMethod]
		public void AResultNeverFailsOverItsText() {
			_api.ActionBefore=x => {
				if(x=="finishLegacyClaimSend") {
					_api.ActionBefore=null;
					throw FakeLegacySendApi.Refuse(x,422,"message_too_large");
				}
			};
			Assert.IsTrue(Send(MakeBatch()));
			FinishLegacyClaimSendRequest finish=_api.ListSends.Single().ListFinishes.Single();
			Assert.AreEqual("Sent",finish.Result);
			Assert.IsNull(finish.MessageText);
			Assert.IsNull(LegacyFinish.GetText(new string('x',15*1024*1024+1)),"Not even asked with.");
			Assert.IsNotNull(LegacyFinish.GetText(new string('x',15*1024*1024)));
			Assert.AreEqual(255,LegacyFinish.GetReason(new string('x',400))!.Length);
			Assert.AreEqual(254,LegacyFinish.GetReason(new string('x',254)+"\U0001F9B7")!.Length,"No half of a character.");
			Assert.IsNull(LegacyFinish.GetReason(" \r\n"));
		}

		///<summary>The API does not know the send (its own records were put back from a backup, say): the claims went all the same, and that is what staff read.</summary>
		[TestMethod]
		public void AResultTheApiNeverTakes_IsNotToldForEver() {
			_api.ActionBefore=x => {
				if(x=="finishLegacyClaimSend") {
					throw FakeLegacySendApi.Refuse(x,404,"not_found");
				}
			};
			Assert.IsTrue(Send(MakeBatch()));
			StringAssert.Contains(_listShown.Single(),LegacySender.TextWentRefused);
			Assert.AreEqual(0,GetNotes().Count);
		}

		///<summary>An acknowledgment or a payment settled it as sent while the connection said something else: the API's word stands, and the claims are sent.</summary>
		[TestMethod]
		public void SettledOtherwise_TheClaimsAreSentAllTheSame() {
			StandInBatch standInBatch=MakeBatch();
			standInBatch.FuncResult=() => {
				_clock.Advance(TimeSpan.FromMinutes(16));
				_api.IsOpen(CLAIM);
				_api.Settle(CLAIM,isSent:true);
				return ClaimLaunchResult.NotKnown("lost");
			};
			ClaimLaunchReport claimLaunchReport=new ClaimLaunchReport();
			Assert.IsTrue(Send(standInBatch,claimLaunchReport));
			Assert.IsFalse(claimLaunchReport.IsUnconfirmed);
			Assert.AreEqual("Synthetic refusal: send_settled.",_listShown.Single());
			Assert.AreEqual(0,GetNotes().Count);
		}
		#endregion The result

		#region Every stop
		private static readonly string[] _arrayPoints={ "begin not asked","begin not answered","make","noted","written","hand-over","received","result not told","result not answered" };

		public static IEnumerable<object[]> GetStops() {
			foreach(string point in _arrayPoints) {
				foreach(EclaimsCommBridge eclaimsCommBridge in new[] { EclaimsCommBridge.ClaimConnect,EclaimsCommBridge.WebMD,EclaimsCommBridge.None }) {
					foreach(long userNum in new[] { USER,USER+1 }) {
						yield return new object[] { point,eclaimsCommBridge,userNum };
					}
				}
			}
		}

		private StandInBatch SendAndStop(string point,EclaimsCommBridge eclaimsCommBridge) {
			StandInBatch standInBatch=MakeBatch(eclaimsCommBridge);
			StopAt(standInBatch,point);
			_api.ActionBefore=x => {
				if(point==(x=="beginLegacyClaimSend" ? "begin not asked" : x=="finishLegacyClaimSend" ? "result not told" : "")) {
					throw new ProgramStopsException();
				}
			};
			_api.ActionAfter=x => {
				if(point==(x=="beginLegacyClaimSend" ? "begin not answered" : x=="finishLegacyClaimSend" ? "result not answered" : "")) {
					throw new ProgramStopsException();
				}
			};
			Assert.ThrowsExactly<ProgramStopsException>(() => Send(standInBatch,eclaimsCommBridge:eclaimsCommBridge));
			_api.ActionBefore=null;
			_api.ActionAfter=null;
			return standInBatch;
		}

		///<summary>What the API has after a stop and the program's next start: sent when the note says so, not known when the claims may have gone, else not sent.</summary>
		private static string GetStateExpected(string point,EclaimsCommBridge eclaimsCommBridge) {
			bool isByFile=LegacyBatchFiles.IsHandedOverByFile(eclaimsCommBridge);
			switch(point) {
				case "begin not asked":
				case "begin not answered":
				case "make":
					return "NotSent";
				case "noted":
				case "written":
					return isByFile ? "Unknown" : "NotSent";
				case "hand-over":
				case "received":
					return "Unknown";
				default:
					return "Sent";
			}
		}

		[TestMethod]
		[DynamicData(nameof(GetStops))]
		public void AStop_ThenTheProgramStartsAgain_TheClaimNeverGoesTwice(string point,EclaimsCommBridge eclaimsCommBridge,long userNum) {
			StandInBatch standInBatch=SendAndStop(point,eclaimsCommBridge);
			Assert.AreEqual(1,GetNotes().Count);
			Recover(userNum);
			Assert.AreEqual(0,GetNotes().Count,"Done with.");
			string state=GetStateExpected(point,eclaimsCommBridge);
			if(point=="begin not asked" && userNum!=USER) {
				Assert.AreEqual(0,_api.ListSends.Count,"Nothing was ever begun.");
			}
			else {
				Assert.AreEqual(state,_api.ListSends.Single().Answer.State);
			}
			if(state!="Sent") {
				CollectionAssert.AreEqual(new string[0],LegacySendKit.GetNames(_kit.ExportPath),"Nothing of a batch that did not go, or may not have, is left to go later.");
			}
			standInBatch.TakeFiles();//a client program that starts now takes what is there
			Assert.IsTrue(standInBatch.CountReceived==0 || state!="NotSent","Never \"not sent\" of what the receiver has.");
			//Staff send it again at once, and once more an hour later.
			for(int i=0;i<2;i++) {
				StandInBatch standInBatchAgain=MakeBatch();
				bool isSent=Send(standInBatchAgain);
				Assert.AreEqual(state=="NotSent" && i==0,isSent,"Only what did not go goes, and once.");
				Assert.AreEqual(isSent ? 1 : 0,standInBatchAgain.CountReceived);
				_clock.Advance(TimeSpan.FromHours(1));
			}
		}

		///<summary>The program goes on by itself only when the vendor's program took the file at the very moment it was written, too.</summary>
		[TestMethod]
		public void AStopAfterTheVendorsProgramTookTheFile_IsNotKnown() {
			StandInBatch standInBatch=MakeBatch(EclaimsCommBridge.None);
			standInBatch.ActionAt=x => {
				if(x=="written") {
					standInBatch.TakeFiles();
					throw new ProgramStopsException();
				}
			};
			Assert.ThrowsExactly<ProgramStopsException>(() => Send(standInBatch,eclaimsCommBridge:EclaimsCommBridge.None));
			Recover();
			Assert.AreEqual("Unknown",_api.ListSends.Single().Answer.State);
			Assert.AreEqual("ISA*SYNTHETIC 41~",_api.ListSends.Single().ListFinishes.Single().MessageText);
		}

		///<summary>The computer never comes back: time alone makes it not known, and the claim is not sent again from anywhere.</summary>
		[TestMethod]
		public void AStop_AndTheComputerNeverComesBack_NobodySendsItAgainUnasked() {
			foreach(string point in _arrayPoints.Skip(1)) {
				_api=new FakeLegacySendApi(_clock) { UserNum=USER };
				SendAndStop(point,EclaimsCommBridge.ClaimConnect);
				Directory.Delete(JournalPath,true);
				for(int i=0;i<2;i++) {
					StandInBatch standInBatchElsewhere=MakeBatch();
					Assert.IsFalse(Send(standInBatchElsewhere),point);
					Assert.AreEqual(0,standInBatchElsewhere.CountReceived);
					Assert.AreEqual(point=="result not answered" ? "Sent" : i==0 ? "Sending" : "Unknown",_api.ListSends.Single().Answer.State,point);
					_clock.Advance(TimeSpan.FromMinutes(16));
					_api.IsOpen(CLAIM);
				}
			}
		}

		///<summary>The OpenPMS API itself is the connection: it can say that it has the batch. That it finds none proves nothing.</summary>
		[TestMethod]
		public void AStopDuringTheHandOverToTheApi_IsLookedUp() {
			foreach((bool? isDelivered,string state) in new (bool?,string)[] { (true,"Sent"),(false,"Unknown"),(null,"Unknown") }) {
				_api=new FakeLegacySendApi(_clock) { UserNum=USER };
				SendAndStop("received",EclaimsCommBridge.OpenPmsApi);
				Recover(isDelivered:isDelivered);
				Assert.AreEqual(state,_api.ListSends.Single().Answer.State);
			}
		}

		///<summary>A stop during the recovery itself, at either side of each call: the next one finishes it.</summary>
		[TestMethod]
		public void AStopDuringTheRecovery_IsFinishedByTheNext() {
			foreach(string point in _arrayPoints) {
				foreach(bool isBefore in new[] { true,false }) {
					foreach(string operationId in new[] { "beginLegacyClaimSend","finishLegacyClaimSend" }) {
						_api=new FakeLegacySendApi(_clock) { UserNum=USER };
						SendAndStop(point,EclaimsCommBridge.ClaimConnect);
						void Stop(string x) {
							if(x==operationId) {
								throw new ProgramStopsException();
							}
						}
						_api.ActionBefore=isBefore ? Stop : (Action<string>?)null;
						_api.ActionAfter=isBefore ? null : (Action<string>)Stop;
						try {
							new LegacySendRecovery(_api,MakeJournal(),_clock,USER,(claimNum,dateTimeSince) => null).Run();
						}
						catch(ProgramStopsException) {
						}
						Recover();
						Assert.AreEqual(GetStateExpected(point,EclaimsCommBridge.ClaimConnect),_api.ListSends.Last().Answer.State,point+", "+operationId);
						Assert.IsTrue(_api.ListSends.All(x => x.Answer.State!="Sending"),"None is left being sent.");
						Assert.AreEqual(0,GetNotes().Count);
					}
				}
			}
		}
		#endregion Every stop

		#region The note
		[TestMethod]
		public void TheNote_HoldsNumbersTimesAndPathsOnly_AndIsHeldWhileTheSendRuns() {
			StandInBatch standInBatch=MakeBatch(EclaimsCommBridge.WebMD);
			standInBatch.ActionAt=x => {
				if(x=="received") {
					Assert.AreEqual(1,GetNotes().Count);
					Assert.AreEqual(0,MakeJournal().TakeLeft().Count,"Its send runs: another program on this computer leaves it alone.");
					Assert.AreEqual(0,Recover(),"So does the heartbeat of this one.");
					Assert.AreEqual("Sending",_api.ListSends.Single().Answer.State);
				}
			};
			standInBatch.FuncResult=() => throw new ProgramStopsException();
			Assert.ThrowsExactly<ProgramStopsException>(() => Send(standInBatch,eclaimsCommBridge:EclaimsCommBridge.WebMD));
			string text=File.ReadAllText(Directory.GetFiles(JournalPath).Single());
			Assert.AreEqual(4,text.Count(x => x=='\n'));
			foreach(string part in new[] { "Sample","Synthetic","ISA*","synlogin","synpass" }) {
				Assert.IsFalse(text.Contains(part,StringComparison.OrdinalIgnoreCase),part);
			}
			List<LegacySendNote> listLegacySendNotes=MakeJournal().TakeLeft();
			LegacySendEntry legacySendEntry=listLegacySendNotes.Single().Entry;
			listLegacySendNotes.ForEach(x => x.Dispose());
			Assert.AreEqual((LegacySendStep.HandingOver,1001L,EclaimsCommBridge.WebMD,USER,COMPUTER,API),(legacySendEntry.Step,legacySendEntry.LegacySendNum,legacySendEntry.CommBridge,
				legacySendEntry.UserNum,legacySendEntry.ComputerName,legacySendEntry.Api));
			CollectionAssert.AreEqual(new[] { standInBatch.Path_ },legacySendEntry.ListPaths);
			Assert.AreEqual(0,MakeJournal("other.example.com:8443").TakeLeft().Count,"Another practice's API is not told.");
			Assert.AreEqual(1,GetNotes().Count);
		}

		///<summary>The power failed while a line was written: it was about a step that was not taken.</summary>
		[TestMethod]
		public void ALineCutShort_DoesNotCount_AndWhatIsNoNoteIsLeftAlone() {
			SendAndStop("make",EclaimsCommBridge.ClaimConnect);
			string path=Directory.GetFiles(JournalPath).Single();
			File.AppendAllText(path,"{\"Step\":\"HandingOver\",\"At\":\"2026-12-");
			File.WriteAllText(Path.Combine(JournalPath,"other.send"),"not a note\n");
			File.WriteAllText(Path.Combine(JournalPath,"empty.send"),"");
			Assert.AreEqual(1,Recover());
			Assert.AreEqual("NotSent",_api.ListSends.Single().Answer.State);
			CollectionAssert.AreEqual(new[] { "other.send" },GetNotes());
		}

		[TestMethod]
		public void AnOldNote_Goes() {
			SendAndStop("received",EclaimsCommBridge.ClaimConnect);
			_clock.Advance(LegacySendRecovery.TimeSpanKept+TimeSpan.FromHours(1));
			int countCalls=_api.CountCalls;
			Assert.AreEqual(0,Recover());
			Assert.AreEqual((0,countCalls),(GetNotes().Count,_api.CountCalls));
		}

		///<summary>No note can be made (its folder is a file): the send goes on, for after a stop the API's own clock says that nobody knows.</summary>
		[TestMethod]
		public void NoNoteCanBeMade_TheSendGoesOn() {
			File.WriteAllText(JournalPath,"in the way");
			Assert.IsTrue(Send(MakeBatch()));
			Assert.AreEqual("Sent",_api.ListSends.Single().Answer.State);
			File.Delete(JournalPath);
		}

		///<summary>A note removes nothing but the program's own claim files, whatever it says.</summary>
		[TestMethod]
		public void OnlyClaimFilesAreRemoved() {
			foreach((string name,bool isOwn) in new[] { ("claims41.txt",true),("ecs.txt",true),("C041C001.rss",true),("claims.txt",false),("claims41.txt.bak",false),("letter.docx",false),("C041.rss",false) }) {
				string path=Path.Combine(_kit.ExportPath,name);
				File.WriteAllText(path,"x");
				Assert.AreEqual(isOwn,LegacyBatchFiles.IsOwnFile(path),name);
				Assert.IsTrue(LegacyBatchFiles.Remove(EclaimsCommBridge.None,new[] { path }));
				Assert.AreEqual(!isOwn,File.Exists(path),name);
			}
		}
		#endregion The note
	}
}
