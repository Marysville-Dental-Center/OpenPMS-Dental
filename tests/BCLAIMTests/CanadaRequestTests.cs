// The messages to Canada's claim networks that are no claim's send, at a practice whose claims the OpenPMS API keeps (docs/specs/canada-claims-program.md, C6 and C7): an item that left a carrier's mailbox is
// never lost and none is fetched twice, whatever stops. The API is in memory and the CDA service is the test's own. Synthetic data only.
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
using Carrier=OpenPmsDentalBusiness.Carrier;
using Claim=OpenPmsDentalBusiness.Claim;
using ClaimAttach=OpenPmsDentalBusiness.ClaimAttach;
using Etrans=OpenPmsDentalBusiness.Etrans;
using Patient=OpenPmsDentalBusiness.Patient;

namespace BCLAIMTests {
	[TestClass]
	public class CanadaRequestTests {
		private CanadaKit _kit=null!;
		private FakeLegacySendApi _api=null!;
		private bool _isApiKeeping;
		private CanadaScenario _scenario=null!;

		[TestInitialize]
		public void TestInitialize() {
			BClaimDb.Begin();
			_kit=new CanadaKit();
			_isApiKeeping=false;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Claims && _isApiKeeping;
			ApiClaims.FuncIsSendingTheApisOverride=() => true;
			ApiClaims.FuncIsCanadaServedOverride=() => true;
			_api=new FakeLegacySendApi(TimeProvider.System) { UserNum=Security.CurUser.UserNum,IsCanada=true };
			//As the specification has it: 14, or the text of an empty mailbox, is its last item.
			_api.FuncMakeRequestOutcome=(begin,finish) => new CanadianOutcome { Eob=finish.CanadianAnswer?.Message.Eob!=null ? "Posted" : "None",
				IsLastItem=begin.Kind!=CanadianRequester.KindOutstanding ? (bool?)null : finish.CanadianAnswer?.Message.MessageType=="14" || finish.ResponseText!.Contains("NO MORE ITEMS")
					|| finish.CanadianAnswer?.Message.AckCode=="R" };
			LegacySender.FuncMakeApiForTests=() => _api;
			LegacySender.FuncMakeJournalForTests=NewJournal;
			_scenario=CanadaScenario.New();
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiClaims.FuncIsSendingTheApisOverride=null;
			ApiClaims.FuncIsCanadaServedOverride=null;
			LegacySender.FuncMakeApiForTests=null;
			LegacySender.FuncMakeJournalForTests=null;
			_kit?.Dispose();
			if(BClaimDb.SkipReason==null) {
				BClaimDb.SetStorage(DataStorageType.InDatabase);
			}
		}

		private LegacySendJournal NewJournal() {
			return new LegacySendJournal(Path.Combine(_kit.Kit.Folder,"ClaimSends"),"api.example.com:8443",TimeProvider.System,x => { }) { ActionWriting=_actionWriting };
		}

		private Action<LegacySendStep>? _actionWriting;

		private int CountNotes() {
			string folder=Path.Combine(_kit.Kit.Folder,"ClaimSends");
			return Directory.Exists(folder) ? Directory.GetFiles(folder).Length : 0;
		}

		private static string GetWritten() {
			return string.Join(" ",new[] { "claim","claimproc","etrans","etransmessagetext","securitylog" }.Select(x => x+"="+DataCore.GetTable("CHECKSUM TABLE "+x).Rows[0][1]));
		}

		private void WhileTheApiKeeps(Action action) {
			string written=GetWritten();
			_isApiKeeping=true;
			try {
				action();
			}
			finally {
				_isApiKeeping=false;
			}
			Assert.AreEqual(written,GetWritten(),"The OpenPMS API is the one writer.");
		}

		private void Recover() {
			LegacySendRecovery.RunLeft(_api,NewJournal());
		}

		private void Fetch() {
			WhileTheApiKeeps(() => CanadianRequester.FetchOutstanding(_kit.ClearinghouseClin,CanadianOutput.LoadOutstanding(_kit.ClearinghouseClin,_scenario.ProviderTreat,"04",_scenario.Carrier1,_scenario.Network),null,null));
		}

		///<summary>A mailbox: each fetch takes its first item.</summary>
		private Func<string,string?> Mailbox(Queue<string> queueItems) {
			return x => queueItems.Count>0 ? queueItems.Dequeue() : CanadaKit.MailboxEmpty(x,_scenario.Carrier1.ElectID);
		}

