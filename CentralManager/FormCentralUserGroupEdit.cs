using OpenPmsDentalBusiness;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace CentralManager {
	public partial class FormCentralUserGroupEdit:Form {
		private UserGroup _groupCur;

		public FormCentralUserGroupEdit(UserGroup userGroup) {
			InitializeComponent();
			CodeBase.UiPlainWindow.Attach(this);//UI-PLAIN: the look of the program's windows (docs/port-notes/UI-PLAIN.md)
			_groupCur=userGroup;
		}

		private void FormCentralUserGroupEdit_Load(object sender,EventArgs e) {
			textDescription.Text=_groupCur.Description;
		}

		private void butDelete_Click(object sender,EventArgs e) {
			if(_groupCur.IsNew) {
				DialogResult=DialogResult.Cancel;
				return;
			}
			try {
				UserGroups.Delete(_groupCur);
				AccessLog.UserGroupDeleted(_groupCur.Description);
			}
			catch(Exception ex) {
				MessageBox.Show(ex.Message);
				return;
			}
			Cache.Refresh(InvalidType.Security);
			DialogResult=DialogResult.OK;
		}

		private void butOK_Click(object sender,EventArgs e) {
			if(textDescription.Text=="") {
				MessageBox.Show(this,"Please enter a description.");
				return;
			}
			string descriptionOld=_groupCur.Description;
			_groupCur.Description=textDescription.Text;
			try {
				if(_groupCur.IsNew) {
					long userGroupNum=UserGroups.Insert(_groupCur);
					_groupCur.UserGroupNumCEMT=userGroupNum;
					UserGroups.Update(_groupCur);//Doing this so we don't have to make another version of Insert
					AccessLog.UserGroupAdded(_groupCur.Description);
				}
				else {
					UserGroups.Update(_groupCur);
					AccessLog.UserGroupRenamed(_groupCur.Description,descriptionOld);
				}
			}
			catch(Exception ex) {
				MessageBox.Show(ex.Message);
				return;
			}
			Cache.Refresh(InvalidType.Security);
			DialogResult=DialogResult.OK;
		}

		private void butCancel_Click(object sender,EventArgs e) {
			DialogResult=DialogResult.Cancel;
		}
	}
}
