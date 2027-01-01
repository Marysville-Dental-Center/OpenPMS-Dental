// The print guard for the office's documents (package UI-2a-3): a sheet as a PDF (SheetDrawingJob.CreatePdf) and as a printed first page
// (SheetPrintingJob.DrawSheetFirstPage), a sheet grid drawn by SheetDrawingJob (bitmap and PDF, with the sheet's default font and with a field
// font), a claim form printed by FormClaimPrint's page event, the perio chart page as FormPerio prints it (FormPerio.SetUpForPrint and
// DrawPrintPage), and the claim's perio chart attachment picture (FormClaimEdit.GetPerioAttachmentBitmap) are identical with today's font
// tokens and with UI-2b's. Synthetic rows in the scratch database ui2a3_*; nothing is printed and no window is shown.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Drawing.Printing;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Runtime.Serialization;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using PdfSharp.Drawing;
using PdfSharp.Pdf;

namespace PrintGuardTests {
	[TestClass]
	public class DocumentPrintGuardTests {
		#region Sheets
		[TestMethod]
		public void Sheet_PdfAndPrintedPage_AreTheSameWithUi2bFonts() {
			Guard.AssertSameWithUi2bFonts("Sheet_Pdf",() => Guard.GetPdfPages(new SheetDrawingJob().CreatePdf(NewSheet())),PrintGuardDb.Begin);
			Guard.AssertSameWithUi2bFonts("Sheet_PrintedPage",() => Guard.DrawToPixels(850,1100,g => {
				Type typeJob=typeof(FormOpenDental).Assembly.GetType("OpenPmsDental.SheetPrintingJob",true);
				object sheetPrintingJob=Activator.CreateInstance(typeJob,nonPublic:true);
				Invoke(typeJob,sheetPrintingJob,"DrawSheetFirstPage",g,NewSheet());
			}),PrintGuardDb.Begin);
		}

		[TestMethod]
		public void SheetGrid_BitmapAndPdf_AreTheSameWithUi2bFonts() {
			//The grid of a sheet as SheetDrawingJob draws it (a GridOD made IsForSheets), with the sheet's default font (the grid's print fonts) and
			//with a font of its own (FontForSheets).
			foreach(string fontName in new[] { "","Arial" }) {
				string name="SheetGrid_"+(fontName=="" ? "DefaultFont" : fontName);
				Guard.AssertSameWithUi2bFonts(name+"_Bitmap",() => Guard.DrawToPixels(850,1100,g => {
					Sheet sheet=NewSheet();
					new SheetDrawingJob().DrawFieldGridHelper(NewGridField(fontName),sheet,g,null,null,null,null,isPrinting:true,table:NewProcTable());
				}),PrintGuardDb.Begin);
				Guard.AssertSameWithUi2bFonts(name+"_Pdf",() => {
					Sheet sheet=NewSheet();
					PdfDocument pdfDocument=new PdfDocument();
					PdfPage pdfPage=pdfDocument.AddPage();
					using(XGraphics xGraphics=XGraphics.FromPdfPage(pdfPage)) {
						xGraphics.SmoothingMode=XSmoothingMode.HighQuality;//as CreatePdfPage; the grid's PDF methods convert to points themselves
						new SheetDrawingJob().DrawFieldGridHelper(NewGridField(fontName),sheet,null,xGraphics,null,null,null,table:NewProcTable());
					}
					return Guard.GetPdfPages(pdfDocument);
				},PrintGuardDb.Begin);
			}
		}
		#endregion Sheets

