// READS-G10: the answers of the ortho windows (READS-ORTHO), by the rules of the specification and with questions of its own to the database, not the program's.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using MySqlConnector;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;

namespace ApiTrialTests.Reads {
	public sealed partial class ReadsStandIn {
		///<summary>Null: none of these.</summary>
		private JsonObject? AnswerOrtho(MySqlConnection mySqlConnection,ApiOperation apiOperation,string path,Dictionary<string,string> dictQuery) {
			long GetKey() => long.Parse(path.Split('/')[2],CultureInfo.InvariantCulture);
			return apiOperation==ApiOperations.ListOrthoAutoClaims ? MakeOrthoClaims(mySqlConnection,dictQuery)
				: apiOperation==ApiOperations.GetOrthoCaseEdit ? MakeOrthoCase(mySqlConnection,GetKey())
				: apiOperation==ApiOperations.GetOrthoChartWindow ? MakeOrthoChart(mySqlConnection,GetKey(),dictQuery) : null;
		}

		private static string GetPref(MySqlConnection mySqlConnection,string name) {
			return (string)GetTable(mySqlConnection,"SELECT ValueString FROM preference WHERE PrefName='"+name+"'").Rows[0][0];
		}

		private static decimal ToAmount(object value) {
			return Convert.ToDecimal(value,CultureInfo.InvariantCulture);
		}

		///<summary>The first completed banding of the patient, by the practice's codes for it, or by D8080 and D8090 when it has none.</summary>
		private static DataRow? GetBanding(MySqlConnection mySqlConnection,long patNum) {
			string codes=GetPref(mySqlConnection,"OrthoPlacementProcsList");
			return GetTable(mySqlConnection,"SELECT ProcDate,ProvNum,ClinicNum FROM procedurelog WHERE PatNum="+patNum+" AND ProcStatus="+(int)ProcStat.C+" AND CodeNum IN ("
				+(codes=="" ? "SELECT CodeNum FROM procedurecode WHERE ProcCode LIKE 'D8080%' OR ProcCode LIKE 'D8090%'" : codes)+") ORDER BY ProcDate,ProcNum LIMIT 1").Select().FirstOrDefault();
		}

		private static int GetMonths(MySqlConnection mySqlConnection,long patNum) {
			List<long> listMonths=GetNums(mySqlConnection,"SELECT OrthoMonthsTreatOverride FROM patientnote WHERE PatNum="+patNum+" AND OrthoMonthsTreatOverride!=-1");
			return listMonths.Count>0 ? (int)listMonths[0] : int.Parse(GetPref(mySqlConnection,"OrthoDefaultMonthsTreat"),CultureInfo.InvariantCulture);
		}

