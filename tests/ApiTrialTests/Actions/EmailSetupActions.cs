// The setup of e-mail (docs/port-notes/OS-EMAIL.md): addresses, templates with their files, autographs, and what Database Maintenance and the archive do with messages. An address that an action
// makes has no server (tools/ApiTrial/outside-connections.sql).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using static ApiTrialTests.Actions.EmailWindows;
using static ApiTrialTests.WindowParts;
using EmailAddress=OpenPmsDentalBusiness.EmailAddress;
using EmailAttach=OpenPmsDentalBusiness.EmailAttach;
using EmailAutograph=OpenPmsDentalBusiness.EmailAutograph;
using EmailTemplate=OpenPmsDentalBusiness.EmailTemplate;

namespace ApiTrialTests.Actions {
	public static class EmailSetupActions {
		///<summary>A template asks for Setup, its files, as those of any message, for the right to send.</summary>
		private static readonly string[] _arrayOperationsOfFiles=new[] { "allocateEmailAttach","createEmailAttach","deleteEmailAttach" };

		public static readonly TrialAction[] Actions=new[] {
			#region Addresses
			//The window itself asks the OpenPMS API for the address's sign-in, so the program's own way has only what its Save does.
			new TrialAction("An e-mail address is added",x => { },x => {
				EmailAddress emailAddress=NewAddress("added@example.com");
				x.SayKey("Address","emailaddress",EmailAddresses.Insert(emailAddress));
			}),
			new TrialAction("An e-mail address gets another sender and port",ArrangeAddress,x => {
				EmailAddress emailAddress=EmailAddresses.GetOneFromDb(x.Keys["address"]);
				emailAddress.SenderAddress="Example Dental Office <front@example.com>";
				emailAddress.ServerPort=587;
				emailAddress.UseSSL=true;
				EmailAddresses.Update(emailAddress);
			}),
			new TrialAction("An e-mail address is given to a user",ArrangeAddress,x => {
				EmailAddress emailAddress=EmailAddresses.GetOneFromDb(x.Keys["address"]);
				emailAddress.UserNum=Security.CurUser.UserNum;
				EmailAddresses.Update(emailAddress);
			}),
			new TrialAction("An e-mail address is deleted",ArrangeAddress,x => EmailAddresses.Delete(x.Keys["address"])) {
				OpenToAnybody=new[] { "deleteEmailAddress" },//a person may delete their own; of one that is gone nobody can say whose it was
			},
			#endregion Addresses

			#region Templates
			new TrialAction("A template with a file is added",x => { },x => InTemplate(x,new EmailTemplate { Subject="",BodyText="",Description="" },true,form => {
				Type(form,"textDescription","After a visit");
				Type(form,"textSubject","How was your visit?");
				Type(form,"textBodyText","Dear [NameF],\r\nthank you for coming.");
				Get<List<EmailAttach>>(form,"_listEmailAttachesDisplayed").Add(NewAttach("Leaflet.pdf"));
				Press(form,"butSave_Click");
			})) { OpenToAnybody=_arrayOperationsOfFiles },
			new TrialAction("A template is changed, one file goes and another comes",ArrangeTemplate,x => InTemplate(x,GetTemplate(x),false,form => {
				Type(form,"textSubject","Another subject");
				List<EmailAttach> listEmailAttaches=Get<List<EmailAttach>>(form,"_listEmailAttachesDisplayed");
				listEmailAttaches.RemoveAll(y => y.DisplayedFileName=="Leaflet.pdf");
				listEmailAttaches.Add(NewAttach("New leaflet.pdf"));
				Press(form,"butSave_Click");
			})) { OpenToAnybody=_arrayOperationsOfFiles },
			new TrialAction("A template without a description is not saved",ArrangeTemplate,x => InTemplate(x,GetTemplate(x),false,form => {
				Type(form,"textDescription","");
				Press(form,"butSave_Click");
			})) { ChangesNothing="the window asks for a description" },
			new TrialAction("A template is deleted",ArrangeTemplate,x => EmailTemplates.Delete(GetTemplate(x))),
			#endregion Templates

			#region Autographs
			//Who may send writes autographs, in the message's window.
			new TrialAction("An autograph is added",x => { },x => InAutograph(x,new EmailAutograph { Description="",EmailAddress="",AutographText="" },true,form => {
				Type(form,"textDescription","Front desk");
				Type(form,"textEmailAddress","office@example.com");
				Type(form,"textAutographText","Example Dental Office\r\n(503) 555-0100");
				Press(form,"butSave_Click");
			})) { Permission=EnumPermType.EmailSend },
			new TrialAction("An autograph is changed",ArrangeAutograph,x => InAutograph(x,GetAutograph(x),false,form => {
				Type(form,"textAutographText","Another text\r\n(503) 555-0101");
				Press(form,"butSave_Click");
			})) { Permission=EnumPermType.EmailSend },
			new TrialAction("An autograph is deleted",ArrangeAutograph,x => EmailAutographs.Delete(x.Keys["autograph"])) { Permission=EnumPermType.EmailSend },
			#endregion Autographs

			#region The archive
			new TrialAction("The archive deletes the messages before a date",x => {
				ArrangePatient(x);
				AddMessage(x,"old",EmailSentOrReceived.Sent,actionChange:y => {
					y.MsgDateTime=new DateTime(1995,3,2,9,0,0);
					y.Attachments.Add(NewAttach());
				});
				AddMessage(x,"new",EmailSentOrReceived.Sent);
			},x => {
				DateTime date=new DateTime(1995,12,31);
				x.Say("Deleted",EmailMessages.DeleteBeforeDate(date));
				string logText=EmailMessages.GetLogTextDeleteBeforeDate(date);
				if(logText!="") {//as Remove Old Data of the Backup window
					SecurityLogs.MakeLogEntry(EnumPermType.Backup,0,logText);
				}
				SayStored(x,"old");
				SayStored(x,"new");
			}) { Permission=EnumPermType.Backup },
			#endregion The archive
		}.Select(AsAdministrator).ToArray();

