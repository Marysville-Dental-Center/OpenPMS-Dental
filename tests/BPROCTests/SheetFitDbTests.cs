// SHEET-FIT (docs/specs/sheet-fit.md): whose name it is, is looked up when it has no room on a sheet, and only then: a label and a lab slip are refused when nobody could tell whose they are, a letter is not.
// A scratch database, synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using PdfLibraryTests;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class SheetFitDbTests {
		private readonly List<string> _listAsked=new List<string>();
		private Patient _patient=new Patient();

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			_patient=PatientT.CreatePatient(lName:"Papertrail-Longlastname",fName:"Maximiliana Wilhelmina Theodora");
			SheetTextCutL.FuncAskOverride=x => {
				_listAsked.Add(x);
				return true;
			};
		}

		[TestCleanup]
		public void TestCleanup() {
			SheetTextCutL.FuncAskOverride=null;
		}

		private Sheet NewSheet(SheetTypeEnum sheetType,string fieldName,int width) {
			SheetField sheetField=new SheetField { FieldType=SheetFieldType.OutputText,FieldName=fieldName,FieldValue=_patient.GetNameFL(),XPos=20,YPos=20,Width=width,Height=14,FontName="Microsoft Sans Serif",FontSize=10f,
				RadioButtonGroup="",RadioButtonValue="",ReportableName="",UiLabelMobile="",UiLabelMobileRadioButton="" };
			return new Sheet { PatNum=_patient.PatNum,SheetType=sheetType,Description="Synthetic",FontName="Arial",FontSize=9f,Width=850,Height=1100,InternalNote="",Parameters=new List<SheetParameter>(),
				SheetFields=new List<SheetField> { sheetField } };
		}

		[TestMethod]
		public void ANameWithoutRoom_IsShortened_OnceTheUserAgreed() {
			foreach(SheetTypeEnum sheetType in new[] { SheetTypeEnum.LabelPatient,SheetTypeEnum.PatientLetter }) {
				_listAsked.Clear();
				Sheet sheet=NewSheet(sheetType,sheetType==SheetTypeEnum.LabelPatient ? "nameFL" : "patient.nameFL",150);
				string name=sheet.SheetFields[0].FieldValue;
				Assert.IsTrue(SheetTextCutL.MayGoOn(sheet,isPaper:true,isPdf:false));
				StringAssert.Contains(_listAsked.Single(),"- the patient's name: M. Papertrail-Longlastname\r\n");
				Assert.AreEqual(name,sheet.SheetFields[0].FieldValue,"The sheet itself stays as it is.");
				Sheet sheetPaper=SheetTextFit.LayOutCopy(sheet,isPdf:false);
				Assert.IsTrue(SheetTextCutL.MayGoOnLaidOut(new[] { sheetPaper },isPdf:false,isKnown:true));
				Assert.AreEqual("M. Papertrail-Longlastname",sheetPaper.SheetFields[0].FieldValue);
				Assert.AreEqual(0,SheetTextFit.FindCut(sheetPaper,isPdf:false).Count);
				Assert.AreEqual(1,_listAsked.Count);
				Assert.AreEqual(1,new OpenPmsDentalBusiness.SheetDrawingJob().CreatePdf(sheet).PageCount);
				Assert.AreEqual((name,10f),(sheet.SheetFields[0].FieldValue,sheet.SheetFields[0].FontSize),"Also after a PDF: it may be saved.");
			}
		}

		[TestMethod]
		public void WithoutRoomForThisEither_ALabelAndALabSlipAreRefused_AndALetterIsNot() {
			foreach(SheetTypeEnum sheetType in new[] { SheetTypeEnum.LabelPatient,SheetTypeEnum.LabSlip,SheetTypeEnum.PatientLetter }) {
				_listAsked.Clear();
				bool isGoingOn=false;
				List<string> listMessages=WindowRig.Run(() => isGoingOn=SheetTextCutL.MayGoOn(NewSheet(sheetType,sheetType==SheetTypeEnum.LabelPatient ? "nameFL" : "patient.nameFL",60),isPaper:true,isPdf:false));
				Assert.AreEqual(sheetType==SheetTypeEnum.PatientLetter,isGoingOn,sheetType.ToString());
				Assert.AreEqual(isGoingOn ? 0 : 1,listMessages.Count,string.Join(" | ",listMessages));
				Assert.AreEqual(isGoingOn ? 1 : 0,_listAsked.Count);
				StringAssert.Contains(isGoingOn ? _listAsked[0] : listMessages[0],"- the patient's name");
			}
		}

		///<summary>The built-in papers that a patient signs.</summary>
		[TestMethod]
		[DataRow(SheetInternalType.FinancialAgreement)]
		[DataRow(SheetInternalType.HIPAA)]
		public void ABuiltInPaperToSign_IsRefusedWithAPartOfTheLastName(SheetInternalType sheetInternalType) {
			foreach((string lastName,bool isGoingOnExpected) in new[] { ("Papertrail-Longlastname-Hyphenated",true),("Papertrail-Longlastname-Hyphenated-Overlongname-Specialistson-Thirdname-Fourthname-Fifthname",false) }) {
				Sheet sheet=SheetUtil.CreateSheet(SheetsInternal.GetSheetDef(sheetInternalType),_patient.PatNum);
				sheet.SheetFields.Where(x => x.FieldType==SheetFieldType.InputField).ToList().ForEach(x => x.FieldValue=x.FieldName=="LName" ? lastName : "");
				bool isGoingOn=!isGoingOnExpected;
				List<string> listMessages=WindowRig.Run(() => isGoingOn=SheetTextCutL.MayGoOn(sheet,isPaper:true,isPdf:true));
				Assert.AreEqual(isGoingOnExpected,isGoingOn,string.Join(" ",listMessages));
				Assert.AreEqual(0,_listAsked.Count,string.Join(" ",_listAsked));
				Assert.IsTrue(isGoingOnExpected || listMessages.Single().Contains("- the last name"),string.Join(" ",listMessages));
			}
		}

		///<summary>A referral is read for it, and the providers are in memory. Titles and middle names go first; Jr stays.</summary>
		[TestMethod]
		public void TheNamesOfAReferralAndADoctor_AreShortenedToo() {
			Referral referral=new Referral { FName="Bartholomew",MName="Alexander",LName="Overlongname Jr",Title="DMD",IsDoctor=true };
			Referrals.Insert(referral);
			Provider provider=new Provider { Abbr="FITDOC",FName="Anna",MI="M",LName="van der Madeup",Suffix="DDS" };
			Providers.Insert(provider);
			Referrals.RefreshCache();
			Providers.RefreshCache();
			foreach((string fieldName,string text,string expected) in new[] { ("referral.nameFL",referral.GetNameFL(),"Bartholomew Overlongname Jr"),("patient.priProvNameFL",provider.GetFormalName(),"Anna van der Madeup") }) {
				_listAsked.Clear();
				Sheet sheet=NewSheet(SheetTypeEnum.ReferralLetter,fieldName,fieldName=="referral.nameFL" ? 130 : 90);
				sheet.SheetFields[0].FieldValue=text;
				sheet.Parameters=new List<SheetParameter> { new SheetParameter(true,"ReferralNum") { ParamValue=referral.ReferralNum } };
				Assert.IsTrue(SheetTextCutL.MayGoOn(sheet,isPaper:true,isPdf:false));
				StringAssert.Contains(_listAsked.Single(),": "+expected+"\r\n",text);
			}
		}

		///<summary>"M. Papertrail" has room, and could be the sister.</summary>
		[TestMethod]
		public void OnALabSlip_TheFirstNameIsNeverAnInitial() {
			_patient.FName="Maximiliana";
			_patient.MiddleI="Q";
			_patient.LName="Papertrail";
			Patients.Update(_patient,Patients.GetPat(_patient.PatNum));
			foreach((int width,bool isGoingOnExpected) in new[] { (100,true),(62,false) }) {
				bool isGoingOn=false;
				_listAsked.Clear();
				List<string> listMessages=WindowRig.Run(() => isGoingOn=SheetTextCutL.MayGoOn(NewSheet(SheetTypeEnum.LabSlip,"patient.nameFL",width),isPaper:true,isPdf:false));
				Assert.AreEqual(isGoingOnExpected,isGoingOn,width+": "+string.Join(" ",listMessages.Concat(_listAsked)));
				Assert.IsFalse(string.Join(" ",_listAsked).Contains("M. Papertrail"));
			}
		}

		///<summary>A built-in lab slip that was stored and is opened again: "Patient: [nameFL]" is still known to be a name.</summary>
		[TestMethod]
		public void AStoredLabSlip_WithoutRoomForThePatientsName_IsRefused() {
			SheetFieldDef sheetFieldDef=SheetsInternal.GetSheetDef(SheetInternalType.LabSlip).SheetFieldDefs.Single(x => x.FieldValue=="Patient: [nameFL]");
			Sheet sheet=NewSheet(SheetTypeEnum.LabSlip,"",70);
			sheet.DateTimeSheet=new DateTime(2027,1,1);
			SheetField sheetField=sheet.SheetFields[0];
			(sheetField.FieldType,sheetField.FieldValue,sheetField.SheetFieldDefNum)=(SheetFieldType.StaticText,"Patient: "+_patient.GetNameFL(),sheetFieldDef.SheetFieldDefNum);
			long sheetNum=Sheets.Insert(sheet);
			sheetField.SheetNum=sheetNum;
			SheetFields.Insert(sheetField);
			sheet=Sheets.GetSheet(sheetNum);
			Assert.IsNull(sheet.InternalType,"Else this shows nothing.");
			bool isGoingOn=true;
			List<string> listMessages=WindowRig.Run(() => isGoingOn=SheetTextCutL.MayGoOn(sheet,isPaper:true,isPdf:false));
			Assert.IsFalse(isGoingOn,string.Join(" ",listMessages.Concat(_listAsked)));
			Assert.AreEqual(1,listMessages.Count);
		}

		///<summary>Treatment Finder's letters: what the user agreed to is in the PDF, and the sheets that are saved afterwards have neither the smaller letters nor the shorter name.</summary>
		[TestMethod]
		public void OnePdfOfSeveralLetters_IsAskedAboutFirst_AndTheSheetsStayAsTheyAre() {
			List<Sheet> listSheets=new List<Sheet> { NewSheet(SheetTypeEnum.PatientLetter,"patient.nameFL",150),NewSheet(SheetTypeEnum.PatientLetter,"patient.nameFL",150) };
			listSheets.ForEach(x => SheetUtil.CalculateHeights(x));
			PdfSharp.Pdf.PdfDocument? pdfDocument=OpenPmsDental.SheetPrinting.CreatePdfOfSheets(listSheets);
			Assert.AreEqual(1,_listAsked.Count,"One question for all of them.");
			Assert.AreEqual(2,pdfDocument!.PageCount);
			string text=GetText(pdfDocument);
			StringAssert.Contains(text,"M. Papertrail-Longlastname");
			Assert.IsFalse(text.Contains("Wilhelmina"),text);
			Assert.IsTrue(listSheets.All(x => x.SheetFields[0].FieldValue==_patient.GetNameFL() && x.SheetFields[0].FontSize==10f));
			SheetTextCutL.FuncAskOverride=x => false;
			Assert.IsNull(OpenPmsDental.SheetPrinting.CreatePdfOfSheets(listSheets));
		}

		///<summary>The heading above the patient was too narrow for the specialist's fields to push it: it stayed beside their city line, and the patient's name moved down without it.</summary>
		[TestMethod]
		public void AReferralSlip_TheHeadingOfThePatient_StaysAboveThePatient() {
			Referral referral=new Referral { FName="Bartholomew Alexander",MName="",LName="Overlongname-Specialistson-Hammersmithers",Title="DMD",Address="12345 Southwest Extraordinarily Long Example Boulevard",
				Address2="Building 27, Apartment 1204B, second entrance",City="Example-upon-Longriver",ST="WA",Zip="98000-1234",Telephone="5555550123",IsDoctor=true };
			Referrals.Insert(referral);
			Referrals.RefreshCache();
			foreach(bool isPdf in new[] { false,true }) {
				Sheet sheet=SheetUtil.CreateSheet(SheetsInternal.GetSheetDef(SheetInternalType.ReferralSlip),_patient.PatNum);
				SheetParameter.SetParameter(sheet,"PatNum",_patient.PatNum);
				SheetParameter.SetParameter(sheet,"ReferralNum",referral.ReferralNum);
				SheetFiller.FillFields(sheet);
				sheet=SheetTextFit.LayOutCopy(sheet,isPdf);
				SheetField heading=sheet.SheetFields.Single(x => x.FieldType==SheetFieldType.StaticText && x.FieldValue=="Patient");
				SheetField name=sheet.SheetFields.Single(x => x.FieldName=="patient.nameFL");
				SheetField city=sheet.SheetFields.Single(x => x.FieldName=="referral.cityStateZip");
				Assert.IsTrue(name.YPos>192,"Else this shows nothing. "+name.YPos);
				Assert.AreEqual(22,name.YPos-heading.YPos,"isPdf "+isPdf);
				Assert.IsTrue(heading.YPos>=city.YPos+city.Height,"isPdf "+isPdf+" "+heading.YPos+" "+city.YPos);
			}
		}

		///<summary>The notes of the built-in referral slip end five hundredths of an inch above the end of the paper, and an address with a second line pushed their empty end onto a second paper, which had nothing on it.</summary>
		[TestMethod]
		public void AReferralSlip_HasNoEmptySecondPaper() {
			Patient patientOld=_patient.Copy();
			(_patient.Address,_patient.Address2,_patient.City,_patient.State,_patient.Zip)=("12345 Southwest Extraordinarily Long Example Boulevard","Building 27, Apartment 1204B","Sampletown","WA","98000");
			Patients.Update(_patient,patientOld);
			Referral referral=new Referral { FName="Bartholomew",MName="",LName="Overlongname-Specialistson",Title="DMD",Address="1 Sample St",Address2="Suite 4",City="Sampletown",ST="WA",Zip="98000",Telephone="5555550123",IsDoctor=true };
			Referrals.Insert(referral);
			Referrals.RefreshCache();
			Sheet MakeSlip(string notes) {
				Sheet sheet=SheetUtil.CreateSheet(SheetsInternal.GetSheetDef(SheetInternalType.ReferralSlip),_patient.PatNum);
				SheetParameter.SetParameter(sheet,"PatNum",_patient.PatNum);
				SheetParameter.SetParameter(sheet,"ReferralNum",referral.ReferralNum);
				SheetFiller.FillFields(sheet);
				sheet.SheetFields.Single(x => x.FieldName=="notes").FieldValue=notes;
				return sheet;
			}
			int CountPapers(Sheet sheet,bool isPdf) {
				return isPdf ? new OpenPmsDentalBusiness.SheetDrawingJob().CreatePdf(sheet).PageCount : Sheets.CalculatePageCount(SheetTextFit.LayOutCopy(sheet,isPdf:false),new System.Drawing.Printing.Margins(0,0,40,60));
			}
			foreach(bool isPdf in new[] { false,true }) {
				Assert.AreEqual(1,CountPapers(MakeSlip(""),isPdf),"Nothing is on the second one.");
				Assert.AreEqual(1,CountPapers(MakeSlip("Please see tooth 3."),isPdf),"The notes have room on the first.");
				Assert.AreEqual(2,CountPapers(MakeSlip(string.Join("\r\n",Enumerable.Range(1,16).Select(x => "Line "+x))),isPdf),"All of the notes are needed.");
				Sheet sheetFrame=MakeSlip("");
				SheetField sheetFieldLine=sheetFrame.SheetFields[0].Copy();
				(sheetFieldLine.FieldType,sheetFieldLine.FieldName,sheetFieldLine.FieldValue,sheetFieldLine.XPos,sheetFieldLine.YPos,sheetFieldLine.Width,sheetFieldLine.Height)=(SheetFieldType.Line,"","",25,700,300,0);
				sheetFieldLine.GrowthBehavior=GrowthBehaviorEnum.None;
				sheetFrame.SheetFields.Add(sheetFieldLine);
				Assert.AreEqual(2,CountPapers(sheetFrame,isPdf),"A line to write on is something.");
			}
			//The names take a second line in the size of the other texts before they get smaller
			Sheet sheetLaidOut=SheetTextFit.LayOutCopy(MakeSlip(""),isPdf:false);
			foreach(string fieldName in new[] { "patient.nameFL","referral.nameFL" }) {
				SheetField sheetField=sheetLaidOut.SheetFields.Single(x => x.FieldName==fieldName);
				Assert.AreEqual(9f,sheetField.FontSize,fieldName);
				Assert.IsTrue(sheetField.Height>20,fieldName+" "+sheetField.Height);
			}
			Sheet sheetPdf=MakeSlip("");
			new OpenPmsDentalBusiness.SheetDrawingJob().CreatePdf(sheetPdf);
			Assert.AreEqual(240,sheetPdf.SheetFields.Single(x => x.FieldName=="notes").Height,"The sheet may be saved.");
		}

		///<summary>Notes of any length: whatever is left out of the field's empty end, its text is never cut by it, on paper or in a PDF, and the sheet that may be saved has the field where it was.</summary>
		[TestMethod]
		public void AnEmptyEnd_IsLeftOut_AndNothingElse() {
			int countTrimmed=0;
			for(int lines=0;lines<=24;lines++) {
				foreach(bool isPdf in new[] { false,true }) {
					Sheet sheet=NewSheet(SheetTypeEnum.PatientLetter,"patient.nameFL",400);
					(sheet.Width,sheet.Height)=(450,650);
					SheetField sheetFieldNotes=sheet.SheetFields[0].Copy();
					(sheetFieldNotes.FieldType,sheetFieldNotes.FieldName,sheetFieldNotes.FieldValue,sheetFieldNotes.YPos,sheetFieldNotes.Height)=(SheetFieldType.InputField,"notes",string.Join("\r\n",Enumerable.Range(1,lines).Select(x => "Jog "+x)),430,330);
					SheetField sheetFieldEmpty=sheetFieldNotes.Copy();
					(sheetFieldEmpty.FieldValue,sheetFieldEmpty.FieldName,sheetFieldEmpty.XPos,sheetFieldEmpty.YPos,sheetFieldEmpty.Width,sheetFieldEmpty.Height)=("","misc",200,1700,100,20);//wholly on a page further down
					sheet.SheetFields.Add(sheetFieldNotes);
					sheet.SheetFields.Add(sheetFieldEmpty);
					Sheet sheetLaidOut=SheetTextFit.LayOutCopy(sheet,isPdf);
					Assert.AreEqual(0,SheetTextFit.FindCut(sheetLaidOut,isPdf).Count,lines+" lines, PDF "+isPdf);
					if(sheetLaidOut.SheetFields.Exists(x => x.FieldName=="notes" && x.HeightUntrimmed!=-1)) {
						countTrimmed++;
					}
					Assert.IsTrue(Sheets.CalculatePageCount(sheetLaidOut,new System.Drawing.Printing.Margins(0,0,40,60))<=2,"Nothing is on the third one.");
					SheetUtil.UntrimHeights(sheetLaidOut);
					SheetField sheetFieldAfter=sheetLaidOut.SheetFields.Single(x => x.FieldName=="misc");
					Assert.AreEqual((1700,20),(sheetFieldAfter.YPos,sheetFieldAfter.Height));
				}
			}
			Assert.IsTrue(countTrimmed>10,countTrimmed.ToString());
		}

		private static string GetText(PdfSharp.Pdf.PdfDocument pdfDocument) {
			using System.IO.MemoryStream memoryStream=new System.IO.MemoryStream();
			pdfDocument.Save(memoryStream,closeStream:false);
			memoryStream.Position=0;
			using PdfSharp.Pdf.PdfDocument pdfDocumentRead=PdfSharp.Pdf.IO.PdfReader.Open(memoryStream,PdfSharp.Pdf.IO.PdfDocumentOpenMode.Import);
			return string.Concat(pdfDocumentRead.Pages.Cast<PdfSharp.Pdf.PdfPage>().Select(x => PdfRead.ExtractText(x)));
		}

		///<summary>A practice that uses the text label for its patients: the second line of the address was missing.</summary>
		[TestMethod]
		public void TheTextLabelOfAPatient_HasTheSecondAddressLine() {
			foreach((string address2,string expected) in new[] { ("Apartment 4","Jane Sample\r\n1 Sample St\r\nApartment 4\r\nSampletown, WA 98000\r\n"),("","Jane Sample\r\n1 Sample St\r\nSampletown, WA 98000\r\n") }) {
				Patient patientOld=Patients.GetPat(_patient.PatNum);
				(_patient.FName,_patient.LName,_patient.Address,_patient.Address2,_patient.City,_patient.State,_patient.Zip)=("Jane","Sample","1 Sample St",address2,"Sampletown","WA","98000");
				Patients.Update(_patient,patientOld);
				Sheet sheet=SheetUtil.CreateSheet(SheetsInternal.GetSheetDef(SheetInternalType.LabelText));
				SheetParameter.SetParameter(sheet,"PatNum",_patient.PatNum);
				SheetFiller.FillFields(sheet);
				Assert.AreEqual(expected,sheet.SheetFields.Single(x => x.FieldName=="text").FieldValue);
			}
		}

		///<summary>Nobody reads the patient for a name that has room.</summary>
		[TestMethod]
		public void ANameWithRoom_IsNotLookedUp() {
			Sheet sheet=NewSheet(SheetTypeEnum.LabelPatient,"nameFL",400);
			sheet.PatNum=long.MaxValue;
			Assert.IsTrue(SheetTextCutL.MayGoOn(sheet,isPaper:true,isPdf:true));
			Assert.AreEqual(0,_listAsked.Count);
		}
	}
}
