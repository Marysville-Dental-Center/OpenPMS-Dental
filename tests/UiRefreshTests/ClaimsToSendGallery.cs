// CH-MAIL (docs/specs/clearinghouse-followups.md, section 4): the gallery pictures of Claims to Send's To mail that FitGallery cannot draw. Mark
// Mailed's and Cancel Mailing's questions (the WPF InputBox, with FormClaimsHeld's own fields), drawn without showing them at 100% and 150%
// (opt-in: OPMS_CHMAIL_GALLERY names the folder; a connected desktop). And Print Preview's PDF: WebView2 draws on its own surface, which
// printing a window leaves blank, so for FitGallery's picture of FormPdfPreview (HeldClaimsGallery, state "mail") the browser's PDF viewer shows
// a synthetic packet in a borderless window off the screen, its picture (CapturePreviewAsync) is taken at the viewer's size and scale and drawn
// where the viewer is. Fictional data only; no database, no network.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using CodeBase.Controls;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Microsoft.Web.WebView2.Core;
using OpenPmsDental;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class ClaimsToSendGallery {
		public const string VARIABLE_FOLDER="OPMS_CHMAIL_GALLERY";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		///<summary>InputBox-MarkMailed and InputBox-CancelMailing, each at 100% and 150% (-150).</summary>
		[TestMethod]
		public void Gallery_MailingQuestions_At100And150() {
			string? folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the CH-MAIL questions.");
			}
			Directory.CreateDirectory(folder!);
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				AssertDrawsWpf();
				foreach(float scale in new[] { 1f,1.5f }) {
					string suffix=scale==1f ? "" : "-150";
					Render(Prepare(new InputBox(FormClaimsHeld.MakeMarkMailedParams(new DateTime(2026,12,9)))),Path.Combine(folder!,"InputBox-MarkMailed"+suffix+".png"),
						scale);
					Render(Prepare(new InputBox(FormClaimsHeld.MakeCancelMailingParams())),Path.Combine(folder!,"InputBox-CancelMailing"+suffix+".png"),scale);
				}
			});
		}

		///<summary>The window in which passwords are typed again (SetupListsL.TypeAgain): one, two of a program link, and a sign-in. Opt-in: OPMS_TYPEAGAIN_GALLERY names the folder.</summary>
		[TestMethod]
		public void Gallery_TypeAgain_At100And150() {
			string? folder=Environment.GetEnvironmentVariable("OPMS_TYPEAGAIN_GALLERY");
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: OPMS_TYPEAGAIN_GALLERY names the folder.");
			}
			Directory.CreateDirectory(folder!);
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				AssertDrawsWpf();
				const string TEXT="The address of a server is changed. The stored password is not sent to another server by itself: please type it again. It may be the same one.";
				foreach(float scale in new[] { 1f,1.5f }) {
					string suffix=scale==1f ? "-100.png" : "-150.png";
					Render(Prepare(new InputBox(SetupListsL.MakeTypeAgainParams(TEXT,new[] { ("Password",true) },new[] { "" }))),Path.Combine(folder!,"type-again-one"+suffix),scale);
					Render(Prepare(new InputBox(SetupListsL.MakeTypeAgainParams(TEXT,new[] { ("SFTP password (practice)",true),("SFTP password (North)",true) },new[] { "","" }))),
						Path.Combine(folder!,"type-again-two"+suffix),scale);
					Render(Prepare(new InputBox(SetupListsL.MakeTypeAgainParams(TEXT,new[] { ("User Name",false),("Password",true) },new[] { "","" }))),Path.Combine(folder!,"type-again-sign-in"+suffix),scale);
				}
			});
		}

		///<summary>The InputBox as its Load lays it out (AddInputControls, the labels and controls in its grid, its size), without its frame.</summary>
		private static InputBox Prepare(InputBox inputBox) {
			typeof(InputBox).GetMethod("AddInputControls",FLAGS)!.Invoke(inputBox,null);
			System.Windows.Controls.Grid grid=(System.Windows.Controls.Grid)inputBox.FindName("grid");
			foreach(System.Windows.UIElement element in (System.Collections.IEnumerable)typeof(InputBox).GetField("_listLabels",FLAGS)!.GetValue(inputBox)!) {
				grid.Children.Add(element);
			}
			foreach(System.Windows.UIElement element in inputBox.ListControls) {
				grid.Children.Add(element);
			}
			System.Windows.Thickness thickness=(System.Windows.Thickness)typeof(InputBox).GetField("_thicknessMargins",FLAGS)!.GetValue(inputBox)!;
			float widthAll=(float)typeof(InputBox).GetField("_widthAllControls",FLAGS)!.GetValue(inputBox)!;
			float yPos=(float)typeof(InputBox).GetField("_yPos",FLAGS)!.GetValue(inputBox)!;
			inputBox.Width=thickness.Left+widthAll+thickness.Right;
			inputBox.Height=yPos+thickness.Bottom;
			((System.Windows.FrameworkElement)inputBox.FindName("butDelete")).Visibility=System.Windows.Visibility.Collapsed;
			return inputBox;
		}

		///<summary>Fails when WPF draws nothing in this session (a disconnected or locked desktop): a filled square must show.</summary>
		private static void AssertDrawsWpf() {
			System.Windows.Media.DrawingVisual drawingVisual=new System.Windows.Media.DrawingVisual();
			using(System.Windows.Media.DrawingContext drawingContext=drawingVisual.RenderOpen()) {
				drawingContext.DrawRectangle(System.Windows.Media.Brushes.Black,null,new System.Windows.Rect(2,2,12,12));
			}
			System.Windows.Media.Imaging.RenderTargetBitmap renderTargetBitmap=new System.Windows.Media.Imaging.RenderTargetBitmap(16,16,96,96,
				System.Windows.Media.PixelFormats.Pbgra32);
			renderTargetBitmap.Render(drawingVisual);
			byte[] arrayPixels=new byte[16*16*4];
			renderTargetBitmap.CopyPixels(arrayPixels,16*4,0);
			if(arrayPixels[(8*16+8)*4+3]<128) {
				Assert.Inconclusive("WPF draws nothing in this session (a disconnected or locked desktop): run the gallery on a connected desktop.");
			}
		}

		///<summary>Draws the Frm in a hidden window (never shown) at scale into path.</summary>
		private static void Render(System.Windows.FrameworkElement frm,string path,float scale) {
			double width=frm.Width;
			double height=frm.Height;
			System.Windows.Interop.HwndSourceParameters hwndSourceParameters=new System.Windows.Interop.HwndSourceParameters("GalleryFrm",
				(int)Math.Ceiling(width),(int)Math.Ceiling(height));
			hwndSourceParameters.WindowStyle=unchecked((int)0x80000000);//WS_POPUP without WS_VISIBLE: never shown
			System.Windows.Interop.HwndSource hwndSource=new System.Windows.Interop.HwndSource(hwndSourceParameters);
			try {
				hwndSource.RootVisual=frm;
				for(int i=0;i<3;i++) {
					frm.Measure(new System.Windows.Size(width,height));
					frm.Arrange(new System.Windows.Rect(0,0,width,height));
					frm.UpdateLayout();
				}
				System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(new Action(() => { }),System.Windows.Threading.DispatcherPriority.ContextIdle);
				System.Windows.Media.Imaging.RenderTargetBitmap renderTargetBitmap=new System.Windows.Media.Imaging.RenderTargetBitmap((int)Math.Ceiling(width*scale),
					(int)Math.Ceiling(height*scale),96*scale,96*scale,System.Windows.Media.PixelFormats.Pbgra32);
				System.Windows.Media.DrawingVisual drawingVisual=new System.Windows.Media.DrawingVisual();
				using(System.Windows.Media.DrawingContext drawingContext=drawingVisual.RenderOpen()) {
					drawingContext.DrawRectangle(System.Windows.Media.Brushes.White,null,new System.Windows.Rect(0,0,width,height));
				}
				renderTargetBitmap.Render(drawingVisual);
				renderTargetBitmap.Render(frm);
				System.Windows.Media.Imaging.PngBitmapEncoder pngBitmapEncoder=new System.Windows.Media.Imaging.PngBitmapEncoder();
				pngBitmapEncoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(renderTargetBitmap));
				using FileStream fileStream=File.Create(path);
				pngBitmapEncoder.Save(fileStream);
			}
			finally {
				hwndSource.RootVisual=null;
				hwndSource.Dispose();
			}
		}

		///<summary>HeldClaimsGallery, FormPdfPreview in state "mail": the viewer's place shows the browser's PDF viewer with the synthetic packet, at
		///the gallery's scale. Left blank (as before) when the WebView2 Runtime is missing or the viewer draws nothing.</summary>
		public static void ShowPdfPicture(Form form) {
			Control webViewPdf=form.Controls.Find("webViewPdf",true)[0];
			string textScale=Environment.GetEnvironmentVariable(FitGallery.VARIABLE_SCALE)??"";
			float scale=textScale.Trim()=="" ? 1f : float.Parse(textScale.Trim(),CultureInfo.InvariantCulture);
			Bitmap? bitmap=CapturePdfViewer(MakeSamplePacketPdf(),webViewPdf.Size,scale);
			if(bitmap==null) {
				return;
			}
			PictureBox pictureBox=new PictureBox { Name="pictureBoxPdf",Bounds=webViewPdf.Bounds,Image=bitmap,SizeMode=PictureBoxSizeMode.StretchImage };
			pictureBox.Disposed+=(sender,e) => bitmap.Dispose();
			webViewPdf.Parent!.Controls.Add(pictureBox);
			pictureBox.BringToFront();
			webViewPdf.Visible=false;
		}

		///<summary>The browser's PDF viewer showing pdf (ODWebView2.NavigateToPdf, as Print Preview shows it), size pixels, the browser drawing at scale
		///as on a screen of that scale (its toolbar too): drawn in a borderless window off the screen on a thread of its own, and pictured once the
		///picture stops changing. Null when it cannot be drawn.</summary>
		public static Bitmap? CapturePdfViewer(byte[] pdf,Size size,float scale) {
			if(!ODWebView2.IsRuntimeAvailable()) {
				return null;
			}
			string folder=Path.Combine(Path.GetTempPath(),"opms_pdfgallery_"+Guid.NewGuid().ToString("N"));
			byte[]? arrayPng=null;
			Thread thread=new Thread(() => {
				using Form form=new Form();
				form.StartPosition=FormStartPosition.Manual;
				form.Location=new Point(-6000,-6000);//off the screen; WebView2 still draws, so its picture can be taken
				form.FormBorderStyle=FormBorderStyle.None;
				form.ShowInTaskbar=false;
				form.ClientSize=size;
				form.Load+=async (sender,e) => {
					try {
						CoreWebView2EnvironmentOptions coreWebView2EnvironmentOptions=new CoreWebView2EnvironmentOptions("--force-device-scale-factor="
							+scale.ToString(CultureInfo.InvariantCulture));
						CoreWebView2Environment coreWebView2Environment=await CoreWebView2Environment.CreateAsync(null,Path.Combine(folder,"data"),
							coreWebView2EnvironmentOptions);
						ODWebView2 odWebView2=new ODWebView2();
						odWebView2.Dock=DockStyle.Fill;
						form.Controls.Add(odWebView2);
						await odWebView2.EnsureCoreWebView2Async(coreWebView2Environment);
						TaskCompletionSource<bool> taskCompletionSource=new TaskCompletionSource<bool>();
						odWebView2.NavigationCompleted+=(senderNav,eNav) => taskCompletionSource.TrySetResult(true);
						odWebView2.NavigateToPdf(pdf);
						await Task.WhenAny(taskCompletionSource.Task,Task.Delay(20000));
						DateTime dateTimeStart=DateTime.Now;
						byte[]? arrayLast=null;
						while(DateTime.Now-dateTimeStart<TimeSpan.FromSeconds(30)) {
							await Task.Delay(750);
							using MemoryStream memoryStream=new MemoryStream();
							await odWebView2.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,memoryStream);
							byte[] arrayNow=memoryStream.ToArray();
							if(arrayLast!=null && arrayNow.SequenceEqual(arrayLast) && DateTime.Now-dateTimeStart>TimeSpan.FromSeconds(4)) {
								break;
							}
							arrayLast=arrayNow;
						}
						arrayPng=arrayLast;
					}
					catch(Exception ex) {
						Console.WriteLine("The PDF viewer could not be drawn: "+ex.GetType().Name+": "+ex.Message);
					}
					form.Close();
				};
				Application.Run(form);
			});
			thread.SetApartmentState(ApartmentState.STA);
			thread.IsBackground=true;
			thread.Start();
			thread.Join(TimeSpan.FromMinutes(2));
			try {
				Directory.Delete(folder,true);
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				Console.WriteLine("The viewer's temp folder stays: "+ex.Message);//the browser may still hold it a moment
			}
			if(arrayPng==null) {
				return null;
			}
			using MemoryStream memoryStreamPng=new MemoryStream(arrayPng);
			using Bitmap bitmapPng=new Bitmap(memoryStreamPng);
			return new Bitmap(bitmapPng);
		}

		///<summary>A synthetic one-page packet (Letter): the payer's address for a window envelope, the claim's lines and a total. Fictional names,
		///EX claim numbers.</summary>
		public static byte[] MakeSamplePacketPdf() {
			StringBuilder stringBuilderContent=new StringBuilder();
			void Text(string font,int size,int x,int y,string text) {
				string escaped=text.Replace("\\","\\\\").Replace("(","\\(").Replace(")","\\)");
				stringBuilderContent.Append("BT /"+font+" "+size+" Tf "+x+" "+y+" Td ("+escaped+") Tj ET\n");
			}
			void Rect(int x,int y,int width,int height,string fillGray) {
				stringBuilderContent.Append(fillGray+" g "+x+" "+y+" "+width+" "+height+" re f 0 g\n");
			}
			void Line(int x1,int y1,int x2,int y2) {
				stringBuilderContent.Append("0.5 w "+x1+" "+y1+" m "+x2+" "+y2+" l S\n");
			}
			Text("F2",16,54,738,"Example Dental Office");
			Text("F1",10,54,722,"100 Sample Street, Example City, EX 00001   (555) 555-0100");
			Line(54,712,558,712);
			Text("F1",11,72,660,"Example Dental Plan");
			Text("F1",11,72,646,"Claims Department");
			Text("F1",11,72,632,"PO Box 0100");
			Text("F1",11,72,618,"Springfield, ST 00010");
			Text("F2",11,360,660,"Claim EX1002");
			Text("F1",10,360,646,"Patient: Sample, Jordan");
			Text("F1",10,360,632,"Subscriber ID: EX-000123");
			Text("F1",10,360,618,"Date of service: 12/01/2026");
			Rect(54,548,504,20,"0.85");
			Text("F2",10,60,554,"Date");
			Text("F2",10,140,554,"Code");
			Text("F2",10,200,554,"Tooth");
			Text("F2",10,250,554,"Description");
			Text("F2",10,500,554,"Fee");
			string[][] arrayRows={
				new[] { "12/01/2026","D0120","","Periodic evaluation","52.00" },
				new[] { "12/01/2026","D1110","","Adult cleaning","98.00" },
				new[] { "12/01/2026","D0274","","Bitewing images, four","64.00" },
				new[] { "12/01/2026","D2391","30","Resin filling, one surface","165.00" },
			};
			int y=532;
			foreach(string[] arrayCells in arrayRows) {
				Text("F1",10,60,y,arrayCells[0]);
				Text("F1",10,140,y,arrayCells[1]);
				Text("F1",10,200,y,arrayCells[2]);
				Text("F1",10,250,y,arrayCells[3]);
				Text("F1",10,500,y,arrayCells[4]);
				Line(54,y-6,558,y-6);
				y-=20;
			}
			Text("F2",10,400,y-4,"Total");
			Text("F2",10,500,y-4,"379.00");
			Text("F1",9,54,90,"Synthetic sample packet for the gallery.");
			string content=stringBuilderContent.ToString();
			List<string> listObjects=new List<string> {
				"<< /Type /Catalog /Pages 2 0 R >>",
				"<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
				"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Contents 4 0 R /Resources << /Font << /F1 5 0 R /F2 6 0 R >> >> >>",
				"<< /Length "+content.Length.ToString(CultureInfo.InvariantCulture)+" >>\nstream\n"+content+"endstream",
				"<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>",
				"<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold >>",
			};
			StringBuilder stringBuilder=new StringBuilder("%PDF-1.4\n");
			List<int> listOffsets=new List<int>();
			for(int i=0;i<listObjects.Count;i++) {
				listOffsets.Add(stringBuilder.Length);
				stringBuilder.Append((i+1).ToString(CultureInfo.InvariantCulture)+" 0 obj\n"+listObjects[i]+"\nendobj\n");
			}
			int offsetXref=stringBuilder.Length;
			stringBuilder.Append("xref\n0 "+(listObjects.Count+1).ToString(CultureInfo.InvariantCulture)+"\n0000000000 65535 f \n");
			foreach(int offset in listOffsets) {
				stringBuilder.Append(offset.ToString("D10",CultureInfo.InvariantCulture)+" 00000 n \n");
			}
			stringBuilder.Append("trailer\n<< /Size "+(listObjects.Count+1).ToString(CultureInfo.InvariantCulture)+" /Root 1 0 R >>\nstartxref\n"
				+offsetXref.ToString(CultureInfo.InvariantCulture)+"\n%%EOF\n");
			return Encoding.ASCII.GetBytes(stringBuilder.ToString());
		}
	}
}
