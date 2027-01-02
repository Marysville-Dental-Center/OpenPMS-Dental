// A message to Canada's claim networks and its answer (docs/specs/canada-claims-program.md, C1): nothing goes twice and no answer is lost, wherever the program, the computer or the CDA service stops.
// The service is the test's own; no test reaches a network. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Eclaims;

namespace BCLAIMTests {
	[TestClass]
	public class CanadaExchangeTests {
		private const string ELECT_ID="770001";
		private CanadaKit _kit=null!;
		private LegacySendJournal _legacySendJournal=null!;

		[TestInitialize]
		public void TestInitialize() {
			BClaimDb.Begin();
			_kit=new CanadaKit();
			_legacySendJournal=new LegacySendJournal(FolderNotes,"https://api.example.com",TimeProvider.System,x => { });
		}

		[TestCleanup]
		public void TestCleanup() {
			_kit?.Dispose();
		}

		private string FolderNotes => Path.Combine(_kit.Kit.Folder,"Notes");

		///<summary>A message of this type, with nothing in it that the service looks at but its number.</summary>
		private static string Message(int sequenceNumber,string type="01") {
			return "SYNPREFIX   "+sequenceNumber.ToString("000000",CultureInfo.InvariantCulture)+"04"+type+ELECT_ID+new string('0',60);
		}

		private static string Eob(string message) {
			return CanadaKit.Eob(message,ELECT_ID,1000,new[] { 1000 },note:"Synthetic note");
		}

		private CdaAnswer Read(byte[] arrayBytes) {
			return Canadian.ReadAnswer(arrayBytes,_kit.ClearinghouseClin);
		}

		private CdaExchange NewExchange(LegacySendNote? legacySendNote,int milliseconds=20000) {
			return new CdaExchange(_kit.Kit.ExportPath,legacySendNote,TimeSpan.FromMilliseconds(milliseconds),Read,"No answer.");
		}

		private LegacySendNote NewNote() {
			LegacySendNote legacySendNote=_legacySendJournal.Open();
			Assert.IsTrue(_legacySendJournal.AddAsking(legacySendNote,1,"SYNTHETIC",new OpenPmsDentalBusiness.Api.BeginLegacyClaimSendRequest { ClaimNums=new List<long> { 1 } },"key"));
			legacySendNote.Add(LegacySendStep.Begun,x => x.LegacySendNum=5);
			return legacySendNote;
		}

		private sealed class StopException:Exception {
		}

		///<summary>The program stops while it waits. The note is what it left.</summary>
		private LegacySendNote StopWhileWaiting(string message) {
			LegacySendNote legacySendNote=NewNote();
			Assert.ThrowsExactly<StopException>(() => NewExchange(legacySendNote).Run(message,() => throw new StopException()));
			legacySendNote.Dispose();
			return _legacySendJournal.TakeLeft().Single();
		}

		private List<string> GetFiles() {
			return LegacySendKit.GetNames(_kit.Kit.ExportPath);
		}

		///<summary>Bug 49: the answer's file was deleted before anything was stored.</summary>
		[TestMethod]
		public void TheAnswer_IsInTheNoteBeforeItsFileGoes() {
			string message=Message(8);
			CdaAnswer cdaAnswer=null!;
			LegacySendNote legacySendNote=NewNote();
			_kit.WithService(Eob,() => cdaAnswer=NewExchange(legacySendNote).Run(message));
			Assert.AreEqual(Eob(message).Substring(8),cdaAnswer.Text);
			Assert.AreEqual(ClaimSendOutcome.Sent,cdaAnswer.Outcome);
			Assert.AreEqual(0,GetFiles().Count,"Nothing of the claim is left in the folder.");
			legacySendNote.Dispose();//the program stops before the OpenPMS API has the answer
			Assert.IsFalse(File.ReadAllText(Directory.GetFiles(FolderNotes).Single()).Contains("Synthetic note"),"Protected.");
			using LegacySendNote legacySendNoteLeft=_legacySendJournal.TakeLeft().Single();
			Assert.AreEqual(LegacyFinish.StateSent,legacySendNoteLeft.Entry.Result);
			Assert.IsTrue(CdaLateAnswer.IsOfCda(legacySendNoteLeft.Entry));
			Assert.AreEqual(cdaAnswer.Text,CdaLateAnswer.Look(legacySendNoteLeft,Read).Answer!.Text);
			Assert.AreEqual(cdaAnswer.Text,CdaLateAnswer.Look(legacySendNoteLeft,Read).Answer!.Text,"As often as the API does not answer.");
		}

