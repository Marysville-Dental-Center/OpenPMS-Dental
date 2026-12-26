// PAYERS-ONE (docs/specs/consistency-fixes.md, section 5): one payer list, Clearinghouse Payers, when the OpenPMS API is the dental
// clearinghouse. Which window Setup's Payer IDs opens and Insurance Plan's Search IDs picks from; the payers' Medicaid value, which the 837
// reads per payer ID from the program's own electid rows (ElectIDs.IsMedicaid), shown in Clearinghouse Payers and saved from Edit Payer; the
// payer names beside a carrier's electronic ID, from the API's payers, or from electid when the API does not answer. Kept out of the windows
// so it is testable without one. The API sends payer names and IDs only (no patient data); the log gets operation names and counts.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;
using OpenPmsDentalBusiness.Api.InsuranceSetup;

namespace OpenPmsDentalBusiness.Eclaims {
	///<summary>The window a payer list opens: Open Dental's Payer IDs (electid) or Clearinghouse Payers (the API's payers).</summary>
	public enum PayerListWindow {
		PayerIds,
		ClearinghousePayers,
	}

	///<summary>The electid rows a Medicaid change writes: rows added for payer IDs that had none, and rows changed (each with its row as it was).
	///</summary>
	public sealed class MedicaidChanges {
		public List<ElectID> ListInserts=new List<ElectID>();
		public List<(ElectID ElectIDNew,ElectID ElectIDOld)> ListUpdates=new List<(ElectID,ElectID)>();

		public bool IsEmpty() {
			return ListInserts.Count==0 && ListUpdates.Count==0;
		}
	}

	public static class OpenPmsApiPayerList {
		///<summary>The search's most characters (listClearinghousePayers' Q).</summary>
		public const int MaxSearchLength=100;
		///<summary>electid.CarrierName's length.</summary>
		public const int MaxElectIdNameLength=255;
		public const string MessageOtherClearinghouses="Claims go through the OpenPMS API: carriers pick their payer from Clearinghouse Payers. This list "
			+"is for other clearinghouses.";
		public const string MessageMedicaidNeedsPayerId="A Medicaid payer needs a payer ID: the claims mark the payer ID as Medicaid.";
		public const string MessagePickNoPayerId="This payer has no payer ID: its claims go by its carriers. Choose another payer, or type the payer ID "
			+"in Insurance Plan.";
		public const string MessagePickWhichId="This payer has more than one payer ID. Which one does the carrier use?";
		public const string MessagePickFirst="Please select a payer first.";

		///<summary>True when the OpenPMS API is the default dental clearinghouse and this computer has an API address (local facts, U8): the one
		///payer list is then Clearinghouse Payers.</summary>
		public static bool IsApiDentalClearinghouse() {
			return IsApiDentalClearinghouse(Clearinghouses.GetDefaultDental()?.CommBridge,ApiConnection.GetAddress()!=null);
		}

		public static bool IsApiDentalClearinghouse(EclaimsCommBridge? commBridgeDefaultDental,bool hasApiAddress) {
			return hasApiAddress && commBridgeDefaultDental==EclaimsCommBridge.OpenPmsApi;
		}

		///<summary>The window Setup > Family / Insurance > Payer IDs opens, and the list Insurance Plan's Search IDs picks from.</summary>
		public static PayerListWindow GetPayerListWindow(bool isApiDentalClearinghouse) {
			return isApiDentalClearinghouse ? PayerListWindow.ClearinghousePayers : PayerListWindow.PayerIds;
		}

		///<summary>True when a clearinghouse other than the API is a default (medical or eligibility): Clearinghouse Payers then offers Open Dental's
		///Payer IDs for it.</summary>
		public static bool IsOtherClearinghouseUsed() {
			return IsOtherClearinghouseUsed(Clearinghouses.GetClearinghouse(PrefC.GetLong(PrefName.ClearinghouseDefaultMed))?.CommBridge,
				Clearinghouses.GetDefaultEligibility()?.CommBridge);
		}

