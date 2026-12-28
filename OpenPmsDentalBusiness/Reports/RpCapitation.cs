using System;
using System.Collections.Generic;
using System.Data;
using System.Reflection;

namespace OpenPmsDentalBusiness {
	public class RpCapitation {
		///<summary>listClinicNums (Clinics.GetClinicNumsOfAll): only procedures of these clinics. Empty means no limit.</summary>
		public static DataTable GetCapitationTable(DateTime dateStart,DateTime dateEnd,string textCarrier,bool isMedicalOrClinic,List<long> listClinicNums=null) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetTable(MethodBase.GetCurrentMethod(),dateStart,dateEnd,textCarrier,isMedicalOrClinic,listClinicNums);
			}			
			string queryString=@"SELECT carrier.CarrierName,CONCAT(CONCAT(patSub.LName,', '),patSub.FName) 
				,patSub.SSN,CONCAT(CONCAT(patPat.LName,', '),patPat.FName)
				,patPat.Birthdate,procedurecode.ProcCode,procedurecode.Descript";
			if(!isMedicalOrClinic) {
				queryString+=",procedurelog.ToothNum,procedurelog.Surf";
			}
			//The fee of all units, as the write-off is and as every other report has it.
			queryString+=@",procedurelog.ProcDate,procedurelog.ProcFee*(procedurelog.UnitQty+procedurelog.BaseUnits)
				,procedurelog.ProcFee*(procedurelog.UnitQty+procedurelog.BaseUnits)-claimproc.WriteOff
				FROM procedurelog,patient AS patSub,patient AS patPat
				,insplan,inssub,carrier,procedurecode,claimproc
				WHERE procedurelog.PatNum = patPat.PatNum
				AND claimproc.InsSubNum = inssub.InsSubNum
				AND procedurelog.ProcNum = claimproc.ProcNum
				AND claimproc.PlanNum = insplan.PlanNum
				AND claimproc.Status = "+POut.Int((int)ClaimProcStatus.CapComplete)+@"
				AND claimproc.NoBillIns = 0 
				AND inssub.Subscriber = patSub.PatNum
				AND insplan.CarrierNum = carrier.CarrierNum	
				AND procedurelog.CodeNum = procedurecode.CodeNum "
				+"AND carrier.CarrierName LIKE '%"+POut.String(textCarrier)+"%' "
				+"AND procedurelog.ProcDate >= "+POut.Date(dateStart)+" "
				+"AND procedurelog.ProcDate <= "+POut.Date(dateEnd)+" "
				+"AND insplan.PlanType = 'c' "
				+"AND procedurelog.ProcStatus = "+POut.Int((int)ProcStat.C)+Clinics.GetAndInClinics("procedurelog.ClinicNum",listClinicNums)
				+" ORDER BY procedurelog.ProcDate,procedurelog.ProcNum,claimproc.ClaimProcNum";
			return ReportsComplex.RunFuncOnReportServer(() => ReportsComplex.GetTable(queryString));
		}	
	}

}
