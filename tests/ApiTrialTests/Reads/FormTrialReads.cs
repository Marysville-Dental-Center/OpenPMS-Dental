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
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;
using Carrier=OpenPmsDentalBusiness.Carrier;
using InsPlan=OpenPmsDentalBusiness.InsPlan;
using InsSub=OpenPmsDentalBusiness.InsSub;
using Patient=OpenPmsDentalBusiness.Patient;
using PatPlan=OpenPmsDentalBusiness.PatPlan;
using Vitalsign=OpenPmsDentalBusiness.Vitalsign;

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
			yield return new ReadTrial("A new sheet, filled") { Covers=new[] { "SheetFiller.FillFields" },Operations=new[] { ApiOperations.FillSheet },Rights=_arrayRights,Cases=MakeFilled };
			yield return new ReadTrial("A new eForm, filled") { Covers=new[] { "EFormFiller.TranslateAndFill" },Operations=new[] { ApiOperations.FillEForm },Rights=_arrayRights,Cases=MakeFilledEForms };
			yield return new ReadTrial("The import of a form, what the patient's records say") { Operations=new[] { ApiOperations.GetPatientFormImport },Rights=_arrayRights,Cases=MakeImports };
			yield return new ReadTrial("Exam Sheets, the list") { Operations=new[] { ApiRowTables.Get<Sheet>().List! },Rights=new[] { EnumPermType.FamilyModule,EnumPermType.ChartModule },
				Cases=x => x.GetNums("SELECT PatNum FROM sheet WHERE SheetType="+(int)SheetTypeEnum.ExamSheet+" AND PatNum>0 GROUP BY PatNum ORDER BY COUNT(*) DESC,PatNum LIMIT 5").Append(NONE).Select(patNum => new ReadCase("PatNum "+patNum,
					() => ImagesReads.MakeRows("Sheets",Sheets.GetExamSheetsTable(patNum,DateTime.MinValue,DateTime.MaxValue).OrderBy(y => y.DateTimeSheet).ThenBy(y => y.SheetNum)),
					() => ImagesReads.MakeRows("Sheets",FormReads.GetExamSheets(patNum))) { Rules=new ReadRules { Keys={ [ReadResult.NAME]="SheetNum" } } }) };
			yield return new ReadTrial("Images, the practice's own presets of the filters") { Covers=new[] { "ImageAdjustPresets.GetAll" },Operations=new[] { ApiRowTables.Get<ImageAdjustPreset>().List! },
				Rights=Array.Empty<EnumPermType>(),Cases=_ => new[] { new ReadCase("all",() => ImagesReads.MakeRows("Presets",ImageAdjustPresets.GetAll())) } };
			yield return new ReadTrial("A whole eForm") { Covers=new[] { "EForms.GetEForm" },Operations=new[] { ApiOperations.GetEFormWhole },Rights=_arrayRights,
				Cases=x => x.GetNums("SELECT EFormNum FROM eformfield GROUP BY EFormNum ORDER BY COUNT(*) DESC,EFormNum LIMIT 5").Concat(x.GetNums("SELECT EFormNum FROM eform ORDER BY EFormNum DESC LIMIT 5")).Append(NONE).Distinct()
					.Select(eFormNum => new ReadCase("EFormNum "+eFormNum,() => ShowEForm(EForms.GetEForm(eFormNum))) { Rules=new ReadRules { Keys={ [TABLE+"Fields"]="EFormFieldNum" } } }) };
		}

		///<summary>A few patients, each with the built-in layouts that need no other record and with the practice's own of those kinds.</summary>
		private static IEnumerable<ReadCase> MakeFilled(ReadData readData) {
			SheetInternalType[] arrayBuiltIn=new[] { SheetInternalType.LabelPatientMail,SheetInternalType.PatientLetter,SheetInternalType.Consent,SheetInternalType.PatientRegistration,SheetInternalType.MedicalHist,SheetInternalType.ExamSheet };
			List<SheetDef> listSheetDefs=new[] { SheetTypeEnum.PatientLetter,SheetTypeEnum.Consent,SheetTypeEnum.PatientForm,SheetTypeEnum.MedicalHistory }.SelectMany(x => SheetDefs.GetCustomForType(x).OrderBy(y => y.SheetDefNum).Take(3)).ToList();
			foreach(long patNum in GetPatNumsToFill(readData)) {
				foreach(SheetInternalType sheetInternalType in arrayBuiltIn) {
					yield return new ReadCase("PatNum "+patNum+", "+sheetInternalType,() => ShowFilled(SheetsInternal.GetSheetDef(sheetInternalType),patNum));
				}
				foreach(SheetDef sheetDef in listSheetDefs) {
					yield return new ReadCase("PatNum "+patNum+", SheetDefNum "+sheetDef.SheetDefNum,() => ShowFilled(SheetDefs.GetSheetDef(sheetDef.SheetDefNum),patNum));
				}
			}
		}

		private static DataSet ShowFilled(SheetDef sheetDef,long patNum) {
			Sheet sheet=SheetUtil.CreateSheet(sheetDef,sheetDef.SheetType==SheetTypeEnum.LabelPatient ? 0 : patNum);
			SheetParameter.SetParameter(sheet,"PatNum",patNum);
			SheetFiller.FillFields(sheet);
			foreach(SheetField sheetField in sheet.SheetFields.Where(x => x.FieldName=="sheet.DateTimeSheet")) {//to the second, and the two fillings are not of the same one
				if(DateTime.TryParse(sheetField.FieldValue,out DateTime dateTime) && Math.Abs((DateTime.Now-dateTime).TotalMinutes)<5) {
					sheetField.FieldValue="now";
				}
			}
			return new DataSet { Tables={ ImagesReads.MakeRows("Fields",sheet.SheetFields) } };//the sheet itself has the time at which it was made
		}

		///<summary>Their newest sheet, or eForm. Where nothing was read of a scanned card, both ways have it blank.</summary>
		private static IEnumerable<ReadCase> MakeImports(ReadData readData) {
			foreach(long patNum in GetPatNumsToFill(readData)) {
				long sheetNum=readData.GetNums("SELECT SheetNum FROM sheet WHERE PatNum="+patNum+" AND IsDeleted=0 ORDER BY SheetNum DESC LIMIT 1").FirstOrDefault();
				long eFormNum=readData.GetNums("SELECT EFormNum FROM eform WHERE PatNum="+patNum+" ORDER BY EFormNum DESC LIMIT 1").FirstOrDefault();
				if(sheetNum!=0 || eFormNum!=0) {
					yield return new ReadCase("PatNum "+patNum,() => ShowImport(FormImportRecords.FromDatabase(patNum,ReadCard),patNum),
						() => ShowImport(FormImportRecords.Read(patNum,sheetNum,sheetNum==0 ? eFormNum : 0,isHealth:false),patNum));
				}
			}
		}

		///<summary>As the window has it, without the picture.</summary>
		private static FormImportCard? ReadCard(OpenPmsDentalBusiness.Document document) {
			return document.ImageCaptureType==EnumOcrCaptureType.Miscellaneous ? null : new FormImportCard(document.ImageCaptureType,null,string.IsNullOrEmpty(document.OcrResponseData) ? null
				: Newtonsoft.Json.JsonConvert.DeserializeObject<OcrInsScanResponse>(document.OcrResponseData));
		}

		///<summary>What the window shows of it, by the names of its rows. The birth date and the number are compared by the API itself.</summary>
		private static DataTable ShowImport(FormImportRecords formImportRecords,long patNum) {
			DataTable table=new DataTable();
			table.Columns.Add("What");
			table.Columns.Add("Value");
			void Add(string what,object? value) {
				table.Rows.Add(what,value?.ToString()??"");
			}
			Patient patient=formImportRecords.Patient;
			foreach(string column in new[] { "LName","FName","MiddleI","Preferred","Gender","Position","WkPhone","WirelessPhone","Email","PreferContactMethod","PreferConfirmMethod","PreferRecallMethod","StudentStatus",
				"Address","Address2","City","State","Zip","HmPhone","PatStatus" })
			{
				Add(column,typeof(Patient).GetField(column)!.GetValue(patient));
			}
			Add("ICE",formImportRecords.PatientNote.ICEName+" "+formImportRecords.PatientNote.ICEPhone);
			Add("Same address",formImportRecords.IsAddressSameForFamily);
			Add("Family",string.Join(";",formImportRecords.Family.ListPats.Select(x => x.PatNum+" "+x.GetNameFL()+" "+x.PatStatus).OrderBy(x => x,StringComparer.Ordinal)));
			foreach(PatPlan patPlan in formImportRecords.ListPatPlans) {
				InsSub insSub=InsSubs.GetSub(patPlan.InsSubNum,formImportRecords.ListInsSubs);
				Add("Coverage "+patPlan.Ordinal,patPlan.PatPlanNum+" "+patPlan.Relationship+" "+insSub.SubscriberID+" "+formImportRecords.Family.GetNameInFamFirst(insSub.Subscriber));
				if(InsPlans.GetPlan(insSub.PlanNum,formImportRecords.ListInsPlans) is InsPlan insPlan) {
					Carrier carrier=formImportRecords.GetCarrier(insPlan);
					Add("Plan "+patPlan.Ordinal,insPlan.GroupName+" "+insPlan.GroupNum+" "+carrier.CarrierNum+" "+carrier.CarrierName+" "+carrier.Phone+" "+formImportRecords.GetEmployer(insPlan).EmpName);
				}
			}
			Add("Pending",string.Join(";",formImportRecords.GetInsPendings().Select(x => x.InsPendingNum+" "+x.Ordinal+" "+x.CarrierName)));
			Add("Referral",formImportRecords.GetReferral()?.ReferralNum);
			Vitalsign? vitalsign=formImportRecords.GetVitalsign();
			Add("Vital signs",vitalsign==null ? "" : vitalsign.VitalsignNum+" "+vitalsign.Height+" "+vitalsign.Weight+" "+vitalsign.BpSystolic+" "+vitalsign.BpDiastolic+" "+vitalsign.Pulse);
			foreach(FormImportCard formImportCard in formImportRecords.ListCards.OrderBy(x => x.ImageCaptureType)) {
				OcrInsScanResponse? read=formImportCard.Read;
				Add(formImportCard.ImageCaptureType.ToString(),read==null ? "" : read.Member?.Name+"|"+read.Member?.Employer+"|"+read.IdNumber?.Prefix+read.IdNumber?.Number+"|"+read.Insurer+"|"+read.Payer?.PhoneNumber
					+"|"+read.GroupNumber);
			}
			return table;
		}

		private static IEnumerable<ReadCase> MakeFilledEForms(ReadData readData) {
			List<EFormDef> listEFormDefs=new[] { EnumEFormInternalType.PatientRegistration,EnumEFormInternalType.MedicalHist }.Select(EFormInternal.GetEFormDef).ToList();
			foreach(EFormDef eFormDef in EFormDefs.GetDeepCopy().OrderBy(x => x.EFormDefNum).Take(3)) {
				eFormDef.ListEFormFieldDefs=EFormFieldDefs.GetDeepCopy().FindAll(x => x.EFormDefNum==eFormDef.EFormDefNum);
				listEFormDefs.Add(eFormDef);
			}
			foreach(long patNum in GetPatNumsToFill(readData)) {
				foreach(EFormDef eFormDef in listEFormDefs) {
					yield return new ReadCase("PatNum "+patNum+", "+(eFormDef.InternalType?.ToString()??"EFormDefNum "+eFormDef.EFormDefNum),() => {
						EForm eForm=EForms.CreateEFormFromEFormDef(eFormDef,patNum,EnumEFormStatus.None);
						EFormFiller.TranslateAndFill(eForm,Patients.GetPat(patNum).Language);
						eForm.ListEFormFields.ForEach(x => x.PatNum=patNum);//as the save of the form does; the API's answer has it from the start
						return new DataSet { Tables={ ImagesReads.MakeRows("Fields",eForm.ListEFormFields) } };
					});
				}
			}
		}

		///<summary>Those to fill a new form for. The program gives a patient without a row of notes one when it fills a form (PatientNotes.Refresh), and it is not the filling that is compared then.</summary>
		private static IEnumerable<long> GetPatNumsToFill(ReadData readData) {
			List<long> listPatNumsWithNotes=readData.GetNums("SELECT patient.PatNum FROM patient WHERE PatStatus=0 AND EXISTS(SELECT * FROM patientnote WHERE patientnote.PatNum=patient.PatNum) "
				+"AND EXISTS(SELECT * FROM patientnote WHERE patientnote.PatNum=patient.Guarantor) ORDER BY patient.PatNum").ToList();
			HashSet<long> hashSetWithNotes=new HashSet<long>(listPatNumsWithNotes);
			return GetPatNums(readData).Where(hashSetWithNotes.Contains).Concat(listPatNumsWithNotes).Distinct().Take(6);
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
