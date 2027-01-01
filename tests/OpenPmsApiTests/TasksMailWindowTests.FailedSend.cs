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
		private List<string> InEditEmail(int percent,Action<FormEmailMessageEdit,EmailPreviewControl> action,bool isStored=false,Func<Form,bool>? funcActOn=null,string bodyText="See you soon.") {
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
					B.EmailMessage emailMessage=new B.EmailMessage { PatNum=_patient.PatNum,FromAddress=MAILBOX,ToAddress="pat.example@example.com",Subject="Your visit",BodyText=bodyText,
						SentOrReceived=B.EmailSentOrReceived.Neither,HtmlType=B.EmailType.Regular,MsgType=B.EmailMessageSource.Manual };
					if(isStored) {
						B.EmailMessages.Insert(emailMessage);
						_actionBeforeOpening?.Invoke();
					}
					using FormEmailMessageEdit formEmailMessageEdit=new FormEmailMessageEdit(emailMessage,B.EmailAddresses.GetFirstOrDefault(x => x.EmailUsername==MAILBOX));
					formEmailMessageEdit.IsNew=!isStored;
					formEmailMessageEdit.StartPosition=FormStartPosition.Manual;
					formEmailMessageEdit.Location=new Point(-9000,0);
					formEmailMessageEdit.ShowInTaskbar=false;
					formEmailMessageEdit.Show();
					action(formEmailMessageEdit,WindowRig.Get<EmailPreviewControl>(formEmailMessageEdit,"emailPreview"));
				},funcActOn??(form => false));
			}
			finally {
				B.ComputerPrefs.LocalComputer.Zoom=zoomOld;
				ApiEmail.FuncGetSessionOverride=null;
				EmailSaveL.ActionShowOverride=null;
			}
		}

		private Action? _actionBeforeOpening;

		private void ChangeAsAnother(string subject) {
			long num=_emailApi.DictMessages.Keys.Single();
			_emailApi.DictMessages[num].Subject=subject;
			_emailApi.DictMessageVersions[num]++;
		}

		///<summary>MA-ROUTE-EMAIL row 11: of two people at one draft the second is told, nothing is sent, and what they typed stays in the window.</summary>
		[TestMethod]
		[Timeout(300000)]
		public void ADraftThatAnotherChangedMeanwhile_IsNeitherSavedNorSent_AndTheTextIsKept() {
			_actionBeforeOpening=() => ChangeAsAnother("Changed before it was opened");
			List<string> listAsked=new List<string>();
			InEditEmail(100,(form,emailPreview) => {
				form.FuncShowMessageOverride=(text,messageBoxButtons) => {
					listAsked.Add(messageBoxButtons+": "+text);
					return DialogResult.No;
				};
				Assert.AreEqual("Changed before it was opened",emailPreview.Subject,"The window shows what is stored now.");
				ChangeAsAnother("Changed by the other one");
				emailPreview.BodyText="See you on Monday.";
				string what="changed";
				foreach(string method in new[] { "butSave_Click","butSend_Click" }) {
					listAsked.Clear();
					WindowRig.Call(form,method);
					Assert.AreEqual("YesNo: This message was "+what+" on another computer since you opened it. Yours was neither saved nor sent.\r\n\r\nOpen a new message with your changes?",listAsked.Single());
					Assert.IsTrue(form.Visible);
					Assert.AreEqual("See you on Monday.",emailPreview.BodyText);
					what="sent";
					_emailApi.DictMessages.Values.Single().SentOrReceived="Sent";
				}
				EmailMessage emailMessageSent=_emailApi.DictMessages.Values.Single();
				(emailMessageSent.SentOrReceived,emailMessageSent.IsSendInDoubt)=("SendFailed",true);
				Assert.AreEqual("This message is being sent on another computer, or may have been sent. Yours was neither saved nor sent.",ApiEmail.GetTextOfChange(emailMessageSent.EmailMessageNum!.Value));
				_emailApi.DictMessages.Clear();
				listAsked.Clear();
				WindowRig.Call(form,"butSend_Click");
				StringAssert.StartsWith(listAsked.Single(),"YesNo: This message was deleted on another computer since you opened it.");
				Assert.AreEqual(0,_emailApi.DictMessages.Count);
				_emailApi.DictMessages[emailMessageSent.EmailMessageNum!.Value]=emailMessageSent;
				form.Close();
			},isStored:true);
			Assert.AreEqual(0,_emailApi.CountSends);
			Assert.AreEqual("Changed by the other one: See you soon.",_emailApi.DictMessages.Values.Single().Subject+": "+_emailApi.DictMessages.Values.Single().BodyText);
		}

		///<summary>A template's [Birthdate] and [SSN] are not filled in for a user who may not see them: neither Send nor Send Direct Message lets the text go so, whether the subject or the body names one. The
		///window stays open, and nothing is stored.</summary>
		[TestMethod]
		[Timeout(300000)]
		public void AFieldThatTheUserMayNotSee_IsSaidBeforeTheTextGoes() {
			const string PROBLEM="This text names the birth date, which you may not see. Ask somebody who may, or take it out.";
			List<string> listMessages=InEditEmail(100,(form,emailPreview) => {
				try {
					ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Patients;
					B.GroupPermissions.FillCacheFromTable(B.Crud.GroupPermissionCrud.ListToTable(new List<B.GroupPermission>(),"GroupPermission"));
					foreach((string subject,string bodyText) in new[] { ("Your visit","Born [Birthdate]?"),("[birthdate_yyyyMMdd]","See you soon.") }) {
						emailPreview.Subject=subject;
						emailPreview.BodyText=bodyText;
						WindowRig.Call(form,"butSend_Click");
						WindowRig.Call(form,"butDirectMessage_Click");
						Assert.AreEqual((true,true,bodyText),(form.Visible,WindowRig.Get<Control>(form,"toolBarSend").Enabled,emailPreview.BodyText));
					}
					emailPreview.Subject="Your visit";
					Assert.AreEqual("",form.GetType().GetMethod("GetHiddenFieldProblem",FLAGS)!.Invoke(form,null),"Without such a field there is nothing to say.");
				}
				finally {
					B.GroupPermissions.ClearCache();
					ApiRouting.FuncIsReadRoutedOverride=null;
				}
				form.Close();
			});
			Assert.AreEqual(4,listMessages.Count(x => x.Contains(PROBLEM,StringComparison.Ordinal)),string.Join(" | ",listMessages));
			Assert.AreEqual((0,0),(_emailApi.CountSends,_emailApi.DictMessages.Count));
		}

		///<summary>The window's own save and send are no change of somebody else; what follows them is.</summary>
		[TestMethod]
		[Timeout(300000)]
		public void AfterAFailedSend_AnothersChange_IsNotWrittenOver() {
			_emailApi.SendFailReason="Sent failed with error: synthetic";
			int countAsked=0;
			InEditEmail(100,(form,emailPreview) => {
				form.FuncShowMessageOverride=(text,messageBoxButtons) => {
					countAsked++;
					return DialogResult.No;
				};
				WindowRig.Call(form,"butSend_Click");
				WindowRig.Call(form,"butSend_Click");
				Assert.AreEqual((2,0),(_emailApi.CountSends,countAsked));
				ChangeAsAnother("Changed by the other one");
				WindowRig.Call(form,"butSave_Click");
				Assert.AreEqual(1,countAsked);
				form.Close();
			},isStored:true);
			Assert.AreEqual("Changed by the other one",_emailApi.DictMessages.Values.Single().Subject);
		}

		///<summary>Deleted by somebody else between the click and the window: it says so and is there to look at only.</summary>
		[TestMethod]
		[Timeout(300000)]
		public void ADraftThatCannotBeRead_IsThereToLookAtOnly() {
			_actionBeforeOpening=() => _emailApi.DictMessages.Clear();
			InEditEmail(100,(form,emailPreview) => {
				Assert.AreEqual("See you soon.",emailPreview.BodyText);
				Assert.AreEqual((false,false,false),(WindowRig.Get<Control>(form,"butSave").Enabled,WindowRig.Get<Control>(form,"butDelete").Enabled,WindowRig.Get<Control>(form,"toolBarSend").Enabled));
				CodeBase.ODEvent.Fire(CodeBase.ODEventType.EmailSave);//the program closes
				form.Close();
			},isStored:true);
			Assert.AreEqual(1,_kit.ListShown.Count,string.Join(" | ",_kit.ListShown));
			Assert.IsFalse(_emailApi.ListRequests.Any(x => x.StartsWith("PUT",StringComparison.Ordinal)));
		}

		///<summary>TYPED-TEXT: the user logs off with a draft open that cannot be saved: it is said, and the main window learns it and stops. When the program logs off by itself nothing is shown, and the text waits for the same user.</summary>
		[TestMethod]
		[Timeout(300000)]
		public void ADraftRefusedAtTheLogOff_StopsIt_AndAForcedOneKeepsTheText() {
			List<string> listShown=new List<string>();
			PatientNoteL.ActionShowOverride=listShown.Add;
			try {
				InEditEmail(100,(form,emailPreview) => {
					emailPreview.BodyText="See you on Monday.";
					_kit.Server.FuncRaw=x => new FakeRawAnswer { Status=403,ContentType="application/problem+json",
						Body=System.Text.Encoding.UTF8.GetBytes("{\"type\":\"about:blank\",\"title\":\"Not now.\",\"status\":403,\"code\":\"permission_denied\"}") };
					CodeBase.ODEvent.Fire(CodeBase.ODEventType.EmailSave,false);
					Assert.IsTrue(form.IsDraftNotSaved);
					Assert.AreEqual(1,_kit.ListShown.Count,string.Join(" | ",_kit.ListShown));
					Assert.AreEqual("See you on Monday.",emailPreview.BodyText);
					PatientNoteL.IsLogOffForced=true;
					CodeBase.ODEvent.Fire(CodeBase.ODEventType.EmailSave,true);
					Assert.AreEqual(1,_kit.ListShown.Count,"no message box holds the log-off up");
					Assert.AreEqual(0,listShown.Count);
					PatientNoteL.TellWaiting();//the same user is back
					StringAssert.Contains(listShown.Single(),"See you on Monday.");
					StringAssert.Contains(listShown[0],"Your visit");
					_kit.Server.FuncRaw=null;
					CodeBase.ODEvent.Fire(CodeBase.ODEventType.EmailSave,false);
					Assert.IsFalse(form.IsDraftNotSaved);
					form.Close();
				},isStored:true);
			}
			finally {
				PatientNoteL.IsLogOffForced=false;
				PatientNoteL.ActionShowOverride=null;
			}
			Assert.AreEqual("See you on Monday.",_emailApi.DictMessages.Values.Single().BodyText);
		}

		///<summary>TYPED-TEXT: the program logs off by itself, the server takes the draft and its answer is lost: it may be stored, and the user is told so.</summary>
		[TestMethod]
		[Timeout(300000)]
		public void ADraftWhoseAnswerIsLost_AtAForcedLogOff_IsNotCalledNotSaved() {
			List<string> listShown=new List<string>();
			PatientNoteL.ActionShowOverride=listShown.Add;
			try {
				InEditEmail(100,(form,emailPreview) => {
					emailPreview.BodyText="See you on Monday.";
					_kit.Server.FuncRaw=x => x.Method=="GET" ? null : new FakeRawAnswer { IsAnswerLost=true };
					PatientNoteL.IsLogOffForced=true;
					CodeBase.ODEvent.Fire(CodeBase.ODEventType.EmailSave,true);
					PatientNoteL.TellWaiting();//the same user is back
					StringAssert.Contains(listShown.Single(),"See you on Monday.");
					StringAssert.Contains(listShown[0],"This e-mail may have been saved, or not.");
					_kit.Server.FuncRaw=null;
					form.Close();
				},isStored:true);
			}
			finally {
				PatientNoteL.IsLogOffForced=false;
				PatientNoteL.ActionShowOverride=null;
			}
		}

		///<summary>The name that signs is told to whoever may send, or set addresses up. For anybody else, and when the API refuses, the window opens without it and without a word.</summary>
		[TestMethod]
		[Timeout(300000)]
		public void SignedBy_IsShownToWhoMaySend_AndIsEmptyWithoutAMessage() {
			_emailApi.ListCertificates.Add(new EmailCertificate { Subject=MAILBOX,Thumbprint="AA11",Purpose="Both",Binding="Address",IsValidToday=true });
			string Open() {
				string text="";
				InEditEmail(100,(form,emailPreview) => {
					text=WindowRig.Get<Control>(emailPreview,"textSignedBy").Text;
					Assert.AreEqual("See you soon.",emailPreview.BodyText);
					form.Close();
				});
				return text;
			}
			int CountAsked() => _emailApi.ListRequests.Count(x => x.EndsWith("/Certificates",StringComparison.Ordinal));
			void SetRights(params B.EnumPermType[] arrayRights) => B.GroupPermissions.FillCacheFromTable(B.Crud.GroupPermissionCrud.ListToTable(arrayRights
				.Select((x,i) => new B.GroupPermission { GroupPermNum=i+1,UserGroupNum=3,PermType=x }).ToList(),"GroupPermission"));//TasksKit's group
			try {
				SetRights(B.EnumPermType.EmailSend);
				Assert.AreEqual(MAILBOX,Open());
				_emailApi.IsCertificatesRefused=true;
				Assert.AreEqual("",Open());
				int count=CountAsked();
				Assert.IsTrue(count>0);
				SetRights(B.EnumPermType.ManageModule);
				Assert.AreEqual("",Open());
				Assert.AreEqual(count,CountAsked(),"Not asked at all.");
				Assert.AreEqual("",string.Join("|",_kit.ListShown));
			}
			finally {
				B.GroupPermissions.RefreshCache();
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
