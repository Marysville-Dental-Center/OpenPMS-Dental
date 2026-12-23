using System;
using System.Drawing;
using System.Collections;
using System.ComponentModel;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using System.Collections.Generic;
using System.Globalization;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDental{
	///<summary></summary>
	public partial class FormAutoItemEdit : FormODBase {
		///<summary></summary>
    public bool IsNew;
		///<summary>Set this value externally before opening this form, even if IsNew.</summary>
		public AutoCodeItem AutoCodeItemCur;
		///<summary>The auto code the item belongs to, being edited. Set this externally before opening this form.</summary>
		public AutoCodeEdit AutoCodeEditCur;

		///<summary></summary>
		public FormAutoItemEdit(){
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

 		private void FormAutoItemEdit_Load(object sender, System.EventArgs e) {
			AutoCodeConds.RefreshCache();    
			if(IsNew){
				this.Text=Lan.g(this,"Add Auto Code Item");  
			}
			else{ 
				this.Text=Lan.g(this,"Edit Auto Code Item");
				textADA.Text=ProcedureCodes.GetStringProcCode(AutoCodeItemCur.CodeNum);    
			}
			FillList();
		}

		private void FillList() {
			listConditions.Items.Clear();
			for(int i=0;i<Enum.GetNames(typeof(AutoCondition)).Length;i++) {
				listConditions.Items.Add(Lan.g("enumAutoConditions",Enum.GetNames(typeof(AutoCondition))[i]));
			}
			List<AutoCodeCond> listAutoCodeConds=AutoCodeEditCur.IsInMemory ? AutoCodeItemCur.ListConditions??new List<AutoCodeCond>()
				: AutoCodeConds.GetWhere(x => x.AutoCodeItemNum==AutoCodeItemCur.AutoCodeItemNum);
			for(int i=0;i<listAutoCodeConds.Count;i++) {
				listConditions.SetSelected((int)listAutoCodeConds[i].Cond,true);
			}
		}

		private void butSave_Click(object sender,System.EventArgs e) {
			if(textADA.Text=="") {
				MessageBox.Show(Lan.g(this,"Code cannot be left blank."));
				listConditions.SelectedIndex=-1;
				FillList();
				return;
			}
			AutoCodeItemCur.CodeNum=ProcedureCodes.GetCodeNum(textADA.Text);
			List<AutoCondition> listAutoConditions=new List<AutoCondition>();
			for(int i=0;i<listConditions.SelectedIndices.Count;i++) {
				listAutoConditions.Add((AutoCondition)listConditions.SelectedIndices[i]);
			}
			AutoCodeEditCur.SaveItem(AutoCodeItemCur,listAutoConditions);
			DialogResult=DialogResult.OK;
		}

		private void butChange_Click(object sender,System.EventArgs e) {
			using FormProcCodes formProcCodes=new FormProcCodes();
			formProcCodes.IsSelectionMode=true;
			formProcCodes.ShowDialog();
			if(formProcCodes.DialogResult==DialogResult.Cancel) {
				textADA.Text=ProcedureCodes.GetStringProcCode(AutoCodeItemCur.CodeNum);
				return;
			}
			if(AutoCodeEditCur.IsCodeInOtherAutoCode(formProcCodes.CodeNumSelected)) {
				MessageBox.Show(Lan.g(this,"That procedure code is already in use in a different Auto Code.  Not allowed to use it here."));
				textADA.Text=ProcedureCodes.GetStringProcCode(AutoCodeItemCur.CodeNum);
			}
			else {
				textADA.Text=ProcedureCodes.GetStringProcCode(formProcCodes.CodeNumSelected);
			}
		}

	}
}