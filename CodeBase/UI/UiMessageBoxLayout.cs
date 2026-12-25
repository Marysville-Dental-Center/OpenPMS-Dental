// THEMED-MSGBOX (docs/specs/themed-message-box.md, section 2; docs/port-notes/THEMED-MSGBOX.md): the rules of the program's themed message box,
// with no window, so a test checks every kind: the buttons of each MessageBoxButtons kind in Windows' order with Windows' English texts and
// access keys, the default button, what Esc, the close box and Windows' WM_COMMAND ids answer, the icons and their tokens, the clipboard
// text, the mapping between the Windows Forms and the WPF types, and the window's layout from measured text.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace CodeBase {
	///<summary>The rules of the themed message box (UiMessageBox), without a window.</summary>
	public static class UiMessageBoxLayout {
		#region Numbers (96 dpi px)
		///<summary>The content's distance from the window's edges (the icon and the text).</summary>
		public const int PAD_CONTENT=UiTheme.SPACE_12;
		///<summary>The icon's square.</summary>
		public const int SIZE_ICON=32;
		///<summary>Between the icon and the text.</summary>
		public const int GAP_ICON_TEXT=UiTheme.SPACE_12;
		///<summary>Between the text and the button row.</summary>
		public const int GAP_TEXT_BUTTONS=UiGrid.SECTION_GAP;
		///<summary>The button row's distance from the window's bottom and right edges.</summary>
		public const int PAD_BUTTONS=UiGrid.PAD;
		///<summary>Between two buttons.</summary>
		public const int GAP_BUTTONS=UiGrid.DIALOG_GAP;
		///<summary>A button's smallest size: the program's dialog buttons.</summary>
		public const int WIDTH_BUTTON=75;
		public const int HEIGHT_BUTTON=24;
		///<summary>The text's widest line.</summary>
		public const int WIDTH_TEXT_MAX=560;
		///<summary>The text's share of the monitor's working area, across and down, beyond which it wraps (across) or scrolls (down).</summary>
		public const double SHARE_WORKING_AREA=0.6;
		///<summary>Room the title band needs beside its caption: the band's icon and the close box with their margins.</summary>
		public const int WIDTH_TITLE_EXTRA=96;
		///<summary>The flags the text is measured and drawn with: lines break at words, a word longer than the line anywhere, tabs expand, an
		///ampersand shows as it is (as Windows' box shows it).</summary>
		public const TextFormatFlags FLAGS_TEXT=TextFormatFlags.WordBreak|TextFormatFlags.TextBoxControl|TextFormatFlags.ExpandTabs
			|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|TextFormatFlags.Left|TextFormatFlags.Top;
		#endregion Numbers (96 dpi px)

		#region Windows' ids
		public const int IDOK=1;
		public const int IDCANCEL=2;
		public const int IDABORT=3;
		public const int IDRETRY=4;
		public const int IDIGNORE=5;
		public const int IDYES=6;
		public const int IDNO=7;
		public const int IDTRYAGAIN=10;
		public const int IDCONTINUE=11;
		#endregion Windows' ids

		#region Buttons
		///<summary>The answers of the kind's buttons, left to right, in Windows' order. An unknown kind is OK alone, as Windows shows it.</summary>
		public static DialogResult[] GetButtonResults(MessageBoxButtons messageBoxButtons) {
			switch(messageBoxButtons) {
				case MessageBoxButtons.OKCancel:
					return new[] { DialogResult.OK,DialogResult.Cancel };
				case MessageBoxButtons.AbortRetryIgnore:
					return new[] { DialogResult.Abort,DialogResult.Retry,DialogResult.Ignore };
				case MessageBoxButtons.YesNoCancel:
					return new[] { DialogResult.Yes,DialogResult.No,DialogResult.Cancel };
				case MessageBoxButtons.YesNo:
					return new[] { DialogResult.Yes,DialogResult.No };
				case MessageBoxButtons.RetryCancel:
					return new[] { DialogResult.Retry,DialogResult.Cancel };
				case MessageBoxButtons.CancelTryContinue:
					return new[] { DialogResult.Cancel,DialogResult.TryAgain,DialogResult.Continue };
				default:
					return new[] { DialogResult.OK };
			}
		}

		///<summary>A button's text with its access key (Windows' English texts; the owner, 2026-12-16: English). OK and Cancel have none, as in
		///Windows' box.</summary>
		public static string GetButtonText(DialogResult dialogResult) {
			switch(dialogResult) {
				case DialogResult.OK:
					return "OK";
				case DialogResult.Cancel:
					return "Cancel";
				case DialogResult.Abort:
					return "&Abort";
				case DialogResult.Retry:
					return "&Retry";
				case DialogResult.Ignore:
					return "&Ignore";
				case DialogResult.Yes:
					return "&Yes";
				case DialogResult.No:
					return "&No";
				case DialogResult.TryAgain:
					return "&Try Again";
				case DialogResult.Continue:
					return "&Continue";
				default:
					return "";
			}
		}

		///<summary>The index of the default button: Button1 to Button3 from the left; one past the last button means the first, as Windows.</summary>
		public static int GetDefaultIndex(MessageBoxButtons messageBoxButtons,MessageBoxDefaultButton messageBoxDefaultButton) {
			int count=GetButtonResults(messageBoxButtons).Length;
			int index;
			switch(messageBoxDefaultButton) {
				case MessageBoxDefaultButton.Button2:
					index=1;
					break;
				case MessageBoxDefaultButton.Button3:
					index=2;
					break;
				case MessageBoxDefaultButton.Button4:
					index=3;
					break;
				default:
					index=0;
					break;
			}
			return index<count ? index : 0;
		}

		///<summary>What Esc and the close box answer, as Windows: Cancel when the box has a Cancel button, OK on an OK-only box, and None (nothing
		///happens; the box has no close box) on Yes/No and Abort/Retry/Ignore.</summary>
		public static DialogResult GetEscapeResult(MessageBoxButtons messageBoxButtons) {
			DialogResult[] arrayResults=GetButtonResults(messageBoxButtons);
			if(Array.IndexOf(arrayResults,DialogResult.Cancel)>=0) {
				return DialogResult.Cancel;
			}
			if(arrayResults.Length==1 && arrayResults[0]==DialogResult.OK) {
				return DialogResult.OK;
			}
			return DialogResult.None;
		}

		///<summary>True when the box has a close box (and Esc answers): GetEscapeResult is not None.</summary>
		public static bool HasCloseBox(MessageBoxButtons messageBoxButtons) {
			return GetEscapeResult(messageBoxButtons)!=DialogResult.None;
		}

		///<summary>What a WM_COMMAND with one of Windows' ids answers, as Windows' box: the button of that id when the box has it; IDCANCEL
		///answers what Esc answers; any other id None (ignored).</summary>
		public static DialogResult GetResultForCommandId(MessageBoxButtons messageBoxButtons,int id) {
			if(id==IDCANCEL) {
				return GetEscapeResult(messageBoxButtons);
			}
			DialogResult dialogResult;
			switch(id) {
				case IDOK:
					dialogResult=DialogResult.OK;
					break;
				case IDABORT:
					dialogResult=DialogResult.Abort;
					break;
				case IDRETRY:
					dialogResult=DialogResult.Retry;
					break;
				case IDIGNORE:
					dialogResult=DialogResult.Ignore;
					break;
				case IDYES:
					dialogResult=DialogResult.Yes;
					break;
				case IDNO:
					dialogResult=DialogResult.No;
					break;
				case IDTRYAGAIN:
					dialogResult=DialogResult.TryAgain;
					break;
				case IDCONTINUE:
					dialogResult=DialogResult.Continue;
					break;
				default:
					return DialogResult.None;
			}
			return Array.IndexOf(GetButtonResults(messageBoxButtons),dialogResult)>=0 ? dialogResult : DialogResult.None;
		}
		#endregion Buttons

		#region Icons
		///<summary>The icon's glyph: None for no icon (or an unknown value).</summary>
		public static UiGlyph GetIconGlyph(MessageBoxIcon messageBoxIcon) {
			switch(messageBoxIcon) {
				case MessageBoxIcon.Information://Asterisk
					return UiGlyph.MessageInformation;
				case MessageBoxIcon.Question:
					return UiGlyph.MessageQuestion;
				case MessageBoxIcon.Warning://Exclamation
					return UiGlyph.MessageWarning;
				case MessageBoxIcon.Error://Hand, Stop
					return UiGlyph.MessageError;
				default:
					return UiGlyph.None;
			}
		}

		///<summary>The token the icon is drawn in: Accent for Information and Question, Warning, Danger for Error.</summary>
		public static EnumUiColor GetIconToken(MessageBoxIcon messageBoxIcon) {
			switch(messageBoxIcon) {
				case MessageBoxIcon.Warning:
					return EnumUiColor.Warning;
				case MessageBoxIcon.Error:
					return EnumUiColor.Danger;
				default:
					return EnumUiColor.Accent;
			}
		}

		///<summary>The icon's accessible name; empty for no icon.</summary>
		public static string GetIconName(MessageBoxIcon messageBoxIcon) {
			switch(messageBoxIcon) {
				case MessageBoxIcon.Information:
					return "Information";
				case MessageBoxIcon.Question:
					return "Question";
				case MessageBoxIcon.Warning:
					return "Warning";
				case MessageBoxIcon.Error:
					return "Error";
				default:
					return "";
			}
		}

		///<summary>The sound type Windows' box plays (MessageBeep): the icon's MB_ICON value, MB_OK (0) for no icon.</summary>
		public static uint GetBeepType(MessageBoxIcon messageBoxIcon) {
			return GetIconGlyph(messageBoxIcon)==UiGlyph.None ? 0u : (uint)messageBoxIcon;
		}
		#endregion Icons

		#region Clipboard
		///<summary>The box as Ctrl+C puts it on the clipboard, in Windows' format: dashed lines around the caption, the text and the buttons (their
		///texts without access keys, each followed by three spaces).</summary>
		public static string GetCopyText(string? caption,string? text,MessageBoxButtons messageBoxButtons,string[]? arrayLabels=null) {
			const string line="---------------------------";
			StringBuilder stringBuilder=new StringBuilder();
			stringBuilder.Append(line).Append("\r\n");
			stringBuilder.Append(caption??"").Append("\r\n");
			stringBuilder.Append(line).Append("\r\n");
			stringBuilder.Append(NormalizeLineBreaks(text??"")).Append("\r\n");
			stringBuilder.Append(line).Append("\r\n");
			DialogResult[] arrayResults=GetButtonResults(messageBoxButtons);
			for(int i=0;i<arrayResults.Length;i++) {
				stringBuilder.Append(arrayLabels==null ? GetButtonText(arrayResults[i]).Replace("&","") : arrayLabels[i]).Append("   ");
			}
			stringBuilder.Append("\r\n");
			stringBuilder.Append(line).Append("\r\n");
			return stringBuilder.ToString();
		}

		///<summary>The text with every line break as CR LF (a text field shows only those).</summary>
		public static string NormalizeLineBreaks(string text) {
			return (text??"").Replace("\r\n","\n").Replace("\r","\n").Replace("\n","\r\n");
		}
		#endregion Clipboard

		#region WPF
		///<summary>The Windows Forms kind of a WPF MessageBoxButton (the same buttons).</summary>
		public static MessageBoxButtons ToWinForms(System.Windows.MessageBoxButton messageBoxButton) {
			switch(messageBoxButton) {
				case System.Windows.MessageBoxButton.OKCancel:
					return MessageBoxButtons.OKCancel;
				case System.Windows.MessageBoxButton.YesNoCancel:
					return MessageBoxButtons.YesNoCancel;
				case System.Windows.MessageBoxButton.YesNo:
					return MessageBoxButtons.YesNo;
				default:
					return MessageBoxButtons.OK;
			}
		}

		///<summary>The Windows Forms icon of a WPF MessageBoxImage (the same icons).</summary>
		public static MessageBoxIcon ToWinForms(System.Windows.MessageBoxImage messageBoxImage) {
			switch(messageBoxImage) {
				case System.Windows.MessageBoxImage.Information:
					return MessageBoxIcon.Information;
				case System.Windows.MessageBoxImage.Question:
					return MessageBoxIcon.Question;
				case System.Windows.MessageBoxImage.Warning:
					return MessageBoxIcon.Warning;
				case System.Windows.MessageBoxImage.Error:
					return MessageBoxIcon.Error;
				default:
					return MessageBoxIcon.None;
			}
		}

		///<summary>The default button of a WPF call: the button that answers defaultResult, else the first.</summary>
		public static MessageBoxDefaultButton ToDefaultButton(System.Windows.MessageBoxButton messageBoxButton,
			System.Windows.MessageBoxResult messageBoxResultDefault)
		{
			int index=Array.IndexOf(GetButtonResults(ToWinForms(messageBoxButton)),ToWinForms(messageBoxResultDefault));
			switch(index) {
				case 1:
					return MessageBoxDefaultButton.Button2;
				case 2:
					return MessageBoxDefaultButton.Button3;
				default:
					return MessageBoxDefaultButton.Button1;
			}
		}

		///<summary>The Windows Forms answer of a WPF MessageBoxResult.</summary>
		public static DialogResult ToWinForms(System.Windows.MessageBoxResult messageBoxResult) {
			switch(messageBoxResult) {
				case System.Windows.MessageBoxResult.OK:
					return DialogResult.OK;
				case System.Windows.MessageBoxResult.Cancel:
					return DialogResult.Cancel;
				case System.Windows.MessageBoxResult.Yes:
					return DialogResult.Yes;
				case System.Windows.MessageBoxResult.No:
					return DialogResult.No;
				default:
					return DialogResult.None;
			}
		}

		///<summary>The WPF answer of a Windows Forms DialogResult (a WPF box has only OK, Cancel, Yes and No).</summary>
		public static System.Windows.MessageBoxResult ToWpf(DialogResult dialogResult) {
			switch(dialogResult) {
				case DialogResult.OK:
					return System.Windows.MessageBoxResult.OK;
				case DialogResult.Cancel:
					return System.Windows.MessageBoxResult.Cancel;
				case DialogResult.Yes:
					return System.Windows.MessageBoxResult.Yes;
				case DialogResult.No:
					return System.Windows.MessageBoxResult.No;
				default:
					return System.Windows.MessageBoxResult.None;
			}
		}
		#endregion WPF

		#region Layout
		///<summary>Lays the box out in device pixels at the scale. measureText gives the text's size wrapped at a width (int.MaxValue: unwrapped),
		///heightLine one line's height, arrayButtonTextWidths the buttons' text widths, captionWidth the caption's width in the title font;
		///sizeWorkingArea is the monitor's working area.
		///The text scrolls (in a text field of the returned height, with room for its scroll bar) when it is taller than its share of the
		///working area. The client size is the content's, without the title band (UiPlainFrame adds the band at Load).</summary>
		public static UiMessageBoxLayoutResult Compute(float scale,bool hasIcon,Func<int,Size> measureText,int heightLine,int[] arrayButtonTextWidths,
			int captionWidth,Size sizeWorkingArea,int widthScrollBar)
		{
			Func<int,int> s=val96 => (int)Math.Round(val96*scale);
			UiMessageBoxLayoutResult result=new UiMessageBoxLayoutResult();
			int pad=s(PAD_CONTENT);
			int sizeIcon=hasIcon ? s(SIZE_ICON) : 0;
			int gapIcon=hasIcon ? s(GAP_ICON_TEXT) : 0;
			int widthTextMax=Math.Min(s(WIDTH_TEXT_MAX),(int)(sizeWorkingArea.Width*SHARE_WORKING_AREA));
			int heightTextMax=(int)(sizeWorkingArea.Height*SHARE_WORKING_AREA);
			Size sizeText=measureText(int.MaxValue);
			if(sizeText.Width>widthTextMax) {
				sizeText=measureText(widthTextMax);
			}
			result.IsScrolling=sizeText.Height>heightTextMax;
			int widthText=Math.Max(sizeText.Width,1);
			int heightText=Math.Max(sizeText.Height,1);
			if(result.IsScrolling) {
				widthText=widthTextMax+widthScrollBar;
				heightText=heightTextMax;
			}
			//buttons
			int heightButton=s(HEIGHT_BUTTON);
			int[] arrayWidths=new int[arrayButtonTextWidths.Length];
			int widthRow=0;
			for(int i=0;i<arrayWidths.Length;i++) {
				arrayWidths[i]=Math.Max(s(WIDTH_BUTTON),arrayButtonTextWidths[i]+2*s(UiTheme.PADDING_BUTTON_TEXT));
				widthRow+=arrayWidths[i]+(i>0 ? s(GAP_BUTTONS) : 0);
			}
			int widthContent=pad+sizeIcon+gapIcon+widthText+pad;
			int widthButtons=s(PAD_BUTTONS)+widthRow+s(PAD_BUTTONS);
			int widthCaption=captionWidth+s(WIDTH_TITLE_EXTRA);
			int widthClient=Math.Max(widthContent,Math.Max(widthButtons,widthCaption));
			int heightContent=Math.Max(sizeIcon,heightText);
			//the icon and the text: a one-line text sits centred on the icon
			result.RectangleIcon=hasIcon ? new Rectangle(pad,pad,sizeIcon,sizeIcon) : Rectangle.Empty;
			int yText=pad;
			bool isOneLine=!result.IsScrolling && heightText<=heightLine;
			if(hasIcon && isOneLine && heightText<sizeIcon) {
				yText=pad+(sizeIcon-heightText)/2;
			}
			result.RectangleText=new Rectangle(pad+sizeIcon+gapIcon,yText,widthText,heightText);
			int yButtons=pad+heightContent+s(GAP_TEXT_BUTTONS);
			result.ArrayRectangleButtons=new Rectangle[arrayWidths.Length];
			int x=widthClient-s(PAD_BUTTONS)-widthRow;
			for(int i=0;i<arrayWidths.Length;i++) {
				result.ArrayRectangleButtons[i]=new Rectangle(x,yButtons,arrayWidths[i],heightButton);
				x+=arrayWidths[i]+s(GAP_BUTTONS);
			}
			result.SizeClient=new Size(widthClient,yButtons+heightButton+s(PAD_BUTTONS));
			return result;
		}
		#endregion Layout
	}

	///<summary>Where the parts of the themed message box go, in device pixels, from the client area's top left without the title band.</summary>
	public sealed class UiMessageBoxLayoutResult {
		public Rectangle RectangleIcon;
		public Rectangle RectangleText;
		public Rectangle[] ArrayRectangleButtons=new Rectangle[0];
		public Size SizeClient;
		///<summary>True when the text is taller than its share of the working area: it shows in a read-only text field that scrolls.</summary>
		public bool IsScrolling;
	}
}
