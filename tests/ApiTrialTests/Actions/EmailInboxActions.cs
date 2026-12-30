// The Email Inbox (docs/port-notes/OS-EMAIL.md): reading, marking, hiding and deleting received messages, moving them to another patient, and fetching new ones. All but the last in a mailbox of
// the user's own that has no server, so that opening the window fetches nothing.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Email;
using static ApiTrialTests.Actions.EmailWindows;
using static ApiTrialTests.WindowParts;
using EmailAddress=OpenPmsDentalBusiness.EmailAddress;

namespace ApiTrialTests.Actions {
	public static class EmailInboxActions {
		private const int COLUMN_SUBJECT=1;

		public static readonly TrialAction[] Actions=new[] {
			//The API says itself whose mailboxes are shown to whoever asks (searchEmailMessages), and the window works it out: both must have the same, in the same order.
			new TrialAction("The mailboxes that the inbox offers",ArrangeMailboxes,x => {
				List<long> listWindow=new List<long>();
				InInbox(x,form => listWindow=Get<OpenPmsDental.UI.ComboBox>(form,"comboEmailAddress").Items.GetAll<EmailAddress>().Select(y => y.EmailAddressNum).ToList());
				x.Say("The window",NameMailboxes(x,listWindow));
				if(!ApiRouting.IsRouted(ApiArea.Email)) {
					x.Say("Who is asked",NameMailboxes(x,listWindow));
					return;
				}
				try {
					x.Say("Who is asked",NameMailboxes(x,ApiConnection.GetSession().Send<EmailMessageSearchResult>(new ApiCall(ApiOperations.SearchEmailMessages) { Body=new EmailMessageSearch() }).Value!.EmailAddressNums));
				}
				catch(ApiException ex) {
					x.Say("Who is asked",ex.Status+" "+ex.Code);
				}
			}) { ChangesNothing="it only reads" },
			#region Read and unread
			new TrialAction("A new message is shown with a click",ArrangeUnread,x => InInbox(x,form => Click(x,form,"first"),"first")),
			//Without a patient only who sees the mailbox reaches it: the user's own here, and that of a clinic that the user may use and one who is limited to another may not. For the runs of refusals.
			new TrialAction("A new message without a patient, in one's own mailbox, is marked read and gets a patient",x => {
				ArrangePatient(x);
				AddMessage(x,"first",EmailSentOrReceived.Received,patient:"");
			},x => MarkAndGive(x,"patient")),
			new TrialAction("A new message without a patient, in the mailbox of a clinic, is marked read and gets a patient",x => {
				ArrangeMailboxes(x);
				List<Clinic> listClinics=Clinics.GetForUserod(Security.CurUser).OrderBy(y => y.ClinicNum).Take(2).ToList();
				DataCore.NonQ("UPDATE clinic SET EmailAddressNum=0 WHERE ClinicNum="+POut.Long(listClinics[0].ClinicNum));
				DataCore.NonQ("UPDATE clinic SET EmailAddressNum="+POut.Long(x.Keys["own clinic's"])+" WHERE ClinicNum="+POut.Long(listClinics.Last().ClinicNum));
				Clinics.RefreshCache();
				AddMessage(x,"first",EmailSentOrReceived.Received,patient:"",actionChange:y => y.ToAddress=y.RecipientAddress=DataCore.GetScalar("SELECT EmailUsername FROM emailaddress WHERE EmailAddressNum="
					+POut.Long(x.Keys["own clinic's"])));
			},x => MarkAndGive(x,"patient")),
			new TrialAction("A new message of a patient, in one's own mailbox, is marked read and gets another patient",ArrangeTwoPatients,x => MarkAndGive(x,"other")),
			new TrialAction("A new message is opened with a double click",ArrangeUnread,x => InInbox(x,form => {
				Press(form,"gridInboxSent_CellDoubleClick",null,new ODGridClickEventArgs(COLUMN_SUBJECT,GetRow(x,form,"first"),MouseButtons.Left));
				foreach(FormEmailMessageEdit formEmailMessageEdit in Application.OpenForms.OfType<FormEmailMessageEdit>().ToList()) {//it stays open beside the inbox
					x.Say("Opened",GetPreview(formEmailMessageEdit).Subject);
					formEmailMessageEdit.Close();
				}
			},"first")),
			new TrialAction("Two messages are marked read",ArrangeUnread,x => InInbox(x,form => Press(form,"butMarkRead_Click"),"first","second")),
			new TrialAction("Two messages are marked unread",x => ArrangeReceived(x,EmailSentOrReceived.Read),x => InInbox(x,form => Press(form,"butMarkUnread_Click"),"first","second")),
			new TrialAction("A web mail, a Direct message and a read one are marked read",x => {
				ArrangePatient(x);
				AddMessage(x,"webmail",EmailSentOrReceived.WebMailReceived,actionChange:y => y.RawEmailIn="");
				AddMessage(x,"direct",EmailSentOrReceived.ReceivedDirect);
				AddMessage(x,"read",EmailSentOrReceived.Read);
			},x => {
				foreach(string name in new[] { "webmail","direct","read" }) {//the inbox does not show the first
					x.Say(name,EmailMessages.UpdateSentOrReceivedRead(EmailMessages.GetOne(x.Keys[name])));
				}
			}),
			#endregion Read and unread

			#region Show Email In
			new TrialAction("A received message is no more shown in the appointment",ArrangeUnread,x => InInbox(x,form => Hide(form,IN_APPOINTMENT),"first")),
			new TrialAction("Three messages in different states are hidden everywhere at once",x => {
				ArrangePatient(x);
				AddMessage(x,"first",EmailSentOrReceived.Received);
				AddMessage(x,"second",EmailSentOrReceived.Read,actionChange:y => {
					y.HideIn=HideInFlags.ApptEdit;
					y.Attachments.Add(NewAttach());
				});
				AddMessage(x,"third",EmailSentOrReceived.ReadDirect,patient:"");
			},x => {
				InInbox(x,form => Hide(form),"first","second","third");
				SayStored(x,"second");
			}),
			SentIsHidden("A sent message is no more shown in the appointment",EmailSentOrReceived.Sent),
			SentIsHidden("A message whose sending failed is no more shown in the appointment",EmailSentOrReceived.SendFailed),
			#endregion Show Email In

			#region Another patient
			new TrialAction("A message gets another patient",ArrangeTwoPatients,x => ChangePatient(x,"first")),
			new TrialAction("Two messages get another patient",ArrangeTwoPatients,x => ChangePatient(x,"first","second")),
			new TrialAction("A message of nobody gets a patient",x => {
				ArrangeTwoPatients(x);
				AddMessage(x,"nobodys",EmailSentOrReceived.Received,patient:"");
			},x => ChangePatient(x,"nobodys")),
			#endregion Another patient

			#region Delete
			new TrialAction("Delete hides a message of a patient",ArrangeUnread,x => {
				InInbox(x,form => Press(form,"butDelete_Click"),"first");
				SayStored(x,"first");
			}),
			new TrialAction("Delete of a message of a patient and of one of nobody",ArrangeMixed,x => {
				InInbox(x,form => Press(form,"butDelete_Click"),"patients","nobodys");
				SayStored(x,"patients");
				SayStored(x,"nobodys");
			}) { Permission=EnumPermType.EmailMessageDelete,OpenToAnybody=EmailActions.OfDeleted },
			new TrialAction("Delete in the inbox is not confirmed",ArrangeMixed,x => {
				x.Answers["Permanently delete or hide"]=DialogResult.Cancel;
				InInbox(x,form => Press(form,"butDelete_Click"),"patients","nobodys");
			}) { Permission=EnumPermType.EmailMessageDelete,ChangesNothing="Cancel is pressed" },
			new TrialAction("A message that another computer deleted meanwhile is deleted",ArrangeMixed,x => InInbox(x,form => {
				DataCore.NonQ("DELETE FROM emailmessage WHERE EmailMessageNum="+POut.Long(x.Keys["nobodys"]));
				Press(form,"butDelete_Click");
			},"nobodys")) { Permission=EnumPermType.EmailMessageDelete },
			new TrialAction("A web mail is deleted, with its line",x => {
				ArrangePatient(x);
				AddMessage(x,"webmail",EmailSentOrReceived.WebMailReceived,actionChange:y => {
					y.RawEmailIn="";
					y.PatNum=0;
					y.PatNumSubj=x.Keys["patient"];
				});
			},x => {//FormEmailInbox.butDelete_Click
				OpenPmsDentalBusiness.EmailMessage emailMessage=EmailMessages.GetOne(x.Keys["webmail"]);
				EmailMessages.Delete(emailMessage);
				EmailMessages.LogWebMailDeleted(emailMessage);
			}) { Permission=EnumPermType.EmailMessageDelete },
			#endregion Delete

			#region New mail
			new TrialAction("New messages are fetched, and a second look finds no more",ArrangePatient,x => {
				SetPassword("right");
				x.Say("Fetched",EmailMessages.ReceiveFromInbox(GetSender()));
				x.Say("Fetched again",EmailMessages.ReceiveFromInbox(GetSender()));
			}) { Permission=EnumPermType.Setup,User=TrialUser.Administrator },
			new TrialAction("The mail server refuses the password",ArrangePatient,x => {
				SetPassword("wrong");
				try {
					x.Say("Fetched",EmailMessages.ReceiveFromInbox(GetSender()));
				}
				catch(Exception ex) when(!(ex is ApiException)) {//in whose words is another matter: the program has the server's, the API its own
					x.Say("Not fetched",ex.Message=="" ? "without a reason" : "with a reason");
				}
			}) { Permission=EnumPermType.Setup,User=TrialUser.Administrator },
			#endregion New mail
		}.Select(TrialAction.In(EnumPermType.ManageModule)).Concat(new[] {
			//The window asks for no right of its own, so this user can open it here, though not from the main window.
			new TrialAction("Delete of a message of nobody by who may not",ArrangeMixed,x => InInbox(x,form => Press(form,"butDelete_Click"),"nobodys"))
				{ User=TrialUser.NoPermission,ChangesNothing="the window refuses it" },
		}).Concat(ServiceSwitch.IsThere ? new[] {
			//Marking says that nothing was saved while the service does not answer, the window stays and shows what is stored, and the same click works when it answers again.
			new TrialAction("The service stops while the inbox is open, and is there again",ArrangeUnread,x => {
				InInbox(x,form => {
					ServiceSwitch.Turn("stop");
					try {
						Press(form,"butMarkRead_Click");
						SayRows(x,form);
					}
					finally {
						ServiceSwitch.Turn("start");
					}
					SelectMessages(x,form,"first","second");
					Press(form,"butMarkRead_Click");
				},"first","second");
				SayStored(x,"first");
				SayStored(x,"second");
			}) { Permission=EnumPermType.ManageModule },
		} : new TrialAction[0]).ToArray();