		#region Automatic Ortho Claims
		private JsonObject MakeOrthoClaims(MySqlConnection mySqlConnection,Dictionary<string,string> dictQuery) {
			List<JsonObject> listItems=new List<JsonObject>();
			List<long> listClinicNumsUser=GetNums(mySqlConnection,"SELECT ClinicNum FROM userclinic WHERE UserNum="+_userNum+" UNION SELECT ClinicNum FROM userod WHERE UserNum="+_userNum+" UNION SELECT 0");
			foreach(DataRow row in GetTable(mySqlConnection,"SELECT patplan.PatPlanNum,patplan.PatNum,patplan.Ordinal,patplan.InsSubNum,patplan.OrthoAutoNextClaimDate,patplan.OrthoAutoFeeBilledOverride,LName,FName,MiddleI,Preferred,"
				+"insplan.PlanNum,insplan.OrthoAutoProcCodeNumOverride,insplan.OrthoAutoFeeBilled,CarrierName FROM patplan,patient,inssub,insplan,carrier WHERE patient.PatNum=patplan.PatNum AND inssub.InsSubNum=patplan.InsSubNum "
				+"AND insplan.PlanNum=inssub.PlanNum AND carrier.CarrierNum=insplan.CarrierNum AND insplan.OrthoType="+(int)OrthoClaimType.InitialPlusPeriodic+" AND Ordinal<=2 AND Ordinal>=1 AND YEAR(OrthoAutoNextClaimDate)>1880 "
				+"AND DATEDIFF(OrthoAutoNextClaimDate,CURDATE())<=0 ORDER BY LName,FName,patplan.PatNum,Ordinal").Rows)
			{
				long patNum=ToNum(row["PatNum"]);
				DataRow? rowBanding=GetBanding(mySqlConnection,patNum);
				long clinicNum=rowBanding==null ? 0 : Math.Max(0,ToNum(rowBanding["ClinicNum"]));
				if(dictQuery.ContainsKey("ClinicNums") ? !GetList(dictQuery,"ClinicNums").Contains(clinicNum) : IsLimited(mySqlConnection) && !listClinicNumsUser.Contains(clinicNum)) {
					continue;
				}
				long codeNum=ToNum(row["OrthoAutoProcCodeNumOverride"])!=0 ? ToNum(row["OrthoAutoProcCodeNumOverride"]) : long.Parse(GetPref(mySqlConnection,"OrthoAutoProcCodeNum"),CultureInfo.InvariantCulture);
				string whereOnClaim=" FROM claim WHERE PatNum="+patNum+" AND InsSubNum="+ToNum(row["InsSubNum"])+" AND ClaimNum IN (SELECT ClaimNum FROM claimproc,procedurelog WHERE procedurelog.ProcNum=claimproc.ProcNum AND CodeNum="+codeNum;
				DataRow rowSent=GetTable(mySqlConnection,"SELECT COUNT(*) AS Sent,MAX(DateSent) AS LastSent"+whereOnClaim+") AND ClaimStatus IN ('S','R')").Rows[0];
				string dayDue="'"+ToDate((DateTime)row["OrthoAutoNextClaimDate"])+"'";
				List<long> listProcNums=GetNums(mySqlConnection,"SELECT ProcNum FROM procedurelog WHERE PatNum="+patNum+" AND CodeNum="+codeNum+" AND ProcDate="+dayDue+" AND ProcFee=0 AND ProcStatus="+(int)ProcStat.C
					+" AND ProcNum NOT IN (SELECT ProcNum FROM claimproc WHERE ClaimNum!=0) ORDER BY ProcNum LIMIT 1");
				decimal feeOwn=ToAmount(row["OrthoAutoFeeBilledOverride"]);
				listItems.Add(new JsonObject { ["PatPlanNum"]=ToNum(row["PatPlanNum"]),["ETag"]="\"sample\"",["PatNum"]=patNum,["LName"]=(string)row["LName"],["FName"]=(string)row["FName"],["MiddleI"]=(string)row["MiddleI"],
					["Preferred"]=(string)row["Preferred"],["Ordinal"]=ToNum(row["Ordinal"]),["InsSubNum"]=ToNum(row["InsSubNum"]),["PlanNum"]=ToNum(row["PlanNum"]),["CarrierName"]=(string)row["CarrierName"],
					["OrthoAutoNextClaimDate"]=ToDate((DateTime)row["OrthoAutoNextClaimDate"]),["MonthsTreat"]=GetMonths(mySqlConnection,patNum),["CodeNum"]=ToKey(codeNum),
					["DateBanding"]=rowBanding==null ? null : ToDateOrNull(rowBanding["ProcDate"]),["ProvNum"]=rowBanding==null ? null : ToKey(ToNum(rowBanding["ProvNum"])),["ClinicNum"]=ToKey(clinicNum),
					["SentCount"]=ToNum(rowSent["Sent"]),["DateLastSent"]=ToDateOrNull(rowSent["LastSent"]),["FeeBilled"]=feeOwn==-1 ? ToAmount(row["OrthoAutoFeeBilled"]) : feeOwn,
					["HasClaim"]=GetNums(mySqlConnection,"SELECT COUNT(*)"+whereOnClaim+" AND procedurelog.ProcDate="+dayDue+")")[0]>0,["ProcNum"]=listProcNums.Count==0 ? (long?)null : listProcNums[0] });
			}
			int offset=dictQuery.TryGetValue("Offset",out string? text) ? int.Parse(text,CultureInfo.InvariantCulture) : 0;
			List<JsonObject> listPage=listItems.Skip(offset).Take(ROWS_PAGE_ORTHO).ToList();
			return new JsonObject { ["Items"]=ToArray(listPage),["Count"]=listItems.Count,["Next"]=offset+listPage.Count<listItems.Count ? "/api/v1/patplans/OrthoDue?Offset="+(offset+listPage.Count) : null,
				["Covers"]=MakePatNums(listPage.Select(x => (long)x["PatNum"]!)),["ServerDateTime"]="2026-12-01T00:00:00Z" };
		}

		///<summary>So few that the list of the scratch database comes in two answers.</summary>
		private const int ROWS_PAGE_ORTHO=2;
		#endregion Automatic Ortho Claims