		[TestMethod]
		public void WithoutANote_TheFileStaysUntilTheAnswerIsStored() {
			CdaExchange cdaExchange=NewExchange(null);
			_kit.WithService(Eob,() => Assert.AreEqual("",cdaExchange.Run(Message(8)).Error));
			CollectionAssert.Contains(GetFiles(),"output.008");
			cdaExchange.Stored();
			Assert.AreEqual(0,GetFiles().Count);
		}

		///<summary>Bug 48: an answer that came after the 120 seconds was never read, and deleted 1000 messages later.</summary>
		[TestMethod]
		public void AnAnswerThatComesLate_IsFound() {
			string message=Message(7);
			LegacySendNote legacySendNote=NewNote();
			_kit.WithService(x => null,() => Assert.AreEqual(ClaimSendOutcome.NotKnown,NewExchange(legacySendNote,300).Run(message).Outcome));
			legacySendNote.Dispose();
			LegacySendNote legacySendNoteLeft=_legacySendJournal.TakeLeft().Single();
			Assert.AreEqual(LegacyFinish.StateUnknown,legacySendNoteLeft.Entry.Result);
			Assert.IsNull(CdaLateAnswer.Look(legacySendNoteLeft,Read).Answer,"Not yet.");
			_kit.WriteAnswer(".007",Eob(message));
			Assert.AreEqual(Eob(message).Substring(8),CdaLateAnswer.Look(legacySendNoteLeft,Read).Answer!.Text);
			Assert.AreEqual(LegacyFinish.StateSent,legacySendNoteLeft.Entry.Result);
			Assert.AreEqual(0,GetFiles().Count);
			legacySendNoteLeft.Dispose();
			using LegacySendNote legacySendNoteAgain=_legacySendJournal.TakeLeft().Single();
			Assert.IsNotNull(legacySendNoteAgain.Entry.Answer,"On the disk.");
		}

		[TestMethod]
		public void AStopWhileWaiting_TakesTheMessageBack_OrFindsItsAnswer() {
			string message=Message(9);
			using(LegacySendNote legacySendNote=StopWhileWaiting(message)) {
				CollectionAssert.AreEqual(new[] { "input.009" },GetFiles());
				CdaFound cdaFound=CdaLateAnswer.Look(legacySendNote,Read);
				Assert.IsNull(cdaFound.Answer);
				Assert.IsFalse(cdaFound.IsNotHandedOver,"The service may have it in hand.");
				Assert.AreEqual("",cdaFound.PathLeft);
				Assert.AreEqual(0,GetFiles().Count,"A service that starts later finds nothing to send.");
				_kit.WriteAnswer(".009",CanadaKit.ClaimAck(message,ELECT_ID));
				Assert.IsNotNull(CdaLateAnswer.Look(legacySendNote,Read).Answer);
			}
		}

		[TestMethod]
		public void AMessageThatWasNeverGivenToTheService_DidNotGo() {
			using LegacySendNote legacySendNote=StopWhileWaiting(Message(10));
			File.Move(Path.Combine(_kit.Kit.ExportPath,"input.010"),Path.Combine(_kit.Kit.ExportPath,"tempinput.010"));//as it is before it gets its name
			Assert.IsTrue(CdaLateAnswer.Look(legacySendNote,Read).IsNotHandedOver);
			Assert.AreEqual(0,GetFiles().Count);
		}

