// SHEET-FIT (docs/specs/sheet-fit.md): on every sheet a text without room gets smaller before anybody is asked, names and addresses most, and a person's name is shortened but never loses the last name.
// Synthetic data only; no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;

namespace M2SHEETSTests {
	[TestClass]
	public class SheetFitTests {
		private const string LONG_ADDRESS="12345 Southwest Extraordinarily Long Example Boulevard\r\nBuilding 27, Apartment 1204B, second entrance";

		[TestInitialize]
		public void TestInitialize() {
			Samples.UseUsEnglish();
			Samples.RequireFonts("Arial");
		}

		private static SheetField Field(SheetFieldType sheetFieldType,string fieldName,string text,int y,int width,int height,float fontSize,GrowthBehaviorEnum growthBehavior=GrowthBehaviorEnum.None) {
			SheetField sheetField=Samples.TextField(text,"Microsoft Sans Serif",sheetFieldType:sheetFieldType,width:width,height:height);
			(sheetField.FieldName,sheetField.XPos,sheetField.YPos,sheetField.FontSize,sheetField.GrowthBehavior)=(fieldName,25,y,fontSize,growthBehavior);
			return sheetField;
		}

		private static Sheet NewSheet(SheetTypeEnum sheetType,int width,int height,params SheetField[] arrayFields) {
			return new Sheet { SheetType=sheetType,FontName="Microsoft Sans Serif",FontSize=10f,Width=width,Height=height,Description="Synthetic "+sheetType,Parameters=new List<SheetParameter>(),SheetFields=arrayFields.ToList() };
		}

		private static Sheet NewLabel(string address,string city="Example-upon-Longriver, WA 98000-1234") {
			return NewSheet(SheetTypeEnum.LabelPatient,346,108,Field(SheetFieldType.OutputText,"nameFL","Jane Sample",10,300,19,12f),
				Field(SheetFieldType.OutputText,"address",address,29,300,19,12f,GrowthBehaviorEnum.DownLocal),Field(SheetFieldType.OutputText,"cityStateZip",city,48,300,19,12f,GrowthBehaviorEnum.DownLocal));
		}

		private static string Sizes(Sheet sheet) {
			return string.Join(" ",sheet.SheetFields.OrderBy(x => x.YPos).Select(x => x.FontSize));
		}

