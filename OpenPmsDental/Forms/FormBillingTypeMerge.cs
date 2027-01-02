using CodeBase;
using OpenPmsDentalBusiness;
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace OpenPmsDental {
	public partial class FormBillingTypeMerge:FormODBase {
		private long _defNumInto;
		private long _defNumFrom;

		public FormBillingTypeMerge() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void butChangeInto_Click(object sender,EventArgs e) {
			using FormDefinitionPicker FormDefinitionPicker=new FormDefinitionPicker(DefCat.BillingTypes);
			FormDefinitionPicker.IsMultiSelectionMode=false;
			if(FormDefinitionPicker.ShowDialog()==DialogResult.OK && FormDefinitionPicker.ListDefsSelected.Count>0) {
				textDefNumInto.Text=FormDefinitionPicker.ListDefsSelected.FirstOrDefault().DefNum.ToString();
				textNameInto.Text=FormDefinitionPicker.ListDefsSelected.FirstOrDefault().ItemName;
				textItemValueInto.Text=FormDefinitionPicker.ListDefsSelected.FirstOrDefault().ItemValue;
				_defNumInto=FormDefinitionPicker.ListDefsSelected.FirstOrDefault().DefNum;
				CheckUIState();
			}
		}

		private void butChangeFrom_Click(object sender,EventArgs e) {
			using FormDefinitionPicker FormDefinitionPicker=new FormDefinitionPicker(DefCat.BillingTypes);
			FormDefinitionPicker.IsMultiSelectionMode=false;
			if(FormDefinitionPicker.ShowDialog()==DialogResult.OK && FormDefinitionPicker.ListDefsSelected.Count>0) {
				textDefNumFrom.Text=FormDefinitionPicker.ListDefsSelected.FirstOrDefault().DefNum.ToString();
				textNameFrom.Text=FormDefinitionPicker.ListDefsSelected.FirstOrDefault().ItemName;
				textItemValueFrom.Text=FormDefinitionPicker.ListDefsSelected.FirstOrDefault().ItemValue;
				_defNumFrom=FormDefinitionPicker.ListDefsSelected.FirstOrDefault().DefNum;
				CheckUIState();
			}
		}
		
		///<summary>Double check the state and status of the form.</summary>
		private void CheckUIState() {
			butMerge.Enabled=(_defNumFrom>0 && _defNumInto>0);
		}

		private void butMerge_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.DefEdit)) {
				return;
			}
			if(_defNumInto==_defNumFrom) { 
				MsgBox.Show(this,"Cannot merge the same Billing Type. Please update either the merge into field or the merge From field.");
				return;
			}
			Def defInto=Defs.GetDef(DefCat.BillingTypes,_defNumInto);
			Def defFrom=Defs.GetDef(DefCat.BillingTypes,_defNumFrom);
			string mismatches=defInto==null || defFrom==null ? "" : MergeMismatches.GetText(MergeMismatches.GetForBillingTypes(defInto,defFrom));
			if(!MsgBox.Show(MsgBoxButtons.YesNo,mismatches+Lan.g(this,"Are you sure? The results are permanent and cannot be undone."))) {
				return;
			}
			try {
				using IDisposable shown=OpenPmsDentalBusiness.Api.Rows.ShownRecords.Of<Def>(Defs.GetDef(DefCat.BillingTypes,_defNumFrom),Defs.GetDef(DefCat.BillingTypes,_defNumInto)).Begin();
				if(!SetupSaveL.TrySave(() => Defs.MergeBillingTypes(_defNumFrom,_defNumInto))) {
					return;
				}
			}
			catch(Exception ex) {
				FriendlyException.Show(Lans.g(this,"Billing Types failed to merge."),ex);
				return;
			}
			DataValid.SetInvalid(InvalidType.Defs,InvalidType.ClinicPrefs,InvalidType.Prefs,InvalidType.Programs);
			MsgBox.Show(this,"Billing Types merged successfully.");
			textDefNumFrom.Clear();
			textNameFrom.Clear();
			textItemValueFrom.Clear();
			_defNumFrom=0;
			CheckUIState();
		}

	}
}