		private Queue<string> NewItems(int count) {
			return new Queue<string>(Enumerable.Range(1,count).Select(x => CanadaKit.Eob("SYNPREFIX   "+x.ToString("000000")+"04",_scenario.Carrier1.ElectID,1000*x,new[] { 1000*x })));
		}

		private List<int> GetNumbersRecorded() {
			return _api.ListRequests.Where(x => x.Finish?.CanadianAnswer?.Message.MessageType=="21").Select(x => x.Finish!.CanadianAnswer!.Message.OfficeSequenceNumber).ToList();
		}

		///<summary>The timer that fetches reports asks Canada's networks too, although the setting is off, as a new practice has it: only the program reaches them.</summary>
		[TestMethod]
		public void TheMailboxes_AreAskedByThemselves_WhateverTheSettingSays() {
			string others="Eformat="+POut.Int((int)ElectronicClaimFormat.Canadian)+" AND ClearinghouseNum!="+POut.Long(_kit.ClearinghouseClin.HqClearinghouseNum);
			List<long> listOthers=DataCore.GetTable("SELECT ClearinghouseNum FROM clearinghouse WHERE "+others).Rows.Cast<System.Data.DataRow>().Select(x => PIn.Long(x[0].ToString())).ToList();//of other tests
			DataCore.NonQ("UPDATE clearinghouse SET Eformat="+POut.Int((int)ElectronicClaimFormat.None)+" WHERE "+others);
			Clearinghouses.RefreshCache();
			try {
				_kit.WithService(x => CanadaKit.Refusal,() => WhileTheApiKeeps(() => Clearinghouses.RetrieveReportsAutomatic(false)));
				Assert.AreNotEqual(0,_kit.ListMessages.Count,"Nothing was asked.");
				Assert.IsTrue(_api.ListRequests.All(x => x.Begin.Kind=="OutstandingTransactions"));
				int count=_kit.ListMessages.Count;
				Func<ApiArea,bool> funcIsRouted=ApiRouting.FuncIsRoutedOverride!;
				ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Claims ? throw ApiAreaUnavailableException.MakeNotAnswering(ApiArea.Claims,"") : false;
				_kit.WithService(x => CanadaKit.Refusal,() => Clearinghouses.RetrieveReportsAutomatic(false));
				ApiRouting.FuncIsRoutedOverride=funcIsRouted;
				Assert.AreEqual(count,_kit.ListMessages.Count,"The API does not answer: what is fetched could not be recorded.");
				CanadaKit.SetRegion("en-US");
				_kit.WithService(x => CanadaKit.Refusal,() => WhileTheApiKeeps(() => Clearinghouses.RetrieveReportsAutomatic(false)));
				Assert.AreEqual(count,_kit.ListMessages.Count,"Elsewhere the OpenPMS API fetches them.");
			}
			finally {
				listOthers.ForEach(x => DataCore.NonQ("UPDATE clearinghouse SET Eformat="+POut.Int((int)ElectronicClaimFormat.Canadian)+" WHERE ClearinghouseNum="+POut.Long(x)));
				Clearinghouses.RefreshCache();
			}
		}

		[TestMethod]
		public void AMailbox_IsEmptiedItemByItem_EachRecordedBeforeTheNext() {
			_api.ActionBefore=x => {
				if(x=="beginLegacyRequest") {
					Assert.IsTrue(_api.ListRequests.All(y => y.Finish!=null),"The next one is asked for only once the API has the last.");
				}
			};
			Queue<string> queueItems=NewItems(3);
			_kit.WithService(Mailbox(queueItems),Fetch);
			CollectionAssert.AreEqual(new[] { 1,2,3 },GetNumbersRecorded());
			Assert.AreEqual(4,_api.ListRequests.Count);
			Assert.IsTrue(_api.ListRequests.All(x => x.Begin.Kind=="OutstandingTransactions" && x.Begin.CarrierNum==_scenario.Carrier1.CarrierNum && x.Finish!.Result=="Answered"));
			CollectionAssert.AreEqual(_kit.ListMessages,_api.ListRequests.Select(x => x.Finish!.MessageText).ToList());
			Assert.AreEqual(0,CountNotes());
			Assert.AreEqual(0,Directory.GetFiles(_kit.Kit.ExportPath).Length);
		}

