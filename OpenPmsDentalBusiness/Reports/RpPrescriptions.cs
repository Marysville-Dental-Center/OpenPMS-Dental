using System;
using System.Collections.Generic;
using System.Data;
using System.Reflection;

namespace OpenPmsDentalBusiness {
	public class RpPrescriptions {
		///<summary>listClinicNums (Clinics.GetClinicNumsOfAll): only patients of these clinics. Empty means no limit.</summary>
		public static DataTable GetPrescriptionTable(bool isRadioPatient, string inputText,List<long> listClinicNums=null) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetTable(MethodBase.GetCurrentMethod(),isRadioPatient,inputText,listClinicNums);
			}
			string query="SELECT CONCAT(CONCAT(CONCAT(CONCAT(patient.LName,', '),patient.FName),"+
				"' '),patient.MiddleI),rxpat.rxdate,"
				+"rxpat.drug,rxpat.sig,rxpat.disp,provider.abbr FROM rxpat "
				+"INNER JOIN patient ON patient.patnum=rxpat.patnum "
				+"LEFT JOIN provider ON provider.provnum=rxpat.provnum "//a prescription whose provider is not in the database is shown too
				+"WHERE TRUE "+Clinics.GetAndInClinics("patient.ClinicNum",listClinicNums);
			if(isRadioPatient){
				query+="AND patient.lname like '"+POut.String(inputText)+"%'"
	        +" ORDER BY patient.lname,patient.fname,rxpat.rxdate";		
			}
			else{
				query+="AND rxpat.drug like '"+POut.String(inputText)+"%'"
			    +" ORDER BY patient.lname,rxpat.drug,rxpat.rxdate";
			}
			return ReportsComplex.RunFuncOnReportServer(() => ReportsComplex.GetTable(query));
		}	
	}

}
