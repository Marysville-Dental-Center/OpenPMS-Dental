// The two aging reports for a user who is limited to clinics: All takes every clinic of theirs, not only the one marked in the hidden list. On this
// run's scratch database (ScratchDb) with made-up rows; the windows are built in memory and never shown.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace ODOPTSTests {
	[TestClass]
	public class AgingReportClinicsTests {
		private string? _prefClinicsOld;
		private long _clinicNumWas;
		private Userod _userodWas=null!;
		private Clinic _clinicA=null!;
		private Clinic _clinicHidden=null!;
		private Clinic _clinicB=null!;
		private Clinic _clinicOther=null!;
		private Userod _userodLimited=null!;

		[TestInitialize]
		public void TestInitialize() {
			ScratchDb.Begin();
			_prefClinicsOld=ScratchDb.GetPrefRaw("EasyNoClinics");
			_clinicNumWas=Clinics.ClinicNum;
			_userodWas=Security.CurUser;
			ScratchDb.SetPrefRaw("EasyNoClinics","0");
			_clinicA=ClinicT.CreateClinic(SetupBugKit.NewName("A "));
			_clinicB=ClinicT.CreateClinic(SetupBugKit.NewName("B "));
			_clinicHidden=ClinicT.CreateClinic(SetupBugKit.NewName("H "));
			_clinicOther=ClinicT.CreateClinic(SetupBugKit.NewName("O "));
			DataCore.NonQ("UPDATE clinic SET IsHidden=1 WHERE ClinicNum="+POut.Long(_clinicHidden.ClinicNum));
			Clinics.RefreshCache();
			_userodLimited=UserodT.CreateUser(userGroupNumbers:new List<long> { UserGroupT.CreateUserGroup(SetupBugKit.NewName("Group ")) },
				clinicNum:_clinicB.ClinicNum,isClinicIsRestricted:true);
			foreach(Clinic clinic in new[] { _clinicA,_clinicB,_clinicHidden }) {
				UserClinics.Insert(new UserClinic(clinic.ClinicNum,_userodLimited.UserNum));
			}
			UserClinics.RefreshCache();
		}

		[TestCleanup]
		public void TestCleanup() {
			if(_userodLimited==null) {
				return;//no database
			}
			Security.CurUser=_userodWas;
			Clinics.SetClinicNum(_clinicNumWas);
			DataCore.NonQ("DELETE FROM userclinic WHERE UserNum="+POut.Long(_userodLimited.UserNum));
			DataCore.NonQ("DELETE FROM clinic WHERE ClinicNum IN("+string.Join(",",new[] { _clinicA,_clinicB,_clinicHidden,_clinicOther }.Select(x => POut.Long(x.ClinicNum)))+")");
			ScratchDb.SetPrefRaw("EasyNoClinics",_prefClinicsOld??"1");
			Cache.Refresh(InvalidType.UserClinics);
			Clinics.RefreshCache();
		}

		///<summary>The clinics the window asks its report for, with All ticked or not.</summary>
		private static List<long> GetClinicNums(Form form,string nameLoad,bool isAll) {
			SetupBugKit.Call(form,nameLoad);
			SetupBugKit.Get<OpenPmsDental.UI.CheckBox>(form,"checkAllClin").Checked=isAll;
			MethodInfo methodInfo=form.GetType().GetMethod("GetParamsFromForm",BindingFlags.NonPublic|BindingFlags.Instance)!;
			return ((RpAgingParamObject)methodInfo.Invoke(form,null)!).ListClinicNums;
		}

		///<summary>Opens both windows as this user, who works in this clinic, and compares the clinics they ask for.</summary>
		private static void Check(Userod userod,long clinicNum,bool isAll,List<long> listExpected) {
			Security.CurUser=userod;
			SetupBugKit.RunSta(() => {
				Clinics.SetClinicNum(clinicNum);
				using FormRpAging formRpAging=new FormRpAging();
				CollectionAssert.AreEquivalent(listExpected,GetClinicNums(formRpAging,"FormRpAging_Load",isAll),"Aging of A/R");
				using FormRpInsAging formRpInsAging=new FormRpInsAging();
				CollectionAssert.AreEquivalent(listExpected,GetClinicNums(formRpInsAging,"FormRpInsAging_Load",isAll),"Insurance Aging");
			});
		}

		[TestMethod]
		public void All_ForALimitedUser_IsEveryClinicOfTheirs_AlsoHiddenOnes_AndPatientsWithoutOne() {
			Check(_userodLimited,_clinicB.ClinicNum,true,new List<long> { _clinicA.ClinicNum,_clinicB.ClinicNum,_clinicHidden.ClinicNum,0 });
		}

		[TestMethod]
		public void OneClinic_ForALimitedUser_IsThatClinic() {
			Check(_userodLimited,_clinicB.ClinicNum,false,new List<long> { _clinicB.ClinicNum });
		}

		[TestMethod]
		public void All_ForEverybodyElse_IsEveryClinic_AndPatientsWithoutOne() {
			Check(_userodWas,0,true,Clinics.GetDeepCopy().Select(x => x.ClinicNum).Append(0).ToList());
		}

		///<summary>An empty list means "no limit" to Insurance Aging, and is an error in the query of Aging of A/R.</summary>
		[TestMethod]
		public void All_ForALimitedUserWithoutAnyClinic_IsPatientsWithoutOne() {
			Userod userod=new Userod { UserNum=long.MaxValue,ClinicIsRestricted=true };
			CollectionAssert.AreEqual(new List<long> { 0 },RpAging.GetClinicNumsOfAll(userod));
		}
	}
}