		#region Claim form
		[TestMethod]
		public void ClaimForm_PrintedPages_AreTheSameWithUi2bFonts() {
			long claimNum=0;
			long patNum=0;
			StaRunner.Run(() => {
				PrintGuardDb.Begin();
				SyntheticRows.CreateClaim(out claimNum,out patNum);
			});
			List<ClaimForm> listClaimForms=null;
			StaRunner.Run(() => {
				PrintGuardDb.Begin();
				listClaimForms=ClaimForms.GetInternalClaims().Where(x => x.Description.StartsWith("ADA") || x.Description==ClaimForms.DescriptionDentiCalDC217_2019)
					.OrderBy(x => x.Description).ToList();
			});
			Assert.IsTrue(listClaimForms.Count>=2,"The internal ADA and DC217 claim forms.");
			foreach(ClaimForm claimForm in listClaimForms) {
				Guard.AssertSameWithUi2bFonts("ClaimForm_"+new string(claimForm.Description.Where(char.IsLetterOrDigit).ToArray()),() => {
					List<byte> listBytes=new List<byte>();
					FormClaimPrint formClaimPrint=(FormClaimPrint)FormatterServices.GetUninitializedObject(typeof(FormClaimPrint));
					GC.SuppressFinalize(formClaimPrint);
					formClaimPrint.ClaimFormCur=claimForm;
					formClaimPrint.ClaimNum=claimNum;
					formClaimPrint.PatNum=patNum;
					//The page event sets this label's text after the last page; the window is never built.
					FieldInfo fieldLabel=typeof(FormClaimPrint).GetField("labelTotPages",BindingFlags.Instance|BindingFlags.NonPublic);
					fieldLabel.SetValue(formClaimPrint,Activator.CreateInstance(fieldLabel.FieldType));
					for(int page=0;page<5;page++) {
						bool hasMorePages=false;
						listBytes.AddRange(Guard.DrawToPixels(850,1100,g => {
							PrintPageEventArgs printPageEventArgs=new PrintPageEventArgs(g,new Rectangle(0,0,850,1100),new Rectangle(0,0,850,1100),new PageSettings());
							Invoke(typeof(FormClaimPrint),formClaimPrint,"pd2_PrintPage",null,printPageEventArgs);
							hasMorePages=printPageEventArgs.HasMorePages;
						}));
						if(!hasMorePages) {
							break;
						}
					}
					return listBytes.ToArray();
				},PrintGuardDb.Begin);
			}
		}
		#endregion Claim form

		#region Perio chart
		[TestMethod]
		public void PerioChart_PrintAndClaimAttachment_AreTheSameWithUi2bFonts() {
			long patNum=0;
			StaRunner.Run(() => {
				PrintGuardDb.Begin();
				patNum=SyntheticRows.CreatePerioExam();
			});
			//The printed perio chart page through the program's own methods: FormPerio.SetUpForPrint, as butPrint_Click calls it (the chart on a
			//window, moved by that window's LayoutManager), and FormPerio.DrawPrintPage, as pd2_PrintPage calls it, with the index colors and the red
			//thresholds FormPerio_Load gives the window and a fixed print date, so the page is the same on every run.
			Guard.AssertSameWithUi2bFonts("PerioChart_Print",() => {
				Patient patient=Patients.GetPat(patNum);
				ContrPerio contrPerio=new ContrPerio { PatNum=patNum };//the implant marker reads the patient's procedures
				using(HostFormOD hostFormOD=new HostFormOD(contrPerio)) {//disposes the chart with the window
					contrPerio.ListPerioExams=PerioExams.Refresh(patNum);
					contrPerio.ListPerioMeasures=PerioMeasures.GetForPatient(patNum);
					contrPerio.IdxExamSelected=contrPerio.ListPerioExams.Count-1;
					contrPerio.LoadData();
					FormPerio.SetUpForPrint(contrPerio,hostFormOD.GetLayoutManager());
					Assert.AreEqual(new Size(602,642+3*13),contrPerio.Size,"SetUpForPrint gives the chart its printed size.");
					List<Def> listDefsMiscColors=Defs.GetDefsForCategory(DefCat.MiscColors,isShort:true);
					return Guard.DrawToPixels(850,1100,g => FormPerio.DrawPrintPage(g,contrPerio,patient,
						listDefsMiscColors[(int)DefCatMiscColors.PerioPlaque].ItemColor,listDefsMiscColors[(int)DefCatMiscColors.PerioCalculus].ItemColor,
						listDefsMiscColors[(int)DefCatMiscColors.PerioBleeding].ItemColor,listDefsMiscColors[(int)DefCatMiscColors.PerioSuppuration].ItemColor,
						PrefC.GetString(PrefName.PerioRedProb),PrefC.GetString(PrefName.PerioRedMGJ),PrefC.GetString(PrefName.PerioRedGing),
						PrefC.GetString(PrefName.PerioRedCAL),PrefC.GetString(PrefName.PerioRedFurc),PrefC.GetString(PrefName.PerioRedMob),
						new DateTime(2026,1,6,9,0,0)));
				}
			},PrintGuardDb.Begin);
			//FormClaimEdit's Perio Chart attachment, through the program's own method.
			Guard.AssertSameWithUi2bFonts("PerioChart_ClaimAttachment",() => {
				Patient patient=Patients.GetPat(patNum);
				using(Bitmap bitmap=FormClaimEdit.GetPerioAttachmentBitmap(patient)) {
					return Guard.GetPixels(bitmap);
				}
			},PrintGuardDb.Begin);
		}