		public static readonly TrialRace[] Races=new[] {
			new TrialRace("Two give one message to different patients",x => {
				ArrangeTwoPatients(x);
				x.Keys["third"]=Rows.NewPatient(fName:"Jamie").PatNum;
			},x => SetPatient(x,"other"),x => SetPatient(x,"third"),x => x.Say("Messages of the patients",string.Join(", ",new[] { "patient","other","third" }.Select(y =>
				DataCore.GetScalar("SELECT COUNT(*) FROM emailmessage WHERE PatNum="+POut.Long(x.Keys[y])))))) { Permission=EnumPermType.ManageModule },
			new TrialRace("One hides a message while another deletes it",x => {
				ArrangePatient(x);
				AddMessage(x,"first",EmailSentOrReceived.Read,patient:"");
			},x => InInbox(x,form => Hide(form,IN_APPOINTMENT),"first"),x => InInbox(x,form => Press(form,"butDelete_Click"),"first"),x => SayStored(x,"first")) { Permission=EnumPermType.EmailMessageDelete },
			new TrialRace("One marks a message read while another hides it",x => {
				ArrangePatient(x);
				AddMessage(x,"first",EmailSentOrReceived.Received);
			},x => InInbox(x,form => Press(form,"butMarkRead_Click"),"first"),x => InInbox(x,form => Hide(form,IN_APPOINTMENT),"first"),x => SayStored(x,"first")) { Permission=EnumPermType.ManageModule },
		};

