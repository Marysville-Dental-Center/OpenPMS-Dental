// CLAIM-ENCLOSURES-2 (docs/specs/claim-enclosures.md, "Attachments set to Mail for a payer that takes them electronically"; owner, 2026-12-16:
// "Yes, warn at send"). For claims whose clearinghouse is the OpenPMS API: a claim with something attached whose attachments are set to By Mail,
// to a payer whose electronic channel takes attachments with claims, gets a warning in Send Claims' Warnings column, and Send asks before it
// sends such claims, naming each one, so staff can mark them Electronically first. Whether the payer takes them is the API's payer list
// (listClearinghousePayers): its Electronic channel carries Claims837 and Attachments, is not Down or Disabled, and its attachment limits do not
// say Supported false. A payer the API does not know, or an API that cannot be reached, gives no warning (the reason is logged, IDs only).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;

namespace OpenPmsDentalBusiness.Eclaims {
	public static class OpenPmsApiMailedAttachments {
		///<summary>The specification's transaction kinds (ClearinghouseTransactionKind) the check reads.</summary>
		public const string TransactionClaims="Claims837";
		public const string TransactionAttachments="Attachments";
		///<summary>The channel states in which nothing can be sent (ClearinghousePayerChannel.State).</summary>
		private static readonly string[] _arrayStatesUnusable={ "Down","Disabled" };
		///<summary>The Warnings column's text.</summary>
		public const string TextWarning="Attachments set to Mail, but the payer takes them electronically";

		///<summary>True when the payer's Electronic channel takes attachments with claims now: it carries Claims837 and Attachments, is not Down or
		///Disabled, and its attachment limits do not say Supported false.</summary>
		public static bool TakesAttachmentsElectronically(ClearinghousePayer? clearinghousePayer) {
			if(clearinghousePayer?.Channels==null) {
				return false;
			}
			return clearinghousePayer.Channels.Any(x => x!=null
				&& string.Equals(x.Channel,ClearinghouseApiClient.ChannelElectronic,StringComparison.Ordinal)
				&& !_arrayStatesUnusable.Contains(x.State,StringComparer.Ordinal)
				&& x.Transactions!=null
				&& x.Transactions.Contains(TransactionClaims,StringComparer.Ordinal)
				&& x.Transactions.Contains(TransactionAttachments,StringComparer.Ordinal)
				&& x.AttachmentLimits?.Supported!=false);
		}

		///<summary>The claims whose attachments are set to By Mail although their payer takes them electronically. funcListPayers is called once, and
		///only when a claim has its attachments set to By Mail. Empty when the API cannot be reached.</summary>
		public static HashSet<long> GetClaimNumsByMailToElectronic(IEnumerable<OpenPmsApiAttachmentRequirements.ClaimToCheck> listClaims,
			Func<List<ClearinghousePayer>> funcListPayers)
		{
			HashSet<long> hashSetClaimNums=new HashSet<long>();
			List<OpenPmsApiAttachmentRequirements.ClaimToCheck> listByMail=listClaims.Where(x => x.IsAttachmentsByMail).ToList();
			if(listByMail.Count==0) {
				return hashSetClaimNums;
			}
			List<ClearinghousePayer> listPayers;
			try {
				listPayers=funcListPayers();
			}
			catch(ClearinghouseApiNotServedException) {
				ApiLog.Write("CLAIM-ENCLOSURES-2: the API does not serve its payers; Send Claims gives no By Mail warnings.");
				return hashSetClaimNums;
			}
			catch(ApiException ex) {
				ApiLog.Write("CLAIM-ENCLOSURES-2: the payers could not be read; Send Claims gives no By Mail warnings. "+ex.ToLogLine());
				return hashSetClaimNums;
			}
			foreach(OpenPmsApiAttachmentRequirements.ClaimToCheck claimToCheck in listByMail) {
				ClearinghousePayer? clearinghousePayer=OpenPmsApiAttachmentRequirements.FindPayer(listPayers,claimToCheck.CarrierNum,claimToCheck.ElectId);
				if(TakesAttachmentsElectronically(clearinghousePayer)) {
					hashSetClaimNums.Add(claimToCheck.ClaimNum);
				}
			}
			return hashSetClaimNums;
		}

		///<summary>The question Send asks before it sends such claims, one line per claim (listClaimLines: the patient and the date of service, as the
		///Send Claims list shows them). Yes sends them as they are.</summary>
		public static string GetQuestion(IList<string> listClaimLines) {
			const int maxLines=15;
			string lines=string.Join("\r\n",listClaimLines.Take(maxLines));
			if(listClaimLines.Count>maxLines) {
				lines+="\r\n"+Lans.g("OpenPmsApiMailedAttachments","and")+" "+(listClaimLines.Count-maxLines)+" "+Lans.g("OpenPmsApiMailedAttachments","more");
			}
			return Lans.g("OpenPmsApiMailedAttachments","These claims have their attachments set to By Mail, but the payer takes them electronically:")
				+"\r\n\r\n"+lines+"\r\n\r\n"
				+Lans.g("OpenPmsApiMailedAttachments","To send the images with the claim, choose No, open each claim and set its attachments to Electronically.")
				+"\r\n"+Lans.g("OpenPmsApiMailedAttachments","Send them by mail anyway?");
		}
	}
}
