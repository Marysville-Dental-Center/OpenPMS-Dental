using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.SecurityArea;

namespace OpenPmsDental {
	public partial class FormProvStudentEdit:FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		private long _autoUserName;
		private bool _isGeneratingAbbr=true;
		private Userod _userodExisting;
		///<summary>Set this when selecting a pre-existing Student.</summary>
		public Provider ProviderStudent;
		private List<SchoolClass> _listSchoolClasses;
		///<summary>MA-ROUTE-SECURITY: whether the OpenPMS API saves what this window has, with its lines in the Audit Trail.</summary>
		public bool IsSavedByApi;
		private Provider _providerOld;
		///<summary>MA-ROUTE-SECURITY: the start password of a Save that was not done: Save pressed again gives the same one, for the user may have it already.</summary>
		private string _startPassword;
		private PasswordContainer _passwordContainerStart;
		private readonly TypedPassword _typedPassword=new TypedPassword();

		public FormProvStudentEdit() {
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<Provider>(textFirstName,nameof(Provider.FName));
			_textLimits.Set<Provider>(textLastName,nameof(Provider.LName));
			_textLimits.Set<Provider>(textAbbr,nameof(Provider.Abbr));
			_textLimits.Set<Userod>(textUserName,nameof(Userod.UserName));
			Lan.F(this);
		}

		private void FormProvStudentEdit_Load(object sender,EventArgs e) {
			SetFilterControlsAndAction(GenerateAbbr,
				(int)TimeSpan.FromSeconds(0.5).TotalMilliseconds,
				textFirstName,textLastName);
			_userodExisting=new Userod();
			//Load the Combo Box
			_listSchoolClasses=SchoolClasses.GetDeepCopy();
			for(int i=0;i<_listSchoolClasses.Count;i++) {
				comboClass.Items.Add(SchoolClasses.GetDescript(_listSchoolClasses[i]));
			}
			comboClass.SelectedIndex=0;
			//Create a provider object if none has been provided
			if(ProviderStudent==null) {
				ProviderStudent=new Provider();
			}
			IsSavedByApi=SecurityCalls.IsOnForPasswords();
			if(DomainLogin.IsWindowsAccountsOnly) {//nobody has a password here (docs/specs/api-reads.md, 8.6)
				label2.Visible=false;
				textPassword.Visible=false;
				labelPassDescription.Visible=false;
			}
			if(IsSavedByApi) {
				ProviderStudent=ProviderStudent.Copy();//a Save that is refused leaves the caller's as it is
			}
			_providerOld=ProviderStudent.Copy();
			//From the add button - Select as much pre-given info as possible
			if(ProviderStudent.IsNew) {
				labelPassDescription.Visible=false;
				_autoUserName=Providers.GetNextAvailableProvNum();
				textUserName.Text=POut.Long(_autoUserName);//User-names are suggested to be the ProvNum of the provider.  This can be changed at will.
				for(int i=0;i<_listSchoolClasses.Count;i++) {
					if(_listSchoolClasses[i].SchoolClassNum!=ProviderStudent.SchoolClassNum) {
						continue;
					}
					comboClass.SelectedIndex=i;
					break;
				}
				textFirstName.Text=ProviderStudent.FName;
				textLastName.Text=ProviderStudent.LName;
				return;
			}
			//Double-Clicking an existing student
			_isGeneratingAbbr=false;
			for(int i=0;i<_listSchoolClasses.Count;i++) {
				if(_listSchoolClasses[i].SchoolClassNum!=ProviderStudent.SchoolClassNum) {
					continue;
				}
				comboClass.SelectedIndex=i;
				break;
			}
			textAbbr.Text=ProviderStudent.Abbr;
			textFirstName.Text=ProviderStudent.FName;
			textLastName.Text=ProviderStudent.LName;
			List<Userod> listUserods=Providers.GetAttachedUsers(ProviderStudent.ProvNum);
			if(listUserods.Count>0) {
				textUserName.Text=listUserods[0].UserName;//Should always happen if they are a student.
				_userodExisting=listUserods[0];
			}
			textProvNum.Text=POut.Long(ProviderStudent.ProvNum);
		}

		private void textAbbr_KeyUp(object sender,KeyEventArgs e) {
			_isGeneratingAbbr=false;
		}

