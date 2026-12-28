// The e-mail window after a send that failed (docs/specs/od-service-jobs-api.md, section 6): the message can be changed and saved, as the program stored it without the OpenPMS API; a service that refuses
// it leaves the window open with what was typed. A message that may have been sent is closed for changes and is sent again only after a question. With the practice of the Email Inbox's tests. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using BPROCTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Email;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	public partial class TasksMailWindowTests {
		private readonly FakeEmailApi _emailApi=new FakeEmailApi();

		///<summary>Edit Email with a new message, far off the screen, through the stand-in's e-mail area. Returns what the message boxes said, which are closed as their X does.</summary>
		private List<string> InEditEmail(int percent,Action<FormEmailMessageEdit,EmailPreviewControl> action) {
			ApiRouting.FuncIsReadRoutedOverride=null;
			_kit.Server.FuncRaw=null;
			_kit.Server.Email=_emailApi;
			ApiSession apiSession=ApiRows.FuncGetSessionOverride!();
			ApiEmail.FuncGetSessionOverride=() => apiSession;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Email;
			EmailSaveL.ActionShowOverride=_kit.ListShown.Add;
			List<B.EmailAddress> listEmailAddresses=B.EmailAddresses.GetDeepCopy();
			listEmailAddresses.ForEach(x => x.SMTPserver="smtp.example.com");
			B.EmailAddresses.FillCacheFromTable(B.Crud.EmailAddressCrud.ListToTable(listEmailAddresses,"EmailAddress"));
			int zoomOld=B.ComputerPrefs.LocalComputer.Zoom;
			try {
				B.ComputerPrefs.LocalComputer.Zoom=percent==100 ? 0 : percent;
				return WindowRig.Run(() => {
					B.EmailMessage emailMessage=new B.EmailMessage { PatNum=_patient.PatNum,FromAddress=MAILBOX,ToAddress="pat.example@example.com",Subject="Your visit",BodyText="See you soon.",
						SentOrReceived=B.EmailSentOrReceived.Neither,HtmlType=B.EmailType.Regular,MsgType=B.EmailMessageSource.Manual };
					using FormEmailMessageEdit formEmailMessageEdit=new FormEmailMessageEdit(emailMessage,B.EmailAddresses.GetFirstOrDefault(x => x.EmailUsername==MAILBOX));
					formEmailMessageEdit.IsNew=true;
					formEmailMessageEdit.StartPosition=FormStartPosition.Manual;
					formEmailMessageEdit.Location=new Point(-9000,0);
					formEmailMessageEdit.ShowInTaskbar=false;
					formEmailMessageEdit.Show();
					action(formEmailMessageEdit,WindowRig.Get<EmailPreviewControl>(formEmailMessageEdit,"emailPreview"));
				});
			}
			finally {
				B.ComputerPrefs.LocalComputer.Zoom=zoomOld;
				ApiEmail.FuncGetSessionOverride=null;
				EmailSaveL.ActionShowOverride=null;
			}
		}

		[TestMethod]
		[Timeout(300000)]
		public void AfterAFailedSend_SaveStoresTheChangedText_AndCloses() {
			_emailApi.SendFailReason="Sent failed with error: synthetic";
			InEditEmail(100,(form,emailPreview) => {
				WindowRig.Call(form,"butSend_Click");
				Assert.IsTrue(form.Visible,"Not sent: the window stays.");
				emailPreview.BodyText="See you on Monday.";
				WindowRig.Call(form,"butSave_Click");
				Assert.IsFalse(form.Visible);
				Assert.AreEqual(DialogResult.OK,form.DialogResult);
			});
			Assert.AreEqual("",string.Join("|",_kit.ListShown));
			EmailMessage emailMessageStored=_emailApi.DictMessages.Values.Single();
			Assert.AreEqual("See you on Monday.",emailMessageStored.BodyText);
			Assert.AreEqual("SendFailed",emailMessageStored.SentOrReceived);
		}

		private static string GetSendText(FormEmailMessageEdit form) => WindowRig.Get<OpenPmsDental.UI.ToolBarOD>(form,"toolBarSend").Buttons[0].Text;

		private static void ChooseSend(FormEmailMessageEdit form,string text) {
			WindowRig.Get<OpenPmsDental.UI.ToolBarOD>(form,"toolBarSend").Buttons[0].ContextMenuStripDropDown.Items.Cast<ToolStripItem>().Single(x => x.Text==text).PerformClick();
		}

		[TestMethod]
		[Timeout(300000)]
		public void ASendInDoubt_ClosesTheText_AndIsSentAgainOnlyAfterYes() {
			_emailApi.IsSendInDoubt=true;
			List<string> listAsked=new List<string>();
			InEditEmail(100,(form,emailPreview) => {
				DialogResult dialogResultAnswer=DialogResult.No;
				form.FuncShowMessageOverride=(text,messageBoxButtons) => {
					listAsked.Add(messageBoxButtons+": "+text);
					return dialogResultAnswer;
				};
				WindowRig.Call(form,"butSend_Click");
				Assert.AreEqual("OK: This message may have been sent, to some or all of its recipients.\r\nAsk them whether it arrived before you send it again.",listAsked.Single());
				Assert.IsFalse(emailPreview.IsComposing);
				Assert.IsTrue(WindowRig.Get<Control>(emailPreview,"textBodyText") is TextBoxBase textBoxBase && textBoxBase.ReadOnly);
				Control controlState=WindowRig.Get<Control>(emailPreview,"textSentOrReceived");
				Assert.AreEqual("May have been sent",controlState.Text);
				Assert.IsTrue(TextRenderer.MeasureText(controlState.Text,controlState.Font).Height<=controlState.Height+1,"The state isn't cut below.");
				Assert.IsTrue(WindowRig.Get<Control>(emailPreview,"textFromAddress") is TextBoxBase textBoxFrom && textBoxFrom.ReadOnly,"From is closed too.");
				Assert.AreEqual("New Message",GetSendText(form));
				ChooseSend(form,"Send Again");
				StringAssert.StartsWith(listAsked[1],"YesNo: This message may have been sent");
				Assert.AreEqual(1,_emailApi.CountSends,"No: not sent again.");
				Assert.IsTrue(form.Visible);
				_emailApi.IsSendInDoubt=false;
				dialogResultAnswer=DialogResult.Yes;
				ChooseSend(form,"Send Again");
				Assert.AreEqual(2,_emailApi.CountSends);
				Assert.IsFalse(form.Visible);
			});
			Assert.AreEqual(3,listAsked.Count);
			Assert.AreEqual("Sent",_emailApi.DictMessages.Values.Single().SentOrReceived);
		}

		///<summary>The program got no answer to Send, so only the service knows that the message may have gone.</summary>
		[TestMethod]
		[Timeout(300000)]
		public void ASendWithoutAnAnswer_OtherTextIsOfferedAsANewMessage_TheSameTextIsAskedAbout() {
			_emailApi.IsSendInDoubt=true;
			_emailApi.IsSendAnswerLost=true;
			List<string> listAsked=new List<string>();
			InEditEmail(100,(form,emailPreview) => {
				form.FuncShowMessageOverride=(text,messageBoxButtons) => {
					listAsked.Add(messageBoxButtons+": "+text);
					return DialogResult.No;
				};
				WindowRig.Call(form,"butSend_Click");
				Assert.AreEqual(0,listAsked.Count,"It is said that it failed.");
				emailPreview.BodyText="See you on Monday.";
				foreach(string method in new[] { "butSave_Click","butSend_Click" }) {
					listAsked.Clear();
					WindowRig.Call(form,method);
					StringAssert.EndsWith(listAsked.Single(),"Open a new message with your changes?");
					Assert.IsTrue(form.Visible);
					Assert.AreEqual("See you on Monday.",emailPreview.BodyText);
				}
				listAsked.Clear();
				emailPreview.BodyText="See you soon.";
				WindowRig.Call(form,"butSend_Click");
				StringAssert.EndsWith(listAsked.Single(),"Send it again now?");
				Assert.AreEqual("New Message",GetSendText(form));
				form.Close();
			});
			Assert.AreEqual(1,_emailApi.CountSends);
			Assert.AreEqual("See you soon.",_emailApi.DictMessages.Values.Single().BodyText);
		}

		private const string VARIABLE_FOLDER_DOUBT="OPMS_EMAILDOUBT_GALLERY";

		///<summary>before: a send that failed, as every one looked. after: one that may have been sent. And the Sent list with both.</summary>
		[TestMethod]
		[Timeout(300000)]
		public void GalleryOfASendInDoubt() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER_DOUBT)??"";
			if(folder=="") {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER_DOUBT+" names the folder for the pictures.");
			}
			foreach(int percent in new[] { 100,150 }) {
				_isSentServed=true;
				_kit.Server.FuncRaw=Answer;
				InInbox(isApi:true,percent,form => {
					WindowRig.Get<OpenPmsDental.UI.CheckBox>(form,"checkShowFailedSent").Checked=true;
					WindowRig.Get<OpenPmsDental.UI.TabControl>(form,"tabControl").SelectedIndex=1;
					GridOD gridOD=WindowRig.Get<GridOD>(form,"gridSent");
					WaitUntil(() => gridOD.ListGridRows.Count==3,"the Sent list");
					Pump(200);
					Assert.AreEqual("Sent, SendFailed, May have been sent",string.Join(", ",gridOD.ListGridRows.Select(x => x.Cells[4].Text)));
					Save(form.PanelClient,System.IO.Path.Combine(folder,"after"),"sent-list-"+percent);
				});
				foreach(bool isInDoubt in new[] { false,true }) {
					_emailApi.IsSendInDoubt=isInDoubt;
					_emailApi.SendFailReason=isInDoubt ? "" : "Sent failed with error: synthetic";
					InEditEmail(percent,(form,emailPreview) => {
						form.FuncShowMessageOverride=(text,messageBoxButtons) => DialogResult.OK;
						WindowRig.Call(form,"butSend_Click");
						Pump(300);
						Control control=WindowRig.Get<Control>(emailPreview,"textSentOrReceived");
						Assert.IsTrue(TextRenderer.MeasureText(control.Text,control.Font).Width<=control.Width,control.Text+" fits its box at "+percent+"%.");
						Assert.IsTrue(TextRenderer.MeasureText(control.Text,control.Font).Height<=control.Height+1,control.Text+" isn't cut below at "+percent+"%.");
						control=WindowRig.Get<Control>(form,"toolBarSend");
						using(System.Drawing.Bitmap bitmap=new System.Drawing.Bitmap(control.Width,control.Height)) {
							control.DrawToBitmap(bitmap,control.ClientRectangle);//The bar takes its width when it is first drawn.
						}
						Pump(200);
						Save(form.PanelClient,System.IO.Path.Combine(folder,isInDoubt ? "after" : "before"),"window-"+percent);
						form.Close();
					});
				}
			}
		}

		///<summary>A service from before that could be done.</summary>
		[TestMethod]
		[Timeout(300000)]
		public void AfterAFailedSend_ASaveThatIsRefused_KeepsTheWindowAndTheText() {
			_emailApi.SendFailReason="Sent failed with error: synthetic";
			_emailApi.IsFailedEditable=false;
			InEditEmail(100,(form,emailPreview) => {
				WindowRig.Call(form,"butSend_Click");
				emailPreview.BodyText="See you on Monday.";
				WindowRig.Call(form,"butSave_Click");
				Assert.IsTrue(form.Visible);
				Assert.AreEqual("See you on Monday.",emailPreview.BodyText);
				form.Close();
			});
			Assert.AreEqual(1,_kit.ListShown.Count,"It is said.");
			Assert.AreEqual("See you soon.",_emailApi.DictMessages.Values.Single().BodyText);
		}
	}
}