		private void FillTheDiskAt(LegacySendStep legacySendStepFull) {
			_legacySendJournal.ActionWriting=x => {
				if(x==legacySendStepFull) {
					throw new IOException("There is not enough space on the disk.");
				}
			};
		}

		///<summary>The message went out without a note: after a stop nobody would have looked for its answer.</summary>
		[TestMethod]
		public void TheDiskIsFull_NothingIsHandedOverWithoutANote() {
			using LegacySendNote legacySendNote=NewNote();
			FillTheDiskAt(LegacySendStep.HandingOver);
			CdaAnswer cdaAnswer=null!;
			_kit.WithService(Eob,() => cdaAnswer=NewExchange(legacySendNote).Run(Message(21)));
			Assert.AreEqual(ClaimSendOutcome.NotSent,cdaAnswer.Outcome);
			StringAssert.Contains(cdaAnswer.Error,"Is the disk full?");
			Assert.AreEqual((0,0),(_kit.ListMessages.Count,GetFiles().Count));
		}

		///<summary>The note went, the answer's file stayed, and nothing pointed to it any more: of an item of the mailbox it is the only copy.</summary>
		[TestMethod]
		public void TheDiskIsFullWhenTheAnswerComes_TheNoteStillLeadsToItsFile() {
			string message=Message(22);
			LegacySendNote legacySendNote=NewNote();
			FillTheDiskAt(LegacySendStep.Known);
			_kit.WithService(Eob,() => Assert.AreEqual(ClaimSendOutcome.Sent,NewExchange(legacySendNote).Run(message).Outcome));
			legacySendNote.Dispose();
			CollectionAssert.Contains(GetFiles(),"output.022");
			_legacySendJournal.ActionWriting=null;
			using LegacySendNote legacySendNoteLeft=_legacySendJournal.TakeLeft().Single();
			Assert.AreEqual(Eob(message).Substring(8),CdaLateAnswer.Look(legacySendNoteLeft,Read).Answer!.Text);
			Assert.AreEqual(0,GetFiles().Count);
		}

		///<summary>The other computer has given the message its name, and then its drive is gone: every file looks as if it was not there. The claim was told as not sent, and could go twice.</summary>
		[TestMethod]
		public void TheFoldersDriveGoesAwayAtTheHandOver_NobodyKnows() {
			string pathAway=_kit.Kit.ExportPath+"-away";
			using LegacySendNote legacySendNote=NewNote();
			CdaExchange cdaExchange=NewExchange(legacySendNote,300);
			cdaExchange.ActionRenaming=() => {
				File.Move(Path.Combine(_kit.Kit.ExportPath,"tempinput.023"),Path.Combine(_kit.Kit.ExportPath,"input.023"));
				Directory.Move(_kit.Kit.ExportPath,pathAway);
			};
			try {
				Assert.AreEqual(ClaimSendOutcome.NotKnown,cdaExchange.Run(Message(23)).Outcome);
				Assert.AreEqual(LegacyFinish.StateUnknown,legacySendNote.Entry.Result);
			}
			finally {
				Directory.Move(pathAway,_kit.Kit.ExportPath);
			}
			//Gone before there was anything to rename: nothing went, and nobody has to ask.
			using LegacySendNote legacySendNoteNext=NewNote();
			CdaExchange cdaExchangeNext=new CdaExchange(Path.Combine(_kit.Kit.ExportPath,"Gone"),legacySendNoteNext,TimeSpan.FromMilliseconds(300),Read,"No answer.");
			Assert.AreEqual(ClaimSendOutcome.NotSent,cdaExchangeNext.Run(Message(24)).Outcome);
		}

