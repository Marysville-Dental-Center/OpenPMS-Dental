using System;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDental {
	public partial class FormStateAbbrEdit:FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		private StateAbbr _stateAbbr;
		///<summary>As loaded.</summary>
		private readonly StateAbbr _stateAbbrOld;

		public FormStateAbbrEdit(StateAbbr stateAbbr) {
			_stateAbbr=stateAbbr;
			_stateAbbrOld=SetupListRefusal.CopyOf(stateAbbr);
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<StateAbbr>(textDescription,nameof(StateAbbr.Description));
			_textLimits.Set<StateAbbr>(textAbbr,nameof(StateAbbr.Abbr));
			Lan.F(this);
		}

		private void FormStateAbbrEdit_Load(object sender,EventArgs e) {
			textDescription.Text=_stateAbbr.Description;
			textAbbr.Text=_stateAbbr.Abbr;
			if(PrefC.GetBool(PrefName.EnforceMedicaidIDLength)) {
				if(_stateAbbr.MedicaidIDLength!=0) {
					textMedIDLength.Text=_stateAbbr.MedicaidIDLength.ToString();
				}
			}
			else {
				labelMedIDLength.Visible=false;
				textMedIDLength.Visible=false;
				this.Height-=30;
			}
		}

		private void butDelete_Click(object sender,EventArgs e) {
			if(_stateAbbr.IsNew) {
				DialogResult=DialogResult.Cancel;
				return;
			}
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Delete State Abbr?")) {
				return;
			}
			if(!SetupSaveL.TrySave(() => StateAbbrs.Delete(_stateAbbr.StateAbbrNum))) {
				return;
			}
			DialogResult=DialogResult.OK;
		}

		private void butSave_Click(object sender,EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(textDescription.Text=="") {
				MsgBox.Show(this,"Description cannot be blank.");
				return;
			}
			if(textAbbr.Text=="") {
				MsgBox.Show(this,"Abbrevation cannot be blank.");
				return;
			}
			if(textMedIDLength.Visible && !textMedIDLength.IsValid()) {
				MsgBox.Show(this,"Medicaid ID length is invalid.");
				return;
			}
			_stateAbbr.Description=textDescription.Text;
			_stateAbbr.Abbr=textAbbr.Text;
			if(PrefC.GetBool(PrefName.EnforceMedicaidIDLength)) {
				_stateAbbr.MedicaidIDLength=0;
				if(textMedIDLength.Text!="") {
					_stateAbbr.MedicaidIDLength=PIn.Int(textMedIDLength.Text);
				}
			}
			bool isSaved=SetupSaveL.TrySave(() => {
				if(_stateAbbr.IsNew) {
					StateAbbrs.Insert(_stateAbbr);
				}
				else {
					StateAbbrs.Update(_stateAbbr,_stateAbbrOld);
				}
			},_stateAbbr,_stateAbbrOld);
			if(!isSaved) {
				return;
			}
			DialogResult=DialogResult.OK;
		}

	}
}