		///<summary>SCALED-SCREEN: the picture of Perio Chart's Save to Images is the same from every computer: with the window at 125% and 150% it
		///has every pixel that it has at 100%, and the chart in the window keeps its size, font and scale.</summary>
		[TestMethod]
		public void PerioChart_SavedPicture_IsTheSameFromAScaledScreen() {
			StaRunner.Run(() => {
				PrintGuardDb.Begin();
				long patNum=SyntheticRows.CreatePerioExam();
				byte[] GetPixelsAt(float scale) {
					ContrPerio contrPerio=new ContrPerio { PatNum=patNum };
					using HostFormOD hostFormOD=new HostFormOD(contrPerio);//disposes the chart with the window
					LayoutManagerForms layoutManager=hostFormOD.GetLayoutManager();
					layoutManager.SetScaleMS(scale);
					contrPerio.LayoutManager.SetScaleMS(scale);
					contrPerio.ListPerioExams=PerioExams.Refresh(patNum);
					contrPerio.ListPerioMeasures=PerioMeasures.GetForPatient(patNum);
					contrPerio.IdxExamSelected=contrPerio.ListPerioExams.Count-1;
					contrPerio.LoadData();
					contrPerio.FitToSize=true;//as FormPerio sets it
					layoutManager.MoveSize(contrPerio,new Size(layoutManager.Scale(680),layoutManager.Scale(740)));
					Size size=contrPerio.Size;
					Font font=contrPerio.Font;
					Rectangle rectangleShowing=contrPerio.GetRectangleBoundsShowing();
					using Bitmap bitmap=FormPerio.GetPictureToSave(contrPerio,layoutManager,"Synthetic Practice","Synthetic Patient, 01/02/1980","1/6/2026");
					Assert.AreEqual(new Size(750,1000),bitmap.Size);
					Assert.AreEqual(size,contrPerio.Size);
					Assert.AreEqual(font,contrPerio.Font);
					Assert.AreEqual(rectangleShowing,contrPerio.GetRectangleBoundsShowing(),"The chart in the window is as before at "+scale);
					Assert.IsFalse(contrPerio.LayoutManager.Is96dpi);
					return Guard.GetPixels(bitmap);
				}
				byte[] pixels100=GetPixelsAt(1f);
				CollectionAssert.AreEqual(pixels100,GetPixelsAt(1.25f),"at 125%");
				CollectionAssert.AreEqual(pixels100,GetPixelsAt(1.5f),"at 150%");
			});
		}

		///<summary>Windows Forms disposes the font that it scaled for a monitor as soon as the control gets another one. The picture gave the chart that font back: "Parameter is not valid" at its next drawing.</summary>
		[TestMethod]
		public void PerioChart_SavedPicture_GivesTheChartAFontThatIsNotDisposed() {
			StaRunner.Run(() => {
				PrintGuardDb.Begin();
				ContrPerio contrPerio=new ContrPerio { PatNum=SyntheticRows.CreatePerioExam() };
				using HostFormOD hostFormOD=new HostFormOD(contrPerio);//disposes the chart with the window
				contrPerio.ListPerioExams=PerioExams.Refresh(contrPerio.PatNum);
				contrPerio.ListPerioMeasures=PerioMeasures.GetForPatient(contrPerio.PatNum);
				contrPerio.IdxExamSelected=contrPerio.ListPerioExams.Count-1;
				contrPerio.LoadData();
				contrPerio.FitToSize=true;//as FormPerio sets it
				hostFormOD.GetLayoutManager().MoveSize(contrPerio,new Size(680,740));
				Font fontScaled=new Font("Arial",9.5f);
				contrPerio.Font=fontScaled;
				contrPerio.FontChanged+=(sender,e) => fontScaled.Dispose();//as Windows Forms does with its own
				using Bitmap bitmap=FormPerio.GetPictureToSave(contrPerio,hostFormOD.GetLayoutManager(),"Synthetic Practice","Synthetic Patient, 01/02/1980","1/6/2026");
				Assert.AreEqual(9.5f,contrPerio.Font.Size);
				Assert.IsTrue(contrPerio.Font.GetHeight()>0,"The font shown is valid.");
			});
		}
		#endregion Perio chart

