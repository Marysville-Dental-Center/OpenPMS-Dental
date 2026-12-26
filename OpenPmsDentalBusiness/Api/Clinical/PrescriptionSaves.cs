// MA-ROUTE-CHART (docs/specs/api-chart-clinical.md, 3.5, 4.4 and 4.10): prescriptions through the OpenPMS API: one saved with the medication and the count a template
// brings, printed, and what the electronic prescribing service answered brought in step. The program asks the service; the API matches and stores.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.Clinical {
	public static class PrescriptionSaves {
		public const string DoSave="Save";
		public const string DoDelete="Delete";
		public const string DoIgnore="Ignore";

		#region By hand
		///<summary>A new prescription. rxDefNum: the template it is made from, with which the API also writes its medication and counts the order; 0 for a blank one. The row
		///gets its number and what links it to the medication (ErxGuid). Returns the medication's number, 0 for none.</summary>
		public static long Insert(RxPat rxPat,long rxDefNum) {
			ApiRowTable apiRowTable=ApiRowTables.Get<RxPat>();
			JsonObject jsonObjectBody=PatientCalls.ToBody(apiRowTable,rxPat,apiRowTable.Fields.Where(x => x.Column.Uses.HasFlag(ApiRowUse.Create)));
			if(rxDefNum!=0) {
				jsonObjectBody["RxDefNum"]=rxDefNum;
			}
			RxPat rxPatStored=ClinicalCalls.ToRow<RxPat>(ClinicalCalls.Save<JsonObject>(rxPat,apiRowTable.Create!,jsonObjectBody,isCreating:true).Value!,apiRowTable.Create!);
			rxPat.RxNum=rxPatStored.RxNum;
			rxPat.ErxGuid=rxPatStored.ErxGuid;
			rxPat.DateTStamp=rxPatStored.DateTStamp;
			return rxDefNum!=0 && rxPat.ErxGuid.StartsWith(Erx.UnsentPrefix,StringComparison.Ordinal)
				&& long.TryParse(rxPat.ErxGuid.Substring(Erx.UnsentPrefix.Length),NumberStyles.None,CultureInfo.InvariantCulture,out long medicationPatNum) ? medicationPatNum : 0;
		}

		///<summary>After the printer took them: each becomes Printed, unless it is queued or was sent electronically. The rows are then as they are stored.</summary>
		public static void SavePrinted(List<RxPat> listRxPats) {
			PrintRxPatsResponse printRxPatsResponse=ClinicalCalls.Save<PrintRxPatsResponse>(new object(),ApiOperations.PrintRxPats,
				new PrintRxPatsRequest { RxNums=listRxPats.Select(x => x.RxNum).ToList() }).Value!;
			foreach(RxPat rxPat in listRxPats) {
				ApiRxPat? apiRxPat=printRxPatsResponse.Items.Find(x => x.RxNum==rxPat.RxNum);
				if(apiRxPat?.SendStatus!=null && Enum.TryParse(apiRxPat.SendStatus,out RxSendStatus rxSendStatus)) {
					rxPat.SendStatus=rxSendStatus;
				}
			}
		}

		///<summary>A prescription monitoring report was opened for the patient, by the signed-in user.</summary>
		public static void RecordPdmpAccess(long patNum,RxTypes rxTypes) {
			ClinicalCalls.Save<JsonObject>(new object(),ApiOperations.RecordPdmpAccess,new RecordPdmpAccessRequest { PatNum=patNum,RxType=rxTypes.ToString() });
		}
		#endregion By hand

		#region Electronic prescribing
		///<summary>Electronic prescribing was opened for the patient and this provider. msgText: the request without its credentials (Erx.RedactForLog).</summary>
		public static void RecordErxOpened(long patNum,long provNum,ErxOption erxOption,string msgText) {
			ClinicalCalls.Save<ApiEmpty>(new object(),ApiOperations.RecordErxOpened,new RecordErxOpenedRequest { PatNum=patNum,ProvNum=provNum,Service=ToService(erxOption),
				MsgText=msgText });
		}

		///<summary>The patient's number at DoseSpot.</summary>
		public static void SetDoseSpotPatId(long patNum,string doseSpotPatId) {
			ClinicalCalls.Save<ApiEmpty>(new object(),ApiOperations.SetOidExternal,new SetOidExternalRequest { PatNum=patNum,IDExternal=doseSpotPatId });
		}

		///<summary>The number DoseSpot gave a medication sent to it, also for the prescription it belongs to.</summary>
		public static void SetErxGuid(MedicationPat medicationPat,long externalId) {
			ClinicalCalls.Save<ApiEmpty>(new object(),ApiOperations.SetErxGuids,new SetErxGuidsRequest { PatNum=medicationPat.PatNum,
				Medications=new List<SetErxGuidsRequestMedicationsItem> { new SetErxGuidsRequestMedicationsItem { MedicationPatNum=medicationPat.MedicationPatNum,
					ExternalId=externalId } } });
			medicationPat.ErxGuid=Erx.OpenDentalErxPrefix+externalId.ToString(CultureInfo.InvariantCulture);
		}

		///<summary>Brings the patient's prescriptions and their medications in step with what the service answered. The same answer again changes nothing.</summary>
		public static ErxSynced Sync(long patNum,ErxOption erxOption,List<ErxPrescription> listErxPrescriptions) {
			listErxPrescriptions=GetUsable(patNum,erxOption,listErxPrescriptions);
			return ClinicalCalls.Save<ErxSynced>(listErxPrescriptions,ApiOperations.SyncErxPrescriptions,new SyncErxPrescriptionsRequest { PatNum=patNum,
				Service=ToService(erxOption),Prescriptions=listErxPrescriptions }).Value!;
		}

		///<summary>Without the entries that can't be brought in step, each with a line in the log: one without a number of the service, and one that the service sent twice (the later one counts, as it did in the
		///program). The API would refuse the whole list for one of them, and nothing newer would come in for the patient.</summary>
		private static List<ErxPrescription> GetUsable(long patNum,ErxOption erxOption,List<ErxPrescription> listErxPrescriptions) {
			List<ErxPrescription> listUsable=new List<ErxPrescription>();
			for(int i=0;i<listErxPrescriptions.Count;i++) {
				ErxPrescription erxPrescription=listErxPrescriptions[i];
				bool isTwice=listErxPrescriptions.Skip(i+1).Any(x => x.ExternalId==erxPrescription.ExternalId && (x.IsSelfReported??false)==(erxPrescription.IsSelfReported??false));
				if(!isTwice && IsNumberOf(erxOption,erxPrescription.ExternalId)) {
					listUsable.Add(erxPrescription);
					continue;
				}
				ApiLog.Write("MA-ROUTE-CHART: entry "+(i+1)+" of "+listErxPrescriptions.Count+" from "+ToService(erxOption)+" was left out for "+RecordReferenceText.Of(RecordKind.Patient,patNum)+": "
					+(isTwice ? "it is in the list again" : "it has no number of the service")+".");
			}
			return listUsable;
		}

		///<summary>NewCrop's is a GUID, DoseSpot's a number above 0.</summary>
		private static bool IsNumberOf(ErxOption erxOption,string? externalId) {
			if(erxOption==ErxOption.DoseSpot) {
				return long.TryParse(externalId,NumberStyles.None,CultureInfo.InvariantCulture,out long num) && num>0;
			}
			return Guid.TryParse(externalId,out Guid guid) && guid!=Guid.Empty;
		}

		///<summary>A prescription as the service has it, for Sync: the columns of the row the program would store, cut to their length. TEXT-LENGTHS: Sig and Notes are cut only until
		///syncErxPrescriptions of the pinned specification takes them whole (up to 20,000 characters); the API then keeps long directions whole in Patient Instructions and the medication list,
		///as ErxTexts does on the program's own path.</summary>
		public static ErxPrescription MakeErxPrescription(string externalId,RxPat rxPat,long rxCui,string drugName,string genericName,bool isProvOrder) {
			return new ErxPrescription { ExternalId=externalId,Do=DoSave,RxDate=ClinicalCalls.ToDate(rxPat.RxDate),Drug=Cut(rxPat.Drug,255),DrugName=Cut(drugName,255),
				GenericName=Cut(genericName,255),RxCui=Math.Max(rxCui,0),Sig=Cut(rxPat.Sig,255),Disp=Cut(rxPat.Disp,255),Refills=rxPat.Refills==null ? null : Cut(rxPat.Refills,30),
				Notes=Cut(rxPat.Notes,255),PatientInstruction=Cut(rxPat.PatientInstruction,65535),
				ErxPharmacyInfo=rxPat.ErxPharmacyInfo==null ? null : Cut(rxPat.ErxPharmacyInfo,255),DosageCode=Cut(rxPat.DosageCode,255),IsControlled=rxPat.IsControlled,
				SendStatus=rxPat.SendStatus.ToString(),IsProvOrder=isProvOrder };
		}

		private static string ToService(ErxOption erxOption) {
			return erxOption==ErxOption.DoseSpot ? "DoseSpot" : "NewCrop";
		}

		private static string Cut(string? text,int max) {
			return text==null ? "" : text.Length<=max ? text : text.Substring(0,max);
		}
		#endregion Electronic prescribing
	}
}