		///<summary>The API goes away, or the program stops, when an item has just left the mailbox.</summary>
		[TestMethod]
		public void AnItemThatCouldNotBeRecorded_IsKept_AndNoOtherIsFetched() {
			foreach(bool isStop in new[] { false,true }) {
				_api.ListRequests.Clear();
				Queue<string> queueItems=NewItems(3);
				_kit.WithService(Mailbox(queueItems),() => {
					_api.ActionBefore=x => {
						if(x=="finishLegacyRequest" && _api.ListRequests.Count>=2) {
							throw isStop ? (Exception)new ProgramStopsException() : FakeLegacySendApi.Away(x);
						}
					};
					if(isStop) {
						Assert.ThrowsExactly<ProgramStopsException>(Fetch);
					}
					else {
						StringAssert.Contains(Assert.ThrowsExactly<ApplicationException>(Fetch).Message,"will record it when the OpenPMS API is back");
						Assert.ThrowsExactly<ApplicationException>(Fetch);//still away
					}
					_api.ActionBefore=null;
					if(!isStop) {
						Assert.IsTrue(queueItems.Count<=1);
					}
					Recover();
					Fetch();
				});
				CollectionAssert.AreEquivalent(new[] { 1,2,3 },GetNumbersRecorded(),"Each once: "+isStop);
				Assert.AreEqual(0,CountNotes());
			}
		}

		[TestMethod]
		public void AnItemWithoutAnAnswer_IsNotKnown_UntilItComes() {
			Canadian.TimeSpanWaitForAnswer=TimeSpan.FromMilliseconds(300);
			_kit.WithService(x => null,() => StringAssert.Contains(Assert.ThrowsExactly<ApplicationException>(Fetch).Message,"If the answer still comes, Open PMS records it by itself."));
			Assert.AreEqual("Unknown",_api.ListRequests.Single().Finish!.Result);
			Recover();
			Assert.AreEqual(1,CountNotes());
			_kit.WriteAnswer("."+_kit.ListMessages.Single().Substring(15,3),NewItems(1).Dequeue());
			Recover();
			Assert.AreEqual(("Answered",1),(_api.ListRequests.Single().Finish!.Result,_api.ListRequests.Single().Finish!.CanadianAnswer!.Message.OfficeSequenceNumber));
			Assert.AreEqual(0,CountNotes());
		}

		///<summary>What nobody can read is kept with its text, and the fetch goes on; version 02 says in words that nothing is left.</summary>
		[TestMethod]
		public void AnItemThatCannotBeRead_GoesWithItsText() {
			string broken=NewItems(1).Dequeue().Replace("080001000","08000x000");
			_kit.WithService(Mailbox(new Queue<string>(new[] { broken,"1,0,000,SYNPREFIX   NO MORE ITEMS" })),Fetch);
			Assert.AreEqual(2,_api.ListRequests.Count);
			Assert.AreEqual(("Answered",broken.Substring(8)),(_api.ListRequests[0].Finish!.Result,_api.ListRequests[0].Finish!.ResponseText));
			Assert.IsTrue(_api.ListRequests.All(x => x.Finish!.CanadianAnswer==null));
		}

		///<summary>The API says when to ask no further, also after an answer that nobody can use: the same would come for ever. Staff read that it was not simply empty.</summary>
		[TestMethod]
		public void AnAnswerThatNobodyCanUse_EndsTheMailbox_AndIsSaid() {
			_api.FuncMakeRequestOutcome=(begin,finish) => new CanadianOutcome { IsLastItem=true };
			string broken=NewItems(1).Dequeue().Replace("080001000","08000x000");
			foreach(string answer in new[] { broken,NewItems(1).Dequeue() }) {
				_api.ListRequests.Clear();
				Queue<string> queueItems=new Queue<string>(new[] { answer,answer });
				_kit.WithService(Mailbox(queueItems),() => StringAssert.Contains(Assert.ThrowsExactly<CanadianCarrierRefusedException>(Fetch).Message,CanadianRequester.TextMailboxNotRead));
				Assert.AreEqual((1,1,0),(_api.ListRequests.Count,queueItems.Count,CountNotes()));
			}
		}

