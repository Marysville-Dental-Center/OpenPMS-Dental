// The mocks of PRIMARY-EOB (docs/specs/primary-eob-attach.md, section 1) for the owner's review before the build: Edit Claim's Attachments tab on
// its NEA/Manual page for a secondary claim through the OpenPMS API, as it is and with the Primary EOB button this test puts left of Add, Perio
// and Export; and Attach Images as it is and with a bulk check's EOB folder above the patient's X-rays (three PDF pages drawn as synthetic EOB
// pages and a TIFF that cannot be sent), page 2 selected and shown large. At 100% and 150%. FormClaimEdit and FormImageSelectClaimAttach are
// not changed: Edit Claim is built as the galleries build it (WindowBuilder, no Load), Attach Images without its Load (which reads the
// patient's pictures from the database), its picker given the folders the build will give it. The new parts are outlined in orange and
// explained in a band marked "MOCK: NOT BUILT". No database; nothing is shown. Opt-in: OPMS_PRIMARYEOB_MOCKS names the folder.
// Fictional values only (patient Sam Rivera, payer Example Dental Plan).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class PrimaryEobMocks {
		private const string VARIABLE_FOLDER="OPMS_PRIMARYEOB_MOCKS";
		private const string WINDOW_CLAIM="OpenPmsDental.FormClaimEdit";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private const long CLAIM_NUM_EXAMPLE=1234;
		///<summary>The button at 96 dpi: on the row of Add (234,57), Perio and Export, their height and 6 px gap, left of Add; as wide as its text
		///and the neighbours' padding.</summary>
		private static readonly Rectangle _rectangleButton96=new Rectangle(142,57,86,24);
		private const string TEXT_BUTTON="Primary EOB";
		private const string TITLE_EOB="Primary EOB: Example Dental Plan, check 4417, 12/10/2026, $1,284.00";
		private const string TITLE_EOB_BULK="(also pays 3 other patients: pick this patient's pages)";
		private const string TEXT_TIFF="This file cannot be sent as the EOB (.tif)";

		[TestMethod]
		public void Mocks_PrimaryEob_At100And150() {
			string? folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the PRIMARY-EOB mocks.");
			}
			Directory.CreateDirectory(folder);
			List<string> listFailed=new List<string>();
			List<string> listSaved=new List<string>();
			bool isUnitTestBefore=ODBuild.IsUnitTest;
			CultureInfo cultureInfo=(CultureInfo)new CultureInfo("en-US",false).Clone();
			cultureInfo.DateTimeFormat.ShortDatePattern="MM/dd/yyyy";
			CultureInfo? cultureInfoDefaultBefore=CultureInfo.DefaultThreadCurrentCulture;
			CultureInfo.DefaultThreadCurrentCulture=cultureInfo;
			try {
				StaRunner.Run(() => {
					ODBuild.IsUnitTest=true;
					Thread.CurrentThread.CurrentCulture=cultureInfo;
					Thread.CurrentThread.CurrentUICulture=cultureInfo;
					NoDatabaseGuard.Install();
					FitGallery.SetGalleryFont("program");
					ScanType scanTypeClaim=WindowBuilder.GetScanTypes().First(x => x.WindowKey==WINDOW_CLAIM);
					try {
						DesignSheetWindows.IsGridPaintedAtDpi=true;
						DesignSheetWindows.IsTabControlPaintedAtDpi=true;
						foreach(float scale in new[] { 1f,1.5f }) {
							DesignSheetWindows.PaintDpiScale=scale;
							string suffix=scale==1f ? "" : "-150";
							DocScreenshots.Save(folder,"primaryeob-claim-before"+suffix,listSaved,listFailed,() => DrawClaim(scanTypeClaim,scale,isAfter:false));
							DocScreenshots.Save(folder,"primaryeob-claim-after"+suffix,listSaved,listFailed,() => DrawClaim(scanTypeClaim,scale,isAfter:true));
							DocScreenshots.Save(folder,"primaryeob-pick-before"+suffix,listSaved,listFailed,() => DrawPick(scale,isAfter:false));
							DocScreenshots.Save(folder,"primaryeob-pick"+suffix,listSaved,listFailed,() => DrawPick(scale,isAfter:true));
						}
					}
					finally {
						DesignSheetWindows.IsGridPaintedAtDpi=false;
						DesignSheetWindows.IsTabControlPaintedAtDpi=false;
						DesignSheetWindows.PaintDpiScale=1f;
					}
				},TimeSpan.FromMinutes(10));
			}
			finally {
				ODBuild.IsUnitTest=isUnitTestBefore;
				CultureInfo.DefaultThreadCurrentCulture=cultureInfoDefaultBefore;
			}
			File.WriteAllLines(Path.Combine(folder,"primaryeob-mocks-failed.txt"),listFailed);
			Assert.AreEqual(0,listFailed.Count,string.Join("; ",listFailed));
			Assert.AreEqual(8,listSaved.Count);
		}

		#region Edit Claim
		///<summary>Edit Claim's Attachments tab on its NEA/Manual page as the CH-ATTACH gallery draws it for the OpenPMS API (two images attached,
		///two radiographs, Edit Claim's own Attach_ShowOpenPmsApi), cropped to the window's lower tabs; after: with the Primary EOB button.</summary>
		private static Bitmap DrawClaim(ScanType scanType,float scale,bool isAfter) {
			using BuiltWindow builtWindow=WindowBuilder.Build(scanType);
			Control root=builtWindow.Root;
			Form form=root as Form ?? root.FindForm() ?? throw new InvalidOperationException(WINDOW_CLAIM+" has no form.");
			Control groupAttachedImages=(Control)Get(form,"groupAttachedImages");
			OpenPmsDental.UI.Button? buttonEob=null;
			if(isAfter) {
				//added at 96 dpi, before the window is laid out at the scale, so the layout manager scales it as the designer's buttons
				buttonEob=new OpenPmsDental.UI.Button { Name="butAttachPrimaryEob",Text=TEXT_BUTTON,Bounds=_rectangleButton96,
					Anchor=AnchorStyles.Top|AnchorStyles.Right };
				builtWindow.LayoutManager.Add(buttonEob,groupAttachedImages);
			}
			if(scale!=1f) {
				builtWindow.LayOutAt(scale);
			}
			FitGallery.SettleAfterHandles(builtWindow);
			FitGallery.FillSampleState(root,WINDOW_CLAIM,"attach");//the Attachments tab and its NEA/Manual page
			if(scale!=1f) {
				GridStyleGallery.ScaleFontsAsWindowsDoes(root,scale);
			}
			DesignSheetWindows.CreateHandles(root);
			OpenPmsDental.UI.ListBox listAttachments=(OpenPmsDental.UI.ListBox)Get(form,"listAttachments");
			listAttachments.Items.Clear();
			listAttachments.Items.Add("bitewing-right.jpg");
			listAttachments.Items.Add("periapical-30.png");
			((Control)Get(form,"textRadiographs")).Text="2";
			MethodInfo methodInfo=form.GetType().GetMethod("Attach_ShowOpenPmsApi",FLAGS) ?? throw new MissingMethodException(form.GetType().Name,"Attach_ShowOpenPmsApi");
			methodInfo.Invoke(form,new object[] { CLAIM_NUM_EXAMPLE,false });
			DocScreenshots.Settle();
			Control tabControlMain=(Control)Get(form,"tabControlMain");
			Rectangle rectangle=GetBoundsIn(tabControlMain,root);
			rectangle.Intersect(new Rectangle(Point.Empty,root.Size));
			Bitmap bitmapWindow=DesignSheetWindows.Capture(root,rectangle);
			if(buttonEob==null) {
				return bitmapWindow;
			}
			using(bitmapWindow) {
				Control butAttachAdd=(Control)Get(form,"butAttachAdd");
				Rectangle rectangleButton=GetBoundsIn(buttonEob,root);
				Rectangle rectangleAdd=GetBoundsIn(butAttachAdd,root);
				Assert.AreEqual(rectangleAdd.Top,rectangleButton.Top,"the button on Add's row");
				Assert.AreEqual(rectangleAdd.Height,rectangleButton.Height,"the button as high as Add");
				Assert.IsTrue(rectangleButton.Right<rectangleAdd.Left,"the button left of Add");
				Assert.IsTrue(rectangleButton.Left>GetBoundsIn(groupAttachedImages,root).Left,"the button inside the group");
				int widthText=TextRenderer.MeasureText(TEXT_BUTTON,buttonEob.Font).Width;
				Assert.IsTrue(widthText+(int)Math.Round(8*scale)<=buttonEob.Width,"the text fits the button: "+widthText+" in "+buttonEob.Width);
				rectangleButton.Offset(-rectangle.X,-rectangle.Y);
				return AlertOpenMocks.DrawWithBand(bitmapWindow,new List<Rectangle> { rectangleButton },scale,new[] {
					"1  Primary EOB, left of Add, Perio and Export: only for a secondary claim whose clearinghouse is the OpenPMS API.",
					"   It opens Attach Images at the primary's EOB folder. With no EOB scanned it says: \"The primary claim has no insurance payment",
					"   with an EOB scanned. Scan it in the payment's EOB window (Batch Insurance, EOB), or let the OpenPMS API find the primary's ERA.\"" });
			}
		}
		#endregion Edit Claim

		#region Attach Images
		///<summary>Attach Images for the patient: the FMXs folder with four films; after: the bulk check's EOB folder above it, page 2 selected and
		///shown in the preview. The window's Load (the patient's pictures from the database) is not run; the picker is set up as Load sets it.</summary>
		private static Bitmap DrawPick(float scale,bool isAfter) {
			List<Bitmap> listBitmapsPreview=new List<Bitmap>();
			Rectangle rectangleHeader=Rectangle.Empty;
			Rectangle rectangleTiff=Rectangle.Empty;
			Rectangle rectanglePreview=Rectangle.Empty;
			Font? fontHeaderBold=null;
			Font? fontHeader=null;
			try {
				using FormImageSelectClaimAttach form=new FormImageSelectClaimAttach();
				MethodInfo methodInfoLoad=typeof(FormImageSelectClaimAttach).GetMethod("FormImageSelect_Load",FLAGS)
					?? throw new MissingMethodException(nameof(FormImageSelectClaimAttach),"FormImageSelect_Load");
				form.Load-=(EventHandler)Delegate.CreateDelegate(typeof(EventHandler),form,methodInfoLoad);
				using Bitmap bitmapWindow=FB3Gallery.DrawDialogAt(form,scale,formShown => {
					LayoutManagerForms layoutManager=formShown.GetLayoutManager();
					ThumbnailPicker picker=(ThumbnailPicker)Get(formShown,"thumbnailPicker");
					PictureBox pictureBox=(PictureBox)Get(formShown,"pictureBoxPreview");
					picker.FuncScale=x => layoutManager.Scale(x);
					picker.FuncScaleF=x => layoutManager.ScaleF(x);
					pictureBox.BackColor=UiTheme.SurfaceSubtle;
					int sizePicture=picker.SizePicture;
					List<ThumbnailPicker.Group> listGroups=new List<ThumbnailPicker.Group>();
					ThumbnailPicker.Group? groupEob=null;
					if(isAfter) {
						//The header holds one line: a header with no tiles makes the room of a second line, painted over below with the two lines.
						listGroups.Add(new ThumbnailPicker.Group { Title="" });
						groupEob=new ThumbnailPicker.Group { Title=TITLE_EOB };
						for(int i=1;i<=3;i++) {
							groupEob.ListTiles.Add(new ThumbnailPicker.Tile { Line1="Page "+i.ToString(CultureInfo.InvariantCulture)+" of 3" });
						}
						groupEob.ListTiles.Add(new ThumbnailPicker.Tile());//the TIFF: no picture, its line empty
						listGroups.Add(groupEob);
					}
					ThumbnailPicker.Group groupFmx=new ThumbnailPicker.Group { Title="FMXs" };
					string[,] arrayFilms={ { "11/18/2026","3" },{ "11/18/2026","14-15" },{ "06/02/2026","30" },{ "06/10/2025","Periapical, lower front" } };
					for(int i=0;i<arrayFilms.GetLength(0);i++) {
						groupFmx.ListTiles.Add(new ThumbnailPicker.Tile { Line1=arrayFilms[i,0],Line2=arrayFilms[i,1] });
					}
					listGroups.Add(groupFmx);
					picker.SetGroups(listGroups);
					Color colorBack=UiTheme.SurfaceSubtle;
					for(int i=0;i<groupFmx.ListTiles.Count;i++) {
						using Bitmap bitmapFilm=FB4cGallery.DrawFilm(i+1,true);
						picker.SetBitmap(groupFmx.ListTiles[i],FitInSquare(bitmapFilm,sizePicture,colorBack),"");
					}
					if(groupEob!=null) {
						for(int i=0;i<3;i++) {
							using Bitmap bitmapPage=DrawEobPage(i+1);
							picker.SetBitmap(groupEob.ListTiles[i],FitInSquare(bitmapPage,sizePicture,colorBack),"");
						}
						picker.SetBitmap(groupEob.ListTiles[3],null,TEXT_TIFF);
						picker.Select(groupEob.ListTiles[1],isControl:false,isShift:false);
						Bitmap bitmapPreview=DrawEobPage(2);
						listBitmapsPreview.Add(bitmapPreview);
						pictureBox.Image=bitmapPreview;
					}
					else {
						picker.Select(groupFmx.ListTiles[0],isControl:false,isShift:false);
						Bitmap bitmapPreview=FB4cGallery.DrawFilm(1,true);
						listBitmapsPreview.Add(bitmapPreview);
						pictureBox.Image=bitmapPreview;//the film as the preview shows it
					}
					DocScreenshots.Settle();
					Control root=formShown.PanelClient??(Control)formShown;
					Rectangle rectanglePicker=GetBoundsIn(picker,root);
					Assert.IsTrue(picker.AutoScrollMinSize.Height<=picker.ClientSize.Height,"the folders fit the picker with no scrolling");
					if(groupEob==null) {
						return;
					}
					//The header's room: from the empty header's top to the EOB folder's header's bottom (ThumbnailPicker.GetLayout's sizes).
					int pad=picker.FuncScale(ThumbnailPicker.PAD_AREA_96);
					int heightHeader=picker.FuncScale(ThumbnailPicker.HEIGHT_HEADER_96);
					int gap=picker.FuncScale(ThumbnailPicker.GAP_TILE_96);
					rectangleHeader=new Rectangle(rectanglePicker.X+pad,rectanglePicker.Y+pad,Math.Max(0,picker.ClientSize.Width-2*pad),2*heightHeader+gap);
					fontHeaderBold=MakePickerFont(picker,true);
					fontHeader=MakePickerFont(picker,false);
					//The TIFF's tile: the fourth of the first row of tiles under the header.
					Rectangle rectangleFirstTile=GetTileBounds(picker,groupEob.ListTiles[0]);
					Rectangle rectangleTiffTile=GetTileBounds(picker,groupEob.ListTiles[3]);
					rectangleTiffTile.Offset(rectanglePicker.Location);
					rectangleTiff=rectangleTiffTile;
					Assert.AreEqual(rectangleHeader.Bottom+gap,rectangleFirstTile.Y+rectanglePicker.Y,"the tiles under the header's room");
					//The page as the preview shows it (zoomed into the box, centred), so its number stays off the buttons beside the box.
					Rectangle rectangleBox=GetBoundsIn(pictureBox,root);
					Size sizeImage=pictureBox.Image!.Size;
					float zoom=Math.Min((float)pictureBox.ClientSize.Width/sizeImage.Width,(float)pictureBox.ClientSize.Height/sizeImage.Height);
					int widthPage=(int)(sizeImage.Width*zoom);
					int heightPage=(int)(sizeImage.Height*zoom);
					int insetPage=(int)Math.Round(10*scale);
					rectanglePreview=new Rectangle(rectangleBox.X+(rectangleBox.Width-widthPage)/2+insetPage,rectangleBox.Y+(rectangleBox.Height-heightPage)/2+insetPage,
						widthPage-2*insetPage,heightPage-2*insetPage);
				});
				if(!isAfter) {
					return new Bitmap(bitmapWindow);
				}
				//GDI text on an opaque 24-bit picture of the header (GDI's text on the window's 32-bit picture smears), then copied in.
				using(Bitmap bitmapHeader=new Bitmap(rectangleHeader.Width,rectangleHeader.Height,System.Drawing.Imaging.PixelFormat.Format24bppRgb)) {
					using(Graphics g=Graphics.FromImage(bitmapHeader)) {
						PaintHeader(g,new Rectangle(Point.Empty,rectangleHeader.Size),fontHeaderBold!,fontHeader!,scale);
					}
					using Graphics graphicsWindow=Graphics.FromImage(bitmapWindow);
					graphicsWindow.DrawImageUnscaled(bitmapHeader,rectangleHeader.Location);
				}
				return AlertOpenMocks.DrawWithBand(bitmapWindow,new List<Rectangle> { rectangleHeader,rectangleTiff,rectanglePreview },scale,new[] {
					"1  The primary claim's insurance payment with EOB scans is the first folder; Attach Images opens on it. Its title does not fit on one",
					"   line with the bulk check's words, so they go on a second line of the folder's header (the picker's headers hold one line today).",
					"2  The PDF's pages are one tile each, drawn by PDFium, \"Page n of 3\". A TIFF is one tile that cannot be picked.",
					"3  The preview shows the page large: page 2 is this patient's (Sam Rivera); pages 1 and 3 show the check's other patients.",
					"   Attach (unchanged) makes the picked pages of a payment one attachment: one page picture as it is, else one PDF, shown as",
					"   PrimaryEOB_2026-12-10_1p.pdf, the EoB box ticked. Pages of two payments make two attachments." });
			}
			finally {
				foreach(Bitmap bitmap in listBitmapsPreview) {
					bitmap.Dispose();
				}
				fontHeaderBold?.Dispose();
				fontHeader?.Dispose();
			}
		}

		///<summary>The EOB folder's header as the build draws it: the payment on the first line, bold, with the tile count as the picker writes it;
		///the bulk check's words on the second.</summary>
		private static void PaintHeader(Graphics g,Rectangle rectangleHeader,Font fontBold,Font font,float scale) {
			using(SolidBrush solidBrush=new SolidBrush(UiTheme.SurfaceSubtle)) {
				g.FillRectangle(solidBrush,rectangleHeader);
			}
			int padText=(int)Math.Round(ThumbnailPicker.PAD_TILE_96*scale);
			Rectangle rectangleText=Rectangle.Inflate(rectangleHeader,-padText,0);
			string line1=TITLE_EOB+"  (4)";
			int heightLine1=TextRenderer.MeasureText(g,line1,fontBold).Height;
			int heightLine2=TextRenderer.MeasureText(g,TITLE_EOB_BULK,font).Height;
			Assert.IsTrue(TextRenderer.MeasureText(g,line1,fontBold).Width<=rectangleText.Width,"the payment's line fits the header");
			Assert.IsTrue(TextRenderer.MeasureText(g,TITLE_EOB_BULK,font).Width<=rectangleText.Width,"the bulk check's line fits the header");
			Assert.IsTrue(TextRenderer.MeasureText(g,TITLE_EOB+"  "+TITLE_EOB_BULK+"  (4)",fontBold).Width>rectangleText.Width,
				"the design's one-line title does not fit (else the second line is not needed)");
			int y=rectangleHeader.Y+(rectangleHeader.Height-heightLine1-heightLine2)/2;
			//GDI+ text with grey anti-aliasing: GDI's text on a picture is drawn without smoothing.
			g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
			using SolidBrush brushText=new SolidBrush(UiTheme.Text);
			g.DrawString(line1,fontBold,brushText,rectangleText.X,y);
			g.DrawString(TITLE_EOB_BULK,font,brushText,rectangleText.X,y+heightLine1);
		}

		///<summary>The picker's own font (ThumbnailPicker.MakeFont): the grid token's size in pixels at 96 dpi, scaled.</summary>
		private static Font MakePickerFont(ThumbnailPicker picker,bool isBold) {
			Font fontToken=isBold ? UiTheme.FontGridBold : UiTheme.FontGrid;
			return new Font(fontToken.FontFamily,picker.FuncScaleF(fontToken.SizeInPoints*96f/72f),fontToken.Style,GraphicsUnit.Pixel);
		}

		///<summary>A tile's bounds in the picker's client area (its layout is private: read through the tile at each point is too slow, so from
		///the picker's own Layout field).</summary>
		private static Rectangle GetTileBounds(ThumbnailPicker picker,ThumbnailPicker.Tile tile) {
			ThumbnailPicker.Layout layout=(ThumbnailPicker.Layout)(typeof(ThumbnailPicker).GetField("_layout",FLAGS)!.GetValue(picker)!);
			int idx=picker.ListTiles.ToList().IndexOf(tile);
			return layout.ListTiles[idx];
		}

		private static Bitmap FitInSquare(Image image,int size,Color colorBack) {
			MethodInfo methodInfo=typeof(FormImageSelectClaimAttach).GetMethod("FitInSquare",BindingFlags.Static|BindingFlags.NonPublic)
				?? throw new MissingMethodException(nameof(FormImageSelectClaimAttach),"FitInSquare");
			return (Bitmap)methodInfo.Invoke(null,new object[] { image,size,colorBack })!;
		}
		#endregion Attach Images

		#region Synthetic EOB pages
		///<summary>The patients of each page of the fictional bulk check: name, claim, date of service, and each service's code, words and paid.</summary>
		private static readonly (string Patient,string Claim,string Date,(string Code,string Service,string Paid)[] Lines)[][] _arrayPages={
			new[] {
				("Jordan Lee","EX-26-31001","11/12/2026",new[] { ("D0120","Exam, periodic","52.00"),("D1110","Cleaning, adult","96.00"),("D0274","X-rays, four bitewings","64.00") }),
				("Alex Morgan","EX-26-31002","11/13/2026",new[] { ("D0150","Exam, new patient","78.00"),("D0210","X-rays, full mouth","68.00") }),
			},
			new[] {
				("Sam Rivera","EX-26-31003","11/18/2026",new[] { ("D2740","Crown, porcelain, #3","490.00"),("D0220","X-ray, single tooth","26.00"),("D0274","X-rays, four bitewings","32.00") }),
			},
			new[] {
				("Casey Nguyen","EX-26-31004","11/20/2026",new[] { ("D2393","Filling, 3 surfaces, #30","172.00"),("D2391","Filling, 1 surface, #19","120.00"),
					("D0220","X-ray, single tooth","26.00"),("D0120","Exam, periodic","60.00") }),
			},
		};

		///<summary>A letter page of the fictional bulk check's EOB, as a scanner makes it: white, the payer's header, the payment, then each patient
		///with the services paid; the last page has the check's total.</summary>
		private static Bitmap DrawEobPage(int page) {
			const int width=850;
			const int height=1100;
			Bitmap bitmap=new Bitmap(width,height);
			using Graphics g=Graphics.FromImage(bitmap);
			g.Clear(Color.White);
			g.SmoothingMode=SmoothingMode.AntiAlias;
			g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
			using Font fontPayer=new Font("Segoe UI",44f,FontStyle.Bold,GraphicsUnit.Pixel);
			using Font fontTitle=new Font("Segoe UI",30f,GraphicsUnit.Pixel);
			using Font fontPatient=new Font("Segoe UI",36f,FontStyle.Bold,GraphicsUnit.Pixel);
			using Font fontText=new Font("Segoe UI",24f,GraphicsUnit.Pixel);
			using Font fontTextBold=new Font("Segoe UI",24f,FontStyle.Bold,GraphicsUnit.Pixel);
			using SolidBrush brushInk=new SolidBrush(Color.FromArgb(30,30,30));
			using SolidBrush brushGrey=new SolidBrush(Color.FromArgb(95,95,95));
			using SolidBrush brushBand=new SolidBrush(Color.FromArgb(226,232,240));
			using SolidBrush brushLogo=new SolidBrush(Color.FromArgb(40,90,150));
			using Pen penRule=new Pen(Color.FromArgb(150,150,150),2f);
			using StringFormat stringFormatRight=new StringFormat { Alignment=StringAlignment.Far };
			int left=60;
			int right=width-60;
			g.FillEllipse(brushLogo,left,52,64,64);
			g.DrawString("Example Dental Plan",fontPayer,brushInk,left+80,48);
			g.DrawString("Explanation of Benefits",fontTitle,brushGrey,left+82,104);
			g.DrawString("Page "+page.ToString(CultureInfo.InvariantCulture)+" of 3",fontText,brushGrey,new RectangleF(left,60,right-left,30),stringFormatRight);
			g.DrawString("Payment: check 4417, 12/10/2026, $1,284.00 for 4 patients",fontText,brushInk,left,156);
			int y=204;
			g.DrawLine(penRule,left,y,right,y);
			y+=24;
			foreach((string Patient,string Claim,string Date,(string Code,string Service,string Paid)[] Lines) patient in _arrayPages[page-1]) {
				g.FillRectangle(brushBand,left,y,right-left,58);
				g.DrawString("Patient: "+patient.Patient,fontPatient,brushInk,left+12,y+6);
				y+=72;
				g.DrawString("Claim "+patient.Claim+"   Date of service "+patient.Date,fontText,brushGrey,left+12,y);
				y+=40;
				g.DrawString("Code",fontTextBold,brushInk,left+12,y);
				g.DrawString("Service",fontTextBold,brushInk,left+130,y);
				g.DrawString("Paid",fontTextBold,brushInk,new RectangleF(left,y,right-left-12,30),stringFormatRight);
				y+=36;
				decimal total=0;
				foreach((string Code,string Service,string Paid) line in patient.Lines) {
					g.DrawString(line.Code,fontText,brushInk,left+12,y);
					g.DrawString(line.Service,fontText,brushInk,left+130,y);
					g.DrawString(line.Paid,fontText,brushInk,new RectangleF(left,y,right-left-12,30),stringFormatRight);
					total+=decimal.Parse(line.Paid,CultureInfo.InvariantCulture);
					y+=34;
				}
				g.DrawLine(penRule,left+12,y+4,right-12,y+4);
				y+=12;
				g.DrawString("Paid for "+patient.Patient,fontTextBold,brushInk,left+130,y);
				g.DrawString(total.ToString("0.00",CultureInfo.InvariantCulture),fontTextBold,brushInk,new RectangleF(left,y,right-left-12,30),stringFormatRight);
				y+=64;
			}
			if(page==3) {
				g.DrawLine(penRule,left,y,right,y);
				y+=16;
				g.DrawString("Check total, 4 patients",fontPatient,brushInk,left+12,y);
				g.DrawString("$1,284.00",fontPatient,brushInk,new RectangleF(left,y,right-left-12,48),stringFormatRight);
			}
			g.DrawString("Example Dental Plan, PO Box 0100. Questions: 555-0142.",fontText,brushGrey,left,height-80);
			return bitmap;
		}
		#endregion Synthetic EOB pages

		private static Rectangle GetBoundsIn(Control control,Control ancestor) {
			Rectangle rectangle=control.Bounds;
			for(Control? parent=control.Parent;parent!=null && parent!=ancestor;parent=parent.Parent) {
				rectangle.Offset(parent.Left,parent.Top);
			}
			return rectangle;
		}

		private static object Get(Form form,string name) {
			return form.GetType().GetField(name,FLAGS)?.GetValue(form) ?? throw new MissingFieldException(form.GetType().Name,name);
		}
	}
}