		///<summary>With the names of its fields, which the web app's cases do not have. Its letters are a little different ones: a size may differ by a point.</summary>
		[TestMethod]
		public void TheCasesOfTheWebApp_ComeOutAlike() {
			using Stream stream=typeof(SheetFitTests).Assembly.GetManifestResourceStream("sheet-fit-cases.json")!;
			int count=0;
			foreach(JsonObject jsonCase in JsonNode.Parse(stream)!.AsArray().Select(x => x!.AsObject())) {
				JsonObject[] arrayFields=jsonCase["fields"]!.AsArray().Select(x => x!.AsObject()).ToArray();
				if(arrayFields.Any(x => x["whole"]?["shorter"]!=null)) {
					continue;//a person's name is looked up: SheetFitDbTests
				}
				string nameCase=(string)jsonCase["name"]!;
				bool isOnePage=jsonCase["onePage"]!=null;
				SheetTypeEnum sheetType=nameCase.Contains("label") ? SheetTypeEnum.LabelPatient : isOnePage ? SheetTypeEnum.DepositSlip : nameCase.Contains("lab slip") ? SheetTypeEnum.LabSlip : SheetTypeEnum.PatientLetter;
				if(sheetType==SheetTypeEnum.LabSlip) {
					continue;//its fixed text with a name needs the layout: LabSlip_ThePatientsName_IsKnownFromTheLayout
				}
				List<SheetField> listFields=arrayFields.Select(x => {
					string words=(string?)x["whole"]?["name"]??"";
					bool isAddress=(string?)x["whole"]?["is"]=="Address";
					string fieldName=!isAddress ? words : words.Contains("city line") ? "cityStateZip" : words=="the last name" ? "LName" : words.Contains("name") ? (isOnePage ? "nameFL" : "patient.nameFL")
						: words.Contains("city") ? "patient.cityStateZip" : "patient.address";
					SheetField sheetField=Field(SheetFieldType.OutputText,fieldName,((string)x["text"]!).Replace("\n","\r\n"),(int)x["y"]!,(int)x["width"]!,(int)x["height"]!,(float)x["size"]!);
					sheetField.XPos=(int)x["x"]!;
					sheetField.GrowthBehavior=x["growth"]==null ? GrowthBehaviorEnum.None : Enum.Parse<GrowthBehaviorEnum>((string)x["growth"]!);
					return sheetField;
				}).ToList();
				if(nameCase.Contains("signed form") || nameCase.Contains("without room for it at 6 points either")) {
					listFields.Add(Field(SheetFieldType.SigBox,"","",450,364,81,0f));
				}
				Sheet sheet=SheetTextFit.LayOutCopy(NewSheet(sheetType,(int)jsonCase["width"]!,(int)jsonCase["height"]!,listFields.ToArray()),isPdf:false);
				Assert.AreEqual(Math.Max(jsonCase["pages"]!.AsArray().Count,1),Sheets.CalculatePageCount(sheet,new System.Drawing.Printing.Margins(0,0,40,60)),nameCase);
				bool isRefused=SheetTextFit.FindMissing(sheet,isPdf:false).Exists(x => x.IsRefused);
				Assert.AreEqual(jsonCase["refused"]!=null,isRefused,nameCase);
				if(isRefused) {
					count++;
					continue;
				}
				string[] arrayLines=jsonCase["pages"]!.AsArray()[0]!.AsArray().Select(x => (string)x!).ToArray();
				foreach(SheetField sheetField in sheet.SheetFields.Where(x => !string.IsNullOrWhiteSpace(x.FieldValue))) {
					string first=sheetField.FieldValue.Split(new[] { ' ','\r' })[0];
					string? line=arrayLines.FirstOrDefault(x => x.Contains(": "+first));
					Assert.IsNotNull(line,nameCase+": "+first);
					float sizeWeb=float.Parse(line!.Split(' ')[3],System.Globalization.CultureInfo.InvariantCulture)*0.72f;//hundredths of an inch
					Assert.AreEqual(sizeWeb,sheetField.FontSize,1.01f,nameCase+": "+first);
				}
				count++;
			}
			Assert.IsTrue(count>=6,count.ToString());
		}

		///<summary>A practice's own layout for several prescriptions with two pages: printed when each has its drug, its directions and its signature on one paper, refused in doubt.</summary>
		[TestMethod]
		public void TwoPagesOfPrescriptions_AreRefused_WhereTheWebAppDoes() {
			int countRefused=0;
			JsonArray arrayCases=ReadShared("sheet-fit-two-pages.json");
			foreach(JsonObject jsonCase in arrayCases.Select(x => x!.AsObject())) {
				string nameCase=(string)jsonCase["name"]!;
				SheetField[] arrayFields=jsonCase["fields"]!.AsArray().Select(x => x!.AsObject()).Select(x => {
					bool isLine=(string?)x["kind"]=="line";
					bool isNumbered=x["whole"]?["part"]!=null;//else the layout's own text
					SheetField sheetField=Field(isLine ? SheetFieldType.Line : isNumbered ? SheetFieldType.OutputText : SheetFieldType.StaticText,isNumbered ? (string)x["whole"]!["name"]! : "",(string?)x["text"]??"",
						(int)x["y"]!,(int)x["width"]!,(int)x["height"]!,(float?)x["size"]??9f,x["growth"]==null ? GrowthBehaviorEnum.None : Enum.Parse<GrowthBehaviorEnum>((string)x["growth"]!));
					sheetField.XPos=(int)x["x"]!;
					sheetField.FontName=(string?)x["font"]??"Arial";
					return sheetField;
				}).ToArray();
				Sheet sheet=SheetTextFit.LayOutCopy(NewSheet(SheetTypeEnum.RxMulti,(int)jsonCase["width"]!,(int)jsonCase["height"]!,arrayFields),isPdf:false);
				Assert.AreEqual(2,Sheets.CalculatePageCount(sheet,new System.Drawing.Printing.Margins(0,0,40,60)),nameCase);
				bool isRefused=jsonCase["refused"]!=null;
				Assert.AreEqual(!isRefused,SheetPrescriptionRoom.IsOnOnePaper(sheet),nameCase);
				countRefused+=isRefused ? 1 : 0;
			}
			Assert.AreEqual(6,arrayCases.Count);
			Assert.AreEqual(4,countRefused);
		}