		private void GenerateAbbr() {
			if(!_isGeneratingAbbr) {
				return;
			}
			string abbr="";
			if(textLastName.TextLength>4) {
				abbr=textLastName.Text.Substring(0,4);
			}
			else {
				abbr=textLastName.Text;
			}
			if(textFirstName.TextLength>1) {
				abbr+=textFirstName.Text.Substring(0,1);
			}
			else {
				abbr+=textFirstName.Text;
			}
			textAbbr.Text=abbr;
		}

		private void butSave_Click(object sender,EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(textFirstName.Text=="") {
				MsgBox.Show(this,"Please fill in a first name.");
				return;
			}
			if(textLastName.Text=="") {
				MsgBox.Show(this,"Please fill in a last name.");
				return;
			}
			if(textAbbr.Text=="") {
				MsgBox.Show(this,"Please fill in an abbreviation.");
				return;
			}
			if(textUserName.Text=="") {
				MsgBox.Show(this,"Please fill in a user name.");
				return;
			}
			if(UserLogOn.GetRefusalOfPassword(textPassword.Text,textUserName.Text)!="") {
				MessageBox.Show(UserLogOn.GetRefusalOfPassword(textPassword.Text,textUserName.Text));
				return;
			}
			if(textPassword.Text!="" && !SecurityL.IsPresentPasswordShown(_userodExisting)) {
				return;
			}
			ProviderStudent.FName=textFirstName.Text;
			ProviderStudent.LName=textLastName.Text;
			ProviderStudent.Abbr=textAbbr.Text;
			ProviderStudent.SchoolClassNum=_listSchoolClasses[comboClass.SelectedIndex].SchoolClassNum;
			if(ProviderStudent.IsNew) {//as Edit Provider does, whose lists start with these; without a fee schedule Database Maintenance names the student
				ProviderStudent.FeeSched=ProviderStudent.FeeSched==0 ? FeeScheds.GetFirstOrDefault(x => true,true)?.FeeSchedNum??0 : ProviderStudent.FeeSched;
				ProviderStudent.Specialty=ProviderStudent.Specialty==0 ? Defs.GetDefsForCategory(DefCat.ProviderSpecialties,true).FirstOrDefault()?.DefNum??0 : ProviderStudent.Specialty;
			}
			if(IsSavedByApi) {
				SaveRouted();
				return;
			}
			using IDisposable keptDirect=SecurityCalls.IsOn() ? SecurityCalls.KeepDirect(SecurityDirect.EClinicalWorks) : null;//MA-ROUTE-SECURITY
			Userod userodNew=new Userod();
			string startPassword=null;
			if(ProviderStudent.IsNew) {
				if(textPassword.Text=="") {
					startPassword=StartPasswords.GiveTo(userodNew);
				}
				else {
					userodNew.SetPassword(Authentication.GenerateLoginDetailsSHA512(textPassword.Text));
					userodNew.PasswordIsStrong=Userods.IsPasswordStrong(textPassword.Text)=="";
				}
			}
			bool isAutoUserName=true;
			if(!ProviderStudent.IsNew || _autoUserName.ToString()!=textUserName.Text) {
				isAutoUserName=false;
			}
			if(isAutoUserName && !PrefC.GetBool(PrefName.RandomPrimaryKeys)) {//Is a new student using the default user name given
				if(textUserName.Text!=textUserName.Text.TrimEnd()) {
					MsgBox.Show(this,"User Name cannot end with white space.");
					return;
				}
				long provNum=Providers.GetNextAvailableProvNum();
				if(_autoUserName!=provNum) {
					MsgBox.Show(this,"The default user name was already taken.  The next available user name was used.");
					_autoUserName=provNum;
					if(UserLogOn.GetRefusalOfPassword(textPassword.Text,_autoUserName.ToString())!="") {
						textUserName.Text=_autoUserName.ToString();
						MessageBox.Show(UserLogOn.GetRefusalOfPassword(textPassword.Text,textUserName.Text));
						return;
					}
				}
				provNum=Providers.Insert(ProviderStudent);
				if(provNum!=_autoUserName) {
					MsgBox.Show(this,"The default user name is unavailable.  Please set a user name manually.");
					Providers.Delete(ProviderStudent);
					return;
				}
				userodNew.UserName=_autoUserName.ToString();
				userodNew.ProvNum=provNum;
				Userods.Insert(userodNew,new List<long> { PrefC.GetLong(PrefName.SecurityGroupForStudents) });
				if(startPassword!=null) {
					StartPasswordL.Show(userodNew.UserName,startPassword);
				}
				DialogResult=DialogResult.OK;
				return;
			}
			if(ProviderStudent.IsNew){
				if(textUserName.Text!=textUserName.Text.TrimEnd()) {
					MsgBox.Show(this,"User Name cannot end with white space.");
					return;
				}
				long provNum=Providers.Insert(ProviderStudent);
				userodNew.UserName=textUserName.Text;
				userodNew.ProvNum=provNum;
				try{
					Userods.Insert(userodNew,new List<long> { PrefC.GetLong(PrefName.SecurityGroupForStudents) });//Performs validation
				}
				catch(Exception ex) {
					if(ProviderStudent.IsNew) {
						Providers.Delete(ProviderStudent);
					}
					MessageBox.Show(ex.Message);
					return;
				}
				if(startPassword!=null) {
					StartPasswordL.Show(userodNew.UserName,startPassword);
				}
				DialogResult=DialogResult.OK;
				return;
			}
			//not new
			Providers.Update(ProviderStudent);
			try{
				//Performs validation. An empty box keeps the password.
				if(Userods.UpdateNameAndPassword(_userodExisting,textUserName.Text,textPassword.Text) && _userodExisting.UserNum!=0) {
					AccessLog.PasswordChanged(textUserName.Text);
				}
			}
			catch(Exception ex) {
				if(ProviderStudent.IsNew) {
					Providers.Delete(ProviderStudent);
				}
				MessageBox.Show(ex.Message);
				return;
			}
			DialogResult=DialogResult.OK;
		}

