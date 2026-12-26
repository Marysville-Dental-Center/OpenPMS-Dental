using System;
using System.Drawing;
using System.Collections;
using System.ComponentModel;
using System.Windows.Forms;
using OpenPmsDentalBusiness;

namespace OpenPmsDental{
	///<summary></summary>
	public partial class FormQueryEdit : FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		public UserQuery UserQueryCur;

		///<summary></summary>
		public FormQueryEdit(){
			InitializeComponent();// Required for Windows Form Designer support
			InitializeLayoutManager();
			_textLimits.Set<UserQuery>(textTitle,nameof(UserQuery.Description));
			_textLimits.Set<UserQuery>(textQuery,nameof(UserQuery.QueryText));
			_textLimits.Set<UserQuery>(textFileName,nameof(UserQuery.FileName));
			Lan.F(this);
		}

		private void FormQueryEdit_Load(object sender, System.EventArgs e) {
			textTitle.Text=UserQueryCur.Description;
			textQuery.Text=UserQueryCur.QueryText;
			textFileName.Text=UserQueryCur.FileName;
			checkReleased.Checked=UserQueryCur.IsReleased;
			if(UserQueryCur.DefaultFormatRaw){
				radioRaw.Checked=true;
			}
			else{
				radioHuman.Checked=true;
			}
			checkIsPromptSetup.Checked=UserQueryCur.IsPromptSetup;
		}

		private void butSave_Click(object sender, System.EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(textTitle.Text==""){
				MessageBox.Show(Lan.g(this,"Please enter a title first."));
				return;
			}
			UserQuery userQueryOld=SetupListsL.Copy(UserQueryCur);
			UserQueryCur.Description=textTitle.Text;
			UserQueryCur.QueryText=textQuery.Text;
			UserQueryCur.FileName=textFileName.Text;
			UserQueryCur.IsReleased=checkReleased.Checked;
			UserQueryCur.IsPromptSetup=checkIsPromptSetup.Checked;
			UserQueryCur.DefaultFormatRaw=radioRaw.Checked;
			bool isSaved=SetupListsL.TrySave(() => {
				if(UserQueryCur.IsNew){
					UserQueries.Insert(UserQueryCur);
				}
				else{
					UserQueries.Update(UserQueryCur,userQueryOld);
				}
			},UserQueryCur,userQueryOld);
			if(!isSaved) {
				return;
			}
			SetupListsL.SetInvalid(InvalidType.UserQueries);
			DialogResult=DialogResult.OK;
		}

	}
}