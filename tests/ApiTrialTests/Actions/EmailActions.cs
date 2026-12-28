// E-mail that the practice writes (docs/port-notes/OS-EMAIL.md): drafts, attachments, and Send, each time with a message that is taken, one that is refused and one of which nobody knows whether
// it arrived. The stand-in for the mail server decides by the recipient (TrialMail). Synthetic messages to example.com only; nothing leaves this computer.
// Not here: Direct messages, TLS and the sign-ins of Google and Microsoft, which the stand-in does not have; a recall's or confirmation's message through the API, which needs the practice's
// page to unsubscribe; and a service that is stopped while a window is open (EmailSaveRefusedDbTests).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Windows.Forms;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using static ApiTrialTests.Actions.EmailWindows;
using static ApiTrialTests.WindowParts;
using EmailMessage=OpenPmsDentalBusiness.EmailMessage;

namespace ApiTrialTests.Actions {
	public static class EmailActions {
		private const string TEXT_LATER="Dear Robin,\r\nyour visit is on Tuesday at 10:00 instead.";
		private static readonly (string Name,string To)[] _arrayOutcomes=new[] { ("is taken",TrialMail.TAKEN),("is refused",TrialMail.REFUSED),("breaks off, and may have arrived",TrialMail.IN_DOUBT) };

		///<summary>Who may delete a message hangs on its mailbox, so of one that is gone everybody hears only that it is gone. That the right is asked for is tried in the run of refusals, with a message
		///that is there.</summary>
		private static readonly string[] _arrayDeleted=new[] { "deleteEmailMessage" };

		public static readonly TrialAction[] Actions=GetActions().ToArray();

