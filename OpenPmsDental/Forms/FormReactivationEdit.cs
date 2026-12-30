using System;
using System.Drawing;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using CodeBase;

namespace OpenPmsDental {
	///<summary>Summary description for FormReactivationEdit.
	///Note that the form returns different dialog results for different "states". DialogResult.Yes indicates that the reactivation status changed
	///and was saved, so the parent form knows to do any additional associated work. DialogResult.Ok indicates that the reactivation was saved, but the
	///status was not changed. DialogResult.Abort indicates the user clicked "Delete" to explicitly remove the reactivation. DialogResult.Cancel
	///indicates the user clicked Cancel or closed normally.</summary>
	public partial class FormReactivationEdit : FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		public Reactivation ReactivationCur;
		///<summary>What the list that opens the window shows of the patient already: the name, first name first, and the last contact as Reactivations.GetLastContactText writes it. The window reads neither.</summary>
		public (string name,string lastContact) PatientShown;

		///<summary></summary>
		public FormReactivationEdit(long patNum) {
			Reactivation reactivation = new Reactivation();
			reactivation.PatNum=patNum;
			reactivation.IsNew=true;
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<Reactivation>(textNote,nameof(Reactivation.ReactivationNote));
			Lan.F(this);
			ReactivationCur=reactivation;
		}

		///<summary></summary>
		public FormReactivationEdit(Reactivation reactivation) {
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<Reactivation>(textNote,nameof(Reactivation.ReactivationNote));
			Lan.F(this);
			ReactivationCur=reactivation;
		}

		private void FormReactivationEdit_Load(object sender, System.EventArgs e) {
			textPatName.Text=PatientShown.name;
			textDateLastContacted.Text=PatientShown.lastContact;
			comboStatus.Items.AddDefNone();
			comboStatus.Items.AddDefs(Defs.GetDefsForCategory(DefCat.RecallUnschedStatus,isShort:true));
			comboStatus.SetSelectedDefNum(ReactivationCur.ReactivationStatus);
			checkBoxDNC.Checked=ReactivationCur.DoNotContact;
			textNote.Text=ReactivationCur.ReactivationNote;
		}

		private void butDelete_Click(object sender, System.EventArgs e) {
			if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"Delete this Reactivation?")) {
				return;
			}
			if(!ReactivationCur.IsNew && !SetupListsL.TrySave(() => Reactivations.Delete(ReactivationCur.ReactivationNum))) {
				return;
			}
			ReactivationCur=null;
			DialogResult=DialogResult.Abort;
		}

		private void butSave_Click(object sender, System.EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			long defNumStatus=comboStatus.GetSelectedDefNum();//0 for None. A status that was hidden since stays, and is no change.
			Reactivation reactivationOld=SetupListsL.Copy(ReactivationCur);
			bool didStatusChange=(ReactivationCur.ReactivationStatus!=defNumStatus);
			ReactivationCur.ReactivationStatus=defNumStatus;
			ReactivationCur.ReactivationNote=textNote.Text;
			ReactivationCur.DoNotContact=checkBoxDNC.Checked;
			if(ReactivationCur.IsNew) {
				if(!SetupListsL.TrySave(() => Reactivations.Insert(ReactivationCur),ReactivationCur,reactivationOld)) {
					return;
				}
			}
			else {
				if(!SetupListsL.TrySave(() => ChangedElsewhereL.Save(this,() => Reactivations.Update(ReactivationCur,reactivationOld),
					(name,value) => name=="ReactivationStatus" ? Defs.GetName(DefCat.RecallUnschedStatus,(long?)value??0) : null),ReactivationCur,reactivationOld))
				{
					return;
				}
			}
			if(didStatusChange){
				//If the reactivation status is changing, we need to create a reactivation commlog. Rather than repeating
				//this logic, return a different DialogResult and use that as an indicator to the parent window (currently only
				//FormRecallList) that it should create the commlog and do any other required logic.
				DialogResult=DialogResult.Yes;
				return;
			}
			//Status didn't change, we don't need to do anything special
			DialogResult=DialogResult.OK;
		
		}

	}
}