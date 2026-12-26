// TEXT-LENGTHS (docs/specs/text-lengths.md, section 3): a window's text boxes take no more than their columns hold, and its Save finds what is too long all the same.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using OpenPmsDentalBusiness;
using WF=System.Windows.Forms;

namespace OpenPmsDental {
	///<summary>One per window. Set, once per box, after the window's controls are made: a person cannot type past the width of a varchar column, and a paste that does not fit
	///is cut with one short line under the box. IsTooLong, first in the window's Save: what the program put into a box (an auto note, a quick paste note, dictated
	///text) goes past a box's limit, and a note's column counts bytes; the message names the box, and the window stays open with the text whole.</summary>
	public sealed class TextLimits {
		private const int MILLISECONDS_SHOWN=6000;
		private const int LABEL_DISTANCE_MAX=60;
		private readonly List<Limit> _listLimits=new List<Limit>();
		///<summary>Tests only: a message box's text, and the short line under a box, in place of showing them.</summary>
		public static Action<string>? ActionShowOverride { get; set; }
		///<summary>Tests only: the text on the clipboard.</summary>
		public static Func<string>? FuncGetClipboardOverride { get; set; }

		#region Set
		///<summary>name: what the message calls the box; left out, the text of its label.</summary>
		public void Set<T>(WF.TextBoxBase textBox,string column,string name="") where T:TableBase {
			Set(textBox,ColumnWidths.Get<T>(column),name);
		}

		public void Set<T>(WpfControls.UI.TextBox textBox,string column,string name="") where T:TableBase {
			Set(textBox,ColumnWidths.Get<T>(column),name);
		}

		public void Set<T>(WpfControls.UI.TextRich textRich,string column,string name="") where T:TableBase {
			Set(textRich,ColumnWidths.Get<T>(column),name);
		}

		public void Set(WF.TextBoxBase textBox,ColumnWidth columnWidth,string name="") {
			_listLimits.Add(new Limit(columnWidth,() => name=="" ? GetName(textBox) : name,() => textBox.Text,() => textBox.Focus()) { Box=textBox });
			if(columnWidth.IsBytes) {
				return;
			}
			ColumnWidth columnWidthBox=GetOfBox(columnWidth,textBox.MaxLength);
			textBox.MaxLength=(int)columnWidthBox.Max;
			PasteWatch pasteWatch=new PasteWatch(textBox,columnWidthBox);
			textBox.Disposed+=(sender,e) => pasteWatch.Dispose();
		}

		public void Set(WpfControls.UI.TextBox textBox,ColumnWidth columnWidth,string name="") {
			_listLimits.Add(new Limit(columnWidth,() => name=="" ? GetName(textBox) : name,() => textBox.Text,() => textBox.Focus()) { Box=textBox });
			if(columnWidth.IsBytes) {
				return;
			}
			ColumnWidth columnWidthBox=GetOfBox(columnWidth,textBox.MaxLength);
			textBox.MaxLength=(int)columnWidthBox.Max;
			DataObject.AddPastingHandler(textBox.textBox,(sender,e) => {
				string? pasted=e.DataObject.GetData(DataFormats.UnicodeText) as string;
				string? fitting=GetFitting(pasted,textBox.Text,textBox.SelectedText,columnWidthBox);
				if(fitting==null) {
					return;
				}
				e.CancelCommand();
				textBox.SelectedText=fitting;
				textBox.Select(textBox.SelectionStart+textBox.SelectionLength,0);
				ShowLine(textBox,columnWidthBox);
			});
		}

		///<summary>A box that is to take less than its column keeps its own limit. maxLength 0: none.</summary>
		private static ColumnWidth GetOfBox(ColumnWidth columnWidth,int maxLength) {
			return maxLength<=0 || maxLength>=columnWidth.Max ? columnWidth : new ColumnWidth(columnWidth.Table,columnWidth.Column,maxLength,isBytes:false);
		}

		///<summary>A TextRich has no limit of its own: Save alone finds what is too long.</summary>
		public void Set(WpfControls.UI.TextRich textRich,ColumnWidth columnWidth,string name="") {
			_listLimits.Add(new Limit(columnWidth,() => name=="" ? GetName(textRich) : name,() => textRich.Text,() => textRich.Focus()) { Box=textRich });
		}
		#endregion Set

