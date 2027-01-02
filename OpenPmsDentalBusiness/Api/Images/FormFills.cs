// READS-FORMS (docs/port-notes/READS-FORMS.md, section 2): a new sheet, label or eForm filled from the records by fillSheet and fillEForm, where SheetFiller and EFormFiller ask the database. Nothing is stored.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;
using DbEForm=OpenPmsDentalBusiness.EForm;
using DbEFormField=OpenPmsDentalBusiness.EFormField;
using DbMedLab=OpenPmsDentalBusiness.MedLab;
using DbSheet=OpenPmsDentalBusiness.Sheet;
using DbSheetField=OpenPmsDentalBusiness.SheetField;

namespace OpenPmsDentalBusiness.Api.ImagesArea {
	///<summary>What asks throws ApiException, and waits for the answer.</summary>
	public static class FormFills {
		///<summary>For the automations, which wait on the window's thread: it must not stand still for the half minute that a call has otherwise.</summary>
		public static readonly TimeSpan TimeoutOnWindow=TimeSpan.FromSeconds(10);
		///<summary>Those have operations of their own, or are no sheets for the API: statements, plans, slips, checks, ERAs, dashboards.</summary>
		private static readonly HashSet<SheetTypeEnum> _hashSetNotFilled=new HashSet<SheetTypeEnum> { SheetTypeEnum.Statement,SheetTypeEnum.TreatmentPlan,SheetTypeEnum.PaymentPlan,SheetTypeEnum.DepositSlip,
			SheetTypeEnum.Check,SheetTypeEnum.ERA,SheetTypeEnum.ERAGridHeader,SheetTypeEnum.PatientDashboard,SheetTypeEnum.PatientDashboardWidget,SheetTypeEnum.ChartModule,SheetTypeEnum.None };

		///<summary>Asks nothing that waits.</summary>
		public static bool IsOfApi(SheetTypeEnum sheetType) {
			return !_hashSetNotFilled.Contains(sheetType) && ImageFiles.IsOn;
		}

		///<summary>What the sheet is filled from: its layout and its parameters, as SheetFiller.FillFields takes them.</summary>
		///<param name="listTpProcNums">Null or none: all that are planned.</param>
		///<param name="provNum">Of a referral slip; 0 for the patient's.</param>
		///<param name="sheetNumFrom">The earlier sheet that Pre-Fill starts from; 0 for none.</param>
		public static SheetFill MakeQuestion(DbSheet sheet,DbMedLab? medLab=null,List<long>? listTpProcNums=null,long provNum=0,long sheetNumFrom=0) {
			return new SheetFill {
				SheetDefNum=ToNum(sheet.SheetDefNum),
				BuiltIn=sheet.SheetDefNum>0 ? null : (sheet.InternalType??throw new InvalidOperationException("The sheet has no layout.")).ToString(),
				PatNum=ToNum(GetValue(sheet,"PatNum"))??ToNum(sheet.PatNum),
				AptNum=ToNum(GetValue(sheet,"AptNum")),
				CarrierNum=ToNum(GetValue(sheet,"CarrierNum")),
				ReferralNum=ToNum(GetValue(sheet,"ReferralNum")),
				LabCaseNum=ToNum(GetValue(sheet,"LabCaseNum")),
				ScreenGroupNum=ToNum(GetValue(sheet,"ScreenGroupNum")),
				ProvNum=ToNum(provNum)??ToNum(GetValue(sheet,"ProvNum")),
				MedLabNum=ToNum(medLab?.MedLabNum),
				RxNums=GetRxNums(sheet),
				ProcNums=GetNums(GetValue(sheet,"ListProcNums")),
				TreatmentPlanProcNums=listTpProcNums==null || listTpProcNums.Count==0 ? null : listTpProcNums,
				Text=GetValue(sheet,"text") as string,
				ClinicNum=ToNum(Clinics.ClinicNum),
				FromSheetNum=ToNum(sheetNumFrom),
			};
		}