		#region Edit Ortho Case
		private static JsonObject MakeOrthoCase(MySqlConnection mySqlConnection,long orthoCaseNum) {
			DataRow? row=GetTable(mySqlConnection,"SELECT * FROM orthocase WHERE OrthoCaseNum="+orthoCaseNum).Select().FirstOrDefault();
			if(row==null) {
				return MakeGone();
			}
			long GetLinked(OrthoPlanLinkType orthoPlanLinkType) => GetNums(mySqlConnection,"SELECT FKey FROM orthoplanlink WHERE OrthoCaseNum="+orthoCaseNum+" AND LinkType="+(int)orthoPlanLinkType
				+" ORDER BY OrthoPlanLinkNum LIMIT 1").FirstOrDefault();
			DataRow? rowSchedule=GetTable(mySqlConnection,"SELECT * FROM orthoschedule WHERE OrthoScheduleNum="+GetLinked(OrthoPlanLinkType.OrthoSchedule)).Select().FirstOrDefault();
			long patNum=ToNum(row["PatNum"]);
			return new JsonObject { ["PatNum"]=patNum,["RowETag"]="\"sample\"",
				["OrthoCase"]=new JsonObject { ["OrthoCaseNum"]=orthoCaseNum,["PatNum"]=patNum,["ProvNum"]=ToKey(ToNum(row["ProvNum"])),["ClinicNum"]=ToClinic(ToNum(row["ClinicNum"])),["Fee"]=ToAmount(row["Fee"]),
					["FeeInsPrimary"]=ToAmount(row["FeeInsPrimary"]),["FeeInsSecondary"]=ToAmount(row["FeeInsSecondary"]),["FeePat"]=ToAmount(row["FeePat"]),["BandingDate"]=ToDateOrNull(row["BandingDate"]),
					["DebondDate"]=ToDateOrNull(row["DebondDate"]),["DebondDateExpected"]=ToDateOrNull(row["DebondDateExpected"]),["IsTransfer"]=ToNum(row["IsTransfer"])!=0,["OrthoType"]=ToKey(ToNum(row["OrthoType"])),
					["IsActive"]=ToNum(row["IsActive"])!=0 },
				["Schedule"]=rowSchedule==null ? null : new JsonObject { ["OrthoScheduleNum"]=ToNum(rowSchedule["OrthoScheduleNum"]),["BandingAmount"]=ToAmount(rowSchedule["BandingAmount"]),
					["VisitAmount"]=ToAmount(rowSchedule["VisitAmount"]),["DebondAmount"]=ToAmount(rowSchedule["DebondAmount"]),["BandingDateOverride"]=ToDateOrNull(rowSchedule["BandingDateOverride"]),
					["DebondDateOverride"]=ToDateOrNull(rowSchedule["DebondDateOverride"]),["IsActive"]=ToNum(rowSchedule["IsActive"])!=0 },
				["Procedures"]=ToArray(GetTable(mySqlConnection,"SELECT OrthoProcLinkNum,ProcLinkType,ProcNum,ProcDate,ProcStatus,CodeNum,AptNum,ProcFee*GREATEST(1,UnitQty+BaseUnits) AS Fee FROM orthoproclink "
					+"INNER JOIN procedurelog USING (ProcNum) WHERE OrthoCaseNum="+orthoCaseNum+" ORDER BY OrthoProcLinkNum").Select()
					.Select(x => new JsonObject { ["OrthoProcLinkNum"]=ToNum(x["OrthoProcLinkNum"]),["ProcLinkType"]=((OrthoProcType)ToNum(x["ProcLinkType"])).ToString(),["ProcNum"]=ToNum(x["ProcNum"]),
						["ProcDate"]=ToDateOrNull(x["ProcDate"]),["ProcStatus"]=((ProcStat)ToNum(x["ProcStatus"])).ToString(),["CodeNum"]=ToNum(x["CodeNum"]),["Fee"]=ToAmount(x["Fee"]),["AptNum"]=ToKey(ToNum(x["AptNum"])) })),
				["PayPlanNum"]=ToKey(GetLinked(OrthoPlanLinkType.PatPayPlan)),["PayPlan"]=null,//the window asks for it when its button is pressed
				["HasSecondaryInsurance"]=GetNums(mySqlConnection,"SELECT COUNT(*) FROM patplan WHERE PatNum="+patNum)[0]>1,["Covers"]=MakePatNums(new[] { patNum }) };
		}
		#endregion Edit Ortho Case

