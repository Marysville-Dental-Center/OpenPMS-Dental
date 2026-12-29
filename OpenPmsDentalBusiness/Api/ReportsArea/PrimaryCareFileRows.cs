// API-READS, piece RD-8 (docs/port-notes/READS-REPORTS.md, section 11): the eligibility and the encounter file of a state's primary care program through the OpenPMS API. Makes of the answer the rows that the
// queries of the two windows give, so that what they check and write stays as it is.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Data;
using CodeBase;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.ReportsArea {
	public static class PrimaryCareFileRows {
		private const string NOTE_SETUP_MISSING="SetupMissing";

		///<summary>There is not exactly one payment type of the program: nothing was read.</summary>
		public static bool IsSetupMissing(ReportAnswer reportAnswer) {
			return reportAnswer.HasNote(NOTE_SETUP_MISSING);
		}

		public static DataTable MakeEligibility(ReportAnswer reportAnswer) {
			DataTable table=MakeTable("PatNum","PCIN","SiteIDNumber","BirthDate","MaritalStatus","HouseholdAddress","HouseholdCity","HouseholdState","HouseholdZip","HGI","HPP","HSFS","DES","CareStatus","PatRace");
			foreach(ReportAnswerRow row in reportAnswer.GetTable("Patients").Rows) {
				table.Rows.Add(row.GetNum("PatNum"),row.GetText("ProgramId").Trim(),GetClinicDescription(row.GetNum("ClinicNum")),row.GetDate("PatientBirthdate"),GetMaritalStatus(row.GetText("Position")),
					row.GetText("Address").Trim()+" "+row.GetText("Address2").Trim(),row.GetText("City"),row.GetText("State"),row.GetText("Zip"),row.GetText("HouseholdIncome").Trim(),
					row.GetText("PercentOfPoverty").Trim(),row.IsNull("Copay") ? "" : ((double)row.GetMoney("Copay")).ToStringNetFx(),row.IsNull("DateEffective") ? "" : row.GetDate("DateEffective").ToString(),
					row.GetText("EligibilityStatus").Trim(),(int)SetupListCalls.ToEnum<PatientRaceOld>(row.GetText("Race"),ApiOperations.RunReport.OperationId,"Race"));
			}
			return table;
		}

		public static DataTable MakeEncounters(ReportAnswer reportAnswer) {
			DataTable table=MakeTable("PatNum","AptNum","PCIN","Birthdate","Gender","Address","City","State","Zip","InsRelat","MaritalStatus","EmploymentStatus","StudentStatus","InsurancePlanName",
				"ReferringPhysicianName","ReferringPhysicianID","DiagnosisCode1","DiagnosisCode2","DiagnosisCode3","DiagnosisCode4","DateOfEncounter","Procedure1","Procedure1Charges","TotalCharges","AmountPaid",
				"BalanceDue","ClinicDescription","PhysicianID","PhysicianFAndMNames","PhysicianLName");
			for(int i=1;i<=6;i++) {//one procedure for each visit: the others stay empty
				foreach(string name in new[] { "Modifier1","Modifier2","DiagnosisCode" }) {
					table.Columns.Add("Procedure"+i+name);
				}
				if(i>1) {
					table.Columns.Add("Procedure"+i);
					table.Columns.Add("Procedure"+i+"Charges");
				}
			}
			foreach(ReportAnswerRow row in reportAnswer.GetTable("Visits").Rows) {
				DataRow dataRow=table.NewRow();
				dataRow["PatNum"]=row.GetNum("PatNum");
				dataRow["AptNum"]=row.GetNum("AptNum");
				dataRow["PCIN"]=row.GetText("ProgramId").Trim();
				dataRow["Birthdate"]=row.GetDate("PatientBirthdate");
				dataRow["Gender"]=row.GetText("Gender")=="Male" ? "M" : row.GetText("Gender")=="Female" ? "F" : "";
				dataRow["Address"]=row.GetText("Address")+" "+row.GetText("Address2");
				dataRow["City"]=row.GetText("City");
				dataRow["State"]=row.GetText("State");
				dataRow["Zip"]=row.GetText("Zip");
				dataRow["InsRelat"]=row.GetYesNo("IsSubscriber") ? 1 : 0;
				dataRow["MaritalStatus"]=GetMaritalStatus(row.GetText("Position"));
				dataRow["EmploymentStatus"]=row.GetText("Employment")=="Employed" ? 1 : row.GetText("Employment")=="UnderAge" ? 3 : 2;
				string studentStatus=row.GetText("StudentStatus").ToLowerInvariant();
				dataRow["StudentStatus"]=studentStatus=="f" ? 1 : studentStatus=="p" ? 2 : 3;
				dataRow["InsurancePlanName"]="ADHS PCP";
				dataRow["DiagnosisCode1"]="V722";
				dataRow["DateOfEncounter"]=row.GetDate("Date");
				dataRow["Procedure1"]=row.GetText("ProcCode");
				dataRow["Procedure1Charges"]=(double)row.GetMoney("Fee");
				dataRow["TotalCharges"]=(double)row.GetMoney("TotalFee");
				dataRow["AmountPaid"]=(double)row.GetMoney("AmountPaid");
				dataRow["BalanceDue"]=0;
				dataRow["ClinicDescription"]=GetClinicDescription(row.GetNum("ClinicNum"));
				dataRow["PhysicianID"]=row.GetText("StateLicense");
				dataRow["PhysicianFAndMNames"]=row.GetText("ProvFName")+" "+row.GetText("ProvMI");
				dataRow["PhysicianLName"]=row.GetText("ProvLName");
				table.Rows.Add(dataRow);
			}
			return table;
		}

		///<summary>One row as a table of its own, as the query for one patient or visit gives it.</summary>
		public static DataTable GetOne(DataTable table,int index) {
			DataTable tableOne=table.Clone();
			tableOne.ImportRow(table.Rows[index]);
			return tableOne;
		}

		private static DataTable MakeTable(params string[] arrayColumns) {
			DataTable table=new DataTable();
			foreach(string column in arrayColumns) {
				table.Columns.Add(column);
			}
			return table;
		}

		private static int GetMaritalStatus(string position) {
			return position=="Single" ? 1 : position=="Married" ? 2 : 3;
		}

		private static string GetClinicDescription(long clinicNum) {
			return Clinics.GetFirstOrDefault(x => x.ClinicNum==clinicNum)?.Description.Trim()??"";
		}
	}
}
