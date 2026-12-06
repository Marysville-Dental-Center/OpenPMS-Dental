// Click to call (CRM-3c, docs/specs/click-to-call.md, section 7.3): the WPF windows' helper, the same calls as the WinForms one
// (OpenPmsDental.UI.ClickToCall): AddToField puts the call button inside a WpfControls.UI.TextBox, AddToGrid adds a row's Call items to a
// grid's menu, AddToMenu adds them to a window's own menu. The logic is the business layer's (CallNumber, CallTarget, IClickToCallDialer);
// this part only draws and routes clicks. While the softphone is off every window is exactly as without click to call. No static mutable
// state: each attachment keeps its own, released when its control is unloaded.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using CodeBase;
using OpenPmsDentalBusiness.Softphone;

namespace WpfControls.UI {
	public static class ClickToCallWpf {
		///<summary>The Tag of every Call menu item (the tests find them by it).</summary>
		public const string MenuItemTag="clicktocall";

		///<summary>The main window's dialer (the WinForms helper finds it among the open windows; a WPF window is shown in a WinForms frame).</summary>
		public static IClickToCallDialer? FindDialer() {
			return OpenPmsDental.UI.ClickToCall.FindDialer();
		}

		public static string GetSourceWindow(DependencyObject? dependencyObject) {
			Window? window=dependencyObject==null ? null : Window.GetWindow(dependencyObject);
			DependencyObject? current=dependencyObject;
			while(current!=null) {
				if(current is OpenPmsDental.FrmODBase) {
					return current.GetType().Name;
				}
				current=VisualTreeHelper.GetParent(current)??LogicalTreeHelper.GetParent(current);
			}
			return window?.GetType().Name??dependencyObject?.GetType().Name??"";
		}

		///<summary>The Call icon as a frozen geometry for a slot of sizeSlot DIPs at scale (device pixels per DIP).</summary>
		public static Geometry? GetIconGeometry(double sizeSlot,double scale) {
			IconDesign[] arrayDesigns=UiIcons.GetDesigns("EnumIcons","Call");
			if(arrayDesigns.Length==0) {
				return null;
			}
			int sizeDesign=UiTheme.GetIconDesignSize((int)Math.Floor(sizeSlot*scale));
			return UiIcons.GetGeometryWpf(UiIcons.GetDesign(arrayDesigns,sizeDesign),sizeSlot,scale);
		}

		#region Menu items
		///<summary>The Call items for targets, one per number that parses, each with the icon; disabled with the reason while not registered; none
		///while the softphone is off. A click dials.</summary>
		public static List<MenuItem> CreateMenuItems(IEnumerable<CallTarget>? targets,IClickToCallDialer? clickToCallDialer,string sourceWindow) {
			List<MenuItem> listItems=new List<MenuItem>();
			if(targets==null || clickToCallDialer==null || clickToCallDialer.State==ClickToCallState.Absent) {
				return listItems;
			}
			bool isEnabled=clickToCallDialer.State==ClickToCallState.Ready;
			foreach(CallTarget callTarget in targets) {
				if(callTarget==null || !callTarget.IsValid) {
					continue;
				}
				CallTarget callTargetItem=callTarget;
				MenuItem menuItem=new MenuItem(callTarget.MenuText,(sender,e) => clickToCallDialer.Dial(callTargetItem,sourceWindow),"",MenuItemTag);
				menuItem.IsEnabled=isEnabled;
				Geometry? geometry=GetIconGeometry(UiTheme.MENU_ICON_COLUMN,1);
				if(geometry!=null) {
					menuItem.Icon=new Path { Data=geometry,Fill=UiTheme.GetBrushWpf(isEnabled ? EnumUiColor.Text : EnumUiColor.TextDisabled),
						Width=UiTheme.MENU_ICON_COLUMN,Height=UiTheme.MENU_ICON_COLUMN };
				}
				if(!isEnabled) {
					menuItem.ToolTip=ClickToCallTexts.NotRegistered;
					System.Windows.Controls.ToolTipService.SetShowOnDisabled(menuItem,true);
				}
				listItems.Add(menuItem);
			}
			return listItems;
		}

		///<summary>The grid's phone columns (GridColumn.IsPhoneNumber): "Call &lt;number&gt;" for a cell's text.</summary>
		public static List<MenuItem> GetItemsForPhoneText(DependencyObject dependencyObject,string? text) {
			IClickToCallDialer? clickToCallDialer=FindDialer();
			if(clickToCallDialer==null || clickToCallDialer.State==ClickToCallState.Absent) {
				return new List<MenuItem>();
			}
			return CreateMenuItems(CallTargets.ForNumber(CallKind.Other,text),clickToCallDialer,GetSourceWindow(dependencyObject));
		}
		#endregion Menu items

