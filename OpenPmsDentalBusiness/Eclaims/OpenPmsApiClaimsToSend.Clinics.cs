// Claims to Send with clinics (docs/specs/held-claims.md, section 2): the window shows the claims of the clinics that Insurance Claims offers the
// user. The claim's clinic and its carrier come from one read of the practice database for all rows; what is not shown is not read any further (no
// names). Kept out of the window so it is testable without one.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;

namespace OpenPmsDentalBusiness.Eclaims {
	///<summary>The clinics whose claims Claims to Send shows a user, as Insurance Claims has them: every claim with clinics off or for a user who is not limited to
	///certain clinics; else the claims of the user's own clinics, without the hidden ones, and those without a clinic, which everybody sees (owner, 2026-12-27). One that is
	///no longer there is in no clinic.
	///</summary>
	public sealed class ClaimsToSendClinics {
		public static readonly ClaimsToSendClinics All=new ClaimsToSendClinics(null);
		private readonly HashSet<long>? _hashSetClinicNums;

		///<summary>listClinicNums: the user's clinics; null for every claim.</summary>
		public ClaimsToSendClinics(IEnumerable<long>? listClinicNums) {
			_hashSetClinicNums=listClinicNums?.Where(x => x>0).ToHashSet();
		}

		public static ClaimsToSendClinics ForUser(Userod userod) {
			if(!PrefC.HasClinicsEnabled || !userod.ClinicIsRestricted) {
				return All;
			}
			return new ClaimsToSendClinics(Clinics.GetForUserod(userod).Select(x => x.ClinicNum));
		}

		public bool IsAll => _hashSetClinicNums==null;

		///<summary>clinicNum: the claim's clinic, 0 for none; null when the claim is no longer there.</summary>
		public bool IsShown(long? clinicNum) {
			return _hashSetClinicNums==null || clinicNum==0 || (clinicNum!=null && _hashSetClinicNums.Contains(clinicNum.Value));
		}
	}

	///<summary>What a row of Claims to Send needs of its claim in the practice database.</summary>
	public sealed class ClaimToSendInfo {
		public long ClinicNum;
		public string CarrierName="";
	}

	///<summary>The rows Claims to Send shows, and the numbers (deliveries, mailings) of those it read and does not show this user.</summary>
	public sealed class ClaimsToSendRows<T> {
		public List<T> ListRows=new List<T>();
		public HashSet<long> HashSetNumsNotShown=new HashSet<long>();
	}

	public static partial class OpenPmsApiClaimsToSend {
		///<summary>Instead of an empty list, when an alert names a claim that this user is not shown: of another clinic.</summary>
		public const string MessageOtherClinic="This claim isn't in any of the clinics that you work in, so it isn't shown here.";

		///<summary>Held's or Failed's rows from the API, with the payers' fax channels and, in Failed, Sent again. Off the UI thread. Throws ApiException and
		///ClearinghouseApiNotServedException when the deliveries can't be read; without the payers no claim offers fax.</summary>
		public static ClaimsToSendRows<HeldClaimRow> ReadHeldRows(ClearinghouseApiClient clearinghouseApiClient,bool isFailed,ClaimsToSendClinics claimsToSendClinics,
			Func<List<long>,Dictionary<long,string>> funcPatientNames,Func<List<long>,Dictionary<long,ClaimToSendInfo>> funcClaims)
		{
			List<ClearinghouseDelivery> listDeliveries=clearinghouseApiClient.ListDeliveries(isFailed ? ClearinghouseApiClient.StateFailed : ClearinghouseApiClient.StateHeld);
			ClaimsToSendRows<HeldClaimRow> claimsToSendRows=GetRows(listDeliveries,claimsToSendClinics,funcPatientNames,funcClaims);
			if(claimsToSendRows.ListRows.Count==0) {
				return claimsToSendRows;
			}
			List<ClearinghousePayer>? listPayers=null;
			try {
				listPayers=clearinghouseApiClient.ListPayers();//which payers take faxes now: Send by Fax, Retry by Fax (CH-RETRY)
			}
			catch(Exception ex) when(ex is ApiException || ex is ClearinghouseApiNotServedException) {
				ApiLog.Write("HELD-FAX: the payers could not be read; no claim offers fax: "+ex.GetType().Name);
			}
			SetFax(claimsToSendRows.ListRows,listPayers);
			if(isFailed) {
				OpenPmsApiClaimDelivery.ReadSentAgain(clearinghouseApiClient,claimsToSendRows.ListRows);//CH-DELIVERY: a claim sent again since
			}
			return claimsToSendRows;
		}

		///<summary>To mail's rows from the API (clinicNum: the clinic Insurance Claims shows, null for all). Off the UI thread. Throws ApiException and
		///ClearinghouseApiNotServedException.</summary>
		public static ClaimsToSendRows<MailingRow> ReadMailingRows(ClearinghouseApiClient clearinghouseApiClient,long? clinicNum,ClaimsToSendClinics claimsToSendClinics,
			Func<List<long>,Dictionary<long,string>> funcPatientNames,Func<List<long>,Dictionary<long,ClaimToSendInfo>> funcClaims)
		{
			return GetMailingRows(clearinghouseApiClient.ListMailings(clinicNum),claimsToSendClinics,funcPatientNames,funcClaims);
		}

