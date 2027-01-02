using System;
using System.Collections.Generic;
using System.Text;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Clinical;

namespace OpenPmsDental {
	public class RxAlertL {
		///<summary>Returns false if user does not wish to continue after seeing alert.</summary>
		public static bool DisplayAlerts(long patNum,long rxDefNum) {
			return DisplayAlerts(RxAlertOfPatient.Get(patNum,rxDefNum));
		}

		///<summary>Of the medications' alerts only those of high significance, when the practice wants no others.</summary>
		public static List<RxAlertOfPatient> GetShown(List<RxAlertOfPatient> listRxAlertsAll) {
			bool showHighSigOnly=PrefC.GetBool(PrefName.EhrRxAlertHighSeverity);
			return listRxAlertsAll.FindAll(x => !showHighSigOnly || x.Kind!=RxAlertKind.Medication || x.IsHighSignificance);
		}

		///<summary>For a caller that has read them (RxAlertOfPatient.Get).</summary>
		public static bool DisplayAlerts(List<RxAlertOfPatient> listRxAlertsAll) {
			List<RxAlertOfPatient> listRxAlertOfPatients=GetShown(listRxAlertsAll);
			List<string> GetNames(RxAlertKind rxAlertKind) => listRxAlertOfPatients.FindAll(x => x.Kind==rxAlertKind && x.Message=="")
				.ConvertAll(x => x.Kind==RxAlertKind.Allergy && x.Name=="" ? Lan.g("Sheets","(an allergy without a name in the list)") : x.Name);//never left out
			List<string> listDiseaseMatches=GetNames(RxAlertKind.Problem);
			List<string> listAllergiesMatches=GetNames(RxAlertKind.Allergy);
			List<string> listMedicationsMatches=GetNames(RxAlertKind.Medication);
			List<string> listCustomMessages=listRxAlertOfPatients.FindAll(x => x.Message!="").ConvertAll(x => x.Message);
			//these matches do not include ones that have custom messages.
			if(listDiseaseMatches.Count==0
				&& listAllergiesMatches.Count==0
				&& listMedicationsMatches.Count==0)
			{
				for(int i=0;i<listCustomMessages.Count;i++){
					if(MessageBox.Show(listCustomMessages[i]+"\r\n"+Lan.g("RxAlertL","Continue anyway?"),"Alert",MessageBoxButtons.OKCancel,MessageBoxIcon.Exclamation)!=DialogResult.OK){
						return false;
					}
				}
				return true;
			}
			string alertStr="";
			for(int i=0;i<listDiseaseMatches.Count;i++) {
				if(i==0) {
					alertStr+=Lan.g("RxAlertL","This patient has the following medical problems: ");
				}
				alertStr+=listDiseaseMatches[i];
				if((i+1)==listDiseaseMatches.Count) {
					alertStr+=".\r\n";
				}
				else {
					alertStr+=", ";
				}
			}
			for(int i=0;i<listAllergiesMatches.Count;i++) {
				if(i==0 && listDiseaseMatches.Count>0) {
					alertStr+="and the following allergies: ";
				}
				else if(i==0) {
					alertStr=Lan.g("RxAlertL","This patient has the following allergies: ");
				}
				alertStr+=listAllergiesMatches[i];
				if((i+1)==listAllergiesMatches.Count) {
					alertStr+=".\r\n";
				}
				else {
					alertStr+=", ";
				}
			}
			for(int i=0;i<listMedicationsMatches.Count;i++) {
				if(i==0 && (listDiseaseMatches.Count>0 || listAllergiesMatches.Count>0)) {
					alertStr+="and is taking the following medications: ";
				}
				else if(i==0) {
					alertStr=Lan.g("RxAlertL","This patient is taking the following medications: ");
				}
				alertStr+=listMedicationsMatches[i];
				if((i+1)==listMedicationsMatches.Count) {
					alertStr+=".\r\n";
				}
				else {
					alertStr+=", ";
				}
			}
			alertStr+="\r\n"+Lan.g("RxAlertL","Continue anyway?");
			if(MessageBox.Show(alertStr,"Alert",MessageBoxButtons.OKCancel,MessageBoxIcon.Exclamation)!=DialogResult.OK) {
				return false;
			}
			for(int i=0;i<listCustomMessages.Count;i++){
				if(MessageBox.Show(listCustomMessages[i]+"\r\n"+Lan.g("RxAlertL","Continue anyway?"),"Alert",MessageBoxButtons.OKCancel,MessageBoxIcon.Exclamation)!=DialogResult.OK){
					return false;
				}
			}
			return true;
		}






	}
}
