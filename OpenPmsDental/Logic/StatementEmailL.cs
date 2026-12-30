// READS-BILLING (docs/port-notes/READS-BILLING.md): the e-mail of a statement that the OpenPMS API drew and filed: its document and its text come from there. The Statement window and the Account's
// E-mail Statement share it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Globalization;
using System.IO;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.StatementsArea;
using EmailAttach=OpenPmsDentalBusiness.EmailAttach;
using EmailMessage=OpenPmsDentalBusiness.EmailMessage;
using Patient=OpenPmsDentalBusiness.Patient;

namespace OpenPmsDental {
	public static class StatementEmailL {
		///<summary>The e-mail with the statement attached, not sent and not saved. patient: of the statement. Null, having said why, when there is no answer or it was cancelled.</summary>
		public static EmailMessage? Make(Form? owner,long statementNum,Patient patient,bool isExcludeTransfers) {
			EmailMessage? emailMessage=null;
			byte[]? pdf=null;
			bool isRead=ApiListWindow.TryRead(owner,() => {
				pdf=ApiStatements.GetPdf(statementNum,isFresh:false,isIncludePatientLastName:false,isExcludeTransfers:isExcludeTransfers);
				emailMessage=BillingReads.GetEmail(statementNum,isExcludeTransfers);
			},Lan.g("FormStatementOptions","Getting the statement..."));
			if(!isRead || pdf==null || emailMessage==null) {
				return null;
			}
			string fileName=DateTime.Now.ToString("yyyyMMdd",CultureInfo.InvariantCulture)+"_"+Guid.NewGuid().ToString("N")+".pdf";
			if(!EmailAttachL.TryGetAttachPath(out string attachPath) || !StoreAttachment(attachPath,fileName,pdf)) {
				return null;
			}
			emailMessage.Attachments.Add(new EmailAttach { DisplayedFileName=Statements.GetEmailPdfDisplayName(patient),ActualFileName=fileName });
			return emailMessage;
		}

		///<summary>Puts a file into the folder of attachments. False when the upload was cancelled.</summary>
		public static bool StoreAttachment(string attachPath,string fileName,byte[] arrayBytes) {
			if(!OpenPmsDentalBusiness.FileIO.FileAtoZ.IsInCloud(attachPath)) {
				File.WriteAllBytes(ODFileUtils.CombinePaths(attachPath,fileName),arrayBytes);
				return true;
			}
			ProgressWin progressWin=new ProgressWin();
			progressWin.StartingMessage="Uploading patient email...";
			progressWin.ActionMain=() => CloudStorage.Upload(attachPath,fileName,arrayBytes);
			progressWin.ShowDialog();
			return !progressWin.IsCancelled;
		}
	}
}
