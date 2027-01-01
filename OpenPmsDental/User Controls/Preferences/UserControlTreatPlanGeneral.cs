using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using OpenPmsDentalBusiness.Api.TreatPlansArea;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class UserControlTreatPlanGeneral:UserControl,IPrefsPage {

		#region Fields - Private
		private List<Def> _listDefsNegAdjTypes;
		private string _discountPercentShown;
		///<summary>The default note as it was stored when the page was filled: unsaved plans have it word for word.</summary>
		private string _treatNoteStored;
		///<summary>Puts the new default note into the unsaved plans that have the former one; null when the user didn't want it. Only once the note itself is saved: another page, or the OpenPMS API, can still
		///refuse the Save.</summary>
		private Action _actionReplaceNotes;
		#endregion Fields - Private

		#region Fields - Public
		public bool Changed;
		///<summary>What the user changed since the window opened (set by FormPreferences for all its pages).</summary>
		public PrefEdits EditedPrefs { get; set; }=new PrefEdits();
		#endregion Fields - Public

		#region Constructors
		public UserControlTreatPlanGeneral() {
			InitializeComponent();
			Font=LayoutManagerForms.FontInitial;
		}
		#endregion Constructors

		#region Methods - Event Handlers
		private void UserControlTreatPlanGeneral_Load(object sender,EventArgs e) {
			if(PrefC.RandomKeys) {
				groupTreatPlanSort.Visible=false;
			}
		}

		private void radioTreatPlanSortOrder_Click(object sender,EventArgs e) {
			//Sort by order is a false 
			if(PrefC.GetBool(PrefName.TreatPlanSortByTooth)==radioTreatPlanSortOrder.Checked) {
				MsgBox.Show(this,"You will need to restart the program for the change to take effect.");
			}
		}

		private void radioTreatPlanSortTooth_Click(object sender,EventArgs e) {
			if(PrefC.GetBool(PrefName.TreatPlanSortByTooth)!=radioTreatPlanSortTooth.Checked) {
				MsgBox.Show(this,"You will need to restart the program for the change to take effect.");
			}
		}
		#endregion Methods - Event Handlers

		#region Methods - Public
		public void FillTreatPlanGeneral() {
			textDiscountPercentage.Text=PrefC.GetDouble(PrefName.TreatPlanDiscountPercent).ToStringNetFx();
			_discountPercentShown=textDiscountPercentage.Text;
			_listDefsNegAdjTypes=Defs.GetNegativeAdjTypes();
			comboProcDiscountType.Items.AddDefs(_listDefsNegAdjTypes);
			comboProcDiscountType.SetSelectedDefNum(PrefC.GetLong(PrefName.TreatPlanDiscountAdjustmentType));
			_treatNoteStored=PrefC.GetString(PrefName.TreatmentPlanNote);
			textTreatNote.Text=_treatNoteStored;
			checkTreatPlanShowCompleted.Checked=PrefC.GetBool(PrefName.TreatPlanShowCompleted);
			if(Clinics.IsMedicalPracticeOrClinic(Clinics.ClinicNum)) {
				checkTreatPlanShowCompleted.Visible=false;
			}
			else {
				checkTreatPlanShowCompleted.Checked=PrefC.GetBool(PrefName.TreatPlanShowCompleted);
			}
			checkTreatPlanItemized.Checked=PrefC.GetBool(PrefName.TreatPlanItemized);
			checkTPSaveSigned.Checked=PrefC.GetBool(PrefName.TreatPlanSaveSignedToPdf);
			radioTreatPlanSortTooth.Checked=PrefC.GetBool(PrefName.TreatPlanSortByTooth) || PrefC.RandomKeys;
			groupTreatPlanSort.Enabled=!PrefC.RandomKeys;
			checkPromptSaveTP.Checked=PrefC.GetBool(PrefName.TreatPlanPromptSave);
			//Open Dental 26.1: the Insurance History rows and codes are set on code groups (Setup, Chart, Code Groups). The ten InsHist*Codes preferences are
			//kept in the database but no longer shown or read.
		}

		public bool SaveTreatPlanGeneral() {
			if(!PercentText.TryParse(textDiscountPercentage.Text,out double percent)) {
				MsgBox.Show(this,"Procedure discount percent is invalid. Please enter a valid number to continue.");
				return false;
			}
			if(!PercentText.IsInRange(percent) && textDiscountPercentage.Text!=_discountPercentShown) {//a stored one out of range does not stop the other settings
				MsgBox.Show(this,"Procedure discount percent must be from 0 to 100.");
				return false;
			}
			_actionReplaceNotes=null;
			if(EditedPrefs.GetShown(PrefName.TreatmentPlanNote)!=textTreatNote.Text) {//the user changed the note
				List<long> listTreatPlanNums=null;
				int countTreatPlans=0;
				if(TreatPlanCalls.IsOn()) {//MA-ROUTE-TP: the API counts them, and replaces the notes below
					if(!TreatPlansL.TrySave(this,() => countTreatPlans=TreatPlanSaves.CountNotes(_treatNoteStored))) {
						return false;
					}
				}
				else {
					listTreatPlanNums=TreatPlans.GetNumsByNote(_treatNoteStored);//Find active/inactive TP's that match exactly.
					countTreatPlans=listTreatPlanNums.Count;
				}
				if(countTreatPlans>0) {
					DialogResult dr=MessageBox.Show(Lan.g(this,"Unsaved treatment plans found with default notes")+": "+countTreatPlans+"\r\n"
						+Lan.g(this,"Would you like to change them now?"),"",MessageBoxButtons.YesNoCancel);
					switch(dr) {
						case DialogResult.Cancel:
							return false;
						case DialogResult.Yes:
						case DialogResult.OK:
							_actionReplaceNotes=() => ReplaceNotes(textTreatNote.Text,listTreatPlanNums);
							break;
						default://includes "No"
							//do nothing
							break;
					}
				}
			}
			WritePrefs();
			return true;
		}

		///<summary>listTreatPlanNums: null through the OpenPMS API, which finds the plans by their note.</summary>
		private void ReplaceNotes(string noteNew,List<long> listTreatPlanNums) {
			if(listTreatPlanNums!=null) {
				TreatPlans.UpdateNotes(noteNew,listTreatPlanNums);//change tp notes
				return;
			}
			if(!TreatPlansL.TrySave(this,() => TreatPlanSaves.ReplaceNotes(_treatNoteStored,noteNew))) {
				MsgBox.Show(this,"The new default note is saved. The unsaved treatment plans still have the former one.");
			}
		}

		///<summary>Each setting with the value its box shows. Called when the window has been filled, to remember them, and by Save (PrefEdits).</summary>
		public void WritePrefs() {
			PercentText.TryParse(textDiscountPercentage.Text,out double percent);//Save has checked it
			if(comboProcDiscountType.SelectedIndex!=-1) {
				Changed|=EditedPrefs.UpdateLong(PrefName.TreatPlanDiscountAdjustmentType,comboProcDiscountType.GetSelectedDefNum(),label19.Text);
			}
			Changed|=EditedPrefs.UpdateString(PrefName.TreatmentPlanNote,textTreatNote.Text,label1.Text,_actionReplaceNotes);
			Changed|=EditedPrefs.UpdateBool(PrefName.TreatPlanShowCompleted,checkTreatPlanShowCompleted.Checked,checkTreatPlanShowCompleted.Text);
			Changed|=EditedPrefs.UpdateDouble(PrefName.TreatPlanDiscountPercent,percent,labelDiscountPercentage.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.TreatPlanItemized,checkTreatPlanItemized.Checked,checkTreatPlanItemized.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.TreatPlanSaveSignedToPdf,checkTPSaveSigned.Checked,checkTPSaveSigned.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.TreatPlanSortByTooth,radioTreatPlanSortTooth.Checked || PrefC.RandomKeys,groupTreatPlanSort.Text);
			Changed|=EditedPrefs.UpdateBool(PrefName.TreatPlanPromptSave,checkPromptSaveTP.Checked,checkPromptSaveTP.Text);
		}
		#endregion Methods - Public
	}
}
