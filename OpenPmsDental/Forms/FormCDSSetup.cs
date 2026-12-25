using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using System.Xml;
using System.Threading;
using System.Net;
using System.IO;
using CodeBase;
using OpenPmsDental.UI;
using System.Linq;
using OpenPmsDentalBusiness.Api.Clinical;

namespace OpenPmsDental {
	public partial class FormCDSSetup:FormODBase {
		private List<CDSPermission> _listCDSPermissions;
		private List<CDSPermission> _listCDSPermissionsOld;
		///<summary>The columns after the user's name and group, in the grid's order: the heading, its width, the permission it names, and what a click on it changes.</summary>
		private static readonly (string heading,int width,Func<CDSPermission,bool> funcGet,Action<CDSPermission> actionToggle)[] _arrayColumns=
			new (string,int,Func<CDSPermission,bool>,Action<CDSPermission>)[] {
				("Show CDS",80,x => x.ShowCDS,x => x.ShowCDS=!x.ShowCDS),
				("Edit CDS",80,x => x.SetupCDS,x => x.SetupCDS=!x.SetupCDS),
				("Show i",80,x => x.ShowInfobutton,x => x.ShowInfobutton=!x.ShowInfobutton),
				("Source",80,x => x.EditBibliography,x => x.EditBibliography=!x.EditBibliography),
				("Problem",80,x => x.ProblemCDS,x => x.ProblemCDS=!x.ProblemCDS),
				("Medication",80,x => x.MedicationCDS,x => x.MedicationCDS=!x.MedicationCDS),
				("Allergy",80,x => x.AllergyCDS,x => x.AllergyCDS=!x.AllergyCDS),
				("Demographic",83,x => x.DemographicCDS,x => x.DemographicCDS=!x.DemographicCDS),
				("Labs",80,x => x.LabTestCDS,x => x.LabTestCDS=!x.LabTestCDS),
				("Vitals",80,x => x.VitalCDS,x => x.VitalCDS=!x.VitalCDS) };

		public FormCDSSetup() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormCDSSetup_Load(object sender,EventArgs e) {
			_listCDSPermissions=CDSPermissions.GetAll();
			_listCDSPermissionsOld=CDSPermissions.GetAll();
			FillGrid();
		}

		private void gridMain_CellClick(object sender,ODGridClickEventArgs e) {
			if(e.Col<2) {
				return;//name and group name columns.
			}
			for(int i=0;i<_listCDSPermissions.Count;i++) {
				if(_listCDSPermissions[i].CDSPermissionNum!=(long)gridMain.ListGridRows[e.Row].Tag) {
					continue;
				}
				_arrayColumns[e.Col-2].actionToggle(_listCDSPermissions[i]);
				break;
			}
			FillGrid();
		}

		private void FillGrid() {
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			GridColumn column;
			column=new GridColumn("User Name",117);
			gridMain.Columns.Add(column);
			column=new GridColumn("Group Name",120);
			gridMain.Columns.Add(column);
			foreach((string heading,int width,_,_) in _arrayColumns) {
				gridMain.Columns.Add(new GridColumn(heading,width,HorizontalAlignment.Center));
			}
			gridMain.ListGridRows.Clear();
			GridRow row;
			List<Userod> listUserods=Userods.GetDeepCopy(true);
			UserGroup[] userGroupArray=UserGroups.GetDeepCopy().ToArray();
			//if(radioUser.Checked) {//by user
			for(int i=0;i<listUserods.Count;i++) {
				row=new GridRow();
				row.Cells.Add(listUserods[i].UserName);
				row.Cells.Add(userGroupArray.FirstOrDefault(x => listUserods[i].IsInUserGroup(x.UserGroupNum))?.Description??"");//group name.
				for(int p=0;p<_listCDSPermissions.Count;p++) {
					if(listUserods[i].UserNum!=_listCDSPermissions[p].UserNum) {
						continue;
					}
					foreach((_,_,Func<CDSPermission,bool> funcGet,_) in _arrayColumns) {
						row.Cells.Add(funcGet(_listCDSPermissions[p]) ? "X" : "");//"X" if user has permission
					}
					row.Tag=_listCDSPermissions[p].CDSPermissionNum;//used to edit correct permission.
					break;
				}
				gridMain.ListGridRows.Add(row);
			}
			//}
			//else {//by user group
			//	for(int g=0;g<ArrayGroups.Length;g++) {
			//		row=new ODGridRow();
			//		row.Cells.Add("");//No User Name
			//		row.Cells.Add(ArrayGroups[g].Description);
						//TODO: Later. No time now for group level permission editing.
			//		gridMain.Rows.Add(row);
			//	}
			//}
			gridMain.EndUpdate();
		}

