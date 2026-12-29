// SCRIBE-8b (docs/specs/scribe-orders-documents-visits.md, section 3; docs/port-notes/SCRIBE-8.md, "The red bar"): while a visit is recorded every window of the
// program has its red bar: real windows of each kind the program has (its WinForms and WPF frames, plain forms, message boxes, Windows' own dialogs, a
// progress window of another thread), blocking, beside each other and alone, opened before and while it records, on the screen's edges, maximised,
// minimised, made anew. A window without one fails here. Proven too: a bar lies over nothing of its window and hangs over no edge of the screen; every
// window is back where it was, and no bar is left, when the recording ends, also after a window threw; and while nothing is recorded there is none.
// The windows are real, and nearly transparent, so nobody at the computer sees them. No database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api.Speech;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class VisitBarsTests {
		private const double _opacity=0.012;
		private static readonly VisitIndicator _indicator=new VisitIndicator(true,12,"Jane Sample",new TimeSpan(0,12,41),false,"");
		private static readonly VisitBarButton[] _arrayButtons={ VisitBarButton.Stop,VisitBarButton.Pause };

		///<summary>These tests compare the places of windows to the pixel. Windows converts them for a process that it shows as at 100% on a scaled screen, and not always back to the same.</summary>
		[TestInitialize]
		public void SkipWithoutTruePixels() {
			using Graphics g=Graphics.FromHwnd(IntPtr.Zero);
			IntPtr hdc=g.GetHdc();
			try {
				if(GetDeviceCaps(hdc,HORZRES)!=GetDeviceCaps(hdc,DESKTOPHORZRES)) {
					Assert.Inconclusive("The screen is scaled, and Windows gives this process other pixels than the screen's: run-tests.ps1 -ScreenDpi runs these tests here.");
				}
			}
			finally {
				g.ReleaseHdc(hdc);
			}
		}

		///<summary>The screen's width as the process sees it, and as it is.</summary>
		private const int HORZRES=8;
		private const int DESKTOPHORZRES=118;

		[DllImport("gdi32.dll")]
		private static extern int GetDeviceCaps(IntPtr hdc,int index);

		///<summary>The program's own frame, as most of its windows.</summary>
		private class SampleForm:FormODBase {
			public SampleForm(int width=600,int height=400) {
				Controls.Clear();
				ClientSize=new Size(width,height);
				InitializeLayoutManager();
				Text="Sample Window";
				Opacity=_opacity;
				ShowInTaskbar=false;
			}
		}

		private sealed class SampleFrm:FrmODBase {
			public SampleFrm() {
				Width=500;
				Height=300;
				Text="Sample WPF Window";
				Content=new System.Windows.Controls.Grid();
				Load+=(sender,e) => Frame.Opacity=_opacity;
			}

			public FormFrame Frame {
				get {
					return (FormFrame)typeof(FrmODBase).GetField("_formFrame",System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
						| System.Reflection.BindingFlags.Public)!.GetValue(this)!;
				}
			}
		}

		///<summary>The bars over the test's windows alone, on an STA thread; every window opened is closed after it.</summary>
		private static void Run(Action<VisitBars> action,Func<TimeSpan>? funcNow=null) {
			IconRendererTests.RunSta(() => {
				NoDatabaseGuard.Install();
				VisitBar.OpacityForTests=3;
				VisitBars.FuncIsWindowForTests=x => NativeMethods.GetLayeredWindowAttributes(x,out _,out byte alpha,out uint flags) && (flags & 2)!=0 && alpha<=10;
				List<string> listLog=new List<string>();
				VisitBars visitBars=new VisitBars(listLog.Add,funcNow);
				try {
					action(visitBars);
				}
				catch(AssertFailedException ex) when(listLog.Count>0) {
					throw new AssertFailedException(ex.Message+"\nThe bars' log: "+string.Join("\n",listLog),ex);
				}
				finally {
					visitBars.Dispose();
					foreach(Form form in Application.OpenForms.Cast<Form>().ToList()) {
						form.Close();
						form.Dispose();
					}
					VisitBars.FuncIsWindowForTests=null;
					VisitBar.OpacityForTests=255;
				}
				Assert.AreEqual(0,listLog.Count,string.Join("\n",listLog));
				Assert.AreEqual(0,GetBars().Count,"No bar is left.");
			});
		}

		private static void Pump(int milliseconds=60) {
			Stopwatch stopwatch=Stopwatch.StartNew();
			do {
				Application.DoEvents();
				Thread.Sleep(5);
			} while(stopwatch.ElapsedMilliseconds<milliseconds);
		}

		///<summary>Every bar there is in the process, found among Windows' windows.</summary>
		private static List<VisitBar> GetBars() {
			List<VisitBar> listBars=new List<VisitBar>();
			NativeMethods.EnumThreadWindows(NativeMethods.GetCurrentThreadId(),(handle,lParam) => {
				if(Control.FromHandle(handle) is VisitBar visitBar) {
					listBars.Add(visitBar);
				}
				return true;
			},IntPtr.Zero);
			return listBars;
		}

		private static Rectangle GetRectangle(IntPtr handle) {
			NativeMethods.GetWindowRect(handle,out NativeMethods.RECT rect);
			return Rectangle.FromLTRB(rect.Left,rect.Top,rect.Right,rect.Bottom);
		}

		///<summary>The window has its bar, on the screen, over nothing of the window, and the window is whole on the screen.</summary>
		private static VisitBar AssertBar(VisitBars visitBars,IntPtr handle,string name,bool isInTitle=false) {
			VisitBar? visitBar=visitBars.Find(handle);
			Assert.IsNotNull(visitBar,name+" has no bar.");
			Assert.IsTrue(NativeMethods.IsWindowVisible(visitBar.Handle),name+": its bar is not shown.");
			Rectangle rectangleBar=GetRectangle(visitBar.Handle);
			Rectangle rectangleWindow=GetRectangle(handle);
			Rectangle area=Screen.FromHandle(handle).WorkingArea;
			Assert.IsTrue(area.Contains(rectangleBar),name+": the bar "+rectangleBar+" is not on the screen "+area);
			int overhang=VisitBarPlace.GetOverhang(rectangleWindow,area);
			if(!isInTitle) {
				Assert.AreEqual(rectangleWindow.Top+overhang,rectangleBar.Bottom,name+": the bar stands on the window's top edge, "+rectangleBar+", "+rectangleWindow);
			}
			Assert.IsTrue(rectangleBar.Left<=Math.Max(area.Left,rectangleWindow.Left+16) && rectangleBar.Right>=Math.Min(area.Right,rectangleWindow.Right-16),
				name+": across the whole window, "+rectangleBar+", "+rectangleWindow);
			Assert.IsTrue(visitBar.Width>=visitBar.WidthNeeded || rectangleBar.Width==area.Width,name+": its text and buttons fit.");
			Assert.AreEqual(_indicator.Text,visitBar.Indicator.Text);
			Assert.IsTrue(NativeMethods.IsWindowEnabled(visitBar.Handle),name+": its buttons work.");
			return visitBar;
		}

		private static void Show(VisitBars visitBars) {
			visitBars.Show(_indicator,_arrayButtons);
		}

		[TestMethod]
		public void EveryKindOfWindow_HasItsBar_OpenedBefore_AndWhileItRecords_AndNoneAfter() {
			Run(visitBars => {
				List<(string name,Func<IntPtr> funcOpen)> listKinds=new List<(string,Func<IntPtr>)> {
					("The program's WinForms window",() => ShowForm(new SampleForm())),
					("A plain form",() => ShowForm(new Form { Text="Plain",Opacity=_opacity,ShowInTaskbar=false,Size=new Size(700,300) })),
					("A form without a border",() => ShowForm(new Form { FormBorderStyle=FormBorderStyle.None,Opacity=_opacity,ShowInTaskbar=false,Size=new Size(700,300) })),
					("The program's message box",() => ShowForm(new CodeBase.MsgBoxCopyPaste("A message.") { Opacity=_opacity,ShowInTaskbar=false })),
					("A window on top of all",() => ShowForm(new SampleForm { TopMost=true })),
					("The program's WPF window",() => {
						SampleFrm sampleFrm=new SampleFrm();
						sampleFrm.Show();
						return sampleFrm.Frame.Handle;
					}),
					("Windows' own dialog",() => NativeDialog.Open(new Rectangle(300,300,330,160))),
				};
				List<(string name,IntPtr handle,Rectangle rectangle)> listBefore=listKinds.Select(x => {
					IntPtr handle=x.funcOpen();
					Pump(20);
					return (x.name,handle,GetRectangle(handle));
				}).ToList();
				Assert.AreEqual(0,GetBars().Count,"Nothing is recorded: no bar.");
				Show(visitBars);
				foreach((string name,IntPtr handle,Rectangle rectangle) in listBefore) {
					AssertBar(visitBars,handle,name+", open before");
				}
				List<(string name,IntPtr handle)> listDuring=listKinds.Select(x => (x.name,x.funcOpen())).ToList();
				Pump(200);//Windows' event alone, with no tick of the recording
				foreach((string name,IntPtr handle) in listDuring) {
					AssertBar(visitBars,handle,name+", opened while it records");
				}
				Assert.AreEqual("",visitBars.Look());
				Assert.IsFalse(Application.OpenForms.Cast<Form>().Any(x => x.GetType().Name.Contains("VisitBar")),"The program's list of its forms has no bar.");
				visitBars.Show(VisitIndicator.None,Array.Empty<VisitBarButton>());
				Assert.AreEqual(0,GetBars().Count);
				foreach((string name,IntPtr handle,Rectangle rectangle) in listBefore) {
					Assert.AreEqual(rectangle,GetRectangle(handle),name+" is where it was.");
				}
				NativeDialog.CloseAll();
			});
		}

		private static IntPtr ShowForm(Form form) {
			form.Show();
			return form.Handle;
		}

		///<summary>The other copy's: with no buttons, on every window, and gone with the recording.</summary>
		[TestMethod]
		public void RecordedByAnotherCopy_EveryWindowSaysSo_WithoutButtons() {
			Run(visitBars => {
				using SampleForm sampleForm=new SampleForm();
				sampleForm.Show();
				visitBars.Show(VisitIndicator.Elsewhere,Array.Empty<VisitBarButton>());
				VisitBar visitBar=visitBars.Find(sampleForm.Handle)!;
				Assert.IsTrue(NativeMethods.IsWindowVisible(visitBar.Handle));
				Assert.AreEqual(0,visitBar.Buttons.Count);
				Assert.AreEqual(VisitTexts.RecordedElsewhere+" "+VisitTexts.RecordedElsewhereNotice,visitBar.AccessibleName);
				visitBars.Show(VisitIndicator.None,Array.Empty<VisitBarButton>());
				Assert.AreEqual(0,GetBars().Count);
			});
		}

		[TestMethod]
		public void BlockingWindows_HaveTheirs_AndTheBarsBehindStillWork() {
			Run(visitBars => {
				using SampleForm formMain=new SampleForm(900,500);
				formMain.Show();
				Show(visitBars);
				bool isSeen=false;
				Exception exceptionTimer=null;
				int countPressed=0;
				visitBars.Pressed+=x => countPressed++;
				using SampleForm formModal=new SampleForm(400,250);
				using System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer { Interval=250 };
				timer.Tick+=(sender,e) => {
					timer.Stop();
					try {
						Show(visitBars);
						Assert.IsFalse(NativeMethods.IsWindowEnabled(formMain.Handle),"The window behind is blocked.");
						AssertBar(visitBars,formModal.Handle,"The blocking window");
						VisitBar visitBar=AssertBar(visitBars,formMain.Handle,"The window behind it");
						Press(visitBar,VisitBarButton.Stop);
						Assert.AreEqual(1,countPressed,"Stop is one click away behind a blocking window too.");
						isSeen=true;
					}
					catch(Exception ex) {
						exceptionTimer=ex;//thrown in a timer it would open a message box and hang the run
					}
					finally {
						formModal.Close();
					}
				};
				timer.Start();
				formModal.ShowDialog(formMain);
				if(exceptionTimer!=null) {
					System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(exceptionTimer).Throw();
				}
				Assert.IsTrue(isSeen);
				Pump();
				Show(visitBars);
				Assert.IsNull(visitBars.Find(formModal.IsHandleCreated ? formModal.Handle : new IntPtr(-1)));
				Assert.AreEqual(1,GetBars().Count);
				Assert.IsTrue(NativeMethods.IsWindowEnabled(formMain.Handle));
			});
		}

		///<summary>Windows takes no click on, and the bars do not count as seen, what a window of another program lies over, an invisible one of Windows' own included (its file
		///picker's covers the whole screen): then the test can say nothing.</summary>
		private static void SkipWhenCovered(Control control) {
			IntPtr handle=NativeMethods.WindowFromPoint(control.PointToScreen(new Point(control.Width/2,control.Height/2)));
			if(NativeMethods.GetWindowThreadProcessId(handle,out uint processId)!=0 && processId!=Environment.ProcessId) {
				using Process process=Process.GetProcessById((int)processId);
				Assert.Inconclusive("A window of "+process.ProcessName+" lies over the test's windows.");
			}
		}

		///<summary>As the mouse does it: the messages of a click at the button's middle.</summary>
		private static void Press(VisitBar visitBar,VisitBarButton visitBarButton) {
			Control control=visitBar.Controls.Cast<Control>().Single(x => x.Name=="but"+visitBarButton);
			SkipWhenCovered(control);
			IntPtr lParam=new IntPtr((control.Height/2<<16) | (control.Width/2));
			NativeMethods.SendMessage(control.Handle,0x0201,new IntPtr(1),lParam);
			NativeMethods.SendMessage(control.Handle,0x0202,IntPtr.Zero,lParam);
		}

		[TestMethod]
		public void Bar_IsNotClosed_NorActivated_AndItsButtonsAndTextAreClicked() {
			Run(visitBars => {
				using SampleForm sampleForm=new SampleForm();
				sampleForm.Show();
				Show(visitBars);
				VisitBar visitBar=visitBars.Find(sampleForm.Handle)!;
				NativeMethods.SendMessage(visitBar.Handle,0x0010,IntPtr.Zero,IntPtr.Zero);//WM_CLOSE
				AssertBar(visitBars,sampleForm.Handle,"After a Close");
				Assert.AreEqual(3,(int)NativeMethods.SendMessage(visitBar.Handle,0x0021,IntPtr.Zero,IntPtr.Zero),"MA_NOACTIVATE");
				List<string> listDone=new List<string>();
				visitBars.Pressed+=x => listDone.Add(x.ToString());
				visitBars.Opened+=() => listDone.Add("Opened");
				Press(visitBar,VisitBarButton.Pause);
				Press(visitBar,VisitBarButton.Stop);
				NativeMethods.SendMessage(visitBar.Handle,0x0201,new IntPtr(1),new IntPtr(0x00100010));
				NativeMethods.SendMessage(visitBar.Handle,0x0202,IntPtr.Zero,new IntPtr(0x00100010));
				CollectionAssert.AreEqual(new[] { "Pause","Stop","Opened" },listDone);
				visitBars.Show(new VisitIndicator(true,12,"Jane Sample",new TimeSpan(0,12,41),true,VisitTexts.Paused),new[] { VisitBarButton.Stop,VisitBarButton.Resume });
				CollectionAssert.AreEqual(new[] { VisitBarButton.Stop,VisitBarButton.Resume },visitBar.Buttons.ToArray());
				Assert.AreEqual("Paused, not recording this visit: Jane Sample, 12:41",visitBar.AccessibleName);
			});
		}

		[TestMethod]
		public void WindowWithNoRoomAboveIt_MakesRoom_AndGoesBack() {
			Run(visitBars => {
				Rectangle area=Screen.PrimaryScreen!.WorkingArea;
				using SampleForm formMaximized=new SampleForm { WindowState=FormWindowState.Maximized };
				formMaximized.Show();
				using SampleForm formTop=new SampleForm { StartPosition=FormStartPosition.Manual };
				formTop.Show();
				formTop.Location=new Point(area.Left+200,area.Top);
				using SampleForm formTall=new SampleForm();
				formTall.Show();
				formTall.Bounds=new Rectangle(area.Left+300,area.Top,700,area.Height+8);//snapped to a half: as high as the screen
				Pump();
				Rectangle rectangleMaximized=GetRectangle(formMaximized.Handle);
				Rectangle rectangleTop=GetRectangle(formTop.Handle);
				Rectangle rectangleTall=GetRectangle(formTall.Handle);
				Show(visitBars);
				foreach((Form form,string name) in new[] { ((Form)formMaximized,"Maximised"),(formTop,"At the top"),(formTall,"As high as the screen") }) {
					AssertBar(visitBars,form.Handle,name);
					Assert.IsTrue(GetRectangle(form.Handle).Bottom<=area.Bottom+16,name+": its foot is still on the screen.");
				}
				Assert.AreEqual(FormWindowState.Maximized,formMaximized.WindowState);
				Assert.AreEqual(rectangleTop.Size,GetRectangle(formTop.Handle).Size,"With room below it is moved, not made smaller.");
				Assert.AreEqual("",visitBars.Look());
				//Dragged away from the top it has its whole height again; dragged to the top it stops under its bar.
				formTall.Location=new Point(area.Left+320,area.Top+60);
				Assert.AreEqual(rectangleTall.Height,GetRectangle(formTall.Handle).Height);
				formTop.Location=new Point(area.Left+240,area.Top+5);
				AssertBar(visitBars,formTop.Handle,"Dragged to the top");
				formTop.WindowState=FormWindowState.Maximized;
				AssertBar(visitBars,formTop.Handle,"Maximised while it records");
				formTop.WindowState=FormWindowState.Normal;
				AssertBar(visitBars,formTop.Handle,"And back");
				visitBars.Show(VisitIndicator.None,Array.Empty<VisitBarButton>());
				Assert.AreEqual(rectangleMaximized,GetRectangle(formMaximized.Handle));
				Assert.AreEqual(FormWindowState.Maximized,formMaximized.WindowState);
			});
		}

		[TestMethod]
		public void WindowMinimisedWhenItEnds_IsPutBackToo() {
			Run(visitBars => {
				Rectangle area=Screen.PrimaryScreen!.WorkingArea;
				using SampleForm formTop=new SampleForm { StartPosition=FormStartPosition.Manual };
				formTop.Show();
				formTop.Location=new Point(area.Left+200,area.Top);
				using SampleForm formTall=new SampleForm();
				formTall.Show();
				formTall.Bounds=new Rectangle(area.Left+300,area.Top,700,area.Height+8);
				using SampleForm formElsewhere=new SampleForm { StartPosition=FormStartPosition.Manual };//it never had to move
				formElsewhere.Show();
				formElsewhere.Location=new Point(area.Left+400,area.Top+200);
				Pump();
				SampleForm[] arrayForms={ formTop,formTall,formElsewhere };
				Rectangle[] arrayBefore=arrayForms.Select(x => GetRectangle(x.Handle)).ToArray();
				Show(visitBars);
				Assert.AreNotEqual(arrayBefore[0],GetRectangle(formTop.Handle));
				foreach(SampleForm sampleForm in arrayForms) {
					sampleForm.WindowState=FormWindowState.Minimized;
				}
				Pump();
				Show(visitBars);
				visitBars.Show(VisitIndicator.None,Array.Empty<VisitBarButton>());
				Assert.IsTrue(arrayForms.All(x => x.WindowState==FormWindowState.Minimized),"They stay minimised.");
				for(int i=0;i<arrayForms.Length;i++) {
					arrayForms[i].WindowState=FormWindowState.Normal;
					Pump();
					Assert.AreEqual(arrayBefore[i],GetRectangle(arrayForms[i].Handle),"Window "+i);
				}
			});
		}

		///<summary>Windows tells of every control that is shown, too: a window with hundreds of them is looked for once.</summary>
		[TestMethod]
		public void WindowWithHundredsOfControls_IsLookedForOnce() {
			Run(visitBars => {
				using SampleForm formMain=new SampleForm();
				formMain.Show();
				Show(visitBars);
				Pump(200);
				int countBefore=visitBars.CountLooks;
				using Form formMany=new Form { Text="Many Controls",Opacity=_opacity,ShowInTaskbar=false,Size=new Size(700,300) };
				List<Label> listLabels=Enumerable.Range(0,300).Select(x => new Label { Bounds=new Rectangle(x%30*20,x/30*20+40,18,18) }).ToList();
				listLabels.ForEach(formMany.Controls.Add);
				formMany.Show();
				Pump(200);
				AssertBar(visitBars,formMany.Handle,"The window with many controls");
				int count=visitBars.CountLooks-countBefore;
				Assert.IsTrue(count<=5,"All windows were looked at "+count+" times.");
				countBefore=visitBars.CountLooks;
				foreach(Label label in listLabels) {
					label.Visible=false;
					label.Visible=true;
				}
				Pump(200);
				Assert.AreEqual(0,visitBars.CountLooks-countBefore,"Controls alone are no window.");
			});
		}

		private delegate IntPtr WindowProc(IntPtr hWnd,uint msg,IntPtr wParam,IntPtr lParam);

		///<summary>Windows' own dialogs, a theme or a screen reader's helper can put a procedure of their own before the seat's after it was put there. It
		///keeps working when the recording ends, and the window with it.</summary>
		[TestMethod]
		public void WindowSubclassedByOthersMeanwhile_WorksOnAfterItEnds() {
			Run(visitBars => {
				IntPtr handle=NativeDialog.Open(new Rectangle(300,300,330,160));
				Show(visitBars);
				AssertBar(visitBars,handle,"The dialog");
				int countSeen=0;
				IntPtr procBefore=IntPtr.Zero;
				WindowProc windowProc=(hWnd,msg,wParam,lParam) => {
					countSeen++;
					return NativeMethods.CallWindowProc(procBefore,hWnd,msg,wParam,lParam);
				};
				IntPtr procOther=Marshal.GetFunctionPointerForDelegate(windowProc);
				procBefore=NativeMethods.SetWindowLongPtr(handle,-4,procOther);
				visitBars.Show(VisitIndicator.None,Array.Empty<VisitBarButton>());
				Assert.AreEqual(procOther,NativeMethods.GetWindowLongPtr(handle,-4),"The other's procedure is still there.");
				countSeen=0;
				NativeMethods.SendMessage(handle,0x0400,IntPtr.Zero,IntPtr.Zero);//DM_GETDEFID, which the dialog's own procedure answers
				Assert.AreEqual(1,countSeen);
				Show(visitBars);//the next visit
				AssertBar(visitBars,handle,"The dialog, once more");
				visitBars.Show(VisitIndicator.None,Array.Empty<VisitBarButton>());
				GC.Collect();
				GC.WaitForPendingFinalizers();
				NativeMethods.SendMessage(handle,0x0400,IntPtr.Zero,IntPtr.Zero);
				Assert.AreEqual(procOther,NativeMethods.GetWindowLongPtr(handle,-4));
				NativeDialog.CloseAll();
				GC.KeepAlive(windowProc);
			});
		}

		///<summary>The real one, of Windows: open when a recording ends, and closed after it by its own Cancel.</summary>
		[TestMethod]
		public void WindowsOwnFileWindow_OpenWhenItEnds_StillWorks() {
			Run(visitBars => {
				using SampleForm formMain=new SampleForm();
				formMain.Show();
				Show(visitBars);
				using OpenFileDialog openFileDialog=new OpenFileDialog { Title="Example File Window",InitialDirectory=System.IO.Path.GetTempPath() };
				string problem="It was not seen.";
				IntPtr handle=IntPtr.Zero;
				int step=0;
				using System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer { Interval=300 };
				timer.Tick+=(sender,e) => {
					try {
						if(handle==IntPtr.Zero) {
							handle=NativeMethods.FindWindow("#32770","Example File Window");
							if(handle==IntPtr.Zero) {
								return;
							}
							NativeMethods.SetWindowLongPtr(handle,-20,new IntPtr(NativeMethods.GetWindowLongPtr(handle,-20).ToInt64()|0x80000));//WS_EX_LAYERED: nobody is to see it
							NativeMethods.SetLayeredWindowAttributes(handle,0,3,2);
							return;
						}
						step++;
						if(step==1) {
							Show(visitBars);
							problem=visitBars.Find(handle)==null ? "It has no bar." : "It did not close.";
						}
						else if(step==2) {
							visitBars.Show(VisitIndicator.None,Array.Empty<VisitBarButton>());
						}
						else if(step==3) {
							NativeMethods.PostMessage(handle,0x0111,new IntPtr(2),IntPtr.Zero);//IDCANCEL
						}
						else if(step==10) {
							NativeMethods.PostMessage(handle,0x0010,IntPtr.Zero,IntPtr.Zero);
						}
						else if(step==15) {
							NativeMethods.EndDialog(handle,IntPtr.Zero);
						}
					}
					catch(Exception ex) {
						problem=ex.ToString();
						timer.Stop();
						NativeMethods.EndDialog(handle,IntPtr.Zero);
					}
				};
				timer.Start();
				DialogResult dialogResult=openFileDialog.ShowDialog(formMain);
				timer.Stop();
				if(step>=3 && step<10) {
					problem="";
				}
				Assert.AreEqual("",problem);
				Assert.AreEqual(DialogResult.Cancel,dialogResult);
				Assert.IsTrue(NativeMethods.IsWindowEnabled(formMain.Handle));
			});
		}

		[TestMethod]
		public void WindowThatCannotGetSmaller_HasItInItsTitle_ClearOfItsButtons() {
			Run(visitBars => {
				Rectangle area=Screen.PrimaryScreen!.WorkingArea;
				using SampleForm sampleForm=new SampleForm();
				sampleForm.Show();
				sampleForm.Bounds=new Rectangle(area.Left+100,area.Top,900,area.Height);
				sampleForm.MinimumSize=sampleForm.Size;
				Pump();
				Rectangle rectangle=GetRectangle(sampleForm.Handle);
				Show(visitBars);
				Show(visitBars);
				VisitBar visitBar=visitBars.Find(sampleForm.Handle)!;
				Rectangle rectangleBar=GetRectangle(visitBar.Handle);
				Assert.AreEqual(rectangle,GetRectangle(sampleForm.Handle),"It keeps its place and size.");
				Assert.IsTrue(NativeMethods.IsWindowVisible(visitBar.Handle));
				Assert.IsTrue(rectangleBar.Top>=rectangle.Top && rectangleBar.Bottom<=rectangle.Top+sampleForm.GetLayoutManager().GetHeightTitleBar(),"In the title bar: "+rectangleBar);
				Assert.IsTrue(rectangleBar.Right<=rectangle.Right-138,"Minimize, Maximize and Close are free.");
				Assert.AreEqual("",visitBars.Look());
			});
		}

		[TestMethod]
		public void MinimisedRestoredHiddenAndMadeAnew_TheBarFollows() {
			Run(visitBars => {
				using SampleForm sampleForm=new SampleForm { TopMost=true };
				sampleForm.Show();
				Show(visitBars);
				VisitBar visitBar=AssertBar(visitBars,sampleForm.Handle,"Shown");
				Assert.IsNull(visitBars.BarOnScreen);
				sampleForm.WindowState=FormWindowState.Minimized;
				Pump();
				Show(visitBars);
				Assert.IsFalse(NativeMethods.IsWindowVisible(visitBar.Handle),"It goes with its window.");
				Assert.AreEqual("",visitBars.Look());
				Pump(600);
				Assert.AreEqual("",visitBars.Look());
				Assert.IsNotNull(visitBars.BarOnScreen,"No window of the program is seen: one bar stands on the screen itself.");
				Assert.IsTrue(NativeMethods.IsWindowVisible(visitBars.BarOnScreen.Handle));
				CollectionAssert.AreEqual(_arrayButtons,visitBars.BarOnScreen.Buttons.ToArray());
				sampleForm.WindowState=FormWindowState.Normal;
				Pump();
				Show(visitBars);
				visitBars.Look();
				AssertBar(visitBars,sampleForm.Handle,"Restored");
				SkipWhenCovered(visitBar);
				Assert.IsNull(visitBars.BarOnScreen,"Its own bar is seen again.");
				sampleForm.Hide();
				Show(visitBars);
				Assert.IsNull(visitBars.Find(sampleForm.Handle));
				sampleForm.Show();
				Pump(200);
				AssertBar(visitBars,sampleForm.Handle,"Shown again");
				IntPtr handleBefore=sampleForm.Handle;
				sampleForm.ShowInTaskbar=!sampleForm.ShowInTaskbar;//Windows Forms makes the window anew
				Assert.AreNotEqual(handleBefore,sampleForm.Handle);
				Pump(200);
				AssertBar(visitBars,sampleForm.Handle,"Made anew");
				Assert.AreEqual(1,GetBars().Count);
			});
		}

		[TestMethod]
		public void ListsMenusAndToolTips_GetNone() {
			Run(visitBars => {
				using SampleForm sampleForm=new SampleForm();
				sampleForm.Show();
				Show(visitBars);
				using ContextMenuStrip contextMenuStrip=new ContextMenuStrip { Opacity=_opacity };
				contextMenuStrip.Items.Add("An item");
				contextMenuStrip.Show(sampleForm,new Point(20,20));
				SampleFrm sampleFrm=new SampleFrm();
				sampleFrm.Show();
				System.Windows.Controls.Primitives.Popup popup=new System.Windows.Controls.Primitives.Popup { AllowsTransparency=true,
					Child=new System.Windows.Controls.TextBlock { Text="A list" },IsOpen=true,Placement=System.Windows.Controls.Primitives.PlacementMode.AbsolutePoint };
				Pump(200);
				VisitBars.FuncIsWindowForTests=x => {//the popup is no layered window of a known alpha: the test's thread's windows all count here
					return NativeMethods.GetWindowThreadProcessId(x,out _)==NativeMethods.GetCurrentThreadId();
				};
				Show(visitBars);
				Assert.AreEqual(2,GetBars().Count,"The two windows'.");
				popup.IsOpen=false;
				sampleFrm.Close();
				contextMenuStrip.Close();
			});
		}

		[TestMethod]
		public void WindowOfAnotherThread_HasItsBar() {
			Run(visitBars => {
				Form? formOther=null;
				using ManualResetEventSlim manualResetEventSlim=new ManualResetEventSlim();
				Thread thread=new Thread(() => {
					//with room above it: Windows' own places start at the top, where it gets its bar only once its thread has moved it, as below
					formOther=new Form { Text="Progress",Opacity=_opacity,ShowInTaskbar=false,StartPosition=FormStartPosition.Manual,Location=new Point(200,200),
						Size=new Size(500,200) };
					formOther.Shown+=(sender,e) => manualResetEventSlim.Set();
					Application.Run(formOther);
				});
				thread.SetApartmentState(ApartmentState.STA);
				thread.IsBackground=true;
				thread.Start();
				Assert.IsTrue(manualResetEventSlim.Wait(TimeSpan.FromSeconds(20)));
				IntPtr handle=(IntPtr)formOther!.Invoke(() => formOther.Handle);
				Show(visitBars);
				AssertBar(visitBars,handle,"Another thread's window");
				formOther.Invoke(() => formOther.Location=new Point(formOther.Left,Screen.PrimaryScreen!.WorkingArea.Top));
				Show(visitBars);
				Pump(100);
				Show(visitBars);
				AssertBar(visitBars,handle,"At the top of the screen");
				Assert.AreEqual("",visitBars.Look());
				formOther.Invoke(formOther.Close);
				Assert.IsTrue(thread.Join(TimeSpan.FromSeconds(20)));
				Show(visitBars);
				Assert.AreEqual(0,GetBars().Count);
			});
		}

		[TestMethod]
		public void WindowThatThrows_LosesItsBarWithTheOthers_WhenItEnds() {
			TimeSpan timeSpanNow=TimeSpan.Zero;
			Run(visitBars => {
				using SampleForm formGood=new SampleForm();
				formGood.Show();
				using ThrowingForm throwingForm=new ThrowingForm();
				throwingForm.Show();
				Show(visitBars);
				AssertBar(visitBars,formGood.Handle,"The other window");
				int countThrown=0;
				ThreadExceptionEventHandler threadExceptionEventHandler=(sender,e) => countThrown++;//as the program does: it reports it and goes on
				Application.ThreadException+=threadExceptionEventHandler;
				try {
					throwingForm.IsThrowing=true;
					throwingForm.Width+=10;
					Show(visitBars);
					AssertBar(visitBars,throwingForm.Handle,"The window that threw");
					AssertBar(visitBars,formGood.Handle,"The other window, after it");
					throwingForm.WindowState=FormWindowState.Maximized;
					Show(visitBars);
					visitBars.Show(VisitIndicator.None,Array.Empty<VisitBarButton>());//moves it back: it throws again
					Assert.AreEqual(0,GetBars().Count);
					Assert.IsTrue(countThrown>=2,"It did throw.");
				}
				finally {
					throwingForm.IsThrowing=false;
					Application.ThreadException-=threadExceptionEventHandler;
				}
			},() => timeSpanNow);
		}

		private sealed class ThrowingForm:SampleForm {
			public bool IsThrowing;

			protected override void OnSizeChanged(EventArgs e) {
				base.OnSizeChanged(e);
				if(IsThrowing) {
					throw new InvalidOperationException("The window's own.");
				}
			}
		}

		[TestMethod]
		public void WindowWithNoPlaceForABar_IsSaid_AfterASecond_UntilItIsGone() {
			TimeSpan timeSpanNow=TimeSpan.Zero;
			Run(visitBars => {
				Rectangle area=Screen.PrimaryScreen!.WorkingArea;
				IntPtr handle=NativeDialog.Open(new Rectangle(area.Left+50,area.Top,300,area.Height),"Example Dialog");//cannot shrink, and its title is too narrow
				Show(visitBars);
				Assert.AreEqual("",visitBars.Look(),"A window that is just opening is no trouble yet.");
				timeSpanNow+=TimeSpan.FromSeconds(1.1);
				Show(visitBars);
				Assert.AreEqual(VisitTexts.GetNotShown("Example Dialog"),visitBars.Look());
				NativeDialog.CloseAll();
				Show(visitBars);
				Assert.AreEqual("",visitBars.Look());
			},() => timeSpanNow);
		}

		[TestMethod]
		public void Place_AtEveryScale_CoversNothing() {
			Rectangle area=new Rectangle(-1920,0,1920,1040);
			foreach(float scale in new[] { 1f,1.25f,1.5f,1.75f,2f }) {
				int height=VisitBarPlace.Scale(VisitBarPlace.Height,scale);
				int needed=VisitBarPlace.Scale(430,scale);
				foreach(Rectangle rectangle in new[] { new Rectangle(-1928,-8,1936,1056),new Rectangle(-1927,0,974,1048),new Rectangle(-1000,0,300,200),new Rectangle(-310,500,310,200),
					new Rectangle(-1920,20,800,1020),new Rectangle(-1500,300,900,600) })
				{
					Rectangle rectangleGiven=VisitBarPlace.Fit(rectangle,area,height,8,canShrink:true,out bool isFit);
					Assert.IsTrue(isFit);
					int overhang=VisitBarPlace.GetOverhang(rectangleGiven,area);
					Rectangle rectangleSeen=Rectangle.FromLTRB(rectangleGiven.Left+overhang,rectangleGiven.Top+overhang,rectangleGiven.Right-overhang,rectangleGiven.Bottom-overhang);
					Rectangle rectangleBar=VisitBarPlace.GetAbove(rectangleSeen,area,height,needed);
					string name=rectangle+" at "+scale;
					Assert.IsFalse(rectangleBar.IsEmpty,name);
					Assert.IsTrue(area.Contains(rectangleBar),name+": "+rectangleBar);
					Assert.IsFalse(rectangleBar.IntersectsWith(rectangleSeen),name+": it lies over its window.");
					Assert.IsTrue(rectangleSeen.Bottom<=area.Bottom+8,name+": its foot is on the screen.");
					Assert.AreEqual(rectangle.Width,rectangleGiven.Width,name);
				}
				Rectangle rectangleInTitle=VisitBarPlace.GetInTitle(new Rectangle(-1900,0,1900,1040),area,scale,needed);
				Assert.IsTrue(!rectangleInTitle.IsEmpty && rectangleInTitle.Height<=(int)Math.Round(26*scale),rectangleInTitle+" at "+scale+": it is no higher than the title bar (LayoutManagerForms.GetHeightTitleBar).");
			}
			Rectangle rectangleOff=new Rectangle(-1500,300,900,900);
			Assert.AreEqual(rectangleOff,VisitBarPlace.Fit(rectangleOff,area,32,8,true,out _),"One the user moved half off the screen is left as it is.");
		}

		///<summary>A window of Windows' own dialog class, as a message box or a file window is, nearly transparent.</summary>
		private static class NativeDialog {
			private static readonly List<IntPtr> _listHandles=new List<IntPtr>();

			public static IntPtr Open(Rectangle rectangle,string title="Dialog") {
				IntPtr handle=NativeMethods.CreateWindowEx(0x80000,"#32770",title,0x80C80000,rectangle.X,rectangle.Y,rectangle.Width,rectangle.Height,IntPtr.Zero,IntPtr.Zero,
					IntPtr.Zero,IntPtr.Zero);//WS_EX_LAYERED; WS_POPUP, WS_CAPTION, WS_SYSMENU
				Assert.AreNotEqual(IntPtr.Zero,handle);
				NativeMethods.SetLayeredWindowAttributes(handle,0,3,2);
				NativeMethods.ShowWindow(handle,8);//SW_SHOWNA
				_listHandles.Add(handle);
				return handle;
			}

			public static void CloseAll() {
				_listHandles.ForEach(x => NativeMethods.DestroyWindow(x));
				_listHandles.Clear();
			}
		}

		private static class NativeMethods {
			[StructLayout(LayoutKind.Sequential)]
			internal struct RECT {
				internal int Left;
				internal int Top;
				internal int Right;
				internal int Bottom;
			}

			internal delegate bool EnumWindowsProc(IntPtr hwnd,IntPtr lParam);

			[DllImport("kernel32.dll")]
			internal static extern uint GetCurrentThreadId();

			[DllImport("user32.dll")]
			internal static extern IntPtr WindowFromPoint(Point point);

			[DllImport("user32.dll")]
			[return: MarshalAs(UnmanagedType.Bool)]
			internal static extern bool EnumThreadWindows(uint dwThreadId,EnumWindowsProc lpfn,IntPtr lParam);

			[DllImport("user32.dll")]
			internal static extern uint GetWindowThreadProcessId(IntPtr hWnd,out uint lpdwProcessId);

			[DllImport("user32.dll")]
			[return: MarshalAs(UnmanagedType.Bool)]
			internal static extern bool GetWindowRect(IntPtr hWnd,out RECT lpRect);

			[DllImport("user32.dll")]
			[return: MarshalAs(UnmanagedType.Bool)]
			internal static extern bool IsWindowVisible(IntPtr hWnd);

			[DllImport("user32.dll")]
			[return: MarshalAs(UnmanagedType.Bool)]
			internal static extern bool IsWindowEnabled(IntPtr hWnd);

			[DllImport("user32.dll")]
			[return: MarshalAs(UnmanagedType.Bool)]
			internal static extern bool GetLayeredWindowAttributes(IntPtr hWnd,out uint crKey,out byte bAlpha,out uint dwFlags);

			[DllImport("user32.dll")]
			[return: MarshalAs(UnmanagedType.Bool)]
			internal static extern bool SetLayeredWindowAttributes(IntPtr hWnd,uint crKey,byte bAlpha,uint dwFlags);

			[DllImport("user32.dll",CharSet=CharSet.Unicode)]
			internal static extern IntPtr CreateWindowEx(uint dwExStyle,string lpClassName,string lpWindowName,uint dwStyle,int x,int y,int nWidth,int nHeight,IntPtr hWndParent,
				IntPtr hMenu,IntPtr hInstance,IntPtr lpParam);

			[DllImport("user32.dll")]
			[return: MarshalAs(UnmanagedType.Bool)]
			internal static extern bool ShowWindow(IntPtr hWnd,int nCmdShow);

			[DllImport("user32.dll")]
			[return: MarshalAs(UnmanagedType.Bool)]
			internal static extern bool DestroyWindow(IntPtr hWnd);

			[DllImport("user32.dll")]
			internal static extern IntPtr SendMessage(IntPtr hWnd,int msg,IntPtr wParam,IntPtr lParam);

			[DllImport("user32.dll")]
			[return: MarshalAs(UnmanagedType.Bool)]
			internal static extern bool PostMessage(IntPtr hWnd,int msg,IntPtr wParam,IntPtr lParam);

			[DllImport("user32.dll",CharSet=CharSet.Unicode)]
			internal static extern IntPtr FindWindow(string lpClassName,string lpWindowName);

			[DllImport("user32.dll")]
			[return: MarshalAs(UnmanagedType.Bool)]
			internal static extern bool EndDialog(IntPtr hDlg,IntPtr nResult);

			[DllImport("user32.dll",EntryPoint="GetWindowLongPtrW")]
			internal static extern IntPtr GetWindowLongPtr(IntPtr hWnd,int nIndex);

			[DllImport("user32.dll",EntryPoint="SetWindowLongPtrW")]
			internal static extern IntPtr SetWindowLongPtr(IntPtr hWnd,int nIndex,IntPtr dwNewLong);

			[DllImport("user32.dll",EntryPoint="CallWindowProcW")]
			internal static extern IntPtr CallWindowProc(IntPtr lpPrevWndFunc,IntPtr hWnd,uint msg,IntPtr wParam,IntPtr lParam);
		}
	}
}
