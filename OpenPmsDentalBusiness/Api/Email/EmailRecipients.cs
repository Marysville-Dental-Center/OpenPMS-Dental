// OS-EMAIL (docs/specs/od-service-jobs-api.md, section 6; the owner's answer of 2026-12-12, "Yes, honour them (Recommended)"): the purpose of an
// e-mail, the refusals of a send the windows answer, and the check the Recall List and Confirmation List make before they send (checkEmailRecipients),
// with the skipped patients' reasons in words. Kept out of the windows so it is testable without one.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Email;

namespace OpenPmsDentalBusiness {
	///<summary>Why an e-mail is sent, which decides the OpenPMS API's rule for it (the specification's EmailPurpose). Bulk e-mail to patients (Recall,
	///Confirmation, Reminder, General) honours unsubscribes, the chart's e-mail opt-outs and the contact preference; Individual, Statement and
	///PaymentFailure only need a valid address (the owner, 2026-12-12: statements and payment-failure e-mails cannot be opted out of).</summary>
	public enum EmailPurpose {
		///<summary>A person writing to one patient or address, a reply, a receipt, a form, a referral letter: the default.</summary>
		Individual,
		///<summary>The Recall List's e-mails.</summary>
		Recall,
		///<summary>The Confirmation List's e-mails.</summary>
		Confirmation,
		///<summary>Appointment reminders (the API's workflow sends them).</summary>
		Reminder,
		///<summary>Other e-mail to patients in bulk.</summary>
		General,
		///<summary>A patient's account statement.</summary>
		Statement,
		///<summary>The recurring charges' failure e-mail.</summary>
		PaymentFailure,
	}
}

namespace OpenPmsDentalBusiness.Api.Email {
	///<summary>The message may have been sent, to some or all of its recipients: the end of the sending isn't known, or one recipient was refused after
	///another was taken. It is recorded as SendFailed with IsSendInDoubt.</summary>
	public sealed class EmailSendInDoubtException:ApplicationException {
		public EmailSendInDoubtException()
			:base(Lans.g("EmailMessages","This message may have been sent, to some or all of its recipients.")+"\r\n"
				+Lans.g("EmailMessages","Ask them whether it arrived before you send it again."))
		{
		}
	}

	///<summary>A send the OpenPMS API refused for a reason a window answers: the address is not ready (no password or sign-in it can use: Edit Email
	///Address's sign-in), or the patient is skipped for the purpose (unsubscribed or opted out, do not contact, or the opt-out list could not be
	///read). Nothing was sent or recorded.</summary>
	public sealed class EmailSendRefusedException:ApiException {
		public long EmailAddressNum { get; }
		public long PatNum { get; }

		public EmailSendRefusedException(ApiException apiException,long emailAddressNum,long patNum)
			:base(apiException.OperationId,apiException.Status,apiException.Code,apiException.RequestId,GetMessage(apiException),
				apiException.RetryAfterSeconds,apiException)
		{
			EmailAddressNum=emailAddressNum;
			PatNum=patNum;
		}

		///<summary>The address has no password or sign-in the API can use (409 address_not_ready).</summary>
		public bool IsAddressNotReady {
			get {
				return Code==EmailApiClient.CodeAddressNotReady;
			}
		}

		///<summary>Bulk e-mail is held until the practice sets its unsubscribe page (409 unsubscribe_page_not_set): nothing of the list can go.
		///</summary>
		public bool IsUnsubscribePageNotSet {
			get {
				return Code==EmailApiClient.CodeUnsubscribePageNotSet;
			}
		}

		///<summary>The patient is skipped for the purpose; Reason is the check's reason (EmailRecipients.Reason...).</summary>
		public bool IsRecipientSkipped {
			get {
				return Code==EmailApiClient.CodeOptedOut || Code==EmailApiClient.CodeDoNotContact || Code==EmailApiClient.CodeConsentUnknown;
			}
		}

		public string Reason {
			get {
				return EmailRecipients.GetReasonForCode(Code);
			}
		}

		public static bool IsRefusal(ApiException apiException) {
			return (apiException.Status==409 && (apiException.Code==EmailApiClient.CodeAddressNotReady || apiException.Code==EmailApiClient.CodeOptedOut
				|| apiException.Code==EmailApiClient.CodeDoNotContact || apiException.Code==EmailApiClient.CodeUnsubscribePageNotSet))
				|| (apiException.Status==503 && apiException.Code==EmailApiClient.CodeConsentUnknown);
		}

		private static string GetMessage(ApiException apiException) {
			if(apiException.Code==EmailApiClient.CodeAddressNotReady) {
				return Lans.g("EmailMessages","This e-mail address has no password or sign-in the OpenPMS API can use. Open Edit Email Address to type the "
					+"password or sign in again.");
			}
			if(apiException.Code==EmailApiClient.CodeUnsubscribePageNotSet) {
				return EmailRecipients.GetUnsubscribePageNotSetText();
			}
			return EmailRecipients.GetReasonText(EmailRecipients.GetReasonForCode(apiException.Code));
		}
	}

