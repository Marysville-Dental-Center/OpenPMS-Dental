// Text that does not fit into its field (SheetTextFit): found when paper or a PDF leaves a part of it out, and only then; a prescription is refused, other sheets are told of once.
// Synthetic data only; no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;

namespace M2SHEETSTests {
	[TestClass]
	public class SheetTextFitTests {
		private const string DIRECTIONS="Take one tablet by mouth every six hours with food as needed for pain. Do not take more than four tablets in one day. Do not drive or drink alcohol while you take this medicine. "
			+"Stop and call the practice at 555-0123 if a rash appears.";
		private readonly List<string> _listTold=new List<string>();
		private readonly List<string> _listAsked=new List<string>();

		[TestInitialize]
		public void TestInitialize() {
			Samples.UseUsEnglish();
			Samples.RequireFonts("Arial");
			SetTold(x => _listTold.Add(x));
			SheetTextCutL.FuncAskOverride=x => {
				_listAsked.Add(x);
				return true;
			};
		}

		[TestCleanup]
		public void TestCleanup() {
			SetTold(null);
			SheetTextCutL.FuncAskOverride=null;
		}

		///<summary>SetupListsL.ActionShowOverride. By reflection: it is in WpfControlsOD, which this project does not reference.</summary>
		private static void SetTold(Action<string>? action) {
			System.Reflection.Assembly assembly=System.Reflection.Assembly.Load("WpfControlsOD");
			assembly.GetType("OpenPmsDental.SetupListsL",throwOnError:true)!.GetProperty("ActionShowOverride")!.SetValue(null,action);
		}

		private static Sheet NewSheet(SheetTypeEnum sheetType,params SheetField[] arraySheetFields) {
			return new Sheet { SheetType=sheetType,FontName="Arial",FontSize=11f,Width=850,Height=1100,Description="Synthetic "+sheetType,Parameters=new List<SheetParameter>(),
				SheetFields=new List<SheetField>(arraySheetFields) };
		}

		private static SheetField Output(string fieldName,string text,int width=325,int height=28,float fontSize=8f) {
			SheetField sheetField=Samples.TextField(text,sheetFieldType:SheetFieldType.OutputText,width:width,height:height);
			sheetField.FieldName=fieldName;
			sheetField.FontSize=fontSize;
			return sheetField;
		}

		private static void AssertNames(Sheet sheet,bool isPdf,params string[] arrayNames) {
			CollectionAssert.AreEqual(arrayNames,SheetTextFit.FindCutBefore(sheet,isPdf).Select(x => SheetTextFit.GetName(x)).ToArray(),sheet.SheetType+(isPdf ? " PDF" : " paper"));
		}

		#region A prescription
		[TestMethod]
		public void Prescription_WithDirectionsThatDoNotFit_IsRefused_OnPaperAndAsAPdf() {
			foreach(SheetTypeEnum sheetType in new[] { SheetTypeEnum.Rx,SheetTypeEnum.RxMulti,SheetTypeEnum.RxInstruction }) {
				Sheet sheet=NewSheet(sheetType,Output("Drug","Synthetic 500 mg tab"),Output("Sig",DIRECTIONS));
				AssertNames(sheet,false,"the directions");
				AssertNames(sheet,true,"the directions");
				_listTold.Clear();
				Assert.IsFalse(SheetTextCutL.MayGoOn(sheet,isPaper:true,isPdf:false));
				Assert.IsFalse(SheetTextCutL.MayGoOnLaidOut(new[] { sheet },isPdf:false,isKnown:true),"Not even when it was asked about.");
				Assert.IsFalse(SheetTextCutL.MayGoOn(sheet,isPaper:false,isPdf:true));
				Assert.AreEqual(3,_listTold.Count);
				StringAssert.StartsWith(_listTold[0],"The prescription is not printed, because a part of it would be missing.");
				StringAssert.Contains(_listTold[0],sheetType==SheetTypeEnum.RxMulti ? "\r\n- the directions of Synthetic 500 mg tab\r\n" : "\r\n- the directions\r\n");
				StringAssert.Contains(_listTold[0],"Shorten the text, or have the field made larger");
				Assert.IsFalse(_listTold[0].Contains("the drug"));
				StringAssert.StartsWith(_listTold[2],"The PDF of the prescription is not made");
				ApplicationException exception=Assert.ThrowsExactly<ApplicationException>(() => new SheetDrawingJob().CreatePdf(sheet),"Whoever makes it, nobody asked.");
				StringAssert.Contains(exception.Message,"the directions");
			}
			Assert.AreEqual(0,_listAsked.Count);
		}