		#region Attach
		///<summary>The call button inside a phone text box; Ctrl+Enter calls. Null when no dialer is found: the box stays as it is.</summary>
		public static ClickToCallFieldWpf? AddToField(TextBox textBox,CallKind kind,Func<long>? funcGetPatNum=null,IClickToCallDialer? clickToCallDialer=null) {
			clickToCallDialer??=FindDialer();
			if(textBox==null || clickToCallDialer==null) {
				return null;
			}
			return new ClickToCallFieldWpf(textBox,kind,funcGetPatNum,clickToCallDialer);
		}

		///<summary>A list grid: the row's menu gets a Call item for each number funcGetTargets gives for the row (its index).</summary>
		public static void AddToGrid(Grid grid,Func<int,IEnumerable<CallTarget>?> funcGetTargets,IClickToCallDialer? clickToCallDialer=null) {
			if(grid==null || funcGetTargets==null) {
				return;
			}
			grid.AddMenuItemProvider((row,col) => {
				IClickToCallDialer? clickToCallDialerNow=clickToCallDialer??FindDialer();
				if(clickToCallDialerNow==null || clickToCallDialerNow.State==ClickToCallState.Absent) {
					return Enumerable.Empty<MenuItem>();
				}
				return CreateMenuItems(funcGetTargets(row),clickToCallDialerNow,GetSourceWindow(grid));
			});
		}

		///<summary>A window's own menu: each time it opens, its Call items go in after its own items, under a separator.</summary>
		public static void AddToMenu(ContextMenu contextMenu,Func<IEnumerable<CallTarget>?> funcGetTargets,IClickToCallDialer? clickToCallDialer=null) {
			if(contextMenu==null || funcGetTargets==null) {
				return;
			}
			List<object> listAdded=new List<object>();
			contextMenu.Opened+=(sender,e) => {
				foreach(object item in listAdded) {
					contextMenu.Items.Remove(item);
				}
				listAdded.Clear();
				IClickToCallDialer? clickToCallDialerNow=clickToCallDialer??FindDialer();
				if(clickToCallDialerNow==null || clickToCallDialerNow.State==ClickToCallState.Absent) {
					return;
				}
				List<MenuItem> listItems=CreateMenuItems(funcGetTargets(),clickToCallDialerNow,GetSourceWindow(contextMenu.PlacementTarget));
				if(listItems.Count==0) {
					return;
				}
				if(contextMenu.Items.Count>0) {
					System.Windows.Controls.Separator separator=new System.Windows.Controls.Separator();
					contextMenu.Items.Add(separator);
					listAdded.Add(separator);
				}
				foreach(MenuItem menuItem in listItems) {
					contextMenu.Items.Add(menuItem);
					listAdded.Add(menuItem);
				}
			};
		}
		///<summary>An element without a menu of its own (a label that shows numbers, a picker): a right click on it opens a menu of its Call items
		///(funcGetTargets); none while the softphone is off or there is no number, so the element behaves as before.</summary>
		public static void AddToElement(FrameworkElement frameworkElement,Func<IEnumerable<CallTarget>?> funcGetTargets,IClickToCallDialer? clickToCallDialer=null) {
			if(frameworkElement==null || funcGetTargets==null) {
				return;
			}
			ContextMenu contextMenu=new ContextMenu();
			frameworkElement.ContextMenu=contextMenu;
			frameworkElement.ContextMenuOpening+=(sender,e) => {
				contextMenu.Items.Clear();
				IClickToCallDialer? clickToCallDialerNow=clickToCallDialer??FindDialer();
				if(clickToCallDialerNow==null || clickToCallDialerNow.State==ClickToCallState.Absent) {
					e.Handled=true;//no menu, as before
					return;
				}
				List<MenuItem> listItems=CreateMenuItems(funcGetTargets(),clickToCallDialerNow,GetSourceWindow(frameworkElement));
				if(listItems.Count==0) {
					e.Handled=true;
					return;
				}
				foreach(MenuItem menuItem in listItems) {
					contextMenu.Items.Add(menuItem);
				}
			};
		}

		///<summary>True when this workstation's softphone is on (the controls show, enabled or not).</summary>
		public static bool IsOn(IClickToCallDialer? clickToCallDialer=null) {
			return OpenPmsDental.UI.ClickToCall.IsOn(clickToCallDialer);
		}
		#endregion Attach
	}

