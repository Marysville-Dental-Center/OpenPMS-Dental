// SCRIBE-2b (docs/port-notes/SCRIBE-2b.md): asked before another patient, a log off or an exit takes the place of the patient an exam was dictated for: its lines are added
// to the chart, thrown away, or the user stays. Closing the window is to stay: nothing is ever thrown away by it. Its controls are made in code.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public class FormDictationLeave:FormODBase {
		private const int WIDTH_CONTENT=424;
		public ChartLeaveAnswer Answer { get; private set; }=ChartLeaveAnswer.Stay;

		///<summary>textStay: the button that stays with the patient, or goes back to them. canAdd: a line is ticked.</summary>
		public FormDictationLeave(string question,string textStay,bool canAdd) {
			SuspendLayout();
			Label labelQuestion=new Label { Name="labelQuestion",Text=question,Location=new Point(UiGrid.PAD,UiGrid.PAD),Size=new Size(WIDTH_CONTENT,54),TextAlign=ContentAlignment.TopLeft };
			Controls.Add(labelQuestion);
			int y=labelQuestion.Bottom+UiGrid.SECTION_GAP;
			int xRight=UiGrid.PAD+WIDTH_CONTENT;
			UI.Button butAdd=AddButton("butAdd",Lan.g(this,"Add to Chart"),0,ChartLeaveAnswer.Add);
			UI.Button butStay=AddButton("butStay",textStay,1,ChartLeaveAnswer.Stay);
			UI.Button butThrowAway=AddButton("butThrowAway",Lan.g(this,"Throw Away"),2,ChartLeaveAnswer.ThrowAway);
			butAdd.Enabled=canAdd;
			butAdd.Bounds=new Rectangle(xRight-100,y,100,26);
			butStay.Bounds=new Rectangle(xRight-100-UiGrid.DIALOG_GAP-160,y,160,26);
			butThrowAway.Bounds=new Rectangle(UiGrid.PAD,y,90,26);//alone at the left, so that a hand aiming at the others cannot hit it
			ClientSize=new Size(xRight+UiGrid.PAD,y+26+UiGrid.PAD);
			Name="FormDictationLeave";
			ShowIcon=false;
			ShowInTaskbar=false;
			MinimizeBox=false;
			MaximizeBox=false;
			StartPosition=FormStartPosition.CenterParent;
			Text="Dictated Exam";
			ResumeLayout(false);
			InitializeLayoutManager();
			Lan.F(this);
		}

		private UI.Button AddButton(string name,string text,int tabIndex,ChartLeaveAnswer chartLeaveAnswer) {
			UI.Button button=new UI.Button { Name=name,Text=text,TabIndex=tabIndex };
			button.Click+=(sender,e) => {
				Answer=chartLeaveAnswer;
				DialogResult=DialogResult.OK;
			};
			Controls.Add(button);
			return button;
		}

		protected override bool ProcessCmdKey(ref Message msg,Keys keyData) {
			if(keyData==Keys.Escape) {
				DialogResult=DialogResult.Cancel;
				return true;
			}
			return base.ProcessCmdKey(ref msg,keyData);
		}
	}
}
