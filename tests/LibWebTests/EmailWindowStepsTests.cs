// EMAIL-VALUES (docs/port-notes/EMAIL-PICTURES.md): the steps of the e-mail window (FormEmailMessageEdit) in which plain text becomes HTML: the Edit HTML window,
// Edit Text, a template, an HTML autograph at Send, and the question about pictures before anything is sent. A scratch database; the window is shown far off the
// screen, without its browser, and closes unsaved; its message box and the Edit HTML window are answered by the test. Nothing is sent. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using CodeBase.Controls;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UnitTestsCore;
using ApiArea=OpenPmsDentalBusiness.Api.ApiArea;
using ApiRouting=OpenPmsDentalBusiness.Api.ApiRouting;
using B=OpenPmsDentalBusiness;
using FileAtoZ=OpenPmsDentalBusiness.FileIO.FileAtoZ;

namespace LibWebTests {
	[TestClass]
	public class EmailWindowStepsTests {
		private const string TYPED="Hello <b>Ann</b> & [[img:logo.png]]\n* one\n> quoted {|";//the text box has line ends of one character
		private static readonly string DB_NAME=ScratchDb.Name("mailwin");
		private static string? _skipReason;
		private static bool _isBuilt;
		private static string _atoZ="";

		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			ODInitialize.Initialize();
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			_isBuilt=true;
			ScratchDb.Create(DB_NAME);
			_atoZ=Path.Combine(Path.GetTempPath(),"mailwin_"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(_atoZ);
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_isBuilt) {
				FileAtoZ.LocalAtoZpath=null;
				ScratchDb.Drop(DB_NAME);
				Directory.Delete(_atoZ,true);
			}
		}

		#region Harness
		///<summary>The window with the message, on a thread of its own, and what the test does with it.</summary>
		private static void Run(B.EmailMessage emailMessage,Action<Window> action,string autograph="") {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
			Exception? exceptionThread=null;
			Func<ApiArea,bool>? funcIsRoutedOld=ApiRouting.FuncIsRoutedOverride;
			Func<bool> funcIsRuntimeAvailableOld=ODWebView2.FuncIsRuntimeAvailable;
			Action<string> actionShowMessageOld=ODWebView2.ActionShowMessage;
			Action<string,Exception> actionShowErrorOld=WebView2L.ActionShowError;
			bool isUnitTestOld=ODBuild.IsUnitTest;
			Thread thread=new Thread(() => {
				try {
					ODBuild.IsUnitTest=true;//a message box throws
					ApiRouting.FuncIsRoutedOverride=x => false;
					ODWebView2.FuncIsRuntimeAvailable=() => false;
					ODWebView2.ActionShowMessage=x => { };
					WebView2L.ActionShowError=(text,ex) => { };
					ScratchDb.Connect(DB_NAME);
					ScratchDb.SetUnitTestUser();
					Prefs.UpdateInt(PrefName.AtoZfolderUsed,(int)DataStorageType.LocalAtoZ);
					Prefs.RefreshCache();
					FileAtoZ.LocalAtoZpath=_atoZ;
					DataCore.NonQ("DELETE FROM emailmessage");
					DataCore.NonQ("DELETE FROM emailtemplate");
					DataCore.NonQ("DELETE FROM emailautograph");
					DataCore.NonQ("DELETE FROM emailaddress");
					EmailAddressT.CreateEmailAddress("frontdesk@example.com","frontdesk@example.com");
					DataCore.NonQ("UPDATE emailaddress SET SMTPserver='smtp.example.com'");
					if(autograph!="") {
						EmailAutographs.Insert(new EmailAutograph { Description="Desk",EmailAddress="frontdesk@example.com",AutographText=autograph });
					}
					Cache.Refresh(InvalidType.Email);
					emailMessage.FromAddress="frontdesk@example.com";
					emailMessage.ToAddress="pat.example@example.com";
					emailMessage.SentOrReceived=EmailSentOrReceived.Neither;
					using FormEmailMessageEdit form=new FormEmailMessageEdit(emailMessage,EmailAddresses.GetFirstOrDefault(x => x.EmailUsername=="frontdesk@example.com"));
					form.IsNew=true;
					form.StartPosition=FormStartPosition.Manual;
					form.Location=new Point(-20000,-20000);
					form.ShowInTaskbar=false;
					form.Show();
					action(new Window(form));
					Assert.AreEqual("0",DataCore.GetScalar("SELECT COUNT(*) FROM emailmessage"),"Nothing was saved or sent.");
				}
				catch(Exception ex) {
					exceptionThread=ex;
				}
				finally {
					ApiRouting.FuncIsRoutedOverride=funcIsRoutedOld;
					ODWebView2.FuncIsRuntimeAvailable=funcIsRuntimeAvailableOld;
					ODWebView2.ActionShowMessage=actionShowMessageOld;
					WebView2L.ActionShowError=actionShowErrorOld;
					ODBuild.IsUnitTest=isUnitTestOld;
				}
			});
			thread.SetApartmentState(ApartmentState.STA);
			thread.Start();
			Assert.IsTrue(thread.Join(TimeSpan.FromMinutes(3)),"The test thread finished.");
			if(exceptionThread!=null) {
				Assert.Fail(exceptionThread.ToString());
			}
		}

