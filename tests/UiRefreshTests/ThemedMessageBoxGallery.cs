// THEMED-MSGBOX (docs/specs/themed-message-box.md, section 7): the gallery G-THEMED-MSGBOX. Before: Windows' own message box, shown and
// printed at the desktop's scale (Windows draws its box at the monitor's dpi only), <name>-<desktop scale>.png. After: the program's themed
// box built as it shows (laid out, the title band on top) at 100% and 150%, drawn whole (PlainLookCopy.CaptureWindow), <name>-100.png and
// <name>-150.png; and the box over a progress window (after only: the progress window with the box centred over it). Opt-in:
// OPMS_THEMED_MSGBOX_GALLERY names the folder; OPMS_THEMED_MSGBOX_GALLERY_BEFORE=1 draws the before pictures (a desktop session is needed),
// else the after ones. Fictional texts only; no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using UiRefreshTests.Scan;
using UiRefreshTests.TextFit;

namespace UiRefreshTests {
	[TestClass]
	public class ThemedMessageBoxGallery {
		public const string VARIABLE_FOLDER="OPMS_THEMED_MSGBOX_GALLERY";
		public const string VARIABLE_BEFORE="OPMS_THEMED_MSGBOX_GALLERY_BEFORE";

		///<summary>The set of section 7: name, caption, text, buttons, icon, default button.</summary>
		private static readonly (string Name,string Caption,string Text,MessageBoxButtons Buttons,MessageBoxIcon Icon,MessageBoxDefaultButton Default)[]
			_arrayBoxes=new[] {
			("ok-none","Open PMS - Dental","The appointment was moved to Tuesday at 9:00 AM.",MessageBoxButtons.OK,MessageBoxIcon.None,MessageBoxDefaultButton.Button1),
			("ok-information","Statements","12 statements were sent by e-mail.",MessageBoxButtons.OK,MessageBoxIcon.Information,MessageBoxDefaultButton.Button1),
			("ok-error","Image","The image could not be opened: the file is not a picture.",MessageBoxButtons.OK,MessageBoxIcon.Error,MessageBoxDefaultButton.Button1),
			("okcancel-question","Delete","Delete this procedure note?",MessageBoxButtons.OKCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button1),
			("yesno-question","Recall","Schedule the next recall for Example, Casey?",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button1),
			("yesno-warning-retry","Retry","The payer may already have this claim (Example Dental Plan, claim EX1038): its last send reached the "
				+"clearinghouse but no answer came back. Sending it again can make a duplicate claim.\r\n\r\nSend it again?",
				MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2),
			("yesnocancel-warning","Recurring charge in doubt","The card ending 0123 of Example, Robin may have been charged $85.00 on 12/15: the "
				+"processor did not answer.\r\n\r\nYes: it was charged. No: it was not (charge it now with the others). Cancel: leave it in doubt.",
				MessageBoxButtons.YesNoCancel,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button3),
			("retrycancel-warning","Printer","The printer did not answer.",MessageBoxButtons.RetryCancel,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button1),
			("abortretryignore-error","Import","Line 14 of the file could not be read.",MessageBoxButtons.AbortRetryIgnore,MessageBoxIcon.Error,MessageBoxDefaultButton.Button1),
			("canceltrycontinue","Connection","The connection to the OpenPMS API was lost.",MessageBoxButtons.CancelTryContinue,MessageBoxIcon.None,MessageBoxDefaultButton.Button2),
			("empty-caption","","Saved.",MessageBoxButtons.OK,MessageBoxIcon.None,MessageBoxDefaultButton.Button1),
			("long-wrap","Treatment plan",string.Join(" ",Enumerable.Repeat("The treatment plan of Example, Casey has procedures that are not "
				+"scheduled, and two of them need a pre-authorization from the payer before the visit.",4)),MessageBoxButtons.OK,MessageBoxIcon.Information,
				MessageBoxDefaultButton.Button1),
			("very-long-scroll","Patients not sent",string.Join("\r\n",Enumerable.Range(1,80).Select(x => "Example, Patient "+x+": no e-mail address "
				+"(555-01"+(x%100).ToString("00")+")")),MessageBoxButtons.OK,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button1),
		};

