// READS-FORMS (docs/port-notes/READS-FORMS.md) in the trial of the reads: the list of a patient's forms as Patient Forms draws it, and a whole sheet and eForm.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text.Json.Nodes;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace ApiTrialTests.Reads {
	public static class FormTrialReads {
		private const string TABLE=ReadResult.NAME+".";
		///<summary>No row has it.</summary>
		private const long NONE=999999999;
		///<summary>Of any module: the button is in the main window.</summary>
		private static readonly EnumPermType[] _arrayRights=new[] { EnumPermType.AppointmentsModule,EnumPermType.FamilyModule,EnumPermType.AccountModule,EnumPermType.TPModule,EnumPermType.ChartModule,EnumPermType.ImagingModule,
			EnumPermType.ManageModule };

		public static IEnumerable<ReadTrial> Get() {
			yield return new ReadTrial("Patient Forms") { Operations=new[] { ApiOperations.GetPatientForms },Rights=_arrayRights,
				Cases=x => GetPatNums(x).Select(patNum => new ReadCase("PatNum "+patNum,() => ShowForms(PatientFormsList.GetTable(patNum),FormSubmittedDates.GetForPatient(patNum)),() => ShowFormsByApi(patNum)) {
					Rules=new ReadRules { Keys={ [ReadResult.NAME]="SheetNum,EFormNum,DocNum" } } }) };
			string types=(int)SheetTypeEnum.PatientForm+","+(int)SheetTypeEnum.MedicalHistory;
			yield return new ReadTrial("A whole sheet of Patient Forms") { Covers=new[] { "Sheets.GetSheet" },Operations=new[] { ApiOperations.GetSheetWhole },Rights=_arrayRights,
				Cases=x => MakeSheets(x,"SheetType IN ("+types+") AND IsDeleted=0") };
			yield return new ReadTrial("A whole sheet that is deleted, or a prescription") { Operations=new[] { ApiOperations.GetSheetWhole },Rights=new[] { EnumPermType.FamilyModule,EnumPermType.ChartModule },
				Cases=x => MakeSheets(x,"ShowInTerminal=0 AND (IsDeleted=1 OR SheetType="+(int)SheetTypeEnum.Rx+")") };
			yield return new ReadTrial("A whole eForm") { Covers=new[] { "EForms.GetEForm" },Operations=new[] { ApiOperations.GetEFormWhole },Rights=_arrayRights,
				Cases=x => x.GetNums("SELECT EFormNum FROM eformfield GROUP BY EFormNum ORDER BY COUNT(*) DESC,EFormNum LIMIT 5").Concat(x.GetNums("SELECT EFormNum FROM eform ORDER BY EFormNum DESC LIMIT 5")).Append(NONE).Distinct()
					.Select(eFormNum => new ReadCase("EFormNum "+eFormNum,() => ShowEForm(EForms.GetEForm(eFormNum))) { Rules=new ReadRules { Keys={ [TABLE+"Fields"]="EFormFieldNum" } } }) };
		}

		///<summary>With the most forms, with one of each kind, and with none.</summary>
		private static List<long> GetPatNums(ReadData readData) {
			List<long> listPatNums=new List<long>();
			foreach(string command in new[] { "SELECT PatNum FROM sheet WHERE PatNum>0 GROUP BY PatNum ORDER BY COUNT(*) DESC,PatNum LIMIT 5","SELECT PatNum FROM eform WHERE PatNum>0 GROUP BY PatNum ORDER BY COUNT(*) DESC,PatNum LIMIT 3",
				"SELECT PatNum FROM sheet WHERE SheetType="+(int)SheetTypeEnum.Consent+" ORDER BY SheetNum LIMIT 2","SELECT PatNum FROM sheet WHERE ShowInTerminal>0 ORDER BY SheetNum LIMIT 2",
				"SELECT document.PatNum FROM document INNER JOIN definition ON definition.DefNum=document.DocCategory WHERE definition.ItemValue LIKE '%F%' ORDER BY document.DocNum LIMIT 3",
				"SELECT PatNum FROM patient WHERE PatStatus=0 AND PatNum NOT IN (SELECT PatNum FROM sheet) AND PatNum NOT IN (SELECT PatNum FROM eform) ORDER BY PatNum LIMIT 1" }) {
				listPatNums.AddRange(readData.GetNums(command));
			}
			HashSet<long> hashSetThere=new HashSet<long>(readData.GetNums("SELECT PatNum FROM patient WHERE PatStatus!="+(int)PatientStatus.Archived));
			return listPatNums.Distinct().Where(hashSetThere.Contains).ToList();
		}

		private static IEnumerable<ReadCase> MakeSheets(ReadData readData,string where) {
			return readData.GetNums("SELECT SheetNum FROM sheet WHERE "+where+" ORDER BY SheetNum LIMIT 5").Concat(readData.GetNums("SELECT SheetNum FROM sheet WHERE "+where+" ORDER BY SheetNum DESC LIMIT 5")).Append(NONE).Distinct()
				.Select(sheetNum => new ReadCase("SheetNum "+sheetNum,() => ShowSheet(Sheets.GetSheet(sheetNum))) { Rules=new ReadRules { Keys={ [TABLE+"Fields"]="SheetFieldNum" } } });
		}

		///<summary>The columns that the window draws, and what it knows of a row besides.</summary>
		private static DataTable ShowForms(DataTable tableForms,DataTable tableSubmitted) {
			tableForms.Columns.Add("submitted");
			foreach(DataRow dataRow in tableForms.Rows) {
				dataRow["submitted"]=FormSubmittedDates.GetDisplayForRow(tableSubmitted,PIn.Long(dataRow["SheetNum"].ToString()),PIn.Long(dataRow["EFormNum"].ToString()));
			}
			return tableForms;
		}

		private static DataTable ShowFormsByApi(long patNum) {
			PatientFormsData patientFormsData=PatientFormsReads.Read(SetupListCalls.Send<JsonObject>(PatientFormsReads.Ask(patNum).MakeCall()).Value!);
			return ShowForms(patientFormsData.TableForms,patientFormsData.TableSubmitted);
		}

		private static DataSet ShowSheet(Sheet? sheet) {
			return new DataSet { Tables={ ImagesReads.MakeRows("Sheet",new[] { sheet }),ImagesReads.MakeRows("Fields",sheet?.SheetFields??new List<SheetField>()) } };
		}

		private static DataSet ShowEForm(EForm? eForm) {
			return new DataSet { Tables={ ImagesReads.MakeRows("EForm",new[] { eForm }),ImagesReads.MakeRows("Fields",eForm?.ListEFormFields??new List<EFormField>()) } };
		}
	}
}
