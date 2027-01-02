// A built-in sheet filled through the OpenPMS API 1.0.0, whose own copy of the built-in layouts has less room, as two lines for the directions of a prescription: the texts are the API's, the places are this version's.
// No database, and synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using BPROCTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsTests.Shared;
using Sheet=OpenPmsDentalBusiness.Sheet;
using SheetField=OpenPmsDentalBusiness.SheetField;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class FormFillBuiltInTests {
		private FormsKit _formsKit=null!;
		private List<SheetField> _listAnswer=new List<SheetField>();

		[TestInitialize]
		public void TestInitialize() {
			_formsKit=new FormsKit();
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Images;
			_formsKit.Api.Serve(ApiOperations.FillSheet,call => new JsonObject { ["Sheet"]=new JsonObject { ["Description"]="Filled" },["Grids"]=new JsonArray(),["Fields"]=new JsonArray(_listAnswer.Select(x => {
				JsonObject jsonObject=FormsKit.ToJson(x);
				jsonObject.Remove("SheetFieldNum");
				jsonObject.Remove("SheetNum");
				return (JsonNode?)jsonObject;
			}).ToArray()) });
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			_formsKit.Dispose();
		}

		///<summary>As the API answers: two prescriptions on the sheet for four.</summary>
		private static List<SheetField> MakeAnswer(SheetInternalType sheetInternalType) {
			List<SheetField> listFields=ServerSheet.MakeFields(sheetInternalType);
			foreach(SheetField field in listFields.Where(x => x.FieldType==SheetFieldType.OutputText)) {
				bool isUnused=sheetInternalType==SheetInternalType.RxMulti && (field.FieldName.EndsWith("3",StringComparison.Ordinal) || field.FieldName.EndsWith("4",StringComparison.Ordinal));
				field.FieldValue=!isUnused ? "Text of "+field.FieldName : field.FieldName.StartsWith("Drug",StringComparison.Ordinal) ? "VOID" : "";
				if(field.FieldValue=="VOID") {
					(field.FontSize,field.GrowthBehavior)=(50,GrowthBehaviorEnum.FillDown);
				}
			}
			foreach(SheetField field in listFields.Where(x => x.FieldType==SheetFieldType.StaticText)) {
				field.FieldValue=field.FieldValue=="" ? "Alex Sample" : Regex.Replace(field.FieldValue,@"\[(\w+)\]","$1 of a (sample)\n");//as the API replaces the words in brackets
			}
			return listFields;
		}

		private Sheet Fill(SheetDef sheetDef) {
			Sheet sheet=null!;
			bool isFilled=false;
			List<string> listBoxes=WindowRig.Run(() => {
				if(sheetDef.SheetType==SheetTypeEnum.RxMulti) {
					sheetDef.Parameters=new List<SheetParameter> { new SheetParameter(true,"ListRxNums"),new SheetParameter(true,"ListRxSheet") };
				}
				else {
					sheetDef.Parameters=SheetParameter.GetForType(sheetDef.SheetType);
				}
				sheet=SheetUtil.CreateSheet(sheetDef,10);
				if(sheetDef.SheetType==SheetTypeEnum.RxMulti) {
					SheetParameter.SetParameter(sheet,"ListRxNums",new List<RxPat> { new RxPat { RxNum=21 },new RxPat { RxNum=22 } });
					SheetParameter.SetParameter(sheet,"ListRxSheet",new List<int> { 1,2,3,4 });
				}
				else {
					sheet.Parameters.ForEach(x => x.ParamValue=21L);
				}
				isFilled=FormOpenL.TryFill(sheet);
			});
			Assert.AreEqual((true,""),(isFilled,string.Join(" ",listBoxes.Concat(_formsKit.ListShown))));
			return sheet;
		}

		private static string GetPlace(SheetField x) => string.Join(" ",x.FieldType,x.FieldName,x.XPos,x.YPos,x.Width,x.Height,x.FontName,x.FontSize,x.FontIsBold,x.TextAlign,x.GrowthBehavior);

		private static string[] Sort(IEnumerable<string> texts) => texts.OrderBy(x => x,StringComparer.Ordinal).ToArray();

		[TestMethod]
		[DataRow(SheetInternalType.Rx)]
		[DataRow(SheetInternalType.RxMulti)]
		[DataRow(SheetInternalType.RxInstruction)]
		[DataRow(SheetInternalType.LabelPatientMail)]
		[DataRow(SheetInternalType.LabelPatientLFAddress)]
		[DataRow(SheetInternalType.LabelCarrier)]
		[DataRow(SheetInternalType.LabelReferral)]
		[DataRow(SheetInternalType.LabelText)]
		[DataRow(SheetInternalType.LabelAppointment)]
		[DataRow(SheetInternalType.LabSlip)]
		[DataRow(SheetInternalType.ReferralSlip)]
		[DataRow(SheetInternalType.ReferralLetter)]
		[DataRow(SheetInternalType.PatientLetter)]
		[DataRow(SheetInternalType.RoutingSlip)]
		[DataRow(SheetInternalType.FinancialAgreement)]
		public void BuiltIn_HasTheTextsOfTheApi_InThePlacesOfThisVersion(SheetInternalType sheetInternalType) {
			_listAnswer=MakeAnswer(sheetInternalType);
			string[] arrayTexts=Sort(_listAnswer.Select(x => x.FieldName+"="+x.FieldValue));
			Sheet sheet=Fill(SheetsInternal.GetSheetDef(sheetInternalType));
			CollectionAssert.AreEqual(arrayTexts,Sort(sheet.SheetFields.Select(x => x.FieldName+"="+x.FieldValue)));
			string[] arrayPlaces=Sort(SheetsInternal.GetSheetDef(sheetInternalType).SheetFieldDefs.Select(x => {
				bool isVoid=sheetInternalType==SheetInternalType.RxMulti && (x.FieldName=="Drug3" || x.FieldName=="Drug4");
				return string.Join(" ",x.FieldType,x.FieldName??"",x.XPos,x.YPos,x.Width,x.Height,x.FontName,isVoid ? 50 : x.FontSize,x.FontIsBold,x.TextAlign,isVoid ? GrowthBehaviorEnum.FillDown : x.GrowthBehavior);
			}));
			CollectionAssert.AreEqual(arrayPlaces,Sort(sheet.SheetFields.Select(GetPlace)));
			if(sheetInternalType==SheetInternalType.RxMulti) {
				Assert.AreEqual(2,sheet.SheetFields.Count(x => x.FieldValue=="VOID"));
			}
		}

		///<summary>No mixture of two layouts that don't have the same fields: the sheet is the API's then, whole.</summary>
		[TestMethod]
		public void ALayoutWithOtherFields_StaysAsTheApiSentIt() {
			foreach(Action<List<SheetField>> actionChange in new Action<List<SheetField>>[] { x => x.Add(ServerSheet.MakeFields(SheetInternalType.Rx)[0]),x => x.RemoveAt(x.Count-1),
				x => x.Find(y => y.FieldName=="Disp")!.FieldName="Quantity",x => x.Find(y => y.FieldValue=="Sig:")!.FieldValue="Directions:" })
			{
				_listAnswer=MakeAnswer(SheetInternalType.Rx);
				actionChange(_listAnswer);
				string[] arrayPlaces=Sort(_listAnswer.Select(x => GetPlace(x)+x.FieldValue));
				CollectionAssert.AreEqual(arrayPlaces,Sort(Fill(SheetsInternal.GetSheetDef(SheetInternalType.Rx)).SheetFields.Select(x => GetPlace(x)+x.FieldValue)));
			}
		}

		///<summary>SHEET-FIT: whose name it is, is asked of the API only when it has no room, off the window's thread. When it gives no answer, nobody is told of it, nothing is shortened, and the user is asked as about any other text.</summary>
		[TestMethod]
		public void ANameWithoutRoom_IsLookedUp_AndWithoutAnAnswerItIsAskedAbout() {
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Images || x==ApiArea.Patients;
			int countAsked=0;
			_formsKit.Server.FuncRaw=_ => {
				countAsked++;
				return new FakeRawAnswer { Status=403,ContentType="application/problem+json",Body=System.Text.Encoding.UTF8.GetBytes("{\"status\":403,\"code\":\"permission_denied\",\"detail\":\"No.\"}") };
			};
			List<string> listQuestions=new List<string>();
			SheetTextCutL.FuncAskOverride=x => {
				listQuestions.Add(x);
				return true;
			};
			try {
				SheetField sheetField=new SheetField { FieldType=SheetFieldType.OutputText,FieldName="patient.nameFL",FieldValue="Maximiliana Wilhelmina Papertrail-Longlastname",XPos=20,YPos=20,Width=400,Height=14,
					FontName="Microsoft Sans Serif",FontSize=10f,ReportableName="",UiLabelMobile="" };
				Sheet sheet=new Sheet { PatNum=10,SheetType=SheetTypeEnum.PatientLetter,Description="Synthetic",FontName="Arial",FontSize=9f,Width=850,Height=1100,Parameters=new List<SheetParameter>(),
					SheetFields=new List<SheetField> { sheetField } };
				List<string> listBoxes=WindowRig.Run(() => Assert.IsTrue(SheetTextCutL.MayGoOn(sheet,isPaper:true,isPdf:false)));
				Assert.AreEqual((0,0),(countAsked,listQuestions.Count),"It has room.");
				sheetField.Width=90;
				listBoxes.AddRange(WindowRig.Run(() => Assert.IsTrue(SheetTextCutL.MayGoOn(sheet,isPaper:true,isPdf:false))));
				Assert.IsTrue(countAsked>0,"Else this shows nothing.");
				Assert.AreEqual("",string.Join(" ",listBoxes.Concat(_formsKit.ListShown)));
				StringAssert.Contains(listQuestions.Single(),"- the patient's name\r\n");
				//One wait for a whole print, and for the print after the Yes; a new try of the user asks again. Without an answer a label or a lab slip that loses the name is refused.
				Assert.AreEqual(1,countAsked);
				Assert.IsTrue(sheet.People!.IsUnknown);
				WindowRig.Run(() => Assert.IsTrue(SheetTextCutL.MayGoOnLaidOut(new[] { SheetTextFit.LayOutCopy(sheet,isPdf:false) },isPdf:false,isKnown:true)));
				Assert.AreEqual(1,countAsked);
				List<Sheet> listLabels=Enumerable.Range(0,5).Select(x => {
					Sheet sheetLabel=sheet.Copy();
					sheetLabel.People=null;
					sheetLabel.SheetType=SheetTypeEnum.LabelPatient;
					sheetLabel.SheetFields[0].FieldName="nameFL";
					return sheetLabel;
				}).ToList();
				bool mayPrint=true;
				WindowRig.Run(() => mayPrint=SheetTextCutL.MayPrint(listLabels));
				Assert.IsFalse(mayPrint);
				StringAssert.Contains(_formsKit.ListShown.Single(),"the patient's name");
				_formsKit.ListShown.Clear();
				Assert.AreEqual(2,countAsked,"Once for five labels.");
				WindowRig.Run(() => SheetTextCutL.MayGoOn(sheet,isPaper:true,isPdf:true));
				Assert.AreEqual(3,countAsked,"Once for paper and PDF.");
			}
			finally {
				SheetTextCutL.FuncAskOverride=null;
				_formsKit.Server.FuncRaw=null;
			}
		}

		[TestMethod]
		public void APracticesOwnLayout_StaysAsTheApiSentIt() {
			SheetDef sheetDef=SheetsInternal.GetSheetDef(SheetInternalType.Rx);
			sheetDef.SheetDefNum=5;
			_listAnswer=MakeAnswer(SheetInternalType.Rx);
			CollectionAssert.AreEqual(Sort(_listAnswer.Select(GetPlace)),Sort(Fill(sheetDef).SheetFields.Select(GetPlace)));
		}
	}
}
