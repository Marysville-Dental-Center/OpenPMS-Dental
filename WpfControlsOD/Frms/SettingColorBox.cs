// A setting that is a colour (docs/specs/api-practice-settings.md, section 3.1), the same in Edit Setting and in the Workflow window's form: the code
// (#rrggbb), which can be typed, the colour beside it, which follows the typing, and Pick color..., which opens the program's colour window.
// The colour shown is the practice's data; the frame and the rest come from the tokens.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Windows;
using System.Windows.Media;
using CodeBase;
using OpenPmsDentalBusiness.Api;
using WpfControls.UI;

namespace OpenPmsDental {
	///<summary>A colour's code, its swatch and Pick color..., 23 px high and WidthAll wide.</summary>
	public class SettingColorBox:System.Windows.Controls.Grid {
		private const double WidthText=80;
		private const double WidthSwatch=30;
		private const double WidthButton=90;
		public const double WidthAll=WidthText+UiGrid.LABEL_GAP+WidthSwatch+UiGrid.LABEL_GAP+WidthButton;
		private readonly TextBox _textBox=new TextBox();
		private readonly System.Windows.Controls.Border _borderSwatch=new System.Windows.Controls.Border();
		private readonly Button _button=new Button();

		///<summary>The colour that the window starts from when the box has none (the setting's default); "" for white.</summary>
		public string TextDefault { get; set; }="";

		///<summary>Opens the colour window on a colour and returns the one chosen, or null (Cancel). The tests put their own in its place.</summary>
		public Func<Color,Color?> FuncPick { get; set; }=ShowColorDialog;

		///<summary>The code was typed, or a colour was picked; also when the program sets Text.</summary>
		public event EventHandler? TextChanged;

		public SettingColorBox() {
			Width=WidthAll;
			Height=UiGrid.FIELD_HEIGHT;
			_textBox.Width=WidthText;
			_textBox.MaxLength=200;//a stored text that is not a colour is shown whole
			_textBox.TextChanged+=(sender,e) => {
				ShowSwatch();
				TextChanged?.Invoke(this,EventArgs.Empty);
			};
			_borderSwatch.Width=WidthSwatch;
			_borderSwatch.BorderThickness=new Thickness(1);
			_borderSwatch.BorderBrush=new SolidColorBrush(UiTheme.GetColorWpf(EnumUiColor.StrokeStrong));
			_borderSwatch.SnapsToDevicePixels=true;
			_button.Width=WidthButton;
			_button.Text="Pick color...";
			_button.Click+=(sender,e) => Pick();
			double x=0;
			foreach(FrameworkElement frameworkElement in new FrameworkElement[] { _textBox,_borderSwatch,_button }) {
				frameworkElement.Height=UiGrid.FIELD_HEIGHT;
				frameworkElement.HorizontalAlignment=HorizontalAlignment.Left;
				frameworkElement.VerticalAlignment=VerticalAlignment.Top;
				frameworkElement.Margin=new Thickness(x,0,0,0);
				Children.Add(frameworkElement);
				x+=frameworkElement.Width+UiGrid.LABEL_GAP;
			}
			ShowSwatch();
		}

		///<summary>The code as typed.</summary>
		public string Text {
			get {
				return _textBox.Text;
			}
			set {
				_textBox.Text=value;
				ShowSwatch();
			}
		}

		///<summary>The colour shown beside the code, or null while the text is not a colour.</summary>
		public Color? ColorShown {
			get {
				return ToColor(_textBox.Text);
			}
		}

		public bool ReadOnly {
			get {
				return _textBox.ReadOnly;
			}
			set {
				_textBox.ReadOnly=value;
				_textBox.ColorText=UiTheme.GetColorWpf(value ? EnumUiColor.TextSecondary : EnumUiColor.Text);
				_button.IsEnabled=!value;
			}
		}

		///<summary>A text #rrggbb as a colour to draw; null for any other text.</summary>
		public static Color? ToColor(string? text) {
			if(!ApiSettingColor.TryParse(text,out byte red,out byte green,out byte blue)) {
				return null;
			}
			return Color.FromRgb(red,green,blue);
		}

		///<summary>Pick color...: the colour window on the colour there is, else on the default; OK writes its code into the box.</summary>
		public void Pick() {
			if(ReadOnly) {
				return;
			}
			Color? color=FuncPick(ColorShown??ToColor(TextDefault)??Colors.White);
			if(color!=null) {
				Text=ApiSettingColor.Format(color.Value.R,color.Value.G,color.Value.B);
			}
		}

		private static Color? ShowColorDialog(Color color) {
			FrmColorDialog frmColorDialog=new FrmColorDialog();
			frmColorDialog.Color=color;
			frmColorDialog.ShowDialog();
			return frmColorDialog.IsDialogOK ? (Color?)frmColorDialog.Color : null;
		}

		private void ShowSwatch() {
			Color? color=ColorShown;
			_borderSwatch.Visibility=color==null ? Visibility.Hidden : Visibility.Visible;//an empty frame would look like white
			if(color!=null) {
				_borderSwatch.Background=new SolidColorBrush(color.Value);
			}
		}
	}
}
