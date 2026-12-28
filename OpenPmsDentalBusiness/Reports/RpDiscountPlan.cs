using System;
using System.Collections.Generic;
using System.Data;
using System.Text;
using System.Reflection;

namespace OpenPmsDentalBusiness {
	public class RpDiscountPlan {
		///<summary>Gets a table of data using low permissions. listClinicNums (Clinics.GetClinicNumsOfAll): only patients of these clinics. Empty means no limit.</summary>
		public static DataTable GetTable(string description,List<long> listClinicNums=null) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetTable(MethodBase.GetCurrentMethod(),description,listClinicNums);
			}
			//LEFT JOIN: a plan is in the report also when its fee schedule or its adjustment type is gone.
			string query="SELECT discountplan.Description, COALESCE(feesched.Description,'') FeeSched, COALESCE(definition.ItemName,'') AdjType,"+
				" discountplansub.DateEffective DateEffective, discountplansub.DateTerm DateTerm,"+
				" CONCAT(CONCAT(CONCAT(CONCAT(patient.LName,', '),patient.FName),' '),patient.MiddleI) PatientName"+
				" FROM discountplan"+
				" LEFT JOIN feesched ON feesched.FeeSchedNum=discountplan.FeeSchedNum"+
				" LEFT JOIN definition ON definition.DefNum=discountplan.DefNum"+
				" INNER JOIN discountplansub ON discountplansub.DiscountPlanNum=discountplan.DiscountPlanNum"+
				" INNER JOIN patient ON patient.PatNum=discountplansub.PatNum"+
				" WHERE discountplan.Description LIKE '%"+POut.String(description)+"%'"+Clinics.GetAndInClinics("patient.ClinicNum",listClinicNums)+
				" ORDER BY discountplan.Description,patient.LName,patient.FName,patient.MiddleI";
			return ReportsComplex.RunFuncOnReportServer(() => ReportsComplex.GetTable(query));
		}
	}
}
