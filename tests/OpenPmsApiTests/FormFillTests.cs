// READS-FORMS (docs/port-notes/READS-FORMS.md, section 2): a new sheet, label or eForm filled through the OpenPMS API: what each kind is asked with, what becomes of the answer, Pre-Fill, and a refusal. No database exists
// here, so a question that is still asked fails. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using BPROCTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;
using EForm=OpenPmsDentalBusiness.EForm;
using EFormField=OpenPmsDentalBusiness.EFormField;
using MedLab=OpenPmsDentalBusiness.MedLab;
using Sheet=OpenPmsDentalBusiness.Sheet;
using SheetField=OpenPmsDentalBusiness.SheetField;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class FormFillTests {
		private FormsKit _formsKit=null!;
		private JsonObject? _body;

		[TestInitialize]
		public void TestInitialize() {
			_formsKit=new FormsKit();
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Images;
			_formsKit.Api.Serve(ApiOperations.FillSheet,call => {
				_body=call.Body.DeepClone().AsObject();
				return new JsonObject { ["Sheet"]=new JsonObject { ["Description"]="Filled" },["Fields"]=new JsonArray(ToNew(new SheetField { FieldType=SheetFieldType.Parameter,FieldName="PatNum",FieldValue="10" }),
					ToNew(new SheetField { FieldType=SheetFieldType.StaticText,FieldValue="Dear Alex",Width=100,Height=20,SheetFieldDefNum=77 })),
					["Grids"]=new JsonArray(new JsonObject { ["FieldName"]="ProcsNoFee",["Rows"]=new JsonArray(new JsonObject { ["ProcNum"]=3,["ProcDate"]="2026-03-02",["ProcCode"]="D9998",["Descript"]="Sample work",["ToothNum"]="3",["Surf"]="MOD" }) }) };
			});
			_formsKit.Api.Serve(ApiOperations.FillEForm,call => {
				_body=call.Body.DeepClone().AsObject();
				return new JsonObject { ["EForm"]=new JsonObject { ["Description"]="Filled" },["Fields"]=new JsonArray(ToNew(new EFormField { FieldType=EnumEFormFieldType.TextField,ValueLabel="Name",ValueString="Alex",DbLink="FName" })) };
			});
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			_formsKit.Dispose();
		}

		///<summary>Without its keys, as the specification says; a text is never null.</summary>
		private static JsonObject ToNew<T>(T row) where T:TableBase {
			typeof(T).GetFields(BindingFlags.Public|BindingFlags.Instance).Where(x => x.FieldType==typeof(string) && x.GetValue(row)==null).ToList().ForEach(x => x.SetValue(row,""));
			JsonObject jsonObject=FormsKit.ToJson(row);
			new[] { "SheetFieldNum","SheetNum","EFormFieldNum","EFormNum" }.ToList().ForEach(x => jsonObject.Remove(x));
			return jsonObject;
		}

		///<summary>The messages that were shown.</summary>
		private List<string> Run(Action action) {
			_formsKit.ListShown.Clear();
			List<string> listBoxes=WindowRig.Run(action);
			return listBoxes.Concat(_formsKit.ListShown).ToList();
		}

		private void AssertFilled(Func<bool> funcTryFill) {
			bool isFilled=false;
			List<string> listShown=Run(() => isFilled=funcTryFill());
			Assert.AreEqual((true,""),(isFilled,string.Join(" ",listShown)));
		}

		private string Ask(SheetDef sheetDef,Action<Sheet> actionSet,long patNum=0,MedLab? medLab=null,StaticTextData? staticTextData=null,long provNum=0) {
			_body=null;
			AssertFilled(() => {
				Sheet sheet=SheetUtil.CreateSheet(sheetDef,patNum);
				actionSet(sheet);
				return FormOpenL.TryFill(sheet,medLab,staticTextData,provNum);
			});
			return string.Join(" ",_body!.OrderBy(x => x.Key,StringComparer.Ordinal).Select(x => x.Key+"="+x.Value?.ToJsonString()));
		}

		private static SheetDef BuiltIn(SheetInternalType sheetInternalType) => SheetsInternal.GetSheetDef(sheetInternalType);

		///<summary>As the program's windows make them.</summary>
		[TestMethod]
		public void EachKind_IsAskedWithItsLayout_AndItsRecords() {
			Action<Sheet> Set(params (string name,object value)[] arrayParameters) => sheet => arrayParameters.ToList().ForEach(x => SheetParameter.SetParameter(sheet,x.name,x.value));
			Assert.AreEqual("BuiltIn=\"LabelPatientMail\" PatNum=10",Ask(BuiltIn(SheetInternalType.LabelPatientMail),Set(("PatNum",10L))));
			Assert.AreEqual("BuiltIn=\"LabelCarrier\" CarrierNum=5",Ask(BuiltIn(SheetInternalType.LabelCarrier),Set(("CarrierNum",5L))));
			Assert.AreEqual("BuiltIn=\"LabelReferral\" ReferralNum=6",Ask(BuiltIn(SheetInternalType.LabelReferral),Set(("ReferralNum",6L))));
			Assert.AreEqual("AptNum=7 BuiltIn=\"LabelAppointment\"",Ask(BuiltIn(SheetInternalType.LabelAppointment),Set(("AptNum",7L))));
			Assert.AreEqual("BuiltIn=\"LabelText\" Text=\"Alex Sample\\r\\n1 Sample St\"",Ask(BuiltIn(SheetInternalType.LabelText),sheet => {
				SheetParameter.SetParameter(sheet,"PatNum",0L);
				sheet.Parameters.Add(new SheetParameter(false,"text"));
				SheetParameter.SetParameter(sheet,"text","Alex Sample\r\n1 Sample St");
			}));
			Assert.AreEqual("BuiltIn=\"Consent\" PatNum=10 TreatmentPlanProcNums=[3,4]",Ask(BuiltIn(SheetInternalType.Consent),Set(("PatNum",10L)),10,staticTextData:StaticTextData.GetForChosenProcs(new List<long> { 3,4 })));
			Assert.AreEqual("BuiltIn=\"ReferralSlip\" PatNum=10 ProvNum=8 ReferralNum=6",Ask(BuiltIn(SheetInternalType.ReferralSlip),Set(("PatNum",10L),("ReferralNum",6L)),10,provNum:8));
			Assert.AreEqual("BuiltIn=\"LabSlip\" LabCaseNum=9 PatNum=10",Ask(BuiltIn(SheetInternalType.LabSlip),Set(("PatNum",10L),("LabCaseNum",9L)),10));
			Assert.AreEqual("BuiltIn=\"Rx\" PatNum=10 RxNums=[21]",Ask(BuiltIn(SheetInternalType.Rx),Set(("RxNum",21L)),10));
			Assert.AreEqual("BuiltIn=\"MedLabResults\" MedLabNum=31 PatNum=10",Ask(BuiltIn(SheetInternalType.MedLabResults),Set(),10,medLab:new MedLab { MedLabNum=31,PatNum=10 }));
			Assert.AreEqual("BuiltIn=\"Screening\" PatNum=10 ProvNum=8 ScreenGroupNum=41",Ask(BuiltIn(SheetInternalType.Screening),Set(("ScreenGroupNum",41L),("PatNum",10L),("ProvNum",8L))));
			SheetDef sheetDefRx=BuiltIn(SheetInternalType.RxMulti);
			sheetDefRx.Parameters=new List<SheetParameter> { new SheetParameter(true,"ListRxNums"),new SheetParameter(true,"ListRxSheet") };
			Assert.AreEqual("BuiltIn=\"RxMulti\" PatNum=10 RxNums=[21,22]",
				Ask(sheetDefRx,Set(("ListRxNums",new List<RxPat> { new RxPat { RxNum=21 },new RxPat { RxNum=22 } }),("ListRxSheet",new List<int> { 1,2 })),10));
			Assert.AreEqual("AptNum=7 PatNum=10 ProcNums=[3,4] SheetDefNum=5",Ask(MakeDef(SheetTypeEnum.PatientLetter),Set(("PatNum",10L),("AptNum",7L),("ListProcNums",new List<long> { 3,4 })),10));
			_formsKit.AssertRequests(Enumerable.Repeat("POST /sheets/Fill",13).ToArray());
		}

		private static SheetDef MakeDef(SheetTypeEnum sheetType) {
			return new SheetDef(sheetType) { SheetDefNum=5,SheetType=sheetType,Description="The practice's own",FontName="Segoe UI",FontSize=9,Width=850,Height=1100,SheetFieldDefs=new List<SheetFieldDef>(),
				Parameters=SheetParameter.GetForType(sheetType) };
		}

		[TestMethod]
		public void TheAnswer_IsTheSheet_WithItsGrids_AndItsOwnParameters() {
			Sheet sheet=null!;
			AssertFilled(() => {
				sheet=SheetUtil.CreateSheet(MakeDef(SheetTypeEnum.PatientLetter),10);
				SheetParameter.SetParameter(sheet,"PatNum",10L);
				return FormOpenL.TryFill(sheet);
			});
			SheetField sheetField=sheet.SheetFields.Single();
			Assert.AreEqual(("Dear Alex",77L,0L,true),(sheetField.FieldValue,sheetField.SheetFieldDefNum,sheetField.SheetFieldNum,sheetField.IsNew));
			Assert.AreEqual((5L,"The practice's own",true),(sheet.SheetDefNum,sheet.Description,sheet.IsNew));
			Assert.AreEqual(10L,SheetParameter.GetParamByName(sheet.Parameters,"PatNum").ParamValue);
			Assert.AreEqual("D9998",OpenPmsDentalBusiness.SheetFramework.SheetDataTableUtil.GetDataTableForGridType(sheet,null,"ProcsNoFee",null,null).Rows[0]["Procedure Code"]);
		}

		[TestMethod]
		public void PreFill_NamesTheEarlierSheet_AndItsProcedures() {
			Sheet sheetFrom=new Sheet { SheetNum=500,PatNum=10,SheetDefNum=5,SheetType=SheetTypeEnum.PatientForm,SheetFields=new List<SheetField>(),
				Parameters=new List<SheetParameter> { new SheetParameter(true,"PatNum","10"),new SheetParameter(true,"ListProcNums","3,4") } };
			SheetDef sheetDef=MakeDef(SheetTypeEnum.PatientForm);
			sheetDef.SheetFieldDefs.Add(new SheetFieldDef { FieldType=SheetFieldType.Grid,FieldName="ProcsNoFee",Language="" });
			Sheet? sheet=null;
			AssertFilled(() => FormOpenL.TryPreFill(sheetDef,sheetFrom,out sheet));
			Assert.AreEqual("{\"SheetDefNum\":5,\"PatNum\":10,\"ProcNums\":[3,4],\"FromSheetNum\":500}",Sorted("SheetDefNum","PatNum","ProcNums","FromSheetNum"));
			Assert.AreEqual("Dear Alex",sheet!.SheetFields.Single().FieldValue);
		}

		private string Sorted(params string[] arrayNames) {
			CollectionAssert.AreEquivalent(arrayNames,_body!.Select(x => x.Key).ToArray());
			return new JsonObject(arrayNames.Select(x => KeyValuePair.Create(x,_body![x]?.DeepClone()))).ToJsonString();
		}

		[TestMethod]
		public void AnEForm_IsAskedByItsLayout_AndHasTheAnswersFields() {
			foreach((EFormDef eFormDef,string asked) in new[] { (EFormInternal.GetEFormDef(EnumEFormInternalType.MedicalHist),"\"BuiltIn\":\"MedicalHist\""),
				(new EFormDef { EFormDefNum=8,Description="The practice's own",ListEFormFieldDefs=new List<EFormFieldDef>() },"\"EFormDefNum\":8") })
			{
				EForm eForm=EForms.CreateEFormFromEFormDef(eFormDef,10,EnumEFormStatus.None);
				AssertFilled(() => FormOpenL.TryFill(eForm,""));
				StringAssert.Contains(_body!.ToJsonString(),asked);
				Assert.AreEqual(10,(long)_body["PatNum"]!);
				EFormField eFormField=eForm.ListEFormFields.Single();
				Assert.AreEqual(("Alex","FName",0L,true),(eFormField.ValueString,eFormField.DbLink,eFormField.EFormFieldNum,eFormField.IsNew));
			}
		}

		///<summary>Whoever made a sheet may save it for some hours without the right to read it: what goes out after the save, with its grids, is the save's answer.</summary>
		[TestMethod]
		public void AfterASave_TheSheetGoesOut_AsTheSaveAnsweredIt() {
			_formsKit.ServeSheets();
			_formsKit.IsGridInAnswers=true;
			Sheet sheet=SheetUtil.CreateSheet(MakeDef(SheetTypeEnum.PatientLetter),10);
			sheet.SheetFields=new List<SheetField> { new SheetField { FieldType=SheetFieldType.InputField,FieldName="misc",FieldValue="Typed",FontName="",ReportableName="",TabOrderMobile=0,UiLabelMobile="",UiLabelMobileRadioButton="",RadioButtonGroup="",
				RadioButtonValue="",IsNew=true } };
			SheetWindowSave sheetWindowSave=new SheetWindowSave(sheet);
			Assert.IsFalse(sheetWindowSave.IsChangedElsewhere(sheet));
			sheetWindowSave.Save(sheet,new List<FormBoxSave>(),new SheetSaveOptions { IsUnlocked=true,IsRequiredSkipped=true });
			CollectionAssert.AreEqual(Array.Empty<string>(),Run(() => {
				using FormSheetFillEdit formSheetFillEdit=new FormSheetFillEdit { SheetCur=sheet };
				typeof(FormSheetFillEdit).GetField("_sheetWindowSave",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(formSheetFillEdit,sheetWindowSave);
				Assert.IsTrue((bool)typeof(FormSheetFillEdit).GetMethod("TryReadSavedSheet",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(formSheetFillEdit,new object[] { false })!);
				Assert.AreSame(sheet,formSheetFillEdit.SheetCur);
			}));
			Assert.AreEqual("Typed",sheet.SheetFields.Single().FieldValue);
			Assert.IsTrue(sheet.SheetNum>0);
			Assert.AreEqual("D9998",OpenPmsDentalBusiness.SheetFramework.SheetDataTableUtil.GetDataTableForGridType(sheet,null,"ProcsNoFee",null,null).Rows[0]["Procedure Code"]);
			_formsKit.AssertRequests("POST /sheets/Save");
		}

		///<summary>One says why at once; of several each is left out, and they are told together.</summary>
		[TestMethod]
		public void ARefusal_IsSaid_AndNothingIsFilled() {
			_formsKit.Api.Serve(ApiOperations.FillSheet,call => throw new FakeSetupListsApi.Refusal(422,"no_provider","The prescription has no provider."));
			Sheet MakeLabel() {
				Sheet sheet=SheetUtil.CreateSheet(BuiltIn(SheetInternalType.LabelCarrier));
				SheetParameter.SetParameter(sheet,"CarrierNum",5L);
				return sheet;
			}
			List<string> listShown=Run(() => Assert.IsFalse(FormOpenL.TryFill(MakeLabel())));
			Assert.AreEqual(1,listShown.Count);
			StringAssert.StartsWith(listShown[0],"The form cannot be filled now.\r\n");
			StringAssert.Contains(listShown[0],"The prescription has no provider.");
			FormsLeftOut formsLeftOut=new FormsLeftOut();
			CollectionAssert.AreEqual(Array.Empty<string>(),Run(() => new[] { "Sample Carrier","Other Carrier" }.ToList().ForEach(x => Assert.IsFalse(FormOpenL.TryFill(MakeLabel(),formsLeftOut:formsLeftOut,name:x)))));
			Assert.AreEqual(2,formsLeftOut.Count);
			StringAssert.Contains(formsLeftOut.GetText(),"Sample Carrier\r\nOther Carrier\r\n");
			//An automation says it too, and goes on
			List<string> listMessages=new List<string>();
			Assert.IsFalse((bool)typeof(Automations).GetMethod("TryFill",BindingFlags.Static|BindingFlags.NonPublic)!.Invoke(null,new object[] { MakeLabel(),(Action<string>)listMessages.Add })!);
			StringAssert.Contains(listMessages.Single(),"The prescription has no provider.");
		}

		///<summary>Statements, plans, slips and checks have operations of their own.</summary>
		[TestMethod]
		public void KindsThatTheApiDoesNotFill_AreFilledAsBefore() {
			foreach(SheetTypeEnum sheetType in new[] { SheetTypeEnum.Statement,SheetTypeEnum.TreatmentPlan,SheetTypeEnum.PaymentPlan,SheetTypeEnum.DepositSlip,SheetTypeEnum.Check,SheetTypeEnum.ERA,SheetTypeEnum.PatientDashboardWidget }) {
				Assert.IsFalse(FormFills.IsOfApi(sheetType),sheetType.ToString());
			}
			Assert.IsTrue(FormFills.IsOfApi(SheetTypeEnum.PatientForm));
			ApiRouting.FuncIsReadRoutedOverride=null;
			Assert.IsFalse(FormFills.IsOfApi(SheetTypeEnum.PatientForm),"Switched off.");
		}
	}
}
