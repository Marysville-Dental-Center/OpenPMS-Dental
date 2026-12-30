// B-CLAIM, v25_2-account-medical-eob-prompt: when a medical or institutional claim is received, offer to attach its EOB to the patient's primary
// dental claims that are still Unsent or Hold Until Pri Received. Runs before the existing "prompt for primary claims" question, so the attachment
// goes out with the dental claim. Off by default; turned on in Preferences > Account > Claim Receive (ClaimAttaches.IsMedicalEobPromptEnabled).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ClaimsArea;

namespace OpenPmsDental {
	public class MedicalEobL {
		///<summary>Asks, once per primary dental claim, whether to attach the received medical claim's EOB. Yes attaches the EOB files of the
		///medical claim's payment when there are any (the user can choose a file instead), otherwise asks for a file to import. Errors are shown and
		///skipped: the prompt never blocks receiving or sending. Does nothing unless the preference is on and claimMedical is a medical or
		///institutional claim with such dental claims. Never called from ERA auto-processing, which has no user.</summary>
		public static void PromptToAttachMedicalEob(Claim claimMedical,List<ClaimProc> listClaimProcsMedical) {
			try {
				if(!ClaimAttaches.IsMedicalEobPromptEnabled() || !ClaimAttaches.IsMedicalClaim(claimMedical)) {
					return;
				}
				//CLAIMS-MOVE-6 follow-up (G26): with the claims area served, the same prompts; the files are copied here and their rows made through
				//createClaimAttach (ClaimsMedicalEob), never written to the claim directly.
				try {
					OpenPmsDentalBusiness.Api.ApiClaims.IsClaimsAreaServed();
				}
				catch(OpenPmsDentalBusiness.Api.ApiException ex) {//The API owns the claims area and does not answer: nothing is attached.
					MsgBox.Show(ex.Message);
					return;
				}
				ClaimMedicalEob claimMedicalEob=ClaimReads.IsOn() ? ClaimReads.Read(claimMedical.ClaimNum,ClaimEditParts.MedicalEob)?.MedicalEob : ReadFromDatabase(claimMedical,listClaimProcsMedical);
				if(claimMedicalEob==null) {//READS-RD6: the claim does not exist any more
					return;
				}
				foreach((long claimNum,DateTime dateService,string carrierName) claimDental in claimMedicalEob.ListDentalClaims) {
					if(!PromptForOneClaim(claimDental.claimNum,claimDental.dateService,claimDental.carrierName,claimMedicalEob.ListEobAttaches)) {
						return;
					}
				}
			}
			catch(Exception ex) {
				FriendlyException.Show(Lan.g("MedicalEobL","The medical EOB could not be attached."),ex);
			}
		}

		private static ClaimMedicalEob ReadFromDatabase(Claim claimMedical,List<ClaimProc> listClaimProcsMedical) {
			List<Claim> listClaimsDental=ClaimAttaches.GetDentalClaimsForMedicalEob(claimMedical,listClaimProcsMedical);
			List<(long claimNum,DateTime dateService,string carrierName)> listAsked=new List<(long claimNum,DateTime dateService,string carrierName)>();
			foreach(Claim claimDental in listClaimsDental) {
				InsPlan insPlan=InsPlans.RefreshOne(claimDental.PlanNum);
				listAsked.Add((claimDental.ClaimNum,claimDental.DateService,insPlan==null ? "" : Carriers.GetName(insPlan.CarrierNum)));
			}
			return new ClaimMedicalEob(listAsked,listAsked.Count==0 ? new List<EobAttach>() : ClaimAttaches.GetMedicalEobAttaches(claimMedical.ClaimNum));
		}

