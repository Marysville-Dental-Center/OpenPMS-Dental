using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using OpenPmsDentalBusiness;
using WpfControls.UI;
using CodeBase;
using OpenPmsDentalBusiness.Api.Clinical;

namespace OpenPmsDental {
	public partial class FrmGradingScaleItemEdit:FrmODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		private GradingScaleItem _gradingScaleItem;
		///<summary>MA-ROUTE-CHART: Delete was clicked, for the scale's window, which keeps the grades until it is saved.</summary>
		public bool IsDeleted;

		public FrmGradingScaleItemEdit(GradingScaleItem gradingScaleItem) {
			InitializeComponent();
			_textLimits.Set<GradingScaleItem>(textGradeShowing,nameof(GradingScaleItem.GradeShowing));
			_textLimits.Set<GradingScaleItem>(textDescription,nameof(GradingScaleItem.Description));
			_gradingScaleItem=gradingScaleItem;
			Load+=FrmGradingScaleItemEdit_Load;
			PreviewKeyDown+=FrmGradingScaleItemEdit_PreviewKeyDown;
		}

		private void FrmGradingScaleItemEdit_Load(object sender,EventArgs e) {
			Lang.F(this);
			textGradeShowing.Text=_gradingScaleItem.GradeShowing;
			textGradeNumber.Text=_gradingScaleItem.GradeNumber.ToStringNetFx();
			textDescription.Text=_gradingScaleItem.Description;
		}

		private void FrmGradingScaleItemEdit_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butSave.IsAltKey(Key.S,e)) {
				butSave_Click(this,new EventArgs());
			}
			if(butDelete.IsAltKey(Key.D,e)) {
				butDelete_Click(this,new EventArgs());
			}
		}

		private void butDelete_Click(object sender,EventArgs e) {
			if(_gradingScaleItem.IsNew) {
				IsDialogOK=false;
				return;
			}
			IsDeleted=true;
			if(!ClinicalCalls.IsOn()) {
				GradingScaleItems.Delete(_gradingScaleItem.GradingScaleItemNum);
			}
			IsDialogOK=false;
		}

		private void butSave_Click(object sender,EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(textGradeNumber.Text=="") {
				MsgBox.Show(this,"Grade Number is a required field and cannot be empty.");
				return;
			}
			float gradeNumber=0;//Just a placeholder
			if(!float.TryParse(textGradeNumber.Text,out gradeNumber)) {//Fills gradeNumber
				MsgBox.Show(this,"Grade Number is not in a valid format. Please type in a number.");
				return;
			}
			_gradingScaleItem.GradeNumber=gradeNumber;
			_gradingScaleItem.GradeShowing=textGradeShowing.Text;
			if(textGradeShowing.Text=="") {
				_gradingScaleItem.GradeShowing=gradeNumber.ToStringNetFx();
			}
			_gradingScaleItem.Description=textDescription.Text;
			if(ClinicalCalls.IsOn()) {//MA-ROUTE-CHART: saved with its scale
				IsDialogOK=true;
				return;
			}
			if(_gradingScaleItem.IsNew) {
				GradingScaleItems.Insert(_gradingScaleItem);
			}
			else {
				GradingScaleItems.Update(_gradingScaleItem);
			}
			IsDialogOK=true;
		}

	}
}