		private static JsonArray ReadShared(string name) {
			using Stream stream=typeof(SheetFitTests).Assembly.GetManifestResourceStream(name)!;
			return JsonNode.Parse(stream)!.AsArray();
		}

		private static SheetField ToField(JsonObject jsonField) {
			SheetField sheetField=Field(Enum.Parse<SheetFieldType>((string)jsonField["FieldType"]!),(string?)jsonField["FieldName"]??"",(string?)jsonField["FieldValue"]??"",20,300,(int?)jsonField["Height"]??14,(float?)jsonField["FontSize"]??10f);
			sheetField.ReportableName=(string?)jsonField["ReportableName"]??"";
			sheetField.UiLabelMobile=(string?)jsonField["UiLabelMobile"]??"";
			return sheetField;
		}

		///<summary>For each field that the web app has a case for: staff's words, the smallest size, and whether the sheet is refused. Fixed texts need a layout: APracticesOwnLabel and LabSlip.</summary>
		[TestMethod]
		public void EachField_HasTheWords_AndTheRule_OfTheWebApp() {
			List<string> listDifferent=new List<string>();
			int count=0;
			foreach(JsonObject jsonCase in ReadShared("sheet-fit-whole.json").Select(x => x!.AsObject())) {
				SheetField sheetField=ToField(jsonCase["field"]!.AsObject());
				JsonObject? jsonWhole=jsonCase["whole"]?.AsObject();
				if(jsonWhole==null || (sheetField.FieldType!=SheetFieldType.OutputText && sheetField.FieldType!=SheetFieldType.InputField)) {
					continue;
				}
				SheetTypeEnum sheetType=Enum.Parse<SheetTypeEnum>((string)jsonCase["kind"]!);
				Sheet sheet=NewSheet(sheetType,850,1100,sheetField);
				if(jsonCase["drug"]!=null && !sheetField.FieldName.StartsWith("Drug",StringComparison.Ordinal)) {
					string number=char.IsDigit(sheetField.FieldName[sheetField.FieldName.Length-1]) ? sheetField.FieldName.Substring(sheetField.FieldName.Length-1) : "";
					sheet.SheetFields.Add(Field(SheetFieldType.OutputText,"Drug"+number,(string)jsonCase["drug"]!,60,300,14,8f));
				}
				if(jsonCase["isToSign"]!=null) {
					sheet.SheetFields.Add(Field(SheetFieldType.SigBox,"","",450,364,81,0f));
				}
				string name=(string)jsonWhole["name"]!;
				string where=sheetType+" "+sheetField.FieldName+": ";
				if(!name.StartsWith("\u201c",StringComparison.Ordinal) && name!="the city line of the label" && name!=SheetTextFit.GetName(sheetField,sheet:sheet)) {
					listDifferent.Add(where+name+", here "+SheetTextFit.GetName(sheetField,sheet:sheet));
				}
				if((int)jsonWhole["smallest"]!!=(SheetTextFit.IsNameOrAddress(sheet,sheetField) ? 6 : 8)) {
					listDifferent.Add(where+"smallest "+jsonWhole["smallest"]);
				}
				if((bool)jsonWhole["refuses"]!!=SheetTextFit.IsRefused(sheet,sheetField)) {
					listDifferent.Add(where+"refuses "+jsonWhole["refuses"]);
				}
				count++;
			}
			Assert.AreEqual("",string.Join("\r\n",listDifferent));
			Assert.IsTrue(count>40,count.ToString());
		}

