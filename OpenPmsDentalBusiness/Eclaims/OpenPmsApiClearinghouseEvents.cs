// API-EVENTS (docs/specs/clearinghouse-followups.md, section 7): the clearinghouse's part of the OpenPMS API's event stream. The API imports the reports of its clearinghouse itself, so the program fetches none on an event.
// Claims to Send and Clearinghouse Payers read again on their events, quietly: a failure is logged and the window keeps what it shows (its Refresh
// says why). Kept out of the windows so it is testable without one; the log gets types and numbers only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;

namespace OpenPmsDentalBusiness.Eclaims {
	public static class OpenPmsApiClearinghouseEvents {
		public const string PatternDeliveries="clearinghouse.delivery.*";
		public const string PatternMailings="clearinghouse.mailing.*";
		public const string TypePayerUpdated="clearinghouse.payer.updated";

		///<summary>Claims to Send's Held or Failed read again: null when the API failed (logged).</summary>
		public static List<HeldClaimRow>? ReadHeldRows(ClearinghouseApiClient clearinghouseApiClient,bool isFailed,ClaimsToSendClinics claimsToSendClinics,
			Func<List<long>,Dictionary<long,string>> funcPatientNames,Func<List<long>,Dictionary<long,ClaimToSendInfo>> funcClaims)
		{
			try {
				return OpenPmsApiClaimsToSend.ReadHeldRows(clearinghouseApiClient,isFailed,claimsToSendClinics,funcPatientNames,funcClaims).ListRows;
			}
			catch(Exception ex) when(ex is ApiException || ex is ClearinghouseApiNotServedException) {
				ApiLog.Write("API-EVENTS: Claims to Send could not read the deliveries again: "+ex.GetType().Name);
				return null;
			}
		}

		///<summary>Claims to Send's To mail read again: null when the API failed (logged).</summary>
		public static List<MailingRow>? ReadMailingRows(ClearinghouseApiClient clearinghouseApiClient,long? clinicNum,ClaimsToSendClinics claimsToSendClinics,
			Func<List<long>,Dictionary<long,string>> funcPatientNames,Func<List<long>,Dictionary<long,ClaimToSendInfo>> funcClaims)
		{
			try {
				return OpenPmsApiClaimsToSend.ReadMailingRows(clearinghouseApiClient,clinicNum,claimsToSendClinics,funcPatientNames,funcClaims).ListRows;
			}
			catch(Exception ex) when(ex is ApiException || ex is ClearinghouseApiNotServedException) {
				ApiLog.Write("API-EVENTS: Claims to Send could not read the mailings again: "+ex.GetType().Name);
				return null;
			}
		}

		///<summary>Clearinghouse Payers read again: null when the API failed (logged).</summary>
		public static List<ClearinghousePayerRow>? ReadPayerRows(ClearinghouseApiClient clearinghouseApiClient,Func<long,string> funcCarrierName) {
			return ReadPayerRows(clearinghouseApiClient,funcCarrierName,null);
		}

		///<summary>Clearinghouse Payers read again with the window's search (PAYERS-ONE; q null: every payer): null when the API failed (logged).
		///</summary>
		public static List<ClearinghousePayerRow>? ReadPayerRows(ClearinghouseApiClient clearinghouseApiClient,Func<long,string> funcCarrierName,string? q) {
			List<ClearinghousePayer> listPayers;
			try {
				listPayers=clearinghouseApiClient.ListPayers(q,null);
			}
			catch(Exception ex) when(ex is ApiException || ex is ClearinghouseApiNotServedException) {
				ApiLog.Write("API-EVENTS: Clearinghouse Payers could not read the payers again: "+ex.GetType().Name);
				return null;
			}
			return OpenPmsApiClaimsToSend.GetPayerRows(listPayers,funcCarrierName);
		}

		///<summary>The rows to select again after a read: those whose key was selected before, by position in the new rows.</summary>
		public static List<int> GetIndicesToSelect<T>(List<T> listRows,ICollection<long> listKeysSelected,Func<T,long> funcKey) {
			List<int> listIndices=new List<int>();
			for(int i=0;i<listRows.Count;i++) {
				if(listKeysSelected.Contains(funcKey(listRows[i]))) {
					listIndices.Add(i);
				}
			}
			return listIndices;
		}
	}
}