	///<summary>One WPF text box's call button (ClickToCallWpf.AddToField): a square at the box's right edge inside its frame, the text's right
	///padding as wide, so the box keeps its place and size. Absent while the softphone is off.</summary>
	public sealed class ClickToCallFieldWpf {
		private readonly TextBox _textBox;
		private readonly CallKind _kind;
		private readonly Func<long>? _funcGetPatNum;
		private readonly IClickToCallDialer _clickToCallDialer;
		private readonly Thickness _thicknessPaddingOriginal;
		private readonly string _helpTextOriginal;
		private System.Windows.Controls.Border? _borderButton;
		private Path? _pathIcon;
		private bool _isHover;
		private bool _isPressed;
		private bool _isDetached;
		private bool _isAttached;

		internal ClickToCallFieldWpf(TextBox textBox,CallKind kind,Func<long>? funcGetPatNum,IClickToCallDialer clickToCallDialer) {
			_textBox=textBox;
			_kind=kind;
			_funcGetPatNum=funcGetPatNum;
			_clickToCallDialer=clickToCallDialer;
			_thicknessPaddingOriginal=textBox.PaddingOD;
			_helpTextOriginal=AutomationProperties.GetHelpText(textBox)??"";
			_textBox.Loaded+=TextBox_Loaded;
			_textBox.Unloaded+=TextBox_Unloaded;
			Attach();
		}

		///<summary>Listens to the dialer and the box (again after the box was unloaded and loaded, as on a tab page).</summary>
		private void Attach() {
			if(!_isDetached && _isAttached) {
				return;
			}
			_isDetached=false;
			_isAttached=true;
			_clickToCallDialer.StateChanged+=Dialer_StateChanged;
			_textBox.TextChanged+=TextBox_TextChanged;
			_textBox.textBox.PreviewKeyDown+=TextBox_PreviewKeyDown;
			_textBox.SizeChanged+=TextBox_SizeChanged;
			Update();
		}

		private void TextBox_Loaded(object sender,RoutedEventArgs e) {
			if(_isDetached) {
				Attach();
			}
		}

		public ClickToCallState State => _clickToCallDialer.State;
		public bool HasButton => _borderButton!=null;
		public bool IsButtonEnabled { get; private set; }
		public string ToolTipText { get; private set; }="";

		public CallTarget GetTarget() {
			return new CallTarget(_kind,_textBox.Text,_funcGetPatNum?.Invoke()??0);
		}

		public bool Call() {
			if(_clickToCallDialer.State!=ClickToCallState.Ready) {
				return false;
			}
			CallTarget callTarget=GetTarget();
			if(!callTarget.IsValid) {
				return false;
			}
			return _clickToCallDialer.Dial(callTarget,ClickToCallWpf.GetSourceWindow(_textBox));
		}

		public void Update() {
			if(_isDetached) {
				return;
			}
			ClickToCallState state=_clickToCallDialer.State;
			if(state==ClickToCallState.Absent) {
				RemoveButton();
				return;
			}
			if(_borderButton==null) {
				AddButton();
			}
			CallTarget callTarget=GetTarget();
			IsButtonEnabled=state==ClickToCallState.Ready && callTarget.IsValid;
			ToolTipText=ClickToCallTexts.GetToolTip(state,callTarget,hasKey:true);
			_borderButton!.ToolTip=ToolTipText;
			AutomationProperties.SetName(_borderButton,"Call "+(callTarget.IsValid ? callTarget.Number.DisplayText : ""));
			AutomationProperties.SetHelpText(_borderButton,ToolTipText);
			AutomationProperties.SetHelpText(_textBox,(_helpTextOriginal=="" ? "" : _helpTextOriginal+" ")
				+(state==ClickToCallState.Ready ? ClickToCallTexts.AccessibleField : ToolTipText));
			LayOut();
			Redraw();
		}

		private void AddButton() {
			if(!(_textBox.Content is System.Windows.Controls.Grid gridContent)) {
				return;
			}
			_pathIcon=new Path { HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,IsHitTestVisible=false };
			_borderButton=new System.Windows.Controls.Border {
				Name="butClickToCall",HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Stretch,
				Background=Brushes.Transparent,Child=_pathIcon,Cursor=Cursors.Arrow,Focusable=false,
			};
			System.Windows.Controls.ToolTipService.SetShowOnDisabled(_borderButton,true);
			_borderButton.MouseEnter+=(sender,e) => { _isHover=true; Redraw(); };
			_borderButton.MouseLeave+=(sender,e) => { _isHover=false; _isPressed=false; Redraw(); };
			_borderButton.MouseLeftButtonDown+=(sender,e) => {
				if(IsButtonEnabled) {
					_isPressed=true;
					Redraw();
				}
				e.Handled=true;
			};
			_borderButton.MouseLeftButtonUp+=(sender,e) => {
				bool wasPressed=_isPressed;
				_isPressed=false;
				Redraw();
				e.Handled=true;
				if(wasPressed && IsButtonEnabled) {
					Call();
				}
			};
			gridContent.Children.Add(_borderButton);
		}