		[TestMethod]
		public void Gallery_ThemedMessageBox() {
			string? folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the G-THEMED-MSGBOX pictures.");
			}
			Directory.CreateDirectory(folder!);
			if(Environment.GetEnvironmentVariable(VARIABLE_BEFORE)=="1") {
				DrawBefore(folder!);
				return;
			}
			List<string> listFailed=new List<string>();
			int countPictures=0;
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				foreach(float scale in new[] { 1f,1.5f }) {
					string suffix="-"+(int)Math.Round(scale*100)+".png";
					FitGallery.SetGalleryFont("program");
					PlainLookCopy.SetFrameScaleForTest(typeof(UiMessageBox).Assembly,scale);
					try {
						foreach((string name,string caption,string text,MessageBoxButtons buttons,MessageBoxIcon icon,MessageBoxDefaultButton defaultButton) in _arrayBoxes) {
							try {
								using FormUiMessageBox form=new FormUiMessageBox(new UiMessageBoxRequest(text,caption,buttons,icon,defaultButton));
								using Bitmap bitmap=Draw(form);
								bitmap.Save(Path.Combine(folder!,name+suffix),ImageFormat.Png);
								countPictures++;
							}
							catch(Exception ex) {//listed, the other pictures still drawn
								listFailed.Add(name+suffix+": "+ex);
							}
						}
						try {
							using Bitmap bitmap=DrawOverProgress(scale);
							bitmap.Save(Path.Combine(folder!,"over-progress"+suffix),ImageFormat.Png);
							countPictures++;
						}
						catch(Exception ex) {//listed
							listFailed.Add("over-progress"+suffix+": "+ex);
						}
					}
					finally {
						PlainLookCopy.SetFrameScaleForTest(typeof(UiMessageBox).Assembly,0);
						UiTheme.SetFontForTest(null);
						DefaultFontOverride.Set(TextFitFontOption.Today,1f);
					}
				}
			},TimeSpan.FromMinutes(5));
			File.WriteAllLines(Path.Combine(folder!,"gallery-failed.txt"),listFailed);
			Assert.AreEqual(0,listFailed.Count,string.Join(Environment.NewLine,listFailed));
			Assert.AreEqual(2*(_arrayBoxes.Length+1),countPictures);
		}

		///<summary>The box as it shows: laid out at the frame's scale, the default button active, the title band on top (CaptureWindow lays it out as
		///its Load does).</summary>
		internal static Bitmap Draw(FormUiMessageBox form) {
			form.LayOut();
			form.ActiveControl=form.ButtonDefault;
			DesignSheetWindows.CreateHandles(form);
			Application.DoEvents();
			return PlainLookCopy.CaptureWindow(form);
		}

		///<summary>A progress window (CodeBase's FormProgressStatus, as ODProgress shows it) with a Yes/No question centred over it, as the box shows
		///over a progress window it is owned by.</summary>
		private static Bitmap DrawOverProgress(float scale) {
			using FormProgressStatus formProgress=new FormProgressStatus(startingMessage:"Sending 12 statements...");
			if(scale!=1f) {
				formProgress.Scale(new SizeF(scale,scale));
				GridStyleGallery.ScaleFontsAsWindowsDoes(formProgress,scale);
			}
			DesignSheetWindows.CreateHandles(formProgress);
			using Bitmap bitmapProgress=PlainLookCopy.CaptureWindow(formProgress);
			using FormUiMessageBox form=new FormUiMessageBox(new UiMessageBoxRequest("A statement could not be sent to Example, Robin: no e-mail "
				+"address. Go on with the others?","Statements",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button1));
			using Bitmap bitmapBox=Draw(form);
			//The progress window at the top left, the box over its lower part, so both show (on screen the box is centred over it and hides most of it).
			int pad=(int)Math.Round(24*scale);
			int xBox=pad+(int)Math.Round(48*scale);
			int yBox=pad+bitmapProgress.Height*2/3;
			int width=Math.Max(pad+bitmapProgress.Width,xBox+bitmapBox.Width)+pad;
			int height=yBox+bitmapBox.Height+pad;
			Bitmap bitmap=new Bitmap(width,height,PixelFormat.Format32bppArgb);
			using(Graphics g=Graphics.FromImage(bitmap)) {
				g.Clear(Color.FromArgb(0x5A,0x6E,0x82));//a desktop behind the windows, not a program colour (a picture only)
				g.DrawImage(bitmapProgress,pad,pad,bitmapProgress.Width,bitmapProgress.Height);
				g.DrawImage(bitmapBox,xBox,yBox,bitmapBox.Width,bitmapBox.Height);
			}
			return bitmap;
		}

		#region Before: Windows' box
		private const int WM_COMMAND=0x0111;
		private const int PW_RENDERFULLCONTENT=2;

		[DllImport("user32.dll")]
		private static extern bool PrintWindow(IntPtr hwnd,IntPtr hdc,uint flags);
		[DllImport("user32.dll")]
		private static extern bool GetWindowRect(IntPtr hwnd,out RECT rect);
		[DllImport("user32.dll")]
		private static extern bool PostMessage(IntPtr hwnd,int msg,IntPtr wParam,IntPtr lParam);
		[DllImport("user32.dll")]
		private static extern int GetDpiForWindow(IntPtr hwnd);

		[StructLayout(LayoutKind.Sequential)]
		private struct RECT {
			public int Left;
			public int Top;
			public int Right;
			public int Bottom;
		}

		///<summary>Each box of the set shown as Windows' own box, printed once it is up and answered with its escape or first button.</summary>
		private static void DrawBefore(string folder) {
			foreach((string name,string caption,string text,MessageBoxButtons buttons,MessageBoxIcon icon,MessageBoxDefaultButton defaultButton) in _arrayBoxes) {
				string captionUnique=caption;
				Exception? exceptionCapture=null;
				Thread thread=new Thread(() => {
					try {
						IntPtr hwnd=IntPtr.Zero;
						for(int i=0;i<100 && hwnd==IntPtr.Zero;i++) {
							Thread.Sleep(100);
							hwnd=FindDialogOfThisProcess();
						}
						if(hwnd==IntPtr.Zero) {
							throw new InvalidOperationException("Windows' box "+name+" did not show. Windows: "+DescribeWindows());
						}
						Thread.Sleep(400);
						GetWindowRect(hwnd,out RECT rect);
						int percent=(int)Math.Round(GetDpiForWindow(hwnd)*100/96.0);
						using(Bitmap bitmap=new Bitmap(rect.Right-rect.Left,rect.Bottom-rect.Top)) {
							using(Graphics g=Graphics.FromImage(bitmap)) {
								IntPtr hdc=g.GetHdc();
								try {
									PrintWindow(hwnd,hdc,PW_RENDERFULLCONTENT);
								}
								finally {
									g.ReleaseHdc(hdc);
								}
							}
							bitmap.Save(Path.Combine(folder,name+"-"+percent+".png"),ImageFormat.Png);
						}
						DialogResult dialogResultEscape=UiMessageBoxLayout.GetEscapeResult(buttons);
						//Esc's answer through IDCANCEL (an OK box's one button answers it too), else the first button's id
						int idClose=dialogResultEscape!=DialogResult.None ? UiMessageBoxLayout.IDCANCEL : GetId(UiMessageBoxLayout.GetButtonResults(buttons)[0]);
						PostMessage(hwnd,WM_COMMAND,new IntPtr(idClose),IntPtr.Zero);
					}
					catch(Exception ex) {//any failure of the capture is reported by the test
						exceptionCapture=ex;
					}
				});
				thread.IsBackground=true;
				thread.Start();
				try {
					StaRunner.Run(() => MessageBox.Show(text,captionUnique,buttons,icon,defaultButton),TimeSpan.FromSeconds(30));
				}
				catch(TimeoutException) when(exceptionCapture!=null) {//the capture's reason is the one to report
				}
				thread.Join(TimeSpan.FromSeconds(15));
				if(exceptionCapture!=null) {
					throw new AssertFailedException(exceptionCapture.Message,exceptionCapture);
				}
			}
		}

		private delegate bool EnumWindowsProc(IntPtr hwnd,IntPtr lParam);
		[DllImport("user32.dll")]
		private static extern bool EnumWindows(EnumWindowsProc enumWindowsProc,IntPtr lParam);
		[DllImport("user32.dll")]
		private static extern uint GetWindowThreadProcessId(IntPtr hwnd,out int processId);
		[DllImport("user32.dll",CharSet=CharSet.Unicode)]
		private static extern int GetClassName(IntPtr hwnd,System.Text.StringBuilder stringBuilder,int maxCount);
		[DllImport("user32.dll")]
		private static extern bool IsWindowVisible(IntPtr hwnd);

		///<summary>The visible Windows dialog (#32770) of this process: the box just shown (one at a time).</summary>
		private static IntPtr FindDialogOfThisProcess() {
			int processId=Environment.ProcessId;
			IntPtr hwndFound=IntPtr.Zero;
			EnumWindows((hwnd,lParam) => {
				GetWindowThreadProcessId(hwnd,out int processIdWindow);
				System.Text.StringBuilder stringBuilder=new System.Text.StringBuilder(64);
				GetClassName(hwnd,stringBuilder,stringBuilder.Capacity);
				if(processIdWindow==processId && stringBuilder.ToString()=="#32770" && IsWindowVisible(hwnd)) {
					hwndFound=hwnd;
					return false;
				}
				return true;
			},IntPtr.Zero);
			return hwndFound;
		}

		private static string DescribeWindows() {
			int processId=Environment.ProcessId;
			List<string> list=new List<string>();
			EnumWindows((hwnd,lParam) => {
				GetWindowThreadProcessId(hwnd,out int processIdWindow);
				if(processIdWindow==processId) {
					System.Text.StringBuilder stringBuilder=new System.Text.StringBuilder(64);
					GetClassName(hwnd,stringBuilder,stringBuilder.Capacity);
					list.Add(stringBuilder+(IsWindowVisible(hwnd) ? " visible" : ""));
				}
				return true;
			},IntPtr.Zero);
			return string.Join(", ",list);
		}

		private static int GetId(DialogResult dialogResult) {
			return dialogResult switch {
				DialogResult.OK => UiMessageBoxLayout.IDOK,
				DialogResult.Cancel => UiMessageBoxLayout.IDCANCEL,
				DialogResult.Abort => UiMessageBoxLayout.IDABORT,
				DialogResult.Retry => UiMessageBoxLayout.IDRETRY,
				DialogResult.Ignore => UiMessageBoxLayout.IDIGNORE,
				DialogResult.Yes => UiMessageBoxLayout.IDYES,
				DialogResult.No => UiMessageBoxLayout.IDNO,
				DialogResult.TryAgain => UiMessageBoxLayout.IDTRYAGAIN,
				_ => UiMessageBoxLayout.IDCONTINUE,
			};
		}
		#endregion Before: Windows' box
	}
}