		///<summary>The API takes a result from the user who began (403 other_user). With somebody else signed in the note stays, and with it the carrier's answer.</summary>
		[TestMethod]
		public void AnotherUserSignsInNext_TheNoteStaysForTheFirst() {
			Canadian.TimeSpanWaitForAnswer=TimeSpan.FromMilliseconds(300);
			_api.ActionBefore=x => {
				if(x=="finishLegacyRequest") {
					throw new ProgramStopsException();
				}
			};
			_kit.WithService(x => null,() => Assert.ThrowsExactly<ProgramStopsException>(Fetch));
			_api.ActionBefore=x => {
				if(x=="finishLegacyRequest") {
					throw FakeLegacySendApi.Refuse(x,403,"other_user");
				}
			};
			Recover();
			Assert.AreEqual(1,CountNotes());
			_kit.WriteAnswer("."+_kit.ListMessages.Single().Substring(15,3),NewItems(1).Dequeue());
			Recover();
			Assert.AreEqual((1,null),(CountNotes(),_api.ListRequests.Single().Finish));
			_api.ActionBefore=null;
			Recover();
			Assert.AreEqual((0,"Answered",1),(CountNotes(),_api.ListRequests.Single().Finish!.Result,_api.ListRequests.Single().Finish!.CanadianAnswer!.Message.OfficeSequenceNumber));
		}

		///<summary>Bug 55: the payments of the carriers after one that refused stayed in their mailboxes.</summary>
		[TestMethod]
		public void ACarrierThatRefuses_DoesNotKeepTheOthersWaiting() {
			CanadaKit.NewEtransNumbers();
			Carrier carrierOther=CanadaKit.NewCarrier(_scenario.Network);
			foreach(Carrier carrier in new[] { _scenario.Carrier1,carrierOther }) {
				Etranss.Insert(new Etrans { Etype=EtransType.Claim_CA,CarrierNum=carrier.CarrierNum });//in use
			}
			List<string> listAsked=new List<string>();
			string message="";
			CanadaKit.WithPref(PrefName.ClearinghouseDefaultDent,_kit.ClearinghouseClin.HqClearinghouseNum,() => _kit.WithService(x => {
				string electId=x.Substring(22,6);
				listAsked.Add(electId);
				return listAsked.Count==1 ? CanadaKit.Answer(x,"11",("A05",electId),("A07","0"),("A11","N"),("B01",CanadaKit.ProviderNumber),("B02",CanadaKit.OfficeNumber),("G01",""),("G05","R"),("G06","1"),("G07",""),
					("G04","0"),("G27","E"),("G31","0"),("G39","0"),("G42","3"),("F07","0"),("G08","124")) : CanadaKit.MailboxEmpty(x,electId);
			},() => message=Assert.ThrowsExactly<ApplicationException>(() => WhileTheApiKeeps(() => CanadianOutput.GetOutstandingForDefault(_scenario.ProviderTreat,"04"))).Message));
			CollectionAssert.AreEquivalent(new[] { _scenario.Carrier1.ElectID,carrierOther.ElectID },listAsked);
			StringAssert.Contains(message,"error:");
		}

		private Claim NewClaimSent(Action<Claim>? actionFill=null) {
			Claim claim=_scenario.NewClaim(actionFill:actionFill);
			CanadaKit.NewEtransNumbers();
			_kit.WithService(x => CanadaKit.ClaimAck(x,_scenario.Carrier1.ElectID),() => Canadian.SendClaim(_kit.ClearinghouseClin,Claims.GetQueueList(claim.ClaimNum,0,0).Single(),false,true,null,null,null));
			_kit.ListMessages.Clear();
			return Claims.GetClaim(claim.ClaimNum);
		}