		[TestMethod]
		public void Prescription_NobodyThere_IsNotPrinted_AndNobodyIsAsked() {
			Assert.IsFalse(SheetTextCutL.MayGoOnLaidOut(new[] { NewSheet(SheetTypeEnum.Rx,Output("Sig",DIRECTIONS)) },isPdf:false,isSilent:true));
			Assert.IsTrue(SheetTextCutL.MayGoOnLaidOut(new[] { NewSheet(SheetTypeEnum.LabelPatient,Output("Sig",DIRECTIONS)) },isPdf:false,isSilent:true),"Another sheet goes on.");
			Assert.AreEqual(0,_listTold.Count+_listAsked.Count);
		}

		[TestMethod]
		public void Prescription_ThatFits_IsMade() {
			Sheet sheet=NewSheet(SheetTypeEnum.Rx,Output("Drug","Synthetic 500 mg tab",height:14),Output("Sig","Take one tablet by mouth every six hours with food as needed for pain, for five days"));
			AssertNames(sheet,false);
			AssertNames(sheet,true);
			Assert.IsTrue(SheetTextCutL.MayGoOn(sheet,isPaper:true,isPdf:true));
			Assert.AreEqual(1,new SheetDrawingJob().CreatePdf(sheet).PageCount);
			Assert.AreEqual(0,_listTold.Count+_listAsked.Count);
		}

		///<summary>Directions that grow have room, until they come to the end of the only page.</summary>
		[TestMethod]
		public void Prescription_WhoseDirectionsGrow_HasRoom_ButNotBelowThePage() {
			SheetField sheetField=Output("Sig",DIRECTIONS);
			sheetField.GrowthBehavior=GrowthBehaviorEnum.DownLocal;
			AssertNames(NewSheet(SheetTypeEnum.Rx,sheetField),false);
			AssertNames(NewSheet(SheetTypeEnum.Rx,sheetField),true);
			sheetField.YPos=1080;
			AssertNames(NewSheet(SheetTypeEnum.Rx,sheetField),false,"the directions");
			AssertNames(NewSheet(SheetTypeEnum.Rx,sheetField),true,"the directions");
		}

		///<summary>Directions in 11 points in a field that has room for them in 8: smaller, and all there. Nothing else on the sheet changes. Any other sheet does the same.</summary>
		[TestMethod]
		public void Prescription_WhoseDirectionsFitWhenSmaller_IsMade_WithASmallerFont() {
			string text=DIRECTIONS.Substring(0,90);
			foreach(bool isPdf in new[] { false,true }) {
				Sheet sheet=NewSheet(SheetTypeEnum.Rx,Output("Drug","Synthetic 500 mg tab",height:20,fontSize:11f),Output("Sig",text,fontSize:11f));
				Assert.AreEqual(1,SheetTextFit.FindCut(sheet,isPdf).Count,"As it is, it does not fit.");
				SheetTextFit.MakeFit(sheet,isPdf);
				Assert.AreEqual(0,SheetTextFit.FindCut(sheet,isPdf).Count);
				Assert.AreEqual(11f,sheet.SheetFields[0].FontSize);
				Assert.IsTrue(sheet.SheetFields[1].FontSize<11f && sheet.SheetFields[1].FontSize>=8f,sheet.SheetFields[1].FontSize.ToString());
				if(!isPdf) {
					Assert.IsTrue(1-(double)Ink(sheet.SheetFields[1],28)/Ink(sheet.SheetFields[1],200)<0.001,"All of its ink is there.");
				}
				Sheet sheetOther=NewSheet(SheetTypeEnum.PatientForm,Output("Sig",text,fontSize:11f));
				SheetTextFit.MakeFit(sheetOther,isPdf);
				Assert.AreEqual(sheet.SheetFields[1].FontSize,sheetOther.SheetFields[0].FontSize,1f);
				Assert.AreEqual(0,SheetTextFit.FindCut(sheetOther,isPdf).Count);
				Assert.IsTrue(SheetTextCutL.MayGoOn(NewSheet(SheetTypeEnum.Rx,Output("Sig",text,fontSize:11f)),isPaper:!isPdf,isPdf:isPdf));
			}
			Assert.AreEqual(1,new SheetDrawingJob().CreatePdf(NewSheet(SheetTypeEnum.Rx,Output("Sig",text,fontSize:11f))).PageCount);
			Assert.AreEqual(0,_listTold.Count+_listAsked.Count);
		}

