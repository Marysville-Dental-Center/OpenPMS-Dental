// LEGACY-SEND, slice LS-7 (docs/specs/canada-claims-program.md, C2): what the messages to Canada's claim networks are made of. It is read and checked before the message gets its numbers, so that what
// cannot be sent takes none and leaves no transaction behind (bug 22 of docs/specs/legacy-claims-sending.md); then Canadian and CanadianOutput make the text of it, and save nothing.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;

namespace OpenPmsDentalBusiness.Eclaims {
	///<summary>Of a claim, a predetermination or a claim to the second plan (Canadian.LoadClaimData).</summary>
	public sealed class CanadianClaimData {
		///<summary>Field A06 (CdaCertification.GetSoftwareNumber).</summary>
		public string SoftwareNumber="";
		public EtransType Etype;
		public Claim Claim_=null!;
		///<summary>All of the patient, those of the claim, and the procedures with their labs.</summary>
		public List<ClaimProc> ListClaimProcsPat=new List<ClaimProc>();
		public List<ClaimProc> ListClaimProcsClaim=new List<ClaimProc>();
		public List<Procedure> ListProceduresPat=new List<Procedure>();
		public List<Procedure> ListExtracted=new List<Procedure>();
		public Patient Patient_=null!;
		public List<PatPlan> ListPatPlans=new List<PatPlan>();
		public Provider ProviderTreat=null!;
		public Provider ProviderBill=null!;
		public CanadianNetwork Network=null!;
		///<summary>The first plan, its subscriber and carrier: also of a claim to the second plan, whose carrier is the receiver then.</summary>
		public InsPlan Plan=null!;
		public InsSub Sub=null!;
		public Patient Subscriber=null!;
		public Carrier Carrier_=null!;
		public Relat PatRelat;
		public InsPlan? Plan2;
		public InsSub? Sub2;
		public Patient? Subscriber2;
		public Carrier? Carrier2;
		public Relat PatRelat2;
		public long PlanNum2 => Plan2?.PlanNum??0;
		public Carrier CarrierReceiver=null!;
		///<summary>For a claim to the second plan: what the first claim's message said, and its EOB, which goes along.</summary>
		public CCDFieldInputter? PrimaryClaim;
		public string PrimaryEob="";
		public long PrimaryClaimTextNum;
		public long PrimaryEobTextNum;
	}

	///<summary>Of every other message: the fields that its kind has (CanadianOutput.Load...).</summary>
	public sealed class CanadianRequestData {
		///<summary>Field A06 (CdaCertification.GetSoftwareNumber).</summary>
		public string SoftwareNumber="";
		public EtransType Etype;
		///<summary>Null for a request to a whole network, and for version 02's for everything.</summary>
		public Carrier? Carrier_;
		///<summary>Null where the message names none.</summary>
		public CanadianNetwork? Network;
		public Provider ProviderTreat=null!;
		public Provider ProviderBill=null!;
		public Patient Patient_=null!;
		public Patient Subscriber=null!;
		public InsPlan Plan=null!;
		public InsSub Sub=null!;
		public Claim Claim_=null!;
		public Relat Relat_;
		public string PatID="";
		///<summary>The day that eligibility or a reconciliation is asked for.</summary>
		public DateTime Date;
		///<summary>The number of the claim's own message, for a reversal and for attachments.</summary>
		public int SequenceNumberOriginal;
		public string FormatVersion="04";
		public List<FileInfo> ListFiles=new List<FileInfo>();
		///<summary>Which attachment of the claim each of ListFiles is, by its full name.</summary>
		public Dictionary<string,ClaimAttach> DictAttachments=new Dictionary<string,ClaimAttach>(StringComparer.OrdinalIgnoreCase);
	}

	///<summary>A message has the birth dates of the patient and the subscribers. From some users they are hidden, and then the OpenPMS API answers them only for a message that it has begun. So what a message is made of
	///is read and checked before the begin without them, and they are read here after it, before the message is made: nothing is handed over yet, so when they cannot be read the message did not go.</summary>
	public static class CanadianBirthdates {
		///<summary>Tests only: in place of the API's answer.</summary>
		internal static Func<Patient,Patient>? FuncReadForTests;

		///<summary>Throws ApplicationException, in words for staff. Off the screen's thread. Reads nothing for a user from whom nothing is hidden.</summary>
		public static void Complete(CanadianClaimData canadianClaimData) {
			Run(() => {
				canadianClaimData.Patient_=Get(canadianClaimData.Patient_,"Patient birthdate");
				if(canadianClaimData.Claim_.ClaimType!="S") {//it repeats what the first claim said of them
					canadianClaimData.Subscriber=Get(canadianClaimData.Subscriber,"Subscriber birthdate");
					canadianClaimData.Subscriber2=canadianClaimData.Subscriber2==null ? null : Get(canadianClaimData.Subscriber2,"Secondary subscriber birthdate");
				}
				else if(Api.ClaimsArea.CanadaRows.IsOn() && Api.PatientsArea.PatientRows.IsSomethingHidden()) {
					canadianClaimData.PrimaryClaim=new CCDFieldInputter(EtransMessageTexts.GetMessageText(canadianClaimData.PrimaryClaimTextNum,isForClaim:true));
					canadianClaimData.PrimaryEob=CanadianAnswerReader.WithoutEmbedded(EtransMessageTexts.GetMessageText(canadianClaimData.PrimaryEobTextNum,isForClaim:true));
				}
			});
		}

		///<summary>The same for a question about eligibility and for attachments. A reversal and the requests about nobody have none.</summary>
		public static void Complete(CanadianRequestData canadianRequestData) {
			Run(() => {
				if(canadianRequestData.Etype==EtransType.Eligibility_CA) {
					canadianRequestData.Patient_=Get(canadianRequestData.Patient_,"Patient birthdate");
					canadianRequestData.Subscriber=Get(canadianRequestData.Subscriber,"Subscriber birthdate");
				}
				else if(canadianRequestData.Etype==EtransType.Attachment_CA) {
					canadianRequestData.Patient_=Get(canadianRequestData.Patient_,"Patient birthdate");
				}
			});
		}

		private static void Run(Action action) {
			try {
				action();
			}
			catch(Api.ApiException ex) {
				Api.ApiLog.Write("LEGACY-SEND: a birth date for a Canadian message was not read: "+ex.ToLogLine());
				throw new ApplicationException(Lans.g("Canadian","The birth date for the message could not be read, so it was not sent.")+" "+LegacyRequests.GetPlainRefusal(ex));
			}
		}

		///<summary>text: what the checks before a send call one that is missing.</summary>
		private static Patient Get(Patient patient,string text) {
			if(patient.IsBirthdateTold) {
				return patient;//checked before
			}
			Patient patientWhole=(FuncReadForTests??Api.PatientsArea.PatientRows.GetForCanadianClaim)(patient);
			if(patientWhole.Birthdate.Year<1880 || patientWhole.Birthdate>DateTime.Today) {
				throw new ApplicationException(Lans.g("Canadian","Cannot send until missing/invalid data is fixed:")+" "+text);
			}
			return patientWhole;
		}
	}
}