		#region Rows
		///<summary>One of each kind that the window tells apart: the user's own, another user's, the one of the clinic that the limited user has, that of another clinic, and two that are nobody's.
		///The practice's own is there already.</summary>
		private static void ArrangeMailboxes(TrialContext trialContext) {
			ArrangePatient(trialContext);
			Clinic clinicOwn=Clinics.GetForUserod(Security.CurUser).OrderBy(x => x.ClinicNum).First();
			Clinic clinicOther=Clinics.GetDeepCopy().OrderBy(x => x.ClinicNum).Last(x => x.ClinicNum!=clinicOwn.ClinicNum);
			foreach(string name in new[] { "nobody's","another clinic's","own clinic's","another user's","second of nobody" }) {
				trialContext.Keys[name]=OpenPmsDentalBusiness.Crud.EmailAddressCrud.Insert(new EmailAddress { EmailUsername=name.Replace("'","").Replace(' ','.')+"@example.com",SMTPserver="",EmailPassword="",
					SenderAddress="",Pop3ServerIncoming="",AccessToken="",RefreshToken="",QueryString="",UserNum=name=="another user's" ? Userods.GetFirstOrDefault(x => x.UserNum!=Security.CurUser.UserNum).UserNum : 0 });
			}
			DataCore.NonQ("UPDATE clinic SET EmailAddressNum="+POut.Long(trialContext.Keys["own clinic's"])+" WHERE ClinicNum="+POut.Long(clinicOwn.ClinicNum));
			DataCore.NonQ("UPDATE clinic SET EmailAddressNum="+POut.Long(trialContext.Keys["another clinic's"])+" WHERE ClinicNum="+POut.Long(clinicOther.ClinicNum));
			trialContext.Keys["the user's own"]=GetMailbox().EmailAddressNum;
			trialContext.Keys["the practice's"]=GetSender().EmailAddressNum;
			Clinics.RefreshCache();
		}