		///<summary>What is prescribed is not made smaller than 8 points: it is refused, and the font stays. A layout's own font that is smaller stays, too; nothing is made larger.</summary>
		[TestMethod]
		public void Prescription_IsNotMadeSmallerThanEightPoints() {
			foreach((float fontSize,string text) in new[] { (8f,DIRECTIONS.Substring(0,140)),(10f,DIRECTIONS),(7f,DIRECTIONS),(7f,"Once a day") }) {
				Sheet sheet=NewSheet(SheetTypeEnum.Rx,Output("Sig",text,fontSize:fontSize));
				SheetTextFit.MakeFit(sheet,isPdf:false);
				Assert.AreEqual(fontSize,sheet.SheetFields[0].FontSize);
				Assert.AreEqual(text.Length<20,SheetTextCutL.MayGoOn(sheet,isPaper:true,isPdf:false));
			}
		}

		///<summary>Nobody can shorten a name, and the patient needs the prescription. A name of 25 letters is a little smaller (6 points at the least); one that does not fit even then is asked about, and the
		///prescription can be printed.</summary>
		[TestMethod]
		public void Prescription_WithALongName_IsNotRefused() {
			Sheet sheet=NewSheet(SheetTypeEnum.Rx,Output("pat.nameFL","Alexandrina Sampletonhaugh",width:150,height:14),Output("Sig","Once a day"));
			sheet.SheetFields[0].FontName="Microsoft Sans Serif";//as the built-in prescription has it
			Assert.IsTrue(SheetTextCutL.MayGoOn(sheet,isPaper:true,isPdf:true));
			Assert.AreEqual(0,_listTold.Count+_listAsked.Count);
			sheet.SheetFields[0].FieldValue="Maximiliana-Alexandrina Sampleton-Featherstonehaugh von Synthetic";
			Assert.IsTrue(SheetTextCutL.MayGoOn(sheet,isPaper:true,isPdf:false));
			StringAssert.Contains(_listAsked.Single(),"- the patient's name\r\n");
			Assert.AreEqual(1,new SheetDrawingJob().CreatePdf(sheet.Copy()).PageCount);
			_listAsked.Clear();
			sheet.SheetFields[1].FieldValue=DIRECTIONS;
			Assert.IsFalse(SheetTextCutL.MayGoOn(sheet,isPaper:true,isPdf:false));
			StringAssert.Contains(_listTold.Single(),"the directions");
			Assert.IsFalse(_listTold.Single().Contains("the patient's name"));
			Assert.AreEqual(0,_listAsked.Count);
		}

		///<summary>The error of a PDF that the program makes by itself can go into a log: it has no text of the sheet.</summary>
		[TestMethod]
		public void Prescription_RefusedWithNobodyThere_SaysNoTextOfTheSheet() {
			Sheet sheet=NewSheet(SheetTypeEnum.RxInstruction,Samples.TextField("Dear Jane Sample, "+DIRECTIONS,width:200,height:17));
			ApplicationException exception=Assert.ThrowsExactly<ApplicationException>(() => new SheetDrawingJob().CreatePdf(sheet));
			StringAssert.Contains(exception.Message,"- a text without a name\r\n");
			Assert.IsFalse(exception.Message.Contains("Jane"));
		}

		[TestMethod]
		public void SecondPrescriptionOfThePage_IsNamed() {
			AssertNames(NewSheet(SheetTypeEnum.RxMulti,Output("Sig","Once a day"),Output("Sig2",DIRECTIONS),Output("Drug3",DIRECTIONS),Output("Disp4",DIRECTIONS)),false,"the directions 2","the drug 3","the quantity 4");
		}
		#endregion A prescription

