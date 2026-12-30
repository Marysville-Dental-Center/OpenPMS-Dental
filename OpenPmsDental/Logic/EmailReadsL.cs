// READS-TASKS, piece B8 (docs/port-notes/READS-RECALLS.md, section 7): what a click on an e-mail or a template reads, from the OpenPMS API or from the database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Email;

namespace OpenPmsDental {
	public static class EmailReadsL {
		///<summary>Tests only: takes the text instead of the message box.</summary>
		public static Action<string>? ActionShowOverride;

		///<summary>For Edit Email Message, from the Chart and the Account. Null, having said why, when somebody deleted the message meanwhile, or the OpenPMS API doesn't answer.</summary>
		public static EmailMessage? GetOne(Form? owner,long emailMessageNum) {
			EmailMessage? emailMessage=null;
			if(!TryRead(owner,() => emailMessage=EmailMessages.GetOne(emailMessageNum))) {
				return null;
			}
			if(emailMessage==null) {
				string text=Lan.g("FormEmailMessageEdit","This e-mail has been deleted by another user.");
				if(ActionShowOverride!=null) {
					ActionShowOverride(text);
				}
				else {
					MsgBox.Show(text);
				}
			}
			return emailMessage;
		}

		///<summary>Null, having said why, when the OpenPMS API doesn't answer: a template must not look as if it had no attachments.</summary>
		public static List<EmailAttach>? GetAttachesOfTemplate(Form? owner,long emailTemplateNum) {
			List<EmailAttach>? listEmailAttaches=null;
			return TryRead(owner,() => listEmailAttaches=EmailAttaches.GetForTemplate(emailTemplateNum)) ? listEmailAttaches : null;
		}

		///<summary>False, having said why, when the OpenPMS API doesn't answer or refuses. action: nothing that belongs to a window, since it runs under the progress window.</summary>
		public static bool TryRead(Form? owner,Action action) {
			if(MessageReads.IsOn() && owner!=null) {
				return ApiListWindow.TryRead(owner,action);
			}
			action();
			return true;
		}
	}
}