		///<summary>MA-ROUTE-SECURITY: the student and their user in one request. Refused, the window stays open with nothing saved.</summary>
		private void SaveRouted() {
			Userod userodPassword=null;
			string startPassword=null;
			if(ProviderStudent.ProvNum==0) {
				if(textUserName.Text!=textUserName.Text.TrimEnd()) {
					MsgBox.Show(this,"User Name cannot end with white space.");
					return;
				}
				long provNumNext=Providers.GetNextAvailableProvNum();
				if(_autoUserName.ToString()==textUserName.Text && !PrefC.GetBool(PrefName.RandomPrimaryKeys) && _autoUserName!=provNumNext) {
					MsgBox.Show(this,"The default user name was already taken.  The next available user name was used.");
					_autoUserName=provNumNext;
					textUserName.Text=_autoUserName.ToString();
					if(UserLogOn.GetRefusalOfPassword(textPassword.Text,textUserName.Text)!="") {
						MessageBox.Show(UserLogOn.GetRefusalOfPassword(textPassword.Text,textUserName.Text));
						return;
					}
				}
			}
			if(textPassword.Text!="") {
				userodPassword=new Userod { UserNum=_userodExisting.UserNum,PasswordIsStrong=Userods.IsPasswordStrong(textPassword.Text)=="" };
				userodPassword.SetPassword(_typedPassword.GetContainer(textPassword.Text));
			}
			else if(ProviderStudent.ProvNum==0 && !DomainLogin.IsWindowsAccountsOnly) {
				if(_startPassword==null) {
					_startPassword=StartPasswords.Create();
					_passwordContainerStart=StartPasswords.GetContainer(_startPassword);
				}
				startPassword=_startPassword;
				userodPassword=new Userod();
				StartPasswords.GiveTo(userodPassword,_passwordContainerStart);
			}
			ProviderEditRows providerEditRowsOld=new ProviderEditRows { UserName=_userodExisting.UserNum==0 ? null : _userodExisting.UserName };
			ProviderEditRows providerEditRows=new ProviderEditRows { UserName=ProviderStudent.ProvNum==0 || _userodExisting.UserNum!=0 ? textUserName.Text : null };
			if(!SecurityAreaL.TrySave(() => ProviderEdit.Save(this,ProviderStudent,_providerOld,providerEditRows,providerEditRowsOld,userodPassword,0,new List<string>(),SecurityAreaL.Confirm))) {
				return;
			}
			DataValid.SetInvalidNoSignal(InvalidType.Security);
			if(startPassword!=null) {
				StartPasswordL.Show(textUserName.Text,startPassword);
			}
			DialogResult=DialogResult.OK;
		}

	}
}