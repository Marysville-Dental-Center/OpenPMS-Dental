// Printing a sheet whose text does not fit: a prescription is refused before a printer is chosen, and the window of a filled sheet stays open when the user says No. The list of a sheet's layout
// keeps what it is a list of. The program's own windows, never shown, on a scratch database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class SheetCutTextDbTests {
		private const string LONG="Take one tablet by mouth every six hours with food as needed for pain. Do not take more than four tablets in one day. Do not drive while you take this medicine.";
		private Patient _patient=new Patient();
		private Userod? _userodBefore;
		private readonly List<string> _listAsked=new List<string>();

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			_userodBefore=Security.CurUser;
			_patient=PatientT.CreatePatient(suffix:"CutText",lName:"Sample",fName:"Jane");
			SheetTextCutL.FuncAskOverride=x => {
				_listAsked.Add(x);
				return false;
			};
		}

		[TestCleanup]
		public void TestCleanup() {
			SheetTextCutL.FuncAskOverride=null;
			Security.CurUser=_userodBefore;
			PrefT.RevertPrefChanges();
		}

		#region Printing
		private static SheetField Field(SheetFieldType sheetFieldType,string fieldName,string fieldValue,int y,int height) {
			return new SheetField { FieldType=sheetFieldType,FieldName=fieldName,FieldValue=fieldValue,XPos=20,YPos=y,Width=200,Height=height,FontName="Arial",FontSize=9,RadioButtonGroup="",
				RadioButtonValue="",ReportableName="",UiLabelMobile="",UiLabelMobileRadioButton="" };
		}

		private Sheet NewSheet(SheetTypeEnum sheetType,params SheetField[] arraySheetFields) {
			return new Sheet { IsNew=true,PatNum=_patient.PatNum,DateTimeSheet=DateTime.Now,SheetType=sheetType,Description="Synthetic",FontName="Arial",FontSize=9,Width=850,Height=1100,InternalNote="",
				Parameters=new List<SheetParameter>(),SheetFields=arraySheetFields.ToList() };
		}

		[TestMethod]
		public void Prescription_IsRefused_BeforeAPrinterIsChosen() {
			bool isPrinted=true;
			List<string> listMessages=WindowRig.Run(() => isPrinted=OpenPmsDental.SheetPrinting.PrintRx(NewSheet(SheetTypeEnum.Rx,Field(SheetFieldType.OutputText,"Sig",LONG,20,28)),new RxPat { Drug="Synthetic 500 mg tab" }));
			Assert.IsFalse(isPrinted,"So its status does not become Printed.");
			Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[0],"The prescription is not printed");
			StringAssert.Contains(listMessages[0],"the directions");
		}

		[TestMethod]
		public void SeveralSheets_AreOneQuestion_BeforeAPrinterIsChosen() {
			List<Sheet> listSheets=Enumerable.Range(0,3).Select(x => NewSheet(SheetTypeEnum.RoutingSlip,Field(SheetFieldType.OutputText,"note",LONG,20,15))).ToList();
			List<string> listMessages=WindowRig.Run(() => OpenPmsDental.SheetPrinting.PrintBatch(listSheets));
			Assert.AreEqual(0,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(_listAsked.Single(),"Synthetic: note (3 sheets)");
		}

		///<summary>With No the window stays open, with the sheet as it was filled: Print, PDF and E-mail.</summary>
		[TestMethod]
		public void FilledSheet_StaysOpen_WhenTheUserSaysNo() {
			long sheetNum=Sheets.Insert(NewSheet(SheetTypeEnum.PatientForm));
			SheetField sheetField=Field(SheetFieldType.InputField,"misc",LONG,20,40);
			sheetField.SheetNum=sheetNum;
			SheetFields.Insert(sheetField);
			foreach(string button in new[] { "butPrint_Click","butPDF_Click","butEmail_Click" }) {
				_listAsked.Clear();
				List<string> listMessages=WindowRig.Run(() => {
					using FormSheetFillEdit formSheetFillEdit=new FormSheetFillEdit { SheetCur=Sheets.GetSheet(sheetNum) };
					Assert.AreNotEqual(IntPtr.Zero,formSheetFillEdit.Handle);
					WindowRig.Call(formSheetFillEdit,"FormSheetFillEdit_Load");
					WindowRig.Call(formSheetFillEdit,button);
					Assert.AreEqual(DialogResult.None,formSheetFillEdit.DialogResult,button);
					Assert.AreEqual(LONG,formSheetFillEdit.SheetCur.SheetFields.Single(x => x.FieldType==SheetFieldType.InputField).FieldValue,button);
				});
				Assert.AreEqual(0,listMessages.Count,button+": "+string.Join(" | ",listMessages));
				Assert.AreEqual(1,_listAsked.Count,button);
			}
		}

		///<summary>A prescription's sheet in the window of a filled sheet: refused, and the Audit Trail has no print and no PDF.</summary>
		[TestMethod]
		public void FilledPrescription_IsRefused_AndNothingSaysItWasMade() {
			long sheetNum=Sheets.Insert(NewSheet(SheetTypeEnum.Rx));
			SheetField sheetField=Field(SheetFieldType.OutputText,"Sig",LONG,20,28);
			sheetField.SheetNum=sheetNum;
			SheetFields.Insert(sheetField);
			foreach(string button in new[] { "butPrint_Click","butPDF_Click" }) {
				List<string> listMessages=WindowRig.Run(() => {
					using FormSheetFillEdit formSheetFillEdit=new FormSheetFillEdit { SheetCur=Sheets.GetSheet(sheetNum) };
					Assert.AreNotEqual(IntPtr.Zero,formSheetFillEdit.Handle);
					WindowRig.Call(formSheetFillEdit,"FormSheetFillEdit_Load");
					WindowRig.Call(formSheetFillEdit,button);
					Assert.AreEqual(DialogResult.None,formSheetFillEdit.DialogResult,button);
				});
				StringAssert.Contains(listMessages.Single(),"the directions",button);
			}
			Assert.AreEqual(0,_listAsked.Count);
			Assert.AreEqual(0,OpenPmsDentalBusiness.DataCore.GetTable("SELECT 1 FROM securitylog WHERE PatNum="+_patient.PatNum+" AND (LogText LIKE '%print%' OR LogText LIKE '%pdf%')").Rows.Count);
		}

		#region The built-in prescription
		///<summary>The program's own prescription, filled by the program.</summary>
		private static Sheet NewRx(string nameF,string nameL,string address,string city,string sig) {
			Patient patient=PatientT.CreatePatient(suffix:"",lName:nameL,fName:nameF);
			Patient patientOld=patient.Copy();
			patient.Address=address;
			patient.Address2="";
			patient.City=city;
			patient.State="WA";
			patient.Zip="98000";
			patient.HmPhone="(555)555-0123";
			patient.Birthdate=new DateTime(1980,5,4);
			Patients.Update(patient,patientOld);
			RxPat rxPat=new RxPat { PatNum=patient.PatNum,ProvNum=PrefC.GetLong(PrefName.PracticeDefaultProv),RxDate=new DateTime(2026,3,2),Drug="Synthetic 500 mg tab",Sig=sig,Disp="20",Refills="0",Notes="" };
			rxPat.RxNum=RxPats.Insert(rxPat);
			Sheet sheet=SheetUtil.CreateSheet(SheetsInternal.GetSheetDef(SheetInternalType.Rx),patient.PatNum);
			SheetParameter.SetParameter(sheet,"RxNum",rxPat.RxNum);
			SheetFiller.FillFields(sheet);
			return sheet;
		}

		private const string NAME25="Maximiliana Sampletonhamm";
		private const string NAME40="Maximiliana-Alexa Sampleton-Featherstone";
		private const string NAME95="Maximiliana-Alexandrina-Wilhelmina-Hermina-Gwendolyn Sampleton-Featherstonehaugh-Hammersmithers";
		private const string NAME148="Maximiliana-Alexandrina-Wilhelmina-Hermina-Gwendolyn-Emmanuella-Wilhelmina Sampleton-Featherstonehaugh-Hammersmithers-Wommersmith-Mammersmith-Hammond";
		///<summary>As many letters as the database keeps of a prescription's directions: 255. Four lines on the built-in prescription, which is what it has room for.</summary>
		private const string LONGEST="Take one tablet by mouth every six hours with food for three days. After that, take one tablet only when you need it, and no more than three in one day. Drink a full glass of water with each one. Stop and call us at 555-0100 if your skin itches or is red.";
		private const string FIVE_LINES="Morning: one tablet\r\nNoon: one tablet\r\nEvening: one tablet\r\nNight: none\r\nStop after five days";

		///<summary>What becomes of it, on paper and as a PDF: which fields are smaller (not below 6 points for a name, and never the directions, which have 8 already), and whether it is asked about or refused.</summary>
		[TestMethod]
		[DataRow("Jane Sample","1 Sample St","Sampletown","Take one tablet twice a day","","")]
		[DataRow(NAME25,"1 Sample St","Sampletown",LONGEST,"","")]
		[DataRow(NAME40,"1 Sample St","Sampletown",LONGEST,"","")]
		[DataRow(NAME95,"1 Sample St","Sampletown",LONGEST,"pat.nameFL","")]
		[DataRow(NAME148,"1 Sample St","Sampletown",LONGEST,"","asked: the patient's name")]
		[DataRow("Jane Sample","12345 North Sample Boulevard Extension, Building 12, Apartment 3456","Sampletown",LONGEST,"","")]//this field grows
		[DataRow("Jane Sample","1 Sample St","Upper Sampletown-on-the-River",LONGEST,"","")]
		[DataRow("Jane Sample","1 Sample St","Sampletown",FIVE_LINES,"","refused: the directions")]
		[DataRow(NAME148,"1 Sample St","Sampletown",FIVE_LINES,"","refused: the directions")]
		public void BuiltInPrescription(string name,string address,string city,string sig,string smaller,string outcome) {
			Assert.IsTrue(sig!=LONGEST || (sig.Length>=250 && sig.Length<=255),sig.Length.ToString());
			Sheet sheet=NewRx(name.Split(' ')[0],name.Split(' ')[1],address,city,sig);
			Assert.AreEqual(name.Replace(" ","   "),sheet.SheetFields.Single(x => x.FieldName=="pat.nameFL").FieldValue,"With the room of a middle initial, as the program writes it there.");
			foreach(bool isPdf in new[] { false,true }) {
				string what=isPdf ? "PDF" : "paper";
				_listAsked.Clear();
				bool isGoingOn=true;
				List<string> listMessages=WindowRig.Run(() => isGoingOn=SheetTextCutL.MayGoOn(sheet,isPaper:!isPdf,isPdf:isPdf));
				string shown=string.Join(" ",listMessages.Concat(_listAsked));
				Assert.AreEqual(outcome.StartsWith("asked") ? 1 : 0,_listAsked.Count,what+": "+shown);
				Assert.AreEqual(outcome.StartsWith("refused") ? 1 : 0,listMessages.Count,what+": "+shown);
				Assert.AreEqual(outcome=="",isGoingOn,what);
				if(outcome!="") {
					StringAssert.Contains(shown,"- "+outcome.Split(new[] { ": " },StringSplitOptions.None)[1],what);
				}
				Sheet sheetLaidOut=sheet.Copy();
				List<SheetField> listInOrder=sheetLaidOut.SheetFields.ToList();//the layout sorts them
				SheetUtil.CalculateHeights(sheetLaidOut,null,null,true,0,0,isPrintingOnly:!isPdf);
				SheetTextFit.MakeFit(sheetLaidOut,isPdf);
				List<SheetField> listSmaller=listInOrder.Where((x,i) => x.FontSize<sheet.SheetFields[i].FontSize).ToList();
				Assert.AreEqual(smaller,string.Join(" ",listSmaller.Select(x => x.FieldName)),what);
				Assert.IsTrue(listSmaller.All(x => x.FontSize>=6f),what);
				Assert.AreEqual(8f,sheetLaidOut.SheetFields.Single(x => x.FieldName=="Sig").FontSize,what);
				AssertNothingTouches(sheetLaidOut,what);
			}
		}

		///<summary>No text stands in another one, in a check box or in the line for the signature.</summary>
		private static void AssertNothingTouches(Sheet sheet,string what) {
			List<SheetField> listTexts=sheet.SheetFields.FindAll(x => x.FieldType==SheetFieldType.OutputText || x.FieldType==SheetFieldType.StaticText);
			List<SheetField> listBoxes=sheet.SheetFields.FindAll(x => x.FieldType==SheetFieldType.Rectangle || (x.FieldType==SheetFieldType.Line && x.Height==0 && x.XPos%549>200));
			Assert.IsTrue(listTexts.Count>20 && listBoxes.Count>=3,what+": "+listTexts.Count+" texts, "+listBoxes.Count+" boxes");
			foreach(SheetField field in listTexts) {
				if(field.FieldName=="Sig" || field.FieldName=="pat.nameFL" || field.FieldName=="pat.cityStateZip") {
					Assert.AreEqual(525f,field.XPos+field.Width*1.04f,1f,what+": on paper, which gives a text 4% more, they end where the sheet's rule does.");
				}
				foreach(SheetField fieldOther in listTexts.Concat(listBoxes).Where(x => x!=field)) {
					Rectangle rectangleOther=new Rectangle(fieldOther.XPos,fieldOther.YPos,fieldOther.Width,Math.Max(fieldOther.Height,1));
					Assert.IsFalse(new Rectangle(field.XPos,field.YPos,field.Width,field.Height).IntersectsWith(rectangleOther),
						what+": "+SheetTextFit.GetName(field)+" "+field.YPos+"+"+field.Height+" and "+SheetTextFit.GetName(fieldOther)+" "+fieldOther.YPos+"+"+fieldOther.Height);
				}
			}
		}

		///<summary>Each of the four prescriptions of Rx Multi has every field where the single one has it.</summary>
		[TestMethod]
		public void BuiltInPrescriptions_AreTheSame_OneOrFourOnAPage() {
			string Place(SheetFieldDef x,int xPos,int yPos) => (x.FieldName=="" ? x.FieldValue : x.FieldName.TrimEnd('2','3','4'))+" "+(x.XPos-xPos)+","+(x.YPos-yPos)+" "+x.Width+"x"+x.Height+" "+x.FontSize;
			bool IsText(SheetFieldDef x) => x.FieldType==SheetFieldType.OutputText || x.FieldType==SheetFieldType.StaticText;
			List<SheetFieldDef> listMulti=SheetsInternal.GetSheetDef(SheetInternalType.RxMulti).SheetFieldDefs.FindAll(IsText);
			//the clinic's address and city stand one higher in the two upper ones, as they always have
			List<string> listSingle=SheetsInternal.GetSheetDef(SheetInternalType.Rx).SheetFieldDefs.FindAll(IsText).Where(x => x.YPos>=100).Select(x => Place(x,0,0)).OrderBy(x => x,StringComparer.Ordinal).ToList();
			Assert.AreEqual(19,listSingle.Count);
			for(int i=0;i<4;i++) {
				int xPos=549*(i%2);
				int yPos=424*(i/2);
				CollectionAssert.AreEqual(listSingle,listMulti.Where(x => x.XPos/549==i%2 && x.YPos/424==i/2 && x.YPos-yPos>=100).Select(x => Place(x,xPos,yPos)).OrderBy(x => x,StringComparer.Ordinal).ToList(),"prescription "+(i+1));
			}
		}

		///<summary>The patient's instructions take the lines that they need, and go on to a second page; a short one leaves the sheet on one page.</summary>
		[TestMethod]
		public void BuiltInInstructions_TakeTheLinesTheyNeed() {
			foreach((int count,int pages) in new[] { (1,1),(6,1),(20,2) }) {
				Sheet sheet=SheetUtil.CreateSheet(SheetsInternal.GetSheetDef(SheetInternalType.RxInstruction));
				sheet.SheetFields.Single(x => x.FieldName=="rxpat.PatientInstruction").FieldValue=string.Join(" ",Enumerable.Repeat(LONG,count));
				foreach(bool isPdf in new[] { false,true }) {
					Assert.AreEqual(0,SheetTextFit.FindCutBefore(sheet,isPdf).Count,count+" "+isPdf);
				}
				Assert.AreEqual(pages,new SheetDrawingJob().CreatePdf(sheet.Copy()).PageCount,count.ToString());
			}
		}

		///<summary>A layout that a practice made from the built-in prescription of 1.0.4 stays as it is, in the database and on paper: only the sheets inside the program have changed.</summary>
		[TestMethod]
		public void APracticesOwnPrescription_StaysAsItWas() {
			SheetDef sheetDef=SheetsInternal.GetSheetDef(SheetInternalType.Rx);
			sheetDef.Description="Synthetic own prescription";
			sheetDef.IsNew=true;
			foreach((string name,int y,int width,int height) in new[] { ("pat.nameFL",105,150,14),("pat.cityStateZip",161,170,14),("Sig",247,325,28),("Refills",282,110,14),("ProcCode",300,300,14),
				("DaysOfSupply",320,170,14) })
			{
				SheetFieldDef sheetFieldDef=sheetDef.SheetFieldDefs.Single(x => x.FieldName==name);
				(sheetFieldDef.YPos,sheetFieldDef.Width,sheetFieldDef.Height)=(y,width,height);
			}
			sheetDef.SheetFieldDefs.Single(x => x.FieldValue=="Refills:").YPos=282;
			string Rows(long sheetDefNum) => string.Join("\n",OpenPmsDentalBusiness.DataCore.GetTable("SELECT * FROM sheetfielddef WHERE SheetDefNum="+sheetDefNum+" ORDER BY SheetFieldDefNum").Rows.Cast<System.Data.DataRow>()
				.Select(x => string.Join("|",x.ItemArray)));
			long sheetDefNum=SheetDefs.InsertOrUpdate(sheetDef);
			try {
				SheetDefs.RefreshCache();
				SheetFieldDefs.RefreshCache();
				string rows=Rows(sheetDefNum);
				Assert.IsTrue(rows.Contains("|325|28|"),rows);
				Sheet sheet=SheetUtil.CreateSheet(SheetDefs.GetSheetDef(sheetDefNum));
				foreach(SheetField sheetField in sheet.SheetFields.Where(x => x.FieldType==SheetFieldType.OutputText)) {
					sheetField.FieldValue="Short";
				}
				List<SheetField> listInOrder=sheet.SheetFields.ToList();
				List<string> listBefore=listInOrder.ConvertAll(x => x.FieldName+" "+x.XPos+","+x.YPos+" "+x.Width+"x"+x.Height+" "+x.FontSize);
				Assert.IsTrue(listBefore.Contains("Sig 120,247 325x28 8") && listBefore.Contains("Refills 135,282 110x14 8"));
				SheetUtil.CalculateHeights(sheet,null,null,true,0,0,isPrintingOnly:true);
				SheetTextFit.MakeFit(sheet,isPdf:false);
				CollectionAssert.AreEqual(listBefore,listInOrder.ConvertAll(x => x.FieldName+" "+x.XPos+","+x.YPos+" "+x.Width+"x"+x.Height+" "+x.FontSize));
				Assert.AreEqual(rows,Rows(sheetDefNum));
			}
			finally {
				SheetDefs.DeleteObject(sheetDefNum);
				SheetDefs.RefreshCache();
				SheetFieldDefs.RefreshCache();
			}
		}
		#endregion The built-in prescription

		///<summary>The program's own sheets, with a short word in every field and their own fixed text: each has room, so nobody is asked about a sheet that is as it was made.</summary>
		[TestMethod]
		public void BuiltInSheets_WithShortText_AreNotAskedAbout() {
			List<string> listFound=new List<string>();
			int count=0;
			foreach(SheetInternalType sheetInternalType in Enum.GetValues(typeof(SheetInternalType))) {
				SheetDef sheetDef=SheetsInternal.GetSheetDef(sheetInternalType);
				if(sheetDef==null || sheetDef.SheetFieldDefs==null || sheetDef.SheetType==SheetTypeEnum.PatientDashboard || sheetDef.SheetType==SheetTypeEnum.PatientDashboardWidget) {
					continue;//a dashboard is never printed
				}
				Sheet sheet=NewSheet(sheetDef.SheetType);
				sheet.PatNum=0;
				sheet.Width=sheetDef.Width;
				sheet.Height=sheetDef.Height;
				sheet.IsLandscape=sheetDef.IsLandscape;
				foreach(SheetFieldDef sheetFieldDef in sheetDef.SheetFieldDefs.Where(x => x.FieldType==SheetFieldType.InputField || x.FieldType==SheetFieldType.OutputText
					|| x.FieldType==SheetFieldType.StaticText || x.FieldType==SheetFieldType.ComboBox))
				{
					sheet.SheetFields.Add(new SheetField { FieldType=sheetFieldDef.FieldType,FieldName=sheetFieldDef.FieldName,XPos=sheetFieldDef.XPos,YPos=sheetFieldDef.YPos,Width=sheetFieldDef.Width,
						Height=sheetFieldDef.Height,FontName=sheetFieldDef.FontName,FontSize=sheetFieldDef.FontSize,FontIsBold=sheetFieldDef.FontIsBold,GrowthBehavior=sheetFieldDef.GrowthBehavior,
						TextAlign=sheetFieldDef.TextAlign,FieldValue=sheetFieldDef.FieldType==SheetFieldType.StaticText ? sheetFieldDef.FieldValue : "Jg",ReportableName="",UiLabelMobile="",RadioButtonValue="",
						RadioButtonGroup="",UiLabelMobileRadioButton="" });
					count++;
				}
				foreach(bool isPdf in new[] { false,true }) {
					listFound.AddRange(SheetTextFit.FindCutBefore(sheet,isPdf).Select(x => sheetInternalType+(isPdf ? " PDF: " : " paper: ")+SheetTextFit.GetName(x)+" "+x.Width+"x"+x.Height+" "+x.FontName+" "+x.FontSize));
				}
			}
			Assert.IsTrue(count>300,"fields: "+count);
			Assert.AreEqual(0,listFound.Count,string.Join("\r\n",listFound));
		}
		#endregion Printing

		#region The list of a layout
		private static string SaveList(SheetFieldDef sheetFieldDef,string typeToChoose,out List<string> listMessages) {
			listMessages=WindowRig.Run(() => {
				using FormSheetFieldComboBox formSheetFieldComboBox=new FormSheetFieldComboBox { SheetFieldDefCur=sheetFieldDef,
					SheetDefCur=new SheetDef { SheetType=SheetTypeEnum.PatientForm,Width=850,Height=1100,PageCount=1 } };
				Assert.AreNotEqual(IntPtr.Zero,formSheetFieldComboBox.Handle);
				WindowRig.Call(formSheetFieldComboBox,"FormSheetFieldComboBox_Load");
				if(typeToChoose!="") {
					WindowRig.Get<OpenPmsDental.UI.ListBox>(formSheetFieldComboBox,"listComboType").SelectedItem=typeToChoose;
					WindowRig.Call(formSheetFieldComboBox,"listComboType_SelectionChangeCommitted");
				}
				WindowRig.Call(formSheetFieldComboBox,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,formSheetFieldComboBox.DialogResult);
			});
			return sheetFieldDef.FieldName;
		}

		[TestMethod]
		public void List_KeepsWhatItIsOf() {
			PrefT.UpdateBool(PrefName.EasyHidePublicHealth,false);
			Snomed snomed=new Snomed { SnomedCode="999999001",Description="Synthetic" };
			Snomeds.Insert(snomed);
			try {
				foreach(string type in new[] { "Gender Identity","Sexual Orientation","Patient Race","Patient Grade","Urgency" }) {
					SheetFieldDef sheetFieldDef=SheetFieldDef.NewComboBox("","",0,0);
					Assert.AreEqual(type,SaveList(sheetFieldDef,type,out List<string> listMessages));
					Assert.AreEqual(0,listMessages.Count,string.Join(" | ",listMessages));
					StringAssert.Contains(sheetFieldDef.FieldValue,"|");
					string fieldValue=sheetFieldDef.FieldValue;
					Assert.AreEqual(type,SaveList(sheetFieldDef,"",out _),"Opened and saved again.");
					Assert.AreEqual(fieldValue,sheetFieldDef.FieldValue);
					Assert.AreEqual("",SaveList(sheetFieldDef,"Clear",out _));
					Assert.AreEqual(";",sheetFieldDef.FieldValue);
				}
			}
			finally {
				Snomeds.Delete(snomed.SnomedNum);
			}
		}

		///<summary>A screening's own lists have names that the window does not offer. Saving one, for its place on the sheet for example, took its name, and the screening then had no race.</summary>
		[TestMethod]
		public void List_OfAScreening_KeepsItsName() {
			SheetFieldDef sheetFieldDef=SheetFieldDef.NewComboBox("Race/Ethnicity",";Unknown|Hispanic",0,0);
			Assert.AreEqual("Race/Ethnicity",SaveList(sheetFieldDef,"",out _));
			Assert.AreEqual("",sheetFieldDef.FieldValue.Split(';')[0]);
		}

		///<summary>Refused, the list that was there stays: its choices were gone.</summary>
		[TestMethod]
		public void List_RefusedWithoutPublicHealth_StaysAsItWas() {
			PrefT.UpdateBool(PrefName.EasyHidePublicHealth,true);
			SheetFieldDef sheetFieldDef=SheetFieldDef.NewComboBox("Urgency",";Unknown|Urgent",0,0);
			Assert.AreEqual("Urgency",SaveList(sheetFieldDef,"Gender Identity",out List<string> listMessages));
			StringAssert.Contains(listMessages.Single(),"Public Health is required");
			Assert.AreEqual(";Unknown|Urgent",sheetFieldDef.FieldValue);
		}
		#endregion The list of a layout
	}
}