		#region Ortho Chart
		private static JsonObject MakeOrthoChart(MySqlConnection mySqlConnection,long patNum,Dictionary<string,string> dictQuery) {
			DataRow? row=GetTable(mySqlConnection,"SELECT PatNum,LName,FName,MiddleI,Preferred,Guarantor,PriProv,ClinicNum,PatStatus,"+GetIsInSuperFamily(patNum)+" FROM patient WHERE PatNum="+patNum).Select().FirstOrDefault();
			if(row==null) {
				return MakeGone();
			}
			long userNumLocked=GetNums(mySqlConnection,"SELECT UserNumOrthoLocked FROM patientnote WHERE PatNum="+patNum).FirstOrDefault();
			ILookup<long,DataRow> lookupCells=GetTable(mySqlConnection,"SELECT orthochart.* FROM orthochart INNER JOIN orthochartrow USING (OrthoChartRowNum) WHERE orthochartrow.PatNum="+patNum+" ORDER BY OrthoChartNum").Select()
				.ToLookup(x => ToNum(x["OrthoChartRowNum"]));
			JsonObject jsonObject=new JsonObject { ["PatNum"]=patNum,
				["Patient"]=new JsonObject { ["PatNum"]=patNum,["LName"]=(string)row["LName"],["FName"]=(string)row["FName"],["MiddleI"]=(string)row["MiddleI"],["Preferred"]=(string)row["Preferred"],
					["Guarantor"]=ToNum(row["Guarantor"]),["PriProv"]=ToKey(ToNum(row["PriProv"])),["ClinicNum"]=ToClinic(ToNum(row["ClinicNum"])),["PatStatus"]=((PatientStatus)ToNum(row["PatStatus"])).ToString(),
					["IsInFamily"]=true,["IsInSuperFamily"]=ToNum(row["IsInSuperFamily"])!=0,["IsMerged"]=GetNums(mySqlConnection,"SELECT COUNT(*) FROM patientlink WHERE LinkType="+(int)PatientLinkType.Merge+" AND PatNumFrom="+patNum)[0]>0 },
				["Lock"]=new JsonObject { ["PatNum"]=patNum,["Holder"]=userNumLocked==0 ? "Free" : userNumLocked==PatientNotes.ORTHO_LOCK_SAME_USER_TAKEOVER ? "SameUserTakeover"
					: userNumLocked==PatientNotes.ORTHO_LOCK_LOCAL_SWITCH ? "LocalSwitch" : "User",["UserNum"]=userNumLocked>0 ? (long?)userNumLocked : null },
				["Rows"]=ToArray(GetTable(mySqlConnection,"SELECT * FROM orthochartrow WHERE PatNum="+patNum+" ORDER BY DateTimeService,OrthoChartRowNum").Select().Select(x => new JsonObject {
					["OrthoChartRowNum"]=ToNum(x["OrthoChartRowNum"]),["PatNum"]=patNum,["DateTimeService"]=new DateTimeOffset((DateTime)x["DateTimeService"]).ToString("yyyy-MM-ddTHH:mm:sszzz",CultureInfo.InvariantCulture),
					["UserNum"]=ToKey(ToNum(x["UserNum"])),["ProvNum"]=ToKey(ToNum(x["ProvNum"])),["Signature"]=(string)x["Signature"],
					["Cells"]=ToArray(lookupCells[ToNum(x["OrthoChartRowNum"])].Select(y => new JsonObject { ["OrthoChartNum"]=ToNum(y["OrthoChartNum"]),["OrthoChartRowNum"]=ToNum(y["OrthoChartRowNum"]),["PatNum"]=patNum,
						["FieldName"]=(string)y["FieldName"],["FieldValue"]=(string)y["FieldValue"] })) })),
				["PatFields"]=ToArray(GetRows<PatField>(mySqlConnection,"SELECT * FROM patfield WHERE PatNum="+patNum+" ORDER BY PatFieldNum").Select(x => ApiRowValues.ToJson(ApiRowTables.Get<PatField>(),x))) };
			if(GetTexts(dictQuery,"Parts").Contains("Ortho")) {
				DataRow? rowBanding=GetBanding(mySqlConnection,patNum);
				object? datePlaced=GetTable(mySqlConnection,"SELECT DateOrthoPlacementOverride FROM patientnote WHERE PatNum="+patNum).Select().FirstOrDefault()?[0];
				jsonObject["Ortho"]=new JsonObject { ["DateFirstProc"]=ToDateOrNull(datePlaced??DBNull.Value)??(rowBanding==null ? null : ToDateOrNull(rowBanding["ProcDate"])),["MonthsInTreatment"]=null,
					["MonthsTotal"]=GetMonths(mySqlConnection,patNum) };
			}
			return jsonObject;
		}

		private static string[] GetTexts(Dictionary<string,string> dictQuery,string name) {
			return dictQuery.TryGetValue(name,out string? values) ? values.Split(',') : Array.Empty<string>();
		}
		#endregion Ortho Chart
	}
}