		///<summary>The program shortens only a name that it has written itself: where it does, the forms are the web app's, and where the web app has none there is none here.</summary>
		[TestMethod]
		public void AShorterName_IsOneOfTheWebApp() {
			int countShortened=0;
			foreach(JsonObject jsonCase in ReadShared("sheet-fit-shorter.json").Select(x => x!.AsObject())) {
				SheetField sheetField=ToField(jsonCase["field"]!.AsObject());
				if(sheetField.FieldType!=SheetFieldType.OutputText || sheetField.FieldName.Contains("prov")) {
					continue;//a fixed text needs its layout, a provider the list in memory
				}
				JsonObject jsonPerson=jsonCase["person"]!.AsObject();
				string Get(string name) => (string?)jsonPerson[name]??"";
				Sheet sheet=NewSheet(Enum.Parse<SheetTypeEnum>((string)jsonCase["kind"]!),850,1100,sheetField);
				sheet.People=new SheetPeople { Patient=new Patient { FName=Get("FName"),MiddleI=Get("MiddleI"),LName=Get("LName"),Preferred="",Title="" },
					Referral=new Referral { FName=Get("FName"),MName=Get("MiddleI"),LName=Get("LName"),Title="" } };
				string[] arrayTried=jsonCase["tried"]!.AsArray().Select(x => (string)x!).ToArray();
				List<string> listShorter=SheetPersonNames.GetShorter(sheet,sheetField);
				CollectionAssert.IsSubsetOf(listShorter,arrayTried,sheetField.FieldValue+": "+string.Join(" | ",listShorter));
				countShortened+=listShorter.Count;
			}
			Assert.IsTrue(countShortened>=4,countShortened.ToString());
		}

		///<summary>A text whose feet have room keeps its size. Once it has to be smaller, its tails are to be seen too.</summary>
		[TestMethod]
		public void OnceSmaller_TheTailsAreSeenToo() {
			bool IsWithTails(SheetField x) {
				using System.Drawing.Font font=new System.Drawing.Font(x.FontName,x.FontSize);
				(float baseline,float descent)=SheetTextDrawing.MeasurePrinted(x.FieldValue,font,x.Width,x.TextAlign);
				return (baseline+descent)/2<=x.Height*1.04f+0.1f;
			}
			Sheet sheet=SheetTextFit.LayOutCopy(NewSheet(SheetTypeEnum.PatientLetter,850,1100,Field(SheetFieldType.OutputText,"note","Peggy",20,300,14,11f)),isPdf:false);
			Assert.AreEqual(11f,sheet.SheetFields[0].FontSize);
			Assert.IsFalse(IsWithTails(sheet.SheetFields[0]),"Else this shows nothing.");
			int countSmaller=0;
			for(int height=18;height<=26;height++) {
				sheet=SheetTextFit.LayOutCopy(NewSheet(SheetTypeEnum.PatientLetter,850,1100,Field(SheetFieldType.OutputText,"patient.nameFL","Maximiliana Peggy Papertrail-Longlastname",20,150,height,11f)),isPdf:false);
				if(SheetTextFit.FindCut(sheet,isPdf:false).Count==0 && sheet.SheetFields[0].FontSize>6f) {
					countSmaller++;
					Assert.IsTrue(IsWithTails(sheet.SheetFields[0]),height+" "+sheet.SheetFields[0].FontSize);
				}
			}
			Assert.IsTrue(countSmaller>4,countSmaller.ToString());
		}

		[TestMethod]
		public void Label_WithALongAddress_GetsSmallerAsAWhole_AndKeepsItsCityLine() {
			foreach(bool isPdf in new[] { false,true }) {
				Assert.AreEqual("12 12 12",Sizes(SheetTextFit.LayOutCopy(NewLabel("1 Sample St"),isPdf)),"With room it stays as it is.");
				Sheet sheet=SheetTextFit.LayOutCopy(NewLabel(LONG_ADDRESS),isPdf);
				Assert.AreEqual(1,sheet.SheetFields.Select(x => x.FontSize).Distinct().Count(),Sizes(sheet));
				Assert.IsTrue(sheet.SheetFields[0].FontSize<12f && sheet.SheetFields[0].FontSize>=6f,Sizes(sheet));
				Assert.AreEqual(0,SheetTextFit.FindCut(sheet,isPdf).Count,"Also nothing below the end of the label.");
			}
		}

