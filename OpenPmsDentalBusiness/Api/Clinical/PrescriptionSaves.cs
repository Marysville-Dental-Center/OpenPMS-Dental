// MA-ROUTE-CHART (docs/specs/api-chart-clinical.md, 3.5, 4.4 and 4.10): prescriptions through the OpenPMS API: one saved with the medication and the count a template
// brings, printed, and what the electronic prescribing service answered brought in step. The program asks the service; the API matches and stores.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.InsuranceSetup;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.Clinical {
	///<summary>RX-ALLERGIES: how a window takes part in the API's question about the patient's allergies.</summary>
	public sealed class RxAllergyAsk {
		///<summary>listSeen: Allergy.AllergyNum of those that staff have just been told of for this drug, and went on. listRxAlertsSeen: RxAlert.RxAlertNum of the template's alerts that were just shown for it.
		///funcAsk: shows the question, true for Yes.</summary>
		public RxAllergyAsk(IReadOnlyList<long> listSeen,IReadOnlyList<long> listRxAlertsSeen,Func<ApiQuestion,bool> funcAsk) {
			ListSeen=listSeen;
			ListRxAlertsSeen=listRxAlertsSeen;
			FuncAsk=funcAsk;
		}

		public IReadOnlyList<long> ListSeen { get; }
		public IReadOnlyList<long> ListRxAlertsSeen { get; }
		public Func<ApiQuestion,bool> FuncAsk { get; }

		///<summary>The choice's value, null to stop. Whatever the API asks about a prescription is shown in its words, also a rule of the practice's list.</summary>
		public string? GetAnswer(ApiQuestion apiQuestion) {
			return FuncAsk(apiQuestion) && apiQuestion.Choices.Any(x => x.value==ApiClaims.ChoiceYes) ? ApiClaims.ChoiceYes : null;
		}
	}

	public static class PrescriptionSaves {
		public const string DoSave="Save";
		public const string DoDelete="Delete";
		public const string DoIgnore="Ignore";

		///<summary>Tests only: answers IsAllergyAsked instead of the server's features.</summary>
		public static Func<bool>? FuncIsAllergyAskedOverride { get; set; }

		///<summary>RX-ALLERGIES: whether the API compares a prescription with the patient's allergies and asks. An earlier server refuses what goes with it. Sends nothing.</summary>
		public static bool IsAllergyAsked() {
			return ClinicalCalls.IsOn() && (FuncIsAllergyAskedOverride?.Invoke()
				??(ApiConnection.GetCapabilities() is SystemCapabilities systemCapabilities && ApiRouting.IsFeatureServed(systemCapabilities,"/rxpats","AllergyAsked")));
		}

		///<summary>The members that say that this program can ask, sent even when they are empty.</summary>
		private static JsonObject MakeAsk(RxAllergyAsk rxAllergyAsk) {
			JsonArray ToArray(IReadOnlyList<long> listNums) => new JsonArray(listNums.Select(x => (JsonNode?)JsonValue.Create(x)).ToArray());
			return new JsonObject { ["Answers"]=new JsonObject(),["AllergiesSeen"]=ToArray(rxAllergyAsk.ListSeen),["RxAlertsSeen"]=ToArray(rxAllergyAsk.ListRxAlertsSeen) };
		}

		#region By hand
		///<summary>A new prescription. rxDefNum: the template it is made from, with which the API also writes its medication and counts the order; 0 for a blank one. The row
		///gets its number and what links it to the medication (ErxGuid). Returns the medication's number, 0 for none. rxAllergyAsk: null when the API doesn't ask about allergies. Throws
		///ApiConfirmDeclinedException when staff said No: nothing was saved.</summary>
		public static long Insert(RxPat rxPat,long rxDefNum,RxAllergyAsk? rxAllergyAsk=null) {
			ApiRowTable apiRowTable=ApiRowTables.Get<RxPat>();
			JsonObject jsonObjectBody=PatientCalls.ToBody(apiRowTable,rxPat,apiRowTable.Fields.Where(x => x.Column.Uses.HasFlag(ApiRowUse.Create)));
			if(rxDefNum!=0) {
				jsonObjectBody["RxDefNum"]=rxDefNum;
			}
			JsonObject jsonObjectStored;
			if(rxAllergyAsk==null) {
				jsonObjectStored=ClinicalCalls.Save<JsonObject>(rxPat,apiRowTable.Create!,jsonObjectBody,isCreating:true).Value!;
			}
			else {
				foreach(KeyValuePair<string,JsonNode?> keyValuePair in MakeAsk(rxAllergyAsk)) {
					jsonObjectBody[keyValuePair.Key]=keyValuePair.Value?.DeepClone();
				}
				//Keeps the answer with the save while nothing came back: Save pressed again neither asks again nor adds it twice.
				jsonObjectStored=InsuranceCalls.Save<JsonObject>(rxPat,apiRowTable.Create!,ApiTexts.Clean(jsonObjectBody),"",rxAllergyAsk.GetAnswer,isCreating:true);
			}
			RxPat rxPatStored=ClinicalCalls.ToRow<RxPat>(jsonObjectStored,apiRowTable.Create!);
			rxPat.RxNum=rxPatStored.RxNum;
			rxPat.ErxGuid=rxPatStored.ErxGuid;
			rxPat.DateTStamp=rxPatStored.DateTStamp;
			return rxDefNum!=0 && rxPat.ErxGuid.StartsWith(Erx.UnsentPrefix,StringComparison.Ordinal)
				&& long.TryParse(rxPat.ErxGuid.Substring(Erx.UnsentPrefix.Length),NumberStyles.None,CultureInfo.InvariantCulture,out long medicationPatNum) ? medicationPatNum : 0;
		}

		///<summary>A changed prescription, as RxPats.Update. Throws ApiConfirmDeclinedException when staff said No: nothing was saved.</summary>
		public static bool Update(RxPat rxPat,RxPat rxPatOld,RxAllergyAsk? rxAllergyAsk) {
			if(rxAllergyAsk==null) {
				return RxPats.Update(rxPat,rxPatOld);
			}
			JsonObject jsonObjectExtra=MakeAsk(rxAllergyAsk);
			try {
				return ApiRows.Update(rxPat,rxPatOld,jsonObjectExtra);
			}
			catch(ApiException ex) when(ex.Question!=null) {
				jsonObjectExtra["Answers"]=new JsonObject { [ex.Question.Code]=rxAllergyAsk.GetAnswer(ex.Question)??throw new ApiConfirmDeclinedException(ex) };
			}
			return ApiRows.Update(rxPat,rxPatOld,jsonObjectExtra);
		}

		///<summary>RX-ALLERGIES: before they go to the printer, for an allergy may be newer than the prescription. What was answered before isn't asked again, on whichever computer. Throws
		///ApiConfirmDeclinedException when staff said No.</summary>
		public static void AskBeforePrint(List<RxPat> listRxPats,RxAllergyAsk rxAllergyAsk) {
			InsuranceCalls.Save<PrintRxPatsResponse>(new object(),ApiOperations.PrintRxPats,new PrintRxPatsRequest { RxNums=listRxPats.Select(x => x.RxNum).ToList(),CheckOnly=true,
				Answers=new Dictionary<string,string>(),AllergiesSeen=rxAllergyAsk.ListSeen.ToList() },"",rxAllergyAsk.GetAnswer);
		}

		///<summary>After the printer took them: each becomes Printed, unless it is queued or was sent electronically. The rows are then as they are stored. rxAllergyAsk: as AskBeforePrint had it; nothing
		///is asked any more, but the API tells the prescribers of an allergy that nobody was told of.</summary>
		public static void SavePrinted(List<RxPat> listRxPats,RxAllergyAsk? rxAllergyAsk=null) {
			PrintRxPatsResponse printRxPatsResponse=ClinicalCalls.Save<PrintRxPatsResponse>(new object(),ApiOperations.PrintRxPats,
				new PrintRxPatsRequest { RxNums=listRxPats.Select(x => x.RxNum).ToList(),AllergiesSeen=rxAllergyAsk?.ListSeen.ToList() }).Value!;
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
