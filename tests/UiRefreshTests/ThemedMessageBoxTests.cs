// THEMED-MSGBOX (docs/specs/themed-message-box.md, section 6.1; docs/port-notes/THEMED-MSGBOX.md): the program's themed message box. The rules
// without a window (UiMessageBoxLayout): the buttons of every kind in Windows' order with Windows' English texts and access keys, the default
// button, what Esc, the close box and Windows' WM_COMMAND ids answer, the icons, the clipboard text, the WPF mapping, the layout. The window
// built, not shown, at 100% and 150%: its parts, the default and cancel buttons, nothing outside the window or over another part, the marker
// property and the accessible names. The window shown: Enter, Esc, an access key, the close box and Windows' ids answer as Windows' box, from
// an STA thread and from a worker thread. No database; fictional texts only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class ThemedMessageBoxTests {
		private static readonly MessageBoxButtons[] _arrayKinds=new[] { MessageBoxButtons.OK,MessageBoxButtons.OKCancel,MessageBoxButtons.AbortRetryIgnore,
			MessageBoxButtons.YesNoCancel,MessageBoxButtons.YesNo,MessageBoxButtons.RetryCancel,MessageBoxButtons.CancelTryContinue };
		private static readonly MessageBoxIcon[] _arrayIcons=new[] { MessageBoxIcon.None,MessageBoxIcon.Information,MessageBoxIcon.Question,
			MessageBoxIcon.Warning,MessageBoxIcon.Error };

		#region Rules
		[TestMethod]
		public void Buttons_InWindowsOrder_WithWindowsTextsAndAccessKeys() {
			Assert.AreEqual("OK",Texts(MessageBoxButtons.OK));
			Assert.AreEqual("OK|Cancel",Texts(MessageBoxButtons.OKCancel));
			Assert.AreEqual("&Abort|&Retry|&Ignore",Texts(MessageBoxButtons.AbortRetryIgnore));
			Assert.AreEqual("&Yes|&No|Cancel",Texts(MessageBoxButtons.YesNoCancel));
			Assert.AreEqual("&Yes|&No",Texts(MessageBoxButtons.YesNo));
			Assert.AreEqual("&Retry|Cancel",Texts(MessageBoxButtons.RetryCancel));
			Assert.AreEqual("Cancel|&Try Again|&Continue",Texts(MessageBoxButtons.CancelTryContinue));
		}

		private static string Texts(MessageBoxButtons messageBoxButtons) {
			return string.Join("|",UiMessageBoxLayout.GetButtonResults(messageBoxButtons).Select(UiMessageBoxLayout.GetButtonText));
		}

		[TestMethod]
		public void DefaultButton_CountsFromTheLeft_PastTheLastIsTheFirst() {
			Assert.AreEqual(0,UiMessageBoxLayout.GetDefaultIndex(MessageBoxButtons.YesNo,MessageBoxDefaultButton.Button1));
			Assert.AreEqual(1,UiMessageBoxLayout.GetDefaultIndex(MessageBoxButtons.YesNo,MessageBoxDefaultButton.Button2));
			Assert.AreEqual(0,UiMessageBoxLayout.GetDefaultIndex(MessageBoxButtons.YesNo,MessageBoxDefaultButton.Button3),"past the last: the first");
			Assert.AreEqual(2,UiMessageBoxLayout.GetDefaultIndex(MessageBoxButtons.YesNoCancel,MessageBoxDefaultButton.Button3));
			Assert.AreEqual(0,UiMessageBoxLayout.GetDefaultIndex(MessageBoxButtons.OK,MessageBoxDefaultButton.Button2));
		}

		[TestMethod]
		public void Escape_CancelWhenThereIsOne_OkOnAnOkBox_ElseNothingAndNoCloseBox() {
			Assert.AreEqual(DialogResult.OK,UiMessageBoxLayout.GetEscapeResult(MessageBoxButtons.OK));
			Assert.AreEqual(DialogResult.Cancel,UiMessageBoxLayout.GetEscapeResult(MessageBoxButtons.OKCancel));
			Assert.AreEqual(DialogResult.Cancel,UiMessageBoxLayout.GetEscapeResult(MessageBoxButtons.YesNoCancel));
			Assert.AreEqual(DialogResult.Cancel,UiMessageBoxLayout.GetEscapeResult(MessageBoxButtons.RetryCancel));
			Assert.AreEqual(DialogResult.Cancel,UiMessageBoxLayout.GetEscapeResult(MessageBoxButtons.CancelTryContinue));
			Assert.AreEqual(DialogResult.None,UiMessageBoxLayout.GetEscapeResult(MessageBoxButtons.YesNo),"never No: Windows' rule");
			Assert.AreEqual(DialogResult.None,UiMessageBoxLayout.GetEscapeResult(MessageBoxButtons.AbortRetryIgnore));
			Assert.IsFalse(UiMessageBoxLayout.HasCloseBox(MessageBoxButtons.YesNo));
			Assert.IsTrue(UiMessageBoxLayout.HasCloseBox(MessageBoxButtons.OK));
		}

		[TestMethod]
		public void WindowsIds_AnswerOnlyTheBoxsOwnButtons_IdCancelAsEscape() {
			Assert.AreEqual(DialogResult.No,UiMessageBoxLayout.GetResultForCommandId(MessageBoxButtons.YesNo,UiMessageBoxLayout.IDNO));
			Assert.AreEqual(DialogResult.None,UiMessageBoxLayout.GetResultForCommandId(MessageBoxButtons.YesNo,UiMessageBoxLayout.IDOK));
			Assert.AreEqual(DialogResult.None,UiMessageBoxLayout.GetResultForCommandId(MessageBoxButtons.YesNo,UiMessageBoxLayout.IDCANCEL));
			Assert.AreEqual(DialogResult.OK,UiMessageBoxLayout.GetResultForCommandId(MessageBoxButtons.OK,UiMessageBoxLayout.IDCANCEL));
			Assert.AreEqual(DialogResult.Cancel,UiMessageBoxLayout.GetResultForCommandId(MessageBoxButtons.YesNoCancel,UiMessageBoxLayout.IDCANCEL));
			Assert.AreEqual(DialogResult.TryAgain,UiMessageBoxLayout.GetResultForCommandId(MessageBoxButtons.CancelTryContinue,UiMessageBoxLayout.IDTRYAGAIN));
			Assert.AreEqual(DialogResult.None,UiMessageBoxLayout.GetResultForCommandId(MessageBoxButtons.OK,40000),"an unknown id is ignored");
		}

		[TestMethod]
		public void Icons_FluentGlyphsInTheirTokens_WithNamesAndWindowsSounds() {
			Assert.AreEqual(UiGlyph.None,UiMessageBoxLayout.GetIconGlyph(MessageBoxIcon.None));
			Assert.AreEqual(UiGlyph.MessageInformation,UiMessageBoxLayout.GetIconGlyph(MessageBoxIcon.Asterisk));
			Assert.AreEqual(UiGlyph.MessageQuestion,UiMessageBoxLayout.GetIconGlyph(MessageBoxIcon.Question));
			Assert.AreEqual(UiGlyph.MessageWarning,UiMessageBoxLayout.GetIconGlyph(MessageBoxIcon.Exclamation));
			Assert.AreEqual(UiGlyph.MessageError,UiMessageBoxLayout.GetIconGlyph(MessageBoxIcon.Hand));
			Assert.AreEqual(UiGlyph.MessageError,UiMessageBoxLayout.GetIconGlyph(MessageBoxIcon.Stop));
			Assert.AreEqual(EnumUiColor.Accent,UiMessageBoxLayout.GetIconToken(MessageBoxIcon.Information));
			Assert.AreEqual(EnumUiColor.Accent,UiMessageBoxLayout.GetIconToken(MessageBoxIcon.Question));
			Assert.AreEqual(EnumUiColor.Warning,UiMessageBoxLayout.GetIconToken(MessageBoxIcon.Warning));
			Assert.AreEqual(EnumUiColor.Danger,UiMessageBoxLayout.GetIconToken(MessageBoxIcon.Error));
			Assert.AreEqual("Warning",UiMessageBoxLayout.GetIconName(MessageBoxIcon.Exclamation));
			Assert.AreEqual(0u,UiMessageBoxLayout.GetBeepType(MessageBoxIcon.None),"MB_OK");
			Assert.AreEqual(0x30u,UiMessageBoxLayout.GetBeepType(MessageBoxIcon.Warning),"MB_ICONEXCLAMATION");
			foreach(MessageBoxIcon messageBoxIcon in _arrayIcons.Skip(1)) {
				UiGlyph uiGlyph=UiMessageBoxLayout.GetIconGlyph(messageBoxIcon);
				foreach(int size in new[] { 32,40,48,64 }) {
					Assert.IsNotNull(FormUiMessageBox.GetNearestDesign(uiGlyph,size),uiGlyph+" has a design for "+size+" px");
				}
				Assert.AreEqual(32,FormUiMessageBox.GetNearestDesign(uiGlyph,32)!.Size,uiGlyph+": the 32 px design at 100%");
				Assert.AreEqual(48,FormUiMessageBox.GetNearestDesign(uiGlyph,48)!.Size,uiGlyph+": the 48 px design at 150%");
			}
		}

		[TestMethod]
		public void CopyText_InWindowsFormat() {
			string expected="---------------------------\r\nRetry\r\n---------------------------\r\nLine one\r\nLine two\r\n---------------------------\r\n"
				+"Yes   No   \r\n---------------------------\r\n";
			Assert.AreEqual(expected,UiMessageBoxLayout.GetCopyText("Retry","Line one\nLine two",MessageBoxButtons.YesNo));
		}

		[TestMethod]
		public void Wpf_TypesMapToTheSameButtonsIconsAndAnswers() {
			Assert.AreEqual(MessageBoxButtons.YesNoCancel,UiMessageBoxLayout.ToWinForms(System.Windows.MessageBoxButton.YesNoCancel));
			Assert.AreEqual(MessageBoxButtons.OKCancel,UiMessageBoxLayout.ToWinForms(System.Windows.MessageBoxButton.OKCancel));
			Assert.AreEqual(MessageBoxIcon.Warning,UiMessageBoxLayout.ToWinForms(System.Windows.MessageBoxImage.Exclamation));
			Assert.AreEqual(MessageBoxDefaultButton.Button2,
				UiMessageBoxLayout.ToDefaultButton(System.Windows.MessageBoxButton.YesNo,System.Windows.MessageBoxResult.No));
			Assert.AreEqual(MessageBoxDefaultButton.Button1,
				UiMessageBoxLayout.ToDefaultButton(System.Windows.MessageBoxButton.YesNo,System.Windows.MessageBoxResult.Cancel),"not a button: the first");
			Assert.AreEqual(System.Windows.MessageBoxResult.No,UiMessageBoxLayout.ToWpf(DialogResult.No));
			Assert.AreEqual(DialogResult.OK,UiMessageBoxLayout.ToWinForms(System.Windows.MessageBoxResult.OK));
		}

		[TestMethod]
		public void Layout_OneLineCentredOnTheIcon_LongTextWraps_TallTextScrolls() {
			Size sizeArea=new Size(1920,1040);
			Func<int,Size> funcOneLine=width => new Size(Math.Min(200,width),16);
			UiMessageBoxLayoutResult result=UiMessageBoxLayout.Compute(1f,true,funcOneLine,16,new[] { 20,20 },60,sizeArea,25);
			Assert.AreEqual(new Rectangle(12,12,32,32),result.RectangleIcon);
			Assert.AreEqual(12+(32-16)/2,result.RectangleText.Y,"one line: centred on the icon");
			Assert.AreEqual(12+32+12,result.RectangleText.X);
			Assert.IsFalse(result.IsScrolling);
			Rectangle rectangleLast=result.ArrayRectangleButtons.Last();
			Assert.AreEqual(result.SizeClient.Width-UiGrid.PAD,rectangleLast.Right,"the buttons end PAD from the right");
			Assert.AreEqual(result.SizeClient.Height-UiGrid.PAD,rectangleLast.Bottom,"and PAD from the bottom");
			Assert.AreEqual(UiGrid.DIALOG_GAP,rectangleLast.Left-result.ArrayRectangleButtons[0].Right,"one dialog gap apart");
			Assert.AreEqual(new Size(75,24),rectangleLast.Size,"the program's dialog button");
			//A long line wraps at the widest line.
			List<int> listWidths=new List<int>();
			Func<int,Size> funcLong=width => {
				listWidths.Add(width);
				return width>=5000 ? new Size(5000,16) : new Size(width,16*(5000/width+1));
			};
			result=UiMessageBoxLayout.Compute(1f,false,funcLong,16,new[] { 20 },0,sizeArea,25);
			Assert.AreEqual(UiMessageBoxLayout.WIDTH_TEXT_MAX,result.RectangleText.Width);
			Assert.AreEqual(12,result.RectangleText.X,"no icon: the text starts at the padding");
			CollectionAssert.Contains(listWidths,UiMessageBoxLayout.WIDTH_TEXT_MAX);
			//At 150% the widest line is 1.5 times as wide, within 60% of the working area.
			result=UiMessageBoxLayout.Compute(1.5f,false,funcLong,24,new[] { 20 },0,sizeArea,25);
			Assert.AreEqual(840,result.RectangleText.Width);
			result=UiMessageBoxLayout.Compute(1.5f,false,funcLong,24,new[] { 20 },0,new Size(1000,700),25);
			Assert.AreEqual(600,result.RectangleText.Width,"a small screen: 60% of its width");
			//A text taller than 60% of the working area scrolls in a field of that height, with room for the scroll bar.
			Func<int,Size> funcTall=width => new Size(Math.Min(width,400),2000);
			result=UiMessageBoxLayout.Compute(1f,true,funcTall,16,new[] { 20 },0,sizeArea,25);
			Assert.IsTrue(result.IsScrolling);
			Assert.AreEqual(624,result.RectangleText.Height);
			Assert.AreEqual(UiMessageBoxLayout.WIDTH_TEXT_MAX+25,result.RectangleText.Width);
			Assert.IsTrue(result.SizeClient.Height<sizeArea.Height,"the buttons stay on the screen");
			//A long caption widens the window so the title band holds it.
			result=UiMessageBoxLayout.Compute(1f,false,funcOneLine,16,new[] { 20 },500,sizeArea,25);
			Assert.AreEqual(500+UiMessageBoxLayout.WIDTH_TITLE_EXTRA,result.SizeClient.Width);
		}
		#endregion Rules

		#region The window, built
		[TestMethod]
		public void Window_EveryKindAndIcon_At100And150_PartsInPlace() {
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				foreach(float scale in new[] { 1f,1.5f }) {
					UiPlainFrame.FuncGetScaleForTest=form => scale;
					try {
						foreach(MessageBoxButtons messageBoxButtons in _arrayKinds) {
							foreach(MessageBoxIcon messageBoxIcon in _arrayIcons) {
								CheckBuilt(new UiMessageBoxRequest("A fictional notice for the check: the claim was sent.","Check",messageBoxButtons,
									messageBoxIcon,MessageBoxDefaultButton.Button2),scale);
							}
						}
						CheckBuilt(new UiMessageBoxRequest(string.Join(" ",Enumerable.Repeat("A long line of a fictional message that wraps.",30)),"",
							MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2),scale);
						CheckBuilt(new UiMessageBoxRequest(string.Join("\n",Enumerable.Repeat("A fictional line of a very long list.",400)),"Long list",
							MessageBoxButtons.OK,MessageBoxIcon.Information,MessageBoxDefaultButton.Button1),scale);
					}
					finally {
						UiPlainFrame.FuncGetScaleForTest=null;
					}
				}
			});
		}

		private static void CheckBuilt(UiMessageBoxRequest request,float scale) {
			using FormUiMessageBox form=new FormUiMessageBox(request);
			string name=request.Buttons+"/"+request.Icon+" at "+scale+": ";
			IntPtr handle=form.Handle;
			Assert.AreEqual(new IntPtr(1),GetProp(handle,FormUiMessageBox.PROPERTY_MARKER),name+"the marker property");
			UiMessageBoxLayoutResult result=form.LayOut();
			DialogResult[] arrayResults=UiMessageBoxLayout.GetButtonResults(request.Buttons);
			Assert.AreEqual(arrayResults.Length,form.Buttons.Length,name+"the buttons");
			Assert.AreSame(form.ButtonDefault,form.AcceptButton,name+"the default button is the AcceptButton");
			Assert.AreSame(form.Buttons[UiMessageBoxLayout.GetDefaultIndex(request.Buttons,request.DefaultButton)],form.ButtonDefault,name+"default");
			DialogResult dialogResultEscape=UiMessageBoxLayout.GetEscapeResult(request.Buttons);
			if(dialogResultEscape==DialogResult.None) {
				Assert.IsNull(form.CancelButton,name+"Esc does nothing");
				Assert.IsFalse(form.ControlBox,name+"no close box");
			}
			else {
				Assert.AreSame(form.Buttons[Array.IndexOf(arrayResults,dialogResultEscape)],form.CancelButton,name+"Esc's button");
				Assert.IsTrue(form.ControlBox,name+"a close box");
			}
			Assert.AreEqual(request.Icon!=MessageBoxIcon.None,form.ControlIcon.Visible || !form.ControlIcon.Bounds.IsEmpty,name+"the icon");
			Assert.AreEqual(AccessibleRole.Dialog,form.AccessibleRole,name);
			Assert.AreEqual(request.Text,form.ControlText.AccessibleName,name+"the text's accessible name");
			Rectangle rectangleClient=new Rectangle(Point.Empty,form.ClientSize);
			List<Rectangle> listParts=new List<Rectangle> { form.ControlText.Bounds };
			if(request.Icon!=MessageBoxIcon.None) {
				listParts.Add(form.ControlIcon.Bounds);
			}
			listParts.AddRange(form.Buttons.Select(x => x.Bounds));
			for(int i=0;i<listParts.Count;i++) {
				Assert.IsTrue(rectangleClient.Contains(listParts[i]),name+"part "+i+" inside the window: "+listParts[i]+" in "+rectangleClient);
				for(int j=i+1;j<listParts.Count;j++) {
					Assert.IsFalse(listParts[i].IntersectsWith(listParts[j]),name+"parts "+i+" and "+j+" apart");
				}
			}
			foreach(Button button in form.Buttons) {
				Size sizeText=TextRenderer.MeasureText(button.Text,form.Font);
				Assert.IsTrue(sizeText.Width<=button.Width-2*UiTheme.PADDING_BUTTON_TEXT*scale+1,name+button.Text+" fits its button");
				Assert.AreEqual((int)Math.Round(UiMessageBoxLayout.HEIGHT_BUTTON*scale),button.Height,name+"the button height");
			}
			if(!result.IsScrolling) {
				Size sizeText=TextRenderer.MeasureText(request.Text,form.Font,new Size(form.ControlText.Width,int.MaxValue),UiMessageBoxLayout.FLAGS_TEXT);
				Assert.IsTrue(sizeText.Height<=form.ControlText.Height && sizeText.Width<=form.ControlText.Width,name+"the text fits: "+sizeText+" in "
					+form.ControlText.Size);
			}
			Assert.AreEqual(UiTheme.FontBody.SizeInPoints*scale,form.Font.SizeInPoints,0.01,name+"the body token at the scale");
			Assert.AreEqual(UiTheme.GetColor(EnumUiColor.Surface).ToArgb(),form.BackColor.ToArgb(),name+"the window background token");
		}
		#endregion The window, built

		#region The window, shown
		[TestMethod]
		public void Shown_EnterEscAccessKeysCloseBoxAndIds_AnswerAsWindows() {
			//Enter presses the default button (No).
			Assert.AreEqual(DialogResult.No,ShowAndAnswer(MessageBoxButtons.YesNo,MessageBoxDefaultButton.Button2,hwnd => PostKey(hwnd,Keys.Enter)));
			//Esc answers Cancel where there is one, OK on an OK box.
			Assert.AreEqual(DialogResult.Cancel,ShowAndAnswer(MessageBoxButtons.YesNoCancel,MessageBoxDefaultButton.Button1,hwnd => PostKey(hwnd,Keys.Escape)));
			Assert.AreEqual(DialogResult.OK,ShowAndAnswer(MessageBoxButtons.OK,MessageBoxDefaultButton.Button1,hwnd => PostKey(hwnd,Keys.Escape)));
			//An access key without Alt.
			Assert.AreEqual(DialogResult.No,ShowAndAnswer(MessageBoxButtons.YesNo,MessageBoxDefaultButton.Button1,hwnd => PostMessage(hwnd,WM_CHAR,new IntPtr('n'),IntPtr.Zero)));
			//Yes/No: the close request and Esc do nothing; Windows' id answers.
			Assert.AreEqual(DialogResult.Yes,ShowAndAnswer(MessageBoxButtons.YesNo,MessageBoxDefaultButton.Button2,hwnd => {
				PostMessage(hwnd,WM_CLOSE,IntPtr.Zero,IntPtr.Zero);
				PostKey(hwnd,Keys.Escape);
				Thread.Sleep(300);
				Assert.IsTrue(IsWindow(hwnd) && IsWindowVisible(hwnd),"still up after a close request and Esc");
				PostMessage(hwnd,WM_COMMAND,new IntPtr(UiMessageBoxLayout.IDYES),IntPtr.Zero);
			}));
			//The close request on an OK/Cancel box answers Cancel; IDCANCEL on an OK box answers OK.
			Assert.AreEqual(DialogResult.Cancel,ShowAndAnswer(MessageBoxButtons.OKCancel,MessageBoxDefaultButton.Button1,hwnd => PostMessage(hwnd,WM_CLOSE,IntPtr.Zero,IntPtr.Zero)));
			Assert.AreEqual(DialogResult.OK,ShowAndAnswer(MessageBoxButtons.OK,MessageBoxDefaultButton.Button1,
				hwnd => PostMessage(hwnd,WM_COMMAND,new IntPtr(UiMessageBoxLayout.IDCANCEL),IntPtr.Zero)));
			//A button pressed by BM_CLICK, as the WindowChecks harness presses them.
			Assert.AreEqual(DialogResult.Retry,ShowAndAnswer(MessageBoxButtons.RetryCancel,MessageBoxDefaultButton.Button2,hwnd => {
				IntPtr hwndButton=FindChild(hwnd,"&Retry");
				Assert.AreNotEqual(IntPtr.Zero,hwndButton,"the Retry button's window");
				PostMessage(hwndButton,BM_CLICK,IntPtr.Zero,IntPtr.Zero);
			}));
		}

		[TestMethod]
		public void Shown_FromAWorkerThread_AnswersAndHasNoOwner() {
			DialogResult dialogResult=DialogResult.None;
			string caption="Worker "+Guid.NewGuid().ToString("N");
			Thread thread=new Thread(() => dialogResult=UiMessageBox.Show("A fictional notice from a worker thread.",caption,MessageBoxButtons.OKCancel));
			thread.SetApartmentState(ApartmentState.MTA);
			thread.IsBackground=true;
			thread.Start();
			IntPtr hwnd=WaitForBox(caption);
			Assert.AreEqual(IntPtr.Zero,GetWindow(hwnd,GW_OWNER),"no owner, as Windows' box from a worker thread");
			PostMessage(hwnd,WM_COMMAND,new IntPtr(UiMessageBoxLayout.IDOK),IntPtr.Zero);
			Assert.IsTrue(thread.Join(TimeSpan.FromSeconds(20)),"the call returned");
			Assert.AreEqual(DialogResult.OK,dialogResult);
		}

		[TestMethod]
		public void Shown_WpfTypes_ReturnWpfAnswers() {
			System.Windows.MessageBoxResult messageBoxResult=System.Windows.MessageBoxResult.None;
			string caption="Wpf "+Guid.NewGuid().ToString("N");
			StaRunner.Run(() => {
				Thread threadAnswer=new Thread(() => {
					IntPtr hwnd=WaitForBox(caption);
					PostKey(hwnd,Keys.Enter);
				});
				threadAnswer.IsBackground=true;
				threadAnswer.Start();
				messageBoxResult=UiMessageBox.Show("A fictional question.",caption,System.Windows.MessageBoxButton.YesNo,System.Windows.MessageBoxImage.Question,
					System.Windows.MessageBoxResult.No);
			},TimeSpan.FromSeconds(60));
			Assert.AreEqual(System.Windows.MessageBoxResult.No,messageBoxResult,"Enter on the default button, No");
		}

		[TestMethod]
		public void Routing_ODMessageBoxMsgBoxAndTheProgramsClass_ShowTheThemedBox() {
			//ODMessageBox with the default button (Claims to Send's Retry shape): Enter answers No.
			Assert.AreEqual(DialogResult.No,ShowWith(caption => ODMessageBox.Show("A fictional claim may already be with the payer. Send it again?",
				caption,MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2),hwnd => PostKey(hwnd,Keys.Enter)));
			//ODMessageBox with WPF's types, as a call in a namespace that imports System.Windows: Esc answers Cancel.
			Assert.AreEqual(System.Windows.MessageBoxResult.Cancel,ShowWith(caption => ODMessageBox.Show("A fictional notice.",caption,
				System.Windows.MessageBoxButton.OKCancel),hwnd => PostKey(hwnd,Keys.Escape)));
			//MsgBox (WpfControlsOD): Yes.
			Assert.IsTrue(ShowWith(caption => OpenPmsDental.MsgBox.Show(OpenPmsDental.MsgBoxButtons.YesNo,"A fictional question.",caption),
				hwnd => PostMessage(hwnd,WM_COMMAND,new IntPtr(UiMessageBoxLayout.IDYES),IntPtr.Zero)));
			//The program's namespace class, moved to WpfControlsOD: OK.
			Assert.AreEqual(DialogResult.OK,ShowWith(caption => OpenPmsDental.MessageBox.Show("A fictional notice.",caption),hwnd => PostKey(hwnd,Keys.Enter)));
		}

		///<summary>Shows a YesNo-style box of the kind on an STA thread, runs actionAnswer on its window from another thread, and returns the answer.</summary>
		private static DialogResult ShowAndAnswer(MessageBoxButtons messageBoxButtons,MessageBoxDefaultButton messageBoxDefaultButton,Action<IntPtr> actionAnswer) {
			return ShowWith(caption => UiMessageBox.Show(null,"A fictional question for the check.",caption,messageBoxButtons,MessageBoxIcon.Question,
				messageBoxDefaultButton),actionAnswer);
		}

		///<summary>Runs funcShow with a unique caption on an STA thread, runs actionAnswer on the themed box with that caption (found by its marker)
		///from another thread, and returns what funcShow returned. Fails when no themed box shows.</summary>
		private static T ShowWith<T>(Func<string,T> funcShow,Action<IntPtr> actionAnswer) {
			T result=default!;
			Exception? exceptionAnswer=null;
			string caption="Check "+Guid.NewGuid().ToString("N");
			StaRunner.Run(() => {
				Thread threadAnswer=new Thread(() => {
					try {
						IntPtr hwnd=WaitForBox(caption);
						Thread.Sleep(200);
						actionAnswer(hwnd);
					}
					catch(Exception ex) {//carried to the test thread
						exceptionAnswer=ex;
						IntPtr hwnd=FindBox(caption);
						if(hwnd!=IntPtr.Zero) {
							PostMessage(hwnd,WM_COMMAND,new IntPtr(UiMessageBoxLayout.IDCANCEL),IntPtr.Zero);
							PostMessage(hwnd,WM_COMMAND,new IntPtr(UiMessageBoxLayout.IDNO),IntPtr.Zero);
						}
					}
				});
				threadAnswer.IsBackground=true;
				threadAnswer.Start();
				result=funcShow(caption);
				threadAnswer.Join(TimeSpan.FromSeconds(10));
			},TimeSpan.FromSeconds(60));
			if(exceptionAnswer!=null) {
				throw new AssertFailedException(exceptionAnswer.Message,exceptionAnswer);
			}
			return result;
		}

		private static void PostKey(IntPtr hwnd,Keys keys) {
			PostMessage(hwnd,WM_KEYDOWN,new IntPtr((int)keys),IntPtr.Zero);
			PostMessage(hwnd,WM_KEYUP,new IntPtr((int)keys),new IntPtr(unchecked((int)0xC0000001)));
		}

		private static IntPtr WaitForBox(string caption) {
			Stopwatch stopwatch=Stopwatch.StartNew();
			while(stopwatch.Elapsed<TimeSpan.FromSeconds(20)) {
				IntPtr hwnd=FindBox(caption);
				if(hwnd!=IntPtr.Zero && IsWindowVisible(hwnd)) {
					return hwnd;
				}
				Thread.Sleep(50);
			}
			throw new AssertFailedException("The themed message box "+caption+" did not show.");
		}

		///<summary>The themed message box of this process with the caption (the marker property), or zero.</summary>
		private static IntPtr FindBox(string caption) {
			int processId=Process.GetCurrentProcess().Id;
			IntPtr hwndFound=IntPtr.Zero;
			EnumWindows((hwnd,lParam) => {
				GetWindowThreadProcessId(hwnd,out int processIdWindow);
				if(processIdWindow==processId && GetProp(hwnd,FormUiMessageBox.PROPERTY_MARKER)!=IntPtr.Zero && GetText(hwnd)==caption) {
					hwndFound=hwnd;
					return false;
				}
				return true;
			},IntPtr.Zero);
			return hwndFound;
		}

		private static IntPtr FindChild(IntPtr hwndParent,string text) {
			IntPtr hwndFound=IntPtr.Zero;
			EnumChildWindows(hwndParent,(hwnd,lParam) => {
				if(GetText(hwnd)==text) {
					hwndFound=hwnd;
					return false;
				}
				return true;
			},IntPtr.Zero);
			return hwndFound;
		}

		private static string GetText(IntPtr hwnd) {
			StringBuilder stringBuilder=new StringBuilder(512);
			GetWindowText(hwnd,stringBuilder,stringBuilder.Capacity);
			return stringBuilder.ToString();
		}
		#endregion The window, shown

		#region Win32
		private const int WM_CLOSE=0x0010;
		private const int WM_KEYDOWN=0x0100;
		private const int WM_KEYUP=0x0101;
		private const int WM_CHAR=0x0102;
		private const int WM_COMMAND=0x0111;
		private const int BM_CLICK=0x00F5;
		private const uint GW_OWNER=4;
		private delegate bool EnumWindowsProc(IntPtr hwnd,IntPtr lParam);
		[DllImport("user32.dll")]
		private static extern bool EnumWindows(EnumWindowsProc enumWindowsProc,IntPtr lParam);
		[DllImport("user32.dll")]
		private static extern bool EnumChildWindows(IntPtr hwndParent,EnumWindowsProc enumWindowsProc,IntPtr lParam);
		[DllImport("user32.dll")]
		private static extern uint GetWindowThreadProcessId(IntPtr hwnd,out int processId);
		[DllImport("user32.dll",CharSet=CharSet.Unicode)]
		private static extern IntPtr GetProp(IntPtr hwnd,string name);
		[DllImport("user32.dll",CharSet=CharSet.Unicode)]
		private static extern int GetWindowText(IntPtr hwnd,StringBuilder stringBuilder,int maxCount);
		[DllImport("user32.dll")]
		private static extern bool PostMessage(IntPtr hwnd,int msg,IntPtr wParam,IntPtr lParam);
		[DllImport("user32.dll")]
		private static extern bool IsWindow(IntPtr hwnd);
		[DllImport("user32.dll")]
		private static extern bool IsWindowVisible(IntPtr hwnd);
		[DllImport("user32.dll")]
		private static extern IntPtr GetWindow(IntPtr hwnd,uint cmd);
		#endregion Win32
	}
}
