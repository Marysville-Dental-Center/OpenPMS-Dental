// EMAIL-PICTURES (docs/port-notes/EMAIL-PICTURES.md): an e-mail contains only pictures from its own folder, and the text of a received message is quoted as
// text. A scratch database, a scratch A to Z folder and a file beside it that the test makes. Nothing is sent. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Email;
using ApiArea=OpenPmsDentalBusiness.Api.ApiArea;
using ApiRouting=OpenPmsDentalBusiness.Api.ApiRouting;

namespace ImagingTests {
	[TestClass]
	public class EmailPicturesDbTests {
		private const string NAME="scan & plan (2).png";
		private string _root="";
		private string _folder="";
		///<summary>A picture beside the A to Z folder.</summary>
		private string _pathOutside="";
		private Func<ApiArea,bool>? _funcIsRoutedWas;

		[TestInitialize]
		public void TestInitialize() {
			ImagingDb.Begin();
			_funcIsRoutedWas=ApiRouting.FuncIsRoutedOverride;
			ApiRouting.FuncIsRoutedOverride=x => false;//the program sends itself; the message goes nowhere, no address has a server
			_root=Path.Combine(Path.GetTempPath(),"aimg_mail_"+Guid.NewGuid().ToString("N"));
			string atoZ=Path.Combine(_root,"AtoZ");
			Directory.CreateDirectory(atoZ);
			ImagingDb.SetStorage(DataStorageType.LocalAtoZ,atoZ);
			_folder=ImageStore.GetEmailImagePath();
			File.WriteAllText(Path.Combine(_folder,NAME),"inside");
			_pathOutside=Path.Combine(_root,"outside.png");
			File.WriteAllText(_pathOutside,"outside");
		}

		[TestCleanup]
		public void TestCleanup() {
			if(ImagingDb.SkipReason==null) {
				ApiRouting.FuncIsRoutedOverride=_funcIsRoutedWas;
				ImagingDb.SetStorage(DataStorageType.InDatabase);
				Directory.Delete(_root,true);
			}
		}

		#region Helpers
		private static EmailAddress Address() {
			return new EmailAddress { EmailAddressNum=1,EmailUsername="frontdesk@example.com",SenderAddress="frontdesk@example.com",SMTPserver="" };
		}

		private static EmailMessage RawHtml(string html) {
			return new EmailMessage { ToAddress="pat.example@example.com",FromAddress="frontdesk@example.com",Subject="Your visit",BodyText=html,HtmlText=html,HtmlType=EmailType.RawHtml };
		}

		private static EmailMessage Html(string markup) {
			return new EmailMessage { ToAddress="pat.example@example.com",FromAddress="frontdesk@example.com",Subject="Your visit",BodyText=markup,HtmlType=EmailType.Html,
				HtmlText=MarkupEdit.TranslateToXhtml(markup) };
		}

		private string[] GetPathsOutside() {
			return new[] { _pathOutside,_pathOutside.Replace('\\','/'),"file:///"+_pathOutside.Replace('\\','/'),_folder+"\\..\\..\\outside.png","..\\..\\outside.png","../outside.png","sub/../../../outside.png",
				"\\\\files.example.com\\share\\outside.png","//files.example.com/share/outside.png","file://files.example.com/share/outside.png","C:outside.png","/outside.png",
				_pathOutside.Replace("\\","&#92;") };
		}