		///<summary>Puts the filled fields and the rows of its grids into the sheet, in the patient's language where the layout has it. Its parameters stay as they are.</summary>
		public static void Fill(DbSheet sheet,SheetFill sheetFill,TimeSpan? timeout=null) {
			JsonObject answer=SetupListCalls.Send<JsonObject>(new ApiCall(ApiOperations.FillSheet) { Body=sheetFill,Timeout=timeout }).Value!;
			List<DbSheetField> listSheetFields=ToNewRows<DbSheetField>(answer["Fields"],ApiOperations.FillSheet,nameof(DbSheetField.SheetFieldNum),nameof(DbSheetField.SheetNum));
			sheet.DictGrids=FormReads.ReadGrids(ApiOperations.FillSheet,answer["Grids"]);
			sheet.SheetFields=listSheetFields.FindAll(x => x.FieldType!=SheetFieldType.Parameter);
			sheet.SheetFields.ForEach(x => x.IsNew=true);
			OwnBuiltInLayout.Apply(sheet,sheet.SheetFields);
		}

		///<summary>Puts the filled fields into the eForm, in the patient's language.</summary>
		public static void Fill(DbEForm eForm) {
			JsonObject body=new JsonObject { ["PatNum"]=eForm.PatNum,["ClinicNum"]=ToNum(Clinics.ClinicNum) };
			if(eForm.EFormDefNum>0) {
				body["EFormDefNum"]=eForm.EFormDefNum;
			}
			else {
				body["BuiltIn"]=(eForm.InternalType??throw new InvalidOperationException("The eForm has no layout.")).ToString();
			}
			JsonObject answer=SetupListCalls.Send<JsonObject>(new ApiCall(ApiOperations.FillEForm) { Body=body }).Value!;
			List<DbEFormField> listEFormFields=ToNewRows<DbEFormField>(answer["Fields"],ApiOperations.FillEForm,nameof(DbEFormField.EFormFieldNum),nameof(DbEFormField.EFormNum));
			listEFormFields.ForEach(x => x.IsNew=true);
			eForm.ListEFormFields=listEFormFields;
		}

		///<summary>They have no keys yet.</summary>
		private static List<T> ToNewRows<T>(JsonNode? jsonNode,ApiOperation apiOperation,params string[] arrayKeys) where T:TableBase {
			if(jsonNode is JsonArray jsonArray) {
				foreach(JsonObject jsonObject in jsonArray.OfType<JsonObject>()) {
					arrayKeys.ToList().ForEach(x => jsonObject[x]=0L);//read as a long, and the JSON keeps the type that it is given
				}
			}
			return ImagesCalls.ToRows<T>(jsonNode,apiOperation,"Fields");
		}

		private static object? GetValue(DbSheet sheet,string name) {
			return sheet.Parameters?.Find(x => x.ParamName==name)?.ParamValue;
		}

		///<summary>A parameter is a number, or its text when it came with a stored sheet. Null for none.</summary>
		private static long? ToNum(object? value) {
			long num=value==null ? 0 : PIn.Long(Convert.ToString(value,CultureInfo.InvariantCulture)!);
			return num>0 ? (long?)num : null;
		}

		private static List<long>? GetNums(object? value) {
			List<long>? listNums=value is string text ? text.Split(',',StringSplitOptions.RemoveEmptyEntries).Select(x => PIn.Long(x)).ToList() : value as List<long>;
			return listNums==null || listNums.Count==0 ? null : listNums;
		}

		private static List<long>? GetRxNums(DbSheet sheet) {
			long? rxNum=ToNum(GetValue(sheet,"RxNum"));
			if(rxNum!=null) {
				return new List<long> { rxNum.Value };
			}
			return (GetValue(sheet,"ListRxNums") as List<RxPat>)?.Select(x => x.RxNum).ToList();
		}
	}
}