		private static List<TrialAction> GetActions() {
			List<TrialAction> listActions=new List<TrialAction>();
			foreach((string outcome,string to) in _arrayOutcomes) {
				listActions.Add(new TrialAction("A new message "+outcome,ArrangePatient,x => {
					InMessage(x,NewMessage(x,to),form => Send(form));
					SayMessages(x);
				}) { Permission=EnumPermType.EmailSend });
				listActions.Add(new TrialAction("A draft that is sent "+outcome,x => {
					ArrangePatient(x);
					AddMessage(x,"draft",EmailSentOrReceived.Neither);
				},x => {
					InStored(x,"draft",form => {
						TypeInMessage(form,"textToAddress",to);
						TypeInMessage(form,"textSubject","Changed before it was sent");
						Send(form);
					});
					SayMessages(x);
					SayStored(x,"draft");
				}) { Permission=EnumPermType.EmailSend });
				listActions.Add(new TrialAction("A message with two files and a copy "+outcome,ArrangePatient,x => {
					EmailMessage emailMessage=NewMessage(x,to);
					emailMessage.CcAddress=TrialMail.TAKEN_TOO;
					emailMessage.Attachments.Add(NewAttach());
					emailMessage.Attachments.Add(NewAttach("Übersicht 2.pdf"));
					InMessage(x,emailMessage,form => Send(form));
					SayMessages(x);
				}) { Permission=EnumPermType.EmailSend });
				listActions.Add(new TrialAction("A reply "+outcome,x => {
					ArrangePatient(x);
					AddMessage(x,"question",EmailSentOrReceived.Read,actionChange:y => {
						y.FromAddress=to;
						y.RecipientAddress=GetSender().EmailUsername;//the reply goes out from the address that got the message
					});
				},x => {
					InMessage(x,EmailMessages.CreateReply(EmailMessages.GetOne(x.Keys["question"]),GetSender()),form => {
						TypeInMessage(form,"textBodyText","Yes, please come at nine.");
						Send(form);
					});
					SayMessages(x);
				}) { Permission=EnumPermType.EmailSend });
				listActions.Add(new TrialAction("A message without a window "+outcome,ArrangePatient,x => {
					SendWithoutWindow(x,NewMessage(x,to),EmailPurpose.PaymentFailure);
					SayMessages(x);
				}) { Permission=EnumPermType.EmailSend });
			}
			listActions.AddRange(new[] {
				#region Send again
				new TrialAction("After a refusal the text is changed and the message is sent again",ArrangePatient,x => {
					InMessage(x,NewMessage(x,TrialMail.REFUSED),form => {
						Send(form);
						SayMessages(x);
						TypeInMessage(form,"textToAddress",TrialMail.TAKEN);
						TypeInMessage(form,"textBodyText",TEXT_LATER);
						Send(form);
					});
					SayMessages(x);
				}) { Permission=EnumPermType.EmailSend },
				new TrialAction("A message that is refused twice stays one message",ArrangePatient,x => {
					InMessage(x,NewMessage(x,TrialMail.REFUSED),form => {
						Send(form);
						Send(form);
					});
					SayMessages(x);
				}) { Permission=EnumPermType.EmailSend },
				new TrialAction("A message in doubt is sent again to another address",ArrangePatient,x => {
					InMessage(x,NewMessage(x,TrialMail.IN_DOUBT),form => {
						Send(form);
						TypeInMessage(form,"textToAddress",TrialMail.TAKEN);
						Send(form);
					});
					SayMessages(x);
				}) { Permission=EnumPermType.EmailSend },
				new TrialAction("After a refusal the changed message is saved",ArrangePatient,x => {
					InMessage(x,NewMessage(x,TrialMail.REFUSED),form => {
						Send(form);
						TypeInMessage(form,"textBodyText",TEXT_LATER);
						Press(form,"butSave_Click");
					});
					SayMessages(x);
				}) { Permission=EnumPermType.EmailSend },
				#endregion Send again

				#region What is sent
				new TrialAction("A message to two, of whom one is refused",ArrangePatient,x => {
					InMessage(x,NewMessage(x,TrialMail.TAKEN+"; "+TrialMail.REFUSED),form => Send(form));
					SayMessages(x);
				}) { Permission=EnumPermType.EmailSend },
				new TrialAction("A message with a hidden copy and letters that are not ASCII",ArrangePatient,x => {
					EmailMessage emailMessage=NewMessage(x,TrialMail.TAKEN);
					emailMessage.BccAddress=TrialMail.TAKEN_TOO;
					emailMessage.Subject="Señor Müller: 10 € and a very long subject, longer than one line of a header may be, so that it has to be folded";
					emailMessage.BodyText="Größe, señal, 日本.\r\n.\r\n.a line that begins with a full stop\r\n"+new string('x',1200)+"\r\n";
					InMessage(x,emailMessage,form => Send(form));
					SayMessages(x);
				}) { Permission=EnumPermType.EmailSend },
				new TrialAction("A message with the program's own marks for bold is sent as HTML",ArrangePatient,x => {
					EmailMessage emailMessage=NewMessage(x,TrialMail.TAKEN);
					emailMessage.HtmlType=EmailType.Html;
					emailMessage.BodyText="Your visit is <b>on Monday</b>.\r\nSee https://www.example.com";
					EmailMessages.PrepHtmlEmail(emailMessage);
					SendWithoutWindow(x,emailMessage,EmailPurpose.Individual);
					SayMessages(x);
				}) { Permission=EnumPermType.EmailSend },
				new TrialAction("A message of raw HTML is sent",ArrangePatient,x => {
					EmailMessage emailMessage=NewMessage(x,TrialMail.TAKEN);
					emailMessage.HtmlType=EmailType.RawHtml;
					emailMessage.BodyText="<html><body><h1>Your visit</h1><p>On <i>Monday</i>.</p></body></html>";
					EmailMessages.PrepHtmlEmail(emailMessage);
					SendWithoutWindow(x,emailMessage,EmailPurpose.Individual);
					SayMessages(x);
				}) { Permission=EnumPermType.EmailSend },
				new TrialAction("A message without a recipient is not sent",ArrangePatient,x => {
					InMessage(x,NewMessage(x,""),form => Send(form));
					SayMessages(x);
				}) { Permission=EnumPermType.EmailSend,ChangesNothing="the window asks for a recipient" },
				new TrialAction("A message to something that is no address",ArrangePatient,x => {
					InMessage(x,NewMessage(x,"Robin Example"),form => Send(form));
					SayMessages(x);
				}) { Permission=EnumPermType.EmailSend },
				#endregion What is sent

				#region Drafts
				new TrialAction("A new message is saved as a draft",ArrangePatient,x => {
					InMessage(x,NewMessage(x,TrialMail.TAKEN),form => {
						TypeInMessage(form,"textSubject","Not finished");
						Press(form,"butSave_Click");
					});
					SayMessages(x);
				}) { Permission=EnumPermType.EmailSend },
				new TrialAction("A new message with a file is saved as a draft",ArrangePatient,x => {
					EmailMessage emailMessage=NewMessage(x,TrialMail.TAKEN);
					emailMessage.Attachments.Add(NewAttach());
					InMessage(x,emailMessage,form => Press(form,"butSave_Click"));
					SayMessages(x);
				}) { Permission=EnumPermType.EmailSend },
				new TrialAction("A new message is given up",ArrangePatient,x => {
					InMessage(x,NewMessage(x,TrialMail.TAKEN),form => TypeInMessage(form,"textSubject","Not wanted"));
					SayMessages(x);
				}) { Permission=EnumPermType.EmailSend,ChangesNothing="the window is closed with Cancel" },
				new TrialAction("A draft is changed in every field",ArrangeDraft,x => {
					InStored(x,"draft",form => {
						TypeInMessage(form,"textToAddress",TrialMail.TAKEN_TOO);
						TypeInMessage(form,"textCcAddress",TrialMail.TAKEN);
						TypeInMessage(form,"textBccAddress",TrialMail.IN_DOUBT);
						TypeInMessage(form,"textSubject","Another subject");
						TypeInMessage(form,"textBodyText",TEXT_LATER);
						HideIn(GetPreview(form),IN_APPOINTMENT);
						Press(form,"butSave_Click");
					});
					SayStored(x,"draft");
				}) { Permission=EnumPermType.EmailSend },
				new TrialAction("A file is taken off a draft and another one added",x => {
					ArrangePatient(x);
					AddMessage(x,"draft",EmailSentOrReceived.Neither,actionChange:y => {
						y.Attachments.Add(NewAttach());
						y.Attachments.Add(NewAttach("Stays.pdf"));
					});
				},x => {
					EmailMessage emailMessage=EmailMessages.GetOne(x.Keys["draft"]);
					emailMessage.Attachments.RemoveAll(y => y.DisplayedFileName=="Letter.pdf");
					emailMessage.Attachments.Add(NewAttach("New.pdf"));
					InMessage(x,emailMessage,form => Press(form,"butSave_Click"));
					SayStored(x,"draft");
				}) { Permission=EnumPermType.EmailSend },
				new TrialAction("A draft is deleted in its window",ArrangeDraft,x => {
					InStored(x,"draft",form => Press(form,"butDelete_Click"));
					SayStored(x,"draft");
				}) { Permission=EnumPermType.EmailSend,OpenToAnybody=_arrayDeleted },
				new TrialAction("A draft that was sent on another computer meanwhile is saved",ArrangeDraft,x => InStored(x,"draft",form => {
					TypeInMessage(form,"textBodyText",TEXT_LATER);
					//Somebody else's Send, while this window is open.
					DataCore.NonQ("UPDATE emailmessage SET SentOrReceived="+POut.Int((int)EmailSentOrReceived.Sent)+",Subject='Sent on another computer' WHERE EmailMessageNum="+POut.Long(x.Keys["draft"]));
					Press(form,"butSave_Click");
					x.Say("Typed",GetPreview(form).BodyText==TEXT_LATER ? "still there" : GetPreview(form).BodyText);
				})) { Permission=EnumPermType.EmailSend },
				#endregion Drafts

				#region The program closes with a window open
				Closes("a draft",EmailSentOrReceived.Neither,form => {
					TypeInMessage(form,"textSubject","Another subject");
					TypeInMessage(form,"textBodyText",TEXT_LATER);
				}),
				Closes("a received message",EmailSentOrReceived.Read,form => HideIn(GetPreview(form),IN_APPOINTMENT)),
				Closes("a sent message",EmailSentOrReceived.Sent,form => HideIn(GetPreview(form),IN_APPOINTMENT)),
				#endregion The program closes with a window open

				#region Messages that were sent or received
				SavesWhereItIsShown("a received message",EmailSentOrReceived.Read),
				SavesWhereItIsShown("a sent message",EmailSentOrReceived.Sent),
				SavesWhereItIsShown("a message whose sending failed",EmailSentOrReceived.SendFailed),
				new TrialAction("A received message of a patient is hidden with Delete in its window",x => {
					ArrangePatient(x);
					AddMessage(x,"received",EmailSentOrReceived.Read);
				},x => {
					InStored(x,"received",form => Press(form,"butDelete_Click"),isDeleteAllowed:false);
					SayStored(x,"received");
				}) { Permission=EnumPermType.ManageModule },
				new TrialAction("A received message is deleted in its window",x => {
					ArrangePatient(x);
					AddMessage(x,"received",EmailSentOrReceived.Read,actionChange:y => y.Attachments.Add(NewAttach()));
				},x => {
					InStored(x,"received",form => Press(form,"butDelete_Click"));
					SayStored(x,"received");
				}) { Permission=EnumPermType.EmailMessageDelete,OpenToAnybody=_arrayDeleted },
				new TrialAction("An old message is opened, and its place is changed",x => { },x => {
					InStored(x,"emailmessage",form => {
						HideIn(GetPreview(form),IN_APPOINTMENT);
						Press(form,"butSave_Click");
					});
				}) { Permission=EnumPermType.ManageModule,KindsOf="emailmessage" },
				#endregion Messages that were sent or received
			});
			return listActions;
		}