		private void RemoveButton() {
			if(_borderButton==null) {
				return;
			}
			if(_textBox.Content is System.Windows.Controls.Grid gridContent) {
				gridContent.Children.Remove(_borderButton);
			}
			_borderButton=null;
			_pathIcon=null;
			IsButtonEnabled=false;
			ToolTipText="";
			_textBox.PaddingOD=_thicknessPaddingOriginal;
			AutomationProperties.SetHelpText(_textBox,_helpTextOriginal);
		}

		///<summary>A square of the box's inside height (1 DIP inside its frame) at the right; the text's right padding as wide.</summary>
		private void LayOut() {
			if(_borderButton==null) {
				return;
			}
			double height=_textBox.ActualHeight>0 ? _textBox.ActualHeight : _textBox.Height;
			if(double.IsNaN(height) || height<=2) {
				height=20;
			}
			double size=height-2;
			_borderButton.Width=size;
			_borderButton.Margin=new Thickness(0,1,1,1);
			_textBox.PaddingOD=new Thickness(_thicknessPaddingOriginal.Left,_thicknessPaddingOriginal.Top,_thicknessPaddingOriginal.Right+size,
				_thicknessPaddingOriginal.Bottom);
			double scale=VisualTreeHelper.GetDpi(_textBox).PixelsPerDip;
			double sizeIcon=Math.Max(8,Math.Min(16,size-4));
			if(_pathIcon!=null) {
				_pathIcon.Data=ClickToCallWpf.GetIconGeometry(sizeIcon,scale);
				_pathIcon.Width=sizeIcon;
				_pathIcon.Height=sizeIcon;
			}
		}

		private void Redraw() {
			if(_borderButton==null || _pathIcon==null) {
				return;
			}
			bool isEnabled=IsButtonEnabled && _textBox.IsEnabled;
			_borderButton.Background=isEnabled && _isPressed ? UiTheme.GetBrushWpf(EnumUiColor.AccentSubtle)
				: isEnabled && _isHover ? UiTheme.GetBrushWpf(EnumUiColor.RowHover) : Brushes.Transparent;
			_pathIcon.Fill=UiTheme.GetBrushWpf(!isEnabled ? EnumUiColor.TextDisabled : _isHover || _isPressed ? EnumUiColor.Accent : EnumUiColor.TextSecondary);
		}

		private void Dialer_StateChanged(object? sender,EventArgs e) {
			if(!_textBox.Dispatcher.CheckAccess()) {
				_textBox.Dispatcher.InvokeAsync(Update);
				return;
			}
			Update();
		}

		private void TextBox_TextChanged(object? sender,EventArgs e) {
			if(_borderButton!=null) {
				Update();
			}
		}

		private void TextBox_SizeChanged(object sender,SizeChangedEventArgs e) {
			LayOut();
		}

		private void TextBox_PreviewKeyDown(object sender,KeyEventArgs e) {
			//Ctrl+Enter calls; Enter alone keeps pressing the window's default button.
			if(e.Key!=Key.Enter || Keyboard.Modifiers!=ModifierKeys.Control || _borderButton==null) {
				return;
			}
			e.Handled=true;
			Call();
		}

		private void TextBox_Unloaded(object sender,RoutedEventArgs e) {
			Detach();
		}

		///<summary>Stops listening to the dialer (the box was unloaded with its window; Loaded listens again).</summary>
		public void Detach() {
			if(_isDetached || !_isAttached) {
				return;
			}
			_isDetached=true;
			_isAttached=false;
			_clickToCallDialer.StateChanged-=Dialer_StateChanged;
			_textBox.TextChanged-=TextBox_TextChanged;
			_textBox.textBox.PreviewKeyDown-=TextBox_PreviewKeyDown;
			_textBox.SizeChanged-=TextBox_SizeChanged;
		}

		///<summary>True while it listens to the dialer (the tests check no listener is left).</summary>
		public bool IsListening => _isAttached;
	}
}