		#region Helpers
		///<summary>A letter-size patient form with text in the sheet's default font, in a field font of its own (Microsoft Sans Serif, Arial and
		///Times New Roman, regular and bold), right-aligned and wrapped text, a rectangle, a line and a check box.</summary>
		public static Sheet NewSheet() {
			List<SheetField> listSheetFields=new List<SheetField> {
				TextField("Synthetic patient form, default font",50,50,""),
				TextField("Microsoft Sans Serif text 8.25",50,90,"Microsoft Sans Serif",8.25f),
				TextField("Bold Arial heading",50,130,"Arial",12f,isBold:true),
				TextField("Times New Roman paragraph that is long enough to wrap onto a second line within the field's width on the page.",50,170,"Times New Roman",10f),
				TextField("Right aligned",50,250,"Arial",9f,textAlign:HorizontalAlignment.Right),
				new SheetField { FieldType=SheetFieldType.Rectangle,XPos=40,YPos=40,Width=500,Height=260,ItemColor=Color.Black,FieldValue="",FieldName="",
					FontName="",RadioButtonValue="",RadioButtonGroup="",ReportableName="",UiLabelMobile="",UiLabelMobileRadioButton="" },
				new SheetField { FieldType=SheetFieldType.Line,XPos=40,YPos=320,Width=500,Height=0,ItemColor=Color.Black,FieldValue="",FieldName="",
					FontName="",RadioButtonValue="",RadioButtonGroup="",ReportableName="",UiLabelMobile="",UiLabelMobileRadioButton="" },
				new SheetField { FieldType=SheetFieldType.CheckBox,XPos=40,YPos=340,Width=12,Height=12,ItemColor=Color.Black,FieldValue="X",FieldName="misc",
					FontName="",RadioButtonValue="",RadioButtonGroup="",ReportableName="",UiLabelMobile="",UiLabelMobileRadioButton="" },
			};
			return new Sheet {
				SheetType=SheetTypeEnum.PatientForm,
				FontName="Microsoft Sans Serif",
				FontSize=9f,
				Width=850,
				Height=1100,
				IsLandscape=false,
				Description="Print guard synthetic",
				Parameters=new List<SheetParameter>(),
				SheetFields=listSheetFields,
			};
		}

		private static SheetField TextField(string text,int xPos,int yPos,string fontName,float fontSize=9f,bool isBold=false,
			HorizontalAlignment textAlign=HorizontalAlignment.Left)
		{
			return new SheetField {
				FieldType=SheetFieldType.StaticText,
				FieldName="",
				FieldValue=text,
				FontName=fontName,
				FontSize=fontSize,
				FontIsBold=isBold,
				XPos=xPos,
				YPos=yPos,
				Width=420,
				Height=40,
				TextAlign=textAlign,
				ItemColor=Color.Black,
				RadioButtonValue="",
				RadioButtonGroup="",
				ReportableName="",
				UiLabelMobile="",
				UiLabelMobileRadioButton="",
				GrowthBehavior=GrowthBehaviorEnum.None,
			};
		}

		///<summary>A ProcsWithFee grid field (the procedures of a referral letter), with the sheet's default font or a font of its own.</summary>
		private static SheetField NewGridField(string fontName) {
			return new SheetField {
				FieldType=SheetFieldType.Grid,
				FieldName="ProcsWithFee",
				FieldValue="",
				FontName=fontName,
				FontSize=fontName=="" ? 0 : 9f,
				XPos=60,
				YPos=120,
				Width=640,
				Height=300,
				ItemColor=Color.Black,
				RadioButtonValue="",
				RadioButtonGroup="",
				ReportableName="",
				UiLabelMobile="",
				UiLabelMobileRadioButton="",
				GrowthBehavior=GrowthBehaviorEnum.None,
			};
		}

