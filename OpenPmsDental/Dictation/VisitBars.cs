// SCRIBE-8b (docs/specs/scribe-orders-documents-visits.md, section 3; docs/port-notes/SCRIBE-8.md, "The red bar"): while a visit is recorded, a red bar above
// every window of the program on this computer. It works on the windows Windows knows of this process, not on lists the program keeps, so a window of any
// kind has one: WinForms and WPF, blocking or not, Windows' own message and file windows, opened before or while it records, on any screen. A window that
// opens is found by Windows' event, and all are looked at again with each tick of the recording. What gets none: lists, menus and tool tips that open from
// a window and go with it, and an image docked in the Imaging module, which is part of the main window.
// A window makes room for its bar when it is put where there is none (VisitBarPlace), and is put back when the recording ends, a minimised one too. While
// nothing is recorded there is no bar, no event and no change to any window. Windows' own way (SetWindowSubclass) listens to a window: it can be taken away
// again whoever else listens to that window meanwhile.
// Look says what is wrong when a window has been without its bar for a second; the recording is then paused (VisitRecordingFlow.SetNotShown). When every
// window of the program is minimised, or behind other programs, one bar stands on the screen itself, above everything, until one is seen again.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using System.Windows.Interop;
using System.Windows.Threading;
using CodeBase;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsDental {
	///<summary>The red bars as the host sees them; a fake in its tests.</summary>
	public interface IVisitBars:IDisposable {
		event Action<VisitBarButton>? Pressed;
		///<summary>A bar was clicked beside its buttons.</summary>
		event Action? Opened;
		///<summary>Shows it on every window there is, or takes every bar away (Indicator.IsShown false). Called with each tick and each change.</summary>
		void Show(VisitIndicator visitIndicator,IReadOnlyList<VisitBarButton> listButtons);
		///<summary>Why the recording is to be paused: a window that has been without its bar for a second. "" when every window has one.</summary>
		string Look();
	}

	public sealed class VisitBars:IVisitBars {
		///<summary>How long a window may be without its bar, and how long no bar is seen before one stands on the screen.</summary>
		private static readonly TimeSpan _missingFor=TimeSpan.FromSeconds(1);
		private static readonly TimeSpan _notSeenFor=TimeSpan.FromMilliseconds(500);
		///<summary>What opens from a window and goes with it. By Windows' class names: menus, tool tips, a combo box's list, the picture of what is
		///dragged, the input method's own.</summary>
		private static readonly string[] _arrayClassesPassing=new[] { "#32768","#32769","tooltips_class32","ComboLBox","SysShadow","SysDragImage","MSCTFIME","IME",
			"Auto-Suggest Dropdown","DropDown","CiceroUIWndFrame","GDI+ Hook" };
		private readonly Func<TimeSpan> _funcNow;
		private readonly Action<string> _actionLog;
		private readonly Dictionary<IntPtr,Seat> _dictSeats=new Dictionary<IntPtr,Seat>();
		private readonly Dictionary<IntPtr,TimeSpan> _dictMissing=new Dictionary<IntPtr,TimeSpan>();
		private readonly HashSet<string> _hashSetLogged=new HashSet<string>(StringComparer.Ordinal);
		private readonly NativeMethods.WinEventProc _winEventProc;
		private readonly uint _threadId=NativeMethods.GetCurrentThreadId();
		private readonly uint _processId=(uint)Environment.ProcessId;
		private VisitIndicator _visitIndicator=VisitIndicator.None;
		private IReadOnlyList<VisitBarButton> _listButtons=Array.Empty<VisitBarButton>();
		private readonly Dispatcher _dispatcher=Dispatcher.CurrentDispatcher;
		private IntPtr _hook;
		private bool _isLooking;
		private bool _isLookAsked;
		private VisitBar? _visitBarScreen;
		private TimeSpan? _timeSpanNotSeen;
		///<summary>Another scale than the screen's, for the pictures; 0 for the screen's.</summary>
		public static float ScaleForTests { get; set; }
		///<summary>Whether a window is one of the test's, whose process can have others; null for all.</summary>
		public static Func<IntPtr,bool>? FuncIsWindowForTests { get; set; }
		///<summary>How often all windows were looked at; for the tests.</summary>
		public int CountLooks { get; private set; }

		public event Action<VisitBarButton>? Pressed;
		public event Action? Opened;

		///<summary>funcNow: a clock that only goes on; null for the computer's.</summary>
		public VisitBars(Action<string> actionLog,Func<TimeSpan>? funcNow=null) {
			_actionLog=actionLog;
			_funcNow=funcNow??(() => TimeSpan.FromMilliseconds(Environment.TickCount64));
			_winEventProc=WindowShown;//kept: Windows calls it
		}

		///<summary>The bar of a window, null for none; for the tests.</summary>
		public VisitBar? Find(IntPtr handle) {
			return _dictSeats.TryGetValue(handle,out Seat? seat) ? seat.Bar : null;
		}

		///<summary>The bar on the screen itself, null while a window of the program shows one; for the tests.</summary>
		public VisitBar? BarOnScreen {
			get {
				return _visitBarScreen;
			}
		}

		#region Showing
		public void Show(VisitIndicator visitIndicator,IReadOnlyList<VisitBarButton> listButtons) {
			_visitIndicator=visitIndicator;
			_listButtons=listButtons;
			if(!visitIndicator.IsShown) {
				Clear();
				return;
			}
			if(_hook==IntPtr.Zero) {
				_hook=NativeMethods.SetWinEventHook(NativeMethods.EVENT_OBJECT_SHOW,NativeMethods.EVENT_OBJECT_SHOW,IntPtr.Zero,_winEventProc,_processId,0,
					NativeMethods.WINEVENT_OUTOFCONTEXT);//zero when Windows gives none: each tick looks all the same
			}
			SeatAll();
			foreach(Seat seat in _dictSeats.Values.ToList()) {
				Try(seat.Handle,() => seat.Bar.SetIndicator(visitIndicator,listButtons));
			}
			_visitBarScreen?.SetIndicator(visitIndicator,listButtons);
		}

		///<summary>Windows says so of every control that is shown, too. The windows are looked at once for all that opened in a turn of the message loop.</summary>
		private void WindowShown(IntPtr hWinEventHook,uint eventType,IntPtr hwnd,int idObject,int idChild,uint idEventThread,uint dwmsEventTime) {
			if(idObject!=0 || idChild!=0 || !_visitIndicator.IsShown || _isLookAsked || NativeMethods.GetAncestor(hwnd,NativeMethods.GA_ROOT)!=hwnd) {
				return;
			}
			_isLookAsked=true;
			_dispatcher.BeginInvoke(DispatcherPriority.Normal,new Action(() => {
				_isLookAsked=false;
				if(!_visitIndicator.IsShown) {
					return;
				}
				try {
					SeatAll();
				}
				catch(Exception ex) when(!(ex is OutOfMemoryException)) {
					Log("a window that opened could not be looked at",ex);
				}
			}));
		}

		///<summary>Every window gets its bar, at its place; the bars of windows that are gone go.</summary>
		private void SeatAll() {
			if(_isLooking) {
				return;//moving a window can open, close and move others
			}
			_isLooking=true;
			CountLooks++;
			try {
				List<IntPtr> listHandles=GetWindows();
				foreach(Seat seat in _dictSeats.Values.ToList()) {
					bool isMinimized=NativeMethods.IsWindow(seat.Handle) && NativeMethods.IsIconic(seat.Handle);
					if(!isMinimized && !listHandles.Contains(seat.Handle)) {
						Remove(seat);
					}
				}
				TimeSpan timeSpanNow=_funcNow();
				foreach(IntPtr handle in _dictMissing.Keys.Where(x => !listHandles.Contains(x)).ToList()) {
					_dictMissing.Remove(handle);
				}
				foreach(IntPtr handle in listHandles) {
					bool isShown=false;
					Try(handle,() => {
						if(!_dictSeats.TryGetValue(handle,out Seat? seat) || !seat.IsUsable) {
							if(seat!=null) {
								Remove(seat);
							}
							seat=Add(handle);
						}
						seat.Bar.KeepEnabled();
						isShown=seat.Place();
					});
					if(isShown) {
						_dictMissing.Remove(handle);
					}
					else if(!_dictMissing.ContainsKey(handle)) {
						_dictMissing[handle]=timeSpanNow;
					}
				}
			}
			finally {
				_isLooking=false;
			}
		}

		private Seat Add(IntPtr handle) {
			bool isTopMost=(NativeMethods.GetExStyle(handle) & NativeMethods.WS_EX_TOPMOST)!=0;
			//A window another thread shows (a progress window) cannot own a window of this one: Windows would make both wait for each other's input.
			bool isOwn=NativeMethods.GetWindowThreadProcessId(handle,out _)==_threadId;
			VisitBar visitBar=new VisitBar(isOwn ? handle : IntPtr.Zero,isTopMost,isMovable:false,GetScale(handle));
			Seat seat=new Seat(handle,visitBar,isOwn,ex => Log("a window's bar failed ("+GetClassName(handle)+")",ex));
			visitBar.Pressed+=x => Pressed?.Invoke(x);
			visitBar.Opened+=() => Opened?.Invoke();
			visitBar.SetIndicator(_visitIndicator,_listButtons);
			_dictSeats[handle]=seat;
			seat.Start();
			return seat;
		}

		private void Remove(Seat seat) {
			_dictSeats.Remove(seat.Handle);
			Try(seat.Handle,seat.End);
		}

		///<summary>What one window does wrong is that window's: the others keep, or lose, their bars all the same.</summary>
		private void Try(IntPtr handle,Action action) {
			try {
				action();
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				Log("a window's bar failed ("+GetClassName(handle)+")",ex);
			}
		}

		///<summary>Once for each kind of failure: this runs ten times a second. No title: it can hold a patient's name.</summary>
		private void Log(string what,Exception ex) {
			string text="Recorded visit: "+what+": "+ex.GetType().Name;
			if(_hashSetLogged.Add(text)) {
				_actionLog(text);
			}
		}

		private void Clear() {
			if(_hook!=IntPtr.Zero) {
				NativeMethods.UnhookWinEvent(_hook);
				_hook=IntPtr.Zero;
			}
			_isLooking=true;//a window put back moves; no bar comes of it
			try {
				foreach(Seat seat in _dictSeats.Values.ToList()) {
					Remove(seat);
				}
			}
			finally {
				_isLooking=false;
			}
			_dictSeats.Clear();
			_dictMissing.Clear();
			_hashSetLogged.Clear();
			_timeSpanNotSeen=null;
			_visitBarScreen?.Dispose();
			_visitBarScreen=null;
		}

		public void Dispose() {
			_visitIndicator=VisitIndicator.None;
			Clear();
		}
		#endregion Showing

		#region Whether everyone sees it
		public string Look() {
			if(!_visitIndicator.IsShown) {
				return "";
			}
			LookAtScreen();
			TimeSpan timeSpanNow=_funcNow();
			foreach(KeyValuePair<IntPtr,TimeSpan> keyValuePair in _dictMissing) {
				if(timeSpanNow-keyValuePair.Value>=_missingFor) {
					return VisitTexts.GetNotShown(GetTitle(keyValuePair.Key));
				}
			}
			return "";
		}

		///<summary>With every window of the program minimised or behind another program's, the bar on the screen itself.</summary>
		private void LookAtScreen() {
			if(_dictSeats.Values.Any(x => !NativeMethods.IsIconic(x.Handle) && IsSeen(x.Bar))) {
				_timeSpanNotSeen=null;
				_visitBarScreen?.Dispose();
				_visitBarScreen=null;
				return;
			}
			TimeSpan timeSpanNow=_funcNow();
			_timeSpanNotSeen??=timeSpanNow;
			if(_visitBarScreen!=null || timeSpanNow-_timeSpanNotSeen.Value<_notSeenFor) {
				return;
			}
			Try(IntPtr.Zero,() => {
				Screen screen=_dictSeats.Count==0 ? Screen.PrimaryScreen??Screen.AllScreens[0] : Screen.FromHandle(_dictSeats.Keys.First());
				float scale=ScaleForTests>0 ? ScaleForTests : GetScale(_dictSeats.Keys.FirstOrDefault());
				VisitBar visitBar=new VisitBar(IntPtr.Zero,isTopMost:true,isMovable:true,scale);
				visitBar.Pressed+=x => Pressed?.Invoke(x);
				visitBar.SetIndicator(_visitIndicator,_listButtons);
				int width=Math.Min(screen.WorkingArea.Width,visitBar.WidthNeeded);
				_visitBarScreen=visitBar;
				visitBar.ShowAt(new Rectangle(screen.WorkingArea.Left+(screen.WorkingArea.Width-width)/2,screen.WorkingArea.Top,width,
					VisitBarPlace.Scale(VisitBarPlace.Height,scale)),NativeMethods.HWND_TOPMOST);
			});
		}

		///<summary>Whether nothing lies over the bar's words: asked of Windows at three places of them.</summary>
		private static bool IsSeen(VisitBar visitBar) {
			if(!visitBar.IsHandleCreated || !NativeMethods.IsWindowVisible(visitBar.Handle)) {
				return false;
			}
			Rectangle rectangle=visitBar.Bounds;
			return new[] { 40,120,200 }.All(x => {
				Point point=new Point(Math.Min(rectangle.Right-4,rectangle.Left+x),rectangle.Top+rectangle.Height/2);
				return NativeMethods.GetAncestor(NativeMethods.WindowFromPoint(new NativeMethods.POINT(point)),NativeMethods.GA_ROOT)==visitBar.Handle;
			});
		}
		#endregion Whether everyone sees it

		#region The windows
		///<summary>The windows of the program someone could see now.</summary>
		private List<IntPtr> GetWindows() {
			List<IntPtr> listHandles=new List<IntPtr>();
			NativeMethods.EnumWindows((handle,lParam) => {
				if(NativeMethods.GetWindowThreadProcessId(handle,out uint processId)!=0 && processId==_processId && NeedsBar(handle)) {
					listHandles.Add(handle);
				}
				return true;
			},IntPtr.Zero);
			return listHandles;
		}

		private static bool NeedsBar(IntPtr handle) {
			if(!NativeMethods.IsWindowVisible(handle) || NativeMethods.IsIconic(handle) || (FuncIsWindowForTests!=null && !FuncIsWindowForTests(handle))) {
				return false;
			}
			if(!NativeMethods.GetWindowRect(handle,out NativeMethods.RECT rect) || rect.Right-rect.Left<=1 || rect.Bottom-rect.Top<=1
				|| NativeMethods.MonitorFromRect(ref rect,0)==IntPtr.Zero)
			{
				return false;//on no screen
			}
			if(NativeMethods.DwmGetWindowAttribute(handle,NativeMethods.DWMWA_CLOAKED,out int cloaked,4)==0 && cloaked!=0) {
				return false;//on another virtual desktop
			}
			int exStyle=NativeMethods.GetExStyle(handle);
			if((exStyle & NativeMethods.WS_EX_LAYERED)!=0 && NativeMethods.GetLayeredWindowAttributes(handle,out _,out byte alpha,out uint flags)
				&& (flags & NativeMethods.LWA_ALPHA)!=0 && alpha==0)
			{
				return false;//quite transparent
			}
			return !IsPassing(handle,exStyle);
		}

		///<summary>A list, a menu or a tool tip, a bar, or an image docked in the main window. Anything not known here is a window and gets its bar.</summary>
		private static bool IsPassing(IntPtr handle,int exStyle) {
			Control? control=Control.FromHandle(handle);
			if(control!=null) {
				return control is VisitBar || control is ToolStripDropDown || control is UI.ToolTipOD || control is UI.FormComboPicker || control is FormSnap
					|| control is ModuleSwitchBlurOverlay
					|| (control is FormFrame formFrame && formFrame.IsImageFloatDocked);
			}
			string className=GetClassName(handle);
			if(_arrayClassesPassing.Any(x => className.Contains(x,StringComparison.OrdinalIgnoreCase))) {
				return true;
			}
			if(HwndSource.FromHwnd(handle)?.RootVisual is System.Windows.Media.Visual visual) {//a WPF popup, or one of the program's lists made as a window
				return !(visual is System.Windows.Window) || visual is WpfControls.UI.WindowComboPicker || visual is WpfControls.UI.WindowMonthCalendar
					|| visual is WpfControls.UI.ToolTip || visual is WpfControls.UI.WindowImageFloatWindows;
			}
			bool hasCaption=(NativeMethods.GetStyle(handle) & NativeMethods.WS_CAPTION)==NativeMethods.WS_CAPTION;
			return !hasCaption && (exStyle & (NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TRANSPARENT))!=0;
		}

		private static string GetClassName(IntPtr handle) {
			StringBuilder stringBuilder=new StringBuilder(256);
			NativeMethods.GetClassName(handle,stringBuilder,stringBuilder.Capacity);
			return stringBuilder.ToString();
		}

		private static string GetTitle(IntPtr handle) {
			StringBuilder stringBuilder=new StringBuilder(256);
			NativeMethods.InternalGetWindowText(handle,stringBuilder,stringBuilder.Capacity);
			return stringBuilder.ToString();
		}

		private static float GetScale(IntPtr handle) {
			uint dpi=handle==IntPtr.Zero ? 0 : NativeMethods.GetDpiForWindow(handle);
			return ScaleForTests>0 ? ScaleForTests : dpi==0 ? 1 : dpi/96f;
		}
		#endregion The windows

		///<summary>A window with its bar: it listens to where Windows puts the window, makes room above it, and takes the bar along.</summary>
		private sealed class Seat {
			public IntPtr Handle { get; }
			public VisitBar Bar { get; }
			private readonly bool _isOwn;
			private readonly Action<Exception> _actionFailed;
			private readonly NativeMethods.SubclassProc _subclassProc;
			private bool _isListening;
			///<summary>Where the window would be without a bar, while it stands elsewhere for it; and where it was put.</summary>
			private Rectangle? _rectangleNatural;
			private Rectangle _rectangleGiven;
			///<summary>It fills the screen and gives up no height: the bar is in its title bar.</summary>
			private bool _isInTitle;
			private bool _isEnded;
			private bool _isPlacing;

			public Seat(IntPtr handle,VisitBar visitBar,bool isOwn,Action<Exception> actionFailed) {
				Handle=handle;
				Bar=visitBar;
				_isOwn=isOwn;
				_actionFailed=actionFailed;
				_subclassProc=WndProc;//kept: Windows calls it
			}

			///<summary>False once Windows destroyed the bar with a window that made itself anew.</summary>
			public bool IsUsable {
				get {
					return !_isEnded && !Bar.IsDisposed && (Bar.IsHandleCreated || !NativeMethods.IsWindow(Handle));
				}
			}

			public void Start() {
				_=Bar.Handle;
				if(_isOwn) {
					_isListening=NativeMethods.SetWindowSubclass(Handle,_subclassProc,IntPtr.Zero,IntPtr.Zero);//without it the bar follows with each tick
				}
				MoveTo(GetRectangle());//where it is: it makes room now
			}

			private Rectangle GetRectangle() {
				NativeMethods.GetWindowRect(Handle,out NativeMethods.RECT rect);
				return rect.ToRectangle();
			}

			private void MoveTo(Rectangle rectangle) {
				if(!_isOwn) {
					rectangle=MakeRoom(rectangle);
					if(rectangle==GetRectangle()) {
						return;
					}
				}
				NativeMethods.SetWindowPos(Handle,IntPtr.Zero,rectangle.X,rectangle.Y,rectangle.Width,rectangle.Height,NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE
					| (_isOwn ? 0 : NativeMethods.SWP_ASYNCWINDOWPOS));
			}

			private IntPtr WndProc(IntPtr hWnd,uint msg,IntPtr wParam,IntPtr lParam,IntPtr idSubclass,IntPtr refData) {
				if(msg==NativeMethods.WM_NCDESTROY) {
					StopListening();
				}
				if(msg==NativeMethods.WM_WINDOWPOSCHANGING && !_isEnded) {
					Try(() => MakeRoom(lParam));
				}
				IntPtr result=NativeMethods.DefSubclassProc(hWnd,msg,wParam,lParam);
				if(msg==NativeMethods.WM_WINDOWPOSCHANGED && !_isEnded) {
					Try(AfterMove);
				}
				return result;
			}

			///<summary>Windows called: nothing may go back to it.</summary>
			private void Try(Action action) {
				try {
					action();
				}
				catch(Exception ex) when(!(ex is OutOfMemoryException)) {
					_actionFailed(ex);
				}
			}

			private void StopListening() {
				if(_isListening) {
					_isListening=false;
					NativeMethods.RemoveWindowSubclass(Handle,_subclassProc,IntPtr.Zero);
				}
			}

			///<summary>Windows proposes where the window goes; it goes where its bar has room.</summary>
			private void MakeRoom(IntPtr lParam) {
				NativeMethods.WINDOWPOS windowpos=Marshal.PtrToStructure<NativeMethods.WINDOWPOS>(lParam);
				const uint noChange=NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE;
				if((windowpos.flags & noChange)==noChange || NativeMethods.IsIconic(Handle) || windowpos.y<=-30000) {
					return;
				}
				Rectangle rectangleNow=GetRectangle();
				Rectangle rectangle=new Rectangle((windowpos.flags & NativeMethods.SWP_NOMOVE)!=0 ? rectangleNow.Location : new Point(windowpos.x,windowpos.y),
					(windowpos.flags & NativeMethods.SWP_NOSIZE)!=0 ? rectangleNow.Size : new Size(windowpos.cx,windowpos.cy));
				Rectangle rectangleGiven=MakeRoom(rectangle);
				if(rectangleGiven==rectangle) {
					return;
				}
				windowpos.x=rectangleGiven.X;
				windowpos.y=rectangleGiven.Y;
				windowpos.cx=rectangleGiven.Width;
				windowpos.cy=rectangleGiven.Height;
				windowpos.flags&=~noChange;
				Marshal.StructureToPtr(windowpos,lParam,false);
			}

			private Rectangle MakeRoom(Rectangle rectangle) {
				if(_rectangleNatural!=null && rectangle==_rectangleGiven) {
					return rectangle;//told where it already stands
				}
				if(_rectangleNatural!=null && rectangle.Size==_rectangleGiven.Size && rectangle.Size!=_rectangleNatural.Value.Size) {
					rectangle.Height=_rectangleNatural.Value.Height;//moved as it is: it takes back the height it gave up, where there is room for it
				}
				Rectangle area=Screen.FromRectangle(rectangle).WorkingArea;
				Rectangle rectangleGiven=VisitBarPlace.Fit(rectangle,area,HeightBar,GetBorder(),!_isInTitle && CanShrink(),out bool isFit);
				_rectangleNatural=rectangleGiven==rectangle ? (Rectangle?)null : rectangle;
				_rectangleGiven=rectangleGiven;
				if(isFit) {
					_isInTitle=false;
				}
				return rectangleGiven;
			}

			///<summary>A window that kept its height (it has a smallest size) would have its buttons below the screen: it goes back, and its bar into its title.
			///</summary>
			private void AfterMove() {
				if(_rectangleNatural!=null && !_isPlacing && GetRectangle().Bottom>_rectangleGiven.Bottom+1 && _rectangleGiven.Height<_rectangleNatural.Value.Height) {
					Rectangle rectangleNatural=_rectangleNatural.Value;
					_isInTitle=true;
					_rectangleNatural=null;
					_isPlacing=true;
					try {
						MoveTo(rectangleNatural);
					}
					finally {
						_isPlacing=false;
					}
				}
				Place();
			}

			///<summary>Its frame lets the user size it, or it is one of the program's own windows, whose layout follows its size either way.</summary>
			private bool CanShrink() {
				return (NativeMethods.GetStyle(Handle) & NativeMethods.WS_THICKFRAME)!=0 || Control.FromHandle(Handle) is FormODBase || Control.FromHandle(Handle) is FormFrame;
			}

			private int HeightBar {
				get {
					return VisitBarPlace.Scale(VisitBarPlace.Height,GetScale(Handle));
				}
			}

			///<summary>The window as it is seen, without the frame's drag borders.</summary>
			private Rectangle GetSeen(Rectangle rectangle) {
				if(NativeMethods.DwmGetWindowAttribute(Handle,NativeMethods.DWMWA_EXTENDED_FRAME_BOUNDS,out NativeMethods.RECT rect,Marshal.SizeOf<NativeMethods.RECT>())!=0) {
					return rectangle;
				}
				Rectangle rectangleSeen=rect.ToRectangle();
				return rectangleSeen.Width<=0 || !rectangle.Contains(rectangleSeen) ? rectangle
					: Rectangle.FromLTRB(rectangleSeen.Left,rectangle.Top,rectangleSeen.Right,rectangleSeen.Bottom);
			}

			private int GetBorder() {
				Rectangle rectangle=GetRectangle();
				return Math.Max(0,rectangle.Bottom-GetSeen(rectangle).Bottom);
			}

			///<summary>Puts the bar at its window. False: there is no room for it anywhere.</summary>
			public bool Place() {
				if(_isEnded || NativeMethods.IsIconic(Handle)) {
					return true;
				}
				if(!NativeMethods.IsWindowVisible(Handle)) {
					return false;
				}
				float scale=GetScale(Handle);
				Bar.SetScale(scale);
				Rectangle rectangle=GetRectangle();
				if(!_isOwn) {
					MoveTo(rectangle);
				}
				Rectangle area=Screen.FromRectangle(rectangle).WorkingArea;
				Rectangle rectangleSeen=GetSeen(rectangle);
				int overhang=VisitBarPlace.GetOverhang(rectangle,area);
				rectangleSeen=Rectangle.FromLTRB(rectangleSeen.Left,rectangle.Top+overhang,rectangleSeen.Right,rectangleSeen.Bottom);
				Rectangle rectangleBar=VisitBarPlace.GetAbove(rectangleSeen,area,HeightBar,Bar.WidthNeeded);
				if(rectangleBar.IsEmpty) {
					rectangleBar=VisitBarPlace.GetInTitle(rectangleSeen,area,scale,Bar.WidthNeeded);
				}
				if(rectangleBar.IsEmpty) {
					return false;
				}
				Bar.ShowAt(rectangleBar,GetAfter());
				return NativeMethods.IsWindowVisible(Bar.Handle);
			}

			///<summary>What the bar is placed behind to stand right over its window. An owned window stands there by itself.</summary>
			private IntPtr GetAfter() {
				bool isTopMost=(NativeMethods.GetExStyle(Handle) & NativeMethods.WS_EX_TOPMOST)!=0;
				if(isTopMost!=((NativeMethods.GetExStyle(Bar.Handle) & NativeMethods.WS_EX_TOPMOST)!=0)) {
					return isTopMost ? NativeMethods.HWND_TOPMOST : NativeMethods.HWND_NOTOPMOST;
				}
				if(_isOwn) {
					return IntPtr.Zero;
				}
				IntPtr handleBefore=NativeMethods.GetWindow(Handle,NativeMethods.GW_HWNDPREV);
				return handleBefore==Bar.Handle ? IntPtr.Zero : handleBefore;
			}

			///<summary>The bar goes, and the window goes back where it was, unless the user moved it since.</summary>
			public void End() {
				if(_isEnded) {
					return;
				}
				_isEnded=true;
				StopListening();
				try {
					if(_rectangleNatural!=null && NativeMethods.IsWindow(Handle) && NativeMethods.IsIconic(Handle)) {
						PutBackMinimized(_rectangleNatural.Value);
					}
					else if(_rectangleNatural!=null && NativeMethods.IsWindow(Handle) && GetRectangle()==_rectangleGiven) {
						Rectangle rectangle=_rectangleNatural.Value;
						NativeMethods.SetWindowPos(Handle,IntPtr.Zero,rectangle.X,rectangle.Y,rectangle.Width,rectangle.Height,NativeMethods.SWP_NOZORDER
							| NativeMethods.SWP_NOACTIVATE | (_isOwn ? 0 : NativeMethods.SWP_ASYNCWINDOWPOS));
					}
				}
				finally {
					Bar.Dispose();
				}
			}

			///<summary>Changes where a minimised window opens again, and leaves it minimised. Windows keeps that place from the work area's corner and not the
			///screen's, so it is moved by the difference. One that opens again maximised has another place there, and Windows finds it room by itself.</summary>
			private void PutBackMinimized(Rectangle rectangle) {
				NativeMethods.WINDOWPLACEMENT windowplacement=new NativeMethods.WINDOWPLACEMENT { length=Marshal.SizeOf<NativeMethods.WINDOWPLACEMENT>() };
				if(!NativeMethods.GetWindowPlacement(Handle,ref windowplacement) || windowplacement.rcNormalPosition.ToRectangle().Size!=_rectangleGiven.Size) {
					return;
				}
				Point point=new Point(windowplacement.rcNormalPosition.Left+rectangle.X-_rectangleGiven.X,windowplacement.rcNormalPosition.Top+rectangle.Y-_rectangleGiven.Y);
				windowplacement.rcNormalPosition=new NativeMethods.RECT { Left=point.X,Top=point.Y,Right=point.X+rectangle.Width,Bottom=point.Y+rectangle.Height };
				windowplacement.showCmd=NativeMethods.SW_SHOWMINNOACTIVE;
				windowplacement.flags|=_isOwn ? 0 : NativeMethods.WPF_ASYNCWINDOWPLACEMENT;
				NativeMethods.SetWindowPlacement(Handle,ref windowplacement);
			}
		}

		private static class NativeMethods {
			internal const uint EVENT_OBJECT_SHOW=0x8002;
			internal const uint WINEVENT_OUTOFCONTEXT=0;
			internal const uint WM_WINDOWPOSCHANGING=0x0046;
			internal const uint WM_WINDOWPOSCHANGED=0x0047;
			internal const uint WM_NCDESTROY=0x0082;
			internal const uint SW_SHOWMINNOACTIVE=7;
			internal const uint WPF_ASYNCWINDOWPLACEMENT=4;
			internal const int WS_CAPTION=0x00C00000;
			internal const int WS_THICKFRAME=0x00040000;
			internal const int WS_EX_TOPMOST=0x8;
			internal const int WS_EX_TRANSPARENT=0x20;
			internal const int WS_EX_LAYERED=0x80000;
			internal const int WS_EX_NOACTIVATE=0x08000000;
			internal const uint LWA_ALPHA=2;
			internal const uint SWP_NOSIZE=0x1;
			internal const uint SWP_NOMOVE=0x2;
			internal const uint SWP_NOZORDER=0x4;
			internal const uint SWP_NOACTIVATE=0x10;
			internal const uint SWP_ASYNCWINDOWPOS=0x4000;
			internal const uint GW_HWNDPREV=3;
			internal const uint GA_ROOT=2;
			internal const int DWMWA_EXTENDED_FRAME_BOUNDS=9;
			internal const int DWMWA_CLOAKED=14;
			internal static readonly IntPtr HWND_TOPMOST=new IntPtr(-1);
			internal static readonly IntPtr HWND_NOTOPMOST=new IntPtr(-2);
			private const int GWL_STYLE=-16;
			private const int GWL_EXSTYLE=-20;

			[StructLayout(LayoutKind.Sequential)]
			internal struct RECT {
				internal int Left;
				internal int Top;
				internal int Right;
				internal int Bottom;

				internal readonly Rectangle ToRectangle() {
					return Rectangle.FromLTRB(Left,Top,Right,Bottom);
				}
			}

			[StructLayout(LayoutKind.Sequential)]
			internal struct POINT {
				internal int X;
				internal int Y;

				internal POINT(Point point) {
					X=point.X;
					Y=point.Y;
				}
			}

			[StructLayout(LayoutKind.Sequential)]
			internal struct WINDOWPOS {
				internal IntPtr hwnd;
				internal IntPtr hwndInsertAfter;
				internal int x;
				internal int y;
				internal int cx;
				internal int cy;
				internal uint flags;
			}

			[StructLayout(LayoutKind.Sequential)]
			internal struct WINDOWPLACEMENT {
				internal int length;
				internal uint flags;
				internal uint showCmd;
				internal POINT ptMinPosition;
				internal POINT ptMaxPosition;
				internal RECT rcNormalPosition;
			}

			internal delegate IntPtr SubclassProc(IntPtr hWnd,uint uMsg,IntPtr wParam,IntPtr lParam,IntPtr uIdSubclass,IntPtr dwRefData);
			internal delegate void WinEventProc(IntPtr hWinEventHook,uint eventType,IntPtr hwnd,int idObject,int idChild,uint idEventThread,uint dwmsEventTime);
			internal delegate bool EnumWindowsProc(IntPtr hwnd,IntPtr lParam);

			///<summary>The styles fit 32 bits in either bitness.</summary>
			internal static int GetStyle(IntPtr handle) {
				return GetWindowLong(handle,GWL_STYLE);
			}

			internal static int GetExStyle(IntPtr handle) {
				return GetWindowLong(handle,GWL_EXSTYLE);
			}

			[DllImport("comctl32.dll")]
			[return: MarshalAs(UnmanagedType.Bool)]
			internal static extern bool SetWindowSubclass(IntPtr hWnd,SubclassProc pfnSubclass,IntPtr uIdSubclass,IntPtr dwRefData);

			[DllImport("comctl32.dll")]
			[return: MarshalAs(UnmanagedType.Bool)]
			internal static extern bool RemoveWindowSubclass(IntPtr hWnd,SubclassProc pfnSubclass,IntPtr uIdSubclass);

			[DllImport("comctl32.dll")]
			internal static extern IntPtr DefSubclassProc(IntPtr hWnd,uint uMsg,IntPtr wParam,IntPtr lParam);

			[DllImport("user32.dll")]
			[return: MarshalAs(UnmanagedType.Bool)]
			internal static extern bool GetWindowPlacement(IntPtr hWnd,ref WINDOWPLACEMENT lpwndpl);

			[DllImport("user32.dll")]
			[return: MarshalAs(UnmanagedType.Bool)]
			internal static extern bool SetWindowPlacement(IntPtr hWnd,ref WINDOWPLACEMENT lpwndpl);

			[DllImport("kernel32.dll")]
			internal static extern uint GetCurrentThreadId();

			[DllImport("user32.dll")]
			internal static extern IntPtr SetWinEventHook(uint eventMin,uint eventMax,IntPtr hmodWinEventProc,WinEventProc lpfnWinEventProc,uint idProcess,uint idThread,
				uint dwFlags);

			[DllImport("user32.dll")]
			[return: MarshalAs(UnmanagedType.Bool)]
			internal static extern bool UnhookWinEvent(IntPtr hWinEventHook);

			[DllImport("user32.dll")]
			[return: MarshalAs(UnmanagedType.Bool)]
			internal static extern bool EnumWindows(EnumWindowsProc lpEnumFunc,IntPtr lParam);

			[DllImport("user32.dll")]
			internal static extern uint GetWindowThreadProcessId(IntPtr hWnd,out uint lpdwProcessId);

			[DllImport("user32.dll")]
			[return: MarshalAs(UnmanagedType.Bool)]
			internal static extern bool IsWindow(IntPtr hWnd);

			[DllImport("user32.dll")]
			[return: MarshalAs(UnmanagedType.Bool)]
			internal static extern bool IsWindowVisible(IntPtr hWnd);

			[DllImport("user32.dll")]
			[return: MarshalAs(UnmanagedType.Bool)]
			internal static extern bool IsIconic(IntPtr hWnd);

			[DllImport("user32.dll")]
			[return: MarshalAs(UnmanagedType.Bool)]
			internal static extern bool GetWindowRect(IntPtr hWnd,out RECT lpRect);

			[DllImport("user32.dll")]
			internal static extern IntPtr MonitorFromRect(ref RECT lprc,uint dwFlags);

			[DllImport("user32.dll",EntryPoint="GetWindowLongW")]
			private static extern int GetWindowLong(IntPtr hWnd,int nIndex);

			[DllImport("user32.dll")]
			[return: MarshalAs(UnmanagedType.Bool)]
			internal static extern bool GetLayeredWindowAttributes(IntPtr hWnd,out uint crKey,out byte bAlpha,out uint dwFlags);

			[DllImport("user32.dll",CharSet=CharSet.Unicode)]
			internal static extern int GetClassName(IntPtr hWnd,StringBuilder lpClassName,int nMaxCount);

			///<summary>Unlike GetWindowText it sends no message, so a window that is busy is not waited for.</summary>
			[DllImport("user32.dll",CharSet=CharSet.Unicode)]
			internal static extern int InternalGetWindowText(IntPtr hWnd,StringBuilder pString,int cchMaxCount);

			[DllImport("user32.dll")]
			internal static extern uint GetDpiForWindow(IntPtr hWnd);

			[DllImport("user32.dll")]
			[return: MarshalAs(UnmanagedType.Bool)]
			internal static extern bool SetWindowPos(IntPtr hWnd,IntPtr hWndInsertAfter,int x,int y,int cx,int cy,uint uFlags);

			[DllImport("user32.dll")]
			internal static extern IntPtr GetWindow(IntPtr hWnd,uint uCmd);

			[DllImport("user32.dll")]
			internal static extern IntPtr GetAncestor(IntPtr hWnd,uint gaFlags);

			[DllImport("user32.dll")]
			internal static extern IntPtr WindowFromPoint(POINT point);

			[DllImport("dwmapi.dll")]
			internal static extern int DwmGetWindowAttribute(IntPtr hwnd,int dwAttribute,out RECT pvAttribute,int cbAttribute);

			[DllImport("dwmapi.dll")]
			internal static extern int DwmGetWindowAttribute(IntPtr hwnd,int dwAttribute,out int pvAttribute,int cbAttribute);
		}
	}
}
