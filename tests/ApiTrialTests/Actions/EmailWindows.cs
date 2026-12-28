// What the actions of the e-mail area share: the practice's address with its stand-in for a mail server, messages and attachments, and the two windows as staff open them.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using static ApiTrialTests.WindowParts;
using EmailAddress=OpenPmsDentalBusiness.EmailAddress;
using EmailAttach=OpenPmsDentalBusiness.EmailAttach;
using EmailMessage=OpenPmsDentalBusiness.EmailMessage;

namespace ApiTrialTests.Actions {
	internal static class EmailWindows {
		public const string PREVIEW="emailPreview";
		///<summary>As they stand in the list Show Email In of the inbox.</summary>
		public const int IN_INBOX=0;
		public const int IN_APPOINTMENT=1;
		private const string BODY="Dear Robin,\r\nyour visit is on Monday at 9:00.\r\nExample Dental Office";

		#region Rows
		///<summary>The practice's own address, which the kit made with the stand-in as its servers. Without one nothing is sent, and the action says so.</summary>
		public static EmailAddress GetSender() {
			EmailAddress? emailAddress=EmailAddresses.GetOneFromDb(PrefC.GetLong(PrefName.EmailDefaultAddressNum));
			return emailAddress!=null && emailAddress.SMTPserver==TrialMail.HOST ? emailAddress : throw new InvalidOperationException("The practice's e-mail address does not have the stand-in as its server.");
		}

		///<summary>The user's own mailbox, without a server: the inbox shows it first and downloads nothing. A user has one, whatever action asks first.</summary>
		public static EmailAddress GetMailbox() {
			EmailAddress? emailAddress=EmailAddresses.GetAll().FirstOrDefault(x => x.UserNum==Security.CurUser.UserNum);
			if(emailAddress==null) {
				emailAddress=new EmailAddress { EmailUsername="mailbox"+Security.CurUser.UserNum+"@example.com",SMTPserver="",EmailPassword="",SenderAddress="",Pop3ServerIncoming="",AccessToken="",
					RefreshToken="",QueryString="",UserNum=Security.CurUser.UserNum };
				OpenPmsDentalBusiness.Crud.EmailAddressCrud.Insert(emailAddress);
			}
			EmailAddresses.RefreshCache();
			return emailAddress;
		}

		public static void ArrangePatient(TrialContext trialContext) {
			trialContext.Keys["patient"]=Rows.NewPatient().PatNum;
		}

		///<summary>Not stored yet, as Compose begins it.</summary>
		public static EmailMessage NewMessage(TrialContext trialContext,string to) {
			return new EmailMessage { PatNum=trialContext.Keys["patient"],PatNumSubj=trialContext.Keys["patient"],FromAddress=GetSender().GetFrom(),ToAddress=to,Subject="Your visit",BodyText=BODY,
				MsgDateTime=DateTime.Now,MsgType=EmailMessageSource.Manual };
		}

		///<summary>A message that is stored already. name: in Keys.</summary>
		public static void AddMessage(TrialContext trialContext,string name,EmailSentOrReceived emailSentOrReceived,string patient="patient",Action<EmailMessage>? actionChange=null) {
			bool isReceived=EmailMessages.IsReceived(emailSentOrReceived);
			string mailbox=isReceived ? GetMailbox().EmailUsername : GetSender().EmailUsername;
			EmailMessage emailMessage=new EmailMessage { PatNum=patient=="" ? 0 : trialContext.Keys[patient],FromAddress=isReceived ? "ann@example.com" : mailbox,
				ToAddress=isReceived ? mailbox : TrialMail.TAKEN,RecipientAddress=isReceived ? mailbox : "",Subject="About "+name,BodyText="Text of "+name+".",
				MsgDateTime=DateTime.Today.AddDays(-2).AddHours(9).AddMinutes(trialContext.Keys.Count),SentOrReceived=emailSentOrReceived,MsgType=EmailMessageSource.Manual,
				RawEmailIn=isReceived ? "Subject: About "+name+"\r\nContent-Type: text/plain\r\n\r\nText of "+name+".\r\n" : "",UserNum=isReceived ? 0 : Security.CurUser.UserNum };
			actionChange?.Invoke(emailMessage);
			trialContext.Keys[name]=EmailMessages.Insert(emailMessage);
		}

		///<summary>As the windows attach a file that they made themselves: written into the folder of the attachments, and with the message's row when that is stored.</summary>
		public static EmailAttach NewAttach(string name="Letter.pdf") {
			return EmailAttaches.CreateAttach(name,Encoding.ASCII.GetBytes("%PDF-1.4\n% Synthetic file of the trial: "+name+"\n%%EOF\n"));
		}

		///<summary>What is stored of a message, beside what the comparison of the rows sees.</summary>
		public static void SayStored(TrialContext trialContext,string name) {
			EmailMessage emailMessage=EmailMessages.GetOne(trialContext.Keys[name]);
			trialContext.Say("Stored as "+name,emailMessage==null ? "nothing" : emailMessage.SentOrReceived+", \""+emailMessage.Subject+"\", hidden in: "+emailMessage.HideIn+", files: "+emailMessage.Attachments.Count);
		}

		///<summary>How many messages the patient has, by their state: a second Send must not store a second one.</summary>
		public static void SayMessages(TrialContext trialContext) {
			trialContext.Say("Messages of the patient",string.Join(", ",DataCore.GetTable("SELECT SentOrReceived,COUNT(*) FROM emailmessage WHERE PatNum="+POut.Long(trialContext.Keys["patient"])
				+" GROUP BY SentOrReceived ORDER BY SentOrReceived").Rows.Cast<System.Data.DataRow>().Select(x => (EmailSentOrReceived)PIn.Int(x[0].ToString())+": "+x[1])));
		}
		#endregion Rows