		public static readonly TrialRace[] Races=new[] {
			new TrialRace("Two send one draft",ArrangeDraft,x => InStored(x,"draft",form => Send(form)),x => InStored(x,"draft",form => Send(form)),SayMessages)
				{ Permission=EnumPermType.EmailSend },
			new TrialRace("One changes a draft while another sends it",ArrangeDraft,x => InStored(x,"draft",form => {
				TypeInMessage(form,"textSubject","Changed by the other one");
				Press(form,"butSave_Click");
			}),x => InStored(x,"draft",form => Send(form)),x => {
				SayMessages(x);
				SayStored(x,"draft");
			}) { Permission=EnumPermType.EmailSend },
			new TrialRace("One deletes a draft while another sends it",ArrangeDraft,x => InStored(x,"draft",form => Press(form,"butDelete_Click")),x => InStored(x,"draft",form => Send(form)),x => {
				SayMessages(x);
				SayStored(x,"draft");
			}) { Permission=EnumPermType.EmailSend },
		};

		private static void ArrangeDraft(TrialContext trialContext) {
			ArrangePatient(trialContext);
			AddMessage(trialContext,"draft",EmailSentOrReceived.Neither);
		}

		private static TrialAction Closes(string what,EmailSentOrReceived emailSentOrReceived,Action<Form> actionChange) {
			return new TrialAction("The program closes while "+what+" is open and changed",x => {
				ArrangePatient(x);
				AddMessage(x,"message",emailSentOrReceived,actionChange:y => y.Attachments.Add(NewAttach()));
			},x => {
				InStored(x,"message",form => {
					actionChange(form);
					CodeBase.ODEvent.Fire(CodeBase.ODEventType.EmailSave);//as the main window when it closes
				});
				SayStored(x,"message");
			}) { Permission=EnumPermType.EmailSend };
		}