		///<summary>The window's controls and its buttons' own handlers.</summary>
		private sealed class Window {
			public readonly FormEmailMessageEdit Form;
			public readonly EmailPreviewControl Preview;
			///<summary>What the message box about the pictures said; it answers No.</summary>
			public readonly List<string> ListAsked=new List<string>();

			public Window(FormEmailMessageEdit form) {
				Form=form;
				Preview=(EmailPreviewControl)GetField("emailPreview");
				Form.FuncShowMessageOverride=(text,messageBoxButtons) => {
					ListAsked.Add(messageBoxButtons+": "+text);
					return DialogResult.No;
				};
			}

			private object GetField(string name) {
				return typeof(FormEmailMessageEdit).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(Form)!;
			}

			public void Click(string nameButton) {
				MethodInfo methodInfo=typeof(FormEmailMessageEdit).GetMethod(nameButton+"_Click",BindingFlags.Instance|BindingFlags.NonPublic)!;
				methodInfo.Invoke(Form,new object[] { Form,EventArgs.Empty });
			}

			///<summary>Edit HTML: funcEdit gets the markup the window opens with and gives what it is saved with; null is Cancel.</summary>
			public void EditHtml(Func<string,string?> funcEdit) {
				Form.FuncShowEditHtmlOverride=formEmailEdit => {
					string? markup=funcEdit(formEmailEdit.MarkupText);
					if(markup==null) {
						return DialogResult.Cancel;
					}
					formEmailEdit.MarkupText=markup;
					return DialogResult.OK;
				};
				Click("butEditHtml");
			}

			public void InsertTemplate(EmailTemplate emailTemplate) {
				emailTemplate.Description="for the test";
				DataCore.NonQ("DELETE FROM emailtemplate");
				EmailTemplates.Insert(emailTemplate);
				EmailTemplates.RefreshCache();
				Click("FillTemplates","");
				((ListControl)GetField("listTemplates")).SelectedIndex=0;
				Preview.BodyText="";
				Preview.Subject="";
				Click("butInsertTemplate");
			}

			private void Click(string nameMethod,string unused) {
				typeof(FormEmailMessageEdit).GetMethod(nameMethod,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(Form,null);
			}
		}

		private static B.EmailMessage Plain(string bodyText,EmailMessageSource emailMessageSource=EmailMessageSource.Manual) {
			return new B.EmailMessage { Subject="Your visit",BodyText=bodyText,HtmlType=EmailType.Regular,MsgType=emailMessageSource };
		}

		///<summary>The html has no tag of the text's own and shows the text.</summary>
		private static void AssertShownAsTyped(string html) {
			foreach(string tag in new[] { "<b>","<img","<ul","<table" }) {
				Assert.IsFalse(html.Contains(tag),html);
			}
			string shown=WebUtility.HtmlDecode(html).Replace("\u200B","").Replace('\u00A0',' ');
			foreach(string part in new[] { "Hello <b>Ann</b> & [[img:logo.png]]","* one","> quoted {|" }) {
				StringAssert.Contains(shown,part);
			}
		}
		#endregion Harness

