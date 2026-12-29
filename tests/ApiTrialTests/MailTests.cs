// The mail part of the trial without a service and without a database: the stand-in, the watcher of its folder, and what counts as the same message.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MailKit.Net.Pop3;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MimeKit;

namespace ApiTrialTests {
	[TestClass]
	[DoNotParallelize]
	public class MailTests {
		private const string DELIVERY="{\"from\":\"office@example.com\",\"to\":[\"taken@example.com\"],\"outcome\":\"taken\"}";

		private static MimeMessage GetMessage(params string[] arrayTo) {
			MimeMessage mimeMessage=new MimeMessage { Subject="Your visit",Body=new TextPart("plain") { Text="On Monday.\r\n.a line with a full stop" } };
			mimeMessage.From.Add(MailboxAddress.Parse("office@example.com"));
			mimeMessage.To.AddRange(arrayTo.Select(MailboxAddress.Parse));
			return mimeMessage;
		}

		private static void Send(MailStandIn mailStandIn,params string[] arrayTo) {
			using SmtpClient smtpClient=new SmtpClient();
			smtpClient.Connect(TrialMail.HOST,mailStandIn.PortSmtp,SecureSocketOptions.None);
			using MimeMessage mimeMessage=GetMessage(arrayTo);
			smtpClient.Send(mimeMessage);
			smtpClient.Disconnect(true);
		}

		[TestMethod]
		public void TheStandIn_Takes_Refuses_AndBreaksOff() {
			using MailStandIn mailStandIn=new MailStandIn();
			MailWatcher mailWatcher=new MailWatcher(mailStandIn.Folder);
			Send(mailStandIn,TrialMail.TAKEN);
			Assert.ThrowsExactly<SmtpCommandException>(() => Send(mailStandIn,TrialMail.REFUSED));
			Assert.ThrowsExactly<SmtpProtocolException>(() => Send(mailStandIn,TrialMail.IN_DOUBT));
			List<MailFound> listFound=mailWatcher.ReadNew();
			CollectionAssert.AreEqual(new[] { "taken","refused","in doubt" },listFound.Select(x => x.Texts["Delivery.outcome"]).ToArray());
			Assert.AreEqual("On Monday.\\n.a line with a full stop",listFound[0].Texts["Part 1.Text"]);
			Assert.IsFalse(listFound[1].Texts.ContainsKey("Header.Subject"),"The text of a refused message never came.");
			Assert.AreEqual(0,mailWatcher.ReadNew().Count,"Each message is found once.");
		}

		[TestMethod]
		public void TheStandIn_HasMessagesToRead_AndKeepsThem() {
			using MailStandIn mailStandIn=new MailStandIn();
			for(int i=0;i<2;i++) {
				using Pop3Client pop3Client=new Pop3Client();
				pop3Client.Connect(TrialMail.HOST,mailStandIn.PortPop3,SecureSocketOptions.None);
				Assert.ThrowsExactly<AuthenticationException>(() => pop3Client.Authenticate("office@example.com","wrong"));
				pop3Client.Disconnect(false);
				pop3Client.Connect(TrialMail.HOST,mailStandIn.PortPop3,SecureSocketOptions.None);
				pop3Client.Authenticate("office@example.com","right");
				CollectionAssert.AreEqual(new[] { "A question","In colours" },Enumerable.Range(0,pop3Client.Count).Select(x => pop3Client.GetMessage(x).Subject).ToArray());
				pop3Client.Disconnect(true);
			}
		}

		[TestMethod]
		public void HowAMessageWasPacked_IsNoDifference_AndWhatItSaysIs() {
			MailFound mailFound=GetFound("From: office@example.com\r\nTo: <taken@example.com>\r\nSubject: =?utf-8?Q?Gr=C3=BC=C3=9Fe?=\r\nDate: Mon, 02 Mar 2026 09:00:00 -0800\r\nMessage-ID: <1@x>\r\n"
				+"Content-Type: text/plain; charset=utf-8\r\nContent-Transfer-Encoding: quoted-printable\r\n\r\nOn =\r\nMonday=2E\r\n",DELIVERY);
			string other="Message-ID: <2@y>\r\nTo: taken@example.com\r\nSubject: =?utf-8?B?R3LDvMOfZQ==?=\r\nFrom: <office@example.com>\r\nMIME-Version: 1.0\r\n"
				+"Content-Type: text/plain; charset=utf-8\r\nContent-Transfer-Encoding: base64\r\n\r\n";
			Assert.AreEqual("",Compare(mailFound,GetFound(other+Convert.ToBase64String(Encoding.UTF8.GetBytes("On Monday.")),DELIVERY)));
			Assert.AreEqual("Part 1.Text: On Monday. / On Tuesday.",Compare(mailFound,GetFound(other+Convert.ToBase64String(Encoding.UTF8.GetBytes("On Tuesday.")),DELIVERY)));
			StringAssert.Contains(Compare(mailFound,new MailFound("0002",MailText.Read(null,DELIVERY.Replace("\"taken\"","\"refused\"")))),"Delivery.outcome: taken / refused");
			Assert.AreEqual(1,MailComparer.Compare(new[] { mailFound },new MailFound[0]).Count,"A message that only one side sent.");
		}