		///<summary>The question and the attaching for one dental claim. False stops asking about the remaining claims (no A to Z folder).</summary>
		private static bool PromptForOneClaim(long claimNumDental,DateTime dateService,string carrierName,IReadOnlyList<EobAttach> listEobAttaches) {
			string question=Lan.g("MedicalEobL","Attach the medical EOB to the primary dental claim?")+"\r\n"
				+Lan.g("MedicalEobL","Date of service:")+" "+dateService.ToShortDateString()
				+(string.IsNullOrWhiteSpace(carrierName) ? "" : "\r\n"+Lan.g("MedicalEobL","Carrier:")+" "+carrierName);
			if(!MsgBox.Show(MsgBoxButtons.YesNo,question,Lan.g("MedicalEobL","Medical EOB"))) {
				return true;
			}
			if(PrefC.AtoZfolderUsed!=DataStorageType.LocalAtoZ) {
				MsgBox.Show(Lan.g("MedicalEobL","Claim attachments need the A to Z images folder. Attach the EOB from the claim instead."));
				return false;
			}
			if(listEobAttaches.Count>0) {
				string questionFiles=Lan.g("MedicalEobL","The medical claim's payment has this many EOB files:")+" "+listEobAttaches.Count+"\r\n"
					+Lan.g("MedicalEobL","Attach them? Choose No to pick a file instead.");
				if(MsgBox.Show(MsgBoxButtons.YesNo,questionFiles,Lan.g("MedicalEobL","Medical EOB"))) {
					for(int i=0;i<listEobAttaches.Count;i++) {
						if(OpenPmsDentalBusiness.Api.ApiClaims.IsClaimsAreaServed()) {
							EobAttach eobAttach=listEobAttaches[i];
							TryAttach(() => { ClaimsMedicalEob.AttachMedicalEobRouted(claimNumDental,eobAttach); return null; });
							continue;
						}
						TryAttach(() => ClaimAttaches.AttachMedicalEob(claimNumDental,listEobAttaches[i]));
					}
					return true;
				}
			}
			string filePath=PickFile();
			if(filePath==null) {
				return true;
			}
			if(OpenPmsDentalBusiness.Api.ApiClaims.IsClaimsAreaServed()) {
				TryAttach(() => { ClaimsMedicalEob.AttachFileRouted(claimNumDental,filePath,
					ClaimAttaches.MEDICAL_EOB_DISPLAY_PREFIX+Path.GetFileName(filePath)); return null; });
				return true;
			}
			TryAttach(() => ClaimAttaches.AttachFileToClaim(claimNumDental,filePath,
				ClaimAttaches.MEDICAL_EOB_DISPLAY_PREFIX+Path.GetFileName(filePath)));
			return true;
		}

		///<summary>CLAIMS-MOVE-6 follow-up (G26): the asker for a request whose API asks the medical EOB questions itself (receiveEraClaim,
		///createClaimsFromProcedures with Step Others): the program's Yes and No boxes titled Medical EOB, its A to Z message and its file picker;
		///every other question through funcAskOther. After the request succeeded, AttachPicked attaches the files picked.</summary>
		public static MedicalEobAsking MakeAsking(Func<OpenPmsDentalBusiness.Api.ApiQuestion,string> funcAskOther) {
			return new MedicalEobAsking(funcAskOther,
				text => MsgBox.Show(MsgBoxButtons.YesNo,text,Lan.g("MedicalEobL","Medical EOB")),
				() => PrefC.AtoZfolderUsed==DataStorageType.LocalAtoZ,
				() => MsgBox.Show(Lan.g("MedicalEobL","Claim attachments need the A to Z images folder. Attach the EOB from the claim instead.")),
				PickFile);
		}

		///<summary>After the request succeeded: the files picked during its questions attached (createClaimAttach), each failure shown.</summary>
		public static void AttachPicked(MedicalEobAsking medicalEobAsking) {
			ClaimsMedicalEob.AttachPicked(medicalEobAsking,ex => {
				if(ex is ODException) {
					MsgBox.Show(ex.Message);
					return;
				}
				FriendlyException.Show(Lan.g("MedicalEobL","The medical EOB could not be attached."),ex);
			});
		}

		private static string PickFile() {
			using OpenFileDialog openFileDialog=new OpenFileDialog();
			openFileDialog.Multiselect=false;
			openFileDialog.Title=Lan.g("MedicalEobL","Select the medical EOB");
			if(openFileDialog.ShowDialog()!=DialogResult.OK) {
				return null;
			}
			return openFileDialog.FileName;
		}

		private static void TryAttach(Func<ClaimAttach> funcAttach) {
			try {
				funcAttach();
			}
			catch(ODException ex) {
				MsgBox.Show(ex.Message);
			}
			catch(Exception ex) {
				FriendlyException.Show(Lan.g("MedicalEobL","The medical EOB could not be attached."),ex);
			}
		}
	}
}
