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
	public partial class FormImageCatMerge:FormODBase {
		private long _defNumInto;
		private long _defNumFrom;

		public FormImageCatMerge() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void buttonChangeInto_Click(object sender,EventArgs e) {
			using FormDefinitionPicker formDefinitionPicker=new FormDefinitionPicker(DefCat.ImageCats);
			if(formDefinitionPicker.ShowDialog()==DialogResult.OK && formDefinitionPicker.ListDefsSelected.Count>0) {
				textBoxInto.Text=formDefinitionPicker.ListDefsSelected.FirstOrDefault().ItemName;
				_defNumInto=formDefinitionPicker.ListDefsSelected.FirstOrDefault().DefNum;
				CheckUIState();
			}
		}

		private void buttonChangeFrom_Click(object sender,EventArgs e) {
			using FormDefinitionPicker formDefinitionPicker=new FormDefinitionPicker(DefCat.ImageCats);
			if(formDefinitionPicker.ShowDialog()==DialogResult.OK && formDefinitionPicker.ListDefsSelected.Count>0) {
				textBoxFrom.Text=formDefinitionPicker.ListDefsSelected.FirstOrDefault().ItemName;
				_defNumFrom=formDefinitionPicker.ListDefsSelected.FirstOrDefault().DefNum;
				CheckUIState();
			}
		}
	
		//Double check the state and status of the form.
		private void CheckUIState() {
			butMerge.Enabled=(textBoxFrom.Text.Trim()!="" && textBoxInto.Text.Trim()!="");
		}

		private bool IsMergeAllowed() {
			if(PrefC.GetLong(PrefName.TaskAttachmentCategory)!=_defNumFrom) { 
				return true;
			}
			//If image category that is being merged from, and will be hidden, is being used to store task attachments.
			return MsgBox.Show(this,MsgBoxButtons.YesNo,"The 'From' image category is currently being used to store task attachments. " +
				"Images will continue to be stored in this image category but the category will be marked hidden by this tool. " +
				"Continue Anyway?");
		}

		private void butMerge_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.DefEdit)) {
				return;
			}
			if(_defNumInto==_defNumFrom) { 
				MsgBox.Show(this,"Cannot merge the same Image Category. Please update either the merge Into field or the merge From field.");
				return;
			}
			if(!IsMergeAllowed()) {
				return;
			}
			if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"Are you sure? The results are permanent and cannot be undone.")) {
				return;
			}
			bool isFolderToReplace=false;
			try {
				using IDisposable shown=OpenPmsDentalBusiness.Api.Rows.ShownRecords.Of<Def>(Defs.GetDef(DefCat.ImageCats,_defNumFrom),Defs.GetDef(DefCat.ImageCats,_defNumInto)).Begin();
				bool isMerged=SetupSaveL.TrySave(() => isFolderToReplace=Defs.MergeImageCats(_defNumFrom,_defNumInto,
					reason => reason==OpenPmsDentalBusiness.Api.SetupLists.ApiDefinitions.ReasonTaskAttachmentCategory));//IsMergeAllowed asked
				if(!isMerged) {
					return;
				}
			}
			catch(Exception ex) {
				FriendlyException.Show(Lans.g(this,"Image Categories failed to merge."),ex);
				return;
			}
			//Every list that named the old category; a computer that kept the old copy would write it back with the next save.
			DataValid.SetInvalid(InvalidType.Defs,InvalidType.LetterMerge,InvalidType.ToolButsAndMounts,InvalidType.Sheets,InvalidType.HL7Defs,
				InvalidType.Prefs,InvalidType.Programs);
			try {
				if(isFolderToReplace) {
					ClaimAttachImageCats.ReplaceFolder(_defNumFrom,_defNumInto);
				}
			}
			catch(ApplicationException ex) {
				MessageBox.Show(this,Lan.g(this,"The categories were merged. Check in Setup, Definitions, Image Categories whether the category shows when attaching images "
					+"to a claim:")+"\r\n"+ex.Message);
			}
			MsgBox.Show(this,"Image Categories merged successfully.");
			textBoxFrom.Clear();
			textBoxInto.Clear();
			CheckUIState();
		}

	}
}