		///<summary>An answer to the message 1000 numbers before, which comes now, is not this one's.</summary>
		[TestMethod]
		public void AnOldMessagesAnswer_ThatComesMeanwhile_IsNotTaken() {
			string message=Message(1025);
			CdaAnswer cdaAnswer=null!;
			using LegacySendNote legacySendNote=NewNote();
			_kit.WithService(x => {
				_kit.WriteAnswer(".025",Eob(Message(25)));
				Thread.Sleep(700);
				return Eob(x);
			},() => cdaAnswer=NewExchange(legacySendNote).Run(message));
			Assert.AreEqual("001025",cdaAnswer.Text.Substring(12,6));
		}

		///<summary>Another Windows user's note, or another computer's, waits for an answer that is there. A new message with the same file name deleted it unread.</summary>
		[TestMethod]
		public void AnAnswerThatNobodyHasReadYet_IsKeptForItsNote() {
			using LegacySendNote legacySendNoteOther=StopWhileWaiting(Message(26));
			File.Delete(Path.Combine(_kit.Kit.ExportPath,"input.026"));
			_kit.WriteAnswer(".026",Eob(Message(26)));
			LegacySendNote legacySendNote=_legacySendJournal.Open();
			legacySendNote.Add(LegacySendStep.Begun,x => x.LegacySendNum=6);
			_kit.WithService(Eob,() => Assert.AreEqual("001026",NewExchange(legacySendNote).Run(Message(1026)).Text.Substring(12,6)));
			legacySendNote.Delete();
			Assert.AreEqual("000026",CdaLateAnswer.Look(legacySendNoteOther,Read).Answer?.Text.Substring(12,6));
			Assert.AreEqual(0,GetFiles().Count,string.Join(" ",GetFiles()));
			//A note that has its answer, and that the API refuses: looked at with every heartbeat, and the files of a newer message are not its own.
			_kit.WriteAnswer(".026",Eob(Message(2026)));
			File.WriteAllText(Path.Combine(_kit.Kit.ExportPath,"_nput.026"),Message(2026));
			Assert.IsNotNull(CdaLateAnswer.Look(legacySendNoteOther,Read).Answer);
			CollectionAssert.AreEquivalent(new[] { "_nput.026","output.026" },GetFiles());
		}

		///<summary>An answer put aside goes once no note can wait for it any more, not before; so does, with its note, the message that the service left behind.</summary>
		[TestMethod]
		public void NothingOfAPatients_StaysForGood() {
			string pathOld=Path.Combine(_kit.Kit.ExportPath,"unread-000031.031");
			string pathNew=Path.Combine(_kit.Kit.ExportPath,"unread-000032.032");
			File.WriteAllText(pathOld,Eob(Message(31)));
			File.SetLastWriteTimeUtc(pathOld,DateTime.UtcNow-LegacySendRecovery.TimeSpanKept-TimeSpan.FromHours(1));
			File.WriteAllText(pathNew,Eob(Message(32)));
			File.SetLastWriteTimeUtc(pathNew,DateTime.UtcNow-LegacySendRecovery.TimeSpanKept+TimeSpan.FromHours(1));
			using LegacySendNote legacySendNote=NewNote();
			_kit.WithService(x => null,() => NewExchange(legacySendNote,300).Run(Message(33)));
			CollectionAssert.AreEquivalent(new[] { "_nput.033","unread-000032.032" },GetFiles());
			CdaLateAnswer.RemoveLeft(legacySendNote.Entry);
			CollectionAssert.AreEqual(new[] { "unread-000032.032" },GetFiles());
			File.WriteAllText(Path.Combine(_kit.Kit.ExportPath,"_nput.033"),Message(1033));
			CdaLateAnswer.RemoveLeft(legacySendNote.Entry);
			CollectionAssert.Contains(GetFiles(),"_nput.033","Another message's.");
		}

