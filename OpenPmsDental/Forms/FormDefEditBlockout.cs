using System;
using System.Drawing;
using System.Collections;
using System.ComponentModel;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using System.Collections.Generic;
using System.Linq;
using CodeBase;

namespace OpenPmsDental{
///<summary></summary>
	public partial class FormDefEditBlockout:FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		///<summary></summary>
		public bool IsNew;
		private Def _def;
		///<summary>As loaded.</summary>
		private readonly Def _defOld;
		
		///<summary></summary>
		public FormDefEditBlockout(Def defCur) {
			InitializeComponent();// Required for Windows Form Designer support
			InitializeLayoutManager(); 
			_textLimits.Set<Def>(textName,nameof(Def.ItemName));
			Lan.F(this);
			_def=defCur.Copy();
			_defOld=defCur.Copy();
		}

		private void FormDefEdit_Load(object sender,System.EventArgs e) {
			textName.Text=_def.ItemName;
			if(_def.ItemValue.Contains(BlockoutType.DontCopy.GetDescription())) {
				checkCutCopyPaste.Checked=true;
			}
			if(_def.ItemValue.Contains(BlockoutType.NoSchedule.GetDescription())) {
				checkOverlap.Checked=true;
			}
			checkHidden.Checked=_def.IsHidden;
			butColor.BackColor=_def.ItemColor;
		}

		private void butColor_Click(object sender,EventArgs e) {
			colorDialog1.Color=butColor.BackColor;
			colorDialog1.ShowDialog();
			butColor.BackColor=colorDialog1.Color;
		}

		private void butOK_Click(object sender, System.EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(textName.Text==""){
				MsgBox.Show(this,"Name required.");
				return;
			}
			List<string> listReasonsAsked=new List<string>();
			if(checkHidden.Checked && !IsNew
				&& !DefL.CanHideDef(_def,DefL.GetOptionsForDefCats(new List<DefCat> { DefCat.BlockoutTypes }).First(),listReasonsAsked))
			{
				return;//CanHideDef() showed why it cannot be hidden, as the Hide button does.
			}
			_def.ItemName=textName.Text;
			List<string> listDescriptions=new List<string>();
			if(checkCutCopyPaste.Checked) {
				listDescriptions.Add(BlockoutType.DontCopy.GetDescription());
			}
			if(checkOverlap.Checked) {
				listDescriptions.Add(BlockoutType.NoSchedule.GetDescription());
			}
			_def.ItemValue=string.Join(",", listDescriptions);
			_def.IsHidden=checkHidden.Checked;
			_def.ItemColor=butColor.BackColor;
			bool isSaved=SetupSaveL.TrySave(() => {
				if(IsNew){
					DefL.Insert(_def);
				}
				else{
					DefL.Update(_def,_defOld,listReasonsAsked);
				}
			},_def,_defOld);
			if(!isSaved) {
				return;
			}
			DialogResult=DialogResult.OK;
		}

	}
}