		[TestMethod]
		public void ThePracticesLayout_IsNoDifference_WhenItSaysTheSame() {
			const string FROM="From: office@example.com\r\nTo: taken@example.com\r\nSubject: Hello\r\nMIME-Version: 1.0\r\n";
			const string PLAIN="Content-Type: text/plain; charset=utf-8\r\n\r\nTom & Ann,\r\nsee you Monday.\r\n";
			const string FILE="Content-Type: application/pdf\r\nContent-Disposition: attachment; filename=\"Letter.pdf\"\r\n\r\nabc\r\n";
			string layout="Content-Type: text/html; charset=utf-8\r\n\r\n<html><head><title>Practice</title></head><body><h1>Practice</h1><p>Tom &amp; Ann,<br>see you Monday.</p></body></html>\r\n";
			string both="Content-Type: multipart/alternative; boundary=b\r\n\r\n--b\r\n"+PLAIN+"--b\r\n"+layout+"--b--\r\n";
			Assert.AreEqual("",Compare(GetFound(FROM+PLAIN,DELIVERY),GetFound(FROM+both,DELIVERY)));
			string mixed="Content-Type: multipart/mixed; boundary=m\r\n\r\n--m\r\n";
			MailFound mailFoundFile=GetFound(FROM+mixed+PLAIN+"--m\r\n"+FILE.Replace("application/pdf","application/octet-stream")+"--m--\r\n",DELIVERY);
			Assert.AreEqual("",Compare(mailFoundFile,GetFound(FROM+mixed+both+"--m\r\n"+FILE+"--m--\r\n",DELIVERY)),"With a file.");
			StringAssert.Contains(Compare(GetFound(FROM+PLAIN,DELIVERY),GetFound(FROM+both.Replace("you Monday.</p>","you Tuesday.</p>"),DELIVERY)),"Part 2.Text","A layout that says something else.");
			StringAssert.Contains(Compare(mailFoundFile,GetFound(FROM+mixed+both+"--m--\r\n",DELIVERY)),"Part 2.FileName","The file is missing.");
			const string HTML="<html><head><style>b{color:red}</style></head><body><p>See you <b>Monday</b>.</p></body></html>\r\n";
			const string CARD="<!doctype html><html><head><style>b{color:red}</style></head><body><table role=\"presentation\"><tr><td>\r\n<p>See you <b>Monday</b>.</p></td></tr></table></body></html>\r\n";
			const string TYPE_HTML="Content-Type: text/html; charset=utf-8\r\n\r\n";
			MailFound mailFoundHtml=GetFound(FROM+"Content-Type: multipart/alternative; boundary=b\r\n\r\n--b\r\nContent-Type: text/plain; charset=utf-8\r\n\r\n"+HTML+"--b\r\n"+TYPE_HTML+HTML+"--b--\r\n",DELIVERY);
			Assert.AreEqual("",Compare(mailFoundHtml,GetFound(FROM+TYPE_HTML+HTML,DELIVERY)),"HTML as it was written.");
			Assert.AreEqual("",Compare(mailFoundHtml,GetFound(FROM+TYPE_HTML+CARD,DELIVERY)),"HTML in the card.");
			StringAssert.Contains(Compare(mailFoundHtml,GetFound(FROM+TYPE_HTML+CARD.Replace("Monday","Tuesday"),DELIVERY)),"Part 1.Text","The card says something else.");
		}

		private static MailFound GetFound(string message,string delivery) {
			return new MailFound("0001",MailText.Read(Encoding.ASCII.GetBytes(message),delivery));
		}

		private static string Compare(MailFound mailFoundA,MailFound mailFoundB) {
			return string.Join("; ",MailComparer.Compare(new[] { mailFoundA },new[] { mailFoundB }).Select(x => x.Column+": "+x.ValueA+" / "+x.ValueB));
		}

		[TestMethod]
		public void TheLinesOfTheSettingsFile_AreAllThere_OrNone() {
			Dictionary<string,string> dictLines=new Dictionary<string,string> { { "TrialMail","127.0.0.1" },{ "MailTaken",TrialMail.TAKEN },{ "MailRefused",TrialMail.REFUSED },{ "MailInDoubt",TrialMail.IN_DOUBT },
				{ "MailFolder",Path.Combine(Path.GetTempPath(),"a") },{ "MailFolderDirect",Path.Combine(Path.GetTempPath(),"b") } };
			TrialMail? Read(string name="",string value="") {
				return TrialMail.Read(x => x==name ? value : dictLines.TryGetValue(x,out string? line) ? line : "");
			}
			Assert.IsNotNull(Read());
			Assert.IsNull(Read("TrialMail"),"A kit without the stand-in.");
			foreach((string name,string value) in new[] { ("TrialMail","192.0.2.10"),("MailRefused",""),("MailFolder",""),("MailFolder",dictLines["MailFolderDirect"]) }) {
				Assert.ThrowsExactly<TrialRefusedException>(() => Read(name,value),name);
			}
		}
	}
}