		///<summary>Bug 51: a reversal without an answer was told as an error, as if the claim still stood.</summary>
		[TestMethod]
		public void AReversal_TakenRefusedOrNotKnown() {
			Claim claim=NewClaimSent();
			string Reverse() {
				string error="";
				WhileTheApiKeeps(() => {
					try {
						CanadianOutput.SendClaimReversal(_kit.ClearinghouseClin,claim,_scenario.Plan1,_scenario.Sub1,true,null);
					}
					catch(ApplicationException ex) {
						error=ex.Message;
					}
				});
				return error;
			}
			_api.SequenceNumberReversed=1;//the claim's own message
			_kit.WithService(x => CanadaKit.ReversalAck(x,_scenario.Carrier1.ElectID,"A"),() => Assert.AreEqual("",Reverse()));
			Assert.AreEqual("000001",_kit.ListMessages.Single().Substring(12,6));
			Assert.AreEqual(("ClaimReversal",claim.ClaimNum,"12"),(_api.ListRequests.Single().Begin.Kind,_api.ListRequests.Single().Begin.ClaimNum,_api.ListRequests.Single().Finish!.CanadianAnswer!.Message.MessageType));
			_kit.WithService(x => CanadaKit.ReversalAck(x,_scenario.Carrier1.ElectID,"R"),() => StringAssert.StartsWith(Reverse(),"Failed to reverse claim\r\nReversal was rejected"));
			//The API goes away when the carrier has answered: what the carrier said is told all the same, and never as a failure of what it did.
			_api.ActionBefore=x => {
				if(x=="finishLegacyRequest") {
					throw FakeLegacySendApi.Away(x);
				}
			};
			_kit.WithService(x => CanadaKit.ReversalAck(x,_scenario.Carrier1.ElectID,"A"),() => StringAssert.StartsWith(Reverse(),"The carrier reversed the claim."));
			_kit.WithService(x => CanadaKit.ReversalAck(x,_scenario.Carrier1.ElectID,"R"),() => StringAssert.StartsWith(Reverse(),"Failed to reverse claim\r\nReversal was rejected"));
			_api.ActionBefore=null;
			_api.ActionFinishingRequest=x => {
				if(x.CanadianAnswer!=null) {
					throw FakeLegacySendApi.Refuse("finishLegacyRequest",400,"validation_failed");
				}
			};
			_kit.WithService(x => CanadaKit.ReversalAck(x,_scenario.Carrier1.ElectID,"A"),() => StringAssert.Contains(Reverse(),"it is not known whether the claim was reversed"));
			_api.ActionFinishingRequest=null;
			Canadian.TimeSpanWaitForAnswer=TimeSpan.FromMilliseconds(300);
			_kit.WithService(x => null,() => StringAssert.StartsWith(Reverse(),"It is not known whether the claim was reversed."));
			Assert.AreEqual("Unknown",_api.ListRequests.Last().Finish!.Result);
		}

		///<summary>What it asks of staff is an alert of the API's, and is not said a second time by the program.</summary>
		[TestMethod]
		public void AReversalsAnswer_ThatComesLate_IsToldToTheApi_WhichAlertsStaff() {
			Claim claim=NewClaimSent();
			_api.SequenceNumberReversed=1;
			Canadian.TimeSpanWaitForAnswer=TimeSpan.FromMilliseconds(300);
			foreach(string status in new[] { "A","R" }) {
				_kit.WithService(x => null,() => WhileTheApiKeeps(() => Assert.ThrowsExactly<ApplicationException>(
					() => CanadianOutput.SendClaimReversal(_kit.ClearinghouseClin,claim,_scenario.Plan1,_scenario.Sub1,true,null))));
				Recover();
				_kit.WriteAnswer(".001",CanadaKit.ReversalAck(_kit.ListMessages.Last(),_scenario.Carrier1.ElectID,status));
				Recover();
				List<string> listShown=new List<string>();
				LegacySendRecovery.ShowLeft(NewJournal(),listShown.Add);
				Assert.AreEqual(0,listShown.Count);
				Assert.AreEqual(("Answered",status),(_api.ListRequests.Last().Finish!.Result,_api.ListRequests.Last().Finish!.CanadianAnswer!.Message.AckCode));
				Assert.AreEqual(0,CountNotes());
			}
		}