		///<summary>The names begin again after 1000 messages, and a reversal has the number of its claim's message.</summary>
		[TestMethod]
		public void AnotherMessagesAnswer_IsLeftAlone() {
			using LegacySendNote legacySendNote=StopWhileWaiting(Message(1011));
			foreach(string answer in new[] { Eob(Message(11)),CanadaKit.ReversalAck(Message(1011),ELECT_ID,"A") }) {
				_kit.WriteAnswer(".011",answer);
				Assert.IsNull(CdaLateAnswer.Look(legacySendNote,Read).Answer);
				CollectionAssert.AreEqual(new[] { "output.011" },GetFiles());
			}
			_kit.WriteAnswer(".011",Eob(Message(1011)));
			File.SetLastWriteTimeUtc(Path.Combine(_kit.Kit.ExportPath,"output.011"),DateTime.UtcNow.AddHours(-1));
			Assert.IsNull(CdaLateAnswer.Look(legacySendNote,Read).Answer,"Older than its message.");
		}

		[TestMethod]
		public void AnItemOfTheMailbox_HasTheNumberOfItsOwnClaim() {
			using LegacySendNote legacySendNote=StopWhileWaiting(Message(12,"04"));
			_kit.WriteAnswer(".012",Eob(Message(345)));
			Assert.AreEqual("000345",CdaLateAnswer.Look(legacySendNote,Read).Answer!.Text.Substring(12,6));
		}

		[TestMethod]
		public void AnAnswerThatIsStillBeingWritten_IsReadWhole() {
			string message=Message(13);
			string answer=Eob(message);
			CdaAnswer cdaAnswer=null!;
			using LegacySendNote legacySendNote=NewNote();
			_kit.WithService(x => {
				using FileStream fileStream=new FileStream(Path.Combine(_kit.Kit.ExportPath,"output.013"),FileMode.Create,FileAccess.Write,FileShare.Read);
				byte[] arrayBytes=CanadaKit.EncodingCda.GetBytes(answer);
				fileStream.Write(arrayBytes,0,100);
				fileStream.Flush();
				Thread.Sleep(700);
				fileStream.Write(arrayBytes,100,arrayBytes.Length-100);
				return null;
			},() => cdaAnswer=NewExchange(legacySendNote).Run(message));
			Assert.AreEqual(answer.Substring(8),cdaAnswer.Text);
		}

		[TestMethod]
		public void WhatCannotBeHandedOver_DidNotGo() {
			File.WriteAllText(Path.Combine(_kit.Kit.ExportPath,"input.014"),"an earlier message");
			using LegacySendNote legacySendNote=NewNote();
			CdaAnswer cdaAnswer=NewExchange(legacySendNote,300).Run(Message(14));
			Assert.AreEqual(ClaimSendOutcome.NotSent,cdaAnswer.Outcome);
			StringAssert.Contains(cdaAnswer.Error,"has not taken an earlier message yet");
			Assert.AreEqual(LegacyFinish.StateNotSent,legacySendNote.Entry.Result);
			CollectionAssert.AreEqual(new[] { "input.014" },GetFiles(),"Not ours to remove.");
			Assert.AreEqual(ClaimSendOutcome.NotSent,Read(CanadaKit.EncodingCda.GetBytes(CanadaKit.Refusal)).Outcome);
			Assert.AreEqual(ClaimSendOutcome.NotKnown,Read(CanadaKit.EncodingCda.GetBytes("1,1042,000,")).Outcome);
		}