		///<summary>Whatever was agreed to. The labels of a list have all of it in one text.</summary>
		[TestMethod]
		public void Label_WithoutRoomForItsCityLine_IsRefused() {
			List<string> listTold=new List<string>();
			System.Reflection.Assembly.Load("WpfControlsOD").GetType("OpenPmsDental.SetupListsL",throwOnError:true)!.GetProperty("ActionShowOverride")!.SetValue(null,(Action<string>)listTold.Add);
			try {
				string lines=string.Join("\r\n",Enumerable.Range(1,14).Select(x => "Invented line "+x));
				Sheet sheetList=NewSheet(SheetTypeEnum.LabelPatient,346,108,Field(SheetFieldType.StaticText,"text",lines+"\r\nSampletown, WA 98000",10,300,80,12f));
				foreach(Sheet sheet in new[] { NewLabel(lines),sheetList }) {
					Assert.IsFalse(SheetTextCutL.MayGoOn(sheet,isPaper:true,isPdf:false));
					Assert.IsFalse(SheetTextCutL.MayGoOnLaidOut(new[] { SheetTextFit.LayOutCopy(sheet,isPdf:false) },isPdf:false,isKnown:true));
				}
				Assert.AreEqual(4,listTold.Count);
				StringAssert.Contains(listTold[0],"- the patient's city, state and ZIP");
				StringAssert.Contains(listTold[0],"Shorten the address, or use a larger label.");
			}
			finally {
				System.Reflection.Assembly.Load("WpfControlsOD").GetType("OpenPmsDental.SetupListsL",throwOnError:true)!.GetProperty("ActionShowOverride")!.SetValue(null,null);
			}
		}

		///<summary>An amount and a date keep their size; a text that grows keeps it on a sheet with more than one page.</summary>
		[TestMethod]
		public void OnlyNamesAndAddresses_GetSmallerTogether() {
			Sheet sheet=SheetTextFit.LayOutCopy(NewSheet(SheetTypeEnum.DepositSlip,400,100,Field(SheetFieldType.OutputText,"PracticeAddress",LONG_ADDRESS,5,150,14,10f,GrowthBehaviorEnum.DownGlobal),
				Field(SheetFieldType.OutputText,"deposit.DateDeposit","1/5/2026",20,150,14,10f)),isPdf:false);
			Assert.AreEqual(10f,sheet.SheetFields.Single(x => x.FieldName=="deposit.DateDeposit").FontSize);
			Assert.IsTrue(sheet.SheetFields.Single(x => x.FieldName=="PracticeAddress").FontSize<10f);
			sheet=SheetTextFit.LayOutCopy(NewSheet(SheetTypeEnum.PatientLetter,850,1100,Field(SheetFieldType.OutputText,"patient.address",LONG_ADDRESS,214,200,19,11f,GrowthBehaviorEnum.DownLocal)),isPdf:false);
			Assert.AreEqual(11f,sheet.SheetFields.Single().FontSize);
		}

		///<summary>Six points for a name, eight for anything else: the same text in the same field.</summary>
		[TestMethod]
		public void ANameGetsSmaller_ThanAnyOtherText() {
			const string TEXT="Maximiliana Papertrail-Longlastname";
			foreach((string fieldName,bool isFitting) in new[] { ("patient.nameFL",true),("ins1GroupName",false) }) {
				Sheet sheet=SheetTextFit.LayOutCopy(NewSheet(SheetTypeEnum.PatientLetter,850,1100,Field(SheetFieldType.OutputText,fieldName,TEXT,100,165,14,11f)),isPdf:false);
				Assert.AreEqual(isFitting ? 0 : 1,SheetTextFit.FindCut(sheet,isPdf:false).Count,fieldName+" "+sheet.SheetFields[0].FontSize);
				Assert.AreEqual(isFitting,sheet.SheetFields[0].FontSize<8f,fieldName+" "+sheet.SheetFields[0].FontSize);
			}
		}

