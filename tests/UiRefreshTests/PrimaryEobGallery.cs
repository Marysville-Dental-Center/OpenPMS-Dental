// The gallery of PRIMARY-EOB (docs/specs/primary-eob-attach.md, section 4; the mocks in docs/specs/primary-eob-mocks): the built windows at 100% and
// 150%. Edit Claim's Attachments tab on its NEA/Manual page for a claim through the OpenPMS API, before (a primary claim: the button hidden, the tab
// as it was) and after (a secondary claim: Edit Claim's own Attach_ShowPrimaryEob shows Primary EOB left of Add, Perio and Export); Attach Images
// before (the patient's FMXs only, as for every other claim) and after: a bulk check's EOB folder built by the program's own code
// (PrimaryEobTiles.LoadScan and BuildGroups) from a three-page PDF made in the test, drawn by PDFium, and a TIFF scan, above the FMXs, page 2
// selected and its preview drawn by PDFium (PrimaryEobTiles.DrawPreview). The windows are built as the galleries build them: Edit Claim with
// WindowBuilder (no Load), Attach Images without its Load (which reads the patient's pictures and the payments from the database). The test checks
// that the button sits on Add's row and fits its text, that the folder's two header lines fit the picker uncut, and that nothing scrolls. No
// database; nothing is shown. Opt-in: OPMS_PRIMARYEOB_GALLERY names the folder (before\ and after\ under it). Fictional values only (patient
// Sam Rivera, payer Example Dental Plan).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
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
using OpenPmsDentalBusiness.Eclaims;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class PrimaryEobGallery {
		private const string VARIABLE_FOLDER="OPMS_PRIMARYEOB_GALLERY";
		private const string WINDOW_CLAIM="OpenPmsDental.FormClaimEdit";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private const long CLAIM_NUM_EXAMPLE=1234;

		[TestMethod]
		public void Gallery_PrimaryEob_BeforeAndAfter_At100And150() {
			string? folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the PRIMARY-EOB gallery.");
			}
			string folderBefore=Path.Combine(folder,"before");
			string folderAfter=Path.Combine(folder,"after");
			Directory.CreateDirectory(folderBefore);
			Directory.CreateDirectory(folderAfter);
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
							DocScreenshots.Save(folderBefore,"primaryeob-claim"+suffix,listSaved,listFailed,() => DrawClaim(scanTypeClaim,scale,isAfter:false));
							DocScreenshots.Save(folderAfter,"primaryeob-claim"+suffix,listSaved,listFailed,() => DrawClaim(scanTypeClaim,scale,isAfter:true));
							DocScreenshots.Save(folderBefore,"primaryeob-pick"+suffix,listSaved,listFailed,() => DrawPick(scale,isAfter:false));
							DocScreenshots.Save(folderAfter,"primaryeob-pick"+suffix,listSaved,listFailed,() => DrawPick(scale,isAfter:true));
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
			File.WriteAllLines(Path.Combine(folder,"primaryeob-gallery-failed.txt"),listFailed);
			Assert.AreEqual(0,listFailed.Count,string.Join("; ",listFailed));
			Assert.AreEqual(8,listSaved.Count);
		}

		#region Edit Claim
		///<summary>Edit Claim's Attachments tab on its NEA/Manual page as the CH-ATTACH gallery draws it for the OpenPMS API (two images attached, two
		///radiographs, Edit Claim's own Attach_ShowOpenPmsApi), cropped to the window's lower tabs; after: Attach_ShowPrimaryEob for a secondary.</summary>
		private static Bitmap DrawClaim(ScanType scanType,float scale,bool isAfter) {
			using BuiltWindow builtWindow=WindowBuilder.Build(scanType);
			Control root=builtWindow.Root;
			Form form=root as Form ?? root.FindForm() ?? throw new InvalidOperationException(WINDOW_CLAIM+" has no form.");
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
			Invoke(form,"Attach_ShowOpenPmsApi",CLAIM_NUM_EXAMPLE,false);
			Invoke(form,"Attach_ShowPrimaryEob",isAfter ? "S" : "P");
			DocScreenshots.Settle();
			Control tabControlMain=(Control)Get(form,"tabControlMain");
			Rectangle rectangle=GetBoundsIn(tabControlMain,root);
			rectangle.Intersect(new Rectangle(Point.Empty,root.Size));
			Control buttonEob=(Control)Get(form,"butAttachPrimaryEob");
			Assert.AreEqual(isAfter,IsVisibleSet(buttonEob),"the button only for a secondary");
			if(isAfter) {
				Control butAttachAdd=(Control)Get(form,"butAttachAdd");
				Control groupAttachedImages=(Control)Get(form,"groupAttachedImages");
				Rectangle rectangleButton=GetBoundsIn(buttonEob,root);
				Rectangle rectangleAdd=GetBoundsIn(butAttachAdd,root);
				Assert.AreEqual(rectangleAdd.Top,rectangleButton.Top,"the button on Add's row");
				Assert.AreEqual(rectangleAdd.Height,rectangleButton.Height,"the button as high as Add");
				Assert.IsTrue(rectangleButton.Right<rectangleAdd.Left,"the button left of Add");
				Assert.IsTrue(rectangleButton.Left>GetBoundsIn(groupAttachedImages,root).Left,"the button inside the group");
				int widthText=TextRenderer.MeasureText(buttonEob.Text,buttonEob.Font).Width;
				Assert.IsTrue(widthText+(int)Math.Round(8*scale)<=buttonEob.Width,"the text fits the button: "+widthText+" in "+buttonEob.Width);
				Control labelLine=(Control)Get(form,"labelAttachedImagesWillNotBeSent");
				Assert.IsTrue(GetBoundsIn(labelLine,root).Bottom<=rectangleButton.Top,"the line above the buttons is not covered");
			}
			return DesignSheetWindows.Capture(root,rectangle);
		}
		#endregion Edit Claim

		#region Attach Images
		///<summary>Attach Images for the patient: the FMXs folder with four films; after: the bulk check's EOB folder above it, built by the program's
		///code from a PDF and a TIFF, page 2 selected and shown in the preview. The window's Load (the database) is not run.</summary>
		private static Bitmap DrawPick(float scale,bool isAfter) {
			List<PrimaryEobScan> listScans=new List<PrimaryEobScan>();
			Bitmap? bitmapPreview=null;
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
					Color colorBack=UiTheme.SurfaceSubtle;
					List<ThumbnailPicker.Group> listGroups=new List<ThumbnailPicker.Group>();
					if(isAfter) {
						PrimaryEobPayment payment=new PrimaryEobPayment { CountOtherPatients=3,ClaimPayment=new ClaimPayment { ClaimPaymentNum=500,
							CarrierName="Example Dental Plan",CheckNum="4417",CheckDate=new DateTime(2026,12,10),CheckAmt=1284 } };
						byte[] arrayBytesPdf=MakeEobPdf();
						payment.ListEobAttaches.Add(new EobAttach { EobAttachNum=1,ClaimPaymentNum=500,FileName="20261211_eob.pdf" });
						payment.ListEobAttaches.Add(new EobAttach { EobAttachNum=2,ClaimPaymentNum=500,FileName="20261211_eob.tif" });
						foreach(EobAttach eobAttach in payment.ListEobAttaches) {
							listScans.Add(PrimaryEobTiles.LoadScan(eobAttach,x => (arrayBytesPdf,""),sizePicture,colorBack));
						}
						Assert.IsTrue(listScans[0].IsPickable,"PDFium drew the PDF's pages");
						Assert.AreEqual(3,listScans[0].ListThumbnails.Count);
						listGroups.AddRange(PrimaryEobTiles.BuildGroups(new List<(PrimaryEobPayment payment,List<PrimaryEobScan> listScans)> { (payment,listScans) },
							hasEobAttached:false));
					}
					ThumbnailPicker.Group groupFmx=new ThumbnailPicker.Group { Title="FMXs" };
					string[,] arrayFilms={ { "11/18/2026","3" },{ "11/18/2026","14-15" },{ "06/02/2026","30" },{ "06/10/2025","Periapical, lower front" } };
					for(int i=0;i<arrayFilms.GetLength(0);i++) {
						groupFmx.ListTiles.Add(new ThumbnailPicker.Tile { Line1=arrayFilms[i,0],Line2=arrayFilms[i,1] });
					}
					listGroups.Add(groupFmx);
					picker.SetGroups(listGroups);
					for(int i=0;i<groupFmx.ListTiles.Count;i++) {
						using Bitmap bitmapFilm=FB4cGallery.DrawFilm(i+1,true);
						picker.SetBitmap(groupFmx.ListTiles[i],FitInSquare(bitmapFilm,sizePicture,colorBack),"");
					}
					if(isAfter) {
						ThumbnailPicker.Group groupEob=listGroups[0];
						Assert.IsFalse(groupEob.ListTiles[3].IsPickable,"the TIFF's tile");
						picker.Select(groupEob.ListTiles[1],isControl:false,isShift:false);
						PrimaryEobTag tag=(PrimaryEobTag)groupEob.ListTiles[1].Tag!;
						bitmapPreview=PrimaryEobTiles.DrawPreview(tag,Math.Max(pictureBox.ClientSize.Width,pictureBox.ClientSize.Height));
						Assert.IsNotNull(bitmapPreview,"PDFium drew the preview");
						pictureBox.Image=bitmapPreview;
						CheckHeader(picker,groupEob);
					}
					else {
						picker.Select(groupFmx.ListTiles[0],isControl:false,isShift:false);
						bitmapPreview=FB4cGallery.DrawFilm(1,true);
						pictureBox.Image=bitmapPreview;
					}
					DocScreenshots.Settle();
					Assert.IsTrue(picker.AutoScrollMinSize.Height<=picker.ClientSize.Height,"the folders fit the picker with no scrolling");
				});
				return new Bitmap(bitmapWindow);
			}
			finally {
				bitmapPreview?.Dispose();
				foreach(PrimaryEobScan scan in listScans) {
					scan.Dispose();
				}
			}
		}

		///<summary>The EOB folder's header: its title with the tile count and the note's line each fit the header's width (nothing cut), and the
		///header is higher by one text line than a folder's without a note.</summary>
		private static void CheckHeader(ThumbnailPicker picker,ThumbnailPicker.Group groupEob) {
			ThumbnailPicker.Layout layout=(ThumbnailPicker.Layout)(typeof(ThumbnailPicker).GetField("_layout",FLAGS)!.GetValue(picker)!);
			Rectangle rectangleEob=layout.ListHeaders[0];
			Rectangle rectangleFmx=layout.ListHeaders[1];
			using Font fontBold=MakePickerFont(picker,true);
			using Font font=MakePickerFont(picker,false);
			int heightLine=TextRenderer.MeasureText("Ag",font).Height;
			Assert.AreEqual(rectangleFmx.Height+heightLine,rectangleEob.Height,"one line more for the note");
			int widthText=rectangleEob.Width-2*picker.FuncScale(ThumbnailPicker.PAD_TILE_96);
			string line1=groupEob.Title+"  ("+groupEob.ListTiles.Count+")";
			Assert.IsTrue(TextRenderer.MeasureText(line1,fontBold).Width<=widthText,"the payment's line fits: "+line1);
			Assert.AreEqual(1,groupEob.ListNoteLines.Count);
			Assert.IsTrue(TextRenderer.MeasureText(groupEob.ListNoteLines[0],font).Width<=widthText,"the bulk check's line fits");
		}

		///<summary>The picker's own font (ThumbnailPicker.MakeFont): the grid token's size in pixels at 96 dpi, scaled.</summary>
		private static Font MakePickerFont(ThumbnailPicker picker,bool isBold) {
			Font fontToken=isBold ? UiTheme.FontGridBold : UiTheme.FontGrid;
			return new Font(fontToken.FontFamily,picker.FuncScaleF(fontToken.SizeInPoints*96f/72f),fontToken.Style,GraphicsUnit.Pixel);
		}

		///<summary>The fictional bulk check's EOB as a PDF: the mocks' three letter pages (PrimaryEobMocks' synthetic pages) as PNG scans, joined by
		///the program's own PrimaryEobs.MakeFile (PDFsharp), each on a letter page.</summary>
		private static byte[] MakeEobPdf() {
			MethodInfo methodInfoPage=typeof(PrimaryEobMocks).GetMethod("DrawEobPage",BindingFlags.Static|BindingFlags.NonPublic)
				?? throw new MissingMethodException(nameof(PrimaryEobMocks),"DrawEobPage");
			Dictionary<long,byte[]> dictBytes=new Dictionary<long,byte[]>();
			List<PrimaryEobPage> listPages=new List<PrimaryEobPage>();
			for(int page=1;page<=3;page++) {
				using Bitmap bitmapPage=(Bitmap)methodInfoPage.Invoke(null,new object[] { page })!;
				using MemoryStream memoryStream=new MemoryStream();
				bitmapPage.Save(memoryStream,System.Drawing.Imaging.ImageFormat.Png);
				dictBytes[page]=memoryStream.ToArray();
				listPages.Add(new PrimaryEobPage { EobAttachNum=page,FileName="page"+page.ToString(CultureInfo.InvariantCulture)+".png" });
			}
			return PrimaryEobs.MakeFile(listPages,new DateTime(2026,12,10),x => dictBytes[x]).FileBytes;
		}
		#endregion Attach Images

		///<summary>Attach Images' own fitting of a picture into the picker's square (internal to the program).</summary>
		private static Bitmap FitInSquare(Image image,int size,Color colorBack) {
			MethodInfo methodInfo=typeof(FormImageSelectClaimAttach).GetMethod("FitInSquare",BindingFlags.Static|BindingFlags.NonPublic)
				?? throw new MissingMethodException(nameof(FormImageSelectClaimAttach),"FitInSquare");
			return (Bitmap)methodInfo.Invoke(null,new object[] { image,size,colorBack })!;
		}

		///<summary>Whether the control's own Visible is set (the window is not shown, so Visible, which asks the parents too, is false): Control's state
		///flag Visible (0x2).</summary>
		private static bool IsVisibleSet(Control control) {
			MethodInfo methodInfo=typeof(Control).GetMethod("GetState",FLAGS) ?? throw new MissingMethodException(nameof(Control),"GetState");
			Type typeParameter=methodInfo.GetParameters()[0].ParameterType;
			object flag=typeParameter.IsEnum ? Enum.ToObject(typeParameter,0x2) : 0x2;
			return (bool)methodInfo.Invoke(control,new[] { flag })!;
		}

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

		private static void Invoke(Form form,string name,params object[] arrayArgs) {
			MethodInfo methodInfo=form.GetType().GetMethod(name,FLAGS) ?? throw new MissingMethodException(form.GetType().Name,name);
			methodInfo.Invoke(form,arrayArgs);
		}
	}
}
