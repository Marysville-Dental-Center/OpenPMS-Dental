// E-mail trust for Direct in the e-mail window: the service refuses an address for which no certificate is published (422 no_certificate_found), where the program used to get "not trusted". A Direct message is
// saved all the same and its send is refused then, and Decrypt says it in its own words; any other refusal is told once. With the practice of the Email Inbox's tests. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using BPROCTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api.Email;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	public partial class TasksMailWindowTests {
		///<summary>OK, where the box has a Cancel too: a question.</summary>
		private static bool AnswerOk(Form form) {
			IEnumerable<Control> listAll(Control control) => control.Controls.Cast<Control>().SelectMany(x => listAll(x).Prepend(x));
			List<Button> listButtons=listAll(form).OfType<Button>().ToList();
			Button? button=listButtons.FirstOrDefault(x => x.Text.Replace("&","")=="OK");
			if(button==null || !listButtons.Any(x => x.Text.Replace("&","")=="Cancel")) {
				return false;
			}
			form.BeginInvoke(new Action(button.PerformClick));
			return true;
		}

		///<summary>What was written is kept, and the send itself is refused.</summary>
		[TestMethod]
		[Timeout(300000)]
		public void ADirectMessage_ToAnAddressWithoutACertificate_IsSaved_AndSaysThatItWasNotSent() {
			_emailApi.TrustRefusal=(422,EmailApiClient.CodeNoCertificateFound);
			List<string> listErrors=new List<string>();
			List<string> listMessages=InEditEmail(100,(form,emailPreview) => {
				WindowRig.Call(form,"butDirectMessage_Click");
				Assert.IsTrue(form.Visible);
				Assert.AreEqual(Cursors.Default,form.Cursor);
			},funcActOn:form => {
				object? elementHost=form.GetType().GetField("ElementHostUI")?.GetValue(form);
				if(elementHost?.GetType().GetProperty("Child")?.GetValue(elementHost) is FrmFriendlyException frmFriendlyException) {
					listErrors.Add((string)typeof(FrmFriendlyException).GetField("_friendlyMessage",FLAGS)!.GetValue(frmFriendlyException)!);
				}
				return false;
			});
			Assert.AreEqual("",string.Join("|",_kit.ListShown));
			Assert.AreEqual("See you soon.",_emailApi.DictMessages.Values.Single().BodyText);
			Assert.AreEqual(0,_emailApi.CountSends);
			Assert.IsTrue(_emailApi.ListBodies.Any(x => x.request.StartsWith("POST ",StringComparison.Ordinal) && x.body.Contains("\"Direct\":true")),"It was asked to be sent as Direct.");
			Assert.HasCount(1,listMessages,string.Join("|",listMessages));
			StringAssert.StartsWith(listErrors.Single(),"Failed to send email.");
		}

		///<summary>A message whose Direct send had failed goes as ordinary e-mail only after a question, which the program asks. reason: as it is stored; "": Direct Messaging fails in
		///this window first.</summary>
		[TestMethod]
		[Timeout(300000)]
		[DataRow("SentDirect failed with error: synthetic",true,false)]
		[DataRow("SentDirect failed with error: synthetic",true,true)]
		[DataRow("",true,false)]
		[DataRow("Sent failed with error: synthetic",false,false)]
		public void ADirectMessageThatFailed_GoesUnencrypted_OnlyAfterYes(string reason,bool isAsked,bool isYes) {
			List<string> listAsked=new List<string>();
			InEditEmail(100,(form,emailPreview) => {
				form.FuncShowMessageOverride=(text,messageBoxButtons) => {
					listAsked.Add(text);
					return isYes ? DialogResult.Yes : DialogResult.No;
				};
				if(reason=="") {
					_emailApi.TrustRefusal=(422,EmailApiClient.CodeNoCertificateFound);
					WindowRig.Call(form,"butDirectMessage_Click");
				}
				else {
					B.EmailMessage emailMessage=WindowRig.Get<B.EmailMessage>(form,"_emailMessage");
					emailMessage.SentOrReceived=B.EmailSentOrReceived.SendFailed;
					emailMessage.FailReason=reason;
				}
				Assert.HasCount(0,listAsked);
				WindowRig.Call(form,"butSend_Click");
				if(isAsked && !isYes) {
					Assert.IsTrue(form.Visible);
					Assert.IsTrue(WindowRig.Get<OpenPmsDental.UI.ToolBarOD>(form,"toolBarSend").Enabled);
				}
			});
			Assert.HasCount(isAsked ? 1 : 0,listAsked,string.Join("|",listAsked));
			if(isAsked) {
				StringAssert.Contains(listAsked[0],"which is not encrypted");
			}
			Assert.AreEqual("",string.Join("|",_kit.ListShown));
			Assert.AreEqual(isAsked && !isYes ? 0 : 1,_emailApi.CountSends);
		}

		///<summary>A Direct message that was refused before it went is known as one when it is opened again, from the Account or wherever it stands, and Send asks.</summary>
		[TestMethod]
		[Timeout(300000)]
		[DataRow("no certificate",false)]
		[DataRow("no certificate",true)]
		[DataRow("no answer",false)]
		[DataRow("the mail service",false)]
		[DataRow("never Direct",true)]
		public void ADirectMessageThatDidNotGo_IsKnownWhenItIsOpenedAgain(string why,bool isYes) {
			//This user may send e-mails: of somebody who may not, nothing but the text of a draft is saved.
			B.GroupPermissions.FillCacheFromTable(B.Crud.GroupPermissionCrud.ListToTable(new List<B.GroupPermission> { new B.GroupPermission { GroupPermNum=1,UserGroupNum=3,PermType=B.EnumPermType.EmailSend } },"GroupPermission"));
			List<string> listAsked=new List<string>();
			DialogResult Ask(string text,MessageBoxButtons messageBoxButtons) {
				listAsked.Add(text);
				return isYes ? DialogResult.Yes : DialogResult.No;
			}
			//As a list has it: the window reads the rest as it is stored now.
			B.EmailMessage MakeRow(long emailMessageNum) => new B.EmailMessage { EmailMessageNum=emailMessageNum,PatNum=_patient.PatNum,FromAddress=MAILBOX,SentOrReceived=B.EmailSentOrReceived.Neither };
			int countSendsFirst=0;
			List<string> listMessages=InEditEmail(100,(form,emailPreview) => {
				form.FuncShowMessageOverride=Ask;
				if(why=="never Direct") {
					WindowRig.Call(form,"butSave_Click");
				}
				else {
					_emailApi.TrustRefusal=why=="no certificate" ? (422,EmailApiClient.CodeNoCertificateFound) : ((int,string)?)null;
					_emailApi.IsDirectUnanswered=why=="no answer";
					_emailApi.SendFailReason=why=="the mail service" ? "SentDirect failed with error: synthetic" : "";
					WindowRig.Call(form,"butDirectMessage_Click");
					_emailApi.TrustRefusal=null;
					_emailApi.IsDirectUnanswered=false;
					_emailApi.SendFailReason="";
				}
				Assert.HasCount(0,listAsked);
				countSendsFirst=_emailApi.CountSends;
				form.Close();
				long emailMessageNum=_emailApi.DictMessages.Keys.Single();
				using FormEmailMessageEdit formAgain=new FormEmailMessageEdit(MakeRow(emailMessageNum),B.EmailAddresses.GetFirstOrDefault(x => x.EmailUsername==MAILBOX)) {
					StartPosition=FormStartPosition.Manual,Location=new System.Drawing.Point(-9000,0),ShowInTaskbar=false,FuncShowMessageOverride=Ask };
				formAgain.Show();
				WindowRig.Call(formAgain,"butSave_Click");//written once more, as by somebody who only corrects the text
				using FormEmailMessageEdit formThird=new FormEmailMessageEdit(MakeRow(emailMessageNum),B.EmailAddresses.GetFirstOrDefault(x => x.EmailUsername==MAILBOX)) {
					StartPosition=FormStartPosition.Manual,Location=new System.Drawing.Point(-9000,0),ShowInTaskbar=false,FuncShowMessageOverride=Ask };
				formThird.Show();
				WindowRig.Call(formThird,"butSend_Click");
				formThird.Close();
			});
			Assert.AreEqual("",string.Join("|",_kit.ListShown));
			Assert.HasCount(why=="never Direct" ? 0 : 1,listAsked,string.Join("|",listAsked)+" Shown: "+string.Join("|",listMessages));
			Assert.AreEqual(isYes ? 1 : 0,_emailApi.CountSends-countSendsFirst,string.Join("|",listMessages));
			if(isYes) {
				Assert.AreEqual(("Sent",""),(_emailApi.DictMessages.Values.Single().SentOrReceived,_emailApi.DictMessages.Values.Single().FailReason??""),"What went has no mark of a Direct message that did not.");
			}
		}

		///<summary>The new message that takes the text along is known too, once it is stored and opened again.</summary>
		[TestMethod]
		public void AMessageMadeFromADirectOne_IsMeantAsDirect_AndNoOtherIs() {
			B.EmailMessage emailMessage=new B.EmailMessage { SentOrReceived=B.EmailSentOrReceived.SendFailed,FailReason="SentDirect failed with error: The mail service did not confirm the message; it may have been sent." };
			Assert.IsTrue(B.EmailMessages.IsFailedDirect(B.EmailMessages.CreateFromSendInDoubt(emailMessage)));
			emailMessage.FailReason="Sent failed with error: synthetic";
			B.EmailMessage emailMessageNew=B.EmailMessages.CreateFromSendInDoubt(emailMessage);
			Assert.IsFalse(B.EmailMessages.IsFailedDirect(emailMessageNew));
			Assert.AreEqual("",emailMessageNew.FailReason);
			B.EmailMessages.NoteMeantAsDirect(emailMessage);
			Assert.AreEqual("Sent failed with error: synthetic",emailMessage.FailReason,"Of one that failed already the service says why.");
			emailMessage.SentOrReceived=B.EmailSentOrReceived.Received;
			emailMessage.FailReason="SentDirect failed with error: synthetic";
			Assert.IsFalse(B.EmailMessages.IsFailedDirect(emailMessage));
		}

		[TestMethod]
		[Timeout(300000)]
		public void ADirectMessage_ToAnAddressThatIsTrusted_IsSent() {
			List<string> listMessages=InEditEmail(100,(form,emailPreview) => WindowRig.Call(form,"butDirectMessage_Click"));
			Assert.AreEqual("",string.Join("|",_kit.ListShown));
			Assert.AreEqual("SentDirect",_emailApi.DictMessages.Values.Single().SentOrReceived);
			Assert.HasCount(1,listMessages,string.Join("|",listMessages));
			StringAssert.StartsWith(listMessages[0].Trim(),"Sent");
		}

		[TestMethod]
		[Timeout(300000)]
		public void ADirectMessage_WhoseTrustIsRefusedForAnotherReason_IsNotSent_AndTheWindowStays() {
			_emailApi.TrustRefusal=(403,"permission_denied");
			InEditEmail(100,(form,emailPreview) => {
				WindowRig.Call(form,"butDirectMessage_Click");
				Assert.IsTrue(form.Visible);
				Assert.AreEqual(Cursors.Default,form.Cursor);
			});
			Assert.HasCount(1,_kit.ListShown);
			Assert.AreEqual(0,_emailApi.CountSends);
		}

		[TestMethod]
		[Timeout(300000)]
		public void Decrypt_OfASenderWithoutACertificate_SaysSo() {
			_emailApi.TrustRefusal=(422,EmailApiClient.CodeNoCertificateFound);
			List<string> listMessages=InEditEmail(100,(form,emailPreview) => {
				WindowRig.Call(form,"butDecrypt_Click");
				Assert.AreEqual(Cursors.Default,form.Cursor);
			},funcActOn:AnswerOk);
			Assert.AreEqual("",string.Join("|",_kit.ListShown));
			Assert.HasCount(2,listMessages,string.Join("|",listMessages));
			StringAssert.Contains(listMessages[1],"Failed to trust sender because a valid certificate could not be located.");
		}

		///<summary>isRead: whether the sender is trusted can't be read; else it is not trusted, and the trust is refused.</summary>
		[TestMethod]
		[Timeout(300000)]
		[DataRow(true)]
		[DataRow(false)]
		public void Decrypt_WhenTheTrustIsRefused_IsToldOnce_AndTheCursorIsBack(bool isRead) {
			_emailApi.TrustRefusal=(403,"permission_denied");
			_emailApi.IsTrustReadRefused=isRead;
			List<string> listMessages=InEditEmail(100,(form,emailPreview) => {
				WindowRig.Call(form,"butDecrypt_Click");
				Assert.IsTrue(form.Visible);
				Assert.AreEqual(Cursors.Default,form.Cursor);
			},funcActOn:AnswerOk);
			Assert.HasCount(1,_kit.ListShown,string.Join("|",_kit.ListShown));
			Assert.HasCount(isRead ? 0 : 1,listMessages,string.Join("|",listMessages));
		}
	}
}
