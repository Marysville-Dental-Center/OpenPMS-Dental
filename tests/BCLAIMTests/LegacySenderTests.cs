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
using LegacyClaimFile=OpenPmsDentalBusiness.Api.LegacyClaimFile;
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
			LegacySender.FuncReadNamesForTests=x => {
				RecordNameBook recordNameBook=new RecordNameBook();
				foreach(long claimNum in x) {
					recordNameBook.Add(new RecordName(RecordKind.Claim,claimNum,"the claim of Sample, Pat "+claimNum,"",true));
				}
				return recordNameBook;
			};
			ClaimsNextInsurance.FuncAskProgram=x => throw new AssertFailedException("asked: "+x.Code);
		}

		[TestCleanup]
		public void TestCleanup() {
			ClaimsNextInsurance.FuncAskProgram=null;
			ClaimsNextInsurance.ActionPrintProgram=null;
			ClaimsNextInsurance.ActionSendProgram=null;
			LegacySender.FuncReadNamesForTests=null;
			LegacyRequests.FuncIsWithSignInForTests=null;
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
			public List<LegacyClaimFile>? ListFilesOfApi;

			public StandInBatch(LegacySendKit legacySendKit,EclaimsCommBridge eclaimsCommBridge) {
				_kit=legacySendKit;
				_eclaimsCommBridge=eclaimsCommBridge;
			}

			public Clearinghouse? ClearinghouseSignedIn;

			public void SignIn(Clearinghouse clearinghouseSignedIn) {
				ActionAt?.Invoke("sign-in");
				ClearinghouseSignedIn=clearinghouseSignedIn;
			}

			public string MakeFile(int batchNum,List<LegacyClaimFile>? listLegacyClaimFiles,ClaimLaunchReport claimLaunchReport,Action<string> actionMessage,out string error) {
				error="";
				ActionAt?.Invoke("make");
				ListFilesOfApi=listLegacyClaimFiles;
				Path_=Path.Combine(_kit.ExportPath,"claims"+batchNum+".txt");
				string text=listLegacyClaimFiles?[0].Text??"ISA*SYNTHETIC "+batchNum+"~";
				if(!claimLaunchReport.FuncBeforeFile!(Path_,Encoding.ASCII.GetBytes(text))) {
					return "";
				}
				ActionAt?.Invoke("noted");
				File.WriteAllText(Path_,text,Encoding.ASCII);
				x837Controller.CopyToArchive(Path_,true);
				ActionAt?.Invoke("written");
				return text;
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

		private Action<LegacySendStep>? _actionWriting;

		private LegacySendJournal MakeJournal(string api=API) {
			return new LegacySendJournal(JournalPath,api,_clock,x => { }) { ActionWriting=_actionWriting };
		}

		private StandInBatch MakeBatch(EclaimsCommBridge eclaimsCommBridge=EclaimsCommBridge.ClaimConnect) {
			return new StandInBatch(_kit,eclaimsCommBridge);
		}

		private bool Send(StandInBatch standInBatch,ClaimLaunchReport? claimLaunchReport=null,EclaimsCommBridge eclaimsCommBridge=EclaimsCommBridge.ClaimConnect,params long[] arrayClaimNums) {
			return Send(standInBatch,claimLaunchReport,eclaimsCommBridge,null,arrayClaimNums);
		}

		///<summary>formatWithFiles: the API makes the files, in this format; null: the program makes them.</summary>
		private bool Send(StandInBatch standInBatch,ClaimLaunchReport? claimLaunchReport,EclaimsCommBridge eclaimsCommBridge,ElectronicClaimFormat? formatWithFiles,params long[] arrayClaimNums) {
			Clearinghouse clearinghouse=_kit.NewClearinghouse(eclaimsCommBridge);
			clearinghouse.Eformat=formatWithFiles??clearinghouse.Eformat;
			clearinghouse.HqClearinghouseNum=3;
			List<ClaimSendQueueItem> listItems=(arrayClaimNums.Length==0 ? new[] { CLAIM } : arrayClaimNums)
				.Select(x => new ClaimSendQueueItem { ClaimNum=x,ClaimStatus="W",PatName="Sample, Pat",Carrier="Synthetic Dental",DateService=new DateTime(2026,12,1) }).ToList();
			bool isSent=new LegacySender(_api,MakeJournal(),standInBatch,_clock,clearinghouse,listItems,claimLaunchReport??new ClaimLaunchReport(),_listShown.Add,COMPUTER,_api.UserNum,formatWithFiles!=null).Run();
			Assert.IsTrue(listItems.All(x => x.ClaimStatus==(isSent ? "S" : "W")));
			return isSent;
		}

		///<summary>The program starts again on this computer, for the user.</summary>
		private int Recover(long userNum=USER,bool? isDelivered=null) {
			_api.UserNum=userNum;
			_api.ActionBefore=null;
			_api.ActionAfter=null;
			return new LegacySendRecovery(_api,MakeJournal(),_clock,userNum,x => new LegacyTakenBatch { IsTaken=isDelivered,Acknowledgment=isDelivered==true ? "ISA*ACK*FOUND~" : null }).Run();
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

		private static LegacyClaimFile File_(long? claimNum,string text="ISA*OF THE API~\r\n") {
			return new LegacyClaimFile { ClaimNum=claimNum,Text=text };
		}

		///<summary>READS-RD6, section 18: the API makes the files; the connection gets them as they came, and they are in no note on this computer.</summary>
		[TestMethod]
		public void TheFilesOfTheApi_GoOutAsTheyCame() {
			_api.FuncMakeFiles=x => new List<LegacyClaimFile> { File_(null) };
			StandInBatch standInBatch=MakeBatch();
			Assert.IsTrue(Send(standInBatch,null,EclaimsCommBridge.ClaimConnect,ElectronicClaimFormat.x837D_5010_dental,501,502));
			Assert.AreEqual((bool?)true,_api.ListSends.Single().Request.WithFiles);
			Assert.AreEqual("ISA*OF THE API~\r\n",standInBatch.ListFilesOfApi!.Single().Text);
			Assert.AreEqual("ISA*OF THE API~\r\n",_api.ListSends.Single().ListFinishes.Single().MessageText);
			//Without the feature the program makes them, and does not ask.
			standInBatch=MakeBatch();
			Assert.IsTrue(Send(standInBatch,arrayClaimNums:503));
			Assert.IsNull(_api.ListSends[1].Request.WithFiles);
			Assert.IsNull(standInBatch.ListFilesOfApi);
			//The program stops: its note says what was asked, for the same key, and has nothing of the files.
			standInBatch=MakeBatch();
			StopAt(standInBatch,"hand-over");
			Assert.ThrowsExactly<ProgramStopsException>(() => Send(standInBatch,null,EclaimsCommBridge.ClaimConnect,ElectronicClaimFormat.x837D_5010_dental,504));
			string note=File.ReadAllText(Path.Combine(JournalPath,GetNotes().Single()));
			StringAssert.Contains(note,"WithFiles");
			Assert.IsFalse(note.Contains("OF THE API"));
		}

		///<summary>The clearinghouse in memory does not know its Sender TIN then: a batch that the API made has its sender already, and one that the program makes still needs it.</summary>
		[TestMethod]
		public void ABatchOfTheApi_AsksForNoSender() {
			Clearinghouse clearinghouse=_kit.NewClearinghouse(EclaimsCommBridge.ClaimConnect);
			clearinghouse.Eformat=ElectronicClaimFormat.x837D_5010_dental;
			clearinghouse.IsClaimExportAllowed=false;//no file, only the text
			clearinghouse.SenderTIN="";
			clearinghouse.SetColumnsNotKnown(new[] { nameof(Clearinghouse.SenderTIN) });
			string Make(string? textMade) => x837Controller.SendBatch(clearinghouse,new List<ClaimSendQueueItem>(),41,EnumClaimMedType.Dental,true,new ClaimLaunchReport(),_listShown.Add,textMade);
			Assert.AreEqual("ISA*OF THE API~\r\n",Make("ISA*OF THE API~\r\n"));
			Assert.AreEqual(0,_listShown.Count);
			Assert.ThrowsExactly<ColumnNotKnownException>(() => Make(null));
		}

		///<summary>The sign-in comes with the begin, goes to the connection before the file is made, and is in no note. An answer without it: nothing is made or handed over.</summary>
		[TestMethod]
		public void TheSignInOfTheApi_GoesToTheConnection() {
			LegacyRequests.FuncIsWithSignInForTests=() => true;
			_api.FuncMakeFiles=x => new List<LegacyClaimFile> { File_(null) };
			_api.SignIn=LegacySignInTests.MakeSignIn();
			_api.Connection=LegacySignInTests.MakeConnection();
			_api.Connection.ExportPath=_kit.ExportPath;
			StandInBatch standInBatch=MakeBatch();
			string points="";
			standInBatch.ActionAt=x => points+=x+" ";
			Assert.IsTrue(Send(standInBatch,null,EclaimsCommBridge.ClaimConnect,ElectronicClaimFormat.x837D_5010_dental,501));
			StringAssert.StartsWith(points,"sign-in make ");
			Assert.AreEqual((bool?)true,_api.ListSends.Single().Request.WithSignIn);
			Assert.AreEqual(("sample-user","sample-word",3L),(standInBatch.ClearinghouseSignedIn!.LoginID,standInBatch.ClearinghouseSignedIn!.Password,standInBatch.ClearinghouseSignedIn!.HqClearinghouseNum));
			standInBatch=MakeBatch();
			StopAt(standInBatch,"hand-over");
			Assert.ThrowsExactly<ProgramStopsException>(() => Send(standInBatch,null,EclaimsCommBridge.ClaimConnect,ElectronicClaimFormat.x837D_5010_dental,504));
			Assert.IsFalse(File.ReadAllText(Path.Combine(JournalPath,GetNotes().Single())).Contains("sample-"));
			_api.SignIn=null;
			standInBatch=MakeBatch();
			Assert.IsFalse(Send(standInBatch,null,EclaimsCommBridge.ClaimConnect,ElectronicClaimFormat.x837D_5010_dental,505));
			Assert.AreEqual((0,(Clearinghouse?)null),(standInBatch.CountReceived,standInBatch.ClearinghouseSignedIn));
			Assert.AreEqual("NotSent",_api.ListSends.Last().ListFinishes.Single().Result);
			Assert.IsTrue(_listShown.Any(x => x.Contains(LegacyRequests.TextNoSignIn)));
		}

		///<summary>An answer without the files of every claim of the batch, or with another claim's: nothing is made or handed over, and the program does not make them itself.</summary>
		[TestMethod]
		public void WithoutAllItsFiles_NothingGoes() {
			foreach((ElectronicClaimFormat format,List<LegacyClaimFile>? listFiles) in new (ElectronicClaimFormat,List<LegacyClaimFile>?)[] {
				(ElectronicClaimFormat.x837D_5010_dental,null),(ElectronicClaimFormat.x837D_5010_dental,new List<LegacyClaimFile>()),
				(ElectronicClaimFormat.x837D_5010_dental,new List<LegacyClaimFile> { File_(null," ") }),(ElectronicClaimFormat.x837D_5010_dental,new List<LegacyClaimFile> { File_(null),File_(null) }),
				(ElectronicClaimFormat.x837D_5010_dental,new List<LegacyClaimFile> { File_(501) }),(ElectronicClaimFormat.Renaissance,new List<LegacyClaimFile> { File_(501) }),
				(ElectronicClaimFormat.Renaissance,new List<LegacyClaimFile> { File_(501),File_(502),File_(503) }),(ElectronicClaimFormat.Dutch,new List<LegacyClaimFile> { File_(null) }) })
			{
				_api.FuncMakeFiles=x => listFiles;
				_listShown.Clear();
				StandInBatch standInBatch=MakeBatch();
				standInBatch.ActionAt=x => Assert.Fail(format+": "+x);
				Assert.IsFalse(Send(standInBatch,null,EclaimsCommBridge.ClaimConnect,format,501,502));
				Assert.AreEqual("NotSent",_api.ListSends.Last().ListFinishes.Single().Result);
				CollectionAssert.AreEqual(new[] { "Error sending.\r\n"+LegacyClaimFiles.TextNotGiven },_listShown);
			}
			_api.FuncMakeFiles=x => new List<LegacyClaimFile> { File_(501),File_(501),File_(502) };//a claim may have several
			Assert.IsTrue(Send(MakeBatch(),null,EclaimsCommBridge.ClaimConnect,ElectronicClaimFormat.Renaissance,501,502));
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
			foreach((int status,string code,bool isSentBefore) in new[] { (409,"claim_being_sent",true),(409,"already_sent",true),(409,"claim_received",true),(409,"claim_not_waiting",false),(409,"claim_seat_held",false),(422,"claims_invalid",false),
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
				Assert.IsFalse(claimLaunchReport.IsBeingSent,"It may be one that nobody knows of whether it went out.");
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

		///<summary>The computer sleeps between two steps, by whichever clock goes on meanwhile; or somebody settles the send. The check stands directly before the hand-over: after the file is written, and for a
		///connection that takes files before each of them.</summary>
		[TestMethod]
		public void AfterASleep_NothingIsHandedOver_ThatIsNotStillBeingSent() {
			foreach((EclaimsCommBridge eclaimsCommBridge,string point) in new[] { (EclaimsCommBridge.ClaimConnect,"written"),(EclaimsCommBridge.None,"make") }) {
				foreach((int minutesWall,int minutesCounted) in new[] { (12,12),(12,0),(0,12),(-600,12) }) {
					AssertHandedOver(eclaimsCommBridge,point,() => _clock.Jump(TimeSpan.FromMinutes(minutesWall),TimeSpan.FromMinutes(minutesCounted)),false,"NotSent");
				}
				//A short sleep, within the time: read again first. It is still being sent; or somebody settled it; or the API does not answer.
				AssertHandedOver(eclaimsCommBridge,point,() => _clock.Advance(TimeSpan.FromMinutes(2)),true,"Sent");
				AssertHandedOver(eclaimsCommBridge,point,() => {
					_clock.Advance(TimeSpan.FromMinutes(2));
					_api.ListSends.Single().Answer.Claims.ForEach(x => x.State="NotSent");//by the same user on another window of this computer, say
				},false,"NotSent");
				AssertHandedOver(eclaimsCommBridge,point,() => {
					_clock.Advance(TimeSpan.FromMinutes(2));
					_api.ActionBefore=x => {
						if(x=="getLegacyClaimSend") {
							throw FakeLegacySendApi.Away(x);
						}
					};
				},false,"NotSent");
				//No sleep: not asked again.
				_api=new FakeLegacySendApi(_clock) { UserNum=USER,ActionBefore=x => Assert.AreNotEqual("getLegacyClaimSend",x) };
				Assert.IsTrue(Send(MakeBatch(eclaimsCommBridge),eclaimsCommBridge:eclaimsCommBridge));
			}
		}

		private void AssertHandedOver(EclaimsCommBridge eclaimsCommBridge,string point,Action actionMeanwhile,bool isHandedOver,string state) {
			_api=new FakeLegacySendApi(_clock) { UserNum=USER };
			_listShown.Clear();
			StandInBatch standInBatch=MakeBatch(eclaimsCommBridge);
			bool isHandOver=false;
			standInBatch.ActionAt=x => {
				if(x==point) {
					actionMeanwhile();
				}
				isHandOver|=x=="hand-over";
			};
			Assert.AreEqual(isHandedOver,Send(standInBatch,eclaimsCommBridge:eclaimsCommBridge));
			Assert.AreEqual((isHandedOver,isHandedOver,state),(isHandOver,File.Exists(standInBatch.Path_),_api.ListSends.Single().Answer.State));
			File.Delete(standInBatch.Path_);
			_api.ActionBefore=null;
		}

		///<summary>The OpenPMS API as the connection: somebody settled the send, so its clearinghouse took nothing. Their word stands: nothing is told over it.</summary>
		[TestMethod]
		public void ABatchWhoseSendWasSettled_ShowsWhatSomebodySaid() {
			foreach(bool isSaidSent in new[] { true,false }) {
				_api=new FakeLegacySendApi(_clock) { UserNum=USER };
				_listShown.Clear();
				StandInBatch standInBatch=MakeBatch(EclaimsCommBridge.OpenPmsApi);
				standInBatch.FuncResult=() => {
					_clock.Advance(TimeSpan.FromMinutes(16));
					_api.IsOpen(CLAIM);
					_api.Settle(CLAIM,isSaidSent);
					return ClaimLaunchResult.Settled(1001,"Synthetic refusal");
				};
				Assert.AreEqual(isSaidSent,Send(standInBatch,eclaimsCommBridge:EclaimsCommBridge.OpenPmsApi));
				Assert.AreEqual(isSaidSent ? LegacySender.TextSettledSent : LegacySender.TextSettledNotSent,_listShown.Single());
				Assert.AreEqual((0,0),(_api.ListSends.Single().ListFinishes.Count,GetNotes().Count));
			}
			//What was said cannot be read: no word of either.
			_api=new FakeLegacySendApi(_clock) { UserNum=USER,ActionBefore=x => {
				if(x=="getLegacyClaimSend") {
					throw FakeLegacySendApi.Away(x);
				}
			} };
			_listShown.Clear();
			StandInBatch standInBatchNotRead=MakeBatch(EclaimsCommBridge.OpenPmsApi);
			standInBatchNotRead.FuncResult=() => ClaimLaunchResult.Settled(1001,"Synthetic refusal");
			Assert.IsFalse(Send(standInBatchNotRead,eclaimsCommBridge:EclaimsCommBridge.OpenPmsApi));
			Assert.AreEqual((LegacySender.TextSettledNotRead,0,0),(_listShown.Single(),_api.ListSends.Single().ListFinishes.Count,GetNotes().Count));
		}

		///<summary>The API is busy: nothing was written, so it is asked again. In the end nothing goes, and the note of a begin does not say that there was none.</summary>
		[TestMethod]
		public void ABusyApi_IsAskedAgain() {
			int countBusy=2;
			void Busy(string x) {
				if((x=="beginLegacyClaimSend" || x=="finishLegacyClaimSend") && countBusy-->0) {
					throw FakeLegacySendApi.Refuse(x,409,"record_busy");
				}
			}
			_api.ActionBefore=Busy;
			Assert.IsTrue(Send(MakeBatch()));
			StandInBatch standInBatch=MakeBatch();
			standInBatch.ActionAt=x => countBusy=2;//at the result
			Assert.IsTrue(Send(standInBatch,arrayClaimNums:502));
			Assert.IsTrue(_api.ListSends.All(x => x.Answer.State=="Sent"));
			_listShown.Clear();
			countBusy=1000;
			Assert.IsFalse(Send(MakeBatch(),arrayClaimNums:503));
			Assert.AreEqual((LegacySender.TextBusy,0),(_listShown.Single(),GetNotes().Count));
			//After a stop the busy API has not said that the key began nothing.
			countBusy=0;
			_api=new FakeLegacySendApi(_clock) { UserNum=USER };
			SendAndStop("begin not answered",EclaimsCommBridge.ClaimConnect);
			_api.ActionBefore=Busy;
			countBusy=1000;
			Assert.AreEqual(0,new LegacySendRecovery(_api,MakeJournal(),_clock,USER,x => new LegacyTakenBatch()).Run());
			Assert.AreEqual(1,GetNotes().Count);
			Assert.AreEqual(1,Recover());
			Assert.AreEqual("NotSent",_api.ListSends.Single().Answer.State);
		}

		///<summary>No hand-over begins in the last 5 minutes the API awaits the result, or the last third of a short time: from then on somebody may settle the send and send the claims again.</summary>
		[TestMethod]
		public void AHandOverThatWouldBeginLate_DoesNotBegin() {
			foreach((double awaited,double toBegin) in new[] { (15d,10d),(1440d,1435d),(6d,4d),(1d,2d/3),(0d,0d),(-5d,0d) }) {
				DateTimeOffset dateTimeBegun=new DateTimeOffset(2020,1,1,0,0,0,TimeSpan.Zero);//the API's clock says nothing to this one's
				Assert.AreEqual(toBegin,LegacySender.GetTimeToBegin(new OpenPmsDentalBusiness.Api.LegacyClaimSend { DateTimeBegun=dateTimeBegun,DateTimeExpected=dateTimeBegun.AddMinutes(awaited) }).TotalMinutes,0.001);
			}
			foreach((int minutes,bool isSent) in new[] { (9,true),(11,false) }) {
				_api=new FakeLegacySendApi(_clock) { UserNum=USER };
				_listShown.Clear();
				StandInBatch standInBatch=MakeBatch();
				standInBatch.ActionAt=x => {
					if(x=="written") {
						_clock.Advance(TimeSpan.FromMinutes(minutes));
					}
				};
				Assert.AreEqual(isSent,Send(standInBatch));
				Assert.AreEqual((isSent ? 1 : 0,isSent ? "Sent" : "NotSent"),(standInBatch.CountReceived,_api.ListSends.Single().Answer.State));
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
			Assert.AreEqual(0,new LegacySendRecovery(_api,MakeJournal(),_clock,USER,x => new LegacyTakenBatch()).Run());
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
			Assert.AreEqual(LegacySender.TextFoundSent,_listShown.Single(),"The result, not a disagreement.");
			Assert.AreEqual(0,GetNotes().Count);
			//The connection said that they did not go: said plainly that they did.
			_listShown.Clear();
			_api=new FakeLegacySendApi(_clock) { UserNum=USER };
			standInBatch=MakeBatch();
			standInBatch.FuncResult=() => {
				_clock.Advance(TimeSpan.FromMinutes(16));
				_api.IsOpen(CLAIM);
				_api.Settle(CLAIM,isSent:true);
				return ClaimLaunchResult.NotSent("refused");
			};
			Assert.IsTrue(Send(standInBatch));
			Assert.AreEqual(LegacySender.TextFoundSentAfterAll,_listShown.Single());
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
				case "noted"://WebMD's file is not there: it was never written, or another computer's older program took it with its own
					return isByFile || eclaimsCommBridge==EclaimsCommBridge.WebMD ? "Unknown" : "NotSent";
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
			Assert.AreEqual(point=="begin not asked" && userNum!=USER ? 1 : 0,GetNotes().Count,"Done with; but nobody can say for another user that nothing was begun.");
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
				if(isDelivered!=true) {
					Recover(isDelivered:isDelivered);
					Assert.AreEqual(("Sending",1),(_api.ListSends.Single().Answer.State,GetNotes().Count),"Its own try may still run: looked for again later.");
					_clock.Advance(TimeSpan.FromMinutes(isDelivered==false ? 6 : 61));
				}
				Recover(isDelivered:isDelivered);
				Assert.AreEqual((state,0),(_api.ListSends.Single().Answer.State,GetNotes().Count));
			}
		}

		///<summary>The program runs on, but the API's clearinghouse never answered: nobody knows, and it is looked up later all the same.</summary>
		[TestMethod]
		public void ALostAnswerOfTheApisConnection_IsLookedUpLater() {
			foreach((bool? isDelivered,string state) in new (bool?,string)[] { (true,"Sent"),(false,"Unknown") }) {
				_api=new FakeLegacySendApi(_clock) { UserNum=USER };
				_listShown.Clear();
				StandInBatch standInBatch=MakeBatch(EclaimsCommBridge.OpenPmsApi);
				standInBatch.FuncResult=() => ClaimLaunchResult.NotKnown(OpenPmsApiClearinghouse.MessageNoAnswer);
				Assert.IsFalse(Send(standInBatch,eclaimsCommBridge:EclaimsCommBridge.OpenPmsApi));
				StringAssert.EndsWith(_listShown.Single(),LegacySender.TextLookedUpLater);
				Assert.AreEqual(("Unknown",1),(_api.ListSends.Single().Answer.State,GetNotes().Count));
				_clock.Advance(TimeSpan.FromMinutes(6));
				Recover(isDelivered:isDelivered);
				Assert.AreEqual((state,0),(_api.ListSends.Single().Answer.State,GetNotes().Count));
				Assert.AreEqual(isDelivered==true ? "ISA*ACK*FOUND~" : null,_api.ListSends.Single().ListFinishes.Last().Acknowledgment,"With the acknowledgment the batch had.");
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
							new LegacySendRecovery(_api,MakeJournal(),_clock,USER,x => new LegacyTakenBatch()).Run();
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
			CollectionAssert.AreEqual(new[] { standInBatch.Path_ },legacySendEntry.ListFiles.Select(x => x.Path).ToList());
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
			StandInBatch standInBatch=SendAndStop("received",EclaimsCommBridge.ClaimConnect);
			_clock.Advance(LegacySendRecovery.TimeSpanKept+TimeSpan.FromHours(1));
			_api.ActionBefore=x => throw FakeLegacySendApi.Away(x);
			Assert.AreEqual(0,new LegacySendRecovery(_api,MakeJournal(),_clock,USER,x => new LegacyTakenBatch()).Run());
			Assert.AreEqual(0,GetNotes().Count);
			Assert.IsTrue(File.Exists(standInBatch.Path_),"Nobody could say whether it is still this send's.");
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
				Assert.IsTrue(LegacyBatchFiles.Remove(EclaimsCommBridge.None,new[] { LegacySendFile.Of(path,new[] { (byte)'x' }) }));
				Assert.AreEqual(!isOwn,File.Exists(path),name);
			}
		}

		private int CountToShow() {
			List<LegacySendNote> listLegacySendNotes=MakeJournal().TakeToShow();
			listLegacySendNotes.ForEach(x => x.Dispose());
			return listLegacySendNotes.Count;
		}

		private void AwayAtTheResult() {
			_api.ActionBefore=x => {
				if(x=="finishLegacyClaimSend") {
					throw FakeLegacySendApi.Away(x);
				}
			};
		}

		///<summary>ecs.txt, a Dutch claim's file and, after 999, an X12 batch's have the names of others: another batch's file is let be, for its claims count as sent.</summary>
		[TestMethod]
		public void AnotherBatchsFileOfTheSameName_IsLetBe() {
			foreach((EclaimsCommBridge eclaimsCommBridge,string state) in new[] { (EclaimsCommBridge.ClaimConnect,"NotSent"),(EclaimsCommBridge.RECS,"Unknown"),(EclaimsCommBridge.WebMD,"Unknown") }) {
				foreach(string text in new[] { "ISA*SYNTHETIC 99~","another batch's, longer than this one's" }) {
					_api=new FakeLegacySendApi(_clock) { UserNum=USER };
					StandInBatch standInBatch=SendAndStop("written",eclaimsCommBridge);
					File.WriteAllText(standInBatch.Path_,text);
					Recover();
					Assert.AreEqual((state,0),(_api.ListSends.Single().Answer.State,GetNotes().Count),eclaimsCommBridge.ToString());
					Assert.AreEqual(text,File.ReadAllText(standInBatch.Path_));
					File.Delete(standInBatch.Path_);
				}
			}
		}

		///<summary>While the API does not answer, the files are not looked at again each time: the same claim's file may be there again by then.</summary>
		[TestMethod]
		public void TheFilesAreRemovedOnce_NotAtEachTry() {
			StandInBatch standInBatch=SendAndStop("written",EclaimsCommBridge.RECS);
			string text=File.ReadAllText(standInBatch.Path_);
			AwayAtTheResult();
			LegacySendRecovery MakeRecovery() => new LegacySendRecovery(_api,MakeJournal(),_clock,USER,x => new LegacyTakenBatch());
			Assert.AreEqual(0,MakeRecovery().Run());
			Assert.IsFalse(File.Exists(standInBatch.Path_));
			File.WriteAllText(standInBatch.Path_,text);
			Assert.AreEqual(0,MakeRecovery().Run());
			Assert.AreEqual(1,Recover());
			Assert.AreEqual("Unknown",_api.ListSends.Single().Answer.State);
			Assert.AreEqual(LegacySendRecovery.ReasonHandingOver,_api.ListSends.Single().ListFinishes.Single().Reason);
			Assert.IsTrue(File.Exists(standInBatch.Path_));
		}

		///<summary>A Dutch claim that is sent again has the same file, by name and content. Once a claim of the note is settled, it may have been sent again from another computer, so its file is let
		///be; while the API cannot say, nothing is removed yet.</summary>
		[TestMethod]
		public void AnotherSendsFileWithTheSameContent_IsLetBe() {
			StandInBatch standInBatch=SendAndStop("written",EclaimsCommBridge.None);
			_api.ActionBefore=x => throw FakeLegacySendApi.Away(x);
			LegacySendRecovery MakeRecovery() => new LegacySendRecovery(_api,MakeJournal(),_clock,USER,x => new LegacyTakenBatch());
			Assert.AreEqual(0,MakeRecovery().Run());
			Assert.IsTrue(File.Exists(standInBatch.Path_),"The API cannot say: not yet.");
			Assert.AreEqual(1,GetNotes().Count);
			_api.ActionBefore=null;
			_clock.Advance(TimeSpan.FromMinutes(16));
			_api.IsOpen(CLAIM);
			_api.Settle(CLAIM,isSent:false);//and sent again, from another computer: the same file
			File.SetLastWriteTimeUtc(standInBatch.Path_,_clock.GetUtcNow().UtcDateTime);
			Assert.AreEqual(1,Recover());
			Assert.IsTrue(File.Exists(standInBatch.Path_));
			Assert.AreEqual(("NotSent",1),(_api.ListSends.Single().Answer.State,CountToShow()),"Nobody can be sure whose it is: a person looks.");
		}

		private void Show() {
			_listShown.Clear();
			LegacySendRecovery.ShowLeft(MakeJournal(),_listShown.Add);
		}

		///<summary>A person settled the send, or something else did, before the computer came back. Its own file is removed when nothing of it went; one that stays and may go is never forgotten.</summary>
		[TestMethod]
		[DataRow("not sent",15,false)]
		[DataRow("not sent",10,true)]//the API awaits the result for no longer than the clocks may differ: the file may be a later send's
		[DataRow("sent",15,true)]
		[DataRow("unknown to the API",15,true)]
		[DataRow("open elsewhere",15,true)]
		[DataRow("not settled",15,false)]
		public void AfterAStop_TheOwnFileGoes_OrAPersonReadsOfIt(string what,int minutesAwaited,bool isStaying) {
			_api.TimeSpanExpected=TimeSpan.FromMinutes(minutesAwaited);
			StandInBatch standInBatch=SendAndStop("written",EclaimsCommBridge.None);
			File.SetLastWriteTimeUtc(standInBatch.Path_,_clock.GetUtcNow().UtcDateTime);
			_clock.Advance(TimeSpan.FromMinutes(20));
			_api.IsOpen(CLAIM);
			if(what=="not sent" || what=="sent") {
				_api.Settle(CLAIM,isSent:what=="sent");
			}
			if(what=="unknown to the API") {
				_api.ListSends.Clear();
			}
			using(FileStream? fileStream=what=="open elsewhere" ? new FileStream(standInBatch.Path_,FileMode.Open,FileAccess.Read,FileShare.Read) : null) {
				Assert.AreEqual(1,Recover());
			}
			Assert.AreEqual((isStaying,isStaying ? 1 : 0),(File.Exists(standInBatch.Path_),GetNotes().Count),what);
			if(!isStaying) {
				return;
			}
			string pathNote=Directory.GetFiles(JournalPath).Single();
			string note=File.ReadAllText(pathNote);
			Show();
			StringAssert.Contains(_listShown.Single(),"is still in the export folder:\r\n"+standInBatch.Path_+"\r\n"+LegacySendRecovery.TextShowFileThen);
			StringAssert.EndsWith(_listShown.Single(),"- The claim of Sample, Pat 501");
			Assert.AreEqual(what=="unknown to the API",_listShown.Single().StartsWith("It is not known",StringComparison.Ordinal));
			Assert.IsFalse(note.Contains("Sample",StringComparison.Ordinal),"Names are on the screen only.");
			//Somebody deleted the file before it was shown: there is nothing left to say.
			if(what=="sent") {
				File.WriteAllText(pathNote,note);
				File.Delete(standInBatch.Path_);
				Show();
				Assert.AreEqual((0,0),(_listShown.Count,GetNotes().Count));
			}
		}

		///<summary>After 30 days, too: neither this API's note nor another's goes without a word while its file is there.</summary>
		[TestMethod]
		public void AnOldNoteWhoseFileIsThere_IsNotForgotten() {
			StandInBatch standInBatch=SendAndStop("written",EclaimsCommBridge.None);
			_clock.Advance(LegacySendRecovery.TimeSpanKept+TimeSpan.FromHours(1));
			_api.ActionBefore=x => throw FakeLegacySendApi.Away(x);
			new LegacySendRecovery(_api,MakeJournal("other.example.com:8443"),_clock,USER,x => new LegacyTakenBatch()).Run();
			Assert.AreEqual(1,GetNotes().Count,"Another practice's program tells it.");
			new LegacySendRecovery(_api,MakeJournal(),_clock,USER,x => new LegacyTakenBatch()).Run();
			Show();
			StringAssert.Contains(_listShown.Single(),standInBatch.Path_);
			Assert.AreEqual(0,GetNotes().Count);
		}

		///<summary>The second guard: a file written at another time than the note says is another send's.</summary>
		[TestMethod]
		public void AFileWrittenAtAnotherTime_IsLetBe() {
			foreach((int minutes,bool isLetBe) in new[] { (0,false),(5,false),(60,true),(-60,true) }) {
				_api=new FakeLegacySendApi(_clock) { UserNum=USER };
				StandInBatch standInBatch=SendAndStop("written",EclaimsCommBridge.None);
				File.SetLastWriteTimeUtc(standInBatch.Path_,_clock.GetUtcNow().UtcDateTime.AddMinutes(minutes));
				Recover();
				Assert.AreEqual((isLetBe,isLetBe ? 1 : 0),(File.Exists(standInBatch.Path_),CountToShow()),minutes.ToString());
				File.Delete(standInBatch.Path_);
				Show();
			}
		}

		///<summary>Something before the API refused the result, without a code of the API's: it is told again later, not taken for the API's word.</summary>
		[TestMethod]
		public void ARefusalThatIsNotTheApis_IsToldAgain() {
			_api.ActionBefore=x => {
				if(x=="finishLegacyClaimSend") {
					throw FakeLegacySendApi.Refuse(x,404,"");
				}
			};
			Assert.IsTrue(Send(MakeBatch()));
			StringAssert.Contains(_listShown.Single(),LegacySender.TextWentLater);
			Assert.AreEqual((1,0),(GetNotes().Count,CountToShow()));
			Recover();
			Assert.AreEqual("Sent",_api.ListSends.Single().Answer.State);
		}

		///<summary>The program stopped while the file was written: what is there of it is the batch's, and goes.</summary>
		[TestMethod]
		public void AFileCutShort_IsKnownByItsBeginning() {
			string text="ISA*SYNTHETIC~"+new string('x',2000);
			LegacySendFile legacySendFile=LegacySendFile.Of(Path.Combine(_kit.ExportPath,"claims41.txt"),Encoding.ASCII.GetBytes(text));
			foreach((string found,LegacyFileFound legacyFileFound) in new[] { (text,LegacyFileFound.Own),(text.Substring(0,1024),LegacyFileFound.Own),("",LegacyFileFound.Own),
				(new string('\0',text.Length),LegacyFileFound.Own),("ISA*ANOTHER~"+new string('x',1000),LegacyFileFound.Other),(text.Substring(1)+"y",LegacyFileFound.Other),
				(text+"y",LegacyFileFound.Other),(text.Substring(0,100),LegacyFileFound.NotKnown) })
			{
				File.WriteAllText(legacySendFile.Path,found);
				Assert.AreEqual(legacyFileFound,legacySendFile.Find(),found.Length.ToString());
				Assert.AreEqual(legacyFileFound!=LegacyFileFound.NotKnown,LegacyBatchFiles.Remove(EclaimsCommBridge.None,new[] { legacySendFile }));
				Assert.AreEqual(legacyFileFound!=LegacyFileFound.Own,File.Exists(legacySendFile.Path));
			}
			File.Delete(legacySendFile.Path);
			Assert.AreEqual(LegacyFileFound.None,legacySendFile.Find());
		}

		///<summary>The drive of the folder goes away while the file is written: the file may be there whole, and the vendor's program may take it. The claims were told as not sent, and waited to be sent once more.
		///</summary>
		[TestMethod]
		public void TheFoldersDriveGoesAway_NobodyKnowsWhetherTheClaimsWent() {
			string pathAway=_kit.ExportPath+"-away";
			StandInBatch standInBatch=MakeBatch(EclaimsCommBridge.None);
			standInBatch.ActionAt=x => {
				if(x=="written") {
					Directory.Move(_kit.ExportPath,pathAway);
					throw new IOException("The network path is gone.");
				}
			};
			ClaimLaunchReport claimLaunchReport=new ClaimLaunchReport();
			try {
				Assert.ThrowsExactly<IOException>(() => Send(standInBatch,claimLaunchReport,EclaimsCommBridge.None));
				Assert.AreEqual(1,Directory.GetFiles(pathAway).Length,"It is there.");
			}
			finally {
				Directory.Move(pathAway,_kit.ExportPath);
			}
			Assert.IsTrue(claimLaunchReport.IsUnconfirmed);
			Assert.AreEqual("Unknown",_api.ListSends.Single().Answer.State);
		}

		///<summary>The disk is full when the claims have gone, and the API is away. The note of the hand-over was deleted, and nothing on this computer knew of the claims any more.</summary>
		[TestMethod]
		public void TheDiskIsFullAfterTheHandOver_TheNoteOfItStays() {
			_actionWriting=x => {
				if(x==LegacySendStep.Known) {
					throw new IOException("There is not enough space on the disk.");
				}
			};
			_api.ActionBefore=x => {
				if(x=="finishLegacyClaimSend") {
					throw FakeLegacySendApi.Away(x);
				}
			};
			Assert.IsTrue(Send(MakeBatch()));
			Assert.AreEqual(1,GetNotes().Count);
			_actionWriting=null;
			Recover();
			Assert.AreEqual("Unknown",_api.ListSends.Single().Answer.State,"All that is known after a stop: they were being handed over.");
			_actionWriting=x => throw new IOException("There is not enough space on the disk.");
			Assert.IsTrue(Send(MakeBatch(),null,EclaimsCommBridge.ClaimConnect,CLAIM+1),"Without a note at all it goes on: the API says by its own clock that nobody knows.");
			Assert.AreEqual(0,GetNotes().Count);
		}

		///<summary>The copy in the archive is another batch's of the same name: it is not told as this one's text.</summary>
		[TestMethod]
		public void AnotherBatchsCopy_IsNeverGivenAsTheText() {
			StandInBatch standInBatch=SendAndStop("received",EclaimsCommBridge.ClaimConnect);
			File.WriteAllText(x837Controller.GetArchivePath(standInBatch.Path_),"ISA*SYNTHETIC 99~");
			Recover();
			Assert.AreEqual("Unknown",_api.ListSends.Single().Answer.State);
			Assert.IsNull(_api.ListSends.Single().ListFinishes.Single().MessageText);
		}

		///<summary>WebMD: another computer moved the file aside, which sends nothing.</summary>
		[TestMethod]
		public void AFileOfWebMDsMovedAside_WasNotSent() {
			StandInBatch standInBatch=SendAndStop("written",EclaimsCommBridge.WebMD);
			File.SetLastWriteTime(standInBatch.Path_,DateTime.Now.AddMinutes(-20));
			ClaimExportFolder.SetAsideEarlier(_kit.ExportPath,"claims42.txt",true,new ClaimLaunchReport(),DateTime.Now);
			Assert.IsFalse(File.Exists(standInBatch.Path_));
			Recover();
			Assert.AreEqual("NotSent",_api.ListSends.Single().Answer.State);
		}

		///<summary>The API was away at the result: the acknowledgment that came with the batch (a rejection, say) is told later too. It is in the note, but nobody else can read it there.</summary>
		[TestMethod]
		public void TheAcknowledgment_IsKept_UntilTheApiHasIt() {
			StandInBatch standInBatch=MakeBatch();
			standInBatch.FuncResult=() => ClaimLaunchResult.Sent(ClaimHandedOver.Answered,acknowledgment:"ISA*ACK*REJECTED~");
			AwayAtTheResult();
			Assert.IsTrue(Send(standInBatch));
			Assert.IsFalse(File.ReadAllText(Directory.GetFiles(JournalPath).Single()).Contains("ACK*",StringComparison.Ordinal));
			Assert.AreEqual(1,Recover());
			FinishLegacyClaimSendRequest finish=_api.ListSends.Single().ListFinishes.Single();
			Assert.AreEqual(("Sent","ISA*ACK*REJECTED~"),(finish.Result,finish.Acknowledgment));
		}

		private static string MakeAck(string code,string more="") {
			return "ISA*00*          *00*          *ZZ*OPENPMSAPI     *ZZ*SYN            *261201*1200*^*00501*000000001*0*T*:~GS*FA*OPENPMSAPI*SYN*20261201*1200*1*X*005010X231A1~ST*999*0001*005010X231A1~AK1*HC*41~"
				+more+"AK9*"+code+"*1*1*0~SE*4*0001~GE*1*1~IEA*1*000000001~";
		}

		[TestMethod]
		public void WhatAnAcknowledgmentSays_OfTheBatch() {
			foreach((string? ack,string? code) in new (string?,string?)[] { (MakeAck("R"),"Rejected"),(MakeAck("A"),"Accepted"),(MakeAck("E"),"Accepted"),(MakeAck("P"),"Partly"),(MakeAck(""),null),(MakeAck("Q"),null),(null,null),("",null),("no X12",null),
				("ISA*00*          *00*          *ZZ*SYN            *ZZ*SYN            *261201*1200*^*00501*000000001*0*T*:~TA1*000000041*261201*1200*R*006~IEA*0*000000001~","Rejected") })
			{
				Assert.AreEqual(code,LegacyFinish.GetAckCode(ack),ack);
			}
		}

		///<summary>The acknowledgment is too large for the note, or Windows cannot protect it, and the API is away: that it was a rejection is kept. It is read again from the batch; when that cannot be, a
		///rejected batch is told as what it is, not as sent.</summary>
		[TestMethod]
		public void ALostAcknowledgment_OfARejectedBatch_IsNotToldAsSent() {
			string ack=MakeAck("R",string.Concat(Enumerable.Repeat("AK2*837*0001*005010X224A2~IK5*R*5~",9000)));
			foreach((EclaimsCommBridge eclaimsCommBridge,bool isRead) in new[] { (EclaimsCommBridge.OpenPmsApi,true),(EclaimsCommBridge.OpenPmsApi,false),(EclaimsCommBridge.ClaimConnect,false) }) {
				_api=new FakeLegacySendApi(_clock) { UserNum=USER };
				StandInBatch standInBatch=MakeBatch(eclaimsCommBridge);
				standInBatch.FuncResult=() => ClaimLaunchResult.Sent(ClaimHandedOver.Answered,acknowledgment:ack);
				AwayAtTheResult();
				Assert.IsTrue(Send(standInBatch,eclaimsCommBridge:eclaimsCommBridge));
				_api.ActionBefore=null;
				LegacySendRecovery MakeRecovery() => new LegacySendRecovery(_api,MakeJournal(),_clock,USER,x => isRead ? new LegacyTakenBatch { IsTaken=true,AckCode="Rejected",Acknowledgment="ISA*READ~" } : new LegacyTakenBatch());
				if(eclaimsCommBridge==EclaimsCommBridge.OpenPmsApi && !isRead) {
					Assert.AreEqual(0,MakeRecovery().Run(),"It is asked for again for an hour.");
					_clock.Advance(TimeSpan.FromMinutes(61));
				}
				Assert.AreEqual(1,MakeRecovery().Run());
				FinishLegacyClaimSendRequest finish=_api.ListSends.Single().ListFinishes.Single();
				Assert.AreEqual(isRead ? ("Sent","ISA*READ~",(string?)null) : ("NotSent",(string?)null,LegacySendRecovery.ReasonRejected),(finish.Result,finish.Acknowledgment,finish.Reason));
				Show();
				if(isRead) {
					Assert.AreEqual(0,_listShown.Count);
				}
				else {
					StringAssert.StartsWith(_listShown.Single(),"The clearinghouse rejected the claims sent on ");
				}
				Assert.AreEqual(0,GetNotes().Count);
			}
		}

		///<summary>The OpenPMS API's clearinghouse has the batch, but its acknowledgment cannot be read: the claims went, and it is fetched later. A rejected batch did not go.</summary>
		[TestMethod]
		public void ABatchThatIsThere_WithoutItsAcknowledgment_Went() {
			LegacyTakenBatch legacyTakenBatch=new LegacyTakenBatch { IsTaken=true,AckCode="Accepted" };
			LegacySendRecovery MakeRecovery() => new LegacySendRecovery(_api,MakeJournal(),_clock,USER,x => legacyTakenBatch);
			SendAndStop("received",EclaimsCommBridge.OpenPmsApi);
			Assert.AreEqual(1,MakeRecovery().Run());
			Assert.AreEqual(("Sent",1,0),(_api.ListSends.Single().Answer.State,GetNotes().Count,CountToShow()));
			Assert.AreEqual(0,MakeRecovery().Run());
			Assert.AreEqual(1,_api.ListSends.Single().ListFinishes.Count,"Not told again and again.");
			legacyTakenBatch.Acknowledgment="ISA*READ~";
			Assert.AreEqual(1,MakeRecovery().Run());
			Assert.AreEqual(("ISA*READ~",0),(_api.ListSends.Single().ListFinishes.Last().Acknowledgment,GetNotes().Count));
			//Rejected.
			_api=new FakeLegacySendApi(_clock) { UserNum=USER };
			legacyTakenBatch=new LegacyTakenBatch { IsTaken=true,AckCode="Rejected" };
			SendAndStop("received",EclaimsCommBridge.OpenPmsApi);
			Assert.AreEqual(0,MakeRecovery().Run());
			Assert.AreEqual("Sending",_api.ListSends.Single().Answer.State);
			_clock.Advance(TimeSpan.FromMinutes(61));
			Assert.AreEqual(1,MakeRecovery().Run());
			Assert.AreEqual(("NotSent",1),(_api.ListSends.Single().Answer.State,CountToShow()));
		}

		///<summary>Making the file took minutes: whether the batch arrived is judged from the hand-over, not from the asking.</summary>
		[TestMethod]
		public void WhetherABatchArrived_IsJudgedFromTheHandOver() {
			StandInBatch standInBatch=MakeBatch(EclaimsCommBridge.OpenPmsApi);
			standInBatch.ActionAt=x => {
				if(x=="written") {
					_clock.Advance(TimeSpan.FromMinutes(8));
				}
				if(x=="received") {
					throw new ProgramStopsException();
				}
			};
			Assert.ThrowsExactly<ProgramStopsException>(() => Send(standInBatch,eclaimsCommBridge:EclaimsCommBridge.OpenPmsApi));
			Assert.AreEqual(0,Recover(isDelivered:false));
			Assert.AreEqual(("Sending",1),(_api.ListSends.Single().Answer.State,GetNotes().Count));
			_clock.Advance(TimeSpan.FromMinutes(6));
			Assert.AreEqual(1,Recover(isDelivered:false));
			Assert.AreEqual("Unknown",_api.ListSends.Single().Answer.State);
		}

		///<summary>The begin's answer was lost and its time is over: for another user of the program the send, not known by now, is found in the list; the note proves that nothing went. One that is not found
		///is not taken for one that never was.</summary>
		[TestMethod]
		public void ABeginOfAnotherUser_IsFoundWhenItsTimeIsOver_AndNeverForgotten() {
			SendAndStop("begin not answered",EclaimsCommBridge.ClaimConnect);
			_clock.Advance(TimeSpan.FromMinutes(20));
			Assert.IsTrue(_api.IsOpen(CLAIM));
			Assert.AreEqual("Unknown",_api.ListSends.Single().Answer.State);
			Assert.AreEqual(1,Recover(USER+1));
			Assert.AreEqual(("NotSent",0),(_api.ListSends.Single().Answer.State,GetNotes().Count));
			_api=new FakeLegacySendApi(_clock) { UserNum=USER };
			SendAndStop("begin not asked",EclaimsCommBridge.ClaimConnect);
			Assert.AreEqual(0,Recover(USER+1));
			Assert.AreEqual(1,GetNotes().Count);
			_clock.Advance(LegacySendRecovery.TimeSpanKept+TimeSpan.FromHours(1));
			Recover(USER+1);
			Assert.AreEqual(0,GetNotes().Count);
		}

		///<summary>The key is known with another request (another version of the program wrote it in other words): so it did begin a send.</summary>
		[TestMethod]
		public void AKeyThatBeganAnotherRequest_IsLookedForInTheList() {
			SendAndStop("begin not answered",EclaimsCommBridge.ClaimConnect);
			_api.ActionBefore=x => {
				if(x=="beginLegacyClaimSend") {
					throw FakeLegacySendApi.Refuse(x,422,"idempotency_mismatch");
				}
			};
			Assert.AreEqual(1,new LegacySendRecovery(_api,MakeJournal(),_clock,USER,x => new LegacyTakenBatch()).Run());
			Assert.AreEqual(("NotSent",0),(_api.ListSends.Single().Answer.State,GetNotes().Count));
			//A newer API says which one: the list is not read.
			_api=new FakeLegacySendApi(_clock) { UserNum=USER };
			SendAndStop("begin not answered",EclaimsCommBridge.ClaimConnect);
			_api.ActionBefore=x => {
				Assert.AreNotEqual("listLegacyClaimSends",x);
				if(x=="beginLegacyClaimSend") {
					ApiException apiException=FakeLegacySendApi.Refuse(x,422,"idempotency_mismatch");
					apiException.LegacySendNum=1001;
					throw apiException;
				}
			};
			Assert.AreEqual(1,new LegacySendRecovery(_api,MakeJournal(),_clock,USER,x => new LegacyTakenBatch()).Run());
			Assert.AreEqual(("NotSent",0),(_api.ListSends.Single().Answer.State,GetNotes().Count));
		}

		///<summary>An API put back to an older version answers "not found" to all of this: it is not taken for a refusal.</summary>
		[TestMethod]
		public void AnApiWithoutTheOperations_IsNotTold() {
			SendAndStop("result not told",EclaimsCommBridge.ClaimConnect);
			_api.IsLegacySendingServed=false;
			_api.ActionBefore=x => throw FakeLegacySendApi.Refuse(x,404,"not_found");
			Assert.AreEqual(0,new LegacySendRecovery(_api,MakeJournal(),_clock,USER,x => new LegacyTakenBatch()).Run());
			Assert.AreEqual((1,0),(GetNotes().Count,CountToShow()));
			_api.IsLegacySendingServed=true;
			Assert.AreEqual(1,Recover());
			Assert.AreEqual("Sent",_api.ListSends.Single().Answer.State);
		}

		///<summary>Which claims nobody knows of, and which certainly did not go, is told as it was, later too.</summary>
		[TestMethod]
		public void TheResultByClaim_IsToldLaterAsItWas() {
			StandInBatch standInBatch=MakeBatch(EclaimsCommBridge.Renaissance);
			ClaimLaunchReport claimLaunchReport=new ClaimLaunchReport();
			claimLaunchReport.DictOutcomes[CLAIM]=ClaimSendOutcome.NotKnown;
			claimLaunchReport.DictOutcomes[502]=ClaimSendOutcome.NotSent;
			standInBatch.FuncResult=() => ClaimLaunchResult.NotKnown("no space");
			AwayAtTheResult();
			Assert.IsFalse(Send(standInBatch,claimLaunchReport,EclaimsCommBridge.Renaissance,CLAIM,502));
			Recover();
			CollectionAssert.AreEqual(new[] { "Unknown","NotSent" },_api.ListSends.Single().Answer.Claims.Select(x => x.State).ToList());
		}

		///<summary>Nobody is there when the recovery is refused: the note waits until a person has read it.</summary>
		[TestMethod]
		public void ARefusalOfALateResult_ReachesAPerson() {
			foreach((string result,string code,string text) in new[] { ("Sent","not_found",LegacySendRecovery.TextShowSent),("NotSent","send_settled",LegacySendRecovery.TextShowNotSentOtherwise),
				("Unknown","not_found",LegacySendRecovery.TextShowNotKnown),("Sent","send_settled",LegacySendRecovery.TextShowSentOtherwise) })
			{
				_api=new FakeLegacySendApi(_clock) { UserNum=USER };
				StandInBatch standInBatch=MakeBatch();
				standInBatch.FuncResult=() => result=="Sent" ? ClaimLaunchResult.Sent(ClaimHandedOver.Answered) : result=="NotSent" ? ClaimLaunchResult.NotSent("refused") : ClaimLaunchResult.NotKnown("lost");
				AwayAtTheResult();
				Send(standInBatch);
				_listShown.Clear();
				_api.ActionBefore=x => {
					if(x=="finishLegacyClaimSend") {
						throw FakeLegacySendApi.Refuse(x,code=="not_found" ? 404 : 409,code);
					}
				};
				new LegacySendRecovery(_api,MakeJournal(),_clock,USER,x => new LegacyTakenBatch()).Run();
				Assert.AreEqual((1,0),(CountToShow(),_listShown.Count),"It is not gone.");
				int countCalls=_api.CountCalls;
				Recover();
				Assert.AreEqual(countCalls,_api.CountCalls,"The API is not asked again.");
				//The program stops while the message stands open: it is shown again.
				Assert.ThrowsExactly<ProgramStopsException>(() => LegacySendRecovery.ShowLeft(MakeJournal(),x => throw new ProgramStopsException()));
				Assert.AreEqual(1,CountToShow());
				LegacySendRecovery.ShowLeft(MakeJournal("other.example.com:8443"),_listShown.Add);
				Assert.AreEqual(0,_listShown.Count,"Its claims are another practice's.");
				LegacySendRecovery.ShowLeft(MakeJournal(),_listShown.Add);
				StringAssert.StartsWith(_listShown.Single(),text.Substring(0,text.IndexOf("{0}",StringComparison.Ordinal)));
				StringAssert.EndsWith(_listShown.Single(),"\r\n- The claim of Sample, Pat 501");
				Assert.AreEqual(0,GetNotes().Count);
			}
		}

		///<summary>The API settled it as sent by itself, for its clearinghouse has the batch: read by a person only when this program told that the claims did not go.</summary>
		[TestMethod]
		[DataRow("NotSent",true)]
		[DataRow("Unknown",false)]
		public void ALateResult_OfClaimsThatWent_IsReadOnlyWhenItSaidOtherwise(string result,bool isShown) {
			StandInBatch standInBatch=MakeBatch();
			standInBatch.FuncResult=() => result=="NotSent" ? ClaimLaunchResult.NotSent("refused") : ClaimLaunchResult.NotKnown("lost");
			AwayAtTheResult();
			Send(standInBatch);
			_clock.Advance(TimeSpan.FromMinutes(16));
			_api.ActionBefore=null;
			_api.IsOpen(CLAIM);
			_api.Settle(CLAIM,isSent:true);
			Assert.AreEqual(1,Recover());
			Show();
			Assert.AreEqual(isShown ? 1 : 0,_listShown.Count);
			if(isShown) {
				StringAssert.Contains(_listShown.Single(),"did go out, although Open PMS thought that they did not");
			}
			Assert.AreEqual(0,GetNotes().Count);
		}

		///<summary>Nobody knew, and somebody settled it meanwhile: their word stands, and there is nothing to add to it.</summary>
		[TestMethod]
		public void ALateNotKnown_OfASendAPersonSettled_IsNotShown() {
			SendAndStop("received",EclaimsCommBridge.ClaimConnect);
			_clock.Advance(TimeSpan.FromMinutes(20));
			_api.Settle(CLAIM,isSent:false);
			Assert.AreEqual(1,Recover());
			Assert.AreEqual(("NotSent",0),(_api.ListSends.Single().Answer.State,GetNotes().Count));
		}

		///<summary>After 30 days: a result that the API never took is shown; the notes nobody comes for go, unless a result is in them.</summary>
		[TestMethod]
		public void OldNotes_OfAnotherApi_AndUnreadableOnes_GoToo() {
			StandInBatch standInBatch=SendAndStop("written",EclaimsCommBridge.ClaimConnect);
			string text=File.ReadAllText(Directory.GetFiles(JournalPath).Single());
			Directory.Delete(JournalPath,true);
			Directory.CreateDirectory(JournalPath);
			string textKnown=text+"{\"Step\":\"Known\",\"At\":\"2026-12-01T08:00:00+00:00\",\"Result\":\"Sent\"}\n";
			foreach((string name,string content) in new[] { ("a-other",text.Replace(API,"other.example.com:8443")),("b-other-known",textKnown.Replace(API,"other.example.com:8443")),
				("c-own-known",textKnown),("d-unreadable","not a note\n"),("e-unreadable-known",textKnown+"not a line\n") })
			{
				File.WriteAllText(Path.Combine(JournalPath,name+".send"),content);
				File.SetLastWriteTimeUtc(Path.Combine(JournalPath,name+".send"),_clock.GetUtcNow().UtcDateTime);
			}
			_api.ActionBefore=x => throw FakeLegacySendApi.Away(x);
			LegacySendRecovery MakeRecovery() => new LegacySendRecovery(_api,MakeJournal(),_clock,USER,x => new LegacyTakenBatch());
			MakeRecovery().Run();
			Assert.AreEqual(5,GetNotes().Count,"Not before.");
			Assert.IsTrue(File.Exists(standInBatch.Path_),"Another API's note is not acted on.");
			_clock.Advance(LegacySendRecovery.TimeSpanKept+TimeSpan.FromHours(1));
			MakeRecovery().Run();
			CollectionAssert.AreEqual(new[] { "b-other-known.send","c-own-known.send","e-unreadable-known.send" },GetNotes());
			Assert.IsTrue(File.Exists(standInBatch.Path_));
			LegacySendRecovery.ShowLeft(MakeJournal(),_listShown.Add);
			StringAssert.Contains(_listShown.Single(),"the OpenPMS API did not record it");
			CollectionAssert.AreEqual(new[] { "b-other-known.send","e-unreadable-known.send" },GetNotes());
		}
		#endregion The note

		#region What the window shows meanwhile
		///<summary>Each wait has its progress window; Cancel is offered only before the hand-over. Cancelled there, nothing goes, and a send that was begun is ended from its note.</summary>
		[TestMethod]
		public void TheWaits_CanBeStoppedOnlyBeforeTheHandOver() {
			List<(string,bool)> listWaits=new List<(string,bool)>();
			ClaimRunWaiting Run(bool isStopped) => (text,isCancelAllowed,messageCancel,action) => {
				listWaits.Add((text,isCancelAllowed));
				action();//staff press Cancel while the API is at it
				return !isStopped;
			};
			StandInBatch standInBatch=MakeBatch();
			Assert.IsFalse(Send(standInBatch,new ClaimLaunchReport { FuncRunWaiting=Run(isStopped:true) }));
			CollectionAssert.AreEqual(new[] { (LegacySender.TextWaitAsking,true) },listWaits);
			CollectionAssert.AreEqual(new[] { LegacySender.TextStopped },_listShown);
			Assert.AreEqual(("Sending","",0),(_api.ListSends.Single().Answer.State,standInBatch.Path_,standInBatch.CountReceived));
			Recover();
			Assert.AreEqual("NotSent",_api.ListSends.Single().Answer.State);
			listWaits.Clear();
			Assert.IsTrue(Send(MakeBatch(),new ClaimLaunchReport { FuncRunWaiting=Run(isStopped:false) }));
			CollectionAssert.AreEqual(new[] { (LegacySender.TextWaitAsking,true),(LegacySender.TextWaitTelling,false) },listWaits);
		}

		///<summary>The API away at the result: it has not set the claims of the next insurance waiting yet, so nothing sends or prints them. Staff read which.</summary>
		[TestMethod]
		[DataRow("Send",LegacySender.TextNextNotSent)]
		[DataRow("Print",LegacySender.TextNextNotPrinted)]
		[DataRow("WaitingToSend",null)]
		public void TheNextInsurancesClaims_ThatAreNotSent_AreNamed(string answer,string? text) {
			ClaimsNextInsurance.FuncAskProgram=x => answer;
			ClaimsNextInsurance.ActionSendProgram=x => Assert.Fail("sent");
			ClaimsNextInsurance.ActionPrintProgram=x => Assert.Fail("printed");
			ApiException apiException=Question("next_insurance_claims","WaitingToSend","Send","Print","DoNothing");
			bool isAsked=false;
			_api.ActionBefore=x => {
				if(x=="beginLegacyClaimSend" && !isAsked) {
					isAsked=true;
					throw apiException;
				}
				if(x=="finishLegacyClaimSend") {
					throw FakeLegacySendApi.Away(x);
				}
			};
			Assert.IsTrue(Send(MakeBatch()));
			StringAssert.Contains(_listShown.Single(),LegacySender.TextWentLater);
			if(text==null) {
				Assert.IsFalse(_listShown.Single().Contains("next insurance"));
				return;
			}
			StringAssert.EndsWith(_listShown.Single(),text+"\r\n- The claim of Sample, Pat 777");
		}
		#endregion What the window shows meanwhile
	}
}