		///<summary>The files are written although the Canadian Dental Association has not certified Open PMS, with the software number that the practice got from its network (owner, 2027-01-01). Without one, and through a
		///service that is no more, nothing is written.</summary>
		[TestMethod]
		public void WithoutTheCertificationMessagesGo_ButNotWithoutASoftwareNumber_NorThroughItrans1() {
			Assert.AreEqual("",CdaCertification.GetRefusal(_kit.ClearinghouseClin));
			foreach(string? number in new[] { null,"","  ","OD","OD-1","ABCD","A B","ÄB1" }) {
				Assert.AreEqual("",CdaCertification.GetSoftwareNumber(number),number);
				_kit.ClearinghouseClin.ISA08=number;
				Assert.AreEqual("",Canadian.PassToIca(Message(15),_kit.ClearinghouseClin,null,false,out string errorNumber));
				Assert.AreEqual(CdaCertification.TextNoSoftwareNumber,errorNumber);
				Assert.AreEqual(0,GetFiles().Count,"No file is written.");
			}
			Assert.AreEqual("a1B",CdaCertification.GetSoftwareNumber(" a1B "));
			Clearinghouse clearinghouseOfClinic=Clearinghouses.OverrideFields(new Clearinghouse { ISA08="A1B" },new Clearinghouse { ISA08="C2D",ClinicNum=1 });
			Assert.AreEqual("A1B",clearinghouseOfClinic.ISA08,"The practice's, never a clinic's.");
			Clearinghouse clearinghouseRamq=new Clearinghouse { Eformat=ElectronicClaimFormat.Ramq };
			Assert.AreEqual("",CdaCertification.GetRefusal(clearinghouseRamq),"Its file is uploaded by hand.");
			Clearinghouse clearinghouseItrans1=_kit.Kit.NewClearinghouse(EclaimsCommBridge.ITRANS);
			Assert.AreEqual("",Canadian.PassToIca(Message(15),clearinghouseItrans1,null,false,out string error));
			StringAssert.Contains(error,"change this clearinghouse to ITRANS 2.0");
			Assert.AreEqual(0,GetFiles().Count);
		}

		#region A window where nobody is
		[DllImport("user32.dll",CharSet=CharSet.Unicode)]
		private static extern IntPtr FindWindowEx(IntPtr hWndParent,IntPtr hWndAfter,string? className,string? title);
		[DllImport("user32.dll",CharSet=CharSet.Unicode)]
		private static extern IntPtr GetProp(IntPtr hWnd,string name);
		[DllImport("user32.dll")]
		private static extern uint GetWindowThreadProcessId(IntPtr hWnd,out uint processId);
		[DllImport("user32.dll")]
		private static extern bool PostMessage(IntPtr hWnd,uint message,IntPtr wParam,IntPtr lParam);

		///<summary>Whether action opens a message box, which is closed.</summary>
		private static bool IsMessageBoxOpened(Action action) {
			const uint WM_CLOSE=0x0010;
			bool isOpened=false;
			using ManualResetEventSlim manualResetEventStop=new ManualResetEventSlim();
			Thread thread=new Thread(() => {
				while(!manualResetEventStop.Wait(50)) {
					IntPtr hWnd=IntPtr.Zero;
					while((hWnd=FindWindowEx(IntPtr.Zero,hWnd,null,null))!=IntPtr.Zero) {
						GetWindowThreadProcessId(hWnd,out uint processId);
						if(processId==Environment.ProcessId && GetProp(hWnd,"OpenPmsDental.MessageBox")!=IntPtr.Zero) {//the program's own box
							isOpened=true;
							PostMessage(hWnd,WM_CLOSE,IntPtr.Zero,IntPtr.Zero);
						}
					}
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
			return isOpened;
		}

		///<summary>Bug 46: the automatic fetch stood until somebody closed the notice.</summary>
		[TestMethod]
		public void ItemsInTheMailbox_AreToldOnlyWhereSomebodyIs() {
			foreach(string mailbox in new[] { "Y","O" }) {
				_kit.WithService(x => CanadaKit.ClaimAck(x,ELECT_ID,mailbox:mailbox),() => {
					Assert.IsFalse(IsMessageBoxOpened(() => Canadian.PassToIca(Message(16),_kit.ClearinghouseClin,null,true,out string _)),"Automatic, "+mailbox);
					Assert.IsTrue(IsMessageBoxOpened(() => Canadian.PassToIca(Message(17),_kit.ClearinghouseClin,null,false,out string _)),"By hand, "+mailbox);
				});
			}
		}
		#endregion A window where nobody is
	}
}
