// A prescription stands on one paper: drug, directions, patient and signature, however long the addresses are, in print and as a PDF, on the sheet with four prescriptions and on the one with one.
// What a practice's own layout can't keep on one paper is refused. The program's own print, without a printer, on a scratch database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Printing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ImagesArea;
using OpenPmsTests.Shared;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class RxOnePaperDbTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private const string SIG_LONG="Take one tablet by mouth every six hours with food as needed for pain. Do not take more than four tablets in one day. Do not drive while you take it. Call us if it does not help.";
		private static readonly Type _typeJob=typeof(FormOpenDental).Assembly.GetType("OpenPmsDental.SheetPrintingJob",true)!;
		///<summary>A folder for pictures at 600 dpi, PDFs and a list of the cases, for whoever wants to look. Empty: none.</summary>
		private static readonly string _folder=Environment.GetEnvironmentVariable("OPMS_RX_PICTURES")??"";
		private Patient _patient=new Patient();
		///<summary>The OpenPMS API fills the built-in sheets, with the places of its own copy of them, as in a practice.</summary>
		private bool _isOfServer;

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			PrefT.UpdateBool(PrefName.EasyNoClinics,true);
			PrefT.UpdateString(PrefName.PracticeCity,"Sampletown");
			PrefT.UpdateString(PrefName.PracticeST,"WA");
			PrefT.UpdateString(PrefName.PracticeZip,"98000");
			PrefT.UpdateString(PrefName.PracticePhone,"5555550123");
			_patient=PatientT.CreatePatient(suffix:"RxOnePaper",lName:"Sample",fName:"Jane");
		}

		[TestCleanup]
		public void TestCleanup() {
			PrefT.RevertPrefChanges();
		}

		#region The sheets
		private static (string,string) GetAddress(int lines) {
			return lines==1 ? ("12345 Sample Road","") : lines==2 ? ("12345 Sample Road","Apartment 3456") : lines==3 ? ("12345 North Sample Boulevard Extension, Building 12","Apartment 3456")
				: ("12345 North Sample Boulevard Extension, Building 12","Apartment 3456, care of Sampletown Family Services");
		}

		private void SetAddresses(int linesPatient,int linesPractice) {
			Patient patientOld=_patient.Copy();
			(_patient.Address,_patient.Address2)=GetAddress(linesPatient);
			(_patient.City,_patient.State,_patient.Zip)=("Sampletown","WA","98000");
			Patients.Update(_patient,patientOld);
			(string address,string address2)=GetAddress(linesPractice);
			PrefT.UpdateString(PrefName.PracticeAddress,address);
			PrefT.UpdateString(PrefName.PracticeAddress2,address2);
		}

		private RxPat NewRx(int number,string sig) {
			return new RxPat { PatNum=_patient.PatNum,ProvNum=Providers.GetFirst().ProvNum,Drug="Synthetic"+number+" 500 mg tab",Sig=sig,Disp="20",Refills="0",RxDate=new DateTime(2027,1,1),DaysOfSupply=10 };
		}

		///<summary>As SheetPrintingJob.PrintMultiRx makes it.</summary>
		private Sheet MakeMulti(int countRx,string sig) {
			SheetDef sheetDef=SheetsInternal.GetSheetDef(SheetInternalType.RxMulti);
			sheetDef.Parameters=new List<SheetParameter> { new SheetParameter(true,"ListRxNums"),new SheetParameter(true,"ListRxSheet") };
			Sheet sheet=SheetUtil.CreateSheet(sheetDef,_patient.PatNum);
			SheetParameter.SetParameter(sheet,"ListRxNums",Enumerable.Range(1,countRx).Select(x => NewRx(x,sig)).ToList());
			SheetParameter.SetParameter(sheet,"ListRxSheet",new List<int> { 1,2,3,4 });
			return Fill(sheet);
		}

		private Sheet Fill(Sheet sheet) {
			SheetFiller.FillFields(sheet);
			if(_isOfServer) {
				sheet.SheetFields=ServerSheet.MakeFilled(sheet);
				Assert.IsTrue(OwnBuiltInLayout.Apply(sheet,sheet.SheetFields),"As FormFills.Fill does.");
			}
			return sheet;
		}

		private Sheet MakeSingle(string sig,SheetInternalType sheetInternalType=SheetInternalType.Rx) {
			RxPat rxPat=NewRx(1,sig);
			rxPat.PatientInstruction=sig;
			RxPats.Insert(rxPat);
			SheetDef sheetDef=SheetsInternal.GetSheetDef(sheetInternalType);
			sheetDef.Parameters=new List<SheetParameter> { new SheetParameter(true,"RxNum") };
			Sheet sheet=SheetUtil.CreateSheet(sheetDef,_patient.PatNum);
			SheetParameter.SetParameter(sheet,"RxNum",rxPat.RxNum);
			return Fill(sheet);
		}

		///<summary>As PrintBatch lays it out and the page event draws it, without a printer. Returns how many papers come out.</summary>
		private static int Print(Sheet sheet,string path="") {
			object job=Activator.CreateInstance(_typeJob,nonPublic:true)!;
			_typeJob.GetField("_listSheets",FLAGS)!.SetValue(job,new List<Sheet> { sheet });
			SheetUtil.CalculateHeights(sheet,null,null,false,40,60,isPrintingOnly:true);
			Assert.IsTrue(SheetTextCutL.MayGoOnLaidOut(new[] { sheet },isPdf:false,isSilent:true),"Refused, though it is a built-in sheet.");
			int dpi=path=="" ? 20 : 600;
			for(int count=1;count<9;count++) {
				using Bitmap bitmap=new Bitmap(sheet.WidthPage*dpi/100,sheet.HeightPage*dpi/100,PixelFormat.Format24bppRgb);
				bitmap.SetResolution(dpi,dpi);
				Graphics g=Graphics.FromImage(bitmap);//the page event disposes it
				g.Clear(Color.White);
				g.PageUnit=GraphicsUnit.Inch;
				g.PageScale=0.01f;
				Rectangle rectangle=new Rectangle(0,0,sheet.WidthPage,sheet.HeightPage);
				PrintPageEventArgs e=new PrintPageEventArgs(g,rectangle,rectangle,new PageSettings());
				_typeJob.GetMethod("pd_PrintPage",FLAGS)!.Invoke(job,new object?[] { null,e });
				if(path!="") {
					bitmap.Save(path+"-paper"+count+".png",ImageFormat.Png);
				}
				if(!e.HasMorePages) {
					return count;
				}
			}
			return 9;
		}

		private static int MakePdf(Sheet sheet,string path="") {
			PdfSharp.Pdf.PdfDocument pdfDocument=new OpenPmsDentalBusiness.SheetDrawingJob().CreatePdf(sheet);
			int countPages=pdfDocument.PageCount;//not to be read once it is saved
			if(path!="") {
				OpenPmsDentalBusiness.SheetDrawingJob.SavePdfToFile(pdfDocument,path+".pdf");
			}
			return countPages;
		}
		#endregion The sheets

		///<summary>What is prescribed, and where it is signed, stays where the layout has it, in each of the four places; an unused place says VOID.</summary>
		private static void AssertInPlace(Sheet sheet,int countRx,string name) {
			for(int place=1;place<=4;place++) {
				string number=place==1 ? "" : place.ToString();
				Rectangle rectanglePlace=new Rectangle(place%2==1 ? 0 : 549,place<3 ? 0 : 424,549,424);
				SheetField FindText(string text) {
					return sheet.SheetFields.Single(x => x.FieldValue==text && rectanglePlace.Contains(x.XPos,x.YPos));
				}
				SheetField FindField(string fieldName) {
					return sheet.SheetFields.Single(x => x.FieldName==fieldName+number && rectanglePlace.Contains(x.XPos,x.YPos));
				}
				Assert.AreEqual(rectanglePlace.Y+205,FindField("Drug").YPos,name);
				Assert.AreEqual(rectanglePlace.Y+247,FindField("Sig").YPos,name);
				Assert.AreEqual(rectanglePlace.Y+364,FindText("Signature of Prescriber").YPos,name);
				Assert.AreEqual(rectanglePlace.Y+343,FindText("Dispense as Written").YPos,name);
				Assert.AreEqual(1,sheet.SheetFields.Count(x => x.FieldType==SheetFieldType.Line && x.Width==230 && rectanglePlace.Contains(x.XPos,x.YPos) && x.YPos==rectanglePlace.Y+360),name);
				if(place>countRx) {
					Assert.AreEqual("VOID",FindField("Drug").FieldValue,name);
					continue;
				}
				StringAssert.StartsWith(FindField("Drug").FieldValue,"Synthetic"+place,name);
				SheetField[] arrayAddress=new[] { "clinic.address","clinic.cityStateZip","pat.nameFL","pat.address","pat.cityStateZip","Drug" }.Select(FindField).ToArray();
				for(int i=1;i<arrayAddress.Length;i++) {
					Assert.IsTrue(arrayAddress[i].YPos>=arrayAddress[i-1].YPos+arrayAddress[i-1].Height-1,name+": "+arrayAddress[i].FieldName+" stands in "+arrayAddress[i-1].FieldName);
				}
			}
		}

		///<summary>What the API filled stands as it does when the program fills the sheet itself.</summary>
		[TestMethod]
		public void OfServer_LooksAsOurOwn() {
			static string[] List(Sheet sheet) {
				return sheet.SheetFields.Select(x => string.Join("|",x.FieldType,x.FieldName,x.FieldValue.Replace("\r\n","\n"),x.XPos,x.YPos,x.Width,x.Height,x.FontName,x.FontSize,x.FontIsBold,x.TextAlign,x.GrowthBehavior)).OrderBy(x => x,StringComparer.Ordinal).ToArray();
			}
			SetAddresses(2,2);
			foreach(Func<Sheet> funcMake in new Func<Sheet>[] { () => MakeMulti(2,SIG_LONG),() => MakeSingle(SIG_LONG),() => MakeSingle(SIG_LONG,SheetInternalType.RxInstruction) }) {
				_isOfServer=false;
				string[] arrayOwn=List(funcMake());
				_isOfServer=true;
				CollectionAssert.AreEqual(arrayOwn,List(funcMake()));
			}
		}

		private static string Describe(Sheet sheet) {
			return string.Join(", ",new[] { "clinic.address","clinic.cityStateZip","pat.address","pat.cityStateZip","Drug","Sig" }.Select(x => sheet.SheetFields.Single(y => y.FieldName==x))
				.Select(x => x.FieldName+" y"+x.YPos+" h"+x.Height+" "+x.FontSize.ToString(CultureInfo.InvariantCulture)+"pt"));
		}

		///<summary>One to four prescriptions, and each address with one to four lines. Nothing is ever cut or asked about, on paper or in a PDF.</summary>
		[TestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public void RxMulti_IsOnePaper_WithAnyAddress(bool isOfServer) {
			_isOfServer=isOfServer;
			List<string> listCases=new List<string>();
			for(int linesPatient=1;linesPatient<=4;linesPatient++) {
				for(int linesPractice=1;linesPractice<=4;linesPractice++) {
					SetAddresses(linesPatient,linesPractice);
					foreach(string sig in new[] { "Take one tablet twice a day",SIG_LONG }) {
						for(int countRx=1;countRx<=4;countRx++) {
							string name="patient "+linesPatient+" practice "+linesPractice+" rx "+countRx+(sig==SIG_LONG ? " long" : " short");
							string path=_folder!="" && sig==SIG_LONG && linesPatient==linesPractice ? Path.Combine(_folder,name.Replace(' ','-')) : "";
							Sheet sheet=MakeMulti(countRx,sig);
							Assert.AreEqual(1,Print(sheet,path),name);
							AssertInPlace(sheet,countRx,name);
							Assert.AreEqual(0,SheetTextFit.FindCut(sheet,isPdf:false).Count,name+": "+Describe(sheet));
							listCases.Add(name+": paper 1, "+Describe(sheet));
							sheet=MakeMulti(countRx,sig);
							Assert.AreEqual(1,MakePdf(sheet,path),name);
							AssertInPlace(sheet,countRx,name);
							sheet=SheetTextFit.LayOutCopy(MakeMulti(countRx,sig),isPdf:true);
							Assert.AreEqual(0,SheetTextFit.FindCut(sheet,isPdf:true).Count,name+": "+Describe(sheet));
							listCases.Add(name+": PDF 1, "+Describe(sheet));
						}
					}
				}
			}
			if(_folder!="") {
				File.WriteAllLines(Path.Combine(_folder,"cases.txt"),listCases);
			}
		}

		///<summary>As the sheet with one prescription has it, and as the DEA number has been: the patient's clinic can be another one.</summary>
		[TestMethod]
		public void RxMulti_EachPrescriptionHasItsOwnClinic() {
			PrefT.UpdateBool(PrefName.EasyNoClinics,false);
			List<Clinic> listClinics=new[] { "North","South","Home" }.Select(x => ClinicT.CreateClinic("Sample "+x)).ToList();
			for(int i=0;i<listClinics.Count;i++) {
				(listClinics[i].Address,listClinics[i].Address2,listClinics[i].City,listClinics[i].State,listClinics[i].Zip,listClinics[i].Phone)=((i+1)+" Sample St","","Sampletown "+(i+1),"WA","98000","555555012"+(i+1));
				Clinics.Update(listClinics[i]);
			}
			Clinics.RefreshCache();
			_patient.ClinicNum=listClinics[2].ClinicNum;
			Patients.Update(_patient,Patients.GetPat(_patient.PatNum));
			SheetDef sheetDef=SheetsInternal.GetSheetDef(SheetInternalType.RxMulti);
			sheetDef.Parameters=new List<SheetParameter> { new SheetParameter(true,"ListRxNums"),new SheetParameter(true,"ListRxSheet") };
			Sheet sheet=SheetUtil.CreateSheet(sheetDef,_patient.PatNum);
			List<RxPat> listRxPats=new List<RxPat> { NewRx(1,"Once a day"),NewRx(2,"Once a day"),NewRx(3,"Once a day") };//the third without a clinic
			PrefT.UpdateString(PrefName.PracticeAddress,"9 Practice St");
			PrefT.UpdateString(PrefName.PracticeAddress2,"");
			listRxPats[0].ClinicNum=listClinics[0].ClinicNum;
			listRxPats[1].ClinicNum=listClinics[1].ClinicNum;
			SheetParameter.SetParameter(sheet,"ListRxNums",listRxPats);
			SheetParameter.SetParameter(sheet,"ListRxSheet",new List<int> { 1,2,3,4 });
			SheetFiller.FillFields(sheet);
			string Get(string fieldName) => sheet.SheetFields.Single(x => x.FieldName==fieldName).FieldValue;
			Assert.AreEqual("1 Sample St|Sampletown 1, WA 98000|(555)555-0121",Get("clinic.address")+"|"+Get("clinic.cityStateZip")+"|"+Get("clinic.phone"));
			Assert.AreEqual("2 Sample St|Sampletown 2, WA 98000|(555)555-0122",Get("clinic.address2")+"|"+Get("clinic.cityStateZip2")+"|"+Get("clinic.phone2"));
			Assert.AreEqual("9 Practice St|Sampletown, WA 98000|(555)555-0123",Get("clinic.address3")+"|"+Get("clinic.cityStateZip3")+"|"+Get("clinic.phone3"));
			Assert.AreEqual("",Get("clinic.address4"));
			//The instructions for the patient too. Without a clinic it is the practice's, not the patient's clinic.
			foreach((long clinicNum,string expected) in new[] { (listClinics[0].ClinicNum,"1 Sample St|(555)555-0121"),(0L,"9 Practice St|(555)555-0123") }) {
				RxPat rxPat=NewRx(1,"Once a day");
				rxPat.ClinicNum=clinicNum;
				RxPats.Insert(rxPat);
				sheetDef=SheetsInternal.GetSheetDef(SheetInternalType.RxInstruction);
				SheetFieldDef sheetFieldDef=sheetDef.SheetFieldDefs.Single(x => x.FieldName=="clinic.Phone").Copy();
				sheetFieldDef.FieldName="clinic.Address";
				sheetDef.SheetFieldDefs.Add(sheetFieldDef);
				sheetDef.Parameters=new List<SheetParameter> { new SheetParameter(true,"RxNum") };
				sheet=SheetUtil.CreateSheet(sheetDef,_patient.PatNum);
				SheetParameter.SetParameter(sheet,"RxNum",rxPat.RxNum);
				SheetFiller.FillFields(sheet);
				Assert.AreEqual(expected,Get("clinic.Address")+"|"+Get("clinic.Phone"));
			}
		}

		///<summary>The way out that the message names has to be open: one by one.</summary>
		[TestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public void Rx_IsWhole_WithLongAddresses(bool isOfServer) {
			_isOfServer=isOfServer;
			SetAddresses(4,4);
			Sheet sheet=MakeSingle(SIG_LONG);
			SheetUtil.CalculateHeights(sheet);//as the prescription's window does before it prints
			Assert.AreEqual(1,Print(sheet,_folder=="" ? "" : Path.Combine(_folder,"single")));
			Assert.AreEqual(364,sheet.SheetFields.Single(x => x.FieldValue=="Signature of Prescriber").YPos);
			Assert.AreEqual(1,sheet.SheetFields.Count(x => x.FieldType==SheetFieldType.Line && x.Width==230 && x.YPos==360));
			Assert.AreEqual(205,sheet.SheetFields.Single(x => x.FieldName=="Drug").YPos);
			Assert.AreEqual(0,SheetTextFit.FindCut(sheet,isPdf:false).Count,Describe(sheet));
			Assert.AreEqual(1,MakePdf(MakeSingle(SIG_LONG)));
		}

		///<summary>Four lines of directions are printed in the size of the layout, and not one is refused that has room, whoever filled the sheet: the API's copy of the built-in sheets has room for two.</summary>
		[TestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public void Directions_OfOrdinaryLength_ArePrinted(bool isOfServer) {
			_isOfServer=isOfServer;
			SetAddresses(1,1);
			for(int lines=1;lines<=5;lines++) {
				string sig=string.Join("\r\n",Enumerable.Range(1,lines).Select(x => x+". Take one tablet with food"));
				foreach((string fieldName,Func<Sheet> funcMake) in new (string,Func<Sheet>)[] { ("Sig",() => MakeSingle(sig)),("Sig4",() => MakeMulti(4,sig)),("rxpat.PatientInstruction",() => MakeSingle(sig,SheetInternalType.RxInstruction)) }) {
					foreach(bool isPdf in new[] { false,true }) {
						Sheet sheet=SheetTextFit.LayOutCopy(funcMake(),isPdf);
						bool isCut=SheetTextFit.FindCut(sheet,isPdf).Count>0;
						string name=fieldName+", "+lines+" lines, PDF "+isPdf;
						Assert.AreEqual(lines==5 && fieldName!="rxpat.PatientInstruction",isCut,name);
						Assert.AreEqual(fieldName=="rxpat.PatientInstruction" ? 11f : 8f,sheet.SheetFields.Single(x => x.FieldName==fieldName).FontSize,name);
						Assert.IsTrue(SheetPrescriptionRoom.IsOnOnePaper(sheet),name);
					}
				}
			}
		}

		#region A practice's own layout
		private static SheetField Field(SheetFieldType sheetFieldType,string fieldName,string fieldValue,int x,int y,int width,int height,GrowthBehaviorEnum growthBehavior=GrowthBehaviorEnum.None) {
			return new SheetField { FieldType=sheetFieldType,FieldName=fieldName,FieldValue=fieldValue,XPos=x,YPos=y,Width=width,Height=height,FontName="Arial",FontSize=9,GrowthBehavior=growthBehavior,
				RadioButtonGroup="",RadioButtonValue="",ReportableName="",UiLabelMobile="",UiLabelMobileRadioButton="" };
		}

		private Sheet NewSheet(SheetTypeEnum sheetType,int height,params SheetField[] arraySheetFields) {
			return new Sheet { IsNew=true,PatNum=_patient.PatNum,DateTimeSheet=DateTime.Now,SheetType=sheetType,Description="Synthetic",FontName="Arial",FontSize=9,Width=850,Height=height,InternalNote="",
				Parameters=new List<SheetParameter>(),SheetFields=arraySheetFields.ToList() };
		}

		///<summary>The directions grow here and push the line for the signature off the paper. No text is cut: the line has none.</summary>
		private Sheet NewOwnLayout(SheetTypeEnum sheetType) {
			return NewSheet(sheetType,300,Field(SheetFieldType.OutputText,"Drug","Synthetic 500 mg tab",20,100,300,15),
				Field(SheetFieldType.OutputText,"Sig",SIG_LONG,20,120,400,15,GrowthBehaviorEnum.DownLocal),Field(SheetFieldType.OutputText,"Disp","20",20,136,200,15),
				Field(SheetFieldType.Line,"","",20,290,200,0));
		}

		[TestMethod]
		public void OwnLayout_WhoseSignatureLeavesThePaper_IsRefused() {
			foreach(SheetTypeEnum sheetType in new[] { SheetTypeEnum.Rx,SheetTypeEnum.RxMulti }) {
				Sheet NewPushing() {
					Sheet sheet=NewOwnLayout(sheetType);
					sheet.SheetFields[3].YPos=152;
					sheet.Height=170;
					return sheet;
				}
				bool isPrinted=true;
				List<string> listMessages=WindowRig.Run(() => isPrinted=(bool)_typeJob.GetMethod("PrintBatch",FLAGS)!.Invoke(Activator.CreateInstance(_typeJob,nonPublic:true),new object[] { new List<Sheet> { NewPushing() } })!);
				Assert.IsFalse(isPrinted,sheetType+": nothing came out, so none becomes Printed.");
				Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
				StringAssert.Contains(listMessages[0],"signature");
				Assert.AreEqual(sheetType==SheetTypeEnum.RxMulti,listMessages[0].Contains("Print them one by one"),listMessages[0]);
				bool mayGoOn=true;
				listMessages=WindowRig.Run(() => mayGoOn=SheetTextCutL.MayGoOn(NewPushing(),isPaper:false,isPdf:true));//how a sheet's window asks before an e-mail or a PDF
				Assert.IsFalse(mayGoOn);
				StringAssert.Contains(listMessages.Single(),"PDF");
				Assert.ThrowsExactly<ApplicationException>(() => MakePdf(NewPushing()));
				Assert.IsFalse(SheetTextCutL.MayGoOnLaidOut(new[] { SheetTextFit.LayOutCopy(NewPushing(),isPdf:false) },isPdf:false,isSilent:true),"Also when nobody is there to be told.");
			}
		}

		///<summary>A layout for two pages, each prescription on its own one: printed. The directions of the first grow until its line for the signature is on the second page: refused, for nobody could tell which drug is signed there.</summary>
		[TestMethod]
		public void OwnLayout_OfTwoPages_IsPrinted_UnlessASignatureIsParted() {
			Sheet NewTwoPages(string sig,bool hasSecondLine=true,bool isSecondUnused=false) {
				List<SheetField> listFields=new List<SheetField>();
				foreach((string number,int y) in new[] { ("",50),("2",950) }) {
					listFields.Add(Field(SheetFieldType.OutputText,"prov.nameFL"+number,"Alex Sample, DDS",20,y,300,15));
					listFields.Add(Field(SheetFieldType.Line,"","",20,y+20,500,0));
					listFields.Add(Field(SheetFieldType.OutputText,"pat.nameFL"+number,"Jane Sample",20,y+30,300,15));
					listFields.Add(number!="" && isSecondUnused ? Field(SheetFieldType.OutputText,"Drug"+number,"VOID",20,y+50,300,15,GrowthBehaviorEnum.FillDown)
						: Field(SheetFieldType.OutputText,"Drug"+number,"Synthetic"+number+" 500 mg tab",20,y+50,300,15));
					listFields.Add(Field(SheetFieldType.OutputText,"Sig"+number,number=="" ? sig : "",20,y+70,200,15,GrowthBehaviorEnum.DownLocal));
					if(number=="" || hasSecondLine) {
						listFields.Add(Field(SheetFieldType.Line,"","",20,number=="" ? 920 : y+120,200,0));
					}
				}
				listFields.Add(Field(SheetFieldType.OutputText,"Notes","Synthetic",20,136,200,780));
				return NewSheet(SheetTypeEnum.RxMulti,1000,listFields.ToArray());
			}
			Sheet sheet=SheetTextFit.LayOutCopy(NewTwoPages("Once a day"),isPdf:false);
			Assert.AreEqual(2,Sheets.CalculatePageCount(sheet,new Margins(0,0,40,60)));
			Assert.IsTrue(SheetPrescriptionRoom.IsOnOnePaper(sheet));
			sheet=SheetTextFit.LayOutCopy(NewTwoPages(SIG_LONG),isPdf:false);
			Assert.IsTrue(sheet.SheetFields.Exists(x => x.FieldType==SheetFieldType.Line && x.IsPushedDown && x.YPos>940),"Else this shows nothing.");
			Assert.IsFalse(SheetPrescriptionRoom.IsOnOnePaper(sheet));
			foreach(bool isFixedText in new[] { false,true }) {//one signature for the whole sheet, or a text to sign on
				sheet=NewTwoPages("Once a day",hasSecondLine:false);
				if(isFixedText) {
					sheet.SheetFields.Add(Field(SheetFieldType.StaticText,"","Signature __________________",20,1070,300,15));
				}
				Assert.IsFalse(SheetPrescriptionRoom.IsOnOnePaper(SheetTextFit.LayOutCopy(sheet,isPdf:false)),"The second paper has a drug, and nothing to sign on.");
			}
			Assert.IsTrue(SheetPrescriptionRoom.IsOnOnePaper(SheetTextFit.LayOutCopy(NewTwoPages("Once a day",hasSecondLine:false,isSecondUnused:true),isPdf:false)),"VOID needs no signature.");
			sheet=NewTwoPages("Once a day");
			sheet.SheetFields.Add(Field(SheetFieldType.Line,"","",400,945,150,0));
			Assert.IsFalse(SheetPrescriptionRoom.IsOnOnePaper(SheetTextFit.LayOutCopy(sheet,isPdf:false)),"A line that nobody can tell the drug of.");
		}

		///<summary>A line that the layout itself has below the page's end was never printed, and nobody misses it.</summary>
		[TestMethod]
		public void OwnLayout_WhereNothingMoves_IsNotRefused() {
			Sheet sheet=NewOwnLayout(SheetTypeEnum.Rx);
			sheet.SheetFields[1].FieldValue="Take one a day";
			sheet.SheetFields[3].YPos=310;
			Assert.IsTrue(SheetPrescriptionRoom.IsOnOnePaper(SheetTextFit.LayOutCopy(sheet,isPdf:false)));
		}

		///<summary>An address takes the free room below it, and the words before the next line go with that line. What is prescribed stays, and the letters get smaller instead.</summary>
		[TestMethod]
		public void OwnLayout_AddressGrowsIntoTheFreeRoomOnly() {
			(string address,string address2)=GetAddress(4);
			Sheet sheet=NewSheet(SheetTypeEnum.Rx,500,Field(SheetFieldType.OutputText,"pat.address",address+"\r\n"+address2,70,100,180,15,GrowthBehaviorEnum.DownLocal),
				Field(SheetFieldType.StaticText,"","City:",20,115,40,15),Field(SheetFieldType.OutputText,"pat.cityStateZip","Sampletown, WA 98000",70,115,180,15),
				Field(SheetFieldType.OutputText,"Drug","Synthetic 500 mg tab",70,165,300,15));
			SheetField[] arrayFields=sheet.SheetFields.ToArray();
			SheetUtil.CalculateHeights(sheet,null,null,true,0,0,isPrintingOnly:true);
			SheetTextFit.MakeFit(sheet,isPdf:false);
			Assert.AreEqual(165,arrayFields[3].YPos);
			Assert.AreEqual(151,arrayFields[2].YPos,"down to the drug");
			Assert.AreEqual(arrayFields[2].YPos,arrayFields[1].YPos);
			Assert.IsTrue(arrayFields[0].FontSize<9 && arrayFields[0].FontSize>=6,arrayFields[0].FontSize.ToString());
			Assert.AreEqual(0,SheetTextFit.FindCut(sheet,isPdf:false).Count);
		}

		///<summary>Only prescriptions: on any other sheet an address pushes down what is below it, as before.</summary>
		[TestMethod]
		public void OtherSheets_MoveAsBefore() {
			(string address,string address2)=GetAddress(4);
			Sheet sheet=NewSheet(SheetTypeEnum.PatientLetter,500,Field(SheetFieldType.OutputText,"pat.address",address+"\r\n"+address2,70,100,180,15,GrowthBehaviorEnum.DownLocal),
				Field(SheetFieldType.StaticText,"","Synthetic",70,115,180,15),Field(SheetFieldType.StaticText,"","Beside it",400,115,180,15));
			SheetField[] arrayFields=sheet.SheetFields.ToArray();
			SheetUtil.CalculateHeights(sheet);
			Assert.IsTrue(arrayFields[1].YPos>=100+arrayFields[0].Height);
			Assert.AreEqual(arrayFields[1].YPos,arrayFields[2].YPos);
			Assert.AreEqual(9f,arrayFields[0].FontSize);
		}
		#endregion A practice's own layout
	}
}