		private void butSave_Click(object sender,EventArgs e) {
			if(ClinicalCalls.IsOn()) {//MA-ROUTE-CHART: one save, of the users who changed, with their lines in the security log
				if(ClinicalL.TrySave(() => EhrSetupSaves.SaveCdsPermissions(_listCDSPermissions,_listCDSPermissionsOld))) {
					DialogResult=DialogResult.OK;
				}
				return;
			}
			for(int i=0;i<_listCDSPermissions.Count;i++) {
				//TODO:instead of updating all permissions. Update only the permissions neccesary.
				if(_listCDSPermissions[i].UserNum!=_listCDSPermissionsOld[i].UserNum) {
					if(ODBuild.IsDebug()) {
							throw new Exception("If this ever happens, something went wrong. We can explicitly loop through both lists and match patnums.");
						}
					else {
						continue;//should never happen, but userNums were mismatched.
					}
				}
				if(_listCDSPermissions[i].SetupCDS==_listCDSPermissionsOld[i].SetupCDS
					&& _listCDSPermissions[i].ShowCDS==_listCDSPermissionsOld[i].ShowCDS
					&& _listCDSPermissions[i].ShowInfobutton==_listCDSPermissionsOld[i].ShowInfobutton
					&& _listCDSPermissions[i].EditBibliography==_listCDSPermissionsOld[i].EditBibliography
					&& _listCDSPermissions[i].ProblemCDS==_listCDSPermissionsOld[i].ProblemCDS
					&& _listCDSPermissions[i].MedicationCDS==_listCDSPermissionsOld[i].MedicationCDS
					&& _listCDSPermissions[i].AllergyCDS==_listCDSPermissionsOld[i].AllergyCDS
					&& _listCDSPermissions[i].DemographicCDS==_listCDSPermissionsOld[i].DemographicCDS
					&& _listCDSPermissions[i].LabTestCDS==_listCDSPermissionsOld[i].LabTestCDS
					&& _listCDSPermissions[i].VitalCDS==_listCDSPermissionsOld[i].VitalCDS) 
				{
					continue;//nothing to change.
				}
				CDSPermissions.Update(_listCDSPermissions[i]);
				//The following line of code should never be re-ordered, only added to if needed.  Otherwise historical security logs may not be enterpreted correctly.
				string cdsLog="CDSPermChanged,U:"+_listCDSPermissions[i].UserNum+","
					+(_listCDSPermissions[i].SetupCDS						?"T":"F")
					+(_listCDSPermissions[i].ShowCDS						?"T":"F")
					+(_listCDSPermissions[i].ShowInfobutton			?"T":"F")
					+(_listCDSPermissions[i].EditBibliography		?"T":"F")
					+(_listCDSPermissions[i].ProblemCDS					?"T":"F")
					+(_listCDSPermissions[i].MedicationCDS			?"T":"F")
					+(_listCDSPermissions[i].AllergyCDS					?"T":"F")
					+(_listCDSPermissions[i].DemographicCDS			?"T":"F")
					+(_listCDSPermissions[i].LabTestCDS					?"T":"F")
					+(_listCDSPermissions[i].VitalCDS						?"T":"F")
					;
				SecurityLogs.MakeLogEntry(EnumPermType.SecurityAdmin,0,cdsLog);//Log entry example: CDSPermChanged,33,TTTFFFFFF
			}
			DialogResult=DialogResult.OK;
		}

	}
}