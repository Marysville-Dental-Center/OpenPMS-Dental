// BUGS-ACCESS: providers, and the clinics a user is restricted to. On this run's scratch database (ScratchDb) with made-up rows.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UnitTestsCore;
using ApiArea=OpenPmsDentalBusiness.Api.ApiArea;
using ApiException=OpenPmsDentalBusiness.Api.ApiException;
using ApiRouting=OpenPmsDentalBusiness.Api.ApiRouting;
using ApiRows=OpenPmsDentalBusiness.Api.Rows.ApiRows;

namespace ODOPTSTests {
	[TestClass]
	public class AccessProviderClinicTests {
		[TestInitialize]
		public void TestInitialize() {
			ScratchDb.Begin();
			Security.CurUser=AccessRig.NewUser("Synthetic-9",null,AccessRig.NewGroup(EnumPermType.SecurityAdmin,EnumPermType.Setup,EnumPermType.ClinicEdit,
				EnumPermType.ProviderAdd,EnumPermType.ProviderEdit));
		}

		#region Restriction to clinics (12)
		private static long NewClinic(bool isHidden=false) {
			return ClinicT.CreateClinic(AccessRig.NewName("Clinic "),isHidden:isHidden).ClinicNum;
		}

		private static Userod NewClinicUser(bool isRestricted,long clinicNumDefault,params long[] arrayClinicNums) {
			Userod userod=AccessRig.NewUser(actionFill:x => { x.ClinicIsRestricted=isRestricted; x.ClinicNum=clinicNumDefault; });
			foreach(long clinicNum in arrayClinicNums) {
				UserClinics.Insert(new UserClinic(clinicNum,userod.UserNum));
			}
			UserClinics.RefreshCache();
			return userod;
		}

		///<summary>Which of the test's clinics the user may use, then the same with the hidden ones: "A / A", "AB+HQ / ABC".</summary>
		private static string Sees(Userod userod,long clinicNumA,long clinicNumB,long clinicNumC) {
			List<long> listClinicNums=Clinics.GetForUserod(userod,doIncludeHQ:true).Select(x => x.ClinicNum).ToList();
			List<long> listClinicNumsAll=Clinics.GetAllForUserod(userod).Select(x => x.ClinicNum).ToList();
			string Letters(List<long> listNums) {
				return (listNums.Contains(clinicNumA) ? "A" : "")+(listNums.Contains(clinicNumB) ? "B" : "")+(listNums.Contains(clinicNumC) ? "C" : "")
					+(listNums.Contains(0) ? "+HQ" : "");
			}
			return Letters(listClinicNums)+" / "+Letters(listClinicNumsAll);
		}

