using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.SecurityArea;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace OpenPmsDental {
	public partial class FormDentalSchoolSetup:FormODBase {
		///<summary>MA-ROUTE-SECURITY: the API's refusal of a user group with Security Admin.</summary>
		private const string CODE_GROUP_ADMIN="school_group_admin";

		public FormDentalSchoolSetup() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormDentalSchoolSetup_Load(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			UserGroup userGroupStudent=UserGroups.GetGroup(PrefC.GetLong(PrefName.SecurityGroupForStudents));
			UserGroup userGroupInstructor=UserGroups.GetGroup(PrefC.GetLong(PrefName.SecurityGroupForInstructors));
			if(userGroupStudent!=null) {
				textStudents.Text=userGroupStudent.Description;
			}
			if(userGroupInstructor!=null) {
				textInstructors.Text=userGroupInstructor.Description;
			}
		}

		private void butStudentPicker_Click(object sender,EventArgs e) {
			PickUserGroup(isInstructor:false);
		}

		private void butInstructorPicker_Click(object sender,EventArgs e) {
			PickUserGroup(isInstructor:true);
		}

		///<summary>The user group that new students, or new instructors, get, and with Yes those there are. For now, only one user group can be defined for each.</summary>
		private void PickUserGroup(bool isInstructor) {
			if(!Security.IsAuthorized(EnumPermType.SecurityAdmin)) {
				return;
			}
			FrmUserGroupPicker frmUserGroupPicker=new FrmUserGroupPicker();
			frmUserGroupPicker.IsAdminMode=false;
			frmUserGroupPicker.ShowDialog();
			if(!frmUserGroupPicker.IsDialogOK) {
				return;
			}
			if(!SaveUserGroup(frmUserGroupPicker.UserGroupSelected,isInstructor)) {
				return;
			}
			(isInstructor ? textInstructors : textStudents).Text=frmUserGroupPicker.UserGroupSelected.Description;
		}

		///<summary>False when nothing was saved: cancelled, or refused, which was shown.</summary>
		private bool SaveUserGroup(UserGroup userGroup,bool isInstructor) {
			string question=isInstructor ? Lan.g(this,"Update all existing instructors to this user group?") : Lan.g(this,"Update all existing students to this user group?");
			string textNo=isInstructor ? Lan.g(this,"Choose No to just save the new default user group for instructors.")
				: Lan.g(this,"Choose No to just save the new default user group for students.");
			if(SecurityCalls.IsOn()) {
				return SaveUserGroupRouted(userGroup,isInstructor,question,textNo);
			}
			DialogResult dialogResult=MessageBox.Show(question+"\r\n"+textNo,"",MessageBoxButtons.YesNoCancel);
			if(dialogResult==DialogResult.Cancel) {
				return false;
			}
			if(dialogResult==DialogResult.Yes) {
				try {
					Userods.UpdateUserGroupsForDentalSchools(userGroup,isInstructor);
				}
				catch(Exception ex) {
					DataValid.SetInvalid(InvalidType.Security);//some users can have been moved before one failed
					MessageBox.Show(ex.Message);
					return false;
				}
				DataValid.SetInvalid(InvalidType.Security);
			}
			if(!PrefsL.TrySave(() => Prefs.UpdateLong(isInstructor ? PrefName.SecurityGroupForInstructors : PrefName.SecurityGroupForStudents,userGroup.UserGroupNum))) {//MA-ROUTE-PREFS
				return false;
			}
			DataValid.SetInvalid(InvalidType.Prefs);
			return true;
		}

		///<summary>MA-ROUTE-SECURITY: the same through the OpenPMS API, in one save, which says first how many users would move, and whether they can.</summary>
		private bool SaveUserGroupRouted(UserGroup userGroup,bool isInstructor,string question,string textNo) {
			int count=0;
			List<string> listRefusals=new List<string>();
			if(!SecurityAreaL.TrySave(() => (count,listRefusals)=GroupSaves.CountMoved(userGroup.UserGroupNum,isInstructor))) {
				return false;
			}
			bool isMoving=false;
			if(listRefusals.Contains(CODE_GROUP_ADMIN)) {//given the permission on another computer: also not for new ones
				MessageBox.Show(GetTextRefusal(CODE_GROUP_ADMIN,isInstructor));
				return false;
			}
			if(listRefusals.Count>0) {
				string text=string.Join("\r\n",listRefusals.Select(x => GetTextRefusal(x,isInstructor)))+"\r\n\r\n"+Lan.g(this,"Save only the new default user group?");
				if(MessageBox.Show(text,"",MessageBoxButtons.OKCancel)!=DialogResult.OK) {
					return false;
				}
			}
			else {
				DialogResult dialogResult=MessageBox.Show(question+"\r\n"+Lan.g(this,"Users who would get it in place of the user groups they have:")+" "+count+"\r\n"+textNo,"",
					MessageBoxButtons.YesNoCancel);
				if(dialogResult==DialogResult.Cancel) {
					return false;
				}
				isMoving=dialogResult==DialogResult.Yes;
			}
			if(!SecurityAreaL.TrySave(() => GroupSaves.SetDentalSchoolGroup(userGroup.UserGroupNum,isInstructor,isMoving))) {
				return false;
			}
			DataValid.SetInvalidNoSignal(InvalidType.Security,InvalidType.Prefs);
			return true;
		}

		private string GetTextRefusal(string code,bool isInstructor) {
			switch(code) {
				case "last_admin":
					return isInstructor
						? Lan.g(this,"Cannot move instructors to the new user group because it would leave no users with the SecurityAdmin permission.  Give the SecurityAdmin permission to at least one user that is in another group or is not flagged as an instructor.")
						: Lan.g(this,"Cannot move students to the new user group because it would leave no users with the SecurityAdmin permission.  Give the SecurityAdmin permission to at least one user that is in another group or is not flagged as a student.");
				case CODE_GROUP_ADMIN:
					return Lan.g(this,"A user group with the Security Admin permission is not for students or instructors.");
				case "central_user"://of a server before the one that treats them as all others (docs/specs/central-manager-removal.md)
					return Lan.g(this,"The users there are cannot be moved: some came from a Central Manager, and this server does not change those. A newer one does.");
				default:
					return Lan.g(this,"The users there are cannot be moved.");
			}
		}

		private void butGradingScales_Click(object sender,EventArgs e) {
			//GradingScales can be edited and added from here.
			using FormGradingScales formGradingScales=new FormGradingScales();
			formGradingScales.ShowDialog();
		}

		private void butEvaluation_Click(object sender,EventArgs e) {
			//EvaluationDefs can be added and edited from here.
			using FormEvaluationDefs formEvaluationDefs=new FormEvaluationDefs();
			formEvaluationDefs.ShowDialog();
		}

	}
}