		[TestMethod]
		public void EditHtml_PlainTextShowsAsTyped_EditTextGivesItBack() {
			foreach(EmailMessageSource emailMessageSource in new[] { EmailMessageSource.Manual,EmailMessageSource.Reply }) {
				Run(Plain(TYPED,emailMessageSource),window => {
					window.EditHtml(x => null);
					Assert.AreEqual(TYPED,window.Preview.BodyText,"Cancel changes nothing.");
					Assert.IsFalse(window.Preview.IsHtml);
					string markup="";
					window.EditHtml(x => markup=x);
					Assert.AreEqual(MarkupEdit.ToPlainMarkup(TYPED),markup);
					Assert.IsTrue(window.Preview.IsHtml);
					AssertShownAsTyped(window.Preview.HtmlText);
					window.EditHtml(x => {
						Assert.AreEqual(markup,x,"The markup is not written a second time.");
						return x;
					});
					window.Click("butEditText");
					Assert.IsFalse(window.Preview.IsHtml);
					Assert.AreEqual(TYPED,window.Preview.BodyText,"Nothing was added: the plain text again.");
					window.EditHtml(x => {
						Assert.AreEqual(markup,x,"And markup again.");
						return x+"\n<b>added</b>";
					});
					StringAssert.Contains(window.Preview.HtmlText,"<b>added</b>");
					window.Click("butEditText");
					Assert.AreEqual(markup+"\n<b>added</b>",window.Preview.BodyText,"With a mark of its own it stays markup.");
				});
			}
		}

		[TestMethod]
		public void Send_HtmlAutograph_OnlyTheAutographIsHtml_AndTheMissingPictureIsAskedAboutFirst() {
			Run(Plain(TYPED),window => {
				window.Click("butSend");
				Assert.AreEqual(1,window.ListAsked.Count);
				StringAssert.StartsWith(window.ListAsked[0],"YesNo: ");
				StringAssert.Contains(window.ListAsked[0],": gone.png\r\n");
				string html=window.Preview.HtmlText;
				StringAssert.Contains(html,"<i>Front Desk</i>");
				Assert.AreEqual(1,html.Split("<img").Length-1,"The autograph's picture only.");
				AssertShownAsTyped(html.Substring(0,html.IndexOf("<i>Front Desk</i>",StringComparison.Ordinal)));
				//Send again: nothing is added twice.
				window.Click("butSend");
				Assert.AreEqual(2,window.ListAsked.Count);
				Assert.AreEqual(html,window.Preview.HtmlText);
				//Changed with Edit Text, it is sent as it is written then.
				window.Click("butEditText");
				window.Preview.BodyText+="\n<u>later</u>";
				window.Click("butSend");
				StringAssert.Contains(window.Preview.HtmlText,"<u>later</u>");
				Assert.AreEqual(2,window.Preview.HtmlText.Split("Front Desk").Length);
			},autograph:"<i>Front Desk</i> [[img:gone.png]]");
		}