		private static string NameMailboxes(TrialContext trialContext,List<long> listEmailAddressNums) {
			return string.Join(", ",listEmailAddressNums.Select(x => trialContext.Keys.Where(y => y.Key!="patient" && y.Value==x).Select(y => y.Key).FirstOrDefault()??"another one"));
		}

		private static void ArrangeReceived(TrialContext trialContext,EmailSentOrReceived emailSentOrReceived) {
			ArrangePatient(trialContext);
			AddMessage(trialContext,"first",emailSentOrReceived);
			AddMessage(trialContext,"second",emailSentOrReceived);
		}

		private static void ArrangeUnread(TrialContext trialContext) {
			ArrangeReceived(trialContext,EmailSentOrReceived.Received);
		}

		private static void ArrangeTwoPatients(TrialContext trialContext) {
			ArrangeUnread(trialContext);
			trialContext.Keys["other"]=Rows.NewPatient(fName:"Casey").PatNum;
		}

		private static void ArrangeMixed(TrialContext trialContext) {
			ArrangePatient(trialContext);
			AddMessage(trialContext,"patients",EmailSentOrReceived.Read);
			AddMessage(trialContext,"nobodys",EmailSentOrReceived.Read,patient:"");
		}
		#endregion Rows

		#region The window
		private static void Click(TrialContext trialContext,Form form,string name) {
			Press(form,"gridInboxSent_CellClick",null,new ODGridClickEventArgs(COLUMN_SUBJECT,GetRow(trialContext,form,name),MouseButtons.Left));
		}

		///<summary>A click into the list Show Email In.</summary>
		private static void Hide(Form form,int? place=null) {
			HideIn(form,place);
			Press(form,"listHideInFlags_MouseClick",null,new MouseEventArgs(MouseButtons.Left,1,1,1,0));
		}

		///<summary>What the inbox does for its list of sent messages.</summary>
		private static TrialAction SentIsHidden(string name,EmailSentOrReceived emailSentOrReceived) {
			return new TrialAction(name,x => {
				ArrangePatient(x);
				AddMessage(x,"sent",emailSentOrReceived,actionChange:y => y.Attachments.Add(NewAttach()));
			},x => {
				OpenPmsDentalBusiness.EmailMessage emailMessage=EmailMessages.GetMailboxForAddress(GetSender(),DateTime.Today.AddDays(-31),DateTime.Today,MailboxType.Sent)
					.Single(y => y.EmailMessageNum==x.Keys["sent"]);//with the beginning of the text only, as the window holds it
				OpenPmsDentalBusiness.EmailMessage emailMessageOld=emailMessage.Copy();
				emailMessage.HideIn=HideInFlags.ApptEdit;
				EmailMessages.Update(emailMessage,emailMessageOld,isAttachmentSyncNeeded:false);
				SayStored(x,"sent");
			});
		}

		private static void ChangePatient(TrialContext trialContext,params string[] arrayNames) {
			trialContext.Windows[nameof(FrmPatientSelect)]=form => {
				FrmPatientSelect frmPatientSelect=(FrmPatientSelect)GetWindow(form);
				frmPatientSelect.PatNumSelected=trialContext.Keys["other"];
				frmPatientSelect.IsDialogOK=true;
			};
			InInbox(trialContext,form => Press(form,"butChangePat_Click"),arrayNames);
		}

		///<summary>What Mark Read and Change Patient do with the message that is selected.</summary>
		private static void MarkAndGive(TrialContext trialContext,string patient) {
			OpenPmsDentalBusiness.EmailMessage emailMessage=EmailMessages.GetOne(trialContext.Keys["first"]);
			emailMessage.SentOrReceived=EmailMessages.UpdateSentOrReceivedRead(emailMessage);
			emailMessage.PatNum=trialContext.Keys[patient];
			EmailMessages.UpdatePatNum(emailMessage);
			SayStored(trialContext,"first");
		}

		private static void SetPatient(TrialContext trialContext,string patient) {
			OpenPmsDentalBusiness.EmailMessage emailMessage=EmailMessages.GetOne(trialContext.Keys["first"]);
			emailMessage.PatNum=trialContext.Keys[patient];
			EmailMessages.UpdatePatNum(emailMessage);
		}

		///<summary>The password of the practice's address. The API keeps it itself and never in the database; the program's own way has it in the address's row.</summary>
		private static void SetPassword(string password) {
			EmailAddress emailAddress=GetSender();
			if(ApiRouting.IsRouted(ApiArea.Email)) {
				ApiEmail.GetClient().SetPassword(emailAddress.EmailAddressNum,password);
				return;
			}
			emailAddress.EmailPassword=MiscUtils.Encrypt(password);
			EmailAddresses.Update(emailAddress);
		}
		#endregion The window
	}
}