		#region Save
		///<summary>Whether a box holds more than its column. The first one is named in a message and gets the focus: the caller returns, and nothing is changed.</summary>
		public bool IsTooLong() {
			Limit? limit=_listLimits.Find(x => !x.IsGone && !x.ColumnWidth.Fits(x.FuncGetText()));
			if(limit==null) {
				return false;
			}
			Show(TextFit.GetTooLongText(limit.FuncGetName(),limit.FuncGetText(),limit.ColumnWidth));
			limit.ActionFocus();
			return true;
		}

		///<summary>The same for a text that is in no box: a list of codes a window puts together, a note of an input box.</summary>
		public static bool IsTooLong<T>(string? text,string column,string name) where T:TableBase {
			ColumnWidth columnWidth=ColumnWidths.Get<T>(column);
			if(columnWidth.Fits(text)) {
				return false;
			}
			Show(TextFit.GetTooLongText(name,text!,columnWidth));
			return true;
		}

		private static void Show(string text) {
			if(ActionShowOverride!=null) {
				ActionShowOverride(text);
				return;
			}
			MsgBox.Show(text);
		}
		#endregion Save

		#region Paste
		///<summary>What fits of a pasted text in place of the selected one; null when all of it does, and the box pastes it itself.</summary>
		internal static string? GetFitting(string? pasted,string text,string selected,ColumnWidth columnWidth) {
			if(string.IsNullOrEmpty(pasted)) {
				return null;
			}
			long room=Math.Max(0,columnWidth.Max-columnWidth.GetLength(text)+columnWidth.GetLength(selected));
			ColumnWidth columnWidthRoom=new ColumnWidth(columnWidth.Table,columnWidth.Column,room,columnWidth.IsBytes);
			return columnWidthRoom.Fits(pasted) ? null : TextFit.Start(pasted,columnWidthRoom);
		}

		private static string GetLine(ColumnWidth columnWidth) {
			return Lans.g("TextLimits","The pasted text did not fit: its end was left out. At most")+" "+columnWidth.Max.ToString("N0",CultureInfo.CurrentCulture)+" "
				+Lans.g("TextLimits","characters.");
		}

		private static void ShowLine(FrameworkElement frameworkElement,ColumnWidth columnWidth) {
			if(ActionShowOverride!=null) {
				ActionShowOverride(GetLine(columnWidth));
				return;
			}
			System.Windows.Controls.ToolTip toolTip=new System.Windows.Controls.ToolTip { Content=GetLine(columnWidth),PlacementTarget=frameworkElement,Placement=PlacementMode.Bottom,
				IsOpen=true };
			DispatcherTimer dispatcherTimer=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(MILLISECONDS_SHOWN) };
			dispatcherTimer.Tick+=(sender,e) => {
				dispatcherTimer.Stop();
				toolTip.IsOpen=false;
			};
			dispatcherTimer.Start();
		}

		///<summary>Sees each paste of a Windows Forms box before the box does. A RichTextBox takes Ctrl+V and Shift+Insert without the message for a paste.</summary>
		private sealed class PasteWatch:WF.NativeWindow,IDisposable {
			private const int WM_PASTE=0x0302;
			private const int EM_PASTESPECIAL=0x0440;
			private readonly WF.TextBoxBase _textBox;
			private readonly ColumnWidth _columnWidth;
			private WF.ToolTip? _toolTip;

			public PasteWatch(WF.TextBoxBase textBox,ColumnWidth columnWidth) {
				_textBox=textBox;
				_columnWidth=columnWidth;
				textBox.HandleCreated+=(sender,e) => AssignHandle(textBox.Handle);
				textBox.HandleDestroyed+=(sender,e) => ReleaseHandle();
				if(textBox.IsHandleCreated) {
					AssignHandle(textBox.Handle);
				}
				if(textBox is WF.RichTextBox) {
					textBox.KeyDown+=TextBox_KeyDown;
				}
			}

			private void TextBox_KeyDown(object? sender,WF.KeyEventArgs e) {
				if((e.KeyData==(WF.Keys.Control|WF.Keys.V) || e.KeyData==(WF.Keys.Shift|WF.Keys.Insert)) && IsPasted()) {
					e.Handled=true;
					e.SuppressKeyPress=true;
				}
			}

			protected override void WndProc(ref WF.Message m) {
				if((m.Msg==WM_PASTE || (m.Msg==EM_PASTESPECIAL && _textBox is WF.RichTextBox)) && IsPasted()) {
					return;
				}
				base.WndProc(ref m);
			}

