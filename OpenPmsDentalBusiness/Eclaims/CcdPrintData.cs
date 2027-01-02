// LEGACY-SEND, slice LS-7 (docs/specs/canada-claims-program.md, C4): what the form of a Canadian carrier's answer shows beside the answer itself (FormCCDPrint), read once, before the window, for the form, its
// copies and the answers inside it. The form read each of these for itself, some again with each page that it drew.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenPmsDentalBusiness.Eclaims {
	public sealed class CcdPrintData {
		///<summary>Null for a transaction that is not about a patient.</summary>
		public Patient? Patient_ { get; private set; }
		///<summary>Null for eligibility and the requests about no claim.</summary>
		public Claim? Claim_ { get; private set; }
		public List<ClaimProc>? ListClaimProcs { get; private set; }
		public Carrier? Carrier_ { get; private set; }
		public InsPlan? Plan { get; private set; }
		public InsSub? Sub { get; private set; }
		public Patient? Subscriber { get; private set; }
		public PatPlan? PatPlan_ { get; private set; }
		public Carrier? Carrier2 { get; private set; }
		public InsPlan? Plan2 { get; private set; }
		public InsSub? Sub2 { get; private set; }
		public Patient? Subscriber2 { get; private set; }
		public PatPlan? PatPlan2 { get; private set; }
		public Provider? ProviderTreat { get; private set; }
		public Provider? ProviderBill { get; private set; }
		public Clinic? Clinic_ { get; private set; }
		///<summary>All of the patient, with labs.</summary>
		public List<Procedure> ListProcedures { get; private set; }=new List<Procedure>();
		public List<Procedure> ListExtracted { get; private set; }=new List<Procedure>();
		///<summary>The message that was answered, for what the answer lacks. "" when it is not there.</summary>
		public string TextSent { get; private set; }="";
		///<summary>The newest EOB of a predetermination of this claim, for its number. "" for none.</summary>
		public string TextPredetermination { get; private set; }="";

		private CcdPrintData() {
		}

		///<summary>etrans: the transaction that messageText is the answer of, or to. Throws ApiException when the OpenPMS API refuses or does not answer. Not on the screen's thread.</summary>
		public static CcdPrintData Read(Etrans etrans,string messageText) {
			using IDisposable keptWhole=Api.PatientsArea.PatientRows.KeepWhole(Api.PatientsArea.HiddenValuesFor.Paper);
			CcdPrintData ccdPrintData=new CcdPrintData();
			ccdPrintData.ReadTransaction(etrans);
			if(etrans.PatNum!=0) {//Some transactions are not patient specific.
				ccdPrintData.ReadPatient(etrans);
			}
			string number=messageText.Length<22 ? "" : messageText.Substring(12,6);
			if(int.TryParse(number,NumberStyles.None,CultureInfo.InvariantCulture,out int officeSequenceNumber)) {
				Etrans? etransSent=FindSent(Etranss.GetManyForSequenceNumberCanada(officeSequenceNumber),etrans.ClaimNum,messageText.Substring(20,2));
				ccdPrintData.TextSent=etransSent==null ? "" : EtransMessageTexts.GetMessageText(etransSent.EtransMessageTextNum,isForPrint:true);
			}
			if(ccdPrintData.Claim_!=null && messageText.Length>=22 && messageText.Substring(20,2)!="23") {
				Etrans? etransPredetermination=Etranss.GetAllForOneClaim(ccdPrintData.Claim_.ClaimNum).Where(x => x.Etype==EtransType.PredetermEOB_CA).OrderByDescending(x => x.DateTimeTrans).FirstOrDefault();
				ccdPrintData.TextPredetermination=etransPredetermination==null ? "" : EtransMessageTexts.GetMessageText(etransPredetermination.EtransMessageTextNum,isForPrint:true);
			}
			return ccdPrintData;
		}

		///<summary>Of the messages with the answer's number the newest about the same claim: a reversal for the answer to one (12), which has the number of its claim's message, and else the claim's own. Null for
		///none.</summary>
		public static Etrans? FindSent(List<Etrans> listEtransOfNumber,long claimNum,string typeOfAnswer) {
			return listEtransOfNumber.Where(x => x.EtransMessageTextNum!=0 && (claimNum==0 || x.ClaimNum==claimNum) && (x.Etype==EtransType.ClaimReversal_CA)==(typeOfAnswer=="12"))
				.OrderByDescending(x => x.EtransNum).FirstOrDefault();
		}

		private void ReadTransaction(Etrans etrans) {
			Carrier_=etrans.CarrierNum==0 ? null : Carriers.GetCarrier(etrans.CarrierNum);
			Plan=etrans.PlanNum==0 ? null : InsPlans.GetPlan(etrans.PlanNum,new List<InsPlan>());
			if(etrans.InsSubNum!=0) {
				Sub=InsSubs.GetSub(etrans.InsSubNum,new List<InsSub>());
				Subscriber=Patients.GetPat(Sub.Subscriber);
			}
		}

		private void ReadPatient(Etrans etrans) {
			Patient_=Patients.GetPat(etrans.PatNum);
			List<PatPlan> listPatPlans=PatPlans.Refresh(etrans.PatNum);
			Claim_=etrans.ClaimNum==0 ? null : Claims.GetClaim(etrans.ClaimNum);
			if(Claim_!=null) {
				ReadClaim(Claim_,listPatPlans);
			}
			ProviderTreat??=Providers.GetProv(Patients.GetProvNum(Patient_));
			ProviderBill??=Providers.GetProv(Patients.GetProvNum(Patient_));
			ListProcedures=Procedures.Refresh(etrans.PatNum);
			ListExtracted=Procedures.GetCanadianExtractedTeeth(ListProcedures);
			foreach(ClaimProc claimProc in (ListClaimProcs??new List<ClaimProc>()).Where(x => x.ProcNum!=0 && !ListProcedures.Exists(y => y.ProcNum==x.ProcNum)).ToList()) {
				ListProcedures.Add(Procedures.GetOneProc(claimProc.ProcNum,false));
			}
		}

		private void ReadClaim(Claim claim,List<PatPlan> listPatPlans) {
			Sub=InsSubs.GetSub(claim.InsSubNum,new List<InsSub>());
			Subscriber=Patients.GetPat(Sub.Subscriber);
			Plan=InsPlans.GetPlan(claim.PlanNum,new List<InsPlan>());
			PatPlan_=PatPlans.GetFromList(listPatPlans,Sub.InsSubNum);
			Carrier_=Carriers.GetCarrier(Plan.CarrierNum);
			if(claim.InsSubNum2!=0) {
				PatPlan2=PatPlans.GetFromList(listPatPlans,claim.InsSubNum2);
				Sub2=InsSubs.GetSub(claim.InsSubNum2,new List<InsSub>());
				Subscriber2=Patients.GetPat(Sub2.Subscriber);
				Plan2=InsPlans.GetPlan(claim.PlanNum2,new List<InsPlan>());
				Carrier2=Carriers.GetCarrier(Plan2.CarrierNum);
			}
			ProviderTreat=Providers.GetProv(claim.ProvTreat);
			ProviderBill=Providers.GetProv(claim.ProvBill);
			ListClaimProcs=ClaimProcs.RefreshForClaim(claim.ClaimNum);
			long clinicNum=ListClaimProcs.FirstOrDefault(x => x.ClinicNum!=0)?.ClinicNum??0;
			if(clinicNum!=0) {
				Clinic_=Clinics.GetClinic(clinicNum);
			}
			else if(PrefC.HasClinicsEnabled && Clinics.GetCount()>0) {
				Clinic_=Clinics.GetFirst();
			}
		}

		///<summary>An empty one for a number that is none of the patient's.</summary>
		public Procedure GetProcedure(long procNum) {
			return ListProcedures.Find(x => x.ProcNum==procNum)??new Procedure();
		}
	}
}