		[TestMethod]
		public void LabSlip_ThePatientsName_IsKnownFromTheLayout() {
			SheetFieldDef sheetFieldDef=SheetsInternal.GetSheetDef(SheetInternalType.LabSlip).SheetFieldDefs.Single(x => x.FieldValue=="Patient: [nameFL]");
			SheetField sheetField=Field(SheetFieldType.StaticText,"","Patient: Jane Sample",292,300,18,10f);
			sheetField.SheetFieldDefNum=sheetFieldDef.SheetFieldDefNum;
			Sheet sheet=NewSheet(SheetTypeEnum.LabSlip,850,1100,sheetField);
			sheet.InternalType=SheetInternalType.LabSlip;
			Assert.IsTrue(SheetTextFit.IsNameOrAddress(sheet,sheetField));
			sheet.InternalType=null;
			Assert.IsTrue(SheetTextFit.IsNameOrAddress(sheet,sheetField),"As a stored one that is opened again: there is one built-in lab slip.");
			sheetField.FieldValue="Instructions:";
			Assert.IsFalse(SheetTextFit.IsNameOrAddress(sheet,sheetField),"Another text than the layout's.");
		}

		[TestMethod]
		public void ATextIsOfItsLayout_WhenTheWordsAroundTheMarksAreTheSame() {
			Assert.IsTrue(SheetLayoutText.IsTextOf("Patient: [nameFL], [age] years","Patient: Jane (Sample), 40 years"));
			Assert.IsTrue(SheetLayoutText.IsTextOf("Dear [nameF],\nhello","Dear Jane\r\nAnn,\r\nhello"));
			Assert.IsFalse(SheetLayoutText.IsTextOf("Patient: [nameFL]","Doctor: Jane Sample"));
			Assert.IsFalse(SheetLayoutText.IsTextOf("Refills:","Refills: 3"));
			Assert.IsTrue(SheetLayoutText.IsTextOf("","whatever a parameter gave"));
			Assert.IsFalse(SheetLayoutText.HasMark("a [] or [two words]"));
		}

		///<summary>The name of the sheet's own patient only, and on a lab slip never less than the first and the last name.</summary>
		[TestMethod]
		public void AFixedText_IsShortened_WhereItsLayoutHasThePatientsName() {
			SheetFieldDef sheetFieldDef=SheetsInternal.GetSheetDef(SheetInternalType.LabSlip).SheetFieldDefs.Single(x => x.FieldValue=="Patient: [nameFL]");
			SheetField sheetField=Field(SheetFieldType.StaticText,"","Patient: Maximiliana 'Maxi' Q Papertrail",292,300,18,10f);
			sheetField.SheetFieldDefNum=sheetFieldDef.SheetFieldDefNum;
			Sheet sheet=NewSheet(SheetTypeEnum.LabSlip,850,1100,sheetField);
			Assert.IsTrue(SheetPersonNames.NeedsPeople(sheet,sheetField));
			Assert.AreEqual(0,SheetPersonNames.GetShorter(sheet,sheetField).Count,"Nobody knows yet who it is.");
			sheet.People=new SheetPeople { Patient=new Patient { FName="Maximiliana",LName="Papertrail",MiddleI="Q",Preferred="Maxi",Title="" } };
			Assert.AreEqual("Patient: Maximiliana Q Papertrail | Patient: Maximiliana Papertrail",string.Join(" | ",SheetPersonNames.GetShorter(sheet,sheetField)));
			sheetField.FieldValue="Patient: Anna Maximiliana Papertrail";
			Assert.AreEqual(0,SheetPersonNames.GetShorter(sheet,sheetField).Count,"Another person.");
		}

		///<summary>The last name on a financial agreement or the privacy policies, which the patient signs: smaller, and never only a part of it. Without a box to sign in, staff are asked.</summary>
		[TestMethod]
		public void ASignedPaper_HasTheWholeLastName() {
			foreach((string lastName,int countCut) in new[] { ("Sample",0),("Papertrail-Longlastname",0),("Papertrail-Longlastname-Hyphenated-Overlongname-Specialistson-Thirdname-Fourthname-Fifthname",1) }) {
				foreach(bool isSigned in new[] { true,false }) {
					Sheet sheet=NewSheet(SheetTypeEnum.PatientForm,850,1100,Field(SheetFieldType.InputField,"LName",lastName,123,155,18,11f));
					if(isSigned) {
						sheet.SheetFields.Add(Field(SheetFieldType.SigBox,"","",450,364,81,0f));
					}
					Sheet sheetLaidOut=SheetTextFit.LayOutCopy(sheet,isPdf:false);
					List<SheetCutField> listCut=SheetTextFit.FindMissing(sheetLaidOut,isPdf:false);
					Assert.AreEqual(countCut,listCut.Count,lastName+" "+sheetLaidOut.SheetFields[0].FontSize);
					Assert.IsTrue(listCut.All(x => x.IsRefused==isSigned),lastName);
					Assert.IsTrue(listCut.All(x => SheetTextFit.GetName(x.Field,sheet:sheet)=="the last name"));
				}
			}
		}