		public static bool IsOtherClearinghouseUsed(EclaimsCommBridge? commBridgeDefaultMedical,EclaimsCommBridge? commBridgeDefaultEligibility) {
			return (commBridgeDefaultMedical!=null && commBridgeDefaultMedical!=EclaimsCommBridge.OpenPmsApi)
				|| (commBridgeDefaultEligibility!=null && commBridgeDefaultEligibility!=EclaimsCommBridge.OpenPmsApi);
		}

		///<summary>Whether Clearinghouse Payers shows its Payer IDs button: in the picker (Insurance Plan's Search IDs), "Use the Payer IDs list"
		///when the API's payers could not be read, so a plan can still be entered; otherwise "Other clearinghouses' payer IDs..." when another
		///clearinghouse is used.</summary>
		public static bool IsPayerIdsButtonShown(bool isSelectMode,bool isReadFailed,bool isOtherClearinghouseUsed) {
			return isSelectMode ? isReadFailed : isOtherClearinghouseUsed;
		}

		///<summary>The search as sent (Q): trimmed, at most MaxSearchLength characters, control characters dropped; null for none.</summary>
		public static string? GetSearch(string typed) {
			string text=new string(typed.Where(x => !char.IsControl(x)).ToArray()).Trim();
			if(text=="") {
				return null;
			}
			return text.Length<=MaxSearchLength ? text : text.Substring(0,MaxSearchLength);
		}

		#region Medicaid
		///<summary>Whether the 837 marks the payer Medicaid: one of its payer IDs whose first electid row (as ElectIDs.IsMedicaid reads it, the cache
		///in its order) is Medicaid.</summary>
		public static bool IsMedicaid(IEnumerable<string> listPayerIds,List<ElectID> listElectIDs) {
			foreach(string payerId in listPayerIds) {
				ElectID? electID=listElectIDs.FirstOrDefault(x => x.PayorID==payerId);
				if(electID!=null && electID.IsMedicaid) {
					return true;
				}
			}
			return false;
		}

		///<summary>Marks each row Medicaid from electid (Clearinghouse Payers' Medicaid column).</summary>
		public static void SetMedicaid(List<ClearinghousePayerRow> listRows,List<ElectID> listElectIDs) {
			foreach(ClearinghousePayerRow clearinghousePayerRow in listRows) {
				clearinghousePayerRow.IsMedicaid=IsMedicaid(clearinghousePayerRow.ListPayerIds,listElectIDs);
			}
		}

		///<summary>The electid rows to write so that each payer ID is Medicaid (or not): every row of the ID set to the value; an ID with no row gets
		///one only when it becomes Medicaid (no row reads as not Medicaid): the payer ID, the payer's name and the API's connection.</summary>
		public static MedicaidChanges GetMedicaidChanges(List<string> listPayerIds,string payerName,bool isMedicaid,List<ElectID> listElectIDs) {
			MedicaidChanges medicaidChanges=new MedicaidChanges();
			string name=payerName.Trim();
			if(name.Length>MaxElectIdNameLength) {
				name=name.Substring(0,MaxElectIdNameLength);
			}
			foreach(string payerId in listPayerIds.Distinct()) {
				List<ElectID> listRows=listElectIDs.Where(x => x.PayorID==payerId).ToList();
				if(listRows.Count==0) {
					if(isMedicaid) {
						medicaidChanges.ListInserts.Add(new ElectID { PayorID=payerId,CarrierName=name,IsMedicaid=true,ProviderTypes="",Comments="",
							CommBridge=EclaimsCommBridge.OpenPmsApi,Attributes="" });
					}
					continue;
				}
				foreach(ElectID electID in listRows.Where(x => x.IsMedicaid!=isMedicaid)) {
					ElectID electIDNew=electID.Copy();
					electIDNew.IsMedicaid=isMedicaid;
					medicaidChanges.ListUpdates.Add((electIDNew,electID));
				}
			}
			return medicaidChanges;
		}

		///<summary>What Edit Payer's Medicaid payer box needs before Save ("" when nothing): a payer marked Medicaid needs a payer ID.</summary>
		public static string ValidateMedicaid(List<string> listPayerIds,bool isMedicaid) {
			return isMedicaid && listPayerIds.Count==0 ? MessageMedicaidNeedsPayerId : "";
		}

