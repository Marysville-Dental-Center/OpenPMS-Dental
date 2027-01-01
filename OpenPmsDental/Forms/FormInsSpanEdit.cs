using System;
using System.Drawing;
using System.Collections;
using System.ComponentModel;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.InsuranceSetup;

namespace OpenPmsDental{
///<summary></summary>
	public partial class FormInsSpanEdit:FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		///<summary></summary>
		public bool IsNew;
		private CovSpan _covSpan;
		///<summary>As the window read it, for its save.</summary>
		private CovSpan _covSpanOld;

		///<summary></summary>
		public FormInsSpanEdit(CovSpan covSpan){
			InitializeComponent();// Required for Windows Form Designer support
			InitializeLayoutManager();
			_textLimits.Set<CovSpan>(textFrom,nameof(CovSpan.FromCode));
			_textLimits.Set<CovSpan>(textTo,nameof(CovSpan.ToCode));
			_covSpan=covSpan.Copy();
			_covSpanOld=covSpan.Copy();
			Lan.F(this);
		}

		private void FormInsSpanEdit_Load(object sender, System.EventArgs e) {
			textFrom.Text=_covSpan.FromCode;
			textTo.Text=_covSpan.ToCode;

		}

		private void butSave_Click(object sender, System.EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(CultureInfo.CurrentCulture.Name=="en-US"){
				//if not match to D****
				if(!Regex.IsMatch(textFrom.Text,@"^D\w{4}$") || !Regex.IsMatch(textTo.Text,@"^D\w{4}$")){
					if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"One of the codes is not a standard ADA code.  Use anyway?")){
						return;
					}
				}
			}
			_covSpan.FromCode=textFrom.Text;
			_covSpan.ToCode=textTo.Text;
			try{
				if(IsNew) {
					CovSpans.Insert(_covSpan);
				}
				else if(!ChangedElsewhereL.TrySave(this,() => CovSpans.Update(_covSpan,_covSpanOld))) {
					return;
				}
			}
			catch(ApplicationException ex){
				MessageBox.Show(InsuranceCalls.GetUserText(ex));
				return;
			}
			DialogResult=DialogResult.OK;
		}

		private void butDelete_Click(object sender,EventArgs e) {
			if(IsNew){
				DialogResult=DialogResult.Cancel;
				return;
			}
			if(!InsuranceL.TrySave(() => CovSpans.Delete(_covSpan))) {
				return;
			}
			DialogResult=DialogResult.OK;

		}

	}
}