		private static TrialAction AsAdministrator(TrialAction trialAction) {
			trialAction.User=TrialUser.Administrator;
			trialAction.Permission=trialAction.Permission==EnumPermType.None ? EnumPermType.Setup : trialAction.Permission;
			return trialAction;
		}

		#region Rows and windows
		private static EmailAddress NewAddress(string username) {
			return new EmailAddress { EmailUsername=username,SMTPserver="",EmailPassword="",SenderAddress="",Pop3ServerIncoming="",AccessToken="",RefreshToken="",QueryString="" };
		}

		private static void ArrangeAddress(TrialContext trialContext) {
			DataCore.NonQ("DELETE FROM emailaddress WHERE EmailUsername='setup@example.com'");//of the action before: a user name may be there once
			trialContext.Keys["address"]=EmailAddresses.Insert(NewAddress("setup@example.com"));
		}

		private static void ArrangeTemplate(TrialContext trialContext) {
			long emailTemplateNum=EmailTemplates.Insert(new EmailTemplate { Description="Before a visit",Subject="Your visit",BodyText="Dear [NameF]" });
			trialContext.Keys["template"]=emailTemplateNum;
			List<EmailAttach> listEmailAttaches=new List<EmailAttach> { NewAttach("Leaflet.pdf"),NewAttach("Map.pdf") };
			listEmailAttaches.ForEach(x => x.EmailTemplateNum=emailTemplateNum);
			EmailAttaches.InsertMany(listEmailAttaches);
			EmailTemplates.RefreshCache();
		}

		private static EmailTemplate GetTemplate(TrialContext trialContext) {
			EmailTemplates.RefreshCache();
			return EmailTemplates.GetDeepCopy().Single(x => x.EmailTemplateNum==trialContext.Keys["template"]);
		}

		private static void InTemplate(TrialContext trialContext,EmailTemplate emailTemplate,bool isNew,Action<System.Windows.Forms.Form> action) {
			trialContext.Windows[nameof(FormEmailTemplateEdit)]=action;
			using FormEmailTemplateEdit formEmailTemplateEdit=new FormEmailTemplateEdit { EmailTemplateCur=emailTemplate,IsNew=isNew };
			trialContext.Say("Closed with",formEmailTemplateEdit.ShowDialog());
		}

		private static void ArrangeAutograph(TrialContext trialContext) {
			trialContext.Keys["autograph"]=EmailAutographs.Insert(new EmailAutograph { Description="Nobody's",EmailAddress="",AutographText="Example Dental Office" });
		}

		private static EmailAutograph GetAutograph(TrialContext trialContext) {
			EmailAutographs.RefreshCache();
			return EmailAutographs.GetDeepCopy().Single(x => x.EmailAutographNum==trialContext.Keys["autograph"]);
		}

		private static void InAutograph(TrialContext trialContext,EmailAutograph emailAutograph,bool isNew,Action<System.Windows.Forms.Form> action) {
			trialContext.Windows[nameof(FormEmailAutographEdit)]=action;
			using FormEmailAutographEdit formEmailAutographEdit=new FormEmailAutographEdit(emailAutograph,isNew);
			trialContext.Say("Closed with",formEmailAutographEdit.ShowDialog());
		}
		#endregion Rows and windows
	}
}