		///<summary>A received message with a picture, the text part and, when there is one, the html part.</summary>
		private static EmailMessage Received(string text,string from="Pat Example <pat.example@example.com>",string html="",string namePicture="image001.png") {
			StringBuilder stringBuilder=new StringBuilder("MIME-Version: 1.0\r\nSubject: Question\r\nFrom: pat.example@example.com\r\nTo: frontdesk@example.com\r\n"
				+"Content-Type: multipart/mixed; boundary=\"b1\"\r\n\r\n");
			if(text!="") {
				stringBuilder.Append("--b1\r\nContent-Type: text/plain; charset=\"UTF-8\"\r\nContent-Transfer-Encoding: base64\r\n\r\n"+Convert.ToBase64String(Encoding.UTF8.GetBytes(text))+"\r\n");
			}
			if(html!="") {
				stringBuilder.Append("--b1\r\nContent-Type: text/html; charset=\"UTF-8\"\r\nContent-Transfer-Encoding: base64\r\n\r\n"+Convert.ToBase64String(Encoding.UTF8.GetBytes(html))+"\r\n");
			}
			if(namePicture!="") {
				stringBuilder.Append("--b1\r\nContent-Type: image/png; name=\""+namePicture+"\"\r\nContent-Transfer-Encoding: base64\r\n\r\niVBORw0KGgo=\r\n");
			}
			stringBuilder.Append("--b1--\r\n");
			return new EmailMessage { FromAddress=from,ToAddress="frontdesk@example.com",RecipientAddress="frontdesk@example.com",Subject="Question",BodyText=text,SentOrReceived=EmailSentOrReceived.Received,
				RawEmailIn=stringBuilder.ToString(),Attachments=new List<EmailAttach> { new EmailAttach { DisplayedFileName=namePicture,ActualFileName="In\\1.png" } } };
		}

		private static List<EmailMessage> GetAnswers(EmailMessage emailMessageReceived) {
			return new List<EmailMessage> { EmailMessages.CreateReply(emailMessageReceived,Address()),EmailMessages.CreateReply(emailMessageReceived,Address(),isReplyAll:true),
				EmailMessages.CreateForward(emailMessageReceived,Address()) };
		}
		#endregion Helpers

		///<summary>A PDF that came with a message without a picture was left behind when the message was sent on, and nobody was told. An answer goes without it, as before.</summary>
		[TestMethod]
		[DataRow("","Your form")]
		[DataRow("<p>Your form</p>","Your form")]
		public void Forward_TakesTheAttachmentsAlong_AlsoWithoutAPicture(string html,string text) {
			EmailMessage emailMessageReceived=Received(text,html:html,namePicture:"");
			emailMessageReceived.Attachments=new List<EmailAttach> { new EmailAttach { EmailAttachNum=71,DisplayedFileName="Consent.pdf",ActualFileName="In\\2.pdf" },
				new EmailAttach { EmailAttachNum=72,DisplayedFileName="smime.p7s",ActualFileName="In\\3.p7s" } };
			List<EmailMessage> listAnswers=GetAnswers(emailMessageReceived);
			Assert.AreEqual("Consent.pdf",string.Join("|",listAnswers[2].Attachments.Select(x => x.DisplayedFileName)));
			Assert.AreEqual(0L,listAnswers[2].Attachments[0].EmailAttachNum,"It is another message's from now on.");
			Assert.AreEqual(71L,emailMessageReceived.Attachments[0].EmailAttachNum,"The received one keeps its own.");
			Assert.AreEqual(0,listAnswers[0].Attachments.Count+listAnswers[1].Attachments.Count,"An answer");
		}

		#region Sending
		[TestMethod]
		public void Send_APictureFromElsewhere_StopsWithItsName() {
			foreach(string path in GetPathsOutside()) {
				foreach(string tag in new[] { "<img src=\""+path+"\">","<IMG alt='a' SRC = '"+path+"' />","<p><img\r\nwidth=\"5\" src="+path+"></p>" }) {
					foreach(bool isDirect in new[] { false,true }) {
						EmailMessage emailMessage=RawHtml("<html><body><img src=\""+NAME+"\">"+tag+"</body></html>");
						ODException exception=Assert.Throws<ODException>(() => EmailMessages.SendEmail(emailMessage,Address(),useDirect:isDirect),tag);
						Assert.AreEqual("A picture in this message is not in the e-mail pictures: outside.png. Insert it with the picture button.",exception.Message,tag);
						Assert.AreEqual(EmailSentOrReceived.SendFailed,emailMessage.SentOrReceived);
						StringAssert.Contains(emailMessage.FailReason,"outside.png");
					}
				}
			}
			//Nothing was copied into the folder.
			CollectionAssert.AreEqual(new[] { NAME },Directory.GetFiles(_folder).Select(x => Path.GetFileName(x)).ToArray());
		}

