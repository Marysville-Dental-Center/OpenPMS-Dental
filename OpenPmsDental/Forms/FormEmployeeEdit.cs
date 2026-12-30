using System;
using System.Drawing;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows.Forms;
using System.IO;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.TimeClock;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness.Softphone;

namespace OpenPmsDental{
	///<summary></summary>
	public partial class FormEmployeeEdit : FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		///<summary></summary>
		public bool IsNew;
		public Employee EmployeeCur;

		///<summary></summary>
		public FormEmployeeEdit(){
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<Employee>(textLName,nameof(Employee.LName));
			_textLimits.Set<Employee>(textFName,nameof(Employee.FName));
			_textLimits.Set<Employee>(textMI,nameof(Employee.MiddleI));
			_textLimits.Set<Employee>(textPayrollID,nameof(Employee.PayrollID));
			_textLimits.Set<Employee>(textWirelessPhone,nameof(Employee.WirelessPhone));
			_textLimits.Set<Employee>(textEmailWork,nameof(Employee.EmailWork));
			_textLimits.Set<Employee>(textEmailPersonal,nameof(Employee.EmailPersonal));
			//CRM-3c (docs/specs/click-to-call.md): the call button in the employee's wireless phone and extension fields.
			ClickToCall.AddToField(textWirelessPhone,CallKind.Employee);
			ClickToCall.AddToField(textPhoneExt,CallKind.Extension);
			Lan.F(this);
		}

		private void FormEmployeeEdit_Load(object sender, System.EventArgs e) {
			checkIsHidden.Checked=EmployeeCur.IsHidden;
			textLName.Text=EmployeeCur.LName;
			textFName.Text=EmployeeCur.FName;
			textMI.Text=EmployeeCur.MiddleI;
			textPayrollID.Text=EmployeeCur.PayrollID;
			textPhoneExt.Text=EmployeeCur.PhoneExt.ToString();
			textWirelessPhone.Text=EmployeeCur.WirelessPhone;
			textEmailWork.Text=EmployeeCur.EmailWork;
			textEmailPersonal.Text=EmployeeCur.EmailPersonal;
			checkIsFurloughed.Checked=EmployeeCur.IsFurloughed;
			checkIsWorkingHome.Checked=EmployeeCur.IsWorkingHome;
			comboReportsTo.Items.AddNone<Employee>();
			List<Employee> listEmployees=Employees.GetDeepCopy(isShort:true);//excludes hidden
			comboReportsTo.Items.AddList(listEmployees,x=>x.FName+" "+x.LName);
			comboReportsTo.SetSelectedKey<Employee>(EmployeeCur.ReportsTo,x=>x.EmployeeNum);
			//Open Dental 26.1 (M2-EMP): job title from Setup, Definitions, Employee Titles. A hidden title is offered only when it is the current one.
			comboTitle.Items.AddDefNone();
			comboTitle.Items.AddDefs(Employees.GetTitlesForPicker(EmployeeCur.Title));
			comboTitle.SetSelectedDefNum(EmployeeCur.Title);
		}

		private void butDelete_Click(object sender,EventArgs e) {
			if(IsNew){
				DialogResult=DialogResult.Cancel;
				return;
			}
			//not new:
			try{
				if(!AppointmentL.TrySave(this,() => Employees.Delete(EmployeeCur.EmployeeNum))) {//MA-ROUTE-APPT
					return;
				}
			}
			catch(ApplicationException ex){
				MessageBox.Show(ex.Message);
				return;
			}
			DialogResult=DialogResult.OK;
		}

		private void butSave_Click(object sender, System.EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(textLName.Text.Trim()=="" && textFName.Text.Trim()=="") {//before anything is changed: the next Save compares with what is stored
				MsgBox.Show(Lan.g(this,"Must include either first name or last name"));
				return;
			}
			Employee employeeOld=EmployeeCur.Copy();
			EmployeeCur.IsHidden=checkIsHidden.Checked;
			EmployeeCur.LName=textLName.Text.Trim();//remove any leading/trailing whitespace
			EmployeeCur.FName=textFName.Text.Trim();//remove any leading/trailing whitespace
			EmployeeCur.MiddleI=textMI.Text;
			EmployeeCur.PayrollID=textPayrollID.Text;
			try{
				EmployeeCur.PhoneExt=PIn.Int(textPhoneExt.Text);
			}
			catch{
				EmployeeCur.PhoneExt=0;
			}
			EmployeeCur.WirelessPhone=textWirelessPhone.Text;
			EmployeeCur.EmailWork=textEmailWork.Text;
			EmployeeCur.EmailPersonal=textEmailPersonal.Text;
			EmployeeCur.IsFurloughed=checkIsFurloughed.Checked;
			EmployeeCur.IsWorkingHome=checkIsWorkingHome.Checked;
			EmployeeCur.ReportsTo=comboReportsTo.GetSelectedKey<Employee>(x=>x.EmployeeNum);
			EmployeeCur.Title=comboTitle.GetSelectedDefNum();
			if(TimeClockCalls.IsOn()) {//MA-ROUTE-ACCT
				if(SetupListsL.TrySave(() => TimeClockCalls.Area.SaveRow(EmployeeCur,employeeOld,IsNew),EmployeeCur,employeeOld)) {
					DialogResult=DialogResult.OK;
				}
				return;
			}
			if(IsNew) {
				try {
					Employees.Insert(EmployeeCur);
				}
				catch(ApplicationException ex) {
					MsgBox.Show(ex.Message);
					return;
				}
				DialogResult=DialogResult.OK;
				return;
			}
			try {
				Employees.UpdateChanged(EmployeeCur,employeeOld);
			}
			catch(Exception ex) {
				MessageBox.Show(ex.Message);
				return;
			}
			DialogResult=DialogResult.OK;
		}

	}
}