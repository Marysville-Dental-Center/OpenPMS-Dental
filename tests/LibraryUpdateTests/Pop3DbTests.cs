// POP3 receive end to end (EmailMessages.ReceiveFromInbox) against the fake POP3 server and a scratch database made from db/init/new-database.sql:
// the new messages land in emailmessage as received email with their subject, sender and raw text, their UIDs in emailmessageuid, and a second
// run downloads nothing. Inconclusive without the local MariaDB. Synthetic data only. Licensed under the GNU Affero General Public License, version 3 or
// later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MySqlConnector;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.FileIO;

namespace LibraryUpdateTests {
	[TestClass]
	public class Pop3DbTests {
		private static readonly string DB_NAME=ScratchDb.Name("pop3");
		private static string _skipReason;
		private string _folderAtoZ;
		private string _localAtoZpathOld;

		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			ScratchDb.DropStale();
			ScratchDb.Recreate(DB_NAME);
			ScratchDb.LoadNewDatabase(DB_NAME);
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_skipReason==null) {
				ScratchDb.DropQuietly(DB_NAME);
			}
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
			ScratchDb.Connect(DB_NAME);
			Prefs.RefreshCache();
			_localAtoZpathOld=FileAtoZ.LocalAtoZpath;
			_folderAtoZ=Path.Combine(Path.GetTempPath(),"pop3_atoz_"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(Path.Combine(_folderAtoZ,"A"));
			FileAtoZ.LocalAtoZpath=_folderAtoZ;
			Query("DELETE FROM emailattach");
			Query("DELETE FROM emailmessage");
			Query("DELETE FROM emailmessageuid");
		}

		[TestCleanup]
		public void TestCleanup() {
			if(_folderAtoZ!=null) {
				FileAtoZ.LocalAtoZpath=_localAtoZpathOld;
				Directory.Delete(_folderAtoZ,true);
			}
		}

		private static DataTable Query(string command) {
			using(MySqlConnection connection=ScratchDb.OpenServer(DB_NAME))
			using(MySqlCommand mySqlCommand=new MySqlCommand(command,connection))
			using(MySqlDataReader reader=mySqlCommand.ExecuteReader())
			{
				DataTable table=new DataTable();
				table.Load(reader);
				return table;
			}
		}

		[TestMethod]
		public void ReceiveFromInbox_StoresNewMail_Once() {
			using(FakePop3Server fakePop3Server=new FakePop3Server(Pop3Tests.USER,Pop3Tests.PASSWORD,isTls:false)) {
				fakePop3Server.AddMessage("db-uid-1",Pop3Tests.Message("Pat Smith <pat@example.test>",Pop3Tests.USER,"Question about my visit",
					"Can I come at 10 instead?\r\n"));
				fakePop3Server.AddMessage("db-uid-2",Pop3Tests.Message("lab@example.test",Pop3Tests.USER,"=?utf-8?Q?R=C3=A9sultats?=",
					"Résultats prêts\r\n","text/plain; charset=utf-8",new UTF8Encoding(false)));
				EmailAddress emailAddress=Pop3Tests.MakeAddress(fakePop3Server.Port,false);
				Assert.AreEqual(2,EmailMessages.ReceiveFromInbox(emailAddress));
				Assert.IsNull(fakePop3Server.ServerError,fakePop3Server.ServerError?.ToString());
				DataTable tableMessages=Query("SELECT Subject,FromAddress,RecipientAddress,SentOrReceived,RawEmailIn,BodyText FROM emailmessage ORDER BY EmailMessageNum");
				Assert.AreEqual(2,tableMessages.Rows.Count);
				Assert.AreEqual("Question about my visit",tableMessages.Rows[0]["Subject"].ToString());
				StringAssert.Contains(tableMessages.Rows[0]["FromAddress"].ToString(),"pat@example.test");
				Assert.AreEqual(Pop3Tests.USER,tableMessages.Rows[0]["RecipientAddress"].ToString());
				Assert.AreEqual((int)EmailSentOrReceived.Received,Convert.ToInt32(tableMessages.Rows[0]["SentOrReceived"]));
				StringAssert.Contains(tableMessages.Rows[0]["RawEmailIn"].ToString(),"Can I come at 10 instead?");
				Assert.AreEqual("Résultats",tableMessages.Rows[1]["Subject"].ToString());
				StringAssert.Contains(tableMessages.Rows[1]["BodyText"].ToString(),"Résultats prêts");
				DataTable tableUids=Query("SELECT MsgId,RecipientAddress FROM emailmessageuid ORDER BY MsgId");
				CollectionAssert.AreEqual(new[] { "db-uid-1","db-uid-2" },tableUids.Rows.Cast<DataRow>().Select(x => x["MsgId"].ToString()).ToArray());
				Assert.AreEqual(Pop3Tests.USER,tableUids.Rows[0]["RecipientAddress"].ToString());
				//The next check of the inbox finds nothing new.
				Assert.AreEqual(0,EmailMessages.ReceiveFromInbox(emailAddress));
				Assert.AreEqual(2,Query("SELECT EmailMessageNum FROM emailmessage").Rows.Count);
				Assert.AreEqual(1,fakePop3Server.GetCommands().Count(x => x=="RETR 1"),"Downloaded once.");
			}
		}

