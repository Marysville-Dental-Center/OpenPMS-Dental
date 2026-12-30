using System;
using System.Collections.Generic;
using System.Data;
using System.Reflection;
using DataConnectionBase;

namespace OpenPmsDentalBusiness {
	public class RpClaimNotSent {

		public static DataTable GetClaimsNotSent(DateTime fromDate,DateTime toDate,List<long> listClinicNums
			,bool hasClaimTypeExpanded,ClaimNotSentStatuses claimStatusFilter) 
		{
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetTable(MethodBase.GetCurrentMethod(),fromDate,toDate,listClinicNums
					,hasClaimTypeExpanded,claimStatusFilter);
			}
			bool hasClinicsEnabled=ReportsComplex.RunFuncOnReportServer(() => Prefs.HasClinicsEnabledNoCache);
			string command="";
			string whereClin="";
			string claimFilter="";
			if(hasClinicsEnabled && listClinicNums.Count>0) {//construct the IN statement for all of the selected clinics
				whereClin+=Clinics.GetAndInClinics("claim.ClinicNum",listClinicNums);
			}
			if(hasClinicsEnabled) {
				command="SELECT clinic.Abbr AS 'Clinic',";
			}
			else {
				command="SELECT ";
			}
			if(hasClaimTypeExpanded) {
				command+="claim.DateService,(CASE WHEN claim.ClaimType='P' THEN 'Primary' WHEN claim.ClaimType='S' THEN 'Secondary' "
				+"WHEN claim.ClaimType='Cap' THEN 'Capitation' ELSE claim.ClaimType END) AS ClaimType,";
			}
			else {
				command+="claim.DateService,claim.ClaimType,";
			}
			//Claim statuses of Unsent, Hold until pri, and Waiting are considered for "All" in this report.
			string claimStatusAll="AND claim.ClaimStatus IN ('U','H','W','I')";
			switch(claimStatusFilter) {
				case ClaimNotSentStatuses.Primary:
					claimFilter="AND claim.ClaimType='P' "+claimStatusAll;
					break;
				case ClaimNotSentStatuses.Secondary:
					claimFilter="AND claim.ClaimType='S' "+claimStatusAll;
					break;
				case ClaimNotSentStatuses.Holding:
					claimFilter="AND claim.ClaimStatus IN('H','I')";
					break;
				default://All
					claimFilter+=claimStatusAll;
					break;
			}
			string clinJoin="";
			if(hasClinicsEnabled) {
				clinJoin=" LEFT JOIN clinic ON clinic.ClinicNum=claim.ClinicNum";
			}
			command+="(CASE WHEN claim.ClaimStatus='U' THEN 'Unsent' WHEN "
				+"claim.ClaimStatus='H' THEN 'Hold' WHEN claim.ClaimStatus='I' THEN 'InProc' WHEN claim.ClaimStatus='W' THEN 'WaitQ' ELSE claim.ClaimStatus END) AS ClaimStatus, "
				+DbHelper.NameLFM("patient")+" as 'Patient Name',carrier.CarrierName"
				+",claim.ClaimFee,"
				//One code for each procedure: a procedure can have several claimprocs on a claim (a supplemental payment, for example).
				+"(SELECT GROUP_CONCAT(proccode.ProcCode ORDER BY proc.ProcDate,proccode.ProcCode,proc.ProcNum SEPARATOR ', ') "
				+"FROM procedurelog proc INNER JOIN procedurecode proccode ON proccode.CodeNum=proc.CodeNum "
				+"WHERE proc.ProcNum IN (SELECT cp.ProcNum FROM claimproc cp WHERE cp.ClaimNum=claim.ClaimNum)) ProcCodes,claim.ClaimNum,claim.PatNum "
				//LEFT JOIN: a claim whose patient or plan is gone stays, with its money and without the name.
				+"FROM claim"
				+" LEFT JOIN patient ON patient.PatNum=claim.PatNum"
				+" INNER JOIN claimproc ON claimproc.ClaimNum=claim.ClaimNum"
				+" INNER JOIN procedurelog ON procedurelog.ProcNum=claimproc.ProcNum"
				+" LEFT JOIN procedurecode ON procedurecode.CodeNum=procedurelog.CodeNum"
				+" LEFT JOIN insplan ON insplan.PlanNum=claim.PlanNum"
				+" LEFT JOIN carrier ON carrier.CarrierNum=insplan.CarrierNum"
				+clinJoin
				+" WHERE claim.DateService >= "+POut.Date(fromDate)
				+" AND claim.DateService <= "+POut.Date(toDate)
				+whereClin
				+claimFilter
				+" GROUP BY claim.ClaimNum";
			if(DataConnection.DBtype==DatabaseType.Oracle) {
				command+=",claim.Status,patient.LName,patient.FName,patient.MiddleI,carrier.CarrierName,claim.ClaimFee,claim.ClaimNum,claim.PatNum";
			}
			command+=" ORDER BY claim.DateService,claim.ClaimNum";
			return ReportsComplex.RunFuncOnReportServer(() => Db.GetTable(command));
		}
	}
}