		///<summary>The rows of a ProcsWithFee grid: 25 synthetic procedures, some with a description that wraps.</summary>
		private static DataTable NewProcTable() {
			DataTable table=new DataTable();
			foreach(string column in new[] { "Procedure Code","Description","ToothNum","Surface","Fee" }) {
				table.Columns.Add(column);
			}
			for(int i=0;i<25;i++) {
				table.Rows.Add("D"+(2140+i),i%4==0 ? "Synthetic restoration with a description long enough to wrap in its column, line "+i : "Synthetic service "+i,
					(3+i%28).ToString(),i%3==0 ? "MOD" : "",(95.5+i*10).ToString("F2"));
			}
			return table;
		}

		public static object Invoke(Type type,object instance,string methodName,params object[] arrayArgs) {
			MethodInfo methodInfo=type.GetMethod(methodName,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic);
			if(methodInfo==null) {
				throw new MissingMethodException(type.Name,methodName);
			}
			try {
				return methodInfo.Invoke(instance,arrayArgs);
			}
			catch(TargetInvocationException ex) {
				ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
				return null;//Not reached.
			}
		}
		#endregion Helpers
	}

	///<summary>A FormODBase built off screen for its LayoutManager (96 dpi, zoom 100%), as the program's windows have one. Never shown.</summary>
	public class HostFormOD:FormODBase {
		public HostFormOD() : this(null) {
		}

		///<summary>With control on the window before its LayoutManager starts, as a designer control is, and moved into the client panel as
		///FormODBase's Load moves a window's controls (LayoutManagerForms.SetPanelClient), so the LayoutManager can move it as it moves the
		///program's controls.</summary>
		public HostFormOD(Control control) {
			Name="HostFormOD";
			ClientSize=new Size(700,760);
			if(control!=null) {
				Controls.Add(control);
			}
			InitializeLayoutManager();
			if(control!=null) {
				LayoutManager.SetPanelClient(this);
			}
		}

		public LayoutManagerForms GetLayoutManager() {
			return LayoutManager;
		}
	}

	///<summary>Synthetic rows for the document tests.</summary>
	public static class SyntheticRows {
		///<summary>A patient with an insurance plan and a waiting claim of two completed procedures.</summary>
		public static void CreateClaim(out long claimNum,out long patNum) {
			string suffix=Guid.NewGuid().ToString("N").Substring(0,6);
			Provider provider=new Provider { Abbr="PG"+suffix,FName="Alex",LName="Synthetic",NationalProvID="1234567893",SigOnFile=true };
			OpenPmsDentalBusiness.Crud.ProviderCrud.Insert(provider);
			Patient patient=new Patient { LName="Printguard"+suffix,FName="Claim",Gender=PatientGender.Female,Birthdate=new DateTime(1985,5,4),
				Address="1 Synthetic Street",City="Example City",State="CA",Zip="95901",PatStatus=PatientStatus.Patient,PriProv=provider.ProvNum,ChartNumber="" };
			OpenPmsDentalBusiness.Crud.PatientCrud.Insert(patient);
			patient.Guarantor=patient.PatNum;
			OpenPmsDentalBusiness.Crud.PatientCrud.Update(patient);
			Carrier carrier=new Carrier { CarrierName="Synthetic Dental Carrier "+suffix,Address="2 Example Road",City="Example City",State="CA",Zip="95902" };
			OpenPmsDentalBusiness.Crud.CarrierCrud.Insert(carrier);
			InsPlan insPlan=new InsPlan { CarrierNum=carrier.CarrierNum,GroupName="Synthetic group",GroupNum="G-1001",PlanType="" };
			OpenPmsDentalBusiness.Crud.InsPlanCrud.Insert(insPlan);
			InsSub insSub=new InsSub { PlanNum=insPlan.PlanNum,Subscriber=patient.PatNum,SubscriberID="SYN"+suffix,ReleaseInfo=true,AssignBen=true };
			OpenPmsDentalBusiness.Crud.InsSubCrud.Insert(insSub);
			OpenPmsDentalBusiness.Crud.PatPlanCrud.Insert(new PatPlan { PatNum=patient.PatNum,InsSubNum=insSub.InsSubNum,Ordinal=1,Relationship=Relat.Self });
			Claim claim=new Claim { PatNum=patient.PatNum,PlanNum=insPlan.PlanNum,InsSubNum=insSub.InsSubNum,ClaimType="P",ClaimStatus="W",
				DateService=new DateTime(2026,9,2),ProvTreat=provider.ProvNum,ProvBill=provider.ProvNum,PatRelat=Relat.Self,PlaceService=PlaceOfService.Office };
			OpenPmsDentalBusiness.Crud.ClaimCrud.Insert(claim);
			double claimFee=0;
			for(int n=1;n<=2;n++) {
				ProcedureCode procedureCode=new ProcedureCode { ProcCode="Z"+suffix.Substring(0,3).ToUpperInvariant()+n.ToString("00"),Descript="Synthetic service "+n,
					AbbrDesc="Syn"+n,TreatArea=TreatmentArea.Tooth };
				OpenPmsDentalBusiness.Crud.ProcedureCodeCrud.Insert(procedureCode);
				Procedure procedure=new Procedure { PatNum=patient.PatNum,CodeNum=procedureCode.CodeNum,ProcDate=new DateTime(2026,9,1+n),ProcStatus=ProcStat.C,
					ProcFee=100+n,ProvNum=provider.ProvNum,PlaceService=PlaceOfService.Office,ToothNum=(n+10).ToString() };
				OpenPmsDentalBusiness.Crud.ProcedureCrud.Insert(procedure);
				ClaimProc claimProc=new ClaimProc { ProcNum=procedure.ProcNum,ClaimNum=claim.ClaimNum,PatNum=patient.PatNum,PlanNum=insPlan.PlanNum,
					InsSubNum=insSub.InsSubNum,ProvNum=provider.ProvNum,FeeBilled=procedure.ProcFee,CodeSent=procedureCode.ProcCode,ProcDate=procedure.ProcDate,
					Status=ClaimProcStatus.NotReceived,LineNumber=(byte)n };
				OpenPmsDentalBusiness.Crud.ClaimProcCrud.Insert(claimProc);
				claimFee+=procedure.ProcFee;
			}
			claim.ClaimFee=claimFee;
			OpenPmsDentalBusiness.Crud.ClaimCrud.Update(claim);
			Cache.Refresh(InvalidType.Prefs,InvalidType.Providers,InvalidType.Defs,InvalidType.ProcCodes,InvalidType.Carriers,InvalidType.ClaimForms);
			claimNum=claim.ClaimNum;
			patNum=patient.PatNum;
		}