			///<summary>Pastes what fits when not all does. False: the box is to paste it itself.</summary>
			private bool IsPasted() {
				if(_textBox.ReadOnly) {
					return false;
				}
				string pasted;
				try {
					pasted=FuncGetClipboardOverride!=null ? FuncGetClipboardOverride() : WF.Clipboard.GetText();
				}
				catch(System.Runtime.InteropServices.ExternalException) {//another program holds the clipboard: the box says or does what it always did
					return false;
				}
				string? fitting=GetFitting(pasted,_textBox.Text,_textBox.SelectedText,_columnWidth);
				if(fitting==null) {
					return false;
				}
				_textBox.SelectedText=fitting;
				if(ActionShowOverride!=null) {
					ActionShowOverride(GetLine(_columnWidth));
					return true;
				}
				_toolTip=_toolTip??new WF.ToolTip();
				_toolTip.Show(GetLine(_columnWidth),_textBox,0,_textBox.Height,MILLISECONDS_SHOWN);
				return true;
			}

			public void Dispose() {
				ReleaseHandle();
				_toolTip?.Dispose();
			}
		}
		#endregion Paste

		#region Names
		private static string GetName(WF.TextBoxBase textBox) {
			IEnumerable<(string,Rect)> listLabels=(textBox.Parent?.Controls.OfType<WF.Label>()??Enumerable.Empty<WF.Label>()).Where(x => x.Text.Trim()!="")
				.Select(x => (x.Text,new Rect(x.Left,x.Top,x.Width,x.Height)));
			return GetName(textBox.Name,new Rect(textBox.Left,textBox.Top,textBox.Width,textBox.Height),listLabels);
		}

		private static string GetName(FrameworkElement frameworkElement) {
			List<(string,Rect)> listLabels=new List<(string,Rect)>();
			if(frameworkElement.Parent is System.Windows.Controls.Panel panel) {
				listLabels=panel.Children.OfType<WpfControls.UI.Label>().Where(x => x.Text.Trim()!="").Select(x => (x.Text,GetRect(x,panel))).ToList();
				return GetName(frameworkElement.Name,GetRect(frameworkElement,panel),listLabels);
			}
			return GetName(frameworkElement.Name,Rect.Empty,listLabels);
		}

		private static Rect GetRect(FrameworkElement frameworkElement,System.Windows.Controls.Panel panel) {
			return new Rect(frameworkElement.TranslatePoint(new Point(0,0),panel),new Size(frameworkElement.ActualWidth,frameworkElement.ActualHeight));
		}

		///<summary>The text of the label before the box on its line, else of the one above it, without & and what is in parentheses; without one, the box's name in the code.
		///</summary>
		internal static string GetName(string nameBox,Rect rectBox,IEnumerable<(string text,Rect rect)> listLabels) {
			string? label=null;
			double distanceBest=double.MaxValue;
			foreach((string text,Rect rect) in rectBox.IsEmpty ? Enumerable.Empty<(string,Rect)>() : listLabels) {
				bool isBefore=rect.Right<=rectBox.Left+10 && rect.Top<rectBox.Top+20 && rect.Bottom>rectBox.Top;
				bool isAbove=rect.Bottom<=rectBox.Top+8 && rect.Left<rectBox.Right && rect.Right>rectBox.Left;
				double distance=isBefore ? rectBox.Left-rect.Right : isAbove ? rectBox.Top-rect.Bottom+1 : double.MaxValue;
				if((isBefore || isAbove) && distance<=LABEL_DISTANCE_MAX && distance<distanceBest) {
					distanceBest=distance;
					label=text;
				}
			}
			if(label==null) {
				return Regex.Replace(Regex.Replace(nameBox,"^text",""),"(?<=[a-z])(?=[A-Z])"," ");
			}
			return Regex.Replace(label.Replace("&",""),@"\s*\(.*\)|\s*:\s*$|[\r\n]+"," ").Trim();
		}
		#endregion Names

		private sealed class Limit {
			public ColumnWidth ColumnWidth { get; }
			public Func<string> FuncGetName { get; }
			public Func<string> FuncGetText { get; }
			public Action ActionFocus { get; }
			public object Box { get; set; }=new object();

			///<summary>A box that was removed with its window's part says nothing any more.</summary>
			public bool IsGone => Box is WF.Control control && control.IsDisposed;

			public Limit(ColumnWidth columnWidth,Func<string> funcGetName,Func<string> funcGetText,Action actionFocus) {
				ColumnWidth=columnWidth;
				FuncGetName=funcGetName;
				FuncGetText=funcGetText;
				ActionFocus=actionFocus;
			}
		}
	}
}