	///<summary>One patient a list window is about to e-mail: the patient, the address it would go to (the guarantor's for a family), and the name the
	///window shows.</summary>
	public sealed class EmailRecipient {
		public long PatNum;
		public string Address="";
		public string Name="";
	}

	///<summary>A patient the API skips for the purpose, and why (EmailRecipients.Reason...).</summary>
	public sealed class EmailRecipientSkipped {
		public long PatNum;
		public string Address="";
		public string Name="";
		public string Reason="";
	}

	///<summary>The list windows' check before they send (checkEmailRecipients), and the reasons in words.</summary>
	public static class EmailRecipients {
		public const string ReasonOptedOut="OptedOut";
		public const string ReasonDoNotContact="DoNotContact";
		public const string ReasonNoAddress="NoAddress";
		public const string ReasonInvalidAddress="InvalidAddress";
		///<summary>The opt-out list could not be read (503 consent_unknown): the API sends nothing then.</summary>
		public const string ReasonConsentUnknown="ConsentUnknown";

		///<summary>The patients of listRecipients the API would skip for the purpose, in their order, at most EmailApiClient.RecipientsMax per call.
		///Reads only; nothing is sent or recorded.</summary>
		public static List<EmailRecipientSkipped> Check(EmailApiClient emailApiClient,EmailPurpose emailPurpose,List<EmailRecipient> listRecipients) {
			List<EmailRecipientSkipped> listSkipped=new List<EmailRecipientSkipped>();
			for(int start=0;start<listRecipients.Count;start+=EmailApiClient.RecipientsMax) {
				List<EmailRecipient> listChunk=listRecipients.Skip(start).Take(EmailApiClient.RecipientsMax).ToList();
				List<CheckEmailRecipientsRequestRecipientsItem> listItems=listChunk.Select(x => new CheckEmailRecipientsRequestRecipientsItem {
					PatNum=x.PatNum,
					Address=string.IsNullOrWhiteSpace(x.Address) ? null : x.Address.Trim(),
				}).ToList();
				List<EmailRecipientCheckItemsItem> listAnswers=emailApiClient.CheckRecipients(emailPurpose.ToString(),listItems);
				listSkipped.AddRange(Match(listChunk,listAnswers));
			}
			return listSkipped;
		}

		///<summary>The list windows' check before they send: the patients the OpenPMS API would skip for the purpose. None without the e-mail area
		///routed (the tests' direct mode, where nothing is checked). Throws ApiException (no API, or it refused the check: the window shows it and
		///sends nothing).</summary>
		public static List<EmailRecipientSkipped> CheckBeforeSend(EmailPurpose emailPurpose,List<EmailRecipient> listRecipients) {
			if(listRecipients.Count==0 || !ApiRouting.IsRouted(ApiArea.Email)) {
				return new List<EmailRecipientSkipped>();
			}
			return Check(ApiEmail.GetClient(),emailPurpose,listRecipients);
		}

		///<summary>True when listSkipped holds the patient at the address (ignoring case and spaces around it).</summary>
		public static bool IsSkipped(List<EmailRecipientSkipped> listSkipped,long patNum,string address) {
			return listSkipped.Any(x => x.PatNum==patNum && string.Equals(x.Address.Trim(),(address??"").Trim(),StringComparison.OrdinalIgnoreCase));
		}

		///<summary>A send refused for the patient (opted_out, do_not_contact, consent_unknown), for the window's list of skipped patients.</summary>
		public static EmailRecipientSkipped FromRefusal(EmailSendRefusedException emailSendRefusedException,string address,string name) {
			return new EmailRecipientSkipped { PatNum=emailSendRefusedException.PatNum,Address=address??"",Name=name??"",
				Reason=emailSendRefusedException.Reason };
		}

		///<summary>The skipped ones of a chunk: each answer matched to its recipient by patient and address (ignoring case), else by patient, else by
		///its place in the list.</summary>
		public static List<EmailRecipientSkipped> Match(List<EmailRecipient> listChunk,List<EmailRecipientCheckItemsItem> listAnswers) {
			List<EmailRecipientSkipped> listSkipped=new List<EmailRecipientSkipped>();
			List<EmailRecipient> listUnmatched=new List<EmailRecipient>(listChunk);
			for(int i=0;i<listAnswers.Count;i++) {
				EmailRecipientCheckItemsItem answer=listAnswers[i];
				EmailRecipient? recipient=listUnmatched.FirstOrDefault(x => x.PatNum==answer.PatNum
					&& string.Equals(x.Address.Trim(),(answer.Address??"").Trim(),StringComparison.OrdinalIgnoreCase));
				if(recipient==null) {
					recipient=listUnmatched.FirstOrDefault(x => x.PatNum==answer.PatNum);
				}
				if(recipient==null && i<listChunk.Count && listUnmatched.Contains(listChunk[i])) {
					recipient=listChunk[i];
				}
				if(recipient==null) {
					continue;
				}
				listUnmatched.Remove(recipient);
				if(answer.Allowed) {
					continue;
				}
				listSkipped.Add(new EmailRecipientSkipped { PatNum=recipient.PatNum,Address=recipient.Address,Name=recipient.Name,Reason=answer.Reason });
			}
			return listSkipped;
		}

