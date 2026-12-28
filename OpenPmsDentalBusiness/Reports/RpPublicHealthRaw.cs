// The queries of the two raw reports of Public Health, Raw Population Data and Raw Screening Data. The windows show them in the query window.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness {
	public static class RpPublicHealthRaw {
		///<summary>One row for each patient with a completed procedure or a broken appointment (an adjustment of the given types) in the dates. The date
		///and the provider belong together: those of the patient's first completed procedure in the dates; without one, those of the first of the
		///adjustments.</summary>
		public static string GetPopulationQuery(List<long> listAdjTypes,DateTime dateFrom,DateTime dateTo) {
			Meth.NoCheckMiddleTierRole();
			string adjTypes=string.Join(",",listAdjTypes.Select(x => POut.Long(x)));
			return @"SELECT patient.PatNum,COALESCE(done.ProcDate,broken.AdjDate) AS ProcDate,
				COALESCE(CONCAT(CONCAT(provider.LName,', '),provider.FName),'') AS ProvName,
				patient.County,county.CountyCode,
				site.Description AS gradeschool,site.Note AS schoolCode,patient.GradeLevel,patient.Birthdate,
				COALESCE((SELECT GROUP_CONCAT(DISTINCT CASE
						WHEN patientrace.CdcrecCode IN('"+PatientRace.DECLINE_SPECIFY_RACE_CODE+"','"+PatientRace.DECLINE_SPECIFY_ETHNICITY_CODE
							+@"') THEN 'DECLINED TO SPECIFY'
						WHEN patientrace.CdcrecCode='"+PatientRace.MULTI_RACE_CODE+@"' THEN 'MULTIRACIAL'
						ELSE COALESCE(cdcrec.Description,patientrace.CdcrecCode) END
						ORDER BY patientrace.PatientRaceNum SEPARATOR ', ')
					FROM patientrace LEFT JOIN cdcrec ON cdcrec.CdcrecCode=patientrace.CdcrecCode
					WHERE patientrace.PatNum=patient.PatNum),'') AS Race,
				patient.Gender,patient.Urgency,patient.BillingType,
				patient.PlannedIsDone,broken.NumberBroken
				FROM patient
				LEFT JOIN (
						SELECT PatNum,MIN(ProcDate) AS ProcDate,
						CAST(SUBSTRING_INDEX(GROUP_CONCAT(ProvNum ORDER BY ProcDate,ProcNum),',',1) AS SIGNED) AS ProvNum
						FROM procedurelog WHERE ProcStatus="+POut.Int((int)ProcStat.C)+" AND "+DbHelper.BetweenDates("ProcDate",dateFrom,dateTo)+@"
						GROUP BY PatNum
				) done ON done.PatNum=patient.PatNum
				LEFT JOIN (
						SELECT PatNum,COUNT(*) AS NumberBroken,MIN(AdjDate) AS AdjDate,
						CAST(SUBSTRING_INDEX(GROUP_CONCAT(ProvNum ORDER BY AdjDate,AdjNum),',',1) AS SIGNED) AS ProvNum
						FROM adjustment WHERE AdjType IN("+adjTypes+") AND "+DbHelper.BetweenDates("AdjDate",dateFrom,dateTo)+@"
						GROUP BY PatNum
				) broken ON broken.PatNum=patient.PatNum
				LEFT JOIN provider ON provider.ProvNum=COALESCE(done.ProvNum,broken.ProvNum)
				LEFT JOIN site ON site.SiteNum=patient.SiteNum
				LEFT JOIN county ON county.CountyNum=(SELECT MIN(county2.CountyNum) FROM county county2 WHERE county2.CountyName=patient.County)
				WHERE (done.PatNum IS NOT NULL OR broken.PatNum IS NOT NULL) "+Clinics.GetAndInClinics("patient.ClinicNum",Clinics.GetClinicNumsOfAll(Security.CurUser))+@"
				ORDER BY ProcDate,patient.PatNum";
		}

		///<summary>One row for each screening in the dates. A screening group keeps only the name of its site and of its county: when two have the same
		///name, the one that was entered first is shown, and the screening still has one row.</summary>
		public static string GetScreeningQuery(DateTime dateFrom,DateTime dateTo,bool isMedical) {
			Meth.NoCheckMiddleTierRole();
			string query=@"SELECT SGDate,ProvName,County,county.CountyCode,
				site.Description AS schoolName,site.Note AS schoolCode,site.PlaceService,screen.GradeLevel,Age,Birthdate,RaceOld,Gender,Urgency,";
			if(!isMedical) {
				query+="HasCaries,EarlyChildCaries,CariesExperience,ExistingSealants,NeedsSealants,MissingAllTeeth,";
			}
			return query+@"Comments
				FROM screen
				LEFT JOIN screengroup ON screengroup.ScreenGroupNum=screen.ScreenGroupNum
				LEFT JOIN site ON site.SiteNum=(SELECT MIN(site2.SiteNum) FROM site site2 WHERE site2.Description=screengroup.GradeSchool)
				LEFT JOIN county ON county.CountyNum=(SELECT MIN(county2.CountyNum) FROM county county2 WHERE county2.CountyName=screengroup.County)
				WHERE "+DbHelper.BetweenDates("SGDate",dateFrom,dateTo);
		}
	}
}