		#region Without the image folder
		///<summary>A message without a file, one with, and one more without.</summary>
		private static FakePop3Server MakeMailbox() {
			FakePop3Server fakePop3Server=new FakePop3Server(Pop3Tests.USER,Pop3Tests.PASSWORD,isTls:false);
			fakePop3Server.AddMessage("uid-1",Pop3Tests.Message("a@example.test",Pop3Tests.USER,"First","One\r\n"));
			fakePop3Server.AddMessage("uid-2",Pop3Tests.Message("b@example.test",Pop3Tests.USER,"With a file","--b1\r\nContent-Type: text/plain\r\n\r\nTwo\r\n"
				+"--b1\r\nContent-Type: text/plain; name=\"file.txt\"\r\nContent-Disposition: attachment; filename=\"file.txt\"\r\n\r\nInside\r\n--b1--\r\n","multipart/mixed; boundary=\"b1\""));
			fakePop3Server.AddMessage("uid-3",Pop3Tests.Message("c@example.test",Pop3Tests.USER,"Third","Three\r\n"));
			return fakePop3Server;
		}

		///<summary>The subjects of what is stored, the names of the attachments, and the IDs that are remembered as downloaded.</summary>
		private static string GetStored() {
			return string.Join("; ",new[] { "SELECT Subject FROM emailmessage ORDER BY Subject","SELECT DisplayedFileName FROM emailattach","SELECT MsgId FROM emailmessageuid ORDER BY MsgId" }
				.Select(x => string.Join(",",Query(x).Rows.Cast<DataRow>().Select(y => y[0].ToString()))));
		}

		private const string ALL="First,Third,With a file; file.txt; uid-1,uid-2,uid-3";

		///<summary>Nothing is downloaded, stored or remembered, and staff are told why. With the folder back, everything comes in by itself.</summary>
		[TestMethod]
		public void WithoutTheImageFolder_NothingIsReceived_AndAllOfItLater() {
			using FakePop3Server fakePop3Server=MakeMailbox();
			EmailAddress emailAddress=Pop3Tests.MakeAddress(fakePop3Server.Port,false);
			FileAtoZ.LocalAtoZpath=Path.Combine(_folderAtoZ,"away");
			ODException odException=Assert.ThrowsExactly<ODException>(() => EmailMessages.ReceiveFromInbox(emailAddress));
			StringAssert.Contains(odException.Message,"receives no new e-mail now");
			Assert.IsFalse(Directory.Exists(FileAtoZ.LocalAtoZpath),"No folder is begun in its place.");
			Assert.AreEqual("; ; ",GetStored());
			Assert.IsFalse(fakePop3Server.GetCommands().Any(x => x.StartsWith("RETR",StringComparison.Ordinal) || x.StartsWith("DELE",StringComparison.Ordinal)));
			FileAtoZ.LocalAtoZpath=_folderAtoZ;
			Assert.AreEqual(3,EmailMessages.ReceiveFromInbox(emailAddress));
			Assert.AreEqual(ALL,GetStored());
			//Nothing new: nobody is told anything, whatever this computer reaches.
			FileAtoZ.LocalAtoZpath=Path.Combine(_folderAtoZ,"away");
			Assert.AreEqual(0,EmailMessages.ReceiveFromInbox(emailAddress));
		}

		///<summary>The folder is lost while the mailbox is read: what is stored stays, the message with the file isn't remembered, and it comes with the rest later.</summary>
		[TestMethod]
		public void TheImageFolderIsLostMeanwhile_TheRestComesLater() {
			using FakePop3Server fakePop3Server=MakeMailbox();
			EmailAddress emailAddress=Pop3Tests.MakeAddress(fakePop3Server.Port,false);
			Assert.IsTrue(Assert.ThrowsExactly<AttachStoreException>(() => EmailMessages.DownloadPop3Inbox(emailAddress,() => new List<string>(),raw => {
				EmailMessages.ProcessRawEmailMessageIn(raw,0,emailAddress,isAck:false);
				FileAtoZ.LocalAtoZpath=Path.Combine(_folderAtoZ,"away");
			},msgId => EmailMessageUids.Insert(new EmailMessageUid { MsgId=msgId,RecipientAddress=Pop3Tests.USER }),EmailAttaches.CheckFolder)).IsFolderMissing);
			Assert.AreEqual("First; ; uid-1",GetStored());
			FileAtoZ.LocalAtoZpath=_folderAtoZ;
			Assert.AreEqual(2,EmailMessages.ReceiveFromInbox(emailAddress));
			Assert.AreEqual(ALL,GetStored());
		}

		///<summary>The folder is there, and this one file can't be written: the other messages come in, and this one with a later check.</summary>
		[TestMethod]
		public void AFileThatCannotBeWritten_KeepsNoOtherMessageBack() {
			using FakePop3Server fakePop3Server=MakeMailbox();
			EmailAddress emailAddress=Pop3Tests.MakeAddress(fakePop3Server.Port,false);
			string pathIn=Path.Combine(EmailAttaches.GetAttachPath(),"In");
			File.WriteAllText(pathIn,"in the way of the folder");
			Assert.AreEqual(2,EmailMessages.ReceiveFromInbox(emailAddress));
			Assert.AreEqual("First,Third; ; uid-1,uid-3",GetStored());
			File.Delete(pathIn);
			Assert.AreEqual(1,EmailMessages.ReceiveFromInbox(emailAddress));
			Assert.AreEqual(ALL,GetStored());
		}
		#endregion Without the image folder
	}
}