		///<summary>A stored form keeps its own fields: a larger field in the setup helps only a form that is filled out after it.</summary>
		[TestMethod]
		public void ASignedForm_ThatIsNotPrinted_IsToBeFilledOutAgain() {
			foreach(bool isPdf in new[] { false,true }) {
				foreach(long sheetNum in new[] { 0L,5L }) {
					Sheet sheet=NewSheet(SheetTypeEnum.PatientForm,850,1100,Field(SheetFieldType.InputField,"LName",string.Concat(Enumerable.Repeat("Longlastname-",9)),123,155,18,11f),Field(SheetFieldType.SigBox,"","",450,364,81,0f));
					sheet.SheetNum=sheetNum;
					string text=SheetTextFit.GetTextRefused(SheetTextFit.FindMissing(SheetTextFit.LayOutCopy(sheet,isPdf),isPdf),isPdf);
					StringAssert.EndsWith(text,"Have the field made larger in Setup, Forms and Notes, Sheets, and then fill the form out again.");
					Assert.AreEqual(sheetNum!=0 && !isPdf,text.Contains("This form is saved in the chart, but not printed."),text);
					Assert.AreEqual(sheetNum!=0 && isPdf,text.Contains("This form is saved in the chart, but its PDF is not made."),text);
				}
			}
		}

		///<summary>A note on a practice's own label is asked about; its city is a reason to refuse also when it is in a fixed text of one line.</summary>
		[TestMethod]
		public void APracticesOwnLabel_IsRefusedOnlyForItsCity() {
			const long SHEET_DEF_NUM=5;
			SheetFieldDefs.FillCacheFromTable(OpenPmsDentalBusiness.Crud.SheetFieldDefCrud.ListToTable(new List<SheetFieldDef> {
				new SheetFieldDef { SheetFieldDefNum=61,SheetDefNum=SHEET_DEF_NUM,FieldType=SheetFieldType.StaticText,FieldName="",FieldValue="Keep dry: [address]",FontName="Arial" },
				new SheetFieldDef { SheetFieldDefNum=62,SheetDefNum=SHEET_DEF_NUM,FieldType=SheetFieldType.StaticText,FieldName="",FieldValue="[cityStateZip]",FontName="Arial" } },"SheetFieldDef"));
			try {
				foreach((long sheetFieldDefNum,string text,int height,bool isRefused) in new[] {
					(61L,"Keep dry: "+string.Join(" ",Enumerable.Repeat("Synthetic words",60)),60,false),(0L,string.Join(" ",Enumerable.Repeat("A note",90)),60,false),
					(62L,"Example-upon-Longriver, WA 98000-1234 and more than there is room for on this label, whatever one does",14,true) })
				{
					SheetField sheetField=Field(SheetFieldType.StaticText,"",text,10,120,height,10f);
					sheetField.SheetFieldDefNum=sheetFieldDefNum;
					Sheet sheet=NewSheet(SheetTypeEnum.LabelPatient,346,108,sheetField);
					sheet.SheetDefNum=SHEET_DEF_NUM;
					SheetCutField sheetCutField=SheetTextFit.FindMissing(SheetTextFit.LayOutCopy(sheet,isPdf:false),isPdf:false).Single();
					Assert.AreEqual(isRefused,sheetCutField.IsRefused,text);
				}
			}
			finally {
				SheetFieldDefs.FillCacheFromTable(OpenPmsDentalBusiness.Crud.SheetFieldDefCrud.ListToTable(new List<SheetFieldDef>(),"SheetFieldDef"));
			}
		}