		///<summary>The file was written before the note had its name: after a stop the API heard that nothing was made, and the next file could get the same numbers.</summary>
		[TestMethod]
		public void RamqsFile_IsKnownAfterAStop() {
			Clearinghouse clearinghouse=NewRamq();
			Claim claim=_scenario.NewClaim();
			List<ClaimSendQueueItem> listClaimSendQueueItems=Claims.GetQueueList(claim.ClaimNum,0,0).ToList();
			//Without room for the note there is no file either.
			_actionWriting=x => {
				if(x==LegacySendStep.FileNamed) {
					throw new IOException("There is not enough space on the disk.");
				}
			};
			List<string> listShown=new List<string>();
			WhileTheApiKeeps(() => Eclaims.SendBatch(clearinghouse,listClaimSendQueueItems,EnumClaimMedType.Dental,null,null,listShown.Add,isAutomatic:true));
			Assert.AreEqual(0,Directory.GetFiles(_kit.Kit.ExportPath).Length);
			StringAssert.Contains(listShown.Single(),"Is the disk full?");
			Assert.IsNull(_api.ListSends.Single().ListFinishes.Single().HandedOver);
			_api.ListSends.Clear();
			foreach(bool isKnown in new[] { false,true }) {
				if(isKnown) {
					_api.ActionBefore=x => {
						if(x=="finishLegacyClaimSend") {
							throw new ProgramStopsException();
						}
					};
				}
				else {
					_actionWriting=x => {
						if(x==LegacySendStep.Known) {
							throw new ProgramStopsException();
						}
					};
				}
				Assert.ThrowsExactly<ProgramStopsException>(
					() => WhileTheApiKeeps(() => Eclaims.SendBatch(clearinghouse,listClaimSendQueueItems,EnumClaimMedType.Dental,null,null,x => { },isAutomatic:true)));
				_actionWriting=null;
				_api.ActionBefore=null;
				string file=Path.GetFileName(Directory.GetFiles(_kit.Kit.ExportPath,"*.zip").Single());
				Recover();
				FinishLegacyClaimSendRequest finishLegacyClaimSendRequest=_api.ListSends.Last().ListFinishes.Single();
				Assert.AreEqual(("NotSent","FileWritten"),(finishLegacyClaimSendRequest.Result,finishLegacyClaimSendRequest.HandedOver),"Known: "+isKnown);
				StringAssert.Contains(finishLegacyClaimSendRequest.Reason,file);
				StringAssert.Contains(finishLegacyClaimSendRequest.MessageText,isKnown ? " NCE=\"0002\" " : " NCE=\"0001\" ");
				File.Delete(Path.Combine(_kit.Kit.ExportPath,file));
				Assert.AreEqual(0,CountNotes());
			}
		}

		private Clearinghouse NewRamq() {
			Clearinghouse clearinghouse=_kit.Kit.NewClearinghouse(EclaimsCommBridge.Ramq);
			clearinghouse.Eformat=ElectronicClaimFormat.Ramq;
			clearinghouse.SenderTIN="18000";
			Clearinghouses.Insert(clearinghouse);
			Clearinghouses.RefreshCache();
			return Clearinghouses.OverrideFields(Clearinghouses.GetClearinghouse(clearinghouse.ClearinghouseNum),0);
		}

		///<summary>Bug 52: each message that failed had all of the claim's files sent again.</summary>
		[TestMethod]
		public void AttachmentsThatWent_AreNamed_AndDoNotGoAgain() {
			BClaimDb.SetStorage(DataStorageType.LocalAtoZ);
			Claim claim=NewClaimSent();
			for(int i=1;i<=2;i++) {//too large for one message
				string nameFile=Guid.NewGuid().ToString("N")+".pdf";
				File.WriteAllBytes(Path.Combine(EmailAttaches.GetAttachPath(),nameFile),new byte[5000000-i]);
				claim.Attachments.Add(new ClaimAttach { ClaimNum=claim.ClaimNum,DisplayedFileName="file"+i+".pdf",ActualFileName=nameFile });
			}
			HashSet<string> hashSetSent=new HashSet<string>();
			string TakeIt(string message) => CanadaKit.Answer(message,"19",("A05",_scenario.Carrier1.ElectID),("A07","0"),("A11","N"),("B01",CanadaKit.ProviderNumber),("B02",CanadaKit.OfficeNumber),("G01","SYNREF00000001"),
				("G05","A"),("G06","0"),("G07",""),("G31","0"));
			void SendThem() => WhileTheApiKeeps(() => CanadianOutput.SendAttachments(_kit.ClearinghouseClin,claim.PatNum,_scenario.Plan1,_scenario.Sub1,claim,hashSetSent));
			string error="";
			_kit.WithService(x => _kit.ListMessages.Count==1 ? TakeIt(x) : CanadaKit.Refusal,() => error=Assert.ThrowsExactly<ApplicationException>(SendThem).Message);
			StringAssert.Contains(error,"These attachments were not sent:\r\n- file2.pdf");
			StringAssert.Contains(error,"These were sent, and do not go again while the claim stays open:\r\n- file1.pdf");
			_kit.WithService(TakeIt,SendThem);
			Assert.AreEqual(3,_kit.ListMessages.Count);
			Assert.AreEqual(_kit.ListMessages[1].Substring(200,100),_kit.ListMessages[2].Substring(200,100),"The second file alone.");
			Assert.AreEqual(2,hashSetSent.Count);
		}

