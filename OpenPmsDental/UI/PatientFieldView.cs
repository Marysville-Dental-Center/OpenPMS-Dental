// PII-MASK (docs/specs/private-fields-on-screens.md): how a window shows a masked birth date or Social Security number. In a grid, a cell with "View DOB" or "View SS#" in the row's
// right-click menu, as in the Family module; in a text box, View inside the box at its right end, so that no window needs room for a button.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDental.UI {
	///<summary>A cell that shows a value masked and keeps the whole one for paper and files.</summary>
	public sealed class GridCellPatientField:GridCell {
		public readonly PatientFieldShown PatientFieldShown;

		public GridCellPatientField(PatientFieldShown patientFieldShown):base(patientFieldShown.Text) {
			PatientFieldShown=patientFieldShown;
		}

		public override string TextFull => PatientFieldShown.TextFull;

		public override string TextFile => PatientFieldShown.IsHidden && TextFull=="" ? PatientFieldShown.Text : TextFull;
	}

	public static class PatientFieldView {
		///<summary>Once for a grid: a click with the right button on a masked cell offers to show it, greyed without the right.</summary>
		public static void AddToGrid(GridOD gridOD) {
			gridOD.AddMenuItemProvider((row,col) => {
				if(col<0 || col>=gridOD.ListGridRows[row].Cells.Count || !(gridOD.ListGridRows[row].Cells[col] is GridCellPatientField gridCellPatientField)
					|| !gridCellPatientField.PatientFieldShown.IsHidden)
				{
					return Enumerable.Empty<ToolStripItem>();
				}
				ToolStripMenuItem toolStripMenuItem=new ToolStripMenuItem(GetMenuText(gridCellPatientField.PatientFieldShown.IsSsn)) { Enabled=gridCellPatientField.PatientFieldShown.CanView };
				toolStripMenuItem.Click+=(sender,e) => View(gridOD,row,gridCellPatientField.PatientFieldShown);
				return new ToolStripItem[] { toolStripMenuItem };
			});
		}

		private static string GetMenuText(bool isSsn) {
			if(!isSsn) {
				return Lan.g("PatientFieldView","View DOB");
			}
			return CultureInfo.CurrentCulture.Name.EndsWith("CA",StringComparison.Ordinal) ? Lan.g("PatientFieldView","View SIN") : Lan.g("PatientFieldView","View SS#");
		}

		///<summary>Shows the value in each cell of the row that has it (a row of the form import has it twice).</summary>
		public static void View(GridOD gridOD,int row,PatientFieldShown patientFieldShown) {
			if(!SetupListsL.TrySave(patientFieldShown.View)) {
				return;//its line in the Audit Trail was not written: it stays masked
			}
			foreach(GridCellPatientField gridCellPatientField in gridOD.ListGridRows[row].Cells.OfType<GridCellPatientField>()) {
				if(gridCellPatientField.PatientFieldShown==patientFieldShown) {
					gridCellPatientField.Text=patientFieldShown.Text;
				}
			}
			gridOD.Invalidate();
		}

		///<summary>Paper is never masked: the grid's page is drawn with the whole values. The screen does not get them, as nothing else is painted meanwhile.</summary>
		public static int PrintPage(GridOD gridOD,Func<int> funcPrintPage) {
			List<GridCellPatientField> listGridCells=gridOD.ListGridRows.SelectMany(x => x.Cells.OfType<GridCellPatientField>()).ToList();
			listGridCells.ForEach(x => x.Text=x.TextFile);
			try {
				return funcPrintPage();
			}
			finally {
				listGridCells.ForEach(x => x.Text=x.PatientFieldShown.Text);
			}
		}
	}

	///<summary>A text box that shows the value. One that can be typed in is read-only while the value is masked: what is masked is never read back.</summary>
	public sealed class PatientFieldBox {
		private readonly TextBox _textBox;
		private readonly bool _isReadOnly;
		private UiViewButton? _uiViewButton;

		public PatientFieldBox(TextBox textBox) {
			_textBox=textBox;
			_isReadOnly=textBox.ReadOnly;
			_textBox.SizeChanged+=TextBox_LayoutChanged;
			_textBox.HandleCreated+=TextBox_LayoutChanged;
			_textBox.FontChanged+=TextBox_LayoutChanged;
		}

		public PatientFieldShown? PatientFieldShown { get; private set; }
		///<summary>True while the box shows a mask: its text is nothing to save or to check.</summary>
		public bool IsHidden => PatientFieldShown!=null && PatientFieldShown.IsHidden;
		///<summary>View, while it is there.</summary>
		public Control? Button => _uiViewButton;

		///<summary>Null empties the box.</summary>
		public void Set(PatientFieldShown? patientFieldShown) {
			PatientFieldShown=patientFieldShown;
			ShowText();
		}

		public void View() {
			if(PatientFieldShown==null || !SetupListsL.TrySave(PatientFieldShown.View)) {
				return;//its line in the Audit Trail was not written: it stays masked
			}
			bool isFocused=_uiViewButton!=null && _uiViewButton.Focused;
			ShowText();
			if(isFocused) {
				_textBox.Focus();
			}
		}

		private void ShowText() {
			_textBox.Text=PatientFieldShown?.Text??"";
			_textBox.ReadOnly=_isReadOnly || IsHidden;
			if(PatientFieldShown!=null && PatientFieldShown.CanView) {
				if(_uiViewButton==null) {
					_uiViewButton=new UiViewButton { Name="butView_"+_textBox.Name,Text=Lan.g("PatientFieldView","View") };
					_uiViewButton.Click+=UiViewButton_Click;
					_textBox.Controls.Add(_uiViewButton);
				}
			}
			else if(_uiViewButton!=null) {
				_uiViewButton.Click-=UiViewButton_Click;
				_textBox.Controls.Remove(_uiViewButton);
				_uiViewButton.Dispose();
				_uiViewButton=null;
				ClickToCallField.SetRightMargin(_textBox,0);
			}
			LayOut();
		}

		private void LayOut() {
			if(_uiViewButton==null) {
				return;
			}
			Size size=_textBox.ClientSize;
			int width=Math.Min(size.Width,_uiViewButton.GetWidth());
			_uiViewButton.Bounds=new Rectangle(size.Width-width,0,width,Math.Max(1,size.Height));
			ClickToCallField.SetRightMargin(_textBox,width+1);
		}

		private void TextBox_LayoutChanged(object? sender,EventArgs e) {
			LayOut();
		}

		private void UiViewButton_Click(object? sender,EventArgs e) {
			View();
		}
	}

	///<summary>The word View in a text box, in the theme's accent colour. Reached with Tab, pressed with the space bar or Enter.</summary>
	public sealed class UiViewButton:Control {
		private bool _isHover;
		private bool _isPressed;

		public UiViewButton() {
			SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|ControlStyles.Selectable,true);
			TabStop=true;
			Cursor=Cursors.Default;
			AccessibleRole=AccessibleRole.PushButton;
		}

		///<summary>For the text in the box's font, with half a letter's height on each side.</summary>
		public int GetWidth() {
			return TextRenderer.MeasureText(Text,Font,Size.Empty,TextFormatFlags.NoPadding).Width+Font.Height/2;
		}

		protected override void OnPaint(PaintEventArgs e) {
			using(SolidBrush solidBrush=new SolidBrush(Parent?.BackColor??UiTheme.Surface)) {
				e.Graphics.FillRectangle(solidBrush,ClientRectangle);
			}
			if(_isPressed || _isHover) {
				e.Graphics.FillRectangle(UiTheme.GetBrush(_isPressed ? EnumUiColor.AccentSubtle : EnumUiColor.RowHover),ClientRectangle);//shared, never disposed
			}
			TextRenderer.DrawText(e.Graphics,Text,Font,ClientRectangle,UiTheme.Accent,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding|TextFormatFlags.SingleLine);
			if(Focused && ShowFocusCues) {
				ControlPaint.DrawFocusRectangle(e.Graphics,ClientRectangle);
			}
		}

		protected override void OnMouseEnter(EventArgs e) {
			base.OnMouseEnter(e);
			_isHover=true;
			Invalidate();
		}

		protected override void OnMouseLeave(EventArgs e) {
			base.OnMouseLeave(e);
			_isHover=false;
			_isPressed=false;
			Invalidate();
		}

		protected override void OnMouseDown(MouseEventArgs e) {
			base.OnMouseDown(e);
			_isPressed=e.Button==MouseButtons.Left;
			Invalidate();
		}

		protected override void OnMouseUp(MouseEventArgs e) {
			_isPressed=false;
			Invalidate();
			base.OnMouseUp(e);
		}

		protected override void OnGotFocus(EventArgs e) {
			base.OnGotFocus(e);
			Invalidate();
		}

		protected override void OnLostFocus(EventArgs e) {
			base.OnLostFocus(e);
			Invalidate();
		}

		///<summary>Enter is its own while it has the focus, not the window's default button's.</summary>
		protected override bool IsInputKey(Keys keyData) {
			return keyData==Keys.Enter || base.IsInputKey(keyData);
		}

		protected override void OnKeyDown(KeyEventArgs e) {
			base.OnKeyDown(e);
			if(e.KeyCode==Keys.Space || e.KeyCode==Keys.Enter) {
				e.Handled=true;
				OnClick(EventArgs.Empty);
			}
		}
	}
}