		#region Other sheets
		[TestMethod]
		public void OtherSheet_IsAskedAbout_AndMadeWhenNobodyIs() {
			SheetField sheetFieldMisc=Samples.TextField(DIRECTIONS,sheetFieldType:SheetFieldType.InputField,width:200,height:17);
			SheetField sheetFieldReport=sheetFieldMisc.Copy();
			sheetFieldReport.ReportableName="Allergies";
			Sheet sheet=NewSheet(SheetTypeEnum.PatientForm,sheetFieldMisc,sheetFieldReport,Samples.TextField("Short"));
			Assert.IsTrue(SheetTextCutL.MayGoOn(sheet,isPaper:true,isPdf:true));
			string question=_listAsked.Single();
			StringAssert.StartsWith(question,"A part of this text will be missing on paper");
			StringAssert.Contains(question,"- \"Take one tablet by mouth every six hours...\"");
			StringAssert.Contains(question,"- Allergies\r\n");
			StringAssert.EndsWith(question,"Print anyway?");
			Assert.AreEqual(1,question.Split(new[] { "- Allergies" },StringSplitOptions.None).Length-1,"Each field once, though paper and PDF both cut it.");
			SheetTextCutL.FuncAskOverride=x => false;
			Assert.IsFalse(SheetTextCutL.MayGoOn(sheet,isPaper:false,isPdf:true));
			Assert.AreEqual(200,sheet.SheetFields[0].Width);
			Assert.AreEqual(DIRECTIONS,sheet.SheetFields[0].FieldValue,"The sheet stays as it is.");
			Assert.AreEqual(1,new SheetDrawingJob().CreatePdf(sheet).PageCount,"A PDF that the program makes by itself is not held up.");
			Assert.AreEqual(0,_listTold.Count);
		}

		[TestMethod]
		public void ManySheets_AreOneQuestion() {
			List<Sheet> listSheets=Enumerable.Range(0,40).Select(x => NewSheet(SheetTypeEnum.LabelAppointment,Output("address",x<12 ? DIRECTIONS : "1 Sample St",width:150,height:14),
				Output("nameFL",x==3 ? DIRECTIONS : "Jane Sample",width:150,height:14))).ToList();
			Assert.IsTrue(SheetTextCutL.MayPrint(listSheets));
			StringAssert.Contains(_listAsked.Single(),"- Synthetic LabelAppointment: the patient's address (12 sheets)\r\n- Synthetic LabelAppointment: the patient's name (1 sheet)\r\n");
			_listAsked.Clear();
			Assert.IsTrue(SheetTextCutL.MayGoOnLaidOut(listSheets,isPdf:false));
			Assert.AreEqual(1,_listAsked.Count);
			Assert.IsTrue(SheetTextCutL.MayGoOnLaidOut(listSheets,isPdf:false,isKnown:true));
			Assert.AreEqual(1,_listAsked.Count,"Asked already.");
		}

		[TestMethod]
		public void ChoiceOfAList_ThatIsTooLong_IsFound() {
			SheetField sheetField=Samples.TextField("Somebody else in the same household;Mother|Father|Somebody else in the same household",sheetFieldType:SheetFieldType.ComboBox,width:60,height:17);
			sheetField.FieldName="Relation";
			AssertNames(NewSheet(SheetTypeEnum.PatientForm,sheetField),false,"Relation");
			AssertNames(NewSheet(SheetTypeEnum.PatientForm,sheetField),true,"Relation");
			sheetField.FieldValue="Mother;Mother|Father|Somebody else in the same household";
			AssertNames(NewSheet(SheetTypeEnum.PatientForm,sheetField),false);
			AssertNames(NewSheet(SheetTypeEnum.PatientForm,sheetField),true);
		}

		[TestMethod]
		public void OtherScripts_AreFoundToo() {
			foreach(string text in new[] { Samples.Russian,Samples.Hebrew,Samples.Arabic,Samples.Hindi }) {
				foreach(bool isPdf in new[] { false,true }) {
					AssertNames(NewSheet(SheetTypeEnum.PatientForm,Output("note",text,height:20,fontSize:9f)),isPdf);
					AssertNames(NewSheet(SheetTypeEnum.PatientForm,Output("note",string.Join(" ",Enumerable.Repeat(text,80)),height:40,fontSize:9f)),isPdf,"note");
				}
			}
		}
		#endregion Other sheets