		[TestMethod]
		public void EligibilityAndReconciliations_AreAskedAndRecorded() {
			DateTime date=new DateTime(2026,3,2);
			_kit.WithService(x => {
				switch(x.Substring(20,2)) {
					case "08":
						return CanadaKit.Answer(x,"18",("A05",_scenario.Carrier1.ElectID),("A07","0"),("A11","N"),("B01",CanadaKit.ProviderNumber),("B02",CanadaKit.OfficeNumber),("G01",""),("G05","E"),("G06","0"),("G07",""),
							("G31","0"),("G42","8"));
					case "06":
						return CanadaKit.Answer(x,"16",("A07","0"),("A11","N"),("B04",CanadaKit.OfficeNumber),("G01",""),("G05","A"),("G06","0"),("G11","0"),("G34",""),("G35",""),("G36","0"),("G37","0"),("G33","0"),
							("F38",x.Substring(x.Length-1)),("G62","2"));
					default:
						return CanadaKit.Answer(x,"15",("A07","0"),("A11","N"),("B02",CanadaKit.OfficeNumber),("G01",""),("G05","A"),("G06","0"),("G11","0"),("G34",""),("G35",""),("G36","0"),("G37","0"),("G33","0"));
				}
			},() => WhileTheApiKeeps(() => {
				CanadianOutput.SendElegibility(_kit.ClearinghouseClin,_scenario.Spouse.PatNum,_scenario.Plan1,date,Relat.Spouse,"02",false,_scenario.Sub1,true,null);
				CanadianOutput.GetPaymentReconciliations(_kit.ClearinghouseClin,_scenario.Carrier1,_scenario.ProviderTreat,_scenario.ProviderBill,date,0,true,null);
				CanadianOutput.GetSummaryReconciliation(_kit.ClearinghouseClin,CanadianOutput.MakeCarrierOfAll(CanSupTransTypes.RequestForSummaryReconciliation_05),null,_scenario.ProviderTreat,date,true,null);
			}));
			CollectionAssert.AreEqual(new[] { "EligibilityCanada","PaymentReconciliation","PaymentReconciliation","SummaryReconciliation" },_api.ListRequests.Select(x => x.Begin.Kind).ToList(),"Both pages.");
			Assert.IsTrue(_api.ListRequests.All(x => x.Finish!.Result=="Answered" && x.Finish.CanadianAnswer!=null));
			Assert.AreEqual((_scenario.Spouse.PatNum,_scenario.Plan1.PlanNum),(_api.ListRequests[0].Begin.PatNum,_api.ListRequests[0].Begin.PlanNum));
			Assert.IsNull(_api.ListRequests.Last().Begin.CarrierNum,"All of them.");
		}

		///<summary>A birth date that is hidden from this user is answered only for a message that is begun: read after the begin, before the file. Without it nothing goes, and the API is told that.</summary>
		[TestMethod]
		public void AHiddenBirthDate_IsReadOnceTheMessageIsBegun() {
			DateTime date=new DateTime(2026,3,2);
			CanadianRequestData Load() {
				CanadianRequestData canadianRequestData=CanadianOutput.LoadEligibility(_kit.ClearinghouseClin,_scenario.Spouse.PatNum,_scenario.Plan1,date,Relat.Spouse,"02",_scenario.Sub1);
				canadianRequestData.Patient_=canadianRequestData.Patient_.Copy();
				canadianRequestData.Patient_.Birthdate=DateTime.MinValue;
				canadianRequestData.Patient_.AddColumnNotKnown(nameof(Patient.Birthdate));
				return canadianRequestData;
			}
			Assert.IsFalse(Load().Patient_.IsBirthdateTold);
			int countBegun=-1;
			try {
				CanadianBirthdates.FuncReadForTests=x => {
					countBegun=_api.ListRequests.Count;
					Assert.AreEqual(0,Directory.GetFiles(_kit.Kit.ExportPath).Length,"Not handed over yet.");
					return Patients.GetPat(x.PatNum);
				};
				_kit.WithService(x => CanadaKit.MailboxEmpty(x,_scenario.Carrier1.ElectID),() => CanadianRequester.AskEligibility(_kit.ClearinghouseClin,Load(),null));
				Assert.AreEqual(1,countBegun);
				StringAssert.Contains(_kit.ListMessages.Single(),_scenario.Spouse.Birthdate.ToString("yyyyMMdd"));
				CanadianBirthdates.FuncReadForTests=x => throw new ApiException("getPatient",403,"no_claim_to_send","req-1","Synthetic refusal.");
				CanadianRequestResult canadianRequestResult=null!;
				_kit.WithService(x => CanadaKit.Refusal,() => canadianRequestResult=CanadianRequester.AskEligibility(_kit.ClearinghouseClin,Load(),null));
				Assert.AreEqual(ClaimSendOutcome.NotSent,canadianRequestResult.Outcome);
				Assert.AreEqual(1,_kit.ListMessages.Count,"Nothing went.");
				Assert.AreEqual("Failed",_api.ListRequests.Last().Finish!.Result);
				Assert.AreEqual(0,CountNotes());
			}
			finally {
				CanadianBirthdates.FuncReadForTests=null;
			}
		}