		///<summary>The deliveries' rows (GetRows) of the clinics shown.</summary>
		public static ClaimsToSendRows<HeldClaimRow> GetRows(List<ClearinghouseDelivery> listDeliveries,ClaimsToSendClinics claimsToSendClinics,
			Func<List<long>,Dictionary<long,string>> funcPatientNames,Func<List<long>,Dictionary<long,ClaimToSendInfo>> funcClaims)
		{
			ClaimsToSendRows<HeldClaimRow> claimsToSendRows=new ClaimsToSendRows<HeldClaimRow>();
			Dictionary<long,ClaimToSendInfo> dictClaims=ReadClaims(listDeliveries.Select(x => x.ClaimNum),funcClaims);
			List<ClearinghouseDelivery> listShown=GetShown(listDeliveries,claimsToSendClinics,x => x.ClaimNum,x => x.DeliveryNum,dictClaims,claimsToSendRows.HashSetNumsNotShown);
			claimsToSendRows.ListRows=GetRows(listShown,funcPatientNames,x => GetCarrierNames(dictClaims));
			return claimsToSendRows;
		}

		///<summary>The mailings' rows (GetMailingRows) of the clinics shown. The clinic is the claim's own now: the mailing has the one it was made with.</summary>
		public static ClaimsToSendRows<MailingRow> GetMailingRows(List<ClearinghouseMailing> listMailings,ClaimsToSendClinics claimsToSendClinics,
			Func<List<long>,Dictionary<long,string>> funcPatientNames,Func<List<long>,Dictionary<long,ClaimToSendInfo>> funcClaims)
		{
			ClaimsToSendRows<MailingRow> claimsToSendRows=new ClaimsToSendRows<MailingRow>();
			Dictionary<long,ClaimToSendInfo> dictClaims=ReadClaims(listMailings.Select(x => x.ClaimNum),funcClaims);
			List<ClearinghouseMailing> listShown=GetShown(listMailings,claimsToSendClinics,x => x.ClaimNum,x => x.MailingNum,dictClaims,claimsToSendRows.HashSetNumsNotShown);
			claimsToSendRows.ListRows=GetMailingRows(listShown,funcPatientNames,x => GetCarrierNames(dictClaims));
			return claimsToSendRows;
		}

		///<summary>Waiting for Seat's items of the clinics shown. The API gives the claim's clinic; only claims it gives none for are read here.</summary>
		public static List<ClaimSeatHoldListItem> GetSeatHoldsShown(List<ClaimSeatHoldListItem> listItems,ClaimsToSendClinics claimsToSendClinics,
			Func<List<long>,Dictionary<long,ClaimToSendInfo>> funcClaims)
		{
			if(claimsToSendClinics.IsAll) {
				return listItems;
			}
			Dictionary<long,ClaimToSendInfo> dictClaims=ReadClaims(listItems.Where(x => x.ClinicNum==null).Select(x => (long?)x.ClaimNum),funcClaims);
			return listItems.FindAll(x => claimsToSendClinics.IsShown(x.ClinicNum??GetClinicNum(dictClaims,x.ClaimNum)));
		}

		private static List<T> GetShown<T>(List<T> listItems,ClaimsToSendClinics claimsToSendClinics,Func<T,long?> funcClaimNum,Func<T,long> funcNum,
			Dictionary<long,ClaimToSendInfo> dictClaims,HashSet<long> hashSetNumsNotShown)
		{
			List<T> listShown=new List<T>();
			foreach(T item in listItems) {
				if(claimsToSendClinics.IsShown(GetClinicNum(dictClaims,funcClaimNum(item)??0))) {
					listShown.Add(item);
				}
				else {
					hashSetNumsNotShown.Add(funcNum(item));
				}
			}
			return listShown;
		}

		private static long? GetClinicNum(Dictionary<long,ClaimToSendInfo> dictClaims,long claimNum) {
			return dictClaims.TryGetValue(claimNum,out ClaimToSendInfo? claimToSendInfo) ? claimToSendInfo.ClinicNum : (long?)null;
		}

		private static Dictionary<long,string> GetCarrierNames(Dictionary<long,ClaimToSendInfo> dictClaims) {
			return dictClaims.ToDictionary(x => x.Key,x => x.Value.CarrierName);
		}

		private static Dictionary<long,ClaimToSendInfo> ReadClaims(IEnumerable<long?> claimNums,Func<List<long>,Dictionary<long,ClaimToSendInfo>> funcClaims) {
			List<long> listClaimNums=claimNums.Where(x => x>0).Select(x => x!.Value).Distinct().ToList();
			return listClaimNums.Count==0 ? new Dictionary<long,ClaimToSendInfo>() : funcClaims(listClaimNums);
		}
	}
}