		#region Shorter names
		private static string Shorter(string text,Patient? patient=null,Provider? provider=null,Referral? referral=null) {
			return string.Join(" | ",SheetPersonNames.GetShorter(text,patient,provider,referral));
		}

		[TestMethod]
		public void APatientsName_GetsShorter_ButNeverWithoutTheLastName() {
			Patient patient=new Patient { FName="Maximiliana",LName="Papertrail",MiddleI="Q",Preferred="Maxi",Title="Dr." };
			Assert.AreEqual("Maximiliana Q Papertrail | Maximiliana Papertrail | M. Papertrail",Shorter("Maximiliana 'Maxi' Q Papertrail",patient));
			Assert.AreEqual("Maximiliana Q Papertrail | Maximiliana Papertrail | M. Papertrail",Shorter("Dr. Maximiliana Q Papertrail",patient));
			Assert.AreEqual("Papertrail, Maximiliana Q | Papertrail, Maximiliana | Papertrail, M.",Shorter("Papertrail, 'Maxi' Maximiliana Q",patient));
			Assert.AreEqual("Maxi Papertrail | M. Papertrail",Shorter("Maxi Q. Papertrail",patient));
			patient=new Patient { FName="Jane",LName="Sample",MiddleI="",Preferred="",Title="" };
			Assert.AreEqual("J. Sample",Shorter("Jane   Sample",patient),"A prescription has three spaces there.");
			Assert.AreEqual("",Shorter("J. Sample",patient));
			Assert.AreEqual("",Shorter("Jane Sampleton",patient),"Somebody else.");
			Assert.AreEqual("",Shorter("12 Jane Sample Way",patient));
			Assert.AreEqual("",Shorter("Mary Jane Sample",patient),"Her name ends with this one's, and she is somebody else.");
			Assert.AreEqual("",Shorter("Sample",new Patient { FName="",LName="Sample",MiddleI="",Preferred="",Title="" }));
			Assert.AreEqual("J. Sample Jr",Shorter("John Sample Jr",new Patient { FName="John",LName="Sample Jr",MiddleI="",Preferred="",Title="" }));
		}

		[TestMethod]
		public void ADoctorsName_LosesTheTitle_ButNotJunior_AndAPracticeIsNotShortened() {
			Assert.AreEqual("Anna van der Madeup | A. van der Madeup",Shorter("Anna M. van der Madeup, DDS",provider:new Provider { FName="Anna",MI="M",LName="van der Madeup",Suffix="DDS" }));
			Assert.AreEqual("John Sample Jr | J. Sample Jr",Shorter("John Q. Sample, Jr, DDS",provider:new Provider { FName="John",MI="Q",LName="Sample",Suffix="Jr, DDS" }));
			Referral referral=new Referral { FName="John",MName="Q",LName="Sample II",Title="DMD" };
			Assert.AreEqual("John Sample II | J. Sample II",Shorter("John Q Sample II, DMD",referral:referral));
			Assert.AreEqual("",Shorter("Invented Oral Surgery",referral:new Referral { FName="Invented",MName="",LName="Oral Surgery",Title="",NotPerson=true }));
		}
		#endregion Shorter names

		[TestMethod]
		public void TheWordsOfStaff() {
			Assert.AreEqual("the patient's address",SheetFieldWords.Find(SheetTypeEnum.LabelPatient,"address"));
			Assert.AreEqual("the carrier's address",SheetFieldWords.Find(SheetTypeEnum.LabelCarrier,"address"));
			Assert.AreEqual("the patient's name",SheetFieldWords.Find(SheetTypeEnum.RxMulti,"pat.nameFL3"));
			Assert.IsNull(SheetFieldWords.Find(SheetTypeEnum.PatientForm,"no such field"));
			Assert.IsTrue(SheetFieldWords.IsNameOrAddress("patient.priProvNameFL"));
			Assert.IsFalse(SheetFieldWords.IsNameOrAddress("ins1GroupName"));
			Assert.IsTrue(SheetFieldWords.IsSuffix("Jr.") && SheetFieldWords.IsSuffix("III") && !SheetFieldWords.IsSuffix("DDS"));
		}
	}
}