		///<summary>A template, an autograph or a disclaimer is markup.</summary>
		[TestMethod]
		public void Send_ATemplate_APictureFromElsewhere_Stops_TheNextOneGoesOn() {
			foreach(string path in GetPathsOutside().Where(x => !x.Contains("&#"))) {
				EmailMessage emailMessage=Html("Hello\r\n<img src=\""+path+"\"></img>\r\nBye");
				Assert.Throws<ODException>(() => EmailMessages.SendEmail(emailMessage,Address()),path);
			}
			BasicEmailMessage basicEmailMessage=EmailMessages.ODEmailMessageToBasic(Html("Hello [[img:"+NAME+"]] and <img src=\"old.png\"></img>"));
			CollectionAssert.AreEqual(new[] { Path.Combine(_folder,NAME) },basicEmailMessage.ListHtmlImages);
			StringAssert.Contains(basicEmailMessage.HtmlBody,"src=\"cid:scan+%26+plan+(2).png\"");
			StringAssert.Contains(basicEmailMessage.HtmlBody,"src=\"old.png\"");
		}

		[TestMethod]
		public void Send_PicturesOfTheFolder_AndTheTempFolder_AreAttachedOnce() {
			string pathTemp=PrefC.GetRandomTempFile(".png");
			try {
				string pathInside=Path.Combine(_folder,NAME);
				string html="<img src=\""+NAME.Replace("&","&amp;")+"\"><img width=\"9\" src='"+pathInside+"'><img src=\""+pathInside.ToUpperInvariant().Replace('\\','/')+"\"><img src=\""+pathTemp+"\">";
				BasicEmailMessage basicEmailMessage=EmailMessages.ODEmailMessageToBasic(RawHtml(html));
				Assert.AreEqual(2,basicEmailMessage.ListHtmlImages.Count);
				CollectionAssert.Contains(basicEmailMessage.ListHtmlImages,pathTemp);
				StringAssert.Contains(basicEmailMessage.HtmlBody,"<img width=\"9\" src=\"cid:scan+%26+plan+(2).png\">");
				StringAssert.Contains(basicEmailMessage.HtmlBody,"src=\"cid:"+Path.GetFileName(pathTemp)+"\"");
			}
			finally {
				File.Delete(pathTemp);
			}
		}