		///<summary>A plain autograph shows as it is written: at the end of a new HTML message, and put into the Edit HTML window. An HTML one stays HTML.</summary>
		[TestMethod]
		public void PlainAutograph_InHtml_ShowsAsItIsWritten() {
			const string AUTOGRAPH="Office <office@example.com> & Co\n* [[Desk]]";
			B.EmailMessage emailMessage=Plain("<b>Dear</b> Ann");
			emailMessage.HtmlType=EmailType.Html;
			Run(emailMessage,window => {
				Assert.AreEqual("<b>Dear</b> Ann\n\n"+MarkupEdit.ToPlainMarkup(AUTOGRAPH),window.Preview.BodyText);
				StringAssert.Contains(window.Preview.HtmlText,"<b>Dear</b>");
				StringAssert.Contains(window.Preview.HtmlText,"Office &lt;office@example.com&gt; &amp; Co");
				string Insert(string autograph) {
					string inserted="";
					window.Form.FuncShowEditHtmlOverride=formEmailEdit => {
						object GetField(string name) => typeof(FormEmailEdit).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(formEmailEdit)!;
						typeof(FormEmailEdit).GetMethod("InsertAutograph",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(formEmailEdit,new object[] { new EmailAutograph { AutographText=autograph } });
						inserted=((Control)GetField("textContentEmail")).Text;
						return DialogResult.Cancel;
					};
					window.Click("butEditHtml");
					return inserted;
				}
				Assert.AreEqual(MarkupEdit.ToPlainMarkup(AUTOGRAPH),Insert(AUTOGRAPH));
				Assert.AreEqual("<i>Desk</i>",Insert("<i>Desk</i>"));
			},autograph:AUTOGRAPH);
			emailMessage=Plain("<html><body><p>Dear Ann</p></body></html>");
			emailMessage.HtmlType=EmailType.RawHtml;
			Run(emailMessage,window => {
				Assert.AreEqual("<html><body><p>Dear Ann</p><br>\nOffice &lt;office@example.com&gt; &amp; Co<br>\n* [[Desk]]\n</body></html>",window.Preview.BodyText);
				Assert.AreEqual(window.Preview.BodyText,window.Preview.HtmlText);
			},autograph:AUTOGRAPH);
		}

		[TestMethod]
		public void Send_APictureFromElsewhere_IsSaidWithItsName() {
			B.EmailMessage emailMessage=Plain("<p><img src=\"C:\\Pictures\\logo.png\"></p>");
			emailMessage.HtmlType=EmailType.RawHtml;
			Run(emailMessage,window => {
				window.Click("butSend");
				CollectionAssert.AreEqual(new[] { "OK: A picture in this message is not in the e-mail pictures: logo.png. Insert it with the picture button." },window.ListAsked);
				window.Click("butDirectMessage");
				Assert.AreEqual(2,window.ListAsked.Count);
			});
		}

		[TestMethod]
		public void Template_FieldsShowAsTheyAreWritten_AndAPlainTemplateReplacesAnHtmlMessage() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
			B.EmailMessage emailMessage=Plain("");
			emailMessage.Subject="";
			ScratchDb.Connect(DB_NAME);
			Patient patient=PatientT.CreatePatient("mailwin");
			Patient patientOld=patient.Copy();
			patient.FName="<b>Ann</b> [[img:logo.png]]";
			Patients.Update(patient,patientOld);
			emailMessage.PatNum=patient.PatNum;
			Run(emailMessage,window => {
				window.InsertTemplate(new EmailTemplate { Subject="About [NameF]",BodyText="<i>Dear</i> [NameF]",TemplateType=EmailType.Html });
				Assert.AreEqual("About "+patient.FName,window.Preview.Subject);
				Assert.IsTrue(window.Preview.IsHtml);
				StringAssert.Contains(window.Preview.HtmlText,"<i>Dear</i>");
				Assert.IsFalse(window.Preview.HtmlText.Contains("<b>") || window.Preview.HtmlText.Contains("<img"),window.Preview.HtmlText);
				StringAssert.Contains(WebUtility.HtmlDecode(window.Preview.HtmlText).Replace("\u200B",""),patient.FName);
				window.InsertTemplate(new EmailTemplate { Subject="About [NameF]",BodyText="<p>[NameF]</p>",TemplateType=EmailType.RawHtml });
				Assert.AreEqual("<p>"+WebUtility.HtmlEncode(patient.FName).Replace("[","&#91;")+"</p>",window.Preview.BodyText);
				window.InsertTemplate(new EmailTemplate { Subject="a",BodyText="Dear [NameF]",TemplateType=EmailType.Regular });
				Assert.IsFalse(window.Preview.IsHtml);
				Assert.AreEqual("Dear "+patient.FName,window.Preview.BodyText);
				window.EditHtml(x => {
					Assert.AreEqual(MarkupEdit.ToPlainMarkup("Dear "+patient.FName),x);
					return null;
				});
			});
		}
	}
}