		private static TrialAction SavesWhereItIsShown(string what,EmailSentOrReceived emailSentOrReceived) {
			return new TrialAction("Where "+what+" is shown is saved in its window",x => {
				ArrangePatient(x);
				AddMessage(x,"message",emailSentOrReceived,actionChange:y => y.Attachments.Add(NewAttach()));
			},x => {
				InStored(x,"message",form => {
					HideIn(GetPreview(form),IN_APPOINTMENT);
					Press(form,"butSave_Click");
				});
				SayStored(x,"message");
			}) { Permission=EnumPermType.ManageModule };
		}

		///<summary>As the lists and the server's own work send. That it fails is said as those callers learn it: by the exception's kind, not its words.</summary>
		private static void SendWithoutWindow(TrialContext trialContext,EmailMessage emailMessage,EmailPurpose emailPurpose) {
			emailMessage.SentOrReceived=EmailSentOrReceived.Sent;
			try {
				EmailMessages.SendEmail(emailMessage,GetSender(),emailPurpose);
				trialContext.Say("Sent",emailMessage.SentOrReceived);
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {
				trialContext.Say("Refused by the API",ex.Message);
			}
			catch(Exception ex) when(emailMessage.SentOrReceived==EmailSentOrReceived.SendFailed) {
				trialContext.Say("Failed",emailMessage.SentOrReceived+(ex.Message=="" ? ", without a reason" : ""));
			}
		}
	}
}
