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
	///<summary></summary>
	public partial class FrmUserGroupEdit:FrmODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS

		private UserGroup _userGroup;
		///<summary></summary>
		public bool IsNew;

		///<summary></summary>
		public FrmUserGroupEdit(UserGroup curGroup)
		{
			InitializeComponent();
			_textLimits.Set<UserGroup>(textDescription,nameof(UserGroup.Description));
			_userGroup=curGroup;
			Load+=FrmUserGroupEdit_Load;
			PreviewKeyDown+=FrmUserGroupEdit_PreviewKeyDown;
		}

		private void FrmUserGroupEdit_Load(object sender, EventArgs e) {
			Lang.F(this);
			textDescription.Text=_userGroup.Description;
			textDescription.SelectAll();
		}

		private void butDelete_Click(object sender, System.EventArgs e) {
			if(IsNew){
				IsDialogOK=false;
				return;
			}
			if(PrefC.GetLong(PrefName.DefaultUserGroup)==_userGroup.UserGroupNum) {
				MsgBox.Show(this,"Cannot delete user group that is set as the default user group.");
				return;
			}
			try{
				string descriptionStored=UserGroups.GetGroup(_userGroup.UserGroupNum)?.Description??_userGroup.Description;
				UserGroups.Delete(_userGroup);
				AccessLog.UserGroupDeleted(descriptionStored);
				DataValid.SetInvalid(InvalidType.Security);
				IsDialogOK=true;
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {//MA-ROUTE-SECURITY
				SecurityAreaL.ShowRefusal(ex);
			}
			catch(Exception ex){
				MsgBox.Show(ex.Message);
			}
		}

		private void FrmUserGroupEdit_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butSave.IsAltKey(Key.S,e)) {
				butSave_Click(this,new EventArgs());
			}
		}

		private void butSave_Click(object sender, System.EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(textDescription.Text==""){
				MsgBox.Show(this,"Please enter a description.");
				return;
			}
			string descriptionOld=_userGroup.Description;
			_userGroup.Description=textDescription.Text;
			try{
				if(IsNew){
					UserGroups.Insert(_userGroup);
					AccessLog.UserGroupAdded(_userGroup.Description);
				}
				else{
					UserGroups.Update(_userGroup);
					AccessLog.UserGroupRenamed(_userGroup.Description,descriptionOld);
				}
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {//MA-ROUTE-SECURITY
				_userGroup.Description=descriptionOld;//often the list's own object
				SecurityAreaL.ShowRefusal(ex);
				return;
			}
			catch(Exception ex){
				_userGroup.Description=descriptionOld;
				MsgBox.Show(ex.Message);
				return;
			}
			DataValid.SetInvalid(InvalidType.Security);
			IsDialogOK=true;
		}

	}
}