		///<summary>A patient with one perio exam: probing, bleeding, gingival margin and mobility on a few teeth.</summary>
		public static long CreatePerioExam() {
			Patient patient=new Patient { LName="Printguard",FName="Perio",Gender=PatientGender.Male,Birthdate=new DateTime(1979,3,2),
				PatStatus=PatientStatus.Patient,ChartNumber="" };
			OpenPmsDentalBusiness.Crud.PatientCrud.Insert(patient);
			patient.Guarantor=patient.PatNum;
			OpenPmsDentalBusiness.Crud.PatientCrud.Update(patient);
			long perioExamNum=PerioExams.Insert(new PerioExam { PatNum=patient.PatNum,ExamDate=new DateTime(2026,1,5),DateTMeasureEdit=new DateTime(2026,1,5,8,30,0) });
			Action<PerioSequenceType,int,int,int,int,int,int,int,int> actionInsert=(sequenceType,tooth,toothValue,mb,b,db,ml,l,dl) =>
				OpenPmsDentalBusiness.Crud.PerioMeasureCrud.Insert(new PerioMeasure { PerioExamNum=perioExamNum,SequenceType=sequenceType,IntTooth=tooth,
					ToothValue=toothValue,MBvalue=mb,Bvalue=b,DBvalue=db,MLvalue=ml,Lvalue=l,DLvalue=dl });
			actionInsert(PerioSequenceType.Probing,3,-1,3,5,4,2,3,6);
			actionInsert(PerioSequenceType.Probing,14,-1,2,3,2,4,4,3);
			actionInsert(PerioSequenceType.Probing,19,-1,2,2,3,4,5,3);
			actionInsert(PerioSequenceType.Probing,30,-1,5,6,7,3,2,2);
			actionInsert(PerioSequenceType.GingMargin,3,-1,1,2,1,-1,-1,-1);
			actionInsert(PerioSequenceType.BleedSupPlaqCalc,3,-1,1,0,3,0,4,1);//bleeding, suppuration, plaque
			actionInsert(PerioSequenceType.Mobility,19,2,-1,-1,-1,-1,-1,-1);
			return patient.PatNum;
		}
	}
}