		///<summary>A picture in a folder of its own is the one that is sent, not another one of the same file name. Its last part counts when it isn't there.</summary>
		[TestMethod]
		public void Send_TwoPicturesOfOneName_EachIsItself() {
			foreach((string relative,string content) in new[] { ("logo.png","top"),("sub\\logo.png","sub"),("sub\\b c\\logo.png","below") }) {
				Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(_folder,relative))!);
				File.WriteAllText(Path.Combine(_folder,relative),content);
			}
			//The markup of a template, and raw HTML.
			foreach(EmailMessage emailMessage in new[] { Html("[[img:sub\\logo.png]] [[img:logo.png]] [[img:sub/b c/logo.png]] [[img:gone\\logo.png]] [[img:sub\\logo.png]]"),
				RawHtml("<img src=\"sub/logo.png\"><img src=\"logo.png\"><img src=\"sub\\b c\\logo.png\"><img src=\"gone\\logo.png\"><img src=\"SUB\\logo.png\">") })
			{
				BasicEmailMessage basicEmailMessage=EmailMessages.ODEmailMessageToBasic(emailMessage);
				List<string> listCids=Enumerable.Range(0,basicEmailMessage.ListHtmlImages.Count).Select(x => BasicEmailMessage.GetContentId(basicEmailMessage.ListHtmlImages,x)).ToList();
				Assert.AreEqual(listCids.Count,listCids.Distinct().Count());
				string[] arrayShown=Regex.Matches(basicEmailMessage.HtmlBody,"src=\"cid:([^\"]*)\"").Select(x => File.ReadAllText(basicEmailMessage.ListHtmlImages[listCids.IndexOf(x.Groups[1].Value)])).ToArray();
				CollectionAssert.AreEqual(new[] { "sub","top","below","top","sub" },arrayShown);
			}
			//What the OpenPMS API gets: names, which it reads by the same rule.
			string html=EmailPictures.ToNames("<img src=\""+_folder+"\\sub\\logo.png\"><img src=\""+Path.Combine(_folder,NAME)+"\" width=\"5\"><img src=\"https://www.example.com/a.png\"><img src=\"old.png\">");
			Assert.AreEqual("<img src=\"sub/logo.png\"><img src=\""+NAME.Replace("&","&amp;")+"\" width=\"5\"><img src=\"https://www.example.com/a.png\"><img src=\"old.png\">",html);
		}

		///<summary>With cloud storage the preview and a send of the program itself use a copy in the temp folder. The OpenPMS API gets the name of the picture.</summary>
		[TestMethod]
		public void TempCopyOfCloudStorage_IsSent_AndHasItsNameForTheApi() {
			List<string> listFolders=new List<string>();
			try {
				foreach(string name in new[] { "logo.png","sub/b c/logo.png",NAME }) {
					string path=EmailPictures.MakeTempCopy(_folder.Replace('\\','/')+"/"+name,Encoding.ASCII.GetBytes(name));
					listFolders.Add(path.Substring(0,path.Length-name.Length));
					string html="<p><img src=\""+path+"\"></img></p>";
					Assert.AreEqual("<p><img src=\""+name.Replace("&","&amp;")+"\"></img></p>",EmailPictures.ToNames(html));
					BasicEmailMessage basicEmailMessage=EmailMessages.ODEmailMessageToBasic(RawHtml(html));
					CollectionAssert.AreEqual(new[] { path },basicEmailMessage.ListHtmlImages);
					Assert.AreEqual(name,File.ReadAllText(path));
				}
				//Nothing else in the temp folder's folders is one.
				string pathOther=Path.Combine(PrefC.GetTempFolderPath(),"Other","logo.png");
				Assert.Throws<ODException>(() => EmailPictures.Check(RawHtml("<img src=\""+pathOther+"\">")));
				Assert.Throws<ODException>(() => EmailPictures.Check(RawHtml("<img src=\""+listFolders[0]+"..\\Other\\logo.png\">")));
			}
			finally {
				listFolders.ForEach(x => Directory.Delete(x,true));
			}
		}

		///<summary>A plain name, or one with folders, that is not in the folder: the sender is told, and it goes as it is written.</summary>
		[TestMethod]
		public void GetNotFound_NamesThePicturesThatAreNotThere() {
			EmailMessage emailMessage=RawHtml("<img src=\"old.png\"><img src=\"sub/gone.png\"><img src=\""+NAME+"\"><img src=\"OLD.png\"><img src=\"https://www.example.com/a.png\">");
			CollectionAssert.AreEqual(new[] { "old.png","gone.png" },EmailPictures.GetNotFound(emailMessage));
			Assert.AreEqual(1,EmailMessages.ODEmailMessageToBasic(emailMessage).ListHtmlImages.Count);
			StringAssert.Contains(EmailMessages.ODEmailMessageToBasic(emailMessage).HtmlBody,"src=\"sub/gone.png\"");
			emailMessage.HtmlType=EmailType.Regular;
			emailMessage.BodyText="<img src=\"C:\\a.png\">";
			EmailPictures.Check(emailMessage);//plain text has no pictures
			Assert.AreEqual(0,EmailPictures.GetNotFound(emailMessage).Count);
		}

		[TestMethod]
		public void Send_WebAddresses_DataAndCid_AndNamesThatAreNotThere_StayAsTheyAre() {
			File.WriteAllText(Path.Combine(_folder,"image.jpg"),"inside");
			foreach(string src in new[] { "https://www.example.com/image.jpg","HTTP://www.example.com/a/image.jpg","data:image/png;base64,iVBORw0KGgo=","cid:image.jpg","old.png","","NUL" }) {
				string html="<html><body><img alt=\"\" src=\""+src+"\" width=\"5\"/></body></html>";
				BasicEmailMessage basicEmailMessage=EmailMessages.ODEmailMessageToBasic(RawHtml(html));
				Assert.AreEqual(html,basicEmailMessage.HtmlBody);
				Assert.AreEqual(0,basicEmailMessage.ListHtmlImages.Count,src);
			}
		}
		#endregion Sending

		#region Quoted text
		[TestMethod]
		public void Answers_QuoteTheText_AsText() {
			string text="Hello &<img src=\""+_pathOutside+"\"&>&</img&> <img src=\""+_pathOutside+"\"></img>\r\n[["+"img:"+NAME+"]] [[color:red|x]] [[open\r\n*one\r\n#two\r\n{|\r\n|}\r\n<b>Gr\u00FC\u00DFe</b> [cid:image001.png]";
			foreach(EmailMessage emailMessage in GetAnswers(Received(text,from:"\"[[img:"+NAME+"]] &<b&>\" <pat.example@example.com>"))) {
				Assert.AreEqual(EmailType.RawHtml,emailMessage.HtmlType);
				string body=emailMessage.BodyText;
				foreach(string tag in new[] { "<img","<b>","<ul","<ol","<table","<span","[[img:","&nbsp;&nbsp;<" }) {
					Assert.IsFalse(body.Contains(tag),tag+"\r\n"+body);
				}
				string shown=System.Net.WebUtility.HtmlDecode(body).Replace("\u200B","");
				foreach(string part in new[] { "Hello &<img src=\""+_pathOutside+"\"&>&</img&> <img src=\""+_pathOutside+"\"></img>","[[img:"+NAME+"]] [[color:red|x]] [[open","*one","#two","{|","<b>Gr\u00FC\u00DFe</b> [image001.png]",
					"[[img:"+NAME+"]] &<b&>\" <pat.example@example.com> sent:" })
				{
					StringAssert.Contains(shown,part);
				}
				emailMessage.HtmlText=emailMessage.BodyText;
				BasicEmailMessage basicEmailMessage=EmailMessages.ODEmailMessageToBasic(new EmailMessage { HtmlType=emailMessage.HtmlType,BodyText=body,HtmlText=body,Subject="a" });
				Assert.AreEqual(0,basicEmailMessage.ListHtmlImages.Count);
				CollectionAssert.AreEqual(new[] { "image001.png" },emailMessage.Attachments.Select(x => x.DisplayedFileName).ToArray());
			}
		}

		///<summary>A message without a text part is quoted without its tags, as one without pictures is.</summary>
		[TestMethod]
		public void Answers_OfHtmlOnly_QuoteItsText() {
			foreach(EmailMessage emailMessage in GetAnswers(Received("",html:"<html><body><p>5 &lt; 6 &amp; <b>7</b> &lt;img src=\"a.png\"&gt;</p></body></html>"))) {
				StringAssert.Contains(System.Net.WebUtility.HtmlDecode(emailMessage.BodyText),"5 < 6 & 7 <img src=\"a.png\">");
				Assert.IsFalse(emailMessage.BodyText.Contains("<img"),emailMessage.BodyText);
			}
		}
		#endregion Quoted text
	}
}
