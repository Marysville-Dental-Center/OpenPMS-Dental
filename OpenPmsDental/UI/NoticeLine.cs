// API-READS, piece L5 (docs/specs/api-reads.md, sections 4.4 and 15.2; owner, 2026-12-27: "Somewhere more visible"): the line across the main window, under the menu bar, that says that
// changes made on other computers may not show by themselves now, with Refresh for the module on the screen. It has no height while there is nothing to say.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using System.Windows.Forms;
using CodeBase;

namespace OpenPmsDental.UI {
	///<summary>Docked at the top of a window by its layout manager, which every method here is given: it scales the line with the rest of the window.</summary>
	public class NoticeLine:Panel {
		///<summary>At 96 dpi: a button's height and 2 above and under it.</summary>
		public const int HEIGHT_SHOWN=28;
		private const int HEIGHT_BUTTON=24;
		private const int WIDTH_BUTTON=75;
		private readonly System.Windows.Forms.Label _label;
		private readonly Button _butRefresh;
		///<summary>Not the button's own Visible, which is also false while the line is hidden.</summary>
		private bool _hasRefresh;

		public event EventHandler? RefreshClick;

		public NoticeLine() {
			BackColor=UiTheme.WarningSubtle;
			Height=0;
			Visible=false;
			_label=new System.Windows.Forms.Label { Name="labelNotice",AutoSize=false,AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft,UseMnemonic=false,
				ForeColor=UiTheme.Text,BackColor=UiTheme.WarningSubtle,Bounds=new Rectangle(UiGrid.PAD,2,400,HEIGHT_BUTTON) };
			_butRefresh=new Button { Name="butNoticeRefresh",Text="Refresh",Bounds=new Rectangle(420,2,WIDTH_BUTTON,HEIGHT_BUTTON) };
			_butRefresh.Click+=(sender,e) => RefreshClick?.Invoke(this,e);
			Controls.Add(_label);
			Controls.Add(_butRefresh);
		}

		///<summary>What it says; "" while it is not there.</summary>
		public string Notice { get; private set; }="";

		///<summary>True when the line came or went, so that the window has to lay itself out again. Another text in a line that is there moves nothing else.</summary>
		public bool SetNotice(string notice,bool hasRefresh,LayoutManagerForms layoutManager) {
			bool isChanged=(notice=="")!=(Notice=="");
			Notice=notice;
			if(notice!="") {
				_label.Text=notice;
				_butRefresh.Text=Lan.g(this,"Refresh");//not in the constructor: the main window is made before there is a database
			}
			_hasRefresh=hasRefresh;
			_butRefresh.Visible=hasRefresh;
			if(isChanged) {
				Visible=notice!="";
				layoutManager.MoveHeight(this,notice=="" ? 0 : layoutManager.Scale(HEIGHT_SHOWN));
			}
			LayOut(layoutManager);
			return isChanged;
		}

		///<summary>The text as wide as it is, and Refresh beside it; in a window too narrow for both, Refresh stays and the text ends in dots. After the window has given the line its width.</summary>
		public void LayOut(LayoutManagerForms layoutManager) {
			if(Notice=="") {
				return;
			}
			int pad=layoutManager.Scale(UiGrid.PAD);
			int top=layoutManager.Scale(2);
			int height=layoutManager.Scale(HEIGHT_BUTTON);
			int widthButton=layoutManager.Scale(WIDTH_BUTTON);
			int widthMost=Width-2*pad;
			if(_hasRefresh) {
				widthMost-=widthButton+pad;
			}
			int widthText=TextRenderer.MeasureText(_label.Text,_label.Font).Width+layoutManager.Scale(4);
			int width=Math.Max(0,Math.Min(widthText,widthMost));
			layoutManager.Move(_label,new Rectangle(pad,top,width,height));
			layoutManager.Move(_butRefresh,new Rectangle(pad+width+pad,top,widthButton,height));
		}

		protected override void OnPaint(PaintEventArgs e) {
			base.OnPaint(e);
			using Pen pen=new Pen(UiTheme.Stroke);
			e.Graphics.DrawLine(pen,0,Height-1,Width,Height-1);
		}
	}
}