		[TestMethod]
		public void Clinics_EachKindOfUser_SeesTheirOwn() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.EasyNoClinics,"0"));
			long a=NewClinic();
			long b=NewClinic();
			long c=NewClinic(isHidden:true);
			//The same as before BUGS-ACCESS, but for the two rows marked, which were "AB+HQ / ABC".
			Assert.AreEqual("AB+HQ / ABC",Sees(NewClinicUser(false,0),a,b,c),"Not restricted.");
			Assert.AreEqual("AB+HQ / ABC",Sees(NewClinicUser(false,a),a,b,c),"Not restricted, with a default clinic.");
			Assert.AreEqual("AB+HQ / ABC",Sees(NewClinicUser(false,a,a),a,b,c),"Not restricted, with a clinic's row left from before.");
			Assert.AreEqual("A / A",Sees(NewClinicUser(true,a,a),a,b,c),"Restricted to one clinic.");
			Assert.AreEqual("AB / ABC",Sees(NewClinicUser(true,a,a,b,c),a,b,c),"Restricted to several.");
			Assert.AreEqual(" / ",Sees(NewClinicUser(true,a),a,b,c),"Restricted, without a clinic's row.");
			Assert.AreEqual("B / B",Sees(NewClinicUser(true,0,b),a,b,c),"Marked: restricted, without a default clinic.");
			Assert.AreEqual(" / ",Sees(NewClinicUser(true,0),a,b,c),"Marked: restricted, without a default clinic and without a clinic's row.");
		}

		[TestMethod]
		public void Clinics_TurnedOff_RestrictNobody() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.EasyNoClinics,"1"));
			long a=NewClinic();
			long b=NewClinic();
			Assert.AreEqual("AB+HQ / AB",Sees(NewClinicUser(true,0,b),a,b,-1));
		}

		[TestMethod]
		public void Clinics_AtLogOn_ARestrictedUserStartsInOneOfTheirs() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.EasyNoClinics,"0"),(PrefName.ClinicTrackLast,"None"));
			long a=NewClinic();
			long b=NewClinic();
			long c=NewClinic(isHidden:true);
			long ClinicAtLogOn(Userod userod) {
				Security.CurUser=userod;
				Clinics.LoadClinicNumForUser();
				return Clinics.ClinicNum;
			}
			try {
				foreach(string track in new[] { "None","User","Workstation" }) {
					ScratchDb.SetPrefRaw("ClinicTrackLast",track);
					Assert.AreEqual(a,ClinicAtLogOn(NewClinicUser(true,a,a,b)),track+": the default clinic.");
					Assert.AreEqual(0,ClinicAtLogOn(NewClinicUser(false,0)),track+": not restricted.");
					Assert.AreEqual(b,ClinicAtLogOn(NewClinicUser(true,0,b)),track+": no default clinic.");
					Assert.AreEqual(b,ClinicAtLogOn(NewClinicUser(true,c,b,c)),track+": the default clinic is hidden.");
					Assert.AreEqual(c,ClinicAtLogOn(NewClinicUser(true,c,c)),track+": the only clinic is hidden.");
					Assert.AreEqual(0,ClinicAtLogOn(NewClinicUser(true,a)),track+": no clinic was chosen, and the default clinic is none of them.");
				}
			}
			finally {
				Clinics.LoadClinicNumForUser("0");
			}
		}

		///<summary>Without any clinic of theirs a restricted user is not in Headquarters, which has every clinic: they see the operatories without a clinic, also in a view that has others.</summary>
		[TestMethod]
		public void Clinics_ARestrictedUserWithoutAnyClinic_SeesTheOperatoriesWithoutAClinic() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.EasyNoClinics,"0"),(PrefName.ClinicTrackLast,"None"));
			long a=NewClinic();
			long opNumOfClinic=OperatoryT.CreateOperatory(clinicNum:a).OperatoryNum;
			long opNumOfNone=OperatoryT.CreateOperatory().OperatoryNum;
			ApptView apptView=new ApptView { Description="For all",ClinicNum=0 };
			ApptViews.Insert(apptView);
			foreach(long opNum in new[] { opNumOfClinic,opNumOfNone }) {
				ApptViewItems.Insert(new ApptViewItem { ApptViewNum=apptView.ApptViewNum,OpNum=opNum });
			}
			Cache.Refresh(InvalidType.Operatories,InvalidType.Views);
			string OpsSeen(Userod userod) {
				Security.CurUser=userod;
				Clinics.LoadClinicNumForUser();
				string Name(IEnumerable<long> enumerableOpNums) {
					return (enumerableOpNums.Contains(opNumOfClinic) ? "clinic " : "")+(enumerableOpNums.Contains(opNumOfNone) ? "none" : "");
				}
				return Clinics.IsHeadquarters()+"; "+Name(ApptViewItems.GetOpsForView(0))+"; "+Name(ApptViewItemL.GetOpsForApptView(null,false,null).Select(x => x.OperatoryNum))
					+"; "+Name(ApptViewItemL.GetOpsForApptView(apptView,false,null).Select(x => x.OperatoryNum));
			}
			try {
				Assert.AreEqual("True; clinic none; clinic none; clinic none",OpsSeen(NewClinicUser(false,0)),"Headquarters");
				Assert.AreEqual("False; clinic ; clinic ; clinic none",OpsSeen(NewClinicUser(true,a,a)),"One clinic, with a view that somebody made for it");
				Assert.AreEqual("False; none; none; none",OpsSeen(NewClinicUser(true,a)),"No clinic");
			}
			finally {
				Clinics.LoadClinicNumForUser("0");
				ApptViewItems.DeleteAllForView(apptView);
				ApptViews.Delete(apptView);
				DataCore.NonQ("DELETE FROM operatory WHERE OperatoryNum IN("+POut.Long(opNumOfClinic)+","+POut.Long(opNumOfNone)+")");
				Cache.Refresh(InvalidType.Operatories,InvalidType.Views);
			}
		}

		[TestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void Clinics_AfterAnotherUsersChoiceInTheMenu_TheNextOneStartsInTheirOwn(bool isLoggedOff) {
			using PrefsFor prefsFor=new PrefsFor((PrefName.EasyNoClinics,"0"),(PrefName.ClinicTrackLast,"None"));
			long a=NewClinic();
			long b=NewClinic();
			try {
				Security.CurUser=NewClinicUser(false,0);
				Clinics.LoadClinicNumForUser();
				Clinics.SetClinicNum(a);
				Assert.AreEqual(a,Clinics.ClinicNum);
				if(isLoggedOff) {
					Clinics.LogOff();
					Assert.AreEqual(0,Clinics.ClinicNum);
				}
				Security.CurUser=NewClinicUser(true,b,b);
				Clinics.LoadClinicNumForUser();
				Assert.AreEqual(b,Clinics.ClinicNum);
			}
			finally {
				Clinics.LoadClinicNumForUser("0");
			}
		}

		[TestMethod]
		public void RecordNames_OfARestrictedUserWithoutADefaultClinic_AreThoseOfTheirClinics() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.EasyNoClinics,"0"));
			long a=NewClinic();
			long b=NewClinic();
			CollectionAssert.AreEquivalent(new[] { a,b },RecordNameReader.GetClinicNumsSeen(NewClinicUser(true,a,a,b)));
			Assert.IsNull(RecordNameReader.GetClinicNumsSeen(NewClinicUser(false,0)));
			CollectionAssert.AreEquivalent(new[] { b },RecordNameReader.GetClinicNumsSeen(NewClinicUser(true,0,b)));
		}

		///<summary>Only the clinics chosen for a user count, hidden ones too: not a default clinic that is none of them.</summary>
		[TestMethod]
		public void RecordNames_ADefaultClinicOutsideTheChosenOnes_DoesNotCount() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.EasyNoClinics,"0"));
			long a=NewClinic();
			long b=NewClinic();
			CollectionAssert.AreEquivalent(new[] { b },RecordNameReader.GetClinicNumsSeen(NewClinicUser(true,a,b)));
			Assert.AreEqual(0,RecordNameReader.GetClinicNumsSeen(NewClinicUser(true,a))!.Count);
			Clinic clinic=Clinics.GetClinic(b);
			clinic.IsHidden=true;
			Clinics.Update(clinic);
			Clinics.RefreshCache();
			CollectionAssert.AreEquivalent(new[] { b },RecordNameReader.GetClinicNumsSeen(NewClinicUser(true,a,b)));
		}

		private static string UserClinicState(Userod userod) {
			return AccessRig.UserValue("ClinicNum",userod.UserNum)+" "+AccessRig.UserValue("ClinicIsRestricted",userod.UserNum);
		}

		[TestMethod]
		public void DatabaseMaintenance_KeepsTheRestriction_AndPicksADefaultClinic() {
			DataCore.NonQ("UPDATE userod SET ClinicNum=0,ClinicIsRestricted=0");//what the other tests left
			long a=NewClinic();
			long b=NewClinic();
			long clinicNumGone=b+1000;
			Userod userodGone=NewClinicUser(true,clinicNumGone,b,clinicNumGone);
			Userod userodNoDefault=NewClinicUser(true,0,a);
			Userod userodNoClinic=NewClinicUser(true,0);
			Userod userodFree=NewClinicUser(false,clinicNumGone);
			DatabaseMaintenances.UserodInvalidClinicNum(false,DbmMode.Fix);
			string log=DatabaseMaintenances.UserodInvalidRestrictedClinic(false,DbmMode.Fix);
			Assert.AreEqual(POut.Long(b)+" 1",UserClinicState(userodGone));
			Assert.AreEqual(POut.Long(a)+" 1",UserClinicState(userodNoDefault));
			Assert.AreEqual("0 1",UserClinicState(userodNoClinic),"Nothing to pick from: the user stays restricted.");
			StringAssert.Contains(log,userodNoClinic.UserName);
			Assert.AreEqual("0 0",UserClinicState(userodFree));
			//A second run finds only the user whom an administrator must give a clinic.
			Assert.AreEqual("",DatabaseMaintenances.UserodInvalidClinicNum(false,DbmMode.Check));
			StringAssert.Contains(DatabaseMaintenances.UserodInvalidRestrictedClinic(false,DbmMode.Check),userodNoClinic.UserName);
			DataCore.NonQ("UPDATE userod SET ClinicIsRestricted=0 WHERE UserNum="+POut.Long(userodNoClinic.UserNum));
			Assert.AreEqual("",DatabaseMaintenances.UserodInvalidRestrictedClinic(false,DbmMode.Check));
		}

		[TestMethod]
		public void EditUser_ARestrictedUserWithoutADefaultClinic_KeepsTheRestriction() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.EasyNoClinics,"0"));
			long a=NewClinic();
			Userod userod=NewClinicUser(true,0,a);
			List<string> listMessages=AccessRig.Run(() => {
				using FormUserEdit formUserEdit=new FormUserEdit(userod);
				AccessRig.Call(formUserEdit,"FormUserEdit_Load");
				AccessRig.Call(formUserEdit,"butSave_Click");
			});
			Assert.AreEqual("0 1",UserClinicState(userod),string.Join("\r\n",listMessages));
			Assert.AreEqual(1,listMessages.Count);
			StringAssert.Contains(listMessages[0],"Default Clinic");
			UserClinics.RefreshCache();
			Assert.AreEqual(a,UserClinics.GetForUser(userod.UserNum).Single().ClinicNum);
		}

		///<summary>Edit User, opened and saved, with whatever is changed between; what was said.</summary>
		private static List<string> SaveInEditUser(Userod userod,Action<FormUserEdit>? actionChange=null) {
			return AccessRig.Run(() => {
				using FormUserEdit formUserEdit=new FormUserEdit(userod);
				AccessRig.Call(formUserEdit,"FormUserEdit_Load");
				actionChange?.Invoke(formUserEdit);
				AccessRig.Call(formUserEdit,"butSave_Click");
			});
		}

		private static string GetClinicsOf(Userod userod) {
			return string.Join(",",DataCore.GetTable("SELECT ClinicNum FROM userclinic WHERE UserNum="+POut.Long(userod.UserNum)+" ORDER BY ClinicNum").Rows.Cast<System.Data.DataRow>().Select(x => x[0]));
		}

		[TestMethod]
		public void EditUser_SavedUnchanged_KeepsAHiddenClinic_AndARestrictionWithoutAClinic() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.EasyNoClinics,"0"));
			long a=NewClinic();
			long c=NewClinic(isHidden:true);
			Userod userodHidden=NewClinicUser(true,a,a,c);
			Userod userodNone=NewClinicUser(true,a);
			Userod userodFree=NewClinicUser(false,a,c);
			foreach(Userod userod in new[] { userodHidden,userodNone,userodFree }) {
				Assert.AreEqual(0,SaveInEditUser(userod).Count,"Nothing is asked.");
			}
			Assert.AreEqual(a+" 1 "+a+","+c,UserClinicState(userodHidden)+" "+GetClinicsOf(userodHidden));
			Assert.AreEqual(a+" 1 ",UserClinicState(userodNone)+" "+GetClinicsOf(userodNone));
			Assert.AreEqual(a+" 0 ",UserClinicState(userodFree)+" "+GetClinicsOf(userodFree),"Not restricted: a row left from before goes, as it did.");
		}

		[TestMethod]
		public void EditUser_AllClinics_TakesTheRestrictionOff() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.EasyNoClinics,"0"));
			long a=NewClinic();
			long c=NewClinic(isHidden:true);
			Userod userod=NewClinicUser(true,a,a,c);
			List<string> listMessages=SaveInEditUser(userod,x => {
				AccessRig.Get<OpenPmsDental.UI.ListBox>(x,"listClinic").SelectedIndex=0;
				AccessRig.Get<OpenPmsDental.UI.ListBox>(x,"listClinicMulti").SetAll(false);
			});
			Assert.AreEqual(0,listMessages.Count,"All was chosen, so nothing is asked.");
			Assert.AreEqual("0 0 ",UserClinicState(userod)+" "+GetClinicsOf(userod));
		}

		[TestMethod]
		public void EditUser_WithTheLastClinicTakenAway_AsksFirst() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.EasyNoClinics,"0"));
			long a=NewClinic();
			Userod userod=NewClinicUser(true,a,a);
			List<string> listMessages=SaveInEditUser(userod,x => AccessRig.Get<OpenPmsDental.UI.ListBox>(x,"listClinicMulti").SetAll(false));
			Assert.AreEqual(1,listMessages.Count);
			StringAssert.Contains(listMessages[0],"sees every clinic");
		}

		[TestMethod]
		public void EditUser_WithClinicsTurnedOff_LeavesTheClinicsOfTheUserAlone() {
			long a;
			Userod userod;
			using(PrefsFor prefsFor=new PrefsFor((PrefName.EasyNoClinics,"0"))) {
				a=NewClinic();
				userod=NewClinicUser(true,a,a);
			}
			using PrefsFor prefsForOff=new PrefsFor((PrefName.EasyNoClinics,"1"));
			Assert.AreEqual(0,SaveInEditUser(userod).Count);
			Assert.AreEqual(a+" 1 "+a,UserClinicState(userod)+" "+GetClinicsOf(userod));
		}

		[TestMethod]
		public void ApiSession_OfARestrictedUserWithoutAClinic_NamesNone() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.EasyNoClinics,"0"),(PrefName.ClinicTrackLast,"None"));
			long a=NewClinic();
			try {
				Security.CurUser=NewClinicUser(true,a);
				Clinics.LoadClinicNumForUser();
				Assert.IsNull(OpenPmsDentalBusiness.Api.ApiConnection.GetClinicNum());
				Security.CurUser=NewClinicUser(true,a,a);
				Clinics.LoadClinicNumForUser();
				Assert.AreEqual(a,OpenPmsDentalBusiness.Api.ApiConnection.GetClinicNum());
			}
			finally {
				Clinics.LoadClinicNumForUser("0");
			}
		}
		#endregion Restriction to clinics (12)

		#region Clinics (22, 29)
		private static void AddSpecialty(Form form,long defNum) {
			((FormClinicEdit)form).ListDefLinksSpecialties.Add(new DefLink { DefNum=defNum,LinkType=DefLinkType.ClinicSpecialty });
			AccessRig.Call(form,"butSave_Click");
		}

		private static string GetSpecialties(long clinicNum) {
			return string.Join(",",DefLinks.GetDefLinksForClinicSpecialties(clinicNum).Select(x => x.DefNum));
		}

		[TestMethod]
		public void EditClinic_FromTheSetupWizard_SavesTheSpecialties() {
			long defNum=DefT.CreateDefinition(DefCat.ClinicSpecialty,AccessRig.NewName("Specialty ")).DefNum;
			long clinicNum=NewClinic();
			string abbrNew=AccessRig.NewName("New ");
			AccessRig.Run(() => {
				using OpenPmsDental.User_Controls.SetupWizard.UserControlSetupWizClinic userControl=new OpenPmsDental.User_Controls.SetupWizard.UserControlSetupWizClinic();
				AccessRig.Call(userControl,"FillGrid");
				OpenPmsDental.UI.GridOD gridMain=AccessRig.Get<OpenPmsDental.UI.GridOD>(userControl,"gridMain");
				int idx=gridMain.ListGridRows.ToList().FindIndex(x => ((Clinic)x.Tag).ClinicNum==clinicNum);
				AccessRig.Call(userControl,"gridMain_CellDoubleClick",null,new OpenPmsDental.UI.ODGridClickEventArgs(0,idx,MouseButtons.Left));
				AccessRig.Call(userControl,"butAdd_Click");
			},actionWindow:form => {
				if(((FormClinicEdit)form).ClinicCur.ClinicNum==0) {
					AccessRig.Get<Control>(form,"textDescription").Text=abbrNew;
					AccessRig.Get<Control>(form,"textClinicAbbr").Text=abbrNew;
				}
				AddSpecialty(form,defNum);
			});
			Assert.AreEqual(POut.Long(defNum),GetSpecialties(clinicNum));
			long clinicNumNew=PIn.Long(DataCore.GetScalar("SELECT ClinicNum FROM clinic WHERE Abbr='"+POut.String(abbrNew)+"'"));
			Assert.IsTrue(clinicNumNew>0);
			Assert.AreEqual(POut.Long(defNum),GetSpecialties(clinicNumNew));
		}

		private static List<long> GetWizardClinics(OpenPmsDental.User_Controls.SetupWizard.UserControlSetupWizClinic userControl) {
			return AccessRig.Get<OpenPmsDental.UI.GridOD>(userControl,"gridMain").ListGridRows.Select(x => ((Clinic)x.Tag).ClinicNum).ToList();
		}

		[TestMethod]
		public void SetupWizard_ListsTheUsersClinics_AsTheClinicsWindowDoes() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.EasyNoClinics,"0"));
			long a=NewClinic();
			long b=NewClinic();
			long c=NewClinic(isHidden:true);
			foreach((Userod userod,bool isOwnOnly) in new[] { (NewClinicUser(false,a,a),false),(NewClinicUser(true,a,a,c),true),(NewClinicUser(true,0,a,c),true) }) {
				Security.CurUser=userod;
				List<long> listWizard=new List<long>();
				List<long> listWindow=new List<long>();
				AccessRig.Run(() => {
					using OpenPmsDental.User_Controls.SetupWizard.UserControlSetupWizClinic userControl=new OpenPmsDental.User_Controls.SetupWizard.UserControlSetupWizClinic();
					AccessRig.Call(userControl,"FillGrid");
					listWizard=GetWizardClinics(userControl);
					using FormClinics formClinics=new FormClinics();
					AccessRig.Call(formClinics,"FormClinics_Load");
					listWindow=formClinics.ListClinics.Select(x => x.ClinicNum).ToList();
				});
				CollectionAssert.AreEquivalent(listWindow,listWizard);
				Assert.AreEqual(!isOwnOnly,listWizard.Contains(b));
				CollectionAssert.IsSubsetOf(new[] { a,c },listWizard);
			}
			//The status is that of the same clinics: one of the others that is not filled in does not count.
			DataCore.NonQ("UPDATE clinic SET Phone='5035550121',Address='1 Example St' WHERE ClinicNum="+POut.Long(a));
			DataCore.NonQ("UPDATE clinic SET Phone='' WHERE ClinicNum="+POut.Long(b));
			Clinics.RefreshCache();
			Assert.AreEqual(ODSetupStatus.Complete,new OpenPmsDental.SetupWizard.ClinicSetup().GetStatus);
			Security.CurUser=NewClinicUser(false,a);
			Assert.AreEqual(ODSetupStatus.NeedsAttention,new OpenPmsDental.SetupWizard.ClinicSetup().GetStatus);
		}

		[TestMethod]
		public void SetupWizard_GoesOnShowingAClinicJustAdded() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.EasyNoClinics,"0"));
			long a=NewClinic();
			Userod userod=AccessRig.NewUser("Synthetic-9",x => { x.ClinicIsRestricted=true; x.ClinicNum=a; },AccessRig.NewGroup(EnumPermType.ClinicEdit));
			UserClinics.Insert(new UserClinic(a,userod.UserNum));
			UserClinics.RefreshCache();
			Security.CurUser=userod;
			string abbrNew=AccessRig.NewName("New ");
			List<long> listClinicNums=new List<long>();
			AccessRig.Run(() => {
				using OpenPmsDental.User_Controls.SetupWizard.UserControlSetupWizClinic userControl=new OpenPmsDental.User_Controls.SetupWizard.UserControlSetupWizClinic();
				AccessRig.Call(userControl,"FillGrid");
				AccessRig.Call(userControl,"butAdd_Click");
				Clinics.RefreshCache();//as the main window does
				AccessRig.Call(userControl,"FillGrid");
				listClinicNums=GetWizardClinics(userControl);
			},actionWindow:form => {
				if(!(form is FormClinicEdit)) {
					return;
				}
				AccessRig.Get<Control>(form,"textDescription").Text=abbrNew;
				AccessRig.Get<Control>(form,"textClinicAbbr").Text=abbrNew;
				AccessRig.Call(form,"butSave_Click");
			});
			long clinicNumNew=PIn.Long(DataCore.GetScalar("SELECT ClinicNum FROM clinic WHERE Abbr='"+POut.String(abbrNew)+"'"));
			CollectionAssert.AreEqual(new[] { a,clinicNumNew },listClinicNums);
		}

		///<summary>Until clinics are saved through the OpenPMS API too, their specialties are a second save.</summary>
		[TestMethod]
		public void EditClinic_WithSpecialtiesRefused_SaysThatTheClinicWasSavedWithoutThem() {
			long defNum=DefT.CreateDefinition(DefCat.ClinicSpecialty,AccessRig.NewName("Specialty ")).DefNum;
			long clinicNum=NewClinic();
			string description=AccessRig.NewName("Changed ");
			List<string> listTexts=new List<string>();
			Func<ApiArea,bool>? funcIsRoutedOld=ApiRouting.FuncIsRoutedOverride;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.SetupLists;
			ApiRows.FuncGetSessionOverride=() => throw new ApiException("setDefLinks",403,"forbidden","","Not for this one.");
			SetupSaveL.ActionShowOverride=listTexts.Add;
			try {
				AccessRig.Run(() => {
					using OpenPmsDental.User_Controls.SetupWizard.UserControlSetupWizClinic userControl=new OpenPmsDental.User_Controls.SetupWizard.UserControlSetupWizClinic();
					AccessRig.Call(userControl,"FillGrid");
					AccessRig.Call(userControl,"gridMain_CellDoubleClick",null,new OpenPmsDental.UI.ODGridClickEventArgs(0,GetWizardClinics(userControl).IndexOf(clinicNum),MouseButtons.Left));
				},actionWindow:form => {
					if(form is FormClinicEdit) {
						AccessRig.Get<Control>(form,"textDescription").Text=description;
						AddSpecialty(form,defNum);
					}
				});
			}
			finally {
				ApiRouting.FuncIsRoutedOverride=funcIsRoutedOld;
				ApiRows.FuncGetSessionOverride=null;
				SetupSaveL.ActionShowOverride=null;
			}
			CollectionAssert.AreEqual(new[] { "Not for this one.\r\nThe clinic was saved, but its specialties were not changed." },listTexts);
			Assert.AreEqual(description,DataCore.GetScalar("SELECT Description FROM clinic WHERE ClinicNum="+POut.Long(clinicNum)));
			Assert.AreEqual("",GetSpecialties(clinicNum));
		}

		private static string GetOwnPrefs(long clinicNum) {
			return string.Join(" ",DataCore.GetTable("SELECT PrefName,ValueString FROM clinicpref WHERE ClinicNum="+POut.Long(clinicNum)
				+" AND PrefName IN('PracticeDefaultBillType','InsDefaultAssignBen','InsAutoReceiveNoAssign') ORDER BY PrefName").Select().Select(x => x["PrefName"]+"="+x["ValueString"]));
		}

		[TestMethod]
		public void EditClinic_OfANewClinic_StoresItsOwnSettingsForIt_NotForHeadquarters() {
			DataCore.NonQ("DELETE FROM clinicpref WHERE ClinicNum=0");
			ClinicPrefs.InsertPref(PrefName.InsDefaultAssignBen,0,"0");//what an earlier version left
			ClinicPrefs.RefreshCache();
			string abbrNew=AccessRig.NewName("New ");
			AccessRig.Run(() => {
				using OpenPmsDental.User_Controls.SetupWizard.UserControlSetupWizClinic userControl=new OpenPmsDental.User_Controls.SetupWizard.UserControlSetupWizClinic();
				AccessRig.Call(userControl,"FillGrid");
				AccessRig.Call(userControl,"butAdd_Click");
			},actionWindow:form => {
				if(!(form is FormClinicEdit)) {
					return;
				}
				Assert.IsFalse(AccessRig.Get<OpenPmsDental.UI.CheckBox>(form,"checkAlwaysAssignBenToPatient").Checked,"A row without a clinic is not the new one's.");
				AccessRig.Get<Control>(form,"textDescription").Text=abbrNew;
				AccessRig.Get<Control>(form,"textClinicAbbr").Text=abbrNew;
				AccessRig.Get<OpenPmsDental.UI.ComboBox>(form,"comboInsAutoReceiveNoAssign").SetSelected(1);
				AccessRig.Call(form,"butSave_Click");
			});
			long clinicNumNew=PIn.Long(DataCore.GetScalar("SELECT ClinicNum FROM clinic WHERE Abbr='"+POut.String(abbrNew)+"'"));
			Assert.IsTrue(clinicNumNew>0);
			Assert.AreEqual("InsAutoReceiveNoAssign=1",GetOwnPrefs(clinicNumNew));
			Assert.AreEqual("InsDefaultAssignBen=0",GetOwnPrefs(0),"Neither written nor deleted.");
			DataCore.NonQ("DELETE FROM clinicpref WHERE ClinicNum=0");
			ClinicPrefs.RefreshCache();
		}

		[TestMethod]
		public void EditClinic_FromTheDoseSpotWindow_SavesTheSpecialties() {
			long defNum=DefT.CreateDefinition(DefCat.ClinicSpecialty,AccessRig.NewName("Specialty ")).DefNum;
			long clinicNum=NewClinic();
			AccessRig.Run(() => {
				using FormDoseSpotPropertyEdit formDoseSpotPropertyEdit=new FormDoseSpotPropertyEdit(Clinics.GetClinic(clinicNum),"","",new List<ProgramProperty>());
				AccessRig.Call(formDoseSpotPropertyEdit,"menuItemSetup_Click");
			},actionWindow:form => AddSpecialty(form,defNum));
			Assert.AreEqual(POut.Long(defNum),GetSpecialties(clinicNum));
		}

		[TestMethod]
		public void ClinicThatCannotBeDeleted_IsLeftAsItIs() {
			long clinicNum=NewClinic();
			Patient patient=PatientT.CreatePatient(AccessRig.NewName("Pat"));
			Procedure procedure=ProcedureT.CreateProcedure(patient,"D0120",ProcStat.D,"",10);
			DataCore.NonQ("UPDATE procedurelog SET ClinicNum="+POut.Long(clinicNum)+" WHERE ProcNum="+POut.Long(procedure.ProcNum));
			Userod userod=NewClinicUser(true,clinicNum,clinicNum);
			Clinic clinic=Clinics.GetClinic(clinicNum);
			Assert.ThrowsExactly<Exception>(() => Clinics.Delete(clinic));
			Assert.AreEqual(POut.Long(clinicNum),AccessRig.Value("procedurelog","ClinicNum","ProcNum",procedure.ProcNum));
			DataCore.NonQ("UPDATE userod SET ClinicNum=0,ClinicIsRestricted=0 WHERE UserNum="+POut.Long(userod.UserNum));
			UserClinics.DeleteForClinic(clinicNum);
			Clinics.Delete(clinic);
			Assert.AreEqual("0",AccessRig.Value("procedurelog","ClinicNum","ProcNum",procedure.ProcNum));
			Assert.AreEqual("0",DataCore.GetScalar("SELECT COUNT(*) FROM clinic WHERE ClinicNum="+POut.Long(clinicNum)));
			Clinics.RefreshCache();
			UserClinics.RefreshCache();
		}

		[TestMethod]
		public void HasPermission_FromAListOfGrants_CountsOnlyTheUsersOwn() {
			long userGroupNum=AccessRig.NewGroup();
			long userGroupNumOther=AccessRig.NewGroup();
			Userod userod=AccessRig.NewUser("Synthetic-1",null,userGroupNum);
			List<GroupPermission> listGroupPermissions=new List<GroupPermission> {
				new GroupPermission { UserGroupNum=userGroupNumOther,PermType=EnumPermType.Reports,FKey=0 },//another group's
				new GroupPermission { UserGroupNum=userGroupNum,PermType=EnumPermType.DashboardWidget,FKey=0 },//another permission
			};
			Assert.IsFalse(GroupPermissions.HasPermission(userod,EnumPermType.Reports,5,listGroupPermissions));
			Assert.AreEqual(2,listGroupPermissions.Count,"The caller's list is the caller's.");
			listGroupPermissions.Add(new GroupPermission { UserGroupNum=userGroupNum,PermType=EnumPermType.Reports,FKey=5 });
			Assert.IsTrue(GroupPermissions.HasPermission(userod,EnumPermType.Reports,5,listGroupPermissions));
			Assert.IsFalse(GroupPermissions.HasPermission(userod,EnumPermType.Reports,6,listGroupPermissions));
		}
		#endregion Clinics (22, 29)

		#region Providers (5, 6, 9, 21)
		private static long NewProvider(int itemOrder=0) {
			long provNum=ProviderT.CreateProvider(AccessRig.NewName("P"),"Pat","Provider");
			DataCore.NonQ("UPDATE provider SET ItemOrder="+POut.Int(itemOrder)+" WHERE ProvNum="+POut.Long(provNum));
			Providers.RefreshCache();
			return provNum;
		}

		private static string GetOrders() {
			return string.Join(" ",DataCore.GetTable("SELECT ProvNum,ItemOrder FROM provider ORDER BY ProvNum").Select().Select(x => x["ProvNum"]+":"+x["ItemOrder"]));
		}

		[TestMethod]
		public void ProviderSetup_Opened_WritesNothing_AndUpAndDownMoveOnePlace() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.EasyHideDentalSchools,"1"));
			long provNumFirst=NewProvider(900);
			long provNumSecond=NewProvider(900);//two with one place in the list
			string orders=GetOrders();
			DataCore.NonQ("UPDATE provider SET NationalProvID='1234567893' WHERE ProvNum="+POut.Long(provNumSecond));//another computer
			AccessRig.Run(() => {
				using FormProviderSetup formProviderSetup=new FormProviderSetup();
				AccessRig.Call(formProviderSetup,"FormProviderSetup_Load");
				AccessRig.Call(formProviderSetup,"RefreshTable",0);
				AccessRig.Call(formProviderSetup,"FillGrid",false);
				Assert.AreEqual(orders,GetOrders());
				Assert.AreEqual("1234567893",AccessRig.Value("provider","NationalProvID","ProvNum",provNumSecond));
				OpenPmsDental.UI.GridOD gridMain=AccessRig.Get<OpenPmsDental.UI.GridOD>(formProviderSetup,"gridMain");
				List<long> ProvNums() {
					return gridMain.ListGridRows.Select(x => ((Provider)x.Tag).ProvNum).ToList();
				}
				List<long> listProvNums=ProvNums();
				int idxLower=Math.Max(listProvNums.IndexOf(provNumFirst),listProvNums.IndexOf(provNumSecond));
				long provNumLower=listProvNums[idxLower];
				gridMain.SetAll(false);
				gridMain.SetSelected(idxLower,true);
				AccessRig.Call(formProviderSetup,"butUp_Click");
				Assert.AreEqual(idxLower-1,ProvNums().IndexOf(provNumLower));
				AccessRig.Call(formProviderSetup,"RefreshTable",0);//as the database has it now
				AccessRig.Call(formProviderSetup,"FillGrid",false);
				Assert.AreEqual(idxLower-1,ProvNums().IndexOf(provNumLower));
				gridMain.SetAll(false);
				gridMain.SetSelected(idxLower-1,true);
				AccessRig.Call(formProviderSetup,"butDown_Click");
				AccessRig.Call(formProviderSetup,"RefreshTable",0);
				AccessRig.Call(formProviderSetup,"FillGrid",false);
				CollectionAssert.AreEqual(listProvNums,ProvNums());
			});
			Assert.AreEqual("1234567893",AccessRig.Value("provider","NationalProvID","ProvNum",provNumSecond));
		}

		///<summary>Either permission is enough (owner, 2026-12-25). Without both the buttons are off, and a click that comes all the same changes nothing.</summary>
		[TestMethod]
		[DataRow(EnumPermType.ProviderAdd,true)]
		[DataRow(EnumPermType.ProviderEdit,true)]
		[DataRow(EnumPermType.ProviderAlphabetize,false)]
		public void ProviderSetup_UpAndDown_NeedProviderAddOrProviderEdit(EnumPermType enumPermType,bool isAllowed) {
			using PrefsFor prefsFor=new PrefsFor((PrefName.EasyHideDentalSchools,"1"));
			NewProvider(900);
			NewProvider(901);
			foreach(string button in new[] { "butUp","butDown" }) {
				Security.CurUser=AccessRig.NewUser("Synthetic-9",null,AccessRig.NewGroup(enumPermType));
				string orders=GetOrders();
				List<string> listMessages=AccessRig.Run(() => {
					using FormProviderSetup formProviderSetup=new FormProviderSetup();
					AccessRig.Call(formProviderSetup,"FormProviderSetup_Load");
					AccessRig.Call(formProviderSetup,"RefreshTable",0);
					AccessRig.Call(formProviderSetup,"FillGrid",false);
					Assert.AreEqual(isAllowed,AccessRig.Get<Control>(formProviderSetup,button).Enabled);
					OpenPmsDental.UI.GridOD gridMain=AccessRig.Get<OpenPmsDental.UI.GridOD>(formProviderSetup,"gridMain");
					gridMain.SetAll(false);
					gridMain.SetSelected(button=="butUp" ? 1 : 0,true);
					AccessRig.Call(formProviderSetup,button+"_Click");
				});
				Assert.AreEqual(isAllowed ? 0 : 1,listMessages.Count);
				Assert.AreEqual(isAllowed,orders!=GetOrders());
			}
		}

		///<summary>Dental schools: an instructor and a student, changed by somebody who has only the schools' two permissions.</summary>
		[TestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void ProviderSetup_AStudentOrInstructor_ChangedLeavesALine(bool isInstructor) {
			using PrefsFor prefsFor=new PrefsFor((PrefName.EasyHideDentalSchools,"0"));
			long provNum=NewProvider();
			DataCore.NonQ("UPDATE provider SET IsInstructor="+POut.Bool(isInstructor)+",SchoolClassNum="+(isInstructor ? "0" : "1")+" WHERE ProvNum="+POut.Long(provNum));
			Providers.RefreshCache();
			AccessRig.NewUser(actionFill:x => x.ProvNum=provNum);
			Security.CurUser=AccessRig.NewUser("Synthetic-9",null,AccessRig.NewGroup(EnumPermType.AdminDentalStudents,EnumPermType.AdminDentalInstructors));
			AccessRig.Run(() => {
				using FormProviderSetup formProviderSetup=new FormProviderSetup();
				AccessRig.Call(formProviderSetup,"FormProviderSetup_Load");
				AccessRig.Get<RadioButton>(formProviderSetup,isInstructor ? "radioInstructors" : "radioStudents").Checked=true;
				AccessRig.Call(formProviderSetup,"RefreshTable",0);
				AccessRig.Call(formProviderSetup,"FillGrid",false);
				OpenPmsDental.UI.GridOD gridMain=AccessRig.Get<OpenPmsDental.UI.GridOD>(formProviderSetup,"gridMain");
				int idx=gridMain.ListGridRows.ToList().FindIndex(x => ((Provider)x.Tag).ProvNum==provNum);
				Assert.IsTrue(idx>=0);
				AccessRig.Call(formProviderSetup,"gridMain_CellDoubleClick",null,new OpenPmsDental.UI.ODGridClickEventArgs(0,idx,MouseButtons.Left));
			},actionWindow:form => {
				if(form is FormProvEdit || form is FormProvStudentEdit) {
					form.DialogResult=DialogResult.OK;//as after its Save
				}
			});
			Assert.AreEqual("Provider: "+Providers.GetAbbr(provNum)+" edited.",DataCore.GetScalar("SELECT LogText FROM securitylog WHERE PermType="+POut.Int((int)EnumPermType.ProviderEdit)
				+" AND FKey="+POut.Long(provNum)));
		}

		[TestMethod]
		public void CreateUsers_LooksAtEachProvider() {
			long provNumWithout=NewProvider();
			long provNumWithout2=NewProvider();
			long provNumWith=NewProvider();
			AccessRig.NewUser(actionFill:x => x.ProvNum=provNumWith);
			Assert.IsFalse(Providers.IsAnyAttachedToUser(new List<long> { provNumWithout,provNumWithout2 }));
			Assert.IsTrue(Providers.IsAnyAttachedToUser(new List<long> { provNumWith,provNumWithout }));
			Assert.IsTrue(Providers.IsAnyAttachedToUser(new List<long> { provNumWithout,provNumWith }));
			Assert.IsFalse(Providers.IsAnyAttachedToUser(new List<long>()));
		}

		[TestMethod]
		public void ProviderHidden_TheScheduleGoesOnlyWithTheSave() {
			long provNum=NewProvider();
			ScheduleT.CreateSchedule(DateTime.Today.AddDays(7),TimeSpan.FromHours(8),TimeSpan.FromHours(9),ScheduleType.Provider,provNum:provNum);
			string CountSchedules() {
				return DataCore.GetScalar("SELECT COUNT(*) FROM schedule WHERE ProvNum="+POut.Long(provNum));
			}
			foreach(bool isValid in new[] { false,true }) {
				List<string> listMessages=AccessRig.Run(() => {
					using FormProvEdit formProvEdit=new FormProvEdit { ProviderCur=Providers.GetProv(provNum) };
					AccessRig.Call(formProvEdit,"FormProvEdit_Load");
					AccessRig.Get<OpenPmsDental.UI.CheckBox>(formProvEdit,"checkIsHidden").Checked=true;
					if(!isValid) {//a check that comes after the question about the schedule
						AccessRig.Get<OpenPmsDental.UI.ComboBox>(formProvEdit,"comboProv").SetSelectedProvNum(provNum);
					}
					AccessRig.Call(formProvEdit,"butSave_Click");
				});
				Assert.AreEqual(isValid ? "1" : "0",AccessRig.Value("provider","IsHidden","ProvNum",provNum),string.Join("\r\n",listMessages));
				Assert.AreEqual(isValid ? "0" : "1",CountSchedules(),string.Join("\r\n",listMessages));
			}
		}

		[TestMethod]
		public void StudentsInBulk_OnlyTheSelectedGetTheColour() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.EasyHideDentalSchools,"0"));
			long schoolClassNum=SchoolClasses.Insert(new SchoolClass { GradYear=2031,Descript=AccessRig.NewName("Class ") });
			SchoolClasses.RefreshCache();
			for(int i=0;i<3;i++) {
				DataCore.NonQ("UPDATE provider SET SchoolClassNum="+POut.Long(schoolClassNum)+",ProvColor=-1 WHERE ProvNum="+POut.Long(NewProvider()));
			}
			Providers.RefreshCache();
			long provNumSelected=0;
			Color color=Color.FromArgb(255,10,20,30);
			int countSignals=AccessRig.CountPrefSignals(() => AccessRig.Run(() => {
				using FormProvStudentBulkEdit formProvStudentBulkEdit=new FormProvStudentBulkEdit();
				AccessRig.Call(formProvStudentBulkEdit,"FormProvStudentBulkEdit_Load");
				OpenPmsDental.UI.GridOD gridStudents=AccessRig.Get<OpenPmsDental.UI.GridOD>(formProvStudentBulkEdit,"gridStudents");
				int idx=gridStudents.ListGridRows.Count-1;
				provNumSelected=PIn.Long(gridStudents.ListGridRows[idx].Cells[0].Text);
				gridStudents.SetAll(false);
				gridStudents.SetSelected(idx,true);
				AccessRig.Get<Control>(formProvStudentBulkEdit,"butColor").BackColor=color;
				DataCore.NonQ("UPDATE provider SET NationalProvID='1234567893' WHERE ProvNum="+POut.Long(provNumSelected));//another computer
				AccessRig.Call(formProvStudentBulkEdit,"butBulkEdit_Click");
			}),InvalidType.Providers);
			Assert.AreEqual(1,countSignals,"The other computers get the colours.");
			List<long> listProvNumsChanged=DataCore.GetTable("SELECT ProvNum FROM provider WHERE ProvColor="+POut.Int(color.ToArgb()))
				.Select().Select(x => PIn.Long(x["ProvNum"].ToString())).ToList();
			CollectionAssert.AreEqual(new[] { provNumSelected },listProvNumsChanged);
			Assert.AreEqual("1234567893",AccessRig.Value("provider","NationalProvID","ProvNum",provNumSelected));
		}

		///<summary>The window stores a supplemental ID at once, whatever becomes of the provider.</summary>
		[TestMethod]
		public void EditProvider_ADeletedSupplementalId_ReachesTheOtherComputers() {
			long provNum=NewProvider();
			ProviderIdents.Insert(new ProviderIdent { ProvNum=provNum,PayorID="66666",SuppIDType=ProviderSupplementalID.BlueCross,IDNumber="12345" });
			ProviderIdents.RefreshCache();
			int countSignals=AccessRig.CountPrefSignals(() => AccessRig.Run(() => {
				using FormProvEdit formProvEdit=new FormProvEdit { ProviderCur=Providers.GetProv(provNum) };
				AccessRig.Call(formProvEdit,"FormProvEdit_Load");
				AccessRig.Get<OpenPmsDental.UI.GridOD>(formProvEdit,"gridProvIdent").SetSelected(0,true);
				AccessRig.Call(formProvEdit,"butDelete_Click");
			}),InvalidType.ProviderIdents);
			Assert.AreEqual("0",DataCore.GetScalar("SELECT COUNT(*) FROM providerident WHERE ProvNum="+POut.Long(provNum)));
			Assert.AreEqual(1,countSignals);
		}

		private static string GetLinks(long provNum) {
			return string.Join(",",DataCore.GetTable("SELECT ClinicNum FROM providercliniclink WHERE ProvNum="+POut.Long(provNum)+" ORDER BY ClinicNum").Select().Select(x => x["ClinicNum"]));
		}

		///<summary>Edit Provider, opened and saved: with the clinics' box as it is, or with none chosen.</summary>
		private static void SaveInEditProvider(long provNum,bool isNoneChosen) {
			AccessRig.Run(() => {
				using FormProvEdit formProvEdit=new FormProvEdit { ProviderCur=Providers.GetProv(provNum) };
				AccessRig.Call(formProvEdit,"FormProvEdit_Load");
				if(isNoneChosen) {
					AccessRig.Get<OpenPmsDental.UI.CheckBox>(formProvEdit,"checkAllClinics").Checked=false;
					AccessRig.Get<OpenPmsDental.UI.ListBox>(formProvEdit,"listBoxClinics").SetAll(false);
				}
				AccessRig.Call(formProvEdit,"butSave_Click");
			});
		}

		[TestMethod]
		public void EditProvider_KeepsAHiddenClinic() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.EasyNoClinics,"0"));
			long a=NewClinic();
			NewClinic();
			long c=NewClinic(isHidden:true);
			long provNum=NewProvider();
			ProviderClinicLinks.Sync(new List<ProviderClinicLink> { new ProviderClinicLink(a,provNum),new ProviderClinicLink(c,provNum) },new List<ProviderClinicLink>());
			ProviderClinicLinks.RefreshCache();
			SaveInEditProvider(provNum,isNoneChosen:false);
			Assert.AreEqual(a+","+c,GetLinks(provNum));
		}

		[TestMethod]
		public void EditProvider_ByARestrictedUser_WithNoClinic_LeavesTheOthersClinics() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.EasyNoClinics,"0"));
			long a=NewClinic();
			long b=NewClinic();
			long provNum=NewProvider();
			Userod userod=AccessRig.NewUser("Synthetic-9",x => { x.ClinicIsRestricted=true; x.ClinicNum=a; },AccessRig.NewGroup(EnumPermType.ProviderEdit));
			UserClinics.Insert(new UserClinic(a,userod.UserNum));
			UserClinics.RefreshCache();
			Security.CurUser=userod;
			SaveInEditProvider(provNum,isNoneChosen:true);//works in every clinic: no link
			List<string> listLinks=GetLinks(provNum).Split(',').ToList();
			CollectionAssert.Contains(listLinks,b.ToString());
			CollectionAssert.DoesNotContain(listLinks,a.ToString());
			CollectionAssert.DoesNotContain(listLinks,"-1");
		}

		///<summary>The dashboards that a group may use, as Dashboard Setup leaves them for somebody with Setup, or with Security Admin too.</summary>
		private static string RunDashboardSetup(long userGroupNum,bool isAdmin,string method,params object?[] arrayArgs) {
			Security.CurUser=AccessRig.NewUser("Synthetic-9",null,isAdmin ? AccessRig.NewGroup(EnumPermType.Setup,EnumPermType.SecurityAdmin) : AccessRig.NewGroup(EnumPermType.Setup));
			AccessRig.Run(() => {
				using FormDashboardWidgetSetup formDashboardWidgetSetup=new FormDashboardWidgetSetup();
				AccessRig.Call(formDashboardWidgetSetup,"FormDashboardSetup_Load");
				AccessRig.Get<OpenPmsDental.UI.ComboBox>(formDashboardWidgetSetup,"comboUserGroup").SetSelectedKey<UserGroup>(userGroupNum,x => x.UserGroupNum);
				AccessRig.Call(formDashboardWidgetSetup,"FillGridCustom",true,true);
				if(method!="") {
					AccessRig.Call(formDashboardWidgetSetup,method,arrayArgs);
				}
				AccessRig.Call(formDashboardWidgetSetup,"FormDashboardWidgetSetup_FormClosing",null,new FormClosingEventArgs(CloseReason.UserClosing,false));
			});
			return string.Join(",",DataCore.GetTable("SELECT FKey FROM grouppermission WHERE PermType="+POut.Int((int)EnumPermType.DashboardWidget)+" AND UserGroupNum="+POut.Long(userGroupNum)
				+" ORDER BY FKey").Select().Select(x => x["FKey"]));
		}

		[TestMethod]
		public void DashboardSetup_WithSetupAlone_AllowsANewDashboardAndNothingElse() {
			SheetDef NewDashboard() {
				SheetDef sheetDef=new SheetDef { SheetType=SheetTypeEnum.PatientDashboardWidget,Description=AccessRig.NewName("Dashboard "),FontName="Microsoft Sans Serif",FontSize=9,Height=800,Width=400,IsNew=true,
					SheetFieldDefs=new List<SheetFieldDef>(),Parameters=new List<SheetParameter>() };
				SheetDefs.InsertOrUpdate(sheetDef);
				SheetDefs.RefreshCache();
				return sheetDef;
			}
			DataCore.NonQ("DELETE FROM sheetdef WHERE SheetType="+POut.Int((int)SheetTypeEnum.PatientDashboardWidget));
			SheetDefs.RefreshCache();
			long userGroupNum=AccessRig.NewGroup();
			Assert.AreEqual("",RunDashboardSetup(userGroupNum,isAdmin:true,""),"No dashboard: nothing is given by opening the window.");
			SheetDef sheetDef1=NewDashboard();
			Assert.AreEqual("",RunDashboardSetup(userGroupNum,isAdmin:false,"butSetAll_Click",null,null),"Set All.");
			Assert.AreEqual(sheetDef1.SheetDefNum.ToString(),RunDashboardSetup(userGroupNum,isAdmin:false,"AllowNewDashboard",sheetDef1));
			Assert.AreEqual("0",RunDashboardSetup(userGroupNum,isAdmin:true,"butSetAll_Click",null,null));
			Assert.AreEqual("0",RunDashboardSetup(userGroupNum,isAdmin:false,"AllowNewDashboard",NewDashboard()),"The group may use all already.");
		}

		[TestMethod]
		public void UserOfAProvider_WithSecurityAdmin_IsChangedByAnotherOneOnly() {
			Userod userod=AccessRig.NewUser("Synthetic-1",null,AccessRig.NewGroup(EnumPermType.SecurityAdmin));
			Userod userodAdmin=Security.CurUser;
			Security.CurUser=AccessRig.NewUser("Synthetic-9",null,AccessRig.NewGroup(EnumPermType.AdminDentalInstructors));
			Assert.IsFalse(Userods.UpdateNameAndPassword(userod,userod.UserName,""),"Nothing changed: the rest of the window is saved.");
			Assert.ThrowsExactly<ApplicationException>(() => Userods.UpdateNameAndPassword(userod,userod.UserName,"Synthetic-2"));
			Assert.ThrowsExactly<ApplicationException>(() => Userods.UpdateNameAndPassword(userod,AccessRig.NewName("other"),""));
			Assert.IsTrue(Authentication.CheckPassword(Userods.GetUserNoCache(userod.UserNum),"Synthetic-1"));
			Security.CurUser=userodAdmin;
			Assert.IsTrue(Userods.UpdateNameAndPassword(userod,userod.UserName,"Synthetic-2"));
		}
		#endregion Providers (5, 6, 9, 21)
	}
}
