using System;
using System.Collections.Generic;
using System.Data;
using System.Reflection;

namespace OpenPmsDentalBusiness {
	public class RpPPOwriteoff {
		///<summary>listClinicNums (Clinics.GetClinicNumsOfAll): only write-offs of these clinics. Empty means no limit.</summary>
		public static DataTable GetWriteoffTable(DateTime dateStart,DateTime dateEnd,bool isIndividual,string carrierText, PPOWriteoffDateCalc writeoffType
			,List<long> listClinicNums=null)
		{
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetTable(MethodBase.GetCurrentMethod(),dateStart,dateEnd,isIndividual,carrierText,writeoffType,listClinicNums);
			}
			string queryText="";
			string andClinics=Clinics.GetAndInClinics("claimproc.ClinicNum",listClinicNums);
			//individual
			if(isIndividual) {
				queryText="SET @DateFrom="+POut.Date(dateStart)+", @DateTo="+POut.Date(dateEnd)
				+", @CarrierName='%"+POut.String(carrierText)+"%';";
				if(writeoffType==PPOWriteoffDateCalc.InsPayDate) {
					queryText+=@"SELECT MIN(claimproc.DateCP),
					CONCAT(CONCAT(CONCAT(CONCAT(patient.LName,', '),patient.FName),' '),patient.MiddleI),
					carrier.CarrierName,
					COALESCE(GROUP_CONCAT(DISTINCT provider.Abbr ORDER BY provider.Abbr SEPARATOR ', '),''),
					SUM(claimproc.FeeBilled),
					-SUM(claimproc.WriteOff),
					SUM(claimproc.FeeBilled-claimproc.WriteOff) 'PPO Fee',
					claimproc.ClaimNum
					FROM claimproc
					INNER JOIN insplan ON claimproc.PlanNum = insplan.PlanNum 
						AND insplan.PlanType='p'
					INNER JOIN patient ON claimproc.PatNum = patient.PatNum
					INNER JOIN carrier ON carrier.CarrierNum = insplan.CarrierNum 
						AND carrier.CarrierName LIKE @CarrierName
					LEFT JOIN provider ON provider.ProvNum = claimproc.ProvNum
					WHERE claimproc.Status IN ("+(int)ClaimProcStatus.Received+","+(int)ClaimProcStatus.Supplemental+") "+andClinics+@"
					AND "+DbHelper.DtimeToDate("claimproc.DateCP")+@" >= @DateFrom
					AND "+DbHelper.DtimeToDate("claimproc.DateCP")+@" <= @DateTo
					GROUP BY claimproc.ClaimNum 
					ORDER BY MIN(claimproc.DateCP),claimproc.ClaimNum";
				}
				else if(writeoffType==PPOWriteoffDateCalc.ProcDate){//use procedure date
					queryText+=@"SELECT MIN(claimproc.ProcDate),
					CONCAT(CONCAT(CONCAT(CONCAT(patient.LName,', '),patient.FName),' '),patient.MiddleI),
					carrier.CarrierName,
					COALESCE(GROUP_CONCAT(DISTINCT provider.Abbr ORDER BY provider.Abbr SEPARATOR ', '),''),
					SUM(claimproc.FeeBilled),
					-SUM(claimproc.WriteOff),
					SUM(claimproc.FeeBilled-claimproc.WriteOff) 'PPO Fee',
					claimproc.ClaimNum
					FROM claimproc
					INNER JOIN insplan ON claimproc.PlanNum = insplan.PlanNum 
						AND insplan.PlanType='p'
					INNER JOIN patient ON claimproc.PatNum = patient.PatNum
					INNER JOIN carrier ON carrier.CarrierNum = insplan.CarrierNum 
						AND carrier.CarrierName LIKE @CarrierName
					LEFT JOIN provider ON provider.ProvNum = claimproc.ProvNum
					WHERE claimproc.Status IN ("+(int)ClaimProcStatus.Received+","+(int)ClaimProcStatus.Supplemental+","+(int)ClaimProcStatus.NotReceived+") "+andClinics+@"
					AND "+DbHelper.DtimeToDate("claimproc.ProcDate")+@" >= @DateFrom
					AND "+DbHelper.DtimeToDate("claimproc.ProcDate")+@" <= @DateTo
					GROUP BY claimproc.ClaimNum 
					ORDER BY MIN(claimproc.ProcDate),claimproc.ClaimNum";
				}
				else  {//writeoffType==PPOWriteoffDateCalc.ClaimPayDate
					queryText+=@"SELECT MIN(claimsnapshot.DateTEntry),
					CONCAT(CONCAT(CONCAT(CONCAT(patient.LName,', '),patient.FName),' '),patient.MiddleI),
					carrier.CarrierName,
					COALESCE(GROUP_CONCAT(DISTINCT provider.Abbr ORDER BY provider.Abbr SEPARATOR ', '),''),
					SUM(claimproc.FeeBilled),
					-SUM("+DbHelper.IfNull("NULLIF(claimsnapshot.WriteOff, -1)","0",false)+@"),
					SUM(IF(claimproc.Status="+(int)ClaimProcStatus.NotReceived+@",0,"+DbHelper.IfNull("NULLIF(claimsnapshot.WriteOff, -1)","0",false)+@"-claimproc.WriteOff)),
					SUM(claimproc.FeeBilled
						-IF(claimproc.Status="+(int)ClaimProcStatus.NotReceived+@","+DbHelper.IfNull("NULLIF(claimsnapshot.WriteOff, -1)","0",false)+@",claimproc.WriteOff)) 'PPO Fee',
					claimproc.ClaimNum
					FROM claimproc
					INNER JOIN insplan ON insplan.PlanNum=claimproc.PlanNum 
						AND insplan.PlanType='p'
					INNER JOIN patient ON patient.PatNum=claimproc.PatNum
					INNER JOIN carrier ON carrier.CarrierNum=insplan.CarrierNum 
						AND carrier.CarrierName LIKE @CarrierName
					LEFT JOIN provider ON provider.ProvNum=claimproc.ProvNum
					INNER JOIN claimsnapshot ON claimsnapshot.ClaimProcNum=claimproc.ClaimProcNum AND "+ClaimSnapshots.GetSqlIsFirst()+@"
						AND "+DbHelper.DtimeToDate("claimsnapshot.DateTEntry")+@" BETWEEN @DateFrom AND @DateTo
					WHERE claimproc.Status IN ("+(int)ClaimProcStatus.Received+","+(int)ClaimProcStatus.Supplemental+","+(int)ClaimProcStatus.NotReceived+") "+andClinics+@"
					GROUP BY claimproc.ClaimNum 
					ORDER BY MIN(claimsnapshot.DateTEntry),claimproc.ClaimNum";
				}
			}
			else {
				//group
				if(writeoffType==PPOWriteoffDateCalc.InsPayDate) {
					queryText="SET @DateFrom="+POut.Date(dateStart)+", @DateTo="+POut.Date(dateEnd)
						+", @CarrierName='%"+POut.String(carrierText)+"%';"
						+@"SELECT carrier.CarrierName,
						SUM(claimproc.FeeBilled),
						-SUM(claimproc.WriteOff),
						SUM(claimproc.FeeBilled-claimproc.WriteOff) 'PPO Fee',
						claimproc.ClaimNum
						FROM claimproc
						INNER JOIN insplan ON claimproc.PlanNum = insplan.PlanNum
							AND insplan.PlanType='p'
						INNER JOIN carrier ON carrier.CarrierNum = insplan.CarrierNum
							AND carrier.CarrierName LIKE @CarrierName
						WHERE claimproc.Status IN ("+(int)ClaimProcStatus.Received+","+(int)ClaimProcStatus.Supplemental+") "+andClinics+@"
						AND "+DbHelper.DtimeToDate("claimproc.DateCP")+@" >= @DateFrom
						AND "+DbHelper.DtimeToDate("claimproc.DateCP")+@" <= @DateTo
						GROUP BY carrier.CarrierNum 
						ORDER BY carrier.CarrierName";
				}
				else if(writeoffType==PPOWriteoffDateCalc.ProcDate) {
					queryText="SET @DateFrom="+POut.Date(dateStart)+", @DateTo="+POut.Date(dateEnd)
						+", @CarrierName='%"+POut.String(carrierText)+"%';"
						+@"SELECT carrier.CarrierName,
						SUM(claimproc.FeeBilled),
						-SUM(claimproc.WriteOff),
						SUM(claimproc.FeeBilled-claimproc.WriteOff) 'PPO Fee',
						claimproc.ClaimNum
						FROM claimproc
						INNER JOIN insplan ON claimproc.PlanNum = insplan.PlanNum
							AND insplan.PlanType='p'
						INNER JOIN carrier ON carrier.CarrierNum = insplan.CarrierNum
							AND carrier.CarrierName LIKE @CarrierName
						WHERE claimproc.Status IN ("+(int)ClaimProcStatus.Received+","+(int)ClaimProcStatus.Supplemental+","+(int)ClaimProcStatus.NotReceived+") "+andClinics+@"
						AND "+DbHelper.DtimeToDate("claimproc.ProcDate")+@" >= @DateFrom
						AND "+DbHelper.DtimeToDate("claimproc.ProcDate")+@" <= @DateTo
						GROUP BY carrier.CarrierNum 
						ORDER BY carrier.CarrierName";
				}
				else {	// writeoffType==PPOWriteoffDateCalc.ClaimPayDate
					queryText="SET @DateFrom="+POut.Date(dateStart)+", @DateTo="+POut.Date(dateEnd)
						+", @CarrierName='%"+POut.String(carrierText)+"%';"
						+@"SELECT carrier.CarrierName,
						SUM(claimproc.FeeBilled),
						-SUM("+DbHelper.IfNull("NULLIF(claimsnapshot.WriteOff, -1)","0",false)+@"),
						SUM(IF(claimproc.Status="+(int)ClaimProcStatus.NotReceived+@",0,"+DbHelper.IfNull("NULLIF(claimsnapshot.WriteOff, -1)","0",false)+@"-claimproc.WriteOff)),
						SUM(claimproc.FeeBilled
							-IF(claimproc.Status="+(int)ClaimProcStatus.NotReceived+@","+DbHelper.IfNull("NULLIF(claimsnapshot.WriteOff, -1)","0",false)+@",claimproc.WriteOff)) 'PPO Fee',
						claimproc.ClaimNum
						FROM claimproc
						INNER JOIN insplan on claimproc.PlanNum = insplan.PlanNum
							AND insplan.PlanType='p'
						INNER JOIN carrier on carrier.CarrierNum = insplan.CarrierNum
							AND carrier.CarrierName LIKE @CarrierName						
						INNER JOIN claimsnapshot on claimsnapshot.ClaimProcNum=claimproc.ClaimProcNum AND "+ClaimSnapshots.GetSqlIsFirst()+@"
							AND "+DbHelper.DtimeToDate("claimsnapshot.DateTEntry")+@" >= @DateFrom
							AND "+DbHelper.DtimeToDate("claimsnapshot.DateTEntry")+@" <= @DateTo
						WHERE claimproc.Status IN ("+(int)ClaimProcStatus.Received+","+(int)ClaimProcStatus.Supplemental+","+(int)ClaimProcStatus.NotReceived+") "+andClinics+@"
						GROUP BY carrier.CarrierNum 
						ORDER BY carrier.CarrierName";
				}
			}
			return ReportsComplex.RunFuncOnReportServer(() => ReportsComplex.GetTable(queryText));
		}	
	}

}