		///<summary>True when Edit Payer writes electid after the API saved the payer: the box changed, or a Medicaid payer's IDs changed (the new
		///ones become Medicaid).</summary>
		public static bool IsMedicaidSaveNeeded(List<string> listPayerIdsOriginal,bool isMedicaidOriginal,List<string> listPayerIdsEdited,bool isMedicaidEdited) {
			if(isMedicaidOriginal!=isMedicaidEdited) {
				return true;
			}
			return isMedicaidEdited && !listPayerIdsEdited.SequenceEqual(listPayerIdsOriginal);
		}

		///<summary>Saves the payer's Medicaid value to electid (the program's rows; Open Dental's table, its existing columns): from the database, not
		///the cache, so another computer's change is seen. Signals the other computers when a row changed. Carrier Edit is checked by the window.
		///</summary>
		public static void SaveMedicaid(long payerNum,List<string> listPayerIds,string payerName,bool isMedicaid) {
			if(InsuranceCalls.IsRouted()) {//MA-ROUTE-INS
				if(InsuranceListCalls.MarkMedicaid(payerNum,listPayerIds.Distinct(),payerName,isMedicaid)) {
					ElectIDs.RefreshCache();
				}
				return;
			}
			ElectIDs.RefreshCache();
			MedicaidChanges medicaidChanges=GetMedicaidChanges(listPayerIds,payerName,isMedicaid,ElectIDs.GetDeepCopy());
			if(medicaidChanges.IsEmpty()) {
				return;
			}
			foreach(ElectID electID in medicaidChanges.ListInserts) {
				ElectIDs.Insert(electID);
			}
			foreach((ElectID electIDNew,ElectID electIDOld) in medicaidChanges.ListUpdates) {
				ElectIDs.Update(electIDNew,electIDOld);
			}
			Signalods.SetInvalid(InvalidType.ElectIDs);
			ElectIDs.RefreshCache();
			SecurityLogs.MakeLogEntry(EnumPermType.CarrierEdit,0,"Clearinghouse payer #"+payerNum.ToString(CultureInfo.InvariantCulture)+": payer IDs "
				+string.Join(", ",listPayerIds)+(isMedicaid ? " marked Medicaid." : " no longer marked Medicaid."));
		}
		#endregion

		#region Insurance Plan
		///<summary>The payer IDs a picked payer offers Insurance Plan: none (its claims go by its carriers), one (taken) or several (staff choose).
		///</summary>
		public static List<string> GetPickIds(ClearinghousePayerRow clearinghousePayerRow) {
			return clearinghousePayerRow.ListPayerIds.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().ToList();
		}

		///<summary>The names of the API's payers that hold the payer ID (as Insurance Plan shows them beside the electronic ID), in the API's order.
		///</summary>
		public static List<string> GetPayerNames(List<ClearinghousePayer> listPayers,string payerId) {
			string id=payerId.Trim();
			return listPayers.Where(x => x.PayerIds.Any(y => string.Equals(y,id,StringComparison.OrdinalIgnoreCase)))
				.Select(x => x.Name).Distinct().ToList();
		}

		///<summary>The payer names beside an electronic ID (off the UI thread): the API's payers holding it (listClearinghousePayers?PayerId=); none
		///when the API knows no payer for it (a new ID: the API makes its payer when its first claim is sent); from electid (funcElectIdNames) when
		///the API does not answer or the ID is not one the API takes.</summary>
		public static List<string> ReadPayerNames(ClearinghouseApiClient clearinghouseApiClient,string payerId,Func<string,List<string>> funcElectIdNames) {
			string id=payerId.Trim();
			if(id=="") {
				return new List<string>();
			}
			if(!OpenPmsApiPayers.TryParsePayerIds(id,out List<string> listIds) || listIds.Count!=1) {
				return funcElectIdNames(payerId);
			}
			try {
				return GetPayerNames(clearinghouseApiClient.ListPayers(null,listIds[0]),id);
			}
			catch(ApiException ex) {
				ApiLog.Write("PAYERS-ONE: the payer names were read from electid: "+ex.ToLogLine());
			}
			catch(ClearinghouseApiNotServedException ex) {
				ApiLog.Write("PAYERS-ONE: the payer names were read from electid: "+ex.GetType().Name);
			}
			return funcElectIdNames(payerId);
		}
		#endregion
	}
}
