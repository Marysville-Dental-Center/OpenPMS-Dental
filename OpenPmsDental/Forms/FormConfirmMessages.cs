// PARITY-WEB (docs/specs/parity-web.md, section 12): before the Confirmation List sends: who gets a message and how it reads, who is left out, and the text, which can be changed for this once.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class FormConfirmMessages:FormODBase {
		///<summary>FormTxtMsgEdit refuses a longer one.</summary>
		public const int TEXT_MAX=160;
		private readonly List<ConfirmMessageRow> _listRows;
		private readonly List<string> _listNamesLeftOut;
		private readonly bool _isText;
		private readonly bool _isGrouped;
		///<summary>As the grid shows them; what is sent when the window closes with OK.</summary>
		public List<ConfirmMessage> ListMessages { get; private set; }=new List<ConfirmMessage>();
		///<summary>Of the e-mails.</summary>
		public string Subject => textSubject.Text;

		///<summary>listNamesLeftOut: those chosen who have no wireless phone, no consent to texts, or no e-mail address.</summary>
		public FormConfirmMessages(List<ConfirmMessageRow> listRows,List<string> listNamesLeftOut,bool isText,bool isGrouped) {
			InitializeComponent();
			InitializeLayoutManager();
			_listRows=listRows;
			_listNamesLeftOut=listNamesLeftOut;
			_isText=isText;
			_isGrouped=isGrouped;
			Lan.F(this);
		}

		private void FormConfirmMessages_Load(object? sender,EventArgs e) {
			textSubject.Text=PrefC.GetString(PrefName.ConfirmEmailSubject);
			textMessage.Text=PrefC.GetString(_isText ? PrefName.ConfirmTextMessage : PrefName.ConfirmEmailMessage);
			textFamily.Text=PrefC.GetString(_isText ? PrefName.ConfirmTextFamMessage : PrefName.ConfirmEmailFamMessage);
			//Without the subject of an e-mail and without families their rows are closed up
			int top=textSubject.Top;
			foreach((Label label,TextBox textBox,bool isShown) in new[] { (labelSubject,textSubject,!_isText),(labelMessage,textMessage,true),(labelFamily,textFamily,_isGrouped) }) {
				label.Visible=isShown;
				textBox.Visible=isShown;
				if(isShown) {
					LayoutManager.MoveLocation(label,new System.Drawing.Point(label.Left,top));
					LayoutManager.MoveLocation(textBox,new System.Drawing.Point(textBox.Left,top));
					top=textBox.Bottom+LayoutManager.Scale(8);
				}
			}
			LayoutManager.MoveLocation(labelOnce,new System.Drawing.Point(labelOnce.Left,top));
			top=labelOnce.Bottom+LayoutManager.Scale(8);
			LayoutManager.Move(gridMain,new System.Drawing.Rectangle(gridMain.Left,top,gridMain.Width,gridMain.Bottom-top));
			FillGrid();
			textMessage.TextChanged+=text_TextChanged;
			textFamily.TextChanged+=text_TextChanged;
		}

		///<summary>The grid follows when the typing stops for a moment.</summary>
		private void text_TextChanged(object? sender,EventArgs e) {
			timerFill.Stop();
			timerFill.Start();
		}

		private void timerFill_Tick(object? sender,EventArgs e) {
			FillGrid();
		}

		private void FillGrid() {
			timerFill.Stop();
			ListMessages=ConfirmMessages.Make(_listRows,_isGrouped,textMessage.Text,textFamily.Text);
			Text=Lan.g(this,_isText ? "Send Text Messages" : "Send E-mails")+" ("+ListMessages.Count.ToString("N0")+")";
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			gridMain.Columns.Add(new GridColumn(Lan.g("TableConfirmMessages","Patient"),150));
			gridMain.Columns.Add(new GridColumn(Lan.g("TableConfirmMessages","To"),170));
			if(_isText) {
				gridMain.Columns.Add(new GridColumn(Lan.g("TableConfirmMessages","Length"),55,HorizontalAlignment.Center));
			}
			gridMain.Columns.Add(new GridColumn(Lan.g("TableConfirmMessages","Message"),300) { IsWidthDynamic=true });
			gridMain.ListGridRows.Clear();
			foreach(ConfirmMessage confirmMessage in ListMessages) {
				GridRow gridRow=new GridRow(string.Join("\r\n",confirmMessage.ListRows.Select(x => x.Name).Distinct()),confirmMessage.ListRows.Last().Address);
				if(_isText) {
					gridRow.Cells.Add(confirmMessage.Text.Length.ToString());
				}
				gridRow.Cells.Add(confirmMessage.Text);
				gridRow.Bold=IsTooLong(confirmMessage);
				gridMain.ListGridRows.Add(gridRow);
			}
			foreach(string name in _listNamesLeftOut) {
				GridRow gridRow=new GridRow(name,"");
				if(_isText) {
					gridRow.Cells.Add("");
				}
				gridRow.Cells.Add(Lan.g(this,_isText ? "Left out: no wireless phone, or no consent to text messages." : "Left out: no e-mail address."));
				gridMain.ListGridRows.Add(gridRow);
			}
			gridMain.EndUpdate();
		}

		private bool IsTooLong(ConfirmMessage confirmMessage) {
			return _isText && confirmMessage.Text.Length>TEXT_MAX;
		}

		private void butSend_Click(object? sender,EventArgs e) {
			FillGrid();//also what was typed just now
			if(ListMessages.Exists(x => x.Text.Trim()=="")) {
				MsgBox.Show(this,"Please enter a message.");
				return;
			}
			int count=ListMessages.Count(IsTooLong);
			if(count>0) {
				MessageBox.Show(this,Lan.g(this,"Text messages can have 160 characters. Please shorten the message. Too long:")+" "+count.ToString("N0"));
				return;
			}
			DialogResult=DialogResult.OK;
		}
	}
}