		///<summary>A server of before (1.0.0) doesn't list ClaimsCanada: nothing of Canada's is asked of it, sent or written, and staff read why. So it is with one that does not answer.</summary>
		[TestMethod]
		public void AServerThatDoesNotKnowCanada_IsNotAsked() {
			ApiClaims.FuncIsCanadaServedOverride=() => false;
			Claim claim=_scenario.NewClaim();
			_kit.WithService(x => CanadaKit.Refusal,() => WhileTheApiKeeps(() => {
				Assert.AreEqual(ClaimsLegacySetting.TextCanadaNotSent,Assert.ThrowsExactly<ApplicationException>(() => CanadianOutput.SendElegibility(_kit.ClearinghouseClin,_scenario.Spouse.PatNum,_scenario.Plan1,
					new DateTime(2026,3,2),Relat.Spouse,"02",false,_scenario.Sub1,true,null)).Message);
				Assert.AreEqual(ClaimsLegacySetting.TextCanadaNotSent,Assert.ThrowsExactly<ApplicationException>(() => CanadianRequester.FetchOutstanding(_kit.ClearinghouseClin,
					CanadianOutput.LoadOutstanding(_kit.ClearinghouseClin,_scenario.ProviderTreat,"04",_scenario.Carrier1,_scenario.Network),null,null)).Message);
				List<string> listShown=new List<string>();
				Assert.IsFalse(CanadianSender.Send(_kit.ClearinghouseClin,Claims.GetQueueList(claim.ClaimNum,0,0).Single(),new ClaimLaunchReport(),listShown.Add).IsSent);
				Assert.AreEqual(ClaimsLegacySetting.TextCanadaNotSent,listShown.Single());
			}));
			Assert.AreEqual(0,_kit.ListMessages.Count);
			Assert.AreEqual(0,_api.CountCalls);
			StringAssert.Contains(ClaimsLegacySetting.GetCanadaRefusal(ClaimsAreaOwner.ApiProgramSends,"en-CA"),"does not start on a computer set to Canada");
			ApiClaims.FuncIsCanadaServedOverride=() => true;
			Assert.AreEqual("",ClaimsLegacySetting.GetCanadaRefusal(ClaimsAreaOwner.ApiProgramSends,"en-CA"));
		}

		///<summary>RAMQ: a file for staff to upload. The claims are not sent, and their numbers stay with the API.</summary>
		[TestMethod]
		public void RamqsFile_IsMadeWithTheApisNumbers() {
			Clearinghouse clearinghouse=NewRamq();
			Claim claim=_scenario.NewClaim();
			List<ClaimSendQueueItem> listClaimSendQueueItems=Claims.GetQueueList(claim.ClaimNum,0,0).ToList();
			List<string> listShown=new List<string>();
			WhileTheApiKeeps(() => Assert.IsFalse(Eclaims.SendBatch(clearinghouse,listClaimSendQueueItems,EnumClaimMedType.Dental,null,null,listShown.Add,isAutomatic:true)));
			FinishLegacyClaimSendRequest finishLegacyClaimSendRequest=_api.ListSends.Single().ListFinishes.Single();
			string file=Path.GetFileName(Directory.GetFiles(_kit.Kit.ExportPath,"*.zip").Single());
			Assert.AreEqual(("NotSent","FileWritten","Not sent: Open PMS cannot upload claims to RAMQ. File: "+file),(finishLegacyClaimSendRequest.Result,finishLegacyClaimSendRequest.HandedOver,finishLegacyClaimSendRequest.Reason));
			StringAssert.Contains(finishLegacyClaimSendRequest.MessageText," NCE=\"0001\" ");
			StringAssert.Contains(listShown.Single(),file);
			Assert.AreEqual(0,CountNotes());
		}
	}
}
