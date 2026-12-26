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

namespace OpenPmsDental {
	/// <summary>
	/// Summary description for FormBasicTemplate.
	/// </summary>
	public partial class FrmCountyEdit : FrmODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		///<summary></summary>
		public bool IsNew;
		public County CountyCur;

		///<summary></summary>
		public FrmCountyEdit()
		{
			InitializeComponent();
			_textLimits.Set<County>(textCountyName,nameof(County.CountyName));
			_textLimits.Set<County>(textCountyCode,nameof(County.CountyCode));
			Load+=FrmCountyEdit_Load;
			textCountyName.TextChanged+=textCountyName_TextChanged;
			PreviewKeyDown+=FrmCountyEdit_PreviewKeyDown;
		}

		private void FrmCountyEdit_Load(object sender,EventArgs e) {
			Lang.F(this);
			textCountyName.Text=CountyCur.CountyName;
			textCountyCode.Text=CountyCur.CountyCode;
		}

		private void textCountyName_TextChanged(object sender, System.EventArgs e) {
			if(textCountyName.Text.Length==1){
				textCountyName.Text=textCountyName.Text.ToUpper();
				textCountyName.SelectionStart=1;
			}
		}

		private void FrmCountyEdit_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butSave.IsAltKey(Key.S,e)) {
				butSave_Click(this,new EventArgs());
			}
		}

		private void butSave_Click(object sender, System.EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			//Checked before CountyCur changes: it is the row in the list behind this window, and a refused name left in it would be the one Delete uses.
			string nameProblem=Counties.GetNameProblem(textCountyName.Text,IsNew ? 0 : CountyCur.CountyNum);
			if(nameProblem!="") {
				MsgBox.Show(this,nameProblem);
				return;
			}
			County countyOld=OpenPmsDentalBusiness.Api.SetupLists.SetupListRefusal.CopyOf(CountyCur);
			CountyCur.CountyName=textCountyName.Text;
			CountyCur.CountyCode=textCountyCode.Text;
			bool isSaved=SetupSaveL.TrySave(() => {
				if(IsNew){
					Counties.Insert(CountyCur);
				}
				else{//existing County
					Counties.Update(CountyCur,countyOld);
				}
			},CountyCur,countyOld);
			if(!isSaved) {
				return;
			}
			IsDialogOK=true;
		}

	}
}