		#region Windows
		///<summary>Edit Email. What it says of a failed send are its own words; the reason, which the mail server or the API gives, stands in the message's row.</summary>
		public static void InMessage(TrialContext trialContext,EmailMessage emailMessage,Action<Form> action,EmailAddress? emailAddress=null,bool isDeleteAllowed=true) {
			trialContext.Windows["FrmFriendlyException"]=form => trialContext.Say("Failure",Get<WpfControls.UI.Label>(form,"labelFriendlyMessage").Text.Split('\n')[0].TrimEnd());
			trialContext.Windows[nameof(FormEmailMessageEdit)]=action;
			using FormEmailMessageEdit formEmailMessageEdit=new FormEmailMessageEdit(emailMessage,emailAddress??GetSender(),isDeleteAllowed) { IsNew=emailMessage.EmailMessageNum==0 };
			trialContext.Say("Closed with",formEmailMessageEdit.ShowDialog());
			trialContext.Say("Changed",formEmailMessageEdit.DidEmailChange);
		}

		public static void InStored(TrialContext trialContext,string name,Action<Form> action,bool isDeleteAllowed=true) {
			EmailMessage? emailMessage=EmailMessages.GetOne(trialContext.Keys[name]);
			if(emailMessage==null) {
				trialContext.Say("Not opened",name+" is gone");
				return;
			}
			InMessage(trialContext,emailMessage,action,EmailMessages.IsReceived(emailMessage.SentOrReceived) ? GetMailbox() : GetSender(),isDeleteAllowed);
		}

		///<summary>Who sees a mailbox reaches its messages without a right, in the program's inbox as at the API.</summary>
		public static TrialAction InAMailbox(TrialAction trialAction) {
			trialAction.OpenToAnybody=trialAction.OpenToAnybody.Concat(new[] { "updateEmailMessage","setEmailMessageAttachments","setEmailMessageRead","receiveEmailMessages","searchEmailMessages" }).ToArray();
			return trialAction;
		}

		///<summary>Send, or Reply, is in the window's toolbar with a menu beside it; for a message that was sent the toolbar has only Cancel.</summary>
		public static void Send(Form form) {
			OpenPmsDental.UI.ToolBarOD toolBarOD=Get<OpenPmsDental.UI.ToolBarOD>(form,"toolBarSend");
			if(!toolBarOD.Visible || toolBarOD.Buttons[0].Style!=OpenPmsDental.UI.ODToolBarButtonStyle.DropDownButton) {
				throw new ControlIsOffException("Send is not in "+form.GetType().Name);
			}
			Press(form,"butSend_Click");
		}

		///<summary>Types into the message of the window: textToAddress, textSubject, textBodyText.</summary>
		public static void TypeInMessage(Form form,string control,string text) {
			Type(Get<EmailPreviewControl>(form,PREVIEW),control,text);
		}

		///<summary>Show Email In: takes the selection off one place, or off all of them.</summary>
		public static void HideIn(object window,int? place=null) {
			OpenPmsDental.UI.ListBox listBox=Get<OpenPmsDental.UI.ListBox>(window,"listShowIn");
			if(place==null) {
				listBox.SetAll(false);
				return;
			}
			listBox.SetSelected(place.Value,false);
		}

		public static EmailPreviewControl GetPreview(Form form) {
			return Get<EmailPreviewControl>(form,PREVIEW);
		}

		///<summary>The Email Inbox with these messages selected, by their names in Keys.</summary>
		public static void InInbox(TrialContext trialContext,Action<Form> action,params string[] arrayNames) {
			trialContext.Windows[nameof(FormEmailInbox)]=form => {
				SelectMessages(trialContext,form,arrayNames);
				action(form);
				SayRows(trialContext,form);
			};
			using FormEmailInbox formEmailInbox=new FormEmailInbox();
			formEmailInbox.ShowDialog();
		}

		public static void SelectMessages(TrialContext trialContext,Form form,params string[] arrayNames) {
			GridOD gridOD=Get<GridOD>(form,"gridInbox");
			gridOD.SetAll(false);
			foreach(string name in arrayNames) {
				gridOD.SetSelected(GetRow(trialContext,form,name),true);
			}
		}

		public static int GetRow(TrialContext trialContext,Form form,string name) {
			int index=Get<GridOD>(form,"gridInbox").ListGridRows.ToList().FindIndex(x => ((EmailMessage)x.Tag).EmailMessageNum==trialContext.Keys[name]);
			if(index<0 && trialContext.IsOneOfTwo) {
				throw new ControlIsOffException("The inbox does not show the message "+name+" any more");//the other one hid or deleted it
			}
			return index>=0 ? index : throw new InvalidOperationException("The inbox does not show the message "+name+".");
		}

		///<summary>What staff see of the action's own messages afterwards.</summary>
		public static void SayRows(TrialContext trialContext,Form form) {
			foreach(GridRow gridRow in Get<GridOD>(form,"gridInbox").ListGridRows.Where(x => trialContext.Keys.ContainsValue(((EmailMessage)x.Tag).EmailMessageNum))) {
				trialContext.Say("Row",string.Join(" | ",gridRow.Cells.Select(x => x.Text))+(gridRow.Bold ? " | bold" : ""));
			}
		}
		#endregion Windows
	}
}
