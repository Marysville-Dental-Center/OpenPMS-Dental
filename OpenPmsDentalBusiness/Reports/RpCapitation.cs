using System;
using System.Collections.Generic;
using System.Data;
using System.Reflection;

namespace OpenPmsDentalBusiness {
	public class RpCapitation {
		///<summary>listClinicNums (Clinics.GetClinicNumsOfAll): only procedures of these clinics. Empty means no limit. The subscriber's Social Security number is masked, on the page, on paper and
		///in a file, for a user without the right to see it.</summary>
		public static DataTable GetCapitationTable(DateTime dateStart,DateTime dateEnd,string textCarrier,bool isMedicalOrClinic,List<long> listClinicNums=null) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetTable(MethodBase.GetCurrentMethod(),dateStart,dateEnd,textCarrier,isMedicalOrClinic,listClinicNums);
			}			
			string queryString=@"SELECT carrier.CarrierName,"+DbHelper.NameLF("patSub")+@" 
				,patSub.SSN,"+DbHelper.NameLF("patPat")+@"
				,patPat.Birthdate,procedurecode.ProcCode,procedurecode.Descript";
			if(!isMedicalOrClinic) {
				queryString+=",procedurelog.ToothNum,procedurelog.Surf";
			}
			//The fee of all units, as the write-off is and as every other report has it.
			queryString+=@",procedurelog.ProcDate,procedurelog.ProcFee*(procedurelog.UnitQty+procedurelog.BaseUnits)
				,procedurelog.ProcFee*(procedurelog.UnitQty+procedurelog.BaseUnits)-claimproc.WriteOff
				FROM claimproc
				INNER JOIN procedurelog ON procedurelog.ProcNum = claimproc.ProcNum
				LEFT JOIN procedurecode ON procedurecode.CodeNum = procedurelog.CodeNum
				INNER JOIN insplan ON insplan.PlanNum = claimproc.PlanNum
				INNER JOIN carrier ON carrier.CarrierNum = insplan.CarrierNum
				LEFT JOIN inssub ON inssub.InsSubNum = claimproc.InsSubNum /*a procedure whose code, patient, subscription or subscriber is gone stays, without the name*/
				LEFT JOIN patient patSub ON patSub.PatNum = inssub.Subscriber
				LEFT JOIN patient patPat ON patPat.PatNum = procedurelog.PatNum
				WHERE claimproc.Status = "+POut.Int((int)ClaimProcStatus.CapComplete)+@"
				AND claimproc.NoBillIns = 0 "
				+"AND carrier.CarrierName LIKE '%"+POut.String(textCarrier)+"%' "
				+"AND procedurelog.ProcDate >= "+POut.Date(dateStart)+" "
				+"AND procedurelog.ProcDate <= "+POut.Date(dateEnd)+" "
				+"AND insplan.PlanType = 'c' "
				+"AND procedurelog.ProcStatus = "+POut.Int((int)ProcStat.C)+Clinics.GetAndInClinics("procedurelog.ClinicNum",listClinicNums)
				+" ORDER BY procedurelog.ProcDate,procedurelog.ProcNum,claimproc.ClaimProcNum";
			DataTable table=ReportsComplex.RunFuncOnReportServer(() => ReportsComplex.GetTable(queryString));
			if(!Security.IsAuthorized(EnumPermType.PatientSSNView,true)) {
				foreach(DataRow row in table.Rows) {
					row["SSN"]=MaskSSN(row["SSN"].ToString());
				}
			}
			return table;
		}	

		///<summary>The number in the form in which it is stored: every character is an x but for the last four digits and the dashes. One of fewer than five characters is masked whole.</summary>
		private static string MaskSSN(string ssn) {
			if(ssn.Length<5) {
				return new string('x',ssn.Length);
			}
			char[] arrayChars=ssn.ToCharArray();
			int countDigits=0;
			for(int i=arrayChars.Length-1;i>=0;i--) {
				if(char.IsDigit(arrayChars[i]) && countDigits<4) {
					countDigits++;
				}
				else if(arrayChars[i]!='-') {
					arrayChars[i]='x';
				}
			}
			return new string(arrayChars);
		}
	}

}