		///<summary>The reason of a refused send's code: opted_out is OptedOut, do_not_contact DoNotContact, consent_unknown ConsentUnknown.</summary>
		public static string GetReasonForCode(string code) {
			switch(code) {
				case EmailApiClient.CodeOptedOut:
					return ReasonOptedOut;
				case EmailApiClient.CodeDoNotContact:
					return ReasonDoNotContact;
				case EmailApiClient.CodeConsentUnknown:
					return ReasonConsentUnknown;
				default:
					return code;
			}
		}

		///<summary>Why a list window sends nothing while the practice's unsubscribe page is not set (409 unsubscribe_page_not_set).</summary>
		public static string GetUnsubscribePageNotSetText() {
			return Lans.g("EmailRecipients","No recall or confirmation e-mail is sent until the practice sets its unsubscribe page, which every such e-mail "
				+"links to. Set it in Setup > CRM, communication settings, Email > Unsubscribe page (Setup permission).");
		}

		///<summary>The reason in words, for the list of skipped patients.</summary>
		public static string GetReasonText(string reason) {
			switch(reason) {
				case ReasonOptedOut:
					return Lans.g("EmailRecipients","unsubscribed, or opted out of e-mail in the chart");
				case ReasonDoNotContact:
					return Lans.g("EmailRecipients","the contact preference is Do Not Contact");
				case ReasonNoAddress:
					return Lans.g("EmailRecipients","no e-mail address");
				case ReasonInvalidAddress:
					return Lans.g("EmailRecipients","the e-mail address is not valid");
				case ReasonConsentUnknown:
					return Lans.g("EmailRecipients","the OpenPMS API could not read the unsubscribe list, so nothing was sent");
				default:
					return Lans.g("EmailRecipients","skipped by the OpenPMS API")+" ("+reason+")";
			}
		}

		///<summary>Patients Not E-mailed's line above its list: before sending (the others are asked about next), every selected patient skipped
		///(nothing sent), or refused while sending.</summary>
		public static string GetSkippedIntro(EmailSkippedWhen emailSkippedWhen,int countSkipped) {
			switch(emailSkippedWhen) {
				case EmailSkippedWhen.AllSkipped:
					return Lans.g("EmailRecipients","No e-mail is sent: every selected patient is skipped")+" ("+countSkipped+").";
				case EmailSkippedWhen.WhileSending:
					return Lans.g("EmailRecipients","These patients were not e-mailed: the OpenPMS API refused them while sending")+" ("+countSkipped+").";
				default:
					return Lans.g("EmailRecipients","These selected patients are not e-mailed")+" ("+countSkipped+"). "
						+Lans.g("EmailRecipients","The others are e-mailed after you close this window and confirm.");
			}
		}

		///<summary>A skipped patient's row: the name (else Patient and the number), the reason as a sentence, and the list it was sent from.</summary>
		public static string[] GetSkippedCells(EmailRecipientSkipped skipped,string listName) {
			string name=skipped.Name!="" ? skipped.Name : Lans.g("EmailRecipients","Patient")+" "+skipped.PatNum;
			string reason=GetReasonText(skipped.Reason);
			if(reason!="") {
				reason=char.ToUpperInvariant(reason[0])+reason.Substring(1)+".";
			}
			return new[] { name,reason,listName };
		}

		///<summary>What Copy puts on the clipboard: the headings and one tab-separated line per patient, ready to paste into a spreadsheet.</summary>
		public static string GetSkippedCopyText(List<EmailRecipientSkipped> listSkipped,string listName) {
			List<string> listLines=new List<string> { Lans.g("EmailRecipients","Patient")+"\t"+Lans.g("EmailRecipients","Reason")+"\t"
				+Lans.g("EmailRecipients","List") };
			foreach(EmailRecipientSkipped skipped in listSkipped) {
				listLines.Add(string.Join("\t",GetSkippedCells(skipped,listName)));
			}
			return string.Join("\r\n",listLines);
		}
	}

	///<summary>When Patients Not E-mailed is shown (EmailRecipients.GetSkippedIntro).</summary>
	public enum EmailSkippedWhen {
		///<summary>Before sending: the others are e-mailed next.</summary>
		BeforeSending,
		///<summary>Every selected patient is skipped: nothing is sent.</summary>
		AllSkipped,
		///<summary>Refused while sending (opted out or do not contact meanwhile).</summary>
		WhileSending,
	}
}