		#region Only what is really missing
		///<summary>Compared with what the print engine draws at 600 dots per inch: a field without a finding shows all of its text's ink, but for the tails of g and y, and one with a finding does not.</summary>
		[TestMethod]
		public void Paper_IsFound_ExactlyWhenInkIsMissing() {
			int countCut=0;
			int countWhole=0;
			foreach(float fontSize in new[] { 8f,9.5f,11f }) {
				foreach(bool isPrescription in new[] { false,true }) {
					for(int height=8;height<=60;height+=2) {
						string text="Take one HNM at noon and one at ten, then no more HNM";//none of the letters has a tail
						SheetField sheetField=Output("note",text,width:220,height:height,fontSize:fontSize);
						Sheet sheet=NewSheet(isPrescription ? SheetTypeEnum.RxInstruction : SheetTypeEnum.PatientForm,sheetField);
						bool isCut=SheetTextFit.FindCut(sheet,isPdf:false).Count>0;
						long inkAll=Ink(sheetField,200);
						double missing=1-(double)Ink(sheetField,height)/inkAll;
						string what=fontSize+" pt, height "+height+", prescription "+isPrescription+", missing "+missing;
						if(isCut) {
							countCut++;
							Assert.IsTrue(missing>0 || isPrescription,what);//a prescription needs room for tails, too
						}
						else {
							countWhole++;
							Assert.IsTrue(missing<0.01,what);
						}
					}
				}
			}
			Assert.IsTrue(countCut>30 && countWhole>30,countCut+" cut, "+countWhole+" whole");
		}

		private static long Ink(SheetField sheetField,int height) {
			const int SCALE=6;
			using Bitmap bitmap=new Bitmap((sheetField.Width+20)*SCALE,260*SCALE,PixelFormat.Format32bppArgb);
			bitmap.SetResolution(600,600);
			using(Graphics g=Graphics.FromImage(bitmap))
			using(Font font=new Font(sheetField.FontName,sheetField.FontSize)) {
				g.Clear(Color.White);
				g.PageUnit=GraphicsUnit.Inch;
				g.PageScale=0.01f;//hundredths of an inch, as a printer's page
				g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAlias;
				SheetTextDrawing.DrawString(g,sheetField.FieldValue,font,Brushes.Black,new Rectangle(0,0,sheetField.Width,height),HorizontalAlignment.Left);
			}
			BitmapData bitmapData=bitmap.LockBits(new Rectangle(0,0,bitmap.Width,bitmap.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
			byte[] arrayBytes=new byte[bitmapData.Stride*bitmapData.Height];
			System.Runtime.InteropServices.Marshal.Copy(bitmapData.Scan0,arrayBytes,0,arrayBytes.Length);
			bitmap.UnlockBits(bitmapData);
			long ink=0;
			for(int i=0;i<arrayBytes.Length;i+=4) {
				ink+=255-arrayBytes[i];
			}
			return ink;
		}

		///<summary>Two headings of the program's own forms, in their own fields: a hair too wide, they were printed without their colon. Nobody is asked about them, and they are printed in full.</summary>
		[TestMethod]
		public void AHeadingAHairTooWide_IsPrintedInFull() {
			foreach((string text,int width) in new[] { ("Reason for today's visit:",150),("Preferred Contact Method for Confirmations:",275) }) {
				SheetField sheetField=Output("heading",text,width:width,height:16,fontSize:10f);
				AssertNames(NewSheet(SheetTypeEnum.PatientForm,sheetField),false);
				double missing=1-(double)Ink(sheetField,16)/Ink(sheetField,200);
				Assert.IsTrue(missing<0.001,text+" missing "+missing);//the colon is 0.5% to 1% of the ink
			}
		}

		///<summary>A field that grows has room for its text, whatever its length, on paper and in a PDF: nothing may be said of it.</summary>
		[TestMethod]
		public void FieldsThatGrow_AreNeverFound() {
			List<string> listFound=new List<string>();
			string paragraph=string.Join(" ",Enumerable.Repeat(DIRECTIONS,24));
			foreach(string fontName in new[] { "Arial","Microsoft Sans Serif","Times New Roman","Courier New" }) {
				foreach(float fontSize in new[] { 8f,9f,10f,11f,12f }) {
					for(int length=40;length<paragraph.Length;length=length*4/3) {
						SheetField sheetField=Samples.TextField(paragraph.Substring(0,length)+"\r\n\r\nThank you",fontName,width:650,height:17);
						sheetField.FontSize=fontSize;
						sheetField.GrowthBehavior=GrowthBehaviorEnum.DownGlobal;
						Sheet sheet=NewSheet(SheetTypeEnum.PatientLetter,sheetField);
						foreach(bool isPdf in new[] { false,true }) {
							if(SheetTextFit.FindCutBefore(sheet,isPdf).Count>0) {
								listFound.Add(fontName+" "+fontSize+" "+length+(isPdf ? " PDF" : " paper"));
							}
						}
					}
				}
			}
			Assert.AreEqual(0,listFound.Count,string.Join("; ",listFound));
		}
		#endregion Only what is really missing
	}
}
